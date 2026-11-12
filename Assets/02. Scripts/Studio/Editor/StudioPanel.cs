using PatternSpace;
using UnityEngine;

/// <summary>
/// Pattern Studio 창 안에 그려지는 편집 화면 하나(docs/PatternStudio B-1).
/// 예전에는 툴마다 <c>EditorWindow</c>였다 — 본문을 <b>한 줄도 안 바꾸고</b> 옮기려고, 그 본문이 쓰던
/// <c>EditorWindow</c> 멤버(<see cref="position"/> · <see cref="Repaint"/> · 저장 표시 · 알림)만 여기서 같은 이름으로 대신한다.
///
/// <para>수명: 창이 <c>CreateInstance</c>로 만들고(<c>HideFlags.DontSave</c> — 도메인 리로드를 넘어 살아남는다)
/// 창이 닫힐 때 파기한다. <c>OnEnable</c>/<c>OnDisable</c>은 ScriptableObject라 Unity가 부르고,
/// <c>OnGUI</c>/<c>Update</c>/<c>OnFocus</c>는 창이 리플렉션으로 부른다(예전 <c>EditorWindow</c>와 같은 메시지 이름).</para>
/// </summary>
public abstract class StudioPanel : ScriptableObject
{
    [System.NonSerialized] internal PatternStudioWindow Host;

    /// <summary>패널이 그려지는 영역. 좌상단이 (0, 0)이다 — 본문은 크기(<c>width</c>·<c>height</c>)만 쓴다.</summary>
    public Rect position { get; internal set; }

    public void Repaint()
    {
        if (Host != null) Host.Repaint();
    }

    public void ShowNotification(GUIContent content)
    {
        if (Host != null) Host.ShowNotification(content);
    }

    /// <summary>저장 안 된 변경이 있는가. 창이 모든 패널의 것을 모아 자기 <c>hasUnsavedChanges</c>로 낸다.</summary>
    public bool hasUnsavedChanges { get; set; }

    public string saveChangesMessage { get; set; }

    /// <summary>창을 닫을 때 "저장" 을 고르면 불린다(<c>EditorWindow.SaveChanges</c>와 같은 뜻).</summary>
    public virtual void SaveChanges() => hasUnsavedChanges = false;

    // ── 공유 선택(docs/PatternStudio B-3) ──────────────────────────────────────

    /// <summary>이 패널이 지금 편집 중인 패턴. 패턴을 모르는 패널(채보·클립)은 null.</summary>
    public virtual Pattern ContextPattern => null;

    /// <summary>창이 고른 패턴을 이 패널에 넣는다. 패턴을 모르는 패널은 무시한다.</summary>
    public virtual void ApplyContextPattern(Pattern pattern) { }

    /// <summary>
    /// 같은 패턴의 노드 구성이 창에서 바뀌었다(docs/PatternNodeEdit) — 패턴을 다시 읽어야 하는 패널만 재정의한다.
    /// 창은 저장 안 된 변경이 있는 패널이 있으면 편집을 막으므로, 여기서 버릴 편집은 없다.
    /// </summary>
    public virtual void OnContextPatternEdited() { }

    /// <summary>
    /// 패턴에 아직 안 쓴 편집이 있는가. 기본은 <see cref="hasUnsavedChanges"/>이고, 창 값과 에셋을 직접 비교하는 패널은 재정의한다
    /// (동작 패널은 <c>hasUnsavedChanges</c>를 쓰지 않는다 — docs/PatternNodeEdit QA BUG-1).
    /// </summary>
    public virtual bool HasPendingEdits => hasUnsavedChanges;

    /// <summary>
    /// 임팩트 기준 스크럽 시각(docs/PatternStudio C-6). 동작·이펙트가 같은 <c>t</c>를 보도록 창이 단계를 옮길 때 넘겨준다.
    /// 시간축이 없는 패널은 NaN이고 대입을 무시한다.
    /// </summary>
    public virtual float ScrubTime { get => float.NaN; set { } }
}
