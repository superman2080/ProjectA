# QA_IdleEndPose

- 대상: `docs/IdleEndPose/Plan_IdleEndPose.md` (근거 `Research_IdleEndPose.md`)
- 환경: Unity 6000.3.11f1, 씬 `KeySlashTest`(씬에 저장 안 된 사용자 변경이 있어 저장하지 않았다), 플레이어 `Char_School_Katana_FullBody-Magica cloth2`
- 판정 윈도우와는 무관한 기능이다(PatternHandler 경유 없이 `CharacterActionPlayer.PlayKeySlash` 직접 호출). BattleScene 실전 플레이는 하지 않았다.
- 입력은 eval에서 코루틴(`cap.StartCoroutine`)으로 넣었다. 그래야 실제 키 입력처럼 Update 단계에서 불린다. eval 콜백에서 바로 부르면 첫 프레임만큼 애니메이터가 늦어 판정이 어긋나 보이는데, 이건 측정 도구 때문에 생긴 현상이라 결과에서 뺐다.
- 측정: `Application.onBeforeRender`에서 프레임마다 아래를 기록했다.
  - Attack 레이어 웨이트
  - base·Attack 스테이트의 클립과 normalizedTime
  - 휴머노이드 본 50개의 직전 프레임 대비 최대 회전 변화(`maxRot`)
  - 루트 기준 골반 위치 변화(`hipD`)
  - 비공개 필드: `actionEndTime`, `playingTailLength`, `releaseTriggered`, `idleEndHandled`, `baseIdleOverridden`, `convergeUntil`
- 수렴(`HandleDuelScheduled`)은 리플렉션으로 만든 `DuelPlan`(3m 전방, 창 1.0~1.5초)을 넘겨 재현했다. 무버가 실제로 이동하지는 않는다(로코모션·웨이트만 검증).
- 플레이 도중 리컴파일은 없었다.
- 유닛테스트: EditMode `run_tests`를 돌렸지만 360초 안에 응답이 없어 **미실행**이다. 이 기능은 asmdef 코어를 건드리지 않는다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 필드 4개, 둘 중 하나라도 비면 기능 꺼짐 | 완료 | `CharacterActionPlayer.cs:87-93`, `EndsInIdlePose` `:968-974` (null이면 false) |
| 2 에디터 계산 메뉴 | 완료 | `:997-1054`. 루프 클립 제외, `SetDirty`, 콘솔 로그 있음 |
| 3 재생 클립과 끝 시각 기억 | 완료 | `PlaySlot` `:1837-1839`. 꼬리는 배속 1 기준(`clip.length − (start+dur)`), 트림 끝 뒤 배속 1 복원(`:594-604`)과 일치. 히트스톱 밀기도 `actionEndTime`에 들어가 따라온다(TC-07) |
| 4 경로 3 분기, Release 쪽 오버라이드 복구 | 완료(일부 누락) | `:642-658`, `HandOverToIdleEndPose` `:985-995`, `TriggerRelease` `:1069`, 연계 ② `:631`, `SwitchBaseState` `:959`. 단 **수렴 로코모션(`ApplyConvergeLocomotion`)은 `SwitchBaseState`를 거치지 않아 복구가 빠졌다**(BUG-2) |
| 5 프리팹 배선과 베이크 | 완료 | `endPoseIdleClip=Idle_Anim`, `baseIdleClip=Katana_Idle`, `tol=0.05`, `idleEndingClips` 15개 |
| 범위 밖 | 해당 없음 | — |

참고: 베이크 목록 15개 가운데 하나는 `Attack_Combo_03_02_Anim_backup`이다(BUG-5). 목록의 15개 모두 끝 프레임 본 회전이 Idle_Anim 0초와 0.0~1.6°로 일치한다. PlayableGraph로 샘플링해 확인했다.

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | Katana_Idle로 서 있음 | 키1(Attack_Combo_01_01) | Release 없이 클립 끝에서 base Idle_Anim 0초, 웨이트 0 | Pass (호출자 확인 + 재확인 4회) |
| TC-02 | 정상 | Katana_Idle | 키2(StrongAttk1) | Release를 거쳐 Katana_Idle | Pass (호출자 확인) |
| TC-03 | 정상 | Idle_Anim으로 서 있음 | 키1 다시 | 블렌드 인 동안 Idle_Anim이 비치다가 클립 끝에서 Idle_Anim 0초부터 재시작 | Pass (3/3) |
| TC-04 | 정상 | Idle_Anim으로 서 있음 | 키2 | 웨이트 1에 가려진 동안 오버라이드 해제 → Release → Katana_Idle | Pass. Attack 레이어가 마스크 없는 Override라 웨이트 1에서 교체가 안 보인다 |
| TC-05 | 실패/경계 | 키1 꼬리 재생 중 | 0.9초 뒤 키1, 다시 0.9초 뒤 키2, 0.7초 뒤(Release 도중) 키1 | 상태가 깨지지 않고 마지막 키1 끝에서 Idle_Anim | Pass |
| TC-06 | 회귀 | 핸드오버 프레임 | TC-01 프레임 로그 | 포즈 튐 없음(Plan: "두 포즈가 같아 블렌드가 필요 없다") | **Fail**. 회전은 정상(한 프레임 이동분 6~11°)이고 골반이 수평으로 8cm 순간이동한다 → BUG-1 |
| TC-07 | 경계 | 키1 트림 중 | 0.15초 뒤 `ApplyHitStop(0.3)` | `actionEndTime`이 +0.3 밀리고 핸드오버가 실제 클립 끝(atk@1.00)에 온다 | Pass (218.288 → 218.588) |
| TC-08 | 경계 | 꼬리 중 히트스톱 | 정적 분석 | 꼬리(`speedRestored`)에서는 `ApplyHitStop`이 false를 돌려줘 밀 것이 없다 | Pass (정적) |
| TC-09 | 회귀 | Idle_Anim으로 서 있음 | 수렴(`HandleDuelScheduled`, Quickshift) → 도착 | 이동 뒤 Idle은 Katana_Idle(Plan 결정) | **Fail**. 도착 뒤 Idle_Anim이 나온다 → BUG-2 |
| TC-10 | 회귀 | Idle_Anim으로 서 있음 | `SetExploreLocomotion(3)`(Sprint) | 포즈 튐 없이 Sprint로 크로스페이드 | **Fail**. 첫 프레임에 머리 148°, 골반 10cm 튐 → BUG-4 |
| TC-11 | 회귀 | 키1 꼬리 재생 중(연계 아님) | 0.5초 뒤 수렴 계획(출발 지금, 도착 +1.0초) | 출발과 함께 Attack 웨이트가 내려가 대시가 보인다(§11-2 `CutForDeparture`) | **Fail**. 수렴 창 1.0초 내내 웨이트 1이라 대시가 안 보인다 → BUG-3 |
| TC-12 | 경계 | 꼬리 중 수렴이 끝나기 전에 클립이 끝남 | TC-11 로그 | 핸드오버를 건너뛰고(수렴이 base 주인) 블렌드 아웃 | Pass. 다만 도착 뒤 Idle_Anim이다(BUG-2와 같은 원인) |
| TC-13 | 정상 | 연계 경로 ② | Idle_Anim 상태에서 결정타 예약(hasPending)이 있는 패턴 | 웨이트 1에서 오버라이드 복구 → Katana_Idle | 미실행. KeySlashTest에 예약 경로가 없다. 정적 분석으로는 웨이트 1 프레임에서 교체(`:631`)하고, 마스크 없는 Override 레이어라 안 보일 것으로 본다 |
| TC-14 | 회귀 | 기능 꺼짐 | 클립 필드를 비움 | 예전 동작 | 미실행. 정적으로는 `EndsInIdlePose`와 `SetBaseIdleOverride`의 null 가드로 성립 |
| TC-15 | 회귀 | 리컴파일 | 플레이 중 리컴파일 | `idleEndingSet` 지연 생성으로 복구 | 미실행(정적: `??=`) |

## 버그

### BUG-1: Idle_Anim 핸드오버 순간 골반이 수평으로 약 8cm 순간이동한다
- 심각도: Minor(연출 어긋남)
- 재현율: 6/6 (Attack_Combo_01_01, 일반·히트스톱·연속 입력 경로 모두)
- 환경: KeySlashTest, 키1 단독 입력
- 재현 스텝:
  1. KeySlashTest를 플레이한다.
  2. `PlayKeySlash(new KeySlashInfo(0,1,Matched,null,0,false,NaN,120f))`를 Update 단계(코루틴)에서 부른다.
  3. 약 1.45초 뒤 base가 Idle_Anim으로 바뀌는 프레임에서 골반 본 위치를 플레이어 루트 기준으로 본다.
- 기대 결과: 포즈가 같아 튐이 없다(Plan '동작' 3번째 줄 "두 포즈가 같아 블렌드가 필요 없다").
- 실제 결과: 본 회전은 직전 프레임 대비 6~11°로, 클립이 한 프레임 진행한 만큼이라 정상이다. 그런데 몸 위치가 한 프레임에 이동한다.
  - 직전 프레임: `body=(0.000, 0.729, 0.000)`, `hips=(-0.076, 0.658, -0.066)`
  - 핸드오버 프레임: `body=(0.056, 0.730, 0.059)`, `hips=(-0.020, 0.659, -0.008)`
  - 차이 `hipD=0.081`
- 증거:
  - 프레임 로그 t=103.565 → 103.582(플레이 3회차), 219.628 → 219.643(히트스톱 케이스)
  - 클립 임포트 설정: 목록 15개 전부 `loopBlendPositionXZ(Bake Into Pose XZ)=False` → Attack 레이어의 몸 XZ는 0
  - Idle_Anim은 RootT 0초가 (0.055, 0.727, 0.059)이고 몸 XZ 오프셋이 남는다
- 추정 원인(확인함): 베이크 비교(`BakeIdleEndingClips`)가 `Root*`/`Motion*` 커브를 빼고 근육만 비교한다. 그래서 몸 위치(RootT XZ) 차이가 판정에 안 잡힌다. 임포트 설정이 서로 달라 Attack 클립은 몸 XZ가 0이 되고 Idle_Anim은 약 (0.056, 0.059)가 남는다. 해결 방향(제안): 두 클립의 루트 XZ 처리를 맞추거나, 짧은 크로스페이드를 둔다. 결정은 구현 담당의 몫이다.

### BUG-2: 수렴 이동 뒤 서 있는 Idle이 Katana_Idle로 돌아오지 않고 Idle_Anim으로 남는다
- 심각도: Major(Plan 결정 위반). 화면 영향은 자세 차이다.
- 재현율: 2/2
- 환경: KeySlashTest. `HandleDuelScheduled`를 리플렉션으로 호출했다(실전 경로는 `EnemyDirector.OnDuelScheduled`).
- 재현 스텝:
  1. 키1을 입력하고 Idle_Anim으로 설 때까지 기다린다(`baseIdleOverridden=true`).
  2. 수렴 계획을 넘긴다(출발 = 지금, 도착 = 지금 + 1.5초, 3m 전방).
  3. Quickshift/Sprint가 끝나고 도착한 뒤 base 클립을 본다.
- 기대 결과: Katana_Idle. 근거는 Plan '결정' "Idle_Anim은 이 경로에서만 쓴다. Release 뒤·이동 사이 Idle은 Katana_Idle 그대로", Step 4.
- 실제 결과: `base=Sprint_HS → Idle_Anim`, `ovr=True`가 유지된다(로그 t=136.785, 136.965). 다음 `PlaySlot`이 오기 전까지 같은 Idle_Anim이 계속 쓰인다. 이전 액션의 `idleEndHandled`와 `playingClip`이 남아 있어서 `Update`가 매 프레임 끝 포즈 분기(`:643`)를 탄다.
- 증거: `ApplyConvergeLocomotion`(`:768-823`)은 `animator.CrossFadeInFixedTime`을 직접 부르고 `SwitchBaseState`를 거치지 않는다. 그래서 `SetBaseIdleOverride(false)`(`:959`)가 실행되지 않는다. TC-11에서도 도착 뒤 `Quickshift_F > Idle_Anim`이 나왔다.
- 추정 원인(코드로 확인): 위 우회 경로. 수렴 시작 시점은 대개 웨이트가 0이라 그때 복구하면 BUG-4와 같은 튐이 생긴다. 복구 시점은 Idle로 돌아오는 크로스페이드 직전이 맞을 것으로 보이는데, 이건 추측이다.

### BUG-3: 연계가 아닌 키 베기의 꼬리 동안 출발하면 대시가 Attack 레이어에 가려진다(꼬리 길이만큼)
- 심각도: Major(§11-2 `CutForDeparture` 규칙 위반: "안 자르면 Attack 레이어가 웨이트 1로 base를 덮어 대시가 화면 밖에서 소비된다")
- 재현율: 1/1
- 환경: KeySlashTest, 키1과 리플렉션 수렴 계획
- 재현 스텝:
  1. 키1을 입력한다.
  2. 0.5초 뒤(트림 끝 뒤, 꼬리 재생 중) 수렴 계획을 넘긴다(출발 = 지금, 도착 = 지금 + 1.0초, 상한 = 지금 + 0.9초).
  3. Attack 레이어 웨이트를 본다.
- 기대 결과: 출발 프레임부터 웨이트가 내려가 Quickshift가 보인다. 근거는 CLAUDE §11-2 · §6 "다음 교전 출발이 상한에 걸리면 CutForDeparture가 트림 끝을 지금으로 당긴다".
- 실제 결과:
  - `t=244.150`(출발)부터 `245.087`(클립 끝)까지 `w=1.00`이다. Quickshift_F는 0.20 → 0.94까지 가려진 채 소비된다. 플레이어는 Attack 꼬리 포즈로 미끄러져 이동한다.
  - 클립이 끝난 뒤에야 블렌드 아웃(0.3초)이 시작되고, 그때는 이미 도착한 뒤다.
  - 예전 경로(Release)에서는 가려진 시간이 `releaseDuration` 0.5초였다. 이 기능에서는 꼬리 길이만큼 가려진다. 목록 클립의 꼬리는 최대 약 2초(Combo_01_05 2.57초 클립).
- 증거:
  - `CutForDeparture`(`:755-756`)는 `actionEndTime`·`recoveryEndTime`만 당긴다. 끝 포즈 분기의 대기 조건 `Time.time < actionEndTime + playingTailLength`(`:647`)는 수렴 여부를 보지 않고 `ApplyBlendIn`을 부른다.
  - 연계 경로는 같은 상황에서 `Time.time < convergeUntil`이면 `ApplyBlendOut`을 부른다(`:637`).
- 실전 영향(정적 분석): 특별 처치가 아닌 공격 패턴은 `SchedulePendingSuccess`가 예약하지 않는다(`:1216-1224`, `hasPending=false`). 그래서 `IsLinkedToNextAction`이 항상 거짓이다. BattleScene의 일반 키 베기는 전부 경로 3을 타므로, 패턴 마지막 키가 목록 클립(콤보 등)이면 다음 상대로 출발할 때마다 이 증상이 날 것으로 본다. BattleScene에서 재현은 하지 않았다.
- 추가 위험(정적 분석, 미재현): `CutForDeparture`가 트림 도중에 `actionEndTime`을 당기면, 핸드오버 예정 시각(`actionEndTime + tail`)이 실제 클립 끝보다 남은 트림 길이만큼 앞당겨진다. 수렴이 그보다 먼저 끝나면 끝 포즈가 아닌 프레임에서 Idle_Anim으로 넘어가 회전이 튈 수 있다(마지막 0.15초를 끊으면 손 80°).

### BUG-4: Idle_Anim으로 서 있다가 `SwitchBaseState`(Idle이 아닌 스테이트)로 넘어가는 첫 프레임에 자세가 튄다
- 심각도: Minor(연출 어긋남). 현재 이 경로를 부르는 것은 탐색 로코모션(`SetExploreLocomotion`)뿐이다.
- 재현율: 1/1(Sprint 전환), 단독 교체 확인 1/1
- 환경: KeySlashTest
- 재현 스텝:
  1. 키1을 입력하고 Idle_Anim으로 설 때까지 기다린다.
  2. 20프레임 동안 `SetExploreLocomotion(3f)`를 부른다.
  3. 첫 프레임의 본 회전 변화를 본다.
- 기대 결과: Idle_Anim에서 Sprint로 부드럽게 크로스페이드한다. 근거는 Plan Step 4 "Release 경로로 갈 때는 오버라이드를 되돌린다"의 전제(가려진 동안 교체)인데, 이 경로에 대한 명시 근거는 없어 **의견**에 가깝다.
- 실제 결과: 첫 프레임 `maxRot=119.4°(upperarm_l)`, `hipD=0.188`, 나가는 쪽 스테이트가 `Katana_Idle@4.88`로 보고됐다.
  - 단독 확인: Idle_Anim으로 선 상태에서 `SetBaseIdleOverride(false)`만 호출하면 그 프레임에 `maxRot=148.3°(head)`, `hipD=0.106`이다(t=167.311).
  - 정적 비교로 Katana_Idle 0초와 Idle_Anim 0초는 머리 140.3° 차이가 난다.
- 추정 원인(확인함): `SwitchBaseState`(`:959`)가 크로스페이드 **전에** 오버라이드를 해제한다. 그래서 웨이트 0인 동안 화면에 보이는 Idle 스테이트의 클립이 그 자리에서 Katana_Idle로 바뀐다. 오버라이드 교체는 스테이트 시간을 리셋하지 않고 클립만 바꾼다.

### BUG-5: 끝 포즈 목록에 백업 클립이 들어 있다
- 심각도: Trivial
- 재현율: 1/1(데이터)
- 환경: 프리팹 `idleEndingClips`
- 재현 스텝: 플레이어 프리팹 인스펙터에서 `idleEndingClips`를 본다.
- 기대 결과: 실제로 쓰이는 클립만 있다(의견).
- 실제 결과: `Attack_Combo_03_02_Anim_backup`이 포함돼 있다. 동작에는 영향이 없다(재생되지 않으면 조회만 늘 뿐이다). Plan '데이터'의 "Attack_Combo 13"에 이 백업이 들어가 있다.
- 증거: 베이크 결과 목록(eval 출력)

## 요약
- 정상 경로(TC-01~05), 히트스톱(TC-07), 꼬리 중 끼어들기(TC-05)는 문제없다. 핸드오버 프레임의 회전도 클립 끝과 일치한다.
- 막아야 할 것은 셋이다.
  - BUG-3: 실전 키 베기는 전부 연계 X 경로라 다음 상대로 출발할 때마다 대시가 가려질 수 있다.
  - BUG-2: 이동 뒤 Idle_Anim이 남는다.
  - BUG-1: 핸드오버 순간 골반이 8cm 순간이동한다.
- BattleScene 실전 플레이, 연계 경로 ②, EditMode 테스트는 미실행이다.

---

## 재검증 (수정 후)

- 환경: 1차와 같다(KeySlashTest, Update 단계 코루틴 입력, `onBeforeRender` 프레임 기록, 리플렉션 `DuelPlan`). 플레이 도중 리컴파일은 없었고 씬은 저장하지 않았다.
- 시나리오 하나(#A~#I)를 한 플레이 세션에서 이어서 돌렸다. 이번에는 골반의 수평 이동만 따로 `hipXZ` 열로 기록했다.
- 수정 내용 확인(정적 분석):
  - `CharacterActionPlayer.cs:649-656`: `moving` 분기
  - `:961-965`: 오버라이드 해제를 "Idle로 돌아올 때"로 옮김
  - `:1038`: `_Backup` 폴더 제외
  - `Idle_Anim` 설정: Bake Into Pose XZ = False, keepOriginalPositionXZ = False
  - `idleEndingClips` 14개(`_backup` 없음)

| 버그 | 재검증 케이스 | 결과 | 근거(프레임 로그) |
|---|---|---|---|
| BUG-1 골반 수평 튐 | #A·#C: Katana_Idle에서 키1 → 핸드오버 | **해결** (2/2) | 핸드오버 프레임 `hipXZ=0.001`(t=28.172), `0.000`(t=32.344). 수정 전에는 0.081. 회전은 8~15°로 클립 한 프레임 진행분이다(30~40ms 프레임) |
| BUG-4 Idle_Anim → Sprint 첫 프레임 튐 | #B: Idle_Anim으로 서 있을 때 `SetExploreLocomotion(3)` 20프레임 | **해결** (1/1) | 전환 첫 프레임 `maxRot=10.3°`, `hipXZ=0.007`(t=28.933, 수정 전 119.4°/0.188). 오버라이드는 Sprint로 가는 동안 유지되다가(`ovr=True`) Idle로 돌아오는 크로스페이드 프레임에 해제된다(t=29.378 `Sprint_HS>Katana_Idle ovr=False`) |
| BUG-2 이동 뒤 Idle_Anim이 남음 | #D: Idle_Anim으로 서 있을 때 수렴(1.5초, Sprint) → 도착 | **해결** (1/1). #F·#I 도착도 Katana_Idle(합 3/3) | t=34.614 `Sprint_HS>Katana_Idle ovr=False` → t=34.799 `Katana_Idle` |
| BUG-3 꼬리 중 출발 시 대시가 가려짐 | #F: 키1 → 0.5초 뒤(꼬리 중) 출발 = 지금, 도착 +1.0초 | **해결** (1/1) | 출발 t=36.116 다음 프레임부터 웨이트가 내려가 t=36.427에 0이 된다(`blendOutDuration` 0.3초). 클립 끝(atk@~1.0)을 기다리지 않고 핸드오버도 없다(`idleEnd=True`, base는 Quickshift 유지). 수정 전에는 수렴 창 1.0초 내내 웨이트 1이었다 |
| BUG-3 경계: 출발 전 보류 | #I: 키1 → 0.5초 뒤 수렴 계획(출발 +0.8초, 도착 +1.5초) | **Pass** (Plan대로) | 보류 중(t=41.137~41.941)에는 꼬리를 기다리며 웨이트 1이다. 출발 프레임(t=41.941)에 크로스페이드와 블렌드 아웃이 시작되고, 출발이 클립 끝보다 먼저라 핸드오버는 없다. 도착 뒤 Katana_Idle |
| BUG-5 백업 클립 | 프리팹 목록 | **해결** | 14개, 전부 `Actions/Attack/` 아래 |
| 회귀: 키2 | #G: Katana_Idle에서 키2(StrongAttk1) | **Pass** | t=39.128 Release 진입(`rel=True`) → 블렌드 아웃 → t=39.928 웨이트 0, base Katana_Idle |
| 회귀: 키1 정상 경로 | #A·#C·#H | **Pass** | Release 없이 클립 끝에서 Idle_Anim 0초, 웨이트 0. #H는 Release 직후 입력해 정상 진입 |

### 관찰(버그 아님 · 미확정)
- #B에서 Sprint → Katana_Idle 크로스페이드 첫 프레임(t=29.378)에 `maxRot=76.8°(middle_03_r)`, `hipXZ=0.104`가 찍혔다. 다만 그 프레임 간격이 0.143초(평소 15~25ms)라 Sprint 루프 자체의 진행분으로 보인다. 그 프레임에 오버라이드 교체(`overrideController[...]`)가 함께 일어나서, 교체가 히치를 만드는지는 이 측정으로 가를 수 없었다. 기존 코드도 `PlaySlot`마다 같은 교체를 한다.
- 정적 분석 위험(미재현): Idle_Anim → Sprint 크로스페이드가 끝나기 전에(`baseCrossFadeDuration` 안에) 다시 Idle로 돌아오면, Idle 스테이트가 아직 진행 중인 전이의 출발 쪽에 남아 있는 상태에서 클립이 교체된다. 그러면 BUG-4와 같은 부류의 튐이 날 수 있다. 탐색 입력이 한두 프레임 만에 멈추는 경우에 해당한다.

### 작업 부산물(보고)
- 1차 검증 초반에 에디터가 실제로는 Edit 모드였는데(도구가 "Already in play mode"라고 잘못 응답했다) `PlayKeySlash`를 한 번 불렀다. 그 결과 `SendTrailMessage("StartSwordTrail")`이 **KeySlashTest 씬(편집 상태)에 트레일 오브젝트 하나를 남긴 것으로 보인다**.
  - 루트 오브젝트 수가 검증 시작 때 11개, 지금 12개다. `Weapon_Katana_01_Blade - Generated Mesh Trail - Layer 1`이 3개 있다(인스턴스 ID −497626 / −498316 / −500330).
  - 셋이 똑같아서 어느 것이 추가분인지 가를 수 없고, 씬을 수정하지 않는다는 규칙에 따라 지우지 않았다. 씬을 저장하기 전에 확인이 필요하다.
