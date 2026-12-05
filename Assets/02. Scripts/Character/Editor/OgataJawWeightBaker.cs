using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 오가타 얼굴 메시(<c>Head</c>)의 턱 정점 웨이트를 <c>neck</c>에서 <c>head</c>로 옮긴 복사본을 굽고, 열린 씬의 오가타 인스턴스에 끼운다.
///
/// <para><b>왜</b>: Charakuru 리깅이 턱끝 · 아래턱 아랫면을 <c>neck</c>에 최대 100% 묶었다(Jaw 뼈는 없다).
/// 머리가 목에 대해 돌면(대화 Idle의 끄덕임) 턱만 목 자리에 남아 턱이 따로 움직이는 것처럼 보인다.</para>
///
/// <para>목 축에서 수평으로 먼 정점일수록 <c>neck</c> 몫을 <c>head</c>로 넘긴다 — 목 둘레(목덜미 · 귀 아래 턱 모서리)는 원래 웨이트를 둬
/// 몸 메시 목과의 이음이 그대로다. 원본은 언제나 VRM 임포트 메시에서 다시 읽는다(<c>OgataCoatWeightBaker</c>와 같은 규칙).</para>
/// </summary>
public static class OgataJawWeightBaker
{
    const string OutputPath = "Assets/06. Models/Ogata/Ogata_HeadJawWeighted.asset";
    const string SourcePath = "Assets/06. Models/Ogata/Ogata.vrm";
    const string HeadName = "Head";

    // 목 축에서의 수평 거리(m). KeepRadius 안은 원래 웨이트, MoveRadius 밖은 neck 몫을 전부 head로.
    // 목 앞면 ≈ 0.04, 턱끝 ≈ 0.12.
    const float KeepRadius = 0.06f;
    const float MoveRadius = 0.10f;

    [MenuItem("Tools/Ogata/Bake Jaw Head Weights (open scenes)")]
    public static void Bake()
    {
        int fixedCount = 0;
        for (int s = 0; s < EditorSceneManager.sceneCount; s++)
        foreach (GameObject root in EditorSceneManager.GetSceneAt(s).GetRootGameObjects())
        foreach (Animator animator in root.GetComponentsInChildren<Animator>(true))
        {
            if (AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(animator.gameObject)) != SourcePath) continue;
            if (BakeFor(animator)) fixedCount++;
        }
        Debug.Log($"[OgataJawWeightBaker] 오가타 {fixedCount}명에 {OutputPath}를 끼웠다.");
    }

    static bool BakeFor(Animator animator)
    {
        SkinnedMeshRenderer head = null;
        foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == HeadName) head = r;
        Transform neckBone = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
        Transform headBone = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        var sourceRenderer = head != null ? PrefabUtility.GetCorrespondingObjectFromSource(head) : null;
        Mesh source = sourceRenderer != null ? sourceRenderer.sharedMesh : head != null ? head.sharedMesh : null;
        int iNeck = head != null ? System.Array.IndexOf(head.bones, neckBone) : -1;
        int iHead = head != null ? System.Array.IndexOf(head.bones, headBone) : -1;
        if (source == null || iNeck < 0 || iHead < 0) { Debug.LogError("[OgataJawWeightBaker] Head 메시나 neck/head 뼈를 못 찾았다.", animator); return false; }

        var mesh = Object.Instantiate(source);
        mesh.name = "Ogata_HeadJawWeighted";
        int changed = Reweight(mesh, head.transform.localToWorldMatrix, animator.transform, neckBone.position, iNeck, iHead);

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(OutputPath);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, OutputPath);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(head, "Ogata jaw weights");
        head.sharedMesh = mesh;
        EditorSceneManager.MarkSceneDirty(head.gameObject.scene);
        Debug.Log($"[OgataJawWeightBaker] Head 정점 {mesh.vertexCount}개 중 {changed}개의 neck 웨이트를 head로 옮겼다.", animator);
        return true;
    }

    /// <summary>바인드 자세(편집 모드)의 월드 좌표에서 목 축(캐릭터 위 방향)까지의 수평 거리로 옮길 몫을 정한다.</summary>
    static int Reweight(Mesh mesh, Matrix4x4 meshToWorld, Transform character, Vector3 neckPos, int iNeck, int iHead)
    {
        Vector3[] v = mesh.vertices;
        BoneWeight[] w = mesh.boneWeights;
        Vector3 up = character.up;
        int changed = 0;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 d = meshToWorld.MultiplyPoint3x4(v[i]) - neckPos;
            float k = Mathf.InverseLerp(KeepRadius, MoveRadius, Vector3.ProjectOnPlane(d, up).magnitude);
            if (k <= 0f) continue;

            BoneWeight b = w[i];
            float moved = 0f;
            if (b.boneIndex0 == iNeck) { moved += b.weight0 * k; b.weight0 *= 1f - k; }
            if (b.boneIndex1 == iNeck) { moved += b.weight1 * k; b.weight1 *= 1f - k; }
            if (b.boneIndex2 == iNeck) { moved += b.weight2 * k; b.weight2 *= 1f - k; }
            if (b.boneIndex3 == iNeck) { moved += b.weight3 * k; b.weight3 *= 1f - k; }
            if (moved <= 0f) continue;

            // head 슬롯이 있으면 거기에 더하고, 없으면 빈 슬롯에 head를 넣는다.
            if (b.boneIndex0 == iHead) b.weight0 += moved;
            else if (b.boneIndex1 == iHead) b.weight1 += moved;
            else if (b.boneIndex2 == iHead) b.weight2 += moved;
            else if (b.boneIndex3 == iHead) b.weight3 += moved;
            else if (b.weight1 <= 0f) { b.boneIndex1 = iHead; b.weight1 = moved; }
            else if (b.weight2 <= 0f) { b.boneIndex2 = iHead; b.weight2 = moved; }
            else if (b.weight3 <= 0f) { b.boneIndex3 = iHead; b.weight3 = moved; }
            else { Debug.LogWarning($"[OgataJawWeightBaker] 정점 {i}: 빈 슬롯이 없어 건너뛴다."); continue; }
            w[i] = Sort(b);
            changed++;
        }
        mesh.boneWeights = w;
        return changed;
    }

    /// <summary>Unity는 슬롯이 무게 내림차순이길 기대한다.</summary>
    static BoneWeight Sort(BoneWeight b)
    {
        var idx = new[] { b.boneIndex0, b.boneIndex1, b.boneIndex2, b.boneIndex3 };
        var wt = new[] { b.weight0, b.weight1, b.weight2, b.weight3 };
        System.Array.Sort(wt, idx);
        System.Array.Reverse(wt); System.Array.Reverse(idx);
        return new BoneWeight
        {
            boneIndex0 = idx[0], weight0 = wt[0], boneIndex1 = idx[1], weight1 = wt[1],
            boneIndex2 = idx[2], weight2 = wt[2], boneIndex3 = idx[3], weight3 = wt[3],
        };
    }
}
