# QA_NodeImpactEffect

> 대상: `Plan_NodeImpactEffect.md` (근거 `Research_NodeImpactEffect.md`) · 검증일 2026-11-09 · Unity 6000.3.11f1
> 환경: **BattleScene**(판정 창 `perfectWindow` 0.05 / `goodWindow` 0.10, `handoverIgnoreDuration` 0.08, `judgeGraceDuration` 0), 채보 `debugChart` = `Dreamer … _Lv10`(BPM 150, 89엔트리, `StageMode.Loop`), 디버그 입력 마스터 켜짐 · 오토플레이 켜짐.
> 열린 씬이 `KeySlashTest.unity`(저장 안 된 변경 있음)여서 씬을 바꾸지 않고 `EditorSceneManager.playModeStartScene = BattleScene`으로 플레이했다. 끝난 뒤 `null`로 되돌렸고 **씬·에셋·코드는 저장·수정하지 않았다**(검증 대상 패턴은 플레이 중 `Instantiate` 사본만 썼다).

## 측정 방법

- 플레이 직후 eval로 `ChartPlayer`의 런타임 커서(`ordered[i].entry`)를 **패턴 사본을 가리키는 새 `SongChartEntry`**로 바꿨다(원본 채보·패턴 에셋은 안 건드림). 사본마다 아래 큐를 더했다. 프리팹은 `VFX_StrawSplash`를 플레이 중에 이름만 바꿔 복제한 것(식별용, `CanvasEffectView` 보유). 앵커는 `Player`.

  | 큐 | 타이밍 | 조건 | nodeIndex | offset | 기대 |
  |---|---|---|---|---|---|
  | QA_A_Always | NodeImpact | Always | -1 | 0 | 적중 노드마다 |
  | QA_M_Matched | NodeImpact | Matched | -1 | 0 | 정타 노드만 |
  | QA_O_OffKey | NodeImpact | OffKey | -1 | 0 | 변칙타 노드만 |
  | QA_N1_MatchedNode1 | NodeImpact | Matched | 1 | +0.05 | 노드 1 정타만, 0.05초 뒤 |
  | QA_BAD_NodeImpactParry | NodeImpact | Parry | -1 | 0 | **절대 안 뜸** |
  | QA_BAD_ImpactMatched | Impact | Matched | -1 | 0 | **절대 안 뜸** |
  | QA_NodeHit | NodeHit | Always | -1 | 0 | 합 신호마다(회귀) |
  | QA_MashHit | MashHit | Always | -1 | 0 | 연타 타격마다(회귀) |

- 정렬 인덱스 12·48 엔트리를 `Combo_Attack_Combo_01 (2, 5, 4, 6, 3)` 사본으로, 14를 `PatternMash(Stage1Enemy, 20Hit)` 사본으로 바꿨다.
- 입력: 오토플레이 = 정타. 적중 순번 `% 3 == 1`인 노드(콤보는 노드 3)에 `PatternHandler.DebugForceOffKey()`(F4와 같은 경로)로 변칙타. 적중 #2·#7·#13과 콤보 노드 1 적중 **다음 프레임**에 다른 키로 헛손질(`HandleKey(k, ignoreGuards: true)`)을 넣어 끊긴 베기를 만들었다.
- 기록: `OnKeySlash`(디렉터 뒤에 구독)에서 그 프레임의 `nodeImpacts` 예약 목록, 같은 입력으로 계산한 `KeySlashPlayback.Resolve(...).ImpactAt`, 적 대기 반응(`pendingKeyReactionAt + (Impact − Start)/speed`), 마지막 노드면 `Deadline + ImpactOffset`. 매 프레임 `PatternEffectDirector.active`에 새로 들어온 뷰 = 발사, 그때 플레이어 Attack 레이어의 클립·클립 시각. `OnPatternComplete`·`OnExchangeCue`·`OnEnemyBurst`도 기록.
- 플레이 도중 리컴파일: **측정에 쓴 3회차 실행 중에는 없었다.** 1회차(13:10~13:12 UTC)는 메인 세션의 `editor_stop`·리컴파일과 겹쳤고, 테스트 프리팹 선택 실수(아래 "1회차 오류")까지 있어 **결과를 쓰지 않았다**. 2회차는 발사 감지 방식의 결함(풀 재사용 뷰를 못 셈)으로 발사 여부만 버리고 예약(조건 분기) 데이터만 참고했다. **수치는 전부 3회차**(약 62초 플레이, 키 입력 117회, 적중 64회).

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| A-1 enum 끝에 `NodeImpact`, `Matched`·`OffKey` | 완료 | `Pattern/Core/PatternEffectCue.cs:27,30,86`. 서수 확인: Matched=4, OffKey=5, NodeHit=6, NodeImpact=7. HEAD 대비 기존 값 순서 불변(`git show HEAD:` 비교). 기존 에셋 서수 분포: `timing` 0/1/4/5와 `condition` 0/1/2만 쓰이고, 4·7은 메인이 새로 저작한 콤보 큐뿐 → 밀린 큐 없음 |
| A-2 게터(`IsNodeCondition`·`IsEventDriven`·`NeedsOutcome`·`MatchesNode`·`IsConditionValidForTiming`) | 완료 / **불일치(경미)** | `PatternEffectCue.cs:233-269`. Plan은 `MatchesNode(KeySlashKind)`, 구현은 `MatchesNode(bool matched)` — `KeySlashKind`는 Assembly-CSharp라 Core asmdef가 못 보므로 bool로 바꾼 것으로 보인다(추정). 동작은 같다. `AppliesToNode` 추가(Plan에 없음, 무해) |
| A-3 테스트 4개 | 완료 | `Pattern/Tests/PatternEffectCueTests.cs:40,54,65,84`. 이 QA에서도 테스트 클래스 22개 메서드를 리플렉션으로 직접 호출 → 22/22 통과 |
| B-1 `OnKeySlash` 구독·처리 순서 ①~④ | 완료 | `Effect/PatternEffectDirector.cs` `HandleKeySlash`(①Clear → ②Lands·Mash 거르기 → ③Resolve → ④예약). `Update`에서 `now >= fireTime`이면 발사 |
| B-2 예약 리스트 · 취소/전체 정리에서 버림 | 완료(Plan 메모대로 별도 리스트) | `nodeImpacts` 리스트, `HandleAllCleared`에서 `Clear` |
| B-3 `EnemyDirector.KeySlashSet` 게터 | 완료 | `Enemy/EnemyDirector.cs:554`. 씬에서 `EnemyDirector.KeySlashSet`과 `CharacterActionPlayer.keySlashSet`이 같은 에셋임을 확인(프로젝트에 `KeySlashSet` 에셋 1개) |
| C-1 `ValidateEffectCues`·`StudioChecks` 경고 | 완료 | `Pattern/Pattern.cs:855-868`, `Studio/Editor/StudioChecks.cs:168-171`. eval로 경고 문구 실측(TC-17~19) |
| D-1 노드별 칼 닿는 시각(미리보기) | 완료 | `Effect/Editor/PatternEffectWindow.cs:316-341`(`NodeImpactTime`·`NodeImpactTimes`) |
| D-2 `ResolveCueTime`·타임라인 막대 | 완료 | `PatternEffectWindow.cs:291-302`, 막대 `:781-790`, 스크럽 범위 `:354-361` |
| D-3 조건 드롭다운 거르기·색·라벨 | 완료 / BUG-1 | `PatternEffectWindow.cs:589-620`. 거르기는 되지만 표시 값이 실제 값과 다를 수 있다(BUG-1) |
| D-4 칼날 경로 우클릭 오프셋 기준 · 안내 문구 | 완료(정적 확인만) | `PatternEffectWindow.cs:1423-1426`, 안내 `:646-656`. GUI 조작은 미실행 |
| E-1 CLAUDE.md §7-4 · 가이드 | 완료 | `CLAUDE.md:389`, `docs/!Guides/Guide_PatternEffectTool.md:58-70` |
| E-2 QA | 이 문서 | — |
| (범위 밖) `PatternEffectDirector.ConfigureStandalone`/`FireCue`/`standalone`/`opponentOverride`, `KeySlashTestBench` 이펙트 발사 | **범위 밖** | 검증 도중(22:09 로컬) 추가됨. 메인 세션 설명상 의도된 진행 중 작업. NodeImpact 경로(`HandleKeySlash`·`Update`)는 바뀌지 않았음을 diff로 확인. 이 QA는 벤치 경로를 검증하지 않았다 |
| (범위 밖) `Combo_Attack_Combo_01` 에셋에 NodeImpact 큐 5개(`Blood_Node1~5`) | 범위 밖(데이터) | 메인이 저작한 것으로 보인다. 관찰 OBS-1 참고 |

## 테스트 케이스

결과 수치는 전부 3회차(BattleScene, 리컴파일 없음).

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 공통 | 오토플레이 정타 노드 | Always·Matched 예약, OffKey 미예약 (D2) | Pass — 정타 적중 전부에서 `[A, M]`(노드 1이면 `+N1`)만 예약 |
| TC-02 | 정상 | 공통 | F4 경로(`DebugForceOffKey`)로 변칙타 | Always·OffKey 예약, Matched·N1 미예약 (D2) | Pass — 변칙타 21회 전부 `[A, O]` |
| TC-03 | 정상 | 공통 | 예약된 큐의 발사 시각 측정 | `ImpactAt + offset`을 넘긴 **첫 프레임**에 발사 (D1) | Pass — 발사 142건 전부 "직전 프레임 < fireTime ≤ 발사 프레임". 지연 최대 0.058초(프레임 간격 이내) |
| TC-04 | 정상 | 공통 | 같은 입력에서 플레이어 칼 닿는 시각과 비교 | 같은 함수·같은 입력이라 일치 (D1) | Pass — 예약 시각 = `KeySlashPlayback.Resolve(...).ImpactAt`(같은 프레임 재계산)과 소수 3자리까지 일치 |
| TC-05 | 정상 | 적 맞는 동작이 지연 시작(대기)인 노드 | 적 임팩트 계산 비교 | 적 임팩트 = 이펙트 시각 (D1) | Pass — 대기 반응이 있던 중간 노드 전부 `E.impact == P.ImpactAt`(예: 9.567 = 9.567) |
| TC-06 | 정상 | 공통 | 발사 프레임의 플레이어 Attack 클립 시각 − 변주 ImpactTime | 0 근처(한 프레임 이내) | Pass(측정 오차 범위) — 80건 중앙값 +0.010 클립초, 중간 노드 −0.091~+0.152, 마지막 노드 −0.045~+0.271. 큰 값은 배속이 높은 클립(콤보 마지막 `Attack_Combo_01_05_Anim`, 발사 지연 0.049초 × 높은 배속)이라 프레임 단위 오차로 판단. 1건은 크로스페이드 중이라 클립 식별 불가 |
| TC-07 | 경계 | `nodeIndex` = 1, offset +0.05 | 노드 1 정타 | 노드 1에서만, 0.05초 뒤 | Pass — N1은 노드 1 정타에서만 예약·발사, 시각 = ImpactAt + 0.050 |
| TC-08 | 정상 | 콤보 사본(5노드) | 오토플레이(노드 3만 변칙타, 노드 1 뒤 헛손질) | 노드마다 그 노드의 콤보 변주 칼 닿는 순간에 발사 (요청 3) | Pass — 노드 0·2·4 정타: 변주 `Attack_Combo_01_01/03/05_Anim`의 ImpactAt에 A·M과 에셋 큐 `Blood_Node1/3/5`(VFX_BloodSplash) 발사. 노드 3 변칙타: 키 6의 일반 베기(`LightAttk2`)로 A·O 발사, `Blood_Node4`(Matched)는 안 뜸 |
| TC-09 | 실패 | 적중 직후 다음 프레임에 다른 키 헛손질 | 앞 예약 시각 전에 새 입력 | 앞 노드의 이펙트가 안 뜸 (D4) | Pass — 4회(일반 2·마지막 노드 1·콤보 노드 1) 모두 `sched=[]`로 비워지고 해당 큐 9건 발사 0건 |
| TC-10 | 경계 | 마지막 노드 적중 | 예약 시각과 `Deadline + ImpactOffset` 비교 | 같음 = 절단 순간 (요청 5) | Pass — 마지막 노드 적중 전부 `P.ImpactAt == cut`. 실제 몸이 갈라지는 `OnEnemyBurst`는 히트스톱만큼(≈0.1초) 뒤 — §7-3의 `burstTime += D` 그대로이며 이펙트는 정지 시작 프레임에 뜬다. 입력이 절단 시각보다 늦은 경우(예: 26.792 > 26.773)는 `ImpactAt = now`로 즉시 발사 |
| TC-11 | 실패 | 헛손질 | `kind=Whiff` | NodeImpact 예약 없음 (D6) | Pass |
| TC-12 | 경계 | 방어 패턴(`PatternBlock`) | 정타·변칙타 | 플레이어 키 베기가 나가므로 발사 (D6) | Pass — Block 노드에서도 A·M / A·O 예약·발사 |
| TC-13 | 회귀 | 연타 사본 | 오토플레이 연타 | NodeImpact 예약 없음, MashHit 큐는 타격마다(라운드로빈) | Pass — Mash 입력 `sched=[]`. MashHit은 이 패턴의 기존 MashHit 큐 2개와 번갈아 돌아 QA 큐가 3타에 1번꼴로 발사(기존 동작) |
| TC-14 | 회귀 | 공통 | 합 신호 | NodeHit Always 큐가 신호마다 발사 | Pass — `OnExchangeCue` 39회 = QA_NodeHit 발사 39회 |
| TC-15 | 회귀 | 공통 | 기존 시각 큐(Impact/Success 등) | 예전처럼 발사 | Pass — 기존 `VFX_BloodSplash` 큐 34회 발사(성공 임팩트 시각) |
| TC-16 | 실패 | BAD 큐 2종 | 플레이 내내 | 한 번도 안 뜸 (요청 7) | Pass — 발사 0회 |
| TC-17 | 실패 | 에디트 모드, 사본에 잘못된 짝 4종 | `Pattern.ValidateEffectCues` 호출 | NodeImpact+Parry/Success, Impact+Matched, NodeHit+OffKey 각각 경고 | Pass — 4종 모두 "재생되지 않습니다" 경고 |
| TC-18 | 실패 | 같은 사본 | `StudioChecks.For(Effect)` | 같은 4종 이슈 | Pass |
| TC-19 | 경계 | NodeImpact `nodeIndex` 9(노드 2·5·1) / 연타 패턴에 NodeImpact | `ValidateEffectCues` | 노드 수 초과 경고, 연타 경고 | Pass — "노드 9가 노드 수(N)를 넘습니다. 뜨지 않습니다", 연타는 큐마다 "MashHit을 쓰세요" |
| TC-20 | 정상 | 툴 패널 인스턴스(eval), 노드 간격 0.4·BPM 120 가정 | `NodeImpactTimes`·`ResolveCueTime` 호출 | 노드마다 시각, 마지막 노드 = 0 + offset, t 이전 가장 최근 노드 | Pass — 콤보 `−1.495, −1.013, −0.598, −0.324, +0.050`(offset 0.05), t=−5 → 첫 노드, t=0 → −0.324, t=1 → 0.050. 범위 밖 nodeIndex는 막대 0개 |
| TC-21 | 경계 | 툴, 연타 패턴의 NodeImpact 큐 | `NodeImpactTimes` | 런타임이 안 내므로 막대 없음(의견) | Fail(Trivial) — BUG-2 |
| TC-22 | 정상 | 툴 GUI | 조건 드롭다운을 NodeImpact에서 열기 | 무관·정타·변칙타 3개만 | 정적 확인만(코드 `:595-599`) — GUI 미실행 |
| TC-23 | 실패 | 툴 GUI, 새 큐(기본 조건 Success)를 NodeImpact로 변경 | 드롭다운 표시 확인 | 표시 = 실제 값 | Fail(Minor, 정적 분석) — BUG-1 |
| TC-24 | 정상 | 툴 GUI | 칼날 경로 우클릭으로 offset 집기 | 그 노드의 칼 닿는 시각 기준 | 미실행(GUI 조작 불가) — 코드 `:1423-1426`만 확인 |
| TC-25 | 경계 | 특별 처치(결정타 단독) 사슬 | 마지막 노드 적중 | — | 미실행 — 이 채보에 정예·다수 교전 처치가 없다. `CharacterActionPlayer.HandleKeySlash`는 `finalStarted`면 키 베기를 버리지만 이펙트 디렉터는 그 조건을 안 본다. 마지막 노드라 시각은 절단 순간이라 그림상 문제는 작을 것으로 추정(미확인) |
| TC-26 | 경계 | `Tutorial` 씬(0.10/0.25) | — | — | 미실행 |
| TC-27 | 경계 | 히트스톱 창 안에서 발사된 뷰 | — | 파티클이 같이 언다 | 미실행(정적: `Fire`의 `if (frozen) view.OverrideSpeed(0f)` 경로를 그대로 탄다) |

## 버그

### BUG-1: 조건 드롭다운이 거른 목록에 없는 현재 값을 첫 항목(Always)으로 잘못 표시한다
- 심각도: Minor(툴 표시가 실제 데이터와 다름 — 재생되지 않는 큐를 정상으로 오인할 수 있다)
- 재현율: 정적 분석으로 확인, GUI 실행 0회(미실행)
- 환경: `Tools/Pattern Studio › 5 이펙트`(`PatternEffectWindow`), 아무 패턴
- 재현 스텝: 1. 이펙트 큐 목록에서 `+`로 새 큐를 만든다(기본값 `condition = Success`, `timing = Impact` — `PatternEffectCue.cs:128,131`). 2. `timing`을 `NodeImpact`로 바꾼다. 3. `condition` 드롭다운을 본다.
- 기대 결과: 드롭다운이 실제 값을 보여 주거나, 거른 목록 밖이면 유효 값으로 바로잡는다(근거: Plan D-3 "조건 드롭다운을 타이밍에 따라 거른다" — 거른 목록이 곧 고를 수 있는 값이라는 뜻. 표시 방식 자체는 **의견**).
- 실제 결과(코드상): `int current = Mathf.Max(System.Array.IndexOf(values, …), 0)`(`PatternEffectWindow.cs:605`)이라 `Success`가 목록에 없으면 0번 `Always — 성패와 무관`이 선택된 것처럼 보인다. 저장된 값은 여전히 `Success`라 아래에 "NodeImpact에 조건 Success은 쓸 수 없습니다 … 재생되지 않습니다" 오류 박스가 뜬다. 이 상태에서 `Always`를 다시 고르면 인덱스가 같아 `EndChangeCheck`가 false → **값이 안 바뀐다**. 다른 항목을 골랐다가 `Always`로 돌아와야 고쳐진다. 반대로 NodeImpact+Matched에서 타이밍을 Impact로 되돌려도 같은 일이 난다.
- 증거: `Assets/02. Scripts/Effect/Editor/PatternEffectWindow.cs:589-610`
- 추정 원인: 위 `IndexOf` 폴백(확인). 같은 폴백은 `Attacker.Enemy`에서 `Parry`를 숨기는 기존 경로에도 있다(기존 동작).

### BUG-2: 툴이 연타 패턴의 NodeImpact 큐에 타임라인 막대·프리뷰 시각을 만든다
- 심각도: Trivial(검증 경고가 이미 "뜨지 않습니다"를 알린다)
- 재현율: 1/1(eval)
- 환경: 에디트 모드, `PatternMash(Stage1Enemy, 20Hit)` 사본 + `NodeImpact/Always` 큐, 툴 `PatternEffectWindow` 인스턴스
- 재현 스텝: 1. 연타 패턴에 `timing = NodeImpact` 큐를 추가한다. 2. 이펙트 단계에서 그 큐를 본다(eval에서는 `NodeImpactTimes(cue)` 호출).
- 기대 결과: 런타임은 연타 입력에서 NodeImpact를 절대 안 낸다(`HandleKeySlash`의 `Kind == Mash` 거르기, D6) — 툴도 막대를 그리지 않는다(**의견**: Plan에 명시 없음).
- 실제 결과: `NodeImpactTimes` = `[0.050]` → 마지막 노드(게이지 자리)에 막대 1개, 프리뷰 파티클 시각 0.05.
- 증거: eval 출력 `tool nodes=-0.100 NodeImpactTimes(Always,+0.05)=0.050`, 코드 `PatternEffectWindow.cs:316-341`(연타 분기 없음)

## 관찰(버그 아님 · 참고)

- **OBS-1 (데이터, Plan 범위 밖)**: `Combo_Attack_Combo_01 (2, 5, 4, 6, 3).asset`의 NodeImpact 큐 5개(`Blood_Node1~5`, `VFX_BloodSplash`, anchor `Opponent`)가 전부 `poolSize: 0`이다. `Prewarm`은 `count <= 0`이면 아무것도 안 만들므로(`CanvasEffectPool.cs:62`) 이 콤보가 곡에 나오면 첫 발사에서 `Instantiate`가 일어난다(§5 히치). 3회차에서 발사는 정상이었고 히치는 측정하지 않았다.
- **OBS-2 (설계 위험, 의견)**: 마지막 노드의 NodeImpact는 `Deadline + ImpactOffset`에 예약되는데, 그 전에 다음 패턴 첫 노드 입력이 오면 D4 규칙대로 지워진다(몸은 그대로 갈라진다). 이 채보(최소 간격 0.4초, `ImpactOffset` 0)에서는 주입하지 않은 입력으로 지워진 경우가 0건이었다. `ImpactOffset`이 0.2초를 넘는 패턴이 짧은 간격으로 이어지면 마지막 노드 이펙트가 빠질 수 있다. 플레이어 베기도 같은 입력에 끊기므로 규칙 자체는 일관된다.
- **1회차 오류(QA 쪽 원인, 제품 버그 아님)**: 13:12:08~13 UTC 콘솔의 `MissingReferenceException`(CanvasEffectView destroyed) 162건은 스택이 전부 QA 기록용 eval 람다(`PipelineEval…<Execute>b__7` ← `RenderPipelineManager.BeginContextRendering`)였다. 같은 시각의 `[CanvasEffectPool] 프리팹 'Multiple Impact'에 CanvasEffectView가 없습니다`는 내가 `CanvasEffectView` 없는 Free Slash VFX 프리팹을 테스트 큐에 넣어서 난 것이다. 프리팹을 바꾼 2·3회차에서는 **0건**으로 재현되지 않았다. 메인 세션의 `editor_stop`과 겹친 것은 우연이다.
- **기타 콘솔(참고)**: `Assertion failed on expression: 'ShouldRunBehaviour()'` 9건(13:13~13:18 UTC, 스택 없음) — 원인을 특정하지 못했다. QA가 플레이 중 비활성 템플릿을 `Instantiate`/`DontDestroyOnLoad`한 것과 관련됐을 수 있다(추측). `PatternEffectWindow.cs(894/908): PlayableGraph was not destroyed` — 플레이 진입·종료 때 뜬다. 해당 줄(프리뷰 캐릭터 `Instantiate`)은 이번 diff가 손대지 않은 구역이라 기존 문제로 보인다(미확인).

## 요약

- Plan 단계 A~E-1 전부 반영됨. 불일치는 `MatchesNode` 시그니처(bool) 하나이고 동작은 같다. 범위 밖 변경은 진행 중인 벤치 단독 모드(메인 세션 의도).
- 런타임 핵심(정타·변칙타 분기, 칼 닿는 순간 첫 프레임 발사, 적 임팩트와 일치, 콤보 노드별, 끊긴 베기 취소, 마지막 노드 = 절단 순간, 잘못된 짝 미재생, NodeHit·MashHit·시각 큐 회귀, enum 서수 보존)은 BattleScene 플레이로 모두 Pass.
- 버그 2건: BUG-1(Minor, 툴 드롭다운 표시), BUG-2(Trivial, 연타 패턴 막대). GUI 직접 조작(드롭다운·막대·우클릭)은 이 환경에서 못 했다.

## 수정 (메인 세션)

- **BUG-1 수정** — `PatternEffectWindow.DrawConditionField`: 지금 조건이 그 타이밍의 목록에 없으면 첫 항목(`Always`)으로 값을 맞춘다. 화면 표시와 실제 값이 갈라지지 않는다.
- **BUG-2 수정** — `PatternEffectWindow.NodeImpactTimes`: 연타 패턴이면 빈 목록(막대 없음). 런타임과 같다.
- 두 수정 모두 GUI로 열어 확인하지는 않았다(컴파일 확인).
