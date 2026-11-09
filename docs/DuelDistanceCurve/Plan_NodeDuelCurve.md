# Plan — 노드별 결투 거리 커브 (NodeDuelCurve)

> 근거: `Research_NodeDuelCurve.md`. 피드백은 `>>>`로 남겨 주세요. **이 Plan이 확정되기 전에는 코드를 고치지 않는다.**
>
> 2차: 피드백 반영 — t = 0은 그 노드가 **끝나는 시각**(D2), 노드 경계는 **경고 + 짧게 잇기**(D5), 패턴 커브는 **지운다**(D6).

## 결정

| # | 결정 | 이유 |
|---|---|---|
| D1 | **패턴이 노드 수만큼 커브 쌍을 든다** — `Pattern.nodeDuelCurves : List<NodeDuelCurve>`, `NodeDuelCurve { AnimationCurve distance; AnimationCurve height; }`, 원소 i = 노드 i. 콤보만이 아니라 **모든 패턴**에 쓴다. | `KeySlashSet.Variant`는 키 세트와 공유하는 타입이라 거기 넣으면 키 세트에도 거리 칸이 생긴다. |
| D2 | **노드 i 커브의 t = 0 = 노드 i가 끝나는 시각** = `노드 i 입력 예정 시각 + goodWindow + ImpactOffset`. 지금 패턴 커브의 t = 0(임팩트 = `Deadline + ImpactOffset` = 마지막 노드 + goodWindow + ImpactOffset)을 노드마다 같은 식으로 옮긴 것이라 **마지막 노드 커브의 축은 지금 커브와 똑같다**. 음수 = 그 노드가 끝나기 전. | 동작 패널의 결투 거리 커브 축(`NodeRelTime`, 0 = 임팩트)과 같은 정의. 채보마다 노드 간격이 달라도 키가 자기 노드에 붙어 있다(Research 1-2). |
| D3 | **구간 소유**: 노드 i는 `(노드 i−1 끝, 노드 i 끝]`을 소유한다 — 즉 자기 커브의 **음수 구간**(그 노드가 끝나기까지)이 화면에 나온다. 노드 0은 그 이전 전부(구동 시작부터), 마지막 노드는 그 이후(꼬리, 양수 키)도 소유한다. | 지금 커브가 "임팩트까지 음수 키 + 꼬리는 양수 키"인 것과 같은 모양이 노드마다 반복된다. 한 순간에 주인이 하나. |
| D4 | **빈 노드 커브 = 앞 노드 커브를 계속 읽는다**(Clamp라 끝 값 홀드). 노드 0이 비면 상수 간격(1.5m + `duelDistanceOffset`). 전부 비면 예전 상수 경로. | 바꾸고 싶은 노드만 찍으면 된다. |
| D5 | **노드 경계에서 앞 커브 값과 뒤 커브 값이 다르면 ① 툴이 경고하고 ② 런타임이 짧게 잇는다** — 경계(노드 i 끝)부터 `NodeBlendDuration`(0.1초, `DuelGap` 상수) 동안 `lerp(curve_i, curve_{i+1}, smoothstep)`. 높이도 같다. 경고 문턱은 미리보기 간격에서 0.05m. | 채보마다 간격이 달라 툴에서 맞춰도 런타임에서 벌어질 수 있다 — 순간이동은 막고, 저작자는 단차가 있다는 것을 안다. |
| D6 | **기존 패턴 커브(`duelDistanceCurve`/`duelHeightCurve`)는 지운다.** 커브가 든 에셋 11개(Research 1-4)는 삭제 전에 일회성 이관 스크립트로 노드 커브로 옮긴다. 폴백 경로를 남기지 않는다. | 경로가 하나여야 어느 쪽이 도는지 헷갈리지 않는다. |
| D7 | 런타임 시계는 그대로 — `rel`(임팩트 기준)을 만든 뒤 `노드 기준 = rel − nodeEndRel[i]`로 바꿔 읽는다. `nodeEndRel[i] = 노드 i 끝 − 임팩트 = 노드 i 입력 − 마지막 노드 입력`(goodWindow·ImpactOffset이 상쇄된다). | 히트스톱 동결·압축·정지 예산 규칙이 공짜로 유지되고, **씬 값(goodWindow)을 몰라도 된다** — 툴도 노드 간격만 알면 런타임과 같은 값을 만든다. |

## 단계

### Part A — 데이터와 계산
- [x] **Step A-1: `DuelGap` 노드 경로** — `NodeDuelCurve` 직렬화 클래스(`Pattern/Core`)와 순수 함수: `SegmentOf(nodeEndRel, rel)` · `At(curves, nodeEndRel, rel, base, offset)` · `HeightAt(...)`(D5 블렌드 포함) · `StartTime(...)`(노드 0 첫 키 + nodeEndRel[0]) · `EndTime(...)`(마지막 비지 않은 커브 끝 키 + 그 nodeEndRel) · `EndsBehind(...)`(마지막 비지 않은 거리 커브 끝 값 < 0) · `Has(curves)`. 기존 단일 커브 함수는 지운다.
- [x] **Step A-2: 테스트**(`Pattern/Tests`) — 구간 경계에서 주인이 바뀜, 경계 블렌드(경계 직후 앞 값 → 0.1초 뒤 뒤 값, 단차 0이면 블렌드 무영향), 빈 노드 홀드, 노드 0 이전·마지막 이후, 전부 비면 상수, `EndsBehind`·`EndTime`이 마지막 비지 않은 커브를 봄.
- [x] **Step A-3: `Pattern`** — `nodeDuelCurves` 필드, 게터를 `nodeEndRel`을 받는 판으로(`DuelGapAt(rel, base, nodeEndRel)` · `DuelHeightAt` · `DuelCurveStartTime` · `DuelCurveEndTime` · `DuelCurveEndsBehind` · `HasDuelDistanceCurve` · `HasDuelHeightCurve`). `Pattern.NodeEndRel(float[] nodeTimes)` 헬퍼(입력 시각 배열 → D7 값). `OnValidate`: 개수 ≠ 노드 수면 경고(콤보 변주와 같은 문구).

### Part B — 런타임 배관
- [x] **Step B-1: 노드 시각을 계획까지 싣는다** — `Reservation.nodeTimes`(`PatternQueuedInfo.NodeTimes`에서), `DuelPlan.NodeEndRel`. 연타는 노드 1칸이라 그대로 성립.
- [x] **Step B-2: `PlayerCombatMover`** — `TickCurveDrive` · `IsCurveDriving` · `ResumeCurveAfterRoll` · `BeginCurveDrive`가 `plan.NodeEndRel`을 넘긴다. 시계(`ResolveCurveTime`)는 안 고친다.
- [x] **Step B-3: `EnemyDirector`** — `BuildDuelPlan`(시작 시각·도착 간격) · `AssignStandby`(끝 값) · `AssignEngageFormation`(임팩트 간격 = `rel 0`) · `ResolveReservation`(`EndsBehind`)이 `nodeEndRel`을 넘긴다. `DuelDistanceOf`에 인자 하나 추가.
- [x] **Step B-4: 절단면 유도** — `MeshSliceBakerWindow` · `ComboCutPanel`의 `DuelGapAt(0)`: `rel 0`은 언제나 마지막 노드 구간이라 노드 간격과 무관하게 같은 값이다 — `nodeEndRel`은 툴 근사(120 BPM · 1박)로 넘긴다(블렌드가 0초 시점엔 안 걸리므로 결과가 근사에 안 흔들린다).

### Part C — 저작 (3 동작)
- [x] **Step C-1: 노드별 커브 칸** — 기존 `결투 거리 커브` · 높이 커브 줄을 `노드별 거리` 목록으로 바꾼다: 노드마다 거리·높이 `CurveField` 둘 + `+ 커브 만들기`(앞 노드 끝 값으로 시작하는 평평한 직선, 구간 = 앞 노드 끝 ~ 0) · `삭제`. 콤보는 노드 블록 안에도 같은 칸. 툴팁 = "키 시간 = 이 노드가 끝나는 시각 기준 상대초(0 = 노드 입력 + 판정 창). 음수 = 끝나기 전".
- [x] **Step C-2: 프리뷰** — `GapAt(t)`/`HeightAt(t)`가 `NodeRelTime(i)`로 만든 `nodeEndRel`을 넘겨 런타임과 같은 함수를 부른다(블렌드 포함). 현재 `t`의 주인 노드와 그 노드 기준 시각을 한 줄로 보여 준다. `ScrubRange`·`CurveDriveStart`·구동 구간 경고(`WarnCurveOutsideDriveWindow`)를 노드 커브 기준으로.
- [x] **Step C-3: 경계 단차 경고**(D5) · 저장 검사(`IsSynced`) · 저장(리스트를 `SerializedObject`에 쓰기) · 로드(`OnEnable`·패턴 전환)에 노드 커브 반영.
- [x] **Step C-4: `StudioChecks`** — "커브 첫 키가 첫 노드보다 늦음"을 노드 0 커브 기준으로 바꾸고 경계 단차를 점검 목록에 추가.

- [x] **Step C-5: 리치 추정** — 노드 클립의 Impact 프레임에서 칼날 0.75 지점의 루트 로컬 앞쪽 거리(z)를 잰다(`SlashPathAnalyzer`의 샘플링 경로 재사용 — 플레이어 프리팹 · 루트 모션 끔 · `BladePath`). 노드 칸마다 `리치 추정 X.XXm` 한 줄 + `리치로 채우기`(t = 0 키를 그 값으로 — 커브가 없으면 만든다). 노드 클립: 콤보 = 그 노드 변주, 마지막 노드에 결정타 슬롯이 있으면 그것, 그 외 = 키 세트의 그 노드 키 변주 0번(근사). 무기 커브가 없으면 이유를 표시하고 버튼을 끈다. **런타임은 바꾸지 않는다**(커브가 없으면 1.5m).

### Part D — 이관과 정리
- [x] **Step D-1: 이관**(D6) — 일회성 에디터 메뉴 스크립트로 11개 에셋의 패턴 커브를 노드 커브로 옮긴다: 120 BPM · 1박 간격으로 노드 i 구간 `(끝_{i−1}, 끝_i]`을 잘라 노드 i 기준 시각으로 옮겨 담는다(구간 양 끝에 키를 찍어 값 보존, 마지막 노드는 양수 꼬리 포함). 옮긴 에셋과 각 노드 키 수를 이 문서에 남긴다.
- [x] **Step D-2: 삭제** — `Pattern.duelDistanceCurve`/`duelHeightCurve` 필드 · 게터 · 이관 스크립트 · 에디터의 단일 커브 코드. 에셋 YAML에 남은 옛 키는 다음 저장 때 사라진다(직렬화 무시).
- [x] **Step D-3: 문서** — `CLAUDE.md` §11-9 · `docs/!Guides/Guide_CharacterActionTrim.md` 갱신(커브는 노드마다, t = 0은 그 노드가 끝나는 시각, 경계 0.1초 블렌드).

  - *이관 결과(120 BPM · 1박, 키 수 거리/높이, 노드 순):* `Combo_Attack_Combo_01 (2, 5, 4, 6, 3)` 2/0 ×5 · `Pattern(1, 4, 7)` 1/0, 2/0, 3/0 · `Pattern(3, 4, 5)` 1/0, 2/0, 3/0 · `Pattern(4, 1)` 1/0, 5/0 · `Pattern(4, 3, 1, 5, 7)` 1/0, 2/0, 2/0, 3/0, 4/0 · `Pattern(6, 1, 8)` 1/0, 2/0, 3/0 · `Pattern(6, 7, 3, 4)` 1/0, 2/0, 3/0, 4/0 · `Pattern(7, 4)` 1/1, 3/4 · `Pattern(8, 5, 2, 1)` 1/0, 2/0, 2/0, 3/0 · `PatternBlock(1, 4)` 1/0, 3/0 · `PatternBlock(3, 4, 5)` 1/0, 2/0, 3/0. 구간 양 끝 키를 옛 커브 값으로 찍어 경계 단차 0. 이관 스크립트는 실행 후 삭제했다.

### Part E — 검증
- [x] **Step E-1:** `game-qa-tester` → `docs/DuelDistanceCurve/QA_NodeDuelCurve.md`. 중점: 노드 간격이 다른 두 채보에서 같은 패턴의 노드별 간격이 같게 나오는지, 노드 경계 단차가 0.1초에 이어지는지(순간이동 없음), 히트스톱 중 미끄러짐 없음, 끝 값 음수 → 축 뒤집기, 다수 교전 배치 원점, 이관한 11개의 화면 변화(120 BPM · 1박이 아닌 채보에서는 예전과 달라지는 것이 정상).

## 남은 주의
- 이관은 미리보기 간격(120 BPM · 1박)으로 자르므로 **그 간격이 아닌 채보에서는 이관 전과 그림이 다르다** — 그 차이가 바로 이 개편의 목적(키가 초가 아니라 노드에 붙는다)이다. 11개는 이관 후 툴에서 한 번씩 눈으로 확인을 권한다.
