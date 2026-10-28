using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 밀림 짝 목록. 놓친 노드(대체 재생)에서 두 배우가 함께 재생할 클립 쌍들이다.
    ///
    /// <para><b>패턴이 아니라 따로 둔 에셋이다</b> — 여러 패턴이 한 세트를 공유해, 노드마다 놓친 경우의 클립을
    /// 따로 저작하지 않는다. 패턴이 <c>Pattern.exchangeMissSet</c>으로 지정하고, 없으면
    /// <c>PatternHandler.defaultExchangeMissSet</c>(공용 세트)이 쓰인다.</para>
    ///
    /// <para>어느 짝을 쓸지는 <c>PatternHandler</c>가 고른다(<see cref="MissPairPicker"/>) — 지금까지 나온 짝과
    /// 다른 짝이 나오고, 플레이어와 적이 같은 짝의 양쪽을 재생한다.</para>
    /// </summary>
    [CreateAssetMenu(fileName = "ExchangeMissSet", menuName = "Scriptable Objects/Exchange Miss Set")]
    public class ExchangeMissSet : ScriptableObject
    {
        [Tooltip("밀림 짝들. 플레이어 = 밀리는 동작(수비), 적 = 밀어붙이는 동작(공격).")]
        [SerializeField] private List<ExchangeMissPair> pairs = new List<ExchangeMissPair>();

        public IReadOnlyList<ExchangeMissPair> Pairs => pairs;

        /// <summary>짝 수. <c>PatternHandler</c>는 클립을 모르고 이 개수만 보고 번호를 고른다.</summary>
        public int Count => pairs != null ? pairs.Count : 0;

        /// <summary>번호의 짝. 범위 밖이면 null.</summary>
        public ExchangeMissPair PairAt(int index) =>
            pairs != null && index >= 0 && index < pairs.Count ? pairs[index] : null;
    }
}
