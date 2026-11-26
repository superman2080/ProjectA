using UnityEngine;

namespace EnemySpace
{
    /// <summary>
    /// 처치 순간 적이 놓친 칼 — 떨어져 바닥에 눕는다(docs/TutorialScenario H-5).
    ///
    /// <para><b>실제 칼이 아니라 사본이다.</b> <see cref="EnemyView"/>가 생성 시점(풀 프리웜)에 한 벌 만들어 꺼 둔다 —
    /// 처치 순간 <c>Instantiate</c>는 곡 도중 히치다(§5). 산 적은 절단 순간 풀로 돌아가므로 진짜 칼은 그와 함께 숨는다.</para>
    ///
    /// <para>물리를 쓰지 않는다 — 놓는 순간 칼의 속도 + 중력 + 회전을 <b>닫힌 식</b>으로 푼다(§11 <c>SlicePiece</c>와 같은 규율).
    /// 바닥(<see cref="groundY"/>)에 닿으면 눕혀 멈춘다. 시체가 사라질 때 <c>EnemyDirector</c>가 <see cref="Return"/>을 부른다.</para>
    /// </summary>
    public class WeaponDrop : MonoBehaviour
    {
        private const float Gravity = 9.81f;
        private const float GroundClearance = 0.02f;   // 칼 두께의 절반 남짓 — 바닥에 박히지 않게
        private const float SettleDuration = 0.12f;    // 닿은 뒤 눕는 데 걸리는 시간

        private Transform home;
        private Vector3 homeLocalPosition;
        private Quaternion homeLocalRotation;

        private Vector3 startPosition, velocity, spinAxis;
        private Quaternion startRotation;
        private float spinSpeed, startTime, groundY;
        private bool falling, settling;
        private Vector3 settlePosition;
        private Quaternion settleFrom, settleTo;
        private float settleStart;

        public Renderer[] Renderers { get; private set; }

        /// <summary>바깥에 나가 있는가(떨어지는 중이거나 바닥에 누워 있음).</summary>
        public bool InUse => gameObject.activeSelf;

        public void Init(Transform owner)
        {
            home = owner;
            homeLocalPosition = transform.localPosition;
            homeLocalRotation = transform.localRotation;
            Renderers = GetComponentsInChildren<Renderer>(true);
            gameObject.SetActive(false);
        }

        public void Begin(Vector3 position, Quaternion rotation, Vector3 releaseVelocity, float floorY)
        {
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            gameObject.SetActive(true);

            startPosition = position;
            startRotation = rotation;
            velocity = Vector3.ClampMagnitude(releaseVelocity, 6f);
            spinAxis = Random.onUnitSphere;
            spinSpeed = Random.Range(360f, 720f);
            startTime = Time.time;
            groundY = floorY;
            falling = true;
            settling = false;
        }

        void Update()
        {
            if (falling)
            {
                float t = Time.time - startTime;
                Vector3 p = startPosition + velocity * t + 0.5f * Gravity * t * t * Vector3.down;
                Quaternion r = Quaternion.AngleAxis(spinSpeed * t, spinAxis) * startRotation;

                if (p.y <= groundY + GroundClearance)
                {
                    falling = false;
                    settling = true;
                    settleStart = Time.time;
                    settlePosition = new Vector3(p.x, groundY + GroundClearance, p.z);
                    settleFrom = r;
                    // 눕힌다 — 칼날 축(+Y)은 지금 향하던 수평 방향으로, 날(+Z)은 수평 옆으로(칼 옆면이 바닥에 닿는다)
                    Vector3 along = Vector3.ProjectOnPlane(r * Vector3.up, Vector3.up);
                    if (along.sqrMagnitude < 1e-4f) along = Vector3.forward;
                    along.Normalize();
                    settleTo = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), along);
                }

                transform.SetPositionAndRotation(falling ? p : settlePosition, r);
                return;
            }

            if (settling)
            {
                float k = Mathf.Clamp01((Time.time - settleStart) / SettleDuration);
                transform.SetPositionAndRotation(settlePosition, Quaternion.Slerp(settleFrom, settleTo, k));
                // 눕는 자세에서 가장 낮은 점이 바닥 위에 오게 — 코등이 반지름이 칼 두께보다 크다(고정 여유로는 박힌다)
                float lift = groundY - LowestPoint();
                if (lift > 0f) transform.position += Vector3.up * lift;
                if (k >= 1f) settling = false;
            }
        }

        private float LowestPoint()
        {
            float min = float.MaxValue;
            foreach (var r in Renderers) if (r != null) min = Mathf.Min(min, r.bounds.min.y);
            return min == float.MaxValue ? groundY : min;
        }

        /// <summary>주인 밑으로 돌아가 꺼진다. 풀 규칙(§10) — 바꾼 것을 전부 되돌린다.</summary>
        public void Return()
        {
            falling = settling = false;
            gameObject.SetActive(false);
            if (home == null) return;
            transform.SetParent(home, false);
            transform.localPosition = homeLocalPosition;
            transform.localRotation = homeLocalRotation;
        }
    }
}
