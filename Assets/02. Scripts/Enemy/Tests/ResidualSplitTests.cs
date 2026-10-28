using System.Linq;
using EnemySpace;
using NUnit.Framework;

/// <summary>
/// <see cref="ResidualSplit"/> 검증 — 잔여 체력을 끼워 넣을 패턴 크기로 나누는 규칙.
/// </summary>
public class ResidualSplitTests
{
    private static readonly int[] Sizes = { 2, 3, 4, 5 };

    [Test]
    public void OneRoundsUpToTwo()
    {
        CollectionAssert.AreEqual(new[] { 2 }, ResidualSplit.Split(1, Sizes));
    }

    [Test]
    public void ExactSizeIsOnePattern()
    {
        CollectionAssert.AreEqual(new[] { 4 }, ResidualSplit.Split(4, Sizes));
        CollectionAssert.AreEqual(new[] { 2 }, ResidualSplit.Split(2, Sizes));
    }

    [Test]
    public void LargerThanMaxIsSplitWithoutAOne()
    {
        var parts = ResidualSplit.Split(7, Sizes);
        Assert.AreEqual(7, parts.Sum());
        Assert.IsFalse(parts.Contains(1));
        Assert.IsTrue(parts.All(p => Sizes.Contains(p)));
    }

    [Test]
    public void NeverLeavesALastPieceOfOne()
    {
        for (int owed = 1; owed <= 30; owed++)
        {
            var parts = ResidualSplit.Split(owed, Sizes);
            Assert.GreaterOrEqual(parts.Sum(), owed, $"owed {owed}");
            Assert.IsTrue(parts.All(p => p >= 2), $"owed {owed}");
        }
    }

    [Test]
    public void SparseSizesRoundUpInsteadOfFailing()
    {
        // 4만 있으면 6은 4 + 4(올림)
        var parts = ResidualSplit.Split(6, new[] { 4 });
        Assert.GreaterOrEqual(parts.Sum(), 6);
        Assert.IsTrue(parts.All(p => p == 4));

        // 3만 있으면 1은 3으로 올림
        CollectionAssert.AreEqual(new[] { 3 }, ResidualSplit.Split(1, new[] { 3 }));
    }

    [Test]
    public void EmptyCandidatesGiveNothing()
    {
        Assert.AreEqual(0, ResidualSplit.Split(3, new int[0]).Count);
        Assert.AreEqual(0, ResidualSplit.Split(0, Sizes).Count);
        Assert.AreEqual(0, ResidualSplit.Split(3, new[] { 1 }).Count); // 1노트 패턴은 후보가 아니다
    }
}
