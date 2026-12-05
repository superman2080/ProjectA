[대외비] 외부 배포 금지

# Plan — InputVariety ① 패리 (Perfect만 받아치기)

근거: `Research_InputVariety.md` §3-1. 이 Plan은 **패리 하나만** 다룬다. 분기·페인트·동시 누르기·홀드는 뒤에 따로 쓴다.

---

## 0. 설계 원리 — 입력 우선 판정

참고한 원리(액션 게임 패링 구현, 예: Star Wars Jedi: Fallen Order). 세 줄로 줄이면:

1. **판정은 입력 순간에 켠다.** 칼이 물리적으로 부딪히는 순간이 아니다. 막는 동작이 끝난 뒤 판정을 켜면 같은 타이밍에 눌러도 늦는다.
2. **남은 시간 동안 시스템이 동작을 고른다.** 판정이 먼저 켜졌으니, 상대 칼이 닿기까지 남은 시간 안에 **공격이 들어오는 방향**을 보고 가장 맞는 막기 동작을 고른다.
3. **블렌딩으로 이어 붙여, 칼이 닿는 프레임에 막기 자세가 완성되게 한다.** 지금 자세에서 막기 동작으로 섞어 넘어가고, 동작의 임팩트 프레임을 **상대 칼이 닿는 시각**에 맞춘다. 무기 위치(충돌)는 판정에 안 쓴다.

### 0-1. 이 게임에서 이미 되는 것 / 안 되는 것

| 원리 | 지금 | 이 Plan |
|---|---|---|
| 1 입력 순간 판정 | **된다** — `PatternHandler.JudgeInput`이 입력 순간 Perfect/Good을 가른다. 충돌 판정 없음 | Perfect + 정타 + 방어 노드 = 패리를 **입력 순간 확정**해 페이로드에 싣는다 |
| 2 공격 방향으로 동작 선택 | **반쯤** — 적 공격은 노드에 편성된 키가 정한다(`KeySlashSet.GuardEnemyClip`, docs/DefenseNodeAttack). 플레이어 막기는 누른 키의 막기 변주 | 패리 동작도 **노드 키(공격 방향)**의 패리 변주로 고른다. 정타라 누른 키 = 노드 키 |
| 3 칼이 닿는 시각에 자세 완성 | **안 된다** — 중간 노드의 막기는 저작한 Start부터 재생해 칼이 `입력 + (Impact − Start) / 배속`에 닿는다(`KeySlashPlayback.Resolve`). 적 공격도 그 시각에 맞춘다(`ResolveEnemy`). **접촉 시각이 입력을 따라 움직인다** | 접촉 시각 = **노드 예정 시각(박)** 하나. 플레이어·적 둘 다 자기 임팩트 프레임을 거기에 맞추고, 플레이어는 남은 시간만큼 블렌딩한다 |
| (2의 전제) 공격이 먼저 와 있다 | **안 된다** — 적의 방어 노드 공격은 입력 순간(`PlayKeyReaction`)이나 Good 창이 닫힌 뒤(`HandleExchangeCue`, 감아서) 시작한다. 무입력이면 적 칼이 박보다 늦게 출발한다 | 적 공격은 **입력과 무관하게** 예정 시각에서 역산해 출발한다. 와인드업이 곧 "공격이 온다"는 신호다 |

> 접촉 시각: 방어 노드에서 적 칼과 플레이어 칼이 만나는 순간. 중간 노드는 그 노드의 예정 시각(`ActivePattern`의 노드 입력 시각, 절대축), 마지막 노드는 기존 임팩트 앵커 `info.ImpactTime()`(= `Deadline + ImpactOffset`)다.

---

## 1. 결정

- **D1 패리 조건** = 방어 패턴(`Attacker.Enemy`)의 노드 + 정타(`KeySlashKind.Matched`) + Perfect. 판정 규칙(`NodeJudge`·창)은 **안 바꾼다** — 이미 갈린 결과를 이름 붙일 뿐이다. 술어는 `KeySlashSet.IsParry(info)` **하나**(`IsGuard` 옆). 모든 소비자가 이것만 묻는다.
- **D2 Good 정타 = 지금의 막기 그대로.** 변칙타 = 지금 그대로(막기 흐트러짐 → 패턴 임팩트에 피격, §7-6).
- **D3 접촉 시각 = 노드 예정 시각.** 입력이 이르든 늦든(Perfect ±`perfectWindow`) 칼은 박에 만난다. 마지막 노드는 기존 앵커(`ImpactTime()`) 그대로 — 결정타 예약(`PlayerParry`) 계약을 안 건드린다.
- **D4 블렌딩** — 플레이어 막기·패리 클립의 시작점을 `임팩트 − 남은 시간 × 배속`으로 역산하고, 크로스페이드 길이 = `clamp(남은 시간, guardBlendMin, guardBlendMax)`. 남은 시간이 0 이하(늦은 Good)면 임팩트 프레임부터 `guardBlendMin`으로 섞는다. 역산한 시작점이 트림 앞이면 트림 시작에서 출발하고 배속을 내린다(마지막 노드 정렬 분기와 같은 규칙 — `KeySlashPlayback`의 `anchored` 분기를 일반화).
- **D5 적 공격은 예정 시각에 출발** — 방어 패턴이 판정 대상인 동안 `EnemyDirector`가 노드마다 `노드 시각 − 적 리드`에 공격 클립을 튼다(리드 = `(Impact − Start) / 배속`, 배속은 지금 적 합과 같은 박 환산). 입력은 적 공격을 **시작하지 않는다**. 리드가 남은 시간보다 길면 앞을 건너뛴다(`ResolveEnemy`의 skip 규칙).
- **D6 패리 = 튕겨내기 + 반격 한 동작** — 패리 변주의 `clip`은 튕겨내고 곧바로 베는 한 동작이다. 임팩트가 둘이다: 튕겨내는 프레임(= 접촉 시각, 정렬 앵커)과 반격 칼이 닿는 프레임(`extraImpactTimes`가 아니라 그 **뒤**에 오는 칼질 — 저작 마크 `counterImpact`). 적은 패리 변주의 `enemyClip` — 튕겨나며 반격에 맞는 동작으로, 그 클립의 Impact가 플레이어 반격 프레임에 온다. 칼날 불꽃 · 짧은 히트스톱 · 효과음은 접촉 시각, 맞는 히트스톱은 반격 프레임.
- **D7 반격 대미지는 보너스다 (사용자 확정 — C안 철회)** — 반격 하나 = `parryDamage`(기본 = `matchDamage` 2). 깎는 곳은 공격 노드와 같은 사슬 체력(`EnemyDirector.owed`), 바 표시는 반격 프레임(`HitShowTime` 관용구).
  - **사슬 체력 공식은 그대로** = 공격 노트 × `matchDamage`. 패리 없이도 공격을 전부 정타로 치면 원콤이다 — 패리는 필수가 아니다.
  - **보너스의 뜻**: 패리로 깎은 만큼 변칙타 손실이 메워져 **잔여 삽입이 줄거나 없어진다**. 예) 공격 5노트(체력 10)에 변칙타 하나(−1)면 지금은 1이 남아 잔여 1노트가 붙는데, 패리 하나가 있으면 처치 엔트리에서 0 → 잔여 없음.
  - **Good 막기 · 변칙타 막기는 대미지 0, 불이익도 0** — 지금과 같다.
  - **⚠ 체력 바닥 1**: 처치 엔트리의 마지막 노드 전에는 체력이 1 아래로 안 내려간다(넘친 대미지는 버린다). 이유: 처치 판정이 `owed == 0`만 보는데(`KillsNow`, 공격 엔트리는 성공 여부를 안 본다), 보너스로 일찍 0이 되면 **마지막 노드를 놓쳐도 처치**되고 빗나간 임팩트에 절단이 붙는다. 마무리 일격은 플레이어 칼이 넣는다. 패리가 없으면 공격 대미지 합이 체력과 같아 0은 대개 마지막 노드에서만 온다. **⚠ 예외 하나(의도된 변화, QA BUG-2)**: 노트가 `ceil(남은 HP / matchDamage)`보다 많은 잔여 패턴은 앞 노드에서 0이 될 수 있어, 예전엔 마지막 노드를 놓쳐도 처치였고 이제는 바닥 1로 남아 잔여가 한 번 더 붙는다(빗나간 칼에 절단이 붙던 경우). 회귀 기준은 `docs/NodeKindRefactor/Regression/BattleBGM_Rhythm_NoBreak_Lv5_inputvariety_after.txt`.
  - **처치는 처치 엔트리에서만** — "방어 엔트리는 처치하지 않는다"(§1-1 · 저장 검사 ①-c)와 그 근거 그대로. 총원 · 마지막 엔트리 처치 · 상대 배정(§11-1) 불변.
  - **특별 처치(결정타) 조건 불변** — Good 정타 막기는 `OnJudgeTargetFirstMiss`를 안 내므로 `ChainAllMatched`가 그대로다. 패리는 조건이 아니다.
  - 탐색 교전(§18)도 같은 규칙 — 예외 없음.
- **D8 데이터** — `KeySlashSet.Slot.parryVariants`(`List<Variant>`, 막기 변주와 같은 타입) + 세트 기본 `defaultParryVariant`. `Resolve` 순서: 콤보 → (패리면) 키 패리 변주 → 기본 패리 → 막기 경로 그대로. 비면 조용히 막기로 폴백한다(공통 규칙: 배선이 비면 비활성).
- **D9 페이로드** — `KeySlashInfo`에 `NodeTime`(노드 예정 시각, 헛손질 NaN)과 `Perfect`를 더한다. `OnKeySlash`가 판정 이벤트보다 먼저 나가므로(§3 입력 계층) 패리 여부는 이 페이로드에 있어야 한다. 새 이벤트는 안 만든다.

---

## 2. 단계

- [x] **Step 1: 페이로드와 술어**
  - `KeySlashInfo`에 `NodeTime` · `Perfect`(생성자 끝 선택 인자, 기존 호출부 무변경). `PatternHandler.JudgeInput`이 채운다(이미 계산한 `ExpectedTime` · `Judge(delta)`).
  - `KeySlashSet.IsParry(in KeySlashInfo)` = `IsGuard && Kind == Matched && Perfect`.
  - 판정 회귀 기록(§8)으로 전후 비교 — 판정 결과가 하나도 안 바뀌어야 한다.

- [x] **Step 2: 패리 변주 데이터**
  - `Slot.parryVariants` · `defaultParryVariant` 직렬화 필드, `EnsureSlots` 보강, 툴 접근자(`EditorParryVariants` 등, 막기와 같은 모양).
  - `Resolve(in KeySlashInfo)`에 패리 분기. 막기 변주처럼 `PressCount`로 순환.
  - ⚠ 패리 변주도 사망 클립·절단에 안 쓴다(`LastNodeVariant`·`ResolveDeathSet`이 공격 패턴만 본다 — 그대로 성립하는지 확인).

- [x] **Step 3: 접촉 시각 정렬 + 블렌딩 (플레이어)**
  - `KeySlashPlayback.Resolve`: 방어 노드(`IsGuard`)의 적중이면 앵커 = 중간 노드 `NodeTime`, 마지막 노드 기존 `Deadline + ImpactOffset`. 기존 마지막 노드 분기를 "앵커 시각을 받는" 형태로 일반화해 같은 식을 쓴다(식을 두 벌 두지 않는다).
  - `CharacterActionPlayer.HandleKeySlash`: 막기·패리면 크로스페이드 = `clamp(play.ImpactAt − now, guardBlendMin, guardBlendMax)`(새 직렬화 필드 둘, 기본 0.04 / 0.12 — 플레이 테스트로 조정).
  - 적 반응 정렬(`ResolveEnemy`)은 `play.ImpactAt`을 그대로 받으므로 따라온다.
  - 유닛 테스트: 이른 입력 / 정시 / 늦은 입력 / 리드 > 남은 시간에서 `ImpactAt == 앵커`. ⚠ `KeySlashPlayback`가 Core asmdef 밖이면 테스트 가능한 순수 함수만 Core로 뺀다(확인 필요).

- [x] **Step 4: 적 공격 예정 출발 (원리 2의 전제)**
  - `EnemyDirector`: 방어 패턴 예약이 판정 대상이 되면 노드 커서를 열고, `Update`에서 `now ≥ 노드 시각 − 리드`인 노드의 `GuardEnemyClip`을 교전 상대 전원에게 튼다(`EnemyView.PlayKeyReaction`의 skip/delay 재사용). 커서는 예약이 든다(`Reservation`), 확정·취소·풀 반납에서 닫는다.
  - 방어 노드에서는 입력 경로(`PlayKeyReaction`의 guard 분기)와 대체 재생(`HandleExchangeCue`의 guard 분기)이 **이미 나간 노드면 아무것도 안 한다**(`keyReactionNode` 관용구). `CancelPendingKeyReactions`가 예정 출발한 적 공격을 지우지 않게 한다.
  - 노드 키에 적 클립이 없으면 지금처럼 적 합 칸 · `EnemyAttack` 폴백(그 경로는 손대지 않는다).
  - 마지막 노드는 기존 결정타 예약(`Reservation.attack`)이 이미 예정 출발이다 — 변경 없음.

- [x] **Step 5: 패리 반응과 반격 대미지 (적)**
  - `EnemyDirector.HandleKeySlash`: `IsParry`면 교전 상대 전원에 패리 변주 `enemyClip`을 **반격 프레임에 임팩트가 오게** 예약(delay = 반격 − 지금 − 리드, 음수면 skip). 접촉 시각에 진행 중인 공격 클립을 끊는다.
  - 반격 대미지: `EnemyDirector.ParryDamage` 게터(`MatchDamage` 옆, 직렬화 `parryDamage` 기본 2, 0이면 반격 대미지 끔). `SpendHealth`의 `Attacker.Player` 가드를 패리에만 연다(`SpendHealth(template, ParryDamage, 반격 프레임)`). 판정 대상 예약과 템플릿이 같을 때만.
  - 체력 바닥: `SpendHealth`가 바닥값을 받는다 — 처치 엔트리(`killOnSuccess`)의 마지막 노드면 0, 그 외 1(D7). 공격 노드·패리 모두 같은 함수를 지나므로 한 곳에서 끝난다.
  - 처치 판정(`KillsNow`)과 체력 공식(`ChartPlayer.BuildCursors`)은 손대지 않는다. 잔여 노트 수는 남은 체력을 따라 자동으로 준다.
  - 마지막 노드: 결정타 예약의 성공 경로(`EnemyView.Resolve` — 지금 "자기 공격을 끝까지 휘두른다")에서 패리면 튕겨나며 맞는 클립으로 바꾼다. 플레이어는 예약된 `PlayerParry` 그대로(Q2 확정).
  - 패리 변주에 `enemyClip`이 없으면 세트의 `defaultEnemyClip`(맞는 동작)으로 폴백 — 반격은 맞는 것이다. 대미지는 클립 유무와 무관하게 들어간다.
  - 탐색 교전: 반격이 같은 `SpendHealth`로 깎이는지 확인. 탐색의 처치 판정도 `owed == 0`이면 바닥 규칙이 그대로 맞는지 확인 필요.

- [x] **Step 6: 패리 연출**
  - `SfxTrigger.Parry`(enum **끝**에 추가) — 카탈로그 미배선이면 무음.
  - 히트스톱: `HitStopDirector`가 `OnKeySlash`를 듣고 `IsParry`면 접촉 시각(튕겨내기)과 반격 프레임(맞음)에 짧은 정지 둘(값은 직렬화 필드). Animator 배속으로만 — `Time.timeScale` 금지. ⚠ 첫 정지가 반격 프레임을 미는지 확인 — 밀면 대미지 표시 시각도 같이 민다.
  - 칼날 불꽃: `EffectTiming` **끝**에 `Parry` 추가, `PatternEffectDirector`가 접촉 시각에 `BladePath` 위치로 발사. 엔트리가 없으면 안 뜬다.
  - 레인: `KeyLaneView.Cut(…, perfect: true)` 경로가 이미 Perfect 칼선을 낸다 — 변경 없음.

- [x] **Step 7: 저작 툴**
  - `Pattern Studio › 키 세트`: `방어` 토글 옆에 `패리` 토글 — 키마다 패리 변주(플레이어 튕겨내기+반격 clip · 적 튕겨나며 맞는 clip) 저작, 세트 기본 패리 칸.
  - 마크: 플레이어 clip은 Impact(튕겨내기) 뒤에 **반격 마크**를 하나 더 찍는다(`Variant.counterImpact`, 클립 절대 초). 비면 반격 프레임 = Impact(튕겨내기와 같은 순간).
  - 미리보기: 적 clip의 Impact가 플레이어 반격 마크와 같은 프레임에 오는지 본다.
  - `StudioChecks`: 방어 노드 키에 패리 변주도 기본 패리도 없으면 **정보**(경고 아님 — 막기로 폴백하므로).

- [x] **Step 8: 문서 · 검증**
  - 루트 `CLAUDE.md` §1-1 방어 동작 줄에 패리 한 줄(술어 · 접촉 시각 · 데이터 위치) + 적 HP 줄에 "패리 반격은 보너스로 깎는다 · 처치 엔트리 마지막 노드 전 바닥 1" 한 줄, `Character/CLAUDE.md` §6에 블렌딩 규칙 한 줄, `Enemy/CLAUDE.md` §11-12 반격 대미지 · 바닥 · 예정 출발 한 줄.
  - `docs/!Guides/Guide_KeySlashSet.md`에 패리 변주 저작 절.
  - `game-qa-tester`로 검증 → `QA_InputVariety.md`. 확인 항목: 이른/늦은 Perfect에서 칼이 박에 만난다 · 패리 없이 전부 정타면 원콤(회귀 없음) · 변칙타 하나 + 패리 하나면 잔여 삽입 없음 · 패리로 넘친 대미지가 있어도 처치 엔트리 마지막 노드를 놓치면 안 죽는다(바닥 1) · Good 막기가 섞인 정예 사슬도 결정타가 나간다 · Good은 막기 · 변칙타는 피격 · 무입력 노드에서도 적 칼이 박에 온다 · 오토플레이가 패리를 친다 · 튜토리얼(창 넓음)에서 블렌딩이 깨지지 않는다.

---

## 3. 범위 밖

- 방어 노드 표시 아이콘(Research §3-1). 레인에 방어 노드 구분이 이미 있는지 **확인 필요** — 없으면 별도 단계로 더한다.
- 공격 패턴의 상호 공격(§11-10) 패리. 이번엔 `Attacker.Enemy`만.
- 키 둘 이상을 쓰는 노드(분기·동시 누르기).

## 4. 제약 확인

- 임팩트 시각: 마지막 노드는 `info.ImpactTime()` 그대로. 중간 노드 접촉 시각은 새 식이 아니라 노드 예정 시각(이미 있는 값)이다.
- `PatternHandler` 본체 변경은 페이로드 채우기뿐(Step 1). 판정 규칙 불변.
- enum 추가(`SfxTrigger` · `EffectTiming`)는 끝에.
- 풀 반납: `EnemyView.ResetState` · `Reservation` 정리에서 Step 4 커서와 Step 5 예약을 되돌린다.
- 방어 엔트리는 처치하지 않는다 — 반격은 체력을 깎지만 처치는 처치 엔트리가 한다.
- 적 HP 공식은 안 바뀐다. 체력 바닥 1은 패리가 없으면 노트가 남는 잔여 패턴에서만 발동한다(D7 예외).

---

## 5. 질문 (`>>>`로 답해 주세요)

- ~~Q1 반격 대미지 처리~~ → **보너스로 확정**(D7). C안(방어 노드를 체력에 넣기)은 철회 — 체력 공식은 그대로, 반격은 남은 체력을 미리 깎아 잔여 삽입을 줄인다.
- ~~Q2 마지막 노드 패리~~ → **기본안 확정**: 플레이어는 예약된 `PlayerParry` 그대로, 적만 튕겨난다(Step 5).
- ~~Q3 Step 4(적 공격 예정 출발)~~ → **진행 확정**.
- ~~Q4 블렌드 기본값~~ → **확정**: `guardBlendMin` 0.04 / `guardBlendMax` 0.12초(임시값, 플레이로 조정).

---

## 6. 구현 메모 (Plan과 다르거나 덧붙인 것)

- Step 1: 판정 회귀 기록 비교는 QA에 넘긴다(플레이가 필요하다). 코드상 판정 경로는 페이로드 두 칸(`NodeTime` · `Perfect`)을 채우는 것뿐이다.
- Step 3: 앵커 식을 `Pattern/Core/ImpactAnchor`(순수 함수)로 빼고 `KeySlashPlayback.AnchorTime(info)`가 앵커를 고른다. 유닛 테스트 `ImpactAnchorTests` 5개 통과.
- Step 4: 노드 키에 적 클립이 있는 방어 노드는 예정 출발이 전부 든다 — 입력 경로·적 합 신호는 그 노드를 건너뛴다(패리 반응만 입력이 건다). 적 클립이 없는 노드는 예전 적 합 폴백 그대로. 예정 출발은 지연 없이(skip만) 틀어서 `CancelPendingKeyReactions`에 안 지워진다.
- Step 5: 체력 바닥은 `SpendHealth(…, lastNode)` 한 곳. 연타는 노드가 하나라 `lastNode: true`. ⚠ 노트가 `ceil` 보다 많은 잔여 패턴이면 마지막 노드를 놓쳤을 때 예전엔 죽고 이제는 안 죽는다(빗나간 칼에 절단이 붙던 경우 — 의도된 변화).
- Step 7: 세트 기본 패리는 마크가 필요해 KeySlashSet 인스펙터에서 편집한다(창은 요약 + `인스펙터에서 편집` 버튼). StudioChecks 항목은 `(정보)` 접두로 구분한다(심각도 칸이 없다).
- Step 6: 반격 히트스톱은 접촉 정지만큼 뒤에 건다. 반격 대미지의 바 표시 시각은 그만큼 이를 수 있다(0.05초).
