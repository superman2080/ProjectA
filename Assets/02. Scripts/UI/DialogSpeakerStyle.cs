using System;
using UnityEngine;

/// <summary>
/// 화자 이름 → 이름표 색(docs/DialogRestyle Step 2). <see cref="DialogVoiceTable"/>과 같은 관용구 —
/// 대사 데이터의 이름 문자열(<c>DialogData.name</c>)을 그대로 키로 쓴다. 표에 없는 이름은 <see cref="fallback"/>.
/// </summary>
[CreateAssetMenu(menuName = "Dialog/Dialog Speaker Style", fileName = "DialogSpeakerStyle")]
public class DialogSpeakerStyle : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string speaker;
        public Color color;
        [Tooltip("이 화자의 대사 초상(docs/DialogPortrait). 비우면 초상 없이 뜬다.")]
        public PortraitSet portraits;
    }

    [SerializeField] private Entry[] entries;
    [SerializeField] private Color fallback = Color.white;

    /// <summary>화자의 초상 세트. 없으면 <c>null</c>.</summary>
    public PortraitSet PortraitsOf(string speaker)
    {
        if (string.IsNullOrEmpty(speaker) || entries == null) return null;
        foreach (Entry e in entries)
            if (e.speaker == speaker) return e.portraits;
        return null;
    }

    public Color Resolve(string speaker)
    {
        if (!string.IsNullOrEmpty(speaker) && entries != null)
        {
            foreach (Entry e in entries)
                if (e.speaker == speaker) return e.color;
        }
        return fallback;
    }
}
