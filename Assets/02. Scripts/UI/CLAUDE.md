# UI — 패턴인풋 화면·입력 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 2-1. 연타 노트 (MashNote)
- **아무 노드나 눌러 타수를 채우는 구간.** `Pattern.kind = Mash`(`PatternKind`, docs/NodeKindRefactor) + `mashTargetHits` + `mashHitClips`. **`Attacker.Player` 전용**이고 지정 타수를 채우면 성공, 못 채우면 실패다.
- **⚠ 목표 타수를 `patternDatas`로 표현할 수 없다** — 칸마다 링과 타이밍 판정이 붙는다. 연타의 `patternDatas`는 **정확히 1칸**이고 **게이지(포커스 링)가 앉을 자리**다(`OnValidate`가 에러로 강제).
- **타수는 패턴이, 창은 채보가 든다** — `SongChartEntry.onsetTimes = [시작, 끝]` **두 값뿐**이다(진실의 원천을 하나로). `Deadline = 끝 + goodWindow`.
- **⚠ 완료 시각은 언제나 `Deadline` 하나다**(성공이든 실패든). 타수를 채운 자리에서 완료하면 다음 패턴이 **같은 프레임에 승계**돼(§3) **초과 타격이 그 패턴의 입력으로 흘러 들어가 `AllCorrect`를 깬다**. 연타 입력(`HandleMashHit`)은 완료를 부르지 않고, 완료는 `ExpireOverduePatterns`만 한다.
- **타이밍 판정이 없다** — 창 안의 모든 타격이 `Perfect`다. ⚠ 그래서 **연타 구간은 점수 효율이 일반 패턴보다 좋다** — 밸런스는 타수와 창 길이로 잡는다(판정으로 잡으면 "빨리 치면 손해"가 된다).
- **⚠ 입력 가드 둘을 건너뛴다**(§3): 승계 직후 무시(`IsWithinHandover`)와 같은 키 채터링 — 같은 키 연타가 곧 입력이다. 아무 키(1~9)나 한 타로 센다.
- **게이지는 표시 한 쌍**(레인, 입력 마감까지 다가온다)이고 **남은 타수는 레인 가운데 숫자**(`KeyLaneView.SetMashCount`, 타격마다 펀치)다 — 키 번호 표시 설정(§1)과 무관하다. 목표 타수를 채우는 타격에 숫자가 베어지고, 못 채운 채 끝나면 떨어진다.
- **점수는 이벤트 하나로 갈린다** — 목표 이내 타격만 `OnJudged`를 쏜다("**그 이상은 애니메이션만 나오고 점수는 안 오른다**"). `ScoreDirector`의 총량·뺄셈 좌변이 `MashTargetHits`를 본다 — **⚠ 둘이 짝이라 하나만 고치면 달성도가 1을 못 넘거나 넘어 버린다.**
- **타격 재생은 정렬 대상이 아니다**(타격 시각을 플레이어가 정한다). `ImpactTime`을 **재생 시작점**으로 써서 와인드업을 건너뛰고 **써는 구간만** 나온다. 플레이어 클립은 **키 4 → 2 → 6 → 8 베기(키 베기 세트의 첫 변주)를 누적 타수로 돈다**(`CharacterActionPlayer.MashKeyCycle`, 세트에 없으면 패턴의 `mashStrikes` 타격 클립). ⚠ `isSwing: true`여야 `ApplyHitStop`의 `swingActive` 가드를 통과한다. ⚠ 결투 거리 커브(§11-9)는 연타 구간에 구동되지 않는다 — **마무리 일격 예약이 있어 `PlayerCombatMover`가 `Pattern.AlwaysReservesFinisher`로 뺀다**. ⚠ 연타는 **합(§6-1)을 못 쓴다**(타격마다의 동작은 `mashStrikes`, `OnValidate`가 에러로 막는다).
- **적은 타격마다 젖혀진다** — `EnemyDirector`가 `OnMashHit`을 구독해 `currentOpponent.PlayMashReaction(Pattern.EnemyHit)`. **⚠ 예약하지 않는다**(맞는 순간이 곧 지금). **⚠ `Phase`를 안 건드린다**(`Recover`로 넘기면 견제·이동이 끊긴다). **⚠ 클립은 완주하지 못한다** — 초당 8타면 앞 ~0.12초만 보이므로 **젖혀지는 동작이 클립 맨 앞에 와야 한다**.
- **연타 실패는 물러나지 않고 제자리 패링**이다 — `ResolveRetreatDistance`가 0을 돌려주고 `EnemyView.Resolve`가 `Pattern.EnemyParry`를 고른다.
- **히트스톱은 `minHitStopGap`이 대부분을 버린다 — 그게 의도다**(전부 멈추면 슬라이드쇼). `isMainImpact: false`라 절단을 밀지도 적을 얼리지도 않는다.
- **월드 이펙트도 타격마다 뜬다**(`EffectTiming.MashHit`) — 사건에서 `PatternEffectDirector.Fire`를 바로 부른다. **⚠ 이 값은 enum 끝에 있어야 한다**(서수가 곧 직렬화 키). **⚠ 조건은 `Always`만 유효**(타격 순간에는 성패 미확정). **⚠ 풀 크기가 유일한 실무 함정**이다(초당 8타 × 수명 = 동시 인스턴스).
- **⚠ 마무리 일격은 창을 요구한다.** `playerAttack`은 임팩트에 정렬 예약되므로 창 끝에 마무리 베기가 들어오는데, 초과 타격이 그 클립을 끊으면 **칼이 안 지나갔는데 몸이 갈라진다**. 그래서 **연타 입력은 `Deadline − Pattern.MashInputDeadlineLead`에 닫힌다**(= `playerAttack`의 와인드업, `ClipSequence.AuthoredImpactSpan`이 뽑는다). **슬롯을 비우면 마감 = `Deadline`이고 마무리 일격이 없다**. ⚠ **표시가 다가오는 시간도 이 마감에 맞춘다** — 안 그러면 표시가 다가오는데 입력이 안 먹는다.
- **`MashHitInfo`가 페이로드다**(`Template`·`PointIndex`·`Scored`·`Hits`·`Target`). 구독자는 캐릭터·히트스톱·게이지·적·이펙트이고 **`Template`이 실려 있어야** 적·이펙트가 `pendingTokens.Peek()`으로 판정 대상을 다시 유도하지 않는다(§11-1). **연출 구독자는 `Scored`를 보지 않는다** — 초과 타격에도 모션·이펙트·적 반응이 전부 나온다.
- 저작: `Pattern Studio › 6 채보 배치`이 `연타 N타` 배지와 **`N타 / M초(마감까지) = X타/초`**를 찍는다(⚠ 창 전체가 아니라 마감까지다). `Pattern Studio › 5 이펙트`은 `MashHit` 큐를 타임라인에서 빼고 `타격마다` 배지로 표시한다.
- 상세: `docs/MashNote/`

### 4. 포커스 링 시스템
- **레인**(docs/FocusRingLane): 화면 중하단 고정 띠 — 가운데 숫자(`KeyLaneView`) + 노드마다 다가오는 표시 한 쌍(`FocusRingView`). 자리는 `PatternHandler.laneCenter` 하나.
- `FocusRingView`(IPoolable, **레인 전용 뷰를 새로 만들 때까지의 임시 구현**): `Pool`(PoolKey.FocusRing)로 재사용. 좌·우 표시(`leftMarker`·`rightMarker`, 프리팹 자리 = 도착 자리)가 `markerStartDistance`에서 도착 자리로 **선형**으로 다가오고, 닿는 순간이 입력 타이밍이라 그때 `OnArrived`를 발행한다. 이징 금지 — 남은 시간이 거리로 정직하게 읽혀야 한다.
  - 판정 대상의 현재 노드 쌍만 불투명, 뒤에 대기 중인 쌍은 `queuedMarkerAlpha`(`SetQueued`, `PatternHandler.UpdateLane`). 레인 표시는 **색도 숫자도 없다**(프리팹 색 그대로, `markerLabels`는 늘 숨김 — `Initialize(…, color: null, …)`). 색은 닷지 포인트만 넘긴다.
  - 같은 프리팹을 **탐색 개시 링**(`ShowStatic` — 표시 없이 고리+숫자, 적 몸에 붙는다)과 **닷지 포인트**(`DodgePointView`, 표시가 아이콘으로 다가온다)도 쓴다.
- **`KeyLaneView`는 `PatternHandler`가 직접 부른다**(이벤트 구독이 아니다) — 놓친 노드 넘김(`SkipMissedNodes`)엔 이벤트가 없어서다. 반응은 **입력 순간**(칼 임팩트가 아니라):

  | 입력 | 호출 | 반응 |
  |---|---|---|
  | 정타 | `Cut(키, 누른 키, true, perfect)` | 누른 키 방향 칼선(`PatternHandler.KeyDirection`)으로 숫자가 두 동강 + 레인 쉐이크. 키 5는 커지며 흩어짐. **Perfect면 조각이 `perfectCutColor`(빨강)** |
  | 변칙타 | `Cut(…, false, …)` | 칼선만 지나가고 칼선 방향으로 튕기며 사라짐 + 레인 쉐이크 |
  | 놓친 노드 · 마지막 노드 만료 · 연타 미달 | `Drop` | 아래로 떨어지며 사라짐(쉐이크 없음) |
  | 헛손질 | 없음 | — |

  - **다음 숫자는 가운데 숫자 위(`nextOffset`)에서 대기한다**(`KeyLaneView.SetNext`, `PatternHandler.NextLaneKey` — 같은 패턴의 다음 노드, 마지막이면 큐의 다음 패턴 첫 노드, 연타는 없음). 위로 갈수록 투명한 TMP 세로 그라데이션(`nextTopAlpha`→`nextBottomAlpha`). `Cut`·`Drop`이 가운데 숫자를 대기 자리로 옮겼다가 `slideDuration` 동안 감속 Lerp로 내린다(글자는 같은 프레임 `UpdateLane`이 바꾼다). ⚠ 대기 라벨은 `keyLabel`을 `Awake`에서 복제한다 — 씬 배선이 없다.
  - **레인 가운데에서 터지던 판정·키 입력 이펙트(`EffectManager`의 `Perfect`/`Good`/`Miss`/`NodeConnected`)는 꺼졌다** — 숫자 반응이 그 역할이다.
  - ⚠ **베어짐은 회전한 stencil `Mask` 반쪽 둘**(`KeyLaneCutPiece`)이다 — `RectMask2D`는 회전을 무시해 대각선(키 1·3·7·9)에서 사선으로 안 갈라진다.
  - ⚠ 반응은 **`Advance` 전에** 부른다(방금 판정된 노드의 숫자를 벤다). 다음 숫자는 같은 프레임 `LateUpdate`(`UpdateLane`)가 띄운다. 조각은 숫자 본체와 따로 산다(`cutPoolSize`개 돌려 쓰기, 반납 때 위치·회전·알파 복원).
  - **레인 뒷판**(`backplates` — 먹빛 띠 `PlateBand` 알파 0.55 + 원판 `PlateDisc` 알파 0.7, `KeyLane` 루트 직속 = `shakeRoot` 밖이라 안 흔들린다): 밝은 바닥·피 이펙트 위에서 숫자·표시 대비를 만든다. 레인 전체는 `KeyLane` 루트 배율 1.9.
  - **판정 대상이 없으면 숫자와 테두리(`frame`)·뒷판이 같이 숨는다**(탐색 중 빈 고리 방지). 조각은 숨기지 않는다 — 마지막 노드의 베어짐은 판정 대상이 사라진 뒤에도 끝까지 보인다.
  - 쉐이크는 `shakeRoot`(테두리·숫자)만 흔든다 — 다가오는 표시는 흔들지 않는다(위치가 타이밍 단서). 반응은 `Time.deltaTime`이라 튜토리얼 슬로우와 같이 느려진다.
- `PatternHandler`가 스폰을 스케줄링(`scheduledSpawns`)하고 활성 링(`activeFocusRings`)을 소유자별로 추적한다.
- **링 수명은 화면 기하와 무관하다** — 스폰 리드타임 = `exposureDuration` = **정확히 링이 보이는 시간**. **그래서 굽기 툴이 씬 `PatternHandler`를 요구하지 않는다**.
- 판정된 링은 즉시 회수, 미입력으로 가운데에 닿은 표시는 `OnFocusRingMissedArrival` 발행 후 회수.
- **표시 쌍은 늘 여럿이 동시에 산다(정상)** — 모든 노드가 같은 가운데로 모인다(노드 간격 0.2초·노출 0.5초면 2~3쌍). 회수는 `(owner, position)`으로 하므로 맞는 쌍만 사라진다.
- 상세: `docs/FocusRingLane/` (구 수축 링: `docs/FocusRing/`, 구 낙하 노드: `docs/FallingNode/`)

### 4-1. 폰트 (FontLibrary, docs/DialogRestyle)
- **텍스트는 폰트를 직접 고르지 않는다** — TMP 텍스트마다 `FontRoleBinding`(역할 `FontRole`: `Body` 한글 본문 · `Display` 숫자 · 일본어 · HUD · `Basic` 라틴 · `DialogName` 대사 이름표 · `Document` 문서 문면 — 언어마다 다름, §4-2)을 붙이고, 실제 폰트는 **`04. Datas/Resources/FontLibrary.asset` 하나**가 준다(`FontLibrary.Instance` = `Resources.Load`). 폰트를 바꿀 때 이 에셋만 고친다. 가이드: `docs/!Guides/Guide_Fonts.md`
- **새 TMP 텍스트를 만들면 `FontRoleBinding`을 붙인다** — 한꺼번에: `Tools/Fonts/Bind TMP Texts (Open Scenes)` · `(All Prefabs)`(지금 폰트로 역할을 추정, 멱등, 프리팹 인스턴스는 프리팹 쪽에서).
- ⚠ 바인딩은 라이브러리 폰트가 **지금 폰트와 다를 때만** 갈아 끼운다 — 다르면 머티리얼이 새 폰트 기본 머티리얼이 된다(외곽선 등 프리셋은 새 폰트용으로 다시 만든다). `FontRole` 서수가 직렬화 키다 — 새 값은 끝에.

### 4-2. 로컬라이징 (docs/Localization)
- **플레이어가 보는 글자는 문자열 테이블의 키로만 둔다**(Unity Localization) — 코드 · 에셋 · 씬에 원문 문자열을 두지 않는다. 테이블 4개(`Assets/Localization/Tables/`): `Dialogue`(대사 · 바크 · 하이라이트, `{씬}.{시퀀스}.{번호}`) · `Speakers`(`speaker.{id}`) · `Documents`(`doc.{문서}.{칸}`) · `UI`(`ui.{자리}`). 이름은 `L10n` 상수. 키마다 **맥락 주석**(화자 · 장면 · 길이)을 단다 — CSV로 번역가에게 같이 나간다.
  - 데이터 필드는 `LocalizedString`(인스펙터에서 키 고르기 + 언어별 값 편집), 표시 코드는 `L10n.Get` / `L10n.Speaker`만 부른다. 정적 UI 라벨은 `LocalizeStringEvent`(+ `set_text` 영속 리스너, `EditorAndRuntime`).
  - **⚠ 로직이 비교하는 값은 번역하지 않는 ID다** — 화자는 `DialogData.name` · `BarkLine.speaker` = `kira` · `ogata` · `ono` · `guard`(이름표 색 · 초상 · 목소리 · 대사 카메라 · 대화 배우가 이 ID로 찾는다). 새 화자 = ID + `Speakers` 키 + 위 표들의 항목.
- **언어**: 로케일 en(기본) · ko · ja. 시작 사슬 = `GameProgressLocaleSelector`(저장된 선택, `GameProgress.LanguageCode`) → en. 게임 안 언어 바꾸기는 `GameProgress.LanguageCode = "ko"` 하나(저장 + `SelectedLocale`) — 언어 상태를 따로 들지 않는다. 스팀 언어 선택기는 사슬 둘 사이에 끼운다.
- **폰트는 언어가 고른다** — `FontLibrary` 항목의 `locale`(비면 기본), `FontRoleBinding`이 언어 변경을 듣는다. CJK를 TMP 폴백에 맡기지 않는다(한글을 mplus 폴백으로 찍으면 속 빈 글자). 지금: `Document` 역할 = mplus / ko는 NotoSansKR, `Body` · `DialogName` = ja는 mplus. ⚠ `Display`(콤보)는 언어와 무관하다.
- **제외**: 콤보 표시(「コンボ」 · `KanjiNumeral`) · 키 안내(W · A · S · D · Shift · E) · **레벨에 박힌 글자**(노렌 · 팻말 · TV 자막 · 주차장 표지 — 무대 글자라 번역하지 않는다).
- **언어 추가** = 로케일 에셋 + 테이블 열(CSV 가져오기) + 그 언어에 글리프가 없는 역할의 `FontLibrary` 항목. 코드 수정 없음. 출시 · 추가 전 `Tools/Localization/Check Tables`(빈 칸 0이어야 한다 — 빈 칸은 화면에 "No translation found"로 나온다).
- ⚠ 테이블은 Addressables로 읽는다 — 플레이어 빌드가 Addressables를 같이 빌드한다(설정 `BuildWithPlayer`). 테이블은 미리 읽기(Preload)라 `GetLocalizedString`을 동기로 불러도 된다.
- 가이드: `docs/!Guides/Guide_Localization.md`

### 8. 디버그 입력 (에디터 전용)
- `PatternHandler`의 `#if UNITY_EDITOR` 블록 + `PatternHandlerEditor` 커스텀 인스펙터. **빌드에는 포함되지 않는다.**
- **수동 강제 입력**: F1/F2(인스펙터에서 변경 가능) 또는 Force 버튼으로 판정 대상의 다음 노드를 Perfect/Good으로 강제 입력. `DebugForceInput(result)`가 `ExpectedPointIndex`로 `HandleKey(index, ignoreGuards: true)` → 기존 입력 파이프라인 재사용, `JudgeInput`은 `result = debugForcedResult ?? Judge(delta)`로만 분기. **F3(Miss)는 아무것도 누르지 않는다**(무입력이 곧 Miss), **F4는 다른 키를 정시 입력**(변칙타, `DebugForceOffKey`). 연타면 키 5.
- **자동 Perfect(오토플레이) 토글**: 켜면 각 노드의 도달 타이밍(`ExpectedTime`)마다 자동 Perfect 처리되어 패턴이 저절로 진행.
- **회귀 기록**(docs/NodeKindRefactor Step 0): `debugAutoScript`가 노드 순번 % 6으로 Perfect ×3 · Good · 변칙타 · 놓침(+ 헛손질 한 번)을 강제 입력하고, `UI/Debug/JudgeRegressionRecorder`가 `PatternHandler` 이벤트 순서를 시각 없이 `docs/NodeKindRefactor/Regression/{채보}_{label}.txt`로 적는다. 켜기: `SessionState`의 `JudgeRegressionRecorder.SessionKey`에 label을 넣고 플레이(씬이 뜰 때 자동으로 붙고 목숨을 끈다). 판정 경로를 고친 뒤 기준 기록과 `diff`한다 — 재시도·잔여 패턴은 난수로 골라 이름·키를 가린다.
- **튜토리얼 오토플레이**(§15, docs/TutorialAutoplay)가 코드로 켜고 끈다 — `DebugSetAutoPlay`(이전 상태 반환) · `DebugRestoreAutoPlay`, 진짜 키 경로로 누르기 `DebugPressKey(index)`(= `HandleKey(index, ignoreGuards: true)`). 전부 에디터 전용.
- 인스펙터: On/Off 마스터 토글, 키 매핑, 마지막 사용 모드 색상 하이라이트, Force 버튼. 마스터가 꺼지면 전부 무반응. 상세: `docs/DebugInput/`
