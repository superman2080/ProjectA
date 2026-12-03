using System;
using UnityEngine;

/// <summary>
/// 문서(팩스 절연장 등) 한 장의 문면 — 사진 하나 + 언어마다 글자 한 벌(docs/FaxDocument).
/// 언어를 더하려면 <see cref="pages"/>에 한 장 더한다. 없는 언어는 첫 장으로 보인다.
/// </summary>
[CreateAssetMenu(menuName = "Document/Document Content")]
public class DocumentContent : ScriptableObject
{
    [Serializable]
    public class Page
    {
        public SystemLanguage language = SystemLanguage.Korean;
        [Tooltip("이 장의 글자를 찍을 폰트 역할(FontLibrary). 한국어 = Body, 일본어 · 라틴 = Display. 새 언어에 맞는 폰트가 없으면 FontLibrary에 역할을 더한다.")]
        public FontRole font = FontRole.Display;
        public string header;
        public string title;
        public string name;
        public string reason;
        public string place;
        public string footer;
    }

    public Sprite photo;

    [Tooltip("언어마다 한 장. 첫 장이 없는 언어의 폴백이다.")]
    public Page[] pages = Array.Empty<Page>();

    /// <summary>그 언어 장 → 없으면 첫 장 → 없으면 <c>null</c>.</summary>
    public Page Resolve(SystemLanguage language)
    {
        foreach (Page p in pages)
            if (p.language == language) return p;
        return pages.Length > 0 ? pages[0] : null;
    }
}
