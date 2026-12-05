using UnityEngine;

/// <summary>
/// 주저앉은 배우가 한 손을 대상 쪽으로 뻗고, 다른 손은 뒤 바닥을 짚어 몸을 받친다 — 튜토리얼 오노 구걸(docs/StoryRevenge/TutorialStory T3 연출).
/// 앉은 자세 클립 위에 손 IK만 얹는다. 뻗는 손은 어깨에서 (대상 + <see cref="targetOffset"/>) 방향으로 <see cref="reach"/>만큼 나간 자리다.
/// 대상을 가슴이 아니라 허리 높이쯤으로 낮춰 두면 상체가 위로 끌려 올라가지 않는다. 시선은 대상(얼굴)으로 돌린다.
///
/// <para>⚠ Animator 레이어에 IK Pass가 켜져 있어야 <c>OnAnimatorIK</c>가 불린다(전용 컨트롤러 `OnoPlea`).
/// 전투 적(<c>EnemyView</c>가 Animator 주인)에는 붙이지 않는다 — 대화 전용 배우에만.</para>
/// </summary>
[RequireComponent(typeof(Animator))]
public class PleaHandIK : MonoBehaviour
{
    [Tooltip("손을 뻗을 대상(키라 대역의 가슴 등). 시선도 이것을 본다.")]
    [SerializeField] private Transform target;
    [Tooltip("뻗는 손의 목표를 대상에서 이만큼 옮긴다(월드, m). 아래로 내리면 상체가 덜 들린다.")]
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, -0.45f, 0f);
    [Range(0f, 1f)] [SerializeField] private float handWeight = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float lookWeight = 0.8f;
    [Tooltip("어깨에서 뻗는 손까지(미터). 팔 길이보다 조금 짧게 둬야 팔꿈치가 살짝 굽는다.")]
    [SerializeField] private float reach = 0.45f;
    [Tooltip("켜면 오른손을 뻗고 왼손이 바닥을 짚는다. 끄면 반대.")]
    [SerializeField] private bool reachWithRight = true;
    [Tooltip("받치는 손의 바닥 자리(배우 기준 로컬: x = 바깥쪽, z = 뒤쪽, m).")]
    [SerializeField] private Vector2 supportOffset = new Vector2(0.32f, 0.22f);
    [Range(0f, 1f)] [SerializeField] private float supportWeight = 0.9f;

    [Header("살아 있음 — 가만히 앉아 있는 것처럼 안 보이게")]
    [Tooltip("겁에 질린 가쁜 숨(회/초).")]
    [SerializeField] private float breathRate = 0.8f;
    [Tooltip("숨 쉴 때 가슴이 앞뒤로 기우는 각(도).")]
    [SerializeField] private float breathAngle = 3f;
    [Tooltip("몸 · 머리 떨림 각(도).")]
    [SerializeField] private float trembleAngle = 1.2f;
    [Tooltip("떨림 빠르기(Perlin 노이즈 진행 속도).")]
    [SerializeField] private float trembleSpeed = 9f;
    [Tooltip("뻗은 손이 떨리는 폭(m).")]
    [SerializeField] private float handTremble = 0.015f;

    private Animator animator;
    private float seed;

    void Awake()
    {
        animator = GetComponent<Animator>();
        seed = Random.value * 100f;
    }

    // 클립이 매 프레임 자세를 새로 쓰므로 그 위에 더해도 누적되지 않는다.
    void LateUpdate()
    {
        if (animator == null) return;
        float t = Time.time;
        Vector3 right = transform.right;

        float breath = Mathf.Sin(t * breathRate * Mathf.PI * 2f) * breathAngle;
        Rotate(HumanBodyBones.Chest, right, breath * 0.6f + Noise(t, 0f) * trembleAngle);
        Rotate(HumanBodyBones.UpperChest, right, breath * 0.4f);
        Rotate(HumanBodyBones.Head, right, -breath * 0.3f + Noise(t, 1f) * trembleAngle);
        Rotate(HumanBodyBones.Head, transform.up, Noise(t, 2f) * trembleAngle);
    }

    private void Rotate(HumanBodyBones bone, Vector3 axis, float degrees)
    {
        Transform b = animator.GetBoneTransform(bone);
        if (b != null) b.rotation = Quaternion.AngleAxis(degrees, axis) * b.rotation;
    }

    private float Noise(float t, float channel) => Mathf.PerlinNoise(seed + channel * 17f, t * trembleSpeed) * 2f - 1f;

    void OnAnimatorIK(int layerIndex)
    {
        if (target == null || animator == null) return;

        animator.SetLookAtWeight(lookWeight, 0.15f, 0.9f, 1f, 0.6f);
        animator.SetLookAtPosition(target.position);

        AvatarIKGoal reachGoal = reachWithRight ? AvatarIKGoal.RightHand : AvatarIKGoal.LeftHand;
        AvatarIKGoal supportGoal = reachWithRight ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
        Transform shoulder = animator.GetBoneTransform(reachWithRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        Transform supportShoulder = animator.GetBoneTransform(reachWithRight ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        if (shoulder == null || supportShoulder == null) return;

        // 뻗는 손: 어깨에서 (낮춘) 대상 쪽으로
        Vector3 aim = target.position + targetOffset;
        Vector3 dir = (aim - shoulder.position).normalized;
        animator.SetIKPositionWeight(reachGoal, handWeight);
        Vector3 shake = new Vector3(Noise(Time.time, 3f), Noise(Time.time, 4f), Noise(Time.time, 5f)) * handTremble;
        animator.SetIKPosition(reachGoal, shoulder.position + dir * reach + shake);
        animator.SetIKRotationWeight(reachGoal, handWeight * 0.7f);
        animator.SetIKRotation(reachGoal, Quaternion.LookRotation(dir, Vector3.up));

        // 받치는 손: 그쪽 어깨 바깥 · 뒤 바닥
        Vector3 side = (supportShoulder.position - shoulder.position);
        side.y = 0f; side.Normalize();
        Vector3 back = -transform.forward;
        Vector3 ground = supportShoulder.position + side * supportOffset.x + back * supportOffset.y;
        ground.y = transform.position.y + 0.03f;
        animator.SetIKPositionWeight(supportGoal, supportWeight);
        animator.SetIKPosition(supportGoal, ground);
        animator.SetIKRotationWeight(supportGoal, supportWeight * 0.8f);
        animator.SetIKRotation(supportGoal, Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(90f, 0f, 0f));
    }
}
