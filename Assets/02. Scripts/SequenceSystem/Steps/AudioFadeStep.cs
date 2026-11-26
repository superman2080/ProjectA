using System;
using UnityEngine;

namespace SequenceSpace
{
    /// <summary>
    /// 씬의 AudioSource 하나를 목표 음량까지 서서히 바꾸고, 원하면 같은 진행도로 로우패스를 건다(먹먹해짐).
    /// 이어폰을 끼는 순간 바깥 소리가 줄어드는 연출이 첫 용도다(docs/TutorialScenario F).
    ///
    /// <para>실제 진행은 대상에 붙는 <see cref="AudioFadeDriver"/>가 한다 — <see cref="waitForEnd"/>를 끄면
    /// 이 스텝은 바로 끝나고 페이드는 뒤에서 이어진다.</para>
    ///
    /// <para><b>⚠ 슬롯에는 GameObject를 배선한다</b> — <c>SequenceBindings.Resolve</c>는 GameObject에서만
    /// 컴포넌트를 찾아 준다.</para>
    ///
    /// <para><b>주의: 클래스 이름과 네임스페이스를 바꾸지 않는다</b>(<c>[SerializeReference]</c>).</para>
    /// </summary>
    [Serializable]
    public class AudioFadeStep : SequenceStep
    {
        [SequenceSlot]
        [Tooltip("AudioSource가 붙은 오브젝트(GameObject로 배선). MusicPlayer가 있으면 그 FadeFactor를 움직인다.")]
        [SerializeField] private string sourceSlot;

        [Tooltip("목표 음량(0~1). MusicPlayer 대상이면 Music 채널에 곱해지는 계수다.")]
        [Range(0f, 1f)]
        [SerializeField] private float targetVolume;

        [Tooltip("걸리는 시간(초, 스케일 시간 — 일시정지에 같이 멈춘다).")]
        [Min(0f)]
        [SerializeField] private float duration = 1f;

        [Tooltip("로우패스 목표 차단 주파수(Hz). 0이면 로우패스를 안 건드린다. 22000이면 다시 연다.")]
        [Min(0f)]
        [SerializeField] private float lowPassCutoff;

        [Tooltip("페이드가 끝날 때까지 시퀀스를 막는다. 끄면 바로 다음 스텝으로 가고 페이드는 뒤에서 이어진다.")]
        [SerializeField] private bool waitForEnd = true;

        [Tooltip("음량 0에 닿으면 재생을 멈춘다.")]
        [SerializeField] private bool stopAtZero = true;

        public string SourceSlot => sourceSlot;

        [NonSerialized] private AudioFadeDriver driver;

        public override void Enter(SequenceContext context)
        {
            driver = null;

            GameObject target = context.Bindings.Resolve<GameObject>(sourceSlot, context.Runner);
            if (target == null) return;

            driver = target.GetComponent<AudioFadeDriver>();
            if (driver == null) driver = target.AddComponent<AudioFadeDriver>();

            driver.Begin(targetVolume, duration, lowPassCutoff, stopAtZero);
        }

        public override bool IsFinished(SequenceContext context)
            => !waitForEnd || driver == null || !driver.IsRunning;

        public override void Exit(SequenceContext context)
        {
            // 기다리던 페이드가 러너 Stop으로 끊기면 목표값으로 맞춰 둔다(소리가 어중간하게 남지 않게).
            if (waitForEnd && driver != null) driver.Finish();
            driver = null;
        }

        public override string Label => $"AudioFade '{sourceSlot}' → {targetVolume:0.##} ({duration:0.##}s)";
    }
}
