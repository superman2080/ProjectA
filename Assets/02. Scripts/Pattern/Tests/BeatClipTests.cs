using NUnit.Framework;
using PatternSpace;

/// <summary>
/// <see cref="BeatClip"/> 검증. 지키는 것은 하나다 — <b>배속은 1 미만으로 내려가지 않는다</b>,
/// 그리고 툴이 허용하는 최대 박(<see cref="BeatClip.MaxBeats"/>)은 언제나 그 원칙을 만족한다.
/// </summary>
public class BeatClipTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void NaturalBeatsRoundTripsToSpeedOne()
    {
        // 0.72초 @120BPM = 1.44박 → 그 박이면 배속 1
        float natural = BeatClip.NaturalBeats(0.72f, 120f);
        Assert.AreEqual(1.44f, natural, Tolerance);
        Assert.AreEqual(1f, BeatClip.PlaySpeed(0.72f, natural, 120f), Tolerance);
    }

    [Test]
    public void FewerBeatsSpeedUp()
    {
        // 1.1초 @120BPM, 1.5박(0.75초) → 1.4667배
        Assert.AreEqual(1.1f / 0.75f, BeatClip.PlaySpeed(1.1f, 1.5f, 120f), Tolerance);
    }

    [Test]
    public void MoreBeatsNeverSlowDown()
    {
        // 클립보다 긴 박을 요구해도 배속은 1 — 늘이지 않는다.
        Assert.AreEqual(1f, BeatClip.PlaySpeed(0.5f, 4f, 120f), Tolerance);
        Assert.IsFalse(BeatClip.FitsAt(0.5f, 4f, 120f));
    }

    [Test]
    public void MaxBeatsFloorsToStepAndFits()
    {
        // 1.1초 @120BPM = 2.2박 → 0.25 단위 내림 2.0
        float max = BeatClip.MaxBeats(1.1f, 120f, 0.25f);
        Assert.AreEqual(2f, max, Tolerance);
        Assert.IsTrue(BeatClip.FitsAt(1.1f, max, 120f));
        Assert.GreaterOrEqual(BeatClip.PlaySpeed(1.1f, max, 120f), 1f);

        // 0.72초 = 1.44박 → 1.25
        Assert.AreEqual(1.25f, BeatClip.MaxBeats(0.72f, 120f, 0.25f), Tolerance);
    }

    [Test]
    public void ExactMultipleIsNotFlooredAway()
    {
        // 1.0초 @120BPM = 정확히 2박 — 부동소수점 오차로 1.75가 되면 안 된다.
        Assert.AreEqual(2f, BeatClip.MaxBeats(1.0f, 120f, 0.25f), Tolerance);
    }

    [Test]
    public void LessThanOneStepIsZero()
    {
        // 0.1초 @120BPM = 0.2박 < 0.25
        Assert.AreEqual(0f, BeatClip.MaxBeats(0.1f, 120f, 0.25f), Tolerance);
    }

    [Test]
    public void GuardsForUnknownBpmAndNoBeats()
    {
        Assert.AreEqual(0f, BeatClip.BeatSeconds(0f));
        Assert.AreEqual(0f, BeatClip.NaturalBeats(1f, 0f));
        Assert.AreEqual(1f, BeatClip.PlaySpeed(1f, 2f, 0f));
        Assert.AreEqual(1f, BeatClip.PlaySpeed(1f, 0f, 120f));
        Assert.IsTrue(BeatClip.FitsAt(1f, 0f, 60f));
    }

    [Test]
    public void MinBpmIsTheFitBoundary()
    {
        // 2박을 1.1초에 → 109.09 BPM 미만에서는 안 들어간다
        float minBpm = BeatClip.MinBpm(1.1f, 2f);
        Assert.IsTrue(BeatClip.FitsAt(1.1f, 2f, minBpm + 0.5f));
        Assert.IsFalse(BeatClip.FitsAt(1.1f, 2f, minBpm - 0.5f));
    }
}
