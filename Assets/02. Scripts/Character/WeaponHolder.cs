using UnityEngine;

/// <summary>
/// 칼·칼집을 어디에 둘지(docs/WeaponSheathe). 전투 자세 = 칼은 오른손 · 칼집은 허리(예전 그대로),
/// 납도 자세 = 칼은 칼집 안 · 칼집은 허리(납도 자리), 납도 중(Release) = 옛 모델 클립에서 잰 자세를 따라간다.
///
/// <para><b>Release 자세는 구운 표다</b> — 옛 프리팹(<c>Char_School_Katana_FullBody</c>)에 Release를 재생해
/// 칼집의 왼손(<c>hand.L</c>) 기준 자세와 칼의 칼집 기준 자세를 프레임마다 잰 값(<c>Tools/Weapon Sheathe/Bake</c>).
/// 왼손이 칼집을 쥔 채 미끄러지므로(실측 7cm · 30°) 고정 오프셋 하나로는 안 맞는다.</para>
///
/// <para>위치는 <c>LateUpdate</c>에서 쓴다 — 애니메이션이 뼈를 움직인 뒤라야 한다.</para>
/// </summary>
public class WeaponHolder : MonoBehaviour
{
    private enum Mode { Drawn, Release, Sheathed }

    [Header("Objects")]
    [SerializeField] private Transform blade;               // Weapon_Katana_01_Blade(바깥 노드)
    [SerializeField] private Transform sheath;              // Weapon_Katana_01_sheath(바깥 노드)

    [Header("Sockets")]
    [SerializeField] private Transform handSocket;          // hand.R/WeaponSocket_R — 전투 자세 칼
    [SerializeField] private Transform waistSocket;         // hips/WeaponSocket_Waist — 전투 자세 칼집
    [SerializeField] private Transform sheathedWaistSocket; // hips/WeaponSocket_WaistSheathed — 납도 자세 칼집
    [SerializeField] private Transform sheathedBladeSocket; // sheath/SheathedBladeSocket — 칼집 안 칼
    [SerializeField] private Transform leftHand;            // hand.L — Release 중 칼집 기준

    [Header("Release (baked)")]
    [SerializeField] private float bakeRate = 30f;
    [SerializeField] private Vector3[] sheathPosInHand;
    [SerializeField] private Quaternion[] sheathRotInHand;
    [SerializeField] private Vector3[] bladePosInHand;
    [SerializeField] private Quaternion[] bladeRotInHand;
    [SerializeField] private Vector3[] bladePosInSheath;
    [SerializeField] private Quaternion[] bladeRotInSheath;

    [Tooltip("칼이 전투 쥔 자세에서 Release의 쥔 자세로 바뀌는 시간(초). 두 쥔 자세가 약 90° 다르다 — 손이 거의 안 움직이는 초반에 천천히 돌린다.")]
    [SerializeField] private float gripBlendDuration = 0.5f;

    [Tooltip("칼이 오른손 기준 자세에서 칼집 기준 자세로 넘어가는 구간(클립 초) = 칼이 칼집으로 들어가는 구간(실측 1.0~1.23s).")]
    [SerializeField] private Vector2 insertWindow = new Vector2(1.0f, 1.23f);

    [Tooltip("칼집이 허리 ↔ 왼손 자세로 넘어가는 시간(초). Release 시작과 끝(Katana_Idle로 크로스페이드)에 쓴다.")]
    [SerializeField] private float sheathBlendDuration = 0.2f;

    [SerializeField] private Mode mode = Mode.Drawn;
    private float modeStart;
    private bool fromRelease;

    public bool IsBaked => sheathPosInHand != null && sheathPosInHand.Length > 1;

    // ⚠ SetParent를 쓰지 않는다 — Animator 계층 안에서 부모를 바꾸면 Animator가 다시 바인딩되며 스테이트가 처음으로 돌아간다
    //   (실측: Release가 0.6초에 끊기고 팔이 Idle로 돌아갔다). 칼·칼집은 원래 소켓의 자식으로 두고 월드 자세만 덮어쓴다.

    /// <summary>전투 자세 — 즉시(발도 연출 없음). 원래 소켓 자리로 되돌린다.</summary>
    public void SetDrawn()
    {
        mode = Mode.Drawn;
        ResetLocal(blade);
        ResetLocal(sheath);
    }

    /// <summary>Release 재생 시작. 칼집은 왼손을 따라가고, 칼은 클립의 쥔 자세를 따라가다 칼집에 들어간다.</summary>
    public void BeginRelease()
    {
        if (!IsBaked || leftHand == null) return;
        mode = Mode.Release;
        modeStart = Time.time;
    }

    /// <summary>납도 자세. 칼은 칼집 안, 칼집은 납도 자리(Release에서 오면 블렌드).</summary>
    public void SetSheathed()
    {
        fromRelease = mode == Mode.Release && IsBaked;
        mode = Mode.Sheathed;
        modeStart = Time.time;
    }

    private void LateUpdate()
    {
        if (blade == null || sheath == null || mode == Mode.Drawn) return;

        float t = Time.time - modeStart;
        float w = sheathBlendDuration > 0f ? Mathf.Clamp01(t / sheathBlendDuration) : 1f;

        if (mode == Mode.Sheathed)
        {
            Vector3 pos = sheathedWaistSocket.position;
            Quaternion rot = sheathedWaistSocket.rotation;
            if (fromRelease && w < 1f)
            {
                Sample(sheathPosInHand, sheathRotInHand, float.MaxValue, out var sp, out var sr);
                pos = Vector3.Lerp(leftHand.TransformPoint(sp), pos, w);
                rot = Quaternion.Slerp(leftHand.rotation * sr, rot, w);
            }
            sheath.SetPositionAndRotation(pos, rot);
            blade.SetPositionAndRotation(sheathedBladeSocket.position, sheathedBladeSocket.rotation);
            return;
        }

        // Release — 칼집: 허리에서 왼손 기준 표로 블렌드.
        {
            Sample(sheathPosInHand, sheathRotInHand, t, out var sp, out var sr);
            Vector3 waistPos = waistSocket.position;
            Quaternion waistRot = waistSocket.rotation;
            sheath.SetPositionAndRotation(
                Vector3.Lerp(waistPos, leftHand.TransformPoint(sp), w),
                Quaternion.Slerp(waistRot, leftHand.rotation * sr, w));

            // 칼: 오른손 기준 표 → (들어가는 구간) 칼집 기준 표. 시작은 전투 쥔 자세에서 블렌드.
            Transform rightHand = handSocket.parent;
            Sample(bladePosInHand, bladeRotInHand, t, out var hp, out var hr);
            Vector3 targetPos = rightHand.TransformPoint(hp);
            Quaternion targetRot = rightHand.rotation * hr;

            float wi = Mathf.InverseLerp(insertWindow.x, insertWindow.y, t);
            if (wi > 0f)
            {
                Sample(bladePosInSheath, bladeRotInSheath, t, out var bp, out var br);
                targetPos = Vector3.Lerp(targetPos, sheath.TransformPoint(bp), wi);
                targetRot = Quaternion.Slerp(targetRot, sheath.rotation * br, wi);
            }

            float wg = gripBlendDuration > 0f ? Mathf.Clamp01(t / gripBlendDuration) : 1f;
            blade.SetPositionAndRotation(
                Vector3.Lerp(handSocket.position, targetPos, wg),
                Quaternion.Slerp(handSocket.rotation, targetRot, wg));
        }
    }

    private static void ResetLocal(Transform obj)
    {
        if (obj == null) return;
        obj.localPosition = Vector3.zero;
        obj.localRotation = Quaternion.identity;
    }

    private void Sample(Vector3[] pos, Quaternion[] rot, float time, out Vector3 p, out Quaternion r)
    {
        float f = Mathf.Clamp(time * bakeRate, 0f, pos.Length - 1);
        int i = Mathf.Min((int)f, pos.Length - 2);
        float k = f - i;
        p = Vector3.Lerp(pos[i], pos[i + 1], k);
        r = Quaternion.Slerp(rot[i], rot[i + 1], k);
    }

#if UNITY_EDITOR
    /// <summary>굽기 툴(<c>WeaponSheatheBaker</c>)이 표와 소켓 배선을 채운다.</summary>
    public void EditorSetBake(float rate, Vector3[] sp, Quaternion[] sr, Vector3[] hp, Quaternion[] hr, Vector3[] bp, Quaternion[] br)
    {
        bakeRate = rate;
        sheathPosInHand = sp; sheathRotInHand = sr;
        bladePosInHand = hp; bladeRotInHand = hr;
        bladePosInSheath = bp; bladeRotInSheath = br;
    }

    public void EditorWire(Transform bladeObj, Transform sheathObj, Transform hand, Transform waist,
                           Transform sheathedWaist, Transform sheathedBlade, Transform handL)
    {
        blade = bladeObj; sheath = sheathObj; handSocket = hand; waistSocket = waist;
        sheathedWaistSocket = sheathedWaist; sheathedBladeSocket = sheathedBlade; leftHand = handL;
    }
#endif
}
