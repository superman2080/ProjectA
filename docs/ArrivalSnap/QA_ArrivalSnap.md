# QA_ArrivalSnap

- 대상 Plan: `docs/ArrivalSnap/Plan_ArrivalSnap.md` (근거 `Research_ArrivalSnap.md`)
- 검증일: 2026-10-29 · Unity 6000.3.11f1 · 플레이 중 리컴파일 없음(두 실행 모두 일시정지 상태로 진입해 훅을 건 뒤 재개)
- 씬: **BattleScene**(판정 윈도우 0.05 / 0.10), 채보: `debugChart` = Dreamer_Lv10, `StageMode.Loop`, 오토플레이(`debugAutoPerfect`) — Research 실행 1과 같은 조건
- 플레이 중 런타임에서만 켠 것: `PatternHandler.debugInputEnabled`·`debugAutoPerfect`, `PlayerCombatMover.logDuelCurve`, (실행 B만) `EnemyDirector.minTravelWindow = 0`

## 검증 방법

| 실행 | `minTravelWindow` | 범위 | 프레임 |
|---|---|---|---|
| **A** | 0.1(코드 기본값 — 씬 YAML에는 아직 직렬화 항목이 없다) | 곡 전체 0 ~ 126.9초 | 9,852 |
| **B** (회귀 스위치) | **0** | 0 ~ 93.2초(Research 7건 구간 포함, 이후 중단) | 6,985 |

- `Application.onBeforeRender` 훅으로 매 프레임 기록: `Time.time` · 커브 주인 · 축 위 간격 · `moving` · 이동 길이(`moveEnd − moveStart`) · 플레이어 x/z · `actionEndTime`/`recoveryEndTime` · `hitStopped` · Attack 레이어 웨이트 · `PlayingImpactAlignTime` · 두 커브 시계.
- 이벤트: `[DuelDepart]`/`[DuelCurve]` 로그를 `Application.logMessageReceived`로 시각과 함께 수집. **이동 시작**(`moveStart`가 바뀐 프레임)과 **잘림**(`actionEndTime`이 지금으로 당겨진 프레임)을 훅이 직접 판정했다. 잘림 프레임에서는 `Time.time ≥ PlayingImpactAlignTime + HitStopDuration`(바닥 이후인지)도 같이 기록했다.
- "한 프레임 스냅"의 판정: 이동 길이가 0.05초 미만인 이동(= `ScheduleMove(0.01)`)이 0.15m를 넘게 옮긴 경우. 0.1초 안팎의 짧은 이동은 마지막 프레임에 0.2m대가 찍혀도 4~6프레임에 걸친 이동이라 스냅으로 세지 않았다.

## Plan 대조

| Step | 상태 | 근거(파일:줄 · 확인 내용) |
|---|---|---|
| 1. `ResolveFinalStart` 공개 | 완료 | `CharacterActionPlayer.cs` `ResolveFinalStart(Pattern, float, float)` — 역할별 슬롯, 슬롯 비면 NaN |
| 1. `SchedulePendingSuccess`가 같은 식 | 완료 | `pendingScheduleStart = FinalStartOf(…)`, 식은 `FinalStartOf` 한 곳 |
| 1. `CurveRelToWorld` | 완료 | 슬롯 비면 `impact + rel` |
| 1. `BindReservation` 스윙 리드 마감 / `BuildDuelPlan` 커브 마감 | 완료 | `EnemyDirector.cs` `ResolveFinalStart`·`CurveRelToWorld` 사용, `playerActionPlayer` null이면 예전 식 |
| 1. `Pattern.PlayerSwingLead` 주석 | **누락** | `Pattern.cs:302-317` 주석이 여전히 "**결투 도착 마감이 이 값을 읽어야 한다**"라고 말한다. Plan은 "F 미포함 — 도착 마감에 쓰지 말 것" 주석을 요구 → BUG-5 |
| 2. `minTravelWindow` 0.1 + 툴팁 | 완료 | `EnemyDirector.cs:191-195`. 씬 YAML에는 항목 없음(씬 미저장) — 런타임 값은 코드 기본값 0.1로 확인 |
| 2. 출발 계산을 최종 도착 마감 뒤로 | 완료 | `BuildDuelPlan`에서 `departTime = min(departTime, ResolveDepart(playerArriveTime))` |
| 2. `PlayerLatestDepartTime` · `AssignStandby` 창 | 완료 | `DuelPlan` 필드, `AssignStandby(r, plan, arriveTime − plan.PlayerDepartTime)` |
| 2. :1708 주석 갱신 | 완료 | "출발 시각은 BuildDuelPlan이 최종 도착 마감을 정한 뒤에 잰다" |
| 3. `EarliestCutTime` | 완료(구현 노트대로 재생 중인 결정타만) | 정지 중이면 `hitStopReleaseTime`과의 max |
| 4. `ShouldDeferHandover` 상한 · 관통 중 대기 · 마감 우선 유지 | 완료 | `PlayerCombatMover.cs:101-140` |
| 5. `DepartTimeOf` · `CutForDeparture` · 정지 중 가드 | 완료(동작 결함 있음) | 정지 해제와의 실행 순서 때문에 가드가 잘림을 **영영** 건너뛰는 경우가 있다 → BUG-1 |
| 6. 진단 로그 | 완료(분류 결함 있음) | `[DuelDepart]` 한 줄이 찍힌다. 다만 사유·잘린 길이가 대부분 틀리게 찍힌다 → BUG-2 |
| 7. CLAUDE.md §11-2 · Guide | 완료 | `CLAUDE.md:542-546`, `docs/!Guides/Guide_ChartPlayback.md:79` |
| 7. CLAUDE.md §6(트림 끝 복귀 — 출발이 자를 수 있음) · §11-9(커브 꼬리 보류 예외) | **누락** | git diff상 CLAUDE.md의 이번 변경은 §11-2 다섯 줄뿐. 내용은 §11-2에 몰려 있고 §6·§11-9 본문에는 없다 → BUG-5 |
| 범위 밖 변경 | 없음 | 변경 파일: `CharacterActionPlayer.cs`·`EnemyDirector.cs`·`PlayerCombatMover.cs`·CLAUDE.md·Guide |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 실행 A | 곡 전체에서 이동 길이 < 0.05초인 이동 수 | 0 (Plan 목표 A) | **Pass** — 이동 91회, 최소 0.075초. 0.01초 이동 **0회** |
| TC-02 | 경계 | 실행 A | Research §2-2 7건과 같은 자리(실행 시작 차이로 시각이 +0.3초쯤 밀림)의 이동 창 | 각 ≥ 0.1초 (Plan Step 8) | **Fail(경미)** — 0.093 / 0.091 / 0.093 / 0.094 / **0.144** / 0.089 / 0.086초. 6건이 0.1초에 한 프레임 모자람 → BUG-3 |
| TC-03 | 경계 | 실행 A | 전체 이동 창 분포 | ≥ 0.1초 (D-3 바닥 예외만 짧게) | **Fail(경미)** — 91회 중 36회가 0.075~0.098초. 전부 출발이 상한 직후 첫 프레임이라 생긴 프레임 양자화 → BUG-3 |
| TC-04 | 정상 | 실행 A | `[DuelDepart]` 사유 분포 | 정착/상한/마감 분해(Plan Step 6, Research §5) | **Fail** — 로그상 정착 83 · 상한 6 · 마감 0. 그러나 실제로 트림이 잘린 출발 25회가 전부 "정착 · 잘린 마무리 0.000s"로 찍혔다 → BUG-2. 실측 분해: 트림 잘림 25회(잘린 길이 0.002~1.208초, 중앙 0.424초), 잘려야 했는데 안 잘림 6회(BUG-1), 마감 0회 |
| TC-05 | 실패 경로 보호 | 실행 A | 잘림이 일어난 25프레임에서 `Time.time ≥ 직전 결정타 임팩트 + HitStopDuration`, `hitStopped` | 25/25 바닥 이후 · 정지 중 0 (D-3) | **Pass** — 25/25 바닥 이후, 정지 중 잘림 0 |
| TC-06 | 경계 | 실행 A | 정지 해제 프레임과 상한이 겹치는 출발 | 정지 해제 뒤 트림이 잘리고 Attack 웨이트가 내려간다 (Step 5) | **Fail** → BUG-1 (6/6건) |
| TC-07 | 회귀 | 실행 A, 관통 꼬리 템플릿 (6, 1, 8)·(6, 7, 3, 4)·(4, 3, 1, 5, 7) | 이 템플릿이 커브 주인인 상태에서 출발한 15회의 직전 프레임 간격 | 관통 전(간격 > 0, 끝은 음수)에 떠나지 않는다 (D-4) | **Pass** — 12회가 간격 −0.29 ~ −5.00(이미 지나침). 2회(25.45·83.46)는 그 패턴의 결정타가 재생되기 전의 이동(헤드 시계 NaN — 관통 꼬리와 무관). 단 1회(69.36)는 간격 +0.003 → 다음 프레임 음수인 **정확히 적 중심**에서 떠났다 → 의견-2 |
| TC-08 | 회귀(B) | 실행 A, Pattern(6, 7, 3, 4) | 7회: 이동 끝 시각 vs 결정타 시작, 도착 뒤 첫 프레임 변위 | 도착 ≤ 결정타 시작, 튐 0 | **Pass** — 7/7 도착 ≤ 시작(여유 0.004~0.69초). 도착 뒤 첫 프레임 변위 0 / 0.028 / 0 / 0.061 / 0 / 0 / 0.030m(예전 0.24m). 0.03~0.06m는 결정타 시작과 같은 프레임의 커브 진행분 |
| TC-09 | 회귀 스위치 | 실행 B (`minTravelWindow = 0`) | 0.01초 이동 수와 시각 | 예전과 같이 스냅이 난다 (D-2) | **Pass(위치)** — 93초 동안 0.01초 이동 21회. Research 7건과 같은 자리(15.21 Block 1.56m · 15.75 (1, 4, 7) 1.25m · 17.18 1.50m · 21.74 (3, 4, 5) 1.56m · 24.48 (4, 3, 1, 5, 7) 0.28m · 26.81 Block 2.24m · 29.24 (6, 1, 8) 1.56m)에서 모두 재현. `[DuelDepart]` 마감 21회 |
| TC-10 | 회귀 스위치 | 실행 B | 애니메이션 쪽 | 예전 동작(트림 안 자름) | **Fail(경미)** — 마감 출발 4회에서 트림이 잘렸다(예: 29.237 Pattern(6, 1, 8) 1.225초) → BUG-4 |
| TC-11 | 정상 | 실행 A | 잘린 순간 레이어·base 상태 (15.142에 일시정지해 확인) | 공격 레이어가 내려가고 대시가 보인다 (Plan Step 5) | **부분** — base `Quickshift_F`는 걸려 있으나 Attack 레이어 웨이트가 이동 내내 0.76~0.88(이동 0.093초 안에 1.0 → 0.88) → 의견-1 |
| TC-12 | 정상 | 정적 | 칼날 트레일 · 히트스톱 가드 | 잘림이 바닥 뒤라 메인 히트스톱 · `swingActive` 가드에 영향 없음, 트레일은 클립 이벤트라 클립이 계속 재생되면 꺼짐 이벤트도 온다 | **Pass(정적)** — `RaiseSwingEnded`는 바닥(임팩트 + 정지) 뒤에만 불린다(TC-05). 트레일 화면 확인은 **미실행** |
| TC-13 | 정상 | 정적 | 절단 · 사망 · 카메라 정렬 | 임팩트 시각(`Deadline + ImpactOffset`)을 바꾸는 코드가 없다 | **Pass(정적)** — diff에 `Deadline`·`ImpactTime` 계산 변경 없음. 잘림이 전부 바닥 이후(TC-05) |

## 버그

### BUG-1: 상한이 히트스톱 해제와 같은 프레임에 오면 트림이 영영 안 잘린다 — 마무리 클립이 웨이트 1로 덮인 채 이동한다
- 심각도: Minor (연출 · Plan Step 5 동작 위반). 판정·정렬에는 영향 없음
- 재현율: 6/6 (실행 A에서 상한 출발로 분류된 6건 전부)
- 환경: BattleScene, Dreamer_Lv10 Loop, 오토플레이, `minTravelWindow` 0.1
- 재현 스텝:
  1. BattleScene 플레이, 디버그 입력 마스터와 자동 Perfect를 켠다.
  2. Pattern(6, 1, 8)의 직전 패턴이 끝나 Pattern(6, 1, 8)의 출발 상한이 직전 결정타의 `임팩트 + HitStopDuration`(바닥)에 걸리는 엔트리를 기다린다(실행 A t 29.095).
  3. 그 프레임의 `CharacterActionPlayer` 상태(`actionEndTime`, Attack 레이어 웨이트)를 본다.
- 기대 결과: 출발 순간 트림 끝이 지금으로 당겨지고(`CutForDeparture`) 웨이트가 내려가 대시가 보인다. 근거: Plan Step 5, CLAUDE.md §11-2 "정착이 그보다 늦으면 마무리를 자르고 떠난다".
- 실제 결과: t 29.095 `[DuelDepart] Pattern(6, 1, 8) 출발(상한) — 창 0.086s, 거리 1.87m, 잘린 마무리 1.287s`인데 `actionEndTime`이 30.382 그대로(1.287초 남음), Attack 웨이트가 이동 내내 **1.00**. 1.87m를 0.086초에 미끄러지는 동안 직전 결정타의 마무리 클립이 그대로 보이고, 남은 1.287초도 계속 재생된다. 6건 모두 직전 프레임 `hitStopped = True`.

  | 시각 | 다음 패턴 | 남은 트림 | 이동 중 Attack 웨이트 |
  |---|---|---|---|
  | 29.095 | Pattern(6, 1, 8) | 1.287s | 1.00 |
  | 53.490 | Pattern(6, 1, 8) | 0.021s | 0.89~1.00 |
  | 60.290 | Pattern(8, 5, 2, 1) | 0.040s | 0.94~1.00 |
  | 67.473 | Pattern(6, 7, 3, 4) | 0.027s | 0.96~1.00 |
  | 87.891 | Pattern(6, 1, 8) | 0.285s | 1.00 |
  | 121.088 | Pattern(6, 1, 8) | 0.033s | 0.94~1.00 |
- 증거: 프레임 기록 `29.0805 … hitStopped True` → `29.0954 … moving True, actionEndTime 30.3821, w 1.000`. 실행 A의 잘림 25건은 전부 `hitStopped=False`이고, 안 잘린 6건은 전부 직전 프레임 정지 중이었다.
- 추정 원인(코드로 확인): `CharacterActionPlayer.Update`에서 수렴 계획 해제 블록(:514-520)이 정지 해제 블록(:524-530)보다 **먼저** 돈다. 상한 = 바닥 = `임팩트 + HitStopDuration` ≈ `hitStopReleaseTime`인 프레임에는 해제 블록이 `CutForDeparture`를 부를 때 아직 `hitStopped == true`라 가드에서 return하고, 같은 줄에서 `pendingConvergePlan = null`로 계획을 소비한다. 그 뒤 같은 Update에서 정지가 풀리지만 다시 자를 기회가 없다. (67.473 건은 출발 프레임에도 `hitStopped True`였다 — `EarliestCutTime`은 계획 시점의 `임팩트 + 정지`로 굳지만 실제 해제 시각은 정지가 걸린 프레임에 따라 조금 늦다.)

### BUG-2: `[DuelDepart]` 로그가 잘린 출발을 "정착 · 잘린 마무리 0.000s"로 찍는다
- 심각도: Minor (진단 — Plan Step 6의 목적인 사유 분해를 이 로그로 할 수 없다)
- 재현율: 25/25 (실행 A에서 실제로 트림이 잘린 출발 전부)
- 환경: 실행 A
- 재현 스텝: 1. `logDuelCurve`를 켜고 곡을 돌린다. 2. 트림이 잘리는 출발(예: t 15.076 PatternBlock(1, 4))의 `[DuelDepart]` 줄을 본다.
- 기대 결과: `출발(상한)`, `잘린 마무리 0.507s` (Plan Step 6 "출발 사유(정착/상한/마감) … 잘라낸 트림 길이").
- 실제 결과: `[DuelDepart] PatternBlock(1, 4) 출발(정착) — 창 0.093s, 거리 1.56m, 잘린 마무리 0.000s`. 같은 프레임에 훅이 잡은 잘림은 `CUT trimLeft=0.507`.
- 추정 원인(코드로 확인): `LogDeparture`가 `actionPlayer.ActionSettleTime`(= `recoveryEndTime`)을 읽는데, 같은 프레임에 `CharacterActionPlayer.Update`가 먼저 돌아 `CutForDeparture`로 그 값을 이미 지금으로 당겨 놓았다. 실행 순서에 따라 사유가 갈린다(상한으로 찍힌 6건은 거꾸로 잘림이 안 된 BUG-1 건이다).

### BUG-3: 이동 창이 0.1초보다 한 프레임 짧다 (36/91)
- 심각도: Trivial
- 재현율: 실행 A 이동 91회 중 36회(0.075~0.098초)
- 환경: 실행 A, 에디터 프레임 간격 약 0.012~0.02초
- 재현 스텝: 1. 실행 A 조건으로 곡을 돌린다. 2. 상한에 걸려 출발한 이동의 `moveEnd − moveStart`를 본다.
- 기대 결과: ≥ 0.1초. 근거: Plan 목표 A "이동 창을 최소 0.1초 보장", Step 8.
- 실제 결과: 출발이 `Time.time ≥ PlayerLatestDepartTime`을 처음 만족한 프레임에 일어나 창이 `0.1 − (그 프레임의 넘침)`이 된다. 바닥(D-3) 때문에 짧아진 경우와 구분되지 않는다.
- 추정 원인: 프레임 양자화(코드로 확인 — 상한을 `PlayerArriveTime − minTravelWindow` 정확한 값으로 두고 비교한다).

### BUG-4: `minTravelWindow = 0`이 애니메이션까지는 예전으로 돌리지 않는다
- 심각도: Minor (회귀 스위치 불완전 — D-2)
- 재현율: 실행 B 마감 출발 21회 중 4회
- 환경: BattleScene, Dreamer_Lv10 Loop, 오토플레이, 플레이 중 `minTravelWindow = 0`(종료 후 원복)
- 재현 스텝: 1. 플레이 중 `EnemyDirector.minTravelWindow`를 0으로 바꾼다. 2. t ≈ 29.24 Pattern(6, 1, 8) 출발을 본다.
- 기대 결과: 예전 동작 — 위치는 마감에 스냅, 액션 플레이어는 트림을 자르지 않는다(예전 `Update`는 `Time.time >= PlayerDepartTime`에서 수렴만 걸었다). 근거: Plan D-2 "0이면 예전 동작", CLAUDE.md §11-2 "`minTravelWindow = 0`이면 예전 동작".
- 실제 결과: 위치는 예전과 같이 0.01초 스냅(1.56m)이지만, 같은 프레임에 `CUT trimLeft=1.225`가 일어나 직전 결정타의 마무리가 잘렸다.
- 추정 원인(코드로 확인): `DepartTimeOf`의 상한이 0일 때 `PlayerArriveTime`이 되고, 그 시각에 `CutForDeparture`가 무조건 불린다. 스위치가 상한만 끄고 잘림은 끄지 않는다.

### BUG-5: 문서 누락 2건
- 심각도: Trivial
- 재현율: 정적 확인
- 환경: `Assets/02. Scripts/Pattern/Pattern.cs:302-317`, `CLAUDE.md`
- 재현 스텝: 1. `Pattern.PlayerSwingLead` 주석을 읽는다. 2. CLAUDE.md §6(복귀 세 경로)과 §11-9(커브 꼬리 인수인계 보류)를 읽는다.
- 기대 결과: Plan Step 1 "주석에 'F 미포함 — 도착 마감에 쓰지 말 것'", Step 7 "§6(출발이 트림을 자를 수 있음) · §11-9(커브 꼬리 보류 예외)".
- 실제 결과: `PlayerSwingLead` 주석은 "결투 도착 마감이 이 값을 읽어야 한다"를 그대로 말한다(지금은 폴백 전용). §6·§11-9 본문은 바뀌지 않았고, 내용이 §11-2 하위 항목에만 있다.

## 의견 (근거 규칙 없음 — 판단은 구현 담당)

- **의견-1: 0.1초 창에서는 대시가 거의 안 보인다.** `blendOutDuration`이 플레이어 프리팹에서 0.3초(SmoothStep)라 0.09초 동안 Attack 웨이트가 1.0 → 0.78~0.88까지만 내려간다. 15.142 일시정지 시점: base `Quickshift_F`, Attack 레이어 `StabOnFloor` 웨이트 0.88. 화면은 "직전 공격 자세로 짧게 미끄러짐"이고 한 프레임 순간이동보다는 낫다. 캡처: `C:\Users\tw.kim\AppData\Local\Temp\claude\C--Unity-KatanaRush-BeatOverdrive\662d8af7-b494-49a2-bf57-bd0e26f4b899\scratchpad\qa_arrivalsnap_cut1.png`
- **의견-2: 먼 이동은 여전히 순간이동처럼 보인다.** 이동 시간은 0.1초가 됐지만 거리는 그대로라 26.667 PatternBlock(1, 4)는 5.39m를 0.089초에(약 60m/s) 간다. Plan 범위 밖으로 남긴 `AssignStandby` 하한 조정이 효과를 낼 자리다.
- **의견-3: 관통 판정이 적 중심 기준이다.** 69.359에 Pattern(6, 7, 3, 4)의 커브가 간격 +0.003 → 음수로 넘어가는 순간 출발했다 — D-4 식(부호)은 지켰지만 플레이어가 적 몸 한가운데서 떠난다. 몸 반경(`separationRadius` 1m)만큼 지나친 뒤로 잡을지 판단이 필요하다.

## 원복 · 부수 작업
- 스크린샷을 `capture_game_view`의 `save_path`로 저장했더니 프로젝트 안 `Assets/Temp/`(+`.meta`)가 생겼다. 파일은 스크래치패드로 옮기고 `AssetDatabase.DeleteAsset("Assets/Temp")`로 지웠다. 지금 `Assets/Temp*`는 없다.
- `minTravelWindow`: 실행 B에서 플레이 중에만 0 → 종료 후 0.1 확인(씬 오브젝트라 플레이 종료로 원복).
- `PlayerSettings.runInBackground`: 두 실행 모두 종료 후 `False` 확인, `ProjectSettings.asset` 미기록(수정 시각 2026-08-01).
- 씬 저장 안 함(BattleScene은 QA 이전부터 dirty, 파일 수정 시각 21:34:46 그대로). 에셋 수정 없음.
- 플레이 중 `run_tests`는 부르지 않았다. 진입 시 `ShouldRunBehaviour()` 어서트 7건과 사망·공격 클립 배속 상한 경고는 이전 QA와 같은 기존 로그다.
- 기록 원본: 스크래치패드의 `asA_rows.txt`·`asA_ev.txt`(실행 A), `asB_rows.txt`·`asB_ev.txt`(실행 B), 분석 스크립트 `as_analyze.py`·`uncut.py`.

## 확인하지 못한 것
- 실행 B는 93초에서 멈췄다(Research 7건 구간은 포함).
- 칼날 트레일 · 히트스톱 가드의 화면 확인은 하지 않았다(정적만, TC-12).
- 실패 경로(디버그 F3 Miss)에서의 출발·잘림은 보지 않았다 — 오토플레이만 돌렸다. 방어 패턴 첫 미스로 결정타가 취소된 경우는 `EarliestCutTime`이 −∞라 바닥이 없다(정적 — 그 경우 예전에도 정착이 이미 지나 있어 즉시 출발했다).
- Tutorial 씬(0.10 / 0.25)은 실행하지 않았다.

---

## 재검증 (BUG-1~5 수정 후, 2026-10-29)

- 같은 조건(BattleScene 0.05 / 0.10 · Dreamer_Lv10 Loop · 오토플레이). 두 실행 모두 일시정지로 진입해 훅을 건 뒤 재개했고 리컴파일은 없었다. 플레이 중 `run_tests`는 부르지 않았다. 의견 1~3은 이번 범위 밖이다.
  - **실행 C**: `minTravelWindow` 0.1, 곡 전체(0 ~ 126.9초, 9,847프레임)
  - **실행 D**: 플레이 중에만 `minTravelWindow = 0`, 0 ~ 75.7초(6,029프레임)
- 수정 내용(코드 확인):
  - `CutForDeparture(plan)`: `hitStopped` 대신 `Time.time < EarliestCutTime`(정지 중이면 해제 시각 포함), 그리고 `Time.time >= plan.PlayerArriveTime`이면 return.
  - `LastDepartureCut` / `LastDepartureCutTime` 추가.
  - `LatestDepart`가 `window + Time.deltaTime`을 뺀다.

| ID | 대상 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|
| RV-01 | BUG-1 | 실행 C, 직전 프레임이 정지 중인 상한 출발 6건 | 트림이 잘리고 Attack 웨이트가 내려간다 | **Fail(부분 해결)** — 4/6 해결, 2/6 남음 → 아래 BUG-1' |
| RV-02 | BUG-2 | 실행 C, 훅이 잡은 잘림 vs `[DuelDepart]` | 잘림 건수 = 로그 '상한' 건수, 잘린 길이 일치 | **Fail(부분 해결)** — 잘림 32건 전부 '상한' · 길이 일치(오차 0). 그러나 '상한' 로그가 34건이다. 남는 2건은 BUG-1'의 안 잘린 출발로, 로그에는 "잘린 마무리 0.041s / 0.292s"가 찍혔지만 실제로는 잘리지 않았다 |
| RV-03 | BUG-3 | 실행 C 이동 창 분포 | < 0.1초 비율 감소 | **Pass** — 90회 중 8회(예전 36/91). 내역: 0.01초 마감 스냅 2(RV-07) · 바닥(D-3)에 걸린 0.080 / 0.091 / 0.091초 3 · 0.098 / 0.099초 2 · 기타 1 |
| RV-04 | BUG-4 | 실행 D(`minTravelWindow = 0`) | 위치·애니메이션 모두 예전 동작 | **Pass** — 0.01초 스냅 16회가 Research 7건 자리 포함 같은 자리에서 재현됐고, 잘림은 **0회**. 예: 29.243 Pattern(6, 1, 8) 스냅 0.999m, 트림 끝 30.421 유지, Attack 웨이트 1.00. ⚠ 이 모드의 `[DuelDepart]` "출발(마감) — 잘린 마무리 0.536s"는 **잘린 길이가 아니라 남은 트림**이다(정착 시각 폴백). 표기만 헷갈린다(Trivial, 의견) |
| RV-05 | BUG-5 | 문서 대조 | Plan Step 1 · 7 | **Pass** — `Pattern.cs:306` "⚠ 정지 예산 F를 모른다 — 도착 마감에는 `CharacterActionPlayer.ResolveFinalStart`를 쓴다 … 액션 플레이어가 없을 때의 폴백", `CLAUDE.md:283`(§6 복귀) "다음 교전 출발이 상한에 걸리면 `CutForDeparture`가 트림 끝을 지금으로 당긴다", `CLAUDE.md:649`(§11-9 구동 구간) "임팩트 이후 꼬리는 출발 상한에 잘릴 수 있다 — 관통 중이면 안 자른다" |
| RV-06 | 회귀 | 실행 C, 잘림 32건 | 전부 임팩트 + 히트스톱 뒤, 정지 중 0 | **Pass** — 32/32 바닥 이후 |
| RV-07 | 회귀 | 실행 C, 0.01초 이동 | 0회 유지 | **Fail** — 2회. 둘 다 관통 꼬리 대기(D-4)가 도착 마감을 넘긴 경우 → 아래 BUG-6 |
| RV-08 | 회귀(B) | 실행 C, Pattern(6, 7, 3, 4) 7회 | 도착 ≤ 결정타 시작, 튐 0 | **Pass** — 7/7. 도착 뒤 첫 프레임 변위 0 ×6, 0.025m ×1 |

### BUG-1' (BUG-1 잔여): 출발 프레임에 아직 정지 중이면 여전히 트림이 안 잘린다
- 심각도: Minor (연출 · Plan Step 5)
- 재현율: 2/6. 히트스톱 해제와 겹친 상한 출발 6건 중, **출발 프레임에 `hitStopped`가 아직 참인 2건**이다.
- 환경: 실행 C
- 재현 스텝:
  1. BattleScene, 디버그 입력 마스터와 자동 Perfect를 켜고 Dreamer_Lv10을 끝까지 진행한다.
  2. t ≈ 87.91 Pattern(6, 1, 8) 출발(직전 PatternBlock(1, 4)의 임팩트 87.811)과 t ≈ 60.32 Pattern(8, 5, 2, 1) 출발(직전 임팩트 60.217)의 프레임을 본다.
- 기대 결과: 정지가 풀린 뒤 트림이 잘리고 웨이트가 내려간다. 근거: Plan Step 5, CLAUDE.md §11-2.
- 실제 결과:
  - 87.9129: `moving` 시작, `hitStopped True`, 트림 끝 88.204(0.292초 남음).
  - 87.937에 정지가 풀렸지만 잘리지 않았고 Attack 웨이트는 이동 내내 1.00이다.
  - 60.3235도 같다(0.041초 남음, 웨이트 0.96~1.00).
  - 두 건 모두 `[DuelDepart] 출발(상한) — 잘린 마무리 0.292s / 0.041s`로 찍혀 RV-02의 불일치 2건이 된다.
- 해결된 4건: 29.134 · 53.513 · 121.118 — 출발 프레임에는 정지가 이미 풀려 있었다. 나머지 하나에 해당하는 67.4 근처 출발은 이번 실행에서는 정착으로 떠났다.
- 추정 원인(코드로 확인):
  - 출발 상한의 바닥은 계획 시점에 `PlayingImpactAlignTime + HitStopDuration`으로 굳는다(87.911).
  - 실제 정지는 임팩트 **다음 프레임**에 걸려 `hitStopReleaseTime`이 그보다 한 프레임 늦다(87.93대).
  - 그 사이 프레임에 `DepartTimeOf`가 통과하면 `CutForDeparture`가 `Time.time < EarliestCutTime`(해제 시각)로 return한다.
  - 그런데 `pendingConvergePlan = null`로 계획은 이미 소비돼 다시 시도할 기회가 없다.
  - 무버는 같은 프레임에 출발하므로, 그 한 프레임은 캐릭터가 언 채로 이동이 시작된다.

### BUG-6: 관통 꼬리 대기(D-4)가 도착 마감을 넘기면 한 프레임 스냅이 남는다
- 심각도: Minor (연출 · Plan 목표 A)
- 재현율: 실행 C 2회 / 실행 A 0회. 같은 엔트리인데 실행마다 다르다 — 계획 시점의 도착 마감이 실행마다 달랐다.
- 환경: 실행 C
- 재현 스텝:
  1. 실행 C와 같은 조건으로 진행한다.
  2. Pattern(6, 7, 3, 4)의 결정타가 관통 꼬리(임팩트 기준 0 ~ 0.35초, 간격 1.0 → −0.6m)를 그리는 동안 다음 패턴 계획이 오는 엔트리를 본다(t 24.37 → Pattern(4, 3, 1, 5, 7), t 56.40 → Pattern(7, 4, 1)).
- 기대 결과: 이동 창 ≥ 0.1초. 근거: Plan 목표 A, Step 8 "Research 7건에서 한 프레임 스냅이 사라진다" — 24.37 건은 Research 표의 23.90 Pattern(4, 3, 1, 5, 7) 건과 같은 자리다.
- 실제 결과:
  - 24.367: 커브 헤드 0.084, 간격 +0.654(관통 중)라 상한을 넘어서도 보류했다. 도착 마감에서 풀려 `출발(마감) — 창 −0.012s`, 0.01초 이동으로 **0.48m 스냅**.
  - 56.398: 헤드 0.098, 간격 +0.592, `창 −0.004s`, **1.05m 스냅**.
- 증거: `asC_ev.txt`의 `[DuelDepart] … 출발(마감) … 커브 꼬리 구동 중 True`, 프레임 기록 `24.3547 … gap 0.65` → `24.3803 Pattern(4, 3, 1, 5, 7) moving, dur 0.010`.
- 추정 원인(추측 — 계획 쪽 값은 기록하지 않았다):
  - 디렉터가 도착 마감과 출발 상한을 계산할 때 **직전 커브의 관통 꼬리 대기를 모른다**. `ResolveDepart`는 트림 정착만 보고, `ResolvePlayerArrival`은 그 출발 + 이동 시간으로 마감을 당길 수 있다.
  - 무버는 D-4 때문에 그 마감까지 기다리다 마감 우선 규칙으로 풀린다.
  - CLAUDE.md §11-2는 이 경우를 "액션 플레이어는 대시를 먼저 건다(알려진 한계)"로만 적고 있고, 위치 스냅으로 끝나는 경로는 적혀 있지 않다.

### 재검증 원복
- `minTravelWindow`: 실행 D 종료 후 0.1 확인(씬 오브젝트 — 플레이 종료로 원복).
- `PlayerSettings.runInBackground`: 두 실행 모두 종료 후 `False`, `ProjectSettings.asset` 미기록.
- 씬 저장 안 함(QA 이전부터 dirty). 에셋 수정 없음. 스크린샷은 찍지 않았다. `Assets/Temp` 없음 확인.
- 기록 원본: 스크래치패드 `asC_rows.txt`·`asC_ev.txt`(실행 C), `asD_rows.txt`·`asD_ev.txt`(실행 D), 분석 `recheck.py`·`as_analyze.py`.

---

## 재검증 2 (BUG-1' · BUG-6 수정 후, 2026-10-29)

- **실행 E**: BattleScene(0.05 / 0.10) · Dreamer_Lv10 Loop · 오토플레이 · `minTravelWindow` 0.1, 곡 전체(0 ~ 126.9초, 10,210프레임).
  - 일시정지로 진입해 훅을 걸고 재개했다. 리컴파일 없음, 플레이 중 `run_tests` 없음. `minTravelWindow = 0` 회귀 스위치는 이번에 생략했다.
- 수정 내용(코드 확인):
  - `PlayerCombatMover.ShouldDeferHandover`가 매 프레임 `Time.time < EarliestCutTime`이면 보류한다(:110, 마감 검사가 그보다 먼저라 마감이 이긴다).
  - `CharacterActionPlayer.DepartTimeOf` = `min(max(출발, EarliestCutTime), PlayerArriveTime)`(:665-669).
  - `IsMidPassThrough`를 삭제했다. 커브 꼬리 보류는 `beforeLatest && IsCurveDriving()`로만 남는다.
  - `LogDeparture`는 마감 출발이면 잘린 마무리를 0으로 찍는다.
- 훅 추가: 이동이 시작될 때 직전 커브의 축·상대 위치와 비교해 **이동 벡터의 직전 축 성분**(`alongPrevAxis`, + = 관통 방향)과 **직선 경로가 직전 상대 자리에 가장 가까이 가는 거리**를 기록했다.

| ID | 대상 | 결과 |
|---|---|---|
| RV2-01 | BUG-1' — 히트스톱과 겹친 상한 출발 | **Pass** — 직전 프레임이 정지 중이던 상한 출발 5건이 전부 잘렸다: 29.152 (6, 1, 8) 1.269s · 60.334 (8, 5, 2, 1) 0.037s · 67.530 (6, 7, 3, 4) 0.025s · 87.932 (6, 1, 8) 0.288s · 121.141 (6, 1, 8) 0.022s. 이동 중 Attack 웨이트 0.82~0.88부터 내려간다(예전 안 잘린 건은 1.00 고정) |
| RV2-02 | BUG-1' — 로그 '상한' = 실제 잘림 | **Pass** — 상한 32 = 훅 잘림 32, 길이 불일치 0 |
| RV2-03 | BUG-1' — 언 채로 이동 시작 | **Pass** — `moving`이 켜진 프레임에 `hitStopped`가 참인 경우 **0회** |
| RV2-04 | BUG-6 — 마감 스냅 | **Pass** — 0.01초 이동 0회, `[DuelDepart]` 마감 0회, 한 프레임 스냅(0.15m 초과 + 그 프레임에 이동 종료) 0회. 이동 90회 최소 0.066초 |
| RV2-05 | BUG-6 — 관통 꼬리 도중 출발의 이동 방향 | **Pass(조건부)** — 아래 표. 살아 있는 적을 되돌아 가로지른 경우 0 |
| RV2-06 | 덤 — 마감 출발 로그 | **미실행(정적 Pass)** — 이번 실행에 마감 출발이 0회라 플레이로는 못 봤다. 코드는 `Time.time < plan.PlayerArriveTime`일 때만 잘린 값을 읽는다(`PlayerCombatMover.cs` `LogDeparture`) |
| RV2-07 | 회귀 — 잘림 시점 | **Pass** — 32/32가 임팩트 + 히트스톱 뒤 |
| RV2-08 | 회귀 — 이동 창 < 0.1초 | **Pass** — 5/90(0.066 / 0.075 / 0.078 / 0.080 / 0.087초). 5건 모두 바닥(D-3) 건이다. 넷(29.152 · 60.334 · 67.530 · 87.932)은 정지 해제를 기다렸다 — 해제를 매 프레임 기다리게 되면서 예전 0.080 → 0.066초처럼 조금 더 짧아졌다. 24.325(0.080초)는 직전 임팩트 24.221 + 정지 0.1 = 24.321까지 보류된 뒤 출발했다(상한 ≈ 24.29보다 2프레임 늦음) |
| RV2-09 | 회귀 — Pattern(6, 7, 3, 4) B | **Pass** — 7/7 도착 ≤ 결정타 시작. 도착 뒤 첫 프레임 변위 0 ×4 · 0.028 · 0.029 · 0.036m |

### RV2-05 상세 — 관통 꼬리 템플릿이 커브 주인일 때 출발한 이동

| 시각 | 직전 → 다음 | 직전 헤드 / 커브 끝 | 직전 간격 | 직전 축 성분 | 직전 상대 자리까지 최근접 |
|---|---|---|---|---|---|
| 24.325 | (6, 7, 3, 4) → (4, 3, 1, 5, 7) | 0.047 / 0.35 (**관통 전에 끊음**) | +0.815 | −0.78 (뒤로) | 0.81m (출발점이 최근접 — 멀어지는 이동) |
| 26.501 | (4, 3, 1, 5, 7) → PatternBlock(1, 4) | 0.112 / 0.35 | −5.006 | −0.59 | 4.43m |
| 69.360 | (6, 7, 3, 4) → (6, 5, 0, 7, 2) | 0.189 / 0.35 (**관통 도중**) | +0.167 | **+3.63 (관통 방향)** | 0.04m (관통을 이어 가며 그 자리를 지난다) |
| 84.684 | (4, 3, 1, 5, 7) → (4, 1) | 0.204 / 0.35 | −5.003 | −1.86 | 3.92m |
| 91.180 | (6, 7, 3, 4) → (4, 1) | 0.342 / 0.35 | −0.563 | −0.93 | 0.47m |
| 101.177 | (6, 7, 3, 4) → PatternBlock(1, 4) | 0.348 / 0.35 | −0.589 | −2.81 | 0.21m |
| 115.491 | (6, 7, 3, 4) → (4, 1) | 0.300 / 0.35 | −0.366 | −1.29 | 0.21m |
| 124.822 | (6, 7, 3, 4) → (7, 4) | 0.637(끝 지남) | −0.600 | +0.10 | 0.60m |

(커브 끝을 이미 지난 (6, 1, 8) 출발 4건은 생략 — 모두 간격 −1.5m에서 출발.)

- **살아 있는 적을 되돌아 가로지른 경우는 없다.** 이 채보의 관통 템플릿 엔트리 13개는 **전부 `killOnSuccess = true`**이고(채보 확인), 오토플레이라 모두 처치됐다. 그래서 위 이동의 "직전 상대 자리"는 이미 갈라진 시체 자리다.
- 되돌아가며 그 자리 0.21~0.47m 안을 지나는 이동이 3건(91.18 · 101.18 · 115.49) 있다. 그중 꼬리를 실제로 끊은 것은 115.49(끝 0.05초 전) 하나뿐이다. 나머지 둘은 꼬리를 거의 다 그린 뒤라 예전 코드에서도 같은 경로였을 것이다(추정).
- 다음 자리가 관통 방향인 것(69.36)과 반대인 것(24.33 · 91.18 · 101.18 · 115.49)이 섞여 있다. 수정 근거의 전제("축이 뒤집히는 건 같은 상대 생존 시뿐 — 그때 다음 자리는 관통 방향")는 **생존 시**에 대한 말이고, 처치 시에는 다음 상대가 어디에 있느냐가 방향을 정한다.
- 24.33은 관통을 시작하기 전(간격 +0.82)에 꼬리를 끊고 반대로 떠났다. 화면에서는 관통 동작이 나오지 않는다(D-4 철회의 대가 — 판단은 기획).
- ⚠ **확인하지 못한 것**: 같은 상대가 살아남는 관통(사슬 중간 `killOnSuccess = false`, 또는 실패)에서 축이 뒤집힌 뒤의 출발 방향. 이 채보에는 그런 엔트리가 없어 이번 실행으로는 만들 수 없었다. F3 강제 Miss로 관통 템플릿을 실패시키면 만들 수 있다(다음 검증 후보).

### 재검증 2 원복
- `minTravelWindow` 0.1 그대로(이번엔 바꾸지 않았다). `PlayerSettings.runInBackground` 종료 후 `False`, `ProjectSettings.asset` 미기록.
- 씬 저장 안 함(QA 이전부터 dirty, 파일 수정 시각 21:34:46 그대로). 에셋 수정 없음, 스크린샷 없음, `Assets/Temp` 없음.
- 기록 원본: 스크래치패드 `asE_rows.txt`·`asE_ev.txt`, 훅 `hookE.cs`.
