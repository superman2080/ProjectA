using System;
using System.Collections.Generic;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 키 1~9의 베기 클립(docs/KeySlashCombat). 키패드 자리가 칼이 <b>끝나는 방향</b>이다
    /// (1 = 우상 → 좌하, 9 = 좌하 → 우상, 5 = 찌르기).
    ///
    /// <para><b>같은 키를 연속으로 누르면 다음 변주가 나온다</b>(0 → 1 → … → 마지막 → 0). 사이에 다른 키가 끼면 0번으로 돌아간다. 고르는 곳은
    /// <see cref="Resolve"/> 하나이고 입력 횟수(<c>KeySlashInfo.PressCount</c>)로 정한다 —
    /// 애니메이션과 절단 각도가 같은 수로 같은 변주를 고르게 하려는 것이다(각자 커서를 들면 언젠가 어긋난다).</para>
    /// </summary>
    [CreateAssetMenu(fileName = "KeySlashSet", menuName = "Pattern/Key Slash Set")]
    public class KeySlashSet : ScriptableObject
    {
        public const int KeyCount = 9;

        [Serializable]
        public class Variant
        {
            [Tooltip("플레이어 베기 클립. ImpactTime = 판정 임팩트(마지막 베기), extraImpactTimes = 그 앞의 칼질들.\n" +
                     "beats = 이 베기가 끝나야 하는 박 수(0이면 1박). 저작은 Pattern Studio › 키 세트.")]
            public ClipAlignment clip = new ClipAlignment();

            [Tooltip("이 베기에 맞는 적의 동작(맞는 동작 · 이 베기로 처치되면 사망 동작). ImpactTime = 적이 맞는 프레임 —\n" +
                     "플레이어 판정 임팩트와 같은 순간에 온다. 비우면 패턴의 EnemyHit / EnemyDeath로 폴백한다.")]
            public ClipAlignment enemyClip = new ClipAlignment();

            [Tooltip("이 베기의 절단면들(적 루트 로컬, 임팩트마다 한 장). 비면 패턴의 BladePlane으로 폴백한다.\n" +
                     "Pattern Studio › 키 세트의 '적용 + 굽기'가 채운다.")]
            public SliceSpace.SlicePlane[] bladePlanes;

            [Tooltip("적 정의별 절단면(QA BUG-1). 면은 리그(골반 본)마다 달라서 정의마다 따로 유도한다 —\n" +
                     "그 정의가 여기 없으면 위 bladePlanes(첫 정의 기준)로 폴백한다. Pattern Studio › 키 세트이 채운다.")]
            public List<DefinitionCut> definitionCuts = new List<DefinitionCut>();

            public bool HasBladePlanes => bladePlanes != null && bladePlanes.Length > 0;

            /// <summary>
            /// 이 적 정의를 벨 때 비교할 면들. 정의별 값이 있으면 그것, 없으면 <see cref="bladePlanes"/>. 둘 다 없으면 null.
            /// 정의마다 따로 두는 이유: 다른 리그에서는 같은 칼질이 몸을 빗나가 면 수부터 달라진다 —
            /// 한 벌로 비교하면 빗나간 면과 장수 차 벌점이 엉뚱한 세트를 고르게 한다.
            /// </summary>
            public SliceSpace.SlicePlane[] PlanesFor(EnemySpace.EnemyDefinition definition)
            {
                if (definitionCuts != null)
                    foreach (var cut in definitionCuts)
                        if (cut != null && cut.definition == definition && cut.planes != null && cut.planes.Length > 0)
                            return cut.planes;

                return HasBladePlanes ? bladePlanes : null;
            }

            /// <summary>굽힌 면을 전부 지운다(마크가 바뀌어 낡았거나 유도가 전부 실패했을 때).</summary>
            public void ClearCuts()
            {
                bladePlanes = System.Array.Empty<SliceSpace.SlicePlane>();
                definitionCuts?.Clear();
            }
            public bool HasEnemyClip => enemyClip != null && enemyClip.IsUsable;

            [Tooltip("패리 변주 전용(docs/InputVariety D6) — 튕겨낸 뒤 반격 칼이 적에게 닿는 프레임(클립 절대 초). clip의 ImpactTime은 튕겨내는 프레임이다.\n" +
                     "0(또는 ImpactTime 이하)이면 반격 프레임 = ImpactTime. 적 클립(enemyClip)의 Impact가 이 프레임에 온다.")]
            public float counterImpact;

            /// <summary>반격 칼이 닿는 클립 절대 초 — <see cref="counterImpact"/>가 튕겨내기 프레임 뒤면 그것, 아니면 튕겨내기 프레임.</summary>
            public float CounterImpact
            {
                get
                {
                    float impact = clip != null ? (clip.ImpactTime > 0f ? clip.ImpactTime : clip.StartOffset) : 0f;
                    return counterImpact > impact ? counterImpact : impact;
                }
            }
        }

        [Serializable]
        public class DefinitionCut
        {
            public EnemySpace.EnemyDefinition definition;
            public SliceSpace.SlicePlane[] planes;
        }

        [Serializable]
        public class Slot
        {
            public List<Variant> variants = new List<Variant>();

            [Tooltip("방어 패턴(Attacker.Enemy)에서 이 키를 누르면 나가는 막기(docs/KeyGuard). clip = 플레이어 막기,\n" +
                     "enemyClip = 그 막기에 막히는 적 공격(비우면 적 합 그대로). 절단면은 안 쓴다. 비우면 세트의 기본 방어 동작.")]
            public List<Variant> guardVariants = new List<Variant>();

            [Tooltip("방어 패턴에서 이 키를 정타 + Perfect로 누르면 나가는 패리(docs/InputVariety). clip = 튕겨내고 반격하는 한 동작\n" +
                     "(Impact = 튕겨내기, counterImpact = 반격), enemyClip = 튕겨나며 반격에 맞는 동작. 비우면 세트의 기본 패리, 그것도 없으면 막기.")]
            public List<Variant> parryVariants = new List<Variant>();
        }

        [Tooltip("인덱스 = 키 - 1 (0 = 키 1 … 8 = 키 9).")]
        [SerializeField] private Slot[] keys = new Slot[KeyCount];

        [Tooltip("변주에 적 클립이 없을 때 적이 맞는 동작(기본 Block_Break). 사망 동작에는 안 쓴다 — 그쪽은 패턴의 EnemyDeath로 폴백한다.")]
        [SerializeField] private ClipAlignment defaultEnemyClip = new ClipAlignment();

        [Tooltip("방어 패턴에서 방어 변주가 없는 키가 쓰는 막기(기본 BlockIdle, docs/KeyGuard). 적 클립이 없는 변주로 쓰인다 — 적은 적 합 그대로.\n" +
                 "비우면 그 키의 베기로 폴백한다.")]
        [SerializeField] private ClipAlignment defaultGuardClip = new ClipAlignment();

        [Tooltip("패리 변주가 없는 키가 쓰는 패리(docs/InputVariety D8). 비우면(clip 없음) 막기로 폴백한다.")]
        [SerializeField] private Variant defaultParryVariant = new Variant();

        [NonSerialized] private Variant defaultGuardVariant;

        /// <summary>세트 기본 패리. 클립이 없으면 null.</summary>
        private Variant DefaultParryVariant =>
            defaultParryVariant != null && defaultParryVariant.clip != null && defaultParryVariant.clip.IsUsable ? defaultParryVariant : null;

        /// <summary>기본 방어 동작을 감싼 변주(적 클립 없음). 배선이 없으면 null.</summary>
        private Variant DefaultGuardVariant
        {
            get
            {
                if (defaultGuardClip == null || !defaultGuardClip.IsUsable) return null;
                if (defaultGuardVariant == null || defaultGuardVariant.clip != defaultGuardClip)
                    defaultGuardVariant = new Variant { clip = defaultGuardClip };
                return defaultGuardVariant;
            }
        }

        /// <summary>
        /// 이 입력이 방어 패턴의 키 입력인가(docs/KeyGuard) — 그러면 <see cref="Resolve(in KeySlashInfo)"/>가 막기를 고른다.
        /// 플레이어 트레일·적 반응이 같은 술어를 묻는다.
        /// </summary>
        public static bool IsGuard(in KeySlashInfo info) =>
            info.Template != null && info.Template.Attacker == EnemySpace.Attacker.Enemy;

        /// <summary>
        /// 이 입력이 패리인가(docs/InputVariety D1) — 방어 패턴의 노드를 <b>정타 + Perfect</b>로 쳤다. 판정 규칙은 안 바꾸고 이미 갈린 결과에 이름만 붙인다.
        /// 플레이어 동작 · 적 반응 · 반격 대미지 · 연출이 전부 이 술어 하나만 묻는다.
        /// </summary>
        public static bool IsParry(in KeySlashInfo info) =>
            IsGuard(info) && info.Kind == KeySlashKind.Matched && info.Perfect;

        /// <summary>
        /// 방어 패턴 노드 <paramref name="node"/>에서 적이 베는 동작(docs/DefenseNodeAttack D2) — <b>그 노드에 편성된 키</b>(공격이 오는 방향)의
        /// 막기 변주 중 적 클립이 있는 첫 번째. 누른 키가 아니다(변칙타여도 공격은 편성된 방향에서 온다). 없으면 null.
        /// <para>입력한 노드(키 반응) · 무입력 노드(적 합 신호) · 마지막 노드(결정타 예약)가 전부 이것만 부른다.</para>
        /// </summary>
        public ClipAlignment GuardEnemyClip(Pattern template, int node)
        {
            if (template == null || node < 0 || node >= template.AllData.Count) return null;
            int key = template.AllData[node].index;
            if (keys == null || key < 0 || key >= keys.Length || keys[key]?.guardVariants == null) return null;

            foreach (var v in keys[key].guardVariants)
                if (v != null && v.HasEnemyClip) return v.enemyClip;
            return null;
        }

        /// <summary>이 변주에서 적이 맞는 동작 — 변주의 적 클립, 없으면 <see cref="defaultEnemyClip"/>. 둘 다 없으면 null.</summary>
        public ClipAlignment HitClipOf(Variant variant)
        {
            if (variant == null) return null;
            if (variant.HasEnemyClip) return variant.enemyClip;
            return defaultEnemyClip != null && defaultEnemyClip.IsUsable ? defaultEnemyClip : null;
        }

        /// <summary>
        /// 패리 입력이 쓸 패리 변주 — 키의 패리, 없으면 세트의 기본 패리. 패리가 아니거나 둘 다 없으면 null(그때 <see cref="Resolve(in KeySlashInfo)"/>는 막기로 폴백한다).
        /// </summary>
        public Variant ResolveParry(in KeySlashInfo info) =>
            IsParry(info) ? Pick(info.PointIndex, info.PressCount, SlotList.Parry) ?? DefaultParryVariant : null;

        /// <summary>
        /// 패리에서 적이 튕겨나며 반격에 맞는 동작 — 패리 변주의 적 클립, 없으면(패리 변주가 없어도) <see cref="defaultEnemyClip"/>. 둘 다 없으면 null.
        /// ⚠ 막기 변주의 적 클립은 공격이라 여기 안 쓴다.
        /// </summary>
        public ClipAlignment ParryHitClipOf(Variant parry)
        {
            if (parry != null && parry.HasEnemyClip) return parry.enemyClip;
            return defaultEnemyClip != null && defaultEnemyClip.IsUsable ? defaultEnemyClip : null;
        }

        /// <summary>
        /// 키 <paramref name="key"/>(0~8)의 <paramref name="pressCount"/>번째 입력에서 쓸 변주. 없으면 null.
        /// 변주가 하나면 언제나 그것이다.
        /// </summary>
        public Variant Resolve(int key, int pressCount) => Resolve(key, pressCount, guard: false);

        /// <param name="guard">true면 방어 변주 리스트에서 고른다(docs/KeyGuard). 기본 방어 동작 폴백은 여기서 안 한다.</param>
        public Variant Resolve(int key, int pressCount, bool guard) => Pick(key, pressCount, guard ? SlotList.Guard : SlotList.Slash);

        private enum SlotList { Slash, Guard, Parry }

        private Variant Pick(int key, int pressCount, SlotList which)
        {
            if (keys == null || key < 0 || key >= keys.Length) return null;

            var slot = keys[key];
            var list = which switch
            {
                SlotList.Guard => slot?.guardVariants,
                SlotList.Parry => slot?.parryVariants,
                _ => slot?.variants,
            };
            if (list == null || list.Count == 0) return null;

            return list[Mathf.Abs(pressCount) % list.Count];
        }

        /// <summary>
        /// 키 입력 하나가 쓸 변주 — <b>변주를 고르는 곳은 여기 하나다</b>(플레이어 베기 · 적 맞는 동작 · 사망 클립 · 절단 각도가 전부 이것).
        /// 판정 대상 패턴의 그 노드에 콤보 변주가 있고 <b>정타</b>면 그것(docs/ComboPattern), 아니면 키의 변주(<see cref="Resolve(int, int)"/>).
        /// 변칙타에 콤보를 안 쓰는 이유: 편성된 키가 아니면 막히는 그림이어야 한다(docs/KeySlashCombat 방어).
        /// </summary>
        public Variant Resolve(in KeySlashInfo info)
        {
            // comboPlaysAlways면 변칙타·예정 시작도 콤보 변주다(docs/ComboAlwaysPlay D2).
            bool useCombo = info.Kind == KeySlashKind.Matched
                || (info.Template != null && info.Template.ComboPlaysAlways
                    && (info.Kind == KeySlashKind.OffKey || info.Kind == KeySlashKind.Scheduled));
            if (useCombo && info.Template != null)
            {
                var combo = info.Template.ComboVariantAt(info.NodePosition);
                if (combo != null) return combo;
            }
            // 패리 — 키의 패리, 없으면 세트의 기본 패리. 둘 다 없으면 막기 경로로 폴백한다(docs/InputVariety D8).
            var parry = ResolveParry(info);
            if (parry != null) return parry;
            // 방어 패턴 — 키의 막기, 없으면 세트의 기본 방어 동작, 그것도 없으면 베기(docs/KeyGuard D2).
            if (IsGuard(info))
            {
                var guard = Resolve(info.PointIndex, info.PressCount, guard: true) ?? DefaultGuardVariant;
                if (guard != null) return guard;
            }
            return Resolve(info.PointIndex, info.PressCount);
        }

#if UNITY_EDITOR
        /// <summary>툴 전용 — 키 <paramref name="key"/>(0~8)의 변주 리스트(수정 가능한 원본).</summary>
        public List<Variant> EditorVariants(int key)
        {
            EnsureSlots();
            return keys[key].variants;
        }

        /// <summary>툴 전용 — 키 <paramref name="key"/>(0~8)의 방어 변주 리스트(수정 가능한 원본, docs/KeyGuard).</summary>
        public List<Variant> EditorGuardVariants(int key)
        {
            EnsureSlots();
            return keys[key].guardVariants;
        }

        /// <summary>툴 전용 — 키 <paramref name="key"/>(0~8)의 패리 변주 리스트(수정 가능한 원본, docs/InputVariety).</summary>
        public List<Variant> EditorParryVariants(int key)
        {
            EnsureSlots();
            return keys[key].parryVariants;
        }

        /// <summary>툴 전용 — 세트 기본 패리(수정 가능한 원본).</summary>
        public Variant EditorDefaultParryVariant => defaultParryVariant ??= new Variant();

        /// <summary>툴 전용 — 기본 방어 동작(수정 가능한 원본).</summary>
        public ClipAlignment EditorDefaultGuardClip => defaultGuardClip ??= new ClipAlignment();
#endif

        private void EnsureSlots()
        {
            if (keys == null || keys.Length != KeyCount)
                Array.Resize(ref keys, KeyCount);

            for (int i = 0; i < KeyCount; i++)
            {
                keys[i] ??= new Slot();
                keys[i].variants ??= new List<Variant>();
                keys[i].guardVariants ??= new List<Variant>();
                keys[i].parryVariants ??= new List<Variant>();
            }
        }

        void OnValidate()
        {
            EnsureSlots();

            var empty = new List<int>();
            for (int i = 0; i < KeyCount; i++)
                if (keys[i].variants.Count == 0) empty.Add(i + 1);

            if (empty.Count > 0)
                Debug.LogWarning($"[KeySlashSet] '{name}' 키 {string.Join(", ", empty)}에 베기가 없습니다 — 그 키는 무연출입니다.", this);
        }
    }
}
