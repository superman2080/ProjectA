using System;
using UnityEngine;

namespace EnemySpace
{
    /// <summary>
    /// 이 패턴에서 <b>누가 휘두르는가</b>. 이름 하나에서 세 갈래가 전부 따라 나온다 —
    /// 적 클립 재생 여부 / 플레이어 클립 선택 / 실패 시 플레이어가 맞는지.
    /// </summary>
    public enum Attacker
    {
        /// <summary>적이 공격해 오고 플레이어는 <b>패링</b>한다. 실패하면 플레이어가 맞는다.</summary>
        Enemy,

        /// <summary>적이 무방비고 플레이어가 <b>벤다</b>. 실패해도 플레이어는 안 맞는다(적이 회피).</summary>
        Player
    }

    /// <summary>
    /// 채보 엔트리 하나에 실리는 전투 지시. <b>"몇 번 적"은 지정하지 않는다</b> —
    /// 교전 상대는 <c>EnemyDirector</c>가 링 로스터에서 정하고, <see cref="killOnSuccess"/>가
    /// "이 공격을 성공하면 다음 적으로 넘어가라"는 신호다.
    ///
    /// <para><b>누가 휘두르는가(<c>Attacker</c>)와 임팩트 보정은 여기 없다 — 패턴이 정한다.</b>
    /// 둘 다 모션의 성질이라(획 모양 → 스윙 → 역할·타이밍) 채보에 두면 같은 패턴이
    /// 엔트리마다 다른 값을 갖게 되어 어긋난 조합이 조용히 만들어진다.
    /// 여기 남은 둘은 반대로 <b>진짜 채보 순간의 성질</b>이다 — 같은 패턴이라도
    /// 이 엔트리에서만 죽이고, 이 엔트리에서만 투사체가 날아온다.</para>
    /// </summary>
    [Serializable]
    public class EnemyCue
    {
        [Tooltip("이 공격을 성공하면 현재 상대를 처치하고 다음 적으로 넘어간다. 실패하면 안 죽고 교전이 이어진다.")]
        public bool killOnSuccess = true;

        [Tooltip("이 패턴에서 날아오는 원거리 오브젝트. 비우면 없음.")]
        public SliceSpace.SliceSet projectile;

        [Tooltip("정예 사슬(docs/KeySlashCombat Step 4-1) — 사슬의 처치 엔트리에 켠다. 그 사슬 전체가 외형이 다른 정예 적과 싸우고,\n" +
                 "사슬 전체를 정타로 끝내면 특별 처치(Pattern.PlayerAttack)가 나간다.")]
        public bool elite;

        /// <summary>이 엔트리가 속한 사슬의 처치 엔트리가 <see cref="elite"/>인가. <c>ChartPlayer</c>가 찍는 런타임 값이다.</summary>
        [NonSerialized] public bool eliteChain;

        /// <summary>
        /// 특별 처치 후보 — 공격 처치 엔트리이면서 다수 교전이거나 정예 사슬. <c>ChartPlayer</c>가 찍는 런타임 값이다.
        /// 실제로 나가는지는 사슬 전체 정타 여부가 정한다(<c>EnemyDirector.ChainAllMatched</c>).
        /// </summary>
        [NonSerialized] public bool finisher;

        /// <summary>
        /// 이 엔트리가 <b>사슬의 첫머리</b>면 그 사슬의 체력(공격 엔트리 노트 수의 합), 아니면 0.
        /// <c>ChartPlayer.Play</c>가 채보를 한 번 훑어 찍는 <b>런타임 값</b>이다 — 에셋에 저장하지 않는다
        /// (저작 데이터로 두면 엔트리를 고칠 때마다 손으로 다시 맞춰야 한다).
        /// </summary>
        [NonSerialized] public int chainHealth;

        /// <summary>
        /// 잔여 체력을 갚으려고 <c>ChartPlayer</c>가 끼워 넣은 엔트리인가. 체력을 새로 잡지 않고(이중으로 센다),
        /// 채점·마무리 실루엣 카운트에서 빠진다(재시도본과 같은 대우). 런타임 값이다.
        /// </summary>
        [NonSerialized] public bool isResidual;
    }
}
