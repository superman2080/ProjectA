using NUnit.Framework;
using PatternSpace;

/// <summary>
/// <see cref="ExchangePlayback"/> 검증 — 늦은 입력이 Impact를 예정 시각에 맞추는가, 못 맞추면 시작선을 자르는가.
/// </summary>
public class ExchangePlaybackTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void EarlyInputPlaysFromStart()
    {
        var plan = ExchangePlayback.Resolve(0.3f, 1.5f, -0.05f, 2.5f);
        Assert.AreEqual(0f, plan.SkipClip, Tolerance);
        Assert.AreEqual(1.5f, plan.StartSpeed, Tolerance);
        Assert.AreEqual(0f, plan.RestoreAfter, Tolerance);
    }

    [Test]
    public void LateInputCatchesUpSoImpactLandsOnSchedule()
    {
        // Impact까지 0.3 클립 초, 배속 1 → 예정 Impact = 노드 + 0.3초. 0.1초 늦으면 0.2초 안에 0.3을 → 1.5배.
        var plan = ExchangePlayback.Resolve(0.3f, 1f, 0.1f, 2.5f);
        Assert.AreEqual(0f, plan.SkipClip, Tolerance);
        Assert.AreEqual(1.5f, plan.StartSpeed, Tolerance);
        Assert.AreEqual(0.2f, plan.RestoreAfter, Tolerance);

        // 늦은 입력 시각 + 남은 시간 = 노드 + 예정 Impact
        Assert.AreEqual(0.3f, 0.1f + plan.RestoreAfter, Tolerance);
    }

    [Test]
    public void TooLateFallsBackToCuttingTheStart()
    {
        // Impact까지 0.05초뿐인데 0.1초 늦었다 — 이미 지났다.
        var plan = ExchangePlayback.Resolve(0.05f, 1f, 0.1f, 2.5f);
        Assert.AreEqual(0.1f, plan.SkipClip, Tolerance);
        Assert.AreEqual(1f, plan.StartSpeed, Tolerance);
        Assert.AreEqual(0f, plan.RestoreAfter, Tolerance);
    }

    [Test]
    public void CatchUpAboveCapFallsBackToCutting()
    {
        // 0.12 클립 초를 0.02초 안에 → 6배 > 상한 2.5
        var plan = ExchangePlayback.Resolve(0.12f, 1f, 0.1f, 2.5f);
        Assert.AreEqual(0.1f, plan.SkipClip, Tolerance);
        Assert.AreEqual(1f, plan.StartSpeed, Tolerance);
    }
}
