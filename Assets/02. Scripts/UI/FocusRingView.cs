using System;
using System.Collections;
using PatternSpace;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 레인(화면 중하단 고정 띠, docs/FocusRingLane)의 <b>다가오는 표시 한 쌍</b>. 좌·우 표시가 가운데 숫자(<c>KeyLaneView</c>)를 향해
/// 등속으로 다가와 <see cref="OnArrived"/> 순간(= 입력 정각)에 숫자 테두리에 닿는다.
/// 이름은 예전 "줄어드는 링" 시절 것이다 — 레인 전용 뷰를 새로 만들 때까지의 임시 구현이다(Plan D2).
///
/// <para>탐색 개시 링(<see cref="ShowStatic"/>)은 표시 없이 고리(<see cref="background"/>) + 가운데 숫자만 띄운다 — 적 몸에 붙는다.</para>
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class FocusRingView : MonoBehaviour, IPoolable
{
    [Tooltip("개시 링 고리. 다가오는 표시 모드에서는 꺼진다.")]
    [SerializeField] private Image background;
    [Tooltip("개시 링 가운데 숫자.")]
    [SerializeField] private TMP_Text indexLabel;

    [Tooltip("왼쪽 표시. 프리팹에 놓인 자리가 도착 자리(가운데 숫자 테두리에 닿는 곳)다.")]
    [SerializeField] private RectTransform leftMarker;
    [Tooltip("오른쪽 표시. 프리팹에 놓인 자리가 도착 자리다.")]
    [SerializeField] private RectTransform rightMarker;
    [Tooltip("표시에 붙은 작은 키 숫자 — 레인에서는 쓰지 않는다(늘 숨긴다).")]
    [SerializeField] private TMP_Text[] markerLabels;

    [Tooltip("표시가 출발할 때 도착 자리에서 바깥으로 떨어진 거리(캔버스 단위).")]
    [Min(0f)]
    [SerializeField] private float markerStartDistance = 420f;

    [Tooltip("가운데 숫자의 쌍이 아닌(뒤에 대기 중인) 표시의 알파.")]
    [Range(0f, 1f)]
    [SerializeField] private float queuedMarkerAlpha = 0.45f;

    public int PointIndex { get; private set; }
    public NodeType Type { get; private set; }

    /// <summary>표시가 도착한 순간(= 입력 정각). PatternHandler가 회수한다.</summary>
    public event Action<FocusRingView> OnArrived;

    private RectTransform rectTransform;
    private CanvasGroup group;
    private Coroutine approachRoutine;

    private Vector2 leftEnd, rightEnd;
    private bool endsCached;

    private Vector2 pendingTarget;
    private float pendingDuration;
    private bool isStatic;

    void Awake()
    {
        rectTransform = (RectTransform)transform;
        CacheEnds();
    }

    private void CacheEnds()
    {
        if (endsCached) return;
        if (leftMarker != null) leftEnd = leftMarker.anchoredPosition;
        if (rightMarker != null) rightEnd = rightMarker.anchoredPosition;
        endsCached = true;
    }

    private CanvasGroup Group
    {
        get
        {
            if (group == null && !TryGetComponent(out group)) group = gameObject.AddComponent<CanvasGroup>();
            return group;
        }
    }

    /// <summary>풀에서 대여 직후(비활성 상태에서도) 호출 — 시각 요소만 채우고 이동은 시작하지 않는다.</summary>
    /// <param name="color">표시 색. null이면 프리팹 색 그대로(레인).</param>
    public void Initialize(int displayIndex, Color? color, NodeType type, Vector2 targetLocalPos, float duration)
    {
        PointIndex = displayIndex - 1;
        Type = type;
        isStatic = false;
        CacheEnds();

        if (color.HasValue)
        {
            SetMarkerColor(leftMarker, color.Value);
            SetMarkerColor(rightMarker, color.Value);
        }
        SetStaticVisuals(false);
        SetLabel(null);

        pendingTarget = targetLocalPos;
        pendingDuration = duration;
    }

    /// <summary>개시 링 — 표시 없이 고리와 숫자만. 이동·도착이 없다.</summary>
    public void ShowStatic(int key)
    {
        PointIndex = key;
        Type = NodeType.Start;
        isStatic = true;
        SetStaticVisuals(true);
        SetLabel((key + 1).ToString());
    }

    private static void SetMarkerColor(RectTransform marker, Color color)
    {
        if (marker != null && marker.TryGetComponent(out Graphic graphic)) graphic.color = color;
    }

    private void SetStaticVisuals(bool on)
    {
        if (background != null) background.enabled = on;
        if (indexLabel != null) indexLabel.gameObject.SetActive(false);
        if (leftMarker != null) leftMarker.gameObject.SetActive(!on);
        if (rightMarker != null) rightMarker.gameObject.SetActive(!on);
    }

    /// <summary>뒤에 대기 중인 표시면 흐리게(Plan D3). 가운데 숫자의 쌍만 불투명하다.</summary>
    public void SetQueued(bool queued) => Group.alpha = queued ? queuedMarkerAlpha : 1f;

    /// <summary>
    /// 숫자 글자 — 개시 링은 가운데 숫자. 다가오는 표시의 작은 숫자는 늘 <c>null</c>(숨김)이다.
    /// <para><c>null</c>을 주면 감춘다 — 풀에서 재사용되므로 반납 시 반드시 끈다.</para>
    /// </summary>
    public void SetLabel(string text)
    {
        bool show = !string.IsNullOrEmpty(text);

        if (isStatic)
        {
            if (indexLabel == null) return;
            indexLabel.gameObject.SetActive(show);
            if (show) indexLabel.text = text;
            return;
        }

        if (markerLabels == null) return;
        foreach (var label in markerLabels)
        {
            if (label == null) continue;
            label.gameObject.SetActive(show);
            if (show) label.text = text;
        }
    }

    /// <summary>자리를 옮긴다(부모 로컬). 개시 링이 적을 따라가므로 <c>PatternHandler.LateUpdate</c>가 매 프레임 부른다.</summary>
    public void SetAnchoredPosition(Vector2 position)
    {
        pendingTarget = position;
        if (rectTransform != null) rectTransform.anchoredPosition = position;
    }

    public void OnSpawn()
    {
        gameObject.SetActive(true);

        StopShrinking();
        if (isStatic) return;
        approachRoutine = StartCoroutine(ApproachRoutine(pendingTarget, pendingDuration));
    }

    public void OnDespawn()
    {
        StopShrinking();
        OnArrived = null;
        SetLabel(null);
        isStatic = false;
        SetQueued(false);
        SetMarkerOffset(0f);
        if (background != null) background.enabled = true;
        gameObject.SetActive(false);
    }

    private void SetMarkerOffset(float distance)
    {
        if (leftMarker != null) leftMarker.anchoredPosition = leftEnd + Vector2.left * distance;
        if (rightMarker != null) rightMarker.anchoredPosition = rightEnd + Vector2.right * distance;
    }

    /// <summary>
    /// 표시를 <see cref="markerStartDistance"/>에서 도착 자리로 <b>선형</b>으로 옮긴다.
    /// 이징을 넣지 않는 이유: 등속이어야 남은 시간이 거리로 정직하게 읽힌다.
    /// </summary>
    private IEnumerator ApproachRoutine(Vector2 targetLocalPos, float duration)
    {
        rectTransform.anchoredPosition = targetLocalPos;

        float t = 0f;
        while (t < duration)
        {
            SetMarkerOffset(markerStartDistance * (1f - t / duration));
            yield return null;
            t += Time.deltaTime;
        }

        SetMarkerOffset(0f);
        approachRoutine = null;
        OnArrived?.Invoke(this);
    }

    public void StopShrinking()
    {
        if (approachRoutine != null)
        {
            StopCoroutine(approachRoutine);
            approachRoutine = null;
        }
    }
}
