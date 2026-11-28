using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UniVRM10;

namespace ShotStudio
{
    /// <summary>
    /// 캐릭터 하나를 별도 프리뷰 씬에 세우고(열린 씬 무변경) 자세 · 표정 · 칼 표시를 적용해 렌더한다.
    /// 창의 3D 미리보기 · 썸네일 · 생성용 캡처가 전부 이 경로 하나다 — 미리보기와 결과가 어긋나지 않게.
    /// </summary>
    public sealed class ShotPoser : System.IDisposable
    {
        private struct MorphBind { public SkinnedMeshRenderer renderer; public int index; public float weight; }

        private Scene scene;
        private GameObject instance;
        private GameObject source;
        private Animator animator;
        private Camera cam;
        private Light keyLight;
        private HumanPoseHandler poseHandler;
        private readonly List<Renderer> weaponRenderers = new List<Renderer>();
        private readonly List<Renderer> bodyRenderers = new List<Renderer>();
        private readonly Dictionary<string, List<MorphBind>> expressions = new Dictionary<string, List<MorphBind>>();
        private readonly List<SkinnedMeshRenderer> morphRenderers = new List<SkinnedMeshRenderer>();

        public bool HasCharacter => instance != null;
        public bool HasVrmExpressions => expressions.Count > 0;

        public void SetCharacter(GameObject prefab, string[] weaponKeywords)
        {
            if (prefab == source && instance != null) return;
            ClearInstance();
            source = prefab;
            if (prefab == null) return;
            EnsureScene();

            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // VRM 표정은 스크립트를 떼기 전에 읽는다 — Runtime은 플레이 중에만 서므로 표정 에셋의 모프 바인딩을 직접 쓴다.
            var vrm = instance.GetComponentInChildren<Vrm10Instance>(true);
            if (vrm != null && vrm.Vrm != null) ReadExpressions(vrm);

            StripBehaviours(instance);
            animator = instance.GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (IsWeapon(r.transform, weaponKeywords)) weaponRenderers.Add(r);
                else bodyRenderers.Add(r);
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
        }

        private void ReadExpressions(Vrm10Instance vrm)
        {
            var e = vrm.Vrm.Expression;
            Add("Neutral", e.Neutral); Add("Happy", e.Happy); Add("Angry", e.Angry);
            Add("Sad", e.Sad); Add("Relaxed", e.Relaxed); Add("Surprised", e.Surprised);

            void Add(string key, VRM10Expression clip)
            {
                var list = new List<MorphBind>();
                if (clip != null)
                {
                    foreach (var b in clip.MorphTargetBindings)
                    {
                        var t = vrm.transform.Find(b.RelativePath);
                        var smr = t != null ? t.GetComponent<SkinnedMeshRenderer>() : null;
                        if (smr == null) continue;
                        list.Add(new MorphBind { renderer = smr, index = b.Index, weight = b.Weight * MorphTargetBinding.VRM_TO_UNITY });
                    }
                }
                // 표정 슬롯이 비어 있으면 이름으로 찾는다 — Kira_Girl은 슬롯이 비고 얼굴에 EA_happy_eye · EA_brow_happy 같은
                // 눈 · 눈썹 블렌드셰이프만 있다(입 없음). 깜빡임 계열은 뺀다.
                if (list.Count == 0 && key != "Neutral")
                {
                    foreach (var smr in vrm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var mesh = smr.sharedMesh;
                        if (mesh == null) continue;
                        for (int i = 0; i < mesh.blendShapeCount; i++)
                        {
                            string n = mesh.GetBlendShapeName(i);
                            if (n.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0
                                && n.IndexOf("blink", System.StringComparison.OrdinalIgnoreCase) < 0)
                                list.Add(new MorphBind { renderer = smr, index = i, weight = 100f });
                        }
                    }
                }
                foreach (var b in list) if (!morphRenderers.Contains(b.renderer)) morphRenderers.Add(b.renderer);
                if (list.Count > 0) expressions[key] = list;
            }
        }

        private static bool IsWeapon(Transform t, string[] keywords)
        {
            for (; t != null; t = t.parent)
                foreach (var k in keywords)
                    if (!string.IsNullOrEmpty(k) && t.name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>클립 시각의 자세 + 고개 · 상체 다듬기(근육값, -1~1). 클립은 바뀌지 않는다.</summary>
        public void Pose(AnimationClip clip, float time, float headYaw, float headPitch, float spineTwist)
        {
            if (instance == null) return;
            var root = instance.transform;
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // ⚠ PlayableGraph(ClipMarkPreview 경로)가 아니라 SampleAnimation이다 — 프리뷰 씬 사본에서 그래프 평가가
            //   뼈를 안 움직이는 모델이 있다(Enemy_HannyaYakuza 실측). 루트 모션 이동은 구도가 몸 경계 기준이라 상관없다.
            if (animator != null && clip != null)
                clip.SampleAnimation(animator.gameObject, Mathf.Clamp(time, 0f, clip.length));

            if (animator != null && animator.isHuman && (headYaw != 0f || headPitch != 0f || spineTwist != 0f))
            {
                poseHandler ??= new HumanPoseHandler(animator.avatar, animator.transform);
                var hp = new HumanPose();
                poseHandler.GetHumanPose(ref hp);
                AddMuscle(ref hp, "Neck Turn Left-Right", headYaw * 0.4f);
                AddMuscle(ref hp, "Head Turn Left-Right", headYaw * 0.6f);
                AddMuscle(ref hp, "Neck Nod Down-Up", headPitch * 0.4f);
                AddMuscle(ref hp, "Head Nod Down-Up", headPitch * 0.6f);
                AddMuscle(ref hp, "Spine Twist Left-Right", spineTwist * 0.5f);
                AddMuscle(ref hp, "Chest Twist Left-Right", spineTwist * 0.5f);
                poseHandler.SetHumanPose(ref hp);
            }
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private static readonly Dictionary<string, int> muscleIndex = new Dictionary<string, int>();
        private static void AddMuscle(ref HumanPose hp, string name, float delta)
        {
            if (delta == 0f) return;
            if (muscleIndex.Count == 0)
                for (int i = 0; i < HumanTrait.MuscleCount; i++) muscleIndex[HumanTrait.MuscleName[i]] = i;
            if (muscleIndex.TryGetValue(name, out int idx) && idx < hp.muscles.Length)
                hp.muscles[idx] = Mathf.Clamp(hp.muscles[idx] + delta, -1f, 1f);
        }

        /// <summary>VRM 표정 가중치(여러 개 합). VRM이 아니면 아무것도 안 한다(태그만으로 표정).</summary>
        public void SetExpression(VrmWeight[] weights)
        {
            foreach (var smr in morphRenderers)
            {
                if (smr == null || smr.sharedMesh == null) continue;
                for (int i = 0; i < smr.sharedMesh.blendShapeCount; i++) smr.SetBlendShapeWeight(i, 0f);
            }
            if (weights == null) return;
            var sum = new Dictionary<(SkinnedMeshRenderer, int), float>();
            foreach (var w in weights)
            {
                if (w == null || !expressions.TryGetValue(w.key, out var list)) continue;
                foreach (var b in list)
                {
                    sum.TryGetValue((b.renderer, b.index), out float v);
                    sum[(b.renderer, b.index)] = v + b.weight * w.weight;
                }
            }
            foreach (var kv in sum) kv.Key.Item1.SetBlendShapeWeight(kv.Key.Item2, Mathf.Min(kv.Value, 100f));
        }

        public void SetWeaponVisible(bool visible)
        {
            foreach (var r in weaponRenderers) if (r != null) r.enabled = visible;
        }

        /// <summary>지금 자세를 카메라 프리셋대로 렌더. <paramref name="yaw"/> 0 = 인물 정면.</summary>
        public Texture2D Render(CameraPresetDef preset, float yaw, float pitch, float zoom, int width, int height, Color background)
        {
            if (instance == null) return null;

            // 인물 높이: 발 아래 ~ 렌더러 윗면. 얼굴 계열 프리셋은 머리 뼈를 가로 중심으로.
            Bounds b = default; bool first = true;
            foreach (var r in bodyRenderers)
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            if (first) b = new Bounds(Vector3.up, Vector3.one * 2f);
            float bottom = Mathf.Max(b.min.y, 0f);
            float top = b.max.y;
            float stature = Mathf.Max(top - bottom, 0.5f);

            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            float span = stature * preset.span / Mathf.Max(zoom, 0.1f);
            Vector3 aim;
            if (preset.camera == ShotCamera.Full || head == null)
                aim = new Vector3(b.center.x, bottom + stature * 0.5f, b.center.z);
            else
            {
                float frameTop = top + span * 0.06f;
                aim = new Vector3(head.position.x, frameTop - span * 0.5f, head.position.z);
            }

            cam.fieldOfView = 22f;
            float dist = span * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Quaternion rot = Quaternion.Euler(-pitch, yaw, 0f);
            Vector3 dir = rot * Vector3.forward; // 인물 정면(+Z)에서 바라본다
            cam.transform.position = aim + dir * dist;
            cam.transform.rotation = Quaternion.LookRotation(aim - cam.transform.position);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = dist + 10f;
            cam.backgroundColor = background;
            keyLight.transform.rotation = Quaternion.Euler(35f, yaw + 180f + 30f, 0f); // 카메라 쪽에서 30° 비낀 앞 조명

            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.aspect = (float)width / height;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        private void EnsureScene()
        {
            if (scene.IsValid()) return;
            scene = EditorSceneManager.NewPreviewScene();

            var lgo = new GameObject("ShotLight");
            SceneManager.MoveGameObjectToScene(lgo, scene);
            keyLight = lgo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.2f;

            var cgo = new GameObject("ShotCamera");
            SceneManager.MoveGameObjectToScene(cgo, scene);
            cam = cgo.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.enabled = false;
        }

        /// <summary>
        /// 게임 스크립트를 뗀다(포즈만 필요하다). 다른 컴포넌트가 <c>RequireComponent</c>로 기대는 것은 그 패스에서 건너뛴다 —
        /// 그냥 지우면 Unity가 거부하며 콘솔 오류를 찍는다(키라 Humanoid ← Vrm10Instance, QA BUG-6).
        /// </summary>
        private static void StripBehaviours(GameObject go)
        {
            for (int pass = 0; pass < 6; pass++)
            {
                bool left = false;
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    if (IsRequiredByOther(mb)) { left = true; continue; }
                    Object.DestroyImmediate(mb);
                }
                if (!left) return;
            }
        }

        private static bool IsRequiredByOther(Component c)
        {
            var type = c.GetType();
            foreach (var other in c.GetComponents<Component>())
            {
                if (other == null || other == c) continue;
                foreach (RequireComponent req in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                    if (Requires(req.m_Type0, type) || Requires(req.m_Type1, type) || Requires(req.m_Type2, type)) return true;
            }
            return false;

            static bool Requires(System.Type t, System.Type type) => t != null && t.IsAssignableFrom(type);
        }

        private void ClearInstance()
        {
            poseHandler?.Dispose();
            poseHandler = null;
            if (instance != null) Object.DestroyImmediate(instance);
            instance = null;
            animator = null;
            source = null;
            weaponRenderers.Clear();
            bodyRenderers.Clear();
            expressions.Clear();
            morphRenderers.Clear();
        }

        public void Dispose()
        {
            ClearInstance();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            scene = default;
        }
    }
}
