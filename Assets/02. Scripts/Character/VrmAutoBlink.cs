using UniVRM10;
using UnityEngine;

/// <summary>
/// VRM 눈 자동 깜빡임. 무작위 간격마다 Blink 표정을 0 → 1 → 0으로 민다.
/// <see cref="blinkRenderer"/>를 채우면 VRM 표정 대신 그 메시의 블렌드셰이프 하나를 민다 —
/// 표정이 비어 있는 VRM(오노 `Ono.vrm`, 눈이 텍스처에 그려져 있다)에 따로 구운 눈꺼풀 셰이프를 쓴다.
/// </summary>
public class VrmAutoBlink : MonoBehaviour
{
    [SerializeField] Vrm10Instance vrm;
    [Tooltip("비우면 VRM Blink 표정. 채우면 이 메시의 블렌드셰이프(blinkShape)를 민다.")]
    [SerializeField] SkinnedMeshRenderer blinkRenderer;
    [SerializeField] string blinkShape = "Blink";
    [Tooltip("깜빡임 간격(초) 범위.")]
    [SerializeField] Vector2 interval = new Vector2(2f, 5f);
    [Tooltip("감았다 뜨는 데 걸리는 시간(초).")]
    [SerializeField] float duration = 0.12f;

    float nextBlink;
    float blinkStart = -1f;

    void Reset() => vrm = GetComponentInParent<Vrm10Instance>();

    int shapeIndex = -1;

    void Start()
    {
        nextBlink = Time.time + Random.Range(interval.x, interval.y);
        if (blinkRenderer != null && blinkRenderer.sharedMesh != null)
            shapeIndex = blinkRenderer.sharedMesh.GetBlendShapeIndex(blinkShape);
    }

    void Update()
    {
        bool useShape = shapeIndex >= 0;
        if (!useShape && (vrm == null || vrm.Runtime == null)) return;

        if (blinkStart < 0f && Time.time >= nextBlink) blinkStart = Time.time;
        float weight = 0f;
        if (blinkStart >= 0f)
        {
            float t = (Time.time - blinkStart) / duration;
            if (t >= 1f)
            {
                blinkStart = -1f;
                nextBlink = Time.time + Random.Range(interval.x, interval.y);
            }
            else weight = 1f - Mathf.Abs(t * 2f - 1f);
        }
        if (useShape) blinkRenderer.SetBlendShapeWeight(shapeIndex, weight * 100f);
        else vrm.Runtime.Expression.SetWeight(ExpressionKey.Blink, weight);
    }
}
