using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pattern Studio 상단 바의 노드 키 편집(docs/PatternNodeEdit). 데이터 규칙은 <c>Pattern.EditorAddNode/RemoveNode</c>가 들고,
/// 여기는 확인 창(채보 사용 · 이펙트 큐) · 파일 이름 맞추기 · 그리기만 한다.
/// </summary>
public static class PatternNodeEditing
{
    private static readonly string[] KeyLabels = { "1", "2", "3", "4", "5", "6", "7", "8", "9" };

    /// <summary>키 나열 텍스트 — 콤보 자동 생성(<c>ComboFinder</c>)과 이름 맞추기가 같이 쓴다.</summary>
    public static string JoinNumbers(IEnumerable<int> numbers) => string.Join(", ", numbers);

    /// <summary>
    /// 노드 칩 한 줄. 편집이 일어나면 true(열린 패널이 패턴을 다시 읽어야 한다).
    /// <paramref name="blockedReason"/>이 이유를 돌려주면 편집을 막고 그것을 띄운다(저장 안 된 변경 등).
    /// </summary>
    public static bool DrawRow(Pattern pattern, System.Func<string> blockedReason)
    {
        if (pattern == null) return false;
        bool changed = false;

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            var nodes = pattern.AllData;
            for (int i = 0; i < nodes.Count; i++)
            {
                GUILayout.Label($"노드 {i}", EditorStyles.miniLabel, GUILayout.Width(38f));
                int key = Mathf.Clamp(nodes[i].index, 0, 8);
                int picked = EditorGUILayout.Popup(key, KeyLabels, EditorStyles.toolbarPopup, GUILayout.Width(34f));
                if (picked != key && Allow(blockedReason))
                {
                    Edit(pattern, "Set Node Key", () => pattern.EditorSetNodeKey(i, picked));
                    changed = true;
                    break;
                }

                using (new EditorGUI.DisabledScope(!pattern.EditorCanRemoveNode))
                {
                    if (GUILayout.Button("×", EditorStyles.toolbarButton, GUILayout.Width(18f))
                        && Allow(blockedReason) && ConfirmRemove(pattern, i))
                    {
                        int node = i;
                        int orphaned = 0;
                        Edit(pattern, "Remove Node", () => orphaned = pattern.EditorRemoveNode(node));
                        if (orphaned > 0)
                            Debug.Log($"[PatternNodeEdit] '{pattern.name}' 노드 {node}를 가리키던 이펙트 큐 {orphaned}개를 '모든 노드'(-1)로 바꿨다.", pattern);
                        changed = true;
                        break;
                    }
                }
                GUILayout.Space(6f);
            }

            using (new EditorGUI.DisabledScope(!pattern.EditorCanAddNode))
            {
                if (GUILayout.Button("+", EditorStyles.toolbarButton, GUILayout.Width(22f))
                    && Allow(blockedReason) && ConfirmCountChange(pattern, "노드를 추가"))
                {
                    int last = nodes.Count > 0 ? nodes[nodes.Count - 1].index : 4;
                    Edit(pattern, "Add Node", () => pattern.EditorAddNode(last));
                    changed = true;
                }
            }

            GUILayout.FlexibleSpace();
            if (IsGeneratedCombo(pattern))
                GUILayout.Label("자동 생성 콤보 — 2 패턴 만들기에서 다시 생성하면 노드 키가 덮어써집니다.", EditorStyles.miniLabel);
        }

        return changed;
    }

    private static bool Allow(System.Func<string> blockedReason)
    {
        // 누른 순간에만 묻는다 — 동작 패널의 비교(IsSynced)를 매 프레임 돌리지 않는다.
        string reason = blockedReason?.Invoke();
        if (string.IsNullOrEmpty(reason)) return true;
        EditorUtility.DisplayDialog("노드 편집", reason, "확인");
        return false;
    }

    /// <summary>Undo 한 번으로 묶고, 편집 전 이름이 키 나열이면 새 나열로 맞춘다(D6).</summary>
    private static void Edit(Pattern pattern, string undoName, System.Action apply)
    {
        var before = pattern.AllData.Select(d => d.index).ToList();
        Undo.RecordObject(pattern, undoName);
        apply();
        EditorUtility.SetDirty(pattern);
        AssetDatabase.SaveAssetIfDirty(pattern);
        RenameToNodes(pattern, before);
    }

    // ── 확인 창 (D4 · D5) ───────────────────────────────────────────────

    private static bool ConfirmRemove(Pattern pattern, int node)
    {
        int cues = pattern.EditorEffectCuesOnNode(node);
        string cueText = cues > 0 ? $"\n\n노드 {node}를 가리키는 이펙트 큐 {cues}개는 '모든 노드'(-1)로 바뀝니다." : "";
        return ConfirmCountChange(pattern, $"노드 {node}를 삭제", cueText);
    }

    private static bool ConfirmCountChange(Pattern pattern, string action, string extra = "")
    {
        CountChartUses(pattern, out int charts, out int entries);
        if (charts == 0 && string.IsNullOrEmpty(extra)) return true;

        string chartText = charts > 0
            ? $"채보 {charts}개(엔트리 {entries}개)가 이 패턴을 씁니다. 노드 수가 바뀌면 그 엔트리는 재생 때 건너뛰어집니다(입력 시각 개수 불일치). 6 채보 배치에서 다시 배치해야 합니다."
            : "";
        return EditorUtility.DisplayDialog("노드 편집", $"{action}합니다.\n\n{chartText}{extra}".TrimEnd(), "계속", "취소");
    }

    /// <summary>이 패턴을 쓰는 채보·엔트리 수(D4).</summary>
    public static void CountChartUses(Pattern pattern, out int charts, out int entries)
    {
        charts = entries = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:SongChart"))
        {
            var chart = AssetDatabase.LoadAssetAtPath<ChartGen.SongChart>(AssetDatabase.GUIDToAssetPath(guid));
            if (chart?.entries == null) continue;
            int n = chart.entries.Count(e => e != null && e.template == pattern);
            if (n == 0) continue;
            charts++;
            entries += n;
        }
    }

    // ── 이름 (D6 · D7) ─────────────────────────────────────────────────

    // 끝의 " 1" 같은 숫자는 GenerateUniqueAssetPath가 붙인 것이다 — 그것까지 나열의 일부로 봐야 다음 편집에서도 이름이 따라온다(QA BUG-3).
    private static readonly Regex TrailingList = new Regex(@"\(([\d,\s]+)\)(?: \d+)?$");

    /// <summary>
    /// 이름 끝의 <c>(…)</c>가 편집 전 노드 나열이면 새 나열로 바꾼다. 규칙은 이름이 이미 쓰던 쪽을 따른다 —
    /// 일반 템플릿은 0부터 센 인덱스(<c>Pattern(1, 4, 7)</c>), 콤보는 1부터 센 키(<c>(8, 5, 3)</c>).
    /// 어느 쪽과도 안 맞으면(손으로 지은 이름) 건드리지 않는다.
    /// </summary>
    private static void RenameToNodes(Pattern pattern, List<int> before)
    {
        string path = AssetDatabase.GetAssetPath(pattern);
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        var match = TrailingList.Match(name);
        if (!match.Success) return;

        string inName = Regex.Replace(match.Groups[1].Value, @"\s", "");
        var after = pattern.AllData.Select(d => d.index).ToList();
        string next;
        if (inName == string.Join(",", before)) next = JoinNumbers(after);
        else if (inName == string.Join(",", before.Select(k => k + 1))) next = JoinNumbers(after.Select(k => k + 1));
        else return;

        string renamed = name.Substring(0, match.Index) + $"({next})";
        if (renamed == name) return;

        string unique = System.IO.Path.GetFileNameWithoutExtension(
            AssetDatabase.GenerateUniqueAssetPath($"{System.IO.Path.GetDirectoryName(path)}/{renamed}.asset"));
        string error = AssetDatabase.RenameAsset(path, unique);
        if (string.IsNullOrEmpty(error)) lastRenamed = pattern;
        if (string.IsNullOrEmpty(error)) Debug.Log($"[PatternNodeEdit] 이름 변경: {name} → {unique}", pattern);
        else Debug.LogWarning($"[PatternNodeEdit] 이름 변경 실패({name}): {error}", pattern);
    }

    // ── Undo 뒤 이름 맞추기 (QA BUG-2) ─────────────────────────────────
    // 데이터 Undo는 오브젝트 이름(m_Name)까지 옛 값으로 되돌리지만 파일 이름 변경은 Undo되지 않는다.
    // 그대로 두면 파일·오브젝트 이름이 어긋나 저장 때 경고가 나고 다음 편집의 이름 맞추기가 영영 건너뛰어진다 —
    // Undo·Redo 뒤 파일 이름을 오브젝트 이름에 다시 맞춘다(오브젝트 이름 = 그 시점 키 나열이라 둘이 함께 맞는다).

    private static Pattern lastRenamed;

    [InitializeOnLoadMethod]
    private static void HookUndo()
    {
        Undo.undoRedoPerformed -= SyncFileNameAfterUndo;
        Undo.undoRedoPerformed += SyncFileNameAfterUndo;
    }

    private static void SyncFileNameAfterUndo()
    {
        if (lastRenamed == null) return;
        string path = AssetDatabase.GetAssetPath(lastRenamed);
        if (string.IsNullOrEmpty(path) || System.IO.Path.GetFileNameWithoutExtension(path) == lastRenamed.name) return;

        string error = AssetDatabase.RenameAsset(path, lastRenamed.name);
        if (!string.IsNullOrEmpty(error)) Debug.LogWarning($"[PatternNodeEdit] Undo 뒤 이름 맞추기 실패: {error}", lastRenamed);
    }

    /// <summary>콤보 자동 생성이 만든 패턴인가(<c>.meta</c> 원본 표식, D7).</summary>
    private static bool IsGeneratedCombo(Pattern pattern)
    {
        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(pattern));
        return importer != null && !string.IsNullOrEmpty(importer.userData) && pattern.HasCombo;
    }
}
