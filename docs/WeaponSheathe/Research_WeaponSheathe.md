# Research — 납도 자세의 칼·칼집 위치

## 요청
- `Katana_Idle` · `Release` · `Sp_Walk`에서 칼이 손에 붙어 있어, 손이 움직이면 칼집에서 칼이 튀어나온다.
- `Release`는 왼손에 칼집을 쥐고 넣어야 자연스러운데, 지금은 칼집 없이 넣는 동작만 나온다.

## 현재 구조(docs/PlayerModelSwap 결정 1-A)
- 칼은 `hand.R/WeaponSocket_R/Weapon_Katana_01_Blade`에 **고정**돼 있다. 칼날 안쪽 노드에 `HS_SwordMeshTrail`이 있다.
- 칼집은 `hips/WeaponSocket_Waist/Weapon_Katana_01_sheath`에 **고정**돼 있다.
- 옛 모델은 칼과 칼집을 클립의 Generic 커브(`root/add_weapon_r` · `root/add_weapon_l`)로 움직였다. 새 모델에는 그 뼈가 없어 커브가 붙지 않는다. 그래서 그 결정 당시에도 "칼을 뽑고 넣는 동작은 표현되지 않는다"를 감수했고, "어색한 클립이 나오면 별도 작업"으로 남겨 뒀다(Plan_PlayerModelSwap 결정 1). **이번이 그 작업이다.**
- `Katana_Idle` · `Sp_Walk` · `Release`에는 옛 무기 커브가 들어 있다(확인함). 옛 프리팹 `Char_School_Katana_FullBody-Magica cloth2`에 붙여 재면 옛 모델에서 칼이 어디 있었는지 알 수 있다.

## 옛 커브 실측(옛 프리팹, 클립 샘플)

| 클립 | 칼 ↔ 칼집 거리 | 칼집 위치 | 칼의 상태 |
|---|---|---|---|
| `Katana_Idle` | **0.00m**(전 구간) | 골반 기준 고정(0.30m) | 칼집 안 |
| `Sp_Walk` | **0.00m**(전 구간) | 골반 기준 고정 | 칼집 안 |
| `Release` | 0.66m → 0.97s부터 방향 일치 → **1.26s에 0.00m** | 왼손 근처로 움직였다가 돌아감(아래 주의) | 0.97~1.26s 동안 칼집으로 미끄러져 들어감 |

- ⚠ **`AnimationClip.SampleAnimation`으로 잰 몸 위치는 믿을 수 없다.** 휴머노이드 클립의 루트 이동을 골격째 보내서, 몸이 수 m 떨어진 자리로 간다(`Release`에서 손과 칼 사이가 4.5m로 나왔다). 그래서 위 표의 칼 ↔ 칼집 거리처럼 **두 무기 커브 사이의 관계**는 믿을 수 있지만, 칼집 ↔ 왼손 거리는 이 방법으로는 못 쓴다. 손 기준 측정은 `ClipMarkPreview`처럼 Animator + PlayableGraph(Apply Root Motion 꺼짐)로 샘플링해야 한다(CLAUDE.md §1-1 검 경로 분석 항목).
- 옛 측정 관용구가 이미 있다. 결정 1-A의 쥔 오프셋은 "옛 클립 샘플에서 옛 칼 위치를 새 `hand.R` 기준으로 옮겨 잰 중앙값"이었다(회전 편차 중앙값 약 4°). 칼집을 왼손에 쥔 오프셋도 같은 방법으로 잴 수 있다.

## 정리
- `Katana_Idle`과 `Sp_Walk`에서 칼은 **칼집 안**에 있어야 하고, 칼집은 **허리**에 있어야 한다.
- `Release`는 세 구간으로 나뉜다.
  1. 칼집을 왼손으로 잡는다 → 칼집이 왼손을 따라간다.
  2. 칼이 칼집으로 들어간다(약 0.97~1.26s).
  3. 칼집이 허리로 돌아간다.

  1과 3의 정확한 시각은 Animator 샘플링으로 다시 재야 한다.
- 전투 자세(`Idle_Anim`과 전투 클립 전부)는 지금 그대로(칼은 오른손, 칼집은 허리)다.
