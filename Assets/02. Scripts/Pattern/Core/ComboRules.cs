using System;
using System.Collections.Generic;

namespace PatternSpace
{
    /// <summary>
    /// 콤보 감지의 순수 규칙(docs/ComboPattern) — 이름으로 후보 묶기, 다단 클립을 노드 구간으로 자르기.
    /// 에디터 툴(<c>ComboFinder</c>)이 부르고 유닛테스트가 지킨다. Unity 에셋을 모른다.
    ///
    /// <para><b>이름은 후보만 정한다</b> — 이름이 같은 묶음이라도 포즈가 안 이어지면 툴이 끊는다(이름은 정답이 아니다).</para>
    /// </summary>
    public static class ComboRules
    {
        /// <summary>이름 끝에서 떼는 꼬리표(대소문자 무시).</summary>
        private static readonly string[] Suffixes = { "_Anim" };

        /// <summary>단계 꼬리표 — In → Loop → Out 순서.</summary>
        private static readonly string[] Stages = { "_In", "_Loop", "_Out" };

        /// <summary>
        /// 클립 이름을 (접두, 순서)로 나눈다. 접두가 같은 클립들이 한 콤보 후보다.
        /// <list type="bullet">
        /// <item><c>Attack_Combo_01_02_Anim</c> → (<c>Attack_Combo_01</c>, 2)</item>
        /// <item><c>Air_Attack_05_In_Anim</c> → (<c>Air_Attack_05</c>, 0) · <c>_Loop</c> 1 · <c>_Out</c> 2</item>
        /// <item><c>LightAttk3</c> → (<c>LightAttk</c>, 3)</item>
        /// </list>
        /// 번호도 단계도 없으면 false.
        /// </summary>
        public static bool TrySplitName(string name, out string prefix, out int order)
        {
            prefix = null;
            order = 0;
            if (string.IsNullOrEmpty(name)) return false;

            string s = name;
            foreach (var suffix in Suffixes)
                if (s.Length > suffix.Length && s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    s = s.Substring(0, s.Length - suffix.Length);

            for (int i = 0; i < Stages.Length; i++)
            {
                if (s.Length > Stages[i].Length && s.EndsWith(Stages[i], StringComparison.OrdinalIgnoreCase))
                {
                    prefix = s.Substring(0, s.Length - Stages[i].Length);
                    order = i;
                    return true;
                }
            }

            int end = s.Length;
            int start = end;
            while (start > 0 && char.IsDigit(s[start - 1])) start--;
            if (start == end || start == 0) return false;

            order = int.Parse(s.Substring(start, end - start));
            prefix = s.Substring(0, start).TrimEnd('_');
            return prefix.Length > 0;
        }

        /// <summary>
        /// 이름으로 후보 묶음을 만든다 — 접두가 같은 것끼리 순서대로. 2개 이상인 묶음만 돌려준다(값 = 입력 인덱스).
        /// 같은 (접두, 순서)가 둘이면 입력 순서를 지킨다.
        /// </summary>
        public static List<List<int>> GroupByName(IReadOnlyList<string> names)
        {
            var groups = new Dictionary<string, List<(int order, int index)>>(StringComparer.OrdinalIgnoreCase);
            var keys = new List<string>();
            for (int i = 0; i < names.Count; i++)
            {
                if (!TrySplitName(names[i], out string prefix, out int order)) continue;
                if (!groups.TryGetValue(prefix, out var list))
                {
                    list = new List<(int, int)>();
                    groups[prefix] = list;
                    keys.Add(prefix);
                }
                list.Add((order, i));
            }

            var result = new List<List<int>>();
            foreach (var key in keys)
            {
                var list = groups[key];
                if (list.Count < 2) continue;
                // 안정 정렬(같은 순서는 입력 순) — List.Sort는 불안정이라 인덱스로 결정한다.
                list.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : a.index.CompareTo(b.index));
                var ordered = new List<int>(list.Count);
                foreach (var item in list) ordered.Add(item.index);
                result.Add(ordered);
            }
            return result;
        }

        /// <summary>노드 하나의 클립 구간(클립 절대 초).</summary>
        public struct Segment
        {
            public float Start, Impact, End;
        }

        /// <summary>
        /// 다단 클립을 칼질마다 노드 구간으로 자른다. 노드 i = [앞 칼질 끝, 다음 칼질 시작], 첫 노드는 0부터, 마지막은 클립 끝까지.
        /// 칼질 사이 준비 동작이 다음 노드에 오지 않고 앞 노드의 마무리로 남는 것보다, 다음 칼질의 준비로 보이는 편이 키 입력과 맞는다 —
        /// 그래서 경계는 <b>앞 칼질의 끝</b>이다.
        /// </summary>
        public static Segment[] SplitSwings(IReadOnlyList<float> swingStarts, IReadOnlyList<float> swingEnds,
                                            IReadOnlyList<float> impacts, float clipLength)
        {
            int n = impacts.Count;
            var result = new Segment[n];
            for (int i = 0; i < n; i++)
            {
                float start = i == 0 ? 0f : swingEnds[i - 1];
                float end = i == n - 1 ? clipLength : swingStarts[i + 1];
                result[i] = new Segment { Start = start, Impact = impacts[i], End = Math.Max(end, start) };
            }
            return result;
        }
    }
}
