# Research — 콤보 전체 칼질 절단 (ComboAllCuts)

## 요구
콤보 패턴을 **전부 정타**로 치면, 마지막 칼이 닿는 순간 **모든 노드의 칼질 면**으로 몸이 한꺼번에 갈라진다.
하나라도 정타가 아니면 지금처럼 마지막 노드 면 한 장(또는 그 변주의 면)으로 갈라진다.
(칼질마다 실시간으로 조각이 떨어지는 방식은 채택하지 않았다.)

## 지금 동작

### 런타임 — 마지막 변주의 면만 본다
- `EnemyDirector.HandleKeySlash` — 적중마다 `head.lastVariant = keySlashSet.Resolve(info)`. 덮어쓰므로 **남는 것은 마지막 적중 하나**다.
- `EnemyDirector.ResolveDeathSet(Reservation r)` — `r.lastVariant.PlanesFor(definition)`가 있으면 그것, 없으면 패턴 `BladePlane`, 둘 다 못 고르면 `definition.DeathSliceSet`.
- `MatchDeathSet(definition, SlicePlane[])` — `SliceMatch.ScoreSet`(면별 최근접 평균 + 장수 차 × 벌점)으로 정의의 `DeathSliceSets` 중 최저 점수.
- 정타 여부: `chainAllMatched`는 **사슬 단위**(특별 처치용)라 패턴 하나의 정타 여부로 못 쓴다. 다만 같은 신호 `HandleFirstMiss`(`PatternHandler.OnJudgeTargetFirstMiss` — 변칙타 `MarkIncorrect`·놓친 노드·만료)가 **판정 대상 예약**을 알려 주므로 예약별 플래그를 하나 두면 된다.

### 굽기 — 한 클립 안의 여러 칼질은 이미 지원
- `MeshSliceBakerWindow.TryDeriveImpactPlanes(playerRig, enemyPrefab, playerClip, enemyClip, duelDistance, …)`
  1. `CutTimes(playerClip)` = 추가 임팩트들 + 판정 임팩트.
  2. 각 시각마다 플레이어 칼(장축 × 진행 방향)로 면을 만들고, 적은 대응 시각(`EnemyTimeFor`)의 포즈로 세워 **골반 로컬**로 옮겨 둔다.
  3. 적을 굽기 포즈(적 클립 임팩트)로 세우고 골반에서 다시 꺼내 메쉬 로컬 / canonical(적 루트 로컬) 면을 만든다. 몸을 빗나가는 면은 버린다.
- `KeySlashToolWindow.BakeCuts(variant, enemy, playerRig, targets, duelDistance, suffix)` — 정의마다 위를 부르고, `ReuseThreshold`(15) 이내 기존 세트가 있으면 재사용, 없으면 `BakeForPlanes`로 굽고 정의에 배선. 결과 면을 **변주**의 `bladePlanes`/`definitionCuts`에 쓴다.
- `ComboCutPanel`(Pattern Studio › 4 절단)은 **마지막 노드 변주** 하나만 `BakeCuts`에 넘긴다(docs/PatternStudio D2).

→ 필요한 것은 "한 클립 안 여러 칼질"을 **"여러 노드(각자 플레이어 클립·적 클립·간격)의 칼질"**로 넓히는 것뿐이다. 골반 로컬 이송 → 마지막 포즈에서 꺼내기라는 핵심은 그대로 쓴다.

### 노드마다 다른 것
| 항목 | 출처 |
|---|---|
| 플레이어 클립·임팩트들 | `pattern.ComboVariantAt(i).clip` (`CutTimes`) |
| 적 포즈 클립 | `keySet.HitClipOf(variant)` (비면 세트 기본 Block_Break) — 런타임 적 맞는 동작과 같다 |
| 결투 간격 | `pattern.DuelGapAt(nodeEndRel[i], 기본, nodeEndRel)` (툴: `ToolNodeEndRel()`) — 그 노드 끝 순간의 간격 |
| 굽기 포즈 | 마지막 노드 적 클립의 임팩트(기존과 같다) |

## 제약 · 위험
- **조각 수**: 면 N장이면 조각이 크게 는다(5노드 + 추가 임팩트 → 10장 이상 가능). 빗나가는 면은 이미 버리지만, 작은 파편이 많아질 수 있다. 굽기 결과(조각 수)를 툴에 찍어 눈으로 판단한다.
- **골반 이송의 근사**: 앞선 노드에서 적은 다른 포즈(맞는 동작)였다. 골반 기준으로 옮기므로 몸통은 맞지만 팔다리 위치는 근사다 — 기존 추가 임팩트와 같은 근사다.
- **매칭 오선택**: 콤보 전체 세트(면 N장)가 다른 처치에 뽑힐 수 있는가 → `ScoreSet`의 장수 차 벌점이 막는다(한 장짜리 질의에 N장 세트는 (N−1)×벌점). 반대로 전체 정타 질의(N장)는 같은 면으로 구운 세트가 0점이라 확실히 그것이 뽑힌다.
- **같은 리그 정의마다** 따로 유도해야 한다(QA BUG-1 — 정의별 면). 저장 구조도 `DefinitionCut`(정의 → 면들)을 재사용한다.
- 벤치(`KeySlashTestBench`)는 모든 입력이 정타라 늘 전체 면 경로를 탄다 — 확인 도구로 그대로 쓰면 된다.
