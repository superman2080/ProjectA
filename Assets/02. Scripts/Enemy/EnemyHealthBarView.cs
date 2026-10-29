using UnityEngine;

namespace EnemySpace
{
    /// <summary>
    /// 적 머리 위 체력 바 — 월드 공간 UI(docs/EnemyHealth D-4). <b>게임플레이를 모르는 뷰</b>다:
    /// <see cref="EnemyDirector.OnHealthChanged"/> 하나를 듣고 세 층을 그린다.
    ///
    /// <list type="bullet">
    /// <item>배경(검정) — 언제나 가득</item>
    /// <item>피해(빨강) — 방금 깎인 만큼. 쌓이기만 하다가 두 순간에만 걷힌다: 체력이 0이 될 때(즉시) · 잔여가 남아 다음 패턴으로 넘어갈 때</item>
    /// <item>체력(초록) — 남은 체력. 피해가 <b>보이는 순간</b>(그 박의 합 클립 끝 · 임팩트 · 연타는 즉시 — 시각은
    /// <c>EnemyDirector</c>가 정한다, docs/DeferredHealthBar)에 <c>healthLerpDuration</c>만큼 보간으로 줄어든다</item>
    /// </list>
    ///
    /// <para><b>씬에 하나만 둔다</b> — 적 프리팹에 붙이지 않고 현재 상대를 따라간다. 적이 풀로 반납돼도 바가 따라가거나
    /// 다음 대여에 묻어 나오지 않는다(§11-8 아웃라인의 함정을 원천 회피). 다수 교전은 체력이 하나라 바도 하나다.</para>
    ///
    /// <para>⚠ <b>루트 Canvas(<c>ScreenSpaceOverlay</c>)에 넣지 않는다</b> — 이 바는 월드에 산다. 별도 월드 공간 Canvas라
    /// 패턴인풋·포커스 링과 섞이지 않고, 카메라가 돌아도 판정 단서는 그대로다(§7-5).</para>
    ///
    /// <para>채우기는 <b>RectTransform의 앵커(<c>anchorMax.x</c>)</b>로 한다 — 스프라이트 없는 <c>Image</c>는 Filled 모드가
    /// 동작하지 않아서다. 왼쪽 끝이 고정이고 오른쪽 끝이 비율만큼 움직인다.</para>
    /// </summary>
    public class EnemyHealthBarView : MonoBehaviour
    {
        [SerializeField] private EnemyDirector enemyDirector;

        [Tooltip("마무리 실루엣. 노출 동안 바를 감춘다(HUD와 같은 이유 — 실루엣 위에 초록·빨강이 남는다). 비우면 안 감춘다.")]
        [SerializeField] private FinaleSilhouetteDirector finale;

        [Tooltip("초록(남은 체력) 층. 왼쪽 고정, anchorMax.x가 비율이다.")]
        [SerializeField] private RectTransform healthFill;

        [Tooltip("빨강(받은 피해) 층. 초록 아래에 깔린다.")]
        [SerializeField] private RectTransform damageFill;

        [Tooltip("보이기·감추기. 오브젝트를 끄지 않는다 — 끄면 구독이 풀려 감춘 사이의 변화를 놓친다.")]
        [SerializeField] private CanvasGroup group;

        [Tooltip("빌보드 기준 카메라. 비우면 Camera.main.")]
        [SerializeField] private Camera viewCamera;

        [Tooltip("머리 본 위로 띄우는 높이(m).")]
        [SerializeField] private float heightOffset = 0.35f;

        [Tooltip("빨강이 걷히는 시간(초) — 체력이 0이 될 때와 잔여가 남아 다음 패턴으로 넘어갈 때 둘 다 이 값이다.\n" +
                 "플레이 중 바꿔도 다음 걷힘부터 반영된다.\n" +
                 "주의: 잔여 패턴의 첫 링보다 먼저 끝나야 한다 — 기본 대기(4박 @180 BPM = 1.33초) − 노출(0.5초) ≈ 0.83초가 상한이다.")]
        [Min(0f)]
        [SerializeField] private float drainDuration = 0.15f;

        [Tooltip("초록(남은 체력)이 줄어드는 보간 시간(초). 0이면 즉시. 체력이 0이 되면 이 보간이 끝난 뒤 빨강이 걷힌다.")]
        [Min(0f)]
        [SerializeField] private float healthLerpDuration = 0.2f;

        // 잔여 대기의 최악값(4박 @180 BPM) − 기본 노출. 런타임 노브를 씬에서 못 읽어 같은 기본값을 복제한다(§5의 관용구).
        private const float WorstResidualLead = 4f * 60f / 180f - 0.5f;

        private EnemyView target;
        private Transform anchor;

        // 처치 확정과 다음 상대의 체력 설정이 같은 프레임에 온다(ResolveReservation → BindReservation).
        // 곧바로 갈아타면 죽는 적의 빨강이 걷히는 모습이 잘리므로, 그 적이 갈라질 때까지 새 상대를 미뤄 둔다.
        private EnemyView pendingTarget;
        private bool hasPendingSet;

        private float green;   // 남은 체력 비율(목표)
        private float shownGreen; // 지금 그려진 초록 — green을 향해 보간된다
        private float red;     // 피해 층 오른쪽 끝(언제나 ≥ shownGreen)

        private bool greenLerping;
        private float greenFrom;
        private float greenStart;
        private float greenLength;
        private bool drainAfterGreen; // 체력 0 — 초록이 다 줄어든 뒤 빨강을 걷는다
        private bool visible;
        private bool finaleHidden;

        private bool draining;
        private float drainFrom;
        private float drainTo;
        private float drainStart;
        private float drainLength;

        private void OnEnable()
        {
            if (enemyDirector != null)
            {
                enemyDirector.OnHealthChanged += HandleHealthChanged;
                enemyDirector.OnOpponentChanged += HandleOpponentChanged;
                enemyDirector.OnEnemyBurst += HandleBurst;
            }

            if (finale != null)
            {
                finale.OnFinaleBegan += HandleFinaleBegan;
                finale.OnFinaleEnded += HandleFinaleEnded;
            }

            SetVisible(false);
        }

        private void OnDisable()
        {
            if (enemyDirector != null)
            {
                enemyDirector.OnHealthChanged -= HandleHealthChanged;
                enemyDirector.OnOpponentChanged -= HandleOpponentChanged;
                enemyDirector.OnEnemyBurst -= HandleBurst;
            }

            if (finale != null)
            {
                finale.OnFinaleBegan -= HandleFinaleBegan;
                finale.OnFinaleEnded -= HandleFinaleEnded;
            }
        }

        private void OnValidate()
        {
            if (drainDuration > WorstResidualLead)
                Debug.LogWarning(
                    $"[EnemyHealthBarView] drainDuration({drainDuration:0.00}s)이 잔여 패턴의 첫 링까지 남는 시간" +
                    $"(최악 {WorstResidualLead:0.00}s @180 BPM)보다 깁니다 — 빨강이 다 걷히기 전에 다음 패턴이 시작될 수 있습니다.", this);
        }

        // ─────────────────────────── 사건 ───────────────────────────

        private void HandleHealthChanged(EnemyHealthInfo info)
        {
            switch (info.Reason)
            {
                case EnemyHealthChange.Set:
                    var next = enemyDirector.CurrentOpponent;
                    if (visible && target != null && next != target && green <= 0f)
                    {
                        pendingTarget = next;
                        hasPendingSet = true;
                        return;
                    }

                    ShowFull(next);
                    break;

                case EnemyHealthChange.Hit:
                    FlushPending();
                    // 초록은 보간으로 줄고 빨강은 그대로 — 깎인 칸이 빨강으로 차례로 드러난다.
                    SetGreen(info.Ratio);
                    if (info.Current <= 0) drainAfterGreen = true;
                    break;

                case EnemyHealthChange.Carry:
                    FlushPending();
                    // 남은 패턴이 시작하기 전에 빨강을 초록까지 걷는다(초록 보간은 끝내 둔다 — 걷힘의 목표가 된다).
                    green = shownGreen = info.Ratio;
                    greenLerping = false;
                    BeginDrain(green);
                    break;

                case EnemyHealthChange.Cleared:
                    hasPendingSet = false;
                    SetVisible(false);
                    break;
            }

            Apply();
        }

        private void HandleOpponentChanged(EnemyView previous, EnemyView next)
        {
            // 대상 전환은 체력 설정(Set)이 한다 — 여기서 갈아타면 죽는 적의 바가 걷히기 전에 넘어간다.
            // 상대가 비면(교전 끝) 감춘다.
            if (next == null && !hasPendingSet && green > 0f) SetVisible(false);
        }

        private void HandleBurst(EnemyView view)
        {
            if (view != target) return;

            // 몸이 갈라지는 순간 바도 사라진다 — 갈라진 조각 위에 바가 떠 있으면 안 된다.
            // 다음 상대가 기다리고 있으면 그리로 넘어간다.
            if (hasPendingSet) FlushPending();
            else SetVisible(false);
        }

        private void FlushPending()
        {
            if (!hasPendingSet) return;

            hasPendingSet = false;
            ShowFull(pendingTarget);
        }

        private void ShowFull(EnemyView view)
        {
            Retarget(view);
            green = shownGreen = red = 1f;
            draining = greenLerping = drainAfterGreen = false;
            SetVisible(target != null);
            Apply();
        }

        private void HandleFinaleBegan() { finaleHidden = true; ApplyVisibility(); }
        private void HandleFinaleEnded() { finaleHidden = false; ApplyVisibility(); }

        // ─────────────────────────── 그리기 ───────────────────────────

        private void BeginDrain(float to)
        {
            drainFrom = red;
            drainTo = Mathf.Min(to, red);
            drainStart = Time.time;
            drainLength = drainDuration; // 걷힐 때마다 읽는다 — 플레이 중 조정이 다음 걷힘부터 반영된다
            draining = true;
        }

        /// <summary>초록의 새 목표. 보간 중이면 지금 그려진 값에서 다시 시작한다(튀지 않는다).</summary>
        private void SetGreen(float to)
        {
            green = to;
            greenFrom = shownGreen;
            greenStart = Time.time;
            greenLength = healthLerpDuration; // 줄 때마다 읽는다 — 플레이 중 조정이 다음 타부터 반영된다
            greenLerping = true;
        }

        private void Update()
        {
            if (!greenLerping && !draining && !drainAfterGreen) return;

            if (greenLerping)
            {
                float g = greenLength > 0f ? Mathf.Clamp01((Time.time - greenStart) / greenLength) : 1f;
                shownGreen = Mathf.Lerp(greenFrom, green, g);
                if (g >= 1f) greenLerping = false;
            }

            if (drainAfterGreen && !greenLerping)
            {
                drainAfterGreen = false;
                BeginDrain(0f);
            }

            if (draining)
            {
                float t = drainLength > 0f ? Mathf.Clamp01((Time.time - drainStart) / drainLength) : 1f;
                red = Mathf.Lerp(drainFrom, drainTo, t);
                if (t >= 1f) draining = false;
            }

            Apply();
        }

        private void LateUpdate()
        {
            if (!visible || anchor == null) return;

            transform.position = anchor.position + Vector3.up * heightOffset;

            // 카메라를 '바라보게' 하지 않고 회전을 복사한다 — 바라보게 하면 화면 가장자리에서 기울어 보인다.
            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }

        private void Apply()
        {
            red = Mathf.Max(red, shownGreen);
            SetFill(healthFill, shownGreen);
            SetFill(damageFill, red);
        }

        private static void SetFill(RectTransform fill, float ratio)
        {
            if (fill == null) return;

            var max = fill.anchorMax;
            max.x = Mathf.Clamp01(ratio);
            fill.anchorMax = max;
        }

        private void Retarget(EnemyView view)
        {
            if (view == target) return;

            target = view;
            anchor = HeadOf(view);
        }

        /// <summary>머리 본(휴머노이드), 아니면 루트. 대상이 바뀔 때만 찾는다(§7-2의 골반 앵커와 같은 관용구).</summary>
        private static Transform HeadOf(EnemyView view)
        {
            if (view == null) return null;

            var animator = view.GetComponentInChildren<Animator>();
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? head : view.transform;
        }

        private void SetVisible(bool value)
        {
            visible = value;
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            if (group != null) group.alpha = visible && !finaleHidden ? 1f : 0f;
        }
    }
}
