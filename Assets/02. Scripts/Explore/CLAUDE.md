# Explore — 탐색 전투 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 18. 탐색 전투 (ExploreCombat)
- **탐색 씬의 적과 그 자리에서 싸운다 — 씬을 넘기지 않는다.** 스토리 스테이지(0~7)는 `Encounter` → `BattleScene`이다. 가이드: `docs/!Guides/Guide_ExploreEnemy.md` · 설계: `docs/ExploreCombat/`
- **⚠ 전투 일습이 세 벌이다** — `BattleScene` · `CombatRig`(탐색용 복사본) · `Tutorial`. **조정값(판정 창 · 카메라 · 이펙트 · 히트스톱 · 키 세트 배선 등)을 바꾸면 각 씬에 따로 맞춰야 한다.** 스토리 스테이지도 씬 전환 없이 가기로 할 때 `BattleScene`을 리그로 합친다(Plan Step 1 결정).
  - `CombatRig`에는 맵·라이트·`Rift`·점수·콤보(`ScoreDirector` · `ScoreHudView` · `ComboPostFxView` · `ComboPostFxVolume`)가 없다. 목숨 HUD(`PlayerHealthBarView`, 임시 `Scrollbar`)가 있다.
  - 씬을 넘는 참조는 **탐색 씬 → 리그** 한 방향뿐이고 정적 접근자로 찾는다(`ExploreCombatDirector.Instance` · `MusicPlayer.Current`). 부트스트랩이 리그를 올린 뒤 `EncounterDirector.Bind` · `ExploreSceneDirector.Initialize`를 부른다.
- **진행은 채보가 아니라 드릴 일반화다** — `ExploreCombatDirector`가 적 프로필(`ExploreEnemyProfile`)의 패턴을 `EnqueueCue` → `SetPattern`으로 흘린다(`PatternDrillStep`과 같은 규율). 순서는 순수 클래스 `ExploreBoutSequencer`(`Enemy/Core`, 테스트됨) 하나가 정한다:
  - 적 선공이면 적 공격 패턴부터. 공격 패턴을 **전부 Perfect 정타**면 바로 다음 공격, 아니면 적 공격 패턴 하나(목록을 차례로) → 다음 공격. 공격을 다 쓰고 체력이 남으면 잔여(`ResidualSplit`).
  - 체력 = 공격 노트 합 × `matchDamage`, 첫 cue의 `chainHealth`로 한 번 잡는다. 처치 가능 패턴(마지막 공격 · 잔여)만 `killOnSuccess`이고 살아남으면 체력을 들고 간다(`carryResidual` 켜짐).
  - **⚠ 패턴은 겹치지 않는다** — 다음 패턴이 앞 패턴의 Perfect 여부로 정해지므로 완료 뒤에 고른다(패턴 사이가 최소 `leadSeconds`). 완료 디스패치 안에서 `SetPattern`을 부르지 않고 다음 프레임에 낸다.
- **박은 탐색 BGM이 준다** — `MusicPlayer.NextBeatTime`(BPM · `beatOffset` · 재생 위치 → `Time.time`)을 **패턴마다 한 번** 읽는다(`ponytail:` 패턴 안 드리프트 무시). 곡이 없으면 고정 템포 격자로 폴백한다.
- **누가 먼저 치는가**(`ExploreEnemy.Sense`): 시야(각·거리) 안 → 적 선공. 시야 밖 + `attackRange` 안 → 적 몸에 **개시 링**(`PatternHandler.ShowPromptRing` → `FocusRingView.ShowStatic`, 판정 대상 아님·표시 없음 — 판정 링은 화면 하단 레인이고 적 몸에 붙는 건 이것뿐, §1) — 그 키(첫 공격 패턴의 첫 노드)를 누르면 플레이어 선공이고 **그 입력이 곧 첫 노드다**(첫 노드를 지금에 두고 `PatternHandler.InjectKey`로 판정 — 다시 누르지 않는다. 나머지 노드는 0.5초 이상 뒤 박부터). 탐색 숫자키는 `InputHandler.OnExploreKeyPressed`(판정 입력 `OnKeyPressed`와 분리).
- **교전 상대는 언제나 하나** — 교전 중 시야에 든 적은 대기열에 올라 전투 구역 가장자리에서 기다리고(`EnemyDirector` 명단에 올라 **기습의 후보**가 된다), 지금 적이 죽으면 곧바로 이어 싸운다(적 선공). 대기열이 비면 마지막 액션 복귀(`ActionSettleTime`) 뒤 탐색 모드.
- **`EnemyDirector`의 탐색 경로**(`EnemyDirector.Explore.cs`): `BeginExploreMode`(보충·배회·다음 상대 후보 끔, 프리웜) · `SetArena`(무대 중심·반경을 교전마다 옮긴다 — **교전 사이에만**) · `EngageExplore` · `AddExploreWaiting` · `ResetExploreBout`.
  - **⚠ 씬의 적은 풀에서 나온 게 아니다** — `ReleaseEnemy`는 `PooledInstance`가 없으면 파괴하지 않고 끈다. 재생성은 `ExploreEnemy.Respawn`이 같은 몸을 다시 켠다.
  - **⚠ 사망 재시작에서 `ClearAllPatterns(false)`다** — `true`면 `EnemyDirector`가 곡 종료로 읽어 `DissolveAll`로 명단의 적을 지운다.
- **걷기 영역**(`ExploreWalkArea`, docs/ExploreTutorial): 씬에 하나라도 있으면 `PlayerExploreMover`가 그 박스(트리거 `BoxCollider`)들의 합 안에서만 움직인다(막히면 X · Z 축 하나씩 미끄러짐, 물리 없음). 없으면 아무것도 안 막는다. 벽 · 카운터가 있는 세트(튜토리얼 골목 · 술집)용.
- **체크포인트**(`ExploreSceneDirector`): 닿으면 언제나 전부 회복. **처음 도달한 앞쪽 체크포인트만** 적을 안 되살리고, 재방문 · 되돌아감 · 사망 재시작은 씬의 적 전부 재생성. 마지막 체크포인트는 가장 앞 도달 지점을 유지. 처치한 적·도달 체크포인트는 `GameSession`에 실려 스테이지 왕복을 넘는다(`ponytail:` 앱 재시작은 넘지 않는다 — 저장 시스템이 생기면 `GameProgress`로).
- **탐색에서는 Idle이 납도 자세로 바뀐다**(docs/ExploreLocomotion) — 탐색 중 `sheatheDelay`(3초) 서 있으면 납도 클립(`sheatheClip` = `Special/Release.anim`)을 Quickshift 스테이트로 끝까지 재생하고(블렌드 인 · 끝나면 `Katana_Idle`로 블렌드) Idle 클립을 `Katana_Idle`로 되돌린다(§6의 "Idle은 언제나 Idle_Anim"은 전투 자세에만 해당). 걷기는 **base 레이어의 `Walk` 스테이트**(`WalkSpeed`, 키 = `exploreWalkClip` = Walk_F_Anim — 납도 자세면 `exploreSheathedWalkClip` = Sp_Walk로 교체, 배속 기준 = 클립 자체 이동 속도), 대시는 `Sprint` 스테이트의 원본 `Sprint_HS`. ⚠ 걷기와 대시는 스테이트를 나눈다(같은 스테이트의 클립 교체면 블렌드 없이 튄다). Release 중 이동은 납도 취소. ⚠ 탐색의 base 레이어 래치는 시간 + 프레임 둘이다(시간만이면 긴 프레임 하나에 복귀 로직이 Release를 Idle로 덮는다). 탐색을 떠나면(`PlayerExploreMover.OnDisable` → `ExitExploreStance`) 즉시 `Idle_Anim`.
- **탐색 카메라가 맵 밖으로 안 나가게**(docs/ExploreTutorialStreet): `CombatRig/Cam_Explore`에 `CinemachineDeoccluder`(가림 회피, 대상 근처 무시 거리 0.3 m) + `CinemachineDecollider`(콜라이더 안으로 못 들어감, 반경 0.3 m · **지형 보정 끔** — 켜면 건물 상자를 땅으로 보고 카메라를 지붕 위로 올린다). 둘 다 **Default 레이어 콜라이더**에만 반응하므로 탐색 씬의 건물 · 바닥 · 벽에 콜라이더가 있어야 한다(`Explore_Tutorial`: 메뉴 `Tools/Explore Tutorial/Add Camera Colliders`, 맵이 끊긴 곳은 보이지 않는 차단 벽). 플레이어는 키네마틱 · 위치 대입이라 이 콜라이더에 안 밀린다. 작은 소품에는 달지 않는다(카메라가 튄다).
- **⚠ `CombatRig`는 조명 데이터(LightingData)를 갖지 않는다** — `BattleScene`에서 복사돼 그 조명 데이터(구운 라이트 프로브 100개, 따뜻하고 밝음)를 참조하고 있었고, 탐색 씬에 가산으로 올라가면 **그 프로브가 탐색 씬 물체를 비춰** 플레이 화면만 붉고 밝아졌다(편집 모드엔 프로브 0개라 안 보인다, 2026-12-03 제거). 탐색 씬의 환경광은 그 씬의 생성된 조명 데이터에서 온다 — **플레이 · 빌드는 실시간 RenderSettings가 아니라 생성된 LightingData를 읽으므로** 환경광을 바꾸면 조명을 다시 생성한다.
- **탐색 교전 카메라** — 전환 직전 `CameraDirector.SnapRigYaw(탐색 vcam yaw)`로 게임플레이 vcam이 홱 돌지 않게 한다. 복귀 때 탐색 궤도 yaw는 이어받지 않는다(`ponytail:`).
