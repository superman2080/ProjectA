# QA_FocusRingLane

- 대상: `docs/FocusRingLane/Plan_FocusRingLane.md` (근거 `Research_FocusRingLane.md`)
- 일자: 2026-11-21 · 에디터 Unity 6000.3.11f1 (Unity CLI, 포트 7801) · Game View 3840×2160(캡처는 1280×720으로 축소)
- 수행 방식: 정적 분석(코드·프리팹·씬 배선) + 플레이(`BattleScene` · `Explore_Stage1`+`CombatRig` · `Tutorial` 진입만).
  타이밍 확인은 `Application.onBeforeRender`에 붙인 프레임 기록기(eval, 플레이 중에만 존재, 코드 수정 없음)로 `Time.time`과 함께 상태가 바뀌는 프레임만 남겼다.
- 리컴파일: 플레이 도중 리컴파일 없음.
- 플레이 중에만 바꾼 값(정지 시 자동 복원): `debugAutoPerfect` on/off, `ChartPlayer.enabled = false`(패턴 직접 투입용), `LaneCenter.localScale = 4`(베어짐 관찰용 확대, 캡처 cut*.png). `GameProgress.ShowRingKeyLabel`(PlayerPrefs)은 끄고 다시 `true`로 되돌림 — 최종값 `true` 확인.
- 씬은 저장하지 않았다. 캡처는 base64로 받아 Assets 밖(스크래치 폴더)에 두었다. Assets 아래에 캡처 파일은 남지 않았다.
- 판정 창: `BattleScene` 0.05/0.10, `CombatRig` 0.05/0.10, `Tutorial` 0.10/0.25(직렬화 값 확인). 아래 플레이 케이스는 따로 적지 않으면 전부 `BattleScene`이다.

## Plan 대조

| Step / 결정 | 상태 | 근거(파일:줄) |
|---|---|---|
| Step 1 `FocusRingView` 수축 → 양쪽 표시 등속 이동 | 완료 | `UI/FocusRingView.cs` `ApproachRoutine`(선형 `markerStartDistance × (1 − t/duration)`), `Initialize`에서 `startScale` 인자 제거, `SetQueued`·`ShowStatic`·`HideKeyNumber`. `endSize`·`targetRing` 코드 참조 0(grep) |
| Step 1 `OnDespawn` 복원 | 완료 | `FocusRingView.OnDespawn` — 코루틴·`OnArrived`·라벨·`isStatic`·`suppressKeyNumber`·알파·표시 위치·고리 복원 |
| Step 2 `laneCenter` · 판정 링 자리 고정 · `LateUpdate` 추적 루프 삭제 | 완료 | `UI/PatternHandler.cs` `laneCenter`/`keyLane` 필드, `LaneLocal()`(`InverseTransformPoint` — Plan의 `anchoredPosition`보다 일반적, 결과 같음), `RingLocalPosition`·`RingWorldPosition`·`KeyWorldPosition`·`AnchorLocal`·`RingAnchorProvider`·`focusRingStartScale` 삭제 |
| Step 3 `EnemyDirector` 링 배선 삭제 | 완료 | `Enemy/EnemyDirector.cs` diff — `ringAnchorFallbackHeight`·`ringTarget`·`PredictRingTarget`·`NearestEngaged`·`RingAnchorAt`·등록/해제 삭제. 잔존 참조 0(grep). `NearestEngaged`는 다른 쓰임 없어 같이 삭제(Plan 조건 충족) |
| Step 4 `KeyLaneView` 신규 | 완료(API 형태만 다름) | `UI/KeyLaneView.cs` — `Cut(string text, int pressedKey, bool matched)`·`Drop(string text)`: Plan의 `Cut(pressedKey, matched)`·`Drop()`에 "벨 숫자 문자열" 인자가 더해짐. 동작상 문제 없음. `KeyDirection`은 `public static`(Plan 추천은 `internal`, 실질 동일) |
| Step 4 회전 stencil `Mask` 조각 (D6) | 완료 | `UI/KeyLaneCutPiece.cs` + `03. Prefabs/UI/KeyLane.prefab` HalfA/HalfB에 `UnityEngine.UI.Mask`(guid 31a19414…), `m_ShowMaskGraphic: 0`. `RectMask2D` 없음(런타임 확인 `rm2d=False`) |
| Step 5 호출 지점 | 완료 | `JudgeInput`(Advance 전 `Cut`), `SkipMissedNodes`(`Drop`), `ExpireOverduePatterns`(마지막 노드 `Drop` / 연타 미달 `Drop(null)`), `HandleMashHit`(목표 타 `Cut(null,0,true)` + `SetMashCount`), `ClearAllPatterns`(`Clear`), `UpdateLane`(숫자 갱신 + `SetQueued`) |
| Step 6 프리팹 | 완료 | `FocusRing.prefab`: `TargetRing` 삭제, `LeftMarker`/`RightMarker`/`KeyLabel` 추가. `KeyLane.prefab` 신규(ShakeRoot·Frame·KeyLabel·CutTemplate) |
| Step 6 씬 배선 | 완료 | `BattleScene`·`CombatRig`·`Tutorial` 모두 `laneCenter=LaneCenter`·`keyLane=KeyLane`(eval 확인), `LaneCenter` 앵커 (0.5, 0.22) |
| Step 6 튜토리얼 `Point5` 재배선 | 완료 | `Tutorial` `SequenceRunner` `bindings.entries[2]` slot `Point5` → `LaneCenter`(eval 확인) |
| Step 7 문서 | 완료(사소한 잔존) | `CLAUDE.md` §1, `UI/CLAUDE.md` §2-1·§4 갱신. 잔존: 루트 `CLAUDE.md` 데이터 흐름 그림 `FocusRingView(수축)`, 이벤트 목록 "미입력 수축 완료", `DodgePointView.cs:31` 툴팁의 `endSize` 언급 → BUG-04 |
| D1 레인 위치 = 화면 하단 22% | **불일치** | 실제 화면 높이 31.9% 지점 → BUG-01 |
| D2 `FocusRingView` 임시 사용·계약 | 완료 | `PatternHandler`가 쓰는 것은 `Initialize`·`OnArrived`·`SetQueued`·`SetLabel`/`HideKeyNumber`·`ShowStatic` |
| D3 표시 작은 숫자 + 대기 쌍 0.45 | 완료 | TC-07·TC-08 |
| D4 `PatternHandler`가 `KeyLaneView` 직접 호출 | 완료 | Step 5 근거 |
| D5 입력별 반응 | 일부 불일치 | 정타·변칙타·놓침·쉐이크는 일치. 키 5 찌르기에 수평 칼선이 그려짐 → BUG-03. 베어진 조각이 다음 숫자를 덮음 → BUG-02 |
| D6 사선 절단 | 완료 | TC-03 (키 1·3·7·9 사선 확인) |
| D7 연타 | 완료 | TC-10·TC-11 |
| D8 표시 정각 회수 · 숫자 유지 | 완료 | 정적: `HandleFocusRingArrived` 기존 경로 유지, 숫자는 `UpdateLane`이 판정 대상 노드 기준으로 유지. TC-08 기록에서 링 회수 뒤에도 `shown` 유지 |
| D9 `ShowRingKeyLabel` 의미 이전 | 완료(UI 토글은 확인 불가) | TC-13. 일시정지 패널(`PauseDirector`)이 어떤 씬·프리팹에도 없음 → 토글 UI 자체는 플레이 불가(이번 변경 이전부터, 비고 N-1) |
| D10 개시 링은 적 몸 유지 | 완료 | TC-14 |
| D11 이름 유지 | 완료 | 클래스·`PoolKey.FocusRing`·프리팹·이벤트 이름 유지, 클래스 주석 갱신 |
| 구현 메모: `DodgePointView` | 완료 | `ringStartScale` 삭제, `HideKeyNumber()` 호출. TC-15 |
| 범위 밖 변경 | 판단 보류 | 작업 트리에 `Player_KiraGirl.prefab`(+221줄)·`Char_School_Katana…prefab`·Slice `_Corpse.prefab` 4개·폰트 에셋·`.meta` 삭제 4개가 수정 상태로 있다. 세션 시작 시점 git status에 이미 있었고 이 Plan과의 관계를 확인하지 못했다(이 Plan의 산출물로 보이지 않음). `KeySlashTest.unity`는 내용 변경 없음(줄바꿈만) |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | BattleScene, 오토플레이 | 곡 재생 중 레인 관찰 | 레인이 중하단 고정, 적 몸 위 판정 링 없음 (D1·D10) | Pass(위치 높이는 BUG-01) |
| TC-02 | 정상 | BattleScene, 오토플레이 | 노드마다 `shown` 기록 | 숫자 = 판정 대상 현재 노드 키, 정타마다 Split 조각 | Pass |
| TC-03 | 정상/회귀 | BattleScene, 일시정지 + 프레임 스텝, `LaneCenter` ×4 | `KeyLaneView.Cut("k", k−1, true)`를 키 1·3·7·9·4·2로 호출, 6~7프레임 스텝 후 캡처. 실제 흐름에서도 키 3 정타 조각 기록 | 대각 키는 사선으로 두 동강(D6), 4는 수평, 2는 수직 | Pass — 조각 루트 회전 1=225°, 3=315°, 7=135°, 9=45°, 4=180°, 2=270°, 반쪽이 칼선 법선으로 ±24 벌어짐, Mask=stencil. 캡처 cut7·cutk1·cutk3에서 글자가 사선으로 갈라짐 |
| TC-04 | 정상 | 〃 | 키 5 `Cut` | 쪼개지지 않고 커지며 흩어짐 + 쉐이크 | Pass(동작) / 수평 칼선이 같이 나옴 → BUG-03 |
| TC-05 | 실패 | BattleScene, 오토플레이 끔 | 판정 대상 노드 기대 키 8에서 `DebugForceOffKey()`(F4와 같은 메서드) | 누른 키(9) 방향 칼선, 안 갈라짐, 쉐이크, `AllCorrect=false` | Pass — t=92.739, Deflect·rotZ 45·반쪽 분리 0·`shakeLeft=0.08`→6프레임 뒤 원위치(0,0) |
| TC-06 | 실패 | BattleScene, 오토플레이 끔 | `Pattern(2, 4, 6)` 노드 0을 무입력(F3 = 아무것도 안 누름)으로 창 닫힘까지 둠. 추가로 `Drop("7")` 직접 호출 캡처 | 숫자가 색 그대로 아래로 떨어지며 사라짐, 쉐이크 없음 | Pass — t=96.697 `Drop/3`, `shake=(0,0)`, 다음 숫자 5로 교체. 캡처 drop.png |
| TC-07 | 경계 | BattleScene, 채보 정지, 오토플레이 | 같은 키 패턴(`Pattern(4,1)` 사본을 메모리에서 키 1,1로, 1.0/1.4초) 투입 | 숫자 1 유지, 두 번 모두 Split, 두 번째 쌍은 첫 노드 동안 알파 0.45 | Pass — 66.072 Split/1, 66.467 Split/1. 65.972 `[0:1 k1 a0.45]` → 66.072 승격 `a1.00` |
| TC-08 | 경계 | TC-07 직후 같은 프레임에 `Pattern(2, 4, 6)`(1.7/2.1/2.5초) 큐 투입 | 패턴 사이 겹침 관찰 | 다음 패턴 첫 쌍은 대기 알파, 앞 패턴 완료 프레임에 숫자 교체 | Pass — 66.266 `[1:0 k3 a0.45]`, 66.467 완료와 같은 프레임 `shown=3`·`a1.00`. 이후 5→7(키 5는 Thrust), 67.572 마지막 Split 후 Hide |
| TC-09 | 경계 | 〃 | 쌍 스폰 시각 | 정각 − 노출 0.5초 | Pass — 65.571 (정각 66.066) |
| TC-10 | 정상 | BattleScene, 채보 정지, 오토플레이 | `PatternMash(Stage1Enemy, 24Hit)` 창 1.0~3.0초 투입 | 가운데 24→0, 타격마다 펀치, 24번째 타에 Split, 표시는 숫자 없음 | Pass — 88.314 23 … 90.235 `shown=0` + `Split/1` + 쉐이크. 25·26타는 추가 베기 없음. 연타 쌍 `k5`는 키 숫자 없음 |
| TC-11 | 실패 | 〃, 오토플레이 끔 | 연타를 목표 미달로 마감까지 둠 | 숫자가 떨어짐 | Pass — 110.484 `Drop/24` |
| TC-12 | 경계 | BattleScene | 판정 대상 없음(패턴 사이) | 숫자 숨김 | Pass(숨김). 테두리(Frame)는 늘 보임 → 의견 O-1 |
| TC-13 | 정상 | BattleScene, 쌍 살아 있음 | `GameProgress.ShowRingKeyLabel = false` → `true`(일시정지 토글이 부르는 것과 같은 setter) | 살아 있는 표시의 작은 숫자가 즉시 꺼짐/켜짐, 가운데 숫자 영향 없음 | Pass(끄기 즉시 반영 `[k6 off,off]`) / 끈 상태에서 새로 스폰된 쌍은 타이밍이 안 맞아 미실행(정적: `Initialize`가 설정을 읽음). **일시정지 패널 토글 UI 경로는 미실행** — `PauseDirector`가 어느 씬에도 없음(N-1) |
| TC-14 | 회귀 | Explore_Stage1 + CombatRig(가산), 플레이어를 `ExploreEnemy_Guard` 등 뒤 1.5m로 이동 | 개시 링 관찰 | 적 몸에 고리 + 숫자, 표시 없음, 레인 자리 아님 (D10) | Pass — `promptRing` active, anchored (1011.6, −618.5)(레인 (0, −392)과 다름), 고리 on, 숫자 2, 표시 off. 캡처 explore_prompt.png |
| TC-15 | 회귀 | BattleScene 곡 중 기습 | 닷지 포인트 관찰 | 우하단 아이콘으로 표시가 다가옴, 키 숫자 없음 | Pass(관찰 1회, 캡처 f4.png 우하단). 닷지 성공/실패 입력 경로는 미실행 |
| TC-16 | 회귀 | Tutorial | `Point5` 하이라이트 바인딩 | `LaneCenter`를 가리킴 | Pass(정적). 연타 단계까지 플레이해 하이라이트 위치를 눈으로 보는 것은 미실행 |
| TC-17 | 회귀 | Tutorial, 플레이 진입 10초 | 콘솔·레인 상태 | `KeyLaneView` 활성, 신규 에러 없음 | Pass — 에러는 `CanvasEffectPool` 3종뿐(BattleScene·탐색에서도 같음, 이번 변경과 무관해 보임) |
| TC-18 | 회귀 | 3개 씬 | `ClearAllPatterns` | 숫자·조각·쉐이크 회수 | Pass(정적 + TC-07 시작 시 `ClearAllPatterns` 후 조각 없음) |
| TC-19 | 회귀 | Tutorial 첫 노드 슬로우(timeScale) | 반응 속도 | timeScale을 따라 느려짐 | 미실행(정적: `Time.deltaTime` 사용 확인) |

## 버그

### BUG-01: 레인이 화면 높이 22%가 아니라 32% 지점에 뜬다
- 심각도: Minor(연출 위치 어긋남)
- 재현율: 3/3 (BattleScene·Explore_Stage1+CombatRig 캡처, eval 계산)
- 환경: BattleScene, Game View 3840×2160, 채보 기본
- 재현 스텝: 1. BattleScene 플레이 2. `RectTransformUtility.WorldToScreenPoint(null, PatternHandler.laneCenter.position)`을 화면 높이로 나눈다
- 기대 결과: 하단에서 높이 22% (Plan D1 "화면 하단에서 높이 22% 지점")
- 실제 결과: 0.319. `LaneCenter` 앵커는 (0.5, 0.22)이지만 부모 `FocusRingParent`가 1400×1400 정사각형이라 화면 기준이 아니다
- 증거: eval 결과 `laneScreen=(1920, 688) frac=0.319 parentRect=(-700,-700,1400,1400)`, 캡처 t0.png·explore_prompt.png(테두리 중심 y≈490/720)
- 추정 원인: 확인함 — 앵커가 정사각형 부모 기준이다. D1이 "씬에서 눈으로 맞춘다"고 했으므로 의도된 조정일 수도 있다. 그렇다면 Plan·CLAUDE.md의 "22%" 표현을 고치면 된다

### BUG-02: 베어진 조각이 다음 숫자 위에 겹쳐 0.35초 동안 두 숫자가 포개져 보인다
- 심각도: Minor(연출, 판정 가독성)
- 재현율: 노드 간격이 `cutDuration`(0.35초)보다 짧은 경우 매번 (TC-08 기록 4/4)
- 환경: BattleScene, 오토플레이
- 재현 스텝: 1. BattleScene 플레이(오토플레이 켬) 2. 노드 간격 0.4초 이하 패턴에서 정타 순간 캡처
- 기대 결과: 베어진 조각이 다음 숫자를 가리지 않는다 (Research §3 제약 "베어진 조각이 다음 숫자·다가오는 표시를 가리면 안 된다", CLAUDE.md §13 "새 연출은 판정을 방해하면 안 된다")
- 실제 결과: 조각이 숫자 본체와 같은 자리·같은 크기에서 시작해 `cutTravel` 60까지 벌어지며 페이드한다. 그동안 새 숫자가 그 밑에 그대로 보여 "14", "3 위에 7" 같이 읽힌다
- 증거: 캡처 t0.png(축소 상태, "14"), cut7.png·cutk1.png(×4 확대, "3"과 갈라진 "7"/"1"), 기록 66.773 `shown=5 … P2:Split/1 P3:Split/3`
- 추정 원인: 추측 — 조각이 처음부터 불투명(alpha 1)이고 법선 방향 이동이 숫자 크기에 비해 작다. D5가 "숫자 본체는 같은 프레임에 다음 키로 바뀐다"고 정했으므로 겹침 자체는 설계에서 생기며, 조각의 초기 알파·색·이동량을 조정하는 문제로 보인다

### BUG-03: 키 5(찌르기) 정타에 수평 칼선이 같이 그려진다
- 심각도: Minor(연출 — 키 4/6 베기로 읽힘)
- 재현율: 2/2 (직접 호출 1, 실제 흐름 TC-08 키 5 정타 1 — 데이터상 Thrust에도 칼선 on)
- 환경: BattleScene
- 재현 스텝: 1. BattleScene 플레이 2. 키 5가 있는 패턴(예: `Pattern(2, 4, 6)` 두 번째 노드)을 정타 3. 정타 직후 프레임 캡처
- 기대 결과: 쪼개지지 않고 앞으로 커지며 흩어진다 (Plan D5 키 5 행). 칼선이 없거나 찌르기에 맞는 표현
- 실제 결과: 숫자는 1→1.6배로 커지며 페이드(정상)인데, `SlashLine`이 수평으로 같이 보인다
- 증거: 캡처 cutk5.png(가로선), `KeyLaneView.Cut` — Thrust일 때 `dir = Vector2.right`로 `Spawn`, `KeyLaneCutPiece.Begin(text, angle, kind != CutKind.Drop)` → Thrust도 `showSlash = true`
- 추정 원인: 확인함 — `Spawn`에서 칼선 표시 조건이 `kind != Drop`뿐이다

### BUG-04: 문서·툴팁에 옛 수축 링 표현이 남아 있다
- 심각도: Trivial
- 재현율: 해당 없음(정적)
- 환경: —
- 재현 스텝: 1. 루트 `CLAUDE.md` 데이터 흐름 그림 확인 2. `CLAUDE.md` 이벤트 목록의 `OnFocusRingMissedArrival` 설명 확인 3. `Assets/02. Scripts/UI/DodgePointView.cs:31` 툴팁 확인
- 기대 결과: 수축·`endSize` 언급이 남지 않는다 (Plan Step 7 완료 판정)
- 실제 결과: `FocusRingView(수축)`, "미입력 수축 완료", "링의 endSize는 여기서 못 만진다"가 남음
- 증거: 위 위치
- 추정 원인: 갱신 누락

## 의견(근거 없는 기대 — 버그 아님)
- O-1: 판정 대상이 없을 때(패턴 사이·탐색 이동 중)도 레인 테두리(Frame)가 화면 가운데 아래에 늘 떠 있다(explore_prompt.png — 탐색 중 플레이어 몸 위에 빈 고리). Plan에 숨김 규정이 없어 의견으로 둔다.
- O-2: 같은 키 연속(TC-07)에서는 가운데 숫자가 바뀌지 않아 "다음 노드로 넘어갔다"는 신호가 조각 하나뿐이다. 다가오는 표시의 알파 승격(0.45→1)이 그 역할을 하긴 한다.
- O-3: 닷지 포인트의 오른쪽 표시가 화면 밖에서 출발한다(구현 메모에 이미 적힘). 판정 링과 같은 `markerStartDistance` 420을 쓰기 때문이다.
- O-4: 1280×720 기준으로 레인 숫자·표시가 작다(구현 메모에 이미 적힘, 아트와 함께 조정 예정).

## 비고
- N-1: `PauseDirector` 컴포넌트가 어느 씬·프리팹에도 붙어 있지 않다(스크립트 guid 검색 0건). 그래서 일시정지 패널의 `ringKeyLabelToggle` 경로는 실제로 플레이할 수 없다. 이번 Plan 이전부터의 상태로 보이며 Plan 범위가 아니다. TC-13은 같은 setter(`GameProgress.ShowRingKeyLabel`)로 대신 확인했다.
- N-2: 콘솔 에러 `[CanvasEffectPool] 프리팹 'GroundHit'/'Impact'/'Slash Default VFX'에 CanvasEffectView가 없습니다.`가 세 씬 모두에서 반복된다. 이번 변경과의 관계는 확인하지 못했다(레인 코드 경로와 무관해 보인다).
- N-3: 캡처 파일(스크래치 폴더, 저장소 밖): t0, cut7, cutk1, cutk3, cutk4, cutk5, cutk9, cutk2, f4, drop, f3, explore_prompt (.png). cutk9.png는 실제 입력 조각이 겹쳐 판독이 어렵다 — 키 9는 회전 데이터(45°)로 판정했다.
- 미실행 요약: 끈 설정 상태에서 새로 스폰된 쌍(TC-13 일부), 닷지 성공/실패 입력(TC-15 일부), Tutorial 연타 하이라이트 위치 육안 확인(TC-16), timeScale 슬로우 동작(TC-19), 실제 키보드 F1~F4 키 입력(같은 메서드 `DebugForceInput`/`DebugForceOffKey`를 eval로 호출해 대신함).

---

## 재검증 (2026-11-21, BUG-01~04 수정 후)

- 환경: Unity 6000.3.11f1, 리컴파일 완료 상태에서 시작. 플레이 중 리컴파일 없음. Game View 3840×2160.
- 판정 창: BattleScene 0.05/0.10.
- 플레이 중에만 바꾼 값(정지 시 복원): `ChartPlayer.enabled = false`, `debugAutoPerfect = true`, 일시정지 뒤 `LaneCenter.localScale = 4`(관찰용).
- 투입한 패턴: `Pattern(6, 5, 0, 7, 2)`를 메모리에서 복사해 키 4·5·6·7·3, 노드 간격 0.2초로 바꾼 사본(`QA_Fast`, 에셋 저장 안 함).
- 기록 방식: 첫 검증과 같은 프레임 기록기. 조각마다 나이·알파·반쪽 간격·칼선 on/off를 남겼다.
- 씬은 저장하지 않았다. 다시 연 BattleScene이 에디터에서 `isDirty=True`로 표시되는데, 편집 모드에서 값을 바꾸지 않았으므로 씬을 열 때 다른 스크립트가 표시한 것으로 보인다. 디스크 파일은 그대로다.

| 버그 | 재검증 케이스 | 결과 | 근거 |
|---|---|---|---|
| BUG-01 | 세 씬의 `LaneCenter` 부모·앵커·화면 높이, 표시·판정 이펙트 자리, 그리기 순서, Tutorial `Point5` | **해결** | 세 씬 모두 `LaneCenter` 부모 = 루트 `Canvas`, `PatternHandler` 바로 앞 형제다(BattleScene·CombatRig sib 1/2, Tutorial 0/1). 앵커 (0.5, 0.22), 화면 높이 **0.220**, 가로 0.500. BattleScene 플레이 중 다가오는 표시 루트 월드 위치 = `LaneWorldPosition()` = `LaneCenter.position` = (1920, 475.2). 판정 이펙트(노란 입자)가 같은 자리에 난다(캡처 fix_fast.png, 중심 y≈562/720). 표시는 `PatternHandler` 밑이고 `PatternHandler`가 뒤 형제라 숫자 위에 그려진다(구조 확인). Tutorial `bindings.entries[2]` `Point5` → `LaneCenter` 유지 |
| BUG-02 | 0.2초 간격 연속 정타에서 조각과 다음 숫자의 겹침 | **해결**(잔여 Trivial 1건) | 조각 알파 0.66(첫 Update) → 0.38(0.09초) → 0.13(0.20초 = 다음 노드) → 0. 반쪽 간격이 120까지 벌어진다(프리팹 `cutTravel: 120` 확인). 0.09초 시점 ×4 캡처(fix_fast_x4.png)에서 새 숫자 "7"이 또렷하고, 앞 조각 "6"은 위아래로 밀려난 흐린 잔상이라 겹쳐 읽히지 않는다. 잔여: 조각 생성 프레임 하나는 알파 **1.00**으로 그려진다 → BUG-05 |
| BUG-03 | 키 5 정타 칼선 / 키 4·6 칼선 | **해결** | 키 5 Thrust 2회 모두 `slash=False`, 키 4·6 Split `slash=True`. 코드 `Begin(text, angle, kind == Split \|\| kind == Deflect)` — 변칙타는 칼선이 유지되고, 놓침·찌르기에는 칼선이 없다 |
| BUG-04 | 문서·툴팁 문구 | **해결**(잔여 Trivial 1건) | 루트 `CLAUDE.md` 그림 `FocusRingView(레인)`, 이벤트 목록 "미입력 도착(표시가 가운데에 닿음)", `DodgePointView.cs` 툴팁 "링 크기·표시 거리는 여기서 못 만진다". 잔여: `DodgePointView.cs:83` 요약 주석 "링 수축을 시작한다"(첫 리포트에서 놓친 줄). `UI/CLAUDE.md:45`의 "구 수축 링: docs/FocusRing/"은 옛 문서를 가리키는 링크라 정상이다 |

### BUG-05: 베어짐 조각이 생성 프레임 하나 동안 알파 1로 그려진다
- 심각도: Trivial(약 8ms 한 프레임)
- 재현율: 기록한 조각 6/6
- 환경: BattleScene, 오토플레이, 0.2초 간격 패턴
- 재현 스텝:
  1. 정타를 입력한다.
  2. 그 프레임의 렌더 직전(`Application.onBeforeRender`)에 조각의 `CanvasGroup.alpha`를 읽는다.
- 기대 결과: 시작 알파 0.7(`pieceStartAlpha`, BUG-02 수정 의도). 근거는 수정 내용이라 "의견"에 가깝다.
- 실제 결과: 생성 프레임은 1.00이고 다음 프레임부터 0.66 → … 으로 줄어든다.
- 증거: 기록 `31.019 … P2:Thrust/5 age=0.00 a=1.00`, `31.217 … P3:Split/6 age=0.00 a=1.00`.
- 추정 원인: 확인함. `KeyLaneCutPiece.Begin`이 `Pose(Vector2.zero, 0f, 1f, 1f, 1f)`로 알파 1을 넣는다. 입력은 `PatternHandler` 쪽에서 처리되고, 그 프레임에 `KeyLaneView.Update`가 이미 지나갔으면 알파 1인 채로 렌더된다.

- 재검증 캡처(스크래치 폴더, 저장소 밖): fix_fast.png, fix_fast_x4.png
