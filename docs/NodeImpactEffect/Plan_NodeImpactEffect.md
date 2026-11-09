# Plan — 노드마다 칼이 닿는 순간의 이펙트 (NodeImpactEffect)

> 근거: `Research_NodeImpactEffect.md`. 피드백은 `>>>`로 남겨 주세요. **이 Plan이 확정되기 전에는 코드를 고치지 않는다.**

## 결정

| # | 결정 | 이유 |
|---|---|---|
| D1 | **새 타이밍 `EffectTiming.NodeImpact`**(enum 끝). 노드 입력이 **적중(정타·변칙타)** 하면 그 입력의 칼이 닿는 순간(`KeySlashPlayback.Resolve(...).ImpactAt`) + `timeOffset`에 발사한다. `nodeIndex` ≥ 0이면 그 노드만, 음수면 모든 노드(`NodeHit`와 같은 규칙). | 노드 단위 "칼이 닿는 순간"을 표현하는 유일한 방법. 시각은 플레이어 베기·적 맞는 동작과 **같은 함수·같은 입력**에서 나온다. |
| D2 | **새 조건 `EffectCondition.Matched`(정타) · `OffKey`(변칙타)**(enum 끝). 노드 결과를 뜻하며 **`NodeImpact`에서만** 유효하다. 반대로 `Success`·`Parry`·`Evade`는 `NodeImpact`에서 무효. `Always` = 적중한 노드 전부. | 패턴 결과 조건(`Parry` = 적이 막음)과 이름을 섞지 않는다 — 뒤에 읽을 때 오해가 없다. |
| D3 | **놓친 노드(`Missed`)는 만들지 않는다.** 쓸 계획이 없고, 필요해지면 enum 끝에 붙이면 기존 데이터에 영향이 없다. | YAGNI. |
| D4 | **다음 입력이 앞 베기를 끊으면 그 노드의 예약도 지운다**(그 칼은 안 닿는다). 규칙은 `EnemyDirector.HandleKeySlash`와 같다 — 새 `OnKeySlash`가 오면 아직 발사 안 된 `NodeImpact` 예약을 버린다. | 칼이 안 닿았는데 스파크가 튀면 안 된다. |
| D5 | 변주는 `EnemyDirector`의 `KeySlashSet`을 쓴다(공개 게터 하나 추가). 새 씬 배선을 만들지 않는다. 세트가 없으면 `NodeImpact`가 조용히 비활성(기존 규율). | 진실의 원천 하나. |
| D6 | 헛손질·연타 입력은 무시한다. 방어 패턴에서도 플레이어 키 베기가 나가므로 그대로 발사한다(조건은 그 노드 결과). | 칼이 실제로 나가는 곳에는 다 뜬다. |

## 단계

### Part A — 데이터 (`Pattern/Core/PatternEffectCue.cs`)
- [x] **Step A-1:** `EffectTiming.NodeImpact`, `EffectCondition.Matched`·`OffKey`를 enum 끝에 추가(주석에 "끝에 있어야 한다").
- [x] **Step A-2:** 게터 — `IsNodeCondition`(Matched·OffKey), `IsEventDriven`에 `NodeImpact` 포함, `NeedsOutcome`은 패턴 결과 조건만(Success·Parry·Evade) 뜻하도록 정리, `MatchesNode(KeySlashKind)`(Always → 적중 전부, Matched → 정타, OffKey → 변칙타, 그 외 false), `IsConditionValidForTiming`(NodeImpact ↔ 노드 조건 짝, 나머지 타이밍은 노드 조건 금지).
- [x] **Step A-3:** 테스트(`PatternEffectCueTests`) — 조건 짝 규칙, `MatchesNode`, 기존 조건의 `NeedsOutcome`·`IsTimingValid` 회귀.

### Part B — 런타임 (`Effect/PatternEffectDirector.cs`)
- [x] **Step B-1:** `OnKeySlash` 구독. 처리 순서: ① 아직 발사 안 된 `NodeImpact` 예약을 전부 버린다(D4) ② `Lands`가 아니거나 `Mash`면 끝 ③ `KeySlashSet.Resolve(info)` → `KeySlashPlayback.Resolve(variant.clip, info, Time.time, Time.deltaTime).ImpactAt` ④ 그 패턴의 `NodeImpact` 큐 중 노드가 맞고 `MatchesNode(info.Kind)`인 것을 `ImpactAt + timeOffset`에 예약(지금보다 이르면 즉시 발사).
- [x] **Step B-2:** 예약은 기존 `reservations`를 쓰되 결과 칸이 필요 없는 독립 예약(런 없음)으로 둔다 — 취소(`Cancelled`)·`OnAllPatternsCleared`에서 같이 버린다. *구현 메모: 런이 필요 없어 `reservations`가 아니라 별도 리스트(`nodeImpacts`)로 들었다 — `Update`의 런 카운트(`run.pending`)를 건드리지 않으려고. 취소된 패턴은 입력이 없었으므로 그 예약도 없다.*
- [x] **Step B-3:** `EnemyDirector.KeySlashSet` 공개 게터(D5).

### Part C — 검증
- [x] **Step C-1:** `Pattern.ValidateEffectCues` · `StudioChecks`: 타이밍과 조건 짝이 틀리면 경고(NodeImpact + Success/Parry/Evade, 그 외 타이밍 + Matched/OffKey). `nodeIndex` ≥ 노드 수 경고는 `Node`와 같게.

### Part D — 툴 (`PatternEffectWindow`)
- [x] **Step D-1:** 노드별 칼이 닿는 시각(미리보기) — 콤보는 `TryComboNode`의 `play.ImpactAt`, 비콤보는 그 노드 키의 변주 0번으로 같은 함수. 마지막 노드는 t = 0.
- [x] **Step D-2:** `ResolveCueTime`: `NodeImpact`는 지금 `t` 이전 가장 최근 대상 노드의 칼 닿는 시각 + offset(없으면 첫 대상 노드) — 프리뷰 파티클이 노드마다 다시 터진다. 타임라인에 대상 노드마다 막대를 그린다(사건 큐 제외 규칙에서 빼낸다).
- [x] **Step D-3:** 조건 드롭다운을 타이밍에 따라 거른다 — `NodeImpact`면 `성패와 무관(적중 전부)`·`정타`·`변칙타`, 그 외는 지금 목록. 색·라벨 추가. 목록 라벨 `NodeImpact[i]`/`NodeImpact[전부]`.
- [x] **Step D-4:** 칼날 경로 우클릭 오프셋 집기가 `NodeImpact`에서도 동작(기준 = 그 노드의 칼 닿는 시각). 안내 문구(정타·변칙타는 입력 순간 확정, 끊긴 베기는 안 뜸).

### Part E — 문서 · 검증
- [x] **Step E-1:** CLAUDE.md §7-4 · `docs/!Guides/Guide_PatternEffectTool.md` 갱신.
- [x] **Step E-2:** `game-qa-tester` → `docs/NodeImpactEffect/QA_NodeImpactEffect.md`. 중점: 정타·변칙타 조건 분기(F4 변칙타 디버그 입력), 콤보 노드마다 칼 닿는 순간 발사, 다음 입력이 끊은 베기의 이펙트 취소, 마지막 노드 = 절단 순간, 기존 큐(시각 큐·`NodeHit`·`MashHit`) 회귀, enum 서수 보존(기존 패턴 큐가 안 밀림).
