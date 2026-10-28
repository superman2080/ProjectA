# QA_EnemyHealth

검증일: 2026-10-28 · 대상: `docs/EnemyHealth/Plan_EnemyHealth.md` · 함께 보는 리포트: `docs/DuelStandoff/QA_DuelStandoff.md`(실행 환경·계측 방법 공통)

환경: `BattleScene`(판정 0.05/0.10), 채보 `LinearHeleen … Dreamer_Lv10`(debugChart, 150 BPM, Loop), 리컴파일 없음.
입력은 오토플레이를 끄고 `EditorApplication.update`에 건 계측 드라이버가 `PatternHandler.DebugForceInput`을 각 노드의 `ExpectedTime`에 호출해 만들었다(기본 Perfect, 지정 노드만 F3 경로와 같은 강제 Miss). `BattleSceneBootstrap`은 계측 설치를 위해 플레이 동안 비활성으로 두고 `ChartPlayer.Play()`를 직접 불렀으며, 끝난 뒤 다시 켰다(씬 저장 안 함).

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 ResidualSplit + 테스트 | 완료 | `Enemy/Core/ResidualSplit.cs`, `Enemy/Tests/ResidualSplitTests.cs` — EditMode 265/265 통과 |
| 2 체력(owed·SpendHealth·처치식) | 완료(버그 있음, BUG-1) | `EnemyDirector.cs:459-487, 1965-1984, 2112-2123, 2171-2181` |
| 3 삽입(InsertResidual·정렬 키·재시도 삭제) | 완료 | `ChartPlayer.cs:415-530`, `RequestRetry`/`chainAttempts`/`OnPatternRetried` grep 0건 |
| 3-b 사슬 체력 찍기 | 완료 | `ChartPlayer.cs:281-315`(BuildCursors), `EnemyDirector.cs:1703-1708` |
| 4 실루엣 게이트 | 완료 | `FinaleSilhouetteDirector.cs:205-207` |
| 4-b 체력 바 | 불일치(경미) | `EnemyHealthBarView.cs` — Plan은 `Image.Type.Filled`의 `fillAmount`, 구현은 `RectTransform.anchorMax.x`로 채움(`SetFill`). 결과 그림은 같다. 프리팹·두 씬 배선 확인(`enemyDirector`/`finale` 오버라이드 있음) |
| 5 굽기 툴 | 완료(정적) | `PatternChartWindow.cs:1007-1070`(공격/방어·체력 배지), `PatternChartWindow.Loop.cs:726-767`(검사 문구 "잔여 삽입의 큐 회수") |
| 6 문서 | 완료(정적) | CLAUDE.md 변경 있음(내용 대조는 생략) |

## 테스트 케이스

| ID | 분류 | 전제 | 절차 | 기대 | 결과 |
|---|---|---|---|---|---|
| EH-01 | 정상 | Loop, 오토 입력 전부 Perfect | 0~32초 진행 | 사슬 첫머리마다 `Set N/N`, 타마다 `Hit`, 처치 엔트리에서 0 | Pass(값 자체는 맞음 — 단 BUG-1의 덮어쓰기 Set이 같은 프레임에 섞임) |
| EH-02 | 실패 | 2노드 단독 처치 엔트리(엔트리 16 `Pattern(7, 4)`), 다음 엔트리(3노드)가 이미 큐에 있음 | 노드 0 강제 Miss | 잔여 1 → 2노드 1개 삽입 → 1타로 처치 | **Fail** — BUG-1 |
| EH-03 | 실패 | 사슬 `Pattern(4,1)`(비처치)+Block+`Pattern(4,1)`(처치), 체력 4 | 처치 엔트리 노드 0 Miss | 잔여 1 → 2노드 삽입, 1타로 처치 | Pass(우연) — 다음 사슬 체력이 2라 덮어쓴 값과 삽입 노드 수가 같아 처치됨. 체력 바는 `Set 2/2`로 다시 가득 차는 오표시(BUG-1) |
| EH-04 | 경계 | 3노드 단독 처치 1 Miss | — | 2노드 삽입 1타 처치 | 미실행(EH-02와 같은 경로에서 BUG-1이 먼저 터짐) |
| EH-05 | 실패 | 삽입본도 놓침 | — | 다시 삽입, 막히지 않음 | 부분 — EH-02에서 삽입이 연달아 일어나는 경로는 관찰(BUG-1 원인), 삽입본 Miss 자체는 미실행 |
| EH-06 | 실패 | 방어 엔트리 실패 | Block 노드 Miss | 체력 불변·피격·진행 | Pass(QA_DuelStandoff Run B Target#29: 피격 발생, 진행). 체력 불변은 SpendHealth 코드로 정적 확인 |
| EH-07 | 회귀 | 삽입 뒤 다음 엔트리 간격 · 큐 회수 | EH-02 | 큐에 있던 엔트리가 `cancelled=True`로 회수되고 뒤에 다시 나옴 | Pass — 회수 1건, 재투입 `retry=False`로 나옴, ChartTime이 삽입마다 −3.20초 |
| EH-08 | 회귀 | 점수(삽입본 제외) | — | 총점·분모 제외, 화면 콤보 상승 | 미실행(삽입본이 `IsRetry=true`로 디스패치되는 것만 확인 — 로그 `retry=True`) |
| EH-09 | 실패 | 마지막 엔트리 성공 + 체력 남음 | — | 실루엣 안 나옴, 잔여 처치 때 나옴 | 미실행(곡 끝까지 돌리지 못함). 게이트 코드만 정적 확인 |
| EH-10 | 경계 | Linear | `StageModeOverride = Linear`, 처치 엔트리 Miss 다수 | 삽입 없음 | Pass(Run B: `잔여` 로그 0건). 종료 시 `DissolveAll`은 미실행 |
| EH-11 | 회귀 | 튜토리얼 드릴 | — | 예전처럼 | 미실행 |
| EH-12 | 정상 | 체력 바 표시 | 교전 중 화면 캡처 | 적 머리 위 초록 바 | Pass(캡처로 확인: 적 머리 위 초록 바, `alpha=1`, WorldSpace) |
| EH-13 | 정상 | 바 감소·빨강 걷힘·잔여 Lerp·실루엣 중 감춤·카메라 회전 | — | Plan D-4 표 | 미실행(이벤트 순서만 로그로 확인 — Hit/Carry/Set) |

## 버그

### BUG-1: 처치 엔트리 직후 이미 큐에 있던 다음 사슬이 같은 프레임에 바인드되며 이월 체력을 덮어쓴다 — **수정 확인(재검증 Pass, 아래 '재검증' 절)**
- 심각도: Major(규칙 위반 — 잔여 계산·처치 판정·체력 바가 다음 사슬 값으로 돈다)
- 재현율: 2/2(엔트리 4, 엔트리 16), 다음 엔트리가 이미 큐에 있으면 결정적
- 환경: `BattleScene`, Dreamer_Lv10(debugChart), Loop, 계측 드라이버(오토 Perfect + 지정 노드 강제 Miss)
- 재현 스텝:
  1. `BattleScene` 플레이, 오토플레이 끄고 디버그 입력 켬.
  2. 16번째 판정 대상(`Pattern(7, 4)`, 처치 엔트리, 채보 시각 24.8~25.2초)의 노드 0을 F3(강제 Miss), 노드 1은 Perfect.
  3. 다음 엔트리 `Pattern(6, 1, 8)`(스폰 24.3초)은 이 시점에 이미 큐에 있다.
- 기대 결과: 잔여 1 → 2노드 패턴 하나 삽입, 체력 바는 1/2에서 이어지고 1타 맞히면 처치(Plan D-1 "삽입본은 체력을 새로 잡지 않는다", D-2, QA 첫 항목).
- 실제 결과(로그, t=Time.time):
  ```
  t=43.275 Health Hit 1/2
  [ChartPlayer] 잔여 체력 1 → Pattern(7, 4)(2) 삽입 (시계 +3.20s)
  t=43.275 Health Carry 1/2
  t=43.275 Health Set 3/3          ← 큐에 있던 다음 사슬 첫머리가 바인드되며 owed=3
  t=43.275 Complete ... cancelled=True   (다음 프레임 회수)
  Target#17 Pattern(7, 4) retry=True → Hit 2/3, Hit 1/3 → 처치 안 됨 → Carry 1/3
  [ChartPlayer] 잔여 체력 1 → Pattern(7, 4)(2) 삽입   ← 두 번째 삽입
  Target#18 Pattern(7, 4) retry=True → Hit 0/3 → 처치
  ```
  잔여 하나를 갚는 데 삽입 패턴이 2개 들어갔고, 체력 바는 삽입 구간 동안 3/3(다음 적의 체력)으로 표시됐다. 다음 사슬 체력이 클수록 삽입 횟수가 늘어난다.
- 증거: 콘솔 로그(위). 같은 덮어쓰기는 **성공한 처치 엔트리마다** 일어난다 — 예: `Health Hit 0/3` 직후 같은 프레임 `Health Set 3/3`, 그 패턴의 `Complete`를 받는 구독자가 `owed=3`을 읽음.
- 추정 원인(코드 확인): `EnemyDirector.ResolveReservation` 끝의 `BindNextReservation()`(`EnemyDirector.cs`, ResolveReservation 말미) → `BindReservation`이 `r.cue.chainHealth > 0`이면 무조건 `owed = healthMax = chainHealth`(`EnemyDirector.cs:1703-1708`). 이전 사슬이 이월 중인지(`Carry`) 보지 않는다. 그리고 `ChartPlayer.HandlePatternComplete`의 주석("체력은 완료 이전에 확정돼 구독 순서와 무관")은 이 재바인드 때문에 성립하지 않는다 — 이번 세션은 구독 순서가 `ChartPlayer → EnemyDirector`라 첫 판단은 맞았지만, 반대 순서면 **성공한 처치 엔트리 뒤에도 다음 사슬 체력만큼 잔여가 삽입된다.** `FinaleSilhouetteDirector`는 `EnemyDirector` 뒤에 불려 덮어쓴 값을 읽는다(마지막 엔트리는 다음이 없어 지금은 안전).
- 참고(미확정): 계측 전 bootstrap이 시작한 오토플레이(미스 없음) 구간에서도 `[ChartPlayer] 잔여 체력 2 → Pattern(7, 4)(2) 삽입`이 한 번 찍혔다. 그 구간은 계측이 없어 어느 엔트리였는지 특정하지 못했다.

### BUG-2(Plan 범위 밖, 기존 코드): 다음 패턴이 임팩트 전에 판정 대상이 되면 예약된 피격이 사라진다
- `QA_DuelStandoff.md` BUG-3 참조(방어 패턴 실패의 피격·체력 감소에도 같은 영향).

## 재검증 (2026-10-28, 수정 반영 후)

수정 내용(구현 측 보고): 사슬 첫머리 체력 설정을 한 프레임 미룸(`EnemyDirector.TickHealthSet`, `pendingHealthSet`), 이월 중(`carrying`)이면 적용하지 않음, `CancelReservation`이 미룬 설정을 버림. 코드 확인: `EnemyDirector.cs:470-510, 1728-1730, 1946, 2078, 2142-2148`.

같은 하네스(Run C): `BattleScene`, Dreamer_Lv10, Loop, 오토 Perfect + 16번째 판정 대상 노드 0 강제 Miss, 리컴파일 없음. 체력 바 상태(`visible`·`target`·`green`·`red`)도 매 프레임 로그.

| ID | 결과 | 근거(로그, t = Time.time) |
|---|---|---|
| EH-02 재 | **Pass** | `t=28.564 Health Hit 1/2` → `잔여 체력 1 → Pattern(7, 4)(2) 삽입` → `Health Carry 1/2` → 회수(`cancelled=True`). 삽입 구간 동안 `Set` 없음. 삽입본 `Target#17`의 첫 타에 `Health Hit 0/2`, 완료 `owed=0`으로 처치. 이후 회수됐던 엔트리가 다시 나오며 `t=31.636 Health Set 3/3`(새 상대). |
| EH-02 바 | **Pass** | 이월 뒤 바가 같은 적(instance -411126)에 남음: `g=0.50 r=0.86`(빨강이 초록 쪽으로 걷히는 중) → 처치 타에 `g=0.00`, 절단 뒤 `vis=False`. 이월 중 다른 적으로 넘어가거나 가득 차지 않음. |
| EH-01 재(성공한 처치에서 삽입 없음) | **Pass** | 런 전체 `잔여` 로그 1건(EH-02의 것뿐). 미스 없는 처치 엔트리들은 `Complete owed=0`을 받고 다음 프레임에 `Set`이 온다(예: `t=32.957 Complete owed=0` → `t=32.985 Set 3/3`). |
| EH-13 일부 | Pass | 한 타마다 초록만 즉시 줄고 빨강 유지(`g=0.67 r=1.00`, `g=0.33 r=1.00`), 0이 되면 빨강이 걷힌 뒤 감춤(`r=0.87` → `vis=False r=0.00`, 약 0.18초). 실루엣 중 감춤·카메라 회전은 여전히 미실행. |

참고: 삽입본의 노드 1은 입력되지 않은 채 만료됐다(`Complete allCorrect=False`). 그 0.45초 동안 에디터가 포커스를 잃어 프레임이 멈춘 하네스 영향으로 보며(그 사이 드라이버가 한 번도 돌지 않음), 처치 판정은 이미 노드 0에서 끝나 결과에 영향이 없다.

BUG-2(기존 피격 소실)는 `QA_DuelStandoff.md` BUG-3 재검증에서 Pass.
