# QA_KeySlashCombat

- 대상: `docs/KeySlashCombat/Plan_KeySlashCombat.md`(끝의 "구현 메모" 포함)
- 일자: 2026-11-04
- 환경: Unity 6000.3.11f1 에디터, **`BattleScene`(perfectWindow 0.05 / goodWindow 0.10, handoverIgnoreDuration 0.08)**, 채보 `debugChart` = `Dreamer_Lv10`(Linear 저작, 89엔트리, BPM 150), `StageMode.Loop`, `GameSession` 오버라이드 없음.
- 씬 상태: 사용자 작업 + 구현의 씬 수정이 **저장되지 않은 채** 열려 있었다. 플레이 진입/종료만 했고 **씬은 저장하지 않았다**(종료 후 `isDirty = true` 확인). 직렬화 값은 바꾸지 않았다(디버그 토글은 플레이 중 리플렉션으로만 켬 — 플레이 종료로 원복). 플레이 중 리컴파일 없음.
- 입력 생성: 오토플레이(`debugAutoPerfect`) + **스크립트 드라이버**(eval로 `PatternHandler`에 코루틴을 붙여 `AddPattern(key)`를 실제 시각에 호출 — 가드·창 판정을 그대로 탄다). 이벤트는 eval 람다로 구독해 `Time.time`·`ChartTime`과 함께 로그로 남겼다. 원시 로그: `C:\Users\tw.kim\AppData\Local\Temp\claude\C--Unity-KatanaRush-BeatOverdrive\c0804f91-3556-41ad-910f-2884c6adbef5\scratchpad\run1.txt`
- 유닛테스트: EditMode 전체 **270/270 Pass**(신규 `ScoreMathTests.OffKeyNotesEarnOnlyOffKeyWeight` 포함).

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 `KeySlashSet` | 완료 | `Pattern/KeySlashSet.cs` 전체(`Resolve` :46, `OnValidate` 길이 9·빈 칸 경고 :56). 에셋 `04. Datas/KeySlash/KeySlashSet.asset` — 키1 `Swipe_9To1`(Impact 0.657), 키5 `Stab_5`(Impact 0 → 트림 시작 폴백). 나머지 7칸 비어 있음(Plan대로 자산 작업). 두 변주 모두 `bladePlane` 미기입 |
| 2 판정 3분기 · `OnKeySlash` | 완료 | `UI/PatternHandler.cs:549-605`(정타/변칙/헛손질), `:607-614` `RaiseKeySlash`, `Pattern/NodeJudgedInfo.cs` `KeyMatched`, `Pattern/KeySlashInfo.cs` |
| 2-1 획 입력 제거 | 완료 | `Point.cs`·`PatternLineRenderer.cs` 삭제(git D), 씬 `PatternHandler` 자식은 `FocusRingParent` 하나(플레이 확인). `OnNodeConnected`는 키마다(`PatternHandler.cs:613`). 잔재: `SequenceSystem/Steps/WaitInputStep.cs:11` 주석이 아직 `ForceDown`을 말한다(Trivial) |
| 2-2 같은 키 허용 · 채터링 가드 | 완료 | `Pattern.cs:538` 중복 에러 삭제, `PatternHandler.cs:524` 키별 가드, `ChartGen/Editor/PatternChartWindow.Loop.cs` `WarnSameKeyRingOverlap` |
| 2-3 링 기준점 = 적 | 완료(시그니처 불일치) | `PatternHandler.cs:676-738`, `LateUpdate :329`, `EnemyDirector.RingAnchorAt`·`PredictRingTarget`·`NearestEngaged`. Plan은 `Func<ActivePattern, Vector3?>`, 구현은 `Func<int, Vector3?>`(큐 순번) — 뜻은 같다 |
| 2-4 노브 제거 · 고정 고리 | 완료(플래시 생략 — 구현 메모) | `FocusRing.prefab` `TargetRing` 자식, `FocusRingView.cs:55-61` |
| 2-5 전투 UI 정리 | 완료(씬 미저장) | 구현 메모: `ComboGroup` 스케일 0.6. 플레이 화면에서 콤보가 우상단에 작게 표시됨 |
| 2-6 플레이테스트 항목 | 부분 | 본 문서 TC-R 계열이 일부를 다룬다. 쉐이크·회전 중 가독성, 예측 교체 순간 체감은 미확인 |
| 2-7 링 키 번호 설정 | 부분(구현 메모) | `GameProgress.ShowRingKeyLabel`·`OnSettingsChanged`, `FocusRingView` 반영. **`PauseDirector.ringKeyLabelToggle` UI 오브젝트 없음**(필드만) |
| 3 키 베기 재생 | 완료 | `Character/CharacterActionPlayer.cs:1595-1619`, `OnExchangeCue` 구독 해제(:474) |
| 4 결정타 = 특별 처치 | 완료(+연타 제외 — 구현 메모) | `ChartPlayer.BuildCursors` finisher, `CharacterActionPlayer.cs:1066-1072`, 취소 :1468-1474, `EnemyDirector` `chainAllMatched`/`finisherSolo` |
| 4-1 정예 적 | 완료(코드만, 배지 생략) | `EnemyDirector` `eliteDefinition`·`SpawnElite`·`TakeNearestTarget` 필터, `ChartPlayer.CountKills(elite)`. **`eliteDefinition` 에셋 없음 → 코드 리뷰만** |
| 5 HP 단위 | 완료 | `EnemyDirector.SpendHealth(template, amount, …)`, `ChartPlayer.cs` `chainHealth = health × damage`, 잔여 `CeilToInt(owed / MatchDamage)` |
| 6 절단 각도 = 마지막 키 | 완료(데이터 없음) | `EnemyDirector.ResolveDeathSet` 키 평면 우선. 에셋 평면이 비어 있어 런타임은 늘 `Pattern.BladePlane` 폴백 — 키 평면 경로는 미실행 |
| 7 채점 | 완료 | `ScoreDirector` `OnNodeJudged`/`OnMashHit`/`OnKeySlash` 구독, `offKeyCount`, `IsPerfect`에 `offKeyCount == 0`, `ScoreMath.NoteAchievement` |
| 8 디버그 변칙(F4) | 완료 | `PatternHandler.cs:77`(F4), `DebugForceOffKey :136`, 인스펙터 버튼 `PatternHandlerEditor.cs` |
| 9 문서 | 완료(존재 확인) | `CLAUDE.md` 수정됨, `docs/!Guides/Guide_KeySlashSet.md` 존재. 내용 정합성은 세부 대조하지 않음 |
| 구현 메모 `SkipMissedNodes` | 범위 밖(합의됨) | `PatternHandler.cs:359-371` |
| 기타 변경 | 범위 밖 | `09. Fonts/.../mplus-2c-bold SDF Dynamic.asset` 변경(동적 아틀라스 갱신으로 보임 — 기능과 무관). `Tutorial.unity`는 삭제된 `Point` 스크립트를 든 채 남음(구현 메모에 기록됨) |

## 테스트 케이스

씬은 전부 `BattleScene`(0.05/0.10). 엔트리 번호는 `Dreamer_Lv10`의 `entries` 인덱스. 결과의 시각은 `Time.time`(t)·`ChartTime`(ct).

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-U1 | 정상 | 에디터 정지 | EditMode 테스트 전체 실행 | 전부 통과, 신규 변칙 가중 테스트 포함 | **Pass** (270/270) |
| TC-J1 | 정상 | 오토플레이 | 엔트리 0 `Pattern(7,4,1)`(키 8·5·2) 진행 | 키마다 `Matched`, HP 6→4→2→0, 마지막 노드에서 처치, 콤보 +3 (Plan Step 5 "전부 정타면 정확히 0") | **Pass** — t=6.553/6.963/7.355, owed 6→4→2→0, `ENEMY KILLED` t=7.355, combo 0→3 |
| TC-J2 | 정상 | 오토플레이 | 곡 전체(89엔트리) 오토플레이 | 시나리오 외 엔트리 전부 `ok=True`·HP 0 처치, 예기치 않은 `FIRSTMISS` 없음 | **Pass** — 시나리오 4건 외 FIRSTMISS 0, 처치 41회(다수 교전 2회분 포함), 곡 종료 후 정상 귀환 |
| TC-J3 | 실패 | 드라이버 | 엔트리 1 `Pattern(4,1)`(키 5·2): 노드0 정타, 노드1에 **키 3**(변칙)을 정시 입력 | `OffKey`, `FIRSTMISS`, HP 4→2→1(변칙 1), 콤보 끊김, 잔여 `ceil(1/2)=1` → `ResidualSplit`이 2노트로 올림(D3, §11-12) | **Pass** — t=8.557 `KEY 3 kind=OffKey`, `FIRSTMISS`, DONE owed=1 combo=0, `잔여 노트 1개 → Pattern(4, 1)(2) 삽입`, 잔여 패턴 정타 2타로 처치(t=10.557) |
| TC-J4 | 경계 | 드라이버 | 엔트리 2 노드0: 예정 시각 −0.29초에 같은 키(9)를 **같은 프레임에 두 번** | 첫 입력 = 헛손질(대미지 0, 판정 대상 있으므로 콤보 끊김), 둘째 = 채터링 가드로 무시(이벤트 없음) | **Pass** — t=13.073 `KEY 9 kind=Whiff` 1건만, combo 2→0, owed 8 유지 |
| TC-J5 | 정상 | TC-J4 직후 | 같은 노드를 정시(t=13.370, 0.30초 뒤)에 키 9 | 채터링 창(0.08) 밖이라 정타 | **Pass** — `KEY 9 Matched`, press=1(헛손질도 입력 횟수에 포함) |
| TC-J6 | 실패 | 드라이버 | 엔트리 2 노드1(키 6) 무입력 | 창이 닫히는 순간 저절로 넘어가고 첫 미스 발행(구현 메모 `SkipMissedNodes`), 노드2·3은 정상 판정 | **Pass** — t=13.862 `FIRSTMISS`(예정 13.762 + 0.1), 이후 키 3·2 정타, DONE owed=2 → 잔여 1노트(→2) 삽입 후 처치 |
| TC-J7 | 실패 | 드라이버 | 엔트리 5 방어 `PatternBlock(1,4)`: 노드0 변칙(키 3), 노드1 정타 | 방어 HP 무관, 콤보 끊김, 임팩트에 피격(`OnPlayerHit` → 목숨 −1, Plan "방어 코드 0줄") | **Pass** — t=21.368 `OffKey`, DONE ok=False, t=21.870 `PLAYER DAMAGED -> 4` |
| TC-J8 | 회귀 | TC-J7 | 엔트리 6(같은 사슬의 처치 엔트리) 오토 정타 | 사슬 HP 6이 0이 되어 처치(방어 변칙은 HP를 안 깎으므로) | **Pass** — owed 6→0, 처치 t=22.966 |
| TC-C1 | 정상 | 오토플레이 | 정타 연속 | 콤보 +1씩 | **Pass** |
| TC-C2 | 경계 | 판정 대상 없음(곡 공백) | 헛손질 | 콤보 유지(Plan Step 7) | **미실행**(코드 확인만: `ScoreDirector.HandleKeySlash`가 `HasJudgeTarget`으로 거름) |
| TC-F1 | 정상 | 오토플레이 | 엔트리 27 `Pattern(0,4,8)`(교전 2명, 단독 사슬) 전부 정타 | `finisher=True`, 결정타(`PlayerAttack`) 재생, 두 적 처치 | **Pass** — BEGIN `finisher=True chainOK=True`, DONE `finalStarted=True curFin=True`, `ENEMY KILLED` ×2 (t=50.962) |
| TC-F2 | 실패 | 드라이버 | 엔트리 46(같은 구성) 노드0·1 정타, **노드2(마지막) 무입력** | 사슬 정타가 깨졌으므로 `ChainAllMatched=false`(Plan Step 4 "첫 변칙타/Miss에서 취소") | **Fail** → BUG-1. DONE `ok=False owed=2 chainOK=True`, FIRSTMISS 로그 없음 |
| TC-F3 | 실패 | TC-F2 | 다수 교전 처치 엔트리 실패 후 잔여 | 남은 HP를 잔여 삽입이 갚는다(D3) | **Fail** → BUG-2. `잔여 노트 1개를 갚을 패턴이 없습니다(공격·비연타·교전 2명)` |
| TC-F4 | 정상 | — | 정예 사슬(`elite`) 배정·특별 처치 | 정예가 표적, 사슬 정타면 특별 처치 | **미실행**(에셋 없음 — 코드 리뷰만, 아래 참고) |
| TC-A1 | 정상 | 무입력 3초 | 오토플레이 끄고 애니메이터 레이어 샘플(0.1초 간격 30회) | 대체 재생 신호가 나가도 플레이어는 Idle, Attack 레이어 0(D9) | **Pass** — t=29.52~32.06 `Running Layer: Katana_Idle`, `Attack Layer w=0.00`, 그 사이 t=31.059 대체 재생 `OnExchangeCue` 발생 |
| TC-A2 | 정상 | 키 1·5 입력 | 키 베기 클립 재생 | 키 1 = `Swipe_9To1`, 키 5 = `Stab_5`, 그 외 키 무연출 | **미실행(시각 확인)** — 클립 이름 확인은 하지 못함. 로그상 `OnKeySlash`는 키마다 1회 발행 |
| TC-A3 | 경계 | 같은 키 반복 | 변주 순환 | `pressCount % 변주 수` | **미실행**(에셋에 키당 변주 1개 — 순환 관찰 불가. 코드상 `PressCount`는 키마다 증가 확인: 키 5가 press=0,1,2,…46) |
| TC-R1 | 정상 | 오토플레이, 링 1개 | 링 위치와 기준 적 골반 투영 비교 | 5번 링 = 골반 투영점(D11) | **Pass** — t=6.81 앵커 투영 (2284.9, 1143.9) vs 링 (2284.1, 1144.3), 골반 본 `Hip` |
| TC-R2 | 정상 | 링 표시 중 | 링 라벨·고정 고리 | 라벨 = 키 번호, `TargetRing` 크기 = endSize 고정 | **Pass** — label "5"/"6", TargetRing 64x64 활성, 스크린샷 `scratchpad\QA_KeySlash_ring.png` |
| TC-R3 | 정상 | 링 표시 중 | 링이 교전 적(체력 바가 붙은 적) 위에 뜨는가 | 그 적 둘레 | **Pass**(스크린샷 육안) |
| TC-R4 | 경계 | 적이 화면 밖 / 카메라 뒤 | 클램프·직전 위치 유지 | 화면 안쪽 고정 / 위치 유지 | **미실행**(코드 확인만: `AnchorLocal` 클램프 `:698-699`, `sp.z <= 0` → null) |
| TC-R5 | 경계 | 큐 순번 1 링 | 예측 → `BindReservation` 교체(D12) | 판정 대상이 되는 순간 실제 상대로 옮김 | **미실행**(코드 확인만) |
| TC-S1 | 회귀 | 정지 | `ScoreMath` 변칙 가중 · SSS 조건 | 유닛테스트, `IsPerfect`에 `offKeyCount == 0` | **Pass**(테스트) / 런타임 최종 등급은 **미확인**(곡 종료 후 `SongSelectScene`에서 읽은 `GameSession.LastResult`가 전부 0 — 다른 세션 인스턴스로 보이며 원인 미확인) |
| TC-M1 | 회귀 | 연타 패턴 | 연타 노트 진행 | 기존 동작 | **미실행** — 이 채보에 연타 엔트리 0개. 코드상 연타 경로(`HandleMashHit`)는 대미지만 `MatchDamage`로 바뀜 |
| TC-T1 | 회귀 | `Tutorial` 씬 | 드릴 경로 | 링이 적 둘레 또는 화면 중앙에 뜸 | **미실행** — 씬 전환은 저장 안 된 `BattleScene`을 위험에 빠뜨려 하지 않았다. ⚠ 정적 확인: `Tutorial.unity`에 `EnemyDirector`가 **있다**(스크립트 GUID 1회) — 그래서 드릴 링도 `RingAnchorProvider`를 타고, 화면 중앙 폴백은 적이 없을 때만이다. 같은 씬에 삭제된 `Point` 컴포넌트(missing script) 3건 |
| TC-E1 | 회귀 | 곡 전체 | 콘솔 에러 | 0건 | **Pass** — Error 0. Warning은 기존 것(사망 클립 배속 상한, BeatClip 동기화, 연타 클립 빈 칸)과 `KeySlashSet` 빈 키 경고, BUG-2 경고 |

## 버그

### BUG-1: 마지막 노드를 무입력으로 놓치면 `ChainAllMatched`가 내려가지 않는다 — 특별 처치 판정이 그 실패를 못 본다
- 심각도: Major(규칙 위반 — Plan Step 4 "특별 처치는 사슬 전체 정타여야 한다")
- 재현율: 1/1 (엔트리 46)
- 환경: `BattleScene`, `Dreamer_Lv10`, Loop, 디버그 입력 On, 엔트리 46만 드라이버(그 외 오토플레이)
- 재현 스텝:
  1. `BattleScene` 플레이, `PatternHandler.debugInputEnabled`·`debugAutoPerfect` 켬.
  2. 엔트리 46 `Pattern(0, 4, 8)`(키 1·5·9, 교전 2명, `finisher=True`)이 판정 대상이 되면 오토플레이를 끈다.
  3. 키 1·5를 각자 예정 시각에 누르고, 키 9(마지막 노드)는 누르지 않는다.
  4. `Deadline`이 지나 패턴이 만료되는 프레임에 `EnemyDirector.ChainAllMatched`를 읽는다.
- 기대 결과: 마지막 노드 미스도 "첫 미스"로 `ChainAllMatched = false`(Plan Step 4: 첫 변칙타/Miss에서 취소, 사슬 정타 추적은 `chainAllMatched`). 같은 사슬 뒤 엔트리의 특별 처치가 막혀야 한다.
- 실제 결과: t=73.875 `DONE id=46 ok=False owed=2 chainOK=True … finalStarted=True curFin=True`. `FIRSTMISS` 로그 없음. 적은 처치되지 않았는데(HP 2 남음) 결정타(`PlayerAttack`)가 재생됐고, 예약의 `finisherSolo`도 유지됐다.
- 증거: 원시 로그 `run1.txt` 321~330행. 코드 `UI/PatternHandler.cs:341-351` `ExpireOverduePatterns`는 미완료 패턴에 `MarkIncorrect()`만 부르고 `OnJudgeTargetFirstMiss`를 내지 않는다. `SkipMissedNodes`(:359)는 마지막 노드를 제외하므로 그 노드는 어느 경로에서도 첫 미스 이벤트를 안 낸다. `EnemyDirector.HandleFirstMiss`가 `chainAllMatched = false`를 하는 유일한 지점이다.
- 추정 원인(코드로 확인): 위 두 함수 사이의 공백. 이벤트 누락 자체는 예전 코드에도 있었지만 예전엔 그 이벤트가 사슬 정타 추적에 쓰이지 않았다. 영향 범위(정적 추론, 이 채보로는 재현 불가): ① 사슬 앞 엔트리의 마지막 노드를 놓치고 뒤 처치 엔트리를 정타로 치면 — HP가 남아 처치는 안 되지만 결정타 특별 연출과 `finisherSolo`(적 합·견제 억제)가 나간다. ② 사슬 안 방어 엔트리를 아예 무입력으로 흘리고 맞아도 사슬이 "전부 정타"로 남는다. ③ 처치 엔트리 자신의 마지막 노드 미스에서는 결정타가 이미 시작돼 있으므로(Plan: 시작한 것은 안 끊는다) 화면상 차이는 같다 — 적이 안 죽은 채 특별 베기가 나간다.

### BUG-2: 다수 교전 처치 엔트리를 놓치면 잔여 삽입이 불가능하고, 남은 HP가 다음 사슬의 HP를 대신한다
- 심각도: Major(D3 "남은 HP는 잔여 삽입이 갚는다" 불성립, 다음 사슬이 1타에 처치됨)
- 재현율: 1/1
- 환경: BUG-1과 같은 실행(엔트리 46 → 47)
- 재현 스텝:
  1. BUG-1의 1~3을 따른다(엔트리 46에서 HP 2가 남는다).
  2. 다음 엔트리 47 `Pattern(6, 7, 3, 4)`(교전 1명, 처치 엔트리)를 오토플레이로 정타 4타.
- 기대 결과: 엔트리 46의 남은 HP는 `ceil(2/2)=1` → 2노트 잔여 패턴으로 갚는다(D3, §11-12). 엔트리 47은 자기 사슬 HP(4노트 × 2 = 8)로 시작해 4타째에 0.
- 실제 결과: `[ChartPlayer] 잔여 노트 1개를 갚을 패턴이 없습니다(공격·비연타·교전 2명). 다음 처치 엔트리까지 체력이 남습니다.` 엔트리 47 BEGIN `owed=2`, 첫 타 뒤 `owed=0`, 나머지 3타는 대미지 없이 진행 후 처치(t=75.370). 엔트리 46의 교전 2명은 처치되지 않았다.
- 증거: `run1.txt` 329~342행. 이 채보에서 교전 2명 공격 템플릿은 `Pattern(0, 4, 8)`(3노트) 하나뿐이고 `ResidualSplit`이 2노트 조각을 요구하므로 후보가 0이다.
- 추정 원인: `ChartPlayer.InsertResidual`의 후보 없음 폴백(§11-12, 기존 경로 — 이번 변경은 메시지 문구만 바꿈). 키 베기 도입으로 "다수 교전 처치 엔트리 = 특별 처치 후보"가 되면서 이 경로가 특별 처치 실패마다 걸린다. 다음 사슬의 HP가 새로 잡히지 않는 것은 `pendingHealthSet`/잔여 이월 동작에서 오는 것으로 보이나 **추측**이다(그 분기를 따라가 확인하지 않았다).

### BUG-3: `WaitInputStep` 주석이 삭제된 `ForceDown` 경로를 설명한다
- 심각도: Trivial
- 재현율: 해당 없음(정적)
- 환경: 소스
- 재현 스텝: 1. `Assets/02. Scripts/SequenceSystem/Steps/WaitInputStep.cs:11`을 연다.
- 기대 결과: Step 2-1에서 `Point.ForceDown`이 사라졌으므로 주석도 `OnNodeConnected`(키 입력마다) 기준이어야 한다.
- 실제 결과: "키보드도 `ForceDown` → `OnPointPressed`를 탄다"가 남아 있다.
- 증거: `grep ForceDown` 결과 이 한 줄뿐.

## 관찰 · 의견(근거 없는 기대 포함)

- **판정 시계 어긋남에 대한 민감도(관찰, 버그로 분류하지 않음)**: 첫 두 실행에서 eval 컴파일·화면 캡처가 메인 스레드를 수백 ms~수 초 멈추자, 다음 패턴이 승계되는 **바로 그 프레임**에 `SkipMissedNodes`가 첫 노드를 넘겼다(t=13.605 BEGIN과 FIRSTMISS 동시, 오토플레이인데 잔여 삽입 발생). 끊김 없이 돈 세 번째 실행(TC-J2)에서는 0건. 오디오(`ChartTime`)와 `Time.time`이 어긋나는 기존 구조 탓이며 에디터 도구가 만든 끊김이라 빌드 재현은 확인하지 않았다. 예전엔 늦은 입력이 "Miss로 진행"이었고 지금은 즉시 넘김이라, 큰 히치가 나면 손쓸 틈 없이 노드가 사라진다는 점만 기록한다. 재현 시 리컴파일 없음, 원인 작업은 `capture_game_view`(source=screen) 2회.
- **의견**: 공격 패턴은 결정타를 예약하지 않으므로 `CharacterActionPlayer.RaiseIdleWindow`의 공백 끝이 `pendingScheduleStart` 대신 `Deadline`이 된다 — 기습(§11-8)이 낄 수 있는 창이 와인드업만큼 늘어난다. 플레이 확인은 안 했다.
- **의견**: 헛손질(창 밖 입력)도 `PressCount`를 올린다(TC-J5 press=1). 같은 키 변주 순환이 헛손질에도 돈다는 뜻이며, Plan은 "키 입력마다"라 일치한다.
- 링이 `ExpectedTime`에 도착해 회수되므로(기존 동작) 늦은 쪽 Good 창(0.1초)에는 링·고정 고리가 모두 없다. 예전엔 노브가 남아 있었다. 의도인지 Step 2-6에서 판단이 필요하다.
- 스폰 순간 앵커가 카메라 뒤면 링은 `Vector2.zero`(부모 중앙)에서 시작하고 다음 `LateUpdate`까지 그 자리에 있다(`PatternHandler.cs:884`). 한 프레임이라 미실행·미분류.
- 정예(Step 4-1)는 코드 리뷰만: `IsStandbyCandidate`·`TakeNearestTarget`가 정예/일반을 가르고, 정의가 없으면 경고 1회 후 일반 적 폴백, `PrepareStage`가 정예 수만큼 동시 인원을 늘려 곡 전 스폰한다. `CountKills(elite: true)`는 정예 사슬마다 1을 센다. 결함은 찾지 못했다.

## 미실행 항목 요약

TC-C2, TC-F4(정예 에셋 없음), TC-A2·A3(시각 확인·변주 데이터 없음), TC-R4·R5, TC-M1(채보에 연타 없음), TC-T1(씬 전환 회피), TC-S1의 런타임 최종 등급. 이 항목들은 Pass로 적지 않았다.

---

## 재검증 (수정 후, 2026-11-04)

- 환경: 위와 같다(`BattleScene` 0.05/0.10, `Dreamer_Lv10`, Loop). 씬 미저장(종료 후 `isDirty = true`), 리컴파일 없음, 플레이 중 eval·캡처는 시작 전 1회뿐(시계 어긋남 배제). 드라이버 시나리오: 엔트리 13(방어 전부 무입력) · 18(방어 마지막 노드만 무입력) · 27(마지막 노드 변칙타) · 46(마지막 노드 무입력), 나머지 오토플레이. 원시 로그: `C:\Users\tw.kim\AppData\Local\Temp\claude\C--Unity-KatanaRush-BeatOverdrive\c0804f91-3556-41ad-910f-2884c6adbef5\scratchpad\run2.txt`
- 콘솔 Error 0건.

| ID | 대상 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|
| RV-1 | BUG-1 | 엔트리 46(교전 2명, `finisher=True`) 키 1·5 정타, 키 9 무입력 | 만료 순간 `FIRSTMISS` → `ChainAllMatched=false`, 이미 시작한 결정타는 계속, 적은 처치 안 됨 | **Pass** — t=71.088 `FIRSTMISS id=46`(만료 프레임), 그 시점 `finalStarted=True hasPending=False`(시작 후라 계속), DONE `ok=False owed=2`, 처치 없음 |
| RV-2 | BUG-1 | 엔트리 27 키 1·5 정타, 마지막 노드 변칙타(키 1) | `FIRSTMISS`, 결정타 계속, 처치 안 됨 | **Pass** — t=44.555 FIRSTMISS → `OffKey` → DONE `ok=False owed=1`, 처치 없음 |
| RV-3 | BUG-1(동작 변화) | 방어 엔트리 18 노드0 정타, 마지막 노드만 무입력 | 만료에서 실패 확정 → 임팩트에 피격 | **Pass** — t=32.652 FIRSTMISS(만료) · DONE ok=False · `PLAYER DAMAGED -> 3` |
| RV-4 | BUG-1(회귀) | 방어 엔트리 13 전부 무입력 | 피격 | **Pass** — t=26.661 FIRSTMISS(넘김), t=27.056 `PLAYER DAMAGED -> 4` |
| RV-5 | BUG-2 | RV-2 직후 | 같은 교전 인원 템플릿(`Pattern(0,4,8)` 자신)으로 잔여 삽입, 갚으면 두 적 처치 | **Pass** — `잔여 노트 1개 → Pattern(0, 4, 8)(3) 삽입 (시계 +3.60s)`, 큐에 있던 엔트리 28 취소 후 재투입, 잔여 패턴 정타 → t=47.343 `ENEMY KILLED` ×2 |
| RV-6 | BUG-2 | RV-1 직후 | 잔여 삽입 → 두 적 처치 → 엔트리 47이 자기 HP(4노트 × 2 = 8)로 시작 | **Pass** — 삽입 후 t=73.765 처치 ×2, 엔트리 47 재투입 BEGIN `owed=0` → 첫 타 직전 `owed=8`, 8→6→4→2→0으로 4타째 처치(t=76.168) |
| RV-7 | BUG-3 | `WaitInputStep.cs` 주석 확인 | `ForceDown` 언급 없음 | **Pass** — `:8-14`가 `OnNodeConnected` 기준으로 바뀜, `ForceDown` grep 0건 |

### 재검증에서 실행하지 못한 것
- **특별 처치 예약이 시작 전에 취소되는 경로**(첫 노드·중간 노드에서 미스): 두 시나리오 모두 마지막 노드라 결정타가 이미 시작돼 있었다(`finalStarted=True`). 취소 분기(`CharacterActionPlayer.HandleJudgeTargetFirstMiss`의 `currentFinisher`)는 이번에도 미실행.
- **`EnemyDirector.DropCarriedHealth()` 폴백**: 이 채보에서는 처치 템플릿 자신으로 늘 갚을 수 있어 그 경로에 들어가지 않았다. 코드 확인만(`ChartPlayer.cs:489`, `EnemyDirector.cs:553-567, 2480`).
- 사슬 앞 엔트리의 마지막 노드 미스 → 뒤 처치 엔트리의 특별 처치 차단: 이 채보에 다수 교전·정예 다중 엔트리 사슬이 없어 재현 불가(만료 경로가 이제 `FIRSTMISS`를 내는 것은 RV-1·RV-3으로 확인).

### 판정
BUG-1 · BUG-2 · BUG-3 모두 **수정 확인**. 위 미실행 항목 외 회귀 없음.
