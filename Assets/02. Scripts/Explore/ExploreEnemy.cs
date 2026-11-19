using EnemySpace;
using UnityEngine;

/// <summary>
/// 탐색 씬에 서 있는 적 하나(docs/ExploreCombat Step 4·5). 자리 · 순찰 · 시야 · 사거리 · 전투 구역을 든다.
/// 전투 내용(패턴 목록)은 <see cref="ExploreEnemyProfile"/>이 든다.
///
/// <para><b>몸은 바꿔치기하지 않는다</b> — 시작할 때 프로필의 적 프리팹을 자식으로 하나 세우고, 교전에 들어가도 그 몸으로 싸운다.
/// 교전이 시작되면 이 컴포넌트는 손을 떼고(<see cref="State"/>) 몸의 주인은 <c>EnemyDirector</c>가 된다.</para>
///
/// <para><b>판단은 <see cref="ExploreCombatDirector"/>가 한다</b> — 여기는 "보았다 / 사거리 안이다"만 알린다.</para>
/// </summary>
public class ExploreEnemy : MonoBehaviour
{
    public enum Behaviour { Stationary, Patrol }

    public enum EnemyState
    {
        /// <summary>제자리에 서 있거나 순찰 중. 감지가 돈다.</summary>
        Idle,

        /// <summary>교전 대기열에 올랐다 — 전투 구역 가장자리로 다가와 기다린다.</summary>
        Queued,

        /// <summary>교전 중. 몸의 주인은 <c>EnemyDirector</c>다.</summary>
        Engaged,

        /// <summary>처치됐다.</summary>
        Dead,
    }

    [Tooltip("씬 안에서 고유한 이름. 처치 기록(스테이지를 다녀와도 유지)의 키다.")]
    [SerializeField] private string enemyId;

    [SerializeField] private ExploreEnemyProfile profile;

    [Header("Movement")]
    [SerializeField] private Behaviour behaviour = Behaviour.Stationary;

    [Tooltip("순찰 지점. 차례로 돌고 끝에서 처음으로 돌아간다.")]
    [SerializeField] private Transform[] patrolPoints;

    [Min(0.1f)]
    [SerializeField] private float patrolSpeed = 1.5f;

    [Tooltip("순찰 지점에 닿은 뒤 머무는 시간(초).")]
    [Min(0f)]
    [SerializeField] private float patrolWait = 1f;

    [Header("Sense")]
    [Range(1f, 360f)]
    [SerializeField] private float viewAngle = 100f;

    [Min(0.5f)]
    [SerializeField] private float viewDistance = 8f;

    [Tooltip("시야 밖에서 이 거리 안에 들어오면 플레이어가 먼저 칠 수 있다(개시 링).")]
    [Min(0.5f)]
    [SerializeField] private float attackRange = 3f;

    [Header("Combat Zone")]
    [Tooltip("교전이 벌어지는 원의 반경. 중심은 교전이 시작된 순간 이 적의 자리. 이 원 안은 평평하고 비어 있어야 한다(이동이 물리를 안 본다).")]
    [Min(1f)]
    [SerializeField] private float combatZoneRadius = 5f;

    private const float EyeHeight = 1.5f;
    private const float ArriveRadius = 0.3f;

    private EnemyView view;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private int patrolIndex;
    private float waitUntil;
    private Vector3 queuedSpot;

    public string EnemyId => enemyId;
    public ExploreEnemyProfile Profile => profile;
    public EnemyView View => view;
    public float CombatZoneRadius => combatZoneRadius;
    public EnemyState State { get; private set; }

    private void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        SpawnBody();
    }

    private void Start() => Respawn();

    /// <summary>프로필의 적 프리팹을 자식으로 세운다. 한 번만 — 재생성은 같은 몸을 다시 켠다.</summary>
    private void SpawnBody()
    {
        var definition = profile != null ? profile.Definition : null;
        if (definition == null || definition.Prefab == null)
        {
            Debug.LogError($"[ExploreEnemy] '{name}'의 프로필 또는 EnemyDefinition 프리팹이 없습니다.", this);
            return;
        }

        var go = Instantiate(definition.Prefab, transform.position, transform.rotation, transform);
        view = go.GetComponent<EnemyView>();
        if (view == null) Debug.LogError($"[ExploreEnemy] '{definition.name}' 프리팹에 EnemyView가 없습니다.", this);
    }

    /// <summary>처음 자리·처음 순찰로 되돌린다(체크포인트 재생성 · 사망 재시작).</summary>
    public void Respawn()
    {
        if (view == null) return;

        var director = ExploreCombatDirector.Instance;
        director?.ForgetEnemy(this);

        view.gameObject.SetActive(true);
        view.ResetState();
        view.transform.SetPositionAndRotation(startPosition, startRotation);
        view.Setup(profile.Definition, 0f, startPosition, startPosition, 0.01f, startPosition + startRotation * Vector3.forward);

        patrolIndex = 0;
        waitUntil = 0f;
        State = EnemyState.Idle;
    }

    /// <summary>처치 기록으로 복원할 때 — 연출 없이 사라진 채로 둔다.</summary>
    public void SetDeadSilently()
    {
        State = EnemyState.Dead;
        if (view != null) view.gameObject.SetActive(false);
    }

    public void MarkEngaged() => State = EnemyState.Engaged;

    public void MarkKilled() => State = EnemyState.Dead;

    /// <summary>교전 대기열에 올랐다. <paramref name="spot"/>(전투 구역 가장자리)까지 걸어와 기다린다.</summary>
    public void MarkQueued(Vector3 spot)
    {
        State = EnemyState.Queued;
        queuedSpot = spot;
    }

    private void Update()
    {
        if (view == null || !view.gameObject.activeInHierarchy) return;

        var director = ExploreCombatDirector.Instance;
        if (director == null || director.Player == null) return;

        switch (State)
        {
            case EnemyState.Idle:
                TickPatrol();
                Sense(director);
                break;

            case EnemyState.Queued:
                Walk(queuedSpot, patrolSpeed * 2f);
                break;
        }
    }

    private void TickPatrol()
    {
        if (behaviour != Behaviour.Patrol || patrolPoints == null || patrolPoints.Length == 0)
        {
            view.StopWander();
            return;
        }

        var point = patrolPoints[patrolIndex % patrolPoints.Length];
        if (point == null) return;

        if (Time.time < waitUntil) { view.StopWander(); return; }

        if (Walk(point.position, patrolSpeed))
        {
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            waitUntil = Time.time + patrolWait;
        }
    }

    /// <summary>목표까지 걷는다. 도착하면 true. 걷기 클립·회전은 뷰의 배회 경로가 한다(위치를 직접 대입하지 않는다).</summary>
    private bool Walk(Vector3 target, float speed)
    {
        Vector3 flat = Vector3.ProjectOnPlane(target - view.transform.position, Vector3.up);
        if (flat.magnitude <= ArriveRadius)
        {
            view.StopWander();
            return true;
        }

        view.SetWander(target, speed);
        return false;
    }

    private void Sense(ExploreCombatDirector director)
    {
        Vector3 eye = view.transform.position + Vector3.up * EyeHeight;
        Vector3 toPlayer = director.Player.position + Vector3.up * EyeHeight - eye;
        float distance = toPlayer.magnitude;

        bool inSight = distance <= viewDistance
                       && Vector3.Angle(Vector3.ProjectOnPlane(view.transform.forward, Vector3.up),
                                        Vector3.ProjectOnPlane(toPlayer, Vector3.up)) <= viewAngle * 0.5f;

        // 두 조건이 겹치면 적 선공이 이긴다.
        if (inSight) director.NotifySpotted(this);
        else if (distance <= attackRange) director.OfferPlayerStrike(this, distance);
    }

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(enemyId))
            Debug.LogError($"[ExploreEnemy] '{name}'에 enemyId가 없습니다 - 처치 기록을 남길 수 없습니다.", this);
        if (attackRange > viewDistance)
            Debug.LogWarning($"[ExploreEnemy] '{name}' 공격 사거리가 시야 거리보다 깁니다.", this);
    }

    // 선택하지 않아도 보인다 — 레벨디자인 때 적 배치·시야·범위를 한눈에 본다.
    private void OnDrawGizmos()
    {
        if (State == EnemyState.Dead) return;

        Vector3 origin = Application.isPlaying && view != null ? view.transform.position : transform.position;
        Vector3 forward = Application.isPlaying && view != null ? view.transform.forward : transform.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;

        // 자리(몸은 플레이 때만 생긴다)
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
        Gizmos.DrawWireCube(origin + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
        Gizmos.DrawLine(origin + Vector3.up * 1.5f, origin + Vector3.up * 1.5f + forward);

#if UNITY_EDITOR
        // 시야 부채꼴 채우기
        UnityEditor.Handles.color = new Color(1f, 0.2f, 0.2f, 0.12f);
        UnityEditor.Handles.DrawSolidArc(origin, Vector3.up,
            Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * forward, viewAngle, viewDistance);
        UnityEditor.Handles.Label(origin + Vector3.up * 2.2f, $"{name}\n{State}");
#endif

        // 시야 부채꼴
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.8f);
        Vector3 left = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * forward * viewDistance;
        Vector3 right = Quaternion.Euler(0f, viewAngle * 0.5f, 0f) * forward * viewDistance;
        Gizmos.DrawLine(origin, origin + left);
        Gizmos.DrawLine(origin, origin + right);
        DrawArc(origin, forward, viewDistance, viewAngle);

        // 공격 사거리
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
        DrawArc(origin, forward, attackRange, 360f);

        // 전투 구역
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.8f);
        DrawArc(origin, forward, combatZoneRadius, 360f);

        // 순찰 경로
        if (patrolPoints != null && patrolPoints.Length > 1)
        {
            Gizmos.color = Color.green;
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                var a = patrolPoints[i];
                var b = patrolPoints[(i + 1) % patrolPoints.Length];
                if (a != null) Gizmos.DrawWireSphere(a.position, 0.25f);
                if (a != null && b != null) Gizmos.DrawLine(a.position, b.position);
            }
        }
    }

    private static void DrawArc(Vector3 center, Vector3 forward, float radius, float angle)
    {
        const int Segments = 32;
        Vector3 previous = center + Quaternion.Euler(0f, -angle * 0.5f, 0f) * forward * radius;
        for (int i = 1; i <= Segments; i++)
        {
            float a = -angle * 0.5f + angle * i / Segments;
            Vector3 next = center + Quaternion.Euler(0f, a, 0f) * forward * radius;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
}
