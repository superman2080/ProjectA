using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 에셋 파이프라인(docs/AssetPipeline Step 6) 산출물의 Unity 쪽 마무리 — 폴더마다 FBX 하나 + <c>_Base</c> · <c>_Normal</c> PNG.
/// URP/Lit 머티리얼(기본색 · 노멀 맵 · 광택 0, 아트 디렉션 §5)을 만들어 FBX에 리맵하고, 프리팹(모델 그대로)을 만든다.
/// 멱등 — 다시 돌려도 같은 결과. 같은 경로를 덮어쓰므로 씬 참조가 유지된다.
/// </summary>
public static class PipelinePropSetup
{
    public const string Root = "Assets/06. Models/Props/Pipeline";

    [MenuItem("Tools/Asset Pipeline/Setup Imported Props")]
    public static void SetupAll()
    {
        if (!AssetDatabase.IsValidFolder(Root)) { Debug.LogWarning($"[AssetPipeline] {Root} 없음"); return; }
        int count = 0;
        foreach (string dir in Directory.GetDirectories(Root))
        {
            string name = Path.GetFileName(dir);
            string folder = $"{Root}/{name}";
            string fbx = $"{folder}/{name}.fbx";
            if (!File.Exists(fbx)) continue;
            Setup(folder, name, fbx);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[AssetPipeline] 소품 {count}개 머티리얼 · 프리팹 정리");
    }

    private static void Setup(string folder, string name, string fbx)
    {
        string basePath = $"{folder}/{name}_Base.png";
        string normalPath = $"{folder}/{name}_Normal.png";
        SetTextureImport(basePath, normal: false);
        bool hasNormal = File.Exists(normalPath);
        if (hasNormal) SetTextureImport(normalPath, normal: true);

        string matPath = $"{folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
        bool tiny = baseTex != null && baseTex.width <= 16; // simple_box.py: one flat colour
        if (tiny) baseTex = null;
        mat.SetTexture("_BaseMap", baseTex);
        mat.SetColor("_BaseColor", tiny ? FirstPixel(basePath) : Color.white);
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_Metallic", 0f);
        if (hasNormal)
        {
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(mat);

        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (var m in importer.GetExternalObjectMap())
            if (m.Key.type == typeof(Material)) importer.RemoveRemap(m.Key);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            foreach (var src in r.sharedMaterials)
                if (src != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
        importer.SaveAndReimport();

        // 매번 다시 저장한다(같은 경로라 GUID · 씬 참조 유지) — 남겨 두면 예전 FBX의 루트 보정값을 물려받는다(QA BUG-5).
        string prefabPath = $"{folder}/{name}.prefab";
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
    }

    private static void SetTextureImport(string path, bool normal)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = !normal;
        ti.mipmapEnabled = true;
        ti.SaveAndReimport();
    }

    private static Color FirstPixel(string path)
    {
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        var c = tex.GetPixel(0, 0);
        Object.DestroyImmediate(tex);
        return c;
    }
}
