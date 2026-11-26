# QA_TutorialScenario

- 대상: `docs/TutorialScenario/Plan_TutorialScenario.md` Step 1~8
- 씬: `Assets/01. Scenes/Tutorial.unity` (판정 창 0.10 / 0.25). 에디터 6000.3.11f1, 플레이 중 리컴파일 없음
- 방법: Unity CLI `eval_file`로 `EditorApplication.update`에 프레임 로거를 걸고(`CinemachineBrain.ActiveVirtualCamera` · 러너 `stepIndex` · `PlayerModeDirector.Mode` · 애니메이터 레이어 1 클립 · `HandFax` 활성 · 입력 맵 · 대사 칸 알파/`anchoredPosition`), 일시정지 상태로 플레이에 들어가 로거를 건 다음 재개했다. 시각은 `Time.time`.
- 플레이 2회(Run 1 · Run 2), 대사 창 단독 테스트 4회.
- **중단**: Run 3(공중 `Stop`) 도중 다른 Unity 에디터(TPS_Yunho)가 127.0.0.1:7800을 잡아서 CLI와 MCP 둘 다 이 에디터에 닿지 않는다(`unity pipeline editors` → `serverReachable=false`). **이 에디터는 플레이 모드인 채로 남아 있을 수 있다.** 플레이 종료와 timeScale 복구를 못 했으니 직접 해 주어야 한다. 씬은 저장하지 않았다. 바꾼 값은 플레이 모드 런타임 값뿐이다(`debugInputEnabled` · `debugAutoPerfect`). 플레이를 끝내면 원래대로 돌아간다.

## Plan 대조

| Step | 상태 | 근거 |
|---|---|---|
| 1 `CombatBarkView` + 칸 + `BarkLine` | 불일치(일부) | `UI/CombatBarkView.cs` · `UI/CombatBarkEntry.cs` · `Canvas/CombatBark`. 동작은 C-1과 맞는다. 단 **임시 일러스트가 없다**(BUG-01). 오버플로 페이드가 0.15초가 아니라 `fadeOutDuration`(0.25)를 쓴다(BUG-04). `Clear()`를 부르는 곳이 없다(BUG-03) |
| 2 `BarkStep` | 완료 | `SequenceSystem/Steps/BarkStep.cs` — 즉시 끝남, Instance가 없으면 경고 |
| 3 `PlayerDropStep` + 핸들 | 완료 | `Steps/PlayerDropStep.cs`, `Editor/SequenceRunnerEditor.cs:124-131`. 직렬화 값 `cutBelowY` 4.8 · `cutPriority` 16 · `gravity` 20 · `hopHeight` 0.6. 러너 `Stop`이 `Exit`를 부르는 것은 코드로 확인했다(`SequenceRunner.cs` `Stop`). 공중 Stop 플레이는 미실행(BUG-02는 정적 분석) |
| 4 Blender 에셋 | 완료 | `Prop_Cassette.fbx` 크기 (0.1004, 0.0133, 0.0640)m · 머티리얼 6 · `Cassette_Shell` `_Surface=1`(Transparent). `Garage_Deck` 20×8.2×8.1m, `Garage_Ground` 60×60m · 텍스처 `Garage_Asphalt_D` / `Garage_Concrete_D` |
| 4/B-4 머티리얼 리맵 | 불일치 | `Garage_Deck.fbx.meta`만 `externalObjects` 13개. **`Prop_Cassette.fbx.meta` · `Garage_Ground.fbx.meta`는 `externalObjects: {}`**(임베드 머티리얼). `07. Materials/Props/Tutorial/Cassette_*.mat` 6개 · `Garage_Asphalt.mat`는 쓰이지 않는다(BUG-05) |
| 5 주차장 배치 | 완료 | `Actor_Ono` (0.80,0,8.60), `Sedan_Ono` (0,0,12.5), `Garage_Deck` (0,7,−9), 플레이어 (0,7,−10.2). `Alley` · `RunBackdrop` · `Street_Lights` · `FillLight_Alley_*` · `Cam_Call` · `Cam_Arrival` 꺼짐, `ArenaFloor` 렌더러만 꺼짐(콜라이더 켜짐). 무대 원(r<8, y 0~3) 안의 활성 렌더러·콜라이더는 캐릭터와 `TutorialCutScene` 트리거뿐이다. `Actor_Ono` 바운드 최근접 r=8.37 |
| 6 vcam · Blends · HandFax · 임펄스 | 완료 | 컷신 vcam 셋 평소 우선순위 −1. `TutorialCameraBlends`: ANY→DropBack Cut, DropBack↔FaxShoulder Cut, DropBack→DropFall Cut, DropFall→ANY EaseInOut 0.6. `HandFax` = WorldSpace Canvas 210×297, 스케일 0.001, mplus-2c 폰트, 「絶 縁 状」「大野」「組の金 横領」「場所 …駐車場」(B2 없음) |
| 7 `Seq_Tutorial` 0~11 | 완료 | 0 Prewarm · 1 Prepare×3 · 2 DropBack 2.5s · 3 Fax on · 4 FaxShoulder 3s · 5 Fax off · 6 DropBack 1s(restore 끔) · 7 PlayerDrop · 8 Bark×2 · 9 DropFall −1 · 10 DropBack −1 · 11 RunOff |
| 8 문서 | 완료 | `SequenceSystem/CLAUDE.md:21,22,26`, `CLAUDE.md:68,81-82`, `Scenario_Tutorial.md` 3행 「…駐車場」 |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | Tutorial 플레이 | 컷 순서 폴링 | DropBack 2.5s → FaxShoulder 3s → DropBack 1s → 점프 중 DropBack → y<4.8에서 DropFall(B-2) | Pass 2/2. Run 2: DropBack 0.00~2.53, FaxShoulder 2.53~5.52(3.0s), DropBack 5.52~7.31(1.0s + 점프 0.8s), y=4.48에서 DropFall(f336, 직전 프레임은 >4.8) |
| TC-02 | 정상 | TC-01 | `HandFax` 활성 | FaxShoulder 동안만 켜짐(B-2) | Pass 2/2 (2.504~5.505) |
| TC-03 | 정상 | 착지 후 | 활성 vcam | DropFall → 게임플레이 vcam 0.6s 블렌드, 컷신 vcam이 남지 않음 | Pass 2/2. 8.243 step 13 진입 → `Cam_FarShoulderRight`로 블렌드 → 블렌드 끝(약 0.53~0.6s) |
| TC-04 | 정상 | 낙하 | 위치 · 레이어 1 클립 | (0,7,−10.2)→(0,0,−2), `Falling` → `FallToGround`(B-3) | Pass 2/2. 최고점 y≈7.6, 6.51 출발 → 7.77 착지(공중 1.26s = 식 v0/g+√(2(h+7)/g)과 일치), 클립 `Falling` → `FallToGround` |
| TC-05 | 정상 | 낙하 | 모드 | 낙하 중 Cutscene, 착지 뒤 Combat(B-3) | Pass 2/2 (6.51 Cutscene → 8.20 Combat) |
| TC-06 | 실패 | 낙하 중 | 숫자키 | 베기가 나가지 않음(B-3) | Pass(간접). 낙하 동안 `InputHandler` `Player` 맵 `enabled=False`(InputHandler `Mode=Explore`) → `OnKeyPressed` 경로가 닫힌다. `InputSystem.QueueStateEvent`로 넣은 가짜 키는 대조군(Combat 모드)에서도 `OnKeyPressed`가 나지 않아서 실제 키 입력 증거로는 쓸 수 없다. 실제 키보드 입력은 미확인 |
| TC-07 | 정상 | 착지 | 착지 대사 | 경호원 → 오노 약 1초 간격(C-3 9) | Pass. 8.27 첫 줄, 9.33 둘째 줄(+1.03s). 첫 줄 2.5s, 둘째 3.0s 뒤 페이드아웃 |
| TC-08 | 정상 | 대사 창 | `Show` ×4(기본 3s) | 1초 간격, 칸 위로 이동, 알파 1/0.55/0.3 | Pass. 다만 기본 3초면 4번째가 들어오는 순간 1번째가 수명으로 이미 사라져서 상한이 걸리지 않는다(BUG-04 참고) |
| TC-09 | 경계 | 대사 창 | `Show` ×4(duration 10) | 3칸 상한, 가장 오래된 것 제거 | Pass. 4번째가 들어오면 LONG1 제거, 남은 칸 y=0/190/380 · 알파 1.00/0.55/0.30 |
| TC-10 | 경계 | 대사 창 | 최소 체류 | 최신 칸 1초 체류 후 다음 줄 | Pass (간격 1.01~1.03s) |
| TC-11 | 경계 | 대사 창 | 수명 만료 | duration 뒤 페이드아웃·제거, 남은 칸은 내려오지 않음(C-1) | Pass (위 칸이 먼저 사라져도 아래 칸 y 유지) |
| TC-12 | 실패 | 대사 창 | `Time.timeScale=0` 13초(실시간) | 알파·위치·수명·대기열 정지(C-1) | Pass. 수명 4초 칸이 13초 뒤에도 그대로, 대기열 1개 유지. 재개하면 진행 |
| TC-13 | 정상 | 대사 창 | 화면 위치 | 오른쪽 중단, 레인 · 회피 지점과 안 겹침 | Pass. 3840×2160 기준 칸 x 2710~3760, y 1020~1570 / KeyLane x 1787~2053, y 342~608 / Dodge x 3475~3565, y 275~365. Tutorial엔 `PlayerHealthBarView`가 없음 |
| TC-14 | 정상 | 착지 후 | 첫 드릴 | 적 교전 · 패턴 입력 가능 | Pass. 입력이 없으면 피격·재시도가 반복된다(기존 동작). `debugAutoPerfect` 켜면 step 13→15→16→17로 진행, `OnKeySlash` 정상 발생. 적 3명 활성 |
| TC-15 | 정상 | 대사 칸 | 일러스트 | 임시 실루엣 표시(C-2 · Step 1) | **Fail** (BUG-01) |
| TC-16 | 실패 | 낙하 중 | 러너 `Stop()` | 착지점 고정 · 모드 복원 · 게임 카메라 복귀 | 미실행(에디터 연결 끊김). 정적 분석 → BUG-02 |
| TC-17 | 회귀 | 전체 | 콘솔 | 새 에러 없음 | Pass. 에러는 CLI 타임아웃(`/api/exec`)뿐이다. 경고는 기존 것(MusicPlayer · ClipAlignment · BeatClip · missing script) + `[Pattern] 연타 'PatternMash(Stage1Enemy, 24Hit)' 타격 [0][1] 플레이어 클립 없음`(이번 변경과 무관) |
| TC-18 | 정상 | 에셋 | 카세트 치수·머티리얼 | ~0.1×0.013×0.064m, 6개, 셸 투명 | Pass |
| TC-19 | 정상 | 에셋 | 리맵 | `07. Materials/Props/Tutorial/`로 3개 리맵(B-4) | **Fail** (BUG-05) |
| TC-20 | 정상 | 무대 | 무대 원 r=8 장애물 | 없음(§13) | Pass |

## 버그

### BUG-01: 대사 칸에 임시 일러스트가 나오지 않는다
- 심각도: Minor
- 재현율: 2/2
- 환경: Tutorial, Seq_Tutorial, 디버그 설정 없음
- 재현 스텝: 1. Tutorial 플레이. 2. 착지 직후 대사 칸 두 개가 뜰 때 `CombatBark/Entry_*`의 `Portrait` 이미지를 본다.
- 기대 결과: 임시 실루엣 스프라이트가 보인다(Plan C-2 "임시 실루엣 스프라이트 하나로 시작", Step 1 "임시 일러스트").
- 실제 결과: `Portrait.enabled=False`, `sprite=null`. 칸이 이름과 대사만 나온다.
- 증거: `Seq_Tutorial` 8번 `BarkStep` lines의 `portrait` instanceID 0(두 줄 다). 템플릿 `Entry`의 Portrait도 sprite null. `CombatBarkEntry.Fill`이 `portrait == null`이면 이미지를 끈다(`CombatBarkEntry.cs` `Fill`).
- 추정 원인: 임시 스프라이트 에셋이 만들어지거나 배선되지 않았다(확인함 — 새 스프라이트 파일 없음).

### BUG-02: 낙하 중 러너를 `Stop()`하면 컷신 vcam이 우선순위 15/16으로 남는다 (정적 분석, 플레이 미확인)
- 심각도: Minor (현재 런타임에서 Tutorial 러너의 `Stop()`을 부르는 코드는 없다. `Play()` 재호출 · 디버그 중단 때만 생긴다)
- 재현율: 0/0 (미실행)
- 환경: Tutorial, Seq_Tutorial
- 재현 스텝(예정): 1. Tutorial 플레이. 2. 플레이어가 공중(step 7)일 때 `SequenceRunner.Stop()` 호출. 3. `CinemachineBrain.ActiveVirtualCamera` 확인.
- 기대 결과: 게임플레이 vcam으로 돌아간다(Plan B-2 ⚠ "컷신이 끝나도 컷신 샷이 남으면 안 된다"). 의견: Plan은 Stop 경로의 카메라 복귀를 따로 명시하지 않았다.
- 실제 결과(코드 기준): step 6 `CamDropBack`은 `restoreOnExit=false`라 15로 남는다. `PlayerDropStep.CutCamera`가 올린 `CamDropFall` 16은 `Exit`가 내리지 않는다. `RestorePresentation`은 강조·모드만 되돌린다. 그래서 `Cam_DropFall`(컷 전이면 `Cam_DropBack`)에 고정된다.
- 증거: `PlayerDropStep.cs` `Exit` · `CutCamera`, `SequenceRunner.cs` `RestorePresentation`, `CameraShotStep.cs:99`.
- 추정 원인: 위와 같다(추측 아님 — 코드 경로 확인. 다만 실행해 보지는 않았다).

### BUG-03: `CombatBarkView.Clear()`를 부르는 곳이 없다
- 심각도: Trivial
- 재현율: 정적 확인
- 재현 스텝: `Assets/02. Scripts`에서 `CombatBarkView`·`Clear()` 호출을 검색한다.
- 기대 결과: 튜토리얼 실패 재시작에서 부른다(Plan C-2, "ClearAllPatterns 경로에 붙일지 구현 때 확인").
- 실제 결과: 호출하는 곳이 0개다. 드릴 재시도 때 앞선 대사가 수명(최대 3초)만큼 남는다. 대사가 짧아 지금 체감 영향은 작다.

### BUG-04: 넘친 칸의 페이드아웃이 0.15초가 아니다
- 심각도: Trivial
- 재현율: 1/1
- 환경: Tutorial, `Show` ×4(duration 10)
- 재현 스텝: 1. 플레이 중 `CombatBarkView.Instance.Show`를 duration 10으로 4번 호출. 2. 4번째가 들어올 때 1번째 칸의 알파를 본다.
- 기대 결과: 0.15초 페이드아웃 후 제거(Plan C-1 표 "넘침").
- 실제 결과: 수명 만료와 같은 `fadeOutDuration`(0.25)을 `MoveTowards(alpha, 0, dt/0.25)`로 쓴다. 0.3에서 시작하니 실제로는 약 0.075초다. 넘침 전용 값이 없다.
- 증거: `CombatBarkView.cs` `Update`의 `removing` 분기. 직렬화 값 `fadeOutDuration=0.25`.
- 참고(의견): 기본 `duration`이 3초이고 `minDwell`이 1초면 연달아 온 4번째 줄이 들어오는 순간 1번째는 이미 수명으로 사라진다. 기본 설정에서는 3칸 상한이 거의 발동하지 않는다.

### BUG-05: `Prop_Cassette.fbx` · `Garage_Ground.fbx`가 외부 머티리얼로 리맵되지 않았다
- 심각도: Minor (화면 결과는 정상 — 임베드 머티리얼도 URP/Lit이고 아스팔트 텍스처, 셸 투명이 들어 있다)
- 재현율: 정적 확인
- 재현 스텝: 1. 두 FBX의 `.meta`를 연다. 2. `externalObjects`를 본다.
- 기대 결과: FBX 3개 모두 `07. Materials/Props/Tutorial/`로 리맵(Plan B-4 "FBX 3개만 리맵했다").
- 실제 결과: `Garage_Deck`만 13개 리맵. 카세트·바닥은 `externalObjects: {}`, `materialImportMode: 2`(임베드). `Cassette_*.mat` 6개와 `Garage_Asphalt.mat`는 아무도 안 쓴다. 그 파일들을 고쳐도 씬에 반영되지 않는다.
- 증거: `Assets/06. Models/Props/Tutorial/Prop_Cassette/Prop_Cassette.fbx.meta:6`, `Garage/Garage_Ground.fbx.meta:6`. 씬의 `Garage_Ground` 렌더러 머티리얼 경로가 FBX 자신이다.

## 의견(근거 없는 기대 — 버그 아님)
- 8-1~8-3(팩스 읽기 컷) 동안 모드가 Combat이고 `Player` 입력 맵이 켜져 있다(로그 `pmap=True`). 이때 숫자키를 누르면 헛손질 베기가 컷신에 나간다. Plan은 낙하 동안만 Cutscene으로 정했으니 Plan 위반은 아니다. 다만 의도인지 확인이 필요하다.

## 범위 밖 메모(보고 대상 아님)
- 옛 플레이어 모델, `Rift` 활성(0, 7.5, 12), 드릴 구성·대사 13/16/20 이관 미완, 오노 배우 임시 모델(`EnemyAnimator`), 팩스가 가슴 앞 허공에 고정.
- 드릴 중 `Time.timeScale`이 0.25가 되는 구간이 있다(`TutorialDirector` 첫 노드 슬로우, 기존 동작).

## 미확인
- 실제 키보드로 낙하 중 숫자키 입력(TC-06은 입력 맵 상태로 간접 확인)
- TC-16 공중 `Stop`(에디터 연결 끊김)
- 유닛테스트: 변경이 `*/Core`에 닿지 않아 돌리지 않았다
- 스크린샷: 찍지 않았다(카메라·UI는 상태값으로 확인)

---

# E절 재검증 — 주차장 컷신 Timeline + 대역(Step 10~13)

- 대상: `Plan_TutorialScenario.md` E절 Step 10~13 (검증 = Step 14)
- 씬: `Assets/01. Scenes/Tutorial.unity`(판정 창 0.10 / 0.25 — 런타임 값 확인). 에디터 6000.3.11f1. 플레이 중 리컴파일 없음. 씬은 플레이 전부터 dirty였고 저장하지 않았다.
- 방법: 일시정지 토글을 켠 채 플레이에 넣고(첫 프레임 뒤 멈춤) `Application.onBeforeRender`에 프레임 로거를 건 다음 재개했다. 기록: `Time.frameCount` · `Time.time` · `director.time` · 러너 `stepIndex` · `PlayerModeDirector.Mode` · `CinemachineBrain.ActiveVirtualCamera`/`IsBlending` · 대역 활성 · `HandFax` 활성 · 진짜 플레이어 렌더러 켜진 수/위치/yaw · 대역 `Model` 위치/yaw · 카메라 위치. 그리고 `PatternHandler.OnKeySlash` · `InputHandler.OnKeyPressed`/`OnExploreKeyPressed` · `LandImpulse` SignalReceiver 반응에 런타임 리스너를 붙였다.
- 플레이 2회. Run A = 로그 + 키 주입, Run B = 지정 프레임 자동 일시정지 + 스크린샷 9장 + 첫 드릴 진행 확인.
- 정리: 로거 콜백 제거, 런타임으로 켠 `debugInputEnabled`·`debugAutoPerfect` 끔, 플레이 종료, 일시정지 토글 해제. 종료 뒤 `Time.timeScale=1`, 대역 비활성, 플레이어 (0,7,−10.2) · 렌더러 10/10(에디트 상태 그대로).

## Plan 대조 (E절)

| Step | 상태 | 근거 |
|---|---|---|
| 10 `CutsceneDouble` + 대역 배치 | 완료 | `Character/CutsceneDouble.cs:22-54`(OnEnable = 켜진 렌더러만 끔 / OnDisable = `handOffPoint` 자리·yaw로 옮기고 되켬, 씬 언로드 중엔 안 옮김). `Garage/Kira_CutsceneDouble` 평소 비활성, 루트 = `Animator`(컨트롤러·아바타 없음) + `CutsceneDouble`(player = 플레이어, handOffPoint = `Model`). `Model` = `Humanoid` · `Animator`(humanoid 아바타, 컨트롤러 없음) · `Vrm10Instance` · `VrmAutoBlink`. 전투 컴포넌트(`CharacterActionPlayer` · 무버 둘 · `WeaponHolder` · `PlayerHealth` · `PlayerModeDirector`) 없음. 칼·칼집 복제는 스크린샷 P1에 보인다 |
| 11 `Drop_Path` + Timeline 6트랙 + 바인딩 | 완료 | `TL_Tutorial_GarageDrop` 8.783s. Activation `Double`→대역(0–8.783, Post-playback Inactive) · Animation `Double Path`→대역 루트(`Drop_Path`, `removeStartOffset=False`, Hold) · Animation `Double Motion`→`Model`(StandIdle 0–6.5 · Falling 6.5–7.617 · FallToGround 7.617–8.183, Hold) · Activation `HandFax`(2.5–5.5) · Cinemachine→Main Camera(DropBack 0–2.5 · FaxShoulder 2.5–5.5 · DropBack 5.5–7.274 · DropFall 7.274–8.783, ease-out 0.6) · Signal `LandImpulse` 7.617. `Director_GarageDrop` Play On Awake 끔, 바인딩 6개 전부 채워짐 |
| 12 `cutsceneMode` + 시퀀스 교체 + 슬롯·블렌드 | 완료 | `TimelineStep.cs:29-31,59-64,88-94`, `enterFrame` `:37,44,85`. `Seq_Tutorial` 순서 0 Cue · 1 Cue · **2 Timeline(`DirectorGarageDrop`, cutsceneMode 1)** · 3 Bark · 4 Cue · 5 Highlight · 6 Drill. `requiredBindings`에 옛 슬롯 5개 없음, `DirectorGarageDrop` 있음. `TutorialCameraBlends` = `Cam_DropFall → ANY EaseInOut 0.6` 한 줄 |
| 13 `PlayerDropStep` 제거 · 문서 | 완료 | `.cs`·`.asset`에 `PlayerDrop` 0건(문서만). `SequenceRunnerEditor.cs`는 HEAD와 같다(핸들 제거). `SequenceSystem/CLAUDE.md` §15 대역 + Timeline 항목, 루트 `CLAUDE.md` 폴더 구조(`CutsceneDouble.cs` · Timeline · Steps 목록에서 PlayerDrop 빠짐), Plan B-2/B-3 "E로 대체" 표시 |

## 테스트 케이스 (E절)

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-E01 | 정상 | Tutorial 플레이 | 활성 vcam · `HandFax` 폴링 | DropBack 0–2.5 → FaxShoulder 2.5–5.5(HandFax 켜짐) → DropBack → 사라지는 프레임에 DropFall(E-4, E-6-1) | Pass 2/2. Run A: FaxShoulder dirT 2.508(fax 켜짐) → DropBack 5.529(fax 꺼짐) → DropFall 7.287. Run B: 2.523 / 5.500 / 7.316. 샷 사이 블렌드 없음(컷) |
| TC-E02 | 경계 | TC-E01 | 컷 프레임의 대역 높이 | `Model` y가 4.8을 지나는 프레임에 컷(E-6-1, 7.27s) | Pass. Run A 직전 프레임 dirT 7.259 y 4.953(DropBack) → 컷 프레임 7.287 y 4.664(DropFall). 컷 시각은 클립 경계 7.274에 고정이라 최대 1프레임 늦게 보인다 |
| TC-E03 | 정상 | 착지 뒤 | 활성 vcam · 블렌드 | 끝 0.6초 동안 게임 카메라로 블렌드(E-6-1) | 부분 Pass. dirT 8.195부터 `Cam_FarShoulderRight`로 `IsBlending=True`, 8.783에 끝난다. **단 블렌드 대상 화면이 빈 위층 데크다** → BUG-06 |
| TC-E04 | 정상 | Timeline 재생 중 | `Mode` 폴링 | 재생 내내 `Cutscene`(E-5) | Pass 2/2. f2(dirT 0)부터 대역이 꺼지는 프레임까지 Cutscene, 다음 프레임 Combat |
| TC-E05 | 정상 | Timeline 재생 중 | 진짜 플레이어 렌더러 · 위치 | 렌더러 0/10, 위치 (0,7,−10.2) 유지(E-3) | Pass 2/2. 모든 샘플 `pRend=0/10`, `player=(0.000, 7.000, -10.200)` |
| TC-E06 | 실패 | FaxShoulder 구간(dirT≈5.0) | `InputSystem.QueueStateEvent`로 키 5 누름/뗌 | 헛손질 베기가 안 남(E-5) | Pass. `OnKeyPressed` 0회 · `OnKeySlash` 0회. 같은 방법으로 Combat 모드(t=13.9)에 넣으면 `KEY idx=4` + `SLASH kind=Whiff`가 나와 주입 경로가 유효함을 확인했다(대조군). 참고: Cutscene은 `InputHandler`를 Explore 맵으로 돌려 `OnExploreKeyPressed`가 났다 — Tutorial엔 QA 리스너 말고 구독자가 없어 영향 없음(의견 참고) |
| TC-E07 | 정상 | Timeline 끝 | 대역 · 플레이어 | 대역 꺼짐, 플레이어가 `Model` 자리·방위로, 렌더러 복구(E-3) | Pass 2/2. 대역이 꺼지는 프레임에 `player=(0.022, 0.000, -2.115)` = `model=(0.022, 0.000, -2.115)`, yaw 0 = 0, 렌더러 10/10. 위치 오차 0 |
| TC-E08 | 정상 | TC-E07 | 넘겨주기 순서 | 대역이 옮긴 뒤 모드 복원(E-5, `TimelineStep.Exit`) | Pass. f231 대역 꺼짐·위치 이동(mode 아직 Cutscene, step 2) → f232 Combat. 옮긴 위치를 무버가 덮어쓰지 않았다 |
| TC-E09 | 정상 | TC-E07 | 넘겨주는 순간 화면(스크린샷) | 위치·자세 튐이 없다(E-8 Step 14) | **Fail(카메라)**. 넘겨주는 프레임 화면에 키라가 없다(빈 데크, P7). 위치 값은 튀지 않았지만 자세 연결은 화면으로 확인할 수 없다 → BUG-06 |
| TC-E10 | 정상 | Timeline 끝 | 이후 스텝 | Bark → RunOff → Highlight → 첫 드릴(E-5) | Pass 2/2. 같은 프레임에 step 2 → 6(Bark · Cue · Highlight가 즉시 끝남, 에러 없음). `debugAutoPerfect`로 step 6 드릴 → 8 드릴 → 9 → 10(DialogStep, 입력 대기)까지 진행 |
| TC-E11 | 정상 | 착지 프레임 | `LandImpulse` | Signal → `GenerateImpulse`(E-4) | Pass. Run A 반응 dirT 7.643(마커 7.617, 다음 프레임). 영구 리스너 `CinemachineImpulseSource.GenerateImpulse`(RuntimeOnly). 다음 샘플(dirT 7.679)에서 `Cam_DropFall` 위치 y 0.70 → 0.82, 8.078에 0.70으로 복귀 — 흔들림 확인 |
| TC-E12 | 회귀 | 씬 첫 프레임 | `stepIndex` | Timeline 재생 동안 2에 머문다(E-6-1 `enterFrame`) | Pass 2/2. f1(일시정지 중) step 2 · `director.state=Paused`(에디터 일시정지 때문), 재개 후 f2부터 Playing, dirT 8.783까지 step 2 |
| TC-E13 | 회귀 | 플레이 진입 | 콘솔 | `SerializeReference` 누락 · `SequenceBindings` 슬롯 누락 · 컴파일 에러 없음 | Pass. 해당 메시지 0건, 컴파일 에러 0. 나온 것은 기존 경고뿐: `[Pattern]` 연타 클립 없음 ×2, `[ClipAlignment]` ×2, `[MusicPlayer]` 박 정수배, `[BeatClip]` 슬롯 2개, `[EnemyView]` 배속 상한, "The referenced script (Unknown) on this Behaviour is missing!" ×11 = `UI/Canvas/PatternHandler/Point_1~9 · PatternGuideLine · PatternLine`(옛 패턴인풋 잔재 — E와 무관, 이번 세션 전 플레이에도 같은 경고가 있었다) |
| TC-E14 | 실패 | Timeline 도중 | 러너 `Stop` / 시퀀스 중단 | 대역 꺼짐 → 넘겨주기, 모드 복원(E-3 "BUG-02가 없어진다") | 미실행 |

## 버그 (E절)

### BUG-06: 컷신 끝 0.6초 블렌드와 넘겨주는 순간 카메라가 빈 위층 데크를 비춘다 — **수정됨**

> 수정: 착지 신호(`LandImpulse` SignalReceiver, 7.62s)에 `CutsceneDouble.MovePlayerHere`를 더해 숨은 플레이어를 블렌드 전에 착지점으로 옮긴다. 재확인: dirT 8.36(블렌드 중) 플레이어 (0, 0, −2.01), 렌더러 0, 활성 `Cam_FarShoulderRight` 블렌드 중.

- 심각도: Minor(연출 어긋남). 다만 컷신 마지막 0.6초가 통째로 엉뚱한 곳을 비추고 바로 뒤에 카메라가 크게 움직여 눈에 잘 띈다. E 이전(Step 9 QA TC-03)에는 없던 현상이다(회귀).
- 재현율: 2/2
- 환경: Tutorial 씬, 시퀀스 `Seq_Tutorial` 기본, 디버그 입력 끔
- 재현 스텝:
  1. `Tutorial.unity`를 열고 플레이한다(아무 키도 누르지 않는다).
  2. 대역이 착지한 뒤(`Director_GarageDrop.time` 8.2초 부근부터) 화면을 본다.
  3. Timeline이 끝나는 순간(8.8초 부근)과 그 뒤 0.5초 동안 화면을 본다.
- 기대 결과: 마지막 0.6초 동안 `Cam_DropFall`(착지한 키라)에서 게임 카메라로 블렌드하고, 게임 카메라가 착지한 키라를 잡는다. 넘겨줄 때 대역 → 진짜 플레이어가 같은 자리에서 이어져 보인다(Plan E-6-1 "카메라 복귀 0.6s 블렌드는 Timeline 안에서", E-8 Step 14 "넘겨주기 순간 튐").
- 실제 결과:
  - 블렌드 대상 `Cam_FarShoulderRight`가 아직 데크 위(0,7,−10.2)에 숨어 있는 진짜 플레이어를 잡고 있다. 0.6초 동안 카메라가 착지점 근처 (2.52, 0.81, 3.92)에서 데크 뒤 위쪽 (3.37, 10.41, −14.28)으로 올라가고, 끝 화면이 **빈 위층 데크**다(P6 · P7). 넘겨주는 프레임(f231)에 키라가 화면에 없다.
  - 넘겨준 뒤 카메라가 한 프레임 만에 약 5.3m 내려가고(f232 (3.51, 11.77, −13.27) → f233 (6.21, 6.54, −11.17)) 약 0.5초 동안 지면 쪽으로 미끄러진다(P8 → P9).
- 증거:
  - 로그(Run B): `f=225 dirT=8.604 cam=Cam_FarShoulderRight blend=True player=(0.000, 7.000, -10.200) camPos=(5.83, 8.74, -9.60)` … `f=230 dirT=8.783 camPos=(3.37, 10.41, -14.28)` / `f=231 dbl=False player=(0.022, 0.000, -2.115)` / `f=233 camPos=(6.21, 6.54, -11.17)`. Run A도 같은 패턴(f300 dirT 8.527 camPos (6.58, 7.09, −5.55) → f309 넘겨주기 (3.40, 10.40, −14.25)).
  - 스크린샷(1280×720, 임시 폴더라 지워질 수 있다): `C:\Users\tw.kim\AppData\Local\Temp\claude\4086480107d48d44\5d824716-c1fd-4ddb-a82a-2800d1d0ce6b\scratchpad\shot_P5.png`(dirT 8.07 착지 — 정상) · `shot_P6.png`(dirT 8.60 블렌드 끝 — 빈 데크) · `shot_P7.png`(넘겨주는 프레임 — 빈 데크) · `shot_P8.png`(+4프레임, 카메라 하강 중) · `shot_P9.png`(+15프레임). 같은 폴더에 P1(DropBack) · P2(FaxShoulder) · P4(첫 DropFall 프레임)도 있다.
  - `Cam_FarShoulderRight` Follow/LookAt = `Camera/CameraTargetGroup`.
- 추정 원인(경로는 로그와 데이터로 확인, 고쳐 보는 실험은 하지 않음): 게임 카메라가 `CameraTargetGroup`을 따라가는데, 진짜 플레이어는 `CutsceneDouble.OnDisable`(= Timeline 끝, 8.783s)에야 착지점으로 옮겨진다. 블렌드 구간(8.183~8.783)은 그보다 앞이라 게임 카메라가 데크 위 플레이어를 잡은 채로 블렌드되고, 넘겨준 뒤에는 카메라 댐핑 때문에 새 위치까지 따라 내려간다. Step 9 때는 `PlayerDropStep`이 진짜 플레이어를 직접 내려서 블렌드 시점에 이미 지면에 있었다.

## 의견 (E절, 근거 없는 기대 — 버그 아님)
- **드릴 시작 프레임 회전 튐**: 넘겨준 뒤 두 번째 프레임(f233, step 6 드릴 시작)에 진짜 플레이어 yaw가 0 → 127.0으로 한 프레임 만에 바뀌고 바로 이동을 시작한다(교전 이동 — `PlayerCombatMover`로 보인다, 확인 필요). 넘겨주기 자체(TC-E07)는 튀지 않았다. Plan에 드릴 시작 방위 규정이 없어 의견으로 둔다. BUG-06이 고쳐져 카메라가 키라를 잡으면 이 회전이 화면에 보이게 된다.
- **Cutscene 모드의 숫자키는 Explore 경로로 간다**: `PlayerModeDirector.ApplyMode`가 Combat이 아니면 `InputHandler`를 Explore로 돌리므로 컷신 중 숫자키가 `OnExploreKeyPressed`로 나간다. Tutorial엔 구독자가 없어 무해하다. 탐색 씬(`ExploreCombatDirector`가 듣는 곳)에서 `TimelineStep.cutsceneMode`를 쓰면 컷신 중 숫자키가 탐색 개시 링에 닿을 수 있다 — 그 씬에 붙일 때 확인 필요.
- 대역의 착지 끝 자세와 진짜 플레이어 Idle의 연결(E-3 "착지 클립 끝 자세 ≈ 서 있는 자세")은 BUG-06 때문에 넘겨주는 프레임이 화면에 안 잡혀 눈으로 판정하지 못했다.

## 미확인 (E절)
- TC-E14 Timeline 도중 중단(`Stop`) 경로 — 실행하지 않았다.
- 실제 키보드 입력: `InputSystem.QueueStateEvent` 주입으로 대신했다(Combat 대조군에서 같은 주입이 `OnKeySlash`를 내는 것을 확인했다).
- 유닛테스트: 변경이 `*/Core`에 닿지 않아 돌리지 않았다.
- 범위 밖으로 알려진 것(빨간 Rift, 옛 드릴, 임시 오노 모델)은 기록하지 않았다.

---

# F절 검증 — 사무실 → 낙하 · 이어폰 · 워크맨 · 하드 컷(Step 15~19, 검증 = Step 20)

- 대상: `Plan_TutorialScenario.md` F절 Step 15 · 15-1 · 16 · 17 · 18 · 18-1 · 19
- 씬: `Assets/01. Scenes/Tutorial.unity`(에디터 6000.3.11f1). 플레이 중 리컴파일 없음. 씬은 저장하지 않았다(플레이 종료 뒤 에디터가 씬을 dirty로 표시한다 — 이번 세션에서 에디트 모드 쓰기는 하지 않았다).
- 방법: 에디터 일시정지를 켠 채 플레이에 넣고(f1에서 멈춤) PlayerLoop `PostLateUpdate`에 프레임 로거를 붙인 뒤 재개했다. 상태가 바뀌는 프레임만 기록: `Time.frameCount` · `Time.time` · 러너 `stepIndex` · `CinemachineBrain.ActiveVirtualCamera`/`IsBlending` · `TapeMusic`/`OfficeScore`/`OfficeAmbience`의 활성·`isPlaying`·`volume`·`FadeFactor`·로우패스 · 재생 중인 `PlayableDirector` · `ScreenFader` 알파. `Application.logMessageReceived`로 경고·에러도 같은 로그에 받았다.
- 숫자키는 `PatternHandler.HandleKey(index, false)`를 리플렉션으로 불러 넣었다(에디터 업데이트 틈에 들어간다 — Input System 이벤트 경로 자체는 E절 TC-E06에서 확인됨).
- 플레이 6회: R1 정상 진행(누름 → 낙하 → 첫 드릴, 볼륨·일시정지 경로), R2 · R3 이른 키 입력, R4 러너 `Stop`(WaitInput 대기 중), R5 러너 `Stop`(AudioFade 대기 중 — PlayerLoop 훅으로 step 9 경과 0.5초에 자동 호출), R6 페이드 도중 Music 채널 변경(같은 방식).
- 정리: 로거·훅 PlayerLoop 항목 제거, AppDomain 데이터 비움, 에디터 일시정지 해제, Music 볼륨 원래 값(0.15)으로 되돌림, 런타임에 만든 `QA_PauseProbe` 파괴, 플레이 종료.

## Plan 대조 (F절)

| Step | 상태 | 근거 |
|---|---|---|
| 15 `AudioFadeStep` + 구동 컴포넌트 + `FadeFactor` | 완료 | `SequenceSystem/Steps/AudioFadeStep.cs:19-71`(필드 6개 F-2 그대로, `Exit`은 `waitForEnd`일 때만 `Finish`) · `SequenceSystem/AudioFadeDriver.cs:38-110`(선형 음량 · 지수 로우패스 `:109` · 없으면 `AudioLowPassFilter`를 붙임 `:56-61` · `Time.deltaTime` `:77` · `MusicPlayer`면 `FadeFactor` `:104`). `Audio/MusicPlayer.cs:39-55` `FadeFactor` + `VolumeFactor` 오버라이드. `SequenceSystem/CLAUDE.md` §15 "소리 페이드는 `AudioFadeStep`" 한 줄. F-6대로 드라이버는 끝나면 지우지 않고 `enabled=false` |
| 15-1 `PauseDirector` 곡 멈춤 | 완료 | `UI/PauseDirector.cs:100,114,120-138` — `FindObjectsByType<MusicPlayer>` 중 재생 중인 것만 `Pause` + 목록, `Resume`은 목록만 `UnPause` |
| 16 사무실 세트 | 완료 | 씬 루트 `Office` (0,0,−60). 프롭 최장변 실측: 책상 1.24m(목표 1.2) · 의자 0.95 · 캐비닛 1.30 · 블라인드 창 1.40 · 형광등 1.20 · 팩스 0.36(목표 0.35). Floor · Wall_Back · Wall_Left · Ceiling · Light_Fluorescent · Light_NeonSpill · `Kira_OfficeActor` · `Prop_Walkman`(자식 Body · Buttons · Cassette · Glass · PlayButton). 카메라 넷은 `Camera/OfficeCams/`(F-6) |
| 17 SFX · 소리 오브젝트 | 완료 | `10. Sounds/VFX/Walkman_PlayClick.wav` 있음. `OfficeAmbience`(Downtown 앰비언스, Loop, PlayOnAwake, 2D, 0.6, 로우패스 있음, 평소 꺼짐) · `OfficeScore`(`Tutorial_PreBattle`, `MusicPlayer` bpm 85 · playOnStart · volumeScale 1, 평소 꺼짐) · `Manager/TapeMusic`(`Tutorial_OldTape`, bpm 120 · playOnStart · volumeScale 1, 평소 꺼짐 — F-6 재사용) |
| 18 `TL_WalkmanPress` · Impulse · Cut | 완료 | 0.5s, GameTime, wrap None. AudioTrack `Click`(Walkman_PlayClick 0.00–0.25, **바인딩 없음** — 의견 참고) · ActivationTrack `TapeMusic`→`TapeMusic`(0.00–0.50, Post-playback **Active**) · SignalTrack 마커 0.00. `Office/WalkmanImpulse` 있음. `TutorialCameraBlends`: ANY → 사무실 샷 4개 Cut + `Cam_Walkman → Cam_DropBack` Cut |
| 18-1 `Seq_Tutorial` 앞부분 | 완료(F-6 차이 1) | 0 FadeIn · 1 Act OfficeAmbience · 2 Act OfficeScore · 3 PrewarmStage · 4 PrepareStage×3 · 5~7 샷(3s/3.5s/0.8s) · 8 AudioFade OfficeScore · 9 AudioFade OfficeAmbience · 10 Cam_Walkman · 11 WI any · 12 TL_WalkmanPress · 13 OfficeCams 끔 · 14 TL_GarageDrop … 38 FadeOut · 39 `TapeMusic`=False. `KeyCap_Any` 스텝 없음 = F-6에 기록된 차이 |
| 19 `Scenario_Tutorial.md` | 완료(문서 불일치 1) | 4~6행 · 59행 갱신됨. 단 5 · 6행이 아직 `Act KeyCap_Any 켬/끔`을 스텝으로 적는다 — 실제 시퀀스엔 없다(F-6). Plan F-1 표도 같다 |

## 테스트 케이스 (F절)

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-F01 | 정상 | Tutorial 플레이 | 1~3 구간 소리 상태 | 앰비언스 + 전투 전 곡이 같이 흐른다(F-1 1~3) | Pass 6/6. step 1·2가 같은 프레임에 둘 다 `on/play`. `OfficeScore` volume = Music 0.15 × 1 × ff 1 |
| TC-F02 | 정상 | TC-F01 | step 8·9 동안 두 소스 폴링 | 1.2초 동안 같이 먹먹해지며 0, 로우패스 → 600, 끝에 둘 다 Stop(F-1 4, F-2) | Pass. R2: step 9 진입 t=7.354 → 둘 다 Stop t=8.562(1.21s), 같은 프레임. 중간값(R6) ff 0.57 · lp 4655(두 소스 같은 값) → ff 0.33 · lp 1940. 끝: `OfficeScore` ff 0 · v 0 · lp 600, `OfficeAmbience` v 0 · lp 600 |
| TC-F03 | 정상 | step 11 | 재생 중인 AudioSource 전체 | 무음(F-1 5) | Pass. R3 step 11에서 `isPlaying` 소스 0개 |
| TC-F04 | 정상 | step 11 | 활성 vcam | `Cam_Walkman`(F-1 5) | Pass 6/6. step 11 진입 다음 프레임부터 `Cam_Walkman`, 대기 내내 유지(R1 49초) |
| TC-F05 | 경계 | step 11 | 키 주입 직후 프레임 vs `TapeMusic` 재생 프레임 | 같은 프레임(F-1 6, Step 20) | Pass 2/2. R1: 주입(f2075 뒤) → f2076에 step 12 · `Director_WalkmanPress` Playing · `TapeMusic` on/play · volume 0.15. R2: f373 → f374 동일. 러너 `Update`가 그 프레임에 WI 통과 → `director.Play()` → Activation이 같은 프레임에 켠다. `Click` 클립도 0.00 시작(소리는 듣지 못함) |
| TC-F06 | 경계 | TC-F05 | `Cam_Walkman` → `Cam_DropBack` 사이 프레임 | 하드 컷, 게임 카메라 프레임이 끼지 않는다(F-1 8, F-6) | Pass 2/2. R1 f2088 `Cam_Walkman`(step 12 끝) → f2089 `Cam_DropBack`(step 14, 블렌드 아님). 사이에 `Cam_ShoulderBack` 0프레임 |
| TC-F07 | 회귀 | 낙하 Timeline 끝 | 활성 vcam · 사무실 vcam 상태 | 게임 카메라, 사무실 카메라가 다시 이기지 않는다(F-6) | Pass 2/2. 블렌드 뒤 `Cam_ShoulderBack`. 사무실 vcam 넷은 우선순위 15~18인 채 비활성(`OfficeCams` 꺼짐) |
| TC-F08 | 정상 | 누름 뒤 | `TapeMusic`을 낙하 · 첫 드릴까지 폴링 | 끊기지 않고 이어진다(F-1 8) | Pass 2/2. f2076부터 드릴 step 18 대기(R1 t=132s)까지 `on/play` 유지, 재시작 없음 |
| TC-F09 | 정상 | 드릴 중(step 18) | `SoundManager.SetVolume(Music, 0.5배)` → 원래대로 | `TapeMusic` 음량이 따라간다(Step 20) | Pass. 0.150 → 0.075 → 0.150 |
| TC-F10 | 정상 | 사무실 구간(step 6) | 같은 절차 | `OfficeScore`는 따라가고 앰비언스는 안 묶인다(F-3) | Pass. `OfficeScore` 0.150 → 0.075 → 0.150, `OfficeAmbience` 0.6 그대로 |
| TC-F11 | 경계 | 페이드 도중(step 9, 경과 0.5s) | Music 2배 → 0.3초 뒤 원래대로 | 채널 변경이 페이드를 되돌리지 않는다(F-2 `FadeFactor` 이유) | Pass. ff 0.57에서 v 0.085 → 0.171(=0.30×0.57), 페이드 계속(ff 0.33), 복원 뒤 v 0.049(=0.15×0.33). 끝은 정상 0 · Stop |
| TC-F12 | 실패 | step 5~9(사무실 샷 · 페이드) | 숫자키 주입 — R2: step 6 · 9 / R3: step 6 | 아무것도 건너뛰지 않고, 곡이 일찍 안 시작되고, 드릴이 안 깨진다 | Pass 2/2. 샷 시간 그대로(step 6 → 7 3.5s), `TapeMusic` off 유지, step 11 대기 정상, 이후 첫 키에 정상 진행 → step 18 드릴 진입. 주입 직후 재생 중인 소리는 사무실 두 소스뿐. 경고·에러 0. (`InputHandler.Mode`가 사무실 구간에 `Combat`이라 실제 키도 `PatternHandler`까지 간다 — 판정 대상이 없어 헛손질로 끝난다) |
| TC-F13 | 실패 | step 9 대기 중(경과 0.5s) | `SequenceRunner.Stop()` | 기다리던 페이드는 목표값으로 즉시, 안 기다리던 페이드는 계속(F-2 "러너 Stop 경로") | Pass. R5 Stop 프레임에 `OfficeAmbience` v 0 · lp 600 · Stop, 드라이버 꺼짐. `OfficeScore`(waitForEnd 끔)는 계속 줄어 t=8.569에 0 · Stop. 경고·에러 0. 참고: Stop 뒤 화면은 `Cam_KiraOffice`에 남는다(의견) |
| TC-F14 | 정상 | 드릴 중 | `PauseDirector`로 일시정지 → 재개 | 곡 멈춤/재개(F-4, Step 20) | **미실행(이 씬에서 불가)**. Tutorial엔 `PauseDirector`도 `ChartPlayer`도 없다(F-6) — 붙여도 `Pause()`가 `chartPlayer == null`에서 돌아간다(`PauseDirector.cs:92`). 대신 런타임으로 붙인 `PauseDirector`의 `PauseMusicPlayers`/`ResumeMusicPlayers`를 리플렉션으로 불렀다: `TapeMusic`만 목록에 들고(1개) 멈춤, `tape.time` 81.813 고정, 재개 뒤 같은 위치에서 재생. 멈춰 있던 `OfficeScore`는 살아나지 않음 — 이 부분은 Pass |
| TC-F15 | 정상 | step 38 FadeOut 뒤 | `TapeMusic` | 22에서 곡 멈춤(F-3) | 미실행(정적 확인만). step 39 `SetActive TapeMusic=False`가 38 FadeOut 바로 뒤에 있다. 드릴을 끝까지 진행하지 않았다(40 `UnlockStep`이 진행도를 PlayerPrefs에 쓰므로 건너뛰기로 도달시키지 않았다) |
| TC-F16 | 회귀 | 전 구간 | 로그로 받은 경고·에러 | F 관련 에러 0 | Pass. R1~R6 동안 받은 것은 기존 `[BeatClip] 슬롯 2개` 경고(f1)뿐. `Tutorial_PreBattle` 박 경고는 에디트 모드 `OnValidate`(알려진 것) |
| TC-F17 | 경계 | 씬 시작 | 첫 프레임들의 활성 vcam · 페이더 | 시나리오 1의 사무실 샷부터 보인다(F-1 1~3) | **Fail** → BUG-07 |

## 버그 (F절)

### BUG-07: 씬 시작 직후 주차장(게임 카메라)이 비친 뒤 사무실로 바뀐다
- 심각도: Minor(연출 어긋남)
- 재현율: 6/6(에디터에서 바로 플레이)
- 환경: Tutorial 씬, `Seq_Tutorial` 기본, 디버그 입력 끔
- 재현 스텝:
  1. `Tutorial.unity`를 열고 에디터 일시정지(Pause 버튼)를 켠 채 Play를 누른다.
  2. Step 버튼으로 한 프레임씩 넘기며 Game 뷰를 본다.
- 기대 결과: 첫 화면이 시나리오 1의 사무실 샷(`Cam_FaxClose`)이다 — Plan F-1 1~3 "기존 시나리오 그대로" · `Scenario_Tutorial.md` 1(사무실 페이드 인).
- 실제 결과: f2 · f3 두 프레임 동안 활성 vcam이 `Cam_ShoulderBack`(주차장 게임 카메라)이고 페이더는 투명하다. f4부터 `Cam_FaxClose`. 에디터 실측 약 0.1초.
- 증거: 로그 `f=2 t=0.000 fade=clear step=0 cam=Cam_ShoulderBack` / `f=3 t=0.020 fade=clear step=5 cam=Cam_ShoulderBack` / `f=4 t=0.113 step=5 cam=Cam_FaxClose`(R2 · R3 · R5 · R6 같음).
- 추정 원인(코드 경로로 확인): 사무실 첫 샷이 step 5 `CameraShotStep`에서야 걸린다. 그 앞 step 0 `ScreenFadeStep(In)`은 페이드가 끝나야 넘어가는데, 에디터 직행에서는 `ScreenFader.Awake`가 알파 0으로 시작해 FadeIn이 곧바로 끝나고, step 5의 우선순위가 Brain에 반영되기 전 프레임이 게임 카메라로 그려진다.
  - 잠재 위험(정적 분석, 재현 안 함): 다른 씬에서 `SceneTransition`으로 덮인 채 들어오면 FadeIn 0.4초 **내내** 주차장이 보인 뒤 사무실로 컷된다(FadeIn이 끝나야 step 5가 시작한다). 지금은 Tutorial이 Build Settings에 없고 이 씬을 로드하는 코드가 없어 실제 경로는 에디터 직행뿐이다.

## 의견 (F절, 근거 없는 기대 — 버그 아님)
- **「딸깍」이 SFX 볼륨 설정을 안 따른다**: `TL_WalkmanPress`의 Audio 트랙 `Click`은 바인딩이 없다 — Timeline 기본 출력으로 재생되므로 `SoundManager` 채널(SFX · Master) 값을 무시한다. Plan에 채널 규정이 없어 의견으로 둔다.
- **러너 `Stop` 뒤 사무실 카메라가 남는다**: R4(step 11) · R5(step 9) 모두 Stop 뒤 `Cam_Walkman` / `Cam_KiraOffice`가 계속 이긴다(샷 `restoreOnExit` 끔, `OfficeCams`는 step 13에서야 꺼진다). 지금 `Stop`을 부르는 코드는 없어(`SequenceRunner.Play` 재시작 경로만) 실사용 영향은 없다. 같은 이유로 재시작(`Play`) 때 `OfficeScore`는 이미 활성이라 `OnEnable`이 안 돌고 `FadeFactor`가 0에 남아 전투 전 곡이 안 들린다(R3 재시작에서 관찰).
- **이른 키 입력의 보이지 않는 결과**: 사무실 구간(`holdMode Keep` → `Combat`)의 숫자키는 헛손질 베기로 처리돼 주차장의 진짜 플레이어가 칼을 휘두른다(화면엔 안 보인다). 같은 키 연속 횟수(`pressCount`)도 쌓인다 — 드릴 쪽 리셋 여부는 확인 필요. 시퀀스 흐름에는 영향 없음(TC-F12).
- 드릴 첫 노드 슬로우(`TutorialDirector`, `Time.timeScale` 0.25) 동안 `TapeMusic`은 원래 속도로 흐른다 — F 이전부터의 동작이라 기록만 한다.

## 미확인 (F절)
- TC-F14 실제 일시정지 키(`PauseDirector.Pause/Resume`) 경로 — 이 씬엔 `PauseDirector` · `ChartPlayer`가 없다. 탐색 씬 BGM 일시정지(F-4 "의도한 변화")도 확인하지 않았다.
- TC-F15 step 39에서 곡이 멈추는 것 — 드릴 끝까지 진행하지 않았다(정적 확인만).
- 소리 자체(「딸깍」 · 먹먹함 · 곡 음색)는 듣지 못했다 — AudioSource 상태 · 음량 · 로우패스 값 · 타이밍으로만 판정했다. 화면 튐(`WalkmanImpulse`)은 카메라 위치를 기록하지 않아 확인하지 못했다.
- 키 입력은 `HandleKey` 리플렉션 주입이다 — Input System 이벤트(프레임 시작) → 러너 `Update` 순서라 실제 키도 같은 프레임일 것으로 추정한다(확인 필요).
- 유닛테스트: 변경이 `*/Core`에 닿지 않아 돌리지 않았다.

---

## F 재검증 (F-7: BUG-07 수정 · 글 안내 제거 · 연타 바크 · Point_1~9 삭제)

- 씬: `Tutorial.unity`(판정 창 0.10/0.25), 에디터 6000.3.11f1. 플레이 중 리컴파일 없음. 코드·씬·에셋은 수정하지 않았고 씬은 저장하지 않았다.
- 방법: 에디터 일시정지를 켠 채 플레이에 넣고 PlayerLoop `PostLateUpdate` 로거를 붙인 뒤 재개(첫 샘플은 f2 — f1은 못 본다, 앞선 F절과 같은 한계). 기록: `Time.frameCount` · `Time.time` · 러너 `stepIndex` · `CinemachineBrain.ActiveVirtualCamera` · `CombatBarkView` 활성 텍스트와 화면 좌표 · `TutorialHighlightView` 캡션/켜짐/링 좌표(`LaneCenter`와 비교) · `DialogUI` 활성 · `Application.logMessageReceived`.
- 플레이 5회: R1 전체 진행(오토플레이 사용), R2 · R3 카메라만 10초, R4 전체 진행 + 좌표 측정(오토플레이), R5 오토플레이 없이 수동 키로 드릴 판정.
- 오토플레이는 `PatternHandler.debugInputEnabled`/`debugAutoPerfect`를 리플렉션으로 켰고(스텝 12에서 `HandleKey(0,false)` 한 번 주입 뒤), 판정 경로 확인은 R5에서 `HandleKey(index,false)`로 직접 넣었다.
- 시퀀스 구조 실측(`Seq_Tutorial` 0~35): 0 CameraShot · 1 ScreenFade · 2~3 SetActive · 4~5 TutorialCue · 6~8 CameraShot · 9~10 AudioFade · 11 CameraShot · 12 WaitInput · 13 Timeline · 14 SetActive · 15 Timeline · 16 Bark · 17 TutorialCue · 18~23 PatternDrill · 24 TutorialCue · 25~26 PatternDrill · 27 Bark · 28 Highlight · 29 TutorialCue · 30 PatternDrill · 31 Highlight · 32 ScreenFade · 33 SetActive · 34 Unlock · 35 LoadScene. `DialogStep` 0개, `HighlightStep` 2개(28 · 31).

| ID | 분류 | 항목 | 결과 |
|---|---|---|---|
| TC-F18 | 회귀 | BUG-07: 첫 샘플부터 활성 vcam | **Pass 5/5** (R1~R4 + R5). 매번 `f=2 t=0.000 cam=Cam_FaxClose`, `f=3`도 `Cam_FaxClose`(step 1 → 6으로 즉시 넘어감), 이후 `Cam_FaxInsert`(t≈3.03) → `Cam_KiraOffice`(t≈6.53). `Cam_ShoulderBack`은 낙하 Timeline 끝(t≈26~42, step 15 이후) 전에는 한 번도 안 나온다. 한계: f1은 샘플 못 함(수정 전 BUG-07도 f2부터 보였으므로 같은 조건에서 확인된 것) |
| TC-F19 | 정상 | 글 안내(캡션 4 · 대사 5) 미표시 | Pass 3/3(R1 · R4 · R5). 전 구간 `DialogUI` 활성 0프레임, 하이라이트 캡션 텍스트 항상 빈 문자열. 하이라이트는 step 30 · 31 구간에서 링만 켜짐 |
| TC-F20 | 회귀 | 제거된 스텝 자리에서 드릴이 멈추지 않는다 | Pass 3/3(R1 · R4 · R5). R4 기준 진행: 18 → 19 → 20 → 21 → 22 → 23 → 25 → 26 → 30 → 32(24 · 27~29는 즉시 통과 스텝이라 샘플에 안 잡힘). 정체 구간은 드릴 자체의 소요(1.5~5초)뿐. R5에서 변칙타 뒤 드릴 18이 재시도(step 18 유지)되고 다음 시도에 통과해 step 19로 진행 |
| TC-F21 | 정상 | 연타 바크가 오른쪽 `CombatBarkView`에 뜬다 | Pass 2/2(R1 · R4). `아무 숫자키나 빠르게 연타`가 step 30 진입 직후 1프레임 뒤(R4 f2385)부터 약 3.2초(R1 f3295 → f3412) 표시. 화면 좌표 x=0.75 y=0.49 — 같은 창의 다른 대사(경호원/오노)와 같은 x. 화자 이름 칸 없음 |
| TC-F22 | 정상 | 캡션 없는 강조 링이 연타 드릴 앞에 뜬다 | Pass 2/2. step 30 진입 프레임(R4 f2384)에 하이라이트 켜짐(`hlOn=True`), 캡션 빈 문자열, 링 화면 좌표 (0.50, 0.22) = `LaneCenter`와 동일. 바크가 끝난 뒤에도 드릴이 끝나(step 32)서 꺼질 때까지 유지 |
| TC-F23 | 회귀 | `Point_1~9` 삭제 후 오류 없음 | Pass. 5회 플레이 동안 Missing/NullReference 에러 0. `PatternHandler` 자식은 3개만 남음 |
| TC-F24 | 정상 | 레인 · 입력 판정 정상 | Pass(R5). 드릴 18 노드 0~2, 19 노드 0~3, 20 노드 0~3: 링 키를 예정 시각 ±0.01초에 넣으면 `SLASH Matched` + `JUDGED Perfect keyMatched=True`(예 f1606 t=33.192 / 예정 33.198, 키 4). 의도적으로 다른 키(6 대신 7) 입력 → `OffKey` 변칙타, `keyMatched=False`, 패턴 진행·재시도. 사무실 구간의 키(f1038)는 `Whiff`(판정 대상 없음, 기존 동작) |

### 버그
- 새 버그 없음. **BUG-07은 수정 확인(Pass)**.

### 관찰(버그 아님 · 확인 필요)
- 플레이 때마다 경고 `The referenced script (Unknown) on this Behaviour is missing!` 2건이 찍힌다. 에디트 모드 검사로 위치 확인: `UI/Canvas/PatternHandler/PatternGuideLine` · `PatternLine` 각 1개(F-7이 지운 `Point_*`가 아니라 형제 오브젝트). 이번 변경 전부터 있었는지는 확인하지 못했다(앞선 F절 TC-F16은 이 경고를 적지 않음) — **확인 필요**.
- 방어 · 회피 글 안내가 빠졌으므로(Plan F-7 ⚠) 방어 드릴 구간엔 안내가 전혀 없다. Plan이 후속 작업으로 적은 항목이라 기록만 한다.
- 경고 `[EnemyDirector] 무대에 적이 없는데 처치 패턴이 남아 있습니다…`가 드릴마다 나온다(F절 이전부터 있는 튜토리얼 무대 구성 경고로 추정 — 이번 변경 범위 밖, 확인 필요).

### 부작용 기록 (QA가 남긴 것)
- **R1 · R4에서 오토플레이로 시퀀스 끝까지 진행해 step 34 `UnlockStep`이 실행됐다**(R1은 step 35 `LoadSceneStep`으로 탐색 씬까지 로드됨). `GameProgress`가 에디터 PlayerPrefs에 플래그 `tutorial_done`(키 `Progress.Flag.tutorial_done`)을 썼다. 실행 전 값은 확인하지 못했다. 필요하면 `GameProgress`의 초기화(`DeleteAll`) 또는 해당 키 삭제로 되돌려야 한다 — QA는 이전 값을 몰라 건드리지 않았다. R4는 step 32에서 일시정지해 그 이후는 안 갔고, R5는 step 20에서 멈췄다.
- 정리: 로거 · 훅은 플레이 종료와 함께 사라졌고(도메인 리로드) 직렬화 값은 바꾸지 않았다. 에디터는 플레이 종료 상태.

### 미확인 (F 재검증)
- 첫 렌더 프레임(f1) 자체는 샘플하지 못했다(일시정지 해제 뒤 첫 `PostLateUpdate`가 f2). 스크린샷으로 화면을 직접 보지는 않았고 vcam 활성 상태로만 판정했다.
- 연타 드릴(step 30)에서의 실제 연타 판정은 R5에서 안 갔다(오토플레이 R1 · R4에서 드릴 통과는 확인, 개별 타격 판정은 미확인).
- 바크의 화면 모양(폰트 · 겹침)은 눈으로 확인하지 않았다 — 좌표와 텍스트만.


---

## G절 QA (Plan G · Step 21~25: 주차장 데크 3층 구조 · 낙하 뒤 0.5초)

- 씬: `Tutorial.unity`(판정 창 0.10/0.25 — 컷신 구간이라 판정과 무관), 에디터 6000.3.11f1. 플레이 중 리컴파일 없음. 코드·씬·에셋·PlayerPrefs는 건드리지 않았고 씬은 저장하지 않았다.
- 방법: 정적 검사(에디트 모드 eval — 메시 정점 · 렌더러 바운드) + 플레이 3회(R1 로그, R2 로그 + 대역 켬/끔 같은 프레임 픽셀 비교, R3 핸드오프 이후까지). 에디터 일시정지를 켠 채 플레이에 넣고 PlayerLoop `PostLateUpdate` 로거를 붙인 뒤 재개. 기록: `Time.frameCount` · `Time.time` · `PlayableDirector.time`(dirT) · `CinemachineBrain.ActiveVirtualCamera` · 대역 위치/렌더러 바운드 · 진짜 플레이어 위치/방위/렌더러 · 임펄스 활성(`CinemachineImpulseManager.GetImpulseAt`). 웍맨 대기 스텝(12)에서 `PatternHandler.HandleKey(0,false)` 리플렉션 주입, 스텝 18(첫 드릴) 진입 120프레임 뒤 자동 정지 — `Unlock 'tutorial_done'`(34)에 가지 않았다.
- 화면 캡처: 브레인 카메라를 `Camera.Render`로 960x540 PNG 렌더(UI 제외, 필름 룩 포함). 경로(세션 scratchpad): `...\scratchpad\shots1`(R1) · `shots2`(R2) · `shots3`(R3). 핵심: `shots3\dbl_on_*.png` / `dbl_off_*.png`, `shots1\cam_Cam_DropBack_427.png` 등. 로그: `...\scratchpad\g_log_run2.txt`(R2 · 켬/끔 비교) · `g_log.txt`(R3).
- 스텝 실측: 12 WaitInput → 13 → 15 Timeline(낙하) → 18 PatternDrill.

### Plan 대조 (G절)

| Step | 상태 | 근거 |
|---|---|---|
| 21 데크 재제작(2F · 깊이 16m · 경사로 · 계단실 · 입구 · 표지) | 완료 | `Garage/Garage_Deck` 바운드 x −13.4..17.03, y 0..9.8, z −28.5..−7.83. 정점 최근접 원점 거리 9.08(앞 난간 (−0.03, 4.38, −9.08)). 깊이는 −9 ~ −28.5(G-1 표의 −25와 다르나 G-4가 뒤 한 줄을 늘렸다고 적음 — Plan 본문 갱신 범위). DropFall 렌더에서 2F 슬래브 · 「2F」 표지 · 난간 · 아래층 형광등 확인 |
| 22 Unity 배치(2F 차 · 조명 · 펜스) | 완료 + 결함 2건 | `Garage/Cars/Car2F_A`(−5.63, 3.5, −11.6) · `Car2F_B`(3.38, 3.5, −22.2, 180도). 1F 차 2대(z −13.4)는 기둥과 안 겹침. 2F 차 둘은 BUG-08/09 |
| 23 Timeline 0.5초 + `Drop_Path` 정지 | 완료 | 실측 아래(TC-G1~G4). timeline duration 9.683 |
| 24 문서 | 대조하지 않음(이 QA 범위 밖) | — |

### 테스트 케이스 (G절)

| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-G1 | 정상 | 웍맨 대기(스텝 12)에서 키 주입 → 낙하 Timeline | dirT · 활성 vcam을 프레임마다 기록 | DropBack → FaxShoulder → DropBack → DropFall(Plan G-2) | **Pass 3/3**. R1: DropBack@dirT 0 → FaxShoulder@2.503 → DropBack@5.503 → DropFall@8.186 → ShoulderBack@9.101. R2 · R3도 같은 순서(2.515 / 5.511 / 8.236 / 9.088, 프레임 간격 0.02~0.1초 안) |
| TC-G2 | 경계 | 같은 구간 | 두 번째 DropBack에서 대역이 사라진 뒤 컷까지의 시간 | 약 0.5초 빈 가장자리 뒤 컷(G-2) | **Pass 3/3**. 대역 윗끝(top)이 옥상 7.0 아래로 내려가는 dirT 7.624, y 4.80 정지 시작 7.686. 컷은 8.186(R1) / 8.236(R2 · R3). 정지 구간 7.686~8.164 ≈ 0.48초, top ≤ 7.0 기준 사라짐~컷 ≈ 0.56초 |
| TC-G3 | 실패(숨김 판정) | 정지 구간 | 같은 프레임에서 대역 렌더러 켠 채 / 끈 채 `Camera.Render` 두 번 → 픽셀 차이(채널 합 > 24) | 정지 중 대역이 화면에 없다 → 차이 0 | **Pass(R2에서 4점 측정)**. dirT 7.702 · 7.804 · 8.004 · 8.127 모두 diffPixels=0. 대조군: 7.309 = 2086 · 7.530 = 1886픽셀(떨어지는 중엔 보임). 정지 중 대역 위치 (0, 4.80, −4.52), top 6.49 |
| TC-G4 | 정상 | DropFall 구간 | 착지 시각 · `LandImpulse` · 위치 | 대역이 착지점에 닿는 프레임에 임펄스 | **Pass 3/3**. 대역 y=0.00 첫 프레임 dirT 8.529(R2 · R3) / 8.565(R1), 직전 8.508 y 0.15 · 8.501 y 0.28. 임펄스 활성은 그 다음 프레임(8.552 / 8.565)부터 → 신호 8.517과 일치. 착지점 (0, 0, −2.00) = `Garage/LandImpulse` 자리 |
| TC-G5 | 회귀 | 착지 → Timeline 끝(9.683) | 진짜 플레이어 위치 · 방위 · 렌더러 | 착지 때 플레이어를 대역 자리로 미리 이동, 끝에서 튐 없이 노출 | **Pass(관찰 1건)**. 8.529에 플레이어 (0.01, 0, −1.99)로 이동(대역 (0, 0, −2)와 1.4cm 차 · 방위 둘 다 0.0), 끝날 때까지 렌더러 꺼짐. Timeline 끝 첫 프레임(f835, t=18.854) 렌더러 켜짐, 위치 (0.02, 0, −2.12). 다음 프레임부터 yaw 44.7 → 68.3 · x 증가(전투 이동 시작 — 관찰 참고) |
| TC-G6 | 정상 | 스텝 15 → 18 | 첫 드릴 진입 | 시퀀스 정상 진행 | **부분 Pass**. STEP 15 → 18 진입, 자동 정지(120프레임 뒤)까지 18에 머묾. 링 스폰 · 판정은 확인하지 않았다 |
| TC-G7 | 정상 | 세 샷 렌더 | 새 구조가 샷에 걸리는지 | 어색하게 걸리지 않는다 | **Pass(눈 확인)**. 아래 서술 |
| TC-G8 | 경계 | 에디트 모드 정점 · 바운드 | 무대 원(반경 8m, 원점) 안 새 지오메트리 | 없다(§13 평면 규칙) | **Pass**. 데크 정점 최근접 9.08m, 원 안 y>0.05 정점 0개. `Garage` 렌더러 중 원점 8.5m 안은 데크 AABB(모서리 7.83이나 그 자리에 정점 없음)와 `Actor_Ono`(z 8.37, 기존)뿐. 차 9대 바운드 최근접: (6.75, −13.4)차 z −10.48 · (12.5, −4)차 x 9.58 · (−12.5, 1)차 x −9.58 등 모두 원 밖. 경사로(+x 10~17) · 계단실(−x 앞)도 정점 검사에 포함돼 원 밖 |
| TC-G9 | 경계 | 추가 차 vs 기둥 | 차 바운드 × 데크 삼각형 AABB(바닥 슬래브 제외) | 겹침 없음 | **Fail** → BUG-08, BUG-09. 1F 차 2대 · 기존 차 7대는 0건. 차끼리 겹침 0 |
| TC-G10 | 정상 | 전 구간 | 콘솔 | 새 오류 없음 | **Pass**. 플레이 3회 동안 게임이 낸 error 0건(경고 목록은 아래 관찰) |

#### TC-G7 세 샷에서 본 것
- **Cam_DropBack**(첫 구간, f427): 낙하 전 키라 뒷모습, 양옆 콘크리트 난간 · 중앙 난간 틈 너머 네온 거리(「スナック」 · 「パチンコ」). 새 구조는 안 보인다(옥상 앞 가장자리 · 난간뿐). 정지 구간(7.9): 같은 구도에서 키라만 사라진 빈 틈. 붉은 네온 간판의 검은 얼룩은 키라가 아니라 간판 텍스처다(켬/끔 픽셀 차이 0으로 확인). 이전과 같은 구도.
- **Cam_FaxShoulder**: 키라 어깨 너머 팩스(「大野」) 클로즈업, 바닥은 옥상 콘크리트, 위쪽 구석에 멀리 인물 1명. 새 구조물이 걸리지 않는다.
- **Cam_DropFall**(8.27~8.6): 아래에서 올려다본 데크. 옥상 난간 · 2F 슬래브 · 「2F」 표지가 붙은 앞 보 · 슬래브 밑 형광등 · 2F 난간 · 노랑/검정 줄무늬 기둥 · 1F 주차 차(노랑 · 남색)가 보이고 2F 차 한 대(검은색)가 슬래브 위쪽에 걸려 보인다. 오른쪽에 계단실 탑 · 「パチンコ」 · 「ホテル」 네온. 2F 층이 배경으로 읽힌다. 착지 직후(8.60)엔 키라가 1F 주차 차 앞에 선다.
- **Cam_ShoulderBack**(9.5, 착지 뒤): 위에서 내려다본 지면의 키라와 위쪽 인물 둘. 특이사항 없음.

### 버그

#### BUG-08: 2F 차(`Car2F_A`) 앞 끝이 2F 앞 난간 벽에 파고든다
- 심각도: Minor(연출 어긋남 — 정적 검사만, 샷에서 눈에 띄는지는 확인하지 못함)
- 재현율: 3/3(에디트 모드 정적 계산, 같은 값)
- 환경: `Tutorial.unity` 에디트 모드, `Garage/Cars/Car2F_A`, `Garage/Garage_Deck`
- 재현 스텝: 1. `Tutorial.unity`를 연다. 2. `Garage/Cars/Car2F_A`의 렌더러 바운드를 본다. 3. `Garage_Deck` 메시의 2F 앞 난간 벽(y 3.5~4.4, 손잡이 4.6~4.7, z −9.0 ~ −9.2, x −10..10)과 비교한다.
- 기대 결과: 2F에 둔 차가 난간 벽 안쪽에 있다(Plan G-1 "2F에 주차된 차").
- 실제 결과: 차 바운드 z −14.57 ~ −8.68(위치 z −11.6, 방위 0, 길이 약 5.9m). 앞 끝이 난간 벽 중심(z −9.1)을 0.4m 넘어 벽 안으로 들어간다(차 지붕 y 5.3, 벽 4.4).
- 증거: 정적 eval 수치(위). 눈으로는 확인하지 않음.
- 추정 원인(추측): 차 길이(5.9m)를 고려하지 않고 z −11.6에 둠. 앞 끝이 −9.2 안쪽이려면 z가 약 −12.2 이하여야 한다.

#### BUG-09: 2F 차(`Car2F_B`) 뒷부분이 2F 뒤쪽 기둥과 뒷벽에 겹친다
- 심각도: Minor
- 재현율: 3/3(정적)
- 환경: 같음, `Garage/Cars/Car2F_B`(위치 (3.38, 3.5, −22.2), 방위 180도)
- 재현 스텝: 1. `Car2F_B`의 렌더러 바운드를 본다(x 2.15~4.6, y 3.5~5.3, z −25.12 ~ −19.23). 2. `Garage_Deck` 메시에서 뒷벽(z −25.0 ~ −24.8)과 기둥(x 3.0~3.6, z −25.0 ~ −24.4, y 0~5.9)을 본다.
- 기대 결과: 추가한 차가 기둥 · 벽과 겹치지 않는다(이번 검증 요구).
- 실제 결과: 차 뒤끝(−25.12)이 뒷벽을 지나고 차 x 범위가 기둥 x 3.0~3.6을 포함해 기둥 안으로 약 0.6m 파고든다.
- 증거: 정적 eval(삼각형 AABB 교차 46건, 대표 (3.0, 0, −25.0)~(3.6, 5.9, −24.4)). 눈 확인 없음.
- 추정 원인(추측): 위와 같이 차 길이 무시. z를 약 −21.5 이상으로 당기면 풀릴 것.

### 관찰 (버그 아님 · 확인 필요)
- 정지 구간의 대역 가려짐 여유가 작다. 키라 윗끝(top 6.49)과 옥상 7.0, 카메라 y 7.30 단순 기하로는 난간선 위 시야 여유가 0.06m 안팎이다. 실제 렌더에서는 안 보이지만(픽셀 차이 0), 카메라 위치 · FOV · 대역 높이가 조금 바뀌면 보일 수 있다. 다른 해상도 · FOV는 확인하지 않았다.
- Timeline이 끝난 첫 프레임(f835)에 플레이어가 (0.02, 0, −2.12)로(직전 −2.00 대비 z −0.12m) 움직이고 다음 프레임 yaw가 0 → 44.7 → 68.3으로 돈다. 스텝 18 드릴(전투 이동)이 시작되는 프레임과 겹쳐 "넘겨주기 튐"과 "전투 이동 시작"을 구분하지 못했다 → 확인 필요.
- 콘솔 경고(게임이 낸 것, 이번 변경과 무관해 보임): `[MusicPlayer] 'Tutorial_PreBattle' 길이가 박의 정수배가 아닙니다` 26 · `[Pattern] 연타 ... 플레이어 클립이 없습니다` 18 · `[ClipAlignment] ... 추가 임팩트/ImpactTime ...` 18 · `[BeatClip] 라이브러리와 어긋난 슬롯` 9 · `The referenced script (Unknown) on this Behaviour is missing!` 8(F절에서 적은 것과 같은 종류) · `[EnemyDirector] 무대에 적이 없는데 처치 패턴이 남아 있습니다` 5 · `[ExploreEnemyProfile]` 1. 콘솔 버퍼에 이전 세션 기록이 섞여 이번 런만 분리하지 못했다. error 15건은 모두 도구 쪽(`/api/exec ... Main thread operation timed out` 13 — 내 첫 eval이 플레이 진입 중 시간 초과, `No command named 'editor status'` 2)이고 게임 오류가 아니다.

### 부작용 기록
- 플레이 3회 모두 스텝 18에서 정지해 `Unlock 'tutorial_done'`(34) 전에 끝냈다. PlayerPrefs를 읽거나 쓰지 않았다. 직렬화 값 변경 없음, 씬 저장 없음. TC-G3의 대역 렌더러 껐다 켜기는 플레이 메모리뿐. 에디터는 플레이 종료 · 일시정지 해제 상태.

### 미확인 (G절)
- 소리(착지 임펄스 · 음악)와 카메라 흔들림의 화면 크기는 보지 못했다. 임펄스 활성 여부만 로그.
- 스크린샷은 UI 없는 카메라 렌더이며 게임 뷰 캡처가 아니다. 해상도는 960x540 하나.
- 첫 드릴의 링 · 판정은 검증하지 않았다(TC-G6 부분).
- 경사로 · 계단실은 정점으로 무대 원 침범만 검사했고 세 샷 밖에서의 모습은 렌더하지 않았다. Plan Step 24(문서)는 대조하지 않았다.


---

## H절 QA (Plan H · Step 25-1 ~ 32: 한냐 가면 야쿠자 적 · 자리 배치 · 칼 떨어뜨리기)

- 일시 2026-11-26. 에디터 6000.3.11f1, Unity CLI. 씬 `Assets/01. Scenes/Tutorial.unity`(판정 창 0.10 / 0.25 — 이번 검증은 판정 창을 건드리는 항목이 없다). 채보 = 튜토리얼 시퀀스 `Seq_Tutorial`.
- 플레이 2회(R1 · R2). 둘 다 스텝 0 → 31(마지막 드릴 이후)까지 통과시켰다. 에디터 업데이트 로거(`Time.time` · 프레임 · `SequenceRunner.stepIndex` · `EnemyView.Current` · 애니메이터 레이어 0 클립 · `WeaponDrop` 상태 · 조각 머티리얼)와 임시 카메라 렌더(960x540, UI 없음)로 기록했다. 리컴파일 없음(플레이 중 스크립트 변경 없음).
- 입력 방법: 스텝 12(워크맨 대기)에서 `PatternHandler.HandleKey(0, false)` 리플렉션 1회. 스텝 17 이후 드릴은 **`PatternHandler.debugInputEnabled` + `debugAutoPerfect`를 리플렉션으로 켠 오토플레이**로 통과시켰다(플레이 인스턴스 값만, 직렬화 에셋은 안 바꿈). 오토플레이는 실패 경로를 만들지 않으므로 이번 절은 **전 노드 정타 경로만** 검증했다 — 변칙타/무입력/피격 사망 경로(F3/F4)는 실행하지 않았다.
- **Unlock 회피**: 로거가 `SequenceRunner.runtimeSteps`의 **메모리 사본**에서 인덱스 32 이후(`FadeOut` · `SetActive TapeMusic` · `Unlock 'tutorial_done'` · `LoadScene`)를 지웠다. 에셋은 그대로다. 두 런 모두 스텝 31에서 시퀀스가 끝났고 `Unlock`에 도달하지 않았다. PlayerPrefs를 읽거나 쓰지 않았다.
- 정리: 두 런 모두 로거가 스스로 플레이를 멈췄다(에디터 `ready`). 직렬화 값 변경 없음, 씬 저장 없음(`Tutorial.unity`는 이 작업 전부터 modified 상태였다). 임시 카메라는 즉시 파괴.
- 관찰된 정지 구간 외 시간: R1 `Time.time` 0.35 ~ 65.8, R2 6.3 ~ 67.0(로거를 건 시각).

### Plan 대조 (H절)

| Step | 상태 | 근거 |
|---|---|---|
| 25-1 적 자리 배치 | 완료 | `UI/TutorialDirector.cs:48`(`enemySpots`) · `:173~178`(`PlaceAtSpots` 경유, 예산 = 자리 수) · `Enemy/EnemyDirector.cs:1088`(`PlaceAtSpots`) · 씬 `Tutorial.unity:17218`(`enemySpots` 연결). 시퀀스에 `PrepareStage`는 스텝 5 하나만 남았고 드릴 사이 보충(`PrepareStage(1/2)`)은 없다(시퀀스 덤프). 씬 뷰 미리보기 기즈모는 에디트 모드에서 눈으로 확인하지 않았다 |
| 26 텍스처 2048 · 합친 메시 | 완료 | `06. Models/Tutorial/Enemy_HannyaYakuza/HannyaYakuza_Combined.asset` 존재 · 텍스처 `.meta` `maxTextureSize: 2048`(`Mat_HannyaMask` 외) · 에디터 스크립트 `Enemy/Editor/TutorialEnemyBuilder.cs` |
| 27 프리팹 | 완료 | `03. Prefabs/TutorialEnemy/Enemy_HannyaYakuza.prefab`. 플레이에서 Humanoid 클립이 정상 재생(TC-H05). 칼은 `Socket_Katana_R` 자식(TC-H12 `katanaParent`) |
| 27-1 `droppedWeapon` | 완료 | `Enemy/EnemyView.cs:165`(필드) · `:355`(`CreateWeaponDrop`) · `Enemy/WeaponDrop.cs` · `EnemyDirector.cs:2924~2930`(`DropWeapon` → `AddDissolveExtras`) · `EnemyDirector.Recycle.cs:55`(`weapon.Return()`) |
| 28 `materialSwaps` | 완료 | `Enemy/EnemyDefinition.cs:39` · `EnemyView.cs:383`(`ApplyMaterialSwaps`) · `EnemyDirector.cs:2924`(`RemapMaterials`) · `Slice/CorpseView.cs:59` |
| 29 시체 굽기 | 완료(12세트) | `04. Datas/Slice/TutorialHannya_*` 12개. Plan 본문의 26세트가 아니라 H-7이 밝힌 12세트(콤보 세트 제외)다 — Plan 내부에서 이미 정정됨 |
| 30 정의 · `rosterPool` | 완료 | `EnemyDefinitions/TutorialHannya_Red` · `_Blue`, 씬 `Tutorial.unity:30560`(`rosterPool`). 런타임에서 두 정의가 모두 뽑힘(R1 파랑 7 · 빨강 2, R2 파랑 5 · 빨강 4) |
| 31 문서 | 부분 | `Enemy/CLAUDE.md:99`에 `materialSwaps` 규칙 있음. **"시나리오 적 표기"**: `docs/TutorialScenario/Scenario_Tutorial.md`에 한냐 가면 · 새 적 표기가 없다(미변경) — 의도인지 확인 필요 |
| 32 QA | 이 절 | |

범위 밖 변경: 확인한 범위에서 없음(Plan 시퀀스 스텝 구성은 덤프로 대조, 코드 diff 전수 검토는 하지 않음).

### 테스트 케이스 (H절)

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-H01 | 정상 | Tutorial 씬, 플레이 시작 | 로거로 `EnemyView` 전원 위치를 시작 직후(R1 `t0.35`)와 `EnemySpots/Spot_1~9`에 대조 | 9명이 9개 자리 위치·높이에 정확히 선다(H-0) | Pass — R1 9/9 위치가 소수 3자리까지 일치(예: Spot_1 (0.500, 0, 1.500)), y = 0, 방향도 자리의 yaw와 일치(188.1 · 156.3 · 204.0 …). 시작 시각은 사무실 구간(스텝 6)이라 낙하 컷신보다 앞이다 |
| TC-H02 | 정상 | 같음 | 시작 직후 위상·클립·위치 변화 기록 | 걸어 들어오기·균열 등장 없음 | Pass — `Phase.Enter`는 첫 샘플(`t0.35`)에만 있고 `t0.60`에 `RingIdle`, 클립은 처음부터 `Samurai_Idle`, 위치 변화 0. 늘어남(`warping`)/이동 클립 없음 |
| TC-H03 | 경계 | 같음 | 쉬는 적의 위치를 드릴 시작 전까지 기록 | 쉬는 적은 자리에 선다(`pinnedHomes`) | Pass — R1 `t0.6 ~ 20.7`(스텝 12~17 포함, 낙하 컷신 구간 `t11~20.7`) 9명 전원 이동량 0.000. 컷신 카메라로 보이는지는 확인 못함(미확인) |
| TC-H04 | 정상 | 오토플레이 | 드릴마다 교전 상대와 처치 기록 | 드릴마다 한 명 교전, 2인 드릴은 둘. 상대 순서 = 가까운 순 | 부분 Pass — 9명 전원 처치(`DROP_BEGIN` 9/9 두 런). 스텝 20은 두 명 동시 교전·동시 처치(R1 같은 샘플에서 2명 이탈, R2 `DROP_BEGIN` #3 #4 같은 프레임). 순서는 **BUG-10** |
| TC-H05 | 정상 | 같음 | 애니메이터 클립 이름 기록 + 교전 중 0.45초마다 측면 렌더(총 37장 중 눈으로 본 것은 8장: 교전 4 · 처치 2 · 손 클로즈업 1 · 재대여 1) | 공격·막기·피격·사망 모션이 이 모델에서 정상 | Pass(정지 이미지 기준) — 기록된 클립: `Samurai_Idle` · `Samurai_Run` · `WalkForward` · `WalkBackward_HS` · `MediumAttk1`(Windup) · `LightAttk2`(기습 구간) · `GetHit_Front1`(피격). T-포즈·뒤틀린 팔다리·클립 안 맞는 자세 없음(본 8장 기준). **미끄러짐(foot sliding)과 모션 연속성은 정지 이미지로 판단 못해 미확인** |
| TC-H06 | 정상 | 같음 | 시체 조각 렌더러의 머티리얼 + 에디트 모드에서 세트 메시 서브메시 삼각형 수 | 시체가 가면까지 갈라진다(H-1) | Pass(구조) — 12세트 중 3세트 표본: 가면 서브메시 삼각형이 조각 1~2개에 있고 합계 약 1.5만(15,661 · 15,255 · 15,730). 런타임 조각 렌더러 24 ~ 32개가 가면 머티리얼 슬롯을 가짐. 정지 이미지에서 가면 조각 자체를 가려 보지는 못함 |
| TC-H07 | 정상 | R2 | 파랑 처치 직후 0.6초에 처치 지점 3m 안 조각의 가면 머티리얼 집계 | 파랑 적 시체의 가면은 파랑 | Pass — 단독 처치 4건(#2 #5 #8 #9) `blue = 24 ~ 26, red = 0` |
| TC-H08 | 회귀 | R2, 시체 풀 공유 | 빨강 처치(파랑 처치 뒤)의 조각 집계 | 빨강 처치 조각이 파랑이 아니다(풀 반납 때 원복) | Pass — #7(앞에 파랑 4건) `red = 24, blue = 0`. #4 · #6은 바로 옆 파랑 시체가 3m 안에 같이 잡혀(`blue = 20 / 12`) 합계가 섞여 있으나, 단독 처치 #7과 같은 시체 풀 순환에서 빨강 24 ~ 32개가 모두 빨강. 반대 방향(빨강 뒤 파랑 #5 #8)도 `red = 0`. 이 반대 방향이 풀 재사용 원복의 증거다 |
| TC-H09 | 정상 | 같음 | `WeaponDrop` 활성 시각·위치·자세·렌더러 경계 0.1~0.2초마다 | 처치마다 칼 사본이 손에서 떨어져 바닥에 평평하게 눕는다(떠 있지도 박히지도 않음) | 부분 Pass — 두 런 18건 모두 `DROP_BEGIN`이 처치 시각(낙하 · 접지 수치는 로그를 직접 확인한 5건), 낙하 약 0.6초(`age 0.62`에 접지), 접지 뒤 `bladeUp.y = 0.00`(수평), 위치 고정. 정지 이미지에서도 바닥에 평평. 다만 경계 최저 y가 −0.017로 바닥 아래 — **BUG-11** |
| TC-H10 | 정상 | 같음 | 시체 소멸 중 칼 사본의 머티리얼·소멸 값, 반납 시각 | 칼이 시체와 같이 소멸하고 그 뒤 없다 | Pass — R2 칼 #1: `age 2.57` 머티리얼이 `EnemyDissolveMaterial`로 교체, `_Dissolve` 0.14 → 0.49 → 0.84, `age 3.4`에 반납. 정지 이미지에서 칼이 불타며 사라짐. `DROP_RETURNED` 9/9, 런 끝에 활성 칼 없음(R1 `corpsesAlive = 0`) |
| TC-H11 | 정상 | 같음 | 사본의 `TrailRenderer` 수, `MonoBehaviour` 수 | 떨어진 칼 사본에 칼 트레일이 안 그려진다 | Pass — R1 282샘플 전부 `trailRenderers = 0, behaviours = 1`(`WeaponDrop`뿐), 렌더러 1개. 손에 든 진짜 칼의 트레일은 교전 중 이미지에서 보임 |
| TC-H12 | 회귀 | R2 끝, 시퀀스 종료 뒤 같은 플레이 세션 | `EnemyDirector.PlaceAtSpots`를 한 번 더 호출(**인위적 재배치** — 시퀀스 중에는 재대여가 일어나지 않는다, 풀 10 > 총원 9) 후 9명 검사 | 재대여한 적의 가면 = 현재 정의, 칼 쥠, 사본 원위치 | Pass — 9명 중 8명이 첫 배치에서 쓴 인스턴스의 재대여, 그중 4명은 정의가 바뀜(빨강 → 파랑 3 · 파랑 → 빨강 1). 가면 = 정의 일치 9/9, 칼 활성이고 `Socket_Katana_R` 자식 로컬 (0, −0.08, 0) 9/9, 사본 비활성이고 주인 밑 9/9. 반납된 사본(`DROP_RETURNED` 9/9)은 부모 = 적 루트, 로컬 (0, −0.08, 0), 머티리얼 `M_Katana_Blade`, 프로퍼티 블록 비어 있음, 렌더러 켜짐 |
| TC-H13 | 정상 | 같음 | 콘솔 경고·에러 수집 | 새 오류 없음 | 부분 — 아래 "콘솔" 참고(경고 3종 신규, 에러는 도구 쪽) |
| TC-H14 | 정상 | 같음 | 낙하 컷신 구간에 보이는지 | 낙하 컷신부터 적이 자리에 서 있다 | 부분 — 적은 컷신 시작 전(`t0.35`)부터 자리에 서 있고 컷신 구간 이동 0(TC-H03). 컷신 카메라에 실제로 잡히는지는 렌더하지 않음 |
| TC-H15 | 경계 | 같음 | 쉬는 적이 드릴 중에도 자리에 서는지 | 쉬는 적은 자리에 선다 | 부분 Fail → **관찰 O-H1** |
| TC-H16 | 실패 | 오토플레이 | 변칙타 · 무입력(F3/F4) · 피격 경로 | — | **미실행** — 이번 요청 범위가 처치 경로이고 오토플레이로는 못 만든다. 실패 재시도 시 적 칼이 떨어지지 않는지 · 시체 없이 칼만 남지 않는지는 **미확인** |

### 결과 요약
- 요청 6항목: 1 자리 배치 Pass(순서 불일치 BUG-10) · 2 모션 Pass(미끄러짐 미확인) · 3 시체 가면 색 Pass · 4 칼 떨어뜨리기 Pass(2cm 박힘 BUG-11) · 5 재대여 격리 Pass · 6 콘솔 신규 경고 3종.

### 버그

#### BUG-10: 드릴 상대 순서가 자리 번호 순서와 다르다
- 심각도: Minor(Plan 의도와 어긋남 — 기능은 정상)
- 재현율: 2/2회(R1 · R2, 정의 색은 런마다 무작위인데 순서는 같음)
- 환경: `Tutorial.unity`, 판정 창 0.10 / 0.25, 오토플레이(정타), 시퀀스 스텝 18 ~ 30
- 재현 스텝: 1. `Tutorial.unity` 플레이. 2. 스텝 12에서 `HandleKey(0, false)` 한 번. 3. `debugInputEnabled`와 `debugAutoPerfect`를 켠다. 4. 드릴이 끝날 때마다 처치된 적의 위치를 기록한다(링에서 빠지는 시각 · `DROP_BEGIN` 위치).
- 기대 결과: Plan H-0 "드릴은 그중 가까운 순서로 상대한다 → **자리 순서 = 상대 순서**가 되게 저작한다", H-7 "자리는 착지점(0, 0, −2)에서 오노 쪽으로 가까운 순". 즉 Spot_1, 2, 3, … 순.
- 실제 결과: 처치 순서(R1 링 이탈 시각 · R2 칼 떨어진 위치로 같음)는 Spot_1 → Spot_2 → Spot_4 + Spot_5(2인 드릴) → Spot_8 → Spot_9 → … 마지막 둘이 Spot_3 · Spot_6(세 번째로 가까운 Spot_3이 8 ~ 9번째). 스텝 23(막기 드릴, 처치 없음)과 25(기습)가 사이에 낀 뒤 남은 적을 처리하는 부분의 개별 순서는 위치만으로 확정하지 못했다(확인 필요).
- 증거: `/scratchpad/runH.log`(R1 `ENEMIES` 샘플 — 링 이탈 시각 20.77 · 23.40 · 26.56 · 29.26 · 34.20 · 37.53 · 40.46 · 47.91) · `runH2.log`(R2 `DROP_BEGIN` #1 ~ #9 위치와 `killedEnemy`). 코드: `EnemyDirector.cs:1661`(`TakeNearestTarget`).
- 추정 원인(추측): 상대 선택이 "착지점에서 가까운 순"이 아니라 "**그 시점의 플레이어 위치에서 가까운 순**"이다. 플레이어가 드릴마다 상대 앞으로 달려가 서므로 다음 가까운 적이 번호 순서와 달라진다. 자리 번호는 순서를 보장하지 않는다.

#### BUG-11: 떨어진 칼이 바닥에 약 1.7cm 박혀 눕는다
- 심각도: Trivial(정지 이미지에서는 칼이 바닥에 평평하게 놓여 보임)
- 재현율: 확인한 5건 5/5회(R1 3건 · R2 2건 로그, 값이 같음)
- 환경: `Tutorial.unity`(바닥 높이 y = 0으로 가정 — `EnemyDirector.Center.y`, 실제 바닥 메시 높이는 레이로 확인하지 않음), 오토플레이
- 재현 스텝: 1. 플레이, 오토플레이로 아무 드릴이나 처치. 2. 접지 뒤 `WeaponDrop`의 렌더러 `bounds.min.y / max.y`를 읽는다.
- 기대 결과: Plan H-5 "바닥에 닿으면 눕혀 멈춘다" · 이번 검증 요구 "바닥에 박히지 않음".
- 실제 결과: 접지 뒤 `pos.y = 0.020`, `bounds.y = [−0.017, 0.057]`. 칼 중심에서 두께 절반이 약 0.037인데 접지 여유가 0.02라 최저점이 바닥 아래로 약 1.7cm 내려간다.
- 증거: `runH.log` / `runH2.log`의 `DROP` 줄 · 이미지 `snapsH2/D_drop1_age2.png`. 코드: `Enemy/WeaponDrop.cs` 상수 `GroundClearance = 0.02f`.
- 추정 원인(확인한 값 기준): 위 계산. 칼 메시 두께와 접지 여유가 안 맞음. 이 칼 모델에서는 `GroundClearance`가 약 0.04 이상이어야 최저점이 0 위가 된다.

### 관찰 (버그 아님 · 확인 필요)
- **O-H1 쉬는 적이 드릴 중 자리를 벗어난다**: 드릴 시작 전(`t < 20.7`)에는 9명 전원 이동 0.000이지만, 드릴이 시작된 뒤 R1에서 쉬는 적 5명이 `RingIdle` 상태로 최대 0.1 ~ 2.4m 움직인다(`WalkBackward_HS` / `WalkForward` 클립, 예: Spot_5 적 (−4.00, 4.80) → (−6.40, 4.80), Spot_3 적 (2.40, 3.40) → (3.88, 3.62) 후 같은 처치 전까지 못 돌아옴). 원인으로 `EnemyDirector.cs:1427~1433`의 `KeepOutOfDuelLane`(플레이어가 지나는 통로에서 비켜 서기)가 의심된다 — `pinnedHomes` 적에도 적용된다. Plan H-0 "그 자리에 선다" 문장은 이 동작을 말하지 않는다. 의도된 회피면 문서에 한 줄 필요, 아니면 BUG.
- **O-H2 쉬는 적의 방향은 자리에 고정되지 않는다**: 시작 직후는 자리 yaw와 일치(R1 `t0.35`)하지만 `SetGazeTarget`의 시선 회전(`TickGaze`)으로 몇 초 안에 몇 도 돌아간다(R2 `t6.3`에서 Spot_1 yaw 182.7, 자리 값 188.1). H-0은 "정확히 그 자세"라고 썼다 — 방향이 자리 값 그대로여야 하는지 확인 필요.
- **O-H3 공격 클립 배속 상한 경고**: `[EnemyView] 'Enemy_HannyaYakuza' 공격 클립이 배속 상한(2.5)에 걸려 임팩트 정렬이 어긋납니다`(`EnemyView.cs:1624`) R2에서 1회(타이밍상 스텝 30 구간으로 추정, 로그에 클립 이름 없음), R1에서는 없음. 같은 클립 · 같은 배속 상한이 이전 적(Stage1)에서도 났는지 모름 — 새 모델 때문인지 확인 필요. 해당 드릴에서 칼이 임팩트에 맞는지는 눈으로 확인하지 못했다.
- **O-H4 시체 조각 컨벡스 경고**: `Couldn't create a Convex Mesh from source mesh, within the maximum polygons limit (256) ... Source mesh name: Piece_3_Frozen`(`CorpseView.Burst` → `GameObject.SetActive`, `CorpseView.cs:202`) 두 런 합쳐 3회. 폴리 수가 많은 새 모델의 조각에서 부분 헐을 쓴다는 뜻. 동작은 이상 없음. 이전 모델에서도 났는지는 모름.
- **O-H5 로거 쪽 NullReferenceException 6건**(R2, `PipelineEval ... EditorApplication.Internal_CallUpdateFunctions` 스택)은 내가 건 로거 람다에서 난 것이다. 게임 코드 아님. 해당 틱의 기록이 몇 개 빠졌을 수 있다(처치 9건 · 칼 반납 9건은 전부 기록됨).
- 알려진 경고(요청에서 제외): `[BeatClip]` 5 · `Tutorial_PreBattle` 길이 9 · 연타 플레이어 클립 없음 6 · `[ClipAlignment] Pattern(7, 4, 1)` / `Pattern(6, 5, 0, 7, 2)` 6(H-7에 적힌 `Pattern(7, 4, 1)` 포함) · obsolete API 컴파일 2. 콘솔 에러는 CLI 도구 쪽(`/api/exec` 시간 초과 4 · 없는 명령 이름 호출)뿐이다.

### 부작용 기록 (H절)
- 플레이 2회 모두 `Unlock 'tutorial_done'`과 `LoadScene`에 도달하지 않았다(메모리 사본에서 제거 + 시퀀스가 스텝 31에서 종료). PlayerPrefs 접근 없음.
- 이 절에서 만든 파일은 임시 스크립트·로그·이미지(스크래치패드)뿐이다. 코드 · 씬 · 에셋 수정 없음, 씬 저장 없음.

### 미확인 (H절)
- 낙하 컷신 카메라(`Cam_*`)에 적이 실제로 어떻게 잡히는지(렌더하지 않음).
- 이동 중 미끄러짐 · 모션 연속성(정지 이미지 한계). 막기 드릴(스텝 23)의 막기 모션 자체는 `GetHit_Front1` · `Samurai_Idle`이 기록된 것까지만 봤다.
- 변칙타 · 무입력 · 피격 경로(TC-H16). 실패 재시도에서 칼 · 시체가 어떻게 되는지.
- 씬 뷰 미리보기 기즈모, 합친 메시 에셋의 절단면 가면 캡 모양(렌더로 가면 조각 확인 못함).
- 해상도는 960x540 하나. 렌더 이미지는 UI 없는 카메라 렌더이며 게임 뷰 캡처가 아니다.
- 증거 위치: 로그 `…\scratchpad\runH.log`(R1) · `runH2.log`(R2), 이미지 `…\scratchpad\snapsH\` · `snapsH2\`.

### H 재검증 (BUG-11)

- 일시 2026-11-26, 에디터 6000.3.11f1, Unity CLI. 씬 `Tutorial.unity`(판정 창 0.10 / 0.25, 이번 항목은 판정과 무관). 수정 대상: `Enemy/WeaponDrop.cs`가 눕는 동안(`SettleDuration` 0.12초) `LowestPoint()`(렌더러 `bounds.min.y`)가 바닥 위에 오도록 사본을 들어 올린다. 리컴파일 없음(플레이 도중 스크립트 변경 없음).
- 방법: 플레이 시작 후 에디터 업데이트 로거를 걸고(`Time.time` 5.27, 스텝 7), 스텝 12에서 `PatternHandler.HandleKey(0, false)` 리플렉션 1회(t10.37), 스텝 18 진입 시 `debugInputEnabled` + `debugAutoPerfect`를 인스턴스 값으로만 켰다(오토플레이 = 정타 경로만). 바닥 높이는 접지 후 칼 위 5m에서 아래로 `Physics.RaycastAll`을 쏴 칼·적·리지드바디를 제외한 가장 높은 충돌점으로 읽었다. 접지 후(age 0.9초 이후, 소멸 머티리얼로 바뀌기 전) 전 프레임의 렌더러 경계 최저/최고 y와 `transform.up.y`를 기록했다.
- 정리: `Unlock`에는 도달하지 않았다 — 로거가 `SequenceRunner.runtimeSteps` 메모리 사본을 32개로 잘랐고(36 → 32, 에셋 불변) 시퀀스가 스텝 31에서 끝났다(t53.61). 9건 처치 · 반납 확인 뒤 로거가 플레이를 멈췄다(t56.66, 에디터 `ready`). PlayerPrefs 접근 없음, 직렬화 값 변경 없음, 씬 저장 없음.

| 처치 # | 접지 위치 y(`transform`) | 바닥 y(레이) | 접지 후 경계 최저 y | 접지 후 경계 최고 y | 칼날 수평(`|up.y|` 최대) | 소멸 머티리얼 확인 | 반납 |
|---|---|---|---|---|---|---|---|
| 1 | 0.040 | 0.000 (`ArenaFloor`) | 0.0000 | 0.0808 | 0.000 | 예 | `Enemy_HannyaYakuza` 밑 |
| 2 | 0.040 | 0.000 | 0.0000 | 0.0808 | 0.000 | 예 | 예 |
| 3 | 0.038 | 0.000 | 0.0000 | 0.0755 | 0.000 | 예 | 예 |
| 4 | 0.038 | 0.000 | 0.0000 | 0.0761 | 0.000 | 예 | 예 |
| 5 | 0.039 | 0.000 | 0.0000 | 0.0777 | 0.000 | 예 | 예 |
| 6 | 0.037 | 0.000 | 0.0000 | 0.0739 | 0.000 | 예 | 예 |
| 7 | 0.037 | 0.000 | 0.0000 | 0.0737 | 0.000 | 예 | 예 |
| 8 | 0.039 | 0.000 | 0.0000 | 0.0782 | 0.000 | 예 | 예 |
| 9 | 0.040 | 0.000 | 0.0000 | 0.0799 | 0.000 | 예 | 예 |

- **결과: Pass.** 9/9건 경계 최저 y가 바닥 위 0.0000 m(소수 4자리, 기준 0 ~ 0.01 m 이내). 이전 −0.017 → 0. 최고 y 0.074 ~ 0.081(칼 두께)이라 떠 있지 않다. 접지 후 `|up.y|` 최대 0.000으로 칼날이 수평으로 누워 있고 위치가 고정이다(접지 중 `transform.y` 0.037 ~ 0.040으로 이전 0.020보다 올라감). 바닥 레이는 처치 #1 · #6에서 `Piece_0` · `Piece_3`(시체 조각, 칼 위)도 맞췄으나 칼 · 적 · 리지드바디 제외 규칙으로 걸러져 `ArenaFloor` 0.000만 채택했다.
- 시체와 같이 소멸: 9/9건에서 소멸 머티리얼(`Dissolve` 포함 이름)로 교체됨을 접지 뒤 관찰했고 반납(`DROP_RETURNED`) 9/9, 부모 = `Enemy_HannyaYakuza`(주인).
- 한계: 오토플레이라 전 노드 정타 경로만 확인했다(실패 · 변칙타 경로는 이 재검증 범위 밖). 최저점이 정확히 0.0000으로 읽힌 것은 `LowestPoint()`로 바닥에 맞춰 올리는 구현의 결과이며, 소수 5자리 이하 오차는 측정하지 않았다. 눈으로 본 스크린샷은 이번에 만들지 않았다.
- BUG-11 상태: **해결 확인**(Trivial). 위 본문의 TC-H09 "부분 Pass"는 이 재검증으로 Pass로 갱신해도 된다(본문은 수정하지 않았다).


## I절 QA (Plan I-1 · Step 33~34 구현 / Step 36: 화자별 타이핑 효과음)

- 일시 2026-11-26, 에디터 6000.3.11f1, Unity CLI(`eval_file`). 씬 `Tutorial.unity`(판정 창 0.10 / 0.25, 이번 항목은 판정과 무관). 직렬화 값·코드·씬 변경 없음, 씬 저장 없음. 플레이 중 리컴파일 없음.
- 소리는 들을 수 없어 계측으로 확인했다: `SfxManager.voices`(AudioSource 8개)를 매 에디터 업데이트마다 읽어 "재생 시작"(isPlaying 상승 또는 `time` 역행) 중 클립 이름이 `Blip*`인 것의 `pitch` · `volume` · `baseVolumes`를 기록했고, 같은 프레임의 `CombatBarkEntry.Text.maxVisibleCharacters` / `DialogUI.dialogScript.text` 길이를 함께 남겼다.
- 실행 1(R1, 시퀀스): 시퀀스를 `runtimeSteps` 메모리 사본 28개로 잘라(36 → 28, 에셋 불변) `Unlock('tutorial_done')`(스텝 34)에 도달하지 않게 했다. 스텝 12에서 `PatternHandler.HandleKey(0, false)` 리플렉션 1회, 스텝 17 이후 `debugAutoPerfect`(인스턴스 값만, 정타 경로 한정). 연타 안내 바크(스텝 27) 후 플레이 정지.
- 실행 2(R2, 단위): 플레이 직후 `SequenceRunner.Stop()`(스텝 12에서 정지, Unlock 안 감)하고 `DialogUI.SetDialog` · `CombatBarkView.Show/Clear` · `ShowNextLine`(private, 리플렉션) · `Time.timeScale` · `SoundManager.SetVolume(Sfx)`를 시각표로 호출. Sfx 볼륨 0.6 → 중간에 0.25 / 0.1 → 끝에 0.6으로 복구, `timeScale` 1로 복구 확인. PlayerPrefs 접근 없음(`SetVolume`은 메모리 값만).
- 증거 위치: `…\scratchpad\runI1.log`(R1) · `runI2.log`(R2), 계측 스크립트 `i_logger.cs` · `i_logger2.cs`.

### Plan 대조 (I-3)
| Step | 상태 | 근거 |
|---|---|---|
| 33 `DialogVoice` · `DialogVoiceTable` · `DialogUI` 글자 훅 · `CombatBarkView` 타자기 · 음 · `BarkLine.guide` | 완료 | `UI/DialogVoice.cs`(`OnCharacter` 빈칸 · 문장부호 · 기호 · 빈도 걸러냄), `UI/DialogVoiceTable.cs`(`Resolve` + fallback), `DialogUI.cs:213-232`(`voices.Resolve(data.name)` + 글자 루프 훅, `WaitForSecondsRealtime`), `CombatBarkView.cs:196-221`(`maxVisibleCharacters` 타자기, guide 제외), `CombatBarkEntry.ResetState`의 `maxVisibleCharacters = 99999` |
| 34 대화음 3벌 · 목소리 4 + 기본 · 표 · 씬 배선 · 연타 바크 guide | 완료 | `Assets/10. Sounds/VFX/Dialog/Blip_Clear · Blip_Dry · Blip_Soft.wav`, `04. Datas/Dialog/Voice_Kira · Ogata · Ono · Guard · Default` + `DialogVoiceTable`(표: 키라 · 오가타 · 오노 · 경호원, fallback = Default), 표 배선 grep: `Tutorial.unity` 2곳(DialogUI + CombatBarkView), `Explore_Stage1.unity` 1곳, `Explore_GizmoTest.unity` 1곳. `Seq_Tutorial` 스텝 27 `guide:true` 확인. 자산 값이 Plan 표와 일치(Kira 1.35, Ogata 0.6 / 3글자, Ono 0.95 ±0.15, Guard 0.75, Default 0.85) |
| 35 대사 장면 | 보류(범위 밖) | I-2 결정 대기. 구현 흔적 없음(정상) |
| 36 QA | 이 절 | |

참고(Plan 표와 차이 아님): 목소리 클립은 오가타 = `Blip_Dry`, 키라 = `Blip_Clear`, 나머지(오노 · 경호원 · Default) = `Blip_Soft` 하나를 공유한다(Plan 표의 "둔한 음 / 건조한 음 / 맑은 음" 3벌 구성과 일치). 일부 목소리가 같은 클립이라 음색 차이는 음높이로만 난다.

### 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-I01 | 정상 | Tutorial, 낙하 컷신 뒤 바크(스텝 16) | R1: 경호원 "…누구냐." 표시 관찰 | 글자별 공개(maxVisible 증가 ~30자/초), 경호원 음높이 0.75±0.05, 빈칸 · 문장부호 무음, 2글자마다 | Pass — maxVisible 1 → 3 → 4 → 5(5글자 총 0.13초, 프레임당 1~2자). 블립 1회(k=2 "구", pitch 0.764). k=0 "…" · k=4 "." 는 문장부호라 무음, k=1/3은 홀수라 무음 |
| TC-I02 | 정상 | 같은 바크 이어서 | R1: 오노 "뭐, 뭐 해! 막아!" | 오노 음높이 0.95±0.15, 짝수 인덱스의 글자만(k=0 "뭐", k=8 "막"), 빈칸 · `,` · `!` 무음 | Pass — 블립 2회(maxVisible 1, 9 시점), pitch 0.815 / 1.089(범위 0.80~1.10 이내) |
| TC-I03 | 정상 | R1 | 블립 음량 확인 | `volume` = 목소리 음량 × `blipVolumeScale`(0.5) × Sfx 채널 | Pass — 경호원/오노 base 0.300(= 0.6 × 0.5), `AudioSource.volume` 0.180 = 0.300 × 유효 Sfx 0.60 |
| TC-I04 | 정상 | R1 스텝 27 | 가이드 바크 "아무 숫자키나 빠르게 연타" | 한 번에 다 보임, 블립 없음 | Pass — 표시 시점 `maxVisible = 99999`, 전체 14자, `Blip*` 재생 시작 0건(해당 구간 `VOICE` 로그는 전투 효과음뿐) |
| TC-I05 | 회귀 | R2 | 타자기 바크를 중간(15/42자)에 `Clear()` → 같은 칸이 가이드로 재사용 | 반납 때 `maxVisibleCharacters` 복구, 재사용 칸이 전문을 다 보임 | Pass — `Clear` 직후 전 칸 `active=false max=99999 text=''`. 15자까지 찍혔던 `Entry_3`이 가이드로 재사용되어 `max=99999`, 14자 전체, 블립 0 |
| TC-I06 | 회귀 | R1 → R2 | 타자기 바크 칸을 반납 후 타자기로 재사용 | 다시 0자부터 시작해 끝까지 찍힘(찍히다 만 상태 남지 않음) | Pass — `Entry_3`이 R2에서 E → F → G(+ 그 사이 `Clear`) 세 번 타자기로 재사용되어 매번 `max=1`부터 42까지 완주. R1에서 `Entry_2`(타자기) → 가이드 재사용도 전문 표시. "중간에 끊긴 칸 → 곧바로 타자기" 조합은 직접 보지 못했다(미확인 목록) |
| TC-I07 | 정상 | R2 | `DialogUI.SetDialog` 이름 "오가타", 21자 대사 | 오가타 목소리: pitch ≈0.6, 3글자마다(k % 3 == 0, 빈칸 · 문장부호 제외) → 4회 | Pass — 4회(예상 4), clip `Blip_Dry`, pitch 0.594~0.609, volume 0.420 = 0.7 × 0.6(`blipVolumeScale`은 DialogUI에선 1), 전문 도달 |
| TC-I08 | 경계 | R2 | 표에 없는 이름 "행인", 17자 | fallback(Default) 목소리, 매 2글자 → 7회, pitch 0.85±0.05 | Pass — 7회(예상 7), `Blip_Soft`, pitch 0.808~0.899, volume 0.330 = 0.55 × 0.6 |
| TC-I09 | 실패/경계 | R2, `skipProgress` 0.5, 42자 · 4초 | 진행도 ~15%에서 `ShowNextLine`, 진행도 > 50%에서 다시 호출 | 첫 호출은 무시(타자기 계속), 두 번째는 전문을 채우고 이후 소리 없음 | Pass — 첫 호출 전후 길이 6 → 6, 타자기·블립 계속(8회까지). 두 번째 호출로 23 → 42(`text == 전문` True), 이후 2.0초 동안 `Blip*` 시작 0건 |
| TC-I10 | 경계 | R2 | `Time.timeScale = 0`에서 `DialogUI` 타자기 | Realtime이라 계속 찍히고 블립도 계속 | Pass — 정지 시점 길이 5 / 블립 2 → 1.5초 뒤 길이 20 / 블립 7. 복구 후 42자 완주(블립 16) |
| TC-I11 | 경계 | R2 | `timeScale = 0`에서 `CombatBarkView` 타자기 | `deltaTime`이라 정지, 블립 없음, 복구하면 이어짐 | Pass — 정지 시점 `max=15` / 블립 6 → 1.5초 뒤 `max=15` / 블립 6 그대로. 복구 후 42자 완주(블립 16) |
| TC-I12 | 정상 | R2 | Sfx 채널 0.6 → 0.25, 바크 재생 중 0.1 | 새 블립 음량이 채널 값에 비례, 재생 중 보이스도 반영 | Pass — 0.25에서 vol 0.075(= 0.3 × 0.25), 0.1로 바꾼 같은 프레임에 재생 중 보이스가 0.075 → 0.030, 이후 새 블립 0.030. 0.6으로 복구 확인 |
| TC-I13 | 경계 | R2 | 각 목소리로 인덱스 0 · 문자 "가" 80회 | 음높이가 기준 ± 흔들림 범위 안 | Pass — 키라 1.311~1.390(1.35±0.04), 오가타 0.581~0.618(0.6±0.02), 오노 0.803~1.095(0.95±0.15), 경호원 0.702~0.797(0.75±0.05), 행인(Default) 0.800~0.899(0.85±0.05). 80/80회 모두 재생 |
| TC-I14 | 경계 | R2 | 각 목소리로 빈칸 · `.` `!` `…` `?` `,` `~` · 홀수 인덱스(1, 5) 호출 | 전부 무음 | Pass — 5개 목소리 × 9개 탐침 모두 0건 |
| TC-I15 | 정상 | R1 | 콘솔 | 이번 변경에서 나는 오류 없음 | Pass — 아래 "콘솔" 참조 |

### 버그
없음. (Critical / Major / Minor 해당 없음)

### 관찰 (버그 아님)
- **첫 노드 슬로우 구간(`Time.timeScale` 0.25)에 걸린 바크는 타자기가 1/4 속도로 찍힌다**(R1 오노 "뭐, 뭐 해! 막아!"). 로그: 프레임 f5945(t128.755, ts 0.25)부터 한 글자를 약 6프레임(실시간 0.13초)에 찍어, 11글자 중 마지막 7글자가 실시간 0.94초 걸렸다(≈7.5자/초 = 30 × 0.25). 블립 간격도 같이 늘어난다. `CombatBarkView`가 `Time.deltaTime`을 쓰는 설계(주석: "일시정지에 같이 멈춘다")의 결과이고 판정과 무관하다. 의견: 슬로우 구간에도 30자/초로 읽히길 원하면 `unscaledDeltaTime`을 쓰되 일시정지(`timeScale 0`) 정지는 별도로 처리해야 한다. 근거 문서 없음 → 의견.
- 경호원 "…누구냐."는 5자 중 블립이 1회뿐이다(k=2). 짧은 대사 + 맨 앞 `…`이 문장부호라 무음인 결과이고 규칙대로다. 필요하면 `everyNChars`를 낮추면 되지만 기대 위반은 아니다.

### 콘솔
- R1 · R2 구간(UTC 08:30 ~ 08:42)에 게임 코드 오류 · 예외 0건. 같은 구간 오류 1건은 도구 쪽(`ExecuteCommandByName: No command named 'editor status'`)이고 이번 변경과 무관하다.
- 경고 1건 `Attempting to get time on an audio source that has a resource that is not a clip will always return 0`은 **계측이 클립 없는 빈 보이스의 `AudioSource.time`을 읽어서 난 것**(게임 코드 아님). 그 밖의 경고(`ClipAlignment` · `Pattern` 검증, `MusicPlayer Tutorial_PreBattle 길이` 등)는 이번 변경과 무관한 기존 것이다.

### 미확인 (I절)
- **귀로 본 음색 · 음량 균형 · 겹침**(경호원/오노가 같은 `Blip_Soft`를 쓰는 점, 전투 효과음 속 가독성)은 확인하지 못했다. 위 항목은 전부 재생 시작 시점의 클립 · 음높이 · 음량 값 계측이다. 실제로 소리가 나는지(믹서 라우팅 · 오디오 출력 장치)는 `AudioSource.isPlaying`이 true인 것까지만 봤다.
- `Explore_Stage1` · `Explore_GizmoTest`의 `DialogUI`는 표 배선만 확인(씬 YAML grep)했고 실제로 대사를 띄워 보지 않았다. 코드 경로는 Tutorial의 `DialogUI`와 같다.
- 실제 시퀀스 안에서 `DialogStep`이 흐르는 경우(스텝 24 오가타 대사는 Plan 표에 있으나 현재 시퀀스에는 `DialogStep`이 없다)와 실제 사용자 입력으로 넘기는 경로(버튼 클릭 `ShowNextLine`)는 호출 경로를 리플렉션으로 직접 불렀다.
- "중간에 끊긴 타자기 칸 → 바로 다음 타자기 대사" 재사용 조합, 한 프레임에 같은 보이스가 다시 시작되는 8보이스 소진 상황(블립이 많이 겹칠 때)은 만들지 못했다.
- 가이드 바크는 R1에서 시퀀스 마지막 바크로만 봤다(연타 드릴 자체는 사본에서 제거).
- 실행 R1은 오토플레이(정타 경로) 위에서 진행했다. 이번 항목은 판정과 무관해 실패 경로는 범위 밖.

---

## J절 QA (Plan J-0 ~ J-4 · Step 41: 팩스 방향 · 종이 분리 · 종이가 나오는 컷)

실행 환경: `Tutorial` 씬(판정 창 0.10/0.25, 이번 항목은 판정과 무관), 에디터 플레이 1회(R-J1, 시퀀스 자동 시작, 오토플레이 아님·판정 입력 없음), 플레이 중 리컴파일 없음. 플레이 도중 Walkman 대기 · 주차장 · `Unlock 'tutorial_done'`에는 닿기 전에 로거가 Insert 샷 +3.45초에서 `isPlaying = false`로 멈췄다. 코드·씬·에셋 수정 없음, 씬 저장 없음(플레이 종료 후 `isDirty = True`였으나 시작 전 git status에 이미 `Tutorial.unity`가 수정 상태였다 — 이번 실행이 만든 변경인지 구분 못 함).
측정 방법: `eval_file`로 `EditorApplication.update` 로거를 심어 프레임마다 `Time.time` · 디렉터 시각 · `FaxPaper` 활성 · `Mask/Paper.anchoredPosition.y` · 종이 월드 최저 y를 파일로 기록, 지정 시각에 임시 카메라(`Camera.main` 복제, 1280x720)로 PNG 렌더. 에디터가 렌더 캡처 때문에 약 3fps(프레임 간격 0.1~0.33초)로 돌아 **시각은 프레임 단위(~0.3초)로만 해상도가 있다.** 증거: scratchpad `j_log.txt`, `j_close_{pre,start,mid,end,post}.png` · `j_oblique_*.png` · `j_side_*.png` · `j_game_ins{0,1,2}.png` (`C:\Users\tw.kim\AppData\Local\Temp\claude\4086480107d48d44\06388a7e-8872-4182-a9b7-62f0fccab5b4\scratchpad\`).

### Plan 대조 (J)
| Step | 상태 | 근거 |
|---|---|---|
| 37 방향 · 종이 두 장 제거 | 완료 | `Office/Prop_FaxMachine` 회전 (0, 180, 0), 단일 메시 렌더러(삼각형 9738) 하나. `Cam_FaxClose` 렌더에서 키패드·출력 트레이가 카메라 쪽, 뒤 급지대·앞 트레이에 종이 없음(`j_close_pre.png`) |
| 38 `FaxPaper` · 시작 자세 | 완료 | `FaxPaper`(Canvas, `FaxPaperFeed`) > `Mask`(`RectMask2D`, 210x337) > `Paper`(210x297, 상단 피벗). 시작 y = 종이 높이(297) → 마스크 위쪽 밖. `j_close_start.png`에 종이 안 보임 |
| 39 소리 · `TL_FaxPrint` · `Director_FaxPrint` | 완료(소리 실제 재생은 미확인) | 에셋: `Tutorial_PagerBuzz` 시작 0.0(길이 0.928) · `Tutorial_FaxReceive` 시작 0.9(길이 3.0) · Activation `FaxPaper` 1.6~4.2, Post-playback `Active`, 타임라인 길이 4.2. Plan 표기는 "소리 3종"인데 구현은 2종(수신음+인쇄음을 한 클립으로 합침) — Plan J-3 구현 노트가 이미 밝힌 편차 |
| 40 `Cam_FaxInsert` · 시퀀스 · 시나리오 | 완료 | `Cam_FaxInsert` 위치 (-0.26, 1.25, -59.47) 회전 x 85.4 FOV 38. 시퀀스 6번 = `TimelineStep`(슬롯 `DirectorFaxPrint`), 0번 `Shot CamFaxClose`(duration 0) |

### 테스트 케이스 (J)
| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-J01 | 정상 | 플레이, `Cam_FaxClose` 자리 | 시작 직후(rel 1.53s) 렌더 | 팩스가 카메라를 향함(키패드·트레이), 종이 없음 | Pass — 키패드·핸드셋·앞 트레이가 정면. 뒤 급지대는 열린 뚜껑만 보이고 종이 없음 |
| TC-J02 | 회귀 | 위와 같음 | 앞 트레이 상태 | 말려 나온 종이가 없음 | Pass(주의) — 트레이 중앙에 옅은 회색 사각 그림자가 남아 있다(Plan J-0이 "원본 그대로"라고 밝힌 텍스처). 입체 종이는 없다 |
| TC-J03 | 경계 | 플레이 | 로그: `FaxPaper` 활성 시점 | 타임라인 1.6s 이후 첫 프레임 | Pass — 활성 전 프레임 `active=False`(디렉터 시각 1.533까지), 다음 프레임(1.866, Time.time 2.220)에 `active=True`, y=297.00. 프레임 해상도 0.33s라 "1.6s 정각"은 확인 못 함(1.6~1.87 사이) |
| TC-J04 | 정상 | 플레이 | 프레임별 y 로그, 구간 속도 | 297 → −40을 2.0초 등속 | Pass — y 297.00(t 2.220) → 240.83(2.553) → 205.64(2.762) → 159.85(3.034) → 103.68(3.367) → 47.51(3.700) → 5.89(3.947) → −12.73(4.058) → −40.00(4.391). 구간 기울기 −168.4~−168.5/s(= 337/2.0 = 168.5)로 전 구간 일정, 297에서 시작해 2.0초 뒤 −40 정지 |
| TC-J05 | 경계 | 플레이 | 타임라인 종료(길이 4.2) 후 종이 | 사라지지 않고 −40에 머묾(Post-playback Active, 되돌림 없음) | Pass — 디렉터가 Paused/time 0으로 내려간 뒤(rel 4.356부터 7.8초까지 15프레임 이상) `active=True`, y=−40.00 고정. 되돌아가는 프레임 없음 |
| TC-J06 | 정상 | 플레이 | 정면(`Cam_FaxClose`) 시작·중간·끝 렌더 | 종이가 몸통 밖에서 보이지 않고 앞 출구에서 나옴 | Pass — 시작: 안 보임. 중간(y 160): 몸통 앞 아래 틈에서 종이 아랫부분(「黒塚組 本部」)이 나와 있음. 끝(y −13): 머리글 「絶縁状」「大野」까지 나옴. 몸통 위·뒤로 번지는 종이 없음 |
| TC-J07 | 경계 | 플레이 | 비스듬한 각도(+x 앞쪽) 시작·중간·끝 렌더 | 몸통 속에서 종이가 삐져나오지 않음, 끝에 책상 위에 눕음 | Pass — 중간·끝 모두 종이가 앞 슬롯에서만 나와 트레이 위로 눕는다. 뒤·옆면으로 새는 조각 없음 |
| TC-J08 | 경계 | 플레이 | 옆(−x)에서 렌더 | 종이가 책상을 뚫지 않음 | 미확정 — 렌더 위치 앞에 기둥(캐비닛 쪽 오브젝트)이 시야를 가려 종이 옆면이 거의 안 보인다. 수치로 대신 확인(TC-J09) |
| TC-J09 | 경계 | 플레이 | 종이 사각형 월드 최저 y 로그(`GetWorldCorners`) | 끝에서 책상 윗면(0.719)을 안 뚫음 | Pass — 끝(y −40)에서 0.7200(책상 위 +1mm), 중간에는 0.7246~0.777 사이로 단조 감소. 바닥은 0.7200에서 멈춤. 책상 윗면 0.719는 지시문 값을 그대로 사용했고 책상 콜라이더/메시는 따로 재지 않았다 |
| TC-J10 | 정상 | 플레이 | `Cam_FaxInsert` 샷(타임라인 종료 +0.5/+1.9/+3.1초) 렌더 | 문면 전체가 읽힘(머리글 受信 11.12.27 23:41 … 黒塚組 本部) | Pass — `j_game_ins1.png`: 「受信 11.12.27 23:41 P.01」 · 「絶縁状」 · 사진 자리 · 「大野」 · 「組の金 横領」 · 「場所 …駐車場」 · 「黒塚組 本部」 전부 프레임 안, 글자 크기 충분. 종이 위아래 여백은 위(팩스 하단 가림 ~110px) 아래(~20px)로 아래가 빠듯 |
| TC-J11 | 정상 | 플레이 | 메인 카메라 포즈 | 타임라인 종료 후 `Cam_FaxInsert` 자리로 컷 | Pass — 종료 +0.53/+1.91/+3.12초 모두 메인 카메라 (-0.26, 1.25, -59.47) · 회전 x 85.43 · FOV 38(= `Cam_FaxInsert`), 3.12초까지 유지(3.5초 컷은 +3.45초에 플레이를 끊어 확인 못 함) |
| TC-J12 | 회귀 | 플레이 | 소리 시각 | 삐삐 0.0 · 팩스음 0.9 | 부분 — 에셋 데이터(클립 시작 0.0 / 0.9)로만 확인. 실제 재생은 못 봤다: Timeline 오디오 트랙이 바인딩 없는 트랙이라 씬 `AudioSource` 목록에 `Tutorial_PagerBuzz`/`FaxReceive`가 안 잡혔다(`isPlaying` 감시, `Tutorial_DowntownAmbience`·`PreBattle`만 잡힘) |
| TC-J13 | 회귀 | 플레이 | 시퀀스 0~9 순서 · 시간 | 이전과 동일 | 부분 — 0번(`CamFaxClose`)→6번 `TL_FaxPrint`(4.2초)→7번 `CamFaxInsert` 순으로 동작. 8~9번 이후는 의도적으로 멈춰 확인 안 함. 1~5번은 디렉터가 렌더 첫 프레임(frame 3)에서 이미 Playing이라 모두 즉시 지나간 것으로 보인다(스텝별 시각은 따로 안 쟀다) |
| TC-J14 | 회귀 | 플레이 | 콘솔 | 이번 변경에서 나는 오류 없음 | Pass — 이번 변경 관련 오류·예외 0건(아래 "콘솔") |

### 버그
없음. (Critical / Major / Minor 해당 없음)

### 관찰 (버그 아님 · 의견)
- **종이가 아랫변부터 나온다**(TC-J06 중간 렌더: 「黒塚組 本部」가 먼저 보이고 머리글은 마지막에 나온다). 종이가 아래 방향으로 밀려 나오는 구조라 아랫변이 앞장선다. Plan J-3이 "머리글이 팩스 쪽"으로 둔 선택(Insert 샷에서 바로 읽힘)의 결과이고 Plan 위반은 아니다. 실제 팩스는 머리글부터 나온다 — 근거 문서 없음 → 의견(원하면 문면을 180도 돌려 나오는 쪽을 머리글로 하고 Insert 샷에서 위아래를 맞추는 대안).
- **Insert 샷 종이 아래 여백이 얇다**(~20px/720px, 위쪽은 팩스에 ~110px 가림). 문면은 다 보이지만 해상도·카메라 FOV가 달라지면 아랫줄 「黒塚組 本部」가 가장자리에 걸릴 수 있다. 의견.
- 종이 시작 시각은 `FaxPaperFeed.OnEnable`부터 2.0초라, 활성화가 늦으면(프레임 지연) 종이가 끝나는 시각도 같이 밀린다. 이번 실행: 활성 프레임 Time.time 2.220 → y −40은 4.391(정상 4.22 이후 첫 프레임). 타임라인 끝(4.2) 안에 완료되는 것은 이번에 확인했으나 에디터 3fps 조건이라 정상 fps에서는 더 여유가 있다.
- 에디터 프레임이 약 3fps였던 것은 로거의 렌더 캡처(프레임마다 PNG 3장) 때문이다. 게임 시각 자체는 정상 진행(디렉터 시각 = `Time.time − 시작`).

### 콘솔
- 이번 구간(`Tutorial` 플레이 1회) 게임 코드 오류·예외 0건. 같은 목록의 오류 `No command named 'editor status'` · `Main thread operation timed out`은 도구 쪽(에디터 플레이 진입·렌더 중 응답 지연)이다. 경고는 기존 것(`MusicPlayer Tutorial_PreBattle 길이`, `Pattern` · `ClipAlignment` 검증 경고, `Attempting to get time on an audio source…` = 이전 I절 계측의 잔류)이다.

### 미확인 (J절)
- **소리가 실제로 그 시각에 나는지**(TC-J12): 에셋 값만 확인. 귀로 확인하지 못했다.
- 시퀀스 6번 이전(1~5번)의 개별 소요 시간, 7번 `Shot CamFaxInsert` 3.5초 후의 컷(8번 이후)은 확인하지 않았다(Walkman 대기 · 주차장에 닿지 않으려 +3.45초에서 정지).
- 옆(−x)에서 본 종이·책상 접촉 렌더(TC-J08)는 시야가 가려 확정 못 했다. 최저 y 수치로 대체.
- 책상 윗면 높이 0.719는 지시값을 썼고 책상 메시를 직접 재지 않았다.
- 정상 프레임레이트에서의 연속 움직임(눈으로 본 부드러움)은 3fps 조건이라 판단 못 했다. 수치상 등속만 확인.
- 이 항목의 Step 41 `[ ]` 체크 갱신은 하지 않았다(Plan 문서는 QA가 고치지 않는다).


---

## K. 팩스 종이 IK · 문서 UI (Step 42~46)

검증일 2026-11-26. 씬 `Tutorial`(판정 창 0.10/0.25 — 이 장면은 판정 없음), 시퀀스 `Seq_Tutorial` 스텝 0~18(18 = 워크맨 `WaitInput`에서 정지). 플레이 중 리컴파일 없음. 코드·씬·에셋 수정 없음(씬 저장 안 함).
- 방식: 에디터를 일시정지 상태로 플레이 진입 → PlayerLoop PostLateUpdate에 프레임 로거 훅(리그 무게 · 손/종이 월드 좌표 · `DocumentView` 상태 · 스텝 번호) → 해제. 장면 속도는 `Time.timeScale` 0.4(실행 1) / 0.6(실행 2)로 낮췄고 끝나고 1로 확인. 스크린샷은 `ScreenCapture`(오버레이 UI 포함) + 임시 카메라 3대(옆 · 앞왼 · 위, 런타임 전용 오브젝트).
- 실행 1(전체 흐름 · 로그): 훅이 스텝 7에서 붙어 **스텝 6(`TL_FaxPrint`) 구간은 로그가 없다**. 실행 2(일시정지 프록시): 스텝 1에서 훅.
- 숫자키는 `PatternHandler.OnNodeConnected`를 리플렉션으로 `Invoke(4, Vector3.zero)` — 스텝 11에서 1회만. 스텝 18에서는 어떤 입력도 보내지 않았다.
- 안전 확인: 시작 전 `Progress.Flag.tutorial_done` = 미설정(GetInt 기본값 -1), 종료 후 같은 값(-1). `Unlock` 도달 안 함. `Time.timeScale` 1 복귀. 실행 후 `isPlaying=False`. 씬 `isDirty=True`는 시작 전부터 `Tutorial.unity`가 git 수정 상태였던 것(저장 안 함).

### Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 42 Animation Rigging · `RigBuilder`/`Rig_Office` · `OfficeActorRig` | 완료(기능 일부 불일치 아래 BUG) | 씬: `Kira_OfficeActor`에 `RigBuilder`(레이어 `Rig_Office` active, weight 1) · `MultiAimConstraint` 4(Lean 0.75 / LookChest 0.15 / LookNeck 0.35 / LookHead 0.6) · `TwoBoneIKConstraint` `ArmL`(upper_arm.L → lower_arm.L → hand.L, target `HandTarget`, hint `HandHint`). `OfficeActorRig` 직렬화 참조 전부 연결(NULL 없음). Animator 컨트롤러 `Talking_Casual_Idle`, culling AlwaysAnimate. 코드: `Assets/02. Scripts/Character/OfficeActorRig.cs`. Plan K-1의 "눈은 VRM LookAt을 같은 LookTarget으로"는 코드·씬에서 확인 못 함(`OfficeActorRig`에 눈 처리 없음) → 누락 가능, 확인 필요 |
| 43 `TL_FaxPrint` 시선 Signal · `TL_TakePaper` · 배선 | 완료 | `TL_FaxPrint` 4.2초, 마커 `Sig_LookFax` t=0.9. `TL_TakePaper` 1.4초, 마커 `Sig_LookPaper` 0 · `Sig_Reach` 0.2 · `Sig_Grab` 0.8 · `Sig_Lift` 0.85(Plan K-5와 일치). `Director_TakePaper` · `Director_FaxPrint` 존재, playOnAwake 꺼짐. 런타임에 Signal이 실제로 `OfficeActorRig`를 움직임(아래 TC) |
| 44 `DocumentView` · 다음 아이콘 · 찢기 · `DocumentStep` | 완료(톱니선·소리는 미확인) | `UI/DocumentView.cs`, `SequenceSystem/Steps/DocumentStep.cs`. 런타임 `DocumentView.Instance` 존재 |
| 45 시퀀스 재저작 | 완료 | `Seq_Tutorial` 순서: 6 `TL_FaxPrint` → 7 `Shot CamFaxInsert 3.5s` → 8 Shot(0s) → 9 `TL_TakePaper`(슬롯 `DirectorTakePaper`) → 10 `Document Show` → 11 `WaitInput`(anyNode) → 12 `Document Tear` → 13 `SetActive FaxPaper off` → 14 `Shot CamKiraOffice 0.8s` → 15·16 AudioFade → 17 Shot → 18 `WaitInput`. 런타임 스텝 진행이 이 순서와 일치 |
| 범위 밖 | 없음 | 이번 K 변경 외 수정 확인 못 함 |

### 테스트 케이스 (K)
| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-K01 | 정상 | 플레이, 스텝 7 | 로그: 머리 Aim 무게 · 머리→`LookTarget` 각도 | 인쇄 뒤 키라가 팩스 쪽을 봄 | Pass(부분) — 스텝 7 첫 프레임부터 LookHead 0.60 · LookNeck 0.35 · LookChest 0.15(= 저작 무게 × 1), 머리 축↔목표 각도 7~8도, 목 17~18도. 스텝 6 중 시각(0.9초 Signal)은 로그가 없어 **미확인** |
| TC-K02 | 정상 | 스텝 9 | `Sig_LookPaper`(0) | 시선이 종이로 | Pass — 머리 각도 8~13도(`LookTarget`이 `PaperAnchor`/`LiftPoint`를 따라감, 로그 aimAng) |
| TC-K03 | 정상 | 스텝 9, Reach | arm 무게·Lean·spine 각 로그 | 허리를 숙이며 손을 뻗음, 무게 부드럽게 증가 | Pass — arm 0.00→1.00을 0.3초 보간(T8.32~8.74), Lean 0→0.75, spine 각 3→27도. 도중 튐 없음 |
| TC-K04 | 정상 | 스텝 9 도달 완료 | 손 뼈 ↔ 종이 면 거리(종이 `RectTransform` 기준 z), 손가락 뼈 전체 z 범위, 스크린샷 | 왼손이 종이 아래 가장자리에 닿음(관통 · 허공 없음) | **Fail** — BUG-K2 |
| TC-K05 | 정상 | Grab 순간 | 프레임별 손/종이 월드 이동량, Lean 무게 | 무게 튐 · 위치 튐 없음 | **Fail** — BUG-K1 |
| TC-K06 | 정상 | Lift | 종이 월드 y · 가슴 y 대비 | 집은 뒤 종이가 손을 따라 가슴 앞으로 올라옴 | Pass — 종이 부모 `hand.L`, 종이 중심 y 0.802→1.203(가슴 y −0.31→+0.09), 가슴과 거리 0.49→0.31m, 프레임당 이동 ≤0.019m 연속. 손 목표 오차 `handErr` 0.000(들어 올린 뒤) |
| TC-K07 | 경계 | Lift 직후 | 종이 상대 위치 | 손 ↔ 종이 상대 자세 유지 | Pass — 손 기준 종이 좌표 (0.000, −0.055, −0.107) 고정(Lift 중 불변) |
| TC-K08 | 정상 | 스텝 10~11 | 로그 `doc` · alpha · icon, 스크린샷 | 들어 올린 순간 문서 UI(이미지 + 오른쪽 아래 화살표 깜빡임) | Pass — Showing 0.25초 alpha 0→1(+위로 올라옴), Shown에서 icon alpha 0.97→0.85→0.44→0.14→0.10(깜빡임 최소 0.10, 최대 ~1.0). 스크린샷: 絶縁状 문면 전체 + 오른쪽 아래 `>` 아이콘. 문서가 뜬 시점에 3D 종이는 이미 가슴 높이에 있음 |
| TC-K09 | 정상 | 스텝 11 | 숫자키 4(인덱스 4) 1회 | 하나로 반으로 찢김 | Pass — 입력 직후 스텝 12 진입, `Tearing` 0.83초 후 Hidden. 스텝 11을 벗어난 건 입력 1회뿐 |
| TC-K10 | 정상 | 찢기 | `halfLeft` 위치 로그 · 스크린샷 | 톱니 선, 찢는 소리, 좌우로 벌어짐 | 부분 — 위치: strain 중 (−157.5→−221.3, −21.0)까지 벌어짐 확인. 스크린샷은 strain 단계(0.15초)라 가운데 이음선에 미세한 어긋남만 보임, **톱니 모양은 육안 확인 못 함**. 찢는 소리 재생(`tearClip` 연결 · 실제 출력)은 **미확인** |
| TC-K11 | 정상 | 찢기 끝 | `FaxPaper` active, 손/시선 무게 | 찢은 뒤 3D 종이 꺼짐 · 손/시선 내려감 | Pass — 스텝 13에서 `paperAct=False`, arm 1.00→0.40→0.16→0.00, LookHead 0.60→0.24→0.10→0.00(스텝 14 진입 후 약 0.3초). 튐 없음(프레임당 손 이동 ≤0.0105m) |
| TC-K12 | 경계 | 찢기 중 | 3D 종이 | 문서가 가리는 동안 꺼짐 | Pass(주의) — 3D 종이는 Tearing 내내 켜져 있다가 문서 alpha 0.09(거의 투명)에서 꺼진다. Plan K-3 "찢기가 끝나면" 그대로. alpha 0.5 이하 구간에서 뒤의 손 종이가 비칠 수 있으나 키라 샷이 아니라 검은 배경 위 문서라 거슬림은 확인 못 함 |
| TC-K13 | 정상 | 스텝 14~18 | 카메라 · 스텝 | 이어서 이어폰 페이드 → 워크맨 샷 | Pass — 스텝 14 `Cam_KiraOffice`(0.8초) → 16 → 18에서 `Cam_Walkman`. 스텝 18에서 정지 |
| TC-K14 | 회귀 | 스텝 9 | `Cam_KiraOffice` 화면 | 손과 종이가 보임 | 부분 — 게임 카메라(뒤 오른쪽 위)에서는 허리 숙인 키라와 팩스 · 종이가 보이나 **왼손은 몸에 가려 안 보인다**(`g_3_reached`, `g_4_grabbed`). 손 접촉 연출은 이 샷으로는 판단 불가(Plan K-5가 의도한 구도지만 기대 항목 "손이 종이에 닿음"은 이 샷에서 확인 불가) |
| TC-K15 | 정상 | 일시정지 | `PauseDirector` 탐색 | ESC로 문서 등장/찢기 멈춤 | **실행 불가** — `Tutorial` 씬에 `PauseDirector`가 없다(비활성 포함 `FindObjectsByType` 0개, `Tutorial.unity` YAML에 스크립트 GUID 없음. 프리팹·씬 어디에도 YAML 참조 0개). ESC 자체가 이 씬에서 동작하지 않음 → BUG 아님 · 관찰로 기록 |
| TC-K16 | 정상(대체) | 프록시 | `Time.timeScale = 0`을 1.5초 건 뒤 풀기(PauseDirector와 같은 방식) — P1 Reach 중 · P2 문서 Showing 중 · P3 Tearing 중 | 리그 · 타임라인 · 문서가 같이 멈추고 풀면 이어서 진행 | Pass — P1: arm 0.512, 손 좌표, `Director_TakePaper.time` 0.393 전부 불변. P2: `dvT` 0.089 · alpha 0.355 불변. P3: `dvT` 0.261 · `halfLeft` (−221.3, −21.0) 불변. 모두 풀면 이어서 진행해 스텝 18까지 도달. `DocumentView`가 `Time.deltaTime`을 쓰는 것과 일치. **진짜 ESC 경로는 미검증**(TC-K15) |
| TC-K17 | 회귀 | 전체 | 콘솔 | 이번 변경 관련 오류 없음 | Pass — 실행 1·2에서 `LogType != Log`는 경고 1건뿐: `[MusicPlayer] 'Tutorial_PreBattle' 길이가 박의 정수배가 아닙니다(141.38박)` (기존 경고). 에러·예외 0건 |

### 버그
#### BUG-K1: 집는 순간 허리 숙임 무게와 자세가 한 프레임에 튄다
- 심각도: Minor(연출 어긋남)
- 재현율: 1/1회(수치 상 결정적 — `Apply`가 보간 없이 곱셈 값을 바로 대입하는 코드 경로)
- 환경: `Tutorial`, 사무실 스텝 9(`TL_TakePaper`), 디버그 강제 입력 없음. 타임스케일 0.4
- 재현 스텝: 1. `Tutorial` 플레이. 2. 스텝 9가 시작되고 `Sig_Grab`(0.8초)이 나갈 때까지 둔다. 3. `Rig_Office/Lean` 무게와 척추 각을 프레임별로 본다.
- 기대 결과: 무게 튐 없음(Plan Step 46 · K-1 "0.3초 보간").
- 실제 결과: f476→f477 사이에 Lean 무게 0.75 → 0.30(보간 없이 한 프레임), `spine`↔몸 위 방향 각 27도 → 10도, 같은 프레임에 손에 붙은 종이가 월드에서 0.0599m 이동(전후 프레임 이동량 0.0002 / 0.0023). 손 목표 오차 0.049 → 0.108. 이 프레임은 스크린샷 캡처로 지연(실시간 0.6초, 게임 0.133초)이 있었으나 자세 변화량은 시간이 아니라 무게 값에 의한 것이라 정상 프레임에서도 한 프레임에 같은 변화가 난다.
- 증거: `kq/kA.txt`(스크래치패드) f476~f477 행. 코드: `OfficeActorRig.cs` `Apply()`의 `leanConstraint.weight = leanBase * reachWeight * (grabbed ? 0.4f : 1f)` — `grabbed`가 `Grab()`에서 즉시 true가 되어 배율 1→0.4가 바로 적용됨(다른 무게는 `MoveTowards`로 보간).
- 추정 원인: 위 코드(확인한 사실은 값의 불연속, 원인은 코드 읽기에서의 추정)

#### BUG-K2: 뻗은 왼손이 종이 아래 가장자리에 닿지 않고 허공에 뜬다
- 심각도: Major(Plan 규칙 위반 — "손이 종이 집는 점에 닿음(관통 · 허공 없음)")
- 재현율: 1/1회(Reach 완료 후 약 1초간 안정 상태에서 수치 일정)
- 환경: `Tutorial`, 스텝 9 Reach 완료 ~ Grab 직전(T8.74~8.90). 타임스케일 0.4
- 재현 스텝: 1. `Tutorial` 플레이. 2. 스텝 9 Reach(arm 무게 1.00) 도달 뒤 Grab 전까지 손 뼈 `hand.L`을 `Office/FaxPaper/Mask/Paper` 기준으로 측정한다.
- 기대 결과: 손(손가락)이 종이 아래 가장자리 부근 종이 면에 닿는다(Plan K-2 · K-5, Step 46).
- 실제 결과: `hand.L` 손목이 종이 면에서 법선 방향 0.107m, 아래 가장자리(`PaperAnchor`)보다 0.055m 아래. 손 뼈 전체(손가락 포함) 종이 면까지 거리 0.047~0.122m(전부 같은 쪽 — 면 관통 없음, 접촉도 없음). IK 목표 `HandTarget`에서 손 뼈가 0.043~0.049m 못 미침(`handErr`, 팔이 목표까지 안 닿음). 임시 카메라 옆 샷(`c_3_reached_side`, `c_4_grabbed_side`)에서 손이 종이 오른쪽 아래 가장자리 위에 떠 있다. 이어서 Grab에서 종이가 손으로 순간 이동하며 붙는다(BUG-K1의 6cm 점프와 같은 프레임).
- 증거: `kq/kA.txt` f461~f476 `handInPaper(x,y,z)=(0.000,-0.088→-0.055,-0.110→-0.107)`, `fingerZ[-0.122,-0.047]`, `handErr` 0.022→0.049. 스크린샷 `kq/c_3_reached_side.png`, `kq/c_4_grabbed_side.png`, `kq/g_3_reached.png`(스크래치패드).
- 추정 원인: 추측 — `GrabHand` 목표가 손뼈(손목) 기준인데 손 모델 두께·손가락 방향 보정이 없고(`z` 0.107m), 허리 숙임 0.75에서도 팔 길이가 모자라 `handErr`가 남는 것으로 보인다. 확인하지 않음. (Plan K-5가 이미 "어깨→종이 0.83m로 안 닿는다"고 자리를 옮긴 이력이 있음)

### 관찰 (버그 아님 · 의견)
- ESC 일시정지는 `Tutorial` 씬에 존재하지 않는다(TC-K15). Plan K-3 문구("일시정지 중엔 멈춘다")는 `Time.deltaTime` 사용으로 충족되나, 실제 ESC가 안 되므로 지금은 확인할 경로가 없다. 튜토리얼에 일시정지를 둘 계획이면 `PauseDirector`(`chartPlayer` 필요 — `Pause()`가 null이면 조용히 반환) 배선이 필요하다. 의견.
- `Cam_KiraOffice`에서 왼손이 몸에 가려 접촉이 안 보인다(TC-K14). 접촉 불량(BUG-K2)이 화면에는 거의 안 드러날 수 있다 — 반대로 문서 UI가 곧바로 화면을 덮으므로 영향은 작다. 의견.
- 종이는 찢은 뒤 `FaxPaper`가 꺼진 채 `hand.L` 자식으로 남는다(`par=hand.L`, `paperAct=False`). 장면 재시작은 씬 재로드라 영향 없음. 같은 씬에서 `Release` 뒤 재사용하면 위치가 손 기준일 수 있음. 의견.

### 미확인 (K절)
- 스텝 6(`TL_FaxPrint`, 0.9초 `Sig_LookFax`) 중 시선이 팩스로 돌아가는 모습 — 실행 1의 훅이 스텝 7에서 붙어 로그가 없다(스텝 7 시작 시 이미 LookHead 0.60 · 각도 7도로 팩스를 보는 상태만 확인).
- 눈(VRM LookAt) 방향, 찢는 소리 실제 재생(`tearClip` 직렬화 값 · 출력), 찢는 선의 톱니 모양, `ESC` 실제 일시정지 경로.
- Step 46의 `[ ]` 체크 갱신은 하지 않았다(Plan 문서는 QA가 고치지 않는다). 위 BUG-K1 · K2가 열려 있어 `[x]`는 보류 권장.

### K 수정 (메인, 2026-11-26)
- BUG-K1 수정: `OfficeActorRig` 숙임 배율 보간(`leanScale`).
- BUG-K2 수정: 배우 5cm 전진 + 집는 손목 높임 — 재측정 손 IK 오차 2.7cm, 손가락 끝이 종이 가장자리 안쪽 6mm · 면 위 1.8cm.
- 눈 LookAt 미연결 지적: 연결돼 있음(`Vrm10Instance.LookAtTarget = RigTargets/LookTarget`, 타입 값 0 = SpecifiedTransform).

