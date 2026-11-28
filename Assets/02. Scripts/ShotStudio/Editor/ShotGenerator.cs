using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace ShotStudio
{
    /// <summary>생성 한 번의 입력 — 창이 채운다.</summary>
    public sealed class ShotJob
    {
        public ShotStyleProfile profile;
        public CharacterEntry character;
        public PoseBookmark bookmark;
        public byte[] renderPng;
        public List<ExpressionPreset> expressions = new List<ExpressionPreset>();
        public TagOption gaze;
        public List<TagOption> modifiers = new List<TagOption>();
    }

    /// <summary>
    /// 생성 파이프라인 — ① 기준 그림(img2img(렌더) + canny, 단색 배경. 배경을 켜면 그 그림의 배경 칸만 인페인트로 다시 그린다)
    /// ② 표정마다 기준 그림의 얼굴만 다시 그리기(img2img denoise 0 + ADetailer) ③ PNG + 같은 이름 .json 저장.
    /// 같은 기록(.json)으로 언제든 다시 뽑을 수 있다(<see cref="RegenerateFromJson"/>).
    /// </summary>
    public static class ShotGenerator
    {
        private const string PrefOutput = "ShotStudio.OutputRoot";
        public const string ProjectPortraitRoot = "Assets/06. Sprites/Portraits";

        public static string OutputRoot
        {
            get => EditorPrefs.GetString(PrefOutput,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KillerTuneShots"));
            set => EditorPrefs.SetString(PrefOutput, value);
        }

        public static async Task<List<string>> RunAsync(ShotJob job, Action<string> report, CancellationToken ct, Action<string> onResult = null)
        {
            var p = job.profile;
            string err = await ShotWebUiClient.EnsureReadyAsync(p, report, ct);
            if (err != null) throw new Exception(err);

            string charId = string.IsNullOrEmpty(job.character?.id) ? job.bookmark.prefab.name : job.character.id;
            string dir = Path.Combine(OutputRoot, charId);
            Directory.CreateDirectory(dir);
            string stem = $"{Safe(job.bookmark.name)}_{DateTime.Now:yyyyMMdd_HHmmss}";
            string renderPath = Path.Combine(dir, stem + "_render.png");
            File.WriteAllBytes(renderPath, job.renderPng);

            bool face = job.character == null || job.character.hasFace;
            // 표정이 하나면 기준 그림부터 그 표정(렌더도 그 VRM 표정) — 여러 개면 무표정 기준 + 얼굴 다시 그리기.
            var baseExpr = job.expressions.Count == 1 ? job.expressions[0] : null;

            var baseRec = BaseRecord(job, charId, renderPath, baseExpr, face);
            baseRec.outputPath = Path.Combine(dir, stem + "_base.png");
            report?.Invoke("기준 그림 생성 중…");
            try { await GenerateAsync(baseRec, ct); }
            catch (OperationCanceledException) { File.Delete(renderPath); throw; } // 기준 전 취소 — 밑그림만 남기지 않는다
            var results = new List<string> { baseRec.outputPath };
            onResult?.Invoke(baseRec.outputPath); // 한 장 끝날 때마다 — 취소해도 끝난 것은 창에 남는다(QA BUG-4)

            if (face && job.expressions.Count > 0)
            {
                for (int i = 0; i < job.expressions.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var e = job.expressions[i];
                    report?.Invoke($"표정 {i + 1}/{job.expressions.Count} — {e.name}");
                    var rec = FaceRecord(job, baseRec, e);
                    rec.outputPath = Path.Combine(dir, $"{stem}_{Safe(e.name)}.png");
                    await GenerateAsync(rec, ct);
                    results.Add(rec.outputPath);
                    onResult?.Invoke(rec.outputPath);
                }
            }
            report?.Invoke($"완료 — {results.Count}장");
            return results;
        }

        // ---------- 기록 만들기 ----------

        private static ShotRecord BaseRecord(ShotJob job, string charId, string renderPath, ExpressionPreset expr, bool face)
        {
            var p = job.profile; var b = job.bookmark; var c = job.character;
            var cam = p.Camera(b.camera);
            string exprTags = face ? (expr != null ? expr.tags : p.baseExpressionTags) : "";
            // 인물은 언제나 단색 배경으로 그린다 — 배경은 그 뒤 배경 칸만 다시 그린다(QA BUG-2 · BUG-7).
            string pos = Join(p.stylePositive, c?.subjectTags, p.plainBackgroundTags,
                exprTags, face ? job.gaze?.tags : null, b.extraTags);
            string neg = Join(p.styleNegative, c?.negativeTags, b.extraNegative);

            var r = Common(job, charId, renderPath);
            r.stage = "base";
            r.expression = face && expr != null ? expr.name : "";
            if (!face) r.gaze = ""; // 가면 인물은 표정 · 시선을 안 보낸다 — 기록에도 남기지 않는다
            r.width = cam.width; r.height = cam.height;
            r.prompt = pos; r.negative = neg;
            r.transparent = b.transparent;
            r.background = b.background && !b.transparent;
            r.bgPrompt = Join(p.stylePositive, p.backgroundTags, b.backgroundPrompt); // 인물 태그를 넣으면 외곽에 머리칼을 덧그린다
            r.bgNegative = Join(p.styleNegative, p.backgroundNegative, b.extraNegative);
            r.bgDenoise = p.bgImg2imgDenoise;
            r.denoise = p.img2imgDenoise;
            r.cannyWeight = p.plainCannyWeight;
            r.cannyEnd = p.plainCannyEnd;
            // 기준 그림도 얼굴은 한 번 다듬는다(약하게) — 작은 얼굴이 뭉개지지 않게.
            r.facePrompt = face ? Join(p.stylePositive, c?.subjectTags, exprTags, job.gaze?.tags) : "";
            r.faceNegative = neg;
            r.faceDenoise = face ? 0.35f : 0f;
            return r;
        }

        private static ShotRecord FaceRecord(ShotJob job, ShotRecord baseRec, ExpressionPreset e)
        {
            var p = job.profile; var c = job.character;
            var r = JsonUtility.FromJson<ShotRecord>(JsonUtility.ToJson(baseRec));
            r.stage = "face";
            r.expression = e.name;
            r.basePath = baseRec.outputPath;
            r.modifiers = job.modifiers.Select(m => m.name).ToArray();
            r.facePrompt = Join(p.stylePositive, c?.subjectTags, e.tags, job.gaze?.tags,
                string.Join(", ", job.modifiers.Select(m => m.tags)), job.bookmark.extraTags);
            r.faceNegative = Join(p.styleNegative, c?.negativeTags, job.bookmark.extraNegative);
            r.faceDenoise = p.faceDenoise;
            return r;
        }

        private static ShotRecord Common(ShotJob job, string charId, string renderPath)
        {
            var p = job.profile; var b = job.bookmark;
            return new ShotRecord
            {
                character = charId,
                createdAt = DateTime.Now.ToString("s"),
                bookmark = b.name,
                gaze = job.gaze?.name ?? "",
                renderPath = renderPath,
                checkpoint = p.checkpoint, clipSkip = p.clipSkip, sampler = p.sampler, steps = p.steps, cfg = p.cfg,
                seed = b.seed >= 0 ? b.seed : p.seed,
                cannyModel = ShotWebUiClient.CannyModel, depthModel = ShotWebUiClient.DepthModel, depthModule = p.depthModule,
                faceModel = p.faceModel,
                prefabPath = AssetDatabase.GetAssetPath(b.prefab), clipPath = AssetDatabase.GetAssetPath(b.clip),
                time = b.time, headYaw = b.headYaw, headPitch = b.headPitch, spineTwist = b.spineTwist,
                camera = b.camera, yaw = b.yaw, pitch = b.pitch, zoom = b.zoom, showWeapon = b.showWeapon,
                addTags = b.extraTags ?? "", addNegative = b.extraNegative ?? "",
            };
        }

        // ---------- 생성 ----------

        /// <summary>기록 하나를 그대로 생성해 <c>outputPath</c>에 PNG와 .json을 쓴다.</summary>
        public static async Task GenerateAsync(ShotRecord r, CancellationToken ct)
        {
            bool face = r.stage == "face";
            byte[] png = await PostImageAsync(face ? FaceBody(r) : BaseBody(r), ct);
            // 배경: 단색 배경으로 그린 인물 그림에서 배경 칸만 골라 다시 그린다(인물은 그대로).
            if (!face && r.background) png = await PostImageAsync(BackgroundBody(r, png), ct);
            if (r.transparent) png = ShotMask.ToTransparent(png, File.ReadAllBytes(r.renderPath));
            File.WriteAllBytes(r.outputPath, png);
            SaveRecord(r);
        }

        private static async Task<byte[]> PostImageAsync(JObject body, CancellationToken ct)
        {
            var res = await ShotWebUiClient.PostAsync("/sdapi/v1/img2img", body, ct);
            var images = (JArray)res["images"];
            if (images == null || images.Count == 0) throw new Exception("WebUI가 이미지를 돌려주지 않았다");
            return Convert.FromBase64String(images[0].ToString());
        }

        private static JObject BackgroundBody(ShotRecord r, byte[] basePng)
        {
            var body = Settings(r);
            body["prompt"] = r.bgPrompt;
            body["negative_prompt"] = r.bgNegative;
            body["init_images"] = new JArray(Convert.ToBase64String(basePng));
            body["mask"] = Convert.ToBase64String(ShotMask.BackgroundMask(basePng, File.ReadAllBytes(r.renderPath)));
            body["mask_blur"] = 2;
            body["inpainting_fill"] = 1; // original
            body["inpaint_full_res"] = false; // 그림 전체를 보며 그린다 — 인물과 원근 · 빛이 맞게
            body["inpainting_mask_invert"] = 0;
            body["denoising_strength"] = r.bgDenoise;
            return body;
        }

        private static JObject Settings(ShotRecord r) => new JObject
        {
            ["seed"] = r.seed, ["steps"] = r.steps, ["cfg_scale"] = r.cfg, ["sampler_name"] = r.sampler,
            ["width"] = r.width, ["height"] = r.height,
            ["override_settings"] = new JObject { ["sd_model_checkpoint"] = r.checkpoint, ["CLIP_stop_at_last_layers"] = r.clipSkip },
            ["override_settings_restore_afterwards"] = true,
            ["save_images"] = false,
        };

        private static JObject BaseBody(ShotRecord r)
        {
            string render = B64(r.renderPath);
            var body = Settings(r);
            body["prompt"] = r.prompt;
            body["negative_prompt"] = r.negative;
            var units = new JArray { Unit(render, "canny", r.cannyModel, r.cannyWeight, r.cannyEnd) };
            body["init_images"] = new JArray(render);
            body["denoising_strength"] = r.denoise;
            var scripts = new JObject { ["ControlNet"] = new JObject { ["args"] = units } };
            if (r.faceDenoise > 0f) scripts["ADetailer"] = Face(r);
            body["alwayson_scripts"] = scripts;
            return body;
        }

        private static JObject FaceBody(ShotRecord r)
        {
            var body = Settings(r);
            body["prompt"] = r.facePrompt;
            body["negative_prompt"] = r.faceNegative;
            // 투명 기준 그림은 종이색에 얹어 보낸다 — 알파 그대로면 WebUI가 배경을 검게 읽는다.
            byte[] basePng = File.ReadAllBytes(r.basePath);
            body["init_images"] = new JArray(Convert.ToBase64String(r.transparent ? ShotMask.Flatten(basePng) : basePng));
            body["denoising_strength"] = 0.0; // 몸 · 배경은 그대로, 얼굴만 ADetailer가 다시 그린다
            body["alwayson_scripts"] = new JObject { ["ADetailer"] = Face(r) };
            return body;
        }

        private static JObject Face(ShotRecord r) => new JObject
        {
            ["args"] = new JArray(true, false, new JObject
            {
                ["ad_model"] = r.faceModel,
                ["ad_prompt"] = r.facePrompt,
                ["ad_negative_prompt"] = r.faceNegative,
                ["ad_denoising_strength"] = r.faceDenoise,
                ["ad_inpaint_only_masked"] = true,
                ["ad_inpaint_only_masked_padding"] = 48,
                ["ad_dilate_erode"] = 8,
            }),
        };

        private static JObject Unit(string image, string module, string model, float weight, float end) => new JObject
        {
            ["enabled"] = true, ["image"] = image, ["module"] = module, ["model"] = model,
            ["weight"] = weight, ["guidance_start"] = 0.0, ["guidance_end"] = end,
            ["pixel_perfect"] = true, ["resize_mode"] = "Crop and Resize", ["control_mode"] = "Balanced",
        };

        // ---------- 기록 · 저장 ----------

        public static string RecordPath(string pngPath) => Path.ChangeExtension(pngPath, ".json");

        public static void SaveRecord(ShotRecord r) => File.WriteAllText(RecordPath(r.outputPath), JsonUtility.ToJson(r, true));

        public static ShotRecord LoadRecord(string pngOrJsonPath)
        {
            string path = pngOrJsonPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? pngOrJsonPath : RecordPath(pngOrJsonPath);
            return File.Exists(path) ? JsonUtility.FromJson<ShotRecord>(File.ReadAllText(path)) : null;
        }

        /// <summary>쓸 그림을 프로젝트(<c>Assets/06. Sprites/Portraits/{캐릭터}/</c>)로 복사해 스프라이트로 임포트한다.</summary>
        public static string ImportToProject(string pngPath)
        {
            var rec = LoadRecord(pngPath);
            string charId = rec != null && !string.IsNullOrEmpty(rec.character) ? rec.character : "Unknown";
            string dir = $"{ProjectPortraitRoot}/{charId}";
            Directory.CreateDirectory(dir);
            string dest = $"{dir}/{Path.GetFileName(pngPath)}";
            File.Copy(pngPath, dest, true);
            AssetDatabase.ImportAsset(dest);
            if (AssetImporter.GetAtPath(dest) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            return dest;
        }

        // ---------- Claude 재생성 진입점 ----------

        /// <summary>
        /// CLI 진입점(<c>unity command eval</c>) — 기록(.json)에 덮어쓸 값(<see cref="ShotOverrides"/> JSON)만 바꿔 같은 단계를 다시 뽑는다.
        /// 비동기로 돌고 곧바로 새 PNG 경로를 돌려준다. 끝나면 그 경로에 PNG · .json이, 실패하면 같은 이름 <c>.error.txt</c>가 생긴다.
        /// </summary>
        public static string RegenerateFromJson(string jsonPath, string overridesJson)
        {
            var src = LoadRecord(jsonPath) ?? throw new FileNotFoundException("기록이 없다", jsonPath);
            var o = string.IsNullOrEmpty(overridesJson) ? new ShotOverrides() : JsonUtility.FromJson<ShotOverrides>(overridesJson);
            var r = JsonUtility.FromJson<ShotRecord>(JsonUtility.ToJson(src));

            bool face = r.stage == "face";
            if (!string.IsNullOrWhiteSpace(o.addTags))
            {
                if (face) r.facePrompt = Join(r.facePrompt, o.addTags);
                else
                {
                    r.prompt = Join(r.prompt, o.addTags);
                    if (r.faceDenoise > 0f) r.facePrompt = Join(r.facePrompt, o.addTags); // 기준 그림도 얼굴을 한 번 다듬는다(QA BUG-5)
                }
                r.addTags = Join(r.addTags, o.addTags);
            }
            if (!string.IsNullOrWhiteSpace(o.addNegative))
            {
                if (face) r.faceNegative = Join(r.faceNegative, o.addNegative);
                else { r.negative = Join(r.negative, o.addNegative); r.faceNegative = Join(r.faceNegative, o.addNegative); }
                r.addNegative = Join(r.addNegative, o.addNegative);
            }
            if (o.seed >= 0) r.seed = o.seed;
            if (o.denoise >= 0f) r.denoise = o.denoise;
            if (o.faceDenoise >= 0f) r.faceDenoise = o.faceDenoise;
            if (o.cannyWeight >= 0f) r.cannyWeight = o.cannyWeight;
            if (o.depthWeight >= 0f) r.depthWeight = o.depthWeight;
            if (!string.IsNullOrEmpty(o.memo)) r.memo = o.memo;
            r.createdAt = DateTime.Now.ToString("s");

            string stem = Path.GetFileNameWithoutExtension(src.outputPath);
            int cut = stem.LastIndexOf("_r", StringComparison.Ordinal);
            if (cut > 0 && stem.Length - cut == 8) stem = stem.Substring(0, cut); // 앞선 재생성 꼬리표는 떼고 새로 붙인다
            r.outputPath = Path.Combine(Path.GetDirectoryName(src.outputPath), $"{stem}_r{DateTime.Now:HHmmss}.png");

            _ = RunRegenerate(r);
            return r.outputPath;
        }

        private static async Task RunRegenerate(ShotRecord r)
        {
            string errPath = Path.ChangeExtension(r.outputPath, ".error.txt");
            try
            {
                string err = await ShotWebUiClient.EnsureReadyAsync(LoadProfileForRegenerate(), null, CancellationToken.None);
                if (err != null) throw new Exception(err);
                if (string.IsNullOrEmpty(r.cannyModel)) r.cannyModel = ShotWebUiClient.CannyModel;
                if (string.IsNullOrEmpty(r.depthModel)) r.depthModel = ShotWebUiClient.DepthModel;
                await GenerateAsync(r, CancellationToken.None);
                Debug.Log($"[Shot Studio] 재생성 완료: {r.outputPath}");
            }
            catch (Exception e)
            {
                File.WriteAllText(errPath, e.ToString());
                Debug.LogError($"[Shot Studio] 재생성 실패: {e.Message}");
            }
        }

        private static ShotStyleProfile LoadProfileForRegenerate() => ShotStudioAssets.LoadOrCreateProfile();

        // ---------- 유틸 ----------

        private static string B64(string path) => Convert.ToBase64String(File.ReadAllBytes(path));

        public static string Join(params string[] parts) =>
            string.Join(", ", parts.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().Trim(',').Trim()));

        public static string Safe(string name)
        {
            foreach (char ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch, '_');
            return name.Replace(' ', '_');
        }
    }

    /// <summary>
    /// 단색 배경으로 그린 그림에서 배경 칸을 찾는다 — 가장자리 색(중앙값)과 가까운 픽셀을 가장자리부터 이어 칠한다.
    /// 인물 안쪽의 비슷한 색(흰 셔츠 등)은 외곽선에 막혀 배경이 되지 않는다.
    /// </summary>
    internal static class ShotMask
    {
        private const int Tolerance = 28; // 채널별 최대 차(0~255)
        private const int PocketTolerance = 16; // 갇힌 틈은 더 엄격하게 — 피부 · 밴드가 배경이 되지 않게
        private const int MinPocket = 40;
        private const int Grow = 2;       // 배경을 인물 쪽으로 넓히는 픽셀 — 외곽 안티에일리어스 띠를 없앤다
        private static readonly Color32 Paper = new Color32(204, 199, 184, 255); // ShotStyleProfile.renderBackground

        // ponytail: 색 기반 채우기 — 외곽선이 끊기면 새어 들어간다. 부족하면 rembg 같은 배경 제거 모델로 바꾼다.
        public static bool[] Background(Color32[] px, int w, int h, Color32[] renderPx)
        {
            var border = new List<Color32>();
            for (int x = 0; x < w; x++) { border.Add(px[x]); border.Add(px[(h - 1) * w + x]); }
            for (int y = 0; y < h; y++) { border.Add(px[y * w]); border.Add(px[y * w + w - 1]); }
            var bg = new Color32(Median(border, c => c.r), Median(border, c => c.g), Median(border, c => c.b), 255);

            var isBg = new bool[w * h];
            var q = new Queue<int>();
            void Try(int i) { if (!isBg[i] && Near(px[i], bg)) { isBg[i] = true; q.Enqueue(i); } }
            for (int x = 0; x < w; x++) { Try(x); Try((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { Try(y * w); Try(y * w + w - 1); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                if (x > 0) Try(i - 1);
                if (x < w - 1) Try(i + 1);
                if (y > 0) Try(i - w);
                if (y < h - 1) Try(i + w);
            }

            // 머리끈 고리 · 머리칼 사이처럼 외곽선에 갇힌 종이색 틈 — Unity 렌더에서도 배경인 틈만 배경이다(눈 흰자 · 셔츠는 렌더에선 인물이다).
            if (renderPx != null && renderPx.Length == px.Length)
            {
                var renderBg = renderPx[0];
                var seen = (bool[])isBg.Clone();
                var comp = new List<int>();
                for (int s = 0; s < px.Length; s++)
                {
                    if (seen[s] || !Near(px[s], bg, PocketTolerance)) continue;
                    comp.Clear(); seen[s] = true; q.Enqueue(s);
                    while (q.Count > 0)
                    {
                        int i = q.Dequeue(), x = i % w, y = i / w; comp.Add(i);
                        void Visit(int n) { if (!seen[n] && Near(px[n], bg, PocketTolerance)) { seen[n] = true; q.Enqueue(n); } }
                        if (x > 0) Visit(i - 1);
                        if (x < w - 1) Visit(i + 1);
                        if (y > 0) Visit(i - w);
                        if (y < h - 1) Visit(i + w);
                    }
                    if (comp.Count < MinPocket) continue;
                    int hits = 0;
                    foreach (int i in comp) if (Near(renderPx[i], renderBg, 6)) hits++;
                    if (hits * 10 >= comp.Count * 6) foreach (int i in comp) isBg[i] = true;
                }
            }

            for (int g = 0; g < Grow; g++)
            {
                var prev = (bool[])isBg.Clone();
                for (int i = 0; i < isBg.Length; i++)
                {
                    if (prev[i]) continue;
                    int x = i % w, y = i / w;
                    isBg[i] = (x > 0 && prev[i - 1]) || (x < w - 1 && prev[i + 1]) || (y > 0 && prev[i - w]) || (y < h - 1 && prev[i + w]);
                }
            }
            return isBg;
        }

        /// <summary>인페인트 마스크 PNG — 흰색 = 배경(다시 그릴 칸).</summary>
        public static byte[] BackgroundMask(byte[] png, byte[] renderPng) => Map(png, renderPng, (c, bg) => bg ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255));

        public static byte[] ToTransparent(byte[] png, byte[] renderPng) => Map(png, renderPng, (c, bg) => bg ? new Color32(0, 0, 0, 0) : c);

        /// <summary>알파를 종이색 위에 얹는다(얼굴 다시 그리기 입력용).</summary>
        public static byte[] Flatten(byte[] png) => Map(png, null, (c, bg) =>
        {
            float a = c.a / 255f;
            return new Color32((byte)(c.r * a + Paper.r * (1 - a)), (byte)(c.g * a + Paper.g * (1 - a)), (byte)(c.b * a + Paper.b * (1 - a)), 255);
        }, findBackground: false);

        private static byte[] Map(byte[] png, byte[] renderPng, Func<Color32, bool, Color32> f, bool findBackground = true)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Color32[] renderPx = null;
                if (renderPng != null) { tex.LoadImage(renderPng); renderPx = tex.GetPixels32(); }
                tex.LoadImage(png);
                int w = tex.width, h = tex.height;
                var px = tex.GetPixels32();
                var bgMask = findBackground ? Background(px, w, h, renderPx) : null;
                for (int i = 0; i < px.Length; i++) px[i] = f(px[i], bgMask != null && bgMask[i]);
                tex.SetPixels32(px);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        private static bool Near(Color32 a, Color32 b, int tol = Tolerance) =>
            Math.Abs(a.r - b.r) <= tol && Math.Abs(a.g - b.g) <= tol && Math.Abs(a.b - b.b) <= tol;

        private static byte Median(List<Color32> list, Func<Color32, byte> ch)
        {
            var v = list.Select(ch).OrderBy(b => b).ToList();
            return v[v.Count / 2];
        }
    }
}
