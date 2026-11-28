using System;
using UnityEngine;

/// <summary>
/// 인물 하나의 대사 초상(docs/DialogPortrait) — 표정 이름 → 스프라이트. 인물마다 가진 표정만 넣는다(가면 인물은 하나).
/// 표정 이름은 <c>docs/ArtDirection/ArtDirection.md</c> §6 이름 그대로(Character Shot Studio 결과의 표정 조각과 같다).
/// 화자 이름과의 연결은 <see cref="DialogSpeakerStyle"/>이 든다.
/// </summary>
[CreateAssetMenu(menuName = "Dialog/Portrait Set", fileName = "PortraitSet")]
public class PortraitSet : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string expression;
        public Sprite sprite;
    }

    [Tooltip("표정을 안 고른 줄 · 없는 표정을 고른 줄에 뜨는 표정.")]
    public string defaultExpression = "무표정";
    public Entry[] entries = Array.Empty<Entry>();

    /// <summary>그 표정 → 없으면 기본 표정 → 없으면 첫 항목 → 없으면 <c>null</c>.</summary>
    public Sprite Resolve(string expression)
    {
        Sprite s = Find(expression);
        if (s != null) return s;
        s = Find(defaultExpression);
        if (s != null) return s;
        foreach (Entry e in entries) if (e.sprite != null) return e.sprite;
        return null;
    }

    public bool Has(string expression) => Find(expression) != null;

    private Sprite Find(string expression)
    {
        if (string.IsNullOrEmpty(expression) || entries == null) return null;
        foreach (Entry e in entries)
            if (e.expression == expression && e.sprite != null) return e.sprite;
        return null;
    }
}
