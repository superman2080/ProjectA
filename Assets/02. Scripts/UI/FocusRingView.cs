using System;
using System.Collections;
using PatternSpace;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 교전 적 둘레의 키 자리에서 <b>줄어드는 링</b>. 링이 고정 고리(<see cref="targetRing"/>, 크기 = <see cref="endSize"/>)에
/// 포개지는 순간이 입력 타이밍이다(docs/KeySlashCombat D14 — 예전엔 화면 중앙 노브가 그 기준이었다).
/// 위치는 <c>PatternHandler</c>가 매 프레임 적을 따라 옮기고(<see cref="SetAnchoredPosition"/>) 이 클래스는 크기만 줄인다 —
/// 타이밍 단서는 위치가 아니라 크기라 위치가 흔들려도 판정이 안 깨진다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class FocusRingView : MonoBehaviour, IPoolable
{
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text indexLabel;

    [Tooltip("수축이 끝났을 때의 크기. 고정 고리(targetRing)와 같은 크기가 되는 순간이 입력 타이밍이다.")]
    [SerializeField] private Vector2 endSize = new Vector2(60f, 60f);

    [Tooltip("수축 목표를 보여 주는 고정 고리(자식). 비우면 없음. 크기는 endSize로 맞춰진다.")]
    [SerializeField] private RectTransform targetRing;

    public int PointIndex { get; private set; }
    public NodeType Type { get; private set; }

    /// <summary>수축이 끝난 순간(= 입력 타이밍). 낙하 노드의 OnArrived와 같은 계약이라 PatternHandler 쪽 회수 구조가 그대로 쓰인다.</summary>
    public event Action<FocusRingView> OnArrived;

    private RectTransform rectTransform;
    private Coroutine shrinkRoutine;

    private Vector2 pendingTarget;
    private float pendingStartScale;
    private float pendingDuration;

    void Awake()
    {
        rectTransform = (RectTransform)transform;
    }

    /// <summary>풀에서 대여 직후(비활성 상태에서도) 호출 — 시각 요소만 채우고 수축은 시작하지 않는다.</summary>
    public void Initialize(int displayIndex, Color color, NodeType type, Vector2 targetLocalPos, float startScale, float duration)
    {
        PointIndex = displayIndex - 1;
        Type = type;

        if (background != null)
            background.color = color;
        // 키 번호는 설정이 켜져 있을 때만 쓴다(연타는 PatternHandler가 곧바로 남은 타수로 덮는다).
        ShowKeyNumber(GameProgress.ShowRingKeyLabel);

        if (targetRing != null)
        {
            // ⚠ 고정 고리는 링 크기를 따라가면 안 된다 — 부모(링)의 sizeDelta가 줄어도 같은 크기로 남게 앵커를 가운데 한 점으로 둔다.
            targetRing.anchorMin = targetRing.anchorMax = new Vector2(0.5f, 0.5f);
            targetRing.sizeDelta = endSize;
            targetRing.anchoredPosition = Vector2.zero;
        }

        pendingTarget = targetLocalPos;
        pendingStartScale = startScale;
        pendingDuration = duration;
    }

    /// <summary>
    /// 링 가운데 글자 — 일반 링은 키 번호(설정 <c>GameProgress.ShowRingKeyLabel</c>), 연타 게이지는 남은 타수.
    /// <para><c>null</c>을 주면 다시 감춘다 — 풀에서 재사용되므로 반납 시 반드시 꺼야 한다.</para>
    /// </summary>
    public void SetLabel(string text)
    {
        if (indexLabel == null) return;

        bool show = !string.IsNullOrEmpty(text);
        showsKeyNumber = false;
        indexLabel.gameObject.SetActive(show);
        if (show) indexLabel.text = text;
    }

    /// <summary>링 자리를 옮긴다(부모 로컬). 적을 따라가므로 <c>PatternHandler.LateUpdate</c>가 매 프레임 부른다.</summary>
    public void SetAnchoredPosition(Vector2 position)
    {
        pendingTarget = position;
        if (rectTransform != null) rectTransform.anchoredPosition = position;
    }

    // 설정이 바뀌면 살아 있는 링에도 즉시 반영한다. 연타 게이지(키 번호가 아니라 타수)는 건드리지 않는다.
    private bool showsKeyNumber;

    void OnEnable() => GameProgress.OnSettingsChanged += HandleSettingsChanged;
    void OnDisable() => GameProgress.OnSettingsChanged -= HandleSettingsChanged;

    private void HandleSettingsChanged()
    {
        // 다른 글자(연타 타수)를 달고 있으면 건드리지 않는다.
        if (indexLabel == null || (indexLabel.gameObject.activeSelf && !showsKeyNumber)) return;
        ShowKeyNumber(GameProgress.ShowRingKeyLabel);
    }

    private void ShowKeyNumber(bool show)
    {
        SetLabel(show ? (PointIndex + 1).ToString() : null);
        showsKeyNumber = show;
    }

    public void OnSpawn()
    {
        gameObject.SetActive(true);

        if (shrinkRoutine != null)
            StopCoroutine(shrinkRoutine);
        shrinkRoutine = StartCoroutine(ShrinkRoutine(pendingTarget, pendingStartScale, pendingDuration));
    }

    public void OnDespawn()
    {
        StopShrinking();
        OnArrived = null;
        SetLabel(null);   // ⚠ 안 끄면 다음 대여가 남의 타수를 달고 나온다(일반 패턴에서 숫자가 보인다).
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 크기를 <paramref name="startScale"/>배에서 <see cref="endSize"/>로 <b>선형</b>으로 줄인다.
    /// 이징을 넣지 않는 이유: 등속이어야 남은 시간이 크기로 정직하게 읽힌다 — 곡선을 먹이면 타이밍 판단이 왜곡된다.
    /// </summary>
    private IEnumerator ShrinkRoutine(Vector2 targetLocalPos, float startScale, float duration)
    {
        rectTransform.anchoredPosition = targetLocalPos;   // 이후 위치는 SetAnchoredPosition이 민다

        Vector2 startSize = endSize * startScale;
        rectTransform.sizeDelta = startSize;

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            rectTransform.sizeDelta = Vector2.Lerp(startSize, endSize, duration <= 0f ? 1f : t / duration);
            yield return null;
        }

        rectTransform.sizeDelta = endSize;
        shrinkRoutine = null;
        OnArrived?.Invoke(this);
    }

    public void StopShrinking()
    {
        if (shrinkRoutine != null)
        {
            StopCoroutine(shrinkRoutine);
            shrinkRoutine = null;
        }
    }
}
