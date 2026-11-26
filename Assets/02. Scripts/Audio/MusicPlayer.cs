using UnityEngine;

/// <summary>
/// 배경음 하나를 루프로 재생한다. <b>게임플레이를 모른다</b> — 언제 무엇이 흐를지는 씬 배치가 정한다.
///
/// <para><b>왜 <see cref="ChartGen.ChartPlayer"/>를 쓰지 않는가</b>: 그쪽 오디오는 <b>채보의 시계</b>다
/// (<c>audioSource.time</c>이 패턴 투입 시각을 정한다). 배경음은 판정과 아무 관계가 없으므로
/// 그 클래스에 얹으면 "곡이 아닌 곡"이 생겨 채보 재생 경로에 분기가 는다.</para>
///
/// <para><b>겹치는 것만 <see cref="MusicPlayerBase"/>가 든다</b> — 오디오 소스 · 볼륨 추종 · 템포 질의.
/// 몸통(루프 여부·클립의 출처)은 여기 남는다. 그래서 위 문단은 여전히 유효하다.</para>
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MusicPlayer : MusicPlayerBase
{
    [Tooltip("재생할 배경음. 비우면 아무것도 안 한다(배선이 비면 조용히 비활성되는 기존 규율).")]
    [SerializeField] private AudioClip clip;

    [Tooltip("이 클립의 템포. 연출(균열 맥박 등)이 읽는다 - 재생에는 쓰이지 않는다.")]
    [Min(1f)]
    [SerializeField] private float bpm = 120f;

    [Tooltip("첫 박까지의 초(SongChart.beatOffset과 같은 뜻). 탐색 교전이 이 곡의 박에 패턴을 놓는다(docs/ExploreCombat).")]
    [Min(0f)]
    [SerializeField] private float beatOffset = 0f;

    [SerializeField] private bool playOnStart = true;

    public override float Bpm => bpm;

    /// <summary>
    /// 지금 흐르는 배경음 하나. 탐색 교전(리그 씬)이 탐색 씬의 곡을 찾는 통로다 — 씬을 넘는 참조를 정적 접근자 하나로 둔다.
    /// 마지막으로 켜진 것이 이긴다.
    /// </summary>
    public static MusicPlayer Current { get; private set; }

    private bool warnedNoClock;

    private float fadeFactor = 1f;

    /// <summary>
    /// 연출 페이드 계수(0~1, 기본 1). <b>페이드는 여기로만 건다</b> — <c>audioSource.volume</c>의 주인은
    /// <see cref="MusicPlayerBase"/>라 직접 쓰면 Music 채널 변경 때 되돌아간다(<c>ChartPlayer.fadeFactor</c>와 같은 모양).
    /// </summary>
    public float FadeFactor
    {
        get => fadeFactor;
        set
        {
            fadeFactor = Mathf.Clamp01(value);
            ApplyMusicVolume();
        }
    }

    protected override float VolumeFactor => fadeFactor;

    /// <summary>
    /// <see cref="Time.time"/> 기준 시각 <paramref name="earliest"/> 이후의 첫 박(또는 첫 <paramref name="beatsPerUnit"/>박 단위)의 <see cref="Time.time"/>.
    ///
    /// <para>판정은 <c>Time.time</c>으로 돌고 곡은 오디오 시계로 돈다 — 이 함수가 그 둘을 <b>지금 한 번</b> 잇는다.
    /// 호출부는 패턴마다 한 번 부른다.</para>
    /// </summary>
    // ponytail: 패턴 하나(수 초) 동안의 Time.time ↔ 오디오 드리프트는 무시한다. 어긋남이 실측되면 노드마다 다시 읽는다.
    public float NextBeatTime(float earliest, int beatsPerUnit = 1)
    {
        double beat = 60.0 / Mathf.Max(bpm, 1f);
        float now = Time.time;

        // 곡이 안 흐르면 고정 템포의 Time.time 격자로 폴백한다 — 전투가 멈추는 것보다 낫다.
        if (audioSource == null || audioSource.clip == null || !audioSource.isPlaying)
        {
            if (!warnedNoClock)
            {
                warnedNoClock = true;
                Debug.LogWarning("[MusicPlayer] 곡이 흐르지 않아 고정 템포 격자로 박을 잽니다.", this);
            }

            return now + (float)EnemySpace.ExploreBeat.DelayToNextBeat(now, 0, beat, earliest - now, beatsPerUnit);
        }

        double position = audioSource.timeSamples / (double)audioSource.clip.frequency;
        return now + (float)EnemySpace.ExploreBeat.DelayToNextBeat(position, beatOffset, beat, earliest - now, beatsPerUnit);
    }

    protected override void Awake()
    {
        base.Awake();

        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.clip = clip;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Current = this;

        if (playOnStart) Play();
    }

    public override void Play()
    {
        if (audioSource == null || audioSource.clip == null || audioSource.isPlaying) return;
        audioSource.Play();
    }

    public override void Stop()
    {
        if (audioSource != null) audioSource.Stop();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (Current == this) Current = null;
    }

    private void OnValidate()
    {
        // 루프마다 박 격자가 이어지려면 곡 길이가 박의 정수배여야 한다(CLAUDE.md §5 ⑤와 같은 위험).
        if (clip == null || bpm <= 0f) return;

        // 루프가 이어지려면 곡 전체 길이가 박의 정수배여야 한다(오프셋은 루프마다 같은 자리에 온다).
        double beats = clip.length / (60.0 / bpm);
        if (System.Math.Abs(beats - System.Math.Round(beats)) > 0.05)
            Debug.LogWarning($"[MusicPlayer] '{clip.name}' 길이가 박의 정수배가 아닙니다({beats:0.00}박) - 루프마다 박 격자가 밀립니다.", this);
    }
}
