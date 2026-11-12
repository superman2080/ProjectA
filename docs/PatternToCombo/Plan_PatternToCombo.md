# Plan — 일반 패턴을 콤보로 바꾸기 (PatternToCombo)

근거: `Research_PatternToCombo.md`

## 결정
- **D1. 버튼 자리**: `Pattern Studio › 3 동작`의 플레이어 슬롯 선택기(`DrawPlayerSlotSelector`) 아래에 `콤보로 바꾸기` 버튼. 보이는 조건 = 콤보가 아님 · 연타 아님 · `Attacker.Player`.
- **D2. 채우는 값**: 노드 0 … n−2 ← `playerExchangeClips[i]` / `enemyExchangeClips[i]`, 마지막 노드 ← `playerAttack`(적 클립은 비움 → `EnemyDeath`·기본 맞는 동작 폴백). 클립이 없는 슬롯의 노드는 **비워 둔다**(런타임은 그 키의 일반 키 베기를 낸다). 하나도 채울 클립이 없으면 아무것도 바꾸지 않고(변주 리스트를 비운다) "클립을 직접 넣으라"는 알림을 띄운다.
- **D3. 복사 범위**: 클립 · 트림(start/duration) · Impact · 배속 · 박 · 추가 임팩트. `libraryEntryId`는 **복사하지 않는다**(콤보 칸은 라이브러리 동기화 대상이 아니다). 절단면은 비운다(`4 절단`에서 굽는다).
- **D4. 옛 슬롯은 지우지 않는다** — `playerAttack`·합 슬롯은 콤보에서 안 쓰이고, 남겨 두면 콤보 변주를 비우는 것만으로 원래 패턴으로 돌아간다.
- **D5. Undo 한 번**으로 되돌릴 수 있다(`Undo.RecordObject`).
- **D6. 알림**: 결과를 `ShowNotification`으로 — 채운 노드 수, Impact가 비어 있는 노드 번호(→ 동작에서 찍어야 준비 동작이 보인다).
- **D7. 계산은 `Pattern`의 에디터 메서드 하나**(`EditorConvertToCombo()`, `#if UNITY_EDITOR`)에 둔다. 버튼은 그것을 부르고 결과만 표시한다.

## 단계
- [x] Step 1: `Pattern.EditorConvertToCombo()` — D2·D3 규칙으로 `comboVariants`를 노드 수만큼 채우고, 채운 노드 수와 Impact 빈 노드 목록을 돌려준다. 이미 콤보면 아무것도 안 한다.
- [x] Step 2: `3 동작` 버튼(D1·D5·D6). 누른 뒤 패널이 콤보 모드로 다시 열린다(기존 `IsComboTarget` 경로가 처리).
- [x] Step 3: `Pattern(7, 4)`에 적용(노드 0 = 합 클립 Impact 0.427, 노드 1 = 결정타 클립 Impact 1.396). 옛 슬롯 유지.
- [x] Step 4: 문서 — `Guide_ComboPattern.md`·`Guide_PatternStudio.md`에 "일반 패턴을 콤보로" 한 단락, CLAUDE.md §17에 한 줄.

## 확정 (사용자 피드백)
- D4: 옛 슬롯은 일단 남긴다.
- 대상은 공격 패턴(`Attacker.Player`)만.
