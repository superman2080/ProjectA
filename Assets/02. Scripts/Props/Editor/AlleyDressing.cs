using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 튜토리얼 탐색 골목 레벨 디자인(docs/ExploreTutorialStreet).
/// ① <b>Assemble Alley Kit</b>: <c>kit.json</c>(Tools/AssetPipeline/kit_building.py)의 파츠 FBX를 팔레트 재질로 조립해 모듈 프리팹을 만든다 — 세부 모델은 파츠별로 만들고 여기서 합친다.
/// ② <b>Dress Alley</b>: 열린 <c>Explore_Tutorial</c>의 <c>Alley/Dressing</c>을 지우고 다시 세운다(멱등). 자리는 건물 벽 · 기존 물체와 겹치지 않는 곳만 고른다.
/// ⚠ Z파이팅 금지 — 벽에 붙는 모듈은 kit의 벽 간격(5 mm)을 지키고, 바닥 위 판은 5 mm 띄운다. 기존 셸의 평면 창(<c>Win_*</c>)은 새 창을 단 자리에서 끈다.
/// </summary>
public static class AlleyDressing
{
    private const string KitRoot = "Assets/06. Models/Props/AlleyKit";
    private const string ModuleDir = "Assets/03. Prefabs/AlleyKit";
    private const string PaletteDir = "Assets/07. Materials/Palette";
    private const string PipelineRoot = "Assets/06. Models/Props/Pipeline";
    private const float WallX = 2.0f;        // wall faces at x = ±2.0 (Set_BackAlley)
    // the alley is 4 m between walls; the walk area is narrowed to ±1.35 so wall-side props (up to 0.6 m deep) stay outside it (QA BUG-1)
    private const float WalkHalfWidth = 1.35f;
    private const float EmissionScale = 0.8f; // stays under the bloom threshold (ArtDirection §3 — no glow)

    [Serializable] private class KitPart { public string material; public int triangles; }
    [Serializable] private class KitEntry { public string part; public float[] position; }

    // ---------- palette materials ----------

    public static Material Palette(string id)
    {
        string path = $"{PaletteDir}/PAL_{id}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder(PaletteDir)) Directory.CreateDirectory(PaletteDir);
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var root = ArtDirectionData.Load();
        var entry = root.palette.First(p => p.id == id);
        Color c = ArtDirectionData.PaletteColor(id, Color.magenta);
        mat.SetColor("_BaseColor", c);
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_Metallic", 0f);
        bool light = entry.role == "light";
        // emission colour first, then the keyword as a LocalKeyword — set the other way round the keyword was not kept (QA BUG-3)
        mat.SetColor("_EmissionColor", light ? c * EmissionScale : Color.black);
        mat.globalIlluminationFlags = light ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        mat.SetKeyword(new UnityEngine.Rendering.LocalKeyword(mat.shader, "_EMISSION"), light);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- ① kit ----------

    [MenuItem("Tools/Explore Tutorial/Assemble Alley Kit")]
    public static void AssembleKit()
    {
        var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText($"{KitRoot}/kit.json"));
        var parts = json["parts"].ToObject<Dictionary<string, KitPart>>();
        var modules = json["modules"].ToObject<Dictionary<string, KitEntry[]>>();
        if (!AssetDatabase.IsValidFolder(ModuleDir)) Directory.CreateDirectory(ModuleDir);
        AssetDatabase.Refresh();

        foreach (var kv in modules)
        {
            var root = new GameObject(kv.Key);
            foreach (var e in kv.Value)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitRoot}/Parts/{e.part}.fbx");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                inst.name = e.part;
                inst.transform.localPosition = new Vector3(e.position[0], e.position[1], e.position[2]);
                var mat = Palette(parts[e.part].material);
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            }
            PrefabUtility.SaveAsPrefabAsset(root, $"{ModuleDir}/{kv.Key}.prefab");
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[AlleyKit] 모듈 {modules.Count}개 조립");
    }

    // ---------- ② dressing ----------

    private class Occupied { public int side; public float z0, z1, y0, y1; public Transform source; }

    [MenuItem("Tools/Explore Tutorial/Dress Alley")]
    public static void DressAlley()
    {
        var alley = GameObject.Find("Alley");
        var shell = alley ? alley.transform.Find("Set_BackAlley") : null;
        if (shell == null) { Debug.LogError("[AlleyDressing] Explore_Tutorial의 Alley/Set_BackAlley가 없다."); return; }

        var old = alley.transform.Find("Dressing");
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var dressing = new GameObject("Dressing");
        Undo.RegisterCreatedObjectUndo(dressing, "Dress Alley");
        dressing.transform.SetParent(alley.transform, false);

        var walk = alley.transform.Find("WalkArea_Alley")?.GetComponent<BoxCollider>();
        if (walk != null)
        {
            Undo.RecordObject(walk, "Dress Alley");
            walk.size = new Vector3(WalkHalfWidth * 2f / walk.transform.lossyScale.x, walk.size.y, walk.size.z);
            walk.center = new Vector3(0, walk.center.y, walk.center.z);
        }

        var rng = new System.Random(1999);
        var buildings = shell.Cast<Transform>().Where(t => t.name.StartsWith("Bldg_")).Select(t => t.GetComponent<Renderer>().bounds).ToList();
        int placed = 0;
        var occupied = new List<Occupied>();
        foreach (var r in alley.GetComponentsInChildren<Renderer>())
        {
            var b = r.bounds;
            if (r.name.StartsWith("Bldg_") || r.name == "Ground" || r.name.StartsWith("Gutter") || r.name.StartsWith("Win_")) continue;
            if (Mathf.Abs(b.center.x) < 1.2f || b.size.z > 10f) continue;
            occupied.Add(new Occupied { side = b.center.x < 0 ? -1 : 1, z0 = b.min.z, z1 = b.max.z, y0 = b.min.y, y1 = b.max.y, source = r.transform });
        }
        bool Free(int side, float z0, float z1, float y0, float y1) =>
            !occupied.Any(o => o.side == side && o.z0 < z1 + 0.15f && z0 - 0.15f < o.z1 && o.y0 < y1 && y0 < o.y1);
        void Take(int side, float z0, float z1, float y0, float y1) => occupied.Add(new Occupied { side = side, z0 = z0, z1 = z1, y0 = y0, y1 = y1 });

        GameObject Wall(string module, int side, float z, float y, string group)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleDir}/{module}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Group(dressing, group));
            // module space: x along the wall, z outward — left wall faces +X, right wall faces -X
            go.transform.SetPositionAndRotation(new Vector3(side * WallX, y, z), Quaternion.Euler(0, side < 0 ? 90 : -90, 0));
            placed++;
            return go;
        }

        // 0) the exterior stair first — it starts ON THE GROUND and climbs 3 m to a landing (balcony module); the user caught a
        //    floating stair. Right wall only (local +X = world +Z there). The foot and the landing must be clear of existing
        //    ground objects and of the windows; windows behind it stay dark and lamps keep clear of it.
        float stairZ0 = float.NaN, stairZ1 = float.NaN;
        var windows = shell.Cast<Transform>().Where(t => t.name.StartsWith("Win_")).Select(t => t.GetComponent<Renderer>().bounds).ToList();
        bool WindowAt(int side, float z0, float z1, float y0, float y1) =>
            windows.Any(w => (w.center.x < 0 ? -1 : 1) == side && w.min.z - 0.1f < z1 && z0 < w.max.z + 0.1f && w.min.y - 0.1f < y1 && y0 < w.max.y + 0.1f);
        // the walls are dense with pipes and the shell's AC boxes; an AC box (only) may give way to the stair — it is switched off
        // tighter 5 cm margin here: the pipes stand 4.95 m apart and stair + landing need 4.6 m
        List<Occupied> Blockers(float z0, float z1, float y0, float y1) =>
            occupied.Where(o => o.side == 1 && o.z0 < z1 + 0.05f && z0 - 0.05f < o.z1 && o.y0 < y1 && y0 < o.y1).ToList();
        for (float z0 = 1.0f; z0 < 26f && float.IsNaN(stairZ0); z0 += 0.05f)
        {
            float z1 = z0 + 3.0f, l0 = z1, l1 = z1 + 1.6f;
            var foot = Blockers(z0, z1, 0f, 2.4f);
            if (foot.Any(o => o.source == null || !o.source.name.StartsWith("AC_"))) continue;
            if (Blockers(l0, l1, 2.85f, 4.1f).Count > 0 || WindowAt(1, l0, l1, 2.85f, 3.05f)) continue;
            foreach (var o in foot)
            {
                Undo.RecordObject(o.source.gameObject, "Dress Alley");
                o.source.gameObject.SetActive(false);
                occupied.Remove(o);
            }
            Wall("Mod_Stair", 1, z0 + 1.5f, 0f, "Upper");
            Wall("Mod_Balcony", 1, l0 + 0.8f, 2.9f, "Upper");   // landing: slab top at 3.0 = the top tread
            stairZ0 = z0; stairZ1 = l1;
            Take(1, z0, z1, 0f, 4f);
            Take(1, l0, l1, 2.85f, 4.1f);
        }
        if (float.IsNaN(stairZ0)) Debug.LogWarning("[AlleyDressing] 계단 자리 없음 — 계단 없이 진행");
        bool BehindStair(int side, float z) => side > 0 && z > stairZ0 - 0.5f && z < stairZ1 + 0.5f;

        // 1) windows replace the flat Win_* quads (same spots)
        foreach (Transform t in shell)
        {
            if (!t.name.StartsWith("Win_")) continue;
            var b = t.GetComponent<Renderer>().bounds;
            int side = b.center.x < 0 ? -1 : 1;
            double roll = rng.NextDouble();
            string mod = BehindStair(side, b.center.z) ? "Mod_WindowDark"
                : b.center.y < 4f && roll < 0.25 ? "Mod_WindowGrille" : roll < 0.55 ? "Mod_WindowDark" : roll < 0.8 ? "Mod_WindowLit" : "Mod_WindowCool";
            Wall(mod, side, b.center.z, b.center.y - 0.45f, "Windows");
            Undo.RecordObject(t.gameObject, "Dress Alley");
            t.gameObject.SetActive(false);   // flat quad would sit inside the new frame
            if (!BehindStair(side, b.center.z)) Take(side, b.center.z - 0.55f, b.center.z + 0.55f, b.center.y - 0.55f, b.center.y + 0.5f);
        }

        // 2) ground-floor equipment: back doors, gas meters — first free span per building
        foreach (var bb in buildings)
        {
            int side = bb.center.x < 0 ? -1 : 1;
            foreach (var (mod, width, h, chance) in new[] { ("Mod_BackDoor", 1.4f, 2.4f, 0.55), ("Mod_GasMeter", 0.4f, 1.6f, 0.5) })
            {
                if (rng.NextDouble() > chance) continue;
                for (float z = bb.min.z + width / 2 + 0.3f; z < bb.max.z - width / 2 - 0.3f; z += 0.25f)
                {
                    if (!Free(side, z - width / 2, z + width / 2, 0, h)) continue;
                    Wall(mod, side, z, 0, "Ground");
                    Take(side, z - width / 2, z + width / 2, 0, h);
                    break;
                }
            }
        }

        // 3) balconies + one stair (tall buildings), signs, roof
        foreach (var bb in buildings.Where(b => b.max.y >= 9f))
        {
            int side = bb.center.x < 0 ? -1 : 1;
            float z = bb.center.z;
            // only the slab band matters on the wall — the rail stands 66 cm out, in front of the window above
            if (Free(side, z - 0.8f, z + 0.8f, 5.3f, 5.44f))
            {
                Wall("Mod_Balcony", side, z, 5.35f, "Upper");
                Take(side, z - 0.8f, z + 0.8f, 5.3f, 5.44f);
            }
        }
        foreach (var (mod, side, zWant, y) in new[] { ("Mod_SignCyan", -1, 15.4f, 3.7f), ("Mod_SignMagenta", 1, 19.4f, 4.1f) })
        {
            float zs = float.NaN;
            for (int i = 0; i < 24 && float.IsNaN(zs); i++)
            {
                float c = zWant + (i % 2 == 0 ? 1 : -1) * 0.25f * (i / 2);
                if (Free(side, c - 0.2f, c + 0.2f, y, y + 1.8f)) zs = c;
            }
            if (float.IsNaN(zs)) { Debug.LogWarning($"[AlleyDressing] {mod} 자리 없음 z {zWant}"); continue; }
            var sign = Wall(mod, side, zs, y, "Signs");
            Take(side, zs - 0.2f, zs + 0.2f, y, y + 1.8f);
            AddLight(sign.transform, new Vector3(0, 0.9f, 0.5f), mod.Contains("Cyan") ? "neonCyan" : "magenta", 1.4f, 2.5f);
        }
        foreach (var bb in buildings)
        {
            int side = bb.center.x < 0 ? -1 : 1;
            var rail = Wall("Mod_RoofRail", side, bb.center.z, bb.max.y, "Roof");
            rail.transform.localScale = new Vector3(Mathf.Min(1f, (bb.size.z - 0.1f) / 4.9f), 1, 1);
            if (rng.NextDouble() < 0.35)
            {
                var tank = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleDir}/Mod_WaterTank.prefab"), Group(dressing, "Roof"));
                tank.transform.position = new Vector3(side * 2.75f, bb.max.y, bb.center.z);
                placed++;
            }
        }

        // 4) overhead cables and drain covers
        foreach (var (z, y) in new[] { (4.5f, 5.6f), (12.2f, 6.2f), (25.8f, 5.9f) })
        {
            var cable = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleDir}/Mod_Cable.prefab"), Group(dressing, "Cables"));
            cable.transform.position = new Vector3(0, y, z);
            placed++;
        }
        foreach (var z in new[] { 6.4f, 18.2f, 28.6f })
        {
            var drain = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleDir}/Mod_DrainCover.prefab"), Group(dressing, "Ground"));
            drain.transform.position = new Vector3(-1.35f, 0, z);   // the plate itself sits 5 mm above the asphalt (kit)
            placed++;
        }

        // 5) street props (pipeline) in clusters against the walls
        var clusters = new (string prop, int side, float z, float yaw)[]
        {
            ("Prop_GarbageBags", -1, 3.6f, 0), ("Prop_CardboardBoxes", -1, 4.4f, 15),
            ("Prop_TrashCan", 1, 5.6f, 0), ("Prop_TrashCan", 1, 6.2f, 40),
            ("Prop_Bicycle", -1, 11.8f, 0),
            ("Prop_BeerCrates", 1, 15.6f, 0), ("Prop_BeerCrates", 1, 16.3f, 10),
            ("Prop_ACUnit", -1, 18.0f, 0),
            ("Prop_GarbageBags", 1, 23.2f, 180), ("Prop_TrashCan", 1, 24.0f, 0),
            ("Prop_CardboardBoxes", -1, 26.4f, 0), ("Prop_ACUnit", 1, 28.0f, 0),
        };
        foreach (var (prop, side, zWant, yaw) in clusters)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PipelineRoot}/{prop}/{prop}.prefab");
            if (prefab == null) { Debug.LogWarning($"[AlleyDressing] {prop} 없음 — 건너뜀"); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, Group(dressing, "Props"));
            var baseRot = go.transform.rotation;
            // back to the wall; of the two quarter turns keep the one with the shallower depth (so it stays out of the walk area)
            go.transform.rotation = Quaternion.Euler(0, (side < 0 ? 90 : -90) + yaw, 0) * baseRot;
            var b = Bounds(go);
            go.transform.rotation = Quaternion.Euler(0, (side < 0 ? 90 : -90) + yaw + 90, 0) * baseRot;
            var b2 = Bounds(go);
            if (b2.size.x < b.size.x - 0.02f) b = b2;
            else go.transform.rotation = Quaternion.Euler(0, (side < 0 ? 90 : -90) + yaw, 0) * baseRot;
            float depth = b.size.x, len = b.size.z;
            float x = side * (WallX - 0.02f - depth / 2);
            float z = zWant;
            for (int i = 0; i < 20 && !Free(side, z - len / 2, z + len / 2, 0, b.size.y); i++) z += 0.3f;
            go.transform.position += new Vector3(x - b.center.x, -b.min.y, z - b.center.z);
            Take(side, z - len / 2, z + len / 2, 0, b.size.y);
            if (Mathf.Abs(x) - depth / 2 < WalkHalfWidth - 0.08f)   // up to 8 cm is the mesh's soft edge (bag folds, box flaps)
            {
                Debug.LogError($"[AlleyDressing] {prop} z {z:0.0}: 걷기 영역(±{WalkHalfWidth})으로 {WalkHalfWidth - (Mathf.Abs(x) - depth / 2):0.00} m 들어온다 — 놓지 않는다");
                Object.DestroyImmediate(go);
                continue;
            }
            placed++;
        }

        // 6) wall lamps (pipeline prop) with sodium / fluorescent point lights
        foreach (var (side, z, y, light) in new[] { (-1, 7.0f, 2.6f, "sodium"), (1, 13.6f, 2.7f, "fluorescent"), (-1, 22.8f, 2.6f, "sodium"), (1, 27.0f, 2.8f, "sodium") })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PipelineRoot}/Prop_WallLamp/Prop_WallLamp.prefab");
            float zl = float.NaN;
            for (int i = 0; i < 24 && float.IsNaN(zl); i++)
            {
                float c = z + (i % 2 == 0 ? 1 : -1) * 0.3f * (i / 2);
                if (Free(side, c - 0.25f, c + 0.25f, y - 0.4f, y + 0.3f)) zl = c;
            }
            if (float.IsNaN(zl)) { Debug.LogWarning($"[AlleyDressing] 벽등 자리 없음 z {z}"); continue; }
            Take(side, zl - 0.25f, zl + 0.25f, y - 0.4f, y + 0.3f);
            var anchor = new GameObject("WallLamp");
            anchor.transform.SetParent(Group(dressing, "Lamps"), false);
            anchor.transform.position = new Vector3(side * (WallX - 0.01f), y, zl);
            anchor.transform.rotation = Quaternion.Euler(0, side < 0 ? 90 : -90, 0);
            if (prefab != null)
            {
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor.transform);
                var b = Bounds(lamp);
                lamp.transform.position += new Vector3(side * (WallX + 0.02f) - (side < 0 ? b.min.x : b.max.x), 0, 0);   // back 2 cm into the wall
            }
            // light hierarchy (Research §0): street lamps stay dim — the bar lantern at the end must stay the brightest, warmest spot
            AddLight(anchor.transform, new Vector3(0, -0.2f, 0.35f), light, light == "fluorescent" ? 0.45f : 1.6f, light == "fluorescent" ? 2.2f : 4.5f);
            placed++;
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(alley.scene);
        Debug.Log($"[AlleyDressing] {placed}개 배치 — Alley/Dressing");
    }

    private static Transform Group(GameObject dressing, string name)
    {
        var t = dressing.transform.Find(name);
        if (t) return t;
        var g = new GameObject(name);
        g.transform.SetParent(dressing.transform, false);
        return g.transform;
    }

    private static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static void AddLight(Transform parent, Vector3 local, string paletteId, float intensity, float range)
    {
        var go = new GameObject("Light_" + paletteId);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = ArtDirectionData.PaletteColor(paletteId, Color.white);
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }
}
