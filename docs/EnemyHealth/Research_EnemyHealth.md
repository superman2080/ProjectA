# Research — EnemyHealth (적 체력 · 잔여 패턴 · 재시도 대체)

상위: `docs/DuelStandoff/Plan_DuelStandoff.md` · 확정 요구: `docs/DuelStandoff/Research_DuelStandoff.md` §7-1

## 0. 요구 (사용자 확정)

- 적 체력 = **처치 엔트리의 노트 수 + 같은 사슬의 앞선 비처치 엔트리(방어 제외)의 노트 수**.
- **Good/Perfect 노트 하나당 1 감소**(Miss는 안 깎는다).
- 처치 엔트리가 끝났는데 남았으면 **잔여분만큼의 노트를 가진 랜덤 패턴을 끼워 넣어** 계속한다. 잔여 1은 **2노드 패턴으로 올림**.
- **체력이 재시도(되감기)를 대체한다.**

## 1. 지금 처치는 어떻게 정해지는가

`EnemyDirector.ResolveReservation`(`OnPatternComplete` → `info.AllCorrect`):

```
chainHits++ ; if (성공) chainSuccesses++
처치 = killOnSuccess && 성공 && chainSuccesses >= ceil(chainHits × chainKillRatio)
killOnSuccess 엔트리를 해결하면(처치 못 해도) 카운터 0으로 접기
```

- 단위가 **엔트리 성패**(bool)다. 노트 단위 정보는 안 쓴다.
- `chainKillRatio`는 **이미 죽은 노브**다 — Loop에서는 사슬 전체가 되감기므로 모든 타가 결국 성공한다(CLAUDE.md §16). 굽기 툴도 그렇게 경고한다(`PatternChartWindow.cs:964`).
- 처치는 **교전 상대 전원 또는 아무도**(`engagedScratch`, §11-6).

## 2. 지금 재시도는 어떻게 도는가 (`ChartPlayer`)

- `HandlePatternComplete`: `consumed = AllCorrect || template.HitsOnFail` → 아니면 `RequestRetry`.
- `RequestRetry`: 사슬 머리(`chainHead`)부터 엔트리를 `pending`에 되돌리고, `chartOffset += CeilToGrid(지금 − 머리 스폰) + retryGapBeats × 박` — **채보 시계만 되감고 오디오는 안 건드린다**. 격자 올림으로 드리프트를 박의 정수배로 묶는다.
- 이미 큐에 오른 패턴(언제나 최대 1개)은 **다음 `Update` 첫머리**에서 `CancelQueuedPatterns()`로 회수(디스패치 안에서 부르면 구독자 순서 문제).
- 재시도본은 `Dispatch`의 `cursor.experienced` → `SetPattern(..., isRetry)` → `IsRetry` → **채점 제외**(§12)·**실루엣 카운트 제외**(§14).
- `OnPatternRetried` 이벤트는 **구독자가 0**이다.

**이 배관(시계 되감기 · 큐 회수 · `IsRetry` 표식 · cue 재투입)이 잔여 패턴 삽입에 거의 그대로 쓰인다.** 다른 점은 *무엇을* `pending`에 넣느냐뿐이다 — 사슬 사본 대신 새로 만든 엔트리.

## 3. 노트 수의 정의 — 이미 한 곳에 있다

`ScoreDirector`(라인 159·328): 연타면 `MashTargetHits`, 아니면 `AllData.Count`. 체력도 같은 정의를 쓴다(연타의 득점 타격이 곧 `OnJudged(Perfect)`라 감소도 자연히 맞는다).
- ⚠ `OnJudged`에는 **어느 패턴의 노트인가**가 없다 → Step 0의 `OnNodeJudged`(DuelStandoff 상위 Plan)가 필요하다. 연타는 `OnMashHit`(`Scored`)이 같은 정보를 싣는다.

## 4. 시점 문제 — 순서에 기대지 않는 설계가 가능하다

- 체력은 **노드 판정 순간**(`OnNodeJudged`)에 깎인다 = 완료(`OnPatternComplete`) **이전**. 그래서 완료 시점에 체력은 이미 확정돼 있고, **`ChartPlayer`·`EnemyDirector`·`FinaleSilhouetteDirector`가 같은 완료 이벤트에서 그 값을 읽어도 구독 순서와 무관하게 같은 답**을 얻는다(§16이 경계한 "디스패치 순서" 부류를 원천 회피).
- 단, 완료 핸들러 안에서 **체력을 바꾸는 쪽이 있으면 안 된다** — 처치(0)는 바꿀 필요가 없고, 잔여 이월(Loop)도 안 바꾼다. 리셋은 Linear(이월 없음)의 사슬 끝에서만 일어나는데 그때는 삽입이 없어 읽는 쪽이 없다.

## 5. 깨지는 곳

| 위치 | 지금 | 체력 도입 후 |
|---|---|---|
| `FinaleSilhouetteDirector` 게이트 | 완료 수 ≥ 엔트리 수 && `AllCorrect` | **마지막 엔트리를 `AllCorrect`로 끝내도 앞선 사슬 미스로 체력이 남을 수 있다** → 잔여 패턴이 뒤에 오는데 실루엣이 `timeScale = 0.1`을 건다 = **판정이 남은 상태의 timeScale**(§14 근거 붕괴). 또 잔여 1을 2노드로 올린 패턴은 1타만 맞혀도 처치인데 `AllCorrect`가 거짓이라 실루엣이 영영 안 나온다 |
| `ScoreDirector` | 재시도본 제외 | 삽입본도 `IsRetry`로 넘기면 그대로 제외된다(총 노트 수는 채보 기준 유지) |
| `EnemyDirector.chainKillRatio`·`chainHits`·`chainSuccesses`·`RequiredHits` | 처치 판정 | 체력으로 대체 → 삭제 |
| `ChartPlayer.RequestRetry`·`chainAttempts`·`OnPatternRetried`·`EntryCursor.chainHead` | 재시도 | 삭제(삽입이 대체) |
| 굽기 툴 | `재시도`/`통과` 배지 · `chainKillRatio` 필드·배지 · ③④ 간격 검사의 근거 문구("재시도 취소") | `체력 N` 배지 · 비율 필드 삭제 · ③④는 **삽입도 큐 회수를 쓰므로 그대로 필요**(문구만) |
| 튜토리얼 드릴(`PatternDrillStep`) | 자체 재시도 | `ChartPlayer`를 안 거치므로 삽입 없음. 체력은 사슬 끝에서 리셋되는 경로(Linear와 같은 경로)를 타야 누적되지 않는다 |
| 다수 교전(`engageOffsets`) | 처치는 전원 | 체력은 **교전 하나에 하나**(전원 공유). 삽입 패턴의 교전 인원이 다르면 배정이 어긋난다 → 같은 인원만 후보 |

## 6. 끼워 넣을 패턴의 후보

- 런타임은 지금 `SongChart.patternPool`을 안 읽는다(툴 전용). 후보는 **그 채보의 엔트리에 실제로 쓰인 템플릿**에서 뽑는 것이 가장 단순하다 — 곡과 어울린다는 검증을 이미 거쳤고, 프리웜(절단 세트·이펙트 풀)도 그 템플릿 기준으로 이미 돼 있다(§5 "곡 도중 Instantiate 금지").
- 조건: `Attacker.Player` · 연타 아님 · 상호 공격 아님(`>>>`) · 교전 인원이 처치 엔트리와 같음 · 노드 수 = 잔여.
- 그 노드 수가 후보에 없거나 잔여가 최대 노드 수보다 크면 **나눠서** 여러 개를 잇는다(각 ≥ 2).
