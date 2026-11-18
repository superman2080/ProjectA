# Research — 플레이어 모델 교체 (Kira_Girl.vrm)

> 목표: Charakuru로 만든 `Assets/06. Models/Kira_Girl/Kira_Girl.vrm`(VRM 1.0, UniVRM 0.131.4로 임포트)을 플레이어 캐릭터로 쓰고, 현재 플레이어가 하는 동작을 전부 똑같이 하게 한다.
> 이 문서는 현재 상태 조사다. 방법은 Plan에서 정한다.

## 1. 현재 플레이어 프리팹

`Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab` (guid `a7b5e91c…`)

- **바리언트가 아니다.** FBX 뼈대를 펼쳐서 만든 일반 프리팹이다.
  - 메시: `CombatGirlsCharacterPack/School_Katana_Girl/Models/School_Katana_FullBody.fbx` — Humanoid(`animationType: 3`), 아바타는 `Humanoid_Bot/Models/Humanoid_F.fbx`에서 복사.
- **루트 컴포넌트:** Transform, Animator(`05. Animations/Animator/PlayerAnimator.controller`, applyRootMotion 0, AlwaysAnimate), MonoBehaviour 4개.

  | 컴포넌트 | 비고 |
  |---|---|
  | `CharacterActionPlayer` | `handler`·`enemyDirector`·`hitStopDirector`는 프리팹에서 null, 씬에서 채움. `keySlashSet`·`hitClips`·idle/quickshift 클립 보유 |
  | `Hovl.HS_SwordTrailAnimationEvents` | `swordTrails` → 칼날의 트레일 |
  | `PlayerHealth` | `actionPlayer`, `maxHealth` 5. 모델과 무관 |
  | `PlayerCombatMover` | 결투 이동·회전 |

- **뼈 이름은 UE4식**이다: `root/pelvis/spine_01..03/neck_01/head`, `clavicle_*/upperarm_*/lowerarm_*/hand_*`, `thigh/calf/foot`, twist 뼈, `ik_*`.
- **무기:**
  - `root/add_weapon_r`에 `Weapon_Katana_01_Blade`가 붙고(활성), `root/add_weapon_l`에 칼집 `Weapon_Katana_01_sheath`가 붙는다.
  - ⚠ **`add_weapon_r/l`은 손의 자식이 아니라 `root`의 직속 자식이다.** 칼은 손에 붙어 다니는 게 아니라 **애니메이션 클립의 Generic 커브가 따로 움직인다**(아래 §3).
  - 칼날 안쪽 노드에 `HS_SwordMeshTrail`(pointA/B = 칼날 프리팹 안의 `Trail Point A/B`).
- **`ImpactAnchor`**: 루트 직속 자식, localPos (0,0,1). 결투 앵커이자 임팩트 앵커.
- **Magica Cloth는 사실상 죽어 있다.** 오브젝트만 있고 컴포넌트가 없으며 패키지도 manifest에 없다.
- 레이어는 전부 0, 머티리얼은 UTS(Unity Toon Shader).

## 2. 씬 배선

| 씬 | 인스턴스 | 오버라이드·추가 컴포넌트 | 플레이어를 참조하는 씬 오브젝트 |
|---|---|---|---|
| BattleScene / Tutorial | 1개 | 태그 `Player`, `CharacterActionPlayer`의 3필드, **추가:** `PlayerExploreMover`, `PlayerModeDirector` | 루트: `PatternEffectDirector.playerRoot`, `FinaleSilhouetteDirector.playerRoot`, Cinemachine LookAt(4곳), Tutorial의 `SequenceRunner.player` / `CharacterActionPlayer`: `CameraDirector`, `HitStopDirector`, `EnemyDirector`, `DodgeDirector`, `PlayerExploreMover`, `TutorialDirector` / `PlayerCombatMover`: `DodgeDirector`, `PlayerModeDirector` / `PlayerHealth`: `BattleSceneBootstrap` / **`ImpactAnchor`**: `EnemyDirector.duelAnchor`, `PatternEffectDirector.impactAnchor`, `SliceTargetDirector.impactAnchor` / **칼날**: `PatternEffectDirector.playerWeapon` |
| Explore_Stage1 | 1개 | 위치, 의상 토글, **추가:** `PlayerModeDirector`, `PlayerExploreMover`, `Rigidbody`, `CapsuleCollider` | 루트: `ExploreSceneBootstrap.player`, `EncounterDirector.player`, Cinemachine |
| KeySlashTest | 1개 | 이름·위치 | `KeySlashTestBench.player`. ⚠ 벤치가 `ImpactAnchor`와 칼날을 **이름으로** 찾는다(`KeySlashTestBench.cs:82,120-135`) |

- `EnemyDirector.PlayerPosition`은 `duelAnchor.parent`(= 플레이어 루트)다(`EnemyDirector.cs:813`).
- KeySlashTest에는 예전 남자 모델 `06. Models/Kira/Kira.vrm` 인스턴스와 `SpringCenterLag`가 커밋되지 않은 채 있다.

## 3. 애니메이터·클립

- `PlayerAnimator.controller`: Layer 0 "Running Layer"(Katana_Idle 기본, Sprint, Quickshift), Layer 1 "Attack Layer"(Release, Attack_A, Attack_B). **두 레이어 모두 마스크 없음.** 클립은 런타임에 `AnimatorOverrideController`로 갈아 끼운다(`CharacterActionPlayer.cs:463`).
- **클립 220개 중 217개가 Humanoid**(나머지 3개는 Generic 자리표시자). FBX 원본도 Humanoid다. → **몸 동작은 새 Humanoid 아바타로 그대로 리타깃된다.**
- ⚠ **그러나 클립에는 옛 뼈 경로의 Generic 커브가 함께 들어 있다:** `root/add_weapon_r`(96개 파일, 1090커브), `root/add_weapon_l`(1078), `root/pelvis/Weapon_Waist`, twist·`ik_*`. **칼과 칼집은 이 커브로만 움직인다.** 새 리그에는 이 경로가 없어 바인딩되지 않는다.
- **애니메이션 이벤트:** 25개 클립에 `StartSwordTrail`/`StopSwordTrail`. 받는 쪽은 Animator 오브젝트의 `HS_SwordTrailAnimationEvents`. 코드도 같은 메시지를 `animator.SendMessage`로 보낸다(`CharacterActionPlayer.cs:1725-1731`).

## 4. 뼈 이름·경로·아바타에 묶인 코드

**런타임**
- `CameraDirector.cs:959` — `GetBoneTransform(Hips)`(Humanoid면 이름 무관).
- `PatternEffectDirector.cs:41,177`, `Effect/BladePath.cs:27-55` — 칼날 노드 아래 Renderer의 **localBounds 최장 축 = 칼날**. 칼날 노드만 넘겨주면 모델과 무관.
- `FinaleSilhouetteDirector.cs:74,138,353-378` — `playerRoot` 서브트리 전체 레이어를 `Silhouette`로 바꿨다가 오브젝트별로 되돌림. 모델과 무관.
- `EnemyDirector.cs:813`, `CharacterActionPlayer.cs:976-1004` — Humanoid 머슬 기준이라 뼈 이름 무관.

**에디터 툴(전부 옛 프리팹 경로·뼈 이름 하드코딩)**
- `WeaponBoneBaker.cs:20-21,503-508` — `root/add_weapon_r`, `root`, `pelvis`, `hand_r/l` 이름으로 찾고 클립에 무기 커브를 굽는다.
- `SlashPathAnalyzer.cs`, `PatternActionEditorWindow.cs`, `MeshSliceBakerWindow.cs` — `add_weapon_r`, `pelvis`.
- `KeySlashToolWindow`, `ComboCutPanel`, `SlashPathWindow` — 기본 프리팹 경로가 옛 플레이어.

**구운 데이터:** `KeySlashSet.bladePlanes`, `Pattern.bladePlane`, `SliceSet`의 칼날 평면은 **옛 리그의 무기 뼈로 샘플링**했다. 적 루트 로컬 기준이고 같은 클립을 쓰므로 그대로 써도 칼 궤적과 크게 어긋나지 않을 것으로 보이나, 새 체형에서 검증이 필요하다.

## 5. 새 모델 (Kira_Girl.vrm)

- VRM 1.0 Humanoid. 뼈 이름은 VRM식(`hips/spine/chest/upperChest/neck/head`, `upper_arm.L` …). 키 약 1.63m(옛 모델과 다름).
- SpringBone: 포니테일, 머리끈 끝, 스커트 8가닥, 머플러 좌우. 스커트 다리 충돌체 포함.
- 표정 16개(눈 11, 눈썹 5). 입 표정 없음.
- MToon10 머티리얼(URP용).
- **무기 뼈·칼·칼집 없음.** 칼은 Charakuru 규칙상 모델에 넣지 않았다.
- 참고: `SpringCenterLag.cs`(스프링 중심 지연), `KiraExpressionTest.cs`(표정 테스트 OnGUI) — 커밋 안 된 실험 스크립트.

## 6. 정리 — 그대로 되는 것과 안 되는 것

| 그대로 됨 | 손봐야 함 |
|---|---|
| 몸 동작 전부(Humanoid 리타깃) | **칼·칼집 위치**(옛 `root/add_weapon_*` 커브가 안 붙음) |
| 컴포넌트 4개(모델 무관) | 칼날 트레일·`playerWeapon` 참조(칼을 새로 붙이면 다시 연결) |
| 카메라 골반 앵커, 실루엣, 이격, 체력 | 씬 4곳의 참조 재배선(또는 프리팹 교체로 보존) |
| 트레일 이벤트(Animator 오브젝트에 수신 컴포넌트만 있으면 됨) | 에디터 툴의 하드코딩(옛 프리팹 기준, 이번 범위 밖으로 둘 수 있음) |
