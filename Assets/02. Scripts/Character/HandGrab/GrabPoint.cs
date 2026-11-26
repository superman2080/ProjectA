using UnityEngine;

/// <summary>
/// <see cref="IGrabbable"/>의 기본 구현(docs/HandGrab) — 손마다 접촉점(<see cref="HandContact"/>)과 쥐기 포즈를 든다.
/// 이 Transform이 <c>MoveTo</c> · <c>PutDown</c>의 기준 자세다.
///
/// <para>떨어뜨리기(<see cref="Drop"/>)는 물리 없이 닫힌 식이다(<c>WeaponDrop</c>과 같은 식, 눕히기는 없다).</para>
/// </summary>
public class GrabPoint : MonoBehaviour, IGrabbable
{
    [SerializeField] private HandContact left = new();
    [SerializeField] private HandContact right = new();

    [Tooltip("접촉점이 없는 손가락의 굽힘 각도표.")]
    [SerializeField] private GripPose grip = GripPose.Grip;
    [Range(0f, 1f)] [SerializeField] private float gripAmount = 1f;

    [Tooltip("손 뼈 밑으로 옮길 루트. 비면 이 오브젝트.")]
    [SerializeField] private Transform attachRoot;

    private const float Gravity = 9.81f;

    private Transform homeParent;
    private bool homeCaptured;
    private bool falling;
    private Vector3 fallStart, fallVelocity, spinAxis;
    private Quaternion fallStartRot;
    private float fallTime, spinSpeed, groundY;
    private Renderer[] renderers;

    public Transform Reference => transform;
    public Transform AttachRoot => attachRoot != null ? attachRoot : transform;
    public GripPose Grip => grip;
    public float GripAmount => gripAmount;

    public bool TryGetContact(HandSide side, out HandContact contact)
    {
        contact = side == HandSide.Left ? left : right;
        return contact != null && contact.palm != null;
    }

    public void OnGrabbed()
    {
        if (homeCaptured) return;
        homeParent = AttachRoot.parent;
        homeCaptured = true;
    }

    public void PutBack() => AttachRoot.SetParent(homeParent, true);

    public void Drop(Vector3 velocity, float floorY)
    {
        Transform root = AttachRoot;
        root.SetParent(homeParent, true);
        renderers ??= root.GetComponentsInChildren<Renderer>(true);

        fallStart = root.position;
        fallStartRot = root.rotation;
        fallVelocity = Vector3.ClampMagnitude(velocity, 4f);
        spinAxis = Random.onUnitSphere;
        spinSpeed = Random.Range(90f, 240f);
        fallTime = 0f;

        // 바닥 = 대역 발 높이. 그보다 높은 면(책상 등)에 콜라이더가 있으면 그 면 — 콜라이더 없는 바닥(주차장 데크)을
        // 뚫고 아래층까지 떨어지지 않게 발 높이 아래는 보지 않는다(자기 콜라이더 · 자기보다 위도 뺀다).
        groundY = floorY;
        foreach (RaycastHit hit in Physics.RaycastAll(root.position, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(root) || hit.point.y > root.position.y) continue;
            if (hit.point.y > groundY) groundY = hit.point.y;
        }
        falling = true;
    }

    void Update()
    {
        if (!falling) return;
        fallTime += Time.deltaTime;
        Transform root = AttachRoot;
        Vector3 p = fallStart + fallVelocity * fallTime + 0.5f * Gravity * fallTime * fallTime * Vector3.down;
        root.SetPositionAndRotation(p, Quaternion.AngleAxis(spinSpeed * fallTime, spinAxis) * fallStartRot);

        float lift = groundY - LowestPoint(root.position.y);
        if (lift >= 0f)
        {
            root.position += Vector3.up * lift;   // 렌더러 바닥이 지면에 닿게
            falling = false;
        }
    }

    private float LowestPoint(float fallback)
    {
        float min = float.MaxValue;
        foreach (var r in renderers) if (r != null && r.enabled && r.gameObject.activeInHierarchy) min = Mathf.Min(min, r.bounds.min.y);
        return min == float.MaxValue ? fallback : min;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        DrawHand(left, new Color(0.3f, 0.8f, 1f));
        DrawHand(right, new Color(1f, 0.6f, 0.2f));
    }

    private static void DrawHand(HandContact c, Color color)
    {
        if (c == null || c.palm == null) return;
        Transform palm = c.palm;
        Vector3 p = palm.position;
        Gizmos.color = color;
        Gizmos.DrawWireSphere(p, 0.012f);
        Gizmos.DrawLine(p, p + palm.forward * 0.05f);                      // 손가락 방향
        Gizmos.DrawLine(p + palm.right * 0.035f, p - palm.right * 0.035f); // 손 너비
        Gizmos.color = Color.Lerp(color, Color.white, 0.5f);
        Gizmos.DrawLine(p, p + palm.up * 0.03f);                           // 손등
        if (c.fingers == null) return;
        Gizmos.color = color;
        foreach (Transform f in c.fingers)
        {
            if (f == null) continue;
            Gizmos.DrawWireSphere(f.position, 0.006f);
            Gizmos.DrawLine(p, f.position);
        }
    }
#endif
}
