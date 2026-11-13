# Plan — 키 슬롯의 방어 동작 (KeyGuard)

근거: `Research_KeyGuard.md`

## 결정

- **D1. 데이터 = 키 슬롯에 리스트 하나 더.** `KeySlashSet.Slot.guardVariants : List<Variant>`. 타입은 기존 `Variant` 재사용 — `clip` = 플레이어 막기, `enemyClip` = **그 막기에 막히는 적 공격**(임팩트 = 칼이 막기에 닿는 프레임). `bladePlanes`·`definitionCuts`는 안 쓴다. 변주 순환 규칙(같은 키 연속 = 다음 변주)도 공격과 같다.
- **D2. 고르는 곳은 `KeySlashSet.Resolve(KeySlashInfo)` 하나.** 콤보 변주 판정은 그대로 먼저. 그다음 `info.Template?.Attacker == Attacker.Enemy`면 방어 리스트에서 고른다.
  - 방어 리스트가 비면 **세트의 기본 방어 동작**(`KeySlashSet.defaultGuardClip`, 기본값 `Assets/05. Animations/Actions/Block/BlockIdle.anim`). `defaultEnemyClip`과 같은 관용구 — 세트 필드 하나, 키마다 안 채워도 된다. 적 클립이 없는 변주로 돌려주므로 적은 적 합 그대로(D4).
  - 기본 동작마저 비면 베기 변주로 폴백(배선 누락 시 예전 동작).
  - ⚠ `BlockIdle`은 **루프 클립(1.1초)이고 Impact가 없다** — `KeySlashPlayback`의 Impact 폴백이 트림 시작이라 막기 임팩트 = 입력 순간이다(`NodeImpact` 이펙트도 입력 순간에 뜬다). 마크는 Start 0 / End 1.1, 1박으로 둔다 — 박 창보다 길면 배속이 오른다(자세 유지 클립이라 티가 안 난다).
- **D3. 방어 키 동작은 정타·변칙타·헛손질 모두** 그 키의 막기가 나간다(판정과 무관 — 공격과 같은 규칙). 변칙타는 지금처럼 임팩트에 피격으로 끊긴다(막는 방향이 틀렸다). 판정·점수·체력 코드는 안 건드린다.
- **D4. 적: 막히는 공격.** 적중(정타·변칙타)이고 방어 변주에 `enemyClip`이 있으면 교전 상대 전원이 그것을 `PlayKeyReaction`으로 튼다(`ResolveEnemy`로 적 임팩트 = 플레이어 막기 임팩트). `keyReactionNode`를 적어 그 노드의 적 합은 물러난다. **적 클립이 없으면 아무것도 안 한다 — 적 합이 그대로 나간다.** `defaultEnemyClip`(맞는 동작)으로 폴백하지 않는다.
- **D5. 방어 변주는 사망·절단에 안 쓴다.** `LastNodeVariant`·`ResolveDeathSet`의 키 변주 경로에 `AttackerOf(r.template) == Attacker.Player` 조건 추가 — 방어 처치는 패턴 `EnemyDeath`·`BladePlane`으로. (지금은 방어 처치에도 베기 변주의 적 클립이 사망 클립으로 쓰이고 있었다 — 이것도 같이 고쳐진다.)
- **D6. 마지막 노드 = 결정타 `PlayerParry`가 이긴다**(기존 §6-1 규칙, 코드 변경 0). 슬롯이 비면 마지막 방어 키 동작이 `KeySlashPlayback` 임팩트 정렬로 마무리 막기가 된다(이것도 코드 변경 0).
- **D7. 트레일은 막기에서 안 켠다**(확정). `HandleKeySlash`가 방어 패턴 입력이면(`IsGuard(info)` — 기본 방어 동작 포함) `StartSwordTrail`을 건너뛴다. 직전 베기 트레일은 새 클립 진입(`PlaySlot` → `RaiseSwingEnded`)이 이미 끈다.
- **D8. `NodeImpact` 이펙트는 따라온다**(코드 변경 0) — 시각이 `Resolve(info).clip`의 Impact라 막기 순간에 뜬다. 조건 `Matched` = 막았다(스파크), `OffKey` = 방향이 틀렸다.

## 범위 밖

- 방어 콤보(노드별 방어 변주) — 사례가 없다. 필요하면 `comboVariants`가 이미 방어 패턴에서도 이긴다.
- Studio 점검 목록에 "방어 동작 없음 → 베기로 폴백" 항목 — 툴 키 목록에서 바로 보이므로 생략.

## 단계

- [x] **Step 1 — 데이터.** `KeySlashSet.Slot.guardVariants` 추가, `EnsureSlots`에서 null 보정, `Resolve(int key, int pressCount, bool guard)`(기존 시그니처는 `guard: false` 위임), 에디터용 `EditorGuardVariants(key)`. `OnValidate` 경고는 공격 리스트만 그대로(방어는 선택 사항). 세트 필드 `defaultGuardClip : ClipAlignment` + 그것을 감싼 변주(`[NonSerialized]` 캐시, 적 클립 없음).
- [x] **Step 1-1 — 에셋 배선.** 씬이 쓰는 `KeySlashSet` 에셋의 `defaultGuardClip`에 `BlockIdle.anim`(Start 0 / End 1.1 / 1박 / 배속 1).
- [x] **Step 2 — 선택.** `Resolve(in KeySlashInfo)`: 콤보 다음에 방어 패턴이면 `방어 변주 ?? 기본 방어 변주 ?? 베기 변주`(D2). 헬퍼 `IsGuard(in KeySlashInfo)` 하나 — 플레이어 트레일·적 반응이 같이 묻는다.
- [x] **Step 3 — 플레이어.** `CharacterActionPlayer.HandleKeySlash`: 방어 변주면 트레일 메시지·`keySlashTrailOn` 생략(D7). 나머지 경로 그대로.
- [x] **Step 4 — 적.** `EnemyDirector.PlayKeyReaction`: `AttackerOf != Player` 조기 return을 "방어면 `variant.HasEnemyClip`일 때 `variant.enemyClip`, 없으면 return"으로 바꾼다(D4). 정렬·`keyReactionNode`는 기존 코드 그대로.
- [x] **Step 5 — 사망·절단 격리.** `LastNodeVariant`·`ResolveDeathSet`(`keyVariant`)에 공격 패턴 조건(D5).
- [x] **Step 6 — 툴.** `KeySlashToolWindow` 키 목록 상단에 `베기 / 방어` 토글 — 방어면 `EditorGuardVariants`를 편집하고 `기본 방어 동작` 필드를 보인다(빈 키는 "기본 방어 동작" 표시). 방어 모드에서: 적 칼럼 이름 "막히는 적 공격", 적 프리뷰 폴백 없음(`enemyClip`만), 절단·굽기 UI 숨김, `Summary`에서 절단 표시 생략.
- [x] **Step 7 — 문서.** `CLAUDE.md` §1-1에 방어 동작 한 단락, `docs/!Guides/Guide_KeySlashSet.md`에 방어 탭 사용법.
- [ ] **Step 8 — QA.** `game-qa-tester`: 방어 패턴에서 정타/변칙타/헛손질 각각 막기 재생 · 적 막히는 공격 임팩트 = 막기 임팩트 · 적 클립 없는 변주는 적 합 유지 · 방어 리스트 빈 세트 회귀 0 · 방어 처치 엔트리 사망 클립이 패턴 `EnemyDeath` · `PlayerParry` 결정타가 마지막 노드에서 이김.
  - 진행: 테스트 벤치 검증 완료(BUG-1 트레일 → 막기 중 `Animator.fireEvents` 끔으로 수정, 재검증 Pass). **남음**: BattleScene 실플레이로 적 반응·방어 처치 사망·`PlayerParry` 확인(`QA_KeyGuard.md`).
- [x] **Step 9 — 테스트 벤치 방어 모드**(사용자 요청으로 범위에 추가). `KeySlashTestBench`에 `방어 모드` 토글(OnGUI) + `guardPattern`(비면 에디터가 Templates의 `Block` 방어 패턴). 켜면 키 입력의 템플릿 = 방어 패턴 → `Resolve(info)`가 막기를 고르고, 적은 막기 변주의 적 클립, 없으면 **그 키의 베기 클립**을 휘두른다(벤치 전용 — 사용자 결정, 게임 `PlayKeyReaction`은 적 합 그대로).
