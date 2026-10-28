namespace PatternSpace
{
    /// <summary>
    /// 노드 하나의 판정 페이로드 — <b>어느 패턴의 몇 번째 노드</b>가 어떻게 판정됐는가.
    /// <see cref="MashHitInfo"/>와 같은 관례(인자 나열 대신 불변 구조체)다.
    ///
    /// <para><b>⚠ <see cref="Template"/>과 <see cref="NodePosition"/>이 실려 있는 것이 이 구조체의 존재 이유다.</b>
    /// 체력(<c>EnemyDirector</c>)이 "이 판정이 어느 패턴의 것인가"를 각자 <c>pendingTokens.Peek()</c>으로
    /// 다시 유도하면 그 유도들이 어긋나는 순간이 생긴다(§11-1의 부류).</para>
    ///
    /// <para>연타는 이 이벤트를 내지 않는다 — <see cref="MashHitInfo"/>가 같은 일을 이미 한다.</para>
    /// </summary>
    public readonly struct NodeJudgedInfo
    {
        /// <summary>이 노드가 속한 패턴(모양 원본).</summary>
        public readonly Pattern Template;

        /// <summary>패턴 안에서의 노드 위치(0부터).</summary>
        public readonly int NodePosition;

        /// <summary>그 패턴의 노드 수.</summary>
        public readonly int NodeCount;

        /// <summary>눌린 Point 인덱스(0~8).</summary>
        public readonly int PointIndex;

        /// <summary>판정 결과. 오답 인덱스는 이 이벤트를 내지 않는다(<c>OnJudged</c>와 같다).</summary>
        public readonly JudgementResult Result;

        /// <summary>재생 중인 패턴이 재시도본(또는 삽입본)인가.</summary>
        public readonly bool IsRetry;

        public NodeJudgedInfo(Pattern template, int nodePosition, int nodeCount, int pointIndex, JudgementResult result, bool isRetry)
        {
            Template = template;
            NodePosition = nodePosition;
            NodeCount = nodeCount;
            PointIndex = pointIndex;
            Result = result;
            IsRetry = isRetry;
        }

        /// <summary>Good/Perfect인가 — 체력을 깎고 합을 입력으로 시작시키는 판정이다.</summary>
        public bool IsHit => Result != JudgementResult.Miss;
    }
}
