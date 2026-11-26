# QA_DialogActors

검증 환경: Unity 6000.3.11f1 에디터 플레이(CLI `eval_file` 훅 기록 + `ScreenCapture`). 코드·씬·에셋 수정 없음, 씬 저장 없음, 끝나고 edit 모드.
씬: `Tutorial`(판정 창 0.10/0.25 — 이 QA는 대사라 무관). 플레이 중 리컴파일 없음. 총 2회 플레이(1회차 로그 `QA_captures/_run_log.txt`, 2회차 `_run2_log.txt`; 훅이 중복 설치돼 로그 줄이 두 번씩 찍힌다 — 동작 영향 없음).
방법: `SequenceRunner.debugAutoInput`을 스텝 19에서 끄고 스텝 25에서 복원, 줄마다 3.0~5.0초 뒤 `PatternHandler.DebugPressKey(4)`로 넘김. 매 프레임 두 배우의 Animator 상태·클립·전환·뼈 회전 변화량 기록.
범위: 요청에 따라 범위 축소 — 아래 "생략" 참고.
유닛테스트: 이 작업은 해당 asmdef 테스트 없음 — 미실행.

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 1 `DialogUI.LineStarted` | 완료 | `UI/DialogUI.cs:44` 선언, `:226` 줄 시작 발행, `:317` 닫힘 시 `null`. 플레이에서 6줄 + 종료(null) 수신 확인 |
| 2 `DialogActor` | 완료 | `Character/DialogActor.cs`. Borrow/Release, A/B 교대, 구독 `OnEnable`/`OnDisable` |
| 3 대화 모델 둘 | 완료 | 실행 중 `Actor_Ono`(0.8,0,8.6) · `Actor_TalkGuard`(1.1,0,9.6) 둘 다 `DialogActor` 보유 확인 |
| 4 시퀀스 배선 | 완료(번호 불일치) | 시퀀스에서 `Dialog x6`은 **인덱스 23**, `SetActive 'TalkGuard' = False`는 **24**, 낙하 Timeline 25 (런타임 덤프). Plan 본문의 "22~24"는 한 칸 어긋난 표기 |
| 5 문서 | 완료 | `Character/CLAUDE.md` §6-4 확인 (그 외 문서는 미확인) |
| 6 QA | 이 문서 | |
범위 밖 변경: 발견 없음.

## 테스트 케이스
| ID | 분류 | 절차 | 기대 | 결과 |
|---|---|---|---|---|
| TC-01 | 정상 | 줄마다 사람 속도로 넘김 | 화자만 제스처 | Pass (경호원 줄 1·3·5 = 경호원 제스처, 오노 줄 2·4·6 = 오노 제스처. 남의 줄 동안 상대는 Idle 유지) |
| TC-02 | 정상 | 강조 줄 2·4 | 오노 큰 몸짓 | Pass (줄2 `FullBody05`, 줄4 `FullBody08` / 비강조 줄6 `HandGesture08`) |
| TC-03 | 정상 | 제스처 종료 | 대기로 자연 복귀 | Pass (제스처 1.5~2.5초 뒤 Idle, 줄 시작 전에 복귀) |
| TC-04 | 경계 | 클립 전환 튐(뼈 회전 프레임당 변화량) | 급변 없음 | Pass — 단 아래 주의. 전환 구간 최대 변화량 5~16도/프레임 |
| TC-05 | 회귀 | 대화 끝(`LineStarted(null)`) | 컨트롤러 원복 | Pass (오노 `EnemyAnimator`/`Samurai_Idle`로 복귀, 같은 프레임) |
| TC-06 | 회귀 | 대화 끝 뒤 TalkGuard | 꺼짐 | Pass (끝난 다음 프레임 스텝 25에서 inactive) |
| TC-07 | 회귀 | 이후 드릴 진행 · 전투 적 수 | 정상 | Pass (대화 중 EnemyView 9명 → 드릴 진행에 따라 8·5·4·3·2·1, 스텝 29~43 정상 진행, 대화 경호원이 수에 안 섞임) |
| TC-08 | 회귀 | 낙하 뒤 화면 | 대화 경호원 안 남음 | Pass (`after_drop.png` — 전투 적들만, 오노 모델은 뒤쪽에 Samurai_Idle로 서 있음) |
| TC-09 | 회귀 | 드릴 21에서 오노가 전투 적으로 바뀜 | 흐름 안 깨짐 | **미확인** — 기록 구간(스텝 43까지) 동안 `Actor_Ono`의 비활성 전환이 잡히지 않았다. "드릴 21"이 어느 스텝인지 시퀀스 라벨로 특정하지 못했다 |
| TC-10 | 정상 | 콘솔 에러 | 게임 코드 에러 없음 | Pass (에러는 CLI 도구의 5초 타임아웃 로그뿐, 게임 코드 에러 0) |

## 버그
없음(Major 이상 없음). 아래는 주의 사항.

### NOTE-01: 대화 끝에서 Animator 컨트롤러 원복이 블렌드 없이 즉시 일어나 포즈가 한 프레임에 크게 바뀐다
- 심각도: Trivial (현재 흐름에선 보이지 않음)
- 재현율: 2/2회
- 환경: Tutorial, 줄 6 뒤 `LineStarted(null)`
- 로그: `LINE end(null)` 프레임에 오노 `maxBoneDelta=73.8~76.6도`(R_Forearm/R_Upperarm), 경호원 96.6도. `Talking_Expressive_Idle` → `Samurai_Idle`(nt=0)로 즉시 교체.
- 보이는가: 같은 프레임에 카메라가 `CamOnoTalk (3.4,1.6,6.6)` → 낙하 카메라 (0.6,7.3,-12.6)로 컷돼서 화면엔 안 나온다(`end0.png`/`end05.png`는 컷 뒤 화면).
- 위험: 이 컷에 기대고 있다. 다른 장면에서 카메라 컷 없이 `DialogActor`를 쓰면 포즈가 튄다. `Release`에서 크로스페이드가 없다(코드 `DialogActor.cs` `Release`, 확인).

### NOTE-02: 큰 몸짓 중 몸이 옆으로 밀리는 것처럼 보인다
- `Talking_Expressive_FullBody08` 중 `dlg_line4.png`에서 오노 몸이 오른쪽(경호원 쪽)으로 치우친다. `transform.position`은 (0.8,0,8.6) 고정이라 클립 안의 골반 이동(루트 모션이 포즈에 구워지지 않은 부분)으로 추정(추측). 프레임 밖으로 나가거나 경호원과 겹치지는 않았다.

### 측정 아티팩트(버그 아님)
로그의 60~76도 급변 3건은 내 `ScreenCapture`가 만든 0.35초 프레임 정지 직후 프레임이다(`f1793`, `f2394`, `f3134`). 캡처 없는 구간의 전환은 최대 16도/프레임.

## 확인된 사실 (화면)
`dlg_line2/3/4.png`: 오노(가운데 회색 모델)와 대화 경호원(오른쪽 세단 옆, 붉은 가면)이 겹치지 않고 프레임 안에 있다. 이 항목은 요청에서 생략 대상이었지만 캡처에서 이미 보여 적어 둔다(전수 검증 아님).

## 생략 (범위 축소)
- 같은 제스처 연속 여부 전수(로그상 경호원 01·07·01 / 오노 FB05·FB08·HG08로 연속 중복은 없었으나 표본 1회)
- 구도 상세(여러 줄 · 여러 회차)
- 오토플레이 완주: 두 회차 모두 `Explore_Stage1`까지 로드됐다(관찰만, 케이스로 세지 않음)
- 드릴 21에서 오노가 전투 적으로 바뀌는 흐름 — TC-09 미확인
- 실제 키보드 입력 경로(`DebugPressKey`만 사용)
