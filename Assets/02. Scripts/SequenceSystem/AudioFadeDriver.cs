using UnityEngine;

namespace SequenceSpace
{
    /// <summary>
    /// <see cref="AudioFadeStep"/>의 페이드를 실제로 돌리는 구동 컴포넌트. 대상 오브젝트에 런타임에 붙는다.
    ///
    /// <para><b>왜 스텝이 직접 안 돌리는가</b>: <c>waitForEnd</c>를 끄면 스텝은 바로 끝나고 시퀀스가 다음으로 간다 —
    /// 페이드는 그 뒤에도 이어져야 하므로 스텝 밖(대상 오브젝트)에 산다.</para>
    ///
    /// <para><b>음량의 주인</b>: 대상에 <see cref="MusicPlayer"/>가 있으면 <see cref="MusicPlayer.FadeFactor"/>를,
    /// 없으면 <c>AudioSource.volume</c>을 움직인다(<c>MusicPlayerBase</c>가 볼륨의 주인이라 직접 쓰면 되돌아간다).</para>
    ///
    /// <para>시간은 <c>Time.deltaTime</c> — 일시정지(timeScale 0)에 같이 멈춘다. 끝나면 스스로 꺼진다(다음 페이드가 다시 켠다).</para>
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioFadeDriver : MonoBehaviour
    {
        // 로우패스가 "안 걸린" 상태의 차단 주파수(AudioLowPassFilter 기본 상한).
        public const float OpenCutoff = 22000f;

        private AudioSource source;
        private MusicPlayer music;
        private AudioLowPassFilter lowPass;

        private float fromVolume;
        private float toVolume;
        private float fromCutoff;
        private float toCutoff;
        private float duration;
        private float elapsed;
        private bool stopAtZero;

        /// <summary>페이드가 진행 중인가.</summary>
        public bool IsRunning => enabled;

        /// <param name="cutoff">0이면 로우패스를 안 건드린다.</param>
        public void Begin(float targetVolume, float fadeDuration, float cutoff, bool stopWhenSilent)
        {
            source = GetComponent<AudioSource>();
            music = GetComponent<MusicPlayer>();

            if (source == null)
            {
                Debug.LogError("[AudioFadeDriver] AudioSource가 없습니다.", this);
                enabled = false;
                return;
            }

            fromVolume = music != null ? music.FadeFactor : source.volume;
            toVolume = Mathf.Clamp01(targetVolume);

            lowPass = null;
            if (cutoff > 0f)
            {
                lowPass = GetComponent<AudioLowPassFilter>();
                if (lowPass == null)
                {
                    lowPass = gameObject.AddComponent<AudioLowPassFilter>();
                    lowPass.cutoffFrequency = OpenCutoff;
                }

                fromCutoff = Mathf.Max(10f, lowPass.cutoffFrequency);
                toCutoff = Mathf.Clamp(cutoff, 10f, OpenCutoff);
            }

            duration = Mathf.Max(0f, fadeDuration);
            elapsed = 0f;
            stopAtZero = stopWhenSilent;
            enabled = true;

            if (duration <= 0f) Finish();
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Finish();
                return;
            }

            Apply(elapsed / duration);
        }

        /// <summary>목표값으로 즉시 맞추고 끝낸다.</summary>
        public void Finish()
        {
            if (!enabled) return;

            Apply(1f);
            enabled = false;

            if (!stopAtZero || toVolume > 0f) return;

            if (music != null) music.Stop();
            else if (source != null) source.Stop();
        }

        private void Apply(float t)
        {
            float volume = Mathf.Lerp(fromVolume, toVolume, t);
            if (music != null) music.FadeFactor = volume;
            else if (source != null) source.volume = volume;

            // 주파수는 지수 보간 — 귀에는 옥타브 단위로 고르게 들린다.
            if (lowPass != null)
                lowPass.cutoffFrequency = fromCutoff * Mathf.Pow(toCutoff / fromCutoff, t);
        }
    }
}
