# Research — PatternStudio (콤보 거리·교전 인원 + 저작 툴 통합)

> 요청: ① 콤보 패턴에서 **적과의 거리(시간에 따라 변함)**와 **적 수**를 저작·재생할 수 있게 한다(방식 B). ② 툴이 너무 많아 난잡하니 **하나로 보기 좋게 통합**한다.
> 경로는 `Assets/02. Scripts/` 기준. 줄 번호는 조사 시점(커밋 `42701fb1`) 기준.

---

## 1. 콤보 거리 커브가 지금 안 도는 이유

### 1-1. 근본 원인 — 커브 시계가 결정타에만 있다
`PlayerCombatMover.TickCurveDrive`(243-262)는 `ResolveCurveTime`(274-293)이 시각을 줄 때만 플레이어를 움직인다. 시각의 출처는 둘뿐이다.

| 출처 | 조건 | 콤보에서 |
|---|---|---|
| `CharacterActionPlayer.DuelCurveTime`(328-337) — 결정타 재생 헤드 | `PlayingImpactAlignTime ≈ curveImpactTime` | **NaN** — 키 베기는 `PlaySlot(continuesSequence:false)`(1621-1622)라 `playingImpactAlignTime = NaN`(1682), `impactAuthored = 0`(1697) |
| `PendingDuelCurveTime`(350-352) — 결정타 예약 | `hasPending` | **false** — `SchedulePendingSuccess`가 `if (!info.Finisher || !chainClean) return;`(1080)에서 `hasPending = true`(1109) 전에 나간다 |

→ 시계가 없어 `TickCurveDrive`가 매 프레임 그냥 return한다. 화면에서는 플레이어가 **커브 첫 키의 간격까지 와서 그대로 선다**(`BuildDuelPlan`이 첫 키를 도착 간격으로 쓰므로). 커브가 상수처럼 동작한다.

**⚠ 콤보만의 문제가 아니다.** KeySlashCombat 이후 결정타는 특별 처치에서만 예약되므로(§1-1), **특별 처치가 아닌 모든 공격 패턴의 거리·높이 커브가 지금 죽어 있다.** 확인: `PlayerCombatMover.logDuelCurve`를 켜면 `DumpCurveLog`(307-314)가 "구동 0F … 차단 gate N"을 찍는다.

### 1-2. 계획 쪽은 이미 "임팩트 기준 월드 시계"를 가정한다
- `CharacterActionPlayer.CurveRelToWorld`(1137-1143): 결정타 슬롯이 비면 `impact + rel`.
- `EnemyDirector.BuildDuelPlan`(1773-1836)이 이것으로 도착 마감(`impact + 첫 키`)과 도착 간격(첫 키 값)을 잡는다.
- 에디터 `PatternActionEditorWindow`의 `t`도 같은 축이다(326-339, `t += dt`).

즉 **재생 쪽 시계만 빠져 있고**, 계획·에디터는 이미 `rel = Time.time − 임팩트`를 쓰고 있다.

### 1-3. 키 베기의 시각 구조 (`KeySlashPlayback.Resolve`, 50-88)
- **일반 노드**: 입력 순간부터 저작 Start로 재생, 칼은 `입력 + (Impact − Start)/배속`에 닿는다 → **입력이 흔들리면(±goodWindow) 같이 흔들린다.**
- **마지막 노드**(60-78): 칼이 **정확히 `Deadline + ImpactOffset`**에 닿도록 시작점을 역산한다 → 입력과 무관하게 임팩트가 고정이다.
- `play.ImpactAt`는 계산되고 버려진다(어디에도 공개되지 않는다).

### 1-4. 시계 후보

| 안 | 방법 | 장점 | 단점 |
|---|---|---|---|
| **(a) 월드 시계** | 결정타 예약이 없으면 `rel = Time.time − curveImpactTime` | 계획(`CurveRelToWorld`)·에디터 `t`와 **1:1로 같은 축** — EnemyDirector 수정 0. 마지막 노드가 같은 임팩트에 고정이라 `t = 0`의 리치가 정확. 소유자 검사·연타 제외·구르기 복귀가 그대로 성립. 가장 작다 | ① 히트스톱 동안 애니는 멈추는데 시계는 흘러 꼬리가 미끄러진다 → 정지 시간 차감 필요 ② 중간 노드는 입력이 이르거나 늦은 만큼(최대 ~0.1~0.2초) 거리와 어긋난다(합 구간이 이미 받아들인 것과 같은 성격) |
| (b) 노드별 조각 시계 | 베기마다 `play.ImpactAt`을 공개, `rel = r_i + (now − ImpactAt_i)` | 모든 노드에서 칼과 거리가 맞는다 | 노드 i의 저작 시각 `r_i`의 출처가 없다(채보마다 노드 간격이 다르다). 입력마다 시계가 튄다(블렌드 필요). 헛손질·건너뛴 노드·변칙타가 구멍을 내 결국 (a)를 폴백으로 둬야 한다. 계획은 여전히 (a) 축 → 두 축 혼합 |
| (c) 가상 결정타 | 콤보 클립을 이어 붙여 결정타 슬롯처럼 취급 | 기존 결정타 파이프라인 전부 재사용 | 키 베기 모델과 정면충돌 — 입력이 아니라 예약으로 재생되어 "입력이 없으면 Idle", 변칙타의 일반 베기, 노드별 적 반응이 깨진다. 회귀 위험 최대 |

### 1-5. 같이 드러난 결함 (커브가 돌기 시작하면 보인다)
1. **`EarliestCutTime` 바닥이 키 베기에 없다**(1149-1161) — `playingImpactAlignTime`이 NaN이라 −∞. 다음 교전 출발 상한(`CutForDeparture` 700-712, `ShouldDeferHandover` 110)이 **마지막 키 베기의 임팩트 전에** 끊을 수 있다. 지금도 모든 키 베기 마무리에 해당한다.
2. **`IsCurveDriving`**(147-155)이 결정타 재생만 본다 → 커브 꼬리 동안 인수인계 보류가 안 된다.
3. **축 뒤집기**(`EnemyDirector.ResolveReservation` 2585-2586)가 커브가 죽어 있는데도 이미 발동한다 → 끝 키가 음수인 콤보는 다음 패턴에서 **플레이어가 적을 관통해 건너간다**(지금 잠복 중).
4. **다수 교전 배치의 원점 불일치** — `EngageSlots`는 오프셋을 **임팩트 순간 플레이어 위치** 기준으로 정의하는데(`Pattern/Core/EngageSlots.cs` 11-13, 에디터 1541-1555), 런타임은 `plan.PlayerPosition`(**커브 첫 키 위치**)을 원점으로 넘긴다(`AssignEngageFormation` 2178). 첫 키 간격 ≠ 임팩트 간격이면 적들이 그 차이만큼 밀려 선다. 결정타 패턴에도 있던 것이지만 커브가 돌아야 보인다.
5. **도착 마감에 콤보가 빠져 있다** — `BindReservation`(2004-2005)은 연타·합 패턴만 `firstNodeTime`으로 당긴다. 커브 첫 키가 첫 노드보다 늦으면 첫 베기들을 **달리면서** 친다.
6. **다수 교전 콤보 = 자동 특별 처치** — `ChartPlayer.cs:323-324`가 다수 교전 공격 처치 엔트리를 전부 `finisher`로 만든다. 사슬이 깨끗하면 `finisherSolo`라 적은 가드로 서고 노드별 반응(`PlayKeyReaction` 2355)·콤보의 적 클립·절단면(`LastNodeVariant` 2382, `LastNodeHitClip` 2391)이 꺼진다. 콤보에 `PlayerAttack`이 있으면 결정타가 마지막 노드를 덮는다.
7. **`PatternActionEditorWindow.IsSynced`**(2294-2302)가 높이 커브·교전 배치를 안 본다 → 그 둘만 고치고 슬롯/패턴을 바꾸면 **경고 없이 버려진다**(현행 버그).
8. **에디터 `CurveDriveStart`**(1233-1243)가 결정타 슬롯이 비면 −0.5를 돌려줘 콤보의 구동 구간 경고가 틀린다.

### 1-6. 히트스톱과 키 베기
- 메인 정지는 `AllCorrect`일 때만(`HitStopDirector.cs:148`), 마지막 키 베기를 실제로 얼린다(`ApplyHitStop` 1288-1312의 `swingActive` 가드 통과).
- 콤보 클립의 `extraImpactTimes`는 키 베기 경로에서 **추가 정지를 안 낸다**(`PlaySlot`이 `playingExtraSpans = null`).

---

## 2. 저작 툴 현황

### 2-1. 창 목록 (실제 창 8개)

| # | 창 | 메뉴 | 단위 | 줄 수 |
|---|---|---|---|---|
| 1 | `PatternActionEditorWindow` | Tools/Pattern Action Editor | 패턴 | 2528 |
| 2 | `SlashPathWindow` (+`.Combo`) | Tools/Slash Path Tool | 클립 / 콤보 생성 | 788 (+헬퍼 1023) |
| 3 | `WeaponBoneBakeWindow` | Tools/Weapon Bone Bake | 클립 | 101 (+514) |
| 4 | `KeySlashToolWindow` | Tools/Key Slash Tool | 키 1~9 세트 | 810 |
| 5 | `BeatClipToolWindow` | Tools/Beat Clip Tool | 클립 라이브러리 | 738 (+516) |
| 6 | `PatternChartWindow` (+`.Loop`) | Tools/Pattern Chart Tool | 곡 | 2619 |
| 7 | `PatternEffectWindow` | Tools/Pattern Effect Tool | 패턴 | 1325 |
| 8 | `MeshSliceBakerWindow` (+`.KeySlash`) | Tools/Mesh Slice Baker | 절단 세트 | 2323 |

그 밖에 인스펙터(`PatternEditor`, `ExchangeMissSetEditor`, `PatternHandlerEditor`, `SequenceRunnerEditor`)와 1회성 메뉴(`SingleNoteMigration`, Story Props 3종)가 있다 — 패턴 저작과 무관하거나 인스펙터라 통합 대상이 아니다.

### 2-2. 겹침

| 겹침 | 위치 |
|---|---|
| **Start/Impact/End 마크 편집 3벌** | Beat Clip `DrawMarkEditor` 641-643 · Key Slash `DrawPlayerMarks` 461-463 / `DrawEnemyMarks` 502-504 · PAE `DrawActorBlock` 2003-2015 |
| **Impact를 쓰는 곳 5곳** | 위 셋 + Slash Path "적용"(`SlashPathAnalyzer.Apply` 543-599) + Beat Clip "패턴에서 마크 채우기" |
| **자동 임팩트 3벌** | Beat Clip `AutoImpact` 678 · Key Slash `AutoImpact` 388 · Slash Path 일괄 적용 |
| **두 배우 프리뷰(임팩트 기준 타임라인) 2벌** | PAE · Pattern Effect. Pattern Effect는 노드 시각·스크럽 범위·포즈 규칙을 재구현했고 거리를 **상수**로 둔다(커브·높이·교전 배치 무시) |
| **3D 프리뷰 구현 4벌** | 공용 `ClipMarkPreview`(Animator+PlayableGraph, 게임과 같다) + PAE·Pattern Effect·Mesh Slice Baker 각자의 `PreviewRenderUtility`(`SampleAnimation` — CLAUDE.md §1-1이 게임과 다르게 보인다고 경고한 방식) |
| **같은 타입, 끊긴 두 편집기** | `KeySlashSet.Variant`가 `KeySlashSet`(Key Slash Tool — 적 클립·절단면·프리뷰 있음)과 `Pattern.comboVariants`(`ComboFinder.Fill`만 씀 — 적 클립·절단면 없음)에 산다 |
| **결투 거리 출처 4가지** | PAE·Key Slash는 씬 `EnemyDirector.DuelBaseDistance()`, Mesh Slice Baker는 수동 값+`DuelGapAt(0)`, Pattern Effect는 수동 상수 |
| **칼날 축 계산 3벌** | PAE `TryBladeSegment` 1113 · `BladePath` · `MeshSliceBakerWindow.SampleWeapon` 1306 |
| **캐릭터 프리팹 선택 6벌** | 툴마다 따로(EditorPrefs/하드코딩/SerializeField) |

### 2-3. 창 사이 이동
- 유일한 창→창 링크: Pattern Chart Tool → PAE(`DrawOpenActionEditorButton` 1302-1306).
- `PatternEffectWindow.Open(Pattern)`은 호출하는 곳이 없다.
- **공유 선택이 없다** — 창마다 자기 `Pattern` 필드를 든다. 같은 패턴을 세 창에서 각각 고른다.

### 2-4. 콤보 저작의 현재 경로
1. Slash Path Tool → 클립 탭 분석 → 콤보 탭 "콤보 찾기" → 체크 → "생성/갱신"(`ComboFinder.CreateOrUpdate` 301-347).
2. `Fill`(349-363)이 쓰는 것은 `patternDatas`와 `comboVariants`(플레이어 클립·마크·추가 임팩트)뿐. 적 클립·절단면·`attacker`·거리 커브·교전 배치는 안 건드린다.
3. 콤보 탭 프리뷰는 플레이어 하나만(적·거리·BPM 없음).
4. 그 뒤 거리·인원을 저작할 곳이 **없다** — PAE는 `combo`를 모른다(파일에 문자열 0개). 남는 것은 원시 인스펙터뿐.

### 2-5. 작업 단위로 다시 묶으면
툴이 실제로 다루는 단위는 **넷**이다.

| 단위 | 질문 | 지금 흩어진 곳 |
|---|---|---|
| **클립** | 이 클립의 방향·임팩트·박·제자리 재생은? | Slash Path(클립 탭) · Weapon Bone Bake · Beat Clip · Key Slash(키 배정) |
| **패턴** | 이 패턴에서 두 배우가 어떻게 움직이고 무엇이 터지나? | PAE · Pattern Effect · Slash Path(콤보 탭) · 인스펙터 |
| **곡** | 어느 패턴을 언제 내보내나? | Pattern Chart Tool |
| **절단** | 몸이 어떤 각도로 갈라지나? | Mesh Slice Baker (Key Slash가 내부 API로 부름) |

---

## 3. 제약
- **`[SerializeReference]`·클래스 이름 변경 주의** — 에디터 창은 직렬화 대상이 아니라 클래스 이름을 바꿔도 에셋은 안 깨진다. 단 `EditorPrefs` 키는 클래스별로 흩어져 있어 옮기면 저장된 설정(프리팹 선택 등)이 초기화된다.
- **런타임은 에디터를 참조할 수 없다** — 통합은 에디터 어셈블리 안에서만 일어난다. 공유 계산(`DuetTimeline`·`DuelGap`·`EngageSlots`·`ClipSequence`·`KeySlashPlayback`)은 이미 런타임/코어에 있어 툴과 게임이 같은 함수를 부른다 — **이 원칙을 통합에서도 지킨다.**
- **`KeySlashPlayback`은 런타임 클래스**라 에디터 프리뷰가 그대로 부를 수 있다 — 콤보 프리뷰가 게임과 같은 배속·시작점을 내는 근거.
- 기존 가이드 문서(`docs/!Guides/` 9종)와 `Guide_PatternAuthoringPipeline.md`가 창 이름·메뉴 경로를 가리킨다 → 통합하면 같이 고쳐야 한다.
- 창 8개 합계 ~12,000줄. 한 번에 다시 쓰면 회귀를 못 잡는다 → **동작을 바꾸지 않는 이동**과 **기능 변경**을 단계로 갈라야 한다.
