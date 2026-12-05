using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// <c>Explore_Tutorial</c> 씬 환경 정리(docs/ExploreTutorialStreet) — 멱등 메뉴 둘.
/// <b>Apply Lighting</b>: 씬 환경광 · 달빛(플레이 화면 기준으로 맞춘 값)과 새벽 사무실 보충광을 적용하고 조명 데이터를 다시 생성한다.
/// ⚠ 플레이 · 빌드는 실시간 RenderSettings가 아니라 생성된 LightingData의 환경광을 읽는다. ⚠ 함께 불려 오는 <c>CombatRig</c>에
/// 조명 데이터(라이트 프로브)가 있으면 이 씬 물체가 그 프로브로 비춰진다 — CombatRig는 조명 데이터를 갖지 않는다(2026-12-03 제거).
/// <b>Add Camera Colliders</b>: 탐색 카메라(<c>CombatRig/Cam_Explore</c>)의 <c>CinemachineDeoccluder</c>(Cinemachine 3의 콜라이더)는
/// Default 레이어 콜라이더에 부딪혀 카메라를 안쪽으로 당긴다 — 골목 건물 · 바닥 · 술집 벽에 콜라이더가 없어 카메라가 맵 밖으로 나갔다.
/// 건물 · 바닥 · 벽에 박스 콜라이더를 달고, 맵이 끊긴 곳(골목 시작 뒤)은 보이지 않는 차단 벽으로 막는다.
/// 플레이어는 키네마틱 · 위치 대입으로 움직이므로 이 콜라이더에 밀리지 않는다. 작은 소품에는 달지 않는다(카메라가 튄다).
/// </summary>
public static class ExploreTutorialSetup
{
    // tuned against PLAY-mode captures (2026-12-03): alley Start / Mid / End dark 58 / 62 / 62 %.
    // ⚠ play mode and builds read the ambient from the scene's generated LightingData, not the live RenderSettings —
    //   so this menu regenerates lighting (no baked GI) after changing it.
    private static readonly Color Ambient = new Color(0.15f, 0.16f, 0.24f);
    private const float MoonIntensity = 0.4f;

    [MenuItem("Tools/Explore Tutorial/Apply Lighting")]
    public static void ApplyLighting()
    {
        var scene = SceneManager.GetActiveScene();
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Ambient;
        RenderSettings.ambientSkyColor = Ambient;
        var moon = Find(scene, "Directional Light")?.GetComponent<Light>();
        if (moon != null) { Undo.RecordObject(moon, "Apply Lighting"); moon.intensity = MoonIntensity; }

        // the dawn office was lit mostly by the old ambient (QA BUG-2) — a cool fill keeps it readable
        var office = Find(scene, "OfficeDawn");
        if (office != null)
        {
            var fillT = office.transform.Find("Light_DawnFill");
            var fill = fillT ? fillT.GetComponent<Light>() : null;
            if (fill == null)
            {
                var go = new GameObject("Light_DawnFill");
                Undo.RegisterCreatedObjectUndo(go, "Apply Lighting");
                go.transform.SetParent(office.transform, false);
                fill = go.AddComponent<Light>();
            }
            fill.transform.position = new Vector3(80f, 2.2f, -60.6f);
            fill.type = LightType.Point;
            fill.color = ArtDirectionData.PaletteColor("fluorescent", Color.white);
            fill.intensity = 1.0f;
            fill.range = 6f;
            fill.shadows = LightShadows.None;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Lightmapping.BakeAsync();   // ExploreTutorial_Lighting has baked/realtime GI off — this only stores ambient + reflection
        Debug.Log("[ExploreTutorial] 조명 적용 — 환경광 · 달빛, 새벽 사무실 보충광, 조명 데이터 다시 생성 중(끝나면 씬 저장)");
    }

    [MenuItem("Tools/Explore Tutorial/Add Camera Colliders")]
    public static void AddCameraColliders()
    {
        var scene = SceneManager.GetActiveScene();
        int added = 0;
        void Solid(Transform root, System.Func<Transform, bool> pick)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!pick(r.transform) || r.GetComponent<Collider>() != null) continue;
                var c = Undo.AddComponent<BoxCollider>(r.gameObject);   // fits the mesh bounds
                c.isTrigger = false;
                r.gameObject.layer = 0;                                   // Default — what the Deoccluder collides against
                added++;
            }
        }

        var alley = Find(scene, "Alley")?.transform;
        Solid(alley?.Find("Set_BackAlley"), t => t.name.StartsWith("Bldg_") || t.name == "Ground");
        // the whole facade incl. the sliding doors and window — the door opening let the camera slip behind it (QA BUG-4)
        Solid(alley?.Find("Set_BarFacade"), t => t.name.StartsWith("Wall_") || t.name == "Eave" || t.name.StartsWith("Door_") || t.name.StartsWith("Window_") || t.name.StartsWith("Batten_"));
        var bar = Find(scene, "Bar")?.transform;
        Solid(bar?.Find("Set_BarInterior"), t => t.name.StartsWith("Wall_") || t.name.StartsWith("Wainscot") || t.name == "Ceiling" || t.name == "Floor" || t.name == "BackCabinet");
        foreach (var n in new[] { "Inner_Ceiling", "Inner_FrontWall" }) Solid(bar?.Find(n), _ => true);

        // where the map simply ends: behind the alley start, and above the bar facade roof line
        if (alley != null)
        {
            var group = alley.Find("CameraBlockers");
            if (group == null) group = new GameObject("CameraBlockers").transform;
            if (group.parent != alley) { Undo.RegisterCreatedObjectUndo(group.gameObject, "Add Camera Colliders"); group.SetParent(alley, false); }
            Blocker(group, "Blocker_AlleyStart", new Vector3(0, 7f, -1.1f), new Vector3(6.2f, 14f, 0.2f));
            Blocker(group, "Blocker_AlleyEnd", new Vector3(0, 7f, 32.35f), new Vector3(6.2f, 14f, 0.2f));   // just behind the bar facade (z 32)
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ExploreTutorial] 카메라 콜라이더 {added}개 추가 + 차단 벽");
    }

    private static void Blocker(Transform parent, string name, Vector3 pos, Vector3 size)
    {
        var t = parent.Find(name);
        var go = t ? t.gameObject : new GameObject(name);
        if (!t) { Undo.RegisterCreatedObjectUndo(go, "Add Camera Colliders"); go.transform.SetParent(parent, false); }
        go.layer = 0;
        go.transform.position = pos;
        var c = go.GetComponent<BoxCollider>();
        if (c == null) c = go.AddComponent<BoxCollider>();   // not ?? — Unity's fake null slips through it
        c.size = size;
        c.isTrigger = false;
    }

    private static GameObject Find(Scene scene, string rootName) =>
        scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName)
        ?? scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == rootName)?.gameObject;
}
