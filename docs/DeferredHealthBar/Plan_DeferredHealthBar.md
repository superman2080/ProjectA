# Plan — 체력 바 피해 표시 지연 (DeferredHealthBar)

근거: `Research_DeferredHealthBar.md`

## 결정

- **D-1. 논리 체력은 그대로 즉시 깎는다. 늦추는 것은 표시(`OnHealthChanged`)뿐이다.** 처치·잔여 삽입·실루엣이 완료 순간에 `owed`를 읽기 때문이다(§11-12). `OwedHits`·`KillsNow`는 한 줄도 안 바뀐다.
- **D-2. 표시 이벤트는 큐 하나로 미룬다** — `EnemyDirector`가 `(보일 시각, EnemyHealthInfo)`를 FIFO로 들고 `Update`에서 때가 된 것을 낸다. 보일 시각은 `max(원하는 시각, 직전 항목의 시각)`이라 **순서가 안 바뀐다**(`Set`·`Carry`가 미룬 `Hit`을 앞지르지 않는다 → Research의 순서 제약이 공짜로 풀린다).
- **D-3. 누적은 한 번에 낸다** — 같은 프레임에 때가 된 연속 `Hit`은 마지막 것 하나만 낸다(페이로드가 누적 체력을 들고 있어 그것으로 충분하다).
- **D-4. 원하는 시각**:
  - 합 노드(i < n−1): 판정 순간 + 그 노드 플레이어 합 원소의 박 길이. 단 **임팩트를 넘지 않는다**(결정타가 합을 끊는 패턴 — 7, 4, 1).
  - 합 원소가 결정타 시작보다 늦게 끝나면(결정타가 합을 끊는다): 임팩트(QA BUG-2로 추가 — 끊긴 박의 끝은 화면에 안 온다).
  - 합 원소가 비었으면: 임팩트.
  - 마지막 노드: 임팩트(바는 갈라질 때 사라진다 — §11-3).
  - 연타: 즉시(적이 타격마다 즉시 젖혀진다).
  - `Set`·`Carry`·`Cleared`: 즉시(단 D-2에 따라 앞선 `Hit`보다 먼저 나가지 않는다).
  (확정: 연타는 즉시)
- **D-5. 곡 정리(`:2524`의 `Cleared`)는 큐를 비우고 즉시 낸다** — 남은 표시가 곡 뒤에 새어 나오면 안 된다.
- **D-6. 체력 바가 받는 이벤트의 뜻과 순서는 그대로다** — 아래 D-7·D-8의 그림만 바뀐다.
- **D-7. 초록이 줄어드는 것도 보간한다.** 지금은 `Hit`에서 초록을 즉시 대입한다. 새 노브 `healthLerpDuration`(기본 0.2초)으로 현재 표시값 → 새 값으로 Lerp하고, 빨강은 그 아래에 남아 깎인 칸이 순차적으로 드러난다. 보간 중에 다음 `Hit`이 오면 **지금 표시값에서** 새 목표로 다시 시작한다(튀지 않는다). 체력 0일 때 빨강 걷힘(`BeginDrain(0)`)은 초록 보간이 끝난 뒤 시작한다 — 동시에 시작하면 빨강이 초록과 같이 내려가 깎인 칸이 안 보인다. `Set`(가득)은 즉시다.
- **D-8. 바 굵기를 줄인다** — 프리팹 `03. Prefabs/UI/EnemyHealthBar` 루트 `sizeDelta.y` 10 → **5**(스케일 0.01이라 월드 0.1m → 0.05m). 자식 셋은 루트에 늘어붙어 있어 따라온다. 씬 인스턴스가 이 값을 오버라이드하고 있으면 같이 맞춘다.
  (확정: 5)

## 단계

- [x] **Step 1 — 표시 큐**: `EnemyDirector`에 `RaiseHealth(reason, showAt)` + `healthDisplayQueue` + `TickHealthDisplay()`(`Update`, `TickHealthSet` 뒤). 기존 `RaiseHealth` 호출은 전부 `showAt = Time.time`.
- [x] **Step 2 — 박 끝 시각**: `SpendHealth`가 원하는 시각을 받는다. `HandleNodeJudged`가 D-4로 계산(`NodePosition`·`NodeCount`·`Template.PlayerExchangeClips`·`SongBpm`·`HeadReservation().impactTime`), `HandleMashHit`은 `Time.time`.
- [x] **Step 3 — 정리 경로**: 곡 정리 `Cleared`는 큐를 비우고 즉시(D-5). 풀/리셋 경로에서 큐 초기화.
- [x] **Step 3-1 — 초록 보간(D-7)**: `EnemyHealthBarView`에 `healthLerpDuration` + 초록 보간 상태. `Hit`·`Carry`는 목표만 바꾸고 `Update`가 민다. 체력 0이면 보간 끝에서 `BeginDrain(0)`.
- [x] **Step 3-2 — 굵기(D-8)**: 프리팹 루트 `sizeDelta.y` 10 → 5, 씬 오버라이드 확인.
- [x] **Step 4 — 문서**: CLAUDE.md §11-12 체력 바 항목("성공한 타마다 초록이 즉시" → 박 끝/임팩트), `EnemyHealthBarView` 헤더 주석 한 줄.
- [ ] **Step 5 — QA (`game-qa-tester`)**:
  - 합 노드 Good/Perfect → 바가 판정 순간이 아니라 합 클립 끝에 줄어드는지.
  - Pattern(7, 4, 1): 노드 0·1·2 피해가 임팩트에 한 번에 줄어드는지.
  - 처치 엔트리: 처치 판정·잔여 삽입 수가 변경 전과 같은지(논리 불변), 죽는 적의 빨강이 갈라지기 전에 다음 상대로 안 넘어가는지.
  - `Carry`: 미룬 피해가 보인 뒤에 빨강이 걷히는지.
  - 연타: 타격마다 즉시 줄어드는지(초록 보간은 적용).
  - 초록이 Lerp로 줄고 그 아래 빨강이 드러나는지, 보간 중 다음 타가 와도 튀지 않는지, 체력 0이면 초록이 다 줄어든 뒤 빨강이 걷히는지.
  - 바 굵기가 줄었는지(씬 화면 캡처).

## 범위 밖

- 빨강이 걷히는 규칙(체력 0 · 잔여 이월 두 순간) 자체.
- 플레이어 합 원소가 결정타에 끊기는 문제(Pattern(7, 4, 1) — 데이터 문제, 결정타 Start 조정).
