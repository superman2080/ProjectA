using System.Collections.Generic;

namespace PatternSpace
{
    /// <summary>
    /// 밀림 짝 고르기 — <b>지금까지 나온 짝과 다른 짝</b>을 무작위로 고른다.
    ///
    /// <para>세트 하나에 '이번 바퀴에 나온 번호' 목록이 하나 있다. 아직 안 나온 번호 중에서 고르고,
    /// 다 나왔으면 목록을 비우고 새 바퀴를 돈다 — 그때 <b>직전 번호는 새 바퀴의 첫 번째에서도 뺀다</b>
    /// (바퀴 경계에서 같은 짝이 연달아 나오지 않게). 그래서 짝이 N개면 N번 놓칠 때까지 같은 짝이 안 나온다.</para>
    ///
    /// <para>무작위 값을 인자로 받아 순수 함수로 남긴다(테스트됨).</para>
    /// </summary>
    public static class MissPairPicker
    {
        /// <summary>
        /// 다음 짝 번호를 고르고 <paramref name="used"/>(이번 바퀴 기록, 마지막 원소가 직전 번호)를 갱신한다.
        /// <paramref name="count"/>가 0이면 −1, 1이면 언제나 0.
        /// </summary>
        /// <param name="random01">[0, 1) 범위의 무작위 값.</param>
        public static int Next(int count, List<int> used, float random01)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;

            int last = used.Count > 0 ? used[used.Count - 1] : -1;

            // 이번 바퀴를 다 돌았으면(또는 세트가 줄어 기록이 넘치면) 새 바퀴를 연다.
            if (CountUnused(count, used) == 0)
                used.Clear();

            int candidates = 0;
            for (int i = 0; i < count; i++)
                if (IsCandidate(i, used, last)) candidates++;

            int pick = (int)(Clamp01Exclusive(random01) * candidates);

            for (int i = 0; i < count; i++)
            {
                if (!IsCandidate(i, used, last)) continue;
                if (pick-- > 0) continue;

                used.Add(i);
                return i;
            }

            return -1; // 도달하지 않는다(count >= 2면 후보가 최소 1개)
        }

        /// <summary>이번 바퀴에 안 나왔고, 새 바퀴의 첫 번째라면 직전 번호도 아닌가.</summary>
        private static bool IsCandidate(int index, List<int> used, int last) =>
            !used.Contains(index) && !(used.Count == 0 && index == last);

        private static int CountUnused(int count, List<int> used)
        {
            int n = 0;
            for (int i = 0; i < count; i++)
                if (!used.Contains(i)) n++;
            return n;
        }

        private static float Clamp01Exclusive(float value)
        {
            if (value < 0f) return 0f;
            return value >= 1f ? 0.99999f : value;
        }
    }
}
