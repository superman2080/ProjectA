using System.Collections.Generic;
using EnemySpace;
using PatternSpace;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

/// <summary>
/// 패턴이 소유한 월드 이펙트 큐를 편집·저장하는 창.
///
/// <para><b>이 창의 핵심은 타임라인과 프리뷰다.</b> 이펙트 값 자체는 인스펙터로도 만질 수 있지만,
/// "칼이 어디를 언제 지나가는가"를 보지 않으면 붙이는 작업이 눈대중이 된다. 그래서
/// <b>애니메이션과 파티클을 같은 <c>t</c>로 함께 굴리고</b>, 칼날 경로를 선으로 그리고,
/// 그 선을 클릭하면 그 프레임 시각이 큐의 <c>timeOffset</c>으로 들어간다.</para>
///
/// <para><b>시간축은 임팩트 기준 상대시간</b>이다(<c>Pattern Studio › 3 동작</c>와 같은 규약).
/// 채보의 실제 노드 간격은 곡마다 다르므로 <see cref="nodeInterval"/>로 가정하고, 그 가정이
/// 화면에 그대로 적혀 있다 — 큐의 시각 계산 자체는 런타임과 <b>같은 함수</b>
/// (<see cref="PatternEffectCue.ResolveTime"/>)를 쓴다.</para>
/// </summary>
public partial class PatternEffectWindow : StudioPanel
{
    private const string TemplateFolder = "Assets/04. Datas/Patterns/Templates";
    private const float PreviewHeight = 300f;
    private const float TimelineHeight = 96f;
    private const int BladeSamples = 64;

    private const string PrefKeyPlayer = "PatternEffectWindow.PlayerPrefab";
    private const string PrefKeyEnemy = "PatternEffectWindow.EnemyPrefab";

    /// <summary>패턴을 지정해 연다(Pattern Studio › 5 이펙트).</summary>
    public static void Open(Pattern pattern) => PatternStudioWindow.Show(PatternStudioWindow.Page.Effect, pattern);

    public override Pattern ContextPattern => target;

    public override float ScrubTime { get => t; set { t = value; Repaint(); } }

    public override void ApplyContextPattern(Pattern pattern)
    {
        if (pattern != target) Select(pattern);
    }

    // ── 대상 ────────────────────────────────────────────────────────────────
    private Pattern target;
    private SerializedObject serialized;
    private SerializedProperty cuesProperty;
    private ReorderableList cueList;

    private readonly List<Pattern> templates = new List<Pattern>();
    private Vector2 templateScroll;
    private Vector2 cueColumnScroll;

    // ── 시간축 가정 ─────────────────────────────────────────────────────────
    [SerializeField] private float nodeInterval = 0.4f;
    [SerializeField] private float exposureDuration = 0.5f;
    [SerializeField] private float goodWindow = 0.1f;
    [SerializeField] private float previewBpm = 120f; // 합 박 → 배속 환산용(곡을 모르는 창이라 손으로 넣는다)

    private float t;
    private bool isPlaying;
    private double lastUpdateTime;

    // ── 프리뷰 ──────────────────────────────────────────────────────────────
    private GameObject playerPrefab;
    private GameObject enemyPrefab;
    private string bladeNodeName = "Weapon_Katana_01_Blade";
    private float duelDistance = 1.5f;   // 런타임 기본 간격(EnemyDirector.defaultDuelGap)과 같은 값

    private PreviewRenderUtility previewUtil;
    private GameObject playerInstance;
    private GameObject enemyInstance;
    private GameObject cachedPlayerPrefab;
    private GameObject cachedEnemyPrefab;

    private BladePath bladePath;
    private Transform bladeNode;

    private readonly Dictionary<PatternEffectCue, GameObject> previewEffects = new Dictionary<PatternEffectCue, GameObject>();

    // 칼날 경로 캐시 — 매 리페인트마다 클립을 64번 샘플링하면 창이 느려진다.
    private readonly List<Vector3> bladeWorldPath = new List<Vector3>();
    private readonly List<float> bladePathTimes = new List<float>();
    private string bladeCacheKey;

    private void OnEnable()
    {
        EditorApplication.update += OnEditorUpdate;
        lastUpdateTime = EditorApplication.timeSinceStartup;

        playerPrefab = LoadPref(PrefKeyPlayer);
        enemyPrefab = LoadPref(PrefKeyEnemy);

        ReloadTemplates();
        if (target == null && templates.Count > 0) Select(templates[0]);
    }

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
        ClearPreview();
        previewUtil?.Cleanup();
        previewUtil = null;
    }

    private static GameObject LoadPref(string key)
    {
        string guid = EditorPrefs.GetString(key, string.Empty);
        if (string.IsNullOrEmpty(guid)) return null;

        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void SavePref(string key, GameObject value)
    {
        string path = value != null ? AssetDatabase.GetAssetPath(value) : null;
        EditorPrefs.SetString(key, string.IsNullOrEmpty(path) ? string.Empty : AssetDatabase.AssetPathToGUID(path));
    }

    private void OnEditorUpdate()
    {
        if (!isPlaying) return;

        double now = EditorApplication.timeSinceStartup;
        float dt = (float)(now - lastUpdateTime);
        lastUpdateTime = now;

        var (min, max) = ScrubRange();
        t += dt;
        if (t > max) t = min;

        Repaint();
    }

    // ── 대상 로딩 ───────────────────────────────────────────────────────────

    private void ReloadTemplates()
    {
        templates.Clear();

        string[] guids = AssetDatabase.IsValidFolder(TemplateFolder)
            ? AssetDatabase.FindAssets("t:Pattern", new[] { TemplateFolder })
            : AssetDatabase.FindAssets("t:Pattern");

        foreach (string guid in guids)
        {
            var pattern = AssetDatabase.LoadAssetAtPath<Pattern>(AssetDatabase.GUIDToAssetPath(guid));
            if (pattern != null) templates.Add(pattern);
        }

        templates.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
    }

    private void Select(Pattern pattern)
    {
        // 패턴을 갈아타기 전에 먼저 기록한다 — 안 그러면 '저장 안 됨' 표시가 다른 에셋을 가리키게 된다.
        if (hasUnsavedChanges && target != null && target != pattern) SaveChanges();

        target = pattern;
        ClearPreview();
        bladeCacheKey = null;

        if (target == null)
        {
            serialized = null;
            cuesProperty = null;
            cueList = null;
            return;
        }

        serialized = new SerializedObject(target);
        cuesProperty = serialized.FindProperty("effectCues");
        BuildCueList();

        var (min, _) = ScrubRange();
        t = min;
    }

    private void BuildCueList()
    {
        cueList = new ReorderableList(serialized, cuesProperty, true, true, true, true)
        {
            drawHeaderCallback = rect => EditorGUI.LabelField(rect, "이펙트 큐 (위에서 아래 순서는 의미 없음 — 시각은 각 큐가 든다)"),
            elementHeight = EditorGUIUtility.singleLineHeight + 4f,
            drawElementCallback = DrawCueRow,
            onAddCallback = AddCue
        };
    }

    /// <summary>
    /// 큐를 하나 추가한다. <b>배속·크기를 1로 다시 써 주는 것이 이 콜백의 존재 이유다.</b>
    ///
    /// <para><c>ReorderableList</c>의 기본 추가는 <c>InsertArrayElementAtIndex</c>라
    /// <b>필드 이니셜라이저가 돌지 않는다</b> — <c>PatternEffectCue</c>가 <c>scale = 1f</c>,
    /// <c>speed = 1f</c>로 선언돼 있어도 목록의 첫 큐는 0으로 나온다. 그 값은
    /// <c>Mathf.Max(_, 0.01f)</c>에 걸려 <b>1% 크기로 1% 배속</b>이 되므로,
    /// 화면에서는 "이펙트가 아예 안 나온다"로 보이고 원인을 짚을 단서가 없다.</para>
    /// </summary>
    private void AddCue(ReorderableList list)
    {
        int index = cuesProperty.arraySize;
        cuesProperty.InsertArrayElementAtIndex(index);

        var element = cuesProperty.GetArrayElementAtIndex(index);

        // 앞 큐가 있으면 그 사본이라 값이 이미 유효하다 — 0으로 나오는 것은 첫 큐뿐이다.
        if (index == 0)
        {
            element.FindPropertyRelative("scale").floatValue = 1f;
            element.FindPropertyRelative("speed").floatValue = 1f;
        }

        // 사본이 라이브러리 연결까지 물려받지 않게 한다 — 연결은 팔레트 배치만 만든다(QA BUG-6).
        element.FindPropertyRelative("libraryEntryId").stringValue = string.Empty;

        list.index = index;
    }

    private void DrawCueRow(Rect rect, int index, bool active, bool focused)
    {
        var cue = CueAt(index);
        if (cue == null) return;

        rect.y += 2f;
        rect.height = EditorGUIUtility.singleLineHeight;

        float times = ResolveCueTime(cue);
        bool valid = cue.IsTimingValid(times, LastNodeTime()) && cue.IsConditionValidForTiming;
        bool wired = cue.IsUsable;

        var color = GUI.color;
        if (!wired) GUI.color = new Color(1f, 1f, 1f, 0.45f);
        else if (!valid) GUI.color = new Color(1f, 0.5f, 0.45f);

        float w = rect.width;
        var labelRect = new Rect(rect.x, rect.y, w * 0.30f, rect.height);
        var sfxRect = new Rect(labelRect.xMax, rect.y, w * 0.04f, rect.height);
        var condRect = new Rect(sfxRect.xMax, rect.y, w * 0.18f, rect.height);
        var timeRect = new Rect(condRect.xMax, rect.y, w * 0.26f, rect.height);
        var anchorRect = new Rect(timeRect.xMax, rect.y, w * 0.22f, rect.height);

        // [L] = 이펙트 라이브러리 원소와 연결됨(docs/EffectLibrary D2)
        EditorGUI.LabelField(labelRect, cue.IsLinked ? $"[L] {cue.Label}" : cue.Label);
        // 소리 뱃지 — 그림 없는 큐가 목록에서 빈 줄로 보이면 안 된다.
        if (cue.Sfx != null) EditorGUI.LabelField(sfxRect, "♪");
        EditorGUI.LabelField(condRect, cue.Condition.ToString());
        // 연타 타격 큐는 시각이 없다 — 사건에 붙으므로 오프셋도 배지도 의미가 없다.
        EditorGUI.LabelField(timeRect, cue.Timing == EffectTiming.NodeImpact
            ? $"칼 닿음 {(cue.NodeIndex >= 0 ? $"[{cue.NodeIndex}]" : "노드마다")} {Signed(cue.TimeOffset)}"
            : cue.IsEventDriven
            ? (cue.Timing == EffectTiming.NodeHit
                ? (cue.NodeIndex >= 0 ? $"노드 합 [{cue.NodeIndex}]" : "노드 합마다")
                : "타격마다")
            : $"{cue.Timing}{(cue.Timing == EffectTiming.Node ? $"[{cue.NodeIndex}]" : "")} {Signed(cue.TimeOffset)}");
        EditorGUI.LabelField(anchorRect, cue.Anchor + (cue.Follow ? " (follow)" : ""));

        GUI.color = color;
    }

    private static string Signed(float v) => v >= 0f ? $"+{v:0.00}s" : $"{v:0.00}s";

    private PatternEffectCue CueAt(int index)
    {
        if (target == null || target.EffectCues == null) return null;
        return index >= 0 && index < target.EffectCues.Count ? target.EffectCues[index] : null;
    }

    private PatternEffectCue SelectedCue() => cueList != null ? CueAt(cueList.index) : null;

    // ── 시간축 ──────────────────────────────────────────────────────────────
    //
    // 전부 '임팩트 기준 상대시간'이다. 실제 채보의 노드 간격은 곡마다 다르므로 가정값을 쓰고,
    // 그 가정을 화면에 적어 둔다 — 큐의 시각 계산 자체는 런타임과 같은 함수를 쓴다.

    private int NodeCount() => target != null && target.AllData != null ? Mathf.Max(target.AllData.Count, 1) : 1;
    private float DeadlineTime() => -(target != null ? target.ImpactOffset : 0f);
    private float LastNodeTime() => DeadlineTime() - goodWindow;
    private float FirstNodeTime() => LastNodeTime() - (NodeCount() - 1) * nodeInterval;
    private float StartTime() => FirstNodeTime() - exposureDuration;

    private float[] NodeTimes()
    {
        int count = NodeCount();
        var times = new float[count];
        float first = FirstNodeTime();
        for (int i = 0; i < count; i++) times[i] = first + i * nodeInterval;
        return times;
    }

    /// <summary>
    /// 이 큐가 발사되는 시각(임팩트 기준 상대초).
    ///
    /// <para><b>⚠ 연타 타격 큐는 시각이 없다</b> — 사건에 붙기 때문이다. 그래도 <b>0(임팩트)을 돌려준다</b>:
    /// "언제"는 못 보여 줘도 <b>"어디에 어떤 크기로 뜨는가"는 봐야 저작이 된다</b>. 3D 프리뷰가 이 값으로
    /// 파티클을 세우고, t를 0 이후로 끌면 수명이 흐르는 모습이 보인다.</para>
    ///
    /// <para>타임라인 막대와 스크럽 범위에서는 여전히 제외된다 — 그쪽에 그리면 "임팩트에 한 번 뜬다"는
    /// 거짓말이 되기 때문이다(<see cref="PatternEffectCue.IsEventDriven"/>).</para>
    /// </summary>
    private float ResolveCueTime(PatternEffectCue cue)
    {
        // 노드 칼 닿는 순간: 지금 t 이전 가장 최근 대상 노드(없으면 첫 대상 노드) — 프리뷰 파티클이 노드마다 다시 터진다.
        if (cue.Timing == EffectTiming.NodeImpact)
        {
            var times = NodeImpactTimes(cue);
            if (times.Count == 0) return 0f;
            float picked = times[0];
            foreach (float time in times)
                if (time <= t) picked = time;
            return picked;
        }

        return cue.IsEventDriven
            ? 0f
            : cue.ResolveTime(
                StartTime(), FirstNodeTime(), LastNodeTime(), DeadlineTime(),
                NodeTimes(), target != null ? target.ImpactOffset : 0f);
    }

    /// <summary>
    /// 노드 <paramref name="node"/>를 정타로 쳤을 때 칼이 닿는 시각(임팩트 기준, 미리보기 가정). 쓸 클립이 없으면 NaN.
    /// <b>런타임과 같은 두 함수</b>(<c>KeySlashSet.Resolve(info)</c> → <c>KeySlashPlayback.Resolve</c>)를 같은 입력으로 부른다 —
    /// 콤보면 그 노드 변주, 아니면 그 키의 변주 0번. 마지막 노드는 절단 순간(t = 0)에 정렬된다.
    /// </summary>
    private float NodeImpactTime(int node, float[] nodes)
    {
        if (target == null || node < 0 || node >= nodes.Length || node >= target.AllData.Count || KeySet == null) return float.NaN;

        bool isLast = node == nodes.Length - 1;
        var info = new KeySlashInfo(target.AllData[node].index, 0, KeySlashKind.Matched, target, node, isLast,
                                    isLast ? DeadlineTime() : float.NaN, previewBpm, isLast ? float.NaN : nodes[node + 1]);
        var variant = KeySet.Resolve(info);
        if (variant?.clip == null || !variant.clip.IsUsable) return float.NaN;

        return KeySlashPlayback.Resolve(variant.clip, info, nodes[node], 1f / 60f).ImpactAt;
    }

    /// <summary>이 NodeImpact 큐가 뜨는 시각들(대상 노드마다, + timeOffset). 쓸 클립이 없는 노드는 빠진다.</summary>
    private List<float> NodeImpactTimes(PatternEffectCue cue)
    {
        var result = new List<float>();
        if (target == null || target.IsMash) return result;   // 연타 입력은 노드 베기가 아니라 런타임에서도 안 뜬다(QA BUG-2)
        var nodes = NodeTimes();
        for (int i = 0; i < nodes.Length; i++)
        {
            if (!cue.AppliesToNode(i)) continue;
            float time = NodeImpactTime(i, nodes);
            if (!float.IsNaN(time)) result.Add(time + cue.TimeOffset);
        }
        return result;
    }

    private (float min, float max) ScrubRange()
    {
        float min = StartTime();
        float max = 0.6f;   // 임팩트 뒤 여운

        if (target != null && target.EffectCues != null)
        {
            foreach (var cue in target.EffectCues)
            {
                if (cue == null || !cue.IsUsable) continue;

                if (cue.Timing == EffectTiming.NodeImpact)
                {
                    foreach (float impact in NodeImpactTimes(cue))
                    {
                        min = Mathf.Min(min, impact);
                        max = Mathf.Max(max, impact + EffectDuration(cue));
                    }
                    continue;
                }

                if (cue.IsEventDriven) continue;

                float time = ResolveCueTime(cue);
                min = Mathf.Min(min, time);
                max = Mathf.Max(max, time + EffectDuration(cue));
            }
        }

        return (min, Mathf.Max(max, min + 0.2f));
    }

    /// <summary>
    /// 이 큐가 시간축을 차지하는 대략의 길이. 배속이 지속시간을 함께 줄인다.
    /// <b>소리 전용 큐는 클립 길이를 쓴다</b> — 0을 돌려주면 타임라인에 길이 0 막대로 떠서 안 보인다.
    /// </summary>
    private static float EffectDuration(PatternEffectCue cue)
    {
        if (cue.Prefab == null) return cue.Sfx != null ? cue.Sfx.length : 0f;

        float longest = 0f;
        foreach (var ps in cue.Prefab.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            longest = Mathf.Max(longest, main.duration + main.startLifetime.constantMax);
        }

        return longest / Mathf.Max(cue.Speed, 0.01f);
    }

    // ── GUI ─────────────────────────────────────────────────────────────────

    private void OnGUI()
    {
        DrawToolbar();

        if (tab == Tab.Library)
        {
            DrawLibraryTab();
            return;
        }

        if (target == null)
        {
            EditorGUILayout.HelpBox("패턴을 선택하세요.", MessageType.Info);
            DrawTemplateList(position.height - 80f);
            return;
        }

        // 도메인 리로드를 지나면 target(UnityEngine.Object)은 살아남지만 SerializedObject·ReorderableList는 죽는다.
        // 컴파일 직후 창이 그려질 때 여기로 들어오므로, 없으면 조용히 다시 만든다.
        if (serialized == null || serialized.targetObject == null || cuesProperty == null || cueList == null)
        {
            Select(target);
            if (serialized == null) return;
        }

        serialized.Update();

        DrawPreview();
        DrawPreviewSettings();
        DrawPalette();
        DrawTimeline();
        HandleDeleteKey();

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(200f)))
                DrawTemplateList(position.height - PreviewHeight - TimelineHeight
                    - (previewSettingsExpanded ? 230f : 130f) - paletteHeight);

            // 큐가 많으면 목록 끝이 창 밖으로 밀린다 — 오른쪽 열을 통째로 스크롤한다(새로 놓은 큐가 끝에 붙는다).
            using (var scroll = new EditorGUILayout.ScrollViewScope(cueColumnScroll))
            {
                cueColumnScroll = scroll.scrollPosition;
                cueList.DoLayoutList();
                DrawSelectedCue();
            }
        }

        // 변경이 있었으면 에셋을 더티로 표시한다. 이게 없으면 값이 메모리에만 남고
        // 디스크에는 안 적힌다 — 기록은 Save가 한다(툴바 버튼 / Ctrl+S).
        if (serialized.ApplyModifiedProperties()) MarkDirty();
    }

    /// <summary>
    /// 저장할 것이 생겼음을 알린다. <b>창 제목에 * 가 붙고</b> 창을 닫을 때 Unity가 물어본다
    /// (<see cref="hasUnsavedChanges"/>는 EditorWindow 기본 기능이다 — 직접 만들지 않는다).
    /// </summary>
    private void MarkDirty()
    {
        if (target != null) EditorUtility.SetDirty(target);

        hasUnsavedChanges = true;
        saveChangesMessage = target != null
            ? $"'{target.name}'의 이펙트 큐 변경이 저장되지 않았습니다."
            : "이펙트 큐 변경이 저장되지 않았습니다.";
    }

    /// <summary>실제 디스크 기록. 창을 닫을 때 Unity가 부르고, 툴바 저장 버튼도 이걸 부른다.</summary>
    public override void SaveChanges()
    {
        if (target != null) AssetDatabase.SaveAssetIfDirty(target);
        else AssetDatabase.SaveAssets();
        if (library != null) AssetDatabase.SaveAssetIfDirty(library);

        hasUnsavedChanges = false;
        base.SaveChanges();
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            EditorGUI.BeginChangeCheck();
            tab = (Tab)GUILayout.Toolbar((int)tab, new[] { "배치", "라이브러리" }, EditorStyles.toolbarButton, GUILayout.Width(130f));
            if (EditorGUI.EndChangeCheck()) ClearPreviewEffects();   // 탭마다 띄우는 이펙트가 다르다
            GUILayout.Space(8f);

            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                if (GUILayout.Button(hasUnsavedChanges ? "저장 *" : "저장", EditorStyles.toolbarButton, GUILayout.Width(70f)))
                    SaveChanges();
            }

            if (GUILayout.Button("패턴 새로고침", EditorStyles.toolbarButton, GUILayout.Width(100f)))
                ReloadTemplates();

            GUILayout.Space(8f);

            EditorGUI.BeginChangeCheck();
            isPlaying = GUILayout.Toggle(isPlaying, isPlaying ? "■ 정지" : "▶ 재생", EditorStyles.toolbarButton, GUILayout.Width(60f));
            if (EditorGUI.EndChangeCheck()) lastUpdateTime = EditorApplication.timeSinceStartup;

            GUILayout.FlexibleSpace();

            EditorGUIUtility.labelWidth = 70f;
            nodeInterval = EditorGUILayout.FloatField("노드 간격", nodeInterval, EditorStyles.toolbarTextField, GUILayout.Width(130f));
            exposureDuration = EditorGUILayout.FloatField("노출", exposureDuration, EditorStyles.toolbarTextField, GUILayout.Width(110f));
            goodWindow = EditorGUILayout.FloatField("Good창", goodWindow, EditorStyles.toolbarTextField, GUILayout.Width(120f));
            previewBpm = Mathf.Max(EditorGUILayout.FloatField("BPM", previewBpm, EditorStyles.toolbarTextField, GUILayout.Width(110f)), 1f);
            EditorGUIUtility.labelWidth = 0f;
        }
    }

    private void DrawTemplateList(float height)
    {
        using (var scope = new EditorGUILayout.ScrollViewScope(templateScroll, GUILayout.Height(Mathf.Max(height, 80f))))
        {
            templateScroll = scope.scrollPosition;

            foreach (var pattern in templates)
            {
                int count = pattern.EffectCues != null ? pattern.EffectCues.Count : 0;
                bool selected = pattern == target;

                using (new EditorGUILayout.HorizontalScope(selected ? EditorStyles.helpBox : GUIStyle.none))
                {
                    if (GUILayout.Button(pattern.name, EditorStyles.label))
                        Select(pattern);

                    GUILayout.Label(count > 0 ? $"● {count}" : "○", GUILayout.Width(28f));
                }
            }
        }
    }

    private void DrawSelectedCue()
    {
        if (cueList == null || cueList.index < 0 || cueList.index >= cuesProperty.arraySize)
        {
            EditorGUILayout.HelpBox("큐를 선택하면 상세가 여기 뜹니다.", MessageType.None);
            return;
        }

        var element = cuesProperty.GetArrayElementAtIndex(cueList.index);
        var cue = SelectedCue();

        using (new EditorGUILayout.VerticalScope())   // 바깥 열이 스크롤한다 — 안쪽 스크롤을 겹치지 않는다
        {

            // 라이브러리 연결 — "무엇을" 필드는 원소가 소유한다(잠금). 끊으면 예전처럼 자유 편집(docs/EffectLibrary D2).
            bool locked = DrawLinkHeader(element, cue);
            // 이름은 큐가 소유한다(Blood_Node1~5처럼 같은 이펙트를 자리마다 다르게 부른다, QA O-1).
            EditorGUILayout.PropertyField(element.FindPropertyRelative("label"));
            using (new EditorGUI.DisabledScope(locked))
                DrawWhatFields(element);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("언제", EditorStyles.boldLabel);
            DrawConditionField(element, cue);
            EditorGUILayout.PropertyField(element.FindPropertyRelative("timing"));

            if (cue != null && (cue.Timing == EffectTiming.Node || cue.Timing == EffectTiming.NodeHit || cue.Timing == EffectTiming.NodeImpact))
                EditorGUILayout.PropertyField(element.FindPropertyRelative("nodeIndex"),
                    new GUIContent("nodeIndex", cue.Timing == EffectTiming.Node ? "이 노드의 입력 예정 시각." : "0 이상이면 그 노드만, 음수(-1)면 모든 노드."));

            EditorGUILayout.PropertyField(element.FindPropertyRelative("timeOffset"));

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.FloatField(new GUIContent("Pattern.ImpactOffset",
                    "패턴이 소유한 공통 앵커 보정. 칼·적·시체·투사체·카메라가 전부 이 값을 읽는다 — 여기서는 못 고친다."),
                    target.ImpactOffset);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("어디에", EditorStyles.boldLabel);
            DrawWhereFields(element, cue);

            DrawCueWarnings(cue);
        }
    }

    /// <summary>"무엇을" 필드(이름 제외) — 라이브러리 원소가 소유하는 묶음(<c>PatternEffectCue.EditorApplyLibraryValues</c>와 같은 목록).</summary>
    private static void DrawWhatFields(SerializedProperty element)
    {
        EditorGUILayout.PropertyField(element.FindPropertyRelative("prefab"));

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("소리", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(element.FindPropertyRelative("sfx"));
        EditorGUILayout.PropertyField(element.FindPropertyRelative("sfxVolume"));
        EditorGUILayout.PropertyField(element.FindPropertyRelative("sfxPitch"));
        EditorGUILayout.HelpBox(
            "소리는 2D로 재생되고 앵커를 쓰지 않습니다 — 프리팹 없이 이것만 채우면 '소리 전용 큐'입니다.\n" +
            "프리뷰는 소리를 내지 않습니다(스크럽 되감기가 오디오에는 없어 저작을 방해합니다).",
            MessageType.None);

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("재생", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(element.FindPropertyRelative("scale"));
        EditorGUILayout.PropertyField(element.FindPropertyRelative("speed"));
        EditorGUILayout.PropertyField(element.FindPropertyRelative("poolSize"));
    }

    /// <summary>"어디에" 필드 — 큐가 소유한다(라이브러리 원소에서는 배치 기본값).</summary>
    private void DrawWhereFields(SerializedProperty element, PatternEffectCue cue)
    {
        EditorGUILayout.PropertyField(element.FindPropertyRelative("anchor"));
        EditorGUILayout.PropertyField(element.FindPropertyRelative("follow"));

        if (cue != null && cue.UsesBlade)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(element.FindPropertyRelative("bladeT"));
            if (EditorGUI.EndChangeCheck()) bladeCacheKey = null;   // 경로를 다시 그린다

            EditorGUILayout.PropertyField(element.FindPropertyRelative("alignToBlade"));
        }

        EditorGUILayout.PropertyField(element.FindPropertyRelative("positionOffset"));
        EditorGUILayout.PropertyField(element.FindPropertyRelative("rotationOffset"));
    }

    /// <summary>
    /// 조건 드롭다운. <b><c>Attacker.Enemy</c>에서는 <c>Parry</c>를 감춘다</b> —
    /// 그 역할에서는 적이 막지 않으므로 고를 수 있는 것 자체가 함정이다.
    /// </summary>
    private void DrawConditionField(SerializedProperty element, PatternEffectCue cue)
    {
        var property = element.FindPropertyRelative("condition");
        bool enemyAttacks = target.Attacker == Attacker.Enemy;

        // 노드 칼 닿는 순간은 노드 결과만, 나머지는 패턴 결과만 — 둘을 섞지 않는다(docs/NodeImpactEffect D2).
        var values = cue != null && cue.Timing == EffectTiming.NodeImpact
            ? new[] { EffectCondition.Always, EffectCondition.Matched, EffectCondition.OffKey }
            : enemyAttacks
                ? new[] { EffectCondition.Always, EffectCondition.Success, EffectCondition.Evade }
                : new[] { EffectCondition.Always, EffectCondition.Success, EffectCondition.Parry, EffectCondition.Evade };

        var labels = new GUIContent[values.Length];
        for (int i = 0; i < values.Length; i++)
            labels[i] = new GUIContent($"{values[i]}  —  {DescribeCondition(values[i], enemyAttacks)}");

        int current = System.Array.IndexOf(values, (EffectCondition)property.enumValueIndex);

        // 지금 값이 이 타이밍에서 못 쓰는 조건이면(예: 새 큐의 기본 Success를 NodeImpact로 바꿈) 첫 항목으로 맞춘다 —
        // 안 그러면 화면엔 첫 항목이 보이는데 실제 값은 그대로라 재생되지 않는다(QA_NodeImpactEffect BUG-1).
        if (current < 0)
        {
            current = 0;
            property.enumValueIndex = (int)values[0];
        }

        EditorGUI.BeginChangeCheck();
        int picked = EditorGUILayout.Popup(new GUIContent("condition"), current, labels);
        if (EditorGUI.EndChangeCheck())
            property.enumValueIndex = (int)values[picked];
    }

    private static string DescribeCondition(EffectCondition condition, bool enemyAttacks)
    {
        switch (condition)
        {
            case EffectCondition.Always: return "성패와 무관";
            case EffectCondition.Success: return enemyAttacks ? "받아쳐 밀어냄 (knockBack)" : "벤다";
            case EffectCondition.Parry: return "적이 제자리에서 막음 (parry)";
            case EffectCondition.Matched: return "그 노드 정타";
            case EffectCondition.OffKey: return "그 노드 변칙타 (다른 키)";
            default: return enemyAttacks ? "플레이어 피격 (evade)" : "적이 물러남 (evade)";
        }
    }

    private void DrawCueWarnings(PatternEffectCue cue)
    {
        if (cue == null) return;

        if (!cue.IsUsable)
        {
            EditorGUILayout.HelpBox("프리팹도 소리도 비어 있습니다 — 이 큐는 예약조차 되지 않습니다(정상적인 '무연출').", MessageType.None);
            return;
        }

        if (!cue.IsConditionValidForTiming)
        {
            EditorGUILayout.HelpBox(
                cue.Timing == EffectTiming.NodeImpact
                    ? $"NodeImpact에 조건 {cue.Condition}은 쓸 수 없습니다 — 무관(Always)·정타(Matched)·변칙타(OffKey) 중에서 고르세요. 재생되지 않습니다."
                    : $"조건 {cue.Condition}(노드 결과)은 NodeImpact에서만 씁니다 — 타이밍을 NodeImpact로 바꾸거나 조건을 고르세요. 재생되지 않습니다.",
                MessageType.Error);
            return;
        }

        if (cue.Timing == EffectTiming.NodeImpact)
        {
            EditorGUILayout.HelpBox(
                "노드 입력이 적중(정타·변칙타)하면 그 칼이 닿는 순간 + timeOffset에 뜹니다 — 시각은 플레이어 베기·적 맞는 동작과 같은 함수가 정합니다.\n" +
                "다음 입력이 그 베기를 끊으면(칼이 안 닿으면) 뜨지 않습니다. 놓친 노드에서는 뜨지 않습니다.\n" +
                "타임라인의 막대는 대상 노드마다 하나이고, 노드 간격·BPM 가정(위 툴바)으로 그립니다. 마지막 노드는 t = 0(절단 순간)입니다.",
                MessageType.Info);
            if (NodeImpactTimes(cue).Count == 0)
                EditorGUILayout.HelpBox("대상 노드에 쓸 클립이 없어(콤보 변주·키 세트) 미리보기 시각을 못 구했습니다.", MessageType.Warning);
            return;
        }

        if (cue.Timing == EffectTiming.NodeHit)
        {
            EditorGUILayout.HelpBox(
                "합이 나가는 노드마다 발사되는 큐입니다(입력이든 대체 재생이든) — 시각이 아니라 사건에 붙으므로 timeOffset과 타임라인이 의미가 없습니다.\n" +
                "NodeIndex가 0 이상이면 그 노드에서만, 음수면 모든 합 노드에서 뜹니다.\n" +
                "조건은 Always여야 합니다(합 순간에는 성패가 아직 안 정해집니다).",
                cue.NeedsOutcome ? MessageType.Error : MessageType.Info);
            return;
        }

        if (cue.IsEventDriven)
        {
            EditorGUILayout.HelpBox(
                "연타 타격마다 발사되는 큐입니다 — 시각이 아니라 사건에 붙으므로 timeOffset과 타임라인이 의미가 없습니다.\n" +
                "⚠ 조건은 Always여야 합니다(타격 순간에는 성패가 아직 안 정해집니다).\n" +
                "⚠ 풀 크기를 넉넉히: 초당 8타 × 이펙트 수명이 동시 인스턴스 수입니다.",
                cue.NeedsOutcome ? MessageType.Error : MessageType.Info);
            return;
        }

        float time = ResolveCueTime(cue);

        if (!cue.IsTimingValid(time, LastNodeTime()))
        {
            EditorGUILayout.HelpBox(
                $"조건이 {cue.Condition}인데 성패가 정해지는 LastNode({LastNodeTime():0.00}s)보다 이른 " +
                $"{time:0.00}s에 걸려 있습니다. 런타임이 폐기합니다 — 시각을 뒤로 옮기거나 조건을 Always로.",
                MessageType.Error);
        }

        // ⚠ 소리 전용 큐에서는 오탐이다 — 프리팹이 없는 것이 정상 상태다.
        if (cue.Prefab != null && cue.Prefab.GetComponentInChildren<ParticleSystem>(true) == null)
            EditorGUILayout.HelpBox("프리팹에 ParticleSystem이 없습니다 — 아무것도 보이지 않습니다.", MessageType.Warning);

        if (cue.Anchor == EffectAnchor.PlayerWeapon && !cue.Follow)
            EditorGUILayout.HelpBox("칼날 앵커인데 follow가 꺼져 있습니다 — 발사 순간 자리에만 남고 칼을 따라가지 않습니다.", MessageType.Info);
    }

    /// <summary>
    /// 프리뷰 배우 설정. <b>큐 상세 안이 아니라 프리뷰 바로 아래</b>에 산다 —
    /// 큐가 하나도 없는 새 패턴에서는 상세 영역 자체가 그려지지 않아, 거기 두면
    /// <b>프리팹을 지정할 방법이 없는 막다른 길</b>이 된다.
    /// </summary>
    private void DrawPreviewSettings()
    {
        // 아직 배우가 없으면 펼쳐 둔다 — 지금 필요한 것이 이것 하나뿐이다.
        if (playerPrefab == null) previewSettingsExpanded = true;

        previewSettingsExpanded = EditorGUILayout.Foldout(previewSettingsExpanded,
            playerPrefab != null ? $"프리뷰 배우  ({playerPrefab.name})" : "프리뷰 배우  — 플레이어 프리팹을 지정하세요", true);

        if (!previewSettingsExpanded) return;

        EditorGUI.BeginChangeCheck();
        playerPrefab = (GameObject)EditorGUILayout.ObjectField("플레이어 프리팹", playerPrefab, typeof(GameObject), false);
        enemyPrefab = (GameObject)EditorGUILayout.ObjectField("적 프리팹", enemyPrefab, typeof(GameObject), false);
        bladeNodeName = EditorGUILayout.TextField(new GUIContent("칼날 노드 이름",
            "같은 이름 노드가 2단이면 메쉬가 달린 '안쪽'을 찾는다."), bladeNodeName);
        duelDistance = EditorGUILayout.FloatField("결투 거리", duelDistance);

        if (EditorGUI.EndChangeCheck())
        {
            SavePref(PrefKeyPlayer, playerPrefab);
            SavePref(PrefKeyEnemy, enemyPrefab);
            bladeCacheKey = null;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            impactAnchorLocal = EditorGUILayout.Vector3Field(new GUIContent("임팩트 앵커 (플레이어 로컬)",
                "씬에서 ImpactAnchor는 플레이어의 자식이다. 그 로컬 좌표를 그대로 쓴다 — BattleScene 기본값은 (0, 0, 1), 즉 발밑 높이 1m 앞."),
                impactAnchorLocal);

            if (GUILayout.Button("씬에서 읽기", GUILayout.Width(90f)))
                PullImpactAnchorFromScene();
        }
    }

    // ── 타임라인 ────────────────────────────────────────────────────────────

    private void DrawTimeline()
    {
        Rect rect = GUILayoutUtility.GetRect(position.width, TimelineHeight, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.16f));

        var (min, max) = ScrubRange();
        float span = Mathf.Max(max - min, 0.01f);

        float X(float time) => rect.x + (time - min) / span * rect.width;

        cueBars.Clear();

        void DrawCueBar(int index, float time, float duration, float y, float height, bool valid, EffectCondition condition, bool selected)
        {
            float x0 = X(time);
            float x1 = X(time + duration);
            Color color = valid ? ConditionColor(condition) : new Color(1f, 0.25f, 0.2f);

            var bar = new Rect(x0, y, Mathf.Max(x1 - x0, 3f), height);
            cueBars.Add(new CueBar { rect = bar, index = index, time = time });   // 잡고 옮기기(docs/EffectLibrary D7)
            EditorGUI.DrawRect(bar, color * new Color(1f, 1f, 1f, 0.55f));
            EditorGUI.DrawRect(new Rect(x0 - 1f, y, 2f, height), color);
            if (selected) EditorGUI.DrawRect(new Rect(x0 - 1f, y - 2f, 2f, height + 4f), Color.white);
        }

        // 기준점 눈금 — 패턴 진행 전체가 축이다(임팩트만이 아니다).
        DrawTick(rect, X(StartTime()), "start", new Color(0.5f, 0.5f, 0.5f));

        float[] nodes = NodeTimes();
        for (int i = 0; i < nodes.Length; i++)
            DrawTick(rect, X(nodes[i]), $"n{i}", new Color(0.45f, 0.6f, 0.75f));

        DrawTick(rect, X(LastNodeTime()), "last", new Color(0.9f, 0.75f, 0.35f));
        DrawTick(rect, X(0f), "impact", new Color(1f, 0.4f, 0.25f));

        // 노드 칼 닿음 눈금(n′) — 팔레트 배치가 여기 붙으면 NodeImpact 큐가 된다. 마지막 노드는 impact와 같은 자리라 뺀다.
        foreach (var tick in PlacementTicks())
            if (tick.timing == EffectTiming.NodeImpact)
                DrawTick(rect, X(tick.time), tick.label, new Color(0.3f, 0.95f, 0.85f, 0.6f), 16f);

        // 큐 막대
        if (target.EffectCues != null)
        {
            float laneTop = rect.y + 28f;
            float laneHeight = 12f;

            for (int i = 0; i < target.EffectCues.Count; i++)
            {
                var cue = target.EffectCues[i];
                if (cue == null || !cue.IsUsable) continue;

                // 노드 칼 닿는 순간은 대상 노드마다 막대 하나 — 나머지 사건 큐는 놓을 자리가 없다.
                bool nodeImpact = cue.Timing == EffectTiming.NodeImpact;
                if (cue.IsEventDriven && !nodeImpact) continue;

                bool valid = cue.IsConditionValidForTiming;
                float y = laneTop + (i % 4) * (laneHeight + 3f);

                if (nodeImpact)
                {
                    foreach (float impact in NodeImpactTimes(cue))
                        DrawCueBar(i, impact, EffectDuration(cue), y, laneHeight, valid, cue.Condition, i == cueList.index);
                    continue;
                }

                float time = ResolveCueTime(cue);
                DrawCueBar(i, time, EffectDuration(cue), y, laneHeight, valid && cue.IsTimingValid(time, LastNodeTime()),
                           cue.Condition, i == cueList.index);
            }
        }

        // 스크럽 헤드
        float headX = X(t);
        EditorGUI.DrawRect(new Rect(headX, rect.y, 1f, rect.height), Color.white);

        HandleTimelineInput(rect, min, span);

        var label = new Rect(rect.x + 4f, rect.yMax - 16f, rect.width - 8f, 14f);
        EditorGUI.LabelField(label,
            SelectedEntry() != null
                ? $"t = {t:0.000}s   ·   클릭 = '{SelectedEntry().Cue.Label}' 놓기 (눈금에 붙음, Alt = 안 붙음)   ·   막대 드래그 = 이동 (Shift = 기준 갈아타기)   ·   우클릭 = 메뉴"
                : $"t = {t:0.000}s (임팩트 기준)   ·   노드 간격 {nodeInterval:0.00}s 가정   ·   드래그로 스크럽   ·   막대 드래그 = 이동",
            EditorStyles.miniLabel);
    }

    private static Color ConditionColor(EffectCondition condition)
    {
        switch (condition)
        {
            case EffectCondition.Always: return new Color(0.6f, 0.6f, 0.65f);
            case EffectCondition.Success: return new Color(0.35f, 0.85f, 0.45f);
            case EffectCondition.Parry: return new Color(1f, 0.8f, 0.3f);
            case EffectCondition.Matched: return new Color(0.3f, 0.95f, 0.85f);
            case EffectCondition.OffKey: return new Color(0.85f, 0.5f, 1f);
            default: return new Color(0.5f, 0.7f, 1f);
        }
    }

    private static void DrawTick(Rect rect, float x, string label, Color color, float labelY = 2f)
    {
        EditorGUI.DrawRect(new Rect(x, rect.y, 1f, rect.height - 18f), color * new Color(1f, 1f, 1f, 0.7f));
        var labelRect = new Rect(x + 3f, rect.y + labelY, 60f, 14f);

        var previous = GUI.color;
        GUI.color = color;
        EditorGUI.LabelField(labelRect, label, EditorStyles.miniLabel);
        GUI.color = previous;
    }

    // ── 프리뷰 ──────────────────────────────────────────────────────────────

    private void DrawPreview()
    {
        Rect rect = GUILayoutUtility.GetRect(position.width, PreviewHeight, GUILayout.ExpandWidth(true));

        if (playerPrefab == null)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f));
            EditorGUI.LabelField(rect, "바로 아래 '프리뷰 배우'에서 플레이어 프리팹을 지정하면 프리뷰가 뜹니다.",
                EditorStyles.centeredGreyMiniLabel);
            return;
        }

        HandlePreviewInput(rect);
        if (Event.current.type != EventType.Repaint) return;

        previewUtil ??= new PreviewRenderUtility();

        EnsureInstances();
        PoseActors();
        RefreshBladePath();
        SyncPreviewEffects();

        previewUtil.BeginPreview(rect, GUIStyle.none);
        SetupCameraAndLights();
        previewUtil.Render(true);
        var texture = previewUtil.EndPreview();
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);

        DrawBladeOverlay(rect);
    }

    private void EnsureInstances()
    {
        if (cachedPlayerPrefab != playerPrefab)
        {
            if (playerInstance != null) DestroyImmediate(playerInstance);
            playerInstance = null;
            cachedPlayerPrefab = playerPrefab;
            bladeCacheKey = null;

            if (playerPrefab != null)
            {
                playerInstance = Instantiate(playerPrefab);
                playerInstance.hideFlags = HideFlags.HideAndDontSave;
                previewUtil.AddSingleGO(playerInstance);
            }
        }

        if (cachedEnemyPrefab != enemyPrefab)
        {
            if (enemyInstance != null) DestroyImmediate(enemyInstance);
            enemyInstance = null;
            cachedEnemyPrefab = enemyPrefab;

            if (enemyPrefab != null)
            {
                enemyInstance = Instantiate(enemyPrefab);
                enemyInstance.hideFlags = HideFlags.HideAndDontSave;
                previewUtil.AddSingleGO(enemyInstance);
            }
        }
    }

    /// <summary>
    /// 플레이어는 +Z를 보고, 적은 임팩트 간격 앞에서 마주 본다(트리머·슬라이서와 같은 규약).
    /// 적은 제자리이고 플레이어만 노드별 거리·높이 커브대로 움직인다 — 런타임·동작 단계와 같은 모델(docs/DuelDistanceCurve/Plan_NodeDuelCurve).
    /// </summary>
    private void PoseActors()
    {
        if (IsCombo)
        {
            PoseCombo();
            return;
        }

        var playerClip = PlayerClip();
        PoseActorAt(playerInstance, playerClip, HasStarted(playerClip), target.PlayerExchangeClips,
            PlayerPlacement(t), Quaternion.identity);

        // 적의 결정타는 Attacker.Enemy면 공격, 아니면 처치 확정 뒤의 사망이다(견제는 합에 진다).
        var enemyClip = EnemyClip();
        bool enemyStarted = target.Attacker == Attacker.Enemy
            ? HasStarted(enemyClip)
            : enemyClip != null && enemyClip.IsUsable && enemyClip == target.EnemyDeath && t >= -goodWindow;
        PoseActorAt(enemyInstance, enemyClip, enemyStarted, target.EnemyExchangeClips,
            EnemyPlacement(), Quaternion.Euler(0f, 180f, 0f));
    }

    // ── 결투 거리(노드별 커브) ───────────────────────────────────────────────

    private float[] NodeEndRel() => DuelGap.NodeEndRelOf(NodeTimes());

    /// <summary>적 자리 = 임팩트(t = 0) 간격. 커브가 없으면 결투 거리 + 패턴 보정(런타임 상수 경로).</summary>
    private Vector3 EnemyPlacement() =>
        Vector3.forward * (target != null ? target.DuelGapAt(0f, duelDistance, NodeEndRel()) : duelDistance);

    /// <summary>플레이어 자리 — 적이 고정이므로 간격이 줄면 플레이어가 앞으로 나간다. 높이 커브도 싣는다.</summary>
    private Vector3 PlayerPlacement(float rel)
    {
        if (target == null) return Vector3.zero;
        var ends = NodeEndRel();
        float impactGap = target.DuelGapAt(0f, duelDistance, ends);
        return Vector3.forward * (impactGap - target.DuelGapAt(rel, duelDistance, ends))
             + Vector3.up * target.DuelHeightAt(rel, ends);
    }

    // ── 콤보(노드별 클립) ────────────────────────────────────────────────────
    //
    // 콤보 패턴은 결정타·합 슬롯이 비어 있고 클립이 노드별 comboVariants에 있다. 노드마다 자리·배속은
    // 런타임과 같은 함수(KeySlashPlayback.Resolve/ResolveEnemy)가 정한다 — 동작 단계 PlaceComboPair와 같은 호출이다.

    private bool IsCombo => target != null && target.HasCombo && !target.IsMash;

    private KeySlashSet keySet;

    /// <summary>적 기본 맞는 동작(변주에 적 클립이 없을 때)을 주는 세트 — 동작 단계와 같은 방식으로 첫 에셋을 쓴다.</summary>
    private KeySlashSet KeySet
    {
        get
        {
            if (keySet == null)
            {
                var guids = AssetDatabase.FindAssets("t:KeySlashSet");
                if (guids.Length > 0) keySet = AssetDatabase.LoadAssetAtPath<KeySlashSet>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            return keySet;
        }
    }

    private struct ComboNode
    {
        public int index;
        public float at;                 // 노드 입력 시각(임팩트 기준)
        public ClipAlignment player;
        public KeySlashPlayback.Play play;
        public ClipAlignment enemy;
        public float enemyStart, enemySkip, enemySpeed;
    }

    private bool TryComboNode(int node, float[] nodes, out ComboNode result)
    {
        result = default;
        var v = target.ComboVariantAt(node);
        if (v == null || v.clip == null || !v.clip.IsUsable) return false;

        bool isLast = node == nodes.Length - 1;
        // 마지막 노드는 칼이 t = 0(절단 순간)에 닿도록 역산한다 — Deadline + ImpactOffset = 0.
        var info = new KeySlashInfo(target.AllData[node].index, 0, KeySlashKind.Matched, target, node, isLast,
                                    isLast ? DeadlineTime() : float.NaN, previewBpm, isLast ? float.NaN : nodes[node + 1]);
        var play = KeySlashPlayback.Resolve(v.clip, info, nodes[node], 1f / 60f);
        if (play.IsEmpty) return false;

        result.index = node;
        result.at = nodes[node];
        result.player = v.clip;
        result.play = play;

        var enemy = KeySet != null ? KeySet.HitClipOf(v) : v.enemyClip;
        if (enemy != null && enemy.IsUsable)
        {
            KeySlashPlayback.ResolveEnemy(enemy, play, result.at, out result.enemySpeed, out result.enemySkip, out float delay);
            result.enemy = enemy;
            result.enemyStart = result.at + delay;
        }
        return true;
    }

    /// <summary>
    /// 지금 t에 재생 중인 노드(플레이어 · 적 각각). 첫 노드 전에는 첫 노드의 시작 포즈로 선다.
    /// 클립은 트림 끝 뒤로도 이어 재생된다(다음 노드가 끊는다) — 런타임과 같다.
    /// </summary>
    private bool ResolveComboAt(float time, out ComboNode player, out bool hasEnemy, out ComboNode enemy)
    {
        player = default;
        enemy = default;
        hasEnemy = false;
        bool hasPlayer = false, hasFirst = false;
        ComboNode first = default;

        var nodes = NodeTimes();
        for (int i = 0; i < nodes.Length; i++)
        {
            if (!TryComboNode(i, nodes, out var n)) continue;
            if (!hasFirst) { first = n; hasFirst = true; }
            if (time >= n.at) { player = n; hasPlayer = true; }
            if (n.enemy != null && time >= n.enemyStart) { enemy = n; hasEnemy = true; }
        }

        if (!hasPlayer && hasFirst) { player = first; hasPlayer = true; }
        return hasPlayer;
    }

    private static float ComboPlayerTime(in ComboNode n, float time) =>
        Mathf.Min(n.play.From + Mathf.Max(time - n.at, 0f) * n.play.Speed, n.player.Clip.length);

    private void PoseCombo()
    {
        bool hasPlayer = ResolveComboAt(t, out var p, out bool hasEnemy, out var e);

        PoseActor(playerInstance, hasPlayer ? p.player : null, hasPlayer ? ComboPlayerTime(p, t) : 0f,
                  PlayerPlacement(t), Quaternion.identity);

        float enemyTime = hasEnemy
            ? Mathf.Min(e.enemy.StartOffset + e.enemySkip + (t - e.enemyStart) * e.enemySpeed, e.enemy.Clip.length)
            : 0f;
        PoseActor(enemyInstance, hasEnemy ? e.enemy : null, enemyTime, EnemyPlacement(), Quaternion.Euler(0f, 180f, 0f));
    }

    /// <summary>임팩트 정렬로 예약된 결정타가 지금 t에 이미 재생을 시작했는가.</summary>
    private bool HasStarted(ClipAlignment clip) =>
        clip != null && clip.IsUsable &&
        DuetTimeline.ClipTimeOf(clip.StartOffset + clip.ResolvedImpactSpan, clip.Speed, t) >= clip.StartOffset;

    /// <summary>
    /// 결정타가 아직 시작 안 했으면 지금 t에 재생 중인 합(§6-1)으로 세운다 — 런타임과 같은 규칙:
    /// 노드 i의 합은 노드 시각에 트림 시작부터 박 배속으로 나가고, 결정타가 시작하면 결정타가 이긴다.
    /// </summary>
    private void PoseActorAt(GameObject instance, ClipAlignment decisive, bool decisiveStarted,
        IReadOnlyList<ClipAlignment> exchanges, Vector3 placement, Quaternion facing)
    {
        if (!decisiveStarted && TryExchangeAt(exchanges, out var exchange, out float clipTime))
        {
            PoseActor(instance, exchange, clipTime, placement, facing);
            return;
        }

        PoseActor(instance, decisive, placement, facing);
    }

    private bool TryExchangeAt(IReadOnlyList<ClipAlignment> exchanges, out ClipAlignment clip, out float clipTime)
    {
        clip = null;
        clipTime = 0f;
        if (exchanges == null || target.IsMash) return false;

        float[] nodes = NodeTimes();
        int count = Mathf.Min(exchanges.Count, nodes.Length - 1);
        for (int i = count - 1; i >= 0; i--)
        {
            var candidate = exchanges[i];
            if (candidate == null || !candidate.IsUsable || t < nodes[i]) continue;

            float rate = BeatClip.PlaySpeed(candidate.ResolvedDuration / candidate.Speed, candidate.Beats, previewBpm);
            // 박이 지나도 클립은 트림 뒤로 이어 재생된다(다음 합·결정타가 끊는다).
            clip = candidate;
            clipTime = Mathf.Min(candidate.StartOffset + (t - nodes[i]) * candidate.Speed * rate, candidate.Clip.length);
            return true;
        }

        return false;
    }

    private ClipAlignment PlayerClip() =>
        target.Attacker == Attacker.Enemy ? target.PlayerParry : target.PlayerAttack;

    private ClipAlignment EnemyClip()
    {
        if (target.Attacker == Attacker.Enemy) return target.EnemyAttack;

        // 처치 확정(임팩트 0.1초 전)까지는 견제가, 그 뒤로는 사망이 애니메이터를 점유한다 — 런타임과 같은 진행.
        bool beforeHandoff = t < -goodWindow;
        var feint = target.EnemyFeint;
        var death = target.EnemyDeath;

        if (feint != null && feint.IsUsable && (beforeHandoff || death == null || !death.IsUsable)) return feint;
        return death;
    }

    /// <summary>
    /// 배우를 지금 <c>t</c>의 포즈로 세운다. <b>중립에서 샘플링한 뒤 배치를 합성</b>한다 —
    /// <see cref="AnimationClip.SampleAnimation"/>이 루트를 클립 값으로 덮어쓰기 때문이다(트리머와 같은 함정).
    /// </summary>
    private void PoseActor(GameObject instance, ClipAlignment alignment, Vector3 placement, Quaternion facing)
    {
        float clipTime = 0f;
        if (alignment != null && alignment.IsUsable)
        {
            float impact = alignment.StartOffset + alignment.ResolvedImpactSpan;
            clipTime = DuetTimeline.ClampToTrim(
                DuetTimeline.ClipTimeOf(impact, alignment.Speed, t),
                alignment.StartOffset, alignment.StartOffset + alignment.ResolvedDuration);
        }

        PoseActor(instance, alignment, clipTime, placement, facing);
    }

    private void PoseActor(GameObject instance, ClipAlignment alignment, float clipTime, Vector3 placement, Quaternion facing)
    {
        if (instance == null) return;

        var tr = instance.transform;
        tr.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        if (alignment != null && alignment.IsUsable)
            alignment.Clip.SampleAnimation(instance, clipTime);

        Quaternion rootRotation = tr.localRotation;
        tr.SetPositionAndRotation(placement, facing * rootRotation);
    }

    private void SetupCameraAndLights()
    {
        Bounds b = CombinedBounds();

        var cam = previewUtil.camera;
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 1000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.18f, 0.18f, 0.18f);

        float radius = Mathf.Max(b.extents.magnitude, 0.1f);
        float dist = radius / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * zoom;

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 camPos = b.center + rot * new Vector3(0f, 0f, -dist);
        cam.transform.position = camPos;
        cam.transform.rotation = Quaternion.LookRotation(b.center - camPos);

        previewUtil.ambientColor = new Color(0.4f, 0.4f, 0.4f);
        if (previewUtil.lights.Length > 0)
        {
            previewUtil.lights[0].intensity = 1.1f;
            previewUtil.lights[0].transform.rotation = Quaternion.Euler(35f, 40f, 0f);
        }
        if (previewUtil.lights.Length > 1)
        {
            previewUtil.lights[1].intensity = 0.6f;
            previewUtil.lights[1].transform.rotation = Quaternion.Euler(-20f, -140f, 0f);
        }
    }

    private Bounds CombinedBounds()
    {
        bool any = false;
        var result = new Bounds(Vector3.forward * (duelDistance * 0.5f), Vector3.one * 2f);

        foreach (var instance in new[] { playerInstance, enemyInstance })
        {
            if (instance == null) continue;

            foreach (var r in instance.GetComponentsInChildren<Renderer>())
            {
                if (!any) { result = r.bounds; any = true; }
                else result.Encapsulate(r.bounds);
            }
        }

        return result;
    }

    private float yaw = 120f;
    private float pitch = 10f;
    private float zoom = 1.2f;
    private bool previewSettingsExpanded = true;

    /// <summary>임팩트 앵커의 <b>플레이어 로컬</b> 좌표. 씬 기본값(BattleScene) = 발밑 높이 1m 앞.</summary>
    private Vector3 impactAnchorLocal = new Vector3(0f, 0f, 1f);

    private void HandlePreviewInput(Rect rect)
    {
        Event e = Event.current;
        if (!rect.Contains(e.mousePosition)) return;

        if (e.type == EventType.MouseDrag && e.button == 0 && !e.alt)
        {
            // Shift 드래그는 칼날 경로 클릭과 헷갈리지 않게 회전 전용으로 둔다.
            yaw += e.delta.x;
            pitch = Mathf.Clamp(pitch - e.delta.y, -89f, 89f);
            e.Use();
            Repaint();
        }
        else if (e.type == EventType.ScrollWheel)
        {
            zoom = Mathf.Clamp(zoom + e.delta.y * 0.05f, 0.2f, 5f);
            e.Use();
            Repaint();
        }
    }

    // ── 칼날 경로 ───────────────────────────────────────────────────────────

    private void RefreshBladePath()
    {
        if (playerInstance == null) return;

        if (bladeNode == null || !bladeNode.IsChildOf(playerInstance.transform))
        {
            bladeNode = FindBladeNode(playerInstance.transform);
            bladePath = new BladePath(bladeNode);
            bladeCacheKey = null;
        }

        var cue = SelectedCue();
        float bladeT = cue != null && cue.UsesBlade ? cue.BladeT : 1f;

        if (IsCombo)
        {
            RefreshComboBladePath(bladeT);
            return;
        }

        var clip = PlayerClip();
        string key = $"{(clip != null && clip.Clip != null ? clip.Clip.name : "-")}|{bladeT}|{duelDistance}|{nodeInterval}|{goodWindow}|{playerInstance.GetInstanceID()}";
        if (key == bladeCacheKey) return;

        bladeCacheKey = key;
        bladeWorldPath.Clear();
        bladePathTimes.Clear();

        if (clip == null || !clip.IsUsable || bladePath == null || !bladePath.IsValid) return;

        // 트림 구간 전체를 훑어 '칼이 지나간 자리'를 만든다. 샘플링이 무거우므로 값이 바뀔 때만 다시 만든다.
        float impact = clip.StartOffset + clip.ResolvedImpactSpan;
        float relStart = DuetTimeline.RelativeOf(impact, clip.Speed, clip.StartOffset);
        float relEnd = DuetTimeline.RelativeOf(impact, clip.Speed, clip.StartOffset + clip.ResolvedDuration);

        for (int i = 0; i < BladeSamples; i++)
        {
            float rel = Mathf.Lerp(relStart, relEnd, i / (float)(BladeSamples - 1));
            float clipTime = DuetTimeline.ClampToTrim(
                DuetTimeline.ClipTimeOf(impact, clip.Speed, rel),
                clip.StartOffset, clip.StartOffset + clip.ResolvedDuration);

            // 그 순간의 플레이어 자리(거리 커브)에 세워 샘플링한다 — 화면의 배우와 같은 자리에 경로가 그려진다.
            PoseActor(playerInstance, clip, clipTime, PlayerPlacement(rel), Quaternion.identity);

            bladeWorldPath.Add(bladePath.WorldPoint(bladeT));
            bladePathTimes.Add(rel);
        }

        PoseActors();   // 샘플링으로 흐트러진 포즈를 현재 t로 되돌린다
    }

    /// <summary>
    /// 콤보는 지금 t에 재생 중인 노드의 클립으로 칼날 경로를 그린다(노드를 넘기면 그 노드의 경로로 바뀐다).
    /// 시각 축은 그 노드의 재생 구간(From → End, 런타임 배속)이다.
    /// </summary>
    private void RefreshComboBladePath(float bladeT)
    {
        bool has = ResolveComboAt(t, out var n, out _, out _);
        string key = has
            ? $"combo|{n.index}|{n.player.Clip.name}|{bladeT}|{duelDistance}|{nodeInterval}|{goodWindow}|{previewBpm}|{playerInstance.GetInstanceID()}"
            : "combo|-";
        if (key == bladeCacheKey) return;

        bladeCacheKey = key;
        bladeWorldPath.Clear();
        bladePathTimes.Clear();
        if (!has || bladePath == null || !bladePath.IsValid) return;

        for (int i = 0; i < BladeSamples; i++)
        {
            float clipTime = Mathf.Lerp(n.play.From, n.play.End, i / (float)(BladeSamples - 1));
            float rel = n.at + (clipTime - n.play.From) / n.play.Speed;

            PoseActor(playerInstance, n.player, clipTime, PlayerPlacement(rel), Quaternion.identity);
            bladeWorldPath.Add(bladePath.WorldPoint(bladeT));
            bladePathTimes.Add(rel);
        }

        PoseActors();
    }

    /// <summary>
    /// 칼날 노드를 찾는다. <b>같은 이름 노드가 2단</b>이라 이름만 보면 바깥(빈) 노드를 잡는다 —
    /// 렌더러를 가진 쪽을 고른다(<c>WeaponTrailController</c>가 겪은 그 함정).
    /// </summary>
    private Transform FindBladeNode(Transform root)
    {
        Transform fallback = null;

        foreach (var tr in root.GetComponentsInChildren<Transform>(true))
        {
            if (!tr.name.Contains(bladeNodeName)) continue;

            fallback ??= tr;
            if (tr.GetComponentInChildren<Renderer>() != null) return tr;
        }

        return fallback;
    }

    /// <summary>
    /// 경로를 프리뷰 위에 겹쳐 그리고, <b>클릭하면 그 프레임의 시각을 큐의 <c>timeOffset</c>으로</b> 넣는다.
    /// 칼이 표적을 스치는 지점을 찍으면 타이밍이 그 자리에서 정해진다 — 숫자를 손으로 맞출 일이 없다.
    /// </summary>
    private void DrawBladeOverlay(Rect rect)
    {
        if (bladeWorldPath.Count < 2 || previewUtil?.camera == null) return;

        var cam = previewUtil.camera;
        var screen = new List<Vector2>(bladeWorldPath.Count);

        foreach (var world in bladeWorldPath)
        {
            Vector3 viewport = cam.WorldToViewportPoint(world);
            if (viewport.z <= 0f) { screen.Add(new Vector2(float.NaN, float.NaN)); continue; }

            screen.Add(new Vector2(rect.x + viewport.x * rect.width, rect.y + (1f - viewport.y) * rect.height));
        }

        Handles.BeginGUI();
        Handles.color = new Color(1f, 0.85f, 0.3f, 0.8f);

        for (int i = 1; i < screen.Count; i++)
        {
            if (float.IsNaN(screen[i].x) || float.IsNaN(screen[i - 1].x)) continue;
            Handles.DrawAAPolyLine(2f, screen[i - 1], screen[i]);
        }

        // 현재 t의 지점을 강조
        int nearestToNow = NearestSampleIndex(t);
        if (nearestToNow >= 0 && !float.IsNaN(screen[nearestToNow].x))
        {
            Handles.color = Color.white;
            Handles.DrawSolidDisc(screen[nearestToNow], Vector3.forward, 3.5f);
        }

        Handles.EndGUI();

        HandleBladeClick(rect, screen);
    }

    private int NearestSampleIndex(float time)
    {
        int best = -1;
        float bestDelta = float.MaxValue;

        for (int i = 0; i < bladePathTimes.Count; i++)
        {
            float delta = Mathf.Abs(bladePathTimes[i] - time);
            if (delta >= bestDelta) continue;

            bestDelta = delta;
            best = i;
        }

        return best;
    }

    private void HandleBladeClick(Rect rect, List<Vector2> screen)
    {
        Event e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 1) return;   // 우클릭 = 경로에서 시각 집기
        if (!rect.Contains(e.mousePosition)) return;

        var cue = SelectedCue();
        if (cue == null || cueList.index < 0) return;

        int best = -1;
        float bestDistance = 24f;

        for (int i = 0; i < screen.Count; i++)
        {
            if (float.IsNaN(screen[i].x)) continue;

            float d = Vector2.Distance(screen[i], e.mousePosition);
            if (d >= bestDistance) continue;

            bestDistance = d;
            best = i;
        }

        if (best < 0) return;

        // 집은 시각을 그 큐의 기준점 기준 오프셋으로 되돌린다 — 기준점이 바뀌어도 화면 위치가 유지된다.
        float picked = bladePathTimes[best];
        float baseTime = ResolveCueTime(cue) - cue.TimeOffset;

        // 노드 칼 닿는 순간은 집은 시각에 가장 가까운 대상 노드가 기준이다(경로는 지금 노드의 칼이다).
        if (cue.Timing == EffectTiming.NodeImpact)
        {
            float bestGap = float.PositiveInfinity;
            foreach (float time in NodeImpactTimes(cue))
            {
                float node = time - cue.TimeOffset;
                if (Mathf.Abs(picked - node) < bestGap) { bestGap = Mathf.Abs(picked - node); baseTime = node; }
            }
        }

        var element = cuesProperty.GetArrayElementAtIndex(cueList.index);
        element.FindPropertyRelative("timeOffset").floatValue = picked - baseTime;
        if (serialized.ApplyModifiedProperties()) MarkDirty();

        t = picked;
        e.Use();
        Repaint();
    }

    // ── 프리뷰 파티클 ───────────────────────────────────────────────────────

    /// <summary>
    /// 큐 프리팹을 프리뷰 씬에 붙이고 <b><see cref="ParticleSystem.Simulate"/>로 그 시각의 상태를 그린다</b>.
    /// <c>Play()</c>로는 앞으로만 갈 수 있어 "임팩트 프레임에 스파크가 어디까지 퍼졌나"를 볼 수 없다.
    /// </summary>
    private void SyncPreviewEffects()
    {
        // 라이브러리 탭은 고른 원소 하나만 띄운다 — 그 원소의 기본 배치(대개 Impact)에서.
        if (tab == Tab.Library)
        {
            var entry = SelectedEntry();
            if (entry != null) SyncPreviewEffect(entry.Cue);
            return;
        }

        if (target.EffectCues == null) return;

        foreach (var cue in target.EffectCues)
            SyncPreviewEffect(cue);
    }

    private void SyncPreviewEffect(PatternEffectCue cue)
    {
        {
            if (cue == null || !cue.IsUsable) return;

            float fireTime = ResolveCueTime(cue);
            float elapsed = (t - fireTime) * cue.Speed;

            if (elapsed < 0f)
            {
                if (previewEffects.TryGetValue(cue, out var hidden) && hidden != null)
                    hidden.SetActive(false);
                return;
            }

            var instance = EnsurePreviewEffect(cue);
            if (instance == null) return;

            Transform anchor = PreviewAnchor(cue.Anchor);
            if (anchor == null) { instance.SetActive(false); return; }

            instance.SetActive(true);

            Vector3 localPosition = cue.PositionOffset;
            if (cue.UsesBlade && bladePath != null && bladePath.IsValid && anchor == bladeNode)
                localPosition += bladePath.LocalPoint(cue.BladeT);

            if (cue.Follow)
            {
                instance.transform.SetParent(anchor, false);
                instance.transform.localPosition = localPosition;
                instance.transform.localRotation = Quaternion.Euler(cue.RotationOffset);
            }
            else
            {
                instance.transform.SetParent(null, false);
                instance.transform.SetPositionAndRotation(
                    anchor.TransformPoint(localPosition),
                    anchor.rotation * Quaternion.Euler(cue.RotationOffset));
            }

            instance.transform.localScale = Vector3.one * cue.Scale;

            foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Simulate(elapsed, true, true, false);
                ps.Pause();
            }
        }
    }

    private GameObject EnsurePreviewEffect(PatternEffectCue cue)
    {
        // ⚠ 소리 전용 큐는 프리뷰에 띄울 것이 없다(그리고 프리뷰는 소리를 내지 않는다 —
        // 스크럽 되감기가 오디오에는 없어 매 프레임 소리가 튀면 저작을 방해한다).
        if (cue.Prefab == null) return null;

        if (previewEffects.TryGetValue(cue, out var existing) && existing != null) return existing;

        var instance = Instantiate(cue.Prefab);
        instance.hideFlags = HideFlags.HideAndDontSave;
        previewUtil.AddSingleGO(instance);
        previewEffects[cue] = instance;
        return instance;
    }

    /// <summary>⚠ <c>ImpactAnchor</c>는 씬 값이라 프리뷰에 없다 — 두 배우 사이로 근사한다.</summary>
    private Transform PreviewAnchor(EffectAnchor anchor)
    {
        switch (anchor)
        {
            case EffectAnchor.Player: return playerInstance != null ? playerInstance.transform : null;
            case EffectAnchor.PlayerWeapon: return bladeNode;
            case EffectAnchor.Opponent: return enemyInstance != null ? enemyInstance.transform : null;
            default: return EnsureImpactProxy();
        }
    }

    private Transform impactProxy;

    /// <summary>
    /// 임팩트 앵커의 대역. <b>씬에서 이 앵커는 플레이어의 자식</b>이므로(BattleScene 기준 로컬 <c>(0,0,1)</c>,
    /// 즉 <b>발밑 높이 y=0</b>) 프리뷰에서도 <b>플레이어에 붙여</b> 같은 로컬 좌표에 둔다.
    ///
    /// <para>예전에는 두 배우 사이 허공(<c>up * 1.2</c>)에 띄웠는데, 그러면 씬에서는 발밑에 뜨는 이펙트가
    /// 프리뷰에서만 가슴 높이로 보여 <b>맞춰 놓은 오프셋이 게임에서 어긋난다</b>.</para>
    /// </summary>
    private Transform EnsureImpactProxy()
    {
        if (impactProxy == null)
        {
            var go = new GameObject("[ImpactAnchorProxy]") { hideFlags = HideFlags.HideAndDontSave };
            previewUtil.AddSingleGO(go);
            impactProxy = go.transform;
        }

        if (playerInstance != null)
        {
            impactProxy.SetParent(playerInstance.transform, false);
            impactProxy.localPosition = impactAnchorLocal;
            impactProxy.localRotation = Quaternion.identity;
        }
        else
        {
            impactProxy.SetParent(null, false);
            impactProxy.SetPositionAndRotation(impactAnchorLocal, Quaternion.identity);
        }

        return impactProxy;
    }

    /// <summary>
    /// 열려 있는 씬의 <c>SliceTargetDirector.impactAnchor</c>를 읽어 프리뷰 값을 맞춘다.
    /// 값을 손으로 옮겨 적으면 씬을 고칠 때마다 조용히 어긋나므로, <b>버튼 하나로 다시 읽는다</b>.
    /// </summary>
    private void PullImpactAnchorFromScene()
    {
        var director = Object.FindFirstObjectByType<SliceSpace.SliceTargetDirector>(FindObjectsInactive.Include);
        if (director == null)
        {
            EditorUtility.DisplayDialog("임팩트 앵커",
                "열려 있는 씬에서 SliceTargetDirector를 찾지 못했습니다. BattleScene을 열고 다시 시도하세요.", "확인");
            return;
        }

        var anchor = new SerializedObject(director).FindProperty("impactAnchor").objectReferenceValue as Transform;
        if (anchor == null)
        {
            EditorUtility.DisplayDialog("임팩트 앵커", "SliceTargetDirector에 impactAnchor가 배선되어 있지 않습니다.", "확인");
            return;
        }

        // 씬에서 앵커는 플레이어의 자식이다 — 그 로컬 좌표가 곧 프리뷰가 쓸 값이다.
        impactAnchorLocal = anchor.parent != null ? anchor.localPosition : anchor.position;
        Repaint();
    }

    /// <summary>
    /// 프리뷰 파티클만 치운다. 큐를 넣고 빼면 리스트 원소 객체가 새로 만들어질 수 있어
    /// 사전 키(큐 객체)가 낡는다 — 구조가 바뀔 때 부른다(다음 리페인트가 다시 만든다).
    /// </summary>
    private void ClearPreviewEffects()
    {
        foreach (var pair in previewEffects)
            if (pair.Value != null) DestroyImmediate(pair.Value);
        previewEffects.Clear();
    }

    private void ClearPreview()
    {
        ClearPreviewEffects();

        if (impactProxy != null) DestroyImmediate(impactProxy.gameObject);
        impactProxy = null;

        if (playerInstance != null) DestroyImmediate(playerInstance);
        if (enemyInstance != null) DestroyImmediate(enemyInstance);
        playerInstance = enemyInstance = null;
        cachedPlayerPrefab = cachedEnemyPrefab = null;

        bladeNode = null;
        bladePath = null;
        bladeWorldPath.Clear();
        bladePathTimes.Clear();
        bladeCacheKey = null;
    }
}
