using UnityEngine;

/// <summary>
/// VRM 스프링 본의 Center로 쓰는 점. 부모(캐릭터 루트)를 늦게 따라가고 최대 maxLag까지만 뒤처진다.
/// 스프링은 Center 기준으로 관성을 계산하므로, 이동 관성이 "뒤처진 거리"만큼으로 묶인다 —
/// 비우면(월드) 대시·순간 이동이 그대로 관성이 되어 옷이 몸을 뚫고, 루트로 두면 펄럭임이 0이다.
/// Vrm10Instance(실행 순서 11000)의 LateUpdate보다 먼저 돈다.
/// </summary>
public class SpringCenterLag : MonoBehaviour
{
    [Tooltip("부모를 따라가는 속도(1/초). 클수록 관성이 약하다.")]
    [SerializeField] float followRate = 8f;

    [Tooltip("부모에서 뒤처질 수 있는 최대 거리(m). 관성의 상한이다.")]
    [SerializeField] float maxLag = 0.15f;

    Vector3 lagged;

    void OnEnable() => lagged = transform.parent.position;

    void LateUpdate()
    {
        var target = transform.parent.position;
        lagged = Vector3.Lerp(lagged, target, 1f - Mathf.Exp(-followRate * Time.deltaTime));
        var offset = lagged - target;
        if (offset.sqrMagnitude > maxLag * maxLag)
            lagged = target + offset.normalized * maxLag;
        transform.position = lagged;
    }
}
