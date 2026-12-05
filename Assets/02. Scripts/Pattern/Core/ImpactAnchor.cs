using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 임팩트 프레임을 정해진 시각(앵커)에 맞추는 재생 시작점·배속(docs/InputVariety D4). 마지막 노드의 절단 정렬과
    /// 방어 노드의 접촉 시각 정렬이 같은 식을 쓴다 — <c>KeySlashPlayback.Resolve</c>가 부른다.
    ///
    /// <para>시작점 = <c>임팩트 − 남은 시간 × 배속</c>. 그 시작점이 트림 앞이면 트림 시작에서 출발하고 배속을 내린다 —
    /// 임팩트가 앵커에 오는 것이 '다음 노트 전에 끝남'보다 이긴다(QA BUG-2). 남은 시간이 0 이하면 임팩트 프레임부터.</para>
    /// </summary>
    public static class ImpactAnchor
    {
        /// <param name="toImpact">지금부터 앵커까지 남은 실시간(음수면 0으로 본다).</param>
        /// <param name="window">재생이 끝나야 하는 창(무한이면 저작 배속).</param>
        public static void Solve(float trimStart, float impact, float end, float baseSpeed, float window, float toImpact,
                                 out float from, out float speed)
        {
            toImpact = Mathf.Max(toImpact, 0f);

            // 임팩트 이후 꼬리가 '창 − 남은 시간' 안에 끝나는 배속. 임팩트가 창 밖이면 맞출 수 없어 저작 배속.
            speed = baseSpeed;
            if (!float.IsPositiveInfinity(window) && window > toImpact + 0.0001f)
                speed = Mathf.Max(baseSpeed, (end - impact) / (window - toImpact));

            from = impact - toImpact * speed;
            if (from < trimStart)
            {
                from = trimStart;
                if (toImpact > 0.0001f && impact > trimStart) speed = (impact - trimStart) / toImpact;
            }

            speed = Mathf.Max(speed, 0.01f);
        }
    }
}
