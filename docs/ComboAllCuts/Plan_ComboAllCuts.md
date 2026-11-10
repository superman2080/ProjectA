# Plan — 콤보 전체 칼질 절단 (ComboAllCuts)

근거: `Research_ComboAllCuts.md`

## 결정
- **D1. 마지막에 한꺼번에.** 칼질마다 실시간으로 떨어지지 않는다. 마지막 칼이 닿는 순간(기존 절단 시각 그대로) 모든 노드의 면으로 구운 세트 하나로 시체 교체.
- **D2. 전부 정타일 때만.** 패턴 안에서 변칙타·놓친 노드가 하나라도 있으면 예전 경로(마지막 변주 면 → 패턴 면 → 기본 세트). 조합별 세트는 만들지 않는다 — 콤보 하나당 세트 하나.
- **D3. 소유자는 패턴이다.** `Pattern.comboAllCuts : List<KeySlashSet.DefinitionCut>`(정의 → canonical 면들). "이 콤보 전체가 몸을 어떻게 가르는가"는 콤보의 성질이고, 노드 변주(`definitionCuts`)는 그대로 둔다(부분 정타 폴백이 그것을 쓴다). 비면 예전 동작 — 기존 패턴 회귀 0.
- **D4. 유도 함수는 하나.** `TryDeriveImpactPlanes`를 "칼질 묶음(플레이어 클립 · 적 클립 · 간격)의 리스트 + 굽기 포즈" 버전으로 일반화하고, 기존 시그니처는 원소 하나짜리 호출로 남긴다(키 세트·콤보 마지막 노드 굽기 결과 불변).
- **D5. 재사용 규칙은 `BakeCuts`와 같다**(점수 ≤ 15면 기존 세트 재사용, 아니면 `{정의}_{패턴}_ComboAll`로 굽기). 세트는 정의의 `deathSliceSets`에 배선된다 — 런타임 매칭은 기존 `MatchDeathSet` 그대로.

## 단계
- [x] **Step 1: 데이터** — `Pattern.comboAllCuts`(+ `ComboAllPlanesFor(EnemyDefinition)` : 그 정의 면, 없으면 null · `EditorComboAllCuts`). 툴팁: "전부 정타일 때 마지막 칼에 이 면들로 한꺼번에 갈라진다. Pattern Studio › 4 절단이 채운다."
- [x] **Step 2: 유도 일반화** — `MeshSliceBakerWindow.TryDeriveImpactPlanes(playerRig, enemyPrefab, IList<CutStrike> strikes, ClipAlignment posePlayer?, ClipAlignment poseEnemy, …)`. `CutStrike { player, enemy, duelDistance }`. 칼질마다 자기 간격으로 적을 세우고(`enemyPos = forward × 간격`) 자기 적 클립 시각으로 포즈 → 골반 로컬 → 마지막 원소의 적 임팩트 포즈에서 꺼낸다(간격도 마지막 원소 것). 기존 시그니처는 원소 하나로 위임.
- [x] **Step 3: 굽기** — `KeySlashToolWindow`에 `BakeComboAllCuts(Pattern, KeySlashSet, playerRig, targets)`: 노드 i마다 `CutStrike(variant.clip, keySet.HitClipOf(variant), DuelGapAt(nodeEndRel[i]))` — 클립 없는 노드는 건너뛰고 로그. 정의마다 유도 → 재사용/굽기(D5) → `pattern.comboAllCuts`에 기록(전부 실패면 비운다 — 낡은 면 금지, BUG-3과 같은 규칙).
- [x] **Step 4: Studio** — `ComboCutPanel`에 두 번째 버튼 `전체 칼질 면 굽기`와 상태 줄(`전체 면 N장 · 정의 M개 · 세트 이름 · 조각 수`). 기존 `절단면 유도 · 굽기`(마지막 노드)는 그대로.
- [x] **Step 5: 런타임** — `Reservation.comboAllMatched`(배정 시 true, `HandleFirstMiss`에서 판정 대상 예약만 false). `ResolveDeathSet`: `template.HasCombo && r.comboAllMatched && r.lastNodeLanded && !r.SoloFinisherClip`이고 `template.ComboAllPlanesFor(def)`가 있으면 그 면으로 `MatchDeathSet` → 못 고르면 기존 경로로 내려간다.
- [x] **Step 6: 벤치** — `KeySlashTestBench.CutAt`: 콤보면 `ComboAllPlanesFor`를 먼저 보고(벤치는 전부 정타) 로그에 `전체 칼질 면 N장 / 마지막 노드 면`을 구분해 찍는다.
- [x] **Step 7: 데이터 굽기** — 절단면이 있는 콤보 4개(Combo_01·02·03·StrongAttk)를 Samurai_Male · Stage1Enemy 두 정의로 굽고, 벤치에서 조각 모습 확인. 나머지 콤보는 이번 대상 밖 — 결과에 목록만 남긴다.
- [x] **Step 8: 문서** — CLAUDE.md §1-1 콤보 항목과 §11-3에 한 줄씩(전부 정타 → 전체 면).

## 하지 않는 것
- 칼질마다 실시간 절단(D1 반려안).
- 부분 정타 조합별 세트(D2 반려안).
- 키 1~9 단타 변주의 면 굽기 — 별개 작업(지금 키 세트 변주에 면이 0개).

## 확인 기준
- 전부 정타 콤보: 로그의 세트가 `…_ComboAll`이고 점수 ≈ 0, 화면에 노드 수만큼의 절단선이 보인다.
- 변칙타 섞인 콤보(F4): 예전 세트(`…_ComboLast` 등)가 고른다.
- `comboAllCuts`가 빈 패턴·비콤보 패턴: 결과가 지금과 같다.

## 구현 결과
- 굽기(Step 7): 4개 콤보 × 2정의 전부 새로 구웠다(재사용 0).

| 콤보 | Samurai_Male | Stage1Enemy |
|---|---|---|
| Combo_01 (2,5,4,6,3) | 면 6장 · 조각 35 | 면 6장 · 조각 12 |
| Combo_02 (1,9,4,4) | 면 6장 · 조각 41 | 면 6장 · 조각 19 |
| Combo_03 (8,9,5,7) | 면 2장(2장은 몸을 빗나가 버림) · 조각 24 | 면 4장 · 조각 6 |
| StrongAttk (2,9,1,2) | 면 4장 · 조각 36 | 면 4장 · 조각 17 |

- 매칭 검증: 전체 면 질의 → `_ComboAll`(점수 0), 마지막 노드 한 장 질의 → 예전 세트 그대로(장수 차 벌점이 `_ComboAll`을 막는다).
- 벤치: Combo_01 전부 정타 → `Stage1Enemy_…_ComboAll (전체 칼질 면 6장, 점수 0.0)`, 화면에서 여러 조각으로 갈라짐 확인.
- ⚠ Samurai_Male은 조각이 35~41개다(갑옷 등 떨어진 메쉬 섬이 많다) — 파편이 과하면 면을 줄이거나 노드별로 면을 고르는 옵션이 필요하다.
- 대상 밖(유도는 되지만 아직 안 구움, QA 확인): Combo_Attack_Combo_02_01_Anim (8,5,1) · Combo_HardAttk (4,2) · Combo_LightAttk (6,4,3,8) · Combo_MediumAttk (5,5,7) · Combo_Swipe_DoubleTime (6,6). 마지막 노드 면(`_ComboLast`)도 없다.
- QA BUG-1 수정: 전체 면으로 고른 세트의 점수가 `EnemyDirector.ComboAllMaxScore`(15, 굽기 재사용 기준과 같다)를 넘으면 버리고 예전 경로로 내려간다. 굽기는 세트가 생기거나 재사용될 때만 면을 남긴다. 벤치도 같은 규칙.
