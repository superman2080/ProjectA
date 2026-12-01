using UnityEngine;

/// <summary>
/// 주저앉은 배우의 두 손을 대상 쪽으로 뻗는다 — 튜토리얼 오노 구걸(docs/StoryRevenge/TutorialStory T3 연출).
/// 앉은 자세 클립 위에 손 IK만 얹는다. 손은 어깨에서 대상 방향으로 <see cref="reach"/>만큼 나간 자리이고,
/// 두 손이 겹치지 않게 좌우로 <see cref="spread"/>만큼 벌린다. 시선도 대상으로 돌린다.
///
/// <para>⚠ Animator 레이어에 IK Pass가 켜져 있어야 <c>OnAnimatorIK</c>가 불린다(전용 컨트롤러 `OnoPlea`).
/// 전투 적(<c>EnemyView</c>가 Animator 주인)에는 붙이지 않는다 — 대화 전용 배우에만.</para>
/// </summary>
[RequireComponent(typeof(Animator))]
public class PleaHandIK : MonoBehaviour
{
    [Tooltip("손을 뻗을 대상(키라 대역의 가슴 높이 등).")]
    [SerializeField] private Transform target;
    [Range(0f, 1f)] [SerializeField] private float handWeight = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float lookWeight = 0.8f;
    [Tooltip("어깨에서 손까지(미터). 팔 길이보다 조금 짧게 둬야 팔꿈치가 살짝 굽는다.")]
    [SerializeField] private float reach = 0.5f;
    [Tooltip("두 손 사이 반폭(미터).")]
    [SerializeField] private float spread = 0.12f;
    [Tooltip("손바닥이 대상 쪽을 보도록 손목을 돌린다.")]
    [SerializeField] private bool palmsToTarget = true;

    private Animator animator;

    void Awake() => animator = GetComponent<Animator>();

    void OnAnimatorIK(int layerIndex)
    {
        if (target == null || animator == null) return;

        Vector3 aim = target.position;
        animator.SetLookAtWeight(lookWeight, 0.2f, 0.9f, 1f, 0.6f);
        animator.SetLookAtPosition(aim);

        Reach(AvatarIKGoal.LeftHand, HumanBodyBones.LeftUpperArm, aim, -1f);
        Reach(AvatarIKGoal.RightHand, HumanBodyBones.RightUpperArm, aim, 1f);
    }

    private void Reach(AvatarIKGoal goal, HumanBodyBones shoulderBone, Vector3 aim, float side)
    {
        Transform shoulder = animator.GetBoneTransform(shoulderBone);
        if (shoulder == null) return;

        Vector3 dir = (aim - shoulder.position).normalized;
        Vector3 lateral = Vector3.Cross(Vector3.up, dir).normalized; // 대상 쪽에서 본 오른쪽
        Vector3 hand = shoulder.position + dir * reach + lateral * (side * spread);

        animator.SetIKPositionWeight(goal, handWeight);
        animator.SetIKPosition(goal, hand);

        if (!palmsToTarget) return;
        animator.SetIKRotationWeight(goal, handWeight * 0.7f);
        animator.SetIKRotation(goal, Quaternion.LookRotation(dir, Vector3.up));
    }
}
