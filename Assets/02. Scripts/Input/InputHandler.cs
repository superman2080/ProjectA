using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 플레이어 입력의 모드. <b>정확히 한 액션 맵만 켜진다</b>(<see cref="InputHandler.SetMode"/>).
///
/// <para>구독자마다 "탐색 중이면 무시" 가드를 다는 대신 맵 자체를 끈다 —
/// 탐색 중에는 노드 입력 이벤트가 <b>애초에 발행되지 않는다</b>.</para>
/// </summary>
public enum PlayerInputMode
{
    /// <summary>패턴 노드(1~9) + 회피(Space). 무대 위에서만 켜진다.</summary>
    Combat,

    /// <summary>이동(WASD) + 시점(마우스). 무대 밖에서만 켜진다.</summary>
    Explore,
}

/// <summary>
/// <b>게임플레이 입력의 유일한 출처.</b> <c>IngameInputs</c>(Input System 에셋)를 소유하고,
/// 원시 입력을 의미 있는 이벤트로만 밖에 내보낸다 — 노드 입력(1~9)과 회피(Space), 그리고 탐색 이동.
///
/// <para><b>단일 책임</b>: 여기는 "무슨 키가 눌렸나"만 안다. 그 입력이 판정인지 회피인지,
/// 창 안인지 밖인지는 구독자(<c>PatternHandler</c> · <c>DodgeDirector</c>)가 정한다.
/// 그래서 키 바인딩 변경은 <c>IngameInputs.inputactions</c> 한 곳에서 끝나고,
/// 구독자는 <c>UnityEngine.InputSystem</c>에 의존하지 않는다.</para>
///
/// <para><b>모드가 하나 더 있다</b>(<see cref="PlayerInputMode"/>). 탐색과 전투는 같은 키보드를 쓰지만
/// 같은 시각에 둘 다 유효해서는 안 된다 — 걷는 동안 숫자키가 판정으로 흘러 들어가면 안 되고,
/// 곡 도중 WASD가 플레이어를 무대 밖으로 끌고 나가면 위치의 주인이 둘이 된다(CLAUDE.md §11-2).
/// <b>그 배타성은 액션 맵이 표현한다</b> — Input System이 그러라고 있는 기능이다.</para>
/// </summary>
public class InputHandler : MonoBehaviour
{
    private const int PointCount = 9;

    private IngameInputs inputActions;

    /// <summary>패턴인풋 노드 입력. 인자는 인덱스(0~8). <c>Combat</c> 모드에서만 발행된다.</summary>
    public event Action<int> OnKeyPressed;

    /// <summary>회피 입력(Player/Dodge = <c>&lt;Keyboard&gt;/space</c>). <c>Combat</c> 모드에서만 발행된다.</summary>
    public event Action OnDodgePressed;

    /// <summary>
    /// 상호작용 입력(Explore/Interact = <c>&lt;Keyboard&gt;/e</c>). <c>Explore</c> 모드에서만 발행된다.
    /// 지금 이것을 듣는 것은 재도전 프롬프트 하나뿐이다.
    /// </summary>
    public event Action OnInteractPressed;

    /// <summary>
    /// 탐색 중 숫자키(1~9) 입력. 인자는 인덱스(0~8). <c>Explore</c> 모드에서만 발행된다 —
    /// 탐색 교전의 개시 링(docs/ExploreCombat Step 5)이 듣는다. 판정 입력(<see cref="OnKeyPressed"/>)과 섞이지 않게 이벤트를 나눈다.
    /// </summary>
    public event Action<int> OnExploreKeyPressed;

    /// <summary>지금 켜져 있는 맵.</summary>
    public PlayerInputMode Mode { get; private set; } = PlayerInputMode.Combat;

    /// <summary>
    /// 탐색 이동 입력(정규화 전 원시 Vector2). <b>맵이 꺼져 있으면 Input System이 0을 돌려준다</b> —
    /// 호출부에 모드 가드가 필요 없는 이유다.
    /// </summary>
    public Vector2 MoveInput => inputActions != null ? inputActions.Explore.Move.ReadValue<Vector2>() : Vector2.zero;

    /// <summary>탐색 시점 입력(마우스 델타 / 스틱).</summary>
    public Vector2 LookInput => inputActions != null ? inputActions.Explore.Look.ReadValue<Vector2>() : Vector2.zero;

    /// <summary>
    /// 탐색 달리기(Explore/Sprint = <c>&lt;Keyboard&gt;/leftShift</c>)를 <b>지금 누르고 있는가</b>.
    /// 이벤트가 아닌 것은 "눌린 동안"이 곧 상태라서다 — 누름/뗌 두 이벤트로 같은 상태를 재조립하면
    /// 모드 전환 도중 놓친 뗌이 그대로 굳는다(맵이 꺼지면 이 값은 저절로 false다).
    /// </summary>
    public bool SprintHeld => sprintAction != null && sprintAction.IsPressed();

    void Awake()
    {
        inputActions = new IngameInputs();
    }

    void Start()
    {
        var playerMap = inputActions.Player.Get();
        for (int i = 0; i < PointCount; i++)
        {
            int index = i;
            InputAction action = playerMap.FindAction($"Input{i + 1}");
            action.performed += (ctx) => OnKeyPressed?.Invoke(index);
        }
        inputActions.Player.Dodge.performed += HandleDodgePerformed;

        // 자동생성 래퍼를 거치지 않고 이름으로 찾는다 - 위 Input1~9와 같은 관용구이며,
        // 액션을 하나 더 넣어도 래퍼 재생성 타이밍에 컴파일이 걸리지 않는다.
        interactAction = inputActions.Explore.Get().FindAction("Interact");
        if (interactAction != null) interactAction.performed += HandleInteractPerformed;
        else Debug.LogWarning("[InputHandler] Explore 맵에 Interact 액션이 없습니다 - 상호작용이 무반응입니다.", this);

        sprintAction = inputActions.Explore.Get().FindAction("Sprint");
        if (sprintAction == null)
            Debug.LogWarning("[InputHandler] Explore 맵에 Sprint 액션이 없습니다 - 탐색이 걷기로만 돕니다.", this);

        // 기본값은 전투다 — 배선만 하고 모드를 안 바꾼 씬은 예전과 똑같이 돈다.
        SetMode(Mode);
    }

    /// <summary>
    /// 켜져 있는 액션 맵을 갈아끼운다. <b>언제나 정확히 한 맵만 켜진다</b> —
    /// 두 맵을 동시에 켤 수 있는 경로를 두지 않는 것이 이 메서드의 요지다.
    /// </summary>
    public void SetMode(PlayerInputMode mode)
    {
        Mode = mode;
        if (inputActions == null) return;

        // ⚠ 조건 대입만 쓴다. "if (전투면 켜기)" 형태로 쓰면 반대 전이에서 끄는 것을 빠뜨릴 수 있다.
        SetMapEnabled(inputActions.Player.Get(), mode == PlayerInputMode.Combat);
        SetMapEnabled(inputActions.Explore.Get(), mode == PlayerInputMode.Explore);
    }

    private static void SetMapEnabled(InputActionMap map, bool on)
    {
        if (on) map.Enable();
        else map.Disable();
    }

    private InputAction interactAction;
    private InputAction sprintAction;

    // ponytail: 탐색 숫자키는 액션 맵을 안 거치고 키보드를 직접 읽는다(IngameInputs는 자동생성이라 맵을 늘리면
    // 에셋·래퍼를 같이 고쳐야 한다). 패드·리바인딩을 지원할 때 Explore 맵에 액션으로 옮긴다.
    void Update()
    {
        if (Mode != PlayerInputMode.Explore || OnExploreKeyPressed == null) return;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        for (int i = 0; i < PointCount; i++)
        {
            if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                OnExploreKeyPressed.Invoke(i);
        }
    }

    void OnDestroy()
    {
        // 플레이 도중 스크립트가 리컴파일되면 이 필드(직렬화 대상이 아니다)만 null이 된 채
        // 오브젝트가 살아남아, 플레이를 끝낼 때 여기서 NullReference가 난다.
        if (inputActions == null) return;

        inputActions.Player.Dodge.performed -= HandleDodgePerformed;
        if (interactAction != null) interactAction.performed -= HandleInteractPerformed;
        inputActions.Player.Disable();
        inputActions.Explore.Disable();
        inputActions.Dispose();
    }

    private void HandleDodgePerformed(InputAction.CallbackContext _) => OnDodgePressed?.Invoke();

    private void HandleInteractPerformed(InputAction.CallbackContext _) => OnInteractPressed?.Invoke();
}
