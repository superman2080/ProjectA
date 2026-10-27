# Research — 고른 분포 + 다음 상대 대기 (SpreadAndStandby)

> 요청 1: 대기·후방 두 겹(플레이어 기준 궤도)을 없애고, 적이 **무대 전체에 고르게** 서게 한다.
> 요청 2: 패턴이 끝난 뒤 플레이어 이동 거리가 최대한 짧도록, **패턴이 끝날 자리 근처로 가장 가까운 적이 미리 와 있게** 한다.

## 1. 지금 구조

### 1-1. 배회 = 플레이어 기준 두 겹 궤도 (`EnemyDirector.cs`)
| 위치 | 하는 일 |
|---|---|
| `standoffDistance`(8) · `engageDistance`(5) · `engageSlotCount`(3) (121~133) | 후방·대기 거리와 대기 자리 수 |
| `engageRing` (552) + `RefreshEngageRing` (894) | 패턴마다(`BindReservation`) 플레이어에 가장 가까운 3명을 대기로 뽑는다 |
| `TickWander` (1152) / `ApplyWanderRing` (1193) | 대기·후방을 나눠 `EnemyRing.PickOrbitSlot(player, …)`로 **플레이어 둘레** 슬롯을 매 프레임 준다 |
| `orbitPhase`·`orbitDirection`·`orbitReverseAt`·`orbitSpeed`·`orbitReverseInterval`·`orbitJitter` | 궤도 회전·반전·개체별 오프셋 |
| `WanderSpeedFor` (1214) | 자리가 멀면 빨라진다(docs/WanderCatchUp, 상한 5 m/s, 빠르면 `Run`) |
| `ResolveMaxAlive` (850) | 동시 인원 하한 = 교전 + `engageSlotCount` |
| `EnemyDirector.Gizmos.cs` 28~42 | 두 겹 원과 대기 여부 색 |
| `EnemyRing.PickOrbitSlot` (`Core/EnemyRing.cs` 232) + 테스트 5개 (`EnemyRingTests.cs` 295~350) | 궤도 슬롯 계산 |
| `PatternChartWindow.Loop.cs` 77 `AssumedEngageSlots` | 툴이 런타임 하한을 복제한 값 |

**슬롯이 플레이어를 따라다닌다** — 그래서 플레이어가 대시하면 적 전체가 우르르 따라오고, 무대 원의 반대편은 비어 있다. "고르게"와 정면으로 충돌하는 지점이 이것 하나다.

### 1-2. 첫 자리(스폰)는 이미 무대 전체다
`SpawnIntoStage`(1023)는 `EnemyRing.PickStagePosition`(무대 원 안 후보 중 기존 적과 가장 먼 곳)으로 자리를 잡는다. 그런데 다음 프레임부터 `TickWander`가 플레이어 둘레 궤도로 끌고 가서 그 분포가 사라진다.

### 1-3. 다음 상대 선택 = 창이 거리를 정한다 (`TakeTargetForWindow`, 1261)
```
desired = cruiseSpeed × 창 / playerShare + duelDistance   (min 2m ~ 무대 지름)
→ EnemyRing.PickTargetByDistance(후보, 플레이어, desired)
```
§11-2의 "속도감의 심장" — 창이 길면 **일부러 먼 적**을 고른다. 요청 2("이동 거리 최소")와 **정반대 규칙**이다.

- 후보 필터: `HasPendingAction`(기습 예약) · `SpawnWarping`(등장 중) 제외.
- `PickTargetByDistance(…, desired: 0)`이면 그대로 **가장 가까운 적**이 된다 — 코어 함수 재사용 가능.
- 다수 교전(`AssignEngageFormation` 1705)도 같은 함수로 나머지 인원을 채운다.

### 1-4. 다음 상대는 지금 패턴이 끝나야 정해진다 (§11-1)
`BindReservation`(1540)은 이 패턴이 판정 대상이 되는 순간에 상대를 정한다. 지금 패턴이 처치로 끝나면 새 상대를, 아니면 같은 상대를 쓴다. 그래서 **"다음 상대"를 미리 확정할 수는 없다**. 다만 **"처치되면 다음 상대가 될 후보"**는 미리 움직여 둘 수 있다 — 처치가 안 되면 그 후보는 그냥 그 자리에 서 있으면 된다(다음 패턴도 끝 자리가 거의 같다).

### 1-5. 패턴이 끝나는 자리는 계획 시점에 이미 안다
`BuildDuelPlan`(1360)이 `plan.EnemyPosition`·`plan.Axis`를 정하고, 플레이어는 그 뒤 거리 커브(§11-9)로 움직인다. 커브 끝 키 값이 최종 간격이므로:
```
끝 자리 = plan.EnemyPosition − plan.Axis × DuelDistanceOf(template, +∞)
```
커브가 음수로 끝나면(관통) 적 뒤편이 되고, 커브가 없으면 도착 자리 그대로다. **새 계산 없이** 기존 함수로 나온다.

### 1-6. 미리 움직일 때 쓸 수 있는 경로
- `EnemyView.SetWander(target, speed)` — 배회 경로라 `Destination`을 안 바꾼다(§11-1의 함정을 안 밟는다). 따라잡기 속도(`WanderSpeedFor`)·`Run` 전환이 그대로 따라온다. 패턴 하나(p50 ≈1.3초) 동안 5 m/s면 무대 반경(8m)의 대부분을 온다.
- `ScheduleMove`는 쓰면 안 된다(`Destination`이 바뀌어 결투 계획이 오염된다).

### 1-7. 이격·기습과의 관계
- `TickSeparation`(2374)은 `IsIdle`인 적을 플레이어–상대 캡슐(반경 `separationRadius` 1m) 밖으로 민다. 대기 자리가 캡슐 안이면 매 프레임 밀리고 다시 걸어 들어와 떨린다 → **자리를 정할 때 캡슐 밖으로 뺀다**(`KeepOutOfDuelLane`과 같은 식, `EnemyRing.SeparationPush`).
- `PickIdleAmbusher`(633)는 `ring` 전체에서 기습자를 고른다. 미리 와 있는 후보가 기습자로 뽑히면 그 자리를 떠난다 → 후보는 기습 후보에서 뺀다.
- 고정 자리(홈)도 플레이어가 지나가면 캡슐 안에 들 수 있다 → 배회 목표에 같은 캡슐 회피를 건다.

## 2. 제약 · 결과

- **§11-2의 속도감 규칙이 폐기된다.** 창이 길어도 가까운 적을 고르므로 긴 창에서는 플레이어가 **짧게 움직이고 오래 서 있다**. 그 빈 시간은 `CharacterActionPlayer.OnIdleWindow`로 나가므로 **기습(§11-8) 빈도가 오른다**(유일한 제동은 `cooldown` 3초). `cruiseSpeed`는 `ResolvePlayerArrival`(도착 속도)에서 계속 쓰이므로 남는다.
- **`minTargetDistance`(2m)** — "너무 가까우면 제자리 난타"를 막던 하한이라 요청과 충돌한다. 대기 후보는 끝 자리에서 `standbyDistance`만큼 떨어져 서므로 하한이 따로 필요 없다.
- **동시 인원 하한**(`ResolveMaxAlive`)의 근거였던 "대기 링이 얇아진다"가 사라진다 → 하한은 교전 인원 + 대기 후보 1명.
- **`PickOrbitSlot`**은 이 배회 하나만 쓴다 → 함수·테스트를 같이 지운다.
- **튜토리얼**(`TutorialDirector` 168)은 디렉터 컴포넌트를 꺼서 배회를 막는다 — 홈 방식에서도 그대로 유효하다(주석만 바뀐다).
- **"고르게"의 구현**: 인원 N이 바뀔 때마다(교전 진입·처치·보충·대기 후보 지정) 무대 원 안에 **해바라기 배치**(Vogel 나선: 반경 `R·√((i+0.5)/N)`, 각도 `i × 137.5°`) N점을 만들고, 적마다 가장 가까운 빈 점을 잡는다. 결정적이고 반발 계산이 없다. 매 프레임 다시 짜지 않으므로 서로 자리를 바꾸며 가로지르지 않는다.
- 정지해 서 있으면 죽은 그림이라, **홈 주위를 작은 원으로 천천히 돈다**(기존 `orbitPhase`·`orbitJitter` 재사용, 반경만 새 노브).
