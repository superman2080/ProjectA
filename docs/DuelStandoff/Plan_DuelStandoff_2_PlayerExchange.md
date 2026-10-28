# Plan 2 — PlayerExchange (노드 하나 = 플레이어 합 클립 하나)

상위: `Plan_DuelStandoff.md`(노드 i ↔ 클립 i 대응 · 박 → 배속) · 선행: Step 0-b(`OnExchangeCue`) · Plan 1(`ClipAlignment.beats`, `BeatClip`)

## 목표

정답 노드가 Good/Perfect로 판정될 때마다 플레이어가 **그 노드의 합 클립**을 **지정 박 수만큼** 재생한다. **끝까지 입력이 없으면(창이 닫힐 때까지 Good/Perfect가 없으면) 그 노드의 예정 시각에 맞춰 밀림 짝의 플레이어 클립을 대신 재생한다**(상위 Plan "대체 재생" · "밀림 짝"). 다음 노드의 합이나 결정타가 오면 끊긴다. 결정타(§6)는 그대로다.

## 설계 결정

### D-1. 리드인을 '노드 반응'으로 바꾼다 — 별도 기능을 새로 만들지 않는다

- `Pattern.playerLeadInClips` → **`playerExchangeClips`**(`[FormerlySerializedAs("playerLeadInClips")]`). 원소 i = 노드 i의 합.
- **쓰던 템플릿이 0개라**(Research §7-2) 의미를 바꿔도 마이그레이션이 0이다.
- 예약형 리드인 경로(`ClipSequence.ResolveRatio`로 비율 `k`를 구해 임팩트에서 역산하는 것)는 **삭제한다**. 두 모델을 같이 두면 "리드인인가 합인가"가 패턴마다 갈려 툴·런타임이 분기를 두 벌 든다.
- 리스트 길이 규칙: **노드 수 − 1**이 의미 있는 최대다(마지막 노드에는 합이 없다). 더 길면 `OnValidate`가 경고하고 넘친 원소는 무시한다. 짧으면 그 뒤 노드에는 합이 없다(정상 — 일부 노드만 합을 줄 수 있다).
- **방어 패턴(`Attacker.Enemy`)에서도 같다** — 원소 i는 노드 i에서 적의 칼을 **받아내는** 동작(속성 = 수비, Plan 1 D-5)이고 결정타는 `PlayerParry`다. 재생 규칙·시계·도착 마감이 한 줄도 갈리지 않는다.
- **연타 패턴은 쓸 수 없다**(`OnValidate` 에러 — 연타는 `mashHitClips`가 같은 일을 이미 한다). 기존 "연타는 리드인 못 쓴다"와 같은 자리.

### D-2. 재생 규칙

| 상황 | 동작 |
|---|---|
| `OnExchangeCue`(노드 i, `ByInput = true`), 원소 i 있음 | 원소 i를 **배속 `BeatClip.PlaySpeed(L, beats, bpm)`**로 처음부터 재생. `beats == 0`이면 저작 배속 그대로 |
| `OnExchangeCue`(노드 i, `ByInput = false`, `MissPairIndex ≥ 0`) — 창이 닫힐 때까지 입력 없음 | **`MissSet[MissPairIndex].player`**(패턴 세트 또는 공용 세트 — 해석은 `PatternHandler`가 이미 했다)를 그 클립의 박 배속으로, **`(Time.time − NodeTime) × 배속`만큼 앞으로 감아** 시작한다 → 예정 시각에 시작한 것과 같은 프레임이 보인다 |
| 같은 신호, `MissPairIndex == −1`(패턴 세트도 공용 세트도 없음) | 원소 i를 같은 방법(감아 시작)으로 재생 — 최종 폴백 |
| 노드 i가 Miss·오답 | 그 순간에는 아무것도 안 한다 — 창이 닫히면 대체 재생이 낸다 |
| 원소의 박이 다 지남 | 아무것도 안 한다 — 클립은 트림 뒤로 이어지고 다음 것이 끊는다 |
| 결정타 예약 시각 도달(`pendingScheduleStart`) | 원소를 끊고 결정타 — **이어지는 시퀀스로**(`continuesSequence: true`) |
| 결정타가 이미 시작한 뒤 온 신호 | 버린다(상위 Plan — 결정타가 늘 이긴다) |
| 다른 패턴의 노드(큐 뒤쪽) | 무시 — `info.Template`이 지금 판정 대상과 다르면 버린다(Step 0 페이로드로 판단) |

- **BPM은 `ChartPlayer.Bpm`에서 읽는다**(이미 공개). 0 이하면 박을 무시하고 저작 배속(= `PlaySpeed`의 bpm 가드).
- **첫 합은 새 액션으로 들어간다**(`continuesSequence: false` — 레이어 블렌드 인·스윙 발행). 둘째부터와 결정타는 **이어지는 시퀀스**다. §6-1의 "건너뛰는 여섯"(복귀 스케줄·블렌드·Release 래치·`hitStopped`·스윙 재발행·헤드 리셋) 표를 그대로 쓴다 — **이 표가 이번 작업에서 가장 잘 깨지는 곳**이다.
- **실패해도 칼은 나간다(§6)가 합까지 넓어진다** — 놓친 노드도 대체 재생으로 동작이 나오고(밀림), 결정타 예약은 예전처럼 미스로 취소되지 않는다.
- 밀림 짝의 플레이어 클립도 합 원소와 **같은 재생 경로**(`PlayExchangeElement`가 `ClipAlignment`를 받는다)를 탄다 — 시퀀스 이음·블렌드 규칙이 그대로다. 원소 번호가 아니라 클립을 넘기도록 시그니처를 잡는다.
- ⚠ **감은 양이 원소의 박 길이보다 길면**(박이 아주 짧은 원소 + 느린 프레임) 그 원소는 건너뛴다 — 끝난 동작을 한 프레임 보여 주면 깜빡임이다.
- ⚠ 대체 재생이 첫 합이면 레이어 블렌드 인이 감은 시작 위치에서 일어난다 — 블렌드 시간(짧은 크로스페이드)이 `goodWindow`보다 길지 않으면 눈에 안 띈다.

### D-3. 시계 — 합은 거리 커브·임팩트 헤드를 움직이지 않는다

- `headAuthored`/`impactAuthored`(§6-1)는 **결정타만** 센다. 합 원소 재생 중에는 `playingImpactAlignTime = NaN` → `DuelCurveTime`이 `NaN` → 거리 커브는 홀드(§11-9 "액션이 없으면 NaN → 구동 정지"). 합은 이동이 없는 제자리 공방이라 이게 맞다.
- 그 결과 `ClipSequence.AuthoredSpan(leadIn, final)`은 언제나 `AuthoredImpactSpan(final)`과 같아진다 → **결정타 정렬 식이 예전 단일 클립 경로로 돌아간다**(§6-1이 "리드인이 비면 대수적으로 동일"이라 못박은 그 경로).
- **정지 예산(§7-3-1)도 결정타 것만** 센다. 합 원소의 `extraImpactTimes`는 `>>>` 지원하지 않는다(노드마다 정지는 `minHitStopGap`이 어차피 버린다). 찍혀 있으면 `OnValidate` 경고.

### D-4. 도착 마감을 첫 노드로 당긴다

합이 첫 노드부터 나오므로 그때 이미 서 있어야 한다. `EnemyDirector.BindReservation`의 연타 분기(`arriveTime = min(arriveTime, firstNodeTime)`)를 **"연타이거나 합 클립이 있으면"**으로 넓힌다.
- ⚠ 이동 창이 줄어든다(창 끝이 `클립 시작`에서 `첫 노드`로). 짧으면 Quickshift 배속이 오른다(상한 없음, §11-2). 창이 0이면 즉시 붙인다(기존 `max(..., 0.01)` 가드).
- ⚠ 다음 상대 후보의 대기 거리(§11-2 `cruiseSpeed × 이동 창`)도 같이 줄어든다 — 상한·하한(`standbyDistance` 2.5 / `standbyMaxDistance` 4)이 묶는다.

## 단계

- [x] **Step 1 — 데이터** `Pattern.cs`
  - 필드 이름 변경(`FormerlySerializedAs`) · 게터 `PlayerExchangeClips` · `HasPlayerExchange`(쓸 수 있는 원소가 하나라도 있는가).
  - `OnValidate`: 길이 > 노드 수 − 1 경고 · 연타 금지 에러 · 원소에 `ImpactTime`/`extraImpactTimes`가 찍혀 있으면 경고(합은 정렬 대상이 아니다).
- [x] **Step 2 — 예약형 리드인 제거** `CharacterActionPlayer.cs`
  - `pendingLeadIn`·`leadInQueue`·`leadInCursor`·`inLeadIn`·`sequenceRatio`·`TickLeadIn`·`PlayLeadInElement`·`ResolveFreezeBudget`의 리드인 합산·`WarnIfOverCompressed`의 시퀀스 분기 삭제. `TryStartPendingSuccess`는 단일 클립 경로(비율 = 상한 걸린 기존 식)만 남긴다.
  - `ClipSequence`: `ResolveRatio`·`AuthoredEndOffset`·`Usable`이 더 쓰이지 않으면 삭제, 테스트 정리(`ClipSequenceTests`). `AuthoredDuration`·`AuthoredImpactSpan`은 남는다(Plan 1·결정타가 쓴다).
- [x] **Step 3 — 노드 반응 재생** `CharacterActionPlayer.cs`
  - `OnExchangeCue` 구독(상위 Step 0-b) → D-2 표대로 클립을 고르고(원소 i / 밀림 짝의 `player` / 폴백) `PlayExchangeElement(clip, skipSeconds)`. `OnNodeJudged`는 구독하지 않는다(대체 재생 타이머는 `PatternHandler`가 든다).
  - 상태: `exchangeActive`(합 원소 재생 중) 하나. 결정타 시작(`TryStartPendingSuccess`)이 이 값을 보고 `continuesSequence`를 정한다. `PlaySlot(continuesSequence: false)` 경로(다음 패턴·피격·일회성)가 내린다.
  - 합 원소 재생 중에는 복귀 로직(`Update`의 트림 끝 → 복귀)을 막는다 — 예전 `inLeadIn` 게이트와 같은 자리, 이름만 바뀐다.
  - 첫 미스(`HandleJudgeTargetFirstMiss`)는 예전 그대로(재생 중인 것은 끝까지).
- [x] **Step 4 — 도착 마감** `EnemyDirector.BindReservation` — D-4의 조건 확장 한 줄.
- [x] **Step 5 — 저작** `Tools/Pattern Action Editor`
  - 리드인 UI(플레이어 슬롯 팝업 `리드인 [i]` · 추가/삭제/순서 · `시퀀스 N개 · 저작 N.NN s`)를 **`합 [노드 i]`**로 바꾼다. 원소 수는 노드 수 − 1로 고정해 그린다(빈 칸 = 그 노드는 합 없음).
  - 각 칸: **`BeatClipAssign.Popup`(속성 = 공격)으로 고르기**(값 복사 + 라이브러리 연결, Plan 1 D-2·D-6·D-7) · 지정 박 · 그 칸의 배속. 연결된 칸은 클립·트림이 **읽기 전용**이고 `연결 끊기` 버튼이 붙는다. 어긋나면 `라이브러리와 다름 [동기화]`(Plan 1 D-7).
  - 칸 목록 위에 **`빈 칸 채우기`** 버튼 — `BeatClipAssign.FillEmpty(합 칸, 공격, 노드 간격 박)`. 적 막기 칸(Plan 3)도 같이 채우는 **`플레이어·적 함께 채우기`**를 옆에 둔다(같은 노드의 공격·수비 짝을 한 번에).
  - **밀림 세트** 칸(`Pattern.exchangeMissSet` 오브젝트 필드) — 세트 에셋은 일반 인스펙터에서 짝(플레이어·적 `ClipAlignment` 둘)을 추가·편집한다(새 창 없음). 비우면 칸 옆에 `공용 세트 사용`을 표시한다. 타임라인에 **`놓치면: 세트 이름 · 짝 N개`** 한 줄(공용이면 `공용 · 짝 N개` — 툴은 씬의 `PatternHandler`에서 읽고, 씬에 없으면 `공용(씬 없음)`).
  - **미리보기 BPM**과 **노드 간격(박)** 필드 — 타임라인이 노드 i 자리에 원소 i를 박 길이만큼 그리고, 다음 노드에서 잘리는 지점을 보여 준다. 마지막 칸 뒤로 결정타가 기존처럼 임팩트(`t = 0`)에 붙는다.
  - 예약형 리드인의 `AuthoredEndOffset` 기반 배치는 삭제.
- [x] **Step 6 — 굽기 툴 배지** `Tools/Pattern Chart Tool` — 엔트리 행에 `합 N` 배지와, 그 곡 BPM에서 `BeatClip.FitsAt`가 거짓인 원소가 있으면 경고(배속 1로 떨어져 일찍 끝난다).
- [x] **Step 7 — 문서** CLAUDE.md §6-1 재작성(제목 포함 — "한 패턴 안의 클립 순차 재생" → 노드 반응 합) · §6 도착 문장 · `docs/!Guides/Guide_CharacterActionTrim.md`의 리드인 절.
- [x] **Step 8 — QA**(`game-qa-tester`)
  - 3노드 패턴에 합 2개 → 노드 0·1 성공 시 각각 재생, 노드 2에서 결정타. 임팩트가 절단과 같은 프레임인가(§6 회귀).
  - 노드 1 Miss(또는 무입력) → 노드 1의 창이 닫히는 순간 **밀림 짝의 플레이어 클립**이 예정 시각 기준 위치에서 시작(원소 1이 아님). 결정타는 나감.
  - 짝 3개짜리 세트에서 연속 3번 놓침 → 세 번 모두 다른 짝 · 4번째는 3번째와 다름.
  - 세트를 비운 패턴에서 놓침 → **공용 세트의 짝**. 세트를 단 패턴 → 그 세트의 짝(공용 세트 짝이 섞이지 않음).
  - 공용 세트를 쓰는 서로 다른 패턴 둘에서 번갈아 놓침 → 공용 세트 짝 수만큼 중복 없이 나옴(기록 공유).
  - 패턴 세트·공용 세트 둘 다 없음 → 원소 1(최종 폴백).
  - 노드 1을 Good으로 늦게(+0.08초) 치면 그 순간 처음부터 재생되고, 창 끝에 대체 재생이 **또** 나가지 않는가(노드당 한 번).
  - 오답으로 정체된 패턴 — 남은 합이 각 노드의 창 끝마다 나가고 만료 전에 끝나는가.
  - 사슬(이동 0)·대시 구간(이동 있음) 각각 — 첫 노드에 서 있는가(D-4).
  - 레이어 웨이트 깜빡임·Release 누출·스윙 중 히트스톱 무시가 없는가(§6-1 여섯 항목).
  - 합이 없는 기존 템플릿이 예전과 같은가(회귀 0).
  - ⚠ 오토플레이(§8)로 성공 경로, F3 강제 Miss로 실패 경로.

## 하지 않는 것

- 기습 공백(`OnIdleWindow`) 재계산 — 합이 공백을 채우므로 신고되는 창이 실제와 달라지지만, 기습은 개편 예정이라 손대지 않는다.
- 합 원소별 히트스톱(D-3).
