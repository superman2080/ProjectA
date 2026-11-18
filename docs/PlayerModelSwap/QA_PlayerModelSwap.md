# QA_PlayerModelSwap

- 대상: `docs/PlayerModelSwap/Plan_PlayerModelSwap.md` (Step 1~5 구현분)
- 환경: Unity 6000.3.11f1 에디터 플레이. 리컴파일 없음. 씬·프리팹·코드 수정·저장 없음(BattleScene은 QA 시작 전부터 dirty 상태였고 저장하지 않았다).
- 다른 씬은 플레이 중 `EditorSceneManager.LoadSceneInPlayMode`로 띄웠다(에디터의 BattleScene 미저장 변경을 버리지 않기 위해). 그래서 Explore_Stage1·Tutorial·KeySlashTest는 **진입 경로가 실제 게임과 다르다**(GameSession·ScreenFader가 BattleScene에서 넘어온 상태).
- 범위 밖으로 받은 것: `CanvasEffectPool ... CanvasEffectView가 없습니다` 에러(이번 플레이에서 `Multiple Slashes`도 같은 메시지로 1회 나옴 — 같은 원인), 패턴 데이터 경고, 에디터 툴의 옛 프리팹 사용.

## Plan 대조

| Step | 상태 | 근거 |
|---|---|---|
| 1 새 모델 구조 | 완료 | 인스턴스에 `Humanoid`·`Animator`(avatar `humanoid`, isHuman=True)·`Vrm10Instance`. 뼈 `root/hips/...` |
| 2 새 프리팹 | 완료 | `Player_KiraGirl.prefab`: Animator(PlayerAnimator, 루트모션 끔, AlwaysAnimate), 컴포넌트 4개 값이 옛 프리팹과 **전 필드 동일**(내부 참조만 새 오브젝트로 — SerializedProperty 전수 비교). `ImpactAnchor`, `hand.R/WeaponSocket_R/Weapon_Katana_01_Blade`, `hips/WeaponSocket_Waist/Weapon_Katana_01_sheath`. `swordTrails` → 안쪽 칼날 노드 |
| 3 씬 4곳 교체 | 완료 | 아래 TC-01~04. 끊긴 참조 0개 |
| 4 동작 검증 | 완료(부분) | 아래 테스트 케이스 |
| 5 문서 갱신 | 확인 안 함 | CLAUDE.md 이번 대조 범위에서 열어 보지 않았다 |
| 범위 밖 변경 | 없음 | 클립 Generic 커브가 새 계층의 경로에 바인딩되는 곳 0개(플레이어·패턴이 쓰는 클립 77개, `05. Animations` 220개 조사) — 옛 무기 커브가 새 뼈를 건드리지 않는다 |

## 테스트 케이스

| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | BattleScene(편집 모드) | 씬의 모든 컴포넌트 ObjectReference 중 플레이어 하위를 가리키는 것·끊긴 것 수집 | 끊긴 참조 0, Research §2의 참조 전부 새 오브젝트로 | Pass — `PatternEffectDirector.impactAnchor/playerRoot/playerWeapon(안쪽 칼날)`, `EnemyDirector.duelAnchor/playerActionPlayer`, `SliceTargetDirector.impactAnchor`, `DodgeDirector.actionPlayer/mover`, `CameraDirector`·`HitStopDirector.actionPlayer`, `BattleSceneBootstrap.playerHealth`, `FinaleSilhouetteDirector.playerRoot`, IntroCamera LookAt 4곳. 태그 Player |
| TC-02 | 정상 | Tutorial(추가 로드 후 닫음) | 같은 수집 | 위 + `SequenceRunner.player/playerModeDirector`, `TutorialDirector.actionPlayer`, `Cam_Call` LookAt | Pass. `sprintClip/exploreWalkClip/exploreRunClip` 오버라이드 유지 |
| TC-03 | 정상 | Explore_Stage1 | 같은 수집 | `ExploreSceneBootstrap`·`EncounterDirector`의 `player/modeDirector`, `Cam_Explore` Tracking/LookAt, 추가 컴포넌트 유지 | Pass. `PlayerExploreMover.cameraTransform/orbit`, `PlayerModeDirector.exploreCamera`, Rigidbody·CapsuleCollider 유지 |
| TC-04 | 정상 | KeySlashTest | 같은 수집 | `KeySlashTestBench.player` → 새 인스턴스 | Pass. 맨 `Kira_Girl`·옛 `Kira` 인스턴스는 그대로 |
| TC-05 | 회귀 | BattleScene, 채보 `BattleBGM_Rhythm_NoBreak_Lv5`, 판정창 0.05/0.10, 오토플레이 | 곡 끝까지(Time.time 0~158.8) 매 에디터 틱마다 칼날–`hand.R` 거리·부모 관계 기록 | 칼이 손을 벗어나지 않는다 | Pass — 거리 0.085m 고정(7089틱), 부모 관계 유지. 지나간 Attack 레이어 클립 36종(Attack_Combo_01~03 전 조각, Light/Medium/StrongAttk 1~4, StabOnFloor, SideKick, RoundKick, Jump_B, Stab_5, Sword_Magic, BlockIdle, Block_GetHit_Left, Dodge_L/R, Hit) |
| TC-06 | 회귀 | TC-05 | `HS_SwordMeshTrail.IsEmitting` 변화 기록 | 스윙마다 켜지고 끝나면 꺼진다 | Pass(119회 켜짐). 의견 1 참조 |
| TC-07 | 회귀 | TC-05 | `IsHitStopped` 변화 | 정지 중 `AttackSpeed=0`, 해제 후 복귀 | Pass — 64회, 매번 0 → 원래 배속 |
| TC-08 | 회귀 | TC-05 | 마무리 실루엣 시작·종료 시 플레이어 렌더러 레이어, timeScale | 시작에 전부 Silhouette, 종료 후 전부 원래(0), timeScale 1 | Pass — 158.656 시작 10/10, 158.801 종료 후 비0 레이어 0/10, timeScale=1. 캡처에서 플레이어가 칼째 검은 실루엣 |
| TC-09 | 정상 | TC-05 | 기습 텔레그래프가 뜨면 `DodgeDirector.HandlePressed`를 리플렉션 호출(Space 입력과 같은 경로) | 구르기(원호 이동 + Dodge 클립), 칼은 손에 | Pass — 20회, `rolling` true→false, Dodge_Left/Right 재생, 칼 거리 불변 |
| TC-10 | 실패 | TC-05, 33~50초 구간 오토플레이 끔 | 무입력 방치 | 방어 패턴 실패 → 피격 | 미실행 — 그 구간에 방어 패턴이 없었다(채보상 25.5/81.5/84/116.5초). 대신 `PlayHitReaction()` 직접 호출로 피격 클립·`OnPlayerHit` 발행·칼 유지만 확인(Pass) |
| TC-11 | 정상 | TC-05 | `CinemachineTargetGroup` 멤버 조회 | 플레이어 칸 = 골반 본 | Pass — 멤버0 `root/hips`(y 0.77) w=1, live vcam `Cam_ShoulderBack` |
| TC-12 | 정상 | Explore_Stage1(플레이 중 로드) | 이동 컴포넌트를 잠시 끄고 위치를 직접 밀며 `SetExploreLocomotion(2,false)` 3초 → `(6,true)` 3초 → 0 | Walk → Run → Idle_Anim, 칼·칼집 붙어 있음 | Pass(캡처 확인). 실제 키보드 이동(W/Shift)은 미실행 — 에이전트 입력이 게임 뷰 포커스에 막혀 `MoveInput`이 0. 무대 진입(Encounter)도 미실행 |
| TC-13 | 정상 | Tutorial(플레이 중 로드) | 시작 후 관찰 | 시퀀스가 플레이어를 몰고 대사창이 뜬다 | Pass(시작 구간만) — `Seq_Tutorial` step 2 `DialogStep`에서 입력 대기. 이후 드릴은 키 입력이 필요해 미실행 |
| TC-14 | 정상 | KeySlashTest(플레이 중 로드) | 벤치 `HandleKey` 1·5·9·3·7 순서로 0.8초 간격 호출 | 베기 재생, 트레일 on/off, 벤치가 `ImpactAnchor`·칼날을 이름으로 찾음 | Pass — `[BenchImpactAnchor]` 대체 생성 없음, 트레일 5회 on/off, 에러 0 |
| TC-15 | 회귀 | 전 플레이 | 콘솔 에러·경고 중 플레이어 관련(MissingReference, Animator 바인딩, VRM) | 없음 | Pass — 범위 밖 에러만. Tutorial의 `The referenced script (Unknown) ... is missing!` 11건은 `UI` 루트 아래 오브젝트이고 플레이어와 무관 |

## 버그

이번 범위에서 재현된 버그 없음.

## 의견(근거 없는 관찰)

1. **트레일 없이 나가는 스윙이 있다** — BattleScene 오토플레이 Time.time 7.571에 `MediumAttk1` 스윙이 시작한 같은 틱에 트레일이 꺼져 8.071 스윙 종료까지 트레일 없이 재생됐다(직전 클립 `StrongAttk2`). 트레일은 클립 이벤트·`HandleKeySlash`가 켜고 끄므로 모델과 무관할 가능성이 높지만, 옛 프리팹으로 같은 구간을 돌려 보지 않아 **회귀 여부는 확인하지 못했다**.
2. **걷기 자세의 칼 각도** — 칼이 손에 고정되어(결정 1-A) Walk 클립에서 칼날이 몸 뒤쪽으로 비스듬히 누운 채 흔들린다. 옛 커브 방식과 그림이 달라질 수 있는 지점이라 아트 확인 권장(Plan이 예고한 A안의 한계).
3. **Explore_Stage1 플레이어 CapsuleCollider** 높이 1.8m·중심 0.9 — 새 모델 키(약 1.63m)보다 크다. 트리거 판정용이라 영향은 작다.
4. `KeySlashTestBench`가 고르는 `playerWeapon`은 바깥 칼날 노드(`WeaponSocket_R/Weapon_Katana_01_Blade`)이고 게임 씬은 안쪽 노드다. 옛 프리팹도 같은 2단 구조라 기존 동작과 같다(교체로 생긴 차이 아님).

## 확인하지 못한 것

- 실제 키보드 입력(Space·W·Shift·1~9)을 통한 경로 — 전부 같은 처리 함수를 직접 불러 대신했다.
- 방어 패턴 실패로 인한 실제 피격(TC-10), 변칙타(F4)·연타 구간의 칼 상태를 따로 골라 본 것.
- Tutorial 드릴 이후, Explore_Stage1 무대 진입 → 전투 씬 전환.
- CLAUDE.md 갱신(Step 5) 내용.
