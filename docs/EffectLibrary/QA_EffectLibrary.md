# QA_EffectLibrary

검증 대상: `docs/EffectLibrary/Plan_EffectLibrary.md` (근거 `Research_EffectLibrary.md`)
검증일: 2026-11-14 · 검증자: game-qa-tester

## 검증 환경과 한계
- **Unity MCP 연결 실패**(ECONNREFUSED) — 에디터 구동·플레이·`run_tests`를 하지 못했다. 이 리포트의 결과는 전부 **코드 리딩 + 에셋/씬 YAML + `Editor.log` 정적 분석**이다.
- 컴파일: `Editor.log` 마지막 컴파일(16:0x)은 `error CS` 없이 `Reloading assemblies`까지 갔다. 그 앞의 오류 두 묶음(partial 분리 중간 상태 `Tab`/`cueBars` 미정의, `IReadOnlyList.Exists`)은 이후 컴파일에서 사라졌다.
- 유닛테스트 `PatternEffectCueTests.LibraryValuesOverwriteOnlyWhatFields`: **미실행**(에디터가 열려 있어 CLI 테스트 러너 불가, MCP 불가). 테스트 본문은 정적으로 맞다(무엇을 = scale·poolSize 덮어씀, anchor·positionOffset·timing·timeOffset·nodeIndex·condition 유지, 두 번째 호출 false).
- 런타임 경로는 프리웜만 바뀌어 판정 윈도우·씬별 직렬화 값과 무관하다. 플레이 테스트를 했다면 대상 씬은 `BattleScene`(0.05/0.10)·`Tutorial`(0.10/0.25)이지만 **하지 못했다**.
- 리컴파일 여부: 검증 중 에디터를 조작하지 않았다. 다만 검증 도중(16:13~16:14) 누군가 에디터에서 프로젝트를 저장해 `BattleScene.unity`·`EffectLibrary.asset`이 다시 쓰였다(BUG-1).

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 `libraryEntryId` + `EditorLink`/`EditorApplyLibraryValues`/`EditorPlace` · `EffectLibrary` SO · 유닛테스트 | 완료 | `Pattern/Core/PatternEffectCue.cs:190-237` · `Pattern/EffectLibrary.cs:11-71` · `Pattern/Tests/PatternEffectCueTests.cs:236-262` |
| 1 (부속) 스크립트 meta 수동 작성 | 완료 | `EffectLibrary.cs.meta`(guid a5f0f939…) ↔ `EffectLibrary.asset` `m_Script` guid 일치, 임포트 로그 정상 |
| 2 `PatternEffectDirector.library` + Prewarm | 완료 | `Effect/PatternEffectDirector.cs:48-49, 610-637` |
| 2 BattleScene·Tutorial 배선 | **불일치** | `Tutorial.unity:2545` 배선 있음 / **`BattleScene.unity:1393` = `library: {fileID: 0}`** (BUG-1) |
| 3 라이브러리 탭·원소 리스트·상세·사용 수·어긋남·반영·이관 | 완료(일부 불일치) | `PatternEffectWindow.Library.cs:38-74, 574-740, 748-887` |
| 3 "사용 수 = 이 프리팹을 쓰는 패턴·큐 수"(D4) | **불일치** | `Library.cs:534-565` — **연결된 큐만** 센다. 같은 프리팹을 쓰는 미연결 큐는 0으로 보인다 |
| 3 "원소 선택 시 현재 패턴 **임팩트**에 띄움" | **불일치(경미)** | `PatternEffectWindow.cs:1486-1491` — 원소 자신의 `timing`(숨은 필드)으로 띄운다. 새 원소는 Impact지만 `라이브러리 원소로 저장`/이관으로 만든 원소는 원본 큐의 timing(FirstNode·NodeImpact 등)을 그대로 든다 |
| 3 D3 "라이브러리 저장 시 반영" | **불일치(경미)** | 반영은 라이브러리 탭 `저장 · 패턴에 반영` 버튼(`Library.cs:601-606`)만 한다. 툴바 `저장`(`PatternEffectWindow.cs:463-470`)은 라이브러리를 저장만 하고 반영하지 않는다 |
| 4 팔레트 + 타임라인 클릭 배치 + n′ 눈금 + 붙이기 + 강등 + 사건 큐 버튼 | 완료 | `Library.cs:105-167, 192-251, 378-403` · `PatternEffectWindow.cs:812-815` |
| 5 막대 선택·드래그·Delete·우클릭 메뉴 | 완료(버그 있음) | `Library.cs:253-471` (BUG-2, BUG-4, BUG-5) |
| 6 연결 큐 잠금 + `연결 끊기` + `[L]` | 완료 | `Library.cs:487-530` · `PatternEffectWindow.cs:234-235, 545-548` |
| 7 가이드·CLAUDE.md | 완료 | `docs/!Guides/Guide_PatternEffectTool.md:24-45` · `CLAUDE.md:403` |
| 범위 밖 변경 | 없음 | 런타임 diff는 `PatternEffectDirector`의 필드 1개 + `Prewarm`/`PrewarmCue` 분리뿐 |

## 테스트 케이스
결과 표기: 에디터에서 실행하지 못했으므로 전부 **미실행**이고, 괄호 안은 정적 분석 판정이다.

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | Pattern Studio › 5 이펙트, 라이브러리 원소 1개 이상, 패턴 선택 | 팔레트에서 원소 선택 → 타임라인 `impact` 눈금 3px 옆 클릭 | 큐 1개 추가, timing=Impact, offset=0, `[L]` 표시, 그 큐 선택, t=0 (D6) | 미실행(정적: 일치) |
| TC-02 | 경계 | TC-01 | 눈금에서 정확히 7px 떨어진 곳 클릭 / 같은 자리 Alt+클릭 | 7px: 0.01초 반올림 오프셋 / Alt: 6px 안이어도 오프셋 유지 (D6) | 미실행(정적: 일치) |
| TC-03 | 정상 | 일반 공격 패턴(노드 3, 키 세트 배선) | `n1` 눈금 근처 클릭 / `n1′` 근처 클릭 / `n0` / 마지막 노드 | Node(nodeIndex 1) / NodeImpact(nodeIndex 1) / FirstNode / LastNode — 막대가 클릭한 눈금 위에 선다 (D6, `ResolveTime`) | 미실행(정적: 일치 — `PlacementTicks` 시각이 `ResolveTime`·`NodeImpactTimes`와 같은 식) |
| TC-04 | 경계 | 원소 condition = Success | `start` 근처 클릭 / `n1′` 근처 클릭 / `impact` 클릭 | Always로 강등 / Always / Success 유지 (`IsTimingValid`·`IsConditionValidForTiming`) | 미실행(정적: 일치) |
| TC-05 | 경계 | 원소 condition = Matched | `impact` 클릭 / `n0′` 클릭 | Always / Matched 유지 | 미실행(정적: 일치) |
| TC-06 | 경계 | `Attacker.Enemy` 패턴, 원소 condition = Parry | `impact` 클릭 | Always로 강등(드롭다운이 Parry를 감추는 규칙과 일치) | 미실행(정적: 일치) |
| TC-07 | 정상 | 연타 패턴 / 일반 패턴 | 팔레트 `+ 연타 타격마다` 상태 확인 · 클릭 | 연타에서만 활성, MashHit/Always/nodeIndex −1 큐 추가, 타임라인 막대 없음 | 미실행(정적: 일치) |
| TC-08 | 정상 | Impact 큐 존재 | 막대 시작점을 잡고 좌우로 드래그 | timeOffset만 바뀜, 기준 눈금 6px 안이면 0 | 미실행(정적: 일치) |
| TC-09 | 실패 | 길이 1초 이상인 막대 | 막대 **끝부분**을 잡고 1px 드래그 | 막대가 1px만 움직인다 | 미실행(정적: **Fail 예상**, BUG-4) |
| TC-10 | 경계 | NodeImpact 큐 nodeIndex −1(모든 노드) | 노드 1 막대를 Shift 없이 드래그 | 모든 노드 막대가 같은 오프셋으로 이동, nodeIndex −1 유지 | 미실행(정적: 일치) |
| TC-11 | 실패 | TC-10 | 노드 1 막대를 Shift+드래그로 조금만 이동 | nodeIndex −1 유지(의견) | 미실행(정적: **Fail 예상** — nodeIndex가 1로 바뀜, BUG-5) |
| TC-12 | 회귀 | 연결 안 된 큐 선택, 상세의 `prefab` ObjectField 클릭(포커스) | Delete 키 | 프리팹 참조만 비워진다(Unity ObjectField 기본 동작) | 미실행(정적: **Fail 예상** — 큐 전체 삭제, BUG-2) |
| TC-13 | 정상 | 큐 선택, 텍스트 편집 중 아님 | Delete 키 / 막대 우클릭 → 삭제·복제·라이브러리 원소로 저장·연결 끊기 | 각각 동작, `저장 *` 표시, Ctrl+Z로 되돌려짐 | 미실행(정적: 일치) |
| TC-14 | 회귀 | TC-01·TC-13 직후 | 콘솔 확인 | `GUI Error: Getting control … / EndLayoutGroup` 없음 | 미실행(정적: 판단 불가 — 같은 이벤트 안에서 선택 큐가 바뀌어 상세 패널 필드 수가 달라진다. 수동 확인 필요) |
| TC-15 | 정상 | 연결 큐 여럿, 라이브러리 원소 scale 변경 | 라이브러리 탭 `저장 · 패턴에 반영` | 연결 큐의 무엇을 필드만 바뀜, 앵커·시각 유지, 콘솔 `반영 — 패턴 N개, 큐 M개`, Undo 1회로 전부 복구 (D3) | 미실행(정적: 일치) |
| TC-16 | 경계 | TC-15 전 | 원소 행·연결 큐 상세 확인 | 행 `⚠ N`, 상세 `⚠ 어긋남` | 미실행(정적: 일치) |
| TC-17 | 정상 | 라이브러리 비었음 | `기존 큐에서 라이브러리 채우기` | (prefab, sfx) 쌍마다 원소 1개, 풀 = 묶음 최댓값, 값이 같은 큐만 연결 (D8) | 미실행(정적: 일치. 단 현재 데이터 기준 쌍 **28개** — 아래 의견 O-1) |
| TC-18 | 실패 | 원소 (P, S) pool 2가 이미 있음, 미연결 큐 (P, S) pool 6, 나머지 값 같음 | 채우기 | 큐 pool 6이 유지되거나 원소가 6으로 오른다(대화창 문구: "풀 크기는 원소 값(묶음 최댓값)으로 올라갑니다") | 미실행(정적: **Fail 예상** — 큐 pool이 2로 내려간다, BUG-3) |
| TC-19 | 회귀 | TC-17 1회 실행 후 | 채우기 재실행 | 새 원소 0, 중복 id 0 | 미실행(정적: 일치) |
| TC-20 | 실패 | 연결 큐가 목록 마지막 | 큐 목록 `+` | 빈 새 큐(의견) — 최소한 어긋남 없는 큐 | 미실행(정적: **Fail 예상** — 연결된 사본 + scale/speed 1 → 즉시 어긋남, BUG-6) |
| TC-21 | 실패 | `EffectLibrary.asset` 인스펙터 | entries `+`(마지막 원소 복제) | 새 id | 미실행(정적: **Fail 예상** — 같은 id, BUG-7) |
| TC-22 | 회귀 | BattleScene, `library` 배선, `prefabSwaps`에 from→to | 플레이 시작 | `[PatternEffectPool]` 아래 `to` 프리팹이 원소 풀 크기만큼 생성 | 미실행(정적: 일치 — `PrewarmCue`가 `ResolvePrefab`을 거친다. 단 지금 BattleScene은 배선이 비어 있다, BUG-1) |
| TC-23 | 회귀 | `library` 비움, `prewarmPatterns`만 | 플레이 | 예전과 같은 프리웜 | 미실행(정적: 일치 — 같은 `PrewarmCue` 본문) |
| TC-24 | 회귀 | 연결 안 된 기존 큐가 있는 채보 | BattleScene 오토플레이 + F3(Miss)·F4(변칙타)로 실패 경로 | 이펙트 발사·조건 분기 예전과 동일 | 미실행(정적: 일치 — 발사·조건·시각 코드 diff 0줄) |
| TC-25 | 회귀 | 라이브러리 탭에서 원소 선택, 배치 탭에서 팔레트 원소 선택 | 스크립트 리컴파일 | 탭·선택 원소 유지, 리스트·팔레트 다시 그려짐, 예외 없음 (§10) | 미실행(정적: 일치 — `tab`·`selectedEntryId`는 `[SerializeField]`, `EnsureLibrary`가 `library==null \|\| entryList==null`이면 재생성) |
| TC-26 | 경계 | 라이브러리 탭, 원소 scale을 여러 번 수정 | 프리뷰 확인 | 이펙트 인스턴스 하나만 보임 | 미실행(정적: 판단 불가 — `previewEffects` 키가 큐 객체라 Apply가 원소 객체를 새로 만들면 낡은 인스턴스가 남는다. 수동 확인 필요) |

## 버그

### BUG-1: BattleScene의 `PatternEffectDirector.library` 배선이 비어 있다
- 심각도: Major(Plan Step 2 미충족 — 라이브러리 프리웜이 BattleScene에서 안 돈다. 연결 큐만 쓰는 패턴은 `prewarmPatterns`에 없으면 곡 도중 `Instantiate`, CLAUDE.md §5)
- 재현율: 1/1 (파일 상태로 확인)
- 환경: `Assets/01. Scenes/BattleScene.unity`, 에디터 열림
- 재현 스텝: 1. `Assets/01. Scenes/BattleScene.unity` 1393행을 연다. 2. `PatternEffectDirector`(m_Script guid 5a55623d…) 블록의 `library:` 값을 본다.
- 기대 결과: `library: {fileID: 11400000, guid: 48b2f7e8e9f6412bb79a6247009b285a, type: 2}` (Plan Step 2, D4)
- 실제 결과: `library: {fileID: 0}`. Tutorial은 정상(2545행).
- 증거: 파일 수정 시각 16:13:15. `Editor.log` 3541행 — 씬 텍스트를 손으로 고친 뒤 **에디터 어셈블리 컴파일 오류(3456~3495행)가 남은 상태에서** BattleScene이 다시 열렸고, 16:13 프로젝트 저장(`EditorBuildSettings`·`PC_Renderer`·`EffectLibrary.asset`과 함께 재임포트, 4780~4795행)이 메모리 값(null)을 그대로 썼다.
- 추정 원인(추측): 컴파일 실패로 도메인이 리로드되지 않아 씬을 다시 읽을 때 `library` 필드가 없는 옛 타입이었고, 이후 리로드에서 기본값 null이 된 채 저장됐다. **에디터에서 인스펙터로 다시 꽂고 씬을 저장**해야 한다(YAML 손편집은 에디터가 그 씬을 열고 있으면 다시 덮인다).

### BUG-2: 상세 패널의 ObjectField에 포커스가 있을 때 Delete가 큐 전체를 지운다
- 심각도: Major(의도치 않은 저작 데이터 삭제. Ctrl+Z로 복구는 된다)
- 재현율: 0/0 (미실행 — 정적 분석)
- 환경: Pattern Studio › 5 이펙트, 배치 탭, 연결 안 된 큐
- 재현 스텝: 1. 연결 안 된 큐를 목록에서 선택한다. 2. 상세의 `prefab`(또는 `sfx`) ObjectField를 한 번 클릭해 키보드 포커스를 준다. 3. Delete 키를 누른다.
- 기대 결과: 그 참조만 비워진다(Unity ObjectField 기본 동작). 큐 삭제는 타임라인·목록에 포커스가 있을 때만(Plan D7 "선택 큐 Delete 키 = 삭제"는 필드 편집을 덮는다는 뜻이 아니다 — **의견**).
- 실제 결과(예상): `HandleDeleteKey`가 `DrawSelectedCue`보다 먼저 KeyDown을 받아 `editingTextField`만 보고 큐를 지우고 이벤트를 소비한다.
- 증거: `PatternEffectWindow.cs:428`(HandleDeleteKey) → `:439`(DrawSelectedCue) 순서, `PatternEffectWindow.Library.cs:433-441`
- 추정 원인: 코드 순서로 확인. 키보드 포커스(`GUIUtility.keyboardControl`)를 보지 않는다.

### BUG-3: `기존 큐에서 라이브러리 채우기`가 기존 원소에 연결할 때 큐의 풀 크기를 낮출 수 있다
- 심각도: Major(조건부 — 풀이 작아지면 곡 도중 `Instantiate`, CLAUDE.md §5 "히치 = 판정 손실")
- 재현율: 0/0 (미실행 — 정적 분석)
- 환경: 라이브러리 탭
- 재현 스텝: 1. 라이브러리에 원소 (프리팹 P, 소리 S) poolSize 2를 만든다(예: 큐 우클릭 → `라이브러리 원소로 저장` 후 원소 풀을 2로). 2. 다른 패턴에 P·S·같은 label/scale/speed/sfx 값, poolSize 6인 **미연결** 큐를 둔다. 3. `기존 큐에서 라이브러리 채우기` → 진행.
- 기대 결과: 대화창 문구대로 "연결된 큐의 풀 크기는 원소 값(묶음 최댓값)으로 올라간다" — 원소가 6이 되거나 큐가 6을 유지(Plan D8 "풀 크기는 그 묶음의 최댓값").
- 실제 결과(예상): 기존 원소가 있으면 묶음 최댓값 계산을 건너뛰고(`entry == null`일 때만 계산) `EditorApplyLibraryValues`가 큐 poolSize를 2로 덮는다.
- 증거: `PatternEffectWindow.Library.cs:832-868`, 대화창 문구 `:799-802`. 현재 라이브러리에 원소 1개(`a88221…`, VFX_BloodSplash + blade_hit_07, pool 5)가 이미 있다 — 같은 쌍의 미연결 큐 22개 중 연결 대상(label 빈 값)은 pool 0·4라 **지금 데이터로는 오르기만 한다**.
- 추정 원인: 코드로 확인.

### BUG-4: 막대를 가운데·끝에서 잡고 끌면 막대 시작점이 마우스로 순간이동한다
- 심각도: Minor
- 재현율: 0/0 (미실행 — 정적 분석)
- 환경: 배치 탭, 길이가 긴 막대(VFX_BloodSplash 등)
- 재현 스텝: 1. 막대의 오른쪽 끝을 클릭한 채 1px 오른쪽으로 끈다.
- 기대 결과: 막대가 1px만 움직인다(Plan D7 "드래그 = timeOffset 변경").
- 실제 결과(예상): 첫 MouseDrag에서 `newOffset = 마우스 시각 − 기준`이라 막대 시작이 마우스 자리로 뛰어 오프셋이 막대 길이만큼 바뀐다.
- 증거: `PatternEffectWindow.Library.cs:264, 371-374` — 잡은 지점과 막대 시작의 차(grab offset)를 저장하지 않는다.

### BUG-5: Shift 드래그(기준 갈아타기)가 NodeImpact의 "모든 노드"를 한 노드로 바꾸고, 조건 강등이 되돌려지지 않는다
- 심각도: Minor
- 재현율: 0/0 (미실행 — 정적 분석)
- 환경: 배치 탭, NodeImpact nodeIndex −1 큐(조건 Matched)
- 재현 스텝: 1. 그 큐의 노드 1 막대를 Shift+드래그로 2px 옮긴다. 2. nodeIndex를 본다. 3. 같은 막대를 Shift+드래그로 `impact` 근처로 갔다가 다시 `n1′`로 돌아온다. 4. 조건을 본다.
- 기대 결과(의견): 2px 이동은 같은 기준 안이므로 nodeIndex −1 유지. 갈아타기 도중 거친 기준 때문에 조건이 영구히 바뀌지 않는다.
- 실제 결과(예상): 2 → nodeIndex 1. 4 → 조건 Always(Matched 소실).
- 증거: `PatternEffectWindow.Library.cs:354-368` — `tick.node >= 0`이면 무조건 대입, 매 드래그 프레임 `FitCondition(cue.Condition…)`으로 덮어쓴다.

### BUG-6: 큐 목록 `+`가 연결된 큐를 복제하면서 scale·speed를 1로 덮어 즉시 어긋난다
- 심각도: Minor
- 재현율: 0/0 (미실행 — 정적 분석)
- 환경: 배치 탭, 목록 마지막 큐가 scale ≠ 1인 원소에 연결
- 재현 스텝: 1. 목록 `+`. 2. 새 큐 상세를 본다.
- 기대 결과(의견): 새 큐는 연결 없음(또는 연결이면 원소 값 그대로).
- 실제 결과(예상): `InsertArrayElementAtIndex`가 마지막 큐(`libraryEntryId` 포함)를 복사하고 `AddCue`가 scale/speed만 1로 덮어 `⚠ 어긋남`. 잠금이라 상세에서 못 고치고, 반영 전까지 런타임은 1을 쓴다.
- 증거: `PatternEffectWindow.cs:199-209`(기존 `AddCue`, 이번에 안 바뀜) + `libraryEntryId` 직렬화 필드 추가.

### BUG-7: 인스펙터에서 원소를 추가·복제하면 id가 겹친다
- 심각도: Minor(툴 밖 경로)
- 재현율: 0/0 (미실행 — 정적 분석)
- 재현 스텝: 1. `Assets/04. Datas/Effects/EffectLibrary.asset` 인스펙터에서 entries `+` 또는 원소 Duplicate. 2. 두 원소의 id 비교.
- 기대 결과: 서로 다른 id(D1 "id(GUID, 불변)").
- 실제 결과(예상): 같은 id. `OnValidate`는 **빈** id만 채운다. 이후 `Find`가 첫 원소만 찾아 두 번째 원소로 놓은 큐에 첫 원소 값이 반영되고, 팔레트에서 둘이 동시에 눌려 보인다.
- 증거: `Pattern/EffectLibrary.cs:66-69`, `EditorEnsureId` `:34-39`.

## 질문별 결론 (호출자 요청 1~6)
1. **boxedValue / Apply 흐름**: `AppendCue`·`AppendEntry`·`AddEntry` 모두 Update → Insert → `boxedValue`(생성자 값으로 전체 덮음, 복사된 id 제거) → Apply 순서이고, OnGUI 끝 Apply는 이미 반영돼 false라 이중 기록이 없다. GenericMenu 콜백은 각자 `serialized.Update()` → 변경 → `CommitStructure`(Apply + MarkDirty)라 OnGUI 밖에서도 성립한다. 중간 `serialized.Update()`가 같은 이벤트의 앞선 수정을 버릴 수 있지만 해당 이벤트(MouseDown·KeyDown·버튼)에서 앞선 수정이 없어 실해는 찾지 못했다. **남은 위험은 같은 이벤트 안 레이아웃 불일치(TC-14) — 수동 확인 필요.**
2. **클릭 배치**: 눈금 시각이 `ResolveTime`과 같은 식(Start / NodeTimes[0] = FirstNodeTime / NodeTimes[i] / LastNodeTime / 0 = Deadline + ImpactOffset)이고 n′는 `NodeImpactTimes`와 같은 함수다. `FitCondition`은 `IsConditionValidForTiming`·`IsTimingValid`·사건 큐 Always 규칙과 일치하고 Enemy+Parry 강등은 기존 드롭다운 규칙과 같다. 어긋남 없음.
3. **드래그**: 일반 드래그는 NodeImpact(−1 포함)에서 올바르다(기준 = 잡은 노드의 n′, 오프셋 공용). 문제는 BUG-4(잡은 지점), BUG-5(Shift).
4. **반영·이관**: 반영은 무엇을 8필드만 바꾼다(테스트·코드 일치). 이관은 새 원소일 때 풀 최댓값·값이 같은 큐만 연결·재실행 시 중복 없음 — 단 기존 원소 경로 BUG-3. 중복 id는 툴 안에서는 안 생기고 인스펙터 경로만(BUG-7).
5. **런타임 회귀**: 발사·조건·시각 코드 변경 0줄. `prewarmPatterns` 경로는 같은 `PrewarmCue` 본문, 라이브러리 프리웜도 `ResolvePrefab`(prefabSwaps)를 거친다. `CanvasEffectPool.Prewarm`이 `max`로 상한을 잡아 둘이 겹쳐도 안전. **BattleScene 배선만 비어 있다(BUG-1).**
6. **리컴파일**: `tab`·`selectedEntryId`는 직렬화되고, `library`·`librarySerialized`·`entryList`는 `EnsureLibrary`가 다시 만든다. 라이브러리 탭은 `serialized`가 null이어도 접근 경로가 전부 null 가드돼 있다(`SyncLibraryToPatterns`·`FillLibraryFromCues`·`SelectedCue`). 정적으로 문제 없음.

## 의견(근거 없는 기대 — 버그 아님)
- **O-1**: Plan D8은 "프리팹 4종 + 소리 전용 몇 종"을 예상했지만, 현재 Templates 큐를 (prefab, sfx)로 묶으면 **28쌍**이다. 또 `label`이 "무엇을"이라 같은 쌍 안에서도 `Blood_Node1~5`·`VFX_BloodSplash_0~3`처럼 이름만 다른 큐는 연결되지 않는다(VFX_BloodSplash + blade_hit_07 22개 중 연결 대상 3개). 채우기 결과가 "대부분 연결 안 함"으로 나올 것이다 — 이름을 연결 판정에서 뺄지 결정이 필요하다.
- **O-2**: `+ 합마다`가 합이 없는 패턴(연타·콤보·합 클립 없음)에서도 활성이다. 그 큐는 런타임에 안 뜬다.
- **O-3**: 오프셋 드래그(Shift 없음)는 조건을 다시 맞추지 않아 Success 큐를 LastNode 앞으로 끌면 빨간 막대가 된다(툴이 경고는 한다).
- **O-4**: 팔레트에 사용 불가 원소(프리팹·소리 둘 다 빔)도 뜨고, 놓으면 막대 없는 큐가 생긴다.

## 사용자 수동 테스트 요청 (에디터에서 직접)
1. **BUG-1 먼저**: BattleScene `PatternEffectDirector` 인스펙터에 `EffectLibrary` 할당 → 씬 저장 → YAML 1393행 확인.
2. TC-01~08, TC-10, TC-13: 콘솔을 띄워 놓고 놓기·막대 선택·Delete·우클릭 메뉴마다 `GUI Error`/`EndLayoutGroup` 로그가 나는지(TC-14).
3. TC-12(BUG-2), TC-09(BUG-4), TC-11(BUG-5), TC-20(BUG-6) 재현 확인.
4. 라이브러리 탭 원소 삭제(연결 큐 있는 원소) — `DisplayDialog`가 `DoLayoutList` 안에서 떠서 레이아웃 오류가 나는지.
5. TC-26: 라이브러리 탭에서 원소 scale을 여러 번 바꾼 뒤 프리뷰 이펙트가 하나뿐인지.
6. TC-22·TC-24: BattleScene 플레이 → Hierarchy `[PatternEffectPool]` 인스턴스 수가 원소 풀 크기와 같은지, F3/F4로 실패 경로 이펙트가 예전과 같은지(오토플레이만으로 통과시키지 않는다).
7. `PatternEffectCueTests` 전체를 Test Runner(EditMode)로 실행.
