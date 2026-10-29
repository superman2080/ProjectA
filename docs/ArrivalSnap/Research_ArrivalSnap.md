# Research — 결투 도착 순간이동 (ArrivalSnap)

> 계기: `docs/DuelDistanceCurve/QA_ExchangeCurveDrive.md`가 범위 밖으로 남긴 두 건.
> ① 인수인계 보류가 도착 마감에 걸려 0.01초 만에 스냅(Pattern(6, 1, 8) 1.82m, Pattern(1, 4, 7) 1.25m)
> ② Pattern(6, 7, 3, 4) — 도착이 결정타 시작보다 늦어 0.24m 튐.
>
> 둘 다 `ExchangeCurveDrive` 이전부터 있던 경로다. 아래 측정은 그 QA의 실행 1 프레임 기록
> (BattleScene · Dreamer_Lv10 · 오토플레이 · 15,017프레임)을 다시 읽은 것이다.

---

## 0. 결론 요약

| | 증상 | 원인 | 빈도(실행 1) |
|---|---|---|---|
| **A** | 다음 상대에게 가는 이동이 **한 프레임**에 끝난다 | 출발(직전 액션 정착)이 도착 마감보다 늦다 → 이동 창 0 → `ScheduleMove(0.01초)` | 0.65~5.65m, **7회** |
| **B** | 정지 예산(추가 칼질)이 있는 패턴은 도착 직후 튄다 | 도착 마감이 정지 예산 F를 모른다 → 결정타가 F만큼 먼저 시작해 **미끄러지며 휘두르다가**, 도착 순간 커브가 그만큼 앞선 값으로 붙는다 | F > 0인 패턴마다(현재 템플릿 1개) |

A가 훨씬 크고 잦다. B는 **"결정타 시작 시각"이 두 곳에서 다른 식으로 계산되는** 문제다.

---

## 1. 이동이 정해지는 경로

### 1-1. 도착 마감 (`EnemyDirector.BindReservation` :1681~1705 → `BuildDuelPlan` :1496)

```
arriveTime = 적 공격 클립 시작(없으면 impact)
if (IsMash || HasExchange)  arriveTime = min(arriveTime, firstNodeTime)
arriveTime = min(arriveTime, max(impact − PlayerSwingLead, firstNodeTime))
-- BuildDuelPlan --
if (커브 있음)  playerArriveTime = min(playerArriveTime, impact + DuelCurveStartTime)
playerArriveTime = min(latest, departTime + 거리/cruiseSpeed + playerArriveSlack)   // ResolvePlayerArrival
```

### 1-2. 출발 (`EnemyDirector` :1710 · `PlayerCombatMover.ShouldDeferHandover` :101)

```
departTime = clamp(ActionSettleTime, now, arriveTime)      // 디렉터가 '계산'에 쓰는 출발
mover: Time.time < ActionSettleTime 이거나 직전 커브가 꼬리를 그리는 중이면 보류
       단 Time.time >= PlayerArriveTime이면 보류 해제 → ApplyPlan
ApplyPlan: ScheduleMove(target, max(PlayerArriveTime − Time.time, 0.01))
```

- `ActionSettleTime = recoveryEndTime = actionEndTime + recoveryHoldDuration`. 플레이어 프리팹의 `recoveryHoldDuration`은 **0**이라 **= 직전 결정타 트림 끝**이다.
- 직전 커브의 꼬리(임팩트 이후 키 — 관통 등)도 보류 사유다(`IsCurveDriving`).

## 2. A — 이동 창이 0이 되는 스냅

### 2-1. 메커니즘

`출발(정착 또는 커브 꼬리 끝) ≥ 도착 마감`이면:

1. 디렉터: `departTime = arriveTime` → 이동 창 0. `ResolvePlayerArrival`의 `depart + 거리/cruise`도 마감 이상이라 그대로 마감.
2. 무버: 정착까지 보류 → 그 사이 마감이 지남 → `Time.time >= PlayerArriveTime`로 보류 해제 → **0.01초짜리 이동 = 한 프레임 스냅.**

코드가 이 상황을 **의도된 양보**로 적고 있다 — `BindReservation` :1708 "도착 마감은 못 넘긴다(칼이 맞는 시각이 우선). 여유가 없으면 departTime == arriveTime이 되어 이동 창이 0이 된다." 즉 지금 설계는 **"직전 동작을 끝까지 보여 준다" > "이동을 보여 준다"**이고, 둘이 충돌하면 이동이 0으로 접힌다.

### 2-2. 실측 (실행 1, 한 프레임 이동 0.15m 초과 중 `moving`이 그 프레임에 끝난 것)

| 시각 | 다음 패턴 | 스냅 | 간격(앞→뒤) | 비고 |
|---|---|---|---|---|
| 14.74 | PatternBlock(1, 4) | **1.41m** + 0.26 | 2.67 → 1.00 | 결정타(패링)가 **이미 시작한 뒤**(헤드 −0.22)에 도착 |
| 15.29 | Pattern(1, 4, 7) | **1.25m** | 0.50 → 1.75 | QA 보고 건 |
| 16.72 | (커브 없음) | **1.25m** + 0.25 | 0.80 → −0.32 | |
| 21.29 | Pattern(3, 4, 5) | **1.56m** | 3.56 → 2.00 | |
| 23.90 | Pattern(4, 3, 1, 5, 7) | 0.65m | 3.53 → 4.00 | 직전 결정타 헤드 +0.07(꼬리 구동 중) |
| 26.36 | PatternBlock(1, 4) | **5.65m** + 1.35 | 7.99 → 1.00 | 패링이 이미 시작한 뒤(헤드 −0.22) 도착 |
| 28.78 | Pattern(6, 1, 8) | **1.82m** | 3.81 → 2.00 | QA 보고 건, 직전 결정타 헤드 +0.11 |

- PatternBlock(방어 패턴)은 마감이 **적 공격 클립 시작**과 커브 첫 키(−0.231) 중 이른 쪽인데, 패링 클립 스팬(0.230)과 거의 같아 **패링을 휘두르면서 미끄러지다가** 스냅한다. 가장 큰 5.65m가 여기서 났다.
- 23.90·28.78은 스냅 프레임에 직전 결정타 헤드가 `+0.07`·`+0.11` — **직전 커브 꼬리(임팩트 이후 구간)가 보류 사유**였을 가능성이 높다. 나머지는 정착(트림 끝)이 사유로 보인다. ⚠ 기록에 `ActionSettleTime`이 없어 **사유 분해는 추정**이다(Plan 전 계측 필요 — §5).
- 참고: 25.44~25.55의 연속 대이동(프레임당 0.2~1.07m, 5m → −5m)은 **스냅이 아니라 Pattern(4, 3, 1, 5, 7)의 커브가 그렇게 저작된 것**이다(0.1초에 10m 관통). 의도인지 저작 확인 대상.

### 2-3. 왜 창이 모자라나

다음 패턴의 도착 마감은 임팩트보다 **0.23~1.0초 앞**이다(첫 노드 · 커브 첫 키 · 스윙 리드 중 이른 것). 직전 정착은 직전 임팩트 **뒤** 트림 꼬리만큼이다. 엔트리 간격이 그 합보다 짧으면 창이 음수다. 채보가 촘촘할수록(입력 간격 최소 0.4초) 흔하다.

여기에 **거리가 창과 무관하게 정해진다**는 것이 겹친다 — 다음 상대 후보는 `AssignStandby`가 `clamp(cruiseSpeed × 창 + 기준 간격, standbyDistance 2.5, standbyMaxDistance 4)`에 세운다. 창이 0이어도 **최소 2.5m 밖**에 서 있으므로, 창이 0인 교전은 구조적으로 1.5m 이상 스냅한다(표의 1.25~1.82m가 그 범위다). 또 그 창은 **지금** 패턴의 것으로 다음 패턴을 추정한 값이다(§11-2 "다음 패턴의 창은 지정 시점에 모른다").

## 3. B — 도착 마감이 정지 예산을 모른다

- 결정타 실제 시작: `CharacterActionPlayer.pendingScheduleStart = max(impact − F − authored, firstNode)` (:1017), `F = 추가 칼질 수 × HitStopDirector.HitStopDuration`.
- 도착 마감: `impact − PlayerSwingLead`(= `authored`, F 없음) 와 `impact + DuelCurveStartTime`(F 없음).
- → **F만큼 도착이 결정타 시작보다 늦다.** 그 F 동안 결정타가 재생되는데 무버는 아직 `moving`이라 커브가 안 돌고(이동 보간이 주인), 도착 순간 커브는 헤드 기준 `−authored + F`쯤의 값으로 붙어 그 차이만큼 튄다.
- Pattern(6, 7, 3, 4): 추가 칼질 1개(0.692) × 0.1초 = **F 0.1초**, 스팬 0.654 → QA 측정 0.24m.
- 근본: **"결정타가 언제 시작하는가"를 두 클래스가 각자 계산한다**(`CharacterActionPlayer`는 F 포함, `EnemyDirector`·`Pattern.PlayerSwingLead`는 미포함). 커브 시각 ↔ 실시간 변환도 같은 문제다 — 커브 키 `rel`이 실제로 오는 시각은 `impact − F + rel`(결정타 이전 시계 정의상)인데 `BuildDuelPlan`은 `impact + rel`로 쓴다.

## 4. 고칠 수 있는 방향 (Plan에서 고를 것)

### A
1. **(추천) 최소 이동 창을 보장한다** — 출발을 `min(정착, 마감 − 필요 이동 시간)`으로 당긴다. 필요 시간 = `거리 / 최대 대시 속도`(새 노브 1개, 예: 8 m/s). 직전 결정타의 **트림 꼬리·커브 꼬리를 잘라** 이동에 준다. 대가: 마무리 동작·관통 꼬리가 짧아진다(지금은 이동이 통째로 사라지는 쪽으로 대가를 치르고 있다).
   - 디렉터의 `departTime`과 무버의 보류 해제가 **같은 값**을 봐야 한다(지금도 둘이 따로 계산한다 — 한쪽만 고치면 도착 속도와 수렴 로코모션(`convergeUntil`)이 어긋난다).
2. **창이 짧으면 가까운 후보를 고른다** — `AssignStandby`의 하한(2.5m)을 창에 맞춰 내린다. A-1과 같이 쓰면 자르는 양이 준다. 단독으로는 창 0을 못 없앤다(0m는 이미 겹침).
3. 스냅 대신 **Quickshift 대시를 강제** — 로코모션이 있어도 0.01초면 안 보인다. 창이 생겨야 의미가 있어 1의 부속이다.

### B
- **결정타 시작 시각의 출처를 하나로** — `CharacterActionPlayer`가 `pendingScheduleStart`와 같은 식으로 "이 템플릿·임팩트·첫 노드에서의 결정타 시작"을 공개하고, `EnemyDirector`의 스윙 리드 마감과 커브 마감이 그것(커브는 `시작 + authored + rel`)을 쓴다. `EnemyDirector`는 이미 `playerActionPlayer` 참조가 있다(:1710). 새 노브 0개.

## 5. Plan 전에 확인할 것

- A의 보류 사유 분해: 스냅마다 `ActionSettleTime`·`IsCurveDriving`·`PlayerArriveTime`·직전/다음 패턴을 한 줄로 찍는 계측(`logDuelCurve` 확장)으로 정착 vs 커브 꼬리 비율을 잰다 — A-1에서 무엇을 자를지(트림 꼬리만? 커브 꼬리도?)가 이것으로 정해진다.
- 최대 대시 속도 후보값: 스냅 거리 분포(1.25~5.65m)와 창 분포로 잡는다.
- Pattern(4, 3, 1, 5, 7)의 0.1초 10m 관통이 저작 의도인지.
