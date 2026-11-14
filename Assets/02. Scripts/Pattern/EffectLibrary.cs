using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 이펙트 라이브러리 원소 하나 — 큐 하나(<see cref="PatternEffectCue"/>)에 <b>바뀌지 않는 id</b>를 붙인 것(docs/EffectLibrary D1).
    /// 본체가 큐 그대로라 큐에 필드가 늘어도 라이브러리가 따라간다. 이름은 <c>cue.Label</c>.
    /// </summary>
    [Serializable]
    public class EffectLibraryEntry
    {
        [SerializeField] private string id;
        [SerializeField] private PatternEffectCue cue = new PatternEffectCue();

        public string Id => id;
        public PatternEffectCue Cue => cue;

#if UNITY_EDITOR
        /// <summary>새 원소(새 id). <paramref name="source"/>의 값 사본을 본체로 든다.</summary>
        public static EffectLibraryEntry EditorCreate(PatternEffectCue source)
        {
            var entry = new EffectLibraryEntry { id = Guid.NewGuid().ToString("N") };
            if (source != null)
            {
                entry.cue = source.EditorClone();
                entry.cue.EditorLink(string.Empty);   // 원소 본체는 무엇에도 연결되지 않는다
            }
            return entry;
        }

        public void EditorNewId() => id = Guid.NewGuid().ToString("N");
#endif
    }

    /// <summary>
    /// 이펙트를 한 곳에서 관리한다 — 프리팹·소리·크기·배속·<b>풀 크기</b>·기본 앵커(docs/EffectLibrary).
    ///
    /// <para>패턴 큐는 값을 복사하되 <see cref="PatternEffectCue.LibraryEntryId"/>로 연결된 채 남고, 툴의
    /// <c>패턴에 반영</c>이 "무엇을" 필드를 덮어쓴다(<c>BeatClipLibrary</c>와 같은 관용구).
    /// 런타임은 프리웜에만 쓴다(<c>PatternEffectDirector.library</c> — 풀 크기의 주인).</para>
    /// </summary>
    [CreateAssetMenu(fileName = "EffectLibrary", menuName = "Pattern/Effect Library")]
    public class EffectLibrary : ScriptableObject
    {
        [SerializeField] private List<EffectLibraryEntry> entries = new List<EffectLibraryEntry>();

        public IReadOnlyList<EffectLibraryEntry> Entries => entries;

        public EffectLibraryEntry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var entry in entries)
                if (entry != null && entry.Id == id) return entry;
            return null;
        }

#if UNITY_EDITOR
        /// <summary>빈 id를 채우고, 인스펙터로 복제해 겹친 id는 뒤쪽 원소에 새로 준다(QA BUG-7).</summary>
        private void OnValidate()
        {
            var seen = new HashSet<string>();
            foreach (var entry in entries)
            {
                if (entry == null) continue;
                if (!string.IsNullOrEmpty(entry.Id) && seen.Add(entry.Id)) continue;

                entry.EditorNewId();
                seen.Add(entry.Id);
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }
#endif
    }
}
