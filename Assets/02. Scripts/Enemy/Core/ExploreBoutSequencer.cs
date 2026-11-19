using System.Collections.Generic;

namespace EnemySpace
{
    /// <summary>탐색 교전에서 다음에 낼 것의 종류(docs/ExploreCombat Step 7).</summary>
    public enum ExploreStepKind
    {
        /// <summary>공격 패턴 목록의 <see cref="ExploreStep.Index"/>번.</summary>
        Attack,

        /// <summary>적 공격 패턴 목록의 <see cref="ExploreStep.Index"/>번(막기).</summary>
        EnemyAttack,

        /// <summary>남은 체력을 갚는 잔여 패턴 — 노드 수가 <see cref="ExploreStep.NoteCount"/>인 공격 패턴.</summary>
        Residual,

        /// <summary>더 낼 것이 없다(체력 0, 또는 갚을 패턴이 없다).</summary>
        Done,
    }

    /// <summary>탐색 교전의 한 걸음.</summary>
    public readonly struct ExploreStep
    {
        public readonly ExploreStepKind Kind;
        public readonly int Index;
        public readonly int NoteCount;

        /// <summary>이 패턴이 끝났을 때 체력이 0일 수 있는가 — <c>EnemyCue.killOnSuccess</c>로 실린다.</summary>
        public readonly bool CanKill;

        public ExploreStep(ExploreStepKind kind, int index, int noteCount, bool canKill)
        {
            Kind = kind;
            Index = index;
            NoteCount = noteCount;
            CanKill = canKill;
        }

        public static ExploreStep Done => new ExploreStep(ExploreStepKind.Done, -1, 0, false);
    }

    /// <summary>
    /// 탐색 교전 하나의 <b>패턴 순서</b>를 정한다. 순수 클래스다(테스트됨) — <c>Pattern</c>을 모르고 인덱스·노트 수만 다룬다.
    ///
    /// <list type="bullet">
    /// <item>적 선공이면 적 공격 패턴부터.</item>
    /// <item>공격 패턴을 <b>전부 Perfect 정타</b>로 끝내면 곧바로 다음 공격 패턴, 아니면 적 공격 패턴 하나가 끼어든 뒤 다음 공격.
    ///       끼어드는 적 공격 패턴은 목록을 차례로 돈다.</item>
    /// <item>공격 패턴을 다 썼는데 체력이 남으면 잔여 패턴(<see cref="ResidualSplit"/> — 스테이지 전투와 같은 규칙).</item>
    /// </list>
    /// </summary>
    public sealed class ExploreBoutSequencer
    {
        private readonly IReadOnlyList<int> attackNoteCounts;
        private readonly int enemyPatternCount;
        private readonly bool enemyFirst;

        private int nextAttack;
        private int nextEnemy;
        private bool started;
        private ExploreStepKind lastKind = ExploreStepKind.Done;

        public ExploreBoutSequencer(IReadOnlyList<int> attackNoteCounts, int enemyPatternCount, bool enemyFirst)
        {
            this.attackNoteCounts = attackNoteCounts ?? new List<int>();
            this.enemyPatternCount = enemyPatternCount < 0 ? 0 : enemyPatternCount;
            this.enemyFirst = enemyFirst;
        }

        /// <summary>
        /// 다음 걸음. 첫 호출은 앞 결과를 보지 않는다.
        /// </summary>
        /// <param name="lastAllPerfect">방금 끝난 패턴이 전부 Perfect 정타였는가. 적 공격 패턴 뒤에는 보지 않는다.</param>
        /// <param name="remainingNotes">남은 체력을 정타 노트 수로 환산한 값(<c>ceil(owed / matchDamage)</c>).</param>
        public ExploreStep Next(bool lastAllPerfect, int remainingNotes)
        {
            ExploreStep step;

            if (!started)
            {
                started = true;
                step = enemyFirst && enemyPatternCount > 0 ? TakeEnemy() : TakeAttack(remainingNotes);
            }
            else if (remainingNotes <= 0)
            {
                step = ExploreStep.Done;
            }
            else if (lastKind == ExploreStepKind.EnemyAttack)
            {
                step = TakeAttack(remainingNotes);
            }
            else
            {
                step = !lastAllPerfect && enemyPatternCount > 0 ? TakeEnemy() : TakeAttack(remainingNotes);
            }

            lastKind = step.Kind;
            return step;
        }

        private ExploreStep TakeEnemy()
        {
            int index = nextEnemy;
            nextEnemy = (nextEnemy + 1) % enemyPatternCount;
            return new ExploreStep(ExploreStepKind.EnemyAttack, index, 0, false);
        }

        private ExploreStep TakeAttack(int remainingNotes)
        {
            if (nextAttack < attackNoteCounts.Count)
            {
                int index = nextAttack++;
                return new ExploreStep(ExploreStepKind.Attack, index, attackNoteCounts[index],
                                       index == attackNoteCounts.Count - 1);
            }

            // 공격을 다 썼다 — 남은 만큼만 잔여로 갚는다. 매번 남은 값으로 다시 나눈다(변칙타가 섞이면 값이 바뀐다).
            var parts = ResidualSplit.Split(remainingNotes, attackNoteCounts);
            if (parts.Count == 0) return ExploreStep.Done;

            return new ExploreStep(ExploreStepKind.Residual, -1, parts[0], true);
        }
    }

    /// <summary>
    /// 흐르는 곡의 박 격자 계산. 순수 함수다(테스트됨) — <c>MusicPlayer.NextBeatTime</c>이 이것을 부른다.
    /// </summary>
    public static class ExploreBeat
    {
        /// <summary>
        /// 곡 위치 <paramref name="songPosition"/>(초)에서 <paramref name="earliestDelay"/>초 이후의 첫 박(또는 첫 단위)까지 남은 초.
        /// 박 격자는 <c>offset + k × beatLength × beatsPerUnit</c>이다.
        /// </summary>
        public static double DelayToNextBeat(double songPosition, double offset, double beatLength,
                                             double earliestDelay, int beatsPerUnit = 1)
        {
            if (beatLength <= 0) return earliestDelay < 0 ? 0 : earliestDelay;

            double unit = beatLength * (beatsPerUnit < 1 ? 1 : beatsPerUnit);
            double target = songPosition + (earliestDelay < 0 ? 0 : earliestDelay);
            double k = System.Math.Ceiling((target - offset) / unit - 1e-6);
            return offset + k * unit - songPosition;
        }
    }
}
