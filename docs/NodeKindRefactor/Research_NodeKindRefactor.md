[대외비] 외부 배포 금지

# Research — NodeKindRefactor (새 노드 종류가 들어갈 자리 만들기)

## 0. 목적과 범위

- **목적**: 새 노드 종류(docs/InputVariety — 패리 · 분기 · 페인트 · 동시 누르기 · 홀드)를 하나 더할 때 **고칠 곳이 한 군데로 모이게** 한다.
- **동작은 하나도 바꾸지 않는다.** 일반 노드와 연타가 리팩토링 전과 같게 돌아야 한다.
- **범위**: 새 노드가 지나가는 길만.
  1. 노드 종류를 한 곳에서 정의한다.
  2. `PatternHandler`의 판정부를 정리한다.
  3. 레인 표시에 무엇을 띄울지 정하는 곳을 하나로 모은다.
  4. 판정 페이로드를 만드는 곳을 정리한다.
- **범위 밖**: `EnemyDirector`(3,223줄) · `CharacterActionPlayer`(1,961줄) 파일 분할, 연출 로직 정리, 에디터 툴 UI 개편.

> 노드 종류: 같은 박 하나를 어떤 입력으로 처리하는가의 규칙. 지금은 일반 노드와 연타(`Pattern.isMash`) 둘이다.

---

## 1. 현재 상태 — 노드 종류는 `bool isMash` 하나다

- `Pattern.isMash`(`Pattern.cs:111`, 직렬화 bool) → `Pattern.IsMash` · `ActivePattern.IsMash`.
- 연타 데이터: `mashTargetHits` · `mashStrikes` · `MashInputDeadlineLead`.
- **노드 종류를 묻는 곳이 74곳이다**(런타임 38 + 에디터 36). 각 파일이 `IsMash`를 직접 묻고 그 자리에서 규칙을 정한다.

| 파일 | 곳 | 파일 | 곳 |
|---|---|---|---|
| `UI/PatternHandler.cs` | 18 | `Character/Editor/PatternActionEditorWindow.cs` | 10 |
| `ChartGen/ChartPlayer.cs` | 4 | `ChartGen/Editor/PatternChartWindow.cs` (+`.Loop`) | 15 |
| `Pattern/ActivePattern.cs` | 3 | `Effect/Editor/PatternEffectWindow.cs` (+`.Library`) | 5 |
| `Enemy/EnemyDirector.cs` | 3 | `ChartGen/Editor/SingleNoteMigration.cs` | 3 |
| `Score/ScoreDirector.cs` | 2 | `Studio/Editor/StudioChecks.cs` | 2 |
| `Character/PlayerCombatMover.cs` | 2 | `ChartGen/Editor/PatternTemplateLibrary.cs` | 1 |
| `Character/CharacterActionPlayer.cs` | 2 | | |
| `Pattern/Pattern.cs` · `HitStopDirector` · `PatternDrillStep` · `ExploreEnemyProfile` | 각 1 | | |

새 노드 종류를 `bool` 하나 더 두는 식으로 더하면, 이 74곳을 전부 다시 읽고 "새 종류는 여기서 어떻게 되나"를 판단해야 한다.

---

## 2. 74곳이 실제로 묻는 질문 (런타임 38곳 분류)

`IsMash`는 하나지만 묻는 **질문은 여러 개**다. 같은 질문을 여러 곳이 따로 계산한다.

### Q1. 이 패턴의 노트 수는? — 3곳, **중복 공식**
| 곳 | 코드 |
|---|---|
| `ChartPlayer.NotesOf` (444) | `IsMash ? MashTargetHits : AllData.Count` — 적 체력 |
| `ScoreDirector` (167) | 같은 식 — 곡 전체 노트 수 |
| `ScoreDirector` (364) | 같은 식 — 패턴 완료 때 뺄 노트 수 |

`ScoreDirector:362` 주석: "CountChart의 총량 계산과 짝을 이룬다 — 하나만 고치면 달성도가 1을 못 넘거나 넘어 버린다." **세 곳이 같아야 하는데 강제하는 곳이 없다.**

### Q2. 채보 시각이 몇 개인가? — 2곳, 중복
| 곳 | 코드 |
|---|---|
| `PatternHandler.SetPattern` (471·475) | `IsMash ? 2 : AllData.Count` — 시각 수 검사 |
| `PatternDrillStep` (363) | 연타면 `{cursor, cursor + mashWindow}` 두 개 |

### Q3. 노드마다 반응이 나가는가? — 7곳
연타는 노드 단위 반응(키 반응 · 히트스톱 · 합 · 콤보 예정 시작)이 없고 `OnMashHit`가 대신한다.
| 곳 | 빠지는 것 |
|---|---|
| `EnemyDirector.PlayKeyReaction` (2380) | 적 키 반응 |
| `HitStopDirector.HandleKeySlash` (222) | 노드 히트스톱 |
| `CharacterActionPlayer.HandleExchangeCue` (1596) | 플레이어 합 |
| `PatternHandler.EmitInputCue` (897) · `EmitFallbackCues` (913) · `EmitComboNodeCues` (932) | 합 신호 · 콤보 예정 시작 |
| `Pattern.HasExchange` (239) | 합 유무 |

### Q4. 마무리 일격이 창 끝에 묶여 있는가? (결정타 예약 규칙) — 6곳
연타는 결정타가 "특별 처치 전용"이 아니라 늘 창 끝 마무리 일격이다(§2-1).
| 곳 | 하는 일 |
|---|---|
| `CharacterActionPlayer` (1275) | 결정타 예약을 특별 처치로 제한하는 규칙에서 연타 제외 |
| `PlayerCombatMover.UsesWorldClock` (250) · (315) | 거리 커브 시계 선택 |
| `EnemyDirector` (2024) | 도착 마감을 첫 노드로 당기는 규칙에서 제외 |
| `EnemyDirector` (2013) | 반대로 연타는 도착 마감을 첫 노드로 당긴다 |
| `ChartPlayer` (427) | 특별 처치 후보에서 제외 |

### Q5. 다른 기능과 같이 쓸 수 있는가? (자격) — 3곳
| 곳 | 제외 |
|---|---|
| `ChartPlayer` (592) · (684) | 잔여 삽입 후보 |
| `ExploreEnemyProfile` (76) | 탐색 공격 패턴 |

### Q6. `PatternHandler` 내부 — 판정 · 시각 · 표시 (Q2·Q3 제외 14곳)
| 줄 | 질문 |
|---|---|
| 605·624 | 입력을 어느 처리로 보내나(`HandleMashHit` / `JudgeInput`) |
| 612 · 756 | 채터링 · 승계 직후 무시를 적용하나 |
| 435 | 창이 닫힌 노드를 넘기나(`SkipMissedNodes`) |
| 416 · 420 | 만료 때 레인을 어떻게 떨어뜨리나 |
| 455 | 회수 유예를 주나 |
| 487 · 505 | 링을 노드마다 띄우나, 게이지 하나를 띄우나 |
| 809 · 826 · 828 | 레인 가운데 · 다음 숫자에 무엇을 띄우나 |
| 173 · 174 · 201 | 디버그 강제 입력 · 오토플레이 |

---

## 3. `PatternHandler` 판정부의 현재 모양

```
HandleKey(index, ignoreGuards)
  ├ 가드: IsWithinHandover() [연타 제외] · 같은 키 채터링 [연타 제외]
  ├ pressCount 계산
  ├ if (mash) { HandleMashHit; RaiseKeySlash(Mash); return; }
  └ JudgeInput(index, pressCount, target)
        delta → 창 밖이면 Whiff
        result = Judge(delta)            ← 시간 판정
        matched = index == ExpectedPointIndex   ← 키 판정 (키 하나와만 비교)
        ... 이벤트 4개 · Advance · Complete
```

- **시간 판정과 키 판정이 `JudgeInput` 안에 섞여 있다.** 분기(키 둘 중 하나) · 동시 누르기(키 둘 다) · 패리(Perfect만 성공)가 모두 이 두 줄을 바꿔야 한다.
- `Judge(delta)`는 `private` 메서드라 **유닛 테스트가 없다.** `PatternHandler`는 MonoBehaviour이고 `Pattern/Tests`·`Score/Tests` 어디에도 판정 테스트가 없다.
- 페이로드 생성 위치는 이미 하나씩이다: `NodeJudgedInfo` 700줄, `KeySlashInfo` 718줄(`RaiseKeySlash`) · 940줄(콤보 예정 시작), `MashHitInfo` 785줄. 에디터 툴(`PatternActionEditorWindow` · `PatternEffectWindow`)과 `KeySlashTestBench`도 `KeySlashInfo`를 직접 만든다.

## 4. 레인 표시의 현재 모양

- `PatternHandler`가 `KeyLaneView`를 **11곳에서 직접 부른다.** 무엇을 띄울지 결정이 흩어져 있다.
  - `UpdateLane` (809): 연타면 `SetMashCount`, 아니면 `Show(ExpectedPointIndex)`
  - `NextLaneKey` (826·828): 다음 숫자. 연타면 `null`
  - `JudgeInput`: `Cut(KeyText, index, matched, perfect)`
  - `HandleMashHit`: `Cut(null, ...)` · `SetMashCount(..., punch)`
  - `SkipMissedNodes` · `ExpireOverduePatterns`: `Drop(KeyText)` / `Drop(null)`
- `KeyLaneView` API는 **문자열 하나**(`SetText`) 기반이다: `Show(int)`, `SetMashCount(int, bool)`, `SetNext(int?)`, `Cut(string, int, bool, bool)`, `Drop(string)`.
- 다른 파일은 `KeyLaneView`를 부르지 않는다(주석 언급뿐).

---

## 5. 안전망 — 지금 없는 것

| 항목 | 상태 |
|---|---|
| 판정(시간 · 키) 유닛 테스트 | **없음** |
| 노트 수 공식 테스트 | **없음**(`ScoreMath` 테스트는 있지만 노트 수 계산은 `ScoreDirector` 안) |
| 연타 동작 회귀 | `docs/MashNote` QA 기록뿐, 자동 테스트 없음 |
| 플레이 회귀 | 오토플레이(`debugAutoPerfect`) + 디버그 강제 입력(Perfect/Good/Miss/변칙타)이 있다 |

**동작이 같다는 것을 증명할 수단이 먼저 필요하다.** 후보:
- (a) 판정 규칙을 순수 함수로 `Pattern/Core`(asmdef, 테스트 가능)에 빼고 테스트를 단다.
- (b) 리팩토링 전에 기준 곡 하나를 오토플레이 · 디버그 입력으로 돌려 **이벤트 순서와 점수 결과를 기록**하고, 리팩토링 뒤 같은 결과인지 비교한다.

---

## 6. 정리 방향 (Plan 후보)

### R1. 노드 종류를 enum 하나로
- `Pattern`에 노드 종류 enum을 둔다(일반 = 0, 연타 = 1). 새 종류는 **끝에 붙인다**(서수가 직렬화 키).
- ⚠ **직렬화 이관**: `bool isMash` → enum은 Unity가 자동으로 옮기지 않는다. 방법은 둘.
  - 옛 bool을 남겨 두고 `OnValidate` 또는 `ISerializationCallbackReceiver`에서 enum으로 옮긴 뒤, 일괄 재저장하고 bool을 지운다.
  - 에디터 메뉴로 모든 `Pattern` 에셋을 한 번 변환한다(`SingleNoteMigration`과 같은 1회성 관용구).
- `IsMash`는 `Kind == 연타`로 남긴다. 74곳을 한 번에 바꾸지 않아도 되게.

### R2. 질문별 속성을 `Pattern`에 모은다
§2의 Q1~Q5를 `Pattern`의 속성 하나씩으로 만든다. 각 호출부는 `IsMash` 대신 그 질문을 묻는다.
| 질문 | 대략의 모양 | 바뀌는 곳 |
|---|---|---|
| Q1 노트 수 | `NoteCount` | `ChartPlayer.NotesOf` · `ScoreDirector` 2곳 |
| Q2 채보 시각 수 | `ChartTimeCount` | `PatternHandler.SetPattern` · `PatternDrillStep` |
| Q3 노드 반응 유무 | `HasNodeReactions` | 7곳 |
| Q4 창 끝 마무리 일격 | 이름 정해야 함 | 6곳 |
| Q5 자격 | 기존 술어에 포함하거나 개별 속성 | 3곳 |

- 새 종류를 더하면 **이 속성들의 `switch`만** 고친다. 호출부는 안 건드린다.
- Q4 대조 결과(곳마다 원래 식을 읽었다):

  | 곳 | 연타를 빼는 이유 | "결정타를 늘 예약한다"로 합쳐지나 |
  |---|---|---|
  | `CharacterActionPlayer` (1275) | 연타는 결정타가 특별 처치 전용이 아니다 | 예 — 그 정의 자체 |
  | `PlayerCombatMover` (250) | 결정타 예약이 있으면 세계 시계를 안 쓴다 | 예 |
  | `PlayerCombatMover` (315) | 결정타 이전 구간 규칙 | 예 |
  | `EnemyDirector` (2024) | 결정타 예약이 없는 공격 패턴만 첫 노드로 당긴다 | 예 |
  | `ChartPlayer` (427) | 결정타가 늘 예약되니 특별 처치 후보가 의미 없다 | 예 |
  | `EnemyDirector` (2013) | 연타는 **창이 열리는 순간**이 도착 마감이다(합 패턴과 같은 이유) | **아니오** — 이유가 다르다. `IsMash` 그대로 둔다 |

  → 5곳은 속성 하나(결정타를 늘 예약하는가)로 모으고, 2013 하나는 남긴다.
- Q5 3곳(잔여 삽입 후보 · 탐색 공격 패턴)은 **`IsMash` 그대로 둔다.** 새 노드 종류가 잔여 삽입·탐색에 들어갈 수 있는지는 그 노드를 만들 때 정한다.

### R2-1. 에디터 36곳 — 둘로 나눈다 (사용자 확정)
- **(가) 연타 전용 화면 — 34곳, 그대로 둔다.** 연타 도구·라벨·경고를 켜고 끄는 곳이다(`PatternActionEditorWindow` 연타 클립 도구, `PatternChartWindow.DrawMashWarnings`, `PatternEffectWindow.Library` 연타 칸, `SingleNoteMigration`·`PatternTemplateLibrary`의 연타 건너뛰기 등). `IsMash`가 남으므로 동작한다.
- **(나) 런타임과 같은 질문을 따로 계산하는 곳 — 2곳, 이번에 옮긴다.**
  - `PatternChartWindow.ChainHealth` (137): `IsMash ? MashTargetHits : AllData.Count` = Q1 노트 수. 저작 툴이 보여 주는 적 체력이 게임과 달라지지 않게.
  - `PatternChartWindow.RequiredOnsets` (542): `IsMash ? 2 : AllData.Count` = Q2 시각 수.

### R3. 판정 규칙을 순수 함수로 (`Pattern/Core`)
- 시간 판정(`delta → Perfect/Good/창 밖`)과 키 판정(`눌린 키 ↔ 받는 키`)을 나눠 `Pattern/Core`의 정적 함수로 뺀다. 테스트를 단다.
- 키 판정은 지금 "키 하나와 같은가"다. **받는 키를 목록으로 받는 모양**이면 분기 · 동시 누르기가 이 함수만 넓히면 된다. 단, 목록을 실제로 쓰는 것은 분기 노드 작업이다. 이번에는 길이 1인 목록으로만 부른다.
- `PatternHandler.JudgeInput`은 이 함수를 부르고, 이벤트 내는 일만 한다.

### R4. 입력 분배를 종류별로
- `HandleKey`의 `if (mash) ... return; JudgeInput` → 노드 종류로 `switch`. 가드 2개(채터링 · 승계 무시)의 연타 예외도 종류 속성으로.

### R5. 레인에 무엇을 띄울지 한 곳에서
- `UpdateLane` · `NextLaneKey` · `KeyText`의 종류 분기를 **"이 판정 대상이 레인에 띄울 것"**을 돌려주는 함수 하나로 모은다.
- ⚠ `KeyLaneView` API를 칸 여러 개로 바꾸는 일은 **이번에 하지 않는다.** 두 번째 칸을 쓰는 곳(분기 노드)이 없는 상태에서 미리 만들면 쓰이지 않는 코드가 된다. 분기 노드 Plan에서 한다.

### R6. 페이로드
- 페이로드 생성 위치는 이미 하나씩이다(§3). **이번에 필드를 더하지 않는다** — "어느 키를 골랐나"는 쓰는 곳이 생기는 분기 노드에서 더한다.
- 할 일은 `JudgeInput`이 R3의 결과를 그대로 페이로드에 옮기도록 정리하는 것뿐이다.

---

## 7. 위험

| 위험 | 대응 |
|---|---|
| `isMash` → enum 이관 중 에셋 값이 날아감 | 이관 전후 연타 패턴 에셋 목록·값 비교. 이관 메뉴는 멱등으로 |
| enum 서수를 중간에 끼움 | 새 값은 끝에만(공통 규칙) |
| Q4 예외를 하나로 합치다 뜻이 바뀜 | 곳마다 원래 식과 같은지 표로 대조, 안 맞으면 개별 속성 |
| 판정 순서 변경 — `OnKeySlash`가 판정 이벤트보다 먼저 나가야 한다(§3 입력 계층) | R3 뒤에도 이벤트 순서 그대로. 회귀 기록(§5-b)으로 확인 |
| 플레이 중 리컴파일로 비직렬화 필드 null(§10) | 새 순수 C# 객체를 `Awake`에 만들지 않는다. R3는 정적 함수라 해당 없음 |
| 에디터 툴이 `IsMash`에 기대고 있음 | `IsMash`를 남긴다(R1) |

---

## 8. Plan에서 정할 질문

1. ~~enum 이관 방식~~ → **확정: 1회성 메뉴로 일괄 변환**(`SingleNoteMigration` 관용구).
2. ~~회귀 기록~~ → **확정: 만든다**(§5-b). 리팩토링 전에 기준 기록부터 남긴다.
3. ~~Q4를 하나로 합칠지~~ → 대조 완료: 5곳 합치고 `EnemyDirector` (2013)는 남긴다(§6 R2).
4. ~~에디터 36곳~~ → **확정: 런타임과 같은 질문을 계산하는 2곳만 옮기고, 연타 전용 화면 34곳은 둔다**(§6 R2-1).
