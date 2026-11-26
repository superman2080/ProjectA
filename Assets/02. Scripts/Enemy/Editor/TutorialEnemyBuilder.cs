using System.Collections.Generic;
using System.Linq;
using EnemySpace;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 튜토리얼 적(한냐 가면 야쿠자) 프리팹을 FBX에서 다시 만든다 — docs/TutorialScenario H-1 · H-2.
/// charakuru가 모델을 다시 내보내면 이 메뉴 한 번으로 같은 결과가 나온다(멱등).
///
/// <para><b>왜 가면을 합치는가</b>: 시체 굽기(<c>MeshSliceBakerWindow</c>)는 본이 가장 많은 SkinnedMeshRenderer
/// <b>하나</b>만 자른다. 가면이 따로 있으면 베였을 때 가면이 사라진다.</para>
/// </summary>
public static class TutorialEnemyBuilder
{
    const string ModelDir = "Assets/06. Models/Tutorial/Enemy_HannyaYakuza";
    const string FbxPath = ModelDir + "/HannyaYakuza.fbx";
    const string CombinedPath = ModelDir + "/HannyaYakuza_Combined.asset";
    const string KatanaPath = "Assets/06. Models/Weapons/Weapon_Katana_Enemy.fbx";
    const string TemplatePrefab = "Assets/03. Prefabs/Stage1Enemy/Enemy_Stage1.prefab";
    const string OutPrefab = "Assets/03. Prefabs/TutorialEnemy/Enemy_HannyaYakuza.prefab";
    const int TextureMaxSize = 2048;
    const float GripFromGuard = 0.08f;          // 소켓(손바닥 가운데)이 코등이에서 손잡이 쪽으로 이만큼
    const float BladeTip = 0.735f, BladeBase = 0.06f;

    [MenuItem("Tools/Tutorial Enemy/Build Hannya Yakuza")]
    public static void Build()
    {
        LimitTextures();
        var combined = BuildCombinedMesh(out var materials);
        BuildPrefab(combined, materials);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TutorialEnemyBuilder] 완료 — {OutPrefab}");
    }

    static void LimitTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModelDir + "/Textures" }))
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (imp.maxTextureSize == TextureMaxSize) continue;
            imp.maxTextureSize = TextureMaxSize;
            imp.SaveAndReimport();
        }
    }

    /// <summary>몸 + 가면을 몸 렌더러 공간의 메시 하나로(서브메시 = 몸 재질들 + 가면).</summary>
    static Mesh BuildCombinedMesh(out Material[] materials)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        var smrs = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var body = smrs.OrderByDescending(r => r.bones.Length).First();
        var mask = smrs.First(r => r != body);

        var b = body.sharedMesh;
        var m = mask.sharedMesh;
        var bodyBones = body.bones.ToList();
        var bodyBind = b.bindposes;
        var maskBind = m.bindposes;

        var verts = new List<Vector3>(b.vertices);
        var normals = new List<Vector3>(b.normals);
        var tangents = new List<Vector4>(b.tangents);
        var uvs = new List<Vector2>(); b.GetUVs(0, uvs);
        var weights = new List<BoneWeight>(b.boneWeights);

        var maskUvs = new List<Vector2>(); m.GetUVs(0, maskUvs);
        var mv = m.vertices; var mn = m.normals; var mt = m.tangents; var mw = m.boneWeights;
        bool hasTangents = tangents.Count == b.vertexCount && mt.Length == m.vertexCount;

        for (int i = 0; i < m.vertexCount; i++)
        {
            var w = mw[i];
            int maskBone = w.boneIndex0;
            int bodyBone = bodyBones.IndexOf(mask.bones[maskBone]);
            if (bodyBone < 0)
            {
                Debug.LogError($"[TutorialEnemyBuilder] 가면 본 '{mask.bones[maskBone].name}'이 몸 본 목록에 없습니다.");
                materials = null; return null;
            }

            // 같은 본 아래에서 가면의 바인드 공간 → 몸의 바인드 공간(가면은 head 본 100%)
            var toBody = bodyBind[bodyBone].inverse * maskBind[maskBone];
            verts.Add(toBody.MultiplyPoint3x4(mv[i]));
            normals.Add(toBody.MultiplyVector(mn[i]).normalized);
            if (hasTangents)
            {
                var t3 = toBody.MultiplyVector(mt[i]).normalized;
                tangents.Add(new Vector4(t3.x, t3.y, t3.z, mt[i].w));
            }
            uvs.Add(i < maskUvs.Count ? maskUvs[i] : Vector2.zero);
            weights.Add(new BoneWeight { boneIndex0 = bodyBone, weight0 = 1f });
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(CombinedPath);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "HannyaYakuza_Combined";
        mesh.indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        if (hasTangents) mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.boneWeights = weights.ToArray();
        mesh.bindposes = bodyBind;

        mesh.subMeshCount = b.subMeshCount + m.subMeshCount;
        for (int s = 0; s < b.subMeshCount; s++) mesh.SetTriangles(b.GetTriangles(s), s);
        int offset = b.vertexCount;
        for (int s = 0; s < m.subMeshCount; s++)
            mesh.SetTriangles(m.GetTriangles(s).Select(ix => ix + offset).ToArray(), b.subMeshCount + s);
        mesh.RecalculateBounds();

        if (fresh) AssetDatabase.CreateAsset(mesh, CombinedPath);
        else EditorUtility.SetDirty(mesh);

        materials = body.sharedMaterials.Concat(mask.sharedMaterials).ToArray();
        return mesh;
    }

    static void BuildPrefab(Mesh combined, Material[] materials)
    {
        if (combined == null) return;

        var template = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePrefab);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath));
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "Enemy_HannyaYakuza";

        try
        {
            // 렌더러: 몸 하나에 합친 메시, 가면 오브젝트는 지운다
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body = smrs.OrderByDescending(r => r.bones.Length).First();
            foreach (var r in smrs) if (r != body) Object.DestroyImmediate(r.gameObject);
            body.sharedMesh = combined;
            body.sharedMaterials = materials;
            body.updateWhenOffscreen = false;

            // 애니메이터: 템플릿 컨트롤러 + 이 모델의 아바타
            var anim = go.GetComponent<Animator>();
            var tAnim = template.GetComponent<Animator>();
            anim.runtimeAnimatorController = tAnim.runtimeAnimatorController;
            anim.applyRootMotion = false;
            anim.cullingMode = tAnim.cullingMode;
            anim.updateMode = tAnim.updateMode;

            // EnemyView: 템플릿 값 전부, 애니메이터 참조만 이 모델로
            var view = go.AddComponent<EnemyView>();
            EditorUtility.CopySerialized(template.GetComponent<EnemyView>(), view);
            var vso = new SerializedObject(view);
            vso.FindProperty("animator").objectReferenceValue = anim;
            vso.ApplyModifiedPropertiesWithoutUndo();

            // 카타나: 오른손 소켓, 칼날은 검지 쪽으로 · 날은 손가락 마디 앞쪽
            var socket = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "Socket_Katana_R");
            var idx = anim.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var lit = anim.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var mid = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 bladeUp = (idx.position - lit.position).normalized;
            Vector3 edge = Vector3.ProjectOnPlane(mid.position - hand.position, bladeUp).normalized;
            var katana = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KatanaPath));
            PrefabUtility.UnpackPrefabInstance(katana, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            katana.name = "Katana";
            katana.transform.SetParent(socket, false);
            katana.transform.rotation = Quaternion.LookRotation(edge, bladeUp);
            katana.transform.position = socket.position + bladeUp * GripFromGuard;

            // 칼 트레일: 템플릿 설정 그대로, 두 점만 이 칼날에
            var tTrail = template.GetComponentInChildren<Hovl.HS_SwordMeshTrail>(true);
            var a = new GameObject("Trail Point A").transform; a.SetParent(katana.transform, false); a.localPosition = new Vector3(0f, BladeTip, 0f);
            var bpt = new GameObject("Trail Point B").transform; bpt.SetParent(katana.transform, false); bpt.localPosition = new Vector3(0f, BladeBase, 0f);
            var trail = katana.AddComponent<Hovl.HS_SwordMeshTrail>();
            EditorUtility.CopySerialized(tTrail, trail);
            var tso = new SerializedObject(trail);
            tso.FindProperty("pointA").objectReferenceValue = a;
            tso.FindProperty("pointB").objectReferenceValue = bpt;
            tso.ApplyModifiedPropertiesWithoutUndo();

            // 트레일을 붙이면 부모 쪽에 이벤트 수신자가 자동으로 붙는다(DisallowMultipleComponent) — 있으면 그것을 쓴다.
            var events = go.GetComponentInChildren<Hovl.HS_SwordTrailAnimationEvents>(true);
            if (events != null && events.gameObject != go) Object.DestroyImmediate(events);
            events = go.GetComponent<Hovl.HS_SwordTrailAnimationEvents>();
            if (events == null) events = go.AddComponent<Hovl.HS_SwordTrailAnimationEvents>();
            EditorUtility.CopySerialized(template.GetComponent<Hovl.HS_SwordTrailAnimationEvents>(), events);
            var eso = new SerializedObject(events);
            var list = eso.FindProperty("swordTrails");
            list.ClearArray(); list.InsertArrayElementAtIndex(0);
            list.GetArrayElementAtIndex(0).objectReferenceValue = trail;
            eso.ApplyModifiedPropertiesWithoutUndo();

            // 처치 때 떨어뜨릴 칼(H-5)
            var dso = new SerializedObject(view);
            var dw = dso.FindProperty("droppedWeapon");
            if (dw != null) { dw.objectReferenceValue = katana.transform; dso.ApplyModifiedPropertiesWithoutUndo(); }

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(OutPrefab));
            PrefabUtility.SaveAsPrefabAsset(go, OutPrefab);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
