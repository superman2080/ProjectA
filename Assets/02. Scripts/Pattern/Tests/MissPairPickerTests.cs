using System.Collections.Generic;
using NUnit.Framework;
using PatternSpace;

/// <summary>
/// <see cref="MissPairPicker"/> 검증 — "지금까지 나온 짝과 다른 짝"이 바퀴 안과 바퀴 경계에서 둘 다 성립하는가.
/// </summary>
public class MissPairPickerTests
{
    [Test]
    public void EmptySetReturnsMinusOne()
    {
        Assert.AreEqual(-1, MissPairPicker.Next(0, new List<int>(), 0.5f));
    }

    [Test]
    public void SinglePairIsAlwaysZero()
    {
        var used = new List<int>();
        for (int i = 0; i < 5; i++)
            Assert.AreEqual(0, MissPairPicker.Next(1, used, 0.9f));
    }

    [Test]
    public void NoRepeatWithinRound()
    {
        var random = new System.Random(7);

        for (int trial = 0; trial < 50; trial++)
        {
            var used = new List<int>();
            var seen = new HashSet<int>();

            for (int i = 0; i < 4; i++)
                Assert.IsTrue(seen.Add(MissPairPicker.Next(4, used, (float)random.NextDouble())), "한 바퀴 안에서 같은 짝이 다시 나왔다");
        }
    }

    [Test]
    public void SamePairNeverTwiceInARow()
    {
        var random = new System.Random(11);
        var used = new List<int>();
        int previous = -1;

        for (int i = 0; i < 200; i++)
        {
            int pick = MissPairPicker.Next(3, used, (float)random.NextDouble());
            Assert.AreNotEqual(previous, pick, "같은 짝이 연달아 나왔다");
            previous = pick;
        }
    }

    [Test]
    public void TwoPairsAlternate()
    {
        var used = new List<int>();
        int previous = MissPairPicker.Next(2, used, 0f);

        for (int i = 0; i < 6; i++)
        {
            int next = MissPairPicker.Next(2, used, 0f);
            Assert.AreNotEqual(previous, next);
            previous = next;
        }
    }

    [Test]
    public void EveryPairAppearsWithinOneRound()
    {
        var used = new List<int>();
        var seen = new HashSet<int>();

        for (int i = 0; i < 5; i++)
            seen.Add(MissPairPicker.Next(5, used, 0.999f));

        Assert.AreEqual(5, seen.Count);
    }
}
