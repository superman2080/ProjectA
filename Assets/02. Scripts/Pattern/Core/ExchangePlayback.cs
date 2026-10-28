using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 합 클립 재생의 시작 계산 — <b>Impact가 예정 시각에 닿도록</b> 늦은 입력을 따라잡는다.
    ///
    /// <para>합의 기준은 노드의 예정 시각이다. 그 시각에 박 배속(<paramref name="speed"/>)으로 시작했다면 Impact는
    /// <c>예정 시각 + Impact까지의 클립 초 / 배속</c>에 닿는다. 입력이 <paramref name="lateSeconds"/>만큼 늦으면
    /// 남은 시간이 그만큼 줄었으므로 <b>처음부터 재생하되 Impact까지만 더 빠르게</b> 돌려 같은 순간에 닿게 하고,
    /// Impact 이후는 원래 박 배속으로 돌아간다 — 와인드업이 잘리지 않는다.</para>
    ///
    /// <para>따라잡을 수 없으면(이미 Impact가 지났거나 필요한 배속이 상한을 넘는다) 예전처럼
    /// <b>늦은 만큼 시작선을 잘라</b> 예정 시각에 시작한 것과 같은 프레임에서 시작한다. 일찍 친 입력은 그냥 처음부터다.</para>
    ///
    /// <para>Impact가 없는 클립은 트림 끝이 Impact다(<see cref="ClipAlignment.ResolvedImpactSpan"/>의 폴백) — 그러면
    /// 클립 전체가 압축돼 예정된 끝에 맞춰진다. 순수 함수다(테스트됨). 런타임 플레이어·적이 같은 함수를 부른다.</para>
    /// </summary>
    public static class ExchangePlayback
    {
        /// <summary>계산 결과.</summary>
        public readonly struct Plan
        {
            /// <summary>앞으로 건너뛸 클립 초.</summary>
            public readonly float SkipClip;

            /// <summary>시작 배속(애니메이터 배속).</summary>
            public readonly float StartSpeed;

            /// <summary>이 실시간(초) 뒤에 <see cref="StartSpeed"/>에서 원래 배속으로 되돌린다. 0이면 되돌릴 것이 없다.</summary>
            public readonly float RestoreAfter;

            public Plan(float skipClip, float startSpeed, float restoreAfter)
            {
                SkipClip = skipClip;
                StartSpeed = startSpeed;
                RestoreAfter = restoreAfter;
            }
        }

        /// <param name="impactSpanClip">트림 시작 → Impact(클립 초). 없으면 트림 길이.</param>
        /// <param name="speed">원래 재생 배속(저작 배속 × 박 배율).</param>
        /// <param name="lateSeconds">예정 시각보다 늦은 실시간(초). 0 이하면 일찍 친 입력이다.</param>
        /// <param name="maxSpeed">따라잡기 배속 상한. 넘으면 시작선을 자른다.</param>
        public static Plan Resolve(float impactSpanClip, float speed, float lateSeconds, float maxSpeed)
        {
            speed = Mathf.Max(speed, 0.01f);
            if (lateSeconds <= 0f) return new Plan(0f, speed, 0f);

            float left = impactSpanClip / speed - lateSeconds; // Impact가 예정대로 닿기까지 남은 실시간
            if (impactSpanClip > 0f && left > 0.0001f)
            {
                float catchUp = impactSpanClip / left;
                if (catchUp <= Mathf.Max(maxSpeed, speed)) return new Plan(0f, catchUp, left);
            }

            return new Plan(lateSeconds * speed, speed, 0f);
        }
    }
}
