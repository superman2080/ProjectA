# Plan: 포커스 링 가시성 개선 — 화면 하단 고정 레인

근거: `docs/FocusRingLane/Research_FocusRingLane.md`
("레인" 정의는 Research 첫머리 — 화면 중하단 고정 띠, 코드상 `focusRingParent` 아래 새 앵커 `laneCenter`)

## 완성 그림

```
                (적 · 캐릭터 — 링이 더는 몸 위에 안 뜬다)

         ▶      ▶   ▶        ┌───┐        ◀   ◀      ◀
        (7)    (3) (3)       │ 3 │       (3) (3)    (7)
                             └───┘
                      화면 중하단 고정 레인
```
- 가운데 = **지금 눌러야 할 키 숫자**(판정 대상의 다음 노드).
- 노드마다 **표시 한 쌍**(좌·우)이 노출 시간 동안 가운데로 등속으로 다가와 정각에 숫자 테두리에 닿는다.
- 맞게 누르면 가운데 숫자가 **그 키 방향**(칼이 끝나는 방향, §1-1)으로 두 동강 나며 흩어지고, 곧바로 다음 숫자가 뜬다.

---

## 결정 사항 — **확정**(2026-11-21 피드백 반영)

### D1. 레인 위치 — **확정: 화면 하단에서 높이 22% 지점, 가로 중앙**
- 씬 오브젝트 `laneCenter`(RectTransform, `focusRingParent` 자식)의 자리로 둔다 → 씬에서 눈으로 맞춘다. 코드에 상수 없음.
- 정중앙은 적·캐릭터(카메라 `frameAtHips`), 맨 아래는 대사창(`DialogUI`)·HUD와 다툰다.

### D2. 다가오는 표시 — **확정: 이번엔 지금 `FocusRingView`를 고쳐 임시로 쓰고, 나중에 레인 전용 뷰를 새로 만든다**
- 스케줄·풀·회수(`ScheduledSpawn` · `PoolKey.FocusRing` · `(owner, position)` 회수 · `OnArrived`)는 **그대로**. 바뀌는 건 "크기 수축" → "양쪽 표시가 `markerStartDistance`에서 0으로 등속 이동" 하나.
- 끝 거리 0 = 표시가 숫자 테두리 바깥 면에 닿는 자리(테두리 반폭은 프리팹이 정한다).
- **임시다** — 레인 전용 새 뷰(표시 아트 포함)는 별도 작업으로 만들어 갈아 끼운다(범위 밖). 그때 바뀌는 건 뷰 클래스·프리팹뿐이도록, `PatternHandler`는 `FocusRingView`의 `Initialize`·`OnArrived`·`SetQueued`·`SetLabel` 계약만 쓴다.

### D3. 동시에 여러 쌍이 다가올 때 구분 — **확정: 표시에 작은 키 숫자 + 다음 노드 쌍만 불투명**
- 노드 간격 0.2초·노출 0.5초면 2~3쌍이 동시에 산다(Research §2-8). 표시마다 작은 숫자(지금 `indexLabel` 재사용)를 달아 **다음에 올 숫자를 미리 읽게** 하고, 가운데 숫자의 쌍이 아닌 것은 알파 `queuedMarkerAlpha`(0.45)로 낮춘다.
- Hellsinger 원형은 표시에 정보가 없지만, 그쪽은 아무 공격이나 되고 이쪽은 키가 정해져 있어 미리보기가 필요하다.

### D4. 가운데 숫자를 누가 구동하나 — **확정: `PatternHandler`가 직접 부르는 뷰 하나(`KeyLaneView`)**
- 노드가 바뀌는 순간 중 **놓친 노드 넘김(`SkipMissedNodes`)엔 이벤트가 없다**(Research §2-6). 숫자는 링과 같은 §4 표시 계층이라 `PatternHandler`가 링을 직접 다루듯 숫자도 직접 다룬다: `Show(key)` / `Cut(...)` / `Drop()` / `SetMashCount(n)` / `Clear()`.
- 공통 규칙 "연출은 이벤트만 구독"은 연출 쪽 규칙이다 — 이건 판정 UI 본체다.
- 대안(안 함): `OnNodeSkipped` 이벤트를 새로 내고 `KeyLaneView`가 구독.

### D5. 입력별 가운데 숫자 반응 — **확정 표**(짧은 쉐이크 추가 · 회색 없음)

| 입력 | 서사(§13) | 숫자 반응 |
|---|---|---|
| 정타 | 정해진 박에 정해진 칼 | **누른 키 방향으로 두 동강** — 칼선이 숫자를 가로지르고 두 조각이 칼선의 법선 방향으로 벌어지며 페이드(`cutDuration` 0.35초). 키 5(찌르기)는 쪼개지지 않고 **앞으로 커지며 흩어진다** + **레인 쉐이크** |
| 변칙타 | 박은 맞았지만 칼이 흐트러져 막힘 | **누른 키 방향 칼선만 지나가고 갈라지지 않는다** — 숫자가 그 방향으로 튕기듯 흔들린 뒤 사라진다 + **레인 쉐이크** |
| 놓친 노드(창 닫힘) · 마지막 노드 만료 | 박을 못 읽었다 | 숫자가 색 그대로 아래로 떨어지며 사라진다(쉐이크 없음) |
| 헛손질(창 밖) | 〃 | 숫자 반응 없음(지금도 상태 불변) |

- 반응은 **입력 순간**에 낸다(칼 임팩트에 맞추지 않는다 — 판정 피드백은 입력 즉시, §1-1). 판정 색 이펙트(Perfect/Good)는 `EffectManager`가 지금처럼 그 자리에 얹는다.
- **레인 쉐이크**: 정타·변칙타 입력 순간 `KeyLaneView` 루트(테두리·숫자)를 짧게 흔든다. ⚠ 다가오는 표시는 흔들지 않는다(위치가 타이밍 단서다). `shakeDuration` 0.08초, `shakeAmplitude` 6(캔버스 단위), 감쇠하는 무작위 오프셋, 끝나면 원위치. 연타 타격은 펀치만(초당 8타면 계속 흔들린다).
- 반응 조각은 숫자 본체와 **따로 산다** — 숫자 본체는 같은 프레임에 다음 키로 바뀐다(노드 간격 0.2초라 반응이 끝나기를 기다릴 수 없다).

### D6. 베어짐 구현 — **확정: 숫자 사본을 회전한 stencil `Mask` 반쪽 둘에 넣는다(셰이더 없음)**
- **숫자 글자 자체가 칼선을 따라 두 동강 난다.** 조각 하나 = 칼선 각도로 회전한 `Mask`(+ 반평면 Image: 한 변이 칼선에 붙은 큰 사각형, `showMaskGraphic` 끔) 안에 숫자 `TMP_Text` 사본(역회전으로 똑바로). 두 조각이 칼선 법선 ±방향으로 이동 + 알파 감소.
- ⚠ **`RectMask2D`는 못 쓴다** — 회전을 무시하고 축 정렬 사각형으로 잘라 대각선(키 1·3·7·9)에서 사선으로 안 갈라진다.
- 칼선 각도 = `KeyDirection(key)`의 각도(키 1 = 우상→좌하 대각, 4/6 = 수평, 2/8 = 수직).
- 조각 묶음은 `KeyLaneView`가 소수(`cutPoolSize` 4)를 들고 돌려 쓴다. 반납 때 위치·회전·알파를 되돌린다.
- 대안 B: 숫자 1~9 스프라이트 + 반평면 clip UI 셰이더(`dot(pos − center, normal) < 0` discard) — 숫자를 전용 아트로 바꿀 때 옮긴다. 대안 C(안 함): TMP 글리프 메시 직접 절단 — 코드가 크다.

### D7. 연타 — **확정: 표시 한 쌍 + 가운데 남은 타수**
- 표시는 `MashInputDeadline`까지 다가온다(지금 수축과 같은 시간). 가운데 = 남은 타수(`UpdateMashRingLabel` 자리에서 `SetMashCount`), 타격마다 숫자 펀치(크기 1.15→1).
- 목표 타수를 채우는 타격에 D5 정타 반응(대각 기본 = 키 1 방향)을 낸다.

### D8. 표시가 정각에 닿은 뒤 — **확정: 표시는 정각에 회수, 숫자는 창이 닫힐 때까지 남는다**
- 표시 쌍은 지금처럼 정각에 `OnArrived` → `OnFocusRingMissedArrival` → 회수(이벤트 계약 그대로).
- 숫자는 노드가 판정·넘김될 때까지 남는다(D4) → 늦은 Good 때도 숫자가 보인다(Research §2-7의 공백 해소).

### D9. `ShowRingKeyLabel` 설정 — **확정: "표시의 작은 숫자(D3)" 토글로 의미 이전**
- 가운데 숫자는 끌 수 없다(정보의 핵심). 설정 이름·저장 키·일시정지 토글은 그대로, 툴팁 문구와 `FocusRingView` 적용 대상만 바꾼다.

### D10. 적 몸 투영 코드 — **확정: 판정 링은 레인만 쓰고, 탐색 개시 링은 적 몸에 남긴다. 링 전용 적 배선은 지운다**
- 탐색 개시 링(`ShowPromptRing`, §18)은 "어느 적에게 걸 수 있다"가 정보라 적 몸에 있어야 한다 → `AnchorLocalOf`·`ringKeyOffset`·`ringScreenMargin`·`worldCamera`는 **개시 링 전용으로 남는다**. 개시 링은 표시 이동 없이 숫자만 띄운다(`StopShrinking` 상태로 대여 — 지금 동작과 같음).
- 지울 것(판정 링이 안 쓰면 쓰는 곳 0): `PatternHandler.RingAnchorProvider` · `AnchorLocal(owner)` · `EnemyDirector.RingAnchorAt` · `Reservation.ringTarget` · `PredictRingTarget`와 그 대입 두 곳.
- `OnNodeConnected`의 위치 = 레인 중앙(`KeyWorldPosition` 대체). `NodeConnected` 이펙트가 가운데 숫자 자리에 난다.

### D11. 이름 — **확정: `FocusRingView` · `PoolKey.FocusRing` · `FocusRing.prefab` · 링 이벤트 이름 유지**
- 더는 링 모양이 아니지만 §4·문서·이벤트 이름이 전부 "포커스 링"이다. 바꾸면 프리팹 배선·직렬화·문서가 번진다. 클래스 주석에 "이제 레인의 다가오는 표시 한 쌍"이라고 적는다.

---

## 구현 단계

### - [x] Step 1. `FocusRingView` — 수축 → 양쪽 표시 이동 (D2 · D3 · D9 · D11)
- 직렬화: `endSize`·`targetRing` 제거, `leftMarker`·`rightMarker`(RectTransform), `markerStartDistance`(캔버스 단위, 기본 420) 추가.
- `Initialize(displayIndex, color, type, targetLocalPos, duration)` — `startScale` 인자 제거(호출부 둘 수정).
- `ShrinkRoutine` → `ApproachRoutine`: 표시 x = `±markerStartDistance × (1 − t/duration)` **선형**, 끝나면 `OnArrived`. 루트 자리는 대여 때 한 번 정하고 안 움직인다.
- `SetQueued(bool)` — 알파 `queuedMarkerAlpha` / 1 (D3). `OnDespawn`에서 1로 되돌린다.
- `indexLabel`은 표시의 작은 숫자(D3), `ShowRingKeyLabel`이 이것만 켜고 끈다(D9). 연타면 숨긴다(타수는 가운데로 감).
- 개시 링용: `ShowStatic(key)` — 이동 없이 숫자만(지금 개시 링 동작 그대로).
- 완료 판정: 컴파일 통과, 클래스·`ShowRingKeyLabel` 툴팁 주석 갱신.

### - [x] Step 2. `PatternHandler` — 레인 자리 (D1 · D10)
- 직렬화 `laneCenter`(RectTransform) 추가. 판정 링 자리 = `laneCenter.anchoredPosition`(부모 `focusRingParent` 로컬) 고정. 연타도 같은 자리.
- `LateUpdate`의 활성 링 추적 루프 삭제(자리가 안 움직인다). 개시 링 추적은 남긴다.
- `RingLocalPosition` · `RingWorldPosition` · `KeyWorldPosition` → 레인 중앙 하나로 단순화. `AnchorLocal(owner)`·`RingAnchorProvider` 삭제.
- `focusRingStartScale` 삭제(Step 1과 짝).
- 완료 판정: 컴파일 통과, `EffectManager` 판정 이펙트가 레인 중앙에 난다.

### - [x] Step 3. `EnemyDirector` — 링 전용 배선 삭제 (D10)
- `handler.RingAnchorProvider = …` 등록·해제, `RingAnchorAt`, `Reservation.ringTarget`, `PredictRingTarget`, `r.ringTarget = NearestEngaged()` 삭제. ⚠ `NearestEngaged` 자체는 다른 쓰임이 있는지 확인 후 남기거나 지운다.
- 완료 판정: 컴파일 통과, `Enemy/Tests` 통과.

### - [x] Step 4. `KeyLaneView` 신규 (`UI/KeyLaneView.cs`) — 가운데 숫자 + 반응 (D5 · D6 · D7)
- 직렬화: `keyLabel`(TMP), `frame`(Image, 숫자 테두리), 반응 조각 프리팹(회전 stencil `Mask` 반쪽 둘 + 각자 TMP 사본, D6), `cutPoolSize` 4, `cutDuration` 0.35, `cutTravel`(조각 이동 거리), `dropTravel`, `shakeDuration` 0.08, `shakeAmplitude` 6.
- API: `Show(int key)` · `Hide()` · `Cut(int pressedKey, bool matched)` · `Drop()` · `SetMashCount(int n, bool punch)` · `Clear()`.
  - `Cut(...)` 공통: 루트 쉐이크 시작(D5). 진행 중이면 다시 시작.
  - `Cut(matched: true)`: 현재 숫자로 조각 묶음 하나를 빌려 칼선 = `KeyDirection(pressedKey)` 각도로 두 동강. 키 5는 확대·페이드.
  - `Cut(matched: false)`: 칼선 표시만 + 숫자 사본 흔들림·페이드(안 갈라짐).
  - `Drop()`: 숫자 사본(색 그대로) 아래로 이동·페이드. 쉐이크 없음.
- 반응은 `Update`에서 `Time.deltaTime`으로 진행(timeScale을 따른다 — 튜토리얼 슬로우와 같이 느려진다). 반납 때 위치·회전·알파 복원, 쉐이크는 끝나면 루트 원위치.
- `KeyDirection`은 `PatternHandler`의 private static이다 — `KeyLaneView`가 같은 한 줄을 갖거나 `PatternHandler.KeyDirection`을 `internal static`으로 연다(후자 추천 — 키 방향 식이 하나여야 한다).
- 완료 판정: 컴파일 통과.

### - [x] Step 5. `PatternHandler` → `KeyLaneView` 호출 (D4 · D5 · D7 · D8 · D3)
- 직렬화 `keyLane`(KeyLaneView). 비면 조용히 무동작(공통 규칙).
- 가운데 숫자 갱신: `LateUpdate` 끝에서 "판정 대상의 현재 노드 키"(`JudgeTarget.ExpectedPointIndex`, 연타면 남은 타수, 없으면 `Hide`)를 `keyLane`에 넣는다. 같은 값이면 아무것도 안 함.
- 반응 호출 지점:
  - `JudgeInput` 판정 직후(`OnKeySlash` 옆) → `Cut(index, matched)`.
  - `SkipMissedNodes`에서 노드를 넘길 때마다 → `Drop()`.
  - `ExpireOverduePatterns`에서 마지막 노드 미입력 만료 → `Drop()`.
  - `HandleMashHit` → `SetMashCount(remaining, punch: true)`, 목표 타수 도달 타격 → `Cut(0, true)`.
  - `ClearAllPatterns` → `Clear()`.
- ⚠ 반응을 먼저, 가운데 숫자 교체를 그다음에(같은 프레임) — 반응 조각이 "방금 숫자"를 복사해야 한다.
- 다음 노드 쌍 강조(D3): `LateUpdate`에서 활성 링 중 (판정 대상, 현재 노드)만 `SetQueued(false)`, 나머지 `true`.
- 완료 판정: 오토플레이(§8)로 곡 하나를 돌려 숫자가 노드마다 바뀌고 베어진다. F3(무입력)에서 떨어지고, F4(변칙타)에서 안 갈라진다.

### - [x] Step 6. 프리팹 · 씬 배선 (D1)
- `FocusRing.prefab`: `targetRing` 제거, `LeftMarker`·`RightMarker` Image 자식 + 작은 `indexLabel`. 표시 그림은 임시로 기존 `Focus` 스프라이트를 세로로 납작하게(아트는 나중).
- `KeyLane.prefab` 신규(`03. Prefabs/UI/`): 테두리 + 숫자 + 반응 조각 프리팹(조각 = `Mask` + 반평면 Image + TMP 사본 × 2).
- 완료 판정 추가: 키 1·3·7·9 정타에서 숫자 글자가 **사선으로** 갈라진다(축 정렬로 잘리면 D6 위반).
- `BattleScene` · `CombatRig` · `Tutorial`: `focusRingParent` 밑에 `LaneCenter`(D1 자리) + `KeyLane` 인스턴스, `PatternHandler.laneCenter`·`keyLane` 배선. Unity CLI로 한다(YAML 손편집 금지).
- 튜토리얼 강조 저작물(`HighlightStep`) 중 링 자리를 가리키던 것이 있으면 레인으로 다시 가리킨다.
- 완료 판정: 세 씬 각각 플레이 — 레인이 중하단에 뜨고 적 위엔 판정 링이 없다. 탐색 개시 링은 여전히 적 몸에 뜬다(`Explore_Stage1`).

### - [x] Step 7. 문서 갱신
- 루트 `CLAUDE.md` §1(링 위치 문단 → 레인), `UI/CLAUDE.md` §4(수축 → 다가오는 표시, 가운데 숫자 `KeyLaneView`, 반응 표), §2-1(연타 게이지 = 레인 가운데 타수), §18 개시 링 문구 확인. `Enemy/CLAUDE.md` §11-1의 `ringTarget` 언급 삭제. 폴더 구조에 `KeyLaneView.cs` 한 줄.
- 완료 판정: `ringTarget`·`RingAnchorProvider`·`ringKeyOffset`(판정 링 의미) 언급이 문서에 안 남는다(개시 링 설명 제외).

---

## 구현 메모 (Plan 밖에서 생긴 것)
- **`DodgePointView`(기습 회피 닷지 포인트, §11-8)도 같은 `FocusRing` 프리팹을 쓴다** — Research에서 놓쳤다. `Initialize` 시그니처 변경에 맞춰 `ringStartScale`을 지우고 표시 숫자를 끈다(`HideKeyNumber`). 이제 우하단 아이콘으로 양옆 표시가 다가온다(오른쪽 표시는 화면 밖에서 출발할 수 있다). 레인 전용 뷰를 만들 때 닷지 포인트도 같이 본다.
- **튜토리얼 `HighlightStep`의 `Point5` 슬롯**(연타 "아무 점이든 빠르게 연타")이 화면 가운데(`Visual`)를 가리켰다 → `Tutorial` 씬 `SequenceRunner` 바인딩을 `LaneCenter`로 바꿨다. 슬롯 이름 `Point5`는 저작물(`Seq_Tutorial`) 문자열이라 그대로 뒀다.
- 표시·숫자·조각 크기는 임시값(프리팹 `FocusRing` · `UI/KeyLane`) — 1280×720 캡처에서 작게 보인다. 아트와 함께 조정.

## QA 수정 (QA_FocusRingLane.md)
- [x] BUG-01 레인이 화면 31.9%에 뜸 — `LaneCenter`가 1400 정사각형 `FocusRingParent` 밑이라 앵커가 화면 비율이 아니었다. 세 씬 모두 **루트 Canvas 직속**(PatternHandler 바로 앞 형제)으로 옮겼다. 코드는 위치만 읽으므로(`InverseTransformPoint`) 변경 없음.
- [x] BUG-02 베어진 조각이 다음 숫자와 겹쳐 읽힘 — 조각 시작 알파 `pieceStartAlpha` 0.7 + 제곱 감쇠, `cutTravel` 60 → 120(프리팹 값 포함).
- [x] BUG-03 키 5 찌르기에 수평 칼선 — 칼선은 `Split`·`Deflect`에만 켠다.
- [x] BUG-04 옛 수축 표현 — 루트 `CLAUDE.md` 그림·이벤트 목록, `UI/CLAUDE.md`, `DodgePointView` 툴팁·`Show` 요약 주석 정리.
- [x] BUG-05 조각이 첫 프레임에 알파 1로 번쩍임 — `KeyLaneCutPiece.Begin`이 시작 알파(`pieceStartAlpha`)를 받아 첫 프레임부터 그 값으로 그린다.

## 추가 결정 (2026-11-21)
- [x] 판정 대상이 없으면 레인 테두리도 숨긴다 — `KeyLaneView.frame`을 숫자와 함께 켜고 끈다(시작은 숨김). 베어짐 조각은 그대로 끝까지 재생.

## 범위 밖
- **레인 전용 다가오는 표시 뷰 새로 만들기**(D2) — 이번엔 `FocusRingView` 임시 사용.
- 표시·테두리·조각의 최종 아트(지금은 기존 스프라이트로 임시).
- 표시 위치 옵션(Hellsinger식 접근성 설정) — 필요해지면 `laneCenter` 자리를 설정값으로 옮기면 된다.
- 판정 → 음악 되먹임(Research_ReferenceGames의 빈 층) — 별개 주제.
