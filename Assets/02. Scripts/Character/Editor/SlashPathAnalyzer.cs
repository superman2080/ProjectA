using System.Collections.Generic;
using System.Linq;
using System.Text;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 클립 하나의 칼끝 궤적을 뽑아 <see cref="SlashPath"/>에 넘기고, 결과를 라벨·마크로 남기는 에디터 쪽 절반(docs/SlashPathAnalyzer).
///
/// <para><b>무기 본 커브가 없으면 먼저 굽는다</b>(<see cref="WeaponBoneBaker.Bake"/>) — 커브 없이는 칼이 바인드 포즈에
/// 얼어붙어 궤적이 전부 정지로 읽힌다. 굽기 여부는 부르는 쪽이 확인 창으로 정한다(<see cref="ConfirmBake"/>).</para>
///
/// <para>입구가 셋이다 — <c>Pattern Studio › 1 클립 준비</c>(폴더 일괄) · Key Slash Tool · Beat Clip Tool의 <c>자동 임팩트</c>.
/// 노브·리그·참조 클립은 여기 <see cref="EditorPrefs"/> 한 벌을 같이 쓴다.</para>
/// </summary>
public static class SlashPathAnalyzer
{
    public const string DefaultPlayerPath = "Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab";
    public const string DefaultReferencePath = "Assets/05. Animations/Actions/Attack/Swipe_9To1.anim";
    public const int SampleFps = 120;

    public const string LabelKeyPrefix = "SlashKey";
    public const string LabelMulti = "SlashMulti";
    public const string LabelNone = "SlashNone";

    private const string PrefsPrefix = "SlashPathAnalyzer.";
    private const string PelvisName = "pelvis";
    private const string WeaponName = "add_weapon_r";

    public enum BakeState { Baked, BakedNow, NotBaked }

    /// <summary>클립 하나의 분석 결과(표 한 줄).</summary>
    public sealed class Report
    {
        public AnimationClip Clip;
        public BakeState Bake;
        public SlashPath.Result Result = new SlashPath.Result();
        public float[] Times = System.Array.Empty<float>();
        /// <summary>골반·중심 높이를 뺀 칼끝(캐릭터 프레임). 썸네일이 그린다.</summary>
        public Vector3[] Path = System.Array.Empty<Vector3>();
        public string Error;
        /// <summary>런타임 경로(Apply Root Motion 꺼짐)에서 골반이 수평으로 가장 멀리 간 거리(m).</summary>
        public float PelvisDrift;
        /// <summary>
        /// 골반이 <see cref="DriftLimit"/>보다 멀리 가고 XZ 설정이 참조 클립과 다르다 — 수평 이동이 포즈에 구워져 골격이 앞으로 나간다.
        /// <b>설정만 보고 판정하지 않는다</b> — XZ가 구워져 있어도 원래 제자리인 클립(SlashCombo 실측 0.14m)이 있다.
        /// </summary>
        public bool RootDrifts;
        /// <summary>Loop Time이 참조 클립과 다르다(공격 클립이 루프면 트림 끝 뒤 마무리 대신 처음부터 다시 돈다).</summary>
        public bool LoopDiffers;

        public bool NeedsInPlace => RootDrifts || LoopDiffers;

        public bool Ok => string.IsNullOrEmpty(Error);

        /// <summary>스윙별 키 — "1 → 9 → 1". 스윙 없음이면 "-".</summary>
        public string KeysText => Result.HasSwing ? string.Join(" → ", Result.Swings.Select(s => s.Key)) : "-";

        public string WarningsText
        {
            get
            {
                if (!Ok) return Error;
                if (!Result.HasSwing) return "스윙 없음";
                var list = new List<string>();
                if (RootDrifts) list.Add($"루트 이동 구워짐 ({PelvisDrift:0.0}m)");
                if (LoopDiffers) list.Add("루프 켜짐");
                if (Result.DroppedAfterImpact) list.Add("뒤에 뺀 칼질");
                if (Result.UsedSpeedRule) list.Add("속도 규칙");
                foreach (var s in Result.Swings)
                {
                    if (s.SlowImpact && !list.Contains("느린 임팩트")) list.Add("느린 임팩트");
                    if (s.Fallback && !list.Contains("폴백")) list.Add("폴백");
                    if (s.NearBoundary && !list.Contains("경계 방향")) list.Add("경계 방향");
                }
                return string.Join(" · ", list);
            }
        }
    }

    // ─────────────────────────── 설정(공용) ───────────────────────────

    public static GameObject PlayerPrefab
    {
        get => LoadPref<GameObject>("Player", DefaultPlayerPath);
        set => SavePref("Player", value);
    }

    public static AnimationClip ReferenceClip
    {
        get => LoadPref<AnimationClip>("Reference", DefaultReferencePath);
        set => SavePref("Reference", value);
    }

    public static SlashPath.Settings Settings
    {
        get
        {
            var d = SlashPath.Settings.Default;
            return new SlashPath.Settings
            {
                SwingThreshold = EditorPrefs.GetFloat(PrefsPrefix + "SwingThreshold", d.SwingThreshold),
                MinSwingDuration = EditorPrefs.GetFloat(PrefsPrefix + "MinSwingDuration", d.MinSwingDuration),
                MinTipSpeed = EditorPrefs.GetFloat(PrefsPrefix + "MinTipSpeed", d.MinTipSpeed),
                TeleportRatio = EditorPrefs.GetFloat(PrefsPrefix + "TeleportRatio", d.TeleportRatio),
                MainSwingRatio = EditorPrefs.GetFloat(PrefsPrefix + "MainSwingRatio", d.MainSwingRatio),
                StrikeReach = EditorPrefs.GetFloat(PrefsPrefix + "StrikeReach", d.StrikeReach),
                StrikeRadius = EditorPrefs.GetFloat(PrefsPrefix + "StrikeRadius", d.StrikeRadius),
                StrikeMinRatio = EditorPrefs.GetFloat(PrefsPrefix + "StrikeMinRatio", d.StrikeMinRatio),
                StabRatio = EditorPrefs.GetFloat(PrefsPrefix + "StabRatio", d.StabRatio),
                CenterHeight = EditorPrefs.GetFloat(PrefsPrefix + "CenterHeight", d.CenterHeight),
                SlowImpactRatio = EditorPrefs.GetFloat(PrefsPrefix + "SlowImpactRatio", d.SlowImpactRatio),
                BoundaryMargin = EditorPrefs.GetFloat(PrefsPrefix + "BoundaryMargin", d.BoundaryMargin),
            };
        }
        set
        {
            EditorPrefs.SetFloat(PrefsPrefix + "SwingThreshold", value.SwingThreshold);
            EditorPrefs.SetFloat(PrefsPrefix + "MinSwingDuration", value.MinSwingDuration);
            EditorPrefs.SetFloat(PrefsPrefix + "MinTipSpeed", value.MinTipSpeed);
            EditorPrefs.SetFloat(PrefsPrefix + "TeleportRatio", value.TeleportRatio);
            EditorPrefs.SetFloat(PrefsPrefix + "MainSwingRatio", value.MainSwingRatio);
            EditorPrefs.SetFloat(PrefsPrefix + "StrikeReach", value.StrikeReach);
            EditorPrefs.SetFloat(PrefsPrefix + "StrikeRadius", value.StrikeRadius);
            EditorPrefs.SetFloat(PrefsPrefix + "StrikeMinRatio", value.StrikeMinRatio);
            EditorPrefs.SetFloat(PrefsPrefix + "StabRatio", value.StabRatio);
            EditorPrefs.SetFloat(PrefsPrefix + "CenterHeight", value.CenterHeight);
            EditorPrefs.SetFloat(PrefsPrefix + "SlowImpactRatio", value.SlowImpactRatio);
            EditorPrefs.SetFloat(PrefsPrefix + "BoundaryMargin", value.BoundaryMargin);
        }
    }

    private static T LoadPref<T>(string key, string fallback) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(EditorPrefs.GetString(PrefsPrefix + key, fallback));

    private static void SavePref(string key, Object value) =>
        EditorPrefs.SetString(PrefsPrefix + key, value != null ? AssetDatabase.GetAssetPath(value) : string.Empty);

    // ─────────────────────────── 굽기 ───────────────────────────

    /// <summary>
    /// 굽기가 필요한 클립 목록을 보여 주고 확인받는다. 필요 없으면 묻지 않고 true.
    /// 클립 에셋을 수정하는 일이라(백업은 <c>Clip/_Backup</c>) 일괄이든 하나든 반드시 거친다.
    /// </summary>
    public static bool ConfirmBake(IList<AnimationClip> clips)
    {
        // FBX 내장 클립은 굽지 못하므로 목록에 안 넣는다(QA BUG-2) — 그 클립은 분석에서 오류 행이 된다.
        var missing = clips.Where(c => c != null && IsAnimAsset(c) && !WeaponBoneBaker.HasWeaponCurves(c)).ToList();
        if (missing.Count == 0) return true;

        var sb = new StringBuilder();
        sb.AppendLine($"무기 본(add_weapon_r) 커브가 없는 클립 {missing.Count}개를 굽습니다.");
        sb.AppendLine("굽지 않으면 칼이 멈춘 채로 읽혀 분석할 수 없습니다. 원본은 Clip/_Backup에 백업됩니다.");
        sb.AppendLine();
        foreach (var c in missing.Take(20)) sb.AppendLine("  " + c.name);
        if (missing.Count > 20) sb.AppendLine($"  … 외 {missing.Count - 20}개");

        return EditorUtility.DisplayDialog("무기 본 굽기", sb.ToString(), "굽고 분석", "굽지 않음");
    }

    // ─────────────────────────── 분석 ───────────────────────────

    /// <param name="bakeIfMissing">무기 커브가 없으면 굽는다. false면 그 클립은 오류로 남는다.</param>
    public static Report Analyze(AnimationClip clip, bool bakeIfMissing)
    {
        var report = new Report { Clip = clip };
        var prefab = PlayerPrefab;
        if (clip == null) { report.Error = "클립 없음"; return report; }
        if (prefab == null) { report.Error = "플레이어 프리팹 미지정"; return report; }

        report.Bake = WeaponBoneBaker.HasWeaponCurves(clip) ? BakeState.Baked : BakeState.NotBaked;
        if (report.Bake == BakeState.NotBaked)
        {
            if (!bakeIfMissing) { report.Error = "무기 커브 없음(굽기 안 함)"; return report; }
            if (!IsAnimAsset(clip)) { report.Error = "무기 커브 없음(FBX 내장 클립은 굽기 불가 — .anim으로 복제하세요)"; return report; }

            var reference = ReferenceClip;
            if (reference == null) { report.Error = "참조 클립 미지정 — 굽기 불가"; return report; }
            if (!WeaponBoneBaker.HasWeaponCurves(reference)) { report.Error = $"참조 클립 '{reference.name}'에도 무기 커브가 없음"; return report; }

            string log = WeaponBoneBaker.Bake(prefab, reference, clip, true, WeaponBoneBaker.SheathMode.Waist, SampleFps, true, -1f);
            Debug.Log($"[SlashPathAnalyzer] 자동 굽기 — {clip.name}\n{log}", clip);
            if (!WeaponBoneBaker.HasWeaponCurves(clip)) { report.Error = "굽기 실패(콘솔 참고)"; return report; }
            report.Bake = BakeState.BakedNow;
        }

        Sample(clip, prefab, report);
        if (report.Ok)
        {
            report.RootDrifts = report.PelvisDrift > DriftLimit && !XzMatchesReference(clip);
            report.LoopDiffers = !LoopMatchesReference(clip);
        }
        if (!report.Ok) return report;

        var settings = Settings;
        int n = report.Times.Length;
        var pelvis = new Vector3[n]; // Path는 이미 골반을 뺐다.
        report.Result = SlashPath.Analyze(report.Times, report.Path, pelvis, settings);

        // 썸네일용 — 코어와 같은 중심(골반 + 중심 높이) 기준으로 맞춘다.
        for (int i = 0; i < n; i++) report.Path[i] -= new Vector3(0f, settings.CenterHeight, 0f);
        return report;
    }

    /// <summary>
    /// 클립의 <paramref name="time"/>(클립 절대 초) 프레임에서 칼날 <paramref name="bladeT"/> 지점이 루트보다 얼마나 앞에 있는가(m, 루트 로컬 z).
    /// 결투 간격의 대략값이다 — 결투 간격은 루트 사이 거리이고 적 루트는 몸 중심선이라 이 점이 적 몸을 지나가는 간격이 된다
    /// (docs/DuelDistanceCurve/Plan_NodeDuelCurve C-5). 루트 모션은 끈다(제자리 클립이면 골반이 내딛는 포즈가 그대로 잡힌다).
    /// 무기 본 커브가 없으면 굽지 않고 실패한다 — 굽기는 1 클립 준비에서 한다.
    /// </summary>
    public static bool TryMeasureReach(AnimationClip clip, float time, GameObject prefab, float bladeT, out float reach, out string error)
    {
        reach = 0f;
        error = null;
        if (clip == null) { error = "클립 없음"; return false; }
        if (prefab == null) prefab = PlayerPrefab;
        if (prefab == null) { error = "플레이어 프리팹 미지정"; return false; }
        if (!WeaponBoneBaker.HasWeaponCurves(clip)) { error = "무기 본 커브 없음 — 1 클립 준비에서 굽기"; return false; }

        GameObject instance = null;
        try
        {
            instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var animator = instance.GetComponent<Animator>();
            if (animator == null) { error = "프리팹 루트에 Animator 없음"; return false; }
            animator.applyRootMotion = false;

            Transform weapon = null;
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                if (t.name == WeaponName) { weapon = t; break; }
            if (weapon == null) { error = "add_weapon_r 본 없음"; return false; }

            var blade = new BladePath(weapon);
            if (!blade.IsValid) { error = "칼 렌더러 없음(add_weapon_r 아래)"; return false; }

            using (var sampler = new WeaponBoneBaker.ClipSampler(instance, clip))
            {
                sampler.Sample(Mathf.Clamp(time, 0f, clip.length));
                reach = instance.transform.InverseTransformPoint(blade.WorldPoint(bladeT)).z;
            }
            return true;
        }
        finally
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            if (instance != null) Object.DestroyImmediate(instance);
        }
    }

    /// <summary>칼끝 − 골반을 캐릭터 프레임으로 샘플링한다. 루트 모션은 끈다(인스턴스 트랜스폼이 프레임이다).</summary>
    private static void Sample(AnimationClip clip, GameObject prefab, Report report)
    {
        GameObject instance = null;
        try
        {
            instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var animator = instance.GetComponent<Animator>();
            if (animator == null) { report.Error = "프리팹 루트에 Animator 없음"; return; }
            animator.applyRootMotion = false;

            Transform pelvis = null, weapon = null;
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == PelvisName) pelvis = t;
                else if (t.name == WeaponName) weapon = t;
            }
            if (pelvis == null || weapon == null) { report.Error = "pelvis / add_weapon_r 본 없음"; return; }

            var blade = new BladePath(weapon);
            if (!blade.IsValid) { report.Error = "칼 렌더러 없음(add_weapon_r 아래)"; return; }

            int frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * SampleFps));
            var times = new float[frames + 1];
            var path = new Vector3[frames + 1];
            var root = instance.transform;
            Vector3 pelvisStart = default;
            float drift = 0f;

            using (var sampler = new WeaponBoneBaker.ClipSampler(instance, clip))
            {
                for (int i = 0; i <= frames; i++)
                {
                    float t = clip.length * i / frames;
                    sampler.Sample(t);
                    times[i] = t;
                    Vector3 pelvisLocal = root.InverseTransformPoint(pelvis.position);
                    path[i] = root.InverseTransformPoint(blade.WorldPoint(1f)) - pelvisLocal;

                    pelvisLocal.y = 0f;
                    if (i == 0) pelvisStart = pelvisLocal;
                    drift = Mathf.Max(drift, (pelvisLocal - pelvisStart).magnitude);
                }
            }

            report.Times = times;
            report.Path = path;
            report.PelvisDrift = drift;
        }
        finally
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            if (instance != null) Object.DestroyImmediate(instance);
        }
    }

    // ─────────────────────────── FBX 클립 복제 ───────────────────────────

    public const string DefaultCopyFolder = "Assets/05. Animations/Actions/Attack";

    /// <summary>FBX 클립을 복제해 둘 폴더.</summary>
    public static string CopyFolder
    {
        get => EditorPrefs.GetString(PrefsPrefix + "CopyFolder", DefaultCopyFolder);
        set => EditorPrefs.SetString(PrefsPrefix + "CopyFolder", value);
    }

    /// <summary>복제본 .meta의 userData에 남기는 원본 표식 접두사 — 뒤에 "FBX GUID/클립 이름".</summary>
    private const string SourceTag = "SlashPathSource:";

    /// <summary>FBX 클립의 원본 키 — FBX 파일 GUID + 클립 이름(한 FBX 안에서 클립 이름은 유일하다).</summary>
    public static string SourceKey(AnimationClip fbxClip) =>
        AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(fbxClip)) + "/" + fbxClip.name;

    /// <summary>
    /// 프로젝트의 .anim 클립을 한 번 훑어 만든 '이미 있는 복제본' 색인. 중복 복제를 막는 유일한 근거다.
    /// <list type="bullet">
    /// <item><b>표식 일치</b> — 이 툴이 복제한 것(userData에 원본 키). 이름을 바꿔도, 다른 폴더로 옮겨도 잡힌다.</item>
    /// <item><b>이름 일치</b> — 표식이 없는 .anim(손으로 복제해 둔 예전 것)이 같은 이름이면 같은 클립으로 본다.
    /// 표식이 <b>다른 원본</b>을 가리키는 것은 이름이 같아도 다른 클립이다(FBX마다 "Take 001" 같은 이름이 흔하다).</item>
    /// </list>
    /// </summary>
    public sealed class CopyIndex
    {
        private readonly Dictionary<string, AnimationClip> bySource = new Dictionary<string, AnimationClip>();
        private readonly Dictionary<string, AnimationClip> byName = new Dictionary<string, AnimationClip>();
        private readonly HashSet<string> usedNames = new HashSet<string>();

        public static CopyIndex Build()
        {
            var index = new CopyIndex();
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase) || path.Contains("/_Backup/")) continue;

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null) continue;
                index.Add(clip, AssetImporter.GetAtPath(path)?.userData);
            }
            return index;
        }

        public void Add(AnimationClip clip, string userData)
        {
            usedNames.Add(clip.name);
            if (!string.IsNullOrEmpty(userData) && userData.StartsWith(SourceTag))
                bySource[userData.Substring(SourceTag.Length)] = clip;
            else if (!byName.ContainsKey(clip.name))
                byName[clip.name] = clip;
        }

        /// <summary>이 FBX 클립의 기존 복제본. 없으면 null. <paramref name="byNameOnly"/> = 표식 없이 이름으로만 찾았다.</summary>
        public AnimationClip Find(AnimationClip fbxClip, out bool byNameOnly)
        {
            byNameOnly = false;
            if (bySource.TryGetValue(SourceKey(fbxClip), out var tagged) && tagged != null) return tagged;
            if (byName.TryGetValue(fbxClip.name, out var named) && named != null) { byNameOnly = true; return named; }
            return null;
        }

        public bool NameTaken(string name) => usedNames.Contains(name);
    }

    /// <summary>
    /// FBX 안의 읽기 전용 클립을 <see cref="CopyFolder"/>에 .anim으로 복제한다 — 그래야 무기 본을 굽고 마크를 저장할 수 있다.
    /// <c>CopySerialized</c>라 휴머노이드 머슬 커브·이벤트·루프 설정이 통째로 옮겨진다. 복제본 .meta에 원본 표식을 남긴다.
    ///
    /// <para><b>이미 복제본이 있으면 절대 새로 만들지 않고 그것을 돌려준다</b>(<see cref="CopyIndex"/> — 프로젝트 전체 기준).
    /// 같은 클립이 두 벌이면 굽기·마크·라벨이 한쪽에만 들어가 조용히 어긋난다.</para>
    /// </summary>
    /// <returns>복제본(또는 기존 것). 실패면 null. .anim이면 그대로 돌려준다.</returns>
    public static AnimationClip CopyFromFbx(AnimationClip source, CopyIndex index, out string message)
    {
        message = null;
        if (source == null) return null;
        if (IsAnimAsset(source)) return source;
        index ??= CopyIndex.Build();

        var existing = index.Find(source, out bool byNameOnly);
        if (existing != null)
        {
            message = $"{source.name}: 이미 있음{(byNameOnly ? "(이름 일치)" : string.Empty)} — {AssetDatabase.GetAssetPath(existing)} (복제 안 함)";
            return existing;
        }

        string folder = CopyFolder;
        if (!AssetDatabase.IsValidFolder(folder)) { message = $"복제 폴더 '{folder}'가 없습니다."; return null; }

        // 같은 이름의 다른 클립(다른 FBX의 "Take 001" 등)이 있으면 FBX 파일 이름을 앞에 붙여 구분한다.
        string name = source.name;
        if (index.NameTaken(name))
            name = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source)) + "_" + name;
        name = string.Join("_", name.Split(System.IO.Path.GetInvalidFileNameChars()));
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".anim");

        var copy = new AnimationClip();
        EditorUtility.CopySerialized(source, copy);
        AssetDatabase.CreateAsset(copy, path);

        var importer = AssetImporter.GetAtPath(path);
        string tag = SourceTag + SourceKey(source);
        if (importer != null)
        {
            importer.userData = tag;
            importer.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();

        var created = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (created != null) index.Add(created, tag);

        // 외부 팩 클립은 대개 수평 이동이 포즈에 구워져 있다 — 복제하는 순간 제자리 재생으로 맞춘다.
        // FBX 복제는 측정 전이라 둘 다 맞춘다 — 원래 제자리인 클립이어도 XZ를 분리하면 런타임에서 그대로 제자리다(루트 모션은 버려진다).
        bool fixedRoot = created != null && MakeInPlace(created, fixXz: true, fixLoop: true, recordUndo: false);
        message = $"{source.name}: 복제{(fixedRoot ? " + 제자리 재생 설정" : string.Empty)} — {path}";
        return created;
    }

    // ─────────────────────────── 제자리 재생(루트 설정) ───────────────────────────

    /// <summary>골반 수평 이동이 이보다 크면 '루트 이동 구워짐'(m). 실측 정상 클립 0.09~0.25m, 구워진 클립 0.8~2.1m.</summary>
    public const float DriftLimit = 0.5f;

    /// <summary>
    /// 수평 이동(XZ Bake Into Pose · Based Upon)이 참조 클립(<see cref="ReferenceClip"/>)과 같은가. 참조가 없으면 true.
    ///
    /// <para><b>플레이어 위치의 주인은 코드다</b>(Animator <c>Apply Root Motion</c> 꺼짐 — 이동은 무버와 거리 커브). 그래서 기존 클립은
    /// 수평 이동을 루트 모션으로 분리해(XZ Bake Into Pose 꺼짐) 버리고 제자리에서 재생된다. 외부 팩 클립은 대개 XZ를 포즈에
    /// <b>구워</b> 두어 루트 모션 설정과 무관하게 골격이 앞으로 나간다.</para>
    ///
    /// <para><b>회전·높이(Y) 설정은 안 본다</b> — 골격이 앞으로 나가는 것과 무관하고 클립마다 의도가 다르다. 실측: <c>Stab_5</c> ·
    /// <c>Swipe_DoubleTime</c>은 회전·Y를 루트 모션으로 분리해 둔(참조와 다른) 정상 클립이었다 — 같이 맞추면 몸이 도는 모양·높이가 바뀐다.</para>
    /// </summary>
    public static bool XzMatchesReference(AnimationClip clip)
    {
        var reference = ReferenceClip;
        if (clip == null || reference == null || clip == reference) return true;
        var a = AnimationUtility.GetAnimationClipSettings(clip);
        var r = AnimationUtility.GetAnimationClipSettings(reference);
        return a.loopBlendPositionXZ == r.loopBlendPositionXZ && a.keepOriginalPositionXZ == r.keepOriginalPositionXZ;
    }

    /// <summary>Loop Time이 참조 클립과 같은가. 참조가 없으면 true.</summary>
    public static bool LoopMatchesReference(AnimationClip clip)
    {
        var reference = ReferenceClip;
        if (clip == null || reference == null || clip == reference) return true;
        return AnimationUtility.GetAnimationClipSettings(clip).loopTime == AnimationUtility.GetAnimationClipSettings(reference).loopTime;
    }

    /// <summary>
    /// 수평 이동(XZ) 설정 2개 · Loop Time을 참조 클립 값으로 맞춘다(.anim만 — FBX 클립은 먼저 복제한다).
    /// 회전·높이·트림·이벤트 등 나머지는 그대로. 바꿨으면 true.
    /// <para>⚠ <c>AnimationClipSettings</c>는 <b>참조 타입</b>이다 — 원래 값을 보관하려면 Get을 다시 불러야 한다(같은 객체를 고치면 보관본도 바뀐다).</para>
    /// </summary>
    public static bool MakeInPlace(AnimationClip clip, bool fixXz, bool fixLoop, bool recordUndo = true)
    {
        var reference = ReferenceClip;
        if (!IsAnimAsset(clip) || reference == null) return false;
        fixXz &= !XzMatchesReference(clip);
        fixLoop &= !LoopMatchesReference(clip);
        if (!fixXz && !fixLoop) return false;

        var r = AnimationUtility.GetAnimationClipSettings(reference);
        var a = AnimationUtility.GetAnimationClipSettings(clip);
        if (fixXz)
        {
            a.loopBlendPositionXZ = r.loopBlendPositionXZ;
            a.keepOriginalPositionXZ = r.keepOriginalPositionXZ;
        }
        if (fixLoop) a.loopTime = r.loopTime;

        if (recordUndo) Undo.RecordObject(clip, "Slash Path In Place");
        AnimationUtility.SetAnimationClipSettings(clip, a);
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssetIfDirty(clip);
        return true;
    }

    /// <summary>독립 .anim 에셋인가(FBX 안의 읽기 전용 클립이 아닌가).</summary>
    public static bool IsAnimAsset(AnimationClip clip) =>
        clip != null && AssetDatabase.GetAssetPath(clip).EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase);

    // ─────────────────────────── 라벨(후보 분류) ───────────────────────────

    /// <summary>
    /// <c>Slash*</c> 라벨만 갈아 끼운다(다른 라벨은 보존 — 재분석이 멱등). 대표 키 하나 + 다단 + 스윙 없음.
    /// 분석 오류(굽기 안 함 등)면 아무것도 안 바꾼다 — 모르는 것을 '스윙 없음'으로 적지 않는다.
    /// </summary>
    public static void WriteLabels(Report report)
    {
        if (report?.Clip == null || !report.Ok) return;
        // 라벨은 .meta(파일 단위)에 붙는다 — FBX 안의 클립에 달면 같은 FBX의 다른 클립과 라벨을 나눠 쓴다(QA BUG-3).
        // FBX 클립은 복제(.anim)해서 쓰는 것이 전제라 거기에만 단다.
        if (!IsAnimAsset(report.Clip)) return;

        var labels = AssetDatabase.GetLabels(report.Clip)
            .Where(l => !l.StartsWith(LabelKeyPrefix) && l != LabelMulti && l != LabelNone)
            .ToList();

        if (!report.Result.HasSwing) labels.Add(LabelNone);
        else
        {
            labels.Add(LabelKeyPrefix + report.Result.Key);
            if (report.Result.IsMulti) labels.Add(LabelMulti);
        }

        AssetDatabase.SetLabels(report.Clip, labels.ToArray());
    }

    /// <summary>키 <paramref name="key"/>(1~9) 라벨이 붙은 클립. 백업 폴더는 뺀다.</summary>
    public static List<AnimationClip> Candidates(int key) =>
        AssetDatabase.FindAssets($"l:{LabelKeyPrefix}{key} t:AnimationClip")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.Contains("/_Backup/"))
            .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>)
            .Where(c => c != null)
            .OrderBy(c => c.name)
            .ToList();

    public static bool IsMultiLabeled(AnimationClip clip) => AssetDatabase.GetLabels(clip).Contains(LabelMulti);

    // ─────────────────────────── 현재 마크(참고값) ───────────────────────────

    /// <summary>이 클립을 쓰는 라이브러리 원소·KeySlashSet 변주의 지금 임팩트 — "라이브러리 0.433 · K1#0 0.420".</summary>
    public static string CurrentMarks(AnimationClip clip, out float firstImpact)
    {
        firstImpact = -1f;
        var parts = new List<string>();

        var library = BeatClipAssign.FindLibrary();
        if (library != null)
            foreach (var e in library.Entries)
                if (e.Alignment != null && e.Alignment.Clip == clip)
                {
                    parts.Add($"라이브러리 {e.Alignment.ImpactTime:0.000}");
                    if (firstImpact < 0f && e.Alignment.ImpactTime > 0f) firstImpact = e.Alignment.ImpactTime;
                }

        foreach (var (set, key, index, variant) in KeySlashVariants(clip))
        {
            parts.Add($"K{key + 1}#{index} {variant.clip.ImpactTime:0.000}");
            if (firstImpact < 0f && variant.clip.ImpactTime > 0f) firstImpact = variant.clip.ImpactTime;
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : "-";
    }

    private static IEnumerable<(KeySlashSet set, int key, int index, KeySlashSet.Variant variant)> KeySlashVariants(AnimationClip clip)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:KeySlashSet"))
        {
            var set = AssetDatabase.LoadAssetAtPath<KeySlashSet>(AssetDatabase.GUIDToAssetPath(guid));
            if (set == null) continue;
            for (int key = 0; key < KeySlashSet.KeyCount; key++)
            {
                var list = set.EditorVariants(key);
                for (int i = 0; i < list.Count; i++)
                    if (list[i]?.clip != null && list[i].clip.Clip == clip) yield return (set, key, i, list[i]);
            }
        }
    }

    // ─────────────────────────── 적용 ───────────────────────────

    /// <summary>
    /// 이 클립을 쓰는 <b>모든</b> 마크에 자동 임팩트를 쓴다. Start/End/배속/박은 그대로다.
    /// <list type="bullet">
    /// <item>라이브러리 원소 — Impact만(추가 칼질은 슬롯 소유라 라이브러리에 없다). 연결된 패턴 슬롯으로 동기화한다.</item>
    /// <item>KeySlashSet 변주 — Impact + 추가 칼질. 바뀌었으면 낡은 절단면을 지운다(Key Slash Tool <c>Apply</c>와 같은 규율).</item>
    /// </list>
    /// 결과 한 줄씩을 돌려준다.
    /// </summary>
    public static List<string> Apply(Report report)
    {
        var log = new List<string>();
        if (report?.Clip == null || !report.Ok || !report.Result.HasSwing) return log;

        var clip = report.Clip;
        float impact = report.Result.Impact;
        float[] extras = report.Result.Extras;

        var library = BeatClipAssign.FindLibrary();
        if (library != null)
        {
            bool touched = false;
            foreach (var e in library.Entries)
            {
                var a = e.Alignment;
                if (a == null || a.Clip != clip) continue;

                if (!touched) { Undo.RecordObject(library, "Slash Path Apply"); touched = true; }
                a.EditorAssign(a.Clip, a.StartOffset, a.Duration, impact, a.RawSpeed, a.Beats);

                string warn = a.Duration > 0f && (impact < a.StartOffset || impact > a.StartOffset + a.Duration)
                    ? " (경고: 트림 밖 — 쓰는 슬롯에서 트림 끝으로 폴백)" : string.Empty;
                log.Add($"{clip.name}: 라이브러리 Impact {impact:0.000}{warn}");
            }

            if (touched)
            {
                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssetIfDirty(library);
                BeatClipSync.SyncLibrary(library, Undo.GetCurrentGroup());
            }
        }

        var dirtySets = new HashSet<KeySlashSet>();
        foreach (var (set, key, index, variant) in KeySlashVariants(clip).ToList())
        {
            var a = variant.clip;
            bool changed = Mathf.Abs(a.ImpactTime - impact) > 1e-4f || !SameTimes(a.EditorExtraImpactTimes, extras);
            if (!changed) { log.Add($"{clip.name}: 키 {key + 1} 변주 #{index} 변화 없음"); continue; }

            if (dirtySets.Add(set)) Undo.RecordObject(set, "Slash Path Apply");
            a.EditorAssign(a.Clip, a.StartOffset, a.Duration, impact, a.RawSpeed, a.Beats);
            a.EditorSetExtraImpacts(extras);
            variant.ClearCuts();
            log.Add($"{clip.name}: 키 {key + 1} 변주 #{index} Impact {impact:0.000} · 추가 {extras.Length} — 절단면 지움, Key Slash Tool '적용 + 굽기' 필요");
        }

        foreach (var set in dirtySets)
        {
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
        }

        if (log.Count == 0) log.Add($"{clip.name}: 이 클립을 쓰는 마크 없음(라이브러리·KeySlashSet)");
        return log;
    }

    private static bool SameTimes(float[] a, float[] b)
    {
        a ??= System.Array.Empty<float>();
        b ??= System.Array.Empty<float>();
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-4f) return false;
        return true;
    }

    /// <summary>
    /// 클립 하나를 확인 창(굽기 필요 시) → 분석 → 라벨까지. 마크 편집기의 <c>자동 임팩트</c> 버튼이 부른다.
    /// 굽기를 거절하면 null.
    /// </summary>
    public static Report AnalyzeOne(AnimationClip clip)
    {
        if (clip == null) return null;
        if (!ConfirmBake(new[] { clip })) return null;

        var report = Analyze(clip, bakeIfMissing: true);
        WriteLabels(report);
        return report;
    }

    /// <summary>마크 편집기에 띄울 한 줄 요약.</summary>
    public static string Summary(Report report, int expectedKey = 0)
    {
        if (report == null) return "굽기를 거절해 분석하지 않았습니다.";
        if (!report.Ok) return "분석 실패: " + report.Error;
        if (!report.Result.HasSwing) return "칼질이 감지되지 않았습니다(스윙 없음).";

        string s = $"키 {report.KeysText} · Impact {report.Result.Impact:0.000}";
        if (report.Result.Extras.Length > 0) s += $" · 추가 {string.Join(", ", report.Result.Extras.Select(t => t.ToString("0.000")))}";
        string warn = report.WarningsText;
        if (!string.IsNullOrEmpty(warn)) s += " · " + warn;
        if (report.Bake == BakeState.BakedNow) s += " · 무기 본 지금 구움";
        if (expectedKey > 0 && report.Result.Key != expectedKey) s += $" · 경고: 감지 키 {report.Result.Key} ≠ 편집 중인 키 {expectedKey}";
        return s;
    }
}
