using System;
using TMPro;
using UnityEngine;

/// <summary>텍스트의 쓰임새. ⚠ 서수가 직렬화 키다 — 새 값은 끝에 붙인다.</summary>
public enum FontRole
{
    /// <summary>한글 본문 — 대사 · 바크 · 안내.</summary>
    Body = 0,
    /// <summary>숫자 · 일본어 · HUD 강조.</summary>
    Display = 1,
    /// <summary>라틴 기본(TMP 기본 폰트 자리).</summary>
    Basic = 2,
    /// <summary>대사 이름표 — 처음엔 Body와 같은 폰트, 따로 바꿀 수 있게 나눠 둔다.</summary>
    DialogName = 3,
    /// <summary>문서 문면(팩스 · 절연장) — 언어마다 다른 폰트(docs/Localization). Display는 콤보 등 모든 언어에서 같은 글자라 따로 둔다.</summary>
    Document = 4,
}

/// <summary>
/// 게임에서 쓰는 폰트의 유일한 목록(docs/DialogRestyle Step 0). 텍스트는 폰트를 직접 참조하지 않고
/// <see cref="FontRoleBinding"/>으로 역할을 골라 여기서 받는다 — 폰트를 바꿀 때 이 에셋 하나만 고친다.
/// 에셋은 <c>Resources/FontLibrary</c> 하나(<see cref="Instance"/>가 찾는다).
///
/// <para><b>언어가 폰트를 고른다</b>(docs/Localization) — 항목의 <see cref="Entry.locale"/>(로케일 코드)가 지금 언어와 같은 항목이 먼저,
/// 없으면 <c>locale</c>이 빈 기본 항목. 언어를 더하면 그 언어에 글리프가 없는 역할만 항목을 더한다(CJK를 TMP 폴백에 맡기지 않는다).</para>
/// </summary>
[CreateAssetMenu(menuName = "UI/Font Library", fileName = "FontLibrary")]
public class FontLibrary : ScriptableObject
{
    public const string ResourcePath = "FontLibrary";

    [Serializable]
    public struct Entry
    {
        public FontRole role;
        [Tooltip("이 항목을 쓰는 로케일 코드(ko · ja …). 비우면 기본 — 그 언어 항목이 없을 때 쓴다.")]
        public string locale;
        public TMP_FontAsset font;
    }

    [SerializeField] private Entry[] entries;

    private static FontLibrary instance;

    /// <summary>없으면 <c>null</c> — 텍스트는 자기 폰트를 그대로 쓴다.</summary>
    public static FontLibrary Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<FontLibrary>(ResourcePath);
            return instance;
        }
    }

    /// <summary>지금 언어의 그 역할 폰트 → 없으면 기본 항목 → 없으면 <c>null</c>.</summary>
    public TMP_FontAsset Get(FontRole role)
    {
        if (entries == null) return null;
        string code = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code;
        TMP_FontAsset fallback = null;
        foreach (Entry e in entries)
        {
            if (e.role != role || e.font == null) continue;
            if (!string.IsNullOrEmpty(code) && e.locale == code) return e.font;
            if (string.IsNullOrEmpty(e.locale) && fallback == null) fallback = e.font;
        }
        return fallback;
    }
}
