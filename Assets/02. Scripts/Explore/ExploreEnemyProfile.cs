using System.Collections.Generic;
using EnemySpace;
using PatternSpace;
using UnityEngine;

/// <summary>
/// 탐색의 적 한 종류의 <b>전투 내용</b>(docs/ExploreCombat Step 4). 같은 종류의 적이 공유한다 —
/// 자리·시야·전투 구역처럼 그 자리에 딸린 값은 <see cref="ExploreEnemy"/>가 든다.
///
/// <para><b>체력은 저장하지 않는다</b>(<see cref="AttackNoteCount"/>에서 파생) — 패턴을 고치면 체력이 따라온다.</para>
/// </summary>
[CreateAssetMenu(menuName = "KatanaRush/Explore Enemy Profile", fileName = "ExploreEnemyProfile")]
public class ExploreEnemyProfile : ScriptableObject
{
    [Tooltip("겉모습 · 사망 절단 세트. 스테이지 적과 같은 자산을 쓴다.")]
    [SerializeField] private EnemyDefinition definition;

    [Tooltip("플레이어 공격 패턴(Attacker.Player). 이 순서대로 나오고, 노트 합이 체력이 된다.")]
    [SerializeField] private List<Pattern> attackPatterns = new List<Pattern>();

    [Tooltip("적 공격 패턴(Attacker.Enemy, 막기). 선공 첫 패턴과 Perfect가 아닐 때 끼어드는 패턴이며 차례로 돈다.")]
    [SerializeField] private List<Pattern> enemyAttackPatterns = new List<Pattern>();

    [Header("Timing (박 단위 — 탐색 BGM의 박)")]
    [Tooltip("노드 간격(박).")]
    [Min(0.25f)]
    [SerializeField] private float nodeGapBeats = 1f;

    [Tooltip("패턴 사이 최소 간격(박). 앞 패턴의 마지막 노드에서 잰다.")]
    [Min(0f)]
    [SerializeField] private float patternGapBeats = 2f;

    [Tooltip("다음 패턴 첫 노드까지의 최소 여유(초). 링 노출(0.5초)보다 커야 링이 처음부터 보인다.")]
    [Min(0.5f)]
    [SerializeField] private float leadSeconds = 1f;

    public EnemyDefinition Definition => definition;
    public IReadOnlyList<Pattern> AttackPatterns => attackPatterns;
    public IReadOnlyList<Pattern> EnemyAttackPatterns => enemyAttackPatterns;
    public float NodeGapBeats => nodeGapBeats;
    public float PatternGapBeats => patternGapBeats;
    public float LeadSeconds => leadSeconds;

    /// <summary>공격 패턴의 노트 합. 체력 = 이 값 × <c>EnemyDirector.MatchDamage</c>.</summary>
    public int AttackNoteCount
    {
        get
        {
            int sum = 0;
            foreach (var p in attackPatterns) if (p != null) sum += p.AllData.Count;
            return sum;
        }
    }

    /// <summary>시퀀서에 넘길 공격 패턴 노트 수 목록(빈 칸은 뺀다 — 인덱스는 <see cref="UsableAttacks"/>와 같다).</summary>
    public List<int> AttackNoteCounts()
    {
        var counts = new List<int>();
        foreach (var p in UsableAttacks()) counts.Add(p.AllData.Count);
        return counts;
    }

    public List<Pattern> UsableAttacks() => attackPatterns.FindAll(p => p != null);
    public List<Pattern> UsableEnemyAttacks() => enemyAttackPatterns.FindAll(p => p != null);

    private void OnValidate()
    {
        if (definition == null)
            Debug.LogWarning($"[ExploreEnemyProfile] '{name}'에 EnemyDefinition이 없습니다.", this);
        if (UsableAttacks().Count == 0)
            Debug.LogError($"[ExploreEnemyProfile] '{name}'에 공격 패턴이 없습니다 - 체력이 0이라 교전이 성립하지 않습니다.", this);

        foreach (var p in attackPatterns)
        {
            if (p == null) continue;
            if (p.Attacker != Attacker.Player || p.IsMash)
                Debug.LogError($"[ExploreEnemyProfile] '{name}' 공격 패턴 '{p.name}'은 Attacker.Player이고 연타가 아니어야 합니다.", this);
            if (p.EngagedCount > 1)
                Debug.LogWarning($"[ExploreEnemyProfile] '{name}' 공격 패턴 '{p.name}'은 다수 교전({p.EngagedCount}명) 패턴입니다 - 탐색 교전은 1:1이라 한 명만 상대합니다.", this);
        }

        foreach (var p in enemyAttackPatterns)
        {
            if (p == null) continue;
            if (p.Attacker != Attacker.Enemy)
                Debug.LogError($"[ExploreEnemyProfile] '{name}' 적 공격 패턴 '{p.name}'은 Attacker.Enemy여야 합니다.", this);
        }
    }
}
