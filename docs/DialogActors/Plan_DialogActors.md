# Plan — 대화 중 배우 애니메이션 (DialogActors)

근거: `Research_DialogActors.md`. 확정: 경호원 (가) 추가 대화 모델 · 오노 (가) `Actor_Ono` 그대로.

## 목표
오노 일행 대화 동안 **말하는 사람이 몸짓을 하고, 듣는 사람은 대기 동작으로 듣는다.** 대화하는 경호원 한 명과 오노만 전투와 무관한 대화 모델이다.

## 동작 규칙
- 자기 줄이 시작되면 → 그 배우의 **제스처 클립 하나**(겹치지 않게 돌아가며), 끝나면 대기로 돌아온다.
- 강조 줄이면 → **큰 몸짓 목록**에서 고른다(오노 2 · 4번 줄).
- 남의 줄이면 → 대기(듣는 동작).
- 대화가 끝나면 → 대기.

## 클립 배정 (초안 — 구현 때 눈으로 보고 다듬는다)
| 배우 | 대기 | 제스처 | 강조 |
|---|---|---|---|
| **오노**(겁먹고 소리 지르는 중간 브로커) | `Talking_Expressive_Idle` | `Talking_Expressive_HandGesture01 ~ 11` | `Talking_Expressive_FullBody01 ~ 08` |
| **경호원**(담담한 하수인) | `Talking_ToughGuy_Idle` | `Talking_ToughGuy_HandGesture01 ~ 14` 중 몸짓이 작은 것 4 ~ 5개 | (없음) |

## Steps

- [x] **Step 1 — 줄 시작 이벤트** (`DialogUI`)
  - `public static event Action<DialogData> LineStarted` — 줄이 시작될 때마다(강조 여부 무관). 대사 창이 닫힐 때 `LineStarted(null)`. 표시 계층은 누가 듣는지 모른다.
  - `onEmphasisLine`(씬 배선 UnityEvent)은 그대로 둔다.

- [x] **Step 2 — `DialogActor` 컴포넌트** (`Character/`, 배우 Animator 오브젝트에)
  - 직렬화: `speaker`(화자 이름 — `DialogData.name`과 같은 문자열) · `idle` · `gestures[]` · `emphasisGestures[]` · `crossFade`(0.25초).
  - Animator는 **공용 컨트롤러 하나**(`05. Animations/Animator/DialogActor.controller`: `Idle` · `GestureA` · `GestureB` 세 상태, 자리표시 클립) + 배우별 `AnimatorOverrideController`를 런타임에 만든다. 제스처는 A/B를 번갈아 써서 재생 중인 상태의 클립을 갈아 끼우지 않는다(튐 방지). 제스처가 끝나면 `Idle`로 크로스페이드(상태 전이 Exit Time).
  - `DialogUI.LineStarted` 구독(`OnEnable`/`OnDisable`).
  - ponytail: 표정(VRM 블렌드셰이프) · 립싱크 · 시선은 안 한다 — 오노 · 경호원 모델엔 표정이 없다.

- [x] **Step 3 — 대화 모델 둘**
  - **경호원 `Garage/Actor_TalkGuard`**: `Enemy_HannyaYakuza`의 모델(메시 · 가면 · 아바타)만 사본으로, 전투 컴포넌트 없이 + `Animator`(DialogActor 컨트롤러) + `DialogActor`(speaker = 「경호원」). 자리 — **(가) 확정**:
    - (가) **추천** — 오노 옆 빈자리(오노 왼쪽 앞 약 1.5m, `Cam_OnoTalk`에 오노와 같이 잡히게)에 **추가로** 세운다. 전투 적 9명은 그대로. 대화가 끝나고 낙하 Timeline이 시작될 때(화면이 데크 위 키라로 컷된 순간) 끈다 — 착지 뒤 화면엔 전투 적만 남는다.
    - (나) 전투 적 한 명(가장 가까운 자리)을 대화 동안 숨기고 그 자리에 대화 모델을 세웠다가, 낙하 Timeline 시작에 다시 바꾼다 — 전투 적과 대화 모델이 같은 사람으로 이어진다. `EnemyDirector`에 "자리 n의 적 숨기기/보이기"가 필요하다(코드 추가).
  - **오노** — **(가) 확정**:
    - (가) **추천** — 지금의 `Actor_Ono`를 그대로 대화 모델로 쓴다. 이미 전투와 무관한 연출 배우(Animator만)라 새로 만들 필요가 없다 — `DialogActor`(speaker = 「오노」)만 붙인다. 드릴 21에서 전투 적으로 바뀌는 흐름도 그대로.
    - (나) 대화 전용 모델 `Actor_OnoTalk`를 새로 만들고 대화 동안만 `Actor_Ono`와 바꿔 세운다.
  - 둘 다 대화 클립 Import를 Root Bake Into Pose(제자리)로 맞춘다.

- [x] **Step 4 — 시퀀스 배선**
  - (가)안 경호원: 낙하 Timeline 스텝 앞에 `SetActive 'TalkGuard' = False` — 슬롯 `TalkGuard` 추가. 대화 시작 전엔 켜져 있다(씬 기본 켬).
  - 오노는 배선 없음(구독만).

- [x] **Step 5 — 문서**: `Character/CLAUDE.md`(대화 배우 — §6-3 옆) · `SequenceSystem/CLAUDE.md` §15(`DialogUI.LineStarted`) · 루트 `CLAUDE.md` 폴더 구조 · `Scenario_Tutorial.md` 8.

- [ ] **Step 6 — QA** (`game-qa-tester`, `QA_DialogActors.md`): 줄마다 화자만 몸짓 · 강조 줄 큰 몸짓 · 듣는 쪽 대기 · 클립 튐 · 대화 모델이 낙하 뒤 안 보임 · 오토플레이.

## 범위 밖
- 다른 대화 장면(술집 오가타 등) — 같은 컴포넌트로 붙일 수 있게만 만든다.
- 경호원 · 오노 정식 모델(오노는 지금 임시 모델 `Stage1Enemy`).

---

## 구현 결과 (실측)
- 클립 확정(손 · 머리 · 골반 이동량을 재서 골랐다): 경호원 대기 `Talking_ToughGuy_Idle`(FBX 안 이름 `Take 001`) · 제스처 ToughGuy 07 · 01 · 02 · 06 · 09(가장 작은 다섯). 오노 대기 `Talking_Expressive_Idle` · 제스처 Expressive HandGesture 01 ~ 06 · 08 ~ 11(07은 커서 뺐다) · 강조 Expressive FullBody 03 · 05 · 06 · 08(팔을 크게 드는 넷).
- `Actor_TalkGuard` (1.1, 0, 9.6), 오노를 바라봄 — `Cam_OnoTalk`에서 오노 오른쪽에 겹치지 않게 들어온다(첫 자리 (2.2, 0, 9.4)는 화면 오른쪽 끝에 반쯤 잘려 옮겼다). 칼 · 트레일은 끔.
- 시퀀스 24 `SetActive 'TalkGuard' = False`(대사 뒤 · 낙하 Timeline 앞).
- 플레이 기록(오토): 줄마다 화자만 제스처(경호원 07 → 09 → 02, 오노 강조 4번 줄 FullBody08), 듣는 쪽 대기, 대화 뒤 오노는 원래 클립(`Samurai_Idle`)으로 돌아가고 대화 경호원은 꺼진다.
- 알려진 것: 오노 임시 모델(`Stage1Enemy`)은 손에 칼이 붙어 있어 칼을 든 채 몸짓한다 — 정식 모델이 오면 사라진다.
