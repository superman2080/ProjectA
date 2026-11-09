# QA_NodeDuelCurve

> 대상: `docs/DuelDistanceCurve/Plan_NodeDuelCurve.md` (근거 `Research_NodeDuelCurve.md`)
> 일자: 2026-11-09 · 방법: 정적 대조 + Unity CLI `eval`(에디터, 플레이 안 함) + BattleScene 오토플레이 1회(약 120초)
> 코드·씬·에셋은 고치지 않았다. 플레이 중 바꾼 값(`PlayerCombatMover.logDuelCurve`)은 런타임 인스턴스에만 걸었고 플레이 종료로 사라졌다. 씬은 저장하지 않았다(검증 전부터 dirty 상태였다).

## 환경
- 씬: `BattleScene` (판정 창 `goodWindow` 0.1 — 씬 직렬화 값 확인)
- 채보: `debugChart` = `...Dreamer (BEAUZ & Heleen Remix)..._Lv10`, BPM 150, **노드 간격 0.4초**(툴 근사 0.5초와 다름 = Plan E-1의 "다른 간격" 경우), `StageMode.Loop`
- 디버그: 오토플레이(`debugAutoPerfect`) 켜짐(씬 저장값). F1~F4 강제 입력은 쓰지 않았다
- 플레이 중 리컴파일 없음. t ≈ 97.6초에 0.333초 프레임 히치 1회(에디터, `deltaTime` 상한)
- 테스트 러너는 호출자 지시대로 쓰지 않았다. `DuelGapTests`는 호출자가 eval로 확인했다고 전달받았고, 이 리포트의 수치는 전부 직접 돌린 eval 결과다
- 관찰 수단: `Application.onBeforeRender`에 프레임 기록 훅을 eval로 걸어 프레임마다 `Time.time`·`deltaTime`·`curveTemplate`·`rel(= Time.time − curveImpactTime)`·이동량·평면 간격·플레이어 Y를 남겼다(4186프레임). 훅은 종료 후 제거했다

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| A-1 `DuelGap` 노드 경로 | 완료(이름 차이) | `Pattern/Core/DuelGap.cs` — `NodeDuelCurve` 13, `At` 59, `HeightAt` 73, `StartTime` 85, `EndTime` 102, `EndsBehind` 131, `OwnerOf` 143, `Has`/`HasDistance`/`HasHeight` 39-45, 블렌드 `Sample` 218. Plan의 `SegmentOf`는 `OwnerOf`로 구현. 단일 커브 함수 없음 |
| A-2 테스트 | 완료(빈틈 있음) | `Pattern/Tests/DuelGapTests.cs` — `BlendIsNoOpWithoutStep`(110)이 **평평한 커브로만** 검사한다. 기울기가 있는 커브에서는 단차 0이어도 블렌드가 값을 바꾼다 → BUG-2 |
| A-3 `Pattern` | 완료(헬퍼 위치 차이) | `Pattern/Pattern.cs` 100(필드), 384-455(게터), 585(`OnValidate` 개수 경고). Plan의 `Pattern.NodeEndRel(float[])`는 `DuelGap.NodeEndRelOf`(DuelGap.cs 164)로 구현, 툴용 `ToolNodeEndRel()` 396 추가 |
| B-1 노드 시각 → 계획 | 완료 | `UI/PatternHandler.cs:428`(`BuildNodeTimes()`) → `Enemy/EnemyDirector.cs:1957`(`Reservation.nodeEndRel`) → `DuelPlan.NodeEndRel` 340 |
| B-2 `PlayerCombatMover` | 완료 | `Character/PlayerCombatMover.cs` 156, 227-234, 275, 280, 452-458. 시계(`ResolveCurveTime`)는 노드 관련 변경 없음 |
| B-3 `EnemyDirector` | 완료 | `EnemyDirector.cs` 1462(`AssignStandby`), 1759(`DuelDistanceOf` 인자 추가), 1779-1840(`BuildDuelPlan`), 2189(`AssignEngageFormation`, rel 0), 2605(`EndsBehind` → 축 뒤집기) |
| B-4 절단면 유도 | 완료 | `Slice/Editor/MeshSliceBakerWindow.cs:76, 1190`, `Studio/Editor/ComboCutPanel.cs:83` — `ToolNodeEndRel()` 사용 |
| C-1 노드별 커브 칸 | **불일치(일부)** | `PatternActionEditorWindow.cs:1356-1445` 목록·`+ 커브 만들기`·`삭제`·툴팁 있음. **"콤보는 노드 블록 안에도 같은 칸"은 없다** — `DrawComboSlotSelector`(547-)에 커브 필드가 없고 `DrawNodeCurves`는 1084 한 곳에서만 불린다 |
| C-2 프리뷰 | 완료 | `GapAt`/`HeightAt` 339-349(런타임과 같은 `DuelGap` 함수), 주인 노드·노드 기준 시각 표시 1371-1375, `ScrubRange` 2255-2256 |
| C-3 경계 경고·저장·로드 | 완료 | `WarnBoundaryStep` 1447, `NodeCurvesSynced` 2677, 저장 2808-2818, 로드 1753-1760 |
| C-4 `StudioChecks` | 완료 | `Studio/Editor/StudioChecks.cs:98-117` |
| C-5 리치 추정 | 완료(정적 확인만) | `PatternActionEditorWindow.cs:1459-1565`, `SlashPathAnalyzer.cs:212` `TryMeasureReach`. 창을 열어 값을 보지는 않았다 |
| D-1 이관 | 완료(모양 오차 있음) | 11개 전부 `nodeDuelCurves` 칸 수 = 노드 수, 키 수가 Plan 기록과 일치(아래 TC-11). 구간 사이 곡선 모양이 옛 커브와 최대 0.22m 다르다 → BUG-3 |
| D-2 삭제 | 완료 | `.cs`에 `duelDistanceCurve`/`duelHeightCurve` 참조 0건. 에셋 YAML에는 옛 키가 남아 있음(Plan대로 다음 저장 때 사라짐) |
| D-3 문서 | 완료 | `CLAUDE.md` 542, 545, 628, 637 · `docs/!Guides/Guide_CharacterActionTrim.md` 92-100, 126 |
| E-1 검증 | 이 문서 | — |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | eval, `Pattern(6, 1, 8)`·`Pattern(4, 3, 1, 5, 7)`·`Pattern(7, 4)` | 노드 끝 배열 A(균등 0.5초)와 B(불균등, 예: (6,1,8) = [−3.0, −1.8, 0])로 각 노드 기준 t = −0.3/−0.15/0에서 `DuelGapAt`·`DuelHeightAt` | A·B 값 동일(키가 노드에 붙는다, D2) | Pass — 전 노드·전 시점 차이 0(예: (6,1,8) 노드1 t0 = 3.018 / 3.018) |
| TC-02 | 정상 | BattleScene 오토플레이, 노드 간격 0.4초 | `logDuelCurve` 로그의 커브 시작 시각 확인 | 커브 시작 = 노드 0 끝(간격 × (노드 수 − 1)) | Pass — 2노드 −0.400, 3노드 −0.800, 4노드 −1.200, 5노드 −1.600 (툴 0.5초 기준이면 −0.5/−1.0/−1.5/−2.0) |
| TC-03 | 경계 | eval, 합성 커브 노드0 = 2m 평평, 노드1 = 1m 평평, 경계 −0.5 | 경계 후 0~0.2초 샘플 | 경계 직후 2m → 0.1초 뒤 1m, 그 사이 연속 | Pass — 0.000→2.000, 0.050→1.500, 0.099→1.000, 0.100→1.000. 60fps 프레임당 최대 0.241m |
| TC-04 | 경계 | eval, 합성 커브 노드0 = 3→2 직선, 노드1 = 2→0.5 직선(경계 단차 0) | 경계 +0.05초 값 | 노드1 커브 값 1.850 그대로(D5, A-2 "단차 0이면 블렌드 무영향") | **Fail** — 1.925. BUG-2 |
| TC-05 | 회귀 | eval, 이관 에셋 11개, 120 BPM·1박 | 블렌드 포함 값 vs 노드 커브 원값 비교 | 경계 단차가 0이므로 차이 0 | **Fail** — Combo 0.116m, (4,3,1,5,7) 0.165m, (6,1,8) 0.078m, (6,7,3,4) 0.053m, Block(3,4,5) 0.008m. BUG-2 |
| TC-06 | 정상 | eval | `DuelCurveEndsBehind`(A·B 두 간격) | (4,3,1,5,7)·(6,1,8)·(6,7,3,4) true, 나머지 false, 간격과 무관 | Pass |
| TC-07 | 정상 | 오토플레이, 같은 상대가 살아남는 음수 끝 패턴 | 축 뒤집기 발생 확인 | `duelAxis` 반전 | 미실행 — 채보의 음수 끝 패턴 3종이 전부 `killOnSuccess = true`라 오토플레이로는 상대가 살아남는 경로가 안 나온다. 코드 경로(`EnemyDirector.cs:2605`)와 TC-06만 확인 |
| TC-08 | 정상 | eval | 다수 교전 원점 = `DuelGapAt(0)`을 A·B 간격에서 | 같은 값(rel 0은 언제나 마지막 노드 구간) | Pass — (6,1,8) −1.500/−1.500, (4,3,1,5,7) −5.008/−5.008, (7,4) 1.000/1.000. 실제 다수 교전 패턴 플레이는 미실행 |
| TC-09 | 정상 | 오토플레이, `logDuelCurve` 켬 | 인수인계 로그의 차단 수·구동 프레임 | gate 0, 구동 프레임 > 0 | Pass — 로그 전 구간 `gate 0 / NaN 0`, 구동 12~107F |
| TC-10 | 정상 | eval | `AssignStandby`용 끝 값(`DuelGapAt(1000)`) | 마지막 노드 커브 끝 값 홀드 | Pass — (6,1,8) −1.500, (4,3,1,5,7) −5.000, (7,4) 1.000 |
| TC-11 | 회귀 | eval, 이관 에셋 | 칸 수 = 노드 수, 키 수가 Plan D-1 기록과 일치 | 일치 | Pass — 11개 전부 일치, 120 BPM·1박 경계 단차 전부 0.000 |
| TC-12 | 회귀 | eval, `git show HEAD`의 옛 커브(키·탄젠트) 10개(콤보는 HEAD에 커브가 없어 제외) | 120 BPM·1박에서 옛 커브 vs 새 노드 커브(블렌드 없이) | 차이 ≈ 0(Plan D-1 "값 보존") | **Fail(일부)** — (6,1,8) 0.222m, (4,3,1,5,7) 0.182m, (6,7,3,4) 0.111m, Block(3,4,5) 0.058m, 나머지 6개 0. BUG-3 |
| TC-13 | 회귀(§11-9 높이 ⚠) | 오토플레이, `Pattern(7, 4)`(높이 커브) 14회 등장 | 각 교전 끝의 플레이어 Y | 매번 지면(0)으로 돌아온다 | **Fail** — 0.000 → 0.016(t 29.1) → 0.020(t 50.2) → 0.338(t 97.6). BUG-1 |
| TC-14 | 실패 경로 | 노드 0 빈 칸 + `duelDistanceOffset` ≠ 0 | eval로 계획 간격과 구동 간격 비교 | 같은 값(이음매 연속) | **Fail** — 계획 2.000m, 구동 2.500m. BUG-4(현재 해당 에셋 없음) |
| TC-15 | 실패 경로 | 판정 실패·히트스톱 중 미끄러짐(Plan E-1) | F3/F4 강제 입력, 히트스톱 창의 위치 변화 | 실패에서도 커브 정렬 유지, 정지 중 이동 0 | 미실행 — 이번 세션에서 강제 입력·히트스톱 창 식별을 하지 않았다 |
| TC-16 | 정상 | 툴(3 동작) 노드 칸·리치 추정·경계 경고 | 창을 열어 확인 | Plan C-1~C-5대로 표시 | 미실행(플레이·창 확인 없음) — 정적 확인만. 정적으로 찾은 것은 BUG-5·BUG-6 |

## 버그

### BUG-1: 높이 커브 패턴이 끝날 때 플레이어가 지면으로 안 돌아오고, 그 높이가 다음 교전의 지면이 되어 누적된다
- 심각도: Major(§11-9 높이 규칙 위반 — 곡 후반에 플레이어가 무대 위 0.34m에 떠 있다)
- 재현율: 1/1회 플레이(곡 1회 안에서 상승 3번)
- 환경: BattleScene, Dreamer_Lv10(노드 간격 0.4초), 오토플레이, 리컴파일 없음
- 재현 스텝:
  1. BattleScene을 열고 `ChartPlayer.debugChart`가 Dreamer_Lv10, `PatternHandler` 오토플레이가 켜진 상태로 플레이한다.
  2. 플레이어 `transform.position.y`를 프레임마다 기록한다(예: `Application.onBeforeRender` 훅).
  3. `Pattern(7, 4)` 교전이 끝날 때마다(`rel` ≥ 0 이후) Y를 본다.
- 기대 결과: 높이 커브 마지막 키가 0(지면)이므로 교전 뒤 Y = 지면(0). 근거: CLAUDE.md §11-9 "⚠ 지면 Y를 구동 시작에 캐시한다 — 매 프레임 현재 Y를 읽으면 자기 출력이 다음 프레임 입력이 되어 높이가 누적된다", Plan 툴 경고 "착지가 안 되면 발이 떠 있다".
- 실제 결과: 교전 뒤 정지 Y가 0.000 → 0.016(t 29.12) → 0.020(t 50.18) → 0.338(t 97.61). 마지막 `Pattern(7, 4)`는 최고점이 1.836(= 0.338 + 1.5)이었고 곡 끝까지 0.338에 떠 있었다.
- 증거: 프레임 기록(스크래치 `rows.txt`). 정상 프레임에서도 마지막 구동 프레임이 rel −0.003/−0.010에 걸려 Y 0.002/0.016이 남았다. t 97.612(rel −0.050, Y 0.338) 다음 프레임이 0.333초 히치 뒤 t 97.945로 넘어갔고, 이미 다음 패턴(`PatternBlock(3, 4, 5)`)의 계획이 걸린 상태에서 Y 0.338이 유지됐다.
- 추정 원인(코드로 확인, 수정 방향은 추측): `PlayerCombatMover.BeginCurveDrive`(234 부근)가 `curveGroundY = transform.position.y`로 **지금 Y**를 지면으로 캐시하고, `ApplyPlan`/`ScheduleMove`도 `target.y = transform.position.y`로 그 Y를 보존한다. 커브가 마지막 키(착지)를 정확히 그리는 프레임을 지나지 않고 인수인계되면(`IsCurveDriving`이 `rel < EndTime`일 때만 보류) 남은 높이가 다음 교전의 지면이 된다. 이 방식은 이번 개편 전 단일 높이 커브에도 같았을 것으로 보인다(추측 — 개편 전 빌드로 재현하지 않았다).

### BUG-2: 경계 단차가 0이어도 노드 경계 0.1초 블렌드가 커브 모양을 바꾼다
- 심각도: Major(Plan D5·A-2 "단차 0이면 블렌드 무영향" 위반. 화면에서는 경계마다 0.1초 동안 움직임이 둔해졌다가 따라잡는 형태)
- 재현율: 결정적(eval 매번 동일)
- 환경: 에디터 eval(플레이 불필요). 플레이에서도 관찰: `Pattern(4, 3, 1, 5, 7)` 최고 간격이 저작 5.02m 대신 4.76m(로그 `gap -5.01~4.76m`, 노드 간격 0.4초)
- 재현 스텝:
  1. 노드 커브 둘을 만든다: 노드0 `Linear(-1, 3, 0, 2)`, 노드1 `Linear(-0.5, 2, 0, 0.5)`, 노드 끝 `[-0.5, 0]`.
  2. `DuelGap.BoundaryStep(curves, ends, 0, false, 1.5, 0)`이 0인지 확인한다.
  3. `DuelGap.At(curves, ends, -0.45, 1.5, 0)`을 부른다.
- 기대 결과: 1.850(노드1 커브 값 그대로). 근거: Plan D5(블렌드는 단차를 잇는 장치), A-2 테스트 항목 "단차 0이면 블렌드 무영향".
- 실제 결과: 1.925. 이관 에셋(120 BPM·1박)에서 최대 차이 Combo 0.116m(rel −1.458), (4,3,1,5,7) 0.165m(rel −0.454), (6,1,8) 0.078m, (6,7,3,4) 0.053m.
- 증거: eval 결과(TC-04·TC-05), `DuelGap.cs` `Sample` 218-232.
- 추정 원인(코드로 확인): `Sample`이 경계 뒤 0.1초 동안 `Lerp(앞 커브(relTime), 뒤 커브(relTime), s)`를 한다. 앞 커브는 자기 끝(t = 0) 뒤를 Clamp로 평평하게 홀드하므로, 값이 같아도 기울기가 다르면 그 구간에서 뒤 커브와 갈라진다. 테스트 `BlendIsNoOpWithoutStep`은 평평한 커브만 써서 이것을 못 잡는다. (수정 방향 의견: 경계 값의 차이만 `(1 − s)`로 더하는 방식이면 단차 0에서 정확히 무영향 — 구현 담당 판단)

### BUG-3: 이관한 커브가 구간 사이에서 옛 커브와 모양이 다르다(최대 0.22m, 오버슈트 포함)
- 심각도: Minor(연출 어긋남 — Plan "구간 양 끝 키로 값 보존"은 키 지점에서만 성립)
- 재현율: 결정적
- 환경: 에디터 eval, 120 BPM·1박(이관 기준 간격). 콤보는 HEAD 커밋에 옛 커브가 없어 비교 못 함
- 재현 스텝:
  1. `git show HEAD:"Assets/04. Datas/Patterns/Templates/Pattern(6, 7, 3, 4).asset"`의 `duelDistanceCurve` 키(시간·값·in/outSlope)로 `AnimationCurve`를 만든다.
  2. 현재 에셋의 노드 커브를 노드 끝 `ToolNodeEndRel()`(= [−1.5, −1.0, −0.5, 0])로, 블렌드 없이 소유 노드 커브를 그대로 읽어 같은 rel에서 비교한다.
- 기대 결과: 차이 0(Plan D-1).
- 실제 결과: (6,1,8) 0.222m(rel −0.834), (4,3,1,5,7) 0.182m(rel −0.696), (6,7,3,4) 0.111m(rel −0.770), Block(3,4,5) 0.058m. (6,7,3,4)는 노드2 커브 `(-0.50, 2.50, 탄젠트 0)(-0.15, 2.50, 탄젠트 -2.17)`의 에르미트 보간이 2.611m까지 솟아 **옛 커브에 없던 최대값**이 생긴다(플레이에서도 `gap 1.01~2.61m`).
- 증거: eval(TC-12), 플레이 로그 `[DuelCurve] Pattern(6, 7, 3, 4) 인수인계 … gap 1.01~2.61m`.
- 추정 원인(키 값으로 확인): 구간 시작에 새로 찍은 키는 탄젠트 0이고, 옛 키는 원래 탄젠트(−2.17)를 그대로 들었다. 옛 커브에서 그 앞은 첫 키 이전 Clamp(평평)였는데 새 커브에서는 두 키 사이 곡선 보간이 된다. 이관 스크립트는 삭제돼 다시 확인할 수 없다.

### BUG-4: 노드 0 커브가 비고 `duelDistanceOffset` ≠ 0이면 구동이 보정을 두 번 더해 커브가 열리는 순간 순간이동한다
- 심각도: Minor(잠재 — 현재 노드 0이 빈 에셋이 없다. 툴의 `삭제`로 바로 만들 수 있다)
- 재현율: 결정적(eval)
- 환경: 에디터 eval
- 재현 스텝:
  1. 노드 커브 `[빈 칸, Linear(-0.5, 2, 0, 1)]`, 노드 끝 `[-0.5, 0]`, `duelDistanceOffset` = 0.5인 패턴을 가정한다.
  2. `EnemyDirector.DuelDistanceOf`와 같은 식으로 계획 간격 = `DuelGap.At(curves, ends, StartTime, 1.5, 0.5)`.
  3. `PlayerCombatMover.TickCurveDrive`와 같은 식으로 구동 간격 = `DuelGap.At(curves, ends, StartTime, 계획 간격, 0.5)`.
- 기대 결과: 두 값이 같다(이음매 연속, §11-9 "도착 목표 간격이 커브 첫 키 값이고 … 이음매가 연속"). 툴 프리뷰(`GapAt`, 기준 1.5)와도 같다.
- 실제 결과: 계획 2.000m, 구동 2.500m, 툴 프리뷰 2.000m — 도착 직후 0.5m 튄다.
- 증거: eval(TC-14). `PlayerCombatMover.cs:236`(`curveBaseDistance` = 계획 배치 간격, 이미 보정 포함) → 275(`DuelGapAt(rel, curveBaseDistance, …)`가 빈 칸에서 `base + offset`).
- 추정 원인(코드로 확인): 빈 칸 폴백이 `baseDistance + offset`인데 구동은 `baseDistance` 자리에 보정이 이미 들어간 배치 간격을 넘긴다. 예전에는 높이만 있는 패턴에서만 탈 수 있던 경로였고(추측), 노드별 빈 칸이 생기며 거리 커브 패턴에서도 타게 됐다.

### BUG-5: 툴이 이관된 노드 0 커브마다 "거리 키가 전부 이 노드가 끝난 뒤" 경고를 띄운다(오탐)
- 심각도: Trivial
- 재현율: 정적 분석 — 창을 열어 보지는 않았다
- 환경: Pattern Studio › 3 동작, 이관 에셋 10개(노드 0 키가 `(0, 값)` 하나뿐 — Combo 제외)
- 재현 스텝: 1. `Pattern(1, 4, 7)`을 3 동작에서 연다. 2. `노드별 거리 · 높이 커브`를 펼쳐 노드 0 칸을 본다.
- 기대 결과: 경고 없음 — 키 하나짜리 커브는 그 값을 홀드하는 의도된 상수다(Plan D4와 같은 뜻). 의견(근거 없음): 키가 1개면 경고 대상이 아니다.
- 실제 결과(코드상): `PatternActionEditorWindow.cs:1416` 조건 `node < count - 1 && c.distance[0].time >= -1e-3f`가 참이라 경고가 뜬다.
- 증거: TC-11 키 덤프(노드 0 `d1:(0.00, …)`), 위 줄.

### BUG-6: 툴 저장이 뒤쪽 빈 칸을 잘라내 `Pattern.OnValidate`의 "칸 수 ≠ 노드 수" 경고를 스스로 만든다
- 심각도: Trivial
- 재현율: 정적 분석 — 실행하지 않았다
- 환경: Pattern Studio › 3 동작
- 재현 스텝: 1. 노드 3개 패턴에서 노드 0에만 커브를 두고 노드 1·2는 비운다. 2. Apply한다.
- 기대 결과: 경고 없음 — 툴이 의도한 저장 형태다(`TrimmedNodeCurveCount` 주석 "빈 칸 = 앞 노드 커브 이어 쓰기라 없는 것과 같다").
- 실제 결과(코드상): 1칸으로 저장(2697-2707, 2811) → `Pattern.cs:585` `nodeDuelCurves.Count(1) != patternDatas.Length(3)` → 경고.

## 관찰(버그 아님 · 범위 밖)
- 이관으로 커브 시작 시각이 옛 첫 키보다 이르게 바뀐 패턴이 있다(예: (4,3,1,5,7) 옛 −0.544 → 새 노드 0 끝 −2.0 @120 BPM). 값은 그 사이 상수라 위치는 같고, 도착 마감만 앞당겨진다(첫 노드에 서 있어야 하는 키 베기 규칙과 같은 방향).
- `ResumeCurveAfterRoll`(PlayerCombatMover 454)이 `ResolveCurveTime`을 한 번 더 부르는데, 월드 시계 경로에서 그 함수가 `curveFrozen += deltaTime`을 하므로 히트스톱 중 구르기가 끝나는 프레임에 정지 누적이 두 번 더해질 수 있다(추측, 이번 Plan 범위 밖 — docs/PatternStudio A-2 쪽).
- 플레이 콘솔에는 `DuelGapTests.cs`/`Pattern.cs`의 CS7036 컴파일 오류 줄이 남아 있었으나 구현 도중의 옛 로그다. 현재 상태는 컴파일되어 플레이가 정상 진입했다.

## 확인하지 못한 것
- 실패 경로(F3/F4) · 히트스톱 중 미끄러짐(TC-15)
- 같은 상대가 살아남는 음수 끝 패턴의 실제 축 뒤집기(TC-07) — 채보 조건상 오토플레이로 안 나온다
- 다수 교전 패턴의 실제 배치(TC-08은 eval만)
- 툴 화면(C-1~C-5 표시, 리치 추정 값)(TC-16)
- 이관 11개를 툴에서 눈으로 확인(Plan 남은 주의)

---

## 재검증 (2026-11-09, 수정 반영 후)
> 코드는 고치지 않았다. Unity CLI `eval` + BattleScene 오토플레이 1회(같은 채보 Dreamer_Lv10, 노드 간격 0.4초, `goodWindow` 0.1, 리컴파일 없음, t ≈ 1~126초, 4436프레임)를 다시 돌렸다. 테스트 러너는 쓰지 않았다. 플레이 중 걸었던 `logDuelCurve`와 프레임 기록 훅은 종료 후 제거했다. 씬은 저장하지 않았다.
> 대상 Combo_Attack_Combo_01은 수정 담당 요청대로 이관 비교(BUG-3)에서 뺐다. 지금은 3칸(노드 5개)이며 블렌드·단차 검사에는 포함했다.

### 확인한 수정 위치
| 버그 | 위치 | 확인 |
|---|---|---|
| BUG-1 | `PlayerCombatMover.cs:172`(`target.y = plan.PlayerPosition.y`), `:240`(`curveGroundY = playerTarget.y`) | 반영됨 |
| BUG-2 | `DuelGap.cs` `Sample` — `value + step × (1 − SmoothStep)`, `step` = 경계 순간의 앞 값 − 뒤 값 | 반영됨 |
| BUG-3 | 이관 에셋 10개 재이관(키 구성 변경, 예: (4,3,1,5,7) 노드 3 `(-0.044, 4.000)(0, 4.048)`, 노드 4 `(-0.5, 4.048)(-0.322, 5.015)(-0.212, -5)(0.35, -5)`) | 반영됨 |
| BUG-4 | `PlayerCombatMover.cs:238-239` — `curveBaseDistance`에서 `DuelDistanceOffset`을 뺀다 | 반영됨 |
| BUG-5 | `PatternActionEditorWindow.cs:1425` — `c.distance.length > 1` 조건 추가 | 반영됨(정적) |
| BUG-6 | `Pattern.cs:586` — `Count > patternDatas.Length`일 때만 경고 | 반영됨(정적) |
| C-1 | `PatternActionEditorWindow.cs:568-573` — `DrawComboSlotSelector` 안에서 선택한 노드의 `DrawNodeCurve` + `WarnBoundaryStep` | 반영됨(정적, 창은 열지 않았다) |

### 케이스 재실행
| ID | 대상 | 절차 | 기대 | 결과 |
|---|---|---|---|---|
| TC-04 | BUG-2 | 합성 노드0 `Linear(-1,3,0,2)`·노드1 `Linear(-0.5,2,0,0.5)`, 끝 `[-0.5, 0]`, `At(-0.45)` | 1.8500 | **Pass** — 1.8500 |
| TC-03 | BUG-2 회귀 | 합성 2m→1m 평평한 단차 | 경계 2.000 → 0.1초 뒤 1.000, 연속 | **Pass** — 0→2.000, 0.025→1.844, 0.05→1.500, 0.075→1.156, 0.1→1.000. 60fps 프레임당 최대 0.241m(이전과 같다) |
| TC-03b | BUG-2 회귀(신규) | 단차 1m + 기울기: 노드0 `Linear(-1,3,0,2)`, 노드1 `Linear(-0.5,1,0,0)` | 경계에서 앞 값 2.000, 0.1초 뒤 노드1 커브 값 | **Pass** — 경계 2.000, +0.0001 2.000, +0.1 0.800(커브 0.800) |
| TC-05 | BUG-2 | 이관 에셋 11개(콤보 포함), 120 BPM·1박, 블렌드 포함 값 vs 소유 노드 커브 원값 | 차이 0 | **Pass** — 11개 전부 0.0000m, 경계 단차 전부 0.000 |
| TC-12 | BUG-3 | `git show HEAD`의 옛 커브(키·탄젠트) 10개 vs 새 노드 커브, 120 BPM·1박 | 차이 0 | **Pass** — 10개 전부(거리 10 + (7,4) 높이 1) 블렌드 없이·포함 모두 0.000m |
| TC-12b | BUG-3 오버슈트 | `Pattern(6, 7, 3, 4)` 최대 간격, 간격 0.4/0.5초 | 2.500 이하(옛 커브 최대) | **Pass** — eval 0.4초·0.5초 모두 2.500. 플레이 로그 `gap … ~2.50m`(수정 전 2.61) |
| TC-14 | BUG-4 | 노드0 빈 칸 + 노드1 `Linear(-0.5,2,0,1)`, offset 0.5. `curveBaseDistance` = 배치 간격 − offset으로 구동 식 재현 | 계획 = 구동 = 툴 | **Pass** — 계획 2.000, 구동@시작 2.000, 구동@−0.45 1.900 = 툴@−0.45 1.900 |
| TC-13 | BUG-1 | 오토플레이, `Pattern(7, 4)` 14회 | 교전 뒤 Y가 지면(0)으로 돌아오고 누적 없음 | **Pass** — 14회 전부 최고점 1.46~1.50(지면 + 1.5), 곡 끝 Y 0.000, (7,4) 밖 최대 Y 0.098(1프레임). 수정 전에는 0.016 → 0.020 → 0.338로 누적됐다 |
| TC-02 | 회귀 | 플레이 로그 커브 시작 시각 | 노드 0 끝 | **Pass** — −0.4/−0.8/−1.2/−1.6(수정 전과 같다) |
| TC-09 | 회귀 | 재실행분 인수인계 로그 72건 | gate 0, NaN 0 | **Pass** — 72건 전부 `gate 0 / NaN 0` |
| TC-06·08·10 | 회귀 | eval `EndsBehind`·`DuelGapAt(0)`·`DuelGapAt(1000)` | 수정 전과 같은 값 | **Pass** — (6,1,8) −1.500, (4,3,1,5,7) −5.008(rel 0) / −5.000(끝), EndsBehind는 (4,3,1,5,7)·(6,1,8)·(6,7,3,4)에서 true |
| TC-16 | BUG-5·6·C-1 | 툴 화면 | — | 미실행 — 위 표의 정적 확인만. 창을 열어 보지는 않았다 |

### "(4,3,1,5,7) 최고 간격 5.02m 재현" 결과
- 120 BPM·1박(이관 기준 간격): eval 최고 5.037m. 옛 커브와 차이 0.000m — 키 값 5.015 사이의 에르미트 보간 정점이라 옛 커브도 같은 값이다. **재현됨.**
- 이 채보(노드 간격 0.4초): 플레이 최고 4.91m / 4.88m(2회), eval 4.927m. 수정 전 4.76m보다 올라갔지만 5.02m는 아니다. 노드 간격 0.4초에서는 노드 3 → 4 경계에 **실제 단차 0.726m**가 생기고(노드 3 끝 4.048, 노드 4 커브의 노드 기준 −0.4초 값 4.774), 정점(노드 기준 −0.322초)이 그 0.1초 블렌드 창 안(경계 후 0.078초)에 걸려 단차의 약 11%가 아직 남아 있다. Plan D5와 "남은 주의"(120 BPM·1박이 아닌 채보에서는 예전과 달라지는 것이 정상)에 맞는 동작이라 **버그로 보지 않는다.** 이 패턴은 툴의 단차 경고가 120 BPM 기준이라 0.4초 간격 채보의 단차를 보여 주지 않는다는 점만 의견으로 남긴다.

### 재검증 결론
- BUG-1~4: **수정 확인(Pass)**
- BUG-5·6, Plan C-1: **코드 반영 확인**, 화면 확인은 미실행
- 새로 발견한 버그 없음

### 관찰(범위 밖)
- t 21.36에서 `Pattern(7, 4)`가 공중(Y 0.098, rel −0.026)일 때 인수인계됐다. 다음 프레임(21.397) Y는 그대로였고, 그다음 프레임(21.434, Δt 0.037초)에 평면 1.763m와 Y 0.098 → 0을 한 번에 이동했다. Y 누적은 BUG-1 수정으로 사라졌다. 남은 평면 1.76m 한 프레임 이동은 (7,4)(입력 17.2/17.6)과 (3,4,5)(18.0)이 0.4초 간격으로 붙은 구간의 접근 창 문제로 보인다(§11-2 `minTravelWindow`, docs/ArrivalSnap 쪽, 추측). 이번 Plan 범위 밖이라 버그로 올리지 않았다. 재현율 1/1(이번 실행). 수정 전 실행에서는 같은 자리가 0.445m였다.
- `ResumeCurveAfterRoll`의 `curveFrozen` 이중 누적은 수정 담당이 범위 밖으로 남겼다. 재검증하지 않았다.
