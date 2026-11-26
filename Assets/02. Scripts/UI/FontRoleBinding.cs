using TMPro;
using UnityEngine;

/// <summary>
/// 이 텍스트가 쓸 폰트를 역할로 고른다 — 실제 폰트는 <see cref="FontLibrary"/>가 준다(docs/DialogRestyle Step 0).
/// 라이브러리 폰트가 지금 폰트와 같으면 건드리지 않는다(머티리얼 프리셋 보존). 다르면 폰트를 갈고
/// 머티리얼은 새 폰트의 기본 머티리얼이 된다(TMP 동작).
/// </summary>
[RequireComponent(typeof(TMP_Text))]
[DisallowMultipleComponent]
public class FontRoleBinding : MonoBehaviour
{
    [SerializeField] private FontRole role = FontRole.Body;

    public FontRole Role => role;

    void Awake() => Apply();

#if UNITY_EDITOR
    // TMP는 OnValidate 안에서 폰트를 바꾸면 경고를 낸다 — 한 틱 미룬다.
    void OnValidate() => UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };

    /// <summary>에디터 툴(<c>FontBindingTool</c>)이 역할을 정할 때 부른다.</summary>
    public void SetRole(FontRole value)
    {
        role = value;
        Apply();
    }
#endif

    public void Apply()
    {
        FontLibrary library = FontLibrary.Instance;
        if (library == null) return;
        TMP_FontAsset font = library.Get(role);
        var text = GetComponent<TMP_Text>();
        if (font == null || text == null || text.font == font) return;
        text.font = font;
    }
}
