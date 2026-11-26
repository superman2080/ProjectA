using System;
using System.Collections.Generic;
using UnityEngine;

namespace SequenceSpace
{
    /// <summary>
    /// 대사를 띄우고 다 넘어갈 때까지 기다린다.
    ///
    /// <para><b>⚠ <c>Time.timeScale</c>을 건드리지 않는다.</b> CLAUDE.md §7-3의 금지 사항이며,
    /// 멈춰 세우고 싶으면 <see cref="SequenceAsset.HoldMode"/>를 <c>Overlay</c>로 둔다.
    /// 예전 <c>DialogState</c>는 여기서 <c>timeScale = 0</c>을 걸었다.</para>
    /// </summary>
    [Serializable]
    public class DialogStep : SequenceStep
    {
        [SerializeField] private List<DialogData> lines = new();

        [SequenceSlot]
        [Tooltip("비우지 않으면 숫자키(PatternHandler.OnNodeConnected)로도 넘긴다 — 숫자키만 쓰는 튜토리얼용. 비우면 버튼만.")]
        [SerializeField] private string patternHandlerSlot;

        [NonSerialized] private PatternHandler handler;
        [NonSerialized] private DialogUI ui;
        [NonSerialized] private bool autoInput;     // 튜토리얼 오토(docs/TutorialAutoplay)
        [NonSerialized] private float settledAt;
        [NonSerialized] private float autoDelay;

        public string PatternHandlerSlot => patternHandlerSlot;

        [NonSerialized] private bool finished;

        public override void Enter(SequenceContext context)
        {
            finished = false;

            if (lines == null || lines.Count == 0)
            {
                Debug.LogWarning("[DialogStep] 대사가 비어 있습니다. 이 스텝을 건너뜁니다.", context.Runner);
                finished = true;
                return;
            }

            DialogUI dialogUI = DialogUI.Instance;

            if (dialogUI == null)
            {
                Debug.LogError("[DialogStep] 씬에 DialogUI가 없습니다. 이 스텝을 건너뜁니다.", context.Runner);
                finished = true;
                return;
            }

            // 완료 통보를 인자로 받는다. Action 필드에 += 하던 예전 방식은 구독이 안 풀려
            // 대사 상태가 둘 이상 붙으면 서로의 완료를 같이 받았다.
            ui = dialogUI;
            autoInput = context.Runner.AutoInput;
            autoDelay = context.Runner.AutoInputDelay;
            settledAt = -1f;
            if (!string.IsNullOrEmpty(patternHandlerSlot))
            {
                handler = context.Bindings.Resolve<PatternHandler>(patternHandlerSlot, context.Runner);
                if (handler != null) handler.OnNodeConnected += HandleKey;
            }
            dialogUI.SetDialog(lines, () => finished = true);
        }

        public override void Tick(SequenceContext context)
        {
            // 오토: 줄이 다 찍힌 뒤 autoDelay만큼 보여 주고 넘긴다(타자 중엔 건너뛰지 않는다).
            if (!autoInput || finished || ui == null) return;
            if (!ui.IsLineSettled) { settledAt = -1f; return; }
            if (settledAt < 0f) settledAt = Time.time;
            if (Time.time - settledAt < autoDelay) return;
            settledAt = -1f;
            ui.Advance();
        }

        public override bool IsFinished(SequenceContext context) => finished;

        public override void Exit(SequenceContext context)
        {
            if (handler != null) handler.OnNodeConnected -= HandleKey;
            handler = null;
            ui = null;
        }

        private void HandleKey(int index, Vector3 world)
        {
            if (!finished) ui?.Advance();
        }

        public override string Label => lines != null && lines.Count > 0
            ? $"Dialog x{lines.Count} \"{Preview()}\""
            : "Dialog (empty)";

        private string Preview()
        {
            string script = lines[0].script ?? string.Empty;
            return script.Length <= 16 ? script : script.Substring(0, 16) + "...";
        }
    }
}
