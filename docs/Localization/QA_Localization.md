[대외비] 외부 배포 금지

# QA_Localization

- 대상: `docs/Localization/Plan_Localization.md`(+ `docs/FaxDocument/Plan_FaxDocument.md` H절), 규칙 `UI/CLAUDE.md` §4-2
- 환경: Unity 6000.3.11f1, 에디터 연결(Unity CLI), Localization 1.5.14. 플레이 씬 = `Tutorial` · `Explore_Tutorial`(오토플레이 연쇄로 진입) · `Explore_Stage1`. 이 PC `Settings.Language` = `ko`.
- 방법: 플레이 중 EditorApplication.update 폴러로 대사창 · 바크 · 문서 · 활성 vcam을 변화 시점마다 기록(`Time.time` 포함), `capture_game_view --source screen`으로 캡처, run_script로 런타임 언어 전환 · 상태 조회. 판정 창은 이번 범위와 무관(입력 판정 미사용).
- 이미 사용자가 확인한 것(테이블 186칸 완전성, DocumentView · 대사 1줄의 ko/en/ja 캡처)은 재검증하지 않았다.
- 정리: `Settings.Language` = `ko`로 복원 확인, 씬 파일 8개 md5 전후 동일(저장 안 함, Tutorial은 시작 때부터 isDirty), 임시 캡처 · 스크립트 삭제.

## 요약
- 버그 2건(Major 1 · Minor 1), 의견 3건. 콘솔에 Localization 계열 오류 · 경고 0건.
- **BUG-1(Major)**: 비활성이던 TMP 텍스트는 언어를 바꿔도 폰트가 안 바뀐다 — 대사창은 다음에 뜰 때 이전 언어 폰트로 찍혀 한글이 속 빈 글자로 나온다.

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 1 패키지 · 로케일 · 시작 사슬 · `LanguageCode` · 이 PC ko | 완료 | `Localization/GameProgressLocaleSelector.cs`, `GameProgress.cs:94-111`, `Assets/Localization/LocalizationSettings.asset:196-201`(선택기 순서 GameProgress → Specific en). 플레이: `Settings.Language` 삭제 후 시작 → `LOCALE=en prefs=none` |
| 2 테이블 4개 · Speakers | 완료 | `Assets/Localization/Tables/{Dialogue,Speakers,Documents,UI}*`. 탐색 튜토리얼 키는 `et_ogata.01` 식(Plan 예시 `{씬}.{시퀀스}.{번호}`와 접두가 다름 — 경미, 동작 무관) |
| 3 화자 ID | 완료 | `DialogSpeakerStyle` · `DialogVoiceTable` 에셋 4항목 모두 ID, Tutorial 씬 `speaker: ono/guard` · 샷 `ono/ono/kira`, Explore_Tutorial `ogata/kira`. 구 한글 이름 잔존 grep 0건. 오가타 초상 없음은 HEAD와 동일 |
| 4 `LocalizedString`화 | 완료 | `DialogData.line`, `CombatBarkEntry.cs:33-34`, `HighlightStep.captionText`, `Encounter.retryText`(Explore_Stage1.unity:743). 하이라이트 설명은 원래 비어 있어 키 0개 |
| 5 DocumentContent · Doc_FaxSheet · 종이 6개 · 지령 에셋 | 완료 | 조회로 6개 인스턴스 확인(Tutorial 4: Office/FaxPaper, Garage/HandFax, 문서 UI 반쪽 2 / Explore_Tutorial 2). `Doc_ExploreTutorial_Order.asset` 존재. DepthBacker는 두 씬 모두 있음 |
| 6 FontLibrary 로케일 · FontRoleBinding | **불일치** | 로케일 항목은 있으나 `FontRoleBinding.cs:20` 구독이 OnEnable뿐이고 OnEnable에서 `Apply()`를 안 한다 → BUG-1 |
| 7 정적 라벨 | 완료(대상 0) | 의도된 비움 |
| 8 en · ja 초안 · 완전성 검사 · 의사 로케일 | 부분 | 검사 메뉴 있음(`Localization/Editor/LocalizationTableCheck.cs`). 의사 로케일은 Plan 구현 메모대로 미구현(의도) |
| 9 캡처 · 가이드 · CLAUDE.md | 완료 | `docs/!Guides/Guide_Localization.md`, `UI/CLAUDE.md` §4-2 |
| I Addressables 빌드 켬 | 완료 | `AddressableAssetSettings.asset:61 m_BuildAddressablesWithPlayerBuild: 1`(실제 플레이어 빌드는 미실행) |

## 테스트 케이스
| ID | 분류 | 전제 | 절차 | 기대 | 결과 |
|---|---|---|---|---|---|
| T1 | 정상 | Tutorial, ko, 오토플레이 | 플레이 시작 후 시퀀스 끝까지 | 대사 · 이름표가 테이블 ko 값, 화자별 이름표 색 | Pass. 경호원 `B8B8C0` · 오노 `FF3B5C` · 키라 `DB2938`, t=20.45~93.17 |
| T2 | 정상 | 〃 | 바크 3개 확인 | 화자 있는 2개는 이름 표시, 안내 바크는 이름 없음 | Pass. t=40.0 「경호원 …누구냐.」, t=41.0 「오노 뭐, 뭐 해! 막아!」, t=94.85 안내 바크(화자 칸 빈 문자열) |
| T3 | 회귀 | 〃 | 대사 줄마다 활성 vcam 기록 | `DialogShotSwitcher`가 ID로 샷 전환 | Pass. 오노 줄 → `Cam_Plea_KiraOTS`, 키라 줄 → `Cam_Plea_OnoOTS`, 표정 줄 → `Cam_Plea_OnoClose`, 대화 끝 → `Cam_ShoulderBack`(t=76.27~94.5) |
| T4 | 회귀 | 〃 | `DialogUI`로 ono/guard/ono/kira/ono 줄을 이어 넣고 `Actor_Ono` 애니 상태 샘플(프레임 단위, 파일 기록) | 오노 줄에 제스처, 남의 줄엔 Idle | Pass. ono → `GestureA`/`GestureB`(0.26~0.31s 뒤 진입), guard → Idle. `Actor_TalkGuard`는 그 구간 비활성이라 관찰 불가 |
| T5 | 회귀 | 〃 | 화자 ID별 초상 · 목소리 조회 | 키라 · 오노 · 경호원 초상, 오가타 없음, 목소리 4종 | Pass(청취 미실행, `Resolve` 결과만: Voice_Kira/Ono/Ogata/Guard) |
| T6 | 실패 | 〃 | 구 한글 ID(`키라`) · 빈 화자 | 구 이름은 폴백 | Pass이나 의견 O1 |
| T7 | 정상 | Tutorial | 문서 UI 표시 → 언어 전환(ko→en→ja, 표시 중) → 찢기 | 문면이 즉시 바뀜, 두부 · 속 빈 글자 없음 | Pass. 시퀀스 중 ko 문면 t=14.8~16.9, en/ja 캡처 정상, 찢기 후 사라짐(찢김 도중 프레임은 미캡처) |
| T8 | 정상 | Explore_Tutorial | `Run_Ogata` 재생 | 오가타 · 키라 줄 14개, 이름표 · 샷 전환 | Pass. t=286.9~316.1, `Cam_Bar_OverKira/OverOgata` 교대, 오가타 `D8B76A` |
| T9 | 정상 | 〃 | `Run_Exit` 재생, 지령 팩스(`FaxPaper_Ogata`) 캡처 | 지령 · 緒方 · 酒場 문면, 사진 액자 · 처분 상자 숨김 | Pass(ko 캡처, 액자/상자 플래그 False/False). ja는 소각 연출 중 캡처(受信 · 場所 · 黒塚組 정상) |
| T10 | 정상 | 〃 | 절연장 팩스(`FaxPaper`) | 문면 정상 | 부분. Tutorial 사무실 3D 종이 ko 캡처 정상. Explore_Tutorial `FaxPaper`는 장면에서 안 띄워 미확인(같은 프리팹 · 에셋) |
| T11 | 정상 | Explore_Stage1(`Encounter_Stage1.State == Retry` 확인) | `DialogUI.ShowPrompt(encounter.RetryText)` | `ui.encounter.retry` 값 | Pass. ko 「아직 전부 처리하지 않았어」, en 「I haven't finished them all yet.」. 트리거 진입 경로(`HandleEnter`)는 진행도 변경을 피하려고 직접 부르지 않음 |
| T12 | 경계 | 〃 | 프롬프트 표시 중 ko→en 전환 | 값이 바뀜 | **Fail** → BUG-2 |
| T13 | 정상 | 편집 모드 | `Settings.Language` 삭제 → 플레이 | en으로 시작 | Pass(`LOCALE=en prefs=none`), 대사 · 바크 영어 출력 확인 |
| T14 | 경계 | Tutorial | 대사창이 닫힌 채로 ja→ko 전환 후 대사 표시 | 한글 폰트(NotoSansKR) | **Fail** → BUG-1 |
| T15 | 정상 | 〃 | 대사창이 열린 채로 / 문서 UI가 열린 채로 전환 | 폰트가 즉시 바뀜 | Pass(열린 `DialogUI` mplus, 문서 UI mplus-2c-bold ↔ NotoSansKR) |
| T16 | 정상 | 전 플레이 | 콘솔 확인 | Localization · Addressables 오류 없음 | Pass. 0건(아래 무관 항목 참고) |
| T17 | 회귀 | Tutorial 사무실 | 팩스 삽입 샷(`Cam_FaxInsert`, t≈5~8) 캡처 | 종이를 가로지르는 팩스기 외곽선 없음 | Pass. 종이가 트레이 위로 나오는 프레임(t≈8)에서 외곽선 비침 없음. 종이가 완전히 나온 프레임은 못 잡음 |
| T18 | — | — | `unity test` | — | 미실행(이 범위의 유닛테스트 대상 없음) |

## 버그

### BUG-1: 언어를 바꿀 때 비활성이던 텍스트는 폰트가 안 바뀐다 (대사창 한글이 속 빈 글자)
- 심각도: Major(언어 전환이 의도대로 동작하지 않음, §4-2 "폰트는 언어가 고른다" 위반)
- 재현율: 3/3
- 환경: Tutorial 씬 플레이(오토플레이 시퀀스 `Stop()` 뒤), 디버그 입력 없음, 리컴파일 없음
- 재현 스텝
  1. 플레이 중 `GameProgress.LanguageCode = "ja"`, 대사 하나 표시 후 `DialogUI.Advance()`로 닫는다(`dialog.activeSelf == false` 확인).
  2. 닫힌 상태에서 `GameProgress.LanguageCode = "ko"`. 이때 `FontLibrary.Get(Body)` = NotoSansKR.
  3. 대사를 표시한다(`DialogUI.SetDialog`, 화자 `ono`).
- 기대 결과: 이름표 · 본문이 NotoSansKR. 근거: Plan F "`FontRoleBinding`이 언어 변경을 듣고 다시 고른다", §4-2.
- 실제 결과: `dialogName` · `dialogScript` 폰트가 `mplus-2c-bold SDF Dynamic` 그대로. 이름표 「오 노」는 속 빈(윤곽선) 글자, 본문은 문장부호만 다른 굵기로 섞여 보인다(§4-2가 경고한 "한글을 mplus로 찍으면 속 빈 글자"와 동일 증상).
- 증거: 상태 조회 `dialogActive=False nameFont=mplus-2c-bold SDF Dynamic locale=ko libBody=NotoSansKR SDF`, 표시 뒤에도 같은 폰트(캡처 확인). 같은 구간에서 대사창이 열려 있을 때 전환하면 정상(T15). 코드: `Assets/02. Scripts/UI/FontRoleBinding.cs:20-22` — 구독이 OnEnable/OnDisable뿐이고 `Apply()`는 `Awake`와 `OnLocaleChanged`에서만 불린다. 비활성 동안의 언어 변경 이벤트를 놓치고 다시 켤 때 보정하지 않는다.
- 추정 원인: 위 코드 구조(확인). 수정 방향 제안은 `OnEnable`에서도 `Apply()`(QA는 수정 안 함).
- 영향 범위: `DialogUI` 전체(대사 · 프롬프트), 일시정지 패널 등 평소 꺼져 있는 모든 `FontRoleBinding` 텍스트, 한 번 켜졌다 꺼진 3D 종이. 사용자가 게임 안에서 언어를 바꾸는 흐름에서 항상 걸린다. "강제로 로케일을 정한 뒤 처음 켜진 텍스트"(Awake 경로)로 하는 캡처 검증에서는 통과해 보인다.

### BUG-2: 표시 중인 프롬프트는 언어를 바꿔도 갱신되지 않는다
- 심각도: Minor
- 재현율: 1/1
- 환경: Explore_Stage1, `Encounter_Stage1` 상태 Retry
- 재현 스텝: 1. ko에서 `DialogUI.ShowPrompt(encounter.RetryText)` 2. `GameProgress.LanguageCode = "en"` 3. 화면 확인
- 기대 결과: 새 언어로 갱신(문서 `DocumentSheetView`는 갱신된다).
- 실제 결과: 한국어 문구가 그대로. `HidePrompt` 뒤 다시 `ShowPrompt`하면 영어.
- 증거: `EncounterDirector.cs:92`가 `encounter.RetryText`(문자열)를 넘기고 `DialogUI.ShowPrompt(string)`이 `promptText`에 문자열을 저장 — 언어 이벤트를 받지 못한다(확인). 설정 화면에서 바꾸면 보통 프롬프트가 안 떠 있어 영향은 작다.
- 참고: 진행 중인 대사 줄(타자기 중)의 전환 처리는 시험하지 않았다.

## 의견 (근거 없는 기대)
- O1: 테이블에 없는 화자 ID를 쓰면 이름표에 `No translation found for 'speaker.키라' in Speakers`가 그대로 찍힌다. `L10n.Speaker`에 빈 문자열 폴백이 있으면 출시물에서 덜 거칠다.
- O2: ja 문서 본문이 한 줄로 이어져 줄바꿈이 `私/に`, `匿/い`처럼 글자 중간에서 끊긴다(Trivial, TMP 기본 규칙). 사유 상자는 값 안에 줄바꿈을 넣어 해결했으나 본문은 아님.
- O3: 언어를 바꾸는 UI(일시정지 패널 등)가 아직 없어 이번 검증은 `GameProgress.LanguageCode` 직접 대입으로 했다(Plan 범위 밖). BUG-1은 그 UI가 생기면 곧바로 드러난다.

## 무관한 기존 문제 (참고)
- 콘솔 오류 2건: `[SetActiveStep] 대상을 찾지 못했습니다(slot: 'EnemyDirector')` / `[SequenceBindings] 슬롯 'EnemyDirector'에 배선된 대상이 Transform이 아닙니다`. `HEAD`의 `Seq_Tutorial.asset`에도 `EnemyDirector` 슬롯 11건이 같게 있고 Tutorial 씬 바인딩도 HEAD와 같다(`git show HEAD:` 대조) — 이번 변경 이전부터.

## 확인하지 못한 것
- 정적 분석만: `Seq_ET_Records/Rack/TV/Door/Intro` 재생(ko/en/ja 문구는 테이블 조회로만 확인), Explore_Tutorial `FaxPaper`(절연장) 3D 종이의 실제 렌더, en 3D 지령 팩스 캡처(타이밍을 놓쳐 en은 문서 UI로만 확인), 목소리 청취, 대사 진행 중 언어 전환, 찢김 도중 프레임, 플레이어 빌드의 Addressables 포함 여부.
- `unity test` 미실행. 플레이 중 리컴파일을 하지 않았으므로 §10 지연 생성 필드 영향은 해당 없음.

## 재검증 (BUG-1 · BUG-2 수정 후)
수정: `FontRoleBinding.OnEnable`에서 `Apply()` 호출 · `DialogUI.ShowPrompt(LocalizedString)`이 `SelectedLocaleChanged`에서 다시 꺼냄. 같은 절차로 Tutorial 씬 플레이(시퀀스 `Stop()` 뒤).
- **BUG-1: 수정 확인(Pass)**. ja로 대사 표시 후 닫기 → 닫힌 채 ko 전환 → 대사 표시: 이름표 · 본문 폰트 `NotoSansKR SDF`(`libBody`와 일치), 캡처에서 「오 노」 속 빈 글자 없음, 본문 굵기 일정. (ja 상태에서는 `mplus-2c-bold`로 정상.)
- **BUG-2: 수정 확인(Pass), 단 경로 제한**. `ShowPrompt(new LocalizedString("UI","ui.encounter.retry"))` 표시 중 전환: ko 「아직 전부 처리하지 않았어」 → en 「I haven't finished them all yet.」 → ja 「まだ全部片付けてない。」로 즉시 갱신. ja에서 폰트도 `mplus`로 바뀜. `HidePrompt`로 정상 닫힘. Explore_Stage1은 오토플레이 연쇄(100초 이상) 때문에 가지 않고 같은 `DialogUI` 컴포넌트를 Tutorial 씬에서 직접 호출했다 — `EncounterDirector`→`encounter.RetryText` 경로는 코드(`EncounterDirector.cs:92`, `Encounter.cs:62`)로만 확인.
- 콘솔: 오류 · Localization 계열 0건. 정리: `Settings.Language` = `ko` 복원 확인, 씬 md5 전후 동일(저장 안 함), 임시 캡처 · 스크립트 삭제.
