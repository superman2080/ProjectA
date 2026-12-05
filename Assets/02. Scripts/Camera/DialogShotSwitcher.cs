using System;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 대사 줄마다 샷을 바꾼다(docs/StoryRevenge/TutorialStory T3 연출) — <see cref="DialogUI.LineStarted"/>를 듣고
/// 화자 이름(+ 선택 표정)이 맞는 첫 항목의 vcam만 <see cref="livePriority"/>로 올리고 나머지는 <see cref="idlePriority"/>로 내린다.
/// 대화가 끝나면(<c>LineStarted(null)</c>) 전부 내린다. <see cref="DialogActor"/>와 같은 방식이라 대사 데이터는 고칠 곳이 없다.
///
/// <para>⚠ 이 오브젝트가 켜져 있는 동안의 대화에만 반응한다 — 장면 그룹 안에 두고 그룹을 <c>SetActiveStep</c>으로 켜고 끈다.</para>
/// </summary>
public class DialogShotSwitcher : MonoBehaviour
{
    [Serializable]
    public struct Shot
    {
        [Tooltip("DialogData.name과 같은 화자 이름.")]
        public string speaker;
        [Tooltip("비우면 그 화자의 모든 줄. 채우면 DialogData.expression이 같을 때만(먼저 적은 항목이 이긴다).")]
        public string expression;
        public CinemachineCamera cam;
    }

    [SerializeField] private Shot[] shots = Array.Empty<Shot>();
    [SerializeField] private int livePriority = 30;
    [SerializeField] private int idlePriority = -1;

    void OnEnable() => DialogUI.LineStarted += HandleLine;

    void OnDisable()
    {
        DialogUI.LineStarted -= HandleLine;
        Show(null);
    }

    private void HandleLine(DialogData line)
    {
        if (line == null) { Show(null); return; }
        foreach (Shot s in shots)
        {
            if (s.speaker != line.name) continue;
            if (!string.IsNullOrEmpty(s.expression) && s.expression != line.expression) continue;
            Show(s.cam);
            return;
        }
    }

    private void Show(CinemachineCamera live)
    {
        foreach (Shot s in shots)
        {
            if (s.cam == null) continue;
            int value = s.cam == live ? livePriority : idlePriority;
            if (s.cam.Priority.Value != value) s.cam.Priority = new PrioritySettings { Enabled = true, Value = value };
        }
    }
}
