using EnemySpace;
using NUnit.Framework;

public class ExploreBoutSequencerTests
{
    private static readonly int[] Attacks = { 3, 4, 3 };

    [Test]
    public void AllPerfectRunsAttacksBackToBack()
    {
        var s = new ExploreBoutSequencer(Attacks, 2, enemyFirst: false);

        var a = s.Next(false, 10);
        Assert.AreEqual(ExploreStepKind.Attack, a.Kind);
        Assert.AreEqual(0, a.Index);
        Assert.IsFalse(a.CanKill);

        Assert.AreEqual(1, s.Next(true, 7).Index);
        var last = s.Next(true, 3);
        Assert.AreEqual(2, last.Index);
        Assert.IsTrue(last.CanKill);

        Assert.AreEqual(ExploreStepKind.Done, s.Next(true, 0).Kind);
    }

    [Test]
    public void ImperfectInsertsEnemyPatternsInRotation()
    {
        var s = new ExploreBoutSequencer(Attacks, 2, enemyFirst: false);

        s.Next(false, 10);                                   // 공격 0
        var e0 = s.Next(false, 8);
        Assert.AreEqual(ExploreStepKind.EnemyAttack, e0.Kind);
        Assert.AreEqual(0, e0.Index);

        Assert.AreEqual(1, s.Next(false, 8).Index);          // 적 공격 뒤에는 결과와 무관하게 다음 공격
        var e1 = s.Next(false, 5);
        Assert.AreEqual(1, e1.Index);

        s.Next(false, 5);                                    // 공격 2
        var e2 = s.Next(false, 2);
        Assert.AreEqual(ExploreStepKind.EnemyAttack, e2.Kind);
        Assert.AreEqual(0, e2.Index);                        // 목록을 다 돌면 처음으로
    }

    [Test]
    public void EnemyFirstStartsWithEnemyPattern()
    {
        var s = new ExploreBoutSequencer(Attacks, 2, enemyFirst: true);
        Assert.AreEqual(ExploreStepKind.EnemyAttack, s.Next(false, 10).Kind);
        Assert.AreEqual(ExploreStepKind.Attack, s.Next(false, 10).Kind);
    }

    [Test]
    public void ResidualAfterAttacksRunOut()
    {
        var s = new ExploreBoutSequencer(Attacks, 0, enemyFirst: false);
        s.Next(false, 10);
        s.Next(true, 7);
        s.Next(true, 4);

        var r = s.Next(true, 1);                             // 잔여 1 → 2로 올림(ResidualSplit)
        Assert.AreEqual(ExploreStepKind.Residual, r.Kind);
        Assert.IsTrue(r.CanKill);
        Assert.GreaterOrEqual(r.NoteCount, 3);               // 쓸 수 있는 크기는 3·4뿐이라 가장 작은 3으로 올림
    }

    [Test]
    public void NoEnemyPatternsSkipsEnemyTurn()
    {
        var s = new ExploreBoutSequencer(Attacks, 0, enemyFirst: true);
        Assert.AreEqual(ExploreStepKind.Attack, s.Next(false, 10).Kind);
        Assert.AreEqual(ExploreStepKind.Attack, s.Next(false, 7).Kind);
    }

    [Test]
    public void NextBeatSnapsForwardOnGrid()
    {
        // 120 BPM(0.5초), 오프셋 0.1, 곡 위치 1.0, 최소 0.3초 뒤 → 1.3 이후 첫 박 = 1.6 → 0.6초
        Assert.AreEqual(0.6, ExploreBeat.DelayToNextBeat(1.0, 0.1, 0.5, 0.3), 1e-6);

        // 이미 박 위면 그 박
        Assert.AreEqual(0.5, ExploreBeat.DelayToNextBeat(1.1, 0.1, 0.5, 0.5), 1e-6);

        // 마디(4박) 단위
        Assert.AreEqual(1.1, ExploreBeat.DelayToNextBeat(1.0, 0.1, 0.5, 0.0, 4), 1e-6);
    }
}
