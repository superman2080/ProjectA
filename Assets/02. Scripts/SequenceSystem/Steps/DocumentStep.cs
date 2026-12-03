using System;
using UnityEngine;

namespace SequenceSpace
{
    /// <summary>
    /// 문서 UI(<see cref="DocumentView"/>)를 띄우거나 찢는다(docs/TutorialScenario K-3).
    /// <c>Show</c>는 즉시 끝난다(다음 입력은 뒤의 <see cref="WaitInputStep"/>이 기다린다), <c>Tear</c>는 찢기 연출이 끝날 때까지 기다린다.
    ///
    /// <para><b>주의: 클래스 이름과 네임스페이스를 바꾸지 않는다</b>(<c>[SerializeReference]</c>).</para>
    /// </summary>
    [Serializable]
    public class DocumentStep : SequenceStep
    {
        public enum DocumentAction { Show, Tear }

        [SerializeField] private DocumentAction action;

        [Tooltip("Show일 때 보여 줄 문면(언어마다 글자 + 사진).")]
        [SerializeField] private DocumentContent content;

        [NonSerialized] private DocumentView view;

        public override void Enter(SequenceContext context)
        {
            view = DocumentView.Instance;
            if (view == null)
            {
                Debug.LogWarning("[DocumentStep] 씬에 DocumentView가 없습니다. 건너뜁니다.", context.Runner);
                return;
            }

            if (action == DocumentAction.Show) view.Show(content);
            else view.Tear();
        }

        public override bool IsFinished(SequenceContext context)
            => action == DocumentAction.Show || view == null || !view.IsBusy;

        public override string Label => action == DocumentAction.Show
            ? $"Document Show '{(content != null ? content.name : "none")}'"
            : "Document Tear";
    }
}
