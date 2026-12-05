using System;
using System.Collections.Generic;
using UnityEngine;

namespace SequenceSpace
{
    /// <summary>
    /// 전투 대사를 <see cref="CombatBarkView"/>에 넘기고 <b>즉시 끝난다</b> — 시퀀스는 기다리지 않고 바로 다음 드릴로 간다.
    /// 줄 사이 간격(최소 체류)은 창이 맡는다. 전투가 아닌 대사는 <see cref="DialogStep"/>을 쓴다.
    ///
    /// <para><b>주의: 클래스 이름과 네임스페이스를 바꾸지 않는다</b>(<c>[SerializeReference]</c>).</para>
    /// </summary>
    [Serializable]
    public class BarkStep : SequenceStep
    {
        [SerializeField] private List<BarkLine> lines = new();

        public override void Enter(SequenceContext context)
        {
            CombatBarkView view = CombatBarkView.Instance;
            if (view == null)
            {
                Debug.LogWarning("[BarkStep] 씬에 CombatBarkView가 없습니다. 대사를 건너뜁니다.", context.Runner);
                return;
            }

            foreach (BarkLine line in lines) view.Show(line);
        }

        public override bool IsFinished(SequenceContext context) => true;

        public override string Label => lines != null && lines.Count > 0
            ? $"Bark x{lines.Count} \"{lines[0].speaker}: {L10n.Get(lines[0].line)}\""
            : "Bark (empty)";
    }
}
