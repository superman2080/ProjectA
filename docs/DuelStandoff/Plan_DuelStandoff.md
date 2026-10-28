# Plan — DuelStandoff (상위 계획 · 순서와 공통 결정)

근거: `docs/DuelStandoff/Research_DuelStandoff.md`(§7 확정 사항) · `docs/EnemyHealth/Research_EnemyHealth.md` · 결정 기록: `docs/DuelStandoff/Decisions_DuelStandoff.md`

작업이 넷으로 나뉜다. **이 문서는 순서와 넷이 공유하는 결정만 든다** — 단계는 각 Plan에 있다.

| # | Plan | 하는 일 | 의존 |
|---|---|---|---|
| 1 | `Plan_DuelStandoff_1_BeatClip.md` | 클립이 몇 박인지 수집하는 툴 + 박 → 배속 계산(배속 ≥ 1) | 없음 |
| 2 | `Plan_DuelStandoff_2_PlayerExchange.md` | 플레이어: 노드 하나 = 합 클립 하나(리드인을 노드 반응으로 변형) | 0, 1 |
| 3 | `Plan_DuelStandoff_3_EnemyExchange.md` | 적: 견제가 첫 노드를 묻고, 노드마다 막는다 + 노드 타격 이펙트 | 0, 1, 2 |
| 4 | `docs/EnemyHealth/Plan_EnemyHealth.md` | 적 체력 · 잔여 패턴 끼워 넣기 · 재시도 대체 | 0 |

**권장 순서: Step 0 → 1 → 2 → 3, 4는 Step 0 뒤 언제든.** 4는 1~3과 코드가 거의 안 겹친다(공유하는 것은 아래 Step 0의 이벤트 하나).

---

## 공통 결정

### 용어

- **합(合)** — 정답 노드 하나에 대응해 두 배우가 주고받는 짧은 공방 한 번. 코드에서는 패턴의 **교환 클립 리스트**(`playerExchangeClips` / `enemyExchangeClips`)의 원소 하나가 노드 하나에서 재생되는 것이다.
- **결정타** — 마지막 노드 뒤의 기존 베기(`PlayerAttack`/`PlayerParry`, 임팩트 정렬). 이 작업은 결정타를 **한 줄도 안 바꾼다**.
- **박 클립** — 재생 길이를 초가 아니라 **박 수**로 지정한 `ClipAlignment`(`beats > 0`). 박 → 초 변환은 그 곡의 BPM으로 런타임에 한다.

### 노드 i와 클립 i의 대응

```
노드:      0        1        2        3(마지막)
판정 성공: ↓        ↓        ↓        ↓
플레이어:  [합 0 ──][합 1 ──][합 2 ─┐ (결정타 예약 시작이 끊는다)
                                   [결정타 ────── 임팩트]
적:   [견제 ─]↓    [막기 0 ][막기 1 ][막기 2 ─┐
      (묻기)                                [EnemyHit / 사망 / 패링 — 기존]
```

- **원소 i는 노드마다 정확히 한 번 시작한다**(i = 0 … 노드 수 − 2). 시작 시각은 둘 중 먼저 오는 쪽이다:
  1. **입력** — 노드 i가 Good/Perfect로 판정된 순간. 그 자리에서 처음부터 재생한다.
  2. **대체 재생** — 노드 i의 Good 창이 닫히는 순간(`그 노드의 예정 시각 + goodWindow`)까지 Good/Perfect 입력이 없으면, 그때 **예정 시각에 시작한 것처럼** 재생한다(지난 `goodWindow`만큼 클립을 앞으로 감아 시작 — 박이 어긋나지 않는다).
     <!-- 대체 재생: 플레이어 입력이 끝내 없을 때 노드의 예정 시각에 맞춰 애니메이션(밀림 짝, 없으면 합 원소)을 대신 시작하는 것. 코드에서는 아래 Step 0의 `OnExchangeCue`가 `ByInput = false`로 나가는 경우다. -->
  - 창이 닫힌 뒤에는 Good/Perfect가 원리적으로 안 나온다(늦은 입력은 전부 Miss) — 그래서 "끝까지 입력이 없다"를 판단할 수 있는 가장 이른 순간이 창 끝이다.
  - **Miss 입력(타이밍 Miss · 오답)은 '입력 없음'으로 친다** — 합을 시작하지 않고 대체 재생을 기다린다. 그래서 **어느 노드든 합은 반드시 나오고**, 플레이어가 놓쳐도 공방의 박은 끊기지 않는다(§6 "실패해도 칼은 나간다"와 같은 결).
  - **대체 재생은 합 원소 i가 아니라 '밀림 짝'을 재생한다**(아래 절) — 놓친 노드는 화면의 동작으로도 놓친 것으로 보인다(플레이어가 밀리고 적이 밀어붙인다). 밀림 짝이 배선되지 않은 패턴만 합 원소 i로 폴백한다.
  - 마지막 노드에는 합이 없다 — 그 자리는 결정타가 든다(§6을 안 건드리는 가장 단순한 규칙. 결정타는 와인드업 p50 0.26초라 **마지막 노드보다 먼저** 시작하므로 마지막 합을 자연스럽게 끊는다).
- **결정타가 이미 시작한 배우에게 온 합 신호는 버린다.** 결정타(플레이어 `PlayerAttack`/`PlayerParry`, 적 `EnemyAttack`)는 임팩트에서 역산해 예약되므로 와인드업이 길면 마지막 합 노드의 신호(특히 창 끝의 대체 재생)보다 먼저 시작할 수 있다 — 그때 합을 재생하면 **결정타가 끊겨 칼이 임팩트에 안 닿는다**(§6 정렬 붕괴). 결정타가 늘 이긴다.
- **원소는 자기 박 수만큼 재생되고, 다음 원소·결정타가 오면 끊긴다.** 박이 다 지나도 아무것도 안 한다 — 클립은 트림 뒤로 이어 재생되고 다음 것이 끊는다(§6 "트림 끝은 재생 끝이 아니다"와 같은 결).

### 밀림 짝 — 대체 재생에서 재생할 애니메이션 클립 한 쌍

<!-- 밀림 짝: 놓친 노드의 대체 재생에서 두 배우가 함께 재생하는 애니메이션 클립 한 쌍(플레이어 클립 + 적 클립). 코드에서는 `ExchangeMissPair`이고, 그 목록을 든 에셋이 `ExchangeMissSet`이다. -->

- **데이터는 `PatternData`와 같은 꼴의 직렬화 클래스다** — `ExchangeMissPair { ClipAlignment player; ClipAlignment enemy; }`. 플레이어 클립(밀림·튕겨남)과 적 클립(밀어붙임)이 **한 항목에 묶여 있어** 짝이 어긋날 수 없다(두 리스트로 나누면 "플레이어 3개 · 적 2개"가 표현 가능해진다).
- **목록은 패턴이 아니라 따로 둔 에셋이 든다** — `ExchangeMissSet`(ScriptableObject, `List<ExchangeMissPair>`). 패턴은 `Pattern.exchangeMissSet` 참조 하나만 든다. 여러 패턴이 한 세트를 공유할 수 있으므로 **노드마다 놓친 경우의 클립을 따로 저작하지 않는다.**
- **세트는 두 단계로 정해진다** — ① 패턴이 지정한 세트(`Pattern.exchangeMissSet`) → ② 없으면 **공용 세트**(`PatternHandler.defaultExchangeMissSet`, 씬 직렬화 필드) → ③ 둘 다 없거나 비었으면 합 원소 i(예전 규칙). 공방의 성격(가벼운 베기 · 무거운 내려치기)마다 다른 밀림이 필요한 패턴만 세트를 달고, 나머지는 공용 세트에서 무작위로 가져다 쓴다.
  - 공용 세트를 씬에 두는 이유: 고르는 주체가 `PatternHandler`라(아래) 같은 자리에 있어야 '패턴 → 공용' 해석이 한 곳에서 끝난다. 에셋 경로를 코드에 박지 않는다(`goodWindow`처럼 씬 값이다).
- **지금까지 재생한 것과 다른 짝을 고른다** — 세트마다 **아직 안 나온 짝 중에서 무작위**로 고르고(공용 세트도 세트 하나라 그 기록은 공용 세트를 쓰는 **모든 패턴이 공유**한다 — 패턴이 바뀌어도 같은 짝이 연달아 안 나온다), 다 나왔으면 목록을 비우고 다시 돈다(직전에 나온 짝은 새 바퀴의 첫 번째에서도 뺀다 — 바퀴 경계에서 같은 짝이 연달아 나오지 않게). 그래서 세트에 짝이 N개면 **N번 놓칠 때까지 같은 짝이 다시 안 나온다.**
  - 이 기록의 범위는 **곡 하나**다(`ChartPlayer.Play`·`OnCountdownStarted`에서 비운다). 패턴마다 비우면 짧은 패턴이 이어질 때 매번 첫 짝만 나오기 쉽다.
  - 짝이 1개뿐인 세트는 언제나 그 짝이다(경고 없음 — 저작자가 그렇게 둔 것이다).
- **고르는 곳은 하나다** — 플레이어(Plan 2)와 적(Plan 3)이 각자 고르면 서로 다른 짝을 재생한다. 그래서 `PatternHandler`가 대체 재생 신호를 낼 때 **세트를 해석하고 짝 번호를 골라 둘 다 페이로드에 싣고**(Step 0-b `MissSet` · `MissPairIndex`), 두 소비자는 그 세트·번호의 자기 쪽 클립만 꺼낸다 — 소비자는 공용 세트의 존재를 모른다. `PatternHandler`는 클립을 모른다 — 세트의 **개수**만 보고 번호를 고른다(패턴 템플릿에서 세트를 읽는 것은 `Pattern.engageOffsets`를 읽는 것과 같은 수준이다).
- **배속·감기는 합 원소와 같다** — 짝의 클립도 `beats`(Plan 1)를 들고, 같은 `BeatClip.PlaySpeed`로 배속을 정하고 같은 양을 감아 시작한다. 그래서 대체 재생이 밀림 짝이어도 **두 배우가 같은 박에 있다.**

### 박 → 배속

```
자연 길이 L  = ResolvedDuration / Speed           (저작 초, ClipSequence.AuthoredDuration 그대로)
박 길이   b  = 60 / bpm
배속         = max(1, L / (beats × b))            ← 1 미만 금지
최대 박      = floor(L / b ÷ step) × step          ← 배속 ≥ 1을 만족하는 가장 긴 박
```

- 박 수는 **패턴(곡 무관)**에 저장되고 BPM은 **곡**이 정한다. 그래서 "배속 ≥ 1"은 곡마다 다시 성립해야 한다 — 느린 곡에서 `L < beats × b`가 되면 **배속 1로 재생하고 클립이 일찍 끝난다**(늘이지 않는다). 툴이 그런 곡을 미리 경고한다(Plan 1).
- `step`(박의 최소 단위) **0.25박(16분음표)**. 채보 격자는 레벨마다 다르지만(1~10 = 4분 · 11~20 = 8분 · 21~30 = 16분) 박 수는 레벨과 무관한 패턴에 살므로 **가장 촘촘한 격자에 맞춘다** — 0.25 눈금은 1·0.5 눈금을 포함한다. 셋잇단은 쓰지 않는다(결정 기록 A).

---

## Step 0 — 공통 이벤트: 노드 판정에 '어느 패턴의 몇 번째 노드'를 싣는다

- [x] `Pattern/NodeJudgedInfo.cs`(신규 struct, `PatternSpace`) — `Template`, `NodePosition`, `NodeCount`, `PointIndex`, `Result`, `IsRetry`. `MashHitInfo`와 같은 관례(인자 나열 대신 불변 구조체).
- [x] `PatternHandler.OnNodeJudged(NodeJudgedInfo)` — `AddPattern`에서 `OnJudged` 바로 옆 **한 줄**로 발행(`target.Advance()` 전, 위치가 아직 그 노드일 때).
  - **연타는 발행하지 않는다** — 연타는 `OnMashHit`이 같은 일을 이미 한다.
  - 기존 `OnJudged`는 그대로 둔다(구독자 `ScoreDirector` 회귀 0).
- 왜 공통인가: Plan 2(플레이어 합)·Plan 3(적 막기·이펙트)·Plan 4(체력 감소)가 전부 "이 판정이 어느 패턴의 몇 번째인가"를 묻는다. 각자 `JudgeTarget`/`pendingTokens.Peek()`으로 다시 유도하면 어긋난다(§11-1·`MashHitInfo`의 근거와 같다).

### Step 0-b — 합 시작 신호: 입력 또는 대체 재생을 한 이벤트로

- [x] `Pattern/ExchangeMissSet.cs`(신규 — ScriptableObject `ExchangeMissSet` + 직렬화 클래스 `ExchangeMissPair`, 위 '밀림 짝' 절) · `Pattern.exchangeMissSet` 참조 필드 + 게터 · `PatternHandler.defaultExchangeMissSet`(공용 세트) 직렬화 필드 + 공용 세트 에셋 1개(`Assets/04. Datas/BeatClips/DefaultExchangeMissSet.asset`)를 `BattleScene`·`Tutorial`에 배선.
- [x] `Pattern/ExchangeCueInfo.cs`(신규 struct) — `Template`, `NodePosition`, `NodeCount`, `NodeTime`(그 노드의 예정 시각), `ByInput`(입력이면 true, 대체 재생이면 false), `MissSet`(해석된 세트 — 패턴 것 또는 공용, 없으면 null) · `MissPairIndex`(그 세트에서 고른 짝 번호 — 입력이거나 세트가 없으면 −1), `IsRetry`.
- [x] `PatternHandler.OnExchangeCue(ExchangeCueInfo)` — 노드 0 … n−2마다 **정확히 한 번** 발행한다.
  - **입력**: `OnNodeJudged`를 쏘는 같은 자리에서, 결과가 Good/Perfect이면 함께 발행.
  - **대체 재생**: `Update`에서 판정 대상의 **합 커서**(`ActivePattern.NextCueNode` — 다음에 신호를 낼 노드)를 보고, `Time.time ≥ NodeTimes[k] + goodWindow`이면 `ByInput = false`로 발행하고 커서를 넘긴다. 이때 `Template.ExchangeMissSet ?? defaultExchangeMissSet`으로 세트를 해석하고, 짝이 하나라도 있으면 **밀림 짝 번호를 고른다**(위 '밀림 짝' 절 — 세트별 '이번 바퀴에 나온 번호' 기록은 `PatternHandler`가 `Dictionary<ExchangeMissSet, List<int>>`로 들고, 곡 시작에 비운다). `ExpireOverduePatterns`보다 **먼저** 돈다(정체된 패턴도 만료 전에 남은 합을 다 낸다 — 마지막 합 노드의 창 끝 ≤ `Deadline`이므로 항상 성립).
  - 입력으로 노드 i를 내면 커서는 i + 1로 간다(그보다 앞 노드는 이미 냈다 — 입력은 순서대로만 진행한다).
  - **연타는 발행하지 않는다**(Step 0과 같은 이유).
  - 짝 고르기는 순수 함수로 뺀다 — `Pattern/Core/MissPairPicker.Pick(count, used, last, random01)`(asmdef·테스트). 테스트: 한 바퀴 안에 중복 없음 · 바퀴 경계에서 직전 짝이 연달아 안 나옴 · `count == 1`이면 언제나 0 · `count == 0`이면 −1.
- **소비자가 시각을 스스로 맞춘다**: 감을 양 = `max(Time.time − NodeTime, 0)` — 늦은 입력은 늦은 만큼(최대 `goodWindow`), 일찍 친 입력은 0, 대체 재생은 `goodWindow` + 프레임 오차. 감은 양은 **배속을 적용한 클립 초**로 환산해 시작 위치(`normalizedTime`)에 더한다.
- **왜 판정 이벤트와 나누는가**: 체력(Plan 4)은 "맞혔는가"(`OnNodeJudged`)를, 애니메이션 재생(Plan 2·3)은 "지금 합이 나가는가"(`OnExchangeCue`)를 묻는다. 한 이벤트에 섞으면 대체 재생이 체력을 깎거나, 재생 쪽마다 대체 재생 타이머를 하나씩 들게 된다(시계가 셋이 되어 어긋난다). **타이머는 노드 시각을 이미 아는 `PatternHandler` 하나에 둔다.**

## 하지 않는 것 (넷 전부)

- **결정타 정렬(§6)·절단·히트스톱 메인 경로를 바꾸지 않는다.**
- 기습·회피(§11-8) — 개편 예정이라 제외.
- 노드마다 히트스톱 — `minHitStopGap`이 버리게 두는 것이 맞다(연타와 같은 판단).
