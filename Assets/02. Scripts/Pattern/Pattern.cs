using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    public enum NodeType
    {
        Start,
        Progress,
        End
    }

    /// <summary>
    /// 패턴 종류 — 패턴 하나가 박을 어떤 입력 규칙으로 처리하는가(docs/NodeKindRefactor).
    /// <b>새 종류를 더하면 <see cref="Pattern"/>의 질문 속성(<c>NoteCount</c> 등)의 <c>switch</c>와 <see cref="NodeJudge"/>에서 시작한다.</b>
    /// ⚠ 서수가 직렬화 키다 — 새 값은 끝에 붙인다.
    /// </summary>
    public enum PatternKind
    {
        /// <summary>노드마다 키 하나를 박에 누른다.</summary>
        Normal = 0,

        /// <summary>연타 — 창 안에서 아무 키나 목표 타수만큼(§2-1).</summary>
        Mash = 1,
    }

    [Serializable]
    public class PatternData
    {
        [Range(0, 8)] public int index;
    }

    /// <summary>
    /// 패턴의 '모양 원본' 에셋. 진행 상태(입력 시각, 현재 위치 등)는 갖지 않는다 —
    /// 그것은 <see cref="ActivePattern"/>이 들고 있으며, 그래야 같은 템플릿을 쓰는 두 패턴이
    /// 동시에 살아 있어도 서로의 상태를 덮어쓰지 않는다.
    /// </summary>
    [CreateAssetMenu(fileName = "Pattern", menuName = "Scriptable Objects/Pattern")]
    public class Pattern : ScriptableObject
    {
        [SerializeField] private PatternData[] patternDatas;

        [Header("Combat Clips (EnemyCombat)")]
        [Tooltip("이 패턴에서 누가 휘두르는가. Enemy = 적 공격을 패링 / Player = 무방비 적을 공격.\n" +
                 "이 값이 아래 클립 슬롯의 표시 여부를 정한다. 한 패턴은 한 역할만 갖는다 — " +
                 "양쪽이 필요하면 패턴 에셋을 복제하라.")]
        [SerializeField] private EnemySpace.Attacker attacker = EnemySpace.Attacker.Player;

        [Tooltip("적이 이 패턴으로 휘두르는 공격.\n" +
                 "Attacker.Enemy: 플레이어가 패링해야 하는 적의 공격.\n" +
                 "Attacker.Player: 상호 공격 — 적이 견제 대신 같이 휘두른다. 실패하면 이 칼이 닿아 플레이어가 대미지를 입는다.\n" +
                 "비우면 무연출(Attacker.Player면 EnemyFeint 견제 경로로 돌아간다).")]
        [SerializeField] private ClipAlignment enemyAttack = new ClipAlignment();

        [Tooltip("적 공격을 받아치는 플레이어 패링. Attacker.Enemy일 때 재생된다. 비우면 무연출.")]
        [SerializeField] private ClipAlignment playerParry = new ClipAlignment();

        [Tooltip("무방비 적을 베는 플레이어 공격. Attacker.Player일 때 재생된다. 비우면 무연출.")]
        [SerializeField] private ClipAlignment playerAttack = new ClipAlignment();

        [Tooltip("노드마다 플레이어가 재생할 합 클립. 원소 i = 노드 i(0 … 노드 수 − 2). 마지막 노드는 결정타(위 슬롯)가 든다.\n" +
                 "노드 i가 Good/Perfect면 그 순간, 끝까지 입력이 없으면 그 노드의 예정 시각에 맞춰 재생된다(밀림 짝이 있으면 그것).\n" +
                 "재생 길이는 원소의 beats(박)로 정한다. ⚠ 정렬 대상이 아니다 — ImpactTime·extraImpactTimes를 찍지 말 것.\n" +
                 "저작은 Pattern Studio › 3 동작(Beat Clip Library에서 고르기).")]
        [UnityEngine.Serialization.FormerlySerializedAs("playerLeadInClips")]
        [SerializeField] private List<ClipAlignment> playerExchangeClips = new List<ClipAlignment>();

        [Tooltip("노드마다 적이 재생할 합 클립. 원소 i = 노드 i. 공격 패턴에서는 막기(수비), 방어 패턴에서는 치기(공격).\n" +
                 "플레이어 합과 같은 신호·같은 박으로 재생된다. 적의 결정타(EnemyAttack)가 시작했으면 그 뒤 원소는 버린다.")]
        [SerializeField] private List<ClipAlignment> enemyExchangeClips = new List<ClipAlignment>();

        [Tooltip("놓친 노드(대체 재생)에서 재생할 밀림 짝 세트. 비우면 PatternHandler의 공용 세트를 쓴다.\n" +
                 "공용 세트도 없으면 합 원소를 그대로 재생한다.")]
        [SerializeField] private ExchangeMissSet exchangeMissSet;

        [Tooltip("표적이 된 순간부터 임팩트까지 적이 하는 동작(견제). Attacker.Player일 때만 재생된다. 비우면 기본 Idle.\n" +
                 "⚠ ImpactTime을 찍지 말 것 — 트림 끝이 임팩트에 붙는 것이 기본 동작이다.\n" +
                 "⚠ 트림 0.8초 이하 권장. 실측상 그 길이가 배속 없이 들어가는 비율이 97%다(docs/EnemyFeint).")]
        [SerializeField] private ClipAlignment enemyFeint = new ClipAlignment();

        [Tooltip("적이 죽는 클립. 임팩트 프레임이 플레이어 공격 임팩트와 같은 시각에 오도록 배속을 역산해 재생한다.\n" +
                 "절단(시체 교체·폭발)은 이 클립의 트림 끝에 일어난다. 비우면 임팩트에 바로 갈라진다.\n" +
                 "⚠ ImpactTime은 트림 시작 근처에 찍을 것 — 배속이 클립 전체에 걸려 쓰러지는 속도까지 빨라진다.")]
        [SerializeField] private ClipAlignment enemyDeath = new ClipAlignment();

        [Tooltip("이 패턴에 맞은 적의 리액션. 성공했으나 처치되지 않을 때(사슬 중간 타격) 재생된다. Attacker.Player 전용.\n" +
                 "비우면 EnemyView의 knockBack 스테이트로 폴백한다.\n" +
                 "⚠ 트림 0.5초 이하 권장 — 임팩트에 정렬되므로 길면 다음 패턴의 견제 클립이 끊는다.")]
        [SerializeField] private ClipAlignment enemyHit = new ClipAlignment();

        [Tooltip("이 패턴을 막아낸 적의 리액션(패링). 실패하고 물러나지 않을 때 재생된다.\n" +
                 "비우면 EnemyView의 parry 스테이트로 폴백한다. 회피(물러남)는 이 슬롯을 쓰지 않는다.")]
        [SerializeField] private ClipAlignment enemyParry = new ClipAlignment();

        [Tooltip("판정 종료 시각(Deadline) 대비 ±초. 칼이 닿는 순간을 앞뒤로 민다.\n" +
                 "플레이어 칼 · 적 칼 · 시체 교체 · 투사체 · 카메라 큐가 전부 이 값 하나를 읽는다.")]
        [UnityEngine.Serialization.FormerlySerializedAs("sliceTargetImpactOffset")]
        [SerializeField] private float impactOffset;

        [Tooltip("결투 앵커 기준 ±m. 이 모션의 리치에 맞춘다. 0이면 씬 앵커 그대로.\n" +
                 "런타임 배치 · 합주 프리뷰 · 슬라이서 칼 평면 유도가 전부 이 값을 읽는다.")]
        [SerializeField] private float duelDistanceOffset;

        [Tooltip("성패로 적이 물러나는 거리(m). 적이 공격자일 때만 쓰인다(패링당해 밀려나는 거리). " +
                 "음수면 EnemyDirector.failRetreatDistance를 쓴다(기본 - 기존 패턴은 전부 이쪽이다). " +
                 "0이면 제자리에 선다. 물러날지 정하는 판단은 그대로고 거리만 이 값으로 바뀐다.")]
        [SerializeField] private float retreatDistance = -1f;

        [Tooltip("노드별 결투 간격·높이 커브(원소 i = 노드 i). 키 시간 = 그 노드가 끝나는 시각 기준 상대초\n" +
                 "(0 = 노드 입력 + 판정 창 + ImpactOffset, 마지막 노드면 임팩트), 값 = 절대 간격·높이(m).\n" +
                 "노드 i는 앞 노드가 끝난 뒤부터 자기가 끝날 때까지를 그린다. 빈 칸은 앞 노드 커브를 이어 쓰고, 전부 비면 상수 간격.\n" +
                 "저작은 Pattern Studio › 3 동작.")]
        [SerializeField] private List<NodeDuelCurve> nodeDuelCurves = new List<NodeDuelCurve>();

        [Tooltip("이 패턴이 상대하는 적들이 설 자리. <b>리스트 길이가 곧 교전 인원이다.</b>\n" +
                 "좌표는 임팩트 시점 플레이어를 원점으로 한 결투 축 로컬 평면(m) - y = 앞, x = 오른쪽.\n" +
                 "⚠ 비우면 마주보고 한 명(예전 경로). 저작은 Pattern Studio › 3 동작의 배치 패드.")]
        [SerializeField] private List<Vector2> engageOffsets = new List<Vector2>();

        [Header("Kind")]
        [Tooltip("패턴 종류. Mash(연타)면 아무 노드나 눌러 타수를 채우는 구간이 된다(노드 순서를 보지 않는다).\n" +
                 "⚠ 연타의 patternDatas는 정확히 1칸이어야 한다 — 그 자리가 게이지(포커스 링)가 앉는 곳이다.\n" +
                 "⚠ 연타는 Attacker.Player 전용.")]
        [SerializeField] private PatternKind kind = PatternKind.Normal;

        [Header("Mash (연타)")]

        [Tooltip("성공에 필요한 타수. 이 수까지는 입력마다 점수가 오르고, 그 이상은 애니메이션만 나온다.\n" +
                 "⚠ 창 전체가 아니라 '입력 마감'까지 안에 들어가야 한다 — 마감은 마무리 일격(playerAttack)의 와인드업만큼 앞당겨진다.")]
        [Min(1)]
        [SerializeField] private int mashTargetHits = 10;

        [Tooltip("타격마다 번갈아 쓰는 '베기 + 맞는 리액션' 쌍들. 각 클립은 ImpactTime '부터' 재생된다.\n" +
                 "⚠ 정렬 대상이 아니다 — 타격 시각은 플레이어가 정하므로 역산할 시각이 없다.\n" +
                 "비우면 무연출(아무 일도 안 일어난다). 저작은 Pattern Studio › 3 동작.")]
        [SerializeField] private List<MashStrike> mashStrikes = new List<MashStrike>();

        [Header("Slice")]
        [Tooltip("이 스윙이 만드는 절단면(canonical = 적 루트 로컬). 굽기 툴이 playerAttack의 임팩트 프레임에서\n" +
                 "유도해 기입한다 — 손으로 적지 않는다(Pattern Studio › 메시 절단의 '패턴 감사' 탭).\n" +
                 "런타임은 이 평면으로 적 정의의 절단 세트 중 가장 비슷한 것을 고른다. 비면 정의의 기본 세트.")]
        [SerializeField] private SliceSpace.SlicePlane bladePlane;

        [SerializeField, HideInInspector] private bool hasBladePlane;

        [Header("World Effects")]
        [Tooltip("이 패턴이 재생할 월드 이펙트들. 큐 하나가 '언제·어디에·어떤 조건에서'를 스스로 든다.\n" +
                 "개수 제한이 없으므로 칼날·플레이어·적·임팩트 지점에 각각 붙일 수 있다.\n" +
                 "저장은 Pattern Studio › 5 이펙트로 한다.")]
        [SerializeField] private List<PatternEffectCue> effectCues = new List<PatternEffectCue>();

        [Header("Combo (docs/ComboPattern)")]
        [Tooltip("노드별 콤보 변주(원소 i = 노드 i). 이 패턴의 노드를 <b>정타</b>로 치면 키 베기(KeySlashSet) 대신 이 클립 구간이 나간다.\n" +
                 "변칙타·헛손질은 그 키의 일반 베기 그대로다(편성된 키가 아니면 막힌다).\n" +
                 "비우면 예전 동작. 적 클립·절단면이 비면 KeySlashSet의 기본 맞는 동작 → 패턴 평면 → 적 기본 절단으로 폴백한다.\n" +
                 "저작은 Pattern Studio › 2 패턴 만들기(자동 생성).")]
        [SerializeField] private List<KeySlashSet.Variant> comboVariants = new List<KeySlashSet.Variant>();

        [Tooltip("켜면 변칙타·무입력이어도 노드마다 콤보 변주가 나간다(docs/ComboAlwaysPlay) — 이동이 곧 안무인 콤보용.\n" +
                 "입력이 없으면 그 노드의 예정 시각에 시작하고, 이미 시작한 노드는 늦은 입력이 다시 틀지 않는다. 헛손질은 콤보를 끊지 않는다.\n" +
                 "끄면 변칙타는 키의 일반 베기(막히는 그림)다.")]
        [SerializeField] private bool comboPlaysAlways;

        [Tooltip("전부 정타일 때 마지막 칼에 이 면들(노드 전체의 칼질)로 한꺼번에 갈라진다 — 적 정의별(docs/ComboAllCuts).\n" +
                 "하나라도 정타가 아니면 마지막 노드 변주의 면으로 갈라진다. 비면 예전 동작. Pattern Studio › 4 절단이 채운다.")]
        [SerializeField] private List<KeySlashSet.DefinitionCut> comboAllCuts = new List<KeySlashSet.DefinitionCut>();

        /// <summary>
        /// 연타가 아닌 패턴의 최소 노드 수. 1노트 패턴은 "이어 긋기"가 성립하지 않아 없앴다(docs/NoSingleNotePattern).
        /// 분할기·템플릿 라이브러리·수동 편집·Loop 저작·저장 검증이 전부 이 값을 읽는다 — 여러 곳에 2를 적으면 어긋난다.
        /// </summary>
        public const int MinNodeCount = 2;

        public IReadOnlyList<PatternData> AllData => patternDatas;

        /// <summary>
        /// 이 패턴에서 누가 휘두르는가. <b>패턴의 성질이지 채보 순간의 성질이 아니다</b> —
        /// 획 모양이 스윙 모션을 정하고, 그 모션이 공격으로 읽히는지 패링으로 읽히는지를 정한다.
        /// 한 패턴은 한 역할만 가지며, 양쪽이 필요하면 에셋을 복제한다.
        /// </summary>
        public EnemySpace.Attacker Attacker => attacker;

        /// <summary>적이 이 패턴으로 휘두르는 공격. <c>Attacker.Player</c>면 상호 공격이다(<see cref="CountersOnFail"/>).</summary>
        public ClipAlignment EnemyAttack => enemyAttack;

        /// <summary>
        /// <b>상호 공격 패턴인가</b> — 적이 견제(<see cref="EnemyFeint"/>) 대신 <b>진짜 공격을 같이 휘두르고</b>,
        /// 플레이어가 실패하면 그 칼이 닿아 대미지를 입는다.
        ///
        /// <para><b>새 필드가 없다.</b> <c>Attacker.Player</c> + <see cref="EnemyAttack"/> 배선은 원래
        /// <c>WarnUnusedSlots</c>가 "재생되지 않는 슬롯"으로 경고만 하던 <b>무의미한 조합</b>이었다 —
        /// 거기에 의미를 준다. bool을 따로 두면 "켰는데 클립이 없다"/"클립은 있는데 껐다"라는
        /// 어긋난 조합이 새로 생기지만, 클립 유무가 곧 의도면 그 부류가 원천 소멸한다.</para>
        ///
        /// <para><b>성공 경로에는 새 코드가 없다</b> — <c>EnemyDirector.ResolveReservation</c>이 이미
        /// 성공한 <c>Attacker.Player</c> 패턴에 <see cref="EnemyHit"/>을 임팩트에 정렬해 예약하고,
        /// 그것이 적의 공격 클립을 자기 임팩트 직전에 끊는다(<c>killOnSuccess</c>면 <see cref="EnemyDeath"/>가 끊는다).</para>
        /// </summary>
        public bool CountersOnFail =>
            attacker == EnemySpace.Attacker.Player && enemyAttack != null && enemyAttack.IsUsable;

        /// <summary>
        /// 이 패턴을 실패하면 <b>플레이어가 맞는가</b>. 진행(스테이지 종료 조건)이 이 값 하나로 갈린다 —
        /// 맞았으면 대가를 치른 것이므로 그 엔트리는 소비되고, 안 맞았으면 같은 자리를 다시 시도한다.
        ///
        /// <para><b>⚠ <c>CharacterActionPlayer.OnPlayerHit</c>을 구독해 판단할 수 없다.</b> 그 이벤트는
        /// 임팩트 시각(<c>Deadline + ImpactOffset</c>)에 나므로 <c>OnPatternComplete</c>(= <c>Deadline</c>)보다
        /// 늦다 — 완료 시점에는 아직 대미지가 안 들어와 있어서 "맞을 예정인데 아직 안 맞았다"를
        /// 재시도로 오판한다. 그래서 <b>패턴만 보고 아는 게터</b>여야 한다(§6이 "맞는 경우는 둘뿐"을 이미 못박았다).</para>
        ///
        /// <para><b>⚠ 기습 회피(§11-8) 실패로 맞은 것은 여기 안 들어간다</b> — 그건 패턴 밖의 사건이고
        /// 이 패턴의 대가가 아니다. 이 게터가 <see cref="Pattern"/>만 보므로 그 구분이 공짜로 성립한다.</para>
        /// </summary>
        public bool HitsOnFail => attacker == EnemySpace.Attacker.Enemy || CountersOnFail;

        /// <summary>적 공격을 받아치는 플레이어 패링(<c>Attacker.Enemy</c>).</summary>
        public ClipAlignment PlayerParry => playerParry;

        /// <summary>무방비 적을 베는 플레이어 공격(<c>Attacker.Player</c>).</summary>
        public ClipAlignment PlayerAttack => playerAttack;

        /// <summary>
        /// 노드마다 플레이어가 재생할 <b>합 클립</b>. 원소 i = 노드 i(0 … 노드 수 − 2), 마지막 노드는 결정타
        /// (<see cref="PlayerAttack"/>/<see cref="PlayerParry"/>)가 든다.
        ///
        /// <para><b>정렬 대상이 아니다</b> — 시작은 그 노드의 입력(또는 대체 재생) 신호
        /// (<c>PatternHandler.OnExchangeCue</c>)이고 길이는 원소의 박 수(<see cref="ClipAlignment.Beats"/>)다.
        /// 결정타의 임팩트 정렬(§6)은 한 줄도 안 바뀐다.</para>
        ///
        /// <para><b>리스트가 하나뿐인 이유</b>: "한 패턴은 한 역할만 갖는다"가 이미 참이라
        /// 역할별로 나누면 언제나 하나는 죽은 데이터다. 방어 패턴에서는 같은 리스트가 '받아내기'를 든다.</para>
        /// </summary>
        public IReadOnlyList<ClipAlignment> PlayerExchangeClips => playerExchangeClips;

        /// <summary>노드마다 적이 재생할 합 클립. 원소 i = 노드 i. 공격 패턴에서는 막기, 방어 패턴에서는 치기다.</summary>
        public IReadOnlyList<ClipAlignment> EnemyExchangeClips => enemyExchangeClips;

        /// <summary>
        /// 놓친 노드에서 재생할 밀림 짝 세트(패턴 지정). 비면 <c>PatternHandler</c>가 공용 세트로 폴백한다 —
        /// 그 해석은 <c>PatternHandler</c> 한 곳에서 끝난다(소비자는 <see cref="ExchangeCueInfo.MissSet"/>만 본다).
        /// </summary>
        public ExchangeMissSet ExchangeMissSet => exchangeMissSet;

        /// <summary>합 클립이 하나라도 있는가(플레이어 쪽).</summary>
        public bool HasPlayerExchange => AnyUsable(playerExchangeClips);

        /// <summary>합 클립이 하나라도 있는가(적 쪽).</summary>
        public bool HasEnemyExchange => AnyUsable(enemyExchangeClips);

        /// <summary>
        /// 이 패턴에서 합이 나오는가(어느 배우든). 합이 있으면 그 패턴의 동작이 <b>첫 노드부터</b> 시작하므로
        /// 결투 도착 마감과 견제의 앵커가 첫 노드로 당겨진다(Plan 2 D-4 · Plan 3 D-2).
        /// </summary>
        public bool HasExchange => HasNodeReactions && (HasPlayerExchange || HasEnemyExchange);

        private static bool AnyUsable(List<ClipAlignment> list)
        {
            if (list == null) return false;

            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].IsUsable) return true;

            return false;
        }

        /// <summary>
        /// 연타 패턴인가. <b>노드의 나열이 아니라 타수를 세는 구간</b>이라 판정 규칙이 통째로 갈린다 —
        /// 어느 인덱스든 유효타이고, 정해진 시각이 없고, 위치가 밀리지 않는다.
        ///
        /// <para><b>목표 타수를 <see cref="AllData"/>로 표현할 수 없어서</b> 별도 필드가 됐다 —
        /// 노드 하나하나가 시각을 가지므로 20타를 20칸으로 적으면 타이밍 판정이 붙는다 — 연타는 "몇 번"만 묻는다.
        /// 여기서 <c>patternDatas</c>는 <b>게이지가 앉을 자리 하나</b>만 뜻한다.</para>
        /// </summary>
        public bool IsMash => Kind == PatternKind.Mash;

        /// <summary>패턴 종류. 새 종류의 규칙은 아래 질문 속성들의 <c>switch</c>에 더한다.</summary>
        public PatternKind Kind => kind;

        // ───────────── 종류별 질문(docs/NodeKindRefactor) — 새 종류는 여기의 switch에 더한다 ─────────────

        /// <summary>
        /// 이 패턴의 노트 수 — 적 체력(<c>ChartPlayer</c>)·채점 총량과 뺄셈(<c>ScoreDirector</c>)·채보 창 사슬 체력이 같은 값을 본다.
        /// 연타는 노드 수(게이지 자리 1칸)가 아니라 목표 타수다. ⚠ 방어 0 같은 쓰는 쪽 규칙은 여기 넣지 않는다.
        /// </summary>
        public int NoteCount => Kind switch
        {
            PatternKind.Mash => MashTargetHits,
            _ => patternDatas != null ? patternDatas.Length : 0,
        };

        /// <summary>채보 엔트리가 들어야 할 시각 수(<c>SongChartEntry.onsetTimes</c>). 연타는 창의 시작 · 끝 둘이다.</summary>
        public int ChartTimeCount => Kind switch
        {
            PatternKind.Mash => 2,
            _ => patternDatas != null ? patternDatas.Length : 0,
        };

        /// <summary>
        /// 노드마다 반응(적 키 반응 · 노드 히트스톱 · 합 · 콤보 예정 시작)이 나가는가.
        /// 연타는 노드 단위 반응이 없고 타격마다 <c>OnMashHit</c>가 대신한다.
        /// </summary>
        public bool HasNodeReactions => Kind switch
        {
            PatternKind.Mash => false,
            _ => true,
        };

        /// <summary>
        /// 결정타(<see cref="PlayerAttack"/>)를 특별 처치와 상관없이 <b>늘</b> 예약하는가.
        /// 일반 공격 패턴은 결정타가 특별 처치 전용이고(§1-1), 연타는 창 끝 마무리 일격에 입력 마감이 묶여 있어 늘 예약한다(§2-1).
        /// </summary>
        public bool AlwaysReservesFinisher => Kind switch
        {
            PatternKind.Mash => true,
            _ => false,
        };

        /// <summary>성공에 필요한 타수. 이 수까지가 점수 대상이고 그 이상은 연출만이다.</summary>
        public int MashTargetHits => Mathf.Max(mashTargetHits, 1);

        /// <summary>타격마다 번갈아 쓰는 '베기 + 리액션' 쌍들. 각 원소는 <c>ImpactTime</c>부터 재생된다(정렬 대상이 아니다).</summary>
        public IReadOnlyList<MashStrike> MashStrikes => mashStrikes;

        /// <summary>재생할 타격 클립이 하나라도 있는가. 없으면 연타가 무연출로 지나간다.</summary>
        public bool HasMashStrikes
        {
            get
            {
                if (mashStrikes == null) return false;

                for (int i = 0; i < mashStrikes.Count; i++)
                    if (mashStrikes[i] != null && mashStrikes[i].IsUsable) return true;

                return false;
            }
        }

        /// <summary>
        /// <paramref name="hitNumber"/>번째 타격(1부터)이 쓸 쌍. 리스트를 순환한다.
        ///
        /// <para><b>⚠ 커서를 들지 않는 것이 핵심이다.</b> 이 값을 보는 곳이 셋인데
        /// (플레이어 클립 · 적 리액션 · 월드 이펙트) 각자 커서를 돌리면 언젠가 어긋나
        /// <b>다른 모션에 다른 리액션이 붙는다</b>. 누적 타수에서 유도하면 셋이 같은 답을 볼 수밖에 없다.</para>
        ///
        /// <para>빈 원소를 건너뛰지 않는다 — 그러면 순환 위치가 데이터에 따라 달라져 위 보장이 깨진다.
        /// 빈 원소는 <b>그 타격이 무연출</b>이라는 뜻이고, <c>OnValidate</c>가 경고한다.</para>
        /// </summary>
        public MashStrike MashStrikeFor(int hitNumber)
        {
            if (mashStrikes == null || mashStrikes.Count == 0) return null;

            int index = (Mathf.Max(hitNumber, 1) - 1) % mashStrikes.Count;
            return mashStrikes[index];
        }

        /// <summary>
        /// 연타 입력이 <b>Deadline보다 얼마나 일찍 닫히는가</b>(초). 마무리 일격(<see cref="PlayerAttack"/>)의
        /// 와인드업과 같은 값이다.
        ///
        /// <para><b>⚠ 이 값이 없으면 마무리 일격이 매번 끊긴다.</b> 그 클립은 <c>임팩트 − 와인드업</c>에 시작하는데
        /// 초과 타격은 계속 하도록 권장되고(연출만 나온다), 타격 하나하나가 새 <c>PlaySlot</c>이라
        /// 마무리를 처음부터 다시 시작시킨다 → 와인드업이 완주하지 못한 채 임팩트가 도착해
        /// <b>칼이 지나가지 않았는데 몸이 갈라진다</b>.</para>
        ///
        /// <para><b>저작 필드를 만들지 않고 유도하는 이유</b>: 와인드업은 이미 <c>playerAttack</c>의
        /// 트림·임팩트·배속에 들어 있다. 손으로 한 번 더 적으면 두 값이 언젠가 갈라진다.
        /// 슬롯이 비면 0 — 즉 <b>마무리 일격이 없는 연타</b>가 분기가 아니라 데이터로 표현된다.</para>
        /// </summary>
        public float MashInputDeadlineLead => ClipSequence.AuthoredImpactSpan(playerAttack);

        /// <summary>
        /// 플레이어의 클립 시퀀스가 <b>임팩트보다 얼마나 먼저 시작하는가</b>(저작 초).
        /// <c>CharacterActionPlayer</c>의 <c>pendingScheduleStart</c>를 역산하는 것과 같은 값이다.
        ///
        /// <para>⚠ <b>정지 예산 F를 모른다 — 도착 마감에는 <c>CharacterActionPlayer.ResolveFinalStart</c>를 쓴다</b>(docs/ArrivalSnap B). 이 값은 액션 플레이어가 없을 때의 폴백이다. 예전 근거: <c>EnemyDirector</c>는 원래 <b>적 클립</b>으로만
        /// 마감을 잡는데, <c>Attacker.Player</c> 패턴에는 그 클립이 없어 마감이 임팩트 그 자체가 된다 —
        /// 그러면 플레이어가 <b>자기 와인드업이 도는 내내 미끄러진다</b>(애니메이션 도중 다음 적에게 접근).
        /// 커브를 든 패턴만 우연히 멀쩡했던 것은 <c>BuildDuelPlan</c>이 <c>DuelCurveStartTime</c>으로
        /// 마감을 따로 앞당기기 때문이다.</para>
        ///
        /// <para><b>저작 필드를 만들지 않는다</b> — 와인드업은 이미 슬롯의 트림·임팩트·배속에 들어 있다
        /// (<see cref="MashInputDeadlineLead"/>와 같은 관용구). 슬롯이 비면 0이라 <b>무연출 패턴은 예전 동작</b>이다.
        /// 합 클립은 여기 안 들어간다 — 합이 있으면 마감이 아예 첫 노드로 당겨진다(<see cref="HasExchange"/>).</para>
        /// </summary>
        public float PlayerSwingLead => ClipSequence.AuthoredImpactSpan(
            attacker == EnemySpace.Attacker.Enemy ? playerParry : playerAttack);

        /// <summary>
        /// 표적이 된 순간부터 임팩트까지 적이 하는 동작(<c>Attacker.Player</c>일 때만).
        ///
        /// <para><b>임팩트가 없는 슬롯이다.</b> 닿지 않는 동작이므로 <c>ImpactTime</c>을 찍지 않고,
        /// 그러면 <see cref="ClipAlignment"/>가 트림 끝을 임팩트로 폴백해 <b>클립 끝이 임팩트 시각에 붙는다</b>.</para>
        ///
        /// <para>비어 있으면 적은 기본 Idle로 서 있는다(예전 동작). 이 슬롯은 그 정지 구간을 메우기 위한 것이다.</para>
        /// </summary>
        public ClipAlignment EnemyFeint => enemyFeint;

        /// <summary>
        /// 적이 죽는 클립. <b>런타임에 재생된다</b> — 임팩트 프레임을 <c>Deadline + ImpactOffset</c>에 맞추고
        /// <b>트림 끝에서 절단</b>이 일어난다. 굽기 툴은 그 트림 끝 포즈로 절단 프록시를 굽는다.
        /// </summary>
        public ClipAlignment EnemyDeath => enemyDeath;

        /// <summary>
        /// 이 패턴에 <b>맞았는데 죽지 않은</b> 적의 리액션(사슬 중간 타격). <c>Attacker.Player</c> 전용.
        ///
        /// <para><b>패턴이 소유하는 이유는 공격 클립과 같다</b> — 획 모양이 스윙을 정하고, 그 스윙이
        /// 어느 방향으로 젖혀지는지를 정한다. 고정 스테이트 이름이면 가로베기든 내려베기든 같은 모션이 나온다.</para>
        ///
        /// <para>비어 있으면 <c>EnemyView</c>의 <c>knockBackStateName</c>으로 폴백한다(기존 동작).</para>
        /// </summary>
        public ClipAlignment EnemyHit => enemyHit;

        /// <summary>
        /// 이 패턴을 <b>막아낸</b> 적의 리액션(제자리 패링). 물러나는 회피는 이 슬롯을 쓰지 않는다 —
        /// 회피는 클립·후퇴 이동·무대 경계 클램프가 한 덩어리라 <see cref="ClipAlignment"/> 하나로 끝나지 않는다.
        ///
        /// <para>비어 있으면 <c>EnemyView</c>의 <c>parryStateName</c>으로 폴백한다(기존 동작).</para>
        /// </summary>
        public ClipAlignment EnemyParry => enemyParry;

        /// <summary>
        /// 임팩트 시각을 Deadline 기준으로 미는 값(초). <b>모든 임팩트의 공통 앵커 보정이다</b> —
        /// 플레이어 칼·적 칼·시체 교체·투사체·카메라 큐가 전부 이것 하나를 읽으므로,
        /// 여기 값을 바꾸면 그 다섯이 <b>같이</b> 움직인다(어긋날 수가 없다).
        /// </summary>
        public float ImpactOffset => impactOffset;

        /// <summary>
        /// 결투 앵커 기준 거리 보정(m). <b>절대 거리가 아니라 보정값이다</b> —
        /// 씬 앵커는 카메라 구도가 정하고, 여기서는 이 모션의 리치만 조정한다.
        /// 그래서 씬 튜닝과 패턴 저작이 서로를 깨뜨리지 않는다.
        /// </summary>
        public float DuelDistanceOffset => duelDistanceOffset;

        /// <summary>
        /// 이 패턴에서 적이 물러날 거리(m). <b>음수면 "지정 안 함"</b>이고 디렉터의 기본값을 쓴다 -
        /// 0은 이미 "제자리"라는 뜻을 갖고 있어(<c>EnemyView.Resolve</c>의 <c>parried</c> 식) 미지정으로 쓸 수 없다.
        ///
        /// <para><b>거리만 정한다.</b> 물러날지 말지(창이 감당하는가 · 사슬 중간인가 · 연타인가)는
        /// 여전히 <c>EnemyDirector</c>가 정하며, 그 판단이 "물러난다"로 났을 때 쓰는 값이 여기다.</para>
        /// </summary>
        /// <remarks>적이 공격자일 때만 읽는다 - 그래서 인스펙터도 그때만 이 필드를 그린다(PatternEditor).</remarks>
        public float RetreatDistance => retreatDistance;

        /// <summary>
        /// 노드별 결투 간격·높이 커브(원소 i = 노드 i). 키 시간은 <b>그 노드가 끝나는 시각 기준 상대초</b>이고
        /// 값은 절대 간격·높이(m)다. 계산 규칙은 <see cref="DuelGap"/>이 든다.
        /// </summary>
        public IReadOnlyList<NodeDuelCurve> NodeDuelCurves => nodeDuelCurves;

        /// <summary>툴이 노드 커브를 고칠 때 쓰는 원본 리스트(없으면 만든다).</summary>
        public List<NodeDuelCurve> EditorNodeDuelCurves => nodeDuelCurves ??= new List<NodeDuelCurve>();

        /// <summary>
        /// 툴이 노드 간격을 모를 때 쓰는 근사(120 BPM · 1박). 런타임은 채보의 실제 입력 시각을 쓴다.
        /// 임팩트(<c>relTime = 0</c>)는 언제나 마지막 노드 구간이라 그 시각의 간격은 이 근사에 안 흔들린다.
        /// </summary>
        public const float ToolNodeGapSeconds = 0.5f;

        /// <summary><see cref="ToolNodeGapSeconds"/> 간격으로 본 노드 끝 시각들(임팩트 기준).</summary>
        public float[] ToolNodeEndRel() => DuelGap.EvenNodeEndRel(patternDatas != null ? patternDatas.Length : 1, ToolNodeGapSeconds);

        /// <summary>이 패턴이 높이를 시간 함수로 그리는가. 없으면 지면에 붙어 있다.</summary>
        public bool HasDuelHeightCurve => DuelGap.HasHeight(nodeDuelCurves);

        /// <summary><paramref name="relTime"/>(임팩트 기준 상대초)에서의 높이(m). 커브가 없으면 0.</summary>
        public float DuelHeightAt(float relTime, IReadOnlyList<float> nodeEndRel) =>
            DuelGap.HeightAt(nodeDuelCurves, nodeEndRel, relTime);

        /// <summary>
        /// 이 패턴이 상대하는 적들의 자리(임팩트 시점 플레이어 기준 결투 축 로컬 평면, m).
        /// <b>비어 있으면 마주보고 한 명</b>이고 그것이 기존 동작이다.
        /// </summary>
        public IReadOnlyList<Vector2> EngageOffsets => engageOffsets;

        /// <summary>
        /// 이 패턴이 <b>동시에 상대하는 적 수</b>. <b>배치 리스트의 길이가 곧 인원이다</b>(최소 1) —
        /// 인원을 별도 필드로 들면 "인원 3인데 오프셋 2개"라는 어긋난 조합이 표현 가능해진다.
        ///
        /// <para><c>ChartPlayer</c>가 총원(처치 수의 합)과 동시 인원 하한을 여기서 센다(docs/CombatLegibility).</para>
        /// </summary>
        public int EngagedCount => EngageSlots.CountOf(engageOffsets);

        /// <summary>이 패턴이 시간 함수로 간격을 그리는가. 비면 예전 상수 경로다.</summary>
        public bool HasDuelDistanceCurve => DuelGap.HasDistance(nodeDuelCurves);

        /// <summary>
        /// 커브의 첫 키 시각(임팩트 기준 상대초). 커브가 없으면 0.
        /// <b>결투 배치의 기준 시각</b>이다 — 그 시각의 값으로 자리를 잡고 그 시각까지 도착한다.
        /// </summary>
        public float DuelCurveStartTime(IReadOnlyList<float> nodeEndRel) => DuelGap.StartTime(nodeDuelCurves, nodeEndRel);

        /// <summary>
        /// 커브의 마지막 키 시각(임팩트 기준 상대초). 커브가 없으면 0.
        ///
        /// <para><b>이 값이 곧 "이 패턴이 위치를 언제까지 소유하는가"다.</b> 임팩트 이후 키를 찍으면
        /// 다음 패턴의 결투 계획이 그 구간 <b>안에</b> 도착하므로(계획은 임팩트보다 먼저 온다),
        /// <c>PlayerCombatMover</c>가 이 값까지 인수인계를 미룬다 — 안 미루면 임팩트 이후 키가
        /// <b>한 번도 재생되지 않는 죽은 데이터</b>가 된다.</para>
        /// </summary>
        public float DuelCurveEndTime(IReadOnlyList<float> nodeEndRel) => DuelGap.EndTime(nodeDuelCurves, nodeEndRel);

        /// <summary>
        /// 이 패턴이 <b>플레이어를 적 반대편에 세운 채 끝나는가</b>(커브 마지막 키 값이 음수).
        ///
        /// <para>그런 패턴이 끝나면 <c>EnemyDirector</c>가 결투 축을 뒤집는다 — 뚫고 지나간 자리가
        /// 다음 교전의 앞자리가 된다. 안 뒤집으면 다음 계획이 적 건너편에 잡혀
        /// <b>플레이어가 적을 관통해 원래 자리로 되돌아온다</b>(<c>docs/DuelDistanceCurve/</c>).</para>
        /// </summary>
        public bool DuelCurveEndsBehind(IReadOnlyList<float> nodeEndRel) => DuelGap.EndsBehind(nodeDuelCurves, nodeEndRel);

        /// <summary>
        /// 이 패턴의 <paramref name="relTime"/>(임팩트 기준 상대초)에서 둘이 유지할 간격(m).
        /// <b>런타임과 툴 프리뷰가 같은 함수를 부른다</b> — 두 그림이 어긋날 코드가 존재하지 않는다.
        ///
        /// <para>커브 경로에는 하한 클램프가 없다 — <b>음수(적을 지나침)가 이 기능의 목적</b>이기 때문이다.
        /// 구간 밖은 <see cref="AnimationCurve.Evaluate"/>의 기본 Clamp가 끝 키 값으로 홀드한다.</para>
        /// </summary>
        public float DuelGapAt(float relTime, float baseDistance, IReadOnlyList<float> nodeEndRel) =>
            DuelGap.At(nodeDuelCurves, nodeEndRel, relTime, baseDistance, duelDistanceOffset);

        /// <summary>
        /// 이 패턴이 재생할 월드 이펙트 큐들. <b>슬롯이 아니라 리스트인 이유</b>는
        /// 개수와 시점이 코드가 아니라 저장 단계에서 정해지기 때문이다(<see cref="PatternEffectCue"/>).
        /// </summary>
        /// <summary>
        /// 이 스윙이 만드는 절단면. <b>좌표계는 적 루트 로컬</b>(표준 결투 배치에서 유도한 canonical 평면)이라
        /// 적 종류를 넘나들며 비교할 수 있다 — 굽기에 쓰는 메쉬 로컬 평면과 사는 공간이 다르다.
        ///
        /// <para><b>패턴은 <see cref="SliceSpace.SliceSet"/>을 직접 참조하지 않는다.</b> 시체 프리팹 안에는
        /// 그 적의 스켈레톤 사본이 들어 있어 세트는 원리적으로 적 모델을 넘나들 수 없다 — 패턴이 세트를 들면
        /// "세트는 패턴이 고르고 죽는 적은 링에서 고른다"가 되어 <b>엉뚱한 몸이 갈라지는 상태가 표현 가능</b>해진다.
        /// 패턴이 말할 수 있는 것은 '어느 각도'까지이고, 세트의 소유자는 <c>EnemyDefinition</c>으로 남는다.</para>
        /// </summary>
        public SliceSpace.SlicePlane BladePlane => bladePlane;

        /// <summary>칼 평면이 유도돼 있는가. 없으면 런타임이 적 정의의 기본 세트로 폴백한다.</summary>
        public bool HasBladePlane => hasBladePlane;

#if UNITY_EDITOR
        /// <summary>
        /// 합 리스트를 노드 수 − 1칸으로 늘린다(저작 툴이 칸을 고정해 그린다 — 빈 칸 = 그 노드는 합 없음).
        /// 줄이지는 않는다(넘친 원소는 <c>OnValidate</c>가 경고만 한다 — 저작자가 지울지 정한다).
        /// </summary>
        public void EditorEnsureExchangeLength()
        {
            int want = Mathf.Max((patternDatas != null ? patternDatas.Length : 0) - 1, 0);
            playerExchangeClips ??= new List<ClipAlignment>();
            enemyExchangeClips ??= new List<ClipAlignment>();

            while (playerExchangeClips.Count < want) playerExchangeClips.Add(new ClipAlignment());
            while (enemyExchangeClips.Count < want) enemyExchangeClips.Add(new ClipAlignment());
        }

        /// <summary>
        /// 콤보 변주를 노드 수만큼 늘린다 — 저작 툴이 노드마다 칸을 그리므로 칸이 없으면 그 노드의 편집이 저장될 곳이 없다.
        /// 줄이지는 않는다(<see cref="EditorEnsureExchangeLength"/>와 같은 규칙). 콤보가 아니면 아무것도 안 한다.
        /// </summary>
        public void EditorEnsureComboLength()
        {
            if (comboVariants == null || comboVariants.Count == 0) return;
            int want = patternDatas != null ? patternDatas.Length : 0;
            while (comboVariants.Count < want) comboVariants.Add(new KeySlashSet.Variant());
        }

        /// <summary>
        /// 툴 전용 — 일반 공격 패턴을 콤보로 바꾼다(docs/PatternToCombo). 노드 0…n−2 ← 합 슬롯, 마지막 노드 ← 결정타.
        /// 옛 슬롯은 지우지 않는다(콤보 변주를 비우면 원래 패턴으로 돌아간다). 박 라이브러리 연결·절단면은 옮기지 않는다.
        /// </summary>
        /// <returns>채운 노드 수. <paramref name="missingImpact"/> = 클립은 있는데 Impact가 비어 있는 노드 번호들.</returns>
        public int EditorConvertToCombo(List<int> missingImpact)
        {
            missingImpact?.Clear();
            int nodes = patternDatas != null ? patternDatas.Length : 0;
            if (nodes == 0 || HasCombo || IsMash || attacker != EnemySpace.Attacker.Player) return 0;

            comboVariants ??= new List<KeySlashSet.Variant>();
            comboVariants.Clear();
            int filled = 0;
            for (int i = 0; i < nodes; i++)
            {
                bool last = i == nodes - 1;
                var player = last ? playerAttack : At(playerExchangeClips, i);
                var enemy = last ? null : At(enemyExchangeClips, i);
                var v = new KeySlashSet.Variant { clip = CopyClip(player), enemyClip = CopyClip(enemy) };
                comboVariants.Add(v);
                if (!v.clip.IsUsable) continue;
                filled++;
                if (v.clip.ImpactTime <= 0f) missingImpact?.Add(i);
            }
            if (filled == 0) comboVariants.Clear(); // 빈 원소만 남기면 콤보도 아니면서 OnValidate 경고 대상이 된다
            return filled;

            static ClipAlignment At(List<ClipAlignment> list, int i) => list != null && i < list.Count ? list[i] : null;

            static ClipAlignment CopyClip(ClipAlignment src)
            {
                var c = new ClipAlignment();
                if (src == null || !src.IsUsable) return c;
                c.EditorAssign(src.Clip, src.StartOffset, src.Duration, src.ImpactTime, src.RawSpeed, src.Beats);
                c.EditorSetExtraImpacts(src.EditorExtraImpactTimes);
                return c;
            }
        }

        /// <summary>툴 전용 — 노드 <paramref name="node"/>의 인덱스(0~8 = 키 1~9)를 바꾼다. 노드 수가 안 바뀌어 다른 데이터는 그대로다.</summary>
        public void EditorSetNodeKey(int node, int index)
        {
            if (patternDatas == null || node < 0 || node >= patternDatas.Length) return;
            patternDatas[node] = new PatternData { index = Mathf.Clamp(index, 0, 8) };
        }

        /// <summary>노드를 더하거나 뺄 수 있는가 — 연타는 정확히 1칸(게이지 자리)이라 안 된다.</summary>
        public bool EditorCanAddNode => !IsMash;

        /// <summary>노드를 지울 수 있는가 — 연타가 아니고 <see cref="MinNodeCount"/>보다 많을 때만.</summary>
        public bool EditorCanRemoveNode => !IsMash && patternDatas != null && patternDatas.Length > MinNodeCount;

        /// <summary>
        /// 툴 전용 — 끝에 노드 하나를 더하고 노드 수에 묶인 리스트를 맞춘다(docs/PatternNodeEdit D3).
        /// 콤보면 빈 변주 칸 · 합 칸을 늘리고, 콤보 전체 칼질 면은 낡으므로 비운다. 거리 커브는 빈 칸이 앞 노드를 이어 쓰므로 그대로다.
        /// </summary>
        public void EditorAddNode(int index)
        {
            if (!EditorCanAddNode) return;
            var list = new List<PatternData>(patternDatas ?? new PatternData[0]) { new PatternData { index = Mathf.Clamp(index, 0, 8) } };
            patternDatas = list.ToArray();

            EditorEnsureComboLength();
            if (playerExchangeClips?.Count > 0 || enemyExchangeClips?.Count > 0) EditorEnsureExchangeLength();
            comboAllCuts?.Clear();
        }

        /// <summary>
        /// 툴 전용 — 노드 <paramref name="node"/>를 지우고 노드 수에 묶인 리스트를 맞춘다(docs/PatternNodeEdit D3·D5).
        /// 이펙트 큐 중 그 노드를 가리키던 것은 지우지 않고 −1(모든 노드)로 바꾸고, 뒤 노드를 가리키던 것은 하나씩 당긴다.
        /// 돌려주는 값은 −1로 바뀐 큐 수다.
        /// </summary>
        public int EditorRemoveNode(int node)
        {
            if (!EditorCanRemoveNode || node < 0 || node >= patternDatas.Length) return 0;
            int count = patternDatas.Length;

            var list = new List<PatternData>(patternDatas);
            list.RemoveAt(node);
            patternDatas = list.ToArray();

            if (comboVariants != null && node < comboVariants.Count) comboVariants.RemoveAt(node);
            if (nodeDuelCurves != null && node < nodeDuelCurves.Count) nodeDuelCurves.RemoveAt(node);

            // 합 원소 i = 노드 i(0 … n−2). 마지막 노드를 지우면 새 마지막 노드(n−2)의 합이 사라진다.
            int exchange = Mathf.Min(node, count - 2);
            if (playerExchangeClips != null && exchange < playerExchangeClips.Count) playerExchangeClips.RemoveAt(exchange);
            if (enemyExchangeClips != null && exchange < enemyExchangeClips.Count) enemyExchangeClips.RemoveAt(exchange);

            comboAllCuts?.Clear();

            int orphaned = 0;
            if (effectCues != null)
            {
                foreach (var cue in effectCues)
                {
                    if (cue == null || cue.NodeIndex < 0) continue;
                    if (cue.NodeIndex == node) { cue.EditorSetNodeIndex(-1); orphaned++; }
                    else if (cue.NodeIndex > node) cue.EditorSetNodeIndex(cue.NodeIndex - 1);
                }
            }
            return orphaned;
        }

        /// <summary>노드 <paramref name="node"/>를 가리키는 이펙트 큐 수(삭제 확인 창에 적는다).</summary>
        public int EditorEffectCuesOnNode(int node)
        {
            int n = 0;
            if (effectCues != null)
                foreach (var cue in effectCues)
                    if (cue != null && cue.NodeIndex == node) n++;
            return n;
        }

        /// <summary>굽기 툴 전용 기입 경로. 런타임 코드는 호출하지 않는다.</summary>
        public void EditorAssignBladePlane(SliceSpace.SlicePlane plane)
        {
            bladePlane = plane;
            hasBladePlane = true;
        }
#endif

        public IReadOnlyList<PatternEffectCue> EffectCues => effectCues;

        /// <summary>콤보 변주가 하나라도 있는가(docs/ComboPattern).</summary>
        public bool HasCombo
        {
            get
            {
                if (comboVariants == null) return false;
                foreach (var v in comboVariants)
                    if (v?.clip != null && v.clip.IsUsable) return true;
                return false;
            }
        }

        /// <summary>판정과 무관하게 노드마다 콤보 변주가 나가는가(docs/ComboAlwaysPlay). 콤보가 아니면 false.</summary>
        public bool ComboPlaysAlways => comboPlaysAlways && HasCombo;

        /// <summary>
        /// 노드 <paramref name="node"/>의 콤보 변주. 없거나 플레이어 클립이 비면 null — 그때는 키 베기(KeySlashSet)가 나간다.
        /// 고르는 곳은 <c>KeySlashSet.Resolve(KeySlashInfo)</c> 하나다(정타에서만 이것을 묻는다).
        /// </summary>
        public KeySlashSet.Variant ComboVariantAt(int node)
        {
            if (comboVariants == null || node < 0 || node >= comboVariants.Count) return null;
            var v = comboVariants[node];
            return v?.clip != null && v.clip.IsUsable ? v : null;
        }

        /// <summary>
        /// 콤보 전체 칼질의 면(이 적 정의용). 없으면 null — 런타임은 전부 정타일 때만 이것을 묻는다(docs/ComboAllCuts D2).
        /// </summary>
        public SliceSpace.SlicePlane[] ComboAllPlanesFor(EnemySpace.EnemyDefinition definition)
        {
            if (comboAllCuts == null) return null;
            foreach (var cut in comboAllCuts)
                if (cut != null && cut.definition == definition && cut.planes != null && cut.planes.Length > 0)
                    return cut.planes;
            return null;
        }

#if UNITY_EDITOR
        /// <summary>툴 전용 — 콤보 전체 칼질 면(정의별). Pattern Studio › 4 절단이 채운다.</summary>
        public List<KeySlashSet.DefinitionCut> EditorComboAllCuts => comboAllCuts ??= new List<KeySlashSet.DefinitionCut>();

        /// <summary>툴 전용 — 콤보 변주 원본 리스트(Slash Path Tool '콤보' 탭이 채운다).</summary>
        public bool EditorComboPlaysAlways { get => comboPlaysAlways; set => comboPlaysAlways = value; }

        /// <summary>툴 전용 — 임팩트 앵커 보정(docs/ComboNodeTiming). Pattern Studio › 3 동작 콤보 섹션이 쓴다.</summary>
        public float EditorImpactOffset { get => impactOffset; set => impactOffset = value; }

        public List<KeySlashSet.Variant> EditorComboVariants => comboVariants ??= new List<KeySlashSet.Variant>();

        /// <summary>툴 전용 — 노드 키 나열(0~8)을 통째로 바꾼다.</summary>
        public void EditorSetNodes(IReadOnlyList<int> indices)
        {
            patternDatas = new PatternData[indices.Count];
            for (int i = 0; i < indices.Count; i++) patternDatas[i] = new PatternData { index = indices[i] };
        }
#endif

        /// <summary>
        /// 이 패턴이 <b>자기 소리</b>를 들고 있는가. <c>EffectManager</c>의 공용 임팩트음
        /// (<c>SfxTrigger.PatternImpact</c>)이 겹치지 않게 물러나는 근거다 —
        /// 폴백은 "소리를 저작하지 않은 패턴"만 위한 것이다.
        ///
        /// <para><b>⚠ 큐의 타이밍이 <c>Impact</c>인지까지는 보지 않는다.</b> <c>PatternStart</c>에
        /// 칼 뽑는 소리만 저작해도 폴백이 물러난다 — <b>"소리를 직접 설계한 패턴"이라는 사실 하나</b>로
        /// 가르는 것이 규칙으로 단순하고, 임팩트음이 필요하면 그 큐를 만들면 된다.</para>
        /// </summary>
        public bool HasSfxCue
        {
            get
            {
                if (effectCues == null) return false;

                for (int i = 0; i < effectCues.Count; i++)
                    if (effectCues[i] != null && effectCues[i].Sfx != null) return true;

                return false;
            }
        }

        public NodeType GetNodeType(int position)
        {
            if (position == 0) return NodeType.Start;
            if (position == patternDatas.Length - 1) return NodeType.End;
            return NodeType.Progress;
        }

        private void OnValidate()
        {
#if UNITY_EDITOR
            enemyAttack?.ValidateImpactTime(this, "EnemyAttack");
            playerParry?.ValidateImpactTime(this, "PlayerParry");
            playerAttack?.ValidateImpactTime(this, "PlayerAttack");
            enemyHit?.ValidateImpactTime(this, "EnemyHit");
            enemyParry?.ValidateImpactTime(this, "EnemyParry");
            // enemyDeath는 트림 구간 검증만 한다. 선딜 제약은 없다 —
            // 굽기 포즈가 런타임 정합성 요구가 아니라 저작 보조이기 때문(Plan_HumanoidSlice 결정 1-1).
            enemyDeath?.ValidateImpactTime(this, "EnemyDeath");
            enemyFeint?.ValidateImpactTime(this, "EnemyFeint");
            WarnBeatsOnAlignedSlots();
            ValidateExchangeClips(playerExchangeClips, "PlayerExchange");
            ValidateExchangeClips(enemyExchangeClips, "EnemyExchange");
            ValidateMash();
            ValidateEngageOffsets();
            ValidateNodeHitCues();
            WarnUnusedSlots();
            ValidateEffectCues();
            ValidateCombo();
            // 모자란 칸은 정상이다(툴이 뒤쪽 빈 칸을 잘라 저장한다 — 빈 칸 = 앞 노드 커브 이어 쓰기). 남는 칸만 경고한다.
            if (nodeDuelCurves != null && patternDatas != null && nodeDuelCurves.Count > patternDatas.Length)
                Debug.LogWarning($"[Pattern] '{name}' 노드 거리 커브 {nodeDuelCurves.Count}칸 > 노드 {patternDatas.Length}개 — 남는 칸은 무시된다.", this);
#endif

            // 같은 키의 재등장은 허용한다(docs/KeySlashCombat Step 2-2) — 선으로 잇지 않으니 "한 점은 한 번만"의 근거가 없다.
        }

#if UNITY_EDITOR
        /// <summary>
        /// 임팩트 정렬 슬롯에 박 수가 찍혀 있으면 경고한다. 그 슬롯의 배속은 임팩트가 정하므로(§6)
        /// 박은 아무 일도 하지 않는다 — 저작자가 "이 클립은 2박"으로 오해할 유일한 진입점이다.
        /// 견제(<see cref="EnemyFeint"/>)는 박을 쓰므로 빠진다.
        /// </summary>
        /// <summary>콤보 변주는 노드 수만큼이어야 한다 — 모자라면 그 뒤 노드는 키 베기, 남으면 무시된다(런타임은 있는 칸만 쓴다).</summary>
        private void ValidateCombo()
        {
            if (comboPlaysAlways && !HasCombo)
                Debug.LogWarning($"[Pattern] '{name}' comboPlaysAlways가 켜졌지만 콤보 변주가 없다 — 아무 일도 안 한다.", this);
            if (comboVariants == null || comboVariants.Count == 0) return;
            int nodes = patternDatas != null ? patternDatas.Length : 0;
            if (comboVariants.Count != nodes)
                Debug.LogWarning($"[Pattern] '{name}' 콤보 변주 {comboVariants.Count}개 ≠ 노드 {nodes}개 — 모자란 노드는 키 베기, 남는 변주는 무시된다.", this);
            if (IsMash)
                Debug.LogWarning($"[Pattern] '{name}' 연타 패턴에는 콤보 변주가 쓰이지 않는다(연타는 mashStrikes).", this);
        }

        private void WarnBeatsOnAlignedSlots()
        {
            Warn(playerAttack, "PlayerAttack");
            Warn(playerParry, "PlayerParry");
            Warn(enemyAttack, "EnemyAttack");
            Warn(enemyHit, "EnemyHit");
            Warn(enemyParry, "EnemyParry");
            Warn(enemyDeath, "EnemyDeath");

            void Warn(ClipAlignment slot, string label)
            {
                if (slot == null || slot.Clip == null || slot.Beats <= 0f) return;

                Debug.LogWarning(
                    $"[Pattern] '{name}'의 {label}에 박 수({slot.Beats:0.##})가 찍혀 있습니다. 임팩트 정렬 슬롯은 " +
                    "배속을 임팩트가 정하므로 이 값은 무시됩니다 — 0으로 두세요.", this);
            }
        }

        /// <summary>
        /// 합 클립 리스트의 <b>배선 실수를 잡는 유일한 장치</b> — 셋을 본다.
        /// 연타에 배선된 합(연타는 <c>mashStrikes</c>가 같은 일을 이미 한다) · 노드 수 − 1을 넘는 원소
        /// (마지막 노드에는 합이 없다) · <b>정렬 의미가 없는 곳에 찍힌 임팩트 마크</b>.
        /// </summary>
        private void ValidateExchangeClips(List<ClipAlignment> list, string label)
        {
            if (list == null || list.Count == 0) return;

            if (IsMash && AnyUsable(list))
            {
                Debug.LogError(
                    $"[Pattern] 연타 '{name}'에 {label} 클립이 배선돼 있습니다. 연타는 합을 쓸 수 없습니다 — " +
                    "타격마다의 동작은 mashStrikes가 맡습니다. 비우세요.", this);
                return;
            }

            int nodeCount = patternDatas != null ? patternDatas.Length : 0;
            if (nodeCount > 0 && list.Count > nodeCount - 1)
            {
                Debug.LogWarning(
                    $"[Pattern] '{name}'의 {label} 원소가 {list.Count}개인데 노드는 {nodeCount}개입니다. " +
                    $"마지막 노드에는 합이 없어(결정타가 든다) 원소 {nodeCount - 1}번부터는 재생되지 않습니다.", this);
            }

            for (int i = 0; i < list.Count; i++)
            {
                var element = list[i];
                if (element == null || element.Clip == null) continue;

                // Impact는 쓴다(늦은 입력을 따라잡는 기준, ExchangePlayback). 추가 칼질(다중 히트스톱)은 합에서 안 쓴다.
                if (element.HasExtraImpacts)
                {
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 {label}[{i}]('{element.Clip.name}')에 추가 칼질 마크가 찍혀 있습니다. " +
                        "합은 노드마다 히트스톱을 걸지 않아 이 값은 아무 일도 하지 않습니다.", this);
                }
            }
        }

        /// <summary>
        /// 연타 패턴의 <b>배선 실수를 잡는 유일한 장치</b>. 연타는 판정 규칙이 통째로 다른데
        /// 인스펙터에서는 체크박스 하나 차이라 <b>잘못된 조합이 조용히 만들어지기 쉽다</b>.
        /// </summary>
        private void ValidateMash()
        {
            if (!IsMash)
            {
                // 연타의 "정확히 1칸"과 대칭이다 — 연타가 아니면 노드가 MinNodeCount개 이상이어야 한다.
                int count = patternDatas != null ? patternDatas.Length : 0;
                if (count > 0 && count < MinNodeCount)
                {
                    Debug.LogError(
                        $"[Pattern] '{name}'의 노드가 {count}개입니다. 연타가 아닌 패턴은 {MinNodeCount}개 이상이어야 합니다 — " +
                        "채보 툴이 이 패턴을 배정하지 않습니다.", this);
                }
                return;
            }

            int nodeCount = patternDatas != null ? patternDatas.Length : 0;
            if (nodeCount != 1)
            {
                Debug.LogError(
                    $"[Pattern] 연타 '{name}'의 노드가 {nodeCount}개입니다. 정확히 1개여야 합니다 — " +
                    "그 자리가 게이지(포커스 링)가 앉는 곳이고, 목표 타수는 mashTargetHits가 따로 듭니다.", this);
            }

            if (attacker != EnemySpace.Attacker.Player)
            {
                Debug.LogWarning(
                    $"[Pattern] 연타 '{name}'의 attacker가 {attacker}입니다. 연타는 Attacker.Player 전용이라 " +
                    "플레이어가 패링 클립을 고르고 적이 휘두르는 그림이 됩니다.", this);
            }

            if (!HasMashStrikes)
            {
                Debug.LogWarning(
                    $"[Pattern] 연타 '{name}'에 타격 클립이 하나도 없습니다. 두들겨도 아무 모션이 안 나옵니다.", this);
            }

            if (mashStrikes != null)
            {
                for (int i = 0; i < mashStrikes.Count; i++)
                {
                    var strike = mashStrikes[i];
                    if (strike == null) continue;

                    strike.PlayerClip?.ValidateImpactTime(this, $"MashStrike[{i}].PlayerClip");
                    strike.EnemyReaction?.ValidateImpactTime(this, $"MashStrike[{i}].EnemyReaction");

                    // 순환은 빈 원소를 건너뛰지 않는다 — 그 타격은 통째로 무연출이 된다.
                    if (!strike.IsUsable)
                    {
                        Debug.LogWarning(
                            $"[Pattern] 연타 '{name}'의 타격 [{i}]에 플레이어 클립이 없습니다. " +
                            $"{mashStrikes.Count}타마다 한 번씩 아무 모션도 안 나옵니다 — 채우거나 원소를 지우세요.", this);
                    }
                }
            }

            // 연타 큐는 시각이 아니라 사건에 붙으므로 성패를 알 수 없다 — 결과 조건은 영영 안 뜬다.
            if (effectCues != null)
            {
                for (int i = 0; i < effectCues.Count; i++)
                {
                    var cue = effectCues[i];
                    if (cue == null || !cue.IsUsable) continue;
                    if (cue.Timing != EffectTiming.MashHit || !cue.NeedsOutcome) continue;

                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}')는 타이밍이 MashHit인데 조건이 {cue.Condition}입니다. " +
                        "타격 순간에는 성패가 아직 안 정해져 재생되지 않습니다 — 조건을 Always로 두세요.", this);
                }
            }
        }

        /// <summary>
        /// 이 패턴의 역할에서 <b>절대 재생되지 않을 슬롯</b>에 클립이 배선돼 있으면 경고한다.
        /// 인스펙터가 그 슬롯을 숨기므로, 이관 후 남은 찌꺼기를 찾을 유일한 장치다.
        /// </summary>
        /// <summary>
        /// 배치 검증. <b>연타와 다수 상대는 같이 쓸 수 없다</b> —
        /// 연타는 "아무 노드나 눌러 타수를 채우는" 단일 상대 구간이고(CLAUDE.md 2-1)
        /// <c>PlayMashReaction</c>이 현재 상대 <b>하나</b>를 젖힌다. 허용하면 그 경로가 조용히 하나만 반응한다.
        ///
        /// <para><b>표현 불가능하게 막는 쪽이 싸다</b> — 그래서 "연타로 주변을 쓸기"는 다수 상대의 용례에서 빠진다
        /// (남는 용례는 광역 베기와 사슬 중 둘이 덤빔이다, docs/PatternMultiTarget).</para>
        /// </summary>
        private void ValidateEngageOffsets()
        {
            if (!IsMash || EngagedCount <= 1) return;

            Debug.LogError(
                $"[Pattern] '{name}'은 연타인데 교전 배치가 {EngagedCount}개입니다 - " +
                "연타는 단일 상대 전용입니다(타격 리액션이 현재 상대 하나만 젖힙니다). 배치를 비우세요.", this);
        }

        /// <summary>노드 합 큐(<see cref="EffectTiming.NodeHit"/>)는 그 순간 성패를 모른다 — 결과 조건이면 영영 안 뜬다.</summary>
        private void ValidateNodeHitCues()
        {
            if (effectCues == null) return;

            for (int i = 0; i < effectCues.Count; i++)
            {
                var cue = effectCues[i];
                if (cue == null || !cue.IsUsable || cue.Timing != EffectTiming.NodeHit) continue;

                if (cue.NeedsOutcome)
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}')는 타이밍이 NodeHit인데 조건이 {cue.Condition}입니다. " +
                        "합 순간에는 성패가 아직 안 정해져 재생되지 않습니다 — 조건을 Always로 두세요.", this);

                if (IsMash)
                    Debug.LogWarning(
                        $"[Pattern] 연타 '{name}'에 NodeHit 큐 {i}('{cue.Label}')가 있습니다. 연타는 합이 없어 뜨지 않습니다 — MashHit을 쓰세요.", this);
            }
        }

        private void WarnUnusedSlots()
        {
            bool enemyIsAttacker = attacker == EnemySpace.Attacker.Enemy;

            // ⚠ EnemyAttack은 Attacker.Player에서도 재생된다 — 상호 공격이다(CountersOnFail).
            //    그래서 여기서 경고하는 것은 적이 공격자일 때 죽은 슬롯인 PlayerAttack 하나뿐이다.
            if (enemyIsAttacker) Warn(playerAttack, "PlayerAttack");
            Warn(enemyIsAttacker ? enemyDeath : playerParry, enemyIsAttacker ? "EnemyDeath" : "PlayerParry");

            // 견제는 Attacker.Player 전용이다 — 적이 공격자면 그 구간을 EnemyAttack이 이미 채운다.
            if (enemyIsAttacker) Warn(enemyFeint, "EnemyFeint");

            // 상호 공격이 그 구간을 통째로 가져가므로 견제는 죽은 데이터다(둘 다 같은 구간을 노린다).
            if (CountersOnFail && enemyFeint?.Clip != null)
            {
                Debug.LogWarning(
                    $"[Pattern] 상호 공격 '{name}'에 EnemyFeint 클립 '{enemyFeint.Clip.name}'이 함께 배선돼 있습니다. " +
                    "EnemyAttack이 같은 구간을 차지하므로 견제는 재생되지 않습니다 — 비우세요.", this);
            }

            // 피격 리액션도 Attacker.Player 전용이다 — 적이 공격자인 패턴의 실패는 §11-2대로 언제나 물러나고,
            // 성공은 패링이라 밀려나는 쪽(knockBack)이 이미 자리를 잡고 있다.
            if (enemyIsAttacker) Warn(enemyHit, "EnemyHit");

            void Warn(ClipAlignment slot, string label)
            {
                if (slot?.Clip == null) return;

                Debug.LogWarning(
                    $"[Pattern] '{name}'의 attacker가 {attacker}인데 {label}에 클립 '{slot.Clip.name}'이 배선돼 있습니다. " +
                    "이 슬롯은 재생되지 않습니다 — 이관 찌꺼기라면 비우세요.", this);
            }
        }

        /// <summary>
        /// 이펙트 큐의 <b>배선 실수를 잡는 유일한 장치</b>. 셋을 본다 —
        /// 파티클이 없는 프리팹, 노드 범위를 벗어난 인덱스, 그리고 <b>재생될 수 없는 조건</b>이다.
        ///
        /// <para>결과 조건 큐가 <c>LastNode</c>보다 이른 시각에 걸리는 것은 런타임에 조용히 폐기되므로
        /// 여기서 잡지 않으면 "왜 안 뜨지"가 된다.</para>
        /// </summary>
        private void ValidateEffectCues()
        {
            if (effectCues == null) return;

            int nodeCount = patternDatas != null ? patternDatas.Length : 0;

            for (int i = 0; i < effectCues.Count; i++)
            {
                var cue = effectCues[i];
                if (cue == null || !cue.IsUsable) continue;

                // ⚠ IsUsable이 '소리만 있어도 true'라 Prefab이 null일 수 있다.
                // 소리 전용 큐에서는 프리팹이 없는 것이 정상 상태이므로 경고 대상이 아니다.
                if (cue.Prefab != null && cue.Prefab.GetComponentInChildren<ParticleSystem>(true) == null)
                {
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}') 프리팹에 ParticleSystem이 없습니다. " +
                        "아무것도 보이지 않습니다.", this);
                }

                if (cue.Timing == EffectTiming.Node && nodeCount > 0 && cue.NodeIndex >= nodeCount)
                {
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}') 노드 인덱스가 {cue.NodeIndex}인데 " +
                        $"이 패턴의 노드는 {nodeCount}개입니다. 마지막 노드로 클램프됩니다.", this);
                }

                // 노드 결과(정타·변칙타)는 NodeImpact 전용, NodeImpact는 노드 결과·Always 전용(docs/NodeImpactEffect D2).
                if (!cue.IsConditionValidForTiming)
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}')는 타이밍 {cue.Timing}에 조건 {cue.Condition}입니다 — " +
                        (cue.Timing == EffectTiming.NodeImpact
                            ? "NodeImpact는 Always·Matched·OffKey만 씁니다(패턴 결과 조건은 노드에서 안 정해진다)."
                            : "Matched·OffKey는 NodeImpact에서만 씁니다.") + " 재생되지 않습니다.", this);

                if (cue.Timing == EffectTiming.NodeImpact)
                {
                    if (IsMash)
                        Debug.LogWarning($"[Pattern] 연타 '{name}'에 NodeImpact 큐 {i}('{cue.Label}')가 있습니다. 연타 입력은 노드 베기가 아니라 뜨지 않습니다 — MashHit을 쓰세요.", this);
                    if (nodeCount > 0 && cue.NodeIndex >= nodeCount)
                        Debug.LogWarning($"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}')의 노드 {cue.NodeIndex}가 노드 수({nodeCount})를 넘습니다. 뜨지 않습니다.", this);
                }

                // 사건에 붙는 큐는 시각이 없다 — ResolveTime을 부르면 뜻 없는 숫자가 나온다(ValidateMash가 따로 본다).
                if (cue.IsEventDriven) continue;

                // 절대 시각이 아니라 기준점들의 '순서'만 보면 되므로 간격을 벌린 가짜 시각으로 판단한다.
                // (start 0 < first 1 < last 2 < impact 2.5) — 실제 채보에서도 이 순서는 불변이다.
                const float fakeStart = 0f, fakeFirst = 1f, fakeLast = 2f, fakeDeadline = 2.5f;
                float fired = cue.ResolveTime(fakeStart, fakeFirst, fakeLast, fakeDeadline, null, 0f);

                if (cue.NeedsOutcome && !cue.IsTimingValid(fired, fakeLast))
                {
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 이펙트 큐 {i}('{cue.Label}')는 조건이 {cue.Condition}인데 " +
                        "성패가 정해지는 LastNode보다 이른 시각에 걸려 있습니다. 재생되지 않습니다.", this);
                }

                if (attacker == EnemySpace.Attacker.Enemy && cue.Condition == EffectCondition.Parry)
                {
                    Debug.LogWarning(
                        $"[Pattern] '{name}'의 attacker가 Enemy인데 이펙트 큐 {i}('{cue.Label}')의 조건이 Parry입니다. " +
                        "그 역할에서는 적이 막지 않으므로 재생되지 않습니다.", this);
                }
            }
        }
#endif
    }
}
