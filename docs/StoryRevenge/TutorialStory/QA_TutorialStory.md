# QA_TutorialStory

- 일시: 2026-12-01 / Unity 6000.3.11f1 / Unity CLI (`eval_file`, `screenshot`, 키보드 입력은 Input System `QueueStateEvent`로 실제 키 이벤트를 주입)
- 씬: `Tutorial`(판정 창 0.10 / 0.25, 직렬화 값 그대로) · `Explore_Tutorial`(+`CombatRig` 가산) · `Explore_Stage1`(전환 확인만)
- 방법: 오토플레이(러너 에디터 자동 입력)는 이동 · E · 드릴 실패 경로를 못 만든다. 그래서 (1) 러너의 `debugAutoInput` / `debugAutoCombat`를 플레이 중 리플렉션으로 껐다 켰고(직렬화 값 저장 없음), (2) 숫자키 · W/A/S/D · Shift · E를 실제 키 이벤트로 넣었고, (3) `DialogUI.LineStarted` · `CinemachineBrain.ActiveVirtualCamera` · 러너 `stepIndex` · `PatternHandler` 이벤트를 `Time.time`과 함께 프레임 로거로 남겼다. 로그: `Temp/qa/log*.txt`(저장소 밖 임시).
- 코드 · 씬 · 에셋 변경 없음, 씬 저장 없음, 플레이 중 리컴파일 없음. 끝난 뒤 Edit 모드 · `Tutorial` 씬(미수정)으로 되돌렸다.
- 에디터가 렌더 캡처 때문에 느려 시각은 프레임 단위(수십 ms)까지만 믿을 수 있다. 오버레이 UI(대사 창 · 키캡 HUD)는 게임 뷰 스크린샷에 안 잡힌다.

## 요약

- **버그 1건 확정(Critical)**: 술집에서 TV와 선반 자리가 겹쳐, 한 번의 E가 시퀀스 둘을 동시에 재생하고 플레이어가 영구 정지된다.
- Major 0, Minor 3, 문서 불일치 3.
- 대사 23줄(T3 9줄 + 오가타 14줄)의 화자 · 순서 · 문구와 줄마다의 카메라 전환, 상호작용 E, 이동 · 대시 키캡, 처형 드릴 정상 · 실패 경로, 씬 전환(Tutorial → Explore_Tutorial → Explore_Stage1)은 Plan대로 동작한다.

## Plan 대조

| Step | 상태 | 근거 |
|---|---|---|
| Step 1 `Story_Revenge.md` §4-0(튜토리얼 줄거리) · 시간표 · §5 표 갱신 | **누락** (Plan도 `[ ]`) | `docs/StoryRevenge/Story_Revenge.md:93-101` §0는 옛 흐름 그대로다 — 오노 구걸 · 참수 없음, 술집은 "오가타 대사 한 줄 「……문 닫는다.」", 탐색 씬 없음. 44행 "튜토리얼은 오가타가 가르친 첫 번째 원칙을 복습"도 v2에서 뺀 내용 |
| Step 2 `Scenario_Tutorial.md` 20~30번을 T3 + 씬 전환으로 다시 쓰기 | **불일치** (Plan은 `[x]`) | 20-1 · 20-2 · 21은 새 흐름이다. 그러나 22~30(술집 `TL_Bar` · 「……문 닫는다.」 · Tutorial 안 사무실 · `TL_Burn` · `U tutorial_done` · `L Explore_Stage1`, `Scenario_Tutorial.md:49-57`)이 그대로 남아 있다. 실제 `Seq_Tutorial`은 53번 `LoadScene Explore_Tutorial`로 끝나 이 행들과 어긋난다 |
| Step 2 `Scenario_ExploreTutorial.md` 신규 | 완료 | 파일 존재. 배치 · 트리거 6개 · 간략화 4건이 실제 씬과 일치(아래 TC) |
| Step 3 T3 구걸(오노 앉기 · 대사 · 처형 드릴 · 절단면) | **완료(절단 제외)**. 참수 절단은 Plan이 명시적으로 제외 | `Seq_Tutorial.asset` 스텝 39~53(오노 `OnoPlea` 켜기, `CamPleaWide` 2.5s, `DialogStep` 9줄, 대역 끄기, `EnemyDirector` 끄기, `ArmFinale`, `PatternDrill PatternExecute(3, 5)`, 페이드, `LoadScene`). 신규 `DialogShotSwitcher.cs` · `PleaHandIK.cs` · `OnoPlea.controller` · `KiraPleaDouble.controller` |
| Step 3 처형 드릴 = 1노드(D1 가: 키 4 또는 6 하나) | **불일치** | 구현은 `PatternExecute(3, 5)` = 키 4 → 6 두 노드(`Assets/04. Datas/Patterns/Templates/PatternExecute(3, 5).asset:16-17`). `Scenario_Tutorial.md` 21번은 "키 4 → 6"으로 적었지만 Plan §3-10 · D1은 한 노드. 의도된 변경인지 확인 필요(BUG-3) |
| Step 3 표적 = 오노 자세를 굳힌 메시 + `SliceSet target` + 앵커 | 범위 밖(보류) | 드릴 스텝의 `targetDirectorSlot` · `targetAnchorSlot` · `enemyDirectorSlot`이 비어 있다. Plan 구현 메모의 "오노 참수 절단(최종 모델 뒤)"로 문서화됨 |
| Step 3 `UnlockStep` 제거(`Seq_Tutorial`) | 완료 | `Seq_Tutorial.asset`에 `UnlockStep` 0건. `Seq_ET_Exit.asset`으로 이동(1건) |
| Step 4 `Explore_Tutorial` 씬 · `ExploreSceneBootstrap` · `CombatRig` 가산 · 골목 · 술집 · 사무실 세트 | 완료 | 씬 존재, 빌드 설정 포함(`ProjectSettings/EditorBuildSettings.asset:21`), `hideRigStage` 동작(스크린샷에 도장 세트 없음), `ExploreWalkArea`가 x ±1.6 · 골목 z ≤ 31.2 · 술집 z 0.4~2.0으로 제한(A/D/W/S 주입으로 확인) |
| Step 5 `SequenceZoneTrigger.requireInteract` + 머리 위 E 프롬프트 | 완료 | `SequenceZoneTrigger.cs`(diff), 6개 트리거 모두 `requireInteract=True`, 프롬프트 표시 · E 재생 확인. **단 겹치는 자리는 BUG-1** |
| Step 6 이동 · 대시 키캡(처음 한 번만, 플래그) | **불일치(경미)** | 키캡 동작은 맞다. 그러나 `Trigger_Intro`의 `onceFlag`가 비어 있어 "처음 한 번만(플래그)"이 아니다(씬 재진입마다 재생). `WaitInputStep.InputKind.Sprint`는 끝에 붙어 서수 규칙을 지켰다 |
| Step 7 T5 오가타 대화 14줄 · 선택 3개 · 마무리 · 간판 · 대사 3줄 | 완료(문구 1건 불일치) | 14줄 문구 · 순서 일치. 선택 3개 · 마무리 동작. 「이건 뭐예요?」가 「이건 뭐야?」로 바뀜(BUG-2) |
| Step 8 T6 사무실 세트 + 거절 시퀀스 → `Explore_Stage1` | 완료(간략화 문서화) | `Seq_ET_Exit` 스텝 28~38: 팩스 도착 → 인서트(`受信 11.12.28 05:12`, 緒方宗一, 場所 酒場「拍子」) → 키라 샷 → `UnlockStep` → `Explore_Stage1`. 라이터 태우기 없음은 문서화됨 |
| Step 9 QA | 이 문서 | |
| 문서화된 간략화 4건 | 문서화 확인 | 참수 없음: Plan 구현 메모 + `Scenario_Tutorial.md` 21번 / 앉지 않고 기댐: Plan 구현 메모 + `Scenario_ExploreTutorial.md` 간략화 / 라이터 없음 · 시계 바늘: 같은 두 문서 |
| 범위 밖 변경 | 없음(확인한 범위) | `PlayerExploreMover.cs` · `Player_KiraGirl.prefab` · `Enemy_HannyaYakuza.prefab` · Slice Corpse 프리팹 수정이 작업 트리에 있으나 이번 Plan 범위 밖이면 별도 확인 필요(이번에 diff를 읽지 않았다 — 미확인) |

## 테스트 케이스

환경 표기: A = 오토플레이 켬, M = 오토 끄고 실제 키 주입.

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | `Tutorial`, A | 끝까지 재생, 로거로 스텝 · 카메라 기록 | 마지막 경호원 뒤 구걸 → 처형 → `Explore_Tutorial`로 로드 (Plan T3) | Pass. 스텝 41 `Cam_Plea_Wide` 2.5s → 42 대사 → 48 드릴 → 51 페이드 → 53 로드 (3회 재현) |
| TC-02 | 정상 | 〃 | 대사 9줄의 화자 · 문구 · 순서 대조 | Plan 3-1~3-9와 일치 | Pass. 오노 1·3·5·6·8, 키라 2·4·7·9, 문구 전부 일치 |
| TC-03 | 정상 | 〃 | 줄마다 라이브 카메라 기록(`LineStarted` 직후 프레임) | 오노 줄 `Cam_Plea_KiraOTS`, 키라 줄 `Cam_Plea_OnoOTS`, 오노 「……!」(`Fear`) `Cam_Plea_OnoClose` (Plan T3 연출) | Pass. 모든 줄이 같은 프레임에 전환, 줄 사이에 창이 닫히지 않고 마지막 `LineStarted(null)`이 한 번만 옴. 예: t=88.87 「……!」 `expression=Fear` → `OnoClose`, t=90.20 → `OnoOTS` |
| TC-03a | 정상 | 〃 | 수치 확인: `Ono_Plea` 애니메이터 · 손 위치 | `Ono_SittingPlea` 재생, `PleaHandIK` 활성, 손이 키라 쪽으로 | Pass(수치만). 클립 `Ono_SittingPlea`, `PleaHandIK` enabled, Hips y=0.23, 두 손 z가 엉덩이보다 0.5m 키라 쪽. 눈으로 본 확인은 오노가 어두운 실루엣이라 불충분 |
| TC-04 | 정상 | 〃 | 처형 시작 시점의 오브젝트 상태 | 대역 꺼짐 · 진짜 플레이어가 그 자리 · `OnoPlea` 켜짐 · `EnemyDirector` 꺼짐 | Pass. `Kira_PleaDouble` active=False, 플레이어 (0.80, 0, 5.10), `Ono_Plea` active (0.80, 0, 7.40) |
| TC-05 | 정상 | `Tutorial`, 드릴 구간만 M | 숫자키 4 → 6을 `ExpectedTime`에 맞춰 실제 키로 입력 | 정타 2 · `AllCorrect` · 마무리 실루엣 · 페이드 · 씬 로드 | Pass. t=93.523 키4(예상 93.525) `KEYSLASH Matched`, t=94.093 키6(예상 94.096) `Matched`, t=94.11 `COMPLETE allCorrect=True`, `FinaleSilhouetteDirector.IsBusy=True` + `timeScale 0.10`(t=94.25~94.62) 후 t=95.05 로드 |
| TC-06 | 실패 | 〃, M, 무입력 | 드릴에서 아무 키도 안 누른다(F3와 같음) | 패턴 만료 → 재시도, 씬이 안 넘어감 (CLAUDE.md §2, Plan 3-10) | Pass. `COMPLETE allCorrect=False` 약 3.8~4.8s 간격으로 3회 연속(t=95.83 · 100.66 · 105.51), 각 1s 뒤 재투입. 진행 안 함 |
| TC-07 | 실패 | 〃 | 변칙타(다른 키) 입력 경로 | 드릴이 `AllCorrect=false`로 재시도 | **미실행** (`mode=off` 코드는 있었으나 이번 세션에서 돌리지 않았다) |
| TC-08 | 정상 | `Explore_Tutorial`, A 끔(`Run_Intro`만) | 시작 → 키캡 → W 유지 → Shift+W | Hint_Move 표시 → 이동하면 사라지고 Hint_Dash 표시 → Shift+W면 사라짐 | Pass. W만 눌러도 Hint_Dash가 남고 Shift+W에서 사라짐. 오토 켠 상태는 0.04s 만에 지나간다(오토 한정) |
| TC-09 | 정상 | 〃 | W 유지로 골목 끝까지, 이어서 A / D | `ExploreWalkArea`가 막는다 | Pass. z 31.2에서 정지, x −1.58 / +1.60에서 정지 |
| TC-10 | 정상 | 〃 | `Trigger_Door` 안에서 E | 안에 있는 동안만 프롬프트, E에 페이드 → 술집 입구(40, 0, 0.6) | Pass. z=29.6 진입에서 `Prompt_Door` ON, E 후 0.4s 만에 (40, 0, 0.6) |
| TC-11 | 경계 | 〃 | 대화 전 `Trigger_Exit` 위에서 E | 아직 꺼져 있어 무반응 | Pass (`Trigger_Exit active=False`, E 무반응) |
| TC-12 | 정상 | 〃 | `Trigger_Ogata`에서 E, 14줄 끝까지 | 문구 · 화자 · 샷 교대(오가타 줄 = 키라 어깨 너머 `Cam_Bar_OverKira`, 키라 줄 = `Cam_Bar_OverOgata`), 끝나면 나가기 트리거 켬 · 오가타 트리거 꺼짐 | Pass. 14줄 일치, 샷 교대 정확, 끝에 `Trigger_Exit` 활성 · `Trigger_Ogata` 비활성(재대화 불가) |
| TC-13 | 정상 | 〃 | `Trigger_Records` 단독 E | 키라 1줄 + 오가타 1줄 후 트리거 비활성 | Pass |
| TC-14 | 경계 | 〃 | `Trigger_TV`, `Trigger_Rack` 각각 E | 각각 한 시퀀스만 재생 | **Fail → BUG-1** (둘이 동시에 시작) |
| TC-15 | 정상 | 〃, 대화 뒤 | `Trigger_Exit`에서 E | 카세트 대사 → 「내일도 들러라.」 → 외경 간판 営業中→準備中 → 새벽 사무실 팩스 → 인서트 → 키라 → 로드 | Pass. 스크린샷으로 `準備中` · 팩스(`受信 11.12.28 05:12`, 緒方宗一) 확인. `Explore_Stage1` 로드, 콘솔 에러 없음 |
| TC-16 | 정상 | 〃 | 위 TC-15 대사 문구 | Plan 5-16 「이건 뭐예요? 라벨도 없네요.」 | **Fail(경미) → BUG-2** 「이건 뭐야? 라벨도 없네.」 |
| TC-17 | 회귀 | `Tutorial` 전체, A | 콘솔 warn/error 수집 | 신규 에러 없음 | Pass. 이번 작업이 낸 경고 · 에러 없음(보이는 경고는 `Explore_Stage1` 쪽 기존 패턴 경고). 단 내 로거가 씬 전환 뒤 파괴된 러너를 읽어 낸 MissingReference는 QA 도구 탓이라 제외 |
| TC-18 | 정상 | `Explore_Tutorial`에서 `tutorial_done` 기록 | 오토 끄고 `UnlockStep` 기록 확인 | 플래그 서기 | **미실행** (오토플레이 켠 상태에서는 기록 안 됨이 정상. 오토 끈 전체 런을 안 돌렸다) |
| TC-19 | 정상 | 오디오 | 헌 테이프 정지, 동네 소리, 노렌 소리, 술집 무음 | Plan T4 · 시나리오 | **미실행** (오디오 확인 수단 없음) |
| TC-20 | 정상 | 키캡 HUD | 대사 창이 뜨는 동안 키캡 숨김(Plan T3) | 숨겨짐 | **미실행** (오버레이 UI가 스크린샷에 안 잡힌다) |

## 버그

### BUG-1: 술집에서 TV와 선반 자리가 겹쳐 E 한 번에 시퀀스 둘이 동시에 재생되고 플레이어가 영구 정지된다
- 심각도: **Critical**(진행 불가 — 이동 입력이 영구히 막혀 `Trigger_Exit`에 갈 수 없다)
- 재현율: 3/3회(세션 2회 + 재확인 1회)
- 환경: `Explore_Tutorial`, 오토플레이 켬(대화 자동 진행), 키 입력은 실제 E 이벤트, 직렬화 값 변경 없음, 리컴파일 없음
- 재현 스텝:
  1. `Explore_Tutorial`을 열고 플레이한다.
  2. 플레이어를 (37.8, 0, 1.6)(또는 (37.4, 0, 0.9))에 놓는다(걸어서 TV 앞 · 선반 앞으로 가도 같다). `Prompt_TV`와 `Prompt_Rack`이 **동시에** 켜진다.
  3. E를 한 번 누른다.
  4. 15초 기다린다.
- 기대 결과: 가까운 물건 하나의 대사만 재생되고 끝나면 풀린다 (`Scenario_ExploreTutorial.md` 흐름 4 "Trigger_TV · Records · Rack, 한 번") — 선택 상호작용 셋은 각각 독립.
- 실제 결과: `Run_TV#0`와 `Run_Rack#0`이 같은 프레임에 시작해 대사 창이 둘 겹친다(`LineStarted` 두 번: 「2000년까지 닷새 남았대요.」 · 「여기 걸려 있던 칼…」). 오가타 한 줄(「치울 거다…」)과 `LineStarted(null)` 이후 `Run_Rack`만 끝나고 **`Run_TV`는 스텝 0(`DialogStep`)에서 영원히 `IsPlaying=True`**. 카메라는 `Cam_ShoulderBack`에 남고 W를 2초 눌러도 플레이어 위치가 안 변한다(37.80, 1.60 유지). 이후 진행 불가.
- 증거: `Temp/qa/log2.txt`(t=213.09 `Run_TV#0 Run_Rack#0`, t=216.81 `Run_TV#0`만 잔존), 스크린샷 `Temp/qa/a5.png`(카메라가 술집 밖 벽 옆을 비춘다). 위치 (37.4, 0, 0.9)에서도 두 프롬프트가 같이 켜짐(t=71.03).
- 추정 원인(추측): 두 `SequenceZoneTrigger` 박스가 겹치고, 각자 `InputHandler.OnInteractPressed`를 독립 구독해 한 입력에 둘 다 `runner.Play()`를 부른다. `Available`은 자기 러너만 본다. 둘 다 `Overlay`로 `DialogUI` 단일 인스턴스를 공유해 한쪽이 다른 쪽을 덮어쓴다. 측정: 보고된 바운드가 TV 박스 x 37.2~38.4 · z 1.1~2.1인데 (37.4, 0.9)에서도 TV 프롬프트가 켜졌고(플레이어 콜라이더 크기 탓일 수 있음), `Trigger_Rack`의 콜라이더 바운드는 점으로 나왔다(콜라이더 종류 · 크기 확인 필요). 근본 해결은 겹침 제거와 함께 "가장 가까운 하나만" 또는 플레이 중 다른 상호작용 시퀀스 거부 중 하나가 필요해 보인다(구현 담당 판단).

### BUG-2: 키라가 오가타에게 반말한다 — 「이건 뭐야? 라벨도 없네.」
- 심각도: Minor(대사 규칙 위반)
- 재현율: 3/3회
- 환경: `Explore_Tutorial`, `Seq_ET_Exit`, 대화 뒤 `Trigger_Exit`에서 E
- 재현 스텝: 1. 오가타와 14줄 대화를 끝낸다. 2. `Trigger_Exit`에서 E. 3. 카세트 장면의 키라 줄을 본다.
- 기대 결과: Plan 5-16 「이건 뭐예요? 라벨도 없네요.」 — 키라는 오가타에게 친근한 존댓말(해요체)(Plan §2 인물 표). 같은 씬의 다른 키라 줄(「…대요.」 · 「…거잖아요.」)은 해요체다.
- 실제 결과: 「이건 뭐야? 라벨도 없네.」(`LineStarted` t=90.40). `Scenario_ExploreTutorial.md`의 흐름 5도 반말로 적혀 있어 문서가 Plan 대신 구현을 따라 갔다.
- 증거: `Temp/qa/log2.txt` t=90.40, `Seq_ET_Exit.asset` 스텝 28~31 인근 `DialogStep`
- 추정 원인: 없음(문구 입력 누락으로 보임 — 추측)

### BUG-3(의견 / 확인 필요): 처형 드릴이 두 노드(키 4 → 6)다
- 심각도: Minor(Plan과 불일치, 의도라면 Plan 갱신)
- 재현율: 3/3회
- 환경: `Tutorial`, 드릴 구간
- 기대 결과(근거): Plan §3-10 "드릴 1노드" · D1(가) "키 4 또는 6 하나", "링이 하나만 천천히 다가온다".
- 실제 결과: 링 2개(4 → 6), 노드 간격 약 0.57s, 첫 노드에서 `timeScale 0.25` 슬로우(TutorialDirector)가 걸린다. 완료까지 약 2s. `Scenario_Tutorial.md` 21번은 "키 4 → 6"이다.
- 증거: `PatternExecute(3, 5).asset`, `Temp/qa/log3.txt` t=93.523 · 94.093
- 추정 원인: 확인 안 함. 사용자 결정이었다면 Plan만 갱신하면 된다.

### 관찰(의견, 근거 없음 → 의견으로 분류)
- 오노 임시 모델이 주차장 조명에서 거의 검은 실루엣이고 `Cam_Plea_Wide` · 드릴 샷에서 포즈가 안 읽힌다(스크린샷 `p0.png` · `e1.png`). 최종 모델 때 다시 볼 것.
- 술집 벽시계가 오가타 머리 바로 뒤에 걸려 후광처럼 겹쳐 보인다(`b2.png`). Trivial.
- 이동 입력을 걸어 둔 채 걷기 영역 끝에 막히면 달리기 자세로 제자리에서 걷는다(`a2.png`). 의견.
- 처형 마무리 실루엣에서 오노는 보이지 않는다(키라만). 참수 보류와 함께 문서화된 범위.

## 문서 불일치 요약

| 위치 | 내용 |
|---|---|
| `docs/TutorialScenario/Scenario_Tutorial.md:49-57` | 22~30번이 옛 술집 · Tutorial 안 사무실 흐름 그대로(Plan Step 2는 `[x]`) |
| `docs/StoryRevenge/Story_Revenge.md:44, 93-101` | §0 튜토리얼 줄거리가 v2 이전(Plan Step 1 미완 `[ ]`) |
| `docs/TutorialScenario/Scenario_ExploreTutorial.md` 흐름 5 | 키라 반말(BUG-2) |

## 확인하지 못한 것

- 오토플레이를 끄고 처음부터 끝까지 한 번에 사람 손으로 플레이한 런은 없다 — `tutorial_done` 플래그 기록(TC-18), 오디오(TC-19), 대사 중 키캡 숨김(TC-20), 변칙타 입력(TC-07).
- `PlayerExploreMover` · `Player_KiraGirl.prefab` · `Enemy_HannyaYakuza.prefab` · Slice Corpse 프리팹 변경분이 이번 Plan 범위인지(diff를 읽지 않았다).
- 오노 손 IK의 모양을 눈으로 확인하지 못했다(수치만).

---

## 수정 결과 (2026-12-01, 메인)

| 버그 | 조치 | 재검증 |
|---|---|---|
| BUG-1 TV · 칼걸이 트리거 겹침 | 트리거 자리를 떼었다(`Trigger_TV` x 37.8~38.8 · `Trigger_Rack` x 36.95~37.45) + `SequenceZoneTrigger`가 E 한 번에 시퀀스 하나만 연다(같은 프레임 두 번째 재생 무시) | 통과 — TV 자리 E → `Run_TV`만 재생 · 끝나면 Explore 복귀, 칼걸이 자리 E → `Run_Rack`만 재생 · 복귀 |
| BUG-2 「이건 뭐야?」 반말 | `Seq_ET_Exit` · `Scenario_ExploreTutorial.md`를 「이건 뭐예요? 라벨도 없네요.」로 | 에셋 확인 |
| BUG-3 처형 2노드 | 의도한 변경 — 한 노드 패턴은 패턴 검사가 막는다. Plan 구현 메모에 적었다 | — |
| 문서 불일치 | `Scenario_Tutorial.md` 22번을 `Explore_Tutorial` 로드로 정리(옛 23~30번은 탐색 씬 표로) · `Story_Revenge.md` §4-0 갱신 · Plan Step 1 완료 | — |
| 인트로 키캡 1회 | `Trigger_Intro.onceFlag` = `et_intro_hints` + `Seq_ET_Intro` 끝에 `UnlockStep` | — |
