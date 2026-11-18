using UniVRM10;
using UnityEngine;

/// <summary>
/// VRM 표정 테스트용(플레이 중 화면 좌상단 버튼). 감정 하나를 골라 부드럽게 전환하고 자동 깜빡임을 돌린다.
/// 키 입력을 안 쓰는 이유: 1~9는 패턴 입력, F1~F4는 디버그 입력, Space는 회피가 쓰고 있다.
/// </summary>
public class KiraExpressionTest : MonoBehaviour
{
    [SerializeField] Vrm10Instance vrm;

    [Tooltip("감정 전환 속도(가중치/초).")]
    [SerializeField] float blendSpeed = 6f;

    [SerializeField] bool autoBlink = true;
    [SerializeField] Vector2 blinkInterval = new Vector2(2f, 5f);
    [SerializeField] float blinkDuration = 0.12f;

    static readonly ExpressionKey[] Emotions =
    {
        ExpressionKey.Neutral, ExpressionKey.Happy, ExpressionKey.Angry,
        ExpressionKey.Sad, ExpressionKey.Relaxed, ExpressionKey.Surprised,
    };

    static readonly ExpressionKey[] Mouths =
    {
        ExpressionKey.Aa, ExpressionKey.Ih, ExpressionKey.Ou, ExpressionKey.Ee, ExpressionKey.Oh,
    };

    readonly float[] emotionWeights = new float[Emotions.Length];
    int targetEmotion;
    int mouth = -1;
    float nextBlink;
    float blinkStart = -1f;

    void Reset() => vrm = GetComponentInParent<Vrm10Instance>();

    void Start() => nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);

    void Update()
    {
        if (vrm == null || vrm.Runtime == null) return;
        var expr = vrm.Runtime.Expression;

        for (int i = 0; i < Emotions.Length; i++)
        {
            float goal = i == targetEmotion ? 1f : 0f;
            emotionWeights[i] = Mathf.MoveTowards(emotionWeights[i], goal, blendSpeed * Time.deltaTime);
            expr.SetWeight(Emotions[i], emotionWeights[i]);
        }

        for (int i = 0; i < Mouths.Length; i++)
            expr.SetWeight(Mouths[i], i == mouth ? 1f : 0f);

        expr.SetWeight(ExpressionKey.Blink, autoBlink ? BlinkWeight() : 0f);
    }

    float BlinkWeight()
    {
        if (blinkStart < 0f && Time.time >= nextBlink) blinkStart = Time.time;
        if (blinkStart < 0f) return 0f;

        float t = (Time.time - blinkStart) / blinkDuration;
        if (t >= 1f)
        {
            blinkStart = -1f;
            nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
            return 0f;
        }
        return 1f - Mathf.Abs(t * 2f - 1f); // 0 → 1 → 0
    }

    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 220, 400), GUI.skin.box);
        GUILayout.Label("Emotion");
        for (int i = 0; i < Emotions.Length; i++)
            if (GUILayout.Toggle(targetEmotion == i, Emotions[i].Name)) targetEmotion = i;

        GUILayout.Label("Mouth");
        GUILayout.BeginHorizontal();
        for (int i = 0; i < Mouths.Length; i++)
            if (GUILayout.Toggle(mouth == i, Mouths[i].Name)) mouth = i;
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Mouth off")) mouth = -1;

        autoBlink = GUILayout.Toggle(autoBlink, "Auto blink");
        if (GUILayout.Button("Blink now")) nextBlink = Time.time;
        GUILayout.EndArea();
    }
}
