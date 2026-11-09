using System.Collections.Generic;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 라이브러리 → 패턴 동기화(Plan 1 D-7). 라이브러리 원소가 바뀌면 그 원소에 연결된 슬롯
/// (<see cref="ClipAlignment.LibraryEntryId"/>)을 <b>모든 패턴·밀림 세트</b>에서 찾아 라이브러리 소유 필드
/// (클립 · 트림 · 저작 배속)를 덮는다. 박은 슬롯 것이라 안 덮되, 새 트림의 최대 박을 넘으면 줄이고 알린다.
///
/// <para><b>어긋남은 저장하지 않고 매번 다시 계산한다</b> — 저장하면 고친 뒤에도 표시가 남는다.
/// 생기는 경우는 셋뿐이다: 원소 삭제 · 패턴 에셋 저장 실패(읽기 전용) · 자동 반영 전에 끊김.
/// 남아 있는 한 에디터를 열 때와 컴파일 뒤마다 경고가 다시 뜬다.</para>
/// </summary>
[InitializeOnLoad]
public static class BeatClipSync
{
    /// <summary>
    /// 어긋난 슬롯 하나. <see cref="Missing"/>이면 연결된 원소가 라이브러리에 없고, <see cref="Unsaved"/>면
    /// 메모리는 따라 바뀌었는데 에셋 파일에 못 썼다(읽기 전용 · 버전 관리 잠금 — 에디터를 다시 열면 옛 값이다).
    /// </summary>
    public readonly struct Drift
    {
        public readonly BeatSlotRef Slot;
        public readonly bool Missing;
        public readonly bool Unsaved;

        public Drift(BeatSlotRef slot, bool missing, bool unsaved = false)
        {
            Slot = slot;
            Missing = missing;
            Unsaved = unsaved;
        }
    }

    /// <summary>
    /// 이 에셋이 고쳐졌는데 파일에 못 쓰는 상태인가. 동기화는 메모리를 먼저 덮으므로 값 비교만으로는
    /// 저장 실패가 안 보인다 — 더티 + 쓰기 불가로 따로 잡는다.
    /// </summary>
    private static bool IsUnsaved(Object owner)
    {
        if (owner == null || !EditorUtility.IsDirty(owner)) return false;

        string path = AssetDatabase.GetAssetPath(owner);
        if (string.IsNullOrEmpty(path)) return false;

        if (!AssetDatabase.IsOpenForEdit(path)) return true;

        string full = System.IO.Path.GetFullPath(path);
        return System.IO.File.Exists(full) && (System.IO.File.GetAttributes(full) & System.IO.FileAttributes.ReadOnly) != 0;
    }

    private static readonly HashSet<BeatClipLibrary> pending = new HashSet<BeatClipLibrary>();
    private static int pendingUndoGroup = -1;

    static BeatClipSync()
    {
        BeatClipLibrary.EditorChanged += Schedule;

        // 에디터를 열 때 · 컴파일 뒤마다 — 고칠 때까지 매번 다시 뜬다.
        EditorApplication.delayCall += WarnIfDrifted;
    }

    /// <summary>코드로 라이브러리를 고친 쪽(툴)이 부른다 — 그 경로는 <c>OnValidate</c>를 안 거친다.</summary>
    public static void Notify(BeatClipLibrary library) => Schedule(library);

    private static void Schedule(BeatClipLibrary library)
    {
        if (library == null || EditorApplication.isPlayingOrWillChangePlaymode) return;

        // 같은 프레임의 변경을 모은다 — 슬라이더를 끌 때 OnValidate가 매 이벤트 불린다.
        if (pending.Count == 0)
        {
            pendingUndoGroup = Undo.GetCurrentGroup();
            EditorApplication.delayCall += Flush;
        }

        pending.Add(library);
    }

    private static void Flush()
    {
        var libraries = new List<BeatClipLibrary>(pending);
        pending.Clear();

        foreach (var library in libraries)
            if (library != null) SyncLibrary(library, pendingUndoGroup);
    }

    /// <summary>
    /// 이 라이브러리에 연결된 슬롯 중 어긋난 것을 전부 덮는다. 덮은 슬롯 수를 돌려준다.
    /// <paramref name="undoGroup"/>이 0 이상이면 라이브러리 수정과 같은 Undo 묶음으로 접는다.
    /// </summary>
    public static int SyncLibrary(BeatClipLibrary library, int undoGroup = -1)
    {
        if (library == null) return 0;

        var touched = new Dictionary<Object, List<string>>();
        var byEntry = new Dictionary<string, (HashSet<Object> owners, int slots)>();
        int count = 0;

        foreach (var slot in BeatClipAssign.AllSlots())
        {
            var alignment = slot.Alignment;
            if (alignment == null || string.IsNullOrEmpty(alignment.LibraryEntryId)) continue;

            var entry = library.Find(alignment.LibraryEntryId);
            bool impact = BeatClipAssign.UsesImpact(slot.Kind);
            if (entry == null || alignment.EditorMatchesLibraryOwned(entry.Alignment, impact)) continue;

            Undo.RecordObject(slot.Owner, "Sync Beat Clip");
            alignment.EditorCopyLibraryOwned(entry.Alignment, impact);

            string note = slot.Label;
            float max = BeatClipAssign.MaxBeatsOf(library, alignment);
            if (alignment.Beats > 0f && max > 0f && alignment.Beats > max + 1e-4f)
            {
                note += $" · 박 {alignment.Beats:0.##} → {max:0.##}로 줄임";
                alignment.EditorSetBeats(max);
                Debug.LogWarning($"[BeatClip] {slot.Label}: 새 트림에 박이 안 들어가 {max:0.##}박으로 줄였습니다.", slot.Owner);
            }

            if (!touched.TryGetValue(slot.Owner, out var notes)) touched[slot.Owner] = notes = new List<string>();
            notes.Add(note);

            if (!byEntry.TryGetValue(entry.DisplayName, out var tally)) tally = (new HashSet<Object>(), 0);
            tally.owners.Add(slot.Owner);
            byEntry[entry.DisplayName] = (tally.owners, tally.slots + 1);
            count++;
        }

        if (count == 0) return 0;

        foreach (var owner in touched.Keys)
        {
            EditorUtility.SetDirty(owner);
            AssetDatabase.SaveAssetIfDirty(owner);

            if (IsUnsaved(owner))
                Debug.LogWarning($"[BeatClip] '{owner.name}'을 저장하지 못했습니다(읽기 전용?) — 에디터를 다시 열면 옛 값입니다.", owner);
        }

        if (undoGroup >= 0) Undo.CollapseUndoOperations(undoGroup);

        foreach (var pair in byEntry)
            Debug.Log($"[BeatClip] '{pair.Key}' 변경 → 패턴 {pair.Value.owners.Count}개 · 슬롯 {pair.Value.slots}개 동기화", library);

        foreach (var pair in touched)
            foreach (string note in pair.Value)
                Debug.Log($"  {note}", pair.Key);

        return count;
    }

    /// <summary>지금 라이브러리와 어긋난 슬롯 전부(연결된 것만 — 손 저작 슬롯은 대상이 아니다).</summary>
    public static List<Drift> FindDrift(BeatClipLibrary library)
    {
        var result = new List<Drift>();
        if (library == null) return result;

        foreach (var slot in BeatClipAssign.AllSlots())
        {
            var drift = DriftOf(library, slot);
            if (drift.HasValue) result.Add(drift.Value);
        }

        return result;
    }

    /// <summary>슬롯 하나의 어긋남. 없으면 null.</summary>
    public static Drift? DriftOf(BeatClipLibrary library, BeatSlotRef slot)
    {
        var alignment = slot.Alignment;
        if (library == null || alignment == null || string.IsNullOrEmpty(alignment.LibraryEntryId)) return null;

        var entry = library.Find(alignment.LibraryEntryId);
        if (entry == null) return new Drift(slot, true);

        if (!alignment.EditorMatchesLibraryOwned(entry.Alignment, BeatClipAssign.UsesImpact(slot.Kind))) return new Drift(slot, false);

        return IsUnsaved(slot.Owner) ? new Drift(slot, false, true) : (Drift?)null;
    }

    /// <summary>슬롯 하나를 라이브러리 값으로 덮는다(원소가 없으면 아무것도 안 한다).</summary>
    public static void SyncSlot(BeatClipLibrary library, BeatSlotRef slot)
    {
        var entry = library != null && slot.Alignment != null ? library.Find(slot.Alignment.LibraryEntryId) : null;
        if (entry == null) return;

        Undo.RecordObject(slot.Owner, "Sync Beat Clip");
        slot.Alignment.EditorCopyLibraryOwned(entry.Alignment, BeatClipAssign.UsesImpact(slot.Kind));

        float max = BeatClipAssign.MaxBeatsOf(library, slot.Alignment);
        if (slot.Alignment.Beats > 0f && max > 0f && slot.Alignment.Beats > max + 1e-4f) slot.Alignment.EditorSetBeats(max);

        EditorUtility.SetDirty(slot.Owner);
        AssetDatabase.SaveAssetIfDirty(slot.Owner);
    }

    /// <summary>연결 끊기 — 값은 그대로 두고 이후 동기화 대상에서 뺀다.</summary>
    public static void Unlink(BeatSlotRef slot)
    {
        if (slot.Alignment == null) return;

        Undo.RecordObject(slot.Owner, "Unlink Beat Clip");
        slot.Alignment.EditorUnlinkLibrary();
        EditorUtility.SetDirty(slot.Owner);
        AssetDatabase.SaveAssetIfDirty(slot.Owner);
    }

    private static void WarnIfDrifted()
    {
        var library = BeatClipAssign.FindLibrary();
        if (library == null) return;

        var drift = FindDrift(library);
        if (drift.Count == 0) return;

        int missing = drift.FindAll(d => d.Missing).Count;
        Debug.LogWarning(
            $"[BeatClip] 라이브러리와 어긋난 슬롯 {drift.Count - missing}개 · 삭제된 원소를 쓰는 슬롯 {missing}개 — " +
            "Pattern Studio › 박 라이브러리에서 모두 동기화하세요.", library);
    }
}
