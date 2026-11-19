using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 목숨 HUD(docs/ExploreCombat Step 10). <b>표시 계층은 게임플레이를 모른다</b> — <see cref="PlayerHealth.OnHealthChanged"/>만 듣는다.
///
/// <para>임시 표현은 uGUI <see cref="Scrollbar"/>다(size = 남은 / 최대, 조작 불가). 스프라이트로 바꿀 때 이 뷰 안만 갈아 끼운다.</para>
/// </summary>
public class PlayerHealthBarView : MonoBehaviour
{
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private Scrollbar bar;

    private void OnEnable()
    {
        if (bar != null) bar.interactable = false;
        if (playerHealth == null) return;

        playerHealth.OnHealthChanged += Show;
        Show(playerHealth.Current, playerHealth.Max);
    }

    private void OnDisable()
    {
        if (playerHealth != null) playerHealth.OnHealthChanged -= Show;
    }

    private void Show(int current, int max)
    {
        if (bar == null) return;
        bar.value = 0f;
        bar.size = max > 0 ? Mathf.Clamp01(current / (float)max) : 0f;
    }
}
