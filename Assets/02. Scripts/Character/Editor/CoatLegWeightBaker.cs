using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kira 코트 메쉬의 허벅지 근처 정점을 upper_leg에 섞은 복사본을 굽고 플레이어 프리팹에 끼운다.
/// 스프링 본 충돌로는 골반 바로 아래(코트 뿌리 옆)에서 허벅지가 코트를 뚫는 것을 못 막아서, 그 부분은 다리를 따라가게 한다.
/// 원본은 언제나 VRM 임포트 메쉬에서 다시 읽으므로 값을 바꿔 여러 번 구워도 누적되지 않는다.
/// </summary>
public static class CoatLegWeightBaker
{
    const string VrmPath = "Assets/06. Models/Kira_Girl/Kira_Girl.vrm";
    const string SourceMeshName = "body_00001.002";
    const string OutputPath = "Assets/06. Models/Kira_Girl/Kira_Girl_CoatLegWeighted.asset";
    const string PrefabPath = "Assets/03. Prefabs/Player_KiraGirl.prefab";
    const string RendererName = "Spring_05_coat";

    // 허벅지 축에서 이 거리 안은 다리 100%, FadeRadius에서 0(m).
    // ⚠ 허벅지 근처를 반쯤만 섞으면 안 된다 — 섞인 정점은 '다리를 따라간 자리'와 '스프링 자리(다리 반대편)'의
    // 중간에 놓여 오히려 허벅지 속으로 들어간다. 섞이는 띠는 허벅지에서 먼 곳(스프링 자리도 다리 밖인 곳)에만 둔다.
    const float FullRadius = 0.12f;
    const float FadeRadius = 0.16f;
    const float MaxLegWeight = 1f;
    // 허벅지 길이 비율(0 = 고관절, 1 = 무릎). 무릎 근처에서만 다리 웨이트를 걷는다.
    const float FadeStartT = 0.9f;
    const float FadeEndT = 1f;

    [MenuItem("Tools/Kira/Bake Coat Leg Weights")]
    public static void Bake()
    {
        Mesh source = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(VrmPath))
            if (o is Mesh m && m.name == SourceMeshName) source = m;
        if (source == null) { Debug.LogError($"[CoatLegWeightBaker] {VrmPath}에 {SourceMeshName} 메쉬가 없다."); return; }

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            SkinnedMeshRenderer smr = null;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name == RendererName) smr = r;
            if (smr == null) { Debug.LogError($"[CoatLegWeightBaker] {RendererName} 렌더러가 없다."); return; }

            var mesh = Object.Instantiate(source);
            mesh.name = "Kira_Girl_CoatLegWeighted";
            int changed = Reweight(mesh, smr.bones);

            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(OutputPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, OutputPath);
            AssetDatabase.SaveAssets();

            smr.sharedMesh = mesh;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"[CoatLegWeightBaker] 정점 {changed}/{mesh.vertexCount}개에 다리 웨이트를 섞었다 → {OutputPath}");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static int Reweight(Mesh mesh, Transform[] bones)
    {
        var bind = mesh.bindposes;
        int upperL = IndexOf(bones, "upper_leg.L"), lowerL = IndexOf(bones, "lower_leg.L");
        int upperR = IndexOf(bones, "upper_leg.R"), lowerR = IndexOf(bones, "lower_leg.R");
        Vector3 Pos(int i) => bind[i].inverse.MultiplyPoint(Vector3.zero);
        var legs = new[]
        {
            (bone: upperL, a: Pos(upperL), b: Pos(lowerL)),
            (bone: upperR, a: Pos(upperR), b: Pos(lowerR)),
        };

        var verts = mesh.vertices;
        var counts = mesh.GetBonesPerVertex();
        var weights = mesh.GetAllBoneWeights();
        var outCounts = new List<byte>(verts.Length);
        var outWeights = new List<BoneWeight1>(weights.Length + verts.Length);
        var vertexWeights = new List<BoneWeight1>(8);
        int k = 0, changed = 0;

        for (int v = 0; v < verts.Length; v++)
        {
            vertexWeights.Clear();
            for (int i = 0; i < counts[v]; i++) vertexWeights.Add(weights[k++]);

            foreach (var leg in legs)
            {
                float w = LegWeight(verts[v], leg.a, leg.b);
                if (w <= 0f) continue;
                Blend(vertexWeights, leg.bone, w);
                changed++;
            }

            vertexWeights.Sort((x, y) => y.weight.CompareTo(x.weight));
            outCounts.Add((byte)vertexWeights.Count);
            outWeights.AddRange(vertexWeights);
        }

        using var nc = new NativeArray<byte>(outCounts.ToArray(), Allocator.Temp);
        using var nw = new NativeArray<BoneWeight1>(outWeights.ToArray(), Allocator.Temp);
        mesh.SetBoneWeights(nc, nw);
        return changed;
    }

    static float LegWeight(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        float t = Vector3.Dot(p - a, ab) / ab.sqrMagnitude;
        if (t < -0.2f || t > 1f) return 0f;
        float d = (p - (a + ab * Mathf.Clamp01(t))).magnitude;
        float radial = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FullRadius, FadeRadius, d));
        float height = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStartT, FadeEndT, t));
        return MaxLegWeight * radial * height;
    }

    // 기존 웨이트를 (1 − w)로 줄이고 그 몫을 다리 뼈에 준다.
    static void Blend(List<BoneWeight1> list, int bone, float w)
    {
        bool found = false;
        for (int i = 0; i < list.Count; i++)
        {
            var bw = list[i];
            bw.weight *= 1f - w;
            if (bw.boneIndex == bone) { bw.weight += w; found = true; }
            list[i] = bw;
        }
        if (!found) list.Add(new BoneWeight1 { boneIndex = bone, weight = w });
    }

    static int IndexOf(Transform[] bones, string name)
    {
        for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == name) return i;
        throw new System.Exception($"[CoatLegWeightBaker] 뼈 {name}이 코트 렌더러에 없다.");
    }
}
