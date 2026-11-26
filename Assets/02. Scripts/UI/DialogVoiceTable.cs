using System;
using UnityEngine;

/// <summary>
/// 화자 이름 → 목소리(docs/TutorialScenario I-1). 대사 데이터(<c>DialogData.name</c> · <c>BarkLine.speaker</c>)의
/// 이름 문자열을 그대로 키로 쓴다 — 이미 저작한 대사가 고칠 곳 없이 소리를 얻는다. 표에 없는 이름은 <see cref="fallback"/>.
/// </summary>
[CreateAssetMenu(menuName = "Dialog/Dialog Voice Table", fileName = "DialogVoiceTable")]
public class DialogVoiceTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string speaker;
        public DialogVoice voice;
    }

    [SerializeField] private Entry[] entries;

    [Tooltip("표에 없는 화자의 목소리. 비우면 그런 화자는 무음.")]
    [SerializeField] private DialogVoice fallback;

    public DialogVoice Resolve(string speaker)
    {
        if (!string.IsNullOrEmpty(speaker) && entries != null)
        {
            foreach (var e in entries)
                if (e.voice != null && e.speaker == speaker) return e.voice;
        }

        return fallback;
    }
}
