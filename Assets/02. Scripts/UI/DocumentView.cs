using UnityEngine;

/// <summary>
/// 문서 한 장을 화면 가운데에 보여 주고, 다음 입력에 반으로 찢는다(docs/TutorialScenario K-3).
/// 문면은 <see cref="DocumentContent"/>(언어마다 글자 + 사진)를 두 반쪽의 <see cref="DocumentSheetView"/>가 각각 그린다(docs/FaxDocument).
///
/// <para>문서는 처음부터 조각 둘이다 — 같은 문면을 stencil <c>Mask</c> 반쪽(톱니 가장자리) 둘로 가렸다(<see cref="KeyLaneCutPiece"/>와 같은 방식).
/// 찢기는 두 조각을 떨며 당겼다가 좌우로 벌리며 떨어뜨린다.</para>
///
/// <para>입력을 모른다 — 다음 입력은 시퀀스(<c>WaitInputStep</c>)가 기다리고 <c>DocumentStep</c>이 <see cref="Tear"/>를 부른다.
/// 정적 접근자는 <see cref="DialogUI"/>와 같은 관용구(§15). 시간은 <c>Time.deltaTime</c>(일시정지에 같이 멈춘다).</para>
/// </summary>
public class DocumentView : MonoBehaviour
{
    public static DocumentView Instance { get; private set; }

    [Tooltip("켜고 끄는 루트(어둡게 깔기 · 문서 · 다음 아이콘). 이 컴포넌트는 그 밖에 둔다.")]
    [SerializeField] private CanvasGroup root;
    [SerializeField] private RectTransform sheet;
    [SerializeField] private RectTransform halfLeft;
    [SerializeField] private RectTransform halfRight;
    [SerializeField] private DocumentSheetView sheetLeft;
    [SerializeField] private DocumentSheetView sheetRight;
    [SerializeField] private CanvasGroup nextIcon;

    [Header("Sound")]
    [SerializeField] private AudioClip tearClip;
    [Range(0f, 1f)] [SerializeField] private float tearVolume = 0.9f;

    [Header("Show")]
    [Min(0.01f)] [SerializeField] private float showDuration = 0.25f;
    [SerializeField] private float riseOffset = 40f;

    [Header("Tear")]
    [Tooltip("찢어지기 전 버티는 시간(초) — 조각이 떨며 당겨진다.")]
    [Min(0f)] [SerializeField] private float strainDuration = 0.12f;
    [SerializeField] private float strainPx = 6f;
    [Min(0.01f)] [SerializeField] private float fallDuration = 0.7f;
    [SerializeField] private float spreadPx = 160f;
    [SerializeField] private float fallPx = 520f;
    [SerializeField] private float tiltDegrees = 14f;

    private enum Phase { Hidden, Showing, Shown, Tearing }
    private Phase phase = Phase.Hidden;
    private float t;
    private Vector2 leftHome, rightHome;

    /// <summary>찢기가 끝날 때까지 참.</summary>
    public bool IsBusy => phase == Phase.Tearing;

    /// <summary>등장 · 찢기 애니메이션 중이면 참 — 튜토리얼 오토가 다 뜬 뒤를 기다린다.</summary>
    public bool IsAnimating => phase == Phase.Showing || phase == Phase.Tearing;

    void Awake()
    {
        Instance = this;
        if (root == null || sheet == null || halfLeft == null || halfRight == null)
        {
            Debug.LogError("[DocumentView] 참조가 배선되지 않았습니다.", this);
            enabled = false;
            return;
        }
        leftHome = halfLeft.anchoredPosition;
        rightHome = halfRight.anchoredPosition;
        root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Show(DocumentContent content)
    {
        if (sheetLeft != null) sheetLeft.Apply(content);
        if (sheetRight != null) sheetRight.Apply(content);
        ResetHalves();
        root.alpha = 0f;
        if (nextIcon != null) nextIcon.alpha = 0f;
        root.gameObject.SetActive(true);
        phase = Phase.Showing;
        t = 0f;
    }

    public void Tear()
    {
        if (phase == Phase.Hidden) return;
        if (nextIcon != null) nextIcon.alpha = 0f;
        root.alpha = 1f;
        sheet.anchoredPosition = Vector2.zero;
        if (tearClip != null) SfxManager.Instance.Play(tearClip, tearVolume, Random.Range(0.95f, 1.05f));
        phase = Phase.Tearing;
        t = 0f;
    }

    void Update()
    {
        if (phase == Phase.Hidden) return;
        t += Time.deltaTime;

        switch (phase)
        {
            case Phase.Showing:
            {
                float s = Mathf.Clamp01(t / showDuration);
                float e = 1f - (1f - s) * (1f - s);
                root.alpha = s;
                sheet.anchoredPosition = new Vector2(0f, -riseOffset * (1f - e));
                if (s >= 1f) { phase = Phase.Shown; t = 0f; }
                break;
            }
            case Phase.Shown:
                if (nextIcon != null) nextIcon.alpha = 0.55f + 0.45f * Mathf.Cos(t * 4f);
                break;

            case Phase.Tearing:
                if (t < strainDuration)
                {
                    // 버팀 — 양쪽으로 몇 px 당겨지며 떤다.
                    float pull = strainPx * (t / strainDuration);
                    float jitter = Random.Range(-1f, 1f) * strainPx * 0.4f;
                    halfLeft.anchoredPosition = leftHome + new Vector2(-pull, jitter);
                    halfRight.anchoredPosition = rightHome + new Vector2(pull, -jitter);
                    break;
                }

                float f = Mathf.Clamp01((t - strainDuration) / fallDuration);
                float spread = 1f - (1f - f) * (1f - f);   // 벌어짐은 감속
                float drop = f * f;                        // 떨어짐은 가속
                halfLeft.anchoredPosition = leftHome + new Vector2(-strainPx - spreadPx * spread, -fallPx * drop);
                halfRight.anchoredPosition = rightHome + new Vector2(strainPx + spreadPx * spread, -fallPx * drop * 0.9f);
                halfLeft.localRotation = Quaternion.Euler(0f, 0f, tiltDegrees * spread);
                halfRight.localRotation = Quaternion.Euler(0f, 0f, -tiltDegrees * 1.2f * spread);
                root.alpha = 1f - Mathf.Clamp01((f - 0.4f) / 0.6f);

                if (f >= 1f)
                {
                    root.gameObject.SetActive(false);
                    ResetHalves();
                    phase = Phase.Hidden;
                }
                break;
        }
    }

    private void ResetHalves()
    {
        halfLeft.anchoredPosition = leftHome;
        halfRight.anchoredPosition = rightHome;
        halfLeft.localRotation = Quaternion.identity;
        halfRight.localRotation = Quaternion.identity;
        sheet.anchoredPosition = Vector2.zero;
    }
}
