# 남은 일 — 키 베기 전투 (KeySlashCombat)

구현과 QA 재검증(`QA_KeySlashCombat.md` RV-1~RV-7)이 끝난 뒤 남은 일이다. 근거: `Plan_KeySlashCombat.md` "구현 메모"·"범위 밖".

## 1. 바로 해야 할 것

- [ ] **`BattleScene` 저장.** 아래 수정이 저장되지 않았다. 에디터에 원래 있던 저장 안 된 변경과 섞여 있으니 확인 후 저장한다.
  - `Point_1~9`·`PatternGuideLine`·`PatternLine` 삭제
  - `ComboGroup` 스케일 0.6
  - `EnemyDirector.keySlashSet` 연결

## 2. 결정이 필요한 것

- [ ] **늦은 Good 창(0.1초) 동안 링을 남길지.** 링과 고정 고리(`FocusRingView.targetRing`)는 `ExpectedTime` 정각에 수축을 끝내고 사라진다. 판정 창은 그 뒤로 `goodWindow`만큼 더 열려 있어서, 늦게 칠 때는 기준이 화면에 없다.
  - 남기기: 수축이 끝난 링을 창이 닫힐 때까지 `endSize`로 붙잡아 둔다.
  - 지금대로: 정각에 사라진다.
  - 결정 후 Plan Step 2-6(플레이테스트 확인)을 닫는다.
- [ ] **`Tutorial` 씬 정리 방식.** `Point_1~9`·라인 오브젝트가 남아 있고 삭제된 스크립트 컴포넌트(missing script)를 들고 있다. `HighlightStep` 슬롯이 그 Point들을 가리킨다.
  - 강조 대상을 무엇으로 바꿀지(링 자리 · 적 · 강조 스텝 삭제)를 정해야 오브젝트를 지울 수 있다.
  - 드릴 문구에 "획을 그어라" 류가 남아 있으면 같이 고친다.

## 3. 에셋 작업

- [ ] **키 4·9 클립.** 나머지 키는 배정됐다(`Guide_KeySlashSet.md` "현재 채워진 칸"). 키 5의 `Stab_5`는 `MediumAttk1~3`으로 바뀌었다.
- [ ] **적 클립이 없는 변주**(키 1·2·5의 #1·#2·6·8)에 맞는 동작을 짝짓는다.
- [ ] **키별 적 클립·절단면(`Variant.enemyClip`·`bladePlanes`).** `Tools/Key Slash Tool`의 `적용 + 굽기`로 채운다. 비어 있으면 패턴의 `EnemyHit`·`EnemyDeath`·`BladePlane`으로 폴백한다.
- [ ] **정예 적.** 모델·프리팹·`EnemyDefinition` 에셋을 만들어 `EnemyDirector.eliteDefinition`에 꽂는다. 채보에서는 `Pattern Chart Tool`의 `정예 사슬` 토글로 켠다.
- [ ] **특별 처치 애니메이션.** 슬롯은 처치 패턴의 `Pattern.PlayerAttack`이다. 아래 7번의 재설계 뒤에 만든다.

## 4. UI

- [ ] **일시정지 패널의 링 번호 토글.** `Toggle` 오브젝트를 만들어 `PauseDirector.ringKeyLabelToggle`에 연결한다. 코드는 이미 있다(`GameProgress.ShowRingKeyLabel`).

## 5. 실제로 돌려 보지 못한 경로

테스트 채보 `Dreamer_Lv10`에 해당 상황이 없어 코드로만 확인했다. 해당 채보·에셋이 생기면 QA를 다시 맡긴다.

- [ ] 특별 처치가 시작되기 전에 미스가 나서 예약이 취소되는 경우(첫 노드·중간 노드 미스).
- [ ] 사슬 앞쪽 엔트리의 미스가 뒤쪽 처치 엔트리의 특별 처치를 막는지.
- [ ] 끼울 잔여 패턴이 전혀 없을 때 남은 HP를 버리는 경로(`EnemyDirector.DropCarriedHealth`).
- [ ] 정예 사슬 전체 흐름(정예 에셋 필요).
- [ ] 같은 키 연타 시 변주 순환과 키별 절단 평면(변주 2개 이상 필요).
- [ ] 연타 패턴 회귀.
- [ ] 튜토리얼 드릴(위 2번 결정 뒤).
- [ ] 곡 종료 뒤 `GameSession.LastResult`가 전부 0으로 읽힌 원인 확인.

## 7. 특별 처치 재설계 (docs/FinisherCombo — 결정됨, 미착수)

- **합친 안으로 간다.**
  - 채보가 사슬 처치 엔트리 뒤에 연출 칸(박 수)을 예약한다.
  - 정예는 노트 수보다 많은 체력을 가진다.
  - 사슬 전체가 정타면 특별 처치가 그 칸에서 남은 체력을 깎는다. 실패하면 잔여 패턴이 그 칸에서 갚는다(채보를 밀지 않는다).
- 저작은 `Tools/Pattern Action Editor`가 맡는다.
  - 박 길이 칸, 칼질마다 절단면(키 베기 툴의 `TryDeriveImpactPlanes` 공용), 채보 칸 길이 검사.
- Research → Plan부터 시작한다.

## 6. 범위 밖(별도 작업)

- 보스.
- `Pattern Chart Tool`·`Pattern Action Editor`의 합 저작 UI 정리. 데이터는 남아 있고 대체 재생이 여전히 쓴다.
