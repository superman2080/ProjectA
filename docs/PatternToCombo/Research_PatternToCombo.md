# Research — 일반 패턴을 콤보로 바꾸기 (PatternToCombo)

## 요구
1. `Pattern(7, 4)`를 콤보 패턴으로 바꾼다.
2. Pattern Studio에 "일반 패턴 → 콤보" 변환 기능을 넣는다.

## 콤보의 정의 (현재 코드)
- `Pattern.HasCombo`(`Pattern/Pattern.cs:596`) = `comboVariants` 중 `clip.IsUsable`인 원소가 **하나라도** 있다. 별도 플래그가 없다.
- `comboVariants : List<KeySlashSet.Variant>` — 원소 i = 노드 i. `Variant`는 `clip`(플레이어) · `enemyClip`(적 맞는 동작, 비면 KeySlashSet 기본 맞는 동작 / 처치면 패턴 `EnemyDeath`) · `bladePlanes`/`definitionCuts`(절단면, 비면 패턴 평면 폴백).
- 비어 있는 노드는 런타임에 그 키의 일반 키 베기가 나간다(`KeySlashSet.Resolve`). 그래서 노드 일부만 채워도 성립한다.
- 편집 접근자: `Pattern.EditorComboVariants`, `EditorEnsureComboLength()`.
- 콤보의 Impact 폴백은 **트림 시작**이다(키 베기 규약). Impact가 0이면 입력 순간에 칼이 닿는 것으로 보고 준비 동작이 사라진다.

## 콤보가 되면 안 쓰이는 슬롯
- 결정타 `playerAttack` — 콤보는 결정타를 예약하지 않는다(CLAUDE.md §1-1, `SoloFinisherClip = finisherSolo && !HasCombo`).
- 플레이어 합 `playerExchangeClips` — KeySlashCombat 이후 플레이어는 합을 듣지 않는다(§6-1). 이미 죽은 데이터다.
- `3 동작`은 `IsComboTarget`이면 결정타·합 칸을 그리지 않는다(`PatternActionEditorWindow.cs:217, 450, 1785`).
- 적 쪽 `enemyFeint`·`enemyDeath`·`enemyHit`은 콤보에서도 그대로 쓰인다(폴백 대상).

## 변환 재료 — 일반 패턴이 이미 든 클립
| 노드 | 플레이어 | 적 |
|---|---|---|
| 0 … n−2 | `playerExchangeClips[i]` | `enemyExchangeClips[i]` |
| n−1 (마지막) | `playerAttack` | 없음(비우면 `EnemyDeath`/기본 맞는 동작 폴백) |

- 둘 다 `ClipAlignment`이고 `Variant.clip`도 `ClipAlignment`라 값 복사로 끝난다(`EditorAssign(clip, start, duration, impact, speed, beats)` + `EditorSetExtraImpacts`).
- ⚠ 합 슬롯은 Impact를 비우는 규약이었다(§6-2 "합·밀림·견제는 Impact를 비운다"). 비어 있으면 콤보의 트림 시작 폴백을 타서 준비 동작이 안 보인다 — 변환 후 `3 동작`에서 Impact를 찍어야 한다.
- ⚠ `libraryEntryId`: `BeatClipSync`는 `comboVariants`를 동기화하지 않는다. 복사하면 연결된 것처럼 보이지만 안 따라간다.

## Pattern(7, 4) 현재 값
- 노드 `7, 4`, `attacker = Player`.
- `playerExchangeClips[0]`: Impact 0.427, beats 1 → 노드 0.
- `playerAttack`: duration 1.749, Impact 1.396 → 노드 1.
- `enemyExchangeClips[0]`: 비어 있음. `enemyFeint`·`enemyDeath` 있음.
- `nodeDuelCurves` 2개(노드별) — 콤보도 같은 커브를 쓰므로 그대로 둔다.

## 제약
- 연타(`IsMash`)는 콤보가 될 수 없다(`IsComboTarget`이 막는다).
- 방어 패턴(`Attacker.Enemy`)의 노드는 플레이어가 받아내는 동작이다. 콤보 변주는 정타 베기 대체라 공격 패턴 전용으로 본다.
- 툴 UI 문자열에 아이콘 금지, C# 식별자는 영어 PascalCase(메모리 규칙).
