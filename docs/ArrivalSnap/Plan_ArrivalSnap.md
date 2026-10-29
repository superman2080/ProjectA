# Plan — 결투 도착 순간이동 (ArrivalSnap)

근거: `Research_ArrivalSnap.md`

## 목표

- **A**: 다음 상대에게 가는 이동이 한 프레임 스냅으로 접히지 않게 한다 — 이동 창을 **최소 0.1초** 보장하고, 모자라는 만큼 **직전 결정타의 마무리(트림 꼬리)와 거리 커브 꼬리를 자른다**.
- **B**: "결정타가 언제 시작하는가"의 출처를 하나로 모아, 정지 예산 F가 있는 패턴에서도 도착이 결정타 시작 전에 끝나게 한다.

## 결정

- **D-1. 우선순위를 바꾼다**: 지금은 "직전 동작 끝까지" > "이동"(코드 주석이 의도로 적어 둔 양보)이다. 이제 **도착 마감 − 0.1초**가 출발의 상한이다. 정착(`ActionSettleTime`)이 그보다 이르면 예전과 같다(회귀 0).
- **D-2. 노브 하나**: `EnemyDirector.minTravelWindow`(기본·씬 값 0.1초). 0이면 예전 동작.
- **D-3. 자를 수 없는 바닥이 있다** — 직전 결정타의 **임팩트 + 히트스톱**(`CharacterActionPlayer.EarliestCutTime`). 그 전에 끊으면 칼이 안 지나갔는데 몸이 갈라진다(§6·§11-3). 바닥이 상한보다 늦으면 창이 0.1초보다 짧아지는 것을 감수한다(그 경우만 예전처럼 짧은 이동).
- **D-4. 커브 꼬리는 '이미 지나친 뒤'에만 자른다** — 꼬리가 관통 중(지금 간격과 끝 간격의 부호가 다름)이면 끝까지 기다린다. 관통 전에 끊으면 축은 이미 뒤집혔는데(§11-9 `DuelCurveEndsBehind`) 몸은 앞쪽이라 **적을 뚫고 되돌아간다**.
- **D-5. 출발 시각의 출처는 디렉터 하나**: `DuelPlan`에 `PlayerLatestDepartTime`을 싣고, 무버·액션 플레이어가 둘 다 `min(지금 정착 시각, PlayerLatestDepartTime)`을 본다. 정착은 히트스톱이 뒤로 밀 수 있어 매 프레임 다시 읽는 지금 규율을 유지한다(상한만 덧씌운다).
- **D-6. 결정타 시작 시각은 `CharacterActionPlayer`가 계산한다**(F를 아는 유일한 곳). `EnemyDirector`의 스윙 리드 마감과 커브 첫 키 마감이 그것을 쓴다. 새 노브 0개.

## 단계

- [x] **Step 1 — 결정타 시작 시각 단일 출처 (B)**
  - `CharacterActionPlayer.ResolveFinalStart(Pattern template, float impactTime, float firstNodeTime)` 공개: 역할에 맞는 슬롯(`template.Attacker`)으로 `max(impact − F − AuthoredImpactSpan, firstNode)`. 슬롯이 비면 `NaN`.
  - `SchedulePendingSuccess`가 이 함수로 `pendingScheduleStart`를 구한다(식이 한 곳에만 남는다).
  - `CharacterActionPlayer.CurveRelToWorld(Pattern, impact, firstNode, rel)` = `ResolveFinalStart + AuthoredImpactSpan + rel` (= 결정타 이전 시계 `PendingDuelCurveTime`의 역함수). 슬롯이 비면 `impact + rel`(예전 식).
  - `EnemyDirector.BindReservation` :1705의 `impact − PlayerSwingLead` → `ResolveFinalStart`. `BuildDuelPlan` :1512의 `impact + DuelCurveStartTime` → `CurveRelToWorld(…, DuelCurveStartTime)`. `playerActionPlayer`가 null이면 예전 식으로 폴백.
  - `Pattern.PlayerSwingLead`는 다른 사용처가 없으면 삭제, 있으면 주석에 "F 미포함 — 도착 마감에 쓰지 말 것".

- [x] **Step 2 — 최소 이동 창 (A, 디렉터)**
  - `EnemyDirector`에 `[SerializeField] float minTravelWindow = 0.1f` (툴팁: D-1·D-3).
  - `BindReservation`의 출발 계산을 `BuildDuelPlan` 안으로 옮겨 **최종 `playerArriveTime`이 정해진 뒤에** 계산한다(지금은 커브 마감으로 도착이 당겨지기 전에 출발을 정해 창이 음수가 될 수 있다):
    - `latestDepart = max(playerArriveTime − minTravelWindow, EarliestCutTime, now)` (단 `≤ playerArriveTime`)
    - `departTime = clamp(ActionSettleTime, now, latestDepart)`
  - `DuelPlan`에 `PlayerLatestDepartTime` 추가. `ResolvePlayerArrival`·`AssignStandby` 창은 새 `departTime`을 쓴다(창 ≥ 0.1).
  - :1708의 "여유가 없으면 departTime == arriveTime이 되어 이동 창이 0이 된다" 주석을 새 규칙으로 고친다.

- [x] **Step 3 — 자를 수 없는 바닥 (D-3)**
  - `CharacterActionPlayer.EarliestCutTime`: 정렬 결정타가 재생 중이거나 예약돼 있고 임팩트가 미래면 `그 임팩트 + HitStopDuration`, 정지 중이면 `hitStopReleaseTime`과의 max, 그 외 `−∞`.

- [x] **Step 4 — 무버 출발 (A)**
  - `ShouldDeferHandover`: `Time.time < min(ActionSettleTime, plan.PlayerLatestDepartTime)`이면 보류.
  - 커브 꼬리 보류(`IsCurveDriving`)는 `Time.time < plan.PlayerLatestDepartTime` **또는** 관통 중(`sign(DuelGapAt(지금)) ≠ sign(DuelGapAt(끝))`)일 때만(D-4).
  - 도착 마감 우선 규칙(`Time.time >= PlayerArriveTime`이면 보류 해제)은 그대로 둔다(D-3의 예외 경로).

- [x] **Step 5 — 액션 플레이어 출발 (A)**
  - `Update` :513의 수렴 계획 해제 조건을 `Time.time >= min(recoveryEndTime, plan.PlayerLatestDepartTime)`로.
  - 해제 순간 직전 결정타가 아직 트림 안이면(`Time.time < actionEndTime`) **트림을 지금으로 자른다**: `actionEndTime = recoveryEndTime = Time.time` → 같은 프레임의 기존 트림 끝 래치가 배속 복원·`RaiseSwingEnded`를 하고, `convergeUntil` 동안 웨이트를 내려 대시가 보인다. 새 상태 필드 0개(기존 래치 재사용).
  - ⚠ 정지 중(`hitStopped`)에는 자르지 않는다 — Step 3의 바닥이 그 경우를 이미 막지만 이중 가드.

- [x] **Step 6 — 진단 로그**
  - `PlayerCombatMover.logDuelCurve`가 켜져 있으면 출발 때 한 줄: `출발 사유(정착/상한/마감)`, 이동 창, 거리, 잘라낸 트림·커브 꼬리 길이. Research §5의 사유 분해를 이 로그로 확인한다.

- [x] **Step 7 — 문서**
  - CLAUDE.md §11-2(출발은 직전 애니메이션이 마무리된 뒤 → 상한), §6(트림 끝 복귀 — 출발이 자를 수 있음), §11-9(커브 꼬리 보류 예외), `docs/!Guides/Guide_ChartPlayback.md`에 노브 한 줄.

- [x] **Step 8 — QA (`game-qa-tester`)**
  - Research §2-2 표의 7건(같은 채보·오토플레이)에서 한 프레임 스냅이 사라지고 이동 창 ≥ 0.1초인지.
  - 잘린 결정타가 **임팩트·히트스톱 뒤에** 잘렸는지(절단·사망 정렬 불변).
  - 관통 꼬리 패턴(커브 끝이 음수)이 관통 전에 끊기지 않는지.
  - Pattern(6, 7, 3, 4): 도착 ≤ 결정타 시작, 도착 순간 튐 0.
  - `minTravelWindow = 0`이면 예전 동작과 같은지(회귀 스위치).

## 범위 밖

- 창이 짧을 때 다음 상대 후보를 더 가까이 세우는 것(`AssignStandby` 하한) — 자르는 양을 줄이는 보조책. 이번 결과를 보고 판단한다.
- Pattern(4, 3, 1, 5, 7)의 0.1초 10m 관통 커브 — 저작 확인 대상.

## 구현 노트 (Plan과 달라진 점)

- `EarliestCutTime`은 **재생 중인** 정렬 결정타만 본다. 예약(`hasPending`)은 출발 시점에 거의 언제나 *다음* 패턴의 것이라 넣으면 바닥이 다음 임팩트로 올라가 아무것도 안 잘린다. 같은 이유로 `CutForDeparture`의 가드도 `hasPending`이 아니라 `exchangeActive`만 본다.
- 관통 중 대기(D-4)는 무버만 안다 — 그 경우 액션 플레이어는 상한에서 대시를 먼저 건다(드문 알려진 한계, CLAUDE.md §11-2에 기록).
- `Pattern.PlayerSwingLead`는 `playerActionPlayer`가 없을 때의 폴백으로만 남았다.
- 가이드 반영 위치: `docs/!Guides/Guide_ChartPlayback.md` 필드 표 아래 한 줄.
- **D-4 철회(QA BUG-6)**: 관통 중이면 상한을 넘어 기다리는 규칙을 지웠다. 그러다 다음 마감에 걸려 스냅이 났고(0.48m·1.05m), 전제부터 틀렸다 — 축이 뒤집히는 것은 같은 상대가 살아남았을 때뿐이고 그때 다음 자리는 커브가 향하던 뒤쪽이라, 관통 도중 출발은 같은 방향으로 이어 가는 이동이다. QA 의견-3(적 몸 안 출발)도 같이 사라진다. `IsMidPassThrough` 삭제.
- **바닥은 매 프레임 다시 읽는다(QA BUG-1')**: 계획 시점의 `EarliestCutTime`은 정지가 실제로 걸리는 프레임을 몰라 한 프레임 이르다. 무버(`ShouldDeferHandover`)와 액션 플레이어(`DepartTimeOf`)가 지금 값을 다시 본다(마감은 예외 없이 이긴다).
