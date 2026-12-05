# QA_ArtDirection

> 검증일 2026-12-03. 대상 Plan: `docs/ArtDirection/Plan_ArtDirection.md`. 코드 · 씬 · 에셋은 수정하지 않았다(JSON을 예비값 시험용으로 잠깐 이름 변경했다가 같은 호출 안에서 원복 — `git status` 상 변경 없음, 재임포트 없음).
> 환경: Unity 6000.3.11f1 연결됨(`unity status` ready), 열린 씬 `Tutorial`(저장 안 된 변경 있음 — 저장 · 전환하지 않았다), 에디터 비플레이. 이 작업은 게임플레이(판정)와 무관한 도구 · 문서 변경이라 BattleScene 플레이는 하지 않았다.
> 리컴파일: 시작 시점 `recompile_status` = completed, errors 없음(`error CS` 0건).

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 1 ArtDirection.md 개정 | 완료 | `docs/ArtDirection/ArtDirection.md` — 머리말 "게임 전체 원천"(1행), §2 팔레트 16행(먹 `#0A0A0A` · 자홍 `#FF2D95` · 쪽빛 `#007BA7`), §2-3 강조색 변경(이누카이 바랜 노랑 · 미네기시 쪽빛 · 카가 은색), §6-5 HUD(바랜 종이 + 콤보만 자홍), §6 매체별 6종, §9 변경 절차. 프롬프트 블록 4개 id가 문서에 언급됨 |
| 2 인물 비율 표 | 완료 | 문서 §4 표(키라 5.1 · 오노 5.4 · 오가타 6.1 · 한냐 6.4) = JSON `proportions.measured`와 일치. 값의 재측정은 하지 않음(미실행) |
| 3 데이터 JSON | 완료 | `Assets/04. Datas/ArtDirection/ArtDirection.json` — 파싱 OK. 팔레트 16색 HEX 전부 문서 §2-1과 일치(스크립트 대조). 읽는 쪽 중 **화면 외곽선은 미연결**(아래 BUG-3) |
| 3 읽기 창구 | 완료 | `ArtDirectionData.cs`; `ShotStyleProfile.cs:22-25` 속성 4개가 JSON 블록을 읽고 `??`로 예비 필드로 복귀. `ShotGenerator.cs:93-128`은 전부 속성 사용, 옛 필드 직접 사용 0건(grep) |
| 4 이미지 검사 | 완료 | `Tools/ArtCheck/art_check.py --mode image` |
| 4 장면 검사 | 완료 | `ArtSceneCheck.cs` 메뉴 `Tools/Art Direction/Scene Check (open scenes)` |
| 5 문서 정리 | 완료 | 루트 `CLAUDE.md` 176 · 207 · 380행, `ShotStudio/CLAUDE.md:6`, `Character_Brief.md` 163-170행 강조색 표, `Assets_Tripo.md:3` · `Guide_TripoPropAssets.md:3` 머리 안내 |
| 6 위반 목록 | 완료 | `Violations_ArtDirection.md` — 실행한 Scene Check 결과(FAIL 7 / PASS 6)와 일치 |
| 범위 밖 변경 | 없음(확인한 범위) | 새 파일은 ArtDirection 폴더들 + `Tools/ArtCheck`. 그 외 `git status`의 수정 파일들은 이 Plan과 무관한 기존 작업 |

## 테스트 케이스
| ID | 분류 | 전제 | 절차 | 기대 | 결과 |
|---|---|---|---|---|---|
| T01 | 정상 | JSON | `python -c json.load` | 문법 오류 없음 | Pass |
| T02 | 정상 | JSON · 문서 | 팔레트 16색 HEX를 문서 표와 스크립트로 대조 | 전부 일치 | Pass |
| T03 | 정상 | 에디터 | eval로 `ShotStyleProfile` 에셋의 `StylePositive/Negative/BackgroundTags/BackgroundNegative`를 JSON 블록과 비교 | 4개 모두 JSON 값 | Pass |
| T04 | 실패 | 에디터 | JSON을 잠깐 이름 변경 후 같은 4속성 읽기, 원복 | 예비 필드 값 반환 | Pass(원복 확인) |
| T05 | 정상 | 에디터 | `ArtDirectionData.PaletteColor("magenta")` / 없는 id | (1.0,0.176,0.584) / 예비색 | Pass |
| T06 | 정상 | 컴파일 | `recompile_status` · 콘솔 `error CS` | 오류 0 | Pass |
| T07 | 정상 | scratchpad 가짜 이미지 | image 모드: 회색 | PASS | Pass |
| T08 | 경계 | 〃 | image: 순수 초록 PNG | FAIL, exit 1 | Pass |
| T09 | 경계 | 〃 | image: 보라 PNG / 순수 빨강 PNG | FAIL | Pass |
| T10 | 경계 | 〃 | image: 자홍 픽셀 소량(2%) + 먹 | PASS | Pass |
| T11 | 경계 | 〃 | image: 완전 투명 PNG(초록 RGB, alpha 0) | 검사 제외 후 판정 불가 — FAIL 또는 명시 메시지 | **Fail** (BUG-2) |
| T12 | 경계 | 〃 | image: 위쪽 절반만 투명한 초록 | 불투명 부분만 계산해 FAIL | Pass |
| T13 | 경계 | 〃 | image: 회색 100x100 + 초록 1픽셀(0.01%) | 면적 비율 기준이면 PASS | **Fail** (BUG-1) |
| T14 | 경계 | scene 가짜 | 어둠 65% + 주황 10% | PASS | Pass |
| T15 | 경계 | 〃 | 어둠 65% + 초록 / 보라 10% | FAIL(금지 색상) | Pass |
| T16 | 경계 | 〃 | 어둠 30% | FAIL | Pass |
| T17 | 경계 | 〃 | 어둠 30%, 파일명 `Cam_Close_x` | PASS(비율 생략) | Pass |
| T18 | 경계 | 〃 | 유채색 빛 40% | FAIL | Pass |
| T19 | 경계 | 〃 | 빨강 hue 0° · 350° · 359°(감싸기) | WARN 빨강 100% | Pass |
| T20 | 정상 | 실제 파일 | `--mode image "Assets/06. Sprites/Portraits"` | 동작, 종료 코드 | Pass — 한냐 2장 FAIL(원색 18~19%) · 키라 7 · 오노 5 PASS, exit 1. Violations 문서와 일치 |
| T21 | 정상 | Tutorial 씬 열림 | `ArtSceneCheck.Run()` eval | `Temp/ArtCheck/Tutorial/`에 PNG 13장, 콘솔 결과 | Pass — 13장 생성(17:20 갱신), `[ArtCheck] 13장 검사` 로그 1건 |
| T22 | 정상 | 〃 | 실행 전후 `Resources.FindObjectsOfTypeAll<GameObject>` · 카메라 수 · 씬 루트 수 | 동일 | Pass — 6826 / 3 / 13 전후 동일(임시 카메라 정리됨) |
| T23 | 정상 | 〃 | 실행 전후 `Scene.isDirty` | 새로 dirty 만들지 않음 | **미확인** — 시작 전부터 dirty=True라 구분 불가. `dirtyID` 리플렉션도 int.Max로 고정돼 무의미. 깨끗한 씬에서 재시험 필요 |
| T24 | 정상 | 〃 | 저장된 PNG에 `--mode scene` 실행 | 콘솔 결과와 같은 PASS/FAIL, exit 1 | Pass — 콘솔(FAIL 7)과 같음. 메뉴 실행 시 클로즈업 3종(FaxClose · FaxInsert · Walkman)은 비율 생략 처리됨 |
| T25 | 경계 | 폴더 | 빈 폴더를 scene 모드로 실행 | 경고 또는 실패 | **Fail** (BUG-4: 아무 출력 없이 exit 0) |
| T26 | 경계 | 경로 | 없는 파일 경로 | 오류 메시지 | 부분 Pass — 스택트레이스로 종료(exit 1). 사용자 메시지는 없음 |
| T27 | 회귀 | 문서 | 루트 CLAUDE.md §13 · 폴더 트리, ShotStudio CLAUDE.md, Character_Brief 강조색, 두 Tripo 문서 머리 | Plan Step 5 내용 | Pass(정적 확인) |

## 버그

### BUG-1: 금지 색상 비율의 분모가 "채도 있는 픽셀"이라 1픽셀 초록으로도 실패한다
- 심각도: Major(규칙 위반 판정 오류, 오탐)
- 재현율: 3/3
- 환경: `art_check.py` image · scene 모드
- 재현 스텝: 1. 회색(100,100,100) 100x100 PNG의 한 픽셀만 (0,255,0)으로 바꿔 저장 2. `python Tools/ArtCheck/art_check.py --mode image <그 파일>`
- 기대 결과: 화면 면적의 0.01%이므로 PASS. 문서 §8 · JSON `image.forbiddenShareMax = 0.02`는 "금지 색상 비율"이고 문서 §2-2도 화면 비율 개념(Plan Step 4 "금지 색상 비율")
- 실제 결과: `hues green:100%`, `FAIL forbidden hue green 100.0% > 2.0%`, exit 1. scene 모드도 같은 구조(분모 = 유채색 빛 픽셀)
- 증거: `art_check.py` 66-80행 `hs = h[...]`로 거른 뒤 `hue_shares(rules, hs)`가 `len(hs)`로 나눔(51행 `total`)
- 추정 원인: 확인함 — 위 코드. 분모를 화면 전체 픽셀로 할지 "채도 픽셀"로 할지가 문서에 안 적혀 있다(문서 모호함, 아래 의견 1). 지금 Violations의 "초록 9.6%"도 전체 대비가 아니라 빛 픽셀 대비 값이다

### BUG-2: 완전 투명 이미지가 NaN 경고와 함께 PASS 한다
- 심각도: Minor
- 재현율: 1/1
- 재현 스텝: 1. alpha 0만 있는 PNG 저장 2. image 모드로 실행
- 기대 결과: 검사할 픽셀이 없다고 알리거나 FAIL(Plan: "투명 픽셀 제외" 뒤 남는 게 없을 때의 처리는 미정의 — 의견)
- 실제 결과: `RuntimeWarning: Mean of empty slice`, `over-surface-saturation nan%`, `PASS`. scene 모드는 빈 배열 평균이 NaN이라 비교가 전부 거짓이 되어 역시 통과하거나 비정상 동작할 수 있음(미시험)
- 증거: `art_check.py` 25-30행 `rgb[alpha>0.5]` 뒤 길이 0 처리 없음

### BUG-3: 문서가 "화면 외곽선도 JSON을 읽는다"고 쓰지만 읽는 곳이 없다
- 심각도: Trivial(문서-구현 불일치)
- 환경: 정적 분석(grep)
- 기대 결과: `ArtDirection.md` 머리말 "생성 도구는 이 JSON에서만 프롬프트 · 색을 읽는다(Character Shot Studio · 에셋 파이프라인 · 화면 외곽선)"; Plan Step 3 읽는 쪽에 `_LineColor` 포함
- 실제 결과: `ArtDirectionData`를 쓰는 곳은 `ShotStyleProfile` 하나뿐이다. 에셋 파이프라인 · 화면 외곽선은 아직 없거나 다른 Plan(결정 4의 구현 순서)이므로 의도적일 수 있다. 문서에 "예정"이라고 적어야 사실과 맞는다

### BUG-4: 검사 대상이 없을 때 종료 코드 0, 출력 없음
- 심각도: Minor
- 재현율: 1/1
- 재현 스텝: 빈 폴더를 `--mode scene`으로 실행
- 기대 결과: "PNG 없음" 경고(렌더 실패 시 `ArtSceneCheck`는 폴더가 비어도 통과로 보임. 단 메뉴는 count==0이면 따로 경고하므로 영향은 제한적)
- 실제 결과: 아무것도 출력하지 않고 exit 0
- 증거: `art_check.py` 100-112행 루프가 0회 돌고 `sys.exit(0)`

### BUG-5: JSON 부재 시 `ArtDirectionData.Load()`가 호출마다 경고를 낸다
- 심각도: Trivial
- 재현: T04 상황에서 `ShotGenerator`가 속성을 몇 번씩 읽으므로 한 번 생성에 경고가 수십 줄 반복될 수 있다(반복 횟수는 미측정 — 추측)
- 증거: `ArtDirectionData.cs` `Load()` — 없을 때 캐시 없이 매번 `LogWarning`

### BUG-6: 예비 필드(프로필 에셋 · `ShotStudioAssets`)의 부정 태그가 JSON보다 짧다
- 심각도: Trivial
- 실제: 예비 부정 태그에 `purple lighting, pink lighting, rim light`가 없다(`ShotStudioAssets.cs:63`). JSON이 없을 때만 쓰이므로 영향은 낮지만 "규칙은 한 곳" 원칙과는 어긋난다

## 의견(근거 없는 기대 — 버그 아님)
1. 금지 색상 · 빛 비율의 분모(전체 픽셀 vs 채도 픽셀)를 문서 §2-2 · §8에 명시하면 좋겠다.
2. `image.surfaceSaturationMax`(0.45)는 계산해서 출력만 하고 PASS/FAIL에 반영하지 않는다(`art_check.py` 69-71행). 문서 §2-2는 "표면은 채도 0.45 이하"를 규칙으로 쓴다. 의도적이면 문서에 "정보용"이라고 적을 것.
3. 노랑 경고 임계(5%)가 스크립트에 하드코딩(JSON에 없음). 변경 절차(문서 → JSON → 검사)에서 빠지기 쉽다.
4. 클로즈업 예외가 파일명 부분 문자열(`Close` 등)이라 `Disclosed` 같은 이름에도 걸린다. 현재 씬 이름에는 문제 없음.
5. `ArtSceneCheck`는 열린 씬 중 활성 씬 이름으로만 폴더를 만든다(가산 로드 씬의 `Cam_`도 같이 섞임), `FindObjectsByType` 순서는 비결정적이라 출력 순서가 매번 다를 수 있다.

## 확인하지 못한 것
- T23 씬 dirty 신규 발생 여부(위).
- 플레이 중 캡처 기준 장면 판정(Violations 문서가 이미 한계를 적음). `Explore_Tutorial` · `BattleScene` · `Explore_Stage1` 장면 검사는 씬 전환 금지로 하지 않음.
- 인물 등신 수치의 재측정(문서 값만 JSON과 대조).
- `art_check.py`의 PIL/numpy 의존성은 이 PC에는 설치돼 있으나(`Python310` 사용자 site-packages) 다른 PC 기준 문서화는 확인하지 않음.

---

## 재검증 결과 (BUG-1~6 수정 후)

> 환경 동일(Tutorial 씬 열림, 저장 · 전환 안 함). 컴파일 오류 없음(`recompile_status` completed). 코드 수정 없음. JSON 이름 변경 시험은 같은 호출 안에서 원복(`git status` 변경 없음).

| 버그 | 케이스 | 결과 |
|---|---|---|
| BUG-1 | 회색 + 초록 1픽셀(image) | Pass — PASS, exit 0 |
| BUG-1 | 순수 초록(image) | Pass — FAIL(`100.0% of colored pixels, 100.00% of picture`) |
| BUG-1 | 가짜 장면 10장 | Pass — 초록 · 보라 · 어둠 부족 · 빛 과다 FAIL, 클로즈업 · 빨강 감싸기 · 주황 PASS (이전과 동일) |
| BUG-1 | Tutorial 장면 13장 | Pass — 이전과 같은 FAIL 7 / PASS 6. DropBack 초록 9.6%(화면 0.86%), OnoTalk 초록 1.3%(화면 0.35%) FAIL 유지. 출력에 두 비율이 같이 표시됨 |
| BUG-1 | 포트레잇 폴더 | Pass — 한냐 2장 FAIL 유지, 키라 · 오노 PASS |
| BUG-1 | JSON · 문서 | Pass — `screen.forbiddenScreenMin` · `image.forbiddenScreenMin` = 0.002, `ArtDirection.md` §2-2 금지 색상 줄에 문구 있음 |
| BUG-2 | 완전 투명 PNG | Pass — `FAIL no visible pixels (fully transparent)`, 경고 없음 |
| BUG-3 | 머리말 | Pass — "지금 읽는 곳은 Character Shot Studio, 에셋 파이프라인 · 화면 외곽선은 구현할 때 연결"로 고쳐짐 |
| BUG-4 | 빈 폴더 scene 모드 | Pass — `FAIL no png files found`, exit 1 |
| BUG-5 | JSON 이름 변경 후 `Prompt()` 5회 호출, 원복 후 정상 읽기, 다시 이름 변경 후 3회 | Pass — 경고는 각 부재 구간에 1건씩(총 2건), 파일이 생기면 정상 값 반환 |
| BUG-6 | `ShotStudioAssets.cs` 예비 `styleNegative` = JSON `illustration2D.negative` 문자열 비교 | Pass — 동일 |
| 의견 3 | `screen.limitedShareWarn`(0.05) JSON 존재, 노랑 WARN이 Tutorial 결과에 계속 나옴 | Pass |

미확인(변동 없음): `ArtSceneCheck` 실행 시 씬 dirty 신규 발생 여부, 다른 씬 장면 검사.
새 버그 없음.
