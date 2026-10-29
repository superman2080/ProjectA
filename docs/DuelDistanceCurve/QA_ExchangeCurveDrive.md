# QA_ExchangeCurveDrive

- 대상 Plan: `docs/DuelDistanceCurve/Plan_ExchangeCurveDrive.md` (근거 `Research_ExchangeCurveDrive.md`)
- 검증일: 2026-10-29 · Unity 6000.3.11f1 · 리컴파일: 플레이 중 없음(진입 전 컴파일 완료 상태)
- 씬: **BattleScene**(판정 윈도우 0.05 / 0.10), 채보: `ChartPlayer.debugChart` = `LinearHeleen … Dreamer … _Lv10`(89엔트리), `StageMode.Loop`
- 유닛테스트(EditMode 전체): **269 / 269 Pass**

## 검증 방법

- 플레이 2회. 두 번 모두 `PatternHandler.debugInputEnabled`·`debugAutoPerfect`, `PlayerCombatMover.logDuelCurve`를 **플레이 중 런타임에서만** 켰다.
- 프레임 단위 기록: `Application.onBeforeRender`에 람다를 걸어(Update·LateUpdate 이후) 매 프레임 `Time.time` · 커브 주인 · 축 위 간격(`dot(curveEnemyPosition − player, curveAxis)`) · `PendingDuelCurveTime` · `DuelCurveTime` · `moving`/`rolling` · 플레이어 x/z를 남겼다. 실행 1 = 15,017프레임(곡 전체), 실행 2 = 3,504프레임(44.8초에 목숨 0으로 곡 중단 — 강제 Miss로 피격 5회).
- 실행 2의 실패 경로: 같은 훅에서 판정 대상의 첫 노드 예정 0.18초 전 `DebugForceInput(Miss)` (PatternBlock 전부, Pattern(8, 5, 2, 1)은 짝수 번째). 합 구간 구르기는 `PlayerCombatMover.RollArc(현재 상대 위치, 60°, 0.25초)`를 직접 불렀다(기습 발생을 기다릴 수 없어서 — `DodgeDirector.RollAway`와 같은 호출).
- 테스트용 커브: Pattern(8, 5, 2, 1)의 `duelDistanceCurve`를 플레이 중에만 `(−1.25, 3.0) (−0.85, 1.5) (−0.45, 2.5) (0, 1.0)`(접선 0)으로 바꿨다. 이 채보의 그 패턴 노드 시각(임팩트 기준)은 −1.25 / −0.85 / −0.45 / −0.05다.

### 되돌린 것 (원복 확인)
- Pattern(8, 5, 2, 1) 커브: 실행 1·2 끝에 원래 키 배열 `(−0.4201598, 2.5) (0, 1)`(접선·웨이트 0)로 되돌렸다. `EditorUtility.IsDirty = false`, 에셋 파일 수정 시각 변화 없음(20:34, 세션 이전).
- `Application.runInBackground = true`: 에디터가 비포커스라 플레이 루프가 안 돌아서 켰다(`PlayerSettings.runInBackground`가 메모리에서 true가 됨). 플레이 종료 후 `False`로 돌아온 것을 확인했고 `ProjectSettings.asset`은 기록되지 않았다(수정 시각 2026-08-01).
- 씬은 저장하지 않았다. BattleScene은 **QA 전부터 dirty 상태**였다(파일 수정 시각 21:34:46, 플레이 진입 이전).
- 남은 것: `onBeforeRender` 람다·`OnPlayerHit` 람다 2벌이 에디터 메모리에 남아 있다(파괴된 오브젝트를 null 가드로 건너뛴다). 다음 도메인 리로드에 사라진다.

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1. `PendingImpactAlignTime` / `PendingDuelCurveTime` 공개 | 완료 | `CharacterActionPlayer.cs:329`, `:339-341` — 식 `(Time.time − pendingScheduleStart) − pendingAuthored`, `hasPending` 아니면 NaN. 주석에 이음매·Research 1-2 근거. `DuelCurveTime`(:317) 불변 |
| 2. `ResolveCurveTime` 한 곳으로 · `TickCurveDrive` 사용 · `logPreFinalFrames` | 완료(시그니처 소폭 다름) | `PlayerCombatMover.cs:241-260`, `:210-214`, 로그 `:264`, `:279`. Plan은 `ResolveCurveTime()`, 구현은 `ResolveCurveTime(out bool preFinal)` — 기능 동일 |
| 2. `IsCurveDriving` 불변 | 완료 | `PlayerCombatMover.cs:115-123` (git diff에 변경 없음) |
| 2. 연타 제외 | 완료 | `PlayerCombatMover.cs:252` `!curveTemplate.IsMash` |
| 3. 구르기 뒤 복귀 (D-5) | **불일치** | `PlayerCombatMover.cs:387-395`. Plan은 `preRel = ResolveCurveTime()`(어느 시계든)로 `endRel = max(startRel, preRel + ResumeBlend)`. 구현은 `preFinal`일 때만 그 식을 쓰고, 결정타가 이미 시작한 뒤 구르기가 끝나면 예전 경로(첫 키로 스냅)로 간다 → BUG-1 |
| 3. `ResumeBlend` 0.15 const | 완료 | `PlayerCombatMover.cs:399` |
| 4. CLAUDE.md §6-1 | 완료 | `CLAUDE.md:299` |
| 4. CLAUDE.md §11-9 두 시계·구동 구간·한계 | 완료(문장 하나 잔존) | `CLAUDE.md:633`(하위 항목 추가), `:644`(구동 구간). 단 `:632`의 머리 문장 "시각의 출처는 `DuelCurveTime` **하나다**"는 그대로 남아 바로 아래 항목과 표현이 어긋난다 → BUG-3 |
| 4. CLAUDE.md §2-1 | 완료 | `CLAUDE.md:195` — `IsMash` 명시 제외로 갱신 |
| 4. Guide 4-2 한 줄 | 완료 | `docs/!Guides/Guide_CharacterActionTrim.md:98-99` |
| 범위 밖 변경 | 없음 | git diff: `PlayerCombatMover.cs`·`CharacterActionPlayer.cs`(+15줄)·`CLAUDE.md`·Guide 외 이번 작업 관련 변경 없음 |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 실행 1, 테스트 커브(8, 5, 2, 1) | 오토플레이로 엔트리 56(t≈80.5~81.9) 진행 | 노드 시각마다 간격이 키 값(3.0 → 1.5 → 2.5 → 1.0)을 지난다 (Plan Step 5-1) | **Pass** — t 80.523 gap 3.00(pend −1.250) → 80.918 1.52(−0.855) → 81.296 2.43(−0.477) → 결정타 → 81.815 1.00 |
| TC-02 | 정상 | 실행 1, 곡 전체 | 커브 주인의 결정타가 시작되는 프레임(`PlayingImpactAlignTime`이 주인과 같아지는 첫 프레임) 51회의 위치 변화 | 순간이동 없음 (Plan Step 5-2, D-1) | **Pass** — 이동 중이 아닌 49회 최대 0.011m(1프레임분 커브 진행). 나머지 2회는 `moving=True`(수렴 이동이 주인, 커브 무관) |
| TC-03 | 경계 | 이음매 수치 | 같은 51회에서 직전 프레임 `PendingDuelCurveTime`과 시작 프레임 `DuelCurveTime` 비교 | 시작 프레임 값 = `−pendingAuthored`, 직전 값 ≤ 그 값(역행 없음) | **Pass** — 예: (6, 1, 8) −0.6732 → −0.6667, (8, 5, 2, 1) −0.4710 → −0.4648. 직전 값이 언제나 한 프레임 이내로 작다(시작 프레임에 `CharacterActionPlayer`가 먼저 돈 경우) |
| TC-04 | 경계 | 정지 예산 F > 0 템플릿 | Pattern(6, 7, 3, 4)(추가 칼질 1개, 커브 있음) 7회 관찰 + 정적 분석 | 결정타 시작 순간 연속 | **Pass**(결정타 시작은 연속). 단 도착이 결정타 시작보다 늦어 결정타 이전 구동은 0F — 기존 이음매가 남아 있음(참고-2) |
| TC-05 | 경계 | 첫 노드 클램프 | 정적: `pendingScheduleStart = max(…, FirstNodeTime)`이면 결정타 시각이 늦어지고 `PendingDuelCurveTime`은 그 시작에서 `−pendingAuthored` | 이음매 연속, 그 이전 구간은 첫 키 이전 클램프 | **Pass**(정적). 플레이로 클램프가 걸린 엔트리는 확인 못 함 |
| TC-06 | 경계 | 한 프레임 늦은 시작 | 정적: `TryStartPendingSuccess`가 `Time.time > pendingScheduleStart`에서 시작하면 `ResolveRatio`로 배속↑, 헤드 0에서 출발 | 차이 ≤ 1프레임, 역행은 프레임 간격 편차 이내 | **Pass**(정적+TC-03 수치) |
| TC-07 | 회귀 | Pattern(6, 1, 8) | 실행 1에서 4회 | 예전 결정타 시작 순간이동(커브 −1.0 → −0.667 사이 2.0 → 2.99m, ≈1m)이 연속 이동으로 바뀐다 (Plan Step 5-3) | **Pass** — 결정타 이전 45F 구동, 시작 프레임 변위 0.005~0.007m. 커브 실측 −1.0:2.000, −0.667:2.993 |
| TC-08 | 회귀 | 나머지 커브 템플릿 (1, 4, 7)·(3, 4, 5)·(4, 3, 1, 5, 7)·(7, 4)·PatternBlock(1, 4)·(3, 4, 5) | 실행 1 결정타 시작 프레임 | 동작 불변(첫 키 = 결정타 시작이라 결정타 이전 구간은 첫 키 홀드와 같은 값) | **Pass** — 전부 변위 ≤ 0.005m. (3, 4, 5)는 결정타 이전 80F 구동이 찍혔지만 첫 키 이전이라 간격 2.00 고정 |
| TC-09 | 회귀 | 인수인계 보류 (중점 4) | 앞 패턴 결정타 재생 중 다음 패턴의 예약(`hasPending`)이 이미 선 상태 | `IsCurveDriving`이 앞 패턴만 보고 보류 유지, 앞 커브는 헤드 시계로 끝까지 | **Pass** — 실행 1 t 81.72~81.86: `PendingDuelCurveTime`이 다음 패턴 값(−2.05)으로 바뀐 뒤에도 커브 주인은 (8, 5, 2, 1)·헤드 시계로 구동, 로그 "인수인계(보류 해제)" 정상 발생 |
| TC-10 | 실패 | 실행 2, PatternBlock(1, 4)·(3, 4, 5) | 첫 노드 강제 Miss(5회) | 예약 취소 → `PendingDuelCurveTime` NaN → 홀드, 임팩트에 피격 (Plan Step 5-6, D-4) | **Pass** — 첫 미스 프레임에 pend NaN, 간격 첫 키 값(1.0 / 1.5) 고정, `OnPlayerHit` 미스+0.68초 / +1.09초(임팩트) |
| TC-11 | 실패 | 실행 2, Pattern(8, 5, 2, 1) (`Attacker.Player`) | 첫 노드 강제 Miss (t 10.013) | 예약 유지 → 커브 계속 구동(칼은 나간다, §6) | **Pass** — 미스 뒤에도 pend 연속, 간격 3.00 → 2.22로 커브대로, 결정타 t 11.025 시작 변위 0.009m |
| TC-12 | 정상 | 실행 2, 합 구간 구르기 | (8, 5, 2, 1)에서 pend −1.045에 `RollArc` 0.25초(2회) | 구른 뒤 튀지 않고 `nowRel + 0.15` 시각의 커브 값으로 0.15초 이동 후 커브 구동 (Plan Step 5-5, D-5) | **Pass** — 예: 구르기 끝 t 10.695(pend −0.793) → 이동 끝 10.847 간격 2.026(커브 −0.643 값) → 다음 프레임 2.093(커브 진행분). 위치 연속 |
| TC-13 | 경계 | 실행 2, 구르기가 결정타 시작을 넘김 | (6, 1, 8)에서 pend −0.80에 `RollArc` 0.25초 → 결정타(−0.667)가 구르는 중 시작 | 구른 뒤 튀지 않는다 (Plan Step 3 식) | **Fail** → BUG-1 |
| TC-14 | 실패 | 연타 패턴에 커브 | 정적: `ResolveCurveTime` 둘째 분기가 `!IsMash`, 연타 타격은 `impactAuthored = 0`(첫 분기 NaN) | 연타 창에서 구동 안 함 | **Pass(정적)** / 플레이 미실행 — BattleScene 채보에 연타 엔트리 없음 |
| TC-15 | 실패 | 결정타 슬롯이 빈 패턴 | 정적: `SchedulePendingSuccess`가 슬롯 없으면 `hasPending = true`에 도달 전 return | `PendingImpactAlignTime` NaN → 홀드 | **Pass(정적)** / 플레이 미실행 |
| TC-16 | 실패 | §16 취소 | 정적: `HandlePatternComplete`(Cancelled)가 `hasPending = false` | 홀드 | **Pass(정적)** / 플레이 미실행 — 이번 실행에서 취소 미발생 |
| TC-17 | 회귀 | 진단 로그 | `logDuelCurve` 켜고 곡 진행 | `결정타 이전 NF`가 찍힌다 | **Pass** — 예: "(6, 1, 8) 구동 225F(결정타 이전 45F), gap −1.50~3.03m" |
| TC-18 | 회귀 | 유닛테스트 | EditMode 전체 | 전부 통과 | **Pass** 269/269 |

## 버그

### BUG-1: 구르기가 결정타 시작 뒤에 끝나면 첫 키 자리로 스냅했다가 다음 프레임에 커브 값으로 다시 튄다 (Plan Step 3과 불일치)
- 심각도: Minor (Plan 불일치 · 연출 순간이동). **현재 씬 값으로는 기습 회피 경로에서 도달하지 못한다** — `DodgeDirector`(BattleScene: `rollMoveDuration` 0.25 · `margin` 0.2 · `dodgeWindow` 0.15)의 구르기는 늦어도 공백 끝(= `pendingScheduleStart`) 0.05초 전에 끝난다(`DodgeDirector.cs:313`, `:641-647`). `margin`을 0.15 아래로 내리거나 구르기 경로가 늘면 드러난다.
- 재현율: 1/1 (강제 호출)
- 환경: BattleScene, Dreamer_Lv10 Loop, 오토플레이, `RollArc` 직접 호출
- 재현 스텝:
  1. BattleScene 플레이, `PatternHandler`의 디버그 입력 마스터와 자동 Perfect를 켠다.
  2. Pattern(6, 1, 8)이 판정 대상이고 플레이어가 도착해 서 있는 동안(`moving=false`), `CharacterActionPlayer.PendingDuelCurveTime`이 −0.80이 되는 프레임에 `PlayerCombatMover.RollArc(EnemyDirector.CurrentOpponent 위치, 60, 0.25)`를 부른다.
  3. 구르는 도중 −0.667에 결정타가 시작되고, 구르기가 −0.55 근처에서 끝난다.
- 기대 결과: 구른 자리에서 짧은 이음매(`ResumeBlend`)로 지금 커브 값에 붙는다. 근거: Plan Step 3 "`endRel = max(startRel, preRel + ResumeBlend)`, `preRel`은 `ResolveCurveTime()`; `NaN`이면 지금처럼 `startRel`" — 결정타 재생 중(`DuelCurveTime`)도 `preRel`에 해당한다. Research 3-1이 지적한 "첫 키 자리로 튀었다가 다음 프레임 현재 커브 값으로 또 튄다"가 이 경우 그대로 남는다.
- 실제 결과: t 32.9254 구르기 종료 → `curveRunning=false`(preFinal 아님) → 목표 = 첫 키(−1.0) 간격 2.00, 이동 시간 = `curveImpactTime − 1.0 − now` < 0 → 0.01초 스냅. t 32.9383 간격 2.00(변위 **0.80m**), t 32.9527 간격 3.02(변위 **1.02m**). 두 프레임 연속 순간이동.
- 증거: 프레임 기록(실행 2) `32.9254 | gap 2.8035(축 재설정 전) | moving True` → `32.9383 | 2.0000 | x −8.028` → `32.9527 | 3.0233 | x −9.049`. 코드 `PlayerCombatMover.cs:388-395` — `bool curveRunning = preFinal && nowRel + ResumeBlend > startRel;`
- 추정 원인(코드로 확인): `curveRunning` 조건이 `preFinal`로 좁혀져 있어 첫 분기(결정타 재생 중)의 `nowRel`을 버린다. 이 경로 자체는 변경 전에도 같았다(회귀는 아님).

### BUG-2: `ResumeCurveAfterRoll`이 진단 카운터를 올린다
- 심각도: Trivial
- 재현율: 정적 확인
- 환경: 코드
- 재현 스텝: 1. 구르기가 끝나 `ResumeCurveAfterRoll`이 `ResolveCurveTime`을 부른다. 2. 주인 대조에 실패하면 `logBlockedGate`가, 결정타 재생 중 NaN이면 `logBlockedNaN`이 1 오른다.
- 기대 결과(의견): 차단 카운터는 `TickCurveDrive`의 차단 프레임 수만 센다(Plan Step 2 "관문 차단 로그는 그대로 둔다").
- 실제 결과: 구르기 복귀 1회가 차단 1프레임으로 섞여 찍힌다.
- 증거: `PlayerCombatMover.cs:248`, `:258`, `:388`

### BUG-3: CLAUDE.md §11-9 머리 문장이 새 하위 항목과 어긋난다
- 심각도: Trivial (문서)
- 재현율: 정적 확인
- 환경: `CLAUDE.md:632-633`
- 재현 스텝: 1. §11-9를 읽는다.
- 기대 결과: Plan Step 4 "시각의 출처는 `DuelCurveTime` 하나다 → 결정타 재생 중 / 이전 두 시계와 이어 붙인 지점"
- 실제 결과: `:632` "⚠ 시각의 출처는 `CharacterActionPlayer.DuelCurveTime` 하나다"가 그대로 있고, 바로 아래 `:633`이 "두 번째 시계다"라고 말한다.

## 참고 (이번 변경과 무관한 기존 동작 — 범위 밖, 코드 경로가 이번 diff 밖임을 확인)

- **참고-1: 인수인계 보류가 도착 마감을 넘기면 0.01초 스냅한다.** 실행 1 t 28.78 Pattern(6, 1, 8): 앞 패턴(7, 4)의 `ActionSettleTime`까지 보류된 계획이 도착 마감(임팩트 −1.0, 첫 키 시각)에 풀려 `ScheduleMove(…, 0.01)` → 한 프레임 1.82m 이동. 같은 부류가 t 15.28 (1, 4, 7) 1.25m, t 26.36 PatternBlock(1, 4) 5.6m 등. 경로는 `ShouldDeferHandover`→`ApplyPlan`(diff 없음). 첫 키를 앞에 둔 (6, 1, 8)이 마감을 당겨 더 자주 걸린다.
- **참고-2: 정지 예산 F > 0 패턴은 도착이 결정타 시작보다 늦다.** Pattern(6, 7, 3, 4)(추가 칼질 1개): `pendingScheduleStart = 임팩트 − F − 0.654`인데 도착 마감은 `임팩트 − 0.654`라 도착 프레임에 헤드 시계가 이미 −0.549 → 간격 2.50 → 2.26으로 0.24m 튐(실행 1 t 55.10). 결정타 이전 구동은 0F라 이번 변경과 무관. Research 1-3·4-3의 "F만큼 툴 축과 어긋난다"와 같은 근원이다.
- 플레이 진입 시 `Assertion failed on expression: 'ShouldRunBehaviour()'` 7건(두 실행 모두 진입 순간), `[EnemyView] 사망 클립이 배속 상한(2.5)` 경고 6건 — 이번 변경과 무관.

## 확인하지 못한 것
- 연타 패턴 플레이(TC-14), 결정타 슬롯 빈 패턴(TC-15), §16 취소(TC-16), 첫 노드 클램프가 걸린 엔트리(TC-05)는 정적 분석만 했다.
- 실제 `DodgeDirector` 기습 회피로 합 구간 구르기를 낸 것은 아니다(실행 1의 실제 회피 2회는 모두 Pattern(4, 3, 1, 5, 7)의 첫 키 이전이라 예전 경로). TC-12는 같은 메서드를 직접 불러 확인했다.
- 늦은 입력 따라잡기 구간의 거리-클립 어긋남(문서화된 한계)은 오토플레이·강제 입력으로 만들 수 없어 보지 않았다.
- Tutorial 씬(0.10 / 0.25)은 실행하지 않았다.

---

## 재검증 (BUG-1 · BUG-3 수정 후, 2026-10-29)

- 수정 내용(코드 확인): `PlayerCombatMover.cs:388-390` — `float nowRel = ResolveCurveTime(out _); bool curveRunning = nowRel + ResumeBlend > startRel;` (NaN이면 비교가 false라 예전 경로). `preFinal` 조건이 사라졌다.
- 환경: BattleScene(0.05 / 0.10), Dreamer_Lv10 Loop, 오토플레이. 테스트 커브는 지난번과 같다(Pattern(8, 5, 2, 1) 런타임 전용 `(−1.25, 3.0) (−0.85, 1.5) (−0.45, 2.5) (0, 1.0)`).
- 재현 절차: 지난번 TC-12·TC-13과 같다. `onBeforeRender` 훅이 `PendingDuelCurveTime`이 (6, 1, 8)은 −0.80, (8, 5, 2, 1)은 −1.05가 되는 프레임에 `RollArc(현재 상대 위치, 60°, 0.25초)`를 부른다(패턴 인스턴스당 1회).
- ⚠ 진행 중 사고 1건: 첫 재실행 도중 QA가 `run_tests`를 플레이 중에 호출해 테스트 러너가 강제 리컴파일·도메인 리로드를 일으켰다(§10 부류). 그 실행의 기록은 버리고 테스트 커브를 원래 키로 되돌린 뒤 플레이를 새로 시작해 아래 결과를 얻었다. **아래 결과의 플레이에서는 리컴파일이 없었다.**

| ID | 분류 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|
| RV-01 | 경계(BUG-1) | (6, 1, 8), pend −0.795에 구르기 → −0.667에 결정타 시작 → `DuelCurveTime` −0.554에 구르기 끝 | 첫 키 스냅·다음 프레임 튐 없이 `ResumeBlend`(0.15초)로 커브에 붙는다 | **Pass** — 구르기 끝 t 27.767 → 이동 끝 27.943 간격 2.988(목표 = 커브 −0.404 값) → 다음 프레임 2.982. 이동~구동 전 구간 프레임당 변위 최대 0.023m(이전 0.80m + 1.02m) |
| RV-02 | 경계(BUG-1) | (6, 1, 8) 두 번째 인스턴스, pend −0.793에 구르기(t 51.937) | 위와 같음 | **Pass** — 구르기 끝 52.183(−0.549) → 이동 끝 52.348 간격 2.987 → 2.983. 프레임당 변위 최대 0.021m |
| RV-03 | 회귀(TC-12) | (8, 5, 2, 1) 합 구간, pend −1.047에 구르기(t 39.280) | 지난번과 같이 이어진다 | **Pass** — 구르기 끝 39.542 → 이동 끝 39.705 간격 2.056 → 다음 프레임 2.161(0.105m) |
| RV-04 | 회귀(TC-12) | (8, 5, 2, 1) 합 구간, pend −1.044에 구르기(t 58.882) | 같음 | **Pass** — 이동 끝 59.293 간격 2.032 → 2.112(0.080m) |
| RV-05 | 문서(BUG-3) | `CLAUDE.md` §11-9 대조 | 머리 문장이 두 시계 서술과 어긋나지 않는다 | **Pass** — `CLAUDE.md:637` "⚠ **결정타 재생 중** 시각의 출처는 `CharacterActionPlayer.DuelCurveTime`이다", 바로 아래가 "결정타 이전(합 구간)은 두 번째 시계다" |

- RV-03·04의 이동 끝 → 첫 구동 프레임 0.08~0.105m는 **순간이동이 아니다.** 이동이 끝나는 프레임이 목표 시각(`구르기 끝 + 0.15`)보다 최대 한 프레임 늦게 오고, 그 자리가 테스트 커브의 경사가 가장 큰 구간(1.5 → 2.5m를 0.4초에, 최대 3.75m/s)이라 한 프레임에 두 프레임분이 진행된 것이다. 계산 일치: 커브(−0.635) = 2.056, 커브(−0.606) = 2.161. 수정 전 실행 2(t 10.85, 0.067m)와 같은 크기라 회귀가 아니다.
- RV-01·02에서 이동이 끝날 때 헤드 시계는 목표 `endRel`보다 0.016~0.028초 앞서 있었다(결정타 재생 중 헤드가 월드 시계보다 약간 빠르게 흐른다 — 한 프레임 늦은 시작 보정 배속). 이 구간은 커브가 평평해(−0.5 근처 3.0m) 변위 0.006m 이내였다. 경사가 큰 구간에서 같은 상황이 나면 그만큼 벌어질 수 있다(의견, 미확인).
- BUG-1: **해결 확인.** BUG-3: **해결 확인.** BUG-2: 의도적으로 미수정(호출자 확인) — 상태 유지.

### 재검증 원복
- Pattern(8, 5, 2, 1) 커브를 원래 키 `(−0.4201598, 2.5) (0, 1)`(접선·웨이트 0, `weightedMode` None)로 되돌렸다(도메인 리로드 직후 1회 + 재실행 종료 후 1회). `IsDirty = false`, 에셋 파일 수정 시각 변화 없음(20:34).
- `PlayerSettings.runInBackground`: 플레이 종료 후 `False` 확인, `ProjectSettings.asset` 미기록(2026-08-01).
- 씬 저장 안 함(BattleScene은 QA 이전부터 dirty).
- 기록 원본: `C:\Users\tw.kim\AppData\Local\Temp\claude\C--Unity-KatanaRush-BeatOverdrive\662d8af7-b494-49a2-bf57-bd0e26f4b899\scratchpad\run3.txt`
