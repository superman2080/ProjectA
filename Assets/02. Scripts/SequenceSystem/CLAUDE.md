# SequenceSystem — 시퀀스 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 15. 시퀀스 (SequenceSystem)
- **대사·브리핑·컷신을 에셋으로 저작하고 씬에서 재생한다.** 셋으로 갈린다 — **정의는 `SequenceAsset`(SO), 실행과 씬 배선은 `SequenceRunner`(씬), 로직은 `SequenceStep`(코드)**.
- **⚠ ScriptableObject는 씬 오브젝트를 참조할 수 없다.** 그래서 **위치는 좌표(`Vector3`)로 박고**(무대 중심이 월드 원점 고정 — §11-2 · §13), 오브젝트가 필요할 때만 러너의 **슬롯**을 거친다.
  - **슬롯 키가 전역 enum이 아니다** — enum이면 대사 추가가 코드 수정을 요구한다. 에셋이 `requiredBindings`로 자기 슬롯을 선언하고 러너 인스펙터가 그 이름마다 칸을 그린다. 스텝은 `[SequenceSlot]`이 붙은 문자열을 **드롭다운**으로 고른다(드로어가 `serializedObject.targetObject`로 에셋을 되짚는다).
  - ⚠ 슬롯은 **이름**으로 참조한다(인덱스가 아니라). 인덱스는 순서를 바꾸면 조용히 다른 것을 가리킨다.
- **⚠ `Time.timeScale`을 쓰지 않는다 — `SequenceAsset.holdMode`가 그 자리를 대신한다**(§7-3). `Keep`(모드 유지 — 걸으면서 듣는 대사) / `Overlay`(멈춰 서서 보는 대사) / `Cutscene`(Timeline이 몬다).
  - **이 필드가 위치 소유권(§11-2)도 푼다** — `MoveToStep`이 플레이어를 옮기려면 두 무버가 다 꺼져 있어야 하는데 `holdMode`가 보장한다. `Keep`인데 플레이어를 옮기는 조합은 `OnValidate`가 경고한다.
  - **⚠ 복구 경로가 셋이다** — 정상 종료 · `Stop()` · `OnDisable`. 하나라도 빠지면 *"시퀀스가 끝났는데 조작이 안 돌아온다"*가 된다.
- **⚠ 런타임 상태는 값 타입만 둔다.** 러너가 `CreateRuntimeCopy`(`MemberwiseClone`)로 **얕은 복사본**을 만들어 돌린다 — 안 그러면 경과 시간·완료 플래그가 **에셋에 직렬화된다.** 참조 타입은 공유하므로 **리스트에 `Add` 하는 식으로 수정하면 에셋 원본이 바뀐다.**
- **⚠ 클래스 이름·네임스페이스를 바꾸면 저작해 둔 시퀀스가 끊긴다**(`[SerializeReference]`, `Managed Reference missing`). 옮겨야 하면 `[MovedFrom]`을 붙인다. 네임스페이스는 `SequenceSpace`로 고정돼 있다.
- **⚠ `IState`/`StateMachine`(`02. Scripts/StateMachine/`)을 공유하지 않는다** — 시퀀스는 선형 큐라 그쪽 기능이 전부 죽고 빈 구현만 붙는다. **그 FSM은 현재 사용처가 0이다**. 전이 구성은 **실행 전에 확정한다**(해제 API를 두지 않는 이유, 헤더 주석에 있다).
- **Timeline은 아래 계층이다 — 시퀀스가 위.** `TimelineStep`이 Timeline을 부르고 **Timeline은 시퀀스를 부르지 않는다**(양방향이면 주인이 둘이 된다). 조건부 대기·분기·대사는 시퀀스가, 정해진 시간축 연출·카메라 워크는 Timeline이 맡는다.
  - **트랙 바인딩은 `PlayableDirector`가 든다** — 우리는 *"어느 director인가"*만 배선한다.
  - 타입이 `TimelineAsset`이 아니라 **`PlayableAsset`**이다(Timeline 패키지 의존이 안 생긴다). `extrapolationMode`는 재생 시작 시 코드가 `None`으로 못박는다 — 다른 값이면 **스텝이 영원히 안 끝난다.** ⚠ `Play()`한 프레임엔 `state`가 아직 Playing이 아닐 수 있어(씬 첫 프레임) 그 프레임의 상태 폴링을 버린다(`enterFrame`).
  - ⚠ Timeline Signal이 필요하면 `runner.SetFlag(...)`를 부르는 **단방향**으로만 붙인다(`WaitFlagStep`이 받는다).
- **`WaitFlagStep`이 "스텝이 콜백을 직접 못 받는 조건"의 답이다** — 트리거 볼륨 진입, 버튼 누르기. 씬 쪽이 `SequenceRunner.SetFlag(name)`을 부르면 통과한다(폴링).
- **씬 뷰 핸들** — 러너를 선택하면 모든 `MoveToStep` 목적지에 `Handles.PositionHandle`이 뜨고 목적지들을 잇는 경로 폴리라인이 그려진다.
- **플레이어가 나오는 컷신은 대역 + Timeline이다**(docs/TutorialScenario E) — 전투 플레이어 Animator는 `CharacterActionPlayer`가 몰아 Timeline Animation 트랙을 붙이면 주인이 둘이 된다. 그래서 **전투 컴포넌트 없는 대역 모델**(예: `Garage/Kira_CutsceneDouble`)을 Timeline이 몰고, 컷신 클립·경로는 대역과 Timeline 에셋에만 둔다(전투 프리팹에 안 섞는다).
  - 대역 루트 = **위치 경로 전용** Animator(`Drop_Path.anim`, 클립의 `removeStartOffset` 끔 — 켜면 상대 좌표가 된다), 자식 `Model` = 인간형 클립 전용. 둘로 나눠 서로의 루트를 안 덮어쓴다.
  - 넘겨주기는 `CutsceneDouble`(`Character/`)이 한다 — Activation 트랙이 켜면 진짜 플레이어의 **렌더러만** 끄고(GameObject를 끄면 구독이 풀린다), 끄면(Post-playback Inactive · `Stop`도 같다) 플레이어를 `handOffPoint` 자리·방위로 옮기고 되켠다. ⚠ 게임 카메라가 플레이어를 따라가므로 **끝 블렌드 전에 Signal로 `MovePlayerHere`를 불러** 숨은 플레이어를 미리 옮긴다(안 그러면 블렌드가 빈 자리를 비춘다).
  - **`TimelineStep.cutsceneMode`** — 켜면 재생 동안 `PlayerMode.Cutscene`(무버·숫자키 차단), `Exit`에서 이전 모드로. `Keep` 시퀀스 안의 컷신 구간에 쓴다. ⚠ 모드 복원은 `director.Stop()` **뒤**다(대역이 플레이어를 옮긴 뒤 무버가 잡게).
  - ⚠ 컷신을 따라가는 vcam의 타깃은 **대역**이다(진짜 플레이어는 숨은 채 제자리에 있다). 컷신 vcam 평소 우선순위는 −1(게임플레이 vcam 0보다 낮게 — Timeline 밖에서 안 이기게).
- **대사 창은 `DialogUI` 하나이고 정적 `Instance`로 찾는다.** `Singleton<T>`는 없을 때 **빈 게임오브젝트를 만들어 내서** 안 쓴다 — `null`이면 `DialogStep`이 에러를 찍고 그 스텝만 건너뛴다. ⚠ 정렬 순서는 **`Canvas` 컴포넌트가 소유한다**. ⚠ 참조가 비면 `Awake`가 에러를 찍고 멈춘다 — 이름으로 자동 배선하지 않는다(인스펙터 배선을 덮어쓴다).
  - **생김새**(docs/DialogRestyle): 프리팹 `03. Prefabs/UI/DialogBox`(씬마다 Canvas 밑 인스턴스 — 디자인은 프리팹에서 고친다). 먹빛 띠(레인 `Lane_PlateBand`) + 띠 위로 튀어나온 이름표(이름 84, 화자 색 획 — `DialogSpeakerStyle`, 이름 문자열이 키) + 대사 48 + 넘김 표시(타자가 끝났을 때만, 까딱). 열고 닫기 0.15초, 강조 줄은 대사가 펀치하고 화자 색에서 흰색으로 돌아온다. 타자기는 TMP `maxVisibleCharacters`(`CombatBarkView`와 같은 방식), 시간은 `unscaledDeltaTime`.
  - **넘기기**: 타자 중 입력 = 전문 채우기, 다 찬 뒤 입력 = 다음 줄(줄이 바뀐 직후 0.1초는 버린다). `DialogData.skipProgress`는 안 쓴다(직렬화 호환으로만 남음). 버튼(`nextDialog`) · `DialogUI.Advance()`. `DialogStep.patternHandlerSlot`을 채우면 **숫자키**(`OnNodeConnected`)로도 넘긴다(숫자키만 쓰는 튜토리얼). 튜토리얼 오토(docs/TutorialAutoplay)는 줄이 다 찍히고 창이 다 열린 뒤(`DialogUI.IsLineSettled`) `AutoInputDelay`(1초)를 보여 주고 넘긴다.
  - **초상**(docs/DialogPortrait): 띠 안 왼쪽 얼굴 칸. 화자 이름 → `DialogSpeakerStyle.Entry.portraits`(`PortraitSet`, 인물 하나에 하나 · `04. Datas/Portraits/`) → `DialogData.expression`(없으면 기본 표정 → 첫 항목 → 칸 숨김). 초상이 있으면 이름표 · 대사를 `portraitShift`만큼 민다. 에디터: 표정 드롭다운(그 화자 세트의 표정만) · `Tools/Dialog/Check Portraits`. 가이드: `docs/!Guides/Guide_DialogPortrait.md`
  - **줄 시작 알림**: `DialogUI.LineStarted`(정적 이벤트, 줄마다 · 닫히면 `null`) — 대화 배우(`DialogActor`, Character §6-4)가 듣는다.
  - **강조 줄**(`DialogData.emphasis`, docs/GarageOnoTalk): 줄이 시작될 때 `DialogUI.onEmphasisLine`(UnityEvent)이 한 번 난다 — 씬에서 효과음 · Impulse 쉐이크를 건다(튜토리얼: `Garage/OnoShoutFx`의 `AudioSource.Play` + `CinemachineImpulseSource.GenerateImpulse`, 받는 vcam에 `CinemachineImpulseListener` 필요). 표시 계층은 그게 무엇인지 모른다.
  - ⚠ 대사는 입력을 기다리므로 **Timeline 도중에 못 띄운다** — 대화가 있는 컷은 `CameraShotStep`(`restoreOnExit` 끔) → `DialogStep` → `TimelineStep` → `SetActiveStep`(샷 vcam 끔 — 안 끄면 Timeline이 끝난 뒤 그 vcam이 우선순위로 다시 이긴다)으로 시퀀스에서 짠다.
  - **⚠ UI 레지스트리(`UIManager`/`SubUIManager`)를 다시 만들지 않는다** — 실제 클라이언트가 여럿 모일 때까지. 특히 **`ScoreHudView`는 넣으면 안 된다** — `SetActive(false)`로 감추면 `OnDisable`이 구독을 풀어 점수 변화를 놓친다(§14). 새 화면(결과·일시정지·수집)도 같은 정적 접근자 4줄을 쓴다.
- **전투 중 적 대사는 `DialogUI`가 아니라 `CombatBarkView`(화면 오른쪽)다**(docs/TutorialScenario C) — `BarkStep`이 줄을 넘기고 **즉시 끝난다**(드릴이 바로 이어진다). 칸은 최대 3개(넘치면 가장 오래된 것 제거), 새 칸이 오면 위로 감속 이동하며 흐려지고(알파 1 · 0.55 · 0.3), **최신 칸은 최소 1초 보인다**(그 전에 온 줄은 창의 대기열에서 기다린다). 시간은 `Time.deltaTime`(일시정지에 같이 멈춘다). 접근은 `DialogUI`와 같은 정적 `Instance`.
- **소리 페이드는 `AudioFadeStep`**(docs/TutorialScenario F) — 슬롯의 AudioSource를 목표 음량까지(+선택 로우패스로 먹먹하게) 바꾼다. 진행은 대상에 런타임으로 붙는 `AudioFadeDriver`가 하므로 `waitForEnd`를 끄면 시퀀스가 먼저 가도 페이드가 이어진다. ⚠ 대상에 `MusicPlayer`가 있으면 `volume`이 아니라 **`MusicPlayer.FadeFactor`**를 움직인다(`MusicPlayerBase`가 음량의 주인 — 직접 쓰면 Music 채널 변경 때 되돌아간다). ⚠ 슬롯에는 **GameObject**를 배선한다(`Resolve`는 GameObject에서만 컴포넌트를 찾는다). 시간은 `Time.deltaTime`.
- **대화음**(docs/TutorialScenario I-1) — 글자가 찍힐 때마다 화자 목소리(`DialogVoice`: 클립 · 음높이 · 흔들림 · N글자마다)가 난다. 화자는 **이름 문자열**로 고른다(`DialogVoiceTable` — `DialogData.name` · `BarkLine.speaker`, 없으면 기본 목소리) → 대사 데이터는 고칠 곳이 없다. `DialogUI`는 타자기 루프에서, `CombatBarkView`는 자기 타자기(TMP `maxVisibleCharacters`, 음량 낮춤)에서 부른다. 재생은 `SfxManager`(Sfx 채널). ⚠ **가이드 바크(`BarkLine.guide`)는 한 번에 다 뜨고 무음**이다. 넘김으로 전문이 한 번에 찰 때도 무음.
- **문서는 `DocumentStep` + `DocumentView`**(docs/TutorialScenario K-3) — `Show`(문면 `DocumentContent`, 즉시 끝남) → 기존 `WaitInputStep`(아무 숫자키) → `Tear`(찢기 끝까지 기다림). 뷰는 입력을 모른다. 문서는 처음부터 톱니 마스크(stencil `Mask`) 반쪽 둘이라 찢기는 두 조각을 벌릴 뿐이다. ⚠ 캔버스 정렬 100 — `ScreenFader`(32000)보다 아래여야 페이드가 덮는다.
  - **문면은 다국어 데이터다**(docs/FaxDocument): `DocumentContent`(SO, `04. Datas/Documents/`) = 사진 + 언어(`SystemLanguage`)마다 한 장(글자 6칸 + 폰트 역할 — 한국어 `Body`, 일본어 · 라틴 `Display`). 현재 언어는 `GameProgress.Language`(기본 한국어 — 스팀 발매 때 시작 시 스팀 언어로 채운다), 없는 언어는 첫 장. 언어 추가 = 에셋에 장 하나. 그리는 쪽은 `DocumentSheetView`(종이 `Paper`에 붙는다) — 문서 UI 두 반쪽과 3D 팩스 종이(`Office/FaxPaper` · `Garage/HandFax`)가 같은 에셋을 쓴다. ⚠ 이 문면의 TMP에는 `FontRoleBinding`을 붙이지 않는다(폰트는 장이 정한다).
  - **3D 종이 뒤에는 깊이판(`DepthBacker`, 불투명 쿼드)이 있다** — 월드 Canvas는 깊이를 안 써서 화면 외곽선(`ScreenOutline`)이 종이 뒤 팩스기 선을 종이 위에 긋는다. 출력 중에는 `FaxPaperFeed.depthBacker`가 판을 보이는 부분(종이 ∩ 마스크)에 맞춰 줄인다.
- **연출 배우가 손으로 집는 것은 `HandGrabRig` + Timeline `HandGrabTrack`**(Character §6-3) — 시퀀스는 그 Timeline을 `TimelineStep`으로 부를 뿐이다. 쥔 물체를 `SetActiveStep`으로 끄면 손은 스스로 놓는다.
- **튜토리얼 오토플레이**(docs/TutorialAutoplay, 에디터 전용 — 빌드는 언제나 꺼짐): `SequenceRunner` 인스펙터 `Debug Autoplay` — `debugAutoCombat`(드릴 `PatternDrillStep` 동안만 `PatternHandler` 자동 Perfect, 나갈 때 되돌림 — 기습 회피도 같은 스위치) · `debugAutoInput`(`WaitInputStep` · `DialogStep`이 **보여 주는 것이 끝난 뒤** `debugAutoInputDelay` 1초 기다렸다 스스로 넘김 — 입력 대기는 카메라 블렌드(`CinemachineBrain.IsBlending`) · 문서 등장(`DocumentView.IsAnimating`)이 끝난 뒤부터, 대사는 줄이 다 찍힌 뒤부터 센다. 노드는 **진짜 키 경로** `PatternHandler.DebugPressKey`, 그 밖은 개수만). 기본 **둘 다 켬**. ⚠ 오토가 하나라도 켜져 있으면 `UnlockStep`이 플래그를 **기록하지 않는다**(로그만) — 진짜 완료 기록을 시험하려면 둘 다 끈다. 
- **탐색 씬의 시퀀스**(docs/ExploreTutorial): 플레이어 · 입력은 가산 로드된 `CombatRig`에 있어 인스펙터로 못 잇는다 — `ExploreSceneBootstrap.BindRig`가 리그를 올린 뒤 씬의 모든 `SequenceRunner.BindRig`(비운 `player` · `playerModeDirector` + 슬롯 `InputHandler` · `Player`)와 `CutsceneDouble.BindPlayer`를 부른다. `SequenceZoneTrigger.requireInteract`면 들어가서 E(`InputHandler.OnInteractPressed`)를 눌러야 재생하고, 안에 있는 동안 `prompt`(머리 위 E 키캡)를 보인다. `WaitInputStep`에 `Sprint`(Shift + 이동) 종류가 있다(enum 끝).
- **씬에 배선된 시퀀스는 `Tutorial` 씬의 `Seq_Tutorial`과 `Explore_Tutorial`의 `Seq_ET_*` 일곱 개다**(§9-1). `SequenceRunner.Play()`를 부르는 것은 `SequenceZoneTrigger`(§9)이고 — **`EncounterDirector`가 아니다**(그쪽은 전투 진입만 맡는다) — 그 시퀀스의 마지막 `UnlockStep`이 다음 무대를 연다.
- 사용법: `docs/!Guides/Guide_SequenceSystem.md` / 상세: `docs/GameFramework/`
