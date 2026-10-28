using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 박 → 배속 계산. 클립 재생 길이를 <b>초가 아니라 박 수</b>로 지정한 클립(합·밀림·견제)이 쓴다.
    /// 런타임(<c>CharacterActionPlayer</c>·<c>EnemyView</c>)과 툴(<c>Beat Clip Tool</c>)이 <b>같은 함수</b>를 부른다
    /// (<see cref="DuelGap"/>·<see cref="ClipSequence"/>와 같은 자리·같은 규율).
    ///
    /// <para><b>배속은 1 미만으로 내려가지 않는다</b> — 클립보다 긴 박을 요구하면 늘이지 않고 배속 1로 재생하며
    /// 클립이 일찍 끝난다(다음 노드가 끊는다). 박 수는 패턴(곡 무관)에, BPM은 곡에 살아서 이 원칙은 곡마다 다시
    /// 성립해야 한다 — 그래서 툴이 "몇 BPM까지 성립하는가"를 <see cref="FitsAt"/>으로 보여 준다.</para>
    ///
    /// <para><c>seconds</c>는 언제나 <see cref="ClipSequence.AuthoredDuration"/>(트림 길이 ÷ 저작 배속)이다 —
    /// 새 길이 개념이 없다.</para>
    /// </summary>
    public static class BeatClip
    {
        /// <summary>박 단위 기본값(16분음표). 채보 격자는 레벨마다 다르지만 가장 촘촘한 격자에 맞춘다.</summary>
        public const float DefaultStep = 0.25f;

        private const float Epsilon = 1e-4f;

        /// <summary>한 박의 길이(초). <paramref name="bpm"/>이 0 이하면 0(= 모른다).</summary>
        public static float BeatSeconds(float bpm) => bpm > 0f ? 60f / bpm : 0f;

        /// <summary>배속 1에서 이 길이가 몇 박인가. BPM을 모르면 0.</summary>
        public static float NaturalBeats(float seconds, float bpm)
        {
            float beat = BeatSeconds(bpm);
            return beat > 0f ? Mathf.Max(seconds, 0f) / beat : 0f;
        }

        /// <summary>
        /// 배속 ≥ 1을 만족하는 가장 긴 박(<paramref name="step"/> 단위 내림). 한 박 단위도 못 채우면 0 —
        /// 그런 클립은 박을 지정할 수 없다(배속 1로 재생되고 다음 노드가 끊는다).
        /// </summary>
        public static float MaxBeats(float seconds, float bpm, float step)
        {
            float natural = NaturalBeats(seconds, bpm);
            if (step <= 0f) return natural;

            float steps = Mathf.Floor(natural / step + Epsilon);
            return steps >= 1f ? steps * step : 0f;
        }

        /// <summary>
        /// 이 길이를 <paramref name="beats"/>박에 넣는 애니메이터 배속 배율. <b>1 미만으로 내려가지 않는다.</b>
        /// <paramref name="beats"/>나 BPM이 0 이하면 1(박 지정 없음 = 저작 배속 그대로).
        /// </summary>
        public static float PlaySpeed(float seconds, float beats, float bpm)
        {
            float beat = BeatSeconds(bpm);
            if (beats <= 0f || beat <= 0f || seconds <= 0f) return 1f;

            return Mathf.Max(1f, seconds / (beats * beat));
        }

        /// <summary>
        /// 이 BPM에서 <paramref name="beats"/>박이 배속 1 이상으로 성립하는가(= 클램프되지 않는가).
        /// 거짓이면 그 곡에서는 배속 1로 떨어져 클립이 박보다 일찍 끝난다. 박 지정이 없으면 언제나 참.
        /// </summary>
        public static bool FitsAt(float seconds, float beats, float bpm)
        {
            float beat = BeatSeconds(bpm);
            if (beats <= 0f || beat <= 0f) return true;

            return beats * beat <= seconds + Epsilon;
        }

        /// <summary>
        /// <paramref name="beats"/>박이 성립하는 <b>가장 느린 BPM</b>. 그보다 느린 곡에서는 배속 1로 떨어진다.
        /// 박 지정이 없으면 0.
        /// </summary>
        public static float MinBpm(float seconds, float beats)
        {
            if (beats <= 0f || seconds <= 0f) return 0f;
            return 60f * beats / seconds;
        }
    }
}
