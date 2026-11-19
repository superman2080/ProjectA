using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 탐색 씬의 진행 — 체크포인트 · 사망 재시작 · 적 재생성 · 처치 기록(docs/ExploreCombat Step 9). 탐색 씬에 하나.
///
/// <para>규칙 — 체크포인트에 닿으면 언제나 전부 회복. <b>처음 도달한 앞쪽 체크포인트만</b> 적을 안 되살리고,
/// 그 외(같은 곳 재방문 · 되돌아감 · 사망 재시작)는 씬의 적 전부 재생성. 마지막 체크포인트는 가장 앞으로 도달한 곳을 유지한다.</para>
///
/// <para>전투 일습(플레이어 포함)은 리그 씬에 있어 <see cref="ExploreCombatDirector.Instance"/>로 찾는다 —
/// 그래서 리그가 올라온 뒤 <see cref="ExploreSceneBootstrap"/>이 <see cref="Initialize"/>를 부른다.</para>
/// </summary>
public class ExploreSceneDirector : MonoBehaviour
{
    public static ExploreSceneDirector Instance { get; private set; }

    [Tooltip("이 씬의 적. 비우면 씬에서 찾는다.")]
    [SerializeField] private ExploreEnemy[] enemies;

    [Tooltip("이 씬의 체크포인트. 비우면 씬에서 찾는다.")]
    [SerializeField] private ExploreCheckpoint[] checkpoints;

    [Tooltip("체크포인트에 닿기 전에 죽으면 돌아갈 자리. 비우면 씬이 열린 순간 플레이어 자리.")]
    [SerializeField] private Transform startPoint;

    private ExploreCombatDirector combat;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool initialized;
    private bool restarting;

    private void Awake()
    {
        Instance = this;
        if (enemies == null || enemies.Length == 0) enemies = FindObjectsByType<ExploreEnemy>(FindObjectsSortMode.None);
        if (checkpoints == null || checkpoints.Length == 0) checkpoints = FindObjectsByType<ExploreCheckpoint>(FindObjectsSortMode.None);
        ValidateIds();
    }

    private void OnEnable() => Instance = this;   // 플레이 중 리컴파일 대비(Awake는 다시 안 돈다, §10)

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Unsubscribe();
    }

    /// <summary>
    /// 리그가 올라오고 복귀 좌표가 정해진 뒤 한 번. 기록을 되살린다.
    /// 스테이지에서 돌아온 게 아니면(<paramref name="placePlayerAtStart"/>) 플레이어를 시작 자리에 세운다 — 플레이어는 리그 씬에 있어 이 씬의 자리를 모른다.
    /// </summary>
    public void Initialize(bool placePlayerAtStart)
    {
        combat = ExploreCombatDirector.Instance;
        if (combat == null)
        {
            Debug.LogError("[ExploreSceneDirector] ExploreCombatDirector가 없습니다 - CombatRig가 올라왔는지 확인하세요.", this);
            return;
        }

        var p = combat.Player;
        if (placePlayerAtStart && startPoint != null) p.SetPositionAndRotation(startPoint.position, startPoint.rotation);
        startPosition = startPoint != null ? startPoint.position : p.position;
        startRotation = startPoint != null ? startPoint.rotation : p.rotation;

        RestoreRecord();

        if (combat.PlayerHealth != null) combat.PlayerHealth.OnDepleted += HandleDepleted;
        combat.OnEnemyDefeated += HandleEnemyDefeated;
        initialized = true;
    }

    private void Unsubscribe()
    {
        if (!initialized || combat == null) return;
        if (combat.PlayerHealth != null) combat.PlayerHealth.OnDepleted -= HandleDepleted;
        combat.OnEnemyDefeated -= HandleEnemyDefeated;
    }

    private string SceneName => gameObject.scene.name;

    private void RestoreRecord()
    {
        var session = GameSession.Instance;
        if (session == null) return;

        // 다른 탐색 씬의 기록이면 버린다 — 진행은 앞으로만 간다.
        if (session.ExploreScene != SceneName)
        {
            session.ExploreScene = SceneName;
            session.ExploreKilled.Clear();
            session.ExploreReached.Clear();
            session.ExploreLastCheckpoint = -1;
            return;
        }

        foreach (var e in enemies)
            if (e != null && session.ExploreKilled.Contains(e.EnemyId)) e.SetDeadSilently();
    }

    private void HandleEnemyDefeated(ExploreEnemy enemy)
    {
        var session = GameSession.Instance;
        if (session != null && enemy != null && !string.IsNullOrEmpty(enemy.EnemyId)) session.ExploreKilled.Add(enemy.EnemyId);
    }

    /// <summary><see cref="ExploreCheckpoint"/>가 부른다. 교전 중에는 무시한다.</summary>
    public void HandleCheckpoint(ExploreCheckpoint checkpoint)
    {
        if (!initialized || restarting || checkpoint == null) return;
        if (combat.InCombat) return;

        if (combat.PlayerHealth != null) combat.PlayerHealth.ResetHealth();

        var session = GameSession.Instance;
        int last = session != null ? session.ExploreLastCheckpoint : -1;
        bool firstForward = session != null && !session.ExploreReached.Contains(checkpoint.Index) && checkpoint.Index > last;

        if (firstForward)
        {
            session.ExploreReached.Add(checkpoint.Index);
            session.ExploreLastCheckpoint = checkpoint.Index;
            return;
        }

        RespawnAll();
    }

    /// <summary>씬의 적 전부를 처음 자리로 되살리고 처치 기록을 비운다.</summary>
    private void RespawnAll()
    {
        if (GameSession.Instance != null) GameSession.Instance.ExploreKilled.Clear();
        foreach (var e in enemies) if (e != null) e.Respawn();
    }

    private void HandleDepleted()
    {
        if (restarting) return;
        StartCoroutine(RestartRoutine());
    }

    private IEnumerator RestartRoutine()
    {
        restarting = true;

        combat.AbortAll();
        if (combat.ModeDirector != null) combat.ModeDirector.SetMode(PlayerMode.Overlay);

        var fader = ScreenFader.Instance;
        if (fader != null) yield return fader.FadeOut();

        Transform spot = FindCheckpoint(GameSession.Instance != null ? GameSession.Instance.ExploreLastCheckpoint : -1);
        Vector3 position = spot != null ? spot.position : startPosition;
        Quaternion rotation = spot != null ? spot.rotation : startRotation;
        combat.Player.SetPositionAndRotation(position, rotation);

        if (combat.PlayerHealth != null) combat.PlayerHealth.ResetHealth();
        RespawnAll();
        if (combat.ModeDirector != null) combat.ModeDirector.SetMode(PlayerMode.Explore);

        if (fader != null) yield return fader.FadeIn();
        restarting = false;
    }

    private Transform FindCheckpoint(int index)
    {
        foreach (var c in checkpoints)
            if (c != null && c.Index == index) return c.RespawnPoint;
        return null;
    }

    private void ValidateIds()
    {
        var ids = new HashSet<string>();
        foreach (var e in enemies)
        {
            if (e == null || string.IsNullOrEmpty(e.EnemyId)) continue;
            if (!ids.Add(e.EnemyId))
                Debug.LogError($"[ExploreSceneDirector] enemyId '{e.EnemyId}'가 중복입니다 - 처치 기록이 섞입니다.", e);
        }
    }
}
