# QA_KeySlashTool

검증일: 2026-11-04 · 대상: `docs/KeySlashTool/Plan_KeySlashTool.md` (D1~D21, Step 1~11, 구현 메모)
환경: Unity 6000.3.11f1, `BattleScene`(판정 창 0.05 / 0.10), 채보 `debugChart` = `Dreamer ... _Lv10`(Linear 굽기, BPM 150, 89엔트리, 엔트리 간 최소 간격 0.40초, 모든 패턴 `impactOffset` 0), `StageMode.Loop`, 오토플레이(`debugAutoPerfect`) 켜짐.
리컴파일: 플레이 중 리컴파일 없음.

## 플레이 환경 메모 (블로커 해소 방법)

- 에디터가 포그라운드가 아니면 플레이 모드가 1프레임에서 멈춘다(`Time.frameCount = 1`). `editor_focus`·`set_autotick`만으로는 진행되지 않았다.
- 해소: eval로 `Application.runInBackground = true`와 `EditorApplication.update += () => { if (isPlaying) EditorApplication.QueuePlayerLoopUpdate(); }`를 걸면 정상 진행(약 60~90fps)된다. 이 콜백은 다음 도메인 리로드(리컴파일)까지 에디터에 남는다(플레이 중일 때만 동작, 에셋 영향 없음).
- 주의: eval 호출 자체가 메인 스레드를 수백 ms 멈춰 `Time.deltaTime`이 0.33초(최대치)로 튀는 프레임이 생긴다. 그 프레임의 측정값은 버렸다(아래 TC-R05 참고).

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 `ClipMarkPreview` 추출, Beat Clip Tool이 사용 | 완료 | `Pattern/Editor/ClipMarkPreview.cs`, `BeatClipToolWindow.cs:45,609-700` |
| 2 `enemyClip`·`bladePlanes[]`·`EditorVariants`, 추가 임팩트 기입 경로 | 완료 | `KeySlashSet.cs:21-38,67-73`, `ClipAlignment.cs:220-225` |
| 2' `preRoll`이 `KeySlashSet`으로 이동 | 범위 밖(구현 메모에 기록됨) | `KeySlashSet.cs:46-51` |
| 3 `SliceMatch.ScoreSet` + 테스트 | 완료 | `SliceMatch.cs:68-83`, `SliceMatchTests.cs` 12/12 통과 |
| 4 런타임(`bakedBladePlanes`, `MatchDeathSet`→`ScoreSet`, D17, D18, D19~D21) | 완료(단, BUG-1·BUG-2) | `SliceSet.cs:39,85-88`, `EnemyDirector.cs:2324-2372,2474-2504,2659-2712`, `EnemyView.cs:1041-1053`, `KeySlashPlayback.cs`, `PatternHandler.cs:614-645`, `CharacterActionPlayer.cs:1595-1609` |
| 5 임팩트별 면 유도(D8·D10·D11, 가르기 검사) | 완료 | `MeshSliceBakerWindow.KeySlash.cs:61-182` |
| 6 `BakeForPlanes` + `PoseSource` | 완료 | `MeshSliceBakerWindow.KeySlash.cs:196-216`, `MeshSliceBakerWindow.cs:856,1459` |
| 7 `KeySlashToolWindow` 목록·배정·추가·편집·해제 | 완료 | `KeySlashToolWindow.cs:153-195,582-678` |
| 8 마크 편집 패널(두 배우 프리뷰, 박 수, 검증, 적용/굽기/취소) | 완료(BUG-3) | `KeySlashToolWindow.cs:269-452` |
| 9 절단 표시(면 테두리, 면 사이 각도, 예상 조각 수) | 완료 | `KeySlashToolWindow.cs:466-578` |
| 10 검증 | 이 문서 | — |
| 11 문서 반영(Guide, CLAUDE.md) | 완료 | `docs/!Guides/Guide_KeySlashSet.md`, `CLAUDE.md` §1-1·§11-3 |

D별 메모:
- D13: 재사용 판정은 정의마다 자기 리그에서 유도한 면으로 하지만, 런타임 선택은 변주에 남는 첫 정의의 면으로 한다 — 두 판단이 어긋난다(BUG-1).
- D21: "임팩트가 `Deadline + ImpactOffset`에 오는 것은 그대로다"가 배속이 올라가는 경우 깨질 수 있다(BUG-2, 현 데이터로는 발생 조건 미충족).
- D15: 기존 `KeySlashSet.asset`은 아직 구 스키마(`bladePlane` 단수)로 디스크에 있다. 로드 시 새 스키마로 읽히며 문제는 없다(툴로 한 번 저장하면 `preRoll`·`enemyClip`·`bladePlanes`가 기록된다).

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-U01 | 정상 | 에디터 | `SliceMatch` 유닛테스트 실행 | 12/12 통과 | Pass |
| TC-R01 | 정상 | BattleScene, 오토플레이 | `OnKeySlash`에 훅을 걸어 같은 입력으로 `KeySlashPlayback.Resolve`를 재계산, `endAt`과 `NextNoteTime` 비교 | 비마지막 노드 키 베기가 다음 노트 전에 끝난다(D20) | Pass — 키 5 비마지막 노드 20여 회 전부 slack 0.0ms(창 끝에 정확히 끝남), 키 1 비마지막 노드는 저작 배속 1.5로 slack 315ms |
| TC-R02 | 정상 | 같은 | 키 1이 마지막 노드인 `Pattern(8, 4, 0)` 완료 시 임팩트 오차 | `ImpactAt = Deadline + ImpactOffset` | Pass — err 0.0ms, 배속 1.50, from 0.514 (t=60.163) |
| TC-R03 | 경계 | 같은 | 다음 노트가 없는 마지막 노드(next = NaN) | 박 길이(0.4초 @150BPM)만 창으로 쓴다 | Pass — 키 5 마지막 노드 배속 14.7, `Window` = 0.4초 |
| TC-R04 | 경계 | 같은 | 키 5(`Stab_5`, ImpactTime 0) 마지막 노드 | 임팩트가 절단 순간에 온다 | Fail(데이터 원인, 회귀 아님) — err −84~−98ms. 임팩트 = 트림 시작이라 역산할 와인드업이 없다. 가이드에 "트림·임팩트 미저작"으로 이미 기록됨. 예전 코드도 같은 클램프라 회귀는 아니다 |
| TC-R05 | 경계 | 같은 | `Time.deltaTime` 0.33초 히치 프레임(eval 정지가 원인)에서 키 5 마지막 노드 | — | 측정 제외 — 창 하한이 deltaTime이라 창이 0.33초로 늘어 slack −240ms. 테스트 도구가 만든 히치라 버그로 보지 않는다 |
| TC-R06 | 경계 | 순수 함수 호출(키 1 클립, 마지막 노드) | toImpact 0.2s, 다음 노트 0.23s 뒤 | 임팩트가 절단 순간에 온다(D21) | Fail — BUG-2 |
| TC-R07 | 정상 | 키 1·키 5 변주에 `enemyClip` = `GetHit_Left`(S0 I0.044 D0.5 x1) 메모리 주입 | `Attacker.Player` 패턴 비마지막 노드를 키 5로 정타 | 적이 그 클립을 재생, 적 임팩트 = 플레이어 임팩트, 배수 같음 | Pass — 12회 관측, 실제 애니메이터 재생 위치로 잰 적 임팩트 오차 0ms, 적 배속 = 저작 1 × 플레이어 배수(11.3~12.2) |
| TC-R08 | 정상 | TC-R07 | 같은 노드의 적 합 신호(입력 경로) | 합이 건너뛰어진다(D18) | Pass — 반응 노드의 `OnExchangeCue` 직후 적 Attack 슬롯이 `GetHit_Left` 그대로. 반응이 없는 노드(예: `Pattern(7, 4, 1)` n0)는 합 클립(`GetHit_StabinChestIdle`)이 정상 재생 |
| TC-R09 | 실패 | TC-R07 | 판정 대상 있음, 창 밖(Δ −0.236s)에서 키 5 입력(`HandleKey(4)`) | 헛손질 — 적 반응 없음 | Pass — Kind = Whiff, 적 클립·배속 변화 없음 |
| TC-R10 | 실패 | TC-R07 | 방어 패턴 `PatternBlock(1, 4)`·`PatternBlock(3, 4, 5)`에서 키 5 입력 | 반응 없음(D18 제외) | Pass — `reactionUntil` 갱신 없음, 적 공격 클립(`StrongAttk1`) 유지 |
| TC-R11 | 정상 | TC-R07 | 키 5가 마무리인 처치 `Pattern(7, 4)`(패턴 사망 클립 `GetHit_Front1`) | 사망 클립 = 변주 적 클립(D17) | Pass — death = `GetHit_Left` (4회) |
| TC-R12 | 회귀 | TC-R07 | 적 클립 없는 키(2·8·9 등)로 처치 | 패턴의 `EnemyDeath` 그대로 | Pass — `Block_Break`·`Dead`·`GetHit_Right` 등 패턴 값 |
| TC-R13 | 경계 | TC-R07 | 다수 교전 처치 엔트리 `Pattern(0, 4, 8)`(특별 처치, 사슬 전체 정타) | 적 반응·합 없음, 사망 클립은 패턴 것 | Pass — 반응 없음, KILL 2회 death = `GetHit_Right`(패턴 값) |
| TC-R14 | 실패 | TC-R07, 디버그 주입: `Pattern(7, 4)` n0에 `DebugForceOffKey()`(F4 경로, 키 9) | 마지막 노드 키 5 정타, 체력 남아 비처치 | 완료 시 리액션 예약 = 변주 적 클립, 임팩트 − ReactionLead에 시작 | Pass — pendingReaction = `GetHit_Left`, 시작 0.046s 뒤 / 임팩트 0.090s 뒤(Lead 0.044) — 4회 중 3회 비처치, 1회는 잔여 체력이 맞아 처치(death = `GetHit_Left`) |
| TC-R15 | 정상 | — | 변칙타(OffKey)가 적 클립 있는 키일 때 적 반응 | 반응한다(D18) | 미실행 — 주입한 변칙타가 키 9(변주 없음)였다. 코드상 `info.Lands`에 OffKey 포함(`EnemyDirector.cs:2326`) |
| TC-R16 | 정상 | — | 다수 교전에서 변칙타가 섞여 특별 처치가 풀린 경우, 교전 상대 전원 반응 | 전원 같은 클립 | 미실행(정적 확인만: `EnemyDirector.cs:2358-2360`) |
| TC-R17 | 정상 | — | 실제 굽힌 2면 세트로 플레이 중 처치 시 면 수만큼 갈라지는지 | 2면 절단 | 미실행 — 굽힌 세트는 정리를 위해 삭제했다. 선택 로직만 오프라인으로 확인(TC-T08) |
| TC-T01 | 정상 | 에디터, `Tools/Key Slash Tool` | 창 열기 | 첫 KeySlashSet, 플레이어 리그, 적 정의 2개(Samurai_Male, Stage1Enemy), 씬 결투 거리 1.0 | Pass |
| TC-T02 | 실패 | T01 | 키 1 #0 `편집` → Start·Impact 변경 → `취소` | 에셋 무변경 | Pass — JSON 동일, dirty false |
| TC-T03 | 정상 | T01 | 키 2 `배정` → 클립·S/I/E·배속 1.2·박 0.5·추가 임팩트 0.45 → `적용` | 변주 #0 생성, 값 그대로 저장 | Pass |
| TC-T04 | 정상 | T03 | Undo → Redo | 변주 0개 → 1개 | Pass(Undo 뒤 에셋은 dirty — 디스크는 저장 전까지 적용 상태, Unity 표준 동작) |
| TC-T05 | 정상 | T03 | `+ 애니메이션 추가` → `적용` → #0 `해제` → 남은 #0 `해제` | 2개 → 1개(원래 #1이 남음) → 0개(빈 키) | Pass |
| TC-T06 | 정상 | 키 1 #0 편집, 적 클립 `GetHit_Left`, 추가 임팩트 0.5 | `절단 미리보기` | 면 2개, 각도 표시, 정의별 조각 수, 빗나간 면 경고 | Pass — 면 2(0.5s, 0.657s), 면 사이 70°, Samurai_Male 27조각, Stage1Enemy 2조각 + "0.500s: 면이 적 몸을 빗나갑니다" 경고 |
| TC-T07 | 정상 | T06 | `적용 + 굽기` | 정의마다 굽기 또는 재사용, 정의에 배선 | Pass — `Samurai_Male_Key1_0` 굽기(27조각) + `deathSliceSets`에 추가, Stage1Enemy는 `Stage1Enemy_Pattern(8_4_0)` 재사용, 변주 `bladePlanes` 2장 |
| TC-T08 | 회귀 | T07 직후 | 런타임 `MatchDeathSet` 식으로 변주 면 → 정의별 선택 계산 | Samurai = 새 세트, Stage1Enemy = 툴이 재사용한 세트 | Fail — Stage1Enemy는 `Stage1Enemy_Pattern(4_1)`을 고른다(BUG-1) |
| TC-T09 | 회귀 | T07 직후 | 모든 패턴의 `BladePlane` 한 장으로 새 세트 포함/제외 각각 선택 | 패턴 처치 선택이 바뀌지 않는다 | Pass — 두 정의 모두 바뀐 패턴 0개 |
| TC-T10 | 실패 | — | 면을 구운 변주를 편집해 클립·마크를 바꾸고 `적용`만 누름 | 낡은 면이 남지 않거나 표시된다 | Fail(정적 분석) — BUG-3 |
| TC-T11 | 정상 | — | 적 End ≤ 적 Start로 `적용` | 막히거나 경고 | 부분 — 경고만 뜨고 `적용`·`적용 + 굽기`는 활성(정적 분석, `KeySlashToolWindow.cs:312,450`). 저장된 적 클립은 duration 0 = 클립 전체로 해석된다 |
| TC-T12 | 회귀 | `Tools/Beat Clip Tool` | 첫 원소 `편집` → 프리뷰 재생 | 스크러버가 트림 구간을 돈다, 예외 없음 | Pass — Scrub 0 → 0.468 진행, 콘솔 에러 없음. 화면 캡처는 못 했다(에디터 창 캡처 도구 없음) |
| TC-T13 | 회귀 | Mesh Slice Baker 감사 탭 | 단일 면 매칭 | 동작 동일 | Pass(정적) — 감사 탭 코드(`ScanPatterns`, `Pick`/`Score`) 변경 없음. 단 다면 세트가 생기면 감사 탭은 그 세트의 첫 면(`BakedBladePlane` = 앞선 칼질 면)만 본다 — 관찰 O-3 |

## 버그

### BUG-1: 다면 변주로 Stage1Enemy를 처치하면 툴이 재사용하기로 한 세트가 아닌 엉뚱한 세트로 갈라진다
- 심각도: Major(절단 각도 오선택 — §11-3 "가장 비슷한 각도로 구워진 세트")
- 재현율: 1/1(결정적 계산)
- 환경: 에디터, `KeySlashSet` 키 1 #0, 적 정의 Samurai_Male·Stage1Enemy 둘 다 선택, 결투 거리 1.0(씬 값)
- 재현 스텝:
  1. `Tools/Key Slash Tool`에서 키 1 #0 `편집`.
  2. 적 클립 = `GetHit_Left`(Start 0, 적 임팩트 0.044, End 0.5), 시간축 플레이어에서 `+ 임팩트 추가`를 0.5초에 찍는다(판정 임팩트 0.657).
  3. `적용 + 굽기`.
  4. 콘솔: Samurai_Male은 `Samurai_Male_Key1_0` 굽기, Stage1Enemy는 "같은 면으로 구운 'Stage1Enemy_Pattern(8_4_0)'을 재사용합니다".
  5. 플레이에서 Stage1Enemy를 키 1 마무리로 처치한다(또는 `SliceMatch.ScoreSet(variant.bladePlanes, set.MatchPlanes, 60)`을 Stage1Enemy 세트마다 계산).
- 기대 결과: Stage1Enemy는 툴이 재사용한 `Stage1Enemy_Pattern(8_4_0)`으로 갈라진다(Plan D13 재사용 + D16 런타임 매칭이 같은 결론이어야 한다).
- 실제 결과: 런타임 선택은 `Stage1Enemy_Pattern(4_1)`(점수 104.9). `Stage1Enemy_Pattern(8_4_0)`은 110.4로 밀린다 — 판정 임팩트 면만 보면 0.0인데, Stage1Enemy 몸을 빗나가 버려진 0.5초 면이 평균에 섞이고 장수 차 벌점 30이 모든 후보에 붙는다.
- 증거: 계산 결과 `Stage1Enemy_Pattern(8_4_0): set2=110.4 lastOnly=0.0 first=160.7`, `Stage1Enemy_Pattern(4_1): set2=104.9 lastOnly=71.4 first=78.5`. 코드: `KeySlashToolWindow.cs:644,666`(첫 정의 면만 변주에 저장), `EnemyDirector.cs:2668-2669`(정의 구분 없이 그 면으로 매칭).
- 추정 원인(확인함): 변주에 남는 면은 첫 정의(Samurai_Male) 기준 2장인데, Stage1Enemy는 같은 변주로 1장만 유도된다. 재사용 판정은 정의별 면으로, 런타임은 변주 면으로 고르니 결론이 갈린다. 구현 메모가 "첫 정의 기준"을 적어 두었지만 이 어긋남은 다루지 않았다.

### BUG-2: 마지막 노드 키 베기의 배속이 올라가면 임팩트가 절단 순간보다 일찍 온다
- 심각도: Major(D21 위반 — 칼과 절단이 어긋남) / 현재 데이터에서는 발생 조건 미충족(잠재)
- 재현율: 순수 함수 호출로 2/2(결정적)
- 환경: `KeySlashPlayback.Resolve` 직접 호출, 키 1 클립(`Swipe_9To1` S0.333 I0.657 E0.730 x1.5), `IsLastNode = true`, BPM 150, deltaTime 0.016
- 재현 스텝:
  1. `now = 100`, `Deadline = now + 0.2`(ImpactOffset 0), `NextNoteTime = now + 0.23`으로 `KeySlashInfo`를 만든다.
  2. `KeySlashPlayback.Resolve(clip, info, now, 0.05, 0.016)`.
  3. `ImpactAt`과 `Deadline + ImpactOffset`을 비교한다.
- 기대 결과: `ImpactAt = Deadline + ImpactOffset`(Plan D21 "임팩트가 `Deadline + ImpactOffset`에 오는 것은 그대로다").
- 실제 결과: 배속 2.42, from이 트림 시작(0.333)에 클램프, 임팩트 −66ms. toImpact 0.1 / 다음 노트 0.12에서도 배속 3.63, −11ms. 정상 조건(toImpact 0.1 / 다음 0.4)은 오차 0.
- 증거: `KeySlashPlayback.cs:61-69` — 꼬리를 창에 넣는 배속을 먼저 정한 뒤 `from = Max(impact − toImpact × speed, trimStart)`로 클램프한다. 클램프되면 `impactAt = now + (impact − trimStart)/speed`가 앵커보다 이르다.
- 발생 조건: `다음 노트 − 앵커`가 `(트림 끝 − 임팩트) / 저작 배속`보다 짧고, 동시에 `toImpact × 올린 배속 > 임팩트 − 트림 시작`일 때. 지금 채보는 엔트리 간 최소 0.4초·전 패턴 `impactOffset` 0이라 플레이에서는 안 나왔다(TC-R02 err 0.0ms). `impactOffset`이 양수인 패턴이나 노출보다 촘촘한 Linear 채보에서 나온다.
- 추정 원인: 확인함(위 코드). 임팩트 앵커와 "다음 노트 전에 끝남"이 충돌할 때 임팩트가 지는 쪽으로 구현돼 있다. 어느 쪽이 이겨야 하는지 Plan에 없다 — 기획 판단 필요.

### BUG-3: 면을 구운 변주를 `적용`(굽기 없음)으로 고치면 예전 절단면이 그대로 남는다
- 심각도: Minor
- 재현율: 정적 분석(플레이 미실행)
- 환경: `Tools/Key Slash Tool`
- 재현 스텝:
  1. 키 N 변주를 `적용 + 굽기`해 `절단 2면`이 된다.
  2. 같은 변주 `편집` → 플레이어 클립이나 판정 임팩트를 바꾸고 `적용`.
  3. 목록 요약과 에셋의 `bladePlanes`를 본다.
- 기대 결과(의견): 마크가 바뀌면 면이 지워지거나 "면이 낡았다"고 표시된다(Plan 근거 없음 — 의견).
- 실제 결과: `Apply(bake: false)`는 `bladePlanes`를 건드리지 않는다(`KeySlashToolWindow.cs:597-605`). 요약은 계속 `절단 2면`이고 런타임은 새 모션과 무관한 예전 면으로 세트를 고른다. `적용 + 굽기`에서 모든 정의의 유도가 실패해도 같은 일이 생긴다(`:666` `stored != null`일 때만 덮어씀).
- 추정 원인: 확인함(위 코드).

## 관찰 (버그로 분류하지 않음)

- O-1: 키 5(`Stab_5`)는 트림·임팩트가 비어 클립 전체 4.5초를 재생한다. D20 배속 상한이 없으므로 매 입력 11~15배속으로 재생된다. 데이터 저작 문제(가이드에 미저작으로 기록돼 있음)지만 화면에서는 찌르기가 거의 안 보일 것이다.
- O-2: 패턴 처치(한 장)가 다면 키 세트를 고를 가능성 — 다면 세트는 장수 차 벌점 30이 붙어 이번 계산에서는 바뀐 패턴이 0개였다(TC-T09). 다만 정의에 가까운 한 장 세트가 없으면 다면 세트가 뽑힐 수 있다.
- O-3: `SliceSet.EditorAssignSkinned`가 다면일 때 `bakedBladePlane = bladePlanes[0]`(가장 이른 추가 임팩트 면)으로 둔다. Mesh Slice Baker 감사 탭은 이 한 장으로만 매칭하므로, 다면 키 세트가 생기면 감사 탭이 그 세트를 "재사용" 후보로 보고하는데 런타임(`ScoreSet`)은 벌점 때문에 다른 세트를 고를 수 있다. 판정 임팩트 면(마지막)을 대표로 두는 편이 일관적이다(의견).
- O-4: 툴 결투 거리 1.0은 씬 `EnemyDirector.DuelBaseDistance()` 값. 구현 메모의 Stage1Enemy 경고(앞선 면이 몸을 빗나감)가 이 거리에서 재현됐다.

## 확인하지 못한 것

- 프리뷰 화면 그림(두 배우 포즈, 면 테두리 색, 스크러버 마커) — 에디터 창을 캡처할 도구가 없어 시각 확인 못 함. 예외·콘솔 에러가 없는 것만 확인.
- 실제 버튼 클릭 경로(IMGUI 이벤트) — 툴 동작은 창 인스턴스의 같은 메서드(`BeginEdit`/`Apply`/`RemoveVariant`/`CloseEdit`/`RunCutPreview`)를 리플렉션으로 불러 확인했다.
- 플레이에서 2면 세트로 실제로 갈라지는 그림(TC-R17), 변칙타 반응(TC-R15), 다수 교전 전원 반응(TC-R16).
- 플레이어 애니메이터가 실제로 계산된 배속으로 재생되는지는 직접 재지 않았다 — `CharacterActionPlayer.HandleKeySlash`가 같은 함수·같은 인자(`Time.time`, `PreRoll`, `Time.deltaTime`)를 쓰는 것을 코드로 확인했다.

## 정리 상태

- `KeySlashSet.asset`: 백업에서 바이트 단위 복원(md5 `f1c069e4...` 일치), 재임포트, dirty false.
- `Samurai_Male.asset`·`Stage1Enemy.asset`: 백업에서 복원, 재임포트. 굽힌 `Assets/04. Datas/Slice/Samurai_Male_Key1_0/` 삭제. `git status`상 `04. Datas` 변경은 검증 전과 같다.
- `BattleScene`: 저장하지 않음, dirty false.
- 열었던 Beat Clip Tool·Key Slash Tool 창은 닫았다.

---

## 재검증 (BUG-1~3 수정 후, 2026-11-04)

환경: 같은 에디터·BattleScene(0.05/0.10)·Dreamer Lv10·Loop·오토플레이. 수정 반영 후 컴파일, 플레이 중 리컴파일 없음. 플레이는 앞과 같은 우회(`runInBackground` + `QueuePlayerLoopUpdate`)로 진행했다. 툴은 창 인스턴스 메서드를 리플렉션으로 불렀다.

| ID | 대상 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|
| RV-1 | BUG-1 | 키 1 #0 편집 → 적 클립 `GetHit_Left`(S0 I0.044 E0.5) + 추가 임팩트 0.5 → `적용 + 굽기` → 씬 `EnemyDirector.MatchDeathSet(definition, variant.PlanesFor(definition))`를 정의별로 호출 | Samurai_Male = 새 세트, Stage1Enemy = 재사용한 `Stage1Enemy_Pattern(8_4_0)` | **Pass** — `definitionCuts` 2개(Samurai 2면, Stage1Enemy 1면). Samurai_Male → `Samurai_Male_Key1_0`(점수 0.0), Stage1Enemy → `Stage1Enemy_Pattern(8_4_0)`(점수 0.0). `ResolveDeathSet`이 `PlanesFor(definition)`을 쓰는 것을 코드로 확인(`EnemyDirector.cs:2668`) |
| RV-2 | BUG-2 | 키 1 클립으로 `KeySlashPlayback.Resolve` 직접 호출(마지막 노드) | 모든 경우 임팩트 오차 0 | **Pass** — 아래 표 |
| RV-3 | BUG-2 회귀 | 플레이, 키 1 마지막 노드 `Pattern(8, 4, 0)` | 예전과 같이 오차 0, 배속 1.5 | **Pass** — 2회, LASTerr 0.0ms, 배속 1.50 |
| RV-4 | BUG-3 | 굽힌 변주에서 박 수만 2로 바꾸고 `적용` | 면 유지 | **Pass** — 2면·definitionCuts 2 유지 |
| RV-5 | BUG-3 | End만 0.72로 바꾸고 `적용` | 면 유지(End는 절단 시각에 안 들어감) | **Pass** — 유지 |
| RV-6 | BUG-3 | 판정 임팩트 0.657 → 0.64로 바꾸고 `적용` | 면 삭제 + 경고 | **Pass** — `bladePlanes` 0, `definitionCuts` 0, 경고 "클립·임팩트가 바뀌어 예전 절단면을 지웠습니다…" |
| RV-7 | BUG-3 | 다시 구운 뒤 결투 거리 50m(모든 면이 몸을 빗나감)로 `적용 + 굽기` | 면 삭제 | **Pass** — 정의 2개 모두 유도 실패 경고, `bladePlanes` 0, `definitionCuts` 0 |
| RV-8 | D19·D20 회귀 | 플레이 70초, 비마지막 노드 키 베기 | 다음 노트 전에 끝남 | **Pass** — 28/28 slack ≥ 0(키 5는 전부 0.0ms) |
| RV-9 | D18 회귀 | 키 1·5에 `GetHit_Left` 메모리 주입, `Attacker.Player` 비마지막 정타 | 적 반응, 임팩트 정렬, 같은 노드 합 생략 | **Pass** — 반응 22회 전부 애니메이터 실측 오차 0ms, 배수 = 플레이어 배수. 반응 노드의 합 생략 확인 |
| RV-10 | D18 회귀 | 방어 패턴(`PatternBlock(1, 4)`, `PatternBlock(3, 4, 5)`)·특별 처치(`Pattern(0, 4, 8)`) | 반응 없음 | **Pass** — `reactionUntil` 갱신 없음, 적 공격 클립 유지(측정 스크립트가 걸러지지 않은 6건의 정렬 오차 값은 반응이 없어서 생긴 무의미한 값) |
| RV-11 | D17 회귀 | 키 5 마무리 처치 `Pattern(7, 4)`·`Pattern(6, 7, 3, 4)` | 사망 클립 = 변주 적 클립 | **Pass** — death = `GetHit_Left`. 적 클립 없는 키 처치는 패턴 클립 그대로 |

RV-2 상세(키 1 `Swipe_9To1` S0.333 I0.657 E0.730 x1.5, BPM 150):

| toImpact | 다음 노트 | 배속 | from | 임팩트 오차 | 끝 − 다음 노트 |
|---|---|---|---|---|---|
| 0.1 | 0.4 | 1.50 | 0.507 | 0.0ms | −252ms |
| 0.2 | 0.5 | 1.50 | 0.357 | 0.0ms | −252ms |
| 0.1 | 0.16 | 1.50 | 0.507 | 0.0ms | −12ms |
| 0.2 | 0.23 | 1.62 | 0.333 | 0.0ms | +15ms |
| 0.1 | 0.12 | 3.24 | 0.333 | 0.0ms | +2ms |
| 0.3 | 0.5 | 1.08 | 0.333 | 0.0ms | −133ms |
| 0 | 0.3 | 1.50 | 0.657 | 0.0ms | −252ms |

### 재검증 관찰

- RO-1: 수정 후 마지막 노드는 임팩트를 지키는 대신 꼬리가 다음 노트를 넘을 수 있다(+15ms, +2ms) — 수정 의도대로다. 다만 toImpact 0.3초 행처럼 **저작 배속(1.5)보다 느리게(1.08) 재생**되는 경우가 생긴다. `Guide_KeySlashSet.md` "런타임에서 일어나는 일"의 "저작 배속보다 느려지지는 않는다"와 어긋나므로 가이드 문구를 고치거나 의도를 정해야 한다(의견).
- RO-2: 키 5(`Stab_5`, 임팩트 미저작 = 트림 시작)는 여전히 마지막 노드 오차 −87~−97ms다. 역산할 와인드업이 0이라 BUG-2 수정(`impact > trimStart` 조건) 범위 밖이다. 앞의 TC-R04와 같은 데이터 문제다.

### 재검증 정리 상태

- `KeySlashSet.asset`, `Samurai_Male.asset`, `Stage1Enemy.asset`: 재검증 직전 백업에서 바이트 단위 복원(md5 각각 `f1c069e4…`, `467fa532…`, `06301691…` 일치), 재임포트. 플레이 중 메모리 주입은 `Resources.UnloadAsset`으로 버리고 디스크 값으로 다시 읽었다.
- 굽힌 `Assets/04. Datas/Slice/Samurai_Male_Key1_0/` 삭제. Slice 폴더 목록이 검증 전과 같다.
- `BattleScene` 저장 안 함(dirty false). Key Slash Tool 창 닫음.
