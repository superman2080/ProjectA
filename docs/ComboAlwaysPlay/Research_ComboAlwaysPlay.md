# Research — 판정과 무관하게 재생되는 콤보 (ComboAlwaysPlay)

## 0. 요구
- 물러났다가(`Jump_B_Anim`) 찌르며 관통하는(`Stab_5`) 콤보처럼 **이동이 곧 안무인 콤보**는 노드마다 무엇을 쳤든 콤보 클립이 그대로 나가야 한다.
  예전 합(§6-1)의 "입력이 없어도 노드마다 클립이 나간다" 기능을 여기에 가져온다.
- 정타·변칙타 대미지는 노드마다 체력 바에서 깎지 않고 **마지막 노트 타격 순간에 한 번에** 보여 준다(타격감).

## 1. 지금 콤보 클립이 고르는 경로
- 변주를 고르는 곳은 `KeySlashSet.Resolve(in KeySlashInfo)` 하나다(`Pattern/KeySlashSet.cs:111`).
  `Kind == Matched`일 때만 `Pattern.ComboVariantAt(node)`, 아니면 키의 일반 변주(`Resolve(key, pressCount)`).
- 이 함수 하나를 네 곳이 같이 부른다.
  - 플레이어 베기 — `CharacterActionPlayer.HandleKeySlash`(`:1760`)
  - 적 맞는 동작 — `EnemyDirector.HandleKeySlash` → `head.lastVariant` → `PlayKeyReaction`(`:2355`, `:2379`)
  - 사망 클립·절단면 — `EnemyDirector.LastNodeVariant` / `LastNodeHitClip`(`lastVariant`·`lastNodeLanded`)
  - 노드 임팩트 이펙트 — `PatternEffectDirector.HandleKeySlash`(`:390`)
- 재생 구간·배속은 `KeySlashPlayback.Resolve`(플레이어·적 공용). 마지막 노드는 `IsLastNode && Lands`일 때 임팩트(`Deadline + ImpactOffset`)에 정렬한다(`:60`).

## 2. 입력 종류별로 지금 일어나는 일
| 입력 | 이벤트 | 플레이어 클립 | 적 |
|---|---|---|---|
| 정타 | `OnKeySlash(Matched)` → `OnNodeJudged` → `OnExchangeCue(입력)` | 콤보 변주 | 변주 적 클립(없으면 `defaultEnemyClip`) |
| 변칙타 | `OnKeySlash(OffKey)` → 같음 | 키의 일반 베기 | 일반 베기의 적 클립 |
| 헛손질(창 밖) | `OnKeySlash(Whiff)` 만 | 키의 일반 베기(**진행 중인 콤보 클립을 끊는다**) | 아직 시작 안 한 적 반응을 지운다(`CancelPendingKeyReactions`) |
| 무입력 | 노드 0…n−2: 창이 닫힐 때 `OnExchangeCue(대체 재생)` / 마지막: 만료 | 없음(Idle) — 플레이어는 합을 안 듣는다 | 적 합 원소(콤보엔 없음) |

- 헛손질의 `Template`은 판정 대상 패턴이다(`PatternHandler.cs:575`) — 판정 대상이 이 콤보인지 알 수 있다.
- **거리 커브는 입력과 무관하게 돈다** — 결정타 예약이 없는 공격 패턴은 월드 시계(`PlayerCombatMover.UsesWorldClock`, `rel = Time.time − 임팩트 − 정지 누적`). 끝 키가 음수면 축 뒤집기(`DuelCurveEndsBehind`)도 성패를 안 본다.
  → 무입력·변칙타에서 **몸은 물러나고 관통하는데 클립만 다른 것**(문워크·막힌 베기로 관통)이 실제 문제다.

## 3. 옛 합 대체 재생 배관(남아 있는 것)
- 타이머: `PatternHandler.EmitFallbackCues`(`:807`, `Update`에서 `SkipMissedNodes`·만료보다 먼저) + 커서 `ActivePattern.NextCueNode`.
  입력 신호는 `EmitInputCue` — **Miss가 아닌 판정이면 변칙타도** 낸다(`:608`).
- 시각: 노드 0…n−2만, **그 노드의 Good 창이 닫힐 때**(`nodeTime + goodWindow`). 늦은 만큼 감는다(`ExchangeCueInfo.SkipSeconds`).
- 따라잡기 수학: `Pattern/Core/ExchangePlayback`(테스트 있음) — 늦은 입력이면 Impact까지 배속을 올리고 못 따라잡으면 시작선을 자른다.
- 플레이어 쪽 소비자 `CharacterActionPlayer.HandleExchangeCue` / `PlayExchangeElement`(`:1540`)는 **코드는 있지만 구독돼 있지 않다**.
- 소비자: `EnemyDirector.HandleExchangeCue`(적 합 원소 — 콤보엔 없어 `ResolveClip`이 null), `PatternEffectDirector`(`NodeHit` 이펙트).

### 그대로 못 쓰는 이유
- **마지막 노드가 범위 밖이다**(0…n−2). 이 콤보의 핵심은 마지막 찌르기다.
- **창이 닫힐 때 시작하면 마지막 노드는 와인드업이 사라진다** — 마지막 노드 창 끝 = `Deadline`이고 임팩트는 `Deadline + ImpactOffset`이라 남는 시간이 `ImpactOffset`뿐이다. 칼이 절단 순간에 닿으려면 클립을 거의 임팩트 프레임부터 틀어야 한다.
- 일반 노드도 창 끝 시작이면 `goodWindow`(0.1초)만큼 감아야 해 준비 동작이 잘린다.

## 4. 체력 바(대미지 표시)
- 논리 체력 `owed`는 판정 순간에 깎인다(`EnemyDirector.HandleNodeJudged` → `SpendHealth`, `:2344`). 처치·잔여 삽입·실루엣이 완료 순간에 읽으므로 **이 시점은 옮기면 안 된다**(CLAUDE §11-12 "체력은 완료 이전에 확정된다").
- 바에 보일 시각은 `HitShowTime(info)`(`:655`) — 합 원소가 있으면 그 박의 끝, **없거나 마지막 노드면 그 패턴의 임팩트(`head.impactTime`)**.
- `TickHealthDisplay`는 같은 프레임에 몰린 연속 `Hit`을 **마지막(누적) 하나만** 낸다.
- **콤보 패턴 에셋 9개는 전부 `playerExchangeClips`가 비었거나 빈 칸뿐이다** → 지금도 콤보의 피해는 노드마다가 아니라 **마지막 노드 임팩트에 한 번에** 바에 보인다. 다만 "합 원소가 없다"는 우연에 기대고 있다.
  ⚠ 판정 대상 예약이 없으면(`KeySlashTestBench`·드릴) `head == null`이라 즉시 보인다.

## 5. 제약
- 타이머는 `PatternHandler` 하나에 둔다(§6-1 — 소비자마다 타이머를 들면 어긋난다).
- 변주 선택은 `KeySlashSet.Resolve` 하나(§1-1). 여기를 바꾸면 플레이어·적·사망·절단·이펙트가 같이 따라온다.
- `OnKeySlash`는 판정·완료보다 먼저 나간다(절단 각도). 새 신호도 그 순서를 깨면 안 된다.
- 기존 콤보의 "변칙타 = 막힌다" 규칙은 의도된 것(§1-1 방어)이라 **기본 동작은 유지**해야 한다.
- `KeySlashKind`는 직렬화되지 않는 런타임 enum이다(값 추가 안전).
