using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

/// <summary>
/// 모든 문자열 테이블에서 빈 칸(키는 있는데 그 언어 값이 없음)을 찾는다(docs/Localization).
/// 빈 칸은 게임 화면에 패키지의 "No translation found" 글자로 나온다 — 출시 · 언어 추가 전에 돌린다.
/// </summary>
public static class LocalizationTableCheck
{
    [MenuItem("Tools/Localization/Check Tables")]
    public static void Menu()
    {
        string report = Run();
        Debug.Log(report);
        EditorUtility.DisplayDialog("Localization", report.Length > 1500 ? report.Substring(0, 1500) + "\n…(콘솔 참고)" : report, "OK");
    }

    public static string Run()
    {
        var gaps = new List<string>();
        int checkedCount = 0;
        foreach (var col in LocalizationEditorSettings.GetStringTableCollections())
            foreach (var key in col.SharedData.Entries)
                foreach (var table in col.StringTables)
                {
                    checkedCount++;
                    var entry = table.GetEntry(key.Id);
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Value))
                        gaps.Add($"{col.TableCollectionName} / {table.LocaleIdentifier.Code} / {key.Key}");
                }
        if (checkedCount == 0) return "INCONCLUSIVE: 검사할 항목이 없다(테이블 · 로케일이 없음).";
        return gaps.Count == 0
            ? $"COMPLETE: {checkedCount}칸 검사, 빈 칸 없음"
            : $"GAPS {gaps.Count}/{checkedCount}:\n  " + string.Join("\n  ", gaps);
    }
}
