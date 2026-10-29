# Research — 체력 바 피해 표시 지연 (DeferredHealthBar)

## 요청

지금은 박(노드)이 Good/Perfect인 **판정 순간** 체력 바가 깎인다. 그 순간 화면에서는 아직 칼이 안 닿았거나(합 클립 와인드업) 아예 적을 치는 동작이 없는데 바가 줄어 부자연스럽다. → 피해를 쌓아 두었다가 **그 박의 애니메이션이 끝나는 시점에 누적분을 한 번에** 반영한다.

## 현재 구조

### 체력은 둘이 아니라 하나다 — 논리와 표시가 같은 순간에 움직인다
- `EnemyDirector.HandleNodeJudged`(`EnemyDirector.cs:2041`) → `SpendHealth`(:2050) → `owed--` → `RaiseHealth(Hit)` → `OnHealthChanged`.
- 연타는 `HandleMashHit`(:2024)에서 `info.Scored`면 같은 `SpendHealth`.
- 이벤트 이유 넷(`EnemyHealthInfo.cs`): `Set`(사슬 첫머리, 한 프레임 미룬 `TickHealthSet` :514) · `Hit` · `Carry`(처치 엔트리 끝에 남음, :2194) · `Cleared`(:2201, :2527).

### 표시 소비자는 하나다
- `OnHealthChanged` 구독자는 **`EnemyHealthBarView` 하나**(grep 결과). `Hit`이면 초록을 즉시 줄이고, `Current <= 0`이면 빨강을 걷는다(`BeginDrain(0)`). `Set`은 이전 대상이 초록 0이면 갈라질 때(`OnEnemyBurst`)까지 새 대상을 미룬다.

### 논리 소비자는 셋이고 전부 '완료 순간'에 읽는다 — 늦추면 안 된다
- `EnemyDirector.KillsNow`(:2250) — 처치 엔트리 해결 시 `owed == 0`이면 처치.
- `ChartPlayer`(:435) `OwedHits` — 잔여 패턴 삽입량.
- `FinaleSilhouetteDirector`(:205) `OwedHits == 0` — 마무리 무장.
- CLAUDE.md §11-12: "체력은 완료 이전(노드 판정)에 확정된다 — 구독 순서와 무관하다". **논리 체력을 박 끝까지 미루면 마지막 노드의 피해가 완료 순간에 아직 안 들어와 처치가 실패한다.**

### "그 박의 애니메이션 종료"가 가리키는 시각
- 노드 i(0 … n−2)는 합 원소 `Pattern.PlayerExchangeClips[i]`가 재생된다(§6-1). 판정 이벤트(`PatternHandler.cs:852`)와 입력 합 신호(:856 → `EmitInputCue`)는 **같은 프레임, 판정이 먼저**다.
- 합 원소 길이 = `ResolvedDuration / (clip.Speed × BeatClip.PlaySpeed(AuthoredDuration, Beats, bpm))` — 박 수로 정해진 길이(`CharacterActionPlayer.PlayExchangeElement` :1398과 같은 식).
- 마지막 노드(n−1)에는 합이 없고 결정타가 든다. 결정타의 "끝"은 임팩트 뒤 마무리라, 그 시각엔 이미 몸이 갈라졌다(절단 = 임팩트, §11-3) — 바는 `OnEnemyBurst`에서 사라진다. 그래서 마지막 노드는 **임팩트**(`Reservation.impactTime`)가 사실상의 끝이다.
- 합 원소가 결정타에 끊길 수 있다(Pattern(7, 4, 1): 결정타가 노드 0 + 0.065초에 시작). 이때 '박 끝'은 화면에 안 온다 — 임팩트가 상한이어야 한다.
- 연타는 타격마다 적이 즉시 젖혀진다(`PlayMashReaction`, 예약 없음) — 맞는 그림이 판정 순간에 이미 있다.

### 순서 제약 (바가 깨지는 지점)
- 사슬 첫머리 `Set`은 완료 다음 프레임에 온다(:487 주석). 마지막 타의 표시를 임팩트까지 미루면 **`Set`이 그보다 먼저** 와서, 바가 "초록 0이 아님" → 죽는 적의 바를 즉시 새 상대로 갈아탄다(갈라지기 전에 바가 넘어감).
- `Carry`는 완료 순간(임팩트 전)이다. 미룬 `Hit`보다 먼저 가면 빨강 걷힘이 피해 반영보다 앞선다.
- → 표시 이벤트는 **발생 순서를 지킨 채 함께 늦춰야** 한다.
