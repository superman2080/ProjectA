using System.Collections.Generic;

namespace EnemySpace
{
    /// <summary>
    /// 남은 체력을 <b>끼워 넣을 패턴 크기들로</b> 나눈다(docs/EnemyHealth D-2).
    ///
    /// <para>규칙 셋 — ① 잔여 1은 2로 올린다(1노트 패턴은 없다) ② 정확히 맞는 크기가 있으면 하나로 끝낸다
    /// ③ 아니면 큰 것부터 채우되 <b>남는 조각이 1이 되지 않게</b> 고른다. 어떻게 해도 못 맞추면 마지막 조각을
    /// 가장 작은 후보로 <b>올림</b>한다 — 초과 타격은 체력이 0에서 멈추므로(<c>max(·, 0)</c>) 버려진다.</para>
    ///
    /// <para>순수 함수다(테스트됨). 무작위 템플릿 선택은 호출부(<c>ChartPlayer</c>)가 한다.</para>
    /// </summary>
    public static class ResidualSplit
    {
        /// <summary>
        /// <paramref name="owed"/>를 <paramref name="sizes"/>(쓸 수 있는 패턴 노드 수들)의 합으로 나눈다.
        /// 0 이하이거나 후보가 없으면 빈 결과.
        /// </summary>
        public static List<int> Split(int owed, IEnumerable<int> sizes)
        {
            var result = new List<int>();
            if (owed <= 0 || sizes == null) return result;

            var available = new List<int>();
            foreach (int size in sizes)
                if (size >= 2 && !available.Contains(size)) available.Add(size);

            if (available.Count == 0) return result;

            available.Sort((a, b) => b.CompareTo(a)); // 큰 것부터
            int smallest = available[available.Count - 1];

            int remaining = owed < 2 ? 2 : owed;

            while (remaining > 0)
            {
                if (available.Contains(remaining))
                {
                    result.Add(remaining);
                    break;
                }

                int pick = -1;
                foreach (int size in available)
                {
                    if (size > remaining) continue;

                    int left = remaining - size;
                    if (left == 1) continue;              // 1이 남으면 못 채운다
                    if (left > 0 && left < smallest) continue;

                    pick = size;
                    break;
                }

                if (pick < 0)
                {
                    // 맞출 수 없다 — 남은 만큼을 덮는 가장 작은 크기로 올림한다.
                    // 덮을 만큼 큰 크기가 없으면 가장 큰 것을 넣고 계속 나눈다.
                    int cover = -1;
                    foreach (int size in available)
                        if (size >= remaining) cover = size; // 큰 것부터 도므로 마지막 대입이 가장 작은 것

                    if (cover > 0)
                    {
                        result.Add(cover);
                        break;
                    }

                    result.Add(available[0]);
                    remaining -= available[0];
                    continue;
                }

                result.Add(pick);
                remaining -= pick;
            }

            return result;
        }
    }
}
