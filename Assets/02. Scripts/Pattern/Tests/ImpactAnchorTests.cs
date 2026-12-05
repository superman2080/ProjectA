using NUnit.Framework;
using PatternSpace;

/// <summary>
/// <see cref="ImpactAnchor"/> 검증. 지키는 것은 하나다 — <b>입력이 이르든 늦든 임팩트 프레임은 앵커에 온다</b>(docs/InputVariety D3·D4).
/// 클립: 트림 0.2~1.0초, 임팩트 0.6초, 저작 배속 1.
/// </summary>
public class ImpactAnchorTests
{
    private const float Tolerance = 1e-4f;
    private const float TrimStart = 0.2f, Impact = 0.6f, End = 1.0f;

    private static float ImpactAfter(float window, float toImpact, out float from, out float speed)
    {
        ImpactAnchor.Solve(TrimStart, Impact, End, 1f, window, toImpact, out from, out speed);
        return (Impact - from) / speed;
    }

    [Test]
    public void EarlyInputLandsOnAnchor()
    {
        // Perfect 창 안에서 0.05초 일찍 — 남은 시간 0.25초(리드 0.4초보다 짧다)
        Assert.AreEqual(0.25f, ImpactAfter(0.5f, 0.25f, out _, out _), Tolerance);
    }

    [Test]
    public void OnTimeInputLandsOnAnchor()
    {
        Assert.AreEqual(0.2f, ImpactAfter(0.5f, 0.2f, out _, out _), Tolerance);
    }

    [Test]
    public void LateInputStartsAtImpactFrame()
    {
        // 남은 시간이 0 이하 — 임팩트 프레임부터, 지금 닿는다.
        Assert.AreEqual(0f, ImpactAfter(0.5f, -0.03f, out float from, out _), Tolerance);
        Assert.AreEqual(Impact, from, Tolerance);
    }

    [Test]
    public void LeadShorterThanRemainingSlowsDownFromTrimStart()
    {
        // 남은 시간 0.8초 > 트림 시작→임팩트 0.4초 — 트림 시작에서 출발하고 배속을 내려도 앵커에 온다.
        Assert.AreEqual(0.8f, ImpactAfter(float.PositiveInfinity, 0.8f, out float from, out float speed), Tolerance);
        Assert.AreEqual(TrimStart, from, Tolerance);
        Assert.Less(speed, 1f);
    }

    [Test]
    public void TailFitsWindowAfterAnchor()
    {
        // 창 0.3초, 남은 시간 0.1초 — 꼬리(0.4초 클립)가 남은 0.2초 안에 끝나는 배속(2배)
        ImpactAfter(0.3f, 0.1f, out _, out float speed);
        Assert.AreEqual(2f, speed, Tolerance);
    }
}
