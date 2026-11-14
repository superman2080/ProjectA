# Plan — 이펙트 라이브러리 · 팔레트 배치 (EffectLibrary)

근거: `Research_EffectLibrary.md`

## 목표
1. 이펙트(프리팹 · 소리 · 크기 · 배속 · **풀 크기** · 기본 앵커)를 **라이브러리 한 곳**에서 관리한다.
2. 5 이펙트에서 **팔레트로 고르고 타임라인을 클릭해 놓는다** — 채보 툴 Loop 모드와 같은 손놀림(고르기 → 클릭 → 드래그).
3. 풀 크기를 프리팹 단위로 한 번만 적고, 씬의 프리웜 목록을 손으로 유지하지 않는다.

## 결정

**D1. 라이브러리 = SO 하나, 원소 본체는 `PatternEffectCue` 그대로.**
`EffectLibrary`(`Assets/04. Datas/Effects/EffectLibrary.asset`) — `List<EffectLibraryEntry>`.
`EffectLibraryEntry { string id(GUID, 불변); PatternEffectCue cue; }` — 이름은 `cue.label`.
필드를 따로 복제하지 않으므로 큐에 필드가 늘어도 라이브러리가 자동으로 따라간다. 상세 UI도 기존 `DrawSelectedCue` 몸통을 재사용한다.
- `EffectLibraryEntry`: 라이브러리의 이펙트 하나(박 클립 라이브러리의 `BeatClipEntry`와 같은 자리).

**D2. 큐는 값을 복사하되 원소와 연결된 채 남는다**(§6-2 관용구). `PatternEffectCue`에 `libraryEntryId`(string, 비면 연결 없음) 추가.
라이브러리가 소유해 **연결된 큐에 덮어쓰는 필드**(= "무엇을"): `prefab` · `sfx` · `sfxVolume` · `sfxPitch` · `scale` · `speed` · `poolSize`.
큐가 소유하는 필드(배치 때 원소 값으로 **한 번 채우고** 이후 패턴마다 다듬는다): `anchor` · `follow` · `bladeT` · `alignToBlade` · `positionOffset` · `rotationOffset` · `condition` · `timing` · `nodeIndex` · `timeOffset`.
연결된 큐의 상세 화면에서 라이브러리 소유 필드는 **회색 읽기 전용** + `연결 끊기` 버튼(끊으면 예전처럼 자유 편집).
(확정: 앵커·위치 보정은 기본값만 — 큐에서 수정 가능.)

**D3. 동기화는 툴이 직접 한다 — 이벤트 배관 없음.** 라이브러리 화면에서 원소를 고치면 `패턴에 반영 (N개 큐)` 버튼이 활성되고, 누르면(또는 라이브러리 저장 시) Templates 전체 패턴의 연결 큐를 덮어쓴다(Undo 그룹 하나, 콘솔 로그). 인스펙터에서 SO를 직접 고친 경우를 위해 버튼은 항상 누를 수 있다.
`BeatClipSync`의 `EditorChanged` 정적 이벤트·어긋남 매 컴파일 재계산은 **가져오지 않는다** — 고치는 곳이 이 툴 하나라 필요가 없다. 어긋남은 라이브러리 화면의 원소 행에 `⚠ 어긋남 N`으로만 보인다.

**D4. 풀 크기 · 프리웜은 라이브러리가 든다.** `PatternEffectDirector`에 `library` 필드 추가 → `Prewarm`이 라이브러리 원소 전부를 `Prewarm(ResolvePrefab(prefab), poolSize)`. 기존 `prewarmPatterns`는 **남긴다**(연결 안 된 큐용, 회귀 0) — 둘 다 돌면 `CanvasEffectPool`이 큰 쪽을 유지하므로 겹쳐도 안전.
발사의 `Rent(prefab, cue.PoolSize)`는 그대로(연결 큐는 D2 동기화로 같은 값).
라이브러리 화면에 원소마다 **이 프리팹을 쓰는 패턴 수 · 큐 수**를 보여 준다(풀 크기 판단 근거).

**D5. 화면 = 5 이펙트 안의 탭 두 개(`배치 | 라이브러리`).** 새 Studio 페이지를 안 만든다(채보 툴이 Linear/Loop를 한 창에 담는 것과 같은 근거 — 선택한 패턴·프리뷰를 공유). 코드는 partial 파일 `PatternEffectWindow.Library.cs`로 분리. 라이브러리 에셋은 첫 열 때 없으면 만들고 경로는 고정.

**D6. 배치 = 팔레트 + 타임라인 클릭**(채보 툴 Loop와 같은 손놀림).
- 타임라인 위에 **팔레트 줄**: 원소마다 미니 토글 버튼(폭 넘치면 줄바꿈, `DrawLoopPalette`와 같은 모양) + `없음`.
- 원소를 고른 상태로 타임라인 **빈 곳 클릭 = 큐 추가**:
  - 가장 가까운 기준 눈금(start · n0… · last · impact · **노드 칼 닿음 n0′…**)이 `timing`(+`nodeIndex`)이 되고, 차이가 `timeOffset`(0.01초 반올림). 눈금 6px 안이면 오프셋 0으로 붙는다. `Alt` 누르면 붙지 않음.
  - 노드 칼 닿음 눈금에 붙으면 `NodeImpact` + 그 노드 번호.
  - 조건: 원소의 `condition`. 그 시각에 성립 못 하는 조합이면(`IsTimingValid`/`IsConditionValidForTiming` 실패) `Always`로 내린다.
  - 추가 직후 그 큐가 선택되고 스크럽 헤드가 그 시각으로 간다.
- 팔레트 `없음`이면 클릭은 예전처럼 스크럽.
- 사건 큐(`NodeHit`·`MashHit`)는 시각이 없어 클릭으로 못 놓는다 → 팔레트 줄 끝 `+ 합마다` / `+ 연타 타격마다` 버튼(선택 원소로 추가). 연타 패턴이 아니면 `연타 타격마다`는 비활성.

**D7. 타임라인에서 큐를 잡고 옮긴다.**
- 막대 클릭 = 그 큐 선택(`cueList.index`), 드래그 = 같은 기준 안에서 `timeOffset` 변경(D6의 붙이기 규칙 그대로, `Shift` 드래그면 가장 가까운 기준으로 갈아탐).
- 선택 큐 `Delete` 키 = 삭제, 우클릭 메뉴 = `삭제 / 복제 / 라이브러리 원소로 저장`.
- 막대가 겹치는 레인 배치는 지금처럼 `i % 4`. 막대 히트 판정은 그린 사각형 그대로.

**D8. 기존 데이터 이관 = `기존 큐에서 라이브러리 채우기`** (라이브러리 탭 버튼). Templates 전체 큐를 (prefab, sfx) 쌍으로 묶어 원소를 만들고(값은 가장 많이 쓰인 큐의 것, 풀 크기는 그 묶음의 최댓값), **값이 같은 큐만** 연결한다(다른 큐는 손대지 않고 개수만 보고). 이미 원소가 있는 쌍은 새로 안 만든다. 실측상 프리팹 4종 + 소리 전용 몇 종이 나올 것.

## 범위 밖
- 런타임 발사·조건·시각 계산 — 한 줄도 안 바뀐다(D4의 프리웜만).
- 프리뷰 소리, 히트스톱 동결, `prefabSwaps`.
- 씬의 `prewarmPatterns` 정리(D4가 대신하지만 비우는 것은 사용자 판단).

## 단계
- [x] Step 1: `PatternEffectCue.libraryEntryId` 추가 + 툴 전용 setter(`EditorLink`/`EditorApplyLibraryValues(source)`/`EditorPlace(timing, nodeIndex, offset, condition)`). `EffectLibrary` SO + `EffectLibraryEntry`(`Pattern/` 런타임 어셈블리, `CreateAssetMenu`). 유닛테스트: `EditorApplyLibraryValues`가 "무엇을" 필드만 바꾸고 "언제/어디에"는 안 바꾼다.
- [x] Step 2: `PatternEffectDirector.library` 필드 + `Prewarm`이 라이브러리 원소를 돈다(D4). BattleScene · Tutorial에 배선.
- [x] Step 3: `PatternEffectWindow.Library.cs` — 탭 토글, 라이브러리 에셋 로드/생성, 원소 `ReorderableList`(추가 시 scale/speed 1, 새 GUID), 상세(기존 `DrawSelectedCue` 몸통을 `DrawWhatFields`(무엇을) · `DrawWhereFields`(어디에)로 뽑아 공유), 사용 수 · 어긋남 표시, `패턴에 반영`(D3), `기존 큐에서 라이브러리 채우기`(D8). 원소 선택 시 프리뷰에 그 이펙트를 현재 패턴 임팩트에 띄워 본다.
- [x] Step 4: 배치 탭 팔레트 줄 + 타임라인 클릭 배치(D6) — 노드 칼 닿음 눈금 추가, 붙이기 규칙, 조건 강등, 사건 큐 버튼.
- [x] Step 5: 타임라인 막대 선택 · 드래그 이동 · `Delete` · 우클릭 메뉴(D7).
- [x] Step 6: 연결 큐 상세의 라이브러리 소유 필드 잠금 + `연결 끊기`, 큐 목록 행에 연결 표시(🔗 대신 `[L]`).
- [x] Step 7: `docs/!Guides/Guide_PatternEffectTool.md` 갱신(라이브러리 · 팔레트 배치) + CLAUDE.md §7-4 저작 항목에 한 줄.

## QA 반영 (QA_EffectLibrary.md)
- [x] BUG-2: 상세 필드에 키보드 포커스가 있으면 `Delete`가 큐를 지우지 않는다(`GUIUtility.keyboardControl` 가드). 타임라인에서 막대를 고른 뒤에만 지운다.
- [x] BUG-3: 이관에서 기존 원소도 풀 크기를 묶음 최댓값까지 **올리기만** 한다.
- [x] BUG-4: 막대를 잡은 지점을 유지한 채 끈다.
- [x] BUG-5: Shift 갈아타기 — 모든 노드(−1) NodeImpact 큐는 n′ 사이를 오가도 −1 유지, 조건은 끌기 시작 조건에서 다시 맞춘다.
- [x] BUG-6: 큐 목록 `+`가 앞 큐의 라이브러리 연결을 물려받지 않고, scale/speed 1 덮기는 첫 큐에만.
- [x] BUG-7: `EffectLibrary.OnValidate`가 겹친 id를 뒤쪽 원소에 새로 준다.
- [x] O-1: **`label`은 큐가 소유한다**(D2 변경) — 반영·어긋남·이관 묶음 판정에서 뺐다. 놓을 때 원소 이름이 기본값으로 들어간다(`Blood_Node1~5`처럼 같은 이펙트를 자리마다 다르게 부를 수 있다).
- [ ] BUG-1: BattleScene `library` 배선이 열린 씬 저장에 덮여 null — **에디터에서 인스펙터로 다시 할당 후 씬 저장**(YAML 수정은 열린 씬이 다시 덮는다).
- 그대로 둔 차이: 원소 행 사용 수는 **연결된 큐만** 센다(이관 후엔 이것이 풀 판단 근거) · 라이브러리 탭 프리뷰는 원소의 기본 timing(대개 Impact)에 띄운다 · 툴바 `저장`은 저장만, 반영은 라이브러리 탭 `저장 · 패턴에 반영`.
