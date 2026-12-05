# Enemy — 무대·적 전투 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 11-1. 상대 배정 시점 (⚠ 어기면 조용히 어긋난다)
- **`EnemyDirector`는 큐 접수와 상대 배정을 분리한다.** `OnPatternQueued`에서는 토큰·cue·예약만 만들고(`opponent = null`), **상대는 그 패턴이 판정 대상이 되는 순간에 배정한다**(`BindReservation`).
- 이유: 다음 패턴의 상대는 지금 패턴의 성패가 정하는데(성공+처치면 다음 적, **실패하거나 사슬이 안 끝났으면 같은 적** — §11-5), 겹침 리드타임(`exposureDuration` 0.5초) 때문에 다음 패턴은 그보다 **먼저** 큐에 오른다. 큐에서 `currentOpponent`를 잡으면 **한 명씩 밀린 상대**가 잡힌다.
- 배정 시각은 **새 이벤트가 아니다** — 선행 예약이 확정되는 순간(`ResolveReservation` 끝)이 곧 다음 패턴이 판정 대상이 되는 순간이다(§3). 선두 예약(앞에 미확정 예약이 없음)만 접수 즉시 배정한다.
- **`KillOpponent`는 죽은 상대를 놓아주기만 하고(`ReleaseCurrentOpponent`), 다음 상대는 `BindReservation`이 고른다**(`TakeNearestTarget`, §11-2). 둘이 `ResolveReservation` 한 호출 흐름에 있어 순서가 뒤집힐 수 없다.
- **실패 후 후퇴는 짧다**(`failRetreatDistance`). 링 복귀(`ReturnToRing`)는 **상대 자격을 잃을 때만** 한다. 후퇴가 곧바로 이어지는 `AssignAttack`에 덮이지 않도록 `EnemyView`가 **이동 구간을 둘** 든다(`ScheduleMoveAfter`).
- **결투 계획은 `EnemyView.Destination`(갈 곳)으로 세운다**, `transform.position`이 아니라 — 이동 중인 적의 현재 위치는 곧 떠날 위치다.
- 상세: `docs/OpponentBinding/`

### 11-2. 무대와 결투 배치 (⚠ "플레이어 중앙 고정 · 전진 이동 없음"은 폐기됐다)
- **무대는 월드에 고정된 원형이다.** `EnemyDirector.arenaCenter`는 **씬의 `Stage` 오브젝트**(원점)를 가리킨다 — **절대 플레이어를 가리키면 안 된다**(배치·스폰·계획이 전부 플레이어를 따라다니며 표류한다).
- **적은 무대 원 '안'에 흩어져 선다**(`stageRadius` 8, `minSpacing` 2.5m). 배치는 `EnemyRing.PickStagePosition` — 원 안 2D 후보 샘플링이고, **시야 판정은 실제 절두체**(`GeometryUtility`)다(각도 근사 아님).
- **스폰은 화면 밖에서 일어난다**(`PickStagePosition` + `PickSpawnNearCluster`). ⚠ 플레이어가 홱 돌면 방금 나타난 적이 보일 수 있다(감수). 균열 등장(§11-11)이 배선돼 있으면 그쪽이 이기고 절두체 판정은 안 쓴다.
- **적은 곡 시작 전에 전원 세워지고 무대 원 안에 흩어진다**(§11-6). 쉬는 적은 **무대 전체에 고르게 나눈 자기 자리** 주위를 돈다 — 플레이어를 따라다니지 않는다.
- **다음 표적은 가장 가까운 적이다 — 미리 와서 기다린 후보가 있으면 그것**(`TakeNearestTarget`, docs/SpreadAndStandby). `BindReservation`에서 결투 계획으로 **이 패턴이 끝날 플레이어 자리**(`적 자리 − 축 × 거리 커브 끝 값`)를 구하고, 거기에 가장 가까운 적 하나를 **다음 상대 후보**(`standbyOpponent`)로 정해 미리 보낸다. 대기 거리: `clamp(cruiseSpeed × 지금 패턴의 이동 창 + 기준 간격, standbyDistance 2.5, standbyMaxDistance 4)`. **⚠ 다음 패턴의 창은 지정 시점에 모른다** — 지금 창으로 추정하고 상한이 오차를 묶는다. ⚠ 플레이어가 서 있는 시간이 늘어 **기습(§11-8) 기회가 늘어난다**(제동은 `cooldown`).
- **만나는 지점의 비율은 `playerShare`(현재 1.0 — 적은 제자리에 선다)**. 적이 정지 표적으로 보이는 것은 견제 클립(`Pattern.EnemyFeint`, §11-4)이 막는다 — 1보다 낮추면 적이 마중 나오는 만큼 견제 구간이 잘린다. `EnemyView.EarliestArrival`은 이동이 남는 경로(후퇴 후 복귀·링 등장)에서 여전히 필요하다.
- **⚠ 다음 상대 후보는 확정이 아니다** — 처치가 안 되면 같은 상대가 이어지고 후보는 그 자리에서 계속 기다린다.
- **⚠ `Attacker.Player`의 결말은 성패와 무관하게 제자리다**(`EnemyDirector.ResolveRetreatDistance`가 0 → `EnemyView.Resolve`의 `parried` 식 → `Pattern.EnemyParry`, 없으면 `parryStateName`). **`Attacker.Enemy`는 실패에서만 물러난다**(벤 뒤의 여파). 성공(막힘)은 넉백도 맞는 리액션도 없다 — 적은 자기 공격 클립을 끝까지 휘두른다(`EnemyView.Resolve`가 상호 공격 실패와 같은 `reactionUntil` 홀드 분기를 탄다).
  - 근거: 실패에서 물러나면 미스 뒤에도 나가는 플레이어 칼(§6)을 두고 혼자 뒷구르기하고, 사슬 중간 성공에서 물러나면 재접근이 `TakeNearestTarget`를 안 거쳐 기어간다. 제자리면 이동 거리가 `convergeMinDistance`(0.15m) 아래라 수렴 로코모션을 안 건다.
  - **`Attacker.Player`에서 `Evade`는 상호 공격의 피격에만 뜬다**(§7-4의 이펙트 큐 조건도 그 뜻으로 읽는다). 상세: `docs/FailSwing/` · `docs/FailConverge/`
- **⚠ 적은 도착 시각까지 끌지 않고 `moveSpeed`(3 m/s)로 빨리 가서 선다**(`EnemyView.EarliestArrival`) — 안 그러면 도착 순간이 곧 베이는 순간이라 서 있는 구간이 없다. 앞당기는 건 언제나 안전하다.
  - **결투 접근(`ApproachDuel`)에만** 건다. 후퇴·등장은 저작된 지속시간을 그대로 쓴다.
- **⚠ 이동 창은 최소 `EnemyDirector.minTravelWindow`(0.1초)가 보장된다**(docs/ArrivalSnap). 출발은 직전 결정타가 마무리된 뒤(`ActionSettleTime`)지만 **상한이 있다** — `DuelPlan.PlayerLatestDepartTime = 도착 마감 − minTravelWindow`. 정착이 그보다 늦으면 **마무리(트림 꼬리·거리 커브 꼬리)를 자르고 떠난다**(`CharacterActionPlayer.CutForDeparture`가 트림 끝을 지금으로 당긴다). 안 그러면 한 프레임 순간이동한다.
  - **⚠ 자를 수 없는 바닥**: 직전 결정타의 임팩트 + 히트스톱(`EarliestCutTime`) — 그 전에 끊으면 칼이 안 지나갔는데 몸이 갈라진다. 바닥이 마감 가까이 오면 창이 0.1초보다 짧아지는 것을 감수한다. ⚠ 무버·액션 플레이어가 **매 프레임 다시 읽는다**(계획 시점 값은 한 프레임 이르다).
  - **관통 중인 커브 꼬리도 상한에서 끊는다** — 축이 뒤집히는 경우(§11-9) 다음 자리는 관통 방향이라 이동이 같은 방향으로 이어 갈 뿐이다.
  - **⚠ 출발 판단은 둘이 같은 규칙을 본다** — 무버(`ShouldDeferHandover`)와 액션 플레이어(`DepartTimeOf`) 모두 `min(지금 정착, 상한)`. 정착은 히트스톱이 밀 수 있어 매 프레임 다시 읽는다.
  - **⚠ 도착 마감은 결정타 실제 시작을 쓴다**(`CharacterActionPlayer.ResolveFinalStart`·`CurveRelToWorld` — 정지 예산 F 포함). `Pattern.PlayerSwingLead`(F 미포함)로 재면 도착 순간 튄다. 그 식은 `pendingScheduleStart`와 **한 곳**(`FinalStartOf`)에 산다. `minTravelWindow = 0`이면 상한 없음.
- **플레이어 로코모션은 창으로 갈린다**(거리가 아니다): `창 > 대시클립 길이 → Sprint`(루프, 이동속도에 맞춰 배속) / `이하 → Quickshift`(단발, 창 안에 완주하도록 배속, **상한 없음**). 거리로 가르면 클립이 먼저 끝나고 나머지는 미끄러진다.
- **뒤로 빠질 때는 클립만 갈아 끼운다**(`Quickshift_B`). 판정은 `dot(목표−현재, 적−목표) < 0` 하나이고, 교체는 `AnimatorOverrideController`가 한다. ⚠ **뒤로 갈 때 Sprint 분기는 막는다**. 배선(`quickshiftBackClip`)이 비면 전진 클립 그대로.
- **⚠ 결투 간격은 상수가 아니라 패턴이 노드마다 든 시간 함수다**(`Pattern.nodeDuelCurves`, §11-9).
- **⚠ `EnemyDirector.PlayerPosition`은 결투 앵커가 아니라 그 부모(플레이어 루트)다.** 앵커는 플레이어보다 기준 간격만큼 **앞**에 있어서, 현재 간격이 그보다 좁아지면 `BuildDuelPlan`의 `toEnemy`가 부호를 뒤집어 **적을 관통해 건너간다**(거리 커브로 간격을 좁게 저작하면 매 패턴 일어난다).
- **⚠ 플레이어 회전은 이동과 별개 스케줄이다**(`PlayerCombatMover.turnDuration` 0.15초). 한 벌로 묶으면 회전이 이동 시간에 끌려간다. **먼저 상대를 보고 그 다음에 달린다.**
- **⚠ 탐색 이동(`PlayerExploreMover`, §18)과 전투 이동은 배타적으로만 켜진다.** 전투 중 플레이어 위치의 주인은 `PlayerCombatMover`(수렴)와 노드 거리 커브(§11-9)이고 둘 다 `transform.position`을 **대입**한다 — 같은 프레임에 탐색 컨트롤러가 살아 있으면 **간격 커브·도착 시각 계약(§6)이 깨진다.** 경계는 **`EncounterDirector`가 무대 진입을 확정하는 순간**이며(카운트다운 동안 이미 결투 계획이 선다), 곡 종료 후에는 **마지막 액션의 복귀가 끝난 뒤에** 탐색으로 넘긴다.
- **⚠ 몸이 겹치는 것은 콜라이더로 못 막는다** — 둘 다 위치를 **대입**하므로 물리가 밀어낸 값은 다음 프레임에 소멸한다. 이격은 위치 계산 층에서 한다.
- **불가침 영역은 캡슐이다** — 플레이어 원 ∪ 현재 상대 원 ∪ **둘을 잇는 통로**(`EnemyRing.SeparationPush`, `separationRadius` 1m). 상대가 없으면 그대로 원이 된다(분기 없음).
- **⚠ 미는 것은 적뿐이고, 그것도 `IsIdle`인 적뿐이다.** 플레이어는 도착 시각과 거리 커브가 위치를 소유하고, 이동 중인 적은 `Destination`이 결투 계획의 입력이다(§11-1). **현재 상대는 캡슐의 끝점이라 위반자가 아니다**(거리 커브의 음수 = 관통은 의도다, §11-9).
- **⚠ 밀어내는 방향은 선분에 수직이다** — 방사로 밀면 통로를 따라 미끄러질 뿐이다.
- **⚠ `LateUpdate`에서 돈다**(`TickSeparation`) — `Update`면 `EnemyView.TickMove`·`PlayerCombatMover`의 보간에 같은 프레임에 덮인다(§7-3 `TickPendingKills`와 같은 근거).
- 상세: `docs/ActorSeparation/` · 무대 배치: `docs/StageTraversal/` (폐기: `docs/DuelConverge/`의 리시·대기석 결정)

### 11-4. 견제 — 표적이 된 순간부터 임팩트까지 (EnemyFeint)
- **`Attacker.Player` 패턴에서 적은 휘두르지 않는다** → 표적이 된 순간부터 베이는 순간까지를 `Pattern.EnemyFeint`(`ClipAlignment` 슬롯)가 채운다.
- **임팩트가 없는 슬롯이다.** `ImpactTime`을 찍지 않으면 `ClipAlignment`가 트림 끝을 임팩트로 폴백해 **클립 끝이 임팩트 시각에 붙는다**(§6과 같은 정렬 규칙).
- **⚠ 적 합이 있는 패턴에서는 앵커가 첫 노드다**(`Pattern.HasEnemyExchange`) — 그 뒤 구간은 막기(합, §6-1)가 쓴다. `beats`가 있으면 박 길이(배속 ≥ 1)로 재생된다. 합이 없으면 임팩트에 붙는다.
- **새 애니메이터 스테이트를 만들지 않는다** — 비어 있는 `Attack` 슬롯을 쓴다. 예약 필드도 공격과 공유하며(`hasPendingAttack`), 그래서 `Resolve`·`MarkDying`의 정리 경로가 따라온다.
- **시작은 표적이 되는 순간이다**(`BindReservation`) — 도착을 기다리지 않는다(`playerShare = 1`이라 기다릴 도착이 없다).
- **트림 0.8초 이하가 기준이다**(실측 창 p50 1.30초에서 0.8초 클립이 배속 없이 97% 들어간다). 긴 공격 모션이면 가장 읽히는 0.8초만 잘라 쓴다.
- **창이 `minFeintWindow`(0.35초)보다 짧으면 아예 안 건다** — 깜빡임으로 보인다. 배속 클램프는 견제에서 **경고하지 않는다**(넘친 구간은 성패 확정의 리액션 크로스페이드가 끊는다).
- **클립이 없으면 기본 Idle** — 예약 없이 자리만 잡으면 `ApplyLocomotion`이 Idle을 유지한다.
- 저작: `Pattern Studio › 6 채보 배치`이 엔트리마다 **클립 트림 길이와 실제 창을 나란히** 보여 주고(길면 경고), `Pattern Studio › 3 동작`의 적 슬롯 선택기에서 `enemyFeint`를 골라 정밀 저작한다.
- 상세: `docs/EnemyFeint/`

### 11-5. 연계 공격 — 한 적에 짧은 패턴 여러 개 (PatternChain)
- **사슬 = `EnemyCue.killOnSuccess = false`의 연속.** 상대가 비는 유일한 경로가 `KillOpponent`라, 안 죽이면 **같은 적이 그대로 이어진다**(§11-1). 마무리는 `killOnSuccess`가 켜진 마지막 엔트리다.
- **긴 패턴을 쪼개는 게 아니라 짧은 패턴을 잇는다** — 근거리 난타로 읽힌다. ⚠ 사슬 동안 `TakeNearestTarget`를 안 거치므로 **플레이어 이동이 0이다**. 길게 저작하면 그대로 정지로 보인다.
- **처치는 체력으로 정한다(§11-12)** — 처치 엔트리에서 체력 0. 비율식(`chainKillRatio`)·사슬 카운터는 삭제됐다.
- **사슬 중간 타격에는 넉백이 없다**(`ResolveRetreatDistance`가 성공+`Attacker.Player`에 0). `Attacker.Enemy`의 성공도 넉백이 없다(§11-2). ⚠ 굽기 툴의 "사슬 안 역할 혼재" 경고는 지금은 실패 시 후퇴에만 해당한다.
- **리액션은 패턴이 소유한다** — `Pattern.EnemyHit`(맞았는데 안 죽음) / `Pattern.EnemyParry`(막아냄). 비우면 `EnemyView`의 `knockBack`/`parry` 스테이트로 폴백한다.
  - **⚠ `ImpactTime` 폴백 방향이 견제와 반대다.** 미지정이면 임팩트에 시작한다(`ReactionLead`가 0) — 트림 끝 폴백이면 맞기도 전에 다 젖혀져 있다.
  - **재생은 `Attack` 슬롯 + `AttackSpeed`다**(새 스테이트 없음). 그래서 히트스톱이 `AttackSpeed = 0` 하나로 리액션까지 얼린다.
  - **트림 0.5초 이하 권장** — 길면 다음 패턴의 견제 클립이 끊는다.
- **중간 타격도 히트스톱이 걸린다**(§7-3). `EnemyDirector.ApplyHitStop`이 `pendingKills` 뒤에 `currentOpponent`도 얼린다. 살아 있는 적은 **절단 시각을 밀지 않는다**.
- **회피(`Evade`)는 승격하지 않았다** — 클립·후퇴 이동·무대 경계 클램프가 한 덩어리라 `ClipAlignment` 하나로 안 끝난다.
- 저작: `Pattern Studio › 6 채보 배치`의 **`사슬로 굽기`**(마지막 타가 마무리, `i % N == N-1`). ⚠ 옆의 `매 N번째만 처치`는 **위상이 반대다**(`i % N == 0` — 첫 타에 죽는다). 엔트리 행에 사슬 뱃지와 미마감·역할 혼재 경고가 뜬다. 리액션 클립은 `Pattern Studio › 3 동작`의 **적 보조 슬롯** 선택기(Feint/Hit/Parry)에서 저작한다.
- 상세: `docs/PatternChain/`

### 11-6. 무대의 적 — 전원 미리 세우고, 벨 때마다 준다 (CombatLegibility)
- **적은 곡 시작 전에 <b>전원</b> 태어나 무대 원 안에 흩어져 서고, 자기 자리 주위를 배회한다.** 그중 하나만 표적(`currentOpponent`), 하나는 다음 상대 후보, 나머지는 예비 적이다. 목록은 **`ring` 하나뿐**이다.
- **⚠ 인원의 축이 둘이다** — **총원**은 채보가 정하고(`ChartPlayer.CountKills` → `PrepareStage(total, maxEngaged)`), **동시에 서 있는 수**는 씬이 정한다(`maxAliveEnemies`, 기본 10). 처치마다 하나씩 보충하되 **총원을 넘기지 않으므로**(`spawnedTotal < stageRosterCount && ring.Count < effectiveMaxAlive`) **마지막 엔트리에서 무대가 정확히 빈다.**
  - **⚠ 첫 스폰은 `min(총원, 동시 인원)`이다** — 총원을 그대로 세우면 안 된다.
  - **⚠ `ResolveMaxAlive`가 동시 인원을 `maxEngaged + 1`까지 끌어올리고 경고를 찍는다** — 안 그러면 다음 상대 후보가 설 사람이 없다(올리기만 한다). `WarnPoolCapacity`가 `EnemyDefinition.MaxPoolSize`도 같이 본다(못 담으면 곡 도중 `Instantiate`, §5).
  - **⚠ 교전 인원은 `EnemyDirector`가 정의하지 않는다** — 소유자는 **`Pattern`**이다(`engageOffsets` 길이 = `EngagedCount`, §3). `PrepareStage`의 둘째 인자가 그 자리이고 `ChartPlayer.MaxEngagedOf`가 채보에서 센다.
  - **⚠ 총원은 엔트리 수가 아니라 합이다**(`CountKills` = `killOnSuccess ? 패턴의 EngagedCount : 0`의 합). 처치는 **전원 또는 아무도**다.
  - **⚠ 마지막 엔트리가 `killOnSuccess`여야 한다**(굽기 툴이 저장을 막는다, §5) — 마무리 실루엣(§14)이 터지는 프레임에 적이 하나도 안 남게.
  - **마름 방지 가드는 `TakeNearestTarget` 하나뿐이다.** 무대가 비었는데 처치 패턴이 남았으면 한 명 세우고 경고를 찍는다(비정상 경로).
- **⚠ `StageMode.Loop`에서는 잔여가 구조적으로 0이다**(§16). `Linear`에서만 실패한 처치 엔트리만큼 남고, `ChartPlayer.FinishRoutine`의 `DissolveAll`이 지운다 — **실루엣을 기다린 뒤, 오디오 페이드 앞**.
- **쉬는 적은 무대 전체에 고르게 선다**(docs/SpreadAndStandby) — 플레이어 기준 거리 단계·궤도는 폐기됐다.
  - **자리는 해바라기 배치다**(`EnemyRing.SpreadSlots` — 반경 `R·√((i+0.5)/N)`, 각도 `i × 137.5°`, `R = stageRadius − homeEdgeMargin`).
  - **⚠ 인원이 바뀔 때만 다시 짠다**(`RebuildHomes` — 교전 진입·복귀·처치·보충·후보 지정). 매 프레임 짜면 서로 가로지른다. 배정은 **가까운 짝부터 탐욕 매칭**이다.
  - **반경 `homeDriftRadius`(0.75m) 원을 천천히 돈다**(`orbitSpeed`·`orbitReverseInterval`, 개체마다 위상이 다르다).
  - **⚠ 목표가 플레이어–상대 통로 안이면 `KeepOutOfDuelLane`으로 비켜 선다** — 안 그러면 이격(`TickSeparation`)과 싸워 떤다.
  - **다음 상대 후보(`standbyOpponent`)는 이 배치에서 빠진다** — 끝 자리에서 **자기가 원래 있던 쪽으로** 대기 거리만큼 떨어져 서고, 계획된 통로를 비키고 무대 안으로 잘린다. **기습 후보에서도 빠진다**. 기습 예약·교전 진입·풀 반납이면 비워지고 다음 `BindReservation`이 새로 뽑는다.
  - **⚠ 자리가 멀면 달려서 따라잡는다**(`EnemyDirector.WanderSpeedFor`). `catchUpStartDistance`(1m) 안쪽은 걷기 속도, 넘친 거리에 비례해 `maxWanderSpeed`(5 m/s)까지. `EnemyView`가 `smoothedSpeed`로 Walk↔Run을 히스테리시스(`runEnterSpeed` 2.6 / `runExitSpeed` 2.0)로 가르고, **달리는 동안은 진행 방향을 본다**(`TickGaze`가 물러난다). 배속은 `RunSpeed`(÷ `runClipSpeed` 3.44)이고 ⚠ **결투 접근의 `Run`과 같은 스테이트라 `ApplyLocomotion`이 1로 되돌린다**. 상세: `docs/WanderCatchUp/`
  - **⚠ 풀 반납에서 자리·후보를 지운다**(`ReleaseEnemy` 첫 줄) — 안 지우면 다음 대여가 물려받는다.
  - **⚠ `separationRadius`는 `standbyDistance`보다 작아야 한다** — 크면 후보가 계속 밀린다.
  - **⚠ 기즈모가 목표를 다시 계산하지 않는다** — `EnemyView.WanderTarget`을 읽는다. 자리(회색)·후보와 끝 자리(노랑)를 그린다.
- **⚠ "교전 중인 적"은 집합이다** — **묻는 곳은 `EnemyDirector.IsEngaged(view)` 하나**이고(배회 제외·거리 단계·이격 면제·기즈모 색) 여럿이 되면 그 한 줄만 바뀐다. `== currentOpponent`를 다른 곳에 새로 적지 않는다. 남은 자리는 `docs/CombatLegibility/`의 표에 있다.
- **⚠ 표적에게는 가드 자세를 준다**(`EnemyView.BeginGuard`) — 나머지가 계속 움직이므로 멈춤은 신호가 못 된다. 무연출 폴백 경로(`AssignAttack`/`AssignFeint`에 클립이 없거나 창이 `minFeintWindow`보다 짧을 때)에서 `LookAtInstant` + `guardIdleClip`(`Samurai_BlockIdle`)을 상체 레이어(§11-7)에 얹는다.
  - **⚠ 그 클립은 배회 상체 후보에서 코드가 자동으로 뺀다**(`NextUpperIdleClip`) — "가드 = 지금 표적"의 뜻을 지킨다.
  - 해제는 따로 없다 — `Resolve`의 `reactionUntil`과 `MarkDying`의 `Phase.Dying`을 `TickUpperBody`가 보고, 풀 반납은 `ResetState`가 되돌린다.
  - **⚠ `EnemyFeint`(§11-4)가 배선돼 있으면 그쪽이 이긴다.**
- **스폰 자리는 `PickStagePosition`(무대 원 안, 화면 밖)이고 등장은 `SpawnAt` 하나로 격리돼 있다** — 균열 등장(§11-11)·화면 밖 걸어 들어오기·예산·시선 배선이 전부 그 안이다. `spawnStagger`로 한 명씩 시차를 둔다.
- **⚠ 무리(cluster) 모델(`active`/`staged`·집결·승격·보충)은 폐기 — 되살리지 않는다.**
- **저작 자리 배치**(`EnemyDirector.PlaceAtSpots`, docs/TutorialScenario H-0) — `PrepareStage`의 무대 둘레 무작위 자리 대신, 씬에 놓인 자리(Transform)마다 풀에서 꺼낸 적을 **그 자리 · 그 방향에 바로** 세운다(걸어 들어오기 · 균열 없음). 총원 = 자리 수(보충 없음). 쉬는 동안 배회의 고른 자리 대신 **자기 자리에 선다**(`pinnedHomes`, 풀 반납에서 지운다). 튜토리얼은 `TutorialDirector.enemySpots`가 연결돼 있으면 `PrepareStage` 큐가 이 경로를 탄다 — 상대 순서는 가까운 순(`TakeNearestTarget`)이라 **자리 거리가 곧 순서**다. 씬 뷰 미리보기는 `TutorialDirector.spotPreview`.
- **색만 다른 종류**(`EnemyDefinition.materialSwaps`, docs/TutorialScenario H-3) — 같은 프리팹 · 같은 시체 세트에 머티리얼만 바꿔 낀다. 살아 있는 적은 **대여마다 원본에서 다시** 건다(`EnemyView.ApplyMaterialSwaps` — 같은 프리팹 풀을 여러 종류가 나눠 쓴다), 시체 조각은 절단 순간 `CorpseView.RemapMaterials`로 걸고 `ResetState`에서 되돌린다(소멸 스왑 원복 뒤).
- **처치 때 칼을 떨어뜨린다**(`EnemyView.droppedWeapon`, docs/TutorialScenario H-5) — 첫 활성화 때 칼 사본(`WeaponDrop`, 동작 컴포넌트 제거)을 만들어 두고, 절단 순간(`SwapToCorpse`) 산 적이 풀로 가기 전에 사본을 지금 칼 자리에서 놓는다(직전 두 프레임 속도 + 중력 + 회전, 닫힌 식, 바닥에 닿으면 눕는다). 시체와 **같이 소멸**하고(`CorpseView.AddDissolveExtras`) 시체 반납 때 주인 밑으로 돌아간다. ⚠ 사본이 아직 바닥에 있는데 같은 적이 또 죽으면 그 처치는 칼을 안 떨어뜨린다. ⚠ 풀 루트가 꺼져 있어 사본은 **첫 대여 때** 만들어진다 — 곡 도중 보충 대여면 그 한 번이 히치다(지금은 자리 배치만 쓴다).
- 상세: `docs/CombatLegibility/` · 폐기된 무리 모델: `docs/EnemyCluster/`

### 11-7. 배회 상하체 분리 (EnemyUpperBody)
- **배회 중에는 상체를 클립 하나가 덮는다** — `Walk` 블렌드 트리의 클립들이 파지(한 손/두 손)가 달라 대각선 이동에서 어중간한 포즈가 섞이기 때문.
- **마스크 레이어 하나다** — `EnemyAnimator`의 `[1] Upper Body Layer`(Override, weight 0, `EnemyUpperBodyMask`) + `UpperIdle` 스테이트. 하체는 블렌드 트리, 상체는 Idle 클립 하나가 소유한다.
- **마스크는 body-part 토글만 쓴다**(현재 `LeftArm`·`RightArm`·`LeftFingers`·`RightFingers`). ⚠ 적과 플레이어는 본 이름 체계가 달라 transform path 마스크는 리그에 묶인다(`PlayerAvatarMask`는 path 기반이라 재사용 불가, 현재 미사용).
- **켜는 조건은 `walkingNow` 하나**다(새 판정을 만들면 어긋난다). **`Run`(결투 접근)에는 켜지 않는다** — 달리기 상체가 죽는다.
- **⚠ 공격·사망·리액션에서는 반드시 내린다** — 마스크가 덮으면 칼을 휘두르지 않는 그림이 된다. 조건은 `ApplyLocomotion`과 같은 식(`Windup || Dying || reactionUntil`)이며, 해제는 **두 곳**이다 — 진입 요청을 꺾는 `SetUpperBody`와, 이미 켜진 뒤 공격이 시작된 경우를 잡는 `TickUpperBody`.
- **⚠ 웨이트 보간은 `Update`에 있다(`TickWander` 안이 아니다)** — 배회가 끝나면 `TickWander`가 즉시 return해 웨이트가 1에 굳는다.
- 상체 클립은 `Samurai_Idle`/`Samurai_BlockIdle` 중 **배회 진입마다** 하나를 뽑는다(직전 것 회피). 교체는 `AnimatorOverrideController` placeholder 방식이다.
- 풀 반납(`ResetState`)에서 웨이트·목표·직전 인덱스를 되돌린다 — 안 하면 다음 대여가 상체가 굳은 채 나온다.
- 상세: `docs/EnemyUpperBody/`

### 11-8. 기습과 회피 (EnemyAmbushDodge · AmbushVisibility)
- **`DodgeDirector`**: 플레이어 애니메이션 **공백**에 적 하나가 끼어들어 찌르고, 플레이어가 회피 키(Space)로 피하는 사건의 유일 관리 지점. 자리는 `CharacterActionPlayer.OnIdleWindow`가 준다(도착 뒤 ~ 다음 액션 클립 시작 전). **판정 파이프라인에 개입하지 않는다** — 회피는 자기 시계로 판정한다.
- **⚠ 경고 시간은 상수다**(`minRingExposure` = `maxRingExposure` = **1.0초**).
  - **자격 검사가 안전장치다** — `RequiredLead = max(와인드업, minRingExposure)`이고 `PickClipWithin`이 그보다 리드가 짧은 클립을 거르므로, **발동한 기습은 반드시 리드 ≥ 노출**이다.
  - **⚠ `lead`는 창 길이가 아니다** — `now`부터 재므로 **대시 구간을 포함한다.** 공백에 요구되는 것은 **구르기뿐**이다(`minIdleWindow` = `dodgeWindow + rollMoveDuration + margin`).
  - 노출을 늘리면 빈도가 깎인다. 빈도를 붙잡는 유일한 장치는 `cooldown`(3초)이다.
- **후보 선정은 두 번 시도한다** — 사전 접근(`OnDuelScheduled`, 한 패턴 앞)과 늦은 선정(`HandleIdleWindow`).
  - **후보는 무대에 선 적 전부다**(`PickIdleAmbusher`가 `ring`을 본다).
  - **⚠ 묻는 것은 "먼가"가 아니라 "제때 닿는가"다**(`canReach` → `EnemyView.TravelTime`). 마감은 임팩트가 아니라 **클립 시작**(`impact − lateStageWindup`)이다.
  - **기습이 끝난 적은 제자리에 남는다**(`ReleaseAmbusher`는 예약만 푼다) — 다음 프레임에 `TickWander`가 자리를 다시 준다.
- **닷지 포인트는 화면 우하단에 고정된다**(`DodgePointView`) — 카메라를 모른다.
  - ⚠ 씬에서 `Canvas` **직속**이어야 하며, `PatternHandler`(1400x1400)의 자식으로 두면 패턴 영역 한가운데에 온다.
- **역할이 갈린다 — 아웃라인 = 누가·어디서 / 닷지 포인트 = 지금.** 기습자에게 아웃라인을 켠다(`EnemyView.SetHighlight`). 켜는 곳은 `Fire()`(= 텔레그래프 시작)이고 끄는 곳은 `Finish()`·`Abort()` **양쪽**이며 `ResetState`도 끈다(안 끄면 다음 대여가 빛나는 적으로 나온다).
  - 구현은 **레이어 스왑 하나**다 — URP `RenderObjects` 피처(`AmbushOutline` 레이어 → `AmbushOutlineMaterial`). 튜닝은 머티리얼 한 곳(`_OutlineColor`·`_OutlineWidth`)이다.
  - **⚠ 깊이 상태를 건드리면 안 된다.** `CelOutline`은 뒷면만(`Cull Front`) 그리는 셸 방식이라 `depthCompareFunction = Always`로 열면 **적 표면 전체가 칠해진다.**
- **소리는 `SoundManager.Play(SfxTrigger)`만 부른다**(`AmbushTelegraph`/`DodgeSuccess`/`DodgeFail` — 각각 `Fire()`·`Succeed()`·`Fail()`). ⚠ **클립이 아직 카탈로그에 미배선이라 지금은 무음**이다 — 넣으면 코드 변경 없이 난다.
- **⚠ 찌르러 서는 자리도 통로를 비켜야 한다**(`EnemyDirector.KeepOutOfDuelLane`). `PlaceAround`는 상대 방향을 안 보고, 기습자는 `hasPendingAttack`이라 매 프레임 이격이 **설계상 건너뛰므로** 서기 전에 피해야 한다. 미는 식은 `EnemyRing.SeparationPush` 그대로다.
  - **⚠ 연타(§2-1)에서 특히 오래 굳는다.** `RaiseIdleWindow`가 연타 타격(`HandleMashHit`, 입력이 모는 별개 경로)을 모델에 못 잡아 연타 구간을 통째로 공백으로 신고한다 — 이 오보는 남아 있다(연타 중 기습 빈도가 높은 것이 증상).
- **회피 착지점은 구르기 <b>시작</b> 시각에 비운다**(`EnemyDirector.ClearSpot` — 캡슐이 점으로 무너진 특수해) — 도착 후에 밀면 겹친 프레임이 이미 나온 뒤다. 착지점은 통로 **밖**이라 §11-2의 매 프레임 이격에 안 걸린다. `ScoreSpot`이 좌/우 중 빈 쪽을 고르지만 보장은 아니다. 기습자는 `hasPendingAttack`(`IsIdle` false)·사전 접근 중 `"이동 중"`으로 자동 제외된다.
- 상세: `docs/EnemyAmbushDodge/` · `docs/AmbushVisibility/` · 측정 기록과 폐기된 대안(예보·슬롯 저작): `docs/AmbushSlot/` · `docs/AmbushLookahead/`

### 11-9. 결투 거리 커브 (DuelDistanceCurve)
- **간격은 노드마다 든 시간 함수다** — `Pattern.nodeDuelCurves`(원소 i = 노드 i, 거리·높이 쌍, docs/DuelDistanceCurve/Plan_NodeDuelCurve). **키 시간 = 그 노드가 끝나는 시각 기준 상대초**(0 = 노드 입력 + `goodWindow` + `ImpactOffset`, 마지막 노드면 임팩트), 값 = **절대 간격 m**. 노드 i는 `(노드 i−1 끝, 노드 i 끝]`을 그리고(노드 0은 그 이전, 마지막은 꼬리까지), 빈 칸은 앞 노드 커브를 이어 쓰며, 경계 단차는 `DuelGap.NodeBlendDuration`(0.1초) 동안 잇는다(툴은 경고). **시계는 임팩트 기준 `rel`이고** `nodeEndRel[i] = 노드 i 입력 − 마지막 노드 입력`으로 노드 기준을 만든다 — `PatternQueuedInfo.NodeTimes` → `Reservation.nodeEndRel` → `DuelPlan.NodeEndRel`. 계산은 `Pattern/Core/DuelGap`(asmdef·테스트됨) 하나이고 런타임·짝 에디터·슬라이서가 **같은 함수**를 부른다(툴은 노드 간격 근사 — 미리보기 BPM, 슬라이서·점검은 `Pattern.ToolNodeGapSeconds` 0.5초). **커브가 전부 비면 상수 경로**(`defaultDuelGap` 1.5m + `duelDistanceOffset`). 동작 패널이 노드 클립의 Impact 프레임 칼날 리치 **추정값**을 보여 준다(`SlashPathAnalyzer.TryMeasureReach`, 런타임은 안 읽는다).
- **적은 고정, 플레이어만 움직인다.** 간격은 `enemy − player(t)`라는 **정의**다. 음수면 플레이어가 적을 **지나쳐 뒤로** 나가고 **회전은 안 건드린다**.
- **⚠ 결정타 재생 중 시각의 출처는 `CharacterActionPlayer.DuelCurveTime`이다** — `Time.time − impactTime`이면 히트스톱(`AttackSpeed = 0`인데 시계는 흐름)·`AttackSpeed` 압축·다중 히트스톱 예산(F만큼 일찍 시작)과 어긋난다. 재생 헤드(`clipConsumed`·`playSpeed`·`playingBaseSpeed`)에서 파생한다. 액션이 없으면 `NaN` → 구동 정지 = 홀드.
  - **결정타 이전(합 구간)은 두 번째 시계다**(`CharacterActionPlayer.PendingDuelCurveTime` = `(Time.time − pendingScheduleStart) − pendingAuthored`). 결정타가 시작하는 순간 두 시계가 같은 값(`−pendingAuthored`)이라 이음매가 없다. 고르는 곳은 `PlayerCombatMover.ResolveCurveTime` 하나다(주인 대조 → 재생 중이면 헤드, 예약만 있으면 이쪽, 아니면 `NaN`). ⚠ **연타는 뺀다**(§2-1). ⚠ 늦게 친 노드는 합 클립이 Impact까지 따라잡는 동안 거리와 몇 프레임 어긋난다(Impact에서 다시 맞는다). ⚠ `IsCurveDriving`(인수인계 보류)은 "재생 중인 결정타"만 묻는다. 합 구간에서 구르면 복귀가 **이동이 끝나는 시각의 커브 값**으로 간다(`ResumeBlend`). 상세: `docs/DuelDistanceCurve/Plan_ExchangeCurveDrive.md`
- **⚠ 커브가 음수로 끝나는 패턴은 그 교전이 끝날 때 결투 축이 뒤집힌다**(`Pattern.DuelCurveEndsBehind` → `EnemyDirector.ResolveReservation`) — 안 뒤집으면 다음 자리가 원래 앞에 잡혀 **플레이어가 적을 관통해 되돌아온다**(`playerShare` 1이라 어느 쪽에 설지는 축만이 정한다).
  - **⚠ 성패를 안 본다** — 조건은 "상대가 살아남았다 + 커브 끝이 음수"다(사슬 성공 포함). 처치면 `BuildDuelPlan`이 이미 `previousAxis`를 비운다.
  - **⚠ 비우는 게 아니라 뒤집는다** — 계획은 임팩트보다 이르게 잡히므로 비우면 관통 전 위치에서 축이 재파생된다. 뒤집으면 `DuelGap.ResolveAxis`가 관통 전/후 같은 답을 준다(테스트가 지키는 지점).
  - **⚠ `ResolveAxis`의 기존 가드(전이 상태에서 축 파생 방지)는 그대로 둔다** — 둘을 가르는 정보가 끝 키의 부호다.
  - 돌아서는 회전은 플레이어 `PlayerCombatMover.ApplyPlan`의 기존 회전, 적 `EnemyView.TickGaze`가 한다.
- **높이도 같은 커브 관용구다**(`NodeDuelCurve.height`, `DuelGap.HeightAt`) — 키 시간·구간 규칙이 간격 커브와 같고 값은 **지면 기준 절대 높이 m**다. 비우면 0(지면). 도약·낙하 참격이 이것으로 표현된다.
  - **⚠ 지면 Y를 구동 시작에 캐시한다**(`PlayerCombatMover.curveGroundY`) — 매 프레임 읽으면 높이가 누적된다.
  - **⚠ 높이를 `ResolveAxis`·`EndsBehind`에 섞지 않는다** — 그 둘은 **평면** 거리 판정이다.
  - **⚠ 구르기는 높이도 놓는다** — 안 놓으면 공중에 뜬 채로 구른다.
  - **⚠ `Attacker.Enemy`에서는 저작자 책임이다** — 적 칼은 예약 시점 자리를 겨냥하므로 임팩트에 플레이어가 공중이면 빗나간다. 도약이 크면 카메라 프레이밍(§7-2)의 전제(머리 높이 1.5)가 흔들린다.
- **⚠ 결정타 예약이 없는 공격 패턴(특별 처치가 아닌 키 베기 패턴 · 모든 콤보)은 세 번째 시계를 탄다** — `rel = Time.time − 임팩트 − 히트스톱 누적`(`PlayerCombatMover.UsesWorldClock`/`WorldCurveTime`, docs/PatternStudio A-2·A-3). 계획(`CurveRelToWorld`: 슬롯이 비면 `impact + rel`)·에디터 `t`와 같은 축이고, 마지막 노드 키 베기가 같은 임팩트에 정렬된다. 히트스톱 중에는 `CharacterActionPlayer.IsHitStopped` 프레임만큼 시계를 멈춘다. 꼬리도 인수인계 보류(`IsCurveDriving`) 대상이다. 마지막 키 베기의 칼 닿는 순간은 `EarliestCutTime` 바닥이다.
- **커브가 없으면 간격은 `EnemyDirector.defaultDuelGap`(1.5m) + `duelDistanceOffset`**이다. 툴 프리뷰도 `DefaultDuelGap`을 읽는다(씬이 없으면 1.5).
- **교전 배치의 원점은 임팩트 순간 플레이어 자리**(`EnemyPosition − Axis × DuelGapAt(0)`)다 — `EngageSlots`의 정의이자 에디터 패드의 원점.
- **구동 구간 = 도착 이후 ~ 커브 끝**(합 구간 포함, 연타 제외). ⚠ 임팩트 이후 꼬리는 다음 교전 출발 상한(§11-2 `minTravelWindow`)에 잘릴 수 있다 — 관통 도중이어도 자른다. 도착 목표 간격이 커브 첫 키 값이고 도착 마감이 첫 키 시각 이전이라(`BuildDuelPlan`) 이음매가 연속이고, 구간 밖은 `AnimationCurve`의 기본 Clamp가 **끝 키 값으로 홀드**한다. 채보의 창 길이와는 무관하다.
- **위치의 주인 순서**: `rolling`(구르기) > **커브 구동** > 수렴 이동. 구르기는 진입 시 커브 구동을 놓는다.
- **⚠ `Attacker.Enemy`에서는 저작자 책임이다** — 임팩트 시점 간격이 저작값과 다르면 적 칼이 빗나간다. 툴 프리뷰가 그 어긋남을 보여 준다.
- 저작: `Pattern Studio › 3 동작`(타임라인 `t`와 같은 축) — 기준 거리는 씬 `EnemyDirector.DefaultDuelGap`(씬이 없으면 1.5)에서 읽고, **프리뷰는 런타임과 같이 플레이어를 움직인다**(적은 임팩트 자리 고정). 가이드: `docs/!Guides/Guide_CharacterActionTrim.md` / 상세: `docs/DuelDistanceCurve/`

### 11-10. 상호 공격 — 실패하면 플레이어가 맞는 `Attacker.Player` 패턴 (PatternCounter)
- **`Attacker.Player` 패턴에 `enemyAttack` 클립이 배선돼 있으면 적이 견제 대신 진짜 공격을 같이 휘두른다.** 두 칼이 같은 시각(`Deadline + ImpactOffset`)을 겨누고, **실패하면 `OnPlayerHit`이 난다** — §6의 "`Attacker.Player`면 피격 없음"의 **유일한 예외**다.
- **`Pattern.CountersOnFail`은 게터다** — 클립 유무가 곧 의도다(별도 bool 없음).
- **⚠ 반격이 아니라 상호 공격이다.** 첫 미스에 배정하면 임팩트까지 `goodWindow`(0.1초)뿐이다. **견제와 같은 구간**(`BindReservation` ~ 임팩트)에 놓는다.
- **성공 경로**: `ResolveReservation`이 성공+`Attacker.Player`에 `Pattern.EnemyHit`을 `impactTime − ReactionLead`에 예약해 적의 공격 클립을 자기 임팩트 직전에 끊는다. `killOnSuccess`면 `EnemyDeath`가 끊는다.
- **⚠ 실패 경로에서 적은 아무 반응도 하면 안 된다.** `EnemyView.Resolve`는 실패에서 **반드시** parry/evade로 크로스페이드하는데 적 칼이 닿기 직전 프레임에 회피 모션으로 튄다. `keepAttackClip`이 그 크로스페이드만 건너뛴다.
  - **⚠ 그래도 `Resolve`를 불러야 한다** — `Windup`을 빠져나오는 경로가 `Resolve`·`MarkDying`뿐이라 건너뛰면 **적이 영구히 갇힌다**. 대신 `reactionUntil`을 걸어 로코모션·상체 마스크가 따라베기 잔여를 못 덮게 한다.
  - **⚠ 아직 시작 안 한 공격 예약은 살려 둔다**(`attackStillPending`) — 지우면 적이 안 휘두른 채 플레이어만 맞는다.
  - **⚠ 넉백은 0이다** — 물러나면 자기 칼이 안 닿는다. 사슬 중간 성공과 근거가 반대라 분기를 따로 둔다.
  - **⚠ `OnEnemyReacted`는 `Evade`로 보낸다** — 적은 막은 게 아니라 벴다(§7-4).
- **⚠ 견제의 `minFeintWindow` 가드를 물려받지 않는다** — 안 걸면 실패해도 안 맞는다. 창이 짧으면 `AssignAttack`이 남은 시간으로 배속을 재계산한다.
- `OnPlayerHit` 하나에 체력 감소와 `PatternMiss` 카메라 큐가 매달려 있다(§7-6).
- 저작: `Pattern Studio › 3 동작`의 **적 보조 슬롯 → `Attack`**(ImpactTime을 플레이어와 같은 `t = 0`에 찍는다) · `Pattern Studio › 6 채보 배치`의 **`상호 공격 · 실패 시 피격`** 배지.
- 상세: `docs/PatternCounter/`

### 11-11. 균열 등장 (EnemySpawnWarp)
- **적은 씬의 균열에서 태어나, 균열에 붙은 채 길게 늘어난 줄로 자기 자리까지 끌려 나온다.** 도착하면 그 줄이 몸으로 빨려 들어가며 원형이 된다. **연출 전용**이고, 배선이 비면 화면 밖 스폰으로 돌아간다.
- **균열 목록은 `EnemyDirector.riftPoints`가 든다** — `RiftController`는 순수 연출이다. 자리에서 **가장 가까운** 균열이 등장 지점이고, **꺼진 균열은 후보에서 빠진다**(`Encounter`가 `SetActive`로 끈다).
- **⚠ 이 경로에서는 절두체 판정을 안 쓴다** — 보이는 것이 목적이다. 균열이 없을 때만 화면 밖 스폰(`EnemyRing.PickSpawnNearCluster` + `spawnMaxOffset`)이 남는다.
- **⚠ 길이는 상수가 아니라 균열까지의 실제 거리다** — `scan = 1`인 정점이 정확히 균열에 앉아야 줄이 균열에 붙어 있다.
- **⚠ 공간 변환은 렌더러마다 한다** — 정점은 그 렌더러의 오브젝트 공간에 있고 모델 자식은 FBX 보정으로 돌아가 있다(현재 적: X축 270도). 루트 기준이면 몸이 통째로 밀릴 뿐이다. 길이도 같은 변환(`InverseTransformVector`)을 탄다.
- **⚠ 몸 길이를 바운즈나 쉬는 포즈로 재면 줄이 끊긴다.** `BakeMesh(useScale: false)`로 **지금 포즈**를 굽고 정점 투영의 최소·최대로 잰다. 작업용 `Mesh`·`List`는 정적으로 재사용해 **스폰마다 할당이 0**이다(§5).
- **구간이 둘이다 — 이동과 수축.** 이동(`spawnWarpDuration`, 기본 1초) 동안 꼬리가 균열에 앉은 채 줄이 길어지고, 도착 뒤 수축(`spawnRetractDuration`, 기본 0.35초)에서 길이가 0으로 줄며 스캔 띠가 꼬리에서 머리로 쓸려 온다. **⚠ 도착과 동시에 놓으면 줄이 끊기는 것으로 보인다.**
- **연출 중인 적은 아무 일도 맡지 않는다.** `EnemyView.BusyReasonBy`의 `"등장 연출 중"`으로 배회·기습 후보·매 프레임 이격이 빠진다. **상대 배정(`TakeNearestTarget`)만 따로 막는다**(좁은 술어 `HasPendingAction`이 이동 중을 안 막아서 — 안 막으면 늘어난 몸에 칼이 닿는다). ⚠ 후보가 0일 때의 폴백은 그대로 둔다.
- **소멸(§11-3 `Dissolve`)의 시간축을 뒤집은 쌍둥이다.** `DissolveSwap` 인스턴스를 **같이 쓴다** — 스왑·원복·풀 반납(`ResetState`)이 따라온다. ⚠ 평소 툰 머티리얼에는 `_Warp`가 없다 — 갈아끼우는 단계가 있어야 보인다.
- **⚠ 프리웜은 `PrepareStage`와 떼어 낼 수 있어야 한다**(`EnemyDirector.PrewarmStage`) — 등장을 늦추는 연출에서 `PrepareStage`를 늦추면 `Instantiate`가 판정 직전에 온다(§5). ⚠ `PrefabPool.Prewarm`은 **멱등이 아니라서** `prewarmed` 가드가 있다.
- 튜닝은 `EnemySpawnWarpMaterial` 한 곳(`_EdgeColor`·`_EdgeWidth`)과 디렉터의 시간 노브 둘뿐이다. ⚠ `_WarpStretch`·`_WarpSpan`·`_WarpAxisOS`·`_WarpCenterOS`는 **런타임이 채운다** — 인스펙터 값은 툴 미리보기용이다.
- 상세: `docs/EnemySpawnWarp/`

### 11-12. 적 체력 — 처치는 체력 0, 남으면 잔여 패턴 (EnemyHealth)
- **⚠ (docs/KeySlashCombat) 체력 단위는 대미지다** — 사슬 HP = 공격 노트 수 × `matchDamage`(2), 정타 −2 · 변칙타 −1(`offKeyDamage`). 끼울 잔여 노트 = `ceil(남은 HP / matchDamage)`. 아래의 "한 타 = 1"은 이 단위로 읽는다. 값은 `EnemyDirector.MatchDamage` 하나에서 읽는다(`ChartPlayer`가 복제하지 않는다).
- **패리 반격은 보너스로 깎는다**(docs/InputVariety D7) — 방어 노드를 정타 + Perfect로 치면 `parryDamage`(2)가 반격 프레임에 깎인다(`SpendHealth(…, parry: true)`, 방어 패턴이어도). 체력 공식에는 없다 — 깎은 만큼 변칙타 손실이 메워져 잔여가 준다. **⚠ 체력 바닥 1**: 처치 엔트리(`killOnSuccess`)의 마지막 노드가 아니면 `owed`가 1 아래로 안 내려간다(`KillsNow`가 `owed == 0`만 봐서, 보너스로 일찍 0이 되면 마지막 노드를 놓쳐도 죽는다). 패리가 없으면 0은 대개 그 노드에서만 온다 — 예외는 노트가 남는 잔여 패턴(마지막 노드를 놓치면 예전엔 처치, 이제는 잔여 한 번 더, docs/InputVariety QA BUG-2).
- **방어 노드의 적 공격은 예정 시각에 출발한다**(docs/InputVariety D5, `TickGuardAttacks`) — 노드 키의 적 클립(`GuardEnemyClip`)을 `노드 시각 − 리드`에 교전 상대 전원이 튼다(임팩트 = 노드 예정 시각, 리드 > 남은 시간이면 앞을 감는다, 커서 `Reservation.nextGuardNode`). 입력은 적 공격을 시작하지 않는다 — 입력 경로(`PlayKeyReaction`)와 적 합 신호는 그 노드를 건너뛰고, 패리만 튕겨나며 맞는 동작(`ParryHitClipOf`)을 반격 프레임에 건다. 마지막 노드 패리는 완료 확정이 `EnemyView.Resolve(…, parriedHit)`로 건다(막힌 칼을 끝까지 휘두르는 대신).
- **체력 = 사슬의 공격 노트 합**(연타 = 목표 타수, 방어 = 0). `ChartPlayer.BuildCursors`가 사슬 첫머리 엔트리에 찍고(`EnemyCue.chainHealth`, `[NonSerialized]`) `EnemyDirector.BindReservation`이 그 엔트리를 배정할 때 **통째로 잡는다** — 엔트리마다 더하면 바가 사슬 도중에 다시 차오른다.
- **Good/Perfect 한 타마다 1 감소**(`OnNodeJudged` · 연타는 `OnMashHit.Scored`). 지금 판정 대상 예약의 템플릿과 같을 때만, 0에서 멈춘다. **Miss는 안 깎는다.**
- **처치 엔트리에서 체력 0이면 처치**다 — ⚠ `AllCorrect`를 안 본다. 방어 처치 엔트리는 체력 0 && 성공. **체력을 안 잡은 교전**(튜토리얼 드릴·디버그)은 성공 여부로 처치한다.
- **남으면 잔여 패턴을 끼워 넣는다**(§16). `ChartPlayer.InsertResidual`: `ResidualSplit`(잔여 1은 2로 올림, 마지막 조각이 1이 되지 않게) → 그 채보에 쓰인 템플릿 중 공격·비연타·비상호공격·교전 인원 같음에서 무작위 → `chartOffset += 박 격자로 올린 묶음 길이`(뒤따르는 엔트리 간격 보존) → 이미 큐에 오른 다음 엔트리는 다음 `Update`에서 취소돼 뒤로 되돌아간다. 끼운 엔트리는 체력을 새로 잡지 않고(`isResidual`) 채점·실루엣 카운트에서 빠진다. Linear는 끼우지 않고 사슬 끝에서 접는다(`SetCarryResidual`).
  - **⚠ 체력은 완료 이전(노드 판정)에 확정된다** — 같은 완료 이벤트를 읽는 `ChartPlayer`·`EnemyDirector`·`FinaleSilhouetteDirector`가 구독 순서와 무관하다. 처치 뒤에도 추적 플래그를 안 내린다(0으로 남아 "체력으로 끝났다"를 말한다).
- **체력 바**(`EnemyHealthBarView`, 씬에 하나, 프리팹 `03. Prefabs/UI/EnemyHealthBar`): 적 머리 위 **월드 공간 UI** — 배경 검정 · 받은 피해 빨강 · 남은 체력 초록. 성공한 타의 피해는 **그 박의 동작이 끝날 때** 보인다 — 합 노드는 플레이어 합 클립의 박 길이 뒤(임팩트 상한), 합이 없거나 마지막 노드면 임팩트, 연타는 즉시. 초록은 `healthLerpDuration`(0.2초)로 보간해 준다. **⚠ 늦추는 것은 표시뿐이다** — 논리 체력(`owed`)은 판정 순간에 깎인다. 표시 이벤트는 `EnemyDirector`의 FIFO 큐가 순서를 지킨 채 미룬다(`Set`·`Carry`가 미룬 `Hit`을 앞지르면 안 된다, docs/DeferredHealthBar). **0이 되면 빨강을 즉시** 걷고, **잔여가 남으면 다음 패턴이 시작하기 전에** 걷는다 — 둘 다 `drainDuration`(0.15초).
  - **⚠ 루트 Canvas에 넣지 않는다**(월드에 산다, §7-5). 채우기는 `anchorMax.x`다 — 스프라이트 없는 `Image`는 Filled가 안 된다. 빌보드는 카메라 회전 **복사**.
  - **⚠ 처치 확정과 다음 상대의 체력 설정이 같은 프레임이다** — 죽는 적이 갈라질 때(`OnEnemyBurst`)까지 새 상대를 미룬다. 마무리 실루엣 중에는 `CanvasGroup` 알파로 감춘다(끄면 구독이 풀린다).
- 상세: `docs/EnemyHealth/` · 결정 기록: `docs/DuelStandoff/Decisions_DuelStandoff.md`
