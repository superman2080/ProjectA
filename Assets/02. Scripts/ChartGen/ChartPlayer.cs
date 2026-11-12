using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEngine;

namespace ChartGen
{
    /// <summary>
    /// SongChart를 오디오 재생 시각에 맞춰 순차적으로 PatternHandler.SetPattern에 흘려보내는 재생 글루.
    ///
    /// <para><b>진행의 주인이기도 하다</b>(<see cref="StageMode.Loop"/>). 모든 엔트리는 한 번 나오면 소비되고,
    /// 스테이지는 곡 길이가 아니라 <b>모든 엔트리가 소비되면</b> 끝난다. 처치 엔트리를 끝냈는데 적 체력이 남았으면
    /// <b>그만큼의 노트를 가진 패턴을 끼워 넣어</b> 갚게 한다(docs/EnemyHealth — 예전의 재시도를 대체한다).</para>
    ///
    /// <para><b>⚠ 끼워 넣을 때 미는 것은 채보 시계뿐이고 오디오는 손대지 않는다.</b>
    /// <see cref="chartOffset"/>을 밀어 뒤따르는 엔트리를 통째로 뒤로 보내므로 그 <b>간격</b>이 보존된다.</para>
    ///
    /// <para><b>⚠ 드리프트는 박의 정수배로만 쌓인다.</b> 미는 양을 박(또는 마디) 간격으로 <b>올림</b>하고 끼운 패턴의
    /// 온셋을 박 격자에 앉히므로, 곡이 루프라 끝나지 않는 것과 <b>이 둘이 같이 참일 때만</b> 동기화가 유지된다.</para>
    /// </summary>
    public class ChartPlayer : MusicPlayerBase
    {
        [SerializeField] private SongChart debugChart;
        [SerializeField] private PatternHandler patternHandler;

        [Tooltip("전투 연출. 비우면 적 없이 패턴만 재생된다(기존 동작).")]
        [SerializeField] private EnemySpace.EnemyDirector enemyDirector;

        [Tooltip("마무리 실루엣. 비우면 연출을 기다리지 않고 곧바로 종료한다.")]
        [SerializeField] private FinaleSilhouetteDirector finale;

        // 이 구간은 프리웜 창이자 인트로 연출 창이다. 어느 쪽으로 봐도 짧아져서 좋을 게 없어 하한을 타입으로 못박는다.
        [Min(3f)]
        [SerializeField] private float countdownDuration = 3f;
        [SerializeField] private bool playOnStart = false;

        [Header("진행")]
        [Tooltip("스테이지 모드. GameSession.StageModeOverride가 있으면 그것이 이긴다.")]
        [SerializeField] private StageMode stageMode = StageMode.Loop;

        [Tooltip("처치 엔트리를 끝냈는데 체력이 남았을 때, 끼워 넣을 잔여 패턴이 나오기까지의 대기(박).\n" +
                 "적 반응 클립과 체력 바가 줄어드는 연출이 들어갈 창이기도 하다 - BPM이 빠른 곡에서는 그만큼 짧아진다. 4박 = 1마디.\n" +
                 "⚠ 노출 시간보다 짧으면 노출 시간으로 늘린다(첫 링이 지금보다 이르게 뜰 수 없다).")]
        [Min(1)] [SerializeField] private int retryGapBeats = 4;

        [Tooltip("잔여 패턴의 노드 간격(박).")]
        [Min(0.25f)] [SerializeField] private float residualNodeGapBeats = 1f;

        [Tooltip("미는 양을 마디 단위로 올림한다. 격자 보존에는 박이면 충분하고, 프레이즈 머리에 맞추려면 마디다.")]
        [SerializeField] private bool rewindToBar = false;

        [Tooltip("마디당 박 수. rewindToBar일 때만 쓰인다. 채보가 beatsPerBar를 들고 있으면 그것이 이긴다.")]
        [Min(1)] [SerializeField] private int fallbackBeatsPerBar = 4;

        [Header("종료")]
        [Tooltip("마지막 패턴이 끝나고 종료를 알리기까지의 여운(초). goodWindow + ImpactOffset + 절단 + 히트스톱을 덮는다.")]
        [Min(0f)] [SerializeField] private float outroHold = 1.5f;

        [Tooltip("종료 시 곡을 줄이는 시간(초). 루프곡은 스스로 끝나지 않으므로 이 경로가 유일한 정지 지점이다.")]
        [Min(0f)] [SerializeField] private float outroFade = 0.35f;

        /// <summary>곡이 끝난 순간(모든 엔트리 소비 + 여운). 남은 적 소멸·스테이지 종료가 구독한다.</summary>
        public event System.Action OnSongEnded;

        /// <summary>
        /// 카운트다운이 시작된 순간. 인자는 곡이 시작되기까지 남은 시간(초)이다.
        ///
        /// <para>프리웜(<c>PrepareStage</c>)이 <b>끝난 뒤</b> 발행되므로, 구독자는 적이 이미 배치된 무대를 본다.
        /// 이 창 안에서 끝나는 연출(카메라 인트로 등)이 구독한다.</para>
        /// </summary>
        public event System.Action<float> OnCountdownStarted;

        /// <summary>엔트리 하나의 진행 상태. 채보 에셋은 건드리지 않는다(같은 곡을 다시 플레이할 수 있어야 한다).</summary>
        private sealed class EntryCursor
        {
            public SongChartEntry entry;

            /// <summary>정렬된 전체 목록에서의 위치. 스폰 시각이 같을 때의 정렬 키다(끼운 패턴은 끼운 자리의 값을 쓴다).</summary>
            public int index;

            /// <summary>
            /// 채점에서 뺄 것인가. 끼운 잔여 패턴은 처음부터 참이다(만회 수단이 아니다, §12).
            /// <b>⚠ 취소는 겪은 것으로 치지 않는다</b> — 큐에서 걷혀 다시 나오는 엔트리는 입력할 기회가 없었다.
            /// </summary>
            public bool experienced;
        }

        private List<EntryCursor> ordered;                                     // 정렬된 전체(Play에서 한 번 만든다)
        private List<EntryCursor> pending;                                     // 남은 것. 언제나 index 오름차순
        private readonly List<EntryCursor> inAir = new List<EntryCursor>();    // 투입됐고 아직 완료 안 된 것(FIFO)

        private Coroutine playCoroutine;
        private bool songEndRaised;
        private StageMode activeMode;

        // ── 채보 시계 ────────────────────────────────────────────────────────
        private bool songStarted;
        private int loops;
        private float prevAudioTime;
        private float songTime;
        private float chartOffset;
        private float clipLength;

        // ── 도입부(docs/IntroLoopSong) ──────────────────────────────────────
        // 도입부 소스는 런타임에 만든다(씬 배선 0). 기존 audioSource가 반복부다.
        private AudioSource introSource;
        private bool hasIntro;
        private float introLength;
        private double bodyStartDsp;    // 반복부가 시작하는 DSP 시각. 그 전까지는 도입부 시계다.
        private bool pausedInIntro;
        private int pausedIntroSample;

        private bool cancelRequested;
        private bool bpmWarned;
        private bool residualWarned;
        private float finishAt = float.NaN;
        private float fadeFactor = 1f;

        protected override float VolumeFactor => fadeFactor;

        /// <summary>
        /// GameSession의 선택된 채보를 우선 사용하고, 없으면 debugChart를 사용한다.
        ///
        /// <para><b>공개인 이유</b>: 채점기(<c>ScoreDirector</c>)가 총 노트 수와 만점을 알려면 곡을 알아야 하는데,
        /// 이 판단(<c>SelectedChart ?? debugChart</c>)을 복제하면 <b>디버그 재생에서만 만점이 어긋난다</b>.
        /// 곡의 진실의 원천은 하나여야 한다.</para>
        /// </summary>
        public SongChart ActiveChart =>
            (GameSession.Instance != null && GameSession.Instance.SelectedChart != null)
                ? GameSession.Instance.SelectedChart
                : debugChart;

        /// <summary>재생 중인 채보의 템포. 채보가 없으면 0(=모른다)이다.</summary>
        public override float Bpm => ActiveChart != null ? ActiveChart.bpm : 0f;

        /// <summary>
        /// 채보 시계. <b>오디오 루프를 넘어 단조 증가</b>하며, 재시도 되감기만큼 뒤로 밀려 있다.
        ///
        /// <para><b>⚠ <c>audioSource.time</c>을 직접 쓸 수 없다</b> — 그것은 클립 <b>안의</b> 위치라
        /// 루프마다 0으로 되감기고, 그러면 채보가 곡 2회차에서 처음으로 돌아간다.</para>
        /// </summary>
        public float ChartTime => songTime - chartOffset;

        private void Start()
        {
            if (playOnStart)
                Play();
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            if (patternHandler != null)
                patternHandler.OnPatternComplete += HandlePatternComplete;
        }

        protected override void OnDisable()
        {
            base.OnDisable();

            if (patternHandler != null)
                patternHandler.OnPatternComplete -= HandlePatternComplete;
        }

        [ContextMenu("Play")]
        public override void Play()
        {
            if (ActiveChart == null)
            {
                Debug.LogError("[ChartPlayer] 재생할 채보가 없습니다. GameSession.SelectedChart 또는 debugChart를 설정하세요.", this);
                return;
            }
            if (audioSource == null)
            {
                Debug.LogError("[ChartPlayer] AudioSource가 연결되지 않았습니다.", this);
                return;
            }
            if (patternHandler == null)
            {
                Debug.LogError("[ChartPlayer] PatternHandler가 연결되지 않았습니다.", this);
                return;
            }
            if (ActiveChart.entries == null || ActiveChart.entries.Length == 0)
            {
                Debug.LogError($"[ChartPlayer] 채보 '{ActiveChart.name}'에 엔트리가 없습니다. 스테이지가 시작과 동시에 끝납니다.", this);
                return;
            }

            if (playCoroutine != null)
                StopCoroutine(playCoroutine);

            playCoroutine = StartCoroutine(PlayRoutine());
        }

        [ContextMenu("Stop")]
        public override void Stop()
        {
            if (playCoroutine != null)
            {
                StopCoroutine(playCoroutine);
                playCoroutine = null;
            }

            StopAudio();
            ResetProgress();

            fadeFactor = 1f;
            ApplyMusicVolume();

            if (patternHandler != null)
                patternHandler.ClearAllPatterns();
        }

        /// <summary>예약 시점이 오디오 버퍼보다 가까우면 늦게 시작한다 — 그만큼 뒤에 건다.</summary>
        private const double IntroScheduleLead = 0.1;

        /// <summary>도입부 소스를 지연 생성한다(§10 — 플레이 중 리컴파일에도 스스로 복구된다).</summary>
        private void EnsureIntroSource()
        {
            if (introSource != null) return;

            introSource = audioSource.gameObject.AddComponent<AudioSource>();
            introSource.playOnAwake = false;
            introSource.loop = false;
            introSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            introSource.spatialBlend = audioSource.spatialBlend;
            introSource.priority = audioSource.priority;
            introSource.pitch = audioSource.pitch;
        }

        /// <summary>두 소스를 멈춘다(예약 취소 포함).</summary>
        private void StopAudio()
        {
            audioSource.Stop();
            if (introSource != null) introSource.Stop();
        }

        /// <summary>볼륨의 주인은 베이스다 — 도입부 소스는 그 값을 복사만 한다(페이드 포함).</summary>
        protected override void ApplyMusicVolume()
        {
            base.ApplyMusicVolume();
            if (introSource != null && audioSource != null) introSource.volume = audioSource.volume;
        }

        /// <summary>
        /// 곡 일시정지(<c>PauseDirector</c>가 부른다). <b>⚠ 도입부 중이면 반복부 예약을 취소한다</b> —
        /// <c>timeScale = 0</c>은 DSP 시계를 안 멈추므로 예약이 살아 있으면 정지 중에 반복부가 시작된다.
        /// </summary>
        public void PauseSong()
        {
            if (hasIntro && songStarted && !pausedInIntro && AudioSettings.dspTime < bodyStartDsp)
            {
                pausedIntroSample = introSource.timeSamples;
                introSource.Pause();
                audioSource.Stop();
                pausedInIntro = true;
                return;
            }

            audioSource.Pause();
        }

        /// <summary>
        /// 재개. 도입부 중이었으면 도입부는 즉시 이어 틀고 반복부만 남은 샘플로 다시 예약한다.
        /// <b>⚠ 도입부를 <c>PlayScheduled(지금 + 리드)</c>로 다시 걸면 안 된다</b> — 게임 시계(<c>Time.time</c>)는
        /// 재개 즉시 흐르므로 이미 큐에 오른 패턴이 리드만큼 음악보다 이르게 판정된다(QA BUG-1).
        /// </summary>
        public void ResumeSong()
        {
            if (!pausedInIntro)
            {
                audioSource.UnPause();
                return;
            }

            pausedInIntro = false;
            var intro = introSource.clip;
            // ponytail: UnPause의 출력 지연(오디오 버퍼 한 칸)만큼 이음매가 어긋날 수 있다 — 도입부 중 일시정지에서만, 반복부 UnPause와 같은 크기.
            bodyStartDsp = AudioSettings.dspTime + (intro.samples - pausedIntroSample) / (double)intro.frequency;
            introSource.UnPause();
            audioSource.PlayScheduled(bodyStartDsp);
        }

        private void ResetProgress()
        {
            ordered = null;
            pending = null;
            inAir.Clear();

            songStarted = false;
            cancelRequested = false;
            loops = 0;
            prevAudioTime = 0f;
            songTime = 0f;
            chartOffset = 0f;
            finishAt = float.NaN;

            hasIntro = false;
            introLength = 0f;
            pausedInIntro = false;
        }

        private IEnumerator PlayRoutine()
        {
            ResetProgress();

            // 모드가 종료 조건·재시도·루프 셋을 같이 정한다. 씬의 loop 직렬화 값에 기대면
            // Linear + loop = true인 씬에서 스테이지가 영영 안 끝난다.
            activeMode = GameSession.Instance != null && GameSession.Instance.StageModeOverride.HasValue
                ? GameSession.Instance.StageModeOverride.Value
                : stageMode;
            audioSource.loop = activeMode == StageMode.Loop;

            // 처치 엔트리를 끝내고 남은 체력을 들고 갈지(잔여 삽입)는 모드가 정한다 — Linear는 뒤로 밀 시간이 없다.
            enemyDirector?.SetCarryResidual(activeMode == StageMode.Loop);

            BuildCursors();
            songEndRaised = false;

            // 합 클립의 박 → 배속 환산 템포와 밀림 짝 기록(범위 = 곡 하나)을 여기서 연다.
            patternHandler.BeginSong(Bpm);
            clipLength = ActiveChart.song != null ? ActiveChart.song.length : 0f;

            // 카운트다운이 곧 프리웜 창이다 — 곡 도중에는 Instantiate가 한 번도 일어나면 안 된다
            // (스키닝 메쉬 생성 한 프레임이 히치가 되고, 그게 곧 판정 손실이다).
            // 절단 세트는 EnemyDefinition이 소유하므로 rosterPool을 훑는 것만으로 프리웜이 끝난다.
            //
            // ⚠ 총원은 채보가 정한다(docs/CombatLegibility) — 엔트리별 처치 수(패턴의 교전 인원)의 합이라
            //   마지막 엔트리에서 마지막 적이 죽고 잔여가 0이 된다. 여기가 채보를 아는 유일한 자리다.
            //   동시 인원은 씬이 정하고(EnemyDirector.maxAliveEnemies) 나머지는 처치마다 보충된다.
            //
            // ⚠ 둘째 인자는 "한 패턴이 최대 몇을 상대하는가"다. 그 수의 소유자는 Pattern이고
            //   디렉터는 받기만 한다 — 두 곳이 정의하면 어긋난 조합이 조용히 만들어진다.
            // ⚠ deferEntrance: 카운트다운에는 <b>교전에 필요한 최소</b>만 세우고 나머지는 곡 시작 후 순차로 낸다.
            //   이 3초는 카메라 인트로가 도는 구간이라(§7-2) 여기서 전부 나오면 등장을 아무도 못 본다.
            //   ⚠ 프리웜은 그대로 여기서 끝난다 — 미루는 것은 스폰뿐이라 곡 도중 Instantiate는 안 난다(§5).
            // ⚠ 정예(docs/KeySlashCombat Step 4-1)는 일반 총원과 따로 센다 — 정예 사슬의 처치는 정예가 받는다.
            enemyDirector?.PrepareStage(CountKills(ActiveChart, elite: false), MaxEngagedOf(ActiveChart), deferEntrance: true,
                                        eliteCount: CountKills(ActiveChart, elite: true));

            if (countdownDuration > 0f)
            {
                OnCountdownStarted?.Invoke(countdownDuration);
                yield return new WaitForSeconds(countdownDuration);
            }

            audioSource.clip = ActiveChart.song;
            fadeFactor = 1f;
            hasIntro = ActiveChart.intro != null;

            if (hasIntro)
            {
                // 도입부 → 반복부를 DSP 시계로 샘플 단위에 이어 붙인다 — 프레임에서 clip을 갈아 끼우면 틈이 들린다.
                // ⚠ 시각은 clip.length(float)가 아니라 샘플 수로 계산한다.
                var intro = ActiveChart.intro;
                EnsureIntroSource();
                introSource.clip = intro;
                introLength = intro.samples / (float)intro.frequency;
                ApplyMusicVolume();

                double start = AudioSettings.dspTime + IntroScheduleLead;
                bodyStartDsp = start + intro.samples / (double)intro.frequency;
                introSource.timeSamples = 0;
                introSource.PlayScheduled(start);
                audioSource.PlayScheduled(bodyStartDsp);
            }
            else
            {
                ApplyMusicVolume();
                audioSource.Play();
            }

            // ⚠ deferEntrance와 짝이다 — 안 열면 위에서 세운 최소 인원만 서 있다.
            enemyDirector?.BeginStageEntrance();

            prevAudioTime = 0f;
            songStarted = true;
            playCoroutine = null;
        }

        /// <summary>
        /// 엔트리를 정렬하고 사슬마다 <b>체력</b>을 한 번 찍는다. 사슬은 <c>killOnSuccess == false</c>가
        /// 이어지다 <c>true</c>인 엔트리에서 끝나는 구간이고(§11-5), 체력은 그 안 <c>Attacker.Player</c> 엔트리의
        /// 노트 수 합이다(연타 = 목표 타수). 사슬 첫머리 엔트리에만 찍는다 — <c>EnemyDirector</c>가 그 엔트리를
        /// 배정할 때 체력을 통째로 잡는다(docs/EnemyHealth D-1).
        /// </summary>
        private void BuildCursors()
        {
            var sorted = ActiveChart.entries
                .Where(e => e != null && e.spawnTimes != null && e.spawnTimes.Length > 0)
                .OrderBy(e => e.spawnTimes[0])
                .ToList();

            ordered = new List<EntryCursor>(sorted.Count);
            int head = 0;
            int health = 0;

            // 체력 단위는 대미지다 — 정타 한 타가 MatchDamage라, 전부 정타면 사슬 끝에서 정확히 0이 된다(docs/KeySlashCombat).
            int damage = enemyDirector != null ? enemyDirector.MatchDamage : 1;

            for (int i = 0; i < sorted.Count; i++)
            {
                var entry = sorted[i];
                ordered.Add(new EntryCursor { entry = entry, index = i });

                if (entry.enemyCue == null) entry.enemyCue = new EnemySpace.EnemyCue();
                entry.enemyCue.chainHealth = 0;
                entry.enemyCue.isResidual = false;
                entry.enemyCue.eliteChain = false;
                entry.enemyCue.finisher = false;

                health += NotesOf(entry.template);

                bool chainEnds = entry.enemyCue.killOnSuccess;
                if (!chainEnds) continue;

                sorted[head].enemyCue.chainHealth = health * damage;

                // 정예는 처치 엔트리가 정하고 사슬 전체가 그 적과 싸운다.
                bool elite = entry.enemyCue.elite;
                for (int c = head; c <= i; c++) sorted[c].enemyCue.eliteChain = elite;

                // 특별 처치 후보 — 공격(연타 아님) 처치 엔트리이면서 다수 교전이거나 정예 사슬(Step 4).
                var t = entry.template;
                entry.enemyCue.finisher = t != null && t.Attacker == EnemySpace.Attacker.Player && !t.IsMash
                                          && (t.EngagedCount > 1 || elite);

                head = i + 1;
                health = 0;
            }

            // 처치로 끝나지 않은 꼬리 사슬(저장 검사가 막지만 디버그 채보는 있을 수 있다)
            if (head < sorted.Count) sorted[head].enemyCue.chainHealth = health * damage;

            pending = new List<EntryCursor>(ordered);
        }

        /// <summary>체력에 들어가는 노트 수. 방어(<c>Attacker.Enemy</c>)는 0 — 더하지도 빼지도 않는다.</summary>
        private static int NotesOf(Pattern template)
        {
            if (template == null || template.Attacker != EnemySpace.Attacker.Player) return 0;
            return template.IsMash ? template.MashTargetHits : template.AllData.Count;
        }

        private void Update()
        {
            // 튜토리얼 가드 — Play()를 안 부르면 pending이 null이고 여기서 끝난다.
            // 드릴(PatternDrillStep)이 자체 재시도를 도는 동안 이 시스템은 아무것도 하지 않는다.
            if (pending == null) return;

            // ⚠ 취소는 완료 이벤트 디스패치 안에서 부를 수 없다 — 구독 순서가 보장되지 않아
            //   실패 패턴의 토큰을 아직 꺼내지 못한 구독자가 있으면 엉뚱한 예약이 버려진다.
            if (cancelRequested)
            {
                cancelRequested = false;
                patternHandler.CancelQueuedPatterns();
            }

            TickSongClock();
            TickDispatch();
            TickFinish();
        }

        /// <summary>
        /// 오디오 루프를 넘어 단조 증가하는 <see cref="songTime"/>을 민다.
        ///
        /// <para><b>⚠ 되감김 감지는 <c>audioSource.time</c>이 줄어드는 것 하나다.</b> 루프 한 바퀴를
        /// 통째로 건너뛰는 프레임은 실무상 없다(가장 짧은 루프도 수 초).</para>
        ///
        /// <para><b>폴백</b>: 어떤 이유로든 오디오가 멈추면 <c>Time.deltaTime</c>으로 이어 간다
        /// (커스텀 모드의 루프 꺼짐·오디오 로드 실패). <b>⚠ <c>unscaledDeltaTime</c>이 아니다</b> —
        /// 스폰은 판정(<c>Time.time</c>)과 짝이 맞아야 하고, 그 덕에 일시정지(<c>timeScale = 0</c>)에서
        /// 채보 시계도 같이 언다.</para>
        /// </summary>
        private void TickSongClock()
        {
            if (!songStarted) return;

            // 도입부 구간 — 반복부가 시작하기 전까지는 도입부 재생 위치가 시계다. 상한을 두어
            // 도입부가 끝났는데 반복부가 아직 0인 프레임에서 시계가 뒤로 가지 않게 한다.
            // ⚠ 되감김 감지는 반복부에만 건다 — 16 → 0 전환을 루프로 세면 한 바퀴가 더해진다.
            if (hasIntro && (pausedInIntro || AudioSettings.dspTime < bodyStartDsp))
            {
                if (introSource.isPlaying)
                    songTime = Mathf.Min(introSource.timeSamples / (float)introSource.clip.frequency, introLength);
                return;
            }

            if (audioSource.isPlaying && clipLength > 0f)
            {
                float t = audioSource.time;
                if (t < prevAudioTime) loops++;

                prevAudioTime = t;
                songTime = introLength + loops * clipLength + t;
                return;
            }

            songTime += Time.deltaTime;
        }

        private void TickDispatch()
        {
            if (!songStarted || pending.Count == 0) return;

            var next = pending[0];
            if (ChartTime < next.entry.spawnTimes[0]) return;

            Dispatch(next);
        }

        private void Dispatch(EntryCursor cursor)
        {
            var entry = cursor.entry;
            float baseTime = entry.spawnTimes[0];
            var relativeInputTimes = entry.onsetTimes.Select(t => t - baseTime).ToArray();
            var relativeSpawnTimes = entry.spawnTimes.Select(t => t - baseTime).ToArray();

            // cue를 SetPattern '직전에' 옆으로 밀어 넣는다 — 판정 계층(PatternHandler)은 적을 몰라야 하므로
            // 페이로드에 싣지 않는다. 디렉터는 OnPatternQueued에서 같은 FIFO 순서로 꺼낸다.
            // ⚠ 되돌린 사슬은 엔트리마다 여기를 다시 지나므로 cue도 전부 다시 들어간다. 한 엔트리라도
            //   빠뜨리면 재시도본이 다음 엔트리의 cue를 먹고 전 채보가 한 칸씩 영구히 밀린다(§11-1의 부류).
            enemyDirector?.EnqueueCue(entry.enemyCue);
            patternHandler.SetPattern(entry.template, relativeInputTimes, relativeSpawnTimes,
                null, entry.enemyCue != null && !entry.enemyCue.killOnSuccess,
                cursor.experienced || (entry.enemyCue != null && entry.enemyCue.isResidual),
                entry.enemyCue != null && entry.enemyCue.finisher);

            pending.RemoveAt(0);
            inAir.Add(cursor);
        }

        // ── 진행 판단 ────────────────────────────────────────────────────────

        /// <summary>
        /// 패턴 하나가 끝났다. 엔트리는 한 번 나오면 소비된다 — 처치 엔트리를 끝냈는데 체력이 남았으면
        /// 잔여 패턴을 끼워 넣는다(Loop만).
        ///
        /// <para><b>완료 순서가 곧 투입 순서다</b>(취소도 FIFO로 발행된다) — 그래서 <see cref="inAir"/>의
        /// 맨 앞이 언제나 이 완료의 주인이다.</para>
        ///
        /// <para><b>체력은 완료 이전(노드 판정)에 확정돼 있다</b> — <c>EnemyDirector</c>와 같은 이벤트를 구독해도
        /// 구독 순서와 무관하게 같은 값을 읽는다(docs/EnemyHealth Research §4).</para>
        /// </summary>
        private void HandlePatternComplete(PatternCompletionInfo info)
        {
            if (pending == null || inAir.Count == 0) return;

            var done = inAir[0];
            inAir.RemoveAt(0);

            // 취소 — 우리가 방금 요청한 회수다. 입력 기회가 없었으므로 대기 목록으로 되돌린다.
            if (info.Cancelled)
            {
                Requeue(done);
                return;
            }

            if (activeMode != StageMode.Loop || enemyDirector == null) return;

            var cue = done.entry.enemyCue;
            var template = done.entry.template;
            if (cue == null || !cue.killOnSuccess || template == null || template.Attacker != EnemySpace.Attacker.Player) return;

            // 남은 체력(대미지 단위)을 노트 수로 바꾼다 — 끼운 노트도 편성대로(정타) 치면 정확히 갚아진다(D3).
            int owed = enemyDirector.OwedHits;
            if (owed > 0) InsertResidual(done, Mathf.CeilToInt(owed / (float)enemyDirector.MatchDamage));
        }

        /// <summary>
        /// 남은 체력만큼의 노트를 가진 패턴을 <b>지금 자리에</b> 끼워 넣는다(docs/EnemyHealth D-2).
        ///
        /// <list type="number">
        /// <item>크기 나누기 — <see cref="EnemySpace.ResidualSplit"/>(잔여 1은 2로 올림, 마지막 조각이 1이 되지 않게)</item>
        /// <item>템플릿 — 그 채보에 쓰인 템플릿 중 공격 · 연타 아님 · 상호 공격 아님 · 교전 인원이 같음 · 노드 수가 맞음에서 무작위</item>
        /// <item>시계 밀기 — 묶음 길이를 박 격자로 올림해 <see cref="chartOffset"/>에 더한다(뒤따르는 엔트리의 간격 보존)</item>
        /// <item>큐 회수 — 이미 큐에 오른 다음 엔트리는 다음 <c>Update</c>에서 취소돼 뒤로 되돌아간다</item>
        /// </list>
        ///
        /// <para>끼운 엔트리는 처음부터 '겪은 것'으로 표시돼 채점·마무리 실루엣 카운트에서 빠진다(재시도본과 같은 대우).
        /// 묶음이 여럿이면 하나의 사슬이 된다 — 마지막 조각만 <c>killOnSuccess</c>다.</para>
        /// </summary>
        private void InsertResidual(EntryCursor done, int owed)
        {
            var killTemplate = done.entry.template;
            var bySize = ResidualCandidates(killTemplate.EngagedCount);

            // 같은 교전 인원의 후보가 하나도 없으면(다수 교전 템플릿이 상호 공격뿐인 채보 등) 방금 친 처치 템플릿으로 갚는다 —
            // 특별 처치를 실패할 때마다 이 경로를 타므로 후보 0이 흔하다(QA BUG-2). 노트가 남아도 체력은 0에서 멈춘다.
            if (bySize.Count == 0 && !killTemplate.IsMash && killTemplate.AllData.Count >= Pattern.MinNodeCount)
                bySize[killTemplate.AllData.Count] = new List<Pattern> { killTemplate };

            var parts = EnemySpace.ResidualSplit.Split(owed, bySize.Keys);

            if (parts.Count == 0)
            {
                WarnResidualOnce($"[ChartPlayer] 잔여 노트 {owed}개를 갚을 패턴이 없습니다(공격·비연타·교전 {killTemplate.EngagedCount}명). " +
                                 "남은 체력을 접습니다.");

                // ⚠ 접지 않으면 이월 상태가 영영 안 풀려 다음 사슬의 체력이 잡히지 않는다(남은 체력이 다음 사슬을 대신한다).
                enemyDirector.DropCarriedHealth();
                return;
            }

            float beat = BeatInterval;
            if (beat <= 0f)
            {
                WarnMissingBpm();
                beat = 0.5f;
            }

            float exposure = done.entry.exposureDurations != null && done.entry.exposureDurations.Length > 0
                ? done.entry.exposureDurations[0]
                : 0.5f;

            // 첫 링이 지금보다 이르게 뜰 수 없다 — 대기가 노출보다 짧으면 노출로 늘린다.
            float wait = retryGapBeats * beat;
            if (wait < exposure)
            {
                WarnResidualOnce($"[ChartPlayer] 잔여 대기({wait:0.00}s)가 노출({exposure:0.00}s)보다 짧아 노출로 늘립니다.");
                wait = exposure;
            }

            float gap = Mathf.Max(residualNodeGapBeats, 0.25f) * beat;
            float between = Mathf.Max(gap, beat) * 2f;     // 조각 사이
            float trailing = Mathf.Max(beat, 0.5f);        // 마지막 조각 ~ 다음 엔트리

            float span = 0f;
            for (int i = 0; i < parts.Count; i++)
                span += (parts[i] - 1) * gap + (i > 0 ? between + beat : 0f); // 조각마다 격자 올림 여유 한 박

            // 묶음 길이 L — 격자 올림이 드리프트를 박의 정수배로 묶는다.
            float length = CeilToGrid(wait + span + beat + trailing);
            chartOffset += length;

            // 밀린 뒤의 채보 시계에서 묶음이 시작한다. 온셋은 박 격자 위에 앉힌다.
            float onset = CeilToBeatGrid(ChartTime + wait);
            var names = new List<string>();

            for (int i = 0; i < parts.Count; i++)
            {
                var templates = bySize[parts[i]];
                var template = templates[Random.Range(0, templates.Count)];
                names.Add($"{template.name}({parts[i]})");

                var entry = new SongChartEntry
                {
                    template = template,
                    onsetTimes = new float[parts[i]],
                    spawnTimes = new float[parts[i]],
                    exposureDurations = new float[parts[i]],
                    enemyCue = new EnemySpace.EnemyCue { killOnSuccess = i == parts.Count - 1, isResidual = true }
                };

                for (int n = 0; n < parts[i]; n++)
                {
                    entry.onsetTimes[n] = onset + n * gap;
                    entry.exposureDurations[n] = exposure;
                    entry.spawnTimes[n] = entry.onsetTimes[n] - exposure;
                }

                pending.Add(new EntryCursor { entry = entry, index = done.index, experienced = true });
                onset = CeilToBeatGrid(entry.onsetTimes[parts[i] - 1] + between);
            }

            SortPending();

            // 큐에 이미 올라간 다음 엔트리(언제나 최대 1개)는 다음 Update에서 회수한다 — 디스패치 안에서 부를 수 없다.
            cancelRequested = true;

            Debug.Log($"[ChartPlayer] 잔여 노트 {owed}개 → {string.Join(" + ", names)} 삽입 (시계 +{length:0.00}s)", this);
        }

        /// <summary>노드 수 → 끼울 수 있는 템플릿들. 그 채보에 실제로 쓰인 템플릿에서만 고른다(곡과 어울림·프리웜 보장).</summary>
        private Dictionary<int, List<Pattern>> ResidualCandidates(int engaged)
        {
            var bySize = new Dictionary<int, List<Pattern>>();

            foreach (var cursor in ordered)
            {
                var t = cursor.entry.template;
                if (t == null || t.Attacker != EnemySpace.Attacker.Player || t.IsMash || t.CountersOnFail) continue;
                if (t.EngagedCount != engaged || t.AllData.Count < Pattern.MinNodeCount) continue;

                if (!bySize.TryGetValue(t.AllData.Count, out var list)) bySize[t.AllData.Count] = list = new List<Pattern>();
                if (!list.Contains(t)) list.Add(t);
            }

            return bySize;
        }

        private void WarnResidualOnce(string message)
        {
            if (residualWarned) return;
            residualWarned = true;
            Debug.LogWarning(message, this);
        }

        /// <summary>채보 시각을 다음 박 격자로 올린다(<c>SongChart.beatOffset</c> 기준).</summary>
        private float CeilToBeatGrid(float chartTime)
        {
            float beat = BeatInterval;
            if (beat <= 0f) return chartTime;

            float origin = ActiveChart != null ? ActiveChart.beatOffset : 0f;
            return origin + Mathf.Ceil((chartTime - origin) / beat - 1e-4f) * beat;
        }

        /// <summary>취소된 엔트리를 대기 목록으로 되돌린다. 이미 들어 있으면(같은 사슬) 아무 일도 안 한다.</summary>
        private void Requeue(EntryCursor cursor)
        {
            if (pending.Contains(cursor)) return;

            pending.Add(cursor);
            SortPending();
        }

        /// <summary>
        /// <see cref="pending"/>은 언제나 (스폰 시각, 인덱스) 오름차순이다. 끼운 잔여 패턴은 의미 있는 인덱스가 없어
        /// 스폰 시각이 1차 키다 — 취소돼 되돌아간 엔트리도 이 정렬 한 번으로 제자리에 간다.
        /// </summary>
        private void SortPending() => pending.Sort((a, b) =>
        {
            int bySpawn = a.entry.spawnTimes[0].CompareTo(b.entry.spawnTimes[0]);
            return bySpawn != 0 ? bySpawn : a.index.CompareTo(b.index);
        });

        private float BeatInterval => Bpm > 0f ? 60f / Bpm : 0f;

        private int BeatsPerBar
        {
            get
            {
                int fromChart = ActiveChart != null ? ActiveChart.beatsPerBar : 0;
                return Mathf.Max(fromChart > 0 ? fromChart : fallbackBeatsPerBar, 1);
            }
        }

        /// <summary>미는 양을 격자 단위(박 또는 마디)로 <b>올림</b>한다. 이 올림이 드리프트를 박의 정수배로 묶는다.</summary>
        private float CeilToGrid(float seconds)
        {
            float value = Mathf.Max(seconds, 0f);
            float beat = BeatInterval;

            if (beat <= 0f)
            {
                WarnMissingBpm();
                return value;
            }

            float unit = rewindToBar ? beat * BeatsPerBar : beat;
            return Mathf.Ceil(value / unit) * unit;
        }

        private void WarnMissingBpm()
        {
            if (bpmWarned) return;
            bpmWarned = true;

            Debug.LogWarning("[ChartPlayer] 채보의 BPM이 0 이하입니다. 잔여 패턴을 박 격자에 맞출 수 없어 " +
                             "패턴이 음악에서 조금씩 밀립니다(한 박을 0.5초로 읽습니다).", this);
        }

        // ── 종료 ─────────────────────────────────────────────────────────────

        /// <summary>
        /// 끝났는지 보고, 끝났으면 여운만큼 기다린 뒤 곡을 줄이고 종료를 알린다.
        ///
        /// <para><b>⚠ <see cref="Stop"/>을 재사용하지 않는다</b> — 그쪽은 <c>ClearAllPatterns</c>를 부르고
        /// 그것이 마무리 실루엣을 죽인다(<c>OnAllPatternsCleared</c>). 여기서는 <b>오디오만</b> 멈춘다.</para>
        /// </summary>
        private void TickFinish()
        {
            // ⚠ 곡이 시작되기 전에는 묻지 않는다. spawnTimes가 전부 비어 걸러진 채보에서는
            //    pending이 처음부터 0이라, 카운트다운이 도는 중에 종료가 나가 버린다.
            if (songEndRaised || !songStarted) return;

            bool cleared = activeMode == StageMode.Loop
                ? pending.Count == 0 && inAir.Count == 0 && !patternHandler.HasActivePatterns
                : pending.Count == 0 && !audioSource.isPlaying;

            if (!cleared)
            {
                finishAt = float.NaN;
                return;
            }

            if (float.IsNaN(finishAt))
            {
                finishAt = Time.time + outroHold;
                return;
            }

            if (Time.time < finishAt) return;

            // ⚠ 실루엣은 holdDuration이 더 길 수 있어 따로 기다린다. outroHold에 합치면
            //   실루엣이 없는 실패 경로가 이유 없이 길어진다.
            if (finale != null && finale.IsBusy) return;

            songEndRaised = true;
            StartCoroutine(FinishRoutine());
        }

        /// <summary>
        /// 이 채보가 <b>죽이는 적의 총수</b>. <c>EnemyDirector.PrepareStage</c>가 그만큼을 평생 태운다.
        ///
        /// <para><b>⚠ 엔트리 수가 아니라 합이다</b> — 처치 엔트리 하나가 그 패턴의 교전 인원만큼 죽인다.</para>
        /// </summary>
        private static int CountKills(SongChart chart, bool elite)
        {
            if (chart == null || chart.entries == null) return 0;

            int total = 0;
            foreach (var entry in chart.entries)
            {
                if (entry == null || entry.enemyCue == null || !entry.enemyCue.killOnSuccess) continue;

                // 처치는 전원 또는 아무도다(killOnSuccess가 bool로 남은 이유) — 그래서 한 항이면 충분하다.
                int engaged = entry.template != null ? entry.template.EngagedCount : 1;

                // 정예 사슬은 정예 한 명 + 나머지 교전 인원은 일반 적이다.
                if (entry.enemyCue.elite) total += elite ? 1 : engaged - 1;
                else if (!elite) total += engaged;
            }

            return total;
        }

        /// <summary>
        /// 이 채보에서 <b>한 패턴이 최대 몇을 상대하는가</b>. <c>EnemyDirector</c>가 동시 인원 상한의
        /// <b>하한</b>을 잡는 데만 쓴다 — 그 값이 교전 인원보다 작으면 대기 링이 구조적으로 얇아진다
        /// (docs/CombatLegibility).
        ///
        /// <para><b>정의하는 것이 아니라 세는 것이다</b> — 인원의 소유자는 <c>Pattern</c>이다.</para>
        /// </summary>
        private static int MaxEngagedOf(SongChart chart)
        {
            if (chart == null || chart.entries == null) return 1;

            int max = 1;
            foreach (var entry in chart.entries)
            {
                if (entry.template == null) continue;
                max = Mathf.Max(max, entry.template.EngagedCount);
            }

            return max;
        }

        private IEnumerator FinishRoutine()
        {
            // ⚠ 루프곡에서는 Stop()이 선택이 아니다 — loop = true면 곡이 스스로 끝나지 않으므로
            //   이 경로가 유일한 정지 지점이다.
            // ⚠ 잔여 적을 여기서 지운다 — 무대는 마지막 처치로 비는 것이 정상이고(적 수 = 처치 수),
            //   남는 것은 StageMode.Linear에서 처치 패턴을 실패했을 때뿐이다. 실루엣(§14)은 위에서
            //   이미 기다렸으므로 "검게 물든 적이 먼저 사라진다"는 함정에 걸리지 않고,
            //   페이드 <b>앞</b>이라 소멸이 화면에 보인다(예전에는 페이드가 끝난 뒤라 그냥 사라졌다).
            enemyDirector?.DissolveAll();

            if (outroFade > 0f && audioSource.isPlaying)
            {
                for (float t = 0f; t < outroFade; t += Time.deltaTime)
                {
                    fadeFactor = 1f - t / outroFade;
                    ApplyMusicVolume();
                    yield return null;
                }
            }

            StopAudio();
            fadeFactor = 1f;
            ApplyMusicVolume();
            songStarted = false;

            OnSongEnded?.Invoke();
        }
    }
}
