# Plan — 키 베기 전투 (KeySlashCombat)

근거: `docs/KeySlashCombat/Research_KeySlashCombat.md`

## 설계 요약

- **키 1~9 = 베기 9종.** 키패드 자리가 칼이 **끝나는 방향**이다(1 = 우상 → 좌하, 9 = 좌하 → 우상, 5 = 찌르기). 클립은 새 SO `KeySlashSet` 하나가 든다.
- **키를 누를 때마다 그 키의 베기가 나간다** — 포커스 링과 무관하게. 대미지가 들어가는지는 따로 정해진다.
- 포커스 링 창(`goodWindow`) 안의 입력은 세 가지로 갈린다:

  | 입력 | 이름 | 적 대미지 | 점수 | 패턴 진행 |
  |---|---|---|---|---|
  | 링이 가리키는 키 | **정타** | `matchDamage`(2) | Perfect/Good 그대로, 콤보 +1 | 진행 |
  | 다른 키 | **변칙타** | `offKeyDamage`(1) | `offKeyWeight`배, **콤보 끊김** | 진행 (`AllCorrect = false`) |
  | 창 밖 | **헛손질** | 0 | **콤보 끊김** | 진행 안 함 |

- **패턴을 잇는 선은 전부 없다** — 입력 라인(`PatternLine`)과 가이드 캡슐(`PatternGuideLine`) 둘 다(Step 2-1).
- **한 패턴에 같은 키가 다시 나올 수 있다**(Step 2-2) — 선으로 잇지 않으니 "한 점은 한 번만"의 근거가 사라졌다. 예: `Pattern(1, 5, 1)`, `Pattern(3, 3, 9)`.
- **전투 화면에서 거슬리는 UI를 걷어낸다**(Step 2-3~2-6, 기획 검토: rhythm-game-designer). 화면 중앙 3x3 노브는 사라지고 **포커스 링이 교전 중인 적의 몸 둘레에 키패드 배치로 뜬다** — 링이 뜬 자리 = 키패드 자리 = 칼이 끝나는 방향이라 번역이 없다. 전투 중 상시 남는 것은 **링(필요할 때만, 키 번호 포함) · 점수 · 약화된 콤보 · 교전 적 체력 바**다.
- **콤보는 정타만 잇는다** — 변칙타·헛손질·놓친 노트가 전부 끊는다(**확정**).
- **패턴 입력 시스템(획 긋기)을 통째로 걷어낸다**(**확정**) — 마우스 입력·드래그·입력 라인·가이드 캡슐·통과 노드·판정 영역 축소. 남는 것은 **3x3 노브 9개(어느 키인지 보여 주는 자리) + 포커스 링(언제인지)** 뿐이다. 입력은 키보드 1~9 하나다. `Pattern` SO는 **데이터로 남는다**(노드 키 나열·시각·클립·공격자·교전 배치를 채보가 계속 쓴다) — 없애는 것은 "선으로 잇는다"는 조작이지 데이터 모델이 아니다.

- **적 HP = 그 사슬의 공격 노트 수 × `matchDamage`.** 그래서 **편성대로(전부 정타) 치면 정확히 0 → 원콤 처치**, 변칙타가 섞이면 남는다. 남은 HP는 **지금의 잔여 삽입(§11-12)이 그대로 갚는다** — 채보가 기다리고, 끼운 노트는 어느 키로 쳐도 적중한다. **처치·잔여 골격은 한 줄도 새로 안 쓴다**, 한 타의 값만 바뀐다.
- **방어는 코드가 0줄이다** — 변칙타가 `MarkIncorrect`를 부르므로 지금의 "실패 → 임팩트에 피격"이 그대로 "편성된 키가 아니면 맞는다"다.
- **특별 처치**: 처치 엔트리가 ① 다수 교전(`EngagedCount > 1`) 또는 ② **정예 적**(외형이 다른 적, 채보가 지정)이고 **사슬 전체가 정타**면, 마지막 키 베기 대신 `Pattern.PlayerAttack`(임팩트 정렬 결정타)이 **플레이어 단독 연출**로 나간다 — 적은 합을 받지 않고 임팩트에 `EnemyDeath`/절단만 겪는다. **결정타 슬롯이 그대로 특별 애니메이션 자리가 된다** — 새 슬롯 0개.
- **입력이 없으면 플레이어는 Idle이다.** 대체 재생(밀림 짝)은 플레이어 쪽에서 재생하지 않는다.
- 그 외 처치는 **마지막 키 베기가 마무리 일격**이고, 그 임팩트 프레임을 임팩트 앵커(`Deadline + ImpactOffset`)에 맞춘다. 절단 각도도 그 키의 평면을 쓴다.

### 결정 사항 (기본값 — 다르면 `>>>`로)

- **D1 타이밍 기준** = 채보 노드 시각(링). 링이 없는 순간의 입력은 헛손질.
- **D2 헛손질** = 베기는 나가고 대미지 0, **표시·채점 콤보가 끊긴다** — **확정**. 변칙타도 콤보를 끊는다.
- **D3 "남은 HP만큼 다음 채보 전까지"** = 잔여 삽입 유지(채보가 그만큼 기다린다) — **확정**. 끼울 노트 수 = `ceil(남은 HP / matchDamage)` — 거기서도 편성대로 치면 갚아진다.
- **D4 대미지** = 정타 2 / 변칙 1, 인스펙터 노브(`EnemyDirector`).
- **D5 보스** = 아직 보스가 없어 **이번 범위 밖**. 생기면 `EnemyCue`에 HP 배율 하나로 "편성대로 쳐도 한 사슬에 안 죽는다"를 만든다.
- **D6 고HP 적** = **외형이 다른 정예 적**(`EnemyDefinition` 별도 에셋) — **확정**. 어느 사슬이 정예인지는 채보가 정한다(`EnemyCue.elite`). HP는 일반 규칙 그대로(사슬 노트 수 × 2) — 정예의 사슬을 길게 저작하는 것이 곧 "HP가 높다"이다.
- **D7 패턴 입력 시스템** = 제거 — **확정**(Step 2-1). 마우스 입력도 제거.
- **D8 연타(§2-1)** = 손대지 않는다(이미 "아무 키나"다). 연타 타격 클립도 그대로.
- **D10 전투 UI** = 노브·가이드·입력 라인 제거. **점수 숫자는 표시**(확정), 콤보는 작게·가장자리로 약화, 체력 바·닷지 포인트·콤보 포스트FX·연출 레이어 유지.
- **D11 링 위치** = 기준 적의 골반 앵커(카메라 프레이밍 `frameAtHips`와 같은 점)를 화면에 투영한 점 + 키패드 방향 **화면 기준 고정 픽셀 오프셋**(5 = 몸 중앙, 기본 ±180px). 카메라가 돌아도 7은 언제나 좌상이다. 매 프레임 추종하고 스무딩은 걸지 않는다(걸면 적에게서 떨어진다) — 타이밍 단서는 위치가 아니라 크기라 흔들림이 판정을 깨지 않는다.
- **D12 링의 기준 적** = 큐 시점에 **예측**하고 판정 대상이 되는 순간(`BindReservation`) 실제 상대로 **교체**한다. 링은 `exposureDuration`(0.5초) 앞서 뜨는데 상대는 앞 패턴이 끝나야 정해지기 때문이다(§11-1). 예측: 앞 엔트리가 처치 엔트리면 다음 상대 후보(`standbyOpponent`), 아니면 현재 상대. 틀린 예측은 대부분 잔여 삽입의 큐 취소가 링째 회수하고, 나머지는 교체가 한 번 옮긴다(링이 아직 커서 타이밍 단서는 안 깨진다). 후보가 없으면 현재 상대, 적이 없으면 화면 중앙.
- **D13 다수 교전** = **플레이어에게 가장 가까운 교전 적 하나**가 기준(확정). 고르는 순간은 `BindReservation` 한 번이고 그 패턴 동안 고정한다 — 매 프레임 다시 고르면 거리가 비슷한 두 적 사이에서 링 묶음이 튄다.
- **D17 링의 키 번호** = `FocusRingView`의 `IndexLabel`을 켜서 키 번호(1~9)를 쓴다(확정). **설정에서 켜고 끌 수 있다**, 기본 켜짐. 연타 링은 설정과 무관하게 남은 타수를 쓴다.
- **D14 "딱 맞았다" 단서** = 노브가 사라지므로 `FocusRingView` 프리팹에 **고정 고리 자식**(크기 = `endSize`)을 넣는다 — 수축하는 링이 그 고리에 포개지는 순간이 입력 타이밍. 판정 색은 링 플래시 + 기존 `EffectManager` 판정 이펙트(링이 있던 자리).
- **D15 연타 링** = 기준 적 몸 중앙(5번 자리) 하나, `SetLabel` 남은 타수 그대로.
- **D16 닷지 포인트** = 우하단 고정 유지 — 적 기준으로 옮기면 §11-8이 폐기한 문제(적이 화면 밖이면 단서 소실, 패턴 링과 겹침)가 돌아온다.
- **D9 합(§6-1)** = 플레이어 쪽 합은 **전부 꺼진다** — 입력이면 키 베기가, 무입력이면 Idle이 대신한다(**확정**). 적 쪽 합은 그대로다.

---

## Steps

- [x] **Step 1 — `KeySlashSet` (신규 SO)**
  `Pattern/KeySlashSet.cs`, 네임스페이스 `PatternSpace`.
  - `KeySlashSlot[] keys`(길이 9, 인덱스 = 키 0~8). 슬롯 하나 = **변주 리스트** `List<KeySlashVariant>`, 변주 하나 = `ClipAlignment clip` + `SliceSpace.SlicePlane bladePlane`(적 루트 로컬 — §11-3의 canonical 좌표계).
  - **같은 키를 다시 누르면 다음 변주** — 0 → 1 → … → 마지막 → 0. 변주가 하나면 늘 0번.
  - 고르는 함수는 하나다: `KeySlashSet.Resolve(key, pressCount)` = `variants[pressCount % Count]`. `pressCount`(그 키가 곡 안에서 눌린 횟수, 0부터)는 `PatternHandler`가 세어 `KeySlashInfo`에 싣는다 — 애니메이션(`CharacterActionPlayer`)과 절단 각도(`EnemyDirector`)가 **같은 수로 같은 변주**를 고른다(연타의 `MashStrikeFor(Hits)`와 같은 관용구 — 각자 커서를 들면 언젠가 다른 모션에 다른 절단면이 붙는다). 곡 시작(`BeginSong`)에 0으로 리셋.
  - `OnValidate`: 길이 9 강제, 빈 슬롯 경고.
  - 에셋 `04. Datas/KeySlash/KeySlashSet.asset`. 채울 수 있는 것만 채운다(`Swipe_9To1` → 키 1, `Stab_5` → 키 5). 나머지 7칸은 **자산 작업**이며 빈 칸은 무연출이다.

- [x] **Step 2 — `PatternHandler` 판정 분기**
  - `AddPattern`의 오답 분기를 셋으로 가른다: 창 안 다른 키 → **변칙타**(타이밍 판정 그대로 + `MarkIncorrect` + 진행), 창 밖 → **헛손질**(진행 없음, `MarkIncorrect` 안 함). 정답 키 경로는 그대로(정타).
  - 창 = `|Time.time − ExpectedTime| ≤ goodWindow`. 변칙타의 타이밍 결과도 Perfect/Good로 나온다(채점에서 가중).
  - `NodeJudgedInfo`에 `KeyMatched` 추가. 변칙타도 `OnJudged`·`OnNodeJudged`·`OnFocusRingResolved`를 낸다(링 회수 포함).
  - **새 이벤트 `OnKeySlash(KeySlashInfo)`** — 키 입력마다 정확히 한 번(승계 무시 구간 이후, 판정 대상이 없어도). 페이로드: `PointIndex` · `PressCount`(변주 선택) · `Kind`(Matched/OffKey/Whiff) · `Template`(없으면 null) · `NodePosition` · `IsLastNode`. 애니메이션·콤보 끊김이 이것 하나만 듣는다.
  - 입력 경로는 `InputHandler.OnKeyPressed → PatternHandler.OnKeyboardInput → AddPattern` 하나로 줄인다(`Point.ForceDown` 경유 제거). 같은 키 두 번 = 두 번 공격.

- [x] **Step 2-1 — 패턴 입력 시스템 제거**
  - **`Point`**: 포인터 핸들러(`IPointerDown/Up/Enter`)·`OnPointDown`/`OnPointUp`·`ForceDown`·`hitGraphic`·`SetHitAreaRatio`/`ResetHitArea` 삭제. 남는 것은 `image`(노브 판정 색)와 `Visual`의 `CanvasGroup`(노브 표시/숨김)뿐이다. 씬에서 본체 `Image`의 `raycastTarget`을 끈다.
  - **`PatternHandler`**: `IsDragging`·`IsMouseDragging`·`isKeyboardStroke`·`BeginStroke`·`EndStroke`·`OnPointReleased`·`GetPassThroughIndex`·`connectedIndices`·`AppendPointToLine`·`RefreshLinePoints`·`TriggerLineFadeOut`·`ShowGuideLine`/`HideGuideLine`/`GuideTint`·`ApplyHitAreas`·`inactiveHitAreaRatio`·`lineRenderer`/`guideLineRenderer` 필드와 `Update`의 마우스 추적 블록 삭제. `canvasCamera`/`WorldToLocal`도 쓰는 곳이 없어지면 삭제.
  - **`PatternLineRenderer.cs` 삭제**, 씬의 `PointBackground/PatternGuideLine`·`PatternLine` 오브젝트 삭제.
  - **`OnNodeConnected`는 남긴다** — 뜻을 "키가 눌린 노브 자리"로 좁혀 **키 입력마다** 낸다. 구독자 셋(`EffectManager` NodeConnected 이펙트 · `WaitInputStep` · `TutorialDirector`)이 한 줄도 안 바뀐다.
  - 노브 표시(`ApplyKnobVisibility`)·포커스 링·판정 색은 그대로다.
  - **`handoverIgnoreDuration`은 남긴다** — 키 채터링·더블탭이 다음 패턴 첫 노드를 먹는 문제는 획과 무관하다.
  - 디버그 `DebugForceInput`은 `ForceDown` 대신 `AddPattern`을 직접 부른다.

- [x] **Step 2-2 — 한 패턴 안의 같은 키 허용**
  - `Pattern.OnValidate`의 중복 인덱스 에러 삭제. `isMash`의 "정확히 1칸" 규칙은 그대로.
  - 기대던 곳 정리: `connectedIndices` 예외 주석·`GetPassThroughIndex` 재귀 근거는 Step 2-1에서 코드째 사라진다. 포커스 링은 이미 `(owner, position)`으로 회수하므로(`ReleaseRingOf`) 같은 패턴에 같은 자리 링이 둘이어도 맞는 것만 회수된다 — 무변경.
  - **⚠ 같은 키 연속(`1, 1`)의 채터링** — 지금 `handoverIgnoreDuration`은 패턴 경계에서만 막는다. 패턴 안에서 같은 키를 연달아 요구하면 첫 타의 키 채터링이 둘째 노드의 이른 Good으로 먹힐 수 있다(노드 간격 0.125초 > 채터링 + `goodWindow`가 아닐 때). **같은 키의 직전 입력으로부터 `handoverIgnoreDuration` 안의 재입력은 버린다** — 키별 마지막 입력 시각 배열(9칸) 하나. 패턴 경계 가드와 같은 근거·같은 노브다.
  - 링 겹침: 같은 패턴 안에서 같은 키 노드 간격이 `exposureDuration`(0.5초)보다 짧으면 링 둘이 한 자리에 겹친다. 패턴 경계 겹침(§4)과 같은 현상이라 허용하고, 굽기 툴 저장 검증에 **경고**만 추가한다(차단하지 않는다).
  - 템플릿 자동 생성(`PatternTemplateLibrary`)은 손대지 않는다 — 같은 키 반복 템플릿은 손으로 만든다.

- [x] **Step 2-3 — 링 기준점을 적으로** (`PatternHandler` · `EnemyDirector` · `FocusRingView`)
  - `PatternHandler`는 적을 모른 채로 둔다 — **공급자 델리게이트 하나**(`Func<ActivePattern, Vector3?> ringAnchorProvider`, 월드 좌표)를 두고 `EnemyDirector`가 등록한다. 비면 화면 중앙(현행 Point_5 자리)으로 폴백 — 튜토리얼 드릴·디버그 경로가 그대로 돈다.
  - `EnemyDirector`가 예약마다 기준 적을 든다: 큐 접수(`OnPatternQueued`) 시 예측, `BindReservation`에서 실제 상대로 교체(D12). 앵커는 골반 본(휴머노이드), 아니면 루트 + 높이 오프셋. 다수 교전은 `BindReservation` 시점에 플레이어(`PlayerPosition`)에게 가장 가까운 교전 적 하나(D13).
  - `patternPoints`를 **키 0~8 → 화면 오프셋 테이블**(인스펙터 노브 `ringKeyOffset`, 기본 180px)로 대체.
  - 링 위치 갱신은 `LateUpdate`(카메라 Brain 갱신 뒤 — 한 프레임 미끄러짐 방지): `Camera.WorldToScreenPoint` → 화면 안쪽 클램프(마진 = 링 시작 반경 + 오프셋), 카메라 뒤(z<0)면 직전 위치 유지.
  - `OnFocusRingSpawned`/`Resolved`/`MissedArrival`의 위치 인자는 링의 실제 위치. `OnNodeConnected`(키 입력)는 그 키의 링이 있으면 그 자리, 없으면 기준 적 5번 자리.
  - 연타는 5번 자리(D15).

- [x] **Step 2-4 — 노브 제거와 링 프리팹 보강**
  - `FocusRingView` 프리팹에 고정 고리 자식 추가(D14). 링 성공 시 판정 색 플래시.
  - 씬 `PointBackground/Point_1~9` 삭제, `Point.cs` 삭제(Step 2-1에서 남기기로 한 `image`·`CanvasGroup`까지), `ApplyKnobVisibility`/`knobFadeDuration`/`SetJudgementColor` 호출부 삭제. `PointBackground`는 `PatternHandler`·`InputHandler` 부착 지점이라 오브젝트는 남긴다(빈 컨테이너).
  - 링 `IndexLabel` 활성화 — 키 번호(`PointIndex + 1`). 설정값이 꺼져 있으면 감춘다(Step 2-7).

- [x] **Step 2-5 — 전투 UI 정리**
  - `ScoreHudView`: 점수 라벨 유지(D10), 콤보 그룹 축소·가장자리 배치. **`CanvasGroup` 알파로만** — 오브젝트를 끄면 `OnDisable`이 구독을 푼다(§14).
  - `EnemyHealthBarView`는 이미 씬에 하나이고 현재 상대만 따라간다 — 무변경.
  - `ComboPostFxView`·`DodgePointView`·`AmbientEffectLayer`·`EffectOverlayLayer`·`PauseDirector`·`DialogUI`·`TutorialHighlightView` 무변경.

- [ ] **Step 2-6 — 플레이테스트 확인 항목**(QA와 함께)
  - 오프셋 크기(링이 적 몸·베기 애니메이션을 가리는가), 쉐이크·카메라 회전 중 링 읽힘, 예측 교체 순간의 순간이동이 거슬리는가, 방어 패턴 링을 색으로 갈라야 하는가.

- [x] **Step 2-7 — 링 키 번호 설정**
  - 설정 화면이 아직 없다. 값의 저장은 **`GameProgress` 한 곳**(§9 — `PlayerPrefs`를 직접 부르는 다른 클래스를 만들지 않는다): `GameProgress.ShowRingKeyLabel { get; set; }`(기본 true) + 변경 이벤트 `OnSettingsChanged`.
  - `FocusRingView`가 대여(`OnSpawn`) 시 값을 읽고, 이벤트로 살아 있는 링에도 즉시 반영한다.
  - 토글 UI는 **일시정지 패널(`PauseDirector`)에 `Toggle` 하나** — 지금 게임 안에서 설정을 만질 수 있는 유일한 화면이다. 설정 화면이 생기면 같은 프로퍼티에 그 토글을 옮겨 단다.

- [x] **Step 3 — `CharacterActionPlayer` 키 베기 재생**
  - `[SerializeField] KeySlashSet keySlashSet`. `OnKeySlash` 구독 → `HandleMashHit`과 같은 방식(임팩트 직전 `mashPreRoll`부터 트림 끝까지 `PlaySlot`, `isSwing: true`).
  - **마지막 노드(`IsLastNode && Kind != Whiff`)는 임팩트 정렬**: 클립 임팩트 프레임이 `Deadline + ImpactOffset`에 오도록 시작 오프셋을 역산(`impact − (앵커 − 지금) × speed`, 트림 시작으로 클램프). 절단·카메라·히트스톱과 한 프레임에 붙는다.
  - `HandleExchangeCue` **구독 해제** — 입력 합은 키 베기가 대신하고, 대체 재생(무입력)은 재생하지 않는다 → 그 노드에서 플레이어는 Idle(D9). 적 쪽 구독(`EnemyDirector.HandleExchangeCue`)은 그대로.
  - 결정타가 시작된 뒤(`finalStarted`)에는 키 베기를 재생하지 않는다(§6-1 "결정타가 이긴다"와 같은 규칙).

- [x] **Step 4 — 결정타 = 특별 처치 전용**
  - `ChartPlayer.BuildCursors`가 처치 엔트리에 `EnemyCue.finisher`(`[NonSerialized]`)를 찍는다: `killOnSuccess && Attacker.Player && (EngagedCount > 1 || 그 사슬이 elite)`.
  - `SetPattern(..., finisher)` → `ActivePattern.Finisher` → `JudgeTargetInfo`에 실어 보낸다.
  - `SchedulePendingSuccess`: `Attacker.Player`이면서 `Finisher`가 아니면 **결정타를 예약하지 않는다**(마지막 키 베기가 그 자리다). `Attacker.Enemy`(패링 결정타)는 그대로.
  - 특별 처치는 **사슬 전체 정타**여야 한다 — 첫 변칙타/Miss에서 예약을 취소한다(`HandleJudgeTargetFirstMiss`가 `Finisher`면 취소). 이미 시작했으면 안 끊는다(§6).
  - 사슬 정타 여부는 `EnemyDirector`가 사슬 단위로 든다(`chainAllMatched`, 사슬 첫머리에서 true로 리셋) — 사슬 앞 엔트리의 변칙타도 특별 처치를 막아야 하므로 패턴 단위 `AllCorrect`로는 부족하다. `CharacterActionPlayer`는 `EnemyDirector.ChainAllMatched`를 예약 시점에 묻는다.
  - **플레이어 단독 연출**: 특별 처치 예약에서는 적 합(`EnemyDirector.HandleExchangeCue`)과 견제를 걸지 않는다 — 적은 그 구간 가드 자세(§11-6)로 서 있다가 임팩트에 `EnemyDeath`/절단. 클립 구성은 `PlayerAttack` 한 슬롯 안의 클립 시퀀스(`ClipSequence`, 기존)로 저작한다.

- [x] **Step 4-1 — 정예 적**
  - `EnemyCue.elite`(직렬화, 기본 false) — **사슬의 처치 엔트리**에 단다(사슬 전체가 그 적이다). `Pattern Chart Tool` 엔트리 행에 토글 + `정예` 배지.
  - `EnemyDirector`: `[SerializeField] EnemyDefinition eliteDefinition`. `PrepareStage`가 일반 총원과 **정예 수를 따로** 받는다(`ChartPlayer.CountKills`가 둘로 센다) — 정예도 곡 시작 전에 세워 프리웜한다(§5 히치 규칙).
  - 표적 선택(`TakeNearestTarget`): 정예 사슬이면 정예 중 가장 가까운 것, 아니면 정예를 **후보에서 뺀다**. 다음 상대 후보(`standbyOpponent`)도 같은 규칙.
  - 정예 처치도 일반과 같다 — 사슬 정타면 특별 처치(Step 4), 아니면 마지막 키 베기 + 잔여 삽입.
  - 저장 검증(`ValidateForSave`): `elite`인데 `eliteDefinition`을 가진 씬이 없으면 알 수 없으므로 검사하지 않는다. 런타임에 정의가 비면 경고 1회 후 일반 적으로 폴백.

- [x] **Step 5 — 적 HP 단위 변경 (`EnemyDirector` · `ChartPlayer`)**
  - `EnemyDirector`: `[SerializeField] int matchDamage = 2, offKeyDamage = 1`. `SpendHealth(template, amount, showAt)` — `HandleNodeJudged`가 `KeyMatched ? matchDamage : offKeyDamage`를 넘긴다. 연타 타격은 `matchDamage`.
  - `ChartPlayer.BuildCursors`: `chainHealth = 공격 노트 수 × matchDamage`(연타는 목표 타수 × matchDamage). 값은 `EnemyDirector.MatchDamage`에서 읽는다(복제 금지).
  - `InsertResidual(done, owed)`: 노트 수로 바꿔 넘긴다 — `ceil(owed / matchDamage)`(D3).
  - 체력 바(`EnemyHealthBarView`)는 비율만 보므로 무변경.

- [x] **Step 6 — 절단 각도 = 마지막 키**
  - `EnemyDirector`가 판정 대상 예약의 마지막 적중 키와 그 `PressCount`를 기록(`OnKeySlash`, Whiff 제외). `ResolveDeathSet`이 `KeySlashSet.Resolve(key, pressCount).bladePlane`이 있으면 그것으로 `SliceMatch`, 없으면 `Pattern.BladePlane`(현행). 특별 처치는 `Pattern.BladePlane` 그대로.
  - `KeySlashSet` 참조는 `EnemyDirector`에도 같은 에셋을 꽂는다(데이터 원천은 에셋 하나).

- [x] **Step 7 — 채점 (`ScoreDirector` · `ScoreMath`)**
  - `ScoreDirector`가 `OnJudged` 대신 **`OnNodeJudged` + `OnMashHit`**을 듣는다(키 일치 여부가 거기 있다). `offKeyCount` 추가.
  - `ScoreMath.NoteAchievement(perfect, good, offKey, total, goodWeight, offKeyWeight)` — 변칙타는 `offKeyWeight`(기본 0.4)배. 테스트 추가(`Score/Tests`).
  - `IsPerfect()`(SSS)에 `offKey == 0` 추가.
  - **콤보는 정타만 올린다.** 변칙타(`KeyMatched == false`)·헛손질(`OnKeySlash.Kind == Whiff`)·놓친 노트가 표시·채점 콤보를 0으로(D2). 판정 대상이 없는 구간(곡 공백·카운트다운)의 헛손질은 **끊지 않는다** — 곡 사이 손풀기까지 벌하면 억울하다.
  - 콤보 풀(`comboSum`, 분모 `N(N+1)/2`)은 그대로 — 끊기는 이유가 늘었을 뿐 식은 같다.

- [x] **Step 8 — 디버그 강제 입력에 "변칙" 모드**
  - `PatternHandler` 디버그 블록: F4(인스펙터 변경 가능) = 판정 대상의 다음 노드에 **다른 키**를 정시 입력. 오토플레이로는 변칙 경로를 못 만든다(Research §2).

- [x] **Step 9 — 문서**
  - `CLAUDE.md` §1(획 긋기 · 가이드라인 · 판정 영역 축소 · 통과 노드 절 삭제, 노브 + 링만 남김) · §3 입력 계층 규칙(드래그·중복 가드 삭제) · §2(판정 3분기) · §6(결정타 = 특별 처치 전용, 키 베기) · §6-1(입력 합 → 키 베기) · §11-3(절단 각도) · §11-12(HP 단위) · §12(변칙 가중) 갱신, 새 절 "키 베기" 추가.
  - `docs/!Guides/Guide_KeySlashSet.md` — 9칸 저작법(Start/Impact/End, 평면 기입).

## 구현 메모 (Plan과 달라진 점)

- **창이 닫힌 노드는 저절로 넘어간다**(`PatternHandler.SkipMissedNodes`). Plan에 없던 항목이다. 예전엔 늦게라도 정답 키를 누르면 Miss로 진행했는데, 창 밖이 헛손질이 되면서 넘겨 주는 주체가 사라졌다. 이게 없으면 한 노드를 놓친 순간 그 패턴의 나머지가 전부 헛손질이 된다.
- **연타 패턴은 결정타 조건에서 뺐다**(Step 4). 연타의 `PlayerAttack`은 창 끝 마무리 일격이고, 입력 마감(`MashInputDeadline`)이 거기 묶여 있다.
- **링 판정 색 플래시는 넣지 않았다**(Step 2-4). 링은 판정 순간 회수되고, 판정 색은 기존 `EffectManager` 판정 이펙트가 링 자리에서 낸다.
- **`Pattern Chart Tool`의 `정예` 배지는 넣지 않았다**(Step 4-1). 엔트리 행의 `정예 사슬` 토글이 그 역할을 겸한다. 사슬 처치 엔트리에서만 켤 수 있다.
- **씬(`BattleScene`)은 수정만 하고 저장하지 않았다.** 에디터에 이미 저장 안 된 변경이 있었기 때문이다. 수정 내용: `Point_1~9`·`PatternGuideLine`·`PatternLine` 삭제, `ComboGroup` 스케일 0.6, `EnemyDirector.keySlashSet` 연결.
- **`Tutorial` 씬은 손대지 않았다.** `Point_1~9`·라인 오브젝트가 남아 있어 삭제된 스크립트(missing script) 컴포넌트를 들고 있다. 튜토리얼 강조(`HighlightStep`) 슬롯이 그 Point들을 가리키므로 정리 방식은 사용자 결정이 필요하다.
- 일시정지 패널의 링 번호 `Toggle` UI 오브젝트는 만들지 않았다. `PauseDirector.ringKeyLabelToggle` 필드만 있다.

## 범위 밖

- 나머지 7방향 클립 제작/트림(자산 작업).
- 보스(D5). 정예 적의 모델·프리팹·`EnemyDefinition` 에셋 제작(코드는 Step 4-1이 받는다).
- 특별 처치 애니메이션 클립 제작(슬롯은 `Pattern.PlayerAttack`).
- `Pattern Chart Tool`·`Pattern Action Editor`의 합 저작 UI 정리 — 데이터는 남아 있고 대체 재생이 여전히 쓴다.
- 튜토리얼 드릴의 문구("획을 그어라" 류)가 있으면 별도 작업.
