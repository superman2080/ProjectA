# QA_PatternToCombo

- 검증일: 2026-11-13
- 대상: `docs/PatternToCombo/Plan_PatternToCombo.md` (Step 1~4)
- 방법: 정적 분석 + Unity 에디터 `eval`로 `Pattern.EditorConvertToCombo`를 **패턴 복제본(`Object.Instantiate`)**에 직접 실행(에셋 원본은 건드리지 않음, 복제본은 즉시 파기). 리컴파일 없음.
- **플레이 검증(editor_play)은 하지 않았다** — 아래 "검증 환경 메모" 참조. 런타임 항목은 코드 경로로 판단했다.
- **유닛테스트 미완료** — `run_tests(editor)`가 328개 실행 중 파이프라인 타임아웃(360초)으로 취소됐다. 이번 변경은 에디터 전용 메서드라 기존 asmdef 테스트 대상이 아니다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| Step 1 `Pattern.EditorConvertToCombo()` (D2·D3·D7) | 완료 | `Assets/02. Scripts/Pattern/Pattern.cs:515-546` — 가드(노드 0·이미 콤보·연타·방어 → 0 반환) `:519`, 노드 0…n−2 ← 합 / 마지막 ← `playerAttack` `:526-528`, 적은 마지막 노드 비움 `:528`, 복사 범위(클립·트림·Impact·배속·박·추가 임팩트) `:542-543`, `libraryEntryId`·절단면 미복사(새 `ClipAlignment`/`Variant`), 전부 없으면 리스트 비움 `:535` |
| Step 2 `3 동작` 버튼 (D1·D5·D6) | 완료(단, BUG-1) | `Assets/02. Scripts/Character/Editor/PatternActionEditorWindow.cs:490` 표시 조건(콤보 아님=`IsComboTarget` 분기 뒤 · 비연타 · `Attacker.Player`), `:496-522` 본체: `ConfirmBeforeReload` → `Undo.RecordObject` → 변환 → 0이면 알림 / 아니면 `PlayerSlotKind.Combo`로 `LoadFromPattern` + 채운 노드 수·Impact 빈 노드 알림 |
| Step 3 `Pattern(7, 4)` 적용 | 완료 | 에셋 실측: `comboVariants[0]` = StrongAttk2 (start 0, dur 1, Impact 0.4273, beats 1, lib 비어 있음), `[1]` = StabOnFloor (dur 1.7492, Impact 1.3963, beats 0, lib 비어 있음), 적 클립·절단면 비어 있음. 옛 `playerAttack`(lib `062a…`)·`playerExchangeClips[0]`(lib `86e9…`) 유지. `comboPlaysAlways` 0, `comboAllCuts` [] |
| Step 4 문서 | 완료 | `CLAUDE.md:982`, `docs/!Guides/Guide_ComboPattern.md:43-44`, `docs/!Guides/Guide_PatternStudio.md:32` |
| 범위 밖 변경 | 판단 불가 | `Pattern(7, 4).asset`의 HEAD 대비 diff에 `playerExchangeClips[0]` 배정(StrongAttk2, lib 연결)과 `nodeDuelCurves` 커브 변경도 들어 있다. 작업 트리에 이전 세션의 미커밋 변경이 섞여 있어 이번 작업분인지 가릴 수 없다. Research의 "현재 값" 표에 이미 그 값이 적혀 있으므로 변환 전부터 있었던 것으로 보인다. |

## 테스트 케이스
환경: 에디터 `eval`, 씬 무관(에셋 복제본). 판정 윈도우와 무관한 에디터 로직.

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | Pattern(7,4) 복제, `comboVariants` 비움 | `EditorConvertToCombo` | 2 반환, 노드0 = 합 클립 값 전부, 노드1 = 결정타 값 전부, lib 빈 값, 절단면 없음, `HasCombo` true (D2·D3) | Pass |
| TC-02 | 정상 | TC-01 결과 | 옛 슬롯 조회 | `playerAttack`·`playerExchangeClips[0]` 그대로, lib 연결 유지 (D4) | Pass |
| TC-03 | 경계 | 이미 콤보인 Pattern(7,4) 복제 | 변환 호출 | 0 반환, 데이터 불변 (Step 1) | Pass |
| TC-04 | 실패 | 복제본 `attacker = Enemy` | 변환 호출 | 0 반환, 콤보 아님 (확정 사항) | Pass |
| TC-05 | 실패 | `PatternMash(Stage1Enemy, 20Hit)` 복제 | 변환 호출 | 0 반환, 콤보 아님 | Pass |
| TC-06 | 경계 | 결정타·합 클립 모두 null, `comboVariants`에 빈 원소 1개 | 변환 호출 | 0 반환, 리스트 비워짐 (D2) | Pass |
| TC-07 | 경계 | 합 클립 null, 결정타 Impact 0, 추가 임팩트 1개 | 변환 호출 | 1 반환, 노드0 빈 원소, 노드1 채움 + 추가 임팩트 복사, missingImpact = [1] (D2·D3·D6) | Pass |
| TC-08 | 정상 | 적 합 클립 있음(lib "abc") | 변환 호출 | 노드0 적 클립 복사, 적 lib 미복사, 마지막 노드 적 클립 비움 (D2·D3) | Pass |
| TC-09 | 정상 | 복제본 | `Undo.RecordObject` → 변환 → `Undo.PerformUndo` | 데이터가 변환 전(콤보 아님, 0개)으로 복귀 (D5) | Pass (데이터 계층) |
| TC-10 | 정상 | `3 동작`에서 비콤보 공격 패턴 열기 | `콤보로 바꾸기` 클릭 | 콤보 노드 모드(노드 0)로 다시 열림, 알림 표시 (Step 2) | 미실행 (정적 확인: `:516-518`이 `PlayerSlotKind.Combo` + `LoadFromPattern`, `:1819`가 보강) |
| TC-11 | 실패 | 방어 패턴 / 연타 / 콤보 패턴을 `3 동작`에서 열기 | 버튼 확인 | 버튼 안 보임 | 미실행 (정적 확인: 콤보는 `:450` 조기 return, 연타·방어는 `:490` 조건) |
| TC-12 | 회귀 | TC-10 직후 | Ctrl+Z | 데이터 복귀 + 패널이 일반 모드(결정타 슬롯)로 돌아옴 | 미실행 — 정적 분석상 패널이 안 돌아옴(BUG-1) |
| TC-13 | 정상 | Pattern(7,4)를 쓰는 채보, 정타 | 노드마다 정타 | 노드0 StrongAttk2, 노드1 StabOnFloor 재생 (§1-1 콤보) | 미실행 (코드 경로 Pass: `KeySlashSet.Resolve(in KeySlashInfo)` `KeySlashSet.cs:111-122` → `Pattern.ComboVariantAt` `Pattern.cs:654` → `CharacterActionPlayer.cs:1769`·`EnemyDirector.cs:2375`·`PatternEffectDirector.cs:405`가 같은 함수) |
| TC-14 | 회귀 | 같은 채보, 변칙타 | 다른 키 입력 | 일반 키 베기(콤보 아님, `comboPlaysAlways` 0) | 미실행 (코드 경로 Pass: `useCombo`가 Matched만) |

**Pattern(7, 4) 사용처**: 채보 `BattleBGM_Rhythm_NoBreak_Lv5`(3엔트리) · `Dreamer_Lv10` · `Dreamer_Lv20` · `LinearDreamer_Lv10`. `BattleScene`·`Tutorial`은 `PatternEffectDirector.prewarmPatterns`로만 참조한다. `BattleScene.debugChart` = `ComboShowcase_Dreamer`는 이 패턴을 안 쓴다 — 플레이로 보려면 `BattleBGM_Rhythm_NoBreak_Lv5`를 GameSession/debugChart로 지정해야 한다. `KeySlashTest` 씬은 참조 0.

## 버그

### BUG-1: `콤보로 바꾸기` 직후 Undo하면 `3 동작` 패널이 콤보 노드 모드에 남는다
- 심각도: Minor (툴 상태 어긋남 — 데이터는 정상 복귀)
- 재현율: 0/0 (플레이 미실행 — 정적 분석으로 확인한 결함 후보)
- 환경: 에디터, Tools/Pattern Studio › 3 동작, 비콤보 `Attacker.Player` 패턴(예: 콤보 변주를 비운 Pattern(7, 4))
- 재현 스텝:
  1. Pattern Studio › 3 동작에서 콤보 변주가 빈 공격 패턴을 연다.
  2. `콤보로 바꾸기`를 누른다(패널이 `플레이어 — 콤보 [노드 0]`으로 바뀜).
  3. Ctrl+Z를 누른다.
  4. 패널 상단 저장 상태 표시와 플레이어 배우 라벨을 본다. `Apply`(저장)를 누른다.
- 기대 결과: Undo 한 번으로 원복(Plan D5) — 패널도 일반 모드(결정타 슬롯)로 다시 열린다.
- 실제 결과(코드상 예상): `OnUndoRedo`(`PatternActionEditorWindow.cs:375-378`)는 `RefreshExchangePlacement`만 부르고 `LoadFromPattern`을 안 불러 `playerSlotKind = Combo`, `player.isCombo = true`, `player.slotPath = "comboVariants.Array.data[0].clip"`가 남는다. 그 경로는 Undo 뒤 존재하지 않으므로
  - `IsSynced`(`:2913`)의 `ActorSynced`(`:3016-3038`)가 저장 클립 null ≠ 창 클립으로 false → "저장 전" 표시가 계속 뜬다.
  - 다른 슬롯/패턴으로 옮기거나 버튼을 다시 누르면 `ConfirmBeforeReload` 대화상자가 뜬다.
  - `Apply`를 누르면 `WriteActor`(`:3124-3140`)가 "슬롯 'comboVariants.Array.data[0].clip'의 필드를 찾지 못했습니다" 에러를 찍고 저장하지 않는다.
  - 플레이어 슬롯 팝업은 `IsComboTarget` false라 `결정타`를 가리키지만 실제 편집 배우는 콤보 노드 0 값이다.
- 증거: 위 코드 위치. 데이터 계층 Undo는 TC-09에서 정상 확인.
- 추정 원인: 확인함(정적) — 이 기능 전에는 툴 안에서 `HasCombo`가 바뀌는 Undo가 없어 `OnUndoRedo`가 슬롯 종류를 다시 맞출 필요가 없었다. 우회: 다른 패턴을 골랐다 돌아오면(`LoadFromPattern` → `:1820`) 정상화된다(대화상자에서 "버리고 이동").

## 의견 (근거가 Plan에 없는 관찰)
- **O-1: 변환된 마지막 노드는 준비 동작이 거의 다 잘린다.** 콤보 마지막 노드는 입력 순간에 절단 시각에서 역산해 시작한다(`KeySlashPlayback.cs:60-75`, CLAUDE.md §1-1 "마지막 노드는 절단 순간에서 역산"). Pattern(7, 4)의 StabOnFloor는 Start 0 → Impact 1.396초인데 입력 후 임팩트까지는 `goodWindow`(BattleScene 0.10) + `impactOffset`(0) 남짓이라, 정시 정타면 `from ≈ 1.30초`부터 재생돼 와인드업 약 1.3초가 안 보인다. 예전 결정타 슬롯은 임팩트에서 역산해 **미리 예약**했으므로 보였다. 규칙대로의 동작이고 버그는 아니지만, 결정타 클립을 그대로 옮기는 변환에서는 체감 차이가 크다 — 마지막 노드는 트림 Start를 Impact 근처로 당기거나 알림에 안내를 넣는 것을 고려할 만하다. (플레이로 확인하지 않음)
- **O-2:** 옛 `playerExchangeClips[0]`·`playerAttack`은 라이브러리에 연결된 채 남고(D4), 콤보 사본은 연결이 없다(D3). 라이브러리를 고치면 옛 슬롯만 따라 바뀌어 "콤보를 비우면 원래대로"의 원래 값은 최신이지만 콤보 쪽은 그대로다 — Plan 의도와 일치, 기록만 남긴다.

## 검증 환경 메모
- `run_tests(editor)` 호출이 타임아웃으로 취소된 직후 에디터가 `Samurai_Katana` 씬을 연 채 Play 모드였다. 로그상 그 사이 `BattleScene.unity`가 디스크에 다시 쓰였다(파일 시각 02:41:19, Editor.log에 재임포트 기록). QA는 씬을 열거나 저장하지 않았고 Play 진입도 하지 않았다 — 테스트 러너 취소 과정이나 다른 사용자 조작으로 보이나 원인은 확인하지 못했다. 시작 시점 BattleScene은 미저장(dirty) 상태였으므로 **그 변경이 저장됐는지/사라졌는지 확인해 달라.**
- 에디터가 다른 작업으로 Play 중이어서 플레이 검증(TC-10~14)은 진행하지 않았다.

## 수정 기록
- BUG-1 수정: `PatternActionEditorWindow.OnUndoRedo`가 콤보 여부와 열린 슬롯 종류가 어긋나면 `LoadFromPattern`으로 다시 연다(저장 전 표시는 `IsSynced` 비교라 재로드로 사라진다). 재검증 미실행.
