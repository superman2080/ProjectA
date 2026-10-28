namespace PatternSpace
{
    /// <summary>
    /// 합(노드 하나에 대응하는 두 배우의 공방)을 <b>지금 시작하라</b>는 신호의 페이로드.
    /// 노드 0 … n−2마다 정확히 한 번 나간다(마지막 노드는 결정타가 든다).
    ///
    /// <para>시작은 둘 중 먼저 오는 쪽이다 — <b>입력</b>(Good/Perfect 판정 순간, <see cref="ByInput"/> = true)
    /// 또는 <b>대체 재생</b>(그 노드의 Good 창이 닫힐 때까지 입력이 없을 때, false).
    /// 대체 재생에서는 소비자가 <c>Time.time − NodeTime</c>만큼 클립을 앞으로 감아 시작해
    /// <b>예정 시각에 시작한 것처럼</b> 보이게 한다 — 박이 어긋나지 않는다.</para>
    ///
    /// <para><b>판정 이벤트(<see cref="NodeJudgedInfo"/>)와 나눈 이유</b>: 체력은 "맞혔는가"를, 애니메이션은
    /// "지금 합이 나가는가"를 묻는다. 섞으면 대체 재생이 체력을 깎거나, 소비자마다 대체 재생 타이머를
    /// 하나씩 들게 된다. 타이머는 노드 시각을 이미 아는 <c>PatternHandler</c> 하나에 있다.</para>
    /// </summary>
    public readonly struct ExchangeCueInfo
    {
        /// <summary>이 합이 속한 패턴(모양 원본). 합 원소 리스트를 여기서 꺼낸다.</summary>
        public readonly Pattern Template;

        /// <summary>노드 위치(0 … NodeCount − 2). 곧 합 원소 인덱스다.</summary>
        public readonly int NodePosition;

        /// <summary>그 패턴의 노드 수.</summary>
        public readonly int NodeCount;

        /// <summary>그 노드의 예정 입력 시각(절대). 대체 재생의 감기 양 기준이다.</summary>
        public readonly float NodeTime;

        /// <summary>입력으로 시작했는가(true) · 창이 닫혀 대신 시작했는가(false).</summary>
        public readonly bool ByInput;

        /// <summary>
        /// 대체 재생에서 쓸 밀림 짝 세트(패턴 지정 세트, 없으면 공용 세트). 입력이거나 세트가 없으면 null.
        /// <b>세트 해석은 <c>PatternHandler</c>가 끝냈다</b> — 소비자는 공용 세트의 존재를 모른다.
        /// </summary>
        public readonly ExchangeMissSet MissSet;

        /// <summary><see cref="MissSet"/>에서 고른 짝 번호. 입력이거나 세트가 없으면 −1.</summary>
        public readonly int MissPairIndex;

        /// <summary>재생 중인 곡의 템포. 박 → 배속 환산에 쓴다. 모르면 0(배속 1).</summary>
        public readonly float Bpm;

        /// <summary>재시도본(또는 삽입본)인가.</summary>
        public readonly bool IsRetry;

        public ExchangeCueInfo(Pattern template, int nodePosition, int nodeCount, float nodeTime, bool byInput,
                               ExchangeMissSet missSet, int missPairIndex, float bpm, bool isRetry)
        {
            Template = template;
            NodePosition = nodePosition;
            NodeCount = nodeCount;
            NodeTime = nodeTime;
            ByInput = byInput;
            MissSet = missSet;
            MissPairIndex = missPairIndex;
            Bpm = bpm;
            IsRetry = isRetry;
        }

        /// <summary>
        /// 앞으로 감아야 할 실시간(초) = 예정 시각보다 <b>늦은 만큼</b>. 일찍 친 입력은 0(처음부터 재생).
        ///
        /// <para>노드 간격은 BPM이 정하고 입력은 Good 창(±<c>goodWindow</c>) 안에 들어오므로, 늦은 입력도 그 늦음만큼
        /// 시작선을 잘라 <b>예정 시각에 시작한 것과 같은 프레임</b>에서 재생한다 — 박이 밀리지 않는다.
        /// 대체 재생(창 끝)도 같은 식이다.</para>
        /// </summary>
        public float SkipSeconds(float now) => UnityEngine.Mathf.Max(now - NodeTime, 0f);

        /// <summary>
        /// 이 합에서 한 배우가 재생할 클립. 입력이면 그 배우의 합 원소 i, 대체 재생이면 밀림 짝의 그 배우 쪽,
        /// 짝이 없으면 합 원소 i로 폴백한다. 쓸 수 있는 것이 없으면 null.
        /// </summary>
        public ClipAlignment ResolveClip(System.Collections.Generic.IReadOnlyList<ClipAlignment> exchangeClips, bool player)
        {
            if (!ByInput && MissSet != null)
            {
                var pair = MissSet.PairAt(MissPairIndex);
                var missClip = pair != null ? (player ? pair.Player : pair.Enemy) : null;
                if (missClip != null && missClip.IsUsable) return missClip;
            }

            if (exchangeClips == null || NodePosition < 0 || NodePosition >= exchangeClips.Count) return null;

            var element = exchangeClips[NodePosition];
            return element != null && element.IsUsable ? element : null;
        }
    }
}
