[대외비] 외부 배포 금지

# Plan — EnemyTiers (미리 배치 + 3단계 무리)

근거: `docs/EnemyTiers/Research_EnemyTiers.md`

> 이 문서에서 쓰는 말(Research 첫머리와 같다)
> - **1단계 · 대치**: 교전도 대기도 아닌 적(지금 `ring`의 배회 대상).
> - **2단계 · 대기**: 다음 교전의 적들 — 지금 `standbyOpponent`(한 명)를 그 교전의 인원 · 배치대로 늘린 것.
> - **3단계 · 교전**: 지금 판정 대상 패턴의 적들(`currentOpponent` + `engagedOpponents`).
> - **다음 교전**: 지금 사슬 다음 사슬의 첫 엔트리(§11-5 — 같은 적과 싸우는 구간이 사슬이다).

## 방침

```
        · · 1단계(대치) — 무대 바깥 띠, 제자리, 플레이어를 본다 · ·
   ·                                                         ·
   ·        E(지금 패턴이 끝날 플레이어 자리)                    ·
   ·        │  ── 짧은 대시(2.5~4m) ──▶  O(다음 임팩트 자리)    ·
   ·   [3단계 교전]                        ╲  2단계(대기):       ·
   ·    지금 상대                           ●●● 다음 교전의       ·
   ·                                           engageOffsets 대로 ·
        · ·                                               · ·
```

1. **균열 등장을 걷는다.** 적은 카운트다운에 **그 자리에 바로** 선다(`PlaceAtSpots`와 같은 방식). 걸어 들어오기 · 순차 등장도 없앤다.
2. **2단계는 다음 교전의 배치 그대로, 지금 끝 자리 가까이에 미리 선다.** 다음 교전의 인원 · 배치는 `ChartPlayer`가 cue에 찍어 넘긴다(지금 `chainHealth`를 찍는 관용구). 승격되면 이미 서 있던 자리가 곧 교전 자리라 **아무도 멀리서 달려오지 않는다.**
3. **1단계는 무대 바깥 띠에 고정 자리로 서서 거의 움직이지 않는다** — 플레이어를 따라다니지 않는다(CombatLegibility의 폐기 이유를 되풀이하지 않는다).
4. **체력은 지금도 교전 전원이 같이 깎이고 같이 죽는다**(Research 2장). 바뀌는 것은 **바가 교전 적마다 하나씩** 뜨는 것이다. 잔여 패턴도 이미 교전 인원이 같은 템플릿으로 끼운다 — 코드는 안 고치고 QA 케이스로 확인한다.

### 설계 결정
- **D1. 다음 교전은 cue가 싣는다** — `EnemyCue`에 `[NonSerialized] Pattern nextEngage` · `bool nextEngageElite`. `BuildCursors`가 사슬마다 "다음 사슬 첫 엔트리"를 그 사슬의 모든 엔트리에 찍고, `InsertResidual`은 처치 엔트리의 값을 복사한다(잔여가 끼어도 2단계가 안 흔들린다). 채보 밖 경로(드릴 · 디버그 · 튜토리얼)는 null → **1명 · 배치 없음**(지금 대기 후보와 같은 그림).
  - 왜 cue인가: 다음 패턴은 대기 지정 시점에 큐에 없다(겹침 리드타임, §3). 채보를 아는 곳은 `ChartPlayer`뿐이다.
- **D2. 2단계 자리** — `E`(지금 끝 자리, 기존 `standbyEnd` 식)에서 방향 `d`로 `lead = max(standbyRange − 임팩트 간격, 0)`만큼 간 점이 다음 임팩트 자리 `O`. 적 i의 자리 = `EngageSlots.Resolve(nextEngage.EngageOffsets, i, O, d, 임팩트 간격)` — 교전 배치와 **같은 함수**다.
  - `d` 고르기 = 새 코어 함수 `EnemyRing.PickFormationAxis`: 방향 후보 K개(기본 12)를 돌며 점수 = 자리가 무대 밖으로 나간 거리 + 지금 교전 적 · 통로(`E`–지금 상대)와 `minSpacing` 안으로 겹친 거리(벌점) + 1단계 후보들까지의 매칭 이동 거리(작을수록 좋다). 가장 낮은 것.
  - 사람 고르기 = 탐욕 매칭(자리마다 가장 가까운 후보) — `RebuildHomes`의 매칭을 코어 함수 `EnemyRing.GreedyAssign`으로 빼서 둘이 같이 쓴다. 정예 사슬이면 자리 0은 정예만.
  - 다시 고르는 시점은 지금과 같다 — `BindReservation`마다(사슬 · 실패면 `E`가 거의 안 바뀌어 자리도 거의 그대로).
- **D3. 승격** — 상대가 비었을 때(처치 뒤) `TakeNearestTarget`가 2단계 자리 0의 적을 대표로, `AssignEngageFormation`의 빈자리 채우기가 2단계 나머지를 **자리 순서대로** 먼저 가져간다(모자라면 지금처럼 가까운 순). 그리고 저장해 둔 `d`를 새 결투 축으로 넘겨 교전 자리가 대기 자리와 겹치게 한다(⚠ `BuildDuelPlan`의 축 파생에 넣는 자리는 구현 시 확인 — `DuelGap.ResolveAxis` 규칙을 깨지 않게).
- **D4. 1단계 자리** — 해바라기 배치를 **바깥 띠**(`standoffInnerRadius` 기본 5m ~ `stageRadius − homeEdgeMargin`)로 옮긴다(`EnemyRing.SpreadSlots`에 안쪽 반경 인자 추가 — 반경 `√lerp(rIn², rOut², (i+0.5)/N)`). 목표가 플레이어에게서 `standoffKeepOut`(기본 3m) 안이면 바깥으로 민다(`EnemyRing.SeparationPush`에 점 하나를 넘기는 기존 특수해). 통로 비킴(`KeepOutOfDuelLane`) · 저작 자리(`pinnedHomes`)는 그대로.
- **D5. 처음 배치** — `PrepareStage`가 `min(총원, 동시 인원)`을 **1단계 자리에 바로** 세우고, 첫 교전(`ChartPlayer`가 넘기는 첫 엔트리의 템플릿)을 **2단계로 지정해 그 배치대로 플레이어 앞에 바로** 세운다(축 = 플레이어 정면). 첫 패턴이 오면 D3대로 승격된다 — 곡이 시작될 때 적이 우르르 달려오지 않는다.
- **D6. 보충** — 총원 > 동시 인원이면 처치마다 하나 보충은 그대로 두되, **화면 밖 1단계 띠 자리에 바로** 나타난다(`PickStagePosition`을 띠로 제한, 걸어 들어오기 없음). 그 뒤 자기 자리까지는 배회로 걷는다.
- **D7. 동시 인원 하한** — `ResolveMaxAlive`: 교전 + 1 → **교전 최대 × 2**(3단계 + 2단계). 풀 상한 경고(`WarnPoolCapacity`)도 그 값으로 본다.
- **D8. 체력 바 N개** — 논리 체력은 하나 그대로(`owed`, 교전 전원 공유). `EnemyHealthBarView`에 `engagedIndex`(0 = 대표)와 `barCount`(기본 3)를 두고, 0번이 `Awake`에서 자기를 `barCount − 1`개 복제해 1, 2, …번으로 쓴다(곡 전이라 히치 무관). 각 바는 `EnemyDirector.Engaged[index]`(새 읽기 전용 목록, `[0]` = 대표)를 따라가고, 대상이 없으면 숨는다. 갈라질 때까지 새 대상을 미루는 규칙(`pendingTarget`)은 바마다 자기 대상의 `OnEnemyBurst`로 돈다. 모든 바가 같은 `OnHealthChanged`를 그린다.

### 건드리지 않는 것
- 상대 배정 시점(§11-1) · 결투 계획 · 거리 커브(§11-9) · 이격(§11-2) · 기습(§11-8)의 규칙. 기습 후보에서 2단계를 빼는 규칙은 대상이 한 명 → 무리로 바뀔 뿐이다.
- 처치 규칙(전원 또는 아무도) · 잔여 삽입 식(`ChartPlayer.InsertResidual`) · 체력 공식.
- 탐색 교전(`exploreMode`) — 2단계를 만들지 않는다(지금 `AssignStandby` 첫 줄).
- `RiftController`와 씬의 균열 오브젝트 · `Encounter`의 켜고 끄기(Q4).

---

## Q (기본안에 ✔ — 다르면 `>>>`로)

- **Q1. 총원 > 동시 인원일 때 보충**: ✔ 화면 밖 1단계 띠에 바로 나타남(D6) / 총원 전원을 처음부터 세움(동시 인원 무시 — 30명 채보면 30명이 선다, 성능 · 가독성 손해).
- **Q2. 1단계의 움직임**: ✔ 제자리에 서서 플레이어를 본다(씬의 `homeDriftRadius`를 0으로) / 지금처럼 0.75m 원을 천천히 돈다.
- **Q3. 다수 교전 체력**: ✔ 피해가 교전 전원에게 같으니 체력 하나 · 바 N개(D8) / 적마다 다른 체력(노드마다 맞는 적을 지정 — 이건 판정 · 채보 저작이 바뀌는 별도 설계라 이 Plan 밖).
- **Q4. 균열 에셋**: ✔ 적 등장 코드만 걷고 `RiftController` · 균열 오브젝트 · `EnemySpawnWarp` 셰이더 · 머티리얼은 남긴다(쓰는 곳 정리는 따로) / 같이 삭제.
- **Q5. 2단계 거리**: ✔ 지금 대기 거리 그대로(2.5~4m — 짧게라도 달린다) / 끝 자리 바로 옆(달리지 않고 제자리에서 다음 적을 벤다).

---

## 단계

- [ ] **Step 1: 균열 등장 걷기**
  - `EnemyDirector`: `riftPoints` · `spawnWarpMaterial` · `spawnWarpDuration` · `spawnSnapDuration` · `spawnRestoreDuration` · `spawnSphereRadius` · `warpOnPrepareStage` · `NearestRift` · 프리웜의 warp 셰이더 데우기 · `SpawnAt`의 균열 분기 · `allowWarp` 인자 전부.
  - `EnemyView`: warp 필드 · `BeginSpawnWarp` · `SpawnWarping` · `TickSpawnWarp` · `MeasureWarpExtents` · `SetWarp` · `BusyReasonBy`의 `"등장 연출 중"` · `ResetState`의 원복.
  - `TakeNearestTarget` · `IsStandbyCandidate`의 `SpawnWarping` 필터와 그 주석.
- [ ] **Step 2: 미리 배치 — 순차 등장 · 걸어 들어오기 걷기**
  - `PrepareStage`: `deferEntrance` 인자 삭제, `min(총원, 동시 인원)`을 1단계 자리에 바로 세운다(`Setup(slot, slot, 0.01)` — `PlaceAtSpots`와 같은 호출). 정예도 같이.
  - 삭제: `BeginStageEntrance` · `TickEntrance` · `entranceOpen` · `nextEntranceAt` · `spawnStagger` · `spawnMoveSpeed` · `spawnMaxOffset` · `EnemyRing.PickSpawnNearCluster`(+ 테스트가 있으면 같이). `ChartPlayer`의 `BeginStageEntrance` 호출 · `deferEntrance: true` 인자.
  - 보충(D6): `SpawnIntoStage`의 자리를 1단계 띠 + 화면 밖으로, 등장은 그 자리에 바로.
  - `TutorialCueStep` · `TutorialDirector`의 `PrepareStage` 호출이 그대로 컴파일되는지 확인(선택 인자만 바뀐다).
- [ ] **Step 3: 다음 교전 lookahead (D1)**
  - `EnemyCue`: `[NonSerialized] public Pattern nextEngage; [NonSerialized] public bool nextEngageElite;`
  - `ChartPlayer.BuildCursors`: 사슬마다 다음 사슬 첫 엔트리의 템플릿 · `elite`를 그 사슬 엔트리 전부에 찍는다(마지막 사슬은 null).
  - `ChartPlayer.InsertResidual`: 새 cue에 처치 엔트리의 두 값을 복사.
  - `ChartPlayer.Play` → `PrepareStage`에 첫 엔트리의 템플릿 · 정예 여부를 넘긴다(D5).
- [ ] **Step 4: 코어 함수 + 테스트**(`Enemy/Core/EnemyRing` · `Enemy/Tests`)
  - `SpreadSlots(count, center, innerRadius, outerRadius, into)` — 안쪽 반경 0이면 지금과 같은 값(기존 테스트 유지).
  - `GreedyAssign(slots, positions, into)` — `RebuildHomes`의 탐욕 매칭을 옮긴 것.
  - `PickFormationAxis(…)` — D2 점수.
  - 테스트: 띠 반경 범위 · 안쪽 0 회귀 · 매칭이 가까운 짝을 고름 · 축이 무대 밖 · 교전 적 쪽을 피함.
- [ ] **Step 5: 2단계 무리 (D2 · D3)**
  - `standbyOpponent` → `standbyGroup`(목록) + `standbySlots` + `standbyAxis`. `AssignStandby`가 D2대로 자리 · 사람을 정하고, `TickWander`가 무리 전원을 `SetWander(자기 자리)`로 보낸다. 무효가 된 사람(기습 · 교전 · 반납)은 빠지고 다음 `BindReservation`이 채운다.
  - 승격: `TakeNearestTarget`가 자리 0을, `AssignEngageFormation`의 빈자리 채우기가 무리 나머지를 먼저 가져가고, `standbyAxis`를 결투 축으로 넘긴다.
  - `standbyOpponent`를 읽던 곳 전부 갈아 끼움 — `CollectAmbushCandidates` · `ReleaseEnemy` · `PrepareStage` · `PlaceAtSpots` · `EnemyDirector.Explore.cs` · `Gizmos`.
  - D5: `PrepareStage`가 첫 교전을 2단계로 지정해 플레이어 앞 배치대로 바로 세운다.
- [ ] **Step 6: 1단계 대치 (D4)** — `RebuildHomes`를 띠 배치 + `GreedyAssign`으로, `TickWander`의 목표에 `standoffKeepOut` 밀어내기. 새 노브 `standoffInnerRadius`(5) · `standoffKeepOut`(3). Q2대로 씬 `homeDriftRadius` 값을 Unity CLI로 바꾼다(BattleScene · CombatRig).
- [ ] **Step 7: 동시 인원 하한 (D7)** — `ResolveMaxAlive` 하한 · 경고 문구.
- [ ] **Step 8: 체력 바 N개 (D8)** — `EnemyDirector.Engaged`(읽기 전용) 추가, `EnemyHealthBarView`에 `engagedIndex` · `barCount` · 복제 · 바별 대상 추적. `EnemyHealthInfo` 주석의 "바도 하나" 문구 정리.
- [ ] **Step 9: 기즈모** — 1단계 띠(안 · 바깥 원) · 2단계 자리(노랑) · `E` · `O`.
- [ ] **Step 10: 문서**
  - `Enemy/CLAUDE.md`: §11-2(스폰 줄) · §11-6을 3단계로 다시 씀 · **§11-11 삭제** · §11-12 체력 바 줄. 루트 `CLAUDE.md` 섹션 표에서 11-11 제거.
  - `docs/EnemySpawnWarp/` · `docs/SpreadAndStandby/` Plan 머리에 폐기 · 대체 표시.
- [ ] **Step 11: 컴파일 · 테스트** — `unity recompile`, Editor.log에 `error CS` 없음, `run_tests`(Enemy · Pattern · ChartGen Core) 통과.

## QA 확인 포인트(game-qa-tester에 넘길 것)
- 곡 시작 전부터 적이 전부 서 있고, 균열 · 걸어 들어오기 · 팝인이 안 보인다. 보충은 화면 밖에서만 생긴다.
- 처치 직후 다음 상대(다수면 전원)가 **끝 자리 2.5~4m 안**에 이미 배치대로 서 있고, 둘째 · 셋째가 멀리서 달려오지 않는다.
- 1단계가 무대 바깥 띠에 서서 플레이어를 따라다니지 않는다. 플레이어가 다가오면 그 적만 비켜 선다.
- 다수 교전에서 바가 교전 적마다 뜨고 같이 줄며, 처치 때 각자 갈라질 때 걷힌다. 잔여가 남으면 같은 인원 잔여 패턴이 끼고 바가 이어진다.
- 사슬 · 실패 중에 2단계가 크게 흔들리지 않는다. 탐색 교전 · 튜토리얼(저작 자리)이 전과 같다.
