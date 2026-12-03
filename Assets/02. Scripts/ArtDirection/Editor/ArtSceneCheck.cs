using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>
/// 장면 검사(docs/ArtDirection Step 4): 열린 씬의 카메라 자리(이름이 <c>Cam_</c>로 시작하는 오브젝트)마다
/// 메인 카메라 사본으로 렌더해 <c>Temp/ArtCheck/{씬}/</c>에 저장하고, <c>Tools/ArtCheck/art_check.py --mode scene</c>으로 검사한다.
/// 열린 씬은 바꾸지 않는다(사본 카메라는 저장 안 되는 임시 오브젝트).
/// </summary>
public static class ArtSceneCheck
{
    private const int Width = 1280, Height = 720;

    [MenuItem("Tools/Art Direction/Scene Check (open scenes)")]
    public static void Run()
    {
        string outDir = Path.GetFullPath(Path.Combine("Temp", "ArtCheck", SceneManager.GetActiveScene().name));
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        // 탐색 씬은 메인 카메라가 플레이 중 가산 로드되는 CombatRig에 있다 — 없으면 후처리를 켠 임시 카메라로 렌더한다.
        Camera main = FindMainCamera();
        GameObject go;
        if (main != null) go = Object.Instantiate(main.gameObject);
        else
        {
            Debug.LogWarning("[ArtCheck] 메인 카메라가 없다 — 임시 카메라(FOV 60, 후처리 켬)로 렌더한다. 실제 카메라 설정과 다를 수 있다.");
            go = new GameObject("__ArtCheckCam", typeof(Camera));
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        }
        go.hideFlags = HideFlags.HideAndDontSave;
        foreach (var c in go.GetComponents<Behaviour>())
            if (!(c is Camera) && !(c is UniversalAdditionalCameraData)) Object.DestroyImmediate(c);
        for (int i = go.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

        var cam = go.GetComponent<Camera>();
        var rt = new RenderTexture(Width, Height, 24);
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        cam.enabled = false;
        cam.targetTexture = rt;
        int count = 0;
        try
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Cam_") || t.gameObject.hideFlags != HideFlags.None) continue;
                go.transform.SetPositionAndRotation(t.position, t.rotation);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, t.name + ".png"), tex.EncodeToPNG());
                count++;
            }
        }
        finally
        {
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }

        if (count == 0) { Debug.LogWarning("[ArtCheck] 'Cam_' 카메라 자리가 없다."); return; }
        RunChecker(outDir, count);
    }

    private static Camera FindMainCamera()
    {
        if (Camera.main != null) return Camera.main;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (c.CompareTag("MainCamera")) return c;
        return null;
    }

    private static void RunChecker(string outDir, int count)
    {
        string script = Path.GetFullPath(Path.Combine("Tools", "ArtCheck", "art_check.py"));
        var psi = new ProcessStartInfo("python", $"\"{script}\" --mode scene \"{outDir}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        try
        {
            using var p = Process.Start(psi);
            string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            string head = $"[ArtCheck] {count}장 검사 — 이미지: {outDir}\n";
            if (p.ExitCode == 0) Debug.Log(head + output);
            else Debug.LogWarning(head + output);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[ArtCheck] 검사기 실행 실패(python 필요): {e.Message}\n렌더는 {outDir}에 있다.");
        }
    }
}
