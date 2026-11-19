# Plan — 탐색 로코모션(걷기 · 대시 · 납도 Idle)

근거: `Research_ExploreLocomotion.md`

## 동작 정리

| 상태 | 서 있을 때 | 걸을 때 | 대시(LShift) |
|---|---|---|---|
| 전투 자세(탐색 진입 직후 · 전투 뒤) | `Idle_Anim` | `Walk_F_Anim` | 기존 대시(`Sprint_HS`) |
| 납도 자세 | `Katana_Idle` | `Sp_Walk` | 기존 대시(`Sprint_HS`) |

- 전투 자세에서 **`sheatheDelay`(기본 3초)** 동안 서 있으면 `Take`를 1회 재생한다. 끝나면 납도 자세로 바뀐다.
- `Take` 재생 중에 움직이면 납도를 취소하고 전투 자세로 걷는다. 타이머는 0부터 다시 잰다.
- 납도 자세에서 걷거나 대시해도 납도 자세는 유지된다. 전투 자세로 돌아가는 것은 탐색이 끝날 때(전투 시작)뿐이다.
- 탐색이 끝나면(`PlayerExploreMover` 비활성) Idle 클립을 즉시 `Idle_Anim`으로 되돌린다. 발도 애니메이션은 없다.

## 단계
- [x] Step 1: `CharacterActionPlayer`에 필드를 추가한다(Explore Locomotion 헤더).
  - `sheatheClip`(Take)
  - `sheatheDelay`(3초)
  - `exploreSheathedWalkClip`(Sp_Walk)

  기존 `exploreWalkClip`은 전투 자세 걷기로 쓰고, `exploreRunClip`은 비워 둔다(비면 원본 `Sprint_HS`). 납도 Idle 클립은 따로 두지 않는다 — `baseIdleClip`이 이미 `Katana_Idle`이고 그 클립이 오버라이드 키이므로, `overrideController[baseIdleClip] = baseIdleClip`이 곧 원본 복원이다.
- [x] Step 2: 상태 셋(전투 자세 · 납도 중 · 납도 자세)을 `SetExploreLocomotion`에 넣는다.
  - 서 있는 시간을 잰다.
  - 지연이 넘으면 `Take` → `Quickshift` 스테이트 클립 교체(`ApplyQuickshiftClip`) + `QuickshiftSpeed` 1로 재생한다.
  - 끝나면 Idle 오버라이드를 `Katana_Idle`로 바꾸고 Idle로 전환한다.
  - 움직이면 상태에 따라 걷기 클립을 고른다.
- [x] Step 3: 걷기 배속 기준을 클립에서 읽는다. 클립의 `averageSpeed`가 0보다 크면 그 값을 쓰고, 아니면 기존 `exploreWalkReferenceSpeed`를 쓴다. 걷기 클립이 둘(1.62 · 1.38 m/s)이라 기준값 하나로는 한쪽이 미끄러진다.
- [x] Step 4: `ExitExploreStance()`를 추가한다. Idle 오버라이드를 `Idle_Anim`으로 되돌리고 상태·타이머를 초기화한다. `PlayerExploreMover.OnDisable`에서 부른다(모드 전환 = 컴포넌트 비활성이라 새 배선이 없다).
- [x] Step 5: `Player_KiraGirl.prefab`에 `sheatheClip` = Take, `exploreWalkClip` = Walk_F_Anim, `exploreSheathedWalkClip` = Sp_Walk를 배선한다. 세 씬이 같이 따라온다.
- [x] Step 6: 걷기 속도를 조정한다(아래 질문 1). 이어서 `CombatRig`의 `PlayerExploreMover.moveSpeed`와 `sprintSpeedMultiplier`를 바꾼다. 이 둘은 프리팹이 아니라 씬 값이다.
- [x] Step 7: `Explore_GizmoTest`에서 플레이로 확인한다. 확인할 것:
  - 서 있으면 3초 뒤 Take → Katana_Idle
  - 걷기 · 대시 클립
  - Take 중 이동 취소
  - 교전 시작 시 Idle_Anim으로 복귀
  - 교전 뒤 Walk_F_Anim
- [x] Step 8: CLAUDE.md §18(또는 §6 Idle 항목)에 "탐색에서는 Idle이 납도 자세로 바뀐다"를 한 줄 추가한다.

## 결과
- 확정: 걷기 2 m/s(대시 ×3.5 = 7 m/s) · 납도 지연 3초 · Take 중 이동 = 납도 취소 · 발도 연출 없음.
- 걷기 속도는 `CombatRig` · `Tutorial`에 적용했다. `BattleScene`은 손대지 않기로 해서 되돌렸다 — 그 씬의 탐색 이동은 4 m/s로 남는다.
- 프리팹 `sprintClip`에 `Sprint_HS`를 배선했다(비어 있으면 클립 교체가 아예 안 돌았다 — "걷기 = 대시"의 원인).
- `Explore_GizmoTest` 플레이 확인: 3초 정지 → Take → Katana_Idle · 납도 걷기 Sp_Walk · 시야에 들어 교전 시작 시 Idle_Anim · 전투 자세 걷기 Walk_F_Anim · 대시 Sprint_HS · Take 중 이동 → 전투 자세(Walk_F_Anim). 키 입력은 Input System 상태 이벤트로 넣었다.

## 후속 수정(피드백)
- [x] 납도 클립을 `Take` → `Special/Release.anim`(2.33초)으로 바꿨다. 흐름: Idle_Anim →(블렌드) Release 끝까지 →(블렌드) Katana_Idle.
- [x] 걷기 ↔ 대시가 같은 Sprint 스테이트의 클립 교체라 블렌드 없이 튀었다 → `PlayerAnimator` base 레이어에 `Walk` 스테이트(+ `WalkSpeed`)를 추가해 걷기는 그 스테이트로 간다. 크로스페이드 확인(Walk_F_Anim/Sp_Walk ↔ Sprint_HS, Release 중 이동 → Walk).

## 질문(답변 완료)
1. **걷기 속도.** 지금 4 m/s는 걷기 클립(1.4~1.6 m/s)의 2.5~2.9배라, 배속 상한 2.0에 걸려 발이 미끄러진다. 제안: 걷기 `moveSpeed` 2 m/s, 대시 배수 3.5(대시 속도는 지금과 같은 7 m/s). 대신 걷기 상한만 올리는 방법도 있지만 그러면 걸음이 종종걸음이 된다.
2. **납도 지연.** 3초면 되나요?
3. **Take 중 이동.** 취소(제안)인가요, 아니면 Take를 끝까지 재생한 뒤 움직이게 할까요?
4. **전투 시작 시 발도 연출.** 지금은 없음(즉시 `Idle_Anim`)으로 잡았습니다. 납도 자세에서 기습당하는 순간에 발도 클립이 필요하면 클립을 지정해 주세요.
