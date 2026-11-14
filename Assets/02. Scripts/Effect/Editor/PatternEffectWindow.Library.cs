using System.Collections.Generic;
using EnemySpace;
using PatternSpace;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

/// <summary>
/// 이펙트 라이브러리 탭 + 배치 탭의 팔레트·타임라인 편집(docs/EffectLibrary).
///
/// <para><b>채보 툴 Loop 모드와 같은 손놀림이다</b> — 팔레트에서 원소를 고르고, 타임라인을 클릭해 놓고, 막대를 끌어 옮긴다.
/// 놓인 큐는 원소 값의 사본이되 <c>libraryEntryId</c>로 연결된 채 남고, "무엇을"(프리팹·소리·크기·배속·풀)은
/// 라이브러리가, 앵커·위치 보정·조건·시각은 큐가 소유한다(D2).</para>
/// </summary>
public partial class PatternEffectWindow
{
    private enum Tab { Place, Library }

    private const string LibraryFolder = "Assets/04. Datas/Effects";
    private const string LibraryPath = LibraryFolder + "/EffectLibrary.asset";
    private const float SnapPixels = 6f;

    [SerializeField] private Tab tab;

    // 팔레트에서 고른 원소 = 라이브러리 탭에서 고른 원소(선택은 하나다).
    [SerializeField] private string selectedEntryId;

    private EffectLibrary library;
    private SerializedObject librarySerialized;
    private SerializedProperty entriesProperty;
    private ReorderableList entryList;
    private Vector2 entryDetailScroll;
    private float paletteHeight = 22f;

    // ── 라이브러리 로딩 ─────────────────────────────────────────────────────

    /// <summary>라이브러리를 읽는다(없으면 고정 경로에 만든다). 리컴파일 뒤 비직렬화 필드가 비어도 여기서 되살아난다.</summary>
    private EffectLibrary EnsureLibrary()
    {
        if (library == null)
        {
            library = AssetDatabase.LoadAssetAtPath<EffectLibrary>(LibraryPath);
            if (library == null)
            {
                if (!AssetDatabase.IsValidFolder(LibraryFolder))
                    AssetDatabase.CreateFolder("Assets/04. Datas", "Effects");
                library = CreateInstance<EffectLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
                AssetDatabase.SaveAssets();
            }
        }

        if (librarySerialized == null || librarySerialized.targetObject != library || entryList == null)
        {
            librarySerialized = new SerializedObject(library);
            entriesProperty = librarySerialized.FindProperty("entries");
            entryList = new ReorderableList(librarySerialized, entriesProperty, true, true, true, true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "이펙트 라이브러리"),
                elementHeight = EditorGUIUtility.singleLineHeight + 4f,
                drawElementCallback = DrawEntryRow,
                onAddCallback = AddEntry,
                onRemoveCallback = RemoveEntry,
                onSelectCallback = list =>
                {
                    var e = EntryAt(list.index);
                    selectedEntryId = e != null ? e.Id : null;
                    ClearPreviewEffects();
                }
            };
        }

        return library;
    }

    private EffectLibraryEntry EntryAt(int index) =>
        library != null && index >= 0 && index < library.Entries.Count ? library.Entries[index] : null;

    private EffectLibraryEntry SelectedEntry() =>
        string.IsNullOrEmpty(selectedEntryId) ? null : EnsureLibrary().Find(selectedEntryId);

    private void MarkLibraryDirty()
    {
        EditorUtility.SetDirty(library);
        hasUnsavedChanges = true;
        saveChangesMessage = "이펙트 라이브러리 변경이 저장되지 않았습니다.";
    }

    /// <summary>원소를 라이브러리 끝에 넣는다. 넣은 뒤의 객체(직렬화가 새로 만들 수 있다)를 id로 다시 찾아 돌려준다.</summary>
    private EffectLibraryEntry AppendEntry(EffectLibraryEntry entry)
    {
        EnsureLibrary();
        librarySerialized.Update();
        int index = entriesProperty.arraySize;
        entriesProperty.InsertArrayElementAtIndex(index);
        entriesProperty.GetArrayElementAtIndex(index).boxedValue = entry;
        librarySerialized.ApplyModifiedProperties();
        MarkLibraryDirty();
        return library.Find(entry.Id);
    }

    // ── 배치 탭: 팔레트 ─────────────────────────────────────────────────────

    /// <summary>놓을 이펙트 줄(채보 툴 <c>DrawLoopPalette</c>와 같은 모양 — 폭이 넘치면 줄을 바꾼다).</summary>
    private void DrawPalette()
    {
        var lib = EnsureLibrary();
        int rows = 1;

        float maxRowWidth = Mathf.Max(position.width - 40f, 200f);
        float rowWidth = 0f;

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("놓을 이펙트", GUILayout.Width(64f));
        rowWidth += 68f;

        void Wrap(float width)
        {
            if (rowWidth > 0f && rowWidth + width > maxRowWidth)
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                rowWidth = 0f;
                rows++;
            }
            rowWidth += width;
        }

        bool none = SelectedEntry() == null;
        if (GUILayout.Toggle(none, "없음 (스크럽)", EditorStyles.miniButton) && !none) selectedEntryId = null;
        rowWidth += 80f;

        if (lib.Entries.Count == 0)
        {
            GUILayout.Label("라이브러리가 비었습니다 — '라이브러리' 탭에서 이펙트를 추가하거나 기존 큐에서 채우세요.", EditorStyles.miniLabel);
        }

        foreach (var entry in lib.Entries)
        {
            if (entry == null) continue;
            string name = entry.Cue.Prefab == null && entry.Cue.Sfx != null ? $"♪ {entry.Cue.Label}" : entry.Cue.Label;
            var content = new GUIContent(name);
            Wrap(EditorStyles.miniButton.CalcSize(content).x + 4f);

            bool picked = entry.Id == selectedEntryId;
            if (GUILayout.Toggle(picked, content, EditorStyles.miniButton) && !picked) selectedEntryId = entry.Id;
        }

        // 사건 큐는 시각이 없어 클릭으로 못 놓는다(D6).
        Wrap(190f);
        using (new EditorGUI.DisabledScope(SelectedEntry() == null))
        {
            // 합이 없는 패턴(콤보 등)에서는 NodeHit가 한 번도 안 뜬다
            using (new EditorGUI.DisabledScope(!target.HasExchange))
            {
                if (GUILayout.Button(new GUIContent("+ 합마다", "합이 나가는 노드마다(NodeHit) 뜨는 큐로 추가 — 합이 있는 패턴 전용"), EditorStyles.miniButtonLeft, GUILayout.Width(70f)))
                    AddEventCue(EffectTiming.NodeHit);
            }

            using (new EditorGUI.DisabledScope(!target.IsMash))
            {
                if (GUILayout.Button(new GUIContent("+ 연타 타격마다", "연타 타격마다(MashHit) 뜨는 큐로 추가 — 연타 패턴 전용"), EditorStyles.miniButtonRight, GUILayout.Width(110f)))
                    AddEventCue(EffectTiming.MashHit);
            }
        }

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        paletteHeight = rows * 20f + 2f;
    }

    // ── 배치 탭: 타임라인 편집 ──────────────────────────────────────────────

    private struct CueBar
    {
        public Rect rect;
        public int index;
        public float time;
    }

    private readonly List<CueBar> cueBars = new List<CueBar>();

    private struct PlacementTick
    {
        public float time;
        public EffectTiming timing;
        public int node;
        public string label;
    }

    /// <summary>
    /// 클릭이 붙을 수 있는 기준점. 시각은 타임라인 눈금과 같은 함수가 준다.
    /// 노드 칼 닿음(n′)은 마지막 노드를 뺀다 — impact와 같은 자리라 Impact가 이긴다.
    /// </summary>
    private List<PlacementTick> PlacementTicks()
    {
        var ticks = new List<PlacementTick>
        {
            new PlacementTick { time = StartTime(), timing = EffectTiming.PatternStart, node = -1, label = "start" }
        };

        float[] nodes = NodeTimes();
        for (int i = 0; i < nodes.Length; i++)
        {
            EffectTiming timing = i == nodes.Length - 1 ? EffectTiming.LastNode
                : i == 0 ? EffectTiming.FirstNode : EffectTiming.Node;
            ticks.Add(new PlacementTick { time = nodes[i], timing = timing, node = timing == EffectTiming.Node ? i : -1, label = $"n{i}" });
        }

        ticks.Add(new PlacementTick { time = 0f, timing = EffectTiming.Impact, node = -1, label = "impact" });

        if (target != null && !target.IsMash)
        {
            for (int i = 0; i < nodes.Length - 1; i++)
            {
                float time = NodeImpactTime(i, nodes);
                if (!float.IsNaN(time))
                    ticks.Add(new PlacementTick { time = time, timing = EffectTiming.NodeImpact, node = i, label = $"n{i}′" });
            }
        }

        return ticks;
    }

    private PlacementTick NearestTick(float time)
    {
        var ticks = PlacementTicks();
        var best = ticks[0];
        foreach (var tick in ticks)
            if (Mathf.Abs(tick.time - time) < Mathf.Abs(best.time - time)) best = tick;
        return best;
    }

    /// <summary>오프셋 붙이기 — 눈금 <see cref="SnapPixels"/> 안이면 0, 아니면 0.01초 반올림. <paramref name="free"/>면 붙지 않는다.</summary>
    private static float SnapOffset(float offset, float pxPerSecond, bool free)
    {
        if (!free && Mathf.Abs(offset) * pxPerSecond <= SnapPixels) return 0f;
        return Mathf.Round(offset * 100f) / 100f;
    }

    /// <summary>그 시각·기준에서 성립하는 조건으로 내린다(성립 못 하면 Always).</summary>
    private EffectCondition FitCondition(EffectCondition condition, EffectTiming timing, float time)
    {
        bool node = condition == EffectCondition.Matched || condition == EffectCondition.OffKey;

        if (timing == EffectTiming.NodeImpact)
            return node ? condition : EffectCondition.Always;

        if (node) return EffectCondition.Always;
        if (timing == EffectTiming.NodeHit || timing == EffectTiming.MashHit) return EffectCondition.Always;
        if (condition == EffectCondition.Parry && target.Attacker == Attacker.Enemy) return EffectCondition.Always;
        if (condition != EffectCondition.Always && time < LastNodeTime()) return EffectCondition.Always;
        return condition;
    }

    private void HandleTimelineInput(Rect rect, float min, float span)
    {
        Event e = Event.current;
        float pxPerSecond = rect.width / span;
        float TimeAt(float x) => min + (x - rect.x) / rect.width * span;

        // 막대를 끄는 중이면 타임라인 밖으로 나가도 계속 받는다.
        if (dragCue >= 0)
        {
            if (e.type == EventType.MouseDrag && e.button == 0)
            {
                DragCue(TimeAt(e.mousePosition.x) - dragGrab, pxPerSecond, e.shift, e.alt);   // 잡은 지점 유지(QA BUG-4)
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.MouseUp)
            {
                dragCue = -1;
                e.Use();
            }
            return;
        }

        if (!rect.Contains(e.mousePosition)) return;

        if (e.type == EventType.MouseDown)
        {
            int hit = HitBar(e.mousePosition, out CueBar bar);

            if (e.button == 1)
            {
                if (hit >= 0) ShowCueMenu(hit);
                e.Use();
                return;
            }

            if (e.button != 0) return;

            if (hit >= 0)
            {
                // 막대 잡기 — 선택 + 끌기 시작
                cueList.index = hit;
                ScrollToCue(hit);
                dragCue = hit;
                dragBarTime = bar.time;
                dragStartOffset = CueAt(hit).TimeOffset;
                dragStartCondition = CueAt(hit).Condition;
                dragGrab = TimeAt(e.mousePosition.x) - bar.time;
                t = bar.time;
                GUI.FocusControl(null);
            }
            else if (SelectedEntry() != null)
            {
                PlaceAt(TimeAt(e.mousePosition.x), pxPerSecond, e.alt);
            }
            else
            {
                t = TimeAt(e.mousePosition.x);
            }

            isPlaying = false;
            e.Use();
            Repaint();
        }
        else if (e.type == EventType.MouseDrag && e.button == 0)
        {
            t = TimeAt(e.mousePosition.x);
            isPlaying = false;
            e.Use();
            Repaint();
        }
    }

    private int dragCue = -1;
    private float dragBarTime;
    private float dragStartOffset;
    private float dragGrab;                       // 잡은 지점 − 막대 시작(시각)
    private EffectCondition dragStartCondition;   // 갈아타기 도중 강등돼도 원래 조건에서 다시 맞춘다(QA BUG-5)

    private int HitBar(Vector2 mouse, out CueBar hit)
    {
        // 나중에 그린 막대가 위에 있다 — 뒤에서부터 찾는다.
        for (int i = cueBars.Count - 1; i >= 0; i--)
        {
            var r = cueBars[i].rect;
            if (new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f).Contains(mouse))
            {
                hit = cueBars[i];
                return hit.index;
            }
        }

        hit = default;
        return -1;
    }

    /// <summary>
    /// 막대를 <paramref name="barTime"/>으로 옮긴다. 기본은 같은 기준 안에서 <c>timeOffset</c>만 바꾸고,
    /// <paramref name="retarget"/>(Shift)면 가장 가까운 기준으로 갈아탄다(D7).
    /// </summary>
    private void DragCue(float barTime, float pxPerSecond, bool retarget, bool free)
    {
        var element = cuesProperty.GetArrayElementAtIndex(dragCue);
        var cue = CueAt(dragCue);
        if (cue == null) return;

        if (retarget)
        {
            var tick = NearestTick(barTime);
            float offset = SnapOffset(barTime - tick.time, pxPerSecond, free);
            element.FindPropertyRelative("timing").enumValueIndex = (int)tick.timing;
            // 모든 노드(−1) NodeImpact 큐는 n′ 사이를 오가도 모든 노드로 남는다(QA BUG-5).
            bool keepAllNodes = cue.Timing == EffectTiming.NodeImpact && cue.NodeIndex < 0 && tick.timing == EffectTiming.NodeImpact;
            if (tick.node >= 0 && !keepAllNodes) element.FindPropertyRelative("nodeIndex").intValue = tick.node;
            element.FindPropertyRelative("timeOffset").floatValue = offset;
            element.FindPropertyRelative("condition").enumValueIndex =
                (int)FitCondition(dragStartCondition, tick.timing, tick.time + offset);

            // 다음 끌기 프레임이 갈아탄 기준에서 이어지게 한다.
            dragBarTime = tick.time + offset;
            dragStartOffset = offset;
            t = dragBarTime;
            return;
        }

        float reference = dragBarTime - dragStartOffset;   // 오프셋을 뺀 기준 시각
        float newOffset = SnapOffset(barTime - reference, pxPerSecond, free);
        element.FindPropertyRelative("timeOffset").floatValue = newOffset;
        t = reference + newOffset;
    }

    /// <summary>고른 원소를 <paramref name="time"/>에 놓는다(D6). 붙는 기준·노드·오프셋·조건을 정하고 큐를 끝에 추가한다.</summary>
    private void PlaceAt(float time, float pxPerSecond, bool free)
    {
        var entry = SelectedEntry();
        if (entry == null) return;

        var tick = NearestTick(time);
        float offset = SnapOffset(time - tick.time, pxPerSecond, free);

        var cue = entry.Cue.EditorClone();
        cue.EditorLink(entry.Id);
        cue.EditorPlace(tick.timing, tick.node, offset, FitCondition(entry.Cue.Condition, tick.timing, tick.time + offset));

        AppendCue(cue);
        t = tick.time + offset;
    }

    private void AddEventCue(EffectTiming timing)
    {
        var entry = SelectedEntry();
        if (entry == null) return;

        var cue = entry.Cue.EditorClone();
        cue.EditorLink(entry.Id);
        cue.EditorPlace(timing, -1, 0f, EffectCondition.Always);
        AppendCue(cue);
    }

    /// <summary>오른쪽 열을 그 큐 행까지 내린다 — 큐가 많으면 목록 끝이 창 밖이라 새로 놓은 큐가 안 보인다.</summary>
    private void ScrollToCue(int index) =>
        cueColumnScroll.y = Mathf.Max(0f, 22f + index * (EditorGUIUtility.singleLineHeight + 4f) - 60f);

    private void AppendCue(PatternEffectCue cue)
    {
        serialized.Update();
        int index = cuesProperty.arraySize;
        cuesProperty.InsertArrayElementAtIndex(index);
        cuesProperty.GetArrayElementAtIndex(index).boxedValue = cue;
        cueList.index = index;
        ScrollToCue(index);
        CommitStructure();
    }

    /// <summary>구조 변경(추가·삭제·복제)을 바로 기록한다 — GUI 밖(메뉴 콜백)에서도 불린다.</summary>
    private void CommitStructure()
    {
        if (serialized.ApplyModifiedProperties()) MarkDirty();
        ClearPreviewEffects();
        Repaint();
    }

    private void DeleteCue(int index)
    {
        serialized.Update();
        if (index < 0 || index >= cuesProperty.arraySize) return;

        cuesProperty.DeleteArrayElementAtIndex(index);
        cueList.index = Mathf.Min(index, cuesProperty.arraySize - 1);
        CommitStructure();
    }

    private void HandleDeleteKey()
    {
        Event e = Event.current;
        // 상세의 ObjectField 등에 포커스가 있으면 Delete는 그 참조를 비우는 키다 — 큐를 지우지 않는다(QA BUG-2).
        if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Delete || EditorGUIUtility.editingTextField || GUIUtility.keyboardControl != 0) return;
        if (cueList == null || cueList.index < 0 || cueList.index >= cuesProperty.arraySize) return;

        DeleteCue(cueList.index);
        e.Use();
    }

    private void ShowCueMenu(int index)
    {
        cueList.index = index;
        ScrollToCue(index);
        var cue = CueAt(index);
        var menu = new GenericMenu();

        menu.AddItem(new GUIContent("삭제"), false, () => DeleteCue(index));
        menu.AddItem(new GUIContent("복제"), false, () =>
        {
            serialized.Update();
            cuesProperty.InsertArrayElementAtIndex(index);   // index 자리의 사본이 index + 1에 생긴다
            cueList.index = index + 1;
            CommitStructure();
        });

        if (cue != null && cue.IsLinked)
            menu.AddItem(new GUIContent("연결 끊기"), false, () => SetLink(index, string.Empty));
        else
            menu.AddItem(new GUIContent("라이브러리 원소로 저장"), false, () => SaveCueAsEntry(index));

        menu.ShowAsContext();
    }

    private void SetLink(int index, string entryId)
    {
        serialized.Update();
        cuesProperty.GetArrayElementAtIndex(index).FindPropertyRelative("libraryEntryId").stringValue = entryId;
        CommitStructure();
    }

    /// <summary>큐를 라이브러리 원소로 저장하고 그 큐를 원소에 연결한다.</summary>
    private void SaveCueAsEntry(int index)
    {
        var cue = CueAt(index);
        if (cue == null || !cue.IsUsable) return;

        var entry = AppendEntry(EffectLibraryEntry.EditorCreate(cue));
        selectedEntryId = entry.Id;
        SetLink(index, entry.Id);
    }

    /// <summary>
    /// 상세 맨 위의 연결 표시. 연결돼 있고 원소가 있으면 true(= "무엇을" 필드 잠금).
    /// </summary>
    private bool DrawLinkHeader(SerializedProperty element, PatternEffectCue cue)
    {
        if (cue == null) return false;

        if (!cue.IsLinked)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("라이브러리 연결 없음 — 값을 이 큐에서 직접 고칩니다.", EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(!cue.IsUsable))
                {
                    if (GUILayout.Button("라이브러리 원소로 저장", EditorStyles.miniButton, GUILayout.Width(130f)))
                        SaveCueAsEntry(cueList.index);
                }
            }
            return false;
        }

        var entry = EnsureLibrary().Find(cue.LibraryEntryId);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (entry == null)
                EditorGUILayout.HelpBox("연결된 원소가 라이브러리에 없습니다 — 값은 이 큐에 남아 있습니다. 연결을 끊고 직접 고치세요.", MessageType.Warning);
            else
                EditorGUILayout.LabelField(
                    cue.EditorMatchesLibraryValues(entry.Cue)
                        ? $"[L] 라이브러리: {entry.Cue.Label}  (프리팹·소리·크기·배속·풀은 라이브러리에서 고칩니다)"
                        : $"[L] 라이브러리: {entry.Cue.Label}  ⚠ 어긋남 — 라이브러리 탭에서 '패턴에 반영'",
                    EditorStyles.miniBoldLabel);

            if (entry != null && GUILayout.Button("라이브러리에서 보기", EditorStyles.miniButtonLeft, GUILayout.Width(110f)))
            {
                selectedEntryId = entry.Id;
                tab = Tab.Library;
                ClearPreviewEffects();
            }

            if (GUILayout.Button("연결 끊기", entry != null ? EditorStyles.miniButtonRight : EditorStyles.miniButton, GUILayout.Width(70f)))
                element.FindPropertyRelative("libraryEntryId").stringValue = string.Empty;
        }

        return entry != null;
    }

    // ── 라이브러리 탭 ───────────────────────────────────────────────────────

    /// <summary>원소별 사용 현황(연결된 큐만 센다).</summary>
    private struct EntryUsage
    {
        public int patterns;
        public int cues;
        public int drift;
    }

    private Dictionary<string, EntryUsage> usage = new Dictionary<string, EntryUsage>();

    private void ScanUsage()
    {
        usage = new Dictionary<string, EntryUsage>();
        foreach (var pattern in templates)
        {
            if (pattern == null || pattern.EffectCues == null) continue;

            var seen = new HashSet<string>();
            foreach (var cue in pattern.EffectCues)
            {
                if (cue == null || !cue.IsLinked) continue;
                var entry = library.Find(cue.LibraryEntryId);
                if (entry == null) continue;

                usage.TryGetValue(entry.Id, out var u);
                u.cues++;
                if (seen.Add(entry.Id)) u.patterns++;
                if (!cue.EditorMatchesLibraryValues(entry.Cue)) u.drift++;
                usage[entry.Id] = u;
            }
        }
    }

    private int TotalDrift()
    {
        int total = 0;
        foreach (var u in usage.Values) total += u.drift;
        return total;
    }

    private void DrawLibraryTab()
    {
        var lib = EnsureLibrary();
        librarySerialized.Update();
        ScanUsage();

        // 고른 원소를 목록 선택에 맞춘다(팔레트·'라이브러리에서 보기'에서 넘어온 경우).
        int selectedIndex = -1;
        for (int i = 0; i < lib.Entries.Count; i++)
            if (lib.Entries[i] != null && lib.Entries[i].Id == selectedEntryId) selectedIndex = i;
        entryList.index = selectedIndex;

        if (target != null)
        {
            DrawPreview();
            DrawPreviewSettings();
            var (min, max) = ScrubRange();
            t = EditorGUILayout.Slider(new GUIContent("t", "고른 원소를 그 원소의 기본 배치(대개 Impact)에 띄워 본다 — 패턴은 '배치' 탭에서 고른 것"), t, min, max);
        }
        else
        {
            EditorGUILayout.HelpBox("배치 탭에서 패턴을 고르면 프리뷰가 뜹니다.", MessageType.None);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            int drift = TotalDrift();
            if (GUILayout.Button(drift > 0 ? $"저장 · 패턴에 반영 (어긋남 {drift})" : "저장 · 패턴에 반영", GUILayout.Width(200f)))
            {
                librarySerialized.ApplyModifiedProperties();
                SaveChanges();
                SyncLibraryToPatterns();
            }

            if (GUILayout.Button(new GUIContent("기존 큐에서 라이브러리 채우기",
                    "연결 안 된 큐를 (프리팹, 소리)로 묶어 원소를 만들고, 값이 같은 큐를 연결한다"), GUILayout.Width(200f)))
            {
                librarySerialized.ApplyModifiedProperties();
                FillLibraryFromCues();
                librarySerialized.Update();
            }

            GUILayout.FlexibleSpace();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Min(position.width * 0.45f, 460f))))
                entryList.DoLayoutList();

            using (new EditorGUILayout.VerticalScope())
                DrawEntryDetail();
        }

        if (librarySerialized.ApplyModifiedProperties()) MarkLibraryDirty();
    }

    private void DrawEntryRow(Rect rect, int index, bool active, bool focused)
    {
        var entry = EntryAt(index);
        if (entry == null) return;

        rect.y += 2f;
        rect.height = EditorGUIUtility.singleLineHeight;

        usage.TryGetValue(entry.Id, out var u);
        float w = rect.width;

        var color = GUI.color;
        if (!entry.Cue.IsUsable) GUI.color = new Color(1f, 1f, 1f, 0.45f);

        EditorGUI.LabelField(new Rect(rect.x, rect.y, w * 0.40f, rect.height), entry.Cue.Label);
        if (entry.Cue.Sfx != null) EditorGUI.LabelField(new Rect(rect.x + w * 0.40f, rect.y, w * 0.05f, rect.height), "♪");
        EditorGUI.LabelField(new Rect(rect.x + w * 0.45f, rect.y, w * 0.15f, rect.height), $"풀 {entry.Cue.PoolSize}");
        EditorGUI.LabelField(new Rect(rect.x + w * 0.60f, rect.y, w * 0.25f, rect.height), $"패턴 {u.patterns} · 큐 {u.cues}");

        if (u.drift > 0)
        {
            GUI.color = new Color(1f, 0.6f, 0.4f);
            EditorGUI.LabelField(new Rect(rect.x + w * 0.85f, rect.y, w * 0.15f, rect.height), $"⚠ {u.drift}");
        }

        GUI.color = color;
    }

    /// <summary>
    /// 원소 추가 — 새 id + 큐 이니셜라이저(크기·배속 1, 풀 2)를 그대로 쓴다.
    /// <c>InsertArrayElementAtIndex</c>는 앞 원소를 복사해 <b>id까지 같아지므로</b> 값 전체를 덮는다.
    /// </summary>
    private void AddEntry(ReorderableList list)
    {
        int index = entriesProperty.arraySize;
        entriesProperty.InsertArrayElementAtIndex(index);
        var entry = EffectLibraryEntry.EditorCreate(new PatternEffectCue());
        entriesProperty.GetArrayElementAtIndex(index).boxedValue = entry;
        list.index = index;
        selectedEntryId = entry.Id;
    }

    private void RemoveEntry(ReorderableList list)
    {
        var entry = EntryAt(list.index);
        if (entry != null && usage.TryGetValue(entry.Id, out var u) && u.cues > 0 &&
            !EditorUtility.DisplayDialog("원소 삭제",
                $"'{entry.Cue.Label}'에 연결된 큐가 {u.cues}개(패턴 {u.patterns}개) 있습니다.\n" +
                "지우면 그 큐들은 값을 그대로 든 채 '원소 없음'으로 남습니다(연결을 끊고 직접 고칠 수 있습니다).",
                "삭제", "취소"))
            return;

        entriesProperty.DeleteArrayElementAtIndex(list.index);
        list.index = -1;
        selectedEntryId = null;
        ClearPreviewEffects();
    }

    private void DrawEntryDetail()
    {
        int index = entryList.index;
        if (index < 0 || index >= entriesProperty.arraySize)
        {
            EditorGUILayout.HelpBox("원소를 고르면 상세가 여기 뜹니다.\n" +
                "'무엇을'(프리팹·소리·크기·배속·풀)은 연결된 모든 큐에 덮어써지고, '배치 기본값'은 놓을 때 한 번만 채워집니다.",
                MessageType.None);
            return;
        }

        var element = entriesProperty.GetArrayElementAtIndex(index).FindPropertyRelative("cue");
        var entry = EntryAt(index);

        using (var scope = new EditorGUILayout.ScrollViewScope(entryDetailScroll))
        {
            entryDetailScroll = scope.scrollPosition;

            EditorGUILayout.LabelField("무엇을 — 연결된 큐에 덮어씀", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(element.FindPropertyRelative("label"),
                new GUIContent("label", "원소 이름 — 팔레트에 뜨고, 놓을 때 큐 이름의 기본값이 된다(큐 이름은 큐가 소유)."));
            DrawWhatFields(element);
            EditorGUILayout.HelpBox(
                "풀 크기 = 이 프리팹을 미리 만들어 둘 수(PatternEffectDirector가 라이브러리 전체를 프리웜합니다). " +
                "동시에 떠 있을 수 있는 최대 개수로 잡으세요 — 모자라면 곡 도중 Instantiate(히치 = 판정 손실).",
                MessageType.None);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("배치 기본값 — 놓을 때 한 번 채움, 이후 패턴마다 수정", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(element.FindPropertyRelative("condition"),
                new GUIContent("condition", "그 시각에 성립 못 하면 놓을 때 Always로 내려간다."));
            DrawWhereFields(element, entry?.Cue);

            if (entry != null && usage.TryGetValue(entry.Id, out var u) && u.cues > 0)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField($"쓰는 패턴 ({u.patterns})", EditorStyles.boldLabel);
                foreach (var pattern in templates)
                {
                    if (pattern == null || pattern.EffectCues == null) continue;
                    bool uses = false;
                    foreach (var c in pattern.EffectCues)
                        if (c != null && c.LibraryEntryId == entry.Id) { uses = true; break; }
                    if (!uses) continue;

                    if (GUILayout.Button(pattern.name, EditorStyles.linkLabel))
                    {
                        tab = Tab.Place;
                        Select(pattern);
                    }
                }
            }
        }
    }

    // ── 반영 · 이관 ─────────────────────────────────────────────────────────

    /// <summary>
    /// 연결된 큐의 "무엇을" 필드를 원소 값으로 덮어쓴다(D3). Templates 전체, Undo 그룹 하나.
    /// 고치는 곳이 이 툴 하나라 정적 이벤트 배관(<c>BeatClipSync</c>) 없이 버튼이 직접 한다.
    /// </summary>
    private void SyncLibraryToPatterns()
    {
        if (serialized != null && serialized.targetObject != null) serialized.ApplyModifiedProperties();

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("이펙트 라이브러리 반영");

        int changed = 0, patterns = 0;
        foreach (var pattern in templates)
        {
            if (pattern == null || pattern.EffectCues == null) continue;

            bool touched = false;
            foreach (var cue in pattern.EffectCues)
            {
                if (cue == null || !cue.IsLinked) continue;
                var entry = library.Find(cue.LibraryEntryId);
                if (entry == null || cue.EditorMatchesLibraryValues(entry.Cue)) continue;

                if (!touched) Undo.RecordObject(pattern, "이펙트 라이브러리 반영");
                touched = true;
                cue.EditorApplyLibraryValues(entry.Cue);
                changed++;
            }

            if (!touched) continue;
            patterns++;
            EditorUtility.SetDirty(pattern);
            AssetDatabase.SaveAssetIfDirty(pattern);
        }

        Undo.CollapseUndoOperations(group);
        if (serialized != null && serialized.targetObject != null) serialized.Update();
        ClearPreviewEffects();

        Debug.Log($"[PatternEffectWindow] 이펙트 라이브러리 반영 — 패턴 {patterns}개, 큐 {changed}개.");
        ShowNotification(new GUIContent($"반영: 패턴 {patterns} · 큐 {changed}"));
    }

    /// <summary>풀 크기를 뺀 "무엇을" 값이 같은가(이관 묶음 판정 — 풀은 묶음 최댓값으로 맞춘다).</summary>
    private static bool SameExceptPool(PatternEffectCue a, PatternEffectCue b) =>
        a.Prefab == b.Prefab && a.Sfx == b.Sfx &&
        a.SfxVolume == b.SfxVolume && a.SfxPitch == b.SfxPitch && a.Scale == b.Scale && a.Speed == b.Speed;

    /// <summary>
    /// 기존 큐에서 라이브러리를 채운다(D8). 연결 안 된 큐를 (프리팹, 소리)로 묶고, 묶음마다 원소가 없으면
    /// 가장 많이 쓰인 값으로 만들되 풀 크기는 묶음 최댓값. 값이 같은(풀 제외) 큐만 연결한다.
    /// </summary>
    private void FillLibraryFromCues()
    {
        if (!EditorUtility.DisplayDialog("기존 큐에서 라이브러리 채우기",
                "Templates 전체의 연결 안 된 큐를 (프리팹, 소리)로 묶어 라이브러리 원소를 만들고,\n" +
                "값이 같은 큐(풀 크기 제외)를 연결합니다. 연결된 큐의 풀 크기는 원소 값(묶음 최댓값)으로 올라갑니다.",
                "진행", "취소"))
            return;

        if (serialized != null && serialized.targetObject != null) serialized.ApplyModifiedProperties();

        var groups = new Dictionary<(GameObject, AudioClip), List<(Pattern pattern, PatternEffectCue cue)>>();
        foreach (var pattern in templates)
        {
            if (pattern == null || pattern.EffectCues == null) continue;
            foreach (var cue in pattern.EffectCues)
            {
                if (cue == null || !cue.IsUsable || cue.IsLinked) continue;
                var key = (cue.Prefab, cue.Sfx);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<(Pattern, PatternEffectCue)>();
                list.Add((pattern, cue));
            }
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("기존 큐에서 이펙트 라이브러리 채우기");
        Undo.RecordObject(library, "기존 큐에서 이펙트 라이브러리 채우기");

        int created = 0, linked = 0, skipped = 0;
        var touched = new HashSet<Pattern>();

        foreach (var pair in groups)
        {
            var members = pair.Value;

            // 가장 많이 쓰인 값 묶음이 대표, 풀은 묶음 최댓값
            PatternEffectCue representative = members[0].cue;
            int bestCount = 0, maxPool = 0;
            foreach (var m in members)
            {
                maxPool = Mathf.Max(maxPool, m.cue.PoolSize);
                int count = 0;
                foreach (var other in members)
                    if (SameExceptPool(m.cue, other.cue)) count++;
                if (count > bestCount) { bestCount = count; representative = m.cue; }
            }

            int entryIndex = -1;
            for (int i = 0; i < library.Entries.Count; i++)
            {
                var existing = library.Entries[i];
                if (existing != null && existing.Cue.Prefab == pair.Key.Item1 && existing.Cue.Sfx == pair.Key.Item2) { entryIndex = i; break; }
            }

            if (entryIndex < 0)
            {
                AppendEntry(EffectLibraryEntry.EditorCreate(representative));
                entryIndex = library.Entries.Count - 1;
                created++;
            }

            // 기존 원소도 풀은 올리기만 한다 — 연결되는 큐의 풀이 줄면 안 된다(QA BUG-3).
            var entry = library.Entries[entryIndex];
            if (entry.Cue.PoolSize < maxPool)
            {
                librarySerialized.Update();
                entriesProperty.GetArrayElementAtIndex(entryIndex).FindPropertyRelative("cue.poolSize").intValue = maxPool;
                librarySerialized.ApplyModifiedProperties();
                entry = library.Entries[entryIndex];
            }

            foreach (var m in members)
            {
                if (!SameExceptPool(m.cue, entry.Cue)) { skipped++; continue; }

                if (touched.Add(m.pattern)) Undo.RecordObject(m.pattern, "기존 큐에서 이펙트 라이브러리 채우기");
                m.cue.EditorLink(entry.Id);
                m.cue.EditorApplyLibraryValues(entry.Cue);
                linked++;
            }
        }

        foreach (var pattern in touched)
        {
            EditorUtility.SetDirty(pattern);
            AssetDatabase.SaveAssetIfDirty(pattern);
        }

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        Undo.CollapseUndoOperations(group);

        if (serialized != null && serialized.targetObject != null) serialized.Update();
        ClearPreviewEffects();

        string message = $"원소 {created}개 생성 · 큐 {linked}개 연결 · 값이 달라 연결 안 한 큐 {skipped}개";
        Debug.Log($"[PatternEffectWindow] 기존 큐에서 라이브러리 채우기 — {message}.");
        EditorUtility.DisplayDialog("기존 큐에서 라이브러리 채우기", message, "확인");
    }
}
