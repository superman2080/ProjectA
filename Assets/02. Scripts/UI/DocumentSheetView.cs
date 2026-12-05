using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// 종이 한 장의 문면을 <see cref="DocumentContent"/>의 키로 채운다 — 현재 언어 값(docs/Localization · docs/FaxDocument).
/// 프리팹 <c>Doc_FaxSheet</c>의 루트에 붙고, 3D 팩스 종이와 문서 UI(<see cref="DocumentView"/>)의 두 반쪽이 전부 그 인스턴스다 —
/// 배치는 프리팹, 글자는 테이블 한 곳에서 고친다. 언어가 바뀌면 다시 채운다(폰트는 각 TMP의 <c>FontRoleBinding</c>).
/// </summary>
public class DocumentSheetView : MonoBehaviour
{
    [SerializeField] private DocumentContent content;

    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text reason;
    [SerializeField] private TMP_Text header;
    [SerializeField] private TMP_Text role;
    [SerializeField] private TMP_Text details;
    [SerializeField] private TMP_Text ruling;
    [SerializeField] private TMP_Text place;
    [SerializeField] private TMP_Text date;
    [SerializeField] private TMP_Text issuer;
    [SerializeField] private Image photo;
    [Tooltip("사진 액자 — 사진이 없는 문서(지령 등)에선 숨긴다.")]
    [SerializeField] private GameObject photoFrame;
    [Tooltip("처분 문단의 테두리 상자 — 처분이 없는 문서에선 숨긴다.")]
    [SerializeField] private GameObject rulingBox;

    void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        Refresh();
    }

    void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

    private void OnLocaleChanged(Locale _) => Refresh();

    public void Apply(DocumentContent value)
    {
        content = value;
        Refresh();
    }

    private void Refresh()
    {
        if (content == null) return;
        Set(title, content.title);
        Set(nameText, content.name);
        Set(reason, content.reason);
        Set(header, content.header);
        Set(role, content.role);
        Set(details, content.details);
        Set(ruling, content.ruling);
        Set(place, content.place);
        Set(date, content.date);
        Set(issuer, content.issuer);
        if (photo != null)
        {
            photo.sprite = content.photo;
            photo.enabled = content.photo != null;
        }
        if (photoFrame != null) photoFrame.SetActive(content.photo != null);
        if (rulingBox != null) rulingBox.SetActive(!content.ruling.IsEmpty);
    }

    private static void Set(TMP_Text text, LocalizedString value)
    {
        if (text != null) text.text = L10n.Get(value);
    }
}
