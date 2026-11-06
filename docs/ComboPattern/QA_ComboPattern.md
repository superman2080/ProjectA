# QA_ComboPattern

- 대상: `Plan_ComboPattern.md`(근거 `Research_ComboPattern.md`, 가이드 `docs/!Guides/Guide_ComboPattern.md`). 기준은 Plan의 "구현 중 실측으로 바뀐 것"(이음 = 앞 클립 임팩트 이후 중 다음 조각 시작 포즈와 가장 가까운 지점, 한계 25°, 그 지점이 앞 노드 End).
- 환경: Unity 6000.3.11f1. 편집 중인 씬 `KeySlashTest`(저장 안 된 변경 있음 — 저장하지 않았고 플레이 종료 뒤 그대로 복원된 것을 확인).
- 경과: 1차 시도에서 `run_tests`가 에디터 MCP를 약 3시간 멈춰서 정적 분석만 남겼었다. 에디터가 복구된 뒤 아래를 **실행으로** 다시 확인했다. 유닛테스트는 `run_tests`를 쓰지 않고 eval 리플렉션으로 돌렸다.
- 플레이 환경: `KeySlashTest`에서 플레이 모드 진입 → `EditorSceneManager.LoadSceneInPlayMode`로 **`BattleScene`**(판정 윈도우 0.05/0.10) 로드. 채보 = `Dreamer_Lv10`의 **런타임 사본**(`QA_ComboChart`, 89엔트리). `Attacker.Player`·비연타 엔트리 73개의 템플릿을 런타임 사본 패턴 13개(`QA_Combo_*`)로 바꿨다. 노드마다 콤보 변주 = `HardAttk`(KeySlashSet에 없는 클립이라 구분된다)이고, 패턴 13개 중 7개는 마지막 노드 변주에 적 클립 `GetHit_Front1`을 넣었다. 비교 대상으로 연타·방어 엔트리 16개는 원래 템플릿 그대로 두었다. 에셋은 하나도 저장하지 않았다.
- 입력: `PatternHandler.debugInputEnabled = true`(런타임). 씬 직렬화 값이 `debugAutoPerfect = true`라 처음 구간(t ≈ 52~114)은 오토플레이로 정타만 들어갔다. t = 114.8에 오토플레이를 런타임으로 끄고, 에디터 update 훅으로 `ExpectedTime`에 맞춰 패턴 3개 중 1개는 **노드 0을 `DebugForceOffKey`(변칙타)**, 나머지는 `DebugForceInput(Perfect)`로 쳤다. 시각은 `Time.time`. 플레이 중 리컴파일은 없었다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 `Pattern.comboVariants` | 완료 | `Pattern.cs:141-146` 필드·툴팁, `:498-508` `HasCombo`, `:513-518` `ComboVariantAt`, `:594-602` `ValidateCombo`, `:581` OnValidate 연결 |
| 2 변주 선택 한 곳 | 완료 | `KeySlashSet.cs:111-119` `Resolve(in KeySlashInfo)`. 호출부 `CharacterActionPlayer.cs:1614`, `EnemyDirector.cs:2338`, `KeySlashTestBench.cs:44` |
| 3 `Reservation.lastVariant` | 완료 | `EnemyDirector.cs:445`, `:2338`, `:2380-2393`, `:2687`. `lastKey`/`lastKeyPress`는 코드에 0건 |
| 4 포즈 이음 측정 | 완료(위치 변경 — Plan에 기록됨) | `ComboFinder.PoseProbe`·`PoseDistance` |
| 5 콤보 감지 | 완료 | `ComboFinder.Find`·`FindSeries`·`FindJoin`·`AddSeries`·`MultiSwing`, 순수 로직 `Pattern/Core/ComboRules.cs`. 1차 리포트 BUG-1의 수정(칼질 없는 조각을 이음 측정 전에 뺀다)이 `FindSeries`에 반영돼 있다 |
| 6 테스트 | 완료 | `ComboRulesTests.cs` 16케이스 통과(TC-01) |
| 7 콤보 탭 | 완료(소소한 불일치 1) | `SlashPathWindow.Combo.cs`. Plan이 말한 표 열 중 `노드 수` 열이 없다(키 나열로 대신 보인다) |
| 8 생성/갱신 | 부분 | 생성·갱신·표식·라벨은 동작한다(TC-14~16). 생성 전 확인은 제자리 재생만 묻고 굽기는 묻지 않는다 — 굽지 않은 클립은 분석 오류라 `Find`에서 빠지므로 안전하다. **Undo는 BUG-2** |
| 9 가이드 · CLAUDE.md | 완료 | `Guide_ComboPattern.md`(사망 동작 안내 추가됨 `:38`), `CLAUDE.md` §1-1·§3 |
| 범위 밖 변경 | 없음 | — |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 에디터 | `Pattern.Tests`의 `ComboRulesTests`·`SlashPathTests`를 eval 리플렉션으로 실행(TestCase 펼침) | 전부 통과 | **Pass 48/48**(ComboRules 16 + SlashPath 32) |
| TC-02 | 정상 | 메모리 패턴 `(5, 3)`, 노드 0에 `LightAttk2` 변주 | `Resolve(Matched, key 6, node 0)` | 콤보 변주 | **Pass** — LightAttk2(키 6의 일반 변주는 LightAttk1) |
| TC-03 | 실패 | 같음 | `Resolve(OffKey, key 3, node 0)` | 키의 일반 변주 | **Pass** — LightAttk3 = `Resolve(2, 0)` |
| TC-04 | 실패 | 같음 | `Resolve(Whiff, node −1)` | 키의 일반 변주 | **Pass** — LightAttk1 |
| TC-05 | 경계 | 변주 1개 < 노드 2개 | `Resolve(Matched, node 1)` | 키 변주 | **Pass** — 키 4 → Attack_Combo_01_04_Anim |
| TC-06 | 경계 | `Template = null`(테스트 벤치 경로) | `Resolve(Matched)` | 키 변주 | **Pass** |
| TC-07 | 회귀 | 기존 `Pattern(0, 4, 8)` | `HasCombo`, `Resolve(Matched, node 0)` | false / 키 변주 | **Pass** |
| TC-08 | 정상 | BattleScene, 콤보 패턴, 정타 | 노드마다 정타(오토플레이 + 훅, t 52~132) | 플레이어 Attack 레이어 = 콤보 클립, 적 = 기본 맞는 동작 | **Pass** — 정타 입력 전부 `resolved=HardAttk`, 8프레임 뒤 플레이어 `L1:HardAttk(1.0)`, 적 `Block_Break`(= `defaultEnemyClip`). 예: t=115.093 `(4,3,1,5,7)` 노드 1 |
| TC-09 | 실패 | 같음, 변칙타 | 노드 0을 `DebugForceOffKey` | 그 키의 일반 베기 | **Pass** — t=123.471 `QA_Combo_Pattern(4, 1)` 노드 0 OffKey 키 6 → `LightAttk1`(플레이어 `L1:LightAttk1`). t=128.684 `(8,5,2,1)` OffKey 키 1 → `Attack_Combo_01_01_Anim`. 같은 패턴의 다음 정타 노드는 다시 HardAttk |
| TC-10a | 정상 | 마지막 노드 변주에 적 클립 있음 | 정타로 처치 | 사망 클립 = 변주의 적 클립 | **Pass** — t=54.689 `(3,4,5)`(패턴 `EnemyDeath` = GetHit_Right) 처치 → 적 `GetHit_Front1`. t=116.292 `(4,3,1,5,7)`, t=128.292 `(7,4,1)`도 같다 |
| TC-10b | 정상 | 마지막 노드 변주에 적 클립 없음 | 정타로 처치 | 패턴 `EnemyDeath`로 폴백 | **Pass** — `(2,4,6)`(EnemyDeath = Block_Break) → Block_Break, `(7,4)`(= GetHit_Front1) → GetHit_Front1, `(6,7,3,4)` → GetHit_Up |
| TC-10c | 정상 | 같은 경우 | 절단 세트 | 마지막 변주 면 → 패턴 평면 → 적 기본 | 정적 Pass(`ResolveDeathSet` `:2687-2693`, 변주 면이 비면 `PlanesFor`가 null). 고른 세트 이름은 런타임에서 따로 기록하지 않았다 |
| TC-11 | 회귀 | 콤보가 아닌 패턴(`PatternBlock(1, 4)`, 방어) | 변칙타 + 정타 | 예전 키 베기 | **Pass** — t=119.478 OffKey 키 3 → LightAttk3, t=119.889 Matched 키 5 → MediumAttk1 |
| TC-12 | 경계 | 처치 노드 정타지만 앞에서 변칙타로 체력이 남음 | `(8,5,2,1)`: 노드 0 변칙타 → 노드 3 정타 | 처치 없음, 잔여 삽입(§11-12) | **Pass**(관찰) — t=129.889 마지막 노드 정타에 `Killed` 없음. 잔여 패턴으로 `QA_Combo_Pattern(4, 1)`이 끼어들었다(t=125.485 경우와 같다) |
| TC-13 | 정상 | `Actions/Attack` 47클립 분석 | `ComboFinder.Find` | 묶음·다단 후보 | **Pass** — 후보 20개(묶음 9: Air_Attack · Air_Attack_05 · Air_Attack_06 · Attack_Combo_01/02/03 · LightAttk · MediumAttk · StrongAttk / 다단 11) |
| TC-14 | 경계 | 같음 | 이음 각도 > 25° | 거기서 끊고 경고 | **Pass** — `Air_Attack` 묶음이 01~03(이음 0°, 2°)에서 끊기고 경고 `다음 조각과 포즈가 안 이어져 끊음(36°)`. Attack_Combo_03의 최대 이음 22°는 이어진다 |
| TC-15 | 회귀 | Air_Attack_06 In/Loop/Out(Loop는 칼질 없음) | 후보 확인 | Loop를 뺀 In → Out을 직접 잰다 | **Pass**(1차 BUG-1 수정 확인) — 묶음 클립 `[In, Out]`, 이음 0.0°. 따로 잰 In(임팩트 이후) → Out 시작 최소 0.0°(0.450초 = In 끝). 경고 `칼질 없는 조각 제외: Air_Attack_06_Loop_Anim` |
| TC-16 | 정상 | LightAttk 묶음 · Swipe_DoubleTime 다단 | `CreateOrUpdate` | `Templates/Combos/`에 생성, 표식, 라벨 | **Pass** — `Combo_LightAttk (6, 4, 3, 8)`, userData `ComboSource:Series:GUID×4`, `attacker = Player`, 변주 4개(Start 0, End = 이음 지점 0.356/0.427/0.404, 마지막 0.917 = 클립 끝), 클립 라벨 `SlashCombo` 추가. 다단 `Combo_Swipe_DoubleTime (6, 6)` 노드 구간 [0, 1.267] · [0.733, 3.883] |
| TC-17 | 정상 | TC-16 패턴에 `enemyHit` 수동 배정 | 같은 콤보 다시 찾기 → 생성/갱신 | 기존 패턴 갱신(하나), 수동 필드 보존 | **Pass** — `existing` 감지, "갱신", 폴더 패턴 수 2 유지, `enemyHit = GetHit_Left` 보존 |
| TC-18 | 경계 | 키 나열이 바뀜(노드 0 키 6→7) | 갱신 | 파일 이름이 따라 바뀌고 GUID 유지 | **Pass** — `Combo_LightAttk (7, 4, 3, 8)`, 같은 GUID, `patternDatas[0] = 6` |
| TC-19 | 회귀 | 생성된 패턴 | 템플릿 폴더 검색 | 굽기 툴 탐색(`FindAssets` + Templates)에 포함 | **Pass** |
| TC-20 | 실패 | 생성 직후 | `Undo.PerformUndo()` | 생성이 되돌아간다(가이드 "Undo로 되돌릴 수 있다") | **Fail — BUG-2** → 수정 후 **Pass**(아래 "BUG-2 재검증", 기대 결과는 수정된 가이드 기준) |
| TC-21 | 정상 | 프리뷰 | 행 클릭 → 이어 재생 | 경계에서 튀지 않음 | 미실행(창 화면 캡처 수단이 없다) |

## 버그

### BUG-1(1차 리포트): 칼질 없는 조각이 빠진 묶음의 이음 — **수정 확인**
- 1차 리포트의 BUG-1(앞 노드가 빠진 Loop 쪽 이음 지점에서 끊김)은 `FindSeries`가 칼질 없는 조각을 이음 측정 **전에** 빼도록 바뀌어 해소됐다(TC-15). Air_Attack_06은 In → Out이 0.0°로 직접 이어진다.

### BUG-2: 콤보 패턴 생성 직후 Undo하면 파일은 디스크에 남고 메모리에서만 사라진다 → 다시 생성하면 중복 패턴이 생긴다
- 심각도: Major(Plan "중복 생성 금지" 규칙 위반, 가이드 "Undo로 되돌릴 수 있다"와 다르다)
- 재현율: 1/1(결정적 — Unity의 에셋 생성 Undo 동작)
- 환경: 에디터(플레이 아님), `Tools/Slash Path Tool` → `콤보` 탭, 폴더 `Assets/05. Animations/Actions/Attack`, `Templates/Combos/`에 `StrongAttk` 콤보가 없는 상태
- 재현 스텝:
  1. `콤보` 탭에서 `콤보 찾기`를 누른다.
  2. `StrongAttk (2클립)` 행만 체크하고 `체크한 1개 패턴 생성/갱신`을 누른다 → `Combo_StrongAttk (2, 9).asset`이 생긴다.
  3. `Edit > Undo`(Ctrl+Z)를 한 번 누른다(Undo 이름 `Create Combo Pattern`).
  4. Project 창에서 `Templates/Combos/`를 본다.
  5. 다시 `콤보 찾기` → `StrongAttk` 행의 기존 패턴 칸을 보고, 체크 후 `생성/갱신`을 누른다.
- 기대 결과: 3에서 생성이 통째로 되돌아가(파일·폴더 없음) 5에서 새로 하나만 생긴다. 또는 3 뒤에도 패턴이 남아 있다면 5에서 그것을 `있음`으로 찾아 갱신한다. 근거: Plan "생성 규칙 — 중복 생성 금지", Step 8 "Undo", 가이드 "사용 순서 4 — Undo로 되돌릴 수 있다".
- 실제 결과:
  - 3 뒤: `Combo_StrongAttk (2, 9).asset`·`.meta`가 디스크에 남아 있다(내용과 표식 userData 정상). 그런데 `AssetDatabase.LoadAssetAtPath<Pattern>`은 **null**이고, `ImportAsset(ForceUpdate)` 뒤에도 null이다(`GetMainAssetTypeAtPath`는 `Pattern`). 클립 라벨 `SlashCombo`도 남는다.
  - 5: `existingBefore = null`이라 새로 만든다 → `Combo_StrongAttk (2, 9) 1.asset`. 같은 원본 표식을 가진 파일이 둘이 된다(에디터를 다시 열면 둘 다 로드될 것으로 추정 — 재시작으로 확인하지 않음).
- 증거: eval 출력 `undid=Create Combo Pattern fileExists=True loaded=False metaExists=True` → `afterReimport loaded=False labels StrongAttk1=SlashCombo,SlashKey2` → `StrongAttk: 생성 — …/Combo_StrongAttk (2, 9) 1.asset`. 코드 `ComboFinder.cs` `CreateOrUpdate`: `AssetDatabase.CreateAsset(pattern, path)` 다음에 `Undo.RegisterCreatedObjectUndo(pattern, …)`.
- 추정 원인(확인): `RegisterCreatedObjectUndo`는 Undo 때 **메모리 오브젝트만 파기**하고 이미 디스크에 쓴 에셋 파일은 지우지 않는다. 그래서 에셋 DB 항목은 살아 있는데 메인 오브젝트가 사라진 상태가 된다. `ExistingPatterns`가 `LoadAssetAtPath`의 null을 "없음"으로 읽어 중복이 생긴다. (해결 방향은 구현 담당 판단 — 예: 생성은 Undo 대상에서 빼고 가이드 문구를 고치거나, 표식 검색이 로드 실패 파일도 "있음"으로 치게 한다.)

## 관찰 (버그 아님 / 의견)
- **O-1 테스트 벤치에서는 콤보가 안 나온다**: `KeySlashTestBench`가 `Template = null`로 입력을 만든다(TC-06). Plan 범위 안이다. 콤보 확인은 BattleScene과 디버그 입력이 필요하다.
- **O-2 BattleScene의 `debugAutoPerfect`가 켜진 채 직렬화돼 있다**: 디버그 마스터(`debugInputEnabled`)가 꺼져 있어 평소엔 무해하지만, 마스터를 켜는 순간 오토플레이가 바로 돈다. 이번 검증에서 변칙타 경로를 만들려면 그것을 런타임에 꺼야 했다(씬은 건드리지 않았다).
- **O-3 변주 선택이 `KeySlashSet` 배선에 달려 있다**: `Resolve(KeySlashInfo)`가 인스턴스 메서드라 `keySlashSet` 배선이 비면 콤보 패턴도 무연출이다. 지금 씬은 배선돼 있다.
- **O-4 `SlashCombo` 라벨은 붙이기만 한다**: 패턴을 지워도, Undo해도 남는다(BUG-2 증거에 함께 나옴). 후보 검색용이라 실해는 작다.
- **O-5 표식 검색 범위는 `Templates/Combos/`뿐**: 패턴을 다른 폴더로 옮기면 다시 생성할 때 중복이 생긴다. Plan 범위 안이다.
- **O-6 다단 노드 구간이 겹친다**: `Swipe_DoubleTime` 노드 0 = [0, 1.267], 노드 1 = [0.733, 3.883]. 경계가 "앞 칼질 끝 / 다음 칼질 시작"이라 둘 사이(0.733~1.267)가 양쪽에 다 들어간다. `ComboRules.SplitSwings` 주석의 의도와 같다. 노드마다 따로 재생되므로 문제는 없다.
- **O-7 1차 리포트 O-4(옛 툴팁·클래스 요약)·O-2(사망 동작 안내)는 반영됐다**: `SlashPathWindow.Combo.cs:29`, `ComboFinder.cs:10`, `Guide_ComboPattern.md:38`.
- **O-8 사용자 데이터(구현과 무관)**: `Templates`의 기존 패턴 16개 `impactTime` diff(git 기준 +28/−28)는 손대지 않았다.
- 콘솔: 씬 로드 때 `UnityEditor.Graphs.Edge.WakeUp` NullReferenceException 1건(애니메이터 창 쪽 에디터 내부 예외, 게임 코드 스택 없음). 그 밖에 콤보 경로에서 나온 예외는 없다.

## 데이터 원복 확인
- 시작 전에 `Assets/04. Datas` 전체와 `Assets/05. Animations/Actions/Attack` 전체를 세션 임시 폴더에 백업하고, `04. Datas`·`05. Animations`의 `.anim/.asset(.meta)` 1132개와 `CombatGirlsCharacterPack`의 `.meta` 246개 해시를 떴다.
- 툴 검증에서 만든 것: `Templates/Combos/` 폴더와 패턴 4개(`Combo_LightAttk`, `Combo_Swipe_DoubleTime`, `Combo_StrongAttk (2, 9)` + BUG-2의 `… 1`), 클립 7개(LightAttk1~4 · StrongAttk1~2 · Swipe_DoubleTime)의 `SlashCombo` 라벨. **전부 지웠다**(폴더째 `DeleteAsset`, 라벨 제거). 폴더 `.meta`도 없다.
- 플레이 검증의 채보·패턴 사본은 런타임 `Instantiate`라 저장되지 않았다. 런타임에 바꾼 `debugInputEnabled`·`debugAutoPerfect`는 플레이 종료로 원래 값으로 돌아갔다. 씬 `BattleScene`·`KeySlashTest`는 저장하지 않았다(파일 수정 시각 불변, `KeySlashTest`의 미저장 변경은 플레이 종료 뒤 그대로 남아 있다).
- 끝에 해시를 다시 비교했고 둘 다 **변화 0**이다. 코드는 수정하지 않았다.

## 확인하지 못한 것
- TC-21 이어 재생 프리뷰의 화면(창 캡처 수단 없음).
- TC-10c 처치 때 실제로 고른 `SliceSet` 이름(코드로만 확인).
- BUG-2에서 에디터를 재시작했을 때 두 파일이 모두 로드되는지(재시작하지 않았다).

## BUG-2 재검증 (2026-11-06)

- 대상 수정: `ComboFinder.CreateOrUpdate`(`Assets/02. Scripts/Character/Editor/ComboFinder.cs:310-326`)가 새로 만들 때 `Undo.RegisterCreatedObjectUndo`를 부르지 않는다. 갱신(`:329`)만 `Undo.RecordObject`를 쓴다. 가이드 `docs/!Guides/Guide_ComboPattern.md:27`: "Undo는 갱신만 되돌린다. 새로 만든 패턴은 Undo되지 않으니 필요 없으면 에셋을 삭제한다."
- 환경: 에디터(플레이 아님, 리컴파일 없음). Unity 6000.3.11f1. 창 UI 대신 eval로 창과 같은 순서를 밟았다: `Undo.IncrementCurrentGroup` → `SetCurrentGroupName("Combo Patterns")` → `CreateOrUpdate`(`SlashPathWindow.Combo.cs:238-260`와 같다). Ctrl+Z 대신 `Undo.PerformUndo()`를 썼다. 시작 시 `Templates/Combos/` 폴더는 없었다.
- 분석: `Assets/05. Animations/Actions/Attack` 47클립, `SlashPathAnalyzer.Analyze(clip, false)` → `ComboFinder.Find`. 후보는 20개(1차와 같다). `StrongAttk` 묶음은 키 `2, 9`, 기존 패턴 없음.
- Undo 직전에 무관한 변경 하나(카나리아)를 심었다. 메모리 전용 `ScriptableObject`(HideAndDontSave)에 `Undo.RecordObject` → 이름 `before` → `after`. 디스크나 씬은 건드리지 않는다.

| ID | 분류 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|
| RT-1 | 회귀(BUG-2) | StrongAttk 생성 → `PerformUndo` → 로드 확인 | 패턴이 디스크에 남고 정상 로드된다(가이드 :27) | **Pass**. `fileExists=True loaded=True`, userData `ComboSource:Series:1fce…,a556…` 그대로, `patternDatas = 1,8`, 변주 2개 |
| RT-2 | 회귀(BUG-2) | RT-1 뒤에 다시 `Find` → `CreateOrUpdate` | 새 파일 없이 기존 패턴을 갱신한다(Plan "중복 생성 금지") | **Pass**. `refind existing = …/Combo_StrongAttk (2, 9).asset`, 결과 "갱신". 폴더에는 `.asset`+`.meta` 한 쌍만 있고 `… 1.asset`은 없다 |
| RT-3 | 정상 | 패턴을 `patternDatas = 4,4,4`, 변주 0개로 바꿔 저장(Undo 기록은 지움) → 갱신 → `PerformUndo` → `PerformRedo` | Undo가 갱신을 되돌리고 Redo가 다시 적용한다 | **Pass**. 갱신 후 `1,8 / 2개` → Undo 후 `4,4,4 / 0개` → Redo 후 `1,8 / 2개`. 갱신을 Undo했을 때 카나리아는 `after`로 남는다. 무관한 변경은 안 되돌아갔다 |
| RT-4 | 경계 | 생성만 한 실행 → `PerformUndo` → 카나리아 확인 | 무관한 변경이 되돌아가지 않는다(의견: 근거 문서 없음) | **관찰**(O-9). 카나리아가 `before`로 되돌아갔다 |
| RT-5 | 대조 | 카나리아 → 아무 작업 없이 그룹 이름만 단다 → `PerformUndo` | (Unity 기본 동작 확인) | 카나리아가 `before`. RT-4는 Unity 기본 동작이다. 기록이 없는 그룹을 Undo하면 그 앞의 작업이 되돌아간다 |

### 판정
- **BUG-2는 수정 확인됐다.** 생성한 뒤 Undo해도 패턴이 메모리에서 사라지지 않고, 다시 생성하면 같은 패턴을 갱신해 중복이 생기지 않는다(RT-1·RT-2). 갱신 Undo/Redo도 정상이다(RT-3).
- 클립 라벨 `SlashCombo`는 어느 Undo에서도 바뀌지 않았다. 붙은 채로 남는다. `SetLabels`는 Undo 대상이 아니다(1차 O-4와 같다).

### 관찰
- **O-9 생성만 한 실행 직후 Ctrl+Z를 누르면 그 앞의 무관한 작업이 되돌아간다**(RT-4). 의견이고, 버그로 분류하지 않았다. 생성 경로가 Undo에 아무것도 남기지 않으니 Ctrl+Z는 스택의 그 앞 작업을 되돌린다(RT-5 대조로 Unity 기본 동작임을 확인했다). 이 상태에서 `Undo.GetRecords`의 맨 위는 `Combo Patterns`라고 표시된다. 그래서 `Edit` 메뉴에 "Undo Combo Patterns"처럼 보이면서 실제로는 다른 작업이 되돌아갈 수 있다. 메뉴 문구는 화면으로 확인하지 않았다. 가이드 :27은 "새로 만든 패턴은 Undo되지 않는다"까지만 적고, Ctrl+Z가 앞의 작업을 되돌린다는 말은 없다. 실해는 그 앞 작업이 무엇이냐에 달렸다. 씬 편집이었다면 씬 편집이 조용히 되돌아간다.
- **O-10 갱신을 Undo하면 메모리만 되돌아가고 디스크는 갱신된 값으로 남는다.** `CreateOrUpdate`가 `SaveAssets`까지 하기 때문이다(`:343`). Undo 뒤 `IsDirty = true`라 다음 저장 때 되돌린 값이 디스크에 써진다. Unity의 일반적인 동작이라 버그로 보지 않았다.
- **O-11 갱신하면서 키 나열이 바뀌어 이름이 바뀐 경우**(`RenameAsset`, `:339`)는 Undo로 이름이 돌아오지 않을 것으로 추정한다. 이번에는 키가 같아서 이름 변경이 없었고, 확인하지 않았다.

### 확인하지 못한 것
- 창의 버튼과 실제 Ctrl+Z 키 입력. eval로 같은 호출 순서를 밟았다.
- 생성 전 "맞추고 생성"(`MakeInPlace`, Undo 기록 있음)을 고른 경우의 Undo 그룹 구성. 대화상자를 띄울 수 없어서 `CreateOrUpdate`를 직접 불렀다.

### 원복
- 시작 전에 `Assets/04. Datas`·`Assets/05. Animations/Actions/Attack`의 파일 961개 SHA-1을 떴다.
- 끝에 `Templates/Combos/` 폴더를 통째로 `DeleteAsset`했다. 그 안의 `Combo_StrongAttk (2, 9)`와 폴더 `.meta`가 함께 지워졌다. StrongAttk1·2의 `SlashCombo` 라벨도 제거했다. 남은 라벨은 `SlashKey2`·`SlashKey9`(원래 값)이고, `l:SlashCombo` 검색 결과는 0이다.
- 재해시 결과 **변화 0**(`diff` 출력 없음). 카나리아는 메모리 전용이라 파기했다. 씬은 저장하지 않았고 코드도 고치지 않았다.
