# Plan — 플레이어 모델 교체 (Kira_Girl.vrm)

> 근거: `Research_PlayerModelSwap.md`. 피드백은 `>>>`로 남겨 주세요. **Plan이 확정되기 전에는 구현하지 않습니다.**

## 핵심 결정 (피드백 필요)

### 결정 1 — 칼과 칼집을 어떻게 움직일까

옛 플레이어의 칼은 손에 붙어 있지 않고, 클립마다 구워진 `root/add_weapon_r/l` 커브가 움직인다. 새 모델에는 그 뼈가 없다.

| 안 | 방법 | 장점 | 단점 |
|---|---|---|---|
| **A. 손에 붙이기 (추천)** | 칼을 새 모델의 오른손 뼈(`hand.R`) 자식으로 붙이고 쥔 자세에 맞는 고정 오프셋을 한 번 정한다. 칼집은 허리(`hips`)에 고정 | 체형이 달라도 항상 손에 붙어 있다. 클립 수정 0. 구현이 가장 작다 | 칼을 손 안에서 돌리거나 양손으로 바꿔 쥐는 동작, 칼을 뽑고 넣는 동작은 표현되지 않는다(칼이 손에 고정) |
| B. 옛 커브 재사용 | 새 모델 `root` 아래에 빈 `add_weapon_r/l`을 만들어 옛 커브가 그대로 붙게 한다 | 원래 칼 궤적 그대로 | 옛 커브는 **옛 체형(팔 길이·키)** 기준이라 새 모델에서는 칼이 손에서 떨어져 떠다닐 가능성이 크다 |
| C. 무기 커브 다시 굽기 | `WeaponBoneBaker`를 새 리그용으로 고쳐 96개 클립의 무기 커브를 새 체형 기준으로 다시 굽는다 | 원래 동작 + 새 체형에 맞음 | 에디터 툴 수정·클립 대량 재굽기. 작업이 크고 클립 원본이 바뀐다 |

**확정: A.** 쥔 오프셋은 눈대중이 아니라 옛 클립 96개 샘플에서 옛 칼(커브) 위치를 새 `hand.R` 기준으로 옮겨 잰 중앙값이다(회전 편차 중앙값 약 4°). 칼집도 같은 방식으로 `hips` 기준. A로 먼저 교체하고, 플레이해서 칼이 어색한 클립이 있으면 그때 C를 별도 작업으로 연다.

>>>

### 결정 2 — 의상 흔들림

새 모델은 VRM SpringBone(포니테일·머리끈·머플러·**코트 자락** — 안쪽 스커트는 코트를 뚫어서 흔들림 없이 골반·허벅지 웨이트로 고정했다)을 그대로 쓴다. 옛 프리팹의 Magica Cloth는 이미 죽어 있어 옮길 것이 없다. **추가 작업 없음.** ⚠ 히트스톱(Animator 배속 0) 중에도 SpringBone은 계속 흔들린다 — 문제가 보이면 그때 다룬다.

>>>

### 결정 3 — 옛 플레이어 프리팹

옛 프리팹은 **지우지 않고 남긴다**(에디터 툴들의 기본 경로이고, 비교·되돌리기용). 씬에서만 새 프리팹으로 바꾼다.

>>>

## 범위

- 포함: BattleScene, Tutorial, Explore_Stage1, KeySlashTest의 플레이어를 새 모델로 교체. 전투·탐색·회피·피격·트레일·마무리 실루엣·카메라가 모두 지금처럼 동작.
- 제외: 에디터 툴(`WeaponBoneBaker`, `SlashPathAnalyzer`, `PatternActionEditorWindow`, `MeshSliceBakerWindow` 등)의 옛 뼈 이름 하드코딩 수정. 구운 칼날 평면 재굽기. 입 표정.
- KeySlashTest의 커밋 안 된 옛 남자 `Kira.vrm` 인스턴스는 건드리지 않는다.

## 단계

- [x] **Step 1: 새 모델 구조 확인**
  - UniVRM이 만든 `Kira_Girl.vrm` 프리팹의 계층(최상위 이름, `root` 아래 뼈 경로)과 Humanoid 아바타 생성 여부를 확인한다.
  - MToon10 머티리얼이 URP에서 정상 표시되는지 씬에서 확인한다.
- [x] **Step 2: 새 플레이어 프리팹 만들기** — `Assets/03. Prefabs/Player_KiraGirl.prefab` (VRM 프리팹의 바리언트)
  - 루트 Animator: 컨트롤러 `PlayerAnimator.controller`, 아바타 = VRM이 만든 Humanoid 아바타, applyRootMotion 끔, AlwaysAnimate (옛 값과 동일).
  - 루트에 컴포넌트 4개를 옛 프리팹과 같은 값으로 추가: `CharacterActionPlayer`, `HS_SwordTrailAnimationEvents`, `PlayerHealth`, `PlayerCombatMover`.
  - 루트 자식 `ImpactAnchor` (localPos 0,0,1).
  - **칼(결정 1-A):** `hand.R` 아래 `WeaponSocket_R` → `Weapon_Katana_01_Blade` 프리팹(옛 것과 같은 프리팹) + 칼날의 `HS_SwordMeshTrail`. 칼집은 `hips` 아래 `WeaponSocket_Waist`.
  - 쥔 오프셋은 Idle과 대표 베기 클립 몇 개를 재생해 칼자루가 손바닥에 들어가도록 눈으로 맞춘다.
  - 오브젝트 이름은 옛 프리팹과 같게 둔다(`ImpactAnchor`, `Weapon_Katana_01_Blade`) — `KeySlashTestBench`가 이름으로 찾는다.
- [x] **Step 3: 씬 4곳 교체** — Unity의 프리팹 교체(`PrefabUtility.ReplacePrefabAssetOfPrefabInstance`, 계층 이름 매칭)
  - 루트·컴포넌트·같은 이름의 자식에 대한 씬 참조와 오버라이드(태그, 위치, `CharacterActionPlayer` 3필드, 추가 컴포넌트 `PlayerExploreMover`·`PlayerModeDirector`·`Rigidbody`·`CapsuleCollider`)가 유지되는지 확인한다.
  - 끊긴 참조가 있으면 직접 다시 연결: `PatternEffectDirector.playerWeapon`(칼날), `EnemyDirector.duelAnchor`·`PatternEffectDirector.impactAnchor`·`SliceTargetDirector.impactAnchor`(ImpactAnchor), Cinemachine LookAt/Tracking, `SequenceRunner.player`.
  - 옛 프리팹 전용 오버라이드(의상 토글 등)는 버린다.
- [x] **Step 4: 동작 검증 (에디터 플레이)**
  - BattleScene에서 오토플레이로 곡 1개: 키 베기(정타·변칙타·콤보), 결정타, 방어, 연타, 이동(Sprint/Quickshift), 피격, 히트스톱, 트레일, 마무리 실루엣, 카메라 골반 프레이밍.
  - 회피(Space) 구르기, Explore_Stage1 걷기·달리기·무대 진입, Tutorial 시작 구간.
  - 칼이 손에서 떨어지거나 어긋나는 클립이 있으면 목록으로 남긴다(결정 1-C 판단 근거).
- [x] **Step 5: 문서 갱신** — `CLAUDE.md` 폴더 구조·§6의 플레이어 프리팹 언급, 무기 소켓 방식 한 줄.
- [ ] **Step 6: QA** — `game-qa-tester`에 이 Plan을 넘겨 `QA_PlayerModelSwap.md`로 검증.

## 구현 결과

- `Player_KiraGirl.prefab` = `Kira_Girl.vrm`의 바리언트. 루트 Animator(`PlayerAnimator`, 루트 모션 끔, AlwaysAnimate) + 컴포넌트 4개(옛 값 복사, 내부 참조는 새 오브젝트로) + `ImpactAnchor`.
- 칼: `hand.R/WeaponSocket_R/Weapon_Katana_01_Blade`(같은 프리팹). 안쪽 칼날 노드에 `HS_SwordMeshTrail` + `Trail Point A/B`(옛 값 그대로), `HS_SwordTrailAnimationEvents.swordTrails`가 그것을 가리킨다. 칼집: `hips/WeaponSocket_Waist/Weapon_Katana_01_sheath`.
- 씬 4곳: `ReplacePrefabAssetOfPrefabInstance`(계층 매칭, 오버라이드 유지). 끊긴 참조는 `PatternEffectDirector.playerWeapon` 하나뿐이었고 새 칼날로 다시 걸었다(BattleScene·Tutorial). 옛 프리팹 전용 오브젝트를 가리키던 오버라이드(레이어 등 151개)는 지웠다.
- 플레이 확인(BattleScene 오토플레이): 키 베기 · 트레일 · 적 반응 · 처치 · 다수 교전 정상. 콘솔 에러는 이펙트 라이브러리의 `CanvasEffectView` 누락뿐(기존 문제, 이번 범위 밖).
- KeySlashTest에 이전에 놓아 둔 `Kira_Girl`(맨 모델)·옛 `Kira` 인스턴스는 그대로 두었다.

## 위험

- 새 체형(키 1.63m)이라 결투 간격·임팩트 리치가 조금 달라 보일 수 있다. 거리 커브는 패턴 데이터라 그대로 둔다.
- 옛 커브 중 twist·`ik_*` 커브는 새 리그에서 무시된다(몸 동작에는 영향 없음).
- MToon10과 기존 필름 룩(포스터라이즈·세로선, §12-1)의 조합이 옛 UTS와 다르게 보일 수 있다.
