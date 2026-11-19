# QA_ExploreCombat

- 대상: `docs/ExploreCombat/Plan_ExploreCombat.md` (Step 1~11 구현분 + 진행 중 바뀐 "개시 키 = 첫 노드" 경로)
- 날짜: 2026-11-19 · Unity 6000.3.11f1 · Unity CLI(eval_file)로 에디터 직접 구동
- 씬: `Explore_Stage1` + 가산 `CombatRig` (판정 창 0.05 / 0.10 — 리그 `PatternHandler` 직렬화 값, `BattleScene`과 같다). 회귀 확인만 `BattleScene`.
- 채보: 없음(탐색 교전은 채보를 안 쓴다). 프로필 `ExploreEnemy_Stage1Grunt` — 공격 `Pattern(1,4,7)`·`Pattern(6,7,3,4)`·`Pattern(0,4,8)`(노트 10, HP 20), 적 공격 `PatternBlock(1,4)`·`PatternBlock(3,4,5)`. BGM `ExploreBGM` 120 BPM, offset 0, 클립 120초 루프.
- 입력 방법: 개시 키는 `ExploreCombatDirector.HandleExploreKey`를 리플렉션으로 호출(실 키보드 미사용). 성공 경로는 오토플레이(`debugAutoPerfect`), 실패 경로는 오토플레이를 끄고 무입력(= Miss). F2/F4 강제 입력은 쓰지 못했다(아래 미실행 참고).
- 계측: 플레이 중 eval로 `Canvas.willRenderCanvases`에 로거를 달아 이벤트·모드·적 상태·플레이어 위치 변화를 `[QA t fN]`로 콘솔에 남겼다(파일 수정 없음, 플레이 종료로 사라짐).
- 리컴파일: 테스트 도중 1회(호출자가 개시 키 경로를 고쳐 도메인 리로드). 그 뒤 플레이 모드를 새로 들어가 개시 키 케이스를 다시 했다. 리로드 이전 결과와 이후 결과를 표에 구분해 적었다.
- 씬·에셋 무수정. 캡처가 `Assets/Temp/`에 저장돼 생긴 폴더는 지웠다. 끝난 뒤 `Explore_Stage1`만 열린 상태로 되돌렸고 저장하지 않았다.

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 CombatRig 복사 · BattleScene 무변경 | 완료 | `git status`에 `BattleScene.unity` 없음. 플레이 시 EventSystem/AudioListener/Camera/InputHandler/PlayerHealth 각 1개, Score/Combo 0개 |
| 1 리그 `ChartPlayer.playOnStart=false` | 완료 | 탐색 플레이 중 ChartPlayer 오디오 정지 확인 |
| 2 탐색 씬이 리그 가산 로드 · 프리웜 | 완료 | `ExploreSceneBootstrap.cs` LoadCombatRig/BindRig, `EnemyDirector.Explore.cs` BeginExploreMode → Prewarm |
| 2 `MusicPlayer.Current` | 완료 | `MusicPlayer.cs` OnEnable/OnDisable |
| 3 `beatOffset` · `NextBeatTime` · 폴백 · OnValidate 경고 | 완료(경고식 불일치) | `MusicPlayer.cs` — 경고식이 `(clip.length − beatOffset)`을 박으로 나눈다. 루프 연속성 조건은 `clip.length`가 박의 정수배다(BUG-5) |
| 3 EditMode 테스트(루프 경계 포함) | 일부 | `ExploreBoutSequencerTests.NextBeatSnapsForwardOnGrid` — 루프 경계 케이스는 없다 |
| 4 `ExploreEnemyProfile` · `ExploreEnemy` · 입양 | 완료 | `Explore/ExploreEnemyProfile.cs`, `Explore/ExploreEnemy.cs` |
| 4 프로필 `OnValidate`(역할·연타·빈 목록) | 완료(구멍) | 다수 교전 패턴(`engageOffsets` ≥ 2)을 막지 않는다 — BUG-2의 저작 측 원인 |
| 5 적 선공 · 개시 링 · 숫자키 · 교전 중 대기열 | 완료 | `ExploreCombatDirector.cs` NotifySpotted/OfferPlayerStrike/HandleExploreKey, `InputHandler.cs` Update |
| 5 개시 입력은 베기 없음(Plan 본문) | 불일치(의도적 변경) | 호출자 지시로 "개시 키 = 첫 공격 패턴 첫 노드, 베기 즉시"로 바뀜(`StartBout` → `InjectKey`). Plan 본문 갱신 필요 |
| 5 교전 중 기습(대기열 적 = 기습 후보) | 구현됨 · 플레이 미확인 | `AddExploreWaiting` → ring. 실측 대기 4.7초 동안 기습 미발동(TC-14) |
| 6 SetArena · EngageExplore · AddExploreWaiting · ReleaseEnemy 비활성 · TakeNearestTarget 가드 | 완료 | `EnemyDirector.Explore.cs`, `EnemyDirector.cs:1476,1680,3210` |
| 6 "대기 적은 상대로 배정하지 않는다" | 불일치 | 다수 교전 패턴의 보충(`AssignEngageFormation` → `TakeNearestTarget`)이 대기열 적을 끌어간다 — BUG-2 |
| 7 Sequencer · 박 스케줄 · Perfect 판정 · cue · 다음 프레임 투입 | 완료 | 플레이 로그(TC-05~09) |
| 8 개시 · SnapRigYaw · 연달아 교전 · 종료 | 완료(복귀 yaw 이어받기 없음) | 복귀 yaw는 CLAUDE.md §18이 `ponytail:`로 미룬다고 적음 — Plan 본문과 다르다 |
| 9 체크포인트 · 사망 · 재생성 · GameSession 기록 | 완료 | TC-15~19 |
| 10 Score/Combo 제거 · `PlayerHealthBarView` · `OnHealthChanged` | 완료 | TC-20, TC-21 |
| 11 시험 배치 · CLAUDE.md §18 · 가이드 | 완료 | `Explore_Stage1` 배치 확인, CLAUDE.md:1007~ |
| 12 QA | 이 문서 | |
| 13 스프라이트 | 미착수(예정대로) | |
| 범위 밖 변경 | 확인 필요 | 같은 작업 트리에 `EffectManager.cs`(판정음 제거), `KeySlashTest.unity`, `KeySlashTestBench.cs` 변경이 있다. 이 기능과의 관계를 확인하지 못했다. `CameraDirector.cs`의 새 `<summary>`가 `AimRig` 문서 주석 사이에 끼어 `SnapRigYaw`에 summary가 둘 붙고 `AimRig`은 잃었다(Trivial) |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | Edit 모드 | `Enemy.Tests` EditMode 비동기 실행 | 전부 통과 | Pass (46/46, Explore 6개 포함) |
| TC-02 | 정상 | `Explore_Stage1` 플레이 | 리그 로드 후 오브젝트 수 확인 | EventSystem·AudioListener·Camera·InputHandler 각 1 | Pass. 단 리그 로드 전 몇 프레임 "no audio listeners" 로그(BUG-7) |
| TC-03 | 정상 | 플레이어를 Guard 뒤 2.8m(7.2,0,6) | 개시 링 표시 확인 | 링 1개, 라벨 = 첫 공격 패턴 첫 키(2) | Pass (스크린샷으로 링 "2" 확인) |
| TC-04 | 실패 | TC-03 | 다른 키(인덱스 0) 입력 | 교전 안 열림 | Pass |
| TC-05 | 정상 | TC-03, 리로드 **이전** 코드 | 맞는 키 입력, 오토플레이 | 첫 패턴 = `Pattern(1,4,7)`, 리드 ≥ 1초, 박 위 | Pass (t=556.718 투입, 첫 노드 557.821) |
| TC-06 | 정상 | 리로드 **이후** 코드, TC-03 | 맞는 키 입력 | 그 입력이 첫 노드 Perfect, 베기 즉시, 다시 누를 필요 없음, 2번 노드는 0.5초 이상 뒤 박 | Pass (KeySlash·Node Perfect 같은 프레임 f7796, 2번 노드 +0.975초) |
| TC-07 | 정상/경계 | TC-06 | 오토플레이로 끝까지 | 전부 정타면 HP 정확히 0 → 원콤(§1-1) | **Fail** — 첫 노드 피해 누락, 잔여 패턴 1개 추가(BUG-1) |
| TC-08 | 경계 | TC-06, 사거리 끝(2.8m) | 개시 순간 플레이어 위치를 프레임마다 기록 | 눈에 띄는 순간이동 없음 | **Fail** — 한 프레임에 4.21m, 적 몸을 관통해 반대편으로(BUG-3) |
| TC-09 | 정상 | 공격 패턴 전부 Perfect | 패턴 전환 관찰 | 적 공격 없이 다음 공격 패턴(R8) | Pass |
| TC-10 | 실패 | Guard 앞(14,0,6), 오토플레이 끔 | 무입력 | 적 선공 → 적 공격(0) → 공격(0) → 적 공격(1) → 공격(1) → 적 공격(0) … (R6, R8 순환) | Pass |
| TC-11 | 실패 | TC-10 | HP와 HUD 관찰 | 막기 실패마다 HP −1, Scrollbar size = HP/5 | Pass (4/5 → 0.80, 2/5 → 0.40). 공격 패턴 `Pattern(0,4,8)` 실패에서도 1 감소 — 상호 공격 슬롯 여부 미확인(관찰만) |
| TC-12 | 정상 | 공격 3개 소진 + HP 남음 | 잔여 패턴 발생 | `ResidualSplit` 크기의 공격 패턴 투입(R9) | Pass (TC-07 경로에서 남은 1노트 → 3노드 패턴 투입, 정확한 노드 수 템플릿이 없어 `attacks[0]` 폴백) |
| TC-13 | 정상 | Guard 교전 중 Patrol을 시야에 넣음 | 대기열 → Guard 처치 → 탐색 복귀 없이 Patrol 적 선공 | 연달아 교전, Patrol이 제 몸으로 싸우고 갈라짐 | **Fail** — Guard 처치 순간 Patrol도 함께 처치·소멸, 이어진 교전은 보이지 않는 적과 10초(BUG-2) |
| TC-14 | 정상 | TC-13 대기 중 | 기습 발동 관찰 | 대기열 적이 기습 후보 | 미확인(대기 4.7초 동안 미발동, 쿨다운 3초. 반복 측정 못함) |
| TC-15 | 정상 | 아무 체크포인트도 미도달 | Checkpoint_0 첫 도달 | 회복, 적 유지, last=0 | Pass (처치된 Guard 그대로, reached={0}) |
| TC-16 | 정상 | TC-15 | Checkpoint_0 재방문 | 회복 + 적 전부 재생성 + 처치 기록 비움 | Pass |
| TC-17 | 정상 | last=0 | Checkpoint_1 첫 도달 | last=1, 적 유지 | Pass |
| TC-18 | 경계 | last=1 | Checkpoint_0으로 되돌아감 | 재생성, last는 1 유지 | Pass |
| TC-19 | 실패 | last=0, 교전 중 | 막기 실패로 HP 0 | Overlay → 페이드 → Checkpoint_0 자리, HP 5, 적 전부 재생성, Explore | Pass (t=211.294 DEPLETED → 211.707 (0,0,20), Guard Idle 원위치). 체크포인트 없이 죽은 경우(리로드 전 1회)는 PlayerStart (0,0,14)로 복귀 확인 |
| TC-20 | 정상 | 탐색 플레이 | Score/Combo 존재 여부 | 없음(R11) | Pass |
| TC-21 | 정상 | 회복 | Checkpoint 도달 | Scrollbar 1.00 | Pass |
| TC-22 | 정상 | 교전 중 | BGM 연속 재생 | 끊기지 않음(R2) | Pass (isPlaying 유지, 루프 on) |
| TC-23 | 정상 | 교전 중 | 각 패턴 첫 노드가 투입 순간 BGM 박 위인가 | 오차 ≈ 0 | Pass (투입 프레임 기준 0.0ms, 오디오 위치 분해능 21.3ms). 개시 키 노드 0은 "지금"이라 박 밖(25ms, 의도) |
| TC-24 | 경계 | 메인 스레드 정지(>0.333초 프레임) | 정지 전후 `Time.time − 오디오 위치` | 패턴마다 다시 맞춘다 | Pass(설계대로) — 정지 1회에 최대 1.8초 어긋났고 다음 패턴은 다시 박 위. 정지가 패턴 도중이면 그 패턴의 남은 노드는 박 밖(의견 O-2) |
| TC-25 | 회귀 | `BattleScene` | 파일 diff + 오토플레이 60초 | 무변경, 채보·점수·콤보 정상, 탐색 경로 꺼짐 | Pass (score 236092, combo 60, ExploreMode=false) |
| TC-26 | 회귀(§10) | 플레이 중 리컴파일 | 리로드 뒤 상태 | 탐색 교전이 계속 동작 | **Fail** — `ExploreCombatDirector.Instance`가 null로 남아 탐색 교전 전체가 멈춘다(BUG-4) |
| TC-27 | 실패 | — | F2(Good)/F4(변칙타) 강제로 "Perfect 아님" 분기 | 적 공격 삽입 | 미실행 — 무입력(Miss)으로만 분기를 만들었다. Good 한 노드만 섞인 경우는 확인 못함 |

## 버그

### BUG-1: 플레이어 선공(개시 키) 교전에서 첫 노드 피해가 체력에서 빠지지 않는다 — 전부 정타여도 잔여 패턴이 붙는다
- 심각도: Major (§1-1 "편성대로 치면 정확히 0 → 원콤", R7 위반)
- 재현율: 2/2 (리로드 이후 코드)
- 환경: `Explore_Stage1`+`CombatRig`, 오토플레이 켬, `ExploreEnemy_Guard`
- 재현 스텝: 1. 플레이 진입 2. 플레이어를 (7.2,0,6)(Guard 등 뒤 2.8m)에 둔다 3. 개시 링의 키(2)를 누른다 4. 오토플레이로 끝까지 둔다
- 기대 결과: 노트 10개 전부 정타 → HP 20 → 0, `Pattern(0,4,8)` 끝에 처치(§1-1, §11-12, R7)
- 실제 결과: 첫 패턴 뒤 owed=16(기대 14), 셋째 패턴 뒤 owed=2, 잔여 `Pattern(1,4,7)`이 하나 더 나와야 처치. 적 선공 교전(같은 노트 수)에서는 14 → 6 → 0으로 정상
- 증거: `[QA 136.725 f7796] Queued Pattern(1, 4, 7) nodes: 136.725 …` → `Complete Pattern(1, 4, 7) … owed=16` → `Complete Pattern(0, 4, 8) … owed=2` → `Queued Pattern(0, 4, 8)`(잔여)
- 추정 원인(코드로 확인): 체력은 배정 **다음 프레임**에 잡힌다(`EnemyDirector.TickHealthSet`, `pendingHealthSet`). `StartBout`이 같은 프레임에 `SetPattern` 직후 `InjectKey`를 부르므로 그 판정의 `SpendHealth`가 `!healthTracked`로 버려진다(`EnemyDirector.cs:2450`)

### BUG-2: 다수 교전 패턴이 대기열 적을 끌어가 함께 처치한다 — 다음 교전은 보이지 않는 적과 싸운다
- 심각도: Major (Step 6 "대기 적은 상대로 배정하지 않는다", Step 8 연달아 교전 위반)
- 재현율: 1/1
- 환경: `Explore_Stage1`, 오토플레이 켬
- 재현 스텝: 1. 플레이어를 (14,0,6)에 둬 Guard 적 선공 교전을 연다 2. 교전 중 Patrol의 몸을 플레이어 6m 앞에 두고 플레이어를 보게 돌린다(→ `Queued`) 3. Guard의 마지막 공격 패턴 `Pattern(0,4,8)`까지 진행
- 기대 결과: Guard만 처치, Patrol은 대기 자리에서 기다리다 다음 교전에서 제 몸으로 싸운다(Step 5·8)
- 실제 결과: 같은 프레임에 `EnemyKilled` 2회·`EnemyBurst` 2회, Patrol 몸이 비활성(`Engaged/False`). 이어진 Patrol 교전 10초 동안 적이 화면에 없고 패턴만 흐르다 `Defeated ExploreEnemy_Patrol`
- 증거: `[QA 307.398 f16954] EnemyKilled ×2`, `[QA 307.505] Enemy ExploreEnemy_Patrol Engaged/False`, `[QA 317.398] Defeated ExploreEnemy_Patrol`
- 추정 원인(확인): `Pattern(0,4,8).asset`의 `engageOffsets`가 2개(교전 인원 2). `AssignEngageFormation`(`EnemyDirector.cs:2176~`)이 모자란 인원을 `TakeNearestTarget`으로 채우는데, 대기열 적은 `AddExploreWaiting`으로 ring에 있어 뽑힌다. 대기열 적이 없을 땐 ring이 비어 증상이 안 난다. 프로필 `OnValidate`도 다수 교전 패턴을 막지 않는다. 부수: `HandleEnemyKilled`는 현재 상대만 보므로 Patrol의 처치는 기록되지 않았고 `ExploreEnemy` 상태가 `Engaged`로 남았다

### BUG-3: 개시 키 순간 플레이어가 한 프레임에 적을 관통해 순간이동한다
- 심각도: Major (호출자 요구 "사거리 3m에서 눈에 띄는 스냅 없음" 위반, §11-2 ArrivalSnap 부류)
- 재현율: 2/2 (4.21m / 1.05m — 두 번째 값은 eval 정지 프레임이 끼어 과소)
- 환경: 리로드 이후 코드, 플레이어 (7.2,0,6), Guard (10,0,6) +X를 봄, eval 정지 없는 프레임에서 개시 키 호출
- 재현 스텝: 1. 플레이어를 Guard 등 뒤 2.8m에 둔다 2. 개시 키를 누른다 3. 다음 프레임 플레이어 위치 확인
- 기대 결과: 플레이어가 결투 거리까지 이어지는 이동(또는 제자리)으로 보인다
- 실제 결과: f7796 → f7797(dt 0.020초)에 (7.20,0,6.00) → (11.22,0,7.25), 4.21m. 적(x=10) 반대편 = 적이 보던 앞쪽으로 넘어가 그 자리에 고정
- 증거: `[QA 136.745 f7797] PLAYER JUMP 4.21m dt=0.020 (7.20, 0.00, 6.00)->(11.22, 0.00, 7.25)`
- 추정 원인(추측): 첫 노드가 "지금"이라 결투 계획의 도착 마감(결정타 없는 키 베기 공격 = `firstNodeTime`, §6)이 이미 지나 이동 창이 0. 반대편으로 가는 것은 결투 축이 적의 정면 방향으로 잡히기 때문으로 보인다(확인 못함)

### BUG-4: 플레이 중 리컴파일 뒤 탐색 교전이 통째로 멈춘다
- 심각도: Minor (에디터 전용, §10 부류)
- 재현율: 1/1 (리컴파일 있음)
- 재현 스텝: 1. `Explore_Stage1` 플레이 2. 스크립트 리컴파일 3. 플레이 유지 상태에서 `ExploreCombatDirector.Instance` 확인
- 기대 결과: §10 — 리컴파일 후에도 기능이 자기 복구
- 실제 결과: `Instance` null(정적 프로퍼티는 직렬화되지 않고 `Awake`는 다시 안 돈다). `ExploreEnemy.Update`·체크포인트가 전부 조기 반환. `ExploreSceneDirector.Instance`·`MusicPlayer.Current`도 같은 부류
- 증거: 리로드 뒤 probe에 `InCombat=` 줄 없음(Instance null)

### BUG-5: `MusicPlayer.OnValidate`의 박 정수배 검사식이 오프셋을 뺀다
- 심각도: Trivial
- 근거: Plan Step 3 "곡 길이가 박의 정수배여야 한다". 루프마다 격자가 이어지는 조건은 `clip.length`가 박 길이의 정수배다. 코드는 `(clip.length − beatOffset) / beat`를 검사해 오프셋이 0이 아니면 잘못 경고하거나 놓친다(현재 오프셋 0이라 증상 없음)

### BUG-6: `CameraDirector.SnapRigYaw` 문서 주석 위치
- 심각도: Trivial — 새 `<summary>`가 `AimRig`의 기존 summary 아래에 끼어 `SnapRigYaw`에 summary 둘, `AimRig`은 0

### BUG-7: 탐색 씬 시작 직후 "There are no audio listeners in the scene" 로그
- 심각도: Trivial — 리그 가산 로드 완료 전 몇 프레임. 화면은 페이드로 덮여 있어 사용자 영향 없음

## 의견(근거 없는 기대 · 관찰)
- O-1: `CombatRig`의 `PatternHandler.debugInputEnabled`·`debugAutoPerfect`가 1로 저장돼 있다(`BattleScene`에서 복사). 에디터에서 탐색 씬을 그냥 플레이하면 교전이 저절로 다 맞는다 — 실패 경로를 손으로 보려는 사람이 헷갈린다.
- O-2: 박은 패턴마다 한 번만 읽는다(Plan `ponytail:`). 0.333초 넘는 프레임(로드·GC)이 패턴 도중에 끼면 그 패턴 남은 노드가 그만큼 박에서 밀린다(TC-24에서 최대 1.8초 차이 측정 — 계측용 eval 정지 때문이지만 원리는 같다).
- O-3: 잔여 패턴은 노드 수가 정확히 맞는 템플릿이 없으면 `attacks[0]`(3노드)로 폴백한다. 남은 1노트를 갚는 데 3노트가 나온다 — 체력은 0에서 멈추므로 오류는 아니다.
- O-4: 테스트 초반(리로드 전) 플레이어를 Guard 뒤에 두고 아무 입력 없이 기다리는 동안 교전이 저절로 시작된 일이 1회 있었다(그 사이 eval 없음, 이후 2회 재현 안 됨). 같은 시간대에 다른 쪽에서 에디터를 조작했을 가능성을 배제하지 못해 버그로 올리지 않았다.

## 확인하지 못한 것
- 교전 중 기습(TC-14) — 발동을 한 번도 못 봤다.
- Good/변칙타 하나만 섞인 "Perfect 아님" 분기(TC-27) — Miss로만 확인.
- 스테이지(`Encounter` → `BattleScene`) 왕복 후 처치·체크포인트 기록 복원(Step 9 GameSession 복원) — 씬 전환을 하지 않았다.
- 실 키보드 입력(`InputHandler.OnExploreKeyPressed` 폴링) — 리플렉션 호출로 대체.
- 탐색 → 전투 카메라 전환(`SnapRigYaw`)의 화면상 튐 여부 — 캡처로 보지 않았다.

## 재검증 (2026-11-19, 수정 반영 후)

- 환경: `Explore_Stage1` + `CombatRig`, 판정 창 0.05 / 0.10. 리그 `debugAutoPerfect`는 이제 0으로 저장돼 있고, 테스트할 때만 리플렉션으로 켰다. 개시 키는 eval이 멈추지 않는 프레임에서 `HandleExploreKey`를 호출했다(이전과 같은 방법). 플레이 도중 리컴파일 없음(BUG-4 항목 참고).
- 코드·씬·에셋 무수정. 끝난 뒤 플레이 모드를 나왔다.

| 대상 | 결과 | 근거 |
|---|---|---|
| BUG-1 첫 노드 피해 누락 | **Pass** | 오토플레이 끔: 개시 키 하나로 첫 노드 Perfect, 패턴 끝 owed=18(정타 1회 = −2 반영). 오토플레이 켬: 첫 패턴 뒤 owed 14 → 6 → 0, `Pattern(0,4,8)` 끝에 처치, 잔여 패턴 없음(`[QA 106.406] Complete Pattern(0, 4, 8) … owed=0`) |
| BUG-1 두 번 누를 필요 없음 | **Pass** | 오토플레이 끈 실행에서 리플렉션 호출 한 번뿐인데 `[QA 18.757 f924] KeySlash 1 kind=Matched` / `Node … Perfect`. 오토플레이 켠 실행에서도 첫 노드 KeySlash는 1번(이중 입력 없음) |
| BUG-3 순간이동 | **Pass** | 2.8m 거리에서 개시: 7.20 → 7.29 → 7.48 → 7.70 → 7.93 → 8.12 → 8.23(프레임당 최대 0.235m, 약 0.1초 동안). 첫 시도는 직전 프레임이 느려 0.45m씩 두 프레임(dt 0.051/0.035) — 순간이동이 아니라 짧은 돌진으로 보인다 |
| BUG-2 다수 교전 패턴이 대기 적을 끌어감 | **Pass** | 이전과 같은 재현: Guard 처치 프레임에 `EnemyKilled` 1회, Patrol은 `Engaged/True`(몸 보임)로 이어 싸우고 10초 뒤 `Defeated ExploreEnemy_Patrol`, 그 뒤 `GameSession` killed = Guard, Patrol. 코드: `EnemyDirector.cs:2183` `exploreMode ? 1 : …`, 프로필 `OnValidate`에 다수 교전 경고(`ExploreEnemyProfile.cs:78`) |
| BUG-4 플레이 중 리컴파일 | 코드 Pass · 플레이 미확인 | `OnEnable`에서 `Instance` 지정(`ExploreCombatDirector.cs:89`, `ExploreSceneDirector.cs:41`). `CompilationPipeline.RequestScriptCompilation`으로 리로드를 걸었지만 바뀐 코드가 없어 도메인 리로드가 일어나지 않았다(eval로 단 핸들러가 살아 있었다). 리로드 뒤 동작은 확인하지 못했다 |
| BUG-5 `MusicPlayer.OnValidate` 식 | **Pass**(코드) | `MusicPlayer.cs:107` `clip.length / (60/bpm)` |
| BUG-6 `CameraDirector` 문서 주석 | **Pass**(코드) | `SnapRigYaw`·`AimRig`에 summary가 하나씩(`CameraDirector.cs:419~427`) |
| `CombatRig` `debugAutoPerfect` | **Pass** | `CombatRig.unity:6500` `debugAutoPerfect: 0` |

### 새로 본 것

#### BUG-8: 개시 입력이 첫 노드보다 한 프레임 늦게 판정돼 프레임이 느리면 Good이 된다
- 심각도: Minor (경계 위험, 이번 측정에서는 Perfect)
- 재현율: 측정 2/2에서 늦음(+45ms, +15ms). Good이 된 경우는 0/2
- 환경: 위와 같음
- 재현 스텝: 1. 플레이어를 Guard 등 뒤 2.8m(7.2,0,6)에 둔다 2. 개시 키를 누른다 3. 첫 노드 예정 시각과 판정 프레임의 `Time.time`을 비교한다
- 기대 결과: 개시 입력은 첫 노드 정시라 언제나 Perfect(호출자 설명 "lands exactly on it"). 전부 정타면 적 공격이 끼지 않는다(R8)
- 실제 결과: 첫 노드 18.712, 판정 18.757(+45ms, 직전 프레임 dt 0.061). 두 번째 실행은 100.016 → 100.031(+15ms). 주입이 `Update`의 `Time.time >= openingAt` 검사라 첫 노드 시각 다음 프레임에 판정된다. 그 늦음이 `perfectWindow`(0.05)를 넘는 프레임(대략 20fps 미만이거나 히치 1회)이면 Good이 되어 첫 공격 패턴이 Perfect가 아니게 되고 적 공격이 끼어든다
- 증거: `[QA 18.562 f919] Queued Pattern(1, 4, 7) nodes: 18.712 …` → `[QA 18.757 f924] Node Pattern(1, 4, 7) res=Perfect`
- 추정 원인: 위 설명은 코드(`ExploreCombatDirector.cs:351`)를 읽고 한 추정이다. 판정 결과를 강제하거나 입력 시각을 노드 시각으로 두는 방법이 있다(고치는 쪽 판단)

---

## 재검증 2 — BUG-8 수정 (메인, 2026-11-19)

- **수정**: 개시 입력은 `PatternHandler.InjectKey(key, onTime: true)`로 넣는다 — 프레임 경계로 늦게 들어가도 정시(delta 0)로 판정되어 언제나 Perfect다.
- **같이 찾은 경로**: 긴 프레임 하나에 `openingLunge`(0.15초)가 통째로 지나가면 개시 주입이 같은 프레임의 `EnemyDirector.TickHealthSet`보다 먼저 돌아 그 타의 피해가 버려졌다(BUG-1의 재발 경로 — 메인 스레드를 막는 eval로 재현됨). 주입을 `enemyDirector.HealthTracked` 뒤로 미뤘다.
- **결과**: 같은 eval 차단 상황에서 개시 입력 직후 owed 20 → 18(정타 1타 반영), 첫 노드 Perfect · 정타. **Pass.**
