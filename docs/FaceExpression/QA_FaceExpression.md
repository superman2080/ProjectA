# QA_FaceExpression

검증일 2026-12-23 · Unity 6000.3.11f1 · 에디터 플레이 모드.
씬: `Tutorial`, `Explore_Tutorial`. 판정 창과 무관한 대화 검증이다(`Tutorial` 0.10/0.25).

방법: 매 프레임 `DialogUI.CurrentLine` · `IsVoicing`과 모든 `DialogFace`의 셰이프 값을 기록했다. 게임 카메라는 `ScreenCapture`로 찍었다.
- 실행 1 (ko): 튜토리얼 전체를 오토로 재생하고 `Explore_Tutorial` 술집 · 배웅 대화까지 이어 갔다.
- 실행 2 (ja): 같은 흐름에 0.12초마다 `DialogUI.Advance()`를 연타했다.
- 실행 3 (ja): `Run_Ogata.Play()`를 일반 속도로 재생하고, 대사 도중 한 번 다시 재생했다.
- 경계 케이스: `DialogUI.SetDialog` · `Advance` · `ShowPrompt`를 직접 호출했다.
- 클로즈업: 플레이 중 임시 카메라를 두고 셰이프와 깜빡임을 강제로 넣었다. `Ono_Plea`는 컬링을 피하려고 `updateWhenOffscreen`을 런타임에서만 켰다.

결과: **Pass 17 · Fail 1 · 미실행 3**. 현재 대사 데이터에서 재현되는 버그는 없다.

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 1 키라 셰이프 | 완료 | `Kira_Girl_Head_Face` 셰이프 26개 중 `Face_*` · `Mouth_*` 10개, 16번부터. 블렌더 스크립트는 다시 돌리지 않았다 |
| 2 Unity 굽기 | 완료 | 세 메시 모두 10개. 오가타 · 오노 `Blink` 0번, 키라 `EA_blink` 0번. `Character/Editor/FaceShapeBaker.cs` |
| 3 키라 확인 | 완료 | 술집 게임 화면에서 입 · 이 확인 |
| 4 오가타 · 오노 | 완료 | 클로즈업에서 안경 · 콧수염 · 눈이 함께 움직임 |
| 5 표정 표 | 완료 | `FaceExpressionTable.asset` 값이 `ArtDirection.md` §6-1 전 항목과 같고 `찡그림` 별칭이 있음 |
| 6 `DialogFace` | 완료(기록된 차이) | `LineStarted` 대신 매 프레임 읽기(Plan "구현 결과"에 기록). `Character/DialogFace.cs:57-70`, `UI/DialogUI.cs:343-347` |
| 7 씬 배선 | 완료 | 5명 모두 화자 ID · 표 · 머리 · 머티리얼 슬롯 연결(`Teeth`, `MouthInner`) |
| 8 키라 대사 표정 | 범위 밖 | 사용자 확인 대기 |
| 9 문서 | 완료 | `Character/CLAUDE.md` §6-6, 루트 `CLAUDE.md` 폴더 구조 · § 표 |

## 테스트 케이스
| ID | 분류 | 전제 · 절차 | 기대 | 결과 |
|---|---|---|---|---|
| T01 | 정상 | 튜토리얼 경호원 · 오노 대화 6줄 | 오노 줄에만 `Actor_Ono` 입이 움직임 | Pass (오노 줄 최대 76~93, 경호원 줄 0) |
| T02 | 정상 | 무릎 꿇은 대화 9줄 | 화자만 입이 움직임 | Pass (`Ono_Plea` · `Kira_PleaDouble` 상호 0) |
| T03 | 정상 | 술집 대화(오가타 · 키라) · 배웅 대화 | 화자만 입이 움직임 | Pass |
| T04 | 정상 | 오노 Plead / Plead / Grudge / Curse / Fear | 표의 세기 | Pass (Sad 60 + Surprised 30, 같음, Angry 70, Angry 90, Surprised 90) |
| T05 | 정상 | 남의 줄 | 입은 다물고 직전 표정 유지 | Pass |
| T06 | 경계 | 「……!」 줄(오노 Fear) | 입 셰이프 0 | Pass (전 프레임 0. 의견 O-1 참고) |
| T07 | 경계 | ko · ja의 공백 · 문장부호(`… . , ! ? 。 、`) | `IsVoicing` 거짓 | Pass |
| T08 | 정상 | 대화 종료 후 | 전 셰이프 0 | Pass (약 0.2초에 걸쳐 0, 대기 구간에 남은 값 0건) |
| T09 | 실패 | 타자 중 연타 넘기기(ja) | 남거나 튀지 않음 | Pass |
| T10 | 경계 | 튜토리얼 오토, 대화 스텝 사이 · 씬 전환 | 남거나 튀지 않음 | Pass |
| T11 | 실패 | 대사 도중 시퀀스 다시 재생 | 새 줄부터 정상 | Pass |
| T12 | 경계 | `printTime` 0, 표에 없는 표정, 타자 중 `Advance` | 입 0 / 무표정 / 0.15초 안에 다묾 | Pass |
| T13 | 실패 | 대사 도중 `DialogFace` 끄고 다시 켜기 | 끄면 즉시 0, 켜면 복귀 | Pass |
| T14 | 경계 | 화자가 남으로 바뀜, 대사 뒤 프롬프트 표시 | 표정 유지, 프롬프트에서는 무표정 | Pass |
| T15 | 정상 | 언어 ko · ja | 두 언어 모두 입이 움직임 | Pass |
| T16 | 회귀 | 깜빡임: `Actor_Ono` · `Ono_Plea` · `Kira_PleaDouble` | 계속 깜빡임 | Pass (오가타 · 술집 키라는 P-2) |
| T17 | 회귀 | 현재 데이터의 표정 + 깜빡임(오노 · 오가타, 키라 Surprised 0.3) | 눈이 깨지지 않음 | Pass |
| T18 | 경계 | 키라 `Surprised` 0.8 / 0.9 + 깜빡임 | 눈이 감김 | **Fail** (BUG-1) |
| T19 | 회귀 | `Ono_Plea` 게임 카메라, Fear 샷 | 머리 · 머리카락이 보임 | Pass (P-1 참고) |
| T20 | 회귀 | 콘솔 | `DialogFace` 에러 · 경고 없음 | Pass |
| T21 | 정상 | 굽기 메뉴 · 블렌더 스크립트 재실행 | 결과가 같음 | 미실행(에셋을 저장하게 됨) |
| T22 | 정상 | 키라 대사 표정(Step 8) | 줄별 표정 | 미실행(데이터 없음) |
| T23 | 정상 | 실제 키보드 · 마우스로 넘기기 | `Advance`와 같은 동작 | 미실행(`Advance()` 직접 호출로만 확인) |

## 버그
### BUG-1: 키라가 놀람(`Surprised` 0.8 이상) 상태에서 깜빡이면 눈이 덜 감기고 눈동자가 비친다
- 심각도: Minor. **지금 데이터로는 나오지 않는다**(키라 대사에 표정이 없다). Step 8 초안의 `의아함`(0.3)은 정상이다. `놀람`(0.8)을 키라 줄에 적으면 나온다.
- 재현율: 0.8 1/1, 0.9 2/2 (클로즈업 캡처)
- 환경: `Explore_Tutorial` 플레이 모드, `Kira_BarDouble/Model`
- 재현 스텝
  1. 플레이 모드에서 `Kira_BarDouble`을 활성화하고 그 `Model`의 `DialogFace`를 끈다.
  2. 머리 `SkinnedMeshRenderer`의 `Face_Surprised`를 80으로 둔다.
  3. `Model`의 `Vrm10Instance.Runtime.Expression.SetWeight(ExpressionKey.Blink, 1)`을 부른다.
  4. 얼굴을 정면에서 확대해 본다.
- 기대 결과: 무표정 때처럼 눈이 감긴다(Plan Step 1의 "감정 + 깜빡임 조합").
- 실제 결과: 양쪽 눈꺼풀 아래로 붉은 홍채와 흰자가 띠처럼 남는다. 0.9에서는 앞머리 사이 이마에 분홍색 조각도 보인다(키라는 `Fear`를 쓰지 않는다).
- 증거: `C:/Users/tw.kim/AppData/Local/Temp/claude/s/611218504648/scratchpad/qa/e_Model.png` (`sur80_1`, `fear_1`)
- 추정 원인(추측): `Face_Surprised`의 눈 크게 뜨기와 VRM `Blink`의 이동량이 더해진다.

## 이번 작업과 무관한 기존 문제
- **P-1 `Ono_Plea` 컬링**: 머리 렌더러 경계가 y 1.26~1.57인데 머리 뼈는 y 0.65다. 머리에서 0.7m 앞에 카메라를 두면 머리와 머리카락이 사라진다. 게임 카메라의 무릎 꿇은 대화 샷(Fear 확대 샷 포함)에서는 전부 보인다. 더 가까운 샷을 추가하면 다시 확인해야 한다.
- **P-2 `Actor_Ogata` · `Kira_BarDouble`은 깜빡이지 않는다**: 두 배우에 `VrmAutoBlink`가 없다. `HEAD`의 씬도 같다(`Explore_Tutorial`의 `VrmAutoBlink`는 `Kira_OfficeActor` 하나). 셰이프 자체는 정상으로 감긴다.
- 콘솔의 다른 항목(`[SequenceBindings] 슬롯 'EnemyDirector'… Transform이 아닙니다` + `SetActiveStep` 건너뜀, `Fire buff`의 `MissingComponentException`, 클립 정렬 · 연타 · 음악 길이 경고)은 `DialogFace`와 관계없어 보인다. 원인은 확인하지 않았다. `Main thread operation timed out`은 QA의 CLI 호출이 낸 것이다.

## 의견(근거 규칙 없음)
- **O-1**: 「……!」에서 입 셰이프는 0이지만 `Face_Surprised` 0.9에 입이 섞여 있어 입술이 살짝 벌어지고 윗니가 보인다. 놀란 얼굴로는 자연스럽다. "완전히 다문 입"이 요구라면 표나 셰이프를 고쳐야 한다.
- **O-2**: 게임 거리에서 `Grudge`(0.7)와 `Curse`(0.9)는 거의 구분되지 않는다.

## 원상 복구
- 코드 · 씬 · 에셋을 저장하지 않았다. 시작과 끝의 `git status` 목록이 같다.
- 언어는 `SelectedLocale`만 런타임에서 바꿨다. `Settings.Language`(ko)와 진행도 키는 시작 전과 같다(레지스트리 비교).
- 플레이를 멈추고 `BattleScene`을 열어 두었다.
