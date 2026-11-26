using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 씬 · 프리팹의 TMP 텍스트에 <see cref="FontRoleBinding"/>을 붙인다(docs/DialogRestyle Step 0).
/// 역할은 지금 폰트로 추정한다 — 라이브러리에 같은 폰트가 든 역할(DialogName 제외), 없으면 Body. 이미 붙은 것은 건드리지 않는다(멱등).
/// </summary>
public static class FontBindingTool
{
    [MenuItem("Tools/Fonts/Bind TMP Texts (Open Scenes)")]
    public static void BindOpenScenes()
    {
        int added = 0;
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            var scene = EditorSceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            int n = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    // 프리팹 인스턴스 안은 프리팹 쪽에서 붙인다(오버라이드를 만들지 않게).
                    if (PrefabUtility.IsPartOfPrefabInstance(text)) continue;
                    if (Bind(text)) n++;
                }
            if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
            added += n;
        }
        Debug.Log($"[FontBindingTool] 열린 씬에 FontRoleBinding {added}개를 붙였습니다(씬 저장은 직접).");
    }

    [MenuItem("Tools/Fonts/Bind TMP Texts (All Prefabs)")]
    public static void BindPrefabs()
    {
        int added = 0, prefabs = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/03. Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int n = 0;
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(text)) continue;   // 중첩 프리팹은 그 프리팹이 맡는다
                if (Bind(text)) n++;
            }
            if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, path); prefabs++; added += n; }
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log($"[FontBindingTool] 프리팹 {prefabs}개에 FontRoleBinding {added}개를 붙였습니다.");
    }

    private static bool Bind(TMP_Text text)
    {
        if (text.GetComponent<FontRoleBinding>() != null) return false;
        FontRole role = Guess(text.font);
        var binding = Undo.AddComponent<FontRoleBinding>(text.gameObject);
        binding.SetRole(role);
        EditorUtility.SetDirty(binding);
        return true;
    }

    private static FontRole Guess(TMP_FontAsset font)
    {
        FontLibrary library = FontLibrary.Instance;
        if (library != null && font != null)
            foreach (FontRole r in new[] { FontRole.Body, FontRole.Display, FontRole.Basic })
                if (library.Get(r) == font) return r;
        return FontRole.Body;
    }
}
