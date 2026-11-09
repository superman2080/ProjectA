# Research — 노드별 결투 거리 커브 (NodeDuelCurve)

> 요청: "결투 거리 커브를 노트(노드)마다 정하게 하자." 지금은 패턴 하나에 커브 하나다.

## 1. 현재 구조

### 1-1. 데이터 — 패턴에 커브 하나
- `Pattern.duelDistanceCurve` / `duelHeightCurve`(`Pattern/Pattern.cs:99,104`) — 키 시간 = **임팩트 기준 상대초**(t = 0 = `Deadline + ImpactOffset`), 값 = 절대 간격·높이(m).
- 계산은 `Pattern/Core/DuelGap`(asmdef·테스트됨) 하나: `At` · `HeightAt` · `StartTime` · `EndTime` · `EndsBehind` · `ResolveAxis`. `Pattern`이 같은 이름의 게터로 감싼다(`DuelGapAt` · `DuelCurveStartTime` · `DuelCurveEndTime` · `DuelCurveEndsBehind` · `DuelHeightAt`).
- 노드별 데이터는 `comboVariants`(`KeySlashSet.Variant` — 플레이어·적 클립과 절단면)뿐이고 거리 필드가 없다. `KeySlashSet.Variant`는 키 세트와 공유하는 타입이다.

### 1-2. 노드 시각이 패턴에 없다
- 노드 간격은 **채보 엔트리마다 다르다**(`SongChartEntry.onsetTimes`). 패턴은 그것을 모른다.
- 그래서 지금 커브에서 "노드마다 간격"을 만들려면 임팩트 기준 초에 키를 찍어야 하고, 그 초는 툴의 **미리보기 BPM × 노드 간격**(`PatternActionEditorWindow.NodeRelTime`, 211-244)으로 잡은 근사다. **채보의 실제 간격이 다르면 키가 다른 노드 위에 떨어진다** — 지금 구조로는 노드별 거리를 표현할 수 없다.
- 런타임은 실제 노드 시각을 이미 안다: `ActivePattern.BuildNodeTimes()` → `PatternQueuedInfo.NodeTimes`(절대시각). `EnemyDirector.Reservation`은 그중 `firstNodeTime`만 챙긴다(439).

### 1-3. 커브를 읽는 곳
| 위치 | 읽는 것 | 뜻 |
|---|---|---|
| `PlayerCombatMover.TickCurveDrive`(267-) | `DuelGapAt(rel)` · `DuelHeightAt(rel)` | 매 프레임 플레이어 자리 |
| `PlayerCombatMover.ResolveCurveTime`(298-) | 시계 셋(결정타 재생 헤드 · 결정타 예약 · 월드 시계 − 히트스톱) | `rel`의 출처. **임팩트 기준 상대초를 만든다** |
| `PlayerCombatMover.IsCurveDriving`(147) | `DuelCurveEndTime` | 꼬리 동안 인수인계 보류 |
| `PlayerCombatMover.ResumeCurveAfterRoll`(435-) | `DuelCurveStartTime` · `DuelGapAt` | 구른 뒤 복귀 자리 |
| `EnemyDirector.BuildDuelPlan`(1771-) | `DuelCurveStartTime` · `DuelGapAt` · `CurveRelToWorld` | 도착 간격·도착 마감 |
| `EnemyDirector.AssignStandby`(1455) | `DuelGapAt(1000)` | 끝 자리(다음 상대 후보 위치) |
| `EnemyDirector.AssignEngageFormation`(2181) | `DuelGapAt(0)` | 다수 교전 배치 원점(임팩트 간격) |
| `EnemyDirector.ResolveReservation`(2597) | `DuelCurveEndsBehind` | 축 뒤집기 |
| `MeshSliceBakerWindow`(76, 1190) · `ComboCutPanel`(83) | `DuelGapAt(0)` | 절단면 유도용 임팩트 간격 |
| `PatternActionEditorWindow` | 창 사본 커브 + `NodeRelTime` | 저작·프리뷰·저장(`IsSynced` 2553, 저장 2657) |
| `StudioChecks` | 첫 키 vs 첫 노드 | 점검 목록 |

### 1-4. 커브가 든 에셋 (11개)
`Combo_Attack_Combo_01 (2, 5, 4, 6, 3)` · `Pattern(1, 4, 7)` · `Pattern(3, 4, 5)` · `Pattern(4, 1)` · `Pattern(4, 3, 1, 5, 7)` · `Pattern(6, 1, 8)` · `Pattern(6, 7, 3, 4)` · `Pattern(7, 4)`(높이 포함) · `Pattern(8, 5, 2, 1)` · `PatternBlock(1, 4)` · `PatternBlock(3, 4, 5)`.

## 2. 제약
- **시계 셋은 손대지 않는 편이 싸다** — 히트스톱 동결·배속 압축·정지 예산이 전부 `rel`(임팩트 기준) 하나에 묶여 있다(§11-9). 노드별 커브도 이 `rel`에서 파생하면 그 규칙이 공짜로 따라온다: `노드 기준 시각 = rel − (노드 시각 − 임팩트)`.
- **임팩트 − 마지막 노드 = `goodWindow` + `ImpactOffset`**이고 `goodWindow`는 씬 값이다. 툴은 씬을 모르므로 근사값(`GoodWindowApprox`, 채보 툴이 이미 쓰는 방식)을 쓴다.
- 위치의 주인 순서(구르기 > 커브 > 수렴)와 축 규칙(`ResolveAxis` · `EndsBehind`)은 커브가 몇 개든 그대로다 — 바뀌는 것은 "지금 시각의 값을 어느 커브에서 읽는가"뿐이다.
- 노드가 바뀌는 순간 앞 커브의 값과 뒤 커브의 값이 다르면 **그 프레임에 순간이동**한다. 노드 간격이 채보마다 달라서 툴에서 이어 붙여도 런타임에서 벌어질 수 있다.
