# Plan — 끝 포즈가 Idle이면 Idle로 남기 (IdleEndPose)

근거: `Research_IdleEndPose.md`

## 동작
연계 X(경로 3)에서, 재생 중인 클립의 **마지막 프레임이 `Idle_Anim` 첫 프레임과 같으면**:
- Release를 **건너뛴다**.
- 클립을 **끝까지** 재생한다(트림 끝에서 자르지 않는다 — 제자리 복귀 꼬리가 곧 Idle로 돌아오는 동작이다).
- 클립이 끝나는 순간 base Idle을 `Idle_Anim` **0초부터** 재생하고 Attack 레이어 웨이트를 **즉시 0**으로 내린다(두 포즈가 같아 블렌드가 필요 없다).
- 끝 포즈가 다르면 지금 그대로(Release → `Katana_Idle`).

연계 경로(1·2)는 바꾸지 않는다 — 다음 공격이 곧 끊는다.

## 결정 (확정)
- `Idle_Anim`은 **이 경로에서만** 쓴다. Release 뒤·이동 사이 Idle은 `Katana_Idle` 그대로.
- 끝 포즈 판정은 **에디터에서 미리 계산한 데이터**다 — 런타임은 샘플링하지 않는다(히치·Transform 부작용 0).

## 데이터
- `CharacterActionPlayer.idleEndingClips : AnimationClip[]` — 끝 포즈가 `Idle_Anim`과 같은 클립 목록. 런타임은 `HashSet`으로 바꿔 조회만 한다.
- 채우는 것은 에디터 메뉴 하나(`CharacterActionPlayer` 인스펙터 컨텍스트 메뉴 `끝 포즈 Idle 클립 계산`): 프로젝트의 휴머노이드 `AnimationClip` 전부에 대해 **마지막 프레임 근육 vs `Idle_Anim` 첫 프레임 근육**(`AnimationUtility.GetEditorCurve`, Research의 측정과 같은 식)의 최대 차가 `endPoseTolerance`(0.05) 이하면 넣는다. 결과 개수와 이름을 콘솔에 찍는다.
- 루프 클립은 제외한다(끝나지 않고 첫 프레임으로 감긴다). 실행 결과 15개(Attack_Combo 13 · Air_Attack_05/06_Out).
- ⚠ 새 클립을 추가·수정하면 다시 눌러야 한다(저장된 값이라 자동으로 안 따라온다). 목록 밖 클립은 예전 동작(Release)이라 빠뜨려도 깨지지 않는다.

## 단계
- [x] Step 1: `CharacterActionPlayer`에 필드 추가 — `endPoseIdleClip`(Idle_Anim), `baseIdleClip`(Katana_Idle, 오버라이드 키), `idleEndingClips`, `endPoseTolerance`(0.05, 에디터 계산 전용). 클립 둘 중 하나라도 비면 기능 꺼짐(예전 동작).
- [x] Step 2: 에디터 계산 메뉴(`#if UNITY_EDITOR` `[ContextMenu]`) — 위 '데이터'대로 `idleEndingClips`를 채우고 `SetDirty`.
- [x] Step 3: `PlaySlot`에서 재생 클립과 그 클립이 끝나는 실제 시각(시작 오프셋·배속에서 역산, 트림 끝 뒤 배속 1 복원 반영)을 기억한다.
- [x] Step 4: `Update` 경로 3 분기 — 재생 클립이 목록에 있으면 `TriggerRelease` 대신 클립 끝까지 웨이트 1 유지 → base Idle 클립을 `Idle_Anim`으로 오버라이드하고 0초부터 재생 → 웨이트 0. Release 경로로 갈 때는 오버라이드를 `Katana_Idle`로 되돌린다.
- [x] Step 5: 플레이어 프리팹 배선 + 메뉴 실행(콤보 클립 4개가 잡히는지) + KeySlashTest 씬에서 확인 — 콤보 클립은 `Idle_Anim`으로 남고, Medium/Light/Strong은 예전처럼 Release.
