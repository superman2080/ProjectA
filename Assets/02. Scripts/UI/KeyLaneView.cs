using TMPro;
using UnityEngine;

/// <summary>
/// 레인 가운데 숫자 — <b>지금 눌러야 할 키</b>(연타면 남은 타수)와 입력 반응(docs/FocusRingLane D5·D6).
/// <c>PatternHandler</c>가 직접 부른다(놓친 노드 넘김엔 이벤트가 없어서다, D4). 비어 있으면 핸들러가 조용히 건너뛴다.
///
/// <list type="bullet">
/// <item>정타 — 숫자가 누른 키 방향 칼선으로 <b>두 동강</b>(키 5는 찌르기: 커지며 흩어진다) + 레인 쉐이크</item>
/// <item>변칙타 — 칼선만 지나가고 안 갈라진다(칼선 방향으로 튕기며 사라짐) + 레인 쉐이크</item>
/// <item>놓침 — 숫자가 아래로 떨어지며 사라진다</item>
/// </list>
///
/// <para><b>베어짐은 회전한 stencil <c>Mask</c> 반쪽 둘</b>(조각 템플릿). ⚠ <c>RectMask2D</c>는 회전을 무시해 대각선에서 사선으로 안 갈라진다.
/// 조각 템플릿 구조: 루트(CanvasGroup) ─ <c>halfA</c>(Mask + 반평면 Image, 피벗이 칼선 위) ─ 숫자 TMP / <c>halfB</c>(반대쪽) ─ 숫자 TMP / 칼선(선택).</para>
///
/// <para><b>다음 숫자</b>는 가운데 숫자 위(<see cref="nextOffset"/>)에서 대기한다 — 위로 갈수록 투명한 세로 그라데이션이라 지금 숫자와 헷갈리지 않는다.
/// 베어지거나 떨어지면 가운데 숫자가 그 자리에서 <see cref="slideDuration"/> 동안 빠르게 내려온다.
/// 대기 라벨은 <c>keyLabel</c>을 런타임에 복제한다(씬마다 배선하지 않는다).</para>
///
/// <para>반응은 <c>Time.deltaTime</c>으로 돈다 — 튜토리얼 슬로우(timeScale)와 같이 느려진다.</para>
/// </summary>
public class KeyLaneView : MonoBehaviour
{
    [Tooltip("쉐이크로 흔들 루트(테두리·숫자). 다가오는 표시는 여기 밑에 두지 않는다 — 위치가 타이밍 단서다.")]
    [SerializeField] private RectTransform shakeRoot;
    [SerializeField] private TMP_Text keyLabel;
    [Tooltip("숫자 테두리. 판정 대상이 없으면(숫자가 없으면) 숫자와 함께 숨는다 — 탐색 중 빈 고리가 남지 않게.")]
    [SerializeField] private UnityEngine.UI.Graphic frame;
    [Tooltip("레인 뒷판(어두운 띠·원판). 테두리와 함께 숨고 뜬다. shakeRoot 밖에 둔다 — 뒷판은 흔들지 않는다.")]
    [SerializeField] private UnityEngine.UI.Graphic[] backplates;

    [Header("Next")]
    [Tooltip("다음 숫자가 대기하는 자리(가운데 숫자 기준 오프셋, 캔버스 단위).")]
    [SerializeField] private Vector2 nextOffset = new Vector2(0f, 160f);
    [Tooltip("대기 숫자 맨 위 알파.")]
    [Range(0f, 1f)]
    [SerializeField] private float nextTopAlpha = 0f;
    [Tooltip("대기 숫자 맨 아래 알파.")]
    [Range(0f, 1f)]
    [SerializeField] private float nextBottomAlpha = 0.6f;
    [Tooltip("베어진 뒤 다음 숫자가 가운데로 내려오는 시간.")]
    [Min(0.01f)]
    [SerializeField] private float slideDuration = 0.08f;

    [Header("Cut")]
    [Tooltip("베어짐 조각 템플릿(비활성 자식). 구조는 클래스 주석.")]
    [SerializeField] private KeyLaneCutPiece cutTemplate;
    [Min(1)]
    [SerializeField] private int cutPoolSize = 4;
    [Min(0.01f)]
    [SerializeField] private float cutDuration = 0.35f;
    [Tooltip("정타 조각이 칼선 법선 방향으로 벌어지는 거리(캔버스 단위).")]
    [SerializeField] private float cutTravel = 120f;
    [Tooltip("반응 조각의 시작 알파. 1보다 낮아야 같은 자리에 뜬 다음 숫자와 겹쳐 읽히지 않는다(QA BUG-02).")]
    [Range(0f, 1f)]
    [SerializeField] private float pieceStartAlpha = 0.7f;
    [Tooltip("Perfect 정타로 베어진 숫자 조각의 색.")]
    [SerializeField] private Color perfectCutColor = Color.red;
    [Tooltip("놓친 숫자가 떨어지는 거리(캔버스 단위).")]
    [SerializeField] private float dropTravel = 80f;

    [Header("Shake")]
    [Min(0f)]
    [SerializeField] private float shakeDuration = 0.08f;
    [Min(0f)]
    [SerializeField] private float shakeAmplitude = 6f;

    [Header("Mash")]
    [SerializeField] private float mashPunchScale = 1.15f;
    [Min(0.01f)]
    [SerializeField] private float mashPunchDuration = 0.08f;

    private enum CutKind { Split, Thrust, Deflect, Drop }

    private KeyLaneCutPiece[] pieces;
    private CutKind[] kinds;
    private Vector2[] dirs;     // 칼선 방향(단위)
    private float[] ages;
    private int nextPiece;

    private Vector2 shakeBase;
    private bool shakeBaseCached;
    private float shakeLeft;
    private float punchLeft;

    private string shownText;

    private TMP_Text nextLabel;
    private string nextText;
    private Vector2 labelBase;
    private float slideLeft;

    private void EnsurePieces()
    {
        if (pieces != null || cutTemplate == null) return;

        cutTemplate.gameObject.SetActive(false);
        pieces = new KeyLaneCutPiece[cutPoolSize];
        kinds = new CutKind[cutPoolSize];
        dirs = new Vector2[cutPoolSize];
        ages = new float[cutPoolSize];
        for (int i = 0; i < cutPoolSize; i++)
            pieces[i] = Instantiate(cutTemplate, cutTemplate.transform.parent, false);
    }

    /// <summary>가운데 숫자를 키(0~8)로. 같으면 아무것도 안 한다.</summary>
    public void Show(int key) => SetText((key + 1).ToString());

    /// <summary>연타 남은 타수. <paramref name="punch"/>면 숫자가 잠깐 커진다.</summary>
    public void SetMashCount(int remaining, bool punch)
    {
        SetText(remaining.ToString());
        if (punch) punchLeft = mashPunchDuration;
    }

    public void Hide()
    {
        SetText(null);
        SetNext(null);
    }

    /// <summary>대기 숫자를 키(0~8)로. null이면 감춘다.</summary>
    public void SetNext(int? key)
    {
        string text = key.HasValue ? (key.Value + 1).ToString() : null;
        if (nextLabel == null || text == nextText) return;
        nextText = text;
        if (text != null) nextLabel.text = text;
        nextLabel.gameObject.SetActive(text != null);
    }

    // 시작은 숨김 — 첫 판정 대상이 생길 때 숫자와 테두리가 같이 뜬다.
    void Awake()
    {
        if (keyLabel != null)
        {
            var rt = (RectTransform)keyLabel.transform;
            labelBase = rt.anchoredPosition;

            nextLabel = Instantiate(keyLabel, rt.parent, false);
            nextLabel.name = "NextKeyLabel";
            nextLabel.transform.SetSiblingIndex(rt.GetSiblingIndex());   // 지금 숫자 뒤에 그린다
            ((RectTransform)nextLabel.transform).anchoredPosition = labelBase + nextOffset;
            Color top = Color.white, bottom = Color.white;
            top.a = nextTopAlpha;
            bottom.a = nextBottomAlpha;
            nextLabel.enableVertexGradient = true;
            nextLabel.colorGradient = new VertexGradient(top, top, bottom, bottom);
            nextLabel.gameObject.SetActive(false);
        }
        ApplyVisible(false);
    }

    // 다음 숫자가 대기 자리에서 가운데로 내려온다. 글자는 같은 프레임 LateUpdate(UpdateLane)가 바꾼다.
    private void StartSlide()
    {
        if (keyLabel == null) return;
        slideLeft = slideDuration;
        ((RectTransform)keyLabel.transform).anchoredPosition = labelBase + nextOffset;
    }

    private void SetText(string text)
    {
        if (keyLabel == null || text == shownText) return;
        shownText = text;
        if (text != null) keyLabel.text = text;
        ApplyVisible(text != null);
    }

    // 조각(cutTemplate 사본)은 건드리지 않는다 — 마지막 노드의 베어짐은 판정 대상이 사라진 뒤에도 끝까지 보여야 한다.
    private void ApplyVisible(bool visible)
    {
        if (keyLabel != null) keyLabel.gameObject.SetActive(visible);
        if (frame != null) frame.enabled = visible;
        if (backplates == null) return;
        foreach (var plate in backplates)
            if (plate != null) plate.enabled = visible;
    }

    /// <summary>
    /// 입력 반응. <paramref name="text"/>가 null이면 지금 보이는 숫자를 벤다(연타 마지막 타).
    /// <paramref name="pressedKey"/>(0~8)의 방향이 칼선이다(§1-1, 키패드 자리 = 칼이 끝나는 방향).
    /// <paramref name="perfect"/> 정타면 베어지는 숫자가 <see cref="perfectCutColor"/>다.
    /// </summary>
    public void Cut(string text, int pressedKey, bool matched, bool perfect)
    {
        StartShake();

        Vector2 dir = PatternHandler.KeyDirection(pressedKey);
        CutKind kind = !matched ? CutKind.Deflect : dir == Vector2.zero ? CutKind.Thrust : CutKind.Split;
        Spawn(text ?? shownText, kind, dir == Vector2.zero ? Vector2.right : dir.normalized,
              matched && perfect ? perfectCutColor : (Color?)null);
        StartSlide();
    }

    /// <summary>놓친 숫자가 떨어진다(쉐이크 없음).</summary>
    public void Drop(string text)
    {
        Spawn(text ?? shownText, CutKind.Drop, Vector2.right);
        StartSlide();
    }

    /// <summary>곡 중단 — 숫자·조각·쉐이크를 전부 거둔다.</summary>
    public void Clear()
    {
        Hide();
        shakeLeft = punchLeft = slideLeft = 0f;
        ApplyShake(Vector2.zero);
        if (keyLabel != null) ((RectTransform)keyLabel.transform).anchoredPosition = labelBase;
        if (keyLabel != null) keyLabel.transform.localScale = Vector3.one;
        if (pieces == null) return;
        foreach (var p in pieces) p.Release();
    }

    private void Spawn(string text, CutKind kind, Vector2 dir, Color? color = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsurePieces();
        if (pieces == null) return;

        // 빈 조각이 없으면 가장 오래된 것을 뺏는다(돌려 쓰기).
        int index = nextPiece;
        for (int i = 0; i < pieces.Length; i++)
        {
            int k = (nextPiece + i) % pieces.Length;
            if (pieces[k].gameObject.activeSelf) continue;
            index = k;
            break;
        }
        nextPiece = (index + 1) % pieces.Length;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        // 칼선은 베기·변칙타만 — 찌르기(키 5)는 방향이 없어 칼선을 그리면 키 4/6 베기로 읽힌다(QA BUG-03).
        pieces[index].Begin(text, angle, kind == CutKind.Split || kind == CutKind.Deflect,
                           pieceStartAlpha, color);
        kinds[index] = kind;
        dirs[index] = dir;
        ages[index] = 0f;
    }

    private void StartShake()
    {
        if (shakeRoot == null) return;
        if (!shakeBaseCached) { shakeBase = shakeRoot.anchoredPosition; shakeBaseCached = true; }
        shakeLeft = shakeDuration;
    }

    private void ApplyShake(Vector2 offset)
    {
        if (shakeRoot != null && shakeBaseCached) shakeRoot.anchoredPosition = shakeBase + offset;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (shakeLeft > 0f)
        {
            shakeLeft -= dt;
            float k = shakeDuration > 0f ? Mathf.Clamp01(shakeLeft / shakeDuration) : 0f;
            ApplyShake(shakeLeft > 0f ? Random.insideUnitCircle * (shakeAmplitude * k) : Vector2.zero);
        }

        if (punchLeft > 0f && keyLabel != null)
        {
            punchLeft -= dt;
            float s = Mathf.Lerp(1f, mashPunchScale, Mathf.Clamp01(punchLeft / mashPunchDuration));
            keyLabel.transform.localScale = new Vector3(s, s, 1f);
        }

        if (slideLeft > 0f && keyLabel != null)
        {
            slideLeft -= dt;
            float s = 1f - Mathf.Clamp01(slideLeft / slideDuration);
            s = 1f - (1f - s) * (1f - s);   // 감속 — 빠르게 떨어져 제자리에 앉는다
            ((RectTransform)keyLabel.transform).anchoredPosition = Vector2.Lerp(labelBase + nextOffset, labelBase, s);
        }

        if (pieces == null) return;
        for (int i = 0; i < pieces.Length; i++)
        {
            var p = pieces[i];
            if (!p.gameObject.activeSelf) continue;

            ages[i] += dt;
            float t = Mathf.Clamp01(ages[i] / cutDuration);
            if (t >= 1f) { p.Release(); continue; }

            // 제곱 감쇠 + 낮은 시작 알파 — 같은 자리에 뜬 다음 숫자를 가리지 않게 빨리 빠진다(QA BUG-02).
            float fade = pieceStartAlpha * (1f - t) * (1f - t);
            switch (kinds[i])
            {
                case CutKind.Split:
                    p.Pose(Vector2.zero, cutTravel * t, 1f, fade, fade);
                    break;
                case CutKind.Thrust:
                    p.Pose(Vector2.zero, 0f, 1f + 0.6f * t, fade, fade);
                    break;
                case CutKind.Deflect:
                    // 칼선 방향으로 감쇠 진동하며 사라진다 — 막혔다(안 갈라짐).
                    p.Pose(dirs[i] * (Mathf.Sin(t * Mathf.PI * 6f) * 10f * fade), 0f, 1f, fade, fade);
                    break;
                case CutKind.Drop:
                    p.Pose(Vector2.down * (dropTravel * t * t), 0f, 1f, fade, 0f);
                    break;
            }
        }
    }
}
