using UnityEngine;
using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.Localization;

[Serializable]
public class DialogData
{
    [Tooltip("한 줄이 다 찍히는 데 걸리는 시간(초). 0이면 한 번에 뜬다.")]
    public float printTime;
    [Tooltip("화자 ID(kira · ogata · ono · guard …, docs/Localization) — 번역하지 않는 키다. 이름표는 Speakers 테이블 speaker.{id}에서 꺼내 찍고, 이름표 색 · 초상 · 목소리 · 카메라 · 배우가 이 ID로 찾는다. 비우면 이름표 없음.")]
    public string name;
    [Tooltip("대사 — Dialogue 테이블 키(docs/Localization).")]
    public LocalizedString line = new LocalizedString();
    // ⚠ 쓰지 않는다(docs/DialogRestyle) — 타자 중 입력은 이제 언제나 전문을 채운다. 저작물 직렬화 호환으로만 남긴다.
    [HideInInspector] [Range(0, 1)] public float skipProgress = 0.75f;
    [Tooltip("강조 줄 — 시작할 때 DialogUI.onEmphasisLine(효과음 · 쉐이크 등)이 한 번 나고 대사가 펀치한다(docs/GarageOnoTalk).")]
    public bool emphasis;
    [Tooltip("초상 표정(docs/DialogPortrait) — 화자의 초상 세트에 있는 표정만 고른다. 비우면 기본 표정.")]
    [DialogExpression] public string expression;
}

/// <summary><see cref="DialogData.expression"/> 드롭다운 표식 — 드로어는 <c>UI/Editor/DialogExpressionDrawer</c>.</summary>
public class DialogExpressionAttribute : PropertyAttribute { }

/// <summary>
/// 대사 창(docs/DialogRestyle). 띠 위로 튀어나온 이름표(화자 색) + 대사 + 넘김 표시. 한 줄씩 타자기로 출력하고,
/// 다 넘어가면 완료를 알린 뒤 스스로 닫는다.
///
/// <para><b>넘기기</b>: 타자 중 입력 = 전문 채우기, 다 찬 뒤 입력 = 다음 줄(줄이 바뀐 직후 <see cref="advanceGuard"/>초는 버린다 — 연타로 두 줄 넘김 방지).
/// 입력은 버튼(<see cref="nextDialog"/>) 또는 <see cref="Advance"/>(숫자키 · 튜토리얼 오토 — <c>DialogStep</c>).</para>
///
/// <para><b>타자기는 TMP <c>maxVisibleCharacters</c>다</b>(<c>CombatBarkView</c>와 같은 방식) — 전문을 한 번 넣고 보이는 글자 수만 늘린다.
/// 리치 텍스트 태그는 TMP가 빼고 센다. 시간은 <c>unscaledDeltaTime</c>(시간이 멈춘 화면 위에서도 흐른다).</para>
///
/// <para><b>표시 계층은 게임플레이를 모른다</b> — 누가 왜 대사를 띄우는지는 부르는 쪽(<c>DialogStep</c>)이,
/// 강조 줄에 무슨 효과가 나는지는 씬 배선(<see cref="onEmphasisLine"/>)이 안다.</para>
///
/// <para><b>왜 정적 접근자인가</b>: <c>DialogStep</c>은 ScriptableObject에 직렬화되므로 씬 오브젝트를
/// 참조할 수 없다. <c>Singleton{T}</c>를 안 쓰는 이유는 그쪽 게터가 <b>없으면 빈 게임오브젝트를 만들어 내기</b> 때문 —
/// 여기서는 자식 참조가 없는 껍데기가 생기느니 <c>null</c>이 낫다(부르는 쪽이 에러를 찍고 그 스텝만 건너뛴다).</para>
/// </summary>
public class DialogUI : MonoBehaviour
{
    /// <summary>씬에 배치된 대사 창. 없으면 <c>null</c>.</summary>
    public static DialogUI Instance { get; private set; }

    /// <summary>줄이 시작될 때마다(강조 여부 무관) — 대화가 끝나 창이 닫히면 <c>null</c>. 화자 배우(<c>DialogActor</c>)가 듣는다(docs/DialogActors).</summary>
    public static event Action<DialogData> LineStarted;

    [Header("Parts")]
    [SerializeField] private GameObject dialog;
    [SerializeField] private TextMeshProUGUI dialogName;
    [SerializeField] private TextMeshProUGUI dialogScript;
    [SerializeField] private Button nextDialog;
    [Tooltip("이름표 판(이름이 없는 줄 · 프롬프트에선 숨긴다).")]
    [SerializeField] private GameObject namePlate;
    [Tooltip("이름표의 화자 색 획.")]
    [SerializeField] private Graphic nameAccent;
    [Tooltip("넘김 표시 — 타자가 끝났을 때만 보이고 위아래로 까딱인다.")]
    [SerializeField] private RectTransform nextMark;

    [Header("Portrait (docs/DialogPortrait)")]
    [Tooltip("초상 칸 — 화자에게 초상이 없는 줄 · 프롬프트에선 숨긴다. 비우면 초상 기능만 꺼진다.")]
    [SerializeField] private RectTransform portraitRoot;
    [SerializeField] private Image portraitImage;
    [Tooltip("초상 칸의 화자 색 획.")]
    [SerializeField] private Graphic portraitAccent;
    [Tooltip("초상이 있을 때 이름표 · 대사를 오른쪽으로 미는 거리.")]
    [SerializeField] private float portraitShift = 440f;
    [Tooltip("화자가 바뀔 때 왼쪽에서 밀려 들어오는 거리와 시간.")]
    [SerializeField] private float portraitEnterOffset = 30f;
    [Min(0.01f)] [SerializeField] private float portraitEnterDuration = 0.12f;
    [Tooltip("같은 화자 · 표정만 바뀔 때 튀는 배율과 시간.")]
    [SerializeField] private float portraitPopScale = 1.05f;
    [Min(0.01f)] [SerializeField] private float portraitPopDuration = 0.08f;

    [Header("Style")]
    [Tooltip("화자 이름 → 이름 색. 비우면 흰색.")]
    [SerializeField] private DialogSpeakerStyle speakerStyle;
    [Tooltip("화자 이름 → 글자마다 나는 짧은 음(docs/TutorialScenario I-1). 비우면 무음.")]
    [SerializeField] private DialogVoiceTable voices;

    [Header("Motion")]
    [Min(0.01f)] [SerializeField] private float openDuration = 0.15f;
    [Tooltip("열릴 때 아래에서 올라오는 거리.")]
    [SerializeField] private float openOffset = 40f;
    [Min(0f)] [SerializeField] private float advanceGuard = 0.1f;
    [SerializeField] private float nextMarkBob = 10f;
    [SerializeField] private float nextMarkSpeed = 6f;
    [Tooltip("강조 줄 펀치 배율(1.15면 15% 커졌다 돌아온다)과 시간.")]
    [SerializeField] private float punchScale = 1.15f;
    [Min(0.01f)] [SerializeField] private float punchDuration = 0.12f;
    [Tooltip("강조 줄의 대사가 화자 색에서 흰색으로 돌아오는 시간.")]
    [Min(0.01f)] [SerializeField] private float tintDuration = 0.4f;

    [Header("Events")]
    [Tooltip("강조 줄(DialogData.emphasis)이 시작될 때 — 씬에서 효과음 · Impulse 쉐이크를 건다. 표시 계층은 그게 무엇인지 모른다.")]
    [SerializeField] private UnityEvent onEmphasisLine;

    private readonly Queue<DialogData> dialogQueue = new Queue<DialogData>();
    private DialogData currentData;
    private Action onFinished;
    private LocalizedString promptText;   // 키로 든다 — 떠 있는 동안 언어가 바뀌면 다시 꺼낸다

    // 타자기
    private bool typing;
    private float typeTimer, charInterval;
    private int shown, total;
    private DialogVoice voice;
    private float lineAge;

    // 움직임
    private CanvasGroup group;
    private RectTransform dialogRect;
    private Vector2 restPosition;
    private float openT;          // 0 = 닫힘, 1 = 열림
    private bool closing;
    private float punchAge = -1f, tintAge = -1f;
    private Color tintColor = Color.white;
    private Vector2 nextMarkRest;

    // 초상
    private string portraitSpeaker;      // 지금 초상의 화자 — 바뀌면 밀려 들어온다
    private float portraitEnterAge = -1f, portraitPopAge = -1f;
    private Vector2 portraitImageRest, namePlateRest, scriptRestMin;

    /// <summary>컴포넌트를 붙이거나 Reset을 눌렀을 때 자식 이름으로 자동 배선한다. <b>에디터 전용 경로다.</b></summary>
    private void Reset()
    {
        Transform found = transform.Find("Dialog");
        if (found == null) return;

        dialog = found.gameObject;
        Transform name = found.Find("NamePlate/Name");
        if (name == null) name = found.Find("Name");
        dialogName = name != null ? name.GetComponent<TextMeshProUGUI>() : null;
        dialogScript = found.Find("Script")?.GetComponent<TextMeshProUGUI>();
        nextDialog = found.Find("Next")?.GetComponent<Button>();
        namePlate = found.Find("NamePlate")?.gameObject;
        nameAccent = found.Find("NamePlate/Accent")?.GetComponent<Graphic>();
        nextMark = found.Find("NextMark") as RectTransform;
        dialog.SetActive(false);
    }

    void Awake()
    {
        // ⚠ 등록은 Awake다(Start가 아니라). Unity는 Start 순서를 보장하지 않으므로
        // 소비자가 자기 Start에서 조회하면 null을 받을 수 있다 - SequenceRunner의 playOnStart가 그 경로다.
        Instance = this;

        // ⚠ 예전에는 여기서 Reset()을 직접 불렀다. 그러면 인스펙터에서 배선한 참조를 매 실행 덮어써
        // 하이어라키의 이름이 계약이 되고 프리팹 구조를 못 바꾼다. 대신 누락을 시끄럽게 잡는다.
        if (dialog == null || dialogName == null || dialogScript == null || nextDialog == null)
        {
            Debug.LogError("[DialogUI] 참조가 배선되지 않았습니다 - 인스펙터에서 채우거나 " +
                           "컴포넌트 우클릭 > Reset으로 자동 배선하세요.", this);
            dialog = null;   // 반쯤 배선된 상태로 돌지 않게 — 모든 진입점이 dialog == null을 본다.
            return;
        }

        nextDialog.onClick.AddListener(Advance);
        dialogRect = dialog.GetComponent<RectTransform>();
        restPosition = dialogRect.anchoredPosition;
        group = dialog.GetComponent<CanvasGroup>();
        if (group == null) group = dialog.AddComponent<CanvasGroup>();
        if (nextMark != null) nextMarkRest = nextMark.anchoredPosition;
        if (namePlate != null) namePlateRest = ((RectTransform)namePlate.transform).anchoredPosition;
        scriptRestMin = dialogScript.rectTransform.offsetMin;
        if (portraitRoot != null && portraitImage == null) portraitRoot = null; // 반쯤 배선 — 초상만 끈다
        if (portraitImage != null) portraitImageRest = portraitImage.rectTransform.anchoredPosition;
        SetPortraitShown(false);
        dialog.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    // 떠 있는 프롬프트는 언어가 바뀌면 다시 꺼낸다(docs/Localization QA BUG-2). 대사 줄은 다음 줄부터 새 언어다.
    private void OnLocaleChanged(Locale _)
    {
        if (promptText != null && currentData == null && dialog != null && dialog.activeSelf)
            dialogScript.text = L10n.Get(promptText);
    }

    /// <summary>
    /// 대사를 띄운다. 다 넘어가면 <paramref name="onDialogFinished"/>가 한 번 불린다.
    ///
    /// <para><b>완료 통보를 인자로 받는다</b> — 예전에는 <c>Action OnExit</c> 필드에 <c>+=</c> 하는 방식이라
    /// 구독이 안 풀려, 대사를 띄우는 쪽이 둘 이상이면 <b>서로의 완료까지 같이 받았다</b>.</para>
    /// </summary>
    public void SetDialog(List<DialogData> datas, Action onDialogFinished = null)
    {
        if (dialog == null) return;

        // ⚠ 이전 호출의 잔여가 남아 있으면 새 대사 뒤에 옛 대사가 이어 붙는다.
        dialogQueue.Clear();
        currentData = null;
        typing = false;
        onFinished = onDialogFinished;

        if (datas != null)
        {
            foreach (DialogData data in datas)
                if (data != null) dialogQueue.Enqueue(data);
        }

        Open();
        NextLine();
    }

    /// <summary>지금 줄이 다 찍혔고 창이 완전히 열려 있다 — 튜토리얼 오토가 이 뒤로 기다렸다 넘긴다.</summary>
    public bool IsLineSettled => currentData != null && !typing && !closing && openT >= 1f;

    /// <summary>떠 있는 대사 줄. 대사가 없으면(프롬프트 포함) <c>null</c>. 얼굴(<c>DialogFace</c>)이 읽는다.</summary>
    public DialogData CurrentLine => currentData;

    /// <summary>글자를 찍는 중이고 방금 찍은 것이 문자 · 숫자다 — 「……」 같은 문장부호에서는 거짓(docs/FaceExpression).</summary>
    public bool IsVoicing => typing && shown > 0 && shown <= dialogScript.textInfo.characterCount
                             && char.IsLetterOrDigit(dialogScript.textInfo.characterInfo[shown - 1].character);

    /// <summary>넘기기(버튼과 같은 경로) — 키 입력 · 튜토리얼 오토가 부른다. 타자 중이면 전문을 채운다.</summary>
    public void Advance()
    {
        if (dialog == null || currentData == null) return;
        if (lineAge < advanceGuard) return;

        if (typing)
        {
            RevealAll();
            return;
        }
        NextLine();
    }

    private void NextLine()
    {
        if (dialogQueue.TryDequeue(out DialogData data))
        {
            BeginLine(data);
            return;
        }
        Close();
    }

    private void BeginLine(DialogData data)
    {
        currentData = data;
        lineAge = 0f;
        if (nextMark != null) nextMark.gameObject.SetActive(false);   // 다음 Update까지 한 프레임 남지 않게

        bool hasName = !string.IsNullOrEmpty(data.name);
        Color color = speakerStyle != null ? speakerStyle.Resolve(data.name) : Color.white;
        if (namePlate != null) namePlate.SetActive(hasName);
        dialogName.text = hasName ? L10n.Speaker(data.name) : string.Empty;
        dialogName.color = color;
        if (nameAccent != null) nameAccent.color = color;
        ApplyPortrait(data, color);

        dialogScript.text = L10n.Get(data.line);
        dialogScript.color = Color.white;
        dialogScript.maxVisibleCharacters = 0;
        dialogScript.ForceMeshUpdate();
        total = dialogScript.textInfo.characterCount;
        shown = 0;
        typeTimer = 0f;
        charInterval = total > 0 && data.printTime > 0f ? data.printTime / total : 0f;
        typing = true;
        voice = voices != null ? voices.Resolve(data.name) : null;
        if (charInterval <= 0f) RevealAll();

        LineStarted?.Invoke(data);

        if (data.emphasis)
        {
            punchAge = 0f;
            tintAge = 0f;
            tintColor = color;
            onEmphasisLine?.Invoke();
        }
    }

    private void RevealAll()
    {
        shown = total;
        dialogScript.maxVisibleCharacters = int.MaxValue;
        typing = false;
    }

    void Update()
    {
        if (dialog == null) return;
        float dt = Time.unscaledDeltaTime;

        TickOpen(dt);
        if (!dialog.activeSelf) return;

        lineAge += dt;
        if (typing) TickTyping(dt);
        TickPortrait(dt);   // 강조 펀치(punchAge)를 읽으므로 TickEmphasis보다 먼저
        TickEmphasis(dt);
        TickNextMark();
    }

    private void TickTyping(float dt)
    {
        typeTimer += dt;
        int target = Mathf.Min(total, Mathf.FloorToInt(typeTimer / charInterval));
        while (shown < target)
        {
            if (voice != null) voice.OnCharacter(shown, dialogScript.textInfo.characterInfo[shown].character);
            shown++;
        }
        dialogScript.maxVisibleCharacters = shown;
        if (shown >= total) RevealAll();
    }

    private void TickEmphasis(float dt)
    {
        RectTransform rt = dialogScript.rectTransform;
        if (punchAge >= 0f)
        {
            punchAge += dt;
            float t = Mathf.Clamp01(punchAge / punchDuration);
            rt.localScale = Vector3.one * Mathf.Lerp(punchScale, 1f, t);
            if (t >= 1f) punchAge = -1f;
        }
        if (tintAge >= 0f)
        {
            tintAge += dt;
            float t = Mathf.Clamp01(tintAge / tintDuration);
            dialogScript.color = Color.Lerp(tintColor, Color.white, t);
            if (t >= 1f) tintAge = -1f;
        }
    }

    // ─── 초상 ───

    /// <summary>화자 이름 → 초상 세트 → 표정. 없으면 칸을 숨기고 이름표 · 대사가 원래 자리로 돌아온다.</summary>
    private void ApplyPortrait(DialogData data, Color color)
    {
        if (portraitRoot == null) return;
        PortraitSet set = speakerStyle != null ? speakerStyle.PortraitsOf(data.name) : null;
        Sprite sprite = set != null ? set.Resolve(data.expression) : null;
        SetPortraitShown(sprite != null);
        if (sprite == null) { portraitSpeaker = null; return; }

        if (portraitAccent != null) portraitAccent.color = color;
        if (portraitSpeaker != data.name) { portraitEnterAge = 0f; portraitPopAge = -1f; }
        else if (portraitImage.sprite != sprite) portraitPopAge = 0f;
        portraitImage.sprite = sprite;
        portraitSpeaker = data.name;
    }

    private void SetPortraitShown(bool shown)
    {
        if (portraitRoot == null) return;
        portraitRoot.gameObject.SetActive(shown);
        float shift = shown ? portraitShift : 0f;
        if (namePlate != null) ((RectTransform)namePlate.transform).anchoredPosition = namePlateRest + Vector2.right * shift;
        dialogScript.rectTransform.offsetMin = scriptRestMin + Vector2.right * shift;
    }

    private void TickPortrait(float dt)
    {
        if (portraitRoot == null || !portraitRoot.gameObject.activeSelf) return;
        RectTransform rt = portraitImage.rectTransform;

        float enter = 1f;
        if (portraitEnterAge >= 0f)
        {
            portraitEnterAge += dt;
            enter = Mathf.Clamp01(portraitEnterAge / portraitEnterDuration);
            if (enter >= 1f) portraitEnterAge = -1f;
        }
        float e = 1f - (1f - enter) * (1f - enter);
        rt.anchoredPosition = portraitImageRest + Vector2.left * (portraitEnterOffset * (1f - e));
        Color c = portraitImage.color; c.a = e; portraitImage.color = c;

        float scale = 1f;
        if (portraitPopAge >= 0f)
        {
            portraitPopAge += dt;
            float t = Mathf.Clamp01(portraitPopAge / portraitPopDuration);
            scale *= Mathf.Lerp(portraitPopScale, 1f, t);
            if (t >= 1f) portraitPopAge = -1f;
        }
        if (punchAge >= 0f) scale *= Mathf.Lerp(punchScale, 1f, Mathf.Clamp01(punchAge / punchDuration));
        rt.localScale = Vector3.one * scale;
    }

    private void TickNextMark()
    {
        if (nextMark == null) return;
        bool show = currentData != null && !typing;
        if (nextMark.gameObject.activeSelf != show) nextMark.gameObject.SetActive(show);
        if (show)
            nextMark.anchoredPosition = nextMarkRest + Vector2.up * (Mathf.Abs(Mathf.Sin(Time.unscaledTime * nextMarkSpeed)) * nextMarkBob);
    }

    // ─── 열고 닫기 ───

    private void Open()
    {
        closing = false;
        if (!dialog.activeSelf)
        {
            openT = 0f;
            dialog.SetActive(true);
        }
        ApplyOpen();
    }

    private void Close()
    {
        currentData = null;
        typing = false;
        portraitSpeaker = null;   // 다음 대화의 첫 줄은 다시 밀려 들어온다

        LineStarted?.Invoke(null);

        // ⚠ 대사가 끝났다고 창을 무조건 내리면, 그 아래 깔려 있던 프롬프트가 같이 사라진다.
        if (promptText == null) closing = true;
        else ShowPromptNow();

        // 콜백이 또 대사를 띄울 수 있으므로 먼저 비우고 부른다.
        Action callback = onFinished;
        onFinished = null;
        callback?.Invoke();
    }

    private void TickOpen(float dt)
    {
        if (!dialog.activeSelf) return;
        float step = dt / openDuration;
        openT = closing ? Mathf.Max(0f, openT - step) : Mathf.Min(1f, openT + step);
        ApplyOpen();
        if (closing && openT <= 0f)
        {
            closing = false;
            dialog.SetActive(false);
            dialogScript.rectTransform.localScale = Vector3.one;
            punchAge = tintAge = -1f;
        }
    }

    private void ApplyOpen()
    {
        float e = 1f - (1f - openT) * (1f - openT);   // ease-out
        group.alpha = e;
        dialogRect.anchoredPosition = restPosition + Vector2.down * (openOffset * (1f - e));
    }

    // ─── 프롬프트 ───
    //
    // 대사와 같은 창을 쓰지만 성질이 다르다: 큐도 타이핑도 완료 콜백도 없고, 내려 달라고 할 때까지 떠 있다.
    // ⚠ 창의 주인이 둘이 되는 문제를 여기서 끝낸다 - 대사가 언제나 이기고, 대사가 끝나면 프롬프트가 돌아온다.
    // 그래서 프롬프트를 띄우는 쪽(Encounter)은 시퀀스가 도는지 알 필요가 없다.

    /// <summary>내려 달라고 할 때까지 떠 있는 한 줄. 대사가 들어오면 잠시 가려졌다가 되돌아온다.</summary>
    public void ShowPrompt(LocalizedString text)
    {
        if (dialog == null) return;
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        promptText = text;
        if (currentData != null) return; // 대사가 우선. 그 대사가 끝나면 Close가 되살린다.

        ShowPromptNow();
    }

    /// <summary>프롬프트를 내린다. 대사가 떠 있으면 그 대사는 건드리지 않는다.</summary>
    public void HidePrompt()
    {
        if (dialog == null) return;

        promptText = null;
        if (currentData != null) return;

        closing = true;
    }

    private void ShowPromptNow()
    {
        typing = false;
        if (namePlate != null) namePlate.SetActive(false);
        SetPortraitShown(false);
        portraitSpeaker = null;
        dialogName.text = string.Empty;
        dialogScript.text = L10n.Get(promptText);
        dialogScript.color = Color.white;
        dialogScript.maxVisibleCharacters = int.MaxValue;
        Open();
    }
}
