# Research — 탐색 로코모션(걷기 · 대시 · 납도 Idle)

## 요청
- 탐색 중 걷기와 대시(LShift)가 같은 애니메이션이라 이상하다.
- Idle이 언제나 칼을 든 자세(`Idle_Anim`)라 이상하다.
- 탐색에서 전투가 없으면 몇 초 뒤 `Move/Take.anim` → `Idle/Katana_Idle.anim`(이하 **납도 자세**).
- 납도 자세에서 걷기 = `Move/Sp_Walk.anim`, 대시 = 기존 대시 애니메이션.
- 전투 뒤 아직 `Idle_Anim`(이하 **전투 자세**)이면 걷기 = `Move/Walk_F_Anim.anim`.

## 현재 구조
- 탐색 이동은 `PlayerExploreMover.Update`가 매 프레임 `CharacterActionPlayer.SetExploreLocomotion(speed, sprinting)`을 부른다. 이 컴포넌트는 `PlayerModeDirector`가 Explore 모드에서만 켠다.
- `PlayerAnimator.controller`의 base 레이어(`Running Layer`)에는 스테이트가 셋 있다. Attack Layer는 휴지 시 웨이트가 0이다.

  | 스테이트 | 원본 클립 | 배속 파라미터 |
  |---|---|---|
  | `Katana_Idle` | `Katana_Idle` | — |
  | `Sprint` | `Sprint_HS` | `SprintSpeed` |
  | `Quickshift` | `Quickshift_F` | `QuickshiftSpeed` |

- `CharacterActionPlayer.Awake`가 `overrideController[baseIdleClip] = endPoseIdleClip`으로 Idle 스테이트의 클립을 **영구히** `Idle_Anim`으로 바꾼다(§6 "Idle은 언제나 Idle_Anim"). `baseIdleClip`은 이미 `Katana_Idle.anim`이다.
- 걷기와 달리기는 클립 교체로 갈린다(`SetExploreLocomotion` → `ApplySprintClip`, 키 = `sprintClip`). 문제는 `Player_KiraGirl.prefab`의 다음 세 필드가 **전부 비어 있다**는 것이다:
  - `sprintClip`: 비어 있으면 `ApplySprintClip`이 아무것도 안 한다.
  - `exploreWalkClip`
  - `exploreRunClip`

  그래서 걷기든 대시든 `Sprint_HS`가 나온다. **이것이 "같은 애니메이션"의 원인이다.**
- 속도: 걷기 `moveSpeed` 4 m/s, 대시 ×1.75 = 7 m/s. 배속은 `이동속도 / 기준속도`를 `sprintSpeedRange` (1.2, 2.0)로 자른 값이다.

## 클립

| 클립 | 길이 | 루프 | 클립 자체 이동 속도 |
|---|---|---|---|
| Take | 1.73s | 아니오 | 0 |
| Katana_Idle | 2.50s | 예 | 0 |
| Sp_Walk | 1.13s | 예 | 1.62 m/s |
| Walk_F_Anim | 1.33s | 예 | 1.38 m/s |
| Idle_Anim | 2.17s | 예 | 0 |

**⚠ 걷기 클립은 1.4~1.6 m/s짜리인데 탐색 걷기 속도는 4 m/s다.** 배속 상한(2.0)에 걸려 발이 미끄러진다(4 / 1.38 = 2.9배 필요).

## 제약
- 전투 일습이 세 벌이지만(`BattleScene` · `CombatRig` · `Tutorial`, §18) 플레이어는 셋 다 `Player_KiraGirl.prefab` 인스턴스다. 그래서 배선은 프리팹 한 곳에서 끝난다.
- 새 애니메이터 스테이트는 필요 없다. 클립 교체 관용구(`ApplySprintClip` · `ApplyQuickshiftClip`)를 그대로 쓰면 된다.
- 전투 중 Idle은 계속 `Idle_Anim`이어야 한다. §6의 끝 포즈 인계가 이 클립 첫 프레임에 의존한다.
