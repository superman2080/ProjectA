using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 클립의 <b>속성</b> — 칼을 내는 동작인가 받는 동작인가. 슬롯이 요구하는 속성으로 라이브러리를 걸러 배정한다.
    /// 누가 재생하는지(플레이어/적)는 넣지 않는다 — 둘 다 Humanoid라 같은 클립을 양쪽이 쓸 수 있다.
    ///
    /// <para><b>플래그다</b> — 한 클립이 공격에도 수비에도 쓰일 수 있다(<see cref="Both"/>). 요구 속성을 하나라도
    /// 가진 원소가 후보가 된다. <b>명시 정수다</b> — 값이 직렬화 키다(예전 단일 값 0/1/2와 그대로 호환된다).</para>
    /// </summary>
    [Flags]
    public enum BeatClipRole
    {
        Unassigned = 0,
        Attack = 1,
        Defense = 2,
        Both = Attack | Defense
    }

    /// <summary>
    /// 라이브러리 원소 하나 — 클립과 트림·배속·박(<see cref="ClipAlignment"/>)에 속성과 <b>바뀌지 않는 id</b>를 붙인 것.
    ///
    /// <para><b>id가 연결의 유일한 키다.</b> 이름·클립·순서가 바뀌어도 패턴 슬롯과의 연결이 유지되고,
    /// 같은 클립을 트림만 달리해 두 원소로 둘 수 있어 클립 참조로는 원소를 가를 수 없다.</para>
    /// </summary>
    [Serializable]
    public class BeatClipEntry
    {
        [SerializeField] private string id;
        [SerializeField] private ClipAlignment alignment = new ClipAlignment();
        [SerializeField] private BeatClipRole role = BeatClipRole.Unassigned;

        public string Id => id;
        public ClipAlignment Alignment => alignment;
        public BeatClipRole Role => role;

        /// <summary>요구 속성 <paramref name="required"/>를 하나라도 가졌는가(플래그 교집합).</summary>
        public bool Serves(BeatClipRole required) => (role & required) != 0;

        /// <summary>표시 이름(클립 이름). 클립이 없으면 id 앞자리.</summary>
        public string DisplayName => alignment != null && alignment.Clip != null
            ? alignment.Clip.name
            : string.IsNullOrEmpty(id) ? "(비어 있음)" : id.Substring(0, Mathf.Min(8, id.Length));

#if UNITY_EDITOR
        public static BeatClipEntry Create(ClipAlignment source)
        {
            var entry = new BeatClipEntry { id = Guid.NewGuid().ToString("N") };
            if (source != null) entry.alignment.EditorAssign(source.Clip, source.StartOffset, source.Duration, source.ImpactTime, source.RawSpeed, source.Beats);
            return entry;
        }

        /// <summary>id가 비었으면 채운다(기존 원소 이관 · 인스펙터로 추가한 원소). 채웠으면 true.</summary>
        public bool EditorEnsureId()
        {
            if (!string.IsNullOrEmpty(id)) return false;
            id = Guid.NewGuid().ToString("N");
            return true;
        }

        /// <summary>인스펙터의 '원소 복제'가 id까지 복사하므로 중복을 새 id로 끊는다.</summary>
        public void EditorRegenerateId() => id = Guid.NewGuid().ToString("N");

        public void EditorSetRole(BeatClipRole newRole) => role = newRole;
#endif
    }

    /// <summary>
    /// 박 클립 라이브러리 — 애니메이션 클립마다 트림·자연 박·지정 박·속성을 모은 에셋(<c>Pattern Studio › 박 라이브러리</c>이 채운다).
    ///
    /// <para><b>패턴은 값을 복사해 가되 연결된 채로 남는다</b>(<see cref="ClipAlignment.LibraryEntryId"/>).
    /// 런타임은 패턴 안의 값만 읽으므로 이 에셋을 참조하지 않는다 — 연결과 동기화는 에디터 전용이다
    /// (라이브러리를 고치면 그 원소를 쓰는 패턴이 따라 바뀐다, <c>BeatClipSync</c>).</para>
    /// </summary>
    [CreateAssetMenu(fileName = "BeatClipLibrary", menuName = "Scriptable Objects/Beat Clip Library")]
    public class BeatClipLibrary : ScriptableObject
    {
        [Tooltip("자연 박을 셀 기준 템포. 곡마다 다른 BPM에서의 성립 여부는 툴의 '곡 검사'가 따로 본다.")]
        [Min(1f)]
        [SerializeField] private float referenceBpm = 120f;

        [Tooltip("박의 최소 단위. 0.25 = 16분음표(가장 촘촘한 채보 격자에 맞춘다).")]
        [Min(0.0625f)]
        [SerializeField] private float beatStep = BeatClip.DefaultStep;

        [SerializeField] private List<BeatClipEntry> entries = new List<BeatClipEntry>();

        public float ReferenceBpm => referenceBpm;
        public float BeatStep => beatStep;
        public IReadOnlyList<BeatClipEntry> Entries => entries;

        /// <summary>id의 원소. 없으면 null(삭제됐다).</summary>
        public BeatClipEntry Find(string id)
        {
            if (string.IsNullOrEmpty(id) || entries == null) return null;

            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].Id == id) return entries[i];

            return null;
        }

#if UNITY_EDITOR
        /// <summary>
        /// 라이브러리가 바뀌었다(툴 편집 · 인스펙터 편집 둘 다). 에디터 동기화(<c>BeatClipSync</c>)가 구독한다 —
        /// 런타임 어셈블리가 에디터 어셈블리를 참조할 수 없어서 이 정적 이벤트가 그 이음매다.
        /// </summary>
        public static event Action<BeatClipLibrary> EditorChanged;

        public List<BeatClipEntry> EditorEntries => entries;

        public void EditorSetReference(float bpm, float step)
        {
            referenceBpm = Mathf.Max(bpm, 1f);
            beatStep = Mathf.Max(step, 0.0625f);
        }

        private void OnValidate()
        {
            if (entries != null)
            {
                var seen = new HashSet<string>();
                foreach (var entry in entries)
                {
                    if (entry == null) continue;
                    entry.EditorEnsureId();
                    if (!seen.Add(entry.Id)) entry.EditorRegenerateId();
                }
            }

            EditorChanged?.Invoke(this);
        }
#endif
    }
}
