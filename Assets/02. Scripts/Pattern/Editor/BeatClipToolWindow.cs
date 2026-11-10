using System.Collections.Generic;
using System.Linq;
using ChartGen;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <c>Pattern Studio › 박 라이브러리</c> — 애니메이션 클립마다 "몇 박인가"를 모으고, 원하는 박 수와 속성(공격/수비)을 지정한다(Plan 1).
///
/// <para><b>지정 박은 최대 박으로 클램프한다</b> — 배속 ≥ 1 원칙이 입력 단계에서 강제된다.
/// 박은 패턴에 살고 BPM은 곡이 정하므로 <b>곡 검사</b>가 "이 박 수가 성립하지 않는 곡"을 센다.</para>
///
/// <para><b>수집은 멱등이다</b> — 이미 있는 클립은 트림·지정 박·속성을 건드리지 않고 없는 클립만 더한다.</para>
///
/// <para><b>Start/Impact/End를 클립마다 한 번만 찍는다</b> — 행의 <c>편집</c>을 누르면 프리뷰를 보며 마크를 찍는 패널이 열린다.
/// 찍은 마크는 라이브러리 원소에 저장되고, <c>Pattern Action Editor</c>는 클립 대신 이 데이터를 골라 패턴에 넣는다.
/// 노드마다 같은 클립의 마크를 다시 찍는 반복이 없어지는 것이 이 툴의 목적이다.</para>
/// </summary>
public class BeatClipToolWindow : StudioPanel
{
    private const string LibraryPath = "Assets/04. Datas/BeatClips/BeatClipLibrary.asset";

    private enum View { All, Attack, Defense, Unassigned }
    private enum Sort { Name, NaturalBeats, Role }

    private BeatClipLibrary library;
    private string collectFolder = "Assets/05. Animations/Actions";
    private View view = View.All;
    private Sort sort = Sort.Name;
    private Vector2 scroll;
    private readonly HashSet<string> selected = new HashSet<string>();
    private bool showDriftList;

    // 곡 검사 캐시 — 매 프레임 SongChart를 다 훑지 않는다.
    private List<SongChart> charts;

    // ── 마크 편집 패널 ──
    private const string PreviewPrefabKey = "BeatClipTool.PreviewPrefab";
    private const float PreviewHeight = 260f;

    private string editId;            // 편집 중인 원소
    private float editStart, editImpact, editEnd; // 클립 절대 초. Impact 0 = 미지정(트림 끝으로 폴백)
    private GameObject previewPrefab;
    private readonly ClipMarkPreview preview = new ClipMarkPreview(); // 프리뷰·스크러버(Key Slash Tool과 공용)
    private readonly ClipMarkPreview.Actor[] actors = new ClipMarkPreview.Actor[1];
    private BeatClipEntry duplicate; // 이번 그리기에서 '복제'를 누른 원소
    private string autoImpactMessage; // 자동 임팩트(검 경로 분석, docs/SlashPathAnalyzer) 결과 한 줄

    // ── 캐시 ──
    // 어긋남·연결 수는 프로젝트의 모든 패턴·밀림 세트를 훑어야 나온다(FindAssets + 로드). OnGUI는 이벤트마다,
    // 프리뷰 재생 중에는 매 프레임 불리므로 그때마다 훑으면 창이 멈춘다 — 한 번 세고, 무언가 바뀔 때만 다시 센다.
    private List<BeatClipSync.Drift> driftCache;
    private Dictionary<string, int> usersCache;
    private bool cacheDirty = true;

    // ── 표 가상화 ──
    private float rowHeight = 22f;    // 실측(Repaint에서 첫 행 높이로 갱신)
    private readonly Dictionary<AnimationClip, int> clipCounts = new Dictionary<AnimationClip, int>();
    private float rowsTop;          // 첫 행의 스크롤 내용 좌표 y(Repaint에서 잰다)
    private int firstRow, lastRow = 64; // 그릴 행 범위(Layout에서 정한다)
    private readonly Dictionary<AnimationClip, GUIContent> clipLabels = new Dictionary<AnimationClip, GUIContent>();

    private GUIContent ClipLabel(AnimationClip clip)
    {
        if (clip == null) return GUIContent.none;
        if (!clipLabels.TryGetValue(clip, out var label))
            clipLabels[clip] = label = new GUIContent(EditorGUIUtility.ObjectContent(clip, typeof(AnimationClip)));
        return label;
    }

    private void InvalidateCache()
    {
        cacheDirty = true;
        Repaint();
    }

    private void RefreshCacheIfDirty()
    {
        if (!cacheDirty || library == null) return;
        cacheDirty = false;

        clipLabels.Clear();

        // 한 번만 훑는다 — AllSlots는 FindAssets(수십 ms)라 어긋남·연결 수를 따로 세면 두 배가 든다.
        driftCache = new List<BeatClipSync.Drift>();
        usersCache = new Dictionary<string, int>();
        foreach (var slot in BeatClipAssign.AllSlots())
        {
            string id = slot.Alignment != null ? slot.Alignment.LibraryEntryId : null;
            if (string.IsNullOrEmpty(id)) continue;
            usersCache.TryGetValue(id, out int n);
            usersCache[id] = n + 1;

            var drift = BeatClipSync.DriftOf(library, slot);
            if (drift.HasValue) driftCache.Add(drift.Value);
        }
    }

    private void OnEnable()
    {
        if (library == null) library = BeatClipAssign.FindLibrary();
        charts = null;

        string prefabPath = EditorPrefs.GetString(PreviewPrefabKey, string.Empty);
        if (!string.IsNullOrEmpty(prefabPath)) previewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        EditorApplication.update += TickPreview;

        // 바깥(다른 툴·인스펙터·Undo)에서 에셋이 바뀌면 다시 센다.
        EditorApplication.projectChanged += InvalidateCache;
        Undo.undoRedoPerformed += InvalidateCache;
        cacheDirty = true;
    }

    private void OnFocus() => InvalidateCache();

    private void OnDisable()
    {
        EditorApplication.update -= TickPreview;
        EditorApplication.projectChanged -= InvalidateCache;
        Undo.undoRedoPerformed -= InvalidateCache;
        preview.Dispose();
    }

    private void OnGUI()
    {
        DrawHeader();
        if (library == null) return;

        // ⚠ Layout 이벤트에서만 다시 센다 — Layout과 Repaint 사이에 그리는 컨트롤 수가 달라지면 GUILayout이 터진다.
        if (Event.current.type == EventType.Layout) RefreshCacheIfDirty();

        DrawDriftBanner();
        DrawCollect();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawMarkEditor();
        DrawViewBar();
        DrawTable();
        EditorGUILayout.EndScrollView();
    }

    // ─────────────────────────── 머리 ───────────────────────────

    private void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            library = (BeatClipLibrary)EditorGUILayout.ObjectField("라이브러리", library, typeof(BeatClipLibrary), false);

            if (library == null && GUILayout.Button("새로 만들기", GUILayout.Width(90f)))
                library = CreateLibrary();
        }

        if (library == null)
        {
            EditorGUILayout.HelpBox($"라이브러리가 없습니다. '새로 만들기'를 누르면 {LibraryPath}에 만듭니다.", MessageType.Info);
            return;
        }

        EditorGUI.BeginChangeCheck();
        using (new EditorGUILayout.HorizontalScope())
        {
            float bpm = EditorGUILayout.FloatField("기준 BPM", library.ReferenceBpm);
            float step = EditorGUILayout.FloatField("박 단위", library.BeatStep);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(library, "Beat Clip Reference");
                library.EditorSetReference(bpm, step);
                EditorUtility.SetDirty(library);
            }
        }
    }

    private static BeatClipLibrary CreateLibrary()
    {
        string folder = System.IO.Path.GetDirectoryName(LibraryPath)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/04. Datas", "BeatClips");

        var asset = CreateInstance<BeatClipLibrary>();
        AssetDatabase.CreateAsset(asset, LibraryPath);
        AssetDatabase.SaveAssets();
        return asset;
    }

    // ─────────────────────────── 어긋남 배너 ───────────────────────────

    private void DrawDriftBanner()
    {
        var drift = driftCache;
        if (drift == null || drift.Count == 0) return;

        int missing = drift.Count(d => d.Missing);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    $"어긋난 슬롯 {drift.Count - missing}개 · 삭제된 원소를 쓰는 슬롯 {missing}개", EditorStyles.boldLabel);

                if (GUILayout.Button("모두 동기화", GUILayout.Width(90f))) { BeatClipSync.SyncLibrary(library); InvalidateCache(); }
                showDriftList = GUILayout.Toggle(showDriftList, "목록", "Button", GUILayout.Width(50f));
            }

            if (!showDriftList) return;

            foreach (var item in drift)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(item.Slot.Label + (item.Missing ? "  — 라이브러리에 없음"
                                                                  : item.Unsaved ? "  — 저장 안 됨(읽기 전용)" : "  — 라이브러리와 다름"));

                    using (new EditorGUI.DisabledScope(item.Missing))
                        if (GUILayout.Button("이 슬롯 동기화", GUILayout.Width(100f))) { BeatClipSync.SyncSlot(library, item.Slot); InvalidateCache(); }

                    if (GUILayout.Button("연결 끊기", GUILayout.Width(70f))) { BeatClipSync.Unlink(item.Slot); InvalidateCache(); }
                    if (GUILayout.Button("찾기", GUILayout.Width(40f))) EditorGUIUtility.PingObject(item.Slot.Owner);
                }
            }
        }
    }

    // ─────────────────────────── 수집 ───────────────────────────

    private void DrawCollect()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            collectFolder = EditorGUILayout.TextField("수집 폴더", collectFolder);
            if (GUILayout.Button("수집", GUILayout.Width(60f))) CollectFolder();
            if (GUILayout.Button(new GUIContent("패턴에서 마크 채우기",
                    "패턴들이 쓰는 클립을 Start/Impact/End째 더한다. 이미 있는 원소는 마크가 비어 있을 때만 채운다.\n" +
                    "값이 원소와 정확히 같은 패턴 슬롯은 그 원소에 연결한다."), GUILayout.Width(150f)))
            {
                PrefillFromPatterns(library);
                InvalidateCache();
            }
        }

        DrawDropArea();
    }

    /// <summary>
    /// 드래그 앤 드롭 — 애니메이션 클립, FBX(서브 클립 전부), 폴더(하위 포함)를 끌어다 놓으면 더한다.
    /// 수집과 같은 경로(<see cref="AddClips"/>)라 멱등이다 — 이미 있는 클립은 건너뛴다.
    /// </summary>
    private void DrawDropArea()
    {
        Rect area = GUILayoutUtility.GetRect(0f, 36f, GUILayout.ExpandWidth(true));
        GUI.Box(area, "여기에 애니메이션 클립 · FBX · 폴더를 끌어다 놓기", EditorStyles.helpBox);

        var e = Event.current;
        if (!area.Contains(e.mousePosition)) return;
        if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return;

        var clips = ClipsFromDrag();
        DragAndDrop.visualMode = clips.Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;

        if (e.type == EventType.DragPerform && clips.Count > 0)
        {
            DragAndDrop.AcceptDrag();
            int added = AddClips(clips.Select(c => (c, (ClipAlignment)null)));
            int existing = clips.Count - added;

            // 이미 있는 클립은 더하지 않는다(같은 클립을 트림만 달리 두려면 행의 '복제'). 대신 그 행을 바로 보이게 한다 —
            // 아무 일도 안 일어난 것처럼 보이면 드롭이 고장 난 것으로 읽힌다.
            if (existing > 0)
            {
                var first = library.Entries.FirstOrDefault(en => en?.Alignment?.Clip != null && clips.Contains(en.Alignment.Clip));
                if (first != null && added == 0)
                {
                    view = View.All;
                    BeginEdit(first);
                }
            }

            Debug.Log($"[BeatClipTool] 드롭 — 클립 {clips.Count}개 중 새로 {added}개 추가" +
                      (existing > 0 ? $", {existing}개는 이미 라이브러리에 있다(같은 클립을 하나 더 두려면 그 행의 '복제')." : "."), library);
            if (existing > 0 && added == 0)
                ShowNotification(new GUIContent($"이미 라이브러리에 있는 클립입니다 — 그 행을 열었습니다.\n하나 더 두려면 '복제'"));
            InvalidateCache();
        }

        e.Use();
    }

    /// <summary>끌어 온 것에서 클립을 모은다. 클립 그 자체 · 모델 에셋의 서브 클립 · 폴더 안의 전부.</summary>
    private static List<AnimationClip> ClipsFromDrag()
    {
        var result = new List<AnimationClip>();

        foreach (var obj in DragAndDrop.objectReferences)
        {
            if (obj is AnimationClip clip)
            {
                if (!clip.name.StartsWith("__preview__")) result.Add(clip);
                continue;
            }

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path)) continue;

            var paths = AssetDatabase.IsValidFolder(path)
                ? AssetDatabase.FindAssets("t:AnimationClip", new[] { path }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                : new[] { path }.AsEnumerable();

            foreach (string p in paths)
            {
                if (p.Contains("_Backup")) continue;
                result.AddRange(AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")));
            }
        }

        return result.Distinct().ToList();
    }

    /// <summary>폴더(하위 포함, _Backup 제외)의 애니메이션 클립을 더한다. FBX 서브 클립도 잡는다.</summary>
    private void CollectFolder()
    {
        if (!AssetDatabase.IsValidFolder(collectFolder))
        {
            Debug.LogWarning($"[BeatClipTool] 폴더 '{collectFolder}'가 없습니다.");
            return;
        }

        var paths = AssetDatabase.FindAssets("t:AnimationClip", new[] { collectFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.Contains("_Backup"))
            .Distinct();

        var clips = new List<AnimationClip>();
        foreach (string path in paths)
            clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")));

        int added = AddClips(clips.Select(c => (c, (ClipAlignment)null)));
        Debug.Log($"[BeatClipTool] 수집 — 클립 {clips.Count}개 중 새로 {added}개 추가.", library);
    }

    /// <summary>
    /// 패턴에서 마크 채우기 — 템플릿의 모든 슬롯(정렬 슬롯을 먼저)에서 클립과 Start/Impact/End를 읽어
    /// ① 라이브러리에 없는 클립은 마크째 더하고 ② 있는데 마크가 비어 있는(손대지 않은) 원소는 채우고
    /// ③ 값이 원소와 정확히 같은 슬롯은 그 원소에 연결한다(이후 라이브러리를 고치면 따라 바뀐다).
    ///
    /// <para>같은 클립이 패턴마다 다르게 트림돼 있으면 <b>먼저 만난 값</b>을 쓴다(정렬 슬롯 → 합 순, 에셋 이름순).
    /// 값이 다른 슬롯은 연결하지 않는다 — 연결하면 동기화가 그 패턴의 트림을 덮는다. 개수를 로그로 남긴다.</para>
    /// </summary>
    public static void PrefillFromPatterns(BeatClipLibrary library)
    {
        if (library == null) return;

        var patterns = AssetDatabase.FindAssets("t:Pattern")
            .Select(g => AssetDatabase.LoadAssetAtPath<Pattern>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(p => p != null)
            .OrderBy(p => p.name)
            .ToList();

        // 정렬 슬롯(임팩트가 저작된 슬롯)을 먼저 — 그쪽 마크가 가장 완전하다.
        var slots = patterns.SelectMany(BeatClipAssign.SlotsOf)
            .Where(sl => sl.Alignment != null && sl.Alignment.Clip != null)
            .OrderBy(sl => BeatClipAssign.UsesImpact(sl.Kind) ? 0 : 1)
            .ToList();

        Undo.RecordObject(library, "Prefill Beat Clips From Patterns");

        int added = 0, filled = 0, linked = 0, conflicts = 0;
        var touched = new HashSet<Object>();

        foreach (var slot in slots)
        {
            var source = slot.Alignment;
            var entry = library.Entries.FirstOrDefault(e => e?.Alignment?.Clip == source.Clip);

            if (entry == null)
            {
                entry = BeatClipEntry.Create(source);
                entry.Alignment.EditorSetBeats(0f); // 박은 슬롯 것이다
                library.EditorEntries.Add(entry);
                added++;
            }
            else if (IsUntrimmed(entry.Alignment))
            {
                entry.Alignment.EditorAssign(source.Clip, source.StartOffset, source.Duration, source.ImpactTime, source.RawSpeed, entry.Alignment.Beats);
                filled++;
            }

            if (!string.IsNullOrEmpty(source.LibraryEntryId)) continue;

            bool impact = BeatClipAssign.UsesImpact(slot.Kind);
            if (!source.EditorMatchesLibraryOwned(entry.Alignment, impact)) { conflicts++; continue; }

            Undo.RecordObject(slot.Owner, "Link Beat Clip");
            source.EditorLinkToLibrary(entry.Alignment, entry.Id, source.Beats, keepImpact: true);
            touched.Add(slot.Owner);
            linked++;
        }

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        foreach (var owner in touched)
        {
            EditorUtility.SetDirty(owner);
            AssetDatabase.SaveAssetIfDirty(owner);
        }

        Debug.Log($"[BeatClipTool] 패턴에서 마크 채우기 — 새 원소 {added}개 · 마크 채움 {filled}개 · 슬롯 연결 {linked}개 · " +
                  $"트림이 달라 연결 안 한 슬롯 {conflicts}개", library);
    }

    /// <summary>마크를 한 번도 안 찍은 원소인가(수집 직후 상태 — 시작 0 · 끝까지 · 임팩트 없음).</summary>
    private static bool IsUntrimmed(ClipAlignment a) =>
        a.StartOffset <= 0f && a.Duration <= 0f && a.ImpactTime <= 0f;

    /// <summary>멱등 — 같은 클립을 가진 원소가 이미 있으면 건너뛴다(트림·박·속성을 건드리지 않는다).</summary>
    private int AddClips(IEnumerable<(AnimationClip clip, ClipAlignment trim)> items)
    {
        var existing = new HashSet<AnimationClip>(library.Entries.Where(e => e?.Alignment?.Clip != null).Select(e => e.Alignment.Clip));

        Undo.RecordObject(library, "Collect Beat Clips");
        int added = 0;

        foreach (var (clip, trim) in items)
        {
            if (clip == null || !existing.Add(clip)) continue;

            var source = new ClipAlignment();
            if (trim != null) source.EditorAssign(clip, trim.StartOffset, trim.Duration, 0f, trim.RawSpeed);
            else source.EditorAssign(clip, 0f, 0f, 0f, 1f);

            library.EditorEntries.Add(BeatClipEntry.Create(source));
            added++;
        }

        if (added > 0) EditorUtility.SetDirty(library);
        return added;
    }

    // ─────────────────────────── 표 ───────────────────────────

    private void DrawViewBar()
    {
        int unassigned = library.Entries.Count(e => e != null && e.Role == BeatClipRole.Unassigned);

        using (new EditorGUILayout.HorizontalScope())
        {
            view = (View)GUILayout.Toolbar((int)view, new[] { "전체", "공격", "수비", $"미지정 {unassigned}" });
            GUILayout.Space(12f);
            sort = (Sort)EditorGUILayout.EnumPopup(sort, GUILayout.Width(110f));
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"선택 {selected.Count}개", GUILayout.Width(80f));
            using (new EditorGUI.DisabledScope(selected.Count == 0))
            {
                if (GUILayout.Button("선택 → 공격", GUILayout.Width(90f))) SetRoleOfSelected(BeatClipRole.Attack);
                if (GUILayout.Button("선택 → 수비", GUILayout.Width(90f))) SetRoleOfSelected(BeatClipRole.Defense);
                if (GUILayout.Button("선택 → 둘 다", GUILayout.Width(90f))) SetRoleOfSelected(BeatClipRole.Both);
                if (GUILayout.Button("선택 해제", GUILayout.Width(70f))) selected.Clear();
            }
        }
    }

    private void SetRoleOfSelected(BeatClipRole role)
    {
        Undo.RecordObject(library, "Set Beat Clip Role");
        foreach (var entry in library.Entries)
            if (entry != null && selected.Contains(entry.Id)) entry.EditorSetRole(role);
        EditorUtility.SetDirty(library);
    }

    private IEnumerable<BeatClipEntry> VisibleEntries()
    {
        var list = library.Entries.Where(e => e != null);

        list = view switch
        {
            View.Attack => list.Where(e => e.Serves(BeatClipRole.Attack)),
            View.Defense => list.Where(e => e.Serves(BeatClipRole.Defense)),
            View.Unassigned => list.Where(e => e.Role == BeatClipRole.Unassigned),
            _ => list
        };

        return sort switch
        {
            Sort.NaturalBeats => list.OrderByDescending(e => NaturalBeats(e)),
            Sort.Role => list.OrderBy(e => e.Role).ThenBy(e => e.DisplayName),
            _ => list.OrderBy(e => e.DisplayName)
        };
    }

    private float Seconds(BeatClipEntry entry) => ClipSequence.AuthoredDuration(entry.Alignment);
    private float NaturalBeats(BeatClipEntry entry) => BeatClip.NaturalBeats(Seconds(entry), library.ReferenceBpm);

    private void DrawTable()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("", GUILayout.Width(18f));
            GUILayout.Label("클립", GUILayout.Width(194f));
            GUILayout.Label("속성", GUILayout.Width(70f));
            GUILayout.Label("자연 박", GUILayout.Width(50f));
            GUILayout.Label("최대 박", GUILayout.Width(50f));
            GUILayout.Label("지정 박", GUILayout.Width(55f));
            GUILayout.Label("배속", GUILayout.Width(45f));
            GUILayout.Label("곡 검사", GUILayout.ExpandWidth(true));
        }

        BeatClipEntry remove = null;
        duplicate = null;

        // 같은 클립 원소 수 — 행마다 전체를 다시 세면 O(n²)이다.
        clipCounts.Clear();
        foreach (var en in library.Entries)
        {
            var c = en?.Alignment?.Clip;
            if (c == null) continue;
            clipCounts.TryGetValue(c, out int n);
            clipCounts[c] = n + 1;
        }

        var rows = VisibleEntries().ToList();

        // 보이는 행만 그린다 — 프리뷰 재생 중에는 매 프레임 표 전체가 다시 그려진다.
        // ⚠ 범위는 Layout에서만 정한다(Layout과 다음 이벤트의 컨트롤 수가 같아야 한다).
        Rect top = GUILayoutUtility.GetRect(0f, 0f);
        if (Event.current.type == EventType.Repaint) rowsTop = top.y;
        if (Event.current.type == EventType.Layout)
        {
            firstRow = Mathf.Max(0, Mathf.FloorToInt((scroll.y - rowsTop) / rowHeight) - 2);
            lastRow = firstRow + Mathf.CeilToInt(position.height / rowHeight) + 4;
        }

        int first = Mathf.Min(firstRow, rows.Count);
        int last = Mathf.Clamp(lastRow, first, rows.Count);

        if (first > 0) GUILayout.Space(first * rowHeight);
        for (int i = first; i < last; i++)
        {
            if (DrawRow(rows[i])) remove = rows[i];
            if (i == first && Event.current.type == EventType.Repaint)
                rowHeight = Mathf.Max(1f, GUILayoutUtility.GetLastRect().height);
        }
        if (last < rows.Count) GUILayout.Space((rows.Count - last) * rowHeight);

        if (duplicate != null)
        {
            // ⚠ 그리기가 끝난 뒤에 더한다 — 도중에 목록을 바꾸면 Layout/Repaint 사이 컨트롤 수가 달라진다.
            Undo.RecordObject(library, "Duplicate Beat Clip");
            var copy = BeatClipEntry.Create(duplicate.Alignment);
            copy.EditorSetRole(duplicate.Role);
            library.EditorEntries.Insert(library.EditorEntries.IndexOf(duplicate) + 1, copy);
            EditorUtility.SetDirty(library);
            BeginEdit(copy);
            InvalidateCache();
        }

        if (remove != null)
        {
            Undo.RecordObject(library, "Remove Beat Clip");
            library.EditorEntries.Remove(remove);
            selected.Remove(remove.Id);
            EditorUtility.SetDirty(library);
        }
    }

    /// <returns>삭제를 눌렀으면 true.</returns>
    private bool DrawRow(BeatClipEntry entry)
    {
        var a = entry.Alignment;
        float seconds = Seconds(entry);
        float natural = NaturalBeats(entry);
        float max = BeatClip.MaxBeats(seconds, library.ReferenceBpm, library.BeatStep);

        using (new EditorGUILayout.HorizontalScope())
        {
            bool isSelected = selected.Contains(entry.Id);
            bool nowSelected = EditorGUILayout.Toggle(isSelected, GUILayout.Width(18f));
            if (nowSelected != isSelected) { if (nowSelected) selected.Add(entry.Id); else selected.Remove(entry.Id); }

            // ObjectField는 그릴 때마다 아이콘·이름을 에셋 DB에서 다시 조회한다(행당 ~0.2ms) — 읽기 전용이라 캐시한 라벨로 그리고 누르면 찾아 준다.
            if (GUILayout.Button(ClipLabel(a.Clip), EditorStyles.objectField, GUILayout.Width(150f), GUILayout.Height(EditorGUIUtility.singleLineHeight))
                && a.Clip != null)
                EditorGUIUtility.PingObject(a.Clip);
            if (a.Clip != null && clipCounts.TryGetValue(a.Clip, out int sameClip) && sameClip > 1)
                GUILayout.Label(new GUIContent($"[{a.StartOffset:0.00}~]", "같은 클립의 다른 트림 원소 — 트림 시작으로 구분한다."), GUILayout.Width(50f));

            if (GUILayout.Button(new GUIContent("복제", "같은 클립으로 원소를 하나 더 만든다 — 트림을 따로 둘 수 있다(예: 결정타용 · 합용)."),
                                 GUILayout.Width(40f)))
                duplicate = entry;

            bool editing = editId == entry.Id;
            if (GUILayout.Toggle(editing, "편집", "Button", GUILayout.Width(40f)) != editing)
            {
                if (editing) editId = null;
                else BeginEdit(entry);
            }

            EditorGUI.BeginChangeCheck();
            // 플래그 — 공격·수비를 둘 다 켤 수 있다(한 클립이 양쪽에 쓰인다).
            var role = (BeatClipRole)EditorGUILayout.MaskField((int)entry.Role, new[] { "공격", "수비" }, GUILayout.Width(70f))
                       & BeatClipRole.Both;
            // 트림은 Pattern Action Editor가 한다 — 여기서는 트림에서 나온 박 값만 보인다(트림이 바뀌면 따라 바뀐다).
            GUILayout.Label(new GUIContent(natural.ToString("0.00"), $"트림 {seconds:0.00}s @ {library.ReferenceBpm:0} BPM — 트림은 Pattern Studio › 3 동작"),
                            GUILayout.Width(50f));
            GUILayout.Label(BeatClipAssign.FormatBeats(max), GUILayout.Width(50f));

            float beats;
            using (new EditorGUI.DisabledScope(max <= 0f))
                // Delayed — 키 입력마다 반영하면 그때마다 연결된 패턴 전체를 동기화·재검사한다.
                beats = EditorGUILayout.DelayedFloatField(a.Beats, GUILayout.Width(55f));

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(library, "Edit Beat Clip");
                entry.EditorSetRole(role);

                // 배속 ≥ 1 원칙은 입력 단계에서 강제한다 — 최대 박으로 클램프하고 단위로 내린다.
                float newMax = BeatClip.MaxBeats(ClipSequence.AuthoredDuration(a), library.ReferenceBpm, library.BeatStep);
                float snapped = library.BeatStep > 0f ? Mathf.Floor(Mathf.Max(beats, 0f) / library.BeatStep + 1e-4f) * library.BeatStep : beats;
                a.EditorSetBeats(newMax > 0f ? Mathf.Min(snapped, newMax) : 0f);

                EditorUtility.SetDirty(library);
                BeatClipSync.Notify(library); // 연결된 패턴에 퍼뜨린다(Plan 1 D-7)
                InvalidateCache();
            }

            float speed = BeatClip.PlaySpeed(seconds, a.Beats, library.ReferenceBpm);
            GUILayout.Label(speed.ToString("0.00"), GUILayout.Width(45f));
            GUILayout.Label(max <= 0f ? "한 박 미만" : SongCheck(seconds, a.Beats), GUILayout.ExpandWidth(true));

            return GUILayout.Button("삭제", GUILayout.Width(40f));
        }
    }

    // ─────────────────────────── 마크 편집 ───────────────────────────

    private void BeginEdit(BeatClipEntry entry)
    {
        var a = entry.Alignment;
        editId = entry.Id;
        editStart = a.StartOffset;
        editEnd = a.Duration > 0f ? a.StartOffset + a.Duration : (a.Clip != null ? a.Clip.length : 0f);
        editImpact = a.ImpactTime;
        autoImpactMessage = null;
        preview.Scrub = editStart;
        preview.Playing = false;
    }

    /// <summary>
    /// 마크 편집 패널 — 프리뷰를 보며 Start/Impact/End를 찍고 <c>Apply</c>로 원소에 저장한다.
    /// 저장하면 그 원소에 연결된 모든 패턴·밀림 세트가 따라 바뀐다(<see cref="BeatClipSync"/>).
    /// Impact는 결정타처럼 칼이 닿는 슬롯에서만 쓰인다 — 합·밀림·견제는 무시한다.
    /// </summary>
    private void DrawMarkEditor()
    {
        var entry = editId != null ? library.Find(editId) : null;
        if (entry == null || entry.Alignment.Clip == null) { editId = null; return; }

        var clip = entry.Alignment.Clip;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"마크 편집 — {entry.DisplayName}", EditorStyles.boldLabel);
                if (GUILayout.Button("닫기", GUILayout.Width(50f))) { editId = null; return; }
            }

            EditorGUI.BeginChangeCheck();
            previewPrefab = (GameObject)EditorGUILayout.ObjectField("프리뷰 리그", previewPrefab, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck())
                EditorPrefs.SetString(PreviewPrefabKey, previewPrefab != null ? AssetDatabase.GetAssetPath(previewPrefab) : string.Empty);

            actors[0] = new ClipMarkPreview.Actor
            {
                Prefab = previewPrefab, Clip = clip, Time = preview.Scrub,
                Position = Vector3.zero, Rotation = Quaternion.identity
            };
            if (preview.DrawView(PreviewHeight, actors, "프리뷰 리그(플레이어·적 프리팹)를 지정하면 포즈가 보입니다.")) Repaint();
            preview.DrawScrubber(clip, editStart, editImpact, editEnd);

            var marks = new ClipMarkEditor.Marks(editStart, editImpact, editEnd);
            bool auto = false;
            ClipMarkEditor.DrawButtons(ref marks, preview.Scrub, extraButtons: () =>
            {
                if (GUILayout.Button("Impact 지우기", GUILayout.Width(100f))) marks.Impact = 0f;
                if (GUILayout.Button("자동 임팩트", GUILayout.Width(90f))) auto = true;
            });
            editStart = marks.Start; editImpact = marks.Impact; editEnd = marks.End;
            if (auto) { AutoImpact(clip); GUIUtility.ExitGUI(); }
            if (!string.IsNullOrEmpty(autoImpactMessage)) EditorGUILayout.HelpBox(autoImpactMessage, MessageType.None);

            ClipMarkEditor.DrawFields(ref marks, clip.length);
            editStart = marks.Start; editImpact = marks.Impact; editEnd = marks.End;

            float seconds = (editEnd - editStart) / Mathf.Max(entry.Alignment.Speed, 0.01f);
            EditorGUILayout.LabelField("길이",
                $"{editEnd - editStart:0.000}s · 자연 박 {BeatClip.NaturalBeats(seconds, library.ReferenceBpm):0.00} @ {library.ReferenceBpm:0} BPM");

            ClipMarkEditor.DrawRangeWarnings(marks);

            int users = usersCache != null && usersCache.TryGetValue(entry.Id, out int count) ? count : 0;

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(editEnd <= editStart))
                    if (GUILayout.Button($"Apply (연결된 슬롯 {users}개에 반영)", GUILayout.Height(24f))) ApplyMarks(entry);

                if (GUILayout.Button("되돌리기", GUILayout.Width(80f), GUILayout.Height(24f))) BeginEdit(entry);
            }
        }
    }

    /// <summary>
    /// 칼끝 궤적으로 임팩트를 추정해 편집 중 값만 채운다(저장은 Apply). 추가 칼질은 슬롯 소유라 여기 없다 —
    /// 결과 줄에 보이기만 한다. 분석은 플레이어 리그로 한다(<c>Pattern Studio › 1 클립 준비</c>과 같은 설정).
    /// </summary>
    private void AutoImpact(AnimationClip clip)
    {
        var report = SlashPathAnalyzer.AnalyzeOne(clip);
        autoImpactMessage = SlashPathAnalyzer.Summary(report);
        if (report == null || !report.Ok || !report.Result.HasSwing) return;

        editImpact = report.Result.Impact;
        preview.Playing = false;
        preview.Scrub = editImpact;
    }

    private void ApplyMarks(BeatClipEntry entry)
    {
        var a = entry.Alignment;
        Undo.RecordObject(library, "Edit Beat Clip Marks");

        float duration = editEnd - editStart;
        a.EditorAssign(a.Clip, editStart, duration, editImpact, a.RawSpeed, a.Beats);

        // 트림이 줄어 박이 안 들어가면 클램프한다(배속 ≥ 1).
        float max = BeatClip.MaxBeats(ClipSequence.AuthoredDuration(a), library.ReferenceBpm, library.BeatStep);
        if (a.Beats > max) a.EditorSetBeats(max);

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        BeatClipSync.SyncLibrary(library, Undo.GetCurrentGroup());
        InvalidateCache();

        Debug.Log($"[BeatClipTool] '{entry.DisplayName}' 마크 저장 — Start {editStart:0.000} · Impact {editImpact:0.000} · End {editEnd:0.000}", library);
    }

    private void TickPreview()
    {
        if (editId == null || library == null) return;

        var entry = library.Find(editId);
        if (entry?.Alignment?.Clip == null) return;

        // 트림 구간을 저작 배속으로 돈다 — 실제로 보일 구간이다.
        float end = editEnd > editStart ? editEnd : entry.Alignment.Clip.length;
        if (preview.Tick(entry.Alignment.Speed, editStart, end)) Repaint();
    }

    /// <summary>이 박 수가 배속 1로 떨어지는(= 클립이 일찍 끝나는) 곡 수와, 성립하는 가장 느린 BPM.</summary>
    private string SongCheck(float seconds, float beats)
    {
        if (beats <= 0f) return "박 지정 없음";

        charts ??= AssetDatabase.FindAssets("t:SongChart")
            .Select(g => AssetDatabase.LoadAssetAtPath<SongChart>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(c => c != null && c.bpm > 0f)
            .ToList();

        int failing = charts.Count(c => !BeatClip.FitsAt(seconds, beats, c.bpm));
        float minBpm = BeatClip.MinBpm(seconds, beats);

        return failing == 0
            ? $"OK ({minBpm:0} BPM 이상)"
            : $"느린 곡 {failing}개 ({minBpm:0} BPM 미만에서 배속 1)";
    }
}
