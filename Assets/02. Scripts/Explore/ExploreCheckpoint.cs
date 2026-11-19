using UnityEngine;

/// <summary>
/// 탐색 체크포인트(docs/ExploreCombat Step 9). 판단은 <see cref="ExploreSceneDirector"/>가 하고 여기는 닿았음만 알린다.
/// <b>index는 진행 순서</b>다 — 앞쪽일수록 크다.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ExploreCheckpoint : MonoBehaviour
{
    [Tooltip("진행 순서. 앞쪽일수록 크다. 씬 안에서 고유해야 한다.")]
    [SerializeField] private int index;

    [Tooltip("사망 재시작 자리. 비우면 이 오브젝트 자리.")]
    [SerializeField] private Transform respawnPoint;

    public int Index => index;
    public Transform RespawnPoint => respawnPoint != null ? respawnPoint : transform;

    // 트리거 판정은 컴포넌트로 한다(Encounter와 같은 관용구) — 태그를 새로 만들지 않는다.
    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerExploreMover>() == null) return;
        if (ExploreSceneDirector.Instance != null) ExploreSceneDirector.Instance.HandleCheckpoint(this);
    }

    private void Reset()
    {
        var c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.5f, 0.6f);
        Gizmos.DrawWireSphere(RespawnPoint.position, 0.5f);
    }
}
