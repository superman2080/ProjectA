using UnityEngine;

/// <summary>
/// 팩스 종이가 출력구에서 밀려 나온다(docs/TutorialScenario J-2). 켜지는 순간(<c>OnEnable</c>)부터
/// <see cref="duration"/> 동안 종이(<see cref="paper"/>)를 출력구 안쪽에서 바깥 끝까지 <b>등속</b>으로 민다 — 인쇄 속도로 읽히게.
///
/// <para>출력구 안쪽은 부모의 <c>RectMask2D</c>가 가린다 — 종이가 팩스 몸통 뒤로 삐져나오지 않는다.
/// 켜는 쪽은 Timeline의 Activation 트랙(Post-playback Active)이다. Animation 트랙을 안 쓰는 이유: 재생이 끝나면
/// 애니메이터가 값을 되돌려 종이가 출력구로 빨려 들어갈 수 있다.</para>
///
/// <para>깊이판(<see cref="depthBacker"/>, 종이 뒤 불투명 쿼드 — 화면 외곽선이 종이 뒤 팩스 선을 긋지 않게, docs/FaxDocument)은
/// 마스크에 안 잘리므로 종이의 <b>보이는 부분</b>(종이 ∩ 마스크)에 맞춰 줄인다.</para>
/// </summary>
public class FaxPaperFeed : MonoBehaviour
{
    [Tooltip("밀려 나오는 종이(RectTransform). 부모 마스크의 위쪽 가장자리 = 출력구.")]
    [SerializeField] private RectTransform paper;

    [Tooltip("다 나오는 데 걸리는 시간(초).")]
    [Min(0.01f)] [SerializeField] private float duration = 1.8f;

    [Tooltip("다 나왔을 때의 위치(캔버스 단위, 음수 = 출력구 밖으로 더 빠져나옴). 머리글이 몸통에 가리지 않게.")]
    [SerializeField] private float endY;

    [Tooltip("종이 자식 깊이판(Quad). 보이는 부분에 맞춰 줄인다. 비우면 안 건드린다.")]
    [SerializeField] private Transform depthBacker;

    private float startY, elapsed;

    void OnEnable()
    {
        if (paper == null) { enabled = false; return; }
        startY = paper.rect.height;   // 종이 전체가 출력구 안쪽(마스크 밖)에서 시작
        elapsed = 0f;
        paper.anchoredPosition = new Vector2(paper.anchoredPosition.x, startY);
        FitBacker();
    }

    void Update()
    {
        if (paper == null || elapsed >= duration) return;
        elapsed += Time.deltaTime;
        float y = Mathf.Lerp(startY, endY, Mathf.Clamp01(elapsed / duration));
        paper.anchoredPosition = new Vector2(paper.anchoredPosition.x, y);
        FitBacker();
    }

    private void FitBacker()
    {
        if (depthBacker == null || !(paper.parent is RectTransform mask)) return;
        Rect p = paper.rect;
        Rect m = mask.rect;
        m.position -= (Vector2)paper.localPosition;   // 마스크 사각형을 종이 로컬로(같은 평면, 회전 없음)
        float xMin = Mathf.Max(p.xMin, m.xMin), xMax = Mathf.Min(p.xMax, m.xMax);
        float yMin = Mathf.Max(p.yMin, m.yMin), yMax = Mathf.Min(p.yMax, m.yMax);
        bool visible = xMax > xMin && yMax > yMin;
        depthBacker.gameObject.SetActive(visible);
        if (!visible) return;
        depthBacker.localPosition = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, depthBacker.localPosition.z);
        depthBacker.localScale = new Vector3(xMax - xMin, yMax - yMin, 1f);
    }
}
