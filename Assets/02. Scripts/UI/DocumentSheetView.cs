using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 종이 한 장의 문면을 <see cref="DocumentContent"/>의 현재 언어(<see cref="GameProgress.Language"/>) 장으로 채운다(docs/FaxDocument).
/// 폰트도 장이 정한다(<see cref="DocumentContent.Page.font"/>) — 그래서 이 문면의 TMP에는 <c>FontRoleBinding</c>을 붙이지 않는다.
/// 3D 팩스 종이와 문서 UI(<see cref="DocumentView"/>)의 두 반쪽이 같이 쓴다 — 문면은 에셋 한 곳에서 고친다.
/// </summary>
public class DocumentSheetView : MonoBehaviour
{
    [SerializeField] private DocumentContent content;

    [SerializeField] private TMP_Text header;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text reason;
    [SerializeField] private TMP_Text place;
    [SerializeField] private TMP_Text footer;
    [SerializeField] private Image photo;

    void OnEnable()
    {
        GameProgress.OnSettingsChanged += Refresh;
        Refresh();
    }

    void OnDisable() => GameProgress.OnSettingsChanged -= Refresh;

    public void Apply(DocumentContent value)
    {
        content = value;
        Refresh();
    }

    private void Refresh()
    {
        if (content == null) return;
        DocumentContent.Page page = content.Resolve(GameProgress.Language);
        if (page != null)
        {
            TMP_FontAsset font = FontLibrary.Instance != null ? FontLibrary.Instance.Get(page.font) : null;
            Set(header, page.header, font);
            Set(title, page.title, font);
            Set(nameText, page.name, font);
            Set(reason, page.reason, font);
            Set(place, page.place, font);
            Set(footer, page.footer, font);
        }
        if (photo != null)
        {
            photo.sprite = content.photo;
            photo.enabled = content.photo != null;
        }
    }

    private static void Set(TMP_Text text, string value, TMP_FontAsset font)
    {
        if (text == null) return;
        if (font != null) text.font = font;   // 같은 폰트면 TMP가 무시한다(머티리얼 프리셋 유지)
        text.text = value;
    }
}
