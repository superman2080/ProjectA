using System.Collections.Generic;
using System.Linq;
using EnemySpace;
using PatternSpace;
using SliceSpace;
using SliceSpace.EditorTools;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <c>Pattern Studio › 키 세트</c> — 키 1~9의 베기를 배정한다(docs/KeySlashTool). 인스펙터를 열지 않는다.
///
/// <para>변주 하나 = <b>플레이어 클립 + 그에 대응하는 적 클립</b>. 플레이어 판정 임팩트(마지막 베기)와 적 임팩트(맞는 프레임)가
/// 같은 순간이다. 앞선 칼질은 <c>+ 임팩트 추가</c>로 찍고, <b>임팩트마다 절단면 하나</b>가 생긴다.</para>
///
/// <para>마크 편집은 <c>적용</c> 전까지 에셋을 안 건드린다 — <c>취소</c>하면 아무것도 남지 않는다.</para>
/// </summary>
public class KeySlashToolWindow : StudioPanel
{
    private const string DefaultSetPath = "Assets/04. Datas/KeySlash/KeySlashSet.asset";
    private const string DefaultPlayerPath = "Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab";
    private const string PlayerRigKey = "KeySlashTool.PlayerRig";
    private const float PreviewHeight = 300f;
    private const float ReuseThreshold = 15f;     // Mesh Slice Baker 감사 탭과 같은 기본값
    private const float PositionWeight = 60f;

    /// <summary>키패드 자리 = 칼이 끝나는 방향(Guide_KeySlashSet.md).</summary>
    private static readonly string[] Directions =
    {
        "우상 → 좌하", "위 → 아래", "좌상 → 우하",
        "오른쪽 → 왼쪽", "찌르기", "왼쪽 → 오른쪽",
        "우하 → 좌상", "아래 → 위", "좌하 → 우상",
    };

    private KeySlashSet set;
    private GameObject playerRig;
    private float duelDistance = 1.5f;   // 런타임 기본 간격(EnemyDirector.defaultDuelGap)과 같은 값

    // 기준 BPM — 라이브러리 탐색(FindAssets)은 한 번에 수십 ms라 OnGUI(프레임당 여러 번)에서 부르면 창이 끊긴다. 열 때 한 번 읽는다.
    private float referenceBpm = 120f;
    private bool duelFromScene;
    private List<EnemyDefinition> definitions = new List<EnemyDefinition>();
    private readonly HashSet<EnemyDefinition> excluded = new HashSet<EnemyDefinition>();
    private Vector2 scroll;

    // ── 마크 편집 세션(적용 전까지 에셋과 분리) ──
    private int editKey = -1;
    private int editIndex = -1;            // -1 = 새 변주(리스트 끝에 추가)
    private bool scrubEnemy;               // 스크러버가 적 클립 시간축을 움직이는가
    private int listMode;                  // 0 베기 · 1 방어(docs/KeyGuard) · 2 패리(docs/InputVariety)
    private bool guardMode => listMode != 0;   // 방어 패턴 쪽 변주(막기·패리) — 절단이 없다
    private bool parryMode => listMode == 2;
    private AnimationClip pClip, eClip;
    private float pStart, pEnd, pImpact, pSpeed = 1f, beats = KeySlashPlayback.DefaultBeats;
    private float pCounter;                // 패리 반격 마크(클립 절대 초, 0 = 없음 — 반격 = Impact)
    private float eStart, eEnd, eImpact, eSpeed = 1f;
    private readonly List<float> extras = new List<float>();

    // 검 경로 분석(docs/SlashPathAnalyzer) — 자동 임팩트 결과 한 줄과, 이 키 라벨이 붙은 후보 클립(FindAssets가 느려 키가 바뀔 때만 다시 찾는다).
    private string autoImpactMessage;
    private List<AnimationClip> candidates;
    private int candidatesKey = -1;

    // 절단 미리보기(유도 결과). 마크가 바뀌면 지운다.
    private SlicePlane[] previewCanonical;
    private float[] previewCutTimes;
    private readonly List<string> cutMessages = new List<string>();
    private readonly Dictionary<EnemyDefinition, int> pieceCounts = new Dictionary<EnemyDefinition, int>();

    private readonly ClipMarkPreview preview = new ClipMarkPreview();
    private readonly ClipMarkPreview.Actor[] actors = new ClipMarkPreview.Actor[2];

    private void OnEnable()
    {
        if (set == null)
        {
            set = AssetDatabase.LoadAssetAtPath<KeySlashSet>(DefaultSetPath);
            if (set == null)
            {
                string guid = AssetDatabase.FindAssets("t:KeySlashSet").FirstOrDefault();
                if (guid != null) set = AssetDatabase.LoadAssetAtPath<KeySlashSet>(AssetDatabase.GUIDToAssetPath(guid));
            }
        }

        string rigPath = EditorPrefs.GetString(PlayerRigKey, DefaultPlayerPath);
        playerRig = AssetDatabase.LoadAssetAtPath<GameObject>(rigPath);

        definitions = AssetDatabase.FindAssets("t:EnemyDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null && d.Prefab != null)
            .ToList();

        var library = BeatClipAssign.FindLibrary();
        if (library != null && library.ReferenceBpm > 0f) referenceBpm = library.ReferenceBpm;

        PullDuelDistance();
        EditorApplication.update += TickPreview;
    }

    private void OnDisable()
    {
        EditorApplication.update -= TickPreview;
        preview.Dispose();
    }

    private void PullDuelDistance()
    {
        var director = Object.FindObjectOfType<EnemyDirector>();
        duelFromScene = director != null;
        if (director != null) duelDistance = director.DefaultDuelGap;
    }

    /// <summary>지금 모드의 변주 리스트 — 베기 또는 방어(docs/KeyGuard).</summary>
    private List<KeySlashSet.Variant> Variants(int key) => listMode switch
    {
        1 => set.EditorGuardVariants(key),
        2 => set.EditorParryVariants(key),
        _ => set.EditorVariants(key),
    };

    private EnemyDefinition PreviewEnemy => definitions.FirstOrDefault(d => !excluded.Contains(d));

    // ─────────────────────────── 그리기 ───────────────────────────

    private void OnGUI()
    {
        DrawHeader();
        if (set == null) return;

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawEditor();
        DrawKeyList();
        EditorGUILayout.EndScrollView();
    }

    private void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            set = (KeySlashSet)EditorGUILayout.ObjectField("Key Slash Set", set, typeof(KeySlashSet), false);
            if (set == null && GUILayout.Button("새로 만들기", GUILayout.Width(80f))) set = CreateSet();
        }

        EditorGUI.BeginChangeCheck();
        playerRig = (GameObject)EditorGUILayout.ObjectField("플레이어 리그", playerRig, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck())
            EditorPrefs.SetString(PlayerRigKey, playerRig != null ? AssetDatabase.GetAssetPath(playerRig) : string.Empty);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(duelFromScene))
                duelDistance = Mathf.Max(EditorGUILayout.FloatField("결투 거리(m)", duelDistance), 0.1f);
            if (GUILayout.Button(duelFromScene ? "씬 값" : "씬에서 읽기", GUILayout.Width(80f))) PullDuelDistance();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PrefixLabel("굽을 적 정의");
            using (new EditorGUILayout.VerticalScope())
            {
                if (definitions.Count == 0) EditorGUILayout.LabelField("프리팹이 있는 EnemyDefinition이 없습니다.");
                foreach (var d in definitions)
                {
                    bool on = EditorGUILayout.ToggleLeft(d.name, !excluded.Contains(d));
                    if (on) excluded.Remove(d); else excluded.Add(d);
                }
            }
        }

        EditorGUILayout.Space();
    }

    private void DrawKeyList()
    {
        EditorGUILayout.LabelField("키 배정", EditorStyles.boldLabel);

        // 베기 / 방어 — 방어 = 방어 패턴(Attacker.Enemy)에서 키를 누르면 나가는 막기(docs/KeyGuard).
        // 패리 = 방어 패턴에서 정타 + Perfect로 누르면 나가는 튕겨내기 + 반격(docs/InputVariety).
        int mode = GUILayout.Toolbar(listMode, new[] { "베기", "방어 (방어 패턴)", "패리 (방어 · Perfect)" });
        if (mode != listMode) { listMode = mode; CloseEdit(); }
        if (listMode == 1) DrawDefaultGuard();
        if (parryMode) DrawDefaultParry();

        for (int key = 0; key < KeySlashSet.KeyCount; key++)
        {
            var variants = Variants(key);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"키 {key + 1}", EditorStyles.boldLabel, GUILayout.Width(50f));
                    EditorGUILayout.LabelField(Directions[key]);

                    if (variants.Count == 0)
                    {
                        if (guardMode) EditorGUILayout.LabelField(parryMode ? "(기본 패리)" : "(기본 방어 동작)", GUILayout.Width(110f));
                        if (GUILayout.Button("배정", GUILayout.Width(150f))) BeginEdit(key, -1);
                    }
                    else if (GUILayout.Button("+ 애니메이션 추가", GUILayout.Width(150f))) BeginEdit(key, -1);
                }

                for (int i = 0; i < variants.Count; i++)
                {
                    var v = variants[i];
                    bool editing = editKey == key && editIndex == i;

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Space(56f);
                        EditorGUILayout.LabelField(editing ? $"#{i}  (편집 중)" : $"#{i}  {Summary(v)}");

                        if (GUILayout.Button("편집", GUILayout.Width(60f))) BeginEdit(key, i);
                        if (GUILayout.Button("해제", GUILayout.Width(60f)))
                        {
                            RemoveVariant(key, i);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }
    }

    /// <summary>방어 변주가 없는 키가 쓰는 막기. 클립 전체 · 1박 · 배속 1로 넣는다(Impact 없음 = 입력 순간이 막는 순간).</summary>
    private void DrawDefaultGuard()
    {
        var guard = set.EditorDefaultGuardClip;
        var clip = (AnimationClip)EditorGUILayout.ObjectField("기본 방어 동작", guard.Clip, typeof(AnimationClip), false);
        if (clip == guard.Clip) return;

        Undo.RecordObject(set, "Key Guard Default");
        if (clip != null) guard.EditorAssign(clip, 0f, clip.length, 0f, 1f, KeySlashPlayback.DefaultBeats);
        else guard.EditorAssign(null, 0f, 0f, 0f, 1f, 0f);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);
    }

    /// <summary>
    /// 패리 변주가 없는 키가 쓰는 세트 기본 패리(docs/InputVariety D8). 마크(Impact · 반격)가 필요해 KeySlashSet 인스펙터의 <c>defaultParryVariant</c>에서 편집한다.
    /// </summary>
    private void DrawDefaultParry()
    {
        var parry = set.EditorDefaultParryVariant;
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("기본 패리", parry.clip?.Clip != null ? Summary(parry) : "없음 — 패리 변주가 없는 키는 막기로 폴백");
            if (GUILayout.Button("인스펙터에서 편집", GUILayout.Width(120f))) Selection.activeObject = set;
        }
    }

    private string Summary(KeySlashSet.Variant v)
    {
        var c = v.clip;
        string player = c?.Clip != null
            ? $"{c.Clip.name}  S {c.StartOffset:0.000} I {c.ImpactTime:0.000} E {c.StartOffset + c.ResolvedDuration:0.000} x{c.RawSpeed:0.##} · {(c.Beats > 0f ? c.Beats : KeySlashPlayback.DefaultBeats):0.##}박"
            : "(클립 없음)";
        string enemy = v.HasEnemyClip ? v.enemyClip.Clip.name : "적 클립 없음";
        int extra = c != null ? MeshSliceBakerWindow.CutTimes(c).Count - 1 : 0;
        string cuts = v.HasBladePlanes
            ? $"절단 {string.Join("/", (v.definitionCuts ?? new List<KeySlashSet.DefinitionCut>()).Where(d => d?.definition != null).Select(d => $"{d.definition.name} {d.planes?.Length ?? 0}면"))}"
            : "절단 미굽힘";
        if (parryMode) return $"{player} 반격 {v.CounterImpact:0.000}  ↔  {(v.HasEnemyClip ? v.enemyClip.Clip.name : "세트 기본 맞는 동작")}";
        if (guardMode) return $"{player}  ↔  {(v.HasEnemyClip ? v.enemyClip.Clip.name : "적 합 그대로")}";
        return $"{player}  ↔  {enemy}   임팩트 1+{Mathf.Max(extra, 0)}   {cuts}";
    }

    // ─────────────────────────── 마크 편집 ───────────────────────────

    private void BeginEdit(int key, int index)
    {
        editKey = key;
        editIndex = index;
        scrubEnemy = false;
        extras.Clear();
        ClearCutPreview();
        autoImpactMessage = null;

        var v = index >= 0 ? Variants(key)[index] : null;
        if (v != null && v.clip != null)
        {
            var c = v.clip;
            pClip = c.Clip;
            pStart = c.StartOffset;
            pEnd = c.StartOffset + c.ResolvedDuration;
            pImpact = c.ImpactTime;
            pSpeed = c.RawSpeed > 0f ? c.RawSpeed : 1f;
            beats = c.Beats > 0f ? c.Beats : KeySlashPlayback.DefaultBeats;
            extras.AddRange(c.EditorExtraImpactTimes);
            pCounter = v.counterImpact;
        }
        else
        {
            pClip = null; pStart = pEnd = pImpact = pCounter = 0f; pSpeed = 1f; beats = KeySlashPlayback.DefaultBeats;
        }

        if (v != null && v.enemyClip != null && v.enemyClip.Clip != null)
        {
            var e = v.enemyClip;
            eClip = e.Clip;
            eStart = e.StartOffset;
            eEnd = e.StartOffset + e.ResolvedDuration;
            eImpact = e.ImpactTime;
            eSpeed = e.RawSpeed > 0f ? e.RawSpeed : 1f;
        }
        else
        {
            eClip = null; eStart = eEnd = eImpact = 0f; eSpeed = 1f;
        }

        preview.Scrub = pImpact > 0f ? pImpact : pStart;
        preview.Playing = false;
    }

    private void CloseEdit()
    {
        editKey = -1;
        editIndex = -1;
        ClearCutPreview();
    }

    private void ClearCutPreview()
    {
        previewCanonical = null;
        previewCutTimes = null;
        cutMessages.Clear();
        pieceCounts.Clear();
    }

    private void DrawEditor()
    {
        if (editKey < 0) return;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string what = editIndex >= 0 ? $"변주 #{editIndex}" : $"변주 #{Variants(editKey).Count} (새로 추가)";
                EditorGUILayout.LabelField($"마크 편집 — 키 {editKey + 1} ({Directions[editKey]}) · {(parryMode ? "패리 " : guardMode ? "방어 " : "")}{what}", EditorStyles.boldLabel);
                if (GUILayout.Button("취소", GUILayout.Width(60f))) { CloseEdit(); return; }
            }

            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                var newP = (AnimationClip)EditorGUILayout.ObjectField("플레이어 클립", pClip, typeof(AnimationClip), false);
                if (newP != pClip) SetPlayerClip(newP);
            }
            DrawCandidates();
            using (new EditorGUILayout.HorizontalScope())
            {
                var newE = (AnimationClip)EditorGUILayout.ObjectField(parryMode ? "튕겨나며 맞는 적" : guardMode ? "막히는 적 공격" : "적 클립", eClip, typeof(AnimationClip), false);
                if (newE != eClip) { eClip = newE; FillDefaults(eClip, out eStart, out eEnd, out eImpact, out eSpeed); }
            }
            if (EditorGUI.EndChangeCheck()) ClearCutPreview();

            if (pClip == null)
            {
                EditorGUILayout.HelpBox("플레이어 클립을 지정하세요.", MessageType.Info);
                return;
            }

            DrawPreviewAndScrubber();

            EditorGUI.BeginChangeCheck();
            if (scrubEnemy) DrawEnemyMarks(); else DrawPlayerMarks();
            if (EditorGUI.EndChangeCheck()) ClearCutPreview();

            DrawValidation();
            if (!guardMode) DrawCutSection();   // 막기는 절단이 없다

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(pEnd <= pStart))
                {
                    if (GUILayout.Button("적용", GUILayout.Height(26f))) { Apply(bake: false); GUIUtility.ExitGUI(); }

                    if (!guardMode)
                        using (new EditorGUI.DisabledScope(!CanBake(out _)))
                            if (GUILayout.Button("적용 + 굽기", GUILayout.Height(26f))) { Apply(bake: true); GUIUtility.ExitGUI(); }
                }

                if (GUILayout.Button("취소", GUILayout.Width(80f), GUILayout.Height(26f))) CloseEdit();
            }

            if (!guardMode && !CanBake(out string why)) EditorGUILayout.LabelField($"굽기 불가: {why}", EditorStyles.miniLabel);
        }

        EditorGUILayout.Space();
    }

    private void SetPlayerClip(AnimationClip clip)
    {
        pClip = clip;
        FillDefaults(pClip, out pStart, out pEnd, out pImpact, out pSpeed);
        pCounter = 0f;
        extras.Clear();
        autoImpactMessage = null;
    }

    /// <summary>
    /// 이 키 방향으로 분석된 클립(라벨 <c>SlashKey{N}</c>) 중에서 고른다 — 클립 칸에 꽂을 뿐 배정·저장은 <c>적용</c>이 한다.
    /// 라벨은 <c>Pattern Studio › 1 클립 준비</c>의 분석이나 여기 <c>자동 임팩트</c>가 단다.
    /// </summary>
    private void DrawCandidates()
    {
        if (candidates == null || candidatesKey != editKey)
        {
            candidates = SlashPathAnalyzer.Candidates(editKey + 1);
            candidatesKey = editKey;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (candidates.Count == 0)
                EditorGUILayout.LabelField($"후보 (키 {editKey + 1})", "없음 — Pattern Studio › 1 클립 준비로 폴더를 분석하세요.", EditorStyles.miniLabel);
            else
            {
                var names = new string[candidates.Count + 1];
                names[0] = $"고르기… ({candidates.Count}개)";
                for (int i = 0; i < candidates.Count; i++)
                    names[i + 1] = candidates[i].name + (SlashPathAnalyzer.IsMultiLabeled(candidates[i]) ? " (다단)" : string.Empty);

                int pick = EditorGUILayout.Popup($"후보 (키 {editKey + 1})", 0, names);
                if (pick > 0 && candidates[pick - 1] != pClip)
                {
                    SetPlayerClip(candidates[pick - 1]);
                    ClearCutPreview();
                }
            }

            if (GUILayout.Button("새로고침", GUILayout.Width(70f))) candidates = null;
        }
    }

    /// <summary>지금 플레이어 클립을 분석해 편집 중 값(판정 임팩트 · 추가 임팩트)만 채운다. 저장은 기존 <c>적용</c>.</summary>
    private void AutoImpact()
    {
        var report = SlashPathAnalyzer.AnalyzeOne(pClip);
        autoImpactMessage = SlashPathAnalyzer.Summary(report, editKey + 1);
        candidates = null; // 라벨이 바뀌었을 수 있다.

        if (report == null || !report.Ok || !report.Result.HasSwing) return;
        pImpact = report.Result.Impact;
        extras.Clear();
        extras.AddRange(report.Result.Extras);
        preview.Playing = false;
        preview.Scrub = pImpact;
        ClearCutPreview();
    }

    private static void FillDefaults(AnimationClip clip, out float start, out float end, out float impact, out float speed)
    {
        start = 0f;
        end = clip != null ? clip.length : 0f;
        impact = 0f;
        speed = 1f;
    }

    // 적 임팩트가 맞춰지는 플레이어 프레임 — 패리는 반격 마크(적이 반격에 맞는다), 그 외 판정 임팩트.
    private float PlayerAnchor => parryMode && pCounter > ImpactOr(pImpact, pStart) ? pCounter : ImpactOr(pImpact, pStart);

    private float EnemyTime(float playerTime) =>
        ImpactOr(eImpact, eStart) + (playerTime - PlayerAnchor) * (eSpeed / Mathf.Max(pSpeed, 0.01f));

    private float PlayerTime(float enemyTime) =>
        PlayerAnchor + (enemyTime - ImpactOr(eImpact, eStart)) * (pSpeed / Mathf.Max(eSpeed, 0.01f));

    private static float ImpactOr(float impact, float start) => impact > 0f ? impact : start;

    private void DrawPreviewAndScrubber()
    {
        var enemyDef = PreviewEnemy;

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("시간축", GUILayout.Width(60f));
            bool toEnemy = GUILayout.Toggle(scrubEnemy, scrubEnemy ? "적 클립 (적 마크 편집)" : "플레이어 클립 (플레이어 마크 편집)", "Button");
            if (toEnemy != scrubEnemy && (!toEnemy || eClip != null))
            {
                // 같은 순간을 유지한 채 축만 바꾼다.
                preview.Scrub = toEnemy ? EnemyTime(preview.Scrub) : PlayerTime(preview.Scrub);
                scrubEnemy = toEnemy;
                preview.Playing = false;
            }
        }

        float playerTime = scrubEnemy ? PlayerTime(preview.Scrub) : preview.Scrub;
        float enemyTime = scrubEnemy ? preview.Scrub : EnemyTime(preview.Scrub);

        actors[0] = new ClipMarkPreview.Actor
        {
            Prefab = playerRig, Clip = pClip, Time = playerTime,
            Position = Vector3.zero, Rotation = Quaternion.identity
        };
        actors[1] = new ClipMarkPreview.Actor
        {
            Prefab = enemyDef != null ? enemyDef.Prefab : null, Clip = eClip, Time = enemyTime,
            Position = Vector3.forward * duelDistance, Rotation = Quaternion.Euler(0f, 180f, 0f)
        };

        if (preview.DrawView(PreviewHeight, actors, "플레이어 리그를 지정하면 포즈가 보입니다.")) Repaint();
        DrawPlaneOverlay();

        if (scrubEnemy && eClip != null) preview.DrawScrubber(eClip, eStart, eImpact, eEnd);
        else preview.DrawScrubber(pClip, pStart, pImpact, pEnd, extras);
    }

    private void DrawPlayerMarks()
    {
        var marks = new ClipMarkEditor.Marks(pStart, pImpact, pEnd);
        bool auto = false;
        ClipMarkEditor.DrawButtons(ref marks, preview.Scrub, impactLabel: "Impact (판정·마지막 베기)", extraButtons: () =>
        {
            if (GUILayout.Button("+ 임팩트 추가")) { extras.Add(preview.Scrub); extras.Sort(); }
            if (GUILayout.Button("자동 임팩트")) auto = true;
        });
        pStart = marks.Start; pImpact = marks.Impact; pEnd = marks.End;
        if (auto) { AutoImpact(); GUIUtility.ExitGUI(); }
        if (!string.IsNullOrEmpty(autoImpactMessage)) EditorGUILayout.HelpBox(autoImpactMessage, MessageType.None);

        ClipMarkEditor.DrawFields(ref marks, pClip.length, impactLabel: "판정 임팩트 (clip s)");
        pStart = marks.Start; pImpact = marks.Impact; pEnd = marks.End;
        pSpeed = Mathf.Max(EditorGUILayout.FloatField("저작 배속", pSpeed), 0.01f);

        using (new EditorGUILayout.HorizontalScope())
        {
            beats = Mathf.Max(Mathf.Round(EditorGUILayout.FloatField("박 수", beats) * 4f) / 4f, 0.25f);

            float bpm = referenceBpm;
            float seconds = Mathf.Max(pEnd - pStart, 0f);
            float window = beats * 60f / bpm;
            float speed = Mathf.Max(pSpeed, seconds / Mathf.Max(window, 0.0001f));
            EditorGUILayout.LabelField($"{bpm:0} BPM에서 배속 x{speed:0.00} (다음 노트가 더 가까우면 더 빨라진다)", EditorStyles.miniLabel);
        }

        // 패리 — Impact = 튕겨내기(접촉), 반격 마크 = 반격 칼이 닿는 프레임(적 클립 임팩트가 여기 맞는다, docs/InputVariety D6).
        if (parryMode)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                pCounter = Mathf.Clamp(EditorGUILayout.FloatField("반격 마크 (clip s, 0 = Impact)", pCounter), 0f, pClip.length);
                if (GUILayout.Button("지금 프레임", GUILayout.Width(80f))) pCounter = preview.Scrub;
                if (pCounter > 0f && GUILayout.Button("이동", GUILayout.Width(44f))) { preview.Playing = false; preview.Scrub = pCounter; }
            }
            if (pCounter > 0f && pCounter <= ImpactOr(pImpact, pStart))
                EditorGUILayout.HelpBox("반격 마크가 Impact(튕겨내기) 이전이라 무시됩니다 — 반격 = Impact.", MessageType.Warning);
        }

        EditorGUILayout.LabelField("추가 임팩트 (앞선 칼질 — 판정 임팩트보다 앞이어야 한다)");
        for (int i = 0; i < extras.Count; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                extras[i] = Mathf.Clamp(EditorGUILayout.FloatField($"  [{i}]", extras[i]), 0f, pClip.length);
                if (GUILayout.Button("이동", GUILayout.Width(44f))) { preview.Playing = false; preview.Scrub = extras[i]; }
                if (GUILayout.Button("x", GUILayout.Width(24f))) { extras.RemoveAt(i); GUIUtility.ExitGUI(); }
            }
        }
        if (extras.Count == 0) EditorGUILayout.LabelField("  (없음)", EditorStyles.miniLabel);
    }

    private void DrawEnemyMarks()
    {
        var marks = new ClipMarkEditor.Marks(eStart, eImpact, eEnd);
        ClipMarkEditor.DrawButtons(ref marks, preview.Scrub, "적 ", "임팩트 (맞는 프레임)");
        ClipMarkEditor.DrawFields(ref marks, eClip.length, "적 ", "임팩트 (clip s)");
        eStart = marks.Start; eImpact = marks.Impact; eEnd = marks.End;
        eSpeed = Mathf.Max(EditorGUILayout.FloatField("적 저작 배속", eSpeed), 0.01f);
    }

    private void DrawValidation()
    {
        ClipMarkEditor.DrawRangeWarnings(new ClipMarkEditor.Marks(pStart, pImpact, pEnd), "판정 임팩트");
        if (pImpact > 0f && extras.Any(t => t >= pImpact || t <= pStart))
            EditorGUILayout.HelpBox("판정 임팩트 뒤(또는 Start 앞)의 추가 임팩트는 절단에서 빠집니다 — 판정 임팩트가 마지막 베기입니다.", MessageType.Warning);

        if (parryMode && eClip == null)
            EditorGUILayout.HelpBox("적 클립이 없으면 적은 세트 기본 맞는 동작(defaultEnemyClip)으로 튕겨납니다. 반격 대미지는 그대로 들어갑니다.", MessageType.Info);
        else if (guardMode && eClip == null)
            EditorGUILayout.HelpBox("적 공격이 없으면 적은 그 노드의 적 합을 그대로 재생합니다.", MessageType.Info);
        else if (guardMode && eImpact <= 0f)
            EditorGUILayout.HelpBox("적 임팩트(칼이 막기에 닿는 프레임)가 없습니다 — 트림 시작이 닿는 순간으로 쓰입니다.", MessageType.Warning);
        else if (eClip == null)
            EditorGUILayout.HelpBox("적 클립이 없으면 적은 패턴의 EnemyHit / EnemyDeath로 반응하고 절단을 굽을 수 없습니다.", MessageType.Info);
        else if (eImpact <= 0f)
            EditorGUILayout.HelpBox("적 임팩트(맞는 프레임)가 없습니다 — 트림 시작이 맞는 순간으로 쓰입니다. 시간축을 '적 클립'으로 바꿔 찍으세요.", MessageType.Warning);
        else if (eEnd <= eStart)
            EditorGUILayout.HelpBox("적 End가 적 Start보다 뒤여야 합니다.", MessageType.Warning);
    }

    // ─────────────────────────── 절단 ───────────────────────────

    private bool CanBake(out string reason)
    {
        reason = null;
        if (eClip == null) reason = "적 클립이 없습니다.";
        else if (pImpact <= 0f) reason = "판정 임팩트가 없습니다.";
        else if (playerRig == null) reason = "플레이어 리그가 없습니다.";
        else if (PreviewEnemy == null) reason = "굽을 적 정의가 없습니다.";
        return reason == null;
    }

    private void DrawCutSection()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("절단 (임팩트마다 한 면)", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!CanBake(out _)))
            if (GUILayout.Button("절단 미리보기 (면 유도 + 조각 수)")) RunCutPreview();

        if (previewCanonical != null)
        {
            EditorGUILayout.LabelField($"면 {previewCanonical.Length}개 — 임팩트 {string.Join(", ", previewCutTimes.Select(t => t.ToString("0.000")))}s");

            for (int i = 1; i < previewCanonical.Length; i++)
            {
                SliceMatch.Compare(previewCanonical[i - 1], previewCanonical[i], out float angle, out float offset);
                string warn = angle < 10f && offset < 0.05f ? "  ← 거의 겹침(얇은 조각)" : "";
                EditorGUILayout.LabelField($"  면 {i - 1} ↔ {i}: {angle:0}° · {offset * 100f:0}cm{warn}", EditorStyles.miniLabel);
            }

            foreach (var pair in pieceCounts)
                EditorGUILayout.LabelField($"  {pair.Key.name}: 예상 조각 {(pair.Value >= 0 ? pair.Value.ToString() : "?")}개", EditorStyles.miniLabel);
        }

        foreach (var m in cutMessages) EditorGUILayout.HelpBox(m, MessageType.Warning);
    }

    private ClipAlignment DraftPlayer()
    {
        var a = new ClipAlignment();
        a.EditorAssign(pClip, pStart, Mathf.Max(pEnd - pStart, 0f), pImpact, pSpeed, beats);
        a.EditorSetExtraImpacts(extras.ToArray());
        return a;
    }

    private ClipAlignment DraftEnemy()
    {
        if (eClip == null) return new ClipAlignment();
        var a = new ClipAlignment();
        a.EditorAssign(eClip, eStart, Mathf.Max(eEnd - eStart, 0f), eImpact, eSpeed);
        return a;
    }

    private void RunCutPreview()
    {
        ClearCutPreview();

        var player = DraftPlayer();
        var enemy = DraftEnemy();

        foreach (var def in definitions.Where(d => !excluded.Contains(d)))
        {
            var messages = new List<string>();
            bool ok = MeshSliceBakerWindow.TryDeriveImpactPlanes(playerRig, def.Prefab, player, enemy, duelDistance,
                out var meshLocal, out var canonical, out var times, messages);

            foreach (var m in messages) cutMessages.Add($"{def.name}: {m}");
            if (!ok) { pieceCounts[def] = -1; continue; }

            // 프리뷰 오버레이·면 사이 각도는 첫 정의(프리뷰 적) 기준이다.
            if (previewCanonical == null)
            {
                previewCanonical = canonical;
                previewCutTimes = times;
            }

            pieceCounts[def] = MeshSliceBakerWindow.CountPieces(def, meshLocal, enemy);
        }
    }

    /// <summary>유도된 면을 프리뷰의 적 루트 기준으로 그린다(canonical = 적 루트 로컬, 프리뷰 배치가 표준 결투 배치와 같다).</summary>
    private void DrawPlaneOverlay()
    {
        if (previewCanonical == null || Event.current.type != EventType.Repaint) return;

        var enemy = preview.Instance(1);
        if (enemy == null) return;

        var root = enemy.transform;
        Vector3 bodyCenter = root.position + Vector3.up;

        Handles.BeginGUI();
        for (int i = 0; i < previewCanonical.Length; i++)
        {
            var p = previewCanonical[i];
            Vector3 normal = root.TransformDirection(p.normal).normalized;
            Vector3 point = root.TransformPoint(p.PointOnPlane);
            var world = SlicePlane.FromPointNormal(point, normal);

            world.GetTangentBasis(out Vector3 tangent, out Vector3 bitangent);
            Vector3 center = bodyCenter - normal * world.SignedDistance(bodyCenter);
            const float extent = 0.8f;

            var pts = new Vector3[5];
            bool visible = true;
            Vector3[] corners =
            {
                center + (tangent + bitangent) * extent, center + (tangent - bitangent) * extent,
                center + (-tangent - bitangent) * extent, center + (-tangent + bitangent) * extent,
            };
            for (int c = 0; c < 4 && visible; c++)
            {
                visible = preview.WorldToGui(corners[c], out Vector2 g);
                pts[c] = g;
            }
            if (!visible) continue;
            pts[4] = pts[0];

            bool last = i == previewCanonical.Length - 1;
            Handles.color = last ? new Color(0.3f, 0.9f, 1f, 0.95f) : new Color(1f, 0.85f, 0.2f, 0.95f);
            Handles.DrawAAPolyLine(last ? 3f : 2f, pts);
        }
        Handles.EndGUI();
    }

    // ─────────────────────────── 저장 ───────────────────────────

    private void Apply(bool bake)
    {
        var variants = Variants(editKey);

        Undo.RecordObject(set, bake ? "Key Slash Assign + Bake" : "Key Slash Assign");

        KeySlashSet.Variant variant;
        if (editIndex >= 0 && editIndex < variants.Count) variant = variants[editIndex];
        else
        {
            variant = new KeySlashSet.Variant();
            variants.Add(variant);
            editIndex = variants.Count - 1;
        }

        // 절단면을 정하는 값이 바뀌었으면 예전 면은 낡았다 — 굽기 없이 적용해도 남기지 않는다(QA BUG-3).
        bool cutsStale = !bake && variant.HasBladePlanes && CutInputsChanged(variant);

        variant.clip ??= new ClipAlignment();
        variant.clip.EditorAssign(pClip, pStart, Mathf.Max(pEnd - pStart, 0f), pImpact, pSpeed, beats);
        variant.clip.EditorSetExtraImpacts(extras.ToArray());

        variant.enemyClip ??= new ClipAlignment();
        if (eClip != null) variant.enemyClip.EditorAssign(eClip, eStart, Mathf.Max(eEnd - eStart, 0f), eImpact, eSpeed);
        else variant.enemyClip = new ClipAlignment();

        variant.counterImpact = parryMode ? pCounter : 0f;

        if (bake) BakeVariant(variant, editKey, editIndex);
        else if (cutsStale)
        {
            variant.ClearCuts();
            Debug.LogWarning($"[KeySlashTool] 키 {editKey + 1} 변주 #{editIndex}: 클립·임팩트가 바뀌어 예전 절단면을 지웠습니다. " +
                             "'적용 + 굽기'로 다시 구우세요(그 전까지는 패턴의 절단으로 폴백합니다).", set);
        }

        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);

        Debug.Log($"[KeySlashTool] 키 {editKey + 1} 변주 #{editIndex} 저장 — {pClip.name} ↔ {(eClip != null ? eClip.name : "적 클립 없음")}" +
                  (bake ? $", 절단 {variant.bladePlanes?.Length ?? 0}면" : ""), set);

        CloseEdit();
    }

    /// <summary>
    /// 정의마다 면을 유도하고(리그마다 골반·렌더러가 달라 면이 다르다) 세트를 굽는다. 같은 면들로 이미 구운 세트가 있으면 재사용한다(D13).
    /// 변주에는 첫 정의의 canonical 면을 남긴다 — 런타임은 정의마다 가장 가까운 세트를 고른다.
    /// </summary>
    private void BakeVariant(KeySlashSet.Variant variant, int key, int index)
    {
        var targets = definitions.Where(d => !excluded.Contains(d)).ToList();
        var (baked, reused) = BakeCuts(variant, variant.enemyClip, playerRig, targets, duelDistance, $"Key{key + 1}_{index}");
        Debug.Log($"[KeySlashTool] 키 {key + 1} 변주 #{index} 절단 — 굽기 {baked} · 재사용 {reused} / 정의 {targets.Count}", set);
    }

    /// <summary>
    /// 변주 하나의 절단면을 정의마다 유도하고, 같은 면으로 구운 세트가 없으면 굽는다. 결과 면은 변주에 쓴다.
    /// <b>키 세트 변주와 콤보 변주(Pattern Studio › 4 절단)가 이 함수 하나를 부른다</b> — 굽기·재사용 규칙이 한 벌이다.
    /// </summary>
    /// <param name="enemy">굽기 포즈로 쓸 적 클립(맞는 동작). 콤보 변주는 비어 있으면 세트의 기본 반응을 넘긴다.</param>
    /// <param name="setSuffix">새로 굽는 세트 이름 꼬리(<c>{정의}_{꼬리}</c>).</param>
    public static (int baked, int reused) BakeCuts(KeySlashSet.Variant variant, ClipAlignment enemy, GameObject playerRig,
                                                  IList<EnemyDefinition> targets, float duelDistance, string setSuffix)
    {
        var player = variant.clip;
        SlicePlane[] stored = null;
        var cuts = new List<KeySlashSet.DefinitionCut>();
        int baked = 0, reused = 0;

        try
        {
            for (int i = 0; i < targets.Count; i++)
            {
                var def = targets[i];
                EditorUtility.DisplayProgressBar("절단 굽기", $"{def.name} 절단 굽기", (float)i / targets.Count);

                var messages = new List<string>();
                if (!MeshSliceBakerWindow.TryDeriveImpactPlanes(playerRig, def.Prefab, player, enemy, duelDistance,
                        out var meshLocal, out var canonical, out _, messages))
                {
                    Debug.LogWarning($"[KeySlashTool] {def.name}: 면을 유도하지 못했습니다 — {string.Join(" / ", messages)}", def);
                    continue;
                }

                stored ??= canonical;
                cuts.Add(new KeySlashSet.DefinitionCut { definition = def, planes = canonical });

                var existing = def.DeathSliceSets?.FirstOrDefault(s =>
                    s != null && s.HasBakedBladePlane && SliceMatch.ScoreSet(canonical, s.MatchPlanes, PositionWeight) <= ReuseThreshold);
                if (existing != null)
                {
                    reused++;
                    Debug.Log($"[KeySlashTool] {def.name}: 같은 면으로 구운 '{existing.name}'을 재사용합니다.", existing);
                    continue;
                }

                string setName = $"{def.name}_{setSuffix}".Replace(" ", "");
                var sliceSet = MeshSliceBakerWindow.BakeForPlanes(def, meshLocal, canonical, enemy, setName, out string error);
                if (sliceSet == null) Debug.LogError($"[KeySlashTool] {def.name}: 굽기 실패 — {error}", def);
                else baked++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        // 정의마다 면을 따로 남긴다 — 리그가 다르면 같은 칼질도 면 수부터 다르다(QA BUG-1).
        // 유도가 전부 실패하면 예전 면도 지운다(낡은 면이 남으면 엉뚱한 세트가 뽑힌다, BUG-3).
        variant.ClearCuts();
        if (stored != null)
        {
            variant.bladePlanes = stored;
            variant.definitionCuts.AddRange(cuts);
        }
        return (baked, reused);
    }

    /// <summary>
    /// 콤보 전체 칼질의 면(docs/ComboAllCuts) — 노드마다 그 변주의 플레이어 클립 · 맞는 동작 · 그 노드 끝 순간의 간격으로
    /// 칼질 묶음을 만들어 한 벌로 유도하고(마지막 노드 포즈에서 굽는다), 재사용/굽기 규칙은 <see cref="BakeCuts"/>와 같다.
    /// 결과는 <c>pattern.comboAllCuts</c>에 정의별로 쓴다. 유도가 전부 실패하면 예전 면도 지운다(낡은 면 금지, BUG-3).
    /// </summary>
    /// <returns>굽기 수 · 재사용 수 · 정의별 결과 줄(세트 이름 · 면 수).</returns>
    public static (int baked, int reused, List<string> lines) BakeComboAllCuts(Pattern pattern, KeySlashSet keySet, GameObject playerRig,
                                                                             IList<EnemyDefinition> targets, float defaultGap)
    {
        var lines = new List<string>();
        var nodeEndRel = pattern.ToolNodeEndRel();
        var strikes = new List<MeshSliceBakerWindow.CutStrike>();

        for (int i = 0; i < pattern.AllData.Count; i++)
        {
            var variant = pattern.ComboVariantAt(i);
            var enemy = variant == null ? null : keySet != null ? keySet.HitClipOf(variant) : (variant.enemyClip.IsUsable ? variant.enemyClip : null);
            if (variant == null || enemy == null || variant.clip.ImpactTime <= 0f)
            {
                lines.Add($"노드 {i}: 클립·적 클립·Impact 중 빠진 것이 있어 건너뜁니다.");
                continue;
            }

            float gap = pattern.DuelGapAt(nodeEndRel[Mathf.Min(i, nodeEndRel.Length - 1)], defaultGap, nodeEndRel);
            strikes.Add(new MeshSliceBakerWindow.CutStrike(variant.clip, enemy, gap));
        }

        var cuts = pattern.EditorComboAllCuts;
        int baked = 0, reused = 0;
        var results = new List<KeySlashSet.DefinitionCut>();

        try
        {
            for (int i = 0; i < targets.Count && strikes.Count > 0; i++)
            {
                var def = targets[i];
                EditorUtility.DisplayProgressBar("콤보 전체 절단 굽기", $"{def.name}", (float)i / targets.Count);

                var messages = new List<string>();
                if (!MeshSliceBakerWindow.TryDeriveImpactPlanes(playerRig, def.Prefab, strikes, out var meshLocal, out var canonical, out _, messages))
                {
                    lines.Add($"{def.name}: 면을 유도하지 못했습니다 — {string.Join(" / ", messages)}");
                    continue;
                }
                foreach (var m in messages) lines.Add($"{def.name}: {m}");

                var existing = def.DeathSliceSets?.FirstOrDefault(s =>
                    s != null && s.HasBakedBladePlane && SliceMatch.ScoreSet(canonical, s.MatchPlanes, PositionWeight) <= ReuseThreshold);
                if (existing != null)
                {
                    reused++;
                    results.Add(new KeySlashSet.DefinitionCut { definition = def, planes = canonical });
                    lines.Add($"{def.name}: 면 {canonical.Length}장 — 기존 '{existing.name}' 재사용");
                    continue;
                }

                string setName = $"{def.name}_{pattern.name}_ComboAll".Replace(" ", "");
                var sliceSet = MeshSliceBakerWindow.BakeForPlanes(def, meshLocal, canonical, strikes[strikes.Count - 1].enemy, setName, out string error);
                if (sliceSet == null) lines.Add($"{def.name}: 굽기 실패 — {error}");
                else
                {
                    baked++;
                    results.Add(new KeySlashSet.DefinitionCut { definition = def, planes = canonical });   // 세트가 있을 때만 면을 남긴다(QA BUG-1)
                    lines.Add($"{def.name}: 면 {canonical.Length}장 — '{sliceSet.name}' 굽기, 조각 {(sliceSet.Skinned && sliceSet.CorpsePrefab != null ? sliceSet.CorpsePrefab.GetComponentsInChildren<SlicePiece>(true).Length : sliceSet.PieceCount)}개");
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        cuts.Clear();
        cuts.AddRange(results);
        foreach (var line in lines) Debug.Log($"[ComboAllCuts] {pattern.name} — {line}", pattern);
        return (baked, reused, lines);
    }

    /// <summary>저장된 변주와 편집 중인 값에서 절단면을 정하는 것(클립·임팩트들·배속)이 다른가.</summary>
    private bool CutInputsChanged(KeySlashSet.Variant v)
    {
        var c = v.clip;
        var e = v.enemyClip;
        if (c == null || e == null) return true;

        var stored = MeshSliceBakerWindow.CutTimes(c);
        var draft = MeshSliceBakerWindow.CutTimes(DraftPlayer());
        if (stored.Count != draft.Count) return true;
        for (int i = 0; i < stored.Count; i++)
            if (!Mathf.Approximately(stored[i], draft[i])) return true;

        return c.Clip != pClip || !Mathf.Approximately(c.RawSpeed, pSpeed)
            || e.Clip != eClip || !Mathf.Approximately(e.ImpactTime, eImpact) || !Mathf.Approximately(e.RawSpeed, eSpeed)
            || !Mathf.Approximately(e.StartOffset, eStart);
    }

    private void RemoveVariant(int key, int index)
    {
        Undo.RecordObject(set, "Key Slash Remove");
        Variants(key).RemoveAt(index);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);

        if (editKey == key) CloseEdit();
    }

    private static KeySlashSet CreateSet()
    {
        var asset = CreateInstance<KeySlashSet>();
        string folder = System.IO.Path.GetDirectoryName(DefaultSetPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/04. Datas", "KeySlash");
        AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(DefaultSetPath));
        AssetDatabase.SaveAssets();
        return asset;
    }

    private void TickPreview()
    {
        if (editKey < 0 || pClip == null) return;

        bool repaint = scrubEnemy && eClip != null
            ? preview.Tick(eSpeed, eStart, eEnd > eStart ? eEnd : eClip.length)
            : preview.Tick(pSpeed, pStart, pEnd > pStart ? pEnd : pClip.length);
        if (repaint) Repaint();
    }
}
