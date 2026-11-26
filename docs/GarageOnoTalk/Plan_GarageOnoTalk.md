# Plan — 낙하 전 오노 일행 대사 (GarageOnoTalk)

근거: `Research_GarageOnoTalk.md`. 피드백 반영본(확정 → 구현 완료).

## 목표
낙하 직전, 팩스를 보는 대신 **주차장에서 대기하는 경호원들 시점**에서 오노와 경호원이 나누는 말을 듣는다. 대사만으로 "오노가 조직 돈에 손을 댔고, 그래서 조직에서 잘렸고(절연장), 오늘 밤 도망치려 한다"를 짐작할 수 있다.

## 대사 (확정)
**일반 대사 창(`DialogUI`)** 에 한 줄씩(사용자 확정 — 전투 대사 창이 아니다). 넘기기는 숫자키 · 버튼.

| # | 화자 | 대사 | 강조 | 드러나는 것 |
|---|---|---|---|---|
| 1 | 경호원 | 차는 십 분 뒤 도착합니다. | | 도망 중 |
| 2 | 오노 | 십 분? 씨발, 그 사이에 목 날아가면 니가 책임질 거야? | **O** | 시간에 쫓기고 겁먹었다 |
| 3 | 경호원 | …본부 금고에 손을 대셨으면, 각오는 하셨어야죠. | | **조직 돈에 손댔다** |
| 4 | 오노 | 빌린 거라고, 이 새끼야! 연말에 다 채워 넣을 거였어! | **O** | 횡령을 사실상 인정 |
| 5 | 경호원 | 절연장이 돌았습니다. 오늘 밤 안에 누군가 옵니다. | | **조직에서 잘렸고, 표적이 됐다** |
| 6 | 오노 | 그러니까 니들한테 돈 처바르는 거잖아! 입 닥치고 지키기나 해! | (「입 닥치고」는 강조 안 함, 사용자 확정) | 경호원도 돈으로 산 사람들 |

> 말투: **경호원**은 하수인 — 짧고 낮게, 존대는 하되 감정이 없다. **오노**는 천박하고 비속어 섞인 고함 — 겁을 감추려고 더 소리 지른다. 5번 「누군가 옵니다」 바로 다음 컷이 데크 위의 키라다.

## Steps

- [x] **Step 1 — 대사 창 확장** (`DialogUI` · `DialogStep`)
  - `DialogData.emphasis`(새 필드, 끝에 추가) — 줄이 시작될 때 `DialogUI.onEmphasisLine`(UnityEvent)이 한 번 난다. 표시 계층은 효과가 무엇인지 모른다(씬에서 배선).
  - `DialogUI.Advance()` — 버튼과 같은 넘김 경로.
  - `DialogStep.patternHandlerSlot`(선택) — 채우면 숫자키(`OnNodeConnected`)로도 넘긴다(튜토리얼은 숫자키만 쓴다). 튜토리얼 오토(`Runner.AutoInput`)면 `AutoInputDelay`마다 `Advance`를 시도한다 — 지금까지 오토는 대사 스텝을 지원하지 않았다(docs/TutorialAutoplay "생기면 같은 스위치로").
  - ~~`TimelineBarkRelay`(Timeline Signal → 전투 대사 창)~~ — 전투 대사 창을 안 쓰기로 바뀌어 만들었다가 지웠다.

- [x] **Step 2 — 대화 샷은 시퀀스에서, 낙하 Timeline은 짧게**
  - 일반 대사는 입력을 기다리므로 Timeline 도중에 못 띄운다 → 시퀀스 22 ~ 25:
    `Shot 'CamOnoTalk' 0s`(우선순위 16, `restoreOnExit` 끔) → `Dialog x6`(숫자키) → `Timeline 'TL_Tutorial_GarageDrop'` → `SetActive 'CamOnoTalk' = False`(안 끄면 Timeline이 끝난 뒤 우선순위 16으로 다시 이긴다).
  - **카메라 `Cam_OnoTalk`** (3.4, 1.55, 6.6) → (0.6, 1.35, 8.4)를 본다 — 대기하는 경호원 무리 옆(오노 오른쪽)에 선 한 명의 눈높이. 경호원 앞줄 사이(첫 안)에서는 가운데 경호원이 오노를 가려서 옮겼다. `CinemachineImpulseListener`.
  - **`TL_Tutorial_GarageDrop`**: 팩스 샷(`Cam_FaxShoulder` 2.5 ~ 5.5)과 `HandFax` 트랙을 지우고 뒤를 3초 당겼다 → **6.68초**(서서 내려다봄 0 ~ 2.5 → 칼 뽑기 2.5 → 낙하 3.9 → 착지 5.52). `Drop_Path` 낙하 키도 같이 당김. 오브젝트 `HandFax` · `Cam_FaxShoulder`는 씬에 남아 있다(안 쓰임 — 지워도 된다).

- [x] **Step 2-1 — 강조 대사: 효과음 + 카메라 쉐이크**
  - `Garage/OnoShoutFx`: `CinemachineImpulseSource`(Bump 0.18초, 속도 (0.22, 0.08, 0) — 좌우로 툭) + `AudioSource`(`Deadly Kombat Free version/body_hit_small_20.wav`, 2D, 볼륨 0.8). `DialogUI.onEmphasisLine` → `GenerateImpulse` · `Play`.
  - ⚠ `CameraDirector` 쉐이크(카탈로그)는 쓰지 않는다 — 판정 이벤트에 묶인 전투 연출이다.

- [x] **Step 3 — 문서**: `SequenceSystem/CLAUDE.md` §15(넘기기 · 강조 · 대화 컷 짜는 법) · `Scenario_Tutorial.md` 8.

- [x] **Step 4 — QA** — 통과(Critical · Major 없음, `QA_GarageOnoTalk.md`). 의견 BUG-01 · 02는 docs/DialogRestyle에서 다룬다. (`game-qa-tester`, `QA_GarageOnoTalk.md`)

## 실측 (에디터 플레이, 오토)
- 대사 6줄이 차례로 뜨고 오토로 넘어간다. 2 · 4번 줄 시작에 카메라가 약 0.2초 · 15cm 튄다(2번 21.27초, 4번 25.17초).
- 대사가 끝나면 낙하 컷이 재생되고(6.68초), 끝나면 게임플레이 카메라로 돌아온다(`Cam_OnoTalk`가 다시 이기지 않음).
- 부수: 새 한글 글자 때문에 동적 폰트 아틀라스 `NotoSansKR SDF.asset`이 갱신됐다.
