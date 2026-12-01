using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 컷신 대역(docs/TutorialScenario E-3). Timeline Activation 트랙이 이 오브젝트를 켜고 끈다.
/// 켜지면 진짜 플레이어의 <b>렌더러만</b> 감추고, 꺼지면 플레이어를 대역 자리·방위로 옮긴 뒤 다시 보인다.
///
/// <para><b>플레이어 GameObject를 끄지 않는다</b> — <c>OnDisable</c>이 이벤트 구독을 풀어 전투가 깨진다.</para>
/// <para>대역은 전투 컴포넌트가 없는 별개 모델이라 Timeline이 유일한 Animator 주인이다
/// (플레이어 Animator는 <c>CharacterActionPlayer</c>가 몬다).</para>
/// </summary>
public class CutsceneDouble : MonoBehaviour
{
    [Tooltip("감추고 넘겨받을 진짜 플레이어 루트.")]
    [SerializeField] private Transform player;

    [Tooltip("자리·방위를 넘겨줄 기준(대역의 인간형 모델 루트). 비면 이 오브젝트.")]
    [SerializeField] private Transform handOffPoint;

    private readonly List<Renderer> hidden = new();

    /// <summary>
    /// 플레이어가 가산 로드된 리그에 사는 씬(탐색 씬)에서 리그가 올라온 뒤 한 번 부른다(<c>ExploreSceneBootstrap</c>).
    /// 인스펙터에서 비워 둔 경우에만 채운다.
    /// </summary>
    public void BindPlayer(Transform rigPlayer)
    {
        if (player == null) player = rigPlayer;
    }

    void OnEnable()
    {
        if (player == null)
        {
            Debug.LogError("[CutsceneDouble] player가 배선되지 않았습니다.", this);
            return;
        }

        hidden.Clear();
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            r.enabled = false;
            hidden.Add(r);
        }
    }

    void OnDisable()
    {
        if (player == null) return;

        // ⚠ 씬 언로드 중에도 불린다 — 그때는 옮길 필요 없이 되켜기만 한다(파괴된 것은 건너뛴다).
        if (gameObject.scene.isLoaded) MovePlayerHere();

        foreach (Renderer r in hidden)
            if (r != null) r.enabled = true;
        hidden.Clear();
    }

    /// <summary>
    /// 숨긴 플레이어를 대역 자리·방위로 옮긴다(보이게 하지는 않는다). 꺼질 때 자동으로 부르고,
    /// Timeline Signal로 <b>미리</b> 부를 수도 있다 — 게임 카메라가 플레이어를 따라가므로
    /// 컷신 끝 블렌드 전에 옮겨 두지 않으면 블렌드가 빈 자리(숨은 플레이어)를 비춘다(QA BUG-06).
    /// </summary>
    public void MovePlayerHere()
    {
        if (player == null) return;
        Transform from = handOffPoint != null ? handOffPoint : transform;
        player.position = from.position;
        player.rotation = Quaternion.Euler(0f, from.eulerAngles.y, 0f);
    }
}
