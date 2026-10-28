using System;
using System.Collections.Generic;
using PatternSpace;
using UnityEngine;
using UnityEngine.InputSystem;

public class PatternHandler : MonoBehaviour
{
    [SerializeField] private Point[] patternPoints = new Point[9];
    [SerializeField] private InputHandler inputHandler;
    [SerializeField] private PatternLineRenderer lineRenderer;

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
             "채보의 엔트리 간 최소 간격이 0.4초라, 다음 패턴의 정상 입력은 완료로부터 최소 0.2초 뒤에 온다.")]
    [Min(0f)]
    [SerializeField] private float handoverIgnoreDuration = 0.08f;

    [Header("Line")]
    [SerializeField] private float lineFadeDuration = 0.2f;

    [Header("Hit Area")]
    [Range(0.1f, 1f)][SerializeField] private float inactiveHitAreaRatio = 0.5f;

    [Header("Guide Line")]
    [SerializeField] private PatternLineRenderer guideLineRenderer;
    [SerializeField] private float guideFadeDuration = 0.2f;
    [Tooltip("가이드 색조 — 플레이어가 베는 패턴(Attacker.Player).")]
    [SerializeField] private Color guideAttackColor = new Color(1f, 0.495283f, 0.495283f);
    [Tooltip("가이드 색조 — 적의 공격을 패링하는 패턴(Attacker.Enemy).")]
    [SerializeField] private Color guideDefendColor = new Color(0.45f, 0.7f, 1f);
    [Tooltip("가이드 색조 — 연타 노트. (연타는 이을 순서가 없어 가이드 자체를 그리지 않으므로 지금은 쓰이지 않는다.)")]
    [SerializeField] private Color guideMashColor = new Color(1f, 0.85f, 0.3f);
    [Tooltip("가이드 색조 — 사슬 중간 타격(killOnSuccess가 꺼진 엔트리).")]
    [SerializeField] private Color guideChainColor = new Color(0.7f, 0.45f, 1f);

    [Header("Focus Ring")]
    [SerializeField] private RectTransform focusRingParent;
    [SerializeField] private Color[] focusRingColorPalette;
    [Tooltip("링의 시작 크기 배율. 노브 크기의 몇 배에서 줄어들기 시작할지.")]
    [SerializeField] private float focusRingStartScale = 2f;

    [Header("Exchange")]
    [Tooltip("놓친 노드(대체 재생)에서 쓸 공용 밀림 짝 세트. 패턴이 자기 세트(Pattern.exchangeMissSet)를 지정하지 않았을 때 쓰인다.\n" +
             "비우면 그런 패턴은 합 원소를 그대로 재생한다.")]
    [SerializeField] private ExchangeMissSet defaultExchangeMissSet;

    [Header("Knob")]
    [Tooltip("노브(Point/Visual) 표시·숨김 페이드 시간(초).")]
    [SerializeField] private float knobFadeDuration = 0.12f;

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
    [SerializeField] private bool debugAutoPerfect = false; // 자동 Perfect(오토플레이) 토글 상태

    /// <summary>디버그 강제 입력 시 <see cref="AddPattern"/>이 이 값을 사용해 판정을 대체한다. 세팅→ForceDown→즉시 클리어.</summary>
    private JudgementResult? debugForcedResult;

    /// <summary>인스펙터 하이라이트용: 마지막으로 발동한 디버그 판정 모드.</summary>
    private JudgementResult? debugLastUsedMode;
    public JudgementResult? DebugLastUsedMode => debugLastUsedMode;

    /// <summary>
    /// 오토플레이(자동 Perfect)가 켜져 있는가. <b>패턴 밖 판정(기습 회피)도 이 스위치 하나를 따른다</b> —
    /// 회피가 자기 토글을 들면 "패턴만 오토 / 회피만 오토"라는 아무도 원하지 않는 조합이 생긴다.
    /// </summary>
    public bool DebugAutoPerfect => debugInputEnabled && debugAutoPerfect;

    /// <summary>
    /// 채보 없이 패턴 하나를 지금 투입한다. <c>debugInputTimes</c>가 비었거나 노드 수와 안 맞으면
    /// <b>균등 간격으로 자동 생성</b>한다 — 패턴을 바꿀 때마다 배열을 손보지 않아도 되게.
    ///
    /// <para>적 연출까지 보려면 <b>먼저 <c>EnemyDirector</c>의 <c>Debug: Prepare Stage</c></b>를 눌러야 한다.
    /// 정상 재생에서는 <c>ChartPlayer</c>가 카운트다운에서 무대를 세우지만 이 경로엔 그게 없다.</para>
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

    /// <summary>판정 대상의 다음 노드를 <paramref name="forced"/> 판정으로 강제 입력한다. 기존 입력 파이프라인을 그대로 재사용한다.</summary>
    public void DebugForceInput(JudgementResult forced)
    {
        if (!debugInputEnabled) return;

        var target = JudgeTarget;
        if (target == null) return;

        int index = target.ExpectedPointIndex;
        debugForcedResult = forced;
        debugLastUsedMode = forced;
        patternPoints[index].ForceDown(); // OnPointPressed → AddPattern 경로를 그대로 탄다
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
        }

        if (debugAutoPerfect)
        {
            var target = JudgeTarget;
            if (target != null && Time.time >= target.ExpectedTime)
                DebugForceInput(JudgementResult.Perfect); // 도달 타이밍에 맞춰 프레임당 1노드씩 자동 진행
        }
    }
#endif

    /// <summary>스트로크(마우스 드래그 또는 키보드 연속 입력) 진행 중 여부.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>마우스로 끌고 있는 중인지. Point가 '지나가며 입력'을 인정할지 판단하는 데 쓴다 — 키보드 스트로크 중 마우스 호버는 입력이 아니다.</summary>
    public bool IsMouseDragging => IsDragging && !isKeyboardStroke;

    /// <summary>
    /// 살아 있는 패턴들(투입 순서). 채보는 다음 패턴의 노드를 이전 패턴이 끝나기 전에 스폰해야 하므로
    /// 여러 패턴이 동시에 '연출 중'일 수 있다. 반면 입력(판정) 시각은 서로 겹치지 않으므로
    /// 판정 대상(<see cref="JudgeTarget"/>)은 언제나 선두 하나뿐이다.
    /// </summary>
    private readonly List<ActivePattern> activePatterns = new List<ActivePattern>();

    /// <summary>현재 입력을 받는 패턴. 선두 패턴이 완료/만료되면 즉시 다음 패턴으로 승계된다.</summary>
    private ActivePattern JudgeTarget => activePatterns.Count > 0 ? activePatterns[0] : null;

    /// <summary>
    /// 아직 살아 있는 패턴이 있는가(연출 중 포함). 스테이지 종료 판정이 "화면에 남은 것이 없다"를 묻는다.
    ///
    /// <para><b>읽기 게터는 §7의 관심사 분리와 어긋나지 않는다</b> — 그 규율은 <i>판정 파이프라인을
    /// 연출을 위해 고치지 말라</i>는 것이고, <see cref="IsDragging"/>·<see cref="DebugAutoPerfect"/>가
    /// 이미 같은 성격이다.</para>
    /// </summary>
    public bool HasActivePatterns => activePatterns.Count > 0;

    /// <summary>
    /// 지금 판정 대상이 재시도본인가. <c>OnJudged</c>는 인덱스만 주므로 채점기가 이것을 물어보는 것이
    /// 유일한 수단이다(노트 단위로 누적을 뺄지 정해야 한다).
    /// </summary>
    public bool JudgeTargetIsRetry => JudgeTarget != null && JudgeTarget.IsRetry;

    /// <summary>마지막으로 패턴이 완료/만료된 시각. 승계 직후의 잔여 입력을 거르는 데 쓴다.</summary>
    private float lastCompletionTime = -999f;

    private readonly List<int> connectedIndices = new List<int>();
    private readonly bool[] hitAreaUsage = new bool[9];
    private readonly bool[] knobUsage = new bool[9];
    private Canvas canvas;
    private Camera canvasCamera;
    private bool isKeyboardStroke;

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

    // 밀림 짝 고르기의 '이번 바퀴에 나온 번호' — 세트마다 하나. 공용 세트도 세트 하나라
    // 그 기록은 공용 세트를 쓰는 모든 패턴이 공유한다(패턴이 바뀌어도 같은 짝이 연달아 안 나온다).
    private readonly Dictionary<ExchangeMissSet, List<int>> missPairHistory = new Dictionary<ExchangeMissSet, List<int>>();

    // 재생 중인 곡의 템포. 합 클립의 박 → 배속 환산에 실어 보낸다. 0이면 모른다(배속 1).
    private float songBpm;

    private readonly List<ScheduledSpawn> scheduledSpawns = new List<ScheduledSpawn>();
    private readonly List<ActiveNode> activeFocusRings = new List<ActiveNode>();
    private int spawnCounter;

    public event Action<JudgementResult, int> OnJudged;
    public event Action<PatternCompletionInfo> OnPatternComplete; // 패턴 완료(완주/만료) 순간의 페이로드. 성공/실패·타이밍·다음 패턴 정보를 담는다.

    /// <summary>확장 포인트: 패턴이 <b>큐에 투입되는 순간</b>(판정 대상이 되기 훨씬 전). 등장에 시간이 걸리는 연출(베이는 표적)이 구독한다.</summary>
    public event Action<PatternQueuedInfo> OnPatternQueued;
    /// <summary>확장 포인트: <see cref="ClearAllPatterns"/>로 전부 정리된 순간(곡 중단 등). 외부 연출이 잔존물을 회수하는 데 쓴다.</summary>
    public event Action OnAllPatternsCleared;

    /// <summary>판정 대상이 선두가 되는 순간(최초 투입/승계). 캐릭터 액션이 성공 애니 조기 시작을 예약하는 데 쓴다.</summary>
    public event Action<JudgeTargetInfo> OnJudgeTargetBegan;
    /// <summary>판정 대상의 AllCorrect가 처음 깨지는 순간(오답/타이밍Miss 공통, 패턴당 1회). 힛 애니 재생·성공 애니 취소에 쓴다.</summary>
    public event Action OnJudgeTargetFirstMiss;
    /// <summary>확장 포인트: 새 노드가 라인에 연결될 때마다 (index, 월드 좌표) 전달.</summary>
    /// <summary>
    /// 확장 포인트: <b>연타 타격 하나</b>. 목표 타수를 넘긴 초과 타격에서도 발행된다
    /// (그때는 <c>Scored</c>가 false — 점수만 안 오르고 연출은 전부 나온다).
    ///
    /// <para>구독자 다섯: 타격 모션(<c>CharacterActionPlayer</c>) · 히트스톱 · 게이지 라벨 ·
    /// 적 리액션(<c>EnemyDirector</c>) · 월드 이펙트(<c>PatternEffectDirector</c>).</para>
    /// </summary>
    public event Action<MashHitInfo> OnMashHit;

    public event Action<int, Vector3> OnNodeConnected;

    /// <summary>
    /// 확장 포인트: 노드 하나의 판정 — <b>어느 패턴의 몇 번째 노드</b>인지를 싣는다(<see cref="OnJudged"/>는 인덱스만 준다).
    /// 체력(<c>EnemyDirector</c>)이 구독한다. 오답 인덱스·연타는 내지 않는다.
    /// </summary>
    public event Action<NodeJudgedInfo> OnNodeJudged;

    /// <summary>
    /// 확장 포인트: 합을 <b>지금 시작하라</b>는 신호. 노드 0 … n−2마다 정확히 한 번 —
    /// Good/Perfect 입력 순간이거나, 끝까지 입력이 없으면 그 노드의 Good 창이 닫히는 순간(대체 재생).
    /// 플레이어·적 합 클립과 노드 이펙트가 구독한다.
    /// </summary>
    public event Action<ExchangeCueInfo> OnExchangeCue;

    /// <summary>확장 포인트(캐릭터 액션): 포커스 링이 스폰될 때 (Point 인덱스, 노드 타입, 월드 좌표) 전달.</summary>
    public event Action<int, NodeType, Vector3> OnFocusRingSpawned;
    /// <summary>확장 포인트(캐릭터 액션): 플레이어가 포커스 링을 실제로 맞췄을 때 (Point 인덱스, 노드 타입, 월드 좌표, 판정 결과) 전달.</summary>
    public event Action<int, NodeType, Vector3, JudgementResult> OnFocusRingResolved;
    /// <summary>확장 포인트(캐릭터 액션): 포커스 링이 맞지 않은 채 수축을 끝냈을 때 (Point 인덱스, 노드 타입, 월드 좌표) 전달.</summary>
    public event Action<int, NodeType, Vector3> OnFocusRingMissedArrival;

    void Start()
    {
        inputHandler = gameObject.GetComponent<InputHandler>();
        EnsureLayoutInitialized();

        for (int i = 0; i < patternPoints.Length; i++)
        {
            patternPoints[i].Initialize(i, this); // 배열 순서가 Point 인덱스의 진실의 원천이다
            patternPoints[i].OnPointDown += OnPointPressed;
            patternPoints[i].OnPointUp += OnPointReleased;
        }

        if (inputHandler != null)
            inputHandler.OnKeyPressed += OnKeyboardInput;

        RefreshJudgeTargetVisuals();
        ApplyKnobVisibility(0f); // 패턴 없는 초기 상태 → 9개 전부 숨김. 첫 프레임 깜빡임을 막으려 즉시 적용한다.

        // 자동 투입은 옵트인이다. 켜 두면 적 무대(EnemyDirector.PrepareStage)가 서기 전에 패턴이 터져
        // 전투 연출이 통째로 빠진 채 판정만 도는 그림이 된다.
        if (debugAutoRunOnStart) DebugSetTestPattern();
    }

    void OnDestroy()
    {
        foreach (var point in patternPoints)
        {
            point.OnPointDown -= OnPointPressed;
            point.OnPointUp -= OnPointReleased;
        }

        if (inputHandler != null)
            inputHandler.OnKeyPressed -= OnKeyboardInput;
    }

    private void OnKeyboardInput(int index)
    {
        patternPoints[index].ForceDown();
    }

    void Update()
    {
#if UNITY_EDITOR
        ProcessDebugInput();
#endif

        // ⚠ 만료보다 먼저 돈다 — 정체된 패턴도 회수되기 전에 남은 합을 다 낸다
        //   (마지막 합 노드의 창 끝 ≤ Deadline이므로 언제나 성립한다).
        EmitFallbackCues();
        ExpireOverduePatterns();
        ProcessFocusRingSpawns();

        if (!IsDragging) return;

        if (isKeyboardStroke)
        {
            var target = JudgeTarget;
            if (target == null || Time.time > ExpiryTimeOf(target))
                EndStroke();
            return;
        }

        // 포인트 밖에서 마우스를 뗀 경우 드래그 종료
        if (!(Mouse.current != null && Mouse.current.leftButton.isPressed))
        {
            EndStroke();
            return;
        }

        if (lineRenderer != null && Mouse.current != null)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                lineRenderer.rectTransform, Mouse.current.position.ReadValue(), canvasCamera, out Vector2 localPoint);
            lineRenderer.SetLiveEndPoint(localPoint);
        }
    }

    /// <summary>입력 시한(마지막 입력 시각 + goodWindow)이 지난 패턴을 종료한다. 남은 노드는 미입력이므로 전체 정답 보너스를 취소한다.</summary>
    private void ExpireOverduePatterns()
    {
        while (JudgeTarget != null && Time.time > ExpiryTimeOf(JudgeTarget))
        {
            var expired = JudgeTarget;
            if (!expired.IsComplete)
                expired.MarkIncorrect();

            CompletePattern(expired);
        }
    }

    /// <summary>
    /// 패턴이 실제로 회수되는 시각. <b><see cref="ActivePattern.Deadline"/>과 다를 수 있다</b> —
    /// Deadline은 임팩트 앵커(§6·§11)이자 판정 기준이라 절대 밀지 않고, 밀리는 것은 <b>회수</b>뿐이다.
    ///
    /// <para><b>왜 필요한가</b>: 중간 노드는 늦어도 입력이 먹지만(늦은 만큼 Miss로 판정되고 진행된다)
    /// <b>마지막 노드만은 늦으면 패턴이 이미 없어서 아무 반응도 없다</b>. 그래서 마지막 노드의 지각 허용치만
    /// 구조적으로 <c>goodWindow</c>(0.1초)로 좁고, 그 비대칭이 그대로 조작감이 된다.
    /// <see cref="judgeGraceDuration"/>는 그 창만 늘린다 — <b>판정 결과는 그대로다</b>(늦으면 여전히 Miss).</para>
    ///
    /// <para><b>⚠ 뒤에 대기 패턴이 있으면 유예가 없다.</b> 늘린 만큼 다음 패턴의 승계가 밀리고,
    /// 그 사이 입력이 이미 끝난 패턴으로 흘러 들어간다(채보는 엔트리 간격이 최소 0.4초다).
    /// 유예는 <b>"다음 시퀀스가 아직 없을 때"</b>만 성립한다.</para>
    ///
    /// <para><b>⚠ 연타는 제외한다.</b> 연타의 입력 마감은 <c>MashInputDeadline</c>이 따로 들고 있어
    /// 회수만 늦추면 <b>입력은 이미 닫혔는데 성패 확정과 마무리 일격만 늦게 오는</b> 어긋남이 된다.</para>
    /// </summary>
    private float ExpiryTimeOf(ActivePattern pattern)
    {
        if (judgeGraceDuration <= 0f) return pattern.Deadline;
        if (pattern.IsMash || activePatterns.Count > 1) return pattern.Deadline;

        return pattern.Deadline + judgeGraceDuration;
    }

    private const float DefaultExposureDuration = 0.5f;

    /// <summary>
    /// 패턴을 큐에 추가한다. 진행 중인 패턴이 있어도 <b>파기하지 않고</b>, 새 패턴의 노드 스폰만 즉시 예약한다.
    /// 판정 대상은 선두 패턴이 완료/만료될 때 승계된다.
    ///
    /// <paramref name="spawnTimes"/>가 주어지면(채보 재생 경로) 이미 구운 스폰 시각을 그대로 사용하고,
    /// 없으면(디버그/수동 테스트 경로) <paramref name="exposureDurations"/>(없으면 기본값)를 그대로 수축 시간으로 쓴다.
    /// </summary>
    public void SetPattern(Pattern pattern, IReadOnlyList<float> inputTimes, IReadOnlyList<float> spawnTimes = null, IReadOnlyList<float> exposureDurations = null, bool chained = false, bool isRetry = false)
    {
        // 연타는 노드의 나열이 아니라 '창'이다 — 시각이 시작·끝 둘뿐이고 목표 타수는 패턴이 든다.
        int expectedTimes = pattern.IsMash ? 2 : pattern.AllData.Count;

        if (inputTimes == null || inputTimes.Count != expectedTimes)
        {
            string what = pattern.IsMash ? "연타 창(시작·끝) 2개" : $"노드 개수({pattern.AllData.Count})";
            Debug.LogError($"[PatternHandler] '{pattern.name}' 입력 시각 개수({inputTimes?.Count ?? 0})가 {what}와 다릅니다. 패턴을 설정하지 않습니다.", this);
            return;
        }

        // StartTime은 '투입 시각'으로 고정한다 — inputTimes/spawnTimes가 이 시점 기준 상대시간이므로,
        // 나중에 판정 대상으로 승계될 때 다시 잡으면 판정 시각이 통째로 밀린다.
        var active = new ActivePattern(pattern, inputTimes, Time.time, goodWindow) { Chained = chained, IsRetry = isRetry };

        if (pattern.IsMash) ScheduleMashRing(active);
        else ScheduleNodeRings(active, spawnTimes, exposureDurations);

        bool becomesJudgeTarget = activePatterns.Count == 0;
        activePatterns.Add(active);

        // 판정 대상이 되는지와 무관하게 호출한다 — 큐에 얹히기만 한 패턴도 링은 지금부터 스폰되므로,
        // 그 링이 앉을 노브가 같은 시각에 떠 있어야 한다(감춰진 노브 위에서 링이 줄어들면 타이밍 단서가 깨진다).
        ApplyKnobVisibility(knobFadeDuration);

        // 큐 투입 이벤트는 becomesJudgeTarget 분기보다 먼저 낸다 — 두 이벤트의 순서가 얽히지 않게.
        OnPatternQueued?.Invoke(new PatternQueuedInfo(
            active.Template, active.StartTime, active.FirstNodeTime, active.LastNodeTime, active.Deadline,
            active.BuildNodeTimes(), active.IsRetry));

        if (becomesJudgeTarget)
        {
            RefreshJudgeTargetVisuals();
            RaiseJudgeTargetBegan();
        }
    }

    /// <summary>
    /// 연타의 링은 <b>하나</b>다. 자리는 유일한 노드(게이지 자리)이고 수축 시간은
    /// <b>창 전체가 아니라 입력 마감까지</b>다 — 마무리 일격이 시작되면 입력이 닫히므로,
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
            int pointIndex = active.GetPointIndex(i);
            float spawnOffset;
            float shrinkDuration;

            if (spawnTimes != null && i < spawnTimes.Count)
            {
                spawnOffset = spawnTimes[i];
                shrinkDuration = active.GetInputTime(i) - spawnOffset;
            }
            else
            {
                // 링은 Point 자리에서 크기만 줄어들 뿐 이동하지 않으므로 노출 시간이 곧 수축 시간이다
                // (낙하 노드 시절엔 화면 기하로 행마다 속도를 역산해야 했다).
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
            OnJudgeTargetBegan?.Invoke(new JudgeTargetInfo(target.Template, target.FirstNodeTime, target.LastNodeTime, target.Deadline));
    }

    /// <summary>
    /// 곡 중단 등으로 진행 중인 모든 패턴과 포커스 링을 정리한다.
    ///
    /// <para><b>⚠ <paramref name="notify"/>는 "치우는 것"과 "끝난 것"을 가른다.</b>
    /// <c>OnAllPatternsCleared</c>의 뜻은 <i>"곡이 끝났다 — 잔존물을 회수하라"</i>이고
    /// <c>EnemyDirector</c>가 그것을 듣고 <b>무대의 적을 통째로 소멸시킨다</b>.
    /// 그래서 <b>큐만 비우고 무대는 그대로 두어야 하는 호출</b>(튜토리얼 드릴의 실패 재시도)은 <c>false</c>를 넘긴다 —
    /// 안 그러면 한 번 실패할 때마다 <b>허물이 전부 사라진 빈 무대에서 재시도</b>하게 된다.</para>
    /// </summary>
    public void ClearAllPatterns(bool notify = true)
    {
        for (int i = activeFocusRings.Count - 1; i >= 0; i--)
            ReleaseFocusRing(activeFocusRings[i].view);
        activeFocusRings.Clear();
        scheduledSpawns.Clear();
        activePatterns.Clear();

        ResetPointColors();
        TriggerLineFadeOut();
        RefreshJudgeTargetVisuals();
        ApplyKnobVisibility(knobFadeDuration);

        if (notify) OnAllPatternsCleared?.Invoke();
    }

    /// <summary>씬/캔버스 참조가 아직 없으면(에디터에서 Play 모드 없이 굽는 툴이 호출하는 경우 포함) 초기화한다.</summary>
    private void EnsureLayoutInitialized()
    {
        if (canvas != null) return;
        canvas = GetComponentInParent<Canvas>();
        canvasCamera = canvas != null ? canvas.worldCamera : null;
    }

    private void OnPointPressed(int index)
    {
        // 승계 직후의 잔여 입력은 버린다. 완료(마지막 노드 판정)와 다음 패턴의 승계가 같은 프레임이라
        // (CompletePattern), 마지막 타의 여운 - 더블탭 · 키 채터링 · 같은 Point 위에서 다시 튀는
        // OnPointerEnter - 이 그대로 다음 패턴의 첫 노드 입력이 되어 큰 음수 delta로 Miss를 먹인다.
        // ⚠ 이 위험은 연타가 이미 알고 막아 둔 것과 같은 것이다(연타는 완료를 미뤄 막는다).
        //   일반 패턴은 완료를 미룰 수 없으므로(다음 패턴이 곧바로 판정 대상이어야 한다) 입력 쪽에서 막는다.
        // ⚠ 정상 입력은 못 먹는다 - 다음 패턴의 첫 노드는 엔트리 최소 간격(0.4초) 때문에
        //   완료로부터 최소 0.2초 뒤에야 자기 판정 창에 들어온다.
        if (IsWithinHandover())
            return;

        if (!IsDragging)
            BeginStroke();

        // ⚠ 연타는 정의상 같은 Point를 계속 누른다 — 아래 두 가드가 그대로 걸리면
        // 2타부터 전부 삼켜지고(중복 가드), 대각선 입력 하나가 두 타로 세어진다(통과 노드).
        // 획도 그리지 않는다(연타는 잇는 것이 아니다).
        if (JudgeTarget != null && JudgeTarget.IsMash)
        {
            AddPattern(index);
            return;
        }

        // 이번 패턴에서 이미 입력된 Point는 무시한다 (드래그 재진입 / 통과 노드 중복 방지).
        // connectedIndices는 패턴이 끝날 때마다 클리어되므로, 다음 패턴에서 같은 Point를 다시 쓸 수 있다.
        // (예전에는 이 역할을 Point.isBusy가 했는데, 그건 스트로크가 끝나야만 풀려 패턴 경계에서 입력이 삼켜졌다.)
        //
        // ⚠ 단 '지금 기다리는 노드'는 이 가드에서 빼야 한다. 이 기록에는 오답 입력도 함께 쌓이므로
        //   (AppendPointToLine이 판정과 무관하게 부른다), 뒤에 나올 노드를 순서 전에 한 번 스치면
        //   그 노드가 그 패턴에서 영영 막힌다 — 제때 눌러도 색도 소리도 없이 삼켜진다.
        //   판정 대상은 Advance로 즉시 다음 노드로 넘어가고 한 패턴에 같은 인덱스가 두 번 나올 수 없으므로
        //   (Pattern.OnValidate), 이 예외가 중복 판정을 만들지는 않는다.
        if (connectedIndices.Contains(index) && index != JudgeTarget?.ExpectedPointIndex)
            return;

        if (connectedIndices.Count > 0)
        {
            int passIndex = GetPassThroughIndex(connectedIndices[^1], index);
            if (passIndex != -1)
                patternPoints[passIndex].ForceDown(); // 재귀적으로 이 메서드를 다시 타며 위 가드로 중복이 걸러진다
        }

        AppendPointToLine(index);
        AddPattern(index);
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

    private void BeginStroke()
    {
        IsDragging = true;
        connectedIndices.Clear();

        isKeyboardStroke = !(Mouse.current != null && Mouse.current.leftButton.isPressed);
        if (isKeyboardStroke)
            lineRenderer?.ClearLiveEndPoint();
    }

    /// <summary>
    /// 3x3 격자에서 a→b 직선이 정확히 통과하는 <b>다른</b> 노드의 인덱스를 반환한다. 없으면 -1.
    ///
    /// <para><b>⚠ 같은 점은 자기 자신의 통과 노드가 아니다.</b> 중점 식은 <c>a == b</c>에 그 점을 그대로 돌려주므로
    /// (중앙 4 → (1,1)과 (1,1)의 중점이 다시 (1,1)), 걸러내지 않으면 <see cref="OnPointPressed"/>가
    /// <c>ForceDown</c>으로 자기를 다시 불러 <b>무한 재귀(StackOverflow)</b>가 된다.
    /// 예전에는 중복 입력 가드가 그 재진입을 막아 드러나지 않았지만, 그 가드는 '지금 기다리는 노드'를 예외로 두므로
    /// 종료를 거기에 기대면 안 된다 — 재귀를 끊는 책임은 이 함수에 있다.</para>
    /// </summary>
    private static int GetPassThroughIndex(int a, int b)
    {
        if (a == b) return -1;

        int rowA = a / 3, colA = a % 3;
        int rowB = b / 3, colB = b % 3;

        if ((rowA + rowB) % 2 != 0 || (colA + colB) % 2 != 0)
            return -1;

        int mid = (rowA + rowB) / 2 * 3 + (colA + colB) / 2;

        // 중점이 두 끝점 중 하나면 '통과'가 아니다(대수적으로 a == b일 때만 나오지만, 재귀를 끊는 가드는 겹쳐 둔다).
        return mid == a || mid == b ? -1 : mid;
    }

    private void OnPointReleased(int _)
    {
        EndStroke();
    }

    private void EndStroke()
    {
        IsDragging = false;

        foreach (var p in patternPoints)
            p.ResetColor();

        lineRenderer?.ClearLiveEndPoint();
        TriggerLineFadeOut(); // connectedIndices도 여기서 클리어된다
    }

    /// <summary>가이드라인·판정 영역·라인 색을 현재 판정 대상 패턴 기준으로 다시 적용한다. 판정 대상이 없으면 전부 원상복구한다.</summary>
    private void RefreshJudgeTargetVisuals()
    {
        var target = JudgeTarget;

        ApplyHitAreas(target?.Template);

        if (target != null)
        {
            ShowGuideLine(target);
            lineRenderer?.SetCorrectState(true);
        }
        else
        {
            HideGuideLine();
        }
    }

    /// <summary>패턴이 지나갈 Point들을 순서대로 잇는 가이드 경로를 표시한다.</summary>
    private void ShowGuideLine(ActivePattern active)
    {
        if (guideLineRenderer == null) return;

        Pattern pattern = active.Template;

        // 연타에는 이을 순서가 없다 — 노드가 하나뿐이고 그것도 게이지 자리일 뿐이다.
        if (pattern.IsMash)
        {
            HideGuideLine();
            return;
        }

        var localPoints = new List<Vector2>(pattern.AllData.Count);
        foreach (var data in pattern.AllData)
            localPoints.Add(WorldToLocal(guideLineRenderer.rectTransform, patternPoints[data.index].transform.position));

        guideLineRenderer.SetTint(GuideTint(active));
        guideLineRenderer.SetPoints(localPoints);
    }

    /// <summary>
    /// 역할별 가이드 색. 우선순위는 연타 &gt; 사슬 &gt; 공격/수비다 — 연타와 사슬은
    /// 그 순간 무엇을 해야 하는지가 공격/수비보다 크게 갈리기 때문.
    /// </summary>
    private Color GuideTint(ActivePattern active)
    {
        if (active.Template.IsMash) return guideMashColor;
        if (active.Chained) return guideChainColor;
        return active.Template.Attacker == EnemySpace.Attacker.Enemy ? guideDefendColor : guideAttackColor;
    }

    private void HideGuideLine()
    {
        if (guideLineRenderer == null) return;

        guideLineRenderer.FadeOutAndClear(guideFadeDuration);
    }

    /// <summary>
    /// 판정 대상 패턴에 포함되지 않은 Point의 판정 영역을 <see cref="inactiveHitAreaRatio"/>만큼 축소한다.
    /// <paramref name="pattern"/>이 null이면(판정 대상 없는 대기 구간) 9개 모두 원래 크기로 복구한다.
    /// </summary>
    private void ApplyHitAreas(Pattern pattern)
    {
        if (pattern == null)
        {
            foreach (var p in patternPoints)
                p.ResetHitArea();
            return;
        }

        // 연타는 "아무 데나 눌러라"다 — 9개 전부 온전한 판정 영역이어야 한다.
        if (pattern.IsMash)
        {
            foreach (var p in patternPoints)
                p.ResetHitArea();
            return;
        }

        for (int i = 0; i < hitAreaUsage.Length; i++)
            hitAreaUsage[i] = false;

        foreach (var data in pattern.AllData)
            hitAreaUsage[data.index] = true;

        for (int i = 0; i < patternPoints.Length; i++)
            patternPoints[i].SetHitAreaRatio(hitAreaUsage[i] ? 1f : inactiveHitAreaRatio);
    }

    /// <summary>
    /// 살아 있는 <b>모든</b> 패턴(<see cref="activePatterns"/>)이 쓰는 Point의 노브만 표시한다.
    ///
    /// 판정 대상(<see cref="JudgeTarget"/>) 기준인 <see cref="ApplyHitAreas"/>와 기준이 다르다는 점에 주의 —
    /// 링은 큐에 얹히기만 한 패턴에도 스폰되므로, 판정 대상만 기준으로 하면 아직 감춰진 노브 위에서
    /// 다음 패턴의 링이 줄어드는 구간이 생긴다. 판정 영역 축소는 입력 오인 방지가 목적이라 지금처럼
    /// 판정 대상 기준을 유지하고, 노브 표시는 시선 유도가 목적이라 합집합으로 잡는다.
    ///
    /// 합집합이라 "이전 패턴의 마지막 노드 = 다음 패턴의 첫 노드"가 같은 Point인 인수인계 구간에서도
    /// 노브가 꺼졌다 켜지지 않는다.
    /// </summary>
    private void ApplyKnobVisibility(float duration)
    {
        for (int i = 0; i < knobUsage.Length; i++)
            knobUsage[i] = false;

        foreach (var active in activePatterns)
        {
            // 연타는 어느 노브를 눌러도 되므로 9개를 통째로 합집합에 넣는다.
            if (active.Template.IsMash)
            {
                for (int i = 0; i < knobUsage.Length; i++) knobUsage[i] = true;
                continue;
            }

            foreach (var data in active.Template.AllData)
                knobUsage[data.index] = true;
        }

        for (int i = 0; i < patternPoints.Length; i++)
            patternPoints[i].SetKnobVisible(knobUsage[i], duration);
    }

    private void AppendPointToLine(int index)
    {
        if (connectedIndices.Count > 0 && connectedIndices[^1] == index)
            return; // 연속 동일 인덱스 재진입 방지

        connectedIndices.Add(index);
        RefreshLinePoints();

        OnNodeConnected?.Invoke(index, patternPoints[index].transform.position);
    }

    private void RefreshLinePoints()
    {
        if (lineRenderer == null) return;

        var localPoints = new List<Vector2>(connectedIndices.Count);
        foreach (var idx in connectedIndices)
            localPoints.Add(WorldToLocal(lineRenderer.rectTransform, patternPoints[idx].transform.position));

        lineRenderer.SetPoints(localPoints);
    }

    private Vector2 WorldToLocal(RectTransform target, Vector3 worldPosition)
    {
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldPosition);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            target, screenPoint, canvasCamera, out Vector2 localPoint);
        return localPoint;
    }

    /// <summary>라인을 페이드아웃시키고 '이번 패턴에서 입력된 Point' 기록을 비운다 — 이 기록이 중복 입력 방지의 진실의 원천이다.</summary>
    private void TriggerLineFadeOut()
    {
        if (connectedIndices.Count == 0) return;

        lineRenderer?.FadeOutAndClear(lineFadeDuration);
        connectedIndices.Clear();
    }

    public void AddPattern(int index)
    {
        var target = JudgeTarget;
        if (target == null) return;

        if (target.IsMash)
        {
            HandleMashHit(index, target);
            return;
        }

        // 틀린 인덱스는 보너스만 취소하고 계속 진행
        if (index != target.ExpectedPointIndex)
        {
            bool wasCorrect = target.AllCorrect;
            target.MarkIncorrect();
            if (wasCorrect) OnJudgeTargetFirstMiss?.Invoke();
            lineRenderer?.SetCorrectState(false);
            patternPoints[index].SetJudgementColor(JudgementResult.Miss);
            return;
        }

        float delta = Mathf.Abs(Time.time - target.ExpectedTime);
#if UNITY_EDITOR
        JudgementResult result = debugForcedResult ?? Judge(delta);
#else
        JudgementResult result = Judge(delta);
#endif

        if (result == JudgementResult.Miss)
        {
            bool wasCorrect = target.AllCorrect;
            target.MarkIncorrect();
            if (wasCorrect) OnJudgeTargetFirstMiss?.Invoke();
            lineRenderer?.SetCorrectState(false);
        }

        patternPoints[index].SetJudgementColor(result);

        int position = target.CurrentPosition;
        NodeType nodeType = target.GetNodeType(position);
        Vector3 worldPosition = patternPoints[index].transform.position;

        ReleaseRingOf(target, position);

        OnJudged?.Invoke(result, index);
        OnNodeJudged?.Invoke(new NodeJudgedInfo(target.Template, position, target.NodeCount, index, result, target.IsRetry));
        OnFocusRingResolved?.Invoke(index, nodeType, worldPosition, result);

        // Miss는 '입력 없음'으로 친다 — 합은 창 끝의 대체 재생이 낸다.
        if (result != JudgementResult.Miss) EmitInputCue(target, position);

        target.Advance();

        // 마지막 노드가 판정된 그 자리에서 완료 처리 → 다음 패턴을 같은 프레임에 즉시 승계한다.
        // ⚠ 연타는 여기 오지 않는다(위에서 갈렸다). 타수를 채워도 완료하면 안 되기 때문이다 —
        // 그러면 다음 패턴이 즉시 승계돼 초과 타격이 그 패턴의 입력으로 흘러 들어간다.
        if (target.IsComplete)
            CompletePattern(target);
    }

    /// <summary>
    /// 연타 타격 하나. <b>어느 인덱스든 유효타이고 타이밍을 보지 않는다</b> — 연타는 "언제"가 아니라
    /// "몇 번"을 묻기 때문이다(창 안의 모든 타격이 Perfect).
    ///
    /// <para><b>⚠ 완료 처리를 하지 않는다.</b> 목표 타수를 채워도 창 끝까지 판정 대상으로 남는다 —
    /// 완료는 <see cref="ExpireOverduePatterns"/>가 <c>Deadline</c>에 한 번만 한다.
    /// 여기서 완료하면 다음 패턴이 같은 프레임에 승계돼 <b>초과 타격이 그 패턴을 오염시킨다</b>.</para>
    ///
    /// <para><b>⚠ 링도 회수하지 않는다.</b> 링은 남은 시간을 말하는 게이지라 타격마다 사라지면 안 된다.</para>
    /// </summary>
    private void HandleMashHit(int index, ActivePattern target)
    {
        // ⚠ 마무리 일격(playerAttack)이 시작된 뒤의 입력은 조용히 버린다. 안 그러면 타격 하나하나가
        // 그 클립을 처음부터 끊어, 와인드업이 완주하지 못한 채 임팩트가 도착한다
        // — 화면에서는 '칼이 안 지나갔는데 몸이 갈라지는' 그림이 된다.
        if (Time.time >= target.MashInputDeadline) return;

        bool scored = target.ConsumeMashHit();

        patternPoints[index].SetJudgementColor(JudgementResult.Perfect);

        // 점수·콤보는 이 한 줄로 자동으로 오른다. 초과 타격에서 안 쏘는 것이 곧
        // "그 이상은 애니메이션만 나오고 점수는 안 오른다"의 구현 전부다.
        if (scored) OnJudged?.Invoke(JudgementResult.Perfect, index);

        UpdateMashRingLabel(target);

        OnMashHit?.Invoke(new MashHitInfo(
            target.Template, index, scored, target.MashHits, target.Template.MashTargetHits));
    }

    /// <summary>게이지 링에 남은 타수를 쓴다. 링 수축이 남은 시간을, 라벨이 남은 타수를 말한다.</summary>
    private void UpdateMashRingLabel(ActivePattern target)
    {
        int remaining = Mathf.Max(target.Template.MashTargetHits - target.MashHits, 0);

        for (int i = 0; i < activeFocusRings.Count; i++)
        {
            if (activeFocusRings[i].owner != target) continue;
            activeFocusRings[i].view.SetLabel(remaining.ToString());
            return;
        }
    }

    /// <summary>
    /// 곡이 시작될 때 부른다(<c>ChartPlayer</c>). 합의 박 → 배속 환산에 쓸 템포를 받고,
    /// 밀림 짝의 '이번 바퀴' 기록을 비운다 — 그 기록의 범위가 곡 하나다.
    /// </summary>
    /// <summary>재생 중인 곡의 템포(<see cref="BeginSong"/>이 받은 값). 모르면 0.</summary>
    public float SongBpm => songBpm;

    public void BeginSong(float bpm)
    {
        songBpm = bpm;
        missPairHistory.Clear();
    }

    /// <summary>입력으로 합을 낸다. 커서보다 앞선 노드는 이미 냈으므로 무시하고, 커서를 그 다음으로 민다.</summary>
    private void EmitInputCue(ActivePattern target, int position)
    {
        if (target.IsMash || position > target.NodeCount - 2 || position < target.NextCueNode) return;

        // 앞 노드를 일찍 놓쳤고 그 창이 닫히기 전에 이 노드를 쳤다(노드 간격 < 2 × goodWindow) —
        // 건너뛴 노드의 합도 '노드마다 정확히 한 번'을 지켜 대체 재생으로 먼저 낸다(곧바로 이 입력이 끊는다).
        while (target.NextCueNode < position) EmitFallbackAt(target, target.NextCueNode);

        target.NextCueNode = position + 1;
        OnExchangeCue?.Invoke(new ExchangeCueInfo(
            target.Template, position, target.NodeCount, target.StartTime + target.GetInputTime(position),
            true, null, -1, songBpm, target.IsRetry));
    }

    /// <summary>
    /// 대체 재생 — 판정 대상의 합 커서 노드가 Good 창을 닫았는데 아직 신호가 안 나갔으면 지금 낸다.
    /// 창이 닫힌 뒤에는 Good/Perfect가 원리적으로 안 나오므로 "끝까지 입력이 없다"를 아는 가장 이른 순간이다.
    /// </summary>
    private void EmitFallbackCues()
    {
        var target = JudgeTarget;
        if (target == null || target.IsMash) return;

        while (target.NextCueNode <= target.NodeCount - 2)
        {
            int position = target.NextCueNode;
            float nodeTime = target.StartTime + target.GetInputTime(position);
            if (Time.time < nodeTime + goodWindow) return;

            EmitFallbackAt(target, position);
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

    private JudgementResult Judge(float delta)
    {
        if (delta <= perfectWindow) return JudgementResult.Perfect;
        if (delta <= goodWindow) return JudgementResult.Good;
        return JudgementResult.Miss;
    }

    /// <summary>
    /// 살아 있는 패턴을 <b>전부</b> 회수한다. 재시도로 채보 시계를 되감을 때, 이미 큐에 올라가 있는
    /// (= 플레이어가 입력할 기회가 없는) 패턴을 걷어내는 경로다.
    ///
    /// <para><b>⚠ 남아 있는 것은 전부 "입력 기회가 없었던 패턴"이다.</b> 되감기를 결정한 패턴은
    /// <see cref="CompletePattern"/>에서 이미 큐를 떠났고, 그 순간 뒤에 있던 패턴이 <b>판정 대상으로
    /// 승계됐다</b> — 그래서 선두도 취소 대상이다(같은 프레임에 승계되는 §3의 규칙이 이 지점을 만든다).</para>
    ///
    /// <para><b>⚠ 회수 순서는 FIFO다.</b> 구독자(<c>EnemyDirector</c>·<c>PatternEffectDirector</c>)가
    /// 자기 큐를 앞에서 꺼내므로, 뒤에서부터 발행하면 <b>취소 통지와 예약이 짝이 어긋난다</b>.</para>
    ///
    /// <para><b>새 개념을 만들지 않고 완료 이벤트에 얹는다</b>(<see cref="PatternCompletionInfo.Cancelled"/>) —
    /// 큐 시점에 상태를 만든 구독자가 전부 이미 그 이벤트를 구독하고 있어 새 배선이 0개다.</para>
    ///
    /// <para><b>⚠ <c>AllCorrect</c>를 false로 못박아 보낸다.</b> 손 안 댄 패턴은 그 값이 <b>true</b>라
    /// 그대로 두면 취소가 처치·성공 연출로 읽힌다.</para>
    ///
    /// <para><b>⚠ <c>OnPatternComplete</c> 디스패치 안에서 부르면 안 된다.</b> 구독 순서가 보장되지 않아
    /// 실패 패턴의 토큰을 아직 꺼내지 못한 구독자가 있으면 엉뚱한 토큰이 버려진다. 부르는 쪽은
    /// 핸들러에서 플래그만 세우고 자기 <c>Update</c>에서 부른다.</para>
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

        if (cancelled == 0) return 0;

        ResetPointColors();
        TriggerLineFadeOut();
        RefreshJudgeTargetVisuals();
        ApplyKnobVisibility(knobFadeDuration);
        if (IsDragging && isKeyboardStroke) EndStroke();

        return cancelled;
    }

    /// <summary>패턴을 종료하고 그 패턴에 속한 노드를 즉시 회수한 뒤, 다음 패턴을 판정 대상으로 승계한다.</summary>
    private void CompletePattern(ActivePattern pattern)
    {
        lastCompletionTime = Time.time;

        activePatterns.Remove(pattern);
        ClearNodesOf(pattern);

        // Remove가 먼저 실행됐으므로 이 시점의 선두(activePatterns[0])가 곧 다음 대기 패턴이다.
        // 다음 패턴이 없으면(채보상 공백) -1f → 겹침 방지 속도 제약 없음.
        float nextLastNodeTime = activePatterns.Count > 0 ? activePatterns[0].LastNodeTime : -1f;
        OnPatternComplete?.Invoke(new PatternCompletionInfo(
            pattern.AllCorrect, pattern.Template, pattern.LastNodeTime, nextLastNodeTime, pattern.Deadline, pattern.IsRetry));

        // 키보드 스트로크는 여기서 끝낸다. 마우스 드래그는 끊지 않는다 —
        // 다음 패턴으로 이어 긋는 중일 수 있고, connectedIndices는 아래에서 어차피 비워지므로 이어져도 안전하다.
        if (IsDragging && isKeyboardStroke)
            EndStroke();

        ResetPointColors(); // 판정 색(Perfect/Good/Miss)이 다음 패턴까지 남지 않도록 되돌린다
        TriggerLineFadeOut();
        RefreshJudgeTargetVisuals();
        ApplyKnobVisibility(knobFadeDuration); // 남은 패턴들이 안 쓰는 노브만 페이드아웃
        RaiseJudgeTargetBegan(); // 승계된 다음 판정 대상의 성공 애니 예약 (다음이 없으면 no-op)
    }

    private void ResetPointColors()
    {
        foreach (var p in patternPoints)
            p.ResetColor();
    }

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
        Color color = focusRingColorPalette != null && focusRingColorPalette.Length > 0
            ? focusRingColorPalette[spawnCounter % focusRingColorPalette.Length]
            : Color.white;
        spawnCounter++;

        Vector3 worldPosition = patternPoints[pointIndex].transform.position;
        Vector2 targetLocalPos = WorldToLocal(focusRingParent, worldPosition);
        NodeType nodeType = owner.GetNodeType(position);

        var ring = Pool.Instance.Get<FocusRingView>(PoolKey.FocusRing, r =>
        {
            r.transform.SetParent(focusRingParent, false);
            r.Initialize(pointIndex + 1, color, nodeType, targetLocalPos, focusRingStartScale, duration);
        });
        ring.OnArrived += HandleFocusRingArrived;

        // 연타 게이지는 남은 타수를 단다. 스폰 시점에는 아직 한 대도 안 쳤으므로 목표 그대로다.
        if (owner.IsMash) ring.SetLabel(owner.Template.MashTargetHits.ToString());

        activeFocusRings.Add(new ActiveNode { owner = owner, position = position, view = ring });

        OnFocusRingSpawned?.Invoke(pointIndex, nodeType, worldPosition);
    }

    private void HandleFocusRingArrived(FocusRingView ring)
    {
        ring.OnArrived -= HandleFocusRingArrived;

        RemoveRingEntry(ring);

        Vector3 worldPosition = patternPoints[ring.PointIndex].transform.position;
        OnFocusRingMissedArrival?.Invoke(ring.PointIndex, ring.Type, worldPosition);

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

    /// <summary>판정된 링 하나를 회수한다.</summary>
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
