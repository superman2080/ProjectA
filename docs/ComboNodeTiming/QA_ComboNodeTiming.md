# QA_ComboNodeTiming

검증일: 2026-11-11 · 환경: Unity 6000.3.11f1 에디터(플레이 모드 아님), Pattern Studio › 3 동작
대상: `Combo_Stab_5 (8, 5, 3)`의 **사본**(`AssetDatabase.CopyAsset` → `QA_ComboNodeTiming_Copy.asset`), 콤보 아닌 패턴은 `Pattern(0, 4, 8)`의 사본. 검증 후 두 사본 모두 삭제했고 원본은 `impactOffset = 0`, 노드 1 `beats = 0`, dirty 아님을 확인했다.
리컴파일: 검증 도중 없음.

**검증 방식에 대한 주의** — IMGUI 버튼·FloatField를 마우스로 누르지 않았다(eval에서 클릭을 만들 수 없다). 대신 `PatternStudioWindow.Show(Page.Action, 사본)`으로 창을 띄운 뒤, 창이 그 칸에서 부르는 경로를 **같은 순서로 리플렉션으로 불렀다**: `Undo.RecordObject` → `EditorImpactOffset = 값` → `SetDirty` → `RefreshExchangePlacement`. 버튼 값은 `DrawComboImpactOffset`의 분기(편집 중 노드가 마지막이면 `player` 값, 아니면 저장값)를 같은 조건으로 계산했다. 박 칸은 `DrawBeatsField`의 클램프 식을 그대로 적용한 값을 `player.beats`에 넣고 `ApplyToPattern`을 불렀다. 창을 다시 그려 콘솔에 새 에러가 없음은 확인했으나, 화면 캡처는 다른 창이 가려 콤보 섹션을 눈으로 보지 못했다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| Step 1: 콤보 비마지막 노드 `박` 칸 | 완료 | `PatternActionEditorWindow.cs:2534-2537`(`comboBeats`), `:2572-2574`(안내 한 줄 "0 = 1박. 노드 간격보다 짧으면 남는 시간은 멈춰 선다.") |
| Step 2: `Impact Offset` 칸 · 버튼 · 리드 표시 · 경고 | 완료 | `PatternActionEditorWindow.cs:586`(토글 아래 호출), `:602-666`(`DrawComboImpactOffset`), `Pattern.cs:640-641`(`EditorImpactOffset`) |
| Step 3: eval 확인 | 완료(재확인함) | 아래 TC-01·TC-07. 단 Plan의 "박 2는 저장되나"는 칸을 거치지 않은 값이다 — 칸은 노드 1에서 0.75로 클램프한다(TC-08) |
| Step 4: 가이드 | 완료 | `docs/!Guides/Guide_ComboPattern.md:49-51` |
| 범위 밖 변경 | 없음(이 주제 한정) | 같은 diff의 `EditorEnsureComboLength`·노드 편집 코드는 docs/PatternNodeEdit 소관이라 대조하지 않았다 |

D3의 "칸 아래 경고 한 줄(임팩트 앵커가 같이 밀린다)"은 `offset > 0`일 때만 나온다(`:663-664`). Plan 문구는 조건을 적지 않았으나 0일 때 숨기는 것은 의미상 맞다고 본다(의견).

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 사본, 노드 0 편집 중, offset 0, BPM 120·간격 1박 | 버튼 경로 실행 후 런타임 `KeySlashPlayback.Resolve`(창의 `ComboInfo(2)`, `NodeRelTime(2)`) | 값 = (3.651 − 0.7333)/1 − 0.1 ≈ 2.818, 마지막 노드 0.733 → 4.5 ×1, ImpactAt = 0 (Plan D3) | Pass — 2.81767, From 0.7333, End 4.5, Speed 1, ImpactAt 0 |
| TC-02 | 경계 | TC-01 값 | 입력 0.05초 늦게(`now + 0.05`) Resolve | 늦은 만큼 앞이 잘린다(런타임 규칙 §1-1) | Pass — From 0.7833 (0.05초 × 1) |
| TC-03 | 정상 | TC-01 직후 | 타임라인 뷰 `comboPlayerViews`/`comboEnemyViews` 확인 | 노드 시각이 오프셋만큼 앞으로(Plan D3 "미리보기 자리를 다시 잡는다") | Pass — activeFrom −3.918 / −3.418 / −2.918 (offset 0일 때 −1.1 / −0.6 / −0.1) |
| TC-04 | 정상 | TC-01 직후 | `Undo.PerformUndo` → `PerformRedo` → `PerformUndo` | 오프셋 0 ↔ 2.818, Undo 그룹 이름 "Impact Offset" | Pass(값) — 0 / 2.81767 / 0. 단 타임라인 뷰는 안 따라온다 → BUG-1 |
| TC-05 | 정상 | 노드 2(마지막) 선택, Apply 전 `clipStart` 1.0·`speed` 1.2로 편집 | 버튼 분기 계산 + 버튼 경로 + 편집 값 Resolve | 편집 값 사용: (3.651 − 1.0)/1.2 − 0.1 = 2.109 (저장값이면 2.818) (Plan D3) | Pass — 2.10917, 분기 조건 참, Resolve From 1.0 ×1.2 ImpactAt 0, `IsSynced` false |
| TC-06 | 정상 | 노드 0·1·2 차례로 선택 | `comboBeats` 식 평가(플레이어·적 칸) | 노드 0·1 플레이어만 true, 노드 2·적 칸은 false (Plan D2) | Pass — node0 P=True E=False, node1 P=True E=False, node2 P=False E=False |
| TC-07 | 정상 | 노드 1, 미리보기 BPM 240·간격 2박 | 박 0 / 1 / 1.5 → 미리보기 배속, 1.5 Apply 후 런타임 | 박이 창을 넓혀 배속이 내려간다, Apply로 `comboVariants[1].clip.beats` 저장 (Plan D2) | Pass — 미리보기 2.933 / 2.933 / 1.956, 저장 1.5(SerializedObject 동일), 런타임 1.956, Apply 후 `IsSynced` true |
| TC-08 | 경계 | 노드 1, BPM 120 | 칸에 2 입력(클램프 식 적용) → Apply | 최대 박으로 클램프(`DrawBeatsField` 규칙) | Pass — 최대 0.75박, 0.75 저장, 런타임 1.75 → 1.956(빨라짐). 칸으로는 2를 못 넣는다(Plan Step 3 결과 문구와 다름, 정보) |
| TC-09 | 정상 | 박 편집 전/후 | `IsSynced`·`HasPendingEdits` | 편집하면 "저장 전", Apply하면 "저장됨" | Pass — false/true → Apply 후 true |
| TC-10 | 실패 | 콤보 아닌 패턴 사본 | 창에 열기 | 콤보 섹션·오프셋 칸·박 칸 없음(Plan D1) | Pass — `IsComboTarget` false, `player.isCombo` false, `DrawComboSlotSelector`는 `IsComboTarget`일 때만 불림(`:442-445`) |
| TC-11 | 경계 | offset −0.3 | 창 다시 그리기 | 경고 HelpBox, 콘솔 에러 없음 | 부분 — 콘솔 새 에러 없음. HelpBox는 화면으로 확인 못 함(정적: `:661-662` 조건 `offset < −0.1`) |
| TC-12 | 회귀 | — | 버튼 값이 음수가 되는 클립 | 0 아래로 안 내려감 | Pass(정적) — `Mathf.Max(…, 0f)` `:629` |
| TC-13 | 경계 | offset 0(원본 상태) | 잘림 표시 값과 런타임 비교 | 표시 = 실제 잘림 | Fail(Trivial) → BUG-3 |

판정 창: 모든 계산은 에디터 근사 `GoodWindowApprox` 0.1(= BattleScene 값)이다. 씬 플레이는 하지 않았다.

## 버그

### BUG-1: 오프셋을 Undo/Redo하면 값은 돌아오지만 타임라인의 다른 노드 자리가 옛 값에 남는다
- 심각도: Minor
- 재현율: 1/1
- 환경: Pattern Studio › 3 동작, 콤보 사본, BPM 120 · 간격 1박
- 재현 스텝: 1. 콤보 패턴을 열고 노드 0을 편집 칸으로 둔다. 2. `Impact Offset`을 1로 바꾼다(또는 `앞이 안 잘리게`). 3. Ctrl+Z.
- 기대 결과: 칸이 0으로 돌아오고 미리보기 자리도 offset 0 기준으로(Plan D3 "바뀌면 미리보기 자리를 다시 잡는다").
- 실제 결과: 칸 값은 0. 편집 중 노드(0)는 매 프레임 `PlaceEditedCombo`로 −1.1에 다시 놓이지만, 나머지 노드 뷰는 offset 1 자리(−2.1 / −1.6 / −1.1)에 남는다 → 노드 0 · 노드 2가 같은 −1.1에 시작하는 것으로 보인다. 다시 그리기 후에도 그대로였다.
- 증거: Undo 후 `player.activeFrom = −1.1`, `comboPlayerViews.activeFrom = −2.1, −1.6, −1.1`, `comboEnemyViews[2] = −0.38`.
- 추정 원인(코드 확인): 이 패널에 `Undo.undoRedoPerformed` 구독이 없다. 뷰는 `RefreshExchangePlacement`/`LoadFromPattern`에서만 다시 만든다(`:1028-1035`, `:1884`). BPM·간격을 건드리거나 노드를 바꾸면 복구된다.

### BUG-2: 콤보 노드 박 칸이 미리보기 BPM으로 저장값을 잘라 "저장 전"으로 만든다
- 심각도: Minor (합 칸에서 쓰던 `DrawBeatsField`의 기존 동작을 그대로 물려받은 것 — 이번 구현의 새 회귀는 아니다)
- 재현율: 1/1
- 환경: 위와 같음
- 재현 스텝: 1. 노드 1에서 미리보기 BPM 240 · 간격 2박으로 두고 박 1.5를 Apply한다. 2. 미리보기 BPM을 120으로 되돌린다. 3. 창을 한 번 다시 그린다.
- 기대 결과(의견): 박은 박 단위라 BPM과 무관하게 저장된 1.5가 남고 "저장됨" — 런타임 `KeySlashPlayback.Window`는 BPM 240 곡에서 1.5박을 그대로 쓴다.
- 실제 결과: 칸이 0.75로 바뀌고(`player.beats = 0.75`, 에셋 1.5) `IsSynced` false → "● 저장 전". 이대로 Apply하면 0.75가 저장된다. 같은 이유로 저장값이 미리보기 BPM의 최대 박보다 큰 콤보 노드는 열기만 해도 "저장 전"이 된다.
- 증거: `DrawBeatsField` `:2697-2698` — `actor.beats = Mathf.Clamp(beats, 0f, max)`가 매 그리기마다 돈다, `max`는 `previewBpm` 기준.
- 추정 원인: 위 줄(확인함). §6-2 라이브러리의 "최대 박으로 클램프"를 노드 칸에 그대로 쓴 결과.

### BUG-3: 잘림 표시가 저작 배속으로 계산돼 실제 잘림보다 크게 나온다(오프셋이 작을 때)
- 심각도: Trivial
- 재현율: 1/1 (계산)
- 환경: 원본 상태(offset 0), BPM 120
- 재현 스텝: 1. 오프셋 0인 `Combo_Stab_5` 계열 콤보를 연다. 2. 오프셋 칸 아래 줄을 읽는다.
- 기대 결과: 런타임 `Resolve`가 실제로 건너뛰는 길이.
- 실제 결과: 표시 `cut = (3.651 − 0.733) − 0.1 × 1 = 2.818`. 런타임은 창(1박 0.5초) > toImpact(0.1)라 배속을 2.12로 올려 From 3.439 → 실제 잘림 2.706(Research §1 실측과 같다).
- 증거: `:657` `cut`이 `speed`(저작 배속)를 쓴다. 런타임 `KeySlashPlayback.cs` anchored 분기의 `speed = max(base, (end − impact)/(window − toImpact))`.
- 추정 원인: 확인함. 버튼 값은 영향 없다 — 버튼 값에서는 toImpact(2.918) > 창이라 배속이 저작값 그대로다(TC-01).

## 의견(근거 없는 기대 · 참고)
- 버튼·표시가 `GoodWindowApprox` 0.1을 쓴다. Tutorial 씬(goodWindow 0.25)에서는 실제 리드가 0.15초 더 길어 잘림이 없고, 넘치는 만큼 임팩트 앞에서 정지 없이 더 일찍 시작한다. 툴 메시지에 가정한 0.1을 적어 두면 §5의 "가정한 숫자를 찍는다" 규율과 맞다.
- 박 칸 안내 "0 = 1박"인데 같은 줄 옆 최대가 0.75박(노드 1, BPM 120)이라 0이 최대보다 긴 값을 뜻한다. 클립이 1박보다 짧은 노드에서는 칸이 배속을 올리는 쪽으로만 쓸 수 있다는 것을 칸에서 바로 알기 어렵다(가이드 `:51`은 설명함).

## 확인하지 못한 것
- 실제 마우스 클릭으로 버튼·FloatField가 위 경로를 타는지(리플렉션으로 같은 순서만 재현).
- 콤보 섹션 HelpBox·안내 줄의 화면 표시.
- 플레이 모드(BattleScene)에서 오프셋 2.818 패턴을 실제 채보로 돌려 절단·카메라·히트스톱이 함께 밀리는지, 다음 패턴과 겹치는지. 이번 범위는 툴이라 실행하지 않았다.

## 수정 (메인)
- **BUG-1**: `PatternActionEditorWindow`가 `Undo.undoRedoPerformed`를 구독해(`OnEnable`/`OnDisable`) `RefreshExchangePlacement`로 타임라인 뷰를 다시 놓는다(`OnUndoRedo`).
- **BUG-2**: 콤보 노드 박 칸은 미리보기 BPM의 최대 박으로 자르지 않는다(넘는 값은 런타임이 저작 배속으로 바닥을 잡을 뿐). 옆 표시는 "N박 넘으면 저작 배속 @ BPM". 합·견제 칸은 예전대로 자른다.
- **BUG-3**: 잘림 표시를 런타임 `KeySlashPlayback.Resolve`(마지막 노드, 미리보기 노드 시각)의 `From − Start`로 잰다. 판정 창 가정값(0.1초)을 같은 줄에 찍는다(의견 1 반영).
- 의견 2: 안내 문구를 "0 = 1박. 재생이 노드 간격보다 짧으면 남는 시간은 멈춰 선다."로 바꿨다.

## 재검증 (BUG-1~3)
환경과 방식은 처음 검증과 같다: Unity 6000.3.11f1 에디터(플레이 모드 아님), `Combo_Stab_5 (8, 5, 3)` 사본, eval·리플렉션, BPM 120·간격 1박이 기본이고 판정 창은 근사 0.1이다. 시작 전 `PatternActionEditorWindow.OnUndoRedo`가 있는지, 패널 인스턴스가 `Undo.undoRedoPerformed`에 한 번 구독됐는지 확인했다(리컴파일 반영됨, 검증 도중 리컴파일은 없었다). 끝난 뒤 사본은 지웠고, 원본은 offset 0 · 노드 1 beats 0 · dirty 아님이다. 콘솔에 에러 0건.

| ID | 절차 | 기대 결과 | 실측 | 결과 |
|---|---|---|---|---|
| RE-BUG-1 | 노드 0을 편집 칸에 둔 채 오프셋을 0에서 1로 바꾼다(Undo 기록 → 값 → `RefreshExchangePlacement`) → `PerformUndo` → `PerformRedo` → `PerformUndo`. 매번 `comboPlayerViews`·`comboEnemyViews`의 `activeFrom`을 읽는다 | Undo/Redo마다 그때 오프셋 기준 자리 | 시작 −1.1/−0.6/−0.1 → 1로 바꾼 뒤 −2.1/−1.6/−1.1 → Undo 후 −1.1/−0.6/−0.1 → Redo 후 −2.1/−1.6/−1.1 → 다시 Undo 후 −1.1/−0.6/−0.1(적 뷰도 같이 바뀐다) | Pass |
| RE-BUG-2 | 노드 1에서 BPM 240·간격 2박으로 두고 박 1.5를 Apply → BPM 120·간격 1박으로 되돌린다 → 창을 다시 그린 뒤(두 eval 사이에 Repaint) 읽는다 | 칸 값 1.5 유지, `IsSynced` true | 칸 1.5, 에셋 1.5, `IsSynced` true, `HasPendingEdits` false. BPM 120 런타임 배속은 1.75(창 = min(0.75초, 다음 노트 0.5초) → 저작 배속이 바닥) | Pass |
| RE-BUG-3 | offset 0에서 새 표시 식(마지막 노드 `Resolve`의 `From − Start`)을 계산한다. 노드 0 편집(저장값 분기)과 노드 2 편집(편집 값 분기) 두 번 | 표시 cut = 런타임이 건너뛰는 길이 ≈ 2.706 | 두 분기 모두 cut 2.7054(런타임 From 3.4387, ×2.123). offset 2.818에서는 cut 0 → "잘리는 구간 없음" | Pass |

참고:
- RE-BUG-2의 "다시 그린 뒤"는 eval 사이 Repaint로 OnGUI가 돌았다고 본 것이다. 처음 검증 때 같은 방식으로 클램프가 실제로 일어났으므로 그리기는 도는 것으로 판단했다.
- 합·견제 칸이 여전히 클램프하는지는 이번에 실행하지 않았다(정적 확인만: 해당 줄이 `actor.isCombo ? Mathf.Max(beats, 0f) : Clamp(...)`).
- 표시 문구(판정 창 0.1 가정, 박 칸 옆 안내)는 화면으로 확인하지 못했다.
