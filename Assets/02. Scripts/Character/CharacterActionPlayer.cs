using System;
using System.Collections.Generic;
using PatternSpace;
using UnityEngine;

/// <summary>
/// 캐릭터 액션을 <b>패턴 입력 도중</b> 재생한다.
/// - 성공(베기): 판정 대상이 시작되면, <b>클립의 임팩트 프레임(칼날이 표적을 지나가는 프레임)이 표적 절단 시각에 오도록</b>
///   `시작 = max(임팩트정렬시각 − 임팩트까지의 재생시간, 첫노드)` 지점에 예약해 조기 재생한다.
///   임팩트 프레임 이후의 잔여 구간은 <b>같은 배속으로 그대로 이어 재생</b>되어 마무리 동작이 뒤에 남는다.
///   재생시간은 슬롯의 트림(<c>ClipAlignment</c>의 StartOffset/Duration/ImpactTime)과 배속(Speed, 배속 하한)을 반영하고, 입력 구간이 짧으면 자동으로 더 배속한다(상한 maxAttackSpeed).
/// - 미스(첫 미스 1회): 예약/진행 중이던 성공 애니를 취소한다. 힛(Hit) 클립은 <b>적이 공격자(<c>Attacker.Enemy</c>)일 때만</b>,
///   그것도 첫 미스 순간이 아니라 <b><c>impactTime</c>에 예약해서</b> 재생한다(그때 적 칼이 닿으므로 — 첫 미스 순간엔 아직 오는 중이다).
///   플레이어가 공격자면 적은 애초에 휘두르지 않았으므로 <b>피격 자체가 없고 헛스윙으로 끝난다</b>(적은 제자리에서 패링한다).
///   재생 중이던 베기는 힛 크로스페이드로 즉시 끊긴다.
///
/// <b>정렬 앵커는 표적 절단 시각이다.</b> `임팩트정렬시각 = Deadline + Pattern.ImpactOffset`으로,
/// <see cref="SliceSpace.SliceTargetDirector"/>가 표적 도착에 쓰는 식과 <b>동일하다</b>. 그래서 칼날이 지나가는 순간과
/// 표적이 갈라지는 순간이 구조적으로 일치한다. LastNodeTime이 아니라 Deadline인 이유는 표적 쪽과 같다 —
/// 마지막 노드를 goodWindow 안에 늦게 눌러도 Good 성공이므로, 성패는 Deadline에서야 확정된다.
/// 임팩트 프레임이 오서링되지 않은(0 이하이거나 트림 범위 밖) 패턴은 <b>트림 끝</b>을 임팩트로 간주한다.
///
/// <b>트림 끝(actionEndTime)은 '재생이 끝나는 시각'이 아니다.</b> 클립은 스테이트에 통째로 물려 있어 그 뒤로도 마무리 동작(follow-through)이 계속 재생된다.
/// actionEndTime은 '임팩트 정렬이 끝나 복귀를 시작해도 되는 시각'일 뿐이다. 이 시점에 recoveryHoldDuration 동안 마무리 동작을 웨이트 1로 노출한 뒤(세 경로 공통), 아래 세 경로로 갈린다:
/// - <b>연계 O · 간격 부족</b> — 다음 공격이 comboLinkWindow 안이면서 minRunExposure보다 촘촘히 붙는다. 웨이트를 <b>1로 유지</b>한 채 다음 클립으로 크로스페이드한다(Sprint 생략). 짧은 연계의 웨이트 깜빡임을 막는다.
/// - <b>연계 O · 간격 여유</b> — comboLinkWindow 안이되 다음 공격까지 minRunExposure 이상 남는다. blendOutDuration 동안 웨이트를 0으로 내려 <b>그 사이 base Sprint(Sprint_HS)를 노출</b>하고, 다음 공격에서 다시 올린다. 실측상 이쪽이 주 경로다(채보 연결의 약 95%).
/// - <b>연계 X</b> — comboLinkWindow 밖(곡 공백). blendOutDuration 동안 base Idle(Idle_Anim)로 페이드한다.
///   끝 포즈가 Idle_Anim인 클립은 끝까지 재생한 뒤 블렌드 없이 넘긴다(docs/IdleEndPose). 납도(Release)는 없다 — Idle이 칼을 든 자세다.
///
/// <b>base 로코모션의 소유자는 둘이고 시간으로 갈린다.</b> 도착 전(<c>convergeUntil</c>까지)은 수렴이 주인이고
/// <see cref="HandleDuelScheduled"/>가 이동 속도에 맞춰 Sprint/Quickshift를 건다. 도착 뒤는 복귀가 주인이고 언제나 <b>Idle</b>이다 —
/// 움직이지 않는데 달리는 클립을 걸면 제자리에서 달린다(<c>SwitchBaseStateUnlessConverging</c>이 수렴 중에는 물러나므로,
/// 복귀 경로가 실제로 실행되는 때는 이미 도착해 서 있는 순간뿐이다). 전환은 Attack 웨이트에 가려진 동안 일어나 눈에 띄지 않는다.
/// 세 경로 모두 actionEndTime에 AttackSpeed를 1로 되돌려 마무리 동작이 배속으로 지나가지 않게 한다.
///
/// AnimatorOverrideController로 듀얼 슬롯(Attack_A, Attack_B)을 교대로 교체하며 재생해 모션 끊김(Popping)을 방지한다. 재생할 클립이 없으면 무연출로 넘어간다.
///
/// <b>확장 포인트</b>: <see cref="OnSwingBegan"/> / <see cref="OnSwingEnded"/>가 스윙(베기) 트림 구간의 시작·끝을 알린다.
/// '칼을 휘두르는 동안'에만 붙는 연출(무기 트레일 등)은 이 이벤트만 구독해 붙인다 — 본체를 고치지 않는다.
/// </summary>
public class CharacterActionPlayer : MonoBehaviour
{
    [SerializeField] private PatternHandler handler;
    [SerializeField] private Animator animator;

    [Tooltip("누가 휘두르는지(Attacker)를 물어볼 대상. 비우면 언제나 Attacker.Player로 본다(디버그 경로).")]
    [SerializeField] private EnemySpace.EnemyDirector enemyDirector;

    [Tooltip("한 번 멈추는 시간을 물어볼 대상(다중 히트스톱의 정지 예산). 비우면 예산이 0 —\n" +
             "추가 스톱은 여전히 걸리지만 마지막 베기 정렬은 따라잡기가 맡는다.")]
    [SerializeField] private HitStopDirector hitStopDirector;

    [Header("Animator Slot")]
    [Tooltip("첫 번째 슬롯 스테이트 이름.")]
    [SerializeField] private string attackStateAName = "Attack_A";
    [Tooltip("두 번째 슬롯 스테이트 이름.")]
    [SerializeField] private string attackStateBName = "Attack_B";
    [Tooltip("액션 모션이 재생되는 레이어 이름.")]
    [SerializeField] private string attackLayerName = "Attack Layer";
    [Tooltip("Attack_A 스테이트에 물려 있는 첫 번째 더미 placeholder 클립.")]
    [SerializeField] private AnimationClip placeholderA;
    [Tooltip("Attack_B 스테이트에 물려 있는 두 번째 더미 placeholder 클립.")]
    [SerializeField] private AnimationClip placeholderB;
    [Tooltip("Attack 스테이트의 Speed Multiplier 파라미터 이름.")]
    [SerializeField] private string attackSpeedParam = "AttackSpeed";

    [Header("Base Locomotion")]
    [Tooltip("base 로코모션 레이어 이름. Attack Layer 웨이트가 0일 때 이 레이어가 드러난다.")]
    [SerializeField] private string runningLayerName = "Running Layer";
    // FormerlySerializedAs를 쓰지 않는다 — 이 필드는 값이 아니라 '의미'가 바뀌었다(달리는 스테이트 → 서는 스테이트).
    // 옛 값("Run")을 끌고 오면 삭제된 스테이트를 가리켜 base 전환이 조용히 실패한다.
    [Tooltip("연계 X(공백 복귀) 시 드러낼 base 스테이트 이름. 곡이 비었으면 달릴 이유가 없으므로 Idle이 기본이다.")]
    [SerializeField] private string idleStateName = "Katana_Idle";
    [Tooltip("연계 O·간격 여유(콤보 사이 노출) 시 드러낼 base 스테이트 이름. 다음 적으로 이동하는 구간이다.")]
    [SerializeField] private string sprintStateName = "Sprint";
    [Tooltip("base 레이어 Idle↔Sprint 포즈 블렌딩 시간(초). base가 Attack 웨이트에 가려진 동안 진행된다.")]
    [SerializeField] private float baseCrossFadeDuration = 0.2f;

    [Header("Idle End Pose (docs/IdleEndPose)")]
    [Tooltip("Idle 스테이트에 물려 있는 원본 클립(Katana_Idle). 오버라이드 키로만 쓴다.")]
    [SerializeField] private AnimationClip baseIdleClip;
    [Tooltip("Idle 스테이트가 언제나 재생하는 클립(Idle_Anim) — Awake에서 baseIdleClip 자리에 꽂는다. " +
             "끝 포즈가 이 클립의 첫 프레임과 같은 액션은 끝까지 재생한 뒤 블렌드 없이 이 클립으로 선다.")]
    [SerializeField] private AnimationClip endPoseIdleClip;
    [Tooltip("끝 포즈가 endPoseIdleClip과 같은 클립 목록. 컨텍스트 메뉴 '끝 포즈 Idle 클립 계산'이 채운다 — 클립을 추가·수정하면 다시 누른다.")]
    [SerializeField] private AnimationClip[] idleEndingClips;
    [Tooltip("계산 메뉴 전용 — 휴머노이드 근육 최대 차가 이 값 이하면 같은 포즈로 본다.")]
    [SerializeField] private float endPoseTolerance = 0.05f;

    [Header("Converge Locomotion")]
    [Tooltip("결투 수렴 구간에서 짧은 이동에 쓸 스테이트 이름.")]
    [SerializeField] private string quickshiftStateName = "Quickshift";
    [Tooltip("Quickshift 스테이트의 Speed Multiplier 파라미터 이름.")]
    [SerializeField] private string quickshiftSpeedParam = "QuickshiftSpeed";
    [Tooltip("Quickshift 스테이트에 물려 있는 클립. 길이를 읽어 배속을 역산하고, 백스텝 교체의 키로도 쓴다.\n" +
             "⚠ 애니메이터의 Quickshift 스테이트에 실제로 물린 그 클립이어야 한다(키가 안 맞으면 교체가 조용히 무시된다).")]
    [SerializeField] private AnimationClip quickshiftClip;

    [Tooltip("뒤로 빠질 때 쓸 대시 클립(Quickshift_B). 비우면 전진 클립 그대로 — 예전 동작.\n" +
             "새 스테이트를 만들지 않고 AnimatorOverrideController로 quickshiftClip 자리를 갈아 끼운다.")]
    [SerializeField] private AnimationClip quickshiftBackClip;
    [Tooltip("Sprint 스테이트의 Speed Multiplier 파라미터 이름.")]
    [SerializeField] private string sprintSpeedParam = "SprintSpeed";
    [Tooltip("탐색 걷기 스테이트 이름. 없으면 걷기도 Sprint 스테이트의 클립 교체로 간다(블렌드 없음).")]
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string walkSpeedParam = "WalkSpeed";
    [Tooltip("Sprint 스테이트에 물려 있는 클립. 탐색 걷기/달리기 교체의 키로 쓴다. 애니메이터의 Sprint 스테이트에 실제로 물린 그 클립이어야 한다(키가 안 맞으면 교체가 조용히 무시된다).")]
    [SerializeField] private AnimationClip sprintClip;
    [Tooltip("Sprint 애니메이션이 1배속으로 보일 이동 속도(m/s). 배속 = 실제 이동속도 ÷ 이 값.\n" +
             "다리 회전이 실제 이동보다 빠르면(발이 미끄러지면) 이 값을 올리고, 느리면 내린다.\n" +
             "상한이 아니다 — 이 값을 넘는 속도로 이동하면 배속도 1을 넘는다.\n" +
             "예: 이동 4.5m/s일 때 이 값이 4.5면 1배속, 2면 2.25배속(다리가 두 배 넘게 빨라짐).")]
    [SerializeField] private float sprintReferenceSpeed = 4.5f;
    [Tooltip("Sprint 배속의 하한/상한(x = 배속). 계산된 배속을 이 범위로 자른다.\n" +
             "⚠ 잘리면 다리 회전과 실제 이동이 어긋난다(발 미끄러짐) — 그림이 무너지는 극단값만 막는 안전장치다.\n" +
             "끄려면 (0.01, 99) 같은 넓은 범위를 넣는다.")]
    [SerializeField] private Vector2 sprintSpeedRange = new Vector2(0.6f, 2f);
    [Tooltip("Sprint를 쓰려면 실제 이동 속도가 이 값(m/s) 이상이어야 한다. 미만이면 Quickshift로 간다 — " +
             "느린 Sprint는 배속이 그만큼 떨어져 제자리에서 다리만 젓는 그림이 된다(실패 후 재접근이 0.9m/s).")]
    [SerializeField] private float minSprintTravelSpeed = 2f;
    [Tooltip("Quickshift 배속의 하한. 창이 클립보다 길어 늘여 쓸 때 무한정 느려지지 않게 막는다. " +
             "1로 두면 늘이지 않는다(클립이 먼저 끝나고 남은 구간은 미끄러진다).")]
    [SerializeField] private float minQuickshiftSpeed = 0.6f;
    [Tooltip("이 거리(m) 미만이면 로코모션을 켜지 않는다 — 제자리에서 발을 구르지 않게.")]
    [SerializeField] private float convergeMinDistance = 0.15f;
    [Tooltip("수렴 로코모션의 판단 근거를 콘솔에 찍는다(에디터 전용). 모션이 안 나올 때 원인을 가른다.")]
    [SerializeField] private bool logConvergeDecision = true;

    [Header("Clips")]
    [Tooltip("적이 공격자인 패턴을 실패했을 때 재생할 피격 리액션 클립들. 번갈아 재생된다.\n" +
             "플레이어가 공격자인 패턴의 실패는 헛스윙이라 이 클립이 쓰이지 않는다.")]
    [SerializeField] private AnimationClip[] hitClips; // Hit1, Hit2

    [Header("Tuning")]
    [Tooltip("공격 간 크로스페이드 시간(초). 연계(콤보)가 주 경로이므로 이 값이 체감 품질을 좌우한다.")]
    [SerializeField] private float attackCrossFadeDuration = 0.15f;
    [Tooltip("이 시간(초) 안에 다음 공격이 시작되면 연계로 본다(Sprint 노출/웨이트 유지 경로).")]
    [SerializeField] private float comboLinkWindow = 1.0f;
    [Tooltip("연계 중, 다음 공격까지 이 시간(초) 이상 남아 있으면 웨이트를 내려 그 사이 Sprint를 노출한다. 미만이면 웨이트 1을 유지해 바로 다음 공격으로 잇는다.")]
    [SerializeField] private float minRunExposure = 0.35f;
    [Tooltip("트림 끝 이후 마무리 동작을 웨이트 1로 노출하는 시간(초). 세 경로 공통.")]
    [SerializeField] private float recoveryHoldDuration = 0.25f;
    [Tooltip("base 로코모션으로 녹아드는 시간(초). 레이어 웨이트를 0으로 내리는 구간.")]
    [SerializeField] private float blendOutDuration = 0.15f;
    [Tooltip("액션 시작 시 레이어 웨이트를 현재값에서 1까지 올리는 시간(초). 복귀 도중 인터럽트될 때의 스냅을 막는다.")]
    [SerializeField] private float layerBlendInDuration = 0.12f;
    [Tooltip("자동 배속(입력 구간이 짧을 때)의 상한.")]
    [SerializeField] private float maxAttackSpeed = 2.5f;

    [Header("Mash (연타)")]
    [Tooltip("연타 타격의 크로스페이드(초). ⚠ 여기가 '역동적인가 흐느적거리는가'를 가르는 값이다.\n" +
             "일반 공격값(0.15초)을 그대로 쓰면 연타 간격(0.16초 수준)과 거의 같아 포즈가 도착하기 전에\n" +
             "다음 타격이 들어온다 — 캐릭터가 영원히 '전환 중'이라 임팩트 포즈가 한 번도 안 보인다.\n" +
             "0에 가까울수록 스냅(2~3프레임에 포즈가 꽂힌다).")]
    [SerializeField] private float mashCrossFadeDuration = 0.04f;

    [Header("Guard · Parry (방어 노드, docs/InputVariety D4)")]
    [Tooltip("막기·패리의 크로스페이드 하한(초). 크로스페이드 = clamp(접촉 시각까지 남은 시간, 하한, 상한) —\n" +
             "지금 자세에서 막기 자세로 섞어 넘어가 적 칼이 닿는 프레임에 자세가 완성된다.")]
    [SerializeField] private float guardBlendMin = 0.04f;

    [Tooltip("막기·패리의 크로스페이드 상한(초).")]
    [SerializeField] private float guardBlendMax = 0.12f;

    [Tooltip("연타 타격을 임팩트 프레임보다 이만큼(초) 앞에서 시작한다.\n" +
             "0이면 임팩트 포즈로 바로 스냅한다(가장 날카롭다).\n" +
             "0.05~0.10이면 칼이 임팩트를 '지나가는' 짧은 궤적이 보인다 — 스윙으로 읽힌다.\n" +
             "⚠ 키울수록 임팩트가 입력보다 늦게 도착해 반응이 무뎌진다.")]
    [SerializeField] private float mashPreRoll = 0.05f;

    [Header("Key Slash (docs/KeySlashCombat)")]
    [Tooltip("키 1~9의 베기 클립. 키를 누를 때마다 그 키의 베기가 나간다(같은 키를 다시 누르면 다음 변주).\n" +
             "EnemyDirector에도 같은 에셋을 꽂는다 — 마지막 키의 절단 각도를 거기서 읽는다.")]
    [SerializeField] private KeySlashSet keySlashSet;

    /// <summary>
    /// 확장 포인트: <b>스윙(베기) 트림 구간의 시작</b>. 무기 트레일처럼 '칼을 휘두르는 동안'에만 붙는 연출이 구독한다.
    /// 피격(Hit) 클립에서는 발행되지 않는다 — 휘두르는 동작이 아니기 때문이다.
    /// </summary>
    public event Action OnSwingBegan;

    /// <summary>
    /// 확장 포인트: <b>스윙 트림 구간의 끝</b>. 트림 끝에 정상 종료될 때뿐 아니라
    /// 다음 액션/피격에 인터럽트될 때도 발행되므로, 구독자는 켜진 채 남지 않는다.
    /// </summary>
    public event Action OnSwingEnded;

    /// <summary>
    /// 확장 포인트: <b>마지막 베기 이전의 칼질이 도달하는 절대 시각</b>. 다중 히트스톱이 이것만 구독한다.
    ///
    /// <para><b>이 시각을 아는 것은 여기뿐이다</b> — 클립 초로 저작된 마크를 월드 시각으로 바꾸려면
    /// 그때의 실제 배속과 재생 시작 시각이 필요하고, 그 둘은 재생하는 배우만 든다(§6).
    /// 반면 "얼마나 멈출까 · 누구를 멈출까"는 여전히 <c>HitStopDirector</c> 하나가 정한다.</para>
    ///
    /// <para>⚠ <b>한 번에 하나씩</b> 발행한다. 정지가 끼면 이후 칼질이 그만큼 밀리므로,
    /// 미리 다 발행하면 두 번째부터 이르게 터진다.</para>
    /// </summary>
    public event Action<float> OnExtraImpact;

    /// <summary>
    /// 확장 포인트: <b>적 칼이 실제로 플레이어에게 닿는 순간</b>(= <c>impactTime</c>). 첫 미스 순간이 아니다.
    /// 체력 감소·카메라 피격 큐가 이 이벤트만 구독한다.
    /// </summary>
    public event Action OnPlayerHit;

    /// <summary>
    /// 확장 포인트: <b>플레이어 애니메이션이 비어 있는 구간</b>(start, end). 도착도 끝나고 마무리 노출도 끝났는데
    /// 다음 액션 클립은 아직 시작 전인, <b>가만히 서 있기만 하는 시간</b>이다.
    ///
    /// <para><b>이 구간을 아는 클래스는 여기뿐이다</b> — 네 값(<see cref="recoveryEndTime"/>·<see cref="convergeUntil"/>·
    /// <see cref="pendingScheduleStart"/>·<c>FirstNodeTime</c>)을 동시에 드는 곳이 여기밖에 없기 때문.
    /// 그래서 이 구간에 무언가를 끼워 넣는 연출(기습 회피 등)은 폴링하지 않고 이 이벤트만 구독한다.</para>
    ///
    /// <para>§11-6 무리 배치가 이 구간을 키웠다 — 무리 안에서는 이동이 0에 가까워
    /// 예전에 대시가 채우던 시간이 통째로 "서 있는 시간"이 됐다.</para>
    /// </summary>
    public event Action<float, float> OnIdleWindow;

    /// <summary>
    /// 지금 액션의 <b>마무리 동작 노출이 끝나는 시각</b>(= 애니메이션이 완전히 마무리되는 시각).
    /// 다음 교전으로의 <b>이동은 이 시각 이후에 시작한다</b>(<c>DuelPlan.PlayerDepartTime</c>) —
    /// 그 전에 움직이면 칼을 휘두르는 채로 미끄러진다. 단 출발 상한(<c>PlayerLatestDepartTime</c>)이 먼저 오면
    /// 마무리를 자르고 떠난다(<see cref="CutForDeparture"/>, docs/ArrivalSnap).
    ///
    /// <para><b>히트스톱이 밀면 이 값도 같이 밀린다</b>(<see cref="ApplyHitStop"/>이 <c>recoveryEndTime</c>을 민다) —
    /// 예약 시점에 읽은 값보다 늦어질 수 있고, 그래서 출발 판단은 <c>PlayerCombatMover</c>가 매 프레임 다시 본다.</para>
    /// </summary>
    public float ActionSettleTime => recoveryEndTime;

    /// <summary>스윙 구간 안인지. 종료 신호가 두 경로(트림 끝 / 인터럽트)로 들어와 중복 발행되지 않게 한다.</summary>
    private bool swingActive;

    // 키 베기는 클립 이벤트에 트레일을 맡기지 않는다 — 이벤트가 없는 클립(MediumAttk1·2)이 있고, Start보다 뒤에 찍힌
    // 이벤트는 준비 동작 동안 트레일을 안 켠다(docs/KeySlashStartPlayback D7). 그래서 그 스윙만 코드가 같은 메시지로
    // 재생 순간에 켜고, 그 베기의 마지막 임팩트(칼이 닿는 순간)에 끈다 — 그 전에 끊기면(인터럽트) 스윙 종료가 끈다.
    // 클립 이벤트와 겹쳐도 StartTrail은 이미 켜져 있으면 반환한다.
    private bool keySlashTrailOn;
    private float keySlashTrailStopAt = float.NaN;

    private AnimatorOverrideController overrideController;
    private int attackLayerIndex = -1;
    private int attackStateAHash;
    private int attackStateBHash;
    private int attackSpeedHash;
    private int runningLayerIndex = -1;
    private int idleStateHash;
    private int sprintStateHash;
    private int quickshiftStateHash;
    private int quickshiftSpeedHash;
    private int sprintSpeedHash;
    private int walkStateHash;
    private int walkSpeedHash;
    private bool hasWalkState;
    private AnimationClip appliedWalkClip;

    /// <summary>
    /// 이 시각까지는 <b>수렴 로코모션이 base 레이어의 주인</b>이다.
    /// <see cref="Update"/>의 복귀 로직은 "액션이 없으면 base는 내 것"이라고 가정하고 매 프레임 되돌리므로,
    /// 이 창이 없으면 수렴 모션이 다음 프레임에 지워진다.
    /// </summary>
    private float convergeUntil;
    private int currentBaseStateHash; // 현재 base 레이어가 향하는 스테이트(중복 CrossFade 방지)

    // 끝 포즈 Idle(docs/IdleEndPose). 재생 중인 클립과 트림 끝 뒤 남은 클립 초(배속 1로 재생된다).
    private HashSet<AnimationClip> idleEndingSet;
    private AnimationClip playingClip;
    private float playingTailLength;
    private bool idleEndHandled;     // 이번 액션에서 Idle_Anim으로 넘겼는가
    private int hitIndex;         // Hit 클립 번갈아 재생용 커서
    private AnimationClip appliedQuickshiftClip; // Quickshift 자리에 지금 물려 있는 클립(전진/백스텝)
    private bool useSlotA = true; // 듀얼 슬롯 전환 플래그

    // 현재 액션의 복귀 스케줄.
    private float actionEndTime;   // 트림 구간이 끝나는 시각(= 복귀 판단 시작점)
    private float recoveryEndTime; // 연계가 없을 때 마무리 동작 노출이 끝나는 시각
    private bool speedRestored;    // actionEndTime에서 AttackSpeed를 1로 되돌렸는지

    // 히트스톱이 얼렸다 되돌릴 배속.
    private float playSpeed = 1f;

    // 재생 진행 스냅샷. 임팩트 '이전'에 멈추는 다중 히트스톱이 이 둘을 요구한다 —
    // 얼마나 남았는지 알아야 해제 시 배속을 다시 계산하고(따라잡기), 다음 칼질 시각도 구한다.
    // ⚠ 이력: 2026-08-10 리팩토링이 소비자가 없다고 판단해 비슷한 필드(playStartTime/playDur)를 지웠다.
    // 이 기능이 그 소비자다(docs/MultiHitStop). 지우기 전에 여기 주석부터 확인할 것.
    private float segmentStartTime;  // 지금 배속 구간이 시작된 실시간
    private float clipConsumed;      // 이번 '원소'에서 소비한 클립 초(정지 구간 제외). 추가 히트스톱 마크의 단위다.
    private float playingBaseSpeed = 1f; // 재생 중인 원소의 저작 배속. 클립 초 → 저작 초 환산 단위.
    private float playingImpactAlignTime = float.NaN; // 재생 중인 정렬 대상의 임팩트 절대시각(= 그 클립이 속한 패턴의 신분증)

    /// <summary>
    /// 시퀀스 시작부터 지금까지 흐른 <b>저작 초</b>. 클립 초(<see cref="clipConsumed"/>)와 달리
    /// <b>원소를 가로질러 누적된다</b> — 여러 클립이 이어져도 헤드는 하나여야 하기 때문이다.
    ///
    /// <para>단위가 둘인 것은 소비자가 둘이기 때문이다: 추가 히트스톱 마크는 <b>그 원소의 클립 초</b>로 저작되고,
    /// 거리 커브(§11-9)와 임팩트 판정은 <b>시퀀스 전체의 저작 초</b>를 본다. 합칠 수 없어서 나눈 것이지
    /// 시계를 늘린 것이 아니다.</para>
    /// </summary>
    private float headAuthored;

    /// <summary>
    /// 시퀀스 시작부터 <b>마지막 임팩트</b>까지의 저작 초. 0이면 정렬 대상이 아니다(피격·일회성).
    /// 리드인이 없으면 <c>ResolvedImpactSpan / Speed</c>와 같아 <b>예전 단일 클립 경로와 대수적으로 동일</b>하다.
    /// </summary>
    private float impactAuthored;

    // ─── 합(노드마다 재생되는 클립) ───
    // 정렬 대상이 아니다 — 시작은 PatternHandler.OnExchangeCue(입력 또는 대체 재생), 길이는 원소의 박 수다.
    // 결정타(정렬 대상)가 오면 이어지는 시퀀스로 끊고 들어간다(§6-1의 건너뛰는 여섯).
    private bool exchangeActive;          // 합 원소를 재생 중이다 — 결정타가 예약돼 있는 동안 복귀 로직을 막는 게이트
    private bool finalStarted;            // 이번 판정 대상의 결정타가 이미 시작했다 — 그 뒤 합 신호는 버린다(결정타가 늘 이긴다)
    private Pattern currentTemplate;      // 이번 판정 대상. 다른 패턴의 합 신호를 거른다
    private bool exchangeNodesLeft;       // 이번 패턴에 아직 합 신호가 올 노드가 남았다 — 결정타가 취소돼도 합 사이에 복귀가 끼지 않게
    private float exchangeRestoreAt;      // 늦은 입력을 따라잡던 배속을 원래 박 배속으로 되돌릴 시각(= 합의 Impact). 0이면 없음
    private float exchangeRestoreSpeed;
    private float elementEndTime;         // 지금 재생 단위의 트림이 끝나는 실시간
    private float playingElementDuration; // 지금 재생 단위의 트림 길이(클립 초). elementEndTime 재계산의 기준

    /// <summary>
    /// 지금 재생 중인 <b>정렬 대상 액션이 어느 패턴의 것인지</b>를 말하는 값 — 그 패턴의 임팩트 절대시각이다.
    /// 재생 중이 아니면 <c>NaN</c>.
    ///
    /// <para><b>왜 필요한가</b>: <see cref="DuelCurveTime"/>은 "지금 헤드가 어디냐"만 말할 뿐
    /// <b>누구의 헤드인지</b>는 말하지 않는다. 다음 패턴의 결투 계획이 도착하면 그 패턴의 거리 커브가 걸리는데
    /// 클립은 아직 시작 전이라, 소비자가 그대로 쓰면 <b>직전 클립의(이미 마지막 키를 지난) 시각</b>으로
    /// 새 커브를 읽어 끝값(예: −5m)으로 튄다 — 화면에서는 <b>적을 관통해 뒤로 순간이동</b>한다.
    /// 계획의 임팩트 시각과 이 값을 대조하면 그 구간이 사라진다.</para>
    /// </summary>
    public float PlayingImpactAlignTime => playingImpactAlignTime;

    /// <summary>
    /// 지금 히트스톱으로 얼어 있는가. 결정타 예약이 없는 패턴의 거리 커브(월드 시계)가 이 동안 시계를 멈춘다 —
    /// 안 멈추면 칼은 얼었는데 몸만 미끄러진다(§7-3, docs/PatternStudio A-3).
    /// </summary>
    public bool IsHitStopped => hitStopped;

    /// <summary>
    /// 지금 재생 중인 액션의 <b>임팩트 기준 시각</b>(초). 저작 배속 단위라 <c>Pattern Action Editor</c>의
    /// <c>t</c>와 같은 값이며, 결투 거리 커브가 이것을 시간 원점으로 쓴다.
    ///
    /// <para><b>월드 시각(<c>Time.time − impactTime</c>)을 쓰면 안 되는 이유가 셋이다</b> —
    /// ① 히트스톱은 <c>AttackSpeed = 0</c>으로만 걸리고 <c>Time.time</c>은 계속 흐른다(§7-3):
    /// 월드 시각으로 굴리면 캐릭터는 얼었는데 몸만 미끄러진다. ② <c>AttackSpeed</c> 압축(최대
    /// <see cref="maxAttackSpeed"/>)이 걸리면 칼 리치와 간격의 대응이 깨진다. ③ 다중 히트스톱 예산은
    /// 재생을 F만큼 일찍 시작한다(§7-3-1). <b>재생 헤드에서 파생하면 셋 다 공짜로 성립한다.</b></para>
    ///
    /// <para>재생 중인 정렬 대상 액션이 없으면 <c>NaN</c>이다(피격·일회성 클립 포함) —
    /// 소비자는 그 구간에 아무것도 하지 않아 마지막 값이 그대로 유지된다.</para>
    ///
    /// <para>⚠ <c>Animator</c> 스테이트 시간을 읽지 않는다 — 크로스페이드 중에 값이 튄다.</para>
    /// </summary>
    public float DuelCurveTime
    {
        get
        {
            if (impactAuthored <= 0f) return float.NaN;

            // 정지 중에는 헤드가 얼어 있다 — 흐른 실시간을 저작 초로 환산하면 안 된다.
            return HeadAuthoredNow() - impactAuthored;
        }
    }

    /// <summary>예약만 되고 아직 시작 안 한 결정타의 임팩트 절대시각(= 그 패턴의 신분증). 예약이 없으면 <c>NaN</c>.</summary>
    public float PendingImpactAlignTime => hasPending ? pendingImpactAlignTime : float.NaN;

    /// <summary>
    /// 결정타 <b>이전</b> 구간(합)의 거리 커브 시각 — 결정타 예약에 이어 붙인 월드 시계다.
    /// 결정타가 시작하는 순간 <see cref="DuelCurveTime"/>과 같은 값(<c>−pendingAuthored</c>)이라 이음매가 없고,
    /// 압축·정지 예산이 없으면 <c>Time.time − impact</c>와 같아 툴의 <c>t</c>와 일치한다.
    ///
    /// <para>월드 시계를 써도 되는 이유: 이 구간에는 히트스톱도 배속 압축도 없고, 정지 예산은
    /// <see cref="pendingScheduleStart"/>에 이미 들어 있다(docs/DuelDistanceCurve/Research_ExchangeCurveDrive.md 1-2).</para>
    /// </summary>
    public float PendingDuelCurveTime => hasPending
        ? (Time.time - pendingScheduleStart) - pendingAuthored
        : float.NaN;

    /// <summary>
    /// 지금 이 순간의 헤드(저작 초). 확정분(<see cref="headAuthored"/>) + 지금 구간의 미확정분이다.
    ///
    /// <para>환산율이 <c>playSpeed / playingBaseSpeed</c>인 것이 전부다 — 재생 중에는 압축 비율과 같고,
    /// 트림 끝에서 배속이 1로 복원된 뒤에는 <c>1 / 저작배속</c>이 된다.
    /// <b>비율을 직접 곱하지 않는 이유가 그 두 번째 구간이다</b>(임팩트 이후 거리 커브가 여기서 갈린다).</para>
    /// </summary>
    private float HeadAuthoredNow()
    {
        if (hitStopped) return headAuthored;

        return headAuthored + (Time.time - segmentStartTime) * playSpeed / Mathf.Max(playingBaseSpeed, 0.01f);
    }

    /// <summary>
    /// 지금 구간의 진행분을 확정하고 새 구간을 연다. <b>클립 초와 저작 초를 반드시 함께</b> 밀어야
    /// 두 시계가 갈라지지 않는다 — 배속이 바뀌는 모든 지점(트림 끝 · 정지 · 원소 전환)이 여기를 부른다.
    /// </summary>
    private void CommitHeadProgress()
    {
        float elapsed = Time.time - segmentStartTime;

        clipConsumed += elapsed * playSpeed;
        headAuthored += elapsed * playSpeed / Mathf.Max(playingBaseSpeed, 0.01f);
        segmentStartTime = Time.time;
    }

    // 마지막 베기 이전의 칼질들(트림 시작 기준 상대 초, 오름차순)과 커서.
    // ⚠ 한 번에 하나씩만 발행한다 — 전부 미리 발행하면 첫 정지 시간만큼 나머지가 이르게 터진다.
    private float[] playingExtraSpans;
    private int extraCursor;

    // 히트스톱. 정지 중에는 Update의 복귀 로직을 통째로 막고, 해제 시각에 원래 배속으로 이어 붙인다.
    private bool hitStopped;
    private float hitStopReleaseTime;

    // 레이어 웨이트 블렌드 상태. blend-out은 '결정 시점'에 래치한다(절대 시각 계산은 취소 케이스에서 웨이트가 튄다).
    private float blendInStartTime;
    private float blendInFromWeight;
    private bool blendOutLatched;
    private float blendOutStartTime;
    private float blendOutFromWeight;

    // 성공 애니 예약(판정 대상별). scheduleStart에 도달하면 재생한다.
    private bool hasPending;
    private AnimationClip pendingClip;
    private float pendingStartOffset;
    private float pendingDur;        // 트림 전체 길이(클립 초) — 임팩트 이후 잔여 구간까지 포함한다.
    private float pendingImpactSpan; // 트림 시작 → 임팩트 프레임까지의 길이(클립 초).
    private float pendingBaseSpeed;
    private float pendingAuthored;   // 결정타 시작 → 임팩트까지의 저작 초. 시작 시각·배속 역산의 기준.
    private float pendingScheduleStart;
    private float pendingImpactAlignTime; // 임팩트 프레임이 도달해야 할 절대시각(= 표적 절단 시각).
    private float[] pendingExtraSpans;    // 마지막 베기 이전의 칼질들(트림 시작 기준 상대 초).
    private float pendingFreeze;          // 재생 중 소비될 총 정지 시간(예산). 시작 시각·배속이 이만큼을 미리 뺀다.
    private bool missedThisTarget; // 이번 판정 대상에서 이미 첫 미스 처리를 했는지

    // 이번 판정 대상에서 누가 휘두르는가. 클립 선택과 "맞는지 여부"를 동시에 가른다.
    private EnemySpace.Attacker currentAttacker = EnemySpace.Attacker.Player;

    // 이번 판정 대상이 상호 공격인가(Attacker.Player인데 적도 같이 휘두른다 — Pattern.CountersOnFail).
    // 역할과 수명이 같아야 어긋나지 않으므로 같은 자리에서 캐시한다.
    private bool currentCountersOnFail;
    private float keySlashImpactFloor = float.NaN;   // 마지막 노드 키 베기의 칼 닿는 시각(EarliestCutTime 바닥)
    private bool currentFinisher;         // 이번 판정 대상이 특별 처치로 예약됐다 — 첫 변칙타/놓친 노드에서 취소한다

    // 피격 예약 — 적 칼이 도착하는 시각(impactTime)에 재생한다.
    private bool hasPendingHit;
    private float pendingHitTime;

    void Awake()
    {
        if (animator == null)
        {
            Debug.LogError("[CharacterActionPlayer] Animator가 배선되지 않았습니다.", this);
            return;
        }

        attackLayerIndex = animator.GetLayerIndex(attackLayerName);
        if (attackLayerIndex < 0)
            Debug.LogError($"[CharacterActionPlayer] 레이어 '{attackLayerName}'를 찾을 수 없습니다.", this);

        attackStateAHash = Animator.StringToHash(attackStateAName);
        attackStateBHash = Animator.StringToHash(attackStateBName);
        attackSpeedHash = Animator.StringToHash(attackSpeedParam);

        runningLayerIndex = animator.GetLayerIndex(runningLayerName);
        if (runningLayerIndex < 0)
            Debug.LogError($"[CharacterActionPlayer] 레이어 '{runningLayerName}'를 찾을 수 없습니다 — Sprint/Idle 전환이 동작하지 않습니다.", this);
        idleStateHash = Animator.StringToHash(idleStateName);
        sprintStateHash = Animator.StringToHash(sprintStateName);
        quickshiftStateHash = Animator.StringToHash(quickshiftStateName);
        quickshiftSpeedHash = Animator.StringToHash(quickshiftSpeedParam);
        sprintSpeedHash = Animator.StringToHash(sprintSpeedParam);
        walkStateHash = Animator.StringToHash(walkStateName);
        walkSpeedHash = Animator.StringToHash(walkSpeedParam);
        hasWalkState = runningLayerIndex >= 0 && animator.HasState(runningLayerIndex, walkStateHash);
        currentBaseStateHash = idleStateHash; // base 레이어의 default 스테이트는 Idle이다.

        // 없는 스테이트로 CrossFade하면 Unity가 조용히 무시한다 — base가 이전 포즈에 굳어 버린다.
        // 스테이트 이름을 고치거나 애니메이터에서 지웠을 때 즉시 알아채야 한다.
        WarnIfMissingBaseState(idleStateHash, idleStateName);
        WarnIfMissingBaseState(sprintStateHash, sprintStateName);
        WarnIfMissingBaseState(quickshiftStateHash, quickshiftStateName);

        // 원본 컨트롤러를 감싼 오버라이드 인스턴스를 씌운다. 이후 이 인스턴스의 클립만 런타임에 교체한다.
        overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
        animator.runtimeAnimatorController = overrideController;

        // Idle은 언제나 Idle_Anim이다(칼을 든 자세) — Katana_Idle 스테이트의 클립을 한 번만 갈아 끼운다.
        if (baseIdleClip != null && endPoseIdleClip != null) overrideController[baseIdleClip] = endPoseIdleClip;

        if (placeholderA == null || placeholderB == null)
            Debug.LogError("[CharacterActionPlayer] placeholderA 또는 placeholderB가 배선되지 않았습니다 — 오버라이드 키가 없어 클립 주입이 동작하지 않습니다.", this);

        // 휴지 상태 웨이트 0 보장.
        if (attackLayerIndex >= 0)
            animator.SetLayerWeight(attackLayerIndex, 0f);

        speedRestored = true; // 재생 전에는 되돌릴 배속이 없다.
    }

    void OnEnable()
    {
        if (handler != null)
        {
            handler.OnJudgeTargetBegan += HandleJudgeTargetBegan;
            handler.OnJudgeTargetFirstMiss += HandleJudgeTargetFirstMiss;
            handler.OnPatternComplete += HandlePatternComplete;
            handler.OnMashHit += HandleMashHit;
            // 합(노드마다 재생되는 클립)은 플레이어 쪽에서 듣지 않는다(docs/KeySlashCombat D9) —
            // 입력이면 키 베기가, 무입력이면 Idle이 대신한다. 적 쪽 합은 EnemyDirector가 그대로 듣는다.
            handler.OnKeySlash += HandleKeySlash;
            handler.OnComboNodeCue += HandleKeySlash;   // 예정 시작도 같은 재생 경로다(docs/ComboAlwaysPlay)
        }

        // base 레이어는 이 클래스가 유일하게 소유한다 — 수렴 로코모션도 여기서 정한다.
        // PlayerCombatMover가 직접 애니메이터를 건드리면 두 주인이 매 프레임 싸운다.
        if (enemyDirector != null) enemyDirector.OnDuelScheduled += HandleDuelScheduled;
    }

    void OnDisable()
    {
        if (handler != null)
        {
            handler.OnJudgeTargetBegan -= HandleJudgeTargetBegan;
            handler.OnJudgeTargetFirstMiss -= HandleJudgeTargetFirstMiss;
            handler.OnPatternComplete -= HandlePatternComplete;
            handler.OnMashHit -= HandleMashHit;
            handler.OnKeySlash -= HandleKeySlash;
            handler.OnComboNodeCue -= HandleKeySlash;
        }

        if (enemyDirector != null) enemyDirector.OnDuelScheduled -= HandleDuelScheduled;

        RaiseSwingEnded(); // 재생기가 꺼지는데 트레일만 켜진 채 남지 않도록.
        if (animator != null) animator.fireEvents = true;   // 막기 중에 꺼졌으면 되돌린다(docs/KeyGuard)
    }

    /// <summary>스윙 시작을 1회만 발행한다. 이미 진행 중이면 먼저 끝낸 뒤 새로 시작한다.</summary>
    private void RaiseSwingBegan()
    {
        RaiseSwingEnded();
        swingActive = true;
        OnSwingBegan?.Invoke();
    }

    /// <summary>스윙 종료를 1회만 발행한다. 트림 끝과 인터럽트 양쪽에서 호출되므로 멱등이어야 한다.</summary>
    private void RaiseSwingEnded()
    {
        if (!swingActive) return;
        swingActive = false;
        StopKeySlashTrail();
        OnSwingEnded?.Invoke();
    }

    private void StopKeySlashTrail()
    {
        if (!keySlashTrailOn) return;
        keySlashTrailOn = false;
        SendTrailMessage("StopSwordTrail");
    }

    void Update()
    {
        // 히트스톱·복귀 분기보다 먼저 — 임팩트 순간 정지가 걸려도 트레일은 그 순간 꺼진다.
        if (keySlashTrailOn && Time.time >= keySlashTrailStopAt) StopKeySlashTrail();

        if (attackLayerIndex < 0) return;

        // 보류한 수렴 계획은 출발 시각(= 마무리 동작 노출 끝)에 푼다. 복귀 로직보다 먼저 돌아야
        // SwitchBaseStateUnlessConverging이 방금 건 대시를 Idle로 되돌리지 않는다.
        if (pendingConvergePlan.HasValue && Time.time >= DepartTimeOf(pendingConvergePlan.Value))
        {
            var plan = pendingConvergePlan.Value;
            pendingConvergePlan = null;
            CutForDeparture(plan);
            ApplyConvergeLocomotion(plan);
        }

        // ⚠ 정지 중에는 아래를 하나도 통과시키지 않는다. actionEndTime 분기가 열리면
        // AttackSpeed가 1로 복원되어 캐치업이 통째로 무산된다.
        if (hitStopped)
        {
            if (Time.time < hitStopReleaseTime) return;

            hitStopped = false;
            ReleaseHitStop();
        }

        TickExchangeRestore();
        TryStartPendingSuccess();
        TryStartPendingHit();

        // ⚠ 합을 재생 중이고 결정타가 아직 남아 있으면 아래를 하나도 통과시키지 않는다. 원소의 트림 끝에서
        // 배속 복원·스윙 종료·복귀가 열리면 결정타 전에 캐릭터가 서 버린다 — 클립은 트림 뒤로 이어 재생되고
        // 다음 합이나 결정타가 끊는다(§6 트림 끝은 재생 끝이 아니다). 결정타가 시작하면 게이트가 내려간다.
        if (exchangeActive && (hasPending || exchangeNodesLeft))
        {
            ApplyBlendIn();
            return;
        }

        // 결정타가 없으면(슬롯이 비었거나 첫 미스로 취소됐다) 합의 트림 끝부터 예전 복귀 경로가 주인이 된다.
        // 그 순간 합 모드를 내려 다음 합이 새 액션으로 들어오게 한다(안 그러면 블렌드 인 없이 이어 붙는다).
        if (exchangeActive && Time.time >= actionEndTime) exchangeActive = false;

        // 트림 구간이 끝나면 배속을 해제해 마무리 동작이 정상 속도로 재생되게 한다.
        // 이 래치는 트림 끝을 정확히 1회만 통과하므로 스윙 종료 발행 지점으로 그대로 재사용한다.
        if (!speedRestored && Time.time >= actionEndTime)
        {
            // ⚠ 재생 진행 스냅샷도 여기서 끊어 준다. 배속이 1로 바뀌는데 playSpeed가 옛 값으로 남으면
            // 그 뒤 DuelCurveTime이 실제보다 빠르게 흐른다(거리 커브의 임팩트 이후 구간이 어긋난다).
            CommitHeadProgress();
            playSpeed = 1f;

            animator.SetFloat(attackSpeedHash, 1f);
            speedRestored = true;
            RaiseSwingEnded();
        }

        // 공격(트림) 구간 재생 중.
        if (Time.time < actionEndTime)
        {
            ApplyBlendIn();
            return;
        }

        // 클립 자체의 마무리 동작을 recoveryHoldDuration만큼 노출한다(세 경로 공통, 0이면 즉시).
        if (Time.time < recoveryEndTime)
        {
            ApplyBlendIn();
            return;
        }

        // 연계 O — 다음 공격까지의 간격이 충분할 때만 웨이트를 내려 Sprint를 노출하고,
        // 간격이 짧으면(minRunExposure 미만) 웨이트 1을 유지해 곧바로 다음 공격으로 잇는다(깜빡임 방지).
        if (IsLinkedToNextAction())
        {
            if (HasRoomForRunExposure())
            {
                // ⚠ 여기서 Sprint를 걸면 안 된다. SwitchBaseStateUnlessConverging은 수렴 중에는 물러나므로
                // 이 호출이 실제로 실행되는 때는 <b>이미 도착해 서 있는 순간</b>뿐이다 — 그때 Sprint를 걸면
                // 제자리에서 달린다. 콤보 사이의 달리기는 HandleDuelScheduled가 이동 속도에 맞춰 이미 걸어 두었고
                // (Sprint/Quickshift), 그 소유권은 convergeUntil까지다. 도착 뒤 남는 구간은 서 있는 구간이다.
                SwitchBaseStateUnlessConverging(idleStateHash);
                ApplyBlendOut();
            }
            // 수렴 중에는 웨이트를 올리지 않는다 — 올리면 Attack 레이어가 base를 덮어
            // 애써 건 수렴 모션이 화면에서 사라진다(아직 공격 클립은 시작 전이다).
            else if (Time.time < convergeUntil) ApplyBlendOut();
            else ApplyBlendIn();
            return;
        }

        // 연계 X · 끝 포즈가 Idle_Anim — 클립을 끝까지 재생하고 그 자리에서 Idle_Anim으로 선다(docs/IdleEndPose).
        if (EndsInIdlePose(playingClip))
        {
            if (!idleEndHandled)
            {
                // ⚠ 이미 출발했으면(보류 계획 없음 + 도착 전) 꼬리를 기다리지 않는다 — 웨이트 1이 대시를 가린다(QA BUG-3).
                //   convergeUntil은 출발 전에 이미 세워지므로 그것만 보면 서 있는 대기도 이동으로 읽힌다.
                bool moving = Time.time < convergeUntil && !pendingConvergePlan.HasValue;
                if (!moving && Time.time < actionEndTime + playingTailLength)
                {
                    ApplyBlendIn();
                    return;
                }
                idleEndHandled = true;
                if (!moving) HandOverToIdleEndPose(); // 이동 중이면 수렴 모션이 base의 주인이다
            }
            SwitchBaseStateUnlessConverging(idleStateHash);
            ApplyBlendOut();
            return;
        }

        // 연계 X(곡 공백) — 납도 없이 곧바로 Idle(Idle_Anim)로 내린다.
        SwitchBaseStateUnlessConverging(idleStateHash);
        ApplyBlendOut();
    }

    /// <summary>
    /// 결투 수렴 구간의 로코모션. <b>창으로 갈린다</b> — 거리가 아니다.
    ///
    /// <para>기준은 <b>둘</b>이다 — "클립 하나가 창을 채우는가"와 <b>"그 속도가 달리기로 읽히는가"</b>.
    /// Quickshift(대시)는 <b>루프가 아니라 1초짜리 단발</b>이라 창이 그보다 길면 클립이 먼저 끝나고
    /// 남은 시간은 그냥 미끄러진다 — 예전엔 거리로 갈라서 평균 창(1.48초) 대부분이 이 구멍에 빠졌다.
    /// Sprint는 루프라 길이에 상관없이 채운다.</para>
    ///
    /// <list type="bullet">
    /// <item>창 &gt; 클립 길이 <b>그리고</b> 이동 속도 ≥ <see cref="minSprintTravelSpeed"/> → <b>Sprint</b>. 이동 속도에 맞춰 배속(다리와 몸이 따로 놀지 않게)</item>
    /// <item>그 외 → <b>Quickshift</b>. 창을 정확히 채우도록 배속을 역산</item>
    /// </list>
    ///
    /// <para><b>⚠ 속도 조건이 없으면 느린 이동이 통째로 Sprint로 빠진다.</b> Sprint 배속은 이동 속도에 비례하므로
    /// 느릴수록 클립도 같이 느려진다 — 실패 후 재접근(1.3m를 창 1.4초에)이 <b>0.9 m/s = 0.2배속</b>이라
    /// 제자리에서 다리만 젓는 그림이 됐다. 그 구간은 <b>거리가 창에 맞춰지지 않는 유일한 경로</b>라
    /// (재접근은 <c>TakeNearestTarget</c>를 안 거친다) 구조적으로 느리고, 그래서 조건이 필요하다.
    /// 같은 속도라도 <b>단발 대시는 성립한다</b> — 대시는 "짧게 확 붙는 동작"이라 늘여도 대시로 읽힌다.</para>
    ///
    /// <para><b>배속에 상한을 두지 않는다.</b> 자르면 클립이 창 안에 완주하지 못해 몸은 도착했는데
    /// 다리는 대시 도중에 끊긴다. 상한이 필요 없는 이유는 <b>배속이 올라가는 만큼 화면에 남는 시간도 같이 줄기</b>
    /// 때문이다: 8배속 Quickshift는 0.12초짜리라 "튀는 클립"이 아니라 순식간에 붙는 그림으로 읽힌다.
    /// 반대쪽 하한만 <see cref="minQuickshiftSpeed"/>로 막는다(무한정 슬로모션이 되지 않게).</para>
    ///
    /// <para>거의 안 움직이는 경우(<see cref="convergeMinDistance"/> 미만)는 아무것도 하지 않는다 —
    /// 제자리에서 발을 구르면 더 부자연스럽다.</para>
    /// </summary>
    private void HandleDuelScheduled(EnemySpace.EnemyDirector.DuelPlan plan)
    {
        // 도착할 때까지 base의 주인은 수렴이다. 복귀 로직이 매 프레임 되찾아가지 못하게 막는다.
        // ⚠ 대시 클립보다 <b>먼저</b> 잡아 둔다 — RaiseIdleWindow(기습 창)가 이 값을 바로 읽으므로,
        //   출발과 함께 세우면 그 사이 창이 '서 있는 시간'으로 잘못 신고된다.
        convergeUntil = plan.PlayerArriveTime;

        // ⚠ 대시는 <b>출발 시각</b>에 건다. 여기서 바로 걸면 마무리 동작을 노출하는 동안(Attack 웨이트 1)
        //   base 레이어가 안 보이는 채로 흐르므로 <b>단발 Quickshift가 화면 밖에서 소비된다</b>.
        if (Time.time < DepartTimeOf(plan))
        {
            pendingConvergePlan = plan;
            return;
        }

        pendingConvergePlan = null;
        CutForDeparture(plan);
        ApplyConvergeLocomotion(plan);
    }

    /// <summary>
    /// 지금 이 계획으로 떠날 시각 = 정착, 단 출발 상한(<c>PlayerLatestDepartTime</c>)을 넘지 않는다.
    /// <c>PlayerCombatMover.ShouldDeferHandover</c>와 같은 규칙이다 — 정착은 히트스톱이 밀 수 있어 매번 다시 읽는다.
    ///
    /// <para>⚠ <see cref="EarliestCutTime"/>을 매번 다시 본다 — 계획 시점의 바닥은 정지가 실제로 걸리는 프레임을 몰라
    /// 한 프레임 이르고, 그 프레임에 계획을 소비하면 자를 기회가 사라진다(QA BUG-1'). 마감이 오면 예외 없이 떠난다.</para>
    /// </summary>
    private float DepartTimeOf(EnemySpace.EnemyDirector.DuelPlan plan)
    {
        float depart = Mathf.Min(Mathf.Max(plan.PlayerDepartTime, recoveryEndTime), plan.PlayerLatestDepartTime);
        return Mathf.Min(Mathf.Max(depart, EarliestCutTime), plan.PlayerArriveTime);
    }

    /// <summary>
    /// 상한에 걸려 떠나는데 직전 액션이 아직 트림 안이면 <b>트림 끝을 지금으로 당긴다</b> — 같은 프레임의
    /// 기존 트림 끝 래치가 배속 복원·스윙 종료를 하고, 수렴 중이라 웨이트가 내려가 대시가 보인다(새 상태 0개).
    /// 안 자르면 Attack 레이어가 웨이트 1로 base를 덮어 대시가 화면 밖에서 소비된다(docs/ArrivalSnap A).
    ///
    /// <para>⚠ 임팩트 + 히트스톱 전에는 자르지 않는다(<see cref="EarliestCutTime"/> — 정지 중이면 해제 시각까지 포함).
    /// <c>hitStopped</c> 플래그로 따로 거르면 안 된다 — 이 블록이 정지 해제보다 먼저 돌아서 <b>해제 시각과 같은 프레임</b>에
    /// 막히고, 계획은 이미 소비돼 트림이 영영 안 잘린다.</para>
    ///
    /// <para>⚠ 도착 마감에 떠나는 경우(창 0 — <c>minTravelWindow</c> 0이거나 바닥이 마감까지 밀림)는 자르지 않는다 — 예전 동작.</para>
    /// </summary>
    private void CutForDeparture(EnemySpace.EnemyDirector.DuelPlan plan)
    {
        if (Time.time < EarliestCutTime || Time.time >= plan.PlayerArriveTime) return;
        // ⚠ hasPending으로 거르면 안 된다 — 출발 시점엔 거의 언제나 '다음' 패턴의 결정타가 예약돼 있다.
        //   다음 패턴의 클립은 도착(≥ 출발) 뒤에야 시작하므로 지금 도는 것은 직전 액션이다. 합 진행 중만 뺀다.
        if (exchangeActive) return;

        LastDepartureCut = Mathf.Max(recoveryEndTime - Time.time, 0f);
        LastDepartureCutTime = Time.time;

        if (Time.time < actionEndTime) actionEndTime = Time.time;
        if (Time.time < recoveryEndTime) recoveryEndTime = Time.time;
    }

    /// <summary>마지막 출발에서 잘라낸 마무리 길이(초)와 그 시각 — 진단 로그(<c>PlayerCombatMover</c>)용.
    /// 같은 프레임에 이쪽이 먼저 <c>recoveryEndTime</c>을 당겨 버리므로 무버가 정착 시각으로는 잴 수 없다.</summary>
    public float LastDepartureCut { get; private set; }
    public float LastDepartureCutTime { get; private set; } = float.NegativeInfinity;

    /// <summary>출발 시각을 기다리는 수렴 계획. 최대 하나면 된다 — 계획은 순차적이다(<c>PlayerCombatMover</c>와 같은 규율).</summary>
    private EnemySpace.EnemyDirector.DuelPlan? pendingConvergePlan;

    /// <summary>실제로 대시 클립을 거는 몸통. 창·거리를 <b>부르는 시점</b>에 재므로 보류가 배속을 어긋내지 않는다.</summary>
    private void ApplyConvergeLocomotion(EnemySpace.EnemyDirector.DuelPlan plan)
    {
        Vector3 move = Vector3.ProjectOnPlane(plan.PlayerPosition - transform.position, Vector3.up);
        float distance = move.magnitude;

        // 뒤로 빠지는가. 도착 뒤 바라볼 방향(적 쪽)과 이동 방향이 반대면 뒷걸음질이다 —
        // 회전은 PlayerCombatMover가 이미 적 쪽으로 걸어 두므로 이 식이 화면의 사실과 같다.
        Vector3 facing = Vector3.ProjectOnPlane(plan.EnemyPosition - plan.PlayerPosition, Vector3.up);
        bool backward = Vector3.Dot(move, facing) < 0f;

        // ⚠ ArriveTime이 아니라 PlayerArriveTime이다 — 재접근에서는 플레이어가 그보다 일찍 도착한다.
        // 실제 이동이 끝나는 시각으로 봐야 배속이 맞는다(창을 길게 잡으면 다 온 뒤에도 다리가 돈다).
        float window = plan.PlayerArriveTime - Time.time;

        if (runningLayerIndex < 0) { LogConverge("레이어 없음", distance, window); return; }
        if (distance < convergeMinDistance) { LogConverge("거리 부족", distance, window); return; }
        if (window <= 0f) { LogConverge("시간 없음", distance, window); return; }

        // 뒤로 갈 때는 백스텝 클립의 길이로 배속을 역산한다(길이가 다르면 창을 못 채운다).
        AnimationClip dashClip = backward && quickshiftBackClip != null ? quickshiftBackClip : quickshiftClip;
        float dashLength = dashClip != null ? dashClip.length : 1f;
        float travelSpeed = distance / window;

        // ⚠ 뒤로 갈 때 Sprint 분기를 타면 전진 달리기 루프로 뒤로 미끄러진다. 백스텝은 Quickshift 경로로만.
        if (window > dashLength && travelSpeed >= minSprintTravelSpeed && !backward)
        {
            // 실제 이동 속도에 배속을 맞춘다 — 안 맞추면 발이 지면을 긁는다.
            float runSpeed = Mathf.Max(0.1f, travelSpeed) / Mathf.Max(sprintReferenceSpeed, 0.01f);
            runSpeed = Mathf.Clamp(runSpeed, sprintSpeedRange.x, sprintSpeedRange.y);
            animator.SetFloat(sprintSpeedHash, runSpeed);

            // ⚠ 매번 되돌린다. 탐색이 이 스테이트의 클립을 걷기로 갈아 놨을 수 있고,
            //   그러면 결투 대시가 걷기 클립으로 나온다(ApplyQuickshiftClip과 같은 규율).
            ApplySprintClip(sprintClip);

            // 배속이 바뀌었으므로 같은 스테이트라도 처음부터 다시 건다(SwitchBaseState는 같으면 조기 반환).
            animator.CrossFadeInFixedTime(sprintStateHash, baseCrossFadeDuration, runningLayerIndex, 0f);
            currentBaseStateHash = sprintStateHash;
            LogConverge($"Sprint x{runSpeed:0.00}", distance, window);
            return;
        }

        // 클립 길이 / 남은 시간 = 창을 정확히 채우는 배속. 상한은 없고(문서 참조), 하한만 둔다.
        // 창이 클립보다 길어도(느린 이동 경로) 늘여서 채운다 — 0.7배 대시는 여전히 대시로 읽히지만
        // 0.2배 Sprint는 기어가는 그림이 된다. minQuickshiftSpeed 아래로는 늘이지 않는다.
        float speed = Mathf.Max(minQuickshiftSpeed, dashLength / window);

        // 새 스테이트를 만들지 않는다 — 같은 Quickshift 스테이트의 클립만 갈아 끼운다.
        // ⚠ 양쪽 분기에서 매번 대입한다. 한쪽만 쓰면 직전 방향의 클립이 그대로 남는다.
        ApplyQuickshiftClip(dashClip);

        animator.SetFloat(quickshiftSpeedHash, speed);
        animator.CrossFadeInFixedTime(quickshiftStateHash, baseCrossFadeDuration, runningLayerIndex, 0f);
        currentBaseStateHash = quickshiftStateHash;
        LogConverge($"{(backward ? "Quickshift(뒤)" : "Quickshift")} x{speed:0.00}", distance, window);
    }

    // ── 탐색 로코모션 ────────────────────────────────────────────────────────
    [Header("Explore Locomotion")]
    [Tooltip("이 속도 이상이면 걷기/달리기, 미만이면 Idle.")]
    [SerializeField] private float exploreMoveThreshold = 0.1f;

    [Tooltip("탐색이 base 레이어를 쥐고 있는 시간(초). 매 프레임 갱신되므로 짧아도 된다 — 탐색이 멈추면 저절로 풀린다.")]
    [SerializeField] private float exploreLocomotionLatch = 0.1f;

    [Tooltip("탐색 걷기 클립 — 전투 자세(Idle_Anim). Walk 스테이트에 물린 원본 클립과 같아야 한다(납도 걷기 교체의 키). 비우면 Sprint 스테이트의 원본 클립 그대로.")]
    [SerializeField] private AnimationClip exploreWalkClip;

    [Tooltip("탐색 걷기 클립 — 납도 자세(Katana_Idle). 비우면 exploreWalkClip.")]
    [SerializeField] private AnimationClip exploreSheathedWalkClip;

    [Tooltip("납도 클립(Take). 탐색에서 sheatheDelay 동안 서 있으면 한 번 재생하고 납도 자세로 바뀐다. 비우면 납도하지 않는다.")]
    [SerializeField] private AnimationClip sheatheClip;

    [Min(0f)]
    [SerializeField] private float sheatheDelay = 3f;

    [Tooltip("칼·칼집 위치(docs/WeaponSheathe). 비우면 칼은 언제나 오른손, 칼집은 허리(예전 동작).")]
    [SerializeField] private WeaponHolder weaponHolder;

    [Tooltip("탐색 달리기 클립(Run). LShift를 누르고 있는 동안 이 클립으로 갈아 끼운다.")]
    [SerializeField] private AnimationClip exploreRunClip;

    [Tooltip("걷기 클립이 1배속으로 보일 이동 속도(m/s). sprintReferenceSpeed와 같은 뜻이고 클립이 달라 값만 다르다.")]
    [SerializeField] private float exploreWalkReferenceSpeed = 1.6f;

    [Tooltip("달리기 클립이 1배속으로 보일 이동 속도(m/s).")]
    [SerializeField] private float exploreRunReferenceSpeed = 4.5f;

    /// <summary>
    /// 탐색 이동의 로코모션을 건다. <b>base 레이어의 주인을 <see cref="convergeUntil"/> 래치로 넘겨받는다</b> —
    /// 그 필드의 의미가 이미 "지금 base는 내 것이 아니다"이고 탐색이 요구하는 의미와 같아서,
    /// 새 상태 필드도 새 스테이트도 만들지 않는다.
    ///
    /// <para>래치를 안 걸면 <see cref="Update"/>의 복귀 로직이 <b>다음 프레임에 즉시 Idle로 덮는다</b>
    /// (수렴 로코모션이 같은 이유로 <c>convergeUntil</c>을 쓴다).</para>
    ///
    /// <para><b>걷기와 달리기는 클립으로만 갈린다</b> — <c>PlayerAnimator</c>의 base 레이어는
    /// Idle/Sprint/Quickshift 셋뿐이고, Sprint 스테이트의 클립을 Walk/Run으로 갈아 끼운다
    /// (<see cref="ApplySprintClip"/>). 방향별 블렌드 트리는 여전히 별건이다.</para>
    /// </summary>
    /// <param name="instant">
    /// 켜면 블렌드 없이 <b>그 프레임에 바로</b> 갈아탄다. 첫 호출이 Idle에서 시작할 때 쓴다 —
    /// 곡·시퀀스가 시작하자마자 달리는 그림이어야 하는 자리에서 <c>baseCrossFadeDuration</c>만큼
    /// Idle이 비쳐 보이기 때문이다. 매 프레임 호출에는 쓰지 않는다(스테이트가 같으면 어차피 무시된다).
    /// </param>
    public void SetExploreLocomotion(float travelSpeed, bool sprinting = false, bool instant = false)
    {
        if (animator == null || runningLayerIndex < 0) return;

        // 탐색이 base를 쥔다. 매 프레임 갱신되므로 호출이 멎으면 복귀 로직이 저절로 되찾아간다.
        convergeUntil = Time.time + Mathf.Max(exploreLocomotionLatch, 0.01f);
        exploreLatchFrame = Time.frameCount;

        if (travelSpeed < exploreMoveThreshold)
        {
            if (exploreStillSince < 0f) exploreStillSince = Time.time;
            TickSheathe();
            // 납도 중에는 Quickshift 스테이트가 Take를 재생하고 있다 — Idle로 덮지 않는다.
            if (exploreStance != ExploreStance.Sheathing)
                SwitchBaseState(idleStateHash, instant ? 0f : baseCrossFadeDuration);
            return;
        }

        exploreStillSince = -1f;
        if (exploreStance == ExploreStance.Sheathing) // 움직이면 납도 취소
        {
            exploreStance = ExploreStance.Drawn;
            if (weaponHolder != null) weaponHolder.SetDrawn();
        }

        // 걷기/달리기는 스테이트가 아니라 클립으로 갈린다 — 새 스테이트도 새 파라미터도 없다
        // (백스텝이 Quickshift 클립만 갈아 끼우는 것과 같은 관용구).
        AnimationClip walkClip = exploreStance == ExploreStance.Sheathed && exploreSheathedWalkClip != null
            ? exploreSheathedWalkClip
            : exploreWalkClip;
        float fade = instant ? 0f : baseCrossFadeDuration;

        // 걷기는 자기 스테이트(Walk)가 있다 — 걷기 <-> 대시가 같은 스테이트의 클립 교체면 블렌드 없이 튄다.
        // 키는 Walk 스테이트에 물린 원본 클립(= exploreWalkClip, Walk_F_Anim)이다.
        if (!sprinting && hasWalkState && exploreWalkClip != null)
        {
            if (overrideController != null && appliedWalkClip != walkClip)
            {
                overrideController[exploreWalkClip] = walkClip;
                appliedWalkClip = walkClip;
            }
            animator.SetFloat(walkSpeedHash, ExploreClipSpeed(travelSpeed, walkClip, exploreWalkReferenceSpeed));
            SwitchBaseState(walkStateHash, fade);
            return;
        }

        AnimationClip clip = sprinting ? exploreRunClip : walkClip;
        ApplySprintClip(clip != null ? clip : sprintClip);
        animator.SetFloat(sprintSpeedHash,
            ExploreClipSpeed(travelSpeed, sprinting ? null : clip, sprinting ? exploreRunReferenceSpeed : exploreWalkReferenceSpeed));
        SwitchBaseState(sprintStateHash, fade);
    }

    /// <summary>발이 지면을 긁지 않게 실제 이동 속도에 배속을 맞춘다. 기준 속도는 클립 자체 이동 속도(없으면 <paramref name="fallbackReference"/>).</summary>
    private float ExploreClipSpeed(float travelSpeed, AnimationClip clip, float fallbackReference)
    {
        float clipSpeed = clip != null ? clip.averageSpeed.magnitude : 0f;
        float reference = clipSpeed > 0.01f ? clipSpeed : fallbackReference;
        return Mathf.Clamp(travelSpeed / Mathf.Max(reference, 0.01f), sprintSpeedRange.x, sprintSpeedRange.y);
    }

    private enum ExploreStance { Drawn, Sheathing, Sheathed }

    private ExploreStance exploreStance;
    private float exploreStillSince = -1f; // 음수 = 움직이는 중
    private float sheatheEndTime;

    /// <summary>
    /// 탐색에서 <see cref="sheatheDelay"/> 동안 서 있으면 납도한다 — Take를 Quickshift 스테이트로 한 번 재생하고
    /// 끝나면 Idle 클립을 원본(<see cref="baseIdleClip"/> = Katana_Idle)으로 되돌린다. 새 스테이트는 없다.
    /// </summary>
    private void TickSheathe()
    {
        switch (exploreStance)
        {
            case ExploreStance.Drawn:
                if (sheatheClip == null || Time.time - exploreStillSince < sheatheDelay) return;
                ApplyQuickshiftClip(sheatheClip);
                animator.SetFloat(quickshiftSpeedHash, 1f);
                animator.CrossFadeInFixedTime(quickshiftStateHash, baseCrossFadeDuration, runningLayerIndex, 0f);
                currentBaseStateHash = quickshiftStateHash;
                sheatheEndTime = Time.time + sheatheClip.length;
                exploreStance = ExploreStance.Sheathing;
                if (weaponHolder != null) weaponHolder.BeginRelease();
                return;

            case ExploreStance.Sheathing:
                if (Time.time < sheatheEndTime) return;
                SetIdleClip(baseIdleClip);
                exploreStance = ExploreStance.Sheathed;
                if (weaponHolder != null) weaponHolder.SetSheathed();
                return;
        }
    }

    /// <summary>
    /// 탐색을 떠난다(<see cref="PlayerExploreMover"/> 비활성) — 전투 자세로 즉시 되돌린다(발도 연출 없음).
    /// Idle은 다시 Idle_Anim, Sprint 스테이트는 원본 대시 클립.
    /// </summary>
    public void ExitExploreStance()
    {
        exploreStance = ExploreStance.Drawn;
        exploreStillSince = -1f;
        SetIdleClip(endPoseIdleClip);
        ApplySprintClip(sprintClip);
        if (weaponHolder != null) weaponHolder.SetDrawn();
    }

    private void SetIdleClip(AnimationClip clip)
    {
        if (overrideController == null || baseIdleClip == null || clip == null) return;
        overrideController[baseIdleClip] = clip;
    }

    /// <summary>
    /// Sprint 스테이트가 재생할 클립을 갈아 끼운다(탐색 걷기 ↔ 달리기 ↔ 결투 대시).
    /// <b>키는 언제나 원본 <see cref="sprintClip"/></b>이다 — <see cref="ApplyQuickshiftClip"/>과 같은 규율.
    /// </summary>
    private void ApplySprintClip(AnimationClip clip)
    {
        if (overrideController == null || sprintClip == null || clip == null) return;
        if (appliedSprintClip == clip) return; // 같은 클립을 다시 대입하면 재생이 리셋된다

        overrideController[sprintClip] = clip;
        appliedSprintClip = clip;
    }

    private AnimationClip appliedSprintClip;

    /// <summary>
    /// Quickshift 스테이트가 재생할 클립을 갈아 끼운다(전진 ↔ 백스텝).
    /// <b>키는 언제나 원본 <see cref="quickshiftClip"/></b>이다 — 오버라이드는 원본 클립을 키로 잡으므로
    /// 이전에 무엇으로 바꿔 놨든 이 키로 되돌릴 수 있다.
    /// </summary>
    private void ApplyQuickshiftClip(AnimationClip clip)
    {
        if (overrideController == null || quickshiftClip == null || clip == null) return;
        if (appliedQuickshiftClip == clip) return; // 같은 클립을 다시 대입하면 재생이 리셋된다

        overrideController[quickshiftClip] = clip;
        appliedQuickshiftClip = clip;
    }

    /// <summary>
    /// 수렴 로코모션의 <b>판단 근거</b>를 남긴다. 모션이 안 나올 때 원인이 거리인지 시간인지 배선인지
    /// 화면만 봐서는 구분할 수 없어서, 결정마다 한 줄씩 찍는다. 에디터 전용이라 빌드에는 없다.
    /// </summary>
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void LogConverge(string decision, float distance, float window)
    {
        if (!logConvergeDecision) return;

        Debug.Log($"[CharacterActionPlayer] 수렴 로코모션 → {decision}  " +
                  $"(거리 {distance:0.00}m / 창 {window:0.00}s / " +
                  $"대시클립 {(quickshiftClip != null ? quickshiftClip.length : 1f):0.00}s · 최소거리 {convergeMinDistance:0.00})", this);
    }

    private void WarnIfMissingBaseState(int stateHash, string stateName)
    {
        if (runningLayerIndex < 0 || animator.HasState(runningLayerIndex, stateHash)) return;

        Debug.LogError(
            $"[CharacterActionPlayer] base 레이어 '{runningLayerName}'에 스테이트 '{stateName}'가 없습니다 — " +
            "전환이 조용히 무시되어 포즈가 굳습니다.", this);
    }

    /// <summary>
    /// 복귀 경로에서 쓰는 base 전환. <b>수렴 구간에는 물러난다.</b>
    ///
    /// <para><see cref="Update"/>의 복귀 로직은 "액션이 없으면 base는 내 것"이라고 가정하고
    /// 매 프레임 Idle/Sprint로 되돌린다. 그대로 두면 <see cref="HandleDuelScheduled"/>가 건 수렴 모션이
    /// <b>다음 프레임에 즉시 덮인다</b> — 로그에는 Quickshift가 찍히는데 화면에는 안 나오는 이유다.</para>
    /// </summary>
    // 탐색 래치를 프레임으로도 잡는다 — 시간 래치(exploreLocomotionLatch)만 두면 0.1초 넘는 프레임 하나에 풀려
    // 복귀 로직이 Release 도중 Idle로 덮었다(실측: 화면 캡처 히치). 탐색은 매 프레임 부르므로 직전 프레임이면 아직 주인이다.
    private int exploreLatchFrame = -10;

    private void SwitchBaseStateUnlessConverging(int stateHash)
    {
        if (Time.time < convergeUntil || Time.frameCount - exploreLatchFrame <= 1) return;
        SwitchBaseState(stateHash);
    }

    private void SwitchBaseState(int stateHash) => SwitchBaseState(stateHash, baseCrossFadeDuration);

    private void SwitchBaseState(int stateHash, float fadeDuration)
    {
        if (runningLayerIndex < 0 || stateHash == currentBaseStateHash) return;
        animator.CrossFadeInFixedTime(stateHash, fadeDuration, runningLayerIndex, 0f);
        currentBaseStateHash = stateHash;
    }

    // ─────────────────────────── 끝 포즈 Idle (docs/IdleEndPose) ───────────────────────────

    /// <summary>클립의 마지막 프레임이 Idle_Anim 첫 프레임과 같은가. 판정은 에디터가 미리 해 둔 목록(<see cref="idleEndingClips"/>)이다.</summary>
    private bool EndsInIdlePose(AnimationClip clip)
    {
        if (clip == null || endPoseIdleClip == null || baseIdleClip == null || idleEndingClips == null) return false;
        // 지연 생성 — 플레이 중 리컴파일되면 비직렬화 필드만 비워진다(§10).
        idleEndingSet ??= new HashSet<AnimationClip>(idleEndingClips);
        return idleEndingSet.Contains(clip);
    }

    /// <summary>클립이 Idle_Anim 첫 프레임 포즈로 끝난 순간 — base를 Idle_Anim 0초부터 재생하고 Attack 레이어를 즉시 내린다(포즈가 같아 블렌드가 필요 없다).</summary>
    private void HandOverToIdleEndPose()
    {
        if (runningLayerIndex < 0) return;
        animator.Play(idleStateHash, runningLayerIndex, 0f);
        currentBaseStateHash = idleStateHash;

        animator.SetLayerWeight(attackLayerIndex, 0f);
        blendOutLatched = true;
        blendOutFromWeight = 0f;
    }

#if UNITY_EDITOR
    [ContextMenu("끝 포즈 Idle 클립 계산")]
    private void BakeIdleEndingClips()
    {
        if (endPoseIdleClip == null)
        {
            Debug.LogError("[CharacterActionPlayer] endPoseIdleClip이 비어 있습니다.", this);
            return;
        }

        var idleBindings = new List<UnityEditor.EditorCurveBinding>();
        foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(endPoseIdleClip))
            if (b.type == typeof(Animator) && !b.propertyName.StartsWith("Root") && !b.propertyName.StartsWith("Motion"))
                idleBindings.Add(b);

        float Sample(AnimationClip c, UnityEditor.EditorCurveBinding b, float t)
        {
            var curve = UnityEditor.AnimationUtility.GetEditorCurve(c, b);
            return curve != null ? curve.Evaluate(t) : 0f;
        }

        var idlePose = new float[idleBindings.Count];
        for (int i = 0; i < idlePose.Length; i++) idlePose[i] = Sample(endPoseIdleClip, idleBindings[i], 0f);

        var found = new List<AnimationClip>();
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" });
        try
        {
            for (int g = 0; g < guids.Length; g++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[g]);
                UnityEditor.EditorUtility.DisplayProgressBar("끝 포즈 Idle 클립 계산", path, (float)g / guids.Length);
                foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    // 루프 클립은 끝나지 않는다(끝 프레임에서 첫 프레임으로 감긴다) — 대상이 아니다.
                    if (asset is not AnimationClip clip || clip == endPoseIdleClip || !clip.humanMotion || clip.isLooping) continue;
                    if (clip.name.StartsWith("__preview__") || path.Contains("/_Backup/")) continue;

                    bool same = true;
                    for (int i = 0; i < idlePose.Length && same; i++)
                        same = Mathf.Abs(Sample(clip, idleBindings[i], clip.length) - idlePose[i]) <= endPoseTolerance;
                    if (same && !found.Contains(clip)) found.Add(clip);
                }
            }
        }
        finally
        {
            UnityEditor.EditorUtility.ClearProgressBar();
        }

        UnityEditor.Undo.RecordObject(this, "끝 포즈 Idle 클립 계산");
        idleEndingClips = found.ToArray();
        idleEndingSet = null;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[CharacterActionPlayer] 끝 포즈가 {endPoseIdleClip.name}인 클립 {found.Count}개: " +
                  string.Join(", ", found.ConvertAll(c => c.name)), this);
    }
#endif

    /// <summary>다음 공격이 comboLinkWindow 안에 시작되는가(= 연계인가). 예약 정보를 그대로 쓰므로 추가 이벤트 구독이 필요 없다.</summary>
    private bool IsLinkedToNextAction()
    {
        return hasPending && (pendingScheduleStart - actionEndTime) <= comboLinkWindow;
    }

    /// <summary>연계 중, Sprint 노출 창(recovery 끝 ~ 다음 공격 시작)이 minRunExposure 이상인가.
    /// <b>고정 간격으로 판정한다</b>(Time.time이 아니라 recoveryEndTime 기준). 매 프레임 줄어드는 잔여시간으로 재면
    /// 창 도중 문턱을 밑돌아 blend-out↔blend-in이 뒤집히고, 그 순간 stale한 blendInStartTime 탓에 웨이트가 1로 튄다.</summary>
    private bool HasRoomForRunExposure()
    {
        return (pendingScheduleStart - recoveryEndTime) >= minRunExposure;
    }

    /// <summary>레이어 웨이트를 액션 시작 시점의 값에서 1까지 올린다. 이미 1이었으면 사실상 즉시 완료된다.</summary>
    private void ApplyBlendIn()
    {
        if (blendInFromWeight >= 1f)
        {
            if (animator.GetLayerWeight(attackLayerIndex) < 1f)
                animator.SetLayerWeight(attackLayerIndex, 1f);
            return;
        }

        float t = Mathf.Clamp01((Time.time - blendInStartTime) / Mathf.Max(layerBlendInDuration, 0.0001f));
        animator.SetLayerWeight(attackLayerIndex, Mathf.Lerp(blendInFromWeight, 1f, Mathf.SmoothStep(0f, 1f, t)));
    }

    /// <summary>레이어 웨이트를 0으로 내려 base Running Layer(Idle/Sprint)를 드러낸다. 시작 웨이트는 '내리기로 결정한 시점'의 값으로 래치한다.</summary>
    private void ApplyBlendOut()
    {
        if (!blendOutLatched)
        {
            blendOutLatched = true;
            blendOutStartTime = Time.time;
            blendOutFromWeight = animator.GetLayerWeight(attackLayerIndex);
        }

        if (blendOutFromWeight <= 0f) return;

        float t = Mathf.Clamp01((Time.time - blendOutStartTime) / Mathf.Max(blendOutDuration, 0.0001f));
        float w = blendOutFromWeight * (1f - Mathf.SmoothStep(0f, 1f, t));

        if (w <= 0f)
        {
            blendOutFromWeight = 0f; // 이후 프레임에서 재설정하지 않는다.
            animator.SetLayerWeight(attackLayerIndex, 0f);
            return;
        }

        animator.SetLayerWeight(attackLayerIndex, w);
    }

    // ─────────────────────────── 성공 애니 예약/시작 ───────────────────────────

    /// <summary>
    /// 판정 대상이 선두가 되면 대응 애니 시작을 예약한다(임팩트 프레임을 칼이 닿는 시각에 맞추는 조기 시작).
    ///
    /// <b>클립은 누가 휘두르는가로 갈린다</b> — 적이 공격자면 패링, 플레이어가 공격자면 공격.
    /// 값은 <see cref="EnemySpace.EnemyDirector.CurrentAttacker"/>에서 <b>당겨 온다</b>(pull).
    /// 밀어 넣으면 FIFO 큐가 둘이 되고 둘이 어긋나는 순간을 디버깅하게 된다.
    ///
    /// <para>순서는 보장된다: <c>SetPattern</c> 안에서 <c>OnPatternQueued</c>가 <c>OnJudgeTargetBegan</c>보다 먼저 발행되고,
    /// 승계 경로에서도 <c>OnPatternComplete</c>(디렉터가 dequeue) → <c>RaiseJudgeTargetBegan</c> 순이다.</para>
    /// </summary>
    private void HandleJudgeTargetBegan(JudgeTargetInfo info)
    {
        SchedulePendingSuccess(info);

        // ⚠ 예약이 끝난 <b>뒤</b>에 낸다 — 공백의 끝이 pendingScheduleStart이므로 그 값이 확정돼야 한다.
        RaiseIdleWindow(info);
    }

    /// <summary>
    /// 다음 액션 클립이 시작되기 전까지의 <b>빈 구간</b>을 알린다.
    ///
    /// <para><b>⚠ <c>OnDuelScheduled</c>보다 뒤라는 순서에 의존한다</b> — <see cref="convergeUntil"/>이 그 핸들러에서
    /// 갱신되기 때문이다. 이미 보장돼 있다: <c>OnPatternComplete</c>(디렉터가 <c>BindNextReservation</c> →
    /// <c>OnDuelScheduled</c>) → <c>RaiseJudgeTargetBegan</c>.</para>
    ///
    /// <para>슬롯이 비어 무연출인 패턴에서는 <see cref="pendingScheduleStart"/>가 <b>낡은 값</b>이라 쓰면 안 된다.
    /// 그때는 이 패턴이 끝나는 시각(<c>Deadline</c>)까지가 통째로 빈 구간이다.</para>
    ///
    /// <para><b>⚠ 첫 노드로 자르지 않는다.</b> 초안은 <c>min(pendingScheduleStart, FirstNodeTime)</c>이었는데,
    /// 실측(<c>Dreamer_Lv10</c> 89개 연결)에서 <b>83개가 "앞 패턴 마지막 노드 → 다음 첫 노드 = 정확히 0.40초"</b>였다.
    /// 거기서 <see cref="recoveryHoldDuration"/>을 빼면 남는 창이 0.15초로 <b>상수처럼 굳어</b>
    /// 이 구간을 쓰는 연출이 원리적으로 성립할 수 없었다.
    ///
    /// <para>시간의 공급처는 전부 <b>노드를 입력하는 구간 안</b>에 있다 — 공격 클립은 첫 노드가 아니라
    /// <c>임팩트 − 와인드업</c>(템플릿 실측 p50 0.26초)에 시작하므로, 그 사이 캐릭터는 서 있기만 한다.
    /// 그래서 창의 끝은 <b>클립 시작</b> 하나로 잡는다(p50 0.54초, ≥0.8초가 45%).
    /// 이 구간에 붙는 연출은 <b>패턴 입력과 동시에 일어난다</b>는 뜻이고, 그건 의도된 요구다.</para>
    /// </summary>
    private void RaiseIdleWindow(JudgeTargetInfo info)
    {
        if (OnIdleWindow == null) return;

        float start = Mathf.Max(Mathf.Max(recoveryEndTime, convergeUntil), Time.time);
        float end = hasPending ? pendingScheduleStart : info.Deadline;

        if (end - start <= 0f) return;

        OnIdleWindow.Invoke(start, end);
    }

    private void SchedulePendingSuccess(JudgeTargetInfo info)
    {
        missedThisTarget = false;
        hasPending = false;
        // ⚠ hasPendingHit은 여기서 지우지 않는다 — 앞 패턴의 피격은 그 패턴의 임팩트에 예약돼 있고, 다음 패턴이
        //   그보다 먼저 판정 대상이 될 수 있다(완료 = Deadline, 임팩트 = Deadline + ImpactOffset). 지우면
        //   상호 공격·방어 실패의 피격이 통째로 사라진다. 취소된 패턴의 피격은 HandlePatternComplete가 지운다.
        exchangeNodesLeft = false;
        currentCountersOnFail = false;
        finalStarted = false;
        currentTemplate = info.Template;

        if (info.Template == null) return;

        currentAttacker = enemyDirector != null ? enemyDirector.CurrentAttacker : EnemySpace.Attacker.Player;
        currentCountersOnFail = info.Template.CountersOnFail;
        currentFinisher = false;

        // 칼이 닿는 시각 — 적 공격·표적 절단과 반드시 같은 식이어야 한다.
        float impactAlignTime = info.ImpactTime();
        pendingImpactAlignTime = impactAlignTime;

        // 공격 패턴의 결정타는 <b>특별 처치 전용</b>이다(docs/KeySlashCombat Step 4) — 다수 교전·정예 사슬의
        // 처치 엔트리이고 지금까지 사슬 전체가 정타일 때만. 그 외에는 마지막 키 베기가 마무리 일격이다.
        // 방어 패턴(PlayerParry)은 예전 그대로다.
        // 연타는 예외다 — 그 결정타는 창 끝의 마무리 일격이고 입력 마감(MashInputDeadline)이 그것에 묶여 있다(§2-1).
        if (currentAttacker == EnemySpace.Attacker.Player && !info.Template.AlwaysReservesFinisher)
        {
            bool chainClean = enemyDirector == null || enemyDirector.ChainAllMatched;
            if (!info.Finisher || !chainClean) return;
            currentFinisher = true;

            // 콤보는 마지막 노드의 키 베기가 곧 결정타다 — 결정타 슬롯을 따로 예약하지 않는다(docs/PatternStudio D2).
            // 예약이 없으므로 거리 커브는 임팩트 기준 월드 시계를 탄다(PlayerCombatMover.ResolveCurveTime).
            if (info.Template.HasCombo) return;
        }

        var alignment = currentAttacker == EnemySpace.Attacker.Enemy
            ? info.Template.PlayerParry
            : info.Template.PlayerAttack;

        // 슬롯이 비어 있으면 무연출이다. 예전에는 구 SuccessAnimationClip + 트림 4필드로 떨어지는 폴백이 있었지만,
        // 템플릿이 전부 ClipAlignment로 이관돼 발동할 수 없는 분기가 됐다(같은 클립이 두 군데 적혀 갈라지기만 했다).
        if (alignment == null || !alignment.IsUsable) return;

        pendingClip = alignment.Clip;
        pendingStartOffset = alignment.StartOffset;
        pendingDur = alignment.ResolvedDuration;
        pendingImpactSpan = alignment.ResolvedImpactSpan;
        pendingBaseSpeed = alignment.Speed;

        // 마지막 베기 이전의 칼질마다 한 번씩 멈춘다 → 그 총 정지 시간(F)만큼 재생이 안 흐른다.
        // ⚠ F를 미리 빼서 '일찍 시작'하는 것이 주 경로다. 배속으로 때우면 모션이 뭉개진다.
        // 정지 길이는 HitStopDirector에서 당겨 온다 — 두 곳에 적으면 언젠가 하나만 고쳐진다.
        // 합 원소의 칼질은 예산에 안 들어간다 — 합은 정렬 대상이 아니다(Plan 2 D-3).
        pendingExtraSpans = alignment.ResolvedExtraImpactSpans;
        pendingFreeze = ResolveFreezeBudget(pendingExtraSpans.Length);

        // 결정타 시작 → 임팩트까지의 저작 초.
        pendingAuthored = ClipSequence.AuthoredImpactSpan(alignment);

        pendingScheduleStart = FinalStartOf(impactAlignTime, pendingFreeze, pendingAuthored, info.FirstNodeTime);
        hasPending = true;
    }

    /// <summary>결정타 시작 시각의 식. <b>여기 한 곳에만 적는다</b> — 도착 마감(<c>EnemyDirector</c>)도 이것을 부른다.</summary>
    private static float FinalStartOf(float impact, float freeze, float authored, float firstNode)
        => Mathf.Max(impact - freeze - authored, firstNode);

    private ClipAlignment FinalSlotOf(Pattern template) => template == null ? null
        : template.Attacker == EnemySpace.Attacker.Enemy ? template.PlayerParry : template.PlayerAttack;

    /// <summary>
    /// 이 패턴의 결정타가 실제로 시작할 시각 — <see cref="pendingScheduleStart"/>와 같은 식(정지 예산 F 포함).
    /// 슬롯이 비면 <c>NaN</c>. <b>도착 마감이 이것을 써야 한다</b> — F를 빼고 재면 결정타가 F만큼 먼저 시작해
    /// 미끄러지며 휘두르다가 도착 순간 튄다(docs/ArrivalSnap B).
    /// </summary>
    public float ResolveFinalStart(Pattern template, float impactTime, float firstNodeTime)
    {
        var slot = FinalSlotOf(template);
        if (slot == null || !slot.IsUsable) return float.NaN;

        float freeze = ResolveFreezeBudget(slot.ResolvedExtraImpactSpans.Length);
        return FinalStartOf(impactTime, freeze, ClipSequence.AuthoredImpactSpan(slot), firstNodeTime);
    }

    /// <summary>
    /// 거리 커브 시각(임팩트 기준 상대초) → 그 키가 실제로 오는 월드 시각. 결정타 이전 시계
    /// (<see cref="PendingDuelCurveTime"/>)의 역함수다. 슬롯이 비면 <c>impact + rel</c>(예전 식).
    /// </summary>
    public float CurveRelToWorld(Pattern template, float impactTime, float firstNodeTime, float rel)
    {
        float start = ResolveFinalStart(template, impactTime, firstNodeTime);
        return float.IsNaN(start)
            ? impactTime + rel
            : start + ClipSequence.AuthoredImpactSpan(FinalSlotOf(template)) + rel;
    }

    /// <summary>
    /// 지금 이 배우의 액션을 <b>끊어도 되는 가장 이른 시각</b> — 정렬 결정타의 임팩트 + 히트스톱. 그 전에 끊으면
    /// 칼이 안 지나갔는데 몸이 갈라진다(§6·§11-3). 걸린 것이 없으면 <c>−∞</c>.
    /// </summary>
    public float EarliestCutTime
    {
        get
        {
            float floor = float.NegativeInfinity;
            float stop = hitStopDirector != null ? hitStopDirector.HitStopDuration : 0f;

            if (!float.IsNaN(playingImpactAlignTime) && playingImpactAlignTime + stop > Time.time)
                floor = playingImpactAlignTime + stop;
            if (hitStopped) floor = Mathf.Max(floor, hitStopReleaseTime);

            // 마지막 노드의 키 베기 — 칼이 절단 순간(임팩트 앵커)에 닿기 전에는 다음 교전 출발이 못 끊는다(docs/PatternStudio A-5).
            if (!float.IsNaN(keySlashImpactFloor) && keySlashImpactFloor + stop > Time.time)
                floor = Mathf.Max(floor, keySlashImpactFloor + stop);
            return floor;
        }
    }

    /// <summary>
    /// 결정타가 재생 중 소비할 총 정지 시간. 예산이 모자라면 마지막 임팩트가 그만큼 늦는다.
    /// </summary>
    private float ResolveFreezeBudget(int finalExtraCount)
    {
        if (hitStopDirector == null) return 0f;

        return finalExtraCount > 0 ? finalExtraCount * hitStopDirector.HitStopDuration : 0f;
    }

    /// <summary>
    /// 예약된 성공 애니의 시작 시각에 도달하면 재생한다. 남은 시간 기준으로 배속을 재계산해 <b>임팩트 프레임</b>을 정렬한다.
    /// 배속은 트림 전체에 걸리므로 임팩트 이후 잔여 구간도 같은 배속으로 이어 재생된다.
    /// </summary>
    private void TryStartPendingSuccess()
    {
        if (!hasPending || Time.time < pendingScheduleStart) return;

        // 정지로 소비될 F를 먼저 뺀다 — 그 시간 동안 클립은 안 흐르기 때문이다.
        // ⚠ 창이 예산을 못 감당하면(남은 시간 ≤ 0) 예산을 포기하고 F = 0으로 재계산한다.
        // 정렬은 그 뒤 따라잡기(ApplyHitStop 해제 경로)가 끌어온다.
        float freeze = pendingFreeze;
        if (pendingImpactAlignTime - freeze - Time.time <= 0f)
        {
            if (freeze > 0f)
                Debug.LogWarning(
                    $"[CharacterActionPlayer] 정지 예산({freeze:0.00}s)이 남은 창보다 커서 포기합니다 — " +
                    "추가 히트스톱 수를 줄이거나 마크를 앞으로 당기세요.", this);
            freeze = 0f;
        }

        float available = pendingImpactAlignTime - freeze - Time.time;
        float cap = Mathf.Max(maxAttackSpeed, pendingBaseSpeed);
        float needed = ClipSequence.ResolveRatio(pendingAuthored, available);
        float ratio = Mathf.Min(needed, cap / pendingBaseSpeed);

        WarnIfOverCompressed(needed, cap);

        headAuthored = 0f;

        // 합을 재생 중이었다면 이어지는 시퀀스로 끊고 들어간다 — 블렌드·스윙·복귀 스케줄을 새로 열지 않는다.
        bool fromExchange = exchangeActive;
        exchangeActive = false;
        PlayAlignedFinal(pendingBaseSpeed * ratio, continuesSequence: fromExchange);
        finalStarted = true;

        // ⚠ PlaySlot이 0으로 리셋한 뒤라 여기서 세워야 한다(피격·일회성은 0으로 남아 정렬 대상이 아니게 된다).
        impactAuthored = pendingAuthored;

        hasPending = false;
    }

    /// <summary>
    /// 압축이 눈에 보일 만큼 심하면 알린다. <b>조용히 어긋나는 게 최악</b>이라는 기존 규율 그대로다 —
    /// 패링은 칼끼리 만나는 거라 즉시 보이고, 시퀀스는 모션이 통째로 뭉개져 보인다.
    /// </summary>
    private void WarnIfOverCompressed(float ratio, float cap)
    {
        float finalSpeed = pendingBaseSpeed * ratio;
        if (finalSpeed <= cap) return;

        if (currentAttacker == EnemySpace.Attacker.Enemy)
        {
            Debug.LogWarning(
                $"[CharacterActionPlayer] 패링 클립이 배속 상한({cap:0.00})에 걸려 임팩트 정렬이 어긋납니다 " +
                $"(필요 {finalSpeed:0.00}배). 클립의 ImpactTime을 앞으로 당기세요.", this);
        }
    }

    /// <summary>
    /// 정렬 대상(마지막) 클립을 재생한다. 여기서부터는 <b>예전 단일 클립 경로와 완전히 같은 상태</b>가 되어
    /// 트림 끝 래치·복귀 세 경로·히트스톱 밀기가 그대로 돈다.
    /// </summary>
    private void PlayAlignedFinal(float speed, bool continuesSequence)
    {
        PlaySlot(pendingClip, pendingStartOffset, pendingDur, speed, isSwing: true, continuesSequence);

        playingBaseSpeed = pendingBaseSpeed;             // 거리 커브의 시간 단위 = 저작 배속(툴의 t와 같다)
        playingImpactAlignTime = pendingImpactAlignTime; // 이 헤드가 '어느 패턴의 것'인지
        playingElementDuration = pendingDur;
        playingExtraSpans = pendingExtraSpans;
        extraCursor = 0;
        EmitNextExtraImpact();
        RefreshElementEnd();

        // 합을 거쳐 왔다면 복귀 스케줄이 합의 것이다. 결정타의 배속으로 정확히 다시 세운다.
        if (continuesSequence)
        {
            actionEndTime = Time.time + pendingDur / Mathf.Max(speed, 0.01f);
            recoveryEndTime = actionEndTime + recoveryHoldDuration;
        }
    }

    /// <summary>
    /// 지금 원소가 끝나는 시각을 <b>남은 클립 내용에서</b> 다시 구한다. 정지·따라잡기로 배속이 바뀐 뒤에도
    /// 자기 수정되는 것이 이 계산의 존재 이유다(시작 시각에서 한 번 재면 그 뒤 배속 변화를 못 따라간다).
    /// </summary>
    private void RefreshElementEnd()
    {
        float remaining = Mathf.Max(playingElementDuration - clipConsumed, 0f);
        elementEndTime = Time.time + remaining / Mathf.Max(playSpeed, 0.01f);
    }

    // ─────────────────────────── 히트스톱 ───────────────────────────

    /// <summary>
    /// 임팩트 프레임에서 <b>공격 클립만</b> 멈춘다. 판정·오디오·이동은 전혀 건드리지 않는다 —
    /// 멈추는 것은 Animator의 Speed Multiplier(<c>AttackSpeed</c>) 하나뿐이다.
    /// (<c>Time.timeScale</c>은 쓸 수 없다. 채보는 <c>audioSource.time</c>으로 도는데 판정은 <c>Time.time</c>이라
    /// 시계를 내리면 둘이 영구히 갈라진다 — 히트스톱 한 번이 <c>perfectWindow</c>(0.05초)를 넘는다.)
    ///
    /// <para><b>⚠ '밀기'다. 캐치업이 아니다</b> — 적(<c>EnemyView.ApplyHitStop</c>)과 같은 모델이다.
    /// 공격 클립은 임팩트를 <b>트림 끝 근처</b>에 찍으므로 임팩트 시점에 남은 트림 내용이
    /// 실측 0.036~0.109초뿐이다(전 패턴 10/10). 정지 0.08초가 그보다 길어서
    /// <b>재개하는 순간 이미 원래 종료 시각이 지나 있다</b> — 압축할 시간이 음수라 캐치업이 원리적으로 불가능하다.</para>
    ///
    /// <para>그래서 여기서는 <b>복귀 스케줄을 정지 시간만큼 통째로 뒤로 민다</b>
    /// (<see cref="actionEndTime"/>·<see cref="recoveryEndTime"/>). 클립은 멈춘 자리에서 원래 배속으로 이어진다.
    /// <b>임팩트는 이미 지나간 뒤라 §6의 정렬은 깨지지 않는다</b> — 미는 것은 마무리 동작과 복귀뿐이다.</para>
    ///
    /// <para>비용은 하나다: 임팩트 이후가 전부 <paramref name="duration"/>만큼 늦는다.
    /// <b>다음 공격은 자기 Deadline에서 독립적으로 예약되므로 제시각에 그대로 시작한다</b> —
    /// 실제로 줄어드는 것은 그 사이 Sprint가 보이는 시간뿐이고, <see cref="minRunExposure"/>(0.35초) 대비 여유가 있다.</para>
    /// </summary>
    /// <returns>실제로 멈췄으면 true.</returns>
    public bool ApplyHitStop(float duration)
    {
        if (attackLayerIndex < 0 || duration <= 0f) return false;
        if (hitStopped) return false;

        // 트림 구간(스윙)을 재생 중일 때만 의미가 있다. speedRestored가 서 있으면 이미 마무리 동작이다.
        if (speedRestored || !swingActive) return false;

        // 멈추기 전에 지금까지의 진행분을 확정한다 — 해제 시 남은 스팬을 알아야 한다.
        CommitHeadProgress();

        hitStopReleaseTime = Time.time + duration;
        hitStopped = true;

        // ⚠ 임팩트를 '지난 뒤'에만 복귀 스케줄을 민다. 아직 전이라면 미는 순간
        // 마지막 베기가 정지 시간만큼 늦어져 표적 절단과 어긋난다 — 그건 해제 시 배속으로 벌충한다.
        if (!IsBeforeImpact())
        {
            actionEndTime += duration;
            recoveryEndTime += duration;
        }

        animator.SetFloat(attackSpeedHash, 0f);
        return true;
    }

    /// <summary>
    /// 정렬 대상 재생이면서 아직 마지막 베기(임팩트 프레임)에 도달하지 않았는가.
    /// 합 원소는 정렬 대상이 아니라(<c>impactAuthored = 0</c>) 언제나 거짓이다.
    /// </summary>
    private bool IsBeforeImpact() => impactAuthored > 0f && headAuthored < impactAuthored;

    /// <summary>
    /// 정지를 푼다. <b>임팩트 전이면 배속을 다시 계산한다</b>(따라잡기) —
    /// 남은 임팩트 스팬을 남은 실시간에 정확히 채워 마지막 베기가 제자리에 도착하게 한다.
    ///
    /// <para>예산(<c>pendingFreeze</c>)이 정확하면 이 값은 원래 배속과 거의 같다.
    /// 따라잡기는 <b>주 수단이 아니라 오차 보정</b>이다 — 스톱이 하나 버려지거나 창이 모자랐을 때 자기 수정된다.</para>
    /// </summary>
    private void ReleaseHitStop()
    {
        segmentStartTime = Time.time;

        if (IsBeforeImpact())
        {
            float remainingAuthored = impactAuthored - headAuthored;
            float remainingTime = pendingImpactAlignTime - Time.time;

            if (remainingTime > 0.0001f)
            {
                float needed = remainingAuthored / remainingTime;
                float cap = Mathf.Max(maxAttackSpeed, playSpeed);

                if (needed * playingBaseSpeed > cap)
                    Debug.LogWarning(
                        $"[CharacterActionPlayer] 히트스톱 이후 따라잡기가 배속 상한({cap:0.00})에 걸렸습니다 " +
                        $"(필요 {needed * playingBaseSpeed:0.00}배) — 마지막 베기가 절단보다 늦습니다. 추가 스톱 수를 줄이세요.", this);

                playSpeed = Mathf.Clamp(Mathf.Max(needed, 0.01f) * playingBaseSpeed, 0.01f, cap);
            }
        }

        animator.SetFloat(attackSpeedHash, playSpeed);

        // 배속이 바뀌었으니 이 원소가 끝나는 시각도 다시 잡는다(정지 시간만큼 밀린 것도 여기서 흡수된다).
        RefreshElementEnd();

        // 다음 칼질은 이 시점에야 정확히 계산된다(정지로 밀렸으므로).
        EmitNextExtraImpact();
    }

    /// <summary>
    /// 아직 안 온 칼질 중 <b>하나만</b> 알린다. 남은 클립 스팬을 지금 배속으로 나눠 절대 시각을 만든다.
    /// 이미 지나간 마크는 건너뛴다(정지가 길어 통째로 삼켜진 경우).
    /// </summary>
    private void EmitNextExtraImpact()
    {
        if (OnExtraImpact == null || playingExtraSpans == null) return;

        while (extraCursor < playingExtraSpans.Length)
        {
            float remainingSpan = playingExtraSpans[extraCursor] - clipConsumed;
            extraCursor++;

            if (remainingSpan <= 0f) continue; // 이미 지나갔다

            OnExtraImpact.Invoke(Time.time + remainingSpan / Mathf.Max(playSpeed, 0.01f));
            return;
        }
    }

    // ─────────────────────────── 합(노드 반응) ───────────────────────────

    /// <summary>
    /// 합 신호(입력 또는 대체 재생)를 받아 그 노드의 플레이어 클립을 재생한다.
    ///
    /// <para><b>버리는 경우가 셋이다</b> — 다른 패턴의 신호(판정 대상이 아니다) · 연타 · <b>결정타가 이미 시작했다</b>.
    /// 결정타는 임팩트에서 역산해 예약되므로 와인드업이 길면 마지막 합 신호보다 먼저 시작할 수 있고,
    /// 그때 합을 재생하면 결정타가 끊겨 칼이 임팩트에 안 닿는다(§6 정렬 붕괴). 결정타가 늘 이긴다.</para>
    /// </summary>
    private void HandleExchangeCue(ExchangeCueInfo info)
    {
        if (info.Template == null || info.Template != currentTemplate || !info.Template.HasNodeReactions) return;
        if (finalStarted) return;

        exchangeNodesLeft = info.NodePosition < info.NodeCount - 2;

        var clip = info.ResolveClip(info.Template.PlayerExchangeClips, player: true);
        if (clip == null) return;

        PlayExchangeElement(clip, Time.time - info.NodeTime, info.Bpm);
    }

    /// <summary>합의 Impact에 닿으면 따라잡기 배속을 원래 박 배속으로 되돌린다.</summary>
    private void TickExchangeRestore()
    {
        if (exchangeRestoreAt <= 0f || Time.time < exchangeRestoreAt) return;
        exchangeRestoreAt = 0f;

        // 다른 클립이 이미 들어왔으면(결정타·피격·다음 합) 그 배속을 건드리지 않는다.
        if (!exchangeActive || hitStopped) return;

        CommitHeadProgress();
        playSpeed = exchangeRestoreSpeed;
        animator.SetFloat(attackSpeedHash, playSpeed);
        RefreshElementEnd();
        actionEndTime = elementEndTime;
        recoveryEndTime = actionEndTime + recoveryHoldDuration;
    }

    /// <summary>
    /// 합 원소 하나를 재생한다. <b>정렬 대상이 아니다</b> — 배속은 박 수가 정하고(<see cref="BeatClip.PlaySpeed"/>, 1 미만 금지),
    /// 대체 재생이면 지난 시간만큼 <b>앞으로 감아</b> 예정 시각에 시작한 것과 같은 프레임에서 시작한다.
    ///
    /// <para>첫 합은 새 액션으로 들어가고(블렌드 인 · 스윙 발행), 둘째부터는 <b>이어지는 시퀀스</b>다(§6-1의 건너뛰는 여섯).</para>
    /// </summary>
    /// <param name="lateSeconds">예정 시각보다 늦은 실시간(초). 늦었으면 Impact가 예정대로 닿도록 그때까지 배속을 올려
    /// 따라잡고, 따라잡을 수 없으면 늦은 만큼 시작선을 자른다(<see cref="ExchangePlayback"/>). 일찍 친 입력은 처음부터.</param>
    private void PlayExchangeElement(ClipAlignment clip, float lateSeconds, float bpm)
    {
        float speed = clip.Speed * BeatClip.PlaySpeed(ClipSequence.AuthoredDuration(clip), clip.Beats, bpm);
        var plan = ExchangePlayback.Resolve(clip.ResolvedImpactSpan, speed, lateSeconds, maxAttackSpeed);
        float skipClip = plan.SkipClip;
        float duration = clip.ResolvedDuration - skipClip;

        // 감은 양이 트림을 다 먹었으면 건너뛴다 — 끝난 동작을 한 프레임 보여 주면 깜빡임이다.
        if (duration <= 0.0001f) return;

        bool continues = exchangeActive;
        PlaySlot(clip.Clip, clip.StartOffset + skipClip, duration, plan.StartSpeed, isSwing: true, continuesSequence: continues);

        // ⚠ PlaySlot(continuesSequence: false)이 합 모드를 내리므로 재생 뒤에 올린다.
        exchangeActive = true;
        playingBaseSpeed = clip.Speed;
        exchangeRestoreAt = plan.RestoreAfter > 0f ? Time.time + plan.RestoreAfter : 0f;
        exchangeRestoreSpeed = speed;
        RefreshElementEnd();

        // 이어지는 시퀀스에서는 PlaySlot이 복귀 스케줄을 안 세운다 — 이 원소의 끝으로 다시 잡는다
        // (결정타가 없을 때 게이트가 열리는 시점이다).
        if (continues)
        {
            actionEndTime = elementEndTime;
            recoveryEndTime = actionEndTime + recoveryHoldDuration;
        }
    }

    // ─────────────────────────── 첫 미스 → 힛 ───────────────────────────

    /// <summary>
    /// 판정 대상의 첫 미스 순간. <b>맞는 패턴에서만</b> 예약/진행 중이던 대응 애니를 취소한다.
    ///
    /// <para><b>⚠ <c>Attacker.Player</c> 실패는 취소하지 않는다 — 칼은 그대로 나간다.</b>
    /// 예약은 임팩트에서 와인드업만큼 역산한 시각에 시작하므로(실측 p50 0.26초) <b>대개 마지막 노드보다 이르다</b> —
    /// 여기서 예약을 버리면 미스가 이를수록 클립이 통째로 사라지고 늦으면 나오는 <b>비대칭</b>이 난다.
    /// 화면에 남아야 하는 사실은 "안 휘둘렀다"가 아니라 <b>"휘둘렀는데 막혔다"</b>이고,
    /// 막는 쪽은 <c>EnemyDirector</c>가 그 실패를 언제나 패링으로 해석해 맡는다.</para>
    ///
    /// <para><b>실패해도 정렬이 안 깨진다</b> — 미스는 <c>Deadline</c>을 움직이지 않으므로
    /// <c>impact = Deadline + ImpactOffset</c>이 그대로다(§6).</para>
    ///
    /// <para><b>피격은 즉시가 아니라 <c>impactTime</c>에 예약한다.</b> 첫 미스 순간엔 적 칼이 아직 도착 전이라
    /// 그때 맞으면 칼보다 먼저 맞는 그림이 된다. 맞는 경우는 둘뿐이다 — 적이 공격자였거나(패링 실패),
    /// 상호 공격이었거나(<see cref="PatternSpace.Pattern.CountersOnFail"/>, 적도 같이 휘둘렀다).</para>
    /// </summary>
    private void HandleJudgeTargetFirstMiss()
    {
        if (missedThisTarget) return;
        missedThisTarget = true;

        // 특별 처치는 사슬 전체 정타여야 한다 — 아직 시작 안 했으면 거둔다(시작했으면 hasPending은 이미 false다).
        if (currentFinisher)
        {
            hasPending = false;
            currentFinisher = false;
            return;
        }

        // 적이 안 휘두른 패턴 — 맞을 일이 없고, 그래서 취소할 이유도 없다. 예약을 그대로 두면
        // 베기가 제시각에 시작하고 이미 시작했다면 이어진다.
        // ⚠ RaiseSwingEnded를 부르면 안 된다 — swingActive가 내려가 히트스톱 가드가 풀리고
        //   칼날 트레일이 스윙 도중에 꺼진다.
        if (currentAttacker != EnemySpace.Attacker.Enemy && !currentCountersOnFail) return;

        hasPending = false; // 예약 취소 → 원래 나올 대응(패링·상호 공격의 베기)이 안 나옴

        // 합을 재생 중이었다면 그 원소는 끝까지 재생되고 거기서 복귀한다(게이트가 hasPending을 보므로 저절로 열린다).
        // 남은 노드의 합은 계속 나온다 — 공방의 박은 끊기지 않는다.

        hasPendingHit = true;
        pendingHitTime = pendingImpactAlignTime;
    }

    /// <summary>
    /// 패턴이 <b>취소</b>됐다 — 재시도 되감기로 큐에서 걷힌 패턴이다.
    ///
    /// <para><b>⚠ 이 클래스는 이미 그 패턴의 베기를 예약해 뒀다.</b> 취소될 패턴이 한 프레임 동안
    /// 판정 대상이 되므로 <c>OnJudgeTargetBegan</c>이 이미 돌았고, 그대로 두면 오지도 않을 패턴의
    /// 임팩트 시각에 <b>허공을 베는 스윙</b>이 나간다(되감기 간격이 1초 남짓이라 눈에 그대로 보인다).</para>
    ///
    /// <para><b>⚠ 이미 시작한 재생은 끊지 않는다</b> — §6의 "휘둘렀는데 막혔다"와 같은 결이고,
    /// 여기서 끊으면 <c>swingActive</c>가 내려가 히트스톱 가드와 트레일이 스윙 도중에 꺼진다.</para>
    /// </summary>
    private void HandlePatternComplete(PatternSpace.PatternCompletionInfo info)
    {
        if (!info.Cancelled) return;

        hasPending = false;
        hasPendingHit = false;
    }

    /// <summary>적 칼이 도착하는 시각에 피격을 재생한다. 예약 메커니즘은 성공 애니와 동일하다.</summary>
    private void TryStartPendingHit()
    {
        if (!hasPendingHit || Time.time < pendingHitTime) return;
        hasPendingHit = false;

        PlayHitReaction();
    }

    /// <summary>
    /// 피격 리액션을 <b>지금</b> 재생한다. 패턴 실패(<see cref="TryStartPendingHit"/>)와
    /// 패턴 밖의 피격(기습 회피 실패)이 같은 경로를 쓴다 — 맞는 건 맞는 거라 가를 이유가 없다.
    ///
    /// <para><see cref="OnPlayerHit"/>가 여기서 나므로 <b>카메라 피격 큐·체력 감소가 그대로 따라온다</b>
    /// (구독자 쪽에 새 배선이 필요 없다).</para>
    /// </summary>
    public void PlayHitReaction()
    {
        AnimationClip hit = NextHitClip();
        if (hit != null)
            PlaySlot(hit, 0f, hit.length, 1f, isSwing: false);
        else
            RaiseSwingEnded(); // 힛 클립이 없어도 진행 중이던 베기는 취소됐다.

        OnPlayerHit?.Invoke();
    }

    /// <summary>
    /// 클립 하나를 <b>일회성</b>으로 재생한다(회피 구르기 등). 휘두르는 동작이 아니므로 트레일은 켜지지 않는다.
    ///
    /// <para><b>예약(<c>hasPending</c>)은 건드리지 않는다</b> — 다음 공격은 자기 <c>Deadline</c>에서 독립 예약이라
    /// 제시각에 시작하고, 겹치면 크로스페이드가 이 클립을 끊을 뿐 임팩트 정렬은 안 깨진다.</para>
    /// </summary>
    /// <param name="speed">배속. 창이 빠듯할 때 구르기를 압축하는 노브다.</param>
    public void PlayOneShot(AnimationClip clip, float speed = 1f)
    {
        if (clip == null) return;

        PlaySlot(clip, 0f, clip.length, Mathf.Max(speed, 0.01f), isSwing: false);
    }

    /// <summary>
    /// 연타 타격 하나. <b>정렬 대상이 아니다</b> — 타격 시각은 플레이어가 정하므로 역산할 시각이 없다(§6의 전제가 없다).
    /// 그래서 <c>ImpactTime</c>을 정렬 앵커가 아니라 <b>재생 시작점</b>으로 쓴다: 와인드업을 건너뛰고
    /// <b>써는 구간만</b> 나온다.
    ///
    /// <para>클립은 리스트를 <b>번갈아</b> 돈다(<c>hitClips</c>와 같은 관용구) — 하나만 반복하면
    /// 연타가 한 동작의 되감기로 보인다. <b>목표 타수를 넘겨도 계속 돈다</b>: 그것이
    /// "그 이상은 애니메이션만 변경된다"의 구현이다.</para>
    ///
    /// <para>⚠ <c>isSwing: true</c>여야 한다 — <see cref="ApplyHitStop"/>의 가드가 <c>swingActive</c>를 본다.</para>
    /// </summary>
    /// <summary>연타 타격이 돌아가며 쓰는 키(인덱스 = 키 − 1): 4 · 2 · 6 · 8.</summary>
    private static readonly int[] MashKeyCycle = { 3, 1, 5, 7 };

    private void HandleMashHit(MashHitInfo info)
    {
        // ⚠ 커서를 들지 않는다. 누적 타수에서 유도하므로 적 리액션·이펙트가 '같은 답'을 볼 수밖에 없다
        //    (각자 커서를 돌리면 언젠가 다른 모션에 다른 리액션이 붙는다).
        // 연타 타격은 키 4 → 2 → 6 → 8 베기를 돌아가며 쓴다(키 베기 세트의 첫 변주). 세트에 없으면 패턴의 타격 클립.
        ClipAlignment alignment = null;
        if (keySlashSet != null)
        {
            int key = MashKeyCycle[(Mathf.Max(1, info.Hits) - 1) % MashKeyCycle.Length];
            alignment = keySlashSet.Resolve(key, 0)?.clip;
        }
        if (alignment == null || !alignment.IsUsable)
        {
            var strike = info.Template.MashStrikeFor(info.Hits);
            alignment = strike != null ? strike.PlayerClip : null;
        }
        if (alignment == null || !alignment.IsUsable) return;

        float trimStart = alignment.StartOffset;
        float end = trimStart + alignment.ResolvedDuration;
        float impact = alignment.ImpactTime > 0f ? alignment.ImpactTime : trimStart;

        // 임팩트 '부터'가 아니라 임팩트 '직전'부터 시작한다 — 그 짧은 구간이 칼이 지나가는 순간이다.
        // ⚠ 임팩트에서 정확히 시작하면 보이는 것이 마무리 동작(follow-through)뿐이라
        //   매 타격이 '느리게 가라앉는 모션'이 되고, 그게 연타 전체를 흐느적거리게 만든다.
        float from = Mathf.Max(impact - mashPreRoll, trimStart);
        if (end - from <= 0f) return;

        // ⚠ 크로스페이드가 짧아야 임팩트 포즈가 실제로 '도착'한다. 일반 공격값(0.15초)은
        //   연타 간격과 같은 자릿수라 포즈가 도착하기 전에 다음 타격이 들어오고,
        //   캐릭터가 영원히 두 포즈 사이에서 섞인 채로 남는다.
        PlaySlot(alignment.Clip, from, end - from, alignment.Speed, isSwing: true,
                 continuesSequence: false, crossFadeOverride: mashCrossFadeDuration);
    }

    /// <summary>
    /// 키 베기 하나(docs/KeySlashCombat). 키를 누르면 판정과 무관하게 그 키의 베기가 나간다 —
    /// 저작한 Start부터 End까지 재생한다(docs/KeySlashStartPlayback). 구간·배속은 <see cref="KeySlashPlayback"/>가 정한다.
    ///
    /// <para><b>마지막 노드의 적중은 임팩트 앵커에 맞춘다</b> — 그 베기가 마무리 일격이라, 클립 임팩트 프레임이
    /// <c>Deadline + ImpactOffset</c>(절단·카메라·히트스톱의 공통 시각)에 오도록 시작 지점을 역산한다.</para>
    ///
    /// <para>결정타(특별 처치·패링)가 이미 시작했으면 버린다 — 결정타가 늘 이긴다(§6-1과 같은 규칙).</para>
    /// </summary>
    /// <summary>테스트 벤치(<c>KeySlashTestBench</c>)용 진입점 — <c>PatternHandler</c> 없이 키 베기를 낸다.</summary>
    public void PlayKeySlash(KeySlashInfo info) => HandleKeySlash(info);

    private void HandleKeySlash(KeySlashInfo info)
    {
        if (info.Kind == KeySlashKind.Mash) return;   // 연타는 자기 타격 클립(HandleMashHit)이 든다
        if (!info.Animates) return;                   // 진행 중인 comboPlaysAlways 콤보 클립을 끊지 않는다(docs/ComboAlwaysPlay D5)
        if (finalStarted) return;

        // 변주는 KeySlashSet.Resolve(info) 하나가 고른다 — 콤보 패턴의 정타면 그 노드의 콤보 구간(docs/ComboPattern).
        var variant = keySlashSet != null ? keySlashSet.Resolve(info) : null;
        var alignment = variant?.clip;
        if (alignment == null || !alignment.IsUsable) return;

        // 구간·배속은 적 반응과 같은 함수가 정한다 — 박/다음 노트 안에 끝나고, 마지막 노드면 임팩트가 절단 순간에 온다.
        var play = KeySlashPlayback.Resolve(alignment, info, Time.time, Time.deltaTime);
        if (play.IsEmpty) return;

        // 막기·패리는 접촉 시각까지 남은 시간만큼 섞는다 — 칼이 닿는 프레임에 막기 자세가 완성된다(docs/InputVariety D4).
        bool guard = KeySlashSet.IsGuard(info);
        float crossFade = guard
            ? Mathf.Clamp(play.ImpactAt - Time.time, guardBlendMin, Mathf.Max(guardBlendMin, guardBlendMax))
            : mashCrossFadeDuration;

        PlaySlot(alignment.Clip, play.From, play.End - play.From, play.Speed, isSwing: true,
                 continuesSequence: false, crossFadeOverride: crossFade);

        // 마지막 노드 적중은 임팩트 앵커에 정렬돼 있다 — 그 칼이 닿기 전에 끊기지 않게 바닥으로 건다.
        // 다른 입력이면 지운다(새 베기가 앞선 베기를 이미 끊었다).
        keySlashImpactFloor = info.IsLastNode && (info.Lands || info.Kind == KeySlashKind.Scheduled) ? play.ImpactAt : float.NaN;

        // 막기는 트레일을 안 켠다(docs/KeyGuard D7). 막기 클립(BlockIdle)에도 트레일 클립 이벤트가 박혀 있어서
        // 막기 동안 Animator 이벤트를 끈다 — 다음 PlaySlot이 되켠다(QA BUG-1). 클립 이벤트는 트레일 둘뿐이라 다른 연출은 안 잃는다.
        // 직전 클립이 이벤트로 켠 트레일은 그 끝 이벤트가 이제 안 오므로 여기서 끈다.
        if (guard)
        {
            animator.fireEvents = false;
            SendTrailMessage("StopSwordTrail");

            // 패리는 튕겨낸 뒤 반격 칼질이 있다 — 그 칼이 닿을 때까지 트레일을 켠다(docs/InputVariety D6).
            // 반격 마크가 없는 변주(막기 폴백 포함)는 칼질이 없다 — 트레일 없음.
            if (KeySlashSet.IsParry(info) && variant != null && variant.counterImpact > 0f)
            {
                keySlashTrailOn = true;
                keySlashTrailStopAt = Time.time + Mathf.Max(variant.CounterImpact - play.From, 0f) / play.Speed;
                SendTrailMessage("StartSwordTrail");
            }
            return;
        }

        // 트레일은 전투 중(판정 대상이 있을 때)만 — 대상 없이 누른 키(튜토리얼 문서 넘기기 · 탐색 등)는 베기만 나간다.
        if (info.Template == null) return;

        // 키 베기의 마지막 임팩트는 판정 임팩트(ImpactAt)다 — 추가 칼질(extraImpactTimes)은 전부 그 앞이다.
        keySlashTrailOn = true;
        keySlashTrailStopAt = play.ImpactAt;
        SendTrailMessage("StartSwordTrail");
    }

    /// <summary>클립 애니메이션 이벤트와 같은 수신자(Animator 오브젝트의 <c>HS_SwordTrailAnimationEvents</c>)에 보낸다.</summary>
    private void SendTrailMessage(string method)
    {
        if (animator != null) animator.SendMessage(method, SendMessageOptions.DontRequireReceiver);
    }

    /// <summary>피격 리액션 클립을 번갈아 반환한다. 배선이 없으면 null. (랜덤을 원하면 이 인덱스 선택만 교체.)</summary>
    private AnimationClip NextHitClip()
    {
        if (hitClips == null || hitClips.Length == 0) return null;

        AnimationClip clip = hitClips[hitIndex];
        hitIndex = (hitIndex + 1) % hitClips.Length;
        return clip;
    }

    // ─────────────────────────── 재생 프리미티브 ───────────────────────────

    /// <summary>
    /// 주어진 클립의 [startOffset, startOffset+dur] 구간을 speed 배속으로 재생한다(듀얼 슬롯 교대 + 크로스페이드).
    ///
    /// <paramref name="isSwing"/>은 이 클립이 <b>칼을 휘두르는 동작인지</b>다(성공 베기 = true, 피격 = false).
    /// 진입 시 <b>무조건</b> 이전 스윙을 끝내는데, 이 클립이 이전 액션을 트림 끝 전에 인터럽트했을 수 있기 때문이다
    /// (베기 도중 미스 → 피격으로 끊김). 그러지 않으면 트레일이 켜진 채 남는다.
    ///
    /// <para><paramref name="continuesSequence"/>는 이 클립이 <b>같은 시퀀스의 다음 원소</b>인지다. true면
    /// 아래 다섯을 건너뛴다 — 하나만 빠져도 증상이 다 다르다:
    /// 복귀 스케줄(1타 만에 종료) · 레이어 웨이트 블렌드(매 타 깜빡임) ·
    /// 히트스톱 플래그(전환이 정지를 삼킴) · 스윙 재발행(<c>swingActive</c>가 잠깐 false → 그 순간 히트스톱이 무시됨) ·
    /// 헤드 리셋(거리 커브의 원점이 원소마다 다시 잡힘).</para>
    /// </summary>
    private void PlaySlot(AnimationClip clip, float startOffset, float dur, float speed, bool isSwing,
                          bool continuesSequence = false, float crossFadeOverride = -1f)
    {
        if (overrideController == null || placeholderA == null || placeholderB == null || attackLayerIndex < 0) return;

        if (!continuesSequence)
        {
            if (isSwing) RaiseSwingBegan();
            else RaiseSwingEnded();
        }

        int targetStateHash = useSlotA ? attackStateAHash : attackStateBHash;
        AnimationClip targetPlaceholder = useSlotA ? placeholderA : placeholderB;

        overrideController[targetPlaceholder] = clip;

        animator.fireEvents = true;   // 막기가 끈 클립 이벤트를 되켠다(docs/KeyGuard) — 막기면 HandleKeySlash가 곧바로 다시 끈다
        animator.SetFloat(attackSpeedHash, speed);
        speedRestored = false;

        playSpeed = Mathf.Max(speed, 0.01f);
        segmentStartTime = Time.time;
        clipConsumed = 0f;           // ⚠ 원소마다 리셋된다 — 추가 히트스톱 마크가 그 원소의 클립 초라서다.
        playingElementDuration = dur;
        playingImpactAlignTime = float.NaN;
        playingExtraSpans = null;
        extraCursor = 0;

        // 트림 끝 뒤에는 배속 1로 클립 끝까지 흐른다 — 끝 포즈 경로가 그 끝을 기다린다(docs/IdleEndPose).
        playingClip = clip;
        playingTailLength = Mathf.Max(clip.length - (startOffset + dur), 0f);

        if (!continuesSequence)
        {
            idleEndHandled = false;
            // 새 클립이 들어오면 진행 중이던 히트스톱은 의미를 잃는다(정지시킬 대상 자체가 바뀌었다).
            hitStopped = false;

            // 진행 중이던 합은 여기서 끊긴다 — 다음 패턴 · 피격 · 일회성이 전부 이 경로다.
            exchangeActive = false;
            exchangeRestoreAt = 0f;

            // 헤드는 시퀀스 단위다. 정렬 대상이면 호출부가 곧바로 impactAuthored를 채운다.
            headAuthored = 0f;
            impactAuthored = 0f;

            actionEndTime = Time.time + dur / Mathf.Max(speed, 0.01f);
            recoveryEndTime = actionEndTime + recoveryHoldDuration;

            // 웨이트는 즉시 1로 점프시키지 않는다. 복귀(blend-out) 도중 인터럽트되면 현재 웨이트에서 이어 올린다.
            blendInStartTime = Time.time;
            blendInFromWeight = animator.GetLayerWeight(attackLayerIndex);
            blendOutLatched = false;
        }

        // CrossFadeInFixedTime의 fixedTimeOffset은 '클립 초'가 아니라 스테이트 speed가 곱해지는 '스테이트 재생 초'로 해석된다.
        // AttackSpeed를 먼저 걸어둔 상태이므로 startOffset(클립 초)을 speed로 나눠 넘겨야 실제 클립상 startOffset 지점에서 시작한다.
        // (보정하지 않으면 startOffset*speed 지점에서 시작해 클립 끝에 조기 도달 → Exit Time 전이로 애니가 중간에 끊긴다.)
        float crossFade = crossFadeOverride >= 0f ? crossFadeOverride : attackCrossFadeDuration;
        animator.CrossFadeInFixedTime(targetStateHash, crossFade, attackLayerIndex, startOffset / Mathf.Max(speed, 0.01f));

        useSlotA = !useSlotA;
    }
}
