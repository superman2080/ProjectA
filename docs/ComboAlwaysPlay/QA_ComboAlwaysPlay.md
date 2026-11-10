# QA_ComboAlwaysPlay

검증일: 2026-11-11 · 대상: `Plan_ComboAlwaysPlay.md` Step 1~10 · 환경: Unity 6000.3.11f1, 에디터 플레이

## 검증 환경 (공통)
- 씬: **BattleScene**(판정 창 `perfectWindow` 0.05 / `goodWindow` 0.10). 편집 중이던 `KeySlashTest`(미저장 변경 있음)를 닫지 않으려고 플레이 진입 후 `EditorSceneManager.LoadSceneInPlayMode(BattleScene, Single)`로 올렸다. 정지 후 `KeySlashTest`의 dirty 상태가 그대로 남아 있음을 확인했다.
- 채보: 메모리 전용 `SongChart`(Lv10 Dreamer 사본, BPM 150)를 `GameSession.SelectedChart`에 꽂았다. 엔트리마다 노드 간격 0.4초(1박), 엔트리 간격 4~5초, `killOnSuccess` 켜짐. `StageModeOverride = Linear`(잔여 삽입이 뒤 엔트리 시각을 밀지 않게).
- 디버그: `debugInputEnabled = true`, **`debugAutoPerfect = false`**(BattleScene 직렬화 값이 켜져 있어 1회차는 오토플레이가 모든 입력을 선점했다 — 그 회차는 기준선으로만 썼다). 3회차는 `DodgeDirector`를 런타임에 껐다(기습 피격이 콤보 클립을 끊어 관찰을 오염시켰다).
- 입력 구동: `Application.onBeforeRender`에 붙인 람다가 프레임마다 판정 대상의 `ExpectedTime`을 보고 `DebugForceInput`(F1)·`DebugForceOffKey`(F4)·`HandleKey`(리플렉션)를 불렀다. 관찰: 플레이어 Animator 공격 레이어의 현재 클립·클립 시각, 교전 적 Animator 0번 레이어 클립, `keySlashImpactFloor`, `OnKeySlash`/`OnComboNodeCue`/`OnNodeJudged`/`OnPatternComplete`/`OnHealthChanged`/`OnEnemyBurst` 시각(`Time.time`).
- ⚠ 하네스 특성: onBeforeRender는 `PatternHandler.Update` 뒤라, "정시(et 이상)" 입력은 같은 프레임에 예정 시작이 먼저 나간 뒤 들어간다(= 늦은 입력 경로). "이른 입력"은 et − 0.04초에 넣었다.
- 리컴파일: 플레이 중 없음. 테스트용으로 켠 `comboPlaysAlways`(LightAttk·StrongAttk)는 정지 후 false로 되돌렸고 에셋은 저장하지 않았다(`grep "comboPlaysAlways: 1"` 결과 0건, `IsDirty` false).
- 로그 원본: `C:\Users\tw.kim\AppData\Local\Temp\claude\4086480107d48d44\00e11d31-7cfa-46cf-a98c-c3f5c5ac7571\scratchpad\run2.log`, `run3.log`

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 `comboPlaysAlways` + `ComboPlaysAlways` + OnValidate 경고 | 완료 | `Pattern.cs:147`, `:522`(= 플래그 && HasCombo), `:552`(Editor 접근자), `:631-632`(경고). 경고 문구는 eval로 실제 출력 확인 |
| 2 `KeySlashKind.Scheduled` · `Animates` · `Resolve` · 정렬 조건 | 완료 | `KeySlashInfo.cs:22`(enum 끝), `:64`·`:82`(기본 true), `KeySlashSet.cs:114-116`, `KeySlashPlayback.cs:60` |
| 3 `PatternHandler` 커서·예정 시작·이벤트·Animates | 완료 | `ActivePattern.cs:99` `NextComboNode`, `PatternHandler.cs:290` 이벤트, `:331`(`EmitFallbackCues` 다음·`SkipMissedNodes`/만료 앞), `:844-859` `EmitComboNodeCues`, `:583-584`(헛손질), `:611-619`(늦은 입력) |
| 4 `CharacterActionPlayer` | 완료 | `CharacterActionPlayer.cs:507`·`:524` 구독/해제, `:1765` `!Animates` 무시, `:1781` 마지막 노드 바닥에 Scheduled 포함 |
| 5 `EnemyDirector` | 완료 | `EnemyDirector.cs:985`·`:1000`, `:2365`(취소를 Animates로), `:2367-2380`(Scheduled 기록·lastNodeLanded 미설정·반응은 Animates일 때만), `:2399-2401`(Scheduled는 변주 적 클립만) |
| 6 `PatternEffectDirector` | 완료 | `PatternEffectDirector.cs:191`·`:211`, `:395` `!Animates` 조기 반환. Scheduled는 `nodeImpacts.Clear()` 후 `!Lands`로 반환(예약 취소만, 신규 없음 — 주석 `:191`과 일치) |
| 7 `HitShowTime` HasCombo → 임팩트 | 완료 | `EnemyDirector.cs:661` |
| 8 `3 동작` 토글 | 완료 | `PatternActionEditorWindow.cs:562-575`(Undo·SetDirty 포함). GUI 조작은 미실행(코드 확인만) |
| 9 검증 | 완료(구현자 eval) | 본 QA에서 플레이로 재확인(아래 TC) |
| 10 문서 | 완료 | `CLAUDE.md:167`, `docs/!Guides/Guide_ComboPattern.md:43-` |
| 범위 밖 | 판단 보류 | 같은 파일들에 `ComboAllCuts`(`allMatched`·`ComboAllPlanesFor`·`ResolveDeathSet`)·`KeySlashTestBench`·`BeatClipToolWindow` 등 다른 작업의 미커밋 변경이 섞여 있다. 이 Plan의 변경으로 보지 않았다 |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | LightAttk(6,4,3,8) 플래그 켬 | 무입력 | 노드마다 et에 `ComboCue Scheduled` 1회, LightAttk1→4 순서대로 1회씩(D3) | **Pass** — 16.470/16.865/17.269/17.670 신호, 클립 1→4 각 1회 |
| TC-02 | 정상 | TC-01 | 무입력, 마지막 노드 | 임팩트 바닥 = Deadline + ImpactOffset(D3) | **Pass** — floor 17.757 = Deadline 17.757(+0) |
| TC-03 | 경계 | StrongAttk(2,9,1,2) 플래그 켬, ImpactOffset 0.86 | 무입력 | 마지막 노드 floor = Deadline + 0.86 | **Pass** — Deadline 20.915, floor 21.775 |
| TC-04 | 정상 | TC-01 | 노드마다 F4(et 직후) | 콤보 클립 그대로, 일반 베기 안 나감, 이중 재생 없음 | **Pass** — OffKey 4건 모두 `Animates=False`, 클립 LightAttk1→4 1회씩 |
| TC-05 | 정상 | TC-01 | 노드마다 F1 + 다음 노드 0.2초 전 헛손질(키 1) | 헛손질이 클립을 안 끊음(D5) | **Pass** — Whiff 3건 `Animates=False`, 그 프레임 클립 변화 없음 |
| TC-06 | 정상 | TC-01 | 노드마다 et + 0.07에 정답 키(Good) | 예정 시작 후 늦은 입력은 다시 안 튼다(D3), 판정·처치는 들어감 | **Pass** — Good 4건 `Animates=False`, 재시작 없음, Killed·Burst 발생 |
| TC-07 | 정상 | TC-01 | 노드 0·3 이른 F1, 노드 1 무입력, 노드 2 이른 F4 | 이른 입력은 그 순간 시작, 해당 노드 Scheduled 없음, 무입력 노드만 Scheduled | **Pass** — 입력 노드 `Animates=True`, Scheduled는 노드 1만 |
| TC-08 | 정상 | TC-07 | 체력 | 노드 피해가 마지막 임팩트에 한 번에(D7) | **Pass** — `HP 3/8 Hit` 15.919(임팩트 15.905 + 1프레임) 1건. 피해 2+1+2=5 일치 |
| TC-09 | 정상 | TC-04 | 체력 | 변칙타 4×1 = 4, 임팩트에 1건 | **Pass** — `HP 4/8 Hit` 21.805(임팩트 21.785) |
| TC-10 | 정상 | StrongAttk 플래그 켬 | 이른 F1 4회 | 정타 경로 회귀 없음, 처치 | **Pass** — floor 26.763 = 25.903+0.86, `HP 0/8 Hit` 26.780, Burst 26.864 |
| TC-11 | 회귀 | MediumAttk(5,5,7) 플래그 **끔** | 노드마다 F4 | ComboCue 없음, 변칙타 = 키 일반 베기, `Animates=True` | **Pass** — Attack_Combo_01_04_Anim(키6)·StrongAttk2(키8), 적 Block_Break |
| TC-12 | 회귀 | TC-11 | 체력 | HasCombo면 플래그 무관하게 임팩트 1건(D7) | **Pass** — `HP 3/6 Hit` 33.357(임팩트 33.348) |
| TC-13 | 회귀 | 플래그 켬/끔, 오토플레이(1회차) | 오토플레이 | 정타 경로 기존과 동일 | **Pass** — 오토 입력이 `ProcessDebugInput`(Update 맨 앞)에서 먼저 들어가 `Animates=True`, ComboCue 미발행 |
| TC-14 | 실패 | 콤보 아닌 패턴(Pattern(1,4,7) 사본) | 플래그 켜고 OnValidate | 경고, `ComboPlaysAlways` false | **Pass** |
| TC-15 | 정상 | TC-01 | 적 반응 | 예정 시작 노드에서 변주 적 클립만(D6) | **Pass** — 비마지막 노드마다 GetHit_Right(LightAttk 변주 적 클립), Block_Break(세트 기본)은 안 나옴 |
| TC-16 | 정상 | TC-01 | 무입력 마지막 노드 | `lastNodeLanded` 미설정 → 처치 없음 | **Pass** — Killed/Burst 없음, Complete allCorrect=False |
| TC-17 | 정상 | 노드 임팩트 이펙트 | `NodeImpact` 큐 발사 | 이른 입력은 예약, Animates=false·Scheduled는 신규 예약 없음 | **미실행** — 테스트 패턴에 NodeImpact 큐가 없어 관찰 불가. 코드 확인만 |
| TC-18 | 정상 | `3 동작` 토글 | 토글 조작·Undo | 값 저장·Undo | **미실행**(GUI 미조작, 코드 확인만) |
| TC-19 | 회귀 | 유닛테스트 | `run_tests`(editor) | 전부 통과 | **미실행** — 300초 타임아웃, 결과 미수신 |

## 버그
Critical / Major 없음. Plan 규칙을 어기는 동작은 재현되지 않았다. 아래는 관찰 사항이다.

### OBS-1 (의견): 예정 시작이 "정시 직후" 입력까지 늦은 입력으로 만든다
- 분류: 의견(Plan의 알려진 한계 1번과 같은 원인 — 범위가 문서 표현보다 넓다)
- 재현율: 4/4(TC-04·05·06 하네스 모든 입력)
- 환경: BattleScene, flag 켠 LightAttk
- 재현 스텝: 1. 플래그 켠 콤보를 판정 대상으로 둔다. 2. `ExpectedTime`을 넘긴 첫 프레임 이후(Perfect 창 안, 예: +0.01초)에 정답 키를 누른다.
- 실제 결과: 그 프레임 `Update`에서 `OnComboNodeCue`가 먼저 나가 입력이 `Animates=false`가 된다(로그 24.454: ComboCue → Matched anim=False). 그 Perfect는 노드 임팩트 이펙트가 안 나고, 세트 기본 맞는 동작도 안 나간다.
- 의견: 한계 문서는 "예정 시작 뒤의 늦은 정타"라고만 적었지만, 실제로는 **Perfect 창의 늦은 쪽 절반 전체**가 해당한다. 노드 임팩트 이펙트를 쓰는 콤보에 이 플래그를 켜면 정타의 상당수에서 이펙트가 빠진다. 문서에 범위를 밝히거나, 예정 시작 프레임 안의 입력은 이펙트를 걸어 주는 쪽을 검토할 만하다.

### OBS-2 (의견): 무입력 노드에서 적이 "맞는" 클립을 재생한다
- 재현: TC-01, TC-15. LightAttk 변주의 적 클립이 GetHit_Right라 무입력 노드에서도 적이 맞는 동작을 하는데 체력은 안 깎인다.
- 근거: D6대로다(변주에 적 클립이 있으면 튼다). 짝 안무가 "맞는 동작"인 콤보에 플래그를 켜면 맞은 것처럼 보이는 점은 저작 가이드에 한 줄 있으면 좋겠다.

### OBS-3 (기존 동작·범위 밖): 무입력 마지막 노드에서 적의 막기가 칼보다 먼저 나온다
- 재현: TC-03. StrongAttk(ImpactOffset 0.86) 무입력 → 적이 `Deadline`(20.925)에 Block_GetHit_Right로 바뀌고, 플레이어 StrongAttk4의 칼은 21.775에 닿는다(0.85초 차).
- 원인: 실패 반응이 `Deadline`에 크로스페이드되는 기존 `EnemyView.Resolve` 경로다. 이 Plan이 만든 것은 아니다. 다만 플래그를 켜면 무입력에서도 플레이어가 반드시 휘둘러서 이 어긋남이 더 자주 보인다. D8(범위 밖)과 같은 부류로 기록만 한다.

### OBS-4 (환경·범위 밖): 기습 피격이 콤보 클립을 끊는다
- 2회차(DodgeDirector 켬, 오토플레이 끔)에서 `PlayerHit` → `Katana@Hit` 클립이 LightAttk3 도중 끼어들었다(21.486, 29.483, 37.493). 기습 회피를 실패하면 나는 기존 동작이며 이 기능과 무관하다. 3회차는 DodgeDirector를 끄고 다시 쟀다.
