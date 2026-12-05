# Encounter — 씬 분리·전환 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 9. 씬 전환 / 곡 선택
- **`SongSelectManager`**: 곡 선택 씬에서 `SelectChart(chart)` → `GameSession.SelectedChart` 등록 후 `BattleScene` 로드. 씬 이름은 `gameplaySceneName` 인스펙터 값이 진실의 원천이다(코드 기본값은 폴백).
- **`GameSession`**(Singleton, DontDestroyOnLoad): 씬을 넘어 `SelectedChart`를 전달. `ChartPlayer`가 읽는다.

#### ⚠ 탐색 + 전투 씬 분리 구조 (씬 배선만 미구현 — 코드는 있다)

> 스테이지 사이는 탐색 씬으로 잇는다(`Story_Revenge.md` §8-1). **새 스토리는 엔딩이 하나다.**
> **구현됨 — §18 탐색 전투.** 탐색 씬은 열릴 때 `CombatRig.unity`(플레이어 · 전투 일습 · 카메라)를 가산으로 올린다. **⚠ 탐색 중 전투는 탐색 씬 안에서 일어난다 — 씬을 넘기지 않는다.** 탐색의 적은 짧은 패턴이 사슬로 이어진 적이다(마주치면 패턴으로 처치, 선공하면 방어 패턴 후 처리).

플레이어가 **탐색 씬을 3인칭으로 걸어 다니고** 무대에 들어서면 곡이 시작되며, 끝나면 **떠난 그 자리에 선 채** 이어지는 구조다.

- **씬은 셋으로 나뉜다** — `Explore_Stage{N}`(탐색 + 그 무대의 복제 구조) / `BattleScene`(전투 오브젝트 일습 한 벌) / `StageBackground_Stage{N}`(프롭·라이트만, 전투 씬에 **가산 로드**).
  - **⚠ 나눈 이유** — 전투 오브젝트 일습(Canvas·`PatternHandler`·`EnemyDirector`·`CameraDirector`·vcam들·`Pool`)을 **한 벌만 유지**한다.
  - **⚠ 배경이 프리팹이 아니라 씬인 이유**: 베이크 라이트맵은 씬에 딸린다. 실시간 전환은 불가하다 — `BattleScene` 라이트가 **Point 12 + Directional 1**인데 `PC_RPAsset`의 `AdditionalLightsPerObjectLimit`이 **4**라 바닥과 벽이 다른 라이트로 켜진다.
  - **⚠ 이음매가 안 보여야 한다.** 경계에 로딩 화면·진행바·확인 창·스테이지 이름을 두지 않는다(`ScreenFader`의 검은 페이드뿐).
  - **⚠ 탐색 씬에도 그 무대를 같은 배치표로 세우고 중심을 월드 원점에 맞춘다**(§13 `Build Stage Layout`을 그 씬에서 한 번 더 돌린다).
  - **⚠ 한 스테이지에 무대가 둘이면 탐색 씬도 둘이다**(원점 무대는 씬마다 하나) — 씬 이름을 `stageIndex`에서 파생시키면 안 된다.
- **⚠ 스테이지가 끝나는 조건은 §16이 든다** — 스토리 모드는 `StageMode.Loop`, 곡 길이로 끝나는 동작은 `Linear`. **`GameMode`와 `StageMode`는 직교한다.** 목숨 0 외에 **포기**(`BattleSceneBootstrap.Abandon`)로도 나가고, 그쪽도 아무것도 기록하지 않는다.
- **모드가 둘로 갈린다**(`GameMode`) — **Story**(곡 선택 없음) / **FreePlay**(해금된 곡만 다시 치기). **`SongSelectScene`·`SongSelectManager`는 FreePlay 전용으로 남는다.** **`GameSession.ReturnScene`이 비어 있는 것이 곧 FreePlay**이고, 그러면 `BattleSceneBootstrap`이 곡 선택 씬으로 돌아가며 **`GameProgress`에 아무것도 남기지 않는다**.
- **곡은 자리에 딸린다** — `Encounter`가 자기 `SongChart`를 들고, `EncounterDirector`가 진입 감지 → 복귀 정보 기입 → 전투 씬 로드를 맡는다. `GameSession.SelectedChart` 경로를 재사용한다.
- **무대의 상태는 넷이고 전부 `GameProgress`에서 파생된다**(`Encounter.State`는 게터다 — 저장하면 등급과 어긋난다):

| 상태 | 조건 | 일렁임 | 들어서면 |
|---|---|---|---|
| `Locked` | `unlockFlag`가 안 섰다 | 없음 | 아무 일도 안 일어난다 |
| `Fresh` | 해금됐고 **완곡한 적이 없다** | 있음 | **곧바로 시작된다** |
| `Retry` | 완곡했지만 `SSS`가 아니다 | 있음 | 프롬프트 → `Interact` → 재도전 |
| `Done` | `SSS` | 없음 | 아무 일도 안 일어난다 |

- **⚠ `Locked`과 `Done`은 화면에서 똑같이 조용하다** — 일렁임의 뜻은 "지금 여기 볼일이 있다"이고, 자물쇠 아이콘·안내 문구는 없다.
- **⚠ 재도전 프롬프트는 기능 안내가 아니라 대사다**(`Encounter.retryText` = `UI` 테이블 `ui.encounter.retry`, 예: *"아직 전부 처리하지 않았어"*). `"E — 다시 도전"`을 띄우지 않는다.
    - **⚠ 멈춰 세우지 않는다.** 모드는 `Explore` 그대로이고 한 줄이 떠 있고 키 하나가 살아 있을 뿐이다(복구 경로 불필요).
  - **⚠ 대사 창의 주인은 `DialogUI`가 정한다** — `SetDialog`(브리핑)가 언제나 이기고, 끝나면 프롬프트가 되돌아온다(`ShowPrompt`/`HidePrompt`). `Encounter`는 시퀀스가 도는지 몰라도 된다.
  - **⚠ `Fresh`에는 프롬프트가 없다.**
- **진행의 조건은 완곡이지 성적이 아니다** — 등급이 `D`여도 다음으로 간다.
  - **완곡은 플래그 하나를 세운다**(`Encounter.completeFlag`). **해금 플래그와 같은 이름 공간**이라 `WaitFlagStep`도 다음 무대의 `unlockFlag`도 그대로 읽는다 — 세우는 주체만 다르다(`UnlockStep` vs `BattleSceneBootstrap`).
  - **⚠ 도중에 끊기면 아무것도 기록하지 않는다.** 목숨이 0이면(§7-6) 곡을 끊고 되돌아가며 등급도 완곡 플래그도 안 남는다. **패배 화면이 없다** — 그 무대는 `Fresh` 그대로다. ⚠ 여기서 `ReportGrade`가 새면 **`Fresh`가 `Retry`로 바뀐다**.
- **해금은 시퀀스가 하나씩 연다**(§15). `SequenceZoneTrigger`가 시퀀스를 재생하고 그 `UnlockStep`이 플래그를 세운다. **해금 순서표·의존 그래프를 만들지 않는다**(순서를 두 곳에 적으면 어긋난다).
  - **⚠ 브리핑이 "처음 열 때만" 재생되는 것도 같은 플래그가 한다**(`SequenceZoneTrigger.onceFlag`).
  - **⚠ `SequenceRunner.SetFlag`와 `GameProgress.SetFlag`는 다른 물건이다** — 러너 쪽은 씬 한정 런타임 조건, `GameProgress` 쪽은 영구 진행도. 합치지 않는다.
- **진행도 저장은 `GameProgress` 하나가 든다**(자리별 최고 등급 + 플래그). **⚠ `PlayerPrefs`는 임시 백엔드**이고 **다른 클래스가 `PlayerPrefs`를 직접 부르지 않는다**.
- **`ScreenFader`는 `Managers` 안에 산다**(§10) — 씬 언로드 중에도 화면을 덮어야 한다.
- **⚠ 복귀 좌표는 트리거가 아니라 플레이어의 그 순간 위치다.**
- **⚠ 복귀하면 플레이어는 대개 그 무대의 트리거 안에 서 있다** — 그대로면 같은 곡이 즉시 다시 시작되므로 `ExploreSceneBootstrap`이 그 자리를 `SuppressUntilExit`로 잠그고 **한 번 벗어나야** 다시 열린다.
- **⚠ 로드는 단일(Single)이다**(겹치면 라이트·오디오 리스너·`EventSystem`·플레이어가 둘씩). `StageBackground`만 가산이다.
- **무대 중심은 월드 원점**이라 §11-2의 배치·이격·프레이밍, §13의 배치표 좌표가 그대로다. 씬 경계는 **좁고 시야가 막힌 통로**에만 둔다.
- **⚠ 탐색 씬에 `CombatRig`가 올라오면 두 무버(`PlayerExploreMover`·`PlayerCombatMover`)가 같은 플레이어에 산다** — 위치의 주인은 `PlayerModeDirector`가 하나로 고른다(§11-2). `Cutscene`/`Overlay`도 거기서 정한다.
- **`ExploreSceneBootstrap.hideRigStage`**: 켜면 리그의 `Combat/Stage`(도장 세트 · 조명 · 카메라 경계)를 끈다 — 자기 세트를 가진 탐색 씬(`Explore_Tutorial`)용.
- **아직 안 된 것은 씬 배선 일부다** — 탐색 씬은 `Explore_Stage1` 하나뿐이고, `StageBackground_*` 씬이 없으며 `BattleScene`에서 배경을 분리하지 않았다. 코드는 전부 있다(`Encounter`·`EncounterDirector`·`BattleSceneBootstrap`·`ExploreSceneBootstrap`·`GameProgress`·`ScreenFader`·`UnlockStep`·`SequenceZoneTrigger`).
- 상세: `docs/SceneSplit/`

### 9-1. 씬 전환 (SceneTransition)

- **모든 씬 전환은 `SceneTransition.Instance.Load(sceneName)` 하나로 간다.** 유일한 예외는 `BattleSceneBootstrap.LoadStageBackground`의 **가산 배경 로드**(씬 전환이 아니다).
- **덮기 → 비동기 로드 → 최소 지속시간 → 넘기기**가 한 코루틴이다. `LoadSceneAsync` + `allowSceneActivation = false`, `minBlackDuration`(0.5초)과 `progress >= 0.9f`를 **둘 다** 만족해야 켠다. **진행바도 퍼센트도 문구도 없다.**
- **⚠ 페이드 인은 안 한다** — 받는 씬의 부트스트랩이 걷는다(`CoverInstantly` → 준비 → `FadeIn`).
- `ScreenFader`는 알파만 밀고, *무엇을 덮을지*는 이 클래스가 정한다. **⚠ 이미 덮여 있으면 `FadeOut` 코루틴이 즉시 끝나므로** `ScreenFadeStep` → `LoadSceneStep` 경로와 겹쳐도 두 번 깜빡이지 않는다.
- **로딩 링은 `Image` 하나다**(`Managers/ScreenFader/LoadingRing`, 우하단 고정). `FocusRing`의 그림만 재사용하고 `FocusRingView` 클래스는 안 쓴다.
  - Radial360 — **채움**은 `clockwise = true`로 0→1, **비움**은 `clockwise = false`로 1→0. **⚠ 비움이 반시계인 것이 요구다**(사라지는 쪽이 하단부터 시계방향). `fillOrigin`은 두 단계 모두 Bottom이라 코드가 안 건드린다.
  - 배선이 비면 **아이콘만 안 뜨고 전환은 성립한다**(`Managers` 없는 `SongSelectScene` 경로).
- **⚠ 시계가 전부 unscaled다** — 마무리 실루엣(§14)의 `Time.timeScale = 0.1` 상태로 들어올 수 있다.
- **시퀀스에서는 `LoadSceneStep`이 부른다.** ⚠ 그 스텝은 **일부러 안 끝난다**(`IsFinished`가 언제나 false — 끝나면 로드 중에 남은 스텝이 돈다). **시퀀스의 마지막에 둔다.**
- **튜토리얼은 마무리 실루엣이 걷히면 대사 없이 바로 넘어간다** — `Highlight(해제) → ScreenFadeStep(Out, waitForFinale) → UnlockStep → LoadSceneStep(Explore_Stage1)`. ⚠ `UnlockStep`이 **앞**이어야 한다(뒤면 영영 안 돈다). `Rift`·`FinaleDebris` 슬롯은 없다(**씬 오브젝트는 남아 있다**).
- 상세: `docs/SceneTransition/`
