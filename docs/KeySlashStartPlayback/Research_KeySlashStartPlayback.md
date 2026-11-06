# Research — 키 베기를 Start부터 재생 (KeySlashStartPlayback)

## 0. 문제

- 4번 키 두 번째 변주(`Swipe_DoubleTime`, 트림 0.82~1.61초, Impact 1.28초)는 몸을 돌리며 베는 동작이다.
- 그런데 실제 재생은 1.23~1.61초다. 임팩트 앞의 회전 구간 0.42초(트림의 53%)가 통째로 빠진다.
- 모든 키 베기가 같은 식이라, 임팩트 앞의 준비 동작이 키마다 22~78% 잘린다(§2 표).
- 저작 가이드(`docs/!Guides/Guide_KeySlashSet.md`)는 Start/End를 "트림 구간"으로만 적어서, 저작자는 Start부터 나온다고 읽는다.

## 1. 왜 이렇게 됐나

- 키 베기는 연타 타격 경로(`CharacterActionPlayer.HandleMashHit`)의 일반화로 만들어졌다(`docs/KeySlashCombat/Research_KeySlashCombat.md` §1-2).
- 연타 경로는 "입력 순간 → 임팩트 직전(`mashPreRoll` 0.05초)부터 트림 끝까지"를 재생한다.
  - 연타에서는 근거가 있다. 초당 8타로 클립이 다시 시작되므로, 준비 동작부터 틀면 칼이 닿기 전에 다음 타가 끊는다(CLAUDE.md §2-1).
- 키 베기는 한 입력 = 한 베기라 그 근거가 없다. 그런데 "준비 동작을 보일지"는 따로 결정된 적이 없다.
  - 값만 `KeySlashSet.preRoll`로 옮겨졌다(`docs/KeySlashTool/Plan_KeySlashTool.md` 구현 메모).

## 2. 현재 구현

### 2-1. 계산 — `Pattern/KeySlashPlayback.cs`

`Resolve(ClipAlignment a, in KeySlashInfo info, float now, float preRoll, float minWindow)`가 플레이어 구간을, `ResolveEnemy`가 적 구간을 정한다. 플레이어와 적이 같은 함수를 부른다.

- **창(`Window`)** = `min(박 수 × 60/BPM, 다음 노트까지)`.
- **일반 노드(비앵커)**
  - `from = max(impact − preRoll, trimStart)`.
  - `speed = max(저작 배속, (end − from) / 창)`. 배속 상한은 없다.
  - **Start는 바닥 역할만 한다.** 사실상 Impact와 End만 쓰인다.
- **마지막 노드(앵커, `IsLastNode && Lands && Template != null`)**
  - 임팩트가 `Deadline + ImpactOffset`(절단·카메라·히트스톱의 공통 시각)에 오도록 `from`을 역산한다.
  - `from = impact − toImpact × speed`. 이 값이 트림 앞으로 넘어가면 `from = trimStart`로 두고 배속을 내린다.
  - `toImpact`는 입력이 언제였는지에 따라 대략 `goodWindow ± α + ImpactOffset`(0.1초 안팎)이다.
- **`ImpactAt`** = `now + (impact − from) / speed`. 칼이 닿는 절대 시각이다.
- **`ResolveEnemy`**
  - `speed = 적 저작 배속 × 플레이어 배수`.
  - `from = max(적Impact − (ImpactAt − now) × speed, 적trimStart)`. `skip = from − 적trimStart`.
  - **⚠ 적은 지금 바로 재생된다.** 적 Impact까지 남은 길이가 `ImpactAt − now`보다 짧으면 `from`이 트림 시작에 붙고, **적이 플레이어보다 먼저 맞는다.** 지금은 `ImpactAt − now`가 0.05초 안팎이라 이 경우가 거의 없다.

### 2-2. 호출부

| 호출부 | 내용 |
|---|---|
| `CharacterActionPlayer.HandleKeySlash` | `Resolve` → `PlaySlot(from, end − from, speed, isSwing: true)` → `StartSwordTrail` 전송 |
| `EnemyDirector.PlayKeyReaction` | 마지막 노드가 아닌 적중에서 `Resolve` + `ResolveEnemy` → 교전 상대 전원 `EnemyView.PlayKeyReaction(clip, speed, skip)` |
| `KeySlashTestBench.HandleKey` | 위 둘과 같은 계산 |
| `KeySlashToolWindow` :411 | 배속 미리보기(`preRoll`로 시작점 계산) |
| `KeySlashSet.preRoll` | 위 넷이 읽는 값(기본 0.05) |

- `EnemyView.PlayKeyReaction`은 즉시 재생만 한다. 예약 경로가 없다(`PlayExchange`·`PlayMashReaction`과 같은 규율).
- 마지막 노드의 적 클립(맞는 동작·사망 동작)은 `ResolveReservation`이 패턴 임팩트(`Deadline + ImpactOffset`)에 정렬한다. 이번 변경과 무관하다.
- 연타(`HandleMashHit`)는 자기 `mashPreRoll`을 쓴다. 이번 변경과 무관하다.

## 3. 실측 — Start부터 재생하면

현재 함수에 `preRoll = ∞`를 넣으면 `from = trimStart`가 된다. 이것으로 잰 값이다(`KeySlashSet.asset`, 다음 노트 없음).

### 3-1. 플레이어 — 키 입력 후 칼이 닿기까지

| 변주 | 클립 | 지금 | BPM 90 | BPM 120 | BPM 150 |
|---|---|---|---|---|---|
| 1 | Swipe_9To1 | 33ms | 216ms (x1.50) | 216ms (x1.50) | 216ms (x1.50) |
| 2 | StrongAttk1 | 50ms | 332ms (x1.00) | 302ms (x1.10) | 242ms (x1.37) |
| 3 | LightAttk3 | 32~43ms | 184ms (x1.50) | 138ms (x2.00) | 110ms (x2.50) |
| 4-0 | Swipe_DoubleTime | 50ms | 561ms (x1.22) | 420ms (x1.63) | 336ms (x2.04) |
| 4-1 | Swipe_DoubleTime | 50ms | 392ms (x1.19) | 294ms (x1.59) | 235ms (x1.98) |
| 5-0 | MediumAttk1 | 38~50ms | 196ms (x1.02) | 147ms (x1.37) | 118ms (x1.71) |
| 5-1 | MediumAttk2 | 50ms | 324ms (x1.00) | 309ms (x1.05) | 247ms (x1.31) |
| 5-2 | MediumAttk3 | 50ms | 380ms (x1.00) | 353ms (x1.08) | 282ms (x1.35) |
| 6 | LightAttk1 | 50ms | 210ms (x1.00) | 210ms (x1.00) | 210ms (x1.00) |
| 7 | LightAttk2 | 50ms | 283ms (x1.00) | 267ms (x1.06) | 214ms (x1.32) |
| 8 | StrongAttk2 | 34~50ms | 307ms (x1.50) | 230ms (x2.00) | 184ms (x2.50) |

- 트림 전체가 창(1박 또는 다음 노트까지) 안에 들어가도록 배속이 올라간다. 그래서 **임팩트도 언제나 다음 노트 전에 온다** — 지금의 구조적 보장(다음 입력이 칼을 끊지 않는다)이 그대로 유지된다.
- 판정·판정 이펙트·판정음은 여전히 키 입력 순간이다. 칼과 적 반응만 위 표만큼 뒤에 온다.

### 3-2. 적 — 지금 식 그대로면 정렬이 깨진다 (BPM 120)

| 변주 | 적 클립 | 적 Start→Impact | 플레이어 칼 | 적이 맞는 시각 |
|---|---|---|---|---|
| 3 | GetHit_Right | 0.05초 | 138ms | **26ms** |
| 4-0 | GetHit_Right | 0.13초 | 420ms | **78ms** |
| 4-1 | GetHit_Right | 0.12초 | 294ms | **73ms** |
| 5-0 | GetHit_Right | 0.06초 | 147ms | **42ms** |
| 5-2 | Block_Break | 0.08초 | 353ms | **78ms** |
| 7 | GetHit_Left | 0.15초 | 267ms | **139ms** |

- 적 맞는 클립은 Start→Impact가 0.05~0.15초로 짧다. 즉시 재생하면 **칼이 닿기 0.1~0.35초 전에 적이 먼저 젖혀진다.**
- 그래서 적 반응은 **시작을 늦춰야 한다** — `시작 = ImpactAt − (적Impact − 적Start) / 적배속`.

## 4. 함께 영향받는 것

- **칼날 트레일**: 지금 코드는 키 베기 재생 순간 `StartSwordTrail`을 보낸다. Start부터 재생하면 클립 자체의 `StartSwordTrail` 이벤트도 대부분 지나가게 된다. 둘이 겹쳐도 `HS_SwordMeshTrail.StartTrail`이 이미 켜져 있으면 바로 반환하므로 문제가 없다. 이 예외 처리를 걷어낼지는 §5의 결정이다.
  - 클립 이벤트 `StopSwordTrail`이 트림 안에 있는 클립(MediumAttk3 0.43초 < End 0.54초)은 그 시점에 트레일이 먼저 꺼진다. 지금과 같다.
- **빠른 연속 입력**: 채보의 노트끼리는 창이 보장하지만, 헛손질·변칙타를 빠르게 섞어 치면 새 입력이 칼이 닿기 전에 이전 베기를 끊는다. 지금은 임팩트가 50ms라 거의 안 보였다.
  - 끊긴 베기의 적 반응이 아직 시작 전이면(§3-2의 지연) 그대로 나가 버린다 — 칼은 안 닿았는데 적이 맞는다.
- **마지막 노드**: 앵커 경로는 이미 "Start보다 앞으로는 안 간다"라 Start 의미와 충돌하지 않는다. 다만 `toImpact`가 0.1초 안팎이라 Start부터 맞추려면 4-1 기준 약 x3 배속이 필요하다. 지금은 임팩트 앞이 일부 잘린다.
- **체력 바**: 비마지막 노드의 바 표시 시각(`EnemyDirector.HitShowTime`)은 플레이어 합 클립 길이 또는 패턴 임팩트를 본다. 키 베기의 칼 시각과는 원래 연결돼 있지 않다. 이번 변경으로 새로 어긋나는 것은 없다.
- **테스트**: `KeySlashPlayback`은 Assembly-CSharp라 `Pattern.Tests`(asmdef)에서 참조할 수 없다. 검증은 에디터 실측(eval)으로 한다.

## 5. 결정이 필요한 것

1. **마지막 노드도 Start부터 보일 것인가.** 절단 순간(앵커)은 못 옮긴다. 보이려면 배속을 크게 올려야 한다(4-1 약 x3).
2. **`preRoll` 값을 지울 것인가.** Start부터 재생하면 키 베기에서는 쓰는 곳이 없다(연타는 `mashPreRoll`을 따로 쓴다).
3. **트레일 예외 처리를 남길 것인가.** Start부터 재생하면 클립 이벤트가 다시 켜 주지만, MediumAttk1·2는 이벤트가 없다.
