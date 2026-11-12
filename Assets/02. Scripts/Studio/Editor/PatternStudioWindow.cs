using System;
using System.Collections.Generic;
using System.Reflection;
using ChartGen;
using PatternSpace;
using SliceSpace.EditorTools;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 저작 환경 하나(docs/PatternStudio). 패턴 하나를 끝까지 만드는 <b>작업 흐름</b>이 왼쪽에 서고,
/// 여러 패턴이 같이 쓰는 <b>자원</b>이 그 아래에 선다. 오른쪽은 고른 항목의 편집 화면(<see cref="StudioPanel"/>),
/// 아래는 지금 패턴의 점검 목록(<see cref="StudioChecks"/>)이다.
///
/// <para>선택한 패턴은 모든 단계가 공유한다 — 단계를 옮겨도 패턴을 다시 고르지 않는다.</para>
/// </summary>
public class PatternStudioWindow : EditorWindow
{
    /// <summary>왼쪽 목록의 항목 — 작업 흐름의 단계 또는 자원.</summary>
    public enum Page
    {
        ClipPrep,       // 1 클립 준비
        PatternCreate,  // 2 패턴 만들기
        Action,         // 3 동작
        Cut,            // 4 절단
        Effect,         // 5 이펙트
        Chart,          // 6 채보 배치

        BeatLibrary,    // 자원: 박 라이브러리
        KeySet,         // 자원: 키 세트
        MeshSlice,      // 자원: 메시 절단(감사 포함)
        WeaponBake,     // 자원: 무기 본 굽기
    }

    private const int FlowCount = 6;
    private const float SidebarWidth = 170f;
    private const float IssueHeight = 92f;

    private static readonly string[] PageLabels =
    {
        "1  클립 준비", "2  패턴 만들기", "3  동작", "4  절단", "5  이펙트", "6  채보 배치",
        "박 라이브러리", "키 세트", "메시 절단", "무기 본 굽기",
    };

    private static readonly Type[] PageTypes =
    {
        typeof(SlashPathWindow), typeof(SlashPathWindow), typeof(PatternActionEditorWindow), typeof(ComboCutPanel),
        typeof(PatternEffectWindow), typeof(PatternChartWindow),
        typeof(BeatClipToolWindow), typeof(KeySlashToolWindow), typeof(MeshSliceBakerWindow), typeof(WeaponBoneBakeWindow),
    };

    [SerializeField] private Page page = Page.Action;
    [SerializeField] private Pattern pattern;
    [SerializeField] private List<StudioPanel> panels = new List<StudioPanel>();

    private Vector2 issueScroll;
    private List<StudioChecks.Issue> issues;
    private Pattern issuesFor;
    private Page issuesPage;

    /// <summary>
    /// 동작 단계와 이펙트 단계가 같이 보는 스크럽 시각(임팩트 기준 상대초, docs/PatternStudio C-6).
    /// 창이 하나뿐이라 정적으로 둔다 — 두 패널이 서로를 몰라도 된다.
    /// </summary>
    public static float SharedScrubTime;

    // ── 열기 ────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Pattern Studio")]
    private static void OpenMenu() => Show(null);

    /// <summary>창을 열고 그 항목을 보여 준다. 다른 툴·인스펙터에서 넘어올 때 쓴다.</summary>
    public static PatternStudioWindow Show(Page? target, Pattern focus = null)
    {
        var window = GetWindow<PatternStudioWindow>("Pattern Studio");
        window.minSize = new Vector2(900f, 560f);
        if (focus != null) window.SetPattern(focus);
        if (target.HasValue) window.Select(target.Value);
        return window;
    }

    /// <summary>그 패널을 보여 주고 돌려준다(예전 <c>GetWindow&lt;T&gt;()</c> 자리).</summary>
    public static T ShowPanel<T>(Page target) where T : StudioPanel
    {
        var window = Show(target);
        return window.PanelOf(typeof(T)) as T;
    }

    // ── 수명 ────────────────────────────────────────────────────────────────

    private void OnEnable()
    {
        panels.RemoveAll(p => p == null);
        foreach (var p in panels) p.Host = this;
        EditorApplication.update += TickPanels;
    }

    private void OnDisable()
    {
        EditorApplication.update -= TickPanels;
    }

    private void OnDestroy()
    {
        foreach (var p in panels)
            if (p != null) DestroyImmediate(p);
        panels.Clear();
    }

    private void OnFocus()
    {
        var current = CurrentPanel(create: false);
        if (current != null) Invoke(current, "OnFocus");
        issues = null; // 다른 창에서 에셋이 바뀌었을 수 있다
        StudioChecks.Invalidate();
    }

    public override void SaveChanges()
    {
        foreach (var p in panels)
            if (p != null && p.hasUnsavedChanges) p.SaveChanges();
        base.SaveChanges();
    }

    /// <summary>예전 창들의 <c>Update</c> 메시지 — 보이는 패널만 돈다(예전에도 열린 창만 돌았다).</summary>
    private void TickPanels()
    {
        var current = CurrentPanel(create: false);
        if (current != null) Invoke(current, "Update");

        bool dirty = false;
        foreach (var p in panels)
            if (p != null && p.hasUnsavedChanges) { dirty = true; saveChangesMessage = p.saveChangesMessage; }
        hasUnsavedChanges = dirty;
    }

    // ── 그리기 ──────────────────────────────────────────────────────────────

    private void OnGUI()
    {
        DrawHeader();

        float top = (EditorGUIUtility.singleLineHeight + 8f) * (nodeEditOpen && pattern != null ? 2 : 1);
        var body = new Rect(0f, top, position.width, position.height - top - IssueHeight);
        var sidebar = new Rect(body.x, body.y, SidebarWidth, body.height);
        var content = new Rect(SidebarWidth + 4f, body.y, body.width - SidebarWidth - 4f, body.height);
        var issueRect = new Rect(0f, body.yMax, position.width, IssueHeight);

        DrawSidebar(sidebar);
        DrawPanel(content);
        DrawIssues(issueRect);
    }

    private void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("패턴", GUILayout.Width(32f));
            EditorGUI.BeginChangeCheck();
            var next = (Pattern)EditorGUILayout.ObjectField(pattern, typeof(Pattern), false, GUILayout.Width(320f));
            if (EditorGUI.EndChangeCheck()) SetPattern(next);

            if (pattern != null && GUILayout.Button("선택", EditorStyles.toolbarButton, GUILayout.Width(40f)))
                EditorGUIUtility.PingObject(pattern);

            GUILayout.FlexibleSpace();
            GUILayout.Label(pattern == null ? "패턴을 고르세요"
                : pattern.HasCombo ? $"콤보 · 노드 {pattern.AllData.Count} · 적 {pattern.EngagedCount}"
                : $"{pattern.Attacker} · 노드 {pattern.AllData.Count} · 적 {pattern.EngagedCount}", EditorStyles.miniLabel);

            using (new EditorGUI.DisabledScope(pattern == null))
                nodeEditOpen = GUILayout.Toggle(nodeEditOpen, "노드 편집", EditorStyles.toolbarButton, GUILayout.Width(64f));
        }

        // 노드 키 편집(docs/PatternNodeEdit) — 모든 단계 공통이라 상단 바에 둔다.
        if (nodeEditOpen && pattern != null && PatternNodeEditing.DrawRow(pattern, UnsavedPanelReason))
        {
            issues = null;
            StudioChecks.Invalidate();
            foreach (var p in panels)
                if (p != null && p.ContextPattern == pattern) p.OnContextPatternEdited();
            GUIUtility.ExitGUI();
        }
    }

    [SerializeField] private bool nodeEditOpen;

    /// <summary>저장 안 된 변경이 있는 패널이 있으면 그 이유 — 노드 구성이 바뀌면 그 편집의 칸이 어긋난다.</summary>
    private string UnsavedPanelReason()
    {
        foreach (var p in panels)
            if (p != null && p.HasPendingEdits)
                return "열린 단계에 저장하지 않은 변경이 있습니다. 먼저 저장(Apply)하거나 되돌린 뒤 노드를 편집하세요.";
        return null;
    }

    private void DrawSidebar(Rect rect)
    {
        GUILayout.BeginArea(rect, EditorStyles.helpBox);
        GUILayout.Label("작업 흐름", EditorStyles.boldLabel);
        for (int i = 0; i < PageLabels.Length; i++)
        {
            if (i == FlowCount)
            {
                GUILayout.Space(10f);
                GUILayout.Label("자원", EditorStyles.boldLabel);
            }

            var p = (Page)i;
            int count = i < FlowCount ? StudioChecks.For(p, pattern).Count : 0;
            string label = count > 0 ? $"{PageLabels[i]}   ({count})" : PageLabels[i];

            var style = new GUIStyle(EditorStyles.toolbarButton) { alignment = TextAnchor.MiddleLeft, fixedHeight = 24f };
            if (count > 0) style.normal.textColor = new Color(1f, 0.75f, 0.3f);

            bool on = GUILayout.Toggle(page == p, label, style);
            if (on && page != p) Select(p);
        }
        GUILayout.EndArea();
    }

    private void DrawPanel(Rect rect)
    {
        var panel = CurrentPanel(create: true);
        if (panel == null) return;

        panel.position = new Rect(0f, 0f, rect.width, rect.height);
        // 예외(ExitGUI 포함)는 그대로 흘린다 — 예전 창의 OnGUI가 던졌을 때와 같은 결과다.
        GUILayout.BeginArea(rect);
        Invoke(panel, "OnGUI");
        GUILayout.EndArea();

        // 패널 안에서 패턴을 바꿨으면 창도 따라간다.
        var own = panel.ContextPattern;
        if (own != null && own != pattern)
        {
            pattern = own;
            issues = null;
        }
    }

    private void DrawIssues(Rect rect)
    {
        if (issues == null || issuesFor != pattern || issuesPage != page)
        {
            issues = page < (Page)FlowCount ? StudioChecks.For(page, pattern) : new List<StudioChecks.Issue>();
            issuesFor = pattern;
            issuesPage = page;
        }

        GUILayout.BeginArea(rect, EditorStyles.helpBox);
        GUILayout.Label(page < (Page)FlowCount ? $"점검 — {PageLabels[(int)page].Trim()}" : "점검 — 자원은 점검하지 않습니다",
                        EditorStyles.miniBoldLabel);
        issueScroll = GUILayout.BeginScrollView(issueScroll);
        if (issues.Count == 0 && page < (Page)FlowCount)
            GUILayout.Label(pattern == null ? "패턴을 고르면 비었거나 어긋난 항목이 여기 뜹니다." : "비었거나 어긋난 항목이 없습니다.", EditorStyles.miniLabel);

        foreach (var issue in issues)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(issue.Message, EditorStyles.wordWrappedMiniLabel);
                if (issue.GoTo.HasValue && GUILayout.Button("이동", GUILayout.Width(48f))) Select(issue.GoTo.Value);
            }
        }
        GUILayout.EndScrollView();

        if (GUILayout.Button("다시 점검", GUILayout.Width(80f))) { issues = null; StudioChecks.Invalidate(); }
        GUILayout.EndArea();
    }

    // ── 선택 ────────────────────────────────────────────────────────────────

    public void Select(Page target)
    {
        // 시간축이 있는 패널끼리는 같은 t를 본다(동작 ↔ 이펙트) — 떠나는 패널의 t를 다음 패널에 넘긴다.
        var leaving = CurrentPanel(create: false);
        if (leaving != null && !float.IsNaN(leaving.ScrubTime)) SharedScrubTime = leaving.ScrubTime;

        page = target;
        issues = null;

        var panel = CurrentPanel(create: true);
        if (panel is SlashPathWindow slash) slash.ShowTab(target == Page.PatternCreate);
        if (panel != null && pattern != null && panel.ContextPattern != pattern) panel.ApplyContextPattern(pattern);
        if (panel != null && !float.IsNaN(panel.ScrubTime)) panel.ScrubTime = SharedScrubTime;
        Repaint();
    }

    public void SetPattern(Pattern next)
    {
        pattern = next;
        issues = null;
        StudioChecks.Invalidate();

        var panel = CurrentPanel(create: false);
        if (panel != null && next != null && panel.ContextPattern != next) panel.ApplyContextPattern(next);
        Repaint();
    }

    public Pattern CurrentPattern => pattern;

    private StudioPanel CurrentPanel(bool create) => PanelOf(PageTypes[(int)page], create);

    private StudioPanel PanelOf(Type type, bool create = true)
    {
        foreach (var p in panels)
            if (p != null && p.GetType() == type) return p;
        if (!create) return null;

        var panel = (StudioPanel)CreateInstance(type);
        panel.hideFlags = HideFlags.DontSave;
        panel.Host = this;
        panels.Add(panel);
        if (pattern != null) panel.ApplyContextPattern(pattern);
        return panel;
    }

    // ── 메시지 전달 ─────────────────────────────────────────────────────────

    private static readonly Dictionary<(Type, string), MethodInfo> methods = new Dictionary<(Type, string), MethodInfo>();

    /// <summary>예전 <c>EditorWindow</c> 메시지(<c>OnGUI</c>·<c>Update</c>·<c>OnFocus</c>)를 같은 이름의 private 메서드로 부른다.</summary>
    private static void Invoke(StudioPanel panel, string name)
    {
        var key = (panel.GetType(), name);
        if (!methods.TryGetValue(key, out var method))
        {
            method = null;
            for (var t = panel.GetType(); t != null && method == null; t = t.BaseType)
                method = t.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                                     null, Type.EmptyTypes, null);
            methods[key] = method;
        }

        if (method == null) return;
        try
        {
            method.Invoke(panel, null);
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            // 리플렉션 껍질을 벗겨 원래 예외로 던진다 — ExitGUI(오브젝트 피커 등)는 GUI가 그 타입으로 받아야 하고,
            // 다른 예외는 콘솔에 원래 스택이 찍혀야 한다.
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
        }
    }
}
