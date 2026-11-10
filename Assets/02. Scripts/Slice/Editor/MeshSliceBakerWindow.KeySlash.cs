using System.Collections.Generic;
using PatternSpace;
using UnityEditor;
using UnityEngine;

namespace SliceSpace.EditorTools
{
    /// <summary>
    /// <c>Pattern Studio › 키 세트</c>이 쓰는 공개 진입점(docs/KeySlashTool D10·D14). 창을 띄우지 않고
    /// 감사 탭의 일괄 굽기와 같은 비대화형 경로(<see cref="BakeHumanoid"/>)를 탄다 — 굽기 코드가 한 벌로 남는다.
    /// </summary>
    public partial class MeshSliceBakerWindow
    {
        // 굽기 포즈를 패턴(EnemyDeath) 대신 바깥에서 준다 — 키 베기는 자기 적 클립이 있다(D13).
        private ClipAlignment poseOverride;

        // 여러 장 canonical 평면(키 베기의 임팩트마다 한 장). 비면 예전 한 장 경로.
        private SlicePlane[] canonicalBladePlanes;

        /// <summary>굽기 포즈의 출처 — 덮어쓰기가 있으면 그것, 아니면 대상 패턴의 사망 클립.</summary>
        private ClipAlignment PoseSource => poseOverride ?? (targetPattern != null ? targetPattern.EnemyDeath : null);

        /// <summary>클립의 임팩트 프레임(미지정이면 트림 시작). 키 베기의 판정 임팩트·적 맞는 프레임의 정의다.</summary>
        public static float ImpactOrStart(ClipAlignment a) => a.ImpactTime > 0f ? a.ImpactTime : a.StartOffset;

        /// <summary>
        /// 플레이어 클립 시각 → 적 클립 시각(D8). 두 임팩트가 같은 순간이고 각자 저작 배속으로 흐른다.
        /// </summary>
        public static float EnemyTimeFor(ClipAlignment player, ClipAlignment enemy, float playerTime) =>
            ImpactOrStart(enemy) + (playerTime - ImpactOrStart(player)) * (enemy.Speed / player.Speed);

        /// <summary>
        /// 베는 순간들 — 판정 임팩트보다 앞의 추가 임팩트(오름차순) + 판정 임팩트(마지막). 판정 임팩트가 없으면 빈 목록.
        /// 판정 임팩트 뒤나 트림 시작 앞의 추가 임팩트는 뺀다(§7-3-1 — 판정 임팩트가 마지막 베기다).
        /// </summary>
        public static List<float> CutTimes(ClipAlignment player)
        {
            var times = new List<float>();
            if (player == null || player.ImpactTime <= 0f) return times;

            foreach (float t in player.EditorExtraImpactTimes)
                if (t > player.StartOffset && t < player.ImpactTime) times.Add(t);

            times.Sort();
            times.Add(player.ImpactTime);
            return times;
        }

        /// <summary>
        /// 임팩트마다 절단면 하나를 유도한다(D10·D11).
        ///
        /// <list type="bullet">
        /// <item>칼은 그 임팩트 프레임에서 읽는다 — 법선 = 칼날 장축 × 진행 방향(±1프레임 차분). 기존 한 장 유도와 같은 식이다.</item>
        /// <item>적은 대응되는 적 클립 시각(<see cref="EnemyTimeFor"/>)의 포즈로 선다.</item>
        /// <item>면을 그 순간 적 <b>골반 본 로컬</b>로 옮겼다가 굽기 포즈(적 임팩트)의 골반에서 다시 꺼낸다 —
        /// 시체는 판정 임팩트 포즈로 한 번 굽히므로, 앞선 칼질의 면도 "몸통의 같은 자리"를 가르게 된다.</item>
        /// <item>굽기 포즈 메쉬를 실제로 가르지 않는 면은 버리고 <paramref name="messages"/>에 이유를 남긴다.</item>
        /// </list>
        /// <paramref name="cutTimes"/>는 남은 면이 나온 플레이어 클립 시각이다(같은 순서).
        /// </summary>
        public static bool TryDeriveImpactPlanes(
            GameObject playerPrefabAsset, GameObject enemyPrefabAsset,
            ClipAlignment playerClip, ClipAlignment enemyClip, float duelDistance,
            out SlicePlane[] meshLocal, out SlicePlane[] canonical, out float[] cutTimes, List<string> messages)
        {
            return TryDeriveImpactPlanes(playerPrefabAsset, enemyPrefabAsset,
                new[] { new CutStrike(playerClip, enemyClip, duelDistance) }, out meshLocal, out canonical, out cutTimes, messages);
        }

        /// <summary>칼질 묶음 하나 — 플레이어 클립(임팩트들) · 그때 적이 맞는 클립 · 그 순간의 결투 간격(docs/ComboAllCuts D4).</summary>
        public readonly struct CutStrike
        {
            public readonly ClipAlignment player;
            public readonly ClipAlignment enemy;
            public readonly float duelDistance;

            public CutStrike(ClipAlignment player, ClipAlignment enemy, float duelDistance)
            {
                this.player = player;
                this.enemy = enemy;
                this.duelDistance = duelDistance;
            }
        }

        /// <summary>
        /// 칼질 묶음 여러 개(콤보 노드들)의 면을 한 벌로 유도한다 — 묶음마다 자기 간격·자기 적 포즈에서 골반 로컬로 옮겨 두고,
        /// <b>마지막 묶음</b>의 적 임팩트 포즈(= 굽기 포즈)에서 꺼낸다. 원소 하나면 예전 한 클립 유도와 같다.
        /// <paramref name="cutTimes"/>는 남은 면의 플레이어 클립 시각(묶음이 여럿이면 묶음끼리 겹칠 수 있다 — 로그용).
        /// </summary>
        public static bool TryDeriveImpactPlanes(
            GameObject playerPrefabAsset, GameObject enemyPrefabAsset, IList<CutStrike> strikes,
            out SlicePlane[] meshLocal, out SlicePlane[] canonical, out float[] cutTimes, List<string> messages)
        {
            meshLocal = System.Array.Empty<SlicePlane>();
            canonical = System.Array.Empty<SlicePlane>();
            cutTimes = System.Array.Empty<float>();

            if (strikes == null || strikes.Count == 0) { messages?.Add("칼질이 없습니다."); return false; }
            foreach (var st in strikes)
            {
                if (st.player?.Clip == null || st.enemy?.Clip == null) { messages?.Add("플레이어·적 클립을 모두 지정하세요."); return false; }
                if (st.player.ImpactTime <= 0f) { messages?.Add($"'{st.player.Clip.name}'에 판정 임팩트(Impact)가 없습니다. 마지막 베기 프레임에 찍으세요."); return false; }
            }
            if (playerPrefabAsset == null || enemyPrefabAsset == null) { messages?.Add("플레이어·적 리그가 없습니다."); return false; }

            var final = strikes[strikes.Count - 1];
            var enemyClip = final.enemy;
            float duelDistance = final.duelDistance;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefabAsset);
            var enemy = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefabAsset);
            if (player == null || enemy == null)
            {
                if (player != null) DestroyImmediate(player);
                if (enemy != null) DestroyImmediate(enemy);
                messages?.Add("프리팹 인스턴스를 만들지 못했습니다.");
                return false;
            }

            try
            {
                player.hideFlags = HideFlags.HideAndDontSave;
                enemy.hideFlags = HideFlags.HideAndDontSave;

                // 표준 결투 배치 — canonical 평면의 정의가 이 배치다(TryDerivePlanes와 같다). 굽기 포즈는 마지막 묶음의 간격.
                Vector3 enemyPos = Vector3.forward * duelDistance;
                Quaternion enemyRot = Quaternion.Euler(0f, 180f, 0f);
                player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                var skinned = enemy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skinned.Length == 0) { messages?.Add("적 프리팹에 SkinnedMeshRenderer가 없습니다."); return false; }

                int best = 0;
                for (int i = 1; i < skinned.Length; i++)
                    if (skinned[i].bones.Length > skinned[best].bones.Length) best = i;
                var body = skinned[best];

                var animator = enemy.GetComponentInChildren<Animator>();
                Transform hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                if (hips == null) hips = enemy.transform;

                // 1) 묶음마다, 임팩트마다 — 그 순간 골반 로컬의 면
                var localPoints = new List<Vector3>();
                var localNormals = new List<Vector3>();
                var kept = new List<float>();

                foreach (var strike in strikes)
                foreach (float tp in CutTimes(strike.player))
                {
                    var playerClip = strike.player;
                    float dt = 1f / Mathf.Max(playerClip.Clip.frameRate > 0f ? playerClip.Clip.frameRate : 30f, 1f);
                    PoseEnemy(enemy, strike.enemy.Clip, EnemyTimeFor(playerClip, strike.enemy, tp),
                              Vector3.forward * strike.duelDistance, enemyRot);

                    if (!SampleWeapon(player, playerClip.Clip, tp, out Vector3 at, out Vector3 axis))
                    {
                        messages?.Add("플레이어 프리팹에서 칼 본을 찾지 못했습니다.");
                        return false;
                    }

                    SampleWeapon(player, playerClip.Clip, Mathf.Max(tp - dt, 0f), out Vector3 before, out _);
                    SampleWeapon(player, playerClip.Clip, Mathf.Min(tp + dt, playerClip.Clip.length), out Vector3 after, out _);

                    Vector3 travel = after - before;
                    if (travel.sqrMagnitude < 1e-8f) travel = Vector3.up;

                    Vector3 normal = Vector3.Cross(axis, travel);
                    if (normal.sqrMagnitude < 1e-8f)
                    {
                        messages?.Add($"{tp:0.000}s: 칼날 장축과 진행 방향이 나란해 면을 만들 수 없습니다 — 다른 프레임에 찍으세요.");
                        continue;
                    }

                    localPoints.Add(hips.InverseTransformPoint(at));
                    localNormals.Add(hips.InverseTransformDirection(normal).normalized);
                    kept.Add(tp);
                }

                // 2) 굽기 포즈(적 임팩트 = 판정 임팩트 순간)에서 다시 꺼낸다
                PoseEnemy(enemy, enemyClip.Clip, ImpactOrStart(enemyClip), enemyPos, enemyRot);

                var meshList = new List<SlicePlane>();
                var canonList = new List<SlicePlane>();
                var timeList = new List<float>();

                for (int i = 0; i < kept.Count; i++)
                {
                    Vector3 world = hips.TransformPoint(localPoints[i]);
                    Vector3 normal = hips.TransformDirection(localNormals[i]).normalized;

                    var local = SlicePlane.FromPointNormal(
                        body.transform.InverseTransformPoint(world),
                        body.transform.InverseTransformDirection(normal).normalized);

                    if (!PlaneCrossesMesh(body, local))
                    {
                        messages?.Add($"{kept[i]:0.000}s: 면이 적 몸을 빗나갑니다 — 결투 거리({duelDistance:0.00}m)나 임팩트 프레임을 확인하세요.");
                        continue;
                    }

                    meshList.Add(local);
                    canonList.Add(SlicePlane.FromPointNormal(
                        enemy.transform.InverseTransformPoint(world),
                        enemy.transform.InverseTransformDirection(normal).normalized));
                    timeList.Add(kept[i]);
                }

                meshLocal = meshList.ToArray();
                canonical = canonList.ToArray();
                cutTimes = timeList.ToArray();
                return meshLocal.Length > 0;
            }
            finally
            {
                DestroyImmediate(player);
                DestroyImmediate(enemy);
            }
        }

        private static void PoseEnemy(GameObject enemy, AnimationClip clip, float time, Vector3 position, Quaternion rotation)
        {
            enemy.transform.SetPositionAndRotation(position, rotation);
            clip.SampleAnimation(enemy, Mathf.Clamp(time, 0f, clip.length));
            // SampleAnimation이 루트를 클립 값으로 덮는다 — 배치를 되돌린다(TryDerivePlanes와 같은 이유).
            enemy.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>
        /// 면들로 세트 하나를 굽고 정의에 배선한다(D14). 실패하면 null과 이유.
        /// 같은 이름이면 제자리 수정이라 GUID가 유지된다.
        /// </summary>
        public static SliceSet BakeForPlanes(EnemySpace.EnemyDefinition definition, SlicePlane[] meshLocal, SlicePlane[] canonical,
                                             ClipAlignment pose, string setName, out string error)
        {
            var w = CreateInstance<MeshSliceBakerWindow>();
            try
            {
                if (!w.Configure(definition, meshLocal, pose, setName, out error)) return null;

                w.canonicalBladePlanes = canonical;
                w.capMaterial = FindSkinnedCapMaterial(definition);
                w.BakeHumanoid(interactive: false);

                if (w.existingSet == null) error = "조각이 하나도 나오지 않았습니다.";
                return w.existingSet;
            }
            finally
            {
                w.ClearPoseCache();
                DestroyImmediate(w);
            }
        }

        /// <summary>굽지 않고 메모리에서 한 번 잘라 조각 수를 센다(툴 표시용). 실패하면 −1.</summary>
        public static int CountPieces(EnemySpace.EnemyDefinition definition, SlicePlane[] meshLocal, ClipAlignment pose)
        {
            var w = CreateInstance<MeshSliceBakerWindow>();
            try
            {
                if (!w.Configure(definition, meshLocal, pose, "Count", out _)) return -1;

                var pieces = MeshSliceBaker.Slice(w.GetSourceMesh(), w.planes, w.BuildOptions(), out _);
                int count = pieces.Count;
                foreach (var piece in pieces)
                    if (piece.mesh != null) DestroyImmediate(piece.mesh);
                return count;
            }
            finally
            {
                w.ClearPoseCache();
                DestroyImmediate(w);
            }
        }

        private bool Configure(EnemySpace.EnemyDefinition definition, SlicePlane[] meshLocal, ClipAlignment pose,
                               string name, out string error)
        {
            mode = BakeMode.Humanoid;
            enemyDefinition = definition;
            targetPattern = null;
            poseOverride = pose;
            hasBladePlane = false;
            setName = name;
            enemyRendererIndex = DefaultRendererIndex(GetEnemyRenderers());

            planes.Clear();
            if (meshLocal != null) planes.AddRange(meshLocal);

            error = GetBlockingReason();
            return error == null;
        }

        /// <summary>정의가 이미 든 시체 프리팹의 단면 머티리얼(마지막 슬롯). 없으면 null — 원본 머티리얼로 폴백한다.</summary>
        private static Material FindSkinnedCapMaterial(EnemySpace.EnemyDefinition definition)
        {
            var set = definition != null ? definition.DeathSliceSet : null;
            if (set == null || set.CorpsePrefab == null) return null;

            var renderer = set.CorpsePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mats = renderer != null ? renderer.sharedMaterials : null;
            return mats != null && mats.Length > 0 ? mats[mats.Length - 1] : null;
        }
    }
}
