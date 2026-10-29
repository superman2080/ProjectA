# Plan — 합 구간의 결투 거리 커브 구동 (ExchangeCurveDrive)

근거: `Research_ExchangeCurveDrive.md`

## 목표

`Pattern.duelDistanceCurve`(와 `duelHeightCurve`)가 **도착 이후 ~ 결정타 시작** 구간에서도 구동되게 한다. 합 노드마다 키를 찍으면 그 거리가 실제 플레이에 나온다. 패턴액션툴 프리뷰는 이미 그렇게 그리고 있어 **툴은 고치지 않는다**.

## 결정

- **D-1. 커브는 하나, 시계만 둘을 잇는다.** 결정타 재생 중에는 지금의 재생 헤드 시계(`DuelCurveTime`)를 그대로 쓰고, 그 이전에는 **결정타 예약에 이어 붙인 월드 시계**를 쓴다:
  `preRel = (Time.time − pendingScheduleStart) − pendingAuthored`
  결정타가 시작하는 순간 두 시계가 같은 값(`−pendingAuthored`)이라 이음매가 없다. 압축·정지 예산이 없으면 `Time.time − impact`와 같아 툴의 `t`와 일치한다.
- **D-2. 저작 필드 0개.** 합 칸별 거리 필드를 만들지 않는다(진실의 원천이 커브 하나로 남는다).
- **D-3. 연타는 명시적으로 제외한다.** 연타도 마무리 일격 예약이 있어 안 막으면 연타 창 내내 미끄러진다(§2-1).
- **D-4. 결정타 예약이 없으면 지금처럼 홀드.** (빈 슬롯 · 방어 패턴 첫 미스 취소 · §16 취소)
- **D-5. 구르기 뒤 복귀는 "이동이 끝나는 시각의 커브 값"으로 간다.** 결정타 이전 시계가 월드 시계라 그 시각의 값을 미리 구할 수 있다.

## 단계

- [x] **Step 1 — `CharacterActionPlayer`: 결정타 이전 시계 공개**
  - `public float PendingImpactAlignTime => hasPending ? pendingImpactAlignTime : float.NaN;`
  - `public float PendingDuelCurveTime => hasPending ? (Time.time - pendingScheduleStart) - pendingAuthored : float.NaN;`
  - 주석: D-1의 식과 "결정타 시작 순간 `DuelCurveTime`과 같은 값"이라는 이음매 근거, 히트스톱·압축이 이 구간에 없다는 근거(Research 1-2).
  - `DuelCurveTime` 자체는 **안 바꾼다** — `ShouldDeferHandover`/`IsCurveDriving`이 "지금 재생 중인 결정타"만 묻는 데 쓰고 있어 의미를 넓히면 인수인계 보류가 다음 패턴 예약에도 걸린다.

- [x] **Step 2 — `PlayerCombatMover`: 커브 시각 해석을 한 곳으로**
  - `private float ResolveCurveTime()` 추가:
    1. `PlayingImpactAlignTime ≈ curveImpactTime` → `DuelCurveTime` (지금 경로)
    2. 아니고 `!curveTemplate.IsMash && PendingImpactAlignTime ≈ curveImpactTime` → `PendingDuelCurveTime`
    3. 그 외 `NaN`
  - `TickCurveDrive`가 이 함수를 쓰게 바꾼다. 관문 차단 로그(`logBlockedGate`/`logBlockedNaN`)는 그대로 두고, 결정타 이전 구동 프레임 수를 `logPreFinalFrames`로 따로 센다(진단 로그 한 줄에 추가).
  - `IsCurveDriving`은 **바꾸지 않는다**(Step 1의 이유).

- [x] **Step 3 — 구르기 뒤 복귀 (D-5)**
  - `ResumeCurveAfterRoll`에서 목표 시각을 `endRel = max(startRel, preRel + ResumeBlend)`로 잡는다(`preRel`은 `ResolveCurveTime()`; `NaN`이면 지금처럼 `startRel`).
  - 이동 시간은 `endRel == startRel`이면 지금처럼 `curveImpactTime + startRel − Time.time`, 아니면 `ResumeBlend`.
  - `ResumeBlend`는 `private const float` 0.15초(구르기 끝에서 커브로 붙는 짧은 이음매). 이동 중에는 `Update`가 커브 구동을 안 하므로(`!moving`일 때만) 이동이 끝나는 프레임에 커브 값과 정확히 맞는다.

- [x] **Step 4 — 문서 갱신**
  - CLAUDE.md §6-1: "거리 커브는 홀드다(제자리 공방)" → 결정타 이전 구간도 같은 커브가 월드 시계로 구동된다(D-1 식, 이음매 근거, 연타 제외).
  - CLAUDE.md §11-9: "시각의 출처는 `DuelCurveTime` 하나다" → 결정타 재생 중 / 이전 두 시계와 이어 붙인 지점. "구동 구간 = 플레이어 클립 재생 구간" → "도착 이후 ~ 커브 끝"(연타 제외). 늦은 입력 따라잡기와의 어긋남(Research §4-1)을 한계로 적는다.
  - CLAUDE.md §2-1: 연타에서 커브가 안 도는 근거를 `NaN` → `IsMash` 제외로 바꾼다.
  - `docs/!Guides/Guide_CharacterActionTrim.md`의 거리 커브 절에 "합 노드 자리에도 키를 찍을 수 있다" 한 줄.

- [x] **Step 5 — QA (`game-qa-tester`)**
  - Pattern(8, 5, 2, 1)에 노드 0·1·2 시각(툴 타임라인의 노드 선)마다 다른 간격 키를 찍고 실제 플레이에서 합마다 거리가 바뀌는지.
  - 결정타 시작 프레임에 순간이동이 없는지(`logDuelCurve` 켜고 gap 극값 확인).
  - **회귀**: Pattern(6, 1, 8) — 예전 결정타 시작 순간이동이 연속 이동으로 바뀌었는지. 나머지 커브 템플릿(Research 2-2 표)은 동작 불변.
  - 연타 패턴에 커브를 줘도 연타 창에서 안 움직이는지.
  - 합 구간 중 기습 회피 → 구른 뒤 튀지 않고 커브로 붙는지.
  - 방어 패턴 첫 미스 → 홀드 후 임팩트에 피격.

## 범위 밖

- 늦은 입력 따라잡기 구간에 거리를 클립 배속에 맞추는 것(한계로 문서화만).
- 정지 예산 F·첫 노드 클램프를 툴 프리뷰가 모델링하는 것.
- 적 위치 이동(적은 계속 고정 — §11-9).
