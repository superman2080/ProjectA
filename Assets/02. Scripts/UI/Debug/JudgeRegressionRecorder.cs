#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using ChartGen;
using PatternSpace;
using ScoreSpace;
using UnityEngine;

/// <summary>
/// 판정 회귀 기록기(docs/NodeKindRefactor Step 0). <c>PatternHandler</c> 이벤트를 순서대로 한 줄씩 적고,
/// 곡이 끝나면 <c>docs/NodeKindRefactor/Regression/{채보}_{label}.txt</c>로 쓴다.
///
/// <para><b>시각은 적지 않는다</b> — 프레임마다 흔들린다. 순서와 값만 비교한다.
/// 입력은 <c>PatternHandler</c>의 스크립트 입력(<c>debugAutoScript</c>)이 넣는다.</para>
///
/// <para>시작에 난수 시드를 고정하고 목숨(<see cref="PlayerHealth"/>)을 끈다 — 놓침이 섞인 입력으로 곡이 끊기지 않게.</para>
/// </summary>
public class JudgeRegressionRecorder : MonoBehaviour
{
    [SerializeField] private string label = "run";
    [SerializeField] private int seed = 12345;

    private readonly List<string> lines = new List<string>();
    private PatternHandler handler;
    private ScoreDirector score;
    private ChartPlayer chart;
    private string chartName = "chart";
    private bool ended;

    /// <summary>기록을 켤 때 이 키에 이름(label)을 넣고 플레이한다. 비우면 기록기가 생기지 않는다.</summary>
    public const string SessionKey = "JudgeRegression.Label";

    // 씬이 뜬 직후(다른 오브젝트의 Start 전)에 붙는다 — 난수 시드가 적 배치보다 먼저 고정된다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        string name = UnityEditor.SessionState.GetString(SessionKey, "");
        if (string.IsNullOrEmpty(name)) return;

        var go = new GameObject("JudgeRegressionRecorder");
        go.AddComponent<JudgeRegressionRecorder>().label = name;
    }

    void Awake() => Random.InitState(seed);

    void Start()
    {

        foreach (var health in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None)) health.enabled = false;

        handler = FindFirstObjectByType<PatternHandler>();
        score = FindFirstObjectByType<ScoreDirector>();
        chart = FindFirstObjectByType<ChartPlayer>();

        if (handler == null)
        {
            Debug.LogError("[JudgeRegressionRecorder] PatternHandler가 없습니다.", this);
            return;
        }

        handler.DebugSetAutoScript(true);

        handler.OnPatternQueued += i => retryQueue.Enqueue(i.IsRetry);
        handler.OnAllPatternsCleared += () => retryQueue.Clear();
        handler.OnKeySlash += i => Add($"slash {i.Kind} key={Key(i.PointIndex)} {Name(i.Template)}#{i.NodePosition} last={i.IsLastNode} anim={i.Animates}");
        handler.OnComboNodeCue += i => Add($"comboCue key={Key(i.PointIndex)} {Name(i.Template)}#{i.NodePosition}");
        handler.OnNodeJudged += i => Add($"judged {Name(i.Template)}#{i.NodePosition}/{i.NodeCount} {i.Result} matched={i.KeyMatched}");
        handler.OnMashHit += i => { if (i.Scored) Add($"mash {Name(i.Template)} {i.Hits}/{i.Target}"); };
        handler.OnJudgeTargetFirstMiss += () => Add("firstMiss");
        handler.OnExchangeCue += i => Add($"exchange {Name(i.Template)}#{i.NodePosition} input={i.ByInput}");
        handler.OnPatternComplete += i =>
        {
            Add($"complete {Name(i.Template)} ok={i.AllCorrect} cancelled={i.Cancelled} retry={i.IsRetry}");
            if (retryQueue.Count > 0) retryQueue.Dequeue();
        };

        if (score != null) score.OnFinalized += r => {
            Add($"final score={r.Score}/{r.MaxScore} grade={r.Grade} P={r.PerfectCount} G={r.GoodCount} M={r.MissCount} " +
                $"notes={r.TotalNotes} maxCombo={r.MaxCombo} patterns={r.SuccessPatterns}/{r.TotalPatterns}"); Write(); };
        if (chart != null)
        {
            chart.OnSongEnded += HandleEnded;
            if (chart.ActiveChart != null) chartName = chart.ActiveChart.name;
        }
        // 마무리 실루엣이 곡을 끝내는 경로도 있다(BattleSceneBootstrap과 같은 두 신호).
        var finale = FindFirstObjectByType<FinaleSilhouetteDirector>();
        if (finale != null) finale.OnFinaleEnded += HandleEnded;
    }

    void OnDestroy() => Write();

    private void Add(string line) => lines.Add(line);

    // 곡이 끝난 순간의 채점 누적. 확정 이벤트(OnFinalized)는 어느 신호로 끝났는지에 따라 안 올 수 있어 직접 읽는다.
    private void HandleEnded()
    {
        if (ended) return;
        ended = true;
        if (score != null) Add($"end score={score.Score} maxCombo={score.MaxCombo} combo={score.Combo}");
        Write();
    }

    // 재시도·잔여 삽입 패턴은 후보 중 난수로 고른다(ChartPlayer) — 다른 코드가 프레임마다 난수를 써서 시드로 못 고정한다.
    // 판정 대상이 그런 패턴이면 이름·키를 가리고 노드 수만 남긴다(후보는 노드 수가 같다).
    // 밀림 짝 번호도 같은 이유로 적지 않는다.
    private readonly Queue<bool> retryQueue = new Queue<bool>();
    private bool TargetIsRetry => retryQueue.Count > 0 && retryQueue.Peek();

    private string Name(Pattern p)
    {
        if (p == null) return "-";
        return TargetIsRetry ? $"retry({p.AllData.Count})" : p.name;
    }

    private string Key(int key) => TargetIsRetry ? "*" : key.ToString();

    /// <summary>지금까지의 기록을 파일로 덮어쓴다. 곡 끝 · 채점 확정 · 오브젝트 파괴 때(구독 순서와 무관하게 마지막 것이 남는다).</summary>
    public void Write()
    {
        if (lines.Count == 0) return;

        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "NodeKindRefactor", "Regression"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"{chartName}_{label}.txt");
        File.WriteAllLines(path, lines);
        Debug.Log($"[JudgeRegressionRecorder] {lines.Count}줄 → {path}", this);
    }
}
#endif
