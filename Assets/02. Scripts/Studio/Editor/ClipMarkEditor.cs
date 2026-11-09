using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 클립의 Start / Impact / End 마크를 찍는 UI 한 벌(docs/PatternStudio B-5).
/// 박 라이브러리 · 키 세트 · 동작이 각자 같은 버튼 줄과 입력 칸을 들고 있던 것을 여기로 모았다.
/// 무엇을 저장하는가(라이브러리 원소 · 키 세트 변주 · 패턴 슬롯)는 부르는 쪽이 정한다 — 여기는 값만 고친다.
/// </summary>
public static class ClipMarkEditor
{
    /// <summary>편집 중인 마크 세 개(클립 절대 초). Impact 0 = 없음.</summary>
    public struct Marks
    {
        public float Start;
        public float Impact;
        public float End;

        public Marks(float start, float impact, float end)
        {
            Start = start;
            Impact = impact;
            End = end;
        }
    }

    /// <summary>
    /// 버튼 줄: 지금 스크럽 시각(<paramref name="now"/>)을 Start / Impact / End에 찍는다.
    /// <paramref name="onImpact"/>가 있으면 Impact 버튼이 그것을 부른다(동작 편집기처럼 찍을 때 따로 할 일이 있는 경우).
    /// <paramref name="extraButtons"/>는 같은 줄 끝에 붙는 그 툴만의 버튼(자동 임팩트 · 추가 임팩트 등)이다.
    /// </summary>
    public static void DrawButtons(ref Marks marks, float now, string prefix = "", string impactLabel = "Impact",
                                   Action onImpact = null, Action extraButtons = null)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button($"Mark {prefix}Start")) marks.Start = now;
            if (GUILayout.Button($"Mark {prefix}{impactLabel}"))
            {
                if (onImpact != null) onImpact();
                else marks.Impact = now;
            }
            if (GUILayout.Button($"Mark {prefix}End")) marks.End = now;
            extraButtons?.Invoke();
        }
    }

    /// <summary>입력 칸 세 개 — 에셋에 들어갈 숫자(클립 초)를 그대로 보인다. <paramref name="clipLength"/> ≤ 0이면 상한을 안 건다.</summary>
    public static void DrawFields(ref Marks marks, float clipLength, string prefix = "", string impactLabel = "Impact (clip s, 0 = 없음)")
    {
        float max = clipLength > 0f ? clipLength : float.MaxValue;
        marks.Start = Mathf.Clamp(EditorGUILayout.FloatField($"{prefix}Start (clip s)", marks.Start), 0f, max);
        marks.Impact = Mathf.Max(EditorGUILayout.FloatField($"{prefix}{impactLabel}", marks.Impact), 0f);
        marks.End = Mathf.Clamp(EditorGUILayout.FloatField($"{prefix}End (clip s)", marks.End), 0f, max);
    }

    /// <summary>구간 검사 두 줄 — End ≤ Start, Impact가 구간 밖(런타임은 트림 끝으로 폴백한다).</summary>
    public static void DrawRangeWarnings(in Marks marks, string impactName = "Impact")
    {
        if (marks.End <= marks.Start)
            EditorGUILayout.HelpBox("End가 Start보다 뒤여야 합니다.", MessageType.Warning);
        if (marks.Impact > 0f && (marks.Impact < marks.Start || marks.Impact > marks.End))
            EditorGUILayout.HelpBox($"{impactName}가 Start~End 밖입니다 — 쓰는 곳에서 트림 끝으로 폴백합니다.", MessageType.Warning);
    }
}
