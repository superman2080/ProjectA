# Plan — 고른 분포 + 다음 상대 대기 (SpreadAndStandby)

근거: `Research_SpreadAndStandby.md`.

## 설계

### A. 대기·후방 두 겹 삭제 → 무대 전체 고정 자리(홈)
- **홈 배치**: 교전 중이 아닌 적 N명에게 무대 원 안 해바라기 배치(Vogel 나선) N점을 나눠 준다. 새 코어 함수 `EnemyRing.SpreadSlots(count, center, radius)` 하나(asmdef·테스트).
  - 반경은 `stageRadius − homeEdgeMargin`(신규, 기본 1m) — 가장자리에 붙으면 배경 프롭과 겹친다.
- **다시 짜는 시점은 인원(멤버)이 바뀔 때뿐이다** — 교전 진입·복귀·처치·보충·대기 후보 지정/해제. 매 프레임 다시 짜면 서로 자리를 바꾸며 가로지른다.
  - 배정은 **가까운 순 탐욕 매칭**(점마다 가장 가까운 미배정 적). 10명 남짓이라 O(N²)로 충분하다.
- **홈 주위 소폭 배회**: 목표 = 홈 + 반경 `homeDriftRadius`(신규, 기본 0.75m) 원 위의 점, 각도 = `orbitPhase + JitterOf(view)`. 기존 궤도 회전·반전 노브(`orbitSpeed`·`orbitReverseInterval`·`orbitJitter`)를 그대로 쓴다.
- **캡슐 회피**: 목표가 플레이어–상대 통로 안이면 `KeepOutOfDuelLane`으로 뺀다(이격과 싸워 떨지 않게). 새 식 0개.
- 이동 속도는 지금 그대로 `WanderSpeedFor`(멀면 달린다, docs/WanderCatchUp).

### B. 다음 상대 대기(standby)
- **지정 시점**: `BindReservation`에서 결투 계획을 세운 직후. 그 계획에서 **이 패턴이 끝날 플레이어 자리**를 구한다:
  `끝 자리 = plan.EnemyPosition − plan.Axis × DuelDistanceOf(template, +∞)` (커브 끝 키, 없으면 상수 간격).
- **누구를**: 교전 중이 아니고 기습 예약·등장 중이 아닌 적 중 **끝 자리에 가장 가까운 적** (`PickTargetByDistance(…, desired: 0)` 재사용). 대기 후보는 한 명(`standbyOpponent`)이고 홈 배치 인원에서 빠진다.
- **어디로**: `끝 자리 + (후보 쪽 방향) × 대기 거리`(아래 확정 3 — 2.5~4m). 후보가 원래 있던 쪽으로 서므로 이동이 가장 짧다. 계획된 통로(`plan.PlayerPosition`–`plan.EnemyPosition`) 캡슐 밖으로 빼고 무대 안으로 클램프한다.
- **이동**: `SetWander(자리, WanderSpeedFor)` — 배회 경로라 `Destination`을 안 건드린다(§11-1).
- **다음 패턴에서**: 상대가 비었으면(처치) **대기 후보를 그대로 상대로 쓴다**. 상대가 살아 있으면(사슬·실패) 후보는 그 자리에 계속 서 있고, 이번 패턴의 끝 자리로 다시 지정된다(대개 같은 적).
- **후보가 무효가 되면**(처치되지 않고 기습자로 뽑히거나, 풀 반납) 비우고 다음 `BindReservation`에서 다시 뽑는다.
- **기습 후보에서 뺀다**(`CollectAmbushCandidates`) — 와 있던 적이 기습하러 떠나면 대기가 무의미해진다.

### C. 표적 선택 — 창이 아니라 거리 최소
- `TakeTargetForWindow` → **대기 후보가 있으면 그것, 없으면 플레이어에 가장 가까운 적**. 이름은 `TakeNearestTarget`으로 바꾼다(창을 안 본다).
- 삭제: `desired` 계산, `minTargetDistance`.
- 다수 교전의 나머지 인원도 같은 함수(가까운 순).
- **⚠ §11-2의 속도감 규칙이 폐기된다** — 긴 창에서 플레이어가 짧게 움직이고 오래 선다. 그 빈 시간이 기습 창으로 나가 **기습 빈도가 오른다**(제동은 `DodgeDirector.cooldown`).

### D. 삭제 목록
- `EnemyDirector`: `standoffDistance` · `engageDistance` · `engageSlotCount` · `engageRing` · `engageScratch` · `RefreshEngageRing` · `ApplyWanderRing` · `innerScratch`/`outerScratch` · `minTargetDistance`, 반납 경로의 `engageRing.Remove`.
- `ResolveMaxAlive` 하한: 교전 + `engageSlotCount` → 교전 + 1(대기 후보).
- `EnemyRing.PickOrbitSlot` + 테스트 5개.
- `PatternChartWindow.Loop.cs` `AssumedEngageSlots` → 1로 바꾸고 이름·주석을 대기 후보로.
- `EnemyDirector.Gizmos.cs`: 두 겹 원 → 홈 점·대기 자리·끝 자리 표시.

### 건드리지 않는 것
- `cruiseSpeed`·`ResolvePlayerArrival` — 플레이어 도착 속도는 그대로다.
- `BuildDuelPlan`·축·거리 커브·`EngageSlots` — 교전이 시작된 뒤는 한 줄도 안 바뀐다.
- 스폰 자리(`PickStagePosition`) — 등장 뒤 홈 배정이 자리를 다시 준다.
- `TickSeparation`·`IsIdle`·`EnemyView` — 대기 후보도 배회 경로라 술어가 그대로다.

## 단계

- [x] Step 1: `EnemyRing.SpreadSlots` + 테스트(점 수 · 전부 원 안 · 최소 간격 · 결정적).
- [x] Step 2: `EnemyDirector` 홈 배치 — 멤버 변경 감지(더티 플래그) → 슬롯 재생성·탐욕 배정, `TickWander`를 홈 + 소폭 원 + 캡슐 회피로 교체. 두 겹 관련 필드·메서드 삭제.
- [x] Step 3: 대기 후보 — `BindReservation`에서 끝 자리 계산·후보 지정·이동, 무효화 처리(반납·기습 지정), 기습 후보 제외.
- [x] Step 4: 표적 선택 교체(`TakeNearestTarget`), `minTargetDistance` 삭제, `ResolveMaxAlive` 하한 수정.
- [x] Step 5: `PickOrbitSlot`·테스트 삭제, 툴 상수(`PatternChartWindow.Loop.cs`)·`TutorialDirector` 주석·기즈모 정리.
- [x] Step 6: 컴파일 + EditMode 테스트(`EnemyRingTests`). → 컴파일 에러 0, 34/34 통과.
- [ ] Step 7: 플레이 확인 — 적이 무대 전체에 퍼져 있는지, 처치 직후 다음 적이 이미 옆(≈2.5m)에 있는지, 긴 창에서 기습이 너무 잦지 않은지.
- [x] Step 8: CLAUDE.md §11-2(표적 선택)·§11-6(세 단계 거리)·§11-8(기습 후보) 갱신, `docs/CombatLegibility`에 폐기 표시(`WanderCatchUp`의 따라잡기 속도는 그대로 쓰인다).

## 확정
1. `standbyDistance` = **2.5m**(하한).
2. 홈 주위 **소폭 배회**(`homeDriftRadius` 0.75m).
3. **짧게라도 달리게 한다** — 대기 거리를 창에 비례해 늘린다:
   `거리 = clamp(cruiseSpeed × 창 + 결투 간격, standbyDistance, standbyMaxDistance(4m))`.
   - ⚠ **다음 패턴의 창은 지정 시점에 모른다**(다음 패턴은 아직 큐에 없다). 그래서 **지금 패턴의 창**(`arriveTime − departTime`)을 대신 쓴다 — 리듬은 국소적으로 비슷하다는 가정이고, 틀려도 상한 4m가 오차를 묶는다.
   - 다음 패턴의 창이 실제로 더 짧으면 `ResolvePlayerArrival`이 그만큼 빨리 달리게 한다(기존 동작).
