using UnityEngine;

namespace EnemySpace
{
    /// <summary>
    /// 씬 뷰 기즈모(에디터 전용). 무대 반경·배회 궤도·결투 거리는 숫자만 봐선 못 정해 그림으로 확인한다.
    ///
    /// <para><b>클래스를 쪼갠 것이 아니라 파일만 쪼갰다</b>(<c>partial</c>) — 배회·예약·처치가 서로의 상태를
    /// 직접 읽으므로 진짜 분리는 성립하지 않는다. 얻는 것은 "한 파일을 스크롤하지 않는다" 하나다.</para>
    /// </summary>
    public partial class EnemyDirector
    {
        // ── 기즈모 (에디터 전용) ─────────────────────────────────────────────────

#if UNITY_EDITOR
        /// <summary>
        /// 반경은 카메라 화각·격자 크기와 같이 봐야 정해진다. 숫자만 봐선 못 정하므로 씬 뷰에 그린다.
        /// <b>편집 중에도 그린다</b> — 플레이 없이 반경을 잡아야 하기 때문.
        /// </summary>
        /// <summary>
        /// 고른 자리와 다음 상대 후보(docs/SpreadAndStandby). <b>자리 수가 인원에서 파생되므로</b> 적이 줄면
        /// 간격이 벌어진다 — 곡 후반에 한두 명만 남았을 때의 그림은 숫자로는 안 보이고 여기서만 보인다.
        /// </summary>
        private void DrawWanderGizmos()
        {
            if (!wanderEnabled) return;

            // 고른 자리(회색 점)와 그 주위를 도는 원.
            Gizmos.color = Color.grey;
            foreach (var home in homes.Values)
            {
                Gizmos.DrawWireSphere(home, 0.15f);
                DrawCircle(home, homeDriftRadius, 16);
            }

            // 다음 상대 후보 — 이 패턴이 끝날 플레이어 자리(노란 원)와 기다릴 거리.
            if (standbyOpponent != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(standbyEnd, 0.3f);
                DrawCircle(standbyEnd, standbyRange);
            }

            foreach (var view in ring)
            {
                if (view == null) continue;

                // 색이 곧 역할이다 — 교전(빨강) / 다음 상대 후보(노랑) / 쉬는 적(회색).
                bool engaged = IsEngaged(view);
                Gizmos.color = engaged ? Color.red : (view == standbyOpponent ? Color.yellow : Color.grey);

                if (engaged) continue;

                // ⚠ 목표를 다시 계산하지 않는다 — 위상·통로 회피를 여기서 복제하면
                //   TickWander와 조용히 어긋난다. 뷰가 든 목표를 그대로 읽는다.
                Vector3 slot = view.WanderTarget;

                Gizmos.DrawLine(view.transform.position, slot);
                Gizmos.DrawWireSphere(slot, 0.2f);

                // 배회를 안 하고 있으면 이유가 뷰 안에 있다 — 라벨로 끌어낸다.
                if (!view.Wandering)
                    UnityEditor.Handles.Label(view.transform.position + Vector3.up * 1.6f, $"정지({view.Current})");
            }
        }

        /// <summary>
        /// 불가침 캡슐(docs/ActorSeparation) — 플레이어 원 · 현재 상대 원 · 둘을 잇는 통로.
        /// <b>통로 이격은 눈으로 봐야 튜닝된다</b>: 반경이 <c>standbyDistance</c>에 가까워지면
        /// 다음 상대 후보의 대기 자리와 싸우는데, 그건 숫자로는 안 보이고 캡슐이 대기 원을 삼키는 그림으로 보인다.
        /// </summary>
        private void DrawSeparationGizmo()
        {
            if (separationRadius <= 0f) return;

            Vector3 a = PlayerPosition;
            Vector3 b = currentOpponent != null ? currentOpponent.transform.position : a;

            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.9f);
            DrawCircle(a, separationRadius);

            if (Vector3.ProjectOnPlane(b - a, Vector3.up).sqrMagnitude < 1e-4f) return;

            DrawCircle(b, separationRadius);

            // 통로의 양쪽 벽. 캡슐이 원 둘이 아니라 '이어진 하나'임을 그림으로 못박는다.
            Vector3 side = Vector3.Cross(Vector3.ProjectOnPlane(b - a, Vector3.up).normalized, Vector3.up) * separationRadius;
            Gizmos.DrawLine(a + side, b + side);
            Gizmos.DrawLine(a - side, b - side);
        }

        void OnDrawGizmos()
        {
            if (!drawGizmos) return;

            Vector3 center = Center;

            // 무대 경계. 적은 이 원 '안'에 흩어진다.
            Gizmos.color = gizmoRingColor;
            DrawCircle(center, stageRadius);

            var faded = gizmoRingColor;
            faded.a *= 0.35f;
            Gizmos.color = faded;
            DrawCircle(center, stageRadius * 0.5f);

            // 플레이어 주변 스폰 금지 반경 — 코앞에 튀어나오는지 눈으로 본다.
            Gizmos.color = gizmoDuelColor;
            DrawCircle(PlayerPosition, minPlayerDistance);

            UnityEditor.Handles.color = gizmoRingColor;
            UnityEditor.Handles.Label(center + Vector3.up * 0.5f,
                $"stage r={stageRadius:0.0}  spacing={minSpacing:0.0}m\n" +
                $"share={playerShare:0.00}  cruise={cruiseSpeed:0.0}m/s" +
                (Application.isPlaying
                    ? $"\n적 {ring.Count}/{effectiveMaxAlive}명  ·  총원 {spawnedTotal}/{stageRosterCount}"
                    : ""));

            if (!Application.isPlaying) return;

            DrawSeparationGizmo();

            DrawWanderGizmos();

            foreach (var e in ring)
            {
                if (e == null) continue;
                Gizmos.color = gizmoRingColor;
                Gizmos.DrawWireCube(e.transform.position, Vector3.one * 0.4f);
            }

            if (currentOpponent != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireCube(currentOpponent.transform.position, Vector3.one * 0.8f);
            }

            // 수렴 계획 — 둘이 어디서 만나기로 했는지. 숫자로는 안 보이는 문제라 그린다.
            if (lastPlan.HasValue)
            {
                var plan = lastPlan.Value;
                Vector3 meet = (plan.PlayerPosition + plan.EnemyPosition) * 0.5f;

                Gizmos.color = new Color(0.4f, 1f, 0.6f);
                Gizmos.DrawWireSphere(plan.PlayerPosition, 0.25f);
                Gizmos.DrawWireSphere(plan.EnemyPosition, 0.25f);
                Gizmos.DrawLine(plan.PlayerPosition, plan.EnemyPosition);

                UnityEditor.Handles.color = new Color(0.4f, 1f, 0.6f);
                UnityEditor.Handles.Label(meet + Vector3.up * 0.6f,
                    $"결투 {Vector3.Distance(plan.PlayerPosition, plan.EnemyPosition):0.00}m  " +
                    $"(도착까지 {plan.ArriveTime - Time.time:+0.00;-0.00;0.00}s)");
            }
        }

        private static void DrawCircle(Vector3 center, float radius, int segments = 48)
        {
            if (radius <= 0f) return;

            Vector3 prev = EnemyRing.AngleToPosition(center, 0f, radius);
            for (int i = 1; i <= segments; i++)
            {
                Vector3 next = EnemyRing.AngleToPosition(center, 360f * i / segments, radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
#endif
    }
}
