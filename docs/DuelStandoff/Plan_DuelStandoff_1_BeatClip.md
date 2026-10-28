# Plan 1 — BeatClip (클립이 몇 박인지 수집하고, 박 수를 배속 ≥ 1로 맞춘다)

상위: `Plan_DuelStandoff.md`(공통 결정 · 박 → 배속 식) · 근거: `Research_DuelStandoff.md` §7

## 목표

1. **수집** — 애니메이션 클립마다 트림 길이와 "기준 BPM에서 몇 박인가"를 자동으로 모은다.
2. **지정** — 원하는 박 수가 있으면 그 값을 적는다. **배속 1보다 느려지는 값은 받지 않는다**(최대 박 = 자연 박 내림).
3. **분류** — 클립마다 **속성(공격/수비)**을 지정한다.
4. **공급** — 그렇게 정한 클립을 Plan 2·3의 패턴 배치 툴(`Pattern Action Editor`)이 **슬롯이 요구하는 속성으로 걸러** 골라 쓰고, 빈 칸은 한 번에 채운다.

## 설계 결정

### D-1. 박 수는 `ClipAlignment`에 필드 하나로 붙는다

- `ClipAlignment.beats`(float, 기본 0 = 박 지정 없음). **새 타입을 만들지 않는다** — 교환 클립도 결국 클립 + 트림 + 배속이고, 그 묶음이 이미 `ClipAlignment`다.
- **읽는 곳은 교환 클립 재생 경로뿐**이다(Plan 2·3). 임팩트 정렬 슬롯(`PlayerAttack` 등)은 이 값을 무시한다 — 그쪽 배속은 임팩트가 정한다(§6). `OnValidate`가 정렬 슬롯에 `beats > 0`이 찍혀 있으면 경고한다(오해의 유일한 진입점이라 — §6-1의 리드인 `ImpactTime` 경고와 같은 관용구).

### D-2. 수집 결과는 라이브러리 에셋 하나에 산다

- `BeatClipLibrary`(ScriptableObject, `Assets/04. Datas/BeatClips/BeatClipLibrary.asset`) — `List<BeatClipEntry> entries` + `referenceBpm`(기본 120) + `beatStep`(기본 0.25 — 상위 Plan '박 → 배속').
- `BeatClipEntry`(직렬화 클래스) — `ClipAlignment alignment` + `BeatClipRole role`(D-5). 속성은 **라이브러리 원소에만** 산다 — 패턴으로 복사되는 것은 `alignment`뿐이다(아래 D-5의 근거).
- **패턴은 값을 복사해 가되, 라이브러리와 '연결'된 채로 남는다** — 라이브러리를 고치면 그 원소를 쓰는 패턴이 **자동으로 따라 바뀐다**(D-7). 런타임은 지금처럼 패턴 안의 `ClipAlignment` 값만 읽는다 — 연결과 동기화는 **에디터 전용**이라 런타임에 라이브러리 참조·간접 조회가 0개다(패턴이 원소를 직접 참조하면 재생 경로 전부가 라이브러리를 거쳐야 한다).
- `BeatClipEntry.id`(string GUID) — 원소가 만들어질 때 한 번 정해지고 **절대 안 바뀐다**. 이름·클립·순서가 바뀌어도 연결이 유지되는 유일한 키다(같은 클립을 트림만 달리해 두 원소로 둘 수 있어 클립 참조로는 못 가른다).
- `ClipAlignment.libraryEntryId`(string, 비면 = 라이브러리와 무관한 손 저작 슬롯). 고르기 팝업·빈 칸 채우기가 값과 함께 기입한다. 런타임은 안 읽는다.

### D-3. 박 계산은 순수 함수 하나에 모인다

`Pattern/Core/BeatClip.cs`(asmdef `Pattern.Core`, 테스트됨). **런타임(Plan 2·3)과 툴이 같은 함수를 부른다**(`DuelGap`·`ClipSequence`와 같은 자리·같은 규율).

```csharp
public static class BeatClip
{
    public static float BeatSeconds(float bpm);                                   // 60 / bpm, bpm <= 0이면 0
    public static float NaturalBeats(float seconds, float bpm);                   // seconds / BeatSeconds
    public static float MaxBeats(float seconds, float bpm, float step);           // 배속 >= 1을 만족하는 최대 박(step 내림), 못 채우면 0
    public static float PlaySpeed(float seconds, float beats, float bpm);         // max(1, seconds / (beats * b)), beats <= 0이면 1
    public static bool  FitsAt(float seconds, float beats, float bpm);            // beats * b <= seconds (배속이 1로 클램프되지 않는가)
}
```

- `seconds`는 `ClipSequence.AuthoredDuration(element)` 그대로(트림 길이 ÷ 저작 배속). **새 길이 개념이 없다.**
- **한 박도 못 채우는 짧은 클립**(`MaxBeats == 0`)은 박을 지정할 수 없다 — 배속 1로 재생되고 다음 노드가 끊는다. 툴이 `한 박 미만`으로 표시한다.

### D-4. 툴은 하나 — `Tools/Beat Clip Tool`

`Assets/02. Scripts/Pattern/Editor/BeatClipToolWindow.cs`.

```
[라이브러리: BeatClipLibrary ▼]  기준 BPM [120]  박 단위 [0.25]
[수집] 폴더: 05. Animations/Actions (하위 포함, _Backup 제외)   [패턴에 쓰인 클립도 수집]
보기: [전체 | 공격 | 수비 | 미지정 3]
──────────────────────────────────────────────────────────────────────────────────────
 클립               속성       트림(초)   자연 박   최대 박   지정 박   배속    곡 검사
 Samurai_Slash_01   [공격 ▼]   0.72      1.44     1.0      [1.0]    1.44    OK
 Katana_Cut_R       [공격 ▼]   1.10      2.20     2.0      [1.5]    1.47    느린 곡 2개(90 BPM 이하)
 Guard_Tick         [수비 ▼]   0.18      0.36     -        -        1.00    한 박 미만
```

- **속성은 표에서 행마다 고르고, 여러 행을 선택해 한 번에 지정할 수 있다**(`선택 → 공격` / `선택 → 수비`). 보기 탭이 속성으로 걸러 미지정을 정리하기 쉽게 한다.
- **수집은 멱등이다** — 이미 있는 클립은 트림·지정 박·속성을 건드리지 않고, 없는 클립만 추가한다(`Setup Materials`·`Extract Prefabs`와 같은 규율, §13). FBX 서브 클립도 `AssetDatabase.FindAssets("t:AnimationClip")`로 같이 잡힌다.
- **지정 박 입력은 `MaxBeats`로 클램프한다** — 배속 ≥ 1 원칙이 입력 단계에서 강제된다. 0이면 "자연 길이 그대로"(배속 1).
- **곡 검사** — 프로젝트의 `SongChart`를 전부 훑어 `FitsAt`가 거짓인 곡(= 그 곡에서는 배속 1로 떨어져 클립이 일찍 끝나는 곡)을 센다. 박은 패턴에 사는데 BPM은 곡이 정하므로, **"이 박 수는 몇 BPM까지 성립하는가"를 숫자로 보여 주는 유일한 자리**다.
- 트림은 숫자 필드(시작·길이)만 준다. 정밀 트림은 기존 `Pattern Action Editor` 몫이다.

### D-5. 속성(공격/수비)은 라이브러리가 들고, 슬롯이 요구한다

```csharp
public enum BeatClipRole { Unassigned = 0, Attack = 1, Defense = 2 }   // 명시 정수 — 서수가 직렬화 키
```

- **공격** = 칼을 내는 동작(베기·밀어붙이기·견제), **수비** = 칼을 받는 동작(막기·밀림·튕겨남). 누가 재생하는지(플레이어/적)는 속성에 넣지 않는다 — 둘 다 Humanoid라(§11-7) 같은 클립을 양쪽이 쓸 수 있다.
- **슬롯마다 요구하는 속성이 정해져 있다** — 이 표가 '간단한 배정'의 전부다(`BeatClipRoles.For(slot)`, 툴 전용 정적 표):

| 슬롯 | 공격 패턴(`Attacker.Player`) | 방어 패턴(`Attacker.Enemy`) | 근거 |
|---|---|---|---|
| 플레이어 합 원소(`playerExchangeClips`, Plan 2) | 공격 | 수비 | 공격 패턴: 노드를 맞혔다 = 플레이어가 벤다 / 방어 패턴: 적의 칼을 받아낸다 |
| 적 합 원소(`enemyExchangeClips`, Plan 3) | 수비 | 공격 | 그 반대편 — 한 노드에서 두 배우의 속성은 언제나 반대다 |
| 밀림 짝 `player`(`ExchangeMissSet`, 상위 Plan) | 수비 | 놓쳤다 = 플레이어가 밀린다 |
| 밀림 짝 `enemy` | 공격 | 적이 밀어붙인다 |
| 견제(`EnemyFeint`, Plan 3 D-2) | 공격 | 적이 첫 노드를 겨눈다 |

- 요구 속성은 **슬롯 + 그 패턴의 `Attacker`**로 정해진다(`BeatClipRoles.For(slot, attacker)`). 역할을 바꾸면(공격 ↔ 방어) 이미 채운 칸의 속성이 반대가 되므로 액션 에디터가 `속성이 맞지 않는 칸 N개`를 표시한다(지우지는 않는다).
- **패턴의 `ClipAlignment`에 속성 필드를 두지 않는다** — 패턴 안에서는 **슬롯이 곧 속성**이라(위 표) 두면 "공격 슬롯에 수비 표시가 붙은 원소"가 표현 가능해진다. 속성이 필요한 곳은 '고를 때'뿐이고 고르는 곳은 라이브러리다.
- `Unassigned`는 수집 직후의 기본값이다(수집 멱등 — D-4). 미지정 클립은 걸러진 목록에 안 나오고, 툴 표 상단에 `미지정 N개`로 센다.
- `>>>` 공격/수비 외에 칸이 더 필요하면(예: 견제를 공격과 나누기) enum 끝에 추가하고 위 표 한 줄만 바꾼다.

### D-6. 배정 도우미 — `Pattern Action Editor`가 부르는 에디터 함수 둘

`Assets/02. Scripts/Pattern/Editor/BeatClipAssign.cs`(정적, 에디터 전용). Plan 2·3의 배치 UI와 밀림 세트 인스펙터가 **같은 함수를** 부른다.

1. **고르기 팝업** — `BeatClipAssign.Popup(rect, role, current)` : 그 속성의 라이브러리 원소만 이름순으로 보이는 드롭다운. 고르면 `alignment`를 **값 복사하고 원소 `id`를 `libraryEntryId`에 기입**한다(D-2 · D-7). 항목 옆에 그 클립의 `최대 박`을 같이 찍어 노드 간격에 들어가는지 고르기 전에 보인다.
2. **빈 칸 채우기** — `BeatClipAssign.FillEmpty(slots, role, gapBeats)` : 비어 있는 칸만, 그 속성의 원소 중에서 채운다(이미 있는 칸은 안 건드린다 — 손으로 고른 것을 덮지 않는다).
   - 후보 우선순위: `MaxBeats ≥ gapBeats`인 것(배속 ≥ 1로 노드 간격을 꽉 채운다) → 없으면 `MaxBeats`가 가장 큰 것.
   - **한 번 채우는 안에서 같은 클립을 겹쳐 쓰지 않는다**(후보가 모자라면 그때만 다시 쓴다) — 상위 Plan '밀림 짝'의 "다른 애니메이션" 규칙과 같은 결.
   - 채운 원소의 `beats` = `min(gapBeats, MaxBeats)`. 박을 못 채운 칸은 노란 표시.
   - Undo 한 번으로 되돌린다(`Undo.RecordObject`).
- **선택은 무작위다** — 누를 때마다 후보 안에서 새로 뽑는다(`UnityEngine.Random`). 버튼만으로 채운 패턴들 사이에 클립이 고르게 퍼지게 하려는 것이다(결정적 순서면 모든 패턴이 이름순 앞쪽 클립만 받는다). 결과가 마음에 안 들면 Undo 후 다시 누른다.
  - 무작위는 **후보 안에서만** 돈다 — 위 우선순위(박을 채우는 클립 먼저)와 '한 번 안에서 중복 없음'은 그대로다. 채워진 칸은 덮지 않으므로 손으로 고른 칸은 다시 눌러도 안 바뀐다.

### D-7. 라이브러리 변경은 자동으로 패턴에 퍼지고, 못 퍼진 것은 계속 알린다

`Assets/02. Scripts/Pattern/Editor/BeatClipSync.cs`(에디터 전용).

**어느 필드가 누구 것인가** — 이것이 동기화의 전부다:

| 필드 | 주인 | 동기화 |
|---|---|---|
| 클립 · 트림 시작/끝 · 저작 배속 | **라이브러리** | 라이브러리 값으로 덮는다 |
| `beats`(지정 박) | **슬롯** — 같은 클립도 노드 간격마다 다른 박을 쓴다(D-6 `빈 칸 채우기`) | 안 덮는다. 단 새 트림에서 `MaxBeats`를 넘으면 **클램프**하고 알린다 |
| `ImpactTime`·`extraImpactTimes` | 합·밀림 원소에서는 안 쓴다(Plan 2 D-3) | 손대지 않는다 |

**자동 반영(즉시)**
- 라이브러리 원소가 바뀌면(툴 편집 · 인스펙터 편집 둘 다 — `BeatClipLibrary.OnValidate` → `EditorApplication.delayCall`로 한 프레임 모아서) 그 `id`를 가진 슬롯을 **템플릿 폴더의 모든 `Pattern`과 모든 `ExchangeMissSet`**에서 찾아 라이브러리 소유 필드를 덮고 저장한다. Undo 한 번으로 라이브러리 수정과 함께 되돌아간다(`Undo.RecordObjects`를 한 그룹으로).
- **콘솔 로그 한 줄 + 패턴별 줄**: `[BeatClip] 'Katana_Cut_R' 변경 → 패턴 3개 · 슬롯 5개 동기화` 와 그 아래 `  P_Zigzag3 · 합 [노드 1]` 식. 로그의 컨텍스트 오브젝트가 해당 에셋이라 **클릭하면 Project 창에서 그 패턴이 핑된다.** 박이 클램프된 슬롯은 같은 줄이 `LogWarning`으로 나온다(`박 2.0 → 1.5로 줄임`).

**영구 알림 — 동기화가 안 된 슬롯이 있는 한 사라지지 않는다**

'어긋남'은 저장하지 않고 **매번 다시 계산한다**(연결 id가 있는 슬롯의 라이브러리 소유 필드가 원소 값과 다른가 · 그 id의 원소가 라이브러리에 없는가). 저장하면 고친 뒤에도 표시가 남는 부류가 생긴다. 생기는 경우는 셋뿐이다 — 원소가 **삭제**됨 · 패턴 에셋이 저장되지 못함(읽기 전용·버전 관리 잠금) · 자동 반영 전에 컴파일/임포트가 끊김.
- **에디터를 열 때·스크립트 컴파일 뒤마다**(`[InitializeOnLoad]`) 검사해 어긋남이 있으면 `LogWarning` 한 줄(`[BeatClip] 라이브러리와 어긋난 슬롯 N개 — Tools/Beat Clip Tool에서 모두 동기화`). 고칠 때까지 **매번** 다시 뜬다.
- **`Tools/Beat Clip Tool` 상단 배너**: `어긋난 슬롯 N개 · 삭제된 원소를 쓰는 슬롯 M개 [모두 동기화] [목록]`. `목록`은 패턴·슬롯별 행과 `이 슬롯 동기화` / `연결 끊기` 버튼.
- **Pattern Action Editor**: 그 패턴에 어긋난 슬롯이 있으면 상단 HelpBox, 해당 칸 옆에 `라이브러리와 다름 [동기화]`.
- **삭제된 원소**는 자동으로 지우지 않는다 — 값은 그대로 두고(재생은 계속 된다) 위 세 곳에 `라이브러리에 없음 [다른 원소 고르기] [연결 끊기]`로 남는다.

**손으로 고친 슬롯** — 연결된 슬롯의 라이브러리 소유 필드는 Pattern Action Editor에서 **읽기 전용**으로 그린다. 고치려면 `연결 끊기`(id를 비운다 — 그 슬롯은 손 저작이 되어 이후 동기화 대상에서 빠진다). 그래서 정상 저작 흐름에서는 어긋남이 생기지 않고, 위 알림은 사고에만 뜬다.
- ⚠ 인스펙터에서 `Pattern` 에셋을 직접 고치는 길은 막지 못한다 — 그 경우가 곧 '어긋남'이고 영구 알림이 잡는다.

## 단계

- [x] **Step 1 — 순수 계산** `Pattern/Core/BeatClip.cs` + `Pattern/Tests/BeatClipTests.cs`
  - 테스트: 왕복(`PlaySpeed(L, NaturalBeats(L, bpm), bpm) == 1`) · 배속 하한(박을 늘려도 1 미만 금지) · `MaxBeats`가 step 내림이고 `FitsAt`을 만족 · `bpm <= 0`·`beats <= 0` 가드 · 한 박 미만이면 0.
- [x] **Step 2 — `ClipAlignment.beats`** 필드 + 게터 `Beats` + `EditorAssign` 오버로드(툴 기입용).
  - `Pattern.OnValidate` — 정렬 슬롯(`PlayerAttack`·`PlayerParry`·`EnemyAttack`·`EnemyHit`·`EnemyParry`·`EnemyDeath`)에 `beats > 0`이면 경고. 견제(`EnemyFeint`)는 Plan 3에서 박을 쓰므로 제외.
- [x] **Step 3 — `BeatClipLibrary`** ScriptableObject(`PatternSpace`) + `BeatClipEntry` + `BeatClipRole`(D-5) + 에셋 1개 생성.
- [x] **Step 4 — `Tools/Beat Clip Tool`** 창: 수집 · 표 · 속성 열(행별 · 다중 선택 일괄) · 보기 탭 · 지정 박 클램프 · 곡 검사 · 정렬(이름/자연 박/속성).
  - 수집 폴더 기본값 `Assets/05. Animations/Actions`, `_Backup` 경로 제외.
  - `패턴에 쓰인 클립도 수집` — 템플릿 폴더의 모든 `ClipAlignment.Clip`을 추가(트림까지 복사 — 이미 저작된 트림이 가장 정확한 출발점이다).
- [x] **Step 4-b — 배정 도우미** `Pattern/Editor/BeatClipAssign.cs`(D-6): 슬롯→속성 표 · 고르기 팝업 · 빈 칸 채우기. `ExchangeMissSet` 커스텀 인스펙터(짝 행마다 `player`=수비 · `enemy`=공격 팝업 + `빈 칸 채우기`)도 여기서 만든다.
- [x] **Step 4-c — 연결·동기화** `BeatClipEntry.id`(생성 시 GUID, 기존 원소는 수집 시 채움) · `ClipAlignment.libraryEntryId` · `BeatClipSync`(D-7: 자동 반영 + 로그 · 컴파일마다 검사 경고 · 툴 배너 · 액션 에디터 HelpBox · 연결 끊기 · 연결된 칸 읽기 전용).
- [x] **Step 5 — 문서**: `docs/!Guides/Guide_BeatClipTool.md` · CLAUDE.md 폴더 구조와 §6-1에 한 줄.
- [x] **Step 6 — QA**(`game-qa-tester`): 수집 멱등(두 번 눌러도 개수 불변·지정 박·속성 유지) · 클램프 · 곡 검사 수치 수동 대조 2건 · 공격 슬롯 팝업에 수비/미지정 클립이 안 나옴 · 빈 칸 채우기가 채워진 칸을 안 덮고 한 번 안에서 중복이 없음 · 여러 번 눌러(Undo 사이) 후보 전체가 고르게 나옴 · Undo 한 번에 복구 · 라이브러리에서 트림을 고치면 그 원소를 쓰는 패턴 전부(밀림 세트 포함)가 바뀌고 로그가 패턴 수만큼 찍힘 · 트림을 줄여 박이 넘치면 클램프 + 경고 · 원소 삭제 → 값은 유지, 컴파일할 때마다 경고가 다시 뜸 · 패턴 에셋을 읽기 전용으로 두고 수정 → 배너에 어긋남 표시 · `연결 끊기` 뒤 라이브러리를 고쳐도 그 슬롯은 안 바뀜.

## 하지 않는 것

- 클립 프리뷰 재생 — 박 감각 확인은 Plan 2의 배치 툴이 노드 간격과 함께 보여 준다(그쪽이 실제로 쓰이는 모습과 같다).
- BPM 자동 감지 — 기준 BPM은 손으로 넣는다(`SongChart.bpm`도 손으로 넣는 값이다).
