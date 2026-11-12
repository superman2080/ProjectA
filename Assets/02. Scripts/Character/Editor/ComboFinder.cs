using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 콤보 동작 감지 → <see cref="Pattern"/> 생성/갱신(docs/ComboPattern). Slash Path Tool의 '콤보' 탭이 부른다.
///
/// <para>두 종류를 찾는다 — <b>연속 클립 묶음</b>(이름 후보 → 다음 조각의 시작 포즈가 앞 클립의 칼질 직후와 이어지는지로 확정)과
/// <b>다단 클립</b>(한 클립 안 칼질 여럿). 노드 키는 Slash Path 분석 결과다. 이름은 후보 선별에만 쓴다.</para>
/// </summary>
public static class ComboFinder
{
    public const string ComboFolder = "Assets/04. Datas/Patterns/Templates/Combos";
    public const string LabelCombo = "SlashCombo";
    private const string SourceTag = "ComboSource:";
    private const string PrefsJoinLimit = "ComboFinder.PoseJoinLimit";

    public enum Kind { Series, MultiSwing }

    /// <summary>노드 하나 — 클립 구간 + 키.</summary>
    public struct Node
    {
        public AnimationClip Clip;
        /// <summary>키 1~9.</summary>
        public int Key;
        public float Start, Impact, End;
        public float[] Extras;
    }

    public sealed class Candidate
    {
        public Kind Kind;
        public string Name;
        public List<AnimationClip> Clips = new List<AnimationClip>();
        public List<Node> Nodes = new List<Node>();
        /// <summary>이웃 클립 사이 포즈 차이(°) — 묶음만. 다단이면 비었다.</summary>
        public List<float> JoinAngles = new List<float>();
        public List<string> Warnings = new List<string>();
        public Pattern Existing;
        public bool Checked;

        public string KeysText => PatternNodeEditing.JoinNumbers(Nodes.Select(n => n.Key));
        public float MaxJoin => JoinAngles.Count > 0 ? JoinAngles.Max() : 0f;

        /// <summary>중복 생성 방지 키 — 종류 + 클립 GUID 나열(순서 포함).</summary>
        public string SourceKey =>
            SourceTag + Kind + ":" + string.Join(",", Clips.Select(c => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(c))));
    }

    /// <summary>
    /// 이웃 클립을 같은 콤보로 이을 최대 포즈 차이(°, 주요 본 로컬 회전 평균). 실측(Attack_Combo · LightAttk): 이어지는 조각 0~21°,
    /// 안 이어지는 조각(Air_Attack_03 → 04) 36°.
    /// </summary>
    public static float PoseJoinLimit
    {
        get => EditorPrefs.GetFloat(PrefsJoinLimit, 25f);
        set => EditorPrefs.SetFloat(PrefsJoinLimit, value);
    }

    // ─────────────────────────── 포즈 이음 ───────────────────────────

    // 손·팔·몸통·다리 — 칼 동작의 이음이 보이는 본. 리그가 달라도 휴머노이드라 같은 의미다.
    private static readonly HumanBodyBones[] PoseBones =
    {
        HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
        HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
        HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
    };

    /// <summary>
    /// 클립 한 시각의 포즈(주요 본 회전)를 뽑는 탐침. 샘플링은 런타임 경로(<c>WeaponBoneBaker.ClipSampler</c>, Apply Root Motion 꺼짐)다.
    /// 골반은 캐릭터 루트 기준 회전, 나머지는 로컬 회전이다 — 몸 전체가 도는 것도 이음 차이로 잡힌다.
    /// </summary>
    public sealed class PoseProbe : System.IDisposable
    {
        private readonly GameObject instance;
        private readonly Transform[] bones;

        public bool IsValid { get; }

        public PoseProbe(GameObject prefab)
        {
            if (prefab == null) return;
            instance = Object.Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var animator = instance.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return;
            animator.applyRootMotion = false;

            bones = PoseBones.Select(b => animator.GetBoneTransform(b)).ToArray();
            IsValid = true;
        }

        public Quaternion[] PoseAt(AnimationClip clip, float time)
        {
            var pose = new Quaternion[bones.Length];
            using (var sampler = new WeaponBoneBaker.ClipSampler(instance, clip))
                sampler.Sample(Mathf.Clamp(time, 0f, clip.length));

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) { pose[i] = Quaternion.identity; continue; }
                pose[i] = i == 0
                    ? Quaternion.Inverse(instance.transform.rotation) * bones[i].rotation
                    : bones[i].localRotation;
            }
            return pose;
        }

        public void Dispose()
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            if (instance != null) Object.DestroyImmediate(instance);
        }
    }

    /// <summary>두 포즈의 평균 회전 차이(°).</summary>
    public static float PoseDistance(Quaternion[] a, Quaternion[] b)
    {
        if (a == null || b == null || a.Length == 0 || a.Length != b.Length) return float.MaxValue;
        float sum = 0f;
        for (int i = 0; i < a.Length; i++) sum += Quaternion.Angle(a[i], b[i]);
        return sum / a.Length;
    }

    // ─────────────────────────── 감지 ───────────────────────────

    /// <summary>
    /// 분석 결과(Slash Path 표의 행들)에서 콤보 후보를 찾는다. 분석이 실패했거나 FBX 안의 클립은 뺀다(노드 클립이 될 수 없다).
    /// </summary>
    public static List<Candidate> Find(IReadOnlyList<SlashPathAnalyzer.Report> reports)
    {
        var usable = reports.Where(r => r != null && r.Ok && SlashPathAnalyzer.IsAnimAsset(r.Clip)).ToList();
        var result = new List<Candidate>();

        using (var probe = new PoseProbe(SlashPathAnalyzer.PlayerPrefab))
        {
            if (probe.IsValid) FindSeries(usable, probe, result);
        }

        foreach (var r in usable)
            if (r.Result.Swings.Length >= Pattern.MinNodeCount) result.Add(MultiSwing(r));

        var existing = ExistingPatterns();
        foreach (var c in result)
        {
            existing.TryGetValue(c.SourceKey, out c.Existing);
            if (c.Nodes.Any(n => n.Key == 0)) c.Warnings.Add("키 미정 노드");
        }
        return result;
    }

    private static void FindSeries(List<SlashPathAnalyzer.Report> reports, PoseProbe probe, List<Candidate> result)
    {
        var groups = ComboRules.GroupByName(reports.Select(r => r.Clip.name).ToList());
        float limit = PoseJoinLimit;

        foreach (var rawGroup in groups)
        {
            // 칼질 없는 조각(Loop 등)은 노드가 못 되므로 이음을 재기 전에 뺀다(QA BUG-1) — 패턴에서는 그 조각이 빠진 채
            // 앞 노드 다음에 바로 다음 노드가 재생되므로, 이음도 그 둘 사이에서 재야 경계의 튐이 표·판정에 드러난다.
            var skipped = rawGroup.Where(i => !reports[i].Result.HasSwing).Select(i => reports[i].Clip.name).ToList();
            var group = rawGroup.Where(i => reports[i].Result.HasSwing).ToList();
            if (group.Count < 2) continue;

            int firstCandidate = result.Count;
            // 이웃끼리 포즈가 이어지는 동안 한 묶음 — 끊기면 거기서 새 묶음.
            var chain = new List<SlashPathAnalyzer.Report> { reports[group[0]] };
            var angles = new List<float>();
            var cuts = new List<float>();
            for (int k = 1; k < group.Count; k++)
            {
                var prev = reports[group[k - 1]];
                var next = reports[group[k]];
                float angle = FindJoin(probe, prev, next.Clip, out float cut);

                if (angle <= limit)
                {
                    chain.Add(next);
                    angles.Add(angle);
                    cuts.Add(cut);
                    continue;
                }

                AddSeries(chain, angles, cuts, result, brokenAfter: angle);
                chain = new List<SlashPathAnalyzer.Report> { next };
                angles = new List<float>();
                cuts = new List<float>();
            }
            AddSeries(chain, angles, cuts, result, brokenAfter: -1f);

            for (int i = firstCandidate; i < result.Count; i++)
                foreach (var name in skipped) result[i].Warnings.Add($"칼질 없는 조각 제외: {name}");
        }
    }

    /// <summary>
    /// 앞 클립의 어디서 다음 조각이 이어지는가. 콤보 조각 클립은 끝에 <b>제자리로 돌아가는 꼬리</b>가 붙어 있어서
    /// 다음 조각의 시작 포즈는 앞 클립의 끝이 아니라 칼질 직후와 같다(실측 끝 포즈끼리 34~68° / 칼질 직후와 0~21°).
    /// 그래서 앞 클립의 판정 임팩트 이후를 훑어 다음 조각 시작 포즈와 가장 가까운 시각(<paramref name="cut"/>)과 그 차이를 돌려준다.
    /// 그 시각이 앞 노드의 End(끊는 지점)가 된다 — 콤보가 회수 동작 없이 이어진다.
    /// </summary>
    private static float FindJoin(PoseProbe probe, SlashPathAnalyzer.Report prev, AnimationClip next, out float cut)
    {
        var target = probe.PoseAt(next, 0f);
        float from = prev.Result.HasSwing ? prev.Result.Impact : 0f;
        float length = prev.Clip.length;
        int steps = Mathf.Max(1, Mathf.CeilToInt((length - from) * 30f));

        float best = float.MaxValue;
        cut = length;
        for (int i = 0; i <= steps; i++)
        {
            float t = Mathf.Lerp(from, length, (float)i / steps);
            float d = PoseDistance(probe.PoseAt(prev.Clip, t), target);
            if (d < best) { best = d; cut = t; }
        }
        return best;
    }

    private static void AddSeries(List<SlashPathAnalyzer.Report> chain, List<float> angles, List<float> cuts,
                                  List<Candidate> result, float brokenAfter)
    {
        if (chain.Count < 2) return;

        var c = new Candidate { Kind = Kind.Series, JoinAngles = new List<float>(angles) };
        ComboRules.TrySplitName(chain[0].Clip.name, out string prefix, out _);
        c.Name = prefix ?? chain[0].Clip.name;

        for (int k = 0; k < chain.Count; k++)
        {
            var r = chain[k];
            c.Clips.Add(r.Clip);
            var res = r.Result;

            var last = res.Swings[res.Swings.Length - 1];
            c.Nodes.Add(new Node
            {
                Clip = r.Clip, Key = res.Key,
                // 다음 조각으로 이어지는 지점에서 끊는다(마지막은 클립 끝까지 — 마무리 동작).
                Start = 0f, Impact = res.Impact, End = k < cuts.Count ? Mathf.Max(cuts[k], res.Impact) : r.Clip.length,
                Extras = res.Extras,
            });
            if (last.NearBoundary) c.Warnings.Add($"경계 방향: {r.Clip.name}");
        }

        if (brokenAfter >= 0f) c.Warnings.Add($"다음 조각과 포즈가 안 이어져 끊음({brokenAfter:0}°)");
        if (c.Nodes.Count >= Pattern.MinNodeCount) result.Add(c);
    }

    private static Candidate MultiSwing(SlashPathAnalyzer.Report r)
    {
        var swings = r.Result.Swings;
        var segs = ComboRules.SplitSwings(swings.Select(s => s.StartTime).ToList(), swings.Select(s => s.EndTime).ToList(),
                                          swings.Select(s => s.Impact).ToList(), r.Clip.length);

        var c = new Candidate { Kind = Kind.MultiSwing, Name = r.Clip.name };
        c.Clips.Add(r.Clip);
        for (int i = 0; i < swings.Length; i++)
        {
            c.Nodes.Add(new Node
            {
                Clip = r.Clip, Key = swings[i].Key,
                Start = segs[i].Start, Impact = segs[i].Impact, End = segs[i].End,
                Extras = System.Array.Empty<float>(),
            });
            if (swings[i].NearBoundary) c.Warnings.Add($"경계 방향: 칼질 {i + 1}");
        }
        if (r.Result.DroppedAfterImpact) c.Warnings.Add("뒤에 뺀 칼질");
        return c;
    }

    /// <summary>원본 표식(.meta userData) → 이미 만든 콤보 패턴.</summary>
    private static Dictionary<string, Pattern> ExistingPatterns()
    {
        var map = new Dictionary<string, Pattern>();
        if (!AssetDatabase.IsValidFolder(ComboFolder)) return map;

        foreach (var guid in AssetDatabase.FindAssets("t:Pattern", new[] { ComboFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string data = AssetImporter.GetAtPath(path)?.userData;
            if (string.IsNullOrEmpty(data) || !data.StartsWith(SourceTag)) continue;
            var pattern = AssetDatabase.LoadAssetAtPath<Pattern>(path);
            if (pattern != null) map[data] = pattern;
        }
        return map;
    }

    // ─────────────────────────── 생성/갱신 ───────────────────────────

    /// <summary>
    /// 콤보 패턴을 만들거나(없으면) 갱신한다(있으면 — <b>노드 키와 콤보 변주만</b> 바꾸고 손으로 넣은 다른 필드는 보존).
    /// 같은 콤보는 원본 표식으로 알아보므로 두 번 실행해도 패턴은 하나다. 결과 한 줄을 돌려준다.
    /// </summary>
    public static string CreateOrUpdate(Candidate c)
    {
        if (c.Nodes.Count < Pattern.MinNodeCount) return $"{c.Name}: 노드 {c.Nodes.Count}개 — 건너뜀";
        if (c.Nodes.Any(n => n.Key < 1 || n.Key > 9)) return $"{c.Name}: 키 미정 노드 — 건너뜀";

        string fileName = Sanitize($"Combo_{c.Name} ({c.KeysText})");
        var pattern = c.Existing;
        bool created = pattern == null;

        if (created)
        {
            EnsureFolder();
            pattern = ScriptableObject.CreateInstance<Pattern>();
            Fill(pattern, c);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{ComboFolder}/{fileName}.asset");
            AssetDatabase.CreateAsset(pattern, path);
            // 생성은 Undo에 올리지 않는다 — 올리면 Undo가 메모리 오브젝트만 파기하고 디스크 파일은 남아,
            // 다음 생성이 원본 표식을 못 찾고 중복을 만든다(QA BUG-2). 지우려면 에셋을 삭제한다.

            var importer = AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                importer.userData = c.SourceKey;
                importer.SaveAndReimport();
            }
        }
        else
        {
            Undo.RecordObject(pattern, "Update Combo Pattern");
            Fill(pattern, c);
            EditorUtility.SetDirty(pattern);

            // 키 나열이 바뀌었으면 이름도 따라간다(GUID는 그대로라 채보 참조가 안 끊긴다).
            string path = AssetDatabase.GetAssetPath(pattern);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != fileName)
            {
                string unique = System.IO.Path.GetFileNameWithoutExtension(
                    AssetDatabase.GenerateUniqueAssetPath($"{System.IO.Path.GetDirectoryName(path)}/{fileName}.asset"));
                AssetDatabase.RenameAsset(path, unique);
            }
        }

        AssetDatabase.SaveAssets();
        AddComboLabel(c.Clips);
        c.Existing = pattern;
        return $"{c.Name}: {(created ? "생성" : "갱신")} — {AssetDatabase.GetAssetPath(pattern)} (키 {c.KeysText})";
    }

    private static void Fill(Pattern pattern, Candidate c)
    {
        pattern.EditorSetNodes(c.Nodes.Select(n => n.Key - 1).ToList());

        var variants = pattern.EditorComboVariants;
        variants.Clear();
        foreach (var n in c.Nodes)
        {
            var v = new KeySlashSet.Variant();
            // 박 0 = 1박(KeySlashPlayback 기본). 적 클립·절단면은 비운다 — 세트 기본 맞는 동작 · 기본 절단으로 폴백.
            v.clip.EditorAssign(n.Clip, n.Start, Mathf.Max(n.End - n.Start, 0.01f), n.Impact, 1f, 0f);
            v.clip.EditorSetExtraImpacts(n.Extras);
            variants.Add(v);
        }
    }

    private static void AddComboLabel(IEnumerable<AnimationClip> clips)
    {
        foreach (var clip in clips)
        {
            var labels = AssetDatabase.GetLabels(clip).ToList();
            if (labels.Contains(LabelCombo)) continue;
            labels.Add(LabelCombo);
            AssetDatabase.SetLabels(clip, labels.ToArray());
        }
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(ComboFolder)) return;
        string parent = System.IO.Path.GetDirectoryName(ComboFolder).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(ComboFolder));
    }

    private static string Sanitize(string name) => string.Join("_", name.Split(System.IO.Path.GetInvalidFileNameChars()));
}
