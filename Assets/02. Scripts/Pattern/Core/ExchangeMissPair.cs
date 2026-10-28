using System;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 밀림 짝 하나 — 놓친 노드에서 <b>플레이어가 밀리는 클립과 적이 밀어붙이는 클립이 한 쌍</b>이다.
    /// <see cref="MashStrike"/>와 같은 꼴이고 같은 근거다: 두 리스트로 나누면 한쪽에만 원소를 넣는 순간
    /// 짝이 통째로 밀린다. 한 객체면 그 상태가 표현 불가능하다.
    ///
    /// <para>두 클립 모두 정렬 대상이 아니다 — 합 원소와 같이 <c>beats</c>(박 수)로 배속이 정해지고,
    /// 대체 재생이 감은 양만큼 앞으로 감아 시작한다.</para>
    /// </summary>
    [Serializable]
    public class ExchangeMissPair
    {
        [Tooltip("플레이어 쪽 — 밀리는 동작(속성: 수비).")]
        [SerializeField] private ClipAlignment player = new ClipAlignment();

        [Tooltip("적 쪽 — 밀어붙이는 동작(속성: 공격).")]
        [SerializeField] private ClipAlignment enemy = new ClipAlignment();

        public ClipAlignment Player => player;
        public ClipAlignment Enemy => enemy;
    }
}
