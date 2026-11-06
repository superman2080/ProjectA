# QA_KeySlashStartPlayback

검증일 2026-11-05 · Unity 6000.3.11f1 · 리컴파일 없음(플레이 중 스크립트 변경 0)

환경
- 유닛테스트: EditMode 전체 274/274 Pass.
- 플레이: `KeySlashTest` 씬으로 플레이 진입 → 런타임 `SceneManager.LoadScene("BattleScene")`(편집 중이던 `KeySlashTest`의 dirty 상태를 건드리지 않으려고 씬을 열지 않았다). 채보 `Dreamer (BEAUZ & Heleen Remix)_Lv10`(debugChart, Linear), BPM 채보값, 판정 창 0.05 / 0.10(BattleScene).
- 입력: `debugAutoPerfect`를 런타임에 끄고 `EditorApplication.update` 콜백에서 직접 구동했다 — 노드마다 `DebugForceInput(Perfect)`, 6노드마다 한 번 `DebugForceOffKey()`(변칙타), 일부 노드 0.03초 뒤 `HandleKey(7, ignoreGuards: true)`(헛손질, 키 8). 샘플링은 프레임마다(`Time.frameCount` 중복 제거).
- 원시 로그: `C:\Users\tw.kim\AppData\Local\Temp\claude\C--Unity-KatanaRush-BeatOverdrive\a76e40ae-54b3-40c6-96bf-78c39c8a088f\scratchpad\run1.txt`(정렬 측정, Time.time 153.9~229), `...\scratchpad\run2.txt`(헛손질 뒤 애니메이터 상태, Time.time 264~309).
- 메인이 이미 확인한 것(벤치 6개 변주 Start 시작·임팩트 1프레임, 4→1 취소, 오토플레이 40초)은 반복하지 않았다.

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1. `Resolve` preRoll 제거·비앵커 `from = trimStart` | 완료 | `Pattern/KeySlashPlayback.cs` `Resolve(a, info, now, minWindow)`, else 분기 `from = trimStart` |
| 1. `ResolveEnemy` `out delay`, delay>0이면 skip 0 | 완료 | `KeySlashPlayback.cs` `ResolveEnemy` — `delay = max(toImpact − lead, 0)`, skip은 trimStart로 클램프되어 delay>0이면 0 |
| 1. 앵커 경로 불변(D2) | 완료 | anchored 분기가 Research §현재 식(`from = impact − toImpact × speed`, 트림 앞이면 trimStart + 배속 하향)과 동일 |
| 2. `PlayKeyReaction(clip, speed, skip, delay)`·대기·`reactionUntil` | 완료 | `Enemy/EnemyView.cs:1048-1062` |
| 2. 재생 순간 가드 재확인 | 완료 | `StartKeyReaction` `:1082-1094`(Dying·적 결정타 시작) — `TickPendingKeyReaction :1073`이 이것을 부른다 |
| 2. `CancelPendingKeyReaction` | 완료(버그 있음, BUG-1) | `EnemyView.cs:1066-1071` |
| 2. Resolve·MarkDying·ResetState에서 지움 | 완료 + `AbortPendingAction`에서도 지움(Plan에 없는 추가, 무해) | `:1130`, `:1248`, `:1904`, `:1235` |
| 3. `EnemyDirector.PlayKeyReaction` delay 전달(교전 전원) | 완료 | `Enemy/EnemyDirector.cs:2348-2367` |
| 3. `HandleKeySlash` 첫머리 취소(헛손질 포함) | 완료 | `EnemyDirector.cs:2324-2328` — `Lands` 검사 전에 부른다 |
| 3. `CharacterActionPlayer` preRoll 제거 | 완료 | `Character/CharacterActionPlayer.cs:1617` |
| 3. `KeySlashTestBench` 같은 계산 + 취소 | 완료 | `Character/KeySlashTestBench.cs:42-54` |
| 3. `KeySlashToolWindow` 배속 미리보기 `pStart` | 완료 | `Pattern/Editor/KeySlashToolWindow.cs:410` `seconds = pEnd − pStart` |
| 4. `KeySlashSet.preRoll` 제거 | 완료 | 코드에서 `preRoll` 참조 0건(`mashPreRoll` 제외). 에셋 `KeySlashSet.asset:15`에 `preRoll: 0.05`가 남아 있음 — D6대로 다음 저장 때 버려진다(문제 아님) |
| 5. CLAUDE.md §1-1·§6, Guide | 완료 | `CLAUDE.md:162`, `docs/!Guides/Guide_KeySlashSet.md:42` |
| 6. 검증 | 메인 완료, 본 QA로 보강 | — |
| 범위 밖 변경 | 없음 확인 | 연타·체력 바·트레일 이벤트 위치 무변경 |

## 테스트 케이스

씬은 전부 BattleScene(0.05/0.10)이고, TC-07·TC-08만 KeySlashTest.

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | BattleScene, 정타 | 비마지막 노드 적중, 적 클립 있는 변주 | 적 Impact 프레임과 플레이어 `ImpactAt` 차 ≤ 1프레임(D3) | Pass — 13건 +6~+15ms(그 프레임 dt 11~15ms). 양수는 샘플링 쪽 양자화(교차 직후 프레임에 잰다). 별도 2건(n1 −312ms, n34 −195ms)은 같은 클립이 앞서 재생 중이라 측정기가 옛 재생을 잡은 것 — 판정 불가로 분류 |
| TC-02 | 경계 | 다음 노트가 가까워 배속 상승 | 실측: x1.32~x2.55(next 384~409ms). 계산: 6변주 × next 400/250/150/50/16ms, BPM 150 | 적 임팩트 = 플레이어 임팩트, delay ≥ 0, 트림 끝 = 창 끝 | Pass — 30조합 모두 차 0.00ms, end = next. 최고 x62.5(next 16ms)에서도 delay 3.6ms > 0 |
| TC-03 | 경계 | 현 에셋 | delay = 0(skip > 0) 경로 | 적 Start→Impact가 칼보다 길면 앞을 건너뛴다 | 미실행 — 현재 적 클립 6개 모두 Start→Impact가 짧아(0.05~0.15초) 이 경로가 한 번도 안 나온다. 식은 정적 확인만 |
| TC-04 | 회귀(D2) | 마지막 노드 적중 | 마지막 노드 Perfect, 처치 엔트리 | 플레이어 임팩트 = `Deadline + ImpactOffset`, 절단은 그 시각(+히트스톱) | Pass — LAST 8건 모두 `impact+ == anchor+`(81~98ms). BURST는 임팩트 + 0.1초(히트스톱이 절단을 미는 §7-3 그대로), 사망 클립 = 변주 적 클립(GetHit_Right/Block_Break) |
| TC-05 | 실패(D5) | 비마지막 적중 직후 | 적중 0.03초 뒤 헛손질(키 8) | 시작 전 적 반응 취소 | Pass — run1 whiff 6건 모두 적 반응 안 나옴 |
| TC-06 | 실패 | 헛손질 취소 뒤 | TC-05 뒤 적 애니메이터 상태 | 앞서 재생 중이던 클립이 끝나면 Idle/가드로 복귀 | **Fail — BUG-1** |
| TC-07 | 실패 | KeySlashTest, 적 직접 호출 | A 즉시 재생 → 0.15초 뒤 B 대기(0.3초) → 0.25초에 Cancel | A가 끝나면 Idle | **Fail — BUG-1**(2.5초 동안 GetHit_Right 마지막 프레임 유지). 대조군(Cancel 없음)은 1.21초에 Idle |
| TC-08 | 정상 | KeySlashTest | 대조군 — Cancel 없이 A → B 대기 | B가 0.3초 뒤 시작, 끝나면 Idle | Pass(0.462초 시작, 1.32초 Idle) |
| TC-09 | 실패(변칙타) | 비마지막 노드 F4 | `DebugForceOffKey` | 다른 키 변주의 베기·적 반응, 임팩트 정렬 | Pass — k7 OffKey(n34) 반응 시작됨(정렬은 측정 아티팩트로 판정 불가), 변칙 마지막 노드 k3 OffKey도 앵커 정렬 유지 |
| TC-10 | 경계(다수 교전) | `Pattern(0, 4, 8)` eng=2 | node1 k5 정타 | 두 적 모두 같은 delay로 반응 | 부분 — 두 적 모두 동일 처리 확인. 단 이 패턴은 상호 공격(`enemyAttack` 배선, impact 0.447)이라 적 공격이 202.26에 시작해 대기 반응(202.30 예정)을 가드가 버렸다. 수정 전에도 즉시 재생된 반응을 37ms 뒤 공격 클립이 끊었으므로 결과는 같다(회귀 아님). 공격 없는 다수 교전 적중은 이번 채보 구간에서 못 만났다 → 미실행 |
| TC-11 | 실패(결말 덮기) | 대기 중 완료 | 대기 반응 시작 전 패턴 완료 | `Resolve`가 대기를 지워 결말 클립이 이긴다 | Pass(정적) — `Resolve :1130`. 실측 경로: 대기 시작 시각 < 플레이어 임팩트 < 다음 노트라 정상 입력으로는 시작 전 완료가 안 생기고, 이른 Good 입력이면 D5 취소가 먼저 지운다. 실측 run1에서 결말 클립이 키 반응에 덮인 사례 0 |
| TC-12 | 실패(사망) | 대기 중 처치 | `MarkDying` | 대기 지움 | Pass(정적) — `:1248`. 실측에서 사망 중 GetHit 재시작 0건 |
| TC-13 | 회귀 | BattleScene 2회 약 115초 | 위 구동 전체 | 게임 코드 에러 0 | Pass — 콘솔 에러는 `UnityEditor.Graphs.Edge.WakeUp` NRE 1건(애니메이터 창, 플레이 진입 시점, 게임 코드 아님) |
| TC-14 | 회귀 | EditMode | 전체 유닛테스트 | 전부 통과 | Pass 274/274 |

## 버그

### BUG-1: 헛손질로 대기 적 반응을 취소하면 앞서 재생 중이던 적 클립이 끝난 뒤 Idle로 돌아가지 않고 마지막 프레임에 굳는다
- 심각도: Minor(연출 어긋남 — 판정·체력 영향 없음)
- 재현율: KeySlashTest 직접 호출 1/1, BattleScene 헛손질 26회 중 대기 반응이 있던 2회 2/2(대기 반응이 있을 때 항상)
- 환경: BattleScene, `Dreamer_Lv10`, 디버그 입력 on, 오토플레이 off(직접 구동). 리컴파일 없음.
- 재현 스텝(BattleScene):
  1. 노드 i에서 적 클립이 있는 변주로 정타(예: `Pattern(2, 4, 6)` node0 키 3 → 적 GetHit_Right 재생).
  2. 그 클립이 아직 도는 동안 노드 i+1을 적 클립이 있는 변주로 정타(node1 키 5 → 대기 반응 생성, `reactionUntil`이 max로 늘어남).
  3. 대기 반응이 시작하기 전(0.03초 뒤) 창 밖에서 아무 키나 누른다(헛손질).
  4. 적 레이어 0 상태를 본다.
- 재현 스텝(KeySlashTest, 더 단순): 플레이 중 적 `EnemyView`에 `PlayKeyReaction(키4#0 적 클립, 1, 0, 0)` → 0.15초 뒤 `PlayKeyReaction(키3#0 적 클립, 1, 0, 0.3)` → 0.25초에 `CancelPendingKeyReaction()`.
- 기대 결과: 1단계 클립이 끝나는 순간 로코모션(Idle/가드)으로 넘어간다 — 대기 반응만 지우고 이미 재생 중인 동작의 복귀는 그대로여야 한다(근거: Plan D5는 "시작 전인 적 반응을 지운다"까지만 정한다. `EnemyView.TickMove`가 `reactionUntil`이 지나는 순간 `ApplyLocomotion`으로 이어받는 기존 규율).
- 실제 결과: 클립이 끝나도 Attack 상태(normalizedTime 1을 넘어 계속 증가)에 머문다.
  - KeySlashTest: 0.25초 취소 후 2.5초까지 GetHit_Right 유지(n 3.46). 대조군(취소 없음)은 1.21초에 Idle로 전환.
  - BattleScene run2: t283.696 헛손질 → GetHit_Right가 n1.42~2.35로 0.37초 굳은 채 다음 노드(t284.063)까지. t293.298 헛손질 → Block_GetHit_Left가 t293.556~294.061, 0.5초 굳음.
- 증거: `run2.txt` 84~100행, 155~175행(`HOLD ... RU=0.000`), KeySlashTest 로그는 본 세션 eval 출력(위 수치).
- 추정 원인(확인함): `CancelPendingKeyReaction`이 `reactionUntil = 0f`로 지운다(`EnemyView.cs:1070`). 대기를 걸 때 `reactionUntil = Max(기존, 대기 끝)`으로 **앞선 재생의 잠금을 합쳐** 두었기 때문에, 0으로 지우면 앞선 클립의 잠금도 사라진다. `TickMove`의 복귀 조건이 `reactionUntil > 0f && Time.time >= reactionUntil`이라 0이면 `ApplyLocomotion`이 영영 불리지 않는다. 다음 노드의 이벤트(키 반응·`Resolve`)가 올 때까지 굳는다. 테스트 벤치는 매 입력이 정타라 바로 새 대기가 잠금을 다시 걸어 증상이 안 난다.

## 관찰(버그 아님 · 의견)
- 의견: `MarkDying`·`AbortPendingAction`은 대기를 지우되 대기가 늘린 `reactionUntil`은 남긴다. `AbortPendingAction`(취소 완료) 뒤에는 그만큼(최대 클립 길이/배속) 로코모션 복귀가 늦다. 화면상 문제는 관찰하지 못했다.
- `run2.txt` 24~48행·236~256행에서 `Pattern(8, 5, 2, 1)` 구간에 GetHit_Left가 `reactionUntil` 0인 채 0.5초 굳는 장면이 있으나, 그때는 대기 반응도 취소도 없었다(키 9·6은 적 클립 없음). 이번 변경과 무관한 기존 경로로 보이며 원인은 확인하지 않았다.
- 대기 반응 시작은 `EnemyView.Update`가 `Time.time >= 시작 시각`을 본 첫 프레임이라 최대 1프레임 늦다(측정값 +6~+15ms와 일치). Plan 허용치(1프레임) 안이다.


## 수정 후 재검증 (메인)

- BUG-1: `EnemyView`가 대기를 걸기 전 `reactionUntil`을 `reactionUntilBeforePending`에 보관하고, `CancelPendingKeyReaction`이 0 대신 그 값으로 되돌린다. 새 반응이 대기를 덮을 때도 같은 취소 경로를 탄다.
- 단독 재현(KeySlashTest: A 즉시 → 0.15초 B 대기 0.3 → 0.25초 취소): A가 0.79초에 빠지고 Idle 복귀, B 미재생. **Pass**.
