using System;
using System.Collections.Generic;
using PatternSpace;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 판정·큐·포커스 링의 중심 허브.
///
/// <para><b>입력은 키보드 1~9 하나다</b>(docs/KeySlashCombat) — 예전의 획 긋기(마우스 드래그·입력 라인·
/// 가이드 캡슐·통과 노드·판정 영역 축소)는 걷어냈다. 키 하나 = 공격 하나이고, 링 창 안의 입력은
/// 정타(링이 가리키는 키) / 변칙타(다른 키)로, 창 밖은 헛손질로 갈린다(<see cref="KeySlashKind"/>).</para>
///
/// <para><b>포커스 링은 화면 중하단 고정 레인(<see cref="laneCenter"/>)에 뜬다</b>(docs/FocusRingLane) — 가운데 숫자(<see cref="KeyLaneView"/>)가
/// 지금 눌러야 할 키이고, 노드마다 표시 한 쌍(<see cref="FocusRingView"/>)이 양옆에서 다가와 정각에 닿는다.
/// 적 몸에 붙는 건 탐색 개시 링(<see cref="ShowPromptRing"/>)뿐이다.</para>
/// </summary>
public class PatternHandler : MonoBehaviour
{
    private const int KeyCount = 9;

    [SerializeField] private InputHandler inputHandler;

    [Header("Judgement Windows (seconds)")]
    [SerializeField] private float perfectWindow = 0.05f;
    [SerializeField] private float goodWindow = 0.10f;

    [Tooltip("뒤에 대기 패턴이 없을 때, Deadline이 지난 뒤에도 마지막 노드 입력을 이만큼 더 받는다(초).\n" +
             "판정 기준(Perfect/Good/Miss)과 임팩트 시각은 그대로다 - 늦은 입력은 여전히 Miss다.\n" +
             "0이면 예전과 동일. 곡 재생 중에는 대기 패턴이 거의 항상 있어 사실상 튜토리얼용 손잡이다.")]
    [Min(0f)]
    [SerializeField] private float judgeGraceDuration = 0f;

    [Tooltip("패턴이 완료된 직후 이만큼(초)은 입력을 받지 않는다. 마지막 타의 잔여 입력이 " +
             "같은 프레임에 승계된 다음 패턴의 첫 노드로 새는 것을 막는다.\n" +
             "같은 키의 연속 입력(채터링)도 이 시간 안이면 버린다 - 한 패턴에 같은 키가 연달아 나올 수 있어서다.")]
    [Min(0f)]
    [SerializeField] private float handoverIgnoreDuration = 0.08f;

    [Header("Focus Ring")]
    [SerializeField] private RectTransform focusRingParent;
    [Tooltip("레인 가운데. 루트 Canvas 직속에 둔다 — focusRingParent(1400 정사각형) 밑이면 앵커 높이가 화면 비율이 아니게 된다(QA BUG-01).\n" +
             "다가오는 표시와 판정 이펙트가 이 자리에 난다(위치만 읽는다). 비우면 부모 가운데.")]
    [SerializeField] private RectTransform laneCenter;
    [Tooltip("레인 가운데 숫자(지금 눌러야 할 키 · 연타 남은 타수 · 베어짐 반응). 비우면 없음.")]
    [SerializeField] private KeyLaneView keyLane;

    [Header("Prompt Ring (탐색 개시 링 — 적 몸에 붙는다)")]
    [Tooltip("개시 링의 키패드 방향 간격(캔버스 단위). 7은 기준점에서 (-간격, +간격), 5는 기준점 그대로.")]
    [SerializeField] private float ringKeyOffset = 180f;
    [Tooltip("개시 링을 화면 안에 붙잡아 둘 때의 여백(캔버스 단위).")]
    [SerializeField] private float ringScreenMargin = 120f;
    [Tooltip("적 앵커를 투영할 카메라. 비우면 Camera.main.")]
    [SerializeField] private Camera worldCamera;

    [Header("Exchange")]
    [Tooltip("놓친 노드(대체 재생)에서 쓸 공용 밀림 짝 세트. 패턴이 자기 세트(Pattern.exchangeMissSet)를 지정하지 않았을 때 쓰인다.\n" +
             "비우면 그런 패턴은 합 원소를 그대로 재생한다. (플레이어는 대체 재생을 안 듣는다 — 적 쪽만 쓴다.)")]
    [SerializeField] private ExchangeMissSet defaultExchangeMissSet;

#if UNITY_EDITOR
    [Header("Debug (Editor Only)")]
    [SerializeField] private Pattern debugTestPattern;
    [Tooltip("씬 시작에 위 패턴을 자동 투입한다. 끄면 우클릭 메뉴 Debug: Set Test Pattern으로만 투입된다.\n" +
             "켜면 EnemyDirector.PrepareStage보다 먼저 터져 적 연출이 빠진 채 판정만 돈다.")]
    [SerializeField] private bool debugAutoRunOnStart = false;
    [Tooltip("첫 노드까지의 여유(초). 링을 보고 준비할 시간.")]
    [SerializeField] private float debugLeadTime = 1.0f;
    [Tooltip("노드 간 간격(초). 채보 최소 간격이 0.4초다.")]
    [SerializeField] private float debugNodeInterval = 0.4f;
    [Tooltip("비우거나 노드 수와 다르면 위 두 값으로 자동 생성한다. 특정 리듬을 시험할 때만 채운다.")]
    [SerializeField] private float[] debugInputTimes;
    [SerializeField] private float[] debugExposureDurations;

    [Header("Debug Input (Editor Only)")]
    [SerializeField] private bool debugInputEnabled = false; // 마스터 On/Off (수동·자동 모두 이 스위치에 종속)
    [SerializeField] private Key debugPerfectKey = Key.F1;
    [SerializeField] private Key debugGoodKey = Key.F2;
    [SerializeField] private Key debugMissKey = Key.F3;
    [Tooltip("판정 대상의 다음 노드에 '다른 키'를 정시 입력한다(변칙타). 오토플레이로는 이 경로를 못 만든다.")]
    [SerializeField] private Key debugOffKeyKey = Key.F4;
    [SerializeField] private bool debugAutoPerfect = false; // 자동 Perfect(오토플레이) 토글 상태
    [Tooltip("회귀 기록용 스크립트 입력(docs/NodeKindRefactor Step 0). 켜면 자동 Perfect 대신 노드 순번 % 6으로 " +
             "0·1·2 Perfect · 3 Good · 4 변칙타 · 5 놓침(창이 닫힌 뒤 헛손질 한 번)을 넣는다. 연타는 자동 Perfect와 같다.")]
    [SerializeField] private bool debugAutoScript = false;

    // 스크립트 입력 상태 — 곡마다 BeginSong에서 비운다.
    private int debugScriptNode;
    private ActivePattern debugScriptTarget;
    private int debugScriptPosition = -1;
    private float debugScriptWhiffAt = float.NaN;

    /// <summary>디버그 강제 입력 시 <see cref="JudgeInput"/>이 이 값을 사용해 판정을 대체한다(창 검사도 건너뛴다).</summary>
    private JudgementResult? debugForcedResult;

    /// <summary>인스펙터 하이라이트용: 마지막으로 발동한 디버그 판정 모드.</summary>
    private JudgementResult? debugLastUsedMode;
    public JudgementResult? DebugLastUsedMode => debugLastUsedMode;

    /// <summary>
    /// 오토플레이(자동 Perfect)가 켜져 있는가. <b>패턴 밖 판정(기습 회피)도 이 스위치 하나를 따른다</b> —
    /// 회피가 자기 토글을 들면 "패턴만 오토 / 회피만 오토"라는 아무도 원하지 않는 조합이 생긴다.
    /// </summary>
    public bool DebugAutoPerfect => debugInputEnabled && (debugAutoPerfect || debugAutoScript);

    /// <summary>
    /// 오토플레이를 켜거나 끈다(마스터 · 자동 Perfect 둘 다) — 튜토리얼 오토(docs/TutorialAutoplay)가 드릴 동안만 켠다.
    /// 이전 상태를 돌려준다(되돌릴 때 그대로 넘긴다).
    /// </summary>
    public (bool enabled, bool auto) DebugSetAutoPlay(bool on)
    {
        var before = (debugInputEnabled, debugAutoPerfect);
        debugInputEnabled = on || debugInputEnabled;
        debugAutoPerfect = on;
        return before;
    }

    public void DebugRestoreAutoPlay((bool enabled, bool auto) state)
    {
        debugInputEnabled = state.enabled;
        debugAutoPerfect = state.auto;
    }

    /// <summary>숫자키 하나를 진짜 입력 경로로 누른다(가드 무시) — <c>OnKeySlash</c> · <c>OnNodeConnected</c>가 실제 입력과 같게 난다.</summary>
    public void DebugPressKey(int index) => HandleKey(index, ignoreGuards: true);

    /// <summary>
    /// 채보 없이 패턴 하나를 지금 투입한다. <c>debugInputTimes</c>가 비었거나 노드 수와 안 맞으면
    /// <b>균등 간격으로 자동 생성</b>한다 — 패턴을 바꿀 때마다 배열을 손보지 않아도 되게.
    ///
    /// <para>적 연출까지 보려면 <b>먼저 <c>EnemyDirector</c>의 <c>Debug: Prepare Stage</c></b>를 눌러야 한다.</para>
    /// </summary>
    [ContextMenu("Debug: Set Test Pattern")]
    private void DebugSetTestPattern()
    {
        if (debugTestPattern == null)
        {
            Debug.LogWarning("[PatternHandler] debugTestPattern이 비어 있습니다.", this);
            return;
        }

        int nodeCount = debugTestPattern.AllData.Count;
        float[] times = debugInputTimes != null && debugInputTimes.Length == nodeCount
            ? debugInputTimes
            : BuildDebugTimes(nodeCount);

        SetPattern(debugTestPattern, times,
            null,
            debugExposureDurations != null && debugExposureDurations.Length == nodeCount ? debugExposureDurations : null);

        Debug.Log($"[PatternHandler] 디버그 투입 '{debugTestPattern.name}' — 노드 {nodeCount}개, " +
                  $"첫 입력 +{times[0]:0.00}s, 마지막 +{times[nodeCount - 1]:0.00}s.", this);
    }

    /// <summary>균등 간격 입력 시각(투입 시각 기준 상대). 채보 최소 간격(0.4초)을 기본으로 삼는다.</summary>
    private float[] BuildDebugTimes(int nodeCount)
    {
        var times = new float[nodeCount];
        for (int i = 0; i < nodeCount; i++) times[i] = debugLeadTime + i * debugNodeInterval;
        return times;
    }

    /// <summary>
    /// 판정 대상의 다음 노드를 <paramref name="forced"/> 판정으로 강제 입력한다. 기존 입력 파이프라인을 그대로 탄다.
    /// <b>Miss는 아무것도 누르지 않는다</b> — 무입력이 곧 Miss다(창이 닫히면 저절로 넘어간다).
    /// </summary>
    public void DebugForceInput(JudgementResult forced) => DebugForce(forced, offKey: false);

    /// <summary>판정 대상의 다음 노드에 <b>다른 키</b>를 정시(Perfect)로 강제 입력한다 — 변칙타.</summary>
    public void DebugForceOffKey() => DebugForce(JudgementResult.Perfect, offKey: true);

    private void DebugForce(JudgementResult forced, bool offKey)
    {
        if (!debugInputEnabled) return;

        var target = JudgeTarget;
        if (target == null) return;

        debugLastUsedMode = forced;
        if (forced == JudgementResult.Miss && !offKey) return;

        int index = target.IsMash ? 4 : target.ExpectedPointIndex;
        if (offKey && !target.IsMash) index = (index + 1) % KeyCount;

        debugForcedResult = forced;
        HandleKey(index, ignoreGuards: true);
        debugForcedResult = null;         // 실제 유저 입력에 잔류 영향이 없도록 즉시 클리어
    }

    /// <summary><see cref="Update"/> 맨 앞에서 호출. 디버그 수동 키/자동 Perfect를 처리한다(기존 로직 흐름은 유지).</summary>
    private void ProcessDebugInput()
    {
        if (!debugInputEnabled) return;

        if (Keyboard.current != null)
        {
            if (Keyboard.current[debugPerfectKey].wasPressedThisFrame)
                DebugForceInput(JudgementResult.Perfect);
            if (Keyboard.current[debugGoodKey].wasPressedThisFrame)
                DebugForceInput(JudgementResult.Good);
            if (Keyboard.current[debugMissKey].wasPressedThisFrame)
                DebugForceInput(JudgementResult.Miss);
            if (Keyboard.current[debugOffKeyKey].wasPressedThisFrame)
                DebugForceOffKey();
        }

        if (debugAutoScript)
        {
            ProcessDebugScript();
        }
        else if (debugAutoPerfect)
        {
            var target = JudgeTarget;
            if (target != null && Time.time >= target.ExpectedTime && (!target.IsMash || Time.time < target.MashInputDeadline))
                DebugForceInput(JudgementResult.Perfect); // 도달 타이밍에 맞춰 프레임당 1노드씩 자동 진행
        }
    }

    /// <summary>
    /// 회귀 기록용 스크립트 입력. 판정 대상 노드에 처음 닿은 순서(<see cref="debugScriptNode"/>)로 입력을 정한다 —
    /// 판정은 강제 입력 경로(<see cref="debugForcedResult"/>)라 프레임 차이가 결과를 안 흔든다.
    /// </summary>
    private void ProcessDebugScript()
    {
        if (!float.IsNaN(debugScriptWhiffAt) && Time.time >= debugScriptWhiffAt)
        {
            debugScriptWhiffAt = float.NaN;
            HandleKey(0, ignoreGuards: true);   // 창 밖 → 헛손질
        }

        var target = JudgeTarget;
        if (target == null || Time.time < target.ExpectedTime) return;

        if (target.IsMash)
        {
            if (Time.time < target.MashInputDeadline) DebugForceInput(JudgementResult.Perfect);
            return;
        }

        if (target == debugScriptTarget && target.CurrentPosition == debugScriptPosition) return;
        debugScriptTarget = target;
        debugScriptPosition = target.CurrentPosition;

        switch (debugScriptNode++ % 6)
        {
            case 3: DebugForceInput(JudgementResult.Good); break;
            case 4: DebugForceOffKey(); break;
            case 5: debugScriptWhiffAt = target.ExpectedTime + goodWindow * 2f + 0.05f; break;
            default: DebugForceInput(JudgementResult.Perfect); break;
        }
    }

    /// <summary>스크립트 입력을 켠다(마스터 포함, 자동 Perfect는 끈다). 회귀 기록기가 부른다.</summary>
    public void DebugSetAutoScript(bool on)
    {
        debugInputEnabled = on || debugInputEnabled;
        debugAutoScript = on;
        if (on) debugAutoPerfect = false;
        ResetDebugScript();
    }

    private void ResetDebugScript()
    {
        debugScriptNode = 0;
        debugScriptTarget = null;
        debugScriptPosition = -1;
        debugScriptWhiffAt = float.NaN;
    }
#endif

    /// <summary>
    /// 살아 있는 패턴들(투입 순서). 채보는 다음 패턴의 링을 이전 패턴이 끝나기 전에 스폰해야 하므로
    /// 여러 패턴이 동시에 '연출 중'일 수 있다. 반면 입력(판정) 시각은 서로 겹치지 않으므로
    /// 판정 대상(<see cref="JudgeTarget"/>)은 언제나 선두 하나뿐이다.
    /// </summary>
    private readonly List<ActivePattern> activePatterns = new List<ActivePattern>();

    /// <summary>현재 입력을 받는 패턴. 선두 패턴이 완료/만료되면 즉시 다음 패턴으로 승계된다.</summary>
    private ActivePattern JudgeTarget => activePatterns.Count > 0 ? activePatterns[0] : null;

    /// <summary>아직 살아 있는 패턴이 있는가(연출 중 포함). 스테이지 종료 판정이 "화면에 남은 것이 없다"를 묻는다.</summary>
    public bool HasActivePatterns => activePatterns.Count > 0;

    /// <summary>
    /// 지금 판정 대상이 재시도본인가. <c>OnJudged</c>는 인덱스만 주므로 채점기가 이것을 물어보는 것이
    /// 유일한 수단이다(노트 단위로 누적을 뺄지 정해야 한다).
    /// </summary>
    public bool JudgeTargetIsRetry => JudgeTarget != null && JudgeTarget.IsRetry;

    /// <summary>판정 대상이 있는가 — 헛손질이 콤보를 끊을지(곡 공백에서는 안 끊는다) 정하는 데 쓴다.</summary>
    public bool HasJudgeTarget => JudgeTarget != null;

    /// <summary>마지막으로 패턴이 완료/만료된 시각. 승계 직후의 잔여 입력을 거르는 데 쓴다.</summary>
    private float lastCompletionTime = -999f;

    // 키별 마지막 입력 시각(같은 키 채터링 가드)과 같은 키 연속 입력 횟수(베기 변주 선택 — 다른 키가 끼면 0으로).
    private readonly float[] lastKeyTime = { -999f, -999f, -999f, -999f, -999f, -999f, -999f, -999f, -999f };
    private int lastPressedKey = -1;
    private int keyStreak;

    private Canvas canvas;

    private struct ScheduledSpawn
    {
        public ActivePattern owner;
        public int position;
        public float spawnTime;
        public float shrinkDuration; // 링이 줄어드는 데 걸리는 시간(= 노출 시간)
    }

    private struct ActiveNode
    {
        public ActivePattern owner;
        public int position;
        public FocusRingView view;
    }

    // 밀림 짝 고르기의 '이번 바퀴에 나온 번호' — 세트마다 하나.
    private readonly Dictionary<ExchangeMissSet, List<int>> missPairHistory = new Dictionary<ExchangeMissSet, List<int>>();

    // 재생 중인 곡의 템포. 합 클립의 박 → 배속 환산에 실어 보낸다. 0이면 모른다(배속 1).
    private float songBpm;

    private readonly List<ScheduledSpawn> scheduledSpawns = new List<ScheduledSpawn>();
    private readonly List<ActiveNode> activeFocusRings = new List<ActiveNode>();

    public event Action<JudgementResult, int> OnJudged;
    public event Action<PatternCompletionInfo> OnPatternComplete; // 패턴 완료(완주/만료) 순간의 페이로드.

    /// <summary>확장 포인트: 패턴이 <b>큐에 투입되는 순간</b>(판정 대상이 되기 훨씬 전).</summary>
    public event Action<PatternQueuedInfo> OnPatternQueued;
    /// <summary>확장 포인트: <see cref="ClearAllPatterns"/>로 전부 정리된 순간(곡 중단 등).</summary>
    public event Action OnAllPatternsCleared;

    /// <summary>판정 대상이 선두가 되는 순간(최초 투입/승계). 캐릭터 액션이 결정타를 예약하는 데 쓴다.</summary>
    public event Action<JudgeTargetInfo> OnJudgeTargetBegan;
    /// <summary>판정 대상의 AllCorrect가 처음 깨지는 순간(변칙타/놓친 노드 공통, 패턴당 1회).</summary>
    public event Action OnJudgeTargetFirstMiss;

    /// <summary>
    /// 확장 포인트: <b>연타 타격 하나</b>. 목표 타수를 넘긴 초과 타격에서도 발행된다
    /// (그때는 <c>Scored</c>가 false — 점수만 안 오르고 연출은 전부 나온다).
    /// </summary>
    public event Action<MashHitInfo> OnMashHit;

    /// <summary>확장 포인트: <b>키가 눌릴 때마다</b> (키 인덱스, 그 키 링 자리의 위치 — 오버레이 캔버스 좌표). 키 입력 이펙트·튜토리얼이 듣는다.</summary>
    public event Action<int, Vector3> OnNodeConnected;

    /// <summary>
    /// 확장 포인트: 키 입력 하나가 무엇이 됐는가(정타/변칙타/헛손질/연타) — 키마다 정확히 한 번.
    /// 베기 애니메이션(<c>CharacterActionPlayer</c>)·헛손질 콤보 끊김(<c>ScoreDirector</c>)·절단 각도(<c>EnemyDirector</c>)가 듣는다.
    /// </summary>
    public event Action<KeySlashInfo> OnKeySlash;

    /// <summary>
    /// 확장 포인트: 노드 하나의 판정 — <b>어느 패턴의 몇 번째 노드</b>인지와 키 일치 여부를 싣는다.
    /// 체력(<c>EnemyDirector</c>)·채점(<c>ScoreDirector</c>)이 구독한다. 연타는 내지 않는다.
    /// </summary>
    public event Action<NodeJudgedInfo> OnNodeJudged;

    /// <summary>
    /// 확장 포인트: 합을 <b>지금 시작하라</b>는 신호. 노드 0 … n−2마다 정확히 한 번 —
    /// 적중(정타·변칙타) 순간이거나, 끝까지 입력이 없으면 그 노드의 Good 창이 닫히는 순간(대체 재생).
    /// 적 합 클립과 노드 이펙트가 구독한다(플레이어는 키 베기가 대신한다).
    /// </summary>
    public event Action<ExchangeCueInfo> OnExchangeCue;

    /// <summary>
    /// <c>comboPlaysAlways</c> 콤보의 노드가 예정 시각까지 안 눌렸다 — 정시에 친 것처럼 그 노드의 콤보 클립을 튼다
    /// (<c>Kind = Scheduled</c>, 대미지·판정 없음, docs/ComboAlwaysPlay D3). 노드마다 입력과 이것 중 먼저 오는 쪽 하나뿐이다.
    /// </summary>
    public event Action<KeySlashInfo> OnComboNodeCue;

    /// <summary>확장 포인트: 포커스 링이 스폰될 때 (키 인덱스, 노드 타입, 위치) 전달.</summary>
    public event Action<int, NodeType, Vector3> OnFocusRingSpawned;
    /// <summary>확장 포인트: 플레이어가 포커스 링을 실제로 맞췄을 때 (키 인덱스, 노드 타입, 위치, 판정 결과) 전달.</summary>
    public event Action<int, NodeType, Vector3, JudgementResult> OnFocusRingResolved;
    /// <summary>확장 포인트: 포커스 링이 맞지 않은 채 수축을 끝냈을 때 (키 인덱스, 노드 타입, 위치) 전달.</summary>
    public event Action<int, NodeType, Vector3> OnFocusRingMissedArrival;

    void Start()
    {
        inputHandler = gameObject.GetComponent<InputHandler>();
        EnsureLayoutInitialized();

        if (inputHandler != null)
            inputHandler.OnKeyPressed += OnKeyboardInput;

#if UNITY_EDITOR
        // 자동 투입은 옵트인이다. 켜 두면 적 무대(EnemyDirector.PrepareStage)가 서기 전에 패턴이 터져
        // 전투 연출이 통째로 빠진 채 판정만 도는 그림이 된다.
        if (debugAutoRunOnStart) DebugSetTestPattern();
#endif
    }

    void OnDestroy()
    {
        if (inputHandler != null)
            inputHandler.OnKeyPressed -= OnKeyboardInput;
    }

    private void OnKeyboardInput(int index) => HandleKey(index, ignoreGuards: false);

    void Update()
    {
#if UNITY_EDITOR
        ProcessDebugInput();
#endif

        // ⚠ 만료보다 먼저 돈다 — 정체된 패턴도 회수되기 전에 남은 합을 다 낸다.
        //   대체 재생(합 커서) → 놓친 노드 넘기기(판정 커서) 순서여야 넘긴 노드의 합이 대체 재생으로 나간다.
        EmitFallbackCues();
        EmitComboNodeCues();
        SkipMissedNodes();
        ExpireOverduePatterns();
        ProcessFocusRingSpawns();
    }

    void LateUpdate()
    {
        UpdateLane();

        // 카메라(Brain)가 이번 프레임 자리를 잡은 뒤에 투영한다 — Update에서 하면 한 프레임 미끄러진다.
        if (promptRing != null)
        {
            var anchor = AnchorLocalOf(promptAnchor != null ? promptAnchor.position : (Vector3?)null);
            if (anchor.HasValue) promptRing.SetAnchoredPosition(anchor.Value + KeyDirection(promptKey) * ringKeyOffset);
        }
    }

    // ── 개시 링(docs/ExploreCombat Step 5) ──
    // 탐색에서 플레이어 선공을 알리는 링 하나. 판정 대상이 아니다 — 표시 없이 고리와 숫자만(FocusRingView.ShowStatic), 그 키를 누르면 교전이 시작된다.
    // 판정 링과 같은 프리팹·같은 투영을 쓰되 활성 링 목록(activeFocusRings)에는 넣지 않는다.
    private FocusRingView promptRing;
    private Transform promptAnchor;
    private int promptKey;

    /// <summary>개시 링을 띄운다(또는 옮긴다). <paramref name="anchor"/>는 적 몸 기준점, <paramref name="key"/>는 0~8.</summary>
    public void ShowPromptRing(Transform anchor, int key)
    {
        promptAnchor = anchor;
        promptKey = Mathf.Clamp(key, 0, 8);

        if (promptRing == null)
        {
            promptRing = Pool.Instance.Get<FocusRingView>(PoolKey.FocusRing, r =>
            {
                r.transform.SetParent(focusRingParent, false);
                r.ShowStatic(promptKey);
            });
        }

        promptRing.ShowStatic(promptKey);
    }

    /// <summary>개시 링을 거둔다. 없으면 아무 일도 없다.</summary>
    public void HidePromptRing()
    {
        if (promptRing == null) return;

        Pool.Release(PoolKey.FocusRing, promptRing);
        promptRing = null;
        promptAnchor = null;
    }

    /// <summary>입력 시한(마지막 입력 시각 + goodWindow)이 지난 패턴을 종료한다. 남은 노드는 미입력이므로 전체 정답 보너스를 취소한다.</summary>
    private void ExpireOverduePatterns()
    {
        while (JudgeTarget != null && Time.time > ExpiryTimeOf(JudgeTarget))
        {
            var expired = JudgeTarget;
            if (!expired.IsComplete)
            {
                // ⚠ 첫 미스 이벤트도 여기서 낸다 — 마지막 노드를 무입력으로 놓치는 경로는 SkipMissedNodes가 안 덮는다.
                //   안 내면 사슬 정타 추적(EnemyDirector.ChainAllMatched)이 안 내려가 특별 처치가 그대로 나가고,
                //   방어 패턴은 아무것도 안 눌러도 안 맞는다.
                bool wasCorrect = expired.AllCorrect;
                expired.MarkIncorrect();
                if (wasCorrect) OnJudgeTargetFirstMiss?.Invoke();
            }

            LaneDropOnExpire(expired);
            CompletePattern(expired);
        }
    }

    /// <summary>
    /// <b>창이 닫힌 노드는 놓친 것으로 넘긴다</b>(마지막 노드 제외 — 그것은 만료가 처리한다).
    ///
    /// <para>예전에는 늦게라도 정답 키를 누르면 Miss로 진행했는데, 지금은 창 밖 입력이 헛손질이라
    /// 넘겨 주는 주체가 없으면 <b>한 노드를 놓치는 순간 그 패턴의 나머지가 전부 헛손질</b>이 된다.</para>
    /// </summary>
    private void SkipMissedNodes()
    {
        var target = JudgeTarget;
        if (target == null || target.IsMash) return;

        while (target.CurrentPosition < target.NodeCount - 1 && Time.time > target.ExpectedTime + goodWindow)
        {
            bool wasCorrect = target.AllCorrect;
            target.MarkIncorrect();
            if (wasCorrect) OnJudgeTargetFirstMiss?.Invoke();
            if (keyLane != null) keyLane.Drop(KeyText(target));
            target.Advance();
        }
    }

    /// <summary>
    /// 패턴이 실제로 회수되는 시각. <b><see cref="ActivePattern.Deadline"/>과 다를 수 있다</b> —
    /// Deadline은 임팩트 앵커(§6·§11)이자 판정 기준이라 절대 밀지 않고, 밀리는 것은 <b>회수</b>뿐이다.
    /// 뒤에 대기 패턴이 있거나 연타면 유예가 없다.
    /// </summary>
    private float ExpiryTimeOf(ActivePattern pattern)
    {
        if (judgeGraceDuration <= 0f) return pattern.Deadline;
        if (pattern.IsMash || activePatterns.Count > 1) return pattern.Deadline;

        return pattern.Deadline + judgeGraceDuration;
    }

    private const float DefaultExposureDuration = 0.5f;

    /// <summary>
    /// 패턴을 큐에 추가한다. 진행 중인 패턴이 있어도 <b>파기하지 않고</b>, 새 패턴의 링 스폰만 즉시 예약한다.
    /// 판정 대상은 선두 패턴이 완료/만료될 때 승계된다.
    /// </summary>
    public void SetPattern(Pattern pattern, IReadOnlyList<float> inputTimes, IReadOnlyList<float> spawnTimes = null,
                           IReadOnlyList<float> exposureDurations = null, bool chained = false, bool isRetry = false,
                           bool finisher = false)
    {
        // 연타는 노드의 나열이 아니라 '창'이다 — 시각이 시작·끝 둘뿐이고 목표 타수는 패턴이 든다.
        int expectedTimes = pattern.ChartTimeCount;

        if (inputTimes == null || inputTimes.Count != expectedTimes)
        {
            string what = pattern.IsMash ? "연타 창(시작·끝) 2개" : $"노드 개수({pattern.AllData.Count})";
            Debug.LogError($"[PatternHandler] '{pattern.name}' 입력 시각 개수({inputTimes?.Count ?? 0})가 {what}와 다릅니다. 패턴을 설정하지 않습니다.", this);
            return;
        }

        // StartTime은 '투입 시각'으로 고정한다 — inputTimes/spawnTimes가 이 시점 기준 상대시간이므로,
        // 나중에 판정 대상으로 승계될 때 다시 잡으면 판정 시각이 통째로 밀린다.
        var active = new ActivePattern(pattern, inputTimes, Time.time, goodWindow)
        {
            Chained = chained, IsRetry = isRetry, Finisher = finisher
        };

        if (pattern.IsMash) ScheduleMashRing(active);
        else ScheduleNodeRings(active, spawnTimes, exposureDurations);

        bool becomesJudgeTarget = activePatterns.Count == 0;
        activePatterns.Add(active);

        // 큐 투입 이벤트는 becomesJudgeTarget 분기보다 먼저 낸다 — 두 이벤트의 순서가 얽히지 않게.
        OnPatternQueued?.Invoke(new PatternQueuedInfo(
            active.Template, active.StartTime, active.FirstNodeTime, active.LastNodeTime, active.Deadline,
            active.BuildNodeTimes(), active.IsRetry));

        if (becomesJudgeTarget) RaiseJudgeTargetBegan();
    }

    /// <summary>
    /// 연타의 링은 <b>하나</b>다. 수축 시간은 <b>창 전체가 아니라 입력 마감까지</b>다 —
    /// 창 전체로 그리면 <b>아직 줄고 있는데 입력이 안 먹는</b> 거짓말이 된다.
    /// </summary>
    private void ScheduleMashRing(ActivePattern active)
    {
        float shrinkDuration = Mathf.Max(active.MashInputDeadline - active.FirstNodeTime, 0.01f);

        scheduledSpawns.Add(new ScheduledSpawn
        {
            owner = active,
            position = 0,
            spawnTime = active.FirstNodeTime,
            shrinkDuration = shrinkDuration
        });
    }

    private void ScheduleNodeRings(ActivePattern active, IReadOnlyList<float> spawnTimes, IReadOnlyList<float> exposureDurations)
    {
        for (int i = 0; i < active.NodeCount; i++)
        {
            float spawnOffset;
            float shrinkDuration;

            if (spawnTimes != null && i < spawnTimes.Count)
            {
                spawnOffset = spawnTimes[i];
                shrinkDuration = active.GetInputTime(i) - spawnOffset;
            }
            else
            {
                // 링은 자리에서 크기만 줄어들 뿐이므로 노출 시간이 곧 수축 시간이다.
                shrinkDuration = exposureDurations != null && i < exposureDurations.Count ? exposureDurations[i] : DefaultExposureDuration;
                spawnOffset = active.GetInputTime(i) - shrinkDuration;
            }

            scheduledSpawns.Add(new ScheduledSpawn
            {
                owner = active,
                position = i,
                spawnTime = active.StartTime + spawnOffset,
                shrinkDuration = shrinkDuration
            });
        }
    }

    /// <summary>현재 판정 대상이 있으면 "판정 대상 시작" 이벤트를 발행한다(없으면 아무것도 안 함).</summary>
    private void RaiseJudgeTargetBegan()
    {
        var target = JudgeTarget;
        if (target != null)
            OnJudgeTargetBegan?.Invoke(new JudgeTargetInfo(target.Template, target.FirstNodeTime, target.LastNodeTime,
                                                           target.Deadline, target.Finisher));
    }

    /// <summary>
    /// 곡 중단 등으로 진행 중인 모든 패턴과 포커스 링을 정리한다.
    ///
    /// <para><b>⚠ <paramref name="notify"/>는 "치우는 것"과 "끝난 것"을 가른다.</b>
    /// 큐만 비우고 무대는 그대로 두어야 하는 호출(튜토리얼 드릴의 실패 재시도)은 <c>false</c>를 넘긴다.</para>
    /// </summary>
    public void ClearAllPatterns(bool notify = true)
    {
        for (int i = activeFocusRings.Count - 1; i >= 0; i--)
            ReleaseFocusRing(activeFocusRings[i].view);
        activeFocusRings.Clear();
        scheduledSpawns.Clear();
        activePatterns.Clear();
        if (keyLane != null) keyLane.Clear();

        if (notify) OnAllPatternsCleared?.Invoke();
    }

    private void EnsureLayoutInitialized()
    {
        if (canvas != null) return;
        canvas = GetComponentInParent<Canvas>();
    }

    // ─────────────────────────── 입력 ───────────────────────────

    /// <summary>
    /// 키 하나. 가드 둘(승계 직후 · 같은 키 채터링)을 지나면 <b>반드시</b> <see cref="OnKeySlash"/>를 한 번 낸다.
    /// </summary>
    /// <summary>
    /// 키 입력을 판정 경로에 직접 넣는다(가드 포함). 탐색 교전의 개시 입력이 그대로 첫 노드가 되게 할 때 쓴다(docs/ExploreCombat).
    /// 그 순간 전투 입력 맵은 아직 꺼져 있었으므로 <c>InputHandler.OnKeyPressed</c>를 거치지 못한 입력이다.
    /// </summary>
    /// <param name="onTime"><c>true</c>면 정시 입력으로 판정한다 — 개시 입력처럼 이미 박에 맞춰 누른 입력을 프레임 경계에서 늦게 넣을 때(QA BUG-8).</param>
    public void InjectKey(int index, bool onTime = false)
    {
        injectOnTime = onTime;
        HandleKey(index, false);
        injectOnTime = false;
    }

    // 다음 판정 한 번을 정시(delta 0)로 본다. InjectKey만 세운다.
    private bool injectOnTime;

    private void HandleKey(int index, bool ignoreGuards)
    {
        if (index < 0 || index >= KeyCount) return;

        var target = JudgeTarget;
        bool mash = target != null && target.IsMash;

        if (!ignoreGuards)
        {
            // 승계 직후의 잔여 입력은 버린다 — 완료와 다음 패턴의 승계가 같은 프레임이라
            // 마지막 타의 여운(더블탭·채터링)이 다음 패턴의 첫 노드 입력이 된다.
            if (IsWithinHandover()) return;

            // 같은 키 채터링 — 한 패턴에 같은 키가 연달아 나올 수 있어 패턴 안에서도 막는다. 연타는 제외(타수가 곧 입력이다).
            if (!mash && handoverIgnoreDuration > 0f && Time.time - lastKeyTime[index] < handoverIgnoreDuration) return;
        }

        lastKeyTime[index] = Time.time;
        keyStreak = index == lastPressedKey ? keyStreak + 1 : 0;
        lastPressedKey = index;
        int pressCount = keyStreak;

        // 패턴 종류마다 입력 처리 하나(docs/NodeKindRefactor). 판정 대상이 없으면 일반 처리(헛손질)로 간다.
        switch (target != null ? target.Template.Kind : PatternKind.Normal)
        {
            case PatternKind.Mash:
                HandleMashHit(index, target);
                RaiseKeySlash(index, pressCount, KeySlashKind.Mash, target.Template, 0, false);
                break;

            default:
                JudgeInput(index, pressCount, target);
                break;
        }
    }

    /// <summary>
    /// 판정 대상에 대한 키 입력 하나 — 정타/변칙타/헛손질을 가른다.
    ///
    /// <list type="bullet">
    /// <item>창 안(|Δ| ≤ goodWindow) + 링이 가리키는 키 → <b>정타</b>(Perfect/Good)</item>
    /// <item>창 안 + 다른 키 → <b>변칙타</b>(타이밍 판정은 그대로, <c>AllCorrect</c>를 깬다 — 방어 패턴이면 이것이 곧 피격이다)</item>
    /// <item>창 밖 → <b>헛손질</b>(아무 상태도 안 바뀐다)</item>
    /// </list>
    /// </summary>
    private void JudgeInput(int index, int pressCount, ActivePattern target)
    {
        if (target == null)
        {
            RaiseKeySlash(index, pressCount, KeySlashKind.Whiff, null, -1, false);
            return;
        }

        float delta = injectOnTime ? 0f : Mathf.Abs(Time.time - target.ExpectedTime);
#if UNITY_EDITOR
        bool forced = debugForcedResult.HasValue;
#else
        const bool forced = false;
#endif
        if (!forced && !NodeJudge.InWindow(delta, goodWindow))
        {
            // comboPlaysAlways 콤보가 판정 대상이면 헛손질이 콤보 클립을 끊지 않는다(D5).
            RaiseKeySlash(index, pressCount, KeySlashKind.Whiff, target.Template, -1, false,
                          animates: !target.Template.ComboPlaysAlways);
            return;
        }

#if UNITY_EDITOR
        JudgementResult result = debugForcedResult ?? Judge(delta);
#else
        JudgementResult result = Judge(delta);
#endif

        int position = target.CurrentPosition;
        float nodeTime = target.ExpectedTime;
        bool matched = NodeJudge.KeyMatches(index, target.ExpectedPointIndex);

        if (!matched || result == JudgementResult.Miss)
        {
            bool wasCorrect = target.AllCorrect;
            target.MarkIncorrect();
            if (wasCorrect) OnJudgeTargetFirstMiss?.Invoke();
        }

        NodeType nodeType = target.GetNodeType(position);
        Vector3 ringPosition = LaneWorldPosition();
        bool isLast = position == target.NodeCount - 1;

        ReleaseRingOf(target, position);

        // 키 베기는 판정 이벤트보다 먼저 낸다 — 절단 각도(EnemyDirector)가 '마지막 적중 키'를 같은 프레임의 완료보다 먼저 알아야 한다.
        // comboPlaysAlways 콤보: 예정 시작으로 이미 튼 노드는 늦은 입력이 다시 틀지 않는다(D3·D5).
        bool animates = true;
        if (target.Template.ComboPlaysAlways)
        {
            animates = position >= target.NextComboNode;
            if (animates) target.NextComboNode = position + 1;
        }

        // 가운데 숫자 반응은 Advance 전에 — 방금 판정된 노드의 숫자를 벤다. 다음 숫자는 LateUpdate가 띄운다.
        if (keyLane != null) keyLane.Cut(KeyText(target), index, matched, result == JudgementResult.Perfect);

        RaiseKeySlash(index, pressCount, matched ? KeySlashKind.Matched : KeySlashKind.OffKey, target.Template, position, isLast, animates,
                      nodeTime, result == JudgementResult.Perfect);

        OnJudged?.Invoke(result, index);
        OnNodeJudged?.Invoke(new NodeJudgedInfo(target.Template, position, target.NodeCount, index, result, target.IsRetry, matched));
        OnFocusRingResolved?.Invoke(index, nodeType, ringPosition, result);

        if (result != JudgementResult.Miss) EmitInputCue(target, position);

        target.Advance();

        // 마지막 노드가 판정된 그 자리에서 완료 처리 → 다음 패턴을 같은 프레임에 즉시 승계한다.
        if (target.IsComplete)
            CompletePattern(target);
    }

    private void RaiseKeySlash(int index, int pressCount, KeySlashKind kind, Pattern template, int position, bool isLast,
                               bool animates = true, float nodeTime = float.NaN, bool perfect = false)
    {
        var target = JudgeTarget;
        float deadline = target != null ? target.Deadline : float.NaN;

        OnKeySlash?.Invoke(new KeySlashInfo(index, pressCount, kind, template, position, isLast, deadline,
                                            songBpm, NextNoteTime(position), animates, nodeTime, perfect));
        OnNodeConnected?.Invoke(index, LaneWorldPosition());
    }

    /// <summary>
    /// 지금 이후 첫 노트의 예정 시각. <paramref name="consumedPosition"/>은 이 입력이 소비한 판정 대상의 노드(헛손질이면 −1) —
    /// 그 노드는 아직 미래일 수 있어(일찍 친 정타) 건너뛴다. 큐 순서가 곧 시간 순서다(§3 패턴 겹침 규칙). 없으면 NaN.
    /// </summary>
    private float NextNoteTime(int consumedPosition)
    {
        float now = Time.time;

        for (int p = 0; p < activePatterns.Count; p++)
        {
            var pattern = activePatterns[p];
            int from = p == 0 ? Mathf.Max(consumedPosition + 1, pattern.CurrentPosition) : 0;

            for (int i = from; i < pattern.NodeCount; i++)
            {
                float t = pattern.StartTime + pattern.GetInputTime(i);
                if (t > now) return t;
            }
        }

        return float.NaN;
    }

    /// <summary>
    /// 패턴 승계 직후의 무시 구간인가. <b>연타는 제외한다</b> — 연타는 창이 열린 순간부터
    /// 타수를 세므로 앞머리를 버리면 그만큼 손해이고, 초과 타격 누수는 자기 완료 규칙이 이미 막는다.
    /// </summary>
    private bool IsWithinHandover()
    {
        if (handoverIgnoreDuration <= 0f) return false;
        if (Time.time - lastCompletionTime >= handoverIgnoreDuration) return false;

        var target = JudgeTarget;
        return target == null || !target.IsMash;
    }

    /// <summary>예전 공개 진입점 — 키 입력과 같다(가드 포함).</summary>
    public void AddPattern(int index) => HandleKey(index, ignoreGuards: false);

    /// <summary>
    /// 연타 타격 하나. <b>어느 키든 유효타이고 타이밍을 보지 않는다</b> — 연타는 "언제"가 아니라
    /// "몇 번"을 묻기 때문이다(창 안의 모든 타격이 Perfect).
    ///
    /// <para><b>⚠ 완료 처리를 하지 않는다</b> — 완료는 <see cref="ExpireOverduePatterns"/>가 <c>Deadline</c>에 한 번만 한다.
    /// <b>⚠ 링도 회수하지 않는다</b> — 링은 남은 시간을 말하는 게이지다.</para>
    /// </summary>
    private void HandleMashHit(int index, ActivePattern target)
    {
        // ⚠ 마무리 일격(playerAttack)이 시작된 뒤의 입력은 조용히 버린다(칼이 안 지나갔는데 몸이 갈라지는 그림).
        if (Time.time >= target.MashInputDeadline) return;

        bool scored = target.ConsumeMashHit();

        if (scored) OnJudged?.Invoke(JudgementResult.Perfect, index);

        if (keyLane != null)
        {
            // 목표 타수를 채운 타격 — 남은 숫자(1)를 벤다(대각 기본 = 키 1 방향). 그다음 0을 띄운다.
            if (scored && target.MashHits == target.Template.MashTargetHits) keyLane.Cut(null, 0, true, true);
            keyLane.SetMashCount(MashRemaining(target), punch: true);
        }

        OnMashHit?.Invoke(new MashHitInfo(
            target.Template, index, scored, target.MashHits, target.Template.MashTargetHits));
    }

    private static int MashRemaining(ActivePattern target) =>
        Mathf.Max(target.Template.MashTargetHits - target.MashHits, 0);

    private static string KeyText(ActivePattern target) => (target.ExpectedPointIndex + 1).ToString();

    // ─────────────────────────── 레인 ───────────────────────────

    /// <summary>
    /// 가운데 숫자 = 판정 대상의 현재 노드 키(연타면 남은 타수). 표시는 그 노드의 쌍만 불투명(docs/FocusRingLane D3).
    /// 숫자는 노드가 판정·넘김될 때까지 남는다 — 표시가 정각에 회수된 뒤의 늦은 Good 창에도 보인다(D8).
    /// </summary>
    private void UpdateLane()
    {
        var target = JudgeTarget;

        if (keyLane != null)
        {
            if (target == null) keyLane.Hide();
            else
            {
                LaneShow(target);
                keyLane.SetNext(NextLaneKey(target));
            }
        }

        for (int i = 0; i < activeFocusRings.Count; i++)
        {
            var node = activeFocusRings[i];
            bool current = node.owner == target && node.position == target.CurrentPosition;
            node.view.SetQueued(!current);
        }
    }

    // 대기 숫자 = 같은 패턴의 다음 노드, 마지막이면 큐에 선 다음 패턴의 첫 노드.
    private int? NextLaneKey(ActivePattern target)
    {
        if (target.CurrentPosition + 1 < target.NodeCount)
        {
            int? next = LaneKeyAt(target, target.CurrentPosition + 1);
            if (next.HasValue) return next;
        }
        if (activePatterns.Count > 1)
            return LaneKeyAt(activePatterns[1], 0);
        return null;
    }

    // ── 레인에 띄울 것 — 패턴 종류마다 여기서 정한다(docs/NodeKindRefactor). KeyLaneView를 부르는 판단은 이 셋에 모은다. ──

    /// <summary>가운데 숫자. 일반 = 지금 노드의 키, 연타 = 남은 타수.</summary>
    private void LaneShow(ActivePattern target)
    {
        switch (target.Template.Kind)
        {
            case PatternKind.Mash: keyLane.SetMashCount(MashRemaining(target), punch: false); break;
            default: keyLane.Show(target.ExpectedPointIndex); break;
        }
    }

    /// <summary>노드 하나가 다음 숫자로 띄울 키. 연타는 숫자가 키가 아니라 없다(null).</summary>
    private static int? LaneKeyAt(ActivePattern pattern, int position)
    {
        switch (pattern.Template.Kind)
        {
            case PatternKind.Mash: return null;
            default: return pattern.GetPointIndex(position);
        }
    }

    /// <summary>만료로 끝나는 패턴의 가운데 숫자를 떨어뜨린다 — 일반은 남은 노드가 있을 때, 연타는 타수를 못 채웠을 때.</summary>
    private void LaneDropOnExpire(ActivePattern expired)
    {
        if (keyLane == null) return;

        switch (expired.Template.Kind)
        {
            case PatternKind.Mash:
                // 연타는 노드를 진행하지 않아 IsComplete가 타수로 선다.
                if (expired.MashHits < expired.Template.MashTargetHits) keyLane.Drop(null);
                break;
            default:
                if (!expired.IsComplete) keyLane.Drop(KeyText(expired));
                break;
        }
    }

    /// <summary>키패드 배치 방향(키 0 = 좌하 … 8 = 우상, 4 = 0). §1-1의 "칼이 끝나는 방향"과 같은 축 — 베어짐 칼선(<see cref="KeyLaneView"/>)도 이것을 쓴다.</summary>
    public static Vector2 KeyDirection(int key) => new Vector2(key % 3 - 1, key / 3 - 1);

    /// <summary>레인 가운데(포커스 링 부모의 로컬). 비면 부모 가운데.</summary>
    private Vector2 LaneLocal()
    {
        if (laneCenter == null || focusRingParent == null) return Vector2.zero;
        return focusRingParent.InverseTransformPoint(laneCenter.position);
    }

    /// <summary>판정·키 입력 이펙트 자리(부모 기준 월드 = 오버레이 캔버스 좌표) — 레인 가운데 하나.</summary>
    private Vector3 LaneWorldPosition() =>
        focusRingParent != null ? focusRingParent.TransformPoint(LaneLocal()) : transform.position;

    /// <summary>개시 링 기준점: 적 몸 월드 앵커(없으면 화면 중앙)를 포커스 링 부모의 로컬 좌표로. 카메라 뒤면 null.</summary>
    private Vector2? AnchorLocalOf(Vector3? anchor)
    {
        if (focusRingParent == null) return null;

        var cam = worldCamera != null ? worldCamera : Camera.main;

        Vector2 screen;
        if (anchor.HasValue && cam != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(anchor.Value);
            if (sp.z <= 0f) return null;
            screen = sp;
        }
        else
        {
            screen = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float margin = (ringKeyOffset + ringScreenMargin) * scale;
        screen.x = Mathf.Clamp(screen.x, Mathf.Min(margin, Screen.width * 0.5f), Mathf.Max(Screen.width - margin, Screen.width * 0.5f));
        screen.y = Mathf.Clamp(screen.y, Mathf.Min(margin, Screen.height * 0.5f), Mathf.Max(Screen.height - margin, Screen.height * 0.5f));

        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(focusRingParent, screen, uiCamera, out Vector2 local);
        return local;
    }


    // ─────────────────────────── 합 신호 ───────────────────────────

    /// <summary>재생 중인 곡의 템포(<see cref="BeginSong"/>이 받은 값). 모르면 0.</summary>
    public float SongBpm => songBpm;

    /// <summary>
    /// 곡이 시작될 때 부른다(<c>ChartPlayer</c>). 합의 박 → 배속 환산에 쓸 템포를 받고,
    /// 밀림 짝 기록과 같은 키 연속 입력 횟수(베기 변주)를 비운다 — 둘 다 범위가 곡 하나다.
    /// </summary>
    public void BeginSong(float bpm)
    {
        songBpm = bpm;
        missPairHistory.Clear();
        lastPressedKey = -1;
        keyStreak = 0;
#if UNITY_EDITOR
        ResetDebugScript();
#endif
    }

    /// <summary>입력으로 합을 낸다. 커서보다 앞선 노드는 이미 냈으므로 무시하고, 커서를 그 다음으로 민다.</summary>
    private void EmitInputCue(ActivePattern target, int position)
    {
        if (!target.Template.HasNodeReactions || position > target.NodeCount - 2 || position < target.NextCueNode) return;

        while (target.NextCueNode < position) EmitFallbackAt(target, target.NextCueNode);

        target.NextCueNode = position + 1;
        OnExchangeCue?.Invoke(new ExchangeCueInfo(
            target.Template, position, target.NodeCount, target.StartTime + target.GetInputTime(position),
            true, null, -1, songBpm, target.IsRetry));
    }

    /// <summary>
    /// 대체 재생 — 판정 대상의 합 커서 노드가 Good 창을 닫았는데 아직 신호가 안 나갔으면 지금 낸다.
    /// </summary>
    private void EmitFallbackCues()
    {
        var target = JudgeTarget;
        if (target == null || !target.Template.HasNodeReactions) return;

        while (target.NextCueNode <= target.NodeCount - 2)
        {
            int position = target.NextCueNode;
            float nodeTime = target.StartTime + target.GetInputTime(position);
            if (Time.time < nodeTime + goodWindow) return;

            EmitFallbackAt(target, position);
        }
    }

    /// <summary>
    /// 예정 시작 — <c>comboPlaysAlways</c> 판정 대상의 콤보 커서 노드가 예정 시각에 닿았는데 아직 입력이 없으면 지금 낸다
    /// (docs/ComboAlwaysPlay D3). 창이 닫힐 때가 아니라 예정 시각이다 — 마지막 노드도 와인드업째 정시에 나간다.
    /// </summary>
    private void EmitComboNodeCues()
    {
        var target = JudgeTarget;
        if (target == null || !target.Template.HasNodeReactions || !target.Template.ComboPlaysAlways) return;

        while (target.NextComboNode < target.NodeCount)
        {
            int position = target.NextComboNode;
            if (Time.time < target.StartTime + target.GetInputTime(position)) return;

            target.NextComboNode = position + 1;
            OnComboNodeCue?.Invoke(new KeySlashInfo(target.Template.AllData[position].index, 0, KeySlashKind.Scheduled,
                target.Template, position, position == target.NodeCount - 1, target.Deadline,
                songBpm, NextNoteTime(position)));
        }
    }

    /// <summary>노드 하나의 대체 재생 신호를 내고 커서를 넘긴다(밀림 짝을 여기서 고른다).</summary>
    private void EmitFallbackAt(ActivePattern target, int position)
    {
        float nodeTime = target.StartTime + target.GetInputTime(position);
        target.NextCueNode = position + 1;

        ExchangeMissSet set = target.Template.ExchangeMissSet != null ? target.Template.ExchangeMissSet : defaultExchangeMissSet;
        int pairIndex = PickMissPair(set);
        if (pairIndex < 0) set = null;

        OnExchangeCue?.Invoke(new ExchangeCueInfo(
            target.Template, position, target.NodeCount, nodeTime, false, set, pairIndex, songBpm, target.IsRetry));
    }

    /// <summary>세트에서 지금까지 나온 것과 다른 짝을 고른다. 세트가 없거나 비었으면 −1.</summary>
    private int PickMissPair(ExchangeMissSet set)
    {
        if (set == null || set.Count == 0) return -1;

        if (!missPairHistory.TryGetValue(set, out var used))
        {
            used = new List<int>();
            missPairHistory[set] = used;
        }

        return MissPairPicker.Next(set.Count, used, UnityEngine.Random.value);
    }

    private JudgementResult Judge(float delta) => NodeJudge.Timing(delta, perfectWindow, goodWindow);

    // ─────────────────────────── 완료 · 취소 ───────────────────────────

    /// <summary>
    /// 살아 있는 패턴을 <b>전부</b> 회수한다(잔여 삽입이 채보 시계를 밀 때). FIFO로, 완료 이벤트에
    /// <c>Cancelled</c>를 실어 보낸다. <b>⚠ <c>OnPatternComplete</c> 디스패치 안에서 부르면 안 된다.</b>
    /// </summary>
    /// <returns>회수한 패턴 수.</returns>
    public int CancelQueuedPatterns()
    {
        int cancelled = 0;

        while (activePatterns.Count > 0)
        {
            var queued = activePatterns[0];
            activePatterns.RemoveAt(0);
            ClearNodesOf(queued);
            cancelled++;

            OnPatternComplete?.Invoke(new PatternCompletionInfo(
                false, queued.Template, queued.LastNodeTime, -1f, queued.Deadline,
                queued.IsRetry, cancelled: true));
        }

        return cancelled;
    }

    /// <summary>패턴을 종료하고 그 패턴에 속한 링을 즉시 회수한 뒤, 다음 패턴을 판정 대상으로 승계한다.</summary>
    private void CompletePattern(ActivePattern pattern)
    {
        lastCompletionTime = Time.time;

        activePatterns.Remove(pattern);
        ClearNodesOf(pattern);

        float nextLastNodeTime = activePatterns.Count > 0 ? activePatterns[0].LastNodeTime : -1f;
        OnPatternComplete?.Invoke(new PatternCompletionInfo(
            pattern.AllCorrect, pattern.Template, pattern.LastNodeTime, nextLastNodeTime, pattern.Deadline, pattern.IsRetry));

        RaiseJudgeTargetBegan(); // 승계된 다음 판정 대상의 결정타 예약 (다음이 없으면 no-op)
    }

    // ─────────────────────────── 포커스 링 ───────────────────────────

    private void ProcessFocusRingSpawns()
    {
        for (int i = scheduledSpawns.Count - 1; i >= 0; i--)
        {
            if (Time.time < scheduledSpawns[i].spawnTime) continue;

            SpawnFocusRing(scheduledSpawns[i].owner, scheduledSpawns[i].position, scheduledSpawns[i].shrinkDuration);
            scheduledSpawns.RemoveAt(i);
        }
    }

    private void SpawnFocusRing(ActivePattern owner, int position, float duration)
    {
        int pointIndex = owner.GetPointIndex(position);
        Vector2 targetLocalPos = LaneLocal();
        NodeType nodeType = owner.GetNodeType(position);

        var ring = Pool.Instance.Get<FocusRingView>(PoolKey.FocusRing, r =>
        {
            r.transform.SetParent(focusRingParent, false);
            r.Initialize(pointIndex + 1, null, nodeType, targetLocalPos, duration);
        });
        ring.OnArrived += HandleFocusRingArrived;

        activeFocusRings.Add(new ActiveNode { owner = owner, position = position, view = ring });

        OnFocusRingSpawned?.Invoke(pointIndex, nodeType, ring.transform.position);
    }

    private void HandleFocusRingArrived(FocusRingView ring)
    {
        ring.OnArrived -= HandleFocusRingArrived;

        RemoveRingEntry(ring);

        OnFocusRingMissedArrival?.Invoke(ring.PointIndex, ring.Type, ring.transform.position);

        Pool.Release(PoolKey.FocusRing, ring);
    }

    private void RemoveRingEntry(FocusRingView ring)
    {
        for (int i = 0; i < activeFocusRings.Count; i++)
        {
            if (activeFocusRings[i].view != ring) continue;

            activeFocusRings.RemoveAt(i);
            return;
        }
    }

    /// <summary>판정된 링 하나를 회수한다. 같은 패턴에 같은 키가 다시 나와도 (owner, position)으로 맞는 것만 회수된다.</summary>
    private void ReleaseRingOf(ActivePattern owner, int position)
    {
        for (int i = 0; i < activeFocusRings.Count; i++)
        {
            if (activeFocusRings[i].owner != owner || activeFocusRings[i].position != position) continue;

            ReleaseFocusRing(activeFocusRings[i].view);
            activeFocusRings.RemoveAt(i);
            return;
        }
    }

    /// <summary>패턴 완료/만료 시 그 패턴에 속한 포커스 링과 남은 스폰 예약을 즉시 정리한다.</summary>
    private void ClearNodesOf(ActivePattern owner)
    {
        for (int i = activeFocusRings.Count - 1; i >= 0; i--)
        {
            if (activeFocusRings[i].owner != owner) continue;

            ReleaseFocusRing(activeFocusRings[i].view);
            activeFocusRings.RemoveAt(i);
        }

        for (int i = scheduledSpawns.Count - 1; i >= 0; i--)
        {
            if (scheduledSpawns[i].owner != owner) continue;

            scheduledSpawns.RemoveAt(i);
        }
    }

    private void ReleaseFocusRing(FocusRingView ring)
    {
        ring.OnArrived -= HandleFocusRingArrived;
        Pool.Release(PoolKey.FocusRing, ring);
    }
}
