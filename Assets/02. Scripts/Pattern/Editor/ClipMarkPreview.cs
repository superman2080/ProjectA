using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 클립 마크 편집용 프리뷰 + 스크러버. <c>Beat Clip Tool</c>과 <c>Key Slash Tool</c>이 같이 쓴다(docs/KeySlashTool D1) —
/// 두 창에 복사해 두면 한쪽만 고쳐진다.
///
/// <para>배우 여럿을 각자 자리·클립·시각으로 세울 수 있다(키 툴은 플레이어 + 적). 루트 모션은 버린다 —
/// 샘플링 뒤 배치를 되돌린다(Pattern Action Editor와 같은 규율).</para>
/// </summary>
public sealed class ClipMarkPreview
{
    public struct Actor
    {
        public GameObject Prefab;
        public AnimationClip Clip;
        public float Time;
        public Vector3 Position;
        public Quaternion Rotation;
    }

    /// <summary>지금 보고 있는 클립 시각(초).</summary>
    public float Scrub;
    public bool Playing;

    private float yaw = 150f, pitch = 10f;
    private PreviewRenderUtility util;
    private readonly List<GameObject> instances = new List<GameObject>();
    private readonly List<GameObject> sources = new List<GameObject>();
    private readonly List<Renderer[]> renderers = new List<Renderer[]>();
    private readonly List<Sampler> samplers = new List<Sampler>();

    /// <summary>
    /// 배우 하나의 클립 샘플러 — 런타임과 같은 경로(Animator + PlayableGraph, <c>Apply Root Motion</c> 꺼짐)로 평가한다.
    /// <b><c>AnimationClip.SampleAnimation</c>을 쓰지 않는 이유</b>: 휴머노이드 클립에서 수평 이동을 루트 모션으로 분리해 둔 클립도
    /// 골격째 앞으로 보낸다(실측 Attack_Combo_03_02_Anim — 게임 0.16m, SampleAnimation 2.09m). 프리뷰가 게임과 다르게 움직이면
    /// '제자리 재생' 여부를 툴에서 판단할 수 없다. Animator가 없으면 예전 경로로 폴백한다.
    /// </summary>
    private sealed class Sampler
    {
        private UnityEngine.Playables.PlayableGraph graph;
        private UnityEngine.Animations.AnimationClipPlayable playable;
        public AnimationClip Clip { get; private set; }

        public void Sample(GameObject instance, AnimationClip clip, float time)
        {
            var animator = instance.GetComponent<Animator>();
            if (animator == null) { clip.SampleAnimation(instance, time); return; }

            if (Clip != clip || !graph.IsValid())
            {
                Dispose();
                animator.applyRootMotion = false;
                graph = UnityEngine.Playables.PlayableGraph.Create("ClipMarkPreview");
                var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "out", animator);
                playable = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
                UnityEngine.Playables.PlayableOutputExtensions.SetSourcePlayable(output, playable);
                Clip = clip;
            }

            // 두 번 대입 — 한 번이면 이전 시각과의 델타가 남아 루프 경계에서 튄다(WeaponBoneBaker.ClipSampler와 같은 이유).
            UnityEngine.Playables.PlayableExtensions.SetTime(playable, time);
            UnityEngine.Playables.PlayableExtensions.SetTime(playable, time);
            graph.Evaluate(0f);
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            Clip = null;
        }
    }
    // ⚠ 필드 초기화에서 EditorApplication을 부르면 안 된다 — 이 객체는 창(ScriptableObject)의 필드 초기화에서 만들어지고,
    //   그 생성자 안의 Unity API 호출은 예외가 되어 창의 뒤 필드들이 전부 null로 남는다. 첫 Tick에서 잡는다.
    private double lastTick = -1d;

    // 마지막 Repaint의 카메라 — 오버레이가 월드 → 창 좌표 변환에 쓴다.
    private Vector3 camPos;
    private Quaternion camRot = Quaternion.identity;
    private float camFov = 30f;
    private Rect viewRect;

    /// <summary>배우 <paramref name="index"/>의 지금 포즈 인스턴스(오버레이·칼 위치 조회용). 없으면 null.</summary>
    public GameObject Instance(int index) => index >= 0 && index < instances.Count ? instances[index] : null;

    public void Dispose()
    {
        foreach (var sampler in samplers) sampler.Dispose();
        samplers.Clear();
        foreach (var go in instances)
            if (go != null) Object.DestroyImmediate(go);
        instances.Clear();
        sources.Clear();
        renderers.Clear();
        util?.Cleanup();
        util = null;
    }

    /// <summary>
    /// 재생 중이면 [<paramref name="start"/>, <paramref name="end"/>]를 <paramref name="speed"/>로 돈다.
    /// 다시 그려야 하면 true. 에디터 update에서 매 틱 부른다.
    /// </summary>
    public bool Tick(float speed, float start, float end)
    {
        double now = EditorApplication.timeSinceStartup;
        float dt = lastTick < 0d ? 0f : (float)(now - lastTick);
        lastTick = now;

        if (!Playing) return false;

        Scrub += dt * Mathf.Max(speed, 0.01f);
        if (Scrub > end || Scrub < start) Scrub = start;
        return true;
    }

    /// <summary>프리뷰 한 칸. 배우가 없거나 프리팹이 비면 안내 문구만 그린다. 다시 그려야 하면 true(회전 드래그).</summary>
    public bool DrawView(float height, IReadOnlyList<Actor> actors, string emptyMessage)
    {
        Rect rect = GUILayoutUtility.GetRect(10f, height, GUILayout.ExpandWidth(true));
        viewRect = rect;

        bool any = false;
        if (actors != null)
            foreach (var a in actors) any |= a.Prefab != null;

        if (!any)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f));
            EditorGUI.LabelField(rect, emptyMessage, EditorStyles.centeredGreyMiniLabel);
            return false;
        }

        var e = Event.current;
        if (rect.Contains(e.mousePosition) && e.type == EventType.MouseDrag)
        {
            yaw += e.delta.x;
            pitch = Mathf.Clamp(pitch - e.delta.y, -60f, 60f);
            e.Use();
            return true;
        }

        if (e.type != EventType.Repaint) return false;

        util ??= new PreviewRenderUtility();
        Pose(actors);

        Bounds bounds = new Bounds(Vector3.up, Vector3.one);
        bool first = true;
        foreach (var list in renderers)
        {
            foreach (var r in list)
            {
                if (r == null) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
        }

        var cam = util.camera;
        cam.fieldOfView = camFov;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.18f, 0.18f, 0.18f);

        float radius = Mathf.Max(bounds.extents.magnitude, 0.5f);
        float distance = radius / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        cam.transform.position = bounds.center + rotation * new Vector3(0f, 0f, -distance);
        cam.transform.rotation = Quaternion.LookRotation(bounds.center - cam.transform.position);
        camPos = cam.transform.position;
        camRot = cam.transform.rotation;

        util.lights[0].intensity = 1.1f;
        util.lights[0].transform.rotation = Quaternion.Euler(35f, 40f, 0f);
        util.ambientColor = new Color(0.4f, 0.4f, 0.4f);

        util.BeginPreview(rect, GUIStyle.none);
        util.Render(true);
        GUI.DrawTexture(rect, util.EndPreview(), ScaleMode.StretchToFill, false);
        return false;
    }

    /// <summary>배우들을 세우고 클립을 샘플링한다. 프리팹이 바뀐 칸만 인스턴스를 다시 만든다.</summary>
    public void Pose(IReadOnlyList<Actor> actors)
    {
        util ??= new PreviewRenderUtility();

        for (int i = 0; i < actors.Count; i++)
        {
            while (instances.Count <= i) { instances.Add(null); sources.Add(null); renderers.Add(System.Array.Empty<Renderer>()); samplers.Add(new Sampler()); }

            var a = actors[i];
            if (instances[i] == null || sources[i] != a.Prefab)
            {
                samplers[i].Dispose(); // 그래프가 지울 Animator를 붙들고 있다.
                if (instances[i] != null) Object.DestroyImmediate(instances[i]);
                instances[i] = null;
                renderers[i] = System.Array.Empty<Renderer>();
                sources[i] = a.Prefab;

                if (a.Prefab != null)
                {
                    var go = Object.Instantiate(a.Prefab);
                    go.hideFlags = HideFlags.HideAndDontSave;
                    StripBehaviours(go);
                    util.AddSingleGO(go);
                    instances[i] = go;
                    renderers[i] = go.GetComponentsInChildren<Renderer>();
                }
            }

            var inst = instances[i];
            if (inst == null) continue;

            var tr = inst.transform;
            tr.SetPositionAndRotation(a.Position, a.Rotation);
            if (a.Clip != null) samplers[i].Sample(inst, a.Clip, Mathf.Clamp(a.Time, 0f, a.Clip.length));
            tr.SetPositionAndRotation(a.Position, a.Rotation);
        }
    }

    /// <summary>
    /// 프리뷰 사본에서 게임 스크립트를 뗀다 — 포즈만 필요하다. 남겨 두면 에디터에서 도는 컴포넌트(트레일 등)가
    /// 프리뷰마다 일을 한다. 의존 관계(RequireComponent) 때문에 한 번에 안 떨어지는 것은 몇 바퀴 돌며 뗀다.
    /// </summary>
    private static void StripBehaviours(GameObject go)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            bool left = false;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                try { Object.DestroyImmediate(mb); }
                catch { left = true; }
            }
            if (!left) return;
        }
    }

    /// <summary>마지막으로 그린 프리뷰 기준 월드 → 창 좌표. 카메라 뒤면 false.</summary>
    public bool WorldToGui(Vector3 world, out Vector2 gui)
    {
        Vector3 local = Quaternion.Inverse(camRot) * (world - camPos);
        gui = default;
        if (local.z <= 0.0001f) return false;

        float tanHalf = Mathf.Tan(camFov * 0.5f * Mathf.Deg2Rad);
        float aspect = viewRect.width / Mathf.Max(viewRect.height, 1f);
        float nx = local.x / (local.z * tanHalf * aspect);
        float ny = local.y / (local.z * tanHalf);

        gui = new Vector2(viewRect.x + (nx * 0.5f + 0.5f) * viewRect.width,
                          viewRect.y + (1f - (ny * 0.5f + 0.5f)) * viewRect.height);
        return true;
    }

    /// <summary>
    /// 스크러버 한 줄 — Play · ±1f · Start/Impact/End로 점프 + 마커 막대. 추가 임팩트(<paramref name="extras"/>)는 노랑으로 찍는다.
    /// </summary>
    public void DrawScrubber(AnimationClip clip, float start, float impact, float end, IReadOnlyList<float> extras = null)
    {
        float frameRate = clip.frameRate > 0f ? clip.frameRate : 30f;

        using (new EditorGUILayout.HorizontalScope())
        {
            Playing = GUILayout.Toggle(Playing, Playing ? "Pause" : "Play", "Button", GUILayout.Width(50f));
            if (GUILayout.Button("-1f", GUILayout.Width(32f))) { Playing = false; Scrub = Mathf.Max(Scrub - 1f / frameRate, 0f); }
            if (GUILayout.Button("+1f", GUILayout.Width(32f))) { Playing = false; Scrub = Mathf.Min(Scrub + 1f / frameRate, clip.length); }
            if (GUILayout.Button("Start", GUILayout.Width(46f))) { Playing = false; Scrub = start; }
            if (GUILayout.Button("Impact", GUILayout.Width(56f))) { Playing = false; Scrub = impact > 0f ? impact : end; }
            if (GUILayout.Button("End", GUILayout.Width(40f))) { Playing = false; Scrub = end; }
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{Scrub:0.000}s / {clip.length:0.000}s ({Scrub * frameRate:0}f)", GUILayout.Width(170f));
        }

        Rect rect = GUILayoutUtility.GetRect(10f, 20f, GUILayout.ExpandWidth(true));
        Marker(rect, start, clip.length, new Color(0.3f, 0.85f, 0.4f));
        if (extras != null)
            foreach (float t in extras) Marker(rect, t, clip.length, new Color(1f, 0.85f, 0.2f));
        if (impact > 0f) Marker(rect, impact, clip.length, new Color(0.3f, 0.9f, 1f));
        Marker(rect, end, clip.length, new Color(0.95f, 0.4f, 0.4f));

        float next = GUI.HorizontalSlider(rect, Scrub, 0f, clip.length);
        if (!Mathf.Approximately(next, Scrub)) { Scrub = next; Playing = false; }
    }

    private static void Marker(Rect rect, float time, float length, Color color)
    {
        if (length <= 0f) return;
        float x = Mathf.Lerp(rect.x + 4f, rect.xMax - 4f, Mathf.Clamp01(time / length));
        EditorGUI.DrawRect(new Rect(x - 1f, rect.y, 2f, rect.height), color);
    }
}
