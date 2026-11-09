using System.Collections.Generic;
using NUnit.Framework;
using PatternSpace;
using UnityEngine;

/// <summary>
/// <see cref="DuelGap"/> 검증.
///
/// <para>간격은 <b>화면에 그대로 보이는 값</b>이지만 경로가 조용히 갈린다 —
/// 커브가 없으면 상수(하한 있음), 있으면 커브값(하한 <b>없음</b>: 음수가 목적이다).
/// 커브는 노드마다 하나이고 키 시간은 그 노드가 끝나는 시각 기준이다(docs/DuelDistanceCurve/Plan_NodeDuelCurve).</para>
/// </summary>
public class DuelGapTests
{
    private const float Tolerance = 1e-4f;

    // 노드 셋, 0.5초 간격. 노드 끝 = -1, -0.5, 0(임팩트).
    private static readonly float[] Ends = { -1f, -0.5f, 0f };

    private static NodeDuelCurve Node(AnimationCurve distance, AnimationCurve height = null) =>
        new NodeDuelCurve { distance = distance ?? new AnimationCurve(), height = height ?? new AnimationCurve() };

    private static NodeDuelCurve Empty => Node(null);

    private static AnimationCurve Flat(float value) => AnimationCurve.Constant(-0.5f, 0f, value);

    /// <summary>커브가 없으면 기준 거리 + 패턴 보정(예전 상수 경로), 하한이 걸린다.</summary>
    [Test]
    public void ConstantPathWhenNoCurve()
    {
        Assert.AreEqual(1.6f, DuelGap.At(null, Ends, 0f, 1f, 0.6f), Tolerance);
        Assert.AreEqual(1.6f, DuelGap.At(new List<NodeDuelCurve> { Empty, Empty, Empty }, Ends, 0f, 1f, 0.6f), Tolerance);
        Assert.AreEqual(DuelGap.MinConstantGap, DuelGap.At(null, Ends, 0f, 1f, -5f), Tolerance);
        Assert.AreEqual(0f, DuelGap.HeightAt(null, Ends, 0f), Tolerance);
    }

    /// <summary>노드 i의 키 시간은 그 노드 끝 기준이다 — 노드 1 커브의 t = 0이 임팩트 기준 -0.5에 온다.</summary>
    [Test]
    public void NodeCurveIsKeyedToItsOwnEnd()
    {
        var curves = new List<NodeDuelCurve> { Empty, Node(AnimationCurve.Linear(-0.4f, 3f, 0f, 1f)), Empty };
        Assert.AreEqual(1f, DuelGap.At(curves, Ends, -0.5f, 1.5f, 0f), Tolerance);
        Assert.AreEqual(2f, DuelGap.At(curves, Ends, -0.7f, 1.5f, 0f), Tolerance);
    }

    /// <summary>커브 값에는 하한이 없다 — 음수(지나침)가 그대로 나온다.</summary>
    [Test]
    public void CurveValueIsNotClamped()
    {
        var curves = new List<NodeDuelCurve> { Empty, Empty, Node(AnimationCurve.Linear(-0.2f, 1f, 0.3f, -1.5f)) };
        Assert.AreEqual(-1.5f, DuelGap.At(curves, Ends, 0.5f, 1.5f, 0f), Tolerance);
    }

    /// <summary>구간 소유: 노드 i = (노드 i−1 끝, 노드 i 끝], 노드 0은 그 이전, 마지막은 그 이후.</summary>
    [Test]
    public void OwnerFollowsNodeEnds()
    {
        Assert.AreEqual(0, DuelGap.OwnerOf(Ends, -5f));
        Assert.AreEqual(0, DuelGap.OwnerOf(Ends, -1f));
        Assert.AreEqual(1, DuelGap.OwnerOf(Ends, -0.99f));
        Assert.AreEqual(1, DuelGap.OwnerOf(Ends, -0.5f));
        Assert.AreEqual(2, DuelGap.OwnerOf(Ends, -0.49f));
        Assert.AreEqual(2, DuelGap.OwnerOf(Ends, 5f));
        Assert.AreEqual(-1, DuelGap.OwnerOf(null, 0f));
    }

    /// <summary>빈 칸은 앞 노드 커브를 계속 읽는다(끝 값 홀드).</summary>
    [Test]
    public void EmptyNodeHoldsPreviousCurve()
    {
        var curves = new List<NodeDuelCurve> { Node(AnimationCurve.Linear(-0.5f, 3f, 0f, 2f)), Empty, Empty };
        Assert.AreEqual(2f, DuelGap.At(curves, Ends, -0.2f, 1.5f, 0f), Tolerance);
        Assert.AreEqual(2f, DuelGap.At(curves, Ends, 1f, 1.5f, 0f), Tolerance);
        Assert.IsTrue(DuelGap.HasDistance(curves));
        Assert.IsFalse(DuelGap.HasHeight(curves));
    }

    /// <summary>노드 0 칸이 비면 그 구간은 상수이고, 다음 커브로는 블렌드로 이어진다.</summary>
    [Test]
    public void EmptyFirstNodeUsesConstant()
    {
        var curves = new List<NodeDuelCurve> { Empty, Node(Flat(3f)), Empty };
        Assert.AreEqual(1.5f, DuelGap.At(curves, Ends, -2f, 1.5f, 0f), Tolerance);
        Assert.AreEqual(3f, DuelGap.At(curves, Ends, -0.7f, 1.5f, 0f), Tolerance);
    }

    /// <summary>경계 단차는 0.1초 동안 이어진다 — 직후엔 앞 값, 0.1초 뒤엔 뒤 값, 그 사이는 중간.</summary>
    [Test]
    public void BoundaryStepIsBlended()
    {
        var curves = new List<NodeDuelCurve> { Node(Flat(2f)), Node(Flat(1f)), Empty };
        Assert.AreEqual(2f, DuelGap.At(curves, Ends, -1f + 1e-6f, 1.5f, 0f), 1e-3f);
        float mid = DuelGap.At(curves, Ends, -1f + DuelGap.NodeBlendDuration * 0.5f, 1.5f, 0f);
        Assert.AreEqual(1.5f, mid, 1e-3f);
        Assert.AreEqual(1f, DuelGap.At(curves, Ends, -1f + DuelGap.NodeBlendDuration, 1.5f, 0f), Tolerance);
    }

    /// <summary>경계 단차 = 경계 순간의 뒤 커브 값 − 앞 커브 값. 빈 칸 경계는 0.</summary>
    [Test]
    public void BoundaryStepMeasuresJump()
    {
        var curves = new List<NodeDuelCurve> { Node(Flat(2f)), Node(Flat(1f)), Empty };
        Assert.AreEqual(1f, DuelGap.BoundaryStep(curves, Ends, 0, false, 1.5f, 0f), Tolerance);
        Assert.AreEqual(0f, DuelGap.BoundaryStep(curves, Ends, 1, false, 1.5f, 0f), Tolerance);
        Assert.AreEqual(0f, DuelGap.BoundaryStep(curves, Ends, 2, false, 1.5f, 0f), Tolerance);
    }

    /// <summary>단차가 없으면 블렌드는 아무 일도 안 한다 — 뒤 커브가 기울어 있어도 그 값 그대로다.</summary>
    [Test]
    public void BlendIsNoOpWithoutStep()
    {
        var flat = new List<NodeDuelCurve> { Node(Flat(2f)), Node(Flat(2f)), Empty };
        Assert.AreEqual(2f, DuelGap.At(flat, Ends, -0.97f, 1.5f, 0f), Tolerance);

        // 노드 1 커브가 경계(노드 기준 -0.5)에서 2로 시작해 1로 내려간다 — 앞 커브 끝 값과 같으니 단차 0.
        var sloped = new List<NodeDuelCurve> { Node(Flat(2f)), Node(AnimationCurve.Linear(-0.5f, 2f, 0f, 1f)), Empty };
        Assert.AreEqual(1.9f, DuelGap.At(sloped, Ends, -0.95f, 1.5f, 0f), Tolerance);
    }

    /// <summary>높이도 같은 구간 규칙을 탄다.</summary>
    [Test]
    public void HeightUsesSameRules()
    {
        var curves = new List<NodeDuelCurve> { Empty, Empty, Node(null, AnimationCurve.Linear(-0.4f, 0f, 0f, 1f)) };
        Assert.AreEqual(1f, DuelGap.HeightAt(curves, Ends, 0f), Tolerance);
        Assert.AreEqual(0f, DuelGap.HeightAt(curves, Ends, -0.8f), Tolerance);
        Assert.IsTrue(DuelGap.HasHeight(curves));
    }

    /// <summary>시작 시각 = 첫 거리 커브의 첫 키(노드 기준) — 노드 0이 아니면 그 구간이 열리는 시각보다 늦지 않다.</summary>
    [Test]
    public void StartTimeComesFromFirstCurve()
    {
        Assert.AreEqual(0f, DuelGap.StartTime(null, Ends), Tolerance);
        var first = new List<NodeDuelCurve> { Node(AnimationCurve.Linear(-0.3f, 2f, 0f, 1f)), Empty, Empty };
        Assert.AreEqual(-1.3f, DuelGap.StartTime(first, Ends), Tolerance);
        var later = new List<NodeDuelCurve> { Empty, Node(AnimationCurve.Linear(-0.2f, 2f, 0f, 1f)), Empty };
        Assert.AreEqual(-1f, DuelGap.StartTime(later, Ends), Tolerance);
    }

    /// <summary>끝 시각·뒤로 끝남은 마지막 구간을 그리는 커브(빈 칸이면 앞 노드 것)를 본다.</summary>
    [Test]
    public void EndUsesCurveDrawingLastSegment()
    {
        Assert.AreEqual(0f, DuelGap.EndTime(null, Ends), Tolerance);
        Assert.IsFalse(DuelGap.EndsBehind(null, Ends));

        var tail = new List<NodeDuelCurve> { Empty, Empty, Node(AnimationCurve.Linear(-0.2f, 1f, 0.35f, -1.5f)) };
        Assert.AreEqual(0.35f, DuelGap.EndTime(tail, Ends), Tolerance);
        Assert.IsTrue(DuelGap.EndsBehind(tail, Ends));

        var held = new List<NodeDuelCurve> { Empty, Node(AnimationCurve.Linear(-0.2f, 1f, 0.1f, -1f)), Empty };
        Assert.AreEqual(-0.4f, DuelGap.EndTime(held, Ends), Tolerance);
        Assert.IsTrue(DuelGap.EndsBehind(held, Ends));

        var back = new List<NodeDuelCurve> { Empty, Empty, Node(AnimationCurve.Linear(-0.2f, -1f, 0.3f, 1f)) };
        Assert.IsFalse(DuelGap.EndsBehind(back, Ends));
    }

    /// <summary>노드 끝 시각은 입력끼리의 차이다 — 마지막 노드 = 0.</summary>
    [Test]
    public void NodeEndRelFromTimes()
    {
        CollectionAssert.AreEqual(new[] { -1.5f, -0.5f, 0f }, DuelGap.NodeEndRelOf(new[] { 10f, 11f, 11.5f }));
        CollectionAssert.AreEqual(new[] { -1f, -0.5f, 0f }, DuelGap.EvenNodeEndRel(3, 0.5f));
    }

    /// <summary>
    /// 부호가 뒤집힌 축은 직전 축을 유지한다 — 관통 뒤 자리에서 다시 재면 180° 뒤집히기 때문.
    /// </summary>
    [Test]
    public void ResolveAxisKeepsPreviousWhenFlipped()
    {
        var previous = Vector3.forward;
        Assert.AreEqual(previous, DuelGap.ResolveAxis(new Vector3(0f, 0f, -3f), previous));
        Assert.AreEqual(Vector3.right, DuelGap.ResolveAxis(new Vector3(4f, 0f, 0f), Vector3.zero));
        Assert.AreEqual(Vector3.right, DuelGap.ResolveAxis(new Vector3(4f, 0f, 0f), Vector3.forward));
        Assert.AreEqual(Vector3.right, DuelGap.ResolveAxis(Vector3.zero, new Vector3(9f, 0f, 0f)));
        Assert.AreEqual(Vector3.forward, DuelGap.ResolveAxis(Vector3.zero, Vector3.zero));
    }
}
