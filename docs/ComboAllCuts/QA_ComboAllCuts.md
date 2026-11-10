# QA_ComboAllCuts

검증일: 2026-11-10 · 대상: `docs/ComboAllCuts/Plan_ComboAllCuts.md` · 에디터: Unity 6000.3.11f1 (unity-editor-mcp 연결됨)

## 검증 환경과 한계 (먼저 읽을 것)
- **BattleScene 실제 플레이는 하지 못했다.** 이유 둘:
  1. **콤보 패턴을 쓰는 채보가 하나도 없다.** `Assets/04. Datas/Song/` 전체에서 콤보 9개(`Templates/Combos/*.asset`)의 GUID를 검색했고 참조 0건이다. BattleScene의 `debugChart`(guid `bdf7ffea…`)에도 없다. 게임 경로로 콤보를 치려면 콤보 엔트리를 넣은 채보를 먼저 만들어야 한다(QA는 에셋을 만들지 않는다).
  2. 검증 시작 시 열린 씬이 `KeySlashTest`이고 **저장되지 않은 변경(dirty)**이 있었으며, 검증 도중 **다른 주체가 그 씬을 플레이 중**이었다(09:13:45 플레이 진입, 벤치 UI 버튼으로 Combo_01 실행 로그). 씬을 바꾸면 그 변경이 날아가므로 씬 전환·플레이 정지를 하지 않았다.
- 그래서 런타임 판단(`ResolveDeathSet`·`HandleFirstMiss`)은 **에디터 eval에서 실제 메서드를 리플렉션으로 호출**해 확인했다(숨김 임시 GameObject에 `EnemyDirector`·`EnemyView`를 비활성으로 붙여 `Reservation`을 손으로 채우고 호출 → 즉시 파기). 입력 파이프라인(F4 → `OnJudgeTargetFirstMiss` → 예약)은 **정적 분석**으로만 확인했다.
- **유닛테스트(EditMode) 미실행** — `run_tests`가 소켓 끊김으로 실패했고 그 뒤 에디터가 플레이 중이라 다시 돌리지 못했다.
- 리컴파일: 검증 중 리컴파일 없음. 직렬화 값·씬·에셋 변경 없음(임시 정의 사본은 `Object.Instantiate` 메모리 사본, 파기함).

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 데이터 | 완료 | `Pattern.cs:144-146`(`comboAllCuts`+툴팁), `:530-537`(`ComboAllPlanesFor`), `:540`(`EditorComboAllCuts`) |
| 2 유도 일반화 | 완료(경미한 불일치) | `MeshSliceBakerWindow.KeySlash.cs:61-68`(기존 시그니처 → 원소 하나 위임), `:70-83`(`CutStrike`), `:90-…`(리스트 버전). Plan 시그니처의 `posePlayer?/poseEnemy` 인자는 없고 굽기 포즈를 **마지막 원소**에서 고정으로 꺼낸다 — Plan 본문 설명("마지막 원소의 적 임팩트 포즈")과는 같다 |
| 3 굽기 | 완료(경미한 불일치) | `KeySlashToolWindow.cs:763-839` `BakeComboAllCuts`. 시그니처에 `defaultGap`가 추가됨. 유도 성공 후 굽기 실패여도 면을 기록한다(BUG-1 참조) |
| 4 Studio | 완료 | `ComboCutPanel.cs:112-135`(버튼 · 저장된 면 줄 · 결과 HelpBox). 상태 줄은 "정의명 N장" 형식이고 세트 이름·조각 수는 굽기 직후 결과 박스에만 나온다 |
| 5 런타임 | 완료(이름 불일치) | `EnemyDirector.cs:467`(`allMatched = true` — Plan 이름은 `comboAllMatched`, 초기화도 "배정 시"가 아니라 필드 초기값. 예약은 큐 접수마다 새로 만들어지므로 효과는 같다), `:2495`(`HandleFirstMiss`), `:2719-2724`(`ResolveDeathSet` 첫 분기) |
| 6 벤치 | 완료 | `KeySlashTestBench.cs:389-414`(`CutAt` — 전체 면 → 마지막 노드 면 → 패턴 결정타 면, 로그에 종류 표기) |
| 7 데이터 굽기 | 완료(서술 불일치) | 4콤보 × 2정의 `_ComboAll` 세트가 두 정의의 `deathSliceSets`에 배선됨(eval 확인). 단 Plan의 "나머지 콤보(노드 클립 Impact 없음)는 대상 밖"은 **사실과 다르다** — TC-11 |
| 8 문서 | 부분 | CLAUDE.md §1-1 하위(`CLAUDE.md:167`, `### 1-1` 소속)에 한 줄 있음. **§11-3에는 없다**(Plan은 두 곳) |
| 범위 밖 | — | `KeySlashTestBench.cs`의 diff에는 이 Plan 이전 작업(절단 확인 헤더·`CutAt` 도입)이 같이 섞여 있다. 이 Plan 범위 밖 변경으로 판단할 근거는 없음(동일 기능 연장). `PatternActionEditorWindow.cs`·`BeatClipToolWindow.cs` diff는 이 Plan과 무관(다른 작업으로 보임) |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 4콤보 × 2정의, `_ComboAll` 세트 배선 | `ResolveDeathSet`을 `allMatched=true, lastNodeLanded=true, finisherSolo=false`로 호출 | 해당 `…_ComboAll` (Plan 확인 기준 1) | Pass (8/8) |
| TC-02 | 정상 | 같음 | `allMatched=false`(변칙타·놓친 노드 상당) | 예전 경로 — 마지막 노드 변주 면 매칭 (Plan 확인 기준 2) | Pass (8/8). Combo_01·02·StrongAttk(Samurai)는 `_ComboLast`. Combo_03과 StrongAttk(Stage1Enemy)는 `_ComboLast`가 없어 `Enemy_Samurai_Male_DoubleSlice`/`Stage1Enemy_Pattern(7_4_1)` — 기존 동작, 이 기능과 무관 |
| TC-03 | 경계 | 같음 | `finisherSolo=true`(특별 처치 콤보) | 콤보는 `SoloFinisherClip`이 false라 `_ComboAll` (CLAUDE.md §1-1: 콤보는 결정타 슬롯을 예약하지 않는다) | Pass (8/8) |
| TC-04 | 경계 | 같음 | `lastNodeLanded=false`(마지막 노드 미적중) | `_ComboAll`이 고르지 않음 | Pass — 전부 기본/패턴 면 경로 |
| TC-05 | 회귀 | `comboAllCuts` 빈 콤보(Combo_LightAttk) | 4가지 플래그 조합 | 결과가 플래그와 무관하게 예전과 동일 (Plan 확인 기준 3) | Pass |
| TC-06 | 회귀 | 비콤보 `Pattern(1, 4, 7)`·`Pattern(4, 1)` | allMatched true/false, finisherSolo | 결과 불변 | Pass |
| TC-07 | 회귀 | 두 정의의 `deathSliceSets`에 `_ComboAll` 8개가 추가됨 | 모든 패턴 `BladePlane` + 모든 콤보 변주 면(정의당 21개 질의)을 `_ComboAll` 포함/제외 두 번 매칭 | 고른 세트가 같아야 한다(새 세트가 기존 한 장 질의를 가로채지 않음) | Pass (diff 0/42). 최소 여유: Samurai_Male Combo_03 변주 면 — 기존 13.7 vs `_ComboAll` 30.0(여유 16.3). 의견: 2장짜리 `_ComboAll`은 한 장 질의에 벌점 30만 붙어 여유가 작다 |
| TC-08 | 회귀 | 키 세트 단타 변주 | 정의별 면 수 확인 | — | 해당 없음 — 키 세트 변주에 면이 0개(Plan "하지 않는 것"과 일치) |
| TC-09 | 회귀 | 콤보 마지막 노드 | 리팩터 후 `TryDeriveImpactPlanes`(기존 시그니처)로 9콤보 × 2정의 재유도, 저장된 `definitionCuts`와 비교 | 점수 0 | Pass — 저장 면이 있는 8건 중 7건 0.000, Combo_03/Stage1Enemy 0.020. Combo_01의 저장 면은 git HEAD(리팩터 전)와 동일한 값이라 리팩터 전 결과와 직접 비교한 셈이다 |
| TC-10 | 정상 | 4콤보 | `BakeComboAllCuts`와 같은 입력으로 리스트 버전 재유도, 저장된 `comboAllCuts`와 비교 | 장수·점수 일치(결정적) | Pass — 장수 전부 일치, 점수 ≤ 0.015. Combo_03/Samurai_Male은 4개 중 2개가 "몸을 빗나감"으로 빠져 2장(Plan 결과표와 일치) |
| TC-11 | 경계 | Plan Step 7 "나머지 콤보는 노드 Impact 없음" | 나머지 5콤보 재유도 | 노드 건너뜀 발생 | **불일치** — Combo_02_01_Anim(3장)·HardAttk(2)·LightAttk(5)·MediumAttk(4)·Swipe_DoubleTime(2) 전부 건너뜀 0, 유도 성공. 굽기 대상인데 안 구워졌다(마지막 노드 면도 없음) |
| TC-12 | 회귀 | 예약 2개 큐 | `pendingTokens`=[1,2]에서 `HandleFirstMiss` 호출 | 선두만 false, 다음 예약은 true 유지 | Pass (`r1=False r2=True`) |
| TC-13 | 회귀(정적) | — | `pendingTokens` 수명 추적 | `Peek()` 예약 = 판정 대상 | Pass — 토큰은 `HandlePatternComplete`(`EnemyDirector.cs:2270`)에서만 꺼내고 `resolved`도 그 뒤에 선다. `OnJudgeTargetFirstMiss`의 세 발행 지점(`PatternHandler.cs:354` 만료 — `CompletePattern` **전**, `:376` 놓친 노드 건너뛰기, `:592` 변칙타·Miss)이 모두 판정 대상 패턴이 아직 큐에 있을 때 난다. 새 패턴의 예약은 생성 시 `allMatched = true`라 이전 패턴 값이 넘어갈 경로가 없다 |
| TC-14 | 정상(정적) | 마지막 노드 변칙타 | 경로 추적 | `lastNodeLanded=true` + `allMatched=false` → 예전 면 | Pass — `HandleKey`가 `MarkIncorrect`+`FirstMiss`(`:589-593`)와 `OnKeySlash`(→ `lastNodeLanded`, `EnemyDirector.cs:2368`)를 둘 다 완료 디스패치 전에 낸다 |
| TC-15 | 실패 | `_ComboAll` 세트가 정의에 없음(굽기 실패·배선 해제) | 정의 메모리 사본에서 `_ComboAll`만 빼고 전체 면으로 `MatchDeathSet` | Plan Step 5 "못 고르면 기존 경로로 내려간다" | **Fail** — BUG-1 |
| TC-16 | 정상(게임) | BattleScene, 콤보 채보, 전부 정타(오토플레이) | 콤보 처치 | 로그/화면에서 `_ComboAll` | 미실행 — 콤보 채보 없음 · 씬 전환 불가(위 한계) |
| TC-17 | 실패(게임) | BattleScene, 콤보 채보, 중간 노드 F4 | 콤보 처치 | 예전 면 | 미실행 — 같은 이유. 디버그 F4 경로 자체(`PatternHandler` 변칙타 강제)는 확인하지 못했다 |
| TC-18 | 정상 | KeySlashTest 벤치 | Combo_01 실행 | `Stage1Enemy_…_ComboAll (전체 칼질 면 6장, 점수 0.0)` | 관찰만 — 다른 주체의 플레이 로그(09:13:47, 09:13:52)에서 같은 줄 2회 확인. QA가 직접 조작한 것은 아니다 |
| TC-19 | 정상 | Studio `4 절단` | `전체 칼질 면 굽기` 버튼 클릭 | 결과 박스 | 미실행(에디터가 플레이 중이고 굽기는 에셋을 쓴다) |
| TC-20 | 회귀 | EditMode 유닛테스트(`Slice/Tests` 등) | `run_tests` | 전부 통과 | 미실행(도구 오류 후 플레이 중) |

## 버그
### BUG-1: 전체 면 세트가 없으면 "기존 경로로 내려간다"가 성립하지 않고 엉뚱한 세트가 골라진다
- 심각도: Minor(연출 — 절단 각도 어긋남). 현재 데이터에서는 발생하지 않는 잠재 결함.
- 재현율: 3/3 (조건 성립 시 결정적)
- 환경: 에디터 eval, 씬 무관. `Combo_Attack_Combo_03 (8, 9, 5, 7)`·`Combo_StrongAttk (2, 9, 1, 2)`, 정의 `Samurai_Male`·`Stage1Enemy`
- 재현 스텝:
  1. 정의(예: `Stage1Enemy`)의 `deathSliceSets`에서 `Stage1Enemy_Combo_Attack_Combo_03(8,9,5,7)_ComboAll`이 빠진 상태를 만든다(QA는 메모리 사본으로 재현 — 실제로는 아래 "발생 경로").
  2. `Combo_Attack_Combo_03`을 전부 정타로 쳐서 처치한다(= `ResolveDeathSet`, `allMatched && lastNodeLanded`).
- 기대 결과: 전체 면 세트를 못 고르면 마지막 노드 변주 면 경로로 간다(Plan Step 5 "못 고르면 기존 경로로 내려간다", CLAUDE.md:167 "하나라도 정타가 아니면 마지막 노드 변주의 면").
- 실제 결과: `MatchDeathSet`은 임계값 없이 항상 최선 후보를 돌려주므로 `allSet`이 null이 되는 일이 사실상 없다. 4장짜리 질의가 관계없는 세트를 고른다.

  | 정의 / 콤보 | `_ComboAll` 없을 때 전체 면 경로 | 마지막 노드 경로(기대) |
  |---|---|---|
  | Stage1Enemy / Combo_03 | `Stage1Enemy_Pattern(1_4_7)` | `Stage1Enemy_Pattern(7_4_1)` |
  | Samurai_Male / Combo_03 | `Samurai_Male_Combo_StrongAttk(2,9,1,2)_ComboLast` (다른 콤보 세트) | `Enemy_Samurai_Male_DoubleSlice` |
  | Combo_01·StrongAttk | 우연히 같음 | — |
- 발생 경로(정적 확인): `BakeComboAllCuts`가 유도 성공 직후 `results.Add(...)`(`KeySlashToolWindow.cs:806`)를 하고 **그 뒤** `BakeForPlanes`가 실패하면(`:818`) 면은 패턴에 남고 세트는 없다. 세트 에셋 삭제·정의에서 배선 해제·새 정의 굽기 누락도 같은 결과.
- 증거: eval 출력 `[ComboAll set missing] Stage1Enemy Combo_Attack_Combo_03 …: allPlanes match -> Stage1Enemy_Pattern(1_4_7) ; last-node path -> Stage1Enemy_Pattern(7_4_1)`. 관련 코드 `EnemyDirector.cs:2719-2724`, `MatchDeathSet(EnemyDefinition, SlicePlane[])` `:2752-`.
- 추정 원인(코드로 확인): 첫 분기의 폴백 조건이 `allSet != null`뿐이고, `MatchDeathSet`에는 점수 상한이 없다. 굽기 쪽 재사용 임계(`ReuseThreshold` 15)에 해당하는 판단이 런타임에는 없다. 같은 "면 먼저 기록" 순서는 기존 `BakeCuts`(`:730`)에도 있으나, 한 장 질의는 결과가 덜 엉뚱하다.

## 의견(근거 없는 기대 · 참고)
- TC-11: 노드 Impact가 다 있는 콤보 5개가 굽기 대상에서 빠져 있다. Plan 결과표에 "대상 밖" 목록을 남기라는 Step 7 요구도 채워지지 않았다(목록이 없다).
- TC-07 여유: 면이 2장으로 줄어든 `_ComboAll`(Samurai_Male Combo_03)은 한 장 질의에 대해 벌점 30만 받는다. 이번 데이터에선 여유 16.3이지만, 기존 세트와 30 이상 떨어진 한 장 면이 생기면 `_ComboAll`이 가로챈다.
- Samurai_Male 조각 35~41개(Plan 결과에 이미 경고됨) — 화면 확인은 못 했다.
- Step 4 상태 줄에 세트 이름·조각 수가 상시 표시되지 않는다(굽기 직후 결과 박스에만).
