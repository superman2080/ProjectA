# Plan — 배회 따라잡기 (WanderCatchUp)

근거: `Research_WanderCatchUp.md`. 원인은 배치 계산이 아니라 **추종 속도(1.3 m/s 고정) < 슬롯 이동 속도(플레이어 대시 4.5 m/s, 겹 재배정)**다.

## 설계

### 속도 = 자리까지 거리의 함수 (`EnemyDirector`)
```
speed = wanderSpeed + catchUpGain × max(0, distance − catchUpStartDistance)
speed = min(speed, maxWanderSpeed)
```
- `distance` = 적 → 슬롯 평면 거리. 디렉터가 슬롯을 계산하는 그 자리(`ApplyWanderRing`)에서 같이 잰다 — `SetWander(slot, speed)` 시그니처는 그대로다.
- 가까우면(`≤ catchUpStartDistance`) 지금과 똑같이 1.3 m/s → **평소 배회 회귀 0**.
- 멀수록 비례로 빨라지고, 가까워지면 저절로 느려진다(비례 추종이라 별도 상태·감속 코드가 없다). `TickWander`의 `min(travel, distance)`가 그대로라 넘어가지 않고, 데드존도 생기지 않는다.

| 노브(신규, `EnemyDirector` Wander 헤더) | 기본값 | 뜻 |
|---|---|---|
| `catchUpStartDistance` | 1.0 m | 이 거리까지는 평소 걷기 속도 |
| `catchUpGain` | 1.5 /s | 넘친 거리 1m당 더하는 속도(= 따라잡기 시상수 약 0.67초) |
| `maxWanderSpeed` | 5.0 m/s | 상한. 플레이어 `cruiseSpeed`(4.5)보다 커야 대시를 따라잡는다 |

### 빠를 때는 달린다 (`EnemyView`)
걷기 클립은 배속 1.8 상한 ≈ 2.33 m/s까지만 자연스럽다. 그 위는 `Walk`로 표현 불가라 **`Run`(이미 있는 `moveStateName`)으로 넘긴다** — 새 애니메이터 스테이트 0개.

- **판정은 이미 있는 `smoothedSpeed` 하나**로 한다(새 측정 없음). Idle↔Walk와 같은 **히스테리시스 두 임계값**: `runEnterSpeed`(기본 2.6) / `runExitSpeed`(기본 2.0). 상태는 `runningNow` bool 하나 추가.
- **달리는 동안은 진행 방향을 본다.** `Run`은 전진 단일 클립이라 플레이어를 보며 달리면 게걸음 미끄러짐이 된다. `TickWander`가 회전을 진행 방향으로 `RotateTowards`(기존 `gazeTurnSpeed` 재사용)하고, `TickGaze`는 `runningNow`면 물러난다. 달리기가 끝나면 `TickGaze`가 다시 플레이어를 돌아본다(기존 동작).
- **블렌드·상체 마스크**: 달리는 동안 `SetUpperBody(false)`(§11-7 — Run은 단일 클립이라 켜지 않는다). 블렌드 파라미터는 건드리지 않는다(Run 스테이트가 안 읽는다).
- **달리기 배속**: `runSpeedParam`(기본 `"RunSpeed"`) + `runClipSpeed`(실측값)로 `Walk`와 같은 방식(실제 속도 ÷ 클립 속도, 상하한 클램프). **⚠ 애니메이터 `Run` 스테이트에 Speed Multiplier 파라미터가 없으면** 파라미터를 추가해야 하고, 이것이 **결투 접근(`ScheduleMove`)의 `Run`에도 걸린다** → 결투 접근 경로에서는 배속을 1로 되돌려 둔다(`ApplyLocomotion`). 파라미터 이름이 비거나 애니메이터에 없으면 배속을 몰지 않는다(배선 누락 규율 — 미끄러짐만 남고 동작은 성립).
- **`StopWander`·`ResetState`**에서 `runningNow`와 달리기 배속을 되돌린다(풀 반납 함정 §11-8과 같은 결).

### 건드리지 않는 것
- `PickOrbitSlot`·겹 배정·슬롯 인덱스 규칙 — 자리는 맞게 계산되고 있다.
- `ScheduleMove`/`Destination` — 배회는 여전히 그 경로를 안 탄다(§11-1).
- 이격(`TickSeparation`) · 기습 후보 판정 — `IsIdle` 술어가 그대로다.

## 단계

- [x] Step 1: `EnemyDirector` — 노브 3개 추가, `ApplyWanderRing`에서 거리 기반 속도 계산 후 `SetWander(slot, speed)`.
- [x] Step 2: `Run` 클립 실측 속도 확인(루트 이동 m/s) + 애니메이터 `Run` 스테이트 Speed Multiplier 파라미터 유무 확인. 없으면 `RunSpeed` float 파라미터 추가·연결(기본 1). → 실측 3.44 m/s, 파라미터 없음 → `RunSpeed` 추가 · Run 스테이트에 연결 완료.
- [x] Step 3: `EnemyView` — `runEnterSpeed`/`runExitSpeed`/`runSpeedParam`/`runClipSpeed` 노브, `runningNow` 히스테리시스, `TickWander`에서 Walk/Run 선택·배속·진행 방향 회전·상체 마스크 해제.
- [x] Step 4: `EnemyView.TickGaze`가 `runningNow`면 물러나고, `StopWander`/`ResetState`/`ApplyLocomotion`(결투 접근)에서 달리기 상태·배속 원복.
- [ ] Step 5: 기즈모 확인 — 플레이 중 적 → `WanderTarget` 선이 대시 뒤 1초 안팎으로 짧아지는지, Walk↔Run 깜빡임이 없는지, 결투 접근 `Run`이 예전 속도로 재생되는지.
- [x] Step 6: CLAUDE.md §11-6(또는 §11-7) 배회 항목에 "멀면 달려서 따라잡는다" 규칙 반영.

## 확정
- 상한 `maxWanderSpeed` = **5 m/s**.
- **대기·후방 모두** 같은 규칙으로 달린다.
