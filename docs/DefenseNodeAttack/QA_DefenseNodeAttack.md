# QA_DefenseNodeAttack

- 대상: `Plan_DefenseNodeAttack.md` Step 1~10 (근거 `Research_DefenseNodeAttack.md`)
- 검증일: 2026-11-23 · 에디터 Unity 6000.3.11f1 (CLI 연결, 플레이 모드 3회)
- 씬: **`BattleScene`** (판정 창 `perfectWindow` 0.05 / `goodWindow` 0.10 — 런타임에서 읽어 확인) · 채보: `debugChart` = `BattleBGM_Rhythm_NoBreak_Lv5`(53엔트리, 방어 10·31·32·45)
- 리컴파일: 플레이 도중 리컴파일 없음(§10 해당 없음). 씬은 저장하지 않았고 플레이 중 바꾼 값(아래)은 플레이 종료로 원복됐다.
- 구동 방식: `eval_file`로 플레이 직후 이벤트 구독 + 프레임 훅(`RenderPipelineManager.beginContextRendering`/`EditorApplication.update`)을 설치했다.
  - 공격 패턴: 노드 `ExpectedTime`이 지난 첫 프레임에 `DebugForceInput(Perfect)`(자체 오토플레이). 연타는 창 안 매 프레임.
  - 방어 패턴: 등장 순서대로 모드를 바꿨다 — 정타(`DebugForceInput(Perfect)`) / 무입력(아무것도 안 누름 = F3과 같다) / 변칙타(`DebugForceOffKey`, 편성 키 +1) / 혼합 / **먼 변칙타**(3회차: 편성 키 +4를 `HandleKey(idx, ignoreGuards)` + 강제 Perfect로 — 키 1~3이 같은 클립이라 +1 변칙타로는 "편성 키 기준"을 구별할 수 없어서 추가).
  - 2·3회차는 기습(`DodgeDirector`)을 끄고 `PlayerHealth` 최대치를 999로 올렸다(1회차는 기습 피격 4회로 목숨이 다해 곡이 중단됐다 — 이번 기능과 무관).
  - 적 임팩트 = 교전 상대 Animator `Attack` 스테이트의 클립 시각(`normalizedTime × length`)이 그 클립 `ImpactTime`을 넘는 프레임, 플레이어 임팩트 = 플레이어 Attack A/B 스테이트의 같은 측정. 시각은 `Time.time`. 측정 분해능은 1프레임(에디터 25~35fps, 한 번 57ms 프레임).
- 유닛테스트: EditMode 전체 **335/335 Pass**.

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 채보 데이터 | 완료 | `BattleBGM_Rhythm_NoBreak_Lv5.asset` 10·31·32·45 `killOnSuccess 1→0`(git diff 4줄). `Dreamer…_Lv20.asset` 12엔트리 `1→0`(diff에 `elite: 0` 119줄·`intro` 1줄이 재직렬화로 같이 붙음 — 기본값이라 무해). 런타임 조회: 두 채보 방어 엔트리 중 처치 켜진 것 0개, 마지막 엔트리 둘 다 공격·처치. `LinearDreamer_Lv10`은 원래 방어 처치가 0개라 변경 없음(작업 트리 미변경). |
| 2 일괄 도구 | 완료 | `PatternChartWindow.cs:764-805` `SetKill`/`IsDefense` 한 곳, `ApplyChainAt`(1565)도 경유. 리플렉션 실행으로 확인(TC-05~09). |
| 3 저장 검사 + 행 경고 | 완료 | `PatternChartWindow.Loop.cs:713-725` 0-b(두 모드 공유 `ValidateForSave`), 행 HelpBox `PatternChartWindow.cs:1206-1208`. 행 HelpBox는 GUI라 화면으로는 확인하지 않음(코드 확인). |
| 4 `GuardEnemyClip` | 완료 | `KeySlashSet.cs:113-127` — `template.AllData[node].index`로 고르고 첫 적 클립 변주를 돌려준다. |
| 5 입력 노드 | 완료 | `EnemyDirector.cs:2323-2328` guard 분기 → `GuardEnemyClip(info.Template, info.NodePosition)`. |
| 6 무입력 노드 | 완료 | `EnemyDirector.cs:2406-2410` 방어면 `GuardEnemyClip` → 없으면 `ResolveClip(EnemyExchangeClips)`. ⚠ 방어 패턴에서는 밀림 짝(`ExchangeMissSet`)보다도 키 클립이 이긴다 — Plan D2 "무입력·놓친 노드 → 같은 클립"과 일치. |
| 7 마지막 노드 | 완료 | `EnemyDirector.cs:1898-1902` `Reservation.attack = GuardEnemyClip(last) ?? EnemyAttack`. |
| 8 키 세트 데이터 | **불일치(부분)** | 9키 `guardVariants[0].enemyClip` 배정은 D2 표와 일치(1·2·3 LightAttk2 / 4 Attack_Combo_01_04_Anim / 5 MediumAttk1 / 6 LightAttk1 / 7·8·9 StrongAttk1). 단 **키 4는 `libraryEntryId`가 비어 있다** — 박 라이브러리 원소(`BeatClipLibrary.asset:492-501`)는 있지만 마크가 0(duration 0)이라 연결하지 못하고 플레이어 키 6 베기 변주의 마크(0/0.414/0.126, 역시 미연결)를 복사했다. Plan "각 클립의 마크는 박 라이브러리 원소와 연결 · 원소가 없으면 먼저 마크를 찍는다" 미충족 → BUG-1. |
| 9 점검 목록 | 완료 | `StudioChecks.cs:97, 141-158`. 두 방어 패턴 모두 경고 0건(정상 — 전 노드 키 클립 있음). 경고가 나는 쪽(키 클립·합·EnemyAttack 모두 빔)은 데이터가 없어 실행하지 못했다(코드만 확인). |
| 10 문서 | **불일치(부분)** | 루트 `CLAUDE.md` §1-1 · `ChartGen/CLAUDE.md` §5(①-c, 일괄 도구) 갱신됨. **§6-1 "방어 패턴에서도 노드마다 반응한다"(지금은 `Character/CLAUDE.md:37`)가 여전히 "적의 결정타는 그대로 `EnemyAttack`"** — Plan Step 10이 §6-1을 명시했는데 안 바뀌었다 → BUG-2. `Enemy/CLAUDE.md`에는 해당 줄이 없어 변경 불요. |
| 11 QA | 이 문서 | — |
| 범위 밖 변경 | 없음(이 기능 기준) | 작업 트리의 `UI/*`(KeyLane·FocusRing)·`Effect/*`·`BattleScene.unity` 변경은 이 Plan과 무관한 다른 작업으로 보고 검증하지 않았다. |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | BattleScene · Lv5 · 2회차 | 방어 엔트리 10(`PatternBlock(3, 4, 5)`) 전 노드 정타 | 성공(AllCorrect) 후 `OnEnemyKilled` 없음, 다음 공격 엔트리(`Pattern(4, 1)`)에서 처치 (D1) | **Pass** — 33.503 완료 후 처치 없음, 35.467 `Pattern(4, 1)` 완료에서 `ENEMY_KILLED` |
| TC-02 | 정상 | 2회차 | 방어 31·32·45 실패 후 다음 공격 | 방어 실패에도 적이 살아 있고 다음 공격 사슬에서 처치 | **Pass** — 45 실패(127.078) → 128.976 `Pattern(1, 4, 7)`에서 처치 |
| TC-03 | 회귀 | 3회차, 무대 인원 훅 | 곡 끝까지 진행, `ring.Count`·`spawnedTotal`·`stageRosterCount` 추적 | 총원 = 처치 수(57), 마지막 엔트리 처치 후 무대 0명 (D1, §11-6) | **Pass** — `stageRosterCount` 57 · `spawnedTotal` 57 · `ENEMY_KILLED` 57회(설치 4.078초, 첫 패턴부터 기록). 마지막 엔트리 `Combo_Attack_Combo_03` 완료(141.976)에서 마지막 적 처치, `ring.Count` 0 유지 → `SongSelectScene` 복귀. (`ring.Count`는 마지막 상대 배정 순간 139.970에 이미 0 — 교전 상대는 `ring` 밖에서 들고 있다) |
| TC-04 | 실패 | 에디터(정적) · Lv5/Lv20 드래프트를 리플렉션으로 구성 | 그대로 `ValidateForSave` / 방어 10(Lv20: 15)에 `killOnSuccess` 켜고 / 셋 켜고 | 그대로 = 통과, 켜면 **저장 중단** + 엔트리 번호 로그 (Step 3) | **Pass** — `True` / `False` "…10번" / `False` "…10, 31, 45번"(Lv20: 15 / 15, 25, 114) |
| TC-05 | 정상 | 같은 드래프트 | `SetAllKill(true)` | 방어 엔트리 전부 꺼짐 (Step 2) | **Pass** — 방어 처치 0, 공격 49개 전부 켜짐 |
| TC-06 | 경계 | 같은 드래프트 | `ApplyKillInterval(3)` | 공격 엔트리만 세어 N번째 (Step 2) | **Pass** — `…,9,13,…`(10 방어를 건너뛰고 셈) |
| TC-07 | 경계 | 같은 드래프트 | `ApplyChainLength(3)` | 공격만 세어 사슬 끝 처치, 방어 꺼짐 | **Pass** — 방어 0. (공격 49개라 마지막 엔트리 52가 처치가 아니게 되어 저장 ①-b에 걸린다 — 예전 `i % N`과 같은 성질, 이번 변경의 회귀 아님) |
| TC-08 | 경계 | 같은 드래프트 | `ApplyChainAt(8, 3)`(끝 = 방어 10) | 방어는 켜지지 않음 | **Pass** — 8~10 모두 꺼짐(사슬이 다음 공격 처치까지 이어짐, 관찰 O-3) |
| TC-09 | 경계 | 같은 드래프트 | `SetKillForPattern(방어 템플릿, true)` | 방어 켜지지 않음 | **Pass** |
| TC-10 | 정상 | 2회차 · 엔트리 10 | 정타 입력, 노드별 적 클립 | 키4 → `Attack_Combo_01_04_Anim`, 키5 → `MediumAttk1`, 마지막 키6 → `LightAttk1` (D2) | **Pass** |
| TC-11 | 정상 | 2회차 · 엔트리 10 | 입력 노드 적 임팩트 vs 플레이어 막기 임팩트 | 같은 순간 (`ResolveEnemy`) | **Pass** — 노드0 E 32.766 / P 32.793(1프레임), 노드1 E·P 33.225 동일 프레임 |
| TC-12 | 실패 | 2회차 · 엔트리 31 | 무입력(F3 상당) | 노드마다 대체 재생으로 편성 키 클립, 마지막은 결정타 + `OnPlayerHit` | **Pass** — 노드0 88.251 `Attack_Combo_01_04_Anim`, 노드1 88.751 `MediumAttk1`(배속 2.26 따라잡기, 임팩트 88.872), 마지막 `LightAttk1` 임팩트 89.258 = 앵커 89.230(+1프레임), `PLAYER_HIT` 89.258 |
| TC-13 | 실패 | 2회차 · 엔트리 32 | 변칙타(+1) 전 노드 | 적 클립 편성 키 기준, 마지막 실패 → 피격 | **Pass** — 노드0(키2→3 누름) `LightAttk2`, 마지막(키5→6 누름) 결정타 `MediumAttk1`(키6이면 LightAttk1), `PLAYER_HIT` 91.057. 노드0 E 90.764 / P 90.821(57ms 한 프레임 안) |
| TC-14 | 실패 | 3회차 · 엔트리 10 | **먼 변칙타**: 키4→8, 키5→9, 키6→1 | 적은 편성 키 클립(누른 키면 StrongAttk1·StrongAttk1·LightAttk2) | **Pass** — `Attack_Combo_01_04_Anim` / `MediumAttk1` / `LightAttk1`, `PLAYER_HIT` 30.178. 임팩트 E 29.278·P 29.314, E 29.870·P 29.903(각 1프레임) |
| TC-15 | 실패 | 2회차 · 엔트리 45 | 혼합: 노드0 변칙타, 노드1(마지막) 무입력 | 노드0 키 반응 `LightAttk2`, 마지막 결정타 `MediumAttk1` + 피격 | **Pass** — 127.078 `PLAYER_HIT`, 결정타 임팩트 127.078(앵커 127.073) |
| TC-16 | 정상 | 2회차 · 엔트리 10 | 마지막 노드 결정타 정렬 | 결정타 임팩트 = `Deadline + ImpactOffset` | **Pass** — `LightAttk1` 33.401 시작(배속 1.10), 33.604 히트스톱 프레임에 임팩트 근방(nT 0.256) 도달. 관찰 O-1 참고 |
| TC-17 | 회귀 | 2회차 | 공격 패턴 키 반응 | 정타·변칙타에 맞는 동작(GetHit_*/Block_Break) | **Pass** — 공격 노드마다 `GetHit_Left/Right`·`Block_Break`·`GetHit_Front1` |
| TC-18 | 회귀 | 2회차 | 콤보 패턴(`Combo_*`) | 노드마다 콤보 변주 클립, 처치 | **Pass** — `Attack_Combo_01_01~05` 등 순서대로, 마지막 노드 처치 |
| TC-19 | 회귀 | 2회차 | 연타 `PatternMash(Stage1Enemy, 24Hit)` | 타격마다 적 젖힘, 성공 | **Pass** — 25타, AllCorrect, 적 반응 매 타 |
| TC-20 | 회귀 | 에디터 | 방어 패턴 `StudioChecks.For(Action)` | 클립 있는 노드는 경고 없음 | **Pass**(경고 0). 경고 경로는 미실행 |
| TC-21 | 회귀 | 에디터 | EditMode 전체 테스트 | 전부 통과 | **Pass** 335/335 |
| TC-22 | 회귀 | Tutorial 씬(0.10/0.25) | 방어 드릴 | — | **미실행**(이번 범위는 BattleScene 채보 경로) |
| TC-23 | 정상 | Dreamer Lv20 플레이 | 방어 12개 | — | **미실행**(데이터·저장 검사만 확인, 플레이는 Lv5로 대체) |

## 버그

### BUG-1: 키 4 막기 변주의 적 클립이 박 라이브러리와 연결되지 않았다
- 심각도: Minor (Plan Step 8 미충족 · 런타임 동작은 정상)
- 재현율: 1/1 (데이터 고정)
- 환경: 에셋 `Assets/04. Datas/KeySlash/KeySlashSet.asset`, `Assets/04. Datas/BeatClips/BeatClipLibrary.asset`
- 재현 스텝:
  1. `Pattern Studio › 키 세트`에서 키 4의 `방어` 변주를 연다(또는 `KeySlashSet.asset` 175~185행).
  2. 적 클립 `Attack_Combo_01_04_Anim`의 `libraryEntryId`를 본다.
  3. `Pattern Studio › 박 라이브러리`에서 `Attack_Combo_01_04_Anim` 원소(`BeatClipLibrary.asset` 492~501행)의 마크를 본다.
- 기대 결과: 다른 8개 키처럼 라이브러리 원소 id가 들어 있다. 원소에 마크가 없으면 먼저 찍고 연결한다 (Plan D2 마지막 줄 · Step 8, CLAUDE.md §6-2).
- 실제 결과: `libraryEntryId`가 빈 문자열. 라이브러리 원소는 `duration 0 · impactTime 0 · beats 0`(마크 미작성). 적 클립 마크(0 / 0.414 / 0.126, beats 1)는 플레이어 키 6 베기 변주(역시 미연결)에서 복사된 값이다.
- 증거: 에디터 조회 결과 `key4 g0 enemy=Attack_Combo_01_04_Anim … impactTime=0.126 beats=1 libraryEntryId=`(나머지 키는 id 있음).
- 영향: 라이브러리에서 이 클립 마크를 고쳐도 키 4 방어 적 클립은 따라오지 않는다(동기화 대상 아님). 런타임 재생은 TC-10/12/14에서 정상.

### BUG-2: §6-1 문서가 방어 패턴 결정타를 아직 `EnemyAttack`이라고 쓴다
- 심각도: Trivial (문서)
- 재현율: 1/1
- 환경: `Assets/02. Scripts/Character/CLAUDE.md:37`
- 재현 스텝: 1. 위 파일 37행 "방어 패턴에서도 노드마다 반응한다"를 읽는다.
- 기대 결과: 노드별 적 동작이 노드 키의 막기 변주 적 클립(`GuardEnemyClip`)이고 마지막 노드 결정타도 그 키 클립, 없을 때만 `EnemyAttack`·적 합 칸으로 폴백한다고 적혀 있다 (Plan Step 10 "§6-1(방어 패턴 적 합)").
- 실제 결과: "적의 결정타는 그대로 `EnemyAttack`(임팩트 정렬)"이 그대로 남아 있다. 루트 `CLAUDE.md` §1-1에는 새 규칙이 들어가 있어 두 문서가 서로 다르다.
- 증거: `git diff`에 `Character/CLAUDE.md` 변경 없음.

## 관찰(버그 아님 · 의견)
- **O-1 (기존 동작, 의견)**: 방어를 **성공**하면 완료 순간(마지막 노드 입력 = 임팩트보다 `goodWindow` 이른 시각)에 `EnemyView.Resolve`가 넉백 스테이트로 크로스페이드를 건다(방어 패턴에 `EnemyHit` 리액션이 없어서). 실측: 33.503 완료 → 33.539부터 전이 시작, 33.636에 넉백 스테이트로 넘어감 — 적 칼은 임팩트(33.582) 근처까지만 가고 전이에 섞인다. 이번 변경 전 `EnemyAttack` 결정타에서도 같은 경로라 회귀는 아니다. 칼이 닿는 그림이 약하면 방어 패턴에 `EnemyHit`(임팩트 정렬 예약 경로)을 넣는 쪽을 검토할 만하다.
- **O-2 (데이터 성질)**: 키 4 `Attack_Combo_01_04_Anim`은 Start→Impact가 0.126초라 무입력 노드의 대체 재생(창이 닫힌 `NodeTime + 0.1` 이후 시작)에서 따라잡지 못하고 시작선이 잘린다 — 실측 노드0 88.251에 clipT 0.120부터 시작, 0.023초 뒤 임팩트. 즉 무입력 키4 노드는 와인드업이 거의 안 보인다(대체 재생 규칙 그대로). 키 5(`MediumAttk1`, 0.216초)는 배속 2.26으로 따라잡았다.
- **O-3**: `ApplyChainAt`의 끝이 방어 엔트리면 그 구간 전체가 처치 없이 다음 공격 처치까지 하나의 사슬로 이어진다(D1의 "방어는 언제나 끈다"대로). 저작자가 "여기서 끊기"를 기대했다면 놀랄 수 있다.
- **O-4**: 측정상 플레이어 막기 임팩트가 적 임팩트보다 0~1프레임 늦게 잡히는 경우가 있다(플레이어 클립이 입력 다음 프레임에 시작). 저 FPS 에디터 측정이고 1프레임 이내라 판정·정렬 오류로 보지 않았다.
- **O-5 (검증 환경)**: 자체 오토플레이가 에디터 프레임 히치(최대 0.7초)로 공격 노드 몇 개를 놓쳐 잔여 패턴이 4개 끼었다(2회차 완료 57회). 기능과 무관하다.

## 확인하지 못한 것
- 실제 키보드 F3/F4 입력(같은 함수 `DebugForceInput`/`DebugForceOffKey`와 `HandleKey`를 직접 호출해 대신했다).
- `PatternChartWindow` 행 HelpBox의 화면 표시, `StudioChecks` 경고가 실제로 뜨는 경로.
- Tutorial 씬, Dreamer Lv20 플레이, 다수 교전 방어 패턴(현재 데이터에 없음).
- `ChartPlayer.OnSongEnded`에 건 측정용 구독이 두 번 다 로그를 남기지 않았다(곡은 끝나 `SongSelectScene`으로 복귀했고 콘솔에 예외 없음). 측정 도구 쪽 문제로 보고 원인은 확인하지 않았다 — 종료 판정은 무대 인원·처치 수로 대신 확인했다.
- 콘솔의 `[EnemyView] 공격 클립이 배속 상한(2.5)에 걸려…` 경고(3회)는 시각상 상호 공격 패턴 `Pattern(0, 4, 8)`(적 `StrongAttk1`, 실측 배속 2.33) 구간으로 보이며, 방어 결정타의 실측 배속은 1.04~1.16이었다. 어느 호출이 경고를 냈는지 1:1로 대응시키지는 못했다.
