# QA_FaxWalkPickup

- 대상: `Plan_FaxWalkPickup.md`(+ '구현 결과' 절), `Research_FaxWalkPickup.md`
- 환경: Unity 6000.3.11f1 에디터 플레이, `Tutorial.unity`(판정 창 0.10/0.25 — 이 검증에서 판정은 쓰지 않음), 튜토리얼 오토플레이(`debugAutoInput`/`debugAutoCombat` 기본 켬), 플레이 중 리컴파일 없음.
- 방법: Unity CLI `eval_file`로 `EditorApplication.update` 훅을 걸어 프레임별 로그 + `ScreenCapture.CaptureScreenshot` 게임 뷰 캡처(3840x2160). 포즈 튐 측정은 `Time.captureFramerate = 60`으로 프레임을 1/60초에 고정해서 잰다(캡처 때문에 에디터 fps가 약 7로 떨어지면 포즈 변화량이 샘플 간격에 끌려 가짜 스파이크가 나온다 — 첫 두 번의 비고정 런은 가시성·시퀀스 시각·캡처에만 썼다).
- 증거 파일(임시 폴더, 재부팅 시 사라질 수 있음): `C:\Users\tw.kim\AppData\Local\Temp\claude\4086480107d48d44\fd448b4f-018b-4a80-8fc9-4e479c94d1f6\scratchpad\` 아래 `frames.csv`(비고정 런) · `o3u.csv`(사무실, 60fps 고정) · `g3u.csv`(주차장, 60fps 고정) · `shots\`.
- 코드·씬·에셋 수정 없음. 플레이 중 만든 임시 카메라(`QAcam`)는 즉시 파괴했고 씬은 저장하지 않았다.
- `[대외비 해당 없음]` 게임 연출 검증 문서.

## Plan 대조

| Step | 상태 | 근거 |
|---|---|---|
| 1 Idle 교체 | 완료 | 사무실 배우 컨트롤러 = `CutsceneStandIdle`(플레이 중 `anim.runtimeAnimatorController.name`로 확인, `o3u.csv` 16열). `TL_Tutorial_GarageDrop.playable:832-834` `Double Motion` 첫 클립 = `StandIdle`(0~5.5초, `get_timeline`). |
| 2 숙임·팔 무게를 마커 시간에 | 완료 | `HandGrabRig.cs` diff: `Tween` 구조체(SmoothStep), `Reach`/`MoveTo`가 `lean.Set(lean, duration)`, `Hand.weightDuration`, `LetGo`는 `blendDuration`. 시선(`lookWeight`)은 기존 `MoveTowards` 그대로. 플레이 실측: 마커 시간대로 허리·팔 이동(캡처 B_4.7, B_6.7). |
| 3 걷기 | 완료 | `TL_TakePaper.playable` `Actor Motion`: Walk 0~3.8 → StandIdle 3.4~4.4 → HalfCrouch 3.8~6.0 → StandIdle 5.2~6.8(`get_timeline`). 시작 (-0.1,0,-62.55) yaw 0, 종료 후 (-0.1,0,-59.80) 유지(`o3u.csv`: 마지막 줄까지 동일). 첫 가시 시각 TL 1.358초(Plan 표 "1.4초쯤")에 일치. LookAt 마커 1.4초 확인(`TL_TakePaper.playable:13-22`). |
| 4 숙임을 얕게 | 불일치(문서화됨) | Plan 본문의 "숙임 0.3~0.4만으로" 가정은 '구현 결과'에서 정정 — HalfCrouch 클립 + 숙임 0.35. 마커 `lean 0.35`(`:544`). 구현 결과 절과는 일치. |
| 5 문서 갱신 | 미확인 | `Character/CLAUDE.md` · `Scenario_Tutorial.md` · `Guide_HandGrab.md` 변경 파일은 git status에 있으나 내용 대조는 이 QA 범위 밖(실행하지 않음). |
| 6 QA | 이 문서 | |
| 범위 밖 변경 | 없음 | 코드 변경은 `HandGrabRig.cs` 하나(git diff). 씬·에셋은 사용자 설명 범위(`Tutorial.unity`, `TL_*.playable`, `CutsceneStandIdle.controller`, `Kira_HalfCrouch.anim`, StandIdle.FBX.meta). |

## 테스트 케이스

| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| T1 | 회귀 | Tutorial 플레이 | 오토플레이 진행, 시퀀스 1~3 동안 배우 렌더러 프러스텀 검사 + 캡처 | `Cam_FaxClose`/`Cam_FaxInsert`에 키라가 안 비친다(Plan Step 3) | Pass — `Cam_FaxClose` 40행·`Cam_FaxInsert` 34행 전부 가시 렌더러 0. 캡처 A_5.5(팩스 클로즈업), A_13.0(종이 인서트)에 인물·그림자 없음. 카메라 위치: 배우(z -62.55)는 `Cam_FaxClose`(z -59.75, +z를 봄) 뒤. |
| T2 | 정상 | 〃 | 3-1 걷기 진입 | 걷기 1.4초쯤 화면에 들어온다 | Pass — 가시 렌더러 >0 첫 시각 TL 1.358초. |
| T3 | 정상 | 〃 | 캡처 B_4.7 / B_6.7 | 반쯤 웅크려 왼손이 종이 위, 일어서서 종이를 가슴·얼굴 앞에 든다 | Pass(눈으로 확인). 허리 한 마디만 꺾이는 느낌 없음. |
| T4 | 정상 | 〃 | 찢기(`Doc` Tear) 뒤 손 | 종이가 꺼지면 손이 내려간다 | Pass — `fax` 1→0 직후(game t≈16.0~16.15) 왼손 y 1.234 → 1.133 → 1.008(약 0.3초). 캡처 C_3.5: 팔을 내리고 선 자세. |
| T5 | 경계 | 〃 | 4~6 워크맨 샷까지 배우 위치 | 자리·방위 안 튄다 | Pass — 위치 (-0.1,0,-59.80) yaw 0 TL 종료 뒤 전 프레임 동일(`o3u.csv`), 비고정 런에서도 워크맨 샷 구간 동일. 워크맨 샷(`Cam_Walkman`)은 배우 AABB가 일부 프러스텀에 걸리지만(렌더러 3) 캡처 W_0에 인물 안 보임. |
| T6 | 경계 | 60fps 고정 | Timeline 종료(6.8초) 프레임 전후 포즈 비교 | 큰 튐 없음 | Pass(경미한 항목 있음) — BUG-1 참고. 발 높이 0.110→0.109, 골반 +0.8cm, 손(IK 유지) 위치 불변, 위치·방위 불변. |
| T7 | 정상 | 〃 | 주차장 `StandIdle`(0~5.5초) | 자연스러운 대기, 포즈 변화량 작음 | Pass — 5.5초 이전 프레임당 포즈 변화량 합 평균 0.032 / 최대 0.075(사무실 걷기 전 비교용 값은 측정 안 함, 이전 대화용 Idle과의 수치 비교는 미실행). 캡처 G_1.5(등 뒤 로우앵글): 자세 자연스러움. |
| T8 | 경계 | 〃 | 5.5초 칼 뽑기 클립 전환 | 튐 없음 | 부분 Pass — BUG-2 참고(하드 컷, 카메라 컷과 같은 프레임에 있어 화면상 가려짐). |
| T9 | 정상 | 〃 | 주차장 손 모양(StandIdle) 근접 캡처 | 칼 팩 클립이라 빈 손잡이를 쥔 모양인지 확인 | 확인함 — BUG-3 참고. |
| T10 | 회귀 | 〃 | `TL_FaxPrint`(HandGrab 마커 1개 = LookAt, 숙임 없음) | 영향 없음 | 제한적 Pass — 코드 diff상 `lookWeight` 경로 불변. 플레이 중 정상 재생(4.5→11.7초 구간), 콘솔 에러 0. 그러나 해당 컷은 `Cam_FaxClose`라 배우가 화면에 안 나와 **시각 확인은 불가**(AABB 검사로만). |
| T11 | 회귀 | 〃 | 숙임을 쓰는 다른 컷 | 숙임 마커를 쓰는 컷이 `TL_TakePaper` 외에 있는지 | Pass(정적) — `grep HandGrab`: `TL_TakePaper`·`TL_FaxPrint`만 사용. `CombatRig`에는 `HandGrabRig` 없음. |
| T12 | 회귀 | 오토플레이 | 손 안 대고 끝까지 | 컷이 길어져도 안 막힌다 | Pass — `Explore_Stage1` 전환까지 진행, `[UnlockStep] 오토플레이 중이라 'tutorial_done'을(를) 기록하지 않습니다.` 로그 확인. `TakePaper` 6.8초 재생(game t 7.77→14.57 고정 fps 런), 이어 `Doc` → 찢기 → `WalkmanPress` → `GarageDrop` 순서 정상. 총 소요: 에디터 벽시계 약 106초(캡처·훅으로 느려진 환경), Plan/오토플레이 문서의 131초 값과는 직접 비교 불가(환경 상이, 확인 필요). |
| T13 | 실패 경로 | — | 사람 입력 기다림(`debugAutoInput` 끔) | | 미실행(오토플레이 문서에서 이미 확인된 범위, 이번 변경과 무관). |
| T14 | 경계 | 코드 읽기 | `Tween.Set`의 "같은 목표로 가는 중이면 다시 시작하지 않는다" | 같은 숙임값으로 `Reach`를 다시 부르면 duration이 갱신되는가 | 미실행(플레이 경로 없음). 정적으로는 갱신 안 됨 — 의견 항목 O-1. |

## 버그

### BUG-1: Timeline 종료 프레임에 컨트롤러로 넘어가며 포즈가 한 프레임에 튄다
- 심각도: Minor
- 재현율: 2/2회(고정 fps 런 1회에서 정량, 비고정 런에서는 샘플 간격 때문에 판별 불가 — 정량은 1회뿐이라 "1/1회 정량, 2/2회 현상 관찰" 정도로만 말할 수 있음)
- 환경: `Tutorial`, 사무실 3-1 `TL_TakePaper` 종료 시, `captureFramerate=60`, 오토플레이
- 재현 스텝: 1. Tutorial 플레이, `Director_TakePaper` 재생 시작 전에 `Time.captureFramerate = 60`. 2. 매 프레임 `Kira_OfficeActor` 휴머노이드 55뼈의 액터 로컬 위치 변화량 합(`pd`)을 기록. 3. TL 종료 프레임(`state`가 Playing→Paused) 전후를 본다.
- 기대 결과: 종료 직전 StandIdle(Timeline 클립)과 종료 직후 컨트롤러 `CutsceneStandIdle`이 이어져 `pd`가 평소 값(0.01~0.05) 근처(Plan Step 3, 의뢰 3번).
- 실제 결과: TL 마지막 프레임 `pd = 0.0062`(game t 14.5667), 다음 프레임(14.5833) `pd = 1.8008`, 이후 0.044~0.047. 즉 한 프레임에 뼈 평균 약 3cm씩 움직인다. 골반 y 0.914→0.922, 발 y 0.110→0.109로 큰 이동은 아님. 직후 `Doc` UI(반투명 문서)가 화면 중앙을 덮어(캡처 D_after0.1) 시각적으로는 거의 가려진다.
- 증거: `o3u.csv` 875~877행. 뼈별 분해는 못 했다(어느 뼈가 튀는지 확인 필요). 캡처 `shots\D_tl6.75.png`(직전)/`D_after0.1.png`(직후).
- 추정 원인(추측): Timeline 마지막 StandIdle 클립의 정지 자세(5.2~6.8초 끝)와 컨트롤러 StandIdle의 루프 위상이 달라서. 호출자 확인 필요.

### BUG-2: 주차장 5.5초에서 StandIdle → 칼 뽑기 클립이 블렌드 없이 하드 컷
- 심각도: Trivial(카메라 컷과 같은 프레임이라 화면상 안 보임)
- 재현율: 1/1회(고정 fps, 같은 값을 두 훅이 기록해 일치)
- 환경: `Tutorial`, `TL_Tutorial_GarageDrop`, `captureFramerate=60`
- 재현 스텝: 1. 주차장 컷 재생 중 `Double Motion` 트랙 포즈 변화량 `pd` 기록. 2. gt 5.4833 → 5.5000 비교.
- 기대 결과: 의뢰 4번 "튐 없이 이어짐". Plan에 이 구간 블렌드 요구는 없음(범위 밖이라 Plan 근거 없음 → 의견 성격).
- 실제 결과: `pd` 0.0230 → 6.6175(첫 프레임), 이후 3.5~4.8(클립 안 움직임). 오른손 위치 (0.261,7.903,-10.261) → (0.248,7.889,-10.400)(한 프레임 14cm). 클립 겹침 없음(`get_timeline`: 0~5.5 / 5.5~7.05). 같은 5.5초에 `Cam_DropBack`으로 컷이라 보는 눈에는 가려진다.
- 증거: `g3u.csv` 1482~1484행, 캡처 `shots\H_g5.45.png` ~ `H_g5.62.png`.
- 추정 원인: 두 클립이 이어 붙는 하드 컷(이전 Idle 교체 전에도 같은 구조일 것 — 비교 실행 안 함).

### BUG-3(관찰): 주차장 대역의 손 모양이 빈 손잡이를 쥔 모양에 가깝지는 않다 — 오른손은 느슨하게 말려 있고, 왼손은 칼집 위에 얹혀 있다
- 심각도: Trivial (결함이 아니라 의뢰 4번에 대한 답)
- 재현율: 1/1회
- 환경: `TL_Tutorial_GarageDrop` gt 2.0, 임시 카메라(런타임 생성 후 파괴)로 양손 근접 렌더
- 재현 스텝: 1. gt 2.0에서 대역 `Model`의 양손 본 위치 앞쪽 0.5m·바깥 0.35m에 FOV 30 카메라를 만들어 렌더.
- 기대 결과: 칼 팩 클립이라 빈 손잡이를 쥔 모양이면 어색(Plan Step 1 ⚠).
- 실제 결과: 오른손(`hand_R_t2.0.png`)은 손가락이 느슨하게 모여 말린 상태로 허공을 쥐는 느낌이 약하게 있으나 어색할 정도의 꽉 쥔 주먹은 아님. 왼손(`hand_L_t2.0.png`)은 칼집 위에 얹혀 자연스러움. 등 뒤 로우앵글(G_1.5)에서는 구분 안 됨. 팩스 어깨 샷(`Cam_FaxShoulder`)에서는 손이 안 보임.
- 증거: `shots\hand_R_t2.0.png`, `hand_L_t2.0.png`.
- 판단: 보고만 한다. 손가락만 따로 펴야 하는지는 호출자 결정.

## 의견(근거 없는 기대 — 버그 아님)
- O-1: `HandGrabRig.Tween.Set`은 같은 목표로 가는 중이면 새 duration을 무시한다(정적 읽기). 같은 숙임값으로 Reach를 연달아 부르는 컷이 생기면 시간이 안 따른다. 지금 컷에는 없다.
- O-2: 찢은 뒤 왼손이 y≈1.01에서 멈추고 1.2초 동안 1.008→1.019로 서서히 오른다(관찰). 걷기 시작 자세(손 y 0.906)보다 약 10cm 높다. 캡처 C_3.5에서는 자연스럽다.
- O-3: 걷기 중 발 높이 0.09~0.30m(걸음 유각기 포함, 플레이 실측 `o3u.csv`)로 메인이 본 0.08~0.19m는 웅크림 구간 값이다. 이 구간만 한정하면 일치하는지는 이번에 분리 집계하지 않았다.

## 확인하지 못한 것
- 오토플레이 총 소요 시간의 Plan 값(131초)과 직접 비교: 에디터 fps·캡처 영향으로 불가.
- BUG-1의 뼈별 원인, 이전(Talking_Casual_Idle) 대비 수치 비교.
- `TL_FaxPrint`의 LookAt 시각 확인(배우가 화면에 없음).
- Step 5 문서 내용 대조.
