using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// <see cref="KeyLaneView"/>의 베어짐 조각 하나 — 칼선 각도로 회전한 루트 밑에 stencil <c>Mask</c> 반쪽 둘.
/// 각 반쪽은 피벗이 칼선 위에 있고(halfA = 위쪽 면, halfB = 아래쪽 면) 숫자 사본을 역회전해 똑바로 든다.
/// 반쪽을 루트 로컬 위·아래(= 칼선 법선)로 밀면 숫자가 칼선을 따라 갈라진다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class KeyLaneCutPiece : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform halfA;
    [SerializeField] private RectTransform halfB;
    [SerializeField] private TMP_Text labelA;
    [SerializeField] private TMP_Text labelB;
    [Tooltip("칼선 그림(선택). 루트 x축 방향으로 길게.")]
    [SerializeField] private Graphic slashLine;

    private RectTransform Root => (RectTransform)transform;

    private Color baseColor;
    private bool baseColorCached;

    /// <param name="alpha">시작 알파 — 첫 프레임부터 이 값으로 그린다(Update가 이미 지난 프레임에 1로 번쩍이지 않게, QA BUG-05).</param>
    /// <param name="color">숫자 색. null이면 템플릿 색(Perfect 정타만 칠한다).</param>
    public void Begin(string text, float angle, bool showSlash, float alpha, Color? color = null)
    {
        if (!baseColorCached && labelA != null) { baseColor = labelA.color; baseColorCached = true; }
        Color c = color ?? baseColor;
        if (labelA != null) labelA.color = c;
        if (labelB != null) labelB.color = c;

        gameObject.SetActive(true);
        Root.localRotation = Quaternion.Euler(0f, 0f, angle);

        var counter = Quaternion.Euler(0f, 0f, -angle);
        SetupLabel(labelA, text, counter);
        SetupLabel(labelB, text, counter);

        if (slashLine != null) slashLine.gameObject.SetActive(showSlash);
        Pose(Vector2.zero, 0f, 1f, alpha, alpha);
    }

    private static void SetupLabel(TMP_Text label, string text, Quaternion rotation)
    {
        if (label == null) return;
        label.text = text;
        label.transform.localRotation = rotation;
        label.transform.localPosition = Vector3.zero;   // 반쪽 피벗(= 칼선 가운데) 위 — 두 사본이 정확히 포개진다
    }

    /// <param name="offset">루트 이동(부모 기준).</param>
    /// <param name="separation">반쪽이 칼선 법선으로 벌어진 거리.</param>
    public void Pose(Vector2 offset, float separation, float scale, float alpha, float slashAlpha)
    {
        Root.anchoredPosition = offset;
        Root.localScale = new Vector3(scale, scale, 1f);
        if (halfA != null) halfA.localPosition = Vector3.up * separation;
        if (halfB != null) halfB.localPosition = Vector3.down * separation;
        if (group != null) group.alpha = alpha;
        if (slashLine != null) slashLine.canvasRenderer.SetAlpha(slashAlpha);
    }

    /// <summary>반납 — 바꾼 것을 전부 되돌리고 끈다(풀 규율).</summary>
    public void Release()
    {
        Pose(Vector2.zero, 0f, 1f, 1f, 1f);
        Root.localRotation = Quaternion.identity;
        gameObject.SetActive(false);
    }
}
