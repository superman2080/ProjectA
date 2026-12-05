[대외비] 외부 배포 금지

# Research — 게임 내 텍스트 로컬라이징

요청(2026-12-04): 기본 언어는 영어, 사용자가 보는 값은 한국어. **실제 로컬라이징에서 쓰는 기법**을 게임에 적용하고, **게임 안의 모든 텍스트**가 그 체계를 따른다. 단 **콤보 텍스트는 제외**.
함께 묶이는 일: `docs/FaxDocument` H절(절연장 문면 구체화 · 글자 위계) — 문면 데이터 모델이 이 체계로 바뀌므로 같이 한다.

## 1. 지금 상태
- Unity 6000.3.11f1. `com.unity.localization` · `com.unity.addressables` **둘 다 없다**.
- 언어 상태는 `GameProgress.Language`(`SystemLanguage`, PlayerPrefs `Settings.Language`, 기본 한국어) 하나 — 읽는 곳은 `DocumentSheetView`뿐. 나머지 텍스트는 전부 한 언어(대부분 한국어) 문자열이다.
- ⚠ 이 PC의 PlayerPrefs에는 지난 작업 중 테스트로 넣은 `English`가 남아 있다.

## 2. 텍스트 출처 전수

### 2-1. 대사 (시퀀스 에셋, `[SerializeReference]`)
| 타입 | 필드 | 화면 |
|---|---|---|
| `DialogData`(`UI/DialogUI.cs`) | `name`(화자 — **표시 문자열이자 조회 키**) · `script`(대사) · `expression`(초상 키) | `DialogUI.BeginLine` → TMP 둘 |
| `BarkLine`(`UI/CombatBarkView.cs`) | `speaker` · `text` | `CombatBarkEntry.Fill` |
| `HighlightStep.caption` | 문자열 | `TutorialHighlightView` (지금 저작된 값은 빈 문자열 2개뿐) |

| 에셋 | 대사 | 바크 |
|---|---|---|
| `Sequences/ExploreTutorial/Seq_ET_Exit · Ogata · Rack · Records · TV` | 3 · 14 · 2 · 2 · 2 | – |
| `Sequences/Tutorial/Seq_Tutorial` | 15 | 3 |
| 합 | **38** | **3** |
화자 4명(키라 · 오가타 · 오노 · 경호원), 전부 한국어.

### 2-2. 화자 **표시 이름**으로 찾는 시스템 — 이름을 번역하면 전부 깨진다
| 시스템 | 비교 |
|---|---|
| `DialogSpeakerStyle`(이름표 색 · 초상 세트) | `e.speaker == speaker` |
| `DialogVoiceTable`(대화음) | `e.speaker == speaker` |
| `DialogShotSwitcher`(대사 줄마다 vcam) | `s.speaker != line.name` — 씬 Explore_Tutorial · Tutorial |
| `DialogActor`(대화 배우 제스처) | `line.name == speaker` — 씬 둘 |
| `DialogUI` 초상 슬라이드 | `portraitSpeaker != data.name` |
| `PortraitSet` 표정 | 표정 키(`무표정` · `Plead` …) — 화면에 안 나오는 내부 키(한국어 · 영어 섞임) |

### 2-3. 코드에 박힌 문자열
- `Encounter.retryText` = 「아직 전부 처리하지 않았어」(직렬화 기본값 + `Explore_Stage1` 씬 값) → `DialogUI.ShowPrompt`.
- `KanjiNumeral`(콤보 숫자) — **제외 대상**(콤보 텍스트).
- 나머지 `.text =`는 숫자 · 데이터 경유뿐. 테스트 벤치 `OnGUI`(KeySlashTestBench · KiraExpressionTest)는 출시 UI가 아니다.

### 2-4. 씬 · 프리팹의 정적 TMP 라벨
| 씬 | 라벨 |
|---|---|
| `Explore_Tutorial` | 키 안내 W · A · S · D · Shift · E×6 / 노렌 「拍」「子」 / 팻말 「準備中」「営業中」 / TV 「2000年まで\nあと5日」 / **팩스 1**(절연장, 6칸) / **팩스 2**(指令 · 緒方宗一 · 場所 酒場「拍子」 — 데이터 에셋 없음, 씬에만) |
| `Tutorial` · `BattleScene` | 「コンボ」 — **제외 대상** / 나머지는 런타임에 덮이는 빈 칸 |
| `SongSelectScene` | 곡 버튼 legacy `Text` 「Dreamer_Lv10」(개발용 자리) |
| 프리팹 | `DialogBox` · `FocusRing` · `KeyLane` — 런타임 덮음 |

### 2-5. 데이터 에셋
- `DocumentContent`(`Doc_Tutorial_Ono`) — 언어별 `Page[]`(6칸 × 3언어 = 18) + `FontRole`. 이번 체계로 대체된다.
- `SongChart` · `EnemyDefinition` 등에는 표시 문자열이 없다.

### 2-6. 메시 · 텍스처에 구운 글자
- 주차장 표지(1F · 2F · R/屋上 · 徐行 · 止まれ · 入口 · 満/空 · 非常口 · ↑2F · ↑R) — Blender 글자를 메시로 구움(`Garage_Deck.fbx` · `Garage_Ground.fbx`).
- 간판 프롭 프리팹(`Prop_Sign_*` · `Mod_Sign*` 등)에 구운 글자가 있을 수 있다(확인 필요).

### 2-7. 폰트
- `FontLibrary`(역할 → 폰트, `Resources`): Body = NotoSansKR · Display = mplus-2c-bold · Basic = LiberationSans · DialogName = NotoSansKR. `FontRoleBinding`이 `Awake`에 한 번 바꾼다(언어 변경을 안 듣는다).
- TMP 전역 폴백 = NotoSansKR 하나. 폰트별 폴백 없음.
- 지난 작업에서 확인: 한글을 mplus의 폴백으로 찍으면 속이 빈 글자가 된다 → **언어마다 폰트를 명시적으로 골라야 한다.**

## 3. 업계 표준 기법(채택 후보)
- **문자열 테이블 + 키**: 화면에 나오는 글자는 코드 · 에셋에 원문으로 두지 않고 `키 → 언어별 값` 표에서 꺼낸다. 번역가는 표(CSV · 스프레드시트)만 받는다. 키마다 **맥락 주석**(누가 · 어디서 · 글자 수 제한).
- **로케일(언어 코드)**: `en` · `ko` · `ja` …. 시작 언어 선택 사슬(저장된 선택 → OS → 기본).
- **표시 이름 ≠ 식별자**: 화자 · 표정처럼 로직이 비교하는 값은 번역하지 않는 ID로 두고, 표시는 테이블에서.
- **언어별 폰트 교체**: CJK는 폴백에 맡기지 않고 로케일마다 폰트를 지정.
- **완전성 검사 · 의사 로케일(pseudo-localization)**: 빠진 번역, 넘치는 길이를 출시 전에 기계적으로 잡는다.
- Unity의 공식 구현이 **Unity Localization 패키지**다 — String Table Collection(표 편집 창에서 언어를 옆으로 나란히 본다) · `LocalizedString`(인스펙터에서 키 고르기 + 언어별 값 바로 편집) · `LocalizeStringEvent`(정적 라벨) · Locale Selector · CSV/Google Sheets 확장 · Smart String. 의존: Addressables(테이블 로딩).

## 4. 제약
- `[SerializeReference]` 스텝(DialogStep · BarkStep · HighlightStep · DocumentStep) — 클래스 이름 · 네임스페이스 유지. 필드 바꾸면 기존 값은 마이그레이션 도구로 옮긴다.
- 저장 창구 규율: **PlayerPrefs는 `GameProgress`만 부른다**(§9). 패키지 기본 `PlayerPrefLocaleSelector`는 이를 우회한다.
- Localization은 Addressables로 테이블을 읽는다 — **플레이어 빌드 전에 Addressables 콘텐츠를 빌드해야 한다**.
- 외부 서비스 연동(Google Sheets)은 회사 보안 지침상 쓰지 않는다 — CSV 파일로 주고받는다.
