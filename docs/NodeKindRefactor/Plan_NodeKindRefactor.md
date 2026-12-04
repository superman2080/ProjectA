[대외비] 외부 배포 금지

# Plan — NodeKindRefactor

근거: `docs/NodeKindRefactor/Research_NodeKindRefactor.md`

## 0. 원칙

- **동작은 하나도 바꾸지 않는다.** Step마다 컴파일 · 유닛 테스트, 끝에 회귀 기록 비교.
- **회귀 기록(Step 0)을 리팩토링보다 먼저 남긴다.** 기준이 없으면 "같다"를 말할 수 없다.
- 새 종류를 더할 때 고칠 곳 = **`Pattern`의 질문 속성 `switch` + 판정 함수**. 호출부는 안 건드리게 만드는 것이 목표다.
- 이번에 **안 하는 것**: 레인 여러 칸, 페이로드 필드 추가, 연타 전용 에디터 화면 34곳, `IsMash` 제거, 큰 파일 분할.

> 패턴 종류(`PatternKind`): 패턴 하나가 박을 어떤 입력 규칙으로 처리하는가. 지금은 `Normal`(일반) · `Mash`(연타). `bool isMash`를 대신한다. 패턴 단위로 둔다(연타가 이미 패턴 단위다).

---

## 1. 단계

### - [x] Step 0 — 회귀 기록 도구 + 기준 기록

리팩토링 전 코드로 기준 기록을 남긴다.

**0-1. 스크립트 입력 (오토플레이 변형)** — `PatternHandler` 디버그 블록(`#if UNITY_EDITOR`) 안
- `debugAutoPerfect` 옆에 `debugAutoScript`(bool)를 둔다. 켜면 오토플레이가 **노드 순번에 따라 정해진 입력**을 넣는다.
  - 순번 `n`(곡 안에서 판정 대상 노드를 만난 순서) `% 6`: 0·1·2 → Perfect, 3 → Good, 4 → 변칙타(`DebugForceOffKey`), 5 → 입력 없음(놓침).
  - 연타는 지금 오토플레이와 같다(타격 간격마다 Perfect).
  - 순번은 `BeginSong`에서 0으로.
- 판정은 기존 `debugForcedResult` 경로를 탄다 — 시간 차이가 결과를 흔들지 않는다.
- 헛손질 경로도 한 번씩 지나가게: 순번 `% 6 == 5`인 노드의 창이 닫힌 직후 아무 키 하나를 누른다(`HandleKey`, 창 밖 → Whiff).

**0-2. 기록기** — 새 파일 `UI/Debug/JudgeRegressionRecorder.cs`(`#if UNITY_EDITOR`, 씬에 붙이는 MonoBehaviour)
- `PatternHandler` 이벤트를 듣고 **한 줄씩** 적는다. **시각은 적지 않는다**(프레임마다 흔들린다). 순서와 값만.
  - `OnKeySlash`: kind · index · position · isLast · animates
  - `OnComboNodeCue`: index · position
  - `OnNodeJudged`: position · nodeCount · result · keyMatched
  - `OnMashHit`: scored · hits/target
  - `OnJudgeTargetFirstMiss`
  - `OnExchangeCue`: position · 입력/대체 · 짝 번호
  - `OnPatternComplete`: success · cancelled · isRetry
- `ScoreDirector.OnFinalized`: 점수 · 최대 콤보 · 등급.
- 시작에 `UnityEngine.Random.InitState(고정값)` — 밀림 짝(`MissPairPicker`)·적 선택이 같은 순서로 나오게.
- 곡이 끝나면 `docs/NodeKindRefactor/Regression/{채보 이름}.txt`로 쓴다.
- ⚠ 기록이 흔들리는 값을 찾으면(같은 코드로 두 번 돌려 다르면) 그 항목을 기록에서 뺀다. 0-4에서 확인한다.

**0-3. 기준 채보 고르기**
- `unity` CLI로 `SongChart` 에셋을 훑어 **연타 · 방어 · 콤보(`comboPlaysAlways` 포함) · 다수 교전 · 특별 처치 후보**가 들어간 채보를 고른다. 하나로 다 안 되면 둘.
- 고른 채보와 씬을 이 문서 §3에 적는다.

**0-4. 기준 기록**
- 리팩토링 전 코드로 **두 번** 돌린다. 두 기록이 같아야 한다(다르면 0-2의 ⚠ 처리).
- 기록 파일을 커밋한다.

### - [x] Step 1 — 판정 규칙을 `Pattern/Core`로 (R3)

- 새 파일 `Pattern/Core/NodeJudge.cs`(정적, `PatternSpace`):
  - `JudgementResult Timing(float delta, float perfectWindow, float goodWindow)` — 지금 `PatternHandler.Judge` 그대로.
  - `bool InWindow(float delta, float goodWindow)` — 창 안인가.
  - `bool KeyMatches(int pressed, int expected)` — 지금은 같은가 하나. 분기·동시 누르기가 이 함수를 넓힌다(이번엔 안 넓힌다).
- `PatternHandler.Judge` · `JudgeInput`의 창 검사 · `matched` 계산이 이 함수들을 부른다. 이벤트 순서는 그대로.
- 테스트 `Pattern/Tests/NodeJudgeTests.cs`: 경계값(0, perfect, perfect+ε, good, good+ε, 음수 delta), 키 일치/불일치.

### - [x] Step 2 — `PatternKind` enum + 1회성 이관 메뉴 (R1)

- `Pattern.cs`에 `public enum PatternKind { Normal = 0, Mash = 1 }`(⚠ 새 값은 끝에) + `[SerializeField] private PatternKind kind;`.
- `IsMash => kind == PatternKind.Mash`. `Pattern` 안의 `isMash` 직접 참조(239 · 519 · 558 · 561 · 737 · 766 · 798 · 835)를 `IsMash`로.
- 옛 `isMash`는 `[HideInInspector]`로 남긴다(이관 전 값을 읽어야 한다).
- 새 파일 `Pattern/Editor/PatternKindMigration.cs` — 메뉴 `Tools/Pattern/Migrate isMash To Kind`(`SingleNoteMigration` 관용구):
  - 모든 `Pattern` 에셋에서 `isMash == true`면 `kind = Mash`, `isMash = false`. 바꾼 에셋 이름을 로그로.
  - **멱등**(두 번 돌려도 같은 결과).
- 실행 순서: 메뉴 실행 → 저장 → 연타 패턴 목록이 이관 전 `isMash` 목록과 같은지 확인 → **같은 커밋에서 `isMash` 필드 삭제**(코드 + 이관 메뉴는 남겨 두지 않는다 — 1회성).
  - ⚠ 필드를 지우면 직렬화 값이 사라진다. 지우기 전 에셋 전부가 이관됐는지 메뉴 로그로 확인한다.
- 인스펙터: `isMash` 토글 자리에 `kind` 드롭다운. 연타 칸(`mashTargetHits` 등)의 툴팁 문구 "연타 패턴인가"를 `kind`로 고친다.

### - [x] Step 3 — 노트 수 · 시각 수 속성 (R2 Q1 · Q2)

- `Pattern`에:
  - `int NoteCount` — `Mash`면 `MashTargetHits`, 아니면 `AllData.Count`. (`switch (kind)`)
  - `int ChartTimeCount` — `Mash`면 2, 아니면 `AllData.Count`.
- 바꾸는 곳:
  - Q1: `ChartPlayer.NotesOf` (444) · `ScoreDirector` (167 · 364) · `PatternChartWindow.ChainHealth` (137)
    - ⚠ `NotesOf`의 방어 0 처리(`Attacker != Player → 0`)와 `ScoreDirector`의 "템플릿 없음" 처리는 **호출부에 그대로 둔다.** 속성은 패턴의 노트 수만 답한다.
    - ⚠ `ScoreDirector` (167)의 일반 패턴은 `AllData.Count`가 아니라 **`entry.onsetTimes.Length`**를 센다. 올바른 채보에선 같지만, 동작을 안 바꾸려고 이 곳은 `template.IsMash ? ... : onsetTimes.Length` 모양을 유지하고 연타 쪽만 `NoteCount`로 바꾼다. 둘이 다른 채보가 있는지는 Step 0-3에서 같이 훑는다.
  - Q2: `PatternHandler.SetPattern` (471 · 475의 개수만, 문구의 연타 설명은 둔다) · `PatternChartWindow.RequiredOnsets` (542)
  - `PatternDrillStep` (363)은 **시각을 만드는 곳**이라 연타 창 구성(`cursor + mashWindow`)이 연타 고유다. `IsMash` 그대로 둔다.

### - [x] Step 4 — 노드 반응 유무 속성 (R2 Q3)

- `Pattern.HasNodeReactions` — `Mash`면 false, 아니면 true.
- 바꾸는 곳 7: `EnemyDirector.PlayKeyReaction` (2380의 `Template.IsMash`) · `HitStopDirector` (222) · `CharacterActionPlayer.HandleExchangeCue` (1596) · `PatternHandler.EmitInputCue` (897) · `EmitFallbackCues` (913) · `EmitComboNodeCues` (932) · `Pattern.HasExchange` (239)
- ⚠ `EnemyDirector` 2380의 `info.Kind == KeySlashKind.Mash`는 **입력 종류**라 그대로 둔다(패턴 종류와 다른 질문).
- `PatternHandler` 쪽 3곳은 `target.IsMash`(`ActivePattern`)다 → `target.Template.HasNodeReactions`.

### - [x] Step 5 — 결정타를 늘 예약하는가 속성 (R2 Q4)

- `Pattern.AlwaysReservesFinisher` — `Mash`면 true(마무리 일격에 입력 마감이 묶여 있다, §2-1), 아니면 false.
  - 결정타: CLAUDE.md §1-1의 기존 용어(`Pattern.PlayerAttack`).
- 바꾸는 곳 5(Research §6 R2 대조표 "예"): `CharacterActionPlayer` (1275) · `PlayerCombatMover` (250 · 315) · `EnemyDirector` (2024) · `ChartPlayer` (427)
- **`EnemyDirector` (2013)은 `IsMash` 그대로** — 이유가 다르다(창이 열리는 순간이 도착 마감).

### - [x] Step 6 — 입력 분배 (R4)

- `PatternHandler.HandleKey`의 `if (mash) { ... return; } JudgeInput(...)`을 `switch (target?.Template.Kind)`로:
  - `Mash` → `HandleMashHit` + `RaiseKeySlash(Mash)`
  - 그 외(`Normal`, 판정 대상 없음) → `JudgeInput`
- 가드 2개(승계 무시 · 채터링)의 연타 예외는 **그대로 `IsMash`**. 연타 고유 규칙이다(타수가 곧 입력). 새 종류가 이 가드를 다르게 써야 할 때 그 노드 Plan에서 속성으로 뺀다.
- `Pattern.Kind` 공개 게터를 이 Step에서 연다.

### - [x] Step 7 — 레인에 띄울 것을 한 곳에서 (R5)

- `PatternHandler`에 `LaneShow(ActivePattern target)` 하나: 종류로 `switch`해서 `keyLane.Show` 또는 `SetMashCount`를 부른다. `UpdateLane` (809)이 이것을 부른다.
- `NextLaneKey` (826 · 828)의 "연타는 다음 숫자가 없다"를 `LaneNextKey(ActivePattern, position)` 하나로: 종류가 `Mash`면 null, 아니면 그 노드 키.
- 만료 때 떨어뜨리기(416 · 420)를 `LaneDropOnExpire(ActivePattern)` 하나로.
- `KeyLaneView` API는 **안 바꾼다.**

### - [x] Step 8 — 회귀 비교 · 테스트

- 유닛 테스트 전부(`unity test` — EditMode). 새 `NodeJudgeTests` 포함.
- Step 0의 기준 채보를 같은 설정으로 돌려 기록을 남기고 **기준 기록과 diff**. 한 줄이라도 다르면 원인을 찾아 고친다.
- 이관 확인: 연타 패턴 에셋들이 `kind = Mash`이고, 인스펙터 · Pattern Studio · 채보 창(`PatternChartWindow`)의 연타 표시가 그대로인지 눈으로 본다.
- `PatternChartWindow`에서 기준 채보를 열어 사슬 체력 표시가 전과 같은지 본다(Step 3의 137).

### - [x] Step 9 — 문서

- `CLAUDE.md` §3 패턴 데이터 모델: `PatternKind` 한 줄 + **"새 패턴 종류는 `Pattern`의 질문 속성(`NoteCount` · `ChartTimeCount` · `HasNodeReactions` · `AlwaysReservesFinisher`)과 `Pattern/Core/NodeJudge`에서 시작한다"**.
- `CLAUDE.md` 폴더 구조: `Pattern/Core`에 `NodeJudge`, `UI/Debug/JudgeRegressionRecorder`.
- `docs/InputVariety/Research_InputVariety.md`에 진행 한 줄.
- 회귀 기록 사용법 한 단락을 이 문서 §3에(다음 노드 작업에서도 같은 기록으로 회귀를 본다).

---

## 2. 회귀 위험 지점

1. **`isMash` 필드를 이관 전에 지우는 것** — 연타 패턴이 전부 일반 패턴이 된다. Step 2 순서를 지킨다.
2. **`PatternKind` 서수** — 새 값은 끝에.
3. **`NotesOf`의 방어 0을 속성 안으로 옮기는 것** — `ScoreDirector`는 방어도 노트로 센다(같은 속성을 쓰면 점수 분모가 바뀐다). 속성은 패턴의 노트 수만.
4. **`EnemyDirector` 2380의 입력 종류 검사를 패턴 종류로 바꾸는 것** — 질문이 다르다.
5. **Step 6에서 가드 순서를 바꾸는 것** — 가드는 지금처럼 분배 전에 돈다.
6. **이벤트 순서** — `OnKeySlash` → `OnJudged` → `OnNodeJudged` → `OnFocusRingResolved`(§3 입력 계층). Step 1 · 6 뒤에도 같아야 한다. 회귀 기록이 잡는다.

## 3. 기준 기록

- 채보: `Assets/04. Datas/Song/BattleBGM_Rhythm_NoBreak_Lv5.asset`(53엔트리 — 연타 1 · 방어 4 · 콤보 22(`comboPlaysAlways` 2) · 다수 교전 5). 이 채보는 온셋 수 ≠ 노드 수 엔트리가 0개다(전 채보 0개).
- 씬: `BattleScene`(`ChartPlayer.debugChart`가 이 채보, `StageMode.Loop`).
- 설정: 기록기가 `debugAutoScript`를 켜고 목숨을 끈다. 시드 12345.
- 기록 파일: `Regression/BattleBGM_Rhythm_NoBreak_Lv5_base1.txt` · `_base2.txt`(리팩토링 전, 서로 같음 — 세 번째 실행도 같았다) · `_after.txt`(리팩토링 뒤). **after = base1, diff 0줄.** 846줄, 끝 점수 333306 · 최대 콤보 27.

### 쓰는 법 (다음 노드 작업에서도)
1. 에디터에서 `UnityEditor.SessionState.SetString(JudgeRegressionRecorder.SessionKey, "<label>")`(예: `unity command eval`).
2. `BattleScene`을 열고 플레이 — 곡이 끝나면 `Regression/{채보}_{label}.txt`가 남는다(`end ` 줄이 마지막).
3. 플레이를 멈추고 `SessionState.EraseString(JudgeRegressionRecorder.SessionKey)`.
4. 기준(`_base1`)과 `diff`. 새 노드 종류를 채보에 넣으면 기록이 달라지는 게 정상이니, **기준을 새로 뜨는 시점은 판정 경로를 바꾸기 전**이다.

### 구현 중 바뀐 것
- 기록기가 **재시도 · 잔여 삽입 패턴의 이름과 키를 가린다**(`retry(노드 수)`, `key=*`). 그 패턴은 `ChartPlayer`가 후보 중 `Random.Range`로 고르는데 다른 코드가 프레임마다 난수를 써서 시드로 고정되지 않는다(가리기 전 두 기록이 달랐다). 밀림 짝 번호도 같은 이유로 안 적는다.
- 곡 끝은 `ChartPlayer.OnSongEnded`와 `FinaleSilhouetteDirector.OnFinaleEnded` 둘 다 듣는다(`BattleSceneBootstrap`과 같은 두 신호). 끝 점수는 `ScoreDirector`의 누적을 직접 읽는다(`end` 줄).
- `JudgementResult`를 `Pattern/Core`로 옮겼다(`NodeJudge`가 Core asmdef 안에서 그 타입을 돌려줘야 해서, `.meta` 그대로 이동).
- Step 2 이관 메뉴는 실행 뒤 지웠다(연타 1개 `PatternMash(Stage1Enemy, 24Hit)` 이관, 패턴 29개 중 남은 `isMash` 0). 다른 28개 에셋에 남은 `isMash: 0` 줄은 Unity가 무시하고 다음 저장 때 사라진다.
- 검증: EditMode 테스트 349개 전부 통과(새 `NodeJudgeTests` 13개 포함) · 패턴 29개 전부 새 속성 값 = 옛 식 값.

### QA 뒤 (docs/NodeKindRefactor/QA_NodeKindRefactor.md)
- 버그 0. 의견 2건 처리: `Pattern.cs`의 `IsMash`·`Kind` 요약 주석이 붙어 읽히던 것을 정리했다(동작 변경 없음).
- `PatternHandler`에 `IsMash`가 남은 3곳(`SkipMissedNodes` · `ExpiryTimeOf` · `IsWithinHandover`)은 **연타 고유 규칙**이라 그대로 둔다(놓친 노드 넘기기 · 회수 유예 · 승계 직후 무시를 연타는 안 쓴다). 새 종류가 이 셋을 다르게 써야 하면 그 노드 Plan에서 속성으로 뺀다.
