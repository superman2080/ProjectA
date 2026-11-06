using System.Collections.Generic;
using NUnit.Framework;
using PatternSpace;
using UnityEngine;

/// <summary>
/// <see cref="SlashPath"/> 검증(docs/SlashPathAnalyzer 검증 기준 ①). 정답을 <b>만들어서</b> 아는 합성 궤적만 쓴다 —
/// 클립 이름의 방향 표기와 손으로 찍은 마크는 틀렸을 수 있어 정답으로 쓰지 않는다.
/// </summary>
public class SlashPathTests
{
    private const float Fps = 120f;
    private const float Rest = 0.3f;
    private const float SwingTime = 0.2f;

    private static SlashPath.Settings Flat
    {
        get
        {
            var s = SlashPath.Settings.Default;
            s.CenterHeight = 0f; // 합성 궤적은 골반 높이를 중심으로 만든다.
            return s;
        }
    }

    /// <summary>궤적 빌더 — 정지 / A→B 스윙(smoothstep, 중간에 최고 속도) 을 이어 붙인다.</summary>
    private sealed class Track
    {
        public readonly List<float> Times = new List<float>();
        public readonly List<Vector3> Tip = new List<Vector3>();
        private Vector3 at;

        public Track(Vector3 start) { at = start; }

        public float Now => Times.Count == 0 ? 0f : Times[Times.Count - 1];

        public Track Hold(float seconds)
        {
            int n = Mathf.RoundToInt(seconds * Fps);
            for (int i = 0; i < n; i++) Add(at);
            return this;
        }

        /// <param name="bulge">경로 중간을 이만큼 수직으로 휘게 한다(원호 근사).</param>
        public Track Swing(Vector3 to, float seconds, Vector3 bulge = default)
        {
            Vector3 from = at;
            int n = Mathf.RoundToInt(seconds * Fps);
            for (int i = 1; i <= n; i++)
            {
                float u = (float)i / n;
                float sm = u * u * (3f - 2f * u);
                Add(Vector3.Lerp(from, to, sm) + bulge * Mathf.Sin(Mathf.PI * sm));
            }
            at = to;
            return this;
        }

        private void Add(Vector3 p)
        {
            Times.Add(Times.Count / Fps);
            Tip.Add(p);
        }

        public SlashPath.Result Run(SlashPath.Settings s, Vector3[] pelvis = null) =>
            SlashPath.Analyze(Times.ToArray(), Tip.ToArray(), pelvis ?? new Vector3[Times.Count], s);
    }

    private static Vector3 Dir(float degrees) =>
        new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad), 0f);

    /// <summary>적 자리(정면) 깊이 — 칼질 판정의 전방 거리(<c>StrikeReach</c> 0.8m)를 넘는다.</summary>
    private static readonly Vector3 Front = Vector3.forward * 1f;

    /// <summary>중심을 지나는 대칭 스윙 — 중심 통과(= 임팩트 정답)는 스윙 정중앙이다.</summary>
    private static Track Through(float degrees, out float expectedImpact, float reach = 0.7f)
    {
        Vector3 d = Dir(degrees) * reach;
        var track = new Track(-d + Front).Hold(Rest);
        expectedImpact = track.Now + SwingTime * 0.5f;
        return track.Swing(d + Front, SwingTime).Hold(Rest);
    }

    [TestCase(0f, 6)]
    [TestCase(45f, 9)]
    [TestCase(90f, 8)]
    [TestCase(135f, 7)]
    [TestCase(180f, 4)]
    [TestCase(225f, 1)]
    [TestCase(270f, 2)]
    [TestCase(315f, 3)]
    public void StraightSwingKeyAndImpact(float degrees, int key)
    {
        var r = Through(degrees, out float expected).Run(Flat);

        Assert.AreEqual(1, r.Swings.Length);
        Assert.AreEqual(key, r.Key);
        Assert.AreEqual(expected, r.Impact, 1f / Fps);
        Assert.IsFalse(r.Swings[0].Fallback);
        Assert.IsFalse(r.Swings[0].SlowImpact);
    }

    [Test]
    public void StabIsKeyFiveAtFullExtension()
    {
        var track = new Track(new Vector3(0f, 0.05f, 0.2f)).Hold(Rest);
        track.Swing(new Vector3(0.02f, 0.07f, 0.95f), SwingTime);
        float fullExtension = track.Now;
        track.Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(5, r.Key);
        Assert.AreEqual(fullExtension, r.Impact, 1f / Fps);
    }

    [TestCase(0f, 6)]
    [TestCase(45f, 9)]
    [TestCase(90f, 8)]
    [TestCase(135f, 7)]
    [TestCase(180f, 4)]
    [TestCase(225f, 1)]
    [TestCase(270f, 2)]
    [TestCase(315f, 3)]
    public void ArcKeepsStraightKey(float degrees, int key)
    {
        Vector3 d = Dir(degrees) * 0.7f;
        Vector3 bulge = Vector3.Cross(Dir(degrees), Vector3.forward) * 0.3f + Vector3.forward * 0.3f;
        var r = new Track(-d + Front).Hold(Rest).Swing(d + Front, SwingTime, bulge).Hold(Rest).Run(Flat);

        Assert.AreEqual(key, r.Key);
        Assert.IsTrue(r.Swings[0].Strike);
    }

    [Test]
    public void TwoSwingsFirstIsExtra()
    {
        Vector3 a = Dir(0f) * 0.7f;
        var track = new Track(-a + Front).Hold(Rest);
        float first = track.Now + SwingTime * 0.5f;
        track.Swing(a + Front, SwingTime).Hold(Rest);
        float second = track.Now + SwingTime * 0.5f;
        track.Swing(-a + Front, SwingTime).Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(2, r.Swings.Length);
        Assert.AreEqual(6, r.Swings[0].Key);
        Assert.AreEqual(4, r.Key);
        Assert.AreEqual(second, r.Impact, 1f / Fps);
        Assert.AreEqual(1, r.Extras.Length);
        Assert.AreEqual(first, r.Extras[0], 1f / Fps);
    }

    [Test]
    public void WeakerLastStrikeIsStillTheImpact()
    {
        // QA BUG-1 — 연속 베기의 마지막 칼질이 첫 칼질의 절반 속도(SlashCombo · Swipe_DoubleTime 실측 0.4~0.6배).
        // 속도 비율로 거르면 회수 동작으로 버려진다. 적 자리를 지나므로 칼질이다.
        Vector3 a = Dir(225f) * 0.7f;
        var track = new Track(-a + Front).Hold(Rest);
        track.Swing(a + Front, SwingTime).Hold(Rest);
        float weak = track.Now + SwingTime;
        track.Swing(-a + Front, SwingTime * 2f).Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(2, r.Swings.Length);
        Assert.AreEqual(9, r.Key);
        Assert.AreEqual(weak, r.Impact, 1f / Fps);
        Assert.IsFalse(r.UsedSpeedRule);
    }

    [Test]
    public void FastSwingThatMissesTheFrontIsDroppedAndFlagged()
    {
        // 칼질 뒤 빠르지만 몸 옆(전방 0.2m)에서 도는 회수 — 적 자리를 안 지나므로 칼질이 아니다. 뒤에 뺀 것이 있으니 경고한다.
        Vector3 a = Dir(0f) * 0.7f;
        var track = new Track(-a + Front).Hold(Rest);
        float strike = track.Now + SwingTime * 0.5f;
        track.Swing(a + Front, SwingTime).Hold(Rest);
        track.Swing(-a + Vector3.forward * 0.2f, SwingTime).Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(1, r.Swings.Length);
        Assert.AreEqual(strike, r.Impact, 1f / Fps);
        Assert.AreEqual(1, r.Dropped.Length);
        Assert.IsTrue(r.DroppedAfterImpact);
    }

    [Test]
    public void NoFrontStrikeFallsBackToSpeedRule()
    {
        // 회전 베기처럼 칼끝이 몸 뒤(z 음수)에서 지나가는 클립 — 적 자리 칼질이 없으면 빠른 스윙으로 고른다.
        Vector3 a = Dir(0f) * 0.7f;
        Vector3 behind = Vector3.back * 0.5f;
        var track = new Track(-a + behind).Hold(Rest);
        float fast = track.Now + SwingTime * 0.5f;
        track.Swing(a + behind, SwingTime).Hold(Rest);
        track.Swing(a + behind + Vector3.up * 0.2f, 0.4f).Hold(Rest);

        var r = track.Run(Flat);

        Assert.IsTrue(r.UsedSpeedRule);
        Assert.AreEqual(1, r.Swings.Length);
        Assert.AreEqual(fast, r.Impact, 1f / Fps);
    }

    [Test]
    public void NoiseAndRootTravelDoNotChangeResult()
    {
        var clean = Through(225f, out float expected);
        int n = clean.Times.Count;

        var rng = new System.Random(7);
        var tip = new Vector3[n];
        var pelvis = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            // 돌진: 골반과 칼끝이 같이 0.5m 앞으로 + 옆으로 0.3m. 칼끝에만 ±1cm 흔들림.
            Vector3 root = new Vector3(0.3f, 0f, 0.5f) * (clean.Times[i] / clean.Now);
            Vector3 noise = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.02f;
            pelvis[i] = root;
            tip[i] = clean.Tip[i] + root + noise;
        }

        var r = SlashPath.Analyze(clean.Times.ToArray(), tip, pelvis, Flat);

        Assert.AreEqual(1, r.Key);
        Assert.AreEqual(expected, r.Impact, 2f / Fps);
    }

    [Test]
    public void MultipleSwingsLastIsImpactEarlierAreExtras()
    {
        Vector3 a = Dir(225f) * 0.7f;
        var track = new Track(-a + Front).Hold(Rest);
        float first = track.Now + SwingTime * 0.5f;
        track.Swing(a + Front, SwingTime).Hold(Rest);
        float second = track.Now + SwingTime * 0.5f;
        track.Swing(-a + Front, SwingTime).Hold(Rest);
        float third = track.Now + SwingTime * 0.5f;
        track.Swing(a + Front, SwingTime).Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(3, r.Swings.Length);
        Assert.IsTrue(r.IsMulti);
        Assert.AreEqual(1, r.Swings[0].Key);
        Assert.AreEqual(9, r.Swings[1].Key);
        Assert.AreEqual(1, r.Key);
        Assert.AreEqual(third, r.Impact, 1f / Fps);
        Assert.AreEqual(2, r.Extras.Length);
        Assert.AreEqual(first, r.Extras[0], 1f / Fps);
        Assert.AreEqual(second, r.Extras[1], 1f / Fps);
    }

    [Test]
    public void SwingThatNeverCrossesCenterFallsBackToPeakSpeed()
    {
        var track = new Track(new Vector3(0.4f, 0f, 0.5f)).Hold(Rest);
        float peak = track.Now + SwingTime * 0.5f;
        track.Swing(new Vector3(0.9f, 0f, 0.5f), SwingTime).Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(6, r.Key);
        Assert.IsTrue(r.Swings[0].Fallback);
        Assert.AreEqual(peak, r.Impact, 1f / Fps);
    }

    [Test]
    public void TeleportSpikeIsIgnored()
    {
        // 칼질 하나 + 그 뒤 한 샘플짜리 순간이동(1m 점프 = 120 m/s). 스파이크가 최대 속도를 부풀리면 칼질이 문턱 아래로 사라진다.
        var track = Through(225f, out float expected);
        Vector3 last = track.Tip[track.Tip.Count - 1];
        track.Tip[track.Tip.Count - 1] = last + Vector3.right;

        var r = track.Run(Flat);

        Assert.AreEqual(1, r.Swings.Length);
        Assert.AreEqual(1, r.Key);
        Assert.AreEqual(expected, r.Impact, 1f / Fps);
    }

    [Test]
    public void SlowRecoveryIsNotTheLastSwing()
    {
        // 빠른 칼질(1.4m / 0.2s) 뒤 느린 회수(0.6m / 0.3s, 최고 속도 비율 ≈ 0.29) — 판정 임팩트는 칼질 쪽이다.
        Vector3 a = Dir(225f) * 0.7f;
        var track = new Track(-a + Front).Hold(Rest);
        float strike = track.Now + SwingTime * 0.5f;
        track.Swing(a + Front, SwingTime).Hold(Rest).Swing(a + Front + Vector3.right * 0.6f, 0.3f).Hold(Rest);

        var r = track.Run(Flat);

        Assert.AreEqual(1, r.Swings.Length);
        Assert.AreEqual(1, r.Key);
        Assert.AreEqual(strike, r.Impact, 1f / Fps);
    }

    [Test]
    public void StillClipHasNoSwing()
    {
        var r = new Track(new Vector3(0.3f, 0.2f, 0.5f)).Hold(1f).Run(Flat);

        Assert.IsFalse(r.HasSwing);
        Assert.AreEqual(0, r.Key);
        Assert.AreEqual(0f, r.Impact);
    }

    [Test]
    public void SlowSwingBelowMinSpeedHasNoSwing()
    {
        // 0.2m를 1초에 = 최고 0.3m/s 남짓 — 칼질이 아니다.
        var r = new Track(Vector3.zero).Hold(Rest).Swing(new Vector3(0.2f, 0f, 0f), 1f).Hold(Rest).Run(Flat);

        Assert.IsFalse(r.HasSwing);
    }

    [TestCase(20f, 6)]
    [TestCase(25f, 9)]
    public void BoundaryAnglesAreDeterministicAndFlagged(float degrees, int key)
    {
        var r = Through(degrees, out _).Run(Flat);

        Assert.AreEqual(key, r.Key);
        Assert.IsTrue(r.Swings[0].NearBoundary);
    }

    [Test]
    public void ClearAngleIsNotFlagged()
    {
        var r = Through(0f, out _).Run(Flat);

        Assert.IsFalse(r.Swings[0].NearBoundary);
    }

    [Test]
    public void CenterHeightShiftsImpactForVerticalSwing()
    {
        // 위 → 아래 스윙. 중심을 골반 위 0.3m로 두면 칼끝이 그 높이를 먼저 지나므로 임팩트가 앞당겨진다.
        var flat = Through(270f, out float mid).Run(Flat);
        var raised = Through(270f, out _).Run(SlashPath.Settings.Default);

        Assert.AreEqual(mid, flat.Impact, 1f / Fps);
        Assert.Less(raised.Impact, flat.Impact);
    }
}
