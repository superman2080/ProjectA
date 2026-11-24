using System;
using System.Collections.Generic;
using System.Linq;
using PatternSpace;
using UnityEditor;
using UnityEngine;

namespace ChartGen
{
    /// <summary>음원을 분석해 채보(SongChart)를 굽거나, 기존 SongChart를 불러와 그룹별로 편집/저장하는 에디터 툴.</summary>
    /// <summary>
    /// <b>두 모드를 한 창에 담는다</b>(<see cref="ChartAuthoring"/>). 중간 표현(<c>ChartEntryDraft</c>)과
    /// 저장 경로(<c>Save</c>)를 공유하고, 두 모드는 <b>그것을 채우는 방법</b>만 다르다 —
    /// 창을 둘로 나누면 저장 검증이 복제되고 그중 하나만 고쳐지는 날이 온다.
    ///
    /// <para>Loop 모드의 저작 화면은 <c>PatternChartWindow.Loop.cs</c>에 있다.</para>
    /// </summary>
    public partial class PatternChartWindow : StudioPanel
    {
        private class ChartEntryDraft
        {
            /// <summary>null이면 이 그룹에 배정된 템플릿이 없다는 뜻(가정 9 — 시각적으로 강조 표시).</summary>
            public Pattern template;
            public float[] onsetTimes;
            public float[] exposureDurations;
            public float[] spawnTimes;

            /// <summary>전투 지시. 재분석해도 <b>엔트리 인덱스 기준으로 보존</b>된다 — 온셋만 갈아치우려다 저작이 날아가면 안 된다.</summary>
            public EnemySpace.EnemyCue enemyCue = new EnemySpace.EnemyCue();

            /// <summary>
            /// Loop 모드의 <b>진실의 원천</b> — 노드별 격자 스텝 인덱스. <c>onsetTimes</c>는 여기서 파생된다.
            ///
            /// <para><b>⚠ 이게 없으면 BPM을 고치는 순간 배치가 격자 밖으로 밀린다.</b> 초를 원천으로 두면
            /// 템포를 바꿀 때 온셋이 그대로 남아 격자와 어긋난다.</para>
            ///
            /// <para><b>Linear 드래프트에서는 null이고, 그 null 여부가 곧 "이 드래프트가 어느 모드
            /// 것인가"다</b> — 별도 플래그를 두지 않는다.</para>
            /// </summary>
            public int[] onsetSteps;

            /// <summary>
            /// 분석이 만든 악구 번호(docs/ChartDensity D14). <b>툴 전용이고 저장하지 않는다.</b>
            /// '아래와 합치기'가 "쉬는 구간을 가로지른다"를 악구가 다를 때만 경고하게 한다. −1 = 모름(불러온 채보 등) → 시간 임계로 폴백.
            /// </summary>
            public int phrase = -1;
        }

        /// <summary>cue는 참조 타입이라 그대로 넘기면 에셋과 드래프트가 같은 인스턴스를 공유한다. 반드시 복사한다.</summary>
        private static EnemySpace.EnemyCue CloneCue(EnemySpace.EnemyCue source)
        {
            if (source == null) return new EnemySpace.EnemyCue();

            return new EnemySpace.EnemyCue
            {
                killOnSuccess = source.killOnSuccess,
                projectile = source.projectile,
                elite = source.elite
            };
        }

        private AudioClip clip;

        /// <summary>앞에 한 번만 나오는 도입부(<c>SongChart.intro</c>, docs/IntroLoopSong). Loop 모드만 지원한다.</summary>
        private AudioClip introClip;
        private float rmsThreshold = 0.05f;
        private int windowSize = 1024;
        private float defaultExposureDuration = 0.5f;

        private float bpm = 120f;
        private float beatOffset = 0f;
        private int level = 1;
        /// <summary>Lv1의 목표 밀도(초당 노트 수). 레벨 사이는 선형 보간이다(docs/ChartDensity).</summary>
        private float minNps = 0.8f;

        /// <summary>Lv30의 목표 밀도(초당 노트 수).</summary>
        private float maxNps = 5.0f;

        /// <summary>솎기 구간 길이(마디). 이 구간마다 같은 비율로 솎아 조용한 구간이 통째로 사라지지 않게 한다.</summary>
        private int thinSegmentBars = 2;

        /// <summary>마지막 분석의 후보 수 / 목표 수. 분석 전에는 -1(미리보기 숨김).</summary>
        private int lastCandidateCount = -1, lastTargetCount = -1;

        private int tier1Max = 10;
        private int tier2Max = 20;
        /// <summary>그룹 기준(박). 칸이 아니라 박으로 재야 해상도가 바뀌어도 같은 음악에 같은 기준이 걸린다(docs/ChartDensity D8).</summary>
        private int maxGroupGapBeats = 1;

        private SongChart existingChart;

        private readonly List<ChartEntryDraft> drafts = new List<ChartEntryDraft>();
        private Vector2 scroll;

        /// <summary>창 전체 스크롤. 안쪽 목록 스크롤(<see cref="scroll"/>)과 별개다.</summary>
        private Vector2 windowScroll;

        /// <summary>이 곡이 쓸 패턴. 비우면 템플릿 폴더 전체를 쓴다. 저장 시 SongChart에 함께 기록된다.</summary>
        private readonly List<Pattern> patternPool = new List<Pattern>();
        private bool poolFoldout = true;

        /// <summary>일괄 처치 간격. 링 소모 속도를 정하는 값이라 눈에 보이게 둔다.</summary>
        private int killInterval = 4;

        /// <summary>패턴 단위 일괄 처치의 대상 템플릿.</summary>
        private Pattern killPattern;

        /// <summary>사슬 길이(한 적에게 이어 치는 패턴 수). 마지막 타가 마무리다.</summary>
        private int chainLength = 3;

        /// <summary>엔트리별 쪼개기 지점(앞 조각의 노드 수). 행마다 다른 값을 만지므로 인덱스 키로 든다.</summary>
        private readonly Dictionary<int, int> splitCounts = new Dictionary<int, int>();

        /// <summary>엔트리별 "여기부터 N타 사슬"의 N.</summary>
        private readonly Dictionary<int, int> chainStarts = new Dictionary<int, int>();

        /// <summary>그리기가 끝난 뒤 실행할 리스트 변경. 그리는 도중 엔트리를 삽입하면 GUILayout이 터진다.</summary>
        private Action pending;

        /// <summary>파형에서 고른 엔트리. -1이면 선택 없음.</summary>
        private int selectedEntry = -1;

        /// <summary>다음 Repaint에서 목록을 선택 행으로 스크롤할 것. 행 높이가 가변이라 실제 rect를 재기 전에는 위치를 모른다.</summary>
        private bool scrollToSelection;

        /// <summary>
        /// 사슬의 체력 = 그 사슬 안 <c>Attacker.Player</c> 엔트리의 노트 수 합(연타 = 목표 타수).
        /// <b>런타임(<c>ChartPlayer.BuildCursors</c>)과 같은 정의</b>여야 한다 — 다르면 툴이 거짓말을 한다(docs/EnemyHealth).
        /// </summary>
        private int ChainHealth(int start, int length)
        {
            int health = 0;
            for (int i = start; i < start + length && i < drafts.Count; i++)
            {
                var t = drafts[i].template;
                if (t == null || t.Attacker != EnemySpace.Attacker.Player) continue;
                health += t.IsMash ? t.MashTargetHits : t.AllData.Count;
            }
            return health;
        }

        private void OnGUI()
        {
            // 창 전체 스크롤. 작은 모니터에서는 저장 버튼까지 못 내려간다.
            // 목록의 안쪽 스크롤(DrawEntryList)은 높이가 250 고정이라 중첩돼도 바깥 높이가 발산하지 않는다.
            windowScroll = EditorGUILayout.BeginScrollView(windowScroll);

            DrawModeToolbar();
            EditorGUILayout.Space();
            DrawSourceFields();
            EditorGUILayout.Space();
            DrawPatternPool();
            EditorGUILayout.Space();
            DrawGridFields();
            EditorGUILayout.Space();
            DrawActionButtons();
            EditorGUILayout.Space();

            if (IsLoopMode)
            {
                DrawLoopCanvas();
                EditorGUILayout.Space();
            }

            if (drafts.Count > 0)
            {
                DrawChartSummary();
                DrawMismatchBanner();
                if (!IsLoopMode) DrawWaveform();
                EditorGUILayout.Space();
                DrawEntryList();
                EditorGUILayout.Space();
                DrawSaveButton();
            }

            EditorGUILayout.EndScrollView();

            // 리스트 변경은 스크롤뷰를 닫은 뒤에 — 그리는 도중 컨트롤 수가 바뀌면 GUILayout이 터진다.
            FlushPending();
        }

        private void DrawSourceFields()
        {
            EditorGUILayout.LabelField("음원 / 대상 SongChart", EditorStyles.boldLabel);
            clip = (AudioClip)EditorGUILayout.ObjectField(introClip != null ? "Audio Clip (반복부)" : "Audio Clip", clip, typeof(AudioClip), false);
            introClip = (AudioClip)EditorGUILayout.ObjectField("Intro Clip (비우면 없음)", introClip, typeof(AudioClip), false);

            if (introClip != null && !IsLoopMode)
                EditorGUILayout.HelpBox("도입부는 Loop 모드만 지원합니다. Linear 분석은 반복부만 봅니다(docs/IntroLoopSong).", MessageType.Warning);

            existingChart = (SongChart)EditorGUILayout.ObjectField("기존 SongChart (불러오기용)", existingChart, typeof(SongChart), false);
        }

        /// <summary>
        /// 이 곡이 쓸 패턴을 고른다. <b>비우면 템플릿 폴더 전체</b>를 쓴다(기존 동작).
        ///
        /// <para>굽기는 노드 개수별로 템플릿을 골라 쓰므로, 여기에 <b>어떤 개수가 들어 있는지</b>가
        /// 곧 어떤 청크로 쪼갤 수 있는지를 정한다. 그래서 개수 분포를 같이 보여 준다 —
        /// 3노드만 넣어 두면 2노드 청크에 배정할 게 없어 빈 엔트리가 나온다.</para>
        /// </summary>
        private void DrawPatternPool()
        {
            bool usingFolder = patternPool.Count(p => p != null) == 0;

            poolFoldout = EditorGUILayout.Foldout(poolFoldout,
                usingFolder ? "패턴 풀 — 폴더 전체 사용 중" : $"패턴 풀 — {patternPool.Count(p => p != null)}개 지정됨", true);
            if (!poolFoldout) return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < patternPool.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                patternPool[i] = (Pattern)EditorGUILayout.ObjectField(patternPool[i], typeof(Pattern), false);
                if (GUILayout.Button("−", GUILayout.Width(24)))
                {
                    patternPool.RemoveAt(i);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ 추가")) patternPool.Add(null);
            if (GUILayout.Button("폴더에서 전부 채우기")) FillPoolFromFolder();
            using (new EditorGUI.DisabledScope(patternPool.Count == 0))
            {
                if (GUILayout.Button("비우기")) patternPool.Clear();
            }
            EditorGUILayout.EndHorizontal();

            if (usingFolder)
            {
                EditorGUILayout.HelpBox(
                    $"비어 있어 '{PatternTemplateLibrary.TemplateFolder}' 전체를 씁니다. " +
                    "곡에 맞는 패턴만 쓰려면 여기에 지정하세요.", MessageType.None);
            }
            else
            {
                // 노드 개수 분포가 곧 '쪼갤 수 있는 청크 크기'다. 비어 있는 개수가 있으면 빈 엔트리가 생긴다.
                var counts = patternPool.Where(p => p != null && p.AllData != null)
                    .GroupBy(p => p.AllData.Count).OrderBy(g => g.Key)
                    .Select(g => $"{g.Key}노드×{g.Count()}");
                EditorGUILayout.LabelField("노드 개수 분포", string.Join("  ", counts));

                // 1노트 패턴은 라이브러리가 등록하지 않는다 — 풀에 남아 있으면 아무 일도 안 하는 칸이다.
                var singles = patternPool.Where(IsSingleNote).Select(p => p.name).ToList();
                if (singles.Count > 0)
                {
                    EditorGUILayout.HelpBox(
                        $"1노트 패턴은 배정에서 제외됩니다: {string.Join(", ", singles)}. 풀에서 빼세요.",
                        MessageType.Warning);
                }
            }

            EditorGUI.indentLevel--;
        }

        private void FillPoolFromFolder()
        {
            patternPool.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Pattern", new[] { PatternTemplateLibrary.TemplateFolder }))
            {
                var p = AssetDatabase.LoadAssetAtPath<Pattern>(AssetDatabase.GUIDToAssetPath(guid));
                if (p != null) patternPool.Add(p);
            }
        }

        private void DrawGridFields()
        {
            // 분석 파라미터는 Linear 전용이다 — Loop는 온셋을 분석하지 않고 저작자가 격자에 놓는다.
            if (!IsLoopMode)
            {
                EditorGUILayout.LabelField("분석 파라미터", EditorStyles.boldLabel);
                rmsThreshold = EditorGUILayout.FloatField("RMS 임계값", rmsThreshold);
                windowSize = EditorGUILayout.IntField("윈도우 크기(샘플)", windowSize);
            }

            defaultExposureDuration = EditorGUILayout.FloatField("기본 노출시간(초)", defaultExposureDuration);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("BPM / 비트 그리드", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            bpm = EditorGUILayout.FloatField("BPM", bpm);
            beatOffset = EditorGUILayout.FloatField("Beat Offset(초)", beatOffset);
            level = EditorGUILayout.IntSlider("Level (1~30)", level, 1, 30);

            if (IsLoopMode)
            {
                beatsPerBar = Mathf.Max(1, EditorGUILayout.IntField("마디당 박 수", beatsPerBar));
                stepsPerBeat = Mathf.Max(1, EditorGUILayout.IntField("박당 스텝 수", stepsPerBeat));

                // BPM/오프셋/해상도를 고치면 스텝에서 온셋을 다시 파생시킨다 — 격자가 진실의 원천이므로
                // 배치는 그대로 남고 시각만 늘어나거나 줄어든다.
                if (EditorGUI.EndChangeCheck()) RebuildLoopTimes();

                EditorGUILayout.LabelField("스텝 간격", $"{BuildGrid().GridInterval * 1000f:F1} ms");
                return;
            }

            // ⚠ level → subdivision 매핑은 Linear 전용이다("레벨이 높으면 잘게 썬다"). 격자 저작에서는
            //   저작자가 해상도를 직접 고르고, level은 SongChart의 표시용 난이도로만 남는다.
            tier1Max = EditorGUILayout.IntField("Tier1 Max (4분음표 상한)", tier1Max);
            tier2Max = EditorGUILayout.IntField("Tier2 Max (8분음표 상한)", tier2Max);
            maxGroupGapBeats = Mathf.Max(1, EditorGUILayout.IntField("최대 그룹 갭(박)", maxGroupGapBeats));
            EditorGUI.EndChangeCheck();

            int subdivision = BeatGrid.LevelToSubdivision(level, tier1Max, tier2Max);
            EditorGUILayout.LabelField("현재 비트 분할 단위", $"1/{subdivision * 4}음표 (subdivisionsPerBeat = {subdivision})");
            int gapSteps = OnsetGrouper.GapSteps(subdivision, maxGroupGapBeats);
            EditorGUILayout.LabelField("그룹 갭 환산", $"= {gapSteps}칸 · {BuildGrid().GridInterval * gapSteps:F2}초");

            // 노트 수는 해상도가 아니라 레벨 → NPS가 정한다. 해상도는 "엇박이 후보가 될 수 있는가"만 정한다(docs/ChartDensity).
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("노트 밀도", EditorStyles.boldLabel);
            beatsPerBar = Mathf.Max(1, EditorGUILayout.IntField("마디당 박 수", beatsPerBar));
            minNps = Mathf.Max(0.1f, EditorGUILayout.FloatField("최소 NPS (Lv1)", minNps));
            maxNps = Mathf.Max(minNps, EditorGUILayout.FloatField("최대 NPS (Lv30)", maxNps));
            thinSegmentBars = Mathf.Max(1, EditorGUILayout.IntField("솎기 구간(마디)", thinSegmentBars));
            EditorGUILayout.LabelField("이 레벨 목표", $"{ChartDensity.TargetNps(level, minNps, maxNps):F2} NPS (초당 노트)");

            if (lastCandidateCount >= 0)
            {
                EditorGUILayout.LabelField("마지막 분석", $"후보 {lastCandidateCount} → 목표 {lastTargetCount}");
                if (lastCandidateCount < lastTargetCount)
                {
                    EditorGUILayout.HelpBox(
                        $"후보 {lastCandidateCount} < 목표 {lastTargetCount} — 이 곡은 이 레벨 밀도를 못 채웁니다. " +
                        "`RMS 임계값`을 낮춰 보세요(툴이 몰래 낮추지 않습니다).", MessageType.Warning);
                }
            }
        }

        private BeatGrid BuildGrid()
        {
            return new BeatGrid(bpm, beatOffset, CurrentSubdivision());
        }

        /// <summary>Loop는 저작자가 해상도를 직접 고른다. Linear는 레벨에서 파생시킨다(기존 동작).</summary>
        private int CurrentSubdivision()
        {
            int subdivision = IsLoopMode ? stepsPerBeat : BeatGrid.LevelToSubdivision(level, tier1Max, tier2Max);
            return Mathf.Max(subdivision, 1);
        }

        private void DrawActionButtons()
        {
            EditorGUILayout.BeginHorizontal();

            if (IsLoopMode)
            {
                // 격자 저작에는 분석이 없다. 캔버스를 세우고 거기에 직접 놓는다.
                if (GUILayout.Button("격자 세우기 (새로 만들기)"))
                    StartLoopAuthoring();
            }
            else
            {
                // ⚠ 격자로 저작한 채보를 분석으로 덮으면 저작이 통째로 날아간다 — 유일한 파괴 경로라 막는다.
                bool loopChart = existingChart != null && existingChart.authoredWith == ChartAuthoring.Loop;

                using (new EditorGUI.DisabledScope(clip == null || loopChart))
                {
                    if (GUILayout.Button("분석 (새로 만들기)"))
                        Analyze();
                }
            }

            using (new EditorGUI.DisabledScope(existingChart == null))
            {
                if (GUILayout.Button("불러오기"))
                    LoadExisting();
            }

            EditorGUILayout.EndHorizontal();

            if (!IsLoopMode && existingChart != null && existingChart.authoredWith == ChartAuthoring.Loop)
            {
                EditorGUILayout.HelpBox(
                    existingChart.name + " 은 격자(Loop)로 저작된 채보입니다. 분석으로 덮으면 저작이 사라집니다 — " +
                    "Loop 모드로 전환해 편집하세요.", MessageType.Warning);
            }
        }

        private void Analyze()
        {
            // 재분석은 온셋 구조만 다시 만든다 — 손으로 짠 전투 지시는 인덱스 기준으로 되살린다.
            var preservedCues = drafts.Select(d => CloneCue(d.enemyCue)).ToList();
            drafts.Clear();
            ClearIndexedState();

            int channels = clip.channels;
            int sampleCount = clip.samples;
            var raw = new float[sampleCount * channels];
            clip.GetData(raw, 0);

            var mono = new float[sampleCount];
            if (channels <= 1)
            {
                Array.Copy(raw, mono, sampleCount);
            }
            else
            {
                for (int i = 0; i < sampleCount; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++)
                        sum += raw[i * channels + c];
                    mono[i] = sum / channels;
                }
            }

            var rawOnsets = OnsetDetector.DetectWithStrength(mono, clip.frequency, windowSize, rmsThreshold);
            var grid = BuildGrid();
            int subdivision = BeatGrid.LevelToSubdivision(level, tier1Max, tier2Max);

            // 레벨이 노트 수를 직접 정한다 — 칸당 센 온셋을 남긴 뒤(후보) 목표 개수까지 세기 × 박 위치로 솎는다(docs/ChartDensity).
            var candidates = BeatGrid.SnapStrongest(rawOnsets, grid);
            float nps = ChartDensity.TargetNps(level, minNps, maxNps);
            int target = candidates.Length > 0 ? ChartDensity.TargetCount(nps, candidates[0].Time, candidates[^1].Time) : 0;
            var snapped = OnsetThinner.Thin(candidates, grid, subdivision, beatsPerBar, target, thinSegmentBars, BeatWeights.Default);

            lastCandidateCount = candidates.Length;
            lastTargetCount = target;

            // 솎은 뒤 간격으로 묶지 않는다 — 솎기 전 후보로 악구를 정하고 소속으로 모은다(docs/ChartDensity 3차).
            var phrased = OnsetPhraser.Assemble(candidates, snapped, grid, subdivision, beatsPerBar, maxGroupGapBeats,
                                                Pattern.MinNodeCount, target, BeatWeights.Default);
            var groups = phrased.Groups;

            var library = PatternTemplateLibrary.From(patternPool);
            var droppedOnsets = new List<float>();

            for (int phraseIndex = 0; phraseIndex < groups.Count; phraseIndex++)
            {
                var group = groups[phraseIndex];
                var chunkSizes = OnsetChunkSplitter.Split(group.Count, library.AvailableNodeCounts, Pattern.MinNodeCount);

                // 쉼표로 고립된 단독 온셋 — 1노트 엔트리를 만들지 않고 버린다(docs/NoSingleNotePattern D3).
                if (chunkSizes.Count == 0)
                {
                    droppedOnsets.AddRange(group);
                    continue;
                }
                int offset = 0;

                foreach (int size in chunkSizes)
                {
                    var chunkOnsets = group.GetRange(offset, size).ToArray();
                    offset += size;

                    var draft = new ChartEntryDraft
                    {
                        template = library.GetNextTemplate(size),
                        onsetTimes = chunkOnsets,
                        exposureDurations = Enumerable.Repeat(defaultExposureDuration, size).ToArray(),
                        phrase = phraseIndex,
                    };

                    if (draft.template == null)
                        Debug.LogWarning($"[PatternChartWindow] 노드 {size}개짜리 청크에 배정할 템플릿이 없습니다. (온셋 시각: {chunkOnsets[0]:F2}s~)");

                    if (drafts.Count < preservedCues.Count)
                        draft.enemyCue = preservedCues[drafts.Count];

                    RecomputeSpawnTimes(draft);
                    drafts.Add(draft);
                }
            }

            if (droppedOnsets.Count > 0)
            {
                Debug.Log($"[PatternChartWindow] 단독 온셋 {droppedOnsets.Count}개를 버렸습니다(1노트 패턴 없음): " +
                          string.Join(", ", droppedOnsets.Select(t => $"{t:F2}s")));
            }

            Debug.Log($"[PatternChartWindow] 레벨 {level} · 목표 {nps:F2} NPS · 후보 {candidates.Length} → 악구 {phrased.CandidatePhrases}개 → " +
                      $"솎기 {snapped.Length}(구간 {thinSegmentBars}마디) → 보정 +{phrased.Added} −{phrased.Removed} → 최종 {drafts.Sum(d => d.onsetTimes.Length)}" +
                      (candidates.Length < target ? $" ⚠ 후보가 목표({target})보다 적습니다" : ""));
        }

        private void LoadExisting()
        {
            drafts.Clear();
            ClearIndexedState();

            clip = existingChart.song;
            introClip = existingChart.intro;
            level = existingChart.level;
            bpm = existingChart.bpm;
            beatOffset = existingChart.beatOffset;
            beatsPerBar = Mathf.Max(existingChart.beatsPerBar, 1);
            mode = existingChart.authoredWith;

            // 풀도 같이 되살린다 — 안 그러면 재분석이 폴더 전체로 돌아가 다른 채보가 나온다.
            patternPool.Clear();
            if (existingChart.patternPool != null)
                patternPool.AddRange(existingChart.patternPool.Where(p => p != null));

            foreach (var entry in existingChart.entries)
            {
                var draft = new ChartEntryDraft
                {
                    template = entry.template,
                    onsetTimes = (float[])entry.onsetTimes.Clone(),
                    exposureDurations = (float[])entry.exposureDurations.Clone(),
                    enemyCue = CloneCue(entry.enemyCue),
                };

                RecomputeSpawnTimes(draft);
                drafts.Add(draft);
            }

            // Loop 채보는 스텝이 진실의 원천이다. 저장 형식은 초뿐이므로 불러올 때 격자로 환산한다 —
            // 이미 격자에 스냅돼 있으므로 왕복이 무손실이다. Linear로 구운 채보를 Loop 모드에서 다듬는
            // 것도 이 경로로 성립한다(유효한 작업 흐름이다).
            if (IsLoopMode) SnapDraftsToSteps();
        }

        /// <summary>엔트리 인덱스를 키로 든 UI 상태를 전부 버린다. 리스트가 바뀌면 그 키들이 다 어긋난다.</summary>
        private void ClearIndexedState()
        {
            cueFoldouts.Clear();
            splitCounts.Clear();
            chainStarts.Clear();
        }

        /// <summary>
        /// 이 템플릿이 <b>엔트리에서 요구하는 온셋 개수</b>.
        ///
        /// <para><b>⚠ 연타는 노드 수가 아니다.</b> 연타의 <c>patternDatas</c>는 게이지가 앉을 자리 1칸뿐이고,
        /// 엔트리가 들어야 하는 것은 <b>창의 시작·끝 두 값</b>이다(목표 타수는 패턴이 따로 든다).</para>
        ///
        /// <para><b>이 함수가 하나여야 하는 이유</b>: 배정(<see cref="ManualAssign"/>)·스폰 시각 계산
        /// (<see cref="RecomputeSpawnTimes"/>)·행 경고(<see cref="DrawEntryRow"/>)가 각자 세면 언젠가 갈라진다 —
        /// 실제로 갈라져서 <b>"템플릿 노드 수(1)가 이 그룹(1)과 다릅니다"</b>라는 앞뒤가 안 맞는 경고가 나왔다.</para>
        /// </summary>
        private static int RequiredOnsets(Pattern template)
        {
            if (template == null) return 0;
            if (template.IsMash) return 2;

            return template.AllData == null ? 0 : template.AllData.Count;
        }

        /// <summary>연타가 아닌데 노드가 <see cref="Pattern.MinNodeCount"/> 미만인 패턴(docs/NoSingleNotePattern).</summary>
        private static bool IsSingleNote(Pattern template)
        {
            return template != null && !template.IsMash && template.AllData != null
                   && template.AllData.Count > 0 && template.AllData.Count < Pattern.MinNodeCount;
        }

        private void RecomputeSpawnTimes(ChartEntryDraft draft)
        {
            if (draft.template == null)
            {
                draft.spawnTimes = null;
                return;
            }

            // 템플릿이 요구하는 온셋 수와 이 그룹의 온셋 수가 어긋나면 계산 자체가 성립하지 않는다.
            // 던지지 않고 spawnTimes를 비워 둔다 — 저장이 그 값을 보고 멈추므로(Save) 조용히 틀린 채보가 안 나온다.
            int nodeCount = RequiredOnsets(draft.template);

            if (nodeCount != draft.onsetTimes.Length)
            {
                Debug.LogWarning($"[PatternChartWindow] '{draft.template.name}'의 노드 수({nodeCount})가 " +
                                 $"이 그룹의 온셋 수({draft.onsetTimes.Length})와 다릅니다. 스폰 시각을 계산하지 않았습니다 — " +
                                 (draft.template.IsMash
                                     ? "연타는 온셋이 정확히 2개(창 시작·끝)여야 합니다."
                                     : "쪼개기/합치기로 크기를 맞추거나 다른 템플릿을 배정하세요."));
                draft.spawnTimes = null;
                return;
            }

            draft.spawnTimes = new float[draft.onsetTimes.Length];
            for (int i = 0; i < draft.onsetTimes.Length; i++)
            {
                // 스폰 리드타임 = 노출 시간 그대로다. 링은 Point 자리에서 크기만 줄어들 뿐 이동하지 않아
                // 화면 기하가 개입할 여지가 없다(낙하 노드 시절엔 행마다 속도를 역산해야 해서 씬 참조가 필요했다).
                draft.spawnTimes[i] = draft.onsetTimes[i] - draft.exposureDurations[i];
            }
        }

        private void DrawMismatchBanner()
        {
            int totalNodes = drafts.Sum(d => d.onsetTimes.Length);
            int assignedNodes = drafts.Where(d => d.template != null).Sum(d => d.onsetTimes.Length);

            if (totalNodes == assignedNodes)
            {
                EditorGUILayout.HelpBox($"모든 노드가 배정됨 ({assignedNodes}/{totalNodes})", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                $"{totalNodes - assignedNodes}개 노드가 아직 패턴에 배정되지 않았습니다 ({assignedNodes}/{totalNodes})",
                MessageType.Error);

            // 자투리는 대개 "풀에 그 노드 수의 패턴이 없다"라서 남는다 — 이웃끼리 합치면 맞는 크기가 된다.
            if (GUILayout.Button(new GUIContent("배정 안 된 이웃끼리 합치기",
                    "미배정 엔트리의 연속 구간을 하나로 모으고, 합친 크기에 맞는 템플릿이 풀에 있으면 바로 배정한다. 배정된 엔트리는 경계로 남는다.")))
                pending = MergeUnassigned;
        }

        private void DrawWaveform()
        {
            // 최소폭을 창 크기에서 재면 바깥 스크롤바 폭만큼 넘쳐 가로 스크롤이 생긴다. 폭은 ExpandWidth에 맡긴다.
            Rect rect = GUILayoutUtility.GetRect(0f, 120f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f));

            if (clip == null || clip.length <= 0f) return;

            float halfHeight = rect.height * 0.5f;

            // 배정 실패 그룹 구간 강조
            foreach (var draft in drafts)
            {
                if (draft.template != null) continue;
                float startX = rect.x + draft.onsetTimes[0] / clip.length * rect.width;
                float endX = rect.x + draft.onsetTimes[^1] / clip.length * rect.width;
                EditorGUI.DrawRect(new Rect(startX, rect.y, Mathf.Max(endX - startX, 2f), rect.height), new Color(0.6f, 0.1f, 0.1f, 0.5f));
            }

            // 비트 그리드 세로선
            var grid = BuildGrid();
            int gridLineCount = Mathf.CeilToInt(clip.length / grid.GridInterval);
            for (int i = 0; i <= gridLineCount; i++)
            {
                float t = grid.GridIndexToTime(i);
                if (t < 0f || t > clip.length) continue;
                float x = rect.x + t / clip.length * rect.width;
                EditorGUI.DrawRect(new Rect(x, rect.y, 1f, rect.height), new Color(1f, 1f, 1f, 0.15f));
            }

            // 선택 구간 강조 — 마커보다 먼저 깔아야 마커가 위에 남는다.
            if (selectedEntry >= 0 && selectedEntry < drafts.Count)
            {
                var picked = drafts[selectedEntry];
                float startX = rect.x + picked.onsetTimes[0] / clip.length * rect.width;
                float endX = rect.x + picked.onsetTimes[^1] / clip.length * rect.width;
                EditorGUI.DrawRect(new Rect(startX - 2f, rect.y, Mathf.Max(endX - startX, 2f) + 4f, rect.height), new Color(1f, 0.9f, 0.2f, 0.35f));
            }

            // 온셋 마커
            foreach (var draft in drafts)
            {
                foreach (var onset in draft.onsetTimes)
                {
                    float x = rect.x + onset / clip.length * rect.width;
                    EditorGUI.DrawRect(new Rect(x, rect.y, 1.5f, rect.height), draft.template != null ? Color.cyan : Color.red);
                }
            }

            EditorGUI.DrawRect(new Rect(rect.x, rect.y + halfHeight, rect.width, 1f), new Color(1f, 1f, 1f, 0.3f));

            HandleWaveformClick(rect);
        }

        /// <summary>
        /// 파형의 온셋 마커를 클릭하면 아래 목록을 그 엔트리로 스크롤한다.
        ///
        /// <para>엔트리가 수백 개라 목록만으로는 "이 소리가 몇 번 그룹인지"를 찾을 방법이 없다 —
        /// 파형이 유일한 색인이다. 배정 실패(빨강) 그룹도 똑같이 잡히게 둔다: 고쳐야 할 그룹이 정확히 그것들이다.</para>
        /// </summary>
        private void HandleWaveformClick(Rect rect)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition)) return;

            int hit = NearestDraftIndex((e.mousePosition.x - rect.x) / rect.width * clip.length);
            if (hit < 0) return;

            selectedEntry = hit;
            scrollToSelection = true;
            GUI.FocusControl(null); // 편집 중이던 필드가 포커스를 붙들고 있으면 스크롤이 도로 끌려간다.
            e.Use();
            Repaint();
        }

        /// <summary>
        /// 시각에 가장 가까운 온셋을 가진 엔트리. 그룹 <b>구간</b>이 아니라 마커 하나하나와 견준다 —
        /// 화면에 그려진 것이 그 선이라, 구간으로 재면 그룹 사이 빈 곳에서 눈에 보이는 선과 다른 답이 나온다.
        /// </summary>
        private int NearestDraftIndex(float time)
        {
            int best = -1;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < drafts.Count; i++)
            {
                foreach (float onset in drafts[i].onsetTimes)
                {
                    float distance = Mathf.Abs(onset - time);
                    if (distance >= bestDistance) continue;

                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// 전투 지시 일괄 설정. <b>엔트리가 수백 개라 하나씩은 못 만진다.</b>
        ///
        /// <para>처치 간격이 곧 링 소모 속도다 — 매 엔트리 처치면 링(기본 6명)이 몇 초 만에 마르고
        /// 스폰이 계속 따라붙어야 한다. 간격을 눈에 보이게 두어 그 판단을 하게 한다.</para>
        ///
        /// <para><b>패턴 단위 일괄도 같이 둔다.</b> 처치가 어울리는지는 인덱스가 아니라 <b>동작</b>이
        /// 정한다 — 마무리로 읽히는 획(<c>Pattern.PlayerAttack</c>)만 죽이고 견제 획은 안 죽이는 식이다.
        /// 같은 패턴이 채보 전체에 흩어져 있어 인덱스 규칙으로는 그 저작 의도를 표현할 수 없다.</para>
        /// </summary>
        private void DrawBulkCueTools()
        {
            int killCount = drafts.Count(d => d.enemyCue != null && d.enemyCue.killOnSuccess);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"처치 지시 {killCount} / {drafts.Count}", EditorStyles.miniBoldLabel, GUILayout.Width(140));

            if (GUILayout.Button("전부 켜기", EditorStyles.miniButton)) SetAllKill(true);
            if (GUILayout.Button("전부 끄기", EditorStyles.miniButton)) SetAllKill(false);

            GUILayout.Label("매", EditorStyles.miniLabel, GUILayout.Width(20));
            killInterval = Mathf.Max(1, EditorGUILayout.IntField(killInterval, GUILayout.Width(36)));
            if (GUILayout.Button(new GUIContent("번째만 처치", "첫 타가 마무리가 된다([처치][비][비]). 사슬을 만들려면 옆의 '사슬 길이'를 쓸 것."),
                                 EditorStyles.miniButton))
                ApplyKillInterval(killInterval);

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("사슬(연계)", EditorStyles.miniBoldLabel, GUILayout.Width(140));

            GUILayout.Label("길이", EditorStyles.miniLabel, GUILayout.Width(28));
            chainLength = Mathf.Max(1, EditorGUILayout.IntField(chainLength, GUILayout.Width(36)));
            if (GUILayout.Button(new GUIContent("사슬로 굽기", "한 적에게 이 개수만큼 이어 친다 — 마지막 타가 마무리다([비][비][처치])."),
                                 EditorStyles.miniButton))
                ApplyChainLength(chainLength);

            GUILayout.Label("→ 사슬의 공격 노트 합이 그 적의 체력 · 처치 엔트리에서 남으면 잔여 패턴이 끼어든다", EditorStyles.miniLabel);

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();

            int matchCount = killPattern != null ? drafts.Count(d => d.template == killPattern) : 0;
            EditorGUILayout.LabelField($"패턴 단위 ({matchCount}개)", EditorStyles.miniBoldLabel, GUILayout.Width(140));

            killPattern = (Pattern)EditorGUILayout.ObjectField(killPattern, typeof(Pattern), false);

            using (new EditorGUI.DisabledScope(killPattern == null))
            {
                if (GUILayout.Button("이 패턴 켜기", EditorStyles.miniButton)) SetKillForPattern(killPattern, true);
                if (GUILayout.Button("이 패턴 끄기", EditorStyles.miniButton)) SetKillForPattern(killPattern, false);
            }

            EditorGUILayout.EndHorizontal();
        }

        /// <summary>지정 패턴을 쓰는 엔트리만 처치 지시를 설정한다. 다른 패턴 엔트리는 건드리지 않는다.</summary>
        private void SetKillForPattern(Pattern template, bool value)
        {
            foreach (var d in drafts)
                if (d.template == template) SetKill(d, value);
        }

        private void SetAllKill(bool value)
        {
            foreach (var d in drafts) SetKill(d, value);
        }

        /// <summary>방어 엔트리(Attacker.Enemy)인가 — 방어는 처치하지 않는다(docs/DefenseNodeAttack D1).</summary>
        private static bool IsDefense(ChartEntryDraft d) =>
            d.template != null && d.template.Attacker == EnemySpace.Attacker.Enemy;

        // 일괄 도구가 처치 지시를 쓰는 유일한 곳 — 방어 엔트리는 언제나 끈다(다음 공격 엔트리의 사슬 앞부분이 된다).
        private static void SetKill(ChartEntryDraft d, bool value)
        {
            d.enemyCue ??= new EnemySpace.EnemyCue();
            d.enemyCue.killOnSuccess = value && !IsDefense(d);
        }

        /// <summary>N번째마다 처치. 첫 공격 엔트리가 첫 처치가 되도록 나머지 0을 기준으로 잡는다. 방어 엔트리는 세지 않는다.</summary>
        private void ApplyKillInterval(int interval)
        {
            int attack = 0;
            foreach (var d in drafts)
                SetKill(d, !IsDefense(d) && attack++ % interval == 0);
        }

        /// <summary>
        /// 길이 N의 사슬로 굽는다 — <b>마지막 타가 마무리다</b>([비][비][처치]).
        /// <see cref="ApplyKillInterval"/>과 위상이 반대라는 점이 핵심이다: 거기서는 첫 타가 마무리라
        /// 사슬을 만들려고 쓰면 <b>첫 타에 적이 죽고 나머지가 새 적에게 간다</b>.
        /// </summary>
        private void ApplyChainLength(int length)
        {
            // 방어 엔트리는 세지 않는다 — 사슬 길이는 공격 타 수다.
            int attack = 0;
            foreach (var d in drafts)
                SetKill(d, !IsDefense(d) && attack++ % length == length - 1);
        }

        /// <summary>
        /// 이 엔트리가 속한 사슬에서 몇 번째 타이고 그 사슬이 몇 타인가(1-based). 처치 지시가 사슬의 끝이다.
        /// 마지막 사슬이 마무리 없이 끝나면 <paramref name="closed"/>가 false — 그 적은 곡이 끝나도 남는다.
        /// </summary>
        private (int position, int length, bool closed) ChainInfoAt(int index)
        {
            int start = 0;
            for (int i = index - 1; i >= 0; i--)
            {
                if (drafts[i].enemyCue != null && drafts[i].enemyCue.killOnSuccess) { start = i + 1; break; }
            }

            for (int i = index; i < drafts.Count; i++)
            {
                if (drafts[i].enemyCue != null && drafts[i].enemyCue.killOnSuccess)
                    return (index - start + 1, i - start + 1, true);
            }

            return (index - start + 1, drafts.Count - start, false);
        }

        /// <summary>사슬 안에서 공격 주체가 갈리는가. 갈리면 그 타에서만 넉백이 살아나 재접근이 늘어진다.</summary>
        private bool ChainMixesAttackers(int start, int length)
        {
            EnemySpace.Attacker? first = null;

            for (int i = start; i < start + length && i < drafts.Count; i++)
            {
                if (drafts[i].template == null) continue;

                var attacker = drafts[i].template.Attacker;
                if (first == null) first = attacker;
                else if (first != attacker) return true;
            }

            return false;
        }

        private void DrawEntryList()
        {
            EditorGUILayout.LabelField("그룹(패턴) 목록", EditorStyles.boldLabel);
            DrawBulkCueTools();
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.Height(250));

            // 내용의 시작 y. 행 높이가 가변(경고 박스·사슬 뱃지)이라 인덱스 × 상수로는 위치를 계산할 수 없어 실제 rect를 잰다.
            float contentTop = GUILayoutUtility.GetRect(0f, 0f).y;

            for (int i = 0; i < drafts.Count; i++)
            {
                DrawEntryRow(i, drafts[i]);

                // rect는 Repaint 패스에서만 확정된다. 여기서 scroll을 바꿔도 이 프레임은 이미 옛 위치로 그려졌으니 한 번 더 그린다.
                if (i != selectedEntry || !scrollToSelection || Event.current.type != EventType.Repaint) continue;

                scroll.y = GUILayoutUtility.GetLastRect().y - contentTop;
                scrollToSelection = false;
                Repaint();
            }

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// 리스트를 바꾸는 작업(쪼개기·합치기·재배정)은 <b>그리기가 전부 끝난 뒤</b> 실행한다 —
        /// 도중에 엔트리를 삽입·삭제하면 Layout과 Repaint 사이에 컨트롤 수가 달라져 GUILayout이 터진다.
        /// </summary>
        private void FlushPending()
        {
            if (pending == null) return;

            var action = pending;
            pending = null;
            action();
            Repaint();
        }

        /// <summary>
        /// 연타 엔트리가 <b>물리적으로 가능한가</b>를 숫자 하나로 보여 준다.
        ///
        /// <para><b>⚠ 기준이 창 전체가 아니라 '입력 마감'까지다.</b> 마무리 일격(<c>playerAttack</c>)이 시작되면
        /// 입력이 닫히므로(그 클립이 매 타격에 끊기는 것을 막는다), 저작자가 창 길이로 계산하면
        /// 실제보다 후하게 잡는다.</para>
        ///
        /// <para>경고가 아니라 <b>판단할 숫자</b>를 준다 — 몇 타/초가 적당한지는 곡과 난이도가 정한다.
        /// 다만 사람이 낼 수 없는 값은 막는다.</para>
        /// </summary>
        private void DrawMashWarnings(ChartEntryDraft draft)
        {
            // ⚠ 온셋이 2개일 때만 창을 잴 수 있다. 이 가드가 없으면 onsetTimes[1]에서 터진다
            //   (그리기 도중 예외라 인스펙터 레이아웃이 통째로 깨진다). 크기 문제는 위 Error가 이미 말했다.
            if (draft.onsetTimes == null || draft.onsetTimes.Length != 2) return;

            float window = draft.onsetTimes[1] - draft.onsetTimes[0];
            float usable = window - draft.template.MashInputDeadlineLead;
            int target = draft.template.MashTargetHits;

            if (usable <= 0f)
            {
                EditorGUILayout.HelpBox(
                    $"연타 창({window:0.00}s)이 마무리 일격의 와인드업({draft.template.MashInputDeadlineLead:0.00}s)보다 짧습니다 — " +
                    "입력할 시간이 없습니다. 창을 늘리거나 playerAttack의 ImpactTime을 앞으로 당기세요.",
                    MessageType.Error);
                return;
            }

            float rate = target / usable;
            EditorGUILayout.LabelField(
                $"    {target}타 / {usable:0.00}s(마감까지, 창 {window:0.00}s) = {rate:0.0}타/초",
                EditorStyles.miniLabel);

            if (rate > MashMaxRate)
            {
                EditorGUILayout.HelpBox(
                    $"{rate:0.0}타/초는 사람이 내기 어렵습니다(권장 상한 {MashMaxRate:0.0}). " +
                    "타수를 줄이거나 창을 늘리세요.",
                    MessageType.Warning);
            }

            if (!draft.enemyCue.killOnSuccess)
            {
                EditorGUILayout.HelpBox(
                    "연타인데 killOnSuccess가 꺼져 있습니다. 사슬 안의 연타는 체력을 목표 타수만큼 키우고 " +
                    "긴 창 뒤에 또 교전이 이어져 리듬이 무너집니다.",
                    MessageType.Warning);
            }
        }

        private static int CountExchange(Pattern template)
        {
            int n = 0;
            int max = Mathf.Max(template.AllData.Count - 1, 0);
            for (int i = 0; i < Mathf.Min(template.PlayerExchangeClips.Count, max); i++)
                if (template.PlayerExchangeClips[i] != null && template.PlayerExchangeClips[i].IsUsable) n++;
            return n;
        }

        /// <summary>
        /// 합 엔트리의 경고 둘 — ① 이 곡 BPM에서 박 수가 배속 1로 떨어지는 원소(일찍 끝난다, Plan 2 Step 6)
        /// ② 적의 결정타(EnemyAttack) 와인드업이 합 구간을 먹어 나오지 않는 합(Plan 3 D-5).
        /// </summary>
        private void DrawExchangeWarnings(ChartEntryDraft draft)
        {
            var template = draft.template;
            var notFitting = new List<int>();

            for (int i = 0; i < template.PlayerExchangeClips.Count; i++)
            {
                var clip = template.PlayerExchangeClips[i];
                if (clip == null || !clip.IsUsable || clip.Beats <= 0f) continue;
                if (!BeatClip.FitsAt(ClipSequence.AuthoredDuration(clip), clip.Beats, bpm)) notFitting.Add(i);
            }

            if (notFitting.Count > 0)
                EditorGUILayout.HelpBox(
                    $"합 {string.Join(", ", notFitting)}번의 박 수가 이 곡({bpm:0} BPM)에서 배속 1로 떨어집니다 — 클립이 박보다 일찍 끝납니다.",
                    MessageType.Warning);

            bool enemyStrikes = template.Attacker == EnemySpace.Attacker.Enemy || template.CountersOnFail;
            var attack = template.EnemyAttack;
            if (!enemyStrikes || !template.HasEnemyExchange || attack == null || !attack.IsUsable) return;
            if (draft.onsetTimes == null || draft.onsetTimes.Length < 2) return;

            float impact = draft.onsetTimes[^1] + GoodWindowApprox + template.ImpactOffset;
            float attackStart = impact - attack.ResolvedImpactSpan / attack.Speed;

            int total = 0, lost = 0;
            for (int i = 0; i < Mathf.Min(template.EnemyExchangeClips.Count, draft.onsetTimes.Length - 1); i++)
            {
                if (template.EnemyExchangeClips[i] == null || !template.EnemyExchangeClips[i].IsUsable) continue;
                total++;
                if (draft.onsetTimes[i] >= attackStart) lost++;
            }

            if (lost > 0)
                EditorGUILayout.HelpBox(
                    $"적 공격 와인드업 > 합 구간 — 적 합 {total}개 중 {lost}개가 안 나옵니다(적의 결정타가 먼저 시작해 이긴다). " +
                    "노드 간격을 늘리거나 EnemyAttack의 ImpactTime을 앞으로 당기세요.",
                    MessageType.Warning);
        }

        /// <summary>사람이 낼 수 있다고 보는 연타 속도 상한(타/초). 판단 보조일 뿐 저장을 막지 않는다.</summary>
        private const float MashMaxRate = 10f;

        private void DrawEntryRow(int index, ChartEntryDraft draft)
        {
            bool unassigned = draft.template == null;
            Color previousColor = GUI.backgroundColor;
            // 배정 실패(빨강)가 선택 강조보다 우선한다 — 저장을 막는 상태라 선택 때문에 가려지면 안 된다.
            if (unassigned) GUI.backgroundColor = new Color(1f, 0.5f, 0.5f);
            else if (index == selectedEntry) GUI.backgroundColor = new Color(0.5f, 0.85f, 1f);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUI.backgroundColor = previousColor;

            int nodeCount = draft.onsetTimes.Length;
            string label = unassigned
                ? $"[{index}] 템플릿 없음 ({nodeCount}개 노드)"
                : $"[{index}] {draft.template.name} ({nodeCount}개 노드)";

            // 연타 뱃지 — 판정 규칙이 통째로 다른데 인스펙터에서는 체크박스 하나 차이라 행에서 바로 보여야 한다.
            if (!unassigned && draft.template.IsMash)
                label += $"   연타 {draft.template.MashTargetHits}타";

            // 상호 공격 뱃지 — 실패하면 체력이 깎이는 엔트리라, 저작자가 그 밀도를 행에서 바로 봐야 한다.
            if (!unassigned && draft.template.CountersOnFail)
                label += "   상호 공격 · 실패 시 피격";

            // 역할 뱃지 — 공격(체력을 깎는다) / 방어(체력과 무관, 실패 시 피격).
            if (!unassigned)
                label += draft.template.Attacker == EnemySpace.Attacker.Enemy ? "   방어(실패 시 피격)" : "   공격";

            // 합 뱃지 — 노드마다 나오는 합 클립 수(플레이어 기준).
            if (!unassigned && draft.template.HasExchange)
                label += $"   합 {CountExchange(draft.template)}";

            // 동시 인원 뱃지 — 인원은 패턴이 들지만(배치 리스트 길이) 총원 셈과 저장 검증이 이 값을 보므로
            // 채보 화면에서 읽혀야 한다(docs/PatternMultiTarget).
            if (!unassigned && draft.template.EngagedCount > 1)
                label += $"   동시 {draft.template.EngagedCount}명";

            // 사슬 뱃지 — 엔트리가 수백 개라 토글 하나만 보고는 몇 번째 타인지 셀 수 없다.
            var chain = ChainInfoAt(index);
            int chainStart = index - chain.position + 1;
            int health = ChainHealth(chainStart, chain.length);
            if (chain.length > 1)
                label += $"   사슬 {chain.position}/{chain.length} · 체력 {health}";
            else if (health > 0)
                label += $"   체력 {health}";

            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

            // 배정은 됐는데 크기가 안 맞는 상태. 저장이 여기서 멈추므로 행에서 바로 보이게 한다.
            if (!unassigned && draft.spawnTimes == null)
            {
                int want = RequiredOnsets(draft.template);
                EditorGUILayout.HelpBox(
                    draft.template.IsMash
                        ? $"연타는 온셋이 정확히 2개(창 시작·끝)여야 하는데 이 그룹은 {nodeCount}개입니다. 이대로는 저장되지 않습니다 — " +
                          "'아래와 합치기'로 뒤 엔트리를 흡수해 2개로 맞추세요."
                        : $"템플릿 노드 수({want})가 이 그룹({nodeCount})과 다릅니다. 이대로는 저장되지 않습니다 — " +
                          "쪼개기/합치기로 맞추거나 다른 템플릿을 배정하세요.",
                    MessageType.Error);
            }

            if (!unassigned && draft.template.IsMash) DrawMashWarnings(draft);
            if (!unassigned && draft.template.HasExchange) DrawExchangeWarnings(draft);

            if (chain.length > 1 && chain.position == 1)
            {
                if (!chain.closed)
                {
                    EditorGUILayout.HelpBox(
                        "이 사슬에 마무리(성공 시 처치)가 없습니다 — 곡이 끝나도 그 적이 남습니다.",
                        MessageType.Warning);
                }

                if (ChainMixesAttackers(index, chain.length))
                {
                    EditorGUILayout.HelpBox(
                        "이 사슬 안에 공격 주체가 섞여 있습니다. Attacker.Enemy 타에서만 적이 1.5m 밀려나고, " +
                        "그 재접근은 창에 맞춰지지 않아 기어갑니다(docs/FailConverge). " +
                        "방어 타는 체력에 들어가지 않습니다.",
                        MessageType.Warning);
                }

                EditorGUILayout.HelpBox(
                    $"이 사슬의 적 체력은 {health}입니다(공격 노트 합). Good/Perfect 한 타마다 1 줄고, " +
                    "처치 엔트리에서 남으면 그만큼의 노트를 가진 패턴이 끼어듭니다(Loop).",
                    MessageType.None);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("재배정", GUILayout.Width(60)))
                Reassign(draft);

            var manualTemplate = (Pattern)EditorGUILayout.ObjectField(draft.template, typeof(Pattern), false);
            if (manualTemplate != draft.template)
            {
                // 배정이 엔트리를 쪼갤 수 있다 — 그리는 도중에 리스트를 건드리면 레이아웃이 깨진다.
                int captured = index;
                pending = () => ManualAssign(captured, drafts[captured], manualTemplate);
            }
            EditorGUILayout.EndHorizontal();

            // 쪼개기 / 사슬 — 둘 다 이 엔트리를 기준점으로 삼는다.
            EditorGUILayout.BeginHorizontal();

            // 두 조각 모두 MinNodeCount 이상이어야 한다 — 1노트 조각을 만들지 않는다(docs/NoSingleNotePattern).
            int minSplit = Pattern.MinNodeCount, maxSplit = nodeCount - Pattern.MinNodeCount;
            using (new EditorGUI.DisabledScope(maxSplit < minSplit))
            {
                GUILayout.Label("앞", EditorStyles.miniLabel, GUILayout.Width(18));
                if (!splitCounts.TryGetValue(index, out int splitAt)) splitAt = nodeCount / 2;
                splitAt = Mathf.Clamp(EditorGUILayout.IntField(splitAt, GUILayout.Width(28)), minSplit, Mathf.Max(maxSplit, minSplit));
                splitCounts[index] = splitAt;

                if (GUILayout.Button(new GUIContent("개로 쪼개기", "이 엔트리를 둘로 나눈다. 남은 노드는 뒤에 새 엔트리로 남아 다시 배정할 수 있다."),
                                     EditorStyles.miniButton, GUILayout.Width(80)))
                {
                    int captured = index, at = splitAt;
                    pending = () => SplitDraft(captured, at);
                }
            }

            using (new EditorGUI.DisabledScope(index + 1 >= drafts.Count))
            {
                if (GUILayout.Button(new GUIContent("아래와 합치기", "다음 엔트리를 흡수해 하나로 만든다. 노드 수가 달라지므로 템플릿은 비워진다."),
                                     EditorStyles.miniButton, GUILayout.Width(84)))
                {
                    int captured = index;
                    pending = () => MergeWithNext(captured);
                }
            }

            GUILayout.Space(12);
            GUILayout.Label("여기부터", EditorStyles.miniLabel, GUILayout.Width(52));
            if (!chainStarts.TryGetValue(index, out int len)) len = chainLength;
            len = Mathf.Max(1, EditorGUILayout.IntField(len, GUILayout.Width(28)));
            chainStarts[index] = len;

            if (GUILayout.Button(new GUIContent("타 사슬", "이 엔트리부터 N개를 한 사슬로 묶는다(마지막만 처치). 나머지 엔트리는 안 건드린다."),
                                 EditorStyles.miniButton, GUILayout.Width(60)))
                ApplyChainAt(index, len);

            EditorGUILayout.EndHorizontal();

            // 불규칙 리듬은 여기서 만든다 - 값이 스텝이라 격자를 벗어날 수 없다.
            if (IsLoopMode) DrawLoopStepFields(draft);

            for (int i = 0; i < draft.exposureDurations.Length; i++)
            {
                float newDuration = EditorGUILayout.FloatField($"노드 {i} 노출시간", draft.exposureDurations[i]);
                if (!Mathf.Approximately(newDuration, draft.exposureDurations[i]))
                {
                    draft.exposureDurations[i] = newDuration;
                    RecomputeSpawnTimes(draft);
                }
            }

            DrawEnemyCue(index, draft);

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// 전투 지시 편집(접이식). <b>"몇 번 적"은 없다</b> — 교전 상대는 EnemyDirector가 링 로스터에서 정하고,
        /// <c>killOnSuccess</c>가 곧 "다음 적으로 넘어가라"는 신호다.
        /// </summary>
        private void DrawEnemyCue(int index, ChartEntryDraft draft)
        {
            draft.enemyCue ??= new EnemySpace.EnemyCue();

            if (!cueFoldouts.TryGetValue(index, out bool expanded))
                expanded = false;

            // 역할과 임팩트 보정은 패턴이 정한다 — 여기서는 읽기만 한다.
            var template = draft.template;
            bool enemyIsAttacker = template != null && template.Attacker == EnemySpace.Attacker.Enemy;

            string summary = template == null
                ? "패턴 미지정"
                : (enemyIsAttacker ? "적 공격 (패링)" : "적 무방비 (공격)");
            if (draft.enemyCue.killOnSuccess) summary += " · 성공 시 처치";

            expanded = EditorGUILayout.Foldout(expanded, $"전투 — {summary}", true);
            cueFoldouts[index] = expanded;
            if (!expanded) return;

            EditorGUI.indentLevel++;

            // 패턴 소유 값 — 여기서 바꿀 수 없다는 것이 보이도록 비활성 필드로 그린다.
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.EnumPopup(
                    new GUIContent("공격 주체", "패턴 에셋에서 편집. 획 모양이 스윙을 정하고 스윙이 역할을 정한다."),
                    template != null ? template.Attacker : EnemySpace.Attacker.Player);
                EditorGUILayout.FloatField(
                    new GUIContent("임팩트 오프셋", "패턴 에셋에서 편집. 플레이어 칼·적 칼·시체 교체·투사체·카메라가 이 값 하나를 읽는다."),
                    template != null ? template.ImpactOffset : 0f);
                EditorGUILayout.FloatField(
                    new GUIContent("결투 거리 보정", "패턴 에셋(짝 에디터)에서 편집. 이 모션의 리치에 맞춘 ±m."),
                    template != null ? template.DuelDistanceOffset : 0f);
                EditorGUILayout.IntField(
                    new GUIContent("교전 인원",
                        "패턴 에셋(짝 에디터의 배치 패드)에서 편집. 배치 리스트의 길이가 곧 인원이다.\n" +
                        "처치 엔트리는 이 수만큼 죽이므로 총원 셈이 이 값을 읽는다."),
                    template != null ? template.EngagedCount : 1);
            }

            if (template != null)
            {
                EditorGUILayout.LabelField(" ", "↑ 패턴 에셋에서 편집합니다", EditorStyles.miniLabel);
            }

            DrawFeint(draft, index);

            draft.enemyCue.killOnSuccess = EditorGUILayout.Toggle(
                new GUIContent("성공 시 처치", "이 공격을 성공하면 현재 상대를 처치하고 다음 적으로 넘어간다. 실패하면 교전이 이어진다."),
                draft.enemyCue.killOnSuccess);
            if (IsDefense(draft) && draft.enemyCue.killOnSuccess)
                EditorGUILayout.HelpBox("방어 · 처치 켜짐 — 막는 순간 적이 죽습니다. 저장이 막힙니다(다음 공격 엔트리가 처치합니다).",
                                        MessageType.Error);
            // 정예는 사슬의 처치 엔트리가 정한다(docs/KeySlashCombat Step 4-1) — 사슬 중간 엔트리에서는 의미가 없다.
            using (new EditorGUI.DisabledScope(!draft.enemyCue.killOnSuccess))
            {
                draft.enemyCue.elite = EditorGUILayout.Toggle(
                    new GUIContent("정예 사슬", "이 사슬 전체가 외형이 다른 정예 적(EnemyDirector.eliteDefinition)과 싸운다.\n" +
                                   "사슬 전체를 정타로 끝내면 특별 처치(Pattern.PlayerAttack)가 나간다."),
                    draft.enemyCue.elite && draft.enemyCue.killOnSuccess);
            }
            if (!draft.enemyCue.killOnSuccess) draft.enemyCue.elite = false;

            draft.enemyCue.projectile = (SliceSpace.SliceSet)EditorGUILayout.ObjectField(
                new GUIContent("원거리 오브젝트", "일반 메쉬 모드로 구운 세트만 쓸 수 있다. 비우면 없음."),
                draft.enemyCue.projectile, typeof(SliceSpace.SliceSet), false);

            // 휴머노이드 세트는 산출물이 시체 프리팹이라 조각 배열이 비어 있다 —
            // 런타임에서 걸러지지만 그때는 이미 무연출이라, 저작 시점에 알려야 한다.
            if (draft.enemyCue.projectile != null && draft.enemyCue.projectile.Skinned)
            {
                EditorGUILayout.HelpBox(
                    $"'{draft.enemyCue.projectile.name}'은 휴머노이드(시체) 세트라 투사체로 쓸 수 없습니다.\n" +
                    "슬라이서의 '일반 메쉬' 모드로 구운 세트를 지정하세요.",
                    MessageType.Error);
            }

            EditorGUI.indentLevel--;
        }

        private readonly Dictionary<int, bool> cueFoldouts = new Dictionary<int, bool>();

        // ── 견제 클립 정보 ──────────────────────────────────────────────────

        /// <summary>
        /// 판정 종료가 마지막 노드에서 얼마나 뒤인지(<c>PatternHandler.goodWindow</c>).
        ///
        /// <para><b>복제인 것을 알고 둔다.</b> 이 툴은 씬 없이도 도는 에디터 창이라 런타임 <c>PatternHandler</c>를
        /// 들 수 없다. 창 길이 <b>표시</b>에만 쓰이므로 근사로 충분하고, 굽는 값(스폰 시각)에는 관여하지 않는다.</para>
        /// </summary>
        private const float GoodWindowApprox = 0.1f;

        /// <summary>
        /// 견제 클립(<c>Pattern.EnemyFeint</c>)을 확인용으로 보여 준다. <b>여기서 편집하지 않는다</b> —
        /// 패턴 소유 값이라 위의 회색 필드들과 같은 규율이다.
        ///
        /// <para><b>이 엔트리의 실제 창을 같이 적는다.</b> 클립이 창보다 길면 배속으로 압축되거나 잘리는데,
        /// 그 판단은 클립 길이만 봐서는 할 수 없고 <b>직전 엔트리와의 간격</b>을 알아야 한다.
        /// 저작자가 그 자리에서 판단할 수 있어야 트림 길이를 고칠 수 있다.</para>
        ///
        /// <para>⚠ <b>여기에 클립 프리뷰를 넣지 않는다.</b> 내장 <c>AnimationClipEditor</c>를
        /// <c>Editor.CreateEditor</c>로 만들어 <c>OnInteractivePreviewGUI</c>를 부르면
        /// 인스펙터 밖에서는 내부 아바타 프리뷰가 초기화되지 않아 매 프레임 NullReferenceException이 터진다
        /// (견제 클립이 배정된 엔트리를 그리는 순간 콘솔이 막힌다). 그래서 트림 길이를 숫자로 병기하고,
        /// 정밀 저작은 <c>Pattern Action Editor</c>로 넘긴다.</para>
        /// </summary>
        private void DrawFeint(ChartEntryDraft draft, int index)
        {
            var template = draft.template;
            if (template == null) return;
            if (template.Attacker == EnemySpace.Attacker.Enemy) return; // 그 구간은 EnemyAttack이 채운다

            if (template.CountersOnFail)
            {
                var counter = template.EnemyAttack;
                float counterTrim = counter.ResolvedDuration / counter.Speed;
                float counterWindow = ResolveFeintWindow(index, template);

                EditorGUILayout.LabelField("상호 공격",
                    $"{counter.Clip.name} · 트림 {counterTrim:0.00}s / 창 {counterWindow:0.00}s");
                EditorGUILayout.LabelField(" ", "실패하면 이 칼이 닿아 플레이어가 대미지를 입는다", EditorStyles.miniLabel);
                DrawOpenActionEditorButton(template);
                return;
            }

            var feint = template.EnemyFeint;

            if (feint?.Clip == null)
            {
                EditorGUILayout.LabelField("견제 동작", "없음 — 표적이 된 뒤 임팩트까지 기본 Idle로 선다", EditorStyles.miniLabel);
                DrawOpenActionEditorButton(template);
                return;
            }

            float trim = feint.ResolvedDuration / feint.Speed;
            float window = ResolveFeintWindow(index, template);

            EditorGUILayout.LabelField("견제 동작",
                $"{feint.Clip.name} · 트림 {trim:0.00}s / 창 {window:0.00}s");

            if (window > 0f && trim > window)
            {
                EditorGUILayout.HelpBox(
                    $"클립({trim:0.00}s)이 이 엔트리의 창({window:0.00}s)보다 깁니다 — 배속으로 압축되거나 임팩트에서 잘립니다.\n" +
                    "트림을 줄이세요(0.8초 이하 권장).",
                    MessageType.Warning);
            }

            DrawOpenActionEditorButton(template);
        }

        private void DrawOpenActionEditorButton(Pattern template)
        {
            if (GUILayout.Button("Pattern Action Editor로 열기"))
                PatternActionEditorWindow.Open(template);
        }

        /// <summary>
        /// 이 엔트리의 견제 창 — 직전 엔트리가 끝나는 순간(= 표적이 되는 순간)부터 임팩트까지.
        /// 첫 엔트리는 직전이 없어 0을 돌려주고, 그때는 경고를 띄우지 않는다.
        /// </summary>
        private float ResolveFeintWindow(int index, Pattern template)
        {
            if (index <= 0 || index >= drafts.Count) return 0f;

            var prev = drafts[index - 1];
            var cur = drafts[index];
            if (prev.onsetTimes == null || prev.onsetTimes.Length == 0) return 0f;
            if (cur.onsetTimes == null || cur.onsetTimes.Length == 0) return 0f;

            float prevLast = prev.onsetTimes[prev.onsetTimes.Length - 1];
            float curLast = cur.onsetTimes[cur.onsetTimes.Length - 1];

            return curLast + GoodWindowApprox + template.ImpactOffset - prevLast;
        }

        private void Reassign(ChartEntryDraft draft)
        {
            var library = PatternTemplateLibrary.From(patternPool);
            var replacement = library.GetRandomTemplate(draft.onsetTimes.Length);
            if (replacement == null)
            {
                Debug.LogWarning($"[PatternChartWindow] 노드 {draft.onsetTimes.Length}개짜리 템플릿이 라이브러리에 없습니다.");
                return;
            }

            draft.template = replacement;
            RecomputeSpawnTimes(draft);
        }

        /// <summary>
        /// 엔트리에 템플릿을 손으로 배정한다.
        ///
        /// <para><b>노드 수가 적은 패턴은 거부하지 않고 엔트리를 쪼갠다.</b> 4노드 그룹에 2노드 패턴을 넣으면
        /// 앞 2노드가 이 패턴이 되고 남은 2노드는 <b>뒤에 새 엔트리로</b> 남아 또 배정할 수 있다 —
        /// 그게 "4노드 자리를 2노드 패턴 둘로 갈아 끼운다"이다. 예전에는 이 경우가 경고 한 줄로 막혀 있었다.</para>
        ///
        /// <para>반대로 <b>더 큰 패턴은 여전히 거부한다</b> — 뒤 엔트리를 삼켜 합치는 것은 온셋 그룹 경계를
        /// 넘는 일이라 분할과 대칭이 아니다(그건 재분석의 몫이다).</para>
        /// </summary>
        private void ManualAssign(int index, ChartEntryDraft draft, Pattern candidate)
        {
            if (candidate == null)
            {
                draft.template = null;
                draft.spawnTimes = null;
                return;
            }

            int want = RequiredOnsets(candidate);
            int have = draft.onsetTimes.Length;

            // 노드가 없는 패턴은 배정할 수 없다 — 갓 만든 빈 에셋이 이 경로로 들어온다.
            // 아래 분할이 '0개로 쪼개기'를 무시하고 지나가므로, 여기서 막지 않으면 노드 수가 어긋난 채 꽂힌다.
            if (want <= 0)
            {
                Debug.LogWarning($"[PatternChartWindow] '{candidate.name}'에 노드가 없습니다. " +
                                 "패턴 에셋의 Pattern Datas를 채운 뒤 배정하세요.");
                return;
            }

            // 1노트 패턴은 배정하지 않는다(docs/NoSingleNotePattern).
            if (IsSingleNote(candidate))
            {
                Debug.LogWarning($"[PatternChartWindow] '{candidate.name}'은 노드가 {want}개입니다. " +
                                 $"연타가 아닌 패턴은 {Pattern.MinNodeCount}개 이상이어야 배정할 수 있습니다.");
                return;
            }

            // 쪼갠 뒤 남는 뒤 조각이 1노트가 되는 배정도 막는다 — 그 조각에 배정할 패턴이 없다.
            if (!candidate.IsMash && have > want && have - want < Pattern.MinNodeCount)
            {
                Debug.LogWarning($"[PatternChartWindow] '{candidate.name}'({want}노드)을 이 그룹({have})에 넣으면 " +
                                 $"뒤에 {have - want}노트 엔트리가 남습니다. '아래와 합치기'로 크기를 맞추거나 다른 패턴을 고르세요.");
                return;
            }

            if (want > have)
            {
                string what = candidate.IsMash ? "연타가 요구하는 온셋(창 시작·끝) 2개" : $"노드 개수({want})";
                Debug.LogWarning($"[PatternChartWindow] '{candidate.name}'의 {what}가 이 그룹({have})보다 많습니다. " +
                                 "'아래와 합치기'로 뒤 엔트리를 흡수해 크기를 맞춘 뒤 배정하세요 — " +
                                 "합치기는 온셋 그룹 경계를 넘을 수 있어 자동으로 하지 않습니다.");
                return;
            }

            // ⚠ 연타는 쪼개지 않는다. 창은 '시작과 끝' 두 값이고 그 사이의 온셋은 판정에 안 쓰이므로,
            //   그룹이 크면 남는 온셋을 뒤로 떼어낼 게 아니라 <b>양 끝만 남기고 안쪽을 버려야</b> 한다
            //   — 쪼개면 버려질 온셋이 별도 엔트리로 살아나 채보에 빈 그룹이 생긴다.
            if (candidate.IsMash)
            {
                if (want < have) CollapseToMashWindow(draft);

                draft.template = candidate;
                RecomputeSpawnTimes(draft);
                return;
            }

            if (want < have) SplitDraft(index, want);

            draft.template = candidate;
            RecomputeSpawnTimes(draft);
        }

        /// <summary>
        /// 이 엔트리를 <b>연타 창(첫 온셋 ~ 마지막 온셋)으로 접는다</b> — 양 끝만 남기고 안쪽 온셋을 버린다.
        ///
        /// <para><b>왜 쪼개지 않는가</b>: 연타는 창 안의 온셋을 판정에 쓰지 않는다(어느 시각이든 유효타다).
        /// <see cref="SplitDraft"/>로 뒤를 떼어내면 그 온셋들이 <b>배정 안 된 빈 엔트리로 살아남아</b>
        /// 채보에 구멍이 생긴다. 연타에서 남는 온셋은 옮길 것이 아니라 <b>흡수될 것</b>이다.</para>
        ///
        /// <para>그래서 원래 그룹이 길수록 연타 창도 길어진다 — 음악이 정한 구간을 그대로 쓴다는 뜻이라
        /// 이 툴의 나머지 규율과 방향이 같다.</para>
        /// </summary>
        private static void CollapseToMashWindow(ChartEntryDraft draft)
        {
            int last = draft.onsetTimes.Length - 1;
            if (last < 1) return;

            draft.onsetTimes = new[] { draft.onsetTimes[0], draft.onsetTimes[last] };
            draft.exposureDurations = new[] { draft.exposureDurations[0], draft.exposureDurations[last] };
            draft.spawnTimes = null;   // 아래에서 다시 계산된다
        }

        /// <summary>
        /// <paramref name="index"/> 엔트리를 <paramref name="firstCount"/>개와 나머지로 <b>둘로 쪼갠다</b>.
        /// 남은 조각은 바로 뒤 엔트리로 삽입되고 템플릿은 비워진다(노드 수가 달라졌으므로).
        ///
        /// <para><b>앞 조각의 처치 지시는 꺼진다.</b> 쪼갠다는 것은 곧 "한 덩어리를 여러 타로 나눈다"이고,
        /// 그 중간 타에서 적이 죽으면 나머지 타가 새 적에게 간다 — 즉 쪼갠 결과는 자연히 사슬이다.
        /// 원래 cue(처치 지시 포함)는 <b>뒤 조각</b>이 물려받아 마무리가 된다.</para>
        /// </summary>
        private void SplitDraft(int index, int firstCount)
        {
            var draft = drafts[index];
            int have = draft.onsetTimes.Length;

            if (firstCount <= 0 || firstCount >= have) return;

            var tail = new ChartEntryDraft
            {
                template = null, // 노드 수가 달라졌다 — 다시 골라야 한다
                onsetTimes = draft.onsetTimes.Skip(firstCount).ToArray(),
                exposureDurations = draft.exposureDurations.Skip(firstCount).ToArray(),
                enemyCue = draft.enemyCue, // 마무리(처치 지시)는 뒤 조각이 물려받는다
                phrase = draft.phrase,     // 같은 악구를 쪼갠 것이다
            };

            draft.onsetTimes = draft.onsetTimes.Take(firstCount).ToArray();
            draft.exposureDurations = draft.exposureDurations.Take(firstCount).ToArray();
            draft.template = null;
            draft.enemyCue = CloneCue(draft.enemyCue);
            draft.enemyCue.killOnSuccess = false; // 앞 조각은 사슬 중간 타다

            RecomputeSpawnTimes(draft);
            RecomputeSpawnTimes(tail);
            drafts.Insert(index + 1, tail);

            // 인덱스를 키로 쓰는 상태는 삽입으로 통째로 밀린다. 되살리는 것보다 버리는 게 싸다.
            ClearIndexedState();
        }

        /// <summary>
        /// <paramref name="index"/> 엔트리와 <b>바로 다음 엔트리를 하나로 합친다</b>(<see cref="SplitDraft"/>의 역).
        /// 노드 수가 달라졌으므로 템플릿은 비워지고, 뒤 엔트리의 cue가 살아남는다(마무리는 언제나 뒤쪽이다).
        ///
        /// <para><b>원래 그룹 경계는 음악이 정했다</b>(<c>maxGroupGapBeats</c>). 큰 공백을 넘겨 합치면
        /// 쉬는 구간을 가로지르는 패턴이 되므로 그때는 경고한다 — 막지는 않는다(의도한 저작일 수 있다).</para>
        /// </summary>
        private void MergeWithNext(int index)
        {
            if (index < 0 || index + 1 >= drafts.Count) return;

            var head = drafts[index];
            var tail = drafts[index + 1];

            float gap = tail.onsetTimes[0] - head.onsetTimes[^1];

            // 악구를 알면 악구로 판정한다 — 낮은 레벨에서는 같은 악구 안에서도 간격이 갭을 넘는 것이 정상이다(docs/ChartDensity D14).
            if (head.phrase >= 0 && tail.phrase >= 0)
            {
                if (head.phrase != tail.phrase)
                {
                    Debug.LogWarning($"[PatternChartWindow] 엔트리 {index}와 {index + 1}은 다른 악구입니다(간격 {gap:F2}초). " +
                                     "쉬는 구간을 가로지르는 패턴이 됩니다.");
                }
            }
            else
            {
                var grid = BuildGrid();
                float threshold = grid.GridInterval * (OnsetGrouper.GapSteps(CurrentSubdivision(), maxGroupGapBeats) + 1);
                if (gap > threshold)
                {
                    Debug.LogWarning($"[PatternChartWindow] 엔트리 {index}와 {index + 1} 사이 간격이 {gap:F2}초로 " +
                                     $"그룹 경계({threshold:F2}초)보다 넓습니다. 쉬는 구간을 가로지르는 패턴이 됩니다.");
                }
            }

            head.onsetTimes = head.onsetTimes.Concat(tail.onsetTimes).ToArray();
            head.exposureDurations = head.exposureDurations.Concat(tail.exposureDurations).ToArray();
            head.template = null;      // 노드 수가 달라졌다 — 다시 골라야 한다
            head.enemyCue = tail.enemyCue;

            drafts.RemoveAt(index + 1);
            RecomputeSpawnTimes(head);
            ClearIndexedState();
        }

        /// <summary>
        /// <b>배정되지 않은 이웃끼리 합친다.</b> 청킹이 남긴 자투리(풀에 그 노드 수의 패턴이 없어 빈 엔트리)를
        /// 연속 구간 단위로 하나로 모으고, 합친 크기에 맞는 템플릿이 있으면 바로 배정한다.
        ///
        /// <para>배정된 엔트리는 경계로 남는다 — 이미 저작된 것을 삼키지 않는다.</para>
        /// </summary>
        private void MergeUnassigned()
        {
            var library = PatternTemplateLibrary.From(patternPool);
            int merged = 0, assigned = 0;

            for (int i = 0; i < drafts.Count; i++)
            {
                if (drafts[i].template != null) continue;

                // 이 엔트리에서 시작하는 미배정 연속 구간을 통째로 끌어당긴다.
                while (i + 1 < drafts.Count && drafts[i + 1].template == null)
                {
                    MergeWithNext(i);
                    merged++;
                }

                var fit = library.GetNextTemplate(drafts[i].onsetTimes.Length);
                if (fit != null)
                {
                    drafts[i].template = fit;
                    RecomputeSpawnTimes(drafts[i]);
                    assigned++;
                }
            }

            Debug.Log($"[PatternChartWindow] 미배정 병합: {merged}건 합침, 그중 {assigned}개 엔트리에 템플릿 배정됨.");
        }

        /// <summary>
        /// <paramref name="start"/>부터 <paramref name="length"/>개를 <b>한 사슬로</b> 묶는다 —
        /// 앞의 것들은 처치 지시를 끄고 마지막 하나만 켠다. 나머지 엔트리는 건드리지 않는다.
        ///
        /// <para>전체 일괄(<see cref="ApplyChainLength"/>)과 달리 <b>구간만</b> 바꾼다. 사슬은 곡의 특정
        /// 구간(클라이맥스 등)에만 넣고 싶은 저작 대상이라, 전곡에 같은 주기를 까는 것으로는 표현할 수 없다.</para>
        /// </summary>
        private void ApplyChainAt(int start, int length)
        {
            for (int i = start; i < start + length && i < drafts.Count; i++)
                SetKill(drafts[i], i == start + length - 1);
        }

        private void DrawSaveButton()
        {
            bool hasUnassigned = drafts.Any(d => d.template == null);
            bool canSave = !hasUnassigned;

            using (new EditorGUI.DisabledScope(!canSave))
            {
                if (GUILayout.Button(existingChart != null ? "저장 (기존 SongChart 덮어쓰기)" : "저장 (새 SongChart 생성)"))
                    Save();
            }

            if (hasUnassigned)
                EditorGUILayout.HelpBox("배정되지 않은 그룹이 있습니다. 저장하려면 모든 그룹에 템플릿을 배정하세요.", MessageType.Error);
        }

        private void Save()
        {
            // 스폰 시각은 '굽는 시점의 계산값 스냅샷'이라 낡을 수 있다. 저장 직전에 전부 다시 계산한다.
            // 노드 수와 온셋 수가 어긋난 그룹은 여기서도 null로 남고, 아래에서 몇 번 그룹인지 찍고 저장을 중단한다.
            foreach (var d in drafts) RecomputeSpawnTimes(d);

            var invalid = drafts.FindIndex(d => d.spawnTimes == null);
            if (invalid >= 0)
            {
                Debug.LogError($"[PatternChartWindow] {invalid}번 그룹의 스폰 시각을 계산하지 못했습니다 " +
                               "(템플릿 또는 씬 PatternHandler 확인). 저장하지 않았습니다.");
                return;
            }

            // 지금까지 음악이 공짜로 보장해 줬던 것들을 여기서 강제한다(§9 재시도·§3 겹침의 전제).
            if (!ValidateForSave()) return;

            var entries = drafts.Select(d => new SongChartEntry
            {
                template = d.template,
                onsetTimes = (float[])d.onsetTimes.Clone(),
                exposureDurations = (float[])d.exposureDurations.Clone(),
                spawnTimes = (float[])d.spawnTimes.Clone(),
                enemyCue = CloneCue(d.enemyCue),
            }).ToArray();

            SongChart target = existingChart;
            bool isNew = target == null;
            if (isNew)
                target = CreateInstance<SongChart>();

            Undo.RecordObject(target, "Save Song Chart");
            target.song = clip;
            target.intro = introClip;
            target.level = level;
            target.bpm = bpm;
            target.beatOffset = beatOffset;
            target.beatsPerBar = Mathf.Max(beatsPerBar, 1);
            target.authoredWith = mode;
            target.patternPool = patternPool.Where(p => p != null).ToArray();
            target.entries = entries;

            if (isNew)
            {
                string defaultFolder = "Assets/04. Datas/Song";
                if (!AssetDatabase.IsValidFolder(defaultFolder))
                {
                    if (!AssetDatabase.IsValidFolder("Assets/04. Datas"))
                        AssetDatabase.CreateFolder("Assets", "04. Datas");
                    AssetDatabase.CreateFolder("Assets/04. Datas", "Song");
                }
                string songName = clip != null ? clip.name : "SongChart";
                string defaultName = $"{songName}_Lv{level}";
                string path = EditorUtility.SaveFilePanelInProject("SongChart 저장", defaultName, "asset", "SongChart를 저장할 위치를 선택하세요.", defaultFolder);
                if (string.IsNullOrEmpty(path)) return;

                AssetDatabase.CreateAsset(target, path);
                existingChart = target;
            }
            else
            {
                EditorUtility.SetDirty(target);
            }

            AssetDatabase.SaveAssets();
        }
    }
}
