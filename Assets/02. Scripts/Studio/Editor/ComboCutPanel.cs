using System.Collections.Generic;
using System.Linq;
using EnemySpace;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pattern Studio › 4 절단(docs/PatternStudio C-5). 지금 패턴의 <b>마지막 칼</b>이 몸을 어떤 면으로 가르는지 굽는다.
///
/// <para>콤보면 마지막 노드의 콤보 변주가 그 칼이다(D2 — 콤보 특별 처치도 그 면으로 갈라진다).
/// 굽기는 키 세트와 <b>같은 함수</b>(<see cref="KeySlashToolWindow.BakeCuts"/>)라 유도·재사용 규칙이 한 벌이다.
/// 콤보가 아니면 패턴 결정타의 면이라 메시 절단(감사 탭)으로 보낸다 — 거기 이미 그 일을 하는 화면이 있다.</para>
/// </summary>
public class ComboCutPanel : StudioPanel
{
    private const string PlayerRigKey = "KeySlashTool.PlayerRig";   // 키 세트와 같은 리그 설정을 쓴다
    private const string DefaultPlayerPath = "Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab";

    private Pattern pattern;
    private GameObject playerRig;
    private KeySlashSet keySet;
    private List<EnemyDefinition> definitions = new List<EnemyDefinition>();
    private string lastResult;
    private string lastAllResult;

    public override Pattern ContextPattern => pattern;
    public override void ApplyContextPattern(Pattern next) { pattern = next; lastResult = null; lastAllResult = null; }

    private void OnEnable()
    {
        playerRig = AssetDatabase.LoadAssetAtPath<GameObject>(EditorPrefs.GetString(PlayerRigKey, DefaultPlayerPath));

        string guid = AssetDatabase.FindAssets("t:KeySlashSet").FirstOrDefault();
        if (guid != null) keySet = AssetDatabase.LoadAssetAtPath<KeySlashSet>(AssetDatabase.GUIDToAssetPath(guid));

        definitions = AssetDatabase.FindAssets("t:EnemyDefinition")
            .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null && d.Prefab != null)
            .ToList();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("마지막 칼의 절단면", EditorStyles.boldLabel);

        if (pattern == null)
        {
            EditorGUILayout.HelpBox("위의 패턴 칸에서 패턴을 고르세요.", MessageType.Info);
            return;
        }

        if (!pattern.HasCombo)
        {
            EditorGUILayout.HelpBox(
                pattern.HasBladePlane
                    ? "콤보가 아닌 패턴입니다. 절단면은 결정타(PlayerAttack)에서 유도돼 있습니다."
                    : "콤보가 아닌 패턴입니다. 결정타(PlayerAttack)의 절단면은 메시 절단의 '패턴 감사'에서 유도·굽습니다.",
                MessageType.Info);
            if (GUILayout.Button("메시 절단으로", GUILayout.Width(140f)) && Host != null)
                Host.Select(PatternStudioWindow.Page.MeshSlice);
            return;
        }

        int lastIndex = pattern.AllData.Count - 1;
        var variant = lastIndex >= 0 && lastIndex < pattern.EditorComboVariants.Count ? pattern.EditorComboVariants[lastIndex] : null;
        if (variant == null || variant.clip == null || !variant.clip.IsUsable)
        {
            EditorGUILayout.HelpBox($"마지막 노드({lastIndex})에 콤보 클립이 없습니다. '3 동작'에서 채우세요.", MessageType.Warning);
            return;
        }

        var enemy = keySet != null ? keySet.HitClipOf(variant) : (variant.enemyClip.IsUsable ? variant.enemyClip : null);

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("플레이어 클립", variant.clip.Clip, typeof(AnimationClip), false);
            EditorGUILayout.ObjectField(variant.enemyClip.IsUsable ? "적 클립" : "적 클립(기본 반응)", enemy?.Clip, typeof(AnimationClip), false);
        }

        playerRig = (GameObject)EditorGUILayout.ObjectField("플레이어 리그", playerRig, typeof(GameObject), false);
        keySet = (KeySlashSet)EditorGUILayout.ObjectField("키 세트(기본 반응)", keySet, typeof(KeySlashSet), false);

        float gap = pattern.DuelGapAt(0f, DefaultGap(), pattern.ToolNodeEndRel());
        EditorGUILayout.LabelField("임팩트 순간 간격", $"{gap:0.00} m (거리 커브 t = 0)");
        EditorGUILayout.LabelField("저장된 면", variant.HasBladePlanes
            ? $"{variant.bladePlanes.Length}장 · 정의 {variant.definitionCuts.Count}개"
            : "없음 — 적의 기본 절단 세트로 갈라진다");
        EditorGUILayout.LabelField("대상 적 정의", definitions.Count == 0 ? "프리팹이 있는 EnemyDefinition이 없습니다" : string.Join(", ", definitions.Select(d => d.name)));

        string reason = variant.clip.ImpactTime <= 0f ? "마지막 노드 클립에 Impact가 없습니다('3 동작'에서 찍으세요)."
                      : enemy == null ? "적 클립이 없고 키 세트 기본 반응도 없습니다."
                      : playerRig == null ? "플레이어 리그를 지정하세요."
                      : definitions.Count == 0 ? "굽을 적 정의가 없습니다."
                      : null;
        if (reason != null) EditorGUILayout.HelpBox(reason, MessageType.Warning);

        using (new EditorGUI.DisabledScope(reason != null))
        {
            if (GUILayout.Button("절단면 유도 · 굽기", GUILayout.Height(28f)))
            {
                Undo.RecordObject(pattern, "콤보 절단 굽기");
                var (baked, reused) = KeySlashToolWindow.BakeCuts(variant, enemy, playerRig, definitions, gap, $"{pattern.name}_ComboLast");
                EditorUtility.SetDirty(pattern);
                AssetDatabase.SaveAssetIfDirty(pattern);
                lastResult = $"굽기 {baked} · 재사용 {reused} / 정의 {definitions.Count} — 면 {(variant.HasBladePlanes ? variant.bladePlanes.Length : 0)}장";
                StudioChecks.Invalidate();
            }
        }

        if (!string.IsNullOrEmpty(lastResult)) EditorGUILayout.HelpBox(lastResult, MessageType.None);

        // 콤보 전체 칼질 면 — 전부 정타일 때 마지막 칼에 한꺼번에 갈라진다(docs/ComboAllCuts).
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("전체 칼질의 절단면 (전부 정타일 때)", EditorStyles.boldLabel);
        var allCuts = pattern.EditorComboAllCuts;
        EditorGUILayout.LabelField("저장된 면", allCuts.Count == 0
            ? "없음 — 전부 정타여도 마지막 노드 면으로 갈라진다"
            : string.Join(", ", allCuts.Where(c => c != null && c.definition != null)
                                       .Select(c => $"{c.definition.name} {(c.planes != null ? c.planes.Length : 0)}장")));

        using (new EditorGUI.DisabledScope(playerRig == null || definitions.Count == 0))
        {
            if (GUILayout.Button("전체 칼질 면 굽기", GUILayout.Height(28f)))
            {
                Undo.RecordObject(pattern, "콤보 전체 절단 굽기");
                var (baked, reused, lines) = KeySlashToolWindow.BakeComboAllCuts(pattern, keySet, playerRig, definitions, DefaultGap());
                EditorUtility.SetDirty(pattern);
                AssetDatabase.SaveAssetIfDirty(pattern);
                lastAllResult = $"굽기 {baked} · 재사용 {reused} / 정의 {definitions.Count}\n" + string.Join("\n", lines);
                StudioChecks.Invalidate();
            }
        }

        if (!string.IsNullOrEmpty(lastAllResult)) EditorGUILayout.HelpBox(lastAllResult, MessageType.None);
    }

    /// <summary>커브가 없을 때의 기본 간격 — 씬 <c>EnemyDirector</c>의 값, 씬에 없으면 그 기본값(1.5m).</summary>
    private static float DefaultGap()
    {
        var director = Object.FindFirstObjectByType<EnemyDirector>();
        return director != null ? director.DefaultDuelGap : 1.5f;
    }
}
