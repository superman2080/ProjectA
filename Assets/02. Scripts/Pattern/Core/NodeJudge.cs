namespace PatternSpace
{
    /// <summary>
    /// 노드 판정의 순수 규칙(docs/NodeKindRefactor Step 1) — 시간 판정과 키 판정을 나눈다.
    /// <c>PatternHandler.JudgeInput</c>이 부르고 유닛테스트가 지킨다. Unity 상태를 모른다.
    ///
    /// <para><b>새 패턴 종류가 판정을 바꾸면 여기서 시작한다</b> — 분기(키 둘 중 하나) · 동시 누르기(키 둘 다)는
    /// <see cref="KeyMatches"/>를, Perfect만 받는 규칙은 <see cref="Timing"/>의 결과를 쓰는 쪽을 넓힌다.</para>
    /// </summary>
    public static class NodeJudge
    {
        /// <summary>입력이 판정 창 안인가(|Δ| ≤ goodWindow). 밖이면 헛손질이다.</summary>
        public static bool InWindow(float delta, float goodWindow) => delta <= goodWindow;

        /// <summary>시각 차이(절댓값) → 판정. 창 밖이면 <see cref="JudgementResult.Miss"/>.</summary>
        public static JudgementResult Timing(float delta, float perfectWindow, float goodWindow)
        {
            if (delta <= perfectWindow) return JudgementResult.Perfect;
            if (delta <= goodWindow) return JudgementResult.Good;
            return JudgementResult.Miss;
        }

        /// <summary>눌린 키가 노드가 받는 키인가(정타). 아니면 변칙타.</summary>
        public static bool KeyMatches(int pressed, int expected) => pressed == expected;
    }
}
