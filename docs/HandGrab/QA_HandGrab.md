# QA_HandGrab

- 대상: `docs/HandGrab/Plan_HandGrab.md` (피드백 2 포함) · Research · `docs/!Guides/Guide_HandGrab.md` · `Character/CLAUDE.md` §6-3
- 코드: `Assets/02. Scripts/Character/HandGrab/{HandGrabRig,IGrabbable,GrabPoint,HandGrabTrack}.cs`, `Character/Editor/HandGrabSetup.cs`
- 환경: Unity 6000.3.11f1, 씬 `Tutorial`(판정 창 0.10/0.25 — 이 기능은 판정과 무관), 에디터 플레이 3회(+보조 1회). 플레이 중 리컴파일 없음. 오토플레이·디버그 강제 입력 안 씀(판정 경로 아님). 시퀀스 `Seq_Tutorial`은 자연 재생으로 돌리고 0-기준 스텝 11의 `WaitInput`에서 `PatternHandler.OnNodeConnected`를 리플렉션으로 1회 `Invoke(4, Vector3.zero)`, 스텝 18(워크맨 대기)에서 멈춤. `Unlock 'tutorial_done'` 미도달.
- 측정 방식: 에디터 메인 스레드 콜백(`EditorApplication.update`)으로 프레임마다 손·손가락 뼈를 샘플(시각 = 플레이 시작 기준 `Time.time`). 손가락 굽힘각은 손 프레임(forward = 손가락, up = 손등)의 오른쪽 축 기준 부호각(+ = 손바닥 쪽, − = 손등 쪽 꺾임). 스크린샷은 임시 카메라 + RenderTexture(`scratchpad/qa/*.png`).
- 정적 분석과 플레이 확인을 구분: Plan 대조는 정적(파일을 열어 확인) + 플레이로 교차 확인. 테스트 케이스 결과는 모두 플레이 확인이다(정적만 한 항목은 비고에 적음).

## 요약
- 케이스 27개: Pass 20, Fail 3(TC-07 · 10 · 23), 부분 Fail 2(TC-15 · 20 — 동작은 맞고 부산물이 문제), 확인 필요/의견 2(TC-21 · 27). 미실행 0(스크럽은 범위 밖).
- Critical/Major 없음. 팩스 장면은 설계 의도대로 돈다(왼손이 종이 왼쪽 가장자리를 쥐고, 엄지는 종이 위 · 검지/중지는 종이 아래, 읽기 자세 유지, 찢은 뒤 해제).
- 버그 6건, 전부 Minor 이하. 가장 신경 쓸 것: BUG-01(밖에서 꺼진 물체가 손 뼈 밑에 남음), BUG-02(Timeline 정지 뒤 리그 상태가 남음), BUG-04(`MoveTo`/`PutDown`이 지정 자세에 못 미침).
- 시작 전과 끝난 뒤 `Progress.Flag.tutorial_done` = 미설정(동일). 편집 모드에서 아무것도 바꾸지 않았다(Setup 도구 재실행은 플레이 중 복제본에서만, 끝나고 파괴). 씬은 시작 전부터 `isDirty=True`(사용자 기존 변경)였고 그대로라 디스크 재로드는 하지 않았다(재로드하면 사용자의 미저장 변경이 날아간다).

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| Step 1 Timeline 위 IK 검증 | 완료 | 주차장 대역 `Director_GarageDrop` 재생 중 `HandGrabRig`가 팔 IK를 적용(palmErr 1.4~1.6cm, TC-12). `TL_Tutorial_GarageDrop`에 시험 트랙 없음(`HandGrabTrack` 0개 확인) |
| Step 2 `GrabPoint`(손 자세 · 쥐기 포즈 · 기즈모) | 완료 | `GrabPoint.cs:12-24`(left/right `HandContact`, grip, gripAmount, attachRoot), 기즈모 `:103~`. 초안의 "자식 자세 둘"은 피드백 2로 `HandContact`(손바닥 + 손가락 5)로 대체 — 일치 |
| 피드백 2 `IGrabbable` + `HandContact` | 완료 | `IGrabbable.cs:15-53`, `GrabPoint : IGrabbable`(`GrabPoint.cs:12`), `HandGrabRig`는 인터페이스만 사용(`HandGrabRig.cs:87,158-171`) |
| Step 3 `HandGrabRig`(양손 · 시선 · 숙임 · 손가락 `LateUpdate` · 놓는 법) | 완료 | 손 상태 `:68-91`, `Reach/Grab/MoveTo/Release/LookAt/LookAway` `:158-248`, 손가락 IK `:378-392`, 쥐기 각도 `LateUpdate` `:416-444`, 숙임 `maxLeanDegrees` `:56,403`, 시선 배율 `:54,409` |
| 피드백 `Drop` · 양손 · 외부 꺼짐 해제 | 완료 | `Drop` `GrabPoint.cs:60-85`/`HandGrabRig.cs:225-228`, 주인 손 `:181-192`, 외부 꺼짐 `:358`. 단 외부 꺼짐 때 부모 복구 누락 → BUG-01 |
| Step 4 `HandGrabTrack` · `HandGrabMarker` | 완료 | `HandGrabTrack.cs:8-39`, `INotificationReceiver` `HandGrabRig.cs:30,252-265`. `TL_FaxPrint`/`TL_TakePaper` 마커 덤프로 동작·손·대상·시간 확인 |
| Step 5 설정 도구 | 완료 | `HandGrabSetup.cs:17`(메뉴), 손가락 IK 5×2 무게 0 `:154-179`, 힌트 몸 바깥 · 앞 `:53-54`, Aim 축 현재 자세 `:188-195`. 재실행 멱등(TC-24) |
| Step 6 사무실 배우 이관 | 불일치(경미) | `OfficeActorRig.cs` 없음, `SignalReceiver`는 `Director_WalkmanPress`·`LandImpulse`(무관)만 남음, 종이 `PaperAnchor`에 `GrabPoint`(Pinch). **Plan §2는 "찢은 뒤 종이가 꺼지면 손을 내리는 것은 `Release(Hide)` 마커로 명시"인데 `TL_TakePaper`에 Release 마커 없음**(마커는 LookAt · Reach · Grab · MoveTo · LookAt 5개) — 실제로는 외부 꺼짐 자동 해제(`HandGrabRig.cs:358`)에 의존. Plan 피드백 문단은 자동 해제를 "팩스 장면이 기대는 규칙"으로 적어 Plan 안에서 모순 |
| 피드백 2 종이 접촉점(왼쪽 가장자리) | 완료 | 종이 로컬(cm, 종이 가로 −10.5~10.5): 손바닥 자리 x −14.0(가장자리 밖 3.5), y −9.7(아래 끝에서 20 — Plan 일치). 엄지 자리 z −0.7(위) · 검지 +0.6 · 중지 +0.9(아래), 가장자리 안쪽 엄지 2.0 · 검지 1.5 · 중지 **1.0**(Plan "1.5~2"보다 0.5 좁음, 경미). 배우 위치 z −59.76 일치 |
| Step 7 주차장 대역 리그 + 시험 컷 삭제 | 완료 | `Garage/Kira_CutsceneDouble/Model`에 `RigBuilder` + `HandGrabRig`. 시험 컷 잔재 없음 |
| Step 8 문서 | 불일치(경미) | `Character/CLAUDE.md:53-65` §6-3, `Guide_HandGrab.md`, `Plan_TutorialScenario.md:558` 메모 모두 있음. **Guide §1-3은 "VRM 눈동자도 따라 보게 하려면 … LookAt 대상을 직접 두라"고 쓰지만 도구가 자동으로 연결한다(`HandGrabSetup.cs:100-107`)** — 문서가 낡음. `Plan_TutorialScenario.md:518,539`는 옛 `OfficeActorRig` 서술이 그대로(이력이라 허용 범위) |
| Step 9 QA | 이 문서 | Plan 체크박스 `[ ]` 유지(호출자가 갱신) |
| 범위 밖 변경 | 없음 | `HandGrabRig`는 `Tutorial.unity`의 두 곳(사무실 배우 · 주차장 대역)에만 붙음. `Player_KiraGirl` 프리팹에 없음 |

## 테스트 케이스
결과 칸의 수치는 플레이 측정값이다. t는 플레이 시작 기준 `Time.time`.

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | `Tutorial`, 플레이 진입 | 시퀀스 자연 재생(스텝 6~14: FaxPrint → TakePaper → 문서 → 입력 → 찢기 → 종이 끔 → 카메라) | 오류 없이 스텝 18 대기 도달 | Pass (스텝 11 도달 t≈9.5, 입력 후 2.9초에 스텝 18) |
| TC-02 | 정상 | 읽기 자세(t 9.5 이후) | 손가락 IK 끝마디와 접촉점 거리 | Plan 값 재현(엄지 ≤2, 검지 ≤0.5, 중지 ≤1cm 수준) | Pass: 엄지 1.80~1.83 · 검지 0.04~0.28 · 중지 0.47~0.68cm. 손바닥 자리 오차 2.1cm(뻗기 끝 2.5cm). 엄지만 1.8cm — Plan 측정치와 같다 |
| TC-03 | 정상 | 읽기 자세 | 손바닥 방향, 엄지 위 · 검지 중지 아래 | 손바닥이 종이를 봄, 엄지 위, 검지/중지 아래 | Pass: 손바닥 법선 · 종이 방향 내적 0.99. 종이 로컬 z: 엄지 끝마디 −1.34(위) · 검지 +0.62 · 중지 +0.43(아래). 6방향 스크린샷 `scratchpad/qa/c_reach_*.png` `read_*.png` 육안 확인(툰 셰이딩이 어두워 손가락 접촉 자체는 수치가 주 근거) |
| TC-04 | 경계 | 뻗기 → 쥐기 → 들기 전 과정 | 손가락 방향 y · 손등 방향 y 최소값(무게 0.05 초과 · 쥐려는 동안만) | 손이 아래를 향하거나 뒤집히지 않음 | Pass: 쥐는 순간(t 8.94) 손가락 방향 y −0.32(약 19° 아래), 손등 y +0.06(손바닥이 세로), 읽기 자세 +0.07. 손등 y가 음수가 된 적 없음. 단 휴식 자세에서 올라오는 블렌드 초반(w<0.55, t 8.35~8.49)은 y −0.85(휴식 때 늘어뜨린 자세) — 과도기라 제외 |
| TC-05 | 경계 | 같은 구간 | 팔꿈치 · 손목과 몸통 축(엉덩이→목) 거리 | 팔이 몸에 묻히지 않음 | Pass: 최소 0.222m(팔꿈치, 블렌드 초반) · 정지 구간 0.317m. 몸통 반경은 가정 0.11~0.15m(확인 필요: 실제 반경 미측정) |
| TC-06 | 경계 | 읽기 자세 + 쥐는 순간 | 손가락 관절 굽힘각(+ 손바닥 쪽) 최소값 | 손등 쪽 꺾임 없음 | Pass(엄지 제외): 검지 MCP +23 · PIP +0.7, 중지 MCP +10 · PIP −1.0, 약지 MCP +33 · PIP +29, 소지 MCP +41 · PIP +25. 엄지 PIP −29.9(t 8.94)는 엄지 굽힘 축이 손바닥 축과 달라 이 지표로 판정 불가 → 엄지는 확인 필요(BUG-06 참조) |
| TC-07 | 경계 | 쥐는 순간(Grab ~ MoveTo 시작) | 손가락 뼈가 책상 AABB(top y 0.72, x ±0.62, z −59.62~−58.88) 안으로 들어간 깊이 | 관통 없음 | Fail → BUG-03 |
| TC-08 | 정상 | 읽기 자세 유지 | 18초 동안(t 9.5~26.7) 손바닥 오차 · 손가락 오차 · 종이 위치 | 쥔 상태 유지 | Pass(쥠): 손바닥 오차 2.1cm 고정, 목표 Fixed 유지, 손가락 오차 변화 없음. **종이가 `PaperReadPose`에 못 미침 → BUG-04** |
| TC-09 | 정상 | 스텝 11에서 입력 1회 | 찢기 → `SetActive(false)` 뒤 손 · 시선 · 손가락 상태 | 손 무게 · 쥐기 · 숙임 · 시선 · 손가락 IK 0 | Pass: 입력 후 0.3초 안에 `weight 0`, `grip 0`, `held false`, 시선 0, 숙임 0, 손가락 IK 5개 0.00. **종이는 `hand.L` 밑에 남음 → BUG-01** |
| TC-10 | 경계 | 읽기 자세 + 뻗기 | 배우 발(스킨 정점 y<0.15) 최대 z vs 책상 앞 모서리 −59.62 | 책상 밖 | Fail → BUG-05 |
| TC-11 | 정상 | 스텝 18 도달 | 입력 흉내를 1회만 | 튜토리얼 완료 플래그 미설정 | Pass: `tutorial_done` 시작 · 끝 모두 미설정 |
| TC-12 | 정상 | `Garage/Kira_CutsceneDouble/Model`, `Director_GarageDrop` 재생 중(서 있는 자세 t≈0.4) | 접촉점 있는 상자(0.25m, 손바닥 둘 + 왼손 검지 · 중지 자리)에 양손 `Reach` 0.5s | 두 손바닥이 접촉점에 닿음 | Pass: 왼 1.5cm · 오른 1.6cm |
| TC-13 | 정상 | TC-12 직후 | `Grab(Right)` → `Grab(Left)` | 먼저 쥔 오른손이 주인(상자가 `hand.R` 밑), 왼손은 따라감 | Pass: 부모 `hand.R`, 오른손 `owner=True goal=Fixed`, 왼손 `owner=False goal=Contact`, 왼 손바닥 오차 1.4cm → 이동 중 1.0~1.1cm |
| TC-14 | 정상 | 양손 쥠 | `MoveTo(Left, …)`(비주인 지정) | 주인(오른손)이 받음 | Pass: 상자가 움직임(주인 손 구동). 도착 정확도 → BUG-04 |
| TC-15 | 정상 | 양손 쥠 | `Release(Left, PutDown, 목적지, 0.5)` | 두 손 모두 놓이고 상자가 목적지에 내려놓임, 원래 부모로 | 부분 Fail: 두 손 해제 · 부모 복귀(null) Pass, **목적지와 4.9cm/19.8°(낮은 목적지 18cm/16°) 어긋남 → BUG-04** |
| TC-16 | 정상/경계 | 오른손 접촉 손가락 없음 | `Grip` / `Pinch` / `Flat`, `gripAmount` 1 · 0.5 | 접촉점 없는 손가락이 포즈대로 굽음, Flat ≈ 기본, 놓으면 복귀 | Pass(검지 MCP/PIP 기준): 기본 25/43, Grip 85/125, Pinch 53/89, Flat 29/48, Grip×0.5 51/82. 놓은 뒤 애니메이션 자세로 복귀 |
| TC-17 | 정상 | 쥔 채 `MoveTo` 중 | `Release(Left, Drop)` | 양손 해제, 닫힌 식 낙하, 콜라이더 없는 데크에서 발 높이에 멈춤 | Pass: 놓는 순간 상자 하단 y 8.081 → 1.35초 뒤 **7.000**(= `Model` y 7.000, 데크 아래로 안 떨어짐), `falling` 해제, 부모 null |
| TC-18 | 정상 | 오른손 쥠 | `Release(Right, Hide)` | 물체 꺼짐, 부모 원복, 손 해제 | Pass: `active=false`, 부모 null, 손 `held=false` |
| TC-19 | 정상 | 오른손 쥠 | `Release(Right, Keep)` | 쥔 채 IK만 해제, 손가락은 닫힌 채 | Pass: `held=True`, `weight` 1 → 0(0.3초), 상자는 `hand.R` 밑에서 손 뼈와 거리 0.161 고정, 손가락 굽힘 유지(82/123) |
| TC-20 | 실패 경로 | 오른손 쥠 | 상자를 `SetActive(false)` | 손이 스스로 놓임 | Pass(해제) / Fail(부모 잔류) → BUG-01. 해제는 0.3초 안(`held=False`, `grip 0`) |
| TC-21 | 경계 | 접촉점 자리를 규격 안(손가락 뿌리 앞 4.5cm) · 밖(10cm)에 둠 | 쥔 직후 굽힘각 | 손등 쪽 꺾임 없음 | 확인 필요/의견 → BUG-06(합성 접촉점이라 규격 밖일 수 있음) |
| TC-22 | 정상 | 상자 오른쪽 접촉점 | 양손 `Reach` 끝 손 프레임 vs 접촉점 회전 | 왼 · 오른손 모두 뒤집히지 않음(오른손 부호 반대 식) | Pass: 왼 forward 21.8° · 손등 16.6°, 오른 25.1° · 13.8°(회전 무게 0.7 때문에 완전 일치는 아님). 팩스 왼손은 29.5° · 10.0° |
| TC-23 | 실패 경로 | 오른손 쥠 + 숙임 0.8 + 시선 | Timeline `Stop()` → 1초 뒤 `time=0; Play()` | 정지/재시작 뒤 손 · 물체 상태가 남지 않음 | Fail → BUG-02 |
| TC-24 | 회귀 | 주차장 대역 복제본(플레이 중, 파괴) | `HandGrabSetup.Setup` 연속 2회 | 하위 구조 · 컴포넌트 · 직렬화 참조 동일, 중복 없음 | Pass: 2회차 = 1회차(트랜스폼 196개, `RigBuilder` 레이어 1, `HandGrabRig` 1). 단 도구 실행 전 원본 대역의 VRM LookAt 대상이 null이고 도구가 `LookTarget`으로 연결 — 씬 상태가 도구 최종 동작보다 뒤처짐(Trivial, 문서 항목) |
| TC-25 | 회귀 | 전 구간 | 콘솔 `--level warn` | `HandGrab` 관련 에러 · 예외 0 | Pass: 플레이 구간에 HandGrab/Rigging/NullReference 로그 없음. 에러는 CLI eval 5초 타임아웃(플레이 진입 직후)뿐. 작업 중 이력으로 12:01에 `HandGrabRig` 컴파일 에러 2건이 있었으나 이후 해소(내 세션 이전) |
| TC-26 | 회귀 | 시작 · 끝 | `PlayerPrefs` `Progress.Flag.tutorial_done` | 동일 | Pass: 미설정 → 미설정 |
| TC-27 | 경계 | 정적 | `Release` 마커 부재 / Plan 문구 | Plan과 구현 일치 | 의견(Plan 모순, 위 대조표 Step 6) |
| (미실행) | — | — | Timeline 에디터 스크럽 | — | 범위 밖(Plan 기본안: 재생 중에만 정확) |

## 버그

### BUG-01: 밖에서 꺼진 물체가 손 뼈 밑에 남는다(원래 부모로 복귀 안 함)
- 심각도: Minor
- 재현율: 4/4회(사무실 자연 재생 2, 주차장 상자 1, 사무실 FaxPrint 재생 1)
- 환경: `Tutorial`, 사무실 + 주차장 대역, 판정 무관
- 재현 스텝:
  1. 에디터 플레이, `Seq_Tutorial`이 스텝 11(문서 + `WaitInput`)에 올 때까지 기다린다(왼손이 종이를 든 상태).
  2. `PatternHandler`의 `OnNodeConnected`를 리플렉션으로 `Invoke(4, Vector3.zero)` 한 번 — 찢기 → 스텝 13이 `FaxPaper`를 끈다.
  3. `Office/Kira_OfficeActor/.../hand.L/FaxPaper`의 부모를 읽는다.
  4. (영향 확인) `Office/Director_FaxPrint`를 `time = 0; Play()` — `FaxPaper`가 활성화된다.
- 기대 결과: 쥔 물체가 밖에서 꺼져 손이 풀리면 물체도 원래 부모로 돌아가야 한다. `Hide`는 `PutBack()` 후 끄는데 같은 결과여야 일관(`Character/CLAUDE.md` §6-3 "쥔 물체가 밖에서 꺼지면 손을 스스로 놓는다", 공통 규칙 "반납 때 바꾼 것을 전부 되돌린다").
- 실제 결과: 손 무게 · 쥐기 · 시선은 풀리지만 `FaxPaper`의 부모가 `hand.L`로 남는다(비활성). 재활성하면 팩스 출력구가 아니라 손에 붙어 따라다닌다(손과 거리 0.230m가 4번 샘플 내내 고정, 위치 (−0.24, 0.72, −59.71)). 주차장 상자도 같다(`SetActive(false)` 후 부모 `hand.R`).
- 증거: `HandGrabRig.cs:358` `LetGo(h, false)`만 호출하고 `item.PutBack()`을 부르지 않음(대조: `:229-232` `Hide`는 `PutBack()` 호출). 같은 파일 `LetGo` `:327-334`.
- 추정 원인: 외부 꺼짐 경로가 `Hide` 경로의 `PutBack()` 단계를 건너뜀(코드로 확인). 현재 게임은 씬 로드마다 새로 시작해 영향이 없고 Timeline 재시작 · 재진입에서만 드러난다.

### BUG-02: Timeline 정지 · 재시작 뒤에도 리그 상태가 남는다
- 심각도: Minor
- 재현율: 1/1회
- 환경: `Tutorial`, 주차장 대역 `Director_GarageDrop`(재생 t≈1.4에서 정지)
- 재현 스텝:
  1. 플레이, `Director_GarageDrop`을 `time=0; Play()`로 재생, 서 있는 자세(t 0.4 이후)에서 상자에 `Reach(Right)` → `Grab(Right)`, `LookAt`.
  2. `Director_GarageDrop.Stop()`.
  3. 1초 뒤 `time = 0; Play()`.
- 기대 결과: Plan Step 9 "정지/재시작 때 손 · 물체 상태가 남지 않는지". 정지하면 손이 풀리거나, 최소한 재시작이 깨끗한 상태에서 시작.
- 실제 결과: 정지 직후 · 1초 뒤 · 재시작 +0.1초 · +0.6초 모두 오른손 `weight 1 / grip 1 / held True / goal Fixed`, `lean 0.8`, `look 1`, 상자는 `hand.R` 밑. 재시작 첫 프레임부터 마커가 지나가기 전에 이미 쥔 자세로 시작한다.
- 증거: `HandGrabRig`에 `OnDisable` · 정지 감지 없음(전체 파일 확인, 상태는 `Update`에서만 변함). 대역이 Activation 트랙으로 꺼져도 필드는 그대로.
- 추정 원인: 리그가 Timeline 생명주기를 모르는 설계(마커로만 구동). 스크럽은 범위 밖으로 문서화됐지만 정지 · 재시작은 Plan Step 9에 명시된 검사였다. 쓰는 컷이 재시작되지 않으면 영향 없음.

### BUG-03: 쥐는 순간 소지 끝마디가 책상 안으로 들어간다
- 심각도: Trivial
- 재현율: 2/2회
- 환경: `Tutorial`, 사무실 `TL_TakePaper`(자연 재생), 샘플러 켠 상태
- 재현 스텝: 플레이 진입 → 시퀀스 자연 재생 → t≈8.8~9.1(`Grab` 마커 0.8s 부근, Pinch 쥐기가 오르는 0.15초) 동안 왼손 소지 끝마디(`LeftLittleDistal`)의 y를 읽는다.
- 기대 결과: 손가락이 책상을 뚫지 않음(요청 확인 항목).
- 실제 결과: 책상 윗면 높이 0.72(`Prop_OfficeDesk` 렌더러 AABB) 아래로 최저 y 0.683(1회차, 깊이 3.7cm) · 0.699(2회차, 2.1cm). 2~3프레임(약 0.07초)이고 그 뒤 종이를 들면서 벗어난다. 접촉점 없는 약지 · 소지가 Pinch 각도로 굽을 때 아래로 내려가는 쪽.
- 증거: 샘플러 로그(`lowest=LitD y=0.699 … penFrames=2 maxPen=0.021`). 책상에 콜라이더 없음(렌더러만) — AABB 기준이라 실제 메시(다리 · 서랍 형상)와 다를 수 있음 → 확인 필요. 종이 때문에 카메라에서 안 보일 가능성 높음.
- 추정 원인: 추측 — 접촉점 없는 손가락 쥐기 각도(`GripAngles`)가 책상 높이를 모르기 때문.

### BUG-04: `MoveTo` · `PutDown`이 지정 자세에 못 미친다
- 심각도: Minor
- 재현율: 사무실 2/2, 주차장 2/2
- 환경: 사무실 `TL_TakePaper`(`MoveTo(PaperReadPose)` 0.85s, 0.5초) · 주차장 상자(양손)
- 재현 스텝:
  1. (사무실) 플레이, 시퀀스 스텝 11에서 `GrabPoint`(`PaperAnchor`)의 위치 · 회전을 `Office/Kira_OfficeActor/PaperReadPose`와 비교한다.
  2. (주차장) 서 있는 자세에서 양손으로 쥔 상자에 `MoveTo(목적지 = 상자 + 위 12cm + 앞 8cm, 회전 단위)` 0.5초 후 위치 · 회전 오차, 이어서 `Release(PutDown, 목적지 B, 0.5)` 도착 시 오차.
- 기대 결과: Plan "쥔 물체가 그 자세로 오게 손 목표를 역산"(`Plan_HandGrab.md` §1 MoveTo) · "PutDown: 지정 자세에 내려놓고".
- 실제 결과: 종이 vs `PaperReadPose` 위치 8.7~9.8cm · 회전 30°(18초간 유지, 최소 8.74cm @t 38.2). 주차장 `MoveTo` 4.7cm/19.4°, `PutDown` 도착 4.9cm/19.8°(더 낮은 목적지는 18cm/16°). `PutDown`은 도착 때 IK 오차 그대로 놓고(`HandGrabRig.cs:366` → `PutDownNow` → `PutBack`) 지정 자세로 보정하지 않는다.
- 증거: 샘플러 로그 `readPoseErr=9.7cm/31deg`, 시나리오 로그 `box-destA pos err=4.7cm rot err=19.4deg`, `box-destB … 4.9cm … 19.8deg`.
- 추정 원인: 추측 — 팔 IK 회전 무게 0.7(`HandGrabSetup.cs:145`) 때문에 손 회전이 목표의 70%만 따라가고, 쥔 물체가 손목에서 약 15~20cm 떨어져 있어 회전 오차가 위치 오차로 증폭됨. 읽기 자세는 저작자가 눈으로 맞춘 결과일 수 있어 사무실 장면의 연출 자체는 문제로 보지 않음(그래서 Minor). 확인 필요.

### BUG-05: 배우 발끝이 책상 앞 모서리 안으로 2cm 들어간다
- 심각도: Trivial
- 재현율: 2/2회
- 환경: `Tutorial`, 사무실 `Kira_OfficeActor`(위치 z −59.76, 회전 y 340°)
- 재현 스텝: 플레이, 시퀀스 스텝 9~11 동안 `SkinnedMeshRenderer.BakeMesh` 정점 중 y<0.15인 것의 최대 z를 읽는다.
- 기대 결과: 발이 `Prop_OfficeDesk`(앞 모서리 z −59.62) 밖.
- 실제 결과: 최대 z −59.605(1회차) · −59.599(2회차) = 앞 모서리를 1.5~2.1cm 넘음. 배우 루트 z −59.76은 맞지만 발끝이 루트보다 약 16cm 앞이라 Plan의 "발이 책상 밖" 가정(루트 기준)이 발끝에서 근소하게 깨진다.
- 증거: 샘플러 통계 `foot maxZ = -59.599 @t=18.35`. 책상 AABB `(−0.62, 0, −59.62) ~ (0.62, 0.72, −58.88)`. 발이 책상 상판보다 낮아(상판 0.72, 발 y<0.15) 실제 접촉은 앞 판자 · 다리 여부에 달림 → 확인 필요.
- 추정 원인: 배치값(루트 z) 선택 문제로 보임(추측).

### BUG-06: 손가락 IK에 관절 한계가 없어 규격 밖 접촉점은 손등 쪽으로 꺾는다
- 심각도: Trivial(의견 — 설계 위험)
- 재현율: 합성 접촉점 3/3회
- 환경: `Tutorial`, 주차장 대역, 임시 상자(플레이 중, 저장 안 함)
- 재현 스텝: 상자에 왼손 접촉점으로 검지 · 중지 자리를 (a) 손바닥 앞 10cm(손가락 뿌리 앞 약 7.5cm, 닿는 범위 밖), (b) 손바닥 앞 7~7.5cm · 손바닥 쪽 1.5cm(뿌리 앞 약 4.5cm, 가이드 3~6cm 안)로 두고 `Reach` → `Grab`.
- 기대 결과: Guide §2는 "뿌리 앞 3~6cm, 손바닥 쪽으로 굽혀 닿는 곳"이면 안전하다고 안내.
- 실제 결과: (a) 검지 MCP −39° · PIP +1°, (b) 검지 MCP **−59°** · PIP +65°, 중지 −53°/+57°(끝마디 오차는 0.56~0.66cm로 자리엔 닿음). 규격 안(b)에서도 닿는 자리가 손바닥에서 1.5cm밖에 안 굽으면 MCP가 크게 뒤로 젖혀진다. 팩스 종이의 실제 접촉점은 +10~23°라 정상.
- 증거: 시나리오 로그 `flex L I:-39/1 M:-34/-1`, `I:-59/65 M:-53/57`. 코드: `HandGrabRig.cs:389` 힌트는 가운데 마디 + 손등 쪽 3cm, 한계 · 클램프 없음.
- 추정 원인: Two Bone IK는 관절 각도 제한이 없고 힌트가 손등 쪽이라 가까운 자리의 해가 MCP 과신전이 됨(추측). 저작 도구(기즈모)에 경고가 없다. 접촉점은 저작자가 눈으로 맞추는 값이라 버그보다 저작 주의사항 — Guide에 "손바닥 쪽 굽힘 폭"까지 쓰면 좋음(의견).

## 의견 · 관찰
- 쥐는 순간 손가락 끝마디 오차가 일시적으로 3.2 / 3.6 / 5.2cm(엄지 / 검지 / 중지)까지 커졌다(t 9.17~9.19, `Grab` 직후 `MoveTo`가 시작되는 0.05초 구간). 이 샘플은 BakeMesh 샘플링이 만든 프레임 히치(0.38초)와 겹쳐 있어 순수 게임 동작인지 분리 못 했다 → 확인 필요. 읽기 자세 정지 구간 오차는 위 표처럼 정상.
- 팩스 장면 읽기 자세 종이 위치가 18초 동안 8.7~9.8cm 폭으로 주기적으로 흔들린다(배우 대기 애니메이션 때문으로 보임). 연출상 의도라면 문제 없음.
- 주차장 `Kira_CutsceneDouble/Model`은 편집 모드에서 Timeline 없이 활성화하면 어깨 높이가 루트 위 0.35m(누워 있는 자세)로 나온다 — 씬에 낙하 끝 자세가 저장돼 있는 것으로 보임(`Tutorial.unity`는 시작 전부터 수정 상태). 게임 플레이에서는 Timeline이 덮어쓰므로 영향 없음. Plan 범위 밖이라 기록만.
- 손가락 굽힘 지표는 엄지에 맞지 않는다(엄지는 손바닥 오른쪽 축이 아니라 다른 축으로 굽는다) — TC-06 엄지는 판정 보류.

## 확인하지 못한 것
- 접촉점 있는 손가락이 실제로 종이 "아래"로 들어가 있는지의 시각 확인: 수치(종이 로컬 z 부호 · 거리)와 6방향 스크린샷으로 확인했지만 툰 셰이딩이 어두워 육안으로 접촉 자체를 단정하기 어렵다.
- 책상 메시의 실제 형상(AABB만 사용 — 콜라이더 없음, 메시 정점 변환이 단위가 맞지 않아 분석 못 함).
- Timeline 스크럽(범위 밖), 오른손 접촉점을 쓰는 실제 연출(없음), 오른손으로 실제 물체를 집는 컷.
- Setup 도구를 원본 `Kira_OfficeActor`에 직접 재실행하는 것은 하지 않았다(씬 수정이므로). 주차장 대역 복제본에서만 검증.

## 메인 수정 결과 (2026-11-26)
- BUG-01 수정 · 확인(끈 뒤 종이 부모 `Office`). BUG-04 수정 · 확인(들기 자세 오차 0cm · 0°, 회전 무게 1 + 숙임 50°). BUG-03 완화(`gripAmount` 0.4). BUG-02 · 05 · 06은 설계/규칙으로 기록(Plan "QA 수정").

