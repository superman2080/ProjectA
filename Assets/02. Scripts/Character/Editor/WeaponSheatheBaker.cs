using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 납도 무기 자세 굽기(docs/WeaponSheathe). 옛 프리팹에 클립을 재생해(Animator + PlayableGraph, 루트 모션 꺼짐 —
/// <c>ClipMarkPreview</c>와 같은 경로) 옛 칼·칼집 위치를 새 모델 뼈 기준으로 옮겨 잰다. 두 모델을 원점에 세우고
/// 같은 클립·같은 시각으로 포즈를 맞춘 뒤 옮기는 방식은 결정 1-A(손 소켓)와 같다.
///
/// 산출: <c>Player_KiraGirl</c>의 소켓 둘(납도 자리 칼집 · 칼집 안 칼) + <see cref="WeaponHolder"/>의 Release 표.
/// 다시 눌러도 된다(소켓·컴포넌트를 찾아 값만 갱신).
/// </summary>
public static class WeaponSheatheBaker
{
    private const string KiraPath = "Assets/03. Prefabs/Player_KiraGirl.prefab";
    private const string OldPath = "Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab";
    private const string ReleasePath = "Assets/05. Animations/Clip/Special/Release.anim";
    private static readonly string[] SheathedClipPaths =
    {
        "Assets/05. Animations/Clip/Idle/Katana_Idle.anim",
        "Assets/05. Animations/Clip/Move/Sp_Walk.anim",
    };
    private const float Rate = 30f;

    [MenuItem("Tools/Weapon Sheathe/Bake Player_KiraGirl")]
    public static void BakeMenu() => Debug.Log(Bake());

    public static string Bake()
    {
        var release = AssetDatabase.LoadAssetAtPath<AnimationClip>(ReleasePath);
        var oldGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(OldPath));
        var kiraGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(KiraPath));
        try
        {
            oldGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            kiraGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var oldAnim = oldGo.GetComponent<Animator>();
            var kiraAnim = kiraGo.GetComponent<Animator>();
            var oldBlade = FindObject(oldGo, "Weapon_Katana_01_Blade");
            var oldSheath = FindObject(oldGo, "Weapon_Katana_01_sheath");
            var hips = kiraAnim.GetBoneTransform(HumanBodyBones.Hips);
            var handL = kiraAnim.GetBoneTransform(HumanBodyBones.LeftHand);
            var handR = kiraAnim.GetBoneTransform(HumanBodyBones.RightHand);

            // 납도 자리(칼집 · hips 기준)와 칼집 안 칼(칼집 기준) — 납도 클립 전 구간 평균.
            var waistP = new List<Vector3>(); var waistR = new List<Quaternion>();
            var bladeP = new List<Vector3>(); var bladeR = new List<Quaternion>();
            foreach (var path in SheathedClipPaths)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                for (float t = 0f; t <= clip.length; t += 1f / Rate)
                {
                    Sample(oldAnim, clip, t); Sample(kiraAnim, clip, t);
                    waistP.Add(hips.InverseTransformPoint(oldSheath.position));
                    waistR.Add(Quaternion.Inverse(hips.rotation) * oldSheath.rotation);
                    bladeP.Add(oldSheath.InverseTransformPoint(oldBlade.position));
                    bladeR.Add(Quaternion.Inverse(oldSheath.rotation) * oldBlade.rotation);
                }
            }

            // Release 표 — 칼집은 hand.L 기준, 칼은 hand.R 기준과 칼집 기준 둘(들어가는 구간에서 갈아탄다).
            int frames = Mathf.CeilToInt(release.length * Rate) + 1;
            var sp = new Vector3[frames]; var sr = new Quaternion[frames];
            var hp = new Vector3[frames]; var hr = new Quaternion[frames];
            var bp = new Vector3[frames]; var br = new Quaternion[frames];
            for (int i = 0; i < frames; i++)
            {
                float t = Mathf.Min(i / Rate, release.length);
                Sample(oldAnim, release, t); Sample(kiraAnim, release, t);
                sp[i] = handL.InverseTransformPoint(oldSheath.position);
                sr[i] = Quaternion.Inverse(handL.rotation) * oldSheath.rotation;
                hp[i] = handR.InverseTransformPoint(oldBlade.position);
                hr[i] = Quaternion.Inverse(handR.rotation) * oldBlade.rotation;
                bp[i] = oldSheath.InverseTransformPoint(oldBlade.position);
                br[i] = Quaternion.Inverse(oldSheath.rotation) * oldBlade.rotation;
            }

            Vector3 waistPos = Mean(waistP), bladePos = Mean(bladeP);
            Quaternion waistRot = Mean(waistR), bladeRot = Mean(bladeR);
            float waistSpread = MaxDistance(waistP, waistPos);

            // 프리팹에 쓴다.
            var root = PrefabUtility.LoadPrefabContents(KiraPath);
            try
            {
                var anim = root.GetComponent<Animator>();
                var pHips = anim.GetBoneTransform(HumanBodyBones.Hips);
                var pHandL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                var pBlade = FindObject(root, "Weapon_Katana_01_Blade");
                var pSheath = FindObject(root, "Weapon_Katana_01_sheath");
                var handSocket = FindObject(root, "WeaponSocket_R");
                var waistSocket = FindObject(root, "WeaponSocket_Waist");

                var sheathedWaist = Socket(pHips, "WeaponSocket_WaistSheathed", waistPos, waistRot);
                var sheathedBlade = Socket(pSheath, "SheathedBladeSocket", bladePos, bladeRot);

                var actionPlayer = root.GetComponentInChildren<CharacterActionPlayer>(true);
                var holder = actionPlayer.GetComponent<WeaponHolder>();
                if (holder == null) holder = actionPlayer.gameObject.AddComponent<WeaponHolder>(); // ?? 금지 — 에디터 가짜 null
                holder.EditorWire(pBlade, pSheath, handSocket, waistSocket, sheathedWaist, sheathedBlade, pHandL);
                holder.EditorSetBake(Rate, sp, sr, hp, hr, bp, br);
                EditorUtility.SetDirty(holder);

                var so = new SerializedObject(actionPlayer);
                so.FindProperty("weaponHolder").objectReferenceValue = holder;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, KiraPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            return $"[WeaponSheatheBaker] 납도 자리 p={waistPos:F3} r={waistRot.eulerAngles:F1} (흩어짐 최대 {waistSpread:0.000}m) · " +
                   $"칼집 안 칼 p={bladePos:F4} r={bladeRot.eulerAngles:F1} · Release 표 {frames}프레임";
        }
        finally
        {
            Object.DestroyImmediate(oldGo);
            Object.DestroyImmediate(kiraGo);
        }
    }

    private static Transform Socket(Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        var t = parent.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(parent, false); }
        t.SetLocalPositionAndRotation(pos, rot);
        return t;
    }

    /// <summary>바깥 노드(메시 없는 쪽) — 안쪽 같은 이름 노드가 메시를 든다.</summary>
    private static Transform FindObject(GameObject root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name && t.GetComponent<MeshRenderer>() == null) return t;
        return null;
    }

    private static void Sample(Animator animator, AnimationClip clip, float time)
    {
        animator.applyRootMotion = false;
        var graph = UnityEngine.Playables.PlayableGraph.Create("WeaponSheatheBaker");
        var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "out", animator);
        var playable = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
        UnityEngine.Playables.PlayableOutputExtensions.SetSourcePlayable(output, playable);
        UnityEngine.Playables.PlayableExtensions.SetTime(playable, time);
        UnityEngine.Playables.PlayableExtensions.SetTime(playable, time);
        graph.Evaluate(0f);
        graph.Destroy();
    }

    private static Vector3 Mean(List<Vector3> v)
    {
        Vector3 s = Vector3.zero;
        foreach (var x in v) s += x;
        return s / v.Count;
    }

    // ponytail: 쿼터니언 성분 평균(같은 반구로 맞춘 뒤 정규화). 흩어짐이 작을 때만 맞다 — 실측 수 도.
    private static Quaternion Mean(List<Quaternion> q)
    {
        Vector4 s = Vector4.zero;
        foreach (var x in q)
        {
            var v = new Vector4(x.x, x.y, x.z, x.w);
            if (Vector4.Dot(v, new Vector4(q[0].x, q[0].y, q[0].z, q[0].w)) < 0f) v = -v;
            s += v;
        }
        s.Normalize();
        return new Quaternion(s.x, s.y, s.z, s.w);
    }

    private static float MaxDistance(List<Vector3> v, Vector3 c)
    {
        float m = 0f;
        foreach (var x in v) m = Mathf.Max(m, Vector3.Distance(x, c));
        return m;
    }
}
