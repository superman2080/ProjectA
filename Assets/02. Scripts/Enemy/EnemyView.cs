using System.Collections.Generic;
using PatternSpace;
using SliceSpace;
using UnityEngine;

namespace EnemySpace
{
    /// <summary>
    /// 적 하나의 뷰. 상태 전이는 <b>전부 시각 기반</b>(디렉터가 준 절대시각)이고 물리를 쓰지 않는다 —
    /// <see cref="SliceTargetView"/>와 같은 규율이다. 임팩트 시각에 <b>정확히</b> 닿아야 하기 때문.
    ///
    /// <para><b>공격 클립은 패턴이 준다</b>(<see cref="Pattern.EnemyAttack"/>). 임팩트 프레임이 <c>impactTime</c>에
    /// 오도록 시작 시각·배속을 역산하며, 이 계산은 <see cref="ClipAlignment"/>에 있어 플레이어와 공유된다 —
    /// 그래서 <b>적 칼이 지나가는 순간 = 플레이어 칼이 지나가는 순간</b>이 구조적으로 성립한다.</para>
    /// </summary>
    public class EnemyView : MonoBehaviour
    {
        public enum Phase
        {
            Enter,      // 화면 밖 → 링
            RingIdle,   // 링에서 대기
            Engage,     // 링 → 결투 앵커
            Windup,     // 공격 모션 재생 중
            Recover,    // 리액션(KnockBack/Evade) 후 링 복귀
            Dying
        }

        [Header("Animator")]
        [SerializeField] private Animator animator;
        [Tooltip("공격 슬롯 스테이트 이름. 클립은 런타임에 주입된다.")]
        [SerializeField] private string attackStateName = "Attack";
        [Tooltip("공격 슬롯에 물려 있는 placeholder 클립.")]
        [SerializeField] private AnimationClip attackPlaceholder;
        [SerializeField] private string attackSpeedParam = "AttackSpeed";
        [Tooltip("사망 슬롯 스테이트 이름. 패턴이 준 사망 클립이 런타임에 주입된다.")]
        [SerializeField] private string deathStateName = "Death";
        [Tooltip("사망 슬롯에 물려 있는 placeholder 클립. 패턴에 사망 클립이 없으면 이게 그대로 재생된다(폴백).")]
        [SerializeField] private AnimationClip deathPlaceholder;
        [SerializeField] private string deathSpeedParam = "DeathSpeed";
        [Tooltip("죽으면서 결투 위치를 비켜 주는 거리(m). 다음 상대가 같은 자리로 들어오기 때문.\n" +
                 "루트 모션이 있는 사망 클립이면 0으로 둬서 끈다.")]
        [SerializeField] private float deathClearOffset = 0.6f;
        [SerializeField] private string idleStateName = "Idle";
        [Tooltip("이동 구간에만 드러낼 로코모션 스테이트. 기본 자세는 Idle이고 움직일 때만 여기로 바뀐다.")]
        [SerializeField] private string moveStateName = "Run";
        [Tooltip("이 거리(m) 이하로 움직이면 로코모션을 켜지 않는다 — 제자리에서 뛰는 것처럼 보이지 않게.")]
        [SerializeField] private float minMoveDistance = 0.3f;

        [Header("Wander")]
        [Tooltip("배회에 쓸 4방향 블렌드 스테이트. 비면 배회해도 자세가 안 바뀐다(미끄러짐).")]
        [SerializeField] private string walkStateName = "Walk";
        [Tooltip("블렌드 트리 파라미터. 이동 방향을 '자기 로컬 기준'으로 넣는다 — 플레이어를 바라본 채 옆으로 가면 X가 커진다.")]
        [SerializeField] private string moveXParam = "MoveX";
        [SerializeField] private string moveYParam = "MoveY";

        [Tooltip("Walk 스테이트의 Speed Multiplier 파라미터.\n" +
                 "⚠ 블렌드 가중치는 '어느 클립을 섞을지'만 정하고 발 속도는 안 바꾼다 —\n" +
                 "실제 이동 속도에 맞춰 여기를 몰지 않으면 발이 미끄러진다.")]
        [SerializeField] private string walkSpeedParam = "WalkSpeed";

        [Tooltip("걷기 클립이 배속 1일 때 실제로 나아가는 속도(m/s). 실측값을 넣는다.\n" +
                 "Walk 4종(Forward/Back/Left/Right) 전부 1.297 m/s로 측정됐다.")]
        [SerializeField] private float walkClipSpeed = 1.297f;

        [Tooltip("걷기 배속 상한. 궤도를 따라잡느라 잠깐 빨라질 때 발이 헛돌지 않게 자른다.")]
        [SerializeField] private float maxWalkSpeedScale = 1.8f;

        [Tooltip("블렌드 파라미터 감쇠(초). 0이면 방향 전환에서 발이 튄다.")]
        [SerializeField] private float wanderBlendDamp = 0.15f;

        [Tooltip("이동 속도 평활화 시상수(초). 프레임 단위 변위는 들쭉날쭉해서 그대로 임계값에 넣으면 진동한다.")]
        [SerializeField] private float speedSmoothing = 0.12f;

        [Tooltip("Idle → Walk 전환 속도(m/s). 아래 exit보다 커야 한다 — 히스테리시스.")]
        [SerializeField] private float walkEnterSpeed = 0.30f;

        [Tooltip("Walk → Idle 전환 속도(m/s). enter보다 작아야 경계에서 깜빡이지 않는다.")]
        [SerializeField] private float walkExitSpeed = 0.12f;

        [Tooltip("배회 Walk → Run 전환 속도(m/s). 걷기 배속 상한(walkClipSpeed × maxWalkSpeedScale ≈ 2.33)보다 조금 높게 —\n" +
                 "그 위는 걷기 클립으로 발을 못 맞춘다(docs/WanderCatchUp).")]
        [SerializeField] private float runEnterSpeed = 2.6f;

        [Tooltip("배회 Run → Walk 전환 속도(m/s). enter보다 작아야 경계에서 깜빡이지 않는다.")]
        [SerializeField] private float runExitSpeed = 2.0f;

        [Tooltip("Run 스테이트의 Speed Multiplier 파라미터. 결투 접근에서는 1로 되돌린다.")]
        [SerializeField] private string runSpeedParam = "RunSpeed";

        [Tooltip("달리기 클립이 배속 1일 때 실제로 나아가는 속도(m/s). Samurai_Run 실측 3.44.")]
        [SerializeField] private float runClipSpeed = 3.44f;

        [Header("Upper Body (배회 중 상체 고정)")]
        [Tooltip("배회 중 상체를 덮을 마스크 레이어 이름. 못 찾으면 이 기능만 조용히 꺼진다(배선 누락 규율).\n" +
                 "⚠ 왜 필요한가 — Walk 블렌드 트리의 WalkForward는 칼을 '한 손'으로, 나머지 _HS 셋은 '두 손'으로 잡는다.\n" +
                 "블렌드는 본 회전을 가중 평균하므로 대각선 이동에서 두 파지 사이의 어중간한 포즈가 나온다.\n" +
                 "상체를 클립 하나로 덮으면 파지가 섞일 수가 없다.")]
        [SerializeField] private string upperBodyLayerName = "Upper Body Layer";
        [SerializeField] private string upperBodyStateName = "UpperIdle";
        [Tooltip("UpperIdle 스테이트에 물려 있는 placeholder. 런타임에 아래 후보 중 하나로 교체된다.")]
        [SerializeField] private AnimationClip upperBodyPlaceholder;
        [Tooltip("배회에 들어갈 때마다 하나를 뽑는다(직전 것은 피한다). 비면 placeholder가 그대로 쓰인다.")]
        [SerializeField] private AnimationClip[] upperBodyIdleClips;

        [Tooltip("표적이 된 순간 취하는 경계 자세(Samurai_BlockIdle). 같은 상체 레이어에 얹는다.\n" +
                 "⚠ 이 클립은 배회 후보에서 자동으로 빠진다 - 비표적이 같은 자세를 쓰면\n" +
                 "  '가드 자세 = 지금 표적'이라는 뜻이 둘로 갈린다(docs/CombatLegibility).\n" +
                 "비우면 무연출(예전 동작 그대로).")]
        [SerializeField] private AnimationClip guardIdleClip;
        [Tooltip("상체 레이어 웨이트를 올리고 내리는 시간(초). 0이면 파지가 순간이동한다.")]
        [SerializeField] private float upperBodyBlendDuration = 0.18f;

        [Tooltip("결투 위치로 접근할 때의 이동 속도(m/s). 도착 시각까지 시간이 남으면 이 속도로 먼저 가서 선다.")]
        [SerializeField] private float moveSpeed = 3f;
        [Tooltip("리액션(피격·회피)이 로코모션에 덮이지 않게 지키는 시간(초). 리액션 클립 길이에 맞춘다.")]
        [SerializeField] private float reactionHoldDuration = 0.6f;

        [Tooltip("플레이어를 계속 바라보는 회전 속도(도/초). 0이면 시선 고정을 끈다.")]
        [SerializeField] private float gazeTurnSpeed = 360f;
        [Tooltip("패링당해 뒤로 밀려나는 리액션.")]
        [SerializeField] private string knockBackStateName = "KnockBack";
        [Tooltip("적이 공격자인 패턴을 플레이어가 실패했을 때(= 플레이어가 맞았다) 물러나는 리액션.")]
        [SerializeField] private string evadeStateName = "Evade";
        [Tooltip("플레이어가 공격자인 패턴을 실패했을 때 적이 막아내는 리액션. ⚠ 이 경로는 후퇴하지 않는다.")]
        [SerializeField] private string parryStateName = "Parry";
        [Tooltip("패링 스테이트의 Speed Multiplier 파라미터 이름. 애니메이터에 없으면 배속은 무시된다.")]
        [SerializeField] private string parrySpeedParam = "ParrySpeed";
        [Tooltip("패링 클립 배속. 1보다 작으면 느려진다.\n" +
                 "⚠ reactionHoldDuration이 '클립 길이 ÷ 이 값'보다 짧으면 끝나기 전에 로코모션이 덮는다.")]
        [SerializeField] private float parrySpeed = 1f;
        // Death 스테이트는 두지 않는다 — 처치 순간 렌더러를 끄거나 시체 프리팹으로 통째로 교체하므로
        // 클립이 재생될 프레임이 존재하지 않는다(예전엔 CrossFade 직후 렌더러를 꺼서 죽은 배선이었다).
        [SerializeField] private float crossFadeDuration = 0.12f;

        [Tooltip("연타 타격 리액션의 크로스페이드(초). 위 값보다 훨씬 짧아야 한다 — " +
                 "연타 간격이 0.15초 수준이라 기본값을 쓰면 젖혀지는 포즈가 한 번도 도착하지 못한다.")]
        [SerializeField] private float mashReactionCrossFade = 0.04f;

        [Header("Dissolve")]
        [Tooltip("소멸 셰이더의 노출 프로퍼티 이름. Assets/Shaders/Dissolve/Dissolve.shadergraph 기준.")]
        [SerializeField] private string dissolveProperty = "_Dissolve";

        private readonly DissolveSwap dissolveSwap = new DissolveSwap();

        // 등장 늘어남. 소멸의 쌍둥이라 스왑 인스턴스를 같이 쓴다 —
        // 죽는 것과 태어나는 것은 동시에 일어날 수 없고, DissolveSwap.Begin에 Active 가드가 이미 있다.
        private static readonly int WarpId = Shader.PropertyToID("_Warp");
        private static readonly int WarpAxisId = Shader.PropertyToID("_WarpAxisOS");
        private static readonly int WarpCenterId = Shader.PropertyToID("_WarpCenterOS");
        private static readonly int WarpSpanId = Shader.PropertyToID("_WarpSpan");
        private static readonly int WarpStretchId = Shader.PropertyToID("_WarpStretch");
        private static readonly int SphereCenterId = Shader.PropertyToID("_SphereCenterOS");
        private static readonly int SphereRadiusId = Shader.PropertyToID("_SphereRadiusOS");

        [Header("Highlight")]
        [Tooltip("강조(아웃라인) 중에 옮겨 놓을 레이어 이름. URP의 RenderObjects 피처가 이 레이어만 골라\n" +
                 "아웃라인 머티리얼로 한 번 더 그린다(Assets/Settings/PC_Renderer.asset).\n" +
                 "⚠ 레이어를 못 찾으면 강조 기능만 조용히 꺼진다(배선 누락 규율).")]
        [SerializeField] private string highlightLayerName = "AmbushOutline";

        [Header("Weapon Drop")]
        [Tooltip("처치(절단) 순간 떨어뜨릴 칼. 비우면 칼은 몸과 함께 사라진다(기존 동작).\n" +
                 "생성 시점에 이 칼의 사본을 하나 만들어 두고 그것을 떨어뜨린다 — 곡 도중 Instantiate 금지(§5). " +
                 "바닥 칼은 시체가 사라질 때 같이 사라진다(docs/TutorialScenario H-5).")]
        [SerializeField] private Transform droppedWeapon;

        private WeaponDrop weaponDrop;
        private Vector3 weaponPosition, weaponPrevPosition;

        /// <summary>현재 단계. 디렉터가 배정 가능 여부를 판단하는 데 쓴다.</summary>
        public Phase Current { get; private set; } = Phase.RingIdle;

        /// <summary>링 위 각도(도). 배치·다음 상대 선택의 기준값.</summary>
        public float RingAngle { get; set; }

        /// <summary>링 위 정위치(월드). 교전이 끝나면 여기로 돌아온다.</summary>
        public Vector3 RingPosition { get; set; }

        public EnemyDefinition Definition { get; private set; }

        private Transform bodyAnchor;

        /// <summary>
        /// 몸 중심 — 휴머노이드면 골반 본, 아니면 루트(카메라 프레이밍 <c>frameAtHips</c>와 같은 점).
        /// 포커스 링 묶음이 이 점을 둘러싼다(docs/KeySlashCombat D11). 처음 물을 때 한 번 찾는다.
        /// </summary>
        public Transform BodyAnchor
        {
            get
            {
                if (bodyAnchor != null) return bodyAnchor;

                var hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                bodyAnchor = hips != null ? hips : transform;
                return bodyAnchor;
            }
        }

        // 이동 스케줄 — 시작/도착 시각과 양 끝점만 들고 매 프레임 보간한다(적분 누적 없음).
        private Vector3 moveFrom;
        private Vector3 moveTo;
        private float moveStart;
        private float moveEnd;
        private bool moving;
        private bool wantsLocomotion;  // 이번 이동이 걸어갈 만한 거리인가
        private float reactionUntil;   // 이 시각까지는 리액션이 애니메이터를 점유한다

        // 늦춰 시작할 키 베기 반응(docs/KeySlashStartPlayback D4). 하나만 든다 — 새 예약이 덮는다.
        private ClipAlignment pendingKeyReaction;
        private float pendingKeyReactionSpeed;
        private float pendingKeyReactionAt;
        private float reactionUntilBeforePending;   // 대기를 걸기 전의 잠금 — 취소하면 이것으로 되돌린다(앞선 재생의 잠금을 살린다)

        // 현재 구간 뒤에 이어 붙는 구간(하나). 후퇴가 끝난 뒤 접근을 잇는 데 쓴다.
        private bool hasQueuedMove;
        private Vector3 queuedTo;
        private Vector3 queuedFace;
        private float queuedEnd;

        private float retreatUntil;    // 실패 후퇴가 진행 중인 시각까지
        private bool retreating => Time.time < retreatUntil;

        /// <summary>
        /// 이 적이 <b>결국 서 있게 될 곳</b>. 이동 중이면 최종 목적지, 아니면 현재 위치.
        ///
        /// <para>결투 계획은 이 값으로 세워야 한다 — 배정 순간 적이 이동 중이면(후퇴·대기석 진입·링 등장)
        /// <c>transform.position</c>은 <b>곧 떠날 위치</b>라, 그걸로 중점을 잡으면 플레이어가 엉뚱한 데로 간다.
        /// 특히 후퇴에서는 "둘 다 제자리"로 계산되어 플레이어가 아예 안 붙는다.</para>
        /// </summary>
        public Vector3 Destination
        {
            get
            {
                if (hasQueuedMove) return queuedTo;
                return moving ? moveTo : transform.position;
            }
        }
        private Transform gazeTarget;  // 링에서 대기하는 동안 계속 바라볼 대상(플레이어)

        // 회전 스케줄. 이동과 같은 규율.
        private Quaternion faceFrom;
        private Quaternion faceTo;

        // 공격 예약.
        private ClipAlignment pendingAttack;
        private float pendingImpactTime;
        private float pendingScheduleStart;
        private float pendingMaxSpeed = 2.5f;
        private bool pendingIsFeint;   // 견제는 닿지 않는 동작이라 배속 클램프가 경고 대상이 아니다
        private bool hasPendingAttack;
        private bool attackStarted;

        // 리액션 예약. 공격 예약과 나눈다 — 리액션은 이 패턴의 임팩트에 걸리고,
        // 사슬에서는 다음 패턴의 견제 예약이 이미 그 자리에 들어와 있다(둘이 동시에 산다).
        private ClipAlignment pendingReaction;
        private float pendingReactionStart;
        private bool hasPendingReaction;

        // Attack 슬롯에 마지막으로 건 배속. 히트스톱 해제가 되돌릴 값이다.
        private float lastAttackSpeed = 1f;

        // 합의 따라잡기 배속을 원래 배속으로 되돌릴 시각(= 합의 Impact). 0이면 없음.
        private float exchangeRestoreAt;
        private float exchangeRestoreSpeed;

        // 사망 재생 스냅샷 — 히트스톱 캐치업이 "지금까지 소비한 클립 초"를 역산하는 데 쓴다.
        private float deathSpeed;
        private float deathDur;

        // 히트스톱. 정지 중에는 해당 슬롯의 배속이 0이고, 해제 시각에 원래 배속으로 이어 붙인다.
        private bool hitStopped;
        private float hitStopReleaseTime;

        /// <summary>히트스톱이 어느 배속을 얼렸는가. 해제할 때 되돌릴 값이 갈린다.</summary>
        private enum FrozenSlot { Death, Attack }
        private FrozenSlot hitStopFroze;

        // 소멸.
        private float dissolveStart;
        private float dissolveDuration;
        private bool dissolving;

        // 등장 늘어남. <b>구간이 셋</b>이다 — 균열에 붙어 끌려 나오는 <b>이동</b>,
        // 그 줄이 끊겨 구로 뭉치는 <b>끊김</b>, 구가 제 모양으로 돌아오는 <b>원복</b>.
        // ⚠ 끊김과 원복을 한 구간에서 같이 흘리면 줄이 회수되는 동안 이미 사람 형태로 돌아오고 있어
        // <b>구로 뭉치는 순간이 화면에 존재하지 않는다</b>(docs/EnemySpawnWarp/Research_SpawnWarpSphere).
        private float warpTravelEnd;
        private float warpSnapDuration;
        private float warpRestoreDuration;
        private float warpAnchorStretch;   // 이동이 끝난 순간의 줄 길이(끊김의 출발값)
        private Vector3 warpRiftPosition;
        private Vector3 warpFallbackDirection;
        private bool warping;

        // 렌더러별 '축 방향 실제 몸 길이'와 그 중점. 스폰마다 한 번만 잰다(아래 MeasureWarpExtents 주석).
        private float[] warpSpans;
        private Vector3[] warpCenters;

        // 구가 앉을 자리. <b>월드 기준 하나</b>이고 렌더러마다 옮겨 넣는다 —
        // 렌더러별로 재면 몸과 무기가 각각 구가 되어 <b>구가 둘</b>이 된다.
        private Vector3 warpSphereCenterWS;
        private float warpSphereRadius = 0.35f;

        // 길이를 잴 때 쓰는 작업용 그릇. 정적으로 하나만 두고 재사용한다 —
        // 스폰마다 Mesh와 배열을 새로 만들면 그게 곧 곡 도중 GC 히치다(§5).
        private static Mesh warpBakeScratch;
        private static readonly List<Vector3> WarpVertexScratch = new List<Vector3>();

        // 포즈가 도는 동안 길이가 조금씩 변한다. 모자라면 <b>줄이 끊겨 보이고</b> 남으면 균열 안으로
        // 살짝 들어갈 뿐이라, 넘치는 쪽으로 둔다.
        private const float WarpReachMargin = 1.05f;

        // 상체 마스크 레이어. 레이어를 못 찾으면 -1이고 그 상태로 기능만 꺼진다.
        private int upperBodyLayerIndex = -1;
        private int upperBodyStateHash;
        private float upperBodyWeight;
        private bool upperBodyOn;        // 지금 상체를 덮기로 했는가(웨이트는 이 목표를 뒤따른다)
        private int lastUpperClipIndex = -1;

        private AnimatorOverrideController overrideController;
        private int attackStateHash;
        private int attackSpeedHash;
        private int deathStateHash;
        private int deathSpeedHash;
        private int parrySpeedHash;
        private MaterialPropertyBlock propertyBlock;
        private Renderer[] renderers;
        private int dissolveId;

        // 강조. 레이어를 못 찾으면 -1이고 그 상태로 기능만 꺼진다(upperBodyLayerIndex와 같은 규율).
        private int highlightLayer = -1;
        private int normalLayer;
        private bool highlighted;

        void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();

            attackStateHash = Animator.StringToHash(attackStateName);
            attackSpeedHash = Animator.StringToHash(attackSpeedParam);
            deathStateHash = Animator.StringToHash(deathStateName);
            deathSpeedHash = Animator.StringToHash(deathSpeedParam);
            parrySpeedHash = Animator.StringToHash(parrySpeedParam);
            upperBodyStateHash = Animator.StringToHash(upperBodyStateName);
            dissolveId = Shader.PropertyToID(dissolveProperty);
            renderers = GetComponentsInChildren<Renderer>(true);
            propertyBlock = new MaterialPropertyBlock();
            warpSpans = new float[renderers.Length];
            warpCenters = new Vector3[renderers.Length];

            originalMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) originalMaterials[i] = renderers[i].sharedMaterials;

            // ⚠ renderers를 모은 뒤에 만든다 — 사본이 소멸·등장·강조 대상에 섞이지 않게.
            CreateWeaponDrop();

            // ⚠ 원래 레이어는 여기서 딱 한 번 잡는다. 강조를 켤 때 읽으면 이미 켜진 상태에서 또 켰을 때
            // 강조 레이어 자신이 '원래 값'으로 기록돼 영영 원복이 안 된다.
            normalLayer = gameObject.layer;
            highlightLayer = string.IsNullOrEmpty(highlightLayerName)
                ? -1
                : LayerMask.NameToLayer(highlightLayerName);

            // 인스턴스마다 따로 만든다 — 공유하면 동시에 공격하는 두 적이 서로의 클립을 덮어쓴다.
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
                animator.runtimeAnimatorController = overrideController;
            }

            // 레이어가 없으면 -1로 남겨 기능만 끈다 — 나머지 로코모션은 그대로 돈다.
            if (animator != null && !string.IsNullOrEmpty(upperBodyLayerName))
                upperBodyLayerIndex = animator.GetLayerIndex(upperBodyLayerName);
            if (upperBodyLayerIndex >= 0) animator.SetLayerWeight(upperBodyLayerIndex, 0f);
        }

        /// <summary>풀에서 꺼내 쓸 때의 초기화. 링 위치·각도는 디렉터가 정한다.</summary>
        public void Setup(EnemyDefinition definition, float ringAngle, Vector3 ringPosition, Vector3 enterPosition, float enterDuration, Vector3 faceTarget)
        {
            Definition = definition;
            RingAngle = ringAngle;
            RingPosition = ringPosition;
            ApplyMaterialSwaps(definition);

            hasPendingAttack = false;
            hasPendingReaction = false;
            attackStarted = false;
            dissolving = false;
            SetDissolveAmount(0f);

            transform.position = enterPosition;
            LookAtInstant(faceTarget);

            float jitter = definition != null ? definition.ScaleJitter : 0f;
            transform.localScale = Vector3.one * (1f + Random.Range(-jitter, jitter));

            Current = Phase.Enter;
            reactionUntil = 0f; // 풀에서 갓 꺼낸 상태 — 이전 대여의 리액션 잠금이 남으면 안 된다.

            // ScheduleMove가 거리를 보고 Idle/Run을 정한다. 여기서 Idle을 덮으면 걸어 들어오는 동안 제자리 포즈가 된다.
            ScheduleMove(enterPosition, ringPosition, Time.time, Time.time + Mathf.Max(enterDuration, 0.01f));
        }

        // ── 이동 / 회전 ──────────────────────────────────────────────────────────

        /// <summary>
        /// 구간 이동을 예약한다. <b>도착 시각을 맞추는 게 목적</b>이라 속도가 아니라 시각으로 준다.
        ///
        /// <para>기본 자세는 Idle이고 <b>이동 중에만</b> 로코모션으로 바꾼다 — 안 그러면 제자리 포즈로 미끄러진다.
        /// 거리가 0에 가까우면(대기석 승격 등) 굳이 뛰지 않는다.</para>
        /// </summary>
        public void ScheduleMove(Vector3 from, Vector3 to, float startTime, float endTime)
        {
            moveFrom = from;
            moveTo = to;
            moveStart = startTime;
            moveEnd = Mathf.Max(endTime, startTime + 0.01f);
            moving = true;
            hasQueuedMove = false; // 새 구간은 이어 붙은 구간까지 통째로 대체한다
            wantsLocomotion = (to - from).sqrMagnitude > minMoveDistance * minMoveDistance;

            ApplyLocomotion();
        }

        /// <summary>
        /// 지금 구간이 <b>끝난 뒤</b> 이어질 구간을 예약한다. 진행 중인 구간을 덮지 않는다.
        ///
        /// <para>후퇴가 이것 때문에 존재한다 — 실패 확정과 다음 패턴의 <see cref="AssignAttack"/>이
        /// <b>같은 프레임</b>에 오므로, 덮어쓰기였다면 후퇴가 한 프레임도 렌더되지 않는다.
        /// 구간을 하나만 더 들면 충분하다: 접근 도중에 또 다른 이동이 끼어들 일이 없다
        /// (다음 배정은 이 패턴이 확정된 뒤에야 온다).</para>
        /// </summary>
        public void ScheduleMoveAfter(Vector3 to, Vector3 faceTarget, float endTime)
        {
            if (!moving) { ScheduleFace(faceTarget); ScheduleMove(transform.position, to, Time.time, endTime); return; }

            hasQueuedMove = true;
            queuedTo = to;
            queuedFace = faceTarget;
            queuedEnd = endTime;
        }

        /// <summary>
        /// 이동 상태를 애니메이션에 반영한다. <b>리액션 구간에는 건드리지 않는다.</b>
        ///
        /// <para><see cref="Resolve"/>가 리액션을 CrossFade한 <b>직후</b> 링 복귀 이동을 예약하므로,
        /// 아무 조건 없이 로코모션으로 바꾸면 <b>피격·회피 모션이 한 프레임 만에 씹힌다.</b>
        /// 리액션이 끝나면 <see cref="TickMove"/>가 다시 불러 이어받는다.</para>
        /// </summary>
        private void ApplyLocomotion()
        {
            // 공격/사망 중에는 그 클립이 자리를 잡고 있다.
            if (Current == Phase.Windup || Current == Phase.Dying) return;
            if (Time.time < reactionUntil) return;

            SetRunSpeed(1f); // 결투 접근의 Run은 배회가 남긴 배속을 물려받으면 안 된다
            CrossFade(moving && wantsLocomotion ? moveStateName : idleStateName);
        }

        private void SetRunSpeed(float scale)
        {
            if (animator != null && !string.IsNullOrEmpty(runSpeedParam)) animator.SetFloat(runSpeedParam, scale);
        }

        /// <summary>
        /// 리액션(피격·회피·무방비)을 재생하고 <see cref="reactionHoldDuration"/> 동안 로코모션 전환을 막는다.
        /// 이 구간이 없으면 곧바로 이어지는 복귀 이동이 리액션을 덮어쓴다.
        /// </summary>
        private void CrossFadeReaction(string stateName)
        {
            CrossFade(stateName);
            reactionUntil = Time.time + Mathf.Max(reactionHoldDuration, 0f);
        }

        // ── 배회 (docs/EnemyIdleWander) ────────────────────────────────────────

        private bool wandering;
        private Vector3 wanderTarget;
        private float wanderSpeed;
        private Vector2 blendVelocity;
        private Vector2 blend;
        private float smoothedSpeed;
        private bool walkingNow;
        private bool runningNow;

        /// <summary>지금 배회 중인가. 디렉터가 새 슬롯을 줄지 판단하는 데 쓴다.</summary>
        public bool Wandering => wandering;

        /// <summary>
        /// 지금 아무것도 안 하고 있는가(= 다른 일을 시켜도 되는가). <b>배회 조건과 정확히 같다</b> —
        /// 죽는 중도 아니고, 예약도 없고, 리액션도 끝났고, 이동 중도 아니다. 새 판정을 만들지 않는다.
        /// </summary>
        public bool IsIdle => IsFreeBy(Time.time);

        /// <summary>
        /// <b>클립이 예약돼 있는가</b>(공격 또는 리액션). <c>IsIdle</c>보다 <b>좁다</b> —
        /// 이동 중은 포함하지 않는다.
        ///
        /// <para><b>⚠ 좁은 것이 요구다.</b> 이 값을 쓰는 곳은 상대 배정(<c>EnemyDirector.TakeNearestTarget</c>)이고,
        /// 거기서 <c>BusyReasonBy</c>로 넓게 막으면 <b>이동 중인 적까지 후보에서 빠진다</b> —
        /// 무리 집결·링 복귀·등장 걸어오기는 상시 일어나는 정상 상태라(§11-6) 표적 선택이 통째로 좁아진다.
        /// 막아야 하는 것은 <b>이미 자기 클립을 든 적</b> 하나뿐이다.</para>
        /// </summary>
        public bool HasPendingAction => hasPendingAttack || hasPendingReaction;

        /// <summary>진행 중인 이동이 끝나는 절대 시각. 이동이 없으면 −1. <b>진단용</b> — 어느 이동이 자격을 막는지 갈라 보려면 이 값이 필요하다.</summary>
        public float MoveEndsAt => moving ? moveEnd : -1f;

        /// <summary>
        /// 배회 목표를 준다. <b>매 프레임 불러도 된다</b> — 목표만 갈아끼운다.
        ///
        /// <para><b>⚠ <see cref="ScheduleMove"/>를 쓰지 않는 것이 핵심이다.</b> 그걸 쓰면 <c>moving</c>이 켜져
        /// <see cref="Destination"/>이 배회 목적지를 돌려주고, <c>EnemyDirector.BuildDuelPlan</c>이 그 자리로
        /// 결투를 계획한다(§11-1) — <b>플레이어가 적이 잠깐 들를 자리로 달려간다.</b>
        /// 배회는 별도 경로라 <c>Destination</c>이 언제나 '지금 서 있는 곳'으로 남는다.</para>
        /// </summary>
        public void SetWander(Vector3 target, float speed)
        {
            if (!CanWander()) { StopWander(); return; }

            wandering = true;
            wanderTarget = target;
            wanderSpeed = Mathf.Max(speed, 0f);
        }

        /// <summary>지금 향하는 배회 슬롯. <b>기즈모가 읽는다</b> — 디렉터가 준 자리를 되계산하지 않게 한다.</summary>
        public Vector3 WanderTarget => wanderTarget;

        /// <summary>배회를 멈추고 Idle로 돌린다. 결투 배정 진입점에서 반드시 불러야 보간이 안 싸운다.</summary>
        public void StopWander()
        {
            if (!wandering) return;

            wandering = false;
            blend = Vector2.zero;
            blendVelocity = Vector2.zero;
            smoothedSpeed = 0f;
            walkingNow = false;
            runningNow = false;
            ApplyBlend(Vector2.zero);

            // 배속을 1로 되돌린다 — 0으로 남기면 다음에 Walk에 들어갈 때 한 프레임 얼어붙는다.
            if (animator != null && !string.IsNullOrEmpty(walkSpeedParam)) animator.SetFloat(walkSpeedParam, 1f);

            SetUpperBody(false); // 배회가 외부에서 끊겨도 웨이트가 남지 않게
            ApplyLocomotion();
        }

        /// <summary>배회해도 되는 상태인가. <b>전부 뷰가 이미 들고 있는 값이라 디렉터가 알려 줄 필요가 없다.</b></summary>
        private bool CanWander() => IsIdle;

        /// <summary>
        /// <paramref name="t"/> 시점의 자유 여부. <b>배회 조건과 기습 조건이 같은 술어를 쓴다</b> —
        /// 하나뿐이라 둘이 어긋날 수가 없다(<see cref="IsIdle"/>은 <c>t = 지금</c>인 특수해다).
        ///
        /// <para><b>⚠ "지금 노는가"가 아니라 "그때까지 끝나는가"를 물어야 한다.</b> 기습의 사전 접근은
        /// 창이 열리는 프레임에 이동을 걸고 그 창의 시작이 곧 도착 시각이라,
        /// <see cref="IsIdle"/>로 물으면 <b>자기가 켠 <c>moving</c>에 자기가 걸린다</b>(docs/EnemyAmbushDodge 정정 4).</para>
        /// </summary>
        private bool IsFreeBy(float t) => BusyReasonBy(t) == null;

        /// <summary>
        /// <paramref name="t"/> 시점에 이 적이 <b>왜</b> 자유롭지 않은가. 자유로우면 null.
        /// <see cref="IsFreeBy"/>가 이걸 그대로 쓰므로 <b>술어는 여전히 하나</b>다.
        ///
        /// <para><b>⚠ 문자열 보간을 쓰지 않는다</b> — <see cref="IsIdle"/>은 <c>TickWander</c>가 매 프레임 부른다.
        /// 상수만 돌려주므로 할당이 없다.</para>
        /// </summary>
        public string BusyReasonBy(float t)
        {
            if (Current == Phase.Dying || dissolving) return "사망 중";
            if (warping) return "등장 연출 중";
            if (hasPendingAttack) return "공격 예약";
            if (hasPendingReaction) return "리액션 예약";
            if (reactionUntil > t) return "리액션 중";
            if (moving && moveEnd > t) return "이동 중";   // ⚠ moving 자체가 아니라 '그때까지 안 끝나는가'

            return null;
        }

        private void TickWander()
        {
            if (!wandering) return;

            if (!CanWander()) { StopWander(); return; }

            Vector3 flat = wanderTarget - transform.position;
            flat.y = 0f;

            float distance = flat.magnitude;
            Vector3 step = Vector3.zero;

            // ⚠ 데드존을 두지 않는다. 궤도 슬롯은 계속 움직이므로 '도착'이 없는데,
            // 데드존이 있으면 목표에 착지 → 다음 몇 프레임 정지 → 누적분을 한 프레임에 몰아서 이동을 반복한다
            // (실측 0 ↔ 1.8m/s 진동). 그 진동이 곧 Idle↔Walk 깜빡임의 원인이었다.
            // 항상 조금씩 따라가면 따라잡은 뒤 속도가 슬롯 속도로 수렴해 신호가 평평해진다.
            if (distance > 1e-4f)
            {
                float travel = Mathf.Min(wanderSpeed * Time.deltaTime, distance);
                step = flat.normalized * travel;
                transform.position += step;
            }

            // 실제 변위를 '자기 로컬'로 옮겨 블렌드에 넣는다. 플레이어를 바라본 채 접선으로 가면
            // 로컬 X가 커져 옆걸음 클립이 자동으로 나온다 — 방향을 코드가 고르지 않는다.
            Vector3 local = transform.InverseTransformDirection(step);
            float rawSpeed = Time.deltaTime > 0f ? step.magnitude / Time.deltaTime : 0f;

            // 프레임 단위 변위는 원래 들쭉날쭉하다(슬롯이 프레임마다 조금씩 움직이므로).
            // 그대로 임계값에 넣으면 경계에서 진동한다 — 먼저 평활화한다.
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, rawSpeed,
                1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(speedSmoothing, 0.001f)));

            // ⚠ 블렌드는 '방향'만 준다 — 크기를 실제 속도 비율로 넣으면 안 된다.
            // 가중치가 낮아져도 클립은 배속 1로 돌아 발이 그대로 1.297m/s로 움직이기 때문이다.
            // 속도는 아래 Speed Multiplier가 담당한다. 여기가 발 미끄러짐의 원인이었다.
            Vector2 want = local.sqrMagnitude > 1e-8f
                ? new Vector2(local.x, local.z).normalized
                : Vector2.zero;

            blend = Vector2.SmoothDamp(blend, want, ref blendVelocity, Mathf.Max(wanderBlendDamp, 0.01f));
            ApplyBlend(blend);

            // ⚠ 임계값이 하나면 그 경계에서 Idle↔Walk가 깜빡인다. 들어갈 때와 나갈 때를 다르게 둔다.
            if (walkingNow) { if (smoothedSpeed < walkExitSpeed) walkingNow = false; }
            else if (smoothedSpeed > walkEnterSpeed) walkingNow = true;

            if (animator != null && !string.IsNullOrEmpty(walkSpeedParam))
            {
                // 실제 속도 ÷ 클립 고유 속도 = 발이 지면에 붙는 배속.
                // 하한을 둔다 — 0에 가까우면 걷기가 얼어붙어 '멈춘 것처럼' 보인다.
                float scale = walkClipSpeed > 0.01f ? smoothedSpeed / walkClipSpeed : 1f;
                animator.SetFloat(walkSpeedParam, Mathf.Clamp(scale, 0.15f, Mathf.Max(maxWalkSpeedScale, 0.2f)));
            }

            // 자리에서 멀어 빨라지면 걷기로는 발을 못 맞춘다 — Run으로 넘긴다(docs/WanderCatchUp).
            // Idle↔Walk와 같은 히스테리시스.
            if (runningNow) { if (smoothedSpeed < runExitSpeed) runningNow = false; }
            else if (smoothedSpeed > runEnterSpeed) runningNow = true;

            if (runningNow)
            {
                // ⚠ Run은 전진 단일 클립이라 플레이어를 보며 달리면 게걸음이 된다 — 진행 방향을 본다.
                //   그동안 TickGaze는 물러난다.
                if (step.sqrMagnitude > 1e-8f)
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation, Quaternion.LookRotation(step), gazeTurnSpeed * Time.deltaTime);

                SetRunSpeed(runClipSpeed > 0.01f ? Mathf.Clamp(smoothedSpeed / runClipSpeed, 0.5f, 2f) : 1f);
                CrossFadeSticky(moveStateName);
                SetUpperBody(false); // §11-7: Run은 단일 클립이라 상체를 덮지 않는다
                return;
            }

            CrossFadeSticky(walkingNow ? walkStateName : idleStateName);

            // 상체를 덮을지는 '지금 배회 걷는 중인가' 하나로 정한다 — 새 판정을 만들지 않는다.
            // walkingNow는 이미 히스테리시스를 통과한 값이라 경계에서 떨지 않는다.
            SetUpperBody(walkingNow);
        }

        /// <summary>
        /// 배회 중 상체를 Idle 클립 하나로 덮을지 정한다. <b>진입 순간에만</b> 클립을 뽑는다 —
        /// 매 프레임 뽑으면 포즈가 떨리고, 스폰 때 한 번만 뽑으면 그 적은 곡 내내 같은 자세다.
        ///
        /// <para><b>⚠ 공격·사망·리액션에서는 무조건 내린다.</b> 그 클립들은 상체가 전부라
        /// 마스크가 덮으면 <b>칼을 휘두르지 않는 그림</b>이 된다. 조건은 <see cref="ApplyLocomotion"/>이
        /// 쓰는 것과 <b>같은 식</b>이다 — 새 술어를 만들지 않는다.</para>
        /// </summary>
        private void SetUpperBody(bool want, AnimationClip forced = null)
        {
            if (upperBodyLayerIndex < 0 || animator == null) return;

            if (Current == Phase.Windup || Current == Phase.Dying || Time.time < reactionUntil)
                want = false;

            // ⚠ 강제 클립(가드)은 이미 켜져 있어도 갈아끼운다 — 배회 Idle이 올라가 있는 채로
            // 표적이 되면 조기 반환에 걸려 자세가 안 바뀐다.
            if (want == upperBodyOn && forced == null) return;
            upperBodyOn = want;

            if (!want) return;

            // 진입 — 쓸 클립을 하나 뽑아 슬롯에 끼운다.
            var clip = forced != null ? forced : NextUpperIdleClip();
            if (clip != null && overrideController != null && upperBodyPlaceholder != null)
                overrideController[upperBodyPlaceholder] = clip;

            if (animator.HasState(upperBodyLayerIndex, upperBodyStateHash))
                animator.CrossFadeInFixedTime(upperBodyStateHash, crossFadeDuration, upperBodyLayerIndex);
        }

        /// <summary>
        /// 상체 레이어 웨이트를 목표로 밀어 준다. <b>배회 밖에서도 돌아야 한다</b> —
        /// 배회가 끝나는 순간 <see cref="TickWander"/>는 즉시 return하므로 거기 두면 웨이트가 1에 굳는다.
        /// </summary>
        private void TickUpperBody()
        {
            if (upperBodyLayerIndex < 0 || animator == null) return;

            // 공격/사망/리액션이 시작되면 배회 신호를 기다리지 않고 즉시 목표를 내린다.
            if (upperBodyOn && (Current == Phase.Windup || Current == Phase.Dying || Time.time < reactionUntil))
                upperBodyOn = false;

            float target = upperBodyOn ? 1f : 0f;
            if (Mathf.Approximately(upperBodyWeight, target)) return;

            float step = Time.deltaTime / Mathf.Max(upperBodyBlendDuration, 0.0001f);
            upperBodyWeight = Mathf.MoveTowards(upperBodyWeight, target, step);
            animator.SetLayerWeight(upperBodyLayerIndex, upperBodyWeight);
        }

        /// <summary>
        /// 상체에 쓸 Idle 클립을 고른다. 후보가 둘 이상이면 <b>직전 것을 피해</b> 뽑는다 —
        /// 같은 게 연달아 나오면 랜덤이 아니라 고장으로 보인다
        /// (<c>CharacterActionPlayer.NextHitClip</c>·<c>DodgeDirector.lastClip</c>과 같은 관례).
        /// </summary>
        private AnimationClip NextUpperIdleClip()
        {
            if (upperBodyIdleClips == null || upperBodyIdleClips.Length == 0) return null;

            // ⚠ 가드 클립은 후보에서 뺀다 — 배회하는 적이 같은 자세를 쓰면 "가드 = 지금 표적"이
            // 화면에서 뜻을 잃는다. 에셋을 고치지 않고 코드에서 거른다(배선이 하나뿐이라 안 어긋난다).
            int usable = 0;
            foreach (var c in upperBodyIdleClips)
                if (c != null && c != guardIdleClip) usable++;

            if (usable == 0) return null;
            if (usable == 1)
            {
                for (int i = 0; i < upperBodyIdleClips.Length; i++)
                {
                    var c = upperBodyIdleClips[i];
                    if (c == null || c == guardIdleClip) continue;
                    lastUpperClipIndex = i;
                    return c;
                }
            }

            // 후보가 둘 이상이면 직전 것을 피해 뽑는다.
            for (int attempt = 0; attempt < upperBodyIdleClips.Length * 2; attempt++)
            {
                int index = Random.Range(0, upperBodyIdleClips.Length);
                var clip = upperBodyIdleClips[index];
                if (clip == null || clip == guardIdleClip || index == lastUpperClipIndex) continue;

                lastUpperClipIndex = index;
                return clip;
            }

            return null;
        }

        private void ApplyBlend(Vector2 value)
        {
            if (animator == null) return;

            if (!string.IsNullOrEmpty(moveXParam)) animator.SetFloat(moveXParam, value.x);
            if (!string.IsNullOrEmpty(moveYParam)) animator.SetFloat(moveYParam, value.y);
        }

        /// <summary>이동과 같은 구간 동안 <paramref name="target"/>을 바라보도록 회전을 건다.</summary>
        public void ScheduleFace(Vector3 target)
        {
            faceFrom = transform.rotation;
            faceTo = FlatLookRotation(target - transform.position);
        }

        /// <summary>
        /// 링에서 대기하는 동안 계속 바라볼 대상. 적 전원이 플레이어를 노려보는 그림을 만든다.
        /// 디렉터가 스폰 시 한 번 꽂는다.
        /// </summary>
        public void SetGazeTarget(Transform target) => gazeTarget = target;

        /// <summary>
        /// 플레이어 쪽으로 서서히 돌아본다.
        ///
        /// <para><b>이동 중과 공격/사망 중에는 건드리지 않는다.</b> 이동은 예약 회전(<see cref="ScheduleFace"/>)이
        /// 소유하고, 스윙 중에는 <b>기하가 얼어 있어야</b> 칼이 겨냥한 지점이 늦게 바뀌지 않는다.</para>
        /// </summary>
        private void TickGaze()
        {
            if (gazeTarget == null || gazeTurnSpeed <= 0f) return;
            if (moving || runningNow) return; // 배회 달리기는 진행 방향을 본다(TickWander가 회전을 소유)
            if (Current == Phase.Windup || Current == Phase.Dying) return;

            Vector3 direction = gazeTarget.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f) return;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(direction), gazeTurnSpeed * Time.deltaTime);
        }

        public void LookAtInstant(Vector3 target)
        {
            faceFrom = faceTo = FlatLookRotation(target - transform.position);
            transform.rotation = faceTo;
        }

        private static Quaternion FlatLookRotation(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(direction);
        }

        /// <summary>
        /// <b>표적이 됐다</b>는 사실을 화면에 남긴다 — 즉시 플레이어를 정면으로 잡고 경계 자세를 취한다.
        ///
        /// <para><b>왜 필요한가</b>: 표적이 얻는 시각적 사실이 "배회를 멈춘다" 하나인데 나머지 적은 계속 돈다 —
        /// <b>정지가 배경이 아니라 움직임이 배경</b>이라 멈춤은 신호가 되지 못한다(docs/CombatLegibility).</para>
        ///
        /// <para><b>클립·견제가 있는 경로에서는 부르지 않는다</b>(그쪽이 이미 표적을 말한다).
        /// 이 메서드는 <see cref="AssignAttack"/>·<see cref="AssignFeint"/>의 <b>무연출 폴백</b> 전용이다.</para>
        ///
        /// <para>해제는 따로 없다 — <see cref="Resolve"/>의 <c>reactionUntil</c>과 <see cref="MarkDying"/>의
        /// <c>Phase.Dying</c>을 <see cref="TickUpperBody"/>가 이미 보고 웨이트를 내린다.
        /// 풀 반납은 <see cref="ResetState"/>가 되돌린다.</para>
        /// </summary>
        private void BeginGuard(Vector3 faceTarget)
        {
            // 서서히 돌면 "표적이 된 순간"이 흐려진다 — 즉시 정면을 잡는다.
            LookAtInstant(faceTarget);

            if (guardIdleClip == null) return;   // 배선이 비면 조용히 예전 동작
            SetUpperBody(true, guardIdleClip);
        }

        // ── 공격 배정 ────────────────────────────────────────────────────────────

        /// <summary>
        /// 결투 앵커로 들어가 <paramref name="impactTime"/>에 칼이 닿도록 공격을 예약한다.
        /// <b>이동은 클립 시작 전에 끝난다</b> — 스윙 도중 기하가 바뀌면 칼이 어긋난다.
        /// </summary>
        public void AssignAttack(ClipAlignment attack, float impactTime, Vector3 duelPosition, Vector3 faceTarget, float maxSpeed)
        {
            StopWander(); // 배회 보간과 접근 보간이 겹치면 위치가 떨린다
            Current = Phase.Engage;

            if (attack == null || !attack.IsUsable)
            {
                // 무연출 — 자리만 잡고 경계 자세로 선다.
                hasPendingAttack = false;
                ApproachDuel(duelPosition, faceTarget, impactTime);
                BeginGuard(faceTarget);
                return;
            }

            pendingAttack = attack;
            pendingImpactTime = impactTime;
            pendingScheduleStart = attack.ResolveScheduleStart(impactTime, Time.time);
            pendingMaxSpeed = maxSpeed; // 실제 배속은 시작 시점에 남은 시간으로 재계산한다(TryStartAttack)
            pendingIsFeint = false;
            hasPendingAttack = true;
            attackStarted = false;

            // 클립이 시작되기 전에 결투 위치에 도착해 있어야 한다.
            ApproachDuel(duelPosition, faceTarget, pendingScheduleStart);
        }

        /// <summary>
        /// 표적이 된 순간부터 임팩트까지 <b>제자리에서</b> 하는 동작(견제)을 예약한다.
        /// <c>Attacker.Player</c> 패턴 — 적이 휘두르지 않아 <see cref="AssignAttack"/>이 무연출로 지나가던 구간이다.
        ///
        /// <para><b><see cref="AssignAttack"/>과 다른 점은 하나뿐이다 — 도착을 기다리지 않는다.</b>
        /// 공격은 "클립 시작 전에 도착해 있어야 한다"는 제약 때문에 이동이 시작 시각을 앞당기지만,
        /// 견제는 <c>playerShare = 1</c>에서 이동량이 0이라 기다릴 도착이 없다. 그래서 <c>earliest</c>가 <c>Time.time</c>이고,
        /// 그 차이가 곧 창 전체(<c>W</c>)를 쓰느냐 <c>0.735 × W</c>만 쓰느냐를 가른다(docs/EnemyFeint).</para>
        ///
        /// <para><b>클립이 없으면 기본 Idle이다.</b> 예약을 걸지 않고 자리만 잡으면
        /// <see cref="ApplyLocomotion"/>이 이동 없는 상태에서 <c>idleStateName</c>을 유지한다 — 예전 동작 그대로다.</para>
        ///
        /// <para><b>예약 필드는 공격과 공유한다.</b> 이 경로가 도는 패턴에는 진짜 공격 예약이 없어 충돌할 수 없고,
        /// <see cref="Resolve"/>·<see cref="MarkDying"/>이 이미 <c>hasPendingAttack</c>을 내리므로 정리 경로가 따라온다.</para>
        /// </summary>
        /// <param name="anchorTime">견제의 끝이 붙는 시각. 합이 없으면 임팩트, 합이 있으면 첫 노드다(Plan 3 D-2) —
        /// 그 뒤 구간은 합이 쓴다. 트림 끝 폴백이 그대로 "끝 = 앵커"를 만들어 새 수학이 없다.</param>
        /// <param name="beatSpeed">박 → 배속 배율(<c>BeatClip.PlaySpeed</c>, 1 이상). 박 지정이 없으면 1.</param>
        public void AssignFeint(ClipAlignment feint, float anchorTime, Vector3 duelPosition, Vector3 faceTarget, float maxSpeed,
                                float beatSpeed = 1f)
        {
            float impactTime = anchorTime;
            StopWander();
            Current = Phase.Engage;

            if (feint == null || !feint.IsUsable)
            {
                // 무연출 — 자리만 잡고 경계 자세로 선다(예전에는 기본 Idle이라 표적이 안 읽혔다).
                hasPendingAttack = false;
                ApproachDuel(duelPosition, faceTarget, impactTime);
                BeginGuard(faceTarget);
                return;
            }

            pendingAttack = feint;
            pendingImpactTime = impactTime;
            pendingScheduleStart = Mathf.Max(impactTime - feint.ResolvedImpactSpan / (feint.Speed * Mathf.Max(beatSpeed, 1f)), Time.time);
            pendingMaxSpeed = maxSpeed;
            pendingIsFeint = true;
            hasPendingAttack = true;
            attackStarted = false;

            // 이동량이 0이어도 호출은 유지한다 — 바라보기와 후퇴 인수인계가 여기 얹혀 있다.
            ApproachDuel(duelPosition, faceTarget, pendingScheduleStart);
        }

        /// <summary>
        /// 결투 위치로 접근한다. <b>후퇴 중이면 덮지 않고 그 뒤에 잇는다</b> —
        /// 실패 확정과 다음 패턴 배정이 같은 프레임에 오기 때문(<see cref="ScheduleMoveAfter"/>).
        /// </summary>
        private void ApproachDuel(Vector3 duelPosition, Vector3 faceTarget, float arriveTime)
        {
            if (retreating)
            {
                ScheduleMoveAfter(duelPosition, faceTarget, arriveTime);
                return;
            }

            ScheduleFace(faceTarget);
            ScheduleMove(transform.position, duelPosition, Time.time, EarliestArrival(transform.position, duelPosition, arriveTime));
        }

        /// <summary>
        /// <b>도착 시각을 앞당긴다</b> — <paramref name="latest"/>까지 끌지 않고 <see cref="moveSpeed"/>로 갈 수 있는 만큼 빨리 간다.
        ///
        /// <para>이게 없으면 <b>적이 도착하는 순간이 곧 베이는 순간</b>이라 서 있는 구간이 아예 없다.
        /// 거리는 1m 남짓인데 창은 1초가 넘으므로 <c>Lerp</c>가 초속 0.7m로 기어가고,
        /// 화면에는 <b>제자리에 선 것처럼 보이는데 Run이 계속 도는</b> 그림이 된다
        /// (<c>moving</c>이 true인 동안 <see cref="ApplyLocomotion"/>이 로코모션을 유지하므로).</para>
        ///
        /// <para>앞당기는 건 <b>언제나 안전하다</b> — "클립 시작 전에 도착해 있어야 한다"는 제약의 방향과 같다.
        /// 남는 시간에는 서서 <see cref="TickGaze"/>가 상대를 바라본다.</para>
        /// </summary>
        /// <summary>
        /// <paramref name="latest"/>까지 끌지 않고 자기 <c>moveSpeed</c>로 갈 수 있는 만큼 빨리 가서 선다
        /// — <c>ApproachDuel</c>과 <b>같은 규율</b>을 밖에서도 쓸 수 있게 낸 진입점이다.
        ///
        /// <para><b>기습의 사전 접근이 이것을 요구한다.</b> 마감(<c>ScheduleMove</c>)만 쓰면 도착이 곧 임팩트가 되어
        /// <b>서 있는 프레임이 없다</b> — 그러면 "임팩트 때 자유로운가"라는 자격 조건이 구조적으로 항상 실패한다
        /// (docs/EnemyAmbushDodge 정정 6 B).</para>
        /// </summary>
        public void ScheduleApproach(Vector3 to, float latest)
            => ScheduleMove(transform.position, to, Time.time, EarliestArrival(transform.position, to, latest));

        /// <summary>
        /// 지금 출발하면 <paramref name="to"/>까지 가는 데 걸리는 시간(초). <b>도착 가능성을 밖에서 묻기 위한 것</b> —
        /// 기습 후보를 고를 때 "먼가"가 아니라 "제때 닿는가"를 물어야 하기 때문이다(거리는 무리 배치에 따라 3~8m로 변한다).
        /// </summary>
        public float TravelTime(Vector3 to)
        {
            if (moveSpeed <= 0f) return float.MaxValue;

            return Vector3.ProjectOnPlane(to - transform.position, Vector3.up).magnitude / moveSpeed;
        }

        private float EarliestArrival(Vector3 from, Vector3 to, float latest)
        {
            if (moveSpeed <= 0f) return latest;

            float distance = Vector3.ProjectOnPlane(to - from, Vector3.up).magnitude;
            return Mathf.Min(latest, Time.time + distance / moveSpeed);
        }

        /// <summary>
        /// 성패 확정 — 리액션을 재생하고, 경우에 따라 <b>짧게 물러난다</b>.
        ///
        /// <para><b>⚠ 실패는 하나가 아니다.</b> 두 실패는 화면에 남는 사실이 다르다 —
        /// 플레이어가 공격자였으면 <b>"적이 막았다"</b>(패링), 적이 공격자였으면 <b>"플레이어가 맞았다"</b>(회피·후퇴).
        /// 예전에는 둘을 회피로 통일했고, 그래서 막힌 상황에도 적이 <c>failRetreatDistance</c>만큼 물러났다.</para>
        ///
        /// <para><b>둘을 가르는 것은 <paramref name="retreatDistance"/>다</b> — 0이면 패링, 양수면 회피.
        /// 판단은 <c>EnemyDirector.ResolveRetreatDistance</c>가 <b>다음 패턴의 창</b>을 보고 한다(뷰는 창을 모른다).
        /// 물러나면 플레이어가 다시 다가와야 하는데 그 재접근은 <c>TakeNearestTarget</c>를 안 거쳐
        /// 거리가 후퇴 거리로만 정해진다 — 창이 짧으면 그대로 늘어져 <b>0.9 m/s로 기어가고</b>,
        /// 그 사이 Attack 레이어 웨이트가 1이라 로코모션조차 안 보인다(docs/FailConverge/).</para>
        ///
        /// <para>후퇴가 남는 경로에서 그 이동은 <b>덮이지 않는다</b> — 곧바로 이어지는 <see cref="AssignAttack"/>이
        /// <see cref="ScheduleMoveAfter"/>로 뒤에 붙기 때문. 그래서 "물러났다가 다시 붙는" 그림이 실제로 렌더된다.</para>
        /// </summary>
        /// <param name="retreatTarget">
        /// 물러날 자리(월드). <b>무대를 아는 디렉터가 정한다</b> — 뷰는 무대 중심도 반경도 모르므로
        /// 여기서 <c>-forward × 거리</c>로 계산하면 가장자리에서 무대 밖으로 빠져나간다.
        /// 무대 안에 온전한 자리가 없으면 디렉터가 <b>거리를 잘라</b> 주므로 이 값은 언제나 유효하다.
        /// </param>
        /// <summary>
        /// 걸어 둔 동작을 놓아주고 <b>제자리에 남는다</b> — 찌르고 끝나는 기습의 뒷정리다.
        ///
        /// <para><b>⚠ <see cref="Resolve"/>를 쓰면 안 된다.</b> 그쪽은 <c>playerSucceeded = false</c>를
        /// *"베이려다 피했다"*로 읽어 <c>evadeStateName</c>(뒷구르기)을 크로스페이드하고, 이어서 물러난다 —
        /// <b>기습에는 성패도 후퇴도 없다</b>(docs/EnemyAmbushDodge 정정 7·8).</para>
        ///
        /// <para><b>⚠ 이동을 예약하지 않는 것이 핵심이다.</b> <see cref="Resolve"/>가 거리 0에도
        /// <see cref="ScheduleMove"/>를 부르는 이유(<c>retreatUntil</c>이 곧 이어지는 <see cref="AssignAttack"/>의
        /// <see cref="ScheduleMoveAfter"/> 인수인계 시각)는 <b>결투 경로 전용</b>이다 —
        /// 기습자는 상대가 아니라 뒤에 배정이 따라오지 않는다.</para>
        ///
        /// <para><c>moving</c>이 false로 남으므로 <c>CanWander</c>가 통과해 <b>다음 틱에 배회로 복귀</b>한다.</para>
        /// </summary>
        public void ReleaseAction()
        {
            hasPendingAttack = false;
            hasPendingReaction = false;

            if (Current == Phase.Dying) return;

            Current = Phase.Recover;
        }

        /// <summary>
        /// 연타 타격 하나에 대한 <b>즉시</b> 반응. <see cref="Resolve"/>의 리액션과 달리 <b>예약하지 않는다</b> —
        /// 그쪽은 확정(마지막 노드 입력)이 칼보다 <c>goodWindow</c>만큼 일러서 임팩트에 맞춰 미뤄야 하지만,
        /// 연타는 <b>맞는 순간이 곧 지금</b>이라 정렬할 시각이 없다.
        ///
        /// <para><b>⚠ <see cref="Current"/>(Phase)를 건드리지 않는다.</b> <see cref="Resolve"/>는
        /// <c>Phase.Recover</c>로 넘기지만 그건 교전이 끝났다는 뜻이다 — 연타는 아직 진행 중이라
        /// 넘기면 견제(<c>EnemyFeint</c>)와 이동 상태가 끊긴다. <c>StopWander</c>도 같은 이유로 안 부른다
        /// (현재 상대는 배회 중이 아니고, <see cref="reactionUntil"/>이 이미 로코모션·상체를 막는다).</para>
        ///
        /// <para><b>⚠ 클립은 재생을 끝내지 못한다.</b> 초당 8타면 간격이 0.125초라 보이는 것은 앞부분뿐이고
        /// 계속 처음부터 다시 시작한다 — 그게 샌드백의 그림이지만, <b>젖혀지는 동작이 클립 맨 앞에 와야 한다</b>.</para>
        /// </summary>
        /// <summary>
        /// 합 하나 — 노드 신호(입력 또는 대체 재생)에 맞춰 이 적의 합 클립을 <b>지금</b> 재생한다.
        /// <see cref="PlayMashReaction"/>의 일반화다: 예약하지 않고, <see cref="Current"/>(Phase)를 안 건드리고,
        /// <see cref="reactionUntil"/>로 로코모션·상체 마스크를 막는다.
        ///
        /// <para><b>⚠ 적의 결정타가 이미 시작했으면 버린다</b>(방어 패턴·상호 공격의 <c>EnemyAttack</c>) —
        /// 끊으면 칼이 임팩트에 안 닿는다. 결정타가 늘 이긴다(Plan 3 D-5).</para>
        ///
        /// <para><b>⚠ 공격 예약은 지우지 않는다</b> — 지우면 적이 안 휘둘러 막을 것도, 실패 시 피격도 사라진다.
        /// 지우는 것은 아직 시작 안 한 <b>견제</b> 예약뿐이다(안 지우면 늦게 시작한 견제가 합을 덮는다).</para>
        /// </summary>
        /// <param name="lateSeconds">예정 시각보다 늦은 실시간(초). 늦었으면 Impact까지 배속을 올려 따라잡고,
        /// 못 따라잡으면 늦은 만큼 시작선을 자른다(<see cref="ExchangePlayback"/> — 플레이어와 같은 함수).</param>
        public void PlayExchange(ClipAlignment clip, float speed, float lateSeconds, float maxSpeed)
        {
            if (Current == Phase.Dying || clip == null || !clip.IsUsable) return;
            if (hasPendingAttack && attackStarted && !pendingIsFeint) return;

            if (hasPendingAttack && pendingIsFeint && !attackStarted) hasPendingAttack = false;

            var plan = ExchangePlayback.Resolve(clip.ResolvedImpactSpan, speed, lateSeconds, maxSpeed);
            float remaining = clip.ResolvedDuration - plan.SkipClip;
            if (remaining <= 0.0001f) return; // 끝난 동작을 한 프레임 보여 주면 깜빡임이다

            PlayAttack(clip, plan.StartSpeed, -1f, plan.SkipClip);

            exchangeRestoreAt = plan.RestoreAfter > 0f ? Time.time + plan.RestoreAfter : 0f;
            exchangeRestoreSpeed = speed;

            float realLength = plan.RestoreAfter > 0f
                ? plan.RestoreAfter + (clip.ResolvedDuration - clip.ResolvedImpactSpan) / Mathf.Max(speed, 0.01f)
                : remaining / Mathf.Max(speed, 0.01f);
            reactionUntil = Time.time + Mathf.Max(realLength, reactionHoldDuration);
        }

        /// <summary>
        /// 키 베기에 맞는 동작(docs/KeySlashTool D18) — <see cref="PlayExchange"/>와 같은 규율이다: 예약하지 않고,
        /// <see cref="Current"/>(Phase)를 안 건드리고, <see cref="reactionUntil"/>로 로코모션·상체 마스크를 막는다.
        /// 적의 결정타가 이미 시작했으면 버리고, 아직 시작 안 한 견제 예약만 지운다.
        /// </summary>
        /// <param name="skipClip">트림 시작에서 건너뛸 클립 초 — 임팩트가 플레이어 칼과 같은 순간에 오도록 디렉터가 정한다.</param>
        /// <param name="delay">지금부터 몇 초 뒤에 시작할지(docs/KeySlashStartPlayback D3). 0보다 크면 그때까지 들고 있다가
        /// <c>Update</c>가 재생한다 — 기다리는 동안 <see cref="reactionUntil"/>이 로코모션을 막는다.</param>
        public void PlayKeyReaction(ClipAlignment clip, float speed, float skipClip, float delay = 0f)
        {
            CancelPendingKeyReaction();
            if (Current == Phase.Dying || clip == null || !clip.IsUsable) return;

            if (delay > 0f)
            {
                reactionUntilBeforePending = reactionUntil;
                pendingKeyReaction = clip;
                pendingKeyReactionSpeed = speed;
                pendingKeyReactionAt = Time.time + delay;
                reactionUntil = Mathf.Max(reactionUntil, pendingKeyReactionAt + clip.ResolvedDuration / Mathf.Max(speed, 0.01f));
                return;
            }

            StartKeyReaction(clip, speed, skipClip);
        }

        /// <summary>시작 전인 키 베기 반응을 지운다 — 다음 입력이 플레이어 베기를 끊으면 그 칼은 안 닿는다(D5).</summary>
        public void CancelPendingKeyReaction()
        {
            if (pendingKeyReaction == null) return;
            pendingKeyReaction = null;
            // ⚠ 0으로 지우면 앞서 재생 중이던 반응의 잠금도 사라져 TickMove의 복귀(reactionUntil > 0)가 영영 안 불린다(QA BUG-1).
            reactionUntil = reactionUntilBeforePending;
        }

        private void TickPendingKeyReaction()
        {
            if (pendingKeyReaction == null || Time.time < pendingKeyReactionAt) return;

            var clip = pendingKeyReaction;
            pendingKeyReaction = null;
            StartKeyReaction(clip, pendingKeyReactionSpeed, 0f);
        }

        private void StartKeyReaction(ClipAlignment clip, float speed, float skipClip)
        {
            if (Current == Phase.Dying) return;
            if (hasPendingAttack && attackStarted && !pendingIsFeint) return;

            if (hasPendingAttack && pendingIsFeint && !attackStarted) hasPendingAttack = false;

            float remaining = clip.ResolvedDuration - skipClip;
            if (remaining <= 0.0001f) return;

            PlayAttack(clip, speed, mashReactionCrossFade, skipClip);
            reactionUntil = Time.time + Mathf.Max(remaining / Mathf.Max(speed, 0.01f), reactionHoldDuration);
        }

        public void PlayMashReaction(ClipAlignment reaction)
        {
            if (Current == Phase.Dying) return;

            // ⚠ 크로스페이드가 짧아야 젖혀지는 포즈가 실제로 '도착'한다. 기본값(0.12초)은 연타 간격과
            //    같은 자릿수라 포즈가 도착하기 전에 다음 타격이 들어오고, 적이 영원히 전환 중으로 남아
            //    맞는 것이 아니라 흐느적거리는 그림이 된다(플레이어 쪽과 같은 이유).
            if (reaction != null && reaction.IsUsable) PlayAttack(reaction, reaction.Speed, mashReactionCrossFade);
            else CrossFadeReaction(knockBackStateName);

            reactionUntil = Time.time + Mathf.Max(reactionHoldDuration, 0f);
        }

        /// <param name="keepAttackClip">
        /// <b>진행 중인 자기 공격 클립을 끊지 말 것</b>(상호 공격 패턴의 실패 —
        /// <see cref="PatternSpace.Pattern.CountersOnFail"/>). 그 경우 적은 아무 반응도 하지 않아야 한다:
        /// 칼이 끝까지 나가는 것이 곧 플레이어가 맞는 그림이다.
        ///
        /// <para><b>⚠ 그래도 이 메서드를 불러야 한다.</b> <see cref="ApplyLocomotion"/>이
        /// <c>Phase.Windup</c>에서 스스로 물러나므로, 건너뛰면 <c>Windup</c>을 빠져나오는 경로가
        /// (여기와 <see cref="MarkDying"/>뿐이라) 사라져 <b>적이 영구히 갇힌다</b>.
        /// 대신 <see cref="reactionUntil"/>을 걸어 그 사이 로코모션·상체 마스크가 따라베기 잔여를
        /// 덮지 못하게 한다 — 기존 노브라 <b>새 상태 필드가 0개다</b>.</para>
        /// </param>
        public void Resolve(bool playerSucceeded, Attacker attacker, float retreatDistance, float retreatDuration,
                            Vector3 retreatTarget, ClipAlignment reaction = null, float impactTime = 0f,
                            bool keepAttackClip = false, bool parriedHit = false)
        {
            StopWander();

            // 아직 시작조차 안 한 공격 예약. 상호 공격에서 ImpactOffset이 와인드업보다 크면
            // Deadline 시점에 클립이 아직 대기 중일 수 있고, 그때 예약을 지우면 적이 안 휘두른 채
            // 플레이어만 맞는다 — keepAttackClip이면 예약을 그대로 살려 둔다.
            bool attackStillPending = hasPendingAttack && !attackStarted;
            pendingKeyReaction = null;   // 성패가 정해졌다 — 앞선 키 베기의 늦은 반응이 결말 클립을 덮으면 안 된다

            hasPendingAttack = keepAttackClip && attackStillPending;
            hasPendingReaction = false;

            if (Current == Phase.Dying) return;

            // 거리가 0이면 물러날 자리가 없다는 뜻이고, 그건 곧 "막아 세웠다"다 → 패링.
            // 물러날 수 있으면 회피. 어느 쪽인지는 디렉터가 창을 보고 정해 거리로 전달한다.
            float distance = Mathf.Max(retreatDistance, 0f);
            bool parried = !playerSucceeded && attacker != Attacker.Enemy && distance <= 0f;

            // 패턴이 리액션 클립을 들고 있으면 그것을 임팩트에 정렬해 예약한다 — 확정(마지막 노드 입력)은
            // 칼이 닿기 goodWindow만큼 전이라, 즉시 재생하면 리액션이 칼보다 먼저 나온다.
            // 슬롯이 비면 아래 고정 스테이트로 떨어진다(기존 동작).
            // 방어 성공(Attacker.Enemy) — 적은 막힌 자기 칼을 끝까지 휘두를 뿐 맞지 않았다. 맞는 리액션을 걸지 않는다.
            // 단, 마지막 노드를 패리했으면(parriedHit) 튕겨나며 반격에 맞는다 — 아래 리액션 경로로 간다(docs/InputVariety Step 5).
            if (keepAttackClip || (playerSucceeded && attacker == Attacker.Enemy && !parriedHit))
            {
                // 상호 공격 실패 — 적은 지금 자기 칼을 내밀고 있다. 어떤 크로스페이드도 그 임팩트를 지운다
                // (Deadline과 임팩트는 ImpactOffset밖에 안 떨어져 있어 '닿기 직전 프레임'에 튄다).
                reactionUntil = Time.time + Mathf.Max(reactionHoldDuration, 0f);
            }
            else if (reaction != null && reaction.IsUsable)
            {
                pendingReaction = reaction;
                pendingReactionStart = Mathf.Max(impactTime - ReactionLead(reaction), Time.time);
                hasPendingReaction = true;
            }
            else
            {
                // 배속은 CrossFade '전에' 걸어야 한다 — 전이가 시작된 뒤 바꾸면 첫 프레임이 1배속으로 지나간다.
                if (parried && animator != null) animator.SetFloat(parrySpeedHash, Mathf.Max(parrySpeed, 0.01f));

                if (!playerSucceeded) CrossFadeReaction(parried ? parryStateName : evadeStateName);

                // 성공인데 여기 왔다 = 베였지만 안 죽는 타격(사슬 중간) 또는 적 공격을 막아냈다 → 밀려난다.
                // Idle이면 칼이 지나갔는데 아무 일도 안 일어난 그림이 된다.
                else CrossFadeReaction(knockBackStateName);
            }

            // 적이 공격자면 <b>아직 시작 안 한 스윙도 살린다</b> — 그 스윙이 곧 이 패턴이고, 성공이든 실패든
            // 화면에 나와야 한다. 위에서 버리던 이유는 "성패가 정해졌으니 안 닿을 칼"이지만,
            // Attacker.Enemy에서는 정반대다: 확정(마지막 노드 입력)이 칼보다 goodWindow만큼 이를 뿐
            // 칼은 여전히 임팩트에 도착한다. 그래서 성공하면 스윙이 통째로 사라지고
            // 실패(Deadline 만료 = 이미 시작한 뒤)에만 보이는 비대칭이 났다.
            //
            // ⚠ 리액션이 스윙보다 먼저 시작하는 경우만 예전처럼 버린다 — 안 그러면 뒤늦게 시작한 스윙이
            //    리액션을 덮어써 "맞고 젖혀졌다가 다시 휘두르는" 그림이 된다.
            if (!hasPendingAttack && attackStillPending && attacker == Attacker.Enemy)
                hasPendingAttack = !hasPendingReaction || pendingScheduleStart <= pendingReactionStart;

            Current = Phase.Recover;

            // 거리가 0이어도 ScheduleMove는 그대로 부른다 — retreatUntil이 곧바로 이어지는
            // AssignAttack의 ScheduleMoveAfter 인수인계 시각이라, 호출을 빼면 그 구조가 흔들린다.
            // 거리가 minMoveDistance 이하면 ScheduleMove가 wantsLocomotion을 false로 잡아 제자리 Run도 안 난다.

            // 물러날 자리는 디렉터가 무대 안으로 잘라서 준다. 계속 상대를 보고 있어야 하므로 회전은 그대로 둔다.
            Vector3 target = distance > 0f ? retreatTarget : transform.position;
            target.y = transform.position.y; // 무대 계산은 평면이라 높이가 실려 오지 않게.

            float duration = Mathf.Max(retreatDuration, 0.01f);
            retreatUntil = Time.time + duration;
            ScheduleMove(transform.position, target, Time.time, retreatUntil);
        }

        /// <summary>
        /// 포즈 전사의 원본이 되는 스키닝 렌더러. 시체가 이 본 배열을 순서 그대로 물려받는다.
        ///
        /// <para><b>본이 가장 많은 렌더러를 고른다.</b> 캐릭터는 몸통 말고도 칼·검집처럼
        /// 본 한두 개짜리 렌더러를 달고 있고, 계층 순서상 그쪽이 먼저 잡히는 경우가 있다
        /// (예: <c>T-Pose.FBX</c>는 첫 렌더러가 본 1개짜리 <c>BladeL</c>이다).
        /// 그걸 집으면 시체에 본이 1개만 전사되어 <b>T-포즈로 튄다</b>.</para>
        /// </summary>
        public SkinnedMeshRenderer SourceSkinned
        {
            get
            {
                if (sourceSkinned != null) return sourceSkinned;

                foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.bones == null) continue;
                    if (sourceSkinned == null || r.bones.Length > sourceSkinned.bones.Length) sourceSkinned = r;
                }

                return sourceSkinned;
            }
        }

        private SkinnedMeshRenderer sourceSkinned;

        /// <summary>
        /// 예약된 공격/견제/리액션을 <b>아무 연출도 내지 않고</b> 버린다. 패턴이 취소될 때(재시도 되감기)
        /// 그 패턴을 겨누고 있던 적을 놓아주는 경로다.
        ///
        /// <para><b>⚠ <see cref="Resolve"/>를 쓸 수 없다.</b> 그쪽은 실패에서 <b>반드시</b> 패링/회피로
        /// 크로스페이드하므로, 오지도 않은 칼에 적이 막는 모션을 한다.</para>
        ///
        /// <para><b>⚠ 그래도 <see cref="Phase.Windup"/>은 빠져나와야 한다.</b>
        /// <see cref="ApplyLocomotion"/>이 그 상태에서 스스로 물러나므로, 그냥 예약만 지우면
        /// <c>Windup</c>을 빠져나오는 경로가 (<see cref="Resolve"/>·<see cref="MarkDying"/>뿐이라)
        /// 사라져 <b>적이 영구히 갇힌다</b>(§11-10이 겪은 부류).</para>
        /// </summary>
        public void AbortPendingAction()
        {
            pendingKeyReaction = null;
            hasPendingAttack = false;
            hasPendingReaction = false;

            if (Current == Phase.Windup) Current = Phase.Recover;
        }

        /// <summary>처치 확정 표시. 실제 연출(시체 교체)은 디렉터가 임팩트 시각에 실행한다.</summary>
        public void MarkDying()
        {
            StopWander();
            Current = Phase.Dying;
            hasPendingAttack = false;
            pendingKeyReaction = null;
            hasPendingReaction = false;
            moving = false;
        }

        /// <summary>
        /// 처치 — <b>정적 프록시 경로 전용</b>이다. 스키닝 본체를 감추고 미리 구운 조각으로 교체해 갈라뜨린다.
        ///
        /// <para>휴머노이드(스킨드) 세트는 이 경로를 타지 않는다 — 시체 프리팹으로 통째로 교체되며
        /// 그 처리는 <see cref="EnemyDirector"/>가 한다(산 적은 풀로 반납되므로 뷰가 자기 소멸을 주관할 수 없다).</para>
        /// </summary>
        /// <param name="set">
        /// <b>조각을 빌려 온 바로 그 세트여야 한다.</b> 여기서 <c>Definition.DeathSliceSet</c>을 다시 읽으면
        /// 디렉터가 패턴 세트에서 조각을 빌렸을 때 <b>조각과 배치 오프셋이 서로 다른 세트에서 나온다</b> —
        /// 조각 수가 다르면 남는 조각이 피벗에 뭉치고, 세트가 null이면 적이 사라지지도 않는다.
        /// </param>
        public void Kill(SliceSet set, IReadOnlyList<SlicePiece> pieces, float scatterSpeed, float scatterSpin, int pieceLayer)
        {
            MarkDying();

            if (set == null || pieces == null || pieces.Count == 0) return;

            SetRenderersEnabled(false);

            var offsets = set.PieceLocalOffsets;
            var dirs = set.PieceScatterDirs;
            int n = pieces.Count;

            for (int i = 0; i < n; i++)
            {
                if (pieces[i] == null) continue;

                Vector3 local = i < offsets.Length ? offsets[i] : Vector3.zero;
                Vector3 dir = i < dirs.Length ? dirs[i] : Vector3.zero;

                if (dir.sqrMagnitude < 1e-6f)
                {
                    float angle = 360f * i / Mathf.Max(n, 1) * Mathf.Deg2Rad;
                    dir = new Vector3(Mathf.Cos(angle), 0.3f, Mathf.Sin(angle));
                }

                pieces[i].Place(transform, local);

                // 서 있는 적이므로 승계할 이동 속도가 없다 — 그 자리에서 무너진다.
                Vector3 worldDir = transform.TransformDirection(dir);
                Vector3 axis = Random.onUnitSphere;
                pieces[i].Launch(Vector3.zero, worldDir, scatterSpeed, axis, Random.Range(-scatterSpin, scatterSpin), pieceLayer);
            }
        }

        /// <summary>곡이 끝날 때 남은 적을 없애는 연출. <b>절단이 아니다</b> — 베지 않았으니 갈라지면 안 된다.</summary>
        /// <param name="dissolveMaterial">
        /// 소멸 동안만 입는 머티리얼. <b>없으면 진행을 밀어도 화면에 아무 일도 일어나지 않는다</b> —
        /// 평소 입는 툰 머티리얼에는 <c>_Dissolve</c>가 없어서 시간만 흐르다 그냥 사라진다.
        /// </param>
        public void Dissolve(float duration, Material dissolveMaterial = null)
        {
            if (dissolving) return;

            dissolveSwap.Begin(renderers, dissolveMaterial, propertyBlock);
            SetDissolveAmount(0f);
            dissolving = true;
            dissolveStart = Time.time;
            dissolveDuration = Mathf.Max(duration, 0.01f);
            Current = Phase.Dying;
            hasPendingAttack = false;
            hasPendingReaction = false;
            moving = false;
        }

        /// <summary>
        /// 균열에서 나오는 등장 연출을 시작한다. <b><see cref="Dissolve"/>의 시간축을 뒤집은 쌍둥이</b>다 —
        /// 저쪽은 온전한 몸에서 사라지고, 이쪽은 늘어난 몸에서 <b>제 모양으로 돌아온다</b>.
        ///
        /// <para><b>줄은 균열에 붙어 있다.</b> 늘어남 길이가 상수가 아니라 <b>균열까지의 실제 거리</b>라,
        /// 적이 자리로 갈수록 줄이 그만큼 길어진다 — 끊기지 않고 균열과 몸이 이어진 채로 나온다.</para>
        ///
        /// <para><b>도착한 뒤가 둘로 갈린다.</b> <paramref name="snapDuration"/> 동안 줄이 끊겨 구로 뭉치고
        /// (이때까지는 <b>아직 구</b>다), 그 다음 <paramref name="restoreDuration"/> 동안 스캔 띠가
        /// 꼬리에서 머리로 쓸려 오며 <b>구가 제 모양으로 돌아온다</b>.
        /// ⚠ 둘을 한 구간에서 같이 흘리면 줄이 회수되는 동안 이미 사람 형태라 <b>구로 뭉치는 순간이 없다</b>.</para>
        ///
        /// <para><b>⚠ 머티리얼이 없으면 아무 일도 일어나지 않는다</b> — 평소 입는 툰 머티리얼에는
        /// <c>_Warp</c>가 없어서 값만 흐르다 만다(<see cref="Dissolve"/>와 같은 함정).</para>
        /// </summary>
        public void BeginSpawnWarp(Vector3 riftPosition, Vector3 slot, float travelEndTime,
            float snapDuration, float restoreDuration, float sphereRadius, Material warpMaterial)
        {
            if (warpMaterial == null || dissolving) return;

            dissolveSwap.Begin(renderers, warpMaterial, propertyBlock);
            warpRiftPosition = riftPosition;
            warpTravelEnd = travelEndTime;
            warpSnapDuration = Mathf.Max(snapDuration, 0.01f);
            warpRestoreDuration = Mathf.Max(restoreDuration, 0.01f);
            warpSphereRadius = Mathf.Max(sphereRadius, 0.01f);
            warpAnchorStretch = 0f;

            // ⚠ 첫 프레임에는 적이 균열 <b>위에</b> 있어 방향이 0이다. 자리에서 균열을 보는 방향이
            // 그때의 정답이고(뒤로 끌린다), 그 뒤로는 실제 위치가 그 값을 대체한다.
            Vector3 fallback = riftPosition - slot;
            warpFallbackDirection = fallback.sqrMagnitude > 0.0001f ? fallback.normalized : transform.forward;

            MeasureWarpExtents();

            warping = true;
            TickSpawnWarp();
        }

        /// <summary>
        /// 지금 등장 연출 중인가. <b>상대 배정에서 빼는 데 쓴다</b> —
        /// 배회·기습·이격은 <see cref="BusyReasonBy"/>가 이미 같은 사실로 거른다.
        /// </summary>
        public bool SpawnWarping => warping;

        /// <summary>
        /// 줄의 길이와 스캔 띠를 민다. <b>축은 매 프레임 다시 잡는다</b> — 적이 자리로 이동하면서
        /// 균열과의 방향이 바뀌고, 줄은 언제나 <b>균열에 붙어</b> 있어야 한다.
        ///
        /// <para><b>구간이 셋이고 각 구간이 미는 값이 다르다</b> — 이동은 길이만, 끊김은 길이만(구 유지),
        /// 원복은 <c>_Warp</c>만. 한 구간에서 둘을 같이 밀면 그 사건이 화면에서 뭉개진다.</para>
        /// </summary>
        private void TickSpawnWarp()
        {
            float now = Time.time;
            Vector3 toRift = warpRiftPosition - transform.position;
            float distance = toRift.magnitude;
            Vector3 axis = distance > 0.0001f ? toRift / distance : warpFallbackDirection;

            float stretch;
            float band;

            if (now < warpTravelEnd)
            {
                // 이동 구간: 꼬리가 균열에 앉아 있다. 멀어지는 만큼 줄이 길어진다.
                stretch = distance;
                warpAnchorStretch = distance;
                band = 1f;
            }
            else if (now < warpTravelEnd + warpSnapDuration)
            {
                // 끊김 구간: 줄이 균열에서 놓여 자리로 빨려 든다. <b>몸은 아직 구다</b>(band = 1).
                //
                // ⚠ 선형으로 줄이면 "끊겼다"가 아니라 "천천히 짧아진다"로 읽힌다. 세제곱 ease-out이라
                // 첫 프레임에 대부분이 딸려 들어오고 꼬리만 남아 따라온다.
                float p = Mathf.Clamp01((now - warpTravelEnd) / warpSnapDuration);
                float eased = 1f - (1f - p) * (1f - p) * (1f - p);
                stretch = Mathf.Lerp(warpAnchorStretch, 0f, eased);
                band = 1f;
            }
            else
            {
                // 원복 구간: 줄은 이미 없다. 띠가 꼬리에서 머리로 쓸려 오며 구가 제 모양이 된다.
                float p = Mathf.Clamp01((now - warpTravelEnd - warpSnapDuration) / warpRestoreDuration);
                stretch = 0f;
                band = 1f - p;

                if (p >= 1f)
                {
                    SetWarp(0f, Vector3.zero, axis);
                    warping = false;
                    dissolveSwap.Restore(); // ⚠ 안 되돌리면 늘어남 머티리얼을 입은 채로 계속 싸운다
                    return;
                }
            }

            SetWarp(band, axis * stretch, axis);
        }

        /// <summary>소멸이 끝났는지. 디렉터가 회수 시점을 잡는 데 쓴다.</summary>
        public bool DissolveFinished => dissolving && Time.time >= dissolveStart + dissolveDuration;

        // ── 루프 ────────────────────────────────────────────────────────────────

        private Material[][] originalMaterials;
        private bool materialsSwapped;

        /// <summary>
        /// 종류의 머티리얼 바꿔치기를 건다(<see cref="EnemyDefinition.Remap"/>). <b>대여마다 원본에서 다시 만든다</b> —
        /// 같은 프리팹을 여러 종류가 나눠 써서 풀의 인스턴스가 이전 종류의 색을 물려받으면 안 된다(§10).
        /// </summary>
        private void ApplyMaterialSwaps(EnemyDefinition definition)
        {
            if (originalMaterials == null) return;
            bool swap = definition != null && definition.HasMaterialSwaps;
            if (!swap && !materialsSwapped) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                var source = originalMaterials[i];
                if (!swap) { renderers[i].sharedMaterials = source; continue; }

                var next = new Material[source.Length];
                for (int k = 0; k < source.Length; k++) next[k] = definition.Remap(source[k]);
                renderers[i].sharedMaterials = next;
            }

            materialsSwapped = swap;
        }

        private void CreateWeaponDrop()
        {
            if (droppedWeapon == null) return;

            // 원본을 잠깐 끄고 복제한다 — 사본의 트레일 등이 Awake에서 자기 리소스를 만들기 전에 떼기 위해.
            // ponytail: 풀 루트가 꺼져 있어 이 Awake는 첫 대여 때 돈다 — 곡 도중 보충 대여면 그 한 번이 히치다(지금은 튜토리얼 자리 배치만 쓴다).
            bool wasActive = droppedWeapon.gameObject.activeSelf;
            droppedWeapon.gameObject.SetActive(false);
            var copy = Instantiate(droppedWeapon.gameObject, transform);
            droppedWeapon.gameObject.SetActive(wasActive);

            copy.name = droppedWeapon.name + "_Drop";
            // 사본은 칼 모양만 — 트레일 같은 동작 컴포넌트는 뗀다
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            weaponDrop = copy.AddComponent<WeaponDrop>();
            weaponDrop.Init(transform);
        }

        /// <summary>
        /// 칼을 놓는다 — 사본을 지금 칼 자리에서 떨어뜨리고 돌려준다. 칼이 없거나 사본이 아직 바닥에 있으면 null.
        /// 절단 순간(<c>EnemyDirector.SwapToCorpse</c>) 산 적을 풀로 돌려보내기 <b>전에</b> 부른다.
        /// </summary>
        public WeaponDrop DropWeapon(float groundY)
        {
            if (weaponDrop == null || droppedWeapon == null || weaponDrop.InUse) return null;

            float dt = Mathf.Max(Time.deltaTime, 1e-3f);
            Vector3 velocity = (weaponPosition - weaponPrevPosition) / dt;
            weaponDrop.Begin(droppedWeapon.position, droppedWeapon.rotation, velocity, groundY);
            return weaponDrop;
        }

        void LateUpdate()
        {
            // 놓는 순간의 칼 속도 — 마지막 두 프레임의 위치 차(애니메이션이 끝난 뒤 위치)
            if (droppedWeapon == null) return;
            weaponPrevPosition = weaponPosition;
            weaponPosition = droppedWeapon.position;
        }

        void Update()
        {
            if (hitStopped && Time.time >= hitStopReleaseTime)
            {
                hitStopped = false;

                if (hitStopFroze == FrozenSlot.Death) animator.SetFloat(deathSpeedHash, deathSpeed);
                else animator.SetFloat(attackSpeedHash, lastAttackSpeed);
            }

            if (dissolving)
            {
                float p = Mathf.Clamp01((Time.time - dissolveStart) / dissolveDuration);
                SetDissolveAmount(p);
                return;
            }

            // ⚠ 소멸과 달리 return하지 않는다 — 늘어난 채 자리까지 이동해야 한다.
            if (warping) TickSpawnWarp();

            TickPendingKeyReaction();
            TickMove();
            TickWander();    // 진짜 이동이 없을 때만 실제로 움직인다(CanWander가 moving을 거른다)
            TickUpperBody(); // ⚠ TickWander 안이 아니다 — 배회가 끝나도 웨이트는 계속 내려가야 한다
            TickGaze();      // 이동이 없을 때만 실제로 돈다(TickMove가 회전을 소유한다)
            TickExchangeRestore();
            TryStartAttack();
            TryStartReaction();
        }

        private void TickExchangeRestore()
        {
            if (exchangeRestoreAt <= 0f || Time.time < exchangeRestoreAt) return;
            exchangeRestoreAt = 0f;
            if (hitStopped) return;

            animator.SetFloat(attackSpeedHash, exchangeRestoreSpeed);
            lastAttackSpeed = exchangeRestoreSpeed;
        }

        /// <summary>
        /// 예약된 리액션(피격·패링)을 <b>임팩트 시각</b>에 재생한다. 확정 즉시가 아닌 이유는
        /// 칼이 닿는 순간이 <c>Deadline + ImpactOffset</c>이기 때문 — 확정보다 <c>goodWindow</c>만큼 뒤다.
        ///
        /// <para><b>Attack 슬롯을 쓴다</b>(견제와 같은 규율 — 새 애니메이터 스테이트를 만들지 않는다).
        /// 리액션 시점에 적의 공격은 이미 끝났고 <c>Attacker.Player</c>면 애초에 없다.
        /// 그 덕에 히트스톱이 <c>AttackSpeed = 0</c> 하나로 리액션까지 얼린다.</para>
        /// </summary>
        private void TryStartReaction()
        {
            if (!hasPendingReaction || Time.time < pendingReactionStart) return;
            if (Current == Phase.Dying) { hasPendingReaction = false; return; }

            hasPendingReaction = false;

            // 배속은 저작값 그대로다 — 맞추러 갈 미래의 시각이 없다(임팩트는 지금이다).
            PlayAttack(pendingReaction, pendingReaction.Speed);
            reactionUntil = Time.time + Mathf.Max(reactionHoldDuration, 0f);
        }

        /// <summary>
        /// 리액션을 임팩트보다 <b>얼마나 먼저</b> 시작할지(초).
        ///
        /// <para><b>폴백 방향이 견제와 반대다.</b> <see cref="ClipAlignment.ResolvedImpactSpan"/>은
        /// <c>ImpactTime</c>이 없으면 트림 끝으로 폴백하는데, 그 규칙을 그대로 쓰면
        /// <b>클립 끝이 임팩트에 붙어 맞기도 전에 다 젖혀져 있다</b>. 리액션은 맞는 순간이 곧 시작이므로
        /// 미지정이면 <b>0</b>(임팩트에 시작)이고, 찍혀 있을 때만 그만큼 앞당긴다
        /// (예: 몸이 먼저 움츠러들었다가 맞는 클립).</para>
        /// </summary>
        private static float ReactionLead(ClipAlignment reaction) =>
            reaction.ImpactTime > 0f ? reaction.ResolvedImpactSpan / reaction.Speed : 0f;

        private void TickMove()
        {
            // 리액션이 끝나는 순간 로코모션을 이어받는다(리액션 중에는 ApplyLocomotion이 스스로 물러난다).
            if (reactionUntil > 0f && Time.time >= reactionUntil)
            {
                reactionUntil = 0f;
                ApplyLocomotion();
            }

            if (!moving) return;

            float t = Mathf.Clamp01((Time.time - moveStart) / (moveEnd - moveStart));
            transform.position = Vector3.Lerp(moveFrom, moveTo, t);
            transform.rotation = Quaternion.Slerp(faceFrom, faceTo, t);

            if (t < 1f) return;

            // 이어 붙은 구간이 있으면 여기서 인수인계한다(후퇴 → 접근).
            if (hasQueuedMove)
            {
                hasQueuedMove = false;
                // 이어받는 구간도 끝까지 끌지 않는다 — 후퇴 뒤 접근이 기어가면 같은 증상이 난다.
                ScheduleMove(moveTo, queuedTo, Time.time, EarliestArrival(moveTo, queuedTo, queuedEnd));
                ScheduleFace(queuedFace);
                return;
            }

            moving = false;
            wantsLocomotion = false;
            if (Current == Phase.Enter || Current == Phase.Recover) Current = Phase.RingIdle;

            ApplyLocomotion(); // 도착했으니 다시 선다
        }

        /// <summary>예약된 공격의 시작 시각에 도달하면 재생한다. 남은 시간 기준으로 배속을 재계산해 임팩트를 정렬한다.</summary>
        private void TryStartAttack()
        {
            if (!hasPendingAttack || attackStarted || Time.time < pendingScheduleStart) return;

            float speed = pendingAttack.ResolvePlaySpeed(Time.time, pendingImpactTime, pendingMaxSpeed, out bool clamped);

            // 견제는 클램프돼도 경고하지 않는다 — 닿지 않는 동작이라 정렬이 어긋날 것이 없고,
            // 넘친 구간은 성패 확정의 리액션 크로스페이드가 끊는다(의도된 동작).
            if (clamped && !pendingIsFeint)
            {
                Debug.LogWarning(
                    $"[EnemyView] '{name}' 공격 클립이 배속 상한({pendingMaxSpeed:0.0})에 걸려 임팩트 정렬이 어긋납니다. " +
                    $"클립의 ImpactTime을 앞으로 당기세요.", this);
            }

            PlayAttack(pendingAttack, speed);
            attackStarted = true;
            Current = Phase.Windup;
        }

        /// <summary>
        /// 사망 클립을 재생하고 <b>절단이 일어날 시각</b>(= 임팩트 프레임)을 돌려준다.
        /// 클립이 있든 없든 같은 값이다 — 칼이 지나가는 순간 갈라진다.
        ///
        /// <para><b>공유하는 것은 임팩트 순간 하나뿐이다.</b> 플레이어 공격과 이 클립은 길이도 저작 배속도
        /// 압축을 유발하는 제약도 달라 배속이 같아질 이유가 없다 — 시작이나 끝을 맞추는 정렬은 성립하지 않는다.
        /// 각자 <paramref name="impactTime"/>이라는 같은 절대 시각에 <b>자기 임팩트 프레임</b>이 오도록
        /// 자기 시작 시점과 자기 배속을 역산한다.</para>
        ///
        /// <para><b>지금 즉시 시작한다.</b> 처치 확정보다 이른 시각은 알 수가 없기 때문 —
        /// 성패가 마지막 노드 입력에서야 정해진다. 그래서 임팩트까지 남은 실시간은
        /// <c>goodWindow</c>(0.1초) + <c>impactOffset</c>뿐이고, 정렬은 배속이 담당한다.</para>
        ///
        /// <para>⚠ <b>배속은 클립 전체에 걸린다.</b> <c>ResolvePlaySpeed</c>는 임팩트 <i>이전</i> 구간을
        /// 남은 시간에 맞추려 배속을 올리는데, 그 값이 Speed Multiplier라 <b>쓰러지는 구간까지 같이 빨라지고
        /// 반환하는 절단 시각도 그만큼 당겨진다.</b> 즉 사망 클립의 ImpactTime 위치가 쓰러지는 속도를 정한다 —
        /// 트림 시작 근처에 찍어야 한다(죽는 모션은 원래 '맞는 순간'이 시작점이라 자연스럽게 맞는다).</para>
        /// </summary>
        public float AssignDeath(ClipAlignment death, float impactTime, float maxSpeed)
        {
            StopWander();
            hasPendingAttack = false;
            hasPendingReaction = false;
            Current = Phase.Dying;
            reactionUntil = 0f;
            retreatUntil = 0f;
            hitStopped = false;
            deathDur = 0f; // 클립 없는 경로에서 이전 대여의 스냅샷이 남지 않도록.

            // 클립이 없으면 예전 그대로 임팩트에 터진다. placeholder가 물려 있으면 그게 재생된다.
            if (death == null || !death.IsUsable)
            {
                ClearDuelSpot(impactTime);
                return impactTime;
            }

            float speed = death.ResolvePlaySpeed(Time.time, impactTime, maxSpeed, out bool clamped);
            if (clamped)
            {
                Debug.LogWarning(
                    $"[EnemyView] '{name}' 사망 클립이 배속 상한({maxSpeed:0.0})에 걸려 임팩트 정렬이 어긋납니다. " +
                    $"클립의 ImpactTime을 트림 시작 쪽으로 당기세요.", this);
            }

            PlayDeath(death, speed);

            deathSpeed = Mathf.Max(speed, 0.01f);
            deathDur = death.ResolvedDuration;

            // 절단은 임팩트 프레임이다 — 칼이 지나가는 그 순간 갈라진다.
            // (클립 트림 끝에 걸면 쓰러지는 걸 다 본 뒤에야 갈라져 타격 순간과 어긋난다.)
            ClearDuelSpot(impactTime);
            return impactTime;
        }

        /// <summary>
        /// 임팩트 프레임에서 <b>사망 클립만</b> 멈춘다(<c>DeathSpeed = 0</c>). 해제되면 원래 배속으로 이어진다.
        ///
        /// <para><b>플레이어와 같은 '밀기' 모델이다.</b> 절단이 임팩트 바로 그 순간이라(§11-3)
        /// 정지 창 안에 흡수할 잔여가 <b>0</b>이다 — 캐치업이 원리적으로 불가능하므로
        /// <b>절단 시각을 정지 시간만큼 뒤로 민다</b>. 안 밀면 멈춘 그 프레임에 몸이 갈라져 정지가 안 보인다.</para>
        ///
        /// <para><b>새 절단 시각을 돌려준다.</b> 배속은 이 뷰가 알고 시각은 <c>EnemyDirector</c>가 드는 구조라,
        /// 반환값으로 <c>PendingKill.burstTime</c>을 갱신하지 않으면 <b>둘이 갈라진다</b>.</para>
        /// </summary>
        public float ApplyHitStop(float duration, float burstTime, bool pushBurst = true)
        {
            if (animator == null || duration <= 0f || hitStopped) return burstTime;

            bool dying = Current == Phase.Dying && deathDur > 0f;

            // 살아 있는 적은 Attack 슬롯이 돌고 있을 때만 얼릴 것이 있다(리액션도 그 슬롯을 쓴다 —
            // TryStartReaction). 순수 Idle이면 멈출 그림이 없으므로 그냥 지나간다.
            bool reacting = !dying && Time.time < reactionUntil;
            if (!dying && !reacting) return burstTime;

            hitStopReleaseTime = Time.time + duration;
            hitStopped = true;
            hitStopFroze = dying ? FrozenSlot.Death : FrozenSlot.Attack;

            animator.SetFloat(dying ? deathSpeedHash : attackSpeedHash, 0f);

            // 절단은 임팩트 바로 그 순간이라 정지 시간만큼 밀어야 한다. 살아 있는 적은 밀 절단이 없다.
            // ⚠ pushBurst가 false면 밀지 않는다 — 마지막 베기 이전의 스톱(다중 히트스톱)이 그 경우다.
            // 스톱 수만큼 밀면 몸이 갈라지는 순간이 마지막 칼질보다 한참 뒤가 된다.
            return dying && pushBurst ? burstTime + duration : burstTime;
        }

        /// <summary>
        /// 죽으면서 결투 위치를 비켜 준다. 승격은 처치 확정 즉시 일어나므로
        /// <b>다음 상대가 시체가 선 자리로 걸어 들어온다</b> — 예전에는 임팩트에 사라져 문제가 없었다.
        /// </summary>
        private void ClearDuelSpot(float until)
        {
            if (deathClearOffset <= 0f) return;

            Vector3 back = Vector3.ProjectOnPlane(-transform.forward, Vector3.up);
            if (back.sqrMagnitude < 1e-6f) return;

            // ApplyLocomotion은 Phase.Dying에서 스스로 물러나므로 사망 클립을 덮지 않는다.
            ScheduleMove(transform.position, transform.position + back.normalized * deathClearOffset, Time.time, until);
        }

        private void PlayDeath(ClipAlignment alignment, float speed)
        {
            if (animator == null) return;

            // 슬롯을 Attack과 나눈다 — 적이 공격 도중에 죽으면 같은 슬롯을 덮어 진행 중인 클립이 튄다.
            if (overrideController != null && deathPlaceholder != null)
                overrideController[deathPlaceholder] = alignment.Clip;

            animator.SetFloat(deathSpeedHash, speed);

            // fixedTimeOffset은 '스테이트 재생 초'라 speed가 곱해진다 — 클립 초를 speed로 나눠 넘겨야 맞다.
            animator.CrossFadeInFixedTime(deathStateHash, crossFadeDuration, 0, alignment.StartOffset / Mathf.Max(speed, 0.01f));
        }

        private void PlayAttack(ClipAlignment alignment, float speed, float crossFadeOverride = -1f, float skipClipSeconds = 0f)
        {
            if (animator == null || overrideController == null || attackPlaceholder == null) return;

            overrideController[attackPlaceholder] = alignment.Clip;
            animator.SetFloat(attackSpeedHash, speed);
            lastAttackSpeed = speed; // 히트스톱 해제가 되돌릴 값
            exchangeRestoreAt = 0f;  // 새 클립 — 앞 합의 따라잡기 복원은 의미를 잃는다(합 재생은 호출 뒤 다시 세운다)

            float fade = crossFadeOverride >= 0f ? crossFadeOverride : crossFadeDuration;

            // fixedTimeOffset은 '스테이트 재생 초'라 speed가 곱해진다 — 클립 초를 speed로 나눠 넘겨야 맞다.
            animator.CrossFadeInFixedTime(attackStateHash, fade, 0, (alignment.StartOffset + skipClipSeconds) / Mathf.Max(speed, 0.01f));
        }

        /// <summary>
        /// <b>이미 그 스테이트면 아무것도 안 한다.</b> 매 프레임 부르는 경로(배회) 전용이다.
        ///
        /// <para><c>CrossFadeInFixedTime</c>은 같은 대상으로 다시 불러도 <b>전이를 처음부터 재시작</b>한다 —
        /// 매 프레임 부르면 재생 시각이 계속 리셋되어 <b>애니메이션이 멈춘 것처럼 보인다.</b>
        /// 기존 <see cref="CrossFade"/>는 이벤트 때만 불려서 이 문제가 없었다.</para>
        ///
        /// <para>캐시가 아니라 <b>애니메이터의 실제 상태</b>를 본다 — 다른 경로(리액션·공격)가 스테이트를
        /// 바꿔 놓아도 스스로 복구된다.</para>
        /// </summary>
        private void CrossFadeSticky(string stateName)
        {
            if (animator == null || string.IsNullOrEmpty(stateName)) return;

            int hash = Animator.StringToHash(stateName);
            if (!animator.HasState(0, hash)) return;

            if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash) return;
            if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == hash) return;

            animator.CrossFadeInFixedTime(hash, crossFadeDuration, 0);
        }

        private void CrossFade(string stateName)
        {
            if (animator == null || string.IsNullOrEmpty(stateName)) return;

            int hash = Animator.StringToHash(stateName);
            if (!animator.HasState(0, hash)) return; // 미배선 스테이트는 조용히 건너뛴다

            animator.CrossFadeInFixedTime(hash, crossFadeDuration, 0);
        }

        // ── 렌더링 ──────────────────────────────────────────────────────────────

        /// <summary><b>MaterialPropertyBlock으로 인스턴스별 진행.</b> 머티리얼을 공유하면 적 전원이 같이 사라진다.</summary>
        private void SetDissolveAmount(float amount)
        {
            if (renderers == null) return;

            foreach (var r in renderers)
            {
                if (r == null) continue;

                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetFloat(dissolveId, amount);
                r.SetPropertyBlock(propertyBlock);
            }
        }

        /// <summary>
        /// 렌더러마다 <b>축 방향 실제 몸 길이</b>와 그 중점을 잰다. <b>스폰마다 한 번</b>이다.
        ///
        /// <para><b>⚠ 바운즈(AABB)로 재면 줄이 균열에 못 닿는다.</b> 박스 폭은 사람 메쉬가 실제로 차지하는
        /// 길이보다 길어서(실측: 꼬리 정점의 스캔 좌표가 1이 아니라 <b>0.69</b>였다),
        /// 꼬리가 거리의 69%에서 멈춘다 — 16.6m 중 2.3m가 비어 <b>줄이 끊겨 보인다</b>.
        /// 정점 투영의 최소·최대를 쓰면 스캔 좌표가 정확히 0..1에 펴져 <b>꼬리가 균열에 앉는다</b>.</para>
        ///
        /// <para>축은 이동 내내 크게 돌지 않으므로(멀어지는 방향이 거의 일정) 시작 축으로 한 번만 잰다 —
        /// 매 프레임 정점을 훑고 메쉬를 굽을 이유가 없다.</para>
        /// </summary>
        private void MeasureWarpExtents()
        {
            if (renderers == null) return;

            warpSphereCenterWS = transform.position;
            int bestVertexCount = 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                warpSpans[i] = 1f;
                warpCenters[i] = Vector3.zero;
                if (r == null) continue;

                if (!TryReadVertices(r, WarpVertexScratch)) continue;

                Vector3 axis = r.transform.InverseTransformDirection(warpFallbackDirection);
                if (axis.sqrMagnitude < 1e-8f) continue;
                axis.Normalize();

                float min = float.MaxValue;
                float max = float.MinValue;
                Vector3 sum = Vector3.zero;

                foreach (var v in WarpVertexScratch)
                {
                    float proj = Vector3.Dot(v, axis);
                    if (proj < min) min = proj;
                    if (proj > max) max = proj;
                    sum += v;
                }

                warpSpans[i] = Mathf.Max((max - min) * WarpReachMargin, 1e-4f);
                warpCenters[i] = axis * ((min + max) * 0.5f);

                // 구 중심은 <b>정점이 가장 많은 렌더러</b>(= 몸)의 무게중심 하나다. 무기 같은 작은
                // 렌더러가 기준이 되면 구가 몸 밖에 앉는다. ⚠ warpCenters와 다르다 — 저쪽은 축 위의
                // 점이라 가로 성분이 없어 구 중심으로 쓰면 발밑에서 부푼다.
                if (WarpVertexScratch.Count > bestVertexCount)
                {
                    bestVertexCount = WarpVertexScratch.Count;
                    warpSphereCenterWS = r.transform.TransformPoint(sum / WarpVertexScratch.Count);
                }
            }
        }

        /// <summary>
        /// 정점을 <paramref name="into"/>에 읽는다. <b>스킨드는 지금 포즈로 굽는다</b> —
        /// 쉬는 포즈(A포즈)는 실제 재생 포즈보다 넓어서, 그걸로 재면 스캔 좌표가 1에 못 닿고
        /// <b>꼬리가 균열 앞에서 끊긴다</b>(실측: 0.69 -> 0.84 -> 1.0으로 좁혀 온 지점이다).
        ///
        /// <para><c>useScale: false</c>여야 한다 — 셰이더가 쓰는 공간이 스케일 이전의 오브젝트 공간이고,
        /// 스케일은 <c>InverseTransformVector</c>가 이미 반영한다. 켜면 두 번 곱해진다.</para>
        /// </summary>
        private static bool TryReadVertices(Renderer renderer, List<Vector3> into)
        {
            if (renderer is SkinnedMeshRenderer skinned)
            {
                if (skinned.sharedMesh == null) return false;
                if (warpBakeScratch == null) warpBakeScratch = new Mesh { hideFlags = HideFlags.HideAndDontSave };

                skinned.BakeMesh(warpBakeScratch, false);
                warpBakeScratch.GetVertices(into);
                return into.Count > 0;
            }

            if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) return false;

            filter.sharedMesh.GetVertices(into);
            return into.Count > 0;
        }

        /// <summary>
        /// 줄(월드 오프셋)과 스캔 띠를 민다(<see cref="SetDissolveAmount"/>와 같은 규율 — 인스턴스별 진행).
        ///
        /// <para><b>⚠ 공간 변환은 반드시 렌더러마다 한다.</b> 정점은 <b>그 렌더러의</b> 오브젝트 공간에 있는데
        /// 모델 자식은 FBX 보정으로 돌아가 있는 경우가 흔하다(현재 적: X축 270도). 루트 기준으로 축을 넘기면
        /// 축이 몸의 <b>두께 방향</b>에 얹혀 스캔 좌표가 사실상 상수가 되고,
        /// 늘어나는 대신 <b>몸이 통째로 조금 밀린다</b>(= 화면에서는 아무 일도 안 일어난다).</para>
        ///
        /// <para><b>길이도 같은 변환을 탄다</b>(<c>InverseTransformVector</c> — 방향이 아니라 벡터다).
        /// 그래서 모델 스케일이 1이 아니어도 줄 끝이 정확히 균열에 앉는다.</para>
        /// </summary>
        private void SetWarp(float band, Vector3 offsetWS, Vector3 axisWS)
        {
            if (renderers == null) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                Vector3 offsetOS = r.transform.InverseTransformVector(offsetWS);
                float length = offsetOS.magnitude;

                // 길이가 0인 프레임(스폰 순간·수축 완료)에도 축은 있어야 한다 — 스캔 좌표가 그 축으로 정의된다.
                Vector3 axisOS = length > 1e-5f
                    ? offsetOS / length
                    : r.transform.InverseTransformDirection(axisWS);

                if (axisOS.sqrMagnitude < 1e-8f) continue;
                axisOS.Normalize();

                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetFloat(WarpId, band);
                propertyBlock.SetVector(WarpAxisId, axisOS);
                propertyBlock.SetVector(WarpCenterId, warpCenters[i]);

                // ⚠ 중심은 점(Point), 반지름은 벡터(Vector)로 옮긴다 — 점은 위치라 이동까지 타야 하고
                // 반지름은 길이라 스케일만 타야 한다. 하나로 뭉뚱그리면 스케일이 1이 아닌 모델에서 어긋난다.
                propertyBlock.SetVector(SphereCenterId, r.transform.InverseTransformPoint(warpSphereCenterWS));
                propertyBlock.SetFloat(SphereRadiusId,
                    r.transform.InverseTransformVector(axisWS * warpSphereRadius).magnitude);
                propertyBlock.SetFloat(WarpSpanId, warpSpans[i]);
                propertyBlock.SetFloat(WarpStretchId, length);
                r.SetPropertyBlock(propertyBlock);
            }
        }

        /// <summary>
        /// 아웃라인 강조를 켜고 끈다. <b>이 적이 지금 특별하다</b>는 표시 — 현재는 기습자에게만 쓴다.
        ///
        /// <para><b>머티리얼을 안 만진다.</b> 서브트리 레이어만 바꾸면 URP의 <c>RenderObjects</c> 피처가
        /// 그 레이어를 골라 아웃라인 머티리얼로 한 번 더 그린다 — 프리팹·머티리얼·셰이더 어느 것도 건드리지 않는다.
        /// 색·두께 튜닝은 전부 그 머티리얼 인스펙터 한 곳에 모인다.</para>
        ///
        /// <para><b>⚠ 끄는 것을 빠뜨리면 강조가 켜진 채 풀에 반납되고 다음 대여가 빛나는 적으로 나온다</b>
        /// (<c>dissolve</c>·상체 웨이트와 같은 부류의 함정). 그래서 <see cref="ResetState"/>도 이걸 부른다.</para>
        /// </summary>
        public void SetHighlight(bool on)
        {
            if (highlightLayer < 0) return;      // 레이어 미설정 — 기능만 꺼진다
            if (highlighted == on) return;

            highlighted = on;
            SetLayerRecursive(transform, on ? highlightLayer : normalLayer);
        }

        private static void SetLayerRecursive(Transform target, int layer)
        {
            target.gameObject.layer = layer;

            for (int i = 0; i < target.childCount; i++)
                SetLayerRecursive(target.GetChild(i), layer);
        }

        private void SetRenderersEnabled(bool value)
        {
            if (renderers == null) return;

            foreach (var r in renderers)
            {
                if (r != null) r.enabled = value;
            }
        }

        /// <summary>풀 반납 직전 복구. 다음 대여에서 이전 상태가 새지 않도록.</summary>
        public void ResetState()
        {
            moving = false;
            wantsLocomotion = false;
            reactionUntil = 0f;   // 안 지우면 다음 대여에서 로코모션이 잠긴 채로 나온다
            pendingKeyReaction = null;   // 안 지우면 다음 대여가 앞선 적의 맞는 동작을 한다
            dissolving = false;
            warping = false;   // 안 끄면 다음 대여가 늘어난 채 나온다
            hasPendingAttack = false;
            hasPendingReaction = false;
            attackStarted = false;
            runningNow = false;   // 안 끄면 다음 대여가 시선 고정이 꺼진 채 나온다
            SetRunSpeed(1f);
            Current = Phase.RingIdle;
            upperBodyOn = false;
            upperBodyWeight = 0f;
            lastUpperClipIndex = -1;
            if (animator != null && upperBodyLayerIndex >= 0) animator.SetLayerWeight(upperBodyLayerIndex, 0f);
            transform.localScale = Vector3.one;
            SetHighlight(false);   // 안 끄면 다음 대여가 빛나는 적으로 나온다
            dissolveSwap.Restore(); // ⚠ 안 되돌리면 다음 대여가 소멸 머티리얼을 입은 채 나온다
            SetDissolveAmount(0f);
            SetRenderersEnabled(true);
        }

        /// <summary>링 대기 중인 적은 애니메이션 계산과 그림자를 끈다 — 무대장치라 풀스펙이 필요 없다.</summary>
        public void ApplyBackgroundBudget(bool isBackground)
        {
            if (animator != null)
                animator.cullingMode = isBackground ? AnimatorCullingMode.CullCompletely : AnimatorCullingMode.AlwaysAnimate;

            if (renderers == null) return;

            var mode = isBackground
                ? UnityEngine.Rendering.ShadowCastingMode.Off
                : UnityEngine.Rendering.ShadowCastingMode.On;

            foreach (var r in renderers)
            {
                if (r != null) r.shadowCastingMode = mode;
            }
        }
    }
}
