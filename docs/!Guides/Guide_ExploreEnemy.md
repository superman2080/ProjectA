# 가이드 — 탐색의 적 · 체크포인트 배치 (ExploreCombat)

탐색 씬에서 적과 그 자리에서 싸우게 하는 방법. 설계: `docs/ExploreCombat/`.

## 0. 씬 구성 (한 번)

1. 탐색 씬에 `ExploreSceneBootstrap`(기존)이 있고 `combatRigScene = CombatRig`인지 확인한다. 씬이 열리면 `CombatRig.unity`(플레이어 · 전투 일습 · 카메라)가 가산으로 올라온다.
   - ⚠ 탐색 씬에는 **플레이어 · `InputHandler` · `EventSystem` · Main Camera · 탐색 vcam을 두지 않는다**(리그에 있다).
2. `ExploreSceneDirector`를 하나 놓고 부트스트랩의 `exploreSceneDirector`에 꽂는다. 적·체크포인트 목록은 비워 두면 씬에서 찾는다.
3. 탐색 BGM: `MusicPlayer`(기존)에 클립 · **BPM** · **beatOffset**(첫 박까지의 초)을 정확히 넣는다. 전투가 이 곡의 박에 패턴을 놓는다. 곡 길이가 박의 정수배가 아니면 경고가 뜬다(루프마다 격자가 밀린다).

## 1. 적 프로필 (`ExploreEnemyProfile`)

`Create › KatanaRush › Explore Enemy Profile` — 같은 종류의 적이 공유하는 전투 내용. 위치: `Assets/04. Datas/ExploreEnemies/`.

| 필드 | 뜻 |
|---|---|
| `definition` | 겉모습 · 사망 절단 세트(스테이지 적과 같은 `EnemyDefinition`) |
| `attackPatterns` | 플레이어 공격 패턴(`Attacker.Player`, 연타 금지). 이 순서로 나온다. **노트 합 × 2 = 체력** |
| `enemyAttackPatterns` | 적 공격 패턴(`Attacker.Enemy`, 막기). 적 선공의 첫 패턴 · Perfect가 아닐 때 끼어드는 패턴. 차례로 돈다 |
| `nodeGapBeats` | 노드 간격(박) |
| `patternGapBeats` | 패턴 사이 최소 간격(박) |
| `leadSeconds` | 다음 패턴 첫 노드까지 최소 여유(초, ≥ 0.5) |

**진행 규칙**: 공격 패턴을 전부 Perfect 정타 → 바로 다음 공격. 아니면 적 공격 하나 → 다음 공격. 공격을 다 썼는데 체력이 남으면 잔여 패턴(공격 패턴 중 맞는 크기).

## 2. 적 배치 (`ExploreEnemy`)

빈 오브젝트에 `ExploreEnemy`를 붙이고 바라보는 방향으로 돌린다. 시작하면 프로필의 적 프리팹이 자식으로 선다.

| 필드 | 뜻 |
|---|---|
| `enemyId` | **씬 안에서 고유**. 처치 기록의 키(비거나 중복이면 에러) |
| `behaviour` | `Stationary`(제자리) / `Patrol`(순찰) |
| `patrolPoints` · `patrolSpeed` · `patrolWait` | 순찰 지점(차례로 돌고 처음으로) |
| `viewAngle` · `viewDistance` | 시야. 플레이어가 들어오면 **적 선공** |
| `attackRange` | 시야 밖에서 이 안에 들어오면 적 몸에 **개시 링**이 뜬다 — 그 키를 누르면 플레이어 선공 |
| `combatZoneRadius` | 교전 원의 반경(중심 = 교전이 시작된 순간 적 자리) |

기즈모(선택 시): 빨강 = 시야 · 노랑 = 사거리 · 파랑 = 전투 구역 · 초록 = 순찰 경로.

⚠ **전투 구역 원 안은 평평하고 비어 있어야 한다** — 전투 이동은 물리를 안 본다(벽을 뚫고 경사를 못 탄다). 골목이면 반경을 줄인다.

교전 중 다른 적의 시야에 들어가면 그 적이 대기열에 올라 원 가장자리에서 기다리고, 지금 적이 죽으면 곧바로 이어서 싸운다(적 선공). 기다리는 적은 기존 기습(Space 회피)을 할 수 있다.

## 3. 체크포인트 (`ExploreCheckpoint`)

트리거 콜라이더 + `ExploreCheckpoint`. `index`는 **진행 순서**(앞쪽일수록 크다). `respawnPoint`를 비우면 그 자리에서 다시 시작한다.

| 사건 | 목숨 회복 | 씬의 적 전부 재생성 |
|---|---|---|
| 다음 체크포인트에 처음 도달 | O | X |
| 같은 체크포인트 재방문 · 이전 체크포인트로 되돌아감 | O | O |
| 사망 → 마지막(가장 앞) 체크포인트에서 재시작 | O | O |

처치한 적과 도달 체크포인트는 스토리 스테이지를 다녀와도 유지된다(`GameSession`, 게임을 끄면 사라진다).

## 4. 탐색 전투에 없는 것

점수 · 콤보 · 콤보 포스트FX · 마무리 실루엣. 목숨 HUD(`PlayerHealthBarView`, 임시 Scrollbar)는 리그에 있다.
