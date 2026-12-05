# QA_ExploreTutorialStreet

검증 대상: `docs/ExploreTutorialStreet/Plan_ExploreTutorialStreet.md` (Dress Alley · 건물 키트 · 생성 소품 · 벽등/간판 광원 · 환경광 하향)
환경: Unity 6000.3.11f1, 씬 `Explore_Tutorial`(판정 창 무관 — 탐색 씬), 플레이 모드 진입 1회(프레임 약 55fps 에디터), 리컴파일 없음. 씬은 저장하지 않았고, 확인용 변경(Dress Alley 재실행 · 임시 카메라 · 플레이 중 값)은 `OpenScene(Single)`로 디스크 상태로 되돌렸다(마지막에 `isDirty=false`). 스크린샷: `docs/ExploreTutorialStreet/QA_shots/`.
방식: 플레이 걷기는 Input System에 W / LShift / E 키 상태를 주입해 실제 `PlayerExploreMover` 경로로 걸었다. 숫자키 판정은 이 Plan과 무관해 다루지 않았다.

## Plan 대조

| Step | 상태 | 근거 |
|---|---|---|
| 1 검사 자리 | 완료 | `Alley/Cam_Alley_Start(0,2.3,-1.8) · Mid(0.3,2.3,10) · End(-0.2,2.2,22) · Up(0,1.6,6)` 씬에 존재(런타임 조회). 전/후 비교 이미지는 Plan에만 수치로 있고 파일은 확인 못 함(확인 필요). |
| 2 건물 모듈 | 완료(결함 1) | 파츠 27 · 모듈 14 재생성 결과 `kit.json`이 디스크와 동일(KIT_JSON_IDENTICAL). 프리팹 `03. Prefabs/AlleyKit/Mod_*`. **발광 재질 `_EMISSION` 키워드 누락 — BUG-3.** |
| 3 거리 소품 | 완료 | `06. Models/Props/Pipeline/Prop_*` 7종, 우산 제외(Plan에 명시). 배치된 소품 12개 전부 로드됨. |
| 4 배치 | 불일치 | 창 27(Win_* 27개 전부 비활성, 같은 자리) · 철문 · 계량기 · 발코니 5 + 계단 1 · 간판 2 · 지붕 난간/물탱크 18 · 전선 3 · 소품 12 · 벽등 4 = 84개(로그 `84개 배치`)는 Plan과 맞다. **걷기 영역(x ±1.6) 안에는 놓지 않는다는 요구와 불일치 — 소품 10/12개가 최대 0.52 m 침범(BUG-1).** 배치표 "검사"는 로그만 남기고 실패하지 않는다(`AlleyDressing.cs:251`). |
| 5 빛 · 환경 | 완료(회귀 결함) | 환경광 (0.05,0.055,0.09), 달빛 0.18, 벽등 나트륨 1.6 · 형광 0.45, 간판 1.4(청록/자홍) 런타임 확인. 추가 점광원 6개(`lights=6`) Plan과 일치. **환경광 하향이 새벽 사무실을 거의 검게 만든다 — BUG-2.** |
| 6 확인 | 완료(과장 없음) | Scene Check 재실행 결과가 Plan 기록과 일치(Start 67 · Mid 55 · End 56 PASS, Up 53 FAIL). 걷기 아래 TC로 확인. |
| 7 문서 | 완료 | `docs/TutorialScenario/Scenario_ExploreTutorial.md` · `docs/!Guides/Guide_AssetPipeline.md` 변경 존재(git status). 내용 정독은 안 함. |
| 범위 밖 | 해당 | `Tutorial.unity`는 1줄 변경(`outlineFeatureName: ScreenOutline`) — ScreenOutline 작업 흔적이며 이 Plan 산출물이 아님. `BattleScene.unity`도 수정 상태(이 Plan과 무관 추정, 확인 필요). `Explore_Tutorial.unity`는 +7372줄(건물 소품 · 조명). |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 플레이, PlayerStart (0,0,1) | W 걷기로 z≈14까지 → LShift 달리기로 `Trigger_Door` 근처(z 30.4)까지 | 막힘 없이 도달 | Pass. 7.9초 만에 도달, x 범위 -0.18 ~ 0.47(걷기 영역 ±1.6 안), 걷기 약 2.0 m/s · 달리기 약 7.0 m/s, 정지 구간 0회. 로그 `walk.log`. |
| TC-02 | 정상 | 도착 상태 | 도어 트리거 `Prompt_Door`(E 키캡) 표시 확인 → E 주입 | 키캡 표시, E로 시퀀스 시작 | Pass. 키캡 active(머리 위 z31.6), E 주입 후 키캡 사라지고 `DialogUI` 활성. 이후 시퀀스 진행은 보지 않았다. |
| TC-03 | 경계 | 소품 배치표 | `Dress Alley` 로그의 침범량 확인 | 걷기 영역 밖 | **Fail** (BUG-1). |
| TC-04 | 정상 | 플레이 | 플레이어가 소품 있는 벽 쪽(x ±1.1~1.6)으로 지나가는 모습 | 소품을 뚫지 않음 | 미실행(걷기는 중앙선 x≈0 위주). 이동은 `transform.position` 대입 + `ExploreWalkArea` 박스뿐이라 소품 충돌이 없다 — 코드 근거로 x 1.08까지 소품이 있으면 걷기 영역 끝(1.6)에서 겹친다(BUG-1에 포함). |
| TC-05 | 경계 | 임시 카메라, 스치는 각도 | 창(Lit/Dark/Grille) · 철문 · 발코니 · 간판 · 계단 · 배수구 덮개 · 지붕 난간/물탱크 12장 렌더(`QA_shots/Mod_*.png`) | 깜빡임 · 줄무늬 없음 | Pass(정지 이미지 한계: 깜빡임은 움직임이 필요, 줄무늬만 확인). 근접 정지 렌더에서 Z파이팅 줄무늬 없음. 플레이 걷기 중 캡처 2장(`walk_12/29`)에서도 없음. 움직이며 본 깜빡임은 미확인. |
| TC-06 | 회귀 | Blender 5.3, 원본 스크립트 | `--out <임시>`로 `kit_building.py` 재실행 | Z파이팅 검사 통과, 결과 동일 | Pass. `REPORT zfight pass`, `kit.json` 디스크 판과 동일. |
| TC-07 | 실패 | 임시 복사본 | 같은 파츠 2개를 겹친 모듈(`DrainCover` ×2, 오프셋 (0.1,0.1,0)) 추가 | 검사 실패, 내보내기 중단 | Pass. `ZFIGHT Mod_BadOverlap [coplanar faces at -0.005 / 0.020]`, `nothing exported`. |
| TC-08 | 실패 | 임시 복사본 | 벽 평면에 붙은 `DoorFrame`(gap 0) 모듈 추가 | 검사 판단 | 판단 보류. 검사를 통과했다. 뒷면(-Y)이라 컬링되어 Z파이팅이 아니므로 규칙 위반이 아닌 것으로 본다. 벽에 바깥을 향하는 평면(+Y, y=0) 파츠는 만들어 보지 않았다. |
| TC-09 | 회귀 | 씬 | `Dress Alley`를 연속 2회 실행 후 서명(Transform 284 · 위치 해시 · `Win_*` 비활성 27/활성 0 · `Dressing` 루트 1개 · 조명 6) 비교 | 동일 | Pass. 1회 · 2회 결과 동일, 디스크 저장본과도 위치 해시 동일, 침범 로그 3회 동일, `Win_*` 비활성이 중복되지 않음. |
| TC-10 | 정상 | 씬 | 메뉴 `Scene Check (open scenes)` | Cam_Alley 4장 결과 | Pass(Plan 기록과 일치): Start 67 PASS · Mid 55 PASS(문턱 0 여유) · End 56 PASS · Up 53 FAIL. End에 `WARN red 10%`(술집 벽, 경고만). |
| TC-11 | 정상 | 팔레트 | `Dressing` 렌더러의 재질 출처 열거 | 새 재질은 `PAL_*`만 | Pass(조건부). 모듈 재질 전부 `07. Materials/Palette/PAL_*`, 소품 7종은 `Pipeline/Prop_*.mat`(파이프라인 산출물). |
| TC-12 | 경계 | 팔레트 재질 | 발광 재질의 발광 세기 | 팔레트색 ×0.8, `_EMISSION` 켜짐 | **Fail** (BUG-3). 세기는 0.8배이나 키워드가 꺼져 있다. |
| TC-13 | 정상 | 시점 Mid/End | 골목 끝 술집 등불이 가장 밝은 지점인지 | 가장 밝음 · 따뜻함 | Pass(눈으로). Mid · End 모두 술집 격자창이 최고 밝기, 주황 등불이 이어짐. 단 Mid에서 오른쪽 형광 벽등의 흰 원이 면적이 가장 큰 밝은 영역으로 시선을 끈다(의견 OP-1). 수치(최대 휘도 위치)는 이미지 라이브러리가 없어 계산하지 못함. |
| TC-14 | 회귀 | `Bar` | `Cam_Bar_*` 3장 · 눈으로 | 이전과 큰 변화 없음 | Pass. Bar_Wide 정상 가독(`QA_shots/Cam_Bar_Wide.png`). 수치는 이전 기록 대비 dark 15→18%, 11→12%, 32→35%로 살짝 어두워졌고 모두 이전부터 FAIL. |
| TC-15 | 회귀 | `OfficeDawn`(비활성 오브젝트) | 임시로 활성화 후 `Cam_KiraOffice` 위치에서 새 환경광 / 옛 환경광 비교 렌더 | 가독성 유지 | **Fail** (BUG-2). |
| TC-16 | 회귀 | git | `Tutorial.unity` 변경 | 이 Plan 때문에 안 변함 | Pass. diff 1줄(ScreenOutline 설정). `Explore_Tutorial` 환경광 · 달빛 외 `Tutorial` 설정은 안 바뀜. |
| TC-17 | 성능 | 플레이, z=12 | UnityStats 4초 평균, Dressing 켬/끔 | 골목 추가분 15만 삼각형 이하 | Pass. 켬: 삼각형 240,599 · 배치 217 · SetPass 44 · 약 107fps(에디터). 끔: 211,527 · 129 · 42 · 약 105fps. 추가 가시 삼각형 약 2.9만, 배치 +88. `Dressing` 전체 삼각형(시야 밖 포함) 50,610. 그림자 캐스터 0(점광원 그림자 없음), `Light` 총 15개. |
| TC-18 | 경계 | 씬 | `Dress Alley` 로그 경고 | 배치 실패 경고 없음 | Pass(현재 로그). 과거 로그에는 `Mod_SignCyan 자리 막힘`이 있었으나 현재 코드는 간판 2개를 모두 배치(런타임에 존재). |

## 버그

### BUG-1: 거리 소품이 걷기 영역(x ±1.6)을 최대 0.52 m 침범 — Plan "걷기 영역 안에는 놓지 않는다" 위반
- 심각도: Minor(걷기는 막히지 않음, 시각 겹침 · Plan 불일치)
- 재현율: 3/3회(Dress Alley 3회 모두 같은 로그)
- 환경: `Explore_Tutorial`, 편집 모드에서 메뉴 `Tools/Explore Tutorial/Dress Alley`
- 재현 스텝: 1. `Explore_Tutorial`을 연다. 2. 메뉴를 실행한다. 3. 콘솔에서 `[AlleyDressing] … 걷기 영역으로 N m 들어옴` 확인.
- 기대 결과: 소품이 걷기 영역 밖(Plan Step 4 "걷기 영역(x ±1.6) 안에는 놓지 않는다(배치표 검사)").
- 실제 결과: 12개 중 10개가 침범 — GarbageBags 0.52(z 6.6) · 0.52(z 23.2), CardboardBoxes 0.46(z 9.8) · 0.32(z 26.4), BeerCrates 0.30 · 0.20, TrashCan 0.26, ACUnit 0.24 · 0.24, Bicycle 0.06. 플레이어는 위치 대입으로 걷고 소품 충돌이 없어(`PlayerExploreMover` + `ExploreWalkArea`) 벽 쪽 x 1.1~1.6으로 가면 소품을 뚫는다. 중앙(x≈0)으로 걸으면 침범 안 보임(TC-01).
- 증거: 콘솔 `[AlleyDressing] Prop_GarbageBags z 6.6: 걷기 영역으로 0.52 m 들어옴…`, 소품 바운드 `Prop_GarbageBags x[-1.98,-1.08]`. 코드 `Assets/02. Scripts/Props/Editor/AlleyDressing.cs:251`(로그만, 실패 없음).
- 추정 원인: 소품 모델 폭(0.6~0.9 m)이 벽-영역 거리(0.4 m)보다 크다. 검사가 로그뿐이라 Plan의 "배치표 검사"가 걸러내지 못한다. (확인한 사실 / 원인은 코드 읽기에 의한 추정)
- 보류 결정: 걷기 영역 박스(`WalkArea_Alley`)를 좁힐지, 소품을 줄일지는 의견 사항.

### BUG-2: 환경광 하향으로 새벽 사무실(`OfficeDawn`)이 거의 검게 변함
- 심각도: Major(규칙 위반 아님이지만 Plan Step 6 회귀 확인 대상 · 장면 가독성 손실). 단 재현은 임시 카메라이며 실제 시퀀스 카메라 · 볼륨으로는 못 봤다.
- 재현율: 2/2회(새/옛 환경광 렌더 각 1회, 결정적)
- 환경: `Explore_Tutorial`, 편집 모드. 씬 환경광 `ambientLight` (0.05,0.055,0.09) vs 옛값 (0.12,0.13,0.20).
- 재현 스텝: 1. 임시로 `OfficeDawn`(기본 비활성, x=+80)을 켠다. 2. `Cam_KiraOffice` 위치(81.9,1.35,-60)에서 카메라 렌더. 3. `RenderSettings.ambientLight`를 새 값 → 옛 값으로 바꿔 두 장 비교. 4. 씬은 저장하지 않고 원복.
- 기대 결과: 사무실이 이전처럼 읽혀야 한다(팩스 · 책상 · 블라인드).
- 실제 결과: 새 환경광 평균 휘도 0.014 · 어둠 91%(`QA_shots/office_new.png`, 가로 띠 하나만 보임). 옛 환경광 0.212 · 어둠 11%(`QA_shots/office_old.png`, 책상 · 팩스 · 블라인드 보임). 사무실 안 조명은 `Light_Fluorescent`(스팟 6 m) · `Light_NeonSpill`(약 3 m) · `Light_Burn`(1.5 m)뿐이라 환경광에 의존하던 면이 사라진다.
- 증거: `docs/ExploreTutorialStreet/QA_shots/office_new.png` · `office_old.png`. 설정은 `git diff`로 확인(`m_AmbientSkyColor 0.12,0.13,0.2 → 0.05,0.055,0.09`, 달빛 0.35→0.18). `Scene Check`의 `Cam_KiraOffice`는 사무실이 비활성이라 100% 검정 FAIL로 나와 이 문제를 못 잡는다(원래부터 FAIL).
- 추정 원인: 환경광이 씬 전체 하나뿐이라 골목 전용 하향이 같은 씬의 사무실 · 술집에도 적용됨. 술집은 자체 조명이 강해 영향이 작다(TC-14). 추측: 사무실 시퀀스가 별도 조명을 켜는지는 미확인.

### BUG-3: 팔레트 발광 재질(`PAL_sodium · neonCyan · magenta · fluorescent`)에 `_EMISSION` 키워드가 없어 발광하지 않음
- 심각도: Major(Plan Step 2 "창 유리 · 간판 면은 광원 색 발광 재질" 불일치)
- 재현율: 4/4 재질
- 환경: 에디터, `Assets/07. Materials/Palette/`
- 재현 스텝: 1. `PAL_sodium.mat`을 텍스트로 열어 본다. 2. 또는 `AssetDatabase.LoadAssetAtPath<Material>("…/PAL_sodium.mat").IsKeywordEnabled("_EMISSION")` 호출.
- 기대 결과: `_EmissionColor`(=팔레트색 ×0.8)가 있으면 `_EMISSION`이 켜져 있어야 한다.
- 실제 결과: `m_ValidKeywords: []`이고 `IsKeywordEnabled`도 false. `_EmissionColor`는 (0.68,0.43,0.19)로 들어 있으나 URP/Lit이 발광을 그리지 않는다. 눈으로도 간판 면 · 창 유리가 자체 발광하지 않고 점광원이 비춘 만큼만 보인다(`QA_shots/Cam_Alley_Mid.png`의 간판 면, `Mod_BackDoor.png`의 청록 · 자홍 간판이 어두운 남색/보라).
- 증거: `PAL_sodium.mat:27 m_ValidKeywords: []`, `:134 _EmissionColor`, 비교용으로 `Neon_Yellow.mat`은 `_EMISSION` 포함. 코드 `AlleyDressing.cs:49` `mat.EnableKeyword("_EMISSION")`.
- 추정 원인(추측): `EnableKeyword` 뒤 저장 경로에서 키워드가 직렬화되지 않았다(`SetDirty`만 호출, 키워드 반영 전 저장이거나 URP 머티리얼 정리). 확인 못 함. 이 때문에 "발광 세기가 블룸 문턱 아래(0.8배)" 항목은 수치만 맞고 실제로는 발광이 없다 — 빛 위계 판정(TC-13)은 이 상태 기준이다.

## 관찰 · 의견 (버그 아님, 근거 없는 기대)

- OP-1: Mid 시점에서 오른쪽 벽의 형광 벽등(`Light_fluorescent` 0.45)이 큰 회백색 원으로 가장 눈에 띈다. 술집 등불이 최고 밝기인 것은 맞지만 형광등 원이 시선을 나눈다. 반경(3 m)이나 높이 조정 검토.
- OP-2: 철계단(우측 벽 z≈25.7)이 같은 벽의 켜진 창(z≈26)과 벽등(z 27, 2.8 m)을 가린다. `Wall("Mod_Stair")`는 `Free` 검사 없이 놓고, 발코니 · 창과 바운드가 겹친다(Balcony×Stair 0.67×1.07×1.04, Window×Stair 0.09×0.95×0.75). 빛이 계단 디딤판 사이로 비쳐 눈에는 뚜렷하다(`QA_shots/stair_b.png`). Z파이팅은 아니며 연출 어긋남 수준.
- OP-3: `Mod_WindowCool`이 27개 창 중 0개로 배치됐다(Lit 6 · Dark 14 · Grille 7). 배치 확률로는 4개 정도 나와야 한다. 시드 1999 결과이며 코드(`AlleyDressing.cs:142`) 확률 분기는 있다. Plan 요구는 아니고, 청색 창을 쓰려던 의도라면 확인 필요.
- OP-4: 걷기 속도가 코드 기본(`moveSpeed` 4)과 달리 2.0 m/s로 측정됐다(달리기는 ×1.75 = 7.0 정상). 씬 직렬화 값일 가능성이 크며 이 Plan 범위 밖. 첫 1초 안에 z가 4.7 m 진행한 것은 측정 시작 직전 이동이 있었던 탓으로 본다.
- OP-5: 팔레트 가시성 문제: `Cam_Alley_Mid` 55%는 문턱(55%)에 걸려 조명 값이 조금만 바뀌어도 FAIL로 돌아선다.

## 확인하지 못한 것

- 움직이는 상태의 Z파이팅 깜빡임(정지 렌더만 확인).
- 철문 · 창 · 발코니 전 개체의 근접 스치기 렌더(대표 12종만).
- E 상호작용 이후 시퀀스 완주(술집 진입), 사무실 시퀀스의 실제 조명 상태.
- Step 1 전/후 비교 이미지(파일 없음), 일반 `Tutorial` 씬 플레이.
- FrameTiming 정밀값(UnityStats와 에디터 fps만, 에디터 부하 포함).

---

# 재검증 (수정 뒤, 2026-12-03)

환경: `Explore_Tutorial` 플레이(편집기, 리컴파일 없음), `Explore_Stage1` · `BattleScene` 플레이. 모든 씬은 저장하지 않았고 끝에 `Explore_Tutorial`을 `OpenScene(Single)`로 열어 두었다(`isDirty=false`). 입력은 Input System 키 상태 주입 · `OrbitalFollow` 축 값 직접 지정. 스크린샷: `docs/ExploreTutorialStreet/QA_shots/re_*.png`. 수치는 임시 폴더 로그와 `Tools/ArtCheck/art_check.py --mode scene`.

## 재검증 결과 요약

| 항목 | 결과 |
|---|---|
| BUG-1 걷기 영역 침범 | 수정 확인(Pass) |
| BUG-2 새벽 사무실 어두움 | 수정 확인(Pass) |
| BUG-3 발광 키워드 | 수정 확인(Pass) |
| 카메라 맵 밖 이탈 | 골목 끝에서 1건 남음 — **BUG-4**(Fail), 그 외 위치 Pass |
| 조명(플레이 기준) | 시작 · 끝 Pass, 중간 1점 FAIL(53%) — 관찰 OP-6 |
| 회귀(Stage1 · BattleScene) | Pass(눈으로) |

## 테스트 케이스(재검증)

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| R-01 | 정상 | 플레이, PlayerStart | W 걷기(z 11까지) → LShift 달리기로 z 30.3까지 | 막힘 없이 도착 | Pass. 8.4초 도착, 정지 구간 0, x는 0 고정(좁은 영역에서도 문제 없음). 소품 · 모듈을 가장 많이 침범하는 벽 쪽 걷기는 R-02로 대체 확인. |
| R-02 | 경계 | 편집 모드, `Dressing/Props` 바운드 | 걷기 영역 ±1.35 기준 소품 침범량 | 8 cm 이하 | Pass. 소품 11개 전부 최대 0.05 m(GarbageBags 0.05 · BeerCrates 0.05 · TrashCan 0.01 · ACUnit -0.01 · Cardboard 0.01 · Bicycle -0.19). 이전 최대 0.52 m. 배치 수 11/12. 참고: 배수구 덮개(`Mod_DrainCover`, 높이 2 cm 바닥판)는 x 1.10~1.60에 있어 0.25 m 침범하나 밟고 지나가는 평판이다. |
| R-03 | 정상 | `WalkArea_Alley` | 박스 경계 조회 | ±1.35 | Pass. (-1.35 ~ 1.35, z 0.4 ~ 31.2). |
| R-04 | 회귀 | 플레이, 새벽 사무실 | `OfficeDawn`을 켜고 `Cam_KiraOffice`(fov 40) 위치에서 플레이 조명으로 렌더 | 옛 렌더(`office_old`: 평균 휘도 0.212 · 어둠 11%)와 비슷, 새 렌더(`office_new`: 0.014 · 91%)보다 밝음, 과하지 않음 | Pass. 평균 휘도 0.242 · 어둠 5% · 흰색 1.2%(`re_office_fixed.png`). 책상 · 팩스 · 블라인드가 읽힌다. 옛 렌더보다 약간 밝다. 이 렌더는 임시 카메라이며 실제 시퀀스 중의 컬러 그레이딩은 못 봤다. |
| R-05 | 정상 | 팔레트 재질 | `PAL_{sodium,neonCyan,magenta,fluorescent}.mat` 텍스트 확인 | `_EMISSION` 저장 | Pass. 4개 모두 `m_ValidKeywords: - _EMISSION`, `_EmissionColor` 알파 0.8. |
| R-06 | 정상 | 플레이 캡처 | 간판 면 · 켜진 창이 스스로 발광 | 점광원 없이도 밝게 보임 | Pass. `re_walk_mid.png`에서 청록 · 자홍 간판 면이 밝게 발광(이전엔 어두운 남색/보라). 눈으로 본 것이며 블룸 문턱 수치는 재지 않았다. |
| R-07 | 정상 | 플레이, 골목 전체 | 플레이어 7위치(시작 · 시작 좌 · 좌벽 · 우벽 · 중간 · 끝 · 끝 우) × 궤도 수평 8방향(0/45/90/135/180/-135/-90/-45) × 수직 3(-10/20/60) = 168 조합, 각 22프레임 안정 뒤 카메라 위치 기록 | 카메라가 골목 안(|x|≤2.0, z -3.5~32.5, y 0.05~6.5) | Fail 2/168 — 끝 위치에서 H=180: z 32.63(V=-10), z 34.53(V=20)로 술집 파사드(z≈32) 뒤. BUG-4. 나머지 166개는 안쪽(벽 옆은 x ±1.70 — 벽에서 반경 0.3 띔), 지붕 위(y>6.5)로 올라간 경우 0, 최대 y 3.9(V=60, 반경 4.5 구면이 눌린 값). |
| R-08 | 정상 | 플레이, 술집 안 | 플레이어 4위치(중앙 · 좌 · 우 · 뒤) × 8 × 3 = 96 조합 | 카메라가 술집 벽(x 35.4~44.6, z -0.1~6.6) 안, 천장 아래 | Pass 0/96. 최대 y 2.5(천장 아래 눌림). |
| R-09 | 경계 | 플레이 | 카메라 튐 | 한 프레임 큰 점프 없음 | 미확정. 축 값을 즉시 바꾸고 플레이어를 순간 이동시켜 측정했기 때문에 프레임 간 거리(최대 28 m)가 인위적이다. 튐 여부는 자동으로 판정 못 했고 위 카메라 위치의 안정값만 확인했다. 손으로 마우스를 돌려 보지 못했다. |
| R-10 | 정상 | 플레이 캡처 3장 | `art_check.py --mode scene` (3840x2160, HUD · 플레이어 포함) | 어둠 55~75% | 부분 Pass. 시작 z=3: 56% PASS · 중간 z=10: **53% FAIL** · 끝 z=20: 60% PASS(red 13% 경고, 술집 벽) · 문 앞 z=29: 36% FAIL(술집 문 바로 앞이라 의도된 밝음, 이 시점은 요구 범위 밖). Plan 수정 기록의 "Start 58 · Mid 62 · End 62"와 어긋남(촬영 위치 · 플레이어 · 자판기 영향 추정). |
| R-11 | 정상 | 플레이 캡처 | 골목 끝 술집 등불이 가장 밝은 점 | 가장 밝음 | Pass(눈으로). `re_walk_mid.png`에서 술집 격자창 · 등불이 최고 밝기. 다만 중간 시점에서 오른쪽 자판기(청백색)와 간판 면이 매우 밝아 면적 기준으로는 경쟁한다(OP-6). |
| R-12 | 회귀 | `Explore_Stage1` 플레이 | 시작 화면 + 적 개시 입력(`HandleExploreKey`) 뒤 교전 | 캐릭터 · 적 · 무대가 어둡지 않음, 교전 카메라 정상 | Pass. 도장이 밝은 낮 조명(환경광 0.21/0.23/0.26 스카이박스), 캐릭터 · 무대 정상 가독(`re_stage1_combat.png`). 교전 진입 후 카메라가 피치 약 18°로 따라가고 플레이어 이동 시 같이 이동(cam z 1.5 → 0.0 → 1.4), 오류 · 경고 증가 없음. 이전(BattleScene 프로브 적용) 화면과의 비교 기준은 없어 "너무 어둡지 않다"만 확인. 적이 전신 검은 실루엣인 것은 이전부터인지 확인 못 함(BattleScene에서도 같은 모양). |
| R-13 | 회귀 | `BattleScene` 플레이 | 플레이 화면 | 영향 없음 | Pass. 자체 환경광(0.06,0.05,0.045), 조명 26개, 정상 가독(`re_battle.png`). `BattleScene.unity`에 `m_LightingDataAsset` 변경 diff 없음. |

## 새 버그 · 남은 문제

### BUG-4: 골목 끝에서 궤도를 H=180으로 돌리면 카메라가 술집 파사드(z≈32) 뒤로 넘어간다
- 심각도: Minor(사용자 요청 항목 "카메라가 맵 밖을 보이지 않는지" 위반, 일부 위치에서만)
- 재현율: 2/2(끝 위치 V=-10 · V=20, 결정적). V=60은 y 3.9로 안쪽.
- 환경: `Explore_Tutorial`, 플레이, `CombatRig/Cam_Explore`(`CinemachineDecollider` 반경 0.3 + Deoccluder 0.3)
- 재현 스텝: 1. 플레이 진입 후 플레이어를 (0,0,30.3)에 둔다(문 트리거 앞 도착 위치). 2. `CinemachineOrbitalFollow.HorizontalAxis.Value = 180`, `VerticalAxis.Value = 20`. 3. 22프레임 뒤 `Camera.main` 위치 확인.
- 기대 결과: 카메라가 골목 안(z ≤ 32 파사드 앞)에 머문다(사용자 요청 · 파사드 차단 콜라이더).
- 실제 결과: 카메라 (0, 1.54, 34.53) — 파사드 뒤에서 문을 안쪽에서 바라본다(`re_cam_end_behind_facade.png`, 격자 문 안쪽 면). V=-10: (0, 0.30, 32.63).
- 증거: 로그 `end H=180 V=20 cam=(0.00, 1.54, 34.53) dist=4.5 … outside=True`. Explore_Tutorial의 높이 1.5 m 이상 비트리거 콜라이더 중 술집 파사드 쪽(z≈32) 항목은 조회하지 못했다(조회는 x>30 영역만 함).
- 추정 원인(추측): 파사드(`Set_BarFacade`) 면의 카메라 콜라이더가 없거나 문 구멍이 열려 있다. 플레이어가 파사드에서 1.7 m라 구면 궤도가 뒤로 4.5 m 가면 통과한다.

## 관찰 · 의견

- OP-6: 플레이 화면 중간(z=10)의 어둠 53%는 기준(55%) 아래다. 자판기(청백색 대형 발광면)와 간판 면이 화면의 큰 부분을 밝게 만든다. 발광이 켜진 뒤(BUG-3 수정)에 면적이 늘어난 것으로 추정. 수정 기록의 62%는 이 캡처 위치와 다른 시점으로 보인다(확인 필요).
- OP-7: R-09 카메라 튐은 수동 마우스 조작으로 확인이 필요하다.
- `Explore_Tutorial.meta` · `Explore_Tutorial/`(조명 데이터) · `ExploreTutorial_Lighting.lighting`이 새로 추적되지 않는 파일이다(커밋 대상 확인 필요). `CombatRig.unity`는 조명 데이터 참조 제거 · `CinemachineDecollider` 추가 · Deoccluder 0.8→0.3이 diff로 확인된다.

## 확인하지 못한 것(재검증)

- 마우스로 직접 돌린 궤도(축 값 주입으로 대체), 카메라 튐의 프레임 단위 측정.
- 파사드 콜라이더의 존재 여부(BUG-4 원인).
- `Explore_Stage1` 변경 전 기준 화면과의 비교, 처치 · 종료까지의 교전 전체.

## BUG-4 수정 확인 (메인, 2026-12-03)
- 원인: 술집 정면(`Set_BarFacade`)의 문 · 창 파츠에 콜라이더가 없어 문 구멍으로 카메라가 빠졌다.
- 수정: `Add Camera Colliders`가 정면의 `Door_*` · `Window_*` · `Batten_*`까지 콜라이더를 달고, 정면 바로 뒤(z 32.35)에 차단 벽 `Blocker_AlleyEnd`를 둔다.
- 확인(플레이): 플레이어 z 30.3, 궤도 수평 180° · 수직 20° / 5° / −10° → 카메라 z 31.65에서 멈춤(정면 z 32 앞).
