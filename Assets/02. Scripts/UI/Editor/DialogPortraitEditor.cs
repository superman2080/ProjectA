using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 대사 초상(docs/DialogPortrait) 에디터 — 줄의 표정 드롭다운 · 초상 세트 인스펙터 · 점검 메뉴 · Shot Studio 등록 진입점.
/// </summary>
public static class DialogPortraitTools
{
    public const string SetFolder = "Assets/04. Datas/Portraits";

    /// <summary>프로젝트의 화자 스타일(하나). 없으면 <c>null</c>.</summary>
    public static DialogSpeakerStyle SpeakerStyle()
    {
        string guid = AssetDatabase.FindAssets("t:DialogSpeakerStyle").FirstOrDefault();
        return guid == null ? null : AssetDatabase.LoadAssetAtPath<DialogSpeakerStyle>(AssetDatabase.GUIDToAssetPath(guid));
    }

    /// <summary>ArtDirection §6 표정 이름(Shot Studio 프로필). 프로필이 없으면 빈 배열.</summary>
    public static string[] ArtDirectionExpressions()
    {
        string guid = AssetDatabase.FindAssets("t:ShotStyleProfile").FirstOrDefault();
        var p = guid == null ? null : AssetDatabase.LoadAssetAtPath<ShotStudio.ShotStyleProfile>(AssetDatabase.GUIDToAssetPath(guid));
        return p != null ? p.expressions.Select(e => e.name).ToArray() : new string[0];
    }

    /// <summary>
    /// 인물 초상 세트(<c>04. Datas/Portraits/{id}.asset</c>, 없으면 만든다)에 표정 하나를 넣는다 — 같은 표정이 있으면 교체.
    /// Shot Studio [초상 세트에 등록]이 부른다. 세트 경로를 돌려준다.
    /// </summary>
    public static string Register(string characterId, string expression, Sprite sprite)
    {
        Directory.CreateDirectory(SetFolder);
        string path = $"{SetFolder}/{characterId}.asset";
        var set = AssetDatabase.LoadAssetAtPath<PortraitSet>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<PortraitSet>();
            AssetDatabase.CreateAsset(set, path);
        }
        if (string.IsNullOrEmpty(expression)) expression = set.defaultExpression;

        Undo.RecordObject(set, "Register Portrait");
        var list = set.entries.ToList();
        int i = list.FindIndex(e => e.expression == expression);
        var entry = new PortraitSet.Entry { expression = expression, sprite = sprite };
        if (i >= 0) list[i] = entry; else list.Add(entry);
        set.entries = list.ToArray();
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        return path;
    }

    [MenuItem("Tools/Dialog/Check Portraits")]
    private static void CheckPortraits()
    {
        var style = SpeakerStyle();
        int lines = 0, problems = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:SequenceAsset"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            var so = new SerializedObject(asset);
            var it = so.GetIterator();
            while (it.Next(true))
            {
                if (!it.propertyPath.EndsWith(".expression") || it.propertyType != SerializedPropertyType.String) continue;
                var nameProp = so.FindProperty(it.propertyPath.Substring(0, it.propertyPath.Length - "expression".Length) + "name");
                if (nameProp == null) continue;
                lines++;
                string speaker = nameProp.stringValue, expr = it.stringValue;
                if (string.IsNullOrEmpty(speaker)) continue;
                var set = style != null ? style.PortraitsOf(speaker) : null;
                if (set == null) { problems++; Debug.LogWarning($"[Portrait] {path} — '{speaker}': 초상 세트 없음(초상 없이 뜬다)", asset); }
                else if (!string.IsNullOrEmpty(expr) && !set.Has(expr)) { problems++; Debug.LogWarning($"[Portrait] {path} — '{speaker}' 표정 '{expr}' 없음(기본 '{set.defaultExpression}'으로 뜬다)", asset); }
            }
        }
        Debug.Log($"[Portrait] 대사 {lines}줄 점검 — 문제 {problems}건");
    }
}

/// <summary>줄의 표정 — 그 줄 화자의 초상 세트에 있는 표정만 목록으로 준다.</summary>
[CustomPropertyDrawer(typeof(DialogExpressionAttribute))]
public class DialogExpressionDrawer : PropertyDrawer
{
    private const string Default = "(기본)";

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
        EditorGUIUtility.singleLineHeight * (Warning(property) != null ? 2 : 1) + (Warning(property) != null ? 2 : 0);

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        var set = SetOf(property);
        if (set == null)
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUI.TextField(line, label, string.IsNullOrEmpty(property.stringValue) ? "초상 없음" : property.stringValue);
        }
        else
        {
            var names = new List<string> { Default };
            names.AddRange(set.entries.Where(e => e.sprite != null).Select(e => e.expression).Distinct());
            string cur = property.stringValue;
            if (!string.IsNullOrEmpty(cur) && !names.Contains(cur)) names.Add(cur); // 없는 표정도 목록에 남겨 보여 준다
            int idx = string.IsNullOrEmpty(cur) ? 0 : names.IndexOf(cur);
            int next = EditorGUI.Popup(line, label.text, idx, names.ToArray());
            if (next != idx) property.stringValue = next == 0 ? "" : names[next];
        }

        string warn = Warning(property);
        if (warn != null)
        {
            var w = new Rect(position.x + EditorGUIUtility.labelWidth, line.yMax + 2, position.width - EditorGUIUtility.labelWidth, EditorGUIUtility.singleLineHeight);
            var style = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(1f, 0.4f, 0.35f) } };
            EditorGUI.LabelField(w, warn, style);
        }
    }

    private static string Warning(SerializedProperty property)
    {
        var set = SetOf(property);
        string cur = property.stringValue;
        if (set == null || string.IsNullOrEmpty(cur) || set.Has(cur)) return null;
        return $"없는 표정 — 기본 '{set.defaultExpression}'으로 대신 뜸";
    }

    private static PortraitSet SetOf(SerializedProperty property)
    {
        string path = property.propertyPath;
        var nameProp = property.serializedObject.FindProperty(path.Substring(0, path.Length - property.name.Length) + "name");
        var style = DialogPortraitTools.SpeakerStyle();
        return nameProp != null && style != null ? style.PortraitsOf(nameProp.stringValue) : null;
    }
}

/// <summary>초상 세트 — 표정마다 썸네일, ArtDirection 표정 중 아직 없는 것은 회색 칸으로.</summary>
[CustomEditor(typeof(PortraitSet))]
public class PortraitSetEditor : Editor
{
    private const float Cell = 96f;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var set = (PortraitSet)target;

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("표정", EditorStyles.boldLabel);
        var have = set.entries.Where(e => e.sprite != null).ToList();
        var missing = DialogPortraitTools.ArtDirectionExpressions().Where(n => !set.Has(n)).ToList();
        int perRow = Mathf.Max(1, Mathf.FloorToInt((EditorGUIUtility.currentViewWidth - 30f) / (Cell + 6f)));

        var cells = have.Select(e => (e.expression, e.sprite)).Concat(missing.Select(n => (n, (Sprite)null))).ToList();
        for (int i = 0; i < cells.Count; i += perRow)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int j = i; j < Mathf.Min(i + perRow, cells.Count); j++)
                {
                    var (name, sprite) = cells[j];
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(Cell)))
                    {
                        Rect r = GUILayoutUtility.GetRect(Cell, Cell);
                        if (sprite != null)
                        {
                            Texture2D tex = AssetPreview.GetAssetPreview(sprite) ?? sprite.texture;
                            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                        }
                        else EditorGUI.DrawRect(r, new Color(0.3f, 0.3f, 0.3f, 0.5f));
                        string label = name == set.defaultExpression ? name + " *" : name;
                        GUILayout.Label(sprite != null ? label : label + "(없음)", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(Cell));
                    }
                }
            }
        }
        if (missing.Count > 0)
            EditorGUILayout.HelpBox("회색 = ArtDirection 표정 중 아직 없는 것. Character Shot Studio 결과의 [초상 세트에 등록]으로 채운다. * = 기본 표정", MessageType.None);
    }
}
