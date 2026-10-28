using NUnit.Framework;
using PatternSpace;
using UnityEngine;

/// <summary>
/// <see cref="ClipSequence"/> 검증 — 저작 초 환산과 압축 비율(1 미만 금지).
/// </summary>
public class ClipSequenceTests
{
    private const float Tolerance = 1e-4f;

    private static ClipAlignment Make(float startOffset, float duration, float impactTime, float speed)
    {
        var alignment = new ClipAlignment();
        alignment.EditorAssign(new AnimationClip(), startOffset, duration, impactTime, speed);
        return alignment;
    }

    /// <summary>배선이 없는 원소. 리스트에 섞여 있는 것이 정상 상태라 계산에서 빠져야 한다.</summary>
    private static ClipAlignment Empty()
    {
        var alignment = new ClipAlignment();
        alignment.EditorAssign(null, 0f, 1f, 0f, 1f);
        return alignment;
    }

    /// <summary>임팩트 스팬은 트림 시작 → 임팩트를 저작 배속으로 나눈 값이다.</summary>
    [Test]
    public void ImpactSpanUsesAuthoredSpeed()
    {
        // 트림 [0, 1.0], 임팩트 0.6 → 임팩트 스팬 0.6, 저작 배속 1.5 → 0.4초
        Assert.AreEqual(0.4f, ClipSequence.AuthoredImpactSpan(Make(0f, 1.0f, 0.6f, 1.5f)), Tolerance);
    }

    /// <summary>재생 길이는 <b>트림 전체</b>다 — ImpactTime을 보지 않는다(합·박 클립의 자연 길이).</summary>
    [Test]
    public void DurationUsesFullTrimNotImpactSpan()
    {
        // 임팩트가 0.2에 찍혀 있어도 길이는 트림 전체 0.8 / 배속 2 = 0.4초여야 한다.
        Assert.AreEqual(0.4f, ClipSequence.AuthoredDuration(Make(0f, 0.8f, 0.2f, 2f)), Tolerance);
    }

    /// <summary>창이 충분하면 저작 배속 그대로다(느리게 늘이지 않는다).</summary>
    [Test]
    public void ResolveRatioIsOneWhenWindowFits()
    {
        Assert.AreEqual(1f, ClipSequence.ResolveRatio(0.4f, 1.0f), Tolerance);
        Assert.AreEqual(1f, ClipSequence.ResolveRatio(0.4f, 0.4f), Tolerance);
        Assert.AreEqual(1f, ClipSequence.ResolveRatio(0f, 0.01f), Tolerance); // 재생할 것이 없으면 1
    }

    /// <summary>창이 절반이면 정확히 2배.</summary>
    [Test]
    public void ResolveRatioCompressesToFitWindow()
    {
        Assert.AreEqual(2f, ClipSequence.ResolveRatio(1.0f, 0.5f), Tolerance);
        Assert.AreEqual(4f, ClipSequence.ResolveRatio(1.2f, 0.3f), Tolerance);
    }

    /// <summary>배선이 없는 원소는 길이가 0이다.</summary>
    [Test]
    public void UnusableElementsAreZero()
    {
        Assert.AreEqual(0f, ClipSequence.AuthoredDuration(Empty()), Tolerance);
        Assert.AreEqual(0f, ClipSequence.AuthoredDuration(null), Tolerance);
        Assert.AreEqual(0f, ClipSequence.AuthoredImpactSpan(null), Tolerance);
    }
}
