# Guide — 로컬라이징 (문자열 테이블)

> 규칙: `Assets/02. Scripts/UI/CLAUDE.md` §4-2 · 설계: `docs/Localization/`

## 한눈에
- 화면 글자는 **키 → 언어별 값** 표에서 나온다. 표: `Assets/Localization/Tables/` — `Dialogue` · `Speakers` · `Documents` · `UI`.
- 표 보기 · 고치기: `Window > Asset Management > Localization Tables` → 위에서 표 고르기. 언어가 옆으로 나란히 보인다. 키를 고르면 아래에 **맥락 주석**(누가 · 어디서 · 길이)이 보인다.
- 에디터에서 언어 미리 보기: `Window > Asset Management > Localization Scene Controls` → Active Locale.
- 게임은 저장된 선택(`GameProgress.LanguageCode`)이 있으면 그 언어, 없으면 **영어**로 시작한다.

## 새 대사 넣기
1. 시퀀스 에셋의 `DialogStep` 줄 추가 → `Name`에 **화자 ID**(`kira` · `ogata` · `ono` · `guard`).
2. `Line` 칸에서 표 `Dialogue` 고르고 **Add Table Entry** → 키 이름 `{씬}.{시퀀스}.{번호}`(예 `tutorial.16`) → 인스펙터에서 언어별 값을 바로 적는다.
3. 표 창에서 그 키에 맥락 주석(Metadata → Comment)을 단다.
4. `Tools/Localization/Check Tables`로 빈 칸 확인.

## 새 화자
- ID를 정한다(영문 소문자). `Speakers` 표에 `speaker.{id}` 추가 → `DialogSpeakerStyle`(색 · 초상) · `DialogVoiceTable`(목소리)에 같은 ID 항목. 씬의 `DialogShotSwitcher` · `DialogActor`도 ID로 적는다.

## 새 문서(팩스 등)
- `Create > Document > Document Content` → 칸마다 `Documents` 표 키(`doc.{문서}.{칸}`). 비운 칸은 빈 줄, 사진 · 처분이 없으면 액자 · 상자가 숨는다.
- 종이는 프리팹 `03. Prefabs/UI/Doc_FaxSheet` 인스턴스를 쓴다(배치 · 글자 크기는 프리팹에서 한 번 고친다).

## 번역 주고받기 (CSV)
- 표 에셋(예 `Dialogue.asset`) 인스펙터 → **Extensions**에 CSV 확장을 추가 → Export → 번역가에게 CSV(키 · 주석 · 언어별 열) → 받은 파일을 Import.
- ⚠ 외부 서비스(Google Sheets 확장)는 쓰지 않는다(회사 보안 지침).
- 지금 en · ja는 **초안**(원어민 검수 전) — 주석에 표시돼 있다.

## 언어 추가 (예: 중국어 간체)
1. `Window > Asset Management > Localization Tables` 또는 Localization Settings에서 **Locale Generator**로 `zh-Hans` 로케일 추가.
2. 각 표에 새 열이 생긴다 → CSV로 번역을 받아 Import.
3. 그 언어에 글리프가 없는 폰트 역할이면 `04. Datas/Resources/FontLibrary`에 `(역할, locale = zh-Hans) → 폰트` 항목 추가(동적 · 다중 아틀라스 TMP 폰트).
4. `Tools/Localization/Check Tables` 빈 칸 0 → 캡처로 두부 글자(□) · 넘침 확인.
코드는 안 고친다.

## 스팀 발매 때
- 스팀 언어를 읽는 `IStartupLocaleSelector` 하나를 Localization Settings의 시작 선택기 사슬에서 `GameProgressLocaleSelector`와 기본(en) **사이**에 넣는다.

## 빌드
- 표는 Addressables로 읽는다. 플레이어 빌드가 Addressables를 같이 빌드하도록 설정돼 있다(`BuildWithPlayer`).
