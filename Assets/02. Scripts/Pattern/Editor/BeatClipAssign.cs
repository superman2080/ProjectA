using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>박 클립을 쓰는 슬롯의 종류. 요구 속성(<see cref="BeatClipAssign.RoleFor"/>)과 동기화 대상을 정한다.</summary>
public enum BeatSlotKind
{
    PlayerExchange,
    EnemyExchange,
    MissPlayer,
    MissEnemy,
    Feint,

    // 임팩트 정렬 슬롯 — 라이브러리의 Start/Impact/End를 통째로 가져온다(속성으로 거르지 않는다).
    PlayerAttack,
    PlayerParry,
    EnemyAttack,
    EnemyHit,
    EnemyParry,
    EnemyDeath,
    MashPlayer,
    MashEnemy
}

/// <summary>박 클립 슬롯 하나 — 어느 에셋의 어느 <see cref="ClipAlignment"/>인가.</summary>
public readonly struct BeatSlotRef
{
    public readonly Object Owner;
    public readonly ClipAlignment Alignment;
    public readonly BeatSlotKind Kind;
    public readonly int Index;

    public BeatSlotRef(Object owner, ClipAlignment alignment, BeatSlotKind kind, int index)
    {
        Owner = owner;
        Alignment = alignment;
        Kind = kind;
        Index = index;
    }

    /// <summary>로그·목록용 이름. 예: <c>P_Zigzag3 · 합 [노드 1]</c>.</summary>
    public string Label => $"{(Owner != null ? Owner.name : "?")} · {BeatClipAssign.KindLabel(Kind, Index)}";
}

/// <summary>
/// 배정 도우미 — 슬롯이 요구하는 속성(공격/수비)으로 라이브러리를 걸러 고르고, 빈 칸을 한 번에 채운다.
/// <c>Pattern Action Editor</c>와 밀림 세트 인스펙터가 <b>같은 함수</b>를 부른다(Plan 1 D-6).
/// </summary>
public static class BeatClipAssign
{
    /// <summary>
    /// 슬롯이 요구하는 속성. <b>슬롯 + 그 패턴의 역할</b>로 정해진다 — 한 노드에서 두 배우의 속성은 언제나 반대다.
    /// 공격 패턴: 플레이어 합 = 공격 · 적 합 = 수비. 방어 패턴은 그 반대. 밀림 짝(플레이어 수비 · 적 공격)과
    /// 견제(공격)는 역할과 무관하다.
    /// </summary>
    public static BeatClipRole RoleFor(BeatSlotKind kind, EnemySpace.Attacker attacker)
    {
        bool defense = attacker == EnemySpace.Attacker.Enemy;

        return kind switch
        {
            BeatSlotKind.PlayerExchange => defense ? BeatClipRole.Defense : BeatClipRole.Attack,
            BeatSlotKind.EnemyExchange => defense ? BeatClipRole.Attack : BeatClipRole.Defense,
            BeatSlotKind.MissPlayer => BeatClipRole.Defense,
            BeatSlotKind.MissEnemy => BeatClipRole.Attack,
            BeatSlotKind.Feint => BeatClipRole.Attack,
            _ => BeatClipRole.Unassigned // 정렬 슬롯은 속성으로 거르지 않는다 — 라이브러리 전체에서 고른다
        };
    }

    /// <summary>
    /// 이 슬롯이 임팩트를 쓰는가(정렬 슬롯 · 연타 타격). 그렇다면 라이브러리의 Impact까지 슬롯에 복사·동기화한다.
    /// 합·밀림·견제는 정렬 대상이 아니라 Impact를 비운다.
    /// </summary>
    public static bool UsesImpact(BeatSlotKind kind) => kind != BeatSlotKind.Feint;

    /// <summary>
    /// 임팩트 정렬 슬롯인가(결정타 · 적 리액션 · 연타 타격). 배속을 임팩트가 정하므로 박을 쓰지 않는다.
    /// 합·밀림은 Impact를 쓰되(늦은 입력 따라잡기) 길이는 박이다.
    /// </summary>
    public static bool IsAligned(BeatSlotKind kind) => kind >= BeatSlotKind.PlayerAttack;

    public static string RoleLabel(BeatClipRole role) => role switch
    {
        BeatClipRole.Both => "공격·수비",
        BeatClipRole.Attack => "공격",
        BeatClipRole.Defense => "수비",
        _ => "미지정"
    };

    public static string KindLabel(BeatSlotKind kind, int index) => kind switch
    {
        BeatSlotKind.PlayerExchange => $"합 [노드 {index}]",
        BeatSlotKind.EnemyExchange => $"적 합 [노드 {index}]",
        BeatSlotKind.MissPlayer => $"밀림 짝 [{index}] 플레이어",
        BeatSlotKind.MissEnemy => $"밀림 짝 [{index}] 적",
        BeatSlotKind.Feint => "견제",
        BeatSlotKind.MashPlayer => $"연타 타격 [{index}]",
        BeatSlotKind.MashEnemy => $"연타 리액션 [{index}]",
        _ => kind.ToString()
    };

    /// <summary>프로젝트의 라이브러리(첫 번째). 없으면 null.</summary>
    public static BeatClipLibrary FindLibrary()
    {
        string guid = AssetDatabase.FindAssets("t:BeatClipLibrary").FirstOrDefault();
        return guid == null ? null : AssetDatabase.LoadAssetAtPath<BeatClipLibrary>(AssetDatabase.GUIDToAssetPath(guid));
    }

    /// <summary>
    /// 그 속성의 원소들(이름순). <paramref name="role"/>이 <c>Unassigned</c>면 거르지 않는다(정렬 슬롯 — 전체).
    /// 그 외에는 미지정 원소가 안 나온다.
    /// </summary>
    public static List<BeatClipEntry> Candidates(BeatClipLibrary library, BeatClipRole role)
    {
        if (library == null) return new List<BeatClipEntry>();

        return library.Entries
            .Where(e => e != null && (role == BeatClipRole.Unassigned || e.Serves(role)) && e.Alignment != null && e.Alignment.IsUsable)
            .OrderBy(e => e.DisplayName)
            .ToList();
    }

    /// <summary>원소의 최대 박(라이브러리 기준 BPM).</summary>
    public static float MaxBeatsOf(BeatClipLibrary library, ClipAlignment alignment) =>
        BeatClip.MaxBeats(ClipSequence.AuthoredDuration(alignment), library != null ? library.ReferenceBpm : 120f,
                          library != null ? library.BeatStep : BeatClip.DefaultStep);

    /// <summary>
    /// 고르기 팝업 — 그 속성의 원소만, 이름 옆에 최대 박을 붙여 보인다. 고른 원소를 돌려주고 안 바뀌었으면 null.
    /// 지금 슬롯이 연결된 원소가 목록에 없으면(속성이 다르거나 삭제) 맨 앞에 그 사실을 보인다.
    /// </summary>
    public static BeatClipEntry Popup(string label, BeatClipLibrary library, BeatClipRole role, string currentId)
    {
        var candidates = Candidates(library, role);

        var names = new List<string> { candidates.Count == 0 ? $"({(role == BeatClipRole.Unassigned ? "라이브러리" : RoleLabel(role))} 원소 없음)" : "— 고르기 —" };
        foreach (var entry in candidates)
        {
            // 같은 클립의 원소가 여럿이면(복제 — 트림만 다르다) 트림 시작으로 구분한다.
            bool twin = candidates.Count(c => c.Alignment.Clip == entry.Alignment.Clip) > 1;
            string trim = twin ? $" [{entry.Alignment.StartOffset:0.00}~]" : string.Empty;
            names.Add($"{entry.DisplayName}{trim}  (최대 {FormatBeats(MaxBeatsOf(library, entry.Alignment))}박)");
        }

        int current = 0;
        for (int i = 0; i < candidates.Count; i++)
            if (candidates[i].Id == currentId) current = i + 1;

        int picked = EditorGUILayout.Popup(new GUIContent(label, role == BeatClipRole.Unassigned ? "라이브러리 전체" : $"요구 속성: {RoleLabel(role)}"),
                                           current, names.ToArray());
        return picked > 0 && picked != current ? candidates[picked - 1] : null;
    }

    public static string FormatBeats(float beats) => beats > 0f ? beats.ToString("0.##") : "-";

    /// <summary>
    /// 빈 칸 채우기 — 비어 있는 칸만, 그 속성의 원소 중에서 <b>무작위</b>로 채운다(채워진 칸은 안 덮는다).
    /// 노드 간격(<paramref name="gapBeats"/>)을 배속 ≥ 1로 꽉 채우는 원소가 먼저 후보이고, 없으면 최대 박이 큰 것.
    /// 한 번 안에서는 같은 원소를 겹쳐 쓰지 않는다(모자라면 그때만 다시 쓴다).
    /// </summary>
    /// <returns>채운 칸 수. <paramref name="shortSlots"/>에는 박을 다 못 채운 칸의 인덱스가 담긴다.</returns>
    public static int FillEmpty(Object owner, IList<ClipAlignment> slots, BeatClipRole role, float gapBeats,
                                BeatClipLibrary library, List<int> shortSlots = null)
    {
        shortSlots?.Clear();
        if (owner == null || slots == null || library == null) return 0;

        var candidates = Candidates(library, role);
        if (candidates.Count == 0) return 0;

        Undo.RecordObject(owner, "Fill Beat Clips");

        var used = new HashSet<string>();
        int filled = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot == null || slot.IsUsable) continue;

            var pick = PickRandom(candidates, used, library, gapBeats);
            used.Add(pick.Id);

            float max = MaxBeatsOf(library, pick.Alignment);
            float beats = gapBeats > 0f ? Mathf.Min(gapBeats, max) : pick.Alignment.Beats;
            slot.EditorLinkToLibrary(pick.Alignment, pick.Id, beats, keepImpact: true);

            if (gapBeats > 0f && max < gapBeats) shortSlots?.Add(i);
            filled++;
        }

        if (filled > 0) EditorUtility.SetDirty(owner);
        return filled;
    }

    private static BeatClipEntry PickRandom(List<BeatClipEntry> candidates, HashSet<string> used, BeatClipLibrary library, float gapBeats)
    {
        // 우선순위: 안 쓴 것 중 박을 채우는 것 → 안 쓴 것 중 가장 긴 것 → (전부 썼으면) 같은 순서로 다시
        var fresh = candidates.Where(c => !used.Contains(c.Id)).ToList();
        var pool = fresh.Count > 0 ? fresh : candidates;

        var fitting = gapBeats > 0f ? pool.Where(c => MaxBeatsOf(library, c.Alignment) >= gapBeats - 1e-4f).ToList() : pool;
        if (fitting.Count > 0) return fitting[Random.Range(0, fitting.Count)];

        float longest = pool.Max(c => MaxBeatsOf(library, c.Alignment));
        var longestPool = pool.Where(c => Mathf.Approximately(MaxBeatsOf(library, c.Alignment), longest)).ToList();
        return longestPool[Random.Range(0, longestPool.Count)];
    }

    /// <summary>
    /// 라이브러리 원소를 슬롯 하나에 배정한다(팝업에서 고른 경우). 박은 지금 값을 유지하되 새 원소의 최대 박으로 클램프하고,
    /// 지금 박이 없으면 원소의 지정 박을 쓴다.
    /// </summary>
    public static void Assign(Object owner, ClipAlignment slot, BeatClipEntry entry, BeatClipLibrary library, bool keepImpact = true)
    {
        if (owner == null || slot == null || entry == null) return;

        Undo.RecordObject(owner, "Assign Beat Clip");

        float max = MaxBeatsOf(library, entry.Alignment);
        float beats = slot.Beats > 0f ? slot.Beats : entry.Alignment.Beats;
        if (max > 0f) beats = Mathf.Min(beats, max);

        slot.EditorLinkToLibrary(entry.Alignment, entry.Id, beats, keepImpact);
        EditorUtility.SetDirty(owner);
    }

    // ─────────────────────────── 슬롯 열거 ───────────────────────────

    /// <summary>패턴 하나의 라이브러리 연결 대상 슬롯 전부(정렬 슬롯 · 합 두 리스트 · 견제 · 연타 타격).</summary>
    public static IEnumerable<BeatSlotRef> SlotsOf(Pattern pattern)
    {
        if (pattern == null) yield break;

        yield return new BeatSlotRef(pattern, pattern.PlayerAttack, BeatSlotKind.PlayerAttack, 0);
        yield return new BeatSlotRef(pattern, pattern.PlayerParry, BeatSlotKind.PlayerParry, 0);
        yield return new BeatSlotRef(pattern, pattern.EnemyAttack, BeatSlotKind.EnemyAttack, 0);
        yield return new BeatSlotRef(pattern, pattern.EnemyHit, BeatSlotKind.EnemyHit, 0);
        yield return new BeatSlotRef(pattern, pattern.EnemyParry, BeatSlotKind.EnemyParry, 0);
        yield return new BeatSlotRef(pattern, pattern.EnemyDeath, BeatSlotKind.EnemyDeath, 0);

        for (int i = 0; i < pattern.MashStrikes.Count; i++)
        {
            var strike = pattern.MashStrikes[i];
            if (strike == null) continue;
            yield return new BeatSlotRef(pattern, strike.PlayerClip, BeatSlotKind.MashPlayer, i);
            yield return new BeatSlotRef(pattern, strike.EnemyReaction, BeatSlotKind.MashEnemy, i);
        }

        for (int i = 0; i < pattern.PlayerExchangeClips.Count; i++)
            yield return new BeatSlotRef(pattern, pattern.PlayerExchangeClips[i], BeatSlotKind.PlayerExchange, i);

        for (int i = 0; i < pattern.EnemyExchangeClips.Count; i++)
            yield return new BeatSlotRef(pattern, pattern.EnemyExchangeClips[i], BeatSlotKind.EnemyExchange, i);

        yield return new BeatSlotRef(pattern, pattern.EnemyFeint, BeatSlotKind.Feint, 0);
    }

    /// <summary>밀림 세트 하나의 슬롯 전부.</summary>
    public static IEnumerable<BeatSlotRef> SlotsOf(ExchangeMissSet set)
    {
        if (set == null) yield break;

        for (int i = 0; i < set.Count; i++)
        {
            var pair = set.PairAt(i);
            if (pair == null) continue;

            yield return new BeatSlotRef(set, pair.Player, BeatSlotKind.MissPlayer, i);
            yield return new BeatSlotRef(set, pair.Enemy, BeatSlotKind.MissEnemy, i);
        }
    }

    /// <summary>프로젝트의 모든 패턴·밀림 세트의 박 클립 슬롯.</summary>
    public static IEnumerable<BeatSlotRef> AllSlots()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Pattern"))
        {
            var pattern = AssetDatabase.LoadAssetAtPath<Pattern>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (var slot in SlotsOf(pattern)) yield return slot;
        }

        foreach (string guid in AssetDatabase.FindAssets("t:ExchangeMissSet"))
        {
            var set = AssetDatabase.LoadAssetAtPath<ExchangeMissSet>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (var slot in SlotsOf(set)) yield return slot;
        }
    }
}
