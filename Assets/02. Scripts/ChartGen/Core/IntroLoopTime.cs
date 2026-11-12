namespace ChartGen
{
    /// <summary>
    /// 도입부 + 반복부 곡에서 채보 시각(도입부 시작 = 0)이 <b>어느 클립의 몇 초</b>인가(docs/IntroLoopSong).
    /// 도입부는 한 번, 반복부는 끝없이 반복된다. Unity API 비의존.
    ///
    /// <para>도입부 길이가 0이면 예전 단일 클립 곡과 같다(<c>t mod 반복부</c>).</para>
    /// </summary>
    public static class IntroLoopTime
    {
        /// <param name="chartTime">채보 시각(초). 음수는 0으로 본다.</param>
        /// <param name="introLength">도입부 길이(초). 0이면 도입부 없음.</param>
        /// <param name="loopLength">반복부 길이(초). 0 이하면 반복하지 않는다(그대로 돌려준다).</param>
        public static (bool inIntro, double clipTime) Locate(double chartTime, double introLength, double loopLength)
        {
            if (chartTime < 0) chartTime = 0;
            if (chartTime < introLength) return (true, chartTime);

            double t = chartTime - introLength;
            if (loopLength <= 0) return (false, t);

            double clip = t % loopLength;
            return (false, clip < 0 ? clip + loopLength : clip);
        }
    }
}
