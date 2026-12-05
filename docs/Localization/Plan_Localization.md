[대외비] 외부 배포 금지

# Plan — 게임 내 텍스트 로컬라이징

근거: `Research_Localization.md`. 함께 하는 일: `docs/FaxDocument/Plan_FaxDocument.md` H절(절연장 문면 구체화 · 글자 위계 — 문안 확정됨).

## 0. 규칙 (구현 뒤 `UI/CLAUDE.md` §4-2로 옮긴다)
- **플레이어가 보는 글자는 문자열 테이블의 키로만 둔다** — 코드 · 에셋 · 씬에 원문 문자열을 두지 않는다. 대사 필드는 `LocalizedString`, 정적 라벨은 `LocalizeStringEvent`.
- **로직이 비교하는 값은 번역하지 않는 ID다**(화자 `speakerId` · 표정 키). 표시 이름은 테이블에서.
- **폰트는 언어가 고른다** — `FontLibrary`가 (역할, 언어) → 폰트.
- **제외**: 콤보 표시(「コンボ」 · 한자 숫자 `KanjiNumeral`) — 모든 언어에서 같은 연출 글자.

## A. 패키지 · 언어 설정
- `com.unity.localization` 설치(의존 Addressables가 같이 온다). 설정 `Assets/Localization/LocalizationSettings.asset`.
- 로케일: **en(프로젝트 기본) · ko · ja**. 언어 추가 = 로케일 하나 + 테이블 열 하나.
- 시작 언어 사슬: ① `GameProgressLocaleSelector`(저장된 선택) → ② `SpecificLocaleSelector` = **en**.
  - OS 언어 선택기는 넣지 않는다(요청: 기본 영어). 스팀 발매 때 ①과 ② 사이에 스팀 언어 선택기 하나를 끼우면 된다.
- `GameProgress.Language`를 **로케일 코드 문자열**(`"ko"`, 비면 선택 없음)로 바꾸고, 설정하면 `LocalizationSettings.SelectedLocale`을 바꾼다. 패키지의 PlayerPrefs 선택기는 안 쓴다(PlayerPrefs 창구는 `GameProgress` 하나 — §9).
- **이 PC의 값은 `ko`로 넣는다** → 사용자는 한국어로 보고, 새 설치 · 빌드 기본은 영어.

## B. 테이블과 키
| 테이블(String Table Collection) | 담는 것 | 키 규칙 |
|---|---|---|
| `Dialogue` | 대사 · 바크 · 하이라이트 설명 | `{씬}.{시퀀스}.{번호}` 예 `tutorial.ono_plea.03` |
| `Speakers` | 화자 표시 이름 | `speaker.{id}` 예 `speaker.ono` |
| `Documents` | 문서 문면(절연장 · 지령) | `doc.{문서}.{칸}` 예 `doc.ono.ruling` |
| `UI` | 프롬프트 · 안내 · 정적 라벨 | `ui.{자리}` 예 `ui.encounter.retry` |
- 키마다 **맥락 주석**(화자 · 장면 · 길이 제한)을 단다 → CSV로 내보내면 번역가 열에 같이 나간다.
- 번역 주고받기: 테이블 창의 **CSV 내보내기/가져오기**(외부 서비스 연동 안 함).

## C. 화자 ID (깨지는 곳 6개를 한 번에)
- `DialogData.name` · `BarkLine.speaker`의 값을 표시 이름 → **ID**(`kira` · `ogata` · `ono` · `guard`)로 바꾼다. 필드 이름은 그대로(`[SerializeReference]` 안전).
- 표시: `DialogUI` · `CombatBarkEntry`가 `Speakers` 테이블에서 `speaker.{id}`를 꺼내 찍는다.
- ID로 찾게 바꾸는 곳: `DialogSpeakerStyle` · `DialogVoiceTable` 에셋 항목, `DialogShotSwitcher` · `DialogActor` 씬 값(Explore_Tutorial · Tutorial), `DialogUI` 초상 비교(코드는 그대로 — 같은 필드를 비교하므로 값만 바뀐다).
- 표정 키는 화면에 안 나오므로 그대로 둔다.

## D. 대사 필드를 `LocalizedString`으로
- `DialogData.script` → `LocalizedString line`(새 필드), `BarkLine.text` → `LocalizedString line`, `HighlightStep.caption` → `LocalizedString`. 옛 문자열 필드는 마이그레이션 뒤 지운다.
- **마이그레이션 메뉴** `Tools/Localization/Migrate Sequence Text`: 시퀀스 에셋 7개를 돌며 원문을 `Dialogue` 테이블 `ko`에 넣고 키를 만들어 연결한다(멱등).
- 타자기 · 대화음은 `GetLocalizedString()` 결과 문자열로 그대로 돈다(바뀌는 것 없음).
- `Encounter.retryText` → `LocalizedString`(`ui.encounter.retry`).

## E. 문서 — `DocumentContent`를 키 묶음으로 (+ FaxDocument H)
- `DocumentContent` = `photo` + `LocalizedString` 칸 10개(H-2: 머리글 · 제목 · 이름 · 직함 · 사유 · 사유 상세 · 처분 · 소재 · 날짜 · 발신). 언어별 `Page[]` · `FontRole`은 지운다(폰트는 F).
- 문면 배치는 **프리팹 하나** `03. Prefabs/UI/Doc_FaxSheet`(H-2 글자 위계) — 사무실 · 주차장 3D 종이, 문서 UI 두 반쪽, **탐색 씬 팩스 둘**(절연장 · 지령)이 전부 그 인스턴스.
- 지령 팩스용 에셋 `Doc_ExploreTutorial_Order`(지금 씬 문면 그대로: 指令 · 緒方宗一 · 酒場「拍子」 — 칸이 없는 것은 비운다).
- 문안: FaxDocument H-3 표 그대로 테이블에 넣는다.

## F. 폰트 — 언어가 고른다
- `FontLibrary` 항목에 로케일 칸 추가: (역할, 로케일) → 폰트, 로케일이 빈 항목이 기본. 초기값: ko → NotoSansKR(모든 역할), ja → mplus(Display) · NotoSansKR 대신 일본어 본문 폰트가 없으므로 mplus(Body도), en → 지금 역할 그대로.
- `FontRoleBinding`이 언어 변경(`SelectedLocaleChanged`)을 듣고 다시 고른다.
- 패키지의 Asset Table 폰트 교체는 안 쓴다 — 폰트의 주인은 이미 `FontLibrary` 하나다(§4-1).

## G. 정적 라벨
- `LocalizeStringEvent`(+ `set_text` 영속 리스너, 에디터에서도 갱신)를 붙인다.
- 대상: 지금은 없다(레벨 글자 유지 결정). 곡 버튼은 개발용 자리라 제외(곡 선택 화면을 만들 때 곡 제목 테이블로). 새 UI 라벨부터 이 방식.
- **유지(번역 안 함)**: 키 안내(W · A · S · D · Shift · E — 키 이름), 콤보 표시.

## H. 번역
- `ko` = 지금 원문. `en` · `ja` = 내가 초안(캐릭터 말투 문서 기준) — **원어민 검수 전 초안**으로 테이블 주석에 표시.
- 완전성 검사 메뉴 `Tools/Localization/Check Tables`(빈 칸 목록) + 의사 로케일(길이 넘침 확인)은 검증에서 돌린다.

## I. 빌드 · 문서
- 플레이어 빌드 전 Addressables 빌드(설정의 "플레이어 빌드 시 Addressables 빌드" 켬).
- 가이드 `docs/!Guides/Guide_Localization.md`(새 대사 넣기 · 키 규칙 · CSV 주고받기 · 언어 추가 · 스팀 언어 연결 자리). `UI/CLAUDE.md` §4-2 규칙 · 루트 표에 한 줄.

## 구현 메모
- 마이그레이션은 1회성이라 메뉴로 남기지 않고 스크립트로 한 번 돌렸다(대사 38 · 바크 3 · 화자 ID · 씬 3개). 옛 원문 필드(`DialogData.script` · `BarkLine.text` · `HighlightStep.caption` · `Encounter.retryText` 문자열)는 지웠다.
- 폰트: `Display`는 콤보(제외 대상)가 쓰므로 언어별로 바꾸지 않고 **새 역할 `Document`**(enum 끝)를 만들어 문서 문면만 언어별로 갈랐다. 한국어 굵은 폰트가 없어 문면 글자는 TMP 굵게(셰이더). TMP 설정 **현대 한글 줄바꿈 규칙**을 켰다(띄어쓰기 단위 — 대사 창에도 적용).
- 사유 한 줄은 언어별로 줄바꿈을 값에 넣었다(ko 「조직 자금
3천만 엔 횡령」 · ja 「組の金
三千万円 横領」).
- 탐색 씬 팩스 두 장에도 깊이판(외곽선 비침 방지)을 붙였다.
- 의사 로케일은 넣지 않았다 — 길이 넘침은 TMP 자동 크기로 막고, 언어를 더할 때 캡처로 본다.
- 정적 라벨(G)은 대상이 0이다(레벨 글자 유지 결정). `LocalizeStringEvent` 규칙만 §4-2에 남겼다.
- 확인: 빈 칸 검사 COMPLETE(186칸) · 문서 UI와 대사 창을 ko · en · ja로 캡처.

## 단계
- [x] Step 1: 패키지 설치 · 설정 · 로케일 en/ko/ja · 시작 언어 사슬 · `GameProgress.Language`(로케일 코드) · 이 PC 값 ko (A).
- [x] Step 2: 테이블 4개 · 키 규칙 · `Speakers` 테이블 (B).
- [x] Step 3: 화자 ID 전환 — 에셋 · 씬 값 · 표시 경로 (C).
- [x] Step 4: 대사 · 바크 · 하이라이트 · retryText를 `LocalizedString`으로 + 마이그레이션 메뉴 실행 (D).
- [x] Step 5: `DocumentContent` 키 묶음 · 프리팹 `Doc_FaxSheet`(H 위계) · 종이 여섯 교체 · 지령 에셋 (E).
- [x] Step 6: `FontLibrary` 로케일 · `FontRoleBinding` 언어 변경 대응 (F).
- [x] Step 7: 정적 라벨 (G).
- [x] Step 8: en · ja 번역 초안 · 완전성 검사 · 의사 로케일 (H).
- [x] Step 9: 세 언어로 튜토리얼 대사 · 바크 · 문서 · 탐색 팩스 캡처(두부 글자 · 넘침 확인) · 가이드 · CLAUDE.md (I).
- [x] Step 10: QA(`game-qa-tester`).

결정(2026-12-04):
- **레벨에 박힌 글자는 유지**(노렌 · 팻말 · TV 자막 · 주차장 표지 메시). 인게임 UI와 이야기 문서(팩스 두 장 — 문서 UI로도 뜨는 같은 문면)만 테이블로 간다. → G의 TV 자막 항목은 뺀다.
- en · ja 번역은 초안(원어민 검수 전).
- 로케일은 en · ko · ja 셋. **언어 추가 = 로케일 에셋 하나 + 테이블 열(CSV 열) 하나 + `FontLibrary` 항목**이면 되는 구조로 만든다(코드 수정 없음).
