using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 패턴 하나의 <b>전투 액션 짝</b>(플레이어 + 적)을 함께 저작하는 툴.
///
/// <para><b>저작 단위가 클립 하나가 아니라 패턴 하나다.</b> 적이 인터랙티브해지면서
/// 확인해야 하는 것이 "칼이 적에 닿는가 / 임팩트 순간 적 포즈가 말이 되는가"로 바뀌었고,
/// 그 판단은 <b>두 마크를 되먹임하며 조정해야 수렴한다</b>. 슬롯을 하나씩 열어 찍고 나가는 방식으로는 안 된다.</para>
///
/// <para><b>시간축은 임팩트 기준 상대시간 하나다.</b> <c>t = 0</c>이 두 클립의 임팩트 프레임이고,
/// 곧 칼이 지나가는 순간 = 적이 베어지는 순간이다. 배속이 서로 달라도
/// <c>t = 0</c>에서는 식에서 소거되므로 <b>판단이 이루어지는 지점은 언제나 정확하다</b>.</para>
///
/// <para><b>상태는 언제나 클립 시간으로 들고 있다</b>(에셋과 같은 단위). <c>t</c>는 뷰 전용 파생값이라
/// 저장 경로에 변환이 없다 — 조용히 어긋날 코드가 존재하지 않는다. 산술은 전부
/// <see cref="DuetTimeline"/>(테스트됨)에 있다.</para>
/// </summary>
public class PatternActionEditorWindow : StudioPanel
{
    private const float PreviewHeight = 340f;
    private const string WeaponBoneName = "add_weapon_r";

    /// <summary>패턴을 지정해 연다(Pattern Studio › 3 동작). 채보 단계에서 넘어올 때 쓴다.</summary>
    public static void Open(Pattern pattern) => PatternStudioWindow.Show(PatternStudioWindow.Page.Action, pattern);

    public override Pattern ContextPattern => targetPattern;

    public override float ScrubTime { get => t; set => t = value; }

    /// <summary>창이 고른 패턴으로 갈아탄다 — 이 패널의 패턴 선택기와 같은 경로(저장 안 된 변경 확인 포함).</summary>
    public override void ApplyContextPattern(Pattern pattern)
    {
        if (pattern == targetPattern || !ConfirmBeforeReload()) return;

        targetPattern = pattern;
        playerSlotKind = PlayerSlotKind.Anchor;
        playerSlotIndex = 0;
        LoadFromPattern();
    }

    /// <summary>노드 구성이 바뀌었다 — 칸 수·라벨·자리가 노드에서 나오므로 패턴을 다시 읽는다(범위 밖 칸은 LoadFromPattern이 첫 칸으로 되돌린다).</summary>
    public override void OnContextPatternEdited()
    {
        if (targetPattern != null) LoadFromPattern();
    }

    /// <summary>창 값이 에셋과 다르면 Apply 전 편집이 있다 — 노드 편집이 그것을 덮어쓰지 않게 막는다(docs/PatternNodeEdit QA BUG-1).</summary>
    public override bool HasPendingEdits => targetPattern != null && !IsSynced();

    /// <summary>배우 하나의 저작 상태. <b>전부 클립 절대시간</b>이라 저장 시 변환이 없다.</summary>
    private class Actor
    {
        public string label;
        public string slotPath;      // Pattern의 ClipAlignment 필드 이름
        public AnimationClip clip;
        public float clipStart;
        public float clipImpact;
        public float clipEnd;
        public float speed = 1f;

        /// <summary>마지막 베기 '이전'의 칼질들(클립 절대 초). 다중 히트스톱 전용이라 플레이어 슬롯에서만 의미가 있다.</summary>
        public readonly List<float> extraImpacts = new List<float>();

        public GameObject prefab;    // 프리뷰용
        public GameObject instance;
        public GameObject cachedPrefab;
        public Vector3 placement;
        public Quaternion facing;

        /// <summary>
        /// 이 배우 자리가 <b>합 원소</b>인가. 합은 정렬 대상이 아니라서 <c>ImpactTime</c>을 저장하지 않고
        /// (찍혀 있으면 <c>Pattern.OnValidate</c>가 경고한다) 트림 끝이 t 축의 <see cref="tOffset"/> 지점에 온다.
        /// </summary>
        public bool isExchange;

        /// <summary>합 원소일 때 몇 번째 노드인가. 타임라인 자리(<see cref="tOffset"/>)를 정한다.</summary>
        public int exchangeNode;

        /// <summary>
        /// 콤보 변주(<c>comboVariants[i]</c>)의 클립인가(docs/PatternStudio C-1). 자리·배속은 런타임 <c>KeySlashPlayback</c>이 정한다.
        /// Impact를 안 찍으면 트림 <b>시작</b>이 임팩트다(키 베기의 폴백 — 합·결정타의 '트림 끝'과 반대).
        /// </summary>
        public bool isCombo;

        /// <summary>콤보일 때 몇 번째 노드인가.</summary>
        public int comboNode;

        /// <summary>콤보 클립이 실제로 재생을 시작하는 t(입력 순간, 적은 그 지연만큼 뒤). 그 전에는 이 배우가 화면을 맡지 않는다.</summary>
        public float activeFrom;

        /// <summary>
        /// 이 클립의 앵커(<see cref="clipImpact"/>)가 놓이는 t. 정렬 클립은 0이고, 합 원소는
        /// <b>그 노드의 예정 시각 + 박 길이</b>다 — 노드 i 자리에서 시작해 박만큼 재생된다.
        /// </summary>
        public float tOffset;

        /// <summary>지정 박 수(슬롯 소유). 합·밀림·견제에서만 뜻이 있다.</summary>
        public float beats;

        /// <summary>박 → 배속 배율(미리보기 BPM 기준, 1 이상). 저장하지 않는다 — 런타임이 곡 BPM으로 다시 구한다.</summary>
        public float playRate = 1f;

        /// <summary>연결된 라이브러리 원소 id. 비면 손 저작 슬롯이다.</summary>
        public string libraryEntryId;

        /// <summary>이 배우 자리가 어떤 슬롯인가 — 라이브러리에서 고를 때의 속성 필터와 Impact를 가져올지를 정한다.</summary>
        public BeatSlotKind kind;

        public bool UsesImpact => BeatClipAssign.UsesImpact(kind);

        /// <summary>임팩트 정렬 슬롯(결정타 등) — 박을 쓰지 않는다.</summary>
        public bool IsAligned => BeatClipAssign.IsAligned(kind);

        public bool HasClip => clip != null;
        public float Duration => clipEnd - clipStart;
        public bool IsLinked => !string.IsNullOrEmpty(libraryEntryId);

        /// <summary>미리보기에서 실제로 흐르는 배속 = 저작 배속 × 박 배율. 저장되는 것은 <see cref="speed"/>뿐이다.</summary>
        public float EffectiveSpeed => speed * Mathf.Max(playRate, 0.01f);

        /// <summary>지금 t에서 이 배우가 서 있어야 할 클립 시각(트림으로 잘린 값).</summary>
        public float SampleTime(float t) => DuetTimeline.ClampToTrim(
            DuetTimeline.ClipTimeOf(clipImpact, EffectiveSpeed, t - tOffset), clipStart, clipEnd);
    }

    /// <summary>
    /// 처치가 확정되는 시각(임팩트 기준 상대시간, 양수 = 임팩트보다 이만큼 앞).
    /// 런타임에서는 마지막 노드 입력이 그 순간이고 임팩트는 거기서 <c>goodWindow</c>만큼 뒤다 —
    /// <b>견제가 사망으로 넘어가는 지점이 정확히 여기다.</b>
    /// </summary>
    private const float HandoffLead = 0.1f;

    /// <summary>정지 예산이 이 값(초)을 넘으면 경고한다. 실측: 엔트리 간 최소 입력 간격이 0.4초다.</summary>
    private const float ExtraFreezeBudgetWarning = 0.3f;

    /// <summary>
    /// 한 번 멈추는 시간(초). <b>런타임 값은 씬의 <c>HitStopDirector</c>가 든다</b> — 이 창은 씬 없이도 돌아야 해서
    /// 예산 <b>표시용 근사</b>만 둔다(굽기 툴의 <c>GoodWindowApprox</c>와 같은 규율). 저장값에는 관여하지 않는다.
    /// </summary>
    private float hitStopDurationHint = 0.1f;

    // 입력
    private Pattern targetPattern;
    private float duelBaseDistance = 1.5f;   // 씬에 EnemyDirector가 없을 때 — 런타임 기본 간격(defaultDuelGap)과 같은 값
    private float duelDistanceOffset;
    private bool lockRootPosition = true;

    private readonly Actor player = new Actor { label = "플레이어" };
    private readonly Actor enemy = new Actor { label = "적" };

    /// <summary>
    /// 적의 <b>앞 구간</b>(견제). <see cref="enemy"/>와 같은 프리팹 인스턴스를 시간으로 나눠 쓴다 —
    /// 런타임이 한 배우의 한 줄 진행이기 때문이다. 배우를 둘로 그리면 화면에 적이 둘 서 있게 된다.
    /// </summary>
    private readonly Actor feint = new Actor { label = "적 — enemyFeint (견제)" };

    /// <summary>
    /// <see cref="feint"/> 자리에 어느 적 보조 슬롯을 열지. 셋 다 <b>적 한 명의 다른 시각 구간</b>이라
    /// 배우를 늘리지 않고 슬롯만 갈아 끼운다(배우를 더 그리면 화면에 적이 여럿 서 있게 된다).
    /// </summary>
    private enum EnemyAuxSlot
    {
        Feint,   // 표적이 된 순간 ~ 임팩트 (Attacker.Player 전용)
        Attack,  // 표적이 된 순간 ~ 임팩트 — 상호 공격(Attacker.Player에서 견제를 대체한다)
        Hit,     // 임팩트 — 맞았는데 안 죽었다(사슬 중간 타격)
        Parry,   // 임팩트 — 막아냈다
        Exchange // 노드 i — 적 합(공격 패턴에서는 막기, 방어 패턴에서는 치기)
    }

    /// <summary>적 보조 슬롯이 <see cref="EnemyAuxSlot.Exchange"/>일 때 몇 번째 노드인가.</summary>
    private int enemyExchangeIndex;

    private EnemyAuxSlot enemyAuxSlot = EnemyAuxSlot.Feint;

    /// <summary>
    /// 플레이어 자리에 열려 있는 클립의 <b>종류</b>. 셋 다 한 배우의 다른 구간이라 배우를 늘리지 않고
    /// 슬롯만 갈아 끼운다(<see cref="EnemyAuxSlot"/>과 같은 관용구).
    ///
    /// <para>종류와 인덱스를 <b>한 정수에 인코딩하지 않는다</b> — 합과 연타 타격이 둘 다 리스트라
    /// 음수/양수로 가르면 세 번째가 생기는 순간 무너진다.</para>
    /// </summary>
    private enum PlayerSlotKind
    {
        /// <summary>정렬 앵커(<c>playerAttack</c>/<c>playerParry</c>). 연타에서는 '마무리 일격'이다.</summary>
        Anchor,

        /// <summary>노드 i의 합 원소(정렬 대상이 아니다 — 시작 = 노드, 길이 = 박).</summary>
        Exchange,

        /// <summary>연타 타격 클립. <b>정렬 대상이 아니지만 ImpactTime은 의미가 있다</b> — 재생 시작점이다.</summary>
        MashHit,

        /// <summary>콤보 노드 i의 변주(플레이어 클립 + 적 맞는 동작). 정타일 때 키 베기 대신 나간다(docs/ComboPattern).</summary>
        Combo
    }

    private PlayerSlotKind playerSlotKind = PlayerSlotKind.Anchor;

    /// <summary>리스트형 슬롯에서 몇 번째인지. <see cref="PlayerSlotKind.Anchor"/>면 쓰이지 않는다.</summary>
    private int playerSlotIndex;

    /// <summary>합 칸 수 = 노드 수 − 1(마지막 노드는 결정타). 연타는 0.</summary>
    private int ExchangeCount => targetPattern != null && !targetPattern.IsMash && !targetPattern.HasCombo
        ? Mathf.Max(targetPattern.AllData.Count - 1, 0)
        : 0;

    /// <summary>
    /// 콤보 노드 칸 수 = 노드 수. 콤보 패턴은 합을 쓰지 않는다 — 플레이어 쪽 합은 키 베기가 대신하고(§6-1),
    /// 적 쪽은 노드마다 맞는 동작이 이긴다. 그래서 콤보면 <see cref="ExchangeCount"/>가 0이다.
    /// </summary>
    private int ComboCount => IsComboTarget ? targetPattern.AllData.Count : 0;

    private bool IsComboTarget => targetPattern != null && targetPattern.HasCombo && !targetPattern.IsMash;

    // 합 미리보기 — 곡을 모르는 창이라 BPM과 노드 간격을 손으로 넣는다(저장하지 않는다).
    private float previewBpm = 120f;
    private float nodeGapBeats = 1f;
    private const float GoodWindowApprox = 0.1f;
    private BeatClipLibrary beatLibrary;

    private int MashClipCount => targetPattern != null && targetPattern.MashStrikes != null
        ? targetPattern.MashStrikes.Count
        : 0;

    private bool IsMashTarget => targetPattern != null && targetPattern.IsMash;

    /// <summary>지금 패턴의 정렬 앵커 슬롯(역할이 정한다).</summary>
    private ClipAlignment AnchorAlignment => targetPattern == null
        ? null
        : (targetPattern.Attacker == EnemySpace.Attacker.Enemy ? targetPattern.PlayerParry : targetPattern.PlayerAttack);

    private static string AuxSlotPath(EnemyAuxSlot slot) => slot switch
    {
        EnemyAuxSlot.Attack => "enemyAttack",
        EnemyAuxSlot.Hit => "enemyHit",
        EnemyAuxSlot.Parry => "enemyParry",
        _ => "enemyFeint"
    };

    /// <summary>
    /// 노드 i의 예정 시각(임팩트 기준 상대초). 임팩트 = 마지막 노드 + goodWindow + ImpactOffset이고
    /// 노드 간격이 <see cref="nodeGapBeats"/>박이라고 본다 — 미리보기 근사다(채보마다 실제 간격은 다르다).
    /// </summary>
    private float NodeRelTime(int node)
    {
        if (targetPattern == null) return 0f;

        int last = Mathf.Max(targetPattern.AllData.Count - 1, 0);
        float gap = Mathf.Max(nodeGapBeats, 0f) * BeatClip.BeatSeconds(previewBpm);
        return -((last - node) * gap + GoodWindowApprox + targetPattern.ImpactOffset);
    }

    /// <summary>합 원소 배우의 타임라인 자리(트림 끝) — 노드 시각 + 박 배속으로 흐른 재생 길이.</summary>
    private void PlaceExchangeActor(Actor actor)
    {
        float seconds = actor.speed > 0f ? actor.Duration / actor.speed : 0f;
        actor.playRate = BeatClip.PlaySpeed(seconds, actor.beats, previewBpm);

        // Impact가 없거나 트림 밖이면 트림 끝(런타임 폴백과 같다). 앵커(Impact)가 놓이는 t = 노드 시각 + Impact까지의 재생 시간.
        if (actor.clipImpact <= actor.clipStart || actor.clipImpact > actor.clipEnd) actor.clipImpact = actor.clipEnd;
        actor.tOffset = NodeRelTime(actor.exchangeNode) + (actor.clipImpact - actor.clipStart) / Mathf.Max(actor.EffectiveSpeed, 0.01f);
    }

    private static string AuxSlotLabel(EnemyAuxSlot slot) => slot switch
    {
        EnemyAuxSlot.Attack => "적 — enemyAttack (상호 공격)",
        EnemyAuxSlot.Hit => "적 — enemyHit (피격)",
        EnemyAuxSlot.Parry => "적 — enemyParry (패링)",
        _ => "적 — enemyFeint (견제)"
    };

    // 시간축 (임팩트 기준 상대시간)
    private float t;
    private bool isPlaying;
    private double lastUpdateTime;

    // 프리뷰
    private PreviewRenderUtility previewUtil;
    private float yaw = 120f;
    private float pitch = 10f;
    private float zoom = 1f;
    private Vector2 scroll;

    private float bladeGap = float.NaN;

    /// <summary>
    /// 노드별 거리·높이 커브(원소 i = 노드 i, 키 시간 = 그 노드가 끝나는 시각 기준).
    /// 창의 것이 진실의 원천이다(에셋 저장 전 상태를 프리뷰에 반영).
    /// </summary>
    private readonly List<NodeDuelCurve> nodeCurves = new List<NodeDuelCurve>();

    /// <summary>기준 거리를 씬 앵커에서 읽었는가. 못 읽으면 수동 입력이 그대로 산다.</summary>
    private bool duelBaseFromScene;

    /// <summary>노드별 거리 목록을 펼쳤는가.</summary>
    private bool nodeCurvesFoldout = true;

    /// <summary>
    /// 이 패턴이 상대하는 적들의 자리(임팩트 시점 플레이어 기준 결투 축 로컬 평면, m).
    /// <b>길이가 곧 교전 인원이다</b> — 비어 있으면 마주보고 한 명(예전 동작).
    /// </summary>
    private readonly List<Vector2> engageOffsets = new List<Vector2>();

    /// <summary>
    /// 적 2..N의 <b>프리뷰 전용</b> 몸. 클립은 전원이 공유하므로(A안, docs/PatternMultiTarget)
    /// 저작 상태(<see cref="Actor"/>)를 늘리지 않고 <b>몸만</b> 늘린다.
    /// </summary>
    private readonly List<GameObject> enemyMirrors = new List<GameObject>();

    /// <summary>적마다의 칼–몸 간격(m). 음수 = 관통(닿았다). 인덱스가 <see cref="engageOffsets"/>와 짝이다.</summary>
    private readonly List<float> mirrorGaps = new List<float>();

    /// <summary>배치 패드에서 지금 끌고 있는 점. -1이면 없음.</summary>
    private int padDragIndex = -1;

    private bool HasCurve => DuelGap.HasDistance(nodeCurves);

    private bool HasHeightCurve => DuelGap.HasHeight(nodeCurves);

    /// <summary>노드 끝 시각들(임팩트 기준) — 미리보기 BPM × 노드 간격 근사. 런타임은 채보의 실제 입력 시각으로 같은 값을 만든다.</summary>
    private float[] NodeEndRel()
    {
        int count = targetPattern != null ? Mathf.Max(targetPattern.AllData.Count, 1) : 1;
        return DuelGap.EvenNodeEndRel(count, Mathf.Max(nodeGapBeats, 0f) * BeatClip.BeatSeconds(previewBpm));
    }

    /// <summary>노드 i의 커브 칸(없으면 만든다 — 노드 수만큼 맞춘다).</summary>
    private NodeDuelCurve NodeCurve(int node)
    {
        while (nodeCurves.Count <= node) nodeCurves.Add(new NodeDuelCurve());
        var c = nodeCurves[node] ??= new NodeDuelCurve();
        c.distance ??= new AnimationCurve();
        c.height ??= new AnimationCurve();
        return c;
    }

    /// <summary>이 패턴이 동시에 상대하는 적 수. <b>배치 리스트의 길이가 곧 인원이다.</b></summary>
    private int EngagedCount => EngageSlots.CountOf(engageOffsets);

    /// <summary>
    /// <paramref name="time"/>에서의 플레이어 높이(m, 지면 기준). <b>런타임 <see cref="DuelGap.HeightAt"/>과 같은 식</b>이며
    /// 커브만 창의 것을 쓴다 — 저장 전에도 프리뷰가 편집 중인 값을 보여 줘야 한다.
    /// </summary>
    private float HeightAt(float time) => DuelGap.HeightAt(nodeCurves, NodeEndRel(), time);

    /// <summary>임팩트 시점(t = 0)의 간격. 적 배치와 카메라 폴백이 이 값을 쓴다.</summary>
    private float DuelDistance => GapAt(0f);

    /// <summary>
    /// <paramref name="time"/>(임팩트 기준 상대초)에서의 간격(m).
    /// <b>런타임 <see cref="Pattern.DuelGapAt"/>과 같은 식</b>이며, 커브만 창의 것을 쓴다 —
    /// 저장 전에도 프리뷰가 지금 편집 중인 값을 보여 줘야 하기 때문이다.
    /// </summary>
    private float GapAt(float time) => DuelGap.At(nodeCurves, NodeEndRel(), time, duelBaseDistance, duelDistanceOffset);

    private void OnEnable()
    {
        EditorApplication.update += OnEditorUpdate;
        Undo.undoRedoPerformed += OnUndoRedo;
        lastUpdateTime = EditorApplication.timeSinceStartup;

        // 기본 프리뷰 배우 — 비어 있을 때만 채운다(인스펙터에서 바꾼 값은 그대로 둔다).
        if (player.prefab == null) player.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultPlayerPrefabPath);
        if (enemy.prefab == null) enemy.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultEnemyPrefabPath);

        // 패널은 리컴파일을 넘어 살아남는다(Pattern Studio) — 직렬화 안 되는 편집 상태(배우·타임라인 뷰)를 패턴에서 다시 읽는다.
        if (targetPattern != null) EditorApplication.delayCall += () => { if (this != null && targetPattern != null) LoadFromPattern(); };
    }

    // 패턴 필드(Impact Offset)는 즉시 기록이라 Undo가 타임라인 뷰 자리를 옛 값에 남긴다 — 다시 놓는다(QA_ComboNodeTiming BUG-1).
    private void OnUndoRedo()
    {
        if (targetPattern == null) return;

        // 콤보 변환(docs/PatternToCombo)을 되돌리면 편집 중인 칸(comboVariants[i])이 사라진다 — 슬롯 종류부터 다시 연다(QA_PatternToCombo BUG-1).
        if ((playerSlotKind == PlayerSlotKind.Combo) != IsComboTarget)
        {
            LoadFromPattern();
            return;
        }
        RefreshExchangePlacement();
    }

    private const string DefaultPlayerPrefabPath = "Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab";
    private const string DefaultEnemyPrefabPath = "Assets/03. Prefabs/Android_SkeletalMesh.fbx";

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
        Undo.undoRedoPerformed -= OnUndoRedo;
        DestroyInstance(player);
        DestroyInstance(enemy);
        DestroyMirrors();
        previewUtil?.Cleanup();
        previewUtil = null;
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

    // ─────────────────────────── 창 ───────────────────────────

    private void OnGUI()
    {
        lastUpdateTime = EditorApplication.timeSinceStartup; // 창 비활성 후 점프 방지

        // 창 전체가 스크롤된다 — 프리뷰(340px)·타임라인을 고정해 두면 창이 낮을 때 아래 옵션 영역이 0으로 짜부라진다.
        // 프리뷰 위의 휠은 줌이 먹는다(HandlePreviewInput이 Use한다) — 스크롤은 프리뷰 밖에서 한다.
        scroll = EditorGUILayout.BeginScrollView(scroll);

        DrawInputs();

        if (targetPattern == null)
        {
            EditorGUILayout.HelpBox("Pattern을 지정하면 그 패턴의 역할에 맞는 두 배우가 열립니다.", MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        DrawPreview();
        DrawReadouts();
        DrawTimeline();

        DrawActorBlock(player);
        if (feint.slotPath != null) DrawActorBlock(feint); // 시간순: 견제가 사망보다 앞이다
        DrawActorBlock(enemy);
        DrawNotes();
        DrawSwordTrailEvents();
        DrawApply();
        EditorGUILayout.EndScrollView();
    }

    /// <summary>
    /// 플레이어 자리에 어느 클립을 열지 고르고, 리드인 리스트를 편집한다.
    ///
    /// <para><b>총 저작 시간을 같이 찍는다</b> — 그 값이 채보의 창을 넘으면 런타임이 시퀀스 전체를 압축한다.
    /// 다만 경고하지 않는다: 창은 채보 길이로 해결하는 것이 이 기능의 전제라, 여기서 필요한 것은
    /// <b>판단할 숫자</b>이지 금지가 아니다(<c>추가 칼질</c>의 정지 예산 표시와 같은 결).</para>
    /// </summary>
    private void DrawPlayerSlotSelector()
    {
        if (IsComboTarget)
        {
            DrawComboSlotSelector();
            return;
        }

        int leadIn = ExchangeCount;
        int mash = IsMashTarget ? MashClipCount : 0;

        // 목록: [결정타] [합 노드 0..N-2] [연타 타격 0..M]
        var names = new string[1 + leadIn + mash];
        names[0] = IsMashTarget ? "마지막 (마무리 일격)" : "결정타 (정렬 앵커)";
        for (int i = 0; i < leadIn; i++) names[1 + i] = $"합 [노드 {i}]";
        for (int i = 0; i < mash; i++) names[1 + leadIn + i] = $"연타 타격 [{i}]";

        int current = playerSlotKind switch
        {
            PlayerSlotKind.Exchange => 1 + Mathf.Clamp(playerSlotIndex, 0, Mathf.Max(leadIn - 1, 0)),
            PlayerSlotKind.MashHit => 1 + leadIn + Mathf.Clamp(playerSlotIndex, 0, Mathf.Max(mash - 1, 0)),
            _ => 0
        };

        EditorGUI.BeginChangeCheck();
        int picked = EditorGUILayout.Popup(
            new GUIContent("플레이어 슬롯", "한 배우의 다른 구간이라 배우를 늘리지 않고 슬롯만 바꾼다.\n" +
                                       "합 = 노드 i의 입력(또는 대체 재생)에 재생, 길이는 박(ImpactTime 없음).\n" +
                                       "연타 타격 = 입력마다 번갈아 재생(ImpactTime이 '재생 시작점'이다)."),
            Mathf.Clamp(current, 0, names.Length - 1), names);
        if (EditorGUI.EndChangeCheck() && picked != current && ConfirmBeforeReload())
        {
            if (picked == 0) { playerSlotKind = PlayerSlotKind.Anchor; playerSlotIndex = 0; }
            else if (picked <= leadIn) { playerSlotKind = PlayerSlotKind.Exchange; playerSlotIndex = enemyExchangeIndex = picked - 1; }
            else { playerSlotKind = PlayerSlotKind.MashHit; playerSlotIndex = picked - 1 - leadIn; }

            LoadFromPattern();
        }

        if (IsMashTarget) DrawMashClipTools(mash);
        else DrawExchangeTools();

        if (!IsMashTarget && targetPattern.Attacker == EnemySpace.Attacker.Player) DrawConvertToCombo();
    }

    /// <summary>
    /// 일반 공격 패턴 → 콤보(docs/PatternToCombo). 노드 0…n−2 ← 합 슬롯, 마지막 노드 ← 결정타. 옛 슬롯은 남는다.
    /// </summary>
    private void DrawConvertToCombo()
    {
        if (!GUILayout.Button(new GUIContent("콤보로 바꾸기",
                "합 슬롯(노드 0…n−2)과 결정타(마지막 노드)를 노드별 콤보 변주로 옮긴다.\n" +
                "옛 슬롯은 지우지 않는다 — 콤보 변주를 비우면 원래 패턴으로 돌아간다. 절단면은 4 절단에서 굽는다."),
                GUILayout.Width(120f)))
            return;
        if (!ConfirmBeforeReload()) return;

        Undo.RecordObject(targetPattern, "Convert To Combo");
        var missingImpact = new List<int>();
        int filled = targetPattern.EditorConvertToCombo(missingImpact);
        EditorUtility.SetDirty(targetPattern);

        if (filled == 0)
        {
            ShowNotification(new GUIContent("옮길 클립이 없습니다 — 인스펙터 Combo에 클립을 직접 넣으세요."));
            return;
        }

        playerSlotKind = PlayerSlotKind.Combo;
        playerSlotIndex = 0;
        LoadFromPattern();

        string msg = $"콤보로 바꿨습니다 — 노드 {filled}/{targetPattern.AllData.Count}개 채움.";
        if (missingImpact.Count > 0) msg += $"\nImpact가 빈 노드: {string.Join(", ", missingImpact)} — 찍어야 준비 동작이 보입니다.";
        ShowNotification(new GUIContent(msg));
    }

    /// <summary>적 보조 슬롯(견제·상호 공격·피격·패링·합) 선택과 설명.</summary>
    private void DrawEnemyAuxSlot()
    {
        bool enemyIsAttacker = targetPattern.Attacker == EnemySpace.Attacker.Enemy;

        EditorGUI.BeginChangeCheck();
        enemyAuxSlot = (EnemyAuxSlot)EditorGUILayout.EnumPopup(
            new GUIContent("적 보조 슬롯", "적 한 명의 다른 시각 구간이라 배우를 늘리지 않고 슬롯만 바꾼다.\n" +
                                      "Feint = 표적이 된 순간~임팩트 / Attack = 상호 공격(같은 구간, 닿는다) / " +
                                      "Hit = 맞았는데 안 죽음(사슬 중간) / Parry = 막아냄 / Exchange = 노드 i의 적 합."),
            enemyAuxSlot);
        if (EditorGUI.EndChangeCheck()) LoadFromPattern();

        if (enemyAuxSlot == EnemyAuxSlot.Exchange)
        {
            int count = ExchangeCount;
            var names = Enumerable.Range(0, count).Select(i => $"적 합 [노드 {i}]").ToArray();

            if (count == 0)
            {
                EditorGUILayout.HelpBox("이 패턴은 합을 쓸 수 없습니다(연타이거나 노드가 하나뿐).", MessageType.Info);
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                int picked = EditorGUILayout.Popup("적 합 노드", Mathf.Clamp(enemyExchangeIndex, 0, count - 1), names);
                if (EditorGUI.EndChangeCheck() && picked != enemyExchangeIndex && ConfirmBeforeReload())
                {
                    enemyExchangeIndex = picked;
                    if (playerSlotKind == PlayerSlotKind.Exchange) playerSlotIndex = picked; // 짝은 같은 노드끼리 편집한다
                    LoadFromPattern();
                }

                EditorGUILayout.HelpBox(
                    targetPattern.Attacker == EnemySpace.Attacker.Enemy
                        ? "방어 패턴 — 적이 노드마다 칩니다(속성: 공격). 적의 결정타(enemyAttack)가 시작하면 그 뒤 합은 버려집니다."
                        : "공격 패턴 — 적이 노드마다 플레이어의 칼을 받습니다(속성: 수비). 플레이어 합과 같은 노드 자리에 그려집니다.",
                    MessageType.Info);
            }
        }

        if (enemyAuxSlot == EnemyAuxSlot.Hit || enemyAuxSlot == EnemyAuxSlot.Parry)
        {
            EditorGUILayout.HelpBox(
                "피격·패링은 임팩트에 시작합니다 — ImpactTime을 찍지 않으면 t = 0이 클립 시작입니다.\n" +
                "⚠ 트림 0.5초 이하 권장: 길면 다음 패턴의 견제 클립이 끊습니다.",
                MessageType.Info);
        }

        if (!enemyIsAttacker && enemyAuxSlot == EnemyAuxSlot.Attack)
        {
            EditorGUILayout.HelpBox(
                "상호 공격 — 적이 견제 대신 진짜 공격을 같이 휘두릅니다. 클립을 배선하면 이 패턴은 " +
                "실패 시 플레이어가 대미지를 입습니다(비우면 견제 경로로 돌아갑니다).\n" +
                "ImpactTime은 플레이어 공격과 같은 t = 0에 찍습니다 — 두 칼이 같은 시각을 겨눕니다.\n" +
                "성공하면 enemyHit(또는 enemyDeath)이 이 클립을 임팩트 직전에 끊습니다.",
                MessageType.Info);
        }

        if (!enemyIsAttacker && enemyAuxSlot == EnemyAuxSlot.Feint && feint.HasClip)
        {
            EditorGUILayout.HelpBox(
                $"적은 한 줄로 진행합니다 — 견제 → (t = {-HandoffLead:0.00}s에서 처치 확정) → 사망.\n" +
                "그 시각을 기준으로 프리뷰의 적이 두 클립을 이어서 재생하므로, 견제 끝 포즈와 사망 시작 포즈가 이어지는지 볼 수 있습니다.\n" +
                "견제는 닿지 않는 동작이라 ImpactTime을 찍지 않는 것이 기본입니다(트림 끝이 t = 0에 옵니다).",
                MessageType.Info);
        }
    }

    /// <summary>
    /// 콤보 패턴의 슬롯 선택기 — 노드마다 한 칸(플레이어 클립 + 그 노드의 적 맞는 동작이 짝으로 열린다).
    /// 결정타 칸은 없다 — 콤보는 마지막 노드의 키 베기가 곧 결정타다(docs/PatternStudio D2).
    /// </summary>
    private void DrawComboSlotSelector()
    {
        int count = ComboCount;
        var names = new string[count];
        for (int i = 0; i < count; i++)
            names[i] = $"콤보 [노드 {i}] — 키 {targetPattern.AllData[i].index + 1}{(i == count - 1 ? " (마지막 · 결정타)" : "")}";

        int current = Mathf.Clamp(playerSlotIndex, 0, Mathf.Max(count - 1, 0));
        EditorGUI.BeginChangeCheck();
        int picked = EditorGUILayout.Popup(
            new GUIContent("콤보 노드", "정타로 그 노드를 치면 키 베기 대신 이 클립이 나간다.\n" +
                                     "적 칸은 그 노드에서 적이 맞는 동작이다 — 비면 키 세트의 기본 반응(미리보기에도 그것이 보인다).\n" +
                                     "마지막 노드의 적 클립은 처치될 때 사망 클립이 된다."),
            current, names);
        if (EditorGUI.EndChangeCheck()) SelectComboNode(picked);

        // 판정과 무관하게 재생(docs/ComboAlwaysPlay) — 이동이 곧 안무인 콤보는 변칙타·무입력에서도 콤보 클립이 나가야 한다.
        EditorGUI.BeginChangeCheck();
        bool always = EditorGUILayout.Toggle(
            new GUIContent("판정과 무관하게 재생", "켜면 변칙타·무입력이어도 노드마다 이 콤보 클립이 나간다.\n" +
                                            "입력이 없으면 그 노드의 예정 시각에 시작하고, 헛손질은 콤보를 끊지 않는다.\n" +
                                            "끄면 변칙타는 키의 일반 베기(막히는 그림)다."),
            targetPattern.EditorComboPlaysAlways);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(targetPattern, "Combo Plays Always");
            targetPattern.EditorComboPlaysAlways = always;
            EditorUtility.SetDirty(targetPattern);
        }

        DrawComboImpactOffset(count);

        // 이 노드의 거리·높이 커브 — 아래 '노드별 거리 · 높이 커브' 목록의 같은 칸이다(Plan_NodeDuelCurve C-1).
        if (count > 0)
        {
            int node = Mathf.Clamp(playerSlotIndex, 0, count - 1);
            DrawNodeCurve(node, count, NodeEndRel());
            if (node < count - 1) WarnBoundaryStep(node, NodeEndRel());
        }

        EditorGUILayout.HelpBox(
            "노드 시각은 미리보기 BPM × 노드 간격(박)입니다. 각 노드는 그 시각(입력 순간)에 Start부터 재생되고, " +
            "배속은 런타임과 같은 함수(KeySlashPlayback)가 정합니다. 마지막 노드는 칼이 t = 0(절단 순간)에 닿도록 시작점을 역산합니다.",
            MessageType.None);
    }

    /// <summary>
    /// 패턴 <c>impactOffset</c> — 마지막 노드가 임팩트 앞으로 보이는 길이가 <c>goodWindow + ImpactOffset</c>다(docs/ComboNodeTiming D3).
    /// 패턴 필드라 Apply를 기다리지 않고 즉시 기록한다(위 토글과 같은 방식).
    /// </summary>
    private void DrawComboImpactOffset(int count)
    {
        if (count <= 0) return;

        // 마지막 노드 변주 — 편집 중이면 Apply 전 값, 아니면 저장된 값.
        int last = count - 1;
        float start, impact, speed;
        bool has;
        if (player.isCombo && player.comboNode == last && player.HasClip)
        {
            has = true;
            start = player.clipStart;
            impact = player.clipImpact > 0f ? player.clipImpact : player.clipStart;
            speed = Mathf.Max(player.speed, 0.01f);
        }
        else
        {
            var a = targetPattern.ComboVariantAt(last)?.clip;
            has = a != null;
            start = has ? a.StartOffset : 0f;
            impact = has && a.ImpactTime > 0f ? a.ImpactTime : start;
            speed = has ? Mathf.Max(a.Speed, 0.01f) : 1f;
        }
        float needed = Mathf.Max((impact - start) / speed - GoodWindowApprox, 0f);

        float offset = targetPattern.ImpactOffset;
        using (new EditorGUILayout.HorizontalScope())
        {
            float picked = EditorGUILayout.FloatField(
                new GUIContent("Impact Offset (초)", "임팩트 = 마지막 노드 + 판정 창 + 이 값. 마지막 노드는 그만큼 앞에서 시작한다.\n" +
                                                   "절단·카메라·히트스톱·이펙트 Impact·거리 커브가 같이 밀린다."),
                offset);
            using (new EditorGUI.DisabledScope(!has))
            {
                if (GUILayout.Button(new GUIContent("앞이 안 잘리게", $"(Impact − Start) ÷ Speed − 판정 창 = {needed:0.###}"), GUILayout.Width(100f)))
                    picked = needed;
            }
            if (picked != offset)
            {
                Undo.RecordObject(targetPattern, "Impact Offset");
                targetPattern.EditorImpactOffset = picked;
                EditorUtility.SetDirty(targetPattern);
                offset = picked;
                RefreshExchangePlacement();
            }
        }

        if (has)
        {
            float lead = GoodWindowApprox + offset;
            // 잘리는 길이는 런타임 함수로 잰다 — 마지막 노드는 배속을 올리기도 해서 저작 배속으로 셈하면 다르다(QA BUG-3).
            var lastAlignment = player.isCombo && player.comboNode == last && player.HasClip
                ? ToAlignment(player) : targetPattern.ComboVariantAt(last)?.clip;
            var lastPlay = lastAlignment != null ? KeySlashPlayback.Resolve(lastAlignment, ComboInfo(last), NodeRelTime(last), 1f / 60f) : default;
            float cut = lastAlignment != null ? Mathf.Max(lastPlay.From - start, 0f) : 0f;
            EditorGUILayout.LabelField(" ", cut > 0.0005f
                ? $"마지막 노드: 임팩트 앞 {Mathf.Max(lead, 0f):0.###}초만 보임 — 클립 앞 {cut:0.###}초가 잘린다 (판정 창 {GoodWindowApprox}초 가정)"
                : $"마지막 노드: 임팩트 앞 {lead:0.###}초 — 잘리는 구간 없음 (판정 창 {GoodWindowApprox}초 가정)", EditorStyles.miniLabel);
        }
        if (offset < -GoodWindowApprox)
            EditorGUILayout.HelpBox("판정 창보다 작은 음수 — 정시 입력이면 마지막 노드가 임팩트 프레임에서 바로 시작하고(앞 동작 0), " +
                                    "늦은 입력은 임팩트가 이미 지나 입력 순간에 처치된다.", MessageType.Warning);
        else if (offset > 0f)
            EditorGUILayout.LabelField(" ", "임팩트 앵커를 쓰는 전부가 같이 밀린다 — 채보에서 다음 패턴까지 그만큼 간격이 필요하다.", EditorStyles.miniLabel);
    }

    private void SelectComboNode(int picked)
    {
        int current = Mathf.Clamp(playerSlotIndex, 0, Mathf.Max(ComboCount - 1, 0));
        if (picked == current || !ConfirmBeforeReload()) return;

        playerSlotKind = PlayerSlotKind.Combo;
        playerSlotIndex = picked;
        LoadFromPattern();
    }

    /// <summary>
    /// 마크 버튼 바로 위의 노드 툴바 — 위쪽 '콤보 노드' 팝업과 같은 선택이다. 노드를 바꾸고 Impact를 찍는 왕복을
    /// 프리뷰·타임라인을 건너 스크롤하지 않고 한 자리에서 한다.
    /// </summary>
    private void DrawComboNodeBar()
    {
        int count = ComboCount;
        if (count <= 1) return;

        var names = new string[count];
        for (int i = 0; i < count; i++)
            names[i] = $"노드 {i} · 키 {targetPattern.AllData[i].index + 1}{(i == count - 1 ? " (마지막)" : "")}";

        int current = Mathf.Clamp(playerSlotIndex, 0, count - 1);
        int picked = GUILayout.Toolbar(current, names);
        if (picked == current) return;

        SelectComboNode(picked);
        // 배우 블록 한가운데서 배우가 다시 로드됐다 — 이번 이벤트의 남은 컨트롤 수가 Layout과 달라지므로 끊는다.
        GUIUtility.ExitGUI();
    }

    // ── 콤보 미리보기(docs/PatternStudio C-2·C-3) ──
    private readonly List<Actor> comboPlayerViews = new List<Actor>();
    private readonly List<Actor> comboEnemyViews = new List<Actor>();
    private KeySlashSet comboKeySet;

    private KeySlashSet ComboKeySet
    {
        get
        {
            if (comboKeySet == null)
            {
                string guid = AssetDatabase.FindAssets("t:KeySlashSet").FirstOrDefault();
                if (guid != null) comboKeySet = AssetDatabase.LoadAssetAtPath<KeySlashSet>(AssetDatabase.GUIDToAssetPath(guid));
            }
            return comboKeySet;
        }
    }

    private void LoadComboViews(SerializedObject so)
    {
        comboPlayerViews.Clear();
        comboEnemyViews.Clear();

        for (int i = 0; i < ComboCount; i++)
        {
            var pv = new Actor { isCombo = true, comboNode = i, slotPath = $"comboVariants.Array.data[{i}].clip" };
            var ev = new Actor { isCombo = true, comboNode = i, slotPath = $"comboVariants.Array.data[{i}].enemyClip" };
            LoadActor(so, pv);
            LoadActor(so, ev);

            // 적 클립이 비면 런타임처럼 키 세트의 기본 반응을 보인다(보기 전용 — 뷰는 저장하지 않는다).
            if (!ev.HasClip) LoadDefaultReaction(ev);

            PlaceComboPair(pv, ev, i);
            comboPlayerViews.Add(pv);
            comboEnemyViews.Add(ev);
        }
    }

    private void LoadDefaultReaction(Actor view)
    {
        var fallback = ComboKeySet != null ? ComboKeySet.HitClipOf(new KeySlashSet.Variant()) : null;   // 빈 변주 = 세트의 기본 반응
        if (fallback == null || fallback.Clip == null) return;

        view.clip = fallback.Clip;
        view.clipStart = fallback.StartOffset;
        view.clipEnd = fallback.StartOffset + fallback.ResolvedDuration;
        view.clipImpact = fallback.ImpactTime > 0f ? fallback.ImpactTime : fallback.StartOffset;
        view.speed = fallback.Speed;
    }

    /// <summary>편집 중인 값으로 만든 임시 정렬 값 — 런타임 함수(<c>KeySlashPlayback</c>)에 넘긴다.</summary>
    private static ClipAlignment ToAlignment(Actor a)
    {
        if (!a.HasClip) return null;
        var alignment = new ClipAlignment();
        alignment.EditorAssign(a.clip, a.clipStart, a.Duration, a.clipImpact, a.speed, a.beats);
        return alignment;
    }

    /// <summary>노드 i의 입력을 런타임 페이로드로 — 정타, 마지막 노드면 임팩트가 t = 0에 오도록 Deadline을 준다.</summary>
    private KeySlashInfo ComboInfo(int node)
    {
        int last = targetPattern.AllData.Count - 1;
        bool isLast = node == last;
        return new KeySlashInfo(targetPattern.AllData[node].index, 0, KeySlashKind.Matched, targetPattern, node, isLast,
                                isLast ? -targetPattern.ImpactOffset : float.NaN,
                                previewBpm, isLast ? float.NaN : NodeRelTime(node + 1));
    }

    /// <summary>
    /// 노드 i의 짝(플레이어 클립 · 적 맞는 동작)을 타임라인에 놓는다. 자리·배속은 <b>런타임과 같은 함수</b>가 정한다 —
    /// <c>KeySlashPlayback.Resolve</c>(플레이어) · <c>ResolveEnemy</c>(적 — 두 임팩트가 같은 순간).
    /// </summary>
    private void PlaceComboPair(Actor playerActor, Actor enemyActor, int node)
    {
        var p = ToAlignment(playerActor);
        if (p == null || !p.IsUsable) return;

        float now = NodeRelTime(node);
        var play = KeySlashPlayback.Resolve(p, ComboInfo(node), now, 1f / 60f);
        if (play.IsEmpty) return;

        playerActor.tOffset = play.ImpactAt;
        playerActor.playRate = play.Speed / Mathf.Max(playerActor.speed, 0.01f);
        playerActor.activeFrom = now;

        var e = enemyActor != null ? ToAlignment(enemyActor) : null;
        if (e == null || !e.IsUsable) return;

        KeySlashPlayback.ResolveEnemy(e, play, now, out float speed, out _, out float delay);
        enemyActor.tOffset = play.ImpactAt;
        enemyActor.playRate = speed / Mathf.Max(enemyActor.speed, 0.01f);
        enemyActor.activeFrom = now + delay;
    }

    /// <summary>편집 중인 짝을 다시 놓는다(마크·BPM·노드 간격이 바뀌면).</summary>
    private void PlaceEditedCombo()
    {
        if (!player.isCombo) return;
        PlaceComboPair(player, feint.HasClip ? feint : null, player.comboNode);

        // 편집 중인 적 칸이 비었으면 그 노드의 기본 반응 뷰를 지금 플레이어 값에 다시 맞춘다.
        int node = player.comboNode;
        if (!feint.HasClip && node < comboEnemyViews.Count) PlaceComboPair(player, comboEnemyViews[node], node);
    }

    /// <summary>지금 t에 이미 시작한 마지막 콤보 노드의 배우(편집 중인 칸은 편집 배우가 이긴다).</summary>
    private Actor ComboAt(List<Actor> views, Actor edited)
    {
        for (int i = views.Count - 1; i >= 0; i--)
        {
            var a = edited.isCombo && edited.comboNode == i && edited.HasClip ? edited : views[i];
            if (a != null && a.HasClip && t >= a.activeFrom) return a;
        }
        return null;
    }

    /// <summary>연타 타격 리스트 편집 + 이 슬롯의 뜻을 한 줄로 설명한다.</summary>
    private void DrawMashClipTools(int count)
    {
        bool onMash = playerSlotKind == PlayerSlotKind.MashHit;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+ 타격 클립 추가", GUILayout.Width(130f)))
                InsertListElement("mashStrikes", count, PlayerSlotKind.MashHit, count);

            using (new EditorGUI.DisabledScope(!onMash))
            {
                if (GUILayout.Button("◀", GUILayout.Width(30f))) MoveListElement("mashStrikes", playerSlotIndex, -1, PlayerSlotKind.MashHit);
                if (GUILayout.Button("▶", GUILayout.Width(30f))) MoveListElement("mashStrikes", playerSlotIndex, 1, PlayerSlotKind.MashHit);
                if (GUILayout.Button("클립 삭제", GUILayout.Width(80f))) RemoveListElement("mashStrikes", playerSlotIndex);
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"연타 {targetPattern.MashTargetHits}타 · 클립 {count}개",
                EditorStyles.miniLabel, GUILayout.Width(160f));
        }

        // 어느 타격이 자기 리액션을 들고 어느 타격이 공용 폴백을 쓰는지 한 줄로 보여 준다.
        //
        // ⚠ 이게 없으면 "저장이 안 된다"로 읽힌다 — 공용 Pattern.EnemyHit이 채워져 있으면
        //   리액션을 하나만 꽂아도 나머지가 그 클립으로 폴백해 화면이 전혀 안 바뀌기 때문이다.
        if (count > 0)
        {
            var owned = new System.Text.StringBuilder();
            for (int i = 0; i < count; i++)
            {
                var st = targetPattern.MashStrikes[i];
                bool has = st != null && st.EnemyReaction != null && st.EnemyReaction.IsUsable;
                owned.Append(i == 0 ? "" : "  ")
                     .Append('[').Append(i).Append("] ")
                     .Append(has ? st.EnemyReaction.Clip.name : "공용");
            }

            string shared = targetPattern.EnemyHit != null && targetPattern.EnemyHit.IsUsable
                ? targetPattern.EnemyHit.Clip.name
                : "없음(knockBack 스테이트)";

            EditorGUILayout.LabelField("적 리액션", owned.ToString(), EditorStyles.miniLabel);
            EditorGUILayout.LabelField(" ", $"공용 폴백 = {shared}", EditorStyles.miniLabel);
        }

        if (onMash)
        {
            EditorGUILayout.HelpBox(
                "연타 타격 클립입니다 — 입력마다 이 리스트를 번갈아 돕니다.\n" +
                "⚠ Impact는 '칼이 닿는 시각'이 아니라 재생 시작점입니다. 런타임은 Impact보다 mashPreRoll만큼 " +
                "앞에서 시작해 트림 끝까지 재생하므로, 여기서 t = 0 근처가 곧 화면에 보이는 구간입니다.\n" +
                "⚠ 타격 간격이 0.15초 수준이라 보이는 것은 그 앞부분뿐입니다 — 베는 동작이 Impact 직후에 오게 잡으세요.",
                MessageType.Info);
        }
        else if (count == 0)
        {
            EditorGUILayout.HelpBox("타격 클립이 없습니다 — 두들겨도 아무 모션이 안 나옵니다.", MessageType.Warning);
        }

        if (AnchorAlignment == null || !AnchorAlignment.IsUsable)
        {
            EditorGUILayout.HelpBox(
                "마무리 일격(마지막 슬롯)이 비어 있습니다. 연타가 끝날 때 전용 마무리 모션 없이 절단만 일어납니다 — " +
                "의도라면 그대로 두세요. 채우면 창 끝에 정렬돼 들어오고, 그만큼 연타 입력이 일찍 닫힙니다.",
                MessageType.None);
        }
    }

    /// <summary>
    /// 합 도구 — 미리보기 BPM·노드 간격, 빈 칸 채우기(플레이어만 / 플레이어·적 함께), 채운 칸 수와 속성 어긋남.
    /// 칸 수는 노드 수 − 1로 고정이다(빈 칸 = 그 노드는 합 없음).
    /// </summary>
    private void DrawExchangeTools()
    {
        beatLibrary ??= BeatClipAssign.FindLibrary();

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            previewBpm = Mathf.Max(EditorGUILayout.FloatField(new GUIContent("미리보기 BPM", "박 → 배속 환산. 저장하지 않는다."), previewBpm), 1f);
            nodeGapBeats = Mathf.Max(EditorGUILayout.FloatField(new GUIContent("노드 간격(박)", "타임라인에 노드를 늘어놓는 간격. 빈 칸 채우기의 박이기도 하다."), nodeGapBeats), 0f);
            if (EditorGUI.EndChangeCheck()) RefreshExchangePlacement();
        }

        int count = ExchangeCount;
        int filledPlayer = CountUsable(targetPattern.PlayerExchangeClips, count);
        int filledEnemy = CountUsable(targetPattern.EnemyExchangeClips, count);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(beatLibrary == null || count == 0))
            {
                if (GUILayout.Button("빈 칸 채우기", GUILayout.Width(100f))) FillExchange(enemyToo: false);
                if (GUILayout.Button("플레이어·적 함께 채우기", GUILayout.Width(160f))) FillExchange(enemyToo: true);
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"합 {filledPlayer}/{count} · 적 합 {filledEnemy}/{count}",
                EditorStyles.miniLabel, GUILayout.Width(160f));
        }

        if (beatLibrary == null)
            EditorGUILayout.HelpBox("Beat Clip Library가 없습니다 — Pattern Studio › 박 라이브러리에서 만드세요.", MessageType.Info);

        DrawMissSetField();

        int roleMismatch = CountRoleMismatch();
        if (roleMismatch > 0)
            EditorGUILayout.HelpBox(
                $"속성이 맞지 않는 칸 {roleMismatch}개 — 패턴 역할({targetPattern.Attacker})에서 요구하는 속성과 라이브러리 원소의 속성이 다릅니다.",
                MessageType.Warning);

        int drift = BeatClipAssign.SlotsOf(targetPattern).Count(slot => BeatClipSync.DriftOf(beatLibrary, slot).HasValue);
        if (drift > 0)
            EditorGUILayout.HelpBox($"라이브러리와 어긋난 칸 {drift}개 — 칸을 열어 [동기화]하거나 Pattern Studio › 박 라이브러리에서 모두 동기화하세요.",
                MessageType.Warning);
    }

    /// <summary>
    /// 밀림 세트 칸(놓친 노드에서 재생할 클립 쌍). 비우면 씬 <c>PatternHandler</c>의 공용 세트를 쓴다.
    /// 세트의 짝은 세트 인스펙터에서 편집한다(새 창 없음). 이 칸은 에셋에 바로 쓴다.
    /// </summary>
    private void DrawMissSetField()
    {
        var so = new SerializedObject(targetPattern);
        var prop = so.FindProperty("exchangeMissSet");
        if (prop == null) return;

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(prop, new GUIContent("밀림 세트", "놓친 노드(대체 재생)에서 재생할 짝 목록. 비우면 공용 세트."));
            if (EditorGUI.EndChangeCheck())
            {
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(targetPattern);
            }

            if (prop.objectReferenceValue == null)
                GUILayout.Label("공용 세트 사용", EditorStyles.miniLabel, GUILayout.Width(80f));
        }

        var set = prop.objectReferenceValue as ExchangeMissSet ?? SceneDefaultMissSet();
        string name = prop.objectReferenceValue != null ? set.name : set != null ? "공용" : "공용(씬 없음)";
        EditorGUILayout.LabelField(" ", set != null ? $"놓치면: {name} · 짝 {set.Count}개" : $"놓치면: {name} — 합 원소를 그대로 재생",
            EditorStyles.miniLabel);
    }

    /// <summary>씬 <c>PatternHandler</c>의 공용 세트. 씬이 없으면 null(툴은 씬 없이도 돈다).</summary>
    private static ExchangeMissSet SceneDefaultMissSet()
    {
        var handler = Object.FindFirstObjectByType<PatternHandler>(FindObjectsInactive.Include);
        if (handler == null) return null;

        return new SerializedObject(handler).FindProperty("defaultExchangeMissSet")?.objectReferenceValue as ExchangeMissSet;
    }

    private static int CountUsable(IReadOnlyList<ClipAlignment> list, int count)
    {
        int n = 0;
        for (int i = 0; i < Mathf.Min(list.Count, count); i++)
            if (list[i] != null && list[i].IsUsable) n++;
        return n;
    }

    /// <summary>연결된 칸 중 원소 속성이 요구 속성과 다른 칸 수(역할을 바꾸면 생긴다 — 지우지 않고 알린다).</summary>
    private int CountRoleMismatch()
    {
        if (beatLibrary == null) return 0;

        int n = 0;
        foreach (var slot in BeatClipAssign.SlotsOf(targetPattern))
        {
            var entry = slot.Alignment != null ? beatLibrary.Find(slot.Alignment.LibraryEntryId) : null;
            var role = BeatClipAssign.RoleFor(slot.Kind, targetPattern.Attacker);
            if (entry != null && role != BeatClipRole.Unassigned && !entry.Serves(role)) n++;
        }
        return n;
    }

    private void FillExchange(bool enemyToo)
    {
        if (!ConfirmBeforeReload()) return;

        Undo.RecordObject(targetPattern, "Fill Exchange Clips");
        targetPattern.EditorEnsureExchangeLength();

        int count = ExchangeCount;
        var shortSlots = new List<int>();
        var players = targetPattern.PlayerExchangeClips.Take(count).ToList();
        int filled = BeatClipAssign.FillEmpty(targetPattern, players,
            BeatClipAssign.RoleFor(BeatSlotKind.PlayerExchange, targetPattern.Attacker), nodeGapBeats, beatLibrary, shortSlots);

        if (enemyToo)
        {
            var enemies = targetPattern.EnemyExchangeClips.Take(count).ToList();
            filled += BeatClipAssign.FillEmpty(targetPattern, enemies,
                BeatClipAssign.RoleFor(BeatSlotKind.EnemyExchange, targetPattern.Attacker), nodeGapBeats, beatLibrary);
        }

        AssetDatabase.SaveAssetIfDirty(targetPattern);
        Debug.Log($"[PatternActionEditor] '{targetPattern.name}' 빈 칸 {filled}개를 채웠습니다" +
                  (shortSlots.Count > 0 ? $" — 노드 간격({nodeGapBeats:0.##}박)을 다 못 채운 칸: {string.Join(", ", shortSlots)}" : "."),
                  targetPattern);

        LoadFromPattern();
    }

    /// <summary>미리보기 BPM·노드 간격이 바뀌면 합 배우의 타임라인 자리를 다시 잡는다.</summary>
    private void RefreshExchangePlacement()
    {
        if (player.isExchange) PlaceExchangeActor(player);
        if (feint.isExchange) PlaceExchangeActor(feint);
        RebuildTimelineViews();
        PlaceEditedCombo();
        Repaint();
    }

    // ── 타임라인이 고르는 합 ──
    // 편집 슬롯은 한 칸이지만 런타임은 노드마다 그 노드의 합을 재생한다. 프리뷰도 t가 선 노드의 합을 보여야
    // "그 박자로 가면 그 합이 보인다"가 성립하고, 두 배우가 언제나 같은 노드의 짝을 재생한다.
    // 편집 중인 칸은 저장 전 값이 보이도록 편집 배우가 이긴다.
    private readonly List<Actor> playerExchangeViews = new List<Actor>();
    private readonly List<Actor> enemyExchangeViews = new List<Actor>();
    private readonly Actor playerAnchorView = new Actor();

    private void RebuildTimelineViews()
    {
        if (targetPattern == null) return;

        var so = new SerializedObject(targetPattern);
        playerAnchorView.slotPath = targetPattern.Attacker == EnemySpace.Attacker.Enemy ? "playerParry" : "playerAttack";
        LoadActor(so, playerAnchorView);
        LoadExchangeViews(so, playerExchangeViews, "playerExchangeClips");
        LoadExchangeViews(so, enemyExchangeViews, "enemyExchangeClips");
        LoadComboViews(so);
    }

    private void LoadExchangeViews(SerializedObject so, List<Actor> views, string listPath)
    {
        views.Clear();
        for (int i = 0; i < ExchangeCount; i++)
        {
            var view = new Actor { isExchange = true, exchangeNode = i, slotPath = $"{listPath}.Array.data[{i}]" };
            LoadActor(so, view);
            PlaceExchangeActor(view);
            views.Add(view);
        }
    }

    private Actor PlayerExchangeAt(int i) =>
        player.isExchange && player.exchangeNode == i ? player : (i < playerExchangeViews.Count ? playerExchangeViews[i] : null);

    private Actor EnemyExchangeAt(int i) =>
        feint.isExchange && feint.exchangeNode == i ? feint : (i < enemyExchangeViews.Count ? enemyExchangeViews[i] : null);

    /// <summary>트림 시작이 놓이는 t.</summary>
    private static float StartT(Actor a) => DuetTimeline.RelativeOf(a.clipImpact, a.EffectiveSpeed, a.clipStart) + a.tOffset;

    /// <summary>지금 t에 이미 시작한 마지막 합(빈 칸이면 앞 노드의 합이 이어진다 — 런타임도 다음 신호가 끊을 때까지 이어 재생한다).</summary>
    private Actor ExchangeAt(System.Func<int, Actor> at)
    {
        for (int i = ExchangeCount - 1; i >= 0; i--)
        {
            if (t < NodeRelTime(i)) continue;
            var a = at(i);
            if (a != null && a.HasClip) return a;
        }
        return null;
    }

    /// <summary>지금 t에서 플레이어를 포즈시킬 배우. 결정타가 시작하면 결정타가 이긴다(런타임 규칙).</summary>
    private Actor ActivePlayerActor()
    {
        if (playerSlotKind == PlayerSlotKind.MashHit) return player;
        if (IsComboTarget) return ComboAt(comboPlayerViews, player) ?? player;

        var anchor = playerSlotKind == PlayerSlotKind.Anchor ? player : playerAnchorView;
        if (anchor.HasClip && t >= StartT(anchor)) return anchor;
        return ExchangeAt(PlayerExchangeAt) ?? player;
    }

    /* 아래 셋은 연타 타격 리스트가 쓴다. 둘 다 ClipAlignment 리스트라
     * 배열 이름만 다르고 조작이 같다 — 따로 두면 한쪽만 고쳐지는 날이 온다. */

    private void InsertListElement(string arrayName, int index, PlayerSlotKind kind, int selectIndex)
    {
        // 배열을 건드리기 전에 묻는다 — 인덱스가 밀리면 슬롯 경로가 엉뚱한 원소를 가리킨다.
        if (!ConfirmBeforeReload()) return;

        var so = new SerializedObject(targetPattern);
        var list = so.FindProperty(arrayName);
        if (list == null || !list.isArray) return;

        list.InsertArrayElementAtIndex(index);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(targetPattern);

        playerSlotKind = kind;
        playerSlotIndex = selectIndex;
        LoadFromPattern();
    }

    private void RemoveListElement(string arrayName, int index)
    {
        // 배열을 건드리기 전에 묻는다 — 인덱스가 밀리면 슬롯 경로가 엉뚱한 원소를 가리킨다.
        if (!ConfirmBeforeReload()) return;

        var so = new SerializedObject(targetPattern);
        var list = so.FindProperty(arrayName);
        if (list == null || !list.isArray || index < 0 || index >= list.arraySize) return;

        list.DeleteArrayElementAtIndex(index);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(targetPattern);

        // 지운 자리를 계속 가리키면 범위 밖이 된다 — 앵커로 물러난다.
        playerSlotKind = PlayerSlotKind.Anchor;
        playerSlotIndex = 0;
        LoadFromPattern();
    }

    private void MoveListElement(string arrayName, int index, int delta, PlayerSlotKind kind)
    {
        // 배열을 건드리기 전에 묻는다 — 인덱스가 밀리면 슬롯 경로가 엉뚱한 원소를 가리킨다.
        if (!ConfirmBeforeReload()) return;

        var so = new SerializedObject(targetPattern);
        var list = so.FindProperty(arrayName);
        if (list == null || !list.isArray) return;

        int target = index + delta;
        if (target < 0 || target >= list.arraySize) return;

        list.MoveArrayElement(index, target);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(targetPattern);

        playerSlotKind = kind;
        playerSlotIndex = target;
        LoadFromPattern();
    }

    private void DrawInputs()
    {
        EditorGUILayout.LabelField("Input", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        var pickedPattern = (Pattern)EditorGUILayout.ObjectField("Pattern", targetPattern, typeof(Pattern), false);
        if (EditorGUI.EndChangeCheck() && pickedPattern != targetPattern)
        {
            if (ConfirmBeforeReload())
            {
                targetPattern = pickedPattern;
                playerSlotKind = PlayerSlotKind.Anchor;
                playerSlotIndex = 0;
                LoadFromPattern();
            }
        }

        if (targetPattern == null) return;

        bool enemyIsAttacker = targetPattern.Attacker == EnemySpace.Attacker.Enemy;
        EditorGUILayout.LabelField("역할",
            enemyIsAttacker ? "Enemy — 적 공격 → 플레이어 패링" : "Player — 플레이어 공격 → 적 사망");

        DrawPlayerSlotSelector();

        // 콤보는 적 칸이 노드 선택과 짝으로 열린다(맞는 동작) — 보조 슬롯은 쓰지 않는다.
        if (!IsComboTarget) DrawEnemyAuxSlot();

        EditorGUILayout.BeginHorizontal();
        player.prefab = (GameObject)EditorGUILayout.ObjectField("플레이어 프리팹", player.prefab, typeof(GameObject), false);
        enemy.prefab = (GameObject)EditorGUILayout.ObjectField("적 프리팹", enemy.prefab, typeof(GameObject), false);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        duelBaseDistance = EditorGUILayout.FloatField(
            new GUIContent("기준 결투 거리", "씬 결투 앵커의 거리. 가이드 4단계에서 잡은 값을 넣는다."),
            duelBaseDistance);
        duelDistanceOffset = EditorGUILayout.FloatField(
            new GUIContent("거리 보정 (패턴 저장)", "이 모션의 리치에 맞춘 ±m. Apply 때 패턴에 함께 저장된다."),
            duelDistanceOffset);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(" ",
            duelBaseFromScene
                ? $"기준 {duelBaseDistance:0.00}m — 씬 결투 앵커에서 읽음"
                : $"기준 {duelBaseDistance:0.00}m — 수동 입력 (씬에 EnemyDirector가 없습니다)",
            EditorStyles.miniLabel);

        DrawNodeCurves();
        DrawEngagePad();

        lockRootPosition = EditorGUILayout.Toggle(
            new GUIContent("루트 위치 고정", "루트 모션이 배우를 밀어내면 프레임마다 거리가 변해 배치 확인이 무의미해진다."),
            lockRootPosition);

        EditorGUILayout.Space();
    }

    /// <summary>배치 패드의 높이(px). 무대 반경이 아니라 <b>결투 근방</b>만 보여 준다.</summary>
    private const float PadHeight = 190f;

    /// <summary>패드에서 점을 집을 수 있는 반경(px).</summary>
    private const float PadGrabRadius = 12f;

    /// <summary>
    /// <b>배치 패드</b> — 적들이 설 자리를 평면도에서 끌어 저작한다.
    ///
    /// <para><b>⚠ 씬 뷰 핸들을 쓸 수 없다.</b> 이 창의 프리뷰는 <see cref="PreviewRenderUtility"/>(창 안 오프스크린)이고
    /// 배우 인스턴스는 <c>HideAndDontSave</c>라 <b>씬에 없다</b>. 시퀀스 저작이 <c>Handles.PositionHandle</c>을
    /// 쓰는 것은 러너가 씬 오브젝트이기 때문이라 그 관용구를 여기로 옮길 수 없다(docs/PatternMultiTarget).</para>
    ///
    /// <para>좌표가 <c>Vector2</c>(결투 축 로컬 평면)라 <b>평면도 하나로 저작이 완결된다</b> — 3D 피킹 수학이 없다.</para>
    /// </summary>
    private void DrawEngagePad()
    {
        EditorGUILayout.Space();

        EditorGUILayout.LabelField(
            engageOffsets.Count == 0
                ? "교전 배치 — 비어 있음 (마주보고 한 명)"
                : $"교전 배치 — {EngagedCount}명",
            EditorStyles.boldLabel);

        Rect rect = GUILayoutUtility.GetRect(10f, PadHeight, GUILayout.ExpandWidth(true));
        DrawPad(rect);
        HandlePadInput(rect);

        DrawEngageRows();
    }

    /// <summary>패드 평면도. 플레이어가 중앙 아래, 결투 축(앞)이 위쪽이다.</summary>
    private void DrawPad(Rect rect)
    {
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.18f));

        Vector2 origin = PadOrigin(rect);
        float scale = PadScale(rect);

        Handles.BeginGUI();

        // 1m 격자 — 저작한 자리가 리치 안인지 눈으로 보는 기준이다.
        Handles.color = new Color(1f, 1f, 1f, 0.07f);
        for (float m = -8f; m <= 8f; m += 1f)
        {
            float x = origin.x + m * scale;
            if (x > rect.xMin && x < rect.xMax)
                Handles.DrawLine(new Vector3(x, rect.yMin), new Vector3(x, rect.yMax));

            float y = origin.y - m * scale;
            if (y > rect.yMin && y < rect.yMax)
                Handles.DrawLine(new Vector3(rect.xMin, y), new Vector3(rect.xMax, y));
        }

        // 임팩트 간격 원 — 거리 커브가 정한 t=0의 간격이다. 이 원 위에 있으면 마주보기와 같은 거리다.
        Handles.color = new Color(0.4f, 0.7f, 1f, 0.5f);
        DrawPadCircle(origin, DuelDistance * scale);

        Handles.color = new Color(0.4f, 0.8f, 1f, 1f);
        DrawPadCircle(origin, 6f);
        Handles.Label(origin + new Vector2(8f, -4f), "플레이어", EditorStyles.miniLabel);

        // 칼날 선분(지금 t의 실제 칼) — "칼 한 번이 셋에 다 닿는가"를 재는 기준이다.
        if (TryBladeSegment(out Vector3 bladeFrom, out Vector3 bladeTo))
        {
            Handles.color = new Color(1f, 0.95f, 0.5f, 0.9f);
            Handles.DrawLine(PadPoint(origin, scale, bladeFrom), PadPoint(origin, scale, bladeTo));
        }

        float impactGap = DuelDistance;
        bool authored = engageOffsets.Count > 0;

        for (int i = 0; i < EngagedCount; i++)
        {
            Vector2 point = PadPoint(origin, scale, SlotOf(i, impactGap));

            // 닿지 않는 적은 빨갛다. 막지는 않는다 — 스치는 연출이 의도일 수 있다.
            bool reaching = i < mirrorGaps.Count && !float.IsNaN(mirrorGaps[i]) && mirrorGaps[i] < 0f;

            Handles.color = !authored
                ? new Color(0.6f, 0.6f, 0.6f, 0.8f)
                : reaching ? new Color(0.4f, 0.9f, 0.5f, 1f) : new Color(1f, 0.45f, 0.4f, 1f);

            DrawPadCircle(point, 7f);
            Handles.Label(point + new Vector2(9f, -4f), authored ? i.ToString() : "기본", EditorStyles.miniLabel);
        }

        Handles.EndGUI();

        EditorGUI.LabelField(
            new Rect(rect.xMin + 6f, rect.yMin + 4f, rect.width - 12f, 16f),
            "위 = 결투 축(앞) · 격자 1m · 초록 = 칼이 닿음 / 빨강 = 안 닿음",
            EditorStyles.miniLabel);
    }

    /// <summary>패드에서 점을 끌어 오프셋을 고친다. 드래그는 대략, 아래 숫자 필드는 정확.</summary>
    private void HandlePadInput(Rect rect)
    {
        if (engageOffsets.Count == 0) return; // 저작 전에는 읽기 전용(기본 자리만 보여 준다)

        Vector2 origin = PadOrigin(rect);
        float scale = PadScale(rect);
        var e = Event.current;

        if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
        {
            padDragIndex = -1;
            float best = PadGrabRadius;

            for (int i = 0; i < engageOffsets.Count; i++)
            {
                float distance = Vector2.Distance(PadPoint(origin, scale, SlotOf(i, DuelDistance)), e.mousePosition);
                if (distance > best) continue;

                best = distance;
                padDragIndex = i;
            }

            if (padDragIndex >= 0) e.Use();
        }
        else if (e.type == EventType.MouseDrag && padDragIndex >= 0)
        {
            Vector2 local = (e.mousePosition - origin) / scale;

            // 화면 y는 아래로 증가하고 결투 축은 위로 간다 — 부호를 뒤집는다.
            engageOffsets[padDragIndex] = new Vector2(local.x, -local.y);
            Repaint();
            e.Use();
        }
        else if (e.type == EventType.MouseUp && padDragIndex >= 0)
        {
            padDragIndex = -1;
            e.Use();
        }
    }

    /// <summary>적마다 숫자 필드 한 줄 + 추가·삭제·순서 이동. <b>순서가 곧 적 인덱스다.</b></summary>
    private void DrawEngageRows()
    {
        for (int i = 0; i < engageOffsets.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();

            string gapText = i < mirrorGaps.Count && !float.IsNaN(mirrorGaps[i])
                ? $"{mirrorGaps[i]:+0.00;-0.00;0.00}m"
                : "—";

            EditorGUILayout.LabelField($"적 {i}", GUILayout.Width(40f));
            engageOffsets[i] = EditorGUILayout.Vector2Field(GUIContent.none, engageOffsets[i]);
            EditorGUILayout.LabelField(gapText, EditorStyles.miniLabel, GUILayout.Width(60f));

            bool moveUp = false, moveDown = false, remove = false;

            using (new EditorGUI.DisabledScope(i == 0))
                moveUp = GUILayout.Button("▲", GUILayout.Width(26f));

            using (new EditorGUI.DisabledScope(i == engageOffsets.Count - 1))
                moveDown = GUILayout.Button("▼", GUILayout.Width(26f));

            remove = GUILayout.Button("삭제", GUILayout.Width(50f));

            EditorGUILayout.EndHorizontal();

            // 리스트를 그리는 도중에 바꾸면 이 프레임의 나머지 행이 어긋난다 — 그려낸 뒤에 적용하고 나간다.
            if (moveUp) { SwapOffsets(i, i - 1); break; }
            if (moveDown) { SwapOffsets(i, i + 1); break; }
            if (remove) { engageOffsets.RemoveAt(i); break; }
        }

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("+ 적 추가", GUILayout.Width(90f)))
        {
            // 첫 원소는 마주보는 그 자리여야 한다 — 저작을 시작하는 순간 그림이 바뀌면 안 된다.
            engageOffsets.Add(engageOffsets.Count == 0
                ? EngageSlots.DefaultOffset(DuelDistance)
                : engageOffsets[engageOffsets.Count - 1] + new Vector2(1f, 0f));
        }

        using (new EditorGUI.DisabledScope(engageOffsets.Count == 0))
            if (GUILayout.Button("배치 비우기", GUILayout.Width(100f))) engageOffsets.Clear();

        EditorGUILayout.LabelField(
            engageOffsets.Count == 0
                ? "비우면 마주보고 한 명 — 예전 동작이다"
                : "리스트 길이가 곧 교전 인원이다",
            EditorStyles.miniLabel);

        EditorGUILayout.EndHorizontal();
    }

    private void SwapOffsets(int a, int b)
    {
        Vector2 held = engageOffsets[a];
        engageOffsets[a] = engageOffsets[b];
        engageOffsets[b] = held;
    }

    /// <summary>패드에서 플레이어(원점)가 놓이는 자리. 앞쪽(위)에 공간을 더 준다.</summary>
    private static Vector2 PadOrigin(Rect rect) => new Vector2(rect.center.x, rect.yMax - 40f);

    /// <summary>패드의 한 미터당 픽셀. 가장 먼 적과 임팩트 간격이 화면에 남도록 맞춘다.</summary>
    private float PadScale(Rect rect)
    {
        float span = Mathf.Max(DuelDistance, 1f);
        foreach (var offset in engageOffsets)
            span = Mathf.Max(span, Mathf.Abs(offset.x), Mathf.Abs(offset.y));

        span = Mathf.Max(span, 0.5f);

        return Mathf.Min((rect.height - 60f) / span, rect.width * 0.45f / span);
    }

    /// <summary>프리뷰 공간의 자리를 패드 좌표로. 결투 축(+Z)이 위쪽이다.</summary>
    private static Vector2 PadPoint(Vector2 origin, float scale, Vector3 slot) =>
        new Vector2(origin.x + slot.x * scale, origin.y - slot.z * scale);

    private static void DrawPadCircle(Vector2 center, float radius)
    {
        const int Segments = 24;
        Vector3 previous = center + new Vector2(radius, 0f);

        for (int i = 1; i <= Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector3 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            Handles.DrawLine(previous, next);
            previous = next;
        }
    }

    /// <summary>
    /// 지금 <c>t</c>의 칼날 선분(프리뷰 공간). 프리뷰 인스턴스가 없으면 false.
    /// <b>최장 축이 날 길이라는 규칙은 <c>BladePath</c>·<c>MeshSliceBakerWindow.SampleWeapon</c>과 같다.</b>
    /// </summary>
    private bool TryBladeSegment(out Vector3 from, out Vector3 to)
    {
        from = to = Vector3.zero;
        if (player.instance == null) return false;

        Transform weapon = FindDeep(player.instance.transform, WeaponBoneName);
        var bladeRenderer = weapon != null ? weapon.GetComponentInChildren<Renderer>() : null;
        if (bladeRenderer == null) return false;

        Bounds bounds = bladeRenderer.bounds;
        Vector3 extents = bounds.extents;

        Vector3 axis = extents.x >= extents.y && extents.x >= extents.z
            ? Vector3.right
            : extents.y >= extents.z ? Vector3.up : Vector3.forward;

        float half = Vector3.Scale(extents, axis).magnitude;
        from = bounds.center - axis * half;
        to = bounds.center + axis * half;
        return true;
    }

    /// <summary>
    /// 노드별 거리·높이 커브 저작(docs/DuelDistanceCurve/Plan_NodeDuelCurve C-1~C-5). <b>지점 찍기·끌기·탄젠트는 Unity 커브 에디터가 처리한다</b> —
    /// 여기서는 노드마다 필드 둘과 현재 <c>t</c>의 값 · 경계 단차 · 리치 추정만 보여 준다.
    /// </summary>
    private void DrawNodeCurves()
    {
        if (targetPattern == null) return;

        int count = Mathf.Max(targetPattern.AllData.Count, 1);
        var ends = NodeEndRel();
        int owner = DuelGap.OwnerOf(ends, t);

        nodeCurvesFoldout = EditorGUILayout.Foldout(nodeCurvesFoldout,
            new GUIContent("노드별 거리 · 높이 커브",
                "노드마다 커브 하나. 키 시간 = 그 노드가 끝나는 시각 기준 상대초(0 = 노드 입력 + 판정 창 + ImpactOffset, 마지막 노드면 임팩트).\n" +
                "노드 i는 앞 노드가 끝난 뒤부터 자기가 끝날 때까지(음수 구간)를 그린다. 마지막 노드는 그 뒤 꼬리(양수)도 그린다.\n" +
                "빈 칸은 앞 노드 커브를 이어 쓰고, 전부 비면 상수 간격. 노드 경계의 단차는 런타임이 0.1초에 잇는다."),
            true);

        EditorGUILayout.LabelField(" ",
            $"t={t:+0.00;-0.00;0.00}s → 노드 {owner} 기준 {t - ends[Mathf.Max(owner, 0)]:+0.00;-0.00;0.00}s : " +
            $"간격 {GapAt(t):0.00}m{(GapAt(t) < 0f ? " (지나침)" : string.Empty)} · 높이 {HeightAt(t):0.00}m" +
            (HasCurve ? string.Empty : $"   (커브 없음 — 상수 {Mathf.Max(duelBaseDistance + duelDistanceOffset, DuelGap.MinConstantGap):0.00}m)"),
            EditorStyles.miniLabel);

        if (!nodeCurvesFoldout) return;

        EditorGUI.indentLevel++;
        for (int i = 0; i < count; i++)
        {
            DrawNodeCurve(i, count, ends);
            if (i < count - 1) WarnBoundaryStep(i, ends);
        }
        EditorGUI.indentLevel--;
    }

    /// <summary>노드 i 커브의 구간 시작(그 노드 기준 상대초) — 앞 노드가 끝나는 순간. 노드 0은 구동 시작(없으면 한 간격 앞).</summary>
    private float SegmentStart(int node, float[] ends)
    {
        if (node > 0) return ends[node - 1] - ends[node];
        float gap = ends.Length > 1 ? ends[1] - ends[0] : Mathf.Max(nodeGapBeats, 0f) * BeatClip.BeatSeconds(previewBpm);
        return Mathf.Min(CurveDriveStart - ends[0], -Mathf.Max(gap, 0.1f));
    }

    private void DrawNodeCurve(int node, int count, float[] ends)
    {
        var c = NodeCurve(node);
        int key = node < targetPattern.AllData.Count ? targetPattern.AllData[node].index + 1 : 0;
        float start = SegmentStart(node, ends);
        // 구간이 열리는 순간의 지금 값 — 새로 만드는 커브가 이 값에서 시작하면 경계에 단차가 안 생긴다.
        float boundary = ends[node] + start;

        EditorGUILayout.LabelField($"노드 {node} (키 {key}) — 구간 {start:0.00} ~ {(node == count - 1 ? "꼬리" : "0")}s",
            EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        DrawCurveRow(c, false, start, GapAt(boundary), "거리",
            "값 = 절대 간격(m). 음수면 플레이어가 적을 지나쳐 뒤로 간다.");
        DrawCurveRow(c, true, start, HeightAt(boundary), "높이",
            "값 = 지면 기준 절대 높이(m). ⚠ 적 높이가 아니다 - 움직이는 것은 플레이어뿐이다.");
        DrawReachRow(c, node, start, GapAt(boundary));
        if (EditorGUI.EndChangeCheck()) Repaint();

        // 노드 구간은 t ≤ 0이다 — 키가 전부 양수면 그 커브는 다음 노드 구간에 놓여 끝 값 홀드만 남는다(빈 필드를 누르면 Unity가 0 → 1 램프를 준다).
        // 키 하나는 상수 홀드라 시각이 의미 없다 — 둘 이상일 때만 본다.
        if (node < count - 1 && DuelGap.Has(c.distance) && c.distance.length > 1 && c.distance[0].time >= -1e-3f)
            EditorGUILayout.HelpBox("거리 키가 전부 이 노드가 끝난 뒤(t ≥ 0)입니다 — 이 노드의 구간은 t ≤ 0이라 첫 키 값만 홀드됩니다.", MessageType.Warning);
        if (node == 0 && DuelGap.Has(c.distance) && c.distance[0].time + ends[0] < CurveDriveStart - 1e-3f)
            EditorGUILayout.HelpBox($"구동 시작(t = {CurveDriveStart:0.00}s)보다 이른 키가 있습니다 — 그 구간은 아직 수렴 이동 중이라 커브가 안 보입니다.", MessageType.Info);
        if (node == count - 1 && DuelGap.Has(c.height) && Mathf.Abs(c.height[c.height.length - 1].value) > 0.01f)
            EditorGUILayout.LabelField(" ", "끝 높이 키가 지면이 아니다 — 착지가 안 되면 발이 떠 있다", EditorStyles.miniLabel);
    }

    private static void DrawCurveRow(NodeDuelCurve c, bool height, float start, float startValue, string label, string tooltip)
    {
        EditorGUILayout.BeginHorizontal();
        var curve = height ? c.height : c.distance;
        curve = EditorGUILayout.CurveField(new GUIContent(label, tooltip), curve);

        if (!DuelGap.Has(curve))
        {
            // 지금 값과 같은 직선으로 시작한다 — 만들자마자 그림이 바뀌면 무엇이 바뀐 건지 알 수 없다.
            if (GUILayout.Button("+ 커브 만들기", GUILayout.Width(110f)))
                curve = AnimationCurve.Linear(start, startValue, 0f, startValue);
        }
        else if (GUILayout.Button("삭제", GUILayout.Width(110f)))
        {
            curve = new AnimationCurve();
        }
        EditorGUILayout.EndHorizontal();

        if (height) c.height = curve;
        else c.distance = curve;
    }

    /// <summary>경계 단차 경고 — 런타임이 0.1초에 잇지만 의도한 단차인지 저작자가 알아야 한다(D5).</summary>
    private void WarnBoundaryStep(int node, float[] ends)
    {
        float gap = DuelGap.BoundaryStep(nodeCurves, ends, node, false, duelBaseDistance, duelDistanceOffset);
        float height = DuelGap.BoundaryStep(nodeCurves, ends, node, true, 0f, 0f);
        if (gap <= DuelGap.StepWarnThreshold && height <= DuelGap.StepWarnThreshold) return;

        EditorGUILayout.HelpBox(
            $"노드 {node} → {node + 1} 경계 단차: 거리 {gap:0.00}m · 높이 {height:0.00}m (미리보기 간격 기준) — " +
            $"런타임은 {DuelGap.NodeBlendDuration:0.0}초 동안 이어 줍니다. 다음 노드 커브의 첫 키를 이 노드의 끝 값에 맞추면 사라집니다.",
            MessageType.Warning);
    }

    // ─────────────── 리치 추정(C-5) ───────────────

    /// <summary>칼날에서 적 몸 중심선을 지나가게 할 지점(0 = 손잡이, 1 = 칼끝).</summary>
    private const float ReachBladeT = 0.75f;

    private readonly Dictionary<(AnimationClip, float), (bool ok, float reach, string error)> reachCache =
        new Dictionary<(AnimationClip, float), (bool, float, string)>();

    /// <summary>
    /// 노드 i에서 나갈 클립과 칼이 닿는 프레임(클립 절대 초). 콤보 = 그 노드 변주(편집 중이면 창의 값),
    /// 마지막 노드 + 결정타 슬롯 = 그것, 그 외 = 키 세트의 그 노드 키 변주 0번(근사).
    /// </summary>
    private bool TryNodeClip(int node, out AnimationClip clip, out float impact, out string source)
    {
        clip = null; impact = 0f; source = null;

        if (IsComboTarget)
        {
            if (player.isCombo && player.comboNode == node && player.HasClip)
            {
                clip = player.clip;
                impact = player.clipImpact > player.clipStart ? player.clipImpact : player.clipStart;
                source = "편집 중인 콤보 클립";
                return true;
            }
            var v = targetPattern.ComboVariantAt(node);
            if (v != null) return FromAlignment(v.clip, "콤보 변주", out clip, out impact, out source);
        }

        int last = targetPattern.AllData.Count - 1;
        if (node == last && targetPattern.Attacker == EnemySpace.Attacker.Player
            && targetPattern.PlayerAttack != null && targetPattern.PlayerAttack.IsUsable)
            return FromAlignment(targetPattern.PlayerAttack, "결정타", out clip, out impact, out source);

        var set = ComboKeySet;
        var variant = set != null && node <= last ? set.Resolve(targetPattern.AllData[node].index, 0) : null;
        if (variant != null) return FromAlignment(variant.clip, "키 세트 변주 0", out clip, out impact, out source);

        source = "이 노드에 쓸 클립이 없습니다";
        return false;
    }

    private static bool FromAlignment(ClipAlignment a, string label, out AnimationClip clip, out float impact, out string source)
    {
        clip = a != null ? a.Clip : null;
        impact = a != null ? (a.ImpactTime > 0f ? a.ImpactTime : a.StartOffset) : 0f;
        source = label;
        return clip != null;
    }

    private void DrawReachRow(NodeDuelCurve c, int node, float start, float startValue)
    {
        EditorGUILayout.BeginHorizontal();

        bool ok = false;
        float reach = 0f;
        string text;
        if (TryNodeClip(node, out var clip, out float impact, out string source))
        {
            var cacheKey = (clip, Mathf.Round(impact * 1000f) / 1000f);
            if (!reachCache.TryGetValue(cacheKey, out var hit))
            {
                bool measured = SlashPathAnalyzer.TryMeasureReach(clip, impact, player.prefab, ReachBladeT, out float r, out string error);
                hit = (measured, r, error);
                reachCache[cacheKey] = hit;
            }
            ok = hit.ok;
            reach = hit.reach;
            text = ok
                ? $"리치 추정 {reach:0.00}m ({source} '{clip.name}' @ {impact:0.00}s) · t=0 지금 {NodeValueAtEnd(c):0.00}m"
                : $"리치 추정 불가 — {hit.error} ({clip.name})";
        }
        else text = $"리치 추정 불가 — {source}";

        EditorGUILayout.LabelField(" ", text, EditorStyles.miniLabel);

        using (new EditorGUI.DisabledScope(!ok))
        {
            if (GUILayout.Button(new GUIContent("리치로 채우기", "이 노드 커브의 t = 0 키를 리치 추정값으로. 커브가 없으면 구간 시작(지금 값) → t = 0(리치)으로 만든다."),
                    GUILayout.Width(110f)))
                FillReach(c, start, startValue, reach);
        }
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>이 노드 커브의 t = 0 값(없으면 지금 그 시각의 간격).</summary>
    private float NodeValueAtEnd(NodeDuelCurve c) => DuelGap.Has(c.distance) ? c.distance.Evaluate(0f) : float.NaN;

    private static void FillReach(NodeDuelCurve c, float start, float startValue, float reach)
    {
        if (!DuelGap.Has(c.distance))
        {
            c.distance = AnimationCurve.Linear(start, startValue, 0f, reach);
            return;
        }

        var curve = new AnimationCurve(c.distance.keys);
        for (int i = 0; i < curve.length; i++)
        {
            if (Mathf.Abs(curve[i].time) > 1e-3f) continue;
            var k = curve[i];
            k.value = reach;
            curve.MoveKey(i, k);
            c.distance = curve;
            return;
        }
        curve.AddKey(0f, reach);
        c.distance = curve;
    }

    /// <summary>
    /// 커브 구동이 시작되는 시각(임팩트 기준 상대초) = <b>플레이어 클립이 재생되기 시작하는 t</b>.
    /// 그보다 이른 키는 화면에 나타날 수 없다 — 그 구간에는 아직 수렴 이동이 진행 중이다.
    /// </summary>
    /// <remarks>
    /// 합 원소는 거리 커브를 구동하지 않는다(제자리 공방, Plan 2 D-3) — 구동은 결정타 구간뿐이다.
    /// </remarks>
    private float CurveDriveStart
    {
        get
        {
            if (targetPattern == null) return player.HasClip
                ? -DuetTimeline.LeadOf(player.clipStart, player.clipImpact, player.speed)
                : -0.5f;

            // 콤보는 결정타가 없다 — 첫 노드부터 칼이 나가고 커브는 월드 시계로 돈다(docs/PatternStudio A-2·C-4).
            if (IsComboTarget) return NodeRelTime(0);

            float authored = ClipSequence.AuthoredImpactSpan(AnchorAlignment);
            return authored > 0f ? -authored : -0.5f;
        }
    }

    /// <summary>
    /// 씬에 <c>EnemyDirector</c>가 있으면 기준 거리를 거기서 읽는다 — <b>런타임과 같은 함수</b>
    /// (<c>EnemyDirector.DefaultDuelGap</c>)을 읽으므로 손으로 맞출 값이 하나 사라진다.
    /// 씬이 없어도 툴은 그대로 돌아간다(수동 입력 유지).
    /// </summary>
    private void PullDuelBaseFromScene()
    {
        var director = Object.FindObjectOfType<EnemySpace.EnemyDirector>();
        if (director == null) { duelBaseFromScene = false; return; }

        duelBaseDistance = director.DefaultDuelGap;
        duelBaseFromScene = true;
    }

    /// <summary>패턴의 역할이 짝을 정한다. 두 슬롯을 <b>동시에</b> 읽는다.</summary>
    private void LoadFromPattern()
    {
        if (targetPattern == null) return;

        bool enemyIsAttacker = targetPattern.Attacker == EnemySpace.Attacker.Enemy;
        beatLibrary ??= BeatClipAssign.FindLibrary();

        // 합 칸은 노드 수 − 1로 고정해 그린다 — 짧으면 늘린다(저장 경로가 그 원소를 찾아야 한다).
        if (!targetPattern.IsMash && (targetPattern.PlayerExchangeClips.Count < ExchangeCount
                                      || targetPattern.EnemyExchangeClips.Count < ExchangeCount))
        {
            Undo.RecordObject(targetPattern, "Ensure Exchange Slots");
            targetPattern.EditorEnsureExchangeLength();
            EditorUtility.SetDirty(targetPattern);
        }

        // 콤보 칸도 노드 수만큼 그린다 — 노드를 늘린 뒤 변주 리스트가 짧으면 그 노드의 편집이 저장될 곳이 없다.
        if (IsComboTarget && targetPattern.EditorComboVariants.Count < targetPattern.AllData.Count)
        {
            Undo.RecordObject(targetPattern, "Ensure Combo Slots");
            targetPattern.EditorEnsureComboLength();
            EditorUtility.SetDirty(targetPattern);
        }

        // 다른 패턴으로 갈아타면 리스트 길이가 달라진다 — 범위 밖이면 앵커로 되돌린다.
        int slotCount = playerSlotKind switch
        {
            PlayerSlotKind.Exchange => ExchangeCount,
            PlayerSlotKind.MashHit => IsMashTarget ? MashClipCount : 0,
            PlayerSlotKind.Combo => ComboCount,
            _ => 0
        };
        if (playerSlotKind != PlayerSlotKind.Anchor && (playerSlotIndex < 0 || playerSlotIndex >= slotCount))
        {
            playerSlotKind = PlayerSlotKind.Anchor;
            playerSlotIndex = 0;
        }

        // 콤보 패턴은 결정타 칸이 없다 — 첫 노드부터 연다. 콤보가 아니면 콤보 칸을 닫는다.
        if (IsComboTarget && playerSlotKind != PlayerSlotKind.Combo) { playerSlotKind = PlayerSlotKind.Combo; playerSlotIndex = 0; }
        if (!IsComboTarget && playerSlotKind == PlayerSlotKind.Combo) { playerSlotKind = PlayerSlotKind.Anchor; playerSlotIndex = 0; }
        player.isCombo = feint.isCombo = false;

        string anchorPath = enemyIsAttacker ? "playerParry" : "playerAttack";

        switch (playerSlotKind)
        {
            case PlayerSlotKind.Exchange:
                // ⚠ 합만 isExchange다 — ImpactTime을 저장하지 않고 트림 끝이 t 축 앵커다.
                player.isExchange = true;
                player.exchangeNode = playerSlotIndex;
                player.slotPath = $"playerExchangeClips.Array.data[{playerSlotIndex}]";
                player.label = $"플레이어 — 합 [노드 {playerSlotIndex}] (속성: " +
                               $"{BeatClipAssign.RoleLabel(BeatClipAssign.RoleFor(BeatSlotKind.PlayerExchange, targetPattern.Attacker))})";
                player.tOffset = 0f; // 로드 뒤 PlaceExchangeActor가 잡는다
                player.kind = BeatSlotKind.PlayerExchange;
                break;

            case PlayerSlotKind.Combo:
                player.isExchange = false;
                player.isCombo = true;
                player.comboNode = playerSlotIndex;
                player.slotPath = $"comboVariants.Array.data[{playerSlotIndex}].clip";
                player.label = $"플레이어 — 콤보 [노드 {playerSlotIndex}] (키 {targetPattern.AllData[playerSlotIndex].index + 1})";
                player.tOffset = 0f; // 로드 뒤 PlaceComboPair가 잡는다
                player.kind = BeatSlotKind.PlayerAttack;
                break;

            case PlayerSlotKind.MashHit:
                // ⚠ 연타 타격은 정렬 대상이 아니지만 ImpactTime은 '재생 시작점'으로 살아 있다.
                //    그래서 일반 슬롯과 똑같이 다룬다(저장도 하고 t=0 앵커로도 쓴다) — isExchange가 아니다.
                player.isExchange = false;
                player.slotPath = $"mashStrikes.Array.data[{playerSlotIndex}].playerClip";
                player.label = $"플레이어 — 연타 타격 [{playerSlotIndex}] / {MashClipCount}개";
                player.tOffset = 0f;
                player.kind = BeatSlotKind.MashPlayer;
                break;

            default:
                player.isExchange = false;
                player.slotPath = anchorPath;
                player.label = targetPattern.IsMash
                    ? $"플레이어 — {anchorPath} (마무리 일격)"
                    : $"플레이어 — {anchorPath} (정렬 앵커)";
                player.tOffset = 0f;
                player.kind = enemyIsAttacker ? BeatSlotKind.PlayerParry : BeatSlotKind.PlayerAttack;
                break;
        }

        enemy.slotPath = enemyIsAttacker ? "enemyAttack" : "enemyDeath";
        enemy.kind = enemyIsAttacker ? BeatSlotKind.EnemyAttack : BeatSlotKind.EnemyDeath;
        enemy.label = enemyIsAttacker ? "적 — enemyAttack" : "적 — enemyDeath (사망)";

        if (playerSlotKind == PlayerSlotKind.Combo)
        {
            // 콤보 노드를 고르면 그 노드의 적 맞는 동작이 짝으로 열린다(연타 타격과 같은 관용구).
            feint.isExchange = false;
            feint.isCombo = true;
            feint.comboNode = playerSlotIndex;
            feint.slotPath = $"comboVariants.Array.data[{playerSlotIndex}].enemyClip";
            feint.label = $"적 — 콤보 맞는 동작 [노드 {playerSlotIndex}]{(playerSlotIndex == ComboCount - 1 ? " (처치면 사망 클립)" : "")} — 비면 키 세트 기본 반응";
            feint.kind = BeatSlotKind.EnemyHit;
        }
        else if (playerSlotKind == PlayerSlotKind.MashHit)
        {
            // 연타 타격을 고르면 <b>그 쌍의 적 리액션</b>이 자동으로 같이 열린다 —
            // 둘은 짝이고, 짝을 나란히 보는 것이 이 슬롯 저작의 전부다(보조 슬롯 팝업을 덮는다).
            feint.slotPath = $"mashStrikes.Array.data[{playerSlotIndex}].enemyReaction";
            feint.label = $"적 — 연타 리액션 [{playerSlotIndex}] (이 타격의 짝)";
            feint.kind = BeatSlotKind.MashEnemy;
        }
        else
        {
            // 견제는 Attacker.Player 전용이다 — 적이 공격자면 그 구간을 enemyAttack이 채운다.
            // 피격·패링은 역할과 무관하게 열어 둔다(적이 공격자여도 막힐 수는 있다).
            // 견제·상호 공격은 Attacker.Player 전용이다 — 적이 공격자면 그 구간을 위의 enemy 배우가
            // 이미 enemyAttack으로 열고 있어, 여기서 또 열면 같은 슬롯이 화면에 둘 뜬다.
            bool auxIsEngage = enemyAuxSlot == EnemyAuxSlot.Feint || enemyAuxSlot == EnemyAuxSlot.Attack;
            feint.isExchange = false;
            feint.slotPath = enemyIsAttacker && auxIsEngage ? null : AuxSlotPath(enemyAuxSlot);
            feint.label = AuxSlotLabel(enemyAuxSlot);
            feint.kind = enemyAuxSlot switch
            {
                EnemyAuxSlot.Attack => BeatSlotKind.EnemyAttack,
                EnemyAuxSlot.Hit => BeatSlotKind.EnemyHit,
                EnemyAuxSlot.Parry => BeatSlotKind.EnemyParry,
                EnemyAuxSlot.Exchange => BeatSlotKind.EnemyExchange,
                _ => BeatSlotKind.Feint
            };

            if (enemyAuxSlot == EnemyAuxSlot.Exchange)
            {
                int count = ExchangeCount;
                enemyExchangeIndex = Mathf.Clamp(enemyExchangeIndex, 0, Mathf.Max(count - 1, 0));
                feint.isExchange = count > 0;
                feint.exchangeNode = enemyExchangeIndex;
                feint.slotPath = count > 0 ? $"enemyExchangeClips.Array.data[{enemyExchangeIndex}]" : null;
                feint.label = $"적 — 합 [노드 {enemyExchangeIndex}] (속성: " +
                              $"{BeatClipAssign.RoleLabel(BeatClipAssign.RoleFor(BeatSlotKind.EnemyExchange, targetPattern.Attacker))})";
            }
        }

        var so = new SerializedObject(targetPattern);
        LoadActor(so, player);
        LoadActor(so, enemy);
        LoadActor(so, feint);

        player.playRate = feint.playRate = enemy.playRate = 1f;
        if (player.isExchange) PlaceExchangeActor(player);
        if (feint.isExchange) PlaceExchangeActor(feint);
        RebuildTimelineViews();
        PlaceEditedCombo();

        duelDistanceOffset = so.FindProperty("duelDistanceOffset")?.floatValue ?? 0f;
        nodeCurves.Clear();
        var nodeCurvesProp = so.FindProperty("nodeDuelCurves");
        for (int i = 0; nodeCurvesProp != null && i < nodeCurvesProp.arraySize; i++)
        {
            var element = nodeCurvesProp.GetArrayElementAtIndex(i);
            nodeCurves.Add(new NodeDuelCurve
            {
                distance = element.FindPropertyRelative("distance")?.animationCurveValue ?? new AnimationCurve(),
                height = element.FindPropertyRelative("height")?.animationCurveValue ?? new AnimationCurve()
            });
        }

        engageOffsets.Clear();
        var offsetsProp = so.FindProperty("engageOffsets");
        if (offsetsProp != null)
        {
            for (int i = 0; i < offsetsProp.arraySize; i++)
                engageOffsets.Add(offsetsProp.GetArrayElementAtIndex(i).vector2Value);
        }
        PullDuelBaseFromScene();
        t = 0f;
    }

    private static void LoadActor(SerializedObject so, Actor actor)
    {
        if (actor.slotPath == null)
        {
            actor.clip = null;
            actor.clipStart = actor.clipImpact = actor.clipEnd = 0f;
            actor.beats = 0f;
            actor.libraryEntryId = null;
            return;
        }

        actor.beats = so.FindProperty($"{actor.slotPath}.beats")?.floatValue ?? 0f;
        actor.libraryEntryId = so.FindProperty($"{actor.slotPath}.libraryEntryId")?.stringValue;

        actor.clip = so.FindProperty($"{actor.slotPath}.clip")?.objectReferenceValue as AnimationClip;
        actor.clipStart = so.FindProperty($"{actor.slotPath}.startOffset")?.floatValue ?? 0f;
        actor.speed = Mathf.Max(so.FindProperty($"{actor.slotPath}.speed")?.floatValue ?? 1f, 0.01f);

        // duration 0 이하 = "클립 끝까지"(ClipAlignment.ResolvedDuration과 같은 규약).
        float duration = so.FindProperty($"{actor.slotPath}.duration")?.floatValue ?? 0f;
        actor.clipEnd = duration > 0f
            ? actor.clipStart + duration
            : (actor.clip != null ? actor.clip.length : actor.clipStart);

        // 미오서링(0 이하)이면 런타임 폴백과 같게 트림 끝에 세운다.
        float impact = so.FindProperty($"{actor.slotPath}.impactTime")?.floatValue ?? 0f;
        // 콤보(키 베기)는 반대로 트림 시작이 폴백이다(KeySlashPlayback).
        actor.clipImpact = impact > 0f ? impact : (actor.isCombo ? actor.clipStart : actor.clipEnd);

        actor.extraImpacts.Clear();
        var extras = so.FindProperty($"{actor.slotPath}.extraImpactTimes");
        if (extras != null && extras.isArray)
        {
            for (int i = 0; i < extras.arraySize; i++)
                actor.extraImpacts.Add(extras.GetArrayElementAtIndex(i).floatValue);
        }
    }

    // ─────────────────────────── 프리뷰 ───────────────────────────

    private void DrawPreview()
    {
        Rect rect = GUILayoutUtility.GetRect(10f, PreviewHeight, GUILayout.ExpandWidth(true));

        if (player.prefab == null && enemy.prefab == null)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f));
            EditorGUI.LabelField(rect, "프리팹을 지정하면 두 배우가 표시됩니다.", EditorStyles.centeredGreyMiniLabel);
            return;
        }

        HandlePreviewInput(rect);
        if (Event.current.type != EventType.Repaint) return;

        previewUtil ??= new PreviewRenderUtility();

        PlaceActors();
        EnsureInstance(player);
        EnsureInstance(enemy);
        EnsureMirrors();
        PoseActor(player, ActivePlayerActor());
        PoseActor(enemy, ActiveEnemyActor()); // 리그는 적 하나, 모션만 시간으로 갈린다
        PoseMirrors();
        MeasureBladeGaps();

        previewUtil.BeginPreview(rect, GUIStyle.none);
        SetupCameraAndLights();
        previewUtil.Render(true);
        GUI.DrawTexture(rect, previewUtil.EndPreview(), ScaleMode.StretchToFill, false);
    }

    /// <summary>
    /// 지금 <c>t</c>에서 적을 포즈시킬 배우. <b>런타임의 한 줄 진행을 그대로 옮긴 것이다</b> —
    /// 처치 확정(<see cref="HandoffLead"/>)까지는 견제가, 그 뒤로는 사망이 애니메이터를 점유한다.
    ///
    /// <para>같은 프리팹 인스턴스를 시간으로 나눠 쓰므로 <b>이음매가 화면에 그대로 드러난다</b> —
    /// 견제 끝 포즈와 사망 시작 포즈가 튀면 여기서 보인다. 배우를 둘로 세우면 그 판단을 할 수 없다.</para>
    ///
    /// <para>한쪽 클립이 없으면 나머지 하나가 전 구간을 맡는다.</para>
    /// </summary>
    private Actor ActiveEnemyActor()
    {
        // 콤보 — 노드마다 그 노드의 맞는 동작(마지막 노드의 것이 처치면 사망 클립이다, D2). 시작 전에는 사망 슬롯 첫 포즈.
        if (IsComboTarget) return ComboAt(comboEnemyViews, feint) ?? enemy;

        // 합 구간 — 적 결정타(방어 패턴의 enemyAttack 시작 / 공격 패턴의 처치 확정)가 오기 전까지 그 노드의 적 합.
        if (playerSlotKind != PlayerSlotKind.MashHit && targetPattern != null)
        {
            float finalStart = targetPattern.Attacker == EnemySpace.Attacker.Enemy ? StartT(enemy) : -HandoffLead;
            if (!(enemy.HasClip && t >= finalStart))
            {
                var exchange = ExchangeAt(EnemyExchangeAt);
                if (exchange != null) return exchange;
            }
        }

        if (!feint.HasClip) return enemy;
        if (!enemy.HasClip) return feint;

        // 합은 그 노드 자리부터 재생된다 — 그 전에는 앞 구간(견제)이 없으니 사망 클립의 첫 포즈로 서 있는다.
        if (feint.isExchange)
            return t >= NodeRelTime(feint.exchangeNode) && t < -HandoffLead ? feint : enemy;

        return t < -HandoffLead ? feint : enemy;
    }

    /// <summary>이 배우가 지금 화면의 적을 맡고 있는가(배우 블록 강조용).</summary>
    private bool IsActiveEnemy(Actor actor) => ReferenceEquals(ActiveEnemyActor(), actor);

    /// <summary>
    /// 적은 임팩트 시점 자리에 <b>고정</b>하고 <b>플레이어가 움직인다</b> — 런타임과 같은 모델이다
    /// (적 고정 · 플레이어가 축 위에서 간격을 그림). <c>t = 0</c>에서 플레이어가 원점이라 기존 구도가 그대로다.
    ///
    /// <para>간격이 음수인 구간에서는 플레이어가 적을 지나쳐 뒤로 나간다 — 화면이 런타임과 같아지고
    /// 칼날 경로도 실제 궤적이 된다. 회전은 건드리지 않는다(지나쳐도 등을 돌리지 않는 규칙과 같다).</para>
    /// </summary>
    private void PlaceActors()
    {
        float impactGap = DuelDistance;

        // 원점 = 임팩트 시점의 플레이어 위치. EngageSlots의 기준점 정의가 그것이라 프리뷰 좌표가 그대로 맞는다.
        player.placement = Vector3.forward * (impactGap - GapAt(t)) + Vector3.up * HeightAt(t);
        player.facing = Quaternion.identity;

        // 적 0번은 저작 상태를 가진 배우가 맡고, 나머지는 프리뷰 전용 몸(미러)이 맡는다.
        enemy.placement = SlotOf(0, impactGap);
        enemy.facing = FacingAt(enemy.placement);
    }

    /// <summary>
    /// 적 <paramref name="index"/>의 프리뷰 자리. <b>런타임과 같은 함수를 부른다</b>
    /// (<see cref="EngageSlots.Resolve"/>) — 식이 두 곳에 적히면 프리뷰와 게임이 조용히 갈라진다.
    /// </summary>
    private Vector3 SlotOf(int index, float fallbackGap) =>
        EngageSlots.Resolve(engageOffsets, index, Vector3.zero, Vector3.forward, fallbackGap);

    /// <summary>그 자리에서 플레이어(원점)를 바라보는 회전. 배치가 부채꼴이면 적마다 각도가 다르다.</summary>
    private static Quaternion FacingAt(Vector3 slot)
    {
        Vector3 toPlayer = -slot;
        toPlayer.y = 0f;

        return toPlayer.sqrMagnitude < 1e-6f
            ? Quaternion.Euler(0f, 180f, 0f)
            : Quaternion.LookRotation(toPlayer);
    }

    private void EnsureInstance(Actor actor)
    {
        if (actor.prefab == null) { DestroyInstance(actor); return; }
        if (actor.instance != null && actor.cachedPrefab == actor.prefab) return;

        DestroyInstance(actor);

        actor.instance = Instantiate(actor.prefab);
        actor.instance.hideFlags = HideFlags.HideAndDontSave;
        previewUtil.AddSingleGO(actor.instance);
        actor.cachedPrefab = actor.prefab;
    }

    /// <summary>
    /// 적 2..N의 프리뷰 몸을 인원에 맞춘다. <b>저작 상태를 늘리지 않는다</b> —
    /// 클립은 전원이 공유하므로(A안) 필요한 것은 몸뿐이다.
    ///
    /// <para>⚠ 한때 이 창은 <b>배우를 둘로 그리지 않겠다</b>고 적어 두었다. 그 근거는 "적 한 명의 다른 시각 구간을
    /// 시간으로 나눠 쓴다"였고 <b>인원이 1일 때는 여전히 참이다</b> — 미러는 그 한 줄 진행을 <b>그대로 복제</b>할 뿐
    /// 새 구간을 만들지 않는다. 여럿이 서 있는 것이 이제 맞는 그림이다(docs/PatternMultiTarget).</para>
    /// </summary>
    private void EnsureMirrors()
    {
        int want = enemy.prefab == null ? 0 : EngagedCount - 1;

        while (enemyMirrors.Count > want)
        {
            int last = enemyMirrors.Count - 1;
            if (enemyMirrors[last] != null) DestroyImmediate(enemyMirrors[last]);
            enemyMirrors.RemoveAt(last);
        }

        // 프리팹이 바뀌면 통째로 다시 만든다 — 미러는 상태가 없어 비교할 것이 프리팹뿐이다.
        for (int i = 0; i < enemyMirrors.Count; i++)
        {
            if (enemyMirrors[i] != null) continue;

            enemyMirrors[i] = Instantiate(enemy.prefab);
            enemyMirrors[i].hideFlags = HideFlags.HideAndDontSave;
            previewUtil.AddSingleGO(enemyMirrors[i]);
        }

        while (enemyMirrors.Count < want)
        {
            var go = Instantiate(enemy.prefab);
            go.hideFlags = HideFlags.HideAndDontSave;
            previewUtil.AddSingleGO(go);
            enemyMirrors.Add(go);
        }
    }

    /// <summary>미러를 각자 자리에 세운다. 포즈는 <see cref="ActiveEnemyActor"/>의 것을 그대로 쓴다.</summary>
    private void PoseMirrors()
    {
        var motion = ActiveEnemyActor();
        float impactGap = DuelDistance;

        for (int i = 0; i < enemyMirrors.Count; i++)
        {
            var go = enemyMirrors[i];
            if (go == null) continue;

            Vector3 slot = SlotOf(i + 1, impactGap);
            PoseBody(go, motion, slot, FacingAt(slot));
        }
    }

    private void DestroyMirrors()
    {
        foreach (var go in enemyMirrors)
            if (go != null) DestroyImmediate(go);

        enemyMirrors.Clear();
    }

    private static void DestroyInstance(Actor actor)
    {
        if (actor.instance != null) DestroyImmediate(actor.instance);
        actor.instance = null;
        actor.cachedPrefab = null;
    }

    /// <summary>
    /// 배우를 지금 <c>t</c>의 포즈로 세운다.
    ///
    /// <para><b>배치를 샘플링 전에 하면 안 된다.</b> <see cref="AnimationClip.SampleAnimation"/>은
    /// 루트 트랜스폼을 클립 값으로 <b>덮어쓴다</b> — 배치를 먼저 하면 회전이 날아가
    /// 두 배우가 모두 클립이 정한 방향을 보게 되고, 적이 등을 돌린 것처럼 보인다.</para>
    ///
    /// <para>그래서 <b>중립(원점·무회전)에서 샘플링한 뒤 배치를 그 위에 합성</b>한다.
    /// 클립이 루트 커브를 갖든 안 갖든 같은 식으로 동작한다.</para>
    /// </summary>
    /// <param name="rig">인스턴스와 배치를 가진 배우(화면에 서 있는 몸).</param>
    /// <param name="motion">지금 이 몸이 재생할 클립을 가진 배우. 적은 시간에 따라 견제/사망으로 갈린다.</param>
    private void PoseActor(Actor rig, Actor motion)
    {
        if (rig.instance == null) return;

        PoseBody(rig.instance, motion, rig.placement, rig.facing);
    }

    /// <summary>
    /// 몸 하나를 지금 <c>t</c>의 포즈로 세운다. <b>배우와 미러가 같은 경로를 쓴다</b> —
    /// 포즈 규칙(중립 샘플링 → 배치 합성)이 두 곳에 적히면 미러만 어긋난다.
    /// </summary>
    private void PoseBody(GameObject body, Actor motion, Vector3 placement, Quaternion facing)
    {
        var tr = body.transform;

        // 중립에서 샘플링 — 이래야 나온 값이 순수한 루트 모션이 된다.
        tr.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        if (motion.HasClip) motion.clip.SampleAnimation(body, motion.SampleTime(t));

        Quaternion rootRotation = tr.localRotation;
        Vector3 rootOffset = tr.localPosition;

        // 루트 모션이 배우를 밀어내면 두 배우의 거리가 프레임마다 변해 배치 확인이 무의미해진다.
        // 위치만 잠그고 회전은 살린다 — 방향 전환은 봐야 한다.
        Vector3 position = placement + (lockRootPosition ? Vector3.zero : facing * rootOffset);
        tr.SetPositionAndRotation(position, facing * rootRotation);
    }

    private void HandlePreviewInput(Rect rect)
    {
        Event e = Event.current;
        if (!rect.Contains(e.mousePosition)) return;

        if (e.type == EventType.MouseDrag && e.button == 0)
        {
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

    private void SetupCameraAndLights()
    {
        // 두 배우를 합친 bounds로 잡는다 — 한쪽만 보면 상대가 화면 밖으로 잘린다.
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
        Bounds result = new Bounds(Vector3.forward * (DuelDistance * 0.5f), Vector3.one);

        foreach (var actor in new[] { player, enemy })
        {
            if (actor.instance == null) continue;

            foreach (var r in actor.instance.GetComponentsInChildren<Renderer>())
            {
                if (!any) { result = r.bounds; any = true; }
                else result.Encapsulate(r.bounds);
            }
        }

        return result;
    }

    // ─────────────────────────── 판단 보조 ───────────────────────────

    /// <summary>
    /// 칼날과 적 사이의 최단거리. <b>t=0에서 음수(관통)여야 벤 것이다</b> —
    /// 각도를 눈으로 보는 것보다 이 숫자 하나가 확실하다.
    /// </summary>
    /// <summary>
    /// 칼–적 간격을 <b>적마다</b> 잰다. <see cref="bladeGap"/>에는 <b>가장 먼 값</b>이 들어간다 —
    /// "칼 한 번이 셋에 다 닿는가"의 답은 <b>가장 안 닿는 적</b>이 정하기 때문이다.
    /// </summary>
    private void MeasureBladeGaps()
    {
        mirrorGaps.Clear();
        bladeGap = float.NaN;

        if (player.instance == null || enemy.instance == null) return;

        Transform weapon = FindDeep(player.instance.transform, WeaponBoneName);
        var bladeRenderer = weapon != null ? weapon.GetComponentInChildren<Renderer>() : null;
        if (bladeRenderer == null) return;

        float worst = float.NegativeInfinity;

        AddGap(bladeRenderer, enemy.instance, ref worst);
        foreach (var mirror in enemyMirrors) AddGap(bladeRenderer, mirror, ref worst);

        if (mirrorGaps.Count > 0) bladeGap = worst;
    }

    private void AddGap(Renderer bladeRenderer, GameObject body, ref float worst)
    {
        if (body == null) { mirrorGaps.Add(float.NaN); return; }

        var renderers = body.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { mirrorGaps.Add(float.NaN); return; }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        float gap = BoundsGap(bladeRenderer.bounds, bounds);
        mirrorGaps.Add(gap);
        worst = Mathf.Max(worst, gap);
    }

    /// <summary>AABB 두 개의 간격. 겹치면 음수(가장 얕은 축의 침투 깊이).</summary>
    private static float BoundsGap(Bounds a, Bounds b)
    {
        Vector3 gap = new Vector3(
            Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x),
            Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y),
            Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));

        // 세 축이 전부 음수면 겹친 것 — 가장 0에 가까운 값이 침투 깊이다.
        if (gap.x < 0f && gap.y < 0f && gap.z < 0f)
            return Mathf.Max(gap.x, Mathf.Max(gap.y, gap.z));

        Vector3 positive = new Vector3(Mathf.Max(gap.x, 0f), Mathf.Max(gap.y, 0f), Mathf.Max(gap.z, 0f));
        return positive.magnitude;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    private void DrawReadouts()
    {
        bool atImpact = Mathf.Abs(t) < 1e-3f;

        string gapText = float.IsNaN(bladeGap)
            ? "칼–적 거리 —  (칼 본 또는 적 프리팹 없음)"
            : bladeGap < 0f
                ? $"칼–적 거리  {bladeGap:0.000}m  ▶ 관통 (베고 있음)"
                : $"칼–적 거리  {bladeGap:0.000}m  ▶ 떨어짐 (안 닿음)";

        var style = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        Color prev = GUI.backgroundColor;
        GUI.backgroundColor = atImpact
            ? (bladeGap < 0f ? new Color(0.3f, 0.85f, 0.4f) : new Color(0.95f, 0.6f, 0.3f))
            : new Color(0.5f, 0.5f, 0.5f);

        // 추가 칼질 위에 서 있으면 임팩트와 구분되는 배지를 낸다 — 둘 다 '칼이 지나가는 순간'이지만
        // 절단이 붙는 것은 IMPACT 하나뿐이라 눈으로 갈려야 한다.
        int extraHit = ExtraMarkAt(player, t);
        if (!atImpact && extraHit >= 0)
        {
            GUI.backgroundColor = new Color(0.45f, 0.65f, 0.95f);
            GUILayout.Box($"◆ {extraHit + 1}타 (히트스톱)   {gapText}", style, GUILayout.Height(22f));
        }
        else
        {
            GUILayout.Box(atImpact ? $"✦ IMPACT   {gapText}" : gapText, style, GUILayout.Height(22f));
        }
        GUI.backgroundColor = prev;
    }

    // ─────────────────────────── 시간축 ───────────────────────────

    /// <summary>
    /// 세 클립을 모두 담는 스크럽 범위. 견제는 임팩트 앞쪽으로만 뻗으므로 보통 <c>min</c>을 늘린다 —
    /// 범위에서 빠지면 <b>견제 구간을 스크럽할 수가 없다</b>.
    /// </summary>
    private (float min, float max) ScrubRange()
    {
        var (min, max) = DuetTimeline.Range(
            player.clipStart, player.clipImpact, player.clipEnd, player.speed,
            enemy.clipStart, enemy.clipImpact, enemy.clipEnd, enemy.speed);

        // 합 원소는 임팩트보다 한참 앞에 산다 — 범위에서 빠지면 그 구간을 스크럽할 수가 없다.
        if (player.HasClip && !Mathf.Approximately(player.tOffset, 0f))
        {
            min = Mathf.Min(min, player.tOffset - DuetTimeline.LeadOf(player.clipStart, player.clipImpact, player.EffectiveSpeed));
            max = Mathf.Max(max, player.tOffset);
        }

        // 편집 중인 칸의 꼬리도 담는다 — 앞 노드를 고르면 그 클립 끝이 범위 밖으로 잘렸다.
        if (player.HasClip && !Mathf.Approximately(player.tOffset, 0f))
            max = Mathf.Max(max, player.tOffset + DuetTimeline.TailOf(player.clipImpact, player.clipEnd, player.EffectiveSpeed));

        // 결정타를 보고 있어도 첫 노드부터 훑을 수 있어야 한다(합이 이어지는지가 저작의 판단점이다).
        if (ExchangeCount > 0 || IsComboTarget) min = Mathf.Min(min, NodeRelTime(0));

        // 콤보는 노드마다 짝이 따로 놓인다 — 편집 중이 아닌 노드의 클립도 범위에 넣어야 긴 패턴의 뒤쪽이 안 잘린다.
        for (int i = 0; i < comboPlayerViews.Count; i++) ExtendRange(comboPlayerViews[i], ref min, ref max);
        for (int i = 0; i < comboEnemyViews.Count; i++) ExtendRange(comboEnemyViews[i], ref min, ref max);

        if (feint.HasClip)
        {
            min = Mathf.Min(min, feint.tOffset - DuetTimeline.LeadOf(feint.clipStart, feint.clipImpact, feint.EffectiveSpeed));
            max = Mathf.Max(max, feint.tOffset + DuetTimeline.TailOf(feint.clipImpact, feint.clipEnd, feint.EffectiveSpeed));
        }

        // 거리 커브는 트림 끝보다 뒤까지 뻗을 수 있다(지나쳐 나가는 구간은 임팩트 '이후'다).
        // 범위에 안 넣으면 정작 그 연출을 스크럽할 수 없다 — 클립은 트림이 끝나도 계속 재생되므로
        // 런타임에는 그 구간이 실제로 존재한다.
        if (HasCurve || HasHeightCurve)
        {
            var ends = NodeEndRel();
            if (HasCurve) min = Mathf.Min(min, DuelGap.StartTime(nodeCurves, ends));
            max = Mathf.Max(max, DuelGap.EndTime(nodeCurves, ends));
        }

        return (min, max);
    }

    private static void ExtendRange(Actor a, ref float min, ref float max)
    {
        if (a == null || !a.HasClip) return;
        min = Mathf.Min(min, a.tOffset - DuetTimeline.LeadOf(a.clipStart, a.clipImpact, a.EffectiveSpeed));
        max = Mathf.Max(max, a.tOffset + DuetTimeline.TailOf(a.clipImpact, a.clipEnd, a.EffectiveSpeed));
    }

    /// <summary>t가 속한 노드 — 그 노드 입력 시각을 지난 마지막 노드. 첫 노드 전이면 −1.</summary>
    private int NodeAtTime(float time)
    {
        int count = targetPattern != null ? targetPattern.AllData.Count : 0;
        for (int i = count - 1; i >= 0; i--)
            if (time >= NodeRelTime(i)) return i;
        return -1;
    }

    /// <summary>슬라이더 위 한 줄 — 노드마다 번호를 그 자리에 찍고, 지금 t가 속한 노드를 강조한다.</summary>
    private void DrawNodeLabels(float min, float max)
    {
        int count = targetPattern != null ? targetPattern.AllData.Count : 0;
        Rect row = GUILayoutUtility.GetRect(10f, 16f, GUILayout.ExpandWidth(true));
        if (count == 0 || max - min <= 0f) return;

        int current = NodeAtTime(t);
        var style = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        for (int i = 0; i < count; i++)
        {
            float t01 = Mathf.InverseLerp(min, max, NodeRelTime(i));
            float x = Mathf.Lerp(row.x + 4f, row.xMax - 4f, t01);
            bool on = i == current;
            style.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = on ? new Color(1f, 0.85f, 0.2f) : new Color(0.75f, 0.75f, 0.75f);
            GUI.Label(new Rect(x - 14f, row.y, 28f, row.height), i.ToString(), style);
        }
    }

    private void DrawTimeline()
    {
        var (min, max) = ScrubRange();
        float frameRate = player.HasClip && player.clip.frameRate > 0f ? player.clip.frameRate : 30f;

        using (new EditorGUILayout.HorizontalScope())
        {
            isPlaying = GUILayout.Toggle(isPlaying, isPlaying ? "❚❚ Pause" : "▶ Play", "Button", GUILayout.Width(80f));

            if (GUILayout.Button("◀ Frame", GUILayout.Width(70f))) { isPlaying = false; t = Mathf.Max(t - 1f / frameRate, min); }
            if (GUILayout.Button("Frame ▶", GUILayout.Width(70f))) { isPlaying = false; t = Mathf.Min(t + 1f / frameRate, max); }
            if (GUILayout.Button("t = 0", GUILayout.Width(50f))) { isPlaying = false; t = 0f; }

            GUILayout.FlexibleSpace();
            int node = NodeAtTime(t);
            int nodeCount = targetPattern.AllData.Count;
            string nodeText = node < 0 ? $"첫 노드 전 / {nodeCount}" : $"노드 {node} / {nodeCount}";
            // 폭을 고정하지 않는다 — 창이 좁을 때 고정 폭 라벨이 버튼과 함께 오른쪽 밖으로 밀려 잘렸다.
            GUILayout.Label($"{nodeText}   t = {t:+0.000;-0.000;0.000}s  ({frameRate:0}fps)", EditorStyles.boldLabel);
        }

        DrawNodeLabels(min, max);
        Rect sliderRect = GUILayoutUtility.GetRect(10f, 22f, GUILayout.ExpandWidth(true));
        DrawTimelineMarkers(sliderRect, min, max);

        float newT = GUI.HorizontalSlider(sliderRect, t, min, max);
        if (!Mathf.Approximately(newT, t))
        {
            t = newT;
            isPlaying = false;
            Repaint();
        }
    }

    private void DrawTimelineMarkers(Rect rect, float min, float max)
    {
        if (max - min <= 0f) return;

        DrawActorMarkers(rect, min, max, player, new Color(0.3f, 0.85f, 0.4f), new Color(0.95f, 0.4f, 0.4f));
        DrawActorMarkers(rect, min, max, enemy, new Color(0.4f, 0.7f, 0.95f), new Color(0.9f, 0.5f, 0.9f));
        DrawActorMarkers(rect, min, max, feint, new Color(0.85f, 0.8f, 0.35f), new Color(0.85f, 0.65f, 0.2f));

        // 노드 자리 — 합이 시작하는 지점. 플레이어 합과 적 합이 같은 자리에 위아래로 붙는다.
        for (int i = 0; i < ExchangeCount + (ExchangeCount > 0 ? 1 : 0); i++)
            DrawMarker(rect, Mathf.InverseLerp(min, max, NodeRelTime(i)), new Color(1f, 1f, 1f, 0.35f), 1f);

        // 콤보 — 노드 자리(입력 순간)와 그 노드의 칼이 닿는 순간(청록).
        for (int i = 0; i < comboPlayerViews.Count; i++)
        {
            var a = player.isCombo && player.comboNode == i ? player : comboPlayerViews[i];
            DrawMarker(rect, Mathf.InverseLerp(min, max, NodeRelTime(i)), new Color(1f, 1f, 1f, 0.35f), 1f);
            if (a.HasClip) DrawMarker(rect, Mathf.InverseLerp(min, max, a.tOffset), new Color(0.3f, 0.9f, 0.95f), 2f);
        }

        // 처치 확정 — 견제가 사망으로 넘어가는 지점. 여기가 이어지는지가 저작의 판단점이다.
        if (feint.HasClip && enemy.HasClip)
            DrawMarker(rect, Mathf.InverseLerp(min, max, -HandoffLead), new Color(0.95f, 0.95f, 0.95f), 2f);

        // t=0 — 두 임팩트가 만나는 지점. 가장 굵게.
        DrawMarker(rect, Mathf.InverseLerp(min, max, 0f), new Color(1f, 0.9f, 0.2f), 3f);
    }

    private static void DrawActorMarkers(Rect rect, float min, float max, Actor actor, Color startColor, Color endColor)
    {
        if (!actor.HasClip) return;

        float startT = DuetTimeline.RelativeOf(actor.clipImpact, actor.EffectiveSpeed, actor.clipStart) + actor.tOffset;
        float endT = DuetTimeline.RelativeOf(actor.clipImpact, actor.EffectiveSpeed, actor.clipEnd) + actor.tOffset;

        DrawMarker(rect, Mathf.InverseLerp(min, max, startT), startColor, 2f);
        DrawMarker(rect, Mathf.InverseLerp(min, max, endT), endColor, 2f);
    }

    private static void DrawMarker(Rect rect, float t01, Color color, float width)
    {
        if (t01 < 0f || t01 > 1f) return;
        float x = Mathf.Lerp(rect.x + 4f, rect.xMax - 4f, t01);
        EditorGUI.DrawRect(new Rect(x - width * 0.5f, rect.y, width, rect.height), color);
    }

    // ─────────────────────────── 배우 블록 ───────────────────────────

    private void DrawActorBlock(Actor actor)
    {
        EditorGUILayout.Space();
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        // 적 배우가 둘이라 지금 화면에 보이는 쪽을 표시한다 — 안 그러면 어느 클립을 만지는지 헷갈린다.
        bool isEnemySlot = ReferenceEquals(actor, enemy) || ReferenceEquals(actor, feint);
        string prefix = isEnemySlot && feint.HasClip && enemy.HasClip && IsActiveEnemy(actor) ? "▶ " : "";
        EditorGUILayout.LabelField(prefix + actor.label, EditorStyles.boldLabel);
        if (IsComboTarget && (ReferenceEquals(actor, player) || actor.isCombo)) DrawComboNodeBar();

        // 콤보는 마지막이 아닌 노드의 플레이어 칸만 — 박이 그 노드의 창(min(박, 다음 노트))을 정한다(docs/ComboNodeTiming D2).
        // 마지막 노드는 시작점을 임팩트에서 역산하므로 박이 앞쪽 길이를 안 정한다.
        bool comboBeats = actor.isCombo && ReferenceEquals(actor, player) && actor.comboNode < ComboCount - 1;
        bool usesBeats = actor.isExchange || actor.slotPath == "enemyFeint" || comboBeats;

        // 클립은 직접 꽂지 않고 Beat Clip 데이터(클립 + Start/Impact/End)를 고른다 — 노드마다 마크를 다시 찍는
        // 반복을 없애는 것이 목적이다. 클립 칸은 보여 주기만 한다(새 클립은 Beat Clip Tool에 넣는다).
        DrawLibraryRow(actor);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("Clip", actor.clip, typeof(AnimationClip), false);

        if (!actor.HasClip)
        {
            EditorGUILayout.HelpBox("클립이 비어 있습니다. 이 배우는 바인드 포즈로 서 있습니다.", MessageType.None);
            EditorGUILayout.EndVertical();
            return;
        }

        var marks = new ClipMarkEditor.Marks(actor.clipStart, actor.clipImpact, actor.clipEnd);
        ClipMarkEditor.DrawButtons(ref marks, CurrentClipTime(actor), onImpact: () => MarkImpact(actor));
        actor.clipStart = marks.Start;
        actor.clipEnd = marks.End;   // Impact는 MarkImpact가 actor에 직접 쓴다(정렬 슬롯의 추가 처리 포함)

        // 입력 필드는 클립 시간이다 — 에셋에 들어갈 숫자를 그대로 보여 인스펙터와 눈으로 대조할 수 있게.
        actor.clipStart = Mathf.Max(EditorGUILayout.FloatField("Start (clip s)", actor.clipStart), 0f);

        // 합의 Impact는 정렬 앵커가 아니라 '늦은 입력을 따라잡는 기준'이다 — 예정 시각에 시작했을 때 칼이 닿는 순간에
        // 늦은 입력도 닿도록 그때까지 배속을 올린다(ExchangePlayback).
        actor.clipImpact = Mathf.Max(EditorGUILayout.FloatField("Impact (clip s)", actor.clipImpact), 0f);

        actor.clipEnd = EditorGUILayout.FloatField("End (clip s)", actor.clipEnd);

        // 저작 배속 — 런타임 배속의 바닥이다(박·다음 노트가 더 올릴 수는 있어도 내리지는 않는다).
        actor.speed = Mathf.Max(EditorGUILayout.FloatField(
            new GUIContent("Speed", "저작 배속. 런타임은 이보다 느려지지 않는다(박·다음 노트가 더 올릴 수는 있다).\n" +
                                    "마지막 노드면 impactOffset을 (Impact − Start) ÷ Speed − goodWindow로 맞춰야 앞이 안 잘린다."),
            actor.speed), 0.01f);

        if (usesBeats) DrawBeatsField(actor);
        if (comboBeats)
            EditorGUILayout.LabelField(" ", "0 = 1박. 재생이 노드 간격보다 짧으면 남는 시간은 멈춰 선다.", EditorStyles.miniLabel);

        // 콤보 노드는 클립·마크가 바뀌면 자리(activeFrom·tOffset·배속)를 다시 잡아야 프리뷰가 바로 따라온다 —
        // 합은 아래 PlaceExchangeActor가 매번 하는데 콤보는 로드·BPM 변경 때만 해서 새 클립이 옛 자리에 붙어 있었다.
        if (actor.isCombo) PlaceEditedCombo();

        if (actor.isExchange)
        {
            PlaceExchangeActor(actor);
            EditorGUILayout.LabelField("타임라인 위치",
                $"노드 {actor.exchangeNode} (t = {NodeRelTime(actor.exchangeNode):+0.000;-0.000;0.000}s)에서 시작 · " +
                $"배속 x{actor.playRate:0.00} · 트림 끝 t = {actor.tOffset:+0.000;-0.000;0.000}s");
        }

        EditorGUILayout.LabelField("Duration", $"{actor.Duration:0.000}s   ·   재생 {actor.Duration / Mathf.Max(actor.speed, 0.01f):0.000}s");

        if (actor.Duration <= 0f)
            EditorGUILayout.HelpBox("End가 Start보다 뒤여야 합니다 (Duration > 0).", MessageType.Warning);
        if (actor.clipImpact < actor.clipStart || actor.clipImpact > actor.clipEnd)
            EditorGUILayout.HelpBox("Impact가 Start~End 밖입니다. 저장 시 구간 안으로 클램프됩니다.", MessageType.Warning);

        if (!actor.isExchange) DrawExtraImpacts(actor);

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 라이브러리 줄 — 요구 속성으로 걸러 고르기 · 연결 상태 · 라이브러리와 다르면 [동기화] · [연결 끊기].
    /// 고르면 창의 값만 바뀐다(저장은 Apply — 이 창의 다른 편집과 같다).
    /// </summary>
    private void DrawLibraryRow(Actor actor)
    {
        beatLibrary ??= BeatClipAssign.FindLibrary();
        if (beatLibrary == null) return;

        BeatClipRole role = BeatClipAssign.RoleFor(actor.kind, targetPattern.Attacker);

        using (new EditorGUILayout.HorizontalScope())
        {
            var picked = BeatClipAssign.Popup("Beat Clip", beatLibrary, role, actor.libraryEntryId);
            if (picked != null) CopyFromLibrary(actor, picked, keepBeats: false);

            if (actor.IsLinked)
            {
                var entry = beatLibrary.Find(actor.libraryEntryId);

                if (entry == null)
                    GUILayout.Label("라이브러리에 없음", EditorStyles.miniLabel, GUILayout.Width(90f));
                else if (!MatchesEntry(actor, entry) && GUILayout.Button("라이브러리 값으로", GUILayout.Width(110f)))
                    CopyFromLibrary(actor, entry, keepBeats: true);

                if (GUILayout.Button("연결 끊기", GUILayout.Width(70f))) actor.libraryEntryId = null;
            }
        }

        if (actor.IsLinked)
        {
            var entry = beatLibrary.Find(actor.libraryEntryId);
            if (entry == null)
                EditorGUILayout.HelpBox("연결된 원소가 라이브러리에서 삭제됐습니다 — 값은 그대로 재생됩니다. 다른 원소를 고르거나 연결을 끊으세요.", MessageType.Warning);
            else if (!MatchesEntry(actor, entry))
                EditorGUILayout.HelpBox(
                    $"트림이 라이브러리('{entry.DisplayName}')와 다릅니다 — Apply하면 이 트림이 라이브러리 원소에 쓰이고 " +
                    "그 원소에 연결된 다른 패턴·밀림 세트에도 퍼집니다. 되돌리려면 [라이브러리 값으로].",
                    MessageType.Info);
            else if (role != BeatClipRole.Unassigned && !entry.Serves(role))
                EditorGUILayout.HelpBox($"원소 속성({BeatClipAssign.RoleLabel(entry.Role)})이 이 칸의 요구 속성({BeatClipAssign.RoleLabel(role)})과 다릅니다.", MessageType.Warning);
        }
    }

    private static bool MatchesEntry(Actor actor, BeatClipEntry entry)
    {
        var a = entry.Alignment;
        float end = a.Duration > 0f ? a.StartOffset + a.Duration : (a.Clip != null ? a.Clip.length : a.StartOffset);
        float impact = a.ImpactTime > 0f ? a.ImpactTime : end;

        return actor.clip == a.Clip
               && (!actor.UsesImpact || Mathf.Approximately(actor.clipImpact, impact))
               && Mathf.Approximately(actor.clipStart, a.StartOffset)
               && Mathf.Approximately(actor.clipEnd, end)
               && Mathf.Approximately(actor.speed, Mathf.Max(a.RawSpeed, 0.01f));
    }

    private void CopyFromLibrary(Actor actor, BeatClipEntry entry, bool keepBeats)
    {
        var a = entry.Alignment;
        actor.clip = a.Clip;
        actor.clipStart = a.StartOffset;
        actor.clipEnd = a.Duration > 0f ? a.StartOffset + a.Duration : (a.Clip != null ? a.Clip.length : a.StartOffset);
        actor.speed = Mathf.Max(a.RawSpeed, 0.01f);
        actor.libraryEntryId = entry.Id;

        // 결정타·합·연타는 라이브러리의 Impact를 그대로 쓴다. 견제는 Impact를 안 쓴다(트림 끝이 앵커).
        if (actor.UsesImpact)
        {
            actor.clipImpact = a.ImpactTime > 0f ? a.ImpactTime : actor.clipEnd;
        }
        else
        {
            actor.clipImpact = actor.clipEnd;
            actor.extraImpacts.Clear();
        }

        float max = BeatClipAssign.MaxBeatsOf(beatLibrary, a);
        float beats = keepBeats && actor.beats > 0f ? actor.beats : (nodeGapBeats > 0f ? nodeGapBeats : a.Beats);
        actor.beats = max > 0f ? Mathf.Min(beats, max) : 0f;

        // 정렬 슬롯은 배속을 임팩트가 정한다 — 박을 쓰지 않는다(찍혀 있으면 Pattern.OnValidate가 경고한다).
        if (actor.IsAligned) actor.beats = 0f;

        if (actor.isExchange) PlaceExchangeActor(actor);
        Repaint();
    }

    /// <summary>지정 박 — 최대 박(배속 ≥ 1)으로 클램프한다. 0이면 저작 배속 그대로.</summary>
    private void DrawBeatsField(Actor actor)
    {
        float seconds = actor.speed > 0f ? actor.Duration / actor.speed : 0f;
        float max = BeatClip.MaxBeats(seconds, previewBpm, beatLibrary != null ? beatLibrary.BeatStep : BeatClip.DefaultStep);

        using (new EditorGUILayout.HorizontalScope())
        {
            float beats = EditorGUILayout.FloatField(new GUIContent("박", "재생 길이(박). 배속 1보다 느려지는 값은 받지 않는다."), actor.beats);
            // 콤보는 자르지 않는다 — 넘는 값은 런타임이 저작 배속으로 바닥을 잡을 뿐이고, 미리보기 BPM을 바꿀 때마다
            // 저장값이 깎이면 안 된다(QA_ComboNodeTiming BUG-2). 합·견제는 예전 그대로 자른다.
            actor.beats = actor.isCombo ? Mathf.Max(beats, 0f) : (max > 0f ? Mathf.Clamp(beats, 0f, max) : 0f);
            EditorGUILayout.LabelField(actor.isCombo
                    ? $"{BeatClipAssign.FormatBeats(max)}박 넘으면 저작 배속 @ {previewBpm:0} BPM"
                    : $"최대 {BeatClipAssign.FormatBeats(max)}박 @ {previewBpm:0} BPM", EditorStyles.miniLabel, GUILayout.Width(actor.isCombo ? 190f : 150f));
        }

        if (actor.isExchange && nodeGapBeats > 0f && actor.beats > nodeGapBeats + 1e-4f)
            EditorGUILayout.LabelField(" ", $"주의: 노드 간격({nodeGapBeats:0.##}박)보다 길다 — 다음 노드의 합이 끊는다", EditorStyles.miniLabel);
    }

    /// <summary>
    /// 마지막 베기 <b>이전</b>의 칼질 마크들. 여러 번 베는 클립에서 칼질마다 히트스톱을 걸기 위한 저작이다.
    ///
    /// <para><b>예산 표시가 이 UI의 핵심이다</b> — 정지 N회 × 정지시간 = F만큼 재생을 일찍 시작해야 하고,
    /// 그 여유는 앞 패턴과의 간격에서 나온다. 실측(엔트리 간 최소 0.4초 · 창 p50 1.30초) 기준으로
    /// <b>F가 0.3초를 넘으면 대부분의 채보에서 창을 넘긴다</b> — 저작 단계에서 잡는 게 런타임 경고보다 싸다.</para>
    /// </summary>
    private void DrawExtraImpacts(Actor actor)
    {
        EditorGUILayout.Space(2f);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"추가 칼질 ({actor.extraImpacts.Count})", EditorStyles.miniBoldLabel);
            if (GUILayout.Button("+ Mark Extra", GUILayout.Width(110f)))
            {
                actor.extraImpacts.Add(CurrentClipTime(actor));
                actor.extraImpacts.Sort();
            }
        }

        for (int i = 0; i < actor.extraImpacts.Count; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                actor.extraImpacts[i] = Mathf.Max(
                    EditorGUILayout.FloatField($"  {i + 1}타 (clip s)", actor.extraImpacts[i]), 0f);

                if (GUILayout.Button("→", GUILayout.Width(26f))) t = TimeOfClipMark(actor, actor.extraImpacts[i]);
                if (GUILayout.Button("×", GUILayout.Width(26f)))
                {
                    actor.extraImpacts.RemoveAt(i);
                    i--;
                }
            }
        }

        if (actor.extraImpacts.Count == 0) return;

        int valid = 0;
        foreach (float mark in actor.extraImpacts)
            if (mark > actor.clipStart && mark < actor.clipImpact) valid++;

        if (valid != actor.extraImpacts.Count)
            EditorGUILayout.HelpBox(
                $"{actor.extraImpacts.Count - valid}개가 Start~Impact 밖입니다 — 저장에서 제외됩니다.\n" +
                "추가 칼질은 마지막 베기(Impact)보다 앞이어야 합니다. 정렬 앵커는 언제나 Impact 하나입니다.",
                MessageType.Warning);

        float freeze = valid * hitStopDurationHint;
        EditorGUILayout.LabelField("정지 예산",
            $"{valid}회 × {hitStopDurationHint:0.00}s = {freeze:0.00}s   (이만큼 클립을 일찍 시작한다)");

        if (freeze > ExtraFreezeBudgetWarning)
            EditorGUILayout.HelpBox(
                $"예산 {freeze:0.00}s는 실측 채보 대부분의 여유(엔트리 간 0.4초)를 넘습니다 — " +
                "런타임이 예산을 포기하고 배속으로 벌충하며, 상한에 걸리면 마지막 베기가 절단보다 늦습니다.",
                MessageType.Warning);
    }

    /// <summary>지금 t가 어느 추가 칼질 위인지(없으면 -1). 한 프레임 폭(1/30초)을 허용 오차로 본다.</summary>
    private static int ExtraMarkAt(Actor actor, float time)
    {
        for (int i = 0; i < actor.extraImpacts.Count; i++)
            if (Mathf.Abs(TimeOfClipMark(actor, actor.extraImpacts[i]) - time) < 1f / 30f) return i;

        return -1;
    }

    /// <summary>클립 시각 하나를 타임라인 t(임팩트 기준 상대시간)로 되돌린다. 마크로 점프하는 데 쓴다.</summary>
    private static float TimeOfClipMark(Actor actor, float clipMark) =>
        DuetTimeline.RelativeOf(actor.clipImpact, actor.EffectiveSpeed, clipMark) + actor.tOffset;

    /// <summary>지금 t가 가리키는 이 배우의 클립 시각. 마킹의 유일한 변환 지점이다.</summary>
    private float CurrentClipTime(Actor actor) => DuetTimeline.ClipTimeOf(actor.clipImpact, actor.EffectiveSpeed, t - actor.tOffset);

    /// <summary>
    /// 임팩트는 시간축의 원점이다 — 옮기면 원점이 따라 옮겨지고 <c>t</c>는 0이 된다.
    /// 보정 코드가 아니라 식에서 나오는 결과라, 여기서는 그 결과를 그대로 반영만 한다.
    /// </summary>
    private void MarkImpact(Actor actor)
    {
        actor.clipImpact = CurrentClipTime(actor);

        // 콤보 노드의 임팩트는 원점이 아니다 — 그 노드의 칼 닿는 순간으로 다시 놓고 그리로 간다.
        if (actor.isCombo)
        {
            PlaceEditedCombo();
            t = actor.tOffset;
            return;
        }
        t = 0f;
    }

    private void DrawNotes()
    {
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "· 저작 배속 기준입니다. 런타임은 채보 간격과 입력 시각에 따라 압축되며, 그때도 임팩트 프레임은 동일합니다.\n" +
            "· 두 임팩트는 정의상 같은 시각(t=0)입니다 — 서로 맞출 필요가 없습니다.",
            MessageType.None);
    }

    // ─────────────────────────── 칼날 트레일 ───────────────────────────

    private void DrawSwordTrailEvents()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Sword Trail Events (플레이어 클립)", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!player.HasClip))
        {
            if (GUILayout.Button("Write StartSwordTrail(Start) / StopSwordTrail(End) to Clip"))
                ApplySwordTrailEvents();
        }
    }

    private void ApplySwordTrailEvents()
    {
        Undo.RecordObject(player.clip, "Apply Sword Trail Events");

        var events = new List<AnimationEvent>(AnimationUtility.GetAnimationEvents(player.clip));
        events.RemoveAll(e => e.functionName == "StartSwordTrail" || e.functionName == "StopSwordTrail");

        events.Add(new AnimationEvent { time = player.clipStart, functionName = "StartSwordTrail" });
        events.Add(new AnimationEvent { time = player.clipEnd, functionName = "StopSwordTrail" });
        events.Sort((a, b) => a.time.CompareTo(b.time));

        AnimationUtility.SetAnimationEvents(player.clip, events.ToArray());

        EditorUtility.SetDirty(player.clip);
        AssetDatabase.SaveAssets();
    }

    // ─────────────────────────── 저장 ───────────────────────────

    private void DrawApply()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("창 → Pattern (쓰기)", EditorStyles.miniBoldLabel);

        bool canApply = (player.HasClip && player.Duration > 0f)
                        || (enemy.HasClip && enemy.Duration > 0f)
                        || (feint.HasClip && feint.Duration > 0f)
                        || HasCurve; // 클립 없이 거리 커브만 저작하는 경우도 저장할 수 있어야 한다

        using (new EditorGUI.DisabledScope(!canApply))
        {
            if (GUILayout.Button("▶ Apply to Pattern (모든 슬롯 + 거리 보정)", GUILayout.Height(28f)))
                ApplyToPattern();
        }

        if (!canApply)
            EditorGUILayout.HelpBox("배우 하나 이상이 클립과 Duration > 0을 가져야 저장할 수 있습니다.", MessageType.Warning);

        DrawSyncState();
    }

    /// <summary>창의 값이 에셋과 같은가. 저장 여부 표시와 <see cref="ConfirmBeforeReload"/>가 같은 판단을 쓴다.</summary>
    private bool IsSynced()
    {
        if (targetPattern == null) return true;

        var so = new SerializedObject(targetPattern);
        return ActorSynced(so, player) && ActorSynced(so, enemy) && ActorSynced(so, feint)
               && Mathf.Approximately(so.FindProperty("duelDistanceOffset")?.floatValue ?? 0f, duelDistanceOffset)
               && NodeCurvesSynced(so)
               && OffsetsSynced(so);
    }

    /// <summary>노드 커브가 에셋과 같은가. 빈 칸만 남은 꼬리는 없는 것과 같다(저장할 때 잘라낸다).</summary>
    private bool NodeCurvesSynced(SerializedObject so)
    {
        var prop = so.FindProperty("nodeDuelCurves");
        int stored = prop != null ? prop.arraySize : 0;
        int edited = TrimmedNodeCurveCount();
        if (stored != edited) return false;

        for (int i = 0; i < stored; i++)
        {
            var element = prop.GetArrayElementAtIndex(i);
            var c = nodeCurves[i];
            if (!CurveEquals(element.FindPropertyRelative("distance")?.animationCurveValue, c?.distance)) return false;
            if (!CurveEquals(element.FindPropertyRelative("height")?.animationCurveValue, c?.height)) return false;
        }
        return true;
    }

    /// <summary>저장할 칸 수 — 뒤쪽의 빈 칸은 버린다(빈 칸 = 앞 노드 커브 이어 쓰기라 없는 것과 같다).</summary>
    private int TrimmedNodeCurveCount()
    {
        int count = nodeCurves.Count;
        while (count > 0)
        {
            var c = nodeCurves[count - 1];
            if (c != null && (DuelGap.Has(c.distance) || DuelGap.Has(c.height))) break;
            count--;
        }
        return count;
    }

    /// <summary>교전 배치가 에셋과 같은가. 빠지면 배치만 고치고 패턴을 바꿀 때 경고 없이 버려진다(docs/PatternStudio B-6).</summary>
    private bool OffsetsSynced(SerializedObject so)
    {
        var prop = so.FindProperty("engageOffsets");
        int stored = prop != null ? prop.arraySize : 0;
        if (stored != engageOffsets.Count) return false;

        for (int i = 0; i < stored; i++)
            if (prop.GetArrayElementAtIndex(i).vector2Value != engageOffsets[i]) return false;
        return true;
    }

    /// <summary>
    /// 창을 다시 읽기 <b>전에</b> 저장 안 된 편집을 어떻게 할지 묻는다. 계속해도 되면 true.
    ///
    /// <para><b>⚠ 이 가드가 없으면 편집이 조용히 사라진다.</b> <see cref="LoadFromPattern"/>은 창의 값을
    /// 에셋 값으로 덮어쓰는데, 슬롯을 바꾸거나 리스트를 건드릴 때마다 그것이 불린다 —
    /// 즉 <b>"클립을 꽂고 다른 슬롯으로 넘어가면" 그 편집이 없던 일이 된다</b>.
    /// 슬롯이 여럿인 패턴(리드인·연타 타격)에서는 여러 개를 차례로 채우는 것이 정상 작업이라
    /// 이 경로를 반드시 밟게 된다.</para>
    /// </summary>
    private bool ConfirmBeforeReload()
    {
        if (targetPattern == null || IsSynced()) return true;

        int choice = EditorUtility.DisplayDialogComplex(
            "저장 안 된 변경",
            $"'{targetPattern.name}'의 창 값이 에셋과 다릅니다. 지금 이동하면 이 편집은 사라집니다.",
            "저장하고 이동", "취소", "버리고 이동");

        if (choice == 0) { ApplyToPattern(); return true; }
        return choice == 2;
    }

    /// <summary>창의 상태와 에셋이 같은지. 다르면 아직 저장 전이라는 뜻이다.</summary>
    private void DrawSyncState()
    {
        bool synced = IsSynced();

        EditorGUILayout.LabelField(" ",
            synced ? "✔ 저장됨 (창과 에셋이 일치)" : "● 저장 전 — 창의 값이 에셋과 다릅니다",
            EditorStyles.miniLabel);
    }

    /// <summary>창의 커브와 에셋의 커브가 같은가. 키 개수·시각·값만 본다(탄젠트는 값이 같으면 같은 그림이다).</summary>
    private static bool CurveEquals(AnimationCurve stored, AnimationCurve edited)
    {
        int storedLength = stored?.length ?? 0;
        int windowLength = edited?.length ?? 0;

        if (storedLength != windowLength) return false;

        for (int i = 0; i < storedLength; i++)
        {
            if (!Mathf.Approximately(stored[i].time, edited[i].time)) return false;
            if (!Mathf.Approximately(stored[i].value, edited[i].value)) return false;
        }

        return true;
    }

    private static bool ActorSynced(SerializedObject so, Actor actor)
    {
        if (actor.slotPath == null) return true;

        var storedClip = so.FindProperty($"{actor.slotPath}.clip")?.objectReferenceValue as AnimationClip;
        float off = so.FindProperty($"{actor.slotPath}.startOffset")?.floatValue ?? 0f;
        float dur = so.FindProperty($"{actor.slotPath}.duration")?.floatValue ?? 0f;
        float imp = so.FindProperty($"{actor.slotPath}.impactTime")?.floatValue ?? 0f;
        // 합은 Impact를 안 찍으면 0으로 저장되고 창은 트림 끝을 앵커로 쓴다 — 그 경우는 같은 것으로 본다.
        if (actor.isExchange && imp <= 0f) imp = actor.clipEnd;
        if (actor.isCombo && imp <= 0f) imp = actor.clipStart;

        float beats = so.FindProperty($"{actor.slotPath}.beats")?.floatValue ?? 0f;
        float speed = Mathf.Max(so.FindProperty($"{actor.slotPath}.speed")?.floatValue ?? 1f, 0.01f);
        string linked = so.FindProperty($"{actor.slotPath}.libraryEntryId")?.stringValue;

        return storedClip == actor.clip
               && Mathf.Approximately(off, actor.clipStart)
               && Mathf.Approximately(dur, actor.Duration)
               && Mathf.Approximately(imp, Mathf.Clamp(actor.clipImpact, actor.clipStart, actor.clipEnd))
               && Mathf.Approximately(beats, actor.beats)
               && Mathf.Approximately(speed, actor.speed)
               && string.Equals(linked ?? string.Empty, actor.libraryEntryId ?? string.Empty);
    }

    /// <summary>
    /// 두 배우와 거리 보정을 <b>한 번에</b> 기록한다 — 한쪽만 저장돼 짝이 어긋난 상태를 만들지 않는다.
    /// <b>상태가 이미 에셋 단위(클립 시간)라 여기서 시간 변환을 하지 않는다.</b>
    /// </summary>
    private void ApplyToPattern()
    {
        Undo.RecordObject(targetPattern, "Apply Pattern Actions");

        var so = new SerializedObject(targetPattern);
        if (!WriteActor(so, player) || !WriteActor(so, enemy) || !WriteActor(so, feint)) return;

        var offsetProp = so.FindProperty("duelDistanceOffset");
        if (offsetProp != null) offsetProp.floatValue = duelDistanceOffset;

        var nodeCurvesProp = so.FindProperty("nodeDuelCurves");
        if (nodeCurvesProp != null)
        {
            int count = TrimmedNodeCurveCount();
            nodeCurvesProp.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                var element = nodeCurvesProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("distance").animationCurveValue = nodeCurves[i]?.distance ?? new AnimationCurve();
                element.FindPropertyRelative("height").animationCurveValue = nodeCurves[i]?.height ?? new AnimationCurve();
            }
        }

        var offsetsProp = so.FindProperty("engageOffsets");
        if (offsetsProp != null)
        {
            offsetsProp.arraySize = engageOffsets.Count;
            for (int i = 0; i < engageOffsets.Count; i++)
                offsetsProp.GetArrayElementAtIndex(i).vector2Value = engageOffsets[i];
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(targetPattern);
        AssetDatabase.SaveAssetIfDirty(targetPattern);

        VerifyRoundTrip();
        WriteTrimsToLibrary();

        Debug.Log(
            $"[PatternActionEditor] '{targetPattern.name}' 저장 — " +
            $"{Describe(player)} / {Describe(feint)} / {Describe(enemy)} / 거리보정 {duelDistanceOffset:+0.00;-0.00;0.00}m" +
            (HasCurve || HasHeightCurve ? $" / 노드 커브 {TrimmedNodeCurveCount()}칸" : string.Empty) +
            (engageOffsets.Count > 0 ? $" / 교전 {engageOffsets.Count}명" : string.Empty),
            targetPattern);
    }

    /// <summary>
    /// 연결된 칸의 트림을 <b>라이브러리 원소에 쓰고</b> 연결된 모든 슬롯에 퍼뜨린다 — 트림의 주인은 이 창이고,
    /// 라이브러리는 그 값을 공유하는 곳이다. 박·속성은 라이브러리 원소 것을 그대로 둔다.
    /// </summary>
    private void WriteTrimsToLibrary()
    {
        if (beatLibrary == null) return;

        bool changed = false;
        foreach (var actor in new[] { player, enemy, feint })
        {
            if (!actor.IsLinked || !actor.HasClip || actor.Duration <= 0f) continue;

            var entry = beatLibrary.Find(actor.libraryEntryId);
            if (entry == null || MatchesEntry(actor, entry)) continue;

            if (!changed) Undo.RecordObject(beatLibrary, "Write Trim To Beat Clip Library");
            var a = entry.Alignment;
            // 정렬 슬롯이면 이 창에서 찍은 Impact도 라이브러리 것이 된다. 아니면 라이브러리의 Impact를 둔다.
            float impact = actor.UsesImpact ? Mathf.Clamp(actor.clipImpact, actor.clipStart, actor.clipEnd) : a.ImpactTime;
            a.EditorAssign(actor.clip, actor.clipStart, actor.Duration, impact, actor.speed, a.Beats);
            changed = true;

            Debug.Log($"[PatternActionEditor] 트림 → 라이브러리 '{entry.DisplayName}' [{actor.clipStart:0.000} + {actor.Duration:0.000}s]", beatLibrary);
        }

        if (!changed) return;

        EditorUtility.SetDirty(beatLibrary);
        AssetDatabase.SaveAssetIfDirty(beatLibrary);
        BeatClipSync.SyncLibrary(beatLibrary, Undo.GetCurrentGroup());
    }

    private bool WriteActor(SerializedObject so, Actor actor)
    {
        if (actor.slotPath == null || !actor.HasClip) return true; // 빈 슬롯은 건드리지 않는다

        var clipProp = so.FindProperty($"{actor.slotPath}.clip");
        var offProp = so.FindProperty($"{actor.slotPath}.startOffset");
        var durProp = so.FindProperty($"{actor.slotPath}.duration");
        var impProp = so.FindProperty($"{actor.slotPath}.impactTime");

        // 하나라도 안 잡히면 조용히 아무 데도 안 쓰이는 상태가 된다 — 즉시 알린다.
        if (clipProp == null || offProp == null || durProp == null || impProp == null)
        {
            Debug.LogError(
                $"[PatternActionEditor] '{targetPattern.name}'에서 슬롯 '{actor.slotPath}'의 필드를 찾지 못했습니다. 저장하지 않았습니다.",
                targetPattern);
            return false;
        }

        // 임팩트는 트림 안에 있어야 한다 — 밖이면 런타임이 트림 끝으로 폴백해 오서링이 조용히 무시된다.
        actor.clipImpact = Mathf.Clamp(actor.clipImpact, actor.clipStart, actor.clipEnd);

        clipProp.objectReferenceValue = actor.clip;
        offProp.floatValue = actor.clipStart;
        durProp.floatValue = actor.Duration;

        // 합은 Impact가 트림 끝이면(안 찍었으면) 0으로 둔다 — 런타임 폴백과 같고 라이브러리 값과도 맞는다.
        // ⚠ 콤보는 트림 시작에 찍힌 Impact도 그대로 쓴다 — 0으로 바꾸면 런타임은 같게 읽지만(트림 시작 폴백)
        //   절단 유도(TryDeriveImpactPlanes)가 'Impact 없음'으로 보고 굽기를 막는다(QA BUG-5).
        impProp.floatValue = actor.isExchange && Mathf.Approximately(actor.clipImpact, actor.clipEnd) ? 0f : actor.clipImpact;

        var speedProp = so.FindProperty($"{actor.slotPath}.speed");
        if (speedProp != null) speedProp.floatValue = actor.speed;

        var beatsProp = so.FindProperty($"{actor.slotPath}.beats");
        if (beatsProp != null) beatsProp.floatValue = actor.beats;

        var linkProp = so.FindProperty($"{actor.slotPath}.libraryEntryId");
        if (linkProp != null) linkProp.stringValue = actor.libraryEntryId ?? string.Empty;

        // 추가 칼질 — 트림 시작~마지막 베기 '사이'만 남긴다. 밖의 값은 런타임이 어차피 버리므로
        // 여기서 걸러야 "찍었는데 안 나온다"가 안 생긴다.
        var extrasProp = so.FindProperty($"{actor.slotPath}.extraImpactTimes");
        if (extrasProp != null && extrasProp.isArray)
        {
            var kept = new List<float>(actor.extraImpacts.Count);
            foreach (float mark in actor.extraImpacts)
                if (mark > actor.clipStart && mark < actor.clipImpact) kept.Add(mark);

            kept.Sort();

            int dropped = actor.extraImpacts.Count - kept.Count;
            if (dropped > 0)
                Debug.LogWarning(
                    $"[PatternActionEditor] '{targetPattern.name}'의 {actor.label} 추가 칼질 {dropped}개가 " +
                    "Start~Impact 구간 밖이라 저장에서 제외됐습니다.", targetPattern);

            extrasProp.arraySize = kept.Count;
            for (int i = 0; i < kept.Count; i++)
                extrasProp.GetArrayElementAtIndex(i).floatValue = kept[i];
        }
        return true;
    }

    /// <summary>저장 직후 에셋을 다시 읽어 상태와 대조한다. 앞의 방어를 다 뚫고 온 것까지 잡는 마지막 그물.</summary>
    private void VerifyRoundTrip()
    {
        var so = new SerializedObject(targetPattern);
        if (ActorSynced(so, player) && ActorSynced(so, enemy) && ActorSynced(so, feint)) return;

        Debug.LogError(
            $"[PatternActionEditor] '{targetPattern.name}' 저장 후 값이 창과 다릅니다. " +
            "시간 단위 변환이 저장 경로에 끼어들었는지 확인하세요.", targetPattern);
    }

    private static string Describe(Actor actor) => actor.HasClip
        ? $"{actor.slotPath}: {actor.clip.name} [{actor.clipStart:0.000}/{actor.clipImpact:0.000}/{actor.clipEnd:0.000}]"
        : $"{actor.slotPath}: (비어 있음)";
}
