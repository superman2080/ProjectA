# Research — 컷신 대역이 손으로 오브젝트를 집는다 (2026-11-26)

요청: IK로 손을 뻗어 오브젝트를 집는 기능을 **일반화**한다. 범위(사용자 결정) — **컷신 대역·연출 배우만**, **Timeline으로 구동**, **손가락 쥐기 포즈 포함**. 탐색 중 상호작용으로 쥐는 상황도 Timeline 컷으로 처리한다(전투 플레이어 프리팹에는 안 붙인다).

## 1. 지금 있는 것 — 팩스 종이 한 장 전용 (docs/TutorialScenario K)
- `Character/OfficeActorRig.cs` + 씬 `Office/Kira_OfficeActor/Rig_Office`(Animation Rigging 1.4.1):
  - 시선 `MultiAimConstraint` 셋(가슴 0.15 · 목 0.35 · 머리 0.6), 허리 숙임 Aim(척추, 무게 1), **왼팔** `TwoBoneIKConstraint`(회전 무게 0.7, 힌트 `HandHint`).
  - 공개 동작 `LookAtFax` · `LookAtPaper` · `Reach` · `Grab` · `Lift` · `Release`(종이가 꺼지면 스스로) — Timeline Signal(`SignalReceiver`)이 부른다.
  - **대상이 박혀 있다**: 종이(`FaxPaper`) · 왼손 · 집는 자리(`PaperAnchor/GrabHand`) · 들 자리(`LiftPoint`)가 전부 직렬화 필드 하나씩. Signal은 인자를 못 실어서 "무엇을 집나"를 Timeline에서 고를 수 없다.
- 제약 구성(축 · 힌트 · 목표 오브젝트)은 eval 스크립트로 한 번 만든 것이다 — 다른 대역에 다시 만들 도구가 없다.

## 2. 이번에 확인된 함정 (일반화에 그대로 적용해야 하는 규칙)
| 함정 | 원인 | 규칙 |
|---|---|---|
| 손이 90° 돌아감 · 손목 꺾임 | 손 뼈 축을 가정(손바닥 = −X). 실측은 −Z | **손 축은 손가락 뼈 위치로 실측**한다 — 손가락 = 손→가운데 첫마디, 손바닥 = 손가락 × (검지→새끼)(왼손 기준, 오른손은 부호 반대) |
| 손목 한 관절에 비틀림이 몰림 | 팔뚝 비틀림 뼈 없음 + 회전 무게 1 | IK 회전 무게 0.7 |
| 팔이 몸 안으로 | 목표가 어깨 바로 아래, 힌트가 몸 뒤 | 힌트는 **몸 바깥 · 약간 앞**, 목표는 어깨 기준 같은 쪽 앞 |
| 손이 안 닿음 | 높이 차 0.6m > 팔 0.44m | 닿는 범위 ≈ 어깨에서 0.6m(허리 숙임 포함). 밖이면 배치로 맞춘다 — **걸어가서 집는 동작은 없다** |
| 상체가 과하게 접힘 | 숙임 + 시선 Aim이 겹침 | 숙이는 동안 시선 무게를 줄인다(`lookScaleWhileLeaning` 0.5) |
| 집는 순간 자세 튐 | 무게 배율을 즉시 바꿈 | 모든 무게는 시간 보간 |

## 3. 대역의 구조
- `Garage/Kira_CutsceneDouble`: 루트 = 위치 경로 전용 Animator(`Drop_Path.anim`), 자식 `Model` = 인간형 클립 전용 Animator — **Timeline Animation 트랙이 몬다**(`TL_Tutorial_GarageDrop`).
- `Office/Kira_OfficeActor`: Animator 하나 + 대기 컨트롤러(`Talking_Casual_Idle`), Timeline은 Signal만 건다.
- ⚠ **확인 필요**: Timeline Animation 트랙이 모는 Animator(`Model`)에서 `RigBuilder`가 Timeline 출력 위에 적용되는지. Animation Rigging은 Timeline과 같이 쓰도록 되어 있지만(공식 문서 Timeline 연동) 이 프로젝트에서 검증한 적은 없다 → Plan 첫 단계에서 확인.

## 4. 쥐기 포즈 — 자산이 없다
- 프로젝트에 손가락만 다루는 클립 · 마스크가 없다(`*.mask`는 `PlayerAvatarMask` · `EnemyUpperBodyMask`뿐, 손 클립 0). `Samurai_Katana/.../Pick.FBX` · `Pick_Floor.FBX`는 몸 전체 줍기 클립이라 IK와 섞으면 주인이 둘이 된다.
- 방법 셋:
  - (a) Animator 레이어 + 손가락 마스크 + 쥐기 클립 — 대역 `Model`은 Timeline이 몰아 컨트롤러 레이어가 덮인다. Timeline Override 트랙(마스크)은 되지만 사무실 배우처럼 컨트롤러로 도는 배우에 Animation 트랙을 걸면 대기 동작이 멈춘다.
  - (b) `HumanPoseHandler`로 손가락 근육만 바꿔 다시 쓰기 — 몸 전체를 근육으로 왕복해 IK 결과를 흔들 위험.
  - (c) **`LateUpdate`에서 손가락 뼈를 굽힌다** — 굽힘 축 = 손 실측 축(손가락 × 손바닥), 마디별 각도 × 쥐기 무게. Animator · Timeline · Rigging이 다 끝난 뒤라 주인이 겹치지 않고(손가락은 아무도 안 쓴다), 자산이 필요 없으며 모델이 바뀌어도 축을 실측하므로 그대로 돈다. VRM 스프링은 손가락에 없다.
- → (c)가 가장 단순하다. 포즈는 손가락 다섯 × 굽힘 정도 값으로 둔다(쥐기 · 집기(엄지+검지) · 펴기).

## 5. Timeline에서 "무엇을 집나"를 고르는 방법
- Signal(`SignalEmitter`)은 인자가 없다 → 대상마다 메서드 · Signal 에셋을 늘려야 한다(지금 방식의 한계).
- **커스텀 마커**(`Marker` + `INotification`)는 필드를 가질 수 있다 — `ExposedReference<GrabPoint>`로 씬 오브젝트를 가리키고, 받는 쪽(`INotificationReceiver`)이 `origin.GetGraph().GetResolver()`로 풀어 쓴다. 마커를 올릴 트랙은 바인딩 타입을 지정한 `MarkerTrack` 하나.
- 클립(구간)형 트랙도 가능하지만 이 기능의 사건은 "그 순간 시작"(뻗기 · 쥐기 · 들기 · 놓기)이라 마커가 맞다 — 지속 시간은 마커 필드로.
