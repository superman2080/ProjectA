using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <c>Pattern Studio › 1 클립 준비</c> — 폴더의 모든 클립에서 칼이 어느 방향(키패드 1~9)으로 지나가는지와 임팩트 시각을 뽑고,
/// 라벨(후보 분류)을 달고, 골라서 마크에 적용한다(docs/SlashPathAnalyzer).
///
/// <para><b>검증은 눈이 한다</b> — 행마다 칼끝 경로 썸네일(플레이어 등 뒤에서 본 화면)과, 고른 행의 임팩트 프레임 프리뷰를
/// 보여 준다. 클립 이름의 방향 표기와 기존 마크는 정답이 아니라 참고값이다.</para>
/// </summary>
public partial class SlashPathWindow : StudioPanel
{
    private const string FolderKey = "SlashPathWindow.Folder";
    private const string DefaultFolder = "Assets/05. Animations/Actions/Attack";
    private const float ThumbSize = 72f;
    private const float PreviewHeight = 260f;

    private sealed class Row
    {
        public SlashPathAnalyzer.Report Report;
        public bool Checked;
        public string Marks;
        public float MarkImpact;
        /// <summary>FBX 클립 대신 그 복제본을 보여 주는 행이면 사연 한 줄(지금 복제했다 / 이미 있었다 + 원본 경로).</summary>
        public string CopiedFrom;
    }

    private string folder;
    private bool autoBake = true;
    private bool hideExisting = true;
    private bool showSettings;
    private readonly List<Row> rows = new List<Row>();
    private int selected = -1;
    private Vector2 scroll, logScroll;
    private readonly List<string> log = new List<string>();

    private readonly ClipMarkPreview preview = new ClipMarkPreview();
    private readonly ClipMarkPreview.Actor[] actors = new ClipMarkPreview.Actor[1];

    /// <summary>Pattern Studio가 단계에 맞춰 탭을 고른다 — 1 클립 준비 = 클립, 2 패턴 만들기 = 콤보.</summary>
    public void ShowTab(bool combo)
    {
        int next = combo ? ComboTab : 0;
        if (next != tab) { tab = next; preview.Playing = false; comboPlaying = false; }
    }

    private void OnEnable()
    {
        folder = EditorPrefs.GetString(FolderKey, DefaultFolder);
        EditorApplication.update += TickPreview;
    }

    private void OnDisable()
    {
        EditorApplication.update -= TickPreview;
        preview.Dispose();
    }

    private void TickPreview()
    {
        if (tab == ComboTab) { TickComboPreview(); return; }
        var clip = SelectedClip;
        if (clip != null && preview.Tick(1f, 0f, clip.length)) Repaint();
    }

    private AnimationClip SelectedClip => selected >= 0 && selected < rows.Count ? rows[selected].Report.Clip : null;

    // ─────────────────────────── 그리기 ───────────────────────────

    private const int ComboTab = 1;
    private static readonly string[] TabLabels = { "클립", "콤보" };
    private int tab;

    private void OnGUI()
    {
        DrawHeader();

        int next = GUILayout.Toolbar(tab, TabLabels);
        if (next != tab) { tab = next; preview.Playing = false; comboPlaying = false; }

        if (tab == ComboTab)
        {
            DrawCombo();
            return;
        }
        DrawTable();
        DrawPreview();
        DrawFooter();
    }

    private void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            folder = EditorGUILayout.TextField("폴더", folder);
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(FolderKey, folder);

            if (GUILayout.Button("선택한 폴더", GUILayout.Width(80f)))
            {
                string path = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
                if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path)) { folder = path; EditorPrefs.SetString(FolderKey, folder); }
            }
        }

        SlashPathAnalyzer.PlayerPrefab = (GameObject)EditorGUILayout.ObjectField(
            new GUIContent("플레이어 프리팹", "add_weapon_r · pelvis가 있는 리그. 궤적을 이 리그로 샘플링한다."),
            SlashPathAnalyzer.PlayerPrefab, typeof(GameObject), false);
        SlashPathAnalyzer.ReferenceClip = (AnimationClip)EditorGUILayout.ObjectField(
            new GUIContent("참조 클립", "① 무기 본 굽기의 그립 기준 — 칼이 손에 쥐어진 정상 클립이어야 한다(Weapon Bone Bake와 같은 조건).\n② 제자리 재생 기준 — 수평 이동(XZ Bake Into Pose · Based Upon)과 Loop Time을 이 클립 값으로 맞춘다."),
            SlashPathAnalyzer.ReferenceClip, typeof(AnimationClip), false);
        using (new EditorGUILayout.HorizontalScope())
        {
            SlashPathAnalyzer.CopyFolder = EditorGUILayout.TextField(
                new GUIContent("FBX 클립 복제 폴더", "FBX 안의 클립은 읽기 전용이라 굽기·마크 저장이 안 된다 — 여기에 .anim으로 복제해 쓴다."),
                SlashPathAnalyzer.CopyFolder);
            if (GUILayout.Button("선택한 폴더", GUILayout.Width(80f)))
            {
                string path = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
                if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path)) SlashPathAnalyzer.CopyFolder = path;
            }
        }
        hideExisting = EditorGUILayout.Toggle(new GUIContent("이미 복제된 FBX 클립 제외",
            "켜면: FBX 클립의 복제본(.anim)이 프로젝트에 이미 있으면 표에서 뺀다.\n끄면: 그 자리에 기존 복제본을 '이미 있음'으로 보여 준다. 어느 쪽이든 다시 복제하지 않는다."), hideExisting);
        autoBake = EditorGUILayout.Toggle(new GUIContent("무기 본 자동 굽기", "커브가 없는 클립을 분석 전에 굽는다(확인 창 한 번)."), autoBake);

        showSettings = EditorGUILayout.Foldout(showSettings, "판정 노브 (공용 — Key Slash Tool · Beat Clip Tool의 자동 임팩트도 쓴다)", true);
        if (showSettings)
        {
            var s = SlashPathAnalyzer.Settings;
            EditorGUI.BeginChangeCheck();
            s.SwingThreshold = EditorGUILayout.Slider(new GUIContent("스윙 문턱 (최대 속도 비율)"), s.SwingThreshold, 0.1f, 0.9f);
            s.MinSwingDuration = EditorGUILayout.FloatField(new GUIContent("최소 스윙 길이 (초)"), s.MinSwingDuration);
            s.MinTipSpeed = EditorGUILayout.FloatField(new GUIContent("최소 칼끝 속도 (m/s)", "클립 최대 속도가 이 미만이면 스윙 없음."), s.MinTipSpeed);
            s.StrikeReach = EditorGUILayout.FloatField(new GUIContent("칼질 전방 거리 (m)", "임팩트 순간 칼끝이 골반에서 이만큼 앞에 있어야 칼질이다(적은 정면에 선다)."), s.StrikeReach);
            s.StrikeRadius = EditorGUILayout.FloatField(new GUIContent("칼질 중심 반경 (m)", "임팩트 순간 칼끝이 몸 중심선에서 이 거리 안이어야 칼질이다."), s.StrikeRadius);
            s.StrikeMinRatio = EditorGUILayout.Slider(new GUIContent("칼질 최소 속도 비율", "최고 속도가 클립 최대의 이 비율 미만이면 잔동작으로 본다."), s.StrikeMinRatio, 0f, 1f);
            s.MainSwingRatio = EditorGUILayout.Slider(new GUIContent("속도 규칙 비율 (폴백)", "적 자리를 지나는 칼질이 하나도 없을 때만 — 최고 속도가 클립 최대의 이 비율 이상인 스윙을 칼질로 본다."), s.MainSwingRatio, 0f, 1f);
            s.TeleportRatio = EditorGUILayout.FloatField(new GUIContent("순간이동 배수", "한 샘플 구간 속도가 양옆 구간의 이 배수를 넘으면 커브 불연속(루프 경계 등)으로 보고 무시한다. 0 = 거르지 않음."), s.TeleportRatio);
            s.StabRatio = EditorGUILayout.Slider(new GUIContent("찌르기 비율", "평면 이동 < 이 비율 × 전방 이동이면 5."), s.StabRatio, 0.1f, 2f);
            s.CenterHeight = EditorGUILayout.FloatField(new GUIContent("중심 높이 (골반 기준 m)", "칼끝이 이 점을 지나는 순간이 임팩트."), s.CenterHeight);
            s.SlowImpactRatio = EditorGUILayout.Slider(new GUIContent("느린 임팩트 경고 비율"), s.SlowImpactRatio, 0f, 1f);
            s.BoundaryMargin = EditorGUILayout.Slider(new GUIContent("경계 방향 경고 (°)"), s.BoundaryMargin, 0f, 22.5f);
            if (EditorGUI.EndChangeCheck()) SlashPathAnalyzer.Settings = s;
            if (GUILayout.Button("기본값", GUILayout.Width(60f))) SlashPathAnalyzer.Settings = SlashPath.Settings.Default;
        }

        using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(folder) || SlashPathAnalyzer.PlayerPrefab == null))
            if (GUILayout.Button("분석 (라벨 갱신)", GUILayout.Height(26f))) { RunAnalysis(); GUIUtility.ExitGUI(); }
    }

    private void DrawTable()
    {
        if (rows.Count == 0)
        {
            EditorGUILayout.HelpBox("폴더를 고르고 '분석'을 누르세요. 썸네일은 플레이어 등 뒤에서 본 칼끝 경로입니다 — " +
                                    "하늘색 = 마지막 칼질(판정 임팩트), 노랑 = 앞선 칼질, 옅은 빨강 = 칼질로 안 본 동작(준비·회수), 흰 X = 임팩트, 초록 점 = 시작.", MessageType.Info);
            return;
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("", GUILayout.Width(18f));
            GUILayout.Label("클립", GUILayout.Width(170f));
            GUILayout.Label("굽기", GUILayout.Width(56f));
            GUILayout.Label("키", GUILayout.Width(70f));
            GUILayout.Label("Impact / 추가", GUILayout.Width(120f));
            GUILayout.Label("경고", GUILayout.Width(150f));
            GUILayout.Label("현재 마크 (참고)", GUILayout.ExpandWidth(true));
            GUILayout.Label("경로", GUILayout.Width(ThumbSize));
        }

        scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
        for (int i = 0; i < rows.Count; i++) DrawRow(i);
        EditorGUILayout.EndScrollView();
    }

    private void DrawRow(int index)
    {
        var row = rows[index];
        var r = row.Report;
        var res = r.Result;

        var style = index == selected ? EditorStyles.helpBox : GUIStyle.none;
        using (new EditorGUILayout.HorizontalScope(style, GUILayout.Height(ThumbSize)))
        {
            using (new EditorGUI.DisabledScope(!r.Ok || !res.HasSwing))
                row.Checked = EditorGUILayout.Toggle(row.Checked, GUILayout.Width(18f));

            if (GUILayout.Button(r.Clip.name, EditorStyles.label, GUILayout.Width(170f)))
            {
                selected = index;
                preview.Playing = false;
                preview.Scrub = res.HasSwing ? res.Impact : 0f;
                EditorGUIUtility.PingObject(r.Clip);
            }

            if (!SlashPathAnalyzer.IsAnimAsset(r.Clip))
            {
                if (GUILayout.Button(new GUIContent("복제", "FBX 안의 클립 — 복제 폴더에 .anim으로 복제하고 다시 분석한다."), GUILayout.Width(56f)))
                {
                    CopyRows(new[] { index });
                    GUIUtility.ExitGUI();
                }
            }
            else
            {
                GUILayout.Label(r.Bake switch
                {
                    SlashPathAnalyzer.BakeState.BakedNow => "지금 구움",
                    SlashPathAnalyzer.BakeState.Baked => "구움",
                    _ => "없음",
                }, GUILayout.Width(56f));
            }

            GUILayout.Label(r.KeysText, EditorStyles.boldLabel, GUILayout.Width(70f));

            string times = res.HasSwing ? res.Impact.ToString("0.000") : "-";
            if (res.Extras.Length > 0) times += "\n+ " + string.Join(", ", res.Extras.Select(t => t.ToString("0.000")));
            GUILayout.Label(times, EditorStyles.wordWrappedMiniLabel, GUILayout.Width(120f));

            GUILayout.Label(r.WarningsText, EditorStyles.wordWrappedMiniLabel, GUILayout.Width(150f));

            string marks = row.CopiedFrom != null ? $"{row.CopiedFrom}\n{row.Marks}" : row.Marks;
            if (row.MarkImpact > 0f && res.HasSwing) marks += $"\n차이 {res.Impact - row.MarkImpact:+0.000;-0.000;0.000}s";
            GUILayout.Label(marks, EditorStyles.wordWrappedMiniLabel, GUILayout.ExpandWidth(true));

            Rect thumb = GUILayoutUtility.GetRect(ThumbSize, ThumbSize, GUILayout.Width(ThumbSize), GUILayout.Height(ThumbSize));
            if (Event.current.type == EventType.Repaint) DrawThumbnail(thumb, r);
        }
    }

    /// <summary>
    /// 칼끝 경로를 화면 평면(x 오른쪽, y 위)에 그린다. 몸 중심(골반 + 중심 높이)이 가운데 십자다.
    /// 키가 맞는지 1초에 보이게 하려는 그림이다 — 축척은 클립마다 가장 먼 점에 맞춘다.
    /// </summary>
    private static void DrawThumbnail(Rect rect, SlashPathAnalyzer.Report r)
    {
        EditorGUI.DrawRect(rect, new Color(0.12f, 0.12f, 0.12f));
        var path = r.Path;
        if (path == null || path.Length < 2) return;

        float extent = 0.05f;
        foreach (var p in path) extent = Mathf.Max(extent, Mathf.Abs(p.x), Mathf.Abs(p.y));
        float scale = (rect.width * 0.5f - 5f) / extent;
        Vector3 ToGui(Vector3 p) => new Vector3(rect.center.x + p.x * scale, rect.center.y - p.y * scale, 0f);

        Handles.color = new Color(1f, 1f, 1f, 0.15f);
        Handles.DrawLine(new Vector3(rect.x, rect.center.y), new Vector3(rect.xMax, rect.center.y));
        Handles.DrawLine(new Vector3(rect.center.x, rect.y), new Vector3(rect.center.x, rect.yMax));

        Handles.color = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        Handles.DrawAAPolyLine(1.5f, path.Select(ToGui).ToArray());

        // 칼질로 안 본 스윙(준비·회수) — 옅은 빨강.
        Handles.color = new Color(1f, 0.35f, 0.35f, 0.55f);
        foreach (var s in r.Result.Dropped)
        {
            var seg = new Vector3[s.EndIndex - s.StartIndex + 1];
            for (int i = 0; i < seg.Length; i++) seg[i] = ToGui(path[s.StartIndex + i]);
            Handles.DrawAAPolyLine(2f, seg);
        }

        var swings = r.Result.Swings;
        for (int k = 0; k < swings.Length; k++)
        {
            var s = swings[k];
            bool last = k == swings.Length - 1;
            Handles.color = last ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.85f, 0.2f);

            var seg = new Vector3[s.EndIndex - s.StartIndex + 1];
            for (int i = 0; i < seg.Length; i++) seg[i] = ToGui(path[s.StartIndex + i]);
            Handles.DrawAAPolyLine(last ? 3.5f : 2.5f, seg);

            if (!last) continue;

            Vector3 head = seg[seg.Length - 1];
            Vector3 dir = head - seg[Mathf.Max(seg.Length - 4, 0)];
            if (dir.sqrMagnitude > 1e-4f)
            {
                dir.Normalize();
                Vector3 side = new Vector3(-dir.y, dir.x, 0f);
                Handles.DrawAAPolyLine(3f, head - dir * 7f + side * 4f, head, head - dir * 7f - side * 4f);
            }
            EditorGUI.DrawRect(new Rect(seg[0].x - 2f, seg[0].y - 2f, 4f, 4f), new Color(0.3f, 0.9f, 0.4f));

            int imp = NearestIndex(r.Times, s.Impact);
            Vector3 c = ToGui(path[imp]);
            Handles.color = Color.white;
            Handles.DrawAAPolyLine(2f, c + new Vector3(-4f, -4f), c + new Vector3(4f, 4f));
            Handles.DrawAAPolyLine(2f, c + new Vector3(-4f, 4f), c + new Vector3(4f, -4f));
        }
    }

    private static int NearestIndex(float[] times, float t)
    {
        int best = 0;
        for (int i = 1; i < times.Length; i++)
            if (Mathf.Abs(times[i] - t) < Mathf.Abs(times[best] - t)) best = i;
        return best;
    }

    private void DrawPreview()
    {
        var clip = SelectedClip;
        if (clip == null) return;
        var res = rows[selected].Report.Result;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"임팩트 보기 — {clip.name} (키 {rows[selected].Report.KeysText})", EditorStyles.boldLabel);
                if (GUILayout.Button("임팩트로", GUILayout.Width(70f))) { preview.Playing = false; preview.Scrub = res.Impact; }
                if (GUILayout.Button("닫기", GUILayout.Width(50f))) { selected = -1; return; }
            }

            actors[0] = new ClipMarkPreview.Actor
            {
                Prefab = SlashPathAnalyzer.PlayerPrefab, Clip = clip, Time = preview.Scrub,
                Position = Vector3.zero, Rotation = Quaternion.identity
            };
            if (preview.DrawView(PreviewHeight, actors, "플레이어 프리팹을 지정하세요.")) Repaint();
            float last = res.HasSwing ? res.Swings[res.Swings.Length - 1].EndTime : clip.length;
            float first = res.HasSwing ? res.Swings[0].StartTime : 0f;
            preview.DrawScrubber(clip, first, res.Impact, last, res.Extras);
            EditorGUILayout.LabelField("초록 = 첫 칼질 시작 · 하늘색 = 임팩트 · 노랑 = 추가 임팩트 · 빨강 = 마지막 칼질 끝. 마우스 드래그로 시점 회전.", EditorStyles.miniLabel);
        }
    }

    private void DrawFooter()
    {
        if (rows.Count == 0) return;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("스윙 있는 행 모두 체크", GUILayout.Width(150f)))
                foreach (var row in rows) row.Checked = row.Report.Ok && row.Report.Result.HasSwing;
            if (GUILayout.Button("체크 해제", GUILayout.Width(80f)))
                foreach (var row in rows) row.Checked = false;

            var fbxRows = Enumerable.Range(0, rows.Count).Where(i => !SlashPathAnalyzer.IsAnimAsset(rows[i].Report.Clip)).ToArray();
            using (new EditorGUI.DisabledScope(fbxRows.Length == 0))
                if (GUILayout.Button($"FBX 클립 전부 복제 ({fbxRows.Length})", GUILayout.Width(150f))) { CopyRows(fbxRows); GUIUtility.ExitGUI(); }

            var notInPlace = Enumerable.Range(0, rows.Count)
                .Where(i => rows[i].Report.NeedsInPlace && SlashPathAnalyzer.IsAnimAsset(rows[i].Report.Clip)).ToArray();
            using (new EditorGUI.DisabledScope(notInPlace.Length == 0))
                if (GUILayout.Button(new GUIContent($"제자리 재생으로 맞추기 ({notInPlace.Length})",
                        "'루트 이동 구워짐'(골반이 실제로 0.5m 넘게 이동) 클립의 수평 이동(XZ) 설정과 '루프 켜짐' 클립의 Loop Time을 참조 클립 값으로 맞춘다. 회전·높이 설정은 안 건드린다."), GUILayout.Width(180f)))
                { MakeRowsInPlace(notInPlace); GUIUtility.ExitGUI(); }

            int count = rows.Count(r => r.Checked);
            using (new EditorGUI.DisabledScope(count == 0))
                if (GUILayout.Button($"체크한 {count}개 적용 (라이브러리 · KeySlashSet 마크)", GUILayout.Height(24f))) { ApplyChecked(); GUIUtility.ExitGUI(); }
        }

        if (log.Count == 0) return;
        logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.Height(90f));
        EditorGUILayout.TextArea(string.Join("\n", log), EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndScrollView();
    }

    // ─────────────────────────── 동작 ───────────────────────────

    private void RunAnalysis()
    {
        var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.Contains("/_Backup/"))
            .Distinct()
            .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
            .Where(c => c != null && !c.name.StartsWith("__preview__"))
            .OrderBy(c => c.name)
            .ToList();

        // FBX 클립의 복제본이 이미 있으면 FBX 행을 빼거나(제외) 그 복제본으로 바꾼다(표시). 같은 클립이 표에 두 번,
        // 프로젝트에 두 벌 생기는 것을 여기서 끊는다 — 복제 버튼은 복제본이 없는 FBX 클립에만 남는다.
        var index = SlashPathAnalyzer.CopyIndex.Build();
        var inList = new HashSet<AnimationClip>(clips.Where(SlashPathAnalyzer.IsAnimAsset));
        var targets = new List<(AnimationClip clip, string note)>();
        int skipped = 0;
        foreach (var clip in clips)
        {
            if (SlashPathAnalyzer.IsAnimAsset(clip)) { targets.Add((clip, null)); continue; }

            var existing = index.Find(clip, out bool byNameOnly);
            if (existing == null) { targets.Add((clip, null)); continue; }
            if (hideExisting || inList.Contains(existing)) { skipped++; continue; }

            inList.Add(existing);
            string from = AssetDatabase.GetAssetPath(clip) + " / " + clip.name;
            targets.Add((existing, $"이미 있음{(byNameOnly ? "(이름 일치)" : string.Empty)} ← {from}"));
        }

        bool bake = autoBake && SlashPathAnalyzer.ConfirmBake(targets.Select(t => t.clip).ToList());

        rows.Clear();
        log.Clear();
        selected = -1;
        try
        {
            for (int i = 0; i < targets.Count; i++)
            {
                var (clip, note) = targets[i];
                EditorUtility.DisplayProgressBar("Slash Path Tool", clip.name, (float)i / targets.Count);

                var report = SlashPathAnalyzer.Analyze(clip, bake);
                SlashPathAnalyzer.WriteLabels(report);

                string marks = SlashPathAnalyzer.CurrentMarks(clip, out float markImpact);
                rows.Add(new Row { Report = report, Marks = marks, MarkImpact = markImpact, CopiedFrom = note });
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        int swings = rows.Count(r => r.Report.Ok && r.Report.Result.HasSwing);
        int errors = rows.Count(r => !r.Report.Ok);
        log.Add($"분석 {rows.Count}개 — 스윙 있음 {swings} · 오류 {errors}. 라벨 갱신(Project 창 'l:SlashKey1' 등으로 검색).");
        if (skipped > 0) log.Add($"이미 복제본이 있는 FBX 클립 {skipped}개는 표에서 뺐습니다('이미 복제된 FBX 클립 제외'를 끄면 복제본으로 보여 줍니다).");
    }

    /// <summary>
    /// FBX 클립 행을 .anim으로 복제하고 그 복제본으로 행을 바꿔 다시 분석한다(굽기 확인 창은 한 번).
    /// 복제본이 이미 있으면(분석 뒤에 다른 곳에서 만들어졌어도) 새로 만들지 않고 그것을 쓴다 — 색인을 지금 다시 만든다.
    /// </summary>
    private void CopyRows(IReadOnlyList<int> indices)
    {
        log.Clear();
        var index = SlashPathAnalyzer.CopyIndex.Build();
        var shown = new HashSet<AnimationClip>(rows.Select(r => r.Report.Clip).Where(SlashPathAnalyzer.IsAnimAsset));
        var copies = new Dictionary<int, AnimationClip>();
        var duplicates = new List<int>();
        foreach (int i in indices)
        {
            var source = rows[i].Report.Clip;
            if (SlashPathAnalyzer.IsAnimAsset(source)) continue;
            var copy = SlashPathAnalyzer.CopyFromFbx(source, index, out string message);
            if (message != null) log.Add(message);
            if (copy == null) continue;

            // 그 복제본이 이미 표에 있으면 이 FBX 행은 지운다(같은 클립 두 줄 금지).
            if (!shown.Add(copy)) duplicates.Add(i);
            else copies[i] = copy;
        }

        foreach (int i in duplicates.OrderByDescending(i => i)) rows.RemoveAt(i);
        if (duplicates.Count > 0)
        {
            selected = -1;
            log.Add($"복제본이 이미 표에 있는 FBX 행 {duplicates.Count}개를 뺐습니다.");
            // 지운 행만큼 뒤 인덱스가 당겨진다 — 남은 복제 대상의 인덱스를 다시 맞춘다.
            var shifted = new Dictionary<int, AnimationClip>();
            foreach (var pair in copies) shifted[pair.Key - duplicates.Count(d => d < pair.Key)] = pair.Value;
            copies = shifted;
        }
        if (copies.Count == 0) return;

        bool bake = autoBake && SlashPathAnalyzer.ConfirmBake(copies.Values.ToList());
        try
        {
            int n = 0;
            foreach (var pair in copies)
            {
                EditorUtility.DisplayProgressBar("Slash Path Tool", pair.Value.name, (float)n++ / copies.Count);
                var row = rows[pair.Key];
                string from = AssetDatabase.GetAssetPath(row.Report.Clip) + " / " + row.Report.Clip.name;

                var report = SlashPathAnalyzer.Analyze(pair.Value, bake);
                SlashPathAnalyzer.WriteLabels(report);
                row.Report = report;
                row.CopiedFrom = "FBX에서 복제 ← " + from;
                row.Checked = false;
                row.Marks = SlashPathAnalyzer.CurrentMarks(pair.Value, out row.MarkImpact);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        log.Add($"복제 {copies.Count}개를 다시 분석했습니다. 다음 분석부터 '{SlashPathAnalyzer.CopyFolder}'를 폴더로 쓰면 복제본이 바로 잡힙니다.");
    }

    /// <summary>루트 설정을 참조 클립 값으로 맞추고 그 행들을 다시 분석한다. 클립 에셋을 고치므로 한 번 확인받는다.</summary>
    private void MakeRowsInPlace(IReadOnlyList<int> indices)
    {
        var reference = SlashPathAnalyzer.ReferenceClip;
        if (reference == null) { log.Clear(); log.Add("참조 클립이 없어 제자리 재생 설정을 할 수 없습니다."); return; }

        var names = string.Join("\n", indices.Take(20).Select(i => "  " + rows[i].Report.Clip.name));
        if (indices.Count > 20) names += $"\n  … 외 {indices.Count - 20}개";
        if (!EditorUtility.DisplayDialog("제자리 재생으로 맞추기",
                $"클립 {indices.Count}개의 수평 이동(XZ Bake Into Pose · Based Upon)과 Loop Time을 '{reference.name}' 값으로 바꿉니다.\n\n{names}",
                "바꾸기", "취소"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Slash Path In Place");
        log.Clear();
        foreach (int i in indices)
        {
            var row = rows[i];
            if (!SlashPathAnalyzer.MakeInPlace(row.Report.Clip, row.Report.RootDrifts, row.Report.LoopDiffers)) continue;
            log.Add($"{row.Report.Clip.name}: 제자리 재생 설정");
            row.Report = SlashPathAnalyzer.Analyze(row.Report.Clip, bakeIfMissing: false);
            SlashPathAnalyzer.WriteLabels(row.Report);
        }
    }

    private void ApplyChecked()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Slash Path Apply");

        log.Clear();
        foreach (var row in rows.Where(r => r.Checked))
        {
            log.AddRange(SlashPathAnalyzer.Apply(row.Report));
            row.Marks = SlashPathAnalyzer.CurrentMarks(row.Report.Clip, out row.MarkImpact);
        }
        Debug.Log("[SlashPathTool] 적용\n" + string.Join("\n", log));
    }
}
