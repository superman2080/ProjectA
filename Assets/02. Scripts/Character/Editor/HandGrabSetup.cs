using UnityEditor;
using UnityEngine;
using UnityEngine.Animations.Rigging;

/// <summary>
/// 선택한 Humanoid 대역에 손 집기 리그를 만든다(docs/HandGrab) — <c>RigBuilder</c> · <c>Rig_HandGrab</c>
/// (시선 Aim 셋 · 허리 숙임 Aim · 양팔 Two Bone IK) · 목표 · 힌트 · <see cref="HandGrabRig"/> 배선. 다시 누르면 다시 만든다.
///
/// <para>Aim 축은 뼈의 <b>지금 자세</b>에서 고른다(이 VRM은 뼈마다 앞 축이 다르다) — 대역이 서 있는 자세에서 누른다.
/// 힌트는 몸 바깥 · 약간 앞(팔이 몸 안으로 접히지 않게, docs/TutorialScenario K-5).</para>
/// </summary>
public static class HandGrabSetup
{
    private const string RigName = "Rig_HandGrab";
    private const string TargetsName = "HandGrabTargets";

    [MenuItem("Tools/Hand Grab/Setup Rig On Selected")]
    private static void SetupSelected()
    {
        var go = Selection.activeGameObject;
        var animator = go != null ? go.GetComponent<Animator>() : null;
        if (animator == null || !animator.isHuman)
        {
            EditorUtility.DisplayDialog("Hand Grab", "Humanoid Animator가 붙은 오브젝트를 선택하세요.", "OK");
            return;
        }
        Setup(animator);
    }

    public static HandGrabRig Setup(Animator animator)
    {
        Transform root = animator.transform;
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Setup Hand Grab Rig");
        foreach (string n in new[] { RigName, TargetsName })
        {
            Transform old = root.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }

        Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
        float scale = B(HumanBodyBones.Head).position.y - root.position.y > 0.1f
            ? (B(HumanBodyBones.Head).position.y - root.position.y) / 1.45f : 1f;   // 키라(머리 1.45m) 기준 비율
        Vector3 Local(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z) * scale);

        Transform targets = Make(TargetsName, root);
        Transform lookTarget = Make("LookTarget", targets); lookTarget.position = Local(0f, 1.45f, 1f);
        Transform restLook = Make("RestLook", targets); restLook.position = Local(0f, 1.45f, 1f);
        Transform leanTarget = Make("LeanTarget", targets);
        Transform leftTarget = Make("LeftTarget", targets);
        leftTarget.SetPositionAndRotation(B(HumanBodyBones.LeftHand).position, B(HumanBodyBones.LeftHand).rotation);
        Transform rightTarget = Make("RightTarget", targets);
        rightTarget.SetPositionAndRotation(B(HumanBodyBones.RightHand).position, B(HumanBodyBones.RightHand).rotation);
        Transform leftHint = Make("LeftHint", targets); leftHint.position = Local(-0.45f, 1.0f, 0.15f);
        Transform rightHint = Make("RightHint", targets); rightHint.position = Local(0.45f, 1.0f, 0.15f);

        Transform rigRoot = Make(RigName, root);
        var rig = rigRoot.gameObject.AddComponent<Rig>();
        Vector3 fwd = root.forward, up = Vector3.up;
        Transform spine = B(HumanBodyBones.Spine);
        leanTarget.position = spine.position + up * 0.6f;

        MultiAimConstraint lean = Aim(rigRoot, "Lean", spine, leanTarget, up, fwd, 1f, 60f);
        Transform chest = B(HumanBodyBones.UpperChest) != null ? B(HumanBodyBones.UpperChest) : B(HumanBodyBones.Chest);
        var looks = new[]
        {
            Aim(rigRoot, "LookChest", chest, lookTarget, fwd, up, 0.15f, 60f),
            Aim(rigRoot, "LookNeck", B(HumanBodyBones.Neck), lookTarget, fwd, up, 0.35f, 70f),
            Aim(rigRoot, "LookHead", B(HumanBodyBones.Head), lookTarget, fwd, up, 0.6f, 80f),
        };
        TwoBoneIKConstraint armL = Arm(rigRoot, "ArmL", B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.LeftLowerArm), B(HumanBodyBones.LeftHand), leftTarget, leftHint);
        TwoBoneIKConstraint armR = Arm(rigRoot, "ArmR", B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.RightHand), rightTarget, rightHint);

        // 손가락 IK — 팔 IK보다 뒤(같은 Rig 안 순서대로 평가된다)
        TwoBoneIKConstraint[] fingersL = Fingers(animator, rigRoot, targets, HandSide.Left);
        TwoBoneIKConstraint[] fingersR = Fingers(animator, rigRoot, targets, HandSide.Right);

        var builder = root.GetComponent<RigBuilder>();
        if (builder == null) builder = Undo.AddComponent<RigBuilder>(root.gameObject);
        builder.layers.RemoveAll(l => l.rig == null || l.rig == rig);
        builder.layers.Add(new RigLayer(rig, true));

        var grab = root.GetComponent<HandGrabRig>();
        if (grab == null) grab = Undo.AddComponent<HandGrabRig>(root.gameObject);
        var so = new SerializedObject(grab);
        var lc = so.FindProperty("lookConstraints");
        lc.arraySize = looks.Length;
        for (int i = 0; i < looks.Length; i++) lc.GetArrayElementAtIndex(i).objectReferenceValue = looks[i];
        so.FindProperty("leanConstraint").objectReferenceValue = lean;
        so.FindProperty("leftArm").objectReferenceValue = armL;
        so.FindProperty("rightArm").objectReferenceValue = armR;
        so.FindProperty("lookTarget").objectReferenceValue = lookTarget;
        so.FindProperty("restLook").objectReferenceValue = restLook;
        so.FindProperty("leanTarget").objectReferenceValue = leanTarget;
        so.FindProperty("leftTarget").objectReferenceValue = leftTarget;
        so.FindProperty("rightTarget").objectReferenceValue = rightTarget;
        SetArray(so.FindProperty("leftFingers"), fingersL);
        SetArray(so.FindProperty("rightFingers"), fingersR);
        so.ApplyModifiedProperties();

        // VRM 눈동자도 같은 대상을 본다(대상 오브젝트를 다시 만들었으니 다시 잇는다).
        var vrm = root.GetComponent<UniVRM10.Vrm10Instance>();
        if (vrm != null)
        {
            Undo.RecordObject(vrm, "Setup Hand Grab Rig");
            vrm.LookAtTargetType = UniVRM10.VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            vrm.LookAtTarget = lookTarget;
        }

        EditorUtility.SetDirty(root.gameObject);
        return grab;
    }

    private static Transform Make(string name, Transform parent)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Setup Hand Grab Rig");
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static MultiAimConstraint Aim(Transform rigRoot, string name, Transform bone, Transform source,
                                          Vector3 aimDir, Vector3 upDir, float weight, float limit)
    {
        var a = Make(name, rigRoot).gameObject.AddComponent<MultiAimConstraint>();
        a.data.constrainedObject = bone;
        var sources = new WeightedTransformArray(0);
        sources.Add(new WeightedTransform(source, 1f));
        a.data.sourceObjects = sources;
        a.data.aimAxis = BestAxis(bone, aimDir);
        a.data.upAxis = BestAxis(bone, upDir);
        a.data.worldUpType = MultiAimConstraintData.WorldUpType.None;
        a.data.constrainedXAxis = a.data.constrainedYAxis = a.data.constrainedZAxis = true;
        a.data.limits = new Vector2(-limit, limit);
        a.weight = weight;
        return a;
    }

    private static TwoBoneIKConstraint Arm(Transform rigRoot, string name, Transform upper, Transform lower, Transform hand,
                                           Transform target, Transform hint)
    {
        var ik = Make(name, rigRoot).gameObject.AddComponent<TwoBoneIKConstraint>();
        ik.data.root = upper; ik.data.mid = lower; ik.data.tip = hand;
        ik.data.target = target; ik.data.hint = hint;
        ik.data.targetPositionWeight = 1f;
        // 손 회전은 끝까지 맞춘다 — 0.7이면 쥔 물체가 MoveTo 자세에서 수 cm · 수십 ° 어긋난다(QA BUG-04).
        // (옛 0.7은 손 축을 가정해 손목이 비틀리던 때의 완화책 — 지금은 손가락 뼈로 실측한다.)
        ik.data.targetRotationWeight = 1f;
        ik.data.hintWeight = 1f;
        ik.weight = 0f;
        return ik;
    }

    private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

    /// <summary>손가락 다섯의 Two Bone IK(첫마디 → 가운데 → 끝마디). 무게 0 — <see cref="HandGrabRig"/>가 접촉점이 있을 때만 올린다.</summary>
    private static TwoBoneIKConstraint[] Fingers(Animator animator, Transform rigRoot, Transform targets, HandSide side)
    {
        bool l = side == HandSide.Left;
        int first = (int)(l ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
        string prefix = l ? "L" : "R";
        Transform group = Make((l ? "Left" : "Right") + "Fingers", targets);
        var result = new TwoBoneIKConstraint[5];
        for (int f = 0; f < 5; f++)
        {
            Transform a = animator.GetBoneTransform((HumanBodyBones)(first + f * 3));
            Transform b = animator.GetBoneTransform((HumanBodyBones)(first + f * 3 + 1));
            Transform c = animator.GetBoneTransform((HumanBodyBones)(first + f * 3 + 2));
            if (a == null || b == null || c == null) continue;
            Transform target = Make(FingerNames[f], group); target.position = c.position;
            Transform hint = Make(FingerNames[f] + "Hint", group); hint.position = b.position;
            var ik = Make("Finger" + prefix + FingerNames[f], rigRoot).gameObject.AddComponent<TwoBoneIKConstraint>();
            ik.data.root = a; ik.data.mid = b; ik.data.tip = c;
            ik.data.target = target; ik.data.hint = hint;
            ik.data.targetPositionWeight = 1f;
            ik.data.targetRotationWeight = 0f;   // 끝마디는 자리만 — 방향은 사슬이 정한다
            ik.data.hintWeight = 1f;
            ik.weight = 0f;
            result[f] = ik;
        }
        return result;
    }

    private static void SetArray(SerializedProperty prop, Object[] values)
    {
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    /// <summary>뼈 로컬 축 중 <paramref name="world"/> 방향에 가장 가까운 것.</summary>
    private static MultiAimConstraintData.Axis BestAxis(Transform bone, Vector3 world)
    {
        Vector3 l = bone.InverseTransformDirection(world).normalized;
        float ax = Mathf.Abs(l.x), ay = Mathf.Abs(l.y), az = Mathf.Abs(l.z);
        if (ax >= ay && ax >= az) return l.x > 0f ? MultiAimConstraintData.Axis.X : MultiAimConstraintData.Axis.X_NEG;
        if (ay >= az) return l.y > 0f ? MultiAimConstraintData.Axis.Y : MultiAimConstraintData.Axis.Y_NEG;
        return l.z > 0f ? MultiAimConstraintData.Axis.Z : MultiAimConstraintData.Axis.Z_NEG;
    }
}
