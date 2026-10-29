# Research — 합 구간의 결투 거리 커브 구동 (ExchangeCurveDrive)

> 질문: 합(§6-1)마다 결투 거리를 `Pattern.duelDistanceCurve`로 조정할 수 있는가?
> 답(현재): **없다.** 커브는 결정타 클립이 재생을 시작한 뒤에만 구동되고, 그 전 구간(합 전체)은 도착 자리에 홀드된다.
> 선택된 방향: **같은 커브를 결정타 이전 구간까지 구동한다**(합 칸마다 거리 필드를 두는 안은 기각 — 진실의 원천이 둘이 된다).

---

## 1. 지금 위치를 누가 정하는가

플레이어 위치의 주인 순서는 `구르기 > 커브 구동 > 수렴 이동`이다(CLAUDE.md §11-9). 전부 `PlayerCombatMover`(`Character/PlayerCombatMover.cs`) 안에 있다.

| 구간 | 주인 | 코드 |
|---|---|---|
| 교전 배정 ~ 도착 | 수렴 이동(`ScheduleMove` → `Update`의 Lerp) | `ApplyPlan` :125 |
| 도착 ~ 결정타 시작 | **아무도 안 움직인다(홀드)** | `TickCurveDrive` :210이 return |
| 결정타 시작 ~ 커브 끝 | 커브 구동 | `TickCurveDrive` :210 |

### 1-1. 커브 시계 = `CharacterActionPlayer.DuelCurveTime`

```csharp
// CharacterActionPlayer.cs:317
public float DuelCurveTime
{
    get
    {
        if (impactAuthored <= 0f) return float.NaN;
        return HeadAuthoredNow() - impactAuthored;
    }
}
```

- `impactAuthored`는 결정타가 **재생을 시작하는 순간**(`TryStartPendingSuccess` :1068)에만 세워진다.
- 합 원소는 `PlaySlot`이 `impactAuthored = 0`으로 리셋한 상태로 재생된다(:1509) → `NaN`.
- `TickCurveDrive`는 두 관문을 통과해야 구동한다:
  1. `PlayingImpactAlignTime == curveImpactTime` — 지금 재생 중인 결정타가 이 커브의 주인인가(:215). 결정타 시작 전에는 `NaN`이라 false.
  2. `DuelCurveTime`이 `NaN`이 아님(:221).

→ **합 구간은 두 관문 모두에서 막힌다.** 노드 0·1 자리에 키를 찍어도 런타임은 무시한다.

### 1-2. 왜 재생 헤드를 시계로 쓰는가 (깨면 안 되는 이유)

`DuelCurveTime` 주석(:302)이 근거 셋을 든다 — ① 히트스톱은 `AttackSpeed = 0`으로만 걸려 `Time.time`이 계속 흐른다 ② `AttackSpeed` 압축 ③ 다중 히트스톱 예산(F만큼 일찍 시작). **결정타 재생 중에는 이 시계를 그대로 유지해야 한다.**

결정타 **이전** 구간에서는 세 근거가 어떤가:

| 근거 | 결정타 이전 구간에서 |
|---|---|
| ① 히트스톱 | 합은 히트스톱을 안 건다(§6-1 "추가 칼질은 합에서 안 쓴다", `HitStopDirector`는 결정타 임팩트·추가 칼질·연타 타격만 예약). 앞 패턴의 메인 히트스톱은 그 패턴 임팩트 직후인데, 다음 계획은 `ShouldDeferHandover`(:101)가 앞 액션의 `ActionSettleTime`까지 미루고 **도착 뒤에만** 커브가 돈다 → 겹치지 않는다. |
| ② 배속 압축 | 결정타는 아직 재생 전이라 압축이 없다. |
| ③ 정지 예산 F | `pendingScheduleStart`에 이미 반영돼 있다(아래 1-3). |

→ 결정타 이전 구간에는 재생 헤드가 없지만 **월드 시계를 써도 세 문제가 생기지 않는다.**

### 1-3. 결정타 예약 값 — 이어 붙일 기준점

```csharp
// CharacterActionPlayer.cs:1015
pendingAuthored = ClipSequence.AuthoredImpactSpan(alignment);   // 결정타 시작 → 임팩트(저작 초)
pendingScheduleStart = Mathf.Max(impactAlignTime - pendingFreeze - pendingAuthored, info.FirstNodeTime);
hasPending = true;
```

결정타가 시작하는 순간 재생 헤드 기준 커브 시각은 `0 − impactAuthored = −pendingAuthored`다.
그러므로 결정타 이전 시계를 **`(Time.time − pendingScheduleStart) − pendingAuthored`** 로 정의하면:

- `Time.time == pendingScheduleStart`에서 정확히 `−pendingAuthored` → **결정타 시계와 연속**(이음매 0).
- 압축·F가 없으면 `Time.time − impact`와 같다 → 노드 i에서 `nodeTime_i − impact` = **툴의 `NodeRelTime(i)`와 같은 값**.
- F > 0이면 F만큼, 첫 노드 클램프(`Max(…, FirstNodeTime)`)가 걸리면 그 차이만큼 툴 축과 어긋난다 — 툴은 둘 다 모델링하지 않는다(기존 한계와 같은 부류).

`TryStartPendingSuccess`(:1035)가 한 프레임 늦게 시작하면 남은 시간으로 배속을 다시 구해(`ResolveRatio`) 헤드가 `−pendingAuthored`에서 출발하므로, 이음매는 한 프레임 분량 이내다.

### 1-4. 도착 마감은 이미 커브 첫 키를 따른다

```csharp
// EnemyDirector.cs:1504 BuildDuelPlan
float baseRelTime = template.HasDuelDistanceCurve ? template.DuelCurveStartTime : arriveTime - impactTime;
float distance = DuelDistanceOf(template, baseRelTime);
if (template.HasDuelDistanceCurve)
    playerArriveTime = Mathf.Min(playerArriveTime, impactTime + baseRelTime);
```

- 도착 자리 = 커브 **첫 키 값**, 도착 마감 ≤ 첫 키 시각. 합이 있는 패턴은 마감이 첫 노드로 더 당겨진다(§6, `Pattern.HasExchange`).
- 따라서 결정타 이전 구간을 구동해도 **도착 → 구동 시작 이음매가 이미 연속**이다(첫 키 이전은 `AnimationCurve` Clamp로 첫 키 값 홀드).

## 2. 지금 생기는 증상

### 2-1. 합 구간 키가 무시된다 (요청 사항)

노드 시각에 키를 찍어도 결정타 시작까지 홀드.

### 2-2. 첫 키가 결정타 시작보다 앞이면 결정타 시작 순간 순간이동한다 (잠복 버그)

도착은 첫 키 값 자리로 끝나는데 구동은 `−pendingAuthored`부터 시작하므로, 그 사이에 커브가 변하면 결정타 첫 프레임에 그 차이만큼 튄다.

템플릿 실측(첫 키 vs 결정타 임팩트 스팬 `(impact − start) / speed`):

| 패턴 | 첫 키 | 결정타 스팬 | 판정 |
|---|---|---|---|
| Pattern(1, 4, 7) | −0.460 | 0.460 | 같음 |
| Pattern(3, 4, 5) | −0.201 | 0.201 | 같음 |
| Pattern(4, 3, 1, 5, 7) | −0.544 | 0.544 | 같음 |
| **Pattern(6, 1, 8)** | **−1.000** | **0.667** | **첫 키가 0.333초 앞 → 지금 튄다** |
| Pattern(6, 7, 3, 4) | −0.654 | 0.654 | 같음 |
| Pattern(7, 4) | −0.430 | 0.430 | 같음 |
| Pattern(8, 5, 2, 1) | −0.420 | 0.465 | 첫 키가 뒤(영향 없음) |
| PatternBlock(1, 4) | −0.231 | 0.230 | 같음 |
| PatternBlock(3, 4, 5) | −0.280 | (playerParry) | — |

→ 이 변경으로 **동작이 바뀌는 기존 템플릿은 Pattern(6, 1, 8) 하나**이고, 그것은 순간이동이 연속 이동으로 바뀌는 쪽이다.

### 2-3. 툴과 게임이 다르다

`PatternActionEditorWindow.PlaceActors`는 모든 `t`에서 `GapAt(t)`로 플레이어를 놓는다. 툴은 합 구간에서도 거리가 변하는데 게임은 홀드한다 — 이번 변경이 게임을 툴 쪽으로 맞춘다. **툴 코드는 고칠 필요가 없다.**

## 3. 결정타 이전 구동에서 빠져야 하는 경우

| 경우 | 이유 | 처리 |
|---|---|---|
| **연타**(`Pattern.IsMash`) | 연타도 마무리 일격 예약(`hasPending`)이 있어 그대로 두면 연타 창 내내 커브가 돈다. §2-1이 "연타 중 플레이어가 미끄러지면 안 된다"를 `NaN`에 기대 자동으로 지키고 있었다. | 명시적으로 제외 |
| 결정타 슬롯이 빔 | `hasPending == false`. 정렬 대상이 없어 시계도 없다. | 홀드(지금과 같음) |
| 방어 패턴 첫 미스 취소(:1342) | `hasPending = false`. 피격이 임팩트에 예약된다. | 홀드 — 그 뒤 결정타도 없으므로 지금과 같음 |
| 취소된 패턴(§16) | 예약이 끊긴다. | 홀드 |
| 구르기(기습 회피) | 구르기가 주인(§11-9). 끝나면 `ResumeCurveAfterRoll`(:353)이 축을 다시 잡고 **커브 첫 키 자리**로 `curveImpactTime + startRel`까지 이동한다. | ⚠ 아래 3-1 |

### 3-1. 구르기 뒤 복귀의 이음매

`RaiseIdleWindow`(:960)의 공백 끝이 `pendingScheduleStart`라 **기습 회피는 합 구간 안에서 일어날 수 있다.** 지금 복귀 코드는 "커브가 아직 안 열렸다"를 전제로 첫 키 자리로 보낸다. 결정타 이전 구간이 구동되면 그 전제가 깨진다 — 구른 시각이 이미 첫 키를 지났으면 마감이 음수(→ 0.01초 스냅)라 **첫 키 자리로 튀었다가 다음 프레임 현재 커브 값으로 또 튄다**.

→ 복귀 목표는 "첫 키"가 아니라 **"이동이 끝나는 시각의 커브 값"** 이어야 한다. 결정타 이전 시계가 월드 시계이므로 그 시각을 미리 알 수 있다.

## 4. 감수하는 한계

1. **늦은 입력의 따라잡기와 어긋난다.** 늦게 친 노드의 합 클립은 Impact까지 배속을 올려 따라잡지만(`ExchangePlayback`) 거리는 예정 시각대로 흐른다. 칼이 닿는 순간(Impact)에는 둘이 다시 맞는다(따라잡기의 정의가 그것이다). 그 사이 프레임만 어긋난다.
2. **방어 패턴은 저작자 책임이다**(§11-9와 같은 근거) — 적 칼은 예약 시점 자리를 겨냥한다.
3. 정지 예산 F·첫 노드 클램프에서 툴 축과 F/클램프 만큼 어긋난다(1-3).

## 5. 바뀌는 문서

- CLAUDE.md §6-1 "합은 정렬 대상이 아니다 — … `DuelCurveTime`이 `NaN`이고 거리 커브는 홀드다(제자리 공방)."
- CLAUDE.md §11-9 "구동 구간 = 플레이어 클립 재생 구간(도착 이후)", "시각의 출처는 `DuelCurveTime` 하나다".
- §2-1의 "`DuelCurveTime`이 `NaN`이라 결투 거리 커브가 연타 구간에 구동되지 않는다 — 자동으로 맞는 지점" → 이제는 명시적 제외가 지킨다.
