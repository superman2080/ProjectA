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
}

/// <summary>
/// 게임에서 쓰는 폰트의 유일한 목록(docs/DialogRestyle Step 0). 텍스트는 폰트를 직접 참조하지 않고
/// <see cref="FontRoleBinding"/>으로 역할을 골라 여기서 받는다 — 폰트를 바꿀 때 이 에셋 하나만 고친다.
/// 에셋은 <c>Resources/FontLibrary</c> 하나(<see cref="Instance"/>가 찾는다).
/// </summary>
[CreateAssetMenu(menuName = "UI/Font Library", fileName = "FontLibrary")]
public class FontLibrary : ScriptableObject
{
    public const string ResourcePath = "FontLibrary";

    [Serializable]
    public struct Entry
    {
        public FontRole role;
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

    public TMP_FontAsset Get(FontRole role)
    {
        if (entries == null) return null;
        foreach (Entry e in entries)
            if (e.role == role && e.font != null) return e.font;
        return null;
    }
}
