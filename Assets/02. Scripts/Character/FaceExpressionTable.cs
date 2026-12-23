using System;
using UnityEngine;

/// <summary>
/// 표정 이름(<c>DialogData.expression</c>) → 얼굴 감정 다섯의 세기(docs/FaceExpression). 이름과 값의 원천은
/// <c>docs/ArtDirection/ArtDirection.md</c> §6-1이다. 표에 없는 이름 · 빈 이름은 무표정.
/// </summary>
[CreateAssetMenu(menuName = "Dialog/Face Expression Table", fileName = "FaceExpressionTable")]
public class FaceExpressionTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string expression;
        [Range(0f, 1f)] public float happy, angry, sad, relaxed, surprised;

        /// <summary><see cref="DialogFace.EmotionShapes"/>와 같은 순서.</summary>
        public readonly float this[int i] => i switch { 0 => happy, 1 => angry, 2 => sad, 3 => relaxed, _ => surprised };
    }

    [SerializeField] private Entry[] entries = Array.Empty<Entry>();

    public Entry Resolve(string expression)
    {
        if (!string.IsNullOrEmpty(expression))
            foreach (Entry e in entries)
                if (e.expression == expression) return e;
        return default;
    }
}
