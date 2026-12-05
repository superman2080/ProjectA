[대외비] 외부 배포 금지

# Research — EnemyTiers (미리 배치 + 3단계 무리)

요청(2026-12-05):
- 균열(Rift) 등장은 옛 기획 잔재다 — 걷어내고 **적은 처음부터 배치돼 있다**.
- 적을 **3단계**로 나눠 거슬리지 않게 세운다 — ① 멀리서 대치하는 적 ② 다음 교전에 필요한 적(그 교전의 배치대로) ③ 지금 교전 중인 적.
- ②는 **지금 패턴이 끝나는 플레이어 자리 가까이**에 선다 — 아니면 끝난 자리 옆의 적을 두고 먼 적에게 일부러 달려가는 그림이 된다.
- 다수 교전이면 **여러 명이 대미지를 입고**, 남으면 남은 만큼 잔여(대체) 패턴으로 갚는다.
- 체력 바가 씬에 하나뿐이다 — **교전 적마다 하나씩** 뜨게 한다.

> 이 문서에서 쓰는 말
> - **1단계 · 대치**: 교전도 대기도 아닌 적. 지금 코드의 `ring` 중 `standbyOpponent`가 아닌 적(배회 대상)에 해당한다.
> - **2단계 · 대기**: 다음 교전의 적들. 지금 코드의 `standbyOpponent`(한 명)를 **여럿**으로 늘린 것이다.
> - **3단계 · 교전**: 지금 판정 대상 패턴의 적들. 지금 코드의 `currentOpponent` + `engagedOpponents`.
> - **교전 묶음**: 같은 적과 싸우는 엔트리들 = 사슬(§11-5, `killOnSuccess`로 끝나는 구간). 다음 교전 = 다음 사슬.

---

## 1. 지금 적이 무대에 서는 방식

### 1-1. 세우기 (`EnemyDirector.PrepareStage` · `SpawnIntoStage` · `SpawnAt`)
| 단계 | 코드 | 동작 |
|---|---|---|
| 카운트다운 | `ChartPlayer.Play` → `PrepareStage(총원, 최대 교전, deferEntrance: true, 정예 수)` | 프리웜 + **교전에 필요한 최소**(`maxEngaged`)만 세운다. 정예는 전부. |
| 곡 시작 | `ChartPlayer` → `BeginStageEntrance` → `TickEntrance` | `spawnStagger`(0.15초)마다 한 명씩 `CanSpawnMore()`(총원 · 동시 인원 상한)까지 |
| 처치 | `KillOpponent` → `SpawnIntoStage` | 하나 죽으면 하나 보충(총원을 넘기지 않음) |

- 자리: `EnemyRing.PickStagePosition` — 무대 원 안, 화면 밖 우선(절두체).
- 등장(`SpawnAt`): **균열 경로**(`riftPoints` + `spawnWarpMaterial`이 있으면) — 가장 가까운 균열에서 늘어난 줄로 끌려 나옴(`EnemyView.BeginSpawnWarp`, `spawnWarpDuration` 1초 + 수축). **없으면** 화면 밖 지점(`PickSpawnNearCluster`)에서 `spawnMoveSpeed`로 걸어 들어옴.
- 등장 중인 적은 `EnemyView.SpawnWarping` → `BusyReasonBy "등장 연출 중"`으로 배회·기습·이격에서 빠지고, `TakeNearestTarget`·`IsStandbyCandidate`가 따로 거른다.
- 균열 관련 필드: `riftPoints` · `spawnWarpMaterial` · `spawnWarpDuration` · `spawnSnapDuration` · `spawnRestoreDuration` · `spawnSphereRadius` · `warpOnPrepareStage`, 프리웜의 셰이더 데우기, `NearestRift`. `EnemyView`의 warp 코드(필드 · `BeginSpawnWarp` · `TickSpawnWarp` · `MeasureWarpExtents` · `SetWarp` · `ResetState` 원복) 약 200줄.
- `RiftController`(Effect)는 순수 연출이고 `EnemyDirector`를 모른다. 균열 오브젝트는 `Encounter`가 켜고 끈다(§9, 옛 스토리 흔적 — 루트 CLAUDE.md §13).
- 저작 자리 경로 `PlaceAtSpots`(튜토리얼): 씬 Transform마다 **그 자리에 바로** 세운다 — 균열 · 걸어 들어오기 없음. "미리 배치"의 선례다.

### 1-2. 쉬는 적 (`TickWander` · `RebuildHomes`)
- 교전 · 대기 후보를 뺀 전원에게 **무대 전체 해바라기 자리**(`EnemyRing.SpreadSlots`, 반경 `stageRadius − homeEdgeMargin`)를 탐욕 매칭으로 나눠 주고, `homeDriftRadius`(0.75m) 원을 `orbitSpeed`로 돈다. 인원이 바뀔 때만 다시 짠다.
- 목표가 플레이어–상대 통로면 `KeepOutOfDuelLane`으로 비킨다. 멀면 달려서 따라잡는다(`WanderSpeedFor`).
- **플레이어 거리를 안 본다** — 무대 중앙 자리의 적은 플레이어가 지나갈 때 바로 옆에 있다. "멀리서 대치"가 아니다.

### 1-3. 다음 상대 후보 (`AssignStandby` · `StandbySpot` · `TakeNearestTarget`)
- `BindReservation`에서 결투 계획을 세운 직후, **이 패턴이 끝날 플레이어 자리** `standbyEnd = plan.EnemyPosition − plan.Axis × 커브 끝 간격`에 가장 가까운 적 **한 명**을 `standbyOpponent`로 정한다.
- 자리 = `standbyEnd + (후보가 있던 쪽) × standbyRange`(`clamp(cruiseSpeed × 이동 창 + 기준 간격, 2.5, 4)`), 통로 비킴 · 무대 클램프.
- 다음 교전 배정에서 `TakeNearestTarget`가 이 후보를 먼저 가져간다. **나머지 교전 인원은 플레이어에 가까운 순으로 무대 어디서든 뽑힌다**(`AssignEngageFormation`의 `while (engagedOpponents.Count < want) TakeNearestTarget()`) — 다수 교전이면 둘째·셋째가 **먼 자리에서 달려온다**. 요청이 지적한 그림의 원인이 이것이다.
- **다음 교전의 인원과 배치를 모른다** — 지정 시점에 다음 패턴이 큐에 없다(겹침 리드타임 0.5초, §3). 그래서 후보는 한 명이고 자리는 배치(`engageOffsets`)와 무관하다.

### 1-4. 교전 배치 (`AssignEngageFormation`)
- 대표(`currentOpponent`) 자리로 결투 계획 → 원점 `O = plan.EnemyPosition − 축 × 임팩트 간격` → 적 i의 자리 `EngageSlots.Resolve(offsets, i, O, 축, 간격)`. 뽑힌 적이 그 자리로 **걸어간다**.
- 축은 `DuelGap.ResolveAxis`(플레이어 → 대표). 같은 상대면 사슬 내내 유지(`duelAxis` · `duelAxisOwner`).

## 2. 지금 체력이 도는 방식 (§11-12)

- **교전 하나에 체력 하나**(`owed` · `healthMax`) — 다수 교전이어도 상대 전원이 공유한다. 사슬 HP = 공격 노트 수 × `matchDamage`.
- 깎는 곳: `HandleNodeJudged`(정타 2 · 변칙타 1) · `HandleMashHit` · 패리(`SpendHealth(…, parry: true)`).
- 처치: 처치 엔트리에서 `owed == 0`이면 **교전 전원**을 벤다(`ResolveReservation`의 `engagedScratch` 순회 — "전원 또는 아무도").
- 잔여: `ChartPlayer.InsertResidual` — `ceil(owed / matchDamage)` 노트를 **교전 인원이 같은** 템플릿으로 끼운다(없으면 방금 친 처치 템플릿, 그것도 안 되면 접는다).
- 맞는 동작: 노드 키 반응(`PlayKeyReaction`) · 합(`HandleExchangeCue`) · 완료 리액션(`ResolveReservation`)이 **이미 교전 전원**에게 나간다.
- 즉 **논리상 이미 여러 명이 같이 맞고 같이 죽는다.** 화면에서 안 보이는 것은 체력 바다.

### 2-1. 체력 바 (`EnemyHealthBarView`)
- 씬에 하나. `OnHealthChanged`(체력) · `OnOpponentChanged`(대표 교체) · `OnEnemyBurst`(갈라짐)를 듣고 **대표(`CurrentOpponent`) 머리 위**를 따라간다. 클래스 주석: "다수 교전은 체력이 하나라 바도 하나다."
- 처치 확정과 다음 상대의 `Set`이 같은 프레임이라, 죽는 적이 갈라질 때(`OnEnemyBurst`)까지 새 대상을 미룬다(`pendingTarget`).
- 표시 이벤트는 FIFO(`healthDisplayQueue`)로 그 박의 동작이 끝날 때 보인다(docs/DeferredHealthBar).

## 3. 다음 교전을 아는 곳

- 채보 전체를 아는 곳은 `ChartPlayer`뿐이다. `BuildCursors`가 사슬마다 `EnemyCue`에 `[NonSerialized]` 값을 찍는다(`chainHealth` · `eliteChain` · `finisher`) — **같은 관용구로 "다음 사슬 첫 엔트리의 템플릿 · 정예 여부"를 찍을 수 있다.** cue는 `SetPattern` 직전 `EnemyDirector.EnqueueCue`로 넘어간다.
- 잔여 엔트리는 `InsertResidual`이 새 `EnemyCue`를 만든다 — 원래 처치 엔트리의 "다음 사슬" 값을 복사해야 대기 무리가 안 흔들린다.
- 다음 교전에 필요한 것: 인원(`EngagedCount`) · 배치(`EngageOffsets`) · 임팩트 간격(`DuelGapAt(0)`) · 정예 여부.

## 4. 이전 결정과의 관계

| 문서 | 무엇을 정했나 | 이번과의 관계 |
|---|---|---|
| `docs/EnemyCluster/` | 무리(집결 · 승격 · 보충) | 폐기(§11-6 "되살리지 않는다"). 폐기 이유는 **사망 1 : 스폰 1로 인원이 안 줄고, 뭉친 넷이 같은 일을 하며, 세 종류 이동이 상시 돈다**(`Research_CombatLegibility` 2장). 이번 3단계는 **역할이 다른** 세 묶음이고 총원 상한 · 마름 규칙은 그대로라 그 폐기 이유에 걸리지 않는다. ⚠ 단 "상시 이동"은 다시 생길 수 있다 — 1단계를 거의 안 움직이게 둬야 한다. |
| `docs/CombatLegibility/` | 거리 세 단계(교전 · 대기 · 후방 두 겹 궤도, **플레이어 기준**) | 일부 폐기 — 플레이어를 따라 우르르 움직였다. 이번 1단계는 **무대 고정** 자리여야 같은 실패를 안 한다. |
| `docs/SpreadAndStandby/` | 무대 고정 해바라기 + 대기 후보 1명 | 이번의 출발점. 대기를 **다음 교전 배치 전체**로 넓히고, 쉬는 적을 **바깥 띠**로 민다. |
| `docs/EnemySpawnWarp/` · `docs/Rift/` | 균열 등장 | 이번에 걷어낸다. |
| `docs/PatternMultiTarget/` | `engageOffsets` · `EngageSlots` | 그대로 쓴다 — 대기 무리도 같은 함수로 자리를 잡는다. |

## 5. 제약

- **곡 도중 `Instantiate` 금지**(§5) — 보충은 프리웜된 풀에서만. 지금과 같다.
- **총원은 채보가 정한다**(`CountKills`) · 동시 인원은 씬(`maxAliveEnemies`). 총원 > 동시 인원이면 **보충이 반드시 필요하다** — "전원 미리 배치"는 총원 ≤ 동시 인원일 때만 문자 그대로 성립한다. 보충은 보이지 않게 해야 한다(지금의 화면 밖 스폰 규율).
- `ResolveMaxAlive`는 지금 `maxEngaged + 1`(교전 + 후보 1)을 보장한다 — 대기가 무리가 되면 `교전 최대 × 2`가 하한이 된다.
- **위치는 대입이고 주인이 하나**(공통 규칙) — 대기 무리는 배회 경로(`SetWander`)로 움직여 `Destination`을 안 건드린다(§11-1).
- 탐색 교전(`exploreMode`, §18)은 1:1이고 다음 상대를 탐색 쪽이 정한다 — 대기 무리를 만들지 않는다(지금 `AssignStandby`의 첫 줄과 같다).
- 저작 자리 경로(`PlaceAtSpots`)는 쉬는 동안 자기 자리에 선다(`pinnedHomes`) — 1단계 규칙이 그 자리를 덮으면 안 된다.
- 체력 바는 월드 공간 Canvas · 빌보드 · 실루엣 중 숨김 규칙을 그대로 지켜야 한다(§11-12).
