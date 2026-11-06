# Research — 키 베기 전투 (KeySlashCombat)

## 0. 요구 (사용자 원문 요약)

1. 예전 의도: 패턴 **모양(획 방향)** 에 맞는 애니메이션이 나온다. 지금은 노드마다 합 클립(§6-1)이 재생돼 그 의미가 사라졌다.
2. 새 규칙: **키 1~9마다 베기 애니메이션 하나**. 키패드 배치 기준으로 그 방향으로 벤다 — 1(좌하단)은 우상단 → 좌하단, 9는 좌하단 → 우상단 … 5는 중앙(찌르기).
3. 키를 누르면 그 키의 애니메이션이 나오고 적을 공격한다.
4. **타이밍이 맞으면 어떤 키든 대미지**. 포커스 링이 가리키는 키(= 채보에 편성된 키)로 치면 **추가 대미지 + 추가 점수**.
5. 채보는 지금처럼 포커스 링 공격으로 편성한다. **편성대로 치면 무조건 한 콤보에 적이 죽는다**(보스 제외). 다른 키로 치면 남은 HP만큼 다음 채보 진행 전까지 공격한다.
6. 방어 엔트리: 편성된 키가 아니면 플레이어가 대미지를 입는다.
7. 콤보: **주변 적(다수 교전)** 또는 **HP가 높은 특별한 적**을 편성대로 처치하면 **특별한 애니메이션**으로 죽인다.

## 1. 현재 구현 — 바뀌어야 할 지점

### 1-1. 입력 → 판정 (`PatternHandler`)
- `InputHandler.OnKeyPressed(index)` → `PatternHandler.OnKeyboardInput` → `Point.ForceDown()` → `OnPointPressed` → `AddPattern(index)`.
- `AddPattern`(`UI/PatternHandler.cs:806`):
  - **오답 인덱스** → `MarkIncorrect` + Miss 색, **진행하지 않는다(정체)**. `OnJudged`/`OnNodeJudged`를 **안 낸다**.
  - **정답 인덱스** → `delta = |Time.time − ExpectedTime|` → `Judge` → `OnJudged` · `OnNodeJudged` · `OnFocusRingResolved` → 합 신호(`EmitInputCue`) → `Advance`.
- 새 규칙에서 "다른 키로 쳤다"는 **오답이 아니라 변칙 적중**이다 → 오답 분기가 **창 안이면 진행**해야 한다. 이 한 분기가 전체 개편의 축이다.
- `OnPointPressed`의 **통과 노드 자동 인식**(`GetPassThroughIndex`)과 **중복 가드**(`connectedIndices`)는 "획을 긋는다" 전제다. 키 하나 = 공격 하나가 되면 통과 노드가 **누르지 않은 공격**을 하나 더 만든다.

### 1-2. 플레이어 애니메이션 (`CharacterActionPlayer`)
- 지금 두 겹이다.
  - **합**(`HandleExchangeCue`, :1358): 노드마다 `Pattern.PlayerExchangeClips[i]` 재생(입력 또는 대체 재생).
  - **결정타**(`SchedulePendingSuccess`, :1033): `Pattern.PlayerAttack`을 임팩트(`Deadline + ImpactOffset`)에 정렬 예약.
- **키 즉시 재생 경로가 이미 있다** — 연타의 `HandleMashHit`(:1533)이 "입력 순간 → 임팩트 직전(`mashPreRoll`)부터 트림 끝까지 `PlaySlot`"을 한다. 키 베기는 이 경로의 일반화다.
- `PlaySlot`(:1583)이 재생 프리미티브 전부다(스윙 이벤트·복귀·크로스페이드).

### 1-3. 적 체력 (`EnemyDirector`, docs/EnemyHealth)
- 체력 = 사슬의 공격 노트 수 합(`EnemyCue.chainHealth`, `ChartPlayer.BuildCursors`가 찍음). 한 타 = 1(`SpendHealth`).
- 처치 = 처치 엔트리에서 `owed == 0`(`KillsNow`). 남으면 Loop에서 `ChartPlayer.InsertResidual`(:452)이 남은 수만큼의 노트를 가진 패턴을 **끼워 넣고 채보 시계를 민다**.
- 즉 "편성대로 치면 원콤 / 아니면 남은 HP만큼 더 친다"의 **골격은 이미 있다**. 바뀌는 것은 **한 타의 대미지가 키 일치 여부로 갈린다**는 것뿐이다.

### 1-4. 방어 (`Attacker.Enemy`)
- 실패(`AllCorrect == false`) → `impactTime`에 `OnPlayerHit` → `PlayerHealth` 감소. **"편성된 키가 아니면 맞는다"는 이미 이 식이다** — 오답이 `MarkIncorrect`를 부르므로. 바뀌는 것은 오답이 정체 대신 진행한다는 것뿐이다.

### 1-5. 점수 (`ScoreDirector` · `ScoreMath`)
- 노트 달성도 = `(Perfect + Good × goodWeight) / 총 노트`. 오답은 이벤트가 없어 "놓친 노트"로 뺄셈된다.
- 변칙 적중이 이벤트를 내기 시작하면 **놓친 노트가 아니게 된다** → 가중치가 하나 더 필요하다(`offKeyWeight`).

### 1-6. 특별한 적 · 보스
- `EnemyDefinition`에 등급 개념이 없다. 보스·엘리트 코드 0줄.
- 다수 교전은 있다 — `Pattern.EngagedCount > 1`(§3, docs/PatternMultiTarget).
- **특별 처치 애니메이션의 자리가 이미 있다** — `Pattern.PlayerAttack`(임팩트 정렬 결정타)와 `Pattern.EnemyDeath`. 새 규칙에서 결정타는 "매번"이 아니라 "특별 처치일 때만"이 된다.

### 1-7. 자산
- `05. Animations/Actions/Attack/`에 `Swipe_9To1.anim`, `Stab_5.anim`이 이미 **키패드 방향 명명**으로 있다. 나머지 7방향은 기존 클립에서 트림하거나 새로 만들어야 한다(자산 작업 — 코드 범위 밖).
- 절단 각도: 지금은 `Pattern.BladePlane`(결정타 임팩트에서 유도)으로 `deathSliceSets`를 고른다(§11-3). 키마다 방향이 정해지면 **마지막 키의 평면**이 더 정직하다.

## 2. 제약

- `Deadline + ImpactOffset`(임팩트 앵커)은 절단·카메라·히트스톱·사망 클립이 전부 본다 — **건드리지 않는다**.
- 채보 스키마(`SongChartEntry`)는 바꾸지 않는다. "편성된 키" = 지금의 `PatternData.index` 그대로다.
- `Time.timeScale` 금지(§7-3), 런타임 할당 금지(§5) 그대로.
- 오토플레이(§8)는 정답 키만 친다 → 변칙 경로 검증에 못 쓴다(디버그 강제 입력에 "다른 키" 모드가 필요).

## 3. 미결 — Plan에서 기본값을 정하고 `>>>`로 확인받을 것

| # | 질문 | Plan 기본값 |
|---|---|---|
| Q1 | "타이밍"의 기준은? | 채보 노드 시각(포커스 링). 링이 없는 순간의 입력은 대미지 0 |
| Q2 | 창 밖 입력(헛손질)은? | 애니메이션은 나가고 대미지 0, 콤보가 끊긴다(연타 방지) |
| Q3 | "남은 HP만큼 다음 채보 전까지 공격"의 형태 | 지금의 잔여 삽입을 유지 — 채보가 기다리고, 끼운 노트는 어느 키든 적중 |
| Q4 | 변칙 대미지 비율 | 정타 2 / 변칙 1 (HP = 노트 수 × 2) |
| Q5 | 보스 HP | `EnemyDefinition.healthScale`(보스 > 1) — 편성대로 쳐도 한 사슬에 안 죽는다 |
| Q6 | 키 5(중앙) | 찌르기(`Stab_5`) |
| Q7 | 마우스 드래그·통과 노드 | 통과 노드 자동 인식 제거, 드래그는 지나간 노드마다 키 입력과 동일 |
