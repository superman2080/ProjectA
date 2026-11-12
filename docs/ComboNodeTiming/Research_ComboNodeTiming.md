# Research — 콤보 노드의 박 수 · 패턴 ImpactOffset을 툴에서 저작 (ComboNodeTiming)

## 0. 요구
`Combo_Stab_5 (8, 5, 3)`(물러나기 1노트 + Stab_5 2노트, 칼집 넣는 순간 처치)를 저작하다 두 문제를 만났다. 둘 다 런타임 규칙대로의 동작이고, 고칠 손잡이가 Pattern Studio에 없다.

## 1. 실측 (런타임 함수 `KeySlashPlayback.Resolve`를 에디터에서 직접 호출)
| 노드 | 구간 (Impact) | BPM 120 결과 |
|---|---|---|
| 0 Jump_B | 0 → 1.256 (0.839) | 전부, ×3, 0.42초 |
| 1 Stab_5 | 0 → 0.733 (0.4) | 전부, ×1.75, 0.42초 |
| 2 Stab_5 | 0.733 → 4.5 (3.651) | **3.439부터** — 2.705초 건너뜀 |

- 노드 간격 1·2·4박, BPM 90에서도 마지막 노드는 항상 임팩트 0.1초 전부터 재생된다.
- 4노드로 Stab_5를 X(2.0/3.0/3.5)에서 나누면: 중간 노드는 간격 1박이든 2박이든 **0.5초 안에 ×2.5~5.5**로 압축되고, 마지막 노드는 여전히 임팩트 0.1초 전부터.

## 2. 원인
1. **마지막 노드의 리드 = `goodWindow + ImpactOffset`**(`KeySlashPlayback.Resolve` anchored 분기). 칼이 `Deadline + ImpactOffset`에 닿도록 시작점을 역산하므로, 정시 입력에서 임팩트 앞으로 보이는 실시간이 그만큼뿐이다. 이 패턴은 `impactOffset` 0 → 0.1초.
2. **중간 노드의 창 = `min(박 길이, 다음 노트까지)`**(`KeySlashPlayback.Window`). 변주의 `beats`가 0이면 1박. 노트 간격을 넓혀도 클립은 1박 안에 끝나고 나머지는 멈춰 선다.

## 3. 툴 현황 (`PatternActionEditorWindow` = `3 동작`)
- **`impactOffset`**: 쓰는 UI가 Studio 어디에도 없다(인스펙터뿐). `3 동작`은 읽기만 한다(`NodeRelTime` `:254`, `ComboInfo` `:698`). `Speed` 툴팁에만 "마지막 노드면 impactOffset을 (Impact − Start) ÷ Speed − goodWindow로 맞춰야 앞이 안 잘린다"는 안내가 있다(`:2498`).
- **콤보 노드 `beats`**: 저장 경로는 이미 있다 — 로드(`:1854`), 동기 비교(`IsSynced` `:2905`), Apply(`:3034`). **칸만 안 그린다** — `usesBeats = actor.isExchange || actor.slotPath == "enemyFeint"`(`:2466`). 박 칸 UI는 `DrawBeatsField`(`:2616`, 배속 1 아래로 내려가는 값은 클램프)가 있다.
- 미리보기: 콤보 노드 자리·배속은 `PlaceComboPair`가 런타임 함수로 다시 계산한다 — 두 값이 바뀌면 `PlaceEditedCombo`/다시 로드로 바로 따라온다.

## 4. `impactOffset`을 바꾸면 같이 움직이는 것
§6·§11·§7: 임팩트 앵커(`Deadline + ImpactOffset`)를 쓰는 전부 — 절단·사망 클립·카메라 큐·히트스톱·임팩트음·이펙트 큐 `Impact` 기준·노드 거리 커브 시계(키 시간 0 = 노드 입력 + 판정 창 + ImpactOffset). 패턴 단위 값이라 그 패턴을 쓰는 모든 채보 엔트리에 적용된다. 크게 잡으면 마지막 입력 → 처치가 그만큼 늦어지고, 채보에서 다음 패턴과의 간격이 그만큼 필요해진다(겹치면 다음 패턴 진행 중에 앞 패턴의 절단이 난다).
