# Research — 끝 포즈가 Idle이면 Idle로 남기 (IdleEndPose)

## 요청
액션 클립이 끝날 때 포즈가 `Assets/05. Animations/Clip/Idle/Idle_Anim.anim`과 같으면 그 Idle 자세로 남게 한다.

## 현재 복귀 경로 (`CharacterActionPlayer.Update`)
트림 끝(`actionEndTime`) → `recoveryHoldDuration`(0.25초) 노출 → 세 갈래:
1. 연계 O · 간격 부족 — 웨이트 1 유지, 다음 공격으로 잇는다.
2. 연계 O · 간격 여유 — base를 `Katana_Idle`로 두고 Attack 레이어 웨이트를 내린다(`ApplyBlendOut`).
3. 연계 X — `TriggerRelease()`로 Release 스테이트를 `releaseDuration`에 압축 완주 → base `Katana_Idle`로 블렌드 아웃.

- base Idle 스테이트 이름은 `idleStateName = "Katana_Idle"`(`PlayerAnimator.controller`). 클립 교체는 `overrideController[원본 클립] = 새 클립` 관용구(Sprint·Quickshift가 이미 쓴다).
- 키 베기(`HandleKeySlash`)도 `PlaySlot` → 같은 복귀 경로를 탄다. 트림 끝 뒤에도 클립은 계속 재생된다(트림 끝은 재생 끝이 아니다, §6).
- 재생 중인 클립 참조는 따로 저장하지 않는다(`PlaySlot`이 placeholder에 꽂기만 한다).

## `Idle_Anim`
- 새 에셋(git 미추적), 길이 2.17초, 휴머노이드, 루프, 첫 프레임 = 끝 프레임(근육 최대 차 0.000). 어디서도 참조하지 않는다.

## 측정 — 키 세트 클립의 마지막 프레임 vs `Idle_Anim` 첫 프레임 (휴머노이드 근육 123개 최대 차)

| 클립 | 차 |
|---|---|
| Attack_Combo_01_01_Anim · 01_03 · 01_04 · 03_02 | **0.000** |
| StrongAttk1·2, LightAttk2·3, MediumAttk1·2·3 | 2.651 |

- 0과 2.65로 깨끗하게 갈린다 — 허용치를 미세 조정할 필요가 없다(0.05면 충분).
- 2.651은 손가락 근육(`LeftHand.Ring.Spread`)이다. 그 클립들은 손가락 커브가 없어 기본값으로 읽힌다 — 손가락만 빼도 몸 포즈 자체가 Idle과 다르다고 보는 것이 맞다(별도 확인은 Plan의 검증 단계).

## 제약
- 런타임에서는 `AnimationUtility`(커브 읽기)를 못 쓴다. 끝 포즈를 알려면 ① 에디터에서 미리 판정해 저장하거나 ② 런타임에 클립을 샘플링해 `HumanPoseHandler`로 근육을 읽어야 한다.
- ②의 `SampleAnimation`은 골격(과 휴머노이드 루트)을 움직인다. Animator가 같은 프레임 뒤에 다시 쓰므로 화면엔 안 남지만, Transform 위치·회전은 저장했다 되돌려야 안전하다.
- 곡 도중 첫 샘플링은 히치가 될 수 있다(§5) — 결과를 클립별로 캐시하고, 키 세트 클립은 시작 시 미리 판정한다.
