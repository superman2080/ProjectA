# Camera — 카메라 연출 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 7-1. 카메라 연출 (Camera)
- **`CameraDirector`**: 카메라 연출의 유일 관리 지점. `PatternHandler`의 기존 이벤트만 구독하는 **순수 연출**(판정에 개입하지 않음). **연출 추가 = 카탈로그에 한 줄**.
- **`CameraCueCatalog`**: `CameraTrigger` enum(PatternSuccess/PatternMiss/PatternFailure/EnemyKilled — 처치 큐는 `OnEnemyBurst`, §11-3) + `CameraCueEntry`(진폭·지속). 감쇠 곡선은 공식 `(1-t)²`, 주파수는 director 공용 값 하나.
- **큐 시각은 화면에서 사건이 일어나는 순간에 맞춘다**: 성공/실패(표적 파괴)는 **`info.ImpactTime()`**(= `Deadline + Pattern.ImpactOffset`, §6·§11과 **같은 확장 메서드**), 피격은 `CharacterActionPlayer.OnPlayerHit`(= **적 칼이 닿는 `impactTime`**). **실패는 사건이 둘이라 큐도 둘이다.** ⚠ 단 `Attacker.Player` 실패는 안 맞으므로 `PatternFailure` 하나만 난다.
- **예약은 최대 하나**다 — 패턴 완료가 순차적이고 A의 Deadline(A 마지막노드 +0.1초)보다 B의 완료가 최소 0.4초 뒤다.
- **Perlin은 채널이 하나라 겹침이 합성되지 않는다.** 새 쉐이크는 타이머를 재시작하되 **진폭은 큰 쪽을 취한다**(덮어쓰면 세기가 뚝 떨어짐). **휴지값은 0이 아니라 씬의 현재 값**(`AmplitudeGain` 0.1)이라 `Awake`에서 캐시해 그리로 복귀한다.
- 상세: `docs/CameraDirection/`

### 7-2. 카메라 프레이밍 · 인트로 (CameraDirector)
`CameraDirector`가 하는 일은 **셋**이고 서로 다른 층에 산다 — **쉐이크**(노이즈 채널) / **프레이밍**(무엇을 담을지) / **인트로**(어느 vcam을 쓸지). **Cinemachine 타입은 `ApplyShake`·`ApplyFraming`·`IntroRoutine` 세 이음매에만 등장한다.** **세 기능은 각자 독립적으로 꺼진다** — 배선이 빠진 기능만 조용히 비활성된다.

**프레이밍** — 교전 상대가 있으면 플레이어와 함께, 없으면 플레이어만.
- **⚠ 카메라는 플레이어 후면 180° 안에 있는 동안 움직이지 않고, 넘으면 넘친 만큼만 따라 돈다**(`CameraDirector.KeepRearHemisphere`). 매 프레임 `DeltaAngle(플레이어 yaw, 리그 yaw)`가 `rearHalfAngle`(90°)를 넘으면 리그 yaw를 그 경계 쪽으로 `rearFollowSpeed`(360°/s, 0 = 제한 없음) 상한으로 옮긴다 — **등 뒤로 되돌리지 않는다**. 리그 yaw는 `AimRig`가 게임플레이 vcam의 `FollowOffset`(씬 값을 yaw만큼 돌린 것)으로 쓰는 값이고(같으면 정뒤), 시작 구도만 `shoulderYaw`(30°)로 비스듬히 선다. `rearHalfAngle = 180`이면 시작 구도에 고정된다. **⚠ 컷이 아니라 연속 이동이라 `PreviousStateIsValid`를 건드리면 안 된다** — 끄면 매 프레임 순간이동이 된다. `lockActiveAngle`을 끄면 플레이어 yaw 추종이다. 상세: `docs/CameraFixedAngle/`
- **⚠ `GroupFraming.DollyRange.x`는 0이다** — 음수면 프레이밍이 그 하한에 붙어 실제 거리가 저작값보다 짧아진다. 거리 노브는 `Cam_ShoulderBack.FollowOffset`(현재 (0, 3.5, −11)) 하나다. ⚠ 씬 값이 기준이다 — `CameraDirector`가 시작 시 읽어 `gameplayBaseOffset`으로 캐시하고 매 프레임 yaw만큼 돌려 덮어쓰므로 **플레이 중 인스펙터 수정은 반영되지 않는다**.
- 씬 구성: `CameraTargetGroup`(`CinemachineTargetGroup`)이 게임플레이 vcam의 `TrackingTarget`, vcam에 `CinemachineGroupFraming`(`SizeAdjustment = DollyOnly` — Zoom이면 원근이 왜곡된다).
- **그룹은 `RotationMode = Manual`, vcam은 `BindingMode = LockToTarget`.** 이 조합이라 `FollowOffset`이 **그룹 오브젝트의 로컬 축**으로 해석되고, `CameraDirector`가 그룹 회전을 **플레이어 yaw로 몰아** 카메라 궤도가 등 뒤로 따라 돈다. ⚠ `GroupAverage`로 바꾸면 회전이 **멤버 배치에서 파생**돼 구도가 적을 따라 돌고, 상대 가중치 0 구간에서는 튄다.
- **⚠ 카메라는 플레이어의 회전 속도를 복사하지 않는다.** `PlayerCombatMover.turnDuration`(0.15초)을 따르면 상대가 반대편으로 바뀔 때 **화면이 0.15초에 반 바퀴 돈다.** `CameraDirector.cameraTurnDamping`(0.45초)으로 `SmoothDampAngle`(각도 랩어라운드 + 속도 승계) 뒤따른다.
- 멤버는 **고정 2칸**(0=플레이어 w=1, 1=상대 w=0~1). 넣었다 뺐다 하면 바운드가 계단식으로 튄다.
- 그룹 위치는 `GroupAverage`(가중 평균)이고 상대 가중치가 1이라 **화면 중심 = 플레이어와 상대의 평균 위치**다. `RotationComposer`는 데드존 없이(`DeadZone` 꺼짐, 감쇠 0.2) 그 점을 조준하고, `GroupFraming`(감쇠 0.3, `DollyRange` (0, 8))이 둘을 담을 만큼 물러난다.
- **⚠ 그룹 멤버는 루트가 아니라 골반 본이다**(`CameraDirector.frameAtHips`, 휴머노이드만 — 아니면 루트). 루트(발바닥)를 걸면 `RotationComposer.TargetOffset.y`와 `GroupFraming.CenterOffset.y`를 따로 맞춰야 해 둘이 싸운다. 골반에 걸면 **두 컴포넌트가 오프셋 0으로 같은 점을 본다** (`Cam_ShoulderBack`: `TargetOffset` 0 · `CenterOffset` 0 · `FollowOffset` (0, 3.5, −11)). 앵커는 대상이 바뀔 때만 다시 찾는다(`SetOpponent`·`SetAmbusher`). ⚠ 거리 판정(`ResolveWeight`)은 여전히 루트로 잰다.
- **⚠ 현재 상대는 거리와 무관하게 언제나 담는다**(`alwaysFrameOpponent`, 기본 켜짐). 끄면 거리식: `fullFrameDistance`(3m) 이하면 w=1, `dropoffDistance`(6m) 이상이면 w=0. 기습자 칸은 계속 거리식이다.
- **⚠ 대상을 갈아끼울 때 가중치를 0으로 리셋한다.** 대상 위치는 순간이동하므로 이월하면 감쇠 동안 그룹이 먼 한 점을 껴안아 **카메라가 바깥으로 튄다.**

**인트로** — 곡 시작 전 로우앵글부터 훑고 올라가 게임플레이 구도로 고정.
- **두 도막**: ① `CinemachineSplineDolly` 주행(씬의 `IntroSpline`) ② `CinemachineBrain` 블렌드. 시각은 `ChartPlayer.OnCountdownStarted`에서 온다.
- **경로는 코드가 모른다.** 좌표·높이·곡률 전부 씬의 `SplineContainer`에 있고 코드는 `CameraPosition` 0→1만 민다. **`PositionUnits = Normalized`가 그 전제**라 어긋나면 경고를 찍는다(경로가 조용히 일부만 재생됨). 코드가 주는 건 속도 배분(`introEase`)뿐.
- **블렌드 시간은 `Brain.DefaultBlend.BlendTime`에서 읽는다**(`Time`이 아니라 — `Cut`이면 0을 돌려주는 실효값). ⚠ 씬의 Brain 값이 런타임 값이 아니다 — `CameraDirector.angleBlendDuration`이 `Awake`에서 그것을 **덮어쓴다**.
- **⚠ 인트로에는 컷으로 들어간다**(`brain.ActiveBlend = null`). **⚠ 한 프레임만 기다리면 안 된다** — Brain이 우선순위 변화를 알아채는 프레임이 밀릴 수 있어(탐색 씬에서 넘어오는 경로는 **3프레임 뒤**) 블렌드가 나타날 때까지 최대 `IntroCutGuardFrames`(8) 프레임 지켜본다. 놓치면 들어오는 블렌드 동안 **스플라인은 달리는데 어깨너머 구도**가 보이고, `travel` 창이 두 번 깎여 인트로 구도를 못 볼 수 있다. 컷이 안 보이는 이유는 곡 시작이 검은 화면에서 열리기 때문(§9 `ScreenFader`). 상세: `docs/CameraFraming/Research_CameraIntroBlend.md`
- **끝점을 게임플레이 구도에 정확히 맞출 의무가 없다** — 차이는 블렌드가 흡수한다.
- 인트로 vcam은 TargetGroup을 안 쓰고 플레이어를 `LookAt`으로 직접 본다(두 기능이 한 값으로 얽히지 않게). 노이즈도 안 붙인다. **휴지 우선순위는 −10** — 0이면 게임플레이 vcam과 동점이라 승자가 활성화 순서에 달린다.
- 상세: `docs/CameraFraming/` · 등 뒤 추적: `docs/CameraOverShoulder/`

### 7-5. 게임플레이 카메라는 한 대다
- **게임플레이 vcam은 `Cam_ShoulderBack` 하나**(씬 우선순위 10)이고 `CameraDirector.gameplayCamera`가 가리킨다. 설계 기록: `docs/CameraSwitch/` · `docs/CameraFixedAngle/` 5차.
- **우선순위는 씬이 든다** — 10은 인트로(20)·시퀀스 샷(`CameraShotStep`, 15)에 지고 인트로 휴지값(−10)은 이긴다.
- **카메라를 마음껏 움직여도 되는 구조적 이유**: 루트 Canvas가 **`ScreenSpaceOverlay`**라 패턴인풋·포커스 링이 카메라와 완전히 독립이다.
- **⚠ 쉐이크·펀치는 `brain.ActiveVirtualCamera`(live vcam)에 건다** — 인트로·시퀀스 샷이 live일 수 있다. 휴지값(Perlin 진폭·주파수, 렌즈 FOV)은 **대상별로 캐시**하고, 대상이 바뀌면 **이전 vcam을 반드시 휴지값으로 되돌린다**. Brain/live 조회 실패 시 `gameplayCamera`로 폴백.
- `angleBlendDuration` · `cutBetweenAngles`는 이름이 앵글 교체 시절 것이지만 **인트로 마무리**가 읽는다(§7-2, `Brain.DefaultBlend`) — 지우면 안 된다.
