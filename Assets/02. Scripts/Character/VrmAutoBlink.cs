using UniVRM10;
using UnityEngine;

/// <summary>
/// VRM 눈 자동 깜빡임. 무작위 간격마다 Blink 표정을 0 → 1 → 0으로 민다.
/// </summary>
public class VrmAutoBlink : MonoBehaviour
{
    [SerializeField] Vrm10Instance vrm;
    [Tooltip("깜빡임 간격(초) 범위.")]
    [SerializeField] Vector2 interval = new Vector2(2f, 5f);
    [Tooltip("감았다 뜨는 데 걸리는 시간(초).")]
    [SerializeField] float duration = 0.12f;

    float nextBlink;
    float blinkStart = -1f;

    void Reset() => vrm = GetComponentInParent<Vrm10Instance>();

    void Start() => nextBlink = Time.time + Random.Range(interval.x, interval.y);

    void Update()
    {
        if (vrm == null || vrm.Runtime == null) return;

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
        vrm.Runtime.Expression.SetWeight(ExpressionKey.Blink, weight);
    }
}
