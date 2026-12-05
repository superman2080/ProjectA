using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>전투 대사 창의 칸 하나 — 참조만 든다. 움직임·수명은 <see cref="CombatBarkView"/>가 정한다.</summary>
[RequireComponent(typeof(CanvasGroup))]
public class CombatBarkEntry : MonoBehaviour
{
    [SerializeField] private Image portrait;
    [SerializeField] private TextMeshProUGUI speaker;
    [SerializeField] private TextMeshProUGUI text;

    // ⚠ 지연 조회 — 복제본은 꺼진 채 만들어져 Awake가 첫 대여 전에 안 돈다.
    private CanvasGroup group;
    public CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();
    public RectTransform Rect => (RectTransform)transform;
    public TextMeshProUGUI Text => text;

    void Awake()
    {
        if (portrait == null || speaker == null || text == null)
            Debug.LogError("[CombatBarkEntry] 참조가 배선되지 않았습니다.", this);
    }

    public void Fill(BarkLine line)
    {
        if (portrait != null)
        {
            portrait.sprite = line.portrait;
            portrait.enabled = line.portrait != null;
        }

        if (speaker != null) speaker.text = L10n.Speaker(line.speaker);
        if (text != null) text.text = L10n.Get(line.line);
    }

    /// <summary>반납 — 바꾼 것을 전부 되돌린다(다음 대여가 물려받지 않게).</summary>
    public void ResetState()
    {
        Fill(default);
        if (text != null) text.maxVisibleCharacters = 99999;   // 타자기가 줄인 값을 되돌린다
        Group.alpha = 0f;
        Rect.anchoredPosition = Vector2.zero;
        gameObject.SetActive(false);
    }
}
