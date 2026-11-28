using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace ShotStudio
{
    /// <summary>
    /// Character Shot Studio — 자세(라이브러리 · 프레임 · 다듬기) · 카메라 · 표정을 골라 캡처 → 로컬 WebUI 생성 → 저장.
    /// 설계: docs/CharacterShotStudio/Plan_CharacterShotStudio.md · 규칙: docs/ArtDirection/ArtDirection.md
    /// </summary>
    public sealed class CharacterShotStudioWindow : EditorWindow
    {
        private const int StripCount = 8;
        private const int ThumbW = 72, ThumbH = 96;

        private ShotStyleProfile profile;
        private PoseLibrary library;
        private ShotPoser poser;
        private ShotPoser thumbPoser;

        [SerializeField] private PoseBookmark shot = new PoseBookmark();
        [SerializeField] private int folderIndex;
        [SerializeField] private string search = "";
        [SerializeField] private List<string> checkedExpressions = new List<string> { "무표정" };
        [SerializeField] private string gaze = "정면";
        [SerializeField] private List<string> checkedModifiers = new List<string>();
        [SerializeField] private int expressionPreview = -1;

        private AnimationClip[] clips = new AnimationClip[0];
        private readonly Dictionary<string, Texture2D> thumbs = new Dictionary<string, Texture2D>();
        private readonly Queue<(string key, AnimationClip clip, float time)> thumbQueue = new Queue<(string, AnimationClip, float)>();
        private Texture2D previewTex;
        private bool previewDirty = true;
        private Vector2 libScroll, rightScroll, resultScroll;

        private CancellationTokenSource cts;
        private string progress = "";
        private readonly List<string> results = new List<string>();
        private readonly Dictionary<string, string> memos = new Dictionary<string, string>();
        private readonly Dictionary<string, Texture2D> resultTex = new Dictionary<string, Texture2D>();

        [MenuItem("Tools/Character Shot Studio")]
        public static void Open() => GetWindow<CharacterShotStudioWindow>("Shot Studio").minSize = new Vector2(1100, 680);

        private void OnEnable()
        {
            profile = ShotStudioAssets.LoadOrCreateProfile();
            library = ShotStudioAssets.LoadOrCreateLibrary();
            poser = new ShotPoser();
            thumbPoser = new ShotPoser();
            if (shot.prefab == null && profile.characters.Length > 0) ResetToStand(profile.characters[0].prefab, ShotCamera.Full, 0f);
            RefreshClips();
            EditorApplication.update += Tick;
            _ = CheckWebUi();
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            cts?.Cancel();
            poser?.Dispose(); thumbPoser?.Dispose();
            foreach (var t in thumbs.Values) DestroyImmediate(t);
            foreach (var t in resultTex.Values) DestroyImmediate(t);
            thumbs.Clear(); resultTex.Clear();
            if (previewTex != null) DestroyImmediate(previewTex);
        }

        private async System.Threading.Tasks.Task CheckWebUi()
        {
            bool up = await ShotWebUiClient.IsUpAsync();
            progress = up ? "WebUI 켜져 있음" : "WebUI 꺼져 있음 — 생성할 때 자동으로 켠다";
            Repaint();
        }

        // 썸네일은 한 틱에 몇 장만 굽는다 — 창이 멈추지 않게.
        private void Tick()
        {
            int budget = 3;
            bool any = false;
            while (budget-- > 0 && thumbQueue.Count > 0)
            {
                var (key, clip, time) = thumbQueue.Dequeue();
                if (thumbs.ContainsKey(key) || shot.prefab == null) continue;
                thumbPoser.SetCharacter(shot.prefab, profile.weaponKeywords);
                thumbPoser.SetWeaponVisible(shot.showWeapon);
                thumbPoser.Pose(clip, time, 0f, 0f, 0f);
                thumbs[key] = thumbPoser.Render(profile.Camera(ShotCamera.Full), 0f, 0f, 1f, ThumbW, ThumbH, profile.renderBackground);
                any = true;
            }
            if (any) Repaint();
        }

        /// <summary>프리셋이 각도를 정하면(초상화) 각도 · 높이 · 줌을 그 값으로.</summary>
        private void ApplyPresetAngle()
        {
            var def = profile.Camera(shot.camera);
            if (!def.applyAngle) return;
            shot.yaw = def.yaw; shot.pitch = def.pitch; shot.zoom = def.zoom;
            previewDirty = true;
        }

        /// <summary>서 있기 자세로 되돌린다. 배경 · 추가 태그 · 시드는 지금 값을 유지한다(QA Trivial).</summary>
        private void ResetToStand(GameObject prefab, ShotCamera camera, float yaw)
        {
            var keep = shot;
            shot = new PoseBookmark
            {
                name = camera == ShotCamera.Torso ? "토르소" : "서있기",
                prefab = prefab, clip = profile.standClip, time = profile.standTime,
                camera = camera, yaw = yaw, showWeapon = camera == ShotCamera.Full,
            };
            ApplyPresetAngle();
            if (keep != null)
            {
                shot.background = keep.background; shot.backgroundPrompt = keep.backgroundPrompt; shot.transparent = keep.transparent;
                shot.extraTags = keep.extraTags; shot.extraNegative = keep.extraNegative; shot.seed = keep.seed;
            }
            previewDirty = true;
        }

        private void RefreshClips()
        {
            string folder = library.folders.Count > 0 ? library.folders[Mathf.Clamp(folderIndex, 0, library.folders.Count - 1)] : null;
            clips = folder != null ? ShotStudioAssets.ClipsIn(folder) : new AnimationClip[0];
        }

        private Texture2D Thumb(AnimationClip clip, float time)
        {
            string key = $"{shot.prefab?.GetInstanceID()}_{shot.showWeapon}_{clip.GetInstanceID()}_{time:0.000}";
            if (thumbs.TryGetValue(key, out var t)) return t;
            if (!thumbQueue.Any(q => q.key == key)) thumbQueue.Enqueue((key, clip, time));
            return null;
        }

        private void OnGUI()
        {
            DrawTopBar();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(330))) DrawLibrary();
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true))) DrawPose();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(340))) DrawGenerate();
            }
        }

        // ---------- 위 ----------

        private void DrawTopBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label($"WebUI: {ShotWebUiClient.Status}", EditorStyles.miniLabel, GUILayout.Width(260));
                if (GUILayout.Button("WebUI 경로", EditorStyles.toolbarButton, GUILayout.Width(80)))
                {
                    string dir = EditorUtility.OpenFolderPanel("WebUI(reForge) 설치 폴더", ShotWebUiClient.InstallDir, "");
                    if (!string.IsNullOrEmpty(dir)) ShotWebUiClient.InstallDir = dir;
                }
                if (GUILayout.Button("출력 폴더", EditorStyles.toolbarButton, GUILayout.Width(70)))
                {
                    Directory.CreateDirectory(ShotGenerator.OutputRoot);
                    EditorUtility.RevealInFinder(ShotGenerator.OutputRoot);
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(cts != null))
                {
                    if (GUILayout.Button("토르소 바로 뽑기", EditorStyles.toolbarButton, GUILayout.Width(110)))
                    {
                        ResetToStand(shot.prefab, ShotCamera.Torso, profile.torsoYaw);
                        Generate();
                    }
                }
            }
        }

        // ---------- 왼쪽: 캐릭터 · 라이브러리 · 북마크 ----------

        private void DrawLibrary()
        {
            EditorGUILayout.LabelField("캐릭터", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var c in profile.characters)
                {
                    if (c.prefab == null) continue;
                    bool on = shot.prefab == c.prefab;
                    if (GUILayout.Toggle(on, c.id, "Button") && !on) { shot.prefab = c.prefab; previewDirty = true; thumbs.Clear(); }
                }
            }
            var other = (GameObject)EditorGUILayout.ObjectField("프리팹", shot.prefab, typeof(GameObject), false);
            if (other != shot.prefab) { shot.prefab = other; previewDirty = true; thumbs.Clear(); }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("포즈 라이브러리", EditorStyles.boldLabel);
            var names = library.folders.Select(FolderLabel).ToArray();
            int fi = EditorGUILayout.Popup(folderIndex, names);
            if (fi != folderIndex) { folderIndex = fi; RefreshClips(); }
            search = EditorGUILayout.TextField("검색", search);

            libScroll = EditorGUILayout.BeginScrollView(libScroll, GUILayout.Height(320));
            var shown = clips.Where(c => string.IsNullOrEmpty(search) || c.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            int cols = 4;
            for (int i = 0; i < shown.Length; i += cols)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int j = i; j < Mathf.Min(i + cols, shown.Length); j++)
                    {
                        var c = shown[j];
                        var tex = Thumb(c, c.length * 0.5f);
                        var content = new GUIContent(tex, c.name);
                        var style = shot.clip == c ? EditorStyles.helpBox : GUIStyle.none;
                        using (new EditorGUILayout.VerticalScope(style, GUILayout.Width(ThumbW + 4)))
                        {
                            if (GUILayout.Button(content, GUILayout.Width(ThumbW), GUILayout.Height(ThumbH)))
                            { shot.clip = c; shot.time = c.length * 0.5f; previewDirty = true; }
                            GUILayout.Label(Short(c.name), EditorStyles.miniLabel, GUILayout.Width(ThumbW));
                        }
                    }
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("자세 북마크", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                shot.name = EditorGUILayout.TextField(shot.name);
                if (GUILayout.Button("저장", GUILayout.Width(50)))
                {
                    shot.expressions = checkedExpressions.ToArray(); shot.gaze = gaze; shot.modifiers = checkedModifiers.ToArray();
                    Undo.RecordObject(library, "Save Pose Bookmark");
                    int at = library.bookmarks.FindIndex(b => b.name == shot.name);
                    if (at >= 0) library.bookmarks[at] = shot.Clone(); else library.bookmarks.Add(shot.Clone());
                    EditorUtility.SetDirty(library); AssetDatabase.SaveAssetIfDirty(library);
                }
            }
            foreach (var b in library.bookmarks.ToArray())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(b.name, EditorStyles.miniButtonLeft)) LoadBookmark(b);
                    if (GUILayout.Button("x", EditorStyles.miniButtonRight, GUILayout.Width(20)))
                    {
                        Undo.RecordObject(library, "Delete Pose Bookmark");
                        library.bookmarks.Remove(b);
                        EditorUtility.SetDirty(library); AssetDatabase.SaveAssetIfDirty(library);
                    }
                }
            }
        }

        private void LoadBookmark(PoseBookmark b)
        {
            shot = b.Clone();
            if (shot.expressions != null && shot.expressions.Length > 0) checkedExpressions = shot.expressions.ToList();
            if (!string.IsNullOrEmpty(shot.gaze)) gaze = shot.gaze;
            if (shot.modifiers != null) checkedModifiers = shot.modifiers.ToList();
            previewDirty = true;
        }

        /// <summary>폴더 팝업 이름 — 마지막 두 조각("Dialogue_Anims/Animations"). 마지막 하나만이면 어느 폴더인지 모른다.</summary>
        private static string FolderLabel(string f)
        {
            var parts = f.TrimEnd('/').Split('/');
            return parts.Length >= 2 ? $"{parts[parts.Length - 2]}/{parts[parts.Length - 1]}" : f;
        }

        private static string Short(string s) => s.Replace("Talking_", "").Replace("HandGesture", "G");

        // ---------- 가운데: 프리뷰 · 프레임 · 다듬기 · 카메라 ----------

        private void DrawPose()
        {
            EditorGUI.BeginChangeCheck();

            var cam = profile.Camera(shot.camera);
            float h = Mathf.Max(position.height - 330f, 240f);
            float w = h * cam.width / cam.height;
            Rect r = GUILayoutUtility.GetRect(w, h, GUILayout.ExpandWidth(true));
            Rect img = new Rect(r.center.x - w * 0.5f, r.y, w, h);
            if (previewDirty || previewTex == null) RenderPreview(Mathf.RoundToInt(w), Mathf.RoundToInt(h));
            if (previewTex != null) GUI.DrawTexture(img, previewTex, ScaleMode.ScaleToFit);
            else EditorGUI.LabelField(img, "캐릭터를 고르세요", EditorStyles.centeredGreyMiniLabel);

            if (shot.clip != null)
            {
                // 프레임 띠
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    for (int i = 0; i < StripCount; i++)
                    {
                        float t = shot.clip.length * i / (StripCount - 1);
                        var tex = Thumb(shot.clip, t);
                        if (GUILayout.Button(new GUIContent(tex, $"{t:0.00}s"), GUILayout.Width(ThumbW * 0.8f), GUILayout.Height(ThumbH * 0.8f)))
                            shot.time = t;
                    }
                    GUILayout.FlexibleSpace();
                }
                float fr = shot.clip.frameRate > 0 ? shot.clip.frameRate : 30f;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(shot.clip.name, EditorStyles.miniBoldLabel, GUILayout.Width(220));
                    if (GUILayout.Button("-1f", GUILayout.Width(34))) shot.time = Mathf.Max(0f, shot.time - 1f / fr);
                    shot.time = GUILayout.HorizontalSlider(shot.time, 0f, shot.clip.length);
                    if (GUILayout.Button("+1f", GUILayout.Width(34))) shot.time = Mathf.Min(shot.clip.length, shot.time + 1f / fr);
                    GUILayout.Label($"{shot.time * fr:0}f", GUILayout.Width(40));
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    shot.headYaw = EditorGUILayout.Slider("고개 좌우", shot.headYaw, -1f, 1f);
                    shot.headPitch = EditorGUILayout.Slider("고개 상하", shot.headPitch, -1f, 1f);
                    shot.spineTwist = EditorGUILayout.Slider("상체 비틀기", shot.spineTwist, -1f, 1f);
                    shot.showWeapon = EditorGUILayout.Toggle("칼 보이기", shot.showWeapon);
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    var picked = (ShotCamera)GUILayout.Toolbar((int)shot.camera, new[] { "얼굴", "상반신", "토르소", "전신", "초상화" });
                    if (picked != shot.camera) { shot.camera = picked; ApplyPresetAngle(); }
                    shot.yaw = EditorGUILayout.Slider("각도", shot.yaw, -180f, 180f);
                    shot.pitch = EditorGUILayout.Slider("높이", shot.pitch, -30f, 30f);
                    shot.zoom = EditorGUILayout.Slider("줌", shot.zoom, 0.5f, 2f);
                    if (GUILayout.Button("서 있기로 되돌리기")) ResetToStand(shot.prefab, shot.camera, shot.yaw);
                }
            }

            if (EditorGUI.EndChangeCheck()) previewDirty = true;
        }

        private void ApplyPose(ShotPoser p, VrmWeight[] expression)
        {
            p.SetCharacter(shot.prefab, profile.weaponKeywords);
            p.SetWeaponVisible(shot.showWeapon);
            p.Pose(shot.clip, shot.time, shot.headYaw, shot.headPitch, shot.spineTwist);
            p.SetExpression(expression);
        }

        private VrmWeight[] PreviewExpression()
        {
            string name = expressionPreview >= 0 && expressionPreview < profile.expressions.Length
                ? profile.expressions[expressionPreview].name
                : checkedExpressions.Count == 1 ? checkedExpressions[0] : "무표정";
            return profile.Expression(name)?.vrm;
        }

        private void RenderPreview(int w, int h)
        {
            previewDirty = false;
            if (previewTex != null) DestroyImmediate(previewTex);
            previewTex = null;
            if (shot.prefab == null) return;
            ApplyPose(poser, PreviewExpression());
            previewTex = poser.Render(profile.Camera(shot.camera), shot.yaw, shot.pitch, shot.zoom, Mathf.Max(w, 64), Mathf.Max(h, 64), profile.renderBackground);
        }

        // ---------- 오른쪽: 표정 · 배경 · 생성 · 결과 ----------

        private void DrawGenerate()
        {
            rightScroll = EditorGUILayout.BeginScrollView(rightScroll);
            var entry = profile.Character(shot.prefab);
            bool hasFace = entry == null || entry.hasFace;

            EditorGUILayout.LabelField("표정 (여러 개 = 한 번에 차분)", EditorStyles.boldLabel);
            if (!hasFace) EditorGUILayout.HelpBox("얼굴이 가려진 인물(가면) — 표정 · 시선 · 덧붙임은 적용되지 않는다. 기준 그림 한 장만 뽑는다.", MessageType.None);
            using (new EditorGUI.DisabledScope(!hasFace))
            {
                for (int i = 0; i < profile.expressions.Length; i += 3)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int j = i; j < Mathf.Min(i + 3, profile.expressions.Length); j++)
                        {
                            var e = profile.expressions[j];
                            bool on = checkedExpressions.Contains(e.name);
                            bool next = GUILayout.Toggle(on, e.name, "Button", GUILayout.Width(104));
                            if (next != on)
                            {
                                if (next) checkedExpressions.Add(e.name); else checkedExpressions.Remove(e.name);
                                expressionPreview = j; previewDirty = true;
                            }
                        }
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("전부")) checkedExpressions = profile.expressions.Select(e => e.name).ToList();
                    if (GUILayout.Button("비우기")) checkedExpressions.Clear();
                }

                EditorGUILayout.LabelField("시선", EditorStyles.boldLabel);
                int gi = Array.FindIndex(profile.gazes, g => g.name == gaze);
                int ng = GUILayout.SelectionGrid(gi, profile.gazes.Select(g => g.name).ToArray(), 5);
                if (ng != gi && ng >= 0) gaze = profile.gazes[ng].name;

                EditorGUILayout.LabelField("덧붙임", EditorStyles.boldLabel);
                for (int i = 0; i < profile.modifiers.Length; i += 3)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int j = i; j < Mathf.Min(i + 3, profile.modifiers.Length); j++)
                        {
                            var m = profile.modifiers[j];
                            bool on = checkedModifiers.Contains(m.name);
                            if (GUILayout.Toggle(on, m.name, "Button", GUILayout.Width(104)) != on)
                            { if (on) checkedModifiers.Remove(m.name); else checkedModifiers.Add(m.name); }
                        }
                    }
                }
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("배경", EditorStyles.boldLabel);
            shot.transparent = EditorGUILayout.Toggle("배경 투명", shot.transparent);
            using (new EditorGUI.DisabledScope(shot.transparent))
            {
                shot.background = EditorGUILayout.Toggle("배경 넣기", shot.background);
                if (shot.background) shot.backgroundPrompt = EditorGUILayout.TextField(shot.backgroundPrompt);
            }
            EditorGUILayout.LabelField("추가 태그");
            shot.extraTags = EditorGUILayout.TextField(shot.extraTags);
            EditorGUILayout.LabelField("추가 부정 태그");
            shot.extraNegative = EditorGUILayout.TextField(shot.extraNegative);

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(cts != null || shot.prefab == null))
                    if (GUILayout.Button("생성", GUILayout.Height(30))) Generate();
                using (new EditorGUI.DisabledScope(cts == null))
                    if (GUILayout.Button("취소", GUILayout.Height(30), GUILayout.Width(60))) cts.Cancel();
            }
            EditorGUILayout.LabelField(progress, EditorStyles.wordWrappedMiniLabel);

            DrawResults();
            EditorGUILayout.EndScrollView();
        }

        private void DrawResults()
        {
            if (results.Count == 0) return;
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("결과", EditorStyles.boldLabel);
            foreach (var path in results.ToArray())
            {
                if (!File.Exists(path)) continue;
                if (!resultTex.TryGetValue(path, out var tex) || tex == null)
                {
                    tex = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                    tex.LoadImage(File.ReadAllBytes(path));
                    resultTex[path] = tex;
                }
                float tw = 300f, th = tw * tex.height / Mathf.Max(tex.width, 1);
                Rect r = GUILayoutUtility.GetRect(tw, th, GUILayout.ExpandWidth(false));
                GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                EditorGUILayout.LabelField(Path.GetFileName(path), EditorStyles.miniLabel);

                memos.TryGetValue(path, out string memo);
                string next = EditorGUILayout.TextField("메모", memo ?? "");
                if (next != (memo ?? ""))
                {
                    memos[path] = next;
                    var rec = ShotGenerator.LoadRecord(path);
                    if (rec != null) { rec.memo = next; ShotGenerator.SaveRecord(rec); }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("폴더에서 보기", EditorStyles.miniButtonLeft)) EditorUtility.RevealInFinder(path);
                    if (GUILayout.Button("프로젝트로 가져오기", EditorStyles.miniButtonMid))
                    {
                        string dest = ShotGenerator.ImportToProject(path);
                        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(dest));
                    }
                    if (GUILayout.Button("초상 세트에 등록", EditorStyles.miniButtonMid)) RegisterPortrait(path);
                    if (GUILayout.Button("Claude에게 맡기기", EditorStyles.miniButtonRight))
                    {
                        memos.TryGetValue(path, out string m);
                        EditorGUIUtility.systemCopyBuffer =
                            $"Shot Studio 결과 `{path}`를 보고 \"{(string.IsNullOrEmpty(m) ? "(원하는 점을 적어 주세요)" : m)}\"대로 고쳐서 다시 뽑아줘. " +
                            $"설정은 같은 이름 `.json`, 재생성은 `ShotStudio.ShotGenerator.RegenerateFromJson`.";
                        ShowNotification(new GUIContent("요청 문장을 복사했습니다 — Claude Code에 붙여 넣으세요"));
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("추가 태그를 북마크에 저장", EditorStyles.miniButtonLeft)) SaveRecordToBookmark(path);
                    if (GUILayout.Button("추가 태그를 표정에 저장", EditorStyles.miniButtonRight)) SaveRecordToExpression(path);
                }
                EditorGUILayout.Space(4);
            }
        }

        /// <summary>재생성으로 다듬은 값(추가 태그 · 시드)을 지금 자세에 들인다 — 북마크 [저장]으로 굳힌다.</summary>
        private void SaveRecordToBookmark(string path)
        {
            var rec = ShotGenerator.LoadRecord(path);
            if (rec == null) return;
            shot.extraTags = rec.addTags; shot.extraNegative = rec.addNegative; shot.seed = rec.seed;
            ShowNotification(new GUIContent("지금 자세에 들였습니다 — 왼쪽 [저장]으로 북마크에 남기세요"));
        }

        private void SaveRecordToExpression(string path)
        {
            var rec = ShotGenerator.LoadRecord(path);
            var e = rec != null ? profile.Expression(rec.expression) : null;
            if (e == null || string.IsNullOrWhiteSpace(rec.addTags)) { ShowNotification(new GUIContent("표정 결과에 추가 태그가 없습니다")); return; }
            Undo.RecordObject(profile, "Save Expression Tags");
            e.tags = ShotGenerator.Join(e.tags, rec.addTags);
            EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile);
            ShowNotification(new GUIContent($"'{e.name}' 표정 태그에 더했습니다 — ArtDirection.md도 맞춰 주세요"));
        }

        /// <summary>
        /// 대사 초상(docs/DialogPortrait) — 프로젝트로 가져와 인물 초상 세트의 그 표정 칸에 넣는다(같은 표정이면 교체).
        /// 표정 이름은 기록(.json)의 expression, 비었으면(기준 그림) 세트의 기본 표정.
        /// </summary>
        private void RegisterPortrait(string pngPath)
        {
            var rec = ShotGenerator.LoadRecord(pngPath);
            if (rec == null || string.IsNullOrEmpty(rec.character)) { ShowNotification(new GUIContent("기록(.json)이 없어 인물을 모릅니다")); return; }
            string dest = ShotGenerator.ImportToProject(pngPath);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(dest);
            // 기록의 표정이 비면 파일 이름 끝 조각(…_{표정}.png), 그것도 base면 세트의 기본 표정
            string tail = System.IO.Path.GetFileNameWithoutExtension(pngPath).Split('_').Last();
            string expr = !string.IsNullOrEmpty(rec.expression) ? rec.expression : (tail == "base" ? "" : tail);
            string setPath = DialogPortraitTools.Register(rec.character, expr, sprite);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<PortraitSet>(setPath));
            ShowNotification(new GUIContent($"'{rec.character}' 초상 세트에 '{(string.IsNullOrEmpty(expr) ? "기본 표정" : expr)}' 등록"));
        }

        // ---------- 생성 ----------

        private async void Generate()
        {
            if (shot.prefab == null || cts != null) return;
            var entry = profile.Character(shot.prefab);
            var exprs = profile.expressions.Where(e => checkedExpressions.Contains(e.name)).ToList();
            var cam = profile.Camera(shot.camera);

            // 표정이 하나면 렌더도 그 VRM 표정, 여러 개면 무표정 렌더(얼굴은 차분 단계가 그린다).
            ApplyPose(poser, exprs.Count == 1 ? exprs[0].vrm : profile.Expression("무표정")?.vrm);
            var tex = poser.Render(cam, shot.yaw, shot.pitch, shot.zoom, cam.width, cam.height, profile.renderBackground);
            var job = new ShotJob
            {
                profile = profile, character = entry, bookmark = shot.Clone(), renderPng = tex.EncodeToPNG(),
                expressions = exprs,
                gaze = ShotStyleProfile.Find(profile.gazes, gaze),
                modifiers = profile.modifiers.Where(m => checkedModifiers.Contains(m.name)).ToList(),
            };
            DestroyImmediate(tex);
            previewDirty = true;

            cts = new CancellationTokenSource();
            try
            {
                int at = 0;
                await ShotGenerator.RunAsync(job, s => { progress = s; Repaint(); }, cts.Token,
                    path => { results.Insert(at++, path); Repaint(); });
            }
            catch (OperationCanceledException) { progress = "취소했습니다"; }
            catch (Exception e) { progress = "실패: " + e.Message; Debug.LogError("[Shot Studio] " + e); }
            finally { cts.Dispose(); cts = null; Repaint(); }
        }

        /// <summary>CLI · 테스트용 — 창 없이 지정 상태로 한 번 생성한다. 비동기, 결과는 출력 폴더.</summary>
        public static void GenerateHeadless(GameObject prefab, ShotCamera camera, float yaw, string[] expressions, string gazeName, bool background = false, bool transparent = false)
        {
            var w = GetWindow<CharacterShotStudioWindow>("Shot Studio");
            w.ResetToStand(prefab, camera, yaw);
            w.checkedExpressions = expressions?.ToList() ?? new List<string>();
            w.gaze = gazeName;
            w.shot.background = background;
            w.shot.transparent = transparent;
            w.Generate();
        }
    }
}
