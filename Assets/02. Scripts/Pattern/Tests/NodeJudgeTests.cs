using NUnit.Framework;
using PatternSpace;

/// <summary><see cref="NodeJudge"/> 검증(docs/NodeKindRefactor Step 1) — 판정 창 경계와 키 일치.</summary>
public class NodeJudgeTests
{
    private const float Perfect = 0.05f;
    private const float Good = 0.10f;

    [TestCase(0f, JudgementResult.Perfect)]
    [TestCase(0.05f, JudgementResult.Perfect)]
    [TestCase(0.0501f, JudgementResult.Good)]
    [TestCase(0.10f, JudgementResult.Good)]
    [TestCase(0.1001f, JudgementResult.Miss)]
    [TestCase(1f, JudgementResult.Miss)]
    public void TimingFollowsWindows(float delta, JudgementResult expected)
    {
        Assert.AreEqual(expected, NodeJudge.Timing(delta, Perfect, Good));
    }

    [TestCase(0f, true)]
    [TestCase(0.10f, true)]
    [TestCase(0.1001f, false)]
    public void WindowEdgeIsInclusive(float delta, bool inside)
    {
        Assert.AreEqual(inside, NodeJudge.InWindow(delta, Good));
    }

    [Test]
    public void WindowAndTimingAgree()
    {
        for (float d = 0f; d < 0.2f; d += 0.001f)
            Assert.AreEqual(NodeJudge.InWindow(d, Good), NodeJudge.Timing(d, Perfect, Good) != JudgementResult.Miss, $"delta {d}");
    }

    [TestCase(4, 4, true)]
    [TestCase(4, 5, false)]
    [TestCase(0, 8, false)]
    public void KeyMatchesOnlySameKey(int pressed, int expected, bool matched)
    {
        Assert.AreEqual(matched, NodeJudge.KeyMatches(pressed, expected));
    }
}
