using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Playables;

/// <summary>놓는 법(docs/HandGrab).</summary>
public enum HandRelease
{
    /// <summary>지정 자세(없으면 그 자리)로 옮겨 내려놓고 원래 부모로.</summary>
    PutDown,
    /// <summary>손에서 놓아 떨어뜨린다(물리 없이 닫힌 식).</summary>
    Drop,
    /// <summary>물체를 끈다.</summary>
    Hide,
    /// <summary>쥔 채 그 손의 IK만 푼다(클립이 이어받을 때).</summary>
    Keep,
}

/// <summary>
/// 컷신 대역이 손으로 물체(<see cref="IGrabbable"/>)를 쥔다(docs/HandGrab) — 팔 · 손가락 IK, 시선, 허리 숙임의 <b>유일 관리 지점</b>.
/// 제약 구성은 <c>Tools/Hand Grab/Setup Rig On Selected</c>가 만들고, 이 컴포넌트는 무게와 목표만 움직인다.
///
/// <para><b>손이 닿는 자리는 물체가 정한다</b>(<see cref="HandContact"/>) — 손바닥 자리에 손바닥 가운데가 오게 손목 목표를 역산하고,
/// 손가락마다 Two Bone IK(첫마디 → 끝마디)가 끝마디 관절을 손가락 자리로 보낸다. 접촉점이 없는 손가락만 쥐기 포즈 각도로 굽힌다(<c>LateUpdate</c>).</para>
///
/// <para>Timeline <see cref="HandGrabTrack"/>의 <see cref="HandGrabMarker"/>를 받는다. 컷신 대역 · 연출 배우 전용 — 전투 플레이어에는 붙이지 않는다.</para>
///
/// <para>규칙(docs/TutorialScenario K-5): 손 축 · 손바닥 위치는 손가락 뼈로 <b>실측</b>, 모든 무게는 시간 보간, 숙이는 동안 시선 무게를 줄인다.
/// 양손: 먼저 쥔 손이 주인(물체를 손 뼈 밑으로 붙인다), 다른 손은 물체 위 자기 자리를 따라간다. 쥔 물체가 밖에서 꺼지면 손을 놓는다.</para>
/// </summary>
public class HandGrabRig : MonoBehaviour, INotificationReceiver
{
    [Header("Constraints")]
    [SerializeField] private MultiAimConstraint[] lookConstraints;
    [SerializeField] private MultiAimConstraint leanConstraint;
    [SerializeField] private TwoBoneIKConstraint leftArm;
    [SerializeField] private TwoBoneIKConstraint rightArm;
    [Tooltip("손가락 IK — 엄지 · 검지 · 중지 · 약지 · 소지(첫마디 → 끝마디).")]
    [SerializeField] private TwoBoneIKConstraint[] leftFingers = new TwoBoneIKConstraint[5];
    [SerializeField] private TwoBoneIKConstraint[] rightFingers = new TwoBoneIKConstraint[5];

    [Header("Targets (이 컴포넌트가 움직인다)")]
    [SerializeField] private Transform lookTarget;
    [SerializeField] private Transform restLook;
    [SerializeField] private Transform leanTarget;
    [SerializeField] private Transform leftTarget;
    [SerializeField] private Transform rightTarget;

    [Header("Timing")]
    [Tooltip("시선 무게 · 놓을 때(팔 · 숙임)의 보간 시간(초). 뻗기 · 옮기기의 팔 · 숙임은 마커 시간을 따른다.")]
    [Min(0.01f)] [SerializeField] private float blendDuration = 0.3f;
    [Tooltip("쥐는 데(손가락이 닫히는 데) 걸리는 시간(초).")]
    [Min(0.01f)] [SerializeField] private float gripDuration = 0.15f;
    [Min(0f)] [SerializeField] private float lookSmoothTime = 0.15f;
    [Tooltip("허리를 숙이는 동안 시선 무게 배율 — 숙임과 시선이 겹치면 상체가 과하게 접힌다.")]
    [Range(0f, 1f)] [SerializeField] private float lookScaleWhileLeaning = 0.5f;
    [Tooltip("숙임 1일 때 척추가 기우는 각도(도) — 책상 높이의 물건은 40~45°는 숙여야 팔이 닿는다.")]
    [Range(0f, 70f)] [SerializeField] private float maxLeanDegrees = 45f;

    // 접촉점이 없는 손가락의 굽힘(도) — [포즈][엄지·검지·중지·약지·소지][마디 1·2·3]
    private static readonly float[][][] GripAngles =
    {
        new[] { new[] { 15f, 35f, 35f }, new[] { 65f, 85f, 55f }, new[] { 65f, 85f, 55f }, new[] { 65f, 85f, 55f }, new[] { 65f, 85f, 55f } }, // Grip
        new[] { new[] { 20f, 30f, 30f }, new[] { 35f, 50f, 35f }, new[] { 30f, 40f, 30f }, new[] { 35f, 45f, 30f }, new[] { 40f, 50f, 30f } }, // Pinch
        new[] { new[] { 5f, 5f, 5f },    new[] { 5f, 5f, 5f },    new[] { 5f, 5f, 5f },    new[] { 5f, 5f, 5f },    new[] { 5f, 5f, 5f } },    // Flat
    };

    private enum Goal { None, Contact, Fixed }

    /// <summary>값 하나를 정해진 시간에 SmoothStep으로 옮긴다 — 숙임이 마커 시간을 따르게(등속이면 시작·끝이 툭 끊긴다).</summary>
    private struct Tween
    {
        public float value, from, to, t, duration;

        public void Set(float goal, float time)
        {
            if (Mathf.Approximately(goal, to) && t < 1f) return;   // 같은 목표로 가는 중이면 다시 시작하지 않는다
            from = value; to = goal; t = 0f; duration = Mathf.Max(0.01f, time);
        }

        public void Tick(float dt)
        {
            if (t >= 1f) { value = to; return; }
            t = Mathf.Min(1f, t + dt / duration);
            value = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
        }
    }

    private class Hand
    {
        public TwoBoneIKConstraint ik;
        public TwoBoneIKConstraint[] fingerIK;
        public Transform target, bone;
        public Quaternion frame;               // 손 뼈 로컬에서 (forward = 손가락, up = 손등)
        public Vector3 palmLocal;              // 손바닥 가운데(손 뼈 로컬)
        public Vector3 backLocal;              // 손등 방향(손 뼈 로컬)
        public Transform[][] fingers;          // [5][3]
        public Vector3[][] fingerAxes;         // 마디 로컬 굽힘 축

        public float weight, weightGoal, grip, gripGoal;
        public float weightDuration = 0.3f;    // 팔 무게가 목표까지 가는 시간 — 뻗기는 마커 시간, 놓기는 blendDuration

        public Goal goal;
        public HandContact contact;            // 닿는 자리(뻗기 · 쥔 동안)
        public Vector3 fromPos, toPos;
        public Quaternion fromRot, toRot;
        public float t = 1f, duration = 1f;

        public IGrabbable reached, held;
        public IGrabbable gripItem;            // 손가락이 닫혀 있는 동안의 물체(놓은 뒤 펴지는 동안에도 각도표를 쓴다)
        public bool owner, putDownOnArrive;
        public Vector3 lastPos, velocity;
    }

    private Animator animator;
    private Hand left, right;
    private float[] lookBase;
    private float leanBase = 1f;
    private float lookWeight, lookGoal;
    private Tween lean = new Tween { t = 1f };
    private Transform lookFocus;
    private Vector3 lookVelocity;
    private Transform spine;

    void Awake()
    {
        animator = GetComponent<Animator>();
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        left = MakeHand(HandSide.Left, leftArm, leftFingers, leftTarget);
        right = MakeHand(HandSide.Right, rightArm, rightFingers, rightTarget);

        lookBase = new float[lookConstraints.Length];
        for (int i = 0; i < lookConstraints.Length; i++) lookBase[i] = lookConstraints[i].weight;
        if (leanConstraint != null) leanBase = leanConstraint.weight;
        lookFocus = restLook;
        if (restLook != null) lookTarget.position = restLook.position;
        Apply();
    }

    private Hand MakeHand(HandSide side, TwoBoneIKConstraint ik, TwoBoneIKConstraint[] fingerIK, Transform target)
    {
        bool l = side == HandSide.Left;
        Transform bone = animator.GetBoneTransform(l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var h = new Hand { ik = ik, fingerIK = fingerIK, target = target, bone = bone };
        if (bone == null) return h;

        // 손 축 실측 — 손가락 = 손→가운데 첫마디, 손바닥 = 왼손 finger × (검지→새끼), 오른손은 반대.
        Vector3 middle = Bone(l ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
        Vector3 finger = (middle - bone.position).normalized;
        Vector3 across = (Bone(l ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal).position
                        - Bone(l ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal).position).normalized;
        Vector3 palm = (l ? Vector3.Cross(finger, across) : Vector3.Cross(across, finger)).normalized;
        h.frame = Quaternion.LookRotation(bone.InverseTransformDirection(finger), bone.InverseTransformDirection(-palm));
        h.backLocal = bone.InverseTransformDirection(-palm);
        h.palmLocal = bone.InverseTransformPoint(Vector3.Lerp(bone.position, middle, 0.6f));

        int first = (int)(l ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
        h.fingers = new Transform[5][];
        h.fingerAxes = new Vector3[5][];
        for (int f = 0; f < 5; f++)
        {
            h.fingers[f] = new Transform[3];
            h.fingerAxes[f] = new Vector3[3];
            for (int j = 0; j < 3; j++) h.fingers[f][j] = animator.GetBoneTransform((HumanBodyBones)(first + f * 3 + j));
            if (h.fingers[f][0] == null || h.fingers[f][1] == null) continue;
            Vector3 dir = (h.fingers[f][1].position - h.fingers[f][0].position).normalized;
            Vector3 axis = Vector3.Cross(dir, palm).normalized;   // 이 축으로 + 회전 = 손가락이 손바닥 쪽으로
            for (int j = 0; j < 3; j++)
                if (h.fingers[f][j] != null) h.fingerAxes[f][j] = h.fingers[f][j].InverseTransformDirection(axis);
        }
        h.lastPos = bone.position;
        return h;
    }

    private Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
    private Hand Of(HandSide side) => side == HandSide.Left ? left : right;
    private Hand Other(Hand h) => h == left ? right : left;

    // ---------- 동작 ----------

    public void Reach(HandSide side, IGrabbable item, float duration, float lean)
    {
        Hand h = Of(side);
        if (item == null || !item.TryGetContact(side, out HandContact contact))
        {
            Debug.LogWarning($"[HandGrabRig] {side} 손 접촉점이 없는 물체입니다: {item}", this);
            return;
        }
        h.reached = item;
        h.contact = contact;
        StartMove(h, Goal.Contact, default, default, duration);
        h.weightGoal = 1f;
        h.weightDuration = duration;
        this.lean.Set(lean, duration);
    }

    public void Grab(HandSide side)
    {
        Hand h = Of(side);
        IGrabbable item = h.reached;
        if (item == null) return;
        item.OnGrabbed();

        Hand other = Other(h);
        if (other.held == item && other.owner)
        {
            h.owner = false;   // 두 번째 손 — 물체 위 자기 자리를 계속 따라간다
        }
        else
        {
            item.AttachRoot.SetParent(h.bone, true);
            h.owner = true;
            // 주인 손은 목표를 지금 자리에 고정한다 — 손에 붙은 물체의 자리를 따라가면 IK 오차만큼 계속 끌려간다.
            h.goal = Goal.Fixed;
            h.toPos = h.target.position; h.toRot = h.target.rotation; h.t = 1f;
        }
        h.held = item;
        h.gripItem = item;
        h.gripGoal = 1f;
    }

    /// <summary>쥔 물체(의 <see cref="IGrabbable.Reference"/>)가 <paramref name="destination"/> 자세로 오게 주인 손을 옮긴다.</summary>
    public void MoveTo(HandSide side, Transform destination, float duration, float lean)
    {
        if (destination == null) return;
        Hand h = OwnerOf(Of(side).held) ?? Of(side);
        if (h.held == null) return;
        CarryTo(h, destination.position, destination.rotation, duration);
        this.lean.Set(lean, duration);
    }

    public void Release(HandSide side, HandRelease mode, Transform destination, float duration)
    {
        Hand h = Of(side);
        IGrabbable item = h.held;
        if (item == null || mode == HandRelease.Keep)
        {
            LetGo(h, keepGrip: item != null && mode == HandRelease.Keep);
            return;
        }

        Hand owner = OwnerOf(item) ?? h;
        switch (mode)
        {
            case HandRelease.PutDown:
                if (destination != null) { CarryTo(owner, destination.position, destination.rotation, duration); owner.putDownOnArrive = true; }
                else PutDownNow(item);
                break;
            case HandRelease.Drop:
                item.Drop(owner.velocity, transform.position.y);
                ReleaseAll(item);
                break;
            case HandRelease.Hide:
                item.PutBack();
                item.AttachRoot.gameObject.SetActive(false);
                ReleaseAll(item);
                break;
        }
    }

    public void LookAt(Transform focus)
    {
        if (focus == null) return;
        lookFocus = focus;
        lookGoal = 1f;
    }

    public void LookAway()
    {
        lookFocus = restLook;
        lookGoal = 0f;
    }

    // ---------- Timeline ----------

    public void OnNotify(Playable origin, INotification notification, object context)
    {
        if (notification is not HandGrabMarker m) return;
        Transform target = m.target.Resolve(origin.GetGraph().GetResolver());
        switch (m.action)
        {
            case HandGrabAction.Reach: Reach(m.hand, target != null ? target.GetComponent<IGrabbable>() : null, m.duration, m.lean); break;
            case HandGrabAction.Grab: Grab(m.hand); break;
            case HandGrabAction.MoveTo: MoveTo(m.hand, target, m.duration, m.lean); break;
            case HandGrabAction.Release: Release(m.hand, m.release, target, m.duration); break;
            case HandGrabAction.LookAt: LookAt(target); break;
            case HandGrabAction.LookAway: LookAway(); break;
        }
    }

    // ---------- 내부 ----------

    private Hand OwnerOf(IGrabbable item)
    {
        if (item == null) return null;
        if (left.held == item && left.owner) return left;
        if (right.held == item && right.owner) return right;
        return null;
    }

    private void CarryTo(Hand h, Vector3 destPos, Quaternion destRot, float duration)
    {
        // 손 목표 = 목적지 자세 × (물체 기준 손 자세) — 지금 실제 손 뼈로 잰다.
        Transform reference = h.held.Reference;
        Quaternion inv = Quaternion.Inverse(reference.rotation);
        Vector3 relPos = inv * (h.bone.position - reference.position);
        Quaternion relRot = inv * h.bone.rotation;
        StartMove(h, Goal.Fixed, destPos + destRot * relPos, destRot * relRot, duration);
    }

    private void StartMove(Hand h, Goal goal, Vector3 toPos, Quaternion toRot, float duration)
    {
        // 무게가 0이면 손 뼈 자리에서, 아니면 지금 목표에서 출발한다(튐 방지).
        bool fromBone = h.weight <= 0.001f;
        h.fromPos = fromBone ? h.bone.position : h.target.position;
        h.fromRot = fromBone ? h.bone.rotation : h.target.rotation;
        h.goal = goal; h.toPos = toPos; h.toRot = toRot;
        h.t = 0f; h.duration = Mathf.Max(0.01f, duration);
        h.putDownOnArrive = false;
    }

    /// <summary>손바닥 자리 → 손목(손 뼈) 목표: 손바닥 가운데가 그 자리에 오게 역산한다.</summary>
    private static void WristFromPalm(Hand h, Transform palm, out Vector3 pos, out Quaternion rot)
    {
        rot = palm.rotation * Quaternion.Inverse(h.frame);
        pos = palm.position - rot * h.palmLocal;
    }

    private void GoalPose(Hand h, out Vector3 pos, out Quaternion rot)
    {
        if (h.goal == Goal.Contact && h.contact != null && h.contact.palm != null)
        {
            WristFromPalm(h, h.contact.palm, out pos, out rot);
            return;
        }
        pos = h.toPos; rot = h.toRot;
    }

    private void PutDownNow(IGrabbable item)
    {
        item.PutBack();
        ReleaseAll(item);
    }

    private void ReleaseAll(IGrabbable item)
    {
        if (left.held == item) LetGo(left, false);
        if (right.held == item) LetGo(right, false);
    }

    private void LetGo(Hand h, bool keepGrip)
    {
        h.weightGoal = 0f;
        h.weightDuration = blendDuration;
        if (!keepGrip) { h.gripGoal = 0f; h.held = null; h.owner = false; }
        h.reached = null;
        h.putDownOnArrive = false;
        if (left.weightGoal <= 0f && right.weightGoal <= 0f) { lean.Set(0f, blendDuration); LookAway(); }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        TickHand(left, dt);
        TickHand(right, dt);

        float step = dt / blendDuration;
        lookWeight = Mathf.MoveTowards(lookWeight, lookGoal, step);
        lean.Tick(dt);

        if (lookFocus != null)
            lookTarget.position = Vector3.SmoothDamp(lookTarget.position, lookFocus.position, ref lookVelocity, lookSmoothTime);

        UpdateLeanTarget();
        Apply();
    }

    private void TickHand(Hand h, float dt)
    {
        if (h.ik == null) return;

        // 쥔 물체가 밖에서 꺼지면 원래 부모로 돌려놓고 놓는다(시퀀스 SetActive 등 — 다시 켜면 손이 아니라 제자리에 있게, QA BUG-01).
        if (h.held != null && !h.held.AttachRoot.gameObject.activeInHierarchy)
        {
            if (h.owner) h.held.PutBack();
            ReleaseAll(h.held);
        }

        if (h.goal != Goal.None)
        {
            if (h.t < 1f) h.t = Mathf.Min(1f, h.t + dt / h.duration);
            GoalPose(h, out Vector3 gp, out Quaternion gr);
            float s = Mathf.SmoothStep(0f, 1f, h.t);
            h.target.SetPositionAndRotation(Vector3.Lerp(h.fromPos, gp, s), Quaternion.Slerp(h.fromRot, gr, s));
            if (h.t >= 1f && h.putDownOnArrive && h.held != null) PutDownNow(h.held);
        }

        h.weight = Mathf.MoveTowards(h.weight, h.weightGoal, dt / Mathf.Max(0.01f, h.weightDuration));
        h.grip = Mathf.MoveTowards(h.grip, h.gripGoal, dt / gripDuration);
        if (h.grip <= 0f && h.gripGoal <= 0f) h.gripItem = null;
        if (h.weight <= 0f && h.weightGoal <= 0f) { h.goal = Goal.None; if (h.held == null) h.contact = null; }

        TickFingers(h);
    }

    /// <summary>접촉점이 있는 손가락 — IK 목표를 그 자리로, 힌트(가운데 마디가 불룩할 쪽)를 손등 쪽으로.</summary>
    private void TickFingers(Hand h)
    {
        if (h.fingerIK == null || h.bone == null) return;
        Vector3 back = h.bone.rotation * h.backLocal;
        for (int f = 0; f < h.fingerIK.Length && f < 5; f++)
        {
            TwoBoneIKConstraint ik = h.fingerIK[f];
            if (ik == null) continue;
            Transform spot = h.contact?.Finger(f);
            if (spot == null || h.fingers[f][1] == null) { ik.weight = 0f; continue; }
            ik.data.target.position = spot.position;
            ik.data.hint.position = h.fingers[f][1].position + back * 0.03f;
            ik.weight = h.grip * h.weight;
        }
    }

    private void UpdateLeanTarget()
    {
        if (leanTarget == null || spine == null) return;
        // 숙이는 방향 = 뻗는 손 목표의 수평 방향(양손이면 평균).
        Vector3 sum = Vector3.zero; float n = 0f;
        if (left.weightGoal > 0f) { sum += left.target.position; n++; }
        if (right.weightGoal > 0f) { sum += right.target.position; n++; }
        Vector3 dir = n > 0f ? Vector3.ProjectOnPlane(sum / n - spine.position, Vector3.up) : transform.forward;
        if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
        float tilt = maxLeanDegrees * Mathf.Deg2Rad;
        leanTarget.position = spine.position + (Vector3.up * Mathf.Cos(tilt) + dir.normalized * Mathf.Sin(tilt)) * 0.6f;
    }

    private void Apply()
    {
        float lookScale = Mathf.Lerp(1f, lookScaleWhileLeaning, lean.value);
        for (int i = 0; i < lookConstraints.Length; i++) lookConstraints[i].weight = lookBase[i] * lookWeight * lookScale;
        if (leanConstraint != null) leanConstraint.weight = leanBase * lean.value;
        if (left.ik != null) left.ik.weight = left.weight;
        if (right.ik != null) right.ik.weight = right.weight;
    }

    void LateUpdate()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        CurlFingers(left, dt);
        CurlFingers(right, dt);
    }

    /// <summary>접촉점이 없는 손가락만 쥐기 포즈 각도로 굽힌다 — Animator가 매 프레임 손가락을 다시 쓰므로 그 위에 더한다.</summary>
    private static void CurlFingers(Hand h, float dt)
    {
        if (h.bone == null) return;
        h.velocity = (h.bone.position - h.lastPos) / dt;
        h.lastPos = h.bone.position;

        IGrabbable item = h.gripItem;
        float w = h.grip * (item != null ? item.GripAmount : 1f);
        if (w <= 0f || h.fingers == null || item == null) return;
        float[][] angles = GripAngles[(int)item.Grip];
        for (int f = 0; f < 5; f++)
        {
            if (h.contact?.Finger(f) != null) continue;   // IK가 맡는다
            for (int j = 0; j < 3; j++)
            {
                Transform b = h.fingers[f][j];
                if (b == null) continue;
                b.localRotation *= Quaternion.AngleAxis(angles[f][j] * w, h.fingerAxes[f][j]);
            }
        }
    }
}
