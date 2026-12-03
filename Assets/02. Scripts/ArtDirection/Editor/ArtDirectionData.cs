using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 아트 디렉션의 데이터 사본(<c>Assets/04. Datas/ArtDirection/ArtDirection.json</c>)을 읽는 유일한 창구.
/// 원천은 <c>docs/ArtDirection/ArtDirection.md</c>다 — 생성 도구(Shot Studio 등)는 프롬프트 · 팔레트를 여기서만 읽는다.
/// 파일이 바뀌면 다음 호출에서 다시 읽는다(수정 시각 비교).
/// </summary>
public static class ArtDirectionData
{
    public const string AssetPath = "Assets/04. Datas/ArtDirection/ArtDirection.json";

    [Serializable] public class PaletteEntry { public string id; public string name; public string hex; public string role; public string use; }
    [Serializable] public class PromptBlock { public string id; public string use; public string positive; public string negative; }

    [Serializable]
    public class Root
    {
        public int version;
        public PaletteEntry[] palette;
        public PromptBlock[] prompts;
    }

    private static Root cached;
    private static DateTime cachedStamp;
    private static bool warnedMissing;

    public static Root Load()
    {
        string full = Path.GetFullPath(AssetPath);
        if (!File.Exists(full))
        {
            if (!warnedMissing) Debug.LogWarning($"[ArtDirection] {AssetPath} 없음 — 규칙 데이터를 못 읽는다(예비값 사용).");
            warnedMissing = true;
            cached = null;
            return null;
        }
        warnedMissing = false;
        DateTime stamp = File.GetLastWriteTimeUtc(full);
        if (cached == null || stamp != cachedStamp)
        {
            cached = JsonUtility.FromJson<Root>(File.ReadAllText(full));
            cachedStamp = stamp;
        }
        return cached;
    }

    /// <summary>프롬프트 블록. 없으면 null.</summary>
    public static PromptBlock Prompt(string id)
    {
        var root = Load();
        if (root?.prompts == null) return null;
        foreach (var p in root.prompts) if (p.id == id) return p;
        Debug.LogWarning($"[ArtDirection] 프롬프트 블록 '{id}' 없음.");
        return null;
    }

    /// <summary>팔레트 색. 없으면 <paramref name="fallback"/>.</summary>
    public static Color PaletteColor(string id, Color fallback)
    {
        var root = Load();
        if (root?.palette != null)
            foreach (var e in root.palette)
                if (e.id == id && ColorUtility.TryParseHtmlString(e.hex, out var c)) return c;
        Debug.LogWarning($"[ArtDirection] 팔레트 '{id}' 없음.");
        return fallback;
    }
}
