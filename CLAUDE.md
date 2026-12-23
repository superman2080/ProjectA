# ProjectA - 리듬액션게임

## 게임 개요
리듬액션게임. 화면 중하단 **레인 가운데에 지금 눌러야 할 숫자(1~9)**가 뜨고 양옆에서 **포커스 링(다가오는 표시)**이 다가와, 닿는 순간 그 **숫자키**를 눌러 벤다. 키마다 칼이 끝나는 방향이 정해진 베기가 나간다(§1-1).

전체 흐름: **곡 선택 → 채보(SongChart) 재생 → 패턴이 순차적으로 투입되며 포커스 링이 레인 가운데로 다가옴 → 플레이어가 타이밍에 맞춰 키 입력(정타/변칙타) → 판정(Perfect/Good/Miss) → 키 베기·적 체력·이펙트 연출.**

데이터 흐름 한 눈에:
```
SongSelectManager ─(GameSession.SelectedChart)→ ChartPlayer ─(SetPattern)→ PatternHandler
                                                                              │
                          ┌───────────────────────────────────────────────────┤ (이벤트 발행)
                          ▼                       ▼                            ▼
                   EffectManager          CharacterActionPlayer          FocusRingView(레인)
                   (판정/완성 이펙트)        (베기/피격 애니메이션)         (Pool로 재사용)
```

## 폴더 구조

```
Assets/
├── 01. Scenes/
│   ├── BattleScene.unity           # 메인 게임플레이 씬 (구 DefaultScene — 오래된 문서는 옛 이름으로 부른다)
│   ├── CombatRig.unity             # 탐색 씬에 가산으로 올리는 전투 일습 + 플레이어(§18)
│   ├── Explore_Stage1.unity        # 탐색 씬(스테이지 1, §18)
│   ├── Explore_Tutorial.unity      # 튜토리얼 귀갓길 · 술집 「拍子」 · 새벽 거절(탐색, docs/TutorialScenario/Scenario_ExploreTutorial.md)
│   ├── Tutorial.unity              # 튜토리얼(판정 창이 넓다, §2)
│   ├── SongSelectScene.unity       # 곡 선택 씬(FreePlay 전용, §9)
│   ├── KeySlashTest.unity          # 키 베기 테스트 벤치(KeySlashTestBench)
│   └── Explore_GizmoTest.unity     # 탐색 기즈모 확인용
├── 02. Scripts/
│   ├── Input/
│   │   ├── InputHandler.cs          # 키보드 1~9 → 인덱스(0~8). 판정 입력 OnKeyPressed / 탐색 OnExploreKeyPressed
│   │   └── IngameInputs.cs          # Input System 자동생성 래퍼 (수정 금지)
│   ├── Pattern/
│   │   ├── Pattern.cs               # SO - 패턴 '모양 원본'(+NodeType, PatternData)
│   │   ├── ActivePattern.cs         # 재생 중 패턴 하나의 런타임 상태
│   │   ├── PatternQueuedInfo.cs     # 큐 투입 페이로드(§7-4)
│   │   ├── JudgeTargetInfo.cs       # 판정 대상 승계 페이로드(§6)
│   │   ├── PatternCompletionInfo.cs # 패턴 완료 페이로드(struct)
│   │   ├── PatternInfoExtensions.cs # 세 페이로드 공통 ImpactTime()
│   │   ├── NodeJudgedInfo.cs        # 노드 판정 페이로드(어느 패턴의 몇 번째 노드)
│   │   ├── MashHitInfo.cs           # 연타 타격 페이로드(§2-1)
│   │   ├── ExchangeCueInfo.cs       # 합 시작 신호 페이로드(입력/대체 재생 · 밀림 짝 번호)
│   │   ├── ExchangeMissSet.cs       # SO - 밀림 짝 목록
│   │   ├── BeatClipLibrary.cs       # SO - 박 클립 라이브러리(+ BeatClipRole · BeatClipEntry, §6-2)
│   │   ├── EffectLibrary.cs         # SO - 이펙트 라이브러리(§7-4)
│   │   ├── KeySlashSet.cs           # SO - 키 1~9의 베기 변주(플레이어·적 클립 + 절단면, §1-1)
│   │   ├── KeySlashInfo.cs          # 키 입력 페이로드(정타/변칙타/헛손질/연타/예정 + BPM·다음 노트 시각)
│   │   ├── KeySlashPlayback.cs      # 키 베기 구간·배속 — 플레이어와 적 반응이 같이 부른다
│   │   ├── Core/                    # 순수 계산(asmdef): ClipAlignment · ClipSequence · BeatClip · DuelGap · EngageSlots
│   │   │                            #   NodeJudge(판정 창 · 키 일치) · JudgementResult(Perfect/Good/Miss)
│   │   │                            #   ExchangePlayback · MissPairPicker · ExchangeMissPair · MashStrike · ComboRules
│   │   │                            #   DuetTimeline · PatternEffectCue · SlashPath(검 경로, 툴 전용)
│   │   ├── Editor/                  # PatternEditor(인스펙터) · BeatClipToolWindow · BeatClipAssign · BeatClipSync
│   │   │                            #   KeySlashToolWindow · ClipMarkPreview · ExchangeMissSetEditor
│   │   └── Tests/                   # Core 유닛테스트(asmdef)
│   ├── UI/
│   │   ├── PatternHandler.cs        # 패턴인풋 전체 관리(판정·큐·링 스폰의 중심 허브)
│   │   ├── Debug/JudgeRegressionRecorder.cs # 판정 회귀 기록(에디터 전용, §8)
│   │   ├── FocusRingView.cs         # 포커스 링 뷰 — 레인 양옆에서 다가오는 표시 한 쌍(IPoolable, 임시 구현)
│   │   ├── KeyLaneView.cs           # 레인 가운데 숫자 + 베어짐·쉐이크 반응(§4)
│   │   ├── KeyLaneCutPiece.cs       # 베어짐 조각 하나(회전 stencil Mask 반쪽 둘)
│   │   ├── PauseDirector.cs         # 일시정지 · 포기의 유일 관리 지점(§16)
│   │   ├── DodgePointView.cs        # 기습 회피 입력 지점 — 화면 우하단 고정(§11-8)
│   │   ├── ScoreHudView.cs          # 점수·콤보 HUD(순수 표시, §12)
│   │   ├── ComboPostFxView.cs       # 콤보 단계 포스트FX 볼륨 웨이트(§12)
│   │   ├── PlayerHealthBarView.cs   # 목숨 HUD(§18, CombatRig)
│   │   ├── DialogUI.cs              # 대사 창 + DialogData(정적 Instance, §15) — 프리팹 `03. Prefabs/UI/DialogBox`
│   │   ├── DialogSpeakerStyle.cs    # SO - 화자 이름 → 이름표 색(docs/DialogRestyle)
│   │   ├── FontLibrary.cs           # SO - 폰트 역할(FontRole) → 폰트, `Resources/FontLibrary` 하나(§4-1)
│   │   ├── FontRoleBinding.cs       # TMP 텍스트의 폰트 역할(§4-1)
│   │   ├── DocumentContent.cs       # SO - 문서 문면(사진 + 칸별 문자열 키, §15)
│   │   ├── DocumentSheetView.cs     # 문서 종이 한 장 그리기(프리팹 Doc_FaxSheet 루트)
│   │   ├── CombatBarkView.cs        # 전투 대사 창(오른쪽, 3칸 · 최소 1초) + BarkLine · CombatBarkEntry(칸, §15)
│   │   ├── ScreenFader.cs           # 씬 전환 검은 화면 + 로딩 링(Managers 안, §9-1)
│   │   ├── TutorialDirector.cs      # 튜토리얼 씬 글루(무대 준비 · 제자리 달리기 · 첫 노드 슬로우)
│   │   ├── TutorialHighlightView.cs # 튜토리얼 강조 링 + 한 줄 설명
│   │   ├── DocumentView.cs          # 문서 한 장 보여 주기 · 반으로 찢기(정적 Instance, §15)
│   │   └── Editor/PatternHandlerEditor.cs # 디버그 입력 커스텀 인스펙터(§8)
│   ├── Localization/                # 로컬라이징(§4-2): L10n(테이블 창구) · GameProgressLocaleSelector · Editor/LocalizationTableCheck
│   ├── SequenceSystem/              # 대사·브리핑·컷신을 에셋으로 저작·재생(§15)
│   │   ├── SequenceAsset.cs         # SO - 시퀀스 정의(씬 참조 0개)
│   │   ├── SequenceRunner.cs        # 씬에서 실행 + 씬 오브젝트 배선
│   │   ├── SequenceStep.cs          # 스텝 추상 베이스([SerializeReference])
│   │   ├── SequenceBindings.cs      # 슬롯 이름 → 씬 오브젝트
│   │   ├── SequenceSlotAttribute.cs # 슬롯 이름 문자열 표시(드롭다운)
│   │   ├── SequenceContext.cs       # 스텝이 씬 세계에 닿는 유일한 통로
│   │   ├── SequenceZoneTrigger.cs   # 자리를 지나면 시퀀스 재생(onceFlag, §9) · requireInteract면 E로(머리 위 키캡)
│   │   ├── Steps/                   # Wait · MoveTo · Dialog · Bark · WaitFlag · WaitInput · Timeline · LoadScene · ScreenFade
│   │   │                            #   CameraShot · Highlight · SetActive · Unlock · PatternDrill · TutorialCue · AudioFade · Document
│   │   └── Editor/                  # 씬 뷰 핸들 저작(SequenceRunnerEditor) + 슬롯 드롭다운
│   ├── StateMachine/                # 평평한 FSM(IState·StateBase·StateMachine) — ⚠ 현재 사용처 0
│   ├── ChartGen/                    # 채보 데이터·재생·굽기
│   │   ├── SongChart.cs             # SO - 곡+채보 데이터(intro 포함, §5)
│   │   ├── ChartPlayer.cs           # 채보 시계 + 진행/잔여 삽입/종료의 주인(§16)
│   │   ├── StageMode.cs             # enum: Loop/Linear — 종료·loop를 같이 정한다(§16)
│   │   ├── ChartAuthoring.cs        # enum: Linear/Loop — 저작 방식(툴 전용)
│   │   ├── Core/                    # 분석 코어(asmdef): OnsetDetector · BeatGrid · OnsetGrouper · OnsetPhraser
│   │   │                            #   OnsetThinner · OnsetChunkSplitter · ChartDensity · IntroLoopTime
│   │   ├── Editor/                  # PatternChartWindow(.Loop.cs = 마디 격자) · PatternTemplateLibrary · SingleNoteMigration(1회성)
│   │   └── Tests/                   # 코어 유닛테스트(asmdef)
│   ├── Character/
│   │   ├── CharacterActionPlayer.cs # 키 베기·결정타·피격 애니메이션 + 복귀
│   │   ├── PlayerCombatMover.cs     # 결투 이동·회전·거리 커브 구동(§11-9)
│   │   ├── PlayerExploreMover.cs    # 탐색 3인칭 이동 · 걷기/대시 · 납도(§18)
│   │   ├── PlayerModeDirector.cs    # 플레이어 모드 유일 관리 지점 — 위치의 주인이 하나임을 보장
│   │   ├── WeaponHolder.cs          # 칼·칼집 자세(전투/납도, docs/WeaponSheathe)
│   │   ├── CutsceneDouble.cs        # 컷신 대역 ↔ 진짜 플레이어 숨기기·넘겨주기(Timeline Activation, §15)
│   │   ├── DialogActor.cs           # 대화 배우 — 자기 줄엔 제스처, 남의 줄엔 대기(§6-4)
│   │   ├── DialogFace.cs            # 대화 배우의 표정 · 입 움직임(§6-6)
│   │   ├── FaceExpressionTable.cs   # SO - 표정 이름 → 감정 세기(§6-6)
│   │   ├── PleaHandIK.cs            # 주저앉은 대화 배우의 두 손을 대상 쪽으로 뻗는 IK(튜토리얼 오노 구걸)
│   │   ├── HandGrab/                # 컷신 대역 손 집기(§6-3): HandGrabRig · IGrabbable(+HandContact) · GrabPoint · HandGrabTrack(+Marker)
│   │   ├── VrmAutoBlink.cs          # VRM 눈 자동 깜빡임
│   │   ├── SpringCenterLag.cs       # VRM 스프링 본 Center 지연
│   │   ├── KiraExpressionTest.cs    # VRM 표정 테스트(디버그)
│   │   ├── KeySlashTestBench.cs     # KeySlashTest 씬 벤치(채보·판정 없이 키 베기)
│   │   └── Editor/                  # PatternActionEditorWindow(3 동작) · SlashPathWindow(+.Combo) · SlashPathAnalyzer · ComboFinder
│   │                                #   WeaponBoneBaker(+Window) · WeaponSheatheBaker · CoatLegWeightBaker(Kira 코트 웨이트) · OgataCoatWeightBaker(오가타 코트 어깨 · 소매를 팔 뼈로) · OgataJawWeightBaker(오가타 턱을 neck → head로) · FaceShapeBaker(얼굴 셰이프, §6-6)
│   ├── Slice/                       # 절단(연출 전용)
│   │   ├── SliceSet.cs              # SO - 굽기 산출물(원본+조각 프리팹 N개+절단 평면)
│   │   ├── SliceTargetDirector.cs   # 표적 유일 관리 지점(예약·확정·풀링)
│   │   ├── SliceTargetView.cs       # 표적 하나의 −Z 이동 / 절단 / 소멸
│   │   ├── SlicePiece.cs            # 조각 하나의 운동(물리 없이 닫힌 식)
│   │   ├── CorpseView.cs            # 시체(스켈레톤 사본) · 절단면 출혈(§11-3)
│   │   ├── Core/                    # MeshSliceBaker · SliceMatch(평면 근접도) · SliceGeometry(asmdef)
│   │   ├── Editor/                  # MeshSliceBakerWindow(+.KeySlash — 키 세트 절단면 굽기)
│   │   └── Tests/                   # 절단 코어 유닛테스트(asmdef)
│   ├── Camera/
│   │   ├── CameraDirector.cs        # 유일 관리 지점 — 쉐이크 · 펀치 · 프레이밍(TargetGroup) · 인트로(스플라인)
│   │   ├── CameraCueCatalog.cs      # CameraTrigger enum + CameraCueEntry
│   │   └── DialogShotSwitcher.cs    # 대사 줄마다 vcam 바꾸기(화자 · 표정 → 샷, DialogUI.LineStarted)
│   ├── Enemy/                       # 무쌍 전투(무대 · 상대 배정 · 처치 · 체력)
│   │   ├── EnemyDirector.cs         # 유일 관리 지점(무대 배치·표적 선택·결투 계획·처치)
│   │   ├── EnemyDirector.Explore.cs # 탐색 교전 경로(§18)
│   │   ├── EnemyDirector.Recycle.cs # 시체·파편·디졸브 회수와 조각 예산
│   │   ├── EnemyDirector.Gizmos.cs  # 씬 뷰 기즈모(에디터 전용)
│   │   ├── EnemyView.cs             # 적 하나의 이동/클립/사망
│   │   ├── EnemyDefinition.cs       # 적 종류(프리팹 + DeathSliceSet들)
│   │   ├── EnemyCue.cs              # Attacker enum + 채보 엔트리의 전투 지시
│   │   ├── EnemyHealthInfo.cs       # 체력 변화 페이로드(§11-12)
│   │   ├── EnemyHealthBarView.cs    # 적 머리 위 체력 바(월드 공간 UI, §11-12)
│   │   ├── DodgeDirector.cs         # 기습·회피의 유일 관리 지점(§11-8)
│   │   ├── Core/                    # EnemyRing(배치·선택) · ResidualSplit(잔여 나누기) · ExploreBoutSequencer(탐색 교전 순서) — asmdef
│   │   └── Tests/                   # Core 유닛테스트(asmdef)
│   ├── Explore/                     # 탐색 전투(§18) — 적 배치·프로필·교전 진행·체크포인트
│   │   ├── ExploreEnemyProfile.cs   # SO - 적 종류의 패턴 목록(공격/적 공격) · 박 간격
│   │   ├── ExploreEnemy.cs          # 탐색 씬의 적 하나(제자리/순찰 · 시야 · 사거리 · 전투 구역)
│   │   ├── ExploreCombatDirector.cs # 탐색 교전의 유일 관리 지점(리그에 하나)
│   │   ├── ExploreCheckpoint.cs     # 체크포인트 트리거
│   │   ├── ExploreSceneDirector.cs  # 탐색 씬 진행(체크포인트·사망 재시작·재생성·처치 기록)
│   │   └── ExploreWalkArea.cs       # 탐색 걷기 영역(박스 합) — 씬에 있으면 그 안에서만 움직인다
│   ├── Encounter/                   # 탐색 ↔ 전투 씬 오가기(§9)
│   │   ├── Encounter.cs             # 무대 하나(+ EncounterState: Locked/Fresh/Retry/Done)
│   │   ├── EncounterDirector.cs     # 탐색 → 전투 진입의 유일 지점
│   │   ├── BattleSceneBootstrap.cs  # 전투 씬 시작·종료(배경 가산 로드 · 등급 기록 · 포기)
│   │   └── ExploreSceneBootstrap.cs # 탐색 씬 시작(복귀 위치 · CombatRig 가산 로드 · 페이드)
│   ├── Effect/
│   │   ├── EffectManager.cs         # Canvas 이펙트 유일 관리 지점(PatternHandler 이벤트 구독)
│   │   ├── EffectCatalog.cs         # EffectTrigger enum + EffectEntry
│   │   ├── CanvasEffectView.cs      # 개별 이펙트 뷰(Canvas·월드 공용)
│   │   ├── CanvasEffectPool.cs      # CanvasEffectView 전용 풀(§10)
│   │   ├── PatternEffectDirector.cs # 패턴 월드 이펙트 유일 관리 지점(§7-4)
│   │   ├── BladePath.cs             # 칼날 위 한 점을 비율로 집기(§7-4)
│   │   ├── FinaleSilhouetteDirector.cs # 마무리 실루엣(§14)
│   │   ├── RiftController.cs        # 균열 연출(§11-11)
│   │   ├── SfxManager.cs            # 효과음 재생(카탈로그 + AudioSource 풀)
│   │   ├── SfxCatalog.cs            # SfxTrigger → 클립
│   │   ├── AmbientEffectController.cs # 배경 앰비언트 강도 조절
│   │   ├── AutoDestroyParticle.cs   # 재생 끝난 파티클 파괴/비활성
│   │   └── Editor/                  # PatternEffectWindow(5 이펙트, +.Library 팔레트)
│   ├── HitStop/HitStopDirector.cs   # 히트스톱 유일 관리 지점(§7-3)
│   ├── Score/
│   │   ├── ScoreDirector.cs         # 채점 유일 관리 지점(§12)
│   │   ├── Core/                    # ScoreMath · ScoreResult · KanjiNumeral(한자 수사)(asmdef)
│   │   └── Tests/                   # 채점 코어 유닛테스트(asmdef)
│   ├── Audio/
│   │   ├── SoundManager.cs          # SfxTrigger 요청만 받는 싱글톤(게임플레이를 모른다)
│   │   ├── MusicPlayerBase.cs       # 음악 재생 공통부(VolumeFactor, §16)
│   │   └── MusicPlayer.cs           # 탐색 BGM 루프 + NextBeatTime(§18)
│   ├── ArtDirection/Editor/         # ArtDirectionData(아트 디렉션 JSON 창구) · ArtSceneCheck(장면 검사 메뉴, §13)
│   ├── Props/Editor/                # 배경 프롭·스테이지 배치 에디터 툴(§13, 에디터 전용)
│   ├── ShotStudio/Editor/           # Character Shot Studio(§19): 창 · ShotPoser(캡처) · ShotWebUiClient · ShotGenerator · 데이터
│   ├── Studio/Editor/               # Pattern Studio(§17): PatternStudioWindow · StudioPanel · StudioChecks
│   │                                #   ClipMarkEditor · ComboCutPanel(4 절단) · PatternNodeEditing(노드 편집)
│   ├── Pool/
│   │   ├── Pool.cs                  # PoolKey 기반 오브젝트 풀(Singleton)
│   │   └── IPoolable.cs             # OnSpawn/OnDespawn 인터페이스
│   ├── Util/
│   │   ├── Singleton.cs             # MonoBehaviour 싱글톤 베이스
│   │   ├── ManagerRoot.cs           # Managers 프리팹 루트 싱글톤(§10)
│   │   ├── PrefabPool.cs            # 프리팹별 인스턴스 풀(순수 C#, §10)
│   │   ├── DissolveSwap.cs          # 소멸/등장 머티리얼 갈아끼우기(§11-11)
│   │   └── Editor/EditorRunInBackground.cs # 에디터 플레이 중 포커스를 잃어도 계속 실행
│   ├── GameSession.cs               # 씬 간 SelectedChart·복귀 정보 전달(DontDestroyOnLoad 싱글톤)
│   ├── GameProgress.cs              # 진행도(자리별 최고 등급 + 플래그) — PlayerPrefs 창구는 여기 하나(§9)
│   ├── SceneTransition.cs           # 씬 전환의 유일 관리 지점(§9-1)
│   ├── PlayerHealth.cs              # 목숨(§7-6)
│   └── SongSelectManager.cs         # 곡 선택 → GameSession 등록 → 씬 전환
├── 03. Prefabs/
│   ├── Player_KiraGirl.prefab       # 플레이어(Kira_Girl.vrm 바리언트, §6 칼 소켓)
│   ├── Char_School_Katana_FullBody-Magica cloth2.prefab # 옛 플레이어 — 에디터 툴 기본값·비교용
│   ├── Enemy_Samurai_Male.prefab    # 적
│   ├── Stage1Enemy/                 # 스테이지 1 적
│   ├── Managers.prefab              # 씬을 넘는 매니저 묶음(§10)
│   ├── FocusRing.prefab             # 포커스 링
│   ├── Effects/                     # 슬래시·임팩트·혈흔 VFX
│   ├── UI/                          # EnemyHealthBar 등
│   ├── StoryProps/                  # 배경 프롭 낱개 프리팹(툴 산출물, §13)
│   └── Target_TatamiRoll*.prefab    # 표적
├── 04. Datas/
│   ├── ArtDirection/                # ArtDirection.json — 아트 디렉션 데이터 사본(팔레트 · 검사 기준 · 프롬프트 블록)
│   ├── Patterns/Templates/          # Pattern 에셋(모양 원본, Combos/ 포함)
│   ├── Song/                        # SongChart 에셋
│   ├── KeySlash/                    # KeySlashSet
│   ├── BeatClips/                   # BeatClipLibrary · DefaultExchangeMissSet
│   ├── Effects/                     # EffectLibrary
│   ├── EnemyDefinitions/            # EnemyDefinition
│   ├── ExploreEnemies/              # ExploreEnemyProfile
│   ├── Slice/                       # SliceSet 굽기 산출물(각도별 · 콤보 _ComboAll/_ComboLast)
│   ├── Sequences/{Stage}/           # SequenceAsset(§15)
│   └── Timeline/                    # Timeline 에셋(TutorialCut · TL_Tutorial_GarageDrop + Drop_Path)
├── 05. Animations/ · 06. Models/ · 06. Sprites/ · 07. Materials/ · 09. Fonts/ · 10. Sounds/
├── Shaders/ · Settings/             # 셰이더 · URP 렌더러·볼륨 프로필
└── 99. External Assets/
docs/                                # (저장소 루트) Research/Plan 설계 문서(주제별) + !Guides(사용 가이드) + StoryRevenge(서사)
```

---

## 섹션 위치 — 폴더별 CLAUDE.md

이 파일에는 전 시스템이 기대는 규칙만 남기고, 나머지는 **그 코드가 있는 폴더의 `CLAUDE.md`**로 옮겼다(그 폴더 파일을 읽을 때 자동으로 함께 읽힌다). § 번호는 그대로이므로 본문의 `§N` 참조는 아래 표로 찾는다. **새 시스템 규칙도 그 코드 폴더의 `CLAUDE.md`에 적고 이 표에 한 줄 더한다.** 지금 동작만 적는다 — 경위·폐기된 설계는 `docs/{주제}/`에 둔다.

| § | 주제 | 위치 |
|---|---|---|
| 1 · 1-1 · 2 · 3 · 7-6 · 10 · 13 | 패턴인풋 · 키 베기 · 판정 · 패턴 데이터 · 목숨 · 인프라 · 서사 | 이 파일 |
| 2-1 · 4 · 4-1 · 4-2 · 8 | 연타 · 포커스 링 · 폰트 · 로컬라이징 · 디버그 입력 | `Assets/02. Scripts/UI/CLAUDE.md` |
| 5 · 16 | 채보 · 진행과 종료 | `Assets/02. Scripts/ChartGen/CLAUDE.md` |
| 6 · 6-1 · 6-2 · 6-3 · 6-4 · 6-5 · 6-6 | 캐릭터 액션 · 합 · 박 클립 라이브러리 · 손 집기 · 대화 배우 · 눈 깜빡임 · 대화 얼굴 | `Assets/02. Scripts/Character/CLAUDE.md` |
| 7 · 7-4 · 14 | Canvas 이펙트 · 패턴 월드 이펙트 · 마무리 실루엣 | `Assets/02. Scripts/Effect/CLAUDE.md` |
| 7-1 · 7-2 · 7-5 | 카메라 | `Assets/02. Scripts/Camera/CLAUDE.md` |
| 7-3 · 7-3-1 | 히트스톱 | `Assets/02. Scripts/HitStop/CLAUDE.md` |
| 9 · 9-1 | 탐색/전투 씬 분리 · 씬 전환 | `Assets/02. Scripts/Encounter/CLAUDE.md` |
| 11 · 11-3 | 절단 · 적 사망 클립 | `Assets/02. Scripts/Slice/CLAUDE.md` |
| 11-1 · 11-2 · 11-4 ~ 11-12 | 상대 배정 · 무대 · 견제 · 사슬 · 무대의 적 · 상체 · 기습 · 거리 커브 · 상호 공격 · 균열 등장 · 체력 | `Assets/02. Scripts/Enemy/CLAUDE.md` |
| 12 | 점수 · 콤보 | `Assets/02. Scripts/Score/CLAUDE.md` |
| 12-1 | 필름 룩 | `Assets/Shaders/CLAUDE.md` |
| 15 | 시퀀스 | `Assets/02. Scripts/SequenceSystem/CLAUDE.md` |
| 17 | Pattern Studio | `Assets/02. Scripts/Studio/CLAUDE.md` |
| 18 | 탐색 전투 | `Assets/02. Scripts/Explore/CLAUDE.md` |
| 19 | Character Shot Studio(일러스트 · 대사 초상 생성, 에디터 전용) | `Assets/02. Scripts/ShotStudio/CLAUDE.md` |

### 공통 규칙 (모든 시스템)
- **시스템마다 유일 관리 지점이 하나다**(`…Director`/`…Manager`). 연출·채점은 `PatternHandler`·`EnemyDirector`의 기존 이벤트만 구독해 붙이고 `PatternHandler`를 그것을 위해 고치지 않는다. 배선이 비면 조용히 비활성된다.
- **임팩트 시각은 `info.ImpactTime()`(= `Deadline + Pattern.ImpactOffset`) 하나다** — 칼·절단·사망 클립·카메라·히트스톱·임팩트음이 전부 이 시각에 자기 임팩트 프레임을 맞춘다(§6). 식을 손으로 다시 조립하지 않는다.
- **⚠ `Time.timeScale`은 판정이 남아 있고 오디오가 흐르는 동안 못 쓴다**(채보는 오디오 시계라 어긋남이 영구 누적된다). 예외는 둘뿐 — 마무리 실루엣(§14, 판정이 끝남)과 일시정지(§16, 오디오도 멈춤). 히트스톱은 Animator 배속으로 멈춘다(§7-3).
- **⚠ 위치는 `transform.position` 대입으로 움직인다**(물리 아님) — 도착 시각 계약(§6)이 그것에 기댄다. 주인이 하나여야 한다(§11-2 · `PlayerModeDirector`).
- **풀에서 나온 오브젝트는 반납 때(`ResetState`·`OnDespawn`) 바꾼 것을 전부 되돌린다** — 안 그러면 다음 대여가 그 상태를 물려받는다.
- **⚠ enum 서수가 직렬화 키인 곳이 있다** — 새 값은 끝에 붙인다.

---

## 핵심 시스템

### 1. 패턴인풋 — 키 1~9 + 화면 하단 레인
- **입력은 키보드 1~9 하나다**(`InputHandler.OnKeyPressed` → `PatternHandler.HandleKey`). 인덱스는 0~8(키 1 = 0). 마우스·획 긋기·화면 중앙 노브는 없다(docs/KeySlashCombat).
- **한 패턴에 같은 키가 다시 나올 수 있다**(`Pattern(1, 5, 1)`). 링은 `(owner, position)`으로 회수하므로 같은 자리 링이 둘이어도 맞는 것만 사라진다. 노출보다 촘촘한 반복은 굽기 툴이 **경고**한다.
- **포커스 링은 화면 중하단 고정 레인에 뜬다**(docs/FocusRingLane) — 자리 = 씬 오브젝트 `LaneCenter`(`PatternHandler.laneCenter`, 루트 Canvas 직속, 앵커 높이 = 화면 22% — `focusRingParent`는 1400 정사각형이라 그 밑에 두면 비율이 틀어진다). 적·카메라와 무관하다. 레인은 둘로 이뤄진다(§4):
  - **가운데 숫자**(`KeyLaneView`) = 판정 대상의 현재 노드 키(연타면 남은 타수). 노드가 판정·넘김될 때까지 남는다.
  - **다가오는 표시 한 쌍**(`FocusRingView`) = 노드마다, 양옆에서 등속으로 다가와 정각에 숫자 테두리에 닿는다. 판정 색은 `EffectManager` 판정 이펙트가 레인 가운데에 낸다.
  - ⚠ 적 몸에 붙는 링은 **탐색 개시 링**(`ShowPromptRing`, §18)뿐이다 — `ringKeyOffset`·`ringScreenMargin`·`worldCamera`는 그것 전용이다.
- **표시에 다음 키 번호를 작게 쓴다** — 설정 `GameProgress.ShowRingKeyLabel`(기본 켜짐, 일시정지 패널 `Toggle`)이 이것만 켜고 끈다. 가운데 숫자는 끌 수 없다. 연타 표시는 숫자가 없다(타수는 가운데).
- `PatternHandler`가 붙은 오브젝트는 빈 컨테이너다(`focusRingParent`의 부모).

### 1-1. 키 베기 (KeySlashCombat)
- **키를 누를 때마다 그 키의 베기가 나간다**(`CharacterActionPlayer.HandleKeySlash`, `PatternHandler.OnKeySlash`) — 판정과 무관하게. 키패드 자리가 칼이 **끝나는 방향**이다(1 = 우상→좌하, 9 = 좌하→우상, 5 = 찌르기). 클립은 `KeySlashSet` 하나가 들고 **같은 키를 연속으로 누르면 다음 변주**(0 → 1 → … → 0), **사이에 다른 키가 끼면 0번**. `pressCount`(같은 키 연속 횟수)는 `PatternHandler`가 세어 페이로드에 싣고, 곡 시작(`BeginSong`)에 리셋한다.
- **⚠ 변주를 고르는 곳은 `KeySlashSet.Resolve(KeySlashInfo)` 하나다** — 플레이어 베기 · 적 맞는 동작 · 사망 클립 · 절단 각도가 전부 이것을 부른다(각자 고르면 어긋난다). `EnemyDirector`는 마지막 적중의 키가 아니라 **고른 변주 자체**(`Reservation.lastVariant`)를 든다(완료 시점엔 패턴·노드를 몰라 다시 고르면 콤보를 놓친다).
- **입력은 셋으로 갈린다**(`KeySlashKind`):

  | 입력 | 이름 | 적 대미지 | 점수 · 콤보 | 패턴 |
  |---|---|---|---|---|
  | 창 안 + 링이 가리키는 키 | 정타 | `matchDamage`(2) | Perfect/Good, 콤보 +1 | 진행 |
  | 창 안 + 다른 키 | 변칙타 | `offKeyDamage`(1) | `offKeyWeight`배, **콤보 끊김** | 진행(`AllCorrect = false`) |
  | 창 밖 | 헛손질 | 0 | **콤보 끊김**(판정 대상이 있을 때만) | 진행 안 함 |

- **⚠ 창이 닫힌 노드는 저절로 넘어간다**(`PatternHandler.SkipMissedNodes`, 마지막 노드 제외 — 그것은 만료가 처리한다). 없으면 한 노드를 놓치는 순간 나머지가 전부 헛손질이 된다.
- **적 HP = 사슬의 공격 노트 수 × `matchDamage`** — 전부 정타면 정확히 0 → 원콤 처치, 변칙타가 섞이면 남고 잔여 삽입(§11-12)이 갚는다(끼울 노트 = `ceil(남은 HP / matchDamage)`). 패리 반격은 보너스로 깎는다(처치 엔트리 마지막 노드 전엔 바닥 1, §11-12).
- **방어 패턴**: 변칙타가 `MarkIncorrect`를 부르므로 "편성된 키가 아니면 임팩트에 맞는다". 마지막 노드는 `PlayerParry`.
- **결정타(`Pattern.PlayerAttack`)는 특별 처치 전용이다** — 처치 엔트리가 다수 교전이거나 **정예 사슬**(`EnemyCue.elite`, `EnemyDirector.eliteDefinition`)이고 **사슬 전체가 정타**일 때만 예약된다(`EnemyCue.finisher` · `EnemyDirector.ChainAllMatched`). 그때 적은 견제·합 없이 가드로 서서 임팩트에 죽는다. 첫 변칙타·놓친 노드에서 예약을 거둔다.
  - **⚠ 콤보 패턴은 결정타 슬롯을 예약하지 않는다** — 마지막 노드의 키 베기가 곧 결정타라, 특별 처치여도 교전 적 전원이 노드마다 맞고(`PlayKeyReaction`) 마지막 변주의 사망 클립·절단면으로 갈라진다(`Reservation.SoloFinisherClip` = `finisherSolo && !HasCombo` — 가드·키 반응 차단·패턴 평면은 이것만 본다, 견제 차단은 `finisherSolo`, docs/PatternStudio D2). **연타는 예외**(마무리 일격에 입력 마감이 묶여 있다, §2-1).
- 그 외 처치는 **마지막 노드의 키 베기가 마무리 일격**이고, 그 임팩트 프레임을 `ImpactTime()`에 맞춘다(시작 역산). 절단 각도도 그 변주의 평면으로 고른다(§11-3).
- **입력이 없으면 플레이어는 Idle이다** — 플레이어는 합(`OnExchangeCue`)을 듣지 않는다. 적 쪽 합은 그대로다.
- **같은 키 채터링**도 `handoverIgnoreDuration` 안이면 버린다(키별 마지막 입력 시각). 연타는 제외.
- **변주 = 플레이어 클립 + 적 클립**(`Variant.enemyClip`). 적 임팩트(맞는 프레임)가 플레이어 판정 임팩트와 같은 순간이다. 적중(정타·변칙타)마다 교전 상대가 적 클립(**비면 세트의 `defaultEnemyClip` = Block_Break**, `KeySlashSet.HitClipOf` — 맞는 동작에만, 사망은 패턴 `EnemyDeath`로 폴백)을 재생하고(`EnemyView.PlayKeyReaction`, 그 노드의 적 합·`EnemyHit`보다 우선, 방어·특별 처치·연타 제외), 그 베기로 처치되면 그것이 사망 클립이다.
- **방어 동작**(docs/KeyGuard): 키 슬롯의 **막기 변주**(`Slot.guardVariants`, 같은 `Variant` 타입). 방어 패턴(`Attacker.Enemy`)의 키 입력이면 `Resolve`가 콤보 → 막기 → 세트의 `defaultGuardClip`(`BlockIdle`) → 베기 순으로 고른다(술어 `KeySlashSet.IsGuard`).
  - ⚠ `BlockIdle`에 트레일 클립 이벤트가 박혀 있어 막기 동안 `Animator.fireEvents`를 끄고 다음 `PlaySlot`이 되켠다 — 새 클립 이벤트를 넣으면 막기 중엔 안 난다.
  - **적의 공격 동작은 그 노드에 편성된 키(공격이 오는 방향)가 정한다**(docs/DefenseNodeAttack, `KeySlashSet.GuardEnemyClip(pattern, node)` 하나) — 막기 변주의 적 클립이고, **누른 키가 아니다**(변칙타여도 공격은 편성된 방향에서 온다). 현재 배정: 1·2·3 `LightAttk2` · 4 `Attack_Combo_01_04_Anim` · 5 `MediumAttk1` · 6 `LightAttk1` · 7·8·9 `StrongAttk1`. 세 경로가 같은 함수를 부른다 — 입력한 노드는 키 반응(`PlayKeyReaction`, 적 칼이 막기 임팩트에 맞춰진다), 무입력 노드는 적 합 신호(`HandleExchangeCue`), 마지막 노드는 결정타 예약(`Reservation.attack`). 키에 적 클립이 없으면 패턴 적 합 칸 · `EnemyAttack`으로 폴백(⚠ `defaultEnemyClip`으로는 폴백하지 않는다 — 그건 맞는 동작이다). `StudioChecks`가 적이 안 베는 노드를 경고한다.
  - **패리**(docs/InputVariety): 방어 노드를 **정타 + Perfect**로 치면 패리다(술어 `KeySlashSet.IsParry` 하나, `KeySlashInfo.Perfect`). `Resolve`가 키의 `parryVariants` → 세트 `defaultParryVariant` → 막기 순으로 고른다. 패리 변주 = 튕겨내기(Impact) + 반격(`Variant.counterImpact`) 한 동작, 적 클립 = 튕겨나며 반격에 맞는 동작(비면 `defaultEnemyClip`). 반격 대미지는 **보너스**(`parryDamage`, §11-12 — 체력 공식에 없다). **방어 노드의 접촉 시각 = 노드 예정 시각**(`KeySlashInfo.NodeTime`, 마지막은 `ImpactTime()`) — 막기·패리 클립은 임팩트를 거기에 맞추고(`KeySlashPlayback.AnchorTime` · `ImpactAnchor`), 적 공격은 입력과 무관하게 거기서 역산해 출발한다(§11-12). 마지막 노드 패리는 플레이어 `PlayerParry` 그대로, 적만 튕겨난다. 저작: `Pattern Studio › 키 세트`의 `패리` 토글.
  - **⚠ 방어 엔트리는 처치하지 않는다** — 체력에 노트를 안 더해 처치 엔트리가 되면 체력 0 사슬이라 막는 순간 죽는다. 저장 검사가 막고 일괄 도구가 방어 엔트리를 건너뛴다(§5). ⚠ 막기 변주는 사망 클립·절단에 안 쓴다(`LastNodeVariant`·`ResolveDeathSet`이 공격 패턴만 본다). 저작: `Pattern Studio › 키 세트`의 `방어` 토글.
- **배속은 박이 정한다** — 재생 구간이 `min(박 길이, 다음 노트까지)` 안에 끝나도록 올린다(**상한 없음**, 저작 배속이 하한 — 마지막 노드는 절단 정렬이 이겨 더 느려질 수 있다). 계산은 `KeySlashPlayback` 하나이고 플레이어와 적 반응이 같은 값을 쓴다. 박 수는 `ClipAlignment.beats`(0이면 1박), 다음 노트는 `KeySlashInfo.NextNoteTime`.
  - **일반 노드는 저작한 Start부터 재생한다**(docs/KeySlashStartPlayback) — 칼은 입력보다 `(Impact − Start) / 배속` 뒤에 닿는다(판정·판정 이펙트는 입력 순간 그대로). 마지막 노드는 절단 순간에서 역산한다(Start보다 앞으로는 안 간다). 연타는 `mashPreRoll`.
  - ⚠ **적 맞는 클립은 Start→Impact가 짧아 즉시 틀면 칼보다 먼저 젖혀진다** — `ResolveEnemy`가 `delay`를 돌려주고 `EnemyView`가 그만큼 늦춰 시작한다(대기는 하나, `Resolve`·`MarkDying`·`ResetState`에서 지운다). 다음 키 입력은 시작 전인 적 반응을 지운다(그 입력이 플레이어 베기를 끊는다).
- **임팩트마다 절단면 하나** — 판정 임팩트(마지막 베기) + 그 앞의 추가 임팩트(`extraImpactTimes`). 앞선 칼질의 면은 그 순간 적 골반 로컬로 옮겼다가 굽기 포즈의 골반에서 꺼낸다. 면은 무한 평면이다.
- 저작: `Pattern Studio › 키 세트`. 가이드: `docs/!Guides/Guide_KeySlashSet.md` · 상세: `docs/KeySlashTool/`
- **콤보 패턴**(docs/ComboPattern): `Pattern.comboVariants`(노드별 `KeySlashSet.Variant`)가 있으면 그 노드를 **정타**로 칠 때 키 베기 대신 그 클립 구간이 나간다(변칙타·헛손질은 키의 일반 베기). 생성은 `Pattern Studio › 2 패턴 만들기`(`Templates/Combos/`, `.meta` 원본 표식으로 중복 금지). ⚠ 콤보 조각 클립은 끝에 제자리 복귀 꼬리가 있어 **노드 End = 앞 클립의 칼질 직후**다. 가이드: `docs/!Guides/Guide_ComboPattern.md`
  - **판정과 무관하게 재생**(docs/ComboAlwaysPlay, `Pattern.comboPlaysAlways`, 기본 꺼짐): 켜면 **변칙타·예정 시작도 콤보 변주**다. 노드 클립은 **입력과 예정 시각 중 먼저 오는 쪽에서 한 번만** 시작한다 — 무입력이면 `PatternHandler.OnComboNodeCue`(`KeySlashKind.Scheduled`, 커서 `ActivePattern.NextComboNode`)가 예정 시각에 낸다(창 끝에 내면 마지막 노드 창 끝 = `Deadline`이라 와인드업이 사라진다). 그 콤보가 판정 대상인 동안 헛손질·이미 시작한 노드의 늦은 입력은 `KeySlashInfo.Animates = false`(클립·적 반응·노드 임팩트 이펙트를 안 끊는다, 점수·대미지·변주 기록은 그대로). 예정 시작에서 적은 변주의 적 클립이 있을 때만 튼다.
  - 콤보의 노드 피해는 체력 바에 마지막 칼(임팩트)에 한 번에 보인다(`EnemyDirector.HitShowTime`) — 논리 체력은 판정 순간에 깎인다.
  - **전부 정타면 마지막 칼에 노드 전체의 칼질 면으로 한꺼번에 갈라진다**(docs/ComboAllCuts, `Pattern.comboAllCuts`). 하나라도 정타가 아니면(`Reservation.allMatched`) 마지막 노드 변주의 면이다. 굽기: `Pattern Studio › 4 절단`의 `전체 칼질 면 굽기`.
- **검 경로 분석**(`Pattern Studio › 1 클립 준비`, 계산은 `Pattern/Core/SlashPath`): 칼끝 궤적으로 클립의 방향(키 1~9)과 임팩트를 추정해 **에셋 라벨**(`SlashKey1~9`·`SlashMulti`·`SlashNone`)로 남긴다. ⚠ **키 자동 배정은 안 한다** — 클립 이름의 방향 표기·기존 마크도 정답이 아니니 검증은 프리뷰를 눈으로 본다. ⚠ 공용 프리뷰 `ClipMarkPreview`는 `SampleAnimation`이 아니라 Animator + PlayableGraph(Apply Root Motion 꺼짐)로 샘플링한다(그래야 게임과 같게 보인다). 가이드: `docs/!Guides/Guide_SlashPathTool.md` · 상세: `docs/SlashPathAnalyzer/`

### 2. 판정 시스템
- `PatternHandler.JudgeInput`이 판정한다. 윈도우(초): `perfectWindow`=0.05, `goodWindow`=0.10.
  **⚠ 둘 다 씬별 직렬화 값이다** — `Tutorial` 씬은 0.10 / 0.25. 바꾸면 `Deadline`(= 마지막 노드 + `goodWindow`)과 임팩트에 묶인 연출이 같이 움직인다(어긋나지 않는다).
- `|Time.time − ExpectedTime| ≤ goodWindow`면 정타(링의 키)·변칙타(다른 키) — 둘 다 Perfect/Good로 나오고 진행한다. 창 밖은 헛손질(상태 불변). 창이 닫힌 노드는 `SkipMissedNodes`가 넘긴다.
- `JudgementResult`(Perfect/Good/Miss)는 색상·이펙트·캐릭터 액션의 분기 키다.
- 패턴 실패 뒤 무엇이 오는가는 `PatternHandler`가 모른다 — `ChartPlayer`가 `OnPatternComplete`를 듣고 정한다(§16 · 체력 잔여 §11-12).
- **⚠ 마지막 노드의 지각 허용치는 `goodWindow` 그 자체다** — 그 뒤엔 패턴이 회수돼 입력이 색도 소리도 없이 삼켜진다. `PatternHandler.judgeGraceDuration`(기본 0)이 **회수만** 미뤄 그 창을 넓힌다. **`Deadline` 자체는 안 민다**(임팩트 앵커라 연출이 통째로 밀린다). 뒤에 대기 패턴이 있으면 유예가 없고(입력이 끝난 패턴으로 샌다) 연타도 제외한다 — 사실상 튜토리얼용.

### 3. 패턴 데이터 모델
**`Pattern`** (ScriptableObject, `PatternSpace`) — 패턴의 **'모양 원본'**. 진행 상태를 갖지 않는다(같은 템플릿이 동시에 둘 살 수 있다 → 상태는 `ActivePattern`).
- **패턴 종류 `PatternKind`**(`Normal` · `Mash`, docs/NodeKindRefactor). **⚠ 새 종류는 `Pattern`의 질문 속성 `switch`(`NoteCount` · `ChartTimeCount` · `HasNodeReactions` · `AlwaysReservesFinisher`)와 `Pattern/Core/NodeJudge`(판정 창 · 키 일치), `PatternHandler`의 입력 분배(`HandleKey`)·레인 함수(`LaneShow` · `LaneKeyAt` · `LaneDropOnExpire`)에서 시작한다** — 호출부가 `IsMash`를 직접 묻지 않게. `IsMash`는 연타 고유 규칙(입력 가드 · 연타 전용 에디터 화면 · 잔여 삽입 후보 등)에만 남는다. 판정 경로를 고치면 회귀 기록(§8)으로 전후를 비교한다.
- `PatternData[]`(각 `index` 0~8의 나열), `GetNodeType(position)`(0=Start, 마지막=End, 그 외=Progress), **클립 슬롯들**(`PlayerAttack`·`PlayerParry`·`EnemyAttack`·`EnemyFeint`·`EnemyHit`·`EnemyParry`·`EnemyDeath` — 전부 `ClipAlignment`), 노드별 콤보 변주(`comboVariants`).
- **누가 휘두르는가(`Attacker`)와 임팩트 보정(`impactOffset`)은 패턴이 소유한다** — 모션의 성질이라 채보에 두면 같은 패턴이 엔트리마다 어긋난다(§5).
- **교전 배치도 패턴이 든다**(`engageOffsets : List<Vector2>`, 임팩트 시점 플레이어 기준 결투 축 로컬 m — `y`=앞, `x`=오른쪽). **⚠ 리스트 길이가 곧 교전 인원이다**(`EngagedCount`). 비우면 마주보고 한 명. 자리 계산은 `Pattern/Core/EngageSlots` 하나이고 런타임과 짝 에디터가 같이 부른다. 저작은 짝 에디터의 배치 패드뿐. ⚠ **연타와 다수는 같이 못 쓴다**(`OnValidate`가 막는다). 상세: `docs/PatternMultiTarget/`

**`ActivePattern`** (일반 C# 클래스) — 재생 중인 패턴 하나의 **런타임 상태**.
- `Template`, `StartTime`, 노드별 입력 시각, `CurrentPosition`, `AllCorrect`, `Deadline`, `ExpectedPointIndex`, `ExpectedTime`, `LastNodeTime`.
- `StartTime`은 **큐 투입 시각(`SetPattern` 호출 시각)으로 고정**한다 — 입력 시각이 이 기준 상대시간이라, 승계 때 다시 잡으면 타이밍이 통째로 밀린다.
- `Deadline` = 마지막 입력 시각 + `goodWindow`. 넘기면 만료(미완료면 `AllCorrect=false`).

#### 패턴 겹침 규칙 (중요)
- 스폰 리드타임(`exposureDuration` 0.5초) > 엔트리 간 최소 입력 간격(0.4초)이라 **다음 패턴은 이전 패턴이 끝나기 전에 큐에 오른다.** 입력(판정) 시각은 겹치지 않는다.
- 그래서 `PatternHandler`는 여러 패턴을 **큐(`activePatterns`)**로 들되 **판정 대상(`JudgeTarget`)은 언제나 선두 하나**다. `SetPattern()`은 큐에 추가만 하고, 선두가 **완료/만료되는 같은 프레임에 즉시 승계**된다.
- 링은 패턴별 소유자(`owner`)로 추적하며 완료/만료된 패턴의 링만 즉시 회수한다. 상세: `docs/PatternOverlap/`

#### 입력 계층 규칙 (중요)
- 입력 경로는 `InputHandler.OnKeyPressed → PatternHandler.HandleKey` 하나다. 키 하나 = 공격 하나, **같은 키 두 번 = 두 번 공격**.
- 키 입력마다 `OnKeySlash`가 **정확히 한 번** 나간다(가드 통과 후). `OnNodeConnected(index, 위치)`도 키 입력마다 난다(그 키 링 자리) — 이펙트·`WaitInputStep`·`TutorialDirector`가 듣는다.
- **⚠ `OnKeySlash`는 판정 이벤트(`OnNodeJudged`)와 완료보다 먼저 나간다** — `EnemyDirector`가 같은 프레임의 완료 디스패치 전에 변주를 알아야 절단 각도를 고른다.
- **⚠ 승계 직후에는 입력을 잠깐 안 받는다**(`handoverIgnoreDuration`, 기본 0.08초) — 완료와 다음 패턴 승계가 같은 프레임이라 마지막 타의 여운(더블탭·채터링)이 다음 패턴 첫 노드 입력이 된다. 정상 입력은 안 먹는다(다음 첫 노드 창은 최소 0.2초 뒤). 연타는 제외. 같은 값이 같은 키 연속 입력도 막는다(§1-1).
- 상세: `docs/KeyboardInputStuck/` · `docs/KeySlashCombat/`

### 7-6. 목숨 (PlayerHealth)
- **`PlayerHealth`**(플레이어 프리팹)는 `CharacterActionPlayer.OnPlayerHit`만 구독한다 — 그 이벤트가 **적 칼이 실제로 닿는 시각**에, 막기 실패(`Attacker.Enemy`)·상호 공격 실패(§11-10)에서만 나므로 "못 막았을 때만 깎인다"가 이벤트 하나로 표현된다.
- **`OnDepleted`는 `BattleSceneBootstrap`이 구독한다**(§9) — 곡을 끊고 **아무것도 기록하지 않은 채** 탐색 씬으로 되돌린다(패배 화면 없음, 무대는 `Fresh` 그대로). 탐색 전투(§18)는 `ExploreSceneDirector`가 사망 재시작을 맡는다. 목숨 HUD는 `PlayerHealthBarView`(`OnHealthChanged(현재, 최대)`).

### 10. 인프라
- **`Singleton<T>`**: `Instance` 게터가 최초 1회 인스턴스를 캐시/생성. `DontDestroy` 플래그로 씬 유지 여부 결정.
- **⚠ `Awake`에서 만드는 순수 C# 객체는 지연 생성으로 둔다**(`EnsurePool`/`EnsureVoices` 관용구). 플레이 중 리컴파일되면 비직렬화 필드만 비워진 채 오브젝트가 살고 **`Awake`는 다시 안 돈다** — 예: `EnemyDirector.pool`이 null이면 `PrepareStage`가 죽어 **곡이 아예 시작되지 않는다**. 적용된 곳: `EnemyDirector.pool` · `PatternEffectDirector.pool` · `SfxManager.voices` · `InputHandler.inputActions`.
- **`Pool`**(Singleton): `PoolKey`(현재 `FocusRing` 하나) → 프리팹(SerializedDictionary). `Get<T>(key, initializer)` / `Return(key, obj)`, 대상은 `IPoolable`(OnSpawn/OnDespawn).
- **`Managers` 프리팹**(`03. Prefabs/Managers.prefab`): **씬을 넘어 살아야 하는** 매니저 묶음 — `GameSession` · `SoundManager` · `SfxManager` · `ScreenFader`(씬 언로드 중에도 화면을 덮어야 한다). 씬마다 인스턴스 하나를 놓는다.
  - `Singleton.Awake`가 **`transform.root`**에 `DontDestroyOnLoad`를 걸어 루트째 넘어간다. **⚠ 그래서 루트에 `ManagerRoot`가 붙는다** — 없으면 다음 씬에 빈 `Managers` 껍데기가 남는다.
  - **⚠ 이 프리팹이 없는 씬은 조용히 무음이다** — `SoundManager.Instance`가 빈 카탈로그 인스턴스를 만들어 낸다.
  - **⚠ `Pool`과 `EventSystem`은 넣지 않는다** — `Pool`은 대여한 링을 씬 Canvas 밑으로 옮기고 `Return`이 부모를 안 되돌려 씬을 넘기면 파괴된 오브젝트가 남는다. `EventSystem`은 씬마다 입력 모듈이 다르다(`BattleScene` = `InputSystemUIInputModule`, `SongSelectScene` = `StandaloneInputModule`).
- **`PrefabPool`**(`Util/`, 순수 C#): 프리팹별 인스턴스 풀(`EnemyDirector`·`SliceTargetDirector`). 반납 표식은 런타임에 붙는 `PooledInstance`. `Pool`은 키 고정 소수의 `IPoolable`, 이쪽은 데이터가 지정하는 임의 프리팹.
- **`CanvasEffectPool`**(`Effect/`, 순수 C#): `CanvasEffectView` 전용 풀(`EffectManager`·`PatternEffectDirector` 공유).

---

## 이벤트 확장 포인트 (`PatternHandler`)
새 연출/시스템은 아래 이벤트만 구독해 붙인다(PatternHandler 본체 수정 없이 확장).
- `OnKeySlash(KeySlashInfo)` — 키 입력마다 정확히 한 번(정타/변칙타/헛손질/연타), 판정·완료보다 **먼저**(§1-1). `OnComboNodeCue`는 같은 페이로드의 예정 시작(§1-1 콤보).
- `OnNodeJudged(NodeJudgedInfo)` — 노드 판정(정타·변칙타, `KeyMatched`) + **어느 패턴의 몇 번째 노드**(체력·채점이 구독). 헛손질·놓친 노드·연타는 안 낸다.
- `OnJudged(JudgementResult, int index)` — 판정 발생(정타·변칙타 + 목표 이내 연타). ⚠ 현재 구독자 0.
- `OnMashHit(MashHitInfo)` — 연타 타격마다(§2-1).
- `OnJudgeTargetBegan(JudgeTargetInfo)` / `OnJudgeTargetFirstMiss` — 판정 대상 승계 / 그 패턴의 첫 실패.
- `OnPatternQueued(PatternQueuedInfo)` — **큐 투입 순간**(판정 대상이 되기 훨씬 전). `StartTime`·`Deadline`·`NodeTimes`. ⚠ **이 시점에 "이 패턴의 적"을 정하면 안 된다** — §11-1.
- `OnPatternComplete(PatternCompletionInfo)` — 패턴 완료(완주/만료/취소 `Cancelled`). 성공/실패·`Deadline`·다음 패턴 정보. 임팩트 시각은 `info.ImpactTime()`.
- `OnAllPatternsCleared` — `ClearAllPatterns()`(곡 중단 등). 외부 연출 잔존물 회수용.
- `OnNodeConnected(int index, Vector3 world)` — 키 입력마다, 그 키 링 자리(이름은 획 긋기 시절 것).
- `OnExchangeCue(ExchangeCueInfo)` — 합 시작 신호(노드 0 … n−2마다 한 번, 적 합 클립·`NodeHit` 이펙트, §6-1).
- `OnFocusRingSpawned / OnFocusRingResolved / OnFocusRingMissedArrival` — 링 스폰/판정/미입력 도착(표시가 가운데에 닿음). ⚠ `MissedArrival`은 "놓쳤다"가 아니다(정각에 나고 창은 그 뒤로 더 열려 있다, §12).

## 네임스페이스
- `PatternSpace`: `Pattern`, `PatternData`, `NodeType`, `ActivePattern`, `JudgementResult`, 페이로드들, `ClipAlignment`, `KeySlashSet`, `KeySlashInfo` 등 `Pattern/` 전반
- `EnemySpace`: `Attacker`, `EnemyCue`, `EnemyDefinition`, `EnemyDirector`, `EnemyView`, `Enemy/Core`
- `SliceSpace`: `SliceSet`, `SlicePlane`, `SliceShape`, `MeshSliceBaker`, `SliceTargetDirector`, `SliceTargetView`, `SlicePiece`
- `ChartGen`: `SongChart`, `SongChartEntry`, `ChartPlayer`, 분석 코어/에디터
- `ScoreSpace`: `Score/Core`
- `SequenceSpace`: 시퀀스(⚠ `[SerializeReference]`라 바꾸면 저작물이 끊긴다, §15)
- 그 외(`PatternHandler`, `EffectManager`, `CharacterActionPlayer`, `GameSession`, `Singleton`, `Pool`, `Explore/` · `Encounter/` 등)는 전역 네임스페이스

---

### 13. 서사와 배경 프롭 (Story · StoryProps)
- **그래픽의 원천은 `docs/ArtDirection/ArtDirection.md`다**(색 · 빛 · 인물 비율 · 매체별 프롬프트) — 데이터 사본 `Assets/04. Datas/ArtDirection/ArtDirection.json`을 생성 도구가 읽고, 결과물은 `Tools/ArtCheck/art_check.py` · 메뉴 `Tools/Art Direction/Scene Check`를 통과해야 쓴다. 규칙을 다른 문서에 베껴 적지 않는다.
- **서사의 진실의 원천은 `docs/StoryRevenge/`다**(목차 `README.md`) — `Story_Revenge.md`(설정·줄거리·스테이지 구성·미정 사항) / `Characters/{인물}.md`(인물 하나에 문서 하나 — 컨셉·역할·말투·대사, **대사는 말투 규칙에서 파생**) / `Characters/Character_Brief.md`(겉모습 브리프, 어긋나면 `Story_Revenge.md`를 따른다). 스토리 문서는 새로 만들어도 이 폴더 안에 둔다. CLAUDE.md는 "어떻게 보이는가", 스토리 문서는 "왜 그렇게 보이는가"를 다룬다.
  - **⚠ 옛 스토리(심상세계 · 미오 · 카시마 · 균열/봉인 · 「등을 보인 사람」 · 「면을 쓴 자」)는 폐기됐다.** 코드·문서에 남은 그 이름들(§9 탐색 구조, §11-11 균열 등장, `StageLayoutBuilder` 배치표)은 흔적일 뿐 새 기능의 근거로 인용하지 않는다.
- **한 줄 요약**: 1999년 12월, 일본의 가상 대도시. 스승(오가타)을 베라는 명령을 거절한 이름 없는 칼잡이 소녀 **키라**가, 가짜 이름과 자기 얼굴이 실린 절연장 한 장으로 조직(쿠로즈카파) 전체의 표적이 되는 복수극. 8곡(튜토리얼 0 + 스테이지 1~7), 연말 닷새.
- **이야기가 장르를 설명한다**(`Story_Revenge.md` §2·§7):
  - **포커스 링 = 상대가 움직이는 박자**(오가타의 검술 '拍子'). 정타 = 정해진 박에 정해진 칼, 변칙타 = 박은 맞았지만 칼이 흐트러져 막힌다, 헛손질 = 박을 못 읽었다.
  - **스테이지 곡 = 오가타가 남긴 테이프의 트랙**(0은 헌 테이프, 1~7은 새 테이프). 트랙 7 끝에 오가타의 목소리가 한 번 나온다.
- **스테이지 구조**: **도입 → 전투(곡) → 대면(간부와 진실) → 마무리**. 스테이지 3~6은 간부 하나씩(정예 사슬 `EnemyCue.elite`), 7은 본가 — 친위대 「黒衣」와 친위대장(정예), 회장은 **칼을 뽑지 않고 앉은 채 베인다**(특별 처치 · 마무리 실루엣 §14).
- **핵심 규칙**(연출을 붙일 때 먼저 확인한다):
  - 주인공도 **대사가 있다**(2026-11-28 사용자 결정 — 이전 "대사 없음" 규칙 폐기, `Story_Revenge.md` 해당 줄들은 갱신 전). 감정은 표정 초상(docs/DialogPortrait)으로도 보인다 — **팩스 사진 속 얼굴만은 뭉개진다**.
  - **진실은 간부의 입으로만 나온다** — 내레이션·회상 컷·일기를 쓰지 않는다. 모든 스테이지가 진실 한 조각을 내놓는다.
  - 1대 다수의 이유가 단계적으로 커진다(본대 → 현상금을 노리는 거리 → 간부 직속 → 친위대).
- **확정**(`Story_Revenge.md` §8-1): 제목 **`KILLER TUNE`** · **엔딩은 하나** · 배경은 **일본의 가상 대도시**(실제 지명 금지) · **스테이지 사이는 탐색 씬**이고 탐색 중 전투는 씬을 넘기지 않는다(§18).
- ⚠ **새 연출은 판정을 방해하면 안 된다**(§12 색수차 규율과 같은 근거).
- **⚠ 무대 원 안은 반드시 평면이다**(반경 8m) — 이동이 `transform.position` 대입이라 경사를 못 탄다. 경사·계단·단차는 무대 원 밖 배경으로만. 무대 중심은 월드 원점(씬의 `Stage` 오브젝트).
- **레벨 디자인에서 식물 · 조경 · 일본풍 에셋이 필요하면 `Assets/99. External Assets/Stylized Asia RG`(`Prefabs/`)를 쓴다.**
- **새 소품은 로컬 에셋 파이프라인으로 만든다**(무료 · 외부 전송 없음, `docs/!Guides/Guide_AssetPipeline.md`) — 있는 에셋 → 단순 형상은 Blender 직접 → 고유한 것만 TripoSG 생성, 색은 아트 디렉션 팔레트로 다시 칠하고 노멀 맵으로 디테일을 살린다. 산출물 `Assets/06. Models/Props/Pipeline/`, 스크립트 `Tools/AssetPipeline/`, Unity 마무리는 메뉴 `Tools/Asset Pipeline/Setup Imported Props`.
- **배경 프롭은 에디터 전용 파이프라인 셋**(`Props/Editor/`, `StoryProps.EditorTools`, 빌드 제외)이다. 순서대로:
  1. `Tools/Story Props/Setup Materials` — `06. Models/Props` FBX 임포트 설정 + URP/Lit 머티리얼(`07. Materials/Props`). 멱등.
  2. `Tools/Story Props/Extract Prefabs` — FBX 하나의 여러 프롭을 낱개 프리팹(`03. Prefabs/StoryProps`)으로. 이미 있는 프리팹은 안 건드린다(씬 참조 보호).
  3. `Tools/Story Props/Build Stage Layout/…` — 배치표를 현재 씬에 세운다. ⚠ **지금 배치표(`StageLayoutBuilder.cs`)는 옛 스토리 것이다** — 새 장소(`Story_Revenge.md` §5)로 다시 짜야 한다.
- 상세: `docs/StoryRevenge/`

---

## Unity 에디터 조작 — Unity CLI가 먼저다

- **에디터를 조작할 때는 Unity CLI(`unity` 명령)를 먼저 쓴다.** 씬·게임오브젝트·에셋 편집, C# 실행(`unity command script eval`), 컴파일 확인(`unity recompile`), 테스트(`unity test`), 플레이 모드 등 대부분의 기능이 CLI로 된다. 시작 전에 `unity status`로 연결된 에디터를 확인한다.
- **UnityMCP(`mcp__UnityMCP__*`)는 CLI로 안 되는 것만 쓴다** — MCP 서버는 연결돼 있지만 기능이 CLI보다 좁다.
- 에디터가 연결돼 있으면 `.unity` · `.prefab` · `.asset` YAML을 손으로 고치지 않는다(에디터가 모르는 변경이 된다).
- 명령을 찾을 때는 `unity command --query <단어>`로 검색한다(`--help`를 grep하지 않는다).

## ⚠️ 개발 파이프라인 (가장 중요 — 반드시 준수)

새로운 기능/설계 작업을 시작할 때는 아래 절차를 예외 없이 따른다. 사용자가 명시적으로 절차를 생략하라고 요청하지 않는 한 절대 건너뛰지 않는다.

### 0단계 — 문서 위치 및 네이밍 규칙
- 모든 Research/Plan 문서는 **`docs/{주제폴더}/`** 하위에 작성한다. 주제폴더명은 작업 주제를 파스칼 케이스로 축약한다 (예: `PatternLine`, `ChartGen`).
- 파일명 규칙: `docs/{주제폴더}/Research_{주제}.md`, `docs/{주제폴더}/Plan_{주제}.md` (예: `docs/PatternLine/Plan_PatternLine.md`)
- Research와 Plan은 동일한 `{주제}` 이름과 동일한 폴더를 공유하여 한 쌍임을 알아볼 수 있도록 한다.
- 사용 방법/가이드 문서는 **`docs/!Guides/`** 하위에 작성한다. 파일명: `Guide_{주제}.md`
- **⚠ 새 용어를 함부로 만들지 않는다.** `CLAUDE.md`와 설계 문서는 코드베이스·엔진·이 문서에 **이미 있는 말**로 쓴다. 코드에 없는 비유(예: "리그", "티켓")를 새로 지으면 그 말을 아는 사람이 지은 사람 하나뿐이라, 읽는 쪽이 무엇을 가리키는지 코드에서 되짚을 수 없다.
- 그래도 새 용어가 꼭 필요하면 **첫 등장 자리 바로 아래에 한 줄 주석으로 정의한다** — 무엇을 가리키는지와 대응하는 실제 코드·에셋이 무엇인지. 정의 없이 두 번째 등장부터 쓰지 않는다.

### 1단계 — Research 문서 작성
- 설계를 시작하기 전, 해당 설계와 관련 있는 기존 파일들(스크립트, 씬, 에셋 등)을 분석한다.
- 분석 결과를 `docs/{주제폴더}/Research_{주제}.md` 파일로 정리한다.
- 관련 클래스/메서드/데이터 흐름, 현재 구현 상태, 제약사항 등을 포함한다.

### 2단계 — Plan 문서 작성
- Research 문서를 근거로 `docs/{주제폴더}/Plan_{주제}.md` 파일을 작성한다.
- Plan은 구현을 여러 **단계(Step)**로 나누어 문서화한다. 각 단계는 이후 구현 완료 여부를 표시할 수 있는 형태로 작성한다 (예: `- [ ] Step 1: ...`).

### 3단계 — 피드백 루프
- 사용자가 Plan 문서 내에 `>>>` (꺽쇠 괄호 3개)로 주석을 남겨 피드백한다.
- 해당 피드백을 반영하여 Plan 문서를 다시 작성하고, 다시 검토받는다.
- 사용자가 만족할 때까지 이 피드백 루프를 반복한다. **Plan이 확정되기 전까지는 절대 코드를 구현하지 않는다.**

### 4단계 — 구현
- 사용자가 "Plan대로 구현해줘"라고 요청하면, 확정된 Plan 문서를 기준으로 전체 구현을 진행한다.
- 구현 진행 시 Plan 문서의 각 단계 항목에 완료 표시(`- [x]`)를 반드시 갱신하여, 어떤 단계가 구현되었고 어떤 단계가 아직 구현되지 않았는지 항상 명확히 알 수 있도록 한다.
- **모든 단계가 완료될 때까지 중간에 멈추지 않고 끝까지 구현을 진행한다.** 확인을 위해 임의로 작업을 중단하지 않는다.
- 구현 도중 새로운 문제(버그, 사이드이펙트, 불필요한 리팩토링 등)를 만들지 않도록 주의하며, Plan에 명시된 범위를 벗어나는 변경을 하지 않는다.

### 5단계 — QA 검증
- 구현이 끝나면 **`game-qa-tester` 서브에이전트에 Plan 문서 경로를 넘겨 검증을 맡긴다**(사용자가 생략하라고 하지 않는 한 기본이다). Plan 대조 · 테스트 케이스 · 실제 플레이 결과가 `docs/{주제폴더}/QA_{주제}.md`에 남는다.
- QA는 코드를 고치지 않는다. 리포트된 버그는 메인이 수정하고, 수정 뒤 해당 케이스만 다시 검증을 맡긴다.
- 구현과 무관하게 특정 기능 검증·회귀 확인·버그 재현이 필요할 때도 같은 에이전트를 쓴다.

### 요약 규칙
1. 설계 요청 → `docs/{주제폴더}/Research_{주제}.md` 생성
2. Research 기반 → `docs/{주제폴더}/Plan_{주제}.md` 생성 (단계별로 분리)
3. 사용자가 Plan에 `>>>` 피드백 남김 → Plan 재작성 → 반복
4. "구현해줘" 요청 → 확정된 Plan 기준으로 전 단계 끝까지 구현, 각 단계 완료 여부(`[x]`/`[ ]`)를 Plan 문서에 계속 갱신, 새로운 문제 유발 금지
5. 구현 완료 → `game-qa-tester`로 검증 → `docs/{주제폴더}/QA_{주제}.md` → 버그 수정 → 재검증
