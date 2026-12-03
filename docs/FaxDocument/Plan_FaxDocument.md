# Plan — 팩스 절연장(문서) · 외곽선 비침 · 다국어 · 사진

근거: `Research_FaxDocument.md`

## A. 외곽선 비침 고침
- 3D 종이 둘(`Office/FaxPaper` · `Garage/HandFax`)의 `Paper` 밑에 **깊이판** `DepthBacker`(Quad, 210×297, 로컬 z +0.5 = 0.5mm 뒤, 그림자 끔)을 둔다. 머티리얼 `07. Materials/FaxPaperBacker.mat` = URP/Unlit 불투명, 종이 색(0.93, 0.92, 0.88).
- 코드 없음.

## B. 문면 데이터 — `DocumentContent` (SO, `UI/`)
```
DocumentContent : ScriptableObject
  Sprite photo
  Page[] pages            // 언어마다 한 장
    SystemLanguage language
    string header, title, name, reason, place, footer
  Page Resolve(SystemLanguage)   // 그 언어 → 없으면 첫 장
```
- 언어 키는 Unity 내장 `SystemLanguage`(새 enum을 안 만든다).
- 첫 에셋 `04. Datas/Documents/Doc_Tutorial_Ono.asset`: 한국어 · 일본어(지금 문면) · 영어 세 장. 첫 장 = 한국어(없는 언어의 폴백).
  - 한국어 안: 「수신 11.12.27 23:41 P.01」 · 「절 연 장」 · 「오노」 · 「조직 돈 횡령」 · 「장소 …주차장」 · 「쿠로즈카파 본부」
  - 영어 안: 「RCVD 11.12.27 23:41 P.01」 · 「NOTICE OF EXPULSION」 · 「ONO」 · 「Embezzled clan funds」 · 「Location …Parking lot」 · 「Kurozuka-gumi HQ」
- 언어 추가 = 에셋에 장 하나 더하기. 코드 수정 없음.

## C. 현재 언어 — `GameProgress.Language`
- `SystemLanguage` 속성 하나(PlayerPrefs, **기본값 한국어**). 설정 화면은 아직 없다(만들 때 이걸 쓴다). 바뀌면 기존 `OnSettingsChanged`.
- 스팀 발매 때: 시작 시 스팀 언어(`SteamApps.GetCurrentGameLanguage()` 문자열 → `SystemLanguage`)로 이 값을 한 번 채우면 된다 — 이번 범위 밖.

## D. 문면 뷰 — `DocumentSheetView` (MonoBehaviour, `UI/`)
- 종이 `Paper`에 붙는다. 참조: TMP 6개 + 사진 `Image`. `[SerializeField] DocumentContent content`.
- `Apply(DocumentContent)` — 현재 언어 장의 글자와 사진을 채운다. `OnEnable`과 `OnSettingsChanged`에 다시 채운다.
- 3D 종이 둘에 붙이고 같은 에셋을 꽂는다 → **문면을 한 곳에서 고친다**(복제 문면 문제도 해결).
- 사진 자리: `PhotoHead` · `PhotoBody` 상자를 지우고 `Photo` Image에 스프라이트(배경 회색은 그대로 액자 역할 → 사진 Image는 그 안 자식, 여백 3).

## E. 문서 UI를 살아 있는 문면으로
- `DocumentView`: `Image imageLeft/Right` → `DocumentSheetView sheetLeft/Right`. `Show(DocumentContent)` = 두 반쪽에 `Apply`.
- 씬: 두 반쪽의 `Image`를 지우고 그 자리에 3D 종이 `Paper` 사본(문면 + `DocumentSheetView`, 깊이판 · `PaperAnchor` 제외)을 **배율 3**으로 넣는다(앵커 0.25 / 0.75 — 지금 Image와 같은 자리). TMP는 stencil Mask를 따른다.
- `DocumentStep`: `Sprite image` → `DocumentContent content`(필드 이름 바뀜 → 튜토리얼 시퀀스의 그 스텝에 에셋을 다시 꽂는다).
- `Doc_Tutorial_Ono.png` 삭제(구운 일본어 문면).

## F. 오노 사진
- `무표정` 초상에서 만든 **흑백 · 망점 · 대비 높인** 사진 PNG `06. Sprites/Document/Doc_Photo_Ono.png`(Python PIL, 로컬 처리) — 밝은 회색 배경에 합성, 머리~어깨로 0.84:1(사진 칸 비율) 자르기. 컬러 일러스트를 그대로 넣으면 팩스로 안 읽힌다.

## 구현 메모
- 한글이 Display 폰트 폴백으로 찍히면 속이 빈 글자가 된다 → 장마다 폰트 역할(`Page.font`)을 두고 문면 TMP의 `FontRoleBinding`을 뗐다.
- 깊이판은 마스크에 안 잘려 출력 시작 때 출력구 안쪽으로 삐져나온다 → `FaxPaperFeed.depthBacker`가 보이는 부분에 맞춰 줄인다.
- 확인: 문서 UI 한 · 일 · 영 캡처, 3D 종이 깊이판 끔/켬 비교(끄면 팩스 선이 종이를 관통, 켜면 깨끗).

## G. 문서
- `UI/CLAUDE.md`가 아니라 `SequenceSystem/CLAUDE.md`의 문서 줄을 갱신(이미지 한 장 → `DocumentContent` · 언어 · 깊이판).

## 단계
- [x] Step 1: 깊이판(A) — 두 종이 + 머티리얼, 게임 화면 캡처로 팩스 선이 사라졌는지 확인.
- [x] Step 2: `DocumentContent` · `GameProgress.Language` · `DocumentSheetView`(B · C · D) + 에셋 세 언어.
- [x] Step 3: 오노 사진 PNG(F) + 3D 종이 사진 칸 교체.
- [x] Step 4: `DocumentView` · `DocumentStep` 교체 + 씬 반쪽 재구성 + 시퀀스 스텝 재배선 + PNG 삭제(E).
- [x] Step 5: 문서 갱신(G) · 컴파일 · 언어 바꿔 3D 종이와 문서 UI 캡처(일 · 한 · 영).
- [ ] Step 6: QA(`game-qa-tester`).

결정(2026-12-03): 기본 언어 한국어(스팀 발매 때 언어 추가가 쉬운 구조가 목적) · 문구 그대로 · 씬 저장됨.
