# QA_PatternNodeEdit

- 검증일: 2026-11-11 · Unity 6000.3.11f1 · 에디터 연결: `unity-editor-mcp` 정상(`UnityMCP` 서버는 연결 실패 — 대체 경로로 진행)
- 대상: `Plan_PatternNodeEdit.md` Step 1~6
- 씬·플레이 모드: 해당 없음(에디터 툴 기능). 플레이 모드 진입 없음, 리컴파일 없음.
- 시험 자산: 실제 에셋을 `Assets/__QA_NodeEdit/`로 복사해 시험하고 끝난 뒤 폴더째 삭제했다. 원본 `Pattern(1, 4, 7)` · `Combo_Stab_5 (8, 5, 3)`은 손대지 않았다(`git status` 시작 시점과 동일 확인).
- GUI 조작 한계: `EditorWindow.SendEvent`로 보낸 마우스 이벤트가 칩 버튼에 먹지 않아(좌표는 캡처로 확인) **클릭 동작은 창이 부르는 것과 같은 함수(`PatternNodeEditing.Edit` → 패널 `OnContextPatternEdited`)를 리플렉션으로 같은 순서로 불러 확인했다.** 확인 창(`DisplayDialog`)은 모달이라 띄우지 않았고 문구는 코드로, 개수는 `CountChartUses`로 확인했다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| D1 상단 바 `노드 편집` 토글 + 칩 줄, 모든 단계 공통 | 완료 | `PatternStudioWindow.cs:171-182`(토글 · DrawRow 호출), 캡처로 칩 줄 확인 |
| D1 연타는 키 팝업만 | 완료 | `Pattern.EditorCanAddNode/RemoveNode`가 `isMash`면 false, `PatternNodeEditing.cs` DisabledScope |
| D2 키 바꾸기 · 끝에 추가(직전 키) · 삭제(최소 2) | 완료 | `PatternNodeEditing.DrawRow`, `Pattern.cs` `EditorCanRemoveNode` |
| D3 묶인 리스트 맞추기 한 곳 | 완료 | `Pattern.cs` `EditorAddNode`/`EditorRemoveNode` — 표 그대로(아래 TC) |
| D3 Undo 한 번으로 묶음 | 완료 | `PatternNodeEditing.Edit`의 `Undo.RecordObject` 1회 |
| D4 채보 역참조 확인 창(노드 수 변경만) | 완료 | `ConfirmCountChange`/`CountChartUses`, 키 변경 경로는 확인 없음 |
| D5 지운 노드 큐 −1 + 확인 창 개수 + 콘솔 로그 | 완료 | `ConfirmRemove`, `EditorRemoveNode` 반환값, `Debug.Log(..., pattern)` |
| D6 이름 맞추기(편집 전 규칙 유지 · 아니면 그대로 · GUID 유지 · 콘솔) | 완료(결함 2건, BUG-2·3) | `PatternNodeEditing.RenameToNodes` |
| D6 `ComboFinder.KeysText`가 공용 함수 사용 | 완료 | `ComboFinder.cs:44` → `JoinNumbers`, 출력 `"8, 5, 3"` 동일 |
| D7 자동 생성 콤보 경고 | 완료 | `IsGeneratedCombo`(.meta userData + HasCombo) |
| Step 4 편집 뒤 열린 패널 다시 읽기 | 완료 | `StudioPanel.OnContextPatternEdited`, `PatternActionEditorWindow.cs:46` |
| (호출자 요구) 저장 안 된 패널이면 차단 | **불일치** — `3 동작` 패널은 차단 대상이 안 된다(BUG-1) | `UnsavedPanelReason`은 `hasUnsavedChanges`만 보는데 `PatternActionEditorWindow`는 그 값을 한 번도 세우지 않는다 |
| Step 6 Guide · CLAUDE.md §17 | 완료 | `Guide_PatternStudio.md` "노드 키 편집" 단락, `CLAUDE.md` §17 한 줄 |
| 범위 밖 변경 | `PatternActionEditorWindow.LoadFromPattern`에 콤보 칸 보충(`EditorEnsureComboLength`) 추가 — Plan 표에는 없으나 D3 추가 경로의 보조라 범위 안으로 본다 | `PatternActionEditorWindow.cs:1679-1685` |

## 테스트 케이스
노드 데이터 마커: 합 `beats` 플레이어 10/11 · 적 20/21, 거리 커브 상수 100/101/102, 큐 nodeIndex 0/1/2(3노드 일반 패턴 복사본).

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 3노드(합 2칸·커브 3칸·큐 0/1/2) | `EditorRemoveNode(1)` | 노드 1,7 · 합 [10]/[20] · 커브 100,102 · 큐 0,−1,1 · 반환 1 (D3·D5) | Pass |
| TC-02 | 경계 | 동일 | `EditorRemoveNode(0)` | 노드 4,7 · 합 [11] · 커브 101,102 · 큐 −1,0,1 | Pass |
| TC-03 | 경계 | 동일 | `EditorRemoveNode(2)`(마지막) | 합은 원소 min(2,1)=1 삭제 → [10] · 커브 100,101 · 큐 0,1,−1 | Pass |
| TC-04 | 실패 | 동일 | `EditorRemoveNode(5)` · `(-1)` | 아무것도 안 바뀜, 반환 0 | Pass |
| TC-05 | 경계 | 2노드가 된 패턴 | `EditorCanRemoveNode` · `EditorRemoveNode(0)` | false · 변경 없음(MinNodeCount) | Pass |
| TC-06 | 정상 | 3노드 일반(합 2칸) | `EditorAddNode(7)` | 노드 4개 · 합 3칸 · 커브 3칸 그대로 · 콤보 0 그대로 | Pass |
| TC-07 | 정상 | 3노드 콤보 + comboAllCuts 2장 | `EditorAddNode(2)` | 변주 4칸 · comboAllCuts 0 · 합 0 그대로 | Pass |
| TC-08 | 정상 | 4노드 콤보 + comboAllCuts 2장 | `EditorRemoveNode(1)` | 변주 3칸(원소 1 삭제) · comboAllCuts 0 | Pass(변주 클립이 비어 있어 원소 동일성은 약하게만 확인) |
| TC-09 | 경계 | 일반 | `EditorSetNodeKey(0,12)` · `(1,-3)` · `(9,3)` | 8로 · 0으로 클램프 · 범위 밖 노드 무시 | Pass |
| TC-10 | 실패 | 연타 `PatternMash(Stage1Enemy, 20Hit)` | `EditorCanAddNode/RemoveNode` | 둘 다 false | Pass |
| TC-11 | 정상 | `Pattern(1, 4, 7)` 복사본 | 노드 1 삭제 → 노드 0 키 변경 | `Pattern(1, 7)` → `Pattern(3, 7)`(0부터 규칙) | Pass |
| TC-12 | 정상 | `Combo_Stab_5 (8, 5, 3)` 복사본 | 키 1(인덱스 0) 추가 | `Combo_Stab_5 (8, 5, 3, 1)`(1부터 규칙), userData 유지 | Pass |
| TC-13 | 정상 | `MyPattern` · `Odd(9, 9)` | 노드 삭제 | 이름 그대로 | Pass |
| TC-14 | 경계 | `A(1, 4, 7)`과 `A(1, 7)`이 같은 폴더 | `A(1, 4, 7)` 노드 1 삭제 → 이어서 키 변경 | 이름이 키 나열을 계속 따라감 | **Fail** — BUG-3 |
| TC-15 | 회귀 | 편집 후 | `Undo.PerformUndo()` | 노드·합·커브·큐가 한 번에 복원 | Pass(데이터) |
| TC-16 | 회귀 | TC-15 직후 | 이름 · 이후 편집 | 파일 이름과 오브젝트 이름이 일치, 이후 편집에서 이름이 다시 따라감 | **Fail** — BUG-2 |
| TC-17 | 정상 | 실제 `Pattern(1, 4, 7)` | `CountChartUses` | 채보 3 · 엔트리 12 | Pass |
| TC-18 | 정상 | 채보 0개 복사본 | `CountChartUses` | 0/0 → 노드 추가·큐 없는 삭제는 확인 창 없이 진행 | Pass(코드 경로) |
| TC-19 | 정상 | — | 확인 창 문구(코드) | Plan D4 문구와 일치, 큐가 있으면 "노드 N을 가리키는 이펙트 큐 K개는 '모든 노드'(-1)로 바뀝니다." 추가 | Pass(정적) · 실제 창 미실행 |
| TC-20 | 정상 | userData 없는 콤보 / 있는 콤보 | `IsGeneratedCombo` | false / true | Pass |
| TC-21 | 정상 | Studio 창(1920px 도킹), `G(…)` 복사본, `노드 편집` 켬 | 캡처 | 상단 바 아래 칩 한 줄(노드 i · 키 팝업 · ×, 끝 +), 아래 사이드바·패널과 겹치지 않음(toolbar 21px × 2 = 42 < top 52) | Pass |
| TC-22 | 정상 | `3 동작` 패널 열림 | 노드 삭제 → `OnContextPatternEdited` | 패널 nodeCurves 4 → 2로 다시 읽음 | Pass |
| TC-23 | 회귀 | TC-22 직후 | Undo | 패널이 4칸으로 다시 읽음 | Pass |
| TC-24 | 실패 | `5 이펙트` 등 `hasUnsavedChanges = true` 패널 | `UnsavedPanelReason` | 차단 문구 반환 | Pass |
| TC-25 | 실패 | `3 동작`에서 Apply 안 한 변경(거리 보정 0.77) | 키 변경 → 패널 다시 읽기 | 편집이 차단되거나 변경이 보존 | **Fail** — BUG-1 |
| TC-26 | 정상 | 칩 × / + / 키 팝업 실제 마우스 클릭 | 클릭 | 각 편집 실행 | 미실행(이벤트 주입 실패, 아래 메모) |

## 버그

### BUG-1: `3 동작`의 Apply 안 한 편집이 노드 편집 한 번에 말없이 버려진다
- 심각도: Major(저작 데이터 손실 · 호출자가 명시한 "저장 안 된 패널이면 차단" 위반)
- 재현율: 1/1
- 환경: Pattern Studio, 패턴 아무거나(복사본 `G(1, 4, 7, 7)`), `3 동작` 단계
- 재현 스텝: 1. `Tools/Pattern Studio`에서 패턴을 고르고 `3 동작`을 연다. 2. 거리 보정 값이나 마크(Start/Impact/End)를 바꾸고 Apply는 누르지 않는다. 3. 상단 `노드 편집`을 켜고 아무 노드의 키 팝업을 바꾼다.
- 기대 결과: 편집이 막히고 "열린 단계에 저장하지 않은 변경이 있습니다…"가 뜬다(`StudioPanel.OnContextPatternEdited` 주석 "창은 저장 안 된 변경이 있는 패널이 있으면 편집을 막으므로, 여기서 버릴 편집은 없다", Guide "열린 단계에 저장하지 않은 변경이 있으면 편집이 막힌다").
- 실제 결과: 차단 없이 편집이 실행되고 `LoadFromPattern`이 패널 상태를 덮어 바꾼 값이 사라진다(실측: 거리 보정 0.77 → 0, `hasUnsavedChanges = False`, `UnsavedPanelReason = null`).
- 증거: `Assets/02. Scripts/Character/Editor/PatternActionEditorWindow.cs`에 `hasUnsavedChanges` 대입이 0개(`grep`). 그 값을 세우는 패널은 `PatternEffectWindow.cs:447` 하나뿐.
- 추정 원인(확인): `UnsavedPanelReason`이 `hasUnsavedChanges`만 보는데, `3 동작` 패널은 Apply 방식으로 저장하면서 그 플래그를 관리하지 않는다.

### BUG-2: 노드 편집을 Undo하면 오브젝트 이름이 되돌아가 파일 이름과 어긋나고, 이후 이름 맞추기가 영영 멈춘다
- 심각도: Minor
- 재현율: 2/2
- 환경: Pattern Studio, 이름 끝이 노드 나열인 패턴(복사본 `U(1, 4, 7)`, `G(1, 4, 7, 7)`)
- 재현 스텝: 1. `노드 편집`에서 노드 1을 삭제한다(파일 `U(1, 7).asset`으로 바뀜). 2. Ctrl+Z. 3. 아무 노드의 키를 바꾼다.
- 기대 결과: D6은 "이름 변경은 Undo되지 않는다"만 허용한다 — 파일 이름과 오브젝트 이름은 일치해야 하고(Unity 규칙), 다음 편집에서 이름이 다시 키 나열을 따라가야 한다(의견: D6 취지).
- 실제 결과: Undo가 `m_Name`을 `U(1, 4, 7)`로 되돌려 파일 `U(1, 7).asset`과 어긋나고, 다음 저장에서 경고 `Main Object Name 'U(1, 4, 7)' does not match filename 'U(1, 7)'`. 이후 편집은 파일 이름(`1, 7`)이 편집 전 나열(`1, 4, 7`)과 안 맞아 이름 변경을 건너뛴다(`G` 사례: 키 5,4,7,7인데 파일 `G(1, 7, 7)`).
- 증거: 콘솔 경고(스택 `PatternNodeEditing.Edit` → `AssetDatabase.SaveAssetIfDirty`), `PatternNodeEditing.cs` `RenameToNodes`.
- 추정 원인(확인): `Undo.RecordObject`가 `RenameAsset` 전에 찍혀 그 기록에 옛 `m_Name`이 들어 있다.

### BUG-3: 바뀔 이름이 이미 있으면 ` 1`이 붙고 그 뒤로 이름 맞추기가 멈춘다
- 심각도: Trivial
- 재현율: 1/1
- 환경: 같은 폴더에 `A(1, 4, 7)`과 `A(1, 7)`
- 재현 스텝: 1. `A(1, 4, 7)`에서 노드 1 삭제. 2. 노드 0 키 변경.
- 기대 결과: 의견 — 충돌 시 이름을 건너뛰거나 경고, 혹은 이후에도 나열을 따라가야 한다.
- 실제 결과: 1단계 → `A(1, 7) 1.asset`(`GenerateUniqueAssetPath`). 2단계 → 정규식이 `)$`로 끝나야 해서 매칭 실패, 이름 그대로(키는 2,7). 콤보는 같은 키 나열의 콤보가 이미 있으면 그대로 일어난다.
- 증거: `PatternNodeEditing.cs` `TrailingList = \(([\d,\s]+)\)$`, `GenerateUniqueAssetPath`.

## 메모
- 첫 캡처 직후 콘솔에 `[PatternNodeEdit] 이름 변경: G(1, 4, 7) → G(1, 4, 7, 7)`(스택 `DrawRow` + 버튼 경로)이 한 번 찍혔다. 내가 보낸 클릭이 아니고, 창을 옮긴 뒤 실제 OS 마우스가 `+` 위에 있었던 것으로 보인다. 같은 조건을 다시 만들었을 때 재현되지 않아(0/2) 버그로 올리지 않는다. 확인 창이 없는 패턴(채보 0개)은 `+` 한 번에 곧바로 노드가 늘고 저장·이름 변경까지 끝난다는 점은 사실이다.
- TC-26(실제 클릭)은 미실행. 칩 좌표(× x≈392, + x≈418, 행 y≈25~42)는 캡처로 확인했으나 `SendEvent` 마우스 이벤트가 반영되지 않았다.
- 호출자 이전 eval 로그에 `Pattern(1, 4, 7) → Pattern(1, 4, 0)`, `Combo_HardAttk (4, 2) → (4, 9)`가 있으나 실제 에셋 이름은 원래대로다(`git status`·폴더 확인).

## 수정 (메인)
- **BUG-1 수정**: `StudioPanel.HasPendingEdits`(기본 `hasUnsavedChanges`)를 두고 동작 패널이 `!IsSynced()`로 재정의했다. 창의 차단은 이것을 본다. 묻는 시점은 버튼을 누른 순간뿐이다(`DrawRow`가 이유를 `Func<string>`으로 받는다). 확인: 거리 보정을 바꾼 뒤 `HasPendingEdits` false → true.
- **BUG-2 수정**: `Undo.undoRedoPerformed`에서 마지막으로 이름을 바꾼 패턴의 파일 이름을 오브젝트 이름에 다시 맞춘다. 확인: 편집 → Undo에서 파일·오브젝트 이름이 함께 `U(1, 4, 7)`, Redo에서 함께 `U(2, 7)`.
- **BUG-3 수정**: 이름 정규식이 `GenerateUniqueAssetPath`가 붙인 끝 숫자(` 1`)를 허용한다. 확인: `U(1, 7) 1` → 다음 키 편집에서 `U(2, 7)`.
- 재검증은 에디터 eval로 했다(복사본, 끝난 뒤 삭제).
