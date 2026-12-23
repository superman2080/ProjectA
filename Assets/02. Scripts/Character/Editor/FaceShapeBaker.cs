using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 얼굴 셰이프 굽기(docs/FaceExpression) — 블렌더 스크립트(<c>Tools/FaceShapes/face_shapes.py</c>)가 쓴 이동량을
/// 머리 메시 사본에 덧붙이고, 이(와 텍스처가 피부색인 입안)를 서브메시로 떼어 머티리얼을 따로 준다. 그다음 열린 씬의 <see cref="DialogFace"/>에 끼운다.
///
/// <para>얼굴 노멀은 공 모양으로 바꾼다(<see cref="RoundNormals"/>) — 코 · 볼 · 눈두덩의 굴곡이 툰 음영 얼룩으로 보이지 않게.</para>
/// <para>원본(<see cref="Model.source"/>)은 안 고친다. 셰이프는 뒤에 붙으므로 기존 셰이프 번호(깜빡임)는 그대로다.</para>
/// <para>⚠ 오가타 턱(<see cref="OgataJawWeightBaker"/>) · 오노 깜빡임 사본을 다시 구웠으면 이것도 다시 누른다.</para>
/// </summary>
public static class FaceShapeBaker
{
    private readonly struct Model
    {
        public readonly string data, source, output;
        public Model(string data, string source, string output)
        {
            this.data = "Tools/FaceShapes/Data/" + data;
            this.source = "Assets/06. Models/" + source;
            this.output = "Assets/06. Models/" + output;
        }
    }

    private static readonly Model[] Models =
    {
        new("kira.bytes", "Kira_Girl/Kira_Girl.vrm", "Kira_Girl/Kira_Girl_Head_Face.asset"),
        new("ogata.bytes", "Ogata/Ogata_HeadJawWeighted.asset", "Ogata/Ogata_Head_Face.asset"),
        new("ono.bytes", "Ono/Ono_Head_Blink.asset", "Ono/Ono_Head_Face.asset"),
    };
    private const string TeethMaterialPath = "Assets/07. Materials/Characters/Teeth.mat";
    private const string MouthMaterialPath = "Assets/07. Materials/Characters/MouthInner.mat";
    private const string HeadRenderer = "Head";
    private const float MatchTolerance = 1e-4f;   // m

    [MenuItem("Tools/Face/Bake Face Shapes")]
    public static void Bake()
    {
        var baked = new Dictionary<Mesh, Mesh>();   // 원본 · 산출물 → 산출물
        foreach (Model m in Models)
        {
            if (!File.Exists(m.data)) { Debug.LogWarning($"[FaceShapeBaker] {m.data}가 없어 건너뛴다."); continue; }
            Mesh source = LoadSource(m.source);
            if (source == null) { Debug.LogError($"[FaceShapeBaker] 머리 메시를 못 찾았다: {m.source}"); continue; }
            Mesh output = BakeMesh(source, m);
            if (output == null) continue;
            baked[source] = output;
            baked[output] = output;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[FaceShapeBaker] 메시 {baked.Count / 2}개, 열린 씬 배우 {ApplyToScenes(baked)}명.");
    }

    private static Mesh LoadSource(string path)
    {
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (root == null) return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        SkinnedMeshRenderer head = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == HeadRenderer);
        return head != null ? head.sharedMesh : null;
    }

    private static Mesh BakeMesh(Mesh source, Model model)
    {
        using var reader = new BinaryReader(File.OpenRead(model.data));
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "FACE" || reader.ReadInt32() != 1)
        {
            Debug.LogError($"[FaceShapeBaker] 모르는 형식: {model.data}");
            return null;
        }

        // 정점 순서가 같다는 것이 전제다 — 자리를 하나씩 대조해 어긋나면 굽지 않는다.
        Vector3[] vertices = source.vertices;
        int count = reader.ReadInt32();
        if (count != vertices.Length)
        {
            Debug.LogError($"[FaceShapeBaker] {model.data}: 정점 수가 다르다({count} ≠ {vertices.Length}).");
            return null;
        }
        float worst = 0f;
        for (int i = 0; i < count; i++) worst = Mathf.Max(worst, Vector3.Distance(vertices[i], ReadVector(reader)));
        if (worst > MatchTolerance)
        {
            Debug.LogError($"[FaceShapeBaker] {model.data}: 정점 자리가 최대 {worst:F5}m 어긋난다 — VRM으로 다시 굽는다.");
            return null;
        }

        HashSet<int> teeth = ReadIndices(reader), inner = ReadIndices(reader);

        Mesh mesh = Object.Instantiate(source);
        mesh.name = Path.GetFileNameWithoutExtension(model.output);
        RoundNormals(mesh, vertices, teeth);
        SplitPart(mesh, teeth);
        if (inner.Count > 0) SplitPart(mesh, inner);
        for (int shapes = reader.ReadInt32(); shapes > 0; shapes--)
        {
            string name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadInt32()));
            var delta = new Vector3[count];
            for (int n = reader.ReadInt32(); n > 0; n--) delta[reader.ReadInt32()] = ReadVector(reader);
            mesh.AddBlendShapeFrame(name, 100f, delta, null, null);
        }

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(model.output);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, model.output);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        existing.normals = mesh.normals;   // ⚠ CopySerialized는 바뀐 노멀을 빠뜨린다(원본 값이 남는다)
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    /// <summary>얼굴(서브메시 0 — 이 · 입안 포함, 안경 제외)의 노멀을 머리 중심에서 뻗는 방향으로 바꾼다. 목은 원래 노멀로 이어져 몸과 색이 맞는다.</summary>
    private static void RoundNormals(Mesh mesh, Vector3[] vertices, HashSet<int> teeth)
    {
        var face = new HashSet<int>(mesh.GetTriangles(0));
        float teethY = teeth.Min(i => vertices[i].y), neckY = face.Min(i => vertices[i].y);
        float chinY = (teethY + neckY) * 0.5f;   // 목 → 얼굴로 넘어가는 끝

        int first = teeth.First();
        var skull = new Bounds(vertices[first], Vector3.zero);
        foreach (int i in face) if (vertices[i].y >= teethY) skull.Encapsulate(vertices[i]);

        Vector3[] normals = mesh.normals;
        foreach (int i in face)
        {
            Vector3 round = (vertices[i] - skull.center).normalized;
            normals[i] = Vector3.Slerp(normals[i], round, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(neckY, chinY, vertices[i].y)));
        }
        mesh.normals = normals;

        // 원본 셰이프(깜빡임)가 든 노멀 이동량도 얼굴에서는 지운다 — 남으면 눈을 감을 때만 얼룩이 생긴다.
        var shapes = new List<(string name, float weight, Vector3[] move, Vector3[] turn, Vector3[] tangent)>();
        for (int s = 0; s < mesh.blendShapeCount; s++)
        for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++)
        {
            Vector3[] move = new Vector3[vertices.Length], turn = new Vector3[vertices.Length], tangent = new Vector3[vertices.Length];
            mesh.GetBlendShapeFrameVertices(s, f, move, turn, tangent);
            foreach (int i in face) turn[i] = Vector3.zero;
            shapes.Add((mesh.GetBlendShapeName(s), mesh.GetBlendShapeFrameWeight(s, f), move, turn, tangent));
        }
        mesh.ClearBlendShapes();
        foreach (var s in shapes) mesh.AddBlendShapeFrame(s.name, s.weight, s.move, s.turn, s.tangent);
    }

    /// <summary>블렌더(+Z 위, −Y 앞) → UniVRM이 읽은 메시(+Y 위, +Z 앞).</summary>
    private static Vector3 ReadVector(BinaryReader r)
    {
        float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle();
        return new Vector3(-x, z, -y);
    }

    private static HashSet<int> ReadIndices(BinaryReader r)
    {
        var set = new HashSet<int>();
        for (int n = r.ReadInt32(); n > 0; n--) set.Add(r.ReadInt32());
        return set;
    }

    /// <summary>정점이 전부 <paramref name="part"/>에 든 삼각형을 새 마지막 서브메시로 옮긴다.</summary>
    private static void SplitPart(Mesh mesh, HashSet<int> part)
    {
        var moved = new List<int>();
        int subMeshes = mesh.subMeshCount;
        for (int s = 0; s < subMeshes; s++)
        {
            int[] t = mesh.GetTriangles(s);
            var kept = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i += 3)
            {
                bool inside = part.Contains(t[i]) && part.Contains(t[i + 1]) && part.Contains(t[i + 2]);
                (inside ? moved : kept).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            }
            mesh.SetTriangles(kept, s, false);
        }
        mesh.subMeshCount = subMeshes + 1;
        mesh.SetTriangles(moved, subMeshes, false);
    }

    private static int ApplyToScenes(Dictionary<Mesh, Mesh> baked)
    {
        // 서브메시 순서 = 원본들 · 이 · (있으면) 입안.
        var parts = new[] { TeethMaterialPath, MouthMaterialPath }.Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
        if (parts.Any(m => m == null)) Debug.LogError($"[FaceShapeBaker] 머티리얼이 없다: {TeethMaterialPath} · {MouthMaterialPath}");
        int applied = 0;
        for (int s = 0; s < EditorSceneManager.sceneCount; s++)
        foreach (GameObject root in EditorSceneManager.GetSceneAt(s).GetRootGameObjects())
        foreach (DialogFace face in root.GetComponentsInChildren<DialogFace>(true))
        {
            var head = (SkinnedMeshRenderer)new SerializedObject(face).FindProperty("head").objectReferenceValue;
            if (head == null || head.sharedMesh == null || !baked.TryGetValue(head.sharedMesh, out Mesh mesh))
            {
                Debug.LogWarning($"[FaceShapeBaker] {face.name}: 구운 메시와 짝이 맞는 머리가 아니다.", face);
                continue;
            }
            Undo.RecordObject(head, "Face shapes");
            var materials = head.sharedMaterials.Where(m => !parts.Contains(m)).ToList();
            materials.AddRange(parts.Take(mesh.subMeshCount - materials.Count));
            head.sharedMesh = mesh;
            head.sharedMaterials = materials.ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(head);
            EditorSceneManager.MarkSceneDirty(head.gameObject.scene);
            applied++;
        }
        return applied;
    }
}
