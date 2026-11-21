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
  - 타입이 `TimelineAsset`이 아니라 **`PlayableAsset`**이다(Timeline 패키지 의존이 안 생긴다). `extrapolationMode`는 재생 시작 시 코드가 `None`으로 못박는다 — 다른 값이면 **스텝이 영원히 안 끝난다.**
  - ⚠ Timeline Signal이 필요하면 `runner.SetFlag(...)`를 부르는 **단방향**으로만 붙인다(`WaitFlagStep`이 받는다).
- **`WaitFlagStep`이 "스텝이 콜백을 직접 못 받는 조건"의 답이다** — 트리거 볼륨 진입, 버튼 누르기. 씬 쪽이 `SequenceRunner.SetFlag(name)`을 부르면 통과한다(폴링).
- **씬 뷰 핸들** — 러너를 선택하면 모든 `MoveToStep` 목적지에 `Handles.PositionHandle`이 뜨고 목적지들을 잇는 경로 폴리라인이 그려진다.
- **대사 창은 `DialogUI` 하나이고 정적 `Instance`로 찾는다.** `Singleton<T>`는 없을 때 **빈 게임오브젝트를 만들어 내서** 안 쓴다 — `null`이면 `DialogStep`이 에러를 찍고 그 스텝만 건너뛴다. ⚠ 정렬 순서는 **`Canvas` 컴포넌트가 소유한다**. ⚠ 참조가 비면 `Awake`가 에러를 찍고 멈춘다 — 이름으로 자동 배선하지 않는다(인스펙터 배선을 덮어쓴다).
  - **⚠ UI 레지스트리(`UIManager`/`SubUIManager`)를 다시 만들지 않는다** — 실제 클라이언트가 여럿 모일 때까지. 특히 **`ScoreHudView`는 넣으면 안 된다** — `SetActive(false)`로 감추면 `OnDisable`이 구독을 풀어 점수 변화를 놓친다(§14). 새 화면(결과·일시정지·수집)도 같은 정적 접근자 4줄을 쓴다.
- **씬에 배선된 시퀀스는 `Tutorial` 씬의 `Seq_Tutorial` 하나다**(§9-1). `SequenceRunner.Play()`를 부르는 것은 `SequenceZoneTrigger`(§9)이고 — **`EncounterDirector`가 아니다**(그쪽은 전투 진입만 맡는다) — 그 시퀀스의 마지막 `UnlockStep`이 다음 무대를 연다.
- 사용법: `docs/!Guides/Guide_SequenceSystem.md` / 상세: `docs/GameFramework/`
