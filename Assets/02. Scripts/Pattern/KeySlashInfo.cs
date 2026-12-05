namespace PatternSpace
{
    /// <summary>키 입력 하나가 무엇이 됐는가(docs/KeySlashCombat).</summary>
    public enum KeySlashKind
    {
        /// <summary>링이 가리키는 키를 창 안에 눌렀다 — 정타.</summary>
        Matched,

        /// <summary>다른 키를 창 안에 눌렀다 — 변칙타(대미지는 들어가고 콤보는 끊긴다).</summary>
        OffKey,

        /// <summary>창 밖이다 — 헛손질(대미지 0, 콤보가 끊긴다). 판정 대상이 없을 때도 이것이다.</summary>
        Whiff,

        /// <summary>연타 타격. 콤보·대미지는 연타 경로(<c>OnMashHit</c>)가 따로 다룬다.</summary>
        Mash,

        /// <summary>
        /// 입력이 아니라 예정 시작 — <c>comboPlaysAlways</c> 콤보의 노드가 예정 시각까지 안 눌렸다(<c>PatternHandler.OnComboNodeCue</c>).
        /// 대미지·판정과 무관하고 클립만 정시에 친 것처럼 튼다(docs/ComboAlwaysPlay).
        /// </summary>
        Scheduled,
    }

    /// <summary>
    /// 키 입력 하나의 페이로드 — <c>PatternHandler.OnKeySlash</c>. 키를 누를 때마다 정확히 한 번 나간다
    /// (승계 직후·같은 키 채터링 무시 구간은 제외). 베기 애니메이션·헛손질 콤보 끊김·절단 각도가 이것을 듣는다.
    /// </summary>
    public readonly struct KeySlashInfo
    {
        /// <summary>눌린 키(0~8 = 키 1~9).</summary>
        public readonly int PointIndex;

        /// <summary>
        /// 이 키가 <b>연속으로</b> 눌린 횟수(0부터, 이번 입력 포함 전 — 직전 입력이 다른 키면 0). 변주 선택 <c>KeySlashSet.Resolve(key, PressCount)</c>의 입력이다 —
        /// 애니메이션과 절단 각도가 같은 수로 같은 변주를 고른다.
        /// </summary>
        public readonly int PressCount;

        public readonly KeySlashKind Kind;

        /// <summary>판정 대상 패턴(없으면 null).</summary>
        public readonly Pattern Template;

        /// <summary>판정한 노드 위치. 헛손질이면 −1.</summary>
        public readonly int NodePosition;

        /// <summary>패턴의 마지막 노드를 친 입력인가(헛손질이면 false).</summary>
        public readonly bool IsLastNode;

        /// <summary>판정 대상의 Deadline(없으면 NaN). 마지막 노드 베기를 임팩트 앵커에 맞추는 데 쓴다.</summary>
        public readonly float Deadline;

        /// <summary>곡 BPM(<c>PatternHandler.BeginSong</c>). 0이면 박 길이를 모른다(드릴·디버그).</summary>
        public readonly float Bpm;

        /// <summary>
        /// 이 입력 다음에 올 노트의 예정 시각(절대, <c>Time.time</c> 축). 판정 대상의 다음 노드, 없으면 큐의 다음 패턴 첫 노드.
        /// 없으면 NaN. 키 베기가 다음 노트 전에 끝나도록 배속을 정하는 데 쓴다(docs/KeySlashTool D20).
        /// </summary>
        public readonly float NextNoteTime;

        /// <summary>
        /// 판정한 노드의 예정 시각(절대, <c>Time.time</c> 축). 헛손질·예정 시작·연타면 NaN.
        /// 방어 노드의 접촉 시각(적 칼과 막는 칼이 만나는 순간)이 이것이다(docs/InputVariety D3).
        /// </summary>
        public readonly float NodeTime;

        /// <summary>판정이 Perfect인가(정타·변칙타만 의미가 있다). 패리 술어 <c>KeySlashSet.IsParry</c>가 본다.</summary>
        public readonly bool Perfect;

        public KeySlashInfo(int pointIndex, int pressCount, KeySlashKind kind, Pattern template, int nodePosition, bool isLastNode, float deadline,
                            float bpm = 0f, float nextNoteTime = float.NaN, bool animates = true,
                            float nodeTime = float.NaN, bool perfect = false)
        {
            NodeTime = nodeTime;
            Perfect = perfect;
            Animates = animates;
            Bpm = bpm;
            NextNoteTime = nextNoteTime;
            PointIndex = pointIndex;
            PressCount = pressCount;
            Kind = kind;
            Template = template;
            NodePosition = nodePosition;
            IsLastNode = isLastNode;
            Deadline = deadline;
        }

        /// <summary>
        /// 이 입력이 클립을 트는가. false = <c>comboPlaysAlways</c> 콤보가 판정 대상인 동안의 헛손질 · 이미 시작한 노드에 대한 늦은 입력 —
        /// 진행 중인 콤보 클립을 끊지 않는다(docs/ComboAlwaysPlay D5). 판정·점수·대미지·변주 기록은 그대로다. 정하는 곳은 <c>PatternHandler</c> 하나.
        /// </summary>
        public readonly bool Animates;

        /// <summary>적에게 닿는 입력인가(정타·변칙타).</summary>
        public bool Lands => Kind == KeySlashKind.Matched || Kind == KeySlashKind.OffKey;
    }
}
