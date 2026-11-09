# Plan — PatternStudio (콤보 거리·교전 인원 + 저작 환경 통합)

> 근거: `Research_PatternStudio.md`. 피드백은 `>>>`로 남겨 주세요. **이 Plan이 확정되기 전에는 코드를 고치지 않는다.**
> 2차: 1차 피드백(D1~D5) 반영.

## 0. 한눈에

- **Part A (런타임)** — 결정타 예약이 없는 **모든 공격 패턴**에 임팩트 기준 월드 시계를 준다. 커브가 없으면 간격은 **1.5m**. 다수 교전 콤보도 특별 처치를 받되, **콤보의 마지막 노드가 곧 결정타**라 모든 교전 적이 노드마다 맞고 콤보의 절단면으로 갈라진다.
- **Part B (저작 환경)** — `Tools/Pattern Studio` 창 하나. 툴을 나열하는 탭이 아니라 **패턴 하나를 끝까지 만드는 순서**(작업 흐름)가 왼쪽에 서고, 단계마다 "무엇이 비었는지"와 그 자리로 가는 버튼이 붙는다. 순서를 따라가면 콤보 하나가 채보에 들어갈 때까지 창을 바꾸지 않는다.
- **Part C (콤보 저작)** — 작업 흐름의 `동작` 단계가 콤보를 이해한다(노드별 클립 타임라인 · 거리/높이 커브 · 교전 배치 · 노드별 적 반응). `절단` 단계가 콤보 마지막 노드의 절단면을 굽는다.

순서는 A → B → C.

---

## 결정 사항 (확정)

| # | 결정 |
|---|---|
| D1 | 새 시계는 **결정타 예약이 없는 모든 공격 패턴**에 준다. 커브가 저작된 공격 패턴 8개의 화면이 바뀐다(QA 대상). **커브가 없으면 기본 간격 1.5m** — 씬 앵커 거리 대신 고정값(아래 A-0). |
| D2 | **다수 교전 콤보도 특별 처치다.** 단 콤보의 특별 처치는 "결정타가 따로 나가는 단독 연출"이 아니라 **콤보 자체가 결정타**다 — 노드마다 교전 적 전원이 맞는 반응을 하고, 마지막 노드에서 전원이 콤보의 사망 클립·절단면으로 갈라진다(아래 A-8). |
| D3 | 키 베기 공격 패턴은 **첫 노드 전에 도착**한다. |
| D4 | **작업 흐름 하나로 통합한다**(Part B). |
| D5 | 이펙트는 같은 창에 두고 선택 패턴·스크럽 시각만 공유한다. 프리뷰 합치기는 별도 주제. |

### D2 배경 — 지금 반응·절단면이 꺼지는 이유
특별 처치(`docs/FinisherCombo/`)는 **패턴의 `PlayerAttack` 결정타가 혼자 마무리하는 연출**로 설계됐다. 그래서 그 경로에서 일부러 넷을 끈다.

| 끄는 것 | 위치 | 이유(결정타 전제) |
|---|---|---|
| 노드별 맞는 반응 | `EnemyDirector.PlayKeyReaction` 2355 | 적은 가드로 서서 결정타를 기다린다 |
| 적 합 | 2430 | 같음 |
| 키 베기 사망 클립 | `LastNodeVariant`/`LastNodeHitClip` 2382·2391 | 마지막 칼은 키 베기가 아니라 결정타라 패턴의 `EnemyDeath`를 쓴다 |
| 키 베기 절단면 | `ResolveDeathSet` 2687 | 같은 이유로 패턴의 평면을 쓴다 |

**콤보는 마지막 노드가 곧 마무리 일격**이므로 이 넷의 근거가 성립하지 않는다 — 그래서 콤보에서만 켠다. 적이 견제·합으로 맞받아치지 않는 것(특별 처치의 나머지 의미)은 그대로 둔다.

---

## Part A — 런타임

- [x] **Step A-0: 커브 없을 때 기본 간격 1.5m** — `EnemyDirector`에 `defaultDuelGap = 1.5f`(인스펙터 노출)를 두고 상수 경로(`DuelGapAt` 호출 1743)의 기준값을 씬 앵커 거리(`DuelBaseDistance()`) 대신 이것으로 바꾼다. `duelDistanceOffset`은 그대로 더해진다.
  - ⚠ `duelDistanceOffset: 1.5`인 패턴이 **2개** 있다 → 그 둘은 3.0m가 된다. 0으로 되돌릴지 그대로 둘지 구현 때 그 두 에셋 이름을 찍어 보고한다. *구현 메모: `PatternBlock(3, 4, 5)`(커브가 있어 영향 없음)·`PatternMash(Stage1Enemy, 20Hit)`(커브 없음 → 1.5 + 1.5 = 3.0m). 에셋은 손대지 않았다. 안 쓰이게 된 `EnemyDirector.DuelBaseDistance()`는 지웠다(기준 간격 출처를 `DefaultDuelGap` 하나로).*
  - ⚠ `DuelBaseDistance()`의 다른 호출(1448)과 툴(동작 편집기 1287, 키 세트 109)은 **프리뷰의 기준 간격**으로 쓰므로 툴도 같은 `defaultDuelGap`을 읽게 바꾼다(게임과 프리뷰가 같은 값).
- [x] **Step A-1: 판정 대상 임팩트 공개** — *구현 메모: 불필요해서 만들지 않았다. 월드 시계가 계획 자신의 임팩트(`curveImpactTime`)에서 파생되므로 '직전 헤드로 튀는' 대조가 필요 없다. 대신 '이 임팩트의 결정타가 예약·재생 중이 아니다'(`PlayerCombatMover.UsesWorldClock`)로 분기한다.* — `CharacterActionPlayer.JudgeTargetImpactTime`. 값은 이미 `SchedulePendingSuccess` 1071줄에서 계산된다(1080줄 조기 return 앞) — 새 계산 0.
- [x] **Step A-2: 세 번째 시계** — `PlayerCombatMover.ResolveCurveTime`: 앞의 두 분기가 아니고 연타가 아니며 이 계획의 임팩트와 판정 대상 임팩트가 같으면 `rel = Time.time − curveImpactTime − 정지 누적`. 판정 대상이 다음 패턴으로 넘어간 뒤(임팩트 이후 꼬리)에도 다음 계획이 올 때까지 같은 시계를 유지한다.
- [x] **Step A-3: 히트스톱 동안 시계 정지** — `actionPlayer.IsHitStopped`(신규 게터) 프레임의 `deltaTime`을 누적해 뺀다. `BeginCurveDrive`에서 0.
- [x] **Step A-4: 인수인계 보류** — `IsCurveDriving`이 세 번째 시계도 본다(상한 `PlayerLatestDepartTime`은 그대로 이긴다).
- [x] **Step A-5: 마지막 키 베기의 바닥** — 마지막 노드 적중이면 `play.ImpactAt`(정지 중이면 해제 시각)을 `EarliestCutTime` 바닥으로 등록. 다음 입력·`ResetState`에서 지운다.
- [x] **Step A-6: 도착 마감(D3)** — `BindReservation`의 `firstNodeTime` 클램프에 "`Attacker.Player` && 결정타 예약 없음" 추가.
- [x] **Step A-7: 교전 배치 원점** — `AssignEngageFormation`의 원점을 `EnemyPosition − Axis × DuelGapAt(0)`(임팩트 순간 플레이어 자리, 에디터 패드와 같은 정의)로.
- [x] **Step A-8: 콤보 특별 처치(D2)** —
  - `Reservation`에 `comboFinisher`(= `finisherSolo && template.HasCombo`).
  - 위 표의 네 곳이 `finisherSolo` 대신 "`finisherSolo && !comboFinisher`"를 본다 → 콤보면 노드별 반응(교전 적 전원, 기존 `engagedOpponents` 루프)·마지막 변주의 사망 클립·절단면이 켜진다. 적 합(2430)도 같이 켜지지만 반응이 이기는 규칙(2433)이 그대로라 화면에는 반응이 나온다.
  - `CharacterActionPlayer.SchedulePendingSuccess`: 콤보면 `PlayerAttack`이 있어도 **결정타를 예약하지 않는다**(마지막 노드가 결정타) → `hasPending` false라 A-2의 시계를 탄다. 첫 변칙타·놓친 노드에서 특별 처치가 거둬지는 경로(1479-1484)는 그대로.
  - 견제(2207)는 그대로 끈다 — 특별 처치 중 적은 맞받아치지 않는다.
- [x] **Step A-9: 검증** *(QA가 BattleScene 오토플레이로 확인 — `QA_PatternStudio.md`)* — `logDuelCurve`로 콤보·`Pattern(7, 4)`(높이 커브 포함)에서 구동 확인. 끝 키 음수 커브의 다음 패턴이 관통하지 않는지. 다수 교전 콤보에서 전원 반응·전원 절단.

---

## Part B — Pattern Studio: 작업 흐름으로 묶은 창 하나

### B-1. 화면

```
┌ Pattern Studio ───────────────────────────────────────────────┐
│ [패턴: Combo_Attack_Combo_01 ▼]  플레이어 ▼  적 ▼  간격 1.5m   │  ← 공용 머리줄
├──────────────┬────────────────────────────────────────────────┤
│ 작업 흐름     │                                                │
│ 1 클립 준비   │                                                │
│ 2 패턴 만들기 │         선택한 단계의 편집 화면                 │
│ 3 동작   ⚠2  │                                                │
│ 4 절단   ⚠1  │                                                │
│ 5 이펙트      │                                                │
│ 6 채보 배치   │                                                │
│ ──────────── │                                                │
│ 자원          │                                                │
│  박 라이브러리│                                                │
│  키 세트      │                                                │
│  절단 감사    │                                                │
├──────────────┴────────────────────────────────────────────────┤
│ 3 동작: 노드 2·4에 적 클립 없음(기본 Block_Break) [채우기]     │  ← 선택 단계의 점검 목록
└───────────────────────────────────────────────────────────────┘
```

- **왼쪽 위 = 작업 흐름**: 패턴 하나를 끝까지 만드는 순서. 단계 옆 `⚠N`은 그 단계에서 비었거나 어긋난 항목 수(점검 규칙은 B-3). 아이콘 없이 글자와 색만 쓴다.
- **왼쪽 아래 = 자원**: 여러 패턴이 같이 쓰는 데이터(박 클립 라이브러리, 키 1~9 세트, 절단 세트 감사). 흐름 밖에 있지만 같은 창이다.
- **머리줄**: 선택 패턴·프리팹·기준 간격을 모든 단계가 공유한다. 단계를 옮겨도 패턴을 다시 고르지 않는다.
- **아래 = 점검 목록**: 선택 단계의 미비 항목과 고치는 버튼(그 자리로 이동하거나 바로 채움).

### B-2. 단계와 원래 툴

| 단계 | 하는 일 | 원래 툴 |
|---|---|---|
| **1 클립 준비** | 클립 방향·임팩트 분석, 제자리 재생 맞추기, 무기 본 굽기 | Slash Path(클립 탭) + Weapon Bone Bake |
| **2 패턴 만들기** | 콤보 찾기 → 생성/갱신, 또는 일반 패턴 선택 | Slash Path(콤보 탭) |
| **3 동작** | 노드별 클립·적 반응, 거리/높이 커브, 교전 배치, 합·결정타 슬롯 | Pattern Action Editor (Part C에서 콤보 지원) |
| **4 절단** | 마지막 칼의 절단면 유도·굽기·재사용 판정 | Key Slash Tool의 굽기 + Mesh Slice Baker |
| **5 이펙트** | 이펙트·소리 큐 | Pattern Effect Tool |
| **6 채보 배치** | 곡에 넣기(Linear/Loop) | Pattern Chart Tool |
| 자원: 박 라이브러리 | | Beat Clip Tool |
| 자원: 키 세트 | 키 1~9 변주 | Key Slash Tool |
| 자원: 절단 감사 | 전 패턴 평면 스캔 | Mesh Slice Baker(감사 탭) |

### B-3. 점검 규칙(단계별 `⚠`)
점검은 **읽기만 한다** — 런타임이 실제로 하는 폴백을 그대로 보여 줄 뿐 새 규칙을 만들지 않는다.

| 단계 | 점검 | 근거(런타임 폴백) |
|---|---|---|
| 1 | 콤보 노드 클립이 제자리 재생이 아님 / 무기 본 커브 없음 | `SlashPathAnalyzer`가 이미 판정 |
| 2 | 콤보 변주 수 ≠ 노드 수 | `Pattern` 586-599 경고 |
| 3 | 노드 적 클립 없음 → 기본 반응 / 커브 없음 → 1.5m / 커브 첫 키가 첫 노드보다 늦음 | `HitClipOf`, A-0, A-6 |
| 4 | 마지막 노드 절단면 없음 → 적 기본 절단 세트 / 평면이 굽힌 세트와 안 맞음 | `ResolveDeathSet`, `SliceMatch` |
| 5 | 결과 조건 큐가 마지막 노드보다 이름 | `Pattern.OnValidate` |
| 6 | 이 패턴을 쓰는 채보 0개 | 채보 스캔 |

### B-4. 단계
- [x] **Step B-1: 창 골격** — `PatternStudioWindow`(`Tools/Pattern Studio`), 머리줄, 왼쪽 흐름·자원 목록, 아래 점검 목록. 패널 베이스 `StudioPanel`(추상: `OnEnable / OnDisable / OnGUI(Rect) / Update / CollectIssues`)과 공유 상태 `StudioContext`(선택 패턴·클립·스크럽 시각·`Changed` 이벤트·`Focus(단계, 패턴)`). *구현 메모: 점검은 패널별 `CollectIssues`가 아니라 정적 `StudioChecks` 하나로 모았다(규칙이 패턴만 보고, 사이드바가 여섯 단계를 한 번에 물어 캐시가 필요했다). 공유 상태는 별도 `StudioContext` 대신 창 자신(`PatternStudioWindow.CurrentPattern`·`SharedScrubTime`)과 패널 가상 멤버(`ContextPattern`/`ApplyContextPattern`/`ScrubTime`)로 했다.*
- [x] **Step B-2: 기존 창을 패널로 이전(동작 불변)** — 8개 창의 본문을 패널로 옮긴다. **본문 로직 0줄 변경**이 기준(`EditorWindow` 멤버는 호스트에 위임). 한 창씩 옮기고 컴파일 + 열어서 기존과 같은지 확인. `EditorPrefs` 키는 그대로. 옛 `[MenuItem]` 8개 제거. *구현 메모: 패널 베이스는 ScriptableObject(`HideFlags.DontSave`)이고 예전 `EditorWindow` 멤버(`position`·`Repaint`·`ShowNotification`·`hasUnsavedChanges`·`saveChangesMessage`·`SaveChanges`)를 같은 이름으로 대신한다 — 각 툴 본문은 `: EditorWindow` → `: StudioPanel`과 `[MenuItem]`/`Open` 제거만 바뀌었다. 클래스 이름은 그대로(`…Window`). 4 절단은 새 패널 `ComboCutPanel`. 무기 본 굽기는 1단계의 버튼이 아니라 자원 항목으로 뒀다(본문 이전만으로 끝난다). 리컴파일 뒤 동작 패널은 `OnEnable`에서 패턴을 다시 읽는다(비직렬화 편집 상태가 비워지므로).*
- [x] **Step B-3: 선택 공유** — 패널의 패턴/클립 선택을 `StudioContext`로. 단계 사이 이동 버튼(콤보 생성 직후 "동작으로", 채보 엔트리에서 "동작으로" 등)은 `Focus` 하나.
- [x] **Step B-4: 점검 목록** — 각 패널의 `CollectIssues`(B-3 표). 고치는 버튼은 기존 기능 호출만(새 편집 로직 없음).
- [~] **Step B-5: 겹치는 UI 하나로** *(부분 — 구현 메모: 마크 편집 위젯 `ClipMarkEditor`(버튼 줄·입력 칸·구간 경고)는 세 툴이 공유한다. 기준 간격 출처는 4벌 모두 `EnemyDirector.DefaultDuelGap`(씬이 없으면 같은 1.5)로 맞췄다. **프리팹 선택 6벌의 통합은 하지 않았다** — 툴마다 뜻이 달라(한 리그 / 플레이어 리그 + 적 정의 목록 / 플레이어·적 짝) 머리줄 하나로 묶으면 본문을 다시 써야 해서 B-2의 '본문 0줄 변경'과 충돌한다. 필요하면 별도 단계로.)* — 마크 편집 위젯 `ClipMarkEditor`(Start/Impact/End + 자동 임팩트 + 추가 임팩트) 하나를 박 라이브러리·키 세트·동작이 공유. 프리팹 선택(6벌)·기준 간격 출처(4벌)는 머리줄 하나로.
- [x] **Step B-6: 동작 편집기 저장 검사 버그** — `IsSynced`에 높이 커브·교전 배치 포함.

---

## Part C — 콤보 저작

- [x] **Step C-1: 콤보 패턴 불러오기** — `동작` 단계가 `HasCombo` 패턴이면 슬롯 선택기에 `콤보 [노드 i]`. 편집 대상은 `comboVariants[i]`의 플레이어 클립과 **적 클립**(비면 키 세트 기본 반응으로 프리뷰).
- [x] **Step C-2: 콤보 타임라인** — 노드 시각은 기존 `NodeRelTime(i)`(미리보기 BPM × 노드 간격 박). 노드별 재생 구간·배속·칼 닿는 시각은 **런타임 `KeySlashPlayback.Resolve`를 그대로 호출**(합성한 `KeySlashInfo`: 정타, 그 노드, 마지막이면 `Deadline`을 넣어 임팩트 고정). 적 반응은 `ResolveEnemy`. 노드 눈금·노드별 클립 막대·칼 닿는 순간 표시.
- [x] **Step C-3: 콤보 프리뷰** — 스크럽 `t`에서 가장 최근에 시작한 노드 클립을 그 배속으로. 적은 그 노드 반응(시작 지연 반영), 교전 적 전원(기존 거울 배우). 거리·높이·배치는 기존 `GapAt`·`HeightAt`·패드 그대로.
- [x] **Step C-4: 구동 구간 경고** — `CurveDriveStart`가 콤보면 첫 노드 시각(지금 −0.5).
- [x] **Step C-5: 콤보 절단(4 절단 단계)** — 마지막 노드 변주의 절단면 유도·굽기. 키 세트 굽기와 같은 함수(`MeshSliceBakerWindow.BakeForPlanes`)를 콤보 변주에도 부른다. 결과는 `comboVariants[last].bladePlanes`. *구현 메모: 키 세트의 굽기 루프를 정적 `KeySlashToolWindow.BakeCuts`로 꺼내 둘이 같이 부른다. 적 클립이 비면 키 세트 기본 반응을 굽기 포즈로 쓴다. 간격은 `DuelGapAt(0)`(임팩트 순간).*
- [x] **Step C-6: 이펙트 시각 공유(D5)** — `동작`과 `이펙트`가 `StudioContext.ScrubTime`을 같이 본다.
- [x] **Step C-7: 저장** — 콤보 적 클립·절단면은 `comboVariants`에, 거리·높이·배치는 기존 `ApplyToPattern`으로.

---

## Part D — 문서
- [x] **Step D-1:** `docs/!Guides/Guide_PatternStudio.md`(작업 흐름 순서대로) 신규. 기존 가이드 9종·`Guide_PatternAuthoringPipeline.md`는 이 가이드를 가리키게 정리.
- [x] **Step D-2:** CLAUDE.md — §1-1(콤보 특별 처치), §11-9(세 번째 시계·기본 1.5m), §11-2(도착 마감), 툴 메뉴 경로.

## Part E — QA
- [x] **Step E-1:** `game-qa-tester` → `docs/PatternStudio/QA_PatternStudio.md`. 중점: 커브 있는 공격 패턴 8개의 화면 변화, 커브 없는 패턴의 1.5m, 히트스톱 중 미끄러짐, 끝 키 음수 커브 다음 패턴, 다수 교전 콤보(전원 반응·전원 절단), 패널 이전 뒤 각 툴 회귀.

---

## 범위 밖
- 동작·이펙트·절단 3D 프리뷰를 `ClipMarkPreview` 하나로 합치기(화면이 바뀌어 별도 주제).
- 노드별 조각 시계(Research 안 (b)).
- 콤보 클립의 추가 임팩트 히트스톱.


---

## QA 후속 수정 (QA_PatternStudio.md)
- [x] **BUG-2** — D3 도착 마감 조건이 `cue.finisher`만 보던 것을 실제 예약 조건(특별 처치 && 사슬 전체 정타, 콤보 제외)으로 맞췄다(`EnemyDirector.BindReservation`).
- [x] **BUG-4** — 점검 추가: 거리 커브 첫 키가 첫 노드(120 BPM·1박 가정)보다 늦음 / 마지막 칼의 면으로 구운 세트가 정의마다 있는지(`SliceMatch.ScoreSet` ≤ 15) / 결과 조건 이펙트 큐가 마지막 노드보다 이름(`Pattern.OnValidate`와 같은 판정).
- [x] **BUG-5** — 콤보 Impact를 트림 시작에 찍어도 0으로 바꾸지 않고 그대로 저장한다(절단 유도가 막히지 않게).
- [x] **BUG-6** — 지운 `DuelBaseDistance()`를 가리키던 CLAUDE.md·주석 정리.
- [x] **O-2** — 마지막 노드 적 클립이 비었을 때의 점검 문구를 사망 경로(EnemyDeath 또는 사망 동작 없음)로 고쳤다.
- [ ] **재검증 남음** — Pattern Studio 10페이지·이전된 툴 8종의 UI 회귀(TC-18~24), 유닛테스트(TC-25): QA 중 에디터가 응답하지 않아 실행하지 못했다. 위 수정은 `dotnet build`(Assembly-CSharp-Editor) 오류 0개까지만 확인.
