using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 노드 하나의 결투 거리·높이 커브. <b>키 시간 = 그 노드가 끝나는 시각 기준 상대초</b>
    /// (0 = 노드 입력 + 판정 창 + ImpactOffset — 마지막 노드면 곧 임팩트), 값 = 절대 간격·높이(m).
    /// 비면 앞 노드 커브를 계속 읽는다(<see cref="DuelGap"/>).
    /// </summary>
    [Serializable]
    public class NodeDuelCurve
    {
        public AnimationCurve distance = new AnimationCurve();
        public AnimationCurve height = new AnimationCurve();
    }

    /// <summary>
    /// 결투 간격(m)의 순수 계산. <b>런타임(<c>PlayerCombatMover</c>)·저작 툴·슬라이서가 전부 이 함수 하나를 부른다</b> —
    /// 식이 두 곳에 적히면 프리뷰와 게임이 조용히 갈라진다(<see cref="DuetTimeline"/>과 같은 규율).
    ///
    /// <para><b>커브는 노드마다 하나다</b>(docs/DuelDistanceCurve/Plan_NodeDuelCurve). 시각은 전부 임팩트 기준 상대초로 묻고,
    /// 노드 끝 시각 배열(<c>nodeEndRel</c>)이 그것을 노드 기준으로 바꾼다 — 그래서 런타임 시계(히트스톱·압축·정지 예산)는 그대로다.</para>
    ///
    /// <para>계산이 <c>Pattern</c> 에셋 밖에 사는 이유는 하나다: 여기가 asmdef 안이라 테스트할 수 있다.</para>
    /// </summary>
    public static class DuelGap
    {
        /// <summary>커브가 없을 때의 하한(m). 상수 경로에서 간격이 0이 되면 둘이 겹쳐 선다.</summary>
        public const float MinConstantGap = 0.1f;

        /// <summary>
        /// 노드 경계에서 앞 커브 값과 뒤 커브 값이 다를 때 이어 주는 시간(초). 채보마다 노드 간격이 달라
        /// 툴에서 맞춰 놓아도 런타임에서 벌어질 수 있다 — 그 프레임에 순간이동하지 않게 한다.
        /// </summary>
        public const float NodeBlendDuration = 0.1f;

        /// <summary>이 커브가 키를 하나라도 가졌는가. 없으면 그 칸은 비었다.</summary>
        public static bool Has(AnimationCurve curve) => curve != null && curve.length > 0;

        /// <summary>노드 커브 중 거리 커브가 하나라도 있는가. 없으면 상수 경로다.</summary>
        public static bool HasDistance(IReadOnlyList<NodeDuelCurve> curves) => Any(curves, false);

        /// <summary>노드 커브 중 높이 커브가 하나라도 있는가. 없으면 지면(0)이다.</summary>
        public static bool HasHeight(IReadOnlyList<NodeDuelCurve> curves) => Any(curves, true);

        /// <summary>
        /// <paramref name="relTime"/>(임팩트 기준 상대초)에서의 간격(m).
        ///
        /// <para><b>노드 i 커브의 키 시간은 노드 i가 끝나는 시각 기준</b>이다 —
        /// <paramref name="nodeEndRel"/>[i] = 노드 i 끝 − 임팩트 = 노드 i 입력 − 마지막 노드 입력(판정 창·ImpactOffset이 상쇄된다).
        /// 노드 i는 <c>(노드 i−1 끝, 노드 i 끝]</c>을 소유하고, 노드 0은 그 이전 전부, 마지막 노드는 그 이후 전부를 소유한다.
        /// 빈 칸은 앞 노드 커브를 계속 읽는다(Clamp라 끝 값 홀드). 경계 직후 <see cref="NodeBlendDuration"/> 동안 앞 값에서 이어 준다.</para>
        ///
        /// <para>커브 값에는 하한이 없다 — <b>음수(플레이어가 적을 지나침)가 커브의 목적</b>이다.
        /// 커브가 없는 구간은 <paramref name="baseDistance"/> + <paramref name="offset"/>(하한 <see cref="MinConstantGap"/>)이다.</para>
        /// </summary>
        public static float At(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel, float relTime,
                               float baseDistance, float offset) =>
            Sample(curves, nodeEndRel, relTime, false, Mathf.Max(baseDistance + offset, MinConstantGap));

        /// <summary>
        /// <paramref name="relTime"/>에서의 <b>높이</b>(m, 지면 기준 절대값). 없으면 0 = 지면이다.
        /// <b>간격과 같은 축·같은 구간 규칙</b>을 쓴다.
        ///
        /// <para><b>⚠ 높이는 <see cref="ResolveAxis"/>·<see cref="EndsBehind"/>에 섞이지 않는다.</b>
        /// 그 둘은 <b>평면</b> 거리 판정(관통 여부)이고 높이는 완전히 독립된 축이다 —
        /// 섞으면 공중에 뜬 것이 "지나쳐 뒤로 갔다"로 읽힌다.</para>
        /// </summary>
        public static float HeightAt(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel, float relTime) =>
            Sample(curves, nodeEndRel, relTime, true, 0f);

        /// <summary>
        /// 거리 커브가 그리기를 <b>시작</b>하는 시각(임팩트 기준 상대초). 커브가 없으면 0.
        ///
        /// <para><b>커브는 시작 위치와 시작 시각을 같이 소유한다</b> — 결투 배치는 이 시각의 값으로 자리를 잡고
        /// 이 시각까지 도착한다. 안 그러면 접근은 옛 상수 간격으로 끝나 놓고 커브가 열리는 순간 순간이동한다.
        /// 첫 커브가 노드 0이 아니면 그 노드 구간이 열리는 시각보다 늦지 않는다.</para>
        /// </summary>
        public static float StartTime(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel)
        {
            int n = NodeCount(curves, nodeEndRel);
            for (int j = 0; j < n && j < curves.Count; j++)
            {
                var c = curves[j]?.distance;
                if (!Has(c)) continue;
                float start = c[0].time + nodeEndRel[j];
                return j > 0 ? Mathf.Min(start, nodeEndRel[j - 1]) : start;
            }
            return 0f;
        }

        /// <summary>
        /// 커브가 그리기를 끝내는 시각(임팩트 기준 상대초). 커브가 없으면 0.
        /// <b>임팩트 이후 구간의 길이를 아는 유일한 출처</b>라 위치 소유권 인수인계가 이 값을 읽는다.
        /// 마지막 노드 구간을 그리는 커브(빈 칸이면 앞 노드 것)의 끝 키이고, 높이 커브도 본다.
        /// </summary>
        public static float EndTime(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel)
        {
            int n = NodeCount(curves, nodeEndRel);
            if (n == 0) return 0f;

            float end = float.NegativeInfinity;
            int d = SourceOf(curves, n - 1, false);
            if (d >= 0) end = Mathf.Max(end, LastKey(curves[d].distance).time + nodeEndRel[d]);
            int h = SourceOf(curves, n - 1, true);
            if (h >= 0) end = Mathf.Max(end, LastKey(curves[h].height).time + nodeEndRel[h]);
            if (float.IsNegativeInfinity(end)) return 0f;

            // 마지막 경계의 블렌드가 끝나기 전에 놓으면 이어 주던 값이 잘린다.
            if (n > 1) end = Mathf.Max(end, nodeEndRel[n - 2] + NodeBlendDuration);
            return end;
        }

        /// <summary>
        /// 이 패턴이 <b>음수 간격으로 끝나는가</b> — 즉 패턴이 끝났을 때 플레이어가 적 반대편에 서 있는가.
        /// 마지막 노드 구간을 그리는 거리 커브의 끝 값 부호다.
        ///
        /// <para><b>왜 끝 키의 부호만 보는가</b>: 커브 중간이 음수인 것은 <b>지나가는 중</b>(전이)이고,
        /// 끝이 음수인 것은 <b>그 자리에 선다</b>(최종)는 뜻이다. <see cref="ResolveAxis"/>가 직전 축을 지키는 것은
        /// 전이 상태에서 축이 파생되는 것을 막기 위해서인데, 최종 상태에서는 반대로 축이 뒤집혀야 한다 —
        /// 안 그러면 다음 교전의 자리가 <b>적 건너편</b>에 잡혀 플레이어가 적을 관통해 되돌아온다(<c>docs/DuelDistanceCurve/</c>).</para>
        /// </summary>
        public static bool EndsBehind(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel)
        {
            int n = NodeCount(curves, nodeEndRel);
            if (n == 0) return false;
            int d = SourceOf(curves, n - 1, false);
            return d >= 0 && LastKey(curves[d].distance).value < 0f;
        }

        /// <summary>
        /// <paramref name="relTime"/>를 소유하는 노드. 노드 i = <c>(노드 i−1 끝, 노드 i 끝]</c>,
        /// 노드 0은 그 이전 전부, 마지막 노드는 그 이후 전부. 노드가 없으면 −1.
        /// </summary>
        public static int OwnerOf(IReadOnlyList<float> nodeEndRel, float relTime)
        {
            if (nodeEndRel == null || nodeEndRel.Count == 0) return -1;
            for (int i = 0; i < nodeEndRel.Count - 1; i++)
                if (relTime <= nodeEndRel[i]) return i;
            return nodeEndRel.Count - 1;
        }

        /// <summary>
        /// 노드 간격이 일정하다고 볼 때의 노드 끝 시각들(임팩트 기준) — 툴 근사용. 노드 i = <c>−(마지막 − i) × 간격</c>.
        /// 런타임은 채보의 실제 입력 시각에서 같은 값을 만든다(<see cref="NodeEndRelOf"/>).
        /// </summary>
        public static float[] EvenNodeEndRel(int nodeCount, float gapSeconds)
        {
            var ends = new float[Mathf.Max(nodeCount, 1)];
            for (int i = 0; i < ends.Length; i++) ends[i] = -(ends.Length - 1 - i) * gapSeconds;
            return ends;
        }

        /// <summary>노드 입력 절대시각 → 노드 끝 시각(임팩트 기준). 판정 창·ImpactOffset이 상쇄돼 입력끼리의 차이만 남는다.</summary>
        public static float[] NodeEndRelOf(IReadOnlyList<float> nodeTimes)
        {
            if (nodeTimes == null || nodeTimes.Count == 0) return new[] { 0f };
            var ends = new float[nodeTimes.Count];
            float last = nodeTimes[nodeTimes.Count - 1];
            for (int i = 0; i < ends.Length; i++) ends[i] = nodeTimes[i] - last;
            return ends;
        }

        /// <summary>
        /// 이번 교전의 축(플레이어 → 적, 평면 단위벡터). <b>축은 순간 위치가 아니라 교전의 성질이다.</b>
        ///
        /// <para><b>왜 직전 축을 이기게 두는가</b>: 커브의 목적이 관통(음수 간격)이라
        /// 플레이어는 정상적으로 적 <b>뒤</b>에 서 있을 수 있고, 그 자리에서
        /// <paramref name="toEnemy"/>를 다시 재면 방향이 <b>180° 뒤집힌다</b>. 그대로 쓰면 다음 패턴부터
        /// 커브가 거울로 돌아 — 물러나야 할 때 적을 뚫고 건너가고, 음수인데 관통하지 않는다.
        /// 부호가 뒤집힌 경우에만 직전 축을 유지하므로 <b>상대가 바뀌어 축을 새로 잡는 경로는 안 막는다</b>
        /// (호출자가 상대별로 <paramref name="previousAxis"/>를 비워 준다).</para>
        /// </summary>
        public static Vector3 ResolveAxis(Vector3 toEnemy, Vector3 previousAxis)
        {
            bool hasPrevious = previousAxis.sqrMagnitude > 1e-6f;
            if (toEnemy.sqrMagnitude < 1e-6f) return hasPrevious ? previousAxis.normalized : Vector3.forward;

            Vector3 axis = toEnemy.normalized;

            return hasPrevious && Vector3.Dot(axis, previousAxis) < 0f ? previousAxis.normalized : axis;
        }

        /// <summary>툴이 단차로 경고하는 문턱(m).</summary>
        public const float StepWarnThreshold = 0.05f;

        /// <summary>
        /// 노드 <paramref name="node"/>가 끝나는 경계에서 앞 커브 값과 뒤(노드 + 1) 커브 값의 차(m, 절대값).
        /// 런타임은 이 차를 <see cref="NodeBlendDuration"/> 동안 잇고, 툴은 <see cref="StepWarnThreshold"/>를 넘으면 경고한다.
        /// </summary>
        public static float BoundaryStep(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel, int node,
                                         bool height, float baseDistance, float offset)
        {
            int n = NodeCount(curves, nodeEndRel);
            if (node < 0 || node >= n - 1) return 0f;
            float fallback = height ? 0f : Mathf.Max(baseDistance + offset, MinConstantGap);
            float at = nodeEndRel[node];
            return Mathf.Abs(Evaluate(curves, nodeEndRel, node + 1, at, height, fallback)
                           - Evaluate(curves, nodeEndRel, node, at, height, fallback));
        }

        private static float Sample(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel, float relTime,
                                    bool height, float fallback)
        {
            int n = NodeCount(curves, nodeEndRel);
            if (n == 0) return fallback;

            int owner = OwnerOf(nodeEndRel, relTime);
            float value = Evaluate(curves, nodeEndRel, owner, relTime, height, fallback);
            if (owner == 0) return value;

            float since = relTime - nodeEndRel[owner - 1];
            if (since >= NodeBlendDuration) return value;

            // 경계 순간의 단차만 서서히 걷는다 — 앞 커브와 섞으면(앞 커브는 끝 값 홀드) 단차가 0이어도 뒤 커브의 기울기가 깎인다.
            float boundary = nodeEndRel[owner - 1];
            float step = Evaluate(curves, nodeEndRel, owner - 1, boundary, height, fallback)
                       - Evaluate(curves, nodeEndRel, owner, boundary, height, fallback);
            return value + step * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / NodeBlendDuration)));
        }

        private static float Evaluate(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel, int node,
                                      float relTime, bool height, float fallback)
        {
            int source = SourceOf(curves, node, height);
            if (source < 0) return fallback;
            var curve = height ? curves[source].height : curves[source].distance;
            return curve.Evaluate(relTime - nodeEndRel[source]);
        }

        /// <summary>노드 <paramref name="node"/> 구간을 그리는 커브의 노드 — 자기 칸이 비면 앞으로 거슬러 간다. 없으면 −1.</summary>
        private static int SourceOf(IReadOnlyList<NodeDuelCurve> curves, int node, bool height)
        {
            for (int j = Mathf.Min(node, curves.Count - 1); j >= 0; j--)
            {
                var c = curves[j];
                if (c != null && Has(height ? c.height : c.distance)) return j;
            }
            return -1;
        }

        private static bool Any(IReadOnlyList<NodeDuelCurve> curves, bool height)
        {
            if (curves == null) return false;
            for (int i = 0; i < curves.Count; i++)
                if (curves[i] != null && Has(height ? curves[i].height : curves[i].distance)) return true;
            return false;
        }

        /// <summary>쓸 수 있는 노드 수 — 노드 시각의 수(남는 커브 칸은 무시, 모자란 칸은 빈 칸). 커브가 없으면 0.</summary>
        private static int NodeCount(IReadOnlyList<NodeDuelCurve> curves, IReadOnlyList<float> nodeEndRel)
        {
            if (curves == null || nodeEndRel == null || curves.Count == 0) return 0;
            return nodeEndRel.Count;
        }

        private static Keyframe LastKey(AnimationCurve curve) => curve[curve.length - 1];
    }
}
