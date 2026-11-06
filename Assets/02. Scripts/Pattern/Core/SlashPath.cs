using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 칼끝 궤적 → 스윙 · 방향(키패드 1~9) · 임팩트 시각(docs/SlashPathAnalyzer). 에디터 툴 전용 계산이고 런타임은 안 부른다.
    ///
    /// <para><b>좌표는 캐릭터 프레임</b>이다 — x = 오른쪽, y = 위, z = 앞(적 쪽). 카메라가 플레이어 등 뒤에 있으므로
    /// (x, y) 평면이 곧 화면이다. 칼끝에서 골반을 빼서 쓴다 — 돌진·옆걸음(루트 이동)이 칼의 방향에 섞이지 않게.</para>
    ///
    /// <para><b>키 = 칼이 끝나는 방향</b>(KeySlashSet 규약): 1 = 우상 → 좌하, 9 = 좌하 → 우상, 5 = 찌르기.</para>
    ///
    /// <para>Unity 씬·에셋을 모른다 — 점열만 받으므로 합성 궤적으로 정답을 알고 테스트한다.</para>
    /// </summary>
    public static class SlashPath
    {
        /// <summary>판정 노브. 기본값은 <see cref="Default"/>.</summary>
        [Serializable]
        public struct Settings
        {
            /// <summary>스윙 문턱 = 클립 최대 칼끝 속도 × 이 비율.</summary>
            public float SwingThreshold;
            /// <summary>
            /// 이보다 짧은 스윙 구간은 버린다(초). 실측 빠른 칼질은 문턱 이상 구간이 0.03~0.05초뿐이다(SlashCombo · Stab_5) —
            /// 길게 잡으면 진짜 칼질이 사라진다. 한 칸 스파이크는 <see cref="TeleportRatio"/>가 따로 거른다.
            /// </summary>
            public float MinSwingDuration;
            /// <summary>클립 최대 칼끝 속도가 이 미만이면 스윙 없음(m/s).</summary>
            public float MinTipSpeed;
            /// <summary>
            /// 한 샘플 구간의 속도가 양옆 구간의 이 배수를 넘으면 칼질이 아니라 순간이동(커브 불연속 · 루프 경계)으로 보고 0으로 친다.
            /// <b>절대 속도로 가르면 안 된다</b> — 실측 칼끝은 진짜 칼질에서도 60~130 m/s가 나온다. 순간이동은 이웃이 거의 0인데
            /// 한 칸만 튀는 것이다(실측 클립 끝 277 m/s, 이웃 1 m/s). 그대로 두면 최대 속도가 부풀어 진짜 스윙이 문턱 아래로 사라진다.
            /// 0 이하면 거르지 않는다.
            /// </summary>
            public float TeleportRatio;
            /// <summary>
            /// <b>폴백 규칙</b> — 적 자리를 지나는 칼질(<see cref="StrikeReach"/>·<see cref="StrikeRadius"/>)이 하나도 없을 때만 쓴다.
            /// 그때는 최고 속도가 클립 최대의 이 비율 이상인 스윙만 칼질로 본다(회전 베기처럼 칼끝이 몸 뒤에서 지나가는 클립).
            /// </summary>
            public float MainSwingRatio;
            /// <summary>
            /// 칼질 판정 ① — 임팩트 순간 칼끝이 골반에서 이만큼(m) 앞에 있어야 한다(적은 정면에 선다).
            /// <b>속도 비율로는 칼질과 회수를 못 가른다</b>(QA BUG-1): 연속 베기의 마지막 칼질이 첫 칼질의 0.4~0.6배라
            /// 비율 문턱이 그것을 회수 동작으로 버렸다(SlashCombo · Swipe_DoubleTime). 회수 동작은 느려서가 아니라
            /// <b>적 자리를 안 지나서</b> 칼질이 아니다.
            /// </summary>
            public float StrikeReach;
            /// <summary>칼질 판정 ② — 임팩트 순간 칼끝이 몸 중심선에서 이 거리(m, 화면 평면) 안이어야 한다.</summary>
            public float StrikeRadius;
            /// <summary>칼질 판정 ③ — 최고 속도가 클립 최대의 이 비율 이상이어야 한다(잔동작 거르기).</summary>
            public float StrikeMinRatio;
            /// <summary>평면 이동 &lt; 이 비율 × 전방 이동이면 찌르기(5).</summary>
            public float StabRatio;
            /// <summary>몸 중심선 높이(골반 기준 m). 칼끝이 이 점을 지나는 순간이 임팩트다.</summary>
            public float CenterHeight;
            /// <summary>임팩트 순간 속도가 스윙 최대의 이 비율 미만이면 '느린 임팩트' 경고.</summary>
            public float SlowImpactRatio;
            /// <summary>진행 각도가 45° 구간 경계에서 이 각도(°) 안이면 '경계 방향' 경고.</summary>
            public float BoundaryMargin;

            public static Settings Default => new Settings
            {
                SwingThreshold = 0.35f,
                MinSwingDuration = 0.02f,
                MinTipSpeed = 2f,
                TeleportRatio = 5f,
                MainSwingRatio = 0.7f,
                StrikeReach = 0.8f,
                StrikeRadius = 0.5f,
                StrikeMinRatio = 0.4f,
                StabRatio = 0.5f,
                CenterHeight = 0.3f,
                SlowImpactRatio = 0.5f,
                BoundaryMargin = 7.5f,
            };
        }

        /// <summary>스윙 하나 — 칼끝 속도가 문턱 이상인 연속 구간.</summary>
        public struct Swing
        {
            public int StartIndex, EndIndex;
            public float StartTime, EndTime;
            /// <summary>키패드 1~9.</summary>
            public int Key;
            /// <summary>화면 진행 각도(°, 0 = 오른쪽, 반시계). 찌르기면 의미 없다.</summary>
            public float Angle;
            public float Impact;
            public float PeakSpeed, ImpactSpeed;
            /// <summary>중심선을 안 지나 속도 최대 프레임으로 대신했다.</summary>
            public bool Fallback;
            public bool SlowImpact;
            public bool NearBoundary;
            /// <summary>임팩트 순간 칼끝의 전방 거리(m, 골반 기준).</summary>
            public float Reach;
            /// <summary>임팩트 순간 칼끝과 몸 중심선의 거리(m, 화면 평면).</summary>
            public float Offset;
            /// <summary>적 자리를 지나는 칼질인가(<see cref="Settings.StrikeReach"/> 등).</summary>
            public bool Strike;
        }

        public sealed class Result
        {
            public Swing[] Swings = Array.Empty<Swing>();
            /// <summary>대표 키(마지막 스윙). 0 = 스윙 없음.</summary>
            public int Key;
            /// <summary>판정 임팩트(마지막 스윙). 스윙 없으면 0.</summary>
            public float Impact;
            /// <summary>앞선 스윙들의 임팩트(오름차순).</summary>
            public float[] Extras = Array.Empty<float>();
            /// <summary>칼질로 안 본 스윙(준비·회수 등). 썸네일이 옅게 그리고, 경고가 본다.</summary>
            public Swing[] Dropped = Array.Empty<Swing>();
            /// <summary>
            /// 판정 임팩트 <b>뒤에</b> 칼질 아닌 것으로 뺀 빠른 스윙이 있다 — 그것이 진짜 마지막 칼질일 수 있으니 눈으로 본다.
            /// </summary>
            public bool DroppedAfterImpact;
            /// <summary>적 자리를 지나는 칼질이 없어 속도 비율(<see cref="Settings.MainSwingRatio"/>)로 골랐다.</summary>
            public bool UsedSpeedRule;

            public bool HasSwing => Swings.Length > 0;
            public bool IsMulti => Swings.Length > 1;
        }

        // 45° 구간 0..7(0 = 오른쪽부터 반시계) → 키패드.
        private static readonly int[] SectorKeys = { 6, 9, 8, 7, 4, 1, 2, 3 };

        /// <param name="times">샘플 시각(오름차순).</param>
        /// <param name="tip">칼끝 위치(캐릭터 프레임).</param>
        /// <param name="pelvis">골반 위치(캐릭터 프레임). 칼끝에서 뺀다.</param>
        public static Result Analyze(float[] times, Vector3[] tip, Vector3[] pelvis, Settings s)
        {
            var result = new Result();
            int n = times != null ? times.Length : 0;
            if (n < 3 || tip == null || pelvis == null || tip.Length != n || pelvis.Length != n) return result;

            var p = new Vector3[n];
            for (int i = 0; i < n; i++) p[i] = tip[i] - pelvis[i] - new Vector3(0f, s.CenterHeight, 0f);

            float[] speed = Speeds(times, p, s.TeleportRatio);
            float max = 0f;
            for (int i = 0; i < n; i++) max = Mathf.Max(max, speed[i]);
            if (max < s.MinTipSpeed) return result;

            float threshold = max * s.SwingThreshold;
            var segments = new List<(int a, int b)>();
            for (int i = 0; i < n; i++)
            {
                if (speed[i] < threshold) continue;
                int a = i;
                float peak = speed[i];
                while (i + 1 < n && speed[i + 1] >= threshold) peak = Mathf.Max(peak, speed[++i]);
                if (times[i] - times[a] >= s.MinSwingDuration) segments.Add((a, i));
            }

            var all = new Swing[segments.Count];
            for (int k = 0; k < segments.Count; k++)
            {
                var (a, b) = segments[k];
                int searchEnd = k + 1 < segments.Count ? segments[k + 1].a - 1 : n - 1;
                all[k] = BuildSwing(times, p, speed, a, b, searchEnd, s);
                all[k].Strike = !all[k].Fallback && all[k].Reach >= s.StrikeReach && all[k].Offset <= s.StrikeRadius
                                && all[k].PeakSpeed >= max * s.StrikeMinRatio;
            }

            // 칼질 = 적 자리를 지나는 스윙. 하나도 없으면(회전 베기 등) 예전 규칙 — 빠른 스윙.
            bool anyStrike = false;
            foreach (var w in all) anyStrike |= w.Strike;
            result.UsedSpeedRule = !anyStrike;

            var kept = new List<Swing>();
            var dropped = new List<Swing>();
            foreach (var w in all)
            {
                bool keep = anyStrike ? w.Strike : w.PeakSpeed >= max * s.MainSwingRatio;
                (keep ? kept : dropped).Add(w);
            }

            var swings = kept.ToArray();
            result.Swings = swings;
            result.Dropped = dropped.ToArray();
            if (swings.Length == 0) return result;

            var last = swings[swings.Length - 1];
            result.Key = last.Key;
            result.Impact = last.Impact;

            var extras = new List<float>();
            for (int k = 0; k < swings.Length - 1; k++)
                if (swings[k].Impact < last.Impact) extras.Add(swings[k].Impact);
            result.Extras = extras.ToArray();

            foreach (var w in dropped)
                if (w.StartTime > last.Impact && w.PeakSpeed >= max * s.StrikeMinRatio) result.DroppedAfterImpact = true;
            return result;
        }

        /// <summary>진행 벡터 <paramref name="d"/>(캐릭터 프레임)의 키. 찌르기면 5.</summary>
        public static int KeyOf(Vector3 d, float stabRatio, out float angle)
        {
            var planar = new Vector2(d.x, d.y);
            angle = Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 360f);
            if (d.z > 0f && planar.magnitude < stabRatio * d.z) return 5;

            int sector = Mathf.RoundToInt(angle / 45f) % 8;
            return SectorKeys[sector];
        }

        /// <summary>
        /// 칼끝 속도 — 샘플 사이 구간 속도의 양옆 평균 + 3샘플 이동평균. 이웃 구간의 <paramref name="teleportRatio"/>배를 넘는
        /// 외톨이 구간은 순간이동으로 보고 0으로 친다(0 이하면 거르지 않는다).
        /// </summary>
        public static float[] Speeds(float[] times, Vector3[] p, float teleportRatio = 0f)
        {
            int n = p.Length;
            var raw0 = new float[Mathf.Max(n - 1, 0)];
            for (int i = 0; i < n - 1; i++)
            {
                float dt = times[i + 1] - times[i];
                raw0[i] = dt > 1e-6f ? (p[i + 1] - p[i]).magnitude / dt : 0f;
            }

            var step = (float[])raw0.Clone();
            if (teleportRatio > 0f)
            {
                for (int i = 0; i < raw0.Length; i++)
                {
                    float prev = i > 0 ? raw0[i - 1] : 0f;
                    float next = i < raw0.Length - 1 ? raw0[i + 1] : 0f;
                    if (raw0[i] > teleportRatio * Mathf.Max(prev, next, 1e-3f)) step[i] = 0f;
                }
            }

            var raw = new float[n];
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                int count = 0;
                if (i > 0) { sum += step[i - 1]; count++; }
                if (i < n - 1) { sum += step[i]; count++; }
                raw[i] = count > 0 ? sum / count : 0f;
            }

            var smooth = new float[n];
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, n - 1);
                float sum = 0f;
                for (int j = a; j <= b; j++) sum += raw[j];
                smooth[i] = sum / (b - a + 1);
            }
            return smooth;
        }

        private static Swing BuildSwing(float[] times, Vector3[] p, float[] speed, int a, int b, int searchEnd, Settings s)
        {
            var swing = new Swing { StartIndex = a, EndIndex = b, StartTime = times[a], EndTime = times[b] };

            int peak = a;
            for (int i = a; i <= b; i++) if (speed[i] > speed[peak]) peak = i;
            swing.PeakSpeed = speed[peak];

            Vector3 d = p[b] - p[a];
            swing.Key = KeyOf(d, s.StabRatio, out swing.Angle);

            int impactIndex;
            Vector3 impactPoint;
            if (swing.Key == 5)
            {
                // 찌르기: 가장 멀리 뻗은 순간. 칼끝이 멈추는 끝까지 본다(문턱 아래로 내려간 뒤에도 뻗고 있다).
                impactIndex = a;
                for (int i = a; i <= searchEnd; i++) if (p[i].z > p[impactIndex].z) impactIndex = i;
                swing.Impact = times[impactIndex];
                impactPoint = p[impactIndex];

                float planar = new Vector2(d.x, d.y).magnitude;
                float ratio = d.z > 1e-6f ? planar / d.z : float.MaxValue;
                swing.NearBoundary = Mathf.Abs(ratio - s.StabRatio) < s.StabRatio * 0.2f;
            }
            else
            {
                // 진행 방향 성분이 0을 지나는 순간 = 칼끝이 몸 중심선(적 자리)을 지나는 순간.
                Vector3 u = new Vector3(d.x, d.y, 0f).normalized;
                impactIndex = -1;
                impactPoint = default;
                float best = float.MaxValue;
                for (int i = a; i < b; i++)
                {
                    float s0 = Vector3.Dot(p[i], u), s1 = Vector3.Dot(p[i + 1], u);
                    if (s0 > 0f || s1 <= 0f) continue;

                    float f = s0 / (s0 - s1);
                    float t = Mathf.Lerp(times[i], times[i + 1], f);
                    float dist = Mathf.Abs(i - peak);
                    if (dist < best) { best = dist; swing.Impact = t; impactIndex = f < 0.5f ? i : i + 1; impactPoint = Vector3.Lerp(p[i], p[i + 1], f); }
                }

                if (impactIndex < 0)
                {
                    swing.Fallback = true;
                    impactIndex = peak;
                    swing.Impact = times[peak];
                    impactPoint = p[peak];
                }

                float off = Mathf.Repeat(swing.Angle - 22.5f, 45f);
                swing.NearBoundary = Mathf.Min(off, 45f - off) < s.BoundaryMargin;
            }

            swing.ImpactSpeed = speed[impactIndex];
            // 교차점은 샘플 사이를 보간한 자리다 — 가까운 샘플로 재면 빠른 칼질(100 m/s)에서 반 샘플이 0.4m라 거리가 부풀어 오른다.
            swing.Reach = impactPoint.z;
            swing.Offset = new Vector2(impactPoint.x, impactPoint.y).magnitude;
            swing.SlowImpact = swing.ImpactSpeed < swing.PeakSpeed * s.SlowImpactRatio;
            return swing;
        }
    }
}
