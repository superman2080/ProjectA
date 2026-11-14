# Research — 이펙트 라이브러리 · 팔레트 배치 (EffectLibrary)

요청: "이펙트 툴 배치하기가 힘들다. 이펙트 툴에서 이펙트를 미리 관리하고(풀 크기 포함), 이펙트를 골라 빠르게 패턴에 배치하게. 채보 툴과 비슷하게."

## 1. 현재 구조

### 데이터 — `PatternEffectCue` (`Pattern/Core/PatternEffectCue.cs`, `Pattern.effectCues` 리스트)
큐 하나가 **전부** 든다. 성질이 두 묶음으로 갈린다:

| 묶음 | 필드 | 성질 |
|---|---|---|
| 무엇을 | `label` · `prefab` · `sfx` · `sfxVolume` · `sfxPitch` · `scale` · `speed` · `poolSize` | 이펙트 자체의 성질 — 패턴이 바뀌어도 같다 |
| 어디에 | `anchor` · `follow` · `bladeT` · `alignToBlade` · `positionOffset` · `rotationOffset` | 대개 이펙트의 성질(피 = 상대, 잔광 = 칼날)이지만 패턴마다 다듬는다 |
| 언제 | `condition` · `timing` · `nodeIndex` · `timeOffset` | 순전히 이 패턴 안의 배치 |

### 실측 (Templates 28개 패턴에 큐가 있음)
- 프리팹은 사실상 **4종**이다: `7ba7…` 58회 · `50f1…` 5회 · `057a…` 5회 · `8a02…` 1회. 프리팹 없는(소리 전용) 큐 42개.
- 즉 같은 이펙트를 58번 손으로 다시 만들었다 — 큐를 추가할 때마다 프리팹·스케일·배속·풀·소리·앵커를 다시 채운다(요청의 "배치가 힘들다"의 실체).

### 저작 — `Effect/Editor/PatternEffectWindow.cs` (Pattern Studio › 5 이펙트, 1617줄)
- 레이아웃: 프리뷰(300px) → 프리뷰 설정 → 타임라인(96px) → [패턴 목록 | 큐 `ReorderableList` + 선택 큐 상세].
- 큐 추가 = 리스트 `+` → 빈 큐(`AddCue`가 scale/speed만 1로) → 상세에서 필드 전부 손으로.
- 타임라인(`DrawTimeline`)은 **보기 전용 + 스크럽**이다. 기준 눈금(start · n0… · last · impact)과 큐 막대는 그리지만, 클릭은 `t`만 옮긴다(`HandleTimelineInput`). 막대를 잡거나 옮길 수 없다.
- 시각 계산은 런타임과 같은 `PatternEffectCue.ResolveTime`, 노드 칼 닿음은 `NodeImpactTimes`(키 베기 재생 함수 근사).
- 상세 그리기(`DrawSelectedCue`)는 `SerializedProperty element` 하나를 받아 그린다 — 라이브러리 원소에도 그대로 쓸 수 있는 형태다.

### 런타임 풀 — `PatternEffectDirector`
- `CanvasEffectPool.Rent(prefab, cue.PoolSize)` — 보관 상한은 **프리팹 단위**(더 큰 값 유지). 풀 크기는 원래 프리팹의 성질인데 큐마다 적는다.
- 프리웜은 씬의 `prewarmPatterns[]`(BattleScene · Tutorial에 손으로 나열)를 돌며 큐마다 `Prewarm(prefab, poolSize)`. **패턴을 새로 만들면 이 목록에 넣는 것을 잊기 쉽다** — 빠지면 곡 도중 `Instantiate`(히치 = 판정 손실, §5).
- `prefabSwaps`(씬 단위 프리팹 교체)는 `ResolvePrefab`을 발사·프리웜이 같이 거친다 — 건드리지 않는다.

## 2. 참고할 기존 관용구

### 채보 툴 Loop 모드 (`ChartGen/Editor/PatternChartWindow.Loop.cs`)
- `DrawLoopPalette`: 풀(`patternPool`)을 **미니 버튼 토글 줄**로 나열(폭 넘치면 줄바꿈) → 하나 고르면 `loopTemplate`.
- 격자 클릭 = 그 자리에 놓기, 드래그 = 옮기기, 선택 엔트리 삭제. 진실의 원천은 스텝(격자 위에 앉는 것이 보장).
- 요청의 "채보 툴이랑 비슷하게" = **팔레트에서 고르고 → 타임라인을 클릭해 놓고 → 드래그로 옮긴다**.

### 박 클립 라이브러리 (`BeatClipLibrary` · `BeatClipSync`, §6-2)
- SO 하나에 원소 리스트, 원소마다 절대 안 바뀌는 GUID `id`.
- 패턴 슬롯은 **값을 복사하되 `libraryEntryId`로 연결된 채** 남고, 라이브러리를 고치면 연결된 슬롯이 따라 바뀐다.
- `패턴에서 마크 채우기`로 기존 데이터에서 라이브러리를 거꾸로 채운다.
- 런타임은 라이브러리를 모른다(값이 이미 복사돼 있다).

## 3. 제약
- `PatternEffectCue`는 `Pattern/Core`(asmdef) — 필드 추가 시 직렬화 호환만 지키면 된다(새 필드는 기본값으로 읽힘). **enum 서수는 건드리지 않는다.**
- `ReorderableList` 기본 추가는 필드 이니셜라이저가 안 돈다(`AddCue` 주석) — 라이브러리 원소 추가도 같은 함정.
- 패널은 `HideFlags.DontSave`, 리컴파일 뒤 비직렬화 필드가 비워진다(§17) — 라이브러리 참조는 `EditorPrefs`/재탐색으로 복구.
- 툴 프리뷰는 소리를 안 낸다(§7-4) — 바꾸지 않는다.
