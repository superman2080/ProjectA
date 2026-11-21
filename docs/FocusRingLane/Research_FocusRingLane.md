# Research: 포커스 링 가시성 개선 — 화면 하단 고정 레인

> 요청: 포커스 링을 적 몸 둘레 9방향에서 **화면 중하단 고정 UI**로 옮긴다. 지금 베어야 하는 **숫자를 가운데**에 두고, **양옆에서 타이밍 표시가 숫자를 향해 다가와** 겹치는 순간 누르면 **그 숫자가 그 키 방향으로 베어진다**. 참고: Metal: Hellsinger 전투 UI.

**레인** — 이 문서에서 새로 쓰는 말. 화면 중하단에 고정된 가로 띠 하나(가운데 숫자 + 양옆에서 다가오는 표시). Metal: Hellsinger의 "beat-lane"에서 땄다. 코드에서는 `PatternHandler.focusRingParent` 아래 새 앵커 하나에 해당한다(Plan Step 2).

---

## 1. 참고 — Metal: Hellsinger

- 조준점이 **유일한 박자 단서**다. 개발사: "the crosshairs are the main indicator, clearly showing when each beat will land." ([Xbox Wire](https://news.xbox.com/en-us/2022/06/29/bow-down-before-the-beat-music-and-gameplay-become-one-in-metal-hellsinger))
- 조준점 **양옆의 beat-lane**에서 화살표가 조준점 쪽으로 움직이고, 특정 입력(재장전)은 **노란 화살표**로 강조된다. 플레이어는 소리보다 화살표의 움직임을 보고 맞춘다. ([Prima Games](https://primagames.com/?p=69092), [GameSkinny](https://www.gameskinny.com/e9og2/metal-hellsinger-how-to-stay-on-beat))
- 표시 위치는 옵션으로 옮길 수 있다(접근성). 정박/엇박 피드백을 맞추는 데 반복이 많이 들었다고 개발사가 밝혔다.

이 게임과의 차이:
| | Hellsinger | 이 게임 |
|---|---|---|
| 박자 표시 | 모든 박에 나온다(입력 선택은 자유) | **노드가 있는 박에만** 나온다 |
| 무엇을 누르나 | 아무 공격 | **정해진 숫자 키 1~9** — 숫자가 정보의 핵심 |
| 위치 | 화면 정중앙(조준점) | 정중앙은 적·캐릭터 → **중하단** |

→ 그대로 가져올 것: "양옆에서 가운데로 다가오는 등속 표시". 더할 것: 가운데의 **숫자**(무엇을 누르나)와 **베어짐**(맞았다).

---

## 2. 현재 구현

### 2-1. `FocusRingView` (`UI/FocusRingView.cs`, IPoolable, `PoolKey.FocusRing`)
- `Initialize(displayIndex, color, type, targetLocalPos, startScale, duration)` — 시각만 채우고 `OnSpawn`에서 `ShrinkRoutine` 시작.
- `ShrinkRoutine`: `sizeDelta`를 `endSize × startScale → endSize`로 **선형** 보간, 끝나면 `OnArrived`. (§4: 이징 금지 — 남은 시간이 정직하게 읽혀야 한다)
- `targetRing`(자식) = 고정 고리, 크기 `endSize`. 링이 여기에 포개지는 순간이 입력 타이밍.
- `indexLabel`: 키 번호(설정 `GameProgress.ShowRingKeyLabel`, `OnSettingsChanged`로 즉시 반영) / 연타는 `SetLabel(남은 타수)`.
- `SetAnchoredPosition` — `PatternHandler.LateUpdate`가 매 프레임 적을 따라 민다.
- `OnDespawn`이 코루틴·`OnArrived`·라벨을 되돌린다(풀 규율).

### 2-2. `PatternHandler` 링 부분 (`UI/PatternHandler.cs`)
| 항목 | 위치 | 내용 |
|---|---|---|
| 직렬화 | 40~50행 | `focusRingParent`, `focusRingColorPalette`, `focusRingStartScale`(2), `ringKeyOffset`(180), `ringScreenMargin`(120), `worldCamera` |
| 스케줄 | `ScheduleNodeRings` · `ScheduleMashRing` | 노드마다 `ScheduledSpawn{owner, position, spawnTime, shrinkDuration}`. 수축 시간 = 노출 시간(기본 `DefaultExposureDuration` 0.5, 채보의 `exposureDurations`/`spawnTimes`). 연타는 `MashInputDeadline`까지 |
| 스폰 | `ProcessFocusRingSpawns` → `SpawnFocusRing` | 풀에서 대여, `RingLocalPosition`으로 자리, 팔레트 색 순환, `OnFocusRingSpawned` |
| 추적 | `LateUpdate` | 활성 링마다 `RingLocalPosition` 재계산 → `SetAnchoredPosition`. 탐색 개시 링(`promptRing`)도 여기서 |
| 위치 계산 | `AnchorLocal` · `AnchorLocalOf` · `RingLocalPosition` · `KeyDirection` | `RingAnchorProvider(큐 순번)` 월드 → 화면 투영 → 여백 클램프 → 로컬 + `KeyDirection(key) × ringKeyOffset`. 카메라 뒤면 null(직전 위치 유지) |
| 회수 | `ReleaseRingOf(owner, position)` · `ReleaseRingsOf(owner)` · `HandleFocusRingArrived` | 판정된 링 즉시, 수축 끝난 링은 `OnFocusRingMissedArrival` 후 회수 |
| 이펙트 자리 | `RingWorldPosition` · `KeyWorldPosition` | `OnFocusRingResolved`/`OnNodeConnected`에 실리는 위치 |

`KeyDirection(key) = (key % 3 − 1, key / 3 − 1)` — 키 1(인덱스 0) = (−1,−1) 좌하, 9 = (+1,+1) 우상, 5 = (0,0). §1-1의 "키패드 자리 = 칼이 **끝나는** 방향"과 같은 축이다.

### 2-3. 적 쪽 배선 (링 자리 전용)
- `EnemyDirector`가 `handler.RingAnchorProvider = RingAnchorAt`(986행)을 등록.
- `Reservation.ringTarget`(452행) — 큐 시점 예측(`PredictRingTarget`, 1981행) → 배정 때 교체(`NearestEngaged`, 2100행). `RingAnchorAt`(1618행)만 읽는다.
- **이 넷(`RingAnchorProvider`·`RingAnchorAt`·`ringTarget`·`PredictRingTarget`)은 링 위치 말고 쓰는 곳이 없다** — 레인이 되면 전부 죽은 코드.

### 2-4. 탐색 개시 링 (`ShowPromptRing` / `HidePromptRing`, §18)
- `ExploreCombatDirector.LateUpdate`가 후보 적의 `BodyAnchor` + 첫 공격 패턴의 첫 키로 부른다. **판정 링이 아니라 "이 적에게 이 키로 걸 수 있다"는 표시** — 어느 적인지가 정보라 적 몸에 붙어야 의미가 있다.
- 같은 프리팹·같은 투영(`AnchorLocalOf` + `KeyDirection × ringKeyOffset`)을 쓴다. 활성 링 목록엔 안 들어간다.

### 2-5. 링 이벤트 구독자
| 이벤트 | 구독자 | 위치를 쓰나 |
|---|---|---|
| `OnFocusRingResolved` | `EffectManager`(Perfect/Good/Miss 판정 이펙트) | **씀** — 링 자리에 판정 이펙트 |
| `OnNodeConnected` | `EffectManager`(`NodeConnected` 이펙트) · `WaitInputStep` · `TutorialDirector` | `EffectManager`만 씀(키 방향 자리) |
| `OnFocusRingSpawned` | 없음 | — |
| `OnFocusRingMissedArrival` | 없음(`ScoreDirector`는 일부러 안 듣는다, §12) | — |

→ 위치 계산만 레인으로 바꾸면 `EffectManager`의 이펙트는 저절로 레인으로 따라온다. `OnNodeConnected`의 위치가 "키 방향 자리"에서 무엇이 될지는 정해야 한다(Plan D).

### 2-6. 노드가 바뀌는 시점 (가운데 숫자를 바꿔야 하는 순간)
| 시점 | 코드 | 이벤트 |
|---|---|---|
| 정타·변칙타 | `JudgeInput` → `target.Advance()` | `OnKeySlash` · `OnNodeJudged` · `OnFocusRingResolved` |
| 창이 닫힌 노드 넘김 | `SkipMissedNodes`(415행) | **없음** |
| 마지막 노드 만료 | `ExpireOverduePatterns`(390행) | `OnPatternComplete`(실패) |
| 승계 | `CompletePattern` → 다음 선두 | `OnJudgeTargetBegan` |
| 연타 타격 | `HandleMashHit` | `OnMashHit` |

⚠ **놓친 노드 넘김엔 이벤트가 없다.** 외부 구독자가 가운데 숫자를 구동하면 "놓쳤다" 연출을 낼 수 없고, `Pattern(1,1)`처럼 같은 키가 이어지면 바뀐 것조차 모른다.

### 2-7. 링과 판정 창의 시간 관계
- 링 수축 끝 = `ExpectedTime`(정각). 그 뒤로 `goodWindow`(0.10, 튜토리얼 0.25)만큼 **창이 더 열려 있다**. 지금은 정각에 링이 회수돼 늦은 Good 입력 때 화면에 링이 없다(이펙트만 그 자리에 뜬다).
- 레인에서 가운데 숫자를 "현재 노드"로 두면 숫자는 창이 닫힐 때까지 남아 이 공백이 사라진다.

### 2-8. 겹침
- 같은 키 반복(`Pattern(1,5,1)`)·패턴 사이(앞 패턴 마지막 노드 ↔ 다음 패턴 첫 노드, 노출 0.5 > 최소 간격 0.4)로 **링 둘이 동시에 산다**(docs/FocusRing 실측: 겹침 0.100초). 지금은 같은 자리에 크기 다른 링 둘.
- 레인에선 모든 노드가 같은 가운데로 모이므로 **동시에 사는 표시가 늘 여럿**이다(노드 간격 0.2초, 노출 0.5초면 2~3쌍). 어느 표시가 지금 숫자의 것인지 구분이 필요하다.

### 2-9. 연타 (§2-1)
- 링 하나(몸 중앙), 라벨 = 남은 타수(`UpdateMashRingLabel`), 수축은 `MashInputDeadline`까지. 판정 없음(창 안 전부 Perfect).

### 2-10. 설정 · 씬
- `GameProgress.ShowRingKeyLabel`(기본 켬) + `PauseDirector.ringKeyLabelToggle`. 레인에선 가운데 숫자가 정보의 핵심이라 끄면 게임이 안 된다 → 의미를 바꾸거나 없애야 한다.
- `PatternHandler`가 있는 씬: `BattleScene` · `CombatRig` · `Tutorial`. 세 씬 모두 레인 앵커 배선이 필요하다. 프리팹: `03. Prefabs/FocusRing.prefab`(guid `f015a22b…`).
- 튜토리얼 강조(`TutorialHighlightView`/`HighlightStep`)는 슬롯 이름으로 고른 `RectTransform`을 가리킨다 — 링 자리를 직접 가리키는 저작물이 있으면 바뀐 자리에 맞춰 다시 봐야 한다.

---

## 3. 제약

- **표시는 등속**(§4) — 다가오는 표시도 선형 이동. 이징 금지.
- **`Time.timeScale` 금지**(공통 규칙) — 베어짐 연출은 `Time.deltaTime`·`Time.time`으로 돈다. 튜토리얼 첫 노드 슬로우(`TutorialDirector`)는 이미 `timeScale`을 쓰므로 레인도 같이 느려져야 맞다(`unscaled` 쓰지 않는다).
- **판정 피드백은 입력 순간**(§1-1: 칼은 Start부터 재생돼 늦게 닿지만 판정·판정 이펙트는 입력 순간). 숫자 베어짐도 입력 순간이 맞다.
- **풀 규율** — 베어짐 조각을 재사용하면 반납 때 회전·알파·위치를 되돌린다.
- **새 연출은 판정을 방해하면 안 된다**(§13). 베어진 조각이 다음 숫자·다가오는 표시를 가리면 안 된다.
- 서사(§13): 링 = 상대가 움직이는 박자(拍子), 정타 = 정해진 박에 정해진 칼, 변칙타 = 박은 맞았지만 칼이 흐트러져 막힌다, 헛손질 = 박을 못 읽었다. 베어짐 연출이 이 셋을 구분해 보여 주면 서사와 맞는다.
