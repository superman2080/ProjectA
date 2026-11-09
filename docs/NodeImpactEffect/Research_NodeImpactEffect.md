# Research — 노드마다 칼이 닿는 순간의 이펙트 (NodeImpactEffect)

> 요청: 콤보(그리고 키 베기 패턴)에서 **노트마다** 칼이 닿는 순간에, 그 노트의 **정타·변칙타**에 따라 이펙트를 내고 싶다. 놓친 노트는 이펙트를 내지 않는다(만들지 않음 — 필요하면 나중에 enum 끝에 추가).

## 1. 지금 이펙트 큐가 표현할 수 있는 것

`PatternEffectCue`(`Pattern/Core/PatternEffectCue.cs`) — 큐 하나 = 언제(`timing` + `nodeIndex` + `timeOffset`) · 어디(`anchor`) · 어떤 조건(`condition`).

| 타이밍 | 시각 | 노드별? | 칼이 닿는 순간? |
|---|---|---|---|
| `PatternStart`·`FirstNode`·`LastNode`·`Impact` | 큐 투입 시점에 계산 | 아니오 | `Impact`만(패턴 마지막 한 번) |
| `Node` | 노드 i 입력 **예정** 시각 + offset | 예 | 아니오 — 키 베기 칼은 입력 + `(Impact − Start)/배속` 뒤에 닿고 배속이 BPM·다음 노트에 따라 바뀐다 |
| `MashHit` | 연타 타격 순간(사건) | — | — |
| `NodeHit` | 합 신호(`OnExchangeCue`) 순간(사건) | 예(0 … n−2) | 아니오 — 입력 순간. 놓친 노드도 창 끝 대체 재생으로 발사된다. 마지막 노드 없음 |

| 조건 | 뜻 | 쓸 수 있는 시각 |
|---|---|---|
| `Always` | 무관 | 전부 |
| `Success`·`Parry`·`Evade` | **패턴 전체** 결과(완주 성공 / 적이 막음 / 적이 물러남·플레이어 피격) | `LastNode` 이후(`IsTimingValid`) · 사건 타이밍에서는 금지 |

→ **노드 단위의 "칼이 닿는 순간"과 "그 노드의 결과"를 둘 다 표현할 수 없다.**

⚠ `EffectTiming`·`EffectCondition`은 명시 정수가 없어 **서수가 직렬화 키**다 — 새 값은 반드시 enum 끝에 붙인다.

## 2. 런타임에 이미 있는 정보

- `PatternHandler.OnKeySlash(KeySlashInfo)` — 키 입력마다 **정확히 한 번**, 판정·완료보다 먼저(§3 입력 계층). `Kind`(`Matched` 정타 / `OffKey` 변칙타 / `Whiff` 헛손질 / `Mash`), `Lands`(정타·변칙타), `Template`, `NodePosition`, `IsLastNode`, `Deadline`, `Bpm`, `NextNoteTime`.
- 그 입력의 칼이 닿는 시각 = `KeySlashPlayback.Resolve(variant.clip, info, now, dt).ImpactAt` — 변주는 `KeySlashSet.Resolve(info)`(콤보면 그 노드 변주, 아니면 키의 변주). **플레이어 베기(`CharacterActionPlayer.HandleKeySlash`)와 적 맞는 동작(`EnemyDirector.PlayKeyReaction`)이 이미 같은 함수·같은 입력으로 이 값을 쓴다.** 마지막 노드는 `Deadline + ImpactOffset`(절단 순간)에 정렬된다.
- **다음 입력이 앞 베기를 끊는다** — `EnemyDirector.HandleKeySlash`가 새 입력마다 아직 시작 안 한 적 반응을 지운다(그 칼은 안 닿는다, docs/KeySlashStartPlayback D5).
- `KeySlashSet`은 `EnemyDirector.keySlashSet`(직렬화 필드)이 든다. `PatternEffectDirector`는 이미 `enemyDirector`를 배선해 들고 있다(`OnEnemyReacted`).

## 3. 이펙트를 쓰는 곳

- **런타임** `PatternEffectDirector`: `OnPatternQueued`로 시각 큐를 예약, `OnPatternComplete`·`OnEnemyReacted`로 결과를 채움, `OnMashHit`·`OnExchangeCue`로 사건 큐를 바로 `Fire`. 예약은 `Time.time` 축이고 히트스톱은 파티클 배속만 얼린다(§7-3·§7-4).
- **검증**: `Pattern.ValidateEffectCues`(848-870), 사건 큐 조건 검사(736·774-776), `StudioChecks`(168-171).
- **툴** `PatternEffectWindow`: 큐 목록 라벨(219-243), `ResolveCueTime`(289 — 사건 큐는 0), 타임라인 막대(679-686, 사건 큐 제외), 조건 드롭다운(534-535)·라벨(553-555)·색(713-715), 사건 큐 안내(570-586), 칼날 경로 우클릭 오프셋 집기(1315), 프리뷰 파티클(1340 — 큐마다 인스턴스 하나, `Simulate`). 콤보 노드 해석 `ResolveComboAt`/`TryComboNode`가 이미 노드별 `KeySlashPlayback.Resolve`를 부른다(이번 세션 추가).
- **테스트** `PatternEffectCueTests`.

## 4. 제약

- 결과(정타·변칙타)는 입력 순간에 확정되고 칼은 그 뒤에 닿는다 — **예약 시점에 조건을 이미 안다**. 패턴 결과 조건처럼 나중에 채울 필요가 없다.
- 키 베기는 공격 패턴 전부(콤보·비콤보)에서 나간다. 방어 패턴(`Attacker.Enemy`)에서도 플레이어는 키 베기를 한다(적 반응만 없다).
- 연타 입력(`Kind == Mash`)과 헛손질은 노드에 붙지 않는다.
- 툴은 노드 간격을 모른다 — 이펙트 툴의 `노드 간격`(등간격) · `BPM` 가정으로 그린다(기존 규율).
