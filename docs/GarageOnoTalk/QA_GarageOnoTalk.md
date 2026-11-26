# QA_GarageOnoTalk

- 대상: `docs/GarageOnoTalk/Plan_GarageOnoTalk.md` (구현 완료본) · `Research_GarageOnoTalk.md`
- 환경: 에디터 플레이(Unity 6000.3.11f1), 씬 `Tutorial`(판정 창 0.10/0.25 — 이번 검증은 판정을 쓰지 않는다), `Seq_Tutorial` 22~25번(0-based) 스텝. 코드·씬·에셋은 수정하지 않았고 씬은 저장하지 않았다. 플레이 중 바꾼 `SequenceRunner.debugAutoInput`은 런타임 값만 바꿨고(저장 안 함) 대사 종료 때 true로 되돌렸다.
- 플레이 중 리컴파일: 없음. 측정은 `EditorApplication.update` 훅(스크래치 스크립트)으로 `Time.time`·프레임 번호와 함께 로그를 남겼다.
- 증거 위치(프로젝트 밖): `C:\Users\tw.kim\AppData\Local\Temp\claude\4086480107d48d44\fd448b4f-018b-4a80-8fc9-4e479c94d1f6\scratchpad\qa\` — `ev_man.log`(수동 입력 런) · `ev_auto.log` / `gd_auto.csv`(오토 런, `captureFramerate=60`) · `lineN_*.png` · `gd*_*.png` · `after*_*.png`

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 1 `DialogData.emphasis` (끝에 추가) | 완료 | `UI/DialogUI.cs:16-17` (`skipProgress` 뒤 마지막 필드) |
| 1 `DialogUI.onEmphasisLine` · 줄 시작 때 한 번 | 완료 | `DialogUI.cs:42-43`, `:143` (`TryDequeue` 직후 `Invoke`) |
| 1 `DialogUI.Advance()` | 완료 | `DialogUI.cs:125` (`ShowNextLine` 위임 = 버튼과 같은 경로) |
| 1 `DialogStep.patternHandlerSlot` 숫자키 넘김 | 완료 | `Steps/DialogStep.cs:19-21, 59-63, 84-87`; 시퀀스 에셋 `patternHandlerSlot: PatternHandler` |
| 1 튜토리얼 오토 `AutoInputDelay`마다 `Advance` | 완료 | `DialogStep.cs:56-58, 67-73` |
| 1 `Exit`에서 구독 해제 | 완료 | `DialogStep.cs:77-82`; `SequenceRunner.Stop()`도 `Exit`를 부름(`SequenceRunner.cs:129`) |
| 2 시퀀스 22~25 구성 | 완료 | 22 `CameraShotStep CamOnoTalk`(우선순위 16, `restoreOnExit: 0`) · 23 `DialogStep` 6줄 · 24 `TimelineStep` · 25 `SetActiveStep CamOnoTalk=false` (`Seq_Tutorial.asset` steps 목록 순서 확인) |
| 2 강조 줄 = 2·4번만 | 완료 | `Seq_Tutorial.asset` `emphasis: 1` 두 곳(오노 줄 2, 4) |
| 2 `Cam_OnoTalk` 위치 (3.4, 1.55, 6.6) | 완료 | 플레이 로그 `camPos=(3.40, 1.55, 6.60)` |
| 2 `TL_Tutorial_GarageDrop` 6.68초 · 팩스 샷 제거 | 완료 | 플레이 종료 시각 Time 26.813 → 33.513 = 6.70초; `Drop_Path` `m_StopTime 6.683` |
| 2 `Drop_Path` 낙하 키 3초 당김 | 완료 | 키 3.90 시작 ~ 5.517 착지(원본 6.9 ~ 8.517, 정확히 -3.0) |
| 2-1 `Garage/OnoShoutFx` 효과음 + 임펄스 | 완료 | 오브젝트 존재, `AudioSource` 클립 `body_hit_small_20` 볼륨 0.8 확인 |
| 3 문서 | 완료(코드 대조만) | `SequenceSystem/CLAUDE.md` §15에 넘기기·강조·대화 컷 절이 있음. `Scenario_Tutorial.md` 8은 열어 보지 않음 |
| 범위 밖 변경 | 해당 없음 | 코드 변경은 `DialogUI.cs` · `DialogStep.cs` 둘뿐(`git diff`). 시퀀스/씬/폰트 아틀라스 변경은 Plan 실측 절에 있는 부수 효과 |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 오토 끔(`debugAutoInput=false`, 22번 스텝 진입 전) | 대사 L1 표시 후 3초 대기 → `PatternHandler.DebugPressKey(4)` | 입력 없이는 안 넘어가고, 입력 시 L2 시작 | Pass (L1 시작 19.601 → 입력 22.613 → L2 22.642) |
| TC-02 | 정상 | 같음 | L2에서 입력 없이 방치 | 자동으로 안 넘어감 | Pass (L2에서 약 70초 대기, 변화 없음. 이후 입력 93.352에 L3) |
| TC-03 | 경계 | L2, 타자 진행도 < `skipProgress`(0.75) | 진행도 0.16에서 키 입력, 0.63에서 키 입력 | 입력 무시, 타자 계속 | Pass (두 번 모두 줄 번호·텍스트 불변, 타자 이어짐) |
| TC-04 | 정상 | L3~L6 전문 출력 완료 | 각 줄마다 키 입력 | 한 줄씩 넘어감 | Pass (L3→4 95.365, L4→5 97.460, L5→6 99.659) |
| TC-05 | 경계 | L5 전문 출력 완료 | 같은 프레임에 키 두 번 | 한 줄만 넘어감(둘째 입력은 새 줄 진행도 0이라 무시) | Pass (L6 한 줄만 시작) |
| TC-06 | 경계 | L6(마지막) 전문 출력 완료 | 키 한 번 더 | 대사 창 닫힘 + 스텝 종료 + Timeline 시작 | Pass (102.243 입력 → 102.272 창 닫힘, 같은 프레임 `GarageDrop play start`) |
| TC-07 | 회귀 | TC-01 중 | 키 입력 직후와 4프레임 뒤 플레이어 Animator 클립 | 베기·피격 부작용 없음 | Pass(제한적) — 모든 입력에서 `Idle_Anim` 유지. SFX·KeyLane·점수 콤보는 보지 않음 |
| TC-08 | 정상 | 실시간 재생 | 2·4번 줄 시작 | `OnoShoutFx` `isPlaying=true`, 클립 `body_hit_small_20`, 볼륨 0.8 | Pass (줄 2: 22.642 시작·23.050 종료, 줄 4: 95.389 시작·95.793 종료, 길이 약 0.4초) |
| TC-09 | 정상 | 같음 | 1·3·5·6번 줄 | 효과음·쉐이크 없음 | Pass (`isPlaying` 전환 로그 없음) |
| TC-10 | 정상 | 오토 런 · 수동 런 | 카메라 위치 프레임 간 변위 | 쉐이크는 2·4번 줄 시작 직후에만 | Pass (줄 2: 7~9프레임, 줄 4: 6~9프레임, 최대 0.19m, 약 0.15~0.2초. 줄 1·3·5·6 대사 구간엔 없음) |
| TC-11 | 정상 | 오토 런 | 줄 2·4 스크린샷 | 글자 가독 · 오노/경호원 보임 | Pass(의견 있음, BUG-02) — 한냐 경호원 둘과 창백한 실루엣(오노로 추정, 확인 필요)이 프레임 안에 있음 |
| TC-12 | 정상 | `captureFramerate=60` 오토 런 | `Drop_Path` 프레임별 루트 좌표 | 3.9초 낙하 시작, 5.517초 착지, 순간이동 없음 | Pass — 3.90 시작, 5.55 `y=0`. 프레임당 최대 이동 0.31m(최대 속도 16m/s 이내) |
| TC-13 | 정상 | 같음 | 시각별 스크린샷 | 2.5 칼 뽑기 · 낙하 · 착지 | Pass(부분) — 3.0초에 칼 든 자세, 5.45초 공중, 착지 직후 장면 확인. 2.5초 칼 뽑기 시작 프레임은 직접 못 봄 |
| TC-14 | 정상 | 같음 | `LandImpulse` 5.52초 | 착지 시점 카메라 반응 | Pass(간접) — `Cam_DropFall` 높이가 5.50 0.70 → 5.55 0.77 → 5.65 0.43으로 흔들림. 시그널 발화 로그는 못 봄 |
| TC-15 | 정상 | 같음 | 낙하 컷 종료 직후 | 「…누구냐.」 Bark, 게임플레이 카메라 복귀, `Cam_OnoTalk` 꺼짐 | Pass (종료 33.513, 33.530 `Cam_OnoTalk` 비활성, 33.546 Bark 표시, 0.5초 뒤 라이브 vcam `Cam_ShoulderBack`) |
| TC-16 | 회귀 | 탐색 씬 | `DialogUI.ShowPrompt` / `Advance` / `HidePrompt` | 프롬프트가 뜨고, 대사 없이 `Advance`해도 프롬프트 유지, `HidePrompt`로 내려감 | Pass (`Explore_Stage1`에서 직접 호출) |
| TC-17 | 회귀 | 코드 분석 | `DialogStep`을 쓰는 시퀀스 확인 | 오토 대사 진행이 다른 씬에 번지지 않음 | Pass — `SequenceRunner`는 `Tutorial` 씬 하나뿐, `DialogStep`을 가진 에셋은 `Seq_Tutorial` 하나뿐 |
| TC-18 | 정상 | 오토 켬 | 튜토리얼 끝까지 | `Explore_Stage1` 로드 | Pass (`scene changed to Explore_Stage1` Time 67.336, 대사 6줄 19.53~26.81초, 지연 0.6초 간격으로 자동 진행) |
| TC-19 | 경계 | 진행도 ≥0.75, 전문 출력 전 | 키 입력 | 전문 채움 후 대기 | 미실행 — 실제 입력 타이밍을 못 맞췄다. 코드 분석은 BUG-01 참고 |
| TC-20 | 정상 | 실제 키보드 | `InputHandler` 경로로 숫자키 입력 | 대사 넘김 | 미실행 — `DebugPressKey`(= `HandleKey(index, ignoreGuards: true)`)만 썼다. 가드(승계 직후 무시·같은 키 채터링) 경로는 확인 못 함 |

## 버그
Critical/Major 없음.

### BUG-01: 문턱(0.75) 이후 입력이 "전문 채우기"가 아니라 "다음 줄로 건너뛰기"로 동작 (의견 · Trivial)
- 심각도: Trivial (의견 — 이번 변경 이전부터 있던 동작이고 기대 근거가 주석뿐이다)
- 재현율: 코드 분석만(플레이로는 미확인, TC-19 미실행)
- 환경: `Tutorial`, 대사 줄 진행도가 0.75 이상 1 미만일 때 숫자키 또는 `Advance()`
- 재현 스텝: 1. 대사 줄 진행도 0.8일 때 `DialogUI.Advance()` 호출.
- 기대 결과: `DialogUI.ShowNextLine`의 주석 "출력 중이면 먼저 전문을 채운다". 전문이 찬 뒤 다음 입력에서 넘어간다.
- 실제 결과(코드 읽기): `DialogUI.cs:130-148`에서 코루틴이 남아 있으면 전문을 채운 뒤 같은 호출에서 곧바로 `TryDequeue`로 다음 줄을 시작한다. 전문이 보일 틈이 없어 사실상 "건너뛰기"다. 변경 전 코드(`git show HEAD`)도 같으므로 이번 구현의 회귀는 아니다.
- 증거: `DialogUI.cs:127-148`
- 추정 원인: 추측 — 원래 의도가 "문턱을 넘으면 건너뛰기"였을 수 있다. 의도 확인 필요.

### BUG-02: 대사 창 가독성이 약함 (의견 · Minor)
- 심각도: Minor (의견 — 기대 근거 없음)
- 재현율: 6/6줄 (같은 표시)
- 환경: `Tutorial`, 해상도 3840x2160, `Cam_OnoTalk`
- 재현 스텝: 1. 22번 스텝 진입. 2. 어느 줄이든 화면 캡처(`line2_man.png`, `line6_man.png`).
- 기대 결과: 근거 없음 — 의견: 배경 위에서 즉시 읽힐 것.
- 실제 결과: 대사 창은 배경판 없이 화면 좌하단(캡처 기준 약 x=400, y=840~880)에 작고 얇은 흰 글씨 두 줄(화자 + 대사)뿐이다. 바닥이 거의 검정이라 읽히지만 오른쪽 Bark 창(배경판 있음)보다 눈에 덜 띈다. 네온 간판이 있는 위쪽으로 줄이 길어지면 읽기 어려울 수 있다.
- 증거: `qa\line2_man.png`, `qa\line6_man.png`
- 추정 원인: 확인 안 함.

### 관찰(버그 아님): 낙하 중 0.45초 공중 정지 (의견)
- `Drop_Path`에 `y=4.799`, `z≈-4.51`에 머무는 구간이 4.70 ~ 5.17초(약 0.47초)다. 오토 런 로그에서 루트 `y`가 4.799로 고정이고 엉덩이 높이도 5.495로 거의 안 변한다(발만 약간 움직임). 카메라는 5.20에 `Cam_DropFall`로 바뀌며 착지 컷으로 이어진다.
- 원본(`git show HEAD`)도 7.674~8.174에 같은 정지 구간이 있다. 이번 변경은 전체를 정확히 3.0초 당겼을 뿐이라 회귀가 아니다. 연출 의도인지는 확인 필요.
- 순간이동은 없다. 낙하 시작 3.90 직후와 5.15 → 5.20 전환 모두 프레임당 이동이 이웃 프레임 수준.

### 관찰(버그 아님): 낙하 컷 카메라 가림 (의견)
- `gd5.45_auto.png`/`gd5.45_man.png`에서 `Cam_DropBack` 앞에 경호원 한 명의 검은 등이 화면 왼쪽 약 45%를 가린다. 키라는 화면 가운데에 작게 보인다. 이번 변경 범위가 아니라 원본 카메라이며 의견만 남긴다.

## 확인하지 못한 것 · 측정 한계
- 오토 런(`Time.captureFramerate = 60`)에서는 `OnoShoutFx.isPlaying` 전환이 한 번도 안 잡혔다. 같은 줄에서 실시간 런은 정상이라 측정 조건(프레임 고정과 오디오 시계 불일치로 추정)의 한계로 본다. 효과음 재생의 근거는 실시간 런(TC-08)이다.
- 스크린샷 두 장(`line3_man.png`, `gd5.90_auto.png`)이 완전히 검은 화면(108,815바이트)이다. 프레임이 늘어지던 순간의 `ScreenCapture` 결함으로 보이며 같은 줄·시각의 다른 런 캡처는 정상이다. 게임 쪽 검은 화면 버그인지는 따로 재현하지 못했다.
- 실제 키보드 이벤트(`InputHandler` → `HandleKey(ignoreGuards: false)`)는 쓰지 않았다(TC-20). 숫자키 부작용은 Animator 클립만 봤고 SFX·KeyLane·점수 콤보는 보지 않았다.
- 오노의 식별: 캡처 속 창백한 실루엣을 오노로 추정했다. `Garage/Actor_Ono`가 프레임에 있는지는 오브젝트 좌표 대조로 확인하지 않았다.
- 칼 뽑기 2.5초의 시작 프레임, `LandImpulse` 시그널의 정확한 발화 시각(5.52)은 직접 보지 못했다.
- 수동 런에서 L2→L3 입력은 훅의 시간 예약이 진행도 문턱에 걸려 불발되어 `eval` 호출로 대신 눌렀다(`MANUAL-EVAL PRESS`, 로그에 남음).
- 콘솔: 이번 변경과 관련된 에러·경고 없음. 기존 경고(`MusicPlayer` 박 정수배, `Pattern` 연타 클립, `ClipAlignment`, `FindObjectOfType` 폐기 등)는 이번 범위 밖. 에러 20건은 에디터 CLI의 5초 메인 스레드 타임아웃이다.
