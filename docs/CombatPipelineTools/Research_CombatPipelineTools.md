# Research — 전투 파이프라인 에디터 툴 (현황과 마찰 지점)

대상: 전투 파이프라인 저작에 쓰이는 **에디터 전용 코드 전부**.
목표: **로직(= 저장되는 값·저장 경로·런타임 의미)을 바꾸지 않고** 쓰기 쉽게 만들 여지를 찾는다.

---

## 0. 이 문서에서 "로직"의 경계

개선안을 판단하는 기준이 필요하므로 먼저 못박는다.

| 바꾸지 않는 것 (로직) | 바꿀 수 있는 것 (이 문서의 범위) |
|---|---|
| 에셋에 기록되는 필드·값·단위 | 그 값을 **어디에 어떤 순서로 그리는가** |
| 저장 경로(`ApplyToPattern` · `Save` · `Bake`)의 계산 | 저장 버튼의 **위치**, 결과 **표시** |
| 검증이 막는/허용하는 조건 | 그 검증 결과를 **콘솔 밖 화면**에도 보이는가 |
| 런타임과 공유하는 식(`EngageSlots` · `DuelGap` · `ClipSequence` · `SliceMatch`) | 그 식의 **입력을 어디서 얻는가**(수동 입력 ↔ 씬에서 읽기 버튼) |
| 메뉴 항목이 여는 창 | 메뉴 **경로·이름·순서** |

⚠ 아래 §5-9 하나만 이 경계를 넘는다(저장 가드 확대). 그 항목만 따로 표시했다.

---

## 1. 툴 인벤토리

| 창 / 파일 | 줄 | 파이프라인 단계(`Guide_EnemyCombat.md`) | 메뉴 |
|---|---|---|---|
| `AnimationClipTrimmerWindow` (창 제목 **Pattern Action Editor**) | 2,012 | 3단계 — 클립 짝·거리·높이 커브·교전 배치 | `Tools/Animation Clip Trimmer` |
| `PatternChartWindow` + `.Loop.cs` | 1,446 + 906 | 5단계 — 채보(Linear 분석 / Loop 격자) | `Tools/Pattern Chart Tool` |
| `MeshSliceBakerWindow` | 1,693+ | 6단계 — 절단 굽기 + 패턴 감사 | `Tools/Mesh Slice Baker` |
| `PatternEffectWindow` | 1,238 | 7단계(연출) — 월드 이펙트·소리 큐 | `Tools/Pattern Effect Tool` |
| `PatternEditor` (인스펙터) | 172 | 3단계 보조 — 역할별 슬롯 숨김 | — |
| `PatternHandlerEditor` (인스펙터) | 122 | 4-5단계 — 디버그 강제 입력 | — |
| `WeaponBoneBakeWindow` / `WeaponBoneBaker` | 89 / 438 | 일회성(칼 본 커브) | `Tools/Weapon Bone Bake` |
| `Props/Editor/*` | 558 | §13 배경 — 전투와 무관 | `Tools/Story Props/…` |

파이프라인 저작의 **실질 작업 창은 넷**이고(짝 에디터 · 채보 · 슬라이서 · 이펙트), 전부
`PreviewRenderUtility` + 임팩트 기준 상대시간 `t` + "창 상태 → 에셋 쓰기"라는 **같은 골격**을 쓴다.

---

## 2. 창 사이의 이동 경로 (현재)

```
Pattern Chart Tool ──(DrawOpenActionEditorButton: PatternChartWindow.cs:1128)──▶ Pattern Action Editor
Pattern Action Editor ──▶ (없음)
Pattern Effect Tool   ──▶ (없음)          ◀── PatternEffectWindow.Open(Pattern) 은 있는데 부르는 곳이 0
Mesh Slice Baker      ──▶ (없음)          ※ "Tools/Animation Clip Trimmer로 임팩트를 먼저 찍으세요"를
                                            에러 문구로만 안내한다(MeshSliceBakerWindow.cs:344)
```

- `AnimationClipTrimmerWindow.Open(Pattern)`(:30)과 `PatternEffectWindow.Open(Pattern)`(:35)는 **이미 공개 진입점**이다.
  전자는 채보 툴 한 곳에서만 쓰이고 **후자는 아무도 안 부른다.**
- 슬라이서에는 그런 진입점이 없다(모드+패턴을 손으로 세팅해야 한다).
- 결과: 한 패턴을 완성하려면 창 네 개를 **메뉴로 열고 패턴을 네 번 지정**한다.

---

## 3. 같은 값을 여러 창에서 다시 입력한다

| 값 | 짝 에디터 | 채보 툴 | 슬라이서 | 이펙트 툴 |
|---|---|---|---|---|
| 플레이어 프리팹 | `player.prefab` (:566) — **직렬화 안 됨** | — | `playerPrefab` `[SerializeField]`(:64) | `playerPrefab` + `EditorPrefs`(:28,:87) |
| 적 프리팹 | `enemy.prefab` (:567) — **직렬화 안 됨** | — | `EnemyDefinition`에서 파생(:62) | `enemyPrefab` + `EditorPrefs`(:29) |
| 기준 결투 거리 | `duelBaseDistance` + **씬에서 자동 로드**(`PullDuelBaseFromScene`:988) | — | `duelBaseDistance` 수동(:68) · 감사 탭에서 또(:1624) | `duelDistance` 수동(:65) |
| 임팩트 앵커 | — | — | — | `impactAnchorLocal` + **씬에서 읽기 버튼**(:627) |
| 칼 노드 | `WeaponBoneName = "add_weapon_r"` 상수(:24) | — | 같은 상수(:33) | `bladeNodeName` 자유 입력 "Weapon_Katana_01_Blade"(:63) |

두 가지가 보인다.

1. **짝 에디터의 프리팹 필드는 `Actor` 내부 클래스 필드라 직렬화되지 않는다.** 스크립트가 리컴파일되거나
   창을 닫으면 **매번 다시 꽂아야 한다.** 다른 두 창은 각자 다른 방식(`[SerializeField]` / `EditorPrefs`)으로
   이미 살아남는다 — 즉 **관용구는 이미 있고 한 창만 빠져 있다.**
2. **"씬에서 읽기"도 이미 둘 있다**(`PullDuelBaseFromScene` · `PullImpactAnchorFromScene`).
   같은 값을 손으로 적는 창이 둘 남아 있고, 가이드가 *"두 툴에 같은 값을 넣어라, 다르면 유도된 절단 평면이 틀어진다"*
   (`Guide_EnemyCombat.md` 4단계)라고 **사람에게 경고하는 상태**다.

### 3-1. 런타임 노브를 복제한 상수들

씬을 읽지 않기로 한 결정(`docs/FocusRing` 이후 "툴은 씬을 요구하지 않는다")의 대가로, 같은 숫자가 다섯 군데 있다.

| 숫자 | 자리 |
|---|---|
| `goodWindow` 0.1 | `PatternChartWindow.GoodWindowApprox`(:1067) · `Loop.AssumedGoodWindow`(:63) · `PatternEffectWindow.goodWindow`(:54) |
| 처치 확정 리드 0.1 | `AnimationClipTrimmerWindow.HandoffLead`(:82) |
| 히트스톱 0.1 | `AnimationClipTrimmerWindow.hitStopDurationHint`(:91) |
| 노출 0.5 | `PatternChartWindow.defaultExposureDuration`(:64) · `PatternEffectWindow.exposureDuration`(:53) |
| 노드 간격 0.4 | `PatternEffectWindow.nodeInterval`(:52) |
| 승계 무시 0.08 / 동시 인원 10 / 대기 자리 3 | `Loop.cs`(:66,:75,:78) |

복제 자체는 의도된 설계이고 각 자리에 근거 주석이 있다. **문제는 그 가정값이 창마다 흩어져 있어
"지금 어떤 가정으로 보고 있는가"를 한눈에 볼 수 없다는 것뿐**이다(이펙트 툴만 툴바에 노출한다 — :419~421).

---

## 4. 창별 레이아웃 마찰 ("난잡함"의 실체)

### 4-1. Pattern Action Editor (짝 에디터)

`OnGUI`(:276) 순서:

```
DrawInputs()      ← 패턴 · 역할 · 플레이어 슬롯 팝업 + 리스트 버튼 + 적 보조 슬롯 팝업
                    + HelpBox 최대 4개 + 프리팹 2 + 거리 2 + 거리커브 + 높이커브
                    + 배치 패드(190px) + 배치 행 N개 + 루트 고정 토글
DrawPreview()     ← 340px
DrawReadouts()    ← 칼–적 거리 배지
DrawTimeline()    ← 재생/프레임/t=0 + 슬라이더
BeginScrollView ─ 배우 블록 ×3 · 노트 · 트레일 · Apply   ← 여기서야 스크롤이 시작된다
```

- **입력 블록이 프리뷰 위에 전부 펼쳐져 있고 접히지 않는다.** 배치 패드만 190px, HelpBox 네 개가
  각 2~4줄(:394,:406,:436,:538,:546,:556)이라 **창 높이 900px에서도 프리뷰가 화면 밖으로 밀린다.**
  정작 판단 수단은 프리뷰·타임라인·`칼–적 거리` 배지 셋이다.
- **스크롤이 둘로 갈려 있다** — 프리뷰 위는 스크롤이 없고(잘려 나간다), 아래만 스크롤된다.
- **`Apply to Pattern`과 저장 상태 배지가 스크롤 맨 아래**(:1812,:1856)인데,
  `ConfirmBeforeReload`(:1842)가 **슬롯을 바꿀 때마다** 모달을 띄운다 — 리드인·연타 클립을 차례로
  채우는 것이 정상 작업이라(:1836 주석이 그렇게 적고 있다) **"저장 → 슬롯 이동"이 한 사이클의 기본**인데
  그 버튼이 매번 스크롤 끝에 있다.
- `IsSynced`(:1823)가 **높이 커브와 교전 배치를 비교하지 않는다**(배우 셋 + `duelDistanceOffset` + 거리 커브만).
  → 배치 패드만 끌고 슬롯을 바꾸면 **"✔ 저장됨"인 채로 편집이 조용히 사라진다.**

### 4-2. Pattern Chart Tool (채보)

`OnGUI`(:118)가 **단일 수직 스트림**이다 — 모드 토글 → 음원/대상 → 패턴 풀 → 분석 파라미터 → BPM/격자
→ 액션 버튼 → (Loop 캔버스) → 요약 → 미배정 배너 → 파형 → **엔트리 목록(높이 250 고정 내부 스크롤)** → 저장.

- **작업 대상인 엔트리 목록이 250px**(:746)인데 그 위의 설정이 400~700px를 먹는다.
  실측 채보가 86엔트리이고 행 하나가 다음을 다 그린다:
  - 라벨(연타/상호공격/역할/동시인원/사슬 뱃지, :850~872)
  - 조건부 HelpBox 최대 5개(:877,:889,:893,:900,:909)
  - 재배정 행 + 쪼개기/합치기/사슬 행(:914~965)
  - **노드마다 노출시간 float 필드**(:970) — 4노드면 4줄
  - 전투 cue 접이식(:989)
  → 한 화면에 **엔트리 1~2개**만 보인다.
- **노출시간 개별 필드가 거의 항상 전역 기본값과 같다**(`defaultExposureDuration`로 채워진다, :370·:172).
  그런데 행마다 N줄을 상시 차지한다.
- **목록에 필터·점프가 없다.** 미배정/경고/처치 엔트리를 찾는 수단이 Linear의 파형 클릭(:561)
  하나뿐이고, Loop는 캔버스가 그 역할을 한다. "경고 있는 엔트리만 보기"가 없다.
- **검증 결과가 콘솔에만 간다.** `Save()`(:1379)가 `LogError` 후 조용히 return하고,
  `ValidateForSave`·`CheckSpacing`·`Warn*`(Loop.cs:630~786)도 전부 `Debug.*`다.
  화면에는 아무 일도 안 일어나므로 **"저장 버튼이 안 먹는다"로 보인다.**
  (`ManualAssign`:1177 · `Reassign`:1153 · `MergeWithNext`:1289도 같다.)
- `chainKillRatio` 필드(:638)는 **런타임에서 죽은 노브**인데(CLAUDE.md §16) 여전히 편집 가능하고,
  옆 라벨(:639)만 새 규칙을 적고 있다 — 값을 바꿔도 아무 일이 없다.

### 4-3. Pattern Effect Tool (이펙트)

- 세로 예산이 **프리뷰 300 + 타임라인 96 + 프리뷰 배우 접이식**에 먼저 먹히고,
  남은 높이를 **매직 넘버 산술**로 나눈다 — `position.height - PreviewHeight - TimelineHeight - (expanded ? 230 : 130)`(:358).
  창 크기를 바꾸면 템플릿 목록과 큐 상세 중 하나가 과도하게 줄거나 넘친다.
- 큐 목록(`ReorderableList`)과 **선택 큐 상세가 같은 열에 세로로 쌓인다**(:363~364).
  상세에는 14개 필드 + HelpBox 2개가 있어 **큐를 고르면 목록이 밀려 올라간다.**
- 템플릿 목록은 좌측 200px 고정(:357)이고, 저장 뱃지·가정값은 툴바에 있다 — 여기만 **상단 툴바 관용구가 이미 있다.**
- 프리뷰 회전이 좌드래그(:906), 시각 집기가 **우클릭**(:1050)이다. 슬라이서는 **좌드래그=획, 우드래그=회전**(:654,:672)이라
  **두 창의 마우스 규약이 반대**다. 짝 에디터는 좌드래그=회전(:1340).

### 4-4. Mesh Slice Baker (슬라이서)

- `DrawPreview()`가 스크롤 **밖**(:160)이고 320px, 그 아래 스크롤에 입력·절단·머티리얼·고급이 쌓이고
  **`Preview`/`Bake` 버튼과 차단 사유(`GetBlockingReason`)가 맨 끝**(:195~200)이다.
- 평면 목록(:423~456)은 평면마다 `Vector3Field + FloatField + 버튼 행`(≈70px)으로 **접히지 않는다.**
  `┼`처럼 두 장만 돼도 140px, 획을 여러 번 그으면 Bake 버튼이 계속 멀어진다.
- 프리뷰 안의 조작 설명은 프리뷰 하단 바에 있다(:590) — **이건 좋은 선례**다(설명이 그 조작 옆에 있다).
- 감사 탭 행(:1666~1699)에 **패턴을 여는 버튼이 없다.** 유도 실패 사유는 잘리는 라벨로만 보이고
  (툴팁은 있다, :1683), 체크박스 **전체 선택/해제**가 없어 수십 행을 하나씩 누른다.

---

## 5. 작업 흐름에서 비어 있는 것

### 5-1. "이 패턴은 무엇이 덜 됐는가"를 답하는 화면이 없다

패턴 하나가 전투에 쓰이려면 아래가 다 필요하고, 각각 다른 창에 있다.

| 필요한 것 | 어디서 채우나 | 지금 확인 수단 |
|---|---|---|
| `attacker` | 패턴 인스펙터 | 인스펙터 |
| `patternDatas` | 패턴 인스펙터 | 인스펙터 |
| `playerAttack`/`playerParry` + **ImpactTime** | 짝 에디터 | 창을 열어야 안다 |
| 리드인 / 연타 타격 클립 | 짝 에디터 | 창을 열어야 안다 |
| 적 슬롯(`enemyDeath`/`enemyAttack`/`feint`/`hit`/`parry`) | 짝 에디터 | 창을 열어야 안다 |
| `engageOffsets` · 거리/높이 커브 | 짝 에디터(패드) | 인스펙터 요약(읽기 전용, `PatternEditor`:87) |
| 사망 절단 세트 매칭 | 슬라이서 **감사 탭** | ✔ 유일하게 표가 있다 |
| 이펙트/소리 큐 | 이펙트 툴 | 템플릿 목록의 `● N`(:442) |

즉 **"재사용/굽기 필요"를 표로 답하는 화면은 절단에만 있고**(`DrawAuditTab`:1614),
나머지 일곱 줄은 창을 하나씩 열어 눈으로 확인한다. 패턴이 17종이라 그 확인이 곧 작업 시간이다.

### 5-2. 저장 모델이 창마다 다르다

| 창 | 저장 | 표시 |
|---|---|---|
| 짝 에디터 | 하단 `Apply` 버튼 + 이동 시 모달 | 하단 미니 라벨 |
| 채보 툴 | 하단 `저장` 버튼 | 콘솔 |
| 이펙트 툴 | `hasUnsavedChanges` + 툴바 버튼 + 창 닫을 때 Unity가 묻는다 | **제목에 `*`** |
| 슬라이서 | `Bake`가 즉시 기록 | 하단 HelpBox |

네 모델을 통일하는 것은 저장 경로(=로직)를 건드리는 일이라 **범위 밖**이다.
다만 **표시 자리와 문구**는 통일할 수 있다(이펙트 툴의 툴바 관용구가 가장 낫다).

---

## 6. 이미 잘 돼 있어 건드리면 안 되는 것

개선안이 이것들을 깨뜨리지 않는지가 판단 기준이다.

- **짝 에디터의 짝 저작 모델** — 두 배우를 한 `t` 축에서 되먹임하는 것이 이 창의 존재 이유다(:9~15).
- **`ConfirmBeforeReload` 가드**(:1842) — 없으면 편집이 조용히 사라진다. 위치만 보강하고 제거하지 않는다.
- **`pending` 액션 큐**(`PatternChartWindow`:770 · `Loop.cs`:354) — 그리는 도중 리스트를 바꾸면 GUILayout이 터진다.
  필터·레이아웃을 손볼 때 이 규율을 그대로 유지해야 한다.
- **런타임과 같은 함수 호출**(`EngageSlots.Resolve`:1199 · `DuelGap.HeightAt`:229 · `SliceMatch.Pick`:1739 ·
  `PatternEffectCue.ResolveTime`:286) — 프리뷰가 게임과 갈라지지 않는 유일한 이유다.
- **씬 없이도 도는 성질** — 가정값 복제의 근거다. "씬에서 읽기"는 **버튼(옵트인)**으로만 둔다.
- **중립 포즈 샘플링 → 배치 합성** 규칙(짝 에디터:1298 · 이펙트 툴:819) — 레이아웃 변경과 무관하게 유지.
- **`Tools/Story Props/*`** — 전투 파이프라인이 아니다. 메뉴 재편 대상에서 뺀다.

---

## 7. 코드 중복 (참고 — 당장 손대지 않아도 되는 것)

`SetupCameraAndLights`가 세 창에 거의 같은 형태로 있다
(짝 에디터:1355 · 이펙트 툴:842 · 슬라이서:548 — FOV 30 / near 0.01 / 배경 0.18 / 라이트 2개 각도까지 같다).
`CombinedBounds`도 둘(:1388, :874). 묶으면 100줄쯤 줄지만 **지금 증상의 원인이 아니다** —
레이아웃 작업이 이 셋을 다 만지게 되면 그때 같이 묶는 것이 싸다.

---

## 8. 요약 — 마찰을 비용 순으로

| # | 마찰 | 작업당 비용 | 성질 |
|---|---|---|---|
| 1 | 패턴 완성도를 한눈에 보는 화면이 없다 (§5-1) | 패턴마다 창 4개 열기 | 신규 읽기 전용 화면 |
| 2 | 창 사이 이동 버튼이 거의 없다 (§2) | 메뉴 + 패턴 재지정 ×4 | 기존 `Open(Pattern)` 재사용 |
| 3 | 짝 에디터 프리뷰가 입력 블록에 밀려 안 보인다 (§4-1) | 매 슬롯 전환마다 스크롤 | 레이아웃 |
| 4 | `Apply`·저장 배지가 스크롤 끝 (§4-1, §5-2) | 매 저장마다 스크롤 | 레이아웃 |
| 5 | 채보 엔트리 목록 250px + 행 비대 (§4-2) | 엔트리 찾기 전부 | 레이아웃 + 접기 |
| 6 | 채보 검증이 콘솔에만 (§4-2) | "왜 저장이 안 되지" | 표시 추가 |
| 7 | 짝 에디터 프리팹이 리컴파일마다 날아감 (§3) | 리컴파일마다 2회 재지정 | 직렬화/EditorPrefs |
| 8 | 같은 거리 값을 세 창에 손으로 (§3) | 어긋나면 절단 평면이 틀어짐 | "씬에서 읽기" 버튼 확산 |
| 9 | `IsSynced`가 배치·높이 커브를 안 본다 (§4-1) | **편집 소실** | ⚠ 가드 확대(경계 넘음) |
| 10 | 마우스 규약이 창마다 반대 (§4-3) | 오조작 | 표시/문서 |
| 11 | 감사 탭에 열기·전체선택 없음 (§4-4) | 행마다 클릭 | 레이아웃 |
| 12 | 메뉴가 평평하고 순서가 없다 (§1) | 어느 창이 몇 단계인지 외워야 함 | `MenuItem` 경로 |

---

## 9. 관련 코드/문서

- 파이프라인 전체: `docs/!Guides/Guide_EnemyCombat.md` (3·4·4-5·5·6단계)
- 창별 사용법: `Guide_CharacterActionTrim.md` · `Guide_PatternChartTool.md` · `Guide_PatternEffectTool.md` · `Guide_MeshSliceBaker.md`
- 설계 근거: `docs/DuetPreview/` · `docs/ClipTrimTool/` · `docs/LoopChartTool/` · `docs/PatternSliceAngle/` · `docs/PatternMultiTarget/`
- 계획: `docs/CombatPipelineTools/Plan_CombatPipelineTools.md`
