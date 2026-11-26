# QA_DialogRestyle

검증 환경: Unity 6000.3.11f1 에디터 플레이(CLI `unity command eval_file` / `editor_play`·`editor_stop` / `capture_game_view`). 코드·씬·에셋 수정 없음, 씬 저장 없음(런타임 변경은 플레이 종료로 전부 소멸, 라이브러리 폰트 교체 테스트는 원복 확인).
판정 창: 이 QA는 대사 창이 대상이라 판정 윈도우와 무관(튜토리얼 씬은 0.10/0.25). 플레이 중 리컴파일 없음.
증거 캡처: `docs/DialogRestyle/QA_captures/` (ex_prompt · ex_rich · ex_long · ex_long5 · ex_long6 · tut_emph_punch · tut_mark · tut_closing).
유닛테스트: 이 작업은 순수 UI 변경이라 해당 asmdef 테스트 없음 — 미실행.

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 0 FontLibrary / FontRoleBinding / 툴 / 가이드 | 완료 | `UI/FontLibrary.cs`, `UI/FontRoleBinding.cs`, `UI/Editor/FontBindingTool.cs`, `04. Datas/Resources/FontLibrary.asset`, `docs/!Guides/Guide_Fonts.md`. 런타임 실측: Tutorial TMP 59 전부 바인딩 · Explore_Stage1(+CombatRig) 33 전부 바인딩, 라이브러리 폰트와 불일치 0. 직렬화 폰트 GUID는 HEAD 대비 변경 0(씬 7·프리팹 2 정적 비교). 프리팹 FocusRing 3/3 · KeyLane 3/3 · DialogBox 2/2 |
| 1 타자기 정리 | 완료 | `DialogUI.cs` `maxVisibleCharacters` + `textInfo.characterCount`, `CountVisibleChars` 삭제, `skipProgress`는 `[HideInInspector]` 필드만 유지(16행), 공개 API·`DialogData` 필드명 유지 |
| 2 DialogSpeakerStyle | 완료 | `UI/DialogSpeakerStyle.cs`, `04. Datas/Dialog/DialogSpeakerStyle.asset`. 오노 붉은색(255,74,104 시작) 확인 |
| 3 프리팹화 + 디자인 | 불일치 | `DialogBox.prefab` 존재, 세 씬 모두 인스턴스로 교체됨. 그러나 **Explore_Stage1 · Explore_GizmoTest의 인스턴스가 World Space Canvas 밑**이라 화면에 안 보인다(BUG-01) |
| 4 문서 | 완료 | 루트 `CLAUDE.md` 67~69행, `SequenceSystem/CLAUDE.md` 28행, `UI/CLAUDE.md` §4-1 |
| 5 QA | 이 문서 | |

범위 밖 변경: 발견 없음. (작업 시작 전부터 씬 7개 · 패턴 에셋이 `M` 상태였음 — 내가 저장한 것 아님.)

## 테스트 케이스
| ID | 분류 | 전제 | 절차 | 기대 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | Tutorial, 오토 끔 | 줄 완료 후 `DebugPressKey` 1회 | 다음 줄로 | Pass |
| TC-02 | 경계 | 타자 중, 줄 시작 +0.15s | `DebugPressKey` | 전문 채우기(줄 안 넘어감) | Pass (vis=N → ALL, 같은 줄) |
| TC-03 | 경계 | 줄 시작 +0.05s | `DebugPressKey` | 무시(타자 계속) | Pass (vis 계속 증가) |
| TC-04 | 경계 | 한 프레임에 4회 연타(줄 완료 상태) | `DebugPressKey` x4 같은 프레임 | 한 줄만 넘어감 | Pass (2번째 줄만 시작, 강조 줄 건너뛰지 않음) |
| TC-05 | 정상 | 마지막 줄(6번째) 완료 | 입력 | 닫힘 + 다음 스텝(Timeline 낙하) | Pass (idx 23->24, 알파 1->0 약 0.15s, 이후 idx 28 이상 진행) |
| TC-06 | 정상 | 타자 중/후 | nextMark 활성 로그 | 타자 중 숨김, 끝나면 표시 | Pass (스크린샷 tut_mark) |
| TC-07 | 정상 | 강조 줄 2·4 | 로그 + 캡처 | 펀치(1.10->1.0, 약 0.12s), 화자색->흰색 0.4s, 효과음+Impulse 1회 | Pass (listeners = Impulse.GenerateImpulse + AudioSource.Play, 카메라 최대 편차 0.23, 줄당 1회 발화, tut_emph_punch) |
| TC-08 | 정상 | 열고 닫기 | 알파 로그 | 0->1 페이드+상승, 닫을 때 1->0 | Pass (0.00->0.55->1.00 / 0.85->0.00) |
| TC-09 | 정상 | 대화음 | SetDialog(오노) 중 짧은 클립 AudioSource 샘플링 | 글자마다(2글자 간격) 소리 | Pass (voices 표: 오노=Voice_Ono, 경호원=Voice_Guard, 재생 8회+ 확인) |
| TC-10 | 경계 | 리치 텍스트 `<color>` `<b>` `<i>` `<size>` | SetDialog 직접 | 태그가 글자로 안 보이고 서식 적용 | Pass (ex_rich) |
| TC-11 | 경계 | 3줄 줄바꿈(192자) | SetDialog | 띠 안에 수용 | Pass (preferredHeight 184 / 글자 영역 200, ex_long) |
| TC-12 | 경계 | 5줄(349자) | SetDialog | 띠 안에 수용 | Fail -> BUG-03 (ex_long6) |
| TC-13 | 정상 | Explore_Stage1, 프롬프트 | `ShowPrompt` | 이름표 숨김, 띠만 표시 | 상태 Pass(plate=False) / 화면 Fail -> BUG-01 |
| TC-14 | 정상 | 프롬프트 중 SetDialog | 대사 -> 이름 없는 줄 -> 종료 | 대사가 가리고 끝나면 프롬프트 복귀, 이름표 줄마다 on/off | Pass (상태 로그) |
| TC-15 | 정상 | 프롬프트 복귀 후 `HidePrompt` | | 닫힘 | Pass |
| TC-16 | 정상 | 전 씬 폰트 | 직렬화 GUID HEAD 비교 + 런타임 전수 | 폰트 변경 없음 | Pass |
| TC-17 | 정상 | 라이브러리 DialogName/Body 폰트 임시 교체 | `FontRoleBinding.Apply()` | 해당 역할만 바뀜, 원복 시 복귀 | Pass (Name만 mplus로, Script 미변경 -> Body 교체 시 Script 변경, 머티리얼도 mplus 기본으로 교체, 원복 후 NotoSansKR + 원래 머티리얼) |
| TC-18 | 정상 | 튜토리얼 오토 전체 | 플레이 시작 후 대기 | Explore_Stage1 로드 | Pass (t≈65s 로드) |
| TC-19 | 회귀 | 전 구간 콘솔 | warn+ 필터 | DialogUI·폰트 관련 경고/에러 없음 | Pass (남은 경고는 기존 BeatClip/ClipAlignment/MusicPlayer/Pattern 류) |
| TC-20 | 정상 | BattleScene / KeySlashTest / SongSelect / CombatRig 런타임 폰트 | | | 미실행(정적 확인만: BattleScene 3/3, KeySlashTest 3/3 바인딩, 나머지 TMP 0. CombatRig은 Explore 플레이에 가산 로드돼 런타임 확인됨) |

## 버그

### BUG-01: Explore_Stage1 / Explore_GizmoTest의 DialogBox가 World Space Canvas 밑이라 대사 · 재도전 프롬프트가 화면에 안 보인다
- 심각도: Major (Explore 씬의 대사 창 기능 자체가 안 보임)
- 재현율: 3/3회 (Explore_Stage1 플레이 중 캡처, 정적 YAML 확인 2씬)
- 환경: `Explore_Stage1`(튜토리얼 오토에서 로드된 상태), 오토/디버그 설정 무관
- 재현 스텝: 1. Tutorial 플레이, 끝나 Explore_Stage1이 로드될 때까지 대기. 2. `DialogUI.Instance.ShowPrompt("테스트")` 호출(또는 `SetDialog`). 3. Game 뷰 캡처.
- 기대 결과: 화면 아래 먹 띠에 프롬프트/대사가 보인다(Plan Step 3, 중점 4).
- 실제 결과: `dialog.activeSelf=true`, alpha=1인데 화면에 아무것도 없음(`docs/DialogRestyle/QA_captures/ex_prompt.png`). DialogBox 부모 Canvas가 `renderMode=WorldSpace`, 크기 100x100, 스케일 1이고 띠가 3200 x 340 m. 같은 DialogBox를 런타임에 Overlay Canvas로 옮기면 정상 표시(ex_rich).
- 증거: `Explore_Stage1.unity` / `Explore_GizmoTest.unity`의 DialogBox 부모 Canvas `m_RenderMode: 2`, `Tutorial.unity`는 0. HEAD의 옛 `Dialog`도 같은 World Space Canvas 밑이었음(구조는 기존부터, 이번 교체에서 안 고쳐짐 — 옛 대사 창이 이 씬에서 보였는지는 확인 불가).
- 추정 원인: 인스턴스를 씬의 두 Canvas 중 World Space 쪽(자식 1개)에 넣음. ScreenSpaceOverlay "Canvas"(자식 7개)로 옮겨야 함. 추측.

### BUG-02: 새 줄 시작 첫 프레임에 넘김 표시가 1프레임 남아 깜빡인다
- 심각도: Trivial
- 재현율: 줄이 바뀔 때마다(오토 로그에서 5/5회)
- 환경: Tutorial, 오토
- 재현 스텝: 1. 튜토리얼 오노 대화를 진행하며 `nextMark.activeSelf`를 프레임마다 로그.
- 기대 결과: 타자 중에는 넘김 표시 숨김(Plan Step 3).
- 실제 결과: 줄이 바뀐 프레임에 `typing=True`인데 `mark=True`, 다음 프레임에 False. `BeginLine`이 표시를 끄지 않고 `Update`의 `TickNextMark`가 끈다. `DialogStep`/`Advance`가 `DialogUI.Update`보다 뒤에 불리면 그 프레임이 그대로 그려진다.
- 증거: 로그 예 `t=22.83 line=빌린 거라 ty=True mark=True` -> 다음 프레임 `mark=False`. 코드 `DialogUI.cs` `BeginLine`.
- 추정 원인: 위와 같음(코드 확인).

### BUG-03: 5줄 이상 긴 대사가 띠 밖으로 넘친다
- 심각도: Minor (실제 튜토리얼 대사는 1~2줄이라 영향은 저작 한도)
- 재현율: 2/2회
- 환경: Explore_Stage1(DialogBox를 Overlay로 임시 이동), 런타임 `SetDialog` 직접
- 재현 스텝: 1. 349자(5줄)짜리 `script`로 `SetDialog`. 2. 캡처.
- 기대 결과: 줄바꿈이 깨지지 않고 띠 안에 있다.
- 실제 결과: 3줄(192자)까지는 정상. 5줄은 글자 영역(높이 200)을 넘어 아래로 자라(`overflowMode=Overflow`, preferredHeight 311) 마지막 줄이 화면 아래 가장자리에 걸린다. 오른쪽 아래 넘김 표시가 3번째 줄 끝 글자와 겹침(ex_long6). 4줄은 미확인.
- 증거: `QA_captures/ex_long6.png`.
- 추정 원인: 글자 영역 고정 높이 + Overflow(코드 확인).

## 의견 (근거 없는 기대)
- 의견-1: 띠가 먹 붓 질감이라 가장자리가 투명한데, 밝은 바닥(Explore 나무 바닥) 위에서는 윗줄 글자 대비가 약하다(ex_long). 튜토리얼처럼 어두운 배경에서는 문제 없음.
- 의견-2: 줄 시작 1프레임 깜빡임은 `BeginLine`에서 `nextMark.SetActive(false)`를 같이 부르면 사라질 것.

## 못 확인한 것
- 실제 키보드(`InputHandler`) 입력과 UI 버튼 클릭 경로 — `DebugPressKey`(HandleKey)와 `Advance()` 직접 호출만 사용.
- BattleScene · KeySlashTest · SongSelect 런타임 폰트 렌더(정적 바인딩 개수만 확인).
- 4줄 대사, 1줄에서 줄바꿈 없는 매우 긴 단어.
- 첫 줄 오토 때 무입력으로 마지막 줄 뒤 대기(자동 닫힘 없음) 상태 시간 제한 없음 — 의도로 판단, 미검증.
- 테스트 중 내 에디터 훅(EditorApplication.update 람다)이 씬 전환 후 콘솔에 MissingReference/NullReference를 다수 남김 — QA 도구 잔재이며 게임 코드 에러 아님(스택이 `PipelineEvaluation`).

## 재검증 결과 (BUG-01 · 02 · 03 수정 후)
환경: `Explore_Stage1`(튜토리얼 오토로 로드), 에디터 플레이, 씬 저장 없음, 요청에 따라 범위 축소 후 확인한 것만 적는다. 기록: `docs/DialogActors/QA_captures/_runB_log.txt`.

| 버그 | 결과 | 근거 |
|---|---|---|
| BUG-01 탐색 씬에서 안 보임 | 수정 확인 | DialogBox 부모 `DialogCanvas`가 ScreenSpaceOverlay · sort 10. `ShowPrompt` 캡처 `QA_captures/re_prompt.png`에서 띠와 글자가 보인다. `SetDialog` 캡처 `QA_captures/re_long4.png`(이름표 + 본문 + 넘김 표시)도 보인다. 대사가 끝나면 프롬프트 텍스트가 돌아오는 것도 로그로 확인 |
| BUG-02 줄 바뀐 첫 프레임 넘김 표시 | 수정 확인 | 줄 1 완료 상태(mark=True)에서 `Advance()` 직후 같은 호출 안에서 `mark=False`, typing=True, 다음 프레임도 False |
| BUG-03 긴 대사가 띠 밖으로 넘침 | 수정 확인(조건부) | 396자(예전 기준 5줄 이상): 4줄, 글자 38.8, 텍스트 높이 199.95 / 영역 200 — 띠 안, 넘김 표시와 안 겹침(`re_long4.png`). 504자는 글자가 아주 작아지고 마지막에 말줄임(…)으로 잘린다(관찰, 캡처 파일은 남기지 않음) — 의도된 한계로 보이나 저작 한도는 문서화 필요(의견) |

새 버그 없음. 의견: 프롬프트 한 줄은 밝은 나무 바닥 위에서 글자가 작고 대비가 약하다(`re_prompt.png`, 의견-1과 같은 건).
HidePrompt 뒤 페이드 완료까지는 확인하지 않았다(생략).
