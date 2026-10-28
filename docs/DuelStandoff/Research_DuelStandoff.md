# Research — DuelStandoff (패턴 입력 중 '마주 서서 아무것도 안 하는' 구간)

선행 조사: `docs/CombatIdle/Research_CombatIdle.md`(공백을 메우는 법, 2025) · `docs/ReferenceGames/Research_ReferenceGames.md`.
이 문서는 그 뒤로 바뀐 코드(견제·가드·`playerShare = 1`·다음 상대 후보)를 기준으로 **공백을 다시 진단**하고, 참고작에서 **"공백을 시간으로 미루지 않고 내용으로 채우는"** 해법을 모은다.

**범위 밖**: 기습·회피(`DodgeDirector`, §11-8)는 전면 개편 예정이라 해법 후보에서 뺐다. 비표적 적의 '공격 압박'이 필요하다는 결론이 나와도 그건 기습 개편 쪽 숙제로 넘긴다.

---

## 1. 지금 그 구간에 무슨 일이 일어나는가 (코드 사실)

### 1-1. 타임라인 (한 패턴, `Attacker.Player` 기준)

```
BindReservation ─── 첫 노드 ─── … 노드 입력 … ─── 클립 시작 ── 임팩트(Deadline+ImpactOffset)
     │  (판정 대상이 됨)                        (임팩트−와인드업)
     │
 플레이어: 다음 적에게 이동(PlayerArriveTime = 클립 시작) ──────────┤ 베기 클립 1회
 적     : 제자리. 가드 자세 → 견제 클립(트림 ≤0.8초, 끝이 임팩트에 붙음) ──┤ 리액션/사망
```

- **플레이어는 클립 시작 시각에 도착한다**(`DuelPlan.PlayerArriveTime` — `PlayerCombatMover` 헤더). 그래서 일반 경로에선 서 있지 않고 **달려오는 중**이다. 서 있는 것은
  - **사슬**(§11-5) — 같은 적이 이어져 이동이 0. 입력 구간 내내 둘 다 선다.
  - **노드 입력 구간의 뒤쪽** — 클립은 첫 노드가 아니라 `임팩트 − 와인드업`(템플릿 p50 0.26초)에 시작하고, 그 앞은 `RaiseIdleWindow`가 재 둔 대로 **p50 0.54초 · 0.8초 이상이 45%**가 빈다(`CharacterActionPlayer.cs:953` 주석의 실측).
- **적은 처음부터 끝까지 제자리**다(`playerShare = 1`). 견제 클립은 **임팩트에 끝이 붙도록** 정렬되므로, 창(p50 1.30초)이 클립(≤0.8초)보다 길면 **앞쪽은 가드 자세로 서 있다**(`EnemyView.BeginGuard`).
- 견제 배선 현황(템플릿 20개): 견제 15 · 상호 공격 2(`(0,4,8)`·`(3,4,5)`) · 막기 패턴 2 · **무연출 2**(`(4,1)`·`(4,3,1,5,7)`).

### 1-2. 진짜 문제 — 입력과 3D 화면 사이에 대응이 없다

노드를 하나 칠 때마다 반응하는 구독자를 전부 찾으면 이것뿐이다:

| 이벤트 | 구독자 |
|---|---|
| `OnFocusRingResolved` · `OnNodeConnected` | `EffectManager`(Canvas 이펙트·판정음) |
| `OnJudged` | `ScoreDirector`(채점) |
| `OnJudgeTargetFirstMiss` | `CharacterActionPlayer` · `EnemyDirector`(성패 분기만) |

**3D 배우는 노드 입력에 아무도 반응하지 않는다.** 3~5번 입력하는 동안 칼을 든 두 사람은 아무 사건도 겪지 않고, 마지막에 **한 번** 결과가 터진다. 플레이어 입장에선 *"나는 지금 싸우고 있는데 화면 속 둘은 기다리고 있다"*로 읽힌다 — 이것이 "아무것도 안 한다"의 실체라고 본다.

⚠ **유일한 예외가 연타다**(§2-1). 연타는 타격마다 플레이어 클립 · 적 `PlayMashReaction` · `MashHit` 이펙트가 난다 — 즉 **"입력 하나 = 화면의 한 합"을 이미 한 번 구현해 본 경로**가 코드에 있다.

그래서 "대치 시작을 클립 직전까지 미룬다"는 공백을 줄일 뿐 **입력 구간의 무반응**은 그대로 남는다(사용자가 지적한 일차원적 해법의 한계와 같은 지점).

---

## 2. 참고작은 이 구간을 어떻게 채우는가

### 2-1. Hi-Fi RUSH — 입력마다 한 합, 그리고 세계 전체가 박을 친다
- 플레이어의 모든 입력이 화면의 타격 하나로 대응하고, 적의 공격도 박 위에 온다. *"플레이어의 행동이 박에 맞듯 적도 그렇다."* ([Gaming Nexus](https://gamingnexus.com/Article/10785/Hi-Fi-RUSH))
- 적은 공격을 **콜 앤 리스폰스**로 예고한다 — 리듬을 먼저 보여 주고 플레이어가 같은 리듬으로 받는다. ([Superjump](https://www.superjumpmagazine.com/hi-fi-rush-deserves-your-attention/) · [TechRaptor](https://techraptor.net/gaming/reviews/hi-fi-rush-review))
- 나무·건물·조명·발판·주인공의 손가락 튕기기까지 **세계 전체가 박에 맞춰 움직인다** — 정지 프레임이 존재하지 않는다. ([The Outerhaven](https://www.theouterhaven.net/2023/02/hi-fi-rush-review-rhythm-action-bliss/))
- 리듬은 *채찍이 아니라 당근*이다 — 못 맞춰도 진행되고 맞추면 보상. ([GamesRadar — Johanas 인터뷰](https://gamesradar.com/how-hi-fi-rush-came-together-to-deliver-kinectic-action-comedy-inspired-by-edgar-wright-and-shaun-of-the-dead) · [GDC Vault](https://gdcvault.com/play/1034256/Developing-Hi-Fi-RUSH-Backwards))
- **이 게임에 주는 것**: ① 입력 하나 = 화면의 한 합 ② 적이 먼저 리듬을 '묻는' 예고 ③ 박 위의 세계.

### 2-2. Dead as Disco — "무술 + 뮤직비디오", Arkham식 군중 전투를 박에 얹음
- 개발사 표현이 *"martial arts meets music video"*. Arkham 전투(다수 적·카운터)를 박에 동기화했다. ([PC Gamer](https://www.pcgamer.com/games/action/dead-as-disco-is-shaping-up-to-be-a-hi-fi-rush-successor-worthy-of-the-mantle-and-it-lets-you-dance-dance-bludgeon-to-your-own-custom-tunes) · [Insider Gaming](https://insider-gaming.com/dead-as-disco-preview-please-dont-stop-the-music/))
- 모든 공격이 음악에 맞춰 와서 **텔레그래프가 곧 박**이다. ([Kotaku](https://kotaku.com/dead-as-disco-early-access-review-mods-custom-songs-2000697421))
- ⚠ 반면교사: 프리뷰들이 공통으로 **"적이 교전에 느리게 들어온다"**, **보스전이 늘어진다**를 지적했다 — 공백이 있으면 장르 대표작도 바로 그 지점에서 비판받는다. ([Insider Gaming](https://insider-gaming.com/dead-as-disco-preview-please-dont-stop-the-music/) · [aiptcomics](https://aiptcomics.com/2026/04/20/dead-as-disco-preview/))
- **이 게임에 주는 것**: 장면을 **뮤직비디오의 컷**처럼 짠다는 관점(카메라·군중이 곡의 일부).

### 2-3. 미츠루기 카무이 히카에 — 쉬지 못하는 원형 무대, 납도로 끝맺기
- 원형 무대에서 360° 이동, 적이 **사방에서 끊임없이 압박**해 *"베고 구르며 계속 움직이지 않으면 금방 압도된다."* ([Steam](https://store.steampowered.com/app/263620/) · [Push Square](https://pushsquare.com/reviews/ps4/mitsurugi_kamui_hikae))
- 맨손 타격으로 게이지를 채워 **검술 난무**로 터뜨린다 — 작은 합이 쌓여 큰 한 방이 되는 구조. ([GameLuster](https://gameluster.com/mitsurugi-kamui-hikae-review/))
- 적을 피 흘리게 만든 뒤 **칼을 거두는 자세(납도)**로 마무리한다. 출혈이 없는데 자세를 잡으면 *"그 틈에 적이 벤다."* ([Steam](https://store.steampowered.com/app/263620/))
- **이 게임에 주는 것**: ① 작은 합 → 결정타의 누적 구조 ② 마무리 자세(납도·잔심)가 **결정타 뒤의 여백**을 '스타일'로 채운다. (사방 압박은 기습 개편 범위라 여기선 다루지 않는다.)

### 2-4. Sekiro — 칼이 몇 번 부딪친 끝에 한 번 벤다
- 튕겨내기 한 번마다 **쇳소리 + 불꽃 + 체간 게이지**가 오가고, 그 연쇄가 **인살(忍殺) 한 번**으로 끝난다. 플레이어들이 *"리듬 게임으로 받아들이면 쉬워진다"*고 말할 만큼 합의 박자감이 뚜렷하다. ([eip.gg](https://eip.gg/news/accepting-sekiro-is-a-rythm-game-makes-it-easier-to-succeed/) · [Superjump](https://www.superjumpmagazine.com/the-art-and-science-of-sekiros-combat/))
- 만족감의 상당 부분이 **튕겨내기의 그림과 소리**에서 온다는 비평. ([Backloggd](https://backloggd.com/u/HotPocketHPE/review/703771))
- 적 모션이 정확해야 플레이어가 읽고 배운다(개발자 인터뷰). ([GamingBolt](https://gamingbolt.com/sekiro-shadows-die-twice-dev-talks-about-how-combat-differs-from-dark-souls-and-the-challenges-of-developing-it))
- **이 게임에 주는 것**: 패턴 = **칼이 부딪치는 합의 연쇄**, 임팩트 = **인살**. 노드 하나가 쇳소리 하나다.

### 2-5. 고스트 오브 쓰시마 — 대치 자체가 게임이다
- '대치(Standoff)'는 버튼을 누른 채 **적이 진짜로 들어올 때 놓는** 긴장 싸움이다. 적은 **페인트(가짜 동작)**로 성급한 칼을 유도하고, 진짜 공격일 때만 **발을 내딛는다.** 후반으로 갈수록 적이 *움찔거리며* 신경을 시험한다. ([Push Square](https://www.pushsquare.com/news/2020/07/random_this_guy_takes_his_ghost_of_tsushima_standoffs_seriously) · [Twinfinite](https://twinfinite.net/guides/ghost-of-tsushima-challenge-enemies-to-standoffs-how-win/) · [Gfinity](https://www.gfinityesports.com/gaming-news/ghost-of-tsushima-standoff-guide-duel-one-on-one-ps4/))
- **이 게임에 주는 것**: 서 있는 시간을 *지우는* 게 아니라 **간합(거리) 싸움으로 연기**하게 한다. 같은 '서 있음'이 마네킹이냐 긴장이냐는 **적이 계속 무언가를 시도하느냐**로 갈린다.

### 2-6. 근접 전투 AI 일반 — 대기 = 참여
- 공격 차례가 아닌 적은 **선회 · 좌우 페이싱 · 도발 · 응원**을 해야 *"여전히 싸움에 참여하는 것처럼"* 보인다. ([Game Developer](https://www.gamedeveloper.com/design/enemy-design-and-enemy-ai-for-melee-combat-systems) · [Game AI Pro — Beyond the Kung-Fu Circle](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf))
- 죽은 시간(dead time)은 *계획할 것도 걸린 것도 없는 시간*이고, 설계자의 일은 그것을 준비 시간이나 의도된 쉼으로 바꾸는 것이다. ([Game Developer — Down Time vs. Dead Time](https://www.gamedeveloper.com/design/down-time-vs-dead-time-in-sequential-games))
- ⚠ 이 게임에서 노드 입력 구간은 **플레이어에게는 가장 바쁜 시간**이다. 그래서 여기가 '죽은 시간'으로 보이는 건 *할 일이 없어서*가 아니라 **할 일이 화면에 안 비쳐서**다(§1-2).

---

## 3. 이 게임에 옮길 때의 제약

| 제약 | 근거 | 해법에 주는 결과 |
|---|---|---|
| 정렬 앵커는 임팩트 한 점 | §6 | 노드마다 넣는 반응은 **`pendingScheduleStart`(마지막 베기 클립 시작) 이전에 끝나거나, 상체 가산 레이어**여야 한다. 베기 클립을 끊으면 정렬이 깨진다 |
| `Time.timeScale` 금지 | §7-3 | 노드마다의 '멈칫'은 히트스톱이 아니라 **모션·소리·불꽃**으로. 히트스톱은 `minHitStopGap`이 버리게 되어 있고 그게 맞다 |
| `NodeTimes`는 예정이지 실제가 아님 | §7-4 | **반응**(입력에 맞춘 합)은 `OnJudged`·`OnNodeConnected`, **예고**(적이 먼저 묻는 것)는 `PatternQueuedInfo.NodeTimes` |
| 위치의 주인은 셋(구르기 > 거리 커브 > 수렴) | §11-2·§11-9 | 노드마다 *자리를 옮기는* 해법은 주인을 하나 더 만든다 — 가장 비싸다 |
| 판정 단서를 가리면 손해 | §12 · §7-5 | Canvas가 `ScreenSpaceOverlay`라 3D 연출은 링을 가릴 수 없다 → **3D 쪽은 자유롭다**. 카메라 흔들림·FOV만 조심 |
| 오답은 `OnJudged`를 안 낸다 | §2 · §12 | 오답의 화면 반응이 필요하면 `OnJudgeTargetFirstMiss`(첫 미스 1회) |
| 패턴 간 최소 간격 0.4초, 노드 간격은 그보다 짧다 | §3 · §5 | 노드 반응 클립은 **0.2초대**. 길게 저작하면 다음 노드가 끊는다(연타의 "클립 맨 앞에 젖히는 동작" 규칙과 같다) |

---

## 4. 해법 후보

평가 축: **풍성함**(화면에 사건이 늘어나는가) / **판정 기여**(타이밍을 읽게 돕는가) / **비용** / **규율 충돌**.

### 방향 1 — 합(合): 노드 하나 = 칼 한 번 부딪침 *(Sekiro · Hi-Fi RUSH)*
정답 노드를 입력할 때마다 **두 배우가 짧은 공방 하나**를 주고받는다 — 플레이어가 짧게 찌르거나 쳐내고, 적이 막아 **쇳소리 + 불꽃**이 튄다. 마지막 노드 뒤의 베기가 **그 합들의 결말(인살)**이 된다.
- **풍성함 ★★★** — 3~5타 공방 → 결정타. 입력 구간이 통째로 전투 장면이 된다. 사슬은 *근거리 난타*라는 원래 의도(§11-5)가 이제야 화면에 선다.
- **판정 기여 ★★** — 입력 순간마다 3D 피드백이 붙어 "쳤다"가 손끝이 아니라 화면에서 확인된다.
- **비용 중** — 연타 경로(`OnMashHit` → 플레이어 클립 / `PlayMashReaction` / `MashHit` 이펙트)를 일반 노드로 일반화하는 모양이다. 새 구조보다 **이미 한 번 푼 문제의 재사용**에 가깝다.
- **규율 충돌** — §6. 플레이어 쪽 합 클립이 마지막 베기 예약을 끊으면 안 된다 → ① **마지막 노드는 합을 안 낸다**(그 자리는 베기가 든다) ② 합은 **상체 마스크 레이어**에 얹는다(적은 `[1] Upper Body Layer`가 이미 있다, §11-7) ③ 리드인 클립(§6-1)이 있는 패턴에서는 리드인과 겹친다 — 둘 중 하나만 쓰는 규칙이 필요하다.
- ⚠ **적 쪽 견제 클립과 충돌한다** — 견제는 임팩트에 끝이 붙는 *한 덩어리*라 노드마다 막는 동작과 같은 슬롯을 다툰다. 견제를 "합 사이의 연결 동작"으로 재정의하느냐, 합이 견제를 대체하느냐를 정해야 한다.

### 방향 2 — 묻고 답하기: 적이 리듬을 먼저 보여 준다 *(Hi-Fi RUSH 콜 앤 리스폰스 · Rhythm Heaven)*
패턴이 큐에 오르는 순간(`OnPatternQueued`, 첫 노드보다 `exposureDuration` 앞)부터 적이 **노드 박자에 맞춰 자세를 바꾸거나 칼끝을 겨눈다**. 플레이어는 그 박자로 답한다.
- **풍성함 ★★** — 적이 '서 있는 표적'이 아니라 **리듬을 거는 상대**가 된다.
- **판정 기여 ★★★** — 리듬 게임의 정공법(§CombatIdle 2-2). 화면만 봐도 다음 타점이 읽힌다. 포커스 링 외의 **두 번째 타이밍 단서**.
- **비용 중** — `NodeTimes`가 이미 페이로드에 있다. 적 쪽에 '박마다 짧은 동작' 재생기 하나. 클립은 0.2초대 자세 전환이라 저작이 가볍다.
- **규율 충돌** — 낮음. 적의 임팩트 정렬은 견제·공격 클립이 그대로 든다. ⚠ 방향 1과 같은 슬롯(적 상체)을 쓰므로 **둘을 같이 하면 "적이 묻는 동작"과 "막는 동작"이 한 레이어에서 이어져야** 한다 — 오히려 그게 자연스러운 한 벌이다(묻고 → 플레이어가 치고 → 막는다).

### 방향 3 — 간합 싸움: 서 있는 대신 서로를 잰다 *(고스트 오브 쓰시마 대치 · 사무라이 영화)*
일직선 접근 대신 **옆걸음으로 원을 그리며 거리를 재다가** 결정 순간에 들어간다. 적은 움찔거리는 페인트를 섞는다.
- **풍성함 ★★★** — 영화적이다. 같은 '대치'가 긴장으로 바뀐다.
- **판정 기여 ★** — 리듬 정보는 거의 없다.
- **비용 상** — 옆걸음 로코모션 클립, 곡선 접근 경로. **위치의 주인 문제(§11-2)**를 다시 연다: 도착 시각 계약은 지키되 경로만 휘게 하려면 수렴 이동을 **호(弧) 보간**으로 바꿔야 하고, 거리 커브(§11-9)·이격(§11-2)과의 상호작용을 전부 다시 검증해야 한다.
- **규율 충돌** — 높음. 카메라 고정 앵글(§7-2 `KeepRearHemisphere`)과도 얽힌다(원을 그리면 등 뒤 180°를 넘나든다).
- 판단: **가장 멋있지만 가장 비싸다.** 사슬처럼 이동이 0인 구간에 '제자리 옆걸음'만 먼저 시험하는 축소판이 현실적이다.

### 방향 4 — 박 위의 세계 *(Hi-Fi RUSH)*
`docs/CombatIdle/Plan_CombatIdle.md`(방향 A)가 **확정 전 상태로 남아 있다** — 서 있는 모든 배우의 Idle 위상을 곡 박에 고정 + 상체 펄스. `SongChart.bpm`/`beatOffset`은 여전히 런타임에서 아무도 안 읽는다.
- **풍성함 ★★** · **판정 기여 ★** · **비용 하**(Plan이 이미 단계까지 나와 있다)
- 한계: **사건이 아니라 질감**이다. 정지 프레임을 없애지만 "아무것도 안 한다"는 인상을 혼자 해결하지 못한다 — 방향 1·2의 바탕층.
- ⚠ 그 Plan은 `Samurai_Idle` 기준으로 쓰였다. 지금 표적은 `guardIdleClip`(`Samurai_BlockIdle`)을 상체에 얹고 있어(§11-6) 위상 고정 대상이 바뀌었다 — 재측정 필요.

### 방향 5 — 군중의 반응 *(Dead as Disco 뮤직비디오 · 무쌍)*
배회 중인 비표적 적이 **플레이어의 성공에 반응**한다 — 옆에서 동료가 갈라지면 움찔 물러나고, 콤보 단계(§12 `OnComboTierChanged`)가 오르면 원이 좁혀지거나 겁먹은 자세로 바뀐다.
- **풍성함 ★★** — 무대 전체가 결투의 관객이 된다. "정리했다"(§11-6)의 감정선이 생긴다.
- **비용 하~중** — 배회(§11-6)와 상체 레이어(§11-7)가 이미 있다. 반응 트리거는 `OnEnemyBurst`·`OnComboTierChanged` 기존 이벤트.
- ⚠ 비표적이 **공격**하는 것은 기습 영역이라 제외. 여기선 **반응·자세**까지만.

### 방향 6 — 장면으로 찍는다: 입력 진행이 카메라를 조인다 *(뮤직비디오 컷 · 결투 영화)*
노드가 하나 맞을 때마다 렌즈 FOV를 한 단씩 좁혀(`CameraDirector`의 펀치가 이미 `Lens.FieldOfView`만 만진다, §7-3) **임팩트로 갈수록 화면이 조여드는** 그림을 만든다. 임팩트에서 펀치로 풀린다.
- **풍성함 ★★** · **판정 기여 ★**(진행도가 화면 전체로 느껴진다) · **비용 하**
- ⚠ §7-2: 돌리에 걸면 `GroupFraming`과 싸운다 — **FOV만**. §12의 색수차 규율처럼 너무 세면 판정 집중을 방해한다(링은 Overlay라 안 움직이지만 배경 움직임이 시선을 끈다).

### (참고) 방향 7 — 잔심·납도: 결정타 *뒤*를 채운다 *(미츠루기)*
처치 후 다음 이동까지의 `recoveryHold`를 **칼을 거두는 자세**로 채우는 것. 질문의 구간(입력 *전/중*)과 다르지만, 결정타의 무게를 올려 방향 1의 "합 → 인살" 구조를 완성한다. 슬롯 하나(마무리 클립)의 문제라 비용이 낮다.

### 기각 — 대치 시작을 클립 직전으로 미룬다
공백의 *길이*만 줄인다. 입력 구간의 무반응(§1-2)은 그대로이고, 사슬처럼 **이동이 원래 0인 구간**에서는 미룰 것 자체가 없다.

---

## 5. 비교 요약

| | 풍성함 | 판정 기여 | 비용 | 규율 충돌 | 성격 |
|---|---|---|---|---|---|
| 1 합 | ★★★ | ★★ | 중 | 중(§6·견제 슬롯) | 사건 |
| 2 묻고 답하기 | ★★ | ★★★ | 중 | 낮음 | 사건 + 정보 |
| 3 간합 싸움 | ★★★ | ★ | 상 | 높음(위치 주인·카메라) | 사건 |
| 4 박 위의 세계 | ★★ | ★ | 하 | 낮음 | 질감 |
| 5 군중 반응 | ★★ | – | 하~중 | 낮음 | 배경 |
| 6 카메라 조이기 | ★★ | ★ | 하 | 낮음(FOV만) | 연출 |
| 7 잔심 | ★ | – | 하 | 낮음 | 마무리 |

## 6. 권장

**핵심은 방향 2 + 1을 한 벌로** — *적이 박자로 묻고(2) → 플레이어가 노드로 답하면 칼이 부딪치고(1) → 마지막에 벤다(기존 베기)*. 참고작 다섯 중 넷이 공유하는 구조(Hi-Fi RUSH·Sekiro·쓰시마·미츠루기의 "작은 합 → 결정타")이고, 이 게임이 **패턴을 입력하는 행위 자체를 결투로 보이게** 하는 유일한 경로다. 연타가 이미 같은 배관(입력 → 플레이어/적/이펙트)을 깔아 둬서 비용이 '신규 시스템'이 아니라 '일반화'다.

**바탕층으로 4(박 위의 세계)와 6(카메라 조이기)** — 둘 다 싸고 독립적이며 1·2와 충돌하지 않는다. **5(군중 반응)**는 기습 개편 방향이 정해진 뒤 비표적 적의 역할을 한 번에 정리할 때 같이 보는 편이 낫다. **3(간합)**은 사슬 구간 한정 축소판으로만 시험한다.

### Plan으로 넘기기 전에 정할 것
1. **견제 클립의 운명** — 방향 1·2가 들어오면 견제(§11-4)는 ① 합과 합 사이를 잇는 동작으로 남거나 ② 대체된다. 템플릿 15개가 이미 견제를 배선하고 있다.
2. **마지막 노드의 처리** — 합을 안 내고 베기로 넘기는 것이 §6을 지키는 가장 단순한 규칙이다(연타의 `MashInputDeadline`과 같은 발상).
3. **오답의 그림** — `OnJudged`가 안 나므로 합이 없다. 첫 미스(`OnJudgeTargetFirstMiss`)에 *적이 칼을 밀어붙이는* 한 동작을 줄지.
4. **측정** — 실제 서 있는 시간 분포를 먼저 뽑는다: 사슬 구간 길이, 적 가드 시간(창 − 견제 트림), 플레이어 도착 ~ 클립 시작. 지금 숫자는 2025년 측정과 코드 주석의 p50뿐이다.

---

## 출처

- [Gaming Nexus — Hi-Fi RUSH](https://gamingnexus.com/Article/10785/Hi-Fi-RUSH)
- [Superjump — Hi-Fi Rush Deserves Your Attention](https://www.superjumpmagazine.com/hi-fi-rush-deserves-your-attention/)
- [TechRaptor — Hi-Fi Rush Review](https://techraptor.net/gaming/reviews/hi-fi-rush-review)
- [The Outerhaven — Hi-Fi Rush Review](https://www.theouterhaven.net/2023/02/hi-fi-rush-review-rhythm-action-bliss/)
- [GamesRadar — How Hi-Fi Rush came together (Johanas)](https://gamesradar.com/how-hi-fi-rush-came-together-to-deliver-kinectic-action-comedy-inspired-by-edgar-wright-and-shaun-of-the-dead)
- [GDC Vault — Developing 'Hi-Fi RUSH' Backwards](https://gdcvault.com/play/1034256/Developing-Hi-Fi-RUSH-Backwards)
- [PC Gamer — Dead as Disco preview](https://www.pcgamer.com/games/action/dead-as-disco-is-shaping-up-to-be-a-hi-fi-rush-successor-worthy-of-the-mantle-and-it-lets-you-dance-dance-bludgeon-to-your-own-custom-tunes)
- [Insider Gaming — Dead as Disco preview](https://insider-gaming.com/dead-as-disco-preview-please-dont-stop-the-music/)
- [Kotaku — Dead as Disco Early Access review](https://kotaku.com/dead-as-disco-early-access-review-mods-custom-songs-2000697421)
- [aiptcomics — Dead as Disco preview](https://aiptcomics.com/2026/04/20/dead-as-disco-preview/)
- [Steam — Mitsurugi Kamui Hikae](https://store.steampowered.com/app/263620/)
- [Push Square — Mitsurugi Kamui Hikae review](https://pushsquare.com/reviews/ps4/mitsurugi_kamui_hikae)
- [GameLuster — Mitsurugi Kamui Hikae review](https://gameluster.com/mitsurugi-kamui-hikae-review/)
- [eip.gg — Accepting Sekiro is a rhythm game](https://eip.gg/news/accepting-sekiro-is-a-rythm-game-makes-it-easier-to-succeed/)
- [Superjump — The Art and Science of Sekiro's Combat](https://www.superjumpmagazine.com/the-art-and-science-of-sekiros-combat/)
- [Backloggd — Sekiro review](https://backloggd.com/u/HotPocketHPE/review/703771)
- [GamingBolt — Sekiro dev on combat](https://gamingbolt.com/sekiro-shadows-die-twice-dev-talks-about-how-combat-differs-from-dark-souls-and-the-challenges-of-developing-it)
- [Push Square — Ghost of Tsushima standoffs](https://www.pushsquare.com/news/2020/07/random_this_guy_takes_his_ghost_of_tsushima_standoffs_seriously)
- [Twinfinite — Ghost of Tsushima standoffs](https://twinfinite.net/guides/ghost-of-tsushima-challenge-enemies-to-standoffs-how-win/)
- [Gfinity — Ghost of Tsushima Standoff Guide](https://www.gfinityesports.com/gaming-news/ghost-of-tsushima-standoff-guide-duel-one-on-one-ps4/)
- [Game Developer — Enemy design and enemy AI for melee combat systems](https://www.gamedeveloper.com/design/enemy-design-and-enemy-ai-for-melee-combat-systems)
- [Game AI Pro — Beyond the Kung-Fu Circle (PDF)](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf)
- [Game Developer — Down Time vs. Dead Time in Sequential Games](https://www.gamedeveloper.com/design/down-time-vs-dead-time-in-sequential-games)

---

## 7. 후속 — 확정 방향과 Plan을 위한 추가 조사 (2026-10-28)

### 7-1. 사용자 확정

| 항목 | 결정 |
|---|---|
| 방향 | **1(합) + 2(묻고 답하기)** |
| 클립 길이 단위 | **박**. 클립마다 "자연 길이가 몇 박인가"를 먼저 수집하는 자동화 툴을 만들고, 원하는 박 수가 따로 있으면 **배속 ≥ 1**로만 맞춘다(느리게 늘이지 않는다) |
| 재생 시점 | **노드 입력 반응** — 정답 노드가 판정되면 그 노드의 클립이 시작되고, 다음 노드가 오면 끊는다. 마지막 노드 뒤는 기존 베기(임팩트 정렬) |
| 적 쪽 | 같은 박 시퀀스를 적도 쓴다 — 노드마다 막는 반응 포함 |
| 체력 | 적 체력 = 처치 엔트리의 노트 수 + 같은 사슬의 앞선 비처치 엔트리(방어 제외)의 노트 수. Good/Perfect 노트마다 1 감소. 남으면 **잔여분 노트 수의 랜덤 패턴을 끼워 넣어** 진행 |
| 잔여 1 | **2노드 패턴으로 올림**(1노드 패턴 금지 규칙 유지) |
| 재시도 | **체력이 재시도를 대체**한다 — 공격 실패로 되감지 않는다 |

### 7-2. Plan에 영향을 주는 코드 사실

- **리드인(`Pattern.playerLeadInClips`)을 쓰는 템플릿이 0개다**(20개 전수 확인). 지금 구조는 *임팩트에서 역산해 예약하는* 모델이라 "노드 입력 반응"과 정반대지만, 데이터가 없어 **마이그레이션 없이 의미를 바꿀 수 있다**.
- **노드 판정 이벤트가 '어느 패턴의 몇 번째 노드인가'를 안 싣는다** — `OnJudged(JudgementResult, int pointIndex)`뿐이다(`PatternHandler.cs:823`). 노드 위치(`CurrentPosition`)와 `Template`이 필요하다. 선례는 `MashHitInfo`(Template을 실어 구독자가 `pendingTokens.Peek()`으로 다시 유도하지 않게 한다, §11-1의 부류).
- **도착 마감을 첫 노드로 당기는 선례가 이미 있다** — 연타(`EnemyDirector.BindReservation`의 `arriveTime = min(arriveTime, firstNodeTime)`). 합 클립이 첫 노드부터 나오려면 같은 처리가 필요하다(안 그러면 달리면서 합을 한다).
- **적이 타격마다 젖혀지는 경로가 있다** — `EnemyView.PlayMashReaction`(Attack 슬롯, `Phase`를 안 건드림, 예약 안 함). 적의 합 반응은 이것의 일반화다.
- **견제 클립은 임팩트에 끝이 붙는다**(트림 끝 폴백). 합이 들어오면 견제는 **첫 노드에 끝나야** 한다(그 뒤는 합이 맡는다).
- 곡 BPM은 `ChartPlayer.Bpm`(`MusicPlayerBase.Bpm` 구현)으로 런타임에 이미 공개돼 있다.
- `ChartPlayer.OnPatternRetried`는 **구독자가 0**이다(재시도 제거 시 같이 정리 가능).
- 체력 시스템의 조사는 따로 둔다 → `docs/EnemyHealth/Research_EnemyHealth.md`.
