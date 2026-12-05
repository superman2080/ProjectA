using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

/// <summary>전투 대사 한 줄 — 적 일러스트 + 이름 + 대사.</summary>
[Serializable]
public struct BarkLine
{
    public Sprite portrait;
    [Tooltip("화자 ID(docs/Localization) — 이름은 Speakers 테이블에서. 비우면 이름 없음(가이드 줄).")]
    public string speaker;
    [Tooltip("대사 — Dialogue 테이블 키.")]
    public LocalizedString line;

    [Tooltip("보이는 시간(초). 0이면 창의 기본값.")]
    [Min(0f)] public float duration;
    [Tooltip("가이드 대사(조작 안내 등) — 한 번에 다 뜨고 소리가 없다(docs/TutorialScenario I-1).")]
    public bool guide;
}

/// <summary>
/// 전투 전용 대사 창(docs/TutorialScenario C). 화면 오른쪽에 칸을 쌓는다 — 새 칸이 맨 아래로 들어오면
/// 위의 칸들이 한 칸씩 감속하며 올라가고 흐려진다. 최대 <see cref="maxVisible"/>칸, 넘치면 가장 오래된 칸이 사라진다.
///
/// <para><b>최신 칸은 최소 <see cref="minDwell"/>초 보인다</b> — 그 전에 온 대사는 대기열에서 기다린다.
/// <see cref="DialogUI"/>와 달리 아무것도 기다리게 하지 않는다(부르는 쪽은 즉시 돌아간다).</para>
///
/// <para>정적 접근자는 <see cref="DialogUI"/>와 같은 관용구다(§15) — 없으면 <c>null</c>.
/// 시간은 <c>Time.deltaTime</c>이라 일시정지에 같이 멈춘다.</para>
/// </summary>
public class CombatBarkView : MonoBehaviour
{
    public static CombatBarkView Instance { get; private set; }

    [Tooltip("칸 원본. 꺼진 채로 둔다 — Awake가 복제해 돌려 쓴다.")]
    [SerializeField] private CombatBarkEntry template;

    [Min(1)]
    [SerializeField] private int maxVisible = 3;

    [Tooltip("자리(0 = 최신)별 알파. 길이가 maxVisible보다 짧으면 마지막 값을 쓴다.")]
    [SerializeField] private float[] depthAlpha = { 1f, 0.55f, 0.3f };

    [Tooltip("칸 사이 세로 간격(px). 자리 n의 높이 = n × spacing.")]
    [SerializeField] private float spacing = 150f;

    [Tooltip("새 칸이 들어올 때 시작하는 높이(px, 음수 = 아래에서 올라온다).")]
    [SerializeField] private float enterOffset = -40f;

    [Tooltip("감속 보간 세기. 클수록 빨리 자리에 붙는다(1 - exp(-k·dt)).")]
    [SerializeField] private float settleSharpness = 12f;

    [Tooltip("최신 칸의 최소 체류 시간(초). 그 전에 온 대사는 기다린다.")]
    [SerializeField] private float minDwell = 1f;

    [Tooltip("BarkLine.duration이 0일 때의 표시 시간(초).")]
    [SerializeField] private float defaultDuration = 3f;

    [SerializeField] private float fadeInDuration = 0.15f;
    [SerializeField] private float fadeOutDuration = 0.25f;

    [Header("Typing")]
    [Tooltip("화자 이름 → 글자마다 나는 짧은 음. 비우면 무음(타자기는 그대로).")]
    [SerializeField] private DialogVoiceTable voices;
    [Tooltip("초당 찍히는 글자 수. 가이드 대사(BarkLine.guide)는 한 번에 다 뜬다.")]
    [Min(1f)] [SerializeField] private float charsPerSecond = 30f;
    [Tooltip("전투 중 대화음 음량 배율 — 판정 박을 흐리지 않게 일반 대사보다 낮게.")]
    [Range(0f, 1f)] [SerializeField] private float blipVolumeScale = 0.5f;

    private class Item
    {
        public CombatBarkEntry entry;
        public int depth;
        public float age;
        public float duration;
        public bool removing;
        public float typed;       // 찍힌 글자 수(소수)
        public int shown;         // 화면에 보이는 글자 수
        public int total;         // 보이는 글자 총수(리치 태그 제외)
        public DialogVoice voice;
    }

    private readonly List<Item> active = new();
    private readonly Stack<CombatBarkEntry> free = new();
    private readonly Queue<BarkLine> pending = new();
    private float sinceLastShow = float.MaxValue;

    void Awake()
    {
        Instance = this;

        if (template == null)
        {
            Debug.LogError("[CombatBarkView] 칸 원본(template)이 배선되지 않았습니다.", this);
            return;
        }

        template.gameObject.SetActive(false);

        // 보이는 칸 + 넘쳐서 사라지는 중인 칸 하나.
        for (int i = 0; i <= maxVisible; i++)
        {
            CombatBarkEntry entry = Instantiate(template, template.transform.parent);
            entry.name = $"{template.name}_{i}";
            entry.ResetState();
            free.Push(entry);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>대사 한 줄을 띄운다. 최신 칸이 아직 최소 체류 시간 안이면 대기열에 넣는다.</summary>
    public void Show(BarkLine line) => pending.Enqueue(line);

    /// <summary>모든 칸과 대기열을 즉시 비운다(재시작 등).</summary>
    public void Clear()
    {
        pending.Clear();
        foreach (Item item in active) Release(item.entry);
        active.Clear();
        sinceLastShow = float.MaxValue;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        sinceLastShow += dt;

        if (pending.Count > 0 && sinceLastShow >= minDwell) Present(pending.Dequeue());

        float settle = 1f - Mathf.Exp(-settleSharpness * dt);

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Item item = active[i];
            item.age += dt;
            TickTyping(item, dt);
            if (!item.removing && item.age >= item.duration) item.removing = true;

            RectTransform rect = item.entry.Rect;
            Vector2 pos = rect.anchoredPosition;
            pos.y = Mathf.Lerp(pos.y, item.depth * spacing, settle);
            rect.anchoredPosition = pos;

            CanvasGroup group = item.entry.Group;
            if (item.removing)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, dt / Mathf.Max(fadeOutDuration, 0.01f));
                if (group.alpha > 0f) continue;

                Release(item.entry);
                active.RemoveAt(i);
                continue;
            }

            float target = AlphaAt(item.depth);
            group.alpha = group.alpha < target
                ? Mathf.MoveTowards(group.alpha, target, dt / Mathf.Max(fadeInDuration, 0.01f))
                : Mathf.Lerp(group.alpha, target, settle);
        }
    }

    private void Present(BarkLine line)
    {
        // 위로 한 칸씩 민다. 상한을 넘은 칸은 사라지기 시작한다.
        foreach (Item older in active)
        {
            older.depth++;
            if (older.depth >= maxVisible) older.removing = true;
        }

        // 사라지는 중인 칸까지 다 쓰고 있으면 가장 오래된 것을 즉시 회수한다.
        if (free.Count == 0 && active.Count > 0)
        {
            Release(active[0].entry);
            active.RemoveAt(0);
        }

        if (!free.TryPop(out CombatBarkEntry entry)) return;

        entry.Fill(line);
        entry.Rect.anchoredPosition = new Vector2(0f, enterOffset);
        entry.Group.alpha = 0f;
        entry.gameObject.SetActive(true);

        var item = new Item
        {
            entry = entry,
            depth = 0,
            duration = line.duration > 0f ? line.duration : defaultDuration,
        };

        // 가이드 대사는 한 번에, 나머지는 타자기 — 보이는 글자 수는 TMP가 리치 태그를 빼고 센다.
        var text = entry.Text;
        if (text != null && !line.guide)
        {
            text.maxVisibleCharacters = 0;
            text.ForceMeshUpdate();
            item.total = text.textInfo.characterCount;
            item.voice = voices != null ? voices.Resolve(line.speaker) : null;
        }

        active.Add(item);
        sinceLastShow = 0f;
    }

    private void TickTyping(Item item, float dt)
    {
        if (item.shown >= item.total) return;

        var text = item.entry.Text;
        item.typed += dt * charsPerSecond;
        int next = Mathf.Min(item.total, Mathf.FloorToInt(item.typed));

        for (int k = item.shown; k < next; k++)
            if (item.voice != null) item.voice.OnCharacter(k, text.textInfo.characterInfo[k].character, blipVolumeScale);

        item.shown = next;
        text.maxVisibleCharacters = next;
    }

    private float AlphaAt(int depth)
    {
        if (depthAlpha == null || depthAlpha.Length == 0) return 1f;
        return depthAlpha[Mathf.Min(depth, depthAlpha.Length - 1)];
    }

    private void Release(CombatBarkEntry entry)
    {
        entry.ResetState();
        free.Push(entry);
    }
}
