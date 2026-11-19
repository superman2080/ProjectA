# Plan — 납도 자세의 칼·칼집 위치

근거: `Research_WeaponSheathe.md`

## 방식
칼과 칼집을 **부모를 갈아 끼우는 방식**으로 옮긴다(소켓 전환). 옛 무기 커브를 새 모델에 다시 붙이는 방식은 결정 1-B에서 이미 버렸다(옛 체형 기준이라 손에서 떨어진다). 옛 커브는 **언제 옮길지와 어떤 자세로 둘지를 재는 데만** 쓴다.

| 상태 | 칼 | 칼집 |
|---|---|---|
| 전투 자세(지금과 같음) | 오른손 `WeaponSocket_R` | 허리 `WeaponSocket_Waist` |
| 납도 자세(`Katana_Idle` · `Sp_Walk` · 대시) | 칼집 안(`SheathedSwordSocket`) | 허리 |
| `Release` 1구간: 칼집 잡기 ~ 칼 들어가기 전 | 오른손 | 왼손(`WeaponSocket_L`) |
| `Release` 2구간: 칼이 들어가는 중 | 오른손 자세 → 칼집 안 자세로 보간 | 왼손 |
| `Release` 3구간: 칼집 놓은 뒤 | 칼집 안 | 허리 |

- `Release` 도중 이동(취소)하거나 탐색을 떠나면 즉시 전투 자세로 돌린다. 발도 연출은 없다(앞 결정과 같다).

## 단계
- [x] Step 1: **측정**(에디터 eval, 일회성). 옛 프리팹을 Animator + PlayableGraph(루트 모션 꺼짐)로 샘플링한다. 결과는 Plan 결과 절에 숫자로 남긴다. 잴 것:
  - **칼집 안 칼 자세**: `Katana_Idle`에서 `add_weapon_r`을 `add_weapon_l` 기준으로 잰 값. 칼집 메시가 옛 것과 같은 프리팹이라 그대로 옮겨진다.
  - **왼손에 쥔 칼집 자세**: `Release`의 칼집 잡은 구간에서 `add_weapon_l`을 새 모델 `hand.L` 기준으로 옮겨 잰 중앙값. 결정 1-A와 같은 방법이다.
  - **`Release` 시각 셋**:
    - 칼집 잡음: 칼집이 골반 고정에서 벗어나는 순간
    - 칼 들어가기 시작 / 끝: 칼과 칼집의 방향이 맞는 순간, 거리가 0이 되는 순간
    - 칼집 놓음: 칼집이 골반 고정으로 돌아오는 순간
- [x] Step 2: `Player_KiraGirl.prefab`에 소켓 둘을 추가하고 Step 1 값을 넣는다.
  - (실제) `hips/WeaponSocket_WaistSheathed` · `Weapon_Katana_01_sheath/SheathedBladeSocket` — 왼손 소켓 대신 `hand.L` 기준 표(결과 절)
- [x] Step 3: `WeaponHolder` 컴포넌트를 추가한다(`Character/`, 플레이어 프리팹).
  - 소켓 네 개와 칼·칼집 루트를 배선한다.
  - (실제) `SetDrawn` · `BeginRelease` · `SetSheathed` — 부모는 그대로 두고 `LateUpdate`에서 월드 자세를 쓴다(결과 절: `SetParent`가 Animator를 되돌린다고 봤으나 진짜 원인은 래치였다 — 그래도 계층을 안 건드리는 편이 안전해 유지).
  - 플레이 중 리컴파일에 대비해 상태는 직렬화 필드에 둔다(§10).
- [x] Step 4: `CharacterActionPlayer`에 연결한다. `Release` 시각 셋은 클립 초 단위로 `CharacterActionPlayer`의 `sheatheClip` 옆 필드에 둔다(클립과 짝이라 같은 자리에 둔다).
  - 납도 시작: 시각에 맞춰 1 → 2 → 3구간으로 넘긴다(`TickSheathe`가 경과 시간으로 판단한다).
  - 납도 완료(`Katana_Idle`): 칼은 칼집 안, 칼집은 허리.
  - 취소와 `ExitExploreStance`: 전투 자세로 돌린다.
  - `WeaponHolder`가 비어 있으면 아무 일도 안 한다(예전 동작 그대로).
- [x] Step 5: 칼날 트레일 확인. 납도 자세에서 트레일이 켜지면 안 된다. 칼 오브젝트를 옮길 뿐이라 트레일 배선은 그대로다.
- [x] Step 6: `Explore_GizmoTest`에서 확인한다. 게임 뷰 캡처로 칼이 칼집에 들어 있는지, `Release` 중 칼집이 왼손에 있는지 본다. 확인할 것:
  - 납도 자세 정지·걷기·대시
  - `Release` 세 구간
  - `Release` 중 이동(취소)
  - 교전 시작
- [x] Step 7: CLAUDE.md §6(칼 소켓 항목)과 §18에 한 줄씩 반영한다.

## 결과(구현 중 바뀐 것)
- **부모를 갈아 끼우지 않는다.** 칼·칼집은 원래 소켓의 자식으로 두고 `WeaponHolder.LateUpdate`가 월드 자세만 덮어쓴다(전투 자세로 돌아갈 때 로컬을 0으로 되돌린다).
- **고정 오프셋이 아니라 구운 표다**(30fps, 71프레임). 옛 프리팹에 Release를 직접 재생해(Animator + PlayableGraph, 루트 모션 꺼짐) 쟀다:
  - 왼손은 Release **전 구간**에서 칼집을 쥐고 있다(옛 손 ↔ 칼집 0.20~0.24m). 새 `hand.L` 기준 자세가 7cm · 30° 흘러서 표로 둔다(칼집 = `hand.L` 기준).
  - 칼은 1.17s까지 오른손에 있지만 **쥔 자세가 전투 쥔 자세와 약 90° 다르다** → 칼은 `hand.R` 기준 표를 따라가고(처음 0.5초 동안 전투 쥔 자세에서 블렌드), 1.0~1.23s(들어가는 구간)에 칼집 기준 표로 넘어간다.
  - 칼집 안 칼: 칼집 기준 오프셋 0, 회전 (0, 180, 0) → `SheathedBladeSocket`.
  - 납도 자리 칼집: `Katana_Idle` · `Sp_Walk` 평균(흩어짐 최대 3.5cm) → `hips/WeaponSocket_WaistSheathed`. 전투 허리 소켓과 3~4cm · 약 8° 다르다.
- 굽기는 `Tools/Weapon Sheathe/Bake Player_KiraGirl`(`WeaponSheatheBaker`) — 다시 눌러도 된다.
- **함께 고친 버그**: 탐색이 base 레이어를 쥐는 래치가 시간(0.1초)뿐이라 0.1초 넘는 프레임 하나에 풀려 `CharacterActionPlayer.Update`가 Release 도중 Idle로 덮었다(실측: 화면 캡처 히치에서 0.6초에 끊김). 직전 프레임에 탐색이 불렀으면 주인으로 보는 프레임 래치를 더했다.
- 확인(`Explore_GizmoTest`, 게임 뷰 캡처 + 수치): Release 0.8s 칼은 오른손 · 칼집은 왼손, 1.1s 칼이 칼집으로 들어감, 1.5s 이후 칼-칼집 0.000m, 납도 자세에서 칼집 = 납도 자리 0.000m, 전투 자세로 돌아가면 두 로컬 0.

## 질문(답변 완료)
1. **칼이 칼집으로 들어가는 구간(2구간)**: 측정한 0.97~1.26s 동안 손 자세에서 칼집 안 자세로 보간하는 방식(제안)이 괜찮을까요? 보간 없이 끝나는 순간에 바로 칼집 안으로 옮기는 방식도 있지만, 그러면 칼이 순간이동하는 것처럼 보입니다.
2. **왼손에 쥔 칼집 자세**는 측정값으로 먼저 넣고, 어색하면 프리팹의 `WeaponSocket_L`을 직접 손보시는 방식이면 될까요?
