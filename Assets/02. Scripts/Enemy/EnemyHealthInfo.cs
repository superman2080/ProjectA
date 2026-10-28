namespace EnemySpace
{
    /// <summary>체력이 왜 바뀌었는가 — 체력 바가 이것으로 변화 규칙의 행을 고른다(docs/EnemyHealth D-4).</summary>
    public enum EnemyHealthChange
    {
        /// <summary>사슬 첫머리 — 체력을 새로 잡았다(가득).</summary>
        Set,

        /// <summary>Good/Perfect 한 타로 1 줄었다.</summary>
        Hit,

        /// <summary>처치 엔트리를 끝냈는데 남았다 — 잔여 패턴이 끼어든다(체력은 그대로).</summary>
        Carry,

        /// <summary>교전이 끝났다(처치 없이 사슬 끝 · 곡 정리).</summary>
        Cleared
    }

    /// <summary>
    /// 교전 체력 페이로드. <b>교전 하나에 하나</b>다 — 다수 교전(<c>Pattern.EngageOffsets</c>)이어도 상대 전원이 공유한다.
    /// </summary>
    public readonly struct EnemyHealthInfo
    {
        /// <summary>남은 체력(갚아야 할 타수).</summary>
        public readonly int Current;

        /// <summary>이 교전의 전체 체력(사슬 첫머리에 잡은 값).</summary>
        public readonly int Max;

        public readonly EnemyHealthChange Reason;

        public EnemyHealthInfo(int current, int max, EnemyHealthChange reason)
        {
            Current = current;
            Max = max;
            Reason = reason;
        }

        /// <summary>0~1 비율. 전체가 0이면 0.</summary>
        public float Ratio => Max > 0 ? (float)Current / Max : 0f;
    }
}
