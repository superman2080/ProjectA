using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 오가타 코트(흔들림 부위로 분리된 <c>Spring_02_coat</c>)의 어깨 · 소매 정점 웨이트를 몸 메시에서 옮겨 온 복사본을 굽고,
/// 열린 씬의 오가타 배우에 끼운다.
///
/// <para><b>왜</b>: Charakuru 리깅에서 코트의 어깨 · 소매 윗부분이 팔이 아니라 <c>upperChest</c>에 크게 묶였다.
/// 팔을 내리면 그 부분만 T포즈 자리에 남아 어깨가 붕 뜬다(Idle에서 날개처럼 뻗는다). 몸 메시(<c>Body</c>)는 팔 웨이트가 정상이라
/// 가슴 높이 위의 코트 정점은 가장 가까운 몸 정점의 웨이트를 그대로 쓰고, 허리 아래 자락은 원래 흔들림 웨이트를 둔다.</para>
///
/// <para>원본은 언제나 VRM 임포트 메시에서 다시 읽는다 — 여러 번 구워도 누적되지 않는다(<c>CoatLegWeightBaker</c>와 같은 규칙).</para>
/// </summary>
public static class OgataCoatWeightBaker
{
    const string OutputPath = "Assets/06. Models/Ogata/Ogata_CoatArmWeighted.asset";
    const string CoatName = "Spring_02_coat";
    const string BodyName = "Body";
    const string ActorName = "Actor_Ogata";

    // 골반 높이 기준(m). 이 위는 몸 웨이트 100%, FadeFrom 아래는 원래 웨이트.
    const float FullAboveHips = 0.30f;
    const float FadeFromHips = 0.12f;

    [MenuItem("Tools/Ogata/Bake Coat Arm Weights (open scenes)")]
    public static void Bake()
    {
        int fixedActors = 0;
        for (int s = 0; s < EditorSceneManager.sceneCount; s++)
        {
            foreach (GameObject root in EditorSceneManager.GetSceneAt(s).GetRootGameObjects())
            foreach (Animator animator in root.GetComponentsInChildren<Animator>(true))
            {
                if (animator.name != ActorName) continue;
                if (BakeFor(animator)) fixedActors++;
            }
        }
        Debug.Log($"[OgataCoatWeightBaker] 오가타 배우 {fixedActors}명에 {OutputPath}를 끼웠다.");
    }

    static bool BakeFor(Animator animator)
    {
        SkinnedMeshRenderer coat = null, body = null;
        foreach (var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name == CoatName) coat = r;
            if (r.name == BodyName) body = r;
        }
        if (coat == null || body == null) { Debug.LogError($"[OgataCoatWeightBaker] {CoatName} 또는 {BodyName} 렌더러가 없다.", animator); return false; }

        // 원본은 VRM 프리팹 쪽 렌더러의 메시(씬 인스턴스가 이미 구운 메시를 들고 있어도 원본에서 다시 굽는다).
        var sourceCoat = PrefabUtility.GetCorrespondingObjectFromSource(coat);
        Mesh source = sourceCoat != null ? sourceCoat.sharedMesh : coat.sharedMesh;
        Transform hips = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (source == null || hips == null) { Debug.LogError("[OgataCoatWeightBaker] 원본 메시나 골반 뼈를 못 찾았다.", animator); return false; }

        var mesh = Object.Instantiate(source);
        mesh.name = "Ogata_CoatArmWeighted";
        int fromBody = Reweight(mesh, coat, body, hips.position.y);
        int onArms = ReweightArms(mesh, coat, animator);

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(OutputPath);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, OutputPath);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(coat, "Ogata coat weights");
        coat.sharedMesh = mesh;
        EditorSceneManager.MarkSceneDirty(coat.gameObject.scene);
        Debug.Log($"[OgataCoatWeightBaker] 코트 정점 {mesh.vertexCount}개 중 가슴 위 {fromBody}개는 몸 웨이트, 그중 팔 축 {onArms}개는 팔 뼈로.", animator);
        return true;
    }

    /// <summary>
    /// 어깨 관절보다 바깥(T포즈에서 팔이 뻗은 쪽)의 코트 정점은 팔 축에 투영해 그 구간의 팔 뼈에 붙인다.
    /// 가장 가까운 몸 정점만으로는 안 된다 — 어깨 위 몸 정점부터가 <c>upperChest</c>에 묶여 있어 소매 윗부분이 그대로 남는다.
    /// 관절 근처(±<see cref="JointBlend"/>)는 앞뒤 뼈를 섞는다.
    /// </summary>
    const float JointBlend = 0.06f;

    static int ReweightArms(Mesh mesh, SkinnedMeshRenderer coat, Animator animator)
    {
        Vector3[] cv = mesh.vertices; BoneWeight[] cw = mesh.boneWeights;
        Matrix4x4 c2w = coat.transform.localToWorldMatrix;
        int changed = 0;
        foreach (bool left in new[] { true, false })
        {
            Transform sh = animator.GetBoneTransform(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
            Transform up = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lo = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hd = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (sh == null || up == null || lo == null || hd == null) continue;
            int iSh = IndexOf(coat.bones, sh), iUp = IndexOf(coat.bones, up), iLo = IndexOf(coat.bones, lo), iHd = IndexOf(coat.bones, hd);
            if (iUp < 0 || iLo < 0) continue;

            // 팔 축(어깨 관절 → 손). 축 거리(t, m)로 구간을 고른다.
            Vector3 a = sh.position, dir = (hd.position - a).normalized;
            float tUp = Vector3.Dot(up.position - a, dir), tLo = Vector3.Dot(lo.position - a, dir), tHd = Vector3.Dot(hd.position - a, dir);
            float armRadius = 0.16f; // 소매 · 어깨 패드까지

            for (int i = 0; i < cv.Length; i++)
            {
                Vector3 p = c2w.MultiplyPoint3x4(cv[i]);
                float t = Vector3.Dot(p - a, dir);
                if (t < tUp - JointBlend) continue;                       // 어깨 관절 안쪽(몸통)은 위에서 처리했다
                float radial = (p - (a + dir * t)).magnitude;
                if (radial > armRadius) continue;                         // 팔에서 먼 정점(코트 자락 등)은 그대로

                var nb = new BoneWeight();
                if (t < tUp + JointBlend && iSh >= 0) Pair(ref nb, iSh, iUp, Mathf.InverseLerp(tUp - JointBlend, tUp + JointBlend, t));
                else if (t < tLo - JointBlend) { nb.boneIndex0 = iUp; nb.weight0 = 1f; }
                else if (t < tLo + JointBlend) Pair(ref nb, iUp, iLo, Mathf.InverseLerp(tLo - JointBlend, tLo + JointBlend, t));
                else if (t < tHd - JointBlend || iHd < 0) { nb.boneIndex0 = iLo; nb.weight0 = 1f; }
                else Pair(ref nb, iLo, iHd, Mathf.InverseLerp(tHd - JointBlend, tHd + JointBlend, t));
                cw[i] = nb; changed++;
            }
        }
        mesh.boneWeights = cw;
        return changed;
    }

    static void Pair(ref BoneWeight w, int from, int to, float k)
    {
        w.boneIndex0 = from; w.weight0 = 1f - k; w.boneIndex1 = to; w.weight1 = k;
    }

    static int IndexOf(Transform[] bones, Transform bone)
    {
        for (int i = 0; i < bones.Length; i++) if (bones[i] == bone) return i;
        return -1;
    }

    /// <summary>바인드 자세(편집 모드 · 애니메이션 없음)의 월드 좌표로 가장 가까운 몸 정점을 찾는다.</summary>
    static int Reweight(Mesh mesh, SkinnedMeshRenderer coat, SkinnedMeshRenderer body, float hipsY)
    {
        Vector3[] cv = mesh.vertices;
        Mesh bodyMesh = body.sharedMesh;
        Vector3[] bv = bodyMesh.vertices;
        BoneWeight[] bw = bodyMesh.boneWeights;
        BoneWeight[] cw = mesh.boneWeights;

        Matrix4x4 c2w = coat.transform.localToWorldMatrix, b2w = body.transform.localToWorldMatrix;
        var bodyWorld = new Vector3[bv.Length];
        for (int i = 0; i < bv.Length; i++) bodyWorld[i] = b2w.MultiplyPoint3x4(bv[i]);

        // 몸 뼈 인덱스 → 코트 뼈 인덱스(이름으로). 코트에 없는 뼈는 버리고 나머지로 정규화한다.
        var coatIndex = new Dictionary<string, int>();
        for (int i = 0; i < coat.bones.Length; i++) if (coat.bones[i] != null) coatIndex[coat.bones[i].name] = i;
        int Map(int bodyBone) => bodyBone < body.bones.Length && body.bones[bodyBone] != null && coatIndex.TryGetValue(body.bones[bodyBone].name, out int ci) ? ci : -1;

        int changed = 0;
        for (int i = 0; i < cv.Length; i++)
        {
            Vector3 p = c2w.MultiplyPoint3x4(cv[i]);
            float t = Mathf.InverseLerp(hipsY + FadeFromHips, hipsY + FullAboveHips, p.y);
            if (t <= 0f) continue;

            // ponytail: 정점마다 몸 전체를 훑는 O(n·m). 한 번 굽는 에디터 툴이라 둔다(수 초). 느려지면 격자 버킷으로.
            int best = 0; float bestD = float.MaxValue;
            for (int j = 0; j < bodyWorld.Length; j++)
            {
                float d = (bodyWorld[j] - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = j; }
            }

            var w = new Dictionary<int, float>();
            void Add(int bone, float weight) { if (bone < 0 || weight <= 0f) return; w[bone] = (w.TryGetValue(bone, out float o) ? o : 0f) + weight; }
            BoneWeight from = bw[best], own = cw[i];
            Add(Map(from.boneIndex0), from.weight0 * t); Add(Map(from.boneIndex1), from.weight1 * t);
            Add(Map(from.boneIndex2), from.weight2 * t); Add(Map(from.boneIndex3), from.weight3 * t);
            Add(own.boneIndex0, own.weight0 * (1f - t)); Add(own.boneIndex1, own.weight1 * (1f - t));
            Add(own.boneIndex2, own.weight2 * (1f - t)); Add(own.boneIndex3, own.weight3 * (1f - t));

            var list = new List<KeyValuePair<int, float>>(w);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            float sum = 0f; for (int k = 0; k < list.Count && k < 4; k++) sum += list[k].Value;
            if (sum <= 0f) continue;
            var nb = new BoneWeight();
            if (list.Count > 0) { nb.boneIndex0 = list[0].Key; nb.weight0 = list[0].Value / sum; }
            if (list.Count > 1) { nb.boneIndex1 = list[1].Key; nb.weight1 = list[1].Value / sum; }
            if (list.Count > 2) { nb.boneIndex2 = list[2].Key; nb.weight2 = list[2].Value / sum; }
            if (list.Count > 3) { nb.boneIndex3 = list[3].Key; nb.weight3 = list[3].Value / sum; }
            cw[i] = nb;
            changed++;
        }
        mesh.boneWeights = cw;
        return changed;
    }
}
