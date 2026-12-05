using System.Collections.Generic;
using System.Linq;
using ChartGen;
using PatternSpace;
using UnityEditor;

/// <summary>
/// 작업 흐름 단계마다 "지금 패턴에서 비었거나 어긋난 것"(docs/PatternStudio B-3).
/// <b>읽기만 한다</b> — 런타임이 실제로 하는 폴백을 글로 보여 줄 뿐 새 규칙을 만들지 않는다.
///
/// <para>결과를 캐시한다 — 사이드바가 매 GUI 프레임 여섯 단계를 다 묻고, 채보 스캔은 에셋 탐색이라 무겁다.
/// 패턴이 바뀌거나 창이 포커스를 얻거나 "다시 점검"을 누르면 <see cref="Invalidate"/>로 비운다.</para>
/// </summary>
public static class StudioChecks
{
    public readonly struct Issue
    {
        public readonly string Message;
        public readonly PatternStudioWindow.Page? GoTo;

        public Issue(string message, PatternStudioWindow.Page? goTo = null)
        {
            Message = message;
            GoTo = goTo;
        }
    }

    private static readonly Dictionary<(PatternStudioWindow.Page, Pattern), List<Issue>> cache =
        new Dictionary<(PatternStudioWindow.Page, Pattern), List<Issue>>();

    private static readonly List<Issue> None = new List<Issue>();

    public static void Invalidate() => cache.Clear();

    public static List<Issue> For(PatternStudioWindow.Page page, Pattern pattern)
    {
        if (pattern == null) return None;

        var key = (page, pattern);
        if (cache.TryGetValue(key, out var hit)) return hit;

        var list = new List<Issue>();
        switch (page)
        {
            case PatternStudioWindow.Page.ClipPrep: ClipPrep(pattern, list); break;
            case PatternStudioWindow.Page.PatternCreate: PatternCreate(pattern, list); break;
            case PatternStudioWindow.Page.Action: Action(pattern, list); break;
            case PatternStudioWindow.Page.Cut: Cut(pattern, list); break;
            case PatternStudioWindow.Page.Effect: Effect(pattern, list); break;
            case PatternStudioWindow.Page.Chart: Chart(pattern, list); break;
        }
        cache[key] = list;
        return list;
    }

    // ── 단계별 ──────────────────────────────────────────────────────────────

    private static void ClipPrep(Pattern p, List<Issue> list)
    {
        if (!p.HasCombo) return;

        for (int i = 0; i < p.AllData.Count; i++)
        {
            var clip = p.ComboVariantAt(i)?.clip?.Clip;
            if (clip == null) continue;

            if (!SlashPathAnalyzer.XzMatchesReference(clip))
                list.Add(new Issue($"노드 {i}: '{clip.name}'의 수평 이동 설정이 참조 클립과 다릅니다 — 제자리에서 재생되지 않을 수 있습니다.",
                                   PatternStudioWindow.Page.ClipPrep));
            if (!WeaponBoneBaker.HasWeaponCurves(clip))
                list.Add(new Issue($"노드 {i}: '{clip.name}'에 무기 본 커브가 없습니다 — 검 경로 분석·절단면 유도가 안 됩니다.",
                                   PatternStudioWindow.Page.WeaponBake));
        }
    }

    private static void PatternCreate(Pattern p, List<Issue> list)
    {
        int nodes = p.AllData.Count;
        int variants = p.EditorComboVariants.Count;
        if (variants == 0) return;

        if (variants != nodes)
            list.Add(new Issue($"콤보 클립 {variants}개 ≠ 노드 {nodes}개 — 모자란 노드는 키 베기, 남는 클립은 무시됩니다."));

        for (int i = 0; i < nodes; i++)
            if (p.ComboVariantAt(i) == null)
                list.Add(new Issue($"노드 {i}: 콤보 클립이 비었습니다 — 정타여도 그 키의 일반 베기가 나갑니다.",
                                   PatternStudioWindow.Page.Action));
    }

    private static void Action(Pattern p, List<Issue> list)
    {
        if (p.Attacker == EnemySpace.Attacker.Player && !p.IsMash && !p.HasDuelDistanceCurve)
            list.Add(new Issue($"거리 커브가 없습니다 — 기본 간격 1.5m{(p.DuelDistanceOffset != 0f ? $" + 보정 {p.DuelDistanceOffset:0.##}m" : "")}로 섭니다.",
                               PatternStudioWindow.Page.Action));

        if (p.Attacker == EnemySpace.Attacker.Enemy) DefenseNodeAttacks(p, list);

        // 커브 첫 키가 첫 노드보다 늦으면 그 전까지는 아직 이동 중이라 커브가 안 보이고 첫 베기들을 달리면서 친다.
        // 노드 시각은 채보마다 달라 동작 단계 미리보기의 기본값(120 BPM · 1박 간격)으로 어림한다.
        if (p.HasDuelDistanceCurve && p.Attacker == EnemySpace.Attacker.Player && !p.IsMash)
        {
            float firstNode = FirstNodeRelApprox(p);
            float start = p.DuelCurveStartTime(p.ToolNodeEndRel());
            if (start > firstNode + 1e-3f)
                list.Add(new Issue($"거리 커브 첫 키(t = {start:0.00})가 첫 노드(≈ {firstNode:0.00}, 120 BPM·1박 간격 가정)보다 늦습니다 — " +
                                   "그 전까지는 이동 중이라 커브가 안 보입니다.", PatternStudioWindow.Page.Action));
        }

        // 노드 경계에서 앞 커브와 뒤 커브 값이 다르면 런타임이 0.1초에 잇는다 — 의도한 단차인지 알게 한다.
        if (p.HasDuelDistanceCurve || p.HasDuelHeightCurve)
        {
            var ends = p.ToolNodeEndRel();
            for (int i = 0; i < ends.Length - 1; i++)
            {
                float gap = PatternSpace.DuelGap.BoundaryStep(p.NodeDuelCurves, ends, i, false, 1.5f, p.DuelDistanceOffset);
                float height = PatternSpace.DuelGap.BoundaryStep(p.NodeDuelCurves, ends, i, true, 0f, 0f);
                if (gap > PatternSpace.DuelGap.StepWarnThreshold || height > PatternSpace.DuelGap.StepWarnThreshold)
                    list.Add(new Issue($"노드 {i} → {i + 1} 경계에서 거리 {gap:0.00}m · 높이 {height:0.00}m 단차가 있습니다(120 BPM·1박 가정) — " +
                                       $"런타임은 {PatternSpace.DuelGap.NodeBlendDuration:0.0}초에 이어 줍니다.", PatternStudioWindow.Page.Action));
            }
        }

        if (!p.HasCombo) return;
        int last = p.AllData.Count - 1;
        for (int i = 0; i <= last; i++)
        {
            var v = p.ComboVariantAt(i);
            if (v == null || (v.enemyClip != null && v.enemyClip.IsUsable)) continue;

            // 마지막 노드의 적 클립은 처치될 때 사망 클립이다 — 비면 패턴의 EnemyDeath, 그것도 비면 사망 동작 없이 갈라진다.
            string message = i < last
                ? $"노드 {i}: 적 클립이 없습니다 — 키 세트의 기본 반응(맞는 동작)이 나옵니다."
                : p.EnemyDeath != null && p.EnemyDeath.IsUsable
                    ? $"노드 {i}(마지막): 적 클립이 없습니다 — 안 죽으면 기본 반응, 처치되면 패턴의 EnemyDeath가 나옵니다."
                    : $"노드 {i}(마지막): 적 클립이 없습니다 — 안 죽으면 기본 반응, 처치되면 사망 동작 없이 갈라집니다.";
            list.Add(new Issue(message, PatternStudioWindow.Page.Action));
        }
    }

    // 방어 패턴 — 노드마다 적이 벨 동작이 있는가(docs/DefenseNodeAttack D2). 런타임과 같은 순서: 노드 키의 적 공격 → 패턴 적 합(마지막은 EnemyAttack).
    private static void DefenseNodeAttacks(Pattern p, List<Issue> list)
    {
        string guid = AssetDatabase.FindAssets("t:KeySlashSet").FirstOrDefault();
        var set = guid != null ? AssetDatabase.LoadAssetAtPath<KeySlashSet>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        int last = p.AllData.Count - 1;

        // 패리(docs/InputVariety) — 패리 변주도 기본 패리도 없으면 Perfect여도 막기가 나간다. 폴백이 있으니 정보로만 알린다.
        bool defaultParry = set != null && set.EditorDefaultParryVariant.clip != null && set.EditorDefaultParryVariant.clip.IsUsable;
        if (set != null && !defaultParry)
        {
            var bare = p.AllData.Select(d => d.index).Distinct().Where(k => k >= 0 && k < KeySlashSet.KeyCount && set.EditorParryVariants(k).Count == 0)
                        .Select(k => (k + 1).ToString()).ToList();
            if (bare.Count > 0)
                list.Add(new Issue($"(정보) 키 {string.Join(", ", bare)}에 패리 변주도 세트 기본 패리도 없습니다 — 패리(정타 + Perfect)여도 막기 동작이 나갑니다(반격 대미지는 들어간다).",
                                   PatternStudioWindow.Page.Action));
        }

        for (int i = 0; i <= last; i++)
        {
            if (set != null && set.GuardEnemyClip(p, i) != null) continue;
            var fallback = i < last
                ? (i < p.EnemyExchangeClips.Count ? p.EnemyExchangeClips[i] : null)
                : p.EnemyAttack;
            if (fallback != null && fallback.IsUsable) continue;
            list.Add(new Issue($"노드 {i}(키 {p.AllData[i].index + 1}): 적이 베지 않습니다 — 키 세트 막기 변주의 적 클립과 " +
                               (i < last ? "패턴 적 합 칸" : "패턴 EnemyAttack") + "이 모두 비었습니다.",
                               PatternStudioWindow.Page.Action));
        }
    }

    private static void Cut(Pattern p, List<Issue> list)
    {
        if (p.HasCombo)
        {
            var last = p.ComboVariantAt(p.AllData.Count - 1);
            if (last != null && !last.HasBladePlanes)
                list.Add(new Issue("마지막 노드의 절단면이 없습니다 — 적의 기본 절단 세트로 갈라집니다.", PatternStudioWindow.Page.Cut));
            else if (last != null)
                CheckBakedSets(last, list);
            return;
        }

        if (p.Attacker == EnemySpace.Attacker.Player && !p.HasBladePlane)
            list.Add(new Issue("패턴 절단면이 없습니다 — 특별 처치 결정타가 적의 기본 절단 세트로 갈라집니다.",
                               PatternStudioWindow.Page.MeshSlice));
    }

    private static void Effect(Pattern p, List<Issue> list)
    {
        if (p.EffectCues == null || p.EffectCues.Count == 0)
        {
            list.Add(new Issue("이펙트·소리 큐가 없습니다 — 공용 임팩트음만 납니다.", PatternStudioWindow.Page.Effect));
            return;
        }

        // 결과 조건 큐가 성패가 정해지는 LastNode보다 이르면 재생되지 않는다 — Pattern.OnValidate와 같은 판정(가짜 시각의 순서만 본다).
        const float fakeStart = 0f, fakeFirst = 1f, fakeLast = 2f, fakeDeadline = 2.5f;
        for (int i = 0; i < p.EffectCues.Count; i++)
        {
            var cue = p.EffectCues[i];
            if (cue != null && cue.IsUsable && !cue.IsConditionValidForTiming)
                list.Add(new Issue($"이펙트 큐 {i}('{cue.Label}')는 타이밍 {cue.Timing}에 조건 {cue.Condition}입니다 — " +
                                   (cue.Timing == EffectTiming.NodeImpact ? "NodeImpact는 무관·정타·변칙타만 씁니다." : "정타·변칙타는 NodeImpact에서만 씁니다.") +
                                   " 재생되지 않습니다.", PatternStudioWindow.Page.Effect));
            if (cue == null || !cue.IsUsable || cue.IsEventDriven || !cue.NeedsOutcome) continue;

            float fired = cue.ResolveTime(fakeStart, fakeFirst, fakeLast, fakeDeadline, null, 0f);
            if (!cue.IsTimingValid(fired, fakeLast))
                list.Add(new Issue($"이펙트 큐 {i}('{cue.Label}')는 조건이 {cue.Condition}인데 성패가 정해지는 마지막 노드보다 이릅니다 — 재생되지 않습니다.",
                                   PatternStudioWindow.Page.Effect));
        }
    }

    /// <summary>
    /// 마지막 칼의 면이 정의마다 실제로 구워진 세트와 맞는가 — 안 맞으면 런타임은 가장 가까운 각도의 세트로 갈라진다
    /// (키 세트 굽기의 재사용 판정과 같은 문턱).
    /// </summary>
    private static void CheckBakedSets(KeySlashSet.Variant variant, List<Issue> list)
    {
        const float reuseThreshold = 15f, positionWeight = 60f;   // KeySlashToolWindow와 같은 값

        foreach (string guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
        {
            var def = AssetDatabase.LoadAssetAtPath<EnemySpace.EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (def == null || def.Prefab == null) continue;

            var planes = variant.PlanesFor(def);
            if (planes == null || planes.Length == 0) continue;

            bool matched = false;
            if (def.DeathSliceSets != null)
                foreach (var set in def.DeathSliceSets)
                    if (set != null && set.HasBakedBladePlane &&
                        SliceSpace.SliceMatch.ScoreSet(planes, set.MatchPlanes, positionWeight) <= reuseThreshold) { matched = true; break; }

            if (!matched)
                list.Add(new Issue($"{def.name}: 마지막 칼의 면으로 구운 세트가 없습니다 — 가장 가까운 각도의 세트로 갈라집니다. '절단 면 유도 · 굽기'를 다시 누르세요.",
                                   PatternStudioWindow.Page.Cut));
        }
    }

    /// <summary>동작 단계 미리보기 기본값(120 BPM · 1박 간격 · goodWindow 0.1)으로 어림한 첫 노드 시각(임팩트 기준).</summary>
    private static float FirstNodeRelApprox(Pattern p)
    {
        const float beat = 0.5f, goodWindow = 0.1f;
        int last = System.Math.Max(p.AllData.Count - 1, 0);
        return -(last * beat + goodWindow + p.ImpactOffset);
    }

    private static void Chart(Pattern p, List<Issue> list)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:SongChart"))
        {
            var chart = AssetDatabase.LoadAssetAtPath<SongChart>(AssetDatabase.GUIDToAssetPath(guid));
            if (chart?.entries == null) continue;
            foreach (var e in chart.entries)
                if (e != null && e.template == p) return;
        }
        list.Add(new Issue("이 패턴을 쓰는 채보가 없습니다.", PatternStudioWindow.Page.Chart));
    }
}
