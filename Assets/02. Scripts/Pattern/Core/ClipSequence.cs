using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 클립 재생 시간 계산. 런타임(<c>CharacterActionPlayer</c>)과 저작 툴(<c>Pattern Action Editor</c>·<c>Beat Clip Tool</c>)이
    /// <b>같은 함수</b>를 부르므로 두 그림이 어긋날 코드가 존재하지 않는다(<see cref="DuelGap"/>과 같은 자리·같은 규율).
    ///
    /// <para><b>단위는 '저작 초'다.</b> 클립마다 저작 배속(<see cref="ClipAlignment.Speed"/>)이 다르므로
    /// 클립 초를 저작 배속으로 나눈 값(= 배속 보정 없이 흐르는 실시간)을 쓴다. 합 클립의 박 → 배속
    /// (<see cref="BeatClip"/>)도 이 값을 '자연 길이'로 쓴다.</para>
    ///
    /// <para>예전의 리드인 시퀀스(마지막 클립 앞에 이어 붙여 비율 하나로 압축) 계산은 합(노드 반응)으로 바뀌며
    /// 삭제했다 — 합은 정렬 대상이 아니라 시작이 노드 신호이고 길이가 박이다(docs/DuelStandoff).</para>
    /// </summary>
    public static class ClipSequence
    {
        /// <summary>클립 하나의 저작 초(트림 전체). 못 쓰는 원소는 0 — 빈 슬롯이 리스트에 섞이는 것은 정상 상태다.</summary>
        public static float AuthoredDuration(ClipAlignment element)
        {
            if (element == null || !element.IsUsable) return 0f;
            return element.ResolvedDuration / element.Speed;
        }

        /// <summary>정렬 대상 클립의 <b>임팩트까지</b>의 저작 초. 임팩트 이후 잔여 트림은 포함하지 않는다.</summary>
        public static float AuthoredImpactSpan(ClipAlignment final)
        {
            if (final == null || !final.IsUsable) return 0f;
            return final.ResolvedImpactSpan / final.Speed;
        }

        /// <summary>
        /// 창에 맞추는 <b>압축 비율</b>. 창이 저작 길이를 감당하면 1이다.
        ///
        /// <para><b>1 미만으로 내려가지 않는다</b> — 저작 배속보다 느리게 재생하지 않는 기존 규칙
        /// (<c>Mathf.Clamp(needed, baseSpeed, cap)</c>의 하한)과 같다. 상한은 호출부가 건다.</para>
        /// </summary>
        public static float ResolveRatio(float authoredSpan, float availableTime)
        {
            if (authoredSpan <= 0f) return 1f;

            return Mathf.Max(authoredSpan / Mathf.Max(availableTime, 0.0001f), 1f);
        }
    }
}
