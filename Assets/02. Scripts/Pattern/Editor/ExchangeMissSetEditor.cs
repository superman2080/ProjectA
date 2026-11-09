using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 밀림 세트 인스펙터 — 짝마다 플레이어(수비)·적(공격) 팝업과 <c>빈 칸 채우기</c>를 얹는다(Plan 1 Step 4-b).
/// 원래 인스펙터는 그대로 아래에 그린다(트림 숫자를 직접 볼 수 있게).
/// </summary>
[CustomEditor(typeof(ExchangeMissSet))]
public class ExchangeMissSetEditor : Editor
{
    private float fillBeats = 1f;

    public override void OnInspectorGUI()
    {
        var set = (ExchangeMissSet)target;
        var library = BeatClipAssign.FindLibrary();

        if (library == null)
        {
            EditorGUILayout.HelpBox("Beat Clip Library가 없습니다 — Pattern Studio › 박 라이브러리에서 만드세요.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.LabelField("라이브러리에서 고르기", EditorStyles.boldLabel);

            for (int i = 0; i < set.Count; i++)
            {
                var pair = set.PairAt(i);
                if (pair == null) continue;

                EditorGUILayout.LabelField($"짝 [{i}]", EditorStyles.miniBoldLabel);
                DrawSlot(set, library, pair.Player, $"  플레이어 ({BeatClipAssign.RoleLabel(BeatClipRole.Defense)})", BeatClipRole.Defense);
                DrawSlot(set, library, pair.Enemy, $"  적 ({BeatClipAssign.RoleLabel(BeatClipRole.Attack)})", BeatClipRole.Attack);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                fillBeats = EditorGUILayout.FloatField(new GUIContent("채울 박", "빈 칸에 넣을 박 수(노드 간격)."), fillBeats);

                if (GUILayout.Button("빈 칸 채우기", GUILayout.Width(100f)))
                {
                    var players = Enumerable.Range(0, set.Count).Select(i => set.PairAt(i)?.Player).ToList();
                    var enemies = Enumerable.Range(0, set.Count).Select(i => set.PairAt(i)?.Enemy).ToList();
                    int filled = BeatClipAssign.FillEmpty(set, players, BeatClipRole.Defense, fillBeats, library)
                               + BeatClipAssign.FillEmpty(set, enemies, BeatClipRole.Attack, fillBeats, library);
                    Debug.Log($"[ExchangeMissSet] '{set.name}' 빈 칸 {filled}개를 채웠습니다.", set);
                }
            }

            EditorGUILayout.Space();
        }

        DrawDefaultInspector();
    }

    private static void DrawSlot(ExchangeMissSet set, BeatClipLibrary library, ClipAlignment slot, string label, BeatClipRole role)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            var picked = BeatClipAssign.Popup(label, library, role, slot.LibraryEntryId);
            if (picked != null) BeatClipAssign.Assign(set, slot, picked, library);

            if (!string.IsNullOrEmpty(slot.LibraryEntryId))
            {
                var entry = library.Find(slot.LibraryEntryId);
                if (entry == null) GUILayout.Label("라이브러리에 없음", EditorStyles.miniLabel, GUILayout.Width(90f));
                else if (!slot.EditorMatchesLibraryOwned(entry.Alignment) && GUILayout.Button("동기화", GUILayout.Width(60f)))
                    BeatClipSync.SyncSlot(library, new BeatSlotRef(set, slot, BeatSlotKind.MissPlayer, 0));

                if (GUILayout.Button("연결 끊기", GUILayout.Width(70f)))
                    BeatClipSync.Unlink(new BeatSlotRef(set, slot, BeatSlotKind.MissPlayer, 0));
            }
        }
    }
}
