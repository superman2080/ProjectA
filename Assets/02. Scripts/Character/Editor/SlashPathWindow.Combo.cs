using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Slash Path Tool의 '콤보' 탭(docs/ComboPattern) — 분석 결과에서 콤보 동작(연속 클립 묶음 · 다단 클립)을 찾고,
/// 이어 재생으로 검토한 뒤, 골라서 콤보 패턴(<c>Templates/Combos/</c>)을 만들거나 갱신한다.
/// </summary>
public partial class SlashPathWindow
{
    private List<ComboFinder.Candidate> combos;
    private int comboSelected = -1;
    private Vector2 comboScroll;
    private float comboTime;
    private bool comboPlaying;
    private double comboLastTick = -1d;

    private ComboFinder.Candidate SelectedCombo =>
        combos != null && comboSelected >= 0 && comboSelected < combos.Count ? combos[comboSelected] : null;

    // ─────────────────────────── 그리기 ───────────────────────────

    private void DrawCombo()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            ComboFinder.PoseJoinLimit = EditorGUILayout.Slider(
                new GUIContent("포즈 이음 한계 (°)", "이름이 같은 묶음이라도 다음 조각의 시작 포즈가 앞 클립의 칼질 직후 어디와도 이 각도(주요 본 회전 평균) 안에 안 들어오면 거기서 끊는다. 콤보 조각은 끝에 제자리 복귀 꼬리가 있어 끝 포즈끼리는 비교하지 않는다."),
                ComboFinder.PoseJoinLimit, 1f, 60f);

            using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(folder) || SlashPathAnalyzer.PlayerPrefab == null))
                if (GUILayout.Button(new GUIContent("콤보 찾기", "'클립' 탭의 분석 결과를 쓴다(없으면 먼저 분석한다)."), GUILayout.Width(90f)))
                {
                    FindCombos();
                    GUIUtility.ExitGUI();
                }
        }

        if (combos == null)
        {
            EditorGUILayout.HelpBox("'콤보 찾기'를 누르세요. 연속 클립 묶음(이름 후보 + 포즈 이음 확인)과 다단 클립(한 클립 안 칼질 여럿)을 찾습니다. " +
                                    "만든 패턴은 Templates/Combos/에 생기고, 그 패턴의 노드를 정타로 치면 키 베기 대신 콤보 구간이 나갑니다.", MessageType.Info);
            return;
        }
        if (combos.Count == 0)
        {
            EditorGUILayout.HelpBox("콤보 후보가 없습니다.", MessageType.None);
            return;
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("", GUILayout.Width(18f));
            GUILayout.Label("콤보", GUILayout.Width(190f));
            GUILayout.Label("종류", GUILayout.Width(44f));
            GUILayout.Label("키", GUILayout.Width(110f));
            GUILayout.Label("노드", GUILayout.Width(34f));
            GUILayout.Label("이음(최대)", GUILayout.Width(66f));
            GUILayout.Label("경고", GUILayout.ExpandWidth(true));
            GUILayout.Label("기존 패턴", GUILayout.Width(150f));
        }

        comboScroll = EditorGUILayout.BeginScrollView(comboScroll, GUILayout.ExpandHeight(true));
        for (int i = 0; i < combos.Count; i++) DrawComboRow(i);
        EditorGUILayout.EndScrollView();

        DrawComboPreview();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("모두 체크", GUILayout.Width(80f))) foreach (var c in combos) c.Checked = true;
            if (GUILayout.Button("체크 해제", GUILayout.Width(80f))) foreach (var c in combos) c.Checked = false;

            int count = combos.Count(c => c.Checked);
            using (new EditorGUI.DisabledScope(count == 0))
                if (GUILayout.Button($"체크한 {count}개 패턴 생성/갱신", GUILayout.Height(24f)))
                {
                    CreateCheckedCombos();
                    GUIUtility.ExitGUI();
                }
        }

        if (log.Count > 0)
        {
            logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.Height(90f));
            EditorGUILayout.TextArea(string.Join("\n", log), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
        }
    }

    private void DrawComboRow(int index)
    {
        var c = combos[index];
        var style = index == comboSelected ? EditorStyles.helpBox : GUIStyle.none;
        using (new EditorGUILayout.HorizontalScope(style))
        {
            c.Checked = EditorGUILayout.Toggle(c.Checked, GUILayout.Width(18f));

            string label = c.Kind == ComboFinder.Kind.Series ? $"{c.Name} ({c.Clips.Count}클립)" : c.Name;
            if (GUILayout.Button(new GUIContent(label, string.Join("\n", c.Clips.Select(x => x.name))), EditorStyles.label, GUILayout.Width(190f)))
            {
                comboSelected = index;
                comboTime = 0f;
                comboPlaying = false;
            }

            GUILayout.Label(c.Kind == ComboFinder.Kind.Series ? "묶음" : "다단", GUILayout.Width(44f));
            GUILayout.Label(c.KeysText, EditorStyles.boldLabel, GUILayout.Width(110f));
            GUILayout.Label(c.Nodes.Count.ToString(), GUILayout.Width(34f));
            GUILayout.Label(c.Kind == ComboFinder.Kind.Series ? $"{c.MaxJoin:0.0}°" : "-", GUILayout.Width(66f));
            GUILayout.Label(string.Join(" · ", c.Warnings), EditorStyles.wordWrappedMiniLabel, GUILayout.ExpandWidth(true));

            if (c.Existing != null)
            {
                if (GUILayout.Button(new GUIContent("있음 → " + c.Existing.name, "다시 생성하면 새로 만들지 않고 이 패턴의 노드 키·콤보 변주만 갱신한다."),
                        EditorStyles.miniButton, GUILayout.Width(150f)))
                    EditorGUIUtility.PingObject(c.Existing);
            }
            else GUILayout.Label("새로 만듦", EditorStyles.miniLabel, GUILayout.Width(150f));
        }
    }

    /// <summary>콤보를 처음부터 끝까지 이어 재생한다 — 노드 구간을 차례로 붙인 하나의 시간축. 이음이 튀는지 눈으로 본다.</summary>
    private void DrawComboPreview()
    {
        var c = SelectedCombo;
        if (c == null) return;

        float total = ComboTotal(c);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            int node = NodeAt(c, comboTime, out float local);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"이어 재생 — {c.Name} · 노드 {node + 1}/{c.Nodes.Count} (키 {c.Nodes[node].Key}) · {c.Nodes[node].Clip.name}",
                                           EditorStyles.boldLabel);
                if (GUILayout.Button("닫기", GUILayout.Width(50f))) { comboSelected = -1; return; }
            }

            actors[0] = new ClipMarkPreview.Actor
            {
                Prefab = SlashPathAnalyzer.PlayerPrefab, Clip = c.Nodes[node].Clip, Time = local,
                Position = Vector3.zero, Rotation = Quaternion.identity
            };
            if (preview.DrawView(260f, actors, "플레이어 프리팹을 지정하세요.")) Repaint();

            using (new EditorGUILayout.HorizontalScope())
            {
                comboPlaying = GUILayout.Toggle(comboPlaying, comboPlaying ? "Pause" : "Play", "Button", GUILayout.Width(50f));
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{comboTime:0.000}s / {total:0.000}s", GUILayout.Width(130f));
            }

            Rect rect = GUILayoutUtility.GetRect(10f, 20f, GUILayout.ExpandWidth(true));
            float acc = 0f;
            foreach (var n in c.Nodes)
            {
                // 노드 경계(회색)와 임팩트(하늘색).
                Marker(rect, acc, total, new Color(0.6f, 0.6f, 0.6f));
                Marker(rect, acc + (n.Impact - n.Start), total, new Color(0.3f, 0.9f, 1f));
                acc += n.End - n.Start;
            }

            float next = GUI.HorizontalSlider(rect, comboTime, 0f, total);
            if (!Mathf.Approximately(next, comboTime)) { comboTime = next; comboPlaying = false; }
            EditorGUILayout.LabelField("회색 = 노드 경계 · 하늘색 = 노드 임팩트. 경계에서 몸이 튀면 이음이 안 맞는 것이다.", EditorStyles.miniLabel);
        }
    }

    private static void Marker(Rect rect, float time, float length, Color color)
    {
        if (length <= 0f) return;
        float x = Mathf.Lerp(rect.x + 4f, rect.xMax - 4f, Mathf.Clamp01(time / length));
        EditorGUI.DrawRect(new Rect(x - 1f, rect.y, 2f, rect.height), color);
    }

    private static float ComboTotal(ComboFinder.Candidate c) => c.Nodes.Sum(n => Mathf.Max(n.End - n.Start, 0f));

    /// <summary>이어 붙인 시간축의 <paramref name="t"/>가 어느 노드의 몇 초(클립 절대 초)인가.</summary>
    private static int NodeAt(ComboFinder.Candidate c, float t, out float clipTime)
    {
        float acc = 0f;
        for (int i = 0; i < c.Nodes.Count; i++)
        {
            float span = Mathf.Max(c.Nodes[i].End - c.Nodes[i].Start, 0f);
            if (t <= acc + span || i == c.Nodes.Count - 1)
            {
                clipTime = Mathf.Min(c.Nodes[i].Start + (t - acc), c.Nodes[i].End);
                return i;
            }
            acc += span;
        }
        clipTime = 0f;
        return 0;
    }

    private void TickComboPreview()
    {
        double now = EditorApplication.timeSinceStartup;
        float dt = comboLastTick < 0d ? 0f : (float)(now - comboLastTick);
        comboLastTick = now;

        var c = SelectedCombo;
        if (c == null || !comboPlaying) return;

        float total = ComboTotal(c);
        comboTime += dt;
        if (comboTime > total) comboTime = 0f;
        Repaint();
    }

    // ─────────────────────────── 동작 ───────────────────────────

    private void FindCombos()
    {
        if (rows.Count == 0) RunAnalysis();

        log.Clear();
        combos = ComboFinder.Find(rows.Select(r => r.Report).ToList());
        comboSelected = -1;

        int series = combos.Count(c => c.Kind == ComboFinder.Kind.Series);
        int existing = combos.Count(c => c.Existing != null);
        log.Add($"콤보 후보 {combos.Count}개 — 묶음 {series} · 다단 {combos.Count - series} · 이미 패턴 있음 {existing}.");
    }

    /// <summary>
    /// 체크한 콤보를 패턴으로 만든다/갱신한다. 그 전에 쓰인 클립 중 제자리 재생이 아닌 것(루트 이동 구워짐 · 루프 켜짐)이 있으면
    /// 한 번에 맞출지 묻는다 — 콤보 노드는 키 베기와 같은 경로로 재생되므로 골격이 앞으로 나가면 게임에서도 나간다.
    /// </summary>
    private void CreateCheckedCombos()
    {
        var chosen = combos.Where(c => c.Checked).ToList();
        var clips = new HashSet<AnimationClip>(chosen.SelectMany(c => c.Nodes.Select(n => n.Clip)));
        var notInPlace = rows.Where(r => clips.Contains(r.Report.Clip) && r.Report.NeedsInPlace).ToList();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Combo Patterns");
        log.Clear();

        if (notInPlace.Count > 0)
        {
            string names = string.Join("\n", notInPlace.Take(15).Select(r => "  " + r.Report.Clip.name + " (" + r.Report.WarningsText + ")"));
            int choice = EditorUtility.DisplayDialogComplex("콤보 패턴 생성",
                $"제자리 재생이 아닌 클립 {notInPlace.Count}개가 콤보에 쓰입니다. 그대로 두면 게임에서 골격이 앞으로 나갑니다.\n\n{names}",
                "맞추고 생성", "취소", "그대로 생성");
            if (choice == 1) return;
            if (choice == 0)
            {
                foreach (var row in notInPlace)
                {
                    if (!SlashPathAnalyzer.MakeInPlace(row.Report.Clip, row.Report.RootDrifts, row.Report.LoopDiffers)) continue;
                    log.Add($"{row.Report.Clip.name}: 제자리 재생 설정");
                    row.Report = SlashPathAnalyzer.Analyze(row.Report.Clip, bakeIfMissing: false);
                }
            }
        }

        foreach (var c in chosen) log.Add(ComboFinder.CreateOrUpdate(c));
        Debug.Log("[SlashPathTool] 콤보 패턴\n" + string.Join("\n", log));
    }
}
