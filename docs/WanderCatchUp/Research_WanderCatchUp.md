# Research — 배회 따라잡기 (WanderCatchUp)

> 증상: 대기·후방 적들이 서 있는 위치가 이상하다 — 자기 겹(대기 5m / 후방 8m)에 서 있지 않고 엉뚱한 곳에 남아 있다.
> 요청: 배회 중 자기 자리에서 멀면 더 빠르게 이동해 빨리 그 자리로 가게 한다.

## 1. 관련 코드

| 위치 | 역할 |
|---|---|
| `EnemyDirector.TickWander` (`EnemyDirector.cs` ~1140) | 매 프레임 교전 중이 아닌 적을 대기(`engageRing` 소속)·후방으로 나눠 `ApplyWanderRing` 호출 |
| `EnemyDirector.ApplyWanderRing` (~1181) | `EnemyRing.PickOrbitSlot`로 슬롯을 계산해 `view.SetWander(slot, wanderSpeed)` — **속도는 상수 하나** |
| `EnemyDirector.wanderSpeed` (137) | 1.3 m/s. 툴팁: "걷기 클립 실측 1.297 m/s와 같아야 발이 안 미끄러진다" |
| `EnemyView.SetWander` / `TickWander` (`EnemyView.cs` 453 / 516) | 슬롯 쪽으로 `min(wanderSpeed × dt, distance)`만큼 직선 이동. 실제 변위를 자기 로컬로 바꿔 `Walk` 4방향 블렌드(`MoveX`/`MoveY`)에 넣고, `WalkSpeed` 배속 = 실제 속도 ÷ `walkClipSpeed`(1.297), 상한 `maxWalkSpeedScale`(1.8) |
| `EnemyView.TickGaze` (697) | `moving`이 아니면 매 프레임 플레이어를 바라본다 — 배회는 `moving`을 안 켜므로 **배회 중에는 언제나 플레이어를 보며 옆/뒷걸음**이다 |
| `EnemyView.Update` (~1277) | 순서: `TickWander` → `TickUpperBody` → `TickGaze` |
| `EnemyView.moveStateName` = `"Run"`, `moveSpeed` = 3 m/s | 결투 접근(`ScheduleMove`) 전용 로코모션. 배속 파라미터가 없다(배속 1 고정) |
| `EnemyDirector.cruiseSpeed` | 4.5 m/s — 플레이어가 무대를 가로지르는 체감 속도 |

## 2. 원인

슬롯은 **플레이어 위치 기준**(`PickOrbitSlot(player, …)`)이라 플레이어가 움직이면 슬롯이 그대로 따라 움직인다. 그런데 적이 슬롯을 쫓는 속도는 **1.3 m/s 고정**이다.

1. **플레이어 이동**: 플레이어는 `cruiseSpeed` 4.5 m/s로 무대를 가로지른다(§11-2). 슬롯도 4.5 m/s로 움직이는데 적은 1.3 m/s라 **한 번의 대시마다 수 m씩 뒤처지고**, 다음 대시가 오기 전에 못 따라잡는다. 결과적으로 적들이 겹(원) 위가 아니라 **플레이어가 지나온 쪽에 뭉쳐** 남는다.
2. **겹 재배정**: 대기 멤버는 `BindReservation`마다 `RefreshEngageRing`로 다시 뽑히고, 슬롯 인덱스는 리스트 순서라 멤버·인원이 바뀌면 **슬롯 자체가 원주 반대편으로 바뀔 수 있다**. 대기 ↔ 후방 이동도 3m 거리 차가 있다. 1.3 m/s면 반 바퀴(5m 원 기준 ~15m)에 10초 이상 걸린다.
3. **처치·보충**: 인원이 줄면 `count`가 바뀌어 모든 슬롯 각도가 다시 분배된다 — 2와 같은 결.

즉 "위치가 이상하다"는 **배치 계산이 틀린 것이 아니라 추종 속도가 목표 이동 속도보다 낮은 것**이다. 기즈모(`EnemyDirector.Gizmos` — 적 → `WanderTarget` 선)로 확인하면 선이 길게 늘어진 적이 그 증상이다.

## 3. 제약

- **발 미끄러짐**: 걷기 배속 상한 1.8 × 1.297 ≈ **2.33 m/s**까지만 `Walk`로 자연스럽다. 그 이상은 걷기 클립으로 표현 불가 → 빠른 이동에는 `Run` 같은 다른 클립이 필요하다.
- **`Run`은 전진 단일 클립**이다. 지금 배회는 플레이어를 바라보며(`TickGaze`) 4방향 블렌드로 걷는데, 달릴 때도 플레이어를 보면 **옆으로 달리는 전진 클립 = 게걸음 미끄러짐**이 된다 → 달리는 동안은 **진행 방향을 바라봐야** 하고 `TickGaze`가 그 프레임엔 물러나야 한다.
- **`Run` 클립의 실측 속도를 모른다** — 배속 파라미터도 없다. 배속을 몰지 않으면 달리기 속도와 실제 이동 속도가 다를 때 미끄러진다. (`Walk`와 같은 방식으로 Speed Multiplier 파라미터를 붙이거나 실측값에 이동 속도를 맞춰야 한다.)
- **`ScheduleMove`를 쓰면 안 된다** — `SetWander` 주석: `moving`이 켜지면 `Destination`이 배회 목적지가 되어 결투 계획이 그 자리로 잡힌다(§11-1). 빨라지는 것도 배회 경로(`TickWander`) 안에서 해야 한다.
- **히스테리시스 관용구**: Idle↔Walk가 이미 enter/exit 두 임계값으로 깜빡임을 막는다. Walk↔Run도 같은 방식이어야 경계에서 떨지 않는다.
- **상체 마스크(§11-7)**: `walkingNow`일 때만 켠다. 달리는 동안은 `Run` 단일 클립이라 마스크를 끄는 것이 맞다(§11-7 "Run은 단일 클립이라 켜지 않는다").
- **이격(§11-2 `TickSeparation`)**은 `IsIdle`인 적을 `LateUpdate`에서 민다. 배회 속도가 올라가도 그 경로는 그대로다.
- 데드존 금지(`TickWander` 주석) — 속도를 거리 함수로 바꿔도 "항상 조금씩 따라간다"는 유지해야 한다.
