# Research — 키 슬롯의 방어 동작 (KeyGuard)

> 요구: `KeySlashSet`의 키 슬롯에 **방어 패턴(`Attacker.Enemy`)일 때 나오는 동작**을 추가한다.

## 1. 지금 방어 패턴에서 키를 누르면 일어나는 일

| 누가 | 무엇이 | 코드 |
|---|---|---|
| 플레이어 | **그 키의 베기**(공격 클립)가 나간다 — 패턴 역할을 안 본다 | `CharacterActionPlayer.HandleKeySlash` (1762) → `KeySlashSet.Resolve(info)` |
| 플레이어 · 마지막 | 결정타 `Pattern.PlayerParry`가 임팩트 정렬로 예약된다. 시작하면 이후 키 베기는 버린다(`finalStarted`) | `CharacterActionPlayer` 1234 |
| 적 | 키 반응 **없음** — `PlayKeyReaction`이 `AttackerOf != Player`면 return. 노드마다 **적 합**(`EnemyExchangeClips`, 공격)이 나간다 | `EnemyDirector.PlayKeyReaction` 2394 · `HandleExchangeCue` |
| 이펙트 | `NodeImpact` 큐가 **베기 클립의 Impact** 시각에 뜬다 | `PatternEffectDirector.HandleKeySlash` 405 |
| 판정 | 변칙타 → `MarkIncorrect` → 임팩트에 피격(`hasPendingHit`). 바뀔 것 없음 | `CharacterActionPlayer` 1644 |
| 절단 · 사망 | `head.lastVariant`가 방어 패턴에서도 기록된다 → 방어 처치 엔트리면 **베기 변주의 적 클립·절단면**이 사망 클립·세트 선택에 쓰인다 | `EnemyDirector` 2375 · `LastNodeVariant` 2423 · `ResolveDeathSet` 2744 |

즉 방어 패턴인데 화면에서는 **플레이어가 베고, 적이 그 베기를 무시한 채 자기 합으로 공격**한다.

## 2. 재사용할 수 있는 것

- **`KeySlashSet.Variant`**(플레이어 클립 + 적 클립 + 절단면)는 방어에도 그대로 맞는다 — 플레이어 클립 = 막기, 적 클립 = **그 막기에 막히는 적 공격**. 절단면만 안 쓴다.
- **변주 선택 단일 지점** `KeySlashSet.Resolve(KeySlashInfo)` — 플레이어 · 적 반응 · `lastVariant` · `NodeImpact` 이펙트 · 이펙트 툴 프리뷰가 전부 이것을 부른다. 여기서 갈라 주면 소비자 대부분이 공짜로 따라온다. `info.Template.Attacker`가 이미 페이로드에 있다.
- **`KeySlashPlayback.Resolve`/`ResolveEnemy`** — 박·다음 노트 배속, 마지막 노드 임팩트 정렬, 적 임팩트를 플레이어 임팩트에 맞추는 계산. 클립 종류를 모른다.
- **`head.keyReactionNode`** — 그 노드에 키 반응이 나갔으면 적 합이 물러난다(`HandleExchangeCue` 2476). 방어에서 "막히는 적 공격"이 적 합을 대신하는 데 그대로 쓴다.
- **`PlayKeyReaction`의 정렬** — `ResolveEnemy`로 적 클립 임팩트를 플레이어 임팩트에 맞춘다. 방어에서는 적 칼이 막기에 닿는 순간이 된다.

## 3. 제약 · 함정

- **`lastVariant` 오염** — 방어 변주의 `enemyClip`은 **공격** 클립이다. 지금 구조 그대로면 방어 처치 엔트리에서 `LastNodeVariant`가 그것을 **사망 클립**으로 쓴다. `ResolveDeathSet`도 방어 변주의 (빈) 절단면을 본다 → `PlanesFor`가 null이라 패턴 평면으로 폴백하긴 하지만, 사망 클립은 막아야 한다.
- **`defaultEnemyClip`(Block_Break)은 맞는 동작**이다 — 방어 변주에 적 클립이 없을 때 이것으로 폴백하면 안 된다(적이 공격 대신 맞는다). 폴백은 "적 합 그대로"여야 한다.
- **트레일** — `HandleKeySlash`가 무조건 `StartSwordTrail`을 보낸다. 막기 동작에 트레일을 켤지 결정이 필요하다.
- **결정타가 이긴다** — 마지막 노드는 `PlayerParry`가 이미 시작했으면 방어 키 동작도 버려진다(§6-1 규칙 그대로). 슬롯이 비면 키 동작이 `KeySlashPlayback`의 임팩트 정렬 경로를 타서 자연히 마무리 막기가 된다.
- **콤보** — `comboVariants`는 정타면 키 변주보다 먼저 이긴다. 방어 패턴에 콤보를 저작한 사례는 없다.
- **툴** — `KeySlashToolWindow`는 `EditorVariants(key)` 한 리스트만 편집하고, 적 프리뷰는 `HitClipOf`(기본 맞는 동작 폴백)를 쓴다. 굽기(절단)는 방어에 무의미하다.
- **`Slot`은 `[Serializable]` 클래스** — 필드를 추가해도 기존 에셋은 빈 리스트로 읽힌다(마이그레이션 불필요).
