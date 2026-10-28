# Plan 3 — EnemyExchange (적이 묻고, 노드마다 반응한다 — 공격 패턴은 막고, 방어 패턴은 친다)

상위: `Plan_DuelStandoff.md` · 선행: Step 0-b(`OnExchangeCue`) · Plan 1(박) · Plan 2(플레이어 합 — 적 클립과 짝이 되는 플레이어 클립)

## 목표

- **묻기(방향 2)** — 표적이 된 순간부터 **첫 노드까지** 적이 견제로 리듬을 건다. 견제가 첫 노드에 끝난다.
- **막기(방향 1)** — 노드 i의 합이 나갈 때(입력 또는 대체 재생, 상위 Plan) 적이 **원소 i**(막기)를 지정 박 수만큼 재생한다. 플레이어와 **같은 신호 · 같은 감은 양**을 쓰므로 두 배우가 같은 박에 있다. 막기 클립의 뒷부분이 **다음 노드를 겨누는 동작**이면 그것이 곧 다음 묻기다 — 별도 장치 없이 **클립 선택이 묻기와 막기를 한 벌로 만든다**.
- **불꽃·쇳소리** — 노드 합마다 이펙트 큐가 터진다(`EffectTiming.NodeHit`).
- 마지막 노드 뒤는 그대로 — `EnemyHit`/`EnemyParry`/사망(임팩트 정렬).

## 설계 결정

### D-1. 데이터 — 플레이어와 같은 모양

- `Pattern.enemyExchangeClips : List<ClipAlignment>` — 원소 i = 노드 i의 적 반응. 길이 규칙·`beats`·라이브러리 복사는 Plan 2 D-1과 같다.
- **연타만 쓸 수 없다**(`OnValidate` 에러 — `mashReaction`이 이미 같은 일을 한다). 공격 패턴 · 상호 공격(§11-10) · **방어 패턴(`Attacker.Enemy`)** 전부 쓸 수 있다 — 적의 임팩트 정렬 공격(`EnemyAttack`)이 있는 패턴은 D-5의 규칙을 따른다.

### D-2. 견제(묻기)의 정렬 앵커를 첫 노드로 옮긴다 — 합이 있을 때만

- 지금 견제는 **끝이 임팩트에 붙는다**(`AssignFeint`가 `ResolveScheduleStart(impactTime, …)`). 합이 있으면 그 구간은 막기가 쓰므로, 견제는 **끝이 첫 노드에 붙는다**: 앵커만 `impactTime` → `firstNodeTime`으로 바꿔 넘긴다. **새 수학이 없다**(트림 끝 폴백이 그대로 "끝 = 앵커"를 만든다).
- 견제에 `beats > 0`이면 재생 길이 = 박 길이(배속 ≥ 1), 시작 = 첫 노드 − 박 길이. 표적이 되기 전이면(창이 짧으면) 기존처럼 늦게 시작해 배속으로 따라잡는다(`ResolvePlaySpeed`).
- **합이 없는 패턴은 지금 그대로**(앵커 = 임팩트) — 견제 15개 템플릿 회귀 0.
- 창(`firstNodeTime − 지금`)이 `minFeintWindow`보다 짧으면 기존처럼 견제 없이 가드 자세(§11-6).

### D-3. 막기 재생은 연타 리액션의 일반화다

`EnemyView.PlayExchange(ClipAlignment clip, float speed, float skipSeconds)` — `PlayMashReaction`과 같은 규율:
- **예약하지 않는다**(맞는 순간이 곧 지금) · **`Phase`를 안 건드린다** · `reactionUntil`로 로코모션·상체 마스크를 막는다 · 짧은 크로스페이드.
- ⚠ **아직 시작 안 한 견제 예약은 지운다**(`hasPendingAttack && !attackStarted && pendingIsFeint`). 안 지우면 늦게 시작한 견제가 막기를 덮는다.
- ⚠ `Current == Phase.Dying`이면 무시(연타와 같다).
- 교전 상대가 여럿이면(§3 `engageOffsets`) **전원이 같은 원소를** 재생한다 — `ResolveReservation`의 "한 획이 셋을 스쳤는데 하나만 젖혀지면 안 된다"와 같은 근거.

`EnemyDirector`가 `OnExchangeCue`를 구독해 고른다: `info.Template`이 지금 판정 대상 예약의 템플릿과 같고, D-1의 조건을 만족할 때 → `currentOpponent`(+ 교전 상대) `.PlayExchange(clip, BeatClip.PlaySpeed(...), skipSeconds)`. 감은 양은 Plan 2와 같은 식(`max(Time.time − NodeTime, 0)`).
- **클립 고르기는 Plan 2 D-2와 같은 표다** — 입력이면 원소 i, 대체 재생이면 **`MissSet[MissPairIndex].enemy`**(밀어붙임 — 패턴 세트든 공용 세트든 페이로드가 준 세트), `MissPairIndex == −1`이면 원소 i. 번호는 페이로드가 주므로 **플레이어와 적이 같은 짝의 양쪽**을 재생한다(상위 Plan '밀림 짝 — 고르는 곳은 하나다').
- 템플릿은 페이로드에서 온다 — `pendingTokens.Peek()`으로 다시 유도하지 않는다(Step 0의 근거).

### D-4. 노드 이펙트 — 연타 경로를 그대로 탄다

- `EffectTiming.NodeHit`을 **enum 끝에** 추가한다(서수가 직렬화 키, §2-1의 `MashHit`과 같은 경고). `IsEventDriven`에 포함 → 예약하지 않는다.
- `PatternEffectDirector`가 `OnExchangeCue`를 구독해, 합이 나는 노드(역할 제한 없이 노드 0 … n−2, 입력·대체 재생 모두)에서 그 패턴의 `NodeHit` 큐를 **`Fire`로 바로 발사**한다. 대체 재생은 `goodWindow`만큼 늦게 터지지만 0.1초라 감지 한계 근처다 — 이펙트는 감을 수 없어서(`Fire`가 시작 시각만 안다) 그대로 둔다. 대체 재생에서도 터진다(결정 기록 18). 앵커·소리·히트스톱 동결이 전부 `Fire` 안에 있다(§2-1).
- **조건은 `Always`만 유효**(그 순간 성패 미확정) — `MashHit`과 같은 검증을 공유한다.
- `>>>` 특정 노드에서만 터지게 하려면 큐의 기존 노드 인덱스 필드를 필터로 쓴다(-1 = 모든 합 노드). 지금은 모든 합 노드.
- ⚠ 풀 크기 — 노드 간격 0.2초대 × 이펙트 수명.

### D-5. 적 공격이 있는 패턴 — 방어 패턴 · 상호 공격

방어 패턴에서는 **적이 노드마다 칼을 내고**(원소 속성 = 공격) 플레이어가 받아낸다(Plan 2 — 수비). 마지막은 기존 그대로 적의 `EnemyAttack`(임팩트 정렬)과 플레이어의 `PlayerParry`다.

```
노드:      0        1        2(마지막)
적:   [합 0 공격][합 1 공격 ─┐
                            [EnemyAttack ─── 임팩트]   ← 적의 결정타
플레이어: [합 0 받기][합 1 받기 ─┐
                               [PlayerParry ─ 임팩트]
```

- **적 쪽 결정타는 `EnemyAttack` 예약이다** — 플레이어 결정타와 **같은 규칙**: 예약 시작 시각이 오면 진행 중인 합 원소를 끊고 시작하며(`AssignAttack`의 기존 크로스페이드), **이미 시작했으면 그 뒤 오는 합 신호는 버린다**(상위 Plan '결정타가 늘 이긴다').
- ⚠ **`PlayExchange`는 공격 예약을 지우지 않는다** — 지우는 것은 아직 시작 안 한 **견제** 예약뿐이다(D-3). 공격 예약을 지우면 **적이 안 휘둘러 플레이어가 막을 것이 없다**(방어 실패의 피격도 사라진다).
- ⚠ 적 공격의 와인드업이 길어 **예약 시작이 첫 노드보다 이르면** 합이 하나도 안 나온다(결정타가 처음부터 이긴다). 정렬을 깨지 않는 쪽이 맞으므로 런타임은 그대로 두고, `Tools/Pattern Chart Tool`이 엔트리 행에 `적 공격 와인드업 > 합 구간 — 합 N개 중 M개 안 나옴` 경고를 찍는다(견제의 `클립 트림 vs 창` 표시와 같은 자리).
- **상호 공격(§11-10)도 같은 규칙으로 성립한다** — 그쪽도 적의 `EnemyAttack`이 임팩트에 예약된 패턴이라 구조가 같다. 예전 금지(막기가 적 공격을 끊어 "실패해도 안 맞는다")는 이 규칙(공격 예약은 안 지우고, 시작한 공격은 안 끊는다)으로 원인이 사라진다. 이때 적 원소의 속성은 공격 패턴과 같이 **수비**다(플레이어가 공격자 — Plan 1 D-5 표).
- **놓친 노드**는 패턴 종류와 무관하게 밀림 짝(플레이어 수비 · 적 공격)이다 — 방어 패턴에서 놓쳤다 = 적의 칼에 밀렸다로 그대로 읽힌다.
- **방어 패턴은 체력을 바꾸지 않는다**(Plan 4) — 합이 나와도 체력 바는 그대로다.

## 단계

- [x] **Step 1 — 데이터** `Pattern.cs`: `enemyExchangeClips` + 게터 + `HasEnemyExchange` + `OnValidate`(D-1 금지 조합 에러 · 길이 경고 · `ImpactTime` 경고).
- [x] **Step 2 — 견제 앵커** `EnemyDirector`(견제 배정부)·`EnemyView.AssignFeint`: 합이 있으면 앵커 = `firstNodeTime`(D-2), 견제 `beats` 반영.
- [x] **Step 3 — 합 재생** `EnemyView.PlayExchange` + `EnemyDirector`의 `OnExchangeCue` 구독(D-3 — 원소 / 밀림 짝 `enemy` / 폴백).
- [x] **Step 3-b — 적 공격이 있는 패턴**(D-5): 공격이 시작했으면 합 신호 무시 · `PlayExchange`가 공격 예약을 보존 · `Pattern.OnValidate`의 방어/상호 공격 금지 제거 · 굽기 툴 와인드업 경고.
- [x] **Step 4 — 노드 이펙트** `PatternEffectCue`(`NodeHit`, `IsEventDriven`, 조건 검증) · `PatternEffectDirector`(구독·발사) · `Tools/Pattern Effect Tool`이 `NodeHit` 큐를 타임라인에서 빼고 `노드 합마다` 배지로 표시(`MashHit`과 같은 처리).
- [x] **Step 5 — 저작** `Tools/Pattern Action Editor`: 적 보조 슬롯 팝업에 **`막기 [노드 i]`** 칸들(Plan 2 Step 5와 같은 UI 관용구 — `BeatClipAssign.Popup`(속성 = 수비)으로 고르기 · 박 · 배속 · `빈 칸 채우기`). 견제 칸은 속성 = 공격으로 거른다(Plan 1 D-5 표). 타임라인에서 플레이어 합과 **같은 노드 자리에 위아래로** 그려 짝이 보이게 한다. 견제는 합이 있으면 첫 노드 앞에 그린다.
- [x] **Step 6 — 문서** CLAUDE.md §11-4(견제 — 앵커 이동), §7-4(`NodeHit`), 새 소절(적 막기). 상세 문서 링크는 `docs/DuelStandoff/`.
- [x] **Step 7 — QA**(`game-qa-tester`)
  - 합이 있는 3노드 패턴: 견제가 첫 노드에서 끝나는가 · 노드 0·1마다 막기 + 불꽃 + 소리 · 마지막은 `EnemyHit`/사망.
  - 노드 0 무입력 → 창 끝에 **같은 밀림 짝**의 플레이어 클립과 적 클립이 **같은 프레임에, 같은 감은 위치로** 시작하는가.
  - 짧은 창(견제 미시작)에서 막기가 늦게 시작한 견제에 덮이지 않는가.
  - 연타 패턴에 원소를 넣으면 `OnValidate` 에러.
  - **방어 패턴**(3노드): 적이 노드 0·1에서 합(공격) · 플레이어가 받아냄 · 마지막 노드 뒤 `EnemyAttack`이 임팩트에 닿음 · 실패하면 피격(`OnPlayerHit`) 그대로.
  - 적 공격 와인드업이 긴 방어 패턴: 공격이 시작된 뒤의 합 신호가 버려지고 공격이 끊기지 않는가 · 굽기 툴 경고.
  - 상호 공격 패턴: 합 뒤에도 실패 시 플레이어가 맞는가(§11-10 회귀).
  - 다수 교전(`engageOffsets` 2개 이상) — 둘 다 막는가.
  - 합이 없는 기존 템플릿: 견제가 예전처럼 임팩트에 끝나는가(회귀 0).

## 하지 않는 것

- 적 막기 위의 히트스톱 — 노드마다 정지는 하지 않는다(상위 Plan).
