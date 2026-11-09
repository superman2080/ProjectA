# QA_PatternStudio

> 대상: `docs/PatternStudio/Plan_PatternStudio.md` (커밋 안 된 작업 트리, 2026-11-07)
> 환경: Unity 6000.3.11f1, `BattleScene`(perfect 0.05 / good 0.10), 오토플레이(`debugAutoPerfect` = 씬 값 true, F1 경로 `DebugForce`), Enter Play Mode 도메인 리로드 켜짐. 플레이 중 리컴파일 없음.
> 채보: ① `LinearHeleen … Dreamer … _Lv10`(디버그 채보, StageMode Loop) 원본 그대로 ② 같은 채보를 **메모리에서만** 복제해 엔트리를 바꾼 시험 채보 3종(아래 "시험 채보"). 에셋은 손대지 않았다(복제본은 `HideFlags.DontSave`, `GameSession.SelectedChart`로만 주입).
> 계측: `PlayerCombatMover.logDuelCurve`(플레이 중에만 켬) + eval로 붙인 프로브(`OnDuelScheduled`·`OnKeySlash` 구독, `Application.onBeforeRender`에서 매 프레임 표본). 원시 로그: `C:\Users\tw.kim\AppData\Local\Temp\claude\C--Unity-KatanaRush-BeatOverdrive\dab24a46-c947-403e-910e-93988657b367\scratchpad\run1.log` 및 `Editor.log`의 `[QAProbe2]`~`[QAProbe5]`.

## ⚠ 먼저 읽을 것 — QA 중 생긴 부작용 1건

- 에디터 유닛테스트(`run_tests`, editor 모드)를 돌렸을 때 Test Runner가 열린 씬을 저장해 **`Assets/01. Scenes/BattleScene.unity`가 디스크에 저장됐다.** 차이는 한 줄이다 — `EnemyDirector`에 새 직렬화 필드 `defaultDuelGap: 1.5`(코드 기본값과 같아 동작 차이 없음). QA 규칙상 씬을 저장하면 안 되므로 되돌리려 했지만 `git checkout`이 권한 정책에 막혔다. **필요하면 `git checkout -- "Assets/01. Scenes/BattleScene.unity"`로 되돌려 주세요.** 그대로 둬도 기능 영향은 없다(구현이 어차피 그 필드를 씬에 넣게 된다).
- 그 테스트 실행은 660초 타임아웃으로 끝났고 결과를 얻지 못했다. 그 뒤로 MCP 파이프라인(`127.0.0.1:7801`)이 응답하지 않아 **에디터 UI 검증(Part B·C 창 조작, 툴 회귀)은 실행하지 못했다.** 해당 항목은 정적 검토로만 판정하고 "미실행"으로 적었다.
- 시작 시 열려 있던 `KeySlashTest.unity`(dirty 표시)를 닫고 `BattleScene`을 열었다. 닫기 전에 사본을 `Temp/QA_KeySlashTest_backup.unity`로 저장해 디스크 원본과 비교했고 **내용 차이는 0줄**이었다(잃은 편집 없음).

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| A-0 기본 간격 1.5m | 완료 | `EnemyDirector.cs:32-36`(`defaultDuelGap`), `:1752-1758`(`DuelDistanceOf`), `:1460`(standby). `DuelBaseDistance()` 삭제 확인. 플레이: 커브 없는 `Pattern(2, 4, 6)` 임팩트 간격 1.50m |
| A-1 판정 대상 임팩트 공개 | 범위 변경(구현 메모대로 생략) | 대체 경로 `PlayerCombatMover.UsesWorldClock` `PlayerCombatMover.cs:243-246` |
| A-2 세 번째 시계 | 완료 | `PlayerCombatMover.cs:254, 315-319`. 플레이: 인수인계 72건 전부 `차단 gate 0` |
| A-3 히트스톱 시계 정지 | 완료 | `PlayerCombatMover.cs:317`, `CharacterActionPlayer.cs:317`(`IsHitStopped`). 플레이: 히트스톱 프레임 이동량 최대 0.020m(아래 TC-07) |
| A-4 인수인계 보류 | 완료 | `PlayerCombatMover.cs:147-157`. 로그에 `보류 해제` 다수 |
| A-5 마지막 키 베기 바닥 | 완료(정적) | `CharacterActionPlayer.cs:1171-1173, 1641` |
| A-6 도착 마감(D3) | 완료, 구멍 1건 | `EnemyDirector.cs:2005-2009`. 플레이: `Attacker.Player` 패턴 전부 첫 노드 전 도착. 정적으로 BUG-2 |
| A-7 교전 배치 원점 | 완료(정적) | `EnemyDirector.cs:2174-2185`. 다수 교전 적 위치는 계측하지 않았다 |
| A-8 콤보 특별 처치(D2) | 완료 | `EnemyDirector.cs:466, 2362, 2389, 2398, 2437, 2694`, `CharacterActionPlayer.cs:1090-1092`. 플레이: TC-12~15 |
| A-9 검증 | 이번 QA로 수행 | 본 문서 |
| B-1 창 골격 | 완료(정적 + 스크린샷) | `Studio/Editor/PatternStudioWindow.cs`. 머리줄의 "플레이어 ▼ 적 ▼ 간격"은 없음(B-5 부분 구현 메모와 같은 사유) |
| B-2 패널 이전 | 완료(정적) | 8개 `: StudioPanel`, 옛 `[MenuItem]` 0개(남은 `Tools/` 메뉴는 `Tools/Pattern Studio`·`Pattern Chart Migration`뿐) |
| B-3 선택 공유 | 완료(정적) | `PatternStudioWindow.cs` `Select`/`SetPattern`/`DrawPanel` |
| B-4 점검 목록 | 불일치 | `StudioChecks.cs` — Plan B-3 표의 3개 규칙이 빠졌거나 다르다(BUG-4) |
| B-5 겹치는 UI | 부분(Plan에 명시) | `ClipMarkEditor.cs`. 프리팹 선택 통합 안 함 |
| B-6 저장 검사 | 완료(정적) | `PatternActionEditorWindow.cs:2542-2564`(높이 커브·`OffsetsSynced`) |
| C-1~C-4, C-6, C-7 | 완료(정적) | `PatternActionEditorWindow.cs:617-672`(`ComboInfo`/`PlaceComboPair`), `CurveDriveStart` 콤보 분기, `ScrubTime` 오버라이드(동작·이펙트) |
| C-5 콤보 절단 | 완료(정적), 경계 1건 | `ComboCutPanel.cs`, `KeySlashToolWindow.BakeCuts`. BUG-5 |
| D-1, D-2 | 완료, 잔재 1건 | CLAUDE.md §17·§11-9 갱신. 648줄에 삭제된 `DuelBaseDistance()` 언급이 남음(BUG-6) |
| 범위 밖 변경 | 없음 | 툴 툴팁·문자열의 메뉴 경로 치환은 D-2 범위 |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 채보 ①, 오토플레이 | 곡을 돌리며 `[DuelCurve] … 인수인계` 줄 수집 | 커브 있는 공격 패턴의 커브가 구동(`구동 N F`, gate 0) (A-2) | **Pass** — 72건 전부 `gate 0 / NaN 0`. 예: `Pattern(7, 4) 구동 62F, gap 1.00~2.00m`, `Pattern(4, 3, 1, 5, 7) gap -5.01~5.03m` |
| TC-02 | 정상 | 채보 ① | `Pattern(7, 4)`(높이 커브 포함) 구간 확인 | 거리·높이 커브 구동, 임팩트 간격 = 커브 t=0 값 1.0m | **Pass** — 임팩트 프레임에 계획 적 위치까지 1.00m(`[QAProbe2] Pattern(7, 4) atImpact gapToPlannedEnemy=1.00m`), 구동 37~99F |
| TC-03 | 정상 | 시험 채보 A 엔트리 2 = `Combo_LightAttk` 복제 + 거리 커브 (-0.5, 2.5)(0, 1.0) + 높이 커브 | 오토플레이 | 콤보도 월드 시계로 구동, 임팩트 1.0m | **Pass** — `QA_Combo_LightAttk 구동 180F, gate 0`, `atImpact gap 1.00m`, `playingImpact=NaN pendingImpact=NaN`(결정타 예약 없음) |
| TC-04 | 경계 | 커브 없는 공격 패턴 | 임팩트 순간 간격 | 1.5m (A-0) | **Pass** — `Pattern(2, 4, 6)`·`Pattern(7, 4, 1)` 1.50m. 콤보 `Combo_MediumAttk`(커브 없음)는 같은 적 연속이라 임팩트 계측 전에 다음 계획이 와서 값 미수집 |
| TC-05 | 경계 | `PatternMash(Stage1Enemy, 20Hit)`(offset 1.5) | `EnemyDirector.DuelDistanceOf` 계산 | 3.0m(의도) | **미실행** — 플레이에서는 다음 계획이 먼저 와 임팩트 값 미수집, 리플렉션 호출 시점엔 씬이 바뀌어 실패. 정적: `DuelGapAt(rel, 1.5)` + offset 1.5 = 3.0 |
| TC-06 | 정상 | 채보 ①·시험 채보 | 계획 시각·실제 도착(`moving` false 전환)·첫 노드 비교 | `Attacker.Player` 패턴은 첫 노드 전에 선다 (D3) | **Pass** — 공격 패턴 전부 `late ≤ +0.013s`(1프레임 이내). 예외 하나: 다수 교전 콤보 `late=+0.065s`(아래 관찰 O-3) |
| TC-07 | 회귀 | 히트스톱 발생 패턴 | 히트스톱 프레임마다 플레이어 이동량 | 미끄러짐 없음 (A-3) | **Pass** — 대부분 0.000m. 최대 0.020m(`Pattern(6, 7, 3, 4)`, 결정타 헤드 시계 경로), 0.005m, 0.003m — 1프레임 경계 수준 |
| TC-08 | 회귀 | 시험 채보 A 엔트리 11 = `Combo_StrongAttk` 복제, 커브 끝 키 -1.0, `killOnSuccess=false` → 엔트리 12 같은 적 | 다음 계획의 축 확인 | 축이 뒤집혀 되돌아 관통하지 않음 (§11-9) | **Pass** — 다음 `Pattern(4, 3, 1, 5, 7)` `sameOpp=True`, 계획 시점 `axialStart=-0.77`(새 축 기준 플레이어가 이미 적 뒤 = 축 뒤집힘). 이동은 관통 방향으로 이어감(§11-2 의도). 관찰 O-1 참고 |
| TC-09 | 회귀 | 채보 ① 엔트리 12 `Pattern(4, 3, 1, 5, 7)`(끝 -5, 처치) | 다음 패턴 | 새 적이라 축 재파생, 관통 없음 | **Pass** — 다음 `PatternBlock(1, 4)` 이동 중 상대와 최소 1.04m |
| TC-10 | 실패 | 특별 처치 사슬이 변칙타로 깨진 뒤의 공격 엔트리 | F4로 변칙타 후 다음 엔트리 도착 | 첫 노드 전 도착 | **미실행**(정적으로 BUG-2) |
| TC-11 | 정상 | 방어 패턴 | 도착 | D3 범위 밖 | 관찰 — `PatternBlock` 도착이 첫 노드보다 0.20~0.62s 늦음(기존 동작, 이번 변경 범위 밖) |
| TC-12 | 정상 | 시험 채보 C 엔트리 0 = `Combo_Attack_Combo_02_01_Anim` 복제, `engageOffsets` 2명, `finisher=true`, 마지막 변주 `enemyClip=GetHit_Front1`·`bladePlanes=Pattern(6, 1, 8)의 면` | 오토플레이 | 노드마다 교전 적 **전원** 반응 (D2) | **Pass** — 노드 0·1 키 입력 프레임에 두 적 모두 `atkClip=Block_Break`, `reactionUntil` 갱신(7.10 → 7.54) |
| TC-13 | 정상 | TC-12와 같음 | 마지막 노드 | 전원이 콤보 마지막 변주의 사망 클립·절단면으로 갈라짐 | **Pass** — 두 적 모두 `deathClip=GetHit_Front1`, `set=Stage1Enemy_Pattern(6_1_8)` (같은 프레임 t=7.311) |
| TC-14 | 정상 | TC-12와 같음 | 키 입력 순간 플레이어 예약 | `PlayerAttack` 결정타 예약 없음 | **Pass** — 모든 노드에서 `apPending=NaN apPlaying=NaN` |
| TC-15 | 회귀 | TC-12와 같음 | 적 견제 예약 | 견제 없음 | **Pass** — `pendAtk=False feint=False` 유지 |
| TC-16 | 정상 | 같은 다수 교전 콤보, `finisher=false` | 오토플레이 | 전원 처치, 콤보 면 | **Pass** — 두 적 `GetHit_Front1`·`Pattern(6_1_8)` |
| TC-17 | 경계 | 단일 콤보 `Combo_LightAttk` 복제, `finisher=true`, 변주에 적 클립 없음(실제 에셋 상태) | 오토플레이 | 노드마다 기본 반응, 처치 | **Pass**(폴백대로) — 노드 0~2 `Block_Break`, 처치 시 사망 클립 없음(`DeathSlot_Placeholder`). 관찰 O-2 |
| TC-18 | 정상 | Pattern Studio 창 | 10페이지 전부 열기 · 콘솔 에러 | 에러 없음 | **미실행**(파이프라인 정지). 스크린샷 1장: 창이 `4 절단` 페이지·`Combo_Attack_Combo_01`로 떠 있고 사이드바 `3 동작 (6)`·`4 절단 (1)`·`5 이펙트 (1)`·`6 채보 배치 (1)` 표시 — 규칙과 일치(노드 5개 적 클립 없음 + 커브 없음 = 6) |
| TC-19 | 정상 | 동작 페이지 + 콤보 | 노드 선택기·짝·t=0 임팩트 | Plan C-1~C-3 | **미실행**. 정적: 마지막 노드는 `Deadline = -ImpactOffset`이라 임팩트 t=0 (`PatternActionEditorWindow.cs:621-623`) |
| TC-20 | 정상 | 동작 페이지 Apply | 콤보 적 클립 저장 · Impact=트림 시작이면 0 | Plan C-7 | **미실행**. 정적: `:681-683` |
| TC-21 | 정상 | 4 절단 굽기 | 굽기 경로 | Plan C-5 | **미실행**. 정적 BUG-5 |
| TC-22 | 정상 | 동작 ↔ 이펙트 이동 | 스크럽 t 승계 | Plan C-6 | **미실행**. 정적: `Select`가 떠나는 패널의 `ScrubTime`을 `SharedScrubTime`으로 넘김 |
| TC-23 | 회귀 | 동작 페이지 | 높이 커브·배치만 고친 뒤 패턴 변경 | 저장 확인 대화상자 | **미실행**. 정적 Pass(`IsSynced`) |
| TC-24 | 회귀 | 이전된 툴 8종 | 열기 · 주 경로 | 예전과 동일 | **미실행**. 정적: `ClipMarkEditor` 라벨이 예전 문자열과 같게 조립됨(키 세트 `Mark 적 Start` 등) |
| TC-25 | 회귀 | 유닛테스트 asmdef | editor 모드 전체 | 전부 Pass | **미실행**(322개 실행 중 타임아웃, 결과 없음) |

## 버그

### BUG-1: (해당 없음 — 번호 예약) 
- 런타임 A-9 범위에서 Plan 규칙을 어기는 재현 버그는 찾지 못했다.

### BUG-2: 특별 처치 사슬이 깨진 엔트리는 D3 도착 마감을 받지 못한다
- 심각도: Minor (정적 분석, 재현 안 함)
- 재현율: 0/0 (미실행)
- 환경: 정적 분석. 재현 시 `BattleScene`, `EnemyCue.finisher=true` 엔트리가 사슬 둘째 이상이고 `PlayerAttack`이 있는 패턴
- 재현 스텝(추정): 1. 사슬(`killOnSuccess=false` → `true`) 마지막 엔트리에 `finisher=true`를 켠 채보를 쓴다. 2. 사슬 첫 엔트리에서 F4로 변칙타를 낸다(`chainAllMatched=false`). 3. 마지막 엔트리의 플레이어 도착 시각을 첫 노드 시각과 비교한다.
- 기대 결과: 결정타가 예약되지 않는 공격 패턴이므로 첫 노드 전에 도착(Plan D3, A-6).
- 실제 결과(추정): `EnemyDirector.cs:2007-2009`의 조건이 `r.cue.finisher`만 보고 클램프를 건너뛴다. 실제 결정타 예약은 `finisher && chainAllMatched`(`:2056`, `CharacterActionPlayer.cs:1086-1087`)라 이 경우 예약이 없는데, 도착 마감은 `ResolveFinalStart`(결정타 와인드업 시작, 첫 노드보다 늦음)가 정한다 → 첫 노드 키 베기를 달리면서 칠 수 있다.
- 증거: 위 두 줄의 조건 차이.
- 추정 원인: 조건을 `r.finisherSolo` 기준(그 값은 같은 함수 뒤에서 계산됨)으로 맞추지 않았다. 추측이다.

### BUG-3: (해당 없음 — 번호 예약)

### BUG-4: 점검 규칙이 Plan B-3 표와 다르다
- 심각도: Minor
- 재현율: 정적 1/1
- 환경: `StudioChecks.cs`
- 재현 스텝: 1. Pattern Studio에서 거리 커브 첫 키가 첫 노드보다 늦은 패턴을 고른다. 2. `3 동작` 점검 목록을 본다.
- 기대 결과(Plan B-3): 3단계 "커브 첫 키가 첫 노드보다 늦음", 4단계 "평면이 굽힌 세트와 안 맞음(`SliceMatch`)", 5단계 "결과 조건 큐가 마지막 노드보다 이름".
- 실제 결과: 3단계는 커브 없음·적 클립 없음만, 4단계는 면 없음만, 5단계는 "큐가 하나도 없음"을 점검한다(`StudioChecks.cs:95-133`). 앞의 셋은 없다.
- 증거: `StudioChecks.Action`/`Cut`/`Effect`.
- 추정 원인: 확인 안 함.

### BUG-5: 콤보 노드의 Impact를 트림 시작에 찍으면 4 절단이 굽기를 막는다
- 심각도: Trivial
- 재현율: 정적 1/1
- 환경: `PatternActionEditorWindow.cs:681-683`, `ComboCutPanel.cs:97`
- 재현 스텝: 1. `3 동작`에서 콤보 마지막 노드의 Impact를 Start와 같은 값으로 찍고 Apply. 2. `4 절단`으로 간다.
- 기대 결과: 런타임은 Impact 0을 트림 시작으로 읽으므로(`KeySlashPlayback.cs:54`) 굽기 포즈도 트림 시작이어야 한다.
- 실제 결과: Apply가 0으로 저장하고(C-7 의도), 절단 패널은 `ImpactTime <= 0`을 "Impact가 없습니다"로 막는다.
- 증거: 두 줄의 조건.

### BUG-6: CLAUDE.md §11-9 저작 줄에 삭제된 `DuelBaseDistance()`가 남아 있다
- 심각도: Trivial
- 환경: `CLAUDE.md:648`, 코드 주석 `EnemyDirector.cs:785`, `EngageSlots.cs:15`, `PatternChartWindow.Loop.cs:592`
- 기대 결과: 기준 거리 출처는 `DefaultDuelGap`(D-2, CLAUDE.md:643 자신이 그렇게 적었다).
- 실제 결과: 648줄은 "씬 `EnemyDirector.DuelBaseDistance()`에서 자동으로 읽고"라고 적혀 있다.

## 관찰(버그로 분류하지 않음)

- **O-1 (의견)** 축이 뒤집힌 다음 패턴의 첫 키가 크면 출발 상한 이동이 매우 빠르다 — TC-08에서 `출발(상한) 창 0.147s, 거리 4.58m`(약 31 m/s, 커브 꼬리 구동 중 잘림 0.285s). 시험 채보는 내가 조합한 것이고, 원본 채보에서도 상한 출발 이동 13~22 m/s가 여러 건 있다(`Pattern(6, 5, 0, 7, 2)` 2.27m/0.103s 등). D3가 도착 마감을 첫 노드로 당겨 이런 상한 출발이 늘었는지는 **기준선(변경 전 실행)이 없어 확인하지 못했다.** E-1의 "커브 있는 공격 패턴 8개 화면 변화"는 육안 확인을 권한다.
- **O-2** 현존 콤보 9개 모두 변주에 적 클립이 없고 패턴 `EnemyDeath`도 없다 → 처치될 때 사망 클립 없이 마지막 노드 반응 자세에서 갈라진다(TC-17). 스펙상 폴백 그대로다. 다만 `3 동작` 점검 문구 "기본 반응(맞는 동작)이 나옵니다"는 마지막 노드에는 맞지 않는다(마지막 노드는 사망 클립 자리).
- **O-3** 다수 교전 콤보에서 첫 노드보다 0.065s(약 4프레임) 늦게 섰다(계획 마감은 첫 노드와 같았다). 단일 교전은 1프레임 이내였다. 회수 1/1이라 재현율을 말할 수 없다.
- **O-4** 현재 콤보 에셋 중 거리 커브·다수 교전·채보 사용처가 있는 것이 0개라, 콤보 관련 검증은 전부 메모리 복제본으로 했다. 실제 콤보 에셋에 저작한 뒤 한 번 더 확인할 것을 권한다.
- **O-5** 패널이 각자 `OnEnable`에서 `EditorApplication.update`를 구독하므로(`SlashPathWindow`·`BeatClipToolWindow`·`KeySlashToolWindow`·`PatternEffectWindow`·`PatternActionEditorWindow`), 한 번 열린 패널은 다른 페이지를 보는 동안에도 틱이 돈다(예전에는 창을 닫으면 멈췄다). 성능 영향은 측정하지 않았다.

## 확인하지 못한 것
- Part B·C 창 조작 전부(TC-18~24), 툴 8종 회귀, 유닛테스트(TC-25) — MCP 파이프라인 정지.
- A-7 교전 배치 위치 실측, A-5 바닥이 실제로 출발을 막는 장면, 연타 3.0m 실측(TC-05), 변칙타 경로(TC-10).
