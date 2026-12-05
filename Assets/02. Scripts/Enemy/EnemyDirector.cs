using System;
using System.Collections.Generic;
using PatternSpace;
using SliceSpace;
using UnityEngine;
using UnityEngine.Serialization;

namespace EnemySpace
{
    /// <summary>
    /// 무쌍 전투의 <b>유일한 관리 지점</b>. <see cref="PatternHandler"/>의 이벤트만 구독해 적을 배치·배정·확정·회수한다.
    /// 판정 파이프라인에는 일절 개입하지 않는다(연출 전용).
    ///
    /// <para><b>임팩트 시각은 Deadline이다.</b> 마지막 노드를 goodWindow 안에 늦게 눌러도 성공이므로,
    /// LastNodeTime에 맞추면 정상적인 늦은 입력이 실패로 연출된다. 플레이어 칼·표적 절단과 같은 식을 쓴다.</para>
    ///
    /// <para><b>패턴 인스턴스 ↔ 적 매칭은 토큰 FIFO다.</b> 이벤트 페이로드에 인스턴스 ID가 없기 때문 —
    /// 판정 대상은 언제나 선두 하나이고 완료도 순서대로 일어나므로 안전하다. cue도 같은 규율로
    /// <c>ChartPlayer</c>가 <c>SetPattern</c> 직전에 밀어 넣는다.</para>
    /// </summary>
    public partial class EnemyDirector : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PatternHandler handler;

        [Tooltip("원형 무대의 중심. ⚠ 플레이어가 아니라 '무대' 오브젝트를 넣을 것 — 월드에 고정돼 있어야 한다. 비우면 이 오브젝트의 위치.")]
        [SerializeField] private Transform arenaCenter;

        [Tooltip("칼이 만나는 지점. 플레이어의 자식이어야 한다 — 이게 곧 결투 지점이다.")]
        [SerializeField] private Transform duelAnchor;

        [Tooltip("거리 커브가 없는 패턴의 기본 간격(m). 패턴의 duelDistanceOffset이 여기에 더해진다(docs/PatternStudio A-0).")]
        [SerializeField, Min(0.1f)] private float defaultDuelGap = 1.5f;

        /// <summary>커브가 없는 패턴의 기본 간격(m). 툴 프리뷰도 이 값을 읽는다 — 게임과 프리뷰가 같은 값을 쓴다.</summary>
        public float DefaultDuelGap => defaultDuelGap;

        [Tooltip("시야 기준 카메라. 스폰을 화면 밖에 배치하는 데 쓴다(절두체 판정). 비우면 Camera.main.")]
        [SerializeField] private Camera viewCamera;

        [Tooltip("투사체 연출. 비우면 원거리 오브젝트 없음.")]
        [SerializeField] private SliceTargetDirector projectileDirector;

        [Tooltip("플레이어 액션. 직전 애니메이션이 완전히 마무리되는 시각(출발 시각)을 여기서 읽는다.\n" +
                 "비우면 완료 즉시 출발한다 - 예전 동작.")]
        [SerializeField] private CharacterActionPlayer playerActionPlayer;

        [Header("Stage")]
        [Tooltip("원형 무대의 반경(m). 적은 이 원 '안'에 흩어져 서고 플레이어가 그 사이를 오간다.")]
        [SerializeField] private float stageRadius = 8f;
        [Tooltip("적끼리 유지할 최소 거리(m).")]
        [SerializeField] private float minSpacing = 2.5f;
        [Tooltip("플레이어 코앞에 튀어나오지 않게 하는 최소 거리(m).")]
        [SerializeField] private float minPlayerDistance = 4f;
        [Tooltip("무대 배치 후보 수. 늘리면 간격이 고르지만 스폰 비용이 는다.")]
        [SerializeField] private int spawnCandidateCount = 24;

        [Header("Separation")]
        [Tooltip("불가침 캡슐의 반경(m). 플레이어 원 · 현재 상대 원 · 둘을 잇는 통로를 이 두께로 비운다.\n" +
                 "⚠ standbyDistance(2.5)보다 작아야 한다 — 크면 다음 상대 후보가 대기 자리에서 계속 밀린다.\n" +
                 "0이면 이격 끄기(다른 층은 그대로 돈다).")]
        [SerializeField] private float separationRadius = 1f;

        [Header("Spawn")]
        [Tooltip("적이 자기 자리로 걸어 들어오는 속도(m/s). 결투 접근(cruiseSpeed)과 다른 값이어야 한다 -\n" +
                 "이건 등장이지 돌진이 아니다.\n" +
                 "⚠ 균열 경로(Spawn Warp)에서는 쓰지 않는다 - 거기는 거리가 아니라 시각을 맞춘다.")]
        [SerializeField] private float spawnMoveSpeed = 3f;

        [Tooltip("한 명씩 나오는 간격(초). 동시에 나타나면 팝인이 티 난다.\n" +
                 "곡 시작 전 첫 배치와 곡 시작 후 순차 등장이 같은 값을 쓴다 - 뜻이 하나라 노브도 하나다.")]
        [SerializeField] private float spawnStagger = 0.15f;

        [Tooltip("무대에 <b>동시에</b> 서 있을 적 수의 상한. 총원과 다른 축이다 -\n" +
                 "총원은 '이 곡에서 몇을 베는가'(채보가 정한다), 이 값은 '화면이 몇을 담는가'(연출·성능·가독성).\n" +
                 "⚠ 교전 인원 + 다음 상대 후보 1명보다 작으면 PrepareStage가 필요한 만큼 끌어올리고 경고를 찍는다.")]
        [Min(1)]
        [SerializeField] private int maxAliveEnemies = 10;


        [Tooltip("스폰이 화면에 걸릴 때 자기 자리에서 밀어낼 수 있는 최대 거리(m).\n" +
                 "자리가 이미 화면 밖이면 0 — 그 자리에 그대로 선다.")]
        [SerializeField] private float spawnMaxOffset = 6f;

        [Header("Spawn Warp")]
        [Tooltip("적이 태어나는 균열들. 자리에서 가장 가까운 것 하나가 그 적의 등장 지점이 된다.\n" +
                 "⚠ 비우면 예전 경로(화면 밖 스폰) 그대로다 - 배선이 없으면 기능만 조용히 꺼진다.\n" +
                 "⚠ RiftController는 순수 연출이라 이 목록을 모른다. 적을 내는 주체는 여기다.")]
        [SerializeField] private Transform[] riftPoints;

        [Tooltip("균열에서 나오는 동안만 입는 머티리얼(EnemySpawnWarpMaterial).\n" +
                 "⚠ 비면 늘어남이 화면에 안 보인다 - 평소 입는 툰 머티리얼에는 _Warp가 없다.")]
        [SerializeField] private Material spawnWarpMaterial;

        [Tooltip("균열에서 자기 자리까지 오는 데 걸리는 시간(초). 길이 노브는 이것 하나다 -\n" +
                 "늘어남 진행이 이 구간에 정규화되므로 도착 프레임에 원형이 되는 것이 식으로 보장된다.\n" +
                 "⚠ 이 경로에서는 spawnMoveSpeed를 쓰지 않는다(거리가 아니라 시각을 맞춘다).")]
        [Min(0.05f)]
        [SerializeField] private float spawnWarpDuration = 1f;

        [Tooltip("자리에 도착한 뒤 균열 쪽 줄이 끊겨 구로 뭉치는 시간(초).\n" +
                 "이 구간에서는 아직 구다 - 적의 형태로 돌아오는 것은 그 다음이다.\n" +
                 "⚠ 길게 두면 끊긴 게 아니라 천천히 짧아지는 것으로 보인다.")]
        [Min(0.01f)]
        [SerializeField] private float spawnSnapDuration = 0.18f;

        [Tooltip("줄이 다 회수된 뒤 구가 적의 형태로 돌아오는 시간(초).\n" +
                 "스캔 띠가 꼬리에서 머리로 쓸려 오는 그 구간이다.")]
        [Min(0.01f)]
        [FormerlySerializedAs("spawnRetractDuration")]
        [SerializeField] private float spawnRestoreDuration = 0.35f;

        [Tooltip("균열에서 나올 때 뭉치는 구의 반지름(m).\n" +
                 "⚠ 비율이 아니라 미터다 - 균열이 어느 방향에 있든 같은 크기여야 한다.")]
        [Min(0.01f)]
        [SerializeField] private float spawnSphereRadius = 0.35f;

        [Tooltip("곡 시작(카운트다운)에 세우는 첫 무리도 균열에서 내보낼지. 끄면 그때만 예전 경로다.")]
        [SerializeField] private bool warpOnPrepareStage = true;

        [Header("Wander")]
        [Tooltip("교전 중이 아닌 적이 무대 전체에 고르게 서서 자기 자리 주위를 배회한다. 끄면 자기 자리에 정지(예전 동작).\n" +
                 "⚠ 무대에 선 적 전원이 대상이다 - 교전 중인 적만 빠진다(docs/SpreadAndStandby).")]
        [SerializeField] private bool wanderEnabled = true;

        [Tooltip("고른 배치가 무대 가장자리에서 띄우는 거리(m). 가장자리에 붙으면 배경 프롭과 겹친다.")]
        [Min(0f)]
        [SerializeField] private float homeEdgeMargin = 1f;

        [Tooltip("자기 자리 주위를 도는 원의 반경(m). 0이면 자리에 서 있는다.")]
        [Min(0f)]
        [SerializeField] private float homeDriftRadius = 0.75f;

        [Tooltip("배회 이동 속도(m/s). ⚠ 걷기 클립의 실제 루트 이동 속도와 같아야 발이 안 미끄러진다.\n" +
                 "Walk 4종 실측값이 정확히 1.297 m/s다.")]
        [SerializeField] private float wanderSpeed = 1.3f;

        [Tooltip("자리까지 이 거리(m)를 넘으면 따라잡기 시작한다. 그 안쪽은 wanderSpeed 그대로다(docs/WanderCatchUp).")]
        [Min(0f)]
        [SerializeField] private float catchUpStartDistance = 1f;

        [Tooltip("넘친 거리 1m당 더하는 속도(1/s). 1.5면 따라잡는 시상수가 약 0.67초다.")]
        [Min(0f)]
        [SerializeField] private float catchUpGain = 1.5f;

        [Tooltip("배회 속도 상한(m/s). ⚠ 플레이어 cruiseSpeed보다 커야 대시를 따라잡는다.\n" +
                 "걷기로 감당 못 하는 속도는 EnemyView가 Run으로 넘긴다.")]
        [SerializeField] private float maxWanderSpeed = 5f;

        [Tooltip("자기 자리 주위 원을 도는 속도(도/초).")]
        [SerializeField] private float orbitSpeed = 15f;

        [Tooltip("이 간격(초, 랜덤 범위)마다 도는 방향을 뒤집는다. 한 방향으로만 돌면 회전목마로 보인다.")]
        [SerializeField] private Vector2 orbitReverseInterval = new Vector2(3f, 7f);

        [Header("Standby")]
        [Tooltip("다음 상대 후보가 '이 패턴이 끝날 플레이어 자리'에서 떨어져 기다리는 최소 거리(m).\n" +
                 "더 가까우면 지금 상대(또는 시체)와 겹쳐 보인다(docs/SpreadAndStandby).")]
        [Min(0.5f)]
        [SerializeField] private float standbyDistance = 2.5f;

        [Tooltip("대기 거리의 상한(m). 대기 거리 = cruiseSpeed × 지금 패턴의 이동 창 + 결투 간격을 이 범위로 자른다 —\n" +
                 "창이 길어도 짧게라도 달리게 하되, 다음 창을 모르고 지금 창으로 추정하는 오차를 이 값이 묶는다.")]
        [SerializeField] private float standbyMaxDistance = 4f;

        [Header("Roster")]
        [Tooltip("등장시킬 적 종류. 여러 종을 넣으면 같은 모델 반복이 티 나지 않는다.")]
        [SerializeField] private EnemyDefinition[] rosterPool;

        [Tooltip("정예 적(외형이 다른 적, docs/KeySlashCombat Step 4-1). 채보의 처치 엔트리에 elite가 켜진 사슬이 이 적과 싸운다.\n" +
                 "비우면 정예 사슬도 일반 적과 싸운다(경고 1회).")]
        [SerializeField] private EnemyDefinition eliteDefinition;

        [Header("Key Slash (docs/KeySlashCombat)")]
        [Tooltip("정타(링이 가리키는 키) 한 타의 대미지. 사슬 HP = 공격 노트 수 × 이 값이라, 전부 정타면 정확히 0이 된다(원콤 처치).")]
        [Min(1)][SerializeField] private int matchDamage = 2;
        [Tooltip("변칙타(다른 키) 한 타의 대미지.")]
        [Min(0)][SerializeField] private int offKeyDamage = 1;
        [Tooltip("패리(방어 노드를 정타 + Perfect) 반격 한 번의 대미지(docs/InputVariety D7). 보너스다 — 사슬 HP 공식에는 없고,\n" +
                 "깎은 만큼 변칙타 손실이 메워져 잔여 삽입이 준다. 처치 엔트리 마지막 노드 전에는 체력이 1 아래로 안 내려간다. 0이면 반격 대미지 끔.")]
        [Min(0)][SerializeField] private int parryDamage = 2;
        [Tooltip("키 베기 클립 세트 — CharacterActionPlayer와 같은 에셋. 마지막으로 적중한 키의 절단 평면을 여기서 읽는다.")]
        [SerializeField] private KeySlashSet keySlashSet;

        [Tooltip("절단 세트 매칭에서 절단면 '높이' 차이에 매기는 가중치(도/m). 점수 = 각도차(도) + 이 값 × 거리차(m).\n" +
                 "기본 60이면 1cm ≈ 0.6도 — 목이냐 허리냐가 각도만큼 중요하다고 보는 값이다.\n" +
                 "올리면 높이를 더 따지고, 0이면 각도만 본다.")]
        [SerializeField] private float slicePositionWeight = 60f;

        [Header("Duel")]
        [Tooltip("적 공격 클립의 자동 배속 상한. 넘으면 정렬이 깨지므로 경고가 뜬다.")]
        [SerializeField] private float maxAttackSpeed = 2.5f;

        [Tooltip("만나는 지점의 플레이어 몫. 1이면 적은 제자리에 서고 플레이어가 전부 좁힌다.\n" +
                 "적이 정지 표적으로 보이지 않게 하는 것은 이제 '마중 한 걸음'이 아니라 견제 클립(Pattern.EnemyFeint)이다 —\n" +
                 "1보다 낮추면 적 이동이 창에 비례해 커져 그 견제 구간이 0.735배로 잘린다.")]
        [Range(0.5f, 1f)]
        [SerializeField] private float playerShare = 1f;

        [Tooltip("견제 클립을 걸 최소 창(초). 표적이 되는 순간부터 임팩트까지 이보다 짧으면 재생하지 않고 Idle로 둔다.\n" +
                 "너무 짧은 재생은 동작이 아니라 깜빡임으로 보인다.")]
        [SerializeField] private float minFeintWindow = 0.35f;

        [Tooltip("플레이어의 목표 이동 속도(m/s). 도착 시각과 대기 거리를 이 속도로 역산한다.")]
        [SerializeField] private float cruiseSpeed = 4.5f;

        [Tooltip("플레이어가 cruiseSpeed로 갈 수 있는 시간에 더해 주는 여유(초).\n" +
                 "0이면 딱 cruiseSpeed로 달려 '천천히 다가가는 압박감'이 사라진다.\n" +
                 "⚠ 상수여야 한다 — 창의 비율로 만들면 창이 길수록 느려지는 문제가 되돌아온다.")]
        [SerializeField] private float playerArriveSlack = 0.15f;

        [Tooltip("다음 상대에게 가는 이동에 보장하는 최소 시간(초).\n" +
                 "직전 결정타의 정착이 '도착 마감 − 이 값'보다 늦으면 마무리(트림 꼬리·거리 커브 꼬리)를 자르고 떠난다 —\n" +
                 "안 그러면 이동이 한 프레임 순간이동으로 접힌다. 단 직전 결정타의 임팩트 + 히트스톱 전에는 자르지 않는다.\n" +
                 "0이면 예전 동작(정착까지 기다린다).")]
        [SerializeField] private float minTravelWindow = 0.1f;

        [Tooltip("Attacker.Enemy 패턴의 결말에서 뒤로 물러나는 거리(m). 물러난 그 자리에 선다.\n" +
                 "⚠ Attacker.Player 실패는 언제나 제자리 패링이라 이 값을 쓰지 않는다.")]
        [SerializeField] private float failRetreatDistance = 1.5f;
        [Tooltip("후퇴에 걸리는 시간(초). 이 시간이 지나야 다시 접근을 시작한다.")]
        [SerializeField] private float retreatDuration = 0.25f;

        [Header("Approach")]
        [Tooltip("회피한 적에게 다시 다가갈 때, 남은 빈 시간(=1) 중 이동에 쓸 비율.\n" +
                 "0.5면 절반 만에 도착하고 나머지 절반은 서서 기다린다 — 같은 거리를 절반 시간에 가므로 속도는 2배다.\n" +
                 "1이면 예전과 같다(창 전체를 이동에 쓴다). 재접근에만 걸리고 새 표적으로 가는 주 경로는 건드리지 않는다.")]
        [Range(0.2f, 1f)]
        [SerializeField] private float playerApproachShare = 1f;

        [Header("Death")]
        [SerializeField] private float scatterSpeed = 2.5f;
        [SerializeField] private float scatterSpin = 180f;
        [Tooltip("조각 레이어. 조각끼리의 충돌은 자동으로 꺼진다.")]
        [SerializeField] private int pieceLayer;
        [Tooltip("잔해를 회수하기까지의 시간(초).")]
        [SerializeField] private float debrisLifetime = 4f;
        [Tooltip("동시 활성 조각 상한(정적 프록시 경로). 넘으면 오래된 것부터 회수한다.")]
        [SerializeField] private int maxActivePieces = 96;

        [Tooltip("동시 활성 시체 상한. 래그돌 비용은 조각 수가 아니라 스켈레톤 수에 비례하므로 조각 상한과 따로 잡는다.")]
        [SerializeField] private int maxActiveCorpses = 6;

        [Tooltip("루트 조각을 스킨드로 남겨 래그돌에 넘긴다. 래그돌이 실제로 붙어 있을 때만 켤 것 —\n" +
                 "물리가 없으면 그 조각만 공중에 매달린 채 남는다(docs/EnemyRagdoll/ 후속 플랜).")]
        [SerializeField] private bool keepRootSkinnedForRagdoll;

        [Header("Corpse Bleed")]
        [Tooltip("절단면마다 조각에 붙는 루프 출혈 이펙트. 비면 출혈이 없다(예전 동작).")]
        [SerializeField] private GameObject bleedPrefab;
        [Tooltip("출혈 이펙트 풀 크기. 시체 하나가 조각 수만큼 쓰므로 (동시 시체 수 x 조각 수)가 실질 하한이다.")]
        [SerializeField] private int bleedPoolSize = 24;

        [Header("Dissolve")]
        [Tooltip("적·시체가 사라지는 시간(초).")]
        [SerializeField] private float dissolveDuration = 1.2f;
        [Tooltip("소멸 동안만 입는 머티리얼(Assets/Shaders/Materials/EnemyDissolveMaterial.mat). 비면 소멸이 화면에 안 보인다 — 평소 툰 머티리얼에는 _Dissolve가 없어서 시간만 흐르다 그냥 사라진다(배선 누락 시 예전 동작).")]
        [SerializeField] private Material dissolveMaterial;

#if UNITY_EDITOR
        [Header("Debug (Editor Only)")]
        [Tooltip("채보 없이 패턴을 투입했을 때(PatternHandler의 Debug: Set Test Pattern) 쓸 전투 지시.\n" +
                 "정상 재생에서는 ChartPlayer가 항상 cue를 밀어 넣으므로 이 값은 쓰이지 않는다.\n" +
                 "killOnSuccess를 켜면 채보 없이도 처치·절단을 시험할 수 있다.")]
        [SerializeField] private EnemyCue debugCue = new EnemyCue();
#endif

        [Header("Gizmos")]
        [SerializeField] private bool drawGizmos = true;
        [SerializeField] private Color gizmoRingColor = new Color(0.3f, 0.8f, 1f);
        [SerializeField] private Color gizmoDuelColor = new Color(1f, 0.35f, 0.2f);

        /// <summary>교전 상대가 바뀌는 순간. 카메라 재프레이밍·UI·SFX가 본체 수정 없이 붙는다.</summary>
        public event Action<EnemyView, EnemyView> OnOpponentChanged;

        /// <summary>
        /// 적의 <b>죽음이 확정된 순간</b>(패턴 완료). 승격·링 보충과 같은 시점이라 이 셋은 갈라지면 안 된다.
        /// <b>화면에서는 아직 아무 일도 안 일어났다</b> — 갈라지는 순간은 <see cref="OnEnemyBurst"/>다.
        /// </summary>
        public event Action<EnemyView> OnEnemyKilled;

        /// <summary>
        /// 적이 <b>실제로 갈라지는 순간</b>(사망 클립의 트림 끝). 화면에서 사건이 일어나는 시각이라
        /// 카메라 쉐이크처럼 '보이는 것에 붙는' 연출은 이쪽을 구독한다.
        /// </summary>
        public event Action<EnemyView> OnEnemyBurst;

        /// <summary>
        /// 이번 교전에서 <b>둘이 어디서 만날지</b>. 두 위치를 동시에 아는 곳이 여기뿐이라 계산도 여기서 한다.
        ///
        /// <para><c>PlayerCombatMover</c>가 구독해 자기 몫만 움직인다 —
        /// <b>디렉터는 플레이어를 모른다</b>(계층을 뒤집지 않는다).</para>
        /// </summary>
        public readonly struct DuelPlan
        {
            public readonly Vector3 PlayerPosition;
            public readonly Vector3 EnemyPosition;
            public readonly float ArriveTime;   // 둘 다 이 시각까지 도착해야 한다(= 클립 시작)

            /// <summary>
            /// 플레이어가 자기 자리에 도착할 시각. 보통 <see cref="ArriveTime"/>과 같지만,
            /// 같은 상대와 이어 싸우는 재접근(회피 뒤)에서는 <c>playerApproachShare</c>만큼 <b>앞당겨진다</b> —
            /// 그 구간은 거리가 창에 맞춰지지 않아 그냥 두면 늘어져 기어간다.
            ///
            /// <para><b>앞당기기만 한다.</b> 늦추면 대시가 플레이어 자기 스윙 한복판으로 들어간다
            /// (스윙 시작 시각은 이 시점에 알 수 없다 — <c>docs/FailConverge</c>의 폐기된 DepartTime 안).
            /// 일찍 도착해 서 있는 것은 언제나 안전하다(적의 <c>EarliestArrival</c>과 같은 규율).</para>
            /// </summary>
            public readonly float PlayerArriveTime;

            /// <summary>
            /// 플레이어가 <b>출발해도 되는 시각</b> = 직전 액션의 애니메이션이 완전히 마무리되는 시각
            /// (<c>CharacterActionPlayer.ActionSettleTime</c>). 그 전에 움직이면 칼을 휘두르는 채로 미끄러진다.
            ///
            /// <para><b>이동 창은 <c>PlayerArriveTime − PlayerDepartTime</c>이고, 그것이 다음 상대 후보가
            /// 기다릴 거리를 정한다</b>(<see cref="AssignStandby"/>).</para>
            ///
            /// <para><b>예전에 이 값이 폐기된 이유는 사라졌다</b>(<c>docs/FailConverge</c>) — 당시엔 계획 시점에
            /// 플레이어 스윙 시작을 몰라 출발을 늦추면 대시가 자기 스윙 한복판으로 들어갔다. 지금은
            /// <c>CharacterActionPlayer.ResolveFinalStart</c>가 그 시각(정지 예산 포함)을 주므로 도착 마감이 스윙 시작으로 좁혀져 있다.</para>
            /// </summary>
            public readonly float PlayerDepartTime;

            /// <summary>
            /// 출발의 <b>상한</b> = <c>PlayerArriveTime − minTravelWindow</c>(직전 결정타의 임팩트 + 히트스톱보다는 늦게).
            /// 정착은 히트스톱이 뒤로 밀 수 있어 받는 쪽이 매 프레임 다시 읽는데, 그 값이 이것보다 늦으면
            /// <b>마무리를 자르고 여기서 떠난다</b> — 안 그러면 이동 창이 0으로 접혀 한 프레임에 순간이동한다(docs/ArrivalSnap A).
            /// </summary>
            public readonly float PlayerLatestDepartTime;

            /// <summary>플레이어 → 적 방향의 단위벡터(평면). 거리 커브가 이 축 위에서 플레이어를 민다.</summary>
            public readonly Vector3 Axis;

            /// <summary>이번 패턴에서 칼이 닿는 절대 시각. 거리 커브의 시간 원점(t = 0)이다.</summary>
            public readonly float ImpactTime;

            /// <summary>이번 패턴의 템플릿. 거리 커브를 들고 있는 주체다(널일 수 있다 — 디버그 경로).</summary>
            public readonly Pattern Template;

            /// <summary>노드 끝 시각들(임팩트 기준 상대초, 마지막 = 0). 노드별 거리 커브가 이것으로 자기 구간을 찾는다(docs/DuelDistanceCurve/Plan_NodeDuelCurve).</summary>
            public readonly float[] NodeEndRel;

            public DuelPlan(Vector3 player, Vector3 enemy, float arriveTime, float playerArriveTime,
                            float playerDepartTime, float playerLatestDepartTime, Vector3 axis, float impactTime,
                            Pattern template, float[] nodeEndRel)
            {
                NodeEndRel = nodeEndRel;
                PlayerPosition = player;
                EnemyPosition = enemy;
                ArriveTime = arriveTime;
                PlayerArriveTime = playerArriveTime;
                PlayerDepartTime = playerDepartTime;
                PlayerLatestDepartTime = playerLatestDepartTime;
                Axis = axis;
                ImpactTime = impactTime;
                Template = template;
            }
        }

        /// <summary>결투 배치가 정해진 순간. 플레이어 이동이 이것만 구독한다.</summary>
        public event Action<DuelPlan> OnDuelScheduled;

        /// <summary>
        /// 실패한 적이 재생하는 반응 클립. <b>같은 실패라도 화면에 남는 사실이 다르다</b> —
        /// 막으면 칼이 맞부딪히고, 물러나면 칼이 아예 닿지 않는다.
        /// </summary>
        public enum EnemyReaction
        {
            /// <summary>제자리에서 막아 세웠다(<c>parryStateName</c>). 칼이 만나는 유일한 실패다.</summary>
            Parry,

            /// <summary>물러났다(<c>evadeStateName</c>). <c>Attacker.Enemy</c>에서는 플레이어 피격의 여파다.</summary>
            Evade
        }

        /// <summary>
        /// 실패로 적이 반응 클립을 재생하는 순간(<b>확정</b>). 어떤 반응인지와 <b>칼이 만나는 시각</b>을 함께 준다.
        ///
        /// <para><b>왜 <c>OnPatternComplete</c>로는 안 되나</b>: 그 페이로드에는 막았는지 굴렀는지가 없다.
        /// 그건 다음 패턴의 창을 보고 여기서 정하며(<see cref="ResolveRetreatDistance"/>),
        /// 실패를 한 덩어리로 보면 <b>적이 뒤로 구르는 동안 허공에서 스파크가 튄다</b>.</para>
        ///
        /// <para><b>왜 임팩트 시각을 같이 주나</b>: 확정은 마지막 노드를 입력한 순간이고 칼이 만나는 것은
        /// 그보다 <c>goodWindow + ImpactOffset</c> 뒤다(<see cref="OnEnemyKilled"/>와 <see cref="OnEnemyBurst"/>가
        /// 갈려 있는 것과 같은 이유). 시각을 실어 보내면 구독자는 예약만 하면 된다.</para>
        /// </summary>
        public event Action<Pattern, EnemyReaction, float> OnEnemyReacted;

        /// <summary>기즈모용 — 지금 살아 있는 계획. 숫자로는 안 보이는 문제라 씬 뷰에 그린다.</summary>
        private DuelPlan? lastPlan;

        /// <summary>
        /// 이번 교전의 축(플레이어 → 적)과 그 주인. <b>상대와 수명을 같이한다</b> —
        /// 사슬 내내 유지되고 상대가 바뀌면 그 자리에서 새로 잡힌다(<see cref="DuelGap.ResolveAxis"/>).
        /// </summary>
        private Vector3 duelAxis;
        private EnemyView duelAxisOwner;

        /// <summary>
        /// 지금 판정 대상 패턴에서 누가 휘두르는가. 예약이 없으면 Player(적 무방비)로 본다.
        /// <b>출처는 패턴이다</b> — 채보가 아니라(같은 패턴이 엔트리마다 다른 역할을 가질 수 없다).
        /// </summary>
        public Attacker CurrentAttacker
        {
            get
            {
                if (pendingTokens.Count == 0) return Attacker.Player;
                int token = pendingTokens.Peek();

                foreach (var r in reservations)
                {
                    if (r.token == token) return AttackerOf(r.template);
                }

                return Attacker.Player;
            }
        }

        /// <summary>패턴의 역할. 템플릿이 없는 디버그 경로는 Player(적 무방비)로 본다.</summary>
        private static Attacker AttackerOf(Pattern template) =>
            template != null ? template.Attacker : Attacker.Player;

        private sealed class Reservation
        {
            public int token;
            public EnemyCue cue;
            public Pattern template;   // 클립 슬롯·ImpactOffset·Attacker 조회용
            public EnemyView opponent;
            public float impactTime;
            public bool resolved;

            /// <summary>상대가 배정됐는가. <b>큐 투입 시점에는 아직 모른다</b> — 이전 패턴의 성패가 상대를 정하기 때문.</summary>
            public bool bound;

            // 배정 시점에 필요한 값들. 접수 때 챙겨 두고 배정 때 꺼내 쓴다.
            // arriveTime은 여기 두지 않는다 — ResolveScheduleStart가 '지금'에 의존하므로 배정 시점에 계산해야 한다.
            public ClipAlignment attack;
            public float startTime;

            /// <summary>
            /// 첫 노드의 입력 예정 시각. <b>연타에서만 쓰인다</b> — 그때가 곧 창이 열리는 순간이고,
            /// 플레이어는 <b>그 전에</b> 적 앞에 도착해 있어야 한다(§연타).
            /// </summary>
            public float firstNodeTime;

            /// <summary>노드 끝 시각들(임팩트 기준, 마지막 = 0) — 노드 입력 시각끼리의 차이. 노드별 거리 커브가 읽는다.</summary>
            public float[] nodeEndRel;

            /// <summary>
            /// 마지막으로 적중한 키 베기가 쓴 변주(<c>KeySlashSet.Resolve(KeySlashInfo)</c>로 그 입력에서 고른 것). 절단 각도 = 그 변주의 평면,
            /// 마지막 노드면 그 적 클립이 맞는·사망 동작. null이면 없음. 키·입력 횟수가 아니라 변주를 드는 이유: 콤보 변주는 패턴·노드로 정해진다(docs/ComboPattern).
            /// </summary>
            public KeySlashSet.Variant lastVariant;

            /// <summary>마지막 노드를 키 베기가 적중했다 — 그 변주의 적 클립이 맞는 동작·사망 동작이 된다(docs/KeySlashTool D17·D18).</summary>
            public bool lastNodeLanded;

            /// <summary>
            /// 이 패턴의 노드를 지금까지 전부 정타로 쳤다(변칙타·놓친 노드가 <see cref="HandleFirstMiss"/>에서 내린다).
            /// 콤보면 처치 절단이 노드 전체의 면이 된다(docs/ComboAllCuts D2).
            /// </summary>
            public bool allMatched = true;

            /// <summary>키 반응을 재생한 노드(같은 노드의 적 합은 건너뛴다, D18). −1이면 없음.</summary>
            public int keyReactionNode = -1;

            /// <summary>노드 입력 예정 시각들(절대). 방어 노드 적 공격의 예정 출발이 읽는다(docs/InputVariety D5).</summary>
            public float[] nodeTimes;

            /// <summary>예정 출발을 아직 안 본 첫 방어 노드(<see cref="TickGuardAttacks"/>의 커서). 마지막 노드는 결정타 예약이 든다.</summary>
            public int nextGuardNode;

            /// <summary>방어 패턴의 마지막 노드를 패리했다 — 적은 막힌 칼을 휘두르는 대신 튕겨나며 맞는다. 그 패리 변주(없으면 null).</summary>
            public bool lastNodeParried;
            public KeySlashSet.Variant lastParry;

            /// <summary>배정 시점에 특별 처치(플레이어 단독 연출)로 잡혔다 — 적은 견제·합 없이 가드로 선다.</summary>
            public bool finisherSolo;

            /// <summary>
            /// 특별 처치인데 패턴이 콤보다 — 콤보의 마지막 노드가 곧 결정타라 적은 노드마다 맞고(교전 적 전원)
            /// 그 변주의 사망 클립·절단면으로 갈라진다(docs/PatternStudio D2). 견제를 끄는 것은 특별 처치 그대로다.
            /// </summary>
            public bool SoloFinisherClip => finisherSolo && (template == null || !template.HasCombo);
        }

        private sealed class Debris
        {
            public List<SlicePiece> pieces;
            public EnemyView view;
            public float time;
        }

        /// <summary>
        /// 처치 확정 후 <b>임팩트 시각을 기다리는</b> 교체 예약.
        ///
        /// <para>성패 확정(패턴 완료)은 마지막 노드를 <i>입력한 순간</i>에 일어나는데, 플레이어 칼은
        /// <c>Deadline(= LastNodeTime + goodWindow) + Pattern.ImpactOffset</c>에 지나가도록 정렬돼 있다.
        /// Perfect로 치면 그 둘이 goodWindow만큼 벌어지므로, 확정 즉시 갈라뜨리면
        /// <b>잘 칠수록 적이 칼보다 먼저 죽는다.</b> 그래서 확정과 연출을 분리한다
        /// (<see cref="SliceTargetDirector"/>가 투사체에 쓰는 것과 같은 규율).</para>
        /// </summary>
        private sealed class PendingKill
        {
            public EnemyView opponent;
            public SliceSet set;

            /// <summary>실제로 갈라지는 시각 = <b>임팩트 프레임</b>. 히트스톱이 걸리면 정지 시간만큼 뒤로 밀린다.</summary>
            public float burstTime;
        }

        /// <summary>교체된 시체 하나. 수명은 조각이 잠들거나 <c>debrisLifetime</c>이 지나면 끝난다.</summary>
        private sealed class Corpse
        {
            public CorpseView view;
            public GameObject prefab;
            public float time;
            public WeaponDrop weapon;   // 그 적이 놓친 칼(없으면 null) — 시체와 같이 사라진다
        }

        private readonly List<EnemyView> ring = new List<EnemyView>();
        private readonly List<Reservation> reservations = new List<Reservation>();
        private readonly Queue<EnemyCue> pendingCues = new Queue<EnemyCue>();
        private readonly Queue<int> pendingTokens = new Queue<int>();
        private readonly List<Debris> debris = new List<Debris>();
        private readonly List<PendingKill> pendingKills = new List<PendingKill>();
        private readonly List<Corpse> corpses = new List<Corpse>();
        private readonly List<Vector3> positionScratch = new List<Vector3>();
        private int nextToken;

        // BakeMesh 대상 메쉬 재사용 큐. 교체마다 new Mesh()를 만들면 GC 압박이 된다.
        private readonly Queue<Mesh> frozenMeshPool = new Queue<Mesh>();

        private EnemyView currentOpponent;

        // ── 교전 체력(docs/EnemyHealth) ──
        // 사슬 첫머리에 그 사슬의 공격 노트 합으로 잡고, Good/Perfect 한 타마다 1 줄인다.
        // 처치 엔트리를 해결할 때 0이면 처치, 남았으면 잔여 패턴이 끼어든다(이월 켜짐) 또는 리셋(꺼짐).
        // 교전 하나에 하나다 — 다수 교전이어도 상대 전원이 공유한다.
        private int owed;
        private int healthMax;

        // 체력을 잡은 교전인가. 채보를 안 거친 경로(튜토리얼 드릴·디버그)는 체력이 없어 예전 처치식(성공 여부)을 쓴다 —
        // 안 그러면 체력 0 = 처치라 실패해도 죽는다.
        private bool healthTracked;

        // 잔여 이월(Loop)인가. ChartPlayer.Play가 정한다 — 드릴은 Play를 안 거쳐 꺼진 채로 남는다.
        private bool carryResidual;

        // 체력을 들고 가는 중이다(처치 엔트리를 끝냈는데 남았다) — 잔여 패턴이 갚을 때까지 다음 사슬의 체력을 잡지 않는다.
        private bool carrying;

        // 사슬 첫머리 예약의 체력 설정은 <b>한 프레임 미룬다</b>. 처치 확정(ResolveReservation)과 다음 예약의 배정
        // (BindNextReservation)이 같은 완료 디스패치 안이라, 즉시 잡으면 같은 이벤트를 듣는 ChartPlayer·실루엣이
        // 구독 순서에 따라 '다음 사슬의 체력'을 읽는다(성공한 처치 뒤에도 잔여가 끼어든다). 미루면 그 디스패치 동안
        // 체력은 언제나 '방금 끝난 엔트리의 값'이다 — 첫 노드는 그보다 한참 뒤라 깎일 일이 없다.
        private Reservation pendingHealthSet;

        /// <summary>체력을 잡은 교전인가(채보를 거친 경로). 아니면 처치·마무리 판정이 예전처럼 성공 여부를 본다.</summary>
        public bool HealthTracked => healthTracked;

        /// <summary>정타 한 타의 대미지. 사슬 HP(<c>ChartPlayer</c>)와 잔여 노트 수가 이 값으로 환산된다 — 복제하지 않는다.</summary>
        public int MatchDamage => Mathf.Max(matchDamage, 1);

        /// <summary>패리 반격 한 번의 대미지(보너스, docs/InputVariety D7). 0이면 끔.</summary>
        public int ParryDamage => Mathf.Max(parryDamage, 0);

        /// <summary>키 베기 클립 세트 — 노드 칼 닿는 순간 이펙트(<c>PatternEffectDirector</c>)가 같은 변주를 고르려고 읽는다(docs/NodeImpactEffect D5).</summary>
        public KeySlashSet KeySlashSet => keySlashSet;

        // 지금 사슬이 처음부터 정타만 쳤는가(docs/KeySlashCombat Step 4). 사슬 첫머리 배정에서 true로,
        // 변칙타·놓친 노드(OnJudgeTargetFirstMiss)에서 false로. 패턴 단위 AllCorrect로는 사슬 앞 엔트리의 흠을 못 본다.
        private bool chainAllMatched = true;

        /// <summary>지금 사슬이 처음부터 전부 정타인가 — 특별 처치(결정타)의 조건이다.</summary>
        public bool ChainAllMatched => chainAllMatched;

        /// <summary>남은 체력(갚아야 할 타수). 체력을 안 잡은 교전이면 0.</summary>
        public int OwedHits => healthTracked ? owed : 0;

        /// <summary>
        /// 체력이 바뀌었다(잡힘 · 한 타 · 이월 · 정리). 적 머리 위 체력 바(<c>EnemyHealthBarView</c>)가 구독한다.
        /// </summary>
        public event System.Action<EnemyHealthInfo> OnHealthChanged;

        /// <summary>
        /// 처치 엔트리를 끝냈는데 체력이 남았을 때 <b>그 체력을 들고 가는가</b>(잔여 패턴 삽입). Loop에서만 켠다 —
        /// Linear는 곡 길이로 끝나 뒤로 밀 시간이 없어 사슬 끝에서 리셋한다.
        /// </summary>
        public void SetCarryResidual(bool carry) => carryResidual = carry;

        /// <summary>
        /// 들고 가던 남은 체력을 버린다 — 갚을 잔여 패턴을 끼울 수 없을 때(<c>ChartPlayer.InsertResidual</c>).
        /// 안 버리면 이월이 풀리지 않아 다음 사슬의 체력 설정(<see cref="TickHealthSet"/>)이 영영 기다린다.
        /// </summary>
        /// <para>⚠ <c>ChartPlayer</c>와 이 클래스가 같은 완료 이벤트를 들어 순서가 보장되지 않는다 — 아직 이월로
        /// 넘어가기 전이면 표식만 세우고 <see cref="ResolveReservation"/>가 이월 대신 접는다.</para>
        public void DropCarriedHealth()
        {
            if (!carrying)
            {
                dropCarryPending = true;
                return;
            }

            owed = 0;
            carrying = false;
            healthTracked = false;
            RaiseHealth(EnemyHealthChange.Cleared);
        }

        private bool dropCarryPending;

        /// <summary>
        /// 미뤄 둔 사슬 체력을 잡는다(배정 다음 프레임). 이월 중이면 기다린다 — 그 예약은 잔여 삽입의 큐 회수로
        /// 취소되거나(<see cref="CancelReservation"/>가 지운다), 잔여가 갚아진 뒤에 잡힌다.
        /// </summary>
        private void TickHealthSet()
        {
            var r = pendingHealthSet;
            if (r == null || carrying) return;

            pendingHealthSet = null;
            if (r.resolved) return;

            owed = healthMax = r.cue.chainHealth;
            healthTracked = true;
            RaiseHealth(EnemyHealthChange.Set);
        }

        // 체력 표시 큐(docs/DeferredHealthBar). 논리 체력(owed)은 판정 순간에 깎이지만 바에는 그 박의 동작이 끝날 때 보인다.
        // 보일 시각은 직전 항목보다 이르지 않다 — Set·Carry가 미룬 Hit을 앞지르지 않는다(FIFO).
        private readonly Queue<(float showAt, EnemyHealthInfo info)> healthDisplayQueue = new Queue<(float, EnemyHealthInfo)>();
        private float lastHealthShowAt = float.NegativeInfinity;

        private void RaiseHealth(EnemyHealthChange reason) => RaiseHealth(reason, Time.time);

        private void RaiseHealth(EnemyHealthChange reason, float showAt)
        {
            lastHealthShowAt = Mathf.Max(showAt, lastHealthShowAt);
            healthDisplayQueue.Enqueue((lastHealthShowAt, new EnemyHealthInfo(owed, healthMax, reason)));
            TickHealthDisplay();
        }

        /// <summary>때가 된 표시를 낸다. 같은 프레임에 몰린 연속 Hit은 마지막(누적) 하나만 낸다.</summary>
        private void TickHealthDisplay()
        {
            while (healthDisplayQueue.Count > 0 && healthDisplayQueue.Peek().showAt <= Time.time)
            {
                var info = healthDisplayQueue.Dequeue().info;
                if (info.Reason == EnemyHealthChange.Hit && healthDisplayQueue.Count > 0
                    && healthDisplayQueue.Peek().showAt <= Time.time
                    && healthDisplayQueue.Peek().info.Reason == EnemyHealthChange.Hit)
                    continue;

                OnHealthChanged?.Invoke(info);
            }
        }

        /// <summary>
        /// 이 노드의 피해가 바에 보일 시각(Plan D-4) — 합 노드는 플레이어 합 원소의 박 길이 뒤(임팩트 상한),
        /// 합 원소가 비었거나 마지막 노드면 임팩트.
        /// </summary>
        private float HitShowTime(NodeJudgedInfo info)
        {
            var head = HeadReservation();
            float impact = head != null ? head.impactTime : Time.time;

            // 콤보는 합이 없고 노드 피해를 마지막 칼에 모아 한 번에 보인다(docs/ComboAlwaysPlay D7) — 합 원소 유무에 기대지 않는다.
            if (info.Template.HasCombo) return impact;

            var clips = info.Template.PlayerExchangeClips;
            if (info.NodePosition >= info.NodeCount - 1 || clips == null || info.NodePosition >= clips.Count)
                return impact;

            var clip = clips[info.NodePosition];
            if (clip == null || !clip.IsUsable) return impact;

            float speed = clip.Speed * BeatClip.PlaySpeed(ClipSequence.AuthoredDuration(clip), clip.Beats, SongBpm);
            float length = speed > 0f ? clip.ResolvedDuration / speed : 0f;
            float end = Time.time + length;

            // 결정타가 그보다 먼저 시작하면 합은 끝까지 안 나온다(끊긴다) — 그 박의 끝은 화면에 오지 않으므로
            // 결정타 임팩트에 합쳐 한 번에 보인다(QA BUG-2, Pattern(7, 4, 1)).
            float finalStart = head != null && playerActionPlayer != null
                ? playerActionPlayer.ResolveFinalStart(head.template, head.impactTime, head.firstNodeTime)
                : float.NaN;
            if (!float.IsNaN(finalStart) && end > finalStart) return impact;

            return Mathf.Min(end, impact);
        }

        /// <summary>
        /// 지금 교전 중인 상대. 없으면 null.
        ///
        /// <para><see cref="OnOpponentChanged"/>만으로는 <b>구독 시점의 상태를 알 수 없다</b> —
        /// 구독보다 먼저 승격이 일어났으면 그 이벤트는 이미 지나갔다. 구독 직후 한 번 읽어 동기화하라고 연다.</para>
        /// </summary>
        public EnemyView CurrentOpponent => currentOpponent;

        /// <summary>
        /// 이 적이 <b>지금 교전 중</b>인가. 배회 제외 · 거리 단계 분류 · 이격 면제 · 기즈모 색이 전부 이것을 묻는다.
        ///
        /// <para><b>⚠ 한 패턴이 여럿을 상대하게 되면 바뀌는 곳이 이 한 줄이다</b>(docs/CombatLegibility).
        /// 그래서 <c>== currentOpponent</c>를 다른 곳에 새로 적지 않는다 — 넷 중 하나를 빠뜨리게 된다.
        /// <b>교전 인원을 정하는 것은 이 클래스가 아니라 패턴이다.</b></para>
        /// </summary>
        public bool IsEngaged(EnemyView view) =>
            view != null && (view == currentOpponent || engagedOpponents.Contains(view));

        /// <summary>
        /// 지금 교전 중인 적 <b>전원</b>. <c>[0]</c>이 대표(<see cref="currentOpponent"/>)다.
        ///
        /// <para><b>⚠ <c>currentOpponent</c>를 리스트로 갈아엎지 않는다.</b> 거리 커브·결투 축·후퇴 자리·
        /// 반응 이벤트·카메라는 전부 <b>하나를 골라야 하는</b> 성질이라 리스트로 바꿔도 결국 대표를 뽑게 된다.
        /// 그 다섯은 대표를 그대로 읽고, 여기 목록은 <b>배정·리액션·처치</b>만 늘린다(docs/CombatLegibility).</para>
        /// </summary>
        private readonly List<EnemyView> engagedOpponents = new List<EnemyView>();

        /// <summary>처치 루프용 사본. 처치가 목록을 비우므로 순회 중에 직접 돌면 안 된다.</summary>
        private readonly List<EnemyView> engagedScratch = new List<EnemyView>();

        /// <summary>적 클립의 자동 배속 상한. 기습도 같은 상한을 써야 정렬 규율이 한 벌로 남는다.</summary>
        public float MaxAttackSpeed => maxAttackSpeed;

        /// <summary>지금 무대에 살아 있는 적들(읽기 전용). 구르기 방향처럼 "적이 없는 쪽"을 재는 연출이 쓴다.</summary>
        public IReadOnlyList<EnemyView> Ring => ring;

        /// <summary>무대 반경. 구르기가 무대 밖으로 나가지 않게 하는 데 쓴다.</summary>
        public float StageRadius => stageRadius;

        /// <summary>무대 중심(월드 고정).</summary>
        public Vector3 ArenaCenter => Center;

        /// <summary>표적 후보 버퍼. positionScratch와 인덱스가 1:1이어야 한다.</summary>
        private readonly List<EnemyView> candidateScratch = new List<EnemyView>();

        /// <summary>
        /// 이 무대에 세울 적 수. <b>채보가 정한다</b> — <c>killOnSuccess</c> 엔트리 수의 합이라
        /// <b>마지막 엔트리에서 마지막 적이 죽고 잔여가 0</b>이 된다(docs/CombatLegibility).
        /// <see cref="PrepareStage"/>가 인자로 받아 채우고, 0 이하면 <see cref="DebugRosterCount"/>를 쓴다.
        /// </summary>
        private int stageRosterCount;

        /// <summary>채보 없이 무대를 세우는 디버그 경로의 인원. 정상 경로에서는 아무도 안 읽는다.</summary>
        private const int DebugRosterCount = 4;

        /// <summary>
        /// 곡이 시작돼 <b>남은 적이 순차적으로 등장해도 되는가</b>. <see cref="BeginStageEntrance"/>가 연다.
        ///
        /// <para>안 열면 <c>PrepareStage</c>가 세운 만큼만 서 있다 — 그래서 게이트를 여는 일과
        /// <c>deferEntrance</c>를 켜는 일은 <b>호출부 한 곳에서 짝으로</b> 한다(<c>ChartPlayer</c>).</para>
        /// </summary>
        private bool entranceOpen;

        /// <summary>다음 등장 시각. 간격은 <see cref="spawnStagger"/>를 그대로 쓴다(뜻이 이미 그것이다).</summary>
        private float nextEntranceAt;

        /// <summary>
        /// 이 무대에서 지금까지 태운 적 수. <b>총원 초과 보충을 막는 것이 이 값의 유일한 일이다</b> —
        /// 그래서 "누가 몇 번째로 태어났는가"를 들 필요가 없고 카운터 하나로 끝난다.
        /// </summary>
        private int spawnedTotal;

        /// <summary>
        /// 실제로 적용되는 동시 인원 상한. <c>maxAliveEnemies</c>를 <b>끌어올린</b> 값이다 —
        /// 교전 인원 + 다음 상대 후보보다 작으면 교전을 못 채우기 때문(<see cref="ResolveMaxAlive"/>).
        /// </summary>
        private int effectiveMaxAlive = 1;

        /// <summary>
        /// 쉬는 적마다의 <b>고정 자리</b>(무대 전체에 고르게, <see cref="EnemyRing.SpreadSlots"/>).
        /// <b>인원이 바뀔 때만</b> 다시 짠다(<see cref="RebuildHomes"/>) — 매 프레임 짜면 서로 자리를 바꾸며 가로지른다.
        /// </summary>
        private readonly Dictionary<EnemyView, Vector3> homes = new Dictionary<EnemyView, Vector3>();

        // 배회 버퍼(할당 0).
        private readonly List<EnemyView> spreadScratch = new List<EnemyView>();
        private readonly List<Vector3> slotScratch = new List<Vector3>();

        /// <summary>
        /// <b>다음 상대 후보</b> — 지금 패턴이 끝날 플레이어 자리 근처에 미리 와서 기다린다(docs/SpreadAndStandby).
        ///
        /// <para><b>⚠ 다음 상대로 확정된 것이 아니다</b>(§11-1) — 지금 패턴이 처치로 끝나야 상대가 된다
        /// (<see cref="TakeNearestTarget"/>가 이것부터 본다). 살아남으면 그 자리에서 계속 기다린다.</para>
        /// </summary>
        private EnemyView standbyOpponent;

        // 대기 자리의 기준. 지정 순간(BindReservation)의 결투 계획에서 나온다.
        private Vector3 standbyEnd;        // 이 패턴이 끝날 플레이어 자리
        private Vector3 standbyLaneA;      // 피해야 할 통로(계획의 플레이어 자리 – 적 자리)
        private Vector3 standbyLaneB;
        private float standbyRange;        // 끝 자리에서 떨어질 거리(standbyDistance ~ standbyMaxDistance)

        // 프리팹별 인스턴스 풀. Pool(PoolKey 단일 매핑)은 프리팹 수 증가에 맞지 않는다.
        // 적은 무대 위를 자유롭게 움직이므로 대여 시 비활성 root에서 떼어낸다(detachOnRent).
        private PrefabPool pool;

        /// <summary>
        /// 무대의 중심. <b>월드에 고정된 상수다</b> — <c>arenaCenter</c>는 무대 오브젝트를 가리켜야 하며
        /// 플레이어를 가리키면 안 된다.
        ///
        /// <para>예전에는 여기가 플레이어였고, 그래서 배치·스폰·계획이 전부 플레이어를 따라다녔다.
        /// 그 위에 월드 고정점(리시) 개념을 하나만 덧댄 탓에 <b>모델이 둘</b>이었고, 표류 버그가 그 증상이었다.
        /// 무대를 고정하면 이 값이 상수가 되어 그 부류가 원천적으로 사라진다.</para>
        /// </summary>
        private Vector3 Center => arenaCenter != null ? arenaCenter.position : transform.position;

        /// <summary>
        /// 플레이어 위치. 배치·표적 선택·결투 배치가 "플레이어에게서 얼마나 먼가"를 재는 데 쓴다.
        ///
        /// <para><b>⚠ 앵커가 아니라 앵커의 부모(플레이어 루트)다.</b> 앵커의 역할은
        /// 예전에 <b>기준 간격을 정하는 것</b>(지금 기준 간격은 <see cref="DefaultDuelGap"/>)이지 플레이어의 자리가 아니다.
        /// 앵커를 위치로 쓰면 그 자리가 <b>플레이어보다 기준 간격만큼 앞</b>(적 쪽)이라,
        /// <b>현재 간격이 그 값보다 좁아지는 순간 <c>BuildDuelPlan</c>의 <c>toEnemy</c>가 부호를 뒤집어</b>
        /// 목표 자리가 적 <b>반대편</b>에 잡힌다 — 물러나야 할 때 적을 관통해 건너가는 그림이 된다.</para>
        ///
        /// <para>예전에는 결투 간격이 앵커 거리와 같아 간격이 그보다 좁아질 일이 없었고(경계값에 딱 붙어 있었다),
        /// 그래서 증상이 안 났다. <b>거리 커브가 그 전제를 깼다</b> — 임팩트 간격을 0.4m 같은 값으로
        /// 저작하면 매 패턴 그 구간에 들어간다. 정의를 하나로 두면 이 부류가 원천 소멸한다.</para>
        /// </summary>
        private Vector3 PlayerPosition => duelAnchor != null
            ? (duelAnchor.parent != null ? duelAnchor.parent.position : duelAnchor.position)
            : Center;

        // 절두체 평면 6장. 스폰마다 배열을 새로 만들지 않도록 재사용한다.
        private readonly Plane[] frustumScratch = new Plane[6];

        /// <summary>
        /// "이 위치가 화면 안인가"를 판정하는 함수를 만든다. 적의 몸을 대략적인 구로 보고
        /// <b>발밑 한 점이 아니라 부피</b>로 판정한다 — 한 점만 보면 머리가 화면에 걸린 채로 통과한다.
        /// </summary>
        private System.Func<Vector3, bool> BuildVisibilityTest(Camera cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumScratch);
            var size = new Vector3(1.2f, 2f, 1.2f);

            return position => GeometryUtility.TestPlanesAABB(
                frustumScratch, new Bounds(position + Vector3.up, size));
        }

        /// <summary>
        /// 카메라 폴백까지 포함한 시야 판정 함수. 카메라가 없으면 null(= 판정 없음)을 돌려준다.
        /// 기습 후보를 고르는 쪽(<c>DodgeDirector</c>)이 같은 도구를 쓰게 열어 둔다 — 판정을 두 벌로 만들지 않는다.
        /// </summary>
        public System.Func<Vector3, bool> BuildVisibilityTest()
        {
            var cam = viewCamera != null ? viewCamera : Camera.main;
            return cam != null ? BuildVisibilityTest(cam) : null;
        }

        /// <summary>
        /// 패턴 밖 공백에 기습할 <b>노는 적</b> 하나를 고른다. 없으면 null.
        ///
        /// <para>후보는 <b>무대에 선 적 전부</b>다(<c>ring</c>). 예전에는 무리(<c>active</c>/<c>staged</c>)로 갈려 있어
        /// <i>"어느 목록에서 고르는가"</i>를 매번 정해야 했고, 그 때문에 후보가 구조적으로 자주 0이었다
        /// (docs/CombatLegibility). 목록이 하나면 그 질문 자체가 없다.</para>
        ///
        /// <para><b>기습 클립이 없는 적은 여기서 걸러낸다.</b> 무연출 기습은 "회피할 대상이 없는 회피 프롬프트"라
        /// 존재할 수 없다 — 다른 무연출 폴백들과 성질이 다르다.</para>
        ///
        /// <para><b>이동 시간은 보지 않는다.</b> 기습자는 사전 접근으로 이미 붙어 있고, 못 따라온 경우는
        /// 발동 시점의 <see cref="EnemyView.IsIdle"/>가 거른다.</para>
        /// </summary>
        /// <param name="hasAmbushClip">이 적이 쓸 기습 클립이 있는가. 폴백 판단은 호출자가 안다.</param>
        /// <param name="canReach">
        /// 추가 자격(선택). "먼가"가 아니라 <b>"제때 닿는가"</b>를 호출자가 직접 묻는다. null이면 검사하지 않는다.
        /// </param>
        public EnemyView PickIdleAmbusher(System.Func<Vector3, bool> isVisible, System.Func<EnemyView, bool> hasAmbushClip,
            System.Func<EnemyView, bool> canReach = null)
        {
            candidateScratch.Clear();

#if UNITY_EDITOR
            int rejectedOpponent = 0, rejectedBusy = 0, rejectedOffscreen = 0, rejectedNoClip = 0, rejectedTooFar = 0;
#endif

            CollectAmbushCandidates(ring, isVisible, hasAmbushClip, canReach
#if UNITY_EDITOR
                , ref rejectedOpponent, ref rejectedBusy, ref rejectedOffscreen, ref rejectedNoClip, ref rejectedTooFar
#endif
                );

#if UNITY_EDITOR
            // ⚠ 진단 전용. "후보 없음"이 왜 나오는지는 <b>탈락 내역이 없으면 추측이 된다</b> —
            // 무대가 비어서인지, 전부 이동 중이라서인지, 화면 밖이라서인지 로그로는 구분이 안 된다.
            // 매 프레임이 아니라 결투 계획·공백 접수에서만 불리므로 문자열 보간을 허용한다.
            LastAmbusherPick =
                $"무대 {ring.Count} → 후보 {candidateScratch.Count}" +
                $" (상대 {rejectedOpponent} · 바쁨 {rejectedBusy} · 화면밖 {rejectedOffscreen} · 클립없음 {rejectedNoClip} · 못닿음 {rejectedTooFar})";
#endif

            if (candidateScratch.Count == 0) return null;

            return candidateScratch[UnityEngine.Random.Range(0, candidateScratch.Count)];
        }

        /// <summary>기습 후보를 추려 <c>candidateScratch</c>에 담는다.</summary>
        private void CollectAmbushCandidates(List<EnemyView> source,
            System.Func<Vector3, bool> isVisible, System.Func<EnemyView, bool> hasAmbushClip, System.Func<EnemyView, bool> canReach
#if UNITY_EDITOR
            , ref int rejectedOpponent, ref int rejectedBusy, ref int rejectedOffscreen, ref int rejectedNoClip, ref int rejectedTooFar
#endif
            )
        {
            foreach (var view in source)
            {
                if (view == null) continue;
#if UNITY_EDITOR
                if (IsEngaged(view)) { rejectedOpponent++; continue; }
                // 다음 상대 후보는 기습하러 떠나면 기다린 의미가 없다(docs/SpreadAndStandby).
                if (!view.IsIdle || view == standbyOpponent) { rejectedBusy++; continue; }
                if (isVisible != null && !isVisible(view.transform.position)) { rejectedOffscreen++; continue; }
                if (hasAmbushClip != null && !hasAmbushClip(view)) { rejectedNoClip++; continue; }
                if (canReach != null && !canReach(view)) { rejectedTooFar++; continue; }
#else
                if (IsEngaged(view)) continue;
                if (!view.IsIdle || view == standbyOpponent) continue;
                if (isVisible != null && !isVisible(view.transform.position)) continue;
                if (hasAmbushClip != null && !hasAmbushClip(view)) continue;
                if (canReach != null && !canReach(view)) continue;
#endif

                candidateScratch.Add(view);
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// 마지막 <see cref="PickIdleAmbusher"/> 호출의 탈락 내역(에디터 진단 전용).
        /// <c>DodgeDirector</c>의 "후보 없음" 로그가 이걸 덧붙여 찍는다.
        /// </summary>
        public string LastAmbusherPick { get; private set; }
#endif

        /// <summary>
        /// 기습이 끝난 적을 놓아준다 — <b>제자리에 남아 배회로 돌아간다</b>. 성패로 가르지 않는다.
        ///
        /// <para><b>⚠ 물러나지 않는다</b>. 후퇴는 *"베이려다 피했다"*의 후속 동작이라 기습에는 붙지 않는다 —
        /// 무리에서 하나가 튀어나와 찌르고, 그 자리에서 다시 섞이는 것이 이 사건의 전부다.
        /// 그래서 무대 계산(<c>PickRetreatTarget</c>)도 이 경로에는 없다.</para>
        ///
        /// <para><b>돌려보낼 집결지가 없다</b>(docs/CombatLegibility) — 적은 무리가 아니라 무대에 흩어져 있고,
        /// 놓아주는 즉시 <see cref="TickWander"/>가 다음 프레임에 궤도 슬롯을 다시 준다.</para>
        /// </summary>
        public void ReleaseAmbusher(EnemyView view)
        {
            if (view == null) return;

            view.ReleaseAction();
        }

        private Vector3 ViewForward
        {
            get
            {
                var cam = viewCamera != null ? viewCamera : Camera.main;
                return cam != null ? cam.transform.forward : Vector3.forward;
            }
        }

        void Awake()
        {
            EnsurePool();
        }

        /// <summary>
        /// 적 풀을 만든다. <b>Awake가 아니라 사용 시점에도 부른다</b> —
        /// 플레이 도중 리컴파일되면 직렬화 대상이 아닌 <c>pool</c>만 null이 된 채 오브젝트가 살아남고
        /// <c>Awake</c>는 다시 돌지 않는다. 그 상태에서는 <see cref="PrepareStage"/>가 NullReference로 죽고,
        /// 그 프리웜을 기다리던 <c>ChartPlayer</c>의 재생 코루틴이 통째로 끊겨 <b>곡이 시작되지 않는다</b>.
        /// </summary>
        private void EnsurePool()
        {
            if (pool != null) return;

            var rootGo = new GameObject("[EnemyPool]");
            rootGo.transform.SetParent(transform, false);
            rootGo.SetActive(false);
            pool = new PrefabPool(rootGo.transform, detachOnRent: true);
        }

        void OnEnable()
        {
            if (handler == null) return;
            handler.OnPatternQueued += HandlePatternQueued;
            handler.OnPatternComplete += HandlePatternComplete;
            handler.OnMashHit += HandleMashHit;
            handler.OnExchangeCue += HandleExchangeCue;
            handler.OnNodeJudged += HandleNodeJudged;
            handler.OnJudgeTargetFirstMiss += HandleFirstMiss;
            handler.OnAllPatternsCleared += HandleAllCleared;
            handler.OnKeySlash += HandleKeySlash;
            handler.OnComboNodeCue += HandleKeySlash;   // 예정 시작 — 변주의 적 클립만(docs/ComboAlwaysPlay D6)
        }

        void OnDisable()
        {
            if (handler == null) return;
            handler.OnPatternQueued -= HandlePatternQueued;
            handler.OnPatternComplete -= HandlePatternComplete;
            handler.OnMashHit -= HandleMashHit;
            handler.OnExchangeCue -= HandleExchangeCue;
            handler.OnNodeJudged -= HandleNodeJudged;
            handler.OnJudgeTargetFirstMiss -= HandleFirstMiss;
            handler.OnAllPatternsCleared -= HandleAllCleared;
            handler.OnKeySlash -= HandleKeySlash;
            handler.OnComboNodeCue -= HandleKeySlash;
        }

        // ── 프리웜 / 로스터 ──────────────────────────────────────────────────────

        /// <summary>
        /// 이 무대가 <b>평생 스폰할 적의 총수</b>. 음수(기본)면 무제한.
        ///
        /// <para>인원은 이제 <see cref="PrepareStage"/>가 채보에서 받아 정하므로 이 예산은
        /// <b>마름 방지 보충</b>(<see cref="TakeNearestTarget"/>)까지 포함한 상한이다.</para>
        ///
        /// <para><b>⚠ 새 분기를 만들지 않는다.</b> 예산이 떨어지면 <see cref="SpawnAt"/>이 <c>null</c>을 돌려주고,
        /// 호출부는 이미 그것을 다룰 줄 안다.</para>
        /// </summary>
        public void SetSpawnBudget(int value) => spawnBudget = value;

        /// <summary>
        /// 적 프리팹·절단 세트·셰이더만 미리 데운다. <b>적을 세우지는 않는다.</b>
        ///
        /// <para>등장이 늦어져야 하는 연출(튜토리얼: 미오가 도착하는 순간에 허물이 나온다)에서
        /// <see cref="PrepareStage"/>를 늦추면 <b>프리웜까지 같이 늦어져</b> 그 히치가 판정 직전에 온다(§5).
        /// 데우는 일만 앞으로 떼어 내는 것이 이 메서드의 전부이고, 뒤에 오는 <see cref="PrepareStage"/>는
        /// 이미 데워진 것을 두 번 데우지 않는다.</para>
        /// </summary>
        public void PrewarmStage() => Prewarm();

        private bool prewarmed;

        // 음수면 무제한. SpawnAt이 하나 태울 때마다 하나씩 깎는다.
        private int spawnBudget = -1;

        /// <summary>
        /// 곡 시작 전에 <b>이 무대의 적을 전원</b> 세운다. <b>곡 도중에는 Instantiate가 한 번도 일어나지 않아야 한다</b> —
        /// 스키닝 메쉬 생성 한 프레임이 히치가 되고, 그게 곧 판정 손실이다.
        /// <c>ChartPlayer</c>가 카운트다운 구간에서 호출한다.
        ///
        /// <para><b>인원의 축이 둘이다</b>(docs/CombatLegibility) — <b>총원</b>은 채보가 정하고
        /// (<c>killOnSuccess</c> 엔트리의 처치 수 합) <b>동시 인원</b>은 씬이 정한다(<see cref="maxAliveEnemies"/>).
        /// 총원을 다 태우면 보충이 멈춰 인원이 0까지 마르고, <b>마지막 엔트리에서 무대가 정확히 빈다</b>.</para>
        /// </summary>
        /// <param name="count">이 무대의 <b>총원</b>. 0 이하면 <see cref="DebugRosterCount"/>(채보 없는 디버그 경로).</param>
        /// <param name="maxEngaged">
        /// 한 패턴이 <b>최대 몇을 상대하는가</b>. 동시 인원 상한의 하한을 잡는 데만 쓴다.
        ///
        /// <para><b>⚠ 이 값을 여기서 정의하지 않는다</b> — 소유자는 <c>Pattern</c>이고(docs/CombatLegibility)
        /// 디렉터는 받기만 한다. 두 곳이 정의하면 어긋난 조합이 조용히 만들어진다.
        /// 지금은 전 패턴이 하나만 상대하므로 호출부가 1을 넘긴다.</para>
        /// </param>
        public void PrepareStage(int count = 0, int maxEngaged = 1, bool deferEntrance = false, int eliteCount = 0)
        {
            Prewarm();
            chainAllMatched = true;

            stageRosterCount = count > 0 ? count : DebugRosterCount;
            spawnedTotal = 0;
            entranceOpen = false;
            homes.Clear();
            standbyOpponent = null;

            effectiveMaxAlive = ResolveMaxAlive(Mathf.Max(maxEngaged, 1));
            WarnPoolCapacity();

            // 정예는 곡 시작 전에 전부 세운다(채보의 정예 사슬 수). 동시 인원 상한은 그만큼 넓힌다 — 일반 적 자리를 뺏지 않게.
            int elites = eliteDefinition != null && eliteDefinition.IsUsable ? Mathf.Max(eliteCount, 0) : 0;
            effectiveMaxAlive += elites;
            for (int i = 0; i < elites; i++) SpawnElite(i * Mathf.Max(spawnStagger, 0f), warpOnPrepareStage);

            // 자리는 무대 원 전체에 흩어진다(곧 TickWander가 고른 자리로 다시 나눈다).
            // 등장은 한 명씩 시차를 둔다(동시에 나타나면 팝인이 티 난다).
            //
            // ⚠ 총원이 아니라 동시 인원만큼만 세운다. 나머지는 처치마다 하나씩 보충된다(KillOpponent) —
            //   총원을 그대로 세우면 30명짜리 채보가 곡 시작에 30명을 한꺼번에 세운다.
            // 미루는 경로에서는 <b>교전에 필요한 최소</b>만 세운다 — 나머지는 곡 시작 후 순차로 나온다.
            // ⚠ 전원을 미루면 첫 패턴의 상대가 없다: TakeNearestTarget가 등장 중인 적(SpawnWarping)을
            //   일부러 거르므로(§11-11) 후보가 0이 되고 마름 가드가 상시 발동한다 — 그 가드는
            //   "채보와 런타임이 어긋났다"는 뜻이라 정상 경로가 되면 안 된다.
            int opening = deferEntrance ? Mathf.Max(maxEngaged, 1) : effectiveMaxAlive;
            int first = Mathf.Min(stageRosterCount, opening);
            for (int i = ring.Count; i < first; i++)
            {
                if (SpawnIntoStage(i * Mathf.Max(spawnStagger, 0f), warpOnPrepareStage) == null)
                    break; // 풀이 말랐거나 예산이 떨어졌다
            }

            ReleaseCurrentOpponent();
        }

        // 저작된 자리에 선 적(PlaceAtSpots). 배회가 이 자리를 흩지 않고 그대로 준다.
        private readonly Dictionary<EnemyView, Vector3> pinnedHomes = new Dictionary<EnemyView, Vector3>();

        /// <summary>
        /// <see cref="PrepareStage"/>의 <b>저작 자리</b> 판 — 무대 원 둘레 무작위 자리 대신 씬에 놓인 자리마다
        /// 풀에서 꺼낸 적을 <b>그 자리 · 그 방향에 바로</b> 세운다(걸어 들어오기 · 균열 등장 없음). 총원 = 자리 수라 보충은 없다.
        /// 쉬는 동안에도 그 자리에 선다(<see cref="pinnedHomes"/> — 배회의 고른 자리 대신). 처치 · 시체 · 회수는 기존 경로 그대로다.
        /// docs/TutorialScenario H-0.
        /// </summary>
        public void PlaceAtSpots(IReadOnlyList<Transform> spots, int maxEngaged = 1)
        {
            Prewarm();
            chainAllMatched = true;

            stageRosterCount = spots.Count;
            spawnedTotal = 0;
            entranceOpen = false;
            homes.Clear();
            pinnedHomes.Clear();
            standbyOpponent = null;

            effectiveMaxAlive = Mathf.Max(ResolveMaxAlive(Mathf.Max(maxEngaged, 1)), spots.Count);
            WarnPoolCapacity();

            foreach (var spot in spots)
            {
                if (spot == null || spawnBudget == 0) continue;

                var definition = PickDefinition();
                if (definition == null) break;

                var go = pool.Rent(definition.Prefab, definition.MaxPoolSize);
                if (go == null) break;

                var view = go.GetComponent<EnemyView>();
                if (view == null) view = go.AddComponent<EnemyView>();

                Vector3 slot = spot.position;
                view.Setup(definition, EnemyRing.DirectionToAngle(slot - Center), slot, slot, 0.01f, PlayerPosition);
                view.transform.rotation = Quaternion.Euler(0f, spot.eulerAngles.y, 0f);
                view.SetGazeTarget(duelAnchor != null ? duelAnchor : transform);
                view.ApplyBackgroundBudget(true);

                ring.Add(view);
                pinnedHomes[view] = slot;
                spawnedTotal++;
                if (spawnBudget > 0) spawnBudget--;
            }

            ReleaseCurrentOpponent();
        }

        /// <summary>
        /// 실제 동시 인원 상한. <b>씬 값을 끌어올리기만 한다</b> — 크게 적은 쪽의 의도는 존중되고,
        /// 작게 적혀 있으면 전투가 성립하도록 필요한 만큼만 올린다.
        ///
        /// <para><b>왜 필요한가</b>: 상한이 교전 인원을 모른 채 정해지면 교전을 다 채우고 나서
        /// <b>다음 상대 후보(<see cref="standbyOpponent"/>)가 설 사람이 없다</b>.</para>
        /// </summary>
        private int ResolveMaxAlive(int maxEngaged)
        {
            int needed = maxEngaged + 1;
            if (needed <= maxAliveEnemies) return maxAliveEnemies;

            // 저작자가 적은 값과 실제로 서는 수가 다르면 그 이유를 화면 밖에서 알 수 있어야 한다.
            Debug.LogWarning(
                $"[EnemyDirector] maxAliveEnemies({maxAliveEnemies})가 교전 {maxEngaged} + 다음 상대 후보 1보다 작아 " +
                $"{needed}로 올립니다(docs/SpreadAndStandby).", this);

            return needed;
        }

        /// <summary>
        /// 풀 상한이 동시 인원을 담는지 본다. <b>못 담으면 곡 도중 <c>Instantiate</c>가 나고 그 히치가 곧 판정 손실이다</b>.
        /// 에셋이 소유한 값이라 코드가 올릴 수 없어 경고만 찍는다.
        /// </summary>
        private void WarnPoolCapacity()
        {
            if (rosterPool == null) return;

            foreach (var definition in rosterPool)
            {
                if (definition == null || !definition.IsUsable) continue;
                if (definition.MaxPoolSize >= effectiveMaxAlive) continue;

                Debug.LogWarning(
                    $"[EnemyDirector] '{definition.name}'의 MaxPoolSize({definition.MaxPoolSize})가 " +
                    $"동시 인원 {effectiveMaxAlive}보다 작습니다 - 곡 도중 Instantiate가 날 수 있습니다.", this);
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// 채보 없이 적을 세운다. <b>디버그 투입 전에 한 번 눌러야 한다</b> —
        /// 정상 재생에서는 <c>ChartPlayer</c>가 카운트다운에서 <see cref="PrepareStage"/>를 부르지만,
        /// <c>Debug: Set Test Pattern</c> 경로에는 그게 없어 링이 빈 채로 패턴만 들어온다
        /// (그러면 <c>currentOpponent</c>가 null이라 적 연출이 통째로 무연출이 된다).
        /// </summary>
        [ContextMenu("Debug: Prepare Stage")]
        private void DebugPrepareStage()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[EnemyDirector] 플레이 중에만 무대를 세울 수 있습니다.", this);
                return;
            }

            PrepareStage();
            Debug.Log($"[EnemyDirector] 무대 준비 완료 — 링 {ring.Count}명, 상대 " +
                      $"{(currentOpponent != null ? currentOpponent.name : "(없음)")}.", this);
        }
#endif

        /// <summary>
        /// 로스터를 훑어 적 프리팹과 그 절단 세트를 미리 채운다.
        /// <b>세트는 적 종류가 소유하므로 로스터만 보면 전부 걸린다</b> — 채보를 훑을 필요가 없다.
        /// </summary>
        private void Prewarm()
        {
            EnsurePool();
            if (rosterPool == null) return;

            // ⚠ PrefabPool.Prewarm은 멱등이 아니다 - 두 번 부르면 인스턴스를 또 만들고 상한을 넘은 만큼
            // 파기한다(= 피하려던 히치를 그대로 낸다). 무대는 한 번만 데운다.
            if (prewarmed) return;
            prewarmed = true;

            var seen = new HashSet<SliceSet>();

            pool.Prewarm(bleedPrefab, bleedPoolSize, bleedPoolSize);

            // ⚠ 셰이더 변형 컴파일이 곡 도중에 일어나면 그 히치가 그대로 판정 손실이다(§5).
            // 적 프리팹 프리웜은 그리지 않으므로 이 셰이더를 데우지 못한다 — 여기서 따로 한 번 데운다.
            if (spawnWarpMaterial != null && spawnWarpMaterial.shader != null)
            {
                UnityEngine.Experimental.Rendering.ShaderWarmup.WarmupShader(
                    spawnWarpMaterial.shader, new UnityEngine.Experimental.Rendering.ShaderWarmupSetup());
            }

            var definitions = new List<EnemyDefinition>(rosterPool);
            if (eliteDefinition != null && !definitions.Contains(eliteDefinition)) definitions.Add(eliteDefinition);

            foreach (var definition in definitions)
            {
                if (definition == null || !definition.IsUsable) continue;

                pool.Prewarm(definition.Prefab, definition.InitialPoolSize, definition.MaxPoolSize);

                // ⚠ 배열 전체를 돈다. 하나만 프리웜하면 나머지 각도가 뽑힐 때 곡 도중 Instantiate가 나고,
                // 그 히치는 그대로 판정 손실이다(countdownDuration 프리웜의 존재 이유).
                PrewarmSet(definition.DeathSliceSet, seen);

                var sets = definition.DeathSliceSets;
                if (sets == null) continue;

                foreach (var set in sets)
                    PrewarmSet(set, seen);
            }
        }

        /// <summary>세트 하나를 프리웜한다. 여러 패턴이 같은 세트를 공유하므로 중복 제거가 핵심이다.</summary>
        private void PrewarmSet(SliceSet set, HashSet<SliceSet> seen)
        {
            if (set == null || !set.IsUsable || !seen.Add(set)) return;

            // 스킨드 세트의 산출물은 시체 프리팹 하나다(조각 배열이 아니라).
            if (set.Skinned)
            {
                pool.Prewarm(set.CorpsePrefab, set.InitialPoolSize, set.MaxPoolSize);
                return;
            }

            foreach (var prefab in set.PiecePrefabs)
            {
                if (prefab == null) continue;
                pool.Prewarm(prefab, set.InitialPoolSize, set.MaxPoolSize);
            }
        }

        /// <summary>
        /// 무대에 적 하나를 세운다. 자리는 무대 원 안에서 <b>플레이어 시야 밖</b>을 골라 잡고,
        /// 실제 등장(균열에서 늘어나 나오거나, 화면 밖에서 걸어 들어오거나)은 <see cref="SpawnAt"/>이 맡는다.
        ///
        /// <para>시야 판정은 각도 근사가 아니라 <b>실제 절두체</b>다. 무대가 월드에 고정되면
        /// 적도 플레이어도 원 안 어디에나 있어서 "카메라 yaw와의 각차"로는 화면 안인지 알 수 없다.</para>
        /// </summary>
        private EnemyView SpawnIntoStage(float delay = 0f, bool allowWarp = true)
        {
            positionScratch.Clear();
            foreach (var e in ring) positionScratch.Add(e.transform.position);
            if (currentOpponent != null) positionScratch.Add(currentOpponent.transform.position);

            var cam = viewCamera != null ? viewCamera : Camera.main;
            System.Func<Vector3, bool> isVisible = cam != null ? BuildVisibilityTest(cam) : null;
            Vector3 viewPosition = cam != null ? cam.transform.position : Center;

            Vector3 stagePos = EnemyRing.PickStagePosition(
                positionScratch, Center, stageRadius,
                PlayerPosition, viewPosition, ViewForward,
                minSpacing, minPlayerDistance,
                isVisible, () => UnityEngine.Random.value, spawnCandidateCount);

            return SpawnAt(stagePos, isVisible, viewPosition, delay, allowWarp);
        }


        /// <summary>
        /// 적 하나를 <paramref name="slot"/>에 세운다. 화면에 걸리면 가장 가까운 화면 밖 지점에서 걸어 들어온다.
        ///
        /// <para><b>등장 연출은 여기 하나로 격리돼 있다.</b> 후속 파티클 등장은 이 메서드만 갈아끼우면 되고,
        /// 그때는 오프셋도 절두체 판정도 통째로 필요 없어진다(자리에 바로 나타나면 되므로).</para>
        /// </summary>
        private EnemyView SpawnAt(Vector3 slot, System.Func<Vector3, bool> isVisible, Vector3 viewPosition, float delay, bool allowWarp)
        {
            // 예산이 떨어지면 더 태우지 않는다(음수 = 무제한). 호출부는 이미 null을 다룰 줄 안다.
            if (spawnBudget == 0) return null;

            var definition = spawnDefinitionOverride != null ? spawnDefinitionOverride : PickDefinition();
            if (definition == null) return null;

            // ⚠ 균열 경로에서는 절두체 판정을 쓰지 않는다. 화면 밖 스폰은 팝인을 숨기는 장치였고,
            // 이 연출은 반대로 <b>보이는 것이 목적</b>이라 그 근거가 반전된다(docs/EnemySpawnWarp).
            Transform rift = allowWarp && spawnWarpMaterial != null ? NearestRift(slot) : null;

            Vector3 from;
            float duration;

            if (rift != null)
            {
                from = rift.position;
                duration = spawnWarpDuration;
            }
            else
            {
                from = EnemyRing.PickSpawnNearCluster(
                    slot, Center, stageRadius, PlayerPosition, minPlayerDistance,
                    viewPosition, ViewForward, isVisible, spawnMaxOffset);

                // 오프셋이 0이면(자리가 이미 화면 밖) 이동 없이 그 자리에 선다 — 정상 경로다.
                float travel = Vector3.Distance(from, slot);
                duration = travel <= 0.01f ? 0.01f : travel / Mathf.Max(spawnMoveSpeed, 0.1f);
            }

            var go = pool.Rent(definition.Prefab, definition.MaxPoolSize);
            if (go == null) return null;

            var view = go.GetComponent<EnemyView>();
            if (view == null) view = go.AddComponent<EnemyView>();

            float enterDuration = duration + Mathf.Max(delay, 0f);
            float angle = EnemyRing.DirectionToAngle(slot - Center);
            view.Setup(definition, angle, slot, from, enterDuration, PlayerPosition);

            // 늘어남은 <b>도착 시각</b>에 정규화된다 — Setup이 잡은 이동 구간과 같은 끝을 본다.
            if (rift != null)
                view.BeginSpawnWarp(rift.position, slot, Time.time + enterDuration,
                    spawnSnapDuration, spawnRestoreDuration, spawnSphereRadius, spawnWarpMaterial);

            view.SetGazeTarget(duelAnchor != null ? duelAnchor : transform);
            view.ApplyBackgroundBudget(true);
            ring.Add(view);
            spawnedTotal++;   // 총원 초과 보충을 막는 유일한 근거(KillOpponent)
            if (spawnBudget > 0) spawnBudget--;
            return view;
        }

        /// <summary>
        /// 그 자리에서 <b>가장 가까운</b> 균열. 배선이 없거나 전부 꺼져 있으면 null이고,
        /// 그러면 호출부가 예전 경로로 돌아간다.
        ///
        /// <para>꺼진 균열을 빼는 것이 규칙과 맞물린다 — <c>Encounter</c>가 상태에 따라
        /// <c>SetActive</c>로 일렁임을 끄므로(CLAUDE.md 9), 조용한 균열에서는 적도 안 나온다.</para>
        /// </summary>
        private Transform NearestRift(Vector3 slot)
        {
            if (riftPoints == null) return null;

            Transform best = null;
            float bestSqr = float.MaxValue;

            foreach (var rift in riftPoints)
            {
                if (rift == null || !rift.gameObject.activeInHierarchy) continue;

                float sqr = (rift.position - slot).sqrMagnitude;
                if (sqr >= bestSqr) continue;

                bestSqr = sqr;
                best = rift;
            }

            return best;
        }

        // ── 배회 (docs/EnemyIdleWander) ───────────────────────────────────────

        private float orbitPhase;
        private float orbitDirection = 1f;
        private float orbitReverseAt;

        // 개체별 각도 지터. 인스턴스ID로 뽑아 대여 동안 고정된다 — 매 프레임 랜덤이면 떨린다.
        private static float JitterOf(EnemyView view, float amount) =>
            amount <= 0f ? 0f : (Mathf.Abs(view.GetInstanceID() * 0.6180339887f % 1f) - 0.5f) * 2f * amount;

        /// <summary>
        /// 교전 중이 아닌 적들을 <b>무대 전체에 고르게</b> 세우고(<see cref="homes"/>), 자기 자리 주위를 작게 돌게 한다.
        /// <b>다음 상대 후보</b>(<see cref="standbyOpponent"/>)만 예외로 대기 자리로 간다(docs/SpreadAndStandby).
        /// 교전 중인 적은 여기서 빠진다(위치의 주인이 결투 계획·거리 커브다).
        ///
        /// <para><b>플레이어를 기준으로 삼지 않는다.</b> 예전에는 플레이어 둘레 두 겹(대기·후방) 궤도라
        /// 플레이어가 달리면 적 전체가 우르르 따라오고 무대 반대편이 비었다.</para>
        /// </summary>
        private void TickWander()
        {
            if (!wanderEnabled) return;

            // 한 방향으로만 돌면 회전목마다. 주기적으로 뒤집는다.
            if (Time.time >= orbitReverseAt)
            {
                orbitDirection = -orbitDirection;
                orbitReverseAt = Time.time + UnityEngine.Random.Range(
                    Mathf.Min(orbitReverseInterval.x, orbitReverseInterval.y),
                    Mathf.Max(orbitReverseInterval.x, orbitReverseInterval.y));
            }

            orbitPhase += orbitSpeed * orbitDirection * Time.deltaTime;

            // 기습자로 뽑혔거나 교전에 들었으면 더는 후보가 아니다 — 다음 BindReservation이 새로 뽑는다.
            if (standbyOpponent != null && !IsStandbyCandidate(standbyOpponent)) standbyOpponent = null;

            spreadScratch.Clear();

            foreach (var view in ring)
            {
                if (view == null) continue;

                // 교전 중인 적은 배회하지 않는다. 나머지 금지 조건은 EnemyView가 스스로 거른다.
                if (IsEngaged(view)) { view.StopWander(); continue; }
                if (view == standbyOpponent) continue;

                spreadScratch.Add(view);
            }

            if (!HomesMatch(spreadScratch)) RebuildHomes(spreadScratch);

            foreach (var view in spreadScratch)
            {
                // 자리 주위 작은 원. 개체마다 위상을 달리해 같이 도는 것처럼 안 보이게 한다. 저작 자리면 그 자리에 선다.
                Vector3 target = pinnedHomes.ContainsKey(view)
                    ? homes[view]
                    : EnemyRing.AngleToPosition(homes[view], orbitPhase + JitterOf(view, 180f), homeDriftRadius);
                target.y = view.transform.position.y;

                // 지나가는 플레이어의 통로 안이면 비켜 선다 — 안 그러면 이격(TickSeparation)과 매 프레임 싸워 떤다.
                target = KeepOutOfDuelLane(target);

                view.SetWander(target, WanderSpeedFor(view, target));
            }

            if (standbyOpponent != null)
            {
                Vector3 spot = StandbySpot(standbyOpponent);
                standbyOpponent.SetWander(spot, WanderSpeedFor(standbyOpponent, spot));
            }
        }

        /// <summary>자리 배정이 지금 인원과 같은가. 같으면 다시 짜지 않는다.</summary>
        private bool HomesMatch(List<EnemyView> members)
        {
            if (homes.Count != members.Count) return false;

            foreach (var view in members)
            {
                if (!homes.ContainsKey(view)) return false;
            }

            return true;
        }

        /// <summary>
        /// 인원에 맞춰 고른 자리를 새로 만들고 <b>가까운 짝부터</b> 나눠 준다(탐욕 매칭).
        /// 적들은 대개 예전 자리 근처에 있으므로 인원이 하나 바뀌어도 이동이 작다.
        /// </summary>
        // ponytail: 탐욕 매칭 O(N³) — 동시 인원이 10 남짓이고 인원이 바뀔 때만 돈다. 수십 명이면 헝가리안으로.
        private void RebuildHomes(List<EnemyView> members)
        {
            homes.Clear();

            // 저작 자리(PlaceAtSpots)는 고정 — 나머지만 고르게 나눈다.
            int free = 0;
            foreach (var view in members)
            {
                if (pinnedHomes.TryGetValue(view, out var pin)) homes[view] = pin;
                else free++;
            }

            EnemyRing.SpreadSlots(free, Center, Mathf.Max(stageRadius - homeEdgeMargin, 0f), slotScratch);

            for (int n = 0; n < free; n++)
            {
                int bestSlot = -1;
                EnemyView bestView = null;
                float bestSqr = float.MaxValue;

                for (int s = 0; s < slotScratch.Count; s++)
                {
                    if (float.IsNaN(slotScratch[s].x)) continue;   // 이미 배정됨

                    foreach (var view in members)
                    {
                        if (homes.ContainsKey(view)) continue;

                        float sqr = Vector3.ProjectOnPlane(slotScratch[s] - view.transform.position, Vector3.up).sqrMagnitude;
                        if (sqr >= bestSqr) continue;

                        bestSqr = sqr;
                        bestSlot = s;
                        bestView = view;
                    }
                }

                if (bestView == null) break;

                homes[bestView] = slotScratch[bestSlot];
                slotScratch[bestSlot] = new Vector3(float.NaN, 0f, 0f);
            }
        }

        /// <summary>
        /// 다음 상대 후보가 될 수 있는가. 무대에 있고, 교전·기습 예약·등장 연출 중이 아니어야 한다
        /// (<see cref="TakeNearestTarget"/>의 후보 필터와 같은 술어).
        /// </summary>
        private bool IsStandbyCandidate(EnemyView view) =>
            view != null && ring.Contains(view) && !IsEngaged(view) && !view.HasPendingAction && !view.SpawnWarping
            && !IsElite(view);   // 후보는 일반 적 — 정예는 정예 사슬이 배정될 때 따로 고른다

        /// <summary>
        /// 이번 패턴의 계획으로 <b>다음 상대 후보</b>를 정한다 — 이 패턴이 끝날 플레이어 자리에 가장 가까운 적.
        ///
        /// <para><b>끝 자리</b> = 적 자리 − 축 × 거리 커브의 끝 값. 커브가 음수로 끝나면(관통) 적 뒤편이고,
        /// 커브가 없으면 도착 자리 그대로다(§11-9 — 새 계산 없음).</para>
        ///
        /// <para><b>대기 거리는 지금 패턴의 이동 창으로 정한다</b> — 다음 패턴은 아직 큐에 없어 창을 모른다.
        /// 리듬이 국소적으로 비슷하다는 가정이고, 틀려도 <see cref="standbyMaxDistance"/>가 오차를 묶는다.
        /// 짧게라도 달리게 하는 것이 목적이다(창이 길면 바로 옆에 서 있어 플레이어가 오래 선다).</para>
        /// </summary>
        // 커브의 '끝 값'을 묻는 시각. AnimationCurve는 마지막 키 뒤를 끝 값으로 홀드한다(§11-9).
        private const float CurveEndTime = 1000f;

        private void AssignStandby(Reservation r, DuelPlan plan, float window)
        {
            // 탐색 교전은 다음 상대를 탐색 쪽이 정한다(대기열) — 후보를 따로 끌어오지 않는다.
            if (exploreMode) return;

            standbyEnd = plan.EnemyPosition - plan.Axis * DuelDistanceOf(r.template, CurveEndTime, r.nodeEndRel);
            standbyEnd.y = Center.y;
            standbyLaneA = plan.PlayerPosition;
            standbyLaneB = plan.EnemyPosition;

            float gap = defaultDuelGap;
            float lo = standbyDistance;
            float hi = Mathf.Max(standbyMaxDistance, lo);
            standbyRange = Mathf.Clamp(cruiseSpeed * Mathf.Max(window, 0f) + gap, lo, hi);

            candidateScratch.Clear();
            positionScratch.Clear();

            foreach (var e in ring)
            {
                if (!IsStandbyCandidate(e)) continue;

                candidateScratch.Add(e);
                positionScratch.Add(e.transform.position);
            }

            int index = EnemyRing.PickTargetByDistance(positionScratch, standbyEnd, 0f);
            standbyOpponent = index >= 0 ? candidateScratch[index] : null;
        }

        /// <summary>
        /// 후보가 설 자리 — 끝 자리에서 <b>후보가 원래 있던 쪽으로</b> <see cref="standbyRange"/>만큼.
        /// 그쪽에서 걸어오므로 이동이 가장 짧고, 다가오는 동안 방향이 안 바뀐다.
        /// 계획된 통로(지금 교전)를 비키고 무대 안으로 자른다.
        /// </summary>
        private Vector3 StandbySpot(EnemyView view)
        {
            Vector3 dir = Vector3.ProjectOnPlane(view.transform.position - standbyEnd, Vector3.up);

            // 끝 자리 바로 위에 서 있다 — 축의 옆으로 뺀다(지금 상대 쪽을 피한다).
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.Cross(Vector3.up, duelAxis);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.right;

            Vector3 spot = standbyEnd + dir.normalized * standbyRange;

            if (separationRadius > 0f)
            {
                spot += EnemyRing.SeparationPush(spot, standbyEnd, standbyLaneB, separationRadius);
                spot += EnemyRing.SeparationPush(spot, standbyLaneA, standbyLaneB, separationRadius);
            }

            spot = ClampToStage(spot);
            spot.y = view.transform.position.y;
            return spot;
        }

        /// <summary>
        /// 자리까지 멀수록 빠르다. <b>슬롯은 플레이어를 따라 움직이므로</b>(대시 4.5 m/s, 겹 재배정)
        /// 걷기 속도 하나로는 영영 못 따라잡는다. 비례 추종이라 가까워지면 저절로 느려지고,
        /// <see cref="catchUpStartDistance"/> 안쪽은 예전 속도 그대로다(docs/WanderCatchUp).
        /// </summary>
        private float WanderSpeedFor(EnemyView view, Vector3 slot)
        {
            Vector3 flat = slot - view.transform.position;
            flat.y = 0f;
            float excess = Mathf.Max(flat.magnitude - catchUpStartDistance, 0f);
            return Mathf.Min(wanderSpeed + catchUpGain * excess, Mathf.Max(maxWanderSpeed, wanderSpeed));
        }

        private EnemyDefinition PickDefinition()
        {
            if (rosterPool == null || rosterPool.Length == 0) return null;

            // 사용 가능한 것 중에서만 고른다 — 미배선 슬롯이 섞여 있어도 무연출로 죽지 않는다.
            int start = UnityEngine.Random.Range(0, rosterPool.Length);
            for (int i = 0; i < rosterPool.Length; i++)
            {
                var candidate = rosterPool[(start + i) % rosterPool.Length];
                if (candidate != null && candidate.IsUsable) return candidate;
            }

            return null;
        }

        /// <summary>
        /// 죽은 상대를 놓아준다. <b>다음 상대를 고르지 않는다</b> — 고르는 일은 <see cref="BindReservation"/>이 한다.
        ///
        /// <para>표적을 창(음악이 정한다)으로 고르는데, 창은 배정 시점에서야 알 수 있기 때문이다.
        /// 둘은 <see cref="ResolveReservation"/> 한 호출 안이라 <b>같은 프레임</b>이고, 그래서 옮겨도
        /// <see cref="OnOpponentChanged"/> 발행 타이밍이 실질적으로 바뀌지 않는다.</para>
        /// </summary>
        private void ReleaseCurrentOpponent()
        {
            currentOpponent = null;
            engagedOpponents.Clear();
        }


        // ── 정예 적(docs/KeySlashCombat Step 4-1) ──

        // TakeNearestTarget가 정예를 고를지. 배정 한 번 동안만 켠다(BindReservation).
        private bool wantElite;
        private bool warnedEliteMissing;

        // 스폰이 쓸 정의를 덮는다(정예 세우기). 평소엔 null — PickDefinition이 고른다.
        private EnemyDefinition spawnDefinitionOverride;

        private bool IsElite(EnemyView view) =>
            view != null && eliteDefinition != null && view.Definition == eliteDefinition;

        /// <summary>
        /// 정예를 하나 세운다. <b>총원(<see cref="stageRosterCount"/>)에 세지 않는다</b> — 그 수는 일반 적의 처치 수다.
        /// 정의는 프리웜돼 있어 곡 도중 불려도 <c>Instantiate</c>가 안 난다(§5).
        /// </summary>
        private EnemyView SpawnElite(float delay = 0f, bool allowWarp = true)
        {
            if (eliteDefinition == null || !eliteDefinition.IsUsable) return null;

            spawnDefinitionOverride = eliteDefinition;
            var view = SpawnIntoStage(delay, allowWarp);
            spawnDefinitionOverride = null;

            if (view != null) spawnedTotal--;
            return view;
        }

        /// <summary>
        /// <b>다음 표적은 가장 가까운 적이다</b> — 미리 와서 기다린 후보(<see cref="standbyOpponent"/>)가 있으면 그것.
        /// 플레이어가 패턴 사이에 움직이는 거리를 최소로 둔다(docs/SpreadAndStandby).
        ///
        /// <para><b>⚠ 예전에는 창이 거리를 골랐다</b>(<c>cruiseSpeed × 창</c>에 가장 가까운 적 — 속도감 규칙).
        /// 그 규칙은 폐기됐고, '짧게라도 달린다'는 이제 후보가 기다리는 거리(<see cref="AssignStandby"/>)가 맡는다.</para>
        /// </summary>
        private EnemyView TakeNearestTarget()
        {
            // ⚠ 마름 방지 — 적 수는 채보가 정하므로(PrepareStage) 여기가 빈다는 것은 채보와 런타임이 어긋났다는 뜻이다.
            // 조용히 무연출로 흘리지 않고, 한 명 세워 전투를 이어 가면서 저작자에게 알린다.
            if (ring.Count == 0 && currentOpponent == null && !exploreMode)
            {
                Debug.LogWarning(
                    "[EnemyDirector] 무대에 적이 없는데 처치 패턴이 남아 있습니다 - " +
                    "채보의 killOnSuccess 엔트리 수보다 많이 죽였거나 PrepareStage 인원이 모자랍니다. 한 명 보충합니다.", this);
                SpawnIntoStage();
            }

            // 정예 사슬인데 무대에 정예가 없다 — 정의가 있으면 하나 세운다(프리웜돼 있다), 없으면 일반 적으로 폴백.
            if (wantElite)
            {
                bool hasElite = false;
                foreach (var e in ring) hasElite |= IsElite(e);

                if (!hasElite && SpawnElite() == null && !warnedEliteMissing)
                {
                    warnedEliteMissing = true;
                    Debug.LogWarning("[EnemyDirector] 정예 사슬인데 eliteDefinition이 비었거나 세울 수 없습니다 - 일반 적과 싸웁니다.", this);
                }
            }

            if (ring.Count == 0) return null;

            // 미리 와 있는 후보가 곧 정답이다 — 그러려고 보내 둔 것이다. (후보는 언제나 일반 적이다.)
            if (!wantElite && standbyOpponent != null && IsStandbyCandidate(standbyOpponent))
            {
                var waiting = standbyOpponent;
                standbyOpponent = null;
                ring.Remove(waiting);
                waiting.ApplyBackgroundBudget(false);
                return waiting;
            }

            Vector3 from = PlayerPosition;

            // 후보는 무대에 선 적 전부다(docs/CombatLegibility).
            candidateScratch.Clear();
            positionScratch.Clear();

            foreach (var e in ring)
            {
                // ⚠ 이미 클립을 든 적은 건너뛴다 — 기습자로 예약된 적이 여기서 상대로 뽑히면
                // 그 기습은 Fire()의 BusyReasonBy에서 조용히 취소된다(§11-8: 고르는 곳이 둘인데 서로를 안 봤다).
                // 기습자는 stageDistance(2.5m)에 서 있어 짧은 창에서 오히려 잘 뽑히므로 우연이 아니다.
                // ⚠ BusyReasonBy로 넓게 막으면 안 된다 — 이동 중인 적까지 빠져 표적 선택이 좁아진다(§11-6).
                if (e.HasPendingAction) continue;

                // ⚠ 아직 균열에서 나오는 중인 적은 뽑지 않는다 — 늘어난 몸에 칼이 닿는 그림이 된다.
                // 여기만 따로 막는 이유: 이 필터는 일부러 좁은 술어를 써서 '이동 중'을 안 막는다.
                // 배회·기습·이격은 BusyReasonBy가 같은 사실로 이미 거른다.
                if (e.SpawnWarping) continue;

                // 정예 사슬은 정예만, 일반 사슬은 정예를 빼고 고른다.
                if (eliteDefinition != null && IsElite(e) != wantElite) continue;

                candidateScratch.Add(e);
                positionScratch.Add(e.transform.position);
            }

            // 정예가 아직 균열에서 나오는 중이면 그 정예를 그대로 쓴다 — 일반 적으로 새는 것보다 낫다.
            if (candidateScratch.Count == 0 && wantElite)
            {
                foreach (var e in ring)
                {
                    if (!IsElite(e)) continue;
                    candidateScratch.Add(e);
                    positionScratch.Add(e.transform.position);
                }
            }

            // 전원이 필터에 걸렸다(전부 기습 예약·등장 중) — 그때만 필터를 통째로 푼다.
            // ⚠ 폴백에서는 HasPendingAction도 무시한다. 상대가 없으면 그 패턴에 벨 대상이 아예 없으므로
            // "기습 하나를 지키려다 교전을 통째로 잃는" 거래가 된다 — 진행 중인 기습을 깨는 쪽이 낫다.
            if (candidateScratch.Count == 0)
            {
                foreach (var e in ring)
                {
                    candidateScratch.Add(e);
                    positionScratch.Add(e.transform.position);
                }
            }

            int index = EnemyRing.PickTargetByDistance(positionScratch, from, 0f);
            if (index < 0) return null;

            var picked = candidateScratch[index];
            if (picked == standbyOpponent) standbyOpponent = null;
            ring.Remove(picked);
            picked.ApplyBackgroundBudget(false);
            return picked;
        }

        /// <summary>
        /// 이번 패턴에서 둘이 유지할 간격(m). 커브가 있으면 커브 값(절대 m), 없으면 <see cref="defaultDuelGap"/> + 패턴 보정.
        /// 툴은 <see cref="DefaultDuelGap"/>을 읽어 같은 값으로 프리뷰한다.
        /// </summary>
        private float DuelDistanceOf(Pattern template, float relTime, float[] nodeEndRel)
        {
            // 커브가 없을 때의 기준은 고정 기본 간격이다(docs/PatternStudio A-0) — 커브 값은 절대 m라 기준을 안 쓴다.
            float baseDistance = defaultDuelGap;

            return template != null ? template.DuelGapAt(relTime, baseDistance, nodeEndRel) : baseDistance;
        }

        /// <summary>
        /// 둘이 만나는 배치를 만든다. <b>비율은 <see cref="playerShare"/>가 정한다</b>(0.85 = 8:2 남짓).
        ///
        /// <para>예전에는 0.5 고정이라 둘이 똑같이 절반씩 왔고, 거기에 리시까지 걸려 플레이어 몫이
        /// 1.5m로 잘렸다 — <b>초속 1m, 걷는 것보다 느렸다.</b> 무대가 월드에 고정된 지금은
        /// 리시가 필요 없다(무대 자체가 경계이고 표적이 무대 안이므로 플레이어도 무대 안에 남는다).</para>
        ///
        /// <para><b>적을 완전히 세우지는 않는다.</b> 1로 두면 정지 표적으로 읽힌다 —
        /// 한 걸음이라도 마중 나와야 교전으로 보인다. 그 몫이 창 전체로 늘어져 기어가는 문제는
        /// <c>EnemyView.EarliestArrival</c>이 막는다(빨리 가서 서고 플레이어를 바라본다).</para>
        /// </summary>
        private DuelPlan BuildDuelPlan(EnemyView opponent, Pattern template, float arriveTime, float playerArriveTime,
                                       float departTime, float impactTime, float firstNodeTime, float[] nodeEndRel)
        {
            Vector3 player = PlayerPosition;

            // 배치의 기준 시각. 커브가 있으면 <b>커브가 열리는 시각</b>이다 — 그 시점 값으로 자리를 잡고
            // 그 시각까지 도착해야 이음매가 연속이다. 도착 시각(= 클립 시작/임팩트)으로 재면
            // 접근이 끝난 자리와 커브 첫 키가 달라 커브가 열리는 순간 그 차이만큼 순간이동한다.
            float baseRelTime = template != null && template.HasDuelDistanceCurve
                ? template.DuelCurveStartTime(nodeEndRel)
                : arriveTime - impactTime;

            float distance = DuelDistanceOf(template, baseRelTime, nodeEndRel);

            // 커브가 열리기 전에 도착을 끝낸다. 앞당기는 것은 언제나 안전하다(EarliestArrival과 같은 규율).
            // ⚠ 커브 키가 실제로 오는 시각은 impact + rel이 아니다 — 정지 예산 F만큼 이르다(결정타 이전 시계의 정의).
            if (template != null && template.HasDuelDistanceCurve)
            {
                float curveOpen = playerActionPlayer != null
                    ? playerActionPlayer.CurveRelToWorld(template, impactTime, firstNodeTime, baseRelTime)
                    : impactTime + baseRelTime;
                playerArriveTime = Mathf.Min(playerArriveTime, curveOpen);
            }

            // 마감이 당겨졌으면 출발 상한도 같이 당긴다 — 먼저 잰 출발로는 창이 음수가 될 수 있다.
            departTime = Mathf.Min(departTime, ResolveDepart(playerArriveTime));

            // 상대가 없으면(디버그 경로) 플레이어는 제자리, 적 자리만 앞에 잡아 준다.
            if (opponent == null)
            {
                duelAxisOwner = null;
                float idleArrive = ResolvePlayerArrival(playerArriveTime, 0f, departTime);
                return new DuelPlan(player, player + Vector3.forward * distance, arriveTime,
                                    idleArrive, departTime, LatestDepart(idleArrive),
                                    Vector3.forward, impactTime, template, nodeEndRel);
            }

            // '지금 위치'가 아니라 '갈 곳'으로 잡는다 — 배정 순간 적이 이동 중이면(후퇴 등)
            // transform.position은 곧 떠날 위치다. 후퇴에서는 "둘 다 제자리"로 계산되어 플레이어가 안 붙는다.
            Vector3 toEnemy = Vector3.ProjectOnPlane(opponent.Destination - player, Vector3.up);

            // ⚠ 축은 순간 위치에서 파생시키지 않는다 — 커브가 관통(음수 간격)시켜 놓으면
            // 그 자리에서 잰 toEnemy가 180° 뒤집혀 다음 패턴부터 커브 전체가 거울로 돈다(DuelGap.ResolveAxis).
            Vector3 dir = DuelGap.ResolveAxis(toEnemy, opponent == duelAxisOwner ? duelAxis : Vector3.zero);
            duelAxis = dir;
            duelAxisOwner = opponent;

            Vector3 meet = player + toEnemy * playerShare;
            Vector3 playerTarget = meet - dir * (distance * playerShare);
            // ⚠ 플레이어의 '지금' Y를 쓰면 안 된다 - 노드 높이 커브가 띄운 높이가 계획에 실린다.
            // 그 계획은 교전 자리(EngageSlots.Resolve는 원점 Y를 보존한다)와 기습 자리(DodgeDirector.PlaceAround)로
            // 그대로 흘러가 적들이 같이 떠오른다. 무대 원 안은 평면이라(CLAUDE.md 13) 지면은 Center.y 하나다.
            // 플레이어 본인은 이 값을 안 읽는다 - PlayerCombatMover가 자기 Y로 덮는다(이동은 평면에서만).
            playerTarget.y = Center.y;

            // 도착 마감을 실제 거리로 조인다 — 여기서 한 번 조이면 PlayerCombatMover(이동 배속)와
            // CharacterActionPlayer(convergeUntil)가 같은 값을 읽으므로 둘이 어긋날 수가 없다.
            float travel = Vector3.ProjectOnPlane(playerTarget - player, Vector3.up).magnitude;

            float arrive = ResolvePlayerArrival(playerArriveTime, travel, departTime);
            return new DuelPlan(playerTarget, playerTarget + dir * distance, arriveTime,
                                arrive, departTime, LatestDepart(arrive),
                                dir, impactTime, template, nodeEndRel);
        }

        /// <summary>
        /// 출발의 상한(<see cref="DuelPlan.PlayerLatestDepartTime"/>). 마감 − <see cref="minTravelWindow"/>이되
        /// 직전 결정타의 임팩트 + 히트스톱(<c>EarliestCutTime</c>)보다 이르지 않다 — 그 전에 끊으면 칼이 안 지나갔는데
        /// 몸이 갈라진다. 그 바닥이 마감 가까이 오면 창이 0.1초보다 짧아지는 것을 감수한다.
        /// </summary>
        private float LatestDepart(float deadline)
        {
            // 한 프레임을 더 뺀다 — 출발은 상한 '다음' 프레임에 일어나므로 안 빼면 창이 한 프레임씩 모자란다(QA BUG-3).
            float window = Mathf.Max(minTravelWindow, 0f);
            float latest = deadline - (window > 0f ? window + Time.deltaTime : 0f);
            if (playerActionPlayer != null) latest = Mathf.Max(latest, playerActionPlayer.EarliestCutTime);
            return Mathf.Clamp(latest, Time.time, Mathf.Max(deadline, Time.time));
        }

        /// <summary>
        /// 디렉터가 계획에 쓰는 출발 시각 = 직전 액션 정착, 단 <see cref="LatestDepart"/>를 넘지 않는다.
        /// <c>minTravelWindow</c>가 0이면 예전 식(<c>clamp(정착, 지금, 마감)</c>)과 같다.
        /// </summary>
        private float ResolveDepart(float deadline) => playerActionPlayer != null
            ? Mathf.Clamp(playerActionPlayer.ActionSettleTime, Time.time, LatestDepart(deadline))
            : Time.time;

        /// <summary>
        /// 플레이어가 <b>실제로 도착할 수 있는 가장 이른 시각</b>. <c>EnemyView.EarliestArrival</c>의 플레이어 판이다.
        ///
        /// <para><b>왜 필요한가</b>: <c>PlayerCombatMover</c>는 이동을 마감까지 늘려 쓴다 — 거리가 0.3m든 8m든
        /// 도착은 언제나 마감이다. 그러면 <c>convergeUntil</c>이 그 늦은 시각이 되어
        /// <b>서 있는 구간(= 애니메이션 공백)이 통째로 사라진다</b>(docs/EnemyAmbushDodge 정정 6 A).</para>
        ///
        /// <para>표적 거리가 창에 비례하지 않으므로(가장 가까운 적 — <see cref="TakeNearestTarget"/>)
        /// 이것이 없으면 창이 길수록 오히려 느리게 걷는다.</para>
        ///
        /// <para><b>⚠ <see cref="playerArriveSlack"/>은 상수여야 한다.</b> 창의 비율로 만들면
        /// "창에 반비례하는 속도"가 그대로 되돌아온다.</para>
        /// </summary>
        private float ResolvePlayerArrival(float latest, float distance, float departTime)
        {
            if (cruiseSpeed <= 0f) return latest;

            // ⚠ 기준이 지금이 아니라 <b>출발 시각</b>이다. 지금으로 재면 아직 휘두르는 시간까지 이동 시간으로
            // 세어 도착이 그만큼 이르게 잡히고, 실제 이동 창은 그보다 짧아 cruiseSpeed를 넘어 달린다.
            return Mathf.Min(latest, departTime + distance / cruiseSpeed + Mathf.Max(playerArriveSlack, 0f));
        }

        /// <summary>
        /// 플레이어가 도착할 시각. <b>재접근(같은 상대와 이어 싸움)에서만 앞당긴다.</b>
        ///
        /// <para>주 경로(새 표적)는 <see cref="ResolvePlayerArrival"/>이 <c>cruiseSpeed</c>로 도착을 앞당긴다.
        /// 재접근은 그 규율을 안 거쳐 거리를 <c>failRetreatDistance</c>가 통째로 정하고,
        /// 창이 길면 그 거리가 창 전체로 늘어져 <b>0.9 m/s로 기어간다</b>. 이 경로에만 비율을 건다.</para>
        /// </summary>
        private float ResolvePlayerArriveTime(float arriveTime, float departTime, bool reapproach)
        {
            if (!reapproach || playerApproachShare >= 1f) return arriveTime;

            float window = arriveTime - departTime;
            if (window <= 0f) return arriveTime;

            return departTime + window * playerApproachShare;
        }

        // ── 이벤트 처리 ──────────────────────────────────────────────────────────

        /// <summary><c>ChartPlayer</c>가 <c>SetPattern</c> 직전에 호출한다. cue 큐와 토큰 큐가 같은 FIFO 규율로 흐른다.</summary>
        public void EnqueueCue(EnemyCue cue)
        {
            pendingCues.Enqueue(cue ?? new EnemyCue());
        }

        /// <summary>
        /// 채보 cue 없이 패턴이 들어왔을 때 쓸 값. 정상 재생에서는 <c>ChartPlayer</c>가 항상 cue를 밀어 넣으므로
        /// <b>이 경로는 디버그 투입(<c>Debug: Set Test Pattern</c>)에서만 탄다.</b>
        /// 에디터에서는 <see cref="debugCue"/>를 써서 채보 없이도 처치·투사체를 시험할 수 있게 한다.
        /// </summary>
        private EnemyCue FallbackCue()
        {
#if UNITY_EDITOR
            if (debugCue != null) return debugCue;
#endif
            return new EnemyCue();
        }

        /// <summary>
        /// <b>접수</b>만 한다 — 상대는 아직 정하지 않는다.
        ///
        /// <para><b>큐 투입 시점에는 상대를 알 수 없다.</b> 다음 패턴의 상대는 지금 패턴의 성패가 정하는데
        /// (성공하면 죽고 다음 적, 실패하면 같은 적이 이어진다), 그 답은 지금 패턴이 완료돼야 나온다.
        /// 겹침 리드타임(<c>exposureDuration</c> 0.5초) 때문에 다음 패턴은 그보다 <b>먼저</b> 큐에 오르므로,
        /// 여기서 <c>currentOpponent</c>를 잡으면 <b>한 명씩 밀린 상대</b>가 잡힌다
        /// (실측 채보에서 92%가 어긋났다 — 링에 서 있는 엉뚱한 적이 갈라지는 원인).</para>
        ///
        /// <para><b>반대로 접수는 미룰 수 없다.</b> 토큰·cue는 <c>ChartPlayer</c>가 밀어 넣는 FIFO와 짝이 맞아야 하고,
        /// 대기석 이동은 시간이 걸리는 일이라 일찍 시작해야 한다.</para>
        /// </summary>
        private void HandlePatternQueued(PatternQueuedInfo info)
        {
            int token = nextToken++;
            pendingTokens.Enqueue(token);

            // cue가 없으면(디버그 경로/기존 채보) 기본값 = Attacker.Player, 무연출 폴백.
            EnemyCue cue = pendingCues.Count > 0 ? pendingCues.Dequeue() : FallbackCue();

            // 임팩트 보정도 패턴이 정한다 — 플레이어 칼·카메라 큐와 같은 값을 읽어야 어긋날 수가 없다.
            float impactTime = info.ImpactTime();

            var reservation = new Reservation
            {
                token = token,
                cue = cue,
                template = info.Template,
                opponent = null,           // 배정은 BindReservation에서
                impactTime = impactTime,
                startTime = info.StartTime,
                firstNodeTime = info.FirstNodeTime,
                nodeEndRel = DuelGap.NodeEndRelOf(info.NodeTimes),
                nodeTimes = info.NodeTimes,

                // 적이 공격자일 때만 적 클립을 재생한다. 플레이어가 공격자면 적은 무방비로 서 있는다.
                // 방어 패턴의 마지막 노드도 그 키의 적 공격(docs/DefenseNodeAttack D2), 없으면 패턴의 EnemyAttack.
                attack = info.Template != null && info.Template.Attacker == Attacker.Enemy
                    ? (keySlashSet != null ? keySlashSet.GuardEnemyClip(info.Template, info.Template.AllData.Count - 1) : null)
                      ?? info.Template.EnemyAttack
                    : null
            };
            reservations.Add(reservation);

            // 선두 예약(앞에 미확정 예약이 없다)은 지금이 곧 판정 대상이 되는 순간이다 — 즉시 배정한다.
            // 첫 패턴과 곡 중간 공백 뒤가 이 경로를 탄다.
            if (IsHeadReservation(reservation)) BindReservation(reservation);
        }

        /// <summary>이 예약보다 앞서 대기 중인(미확정) 예약이 없는가. 없으면 지금 판정 대상이다.</summary>
        private bool IsHeadReservation(Reservation reservation)
        {
            foreach (var r in reservations)
            {
                if (r == reservation) continue;
                if (!r.resolved) return false;
            }

            return true;
        }

        /// <summary>
        /// <b>배정</b> — 이 패턴이 판정 대상이 되는 순간에 상대를 확정하고 결투를 건다.
        ///
        /// <para>여기가 <c>currentOpponent</c>를 <b>정하는</b> 유일한 지점이다. 호출 시점이 곧
        /// "이전 패턴의 성패가 반영된 뒤"이고, 동시에 <b>창을 알 수 있는 유일한 시점</b>이라
        /// 표적 선택(<see cref="TakeNearestTarget"/>)도 여기서 한다.</para>
        /// </summary>
        private void BindReservation(Reservation r)
        {
            if (r.bound) return;
            r.bound = true;

            // 도착 시각 = 클립 시작 시각. 클립이 없으면 임팩트까지가 여유다.
            // AssignAttack이 내부에서 같은 식을 쓰지만(순수 함수) 계획을 먼저 세워야 해서 여기서 한 번 더 부른다.
            float arriveTime = r.attack != null && r.attack.IsUsable
                ? r.attack.ResolveScheduleStart(r.impactTime, Time.time)
                : r.impactTime;

            // ⚠ 연타는 임팩트까지가 '여유'가 아니다 — 창 전체가 두들기는 시간이라 이동에 쓸 수 없다.
            //
            // §11-2의 속도감 규칙(목표거리 = cruiseSpeed × 창 / playerShare)은 <b>입력 간격이 곧 이동 시간</b>이라는
            // 전제 위에 있고, 연타가 그 전제를 깬다. 그대로 두면 3초짜리 창이 12~16m 이동을 요구해
            // 플레이어가 두들기는 내내 무대를 가로질러 달린다(= 적에게서 멀어진 채 연타가 시작된다).
            //
            // 연타의 진짜 마감은 <b>창이 열리는 순간</b>이다 — 첫 타를 칠 때 이미 적 앞에 서 있어야 한다.
            // 합이 있는 패턴도 같다 — 합이 첫 노드부터 나오므로 그때 이미 서 있어야 한다(Plan 2 D-4).
            if (r.template != null && (r.template.IsMash || r.template.HasExchange))
                arriveTime = Mathf.Min(arriveTime, r.firstNodeTime);

            // 키 베기 공격 패턴(결정타 예약 없음)도 첫 노드부터 칼이 나간다 — 달리면서 베지 않게 그 전에 선다(docs/PatternStudio D3).
            // 결정타가 예약되는 패턴(특별 처치)은 아래 finalStart가 마감을 정하므로 여기서 묻지 않는다.
            // ⚠ "결정타가 예약되는가"는 finisherSolo와 같은 식이어야 한다(특별 처치 && 사슬 전체 정타) — finisher만 보면
            //   변칙타로 깨진 특별 처치 사슬이 예약 없이도 이 마감을 못 받는다(QA BUG-2). finisherSolo는 아래에서 정해지고
            //   사슬 첫머리면 정타 추적이 새로 열리므로 그 경우를 같이 본다.
            bool chainHead = r.cue != null && !r.cue.isResidual && r.cue.chainHealth > 0;
            bool finisherReserved = r.cue != null && r.cue.finisher && (chainAllMatched || chainHead)
                                    && r.template != null && !r.template.HasCombo;
            if (r.template != null && AttackerOf(r.template) == Attacker.Player && !r.template.AlwaysReservesFinisher && !finisherReserved)
                arriveTime = Mathf.Min(arriveTime, r.firstNodeTime);

            // ⚠ 마감을 적 클립만으로 잡으면 안 된다 — Attacker.Player 패턴에는 r.attack이 없어 마감이
            // 임팩트 그 자체가 되고, 플레이어 베기는 임팩트보다 와인드업만큼 먼저 시작하므로
            // <b>자기 클립이 도는 내내 미끄러진다</b>(= 애니메이션 재생 도중 다음 적에게 접근).
            // §6의 "이동은 클립 시작 시각까지 끝난다"가 플레이어 쪽에서는 지켜지지 않고 있었다.
            //
            // 바닥은 firstNodeTime이다 — CharacterActionPlayer.pendingScheduleStart와 같은 바닥이며,
            // 그래야 긴 클립이 '패턴이 시작하기도 전에 도착'이라는 불가능한 마감을 요구하지 않는다.
            //
            // ⚠ 결정타 시작은 CharacterActionPlayer가 잰다(정지 예산 F 포함) — 여기서 F를 빼고 재면 결정타가 F만큼
            // 먼저 시작해 미끄러지며 휘두르다가 도착 순간 튄다(docs/ArrivalSnap B).
            if (r.template != null)
            {
                float finalStart = playerActionPlayer != null
                    ? playerActionPlayer.ResolveFinalStart(r.template, r.impactTime, r.firstNodeTime)
                    : Mathf.Max(r.impactTime - r.template.PlayerSwingLead, r.firstNodeTime);
                if (!float.IsNaN(finalStart)) arriveTime = Mathf.Min(arriveTime, finalStart);
            }

            // 출발 시각은 BuildDuelPlan이 최종 도착 마감을 정한 뒤에 잰다(ResolveDepart).
            float departTime = ResolveDepart(arriveTime);

            // 상대가 남아 있다 = 직전 교전이 처치로 끝나지 않았다 = 같은 적에게 다시 다가간다.
            // 이 경로만 거리가 창에 안 맞춰지므로 여기서만 이동 시간을 줄인다.
            bool reapproach = currentOpponent != null;

            // 상대가 비어 있으면(직전 교전이 처치로 끝났다) 미리 와 있던 후보, 없으면 가장 가까운 적을 새로 고른다.
            // 살아 있으면 그대로 이어 싸운다 — "실패하면 같은 상대와 계속"이 여기서 지켜진다.
            if (currentOpponent == null)
            {
                var previous = currentOpponent;
                wantElite = r.cue != null && r.cue.eliteChain;
                currentOpponent = TakeNearestTarget();
                wantElite = false;
                if (currentOpponent != previous) OnOpponentChanged?.Invoke(previous, currentOpponent);
            }

            // 사슬 첫머리면 체력을 잡는다 — 사슬 전체를 한 번에 잡아야 바가 가득 찬 채로 시작해 줄어들기만 한다.
            // 잔여 삽입본은 잡지 않는다(갚는 패턴이라 잡으면 이중으로 센다).
            if (r.cue != null && !r.cue.isResidual && r.cue.chainHealth > 0)
            {
                pendingHealthSet = r;
                chainAllMatched = true;   // 사슬 정타 추적도 사슬 첫머리에서 새로 연다
            }

            // 특별 처치(플레이어 단독 연출) — 적은 견제·합 없이 가드로 선다(docs/KeySlashCombat Step 4).
            r.finisherSolo = r.cue != null && r.cue.finisher && chainAllMatched;

            var opponent = currentOpponent;
            r.opponent = opponent;

            var plan = BuildDuelPlan(opponent, r.template, arriveTime,
                                     ResolvePlayerArriveTime(arriveTime, departTime, reapproach),
                                     departTime, r.impactTime, r.firstNodeTime, r.nodeEndRel);
            lastPlan = plan;
            OnDuelScheduled?.Invoke(plan);

            AssignEngageFormation(r, plan);

            // 교전이 다 찬 뒤에 고른다 — 먼저 고르면 다수 교전의 나머지 인원으로 뽑혀 나간다.
            AssignStandby(r, plan, arriveTime - plan.PlayerDepartTime);

            if (r.cue.projectile != null && projectileDirector != null)
            {
                Vector3 origin = opponent != null ? opponent.RingPosition : Center;
                projectileDirector.Reserve(r.token, r.cue.projectile, r.startTime, r.impactTime, Vector2.zero, origin);
            }
        }

        /// <summary>
        /// 적을 하나 더 태워도 되는가. <b>처치 보충과 순차 등장이 같은 술어를 쓴다</b> —
        /// 두 곳에 각자 적으면 총원 초과나 동시 인원 초과가 한쪽에서만 새어 나간다.
        /// </summary>
        private bool CanSpawnMore() => spawnedTotal < stageRosterCount && ring.Count < effectiveMaxAlive;

        /// <summary>
        /// 남은 적의 <b>순차 등장을 연다</b>. <c>ChartPlayer</c>가 곡이 시작되는 순간 부른다.
        ///
        /// <para><b>왜 곡 시작인가</b>: <c>PrepareStage</c>는 카운트다운 시작 직전에 불리는데(§5의 프리웜 창)
        /// 그 3초는 카메라 인트로가 도는 구간이라(§7-2) <b>등장을 아무도 못 본다</b> —
        /// 곡이 열릴 때는 이미 전부 서 있어 "미리 배치된 형태"로 읽힌다.</para>
        /// </summary>
        public void BeginStageEntrance()
        {
            entranceOpen = true;
            nextEntranceAt = Time.time;
        }

        /// <summary>
        /// 열려 있으면 <see cref="spawnStagger"/> 간격으로 <b>한 명씩</b> 균열에서 낸다.
        ///
        /// <para><b>처치 보충과 같은 경로다</b>(<see cref="SpawnIntoStage"/> + <see cref="CanSpawnMore"/>) —
        /// 시각만 다르게 쓰는 것이라 인원 불변식이 저절로 따라온다.</para>
        /// </summary>
        private void TickEntrance()
        {
            if (!entranceOpen || Time.time < nextEntranceAt) return;
            if (!CanSpawnMore()) return;

            if (SpawnIntoStage() == null) return;   // 풀이 말랐거나 예산이 떨어졌다 — 다음 프레임에 다시 본다

            nextEntranceAt = Time.time + Mathf.Max(spawnStagger, 0f);
        }

        /// <summary>
        /// 교전에서 빠진 <b>살아 있는</b> 적을 무대로 되돌린다.
        ///
        /// <para><see cref="TakeNearestTarget"/>가 교전에 들이면서 <c>ring</c>에서 빼 가므로,
        /// 되돌리지 않으면 <b>어느 목록에도 없는 미아</b>가 된다 — 배회도 이격도 기습 후보도 실루엣도 그를 모른다.</para>
        ///
        /// <para>자리를 따로 안 잡는다 — 다음 프레임에 <see cref="TickWander"/>가 궤도 슬롯을 준다
        /// (기습이 끝난 적을 놓아주는 것과 같은 관용구).</para>
        /// </summary>
        private void ReturnToRing(EnemyView view)
        {
            if (view == null || ring.Contains(view)) return;

            view.ApplyBackgroundBudget(true);
            ring.Add(view);
        }

        /// <summary>
        /// 이 패턴이 상대하는 적들을 <b>저작된 자리에 세우고</b> 각자 클립을 배정한다.
        ///
        /// <para><b>A안(docs/CombatLegibility Step 7)</b>: 플레이어의 임팩트 자리(<c>plan.PlayerPosition</c>)를
        /// 대표 하나로 정한 뒤, 교전에 든 N명이 <see cref="EngageSlots.Resolve"/>가 준 자리로 <b>걸어간다</b>.
        /// 예전에는 "이미 그 거리에 서 있는 적"을 골라 왔지만, 그러면 저작한 대형이 저절로 만들어지지 않는다.</para>
        ///
        /// <para><b>⚠ 오프셋이 비면 예전과 한 픽셀도 다르지 않다</b> — 폴백 자리가
        /// <c>plan.PlayerPosition + axis × gap</c>이고 그것이 곧 <c>plan.EnemyPosition</c>이다.</para>
        ///
        /// <para><b>인원은 패턴이 든다</b>(<c>Pattern.EngagedCount</c>) — 디렉터는 그 수만큼 채울 뿐이다.</para>
        /// </summary>
        private void AssignEngageFormation(Reservation r, DuelPlan plan)
        {
            // 대표를 목록 맨 앞에 둔다. 사슬에서는 이미 들어 있다.
            if (currentOpponent != null && !engagedOpponents.Contains(currentOpponent))
                engagedOpponents.Insert(0, currentOpponent);

            // 탐색 교전은 언제나 1:1이다 — 다수 교전 패턴이 와도 대기열 적(명단에 있다)을 끌어오지 않는다(docs/ExploreCombat QA BUG-2).
            int want = exploreMode ? 1 : (r.template != null ? r.template.EngagedCount : 1);

            // ⚠ 남으면 먼저 놓아준다. 교전에 들 때 ring에서 빠지므로(TakeNearestTarget) 그냥 목록에서만 지우면
            //   ring에도 목록에도 없는 <b>미아</b>가 되어 배회·이격·기습 후보·실루엣에서 통째로 사라진다.
            //   그리고 자리 배정이 인덱스로 도는데 인원이 저작값보다 많으면 범위를 넘어 <b>둘이 한 점에 겹쳐 선다</b>.
            //   ⚠ 대표(인덱스 0)는 절대 안 놓는다 — want가 최소 1이라 뒤에서 자르면 자동으로 지켜진다.
            while (engagedOpponents.Count > want)
            {
                int last = engagedOpponents.Count - 1;
                ReturnToRing(engagedOpponents[last]);
                engagedOpponents.RemoveAt(last);
            }

            // 모자라면 채운다 — 고르는 규율은 대표와 같다(가까운 순). 뽑힌 뒤 자기 자리로 걸어간다.
            while (engagedOpponents.Count < want)
            {
                var extra = TakeNearestTarget();
                if (extra == null) break;   // 무대에 더 없다 — 있는 만큼으로 교전한다

                engagedOpponents.Add(extra);
            }

            // 원점은 '임팩트 순간의 플레이어 자리'다 — 배치 오프셋의 정의(EngageSlots)이자 에디터 패드의 원점이다.
            // plan.PlayerPosition은 커브 첫 키의 자리라, 첫 키 간격 ≠ 임팩트 간격이면 적들이 그 차이만큼 밀려 선다(docs/PatternStudio A-7).
            float gap = DuelDistanceOf(r.template, 0f, r.nodeEndRel);
            Vector3 origin = plan.EnemyPosition - Vector3.ProjectOnPlane(plan.Axis, Vector3.up).normalized * gap;
            var offsets = r.template != null ? r.template.EngageOffsets : null;

            for (int i = 0; i < engagedOpponents.Count; i++)
            {
                var view = engagedOpponents[i];
                if (view == null) continue;

                Vector3 slot = EngageSlots.Resolve(offsets, i, origin, plan.Axis, gap);
                AssignEngageClip(view, r, plan, slot);
            }
        }

        /// <summary>
        /// 이 교전에서 적이 재생할 클립을 고른다. <b>두 경로는 배타적이다</b> —
        /// <c>Reservation.attack</c>은 <c>Attacker.Enemy</c>일 때만 채워지고, 견제는 <c>Attacker.Player</c> 전용이다.
        ///
        /// <para><b>견제는 이 구간이 원래 비어 있었기 때문에 존재한다.</b> 플레이어가 공격자인 패턴에서 적은
        /// 휘두르지 않으므로 클립이 없었고, 그래서 표적이 된 순간부터 베이는 순간까지 <b>가만히 서 있었다</b>.</para>
        ///
        /// <para>클립이 없거나 창이 <see cref="minFeintWindow"/>보다 짧으면 <see cref="EnemyView.AssignFeint"/>가
        /// 자리만 잡고 물러나 <b>기본 Idle</b>이 유지된다 — 예전 동작 그대로다.</para>
        /// </summary>
        private void AssignEngageClip(EnemyView opponent, Reservation r, DuelPlan plan, Vector3 duelPosition)
        {
            // 상호 공격 — 적이 견제 대신 진짜 공격을 같이 휘두른다(Pattern.CountersOnFail).
            //
            // ⚠ 아래 견제의 minFeintWindow 가드를 물려받지 않는다. 견제는 창이 짧으면 깜빡임으로만 보여
            //   안 거는 편이 나았지만, 상호 공격은 안 걸면 실패해도 플레이어가 안 맞는다 — 즉 규칙이 사라진다.
            //   창이 짧으면 AssignAttack이 시작 시점에 남은 시간으로 배속을 재계산해 스스로 벌충한다.
            if (r.template != null && r.template.CountersOnFail)
            {
                opponent.AssignAttack(r.template.EnemyAttack, r.impactTime,
                                      duelPosition, plan.PlayerPosition, maxAttackSpeed);
                return;
            }

            var feint = AttackerOf(r.template) == Attacker.Player && !r.finisherSolo ? r.template?.EnemyFeint : null;

            // 합이 있으면 견제는 첫 노드를 묻는다 — 끝이 첫 노드에 붙고, 그 뒤 구간은 막기(합)가 쓴다(Plan 3 D-2).
            // 합이 없으면 예전 그대로 임팩트에 붙는다(견제 템플릿 회귀 0).
            bool asksFirstNode = r.template != null && r.template.HasEnemyExchange;
            float anchor = asksFirstNode ? r.firstNodeTime : r.impactTime;

            // 창이 너무 짧으면 아예 걸지 않는다 — 깜빡임으로만 보이는 재생은 없느니만 못하다.
            bool roomy = (anchor - Time.time) >= minFeintWindow;

            if (feint != null && feint.IsUsable && roomy)
            {
                float beatSpeed = BeatClip.PlaySpeed(ClipSequence.AuthoredDuration(feint), feint.Beats, SongBpm);
                opponent.AssignFeint(feint, anchor, duelPosition, plan.PlayerPosition, maxAttackSpeed, beatSpeed);
                return;
            }

            opponent.AssignAttack(r.attack, r.impactTime, duelPosition, plan.PlayerPosition, maxAttackSpeed);
        }

        /// <summary>가장 오래된 미배정 예약 하나를 배정한다. 예약이 확정될 때마다 불린다.</summary>
        private void BindNextReservation()
        {
            foreach (var r in reservations)
            {
                if (r.resolved || r.bound) continue;
                BindReservation(r);
                return;
            }
        }

        private void HandlePatternComplete(PatternCompletionInfo info)
        {
            if (pendingTokens.Count == 0) return;
            int token = pendingTokens.Dequeue();

            var reservation = Find(token);
            if (reservation == null) return;

            // 취소 — 플레이어가 입력할 기회 없이 큐에서 걷힌 패턴이다. 토큰·예약은 반드시 짝으로 버려야 하지만
            // (안 버리면 토큰 큐가 한 칸씩 밀려 이후 전 채보가 엉뚱한 적을 갈라 낸다)
            // ⚠ 연출은 통째로 건너뛴다 — 그냥 실패로 흘리면 오지도 않은 칼에 적이 패링 모션을 한다.
            if (info.Cancelled)
            {
                CancelReservation(reservation);
                return;
            }

            ResolveReservation(reservation, info.AllCorrect);
        }

        /// <summary>
        /// 예약 하나를 <b>연출 없이</b> 버린다(패턴 취소). 사슬 누적·처치·넉백·반응 통지가 전부 빠진다 —
        /// 일어나지 않은 사건이므로 화면에도 채점에도 아무 흔적이 없어야 한다.
        ///
        /// <para><b>⚠ 상대는 놓아주지 않는다</b>(<c>currentOpponent</c>를 비우지 않는다). 그 적과의 교전이
        /// 끝난 것이 아니라 <b>같은 패턴을 다시 치는 것</b>이라, 비우면 되감긴 재시도가 다른 적을 고른다.</para>
        /// </summary>
        private void CancelReservation(Reservation r)
        {
            if (r.resolved) return;
            r.resolved = true;

            // 이 예약에 미뤄 둔 체력 설정은 버린다 — 다시 투입될 때 다시 잡힌다.
            if (pendingHealthSet == r) pendingHealthSet = null;

            // 표적은 회수해야 한다 — 안 하면 허공을 향해 날아가던 투사체가 그대로 남는다.
            projectileDirector?.Resolve(r.token, false);
            reservations.Remove(r);

            // 이 예약을 겨누고 있던 클립 예약을 놓아준다. 안 놓으면 다시 투입될 때까지(재시도 간격)
            // 적이 와인드업 포즈로 굳어 있다.
            if (r.bound) r.opponent?.AbortPendingAction();

            // 취소된 예약 뒤에 이미 배정 순서가 온 예약이 있을 수 있다 — 평소 확정 경로와 같은 마무리다.
            BindNextReservation();
        }

        /// <summary>
        /// 연타 타격 하나 — 현재 상대를 <b>즉시</b> 젖힌다.
        ///
        /// <para><b>클립은 <c>Pattern.EnemyHit</c>을 그대로 쓴다</b>(§11-5). 그 슬롯의 정의가 이미
        /// "맞았는데 죽지 않은 적의 리액션"이라 연타 타격과 의미가 정확히 같다 — 새 슬롯을 만들면
        /// 같은 뜻의 필드가 둘이 된다.</para>
        ///
        /// <para><b>⚠ <c>info.Scored</c>를 보지 않는다.</b> 목표 타수를 넘긴 초과 타격에서도 적은 젖혀져야
        /// 한다 — "그 이상은 애니메이션만 나온다"의 적 쪽 절반이다.</para>
        ///
        /// <para>템플릿을 페이로드에서 받는 것이 핵심이다 — 여기서 <c>pendingTokens.Peek()</c>으로
        /// "지금 판정 대상"을 다시 유도하면 판정 계층의 답과 어긋날 여지가 생긴다(§11-1의 부류).</para>
        /// </summary>
        private void HandleMashHit(MashHitInfo info)
        {
            if (info.Scored) SpendHealth(info.Template, MatchDamage, Time.time, lastNode: true); // 연타는 노드가 하나다(바닥 규칙의 마지막 노드). 연타는 타격마다 적이 즉시 젖혀진다 — 바도 즉시

            if (currentOpponent == null || info.Template == null) return;

            // 이 타격이 쓴 쌍의 리액션 — 플레이어 클립을 고른 것과 '같은 함수'가 정한다.
            // 쌍에 리액션이 없으면 패턴 공용 EnemyHit으로, 그것도 없으면 뷰의 knockBack으로 폴백한다.
            var strike = info.Template.MashStrikeFor(info.Hits);
            var reaction = strike != null && strike.EnemyReaction != null && strike.EnemyReaction.IsUsable
                ? strike.EnemyReaction
                : info.Template.EnemyHit;

            currentOpponent.PlayMashReaction(reaction);
        }

        /// <summary>노드 하나가 Good/Perfect면 체력을 1 깎는다. 방어 패턴은 체력과 무관하다.</summary>
        private void HandleNodeJudged(NodeJudgedInfo info)
        {
            // 정타 matchDamage, 변칙타 offKeyDamage(docs/KeySlashCombat D4).
            if (info.IsHit && info.Template != null)
                SpendHealth(info.Template, info.KeyMatched ? MatchDamage : Mathf.Max(offKeyDamage, 0), HitShowTime(info),
                            lastNode: info.NodePosition == info.NodeCount - 1);
        }

        /// <summary>
        /// 적중한 키를 판정 대상 예약에 적어 둔다 — 처치 엔트리의 절단 각도가 마지막 키의 평면이다(docs/KeySlashCombat Step 6).
        /// <c>PatternHandler</c>가 이 이벤트를 판정·완료보다 먼저 내므로 완료 디스패치에서 이미 적혀 있다.
        /// </summary>
        private void HandleKeySlash(KeySlashInfo info)
        {
            // 새 입력이 플레이어 베기를 끊는다 — 앞선 베기의 아직 시작 안 한 적 반응은 그 칼이 안 닿으므로 지운다
            // (docs/KeySlashStartPlayback D5). 이번 입력이 적중이면 아래 PlayKeyReaction이 새로 건다.
            // 클립을 안 트는 입력(comboPlaysAlways 콤보의 헛손질·늦은 입력)은 플레이어 칼을 안 끊으므로 적 반응도 둔다(docs/ComboAlwaysPlay D5).
            if (info.Animates) CancelPendingKeyReactions();

            bool scheduled = info.Kind == KeySlashKind.Scheduled;
            if (!info.Lands && !scheduled) return;

            var head = HeadReservation();
            if (head == null || head.template != info.Template) return;

            // 고른 변주 자체를 든다 — 완료 시점에 키로 다시 고르면 페이로드(패턴·노드)가 없어 콤보 변주를 못 찾는다(docs/ComboPattern).
            // 예정 시작·늦은 입력도 적는다 — 사망 클립·절단·리액션이 화면에 나간 그 변주를 써야 한다.
            head.lastVariant = keySlashSet != null ? keySlashSet.Resolve(info) : null;
            if (info.IsLastNode)
            {
                if (info.Lands) head.lastNodeLanded = true;   // 예정 시작은 안 맞았다(D6)

                // 마지막 노드 패리 — 플레이어는 예약된 PlayerParry 그대로, 적만 튕겨난다(docs/InputVariety Q2). 반응은 완료 확정(ResolveReservation)이 건다.
                if (KeySlashSet.IsParry(info))
                {
                    head.lastNodeParried = true;
                    head.lastParry = keySlashSet != null ? keySlashSet.ResolveParry(info) : null;
                    SpendHealth(info.Template, ParryDamage, head.impactTime, lastNode: true, parry: true);
                }
            }
            else if (info.Animates) PlayKeyReaction(info, head);
        }

        /// <summary>
        /// 처치가 아닌 키 베기 적중 — 교전 상대 전원이 그 변주의 적 클립(맞는 동작)을 <b>지금</b> 재생한다(docs/KeySlashTool D18).
        /// 적 임팩트가 플레이어 칼이 닿는 순간에 오고 같은 배수로 빨라진다 — 구간·배속은 플레이어와 같은 함수가 정한다.
        ///
        /// <para>마지막 노드는 여기서 안 한다 — 처치/비처치가 완료에서 정해지므로 <see cref="ResolveReservation"/>이
        /// 사망 클립 또는 리액션으로 그 클립을 쓴다.</para>
        /// </summary>
        private void PlayKeyReaction(KeySlashInfo info, Reservation head)
        {
            if (currentOpponent == null || keySlashSet == null || info.Template == null) return;
            if (info.Kind == KeySlashKind.Mash || !info.Template.HasNodeReactions) return;
            bool guard = AttackerOf(info.Template) != Attacker.Player;
            if (!guard && head.SoloFinisherClip && chainAllMatched) return;   // 특별 처치(결정타 단독) — 적은 가드로 선다

            var variant = head.lastVariant;

            // 방어 노드 — 적 공격은 입력과 무관하게 예정 시각에 이미 출발했다(TickGuardAttacks, docs/InputVariety D5).
            // 입력이 바꾸는 것은 패리 하나 — 튕겨나며 반격에 맞는 동작. 막기(Good · 변칙타)는 적 공격을 그대로 둔다.
            if (guard)
            {
                if (KeySlashSet.IsParry(info)) PlayParryReaction(info, head);
                return;
            }

            // 예정 시작은 맞은 게 아니다 — 변주에 짝 안무(적 클립)가 있을 때만 튼다. 세트 기본 맞는 동작은 적중 전용(docs/ComboAlwaysPlay D6).
            var hitClip = info.Kind == KeySlashKind.Scheduled
                ? (variant != null && variant.HasEnemyClip ? variant.enemyClip : null)
                : keySlashSet.HitClipOf(variant);
            if (hitClip == null || variant?.clip == null || !variant.clip.IsUsable) return;

            float now = Time.time;
            var play = KeySlashPlayback.Resolve(variant.clip, info, now, Time.deltaTime);
            KeySlashPlayback.ResolveEnemy(hitClip, play, now, out float speed, out float skip, out float delay);

            currentOpponent.PlayKeyReaction(hitClip, speed, skip, delay);
            foreach (var extra in engagedOpponents)
                if (extra != null && extra != currentOpponent) extra.PlayKeyReaction(hitClip, speed, skip, delay);

            head.keyReactionNode = info.NodePosition;
        }

        /// <summary>
        /// 패리 — 교전 상대 전원이 튕겨나며 반격에 맞는 동작을 재생하고, 반격 대미지(<see cref="ParryDamage"/>)가 체력을 깎는다(docs/InputVariety D6·D7).
        /// 적 클립의 Impact가 플레이어 반격 프레임(<c>Variant.CounterImpact</c>)에 온다. 그 전까지 진행 중인 적 공격은 그대로 이어지다 반응이 끊는다.
        /// 대미지는 클립 유무와 무관하게 들어간다(보너스 — 체력 공식에는 없다).
        /// </summary>
        private void PlayParryReaction(KeySlashInfo info, Reservation head)
        {
            float now = Time.time;
            var parry = keySlashSet.ResolveParry(info);
            var playerClip = parry?.clip ?? head.lastVariant?.clip;   // 패리 변주가 없으면 막기 동작이 나간다

            float counterAt = now;
            KeySlashPlayback.Play play = default;
            bool hasPlay = playerClip != null && playerClip.IsUsable;
            if (hasPlay)
            {
                play = KeySlashPlayback.Resolve(playerClip, info, now, Time.deltaTime);
                float counter = parry != null ? parry.CounterImpact : (playerClip.ImpactTime > 0f ? playerClip.ImpactTime : playerClip.StartOffset);
                counterAt = now + Mathf.Max(counter - play.From, 0f) / play.Speed;
            }

            SpendHealth(info.Template, ParryDamage, counterAt, info.IsLastNode, parry: true);
            head.keyReactionNode = info.NodePosition;   // 그 노드의 적 합이 반응을 덮지 않게

            var hitClip = keySlashSet.ParryHitClipOf(parry);
            if (hitClip == null || !hasPlay) return;

            var counterPlay = new KeySlashPlayback.Play(play.From, play.End, play.Speed, counterAt, play.Multiplier);
            KeySlashPlayback.ResolveEnemy(hitClip, counterPlay, now, out float speed, out float skip, out float delay);

            currentOpponent.PlayKeyReaction(hitClip, speed, skip, delay);
            foreach (var extra in engagedOpponents)
                if (extra != null && extra != currentOpponent) extra.PlayKeyReaction(hitClip, speed, skip, delay);
        }

        /// <summary>
        /// 방어 노드의 적 공격을 <b>입력과 무관하게</b> 예정 시각에서 역산해 출발시킨다(docs/InputVariety D5) — 적 칼의 임팩트가 노드 예정 시각(접촉 시각)에 온다.
        /// 와인드업이 곧 "공격이 온다"는 신호다. 리드가 남은 시간보다 길면 앞을 건너뛴다. 배속은 적 합과 같은 박 환산.
        /// <para>노드 키에 적 클립이 없는 노드는 건너뛴다 — 그 노드는 적 합 신호(<see cref="HandleExchangeCue"/>)가 폴백으로 든다.
        /// 마지막 노드는 결정타 예약(<c>Reservation.attack</c>)이 이미 예정 출발이다.</para>
        /// </summary>
        private void TickGuardAttacks()
        {
            if (currentOpponent == null || keySlashSet == null) return;

            var head = HeadReservation();
            if (head == null || !head.bound || head.nodeTimes == null || AttackerOf(head.template) != Attacker.Enemy) return;

            float now = Time.time;
            int last = head.nodeTimes.Length - 1;
            while (head.nextGuardNode < last)
            {
                int node = head.nextGuardNode;
                var clip = keySlashSet.GuardEnemyClip(head.template, node);
                if (clip == null || !clip.IsUsable) { head.nextGuardNode++; continue; }

                float speed = clip.Speed * BeatClip.PlaySpeed(ClipSequence.AuthoredDuration(clip), clip.Beats, SongBpm);
                float impact = clip.ImpactTime > 0f ? clip.ImpactTime : clip.StartOffset;
                float start = head.nodeTimes[node] - (impact - clip.StartOffset) / speed;
                if (now < start) break;

                head.nextGuardNode++;

                // 이미 지난 만큼 앞을 감는다 — 임팩트는 여전히 노드 예정 시각이다. 임팩트까지 지났으면 늦은 승계라 안 튼다.
                float skip = (now - start) * speed;
                if (clip.StartOffset + skip >= impact && impact > clip.StartOffset) continue;

                currentOpponent.PlayKeyReaction(clip, speed, skip);
                foreach (var extra in engagedOpponents)
                    if (extra != null && extra != currentOpponent) extra.PlayKeyReaction(clip, speed, skip);
            }
        }

        private void CancelPendingKeyReactions()
        {
            if (currentOpponent != null) currentOpponent.CancelPendingKeyReaction();
            foreach (var extra in engagedOpponents)
                if (extra != null && extra != currentOpponent) extra.CancelPendingKeyReaction();
        }

        /// <summary>마지막 노드를 친 키 베기의 변주(적 클립이 있을 때만). 특별 처치면 null — 그쪽은 패턴 클립 그대로다.</summary>
        private KeySlashSet.Variant LastNodeVariant(Reservation r)
        {
            if (keySlashSet == null || r.SoloFinisherClip || !r.lastNodeLanded || r.lastVariant == null) return null;
            if (AttackerOf(r.template) != Attacker.Player) return null;   // 방어 변주의 적 클립은 공격이다 — 사망 클립이 아니다(docs/KeyGuard D5)

            var variant = r.lastVariant;
            return variant.HasEnemyClip ? variant : null;
        }

        /// <summary>마지막 노드를 친 키 베기에서 적이 맞는 동작 — 변주에 적 클립이 없으면 세트의 기본 클립. 특별 처치면 null.</summary>
        private ClipAlignment LastNodeHitClip(Reservation r)
        {
            if (keySlashSet == null || r.SoloFinisherClip || !r.lastNodeLanded || r.lastVariant == null) return null;
            return keySlashSet.HitClipOf(r.lastVariant);
        }

        /// <summary>
        /// 한 타를 갚는다. 지금 판정 대상 예약의 패턴과 같을 때만 — 다른 패턴의 판정이 새어 들어오면 안 된다
        /// (템플릿은 페이로드에서 온다, §11-1의 부류). 체력은 0에서 멈춘다(초과 타격은 버린다).
        /// 논리 체력은 지금 줄고, 바에는 <paramref name="showAt"/>에 보인다(docs/DeferredHealthBar).
        ///
        /// <para><b>체력 바닥 1</b>(docs/InputVariety D7): 처치 엔트리의 마지막 노드가 아니면 1 아래로 안 내려간다 — 처치 판정(<see cref="KillsNow"/>)이
        /// <c>owed == 0</c>만 보므로, 패리 보너스로 일찍 0이 되면 마지막 노드를 놓쳐도 죽는다. 패리가 없으면 공격 대미지 합이 체력과 같아
        /// 0은 어차피 그 노드에서만 온다(기존 동작 불변).</para>
        /// </summary>
        /// <param name="lastNode">이 타가 그 패턴의 마지막 노드인가.</param>
        /// <param name="parry">패리 반격 — 방어 패턴이어도 깎는다(보너스, 체력 공식에는 없다).</param>
        private void SpendHealth(Pattern template, int amount, float showAt, bool lastNode, bool parry = false)
        {
            if (!healthTracked || owed <= 0 || template == null || amount <= 0) return;
            if (!parry && AttackerOf(template) != Attacker.Player) return;

            var head = HeadReservation();
            if (head == null || head.template != template) return;

            int floor = lastNode && head.cue != null && head.cue.killOnSuccess ? 0 : 1;
            if (owed <= floor) return;

            owed = Mathf.Max(owed - amount, floor);
            RaiseHealth(EnemyHealthChange.Hit, showAt);
        }

        /// <summary>재생 중인 곡의 템포. 견제의 박 → 배속 환산에 쓴다(합은 신호가 직접 싣는다).</summary>
        private float SongBpm => handler != null ? handler.SongBpm : 0f;

        /// <summary>
        /// 합 하나 — 지금 판정 대상 교전의 적 전원이 <b>같은 원소</b>를 재생한다(Plan 3 D-3).
        /// 입력이면 적 합 원소 i, 대체 재생이면 밀림 짝의 적 쪽(<see cref="ExchangeCueInfo.ResolveClip"/>) —
        /// 짝 번호를 신호가 싣고 오므로 플레이어와 <b>같은 짝의 양쪽</b>이 재생된다. 감은 양도 같다.
        ///
        /// <para>템플릿은 페이로드에서 온다 — <c>pendingTokens.Peek()</c>으로 다시 유도하지 않는다.</para>
        /// </summary>
        private void HandleExchangeCue(ExchangeCueInfo info)
        {
            if (currentOpponent == null || info.Template == null) return;

            var head = HeadReservation();
            if (head == null || head.template != info.Template) return;

            // 특별 처치 중이면 적은 합을 받지 않는다 — 플레이어 혼자 연출한다. 정타가 깨지면 예전처럼 받는다.
            if (head.SoloFinisherClip && chainAllMatched) return;

            // 그 노드에 키 반응(맞는 동작)이 이미 나갔다 — 반응이 이긴다(docs/KeySlashTool D18).
            if (info.NodePosition == head.keyReactionNode) return;

            // 방어 패턴 — 노드 키의 적 공격이 있으면 예정 출발(TickGuardAttacks)이 이미 틀었다. 없을 때만 패턴 적 합(docs/DefenseNodeAttack D2 · docs/InputVariety D5).
            if (AttackerOf(info.Template) == Attacker.Enemy && keySlashSet != null
                && keySlashSet.GuardEnemyClip(info.Template, info.NodePosition) != null) return;

            var clip = info.ResolveClip(info.Template.EnemyExchangeClips, player: false);
            if (clip == null) return;

            float speed = clip.Speed * BeatClip.PlaySpeed(ClipSequence.AuthoredDuration(clip), clip.Beats, info.Bpm);
            float late = Time.time - info.NodeTime;

            // 교전 상대 전원 — 한 획이 셋을 스쳤는데 하나만 막으면 안 된다(ResolveReservation과 같은 근거).
            currentOpponent.PlayExchange(clip, speed, late, maxAttackSpeed);
            foreach (var extra in engagedOpponents)
                if (extra != null && extra != currentOpponent) extra.PlayExchange(clip, speed, late, maxAttackSpeed);
        }

        /// <summary>아직 확정되지 않은 가장 오래된 예약 = 지금 판정 대상.</summary>
        private Reservation HeadReservation()
        {
            foreach (var r in reservations)
                if (!r.resolved) return r;

            return null;
        }

        /// <summary>첫 미스 순간 — 아직 확정되지 않은 가장 오래된 토큰이 곧 현재 판정 대상이다.</summary>
        private void HandleFirstMiss()
        {
            chainAllMatched = false;   // 변칙타·놓친 노드 — 이 사슬은 특별 처치를 못 한다

            if (pendingTokens.Count == 0) return;

            var reservation = Find(pendingTokens.Peek());
            if (reservation == null || reservation.resolved) return;

            reservation.allMatched = false;   // 콤보 전체 절단 자격도 잃는다(docs/ComboAllCuts)

            // 투사체는 즉시 실패로 확정한다(도착 시점에 부딪히도록). 적 리액션은 완료 이벤트에서 처리한다.
            projectileDirector?.Resolve(reservation.token, false);
        }

        private void ResolveReservation(Reservation r, bool playerSucceeded)
        {
            if (r.resolved) return;
            r.resolved = true;

            projectileDirector?.Resolve(r.token, playerSucceeded);
            reservations.Remove(r);

            var opponent = r.opponent;
            if (opponent != null)
            {
                // 처치 엔트리에서 체력이 0이면 처치, 아니면 죽지 않고 교전이 이어진다.
                // 이 분기가 "실패하면 같은 상대와 계속"의 유일한 소유자다 — 아래 배정은 그 결과를 읽기만 한다.
                if (r.cue.killOnSuccess && KillsNow(r, playerSucceeded))
                {
                    // 체력 추적은 내리지 않는다 — 0으로 남아 '이 교전은 체력으로 끝났다'를 말한다
                    // (마무리 실루엣 게이트가 같은 완료 이벤트에서 읽는다). 다음 사슬 첫머리가 새로 잡는다.
                    carrying = false;

                    // 처치는 전원 또는 아무도다(killOnSuccess가 bool로 남은 이유) — 교전에 든 적을 전부 벤다.
                    // ⚠ 사본으로 돈다: KillOpponent가 끝에서 목록을 비운다(ReleaseCurrentOpponent).
                    engagedScratch.Clear();
                    engagedScratch.AddRange(engagedOpponents);
                    if (!engagedScratch.Contains(opponent)) engagedScratch.Add(opponent);

                    var set = ResolveDeathSet(r);

                    // 마지막 키 베기가 마무리면 그 변주의 적 클립으로 죽는다 — 굽은 포즈와 갈라지는 순간의 포즈가 같다(D17).
                    var keyVariant = LastNodeVariant(r);
                    var death = keyVariant != null ? keyVariant.enemyClip : r.template?.EnemyDeath;

                    foreach (var view in engagedScratch)
                    {
                        if (view != null) KillOpponent(view, set, r.impactTime, death);
                    }
                }
                else
                {
                    // 물러날 자리는 무대를 아는 쪽이 정한다 — 뷰는 무대 중심도 반경도 모른다.
                    float retreat = ResolveRetreatDistance(r, playerSucceeded);
                    Vector3 retreatTarget = EnemyRing.PickRetreatTarget(
                        opponent.transform.position, -opponent.transform.forward, Center, stageRadius, retreat);

                    // 리액션 클립은 패턴이 소유한다. 회피(물러남)만 뷰의 고정 스테이트로 남는다 —
                    // 클립·후퇴 이동·무대 경계 클램프가 한 덩어리라 ClipAlignment 하나로 안 끝난다.
                    // 상호 공격의 실패 — 적은 아무 반응도 하지 않는다. 자기 칼이 끝까지 나가는 것이
                    // 곧 플레이어가 맞는 그림이고, 어떤 리액션도 그 임팩트를 지운다.
                    bool counterLanding = !playerSucceeded && r.template != null && r.template.CountersOnFail;

                    ClipAlignment reactionClip = playerSucceeded
                        ? r.template?.EnemyHit
                        : (retreat <= 0f && !counterLanding ? r.template?.EnemyParry : null);

                    // 마지막 노드를 키 베기가 적중했으면 적은 맞았다 — 성패(사슬 정타 여부)와 무관하게 그 변주의 맞는 동작(D18).
                    var lastHit = AttackerOf(r.template) == Attacker.Player && !counterLanding ? LastNodeHitClip(r) : null;
                    if (lastHit != null) reactionClip = lastHit;

                    // 방어 패턴 마지막 노드를 패리했다 — 막힌 칼을 끝까지 휘두르는 대신 튕겨나며 맞는다(docs/InputVariety Step 5).
                    bool parriedHit = playerSucceeded && r.lastNodeParried && AttackerOf(r.template) == Attacker.Enemy && keySlashSet != null;
                    if (parriedHit) reactionClip = keySlashSet.ParryHitClipOf(r.lastParry);

                    opponent.Resolve(playerSucceeded, AttackerOf(r.template), retreat, retreatDuration, retreatTarget,
                                     reactionClip, r.impactTime, counterLanding, parriedHit);

                    // 나머지 교전 상대도 같은 결과를 겪는다 — 한 획이 셋을 스쳤는데 하나만 젖혀지면 안 된다.
                    // ⚠ 후퇴 자리는 각자 자기 자리에서 뒤로 잡는다(대표 자리를 공유하면 셋이 한 점으로 모인다).
                    foreach (var extra in engagedOpponents)
                    {
                        if (extra == null || extra == opponent) continue;

                        Vector3 extraTarget = EnemyRing.PickRetreatTarget(
                            extra.transform.position, -extra.transform.forward, Center, stageRadius, retreat);

                        extra.Resolve(playerSucceeded, AttackerOf(r.template), retreat, retreatDuration, extraTarget,
                                      reactionClip, r.impactTime, counterLanding, parriedHit);
                    }

                    // 반응 통지 — 판정은 EnemyView.Resolve의 parried 식과 '같은 retreat 값'을 본다.
                    // 다른 값으로 다시 계산하면 애니메이션과 이펙트가 언젠가 어긋난다.
                    if (!playerSucceeded)
                    {
                        // ⚠ 상호 공격은 넉백이 0이라 그냥 두면 Parry로 읽히는데, 적은 막은 게 아니라 벴다.
                        //    Attacker.Player에서 Evade의 뜻이 이미 "플레이어가 맞았다"라 저작 규칙이 안 늘어난다(§7-4).
                        bool parried = !counterLanding && AttackerOf(r.template) != Attacker.Enemy && retreat <= 0f;
                        OnEnemyReacted?.Invoke(r.template, parried ? EnemyReaction.Parry : EnemyReaction.Evade, r.impactTime);
                    }

                    // 사슬의 마지막 타를 해결했는데 살아남았다 — 체력을 들고 가거나(잔여 삽입, Loop) 접는다(Linear·드릴).
                    // ⚠ 이 값은 완료 이전(노드 판정)에 확정돼 있어 ChartPlayer가 같은 완료 이벤트에서 읽어도
                    //   구독 순서와 무관하다 — 여기서 바꾸는 것은 이월이 꺼졌을 때(읽는 쪽이 없을 때)뿐이다.
                    if (r.cue.killOnSuccess && healthTracked)
                    {
                        bool drop = dropCarryPending;
                        dropCarryPending = false;

                        if (!drop && carryResidual && owed > 0 && AttackerOf(r.template) == Attacker.Player)
                        {
                            carrying = true;
                            RaiseHealth(EnemyHealthChange.Carry);
                        }
                        else
                        {
                            owed = 0;
                            carrying = false;
                            healthTracked = false;
                            RaiseHealth(EnemyHealthChange.Cleared);
                        }
                    }

                    // 관통으로 끝나는 패턴(커브 마지막 키가 음수)은 플레이어를 적 반대편에 세워 둔다.
                    // 축을 그대로 두면 BuildDuelPlan이 다음 자리를 '원래 앞'에 잡아
                    // 플레이어가 적을 관통해 되돌아온다 - playerShare가 1이라 어느 쪽에 설지는 축만이 정한다.
                    //
                    // ⚠ 비우지 않고 뒤집는다. 계획은 임팩트보다 이르게 잡히므로(완료 = 마지막 노드,
                    //    임팩트는 goodWindow 뒤) 비우면 '아직 관통 전'인 위치에서 축이 재파생돼 증상이 그대로 남는다.
                    //    뒤집으면 ResolveAxis가 관통 전/후 어느 쪽에서 물어도 같은 답을 준다.
                    //
                    // ⚠ 성패를 안 본다. 사슬(killOnSuccess = false)의 성공도 상대가 살아남아 증상이 같다.
                    //    처치 분기에는 안 넣는다 - 상대가 바뀌면 BuildDuelPlan이 이미 previousAxis를 비운다.
                    if (opponent == duelAxisOwner && r.template != null && r.template.DuelCurveEndsBehind(r.nodeEndRel))
                        duelAxis = -duelAxis;
                }
            }

            // 이 확정이 곧 '다음 패턴이 판정 대상이 되는 순간'이다(CLAUDE.md §3 — 같은 프레임에 즉시 승계).
            // 승격 여부가 위에서 이미 반영됐으므로 currentOpponent가 언제나 정답이다.
            BindNextReservation();
        }

        /// <summary>
        /// 실패한 적이 물러날 거리. <b>다음 패턴의 창이 감당하면 회피, 아니면 0(= 제자리 패링)</b>이다.
        ///
        /// <para><b>왜 조건부인가</b>: 물러나면 플레이어가 다시 다가가야 하는데, 그 재접근은
        /// <see cref="TakeNearestTarget"/>를 안 거친다(같은 적이 유지되므로). 즉 거리를 창에 맞추는 규율이
        /// 빠져 있어 <b>창이 짧으면 그대로 늘어져 기어간다</b> — 실측 0.9 m/s, <see cref="cruiseSpeed"/>의 1/5.
        /// 창이 넉넉할 때만 물러나면 그 구간은 <c>cruiseSpeed</c>로 달려와 회피가 회피로 보이고,
        /// 짧은 구간은 제자리 공방이 된다. <b>음악이 정한 창이 곧 연출을 고른다.</b></para>
        ///
        /// <para><b>적이 공격자인 실패는 언제나 물러난다</b> — 그건 회피가 아니라 벤 뒤의 여파이고,
        /// 플레이어는 맞아서 어차피 피격 클립에 묶인다.</para>
        ///
        /// <para>다음 예약이 없으면(곡 공백) <b>물러나지 않는다.</b> 돌아올 사람이 없어 물러난 채로 남는다.</para>
        /// </summary>
        /// <summary>
        /// 이 길이의 사슬을 처치로 인정할 <b>최소 성공 타수</b>. 최소 1 — 마지막 타는 언제나 성공해야 한다
        /// (빗나간 임팩트에 절단을 붙이면 그 순간 적은 패링·회피 모션 중이라 처치 연출이 걸릴 자리가 없다).
        ///
        /// <para>비사슬 엔트리는 길이가 1이라 어느 비율에서도 1을 돌려준다 — <b>기존 채보에 회귀가 없다.</b></para>
        ///
        /// <para><b>⚠ 그 말이 성립하려면 카운터가 사슬 경계에서 접혀야 한다.</b> 여기 들어오는 <c>chainLength</c>는
        /// "지금 사슬에서 해결한 엔트리 수"이고, 그 사슬은 <c>killOnSuccess = true</c>인 엔트리에서 끝난다 —
        /// 처치하지 못한 채 끝났더라도 마찬가지다(<see cref="ResolveReservation"/>). 상대가 살아 있는 동안 계속 누적하면
        /// 실패 하나가 다음 <b>길이 1</b> 엔트리의 요구치를 2로 올려 성공해도 안 죽는다.</para>
        /// </summary>
        private bool KillsNow(Reservation r, bool playerSucceeded)
        {
            // 체력이 없는 교전(드릴·디버그)은 예전 처치식 그대로다.
            if (!healthTracked) return playerSucceeded;

            // 방어 엔트리가 처치 엔트리면 체력과 성공 둘 다 본다(예전 조건 유지).
            if (AttackerOf(r.template) == Attacker.Enemy) return owed == 0 && playerSucceeded;

            // ⚠ AllCorrect를 안 본다 — 오답 인덱스를 스치면 거짓이 되지만 노트는 다 맞혔을 수 있다.
            return owed == 0;
        }

        /// <summary>
        /// 이 패턴이 물러날 거리. 패턴이 값을 들고 있으면 그것을, 없으면(음수) 디렉터 기본값을 쓴다.
        /// <b>거리만 갈아끼운다</b> - 물러날지 말지의 판단은 <see cref="ResolveRetreatDistance"/>가 그대로 든다.
        /// </summary>
        private float RetreatDistanceOf(Pattern template) =>
            template != null && AttackerOf(template) == Attacker.Enemy && template.RetreatDistance >= 0f
                ? template.RetreatDistance
                : failRetreatDistance;

        private float ResolveRetreatDistance(Reservation r, bool playerSucceeded)
        {
            float retreat = RetreatDistanceOf(r.template);

            // 적이 공격자인 패턴: 성공(패링당함)은 제자리에서 젖혀지기만 하고 밀려나지 않는다 — 넉백은 삭제됐다.
            // 실패는 벤 뒤의 여파라 그대로 물러난다. 둘 다 회피가 아니므로 창을 보지 않는다.
            if (AttackerOf(r.template) == Attacker.Enemy) return playerSucceeded ? 0f : retreat;

            // 여기부터는 전부 Attacker.Player다 — 적이 안 휘두른 패턴이고, 결말이 어느 쪽이든 제자리에 선다.
            //
            // 실패가 0인 이유가 핵심이다. 플레이어의 베기는 미스가 나도 취소되지 않고 임팩트까지 나가므로
            // (CharacterActionPlayer.HandleJudgeTargetFirstMiss), 적이 물러나면 닿고 있는 칼을 두고
            // 혼자 뒷구르기하는 그림이 된다. 거리 0이 곧 패링이라는 규칙은 EnemyView.Resolve의 parried 식에
            // 이미 있고 reactionClip 선택식도 그 값을 보고 Pattern.EnemyParry를 고른다 — 그림에 새 코드가 0줄이다.
            //
            // 성공(사슬 중간)이 0인 이유는 다르다. 물러나면 재접근이 TakeNearestTarget를 안 거쳐
            // 거리가 창에 안 맞춰지고, 사슬은 그 구간을 매 타격 반복하게 된다(docs/FailConverge/).
            //
            // 예전에는 실패만 다음 패턴의 창을 재서 회피와 패링을 갈랐다. 그 전제가 "플레이어가 헛스윙한다"였고
            // 지금은 참이 아니다 — 덤으로 연타와 상호 공격이 각자 건너뛰던 분기가 여기 흡수된다.
            return 0f;
        }

        /// <summary>
        /// 처치할 때 쓸 절단 산출물. <b>적 종류가 유일한 소유자다.</b>
        ///
        /// <para>시체 프리팹 안에는 그 적의 스켈레톤 사본이 들어 있어 세트는 원리적으로 적 모델을 넘나들 수 없다.
        /// 패턴에도 두면 "세트는 패턴이 고르고 죽는 적은 링에서 고른다"가 되어 모델이 어긋난다 —
        /// 리그가 같고 메쉬만 다르면 경고도 안 뜨고 엉뚱한 몸이 갈라진다.
        /// 프리팹을 소유한 쪽에 두어 그 상태를 <b>표현 불가능</b>하게 만든다.</para>
        ///
        /// <para><b>어느 각도로 갈라지는가는 패턴의 스윙이 정한다.</b> 정의가 각도별 세트를 배열로 들고,
        /// 패턴은 자기 <c>playerAttack</c> 임팩트 프레임에서 유도된 평면(<see cref="Pattern.BladePlane"/>)만
        /// 든다 — 세트를 키가 아니라 <b>기하</b>로 고르므로 저작 필드가 0개이고, 근처 각도가 이미 구워져
        /// 있으면 굽기 없이 재사용된다.</para>
        ///
        /// <para>패턴에 평면이 없거나 후보가 하나도 없으면 <b>기존 단일 필드 그대로</b>다 — 어느 한쪽만
        /// 이관해도 안전하다.</para>
        /// </summary>
        /// <summary>콤보 전체 면 세트로 인정할 최대 점수 — 굽기 툴의 재사용 기준(15)과 같다(docs/ComboAllCuts).</summary>
        public const float ComboAllMaxScore = 15f;

        private SliceSet ResolveDeathSet(Reservation r)
        {
            if (r.opponent == null || r.opponent.Definition == null) return null;

            var definition = r.opponent.Definition;

            // 마지막 키 베기가 마무리였으면 그 변주의 평면으로 고른다. 특별 처치는 결정타(패턴의 평면) 그대로다.
            // 콤보를 전부 정타로 쳤으면 노드 전체 칼질의 면으로 한꺼번에 갈라진다(docs/ComboAllCuts). 못 고르면 아래로 내려간다.
            if (!r.SoloFinisherClip && r.allMatched && r.lastNodeLanded && r.template != null && r.template.HasCombo)
            {
                var allPlanes = r.template.ComboAllPlanesFor(definition);
                var allSet = allPlanes != null ? MatchDeathSet(definition, allPlanes) : null;
                // 가장 가까운 세트가 그 면으로 구운 것이 아니면(세트 삭제·굽기 실패) 버린다 — 상한이 없으면 엉뚱한 세트가 이긴다(QA BUG-1).
                if (allSet != null && SliceMatch.ScoreSet(allPlanes, allSet.MatchPlanes, slicePositionWeight) <= ComboAllMaxScore) return allSet;
            }

            // 방어 변주는 절단면이 없다 — 패턴 평면으로(docs/KeyGuard D5).
            var keyVariant = !r.SoloFinisherClip && AttackerOf(r.template) == Attacker.Player ? r.lastVariant : null;
            var keyPlanes = keyVariant?.PlanesFor(definition);
            var set = keyPlanes != null
                ? MatchDeathSet(definition, keyPlanes)
                : MatchDeathSet(definition, r.template);

            return set != null ? set : definition.DeathSliceSet;
        }

        /// <summary>
        /// 스윙에 가장 가까운 각도로 구워진 세트. 못 고르면 null(호출부가 폴백한다).
        ///
        /// <para><c>ponytail:</c> 처치마다 후보 배열을 선형 순회한다. 후보가 4~6개라 무시할 비용이고,
        /// 수십 개로 늘면 정의별로 평면 배열을 캐시한다.</para>
        /// </summary>
        private SliceSet MatchDeathSet(EnemyDefinition definition, Pattern template)
        {
            if (template == null || !template.HasBladePlane) return null;
            return MatchDeathSet(definition, new[] { template.BladePlane });
        }

        /// <summary>
        /// 절단면 여러 장끼리 비교한다(<see cref="SliceMatch.ScoreSet"/>, docs/KeySlashTool D16) —
        /// 패턴의 한 장은 길이 1 배열이라 예전 점수와 같다.
        /// </summary>
        private SliceSet MatchDeathSet(EnemyDefinition definition, SlicePlane[] bladePlanes)
        {
            var sets = definition.DeathSliceSets;
            if (sets == null || sets.Count == 0) return null;

            SliceSet best = null;
            float bestScore = float.MaxValue;

            foreach (var candidate in sets)
            {
                // 평면이 없는 세트는 비교할 값이 없다 — 획만 그어 구운 것들이다.
                if (candidate == null || !candidate.IsUsable || !candidate.HasBakedBladePlane) continue;

                float score = SliceMatch.ScoreSet(bladePlanes, candidate.MatchPlanes, slicePositionWeight);
                if (score >= bestScore) continue;

                bestScore = score;
                best = candidate;
            }

            return best;
        }

        /// <summary>
        /// 처치. <b>죽는 연출을 기다리지 않는다</b> — 죽는 적은 그 자리에 버려두고 즉시 다음 상대로 넘어간다.
        /// 무쌍 감각의 핵심이 이거다(베고 뒤도 안 돌아본다).
        ///
        /// <para>다만 <b>연출은 기다린다</b>(<see cref="PendingKill"/>). 상대 전환·링 보충은 여기서 즉시 하고,
        /// 사망 클립을 임팩트에 정렬해 재생한 뒤 <b>임팩트 프레임</b>에 갈라짐을 예약한다 —
        /// 칼이 지나가는 그 순간 갈라진다. 클립 유무와 무관하게 같은 시각이다.</para>
        /// </summary>
        private void KillOpponent(EnemyView opponent, SliceSet set, float impactTime, ClipAlignment death)
        {
            opponent.MarkDying();

            // 절단 시각은 배속을 아는 쪽(뷰)이 계산한다 — 여기서 따로 추정하면 두 값이 갈라진다.
            float burstTime = opponent.AssignDeath(death, impactTime, maxAttackSpeed);

            pendingKills.Add(new PendingKill { opponent = opponent, set = set, burstTime = burstTime });

            OnEnemyKilled?.Invoke(opponent);

            if (currentOpponent == opponent) currentOpponent = null;

            // 하나 죽었으니 하나 보충한다 — 단, <b>총원을 넘기지 않는다</b>(docs/CombatLegibility).
            // ⚠ 첫 조건이 "잔여 0"을 지키는 전부다: 총원을 다 태우면 보충이 멈춰 인원이 0까지 마르고,
            //   마무리 실루엣(§14)이 터지는 프레임에 적이 없다. 무리 모델의 무한 보충(사망 1 : 스폰 1)이 아니다.
            // ⚠ 처치가 동시에 여럿이 되면 이 자리가 N번 불린다 — 조건이 매 호출 재평가되므로 식은 그대로 맞다.
            if (CanSpawnMore()) SpawnIntoStage();

            ReleaseCurrentOpponent();
        }

        /// <summary>
        /// 히트스톱을 <b>아직 안 터진 죽는 적 전부</b>에 전달한다. 보통 한 명이지만, 연속 처치 구간에서
        /// 앞선 적이 아직 쓰러지는 중일 수 있다 — 화면에서 같이 멈춰야 이음매가 안 생긴다.
        ///
        /// <para><b>반환된 절단 시각을 반드시 되받아 쓴다.</b> 절단은 임팩트 그 순간이라 정지 시간만큼
        /// 뒤로 밀리는데, 갱신을 빠뜨리면 <b>멈춘 프레임에 그대로 갈라져 정지가 안 보인다.</b></para>
        /// </summary>
        public void ApplyHitStop(float duration, bool pushBurst = true)
        {
            for (int i = 0; i < pendingKills.Count; i++)
            {
                var pending = pendingKills[i];
                if (pending.opponent == null) continue;

                pending.burstTime = pending.opponent.ApplyHitStop(duration, pending.burstTime, pushBurst);
            }

            // 살아남은 상대(사슬 중간 타격)도 같이 언다. 안 그러면 플레이어만 멈추고 적 리액션만 흐른다.
            // 죽는 중이면 위 순회가 이미 얼렸고 뷰의 hitStopped 가드가 두 번째 호출을 막는다.
            // ⚠ 교전 중인 적은 전부 얼린다 — 하나만 멈추면 나머지가 그 창 동안 계속 젖혀진다.
            currentOpponent?.ApplyHitStop(duration, 0f, pushBurst);
            foreach (var view in engagedOpponents)
            {
                if (view != null && view != currentOpponent) view.ApplyHitStop(duration, 0f, pushBurst);
            }
        }

        /// <summary>사망 클립이 끝난 예약을 실행한다. 여기서야 적이 실제로 갈라진다.</summary>
        private void TickPendingKills()
        {
            float now = Time.time;

            for (int i = pendingKills.Count - 1; i >= 0; i--)
            {
                var pending = pendingKills[i];
                if (now < pending.burstTime) continue;

                pendingKills.RemoveAt(i);
                ExecuteKill(pending);
            }
        }

        private void ExecuteKill(PendingKill pending)
        {
            var opponent = pending.opponent;
            if (opponent == null) return;

            OnEnemyBurst?.Invoke(opponent);

            var set = pending.set;

            // 스킨드 세트 — 시체 프리팹으로 통째로 교체하고 산 적은 풀로 반납한다.
            if (set != null && set.Skinned && set.IsUsable)
            {
                SwapToCorpse(opponent, set);
                return;
            }

            // 정적 프록시 — 기존 경로(조각 프리팹 N개를 대여해 뷰가 갈라뜨린다).
            var spawned = new List<SlicePiece>();
            if (set != null && set.IsUsable)
            {
                for (int i = 0; i < set.PieceCount; i++)
                {
                    var go = pool.Rent(set.PiecePrefabs[i], set.MaxPoolSize);
                    if (go == null) continue;

                    var piece = go.GetComponent<SlicePiece>();
                    if (piece == null) piece = go.AddComponent<SlicePiece>();
                    spawned.Add(piece);
                }
            }

            // 조각을 빌려 온 세트를 그대로 넘긴다 — 뷰가 다시 조회하면 조각과 배치가 다른 세트에서 나온다.
            opponent.Kill(set, spawned, scatterSpeed, scatterSpin, pieceLayer);
            debris.Add(new Debris { pieces = spawned, view = opponent, time = Time.time });
        }

        /// <summary>
        /// 산 적 → 시체 교체. <b>산 적은 여기서 풀로 돌아간다</b> —
        /// 시체가 자기 스켈레톤을 갖기 때문에 원본 인스턴스를 붙잡아 둘 이유가 없다.
        /// </summary>
        private void SwapToCorpse(EnemyView opponent, SliceSet set)
        {
            var go = pool.Rent(set.CorpsePrefab, set.MaxPoolSize);
            if (go == null)
            {
                ReleaseEnemy(opponent);
                return;
            }

            var corpse = go.GetComponent<CorpseView>();
            if (corpse == null)
            {
                Debug.LogWarning($"[EnemyDirector] '{set.name}'의 시체 프리팹에 CorpseView가 없습니다. 다시 구우세요.", set);
                pool.Release(go);
                ReleaseEnemy(opponent);
                return;
            }

            var source = opponent.SourceSkinned;
            corpse.AdoptPose(opponent.transform, source != null ? source.bones : null);

            // 색만 다른 종류(H-3) — 시체 세트는 한 벌이라 조각에도 같은 바꿔치기를 건다.
            var kind = opponent.Definition;
            if (kind != null && kind.HasMaterialSwaps) corpse.RemapMaterials(kind.Remap);
            corpse.Burst(scatterSpeed, scatterSpin, pieceLayer, frozenMeshPool, keepRootSkinnedForRagdoll);

            // 절단면 출혈. 발생면은 조각 메쉬의 캡 서브메쉬가 그대로 준다 — 평면도 좌표계도 안 본다.
            corpse.Bleed(bleedPrefab, pool, bleedPoolSize);

            // 칼을 놓는다 — 산 적이 풀로 돌아가기 전에(H-5). 바닥은 무대 높이(무대 원 안은 평면, §13).
            var weapon = opponent.DropWeapon(Center.y);
            if (weapon != null) corpse.AddDissolveExtras(weapon.Renderers);

            corpses.Add(new Corpse { view = corpse, prefab = set.CorpsePrefab, time = Time.time, weapon = weapon });

            ReleaseEnemy(opponent);
        }

        /// <summary>
        /// 접수해 둔 것을 전부 버린다 — cue · 토큰 · 예약 · 투사체 · 대기 중인 교체.
        /// <b>무대는 그대로 둔다</b>(적을 소멸시키지 않는다).
        ///
        /// <para><b>큐만 비우는 호출이 따로 있기 때문이다</b> — 튜토리얼 드릴의 실패 재시도는
        /// 아직 판정되지 않은 패턴들을 <c>PatternHandler</c>에서 걷어내는데, 그것들의 예약은
        /// <b>완료 이벤트가 영영 안 와서 FIFO 앞머리에 남는다</b>. 그대로 두면 다음 그룹의 완료가
        /// 남의 예약을 해소해 <c>killOnSuccess</c>가 한 칸씩 밀린다.</para>
        /// </summary>
        public void CancelPending()
        {
            pendingCues.Clear();
            pendingTokens.Clear();
            reservations.Clear();
            projectileDirector?.ClearAll();

            // 대기 중인 교체 예약도 버린다 — 안 그러면 곡이 끝난 뒤에 적이 갈라진다.
            foreach (var pending in pendingKills)
            {
                if (pending.opponent != null) ReleaseEnemy(pending.opponent);
            }
            pendingKills.Clear();
        }

        private void HandleAllCleared()
        {
            CancelPending();
            DissolveAll();

            // 곡 정리 — 교전 체력도 접는다(체력 바가 이것을 듣고 꺼진다).
            owed = healthMax = 0;
            healthTracked = false;
            carrying = false;
            dropCarryPending = false;
            pendingHealthSet = null;

            // 남은 표시가 곡 뒤에 새어 나오면 안 된다 — 버리고 즉시 낸다(Plan D-5).
            healthDisplayQueue.Clear();
            lastHealthShowAt = float.NegativeInfinity;
            RaiseHealth(EnemyHealthChange.Cleared);
        }

        /// <summary>
        /// 지금 무대에 있는 <b>적 쪽 오브젝트 루트 전부</b>를 모은다 — 살아 있는 적 · 현재 상대 ·
        /// 아직 안 터진 죽는 적 · 시체 · 흩어진 조각.
        ///
        /// <para>화면 전체를 다시 칠하는 연출(<see cref="FinaleSilhouetteDirector"/>)이 쓴다.
        /// <b>적이 어디에 몇이나 있는지는 이 클래스만 안다</b>는 규율을 유지하기 위해 여기 둔다 —
        /// 바깥에서 씬을 훑으면 풀에 잠들어 있는 인스턴스까지 걸린다.</para>
        ///
        /// <para>비우지 않고 <b>덧붙인다</b>(호출부가 플레이어를 먼저 넣는다). 중복은 안 거른다 —
        /// 레이어 대입은 멱등이라 두 번 걸려도 결과가 같다.</para>
        ///
        /// <para><b>⚠ 흩어진 절단 조각은 여기 없다.</b> <c>SlicePiece.Launch</c>가 부모에서 떼면서
        /// <c>pieceLayer</c>로 올리므로 <b>이미 전용 레이어에 있다</b> — 실루엣 패스의 LayerMask에
        /// 그 레이어를 같이 넣으면 스왑 없이 따라온다. 여기서 모으려 하면 시체에서 떨어져 나온
        /// 조각을 되짚어야 하고, 그 목록은 아무도 안 들고 있다.</para>
        /// </summary>
        public void CollectActorRoots(List<Transform> into)
        {
            if (into == null) return;

            foreach (var e in ring) if (e != null) into.Add(e.transform);
            if (currentOpponent != null) into.Add(currentOpponent.transform);
            foreach (var view in engagedOpponents)
            {
                if (view != null && view != currentOpponent) into.Add(view.transform);
            }

            // 죽는 중이지만 아직 안 갈라진 적 — 화면에는 아직 온전한 몸으로 서 있다.
            foreach (var pending in pendingKills)
                if (pending.opponent != null) into.Add(pending.opponent.transform);

            // 시체 루트. 날아간 조각은 위 이유로 제외되고, 남아 있는 조각은 이 서브트리에 있다.
            foreach (var corpse in corpses)
                if (corpse.view != null) into.Add(corpse.view.transform);
        }

        /// <summary>곡이 끝났을 때 남은 적을 소멸시킨다. <b>절단이 아니다</b> — 베지 않았으니 갈라지면 안 된다.</summary>
        public void DissolveAll()
        {
            foreach (var e in ring) e?.Dissolve(dissolveDuration, dissolveMaterial);
            currentOpponent?.Dissolve(dissolveDuration, dissolveMaterial);
            foreach (var view in engagedOpponents)
            {
                if (view != null && view != currentOpponent) view.Dissolve(dissolveDuration, dissolveMaterial);
            }
        }

        /// <summary>소멸 연출까지 전부 끝났는지. 스테이지 종료 신호를 낼 시점 판단에 쓴다.</summary>
        public bool StageCleanupFinished
        {
            get
            {
                foreach (var e in ring)
                {
                    if (e != null && !e.DissolveFinished) return false;
                }

                if (currentOpponent != null && !currentOpponent.DissolveFinished) return false;
                foreach (var view in engagedOpponents)
                {
                    if (view != null && !view.DissolveFinished) return false;
                }

                return true;
            }
        }

        private Reservation Find(int token)
        {
            foreach (var r in reservations)
            {
                if (r.token == token) return r;
            }

            return null;
        }

        // ── 루프 ────────────────────────────────────────────────────────────────

        void Update()
        {
            TickHealthSet();
            TickGuardAttacks();
            TickHealthDisplay();
            RecycleDissolved();
            RecycleDebris();
            RecycleCorpses();
            EnforcePieceBudget();
            TickEntrance();
            TickWander();
        }

        /// <summary>
        /// 절단은 <b>LateUpdate</b>에서 판정한다. 절단 시각과 히트스톱 발사 시각이 <b>같은 임팩트 프레임</b>이라
        /// 둘 다 <c>Update</c>에 있으면 스크립트 실행 순서에 따라 <b>정지가 걸리기 전에 몸이 갈라진다</b>.
        /// <c>HitStopDirector.Fire</c>가 <c>Update</c>에서 <c>burstTime</c>을 밀고 난 뒤 여기서 보게 만든다.
        /// </summary>
        void LateUpdate()
        {
            TickPendingKills();
            TickSeparation();
        }

        // ── 불가침 캡슐 (docs/ActorSeparation) ──────────────────────────────────

        /// <summary>
        /// <b>불가침 캡슐</b>(플레이어 원 · 현재 상대 원 · 둘을 잇는 통로) 안에 들어온
        /// <b>자유로운</b> 적을 밖으로 민다.
        ///
        /// <para><b>⚠ LateUpdate여야 한다.</b> <c>Update</c>에 두면 <c>EnemyView.TickMove</c>·
        /// <c>PlayerCombatMover</c>의 보간과 스크립트 실행 순서가 보장되지 않아
        /// 밀어낸 값이 <b>같은 프레임 lerp에 덮인다</b>.</para>
        ///
        /// <para><b>⚠ 미는 것은 적뿐이다.</b> 플레이어 위치는 도착 시각과 거리 커브가 소유한다 —
        /// 밀면 저작한 임팩트 간격이 어긋나 칼이 빗나간다(§6 임팩트 정렬).</para>
        ///
        /// <para><b>⚠ 현재 상대는 캡슐의 <u>끝점</u>이지 위반자가 아니다.</b> 자기 영역에 자기가 걸릴 수 없다.
        /// 게다가 거리 커브의 음수 구간은 <b>관통이 의도</b>다(§11-9).</para>
        ///
        /// <para>상대가 없으면 두 끝점이 같아져 <b>그대로 원</b>이 된다 — 분기를 두지 않는다.</para>
        /// </summary>
        private void TickSeparation()
        {
            // 통로의 반대편 끝. 상대가 없으면 플레이어 자신 = 캡슐이 원으로 무너진다.
            // ⚠ Destination이 아니라 transform.position이다 — 통로는 '지금 화면에 있는 선'이다.
            Vector3 player = PlayerPosition;

            // ⚠ 교전이 여럿이면 캡슐도 여럿이다 — 통로마다 한 번씩 민다.
            //   SeparationPush가 선분 단위라 호출을 N번 하면 되고 새 수학이 0개다.
            if (engagedOpponents.Count == 0)
            {
                PushOut(player, currentOpponent != null ? currentOpponent.transform.position : player);
                return;
            }

            foreach (var view in engagedOpponents)
            {
                if (view != null) PushOut(player, view.transform.position);
            }
        }

        /// <summary>
        /// <paramref name="spot"/> 주위를 <b>한 번</b> 비운다. 캡슐이 점으로 무너진 특수해다(<c>a == b</c>).
        ///
        /// <para><b>왜 도착 시점이 아니라 출발 시점인가</b>: 회피 구르기는 원호를 도는 데 시간이 걸린다.
        /// 출발할 때 비우면 <b>플레이어가 도착하기 전에</b> 적이 비켜서 있다 —
        /// 도착 후에 밀면 겹친 프레임이 이미 화면에 나온 뒤다.</para>
        ///
        /// <para><b>왜 한 번으로 충분한가</b>: 밀린 적은 idle이라 아무도 그 위치를 대입하지 않는다
        /// (<see cref="PushOut"/>과 같은 근거).</para>
        /// </summary>
        public void ClearSpot(Vector3 spot) => PushOut(spot, spot);

        /// <summary>
        /// 이 자리가 <b>플레이어–현재 상대 통로</b> 안이면 밖으로 밀어낸 자리를 돌려준다.
        /// 적을 미는 것이 아니라 <b>자리를 고른다</b>는 점만 <see cref="PushOut"/>과 다르고,
        /// 통로의 정의와 밀어내는 식은 그대로 공유한다(<see cref="EnemyRing.SeparationPush"/>).
        ///
        /// <para><b>왜 필요한가</b>: 매 프레임 이격은 <c>IsIdle</c>인 적만 민다 —
        /// 클립을 예약한 적(기습자)은 <b>설계상 면제</b>다(찌르러 온 적을 밀어내면 칼이 빗나간다).
        /// 그래서 그런 적은 <b>서기 전에</b> 통로를 피해야 하고, 그 유일한 지점이 자리를 정하는 순간이다.</para>
        ///
        /// <para>상대가 없으면 두 끝점이 같아져 <b>플레이어 원</b>으로 무너진다 — 분기를 두지 않는다.</para>
        /// </summary>
        public Vector3 KeepOutOfDuelLane(Vector3 spot)
        {
            if (separationRadius <= 0f) return spot;

            Vector3 player = PlayerPosition;
            Vector3 opponent = currentOpponent != null ? currentOpponent.transform.position : player;

            Vector3 push = EnemyRing.SeparationPush(spot, player, opponent, separationRadius);
            return push == Vector3.zero ? spot : ClampToStage(spot + push);
        }

        /// <summary>
        /// 선분 <paramref name="a"/>–<paramref name="b"/>의 캡슐에서 자유로운 적을 밀어낸다.
        /// <b>이 루프가 이격의 유일한 구현이다</b> — 매 프레임 통로(<see cref="TickSeparation"/>)와
        /// 일회성 자리 비우기(<see cref="ClearSpot"/>)가 같은 몸통을 쓴다.
        ///
        /// <para>밀린 값이 <b>살아남는 이유</b>: 대상이 <c>IsIdle</c>이라 이동 보간(<c>TickMove</c>)이 꺼져 있고,
        /// 배회는 <c>transform.position +=</c> 증분 경로라 외부 변위를 덮지 않는다.</para>
        /// </summary>
        private void PushOut(Vector3 a, Vector3 b)
        {
            if (separationRadius <= 0f) return;

            for (int i = 0; i < ring.Count; i++)
            {
                var view = ring[i];

                // ⚠ 교전 중인 적은 캡슐의 끝점이지 위반자가 아니다 — 자기 영역에 자기가 걸릴 수 없다.
                //   여럿이 되면 IsEngaged가 그만큼 더 빠진다(docs/CombatLegibility).
                if (view == null || IsEngaged(view)) continue;

                // IsIdle 하나로 사망중·공격예약·리액션·이동중이 전부 걸린다. 새 판정을 만들지 않는다.
                if (!view.IsIdle) continue;

                Vector3 push = EnemyRing.SeparationPush(view.transform.position, a, b, separationRadius);
                if (push == Vector3.zero) continue;

                view.transform.position = ClampToStage(view.transform.position + push);
            }
        }

        /// <summary>
        /// 이격으로 무대를 벗어난 자리를 경계에 붙인다. <b>이것만 막는다</b> —
        /// 무대 밖 적은 <c>TakeNearestTarget</c>의 후보 판정과 카메라 프레이밍을 동시에 흔든다.
        /// 나머지 표류(집결지에서 조금 벗어남)는 다음 배회·재배치가 흡수한다.
        /// </summary>
        private Vector3 ClampToStage(Vector3 position)
        {
            Vector3 fromCenter = Vector3.ProjectOnPlane(position - Center, Vector3.up);
            if (fromCenter.magnitude <= stageRadius) return position;

            Vector3 clamped = Center + fromCenter.normalized * stageRadius;
            clamped.y = position.y;
            return clamped;
        }

        private void ReleaseEnemy(EnemyView view)
        {
            // ⚠ 자리·후보·교전 목록에서 먼저 뺀다 — 안 빼면 다음 대여가 예전 자리·후보 자격을 물려받거나
            //   이미 죽은 적이 교전 중으로 남는다(§11-8 아웃라인과 같은 함정).
            homes.Remove(view);
            pinnedHomes.Remove(view);
            if (view == standbyOpponent) standbyOpponent = null;
            engagedOpponents.Remove(view);

            view.ResetState();

            // 탐색 씬에 서 있던 적(docs/ExploreCombat)은 풀에서 나온 게 아니다 — 파괴하지 않고 끈다(재생성이 다시 켠다).
            if (view.GetComponent<PooledInstance>() == null)
            {
                view.gameObject.SetActive(false);
                return;
            }

            pool.Release(view.gameObject);
        }

    }

}
