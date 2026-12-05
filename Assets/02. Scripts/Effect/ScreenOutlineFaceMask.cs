using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 화면 외곽선이 인물 얼굴 안쪽(눈 · 코 · 입 굴곡)에 선을 긋지 않게 한다(docs/ScreenOutline, 2026-12-03 사용자 요청).
/// 씬이 로드될 때 VRM 인물의 얼굴(<c>Head</c> 렌더러의 <c>Material_head</c> 서브메시)에 스텐실 표시 재질
/// (<c>Resources/ScreenOutlineFaceMask</c>, 셰이더 <c>Hidden/ScreenOutlineFaceMask</c>)을 그리고,
/// <c>Hidden/AnimeScreenOutline</c>은 그 스텐실 비트(64)가 선 픽셀은 건너뛴다. 얼굴 윤곽은 배경 쪽 픽셀에서 그대로 그려진다.
/// 대역 · 배우 · 플레이어 사본이 씬마다 흩어져 있어 하나하나 손대지 않고 여기 한 곳에서 붙인다.
/// <list type="bullet">
/// <item>얼굴이 마지막 서브메시면 재질을 한 장 덧붙인다(Unity가 덧붙인 재질을 마지막 서브메시에 다시 그린다 — 표정 블렌드셰이프까지 정확).</item>
/// <item>아니면(오가타: 얼굴 0번 · 장신구 1번) 같은 메시 · 뼈대의 숨은 사본 렌더러가 얼굴 서브메시만 그린다 — 블렌드셰이프 값은 매 프레임 따라간다.</item>
/// </list>
/// ⚠ 이름 규칙(VRM: <c>Head</c> 렌더러 + <c>Material_head</c>)에 기댄다 — 다른 얼굴 모델이 생기면 <see cref="FaceSubmesh"/>에 더한다.
/// </summary>
public static class ScreenOutlineFaceMask
{
    private const string MaterialPath = "ScreenOutlineFaceMask";
    private const string ProxyName = "__OutlineFaceMask";
    private static Material mask;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++) Apply(SceneManager.GetSceneAt(i));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

    /// <summary>얼굴 서브메시 번호, 얼굴이 아니면 -1.</summary>
    private static int FaceSubmesh(Renderer r)
    {
        if (r.name != "Head") return -1;
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.StartsWith("Material_head")) return i;
        return -1;
    }

    public static void Apply(Scene scene)
    {
        if (mask == null) mask = Resources.Load<Material>(MaterialPath);
        if (mask == null || !scene.IsValid()) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                int face = FaceSubmesh(r);
                if (face < 0) continue;
                var mats = r.sharedMaterials;
                if (mats.Contains(mask) || r.transform.parent.Find(ProxyName) != null) continue;
                if (face == mats.Length - 1) { r.sharedMaterials = mats.Append(mask).ToArray(); continue; }
                if (face == 0 && r is SkinnedMeshRenderer smr) AddProxy(smr);
            }
    }

    // a renderer with fewer materials than submeshes draws only the first ones — material [mask] draws submesh 0 = the face
    private static void AddProxy(SkinnedMeshRenderer src)
    {
        var go = new GameObject(ProxyName);
        go.layer = src.gameObject.layer;
        go.transform.SetParent(src.transform.parent, false);
        go.transform.SetLocalPositionAndRotation(src.transform.localPosition, src.transform.localRotation);
        go.transform.localScale = src.transform.localScale;
        var p = go.AddComponent<SkinnedMeshRenderer>();
        p.sharedMesh = src.sharedMesh;
        p.bones = src.bones;
        p.rootBone = src.rootBone;
        p.localBounds = src.localBounds;
        p.updateWhenOffscreen = src.updateWhenOffscreen;
        p.sharedMaterials = new[] { mask };
        p.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        p.receiveShadows = false;
        go.AddComponent<FaceMaskProxy>().Bind(src, p);
    }
}

/// <summary><see cref="ScreenOutlineFaceMask"/>의 숨은 사본이 원본의 블렌드셰이프 · 표시 여부를 따라가게 한다.</summary>
public class FaceMaskProxy : MonoBehaviour
{
    private SkinnedMeshRenderer source, proxy;

    public void Bind(SkinnedMeshRenderer src, SkinnedMeshRenderer dst) { source = src; proxy = dst; }

    private void LateUpdate()
    {
        if (source == null) { Destroy(gameObject); return; }
        proxy.enabled = source.enabled && source.gameObject.activeInHierarchy;
        int n = source.sharedMesh != null ? source.sharedMesh.blendShapeCount : 0;
        for (int i = 0; i < n; i++) proxy.SetBlendShapeWeight(i, source.GetBlendShapeWeight(i));
    }
}
