using UnityEngine;

/// <summary>
/// 대화 배우(docs/DialogActors) — <see cref="DialogUI.LineStarted"/>를 듣고, 자기 줄이면 제스처 하나, 남의 줄이면 대기(듣기).
/// 화자는 이름 문자열(<c>DialogData.name</c>)로 가린다 — <c>DialogVoiceTable</c> · <c>DialogSpeakerStyle</c>과 같은 키.
///
/// <para><b>대화 동안만 Animator를 빌린다</b> — 첫 줄에 원래 컨트롤러를 기억하고 공용 컨트롤러(<see cref="controller"/>:
/// <c>Idle</c> · <c>GestureA</c> · <c>GestureB</c>, 제스처는 Exit Time으로 Idle에 돌아간다)의 오버라이드로 바꿨다가,
/// 대화가 끝나면(<c>LineStarted(null)</c>) 되돌린다. 그래서 대화 밖의 동작(오노의 드릴 중 대기 등)은 그대로다.</para>
///
/// <para>제스처는 A/B 상태를 번갈아 쓴다 — 재생 중인 상태의 클립을 갈아 끼우면 튄다.</para>
///
/// <para>⚠ 전투 적(<c>EnemyView</c>가 Animator 주인)에는 붙이지 않는다 — 대화 전용 모델에만(Character §6-3과 같은 이유).</para>
/// </summary>
[RequireComponent(typeof(Animator))]
public class DialogActor : MonoBehaviour
{
    private static readonly int IdleState = Animator.StringToHash("Idle");
    private static readonly int GestureA = Animator.StringToHash("GestureA");
    private static readonly int GestureB = Animator.StringToHash("GestureB");

    [Tooltip("이 배우의 화자 이름 — DialogData.name과 같은 문자열.")]
    [SerializeField] private string speaker;
    [Tooltip("공용 대화 컨트롤러(Idle · GestureA · GestureB).")]
    [SerializeField] private RuntimeAnimatorController controller;
    [SerializeField] private AnimationClip idle;
    [SerializeField] private AnimationClip[] gestures;
    [Tooltip("강조 줄(DialogData.emphasis)에서 고르는 큰 몸짓. 비우면 gestures에서.")]
    [SerializeField] private AnimationClip[] emphasisGestures;
    [Min(0f)] [SerializeField] private float crossFade = 0.25f;

    private Animator animator;
    private AnimatorOverrideController overrides;
    private RuntimeAnimatorController original;
    private bool borrowed, useB;
    private int lastGesture = -1, lastEmphasis = -1;

    void Awake() => animator = GetComponent<Animator>();

    void OnEnable() => DialogUI.LineStarted += HandleLine;

    void OnDisable()
    {
        DialogUI.LineStarted -= HandleLine;
        Release();
    }

    private void HandleLine(DialogData line)
    {
        if (line == null)
        {
            Release();
            return;
        }

        Borrow();
        if (line.name == speaker) PlayGesture(line.emphasis);
        else if (!IsIn(IdleState)) animator.CrossFadeInFixedTime(IdleState, crossFade);
    }

    private void PlayGesture(bool emphasis)
    {
        bool big = emphasis && emphasisGestures != null && emphasisGestures.Length > 0;
        AnimationClip clip = big ? Pick(emphasisGestures, ref lastEmphasis) : Pick(gestures, ref lastGesture);
        if (clip == null) return;

        useB = !useB;
        overrides[useB ? "GestureB" : "GestureA"] = clip;
        animator.CrossFadeInFixedTime(useB ? GestureB : GestureA, crossFade, 0, 0f);
    }

    /// <summary>직전과 다른 것을 고른다(하나뿐이면 그것).</summary>
    private static AnimationClip Pick(AnimationClip[] list, ref int last)
    {
        if (list == null || list.Length == 0) return null;
        int i = Random.Range(0, list.Length);
        if (list.Length > 1 && i == last) i = (i + 1) % list.Length;
        last = i;
        return list[i];
    }

    private void Borrow()
    {
        if (borrowed || controller == null) return;
        original = animator.runtimeAnimatorController;
        if (overrides == null)
        {
            overrides = new AnimatorOverrideController(controller);
            overrides["Idle"] = idle;
        }
        animator.runtimeAnimatorController = overrides;
        animator.Play(IdleState, 0, Random.value);   // 둘이 같은 박자로 숨쉬지 않게
        borrowed = true;
    }

    private void Release()
    {
        if (!borrowed) return;
        if (animator != null) animator.runtimeAnimatorController = original;
        borrowed = false;
    }

    private bool IsIn(int state)
    {
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        return now.shortNameHash == state && !animator.IsInTransition(0);
    }
}
