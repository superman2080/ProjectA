using UnityEngine;

/// <summary>
/// 대화 배우의 얼굴(docs/FaceExpression) — 자기 줄이면 그 줄의 표정을 짓고, 글자가 찍히는 동안 입을 움직인다.
/// 몸짓은 <see cref="DialogActor"/>, 깜빡임은 <see cref="VrmAutoBlink"/>가 맡는다.
///
/// <para>남의 줄에서는 입만 다물고 표정은 유지한다. 대화가 끝나면 무표정으로 돌아온다.
/// 음성이 없어 발음과는 맞추지 않는다 — 입 모양을 직전과 다르게 돌려 쓴다.</para>
///
/// <para>⚠ 메시에 <c>FaceShapeBaker</c>가 구운 셰이프(<c>Face_*</c> · <c>Mouth_*</c>)가 있어야 한다.
/// VRM 표정에 연결된 셰이프(<c>EA_*</c>)는 VRM 런타임이 매 프레임 덮어쓰므로 여기서 밀지 않는다.</para>
/// </summary>
public class DialogFace : MonoBehaviour
{
    public static readonly string[] EmotionShapes = { "Face_Happy", "Face_Angry", "Face_Sad", "Face_Relaxed", "Face_Surprised" };
    public static readonly string[] MouthShapes = { "Mouth_Aa", "Mouth_Ih", "Mouth_Ou", "Mouth_Ee", "Mouth_Oh" };

    [Tooltip("이 배우의 화자 ID — DialogData.name과 같은 문자열.")]
    [SerializeField] private string speaker;
    [SerializeField] private SkinnedMeshRenderer head;
    [SerializeField] private FaceExpressionTable table;
    [Tooltip("표정이 다 바뀌는 데 걸리는 시간(초).")]
    [Min(0.01f)] [SerializeField] private float emotionDuration = 0.2f;
    [Tooltip("입 모양 하나를 유지하는 시간(초).")]
    [Min(0.02f)] [SerializeField] private float mouthInterval = 0.11f;
    [Tooltip("입을 다 벌리거나 다무는 데 걸리는 시간(초).")]
    [Min(0.01f)] [SerializeField] private float mouthDuration = 0.08f;
    [Tooltip("입을 벌리는 크기 범위.")]
    [SerializeField] private Vector2 mouthSize = new Vector2(0.5f, 0.95f);

    private readonly int[] emotionIndex = new int[EmotionShapes.Length], mouthIndex = new int[MouthShapes.Length];
    private readonly float[] emotion = new float[EmotionShapes.Length], mouth = new float[MouthShapes.Length];
    private FaceExpressionTable.Entry target;
    private int vowel = -1;
    private float vowelSize, vowelTimer;

    void Awake()
    {
        Mesh mesh = head != null ? head.sharedMesh : null;
        bool found = mesh != null;
        for (int i = 0; found && i < EmotionShapes.Length; i++) found = (emotionIndex[i] = mesh.GetBlendShapeIndex(EmotionShapes[i])) >= 0;
        for (int i = 0; found && i < MouthShapes.Length; i++) found = (mouthIndex[i] = mesh.GetBlendShapeIndex(MouthShapes[i])) >= 0;
        if (found) return;
        Debug.LogWarning($"[DialogFace] {name}: 머리 메시에 얼굴 셰이프가 없다 — Tools/Face/Bake Face Shapes로 굽는다.", this);
        enabled = false;
    }

    void OnDisable()
    {
        target = default;
        vowel = -1;
        System.Array.Clear(emotion, 0, emotion.Length);
        System.Array.Clear(mouth, 0, mouth.Length);
        if (head != null && head.sharedMesh != null && emotionIndex[0] != mouthIndex[0]) Apply();
    }

    void Update()
    {
        DialogUI ui = DialogUI.Instance;
        DialogData line = ui != null ? ui.CurrentLine : null;
        bool mine = line != null && line.name == speaker;
        if (line == null) target = default;
        else if (mine && table != null) target = table.Resolve(line.expression);

        float dt = Time.unscaledDeltaTime;   // 타자기와 같은 시계
        TickMouth(mine && ui.IsVoicing, dt);
        for (int i = 0; i < emotion.Length; i++)
            emotion[i] = Mathf.MoveTowards(emotion[i], target[i], dt / emotionDuration);
        Apply();
    }

    private void TickMouth(bool voicing, float dt)
    {
        vowelTimer -= dt;
        if (!voicing) { vowel = -1; vowelTimer = 0f; }
        else if (vowelTimer <= 0f)
        {
            vowel = vowel < 0 ? Random.Range(0, mouth.Length) : (vowel + Random.Range(1, mouth.Length)) % mouth.Length;
            vowelSize = Random.Range(mouthSize.x, mouthSize.y);
            vowelTimer = mouthInterval;
        }
        for (int i = 0; i < mouth.Length; i++)
            mouth[i] = Mathf.MoveTowards(mouth[i], i == vowel ? vowelSize : 0f, dt / mouthDuration);
    }

    private void Apply()
    {
        for (int i = 0; i < emotion.Length; i++) head.SetBlendShapeWeight(emotionIndex[i], emotion[i] * 100f);
        for (int i = 0; i < mouth.Length; i++) head.SetBlendShapeWeight(mouthIndex[i], mouth[i] * 100f);
    }
}
