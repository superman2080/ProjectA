# Plan — 탐색 씬 안에서의 전투 (ExploreCombat)

> 근거: `Research_ExploreCombat.md` §4-1(확정 사항). 피드백은 `>>>`로 남겨 주세요.
> 범위: **탐색 씬의 적과 그 자리에서 싸우는 것**. 스토리 스테이지(0~7)는 지금처럼 `Encounter` → `BattleScene` 전환을 유지한다(Q6). 튜토리얼의 전투 오브젝트 복제 정리는 범위 밖(Q7).

## 0. 확정 요구 (요약)

| # | 요구 |
|---|---|
| R1 | 전투는 탐색 씬 안에서. 씬을 넘기지 않는다 |
| R2 | 탐색 BGM이 끊기지 않고, 전투는 그 곡의 박에 맞춰 진행한다 |
| R3 | 진행은 드릴 일반화 — 채보·`ChartPlayer`를 안 쓴다 |
| R4 | 적마다 전투 구역(반경은 레벨 디자인이 적마다 정함) |
| R5 | 적 종류: 제자리 / 지점 순찰 |
| R6 | 시야 안 → 적 선공(첫 패턴 = 적 공격 패턴). 시야 밖 + 공격 사거리 안 → 적 몸에 링이 뜨고 그 키를 치면 플레이어 선공 |
| R7 | HP = 공격 패턴 노트 합 × `matchDamage` |
| R8 | 공격 패턴을 전부 Perfect 정타 → 바로 다음 공격 패턴. 아니면 적 공격 패턴 하나(목록을 차례로 돌림) → 다음 공격 패턴 |
| R9 | 공격 패턴을 다 썼는데 HP가 남으면 잔여 패턴 |
| R10 | 체크포인트: 닿으면 언제나 전부 회복. **처음 도달한 앞쪽 체크포인트만** 적을 안 되살리고, 그 외(같은 곳 재방문 · 되돌아감 · 사망 재시작)는 씬의 적 전부 재생성 |
| R11 | 탐색 전투에는 점수·콤보가 없다 |

## 1. 구조 한눈에 (탐색 씬 기준 — `BattleScene`은 지금 그대로)

```
Explore_Stage{N}.unity (탐색 씬 — 레벨 디자인)
 ├ 지형 · 라이트 · MusicPlayer(BGM)
 ├ ExploreEnemy × n        ← 프로필(패턴 목록) + 시야 + 사거리 + 전투 구역 + 순찰 경로
 ├ ExploreCheckpoint × n
 └ ExploreSceneDirector    ← 체크포인트 · 사망 · 재생성
         │ 가산 로드
         ▼
CombatRig.unity (전투 일습 한 벌 — 플레이어 포함)
 ├ 플레이어(이동 둘 · 액션 · 모드 · 목숨) · InputHandler · EventSystem
 ├ 전투 Canvas · PatternHandler · EnemyDirector · Pool · 이펙트 · 히트스톱
 ├ CameraDirector · Cam_ShoulderBack · Cam_Explore · TargetGroup
 ├ ScoreDirector · ScoreHudView · ComboPostFxView (탐색에서는 꺼짐)
 └ ExploreCombatDirector   ← 교전 하나의 진행(패턴 선택 · 박 스케줄 · HP · 잔여)
```

**플레이어를 `CombatRig`에 넣는 이유**: 전투 일습은 플레이어를 양방향으로 참조한다(`CharacterActionPlayer` → `PatternHandler`, `EnemyDirector` → 플레이어 위치, `PlayerCombatMover` → `EnemyDirector.OnDuelScheduled`, `CameraDirector` → 플레이어). 씬이 갈리면 이 참조가 전부 런타임 탐색이 된다. 플레이어와 탐색 vcam까지 한 씬에 두면 **씬을 넘는 참조는 "탐색 씬의 물건 → 리그" 한 방향뿐**이고, 그것은 정적 `Instance` 하나로 끝난다(`EncounterDirector`·`DialogUI`와 같은 관용구).

---

## Step 1 — `CombatRig.unity` 만들기 (`BattleScene`은 건드리지 않는다)

- [x] `BattleScene.unity`의 전투 일습 + 플레이어 + 카메라 일습을 **복사**해 `Assets/01. Scenes/CombatRig.unity`를 만든다. 라이트·맵·`Rift`·배경 프롭은 가져오지 않는다. **`BattleScene` 파일은 한 줄도 바꾸지 않는다.**
- [x] `Explore_Stage1.unity`의 `Cam_Explore`를 리그로 옮기고 플레이어의 `PlayerModeDirector.exploreCamera` · `PlayerExploreMover.orbit/cameraTransform`을 리그 안에서 배선한다.
- [x] `FilmLookVolume`은 리그에 둔다(`ComboPostFxVolume`은 콤보가 없으니 뺀다, Step 10) — 탐색 씬에서도 필름 룩이 같아야 한다.
- [x] 리그 안 `ChartPlayer.playOnStart = false` 확인(탐색 씬에서 곡이 저절로 시작되면 안 된다).
- [x] 리그에서 맵에 걸려 있던 참조는 비운다: `EnemyDirector.riftPoints`(비면 균열 등장 없이 기존 경로, §11-11) · `arenaCenter`는 리그 안 빈 `Stage` 오브젝트로(교전마다 Step 6이 옮긴다) · `SliceTargetDirector.spawnAnchor`(비면 폴백 거리).

**⚠ 결정 (2026-11-19)**: `BattleScene`을 리그로 재구성하지 않는다 — 스테이지 전투 회귀를 0으로 두기 위해서다. 대가로 전투 일습이 **`BattleScene` · `CombatRig` · `Tutorial` 세 벌**이 되고, 조정값(판정 창 · 카메라 · 이펙트 · 히트스톱 등)을 바꾸면 각 씬에 따로 반영해야 한다. 이 경고를 CLAUDE.md에 남긴다(Step 11). 스토리 스테이지도 씬 전환 없이 가기로 할 때 `BattleScene`을 리그로 합친다.

**검증**: `CombatRig`만 단독으로 열어도 에러 없이 플레이어가 서 있다. `BattleScene`은 git diff에 나타나지 않는다.

> 구현 메모: 맵 안에 있던 `EnemyDirector` · `SliceTargetDirector` · `Stage`는 새 루트 `Combat`으로 옮겼다(맵은 지웠다). `Cam_ShoulderBack`의 `CinemachineConfiner3D`는 BattleScene 무대 경계용이라 껐다. 리그 플레이어에는 탐색 트리거용 `CapsuleCollider` · `Rigidbody`를 탐색 플레이어와 같은 값으로 붙였다. `Managers`는 탐색 씬 것을 쓴다(리그에서 뺐다). 탐색 씬 시작 자리는 `ExploreSceneDirector.startPoint`(`PlayerStart`)가 정한다 — 플레이어가 리그에 있어 탐색 씬의 자리를 모르기 때문이다.

## Step 2 — 탐색 씬이 리그를 올린다

- [x] `ExploreSceneBootstrap`이 시작할 때 `CombatRig`를 가산 로드한다(이미 로드돼 있으면 건너뛴다). 로드가 끝난 뒤 기존 순서(복귀 좌표 → 모드 `Explore` → 페이드 인)를 탄다.
- [x] `Explore_Stage1.unity`에서 리그와 겹치는 것을 지운다: 플레이어 프리팹 · `InputHandler` · `EventSystem` · `Main Camera` · `Cam_Explore` · 탐색 `Canvas`(대사 창이면 리그로 옮긴다).
- [x] **프리웜은 씬 로드 때 끝낸다** — 리그가 올라오면 `EnemyDirector.PrewarmStage()`를 한 번 부른다(교전 순간 `Instantiate` 히치 = 판정 손실, §5).
- [x] 리그 쪽 `ExploreCombatDirector`가 탐색 씬의 `MusicPlayer`를 찾는 경로: `MusicPlayer`에 정적 `Current`(활성 BGM 하나)를 둔다.

**검증**: `Explore_Stage1`을 열면 플레이어가 걷고, 시점이 돌고, 카메라·입력이 하나씩이다(하이어라키에 `EventSystem`·`AudioListener` 경고 없음).

## Step 3 — BGM 박 시계

- [x] `MusicPlayer`에 `beatOffset`(첫 박까지의 초, `SongChart.beatOffset`과 같은 뜻)을 추가한다.
- [x] `MusicPlayer.NextBeatTime(float earliest, int beatsPerUnit = 1)` — `Time.time` 기준 시각 `earliest` 이후 첫 박(또는 첫 마디 등) 의 `Time.time`을 돌려준다.
  - 곡 위치는 `audioSource.timeSamples / frequency`(루프마다 0으로 돌아간다 — 박 격자는 루프 경계에서 이어지므로 곡 길이가 박의 정수배여야 한다는 경고를 `OnValidate`에 둔다, §5 ⑤와 같은 위험).
  - 계산: `지금 곡 위치`에서 `earliest − Time.time`만큼 뒤의 위치를 구하고, 그 이후 첫 박 위치까지의 차를 `Time.time`에 더한다.
- [x] 판정이 `Time.time`이므로 **패턴마다 한 번** 박을 다시 읽는다(패턴 안 노드는 `Time.time` 간격으로 놓는다).
  - `ponytail:` 패턴 하나(수 초) 동안의 `Time.time` ↔ 오디오 드리프트는 무시한다. 어긋남이 실측되면 노드마다 다시 읽는다.
- [x] 곡이 안 흐르면(BGM 없음·정지) 고정 BPM(`MusicPlayer.Bpm`, 없으면 120)의 `Time.time` 격자로 폴백하고 경고 1회.

**검증**: EditMode 테스트 — 곡 위치 · 오프셋 · BPM이 주어지면 다음 박 시각이 맞는다(루프 경계 포함). 계산은 순수 함수로 떼어 테스트한다.

## Step 4 — 적 데이터: 프로필과 배치

- [x] **`ExploreEnemyProfile`**(SO, `Assets/04. Datas/ExploreEnemies/`) — 같은 종류의 적이 공유하는 전투 내용.
  - `attackPatterns : List<Pattern>`(`Attacker.Player`, 연타 금지, 노드 ≥ 2) · `enemyAttackPatterns : List<Pattern>`(`Attacker.Enemy`)
  - `nodeGapBeats`(노드 간격, 기본 1박) · `patternGapBeats`(패턴 사이 최소 박, 기본 2박) · `leadSeconds`(첫 노드까지 최소 여유, 기본 1.0초 — 링 노출 0.5초보다 커야 한다)
  - `definition : EnemyDefinition`(겉모습 · 사망 절단 세트 — 스테이지 적과 같은 자산)
  - `OnValidate`: 역할이 틀린 패턴 · 공격 목록이 비었음 · 적 공격 목록이 비었는데 적 선공이 가능한 배치 → 에러/경고.
  - **HP는 저장하지 않는다**(게터: `attackPatterns` 노트 합 × `matchDamage`) — 패턴을 고치면 HP가 따라온다.
- [x] **`ExploreEnemy`**(탐색 씬 컴포넌트) — 그 자리의 적 하나.
  - `profile` · `behaviour`(제자리 / 순찰) · `patrolPoints : Transform[]` · `patrolSpeed`
  - `viewAngle`(시야각) · `viewDistance` · `attackRange`(플레이어 선공 사거리)
  - `combatZoneRadius`(전투 구역 반경, 중심 = 교전이 시작된 순간의 적 자리 — 순찰 적도 그 자리에서 싸운다)
  - 기즈모: 시야 부채꼴 · 사거리 원 · 전투 구역 원 · 순찰 경로. **전투 구역 안에 경사·벽이 있으면 레벨 디자이너가 눈으로 거른다**(이동이 물리를 안 본다, §11-2).
  - 시작 위치·회전을 기억한다(재생성용).
- [x] 겉모습: `ExploreEnemy`가 `profile.definition.prefab`의 `EnemyView`를 **자기 자식으로 하나 만들어 그대로 쓴다**(바꿔치기 없음 — 교전에 들어가도 같은 몸이다). 걷기·대기 클립은 `EnemyView`가 이미 가진 로코모션 스테이트를 쓴다.

**결정 (2026-11-19)**: 바꿔치기 없이 **씬에 서 있던 그 몸으로 그대로 싸운다**(입양).

**탐색의 적은 스토리 스테이지에 끼지 않는다.** 스토리 스테이지는 `Encounter` → `BattleScene` 전환이고 그 씬에는 탐색의 적이 없으므로 **구조적으로 보장된다**(코드 0줄). 스테이지 무대 트리거(`Encounter`)는 교전 중에는 반응하지 않는다(교전 중 `PlayerExploreMover`가 꺼져 있어 `Encounter.IsPlayer`가 거짓 — 이것도 코드 0줄).

**결정 (2026-11-19)**: 스테이지를 끝내고 탐색 씬이 다시 로드돼도 **처치한 탐색 적과 도달한 체크포인트를 복원한다**(Step 9). 그래서 `ExploreEnemy`는 씬 안에서 고유한 `enemyId`(문자열)를 든다 — 비면 `OnValidate` 에러, 중복이면 `ExploreSceneDirector`가 시작 시 에러.

## Step 5 — 감지와 교전 개시

- [x] `ExploreEnemy.Update`(교전 중이 아니고 플레이어가 `Explore` 모드일 때만):
  - **적 선공**: 플레이어가 `viewDistance` 안 + 시야각 안 → `ExploreCombatDirector.BeginBout(this, enemyFirst: true)`.
    - 텔레그래프: 기습과 같은 아웃라인(`EnemyView.SetHighlight`)과 소리(`SfxTrigger.AmbushTelegraph`)를 개시 순간에 켠다 — 새 연출 0개.
  - **플레이어 선공**: 시야 밖 + `attackRange` 안 → **개시 링**을 띄운다(적 몸 중앙, 키 = 첫 공격 패턴의 첫 노드 키). 사거리를 벗어나면 거둔다.
    - 그 키를 누르면 `BeginBout(this, enemyFirst: false)`. **개시 입력이 곧 첫 공격 패턴의 첫 노드다**(사용자 피드백 2026-11-19) — 첫 노드를 지금에 두고 `PatternHandler.InjectKey`로 그 입력을 판정에 넣어 베기가 바로 나간다. 다시 누르게 하지 않는다. 나머지 노드는 노출(0.5초) 이상 뒤의 박부터.
    - 개시 링은 판정 대상이 아니다(줄어들지 않는 링, 고리 크기 = `endSize`). `FocusRingView` 프리팹을 그대로 쓰고 수축만 멈춘다.
  - 같은 프레임에 두 조건이 겹치면 적 선공이 이긴다.
- [x] **탐색 모드에서 키 1~9를 받는다** — `InputHandler`의 Explore 맵에 숫자키를 추가하고 `OnKeyPressed`를 같은 이벤트로 낸다. 단 `PatternHandler`는 판정 대상이 없으면 헛손질도 안 세므로(점수 없음) 탐색 중 숫자키는 개시 링에만 의미가 있다.
  - `ponytail:` 개시 링이 둘 이상 동시에 뜨면 가장 가까운 적 하나만 띄운다.
- [x] **교전 상대는 언제나 하나다. 대신 교전 중에도 감지는 계속된다**(결정 2026-11-19):
  - 교전 중에 다른 적 B의 시야에 플레이어가 들어오면 → B를 **다음 교전 대기열**에 올린다(`ExploreCombatDirector.QueueBout(B)`). B는 순찰을 멈추고 현재 전투 구역 가장자리까지 다가와 기다린다.
  - 지금 상대가 처치되면 탐색으로 돌아가지 않고 **대기열의 다음 적과 곧바로 교전**한다(Step 8). 그 적은 플레이어를 본 쪽이라 **적 선공**(첫 패턴 = 적 공격 패턴).
  - 교전 중에는 개시 링(플레이어 선공)을 띄우지 않는다 — 숫자키가 판정 입력이라 겹친다.
- [x] **교전 중 기습** — 대기열에 오른 적은 기존 기습(`DodgeDirector`, §11-8)의 후보가 된다. 플레이어 동작 공백에 끼어들어 찌르고, **Space로 피한다**(기존 규칙 그대로 — 처음 덤빌 때의 "키로 막기"와는 별개 장치).
  - 기습 후보 = `EnemyDirector`의 무대 명단(`ring`)이므로 대기열 적을 명단에 올려 둔다(Step 6). 기습이 끝난 적은 대기열에 남아 순서가 오면 교전한다.
  - 탐색 교전은 패턴 사이가 1초 이상이라 공백이 스테이지보다 잦다 — 빈도는 기존 `cooldown`(3초)이 묶는다.

**결정 (2026-11-19)**: 기습은 **지금 시스템 그대로** 진행한다(박에 맞추지 않는다, `DodgeDirector` 수정 없음).

## Step 6 — `EnemyDirector`의 탐색 교전 경로

지금 `EnemyDirector`는 "무대에 총원을 풀에서 세우고 줄 세워 벤다"만 안다. 탐색 교전은 **이미 서 있는 적**을 하나씩 상대로 한다.

- [x] `SetArena(Vector3 center, float radius)` — `arenaCenter` 위치와 `stageRadius`를 교전마다 바꾼다(Research §1-3: `Center`는 매번 Transform에서 읽는다). 교전이 끝나면 되돌리지 않는다(다음 교전이 다시 정한다).
- [x] `EngageExplore(EnemyView view)`(구현 이름 — 체력은 첫 cue의 `chainHealth`가 잡는다) — 무대 명단(`ring`)에 넣고 `currentOpponent`로 배정, 체력 설정. 보충 · 배회 자리는 쓰지 않는다.
- [x] `AddExploreWaiting(EnemyView view)`(구현 이름) — 대기열 적을 명단에 올리되 상대로는 배정하지 않는다(기습 후보가 되기 위해서). 배회(`TickWander`) 대신 `ExploreEnemy`가 정한 대기 자리에 선다. 이격(`TickSeparation`)은 그대로 받는다.
- [x] 처치되면 **풀 반납 대신** `ExploreEnemy`에 돌려준다(`OnEnemyBurst` 뒤 시체·조각은 기존 그대로, 산 몸은 비활성). 입양된 적은 `PooledInstance` 표식이 없으므로 `ReleaseEnemy`가 그걸로 갈라 `SetActive(false)`만 한다.
- [x] 재생성은 `ExploreEnemy.Respawn`이 하고, 디렉터 쪽은 `RemoveExploreEnemy` · `ResetExploreBout`(구현) — 재생성 때 `ResetState` + 위치·회전 복원 + 활성.
- [x] `TakeNearestTarget`의 마름 가드(무대가 비면 한 명 세운다)가 탐색 교전에서 돌지 않게 — 입양 모드면 건너뛴다.
- [x] 체력 바(`EnemyHealthBarView`)·히트스톱·절단·카메라 프레이밍은 그대로 탄다(이벤트가 같다).

**검증**: 교전 하나를 끝까지 — 적이 제 몸으로 싸우고, 마지막 일격에 갈라지고, 풀에 엉뚱한 인스턴스가 남지 않는다. 대기 중인 적이 기습 후보로 뽑힌다.

## Step 7 — `ExploreCombatDirector`: 교전 하나의 진행

리그에 하나. 튜토리얼 `PatternDrillStep`의 투입 로직(`EnqueueCue` → `SetPattern`)을 일반화한다.

- [x] **순서 결정은 순수 클래스 `ExploreBoutSequencer`**(`Enemy/Core`, asmdef — `Pattern`을 모르고 인덱스·노트 수만 다룬다):
  - 입력: 공격 패턴 노트 수 목록, 적 공격 패턴 수, `enemyFirst`, `matchDamage`.
  - `Next(lastResult)` → `Attack(i)` / `EnemyAttack(j)` / `Residual(noteCount)` / `Done`.
  - 규칙: 적 선공이면 `EnemyAttack(0)`부터. 공격 패턴 뒤 `lastAllPerfect`면 다음 공격, 아니면 `EnemyAttack(다음 j)` 뒤 다음 공격. `j`는 목록을 차례로 돈다. 공격을 다 쓰고 HP > 0이면 `ResidualSplit`(기존, §11-12)으로 나눈 잔여를 하나씩 — 잔여 사이에도 같은 규칙(Perfect가 아니면 적 공격). HP 0이면 `Done`.
  - **EditMode 테스트**: 전부 Perfect / 중간 실패 / 적 선공 / 적 공격 목록 순환 / 잔여 발생 / 적 공격 목록이 비었을 때(적 차례를 건너뛴다).
- [x] **스케줄**: 결정이 나면 `t0 = music.NextBeatTime(Time.time + max(leadSeconds, 직전 패턴 끝 + patternGapBeats))`, 노드 i = `t0 + i × nodeGapBeats × 박`. `EnqueueCue` → `SetPattern(pattern, times)`.
  - **패턴은 겹치지 않는다** — 다음 패턴은 앞 패턴이 완료된 뒤에 결정되므로(Perfect 여부가 입력이다) 큐에는 언제나 하나뿐이다. 그 대가로 패턴 사이가 채보보다 길다(최소 `leadSeconds`) — 노출 0.5초를 보장하려면 피할 수 없다.
- [x] **Perfect 판정**: `OnNodeJudged`에서 그 패턴의 `Result == Perfect && KeyMatched` 수를 세고, `OnPatternComplete`에서 `== NodeCount`인지로 정한다(놓친 노드는 세지 않으므로 자동 실패).
- [x] **cue**: 공격 패턴은 `killOnSuccess = (그 패턴 뒤 HP가 0일 수 있는 마지막 공격 패턴 또는 마지막 잔여)`. 적 공격 패턴은 `killOnSuccess = false`(막기만 한다 — 튜토리얼 방어 드릴과 같은 경로). HP는 첫 cue의 `chainHealth`로 한 번 잡는다.
- [x] 첫 적 공격 패턴은 적이 달려와 휘두른다 — 결투 계획(`BindReservation` → `OnDuelScheduled`)이 그대로 접근을 만든다.

## Step 8 — 모드 전환과 복귀

- [x] **개시**: `BeginBout` → `ScreenFader` 없이(이음매 없음) `PlayerModeDirector.SetMode(Combat)` → `SetArena` → `AdoptOpponent` → 첫 패턴 스케줄.
  - 카메라: 탐색 vcam → `Cam_ShoulderBack` 블렌드. `CameraDirector` 리그 yaw를 **탐색 vcam의 현재 yaw로 맞춘 뒤** 전환한다(안 그러면 `shoulderYaw`로 홱 돈다, Research §2-7). `CameraDirector.SnapRigYaw(float)` 추가.
- [x] **연달아 교전**: 처치 확정(`OnEnemyKilled`) 순간 대기열이 비어 있지 않으면 → 모드는 `Combat` 그대로, 무대 중심도 그대로 두고 다음 적을 `AdoptOpponent` → 그 적의 첫 패턴(적 공격)을 스케줄. 다음 적이 다가오는 이동은 결투 계획이 만든다(스테이지 전투의 상대 교체와 같은 경로).
- [x] **종료**: 처치(`OnEnemyBurst`)이고 대기열이 비었으면 → 플레이어 마지막 액션 복귀가 끝나면(`CharacterActionPlayer`가 Idle로 돌아온 순간 — 기존 복귀 경로의 끝을 이벤트로 낸다) `SetMode(Explore)`. 탐색 궤도 yaw를 결투 축에서 이어받는다.
- [x] 교전 중 사망은 Step 9.

## Step 9 — 체크포인트 · 사망 · 재생성

- [x] **`ExploreCheckpoint`**(트리거, 순서 `index`). 플레이어(`PlayerExploreMover`)만 반응, **교전 중에는 무시**.
- [x] **`ExploreSceneDirector`**(탐색 씬에 하나, 정적 `Instance`):
  - `lastCheckpoint`(가장 앞으로 도달한 체크포인트) · `reached` 집합.
  - 체크포인트에 닿음 → `PlayerHealth.ResetHealth()`(기존). 처음 닿은 **앞쪽** 체크포인트면 `lastCheckpoint` 갱신, 적 그대로. 그 외(재방문 · 되돌아감)면 **씬의 적 전부 재생성**.
  - 사망(`PlayerHealth.OnDepleted`, 탐색 교전 중) → 패턴 정리(`PatternHandler.ClearAllPatterns`) → 페이드 아웃 → 교전 정리 → 플레이어를 `lastCheckpoint`로 → 회복 → 적 전부 재생성 → `Explore` → 페이드 인.
  - 재생성 = 모든 `ExploreEnemy`의 `Respawn()`(시작 위치·회전·순찰 처음부터·체력은 교전 시 새로 잡으므로 상태 없음). 시체·조각은 소멸시킨다.
- [x] **`BattleSceneBootstrap`과의 충돌**: 탐색 씬에서 `PlayerHealth.OnDepleted`를 받는 것은 `ExploreSceneDirector` 하나다(`BattleSceneBootstrap`은 탐색 씬에 없다).
- [x] 되돌아간 체크포인트에서 `lastCheckpoint`는 바꾸지 않는다(가장 앞 도달 지점 유지).
- [x] **스테이지 왕복 복원** — `GameSession`에 탐색 씬별 상태를 싣는다: `처치한 enemyId 집합` · `도달한 체크포인트 index 집합` · `lastCheckpoint`.
  - 처치 확정(`OnEnemyKilled`)마다 집합에 넣고, 체크포인트 도달마다 갱신한다. **재생성(되돌아감 · 재방문 · 사망)이 일어나면 처치 집합을 비운다** — 재생성 규칙과 같은 순간.
  - `ExploreSceneBootstrap`이 씬을 열 때(복귀 좌표 복원과 같은 자리) 처치 집합의 적을 비활성으로 두고 체크포인트 기록을 되살린다.
  - **씬 이름이 다르면 그 씬의 상태를 지운다**(다른 탐색 씬으로 넘어가면 이전 씬 기록은 필요 없다 — Story_Revenge의 진행은 앞으로만 간다).
  - `ponytail:` `GameSession`은 메모리라 **게임을 껐다 켜면 사라진다**. 저장 시스템이 생기면 `GameProgress`로 옮긴다(§9 — `PlayerPrefs`를 다른 곳에서 직접 부르지 않는 규율).

**결정 (2026-11-19)**: 되돌아간 체크포인트에서 회복해도 `lastCheckpoint`는 **가장 앞으로 도달한 곳**을 유지한다.

## Step 10 — 점수 · 콤보 끄기 · 목숨 HUD

- [x] `CombatRig`에서 `ScoreDirector` · `ScoreHudView` · `ComboPostFxView`(와 `ComboPostFxVolume`)를 **빼고 만든다** — 리그는 탐색 씬에서만 쓰이므로 런타임 토글이 필요 없다. `BattleScene`의 것은 그대로다.
  - ⚠ §14가 `ScoreHudView`를 끄지 말라고 한 이유(감춘 사이 점수 변화를 놓친다)는 "채점은 계속되는데 표시만 감출 때"의 얘기다 — 여기는 채점 자체가 없으므로 끄는 것이 맞다.
- [x] **목숨 HUD(`PlayerHealthBarView`)** — 탐색 리그 화면 구석(포커스 링 영역 밖)에 둔다.
  - **임시 표현은 uGUI `Scrollbar`**다: `size = 남은 목숨 / 최대`, `interactable = false`. `PlayerHealth.OnDamaged`와 회복(`ResetHealth`) 둘 다 반영한다 — 회복 이벤트가 없으면 `PlayerHealth`에 `OnHealthChanged(현재, 최대)` 하나를 추가하고 `OnDamaged`는 그대로 둔다.
  - 표시 계층은 게임플레이를 모른다(§12 `ScoreHudView`와 같은 규율) — 이벤트만 듣는다.
  - 스프라이트로 바꿀 때 `Scrollbar`만 갈아 끼우도록 뷰 하나에 가둔다(Step 13).

## Step 11 — 시험 배치와 문서

- [x] `Explore_Stage1`에 제자리 적 1 · 순찰 적 1 · 체크포인트 2 · BGM(BPM·오프셋 설정)을 놓고, 프로필 SO 하나(공격 3 · 적 공격 2)를 만든다.
- [x] CLAUDE.md: 전투 일습이 세 벌(`BattleScene` · `CombatRig` · `Tutorial`)이라 조정값을 각각 맞춰야 한다는 경고 · 폴더 구조(새 파일들) · §9 탐색 구조 갱신(리그 가산 · 탐색 교전) · 새 절 "탐색 전투(ExploreCombat)" 추가 · §11-2의 "무대 중심은 월드 원점 고정"에 탐색 교전 예외 기록.
- [x] 가이드 `docs/!Guides/Guide_ExploreEnemy.md` — 적 배치(시야·사거리·구역·순찰) · 프로필 저작 · 체크포인트.

## Step 12 — QA

- [x] `game-qa-tester`에 이 Plan을 넘긴다 → `QA_ExploreCombat.md`. (Major 3 · Minor 2 · 사소 3 → 수정 · 재검증 통과. 남은 미검증: 교전 중 기습 발동, 스테이지 왕복 뒤 기록 복원)
  - 중점: `BattleScene` 무변경 확인 · 적 선공/플레이어 선공 분기 · 교전 중 감지 → 연달아 교전 · 교전 중 기습 · Perfect 분기와 적 공격 순환 · 잔여 · 박 정렬(곡이 끊기지 않는가, 첫 노드가 박 위인가) · 사망/체크포인트/재생성 표 4행 · 오토플레이는 실패 경로를 못 만든다(F3/F4로 확인).

## Step 13 — 체력 스프라이트 (코드 완성 후)

- [ ] Step 1~12가 끝난 뒤 **Claude in Chrome**으로 체력 표시 스프라이트를 만든다(방식은 그때 정한다). 결과를 `Assets/05. Sprites/UI/`(또는 기존 UI 스프라이트 폴더)에 넣고 `PlayerHealthBarView`의 `Scrollbar`를 그 스프라이트로 교체한다.
  - 캐릭터 강조색(짙은 빨강 하나, `Character_Brief.md` §1)과 필름 룩(채도 저하 · 밝기 단계, §12-1)에서 읽히는지 확인한다.

---

## 위험

| 위험 | 대응 |
|---|---|
| 일습 세 벌의 조정값이 어긋난다 | CLAUDE.md 경고. 스테이지 전투를 리그로 옮길 때 하나로 합친다 |
| 전투 구역 안 벽·경사 | 레벨 디자인 규칙 + 기즈모. 코드로 막지 않는다(§11-2와 같은 결정) |
| 패턴 사이가 길어 리듬이 늘어진다 | `leadSeconds` · `patternGapBeats`를 프로필에서 조정. 실측 후 줄인다 |
| BGM 길이가 박의 정수배가 아니면 루프마다 격자가 밀린다 | `MusicPlayer.OnValidate` 경고(Step 3) |
