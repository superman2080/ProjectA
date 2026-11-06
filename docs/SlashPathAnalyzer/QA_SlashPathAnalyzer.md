# QA_SlashPathAnalyzer

- 대상: `Plan_SlashPathAnalyzer.md` (근거 `Research_SlashPathAnalyzer.md`, 가이드 `docs/!Guides/Guide_SlashPathTool.md`)
- 환경: Unity 6000.3.11f1 에디터(연결됨, 플레이 모드 안 씀 — 에디터 툴 기능이라 판정 씬·판정 윈도우와 무관). 리컴파일 없음.
- 실행 방식: `run_tests`(EditMode) + `eval`로 `SlashPathAnalyzer`·`SlashPath`·각 툴 창의 메서드를 직접 호출. 모달 확인 창(`ConfirmBake`의 `DisplayDialog`)은 자동화로 누를 수 없어 그 분기는 정적 분석으로만 확인했다.
- 분석 노브: 기본값(EditorPrefs 미변경). 노브 민감도는 코어(`SlashPath.Analyze`)에 설정 사본을 넘겨 확인했고 EditorPrefs는 건드리지 않았다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 굽기 판정·샘플러 공개 | 완료 | `WeaponBoneBaker.cs:194-201` `HasWeaponCurves`, `:403` `internal sealed class ClipSampler` |
| 2 코어 + 분석기 | 완료 | `SlashPath.cs:104` `Analyze(times, tip, pelvis, Settings)` — Plan 시그니처(`tip`만)와 달리 `pelvis` 인자가 하나 더 있다(분석기가 0 배열을 넘김, `SlashPathAnalyzer.cs:171`). 반환은 Plan의 `SlashAnalysis` 대신 `Report`+`SlashPath.Result`로 같은 정보를 든다. 동작상 차이 없음 |
| 2 프리팹 인스턴스 규율 | 완료 | `SlashPathAnalyzer.cs:185-227` `HideAndDontSave` + `finally` 파기 |
| 3 합성 궤적 유닛테스트 | 완료(부분 누락 2) | `SlashPathTests.cs` 23개 전부 통과. 누락: ① "2연속 스윙" 케이스 없음(3연속만, `:150-172`) ② 원호 스윙은 3방향만(`:114-116`). 노이즈·루트 이동 케이스는 허용오차 2샘플(`:147`)로 Plan "결과 불변"보다 느슨 |
| 4 Slash Path Tool 창 | 완료 | `SlashPathWindow.cs` — 표·썸네일(`:192-239`)·임팩트 보기(`:249-275`)·경고 열·확인 창 후 일괄 굽기(`:312`)·행 클릭 Ping(`:161`) |
| 5 적용 | 불일치(문서화됨) | `SlashPathAnalyzer.cs:318-374`. Plan은 라이브러리 원소에도 `EditorSetExtraImpacts` + `BeatClipSync.Notify`라고 썼지만 구현은 라이브러리에 Impact만 쓰고 `SyncLibrary`를 즉시 부른다. 추가 임팩트가 슬롯 소유라는 기존 규율(`ClipAlignment.EditorCopyLibraryOwned`)에는 구현 쪽이 맞고 가이드에 적혀 있다 — Plan 본문만 갱신하면 된다 |
| 5-1 라벨 | 완료 | `SlashPathAnalyzer.cs:236-253` |
| 6 Key Slash Tool 입구 | 완료 | `KeySlashToolWindow.cs:356-399` 후보 드롭다운 · `AutoImpact`, `:465` 버튼 |
| 7 Beat Clip Tool 입구 | 완료 | `BeatClipToolWindow.cs:645` 버튼, `:678-686` |
| 8 가이드·CLAUDE.md | 완료 | `Guide_SlashPathTool.md`, `CLAUDE.md:75`, `:165` |
| 범위 밖 변경 | 없음 | 런타임 코드·스키마 변경 없음(diff 확인) |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 에디터 | `run_tests` filter `SlashPath` (EditMode) | 23/23 통과 (Plan 검증 ①) | Pass (23/23) |
| TC-02 | 정상 | `Actions/Attack` 27클립 | 전 클립 `Analyze(clip, false)` | RoundKick 외 전부 분석 성공 | Pass (26 성공, RoundKick = "무기 커브 없음(굽기 안 함)") |
| TC-03 | 실패 | RoundKick 미굽기 | `Analyze(RoundKick, false)` → `WriteLabels` | 오류 행, 라벨 미변경 | Pass (라벨 `[]` 유지) |
| TC-04 | 정상 | RoundKick 미굽기 | `Analyze(RoundKick, true)` | 굽기 후 분석, `_Backup`에 원본 | Pass (`BakedNow`, 키 `6 → 9`, Impact 0.490, `Clip/_Backup/RoundKick_backup.anim` 생성, 되읽기 잔차 0.0082m) |
| TC-05 | 실패 | 굽기 확인 창 | `분석` → `굽지 않음` | 미굽기 클립은 오류 행, 체크박스 비활성 | 미실행(모달) — 정적 확인: `bake=false` → `Analyze`가 오류(`:153`), 행 체크 `DisabledScope(!r.Ok)`(`SlashPathWindow.cs:153`), 라벨 미변경(`:238`). 논리상 Pass |
| TC-06 | 경계 | FBX 내장 클립, 커브 없음 | `Analyze(Android_SkeletalMesh.fbx:Take 001, true)` | 굽지 않고 오류, 라벨 미변경 | Pass ("FBX 내장 클립은 굽기 불가 — .anim으로 복제하세요", 라벨 `[]`) |
| TC-07 | 정상 | LightAttk1에 `QaKeep`·낡은 `SlashKey2` | 27클립 분석+라벨을 2회 반복 | `Slash*`만 교체, 중복 없음, 다른 라벨 보존 | Pass (`[QaKeep, SlashKey6]`, Flurry_Slashes의 기존 `UnityAI` 보존, 2회째 중복 없음) |
| TC-08 | 정상 | TC-07 뒤 | 키 1~9마다 `FindAssets("l:SlashKey{N}")`·`Candidates(N)` vs 표의 키 N 행 | 정확히 같다 | Pass (9/9 키 일치) |
| TC-09 | 정상 | Key Slash Tool 편집 세션 | 키 1·5로 `SetPlayerClip(Swipe_9To1)` → `AutoImpact` | 편집 값만 채움, 키 불일치 경고, 에셋 무변경 | Pass (pImpact 0.669; 키 5에서 "경고: 감지 키 1 ≠ 편집 중인 키 5"; KeySlashSet dirty=false) |
| TC-10 | 정상 | 같은 세션 | 키 N 후보 목록 | `l:SlashKey{N}`와 같다 | Pass (키1 = Flurry_Slashes, SlashCombo, Swipe_9To1 / 키5 = MediumAttk1, StabInChest_Attempt). 드롭다운 자체의 그림·`(다단)` 표기는 화면 확인 안 함 |
| TC-11 | 정상 | Beat Clip Tool | `AutoImpact(LightAttk1)`, `AutoImpact(Flurry_Slashes)` | `editImpact`만 채움, 라이브러리 무변경 | Pass (editImpact 2.557, 라이브러리 dirty=false) |
| TC-12 | 정상 | MediumAttk3(라이브러리 + K5#2) | Undo 그룹 열고 `Apply` | 라이브러리·변주 기록, 연결 패턴 동기화 로그 | Pass (라이브러리 0.380→0.366, K5#2 Impact 0.366 + 추가 [0.142, 0.342], 콘솔 `[BeatClip] 'MediumAttk3' 변경 → 패턴 1개 · 슬롯 1개 동기화` / `Pattern(4, 1) · PlayerAttack`) |
| TC-13 | 정상 | TC-12 직후 | `Undo.PerformUndo()` 한 번 | 라이브러리·변주·패턴 슬롯이 한 번에 원복 | Pass (셋 다 0.380, 저장 후 파일이 백업과 바이트 동일) |
| TC-14 | 정상 | LightAttk1 K6#0에 절단면 1장 임시 주입 | `Apply` | 절단면 지움 + 재굽기 안내 | Pass (planes 1→0, 로그 "절단면 지움, Key Slash Tool '적용 + 굽기' 필요") |
| TC-15 | 경계 | TC-14 직후 | 같은 `Apply` 한 번 더 | 변주 "변화 없음" | Pass (변주는 "변화 없음". 라이브러리는 값이 같아도 다시 기록·로그 — 관찰 O-3) |
| TC-16 | 정상 | TC-15 | Undo 2회 | 절단면·Impact 원복 | Pass (planes=1, Impact 0.210) |
| TC-17 | 정상 | Slash Path Tool 창 | 메뉴로 열고 `RunAnalysis`(리플렉션), 첫 행 선택 후 Repaint | 27행, 요약 로그, 예외 없음 | Pass ("분석 27개 — 스윙 있음 27 · 오류 0", 새 콘솔 에러 없음). 창의 그림(썸네일·프리뷰) 자체는 화면 캡처를 못 해 눈으로 확인 안 함 |
| TC-18 | 회귀 | 기존 데이터 | 전 과정 후 `Assets/04. Datas` 백업 비교 | 바이트 동일 | Pass |
| TC-19 | 정상 | 27클립 | 사람 시각 검토(Plan 검증 ②) | 키 일치 ≥ 90%, 임팩트 ±2프레임 ≥ 90% | 미실행 — 판정표만 작성(아래). 수치 보조 근거 첨부 |
| TC-20 | 정상 | ② 결과 | 경고 유효성(Plan 검증 ③) | 틀린 클립 중 경고 비율 기록 | 미실행 — ② 판정 후 집계 |

## 실제 클립 시각 검토 (Plan 검증 ② — 사람 판정용)

분석일 2026-11-06, 기본 노브, `Actions/Attack` 27클립(RoundKick은 TC-04에서 지금 구움).

수치 보조 열(사람 판정 전 참고, 정답 아님):
- **중심거리**: 임팩트 프레임에서 칼끝의 화면 평면 거리(골반 + 0.3m 기준, m). 작을수록 "몸 앞 중앙을 지난다"에 가깝다. 단, 몸 중심은 진행 방향 성분만 0을 맞추므로 수직 성분이 남을 수 있다.
- **z**: 같은 프레임 칼끝 전방 거리(m). 음수 = 칼끝이 몸 뒤.
- **현/호**: 마지막 스윙의 시작→끝 직선 길이 ÷ 실제 경로 길이. 낮으면(≈0.35 미만) 경로가 고리를 그려 시작→끝 벡터로 정한 키가 불안정하다(관찰 O-1).
- **이름 표기·현재 마크**: 참고값. 차이는 자동 − 마크(초). ±2프레임 = ±0.017초.

| 클립 | 자동 키(스윙별) | 자동 Impact | 추가 | 경고 | 중심거리 / z | 현/호 | 이름 표기 | 현재 마크(차이) | 키 판정 | 임팩트 판정(어긋난 프레임) | 애매 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Attack_Combo_01_01_Key=1 | 4 | 0.157 | | 경계 방향 | 0.13 / 1.42 | 0.20 | 1 | K1#0 0.168 (−0.011) | | | |
| Attack_Combo_01_04_Key=4 | 6 | 0.127 | | | 0.19 / 1.31 | 0.64 | 4 | K4#0 0.133 (−0.006) | | | |
| Attack_Combo_02_02_Key=9 | 9 | 0.251 | | | 0.23 / 1.57 | 0.33 | 9 | - | | | |
| Attack_Combo_03_02_Key=9 | 8 | 0.337 | | 경계 방향 | 0.45 / 1.30 | 0.34 | 9 | K9#0 0.335 (+0.002) | | | |
| ChargeAttk | 6 | 1.112 | | | 0.48 / 1.44 | 0.13 | - | 라이브러리 1.088 (+0.024) | | | |
| Flurry_Slashes | 5 → 3 → 6 → 1 | 2.557 | 1.458, 1.933, 2.216 | | 0.94 / −0.13 | 0.53 | - | - | | | |
| HardAttk | 2 | 0.481 | | 경계 방향 | 0.33 / 1.33 | 0.44 | - | 라이브러리 0.465 (+0.016) | | | |
| KeySlash9_Iai | 1 → 9 | 0.272 | 0.092 | 폴백 · 경계 방향 | 0.27 / 1.42 | 0.68 | 9 | - | | | |
| LightAttk1 | 6 | 0.199 | | | 0.24 / 1.43 | 0.63 | - | 라이브러리·K6#0 0.210 (−0.011) | | | |
| LightAttk2 | 4 | 0.266 | | | 0.19 / 1.47 | 0.39 | - | 라이브러리 0.258 · K7#0 0.283 | | | |
| LightAttk3 | 3 | 0.272 | | 경계 방향 | 0.34 / 1.42 | 0.29 | - | 라이브러리·K3#0 0.276 (−0.004) | | | |
| LightAttk4 | 4 | 0.263 | | | 0.06 / 1.76 | 0.59 | - | 라이브러리 0.284 (−0.021) | | | |
| MediumAttk1 | 3 → 5 | 0.483 | 0.104 | 느린 임팩트 · 경계 방향 | 0.36 / 1.66 | 0.65 | - | 라이브러리·K5#0 0.468 (+0.015) | | | |
| MediumAttk2 | 8 | 0.608 | | | 0.59 / 0.89 | 0.17 | - | 라이브러리·K5#1 0.324 (+0.284) | | | |
| MediumAttk3 | 9 → 5 → 7 | 0.366 | 0.142, 0.342 | 폴백 · 경계 방향 · 느린 임팩트 | 0.14 / 1.39 | 0.57 | - | 라이브러리·K5#2 0.380 (−0.014) | | | |
| RollingAttack | 9 → 2 | 0.964 | 0.853 | | 0.12 / 1.25 | 0.98 | - | 라이브러리 1.000 (−0.036) | | | |
| RoundKick | 6 → 9 | 0.490 | 0.28 | 경계 방향 | - | 0.23 | - | 라이브러리 0.249 | | | |
| SideKick | 6 → 3 | 0.374 | 0.107 | 경계 방향 | 0.76 / −0.77 | 0.96 | - | 라이브러리 0.347 (+0.027) | | | |
| SlashCombo | 1 | 0.497 | | | 0.41 / 1.55 | 0.30 | - | 라이브러리 1.255 (−0.758) | | | |
| Stab_5 | 5 → 3 | 2.114 | 1.017 | 느린 임팩트 | 0.28 / 1.25 | 0.99 | 5 | 라이브러리 0.000 | | | |
| StabInChest_Attempt | 5 | 0.517 | | 느린 임팩트 · 경계 방향 | 0.21 / 1.50 | 0.47 | - | 라이브러리 0.532 (−0.015) | | | |
| StabInChest_Hit | 8 → 9 → 1 → 7 | 1.453 | 0.018, 0.753, 1.125 | 경계 방향 · 폴백 | 0.12 / 1.17 | 0.82 | - | 라이브러리 0.794 (+0.659) | | | |
| StabOnFloor | 5 → 2 → 6 | 1.396 | 0.267, 0.350 | 느린 임팩트 · 폴백 · 경계 방향 | 0.55 / −0.38 | 0.75 | - | 라이브러리 0.430 (+0.966) | | | |
| StrongAttk1 | 2 | 0.324 | | | 0.18 / 1.46 | 0.55 | - | 라이브러리 0.447 · K2#0 0.332 | | | |
| StrongAttk2 | 9 | 0.427 | | | 0.11 / 1.34 | 0.57 | - | 라이브러리·K8#0 0.460 (−0.033) | | | |
| Swipe_9To1 | 1 | 0.669 | | | 0.16 / 1.68 | 0.42 | 1 | 라이브러리 0.000 | | | |
| Swipe_DoubleTime | 6 | 0.690 | | 경계 방향 | 0.16 / 1.36 | 0.76 | - | 라이브러리 1.364 (−0.674) | | | |

집계(판정 후 채움): 스윙 있는 클립 27 · 키 맞음 __ / 틀림 __ / 애매 __ · 임팩트 ±2프레임 이내 __ · 틀린 클립 중 경고 붙음 __ / __.

보조 자료: 위 수치로 다시 그린 칼끝 경로 시트(창 썸네일과 같은 규칙 — 하늘색 = 마지막 칼질, 노랑 = 앞선 칼질, 초록 = 시작, 빨강 = 끝, 흰 X = 임팩트)를 QA 세션 임시 폴더에 만들어 봤다. 정식 확인은 `Tools/Slash Path Tool`의 썸네일과 `임팩트 보기`로 한다.

## 버그

### BUG-1: 연속 베기 클립에서 뒤쪽 칼질이 '준비·회수 동작'으로 빠져 판정 임팩트가 앞 칼질에 붙는다
- 심각도: Major(임팩트 오판 — 적용하면 결정타·절단·사망 정렬 앵커가 다른 칼질로 간다)
- 재현율: 3/3 (SlashCombo · Swipe_DoubleTime · MediumAttk2, 분석 반복해도 동일 — 결정적 계산)
- 환경: 에디터, `Tools/Slash Path Tool` 기본 노브(주 스윙 비율 0.7), 폴더 `Assets/05. Animations/Actions/Attack`
- 재현 스텝:
  1. `Tools/Slash Path Tool`을 연다.
  2. 폴더가 `Assets/05. Animations/Actions/Attack`인지 확인하고 `분석 (라벨 갱신)`을 누른다.
  3. `SlashCombo`, `Swipe_DoubleTime` 행의 `키`·`Impact / 추가` 열을 본다.
- 기대 결과: 두 클립 모두 칼질이 2회 이상 잡혀 마지막 칼질이 Impact, 앞 칼질이 추가 임팩트가 된다. 근거 — Research "여러 번 베는 클립" 절이 `SlashCombo`·`Swipe_DoubleTime`을 다중 히트 클립으로 명시하고 "다중 히트가 그대로 나온다"고 했다. Plan 알고리즘 6(마지막 스윙 → ImpactTime).
- 실제 결과:
  - SlashCombo: 스윙 1개(키 1, Impact 0.497, 추가 없음). 칼끝 속도 극대가 0.483(122.5 m/s) 외에 0.017(67.4) · 0.117(76.6) · 0.717(56.6) · 1.183(54.1) · 1.217(50.2)에 있는데 전부 122.5 × 0.7 = 85.8 미만이라 버려진다. 손 마크 1.255(참고).
  - Swipe_DoubleTime: 스윙 1개(Impact 0.690). 두 번째 칼질 1.333(49.7 m/s, 칼끝 전방 z 1.25)이 82.1 × 0.7 = 57.5 미만이라 버려진다. 손 마크 1.364(참고). 주 스윙 비율 0.5로 내리면 `6 → 6`, Impact 1.323이 나온다.
  - MediumAttk2: 클립 최대가 13.1 m/s뿐인데 0.325(8.9 m/s, 칼끝이 중심 근처 (0.11, 0.17, 1.19))의 찌르기가 비율 0.68로 문턱에 걸려 빠지고, 클립 끝까지 이어지는 0.533~0.783 구간(끝 프레임 속도 8.5 m/s — 클립이 움직이는 중에 끝난다)이 유일한 스윙이 되어 Impact 0.608(그 순간 중심거리 0.59m). 손 마크 0.324(참고).
- 증거: `eval`로 `SlashPath.Speeds` 극대값 덤프(위 수치), 노브 민감도 — 주 스윙 비율 0.5에서 Swipe_DoubleTime은 바로잡히지만 LightAttk4가 `2→4→8`·Impact 0.686, SideKick이 Impact 0.628로 바뀌고, 0.4에서야 SlashCombo가 Impact 1.196이 된다(그때 Flurry_Slashes는 3.817로 밀린다).
- 추정 원인(수치로 확인): `SlashPath.cs:126` — 주 스윙 판정 `peak >= max * s.MainSwingRatio`가 **클립 전체 최대 속도** 하나를 기준으로 한다. 마지막 칼질이 첫 칼질보다 약한 콤보는 진짜 칼질과 회수 동작을 이 비율로 가를 수 없고, 노브 하나로는 한쪽을 고치면 다른 클립이 깨진다. 경고(느린 임팩트·폴백·경계 방향)도 셋 다 안 붙어서(MediumAttk2·SlashCombo·Swipe_DoubleTime 경고 없음) Plan 검증 ③이 요구하는 "의심 행 골라내기"를 통과해 버린다. 해결 방향은 구현 담당 판단이다(예: 이웃 스윙 대비 비율, 칼끝 전방 성분·중심 통과 여부로 회수 동작 판별).

### BUG-2: 굽기 확인 창이 굽지 못하는 FBX 내장 클립까지 "굽습니다" 목록에 넣는다
- 심각도: Minor
- 재현율: 정적 분석(모달이라 자동 클릭 불가 — 화면으로 확인 안 함)
- 환경: 에디터, `Tools/Slash Path Tool`, 무기 커브가 없는 FBX 내장 클립이 든 폴더(예: `Assets/03. Prefabs` — `Android_SkeletalMesh.fbx`)
- 재현 스텝:
  1. `Tools/Slash Path Tool`의 폴더를 `Assets/03. Prefabs`로 바꾸고 `무기 본 자동 굽기`를 켠다.
  2. `분석 (라벨 갱신)`을 누른다.
  3. 뜨는 "무기 본 굽기" 확인 창의 목록을 본다.
- 기대 결과(의견): 굽기가 불가능한 FBX 내장 클립은 "굽습니다" 목록에서 빠지거나 따로 표시된다. 가이드 "FBX 안의 클립은 굽기를 못 한다"와 확인 창 문구가 일치해야 한다.
- 실제 결과(코드 기준): `SlashPathAnalyzer.ConfirmBake`(`:127`)가 `!HasWeaponCurves`만 거르므로 FBX 클립도 "N개를 굽습니다"에 들어간다. `굽고 분석`을 눌러도 그 클립은 `Analyze`(`:154`)에서 오류 행이 된다(TC-06에서 오류 처리 자체는 확인). 결과는 안전하지만 확인 창이 사실과 다른 개수를 말한다.
- 증거: `SlashPathAnalyzer.cs:127`, `:154`
- 추정 원인: 위 코드 확인으로 확정.

### BUG-3: FBX 내장 클립의 라벨이 클립이 아니라 FBX 파일 단위로 붙는다(잠재)
- 심각도: Trivial(현재 데이터로는 발현 안 함)
- 재현율: 라벨 저장 동작은 1/1 확인, 충돌 시나리오는 미재현(조건을 만족하는 에셋이 없다)
- 환경: 에디터, 무기 커브가 구워진 **클립 2개 이상을 가진 FBX**(현재 프로젝트에 0개 — 클립 2개 이상 FBX가 없고, FBX는 굽기도 불가)
- 재현 스텝: 1. 클립 A·B가 든 FBX에 무기 커브가 있다고 하자. 2. `분석`. 3. Project 창에서 `l:SlashKey{A의 키}` 검색.
- 기대 결과(의견): 클립마다 자기 키 라벨. Plan Step 5-1("분석이 끝난 클립마다 라벨").
- 실제 결과: `Android_SkeletalMesh.fbx`의 하위 클립에 `SetLabels`를 하면 메인 에셋에 붙는다(`GetLabels(main)` = 같은 값, 확인 후 원복). 따라서 같은 FBX의 클립들은 마지막에 분석된 클립의 라벨로 덮이고, `Candidates`의 `LoadAssetAtPath<AnimationClip>`(`:260`)는 첫 클립만 돌려준다.
- 증거: `eval` — 하위 클립에 `QaSubA` 설정 → `main=[QaSubA]`, `FindAssets("l:QaSubA t:AnimationClip")` = 1, 로드 결과 `Take 001`. 직후 라벨 제거.
- 추정 원인: Unity 라벨이 에셋(.meta) 단위라는 엔진 동작. 가이드가 FBX 클립은 `.anim` 복제를 권하므로 실무 영향은 작다 — 기록용.

## 관찰 (버그 아님 / 의견)
- **O-1 고리 경로의 키 불안정(검증 ③ 보강 후보)**: 키는 Plan 정의대로 스윙 시작→끝 벡터로 정한다. 그런데 마지막 스윙의 현/호 비율이 0.35 미만인 클립이 8개(Attack_Combo_01_01 0.20 · ChargeAttk 0.13 · MediumAttk2 0.17 · RoundKick 0.23 · LightAttk3 0.29 · SlashCombo 0.30 · 02_02 0.33 · 03_02 0.34)이고, 그중 `경계 방향` 경고가 붙은 것은 4개뿐이다. 마지막 1/4 구간의 진행 방향으로 잰 키는 이 8개 중 6개에서 표시 키와 다르다(예: ChargeAttk 6 vs 9, LightAttk3 3 vs 7). 사람 판정에서 이 행들이 틀리면 "현/호 비율 낮음" 경고를 추가할 근거가 된다.
- **O-2 클립 시작 0초의 스윙**: MediumAttk1(0.00~0.16) · StabInChest_Hit(0.00~0.07, 추가 0.018) · StabOnFloor(0.00~0.12)의 첫 스윙이 클립 첫 프레임에서 시작한다. 루프 경계·초기 포즈 블렌드의 흔적인지 사람이 볼 만하다. 이런 추가 임팩트가 Start 트림보다 앞이면 `ClipAlignment`가 런타임에 경고·폐기한다.
- **O-3 라이브러리 적용은 변화가 없어도 다시 쓴다**: KeySlashSet 변주는 "변화 없음"을 거르지만 라이브러리 원소는 같은 값도 매번 기록·저장·로그한다(TC-15). 무해하다.
- **O-4 절단면이 원래 0장이어도 "절단면 지움" 로그**: 현재 KeySlashSet 변주 11개 전부 `bladePlanes` 0장이라 실제로 지울 것이 없는데도 안내가 나간다(재굽기 안내는 Impact가 바뀌었으니 맞다).
- **O-5 Undo는 메모리만 되돌린다**: `Apply`가 `SaveAssetIfDirty`로 바로 디스크에 쓰므로, Undo 뒤 다시 저장하기 전까지 디스크에는 적용값이 남는다(TC-13에서 저장 후 바이트 동일 확인). Unity 일반 동작이라 기록만.
- **O-6 이름 표기와 다른 키**: 참고값 대비 Attack_Combo_01_01(1→4), 01_04(4→6 — 좌우 반대), 03_02(9→8), Stab_5(대표 키 3 — 뒤의 칼질 2.114가 마지막이라서) 4건. 정답 여부는 시각 판정으로 정한다.
- 실측 칼끝 최고 속도가 122.5 m/s(SlashCombo)까지 나온다 — 가이드 "60~130 m/s"와 일치.

## 데이터 원복 확인
- `적용` 테스트(TC-12~16) 전 `Assets/04. Datas` 전체를 세션 임시 폴더에 백업했다.
- TC-12·13: Undo 후 `SaveAssetIfDirty` → 백업과 **바이트 동일**(diff 0).
- TC-14~16: Undo 2회 후, 디스크에 남은 적용값 5개 파일(`BeatClipLibrary.asset`, `KeySlashSet.asset`, `Pattern(2, 4, 6)`, `Pattern(3, 4, 5)`, `Pattern(8, 4, 0)`)을 백업으로 덮어쓰고 `ImportAsset(ForceUpdate)` → 백업과 **바이트 동일**, 메모리 값 K6#0 0.210·절단면 0장·라이브러리 0.210 확인. 이 과정에서 `Undo.ClearAll()`을 불렀다(에디터 Undo 기록이 비워졌다).
- 임시로 주입한 절단면 1장·`QaKeep` 라벨·FBX `QaSubA` 라벨은 전부 제거했다.
- 남긴 변경(허용 범위): `Actions/Attack` 27클립 `.meta`의 `Slash*` 라벨(diff는 라벨 줄 추가뿐), `RoundKick.anim` 자동 굽기 + `Assets/05. Animations/Clip/_Backup/RoundKick_backup.anim`.
- Key Slash Tool·Beat Clip Tool의 `자동 임팩트`는 편집 값만 채웠고 `적용`/`Apply`는 누르지 않았다(두 에셋 dirty=false 확인). 코드·씬은 수정·저장하지 않았다.

## 확인하지 못한 것
- 모달 확인 창(`ConfirmBake`)의 거절/수락 클릭 — 정적 분석으로 대체(TC-05).
- 창 화면 그림(썸네일·`임팩트 보기` 프리뷰·후보 드롭다운의 `(다단)` 표기) — 에디터 창 캡처 수단이 없어 눈으로 보지 못했다. 그리기 경로 실행 중 예외는 없었다(TC-17).
- Plan 검증 ②③ 판정 — 위 표의 판정 칸은 사람이 채운다.

---

## 재검증 (2026-11-06) — BUG-1~3 수정분 · Step 9 FBX 복제 · Step 10 제자리 재생

- 환경: Unity 6000.3.11f1, 편집 모드(플레이 안 씀 — 에디터 툴 기능이라 판정 씬과 무관). 리컴파일 없음. 노브는 기본값(EditorPrefs 미변경).
- 경과: 1차 시도에서 `run_tests`가 에디터 MCP를 멈춰 정적 분석만 남겼었다. 복구 뒤 아래를 eval로 **실행 확인**했다. 유닛테스트는 eval 리플렉션으로 돌렸다.
- 모달 확인 창(`ConfirmBake`·제자리 재생 확인)은 자동화로 누를 수 없어 그 앞뒤 함수를 직접 불렀다.

### 수정 대조
| 항목 | 상태 | 근거 |
|---|---|---|
| BUG-1 칼질 = 적 자리를 지나는 스윙 | **수정 확인** | `SlashPath.cs:163-164` Strike 판정(`StrikeReach` 0.8 · `StrikeRadius` 0.5 · `StrikeMinRatio` 0.4 · 폴백 아님), `:168-177` 칼질이 없을 때만 `MainSwingRatio` 속도 규칙 + `UsedSpeedRule`, `:194-195` `DroppedAfterImpact`. 경고 문구 `SlashPathAnalyzer.cs:69-70`. 노브 4개 창 노출 `SlashPathWindow.cs:134-137`. 테스트 3건 추가 |
| BUG-1 대상 3클립 | **수정 확인(실측)** | Swipe_DoubleTime `6 → 6`, Impact **1.323** + 추가 0.690(손 마크 1.364). MediumAttk2 키 5, Impact **0.333**(손 마크 0.324, 앞 QA 0.608). SlashCombo `7 → 6 → 1 → 6`, Impact 0.717 + 추가 [0.011, 0.124, 0.497], 경고 `뒤에 뺀 칼질` — R-O3 참고 |
| BUG-2 굽기 확인 창에서 FBX 제외 | 수정 확인(코드) | `SlashPathAnalyzer.cs:149` `IsAnimAsset(c) && !HasWeaponCurves(c)` |
| BUG-3 라벨은 .anim에만 | 수정 확인(실측) | `:464`. `Normal` 폴더 FBX 13클립을 창의 `RunAnalysis`로 분석한 뒤 외부 팩 `.meta` 246개 해시가 불변 |
| Step 9 복제 · 표식 · 중복 금지 · 동명 처리 · 제외 토글 | 완료(실측) | RV-06~10 |
| Step 10 경고 조건 · 버튼 범위 · 공용 프리뷰 | 완료(실측) | RV-11~13 |

### 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| RV-01 | 회귀 | 에디터 | `SlashPathTests` eval 리플렉션 실행 | 32/32 | **Pass**(ComboRules 16과 함께 48/48) |
| RV-02 | 회귀 | `Actions/Attack` | SlashCombo · Swipe_DoubleTime · MediumAttk2 `Analyze` | 뒤 칼질이 잡힘 / 대표 = 마지막 칼질 | **Pass**(수치는 위 표) |
| RV-03 | 회귀 | 같음 | 47클립 분석 | 정면 칼질이 없는 클립에 `속도 규칙` | **Pass** — 9클립(Air_Attack_01·03·05_In·05_Loop·06_Out, Attack_Combo_02_04·03_01, SideKick, StabOnFloor) |
| RV-04 | 실패 | FBX 미굽기 | `ConfirmBake` 목록 | FBX 제외 | 정적 Pass(모달) |
| RV-05 | 실패 | FBX 클립 분석 | `WriteLabels` | FBX `.meta` 불변 | **Pass**(RV-06 실행 뒤 해시 불변) |
| RV-06 | 정상 | `.../School_Katana_Girl/Animations/Normal`, `이미 복제된 FBX 클립 제외` 켬 | 창 인스턴스의 `RunAnalysis` | 복제본이 있는 FBX 클립은 표에서 빠지고 개수 로그 | **Pass** — 16클립 중 13행. 로그 "이미 복제본이 있는 FBX 클립 3개는 표에서 뺐습니다". 빠진 3개 = Die·Run·Walk(이름 일치 — R-O1) |
| RV-07 | 정상 | 같음, 토글 끔 | `CopyIndex.Find` | 기존 복제본 + 이름 일치 표시 | **Pass**(로직) — Die → `05. Animations/Dead/Die.anim`, Run·Walk → `Clip/Move/*.anim`, `byName = true`. Attack1 → 없음. 표 그리기 자체는 라벨을 쓰지 않으려고 돌리지 않았다 |
| RV-08 | 정상 | 복제 폴더를 임시 폴더로 | Attack1 `CopyFromFbx` | `.anim` 생성, userData `SlashPathSource:FBX GUID/Attack1`, 설정 유지 | **Pass** — `SlashPathSource:8880d032…/Attack1`. 이 팩 클립은 원래 XZ 분리·루프 꺼짐이라 설정 변경 없음(제자리 맞추기는 RV-11에서 따로 확인) |
| RV-09 | 경계 | RV-08 직후 | 같은 클립 다시 복제 · 복제본 이름을 바꾼 뒤 다시 복제 | 새로 안 만듦 | **Pass** — "이미 있음 — …/Attack1.anim (복제 안 함)", 이름 변경 뒤에도 "이미 있음 — …/QA_Renamed.anim"(표식으로 찾음) |
| RV-10 | 경계 | 색인에 다른 원본 표식의 `Attack2` 클립을 넣음 | Attack2 `CopyFromFbx` | `FBX이름_클립이름` | **Pass** — `Attack2_Attack2.anim` |
| RV-11 | 정상 | `Attack_Combo_03_02_Anim` 임시 사본에 XZ 굽기·keepXZ·Loop·회전 굽기·Y 굽기를 켬 | `Analyze` → `MakeInPlace` → Undo | 경고 후 XZ 2개·Loop만 참조값, 회전·Y 그대로, Undo로 원복 | **Pass** — 경고 `루트 이동 구워짐 (2.1m) · 루프 켜짐`. 맞춘 뒤 xz=False·keepXZ=False·loop=False, **rot=True·y=True 유지**, 실측 이동 2.09 → 0.16m, 경고 사라짐. Undo → xz=True·loop=True |
| RV-12 | 경계 | XZ가 참조와 다르지만 실측 이동이 작은 클립 | `Analyze` | `루트 이동 구워짐` 없음 | **Pass** — SlashCombo(0.14m)·Flurry_Slashes(0.25m) 둘 다 `xzMatch = false`인데 경고 없음 |
| RV-13 | 회귀 | 공용 프리뷰 `ClipMarkPreview.Sampler`(리플렉션) | 플레이어 프리팹으로 21프레임 샘플링, 골반 수평 이동 비교 | 런타임 경로와 같다 | **Pass** — Attack_Combo_03_02(XZ 분리) PlayableGraph **0.16m** / `SampleAnimation` 2.09m. XZ를 구운 사본은 둘 다 2.09m(정상 — 포즈에 구워짐). Swipe_9To1 0.18 / 0.23. Key Slash Tool·Beat Clip Tool 창 화면 자체는 보지 못했다 |

### 새 버그
없음.

### 관찰
- **R-O1 이름 일치의 근거는 이름 하나다**: `Normal` 팩의 `Die/Run/Walk`는 표식 없는 같은 이름 `.anim`과 길이까지 같다(FBX 프레임 85/20/34 ÷ 30fps = 2.833 · 0.667 · 1.133초). 실제로 이 팩에서 손으로 복제한 것으로 보여 오탐은 아니다. 다만 다른 팩에 같은 이름(예: `Idle`)이 있으면 다른 클립을 "이미 있음"으로 보고 **복제 경로가 막힌다**. 토글을 꺼도 복제 버튼이 안 남고(`SlashPathWindow.cs:388-392`), 표의 `이미 있음(이름 일치)` 표시가 그것을 알아챌 유일한 단서다.
- **R-O2 같은 이름의 `.anim`이 둘**: `SlashCombo.anim`이 `Actions/Attack`과 `Hovl Studio/.../Demo scene`에 있다. `CopyIndex.byName`은 먼저 찾은 쪽 하나만 든다. 지금 FBX `SlashCombo`가 없어 실해는 없다.
- **R-O3 SlashCombo 판정 임팩트(0.717)는 손 마크(1.255)와 여전히 다르다**: 그 뒤의 빠른 스윙(1.18~1.22초대)이 "적 자리를 안 지나서" 빠졌다. 대신 `뒤에 뺀 칼질` 경고가 붙어 Plan 검증 ③의 "의심 행 골라내기"는 된다. 어느 쪽이 맞는지는 썸네일·`임팩트 보기`로 사람이 판정할 일이다.
- **R-O4 `뒤에 뺀 칼질` 경고가 흔하다**: 47클립 중 14클립. 경고가 너무 흔하면 의심 신호로서 힘이 약해진다(의견).

### 원복
- 임시 폴더 `Assets/QA_SlashTmp`(복제본 `QA_Renamed`·`Attack2_Attack2`, 사본 `QA_Drift`)를 폴더째 지웠다.
- EditorPrefs `SlashPathAnalyzer.CopyFolder`는 원래 값(`Assets/05. Animations/Actions/Attack`, 기본값과 같다)으로 되돌렸다.
- 끝에 해시를 비교했다: `04. Datas`·`05. Animations` 1132개, 외부 팩 `.meta` 246개 모두 **변화 0**.

### 확인하지 못한 것
- 모달 확인 창의 클릭(RV-04 · 제자리 재생 확인 창).
- 창 화면(표·썸네일·프리뷰)의 그림 — 캡처 수단이 없다. RV-07의 토글 끔 상태 표는 기존 `.anim`에 라벨을 쓰게 되므로 돌리지 않았다.
