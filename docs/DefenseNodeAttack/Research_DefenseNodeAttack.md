# Research — 방어 패턴: 적이 노트마다 베지 않음 · 방어 성공에 적이 죽음

> 증상 (BattleScene, `BattleBGM_Rhythm_NoBreak_Lv5`)
> 1. 적 공격(방어 패턴, `Attacker.Enemy`)에서 적이 노트마다 베지 않고 **끝에 한 번만** 벤다.
> 2. 방어 패턴을 **성공했는데 적이 죽는다**.

## 1. 증상 1 — 적이 노트마다 안 벤다

### 노드마다 적 클립이 나오는 경로는 둘이다
| 경로 | 언제 | 클립 출처 | 코드 |
|---|---|---|---|
| 키 반응 | 플레이어가 **입력**한 노드(적중) | 키 세트 막기 변주의 적 클립 `KeySlashSet.Slot.guardVariants[k].enemyClip` | `EnemyDirector.PlayKeyReaction` (guard 분기) |
| 적 합 | 노드마다 **반드시**(입력 또는 창 끝 대체 재생) | `Pattern.enemyExchangeClips[i]` (노드 0 … n−2) | `EnemyDirector.HandleExchangeCue` → `EnemyView.PlayExchange` |
| 결정타 | 마지막 노드 | `Pattern.enemyAttack` (임팩트 = `Deadline + ImpactOffset` 정렬) | `AssignAttack` |

- 방어 패턴의 키 반응은 **막기 변주에 적 클립이 있을 때만** 튼다 — `defaultEnemyClip`(맞는 동작)으로 폴백하지 않는다(docs/KeyGuard D4, 공격 대신 맞는 그림이 되므로).
- 키 반응이 나간 노드는 적 합을 건너뛴다(`head.keyReactionNode`).

### 실제 데이터
- `PatternBlock(1, 4)` · `PatternBlock(3, 4, 5)`(프로젝트의 방어 패턴 전부): `enemyExchangeClips` 칸이 **전부 비어 있다**(clip = 0). `enemyAttack`만 있다.
- `KeySlashSet.asset`: 키 9개의 `guardVariants`가 각 1개씩 있고 플레이어 막기 클립은 있지만 **`enemyClip`이 9개 모두 비어 있다**.

→ 노드 0 … n−2에서 적이 틀 클립이 어디에도 없다. 남는 것은 마지막 노드의 `enemyAttack` 하나다 = "끝날 때 한 번".
**코드 결함이 아니라 저작 누락이다.**

### 데이터를 채워도 남는 어긋남
- 적 합은 **노드 시각에 클립 Start부터** 튼다(입력이면 그 순간, 늦으면 따라잡기). 그래서 적 칼은 노트보다 `(Impact − Start) / 배속` 늦게 닿는다.
- 플레이어 막기(키 베기)도 Start부터라 칼이 같은 식으로 늦지만, **두 클립의 Start→Impact가 달라** 막는 순간과 적 칼이 닿는 순간이 어긋난다.
- 키 반응 경로는 `KeySlashPlayback.ResolveEnemy`로 **적 임팩트를 플레이어 임팩트에 맞춘다**(맞는 동작과 같은 함수). 그런데 막기 변주에 적 클립이 없으면 이 경로를 못 탄다.
- 그래서 지금 구조로 맞추려면 **같은 적 공격 클립을 두 곳**(패턴 합 칸 + 키 세트 막기 변주 9개 키 × 변주 수)에 저작해야 한다. 키 세트 쪽은 패턴과 무관한 키 단위라 "이 패턴의 적은 이렇게 벤다"를 표현하지도 못한다.

## 2. 증상 2 — 방어 성공에 적이 죽는다

### 처치 판정
- `EnemyDirector.ResolveReservation`: `r.cue.killOnSuccess && KillsNow(r, success)`면 처치.
- `KillsNow`: 방어 엔트리면 `owed == 0 && playerSucceeded` (주석: "방어 엔트리가 처치 엔트리면 체력과 성공 둘 다 본다(예전 조건 유지)").
- 체력: `ChartPlayer.BuildCursors`가 사슬(= `killOnSuccess == false`가 이어지다 `true`에서 끝)마다 공격 노트 합 × `matchDamage`를 첫머리에 찍는다. **방어 노트는 0**(`NotesOf`).

→ 방어 엔트리 하나가 `killOnSuccess = true`면 **길이 1 사슬, 체력 0**이 된다. 성공하는 순간 `owed == 0 && success` → 처치.

### 실제 데이터
| 채보 | 엔트리 | `killOnSuccess`가 켜진 방어 엔트리 |
|---|---|---|
| `BattleBGM_Rhythm_NoBreak_Lv5` (BattleScene `debugChart`) | 53 | 10, 31, 32, 45 |
| `Dreamer (BEAUZ & Heleen Remix)_Lv20` | 119 | 15, 25, 29, 42, 49, 54, 60, 61, 85, 89, 113, 114 |

- 두 채보 다 **엔트리 전부가 `killOnSuccess = 1`**이다 — `Pattern Studio › 6 채보 배치`의 일괄 도구 `killOnSuccess 전부 켜기`(`PatternChartWindow`)가 역할을 안 보고 켠 것으로 보인다.
- 저장 검사(`ValidateForSave`)는 "마지막 엔트리가 통과(방어) 패턴"만 막고 **중간 방어 엔트리의 처치는 검사하지 않는다**.
- 부수 효과: `ChartPlayer.CountKills`가 이 엔트리들도 처치 수로 세서 **무대 총원이 그만큼 많다**(방어 성공으로 죽어야 숫자가 맞는 상태). 방어를 실패하면 그 적은 안 죽고 → 마지막에 `Linear`면 `DissolveAll`, `Loop`면 잔여 삽입이 없어(방어 제외) 총원과 처치 수가 어긋난다.

### 방어 처치를 의도하는 설계가 있는가
- 스토리(`Story_Revenge.md` §8-1): "선공하는 적은 **공격을 막은 뒤 처리**(방어 패턴 → 처치)" — 막기 다음에 오는 **공격 패턴**이 처치한다.
- 탐색 전투(`ExploreBoutSequencer`)는 마지막 공격·잔여만 `killOnSuccess`다 — 방어로 죽이지 않는다.
- 런타임의 "방어 처치 엔트리" 분기는 체력 도입 전 처치식(성공 = 처치)을 남긴 것이다. 지금 이 분기를 쓰는 정상 데이터는 없다.

## 3. 관련 코드 위치
- `Enemy/EnemyDirector.cs` — `HandleKeySlash` · `PlayKeyReaction`(guard 분기) · `HandleExchangeCue` · `ResolveReservation` · `KillsNow`
- `Pattern/KeySlashSet.cs` — `Resolve(info)` · `IsGuard` · `guardVariants`
- `Pattern/KeySlashPlayback.cs` — `Resolve` / `ResolveEnemy`(두 배우 임팩트 정렬)
- `ChartGen/ChartPlayer.cs` — `BuildCursors` · `NotesOf` · `CountKills`
- `ChartGen/Editor/PatternChartWindow.cs` — 일괄 도구(`killOnSuccess` 전부 켜기 / 매 N번째 / 사슬로 굽기) · `ValidateForSave`
- `Studio/Editor/StudioChecks.cs` — 패턴 점검 목록
