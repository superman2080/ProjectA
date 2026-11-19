using System;
using System.Collections.Generic;
using EnemySpace;
using PatternSpace;
using UnityEngine;

/// <summary>
/// <b>탐색 교전의 유일 관리 지점</b>(docs/ExploreCombat Step 5·7·8). 리그(<c>CombatRig.unity</c>)에 하나.
///
/// <para>하는 일 — ① 누가 먼저 치는가(시야 안 = 적 선공, 시야 밖 사거리 = 개시 링) ② 패턴 순서(<see cref="ExploreBoutSequencer"/>)
/// ③ 탐색 BGM의 박에 패턴을 놓는다(<see cref="MusicPlayer.NextBeatTime"/>) ④ 교전 중 시야에 든 적은 대기열 → 연달아 교전 ⑤ 모드 전환.</para>
///
/// <para><b>채보·<c>ChartPlayer</c>를 쓰지 않는다</b> — 튜토리얼 드릴(<c>PatternDrillStep</c>)의 투입 규율
/// (<c>EnqueueCue</c> → <c>SetPattern</c>, 시각은 투입 순간 기준 상대초)을 그대로 쓴다.</para>
///
/// <para><b>패턴은 겹치지 않는다</b> — 다음 패턴은 앞 패턴의 Perfect 여부로 정해지므로 앞 패턴이 끝나야 고를 수 있다.</para>
/// </summary>
public class ExploreCombatDirector : MonoBehaviour
{
    /// <summary>이 리그의 디렉터. 탐색 씬의 적·체크포인트가 씬을 넘어 찾는 통로다.</summary>
    public static ExploreCombatDirector Instance { get; private set; }

    [Header("References (리그 안)")]
    [SerializeField] private PatternHandler handler;
    [SerializeField] private EnemyDirector enemyDirector;
    [SerializeField] private InputHandler inputHandler;
    [SerializeField] private PlayerModeDirector modeDirector;
    [SerializeField] private CharacterActionPlayer actionPlayer;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private CameraDirector cameraDirector;

    [Tooltip("플레이어 루트.")]
    [SerializeField] private Transform player;

    [Tooltip("탐색 시점 카메라(yaw를 게임플레이 카메라에 넘긴다). 비우면 넘기지 않는다.")]
    [SerializeField] private Transform exploreCameraTransform;

    [Tooltip("플레이어 선공 개시 입력이 첫 노드로 판정되기까지의 간격(초). 그동안 적 앞으로 짧게 파고든다 — " +
             "0이면 이동 창이 없어 플레이어가 한 프레임에 순간이동한다(QA BUG-3). 판정은 그 순간 정시(Perfect)다.")]
    [Range(0.05f, 0.3f)]
    [SerializeField] private float openingLunge = 0.15f;

    [Tooltip("BGM이 없을 때 쓰는 템포.")]
    [Min(1f)]
    [SerializeField] private float fallbackBpm = 120f;

    public Transform Player => player;
    public PlayerHealth PlayerHealth => playerHealth;
    public PlayerModeDirector ModeDirector => modeDirector;
    public InputHandler InputHandler => inputHandler;

    /// <summary>교전 중인가(대기열의 다음 교전으로 넘어가는 동안도 포함).</summary>
    public bool InCombat { get; private set; }

    /// <summary>적을 처치한 순간. 탐색 씬이 처치 기록을 남긴다.</summary>
    public event Action<ExploreEnemy> OnEnemyDefeated;

    private ExploreEnemy current;
    private readonly List<ExploreEnemy> queued = new List<ExploreEnemy>();
    private ExploreBoutSequencer sequencer;
    private List<Pattern> attacks;
    private List<Pattern> enemyAttacks;
    private Pattern currentPattern;
    private int perfectNodes;
    private bool firstCue;
    private float nextEarliest;
    private bool startNextPending;
    private bool ending;

    // 이번 프레임 개시 링 후보(가장 가까운 하나).
    private ExploreEnemy strikeCandidate;
    private float strikeDistance;
    private ExploreEnemy promptTarget;
    private int promptKey;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // 이 리그는 탐색 씬에만 올라온다 — 탐색 교전 경로를 켜고 프리웜을 끝낸다.
        enemyDirector?.BeginExploreMode();
    }

    private void OnEnable()
    {
        Instance = this;   // 플레이 중 리컴파일에서도 되살아나게(Awake는 다시 안 돈다, §10)

        if (handler != null)
        {
            handler.OnNodeJudged += HandleNodeJudged;
            handler.OnPatternComplete += HandlePatternComplete;
        }

        if (enemyDirector != null) enemyDirector.OnEnemyKilled += HandleEnemyKilled;
        if (inputHandler != null) inputHandler.OnExploreKeyPressed += HandleExploreKey;
    }

    private void OnDisable()
    {
        if (handler != null)
        {
            handler.OnNodeJudged -= HandleNodeJudged;
            handler.OnPatternComplete -= HandlePatternComplete;
            handler.HidePromptRing();
        }

        if (enemyDirector != null) enemyDirector.OnEnemyKilled -= HandleEnemyKilled;
        if (inputHandler != null) inputHandler.OnExploreKeyPressed -= HandleExploreKey;
    }

    // ── 감지 ──────────────────────────────────────────────────────────────

    /// <summary>적이 플레이어를 보았다. 교전 중이면 대기열에, 아니면 적 선공으로 교전을 연다.</summary>
    public void NotifySpotted(ExploreEnemy enemy)
    {
        if (enemy == null || enemy == current || queued.Contains(enemy)) return;
        if (modeDirector != null && modeDirector.Mode != PlayerMode.Explore && !InCombat) return;

        if (InCombat)
        {
            Enqueue(enemy);
            return;
        }

        BeginCombat(enemy, enemyFirst: true);
    }

    /// <summary>시야 밖 사거리 안 — 개시 링 후보. 가장 가까운 하나만 링을 띄운다.</summary>
    public void OfferPlayerStrike(ExploreEnemy enemy, float distance)
    {
        if (InCombat || enemy == null) return;
        if (strikeCandidate == null || distance < strikeDistance)
        {
            strikeCandidate = enemy;
            strikeDistance = distance;
        }
    }

    /// <summary>재생성으로 되살아난 적을 대기열·개시 후보에서 지운다.</summary>
    public void ForgetEnemy(ExploreEnemy enemy)
    {
        queued.Remove(enemy);
        if (promptTarget == enemy) HidePrompt();
        if (enemy != null && enemy.View != null) enemyDirector?.RemoveExploreEnemy(enemy.View);
    }

    private void LateUpdate()
    {
        // 개시 링 — ExploreEnemy.Update가 후보를 채운 뒤에 고른다.
        var candidate = InCombat ? null : strikeCandidate;
        strikeCandidate = null;

        if (candidate == null) { HidePrompt(); return; }

        var firstAttack = candidate.Profile != null ? candidate.Profile.UsableAttacks() : null;
        if (firstAttack == null || firstAttack.Count == 0 || candidate.View == null) { HidePrompt(); return; }

        promptTarget = candidate;
        promptKey = firstAttack[0].AllData[0].index;
        handler?.ShowPromptRing(candidate.View.BodyAnchor, promptKey);
    }

    private void HidePrompt()
    {
        promptTarget = null;
        handler?.HidePromptRing();
    }

    private void HandleExploreKey(int key)
    {
        if (InCombat || promptTarget == null || key != promptKey) return;

        var target = promptTarget;
        HidePrompt();
        BeginCombat(target, enemyFirst: false, openingKey: key);
    }

    // ── 교전 ──────────────────────────────────────────────────────────────

    /// <param name="openingKey">플레이어 선공의 개시 입력(0~8). 그 입력이 곧 첫 공격 패턴의 첫 노드다 — 다시 누르게 하지 않는다. 없으면 −1.</param>
    private void BeginCombat(ExploreEnemy enemy, bool enemyFirst, int openingKey = -1)
    {
        if (enemy.View == null || enemy.Profile == null) return;

        InCombat = true;
        ending = false;
        HidePrompt();

        // 탐색 시점의 yaw를 넘긴다 — 안 그러면 전환 순간 카메라가 시작 구도로 홱 돈다.
        if (cameraDirector != null && exploreCameraTransform != null)
            cameraDirector.SnapRigYaw(exploreCameraTransform.eulerAngles.y);

        modeDirector?.SetMode(PlayerMode.Combat);

        // 무대 중심은 첫 상대의 자리로 한 번만 옮긴다 — 연달아 오는 적은 이 원 안으로 들어온다.
        enemyDirector.SetArena(enemy.View.transform.position, enemy.CombatZoneRadius);

        StartBout(enemy, enemyFirst, openingKey);
    }

    private void StartBout(ExploreEnemy enemy, bool enemyFirst, int openingKey = -1)
    {
        current = enemy;
        queued.Remove(enemy);
        enemy.MarkEngaged();
        enemyDirector.EngageExplore(enemy.View);

        attacks = enemy.Profile.UsableAttacks();
        enemyAttacks = enemy.Profile.UsableEnemyAttacks();
        sequencer = new ExploreBoutSequencer(enemy.Profile.AttackNoteCounts(), enemyAttacks.Count, enemyFirst);

        handler.BeginSong(Bpm);
        firstCue = true;
        perfectNodes = 0;
        nextEarliest = Time.time + enemy.Profile.LeadSeconds;

        bool opening = openingKey >= 0 && !enemyFirst;
        Schedule(sequencer.Next(false, enemy.Profile.AttackNoteCount), opening);

        // 개시 입력은 첫 노드 시각(openingLunge 뒤)에 판정에 넣는다 — 정시라 Perfect이고 베기가 그 순간 나간다.
        // ⚠ 같은 프레임에 넣으면 안 된다: 체력은 배정 다음 프레임에 잡혀 그 타의 피해가 버려지고(QA BUG-1),
        //   도착 마감이 '지금'이라 플레이어가 한 프레임에 순간이동한다(QA BUG-3).
        if (opening)
        {
            pendingOpeningKey = openingKey;
            openingAt = Time.time + openingLunge;
        }
    }

    private int pendingOpeningKey = -1;
    private float openingAt;

    private float Bpm => MusicPlayer.Current != null && MusicPlayer.Current.Bpm > 0f ? MusicPlayer.Current.Bpm : fallbackBpm;

    private float NextBeat(float earliest)
    {
        if (MusicPlayer.Current != null) return MusicPlayer.Current.NextBeatTime(earliest);

        float beat = 60f / fallbackBpm;
        return Time.time + (float)ExploreBeat.DelayToNextBeat(Time.time, 0, beat, earliest - Time.time);
    }

    /// <param name="openingNow">첫 노드를 지금(개시 입력 순간)에 둔다. 나머지 노드는 다음 박부터 격자에 놓는다.</param>
    private void Schedule(ExploreStep step, bool openingNow = false)
    {
        currentPattern = PatternOf(step);
        if (currentPattern == null) { currentPattern = null; return; }   // 끝 — 처치는 EnemyDirector가 낸다

        var profile = current.Profile;
        float beat = 60f / Bpm;

        float gap = profile.NodeGapBeats * beat;
        int count = currentPattern.AllData.Count;
        var times = new float[count];
        float lastNode;

        if (openingNow)
        {
            // 0번은 개시 입력이 판정되는 순간(이미 눌렀다). 1번부터는 링이 처음부터 보이도록 노출(0.5초) 이상 뒤의 박에서 시작한다.
            times[0] = openingLunge;
            float second = count > 1 ? NextBeat(Time.time + Mathf.Max(0.5f, gap * 0.5f)) : Time.time;
            for (int i = 1; i < count; i++) times[i] = second + (i - 1) * gap - Time.time;
            lastNode = count > 1 ? second + (count - 2) * gap : Time.time + openingLunge;
        }
        else
        {
            float firstNode = NextBeat(Mathf.Max(Time.time + profile.LeadSeconds, nextEarliest));
            for (int i = 0; i < count; i++) times[i] = firstNode + i * gap - Time.time;
            lastNode = firstNode + (count - 1) * gap;
        }

        nextEarliest = lastNode + profile.PatternGapBeats * beat;

        // 체력은 첫 cue에서 한 번 잡는다(사슬 첫머리와 같은 경로). 나머지는 잔여 취급이라 다시 잡지 않는다.
        var cue = new EnemyCue
        {
            killOnSuccess = step.CanKill,
            chainHealth = firstCue ? profile.AttackNoteCount * enemyDirector.MatchDamage : 0,
            isResidual = !firstCue,
        };
        firstCue = false;
        perfectNodes = 0;

        // ⚠ SetPattern 직전에 넣는다 - cue 큐와 토큰 큐가 같은 FIFO로 흐른다(ChartPlayer와 같은 규율).
        enemyDirector.EnqueueCue(cue);
        handler.SetPattern(currentPattern, times);
    }

    private Pattern PatternOf(ExploreStep step)
    {
        switch (step.Kind)
        {
            case ExploreStepKind.Attack: return attacks[step.Index];
            case ExploreStepKind.EnemyAttack: return enemyAttacks[step.Index];
            case ExploreStepKind.Residual:
                var fits = attacks.FindAll(p => p.AllData.Count == step.NoteCount);
                return fits.Count > 0 ? fits[UnityEngine.Random.Range(0, fits.Count)] : attacks[0];
            default: return null;
        }
    }

    private void HandleNodeJudged(NodeJudgedInfo info)
    {
        if (!InCombat || info.Template != currentPattern) return;
        if (info.KeyMatched && info.Result == JudgementResult.Perfect) perfectNodes++;
    }

    private void HandlePatternComplete(PatternCompletionInfo info)
    {
        if (!InCombat || info.Cancelled || current == null || info.Template != currentPattern) return;

        bool allPerfect = perfectNodes >= currentPattern.AllData.Count;
        int remaining = Mathf.CeilToInt(enemyDirector.HealthOwed / (float)enemyDirector.MatchDamage);

        // 체력 0 — 처치는 EnemyDirector가 같은 완료에서 낸다(HandleEnemyKilled).
        if (remaining <= 0) { currentPattern = null; return; }

        // ⚠ 다음 프레임에 낸다 — 완료 디스패치 도중 SetPattern을 부르면 다른 구독자(EnemyDirector)가 앞 예약을
        //   해결하기 전에 새 패턴이 판정 대상이 된다(PatternDrillStep과 같은 규율).
        pendingStep = sequencer.Next(allPerfect, remaining);
        hasPendingStep = true;
    }

    private ExploreStep pendingStep;
    private bool hasPendingStep;

    private void HandleEnemyKilled(EnemyView view)
    {
        if (current == null || view != current.View) return;

        var defeated = current;
        defeated.MarkKilled();
        current = null;
        currentPattern = null;
        OnEnemyDefeated?.Invoke(defeated);

        // ⚠ 다음 교전은 다음 프레임에 연다 — 이 이벤트 직후 EnemyDirector.KillOpponent가 상대를 비운다.
        if (queued.Count > 0) startNextPending = true;
        else ending = true;
    }

    private void Update()
    {
        if (!InCombat) return;

        // ⚠ 체력이 잡힌 뒤에만 넣는다 — 긴 프레임 하나에 openingLunge가 다 지나가면 같은 프레임의 EnemyDirector.TickHealthSet보다
        //   먼저 돌 수 있고, 그러면 그 타의 피해가 버려진다(QA BUG-1의 재발 경로). 판정은 onTime이라 늦어도 Perfect다.
        if (pendingOpeningKey >= 0 && Time.time >= openingAt && enemyDirector.HealthTracked)
        {
            int key = pendingOpeningKey;
            pendingOpeningKey = -1;
            handler.InjectKey(key, onTime: true);   // 프레임 경계로 늦어도 정시다 — 이미 박에 맞춰 누른 입력이다(QA BUG-8)
        }

        if (hasPendingStep)
        {
            hasPendingStep = false;
            if (current != null) Schedule(pendingStep);
        }

        if (startNextPending)
        {
            startNextPending = false;
            queued.RemoveAll(e => e == null || e.State == ExploreEnemy.EnemyState.Dead);

            if (queued.Count > 0)
            {
                StartBout(queued[0], enemyFirst: true);   // 대기열 적은 플레이어를 본 쪽이다
                return;
            }

            ending = true;
        }

        // 마지막 액션의 복귀가 끝난 뒤에 탐색으로 넘긴다(§11-2).
        if (ending && !handler.HasActivePatterns && actionPlayer != null && Time.time >= actionPlayer.ActionSettleTime)
            EndCombat();
    }

    private void Enqueue(ExploreEnemy enemy)
    {
        queued.Add(enemy);
        enemyDirector.AddExploreWaiting(enemy.View);   // 기습 후보가 된다

        // 전투 구역 가장자리, 자기 쪽에서 기다린다.
        Vector3 center = current != null && current.View != null ? current.View.transform.position : player.position;
        Vector3 away = Vector3.ProjectOnPlane(enemy.View.transform.position - center, Vector3.up);
        if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
        float radius = current != null ? current.CombatZoneRadius : enemy.CombatZoneRadius;
        enemy.MarkQueued(center + away.normalized * radius);
    }

    private void EndCombat()
    {
        InCombat = false;
        ending = false;
        modeDirector?.SetMode(PlayerMode.Explore);
    }

    /// <summary>
    /// 교전을 통째로 접는다(사망 재시작). 큐·예약·대기열을 비우고 모드는 부르는 쪽이 정한다.
    /// </summary>
    public void AbortAll()
    {
        // ⚠ notify: false — true면 EnemyDirector가 "곡이 끝났다"로 읽어 DissolveAll()로 명단의 적을 지운다.
        handler?.ClearAllPatterns(false);
        enemyDirector?.ResetExploreBout();
        HidePrompt();

        current = null;
        currentPattern = null;
        queued.Clear();
        sequencer = null;
        hasPendingStep = false;
        pendingOpeningKey = -1;
        startNextPending = false;
        ending = false;
        InCombat = false;
    }
}
