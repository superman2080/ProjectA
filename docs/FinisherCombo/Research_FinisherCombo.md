# Research — 특별 처치 재설계 (FinisherCombo)

방향(사용자 결정, `docs/KeySlashCombat/Todo_KeySlashCombat.md` 7번): **합친 안**.
- 채보가 사슬 처치 엔트리 뒤에 연출 칸(박 수)을 예약한다.
- 정예는 노트 수보다 많은 체력을 가진다.
- 사슬 전체가 정타면 특별 처치가 그 칸에서 남은 체력을 깎는다. 실패하면 잔여 패턴이 그 칸에서 갚는다.
- 저작은 `Tools/Pattern Action Editor`가 맡는다.

## 1. 지금 특별 처치가 동작하는 방식 (docs/KeySlashCombat Step 4)

| 단계 | 위치 | 내용 |
|---|---|---|
| 후보 표시 | `ChartPlayer.BuildCursors` | 처치 엔트리이면서 공격·비연타이고, 다수 교전(`EngagedCount > 1`)이거나 정예 사슬이면 `EnemyCue.finisher = true`(`[NonSerialized]`). |
| 사슬 정타 추적 | `EnemyDirector` | 사슬 첫머리 배정(`BindReservation`)에서 `chainAllMatched = true`. 첫 변칙타·놓친 노드(`HandleFirstMiss`)에서 false. |
| 적 쪽 확정 | `EnemyDirector.BindReservation` | `r.finisherSolo = cue.finisher && chainAllMatched`. 이때 적은 견제·합 없이 가드로 선다. |
| 플레이어 결정타 | `CharacterActionPlayer.SchedulePendingSuccess` (`OnJudgeTargetBegan`) | `info.Finisher && ChainAllMatched`이면 `Pattern.PlayerAttack`을 `Deadline + ImpactOffset`에 임팩트가 오도록 **예약**한다. 시작은 대개 마지막 노드보다 이르다. 첫 미스(`OnJudgeTargetFirstMiss`)에서 예약을 거둔다. |
| 처치 | `EnemyDirector.ResolveReservation` → `KillsNow` | 처치 엔트리에서 `owed == 0`이면 처치. 사망 클립 = 패턴 `EnemyDeath`, 절단 = 패턴 `BladePlane` 한 장. |

### 문제

- **연출이 1박보다 길면 시간이 없다.** 결정타 예약이 임팩트(= 마지막 노드 + `goodWindow`)에서 역산된다. 그래서 긴 연출은 와인드업이 마지막 노드 입력 구간과 겹친다. 끝난 뒤의 꼬리는 다음 엔트리와 겹친다. 다음 키 입력의 베기가 그것을 끊는다(`CharacterActionPlayer.HandleKeySlash`의 `finalStarted` 가드는 결정타가 **시작한 뒤**에만 키 베기를 막는다).
- **"정타 = 원콤"이라 특별 처치가 깎을 체력이 없다.** 사슬 HP = 공격 노트 × `matchDamage`라, 전부 정타면 마지막 노드에서 이미 0이다. 연출은 체력과 무관한 장식이다.
- **절단이 한 장이다.** 여러 번 베는 연출이어도 `Pattern.BladePlane` 한 장으로 갈라진다.

## 2. 체력과 잔여

- `EnemyCue.chainHealth`(`[NonSerialized]`)를 `ChartPlayer.BuildCursors`가 사슬 첫머리에 찍는다(= 사슬 공격 노트 합 × `MatchDamage`). `EnemyDirector.BindReservation`이 사슬 첫머리 배정 때 통째로 잡는다(`owed`).
- 깎기: `HandleNodeJudged` → `SpendHealth`(정타 2 · 변칙타 1). 표시는 `HitShowTime`으로 미룬다(docs/DeferredHealthBar).
- **⚠ 체력은 완료 이전(노드 판정)에 확정된다.** `ChartPlayer`·`EnemyDirector`·`FinaleSilhouetteDirector`가 같은 완료 이벤트를 구독하는데, 구독 순서와 무관하게 같은 값을 읽어야 하기 때문이다(docs/EnemyHealth Research §4). 새 규칙도 이 불변식을 지켜야 한다.
- 잔여: `ChartPlayer.HandlePatternComplete`에서 처치 엔트리이고 `OwedHits > 0`이면 `InsertResidual`을 부른다.
  - 노트 수 = `ceil(owed / MatchDamage)`이고, `ResidualSplit`로 나눈다.
  - 템플릿은 그 채보에서 쓰인 공격·비연타·같은 교전 인원 중에서 고른다.
  - 묶음 길이 L(대기 `retryGapBeats` + 노드들 + 여유, 박 격자 올림)을 **`chartOffset += L`로 뒤 채보 전체를 민다**. 이미 큐에 오른 다음 엔트리는 다음 `Update`에서 취소된다.

## 3. 채보와 저작

- `SongChartEntry`: `template`, `onsetTimes`, `exposureDurations`, `spawnTimes`, `enemyCue`. 칸을 표현할 필드는 없다.
- 굽기 툴 `PatternChartWindow`: Linear(온셋 분석)와 Loop(격자) 두 모드이고, 저장 검증 `ValidateForSave`는 두 모드가 같이 쓴다.
  - 인접 엔트리 간격 검사(`CheckSpacing`)는 Loop에서 중단, Linear에서 경고다(CLAUDE.md §5).
  - `정예 사슬` 토글은 처치 엔트리에만 켤 수 있다.
- `Tools/Pattern Action Editor`(2528줄)에 이미 있는 것:
  - 결정타 슬롯(`PlayerAttack`)과 적 슬롯(`EnemyDeath` 등)을 짝으로 미리보기
  - Start/Impact/End 마크, `+ Mark Extra`(추가 칼질, 다중 히트스톱), 정지 예산 표시
  - 박 필드(`DrawBeatsField` — 합·견제 슬롯용), 거리 커브, 라이브러리 연결
- 키 베기 툴(docs/KeySlashTool)이 공용으로 연 것:
  - `MeshSliceBakerWindow.TryDeriveImpactPlanes`(임팩트마다 면 하나, 골반 기준 운반)
  - `BakeForPlanes`, `CountPieces`, `SliceMatch.ScoreSet`(여러 장 매칭)
  - `KeySlashSet.DefinitionCut`(정의별 면). 패턴 쪽에는 아직 여러 장이 없다(`Pattern.BladePlane` 한 장).

## 4. 시간 축

- 임팩트 앵커 = `Deadline + Pattern.ImpactOffset`. 플레이어 결정타·적 사망 클립·절단·카메라·히트스톱·임팩트음이 전부 같은 식(`info.ImpactTime()`)을 쓴다.
- `ImpactOffset`은 패턴 소유 값이고, 지금 전 패턴이 0이다(QA_KeySlashTool 관찰).
- 다중 히트스톱(§7-3-1): 결정타 클립의 `extraImpactTimes`마다 정지가 걸린다. 정지 예산만큼 일찍 시작하고, 마지막 베기가 앵커에 온다. `CharacterActionPlayer.OnExtraImpact` → `HitStopDirector`.
- 엔트리 간 최소 입력 간격은 0.4초이고, 노출(0.5초) > 간격이라 다음 패턴이 미리 큐에 오른다(§3).

## 5. 종료·실루엣

- `ChartPlayer` 종료: 남은 엔트리 0·진행 중 0 → `outroHold`(1.5초) → 실루엣이 `IsBusy`면 대기 → 페이드. 칸이 1.5초보다 길면 연출 도중 페이드가 시작될 수 있다.
- 마무리 실루엣(§14)은 마지막 엔트리 완료 + 체력 0에서 `info.ImpactTime()`에 무장한다. 마지막 엔트리가 특별 처치면 실제로 갈라지는 순간이 칸 끝으로 옮겨진다.

## 6. 정리 — 바뀌어야 하는 지점

1. **칸의 길이**를 누가 갖는가. 연출의 성질(클립 길이)이니 패턴이 갖는 것이 자연스럽다. 채보는 그만큼 비워야 한다.
2. **정예 보너스 체력**을 누가 갖는가(적 종류의 성질 → `EnemyDefinition`).
3. **"특별 처치가 갚는다"를 노드 판정 시점에 확정**해야 한다(완료 시점 불변식, §2).
4. **연출 재생 시작**을 예약(임팩트 역산)에서 칸 시작(마지막 노드 판정 후)으로 옮긴다. 성패가 확정된 뒤에만 시작하니 첫 미스 취소 경로가 필요 없어진다.
5. **잔여 삽입이 칸을 먼저 쓴다** — 밀기 = max(0, L − 칸).
6. **여러 장 절단**을 패턴 결정타에도 연다(키 베기와 같은 도구).
7. **종료 대기**가 칸 끝까지 기다려야 한다.
