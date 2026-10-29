# QA_DeferredHealthBar

검증일: 2026-10-30 · 근거: `Plan_DeferredHealthBar.md` / `Research_DeferredHealthBar.md` / CLAUDE.md §11-12

## 환경
- 씬: `BattleScene`(perfectWindow 0.05 / goodWindow 0.10), 열려 있던 에디터 상태 그대로(미저장 변경 포함). **씬 저장·재로드 없음.**
- 채보: ① `debugChart` = `LinearHeleen … _Lv10`(89엔트리, BPM 150, `StageMode.Loop`) ② 연타 확인용 `Heleen … _Lv10`(엔트리 12 = `PatternMash(Stage1Enemy, 20Hit)`) — 플레이 중 `ChartPlayer.Stop()` → `GameSession.SelectedChart` 지정 → `Play()`로 재시작.
- 디버그: 오토플레이(`debugAutoPerfect`) 켜짐(씬 값). 실패 경로는 `PatternHandler.DebugForceInput(Miss)`를 노드 예정 시각 0.03초 전에 호출해 만들었다.
- 계측: 이벤트(`OnNodeJudged`·`OnPatternComplete`·`OnMashHit`·`OnExchangeCue`·`OnHealthChanged`·`OnEnemyBurst`·`OnEnemyKilled`·`OnOpponentChanged`) 구독 + 체력 바 내부 필드(`green`·`shownGreen`·`red`·`visible`·`target`·`hasPendingSet`)를 매 프레임 기록(`Time.time`·`ChartTime` 포함).
- 플레이 중 리컴파일 없음(`run_tests` 미실행). 에디터가 비포커스 상태라 루프가 안 돌아 플레이 중 `Application.runInBackground = true`를 런타임에만 걸었다(PlayerSettings는 그대로 False).
- 측정 후 플레이 종료. 캡처 중 실수로 생긴 `Assets/docs/` 폴더는 삭제했다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 표시 큐 | 완료 | `EnemyDirector.cs:529-555`(`healthDisplayQueue`·`lastHealthShowAt` 단조·`TickHealthDisplay` 연속 Hit 병합), `:2664` Update에서 `TickHealthSet` 뒤 호출 |
| 2 박 끝 시각 | 완료 | `EnemyDirector.cs:561-575`(`HitShowTime`: 합 원소 길이 = `ResolvedDuration/(Speed×BeatClip.PlaySpeed)`, `Min(…, impact)`, 원소 없음·마지막 노드 = 임팩트), `:2090` 판정 경로, `:2073` 연타 즉시 |
| 3 정리 경로 | 완료(부분) | `EnemyDirector.cs:2576-2579` 곡 정리에서 큐 비움 후 즉시 `Cleared`. 다른 리셋 경로(PrepareStage 등)에는 큐 초기화가 없다 — 곡 정리가 유일한 진입이라 실제 피해는 확인 못 함 |
| 3-1 초록 보간 | 완료 | `EnemyHealthBarView.cs:53-55`(`healthLerpDuration` 0.2), `:146-159`(Hit=SetGreen, 0이면 `drainAfterGreen`; Carry=보간 종료 후 걷힘), `:218-253` |
| 3-2 굵기 | 불일치(저장 대기) | 프리팹 `EnemyHealthBar.prefab:192` 5 · `Tutorial.unity:3776` 5 완료. **`BattleScene.unity:13453-13454` 디스크 값은 여전히 오버라이드 `10`** — 에디터 메모리에서만 5(미저장). 사용자가 씬 변경을 버리면 BattleScene은 굵기 10으로 돌아간다 |
| 4 문서 | 완료 | `CLAUDE.md:703` §11-12 체력 바 항목 갱신, `EnemyHealthBarView.cs:12-13` 헤더 주석 |
| 범위 밖 | 범위 밖(별건) | `git diff EnemyDirector.cs`에 `minTravelWindow`·`PlayerLatestDepartTime`·`LatestDepart`·`ResolveDepart`·`CurveRelToWorld`·`ResolveFinalStart` 변경이 섞여 있다. 주석상 `docs/ArrivalSnap` 작업분이며 이 Plan의 범위가 아니다 — 이번 QA에서는 검증하지 않았다 |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 합 원소가 있는 노드(`Pattern(4, 1)` 노드0, 1박=0.4s) | 오토플레이 Perfect | Hit 표시 = 판정 + 0.4s (D-4) | **Pass** — 판정 8.1266 → 표시 8.5353(+0.409, 다음 프레임), 판정 38.5310 → 38.9392(+0.408). `Pattern(8, 5, 2, 1)` 노드0 40.5315 → 40.9316(+0.400). `Pattern(0, 4, 8)`·`(2, 4, 6)`·`(3, 4, 5)` 노드0도 원소 길이 뒤에 표시 |
| TC-02 | 정상 | 합 원소가 비어 있는 노드(`Pattern(7, 4)` 노드0) | 오토플레이 | 임팩트에 표시 | **Pass** — 판정 35.3252, 표시 35.8261(임팩트 35.8184) |
| TC-03 | 경계 | `Pattern(7, 4, 1)`(노드0 원소 1.75박=0.70s, 노드1 원소 비어 있음) | 오토플레이(채보 엔트리 0·38 등) | Plan Step 5: 세 노드 피해가 임팩트에 한 번에 | **Fail** — 노드0이 판정 30.5245 → **31.2289**(임팩트 31.4144보다 0.186s 이르게) 따로 표시, 노드1·2는 임팩트 31.4154에 함께. → BUG-2 |
| TC-04 | 경계 | 같은 프레임에 때가 된 연속 Hit | `Pattern(8, 4, 0)`(노드0 원소 없음 → 임팩트, 노드1 0.2s) | 마지막(누적) 하나만 발행 (D-3) | **Pass** — 3노드 피해가 임팩트 37.0361에 `Hit 0/3` 한 번. 노드1은 자기 시각(판정+0.2)이 아니라 앞선 노드0 때문에 임팩트까지 밀린다(D-2 단조 규칙대로, 아래 의견 O-1) |
| TC-05 | 회귀 | 처치 엔트리 | 오토플레이 | 논리 체력은 판정 순간에 깎임, 완료 순간 `OwedHits == 0`, 처치 | **Pass** — 모든 JUDGE 로그에서 `owed`가 판정 즉시 감소, COMPLETE 시 owed=0·KILLED 동시. 관측 처치 69/69 정상 |
| TC-06 | 회귀 | 처치 엔트리 + 다음 상대 | 오토플레이 | `Set`이 미룬 `Hit`보다 먼저 안 나가고, 바가 갈라지기(Burst) 전에 넘어가지 않음 | **Pass** — 매번 `Hit 0/N` → 같은 프레임 `Set`(pend=True) → `BURST`에서 새 대상으로 전환. 예: 35.8261 Hit/Set, 35.9281 Burst에서 전환 |
| TC-07 | 실패 | 처치 엔트리 `Pattern(7, 4)`(ct≈32.0) | 노드0 강제 Miss(F3 상당) | 완료 시 owed=1 → `Carry`, 잔여 1엔트리 삽입, 미룬 피해가 먼저 보이고 빨강이 걷힘 | **Pass(조건부)** — COMPLETE owed=1, 다음 큐 패턴 취소(cancel=True), 잔여 `Pattern(7, 4)` retry=True 1개 삽입·처치. 표시: 임팩트 36.1970 한 프레임에 `Hit 1/2` → `Carry 1/2` 순서, 빨강 1.0 → 0.5를 0.159s에 걷음. 단 같은 프레임이라 초록 보간은 생략(즉시 0.5) — 구현 설명("Carry는 보간을 끝내고 걷힘")대로 |
| TC-08 | 회귀 | 잔여 패턴의 처치 | 위 TC-07 이어서 | 처치 판정 정상 | **Pass**(논리) — 잔여 엔트리 완료 owed=0, KILLED. 표시는 BUG-1과 같은 증상 |
| TC-09 | 정상 | 연타 `PatternMash(Stage1Enemy, 20Hit)` | 오토플레이 | 타격마다 즉시(보간만 적용) | **Pass** — 20타 전부 `HEALTH Hit`이 `MASH`와 같은 프레임. 예: 126.6862 Hit 19/20. 타격 간격(~0.16s) < 보간(0.2s)이라 초록이 연속으로 따라가며 튐 없음. 마지막 타(129.7169) 뒤 Burst(129.9793)까지 0.26s라 빨강 걷힘도 일부 보임 |
| TC-10 | 정상 | 일반 Hit | 오토플레이 | 초록이 0.2s 선형 보간, 그 아래 빨강 유지 | **Pass** — 예: 40.9316 g=0.75 목표, sg 1.000 → 0.750을 41.1329까지(0.201s), r=1.000 유지 |
| TC-11 | 경계 | 보간 중 다음 Hit | `Pattern(7, 4, 1)` 31.4154 / `Pattern(3, 4, 5)` 54.4266 | 지금 표시값에서 재시작(튐 없음) | **Pass** — 31.4154에서 sg=0.689(보간 중)에서 0을 향해 이어짐, 54.4266 sg=0.667 → 다음 목표로 연속 |
| TC-12 | 정상 | 체력 0 | 처치 타 | 초록이 다 줄어든 뒤 빨강이 걷힘(D-7) | **Fail(관측 불가)** — 순서 자체는 코드대로(sg 0 도달 후 r 감소, 33.2303 → 33.3804)지만 **69/69 처치에서 Burst가 먼저 와** 바가 감춰지거나 다음 상대로 넘어간다. → BUG-1 |
| TC-13 | 정상 | 곡 정리 | 플레이 중 `ChartPlayer.Stop()` | 큐 비우고 즉시 `Cleared`, 곡 뒤 표시 누수 없음 | **Pass** — 104.4472 `Cleared` → 바 vis=False, 이후 새 곡 `Set`까지 이전 곡 Hit 없음 |
| TC-14 | 정상 | 굵기 | 플레이 중 게임 뷰 캡처 + `GetWorldCorners` | 월드 높이 0.05m | **Pass(에디터 메모리 기준)** — sizeDelta (100, 5), 월드 1.0m × 0.05m, 캡처에서 얇은 초록 바 확인. 디스크 BattleScene은 10(Plan 대조 3-2) |
| TC-15 | 실패 | Linear 비이월 경로의 `Cleared` | — | — | **미실행** (Loop 채보만 재생) |
| TC-16 | 실패 | 방어 패턴 실패 피격 중 표시 | — | — | **미실행** (오토플레이 Perfect만, 방어 패턴은 체력 무관이라 낮은 우선순위) |

## 버그

### BUG-1: 처치 타의 피해가 임팩트에야 보여 바가 곧바로 사라지므로 빨강 걷힘(D-7)이 처치에서 한 번도 안 보인다
- 심각도: Major (Plan D-7 요구 미충족 · 변경 전보다 퇴행한 연출)
- 재현율: 69/69회(처치 69회 전부. 그중 68회는 초록 보간 0.2s도 끝나기 전에 Burst)
- 환경: BattleScene, `LinearHeleen … _Lv10`·`Heleen … _Lv10`, 오토플레이 Perfect
- 재현 스텝:
  1. BattleScene 플레이, 오토플레이 켬.
  2. 처치 엔트리(예: `Pattern(4, 1)`)의 마지막 노드를 Perfect로 입력한다.
  3. 체력 바를 본다(또는 `OnHealthChanged`·`OnEnemyBurst` 시각을 기록한다).
- 기대 결과: 마지막 타 피해가 보이고, 초록이 다 줄어든 뒤 빨강이 걷히는 모습이 보인다(Plan D-7, CLAUDE.md §11-12 "0이 되면 빨강을 즉시 빠르게 걷고").
- 실제 결과: `Hit 0/N`이 임팩트에 나오고 평균 **0.102s** 뒤 `OnEnemyBurst`에서 바가 감춰지거나(`vis=False`) 다음 상대로 바뀐다. 그 순간 초록은 보간 중(sg 0.34~0.51)이고 빨강은 1.0 그대로라 깎인 칸이 걷히는 모습은 화면에 안 나온다. 예: 33.0297 `Hit 0/2`(sg 0.899) → 33.1350 Burst(sg 0.425, vis=False) → 빨강은 33.2303~33.3804에 감춰진 채로 걷힘. 다음 상대가 있으면 35.8261 Hit → 35.9281 Burst에서 sg 0.490인 채 새 대상 가득으로 전환.
- 증거: 계측 로그(스크래치) `qa1.txt` 4285~4330행, `qa5.txt` 처치 69건 통계(Hit0 → Burst 평균 0.102s). 코드 `EnemyDirector.cs:561-575`(마지막 노드 = 임팩트), `EnemyHealthBarView.cs:176-184`(Burst에서 감춤·전환), `:236-240`(보간 끝난 뒤에 걷힘 시작).
- 추정 원인(확인됨): D-4 "마지막 노드 = 임팩트"와 D-7 "체력 0이면 초록 보간(0.2s) 뒤 걷힘(0.15s)"이 겹치는데, 갈라짐은 임팩트 + 히트스톱(≈0.1s)이라 둘에게 필요한 0.35s가 없다. 변경 전에는 판정 순간(임팩트 ≈0.1s 전)에 걷힘이 바로 시작돼 Burst 전에 끝났다.

### BUG-2: Pattern(7, 4, 1)의 노드 0 피해가 임팩트에 합쳐지지 않고 임팩트 0.19초 전에 따로 보인다
- 심각도: Minor (연출 어긋남 · Plan 안의 기대와 규칙 불일치)
- 재현율: 1/1회 관측(엔트리 ct≈26.8; 같은 템플릿이 채보에 4번 나오며 수치는 결정적이다)
- 환경: BattleScene, `LinearHeleen … _Lv10`, 오토플레이 Perfect
- 재현 스텝:
  1. BattleScene 플레이, 오토플레이 켬.
  2. `Pattern(7, 4, 1)` 엔트리(채보 엔트리 0, 38 등)를 기다린다.
  3. 노드 0 판정 시각과 `OnHealthChanged(Hit)` 시각, 임팩트를 기록한다.
- 기대 결과: 노드 0·1·2 피해가 임팩트에 한 번에 줄어든다(Plan Step 5, Research "결정타가 노드0 + 0.065초에 시작 — 이때 박 끝은 화면에 안 온다").
- 실제 결과: 노드0 판정 30.5245 → `Hit 2/3` 표시 **31.2289**(판정 + 0.704 = 1.75박), 임팩트 31.4144. 노드1·2는 31.4154에 `Hit 0/3`. 즉 바가 두 번에 나뉘어 줄고, 첫 감소는 화면에서 합 클립이 이미 끊긴 뒤의 시각이다.
- 증거: `qa4.txt` 2341~2411행. 원소 길이(에디터 계산): `[0: beats=1.75 len=0.700][1: unusable]`. 코드 `EnemyDirector.cs:574` `Mathf.Min(Time.time + length, impact)`.
- 추정 원인(확인됨): 상한이 임팩트(판정 + 0.89s)라 0.70s 원소에는 걸리지 않는다. Plan D-4 문구("임팩트를 넘지 않는다")대로의 구현이고, Step 5의 기대는 "결정타 시작"을 상한으로 가정한 것이다 — 결정타가 합을 끊는 순간을 상한으로 쓰려면 Plan 수정이 필요하다(Plan '범위 밖'에 데이터 문제로 분류된 것과 같은 뿌리).

## 의견 (근거 없는 기대 · 관찰)
- O-1: 합 원소가 빈 앞 노드가 있으면 FIFO 단조 규칙(D-2) 때문에 **뒤 노드의 피해까지 임팩트로 밀린다**(`Pattern(8, 4, 0)` 노드1 원소 0.2s, `Pattern(8, 5, 2, 1)` 노드1·2). 규칙대로의 동작이지만, 이 채보의 템플릿 다수(`(6, 7, 3, 4)`·`(4, 3, 1, 5, 7)`·`(6, 1, 8)`·`(6, 5, 0, 7, 2)` 전 노드, `(7, 4)` 등)에 플레이어 합 원소가 비어 있어 실전에서는 **대부분의 공격 패턴이 "임팩트에 한 번"**으로 보인다.
- O-2: Carry 프레임에서는 Hit과 Carry가 같은 프레임이라 초록 보간이 생략되고(즉시 대입) 빨강 걷힘만 보인다(TC-07). 구현 설명과 일치하나 D-7의 "깎인 칸이 순차적으로 드러난다"는 이 경로에서 안 보인다.
- O-3: Step 3의 "풀/리셋 경로에서 큐 초기화"는 곡 정리 한 곳뿐이다. 곡 정리 없이 `PrepareStage`가 다시 불리는 경로가 있으면 이전 곡 표시가 남을 수 있다(정적 분석, 재현 안 함).
