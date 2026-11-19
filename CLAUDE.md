# ProjectA - 리듬액션게임

## 게임 개요
리듬액션게임. 교전 중인 적의 몸 둘레에 **키패드 배치(3x3)로 포커스 링**이 뜨고, 플레이어가 그 자리의 **숫자키(1~9)**를 타이밍에 맞춰 눌러 벤다. 키마다 칼이 끝나는 방향이 정해진 베기가 나간다(§1-1). (예전의 "잠금 패턴 이어 긋기"는 폐기됐다 — docs/KeySlashCombat.)

전체 흐름: **곡 선택 → 채보(SongChart) 재생 → 패턴이 순차적으로 투입되며 포커스 링 수축 → 플레이어가 타이밍에 맞춰 키 입력(정타/변칙타) → 판정(Perfect/Good/Miss) → 키 베기·적 체력·이펙트 연출.**

데이터 흐름 한 눈에:
```
SongSelectManager ─(GameSession.SelectedChart)→ ChartPlayer ─(SetPattern)→ PatternHandler
                                                                              │
                          ┌───────────────────────────────────────────────────┤ (이벤트 발행)
                          ▼                       ▼                            ▼
                   EffectManager          CharacterActionPlayer          FocusRingView(수축)
                   (판정/완성 이펙트)        (베기/피격 애니메이션)         (Pool로 재사용)
```

## 폴더 구조

```
Assets/
├── 01. Scenes/
│   ├── BattleScene.unity           # 메인 게임플레이 씬 (구 DefaultScene — 오래된 문서는 옛 이름으로 부른다)
│   ├── CombatRig.unity             # 탐색 씬에 가산으로 올리는 전투 일습 + 플레이어(§18)
│   └── SongSelectScene.unity       # 곡 선택 씬
├── 02. Scripts/
│   ├── Input/
│   │   ├── InputHandler.cs          # 키보드 1~9 입력 → 인덱스(0~8) 이벤트 발행
│   │   └── IngameInputs.cs          # Input System 자동생성 래퍼 (수정 금지)
│   ├── Pattern/
│   │   ├── Core/ClipAlignment.cs    # 임팩트 프레임 정렬(플레이어·적 공용, asmdef)
│   │   ├── Pattern.cs               # ScriptableObject - 패턴 '모양 원본'(+NodeType, PatternData)
│   │   ├── ActivePattern.cs         # 재생 중 패턴 하나의 런타임 상태
│   │   ├── JudgementResult.cs       # enum: Perfect/Good/Miss
│   │   ├── PatternCompletionInfo.cs # 패턴 완료 이벤트 페이로드(struct)
│   │   ├── NodeJudgedInfo.cs        # 노드 판정 페이로드(어느 패턴의 몇 번째 노드)
│   │   ├── ExchangeCueInfo.cs       # 합 시작 신호 페이로드(입력/대체 재생 · 밀림 짝 번호)
│   │   ├── ExchangeMissSet.cs       # SO - 밀림 짝 목록(놓친 노드에서 재생할 클립 쌍)
│   │   ├── BeatClipLibrary.cs       # SO - 박 클립 라이브러리(+ BeatClipRole · BeatClipEntry)
│   │   ├── Editor/                  # Beat Clip Tool · BeatClipAssign(배정) · BeatClipSync(라이브러리 → 패턴 동기화)
│   │   ├── KeySlashSet.cs           # SO - 키 1~9의 베기 클립(키마다 변주 리스트: 플레이어·적 클립 + 절단면들, §1-1)
│   │   ├── KeySlashInfo.cs          # 키 입력 페이로드(정타/변칙타/헛손질/연타 + BPM·다음 노트 시각)
│   │   └── KeySlashPlayback.cs      # 키 베기 구간·배속(박/다음 노트) — 플레이어와 적 반응이 같이 부른다
│   ├── UI/
│   │   ├── PatternHandler.cs        # 패턴인풋 전체 관리(판정·큐·노드 스폰의 중심 허브)
│   │   ├── PauseDirector.cs         # 일시정지 · 포기의 유일 관리 지점(§16)
│   │   ├── FocusRingView.cs         # 포커스 링 뷰 — 적 둘레 키 자리에서 줄어든다(IPoolable)
│   │   ├── DodgePointView.cs        # 기습 회피 입력 지점 — 화면 우하단 고정(§11-8)
│   │   ├── ScoreHudView.cs          # 점수·콤보 HUD(순수 표시, §12)
│   │   ├── ComboPostFxView.cs       # 콤보 단계 포스트FX 볼륨 웨이트(§12)
│   │   ├── DialogUI.cs              # 대사 창 + DialogData(정적 Instance, §15)
│   │   └── Editor/
│   │       └── PatternHandlerEditor.cs # 디버그 입력 커스텀 인스펙터(에디터 전용)
│   ├── SequenceSystem/              # 대사·브리핑·컷신을 에셋으로 저작·재생(§15)
│   │   ├── SequenceAsset.cs         # ScriptableObject - 시퀀스 정의(씬 참조 0개)
│   │   ├── SequenceRunner.cs        # 씬에서 실행 + 씬 오브젝트 배선
│   │   ├── SequenceStep.cs          # 스텝 추상 베이스([SerializeReference])
│   │   ├── SequenceBindings.cs      # 슬롯 이름 → 씬 오브젝트
│   │   ├── SequenceContext.cs       # 스텝이 씬 세계에 닿는 유일한 통로
│   │   ├── Steps/                   # Wait · MoveTo · Dialog · WaitFlag · Timeline · LoadScene
│   │   └── Editor/                  # 씬 뷰 핸들 저작 + 슬롯 드롭다운
│   ├── StateMachine/                # 평평한 FSM(IState·StateBase·StateMachine) — ⚠ 현재 사용처 0
│   ├── ChartGen/                    # 채보 데이터·재생·굽기(온셋 분석) 시스템
│   │   ├── SongChart.cs             # ScriptableObject - 곡+채보 데이터
│   │   ├── ChartPlayer.cs           # 채보 시계 + 진행/재시도/종료의 주인(§16)
│   │   ├── StageMode.cs             # enum: Loop/Linear — 종료·재시도·loop 셋을 같이 정한다(§16)
│   │   ├── ChartAuthoring.cs        # enum: Linear/Loop — 저작 방식(툴 전용, 런타임은 안 읽는다)
│   │   ├── Core/                    # OnsetDetector, BeatGrid, OnsetGrouper 등 분석 코어(asmdef)
│   │   ├── Editor/                  # PatternChartWindow(굽기 툴, .Loop.cs = 마디 격자 저작), PatternTemplateLibrary
│   │   └── Tests/                   # 코어 유닛테스트(asmdef)
│   ├── Character/
│   │   ├── CharacterActionPlayer.cs # 베기/피격 애니메이션 + 수렴 로코모션
│   │   ├── PlayerCombatMover.cs     # 결투 이동·회전(OnDuelScheduled 구독)
│   │   ├── PlayerExploreMover.cs    # 무대 밖 3인칭 이동(§11-2 · §15)
│   │   ├── PlayerModeDirector.cs    # 플레이어 모드 유일 관리 지점 — 위치의 주인이 하나임을 보장
│   │   └── Editor/                  # PatternActionEditorWindow(짝 저작 툴) · WeaponBoneBaker · SlashPathWindow(검 경로 분석)
│   ├── Slice/                       # 베이는 표적(연출 전용)
│   │   ├── SliceSet.cs              # ScriptableObject - 굽기 산출물(원본+조각 프리팹 N개+절단 평면)
│   │   ├── SliceTargetDirector.cs   # 표적 유일 관리 지점(예약·확정·풀링)
│   │   ├── SliceTargetView.cs       # 표적 하나의 −Z 이동 / 절단 / 소멸
│   │   ├── SlicePiece.cs            # 조각 하나의 운동(물리 없이 닫힌 식)
│   │   ├── Core/                    # MeshSliceBaker 등 순수 기하 로직(asmdef)
│   │   ├── Editor/                  # MeshSliceBakerWindow(획 긋기 굽기 툴)
│   │   └── Tests/                   # 절단 코어 유닛테스트(asmdef)
│   ├── Camera/                      # 카메라 연출
│   │   ├── CameraDirector.cs        # 유일 관리 지점 — 쉐이크 · 프레이밍(TargetGroup) · 인트로(스플라인)
│   │   └── CameraCueCatalog.cs      # CameraTrigger enum + CameraCueEntry(트리거→쉐이크 설정)
│   ├── Enemy/                       # 무쌍 전투(무대 · 상대 배정 · 처치 · 체력)
│   │   ├── EnemyDirector.cs         # 유일 관리 지점(무대 배치·표적 선택·결투 계획·처치)
│   │   ├── EnemyView.cs             # 적 하나의 이동/클립/사망
│   │   ├── EnemyDefinition.cs       # 적 종류(프리팹 + DeathSliceSet)
│   │   ├── EnemyCue.cs              # Attacker enum + 채보 엔트리의 전투 지시
│   │   ├── DodgeDirector.cs         # 기습·회피의 유일 관리 지점(§11-8)
│   │   ├── EnemyHealthBarView.cs    # 적 머리 위 체력 바(월드 공간 UI, §11-12)
│   │   ├── Core/EnemyRing.cs        # 무대 배치·표적 선택의 순수 계산(asmdef) · ResidualSplit(잔여 체력 나누기)
│   │   └── Tests/                   # 배치·선택 유닛테스트(asmdef)
│   ├── Effect/                      # Canvas 이펙트 시스템
│   │   ├── EffectManager.cs         # 이펙트 유일 관리 지점(PatternHandler 이벤트 구독)
│   │   ├── EffectCatalog.cs         # EffectTrigger enum + EffectEntry(트리거→프리팹 매핑)
│   │   ├── CanvasEffectView.cs      # 개별 이펙트 뷰
│   │   └── AmbientEffectController.cs # 배경 앰비언트 강도 조절
│   ├── HitStop/
│   │   └── HitStopDirector.cs       # 히트스톱 유일 관리 지점(§7-3)
│   ├── Score/
│   │   ├── ScoreDirector.cs         # 채점 유일 관리 지점(§12)
│   │   ├── Core/                    # ScoreMath, ScoreResult(asmdef)
│   │   └── Tests/                   # 채점 코어 유닛테스트(asmdef)
│   ├── Audio/
│   │   └── SoundManager.cs          # SfxTrigger 요청만 받는 싱글톤(게임플레이를 모른다)
│   ├── Props/Editor/                # 배경 프롭·스테이지 배치 에디터 툴(§13, 에디터 전용)
│   ├── Studio/Editor/               # Pattern Studio — 저작 툴 전부를 담는 창 하나(§17)
│   ├── Pool/
│   │   ├── Pool.cs                  # PoolKey 기반 오브젝트 풀(Singleton)
│   │   └── IPoolable.cs             # OnSpawn/OnDespawn 인터페이스
│   ├── Util/
│   │   └── Singleton.cs             # MonoBehaviour 싱글톤 베이스
│   ├── Explore/                     # 탐색 전투(§18) — 적 배치·프로필·교전 진행·체크포인트
│   │   ├── ExploreEnemyProfile.cs   # SO - 적 종류의 패턴 목록(공격/적 공격) · 박 간격
│   │   ├── ExploreEnemy.cs          # 탐색 씬의 적 하나(제자리/순찰 · 시야 · 사거리 · 전투 구역)
│   │   ├── ExploreCombatDirector.cs # 탐색 교전의 유일 관리 지점(리그에 하나)
│   │   ├── ExploreCheckpoint.cs     # 체크포인트 트리거
│   │   └── ExploreSceneDirector.cs  # 탐색 씬 진행(체크포인트·사망 재시작·재생성·처치 기록)
│   ├── GameSession.cs               # 씬 간 SelectedChart 전달(DontDestroyOnLoad 싱글톤)
│   ├── SceneTransition.cs           # 씬 전환의 유일 관리 지점(§9-1)
│   ├── PlayerHealth.cs              # 목숨(§7-6)
│   └── SongSelectManager.cs         # 곡 선택 → GameSession 등록 → 씬 전환
├── 03. Prefabs/Player_KiraGirl.prefab # 플레이어(Kira_Girl.vrm 바리언트, §6 칼 소켓) — 옛 Char_School_Katana_FullBody는 에디터 툴 기본값·비교용으로만 남았다
├── 03. Prefabs/StoryProps/          # 배경 프롭 낱개 프리팹(툴 산출물, §13)
├── 04. Datas/
│   ├── Patterns/Templates/          # Pattern 에셋(모양 원본)
│   ├── Song/                        # SongChart 에셋
│   └── Sequences/{Stage}/           # SequenceAsset 에셋(§15)
├── 06. Models/Props/                # 배경 프롭 FBX(Blender 산출물, §13)
└── docs/                            # Research/Plan 설계 문서(주제별) + !Guides(사용 가이드) + Story(서사 설계)
```

---

## 핵심 시스템

### 1. 패턴인풋 — 키 1~9 + 적 둘레의 포커스 링
- **입력은 키보드 1~9 하나다**(`InputHandler.OnKeyPressed` → `PatternHandler.HandleKey`). 인덱스는 0~8(키 1 = 0). **획 긋기 시스템은 통째로 제거됐다** — 마우스 입력·드래그·입력 라인(`PatternLine`)·가이드 캡슐(`PatternGuideLine`)·통과 노드 자동 인식·판정 영역 축소·화면 중앙 노브(`Point_1~9`, `Point.cs`, `PatternLineRenderer.cs`). 상세: `docs/KeySlashCombat/`
- **한 패턴에 같은 키가 다시 나올 수 있다**(`Pattern(1, 5, 1)`). 선으로 잇지 않으니 "한 점은 한 번만"의 근거가 없어 `Pattern.OnValidate`의 중복 검사를 지웠다. 링은 `(owner, position)`으로 회수하므로 같은 자리 링이 둘이어도 맞는 것만 사라진다. 노출보다 촘촘한 반복은 굽기 툴이 **경고**한다.
- **포커스 링은 교전 중인 적의 몸 둘레에 뜬다** — 기준점 = 적 골반(`EnemyView.BodyAnchor`, 카메라 `frameAtHips`와 같은 점)의 화면 투영 + **키패드 방향 화면 기준 고정 오프셋**(`PatternHandler.ringKeyOffset`, 5 = 몸 중앙). 카메라가 돌아도 7은 언제나 좌상이다. 위치는 `LateUpdate`에서 매 프레임 추종하고 **스무딩을 걸지 않는다**(타이밍 단서는 위치가 아니라 크기라 흔들려도 판정이 안 깨진다). 화면 밖이면 여백(`ringScreenMargin`)만큼 안쪽으로 붙잡고, 카메라 뒤면 직전 위치를 유지한다.
  - **⚠ `PatternHandler`는 적을 모른다** — `RingAnchorProvider`(큐 순번 → 월드 앵커)를 `EnemyDirector`가 등록한다. 비면 화면 중앙(튜토리얼 드릴·디버그).
  - **⚠ 링은 상대가 정해지기 전에 뜬다**(노출 0.5초 > 상대 배정 시점, §11-1). 그래서 큐 시점에 **예측**(앞 엔트리가 처치면 다음 상대 후보, 아니면 같은 상대)하고 배정(`BindReservation`) 때 실제 상대로 **교체**한다(`Reservation.ringTarget`). 틀린 예측은 대개 잔여 삽입의 큐 취소가 링째 회수한다.
  - 다수 교전은 **플레이어에게 가장 가까운 교전 적 하나**를 배정 순간에 골라 그 패턴 동안 고정한다(매 프레임 고르면 묶음이 튄다). 연타 링은 몸 중앙 하나.
- **"딱 맞았다" 단서는 링 프리팹의 고정 고리**(`FocusRingView.targetRing`, 크기 = `endSize`)다 — 노브가 사라져 목표 크기를 보여 줄 것이 필요했다. 판정 색은 기존 `EffectManager` 판정 이펙트가 링이 있던 자리에 낸다.
- **링에 키 번호(1~9)를 쓴다** — 설정 `GameProgress.ShowRingKeyLabel`(기본 켜짐, 일시정지 패널의 `Toggle`이 바꾼다). 연타 링은 설정과 무관하게 남은 타수.
- `PatternHandler`가 붙은 오브젝트(구 `PointBackground`)는 이제 빈 컨테이너다(`FocusRingParent`의 부모).

### 1-1. 키 베기 (KeySlashCombat)
- **키를 누를 때마다 그 키의 베기가 나간다**(`CharacterActionPlayer.HandleKeySlash`, `PatternHandler.OnKeySlash`) — 판정과 무관하게. 키패드 자리가 칼이 **끝나는 방향**이다(1 = 우상→좌하, 9 = 좌하→우상, 5 = 찌르기). 클립은 `KeySlashSet` 하나가 들고 **같은 키를 연속으로 누르면 다음 변주**(0 → 1 → … → 0)이고 **사이에 다른 키가 끼면 0번**으로 돌아간다. 고르는 함수는 `KeySlashSet.Resolve(key, pressCount)` 하나이고 `pressCount`(같은 키 연속 횟수)는 `PatternHandler`가 세어 페이로드에 싣는다 — **애니메이션과 절단 각도가 같은 수로 같은 변주를 고른다**(각자 커서를 들면 언젠가 어긋난다). 곡 시작(`BeginSong`)에 리셋.
- **입력은 셋으로 갈린다**(`KeySlashKind`):

  | 입력 | 이름 | 적 대미지 | 점수 · 콤보 | 패턴 |
  |---|---|---|---|---|
  | 창 안 + 링이 가리키는 키 | 정타 | `matchDamage`(2) | Perfect/Good, 콤보 +1 | 진행 |
  | 창 안 + 다른 키 | 변칙타 | `offKeyDamage`(1) | `offKeyWeight`배, **콤보 끊김** | 진행(`AllCorrect = false`) |
  | 창 밖 | 헛손질 | 0 | **콤보 끊김**(판정 대상이 있을 때만) | 진행 안 함 |

- **⚠ 창이 닫힌 노드는 저절로 넘어간다**(`PatternHandler.SkipMissedNodes`, 마지막 노드 제외 — 그것은 만료가 처리한다). 예전엔 늦게라도 정답 키를 누르면 Miss로 진행했는데, 지금은 창 밖이 헛손질이라 넘겨 주는 주체가 없으면 **한 노드를 놓치는 순간 나머지가 전부 헛손질**이 된다.
- **적 HP = 사슬의 공격 노트 수 × `matchDamage`** — 그래서 **편성대로(전부 정타) 치면 정확히 0 → 원콤 처치**, 변칙타가 섞이면 남고 잔여 삽입(§11-12)이 갚는다(끼울 노트 = `ceil(남은 HP / matchDamage)`).
- **방어는 새 코드가 0줄이다** — 변칙타가 `MarkIncorrect`를 부르므로 기존 "실패 → 임팩트에 피격"이 그대로 "편성된 키가 아니면 맞는다"다.
- **결정타(`Pattern.PlayerAttack`)는 특별 처치 전용이다** — 처치 엔트리가 다수 교전이거나 **정예 사슬**(`EnemyCue.elite`, 외형이 다른 `EnemyDirector.eliteDefinition`)이고 **사슬 전체가 정타**일 때만 예약된다(`EnemyCue.finisher` · `EnemyDirector.ChainAllMatched`). 그때 적은 견제·합 없이 가드로 서서 임팩트에 죽는다(플레이어 단독 연출). 첫 변칙타·놓친 노드에서 예약을 거둔다. **⚠ 콤보 패턴은 결정타 슬롯을 예약하지 않는다** — 마지막 노드의 키 베기가 곧 결정타라, 특별 처치여도 교전 적 전원이 노드마다 맞고(`PlayKeyReaction`) 마지막 변주의 사망 클립·절단면으로 갈라진다(`Reservation.SoloFinisherClip` = `finisherSolo && !HasCombo` — 가드·키 반응 차단·패턴 평면은 이것만 본다, 견제 차단은 그대로 `finisherSolo`, docs/PatternStudio D2). **연타는 예외**(그 결정타는 마무리 일격이고 입력 마감이 거기 묶여 있다, §2-1). 방어(`PlayerParry`)는 예전 그대로.
- 그 외 처치는 **마지막 노드의 키 베기가 마무리 일격**이고, 그 임팩트 프레임을 임팩트 앵커(`Deadline + ImpactOffset`)에 맞춘다(시작 지점 역산). 절단 각도도 그 변주의 평면(`KeySlashSet.Variant.bladePlane`)으로 고른다(§11-3).
- **입력이 없으면 플레이어는 Idle이다** — 플레이어는 합(`OnExchangeCue`)을 듣지 않는다(대체 재생 포함). 적 쪽 합은 그대로다.
- **같은 키 채터링**도 `handoverIgnoreDuration` 안이면 버린다(키별 마지막 입력 시각) — 한 패턴에 같은 키가 연달아 나올 수 있어서다. 연타는 제외.
- 디버그: F4(`debugOffKeyKey`) = 다음 노드에 다른 키를 정시 입력(변칙타). 오토플레이로는 이 경로를 못 만든다. Miss 강제(F3)는 아무것도 누르지 않는다(무입력이 곧 Miss).
- **변주 = 플레이어 클립 + 적 클립**(`Variant.enemyClip`). 적 임팩트(맞는 프레임)가 플레이어 판정 임팩트와 같은 순간이다. 적중(정타·변칙타)마다 교전 상대가 적 클립(**비면 세트의 `defaultEnemyClip` = Block_Break**, `KeySlashSet.HitClipOf` — 맞는 동작에만, 사망은 패턴 `EnemyDeath`로 폴백)을 재생하고(`EnemyView.PlayKeyReaction`, 그 노드의 적 합·`EnemyHit`보다 우선, 방어·특별 처치·연타 제외), 그 베기로 처치되면 그것이 사망 클립이다.
- **방어 동작**(docs/KeyGuard): 키 슬롯에 **막기 변주**(`Slot.guardVariants`, 같은 `Variant` 타입 — 플레이어 막기 + 막히는 적 공격)가 따로 있다. 방어 패턴(`Attacker.Enemy`)의 키 입력이면 `KeySlashSet.Resolve(info)`가 콤보 다음에 막기 → 세트의 `defaultGuardClip`(`BlockIdle`) → 베기 순으로 고른다(술어 `KeySlashSet.IsGuard`). 막기는 트레일을 안 켠다 — ⚠ `BlockIdle`에 트레일 클립 이벤트가 박혀 있어 막기 동안 `Animator.fireEvents`를 끄고 다음 `PlaySlot`이 되켠다(프로젝트 클립 이벤트는 트레일 둘뿐이라 안전, 새 클립 이벤트를 넣으면 막기 중엔 안 난다). 적은 막기 변주에 적 클립이 있을 때만 그것을 키 반응으로 튼다(⚠ `defaultEnemyClip`으로 폴백하지 않는다 — 맞는 동작이다, 없으면 적 합 그대로). ⚠ 막기 변주는 사망 클립·절단에 안 쓴다(`LastNodeVariant`·`ResolveDeathSet`이 공격 패턴만 본다). 마지막 노드는 `PlayerParry`가 이긴다. 저작: `Pattern Studio › 키 세트`의 `방어` 토글.
- **배속은 박이 정한다** — 재생 구간이 `min(박 길이, 다음 노트까지)` 안에 끝나도록 올린다(**상한 없음**, 저작 배속이 하한 — 단 마지막 노드는 절단 순간 정렬이 이겨서 더 느려질 수 있다). 계산은 `KeySlashPlayback` 하나이고 플레이어와 적 반응이 같은 값을 쓴다(그래야 두 임팩트가 맞는다). 박 수는 `ClipAlignment.beats`(0이면 1박), 다음 노트는 `KeySlashInfo.NextNoteTime`. **일반 노드는 저작한 Start부터 재생한다**(docs/KeySlashStartPlayback) — 준비 동작이 보이고 칼은 입력보다 `(Impact − Start) / 배속` 뒤에 닿는다(판정·판정 이펙트·판정음은 입력 순간 그대로). ⚠ **적 맞는 클립은 Start→Impact가 짧아 즉시 틀면 칼보다 먼저 젖혀진다** — `ResolveEnemy`가 `delay`를 돌려주고 `EnemyView`가 그만큼 늦춰 시작한다(대기는 하나, `Resolve`·`MarkDying`·`ResetState`에서 지운다). 다음 키 입력은 시작 전인 적 반응을 지운다(그 입력이 플레이어 베기를 끊어 칼이 안 닿는다). 마지막 노드는 절단 순간에서 역산하는 예전 경로 그대로다(Start보다 앞으로는 안 간다). 예전의 `KeySlashSet.preRoll`(임팩트 직전 0.05초부터)은 연타 경로를 물려받은 것이라 삭제됐다 — 연타는 자기 `mashPreRoll`을 쓴다.
- **임팩트마다 절단면 하나**다 — 판정 임팩트(마지막 베기) + 그 앞의 추가 임팩트(`extraImpactTimes`). 앞선 칼질의 면은 그 순간 적 골반 로컬로 옮겼다가 굽기 포즈(적 임팩트)의 골반에서 꺼낸다(시체는 한 번 굽히므로). 면은 무한 평면이라 몸 전체를 끝까지 가른다.
- 저작: `Pattern Studio › 키 세트`(배정·변주 추가·해제·두 배우 프리뷰·절단 미리보기·굽기). 가이드: `docs/!Guides/Guide_KeySlashSet.md` · 상세: `docs/KeySlashTool/`
- **콤보 패턴**(docs/ComboPattern): `Pattern.comboVariants`(노드별 `KeySlashSet.Variant`)가 있으면 그 노드를 **정타**로 칠 때 키 베기 대신 그 클립 구간이 나간다(변칙타·헛손질은 키의 일반 베기 — 편성된 키가 아니면 막힌다). ⚠ **변주를 고르는 곳은 `KeySlashSet.Resolve(KeySlashInfo)` 하나다** — 플레이어 베기 · 적 맞는 동작 · 사망 클립 · 절단 각도가 전부 이것을 부르고, `EnemyDirector`는 마지막 적중의 키가 아니라 **고른 변주 자체**(`Reservation.lastVariant`)를 든다(완료 시점엔 패턴·노드를 몰라 다시 고르면 콤보를 놓친다). 생성은 Pattern Studio › 2 패턴 만들기(연속 클립 묶음 + 다단 클립, `Templates/Combos/`, `.meta` 원본 표식으로 중복 금지). ⚠ 콤보 조각 클립은 끝에 제자리 복귀 꼬리가 있어 **다음 조각은 앞 클립의 칼질 직후와 이어진다** — 노드 End가 그 지점이다. 가이드: `docs/!Guides/Guide_ComboPattern.md`
  - **판정과 무관하게 재생**(docs/ComboAlwaysPlay, `Pattern.comboPlaysAlways`, 패턴마다 켠다 — 기본 꺼짐): 이동이 곧 안무인 콤보(물러났다 관통 등)용. 켜면 **변칙타·예정 시작도 콤보 변주**다(`KeySlashSet.Resolve` 한 곳). 노드 클립은 **입력과 예정 시각 중 먼저 오는 쪽에서 한 번만** 시작한다 — 무입력이면 `PatternHandler.OnComboNodeCue`(`KeySlashKind.Scheduled`, 커서 `ActivePattern.NextComboNode`)가 예정 시각에 낸다. ⚠ 옛 합 대체 재생(창 끝 + 감기)이 아닌 이유: 마지막 노드 창 끝 = `Deadline`이라 와인드업이 사라진다. 그 콤보가 판정 대상인 동안 헛손질·이미 시작한 노드의 늦은 입력은 `KeySlashInfo.Animates = false`(클립·적 반응·노드 임팩트 이펙트를 안 끊는다, 점수·대미지·변주 기록은 그대로). 예정 시작에서 적은 변주의 적 클립이 있을 때만 튼다(기본 맞는 동작은 적중 전용). 저작: `3 동작` 콤보 노드 선택기의 `판정과 무관하게 재생`.
  - **콤보의 노드 피해는 체력 바에 마지막 칼(임팩트)에 한 번에 보인다**(`EnemyDirector.HitShowTime`이 `HasCombo`면 임팩트) — 논리 체력은 여전히 판정 순간에 깎인다.
  - **콤보를 전부 정타로 치면 마지막 칼에 노드 전체의 칼질 면으로 한꺼번에 갈라진다**(docs/ComboAllCuts). 면은 패턴이 정의별로 든다(`Pattern.comboAllCuts` — 노드마다 자기 간격·맞는 동작 포즈에서 골반 로컬로 옮겨 마지막 노드 포즈에서 꺼낸다, `TryDeriveImpactPlanes`의 칼질 묶음 버전). 하나라도 정타가 아니면(`Reservation.allMatched`, `HandleFirstMiss`가 내린다) 마지막 노드 변주의 면이다. 굽기: `Pattern Studio › 4 절단`의 `전체 칼질 면 굽기`.
- **검 경로 분석**: `Pattern Studio › 1 클립 준비`이 칼끝 궤적으로 클립의 방향(키 1~9)과 임팩트를 추정하고(무기 본 커브가 없으면 먼저 굽는다), 결과를 **에셋 라벨**(`SlashKey1~9`·`SlashMulti`·`SlashNone`)로 남긴다 — Key Slash Tool의 `후보 (키 N)`이 그것을 읽는다. Key Slash Tool·Beat Clip Tool 마크 편집에 `자동 임팩트`(값만 채움). 계산은 `Pattern/Core/SlashPath`(테스트됨) 하나. ⚠ **키 자동 배정은 안 한다**. ⚠ 클립 이름의 방향 표기·기존 마크는 정답이 아니다 — 검증은 썸네일·프리뷰를 눈으로 본다. ⚠ 실측 칼끝은 60~130 m/s라 순간이동은 절대 속도가 아니라 이웃 대비 배수로 거른다. FBX 클립 복제(원본 표식으로 중복 방지)와 **제자리 재생 맞추기**(외부 팩 클립의 XZ Bake Into Pose → 참조 클립 값, 판정은 골반 실측 이동)도 여기 있다. ⚠ 공용 프리뷰 `ClipMarkPreview`는 `SampleAnimation`이 아니라 Animator + PlayableGraph(Apply Root Motion 꺼짐)로 샘플링한다 — `SampleAnimation`은 루트 모션을 분리한 휴머노이드 클립도 골격째 보내 게임과 다르게 보인다. 가이드: `docs/!Guides/Guide_SlashPathTool.md` · 상세: `docs/SlashPathAnalyzer/`

### 2. 판정 시스템
- `PatternHandler`가 판정을 담당한다. 윈도우(초): `perfectWindow`=0.05, `goodWindow`=0.10.
  **⚠ 이 둘은 씬별 직렬화 값이다** — 난이도의 손잡이가 코드가 아니라 씬에 있다. `Tutorial` 씬은 0.10 / 0.25를 쓴다(연습이라 넓다). 값을 바꾸면 `Deadline`(= 마지막 노드 + `goodWindow`)도 같이 움직이고, 그것이 임팩트 앵커라 **절단·사망 클립·카메라·히트스톱이 전부 그만큼 뒤로 따라온다** — 어긋나는 게 아니라 같이 움직이므로 안전하다.
- `JudgeInput`이 키 입력을 판정한다(§1-1의 세 갈래): `|Time.time − ExpectedTime| ≤ goodWindow`면 정타(링의 키)·변칙타(다른 키) — 둘 다 타이밍은 Perfect/Good로 나오고 진행한다. 창 밖은 헛손질(상태 불변). 창이 닫힌 노드는 `SkipMissedNodes`가 Miss로 넘긴다. **⚠ 예전의 "오답 인덱스 = 정체"는 폐기됐다.**
- 판정 결과 `JudgementResult`(Perfect/Good/Miss)는 색상·이펙트·캐릭터 액션의 분기 키로 쓰인다.
- **⚠ 패턴 실패의 뜻이 `StageMode.Loop`에서 달라졌다**(§16). 판정 자체는 한 줄도 안 바뀌었지만, 공격 패턴을 실패하면 **그 엔트리가 소비되지 않고 다시 나온다** — `PatternHandler`는 여전히 그것을 모르고 `ChartPlayer`가 `OnPatternComplete`를 듣고 정한다.
- **⚠ 지각 허용치가 노드마다 다르다 — 마지막 노드만 구조적으로 좁다.** 중간 노드는 아무리 늦어도 `Deadline` 전이면 입력이 먹고 진행되지만(늦은 만큼 Miss), 마지막 노드의 지각 허용치는 `goodWindow`(0.1초) 그 자체다 — 그 뒤엔 패턴이 이미 회수돼 **색도 소리도 없이 삼켜진다**. `PatternHandler.judgeGraceDuration`(기본 0 = 예전 동작)이 **회수만** 그만큼 미뤄 그 창을 넓힌다. **`Deadline` 자체는 안 민다** — 그것은 임팩트 앵커(§6·§11)라 밀면 절단·사망·카메라 정렬이 통째로 밀린다. 판정 결과도 안 바꾼다(늦으면 여전히 Miss). **뒤에 대기 패턴이 있으면 유예가 없고**(승계가 밀려 입력이 끝난 패턴으로 샌다) **연타도 제외**한다(입력 마감을 `MashInputDeadline`이 따로 든다). 곡 재생 중에는 대기 패턴이 거의 항상 있어 **사실상 튜토리얼용 손잡이**다.

### 2-1. 연타 노트 (MashNote)
- **아무 노드나 눌러 타수를 채우는 구간.** 뮤즈대쉬 샌드백 · 태고의 달인 연타. `Pattern.isMash` + `mashTargetHits` + `mashHitClips`. **`Attacker.Player` 전용**이고 지정 타수를 채우면 성공, 못 채우면 실패다.
- **⚠ 목표 타수를 `patternDatas`로 표현할 수 없다** — `OnValidate`가 중복 인덱스를 막고 노드는 9개뿐이라 20타를 20칸으로 못 적는다. 연타의 `patternDatas`는 **정확히 1칸**이고 그것은 **게이지(포커스 링)가 앉을 자리**를 뜻한다(`OnValidate`가 에러로 강제).
- **타수는 패턴이, 창은 채보가 든다** — `SongChartEntry.onsetTimes = [시작, 끝]` **두 값뿐**이다. 타수만큼 채우면 진실의 원천이 둘이 되어 어긋난 조합이 조용히 만들어진다. `Deadline = 끝 + goodWindow`가 그대로 성립해 **채보 스키마는 한 필드도 안 바뀌었다**.
- **⚠ 완료 시각은 언제나 `Deadline` 하나다**(성공이든 실패든). 타수를 채운 자리에서 완료하면 다음 패턴이 **같은 프레임에 승계**돼(§3) **초과 타격이 그 패턴의 입력으로 흘러 들어가 `AllCorrect`를 깬다**. `AddPattern`의 완료 가드가 연타를 빼는 것이 그 방어의 전부이고, 완료는 `ExpireOverduePatterns`만 한다.
- **타이밍 판정이 없다** — 창 안의 모든 타격이 `Perfect`다. 연타는 "언제"가 아니라 "몇 번"을 묻는다. ⚠ 그래서 **연타 구간은 점수 효율이 일반 패턴보다 좋다**(Good이 안 나온다) — 밸런스는 타수와 창 길이로 잡는다(판정으로 잡으면 "빨리 치면 손해"가 되어 연타가 아니게 된다).
- **⚠ 입력 계층의 두 가드를 건너뛴다**(§3): `connectedIndices` 중복 가드는 "같은 Point는 패턴당 한 번"이라 **2타부터 전부 삼키고**, 통과 노드 자동 인식은 대각선 입력 하나를 **두 타로 세게** 한다. 입력 라인도 안 그린다(연타는 획이 아니다).
- **시각 계층 셋이 갈린다**: 판정 영역은 **9개 전부 온전**(`ApplyHitAreas`), 노브도 **9개 전부**(`ApplyKnobVisibility`가 합집합에 9개를 통째로 넣는다), 가이드라인은 **끈다**(이을 순서가 없다). 게이지는 링 **하나**이고 `FocusRingView.SetLabel`이 남은 타수를 쓴다 — ⚠ 일반 패턴의 `IndexLabel`은 여전히 비활성이다(링이 둘 겹치면 숫자가 뭉개진다). 연타는 링이 하나라 그 근거가 성립하지 않는다.
- **점수는 이벤트 하나로 갈린다** — 목표 이내 타격만 `OnJudged`를 쏜다. 그 한 줄이 "**그 이상은 애니메이션만 나오고 점수는 안 오른다**"의 구현 전부다. `ScoreDirector`는 두 줄만 바뀌었다(총량·뺄셈 좌변이 `MashTargetHits`를 본다) — **⚠ 둘이 짝이라 하나만 고치면 달성도가 1을 못 넘거나 넘어 버린다.** `ScoreMath`는 한 줄도 안 바뀌었다.
- **타격 재생은 정렬 대상이 아니다**(§6의 전제가 없다 — 타격 시각을 플레이어가 정하므로 역산할 시각이 없다). `ImpactTime`을 정렬 앵커가 아니라 **재생 시작점**으로 써서 와인드업을 건너뛰고 **써는 구간만** 나온다. 클립은 리스트를 **번갈아** 돈다(`hitClips` 관용구, 커서는 패턴이 바뀌면 리셋). ⚠ `isSwing: true`여야 `ApplyHitStop`의 `swingActive` 가드를 통과한다. ⚠ 결투 거리 커브(§11-9)는 연타 구간에 구동되지 않는다 — 연타 중 플레이어가 미끄러지면 안 된다. 예전엔 `impactAuthored = 0`(→ `DuelCurveTime` `NaN`)이 공짜로 지켰지만, 결정타 이전 구간 구동이 생긴 뒤로는 **마무리 일격 예약이 있어 `PlayerCombatMover.ResolveCurveTime`이 `IsMash`로 명시적으로 뺀다**. ⚠ 연타는 **합(§6-1)을 못 쓴다**(타격마다의 동작은 `mashStrikes`가 맡는다, `OnValidate`가 에러로 막는다).
- **적은 타격마다 젖혀진다** — `EnemyDirector`가 `OnMashHit`을 구독해 `currentOpponent.PlayMashReaction(Pattern.EnemyHit)`. **새 슬롯을 안 만든다**(그 슬롯의 정의가 이미 "맞았는데 안 죽은 적의 리액션"이다). **⚠ 예약하지 않는다** — `Resolve`의 리액션은 확정이 칼보다 이르러서 미루지만, 연타는 맞는 순간이 곧 지금이다. **⚠ `Phase`를 안 건드린다**(`Recover`로 넘기면 견제·이동이 끊긴다). **⚠ 클립은 완주하지 못한다** — 초당 8타면 앞 ~0.12초만 보이고 다시 시작하므로 **젖혀지는 동작이 클립 맨 앞에 와야 한다**.
- **연타 실패는 물러나지 않고 제자리 패링**이다 — `ResolveRetreatDistance`가 창 판단을 건너뛰고 0을 돌려준다. 거리 0이 곧 패링이라는 규칙이 `EnemyView.Resolve`에 이미 있어 **`Pattern.EnemyParry`가 자동으로 골라지고 그림에 새 코드가 0줄**이다. 덤으로 `docs/FailConverge/`의 함정(재접근이 창에 안 맞춰져 기어가는 것)을 통째로 피한다.
- **히트스톱은 `minHitStopGap`이 대부분을 버린다 — 그게 의도다**(전부 멈추면 슬라이드쇼가 된다). 새 노브를 안 만들었고, `isMainImpact: false`라 절단을 밀지도 적을 얼리지도 않는다.
- **월드 이펙트도 타격마다 뜬다**(`EffectTiming.MashHit`). **⚠ 예약할 수 없는 것과 발사할 수 없는 것은 다르다** — `PatternEffectDirector.Fire`는 큐 하나만 받는 독립 메서드(앵커·풀·포즈·배속·소리·정지 동결이 전부 그 안)라 사건에서 바로 부르면 된다. `Opponent` 앵커가 원래 발사 순간에 조회되고 `bladeT`가 칼날을 따라가며 `Sfx`도 같이 난다. **⚠ 이 값은 enum 끝에 있어야 한다**(명시 정수가 없어 서수가 곧 직렬화 키 — 중간에 끼우면 기존 패턴의 모든 큐가 밀린다). **⚠ 조건은 `Always`만 유효**(타격 순간에는 성패 미확정). **⚠ 풀 크기가 유일한 실무 함정**이다(초당 8타 × 수명 = 동시 인스턴스).
- **⚠ 절단은 자동으로 따라오지만 마무리 일격은 창을 요구한다.** `EnemyDirector`는 성패 bool 하나만 보므로 `killOnSuccess` → `KillOpponent` → 임팩트 프레임 절단이 **한 줄도 안 고치고** 성립한다. 그런데 `playerAttack`은 패턴 종류와 무관하게 임팩트에 정렬 예약되므로 **창 끝에 마무리 베기가 들어오는데**, 초과 타격이 그 클립을 매번 처음부터 끊어 **칼이 안 지나갔는데 몸이 갈라진다**. 그래서 **연타 입력은 `Deadline − Pattern.MashInputDeadlineLead`에 닫힌다**(= `playerAttack`의 와인드업). **저작 필드가 0개다** — 와인드업은 이미 그 슬롯의 트림·임팩트·배속에 있고 `ClipSequence.AuthoredImpactSpan`이 뽑는다. **슬롯을 비우면 마감 = `Deadline`이고 마무리 일격이 없다**(분기가 아니라 데이터로 갈린다). ⚠ **링 수축도 이 마감에 맞춘다** — 창 전체로 그리면 아직 줄고 있는데 입력이 안 먹어 **링이 거짓말을 한다**.
- **`MashHitInfo`가 페이로드다**(`Template`·`PointIndex`·`Scored`·`Hits`·`Target`). 구독자가 다섯이고(캐릭터·히트스톱·게이지·적·이펙트) **`Template`이 실려 있어야** 적·이펙트가 `pendingTokens.Peek()`으로 "지금 판정 대상"을 다시 유도하지 않는다(§11-1의 부류). **연출 구독자는 `Scored`를 보지 않는다** — 초과 타격에도 모션·이펙트·적 반응이 전부 나온다.
- 저작: `Pattern Studio › 6 채보 배치`이 `연타 N타` 배지와 **`N타 / M초(마감까지) = X타/초`**를 찍는다(⚠ 창 전체가 아니라 마감까지다). `Pattern Studio › 5 이펙트`은 `MashHit` 큐를 타임라인에서 빼고 `타격마다` 배지로 표시한다.
- 상세: `docs/MashNote/`

### 3. 패턴 데이터 모델
**`Pattern`** (ScriptableObject, `PatternSpace`) — 패턴의 **'모양 원본'**. 진행 상태를 갖지 않는다.
- **교전 배치는 패턴이 든다**(`engageOffsets : List<Vector2>`, 임팩트 시점 플레이어 기준 결투 축 로컬 평면 m — `y`=앞, `x`=오른쪽). **⚠ 리스트 길이가 곧 교전 인원이다**(`EngagedCount`) — 인원을 따로 두면 "인원 3인데 오프셋 2개"가 표현 가능해진다. **비우면 마주보고 한 명**(예전 경로)이라 기존 템플릿 회귀 0. 자리 계산은 `Pattern/Core/EngageSlots`(asmdef·테스트됨)이고 **런타임과 짝 에디터가 같은 함수를 부른다**. ⚠ 저작 지점은 **짝 에디터의 배치 패드 하나**다(인스펙터는 읽기 전용 요약). ⚠ **연타와 다수는 같이 못 쓴다**(`OnValidate`가 막는다 — `PlayMashReaction`이 상대 하나만 젖힌다). 상세: `docs/PatternMultiTarget/`
- `PatternData[]`(각 `index` 0~8의 나열), `GetNodeType(position)`(0=Start, 마지막=End, 그 외=Progress), 그리고 **클립 슬롯들**(`PlayerAttack`·`PlayerParry`·`EnemyAttack`·`EnemyFeint`·`EnemyHit`·`EnemyParry`·`EnemyDeath` — 전부 `ClipAlignment`). 클립은 '모양에 종속된 정적 데이터'라 에셋에 두어도 원칙과 충돌하지 않는다.
- **노드별 콤보 변주**(`comboVariants`, docs/ComboPattern) — 비면 예전 동작. 정타에서만 쓰이고 고르는 곳은 `KeySlashSet.Resolve(KeySlashInfo)` 하나다(§1-1).
- 진행 상태를 에셋에 두면 같은 템플릿을 쓰는 두 패턴이 동시에 살아 있을 때 서로의 상태를 덮어쓴다 → 그래서 상태는 `ActivePattern`으로 분리.

**`ActivePattern`** (일반 C# 클래스) — 재생 중인 패턴 하나의 **런타임 상태**.
- `Template`, `StartTime`, 노드별 입력 시각, `CurrentPosition`, `AllCorrect`, `Deadline`, `ExpectedPointIndex`, `ExpectedTime`, `LastNodeTime`.
- `StartTime`은 **큐 투입 시각(SetPattern 호출 시각)으로 고정**한다. 입력 시각이 이 시점 기준 상대시간이라, 판정 대상으로 승계될 때 다시 잡으면 타이밍이 통째로 밀린다.
- `Deadline` = 마지막 입력 시각 + `goodWindow`. 넘기면 만료 처리(미완료면 `AllCorrect=false`).

#### 패턴 겹침 규칙 (중요)
- 채보는 **다음 패턴의 노드를 이전 패턴이 끝나기 전에 스폰**해야 한다 (스폰 리드타임 = `exposureDuration`, 기본 0.5초 > 엔트리 간 입력 간격 최소 0.4초). 0.5 > 0.4 이므로 겹침은 계속 발생한다. (포커스 링 전환 전에는 리드타임이 ≈1.0초여서 겹침이 훨씬 잦았다 — 줄었을 뿐 없어지지 않았으므로 아래 큐 구조는 그대로 필요하다.)
- 반면 **입력(판정) 시각은 겹치지 않는다.** 따라서 `PatternHandler`는 여러 패턴을 **큐(`activePatterns`)**로 들고 있되(연출/스폰 대상), **판정 대상(`JudgeTarget`)은 언제나 선두 하나**다.
- `SetPattern()`은 진행 중인 패턴을 **파기하지 않고 큐에 추가**만 한다. 판정 대상은 선두 패턴이 **완료/만료될 때 같은 프레임에 즉시 승계**된다.
- 포커스 링은 패턴별 소유자(`owner`)를 추적하며, 패턴이 완료/만료되면 그 패턴의 링만 즉시 회수한다.
- 상세: `docs/PatternOverlap/`

#### 입력 계층 규칙 (중요)
- 입력 경로는 `InputHandler.OnKeyPressed → PatternHandler.HandleKey` 하나다. 키 하나 = 공격 하나이고 **같은 키 두 번 = 두 번 공격**이다(예전 `connectedIndices` 중복 가드·`IsDragging`/`IsMouseDragging`·스트로크 개념은 획 긋기와 함께 삭제됐다).
- 키 입력마다 `OnKeySlash`가 **정확히 한 번** 나간다(가드 통과 후). `OnNodeConnected(index, 위치)`도 키 입력마다 난다(그 키 링 자리) — 이펙트·`WaitInputStep`·`TutorialDirector`가 듣는다.
- **⚠ `OnKeySlash`는 판정 이벤트(`OnNodeJudged`)와 완료보다 먼저 나간다** — `EnemyDirector`가 마지막 적중 키를 같은 프레임의 완료 디스패치 전에 알아야 절단 각도를 고른다.
- **⚠ 승계 직후에는 입력을 잠깐 안 받는다**(`PatternHandler.handoverIgnoreDuration`, 기본 0.08초). 완료(마지막 노드 판정)와 다음 패턴의 승계가 **같은 프레임**이라(`CompletePattern`), 마지막 타의 여운(더블탭·키 채터링)이 **그대로 다음 패턴 첫 노드의 입력**이 된다. ⚠ **정상 입력은 못 먹는다** — 엔트리 최소 간격이 0.4초라 다음 패턴의 첫 노드는 완료로부터 최소 0.2초 뒤에야 자기 창에 들어온다. ⚠ **연타는 제외**한다. 같은 노브가 같은 키의 연속 입력도 막는다(§1-1).
- 상세: `docs/KeyboardInputStuck/` · `docs/KeySlashCombat/`

### 4. 포커스 링 시스템
- `FocusRingView`(IPoolable): `Pool`(PoolKey.FocusRing)로 재사용. **입력해야 할 Point 자리에 고정된 채 크기만 줄어든다** — 링이 노브와 정확히 같은 크기가 되는 순간이 입력 타이밍이고, 그때 `OnArrived`를 발행한다.
- 크기: `focusRingStartScale`배에서 시작해 `endSize`(90x90, **노브 `Visual`과 같은 값이어야 한다** — 이게 어긋나면 "딱 맞았다"는 단서 자체가 거짓이 된다)로 수축. **보간은 선형이다** — 등속이어야 남은 시간이 크기로 정직하게 읽힌다. 이징을 넣으면 타이밍 판단이 왜곡된다.
- `PatternHandler`가 스폰을 스케줄링(`scheduledSpawns`)하고 활성 링(`activeFocusRings`)을 소유자별로 추적한다.
- **링은 이동하지 않으므로 화면 기하가 개입하지 않는다.** 스폰 리드타임 = `exposureDuration` 그대로이고, 행마다 속도가 갈리지 않는다. (예전 낙하 노드는 생성 Y·화면 경계로 행별 낙하시간을 역산했고, 포인트 간격을 700으로 넓히자 행 간 배수가 2.39~7.53으로 벌어져 깨졌다. 그 역산을 감싸던 `PatternHandler.ComputeFallDuration`은 본문이 인자를 그대로 돌려주는 한 줄만 남아 제거했다 — **그래서 굽기 툴이 씬 `PatternHandler`를 요구하지 않는다**.)
- 그 결과 `exposureDuration`이 **정확히 링이 보이는 시간**이 되고, 스폰 리드타임도 정확히 그 값이다.
- 판정된 링은 즉시 회수, 미입력으로 수축을 끝낸 링은 `OnFocusRingMissedArrival` 발행 후 회수.
- **같은 Point에 링이 둘 겹칠 수 있다(정상).** 한 패턴 안에서는 불가능하지만(`Pattern.OnValidate`가 중복 인덱스를 막는다), **이전 패턴의 마지막 노드와 다음 패턴의 첫 노드가 같은 Point**면 겹친다. 겹침 길이는 `exposureDuration`(0.5) − 엔트리 간 최소 입력 간격(0.4) = **최대 0.1초**이며, 실측상 채보당 7~28쌍. 크기(72 vs 120)와 색이 달라 구분되지만 **인덱스 숫자는 완전히 겹쳐 두꺼워 보이므로 `IndexLabel`은 비활성**이다.
- 상세: `docs/FocusRing/` (구 낙하 노드 설계: `docs/FallingNode/`)

### 5. 채보 시스템 (ChartGen)
- **`SongChart`**(ScriptableObject): `song`(AudioClip), `level`, `bpm`, `beatOffset`, `entries[]`. 각 `SongChartEntry`는 `template`(Pattern), `onsetTimes`(판정 절대시각), `exposureDurations`(노출시간), `spawnTimes`(스폰 절대시각 스냅샷), `enemyCue`(전투 지시).
- **도입부 + 반복부 곡**(docs/IntroLoopSong): `SongChart.intro`가 있으면 그것이 앞에 **한 번만** 나오고 `song`이 **반복부**다(비우면 예전 동작). `ChartPlayer`가 두 소스를 `PlayScheduled`로 **샘플 단위에 잇는다**(도입부 소스는 런타임 생성 — 씬 배선 0). 채보 시각은 도입부 시작이 0. ⚠ **둘 다 마디 정수배 · PCM · Preload**여야 한다(도입부가 어긋나면 반복부 첫 박부터 전부 밀린다). ⚠ **일시정지는 `ChartPlayer.PauseSong`/`ResumeSong`** — `timeScale = 0`이 DSP 시계를 안 멈춰서, 도입부 중이면 반복부 예약을 취소했다가 남은 샘플로 다시 건다. 굽기 툴은 **Loop 모드만** 도입부를 지원한다(`Intro Clip` 필드 · `반복 바퀴` 수 · 도입부 끝/바퀴 끝 경계선 · 경계를 넘는 미리듣기).
- **`EnemyCue`에는 `killOnSuccess`와 `projectile`만 있다.** 누가 휘두르는가(`Attacker`)와 임팩트 보정(`impactOffset`)은 **패턴이 소유한다** — 둘 다 모션의 성질이라(획 모양 → 스윙 → 역할·타이밍) 채보에 두면 같은 패턴이 엔트리마다 다른 값을 가져 어긋난 조합이 조용히 만들어진다. 여기 남은 둘은 반대로 진짜 채보 순간의 성질이다(같은 패턴이라도 이 엔트리에서만 죽이고, 이 엔트리에서만 투사체가 날아온다). `Pattern Chart Tool`은 패턴 소유 값을 **회색 읽기 전용**으로만 보여준다.
- **`SongChart.patternPool`**: 이 곡이 쓸 패턴 목록. **비우면 템플릿 폴더 전체**를 쓴다(기존 동작). 곡마다 어울리는 패턴이 다르므로 **선택은 채보의 성질**이고, 그래서 엔트리와 같은 에셋에 산다 — 다시 열어 재분석해도 같은 풀로 구워진다. 굽기 툴만 읽고 런타임은 안 읽는다.
- **`ChartPlayer`**: `GameSession.SelectedChart`(없으면 `debugChart`)를 오디오 재생 시각에 맞춰 순차적으로 `PatternHandler.SetPattern`에 흘려보낸다. **투입 판단은 `audioSource.time`이 아니라 `ChartTime`이다**(§16). 재생 가이드: `docs/!Guides/Guide_ChartPlayback.md`
- **`SongChart.beatsPerBar`(기본 4)는 런타임도 읽는다** — 재시도 되감기를 마디로 올림하는 선택지(§16)와 굽기 툴의 루프 규격 검사가 요구한다. ⚠ **`BeatGrid`는 마디를 모른다**(`subdivisionsPerBeat`만 안다) — 마디 계산은 툴과 런타임이 하고 그 struct는 Unity 비의존 순수 코어로 남는다.
- **`SongChart.authoredWith`(`ChartAuthoring`)는 저작 메타데이터다** — 굽기 툴이 어느 화면으로 열지를 정하고 **런타임은 읽지 않는다**(`patternPool`과 같은 성격). ⚠ **`StageMode`와 다른 물건이다**: 저쪽은 재생 방식, 이쪽은 저작 방식이며 **직교한다**. 기본값이 `Linear`라 기존 채보 17개가 지금 편집기로 열린다.
- **`countdownDuration`(`[Min(3f)]`, 기본 3초)은 곡 시작 전 대기 구간**이다. 두 가지를 겸한다 — ① **프리웜**(`EnemyDirector.PrepareStage`; 곡 도중 `Instantiate`가 한 번이라도 일어나면 히치 = 판정 손실) ② **카메라 인트로 창**(§7-2). 어느 쪽으로도 짧아져 좋을 게 없어 하한을 타입으로 못박았다. 시작 순간 `OnCountdownStarted(duration)`을 발행한다(프리웜 **뒤**라 구독자는 적이 배치된 무대를 본다).
- **굽기 툴은 모드가 둘이다**(`Pattern Studio › 6 채보 배치` 상단 토글 — **한 창에 담는다**: 창을 둘로 나누면 저장 검증이 복제되고 그중 하나만 고쳐진다). **중간 표현(`ChartEntryDraft`)과 저장 경로(`Save`)를 공유하고 그것을 채우는 방법만 다르다** — 그래서 `SongChart.entries` 스키마가 한 필드도 안 바뀌고 **런타임은 모드를 모른다**.
  - **`Linear`**(현행): 온셋 분석 → 그룹핑 → 라운드로빈 배정. **한 줄도 안 고쳤고 Linear 분기 안으로 격리만 했다** — 삭제하면 기존 채보를 다시 못 굽는다.
  - **`Loop`**(신규, `PatternChartWindow.Loop.cs`): **분석기가 아니라 스텝 시퀀서다.** 마디 격자(가로=스텝, **세로=마디 한 줄** — 한 줄로 늘이면 4마디만 돼도 가로 스크롤만 남는다) 위에 클릭으로 놓고 드래그로 옮긴다. **⚠ 분석이 성립하지 않는 이유**: §16의 재시도 드리프트가 온셋과 음악 트랜지언트의 대응을 지운다 — 대신 **격자 위에만 놓으면 밀려도 여전히 격자 위에 앉는다**.
    - **⚠ 드래프트가 `onsetSteps`(스텝 인덱스)를 진실의 원천으로 든다.** 초를 원천으로 두면 **BPM을 고치는 순간 배치가 격자 밖으로 밀린다**. `onsetSteps == null`이 곧 "이 드래프트는 Linear 것"이라 **별도 플래그가 없다**.
    - **엔트리 = (시작 스텝, 노드 간격, 템플릿)이고 온셋은 `start + i × gap`으로 자동 생성된다.** 그 덕에 격자 위에 있음과 **"노드 수 = 온셋 수"**가 구조적으로 보장돼, Linear에서 계속 나던 *"템플릿 노드 수가 이 그룹과 다릅니다"*가 **표현 불가능**해진다(그 검사는 Linear용으로 남는다). 불규칙 리듬은 행 편집에서 **스텝 단위로** 개별 이동한다.
    - **⚠ `level → subdivision` 매핑을 쓰지 않는다** — 격자 저작에서는 저작자가 해상도(`stepsPerBeat`)를 직접 고르고 `level`은 표시용 난이도로만 남는다.
    - **⚠ 캔버스가 `clip.length`에서 끝나지 않는다** — 루프 2~3바퀴를 쓰는 채보가 정상이라 마디 수를 저작자가 늘릴 수 있고, 곡 1바퀴 경계에 세로선만 긋는다.
    - **미리듣기**: 선택 마디부터 곡 재생 + 캔버스 재생 커서. 분석이 사라진 자리에서 *"이 리듬이 곡과 맞는가"*와 **루프가 균질한가**를 확인하는 유일한 수단이다. ⚠ 에디터 오디오는 공개 API가 없어 **리플렉션이 막히면 조용히 비활성되고 커서만 남는다**. ⚠ **온셋마다 클릭은 못 낸다** — 에디터 미리듣기 채널이 하나뿐이라 클릭이 곡을 잘라 먹는다.
- **Linear 굽기의 노트 수는 레벨이 직접 정한다** — 레벨 → 초당 노트 수(NPS, `ChartDensity`, Lv1~30 선형) → 목표 개수(첫~마지막 온셋 구간 기준). 칸당 가장 센 온셋(`BeatGrid.SnapStrongest`)을 후보로 두고 **세기 × 박 위치 가중**으로 솎는다(`OnsetThinner`). **⚠ 해상도(`LevelToSubdivision`)는 후보 범위만 정한다** — 예전엔 레벨이 해상도만 정해서 4분 격자가 90% 넘게 차 있었고 노트 수가 10/11·20/21에서 두 배로 뛰었다. **⚠ 솎기는 구간(`솎기 구간`, 기본 2마디)마다 같은 비율이다** — 세기가 절대 RMS 증가량이라 전역 상위 N이면 조용한 구간이 통째로 사라진다. 후보가 목표보다 적으면 경고만 한다(감지 임계를 몰래 낮추지 않는다). 밀도 노브는 툴 필드라 `SongChart`에 저장되지 않는다. **⚠ 그룹 기준은 격자 칸이 아니라 박이다**(`최대 그룹 갭(박)`, 기본 1, `OnsetGrouper.GroupByBeats`) — 칸 단위였을 때 해상도 경계마다 기준 시간이 절반이 되어 솎은 뒤 단독 온셋이 쏟아졌고(1노트 금지로 버려진다) **Lv10 247 → Lv11 134로 거꾸로 줄었다**. **⚠ 순서는 `후보를 악구로 묶기 → 솎기 → 소속 악구로 모으기 → 1개 남은 악구 보정`이다**(`OnsetPhraser`). 악구 = 솎기 **전** 후보를 그 갭으로 묶은 것이라 음악의 쉼표만 경계가 된다. 솎은 **뒤** 간격으로 묶으면 그룹 경계가 솎기가 낸 구멍에서 생겨 많이 솎는 낮은 레벨이 통째로 단독이 됐다(Lv1 목표 95 → 37). 1개 남은 악구는 목표 미달이면 같은 악구의 다음 후보로 채우고 아니면 비운다. 그 결과 **낮은 레벨일수록 패턴 안 노드 간격이 넓다**(Lv1 평균 2.9박 — 느린 획). '아래와 합치기' 경고는 드래프트의 악구 번호(툴 전용, 저장 안 함)가 다를 때만 뜨고, 번호가 없으면 같은 `GapSteps` 시간 임계로 폴백한다. 상세: `docs/ChartDensity/`
- **연타가 아닌 패턴은 노드 2개 이상이다**(`Pattern.MinNodeCount`). 1노트 패턴은 "이어 긋기"가 성립하지 않아 없앴다 — **분할기(`OnsetChunkSplitter`의 `minSize`)·템플릿 라이브러리·수동 쪼개기/배정·Loop 팔레트·저장 검증이 전부 같은 상수를 본다**(여러 곳에 2를 적으면 어긋난다). Linear 굽기는 1개짜리 자투리를 미리 피하고 **쉼표로 고립된 단독 온셋은 버린다**. 연타의 `patternDatas` 1칸은 노드가 아니라 게이지 자리라 예외다. 상세: `docs/NoSingleNotePattern/`
- **저장이 여섯 가지를 검사한다**(`ValidateForSave` — **두 모드 공유**). **지금까지 음악이 공짜로 보장해 주던 것**이라 Linear에서는 실측상 지켜졌을 뿐이고, 격자 저작에서는 즉시 깨진다:
  - **두 모드 모두 중단** ① 빈 채보 ①-0 **1노트 엔트리**(연타 제외, 위 규칙) ①-b **마지막 엔트리에 `killOnSuccess`가 꺼짐**(그러면 마무리 실루엣이 터지는 프레임에 적이 살아 있다 — 적 수가 처치 수와 같기 때문, §11-6) ② **마지막 엔트리가 통과 패턴**(실패해도 소비되어 마무리 실루엣 없이 끝난다 — ⚠ 이 강제가 그 경우를 **표현 불가능**하게 만들어 런타임 대비 코드가 0줄이다. `Attacker`는 패턴이 소유해 툴이 못 고치므로 자동 보정이 아니라 차단 + 안내다)
  - **Loop에서만 중단 · Linear에서는 경고**(`CheckSpacing`) ③ **인접 엔트리 입력 간격 < 필요치** ④ **큐에 패턴이 셋 오르는 노출**
  - **경고** ⑤ 곡 길이가 마디 정수배가 아니다(**코드로 고칠 수 없는 유일한 위험**이라 여기서만 잡힌다 — 루프마다 음악이 격자에서 밀리고 바퀴마다 누적된다. ⚠ `AudioClip`의 Compression Format 패딩이 원인일 수 있다) ⑥ 음수 스폰 시각
  - **⚠ ③④가 Loop에서 중단인 이유**: 어긴 채보는 *조금 이상한* 게 아니라 **재시도 취소가 하나만 회수하고 나머지를 흘려 적 배정이 영구히 밀린다**(§16).
  - **⚠ 그런데 Linear에서 막으면 안 된다.** 온셋이 음악에서 나오므로 그 값은 **지금까지 강제된 적이 없고 기존 채보에 0.25초 간격이 흔하다** — 막으면 **이미 있는 채보를 열어 한 글자 고치는 것조차 불가능**해진다(회귀 0이 이 개편의 전제다). 격자 저작에서는 반대로 저작자가 방금 놓은 것이라 그 자리에서 고칠 수 있다. **경고는 그대로 찍는다** — 그 채보를 `StageMode.Loop`로 재생하면 증상이 실제로 나므로 조용히 넘기지도 않는다.
  - **⚠ 필요 간격은 상수 0.4초가 아니라 런타임 노브에서 유도한다** — `max(handoverIgnore + 여유, exposure − goodWindow)`. **⚠ 그 값들은 씬의 직렬화 값이고 툴은 씬을 모른다**(§4가 그 의존을 일부러 없앴다) → **같은 기본값을 복제해 두고 검사 메시지에 가정한 숫자를 찍는다**(`GoodWindowApprox`가 이미 그 방식이다). 그것이 어긋남을 눈으로 보게 하는 유일한 방어다.
- **엔트리 행에 역할 뱃지가 붙는다** — **`공격`** / **`방어(실패 시 피격)`**. 공격 엔트리의 노트가 적 체력이 된다(§11-12). 사슬 행에 **`사슬 N/M · 체력 H`**(단독이면 `체력 H`), 합 엔트리에 **`합 N`**과 경고 둘(이 곡 BPM에서 박이 배속 1로 떨어지는 원소 · 적 공격 와인드업에 먹혀 안 나오는 적 합). 상단 요약 한 줄(패턴 수 · 공격/방어 · 마지막 판정 · 꼬리 · 최소 간격 · 마디 수).
- `chainKillRatio`는 런타임·씬·툴 세 곳에서 **삭제됐다**(체력이 대체한다).
- **굽기 툴(상세)**: `PatternChartWindow` — 음원을 온셋 분석(`ChartGen.Core`)해 채보를 굽거나 기존 SongChart를 편집/저장. 가이드: `docs/!Guides/Guide_PatternChartTool.md`. `Core`/`Tests`는 각각 asmdef 보유.
  - **`spawnTimes`는 저장 직전에 전부 재계산한다.** 굽는 시점의 스냅샷이라 낡을 수 있고, 씬 `PatternHandler`가 없으면 null이 되어 저장이 터졌다. 재계산 후에도 null이면 **몇 번 그룹인지 찍고 저장을 중단**한다 — 조용히 잘못된 채보를 쓰는 것보다 낫다.
  - 일괄 도구: `killOnSuccess` 전부 켜기/끄기 / 매 N번째만. `killOnSuccess` 기본값은 **켜짐**.

### 6. 캐릭터 액션 (CharacterActionPlayer)
- **⚠ (docs/KeySlashCombat) 공격 패턴의 결정타는 특별 처치일 때만 예약된다** — 그 외에는 마지막 키 베기가 마무리 일격이다(§1-1). 아래 결정타 정렬 규칙은 특별 처치·방어(`PlayerParry`)·연타 마무리에 그대로 적용된다.
- **⚠ 구독하는 것은 `OnJudgeTargetBegan`이다**(`OnPatternComplete`가 아니다 — 그 이벤트는 이 클래스에 배선돼 있지 않다). 판정 대상이 되는 순간 **패턴별 베기 클립(`Pattern.PlayerAttack`, 적이 공격자면 `PlayerParry`)을 예약**하고, 임팩트에서 와인드업만큼 역산한 시각에 시작한다. 슬롯이 비면 무연출이다 — 구 `SuccessAnimationClip` + 트림 4필드 폴백은 제거됐다(전 템플릿이 `ClipAlignment`로 이관 완료).
- **⚠ 실패해도 칼은 나간다 — 취소는 '맞는 패턴'에서만 한다.** 예약 시작이 **대개 마지막 노드보다 이르므로**(와인드업 실측 p50 0.26초 > `goodWindow` 0.1초), 첫 미스에서 예약을 버리면 **미스가 이를수록 클립이 통째로 사라지고 늦으면 나오는 비대칭**이 난다. 화면에 남아야 하는 사실은 "안 휘둘렀다"가 아니라 **"휘둘렀는데 막혔다"**다. **⚠ 그 경로에서 `RaiseSwingEnded`를 부르면 안 된다** — `swingActive`가 내려가 히트스톱 가드가 풀리고 칼날 트레일이 스윙 도중에 꺼진다.
- **⚠ 정렬은 실패 경로에서도 그대로 성립한다** — 미스는 `Deadline`을 움직이지 않으므로(오답은 패턴을 정체시키고 만료로 끝나며, 정답 노드 위의 타이밍 Miss는 진행만 한다) `impact = Deadline + ImpactOffset`이 불변이다.
- **⚠ 취소하는 경우는 둘뿐이고 둘 다 '맞는다'.** 피격(Hit) 클립은 **`Attacker.Enemy`**(막기 실패)와 **상호 공격**(`Pattern.CountersOnFail`, §11-10)에서만, 그것도 첫 미스 순간이 아니라 **`impactTime`에 예약해서** 재생한다(그때 적 칼이 닿는다). 그 외에는 `OnPlayerHit`이 안 나므로 **카메라 피격 큐(`PatternMiss`)도 체력 감소도 없다** — 그 실패의 화면상 사실은 "적이 막았다" 하나뿐이다(§11-2).
- **⚠ 두 배우를 맞추는 규칙 — 공유하는 것은 임팩트 순간 하나뿐이다.** 플레이어 공격과 적 클립(공격/패링/사망)은 길이도, 저작 배속도, 압축을 유발하는 제약도 다르다(플레이어는 다음 패턴까지의 여유, 적은 처치 확정~임팩트 간격). **배속이 같아질 이유가 없으므로 시작이나 끝을 맞추는 정렬은 원리적으로 성립하지 않는다.** 각 배우는 `Deadline + Pattern.ImpactOffset`이라는 **같은 절대 시각**에 **자기 임팩트 프레임**이 오도록 **자기 시작 시점과 자기 배속을 역산**한다(`ClipAlignment.ResolveScheduleStart` / `ResolvePlaySpeed`가 전부 `impactAlignTime`을 받는 이유). 시작·끝·배속이 서로 달라도 칼이 닿는 순간은 구조적으로 일치한다.
- **⚠ 배속은 클립 전체에 걸린다**(Animator Speed Multiplier). `ResolvePlaySpeed`는 **임팩트 이전** 구간만 보고 배속을 정하지만 그 값이 이후에도 적용된다 → **`ImpactTime`을 뒤에 찍을수록 마무리 동작까지 빨라진다.** 사망 클립에서 특히 직접적이다(§11-3).
- **정렬 앵커는 '임팩트 프레임'이다.** 칼날이 표적을 지나가는 프레임(`Pattern.AnimationImpactTime`, 클립 절대 초)이 **표적이 갈라지는 시각과 같은 식**(`Deadline + Pattern.ImpactOffset`)에 오도록 시작 시점과 배속을 역산한다 — 트림 끝을 `LastNodeTime`에 맞추던 예전 방식은 "칼은 지나갔는데 뒤늦게 갈라지는" 어긋남을 낳았다. 임팩트 **이후** 잔여 트림 구간은 같은 배속으로 이어 재생되어 마무리 동작이 뒤에 남는다. 미오서링(0 이하/범위 밖)이면 트림 끝으로 폴백. 오서링은 `Pattern Studio › 3 동작`(Start/**Impact**/End 세 마크). 상세: `docs/SliceImpactFrame/`
- `AnimatorOverrideController`로 단일 슬롯(`Attack`) 스테이트의 placeholder 클립을 런타임에 덮어쓴 뒤 그 스테이트를 `CrossFadeInFixedTime`으로 재생. Attack Layer는 휴지 시 웨이트 0, 재생 중 1, 종료 후 0으로 페이드.
- **합이 있는 패턴은 첫 노드에 이미 서 있어야 한다** — 합(§6-1)이 첫 노드부터 나오므로 `EnemyDirector.BindReservation`의 도착 마감이 연타와 같이 `firstNodeTime`으로 당겨진다(`Pattern.HasExchange`). **결정타 예약이 없는 키 베기 공격 패턴(콤보 포함)도 같다** — 첫 노드부터 칼이 나가므로 달리면서 베지 않게(docs/PatternStudio D3).
- **겹침 방지 배속**: 다음 패턴까지의 여유(`NextLastNodeTime`)보다 클립이 길면 `AttackSpeed`로 압축하되 `maxAttackSpeed`(기본 2.5) 상한. 상한으로도 안 담기면 다음 액션 CrossFade가 현재 액션을 끊는다(의도된 동작). 상세: `docs/CharacterAction/`
- **공격 종료 후 복귀**: (⚠ 다음 교전 출발이 상한에 걸리면 `CutForDeparture`가 트림 끝을 지금으로 당긴다 — §11-2 · docs/ArrivalSnap) 트림 끝(`actionEndTime`)은 재생 끝이 아니라 **복귀 시작점**이다(클립은 계속 재생되며 마무리 동작이 이어진다). 여기서 `AttackSpeed`를 1로 되돌리고, `recoveryHoldDuration` 동안 마무리 동작을 노출한 뒤(공통) **세 경로**로 갈린다 — ① 다음 공격이 `comboLinkWindow`(1.0초) 안이면서 `minRunExposure`(0.35초)보다 촘촘히 붙으면 **웨이트 1을 유지**한 채 바로 잇고(깜빡임 방지), ② `comboLinkWindow` 안이되 간격에 여유가 있으면 웨이트를 0으로 내려 **그 사이 Sprint(`Sprint_HS`)를 노출**한 뒤 다음 공격에서 다시 올리며(실측상 주 경로 ≈95%), ③ `comboLinkWindow` 밖(곡 공백)이면 **곧바로 Idle로 페이드**한다. ⚠ **납도(`Release`)는 제거됐다** — Idle이 칼을 든 자세라 넣을 일이 없다(애니메이터의 `Release` 스테이트는 남아 있지만 아무도 안 부른다). **Idle은 언제나 `Idle_Anim`이다** — `Awake`가 base Idle 스테이트(`Katana_Idle`)의 클립을 `endPoseIdleClip`으로 한 번 갈아 끼운다. 클립의 끝 포즈가 `Idle_Anim` 첫 프레임과 같으면(`CharacterActionPlayer.idleEndingClips` — 에디터 컨텍스트 메뉴 `끝 포즈 Idle 클립 계산`이 구워 둔 목록, 루프 클립 제외) **클립을 끝까지** 재생하고 그 순간 base Idle을 0초부터 재생, 웨이트를 즉시 0으로 내린다. 클립을 추가·수정하면 메뉴를 다시 눌러야 한다. 상세: `docs/IdleEndPose/` **base 로코모션 클립은 경로에 따라 갈린다** — 경로 ②는 Sprint, 경로 ③은 Idle로 코드가 base `Running Layer`를 CrossFade(`SwitchBaseState`). ⚠ **경로 ②의 Sprint는 '수렴 중일 때만' 참이다** — `SwitchBaseStateUnlessConverging`는 수렴 중에는 물러나므로, 이미 도착해 서 있으면(사슬처럼 이동이 0인 구간) Idle로 떨어진다. 안 그러면 제자리에서 다리만 젓는다. 옛 Release 설계: `docs/ReleaseRecovery/`
- **확장 포인트**: `OnSwingBegan` / `OnSwingEnded` — 스윙(베기) 트림 구간의 시작·끝. **성공 베기에서만** 발행되고(피격 클립은 제외), 트림 끝뿐 아니라 **인터럽트(연계·미스)에서도 종료가 나온다**. '칼을 휘두르는 동안'에만 붙는 연출은 이 이벤트만 구독한다.
- **⚠ 칼은 손 뼈에 붙어 있다**(`Player_KiraGirl`: `hand.R/WeaponSocket_R`, 칼집 `hips/WeaponSocket_Waist`, docs/PlayerModelSwap). **납도 자세·Release에서는 `WeaponHolder`가 월드 자세를 덮어쓴다**(docs/WeaponSheathe — 칼은 칼집 안 `SheathedBladeSocket`, 칼집은 `WeaponSocket_WaistSheathed`, Release는 옛 프리팹에서 구운 표, `Tools/Weapon Sheathe/Bake Player_KiraGirl`). ⚠ Animator 계층 안에서 `SetParent`로 옮기지 않는다 — 부모만 남기고 `LateUpdate`에서 자세를 쓴다. 클립에 구워진 `root/add_weapon_r/l` 커브는 옛 리그 경로라 새 모델에서는 바인딩되지 않는다 — 칼을 손 안에서 돌리거나 바꿔 쥐는 동작은 안 보인다. 에디터 툴(`WeaponBoneBaker`·`SlashPathAnalyzer`·키 세트 굽기)은 여전히 옛 프리팹·옛 뼈 이름으로 돈다.
- **칼날 트레일은 애니메이션 클립 이벤트가 켜고 끈다** — 코드가 관여하지 않는다. ⚠ **키 베기(§1-1)만 예외**다 — 이벤트가 없는 클립(MediumAttk1·2)이 있고 Start보다 뒤에 찍힌 이벤트는 준비 동작 동안 트레일을 안 켜므로, `HandleKeySlash`가 같은 메시지를 Animator 오브젝트에 보내 켜고 그 스윙의 `RaiseSwingEnded`(트림 끝·인터럽트)에서 끈다. 이벤트를 구독해 제어하던 `WeaponTrailController`는 그 방식으로 갈아탄 뒤 어디에도 배선돼 있지 않아 삭제했다. ⚠ 그래서 지금 `OnSwingBegan`/`OnSwingEnded`는 **구독자가 없는 확장 포인트**다(발행은 계속된다 — `swingActive` 플래그가 히트스톱 가드로 쓰이므로 발행 경로 자체를 지우면 안 된다). 옛 설계: `docs/WeaponTrail/`

### 6-1. 합 — 노드마다 재생되는 클립 (DuelStandoff)
- **⚠ (docs/KeySlashCombat) 플레이어 쪽 합은 꺼졌다** — 입력이면 키 베기(§1-1)가, 무입력이면 Idle이 대신한다(`CharacterActionPlayer`가 `OnExchangeCue`를 구독하지 않는다). 아래는 **적 쪽 합**과 신호 규칙으로만 유효하다. 특별 처치 예약 중에는 적도 합을 받지 않는다.
- **노드 i마다 두 배우가 짧은 공방(합)을 한 번 주고받는다.** 데이터는 `Pattern.playerExchangeClips` / `enemyExchangeClips`(원소 i = 노드 i, 0 … 노드 수 − 2). **마지막 노드에는 합이 없다** — 그 자리는 결정타(`PlayerAttack`/`PlayerParry`, 적은 `EnemyAttack`)가 든다. 결정타 정렬(§6)은 한 줄도 안 바뀌었다. ⚠ 예전의 리드인(마지막 클립 앞에 이어 붙여 비율 하나로 압축)은 **삭제됐다**(필드는 `FormerlySerializedAs`로 이관 — 쓰던 템플릿이 0개였다).
- **시작은 둘 중 먼저 오는 쪽이고 노드마다 정확히 한 번이다**(`PatternHandler.OnExchangeCue`, `ExchangeCueInfo`) — ① **입력**: 노드 i가 Good/Perfect인 순간 — 예정 시각보다 일찍 쳤으면 처음부터, **늦게 쳤으면 Impact까지 배속을 올려 따라잡아** 예정 시각에 시작했을 때와 같은 순간에 칼이 닿게 하고(Impact 뒤는 원래 박 배속), 못 따라잡으면(이미 지났거나 상한 초과) 늦은 만큼 시작선을 자른다(`ExchangePlayback`, 테스트됨) ② **대체 재생**: 그 노드의 Good 창이 닫힐 때(`NodeTime + goodWindow`)까지 입력이 없으면, **지난 시간만큼 앞으로 감아** 예정 시각에 시작한 것과 같은 프레임에서. **Miss 입력은 '입력 없음'으로 친다** — 그래서 어느 노드든 합은 반드시 나오고 박이 안 끊긴다(§6 "실패해도 칼은 나간다"의 연장).
  - **⚠ 타이머는 `PatternHandler` 하나다**(`ActivePattern.NextCueNode` 커서). `Update`에서 `ExpireOverduePatterns`보다 **먼저** 돌아 정체된 패턴도 만료 전에 남은 합을 다 낸다. 입력으로 노드 i를 내면 커서는 i + 1로 간다.
  - **⚠ 판정 이벤트(`OnNodeJudged`)와 나뉜 이유**: 체력(§11-12)은 "맞혔는가"를, 애니메이션은 "지금 합이 나가는가"를 묻는다. 섞으면 대체 재생이 체력을 깎거나 소비자마다 타이머를 하나씩 든다.
- **놓친 노드는 다른 클립을 재생한다 — 밀림 짝**(`ExchangeMissPair { player, enemy }`, 목록 = `ExchangeMissSet` 에셋). 플레이어가 밀리고 적이 밀어붙인다. 세트는 **패턴 지정(`Pattern.exchangeMissSet`) → 없으면 공용(`PatternHandler.defaultExchangeMissSet`, 씬 값) → 둘 다 없으면 합 원소 i**.
  - **지금까지 나온 짝과 다른 짝을 고른다**(`MissPairPicker`, 테스트됨) — 세트마다 '이번 바퀴' 기록이 있고(공용 세트는 모든 패턴이 공유), 다 돌면 새 바퀴를 열되 직전 짝은 새 바퀴 첫 번째에서도 뺀다. 기록 범위는 곡 하나(`PatternHandler.BeginSong`).
  - **⚠ 고르는 곳은 `PatternHandler` 하나다** — 짝 번호와 세트를 페이로드에 싣고, 플레이어·적은 같은 짝의 자기 쪽만 꺼낸다(`ExchangeCueInfo.ResolveClip`). 각자 고르면 다른 짝을 재생한다.
- **합의 Impact는 정렬 앵커가 아니라 따라잡기 기준이다** — 저작 툴에 Impact 필드가 있고(안 찍으면 트림 끝), 라이브러리의 Impact가 합·밀림 칸에도 연결·동기화된다(`BeatClipAssign.UsesImpact`; 견제만 제외). 추가 칼질(다중 히트스톱)은 합에서 안 쓴다.
- **길이는 박이다**(`ClipAlignment.beats`, `BeatClip`) — 배속 = `max(1, 자연 길이 / (박 × 60/BPM))`, **1 미만 금지**. BPM은 `ChartPlayer.Play` → `PatternHandler.BeginSong(bpm)`이 신호에 싣는다. 박이 다 지나도 아무것도 안 한다 — 클립은 트림 뒤로 이어 재생되고 다음 합이나 결정타가 끊는다.
- **⚠ 결정타가 이미 시작한 배우에게 온 합 신호는 버린다** — 결정타는 임팩트에서 역산해 예약되므로 와인드업이 길면 마지막 합 신호(특히 창 끝의 대체 재생)보다 먼저 시작할 수 있고, 그때 합이 끊으면 칼이 임팩트에 안 닿는다. 결정타가 늘 이긴다.
- **플레이어**(`CharacterActionPlayer`): 첫 합은 새 액션(블렌드 인 · 스윙 발행), 둘째부터와 결정타는 **이어지는 시퀀스**(`PlaySlot(continuesSequence: true)`). ⚠ 그 경로가 건너뛰는 다섯(복귀 스케줄 · 레이어 블렌드 · `hitStopped` · 스윙 재발행 · 헤드 리셋) 중 하나라도 빠지면 증상이 다 다르다. **게이트는 `exchangeActive && hasPending`**이다 — 결정타가 남아 있는 동안 복귀를 막고, 결정타가 없으면(빈 슬롯·첫 미스 취소) 합의 트림 끝부터 예전 복귀가 주인이 된다.
  - 합은 정렬 대상이 아니다(`impactAuthored = 0`) — 정지 예산도 결정타 것만 센다. **그래도 거리 커브는 합 구간에서 구동된다**(§11-9의 결정타 이전 시계) — 노드 자리마다 키를 찍으면 합마다 간격이 바뀐다.
- **적**(`EnemyView.PlayExchange`): 연타 리액션의 일반화 — 예약하지 않고 `Phase`를 안 건드리며 `reactionUntil`로 로코모션을 막는다. ⚠ **아직 시작 안 한 견제 예약만 지운다** — 공격 예약은 지우면 적이 안 휘둘러 막을 것도, 실패 시 피격도 사라진다. 교전 상대 전원이 같은 원소를 재생한다.
  - **방어 패턴에서도 노드마다 반응한다** — 적이 노드마다 치고(속성 공격) 플레이어가 받아낸다(수비). 적의 결정타는 그대로 `EnemyAttack`(임팩트 정렬). 와인드업이 첫 노드보다 길면 합이 안 나온다 — 굽기 툴이 경고한다. 상호 공격(§11-10)도 같은 규칙으로 성립한다.
  - **견제는 합이 있으면 첫 노드를 묻는다**(§11-4) — 앵커가 임팩트에서 첫 노드로 옮겨진다.
- **노드 합 이펙트**: `EffectTiming.NodeHit`(enum 끝) — 합 신호에서 `PatternEffectDirector.Fire`로 바로 발사한다(연타 경로). `NodeIndex` −1 = 모든 합 노드. 조건은 `Always`만. 대체 재생에서도 뜬다.
- **저작**: 클립은 `Pattern Studio › 박 라이브러리`이 라이브러리로 모은다(§6-2). `Pattern Studio › 3 동작`의 `합 [노드 i]` 칸(노드 수 − 1칸 고정) · 적 보조 `Exchange` · 미리보기 BPM/노드 간격 · `빈 칸 채우기`(무작위).
- 상세: `docs/DuelStandoff/` · 가이드: `docs/!Guides/Guide_CharacterActionTrim.md` §2-1

### 6-2. 박 클립 라이브러리 (BeatClip)
- **`Pattern Studio › 박 라이브러리`이 클립마다 몇 박인지 모은다** — `BeatClipLibrary`(`Assets/04. Datas/BeatClips/`) 하나에 트림 · 자연 박 · 지정 박 · **속성(공격/수비 플래그 — 둘 다 가능, `BeatClipRole` 명시 정수)**. 지정 박은 **최대 박(배속 ≥ 1)으로 클램프**되고 박 단위는 **0.25(16분음표)** 하나다 — 채보 격자는 레벨마다 다르지만(4분/8분/16분) 박 수는 레벨과 무관한 패턴에 살아서 가장 촘촘한 것에 맞췄다. **곡 검사**가 이 박이 배속 1로 떨어지는 곡을 센다.
- **계산은 `Pattern/Core/BeatClip` 하나다**(테스트됨) — 런타임과 툴이 같은 함수를 부른다.
- **배정은 속성으로 거른다**(`BeatClipAssign.RoleFor(slot, attacker)`) — 공격 패턴: 플레이어 합 = 공격 · 적 합 = 수비 / 방어 패턴: 반대 / 밀림 짝 플레이어 = 수비 · 적 = 공격 / 견제 = 공격. **패턴의 `ClipAlignment`에는 속성 필드가 없다** — 패턴 안에서는 슬롯이 곧 속성이다. `빈 칸 채우기`는 **무작위**(채운 칸은 안 덮는다, 한 번 안에서 중복 없음).
- **⚠ 패턴은 값을 복사하되 라이브러리와 연결된 채로 남는다**(`ClipAlignment.libraryEntryId` = `BeatClipEntry.id`, 절대 안 바뀌는 GUID). 라이브러리를 고치면 연결된 **모든 패턴·밀림 세트**가 따라 바뀌고(`BeatClipSync`, 클립 · 트림 · 저작 배속만 — 박은 슬롯 것) 콘솔에 로그가 찍힌다. **런타임은 라이브러리를 모른다** — 연결과 동기화는 에디터 전용이다.
  - **⚠ Start/Impact/End는 클립마다 Beat Clip Tool의 마크 편집에서 한 번 찍는다** — `Pattern Action Editor`는 클립을 직접 꽂지 않고 그 데이터를 골라(모든 슬롯, 정렬 슬롯은 속성으로 거르지 않는다) 슬롯에 넣는다. 정렬 슬롯·연타 타격은 Impact까지 연결·동기화되고(`BeatClipAssign.UsesImpact`), 합·밀림·견제는 Impact를 비운다. 액션 에디터에서 다듬어 Apply해도 라이브러리 원소에 쓰여 퍼진다. `패턴에서 마크 채우기`가 기존 패턴의 마크로 라이브러리를 채우고 값이 같은 슬롯을 연결한다.
  - **⚠ 어긋남은 저장하지 않고 매번 다시 계산한다** — 원소 삭제·에셋 저장 실패·반영 전 끊김이면 컴파일마다 경고 · 툴 배너 · 액션 에디터 표시가 고칠 때까지 남는다.
  - ⚠ 런타임 어셈블리는 에디터를 참조할 수 없어 `BeatClipLibrary.EditorChanged`(정적 이벤트)가 그 이음매다. 툴이 코드로 고친 경로는 `OnValidate`를 안 거쳐 `BeatClipSync.Notify`를 직접 부른다.
- 가이드: `docs/!Guides/Guide_BeatClipTool.md`

### 7-1. 카메라 연출 (Camera)
- **`CameraDirector`**: 카메라 연출의 유일 관리 지점. `PatternHandler`의 기존 이벤트만 구독하는 **순수 연출**(판정에 개입하지 않음). `EffectManager`와 같은 위치·같은 카탈로그 관례 — **연출 추가 = 카탈로그에 한 줄**.
- **`CameraCueCatalog`**: `CameraTrigger` enum(PatternSuccess/PatternMiss/PatternFailure) + `CameraCueEntry`(진폭·지속). 감쇠 곡선은 공식 `(1-t)²`, 주파수는 director 공용 값 하나 — 큐마다 나눌 만한 차이가 안 난다.
- **큐 시각은 화면에서 사건이 일어나는 순간에 맞춘다**: 성공/실패(표적 파괴)는 **`info.ImpactTime()`**(= `Deadline + Pattern.ImpactOffset`, §6·§11과 **같은 확장 메서드**), 피격은 `CharacterActionPlayer.OnPlayerHit`(= **적 칼이 닿는 `impactTime`**). **실패는 사건이 둘이라 큐도 둘이다.** ⚠ 단 `Attacker.Player` 실패는 안 맞으므로 `PatternFailure` 하나만 난다.
- **예약은 최대 하나**다 — 패턴 완료가 순차적이고 A의 Deadline(A 마지막노드 +0.1초)보다 B의 완료가 최소 0.4초 뒤라, 리스트가 필요 없다.
- **Perlin은 채널이 하나라 겹침이 합성되지 않는다.** 마지막 노드 미스면 두 큐가 0.1초 간격으로 확실히 붙으므로, 새 쉐이크는 타이머를 재시작하되 **진폭은 큰 쪽을 취한다**(덮어쓰면 세기가 뚝 떨어짐). **휴지값은 0이 아니라 씬의 현재 값**(`AmplitudeGain` 0.1)이라 `Awake`에서 캐시해 그리로 복귀한다.
- 상세: `docs/CameraDirection/`

### 7-2. 카메라 프레이밍 · 인트로 (CameraDirector)
`CameraDirector`가 하는 일은 **셋**이고 서로 다른 층에 산다 — **쉐이크**(노이즈 채널) / **프레이밍**(무엇을 담을지) / **인트로**(어느 vcam을 쓸지). 채널이 겹치지 않아 동시에 돌아도 간섭하지 않는다. **Cinemachine 타입은 `ApplyShake`·`ApplyFraming`·`IntroRoutine` 세 이음매에만 등장한다.** **세 기능은 각자 독립적으로 꺼진다** — 배선이 빠진 기능만 조용히 비활성된다.

**프레이밍** — 교전 상대가 있으면 플레이어와 함께, 없으면 플레이어만.
- **⚠ 카메라는 플레이어 후면 180° 안에 있는 동안 움직이지 않고, 넘으면 넘친 만큼만 따라 돈다**(`CameraDirector.KeepRearHemisphere`). 매 프레임 `DeltaAngle(플레이어 yaw, 리그 yaw)`가 `rearHalfAngle`(90°)를 넘으면 리그 yaw를 그 경계 쪽으로 `rearFollowSpeed`(360°/s, 0 = 제한 없음) 상한으로 옮긴다 — **등 뒤로 되돌리지 않는다**. 리그 yaw는 `AimRig`가 게임플레이 vcam의 `FollowOffset`(씬 값을 yaw만큼 돌린 것)으로 쓰는 값이고(같으면 정뒤), 시작 구도만 `shoulderYaw`(30°)로 비스듬히 선다. `rearHalfAngle = 180`이면 시작 구도에 고정된다. 그래서 사슬 구간·옆으로 바뀐 상대에서는 화면이 안 돌고, 반대편으로 돌아서면 경계(정측면)까지 끌려간다. **⚠ 컷이 아니라 연속 이동이라 `PreviousStateIsValid`를 건드리면 안 된다** — vcam 감쇠가 그 움직임을 부드럽게 만드는데, 끄면 매 프레임 순간이동이 된다. `lockActiveAngle`을 끄면 아래의 예전 추종이다. 상세: `docs/CameraFixedAngle/`
- **⚠ `GroupFraming.DollyRange.x`는 0이다** — −2였을 때 프레이밍이 거의 항상 그 하한에 붙어 실제 거리가 저작값(`FollowOffset`)보다 2m 짧았다. 거리 노브는 `Cam_ShoulderBack.FollowOffset`(현재 (0, 3.5, −11)) 하나다. ⚠ 씬 값이 기준이다 — `CameraDirector`가 시작 시 읽어 `gameplayBaseOffset`으로 캐시하고 매 프레임 yaw만큼 돌려 덮어쓰므로 **플레이 중 인스펙터 수정은 반영되지 않는다**.
- 씬 구성: `CameraTargetGroup`(`CinemachineTargetGroup`)이 게임플레이 vcam의 `TrackingTarget`, vcam에 `CinemachineGroupFraming`(`SizeAdjustment = DollyOnly` — Zoom이면 원근이 왜곡된다).
- **그룹은 `RotationMode = Manual`, vcam은 `BindingMode = LockToTarget`.** 이 조합이라 `FollowOffset`이 **그룹 오브젝트의 로컬 축**으로 해석되고, `CameraDirector`가 그룹 회전을 **플레이어 yaw로 몰아** 카메라 궤도가 등 뒤로 따라 돈다. ⚠ `GroupAverage`로 바꾸면 회전이 **멤버 배치에서 파생**돼 구도가 적을 따라 돌고, 상대 가중치 0 구간에서는 정의되지 않아 튄다. (예전 문서의 "반드시 `WorldSpace`" 규칙은 `GroupAverage`를 전제한 오진이라 폐기됐다 — 씬은 처음부터 `Manual`이었고 그래서 증상이 없었다.)
- **⚠ 카메라는 플레이어의 회전 속도를 복사하지 않는다.** `PlayerCombatMover.turnDuration`은 0.15초 — 캐릭터에는 옳지만 카메라가 따라 하면 상대가 무대 반대편으로 바뀔 때 **화면이 0.15초에 반 바퀴 돈다.** `CameraDirector.cameraTurnDamping`(0.45초)으로 `SmoothDampAngle`(각도 랩어라운드 + 속도 승계) 뒤따르고, **그 지연 자체가 "플레이어가 먼저 돌고 카메라가 따라붙는" 연출**이다.
- 멤버는 **고정 2칸**(0=플레이어 w=1, 1=상대 w=0~1). 넣었다 뺐다 하면 바운드가 계단식으로 튄다.
- 그룹 위치는 `GroupAverage`(가중 평균)이고 상대 가중치가 1이라 **화면 중심 = 플레이어와 상대의 평균 위치**다. `RotationComposer`는 데드존 없이(`DeadZone` 꺼짐, 감쇠 0.2) 그 점을 조준하고, `GroupFraming`(감쇠 0.3, `DollyRange` (0, 8))이 둘을 담을 만큼 물러난다.
- **⚠ 그룹 멤버는 루트가 아니라 골반 본이다**(`CameraDirector.frameAtHips`, 휴머노이드만 — 아니면 루트). 캐릭터 root가 **발바닥**이라 루트를 걸면 그룹 평균·바운드 중심이 발이 되고, 몸을 담으려면 `RotationComposer.TargetOffset.y`와 `GroupFraming.CenterOffset.y`를 따로 맞춰야 했다 — `GroupFraming`은 조준점을 모르고 바운드 중심을 화면 중앙에 두므로 둘이 어긋나면 싸운다. 골반에 걸면 **두 컴포넌트가 오프셋 0으로 같은 점(두 몸의 평균)을 본다** (`Cam_ShoulderBack`: `TargetOffset` 0 · `CenterOffset` 0 · `FollowOffset` (0, 3.5, −11) — 골반 앵커로 옮길 때 골반 높이 ≈0.9m만큼 y를 내렸고(4 → 3.1) 이후 거리를 늘리며 3.5로 조정했다). 앵커는 대상이 바뀔 때만 다시 찾는다(`SetOpponent`·`SetAmbusher`). ⚠ 거리 판정(`ResolveWeight`)은 여전히 루트로 잰다.
- **⚠ 현재 상대는 거리와 무관하게 언제나 담는다**(`alwaysFrameOpponent`, 기본 켜짐 — 대시 구간 11m에서도 둘 다 화면 안). 끄면 예전 거리식: `fullFrameDistance`(3m) 이하면 w=1, `dropoffDistance`(6m) 이상이면 w=0. 기습자 칸은 계속 거리식이다.
- **⚠ 대상을 갈아끼울 때 가중치를 0으로 리셋한다.** 가중치는 연속이지만 **대상 위치는 순간이동**한다(1m의 A → 6m의 B). 이월하면 그 감쇠 시간 동안 그룹이 6m 밖 한 점을 무겁게 껴안아 **카메라가 바깥으로 튄다.**

**인트로** — 곡 시작 전 로우앵글부터 훑고 올라가 게임플레이 구도로 고정.
- **두 도막**: ① `CinemachineSplineDolly` 주행(씬의 `IntroSpline`) ② `CinemachineBrain` 블렌드. 시각은 `ChartPlayer.OnCountdownStarted`에서 온다.
- **경로는 코드가 모른다.** 좌표·높이·곡률 전부 씬의 `SplineContainer`에 있고 코드는 `CameraPosition` 0→1만 민다. **`PositionUnits = Normalized`가 그 전제**라 어긋나면 경고를 찍는다(경로가 조용히 일부만 재생됨). 코드가 주는 건 속도 배분(`introEase`)뿐.
- **블렌드 시간은 `Brain.DefaultBlend.BlendTime`에서 읽는다**(`Time`이 아니라 — `Cut`이면 0을 돌려주는 실효값). 인스펙터에 두 번 적으면 *곡은 시작됐는데 카메라가 아직 움직이는* 상태가 된다. ⚠ 씬의 Brain 값이 런타임 값이 아니다 — `CameraDirector.angleBlendDuration`이 `Awake`에서 그것을 **덮어쓴다**(진실의 원천을 Brain 하나로 모으는 설계).
- **⚠ 인트로에는 컷으로 들어간다**(`brain.ActiveBlend = null`). **⚠ 한 프레임만 기다리면 안 된다** — Brain이 우선순위 변화를 알아채는 프레임이 호출 시점·실행 순서에 따라 밀려서(탐색 씬에서 넘어오는 경로는 **3프레임 뒤**), 한 프레임 뒤에 끊으면 *아직 없는 것을 끊는* no-op이 되고 그 뒤에 생긴 블렌드가 그대로 끝까지 돈다. 블렌드가 나타날 때까지 최대 `IntroCutGuardFrames`(8) 프레임 지켜본다. 안 그러면 Brain이 게임플레이 vcam에서 인트로로 **들어오는** 블렌드도 만드는데, 그동안 화면 구도는 아직 게임플레이 카메라의 것이라 **스플라인은 달리는데 어깨너머로 정면을 보고 있는** 그림이 된다. `travel` 식은 마무리 블렌드만 창에서 빼므로 들어오는 블렌드까지 같은 값을 먹으면 창이 두 번 깎인다 — 블렌드 2초 · 카운트다운 3초면 **인트로 구도를 한 프레임도 못 본다**. 블렌드가 0.4초일 때는 눈에 안 띄어 오래 숨어 있던 결함이다. 컷이 안 보이는 이유는 곡 시작이 어차피 검은 화면에서 열리기 때문(§9 `ScreenFader`). 상세: `docs/CameraFraming/Research_CameraIntroBlend.md`
- **끝점을 게임플레이 구도에 정확히 맞출 의무가 없다** — 차이는 블렌드가 흡수한다.
- 인트로 vcam은 TargetGroup을 안 쓰고(그래서 등 뒤 추적과도 무관하다) 플레이어를 `LookAt`으로 직접 본다(주인공이 플레이어고, 그룹을 공유하면 두 기능이 한 값으로 얽힌다). 노이즈도 안 붙인다. **휴지 우선순위는 −10** — 0이면 게임플레이 vcam과 동점이라 끝난 뒤 승자가 활성화 순서에 달린다.
- 상세: `docs/CameraFraming/` · 등 뒤 추적: `docs/CameraOverShoulder/`

### 7-3. 히트스톱 (HitStop)
- **`HitStopDirector`**: 히트스톱의 유일 관리 지점. `OnPatternComplete`만 구독하는 순수 연출. **성공(`AllCorrect`)에서만** `Deadline + ImpactOffset`(§6·§11과 같은 식)에 예약하고, 그 순간 두 배우에게 "멈춰라"를 지시한다. 예약은 최대 하나(`CameraDirector`와 같은 근거).
- **⚠ `Time.timeScale`의 금지에는 경계가 둘 있다**(§14의 마무리 실루엣과 §16의 일시정지). 규칙은 이렇게 읽는다 — **"판정이 남아 있고 오디오가 흐르는 동안"** 못 쓴다. §14는 **판정이 남아 있지 않아서**, §16은 **오디오도 같이 멈춰서** 예외를 얻는다(근거가 서로 다르고, 둘 다 되돌릴 책임만 남는다). 그 둘 밖에서는 아래가 그대로 유효하다:
- **⚠ `Time.timeScale`은 이 게임에서 절대 못 쓴다.** 판정·클립 정렬·표적 운동은 전부 `Time.time`인데 채보는 `audioSource.time`으로 돈다 — **오디오는 timeScale의 지배를 받지 않는다.** 시계를 내리면 게임 시계만 느려져 차이가 **영구 누적**되고, `perfectWindow`가 0.05초인데 통상 히트스톱이 0.05~0.10초라 **한 번으로 판정이 무너진다.** 그래서 멈추는 것은 **Animator의 Speed Multiplier**(`AttackSpeed`/`DeathSpeed`) 둘뿐이다. 판정·오디오·포커스 링·이동은 계속 흐른다.
- **두 배우 모두 '밀기'다**(캐치업 아님). 임팩트 시점에 정지 창 안으로 흡수할 잔여가 양쪽 다 없기 때문.
  - **플레이어**(`actionEndTime`·`recoveryEndTime += D`): 공격 클립은 임팩트가 트림 **끝** 근처라 임팩트 시점 잔여가 실측 **0.036~0.109초(10/10 패턴)** — 정지가 그보다 길어 압축할 시간이 음수다. 클립은 멈춘 자리에서 원래 배속으로 이어진다. **임팩트는 이미 지나갔으므로 §6 정렬은 안 깨진다** — 미는 것은 마무리 동작과 복귀뿐이고, 다음 공격은 자기 Deadline에서 독립 예약이라 제시각에 시작한다(줄어드는 건 Sprint 노출 시간뿐).
  - **적**(`burstTime += D`): 절단이 **임팩트 바로 그 순간**이라(§11-3) 잔여가 **0**이다 — 안 밀면 멈춘 프레임에 몸이 갈라져 정지가 안 보인다. 사망 클립은 `DeathSpeed = 0`으로 얼렸다가 해제 시 원래 배속으로 이어진다.
  - **⚠ `EnemyDirector.TickPendingKills`는 `LateUpdate`에 있다.** 절단 시각과 히트스톱 발사 시각이 **같은 임팩트 프레임**이라, 둘 다 `Update`에 있으면 스크립트 실행 순서에 따라 정지가 걸리기 전에 몸이 갈라진다. `HitStopDirector.Fire`(Update)가 `burstTime`을 민 뒤에 보게 만드는 순서 보장.
  - **한쪽만 멈춰도 타격감은 성립한다.** 사망 클립이 없는 패턴은 적이 빠지고 플레이어만 멈춘다.
- **연출 토글**: `HitStopDirector.hitStopEnabled`, `CameraDirector`의 `shakeEnabled`/`punchEnabled`/`framingEnabledOption`/`introEnabled`. 전부 인스펙터 bool이며 끄면 해당 층만 죽고 나머지는 그대로 돈다(배선 누락 시 조용히 비활성되는 기존 규율과 같은 결).
- **`EnemyView.ApplyHitStop`은 새 `burstTime`을 반환하고 `EnemyDirector`가 그걸로 `PendingKill.burstTime`을 갱신한다.** 배속은 뷰가, 시각은 디렉터가 드는 구조라 **갱신을 빠뜨리면 클립이 도는 중에 먼저 갈라진다.**
- **⚠ 카메라는 정지 창 동안 완전히 언다**(`CameraDirector.HoldForHitStop`). 순서가 요구 그 자체다 — ① 진행 중인 쉐이크를 즉시 끄고 ② 잠그고 ③ **해제된 다음에** 큐가 나간다. 멈추는 순간 화면이 흔들리면 "멈췄다"가 아니라 "끊겼다"로 읽힌다.
  - **잠금 = `CinemachineBrain.enabled = false`.** 그래야 카메라 Transform이 마지막 값에 굳는다 — 프레이밍 갱신만 멈추면 감쇠(`PositionDamping` 1.0)가 남은 오차를 계속 따라가 여전히 흐른다. Brain이 없으면 프레이밍·쉐이크 정지만으로 **부분 잠금**이 된다.
  - **큐는 버리지 않고 미룬다.** `CameraDirector`와 `HitStopDirector`의 `Update` 실행 순서는 보장되지 않아 큐가 먼저 시작됐을 수 있다 — 잠금 진입 시 진행 중인 큐가 있으면 그 트리거를 지연 큐로 옮기므로 **어느 순서로 돌든 결과가 같다**.
  - ⚠ `OnDisable`에서 반드시 Brain을 되살린다. 잠금 도중 꺼지면 **카메라가 영구히 굳는다**.
  - `HitStopDirector`는 창을 **알려 줄** 뿐 카메라를 직접 안 만진다 — Cinemachine 호출은 전부 `CameraDirector` 안에 남는다.
- **카메라 펀치는 `CameraDirector`가 낸다**(`CameraCueEntry.punchFovDelta`/`punchDuration`, "연출 추가 = 카탈로그 한 줄"). `HitStopDirector`는 카메라를 안 만지고, `CameraDirector`는 애니메이터를 안 만진다 — 각자 자기 층. 펀치는 **`Lens.FieldOfView`에만** 건다(돌리에 걸면 매 프레임 도는 `GroupFraming`과 싸운다). `DollyOnly`의 "Zoom 금지"는 상시 프레이밍 경고지 0.1초 전환 얘기가 아니다.
- **월드 이펙트도 같은 창만큼 언다**(§7-4). `PatternEffectDirector.ApplyHitStop`이 활성 뷰의 `simulationSpeed`를 0으로 내렸다가 각 큐의 `speed`로 되돌린다 — **복귀값을 뷰가 드는 이유**는 큐마다 배속이 다르기 때문. 캐릭터가 멈췄는데 스파크만 흐르면 "멈췄다"가 아니라 "캐릭터만 렉 걸렸다"로 읽힌다. 여기서도 `HitStopDirector`는 파티클을 직접 안 만진다.
- **⚠ 남은 이음매**: `SlicePiece`(표적 조각)는 닫힌 식이라 안 멈춘다. 표적 절단이 임팩트 바로 그 순간이라 캐릭터가 멈춘 동안 조각만 날아간다. 0.08초라 안 보인다고 보고 뺐다 — 보이면 그때 붙인다. 적 사망 폭발(`burstTime`)은 정지 창 **끝**으로 밀리므로 조각이 정지 중에 날아갈 일은 없다.
- 상세: `docs/HitStop/`

### 7-3-1. 한 클립 안의 다중 히트스톱 (MultiHitStop)
- **여러 번 베는 클립은 칼질마다 멈춘다.** 저작 모델은 하나다 — **`ClipAlignment.ImpactTime`은 언제나 '마지막 베기'**에 찍고(그게 절단·사망·카메라의 정렬 앵커), 그 **이전**의 칼질들을 `extraImpactTimes`(클립 절대 초)에 찍는다. 마지막 베기 이후의 마크는 런타임·툴 양쪽에서 버린다 — 남기면 **몸이 갈라진 뒤에 화면이 멈춘다**.
- **⚠ 정지 시간은 어디선가 나와야 한다.** 정지 N회 × `hitStopDuration` = **F** 동안 클립이 안 흐르는데 마지막 베기는 여전히 `Deadline + ImpactOffset`에 도착해야 한다. 방법 둘을 **같이** 쓴다:
  - **예산(주 경로)** — 재생을 **F만큼 일찍 시작**한다(`pendingScheduleStart`·시작 배속 양쪽에서 뺀다). 배속을 안 건드려 모션이 안 뭉개진다.
  - **따라잡기(보정)** — 정지 해제마다 `남은 임팩트 스팬 ÷ 남은 실시간`으로 배속 재계산. 스톱이 버려지거나 창이 모자라도 **자기 수정**된다.
- **⚠ 임팩트 이전 정지는 복귀 스케줄을 밀지 않는다.** §7-3의 '밀기'는 임팩트가 이미 지나갔을 때만 옳다 — 이전에 밀면 마지막 베기가 절단보다 늦는다. `CharacterActionPlayer.IsBeforeImpact()`가 두 경로를 가른다.
- **⚠ 추가 스톱은 적을 얼리지 않는다.** 적의 공격·사망 클립도 **같은 `impactAlignTime`에 정렬**돼 있는데(§6·§11-3) 적에게는 예산도 따라잡기도 없다 — 함께 얼리면 적 쪽 정렬만 밀린다. 마지막 베기(메인)에서는 예전처럼 전원 정지한다. **카메라·파티클은 추가 스톱에서도 얼린다**(정렬을 안 들고 있고, 캐릭터만 멈추면 "렉"으로 읽힌다).
- **⚠ 절단을 미는 것은 메인 하나뿐이다** — `EnemyView.ApplyHitStop(..., pushBurst)`. 스톱마다 밀면 3회에 0.3초, **몸이 갈라지는 순간이 마지막 칼질보다 한참 뒤**가 된다.
- **칼질 시각을 아는 것은 배우뿐이다.** 클립 초를 월드 시각으로 바꾸려면 그때의 실제 배속이 필요하다 → `CharacterActionPlayer.OnExtraImpact(float)`가 알리고 `HitStopDirector`가 예약한다. **한 번에 하나씩** 발행한다 — 미리 다 발행하면 첫 정지 시간만큼 나머지가 이르게 터진다. "얼마나 · 누구를 멈출까"는 여전히 디렉터 하나가 정한다.
- **`HitStopDirector.HitStopDuration`은 꺼져 있으면 0을 돌려준다** — 그래야 "예산만큼 일찍 시작했는데 안 멈추는" 어긋남이 원천 소멸한다. 예약은 이제 **리스트**다(한 패턴이 스톱을 N개 낸다 — "최대 하나"의 전제가 바뀌었다). 너무 촘촘한 예약은 `minHitStopGap`으로 **버린다**(연장하면 "여러 번 끊김"이 아니라 "한 번 길게 멈춤"이 되어 목적과 반대다).
- 저작: `Pattern Studio › 3 동작`의 `+ Mark Extra` · 타임라인 `◆ N타` 배지 · **정지 예산 표시**(F > 0.3초면 경고 — 엔트리 간 최소 간격이 0.4초라 그 위로는 대부분의 채보에서 창을 넘긴다).
- 상세: `docs/MultiHitStop/`

### 7-4. 패턴별 월드 이펙트 (PatternEffect)
- **`Pattern.effectCues`(리스트)가 소유한다.** 큐 하나가 "**언제 · 어디에 · 어떤 조건에서** 무엇을 재생할지"를 스스로 든다(`PatternEffectCue`, `Pattern/Core`). **슬롯이 아니라 리스트인 이유**: 개수와 시점이 코드가 아니라 저장 단계에서 정해진다 — `ClipAlignment` 슬롯들과 성질이 다르다(클립은 배우당 하나씩 재생되지만 이펙트는 동시에 여럿 뜬다).
- **조건은 판정 결과가 아니라 적의 반응 클립을 따라간다**(`Always`/`Success`/`Parry`/`Evade`). 막는 모션이면 스파크가 튀고 뒷구르기면 아무것도 안 튄다 — **칼이 만났느냐**가 화면에 남는 사실이기 때문. **네 값이 다섯 경우를 덮는다**: `attacker`가 패턴의 성질이라 같은 값이 역할에 따라 다른 의미를 가져도 한 에셋 안에서 섞이지 않는다(`Attacker.Player`의 `Success`는 베는 이펙트, `Attacker.Enemy`의 그것은 받아친 스파크, `Evade`는 피격).
- **"뒷구르기는 무연출"은 큐를 안 만드는 것**이지 코드 분기가 아니다.
- **⚠ 패링/회피는 기존 이벤트로 알 수 없다** — `EnemyDirector.OnEnemyReacted(Pattern, EnemyReaction, impactTime)`가 그것만을 위해 있다. 반응 판정은 `EnemyView.Resolve`의 `parried` 식과 **같은 `retreat` 값**을 보고, 확정이 아니라 **임팩트 시각**을 실어 보낸다(`OnEnemyKilled`/`OnEnemyBurst`가 갈린 것과 같은 이유). 실패를 한 덩어리로 보면 **적이 구르는 동안 허공에서 스파크가 튄다**.
- **시각 기준점 다섯**(`PatternStart`/`FirstNode`/`Node[i]`/`LastNode`/`Impact`) ± `timeOffset`. 전부 `PatternQueuedInfo`에서 나오며(`NodeTimes` 포함) **새 시계를 만들지 않는다**. 그래서 `PatternEffectDirector`는 **`OnPatternQueued` 하나만 구독해 예약을 다 만들고**, 조건만 나중에 채운다(성패는 마지막 노드에서, 반응은 그 직후에 정해지므로 **예약 시점과 조건 확정 시점이 구조적으로 다르다**).
- **⚠ `HitStopDirector`의 "예약 최대 하나"를 쓸 수 없다** — 그 근거는 시각이 임팩트 고정이라는 것인데, 큐는 `PatternStart`까지 앞당겨져 **앞 패턴의 임팩트 큐와 다음 패턴의 시작 큐가 겹친다**(리드타임 0.5 > 간격 0.4).
- **⚠ 결과 조건 큐는 `LastNode`보다 이른 시각에 걸 수 없다**(미래를 앞당겨 보여 주는 셈). 런타임은 조용히 폐기하고 `OnValidate`·툴 타임라인이 잡는다.
- **앵커 넷**(`ImpactAnchor`/`Player`/`PlayerWeapon`/`Opponent`) + `follow`(자식으로 붙어 따라감). `Opponent`는 **발사 순간에** 조회한다(§11-1 — 큐 시점엔 미배정). **`PlayerWeapon`은 안쪽 칼날 노드**를 배선한다(동명 2단 — 트레일 클립 이벤트가 붙은 그 노드다).
- **칼날은 점이 아니라 선분이다** — `bladeT`(0=손잡이, 1=칼끝)로 비율로 집는다. **축은 추측하지 않고 유도한다**: `BladePath`가 칼 렌더러 `localBounds`의 **최장 축 = 날 길이** 규칙을 쓰며(`MeshSliceBakerWindow.SampleWeapon`과 동일), 런타임과 저장 툴이 **같은 클래스**를 공유한다. 계산은 스폰 때 한 번이고 이후 추종은 부모 관계가 공짜로 한다.
- **⚠ 패턴인풋 노드(Point) 자리는 앵커가 아니다** — 루트 Canvas가 `ScreenSpaceOverlay`라 그 좌표는 월드가 아니다(§7-5). 노드 자리 이펙트는 기존 `EffectManager` 관할이며 이 시스템은 침범하지 않는다.
- **⚠ `NodeTimes`는 '예정'이지 '실제'가 아니다.** 늦게 눌러도 안 밀린다. 입력 순간에 정확히 붙는 연출은 판정 이벤트를 쓴다.
- **사건에 붙는 타이밍이 둘이다** — `MashHit`(연타 타격마다)과 `NodeHit`(합이 나가는 노드마다, §6-1). 둘 다 예약하지 않고 사건에서 `Fire`로 바로 발사하며 조건은 `Always`만 유효하다. ⚠ 연타 경로는 `Timing == MashHit`으로 걸러야 한다(`IsEventDriven`만 보면 `NodeHit` 큐까지 쏜다).
- **노드마다 칼이 닿는 순간은 `NodeImpact`다**(docs/NodeImpactEffect) — `OnKeySlash`에서 적중(정타·변칙타)이면 그 입력의 `KeySlashPlayback.Resolve(...).ImpactAt`(+ `timeOffset`)에 예약한다(변주는 `EnemyDirector.KeySlashSet`의 `Resolve(info)` — 플레이어 베기·적 맞는 동작과 같은 함수·같은 입력). **다음 입력이 오면 아직 안 뜬 예약을 버린다**(그 베기가 끊겨 칼이 안 닿는다 — 적 반응 취소와 같은 규칙). 조건은 **노드 결과** `Matched`(정타)·`OffKey`(변칙타)·`Always`(적중 전부)만 유효하고, 노드 결과는 `NodeImpact`에서만 유효하다(`PatternEffectCue.IsConditionValidForTiming` — 패턴 결과 `Parry`를 변칙타에 재사용하지 않는다). 놓친 노드 조건은 없다(필요하면 enum 끝에 추가). ⚠ 세 값 모두 enum 끝에 붙었다(서수가 직렬화 키).
- 뷰는 `CanvasEffectView`를 **그대로 재사용**한다(월드 경로 `SetWorldPose`/`SetSpeed` 추가). 이름이 Canvas인 채 남은 것은 **프리팹 스크립트 참조가 클래스명에 묶여** rename이 기존 이펙트를 통째로 깨기 때문. ⚠ `MainModule`은 구조체 사본이라 **되대입해야** 배속이 반영되고, 풀 재사용이라 **반납 시 부모·크기·배속을 원복**해야 한다(안 하면 따라가기 이펙트가 앵커와 함께 파괴되고 다음 큐가 이전 배속을 물려받는다).
- **큐는 그림뿐 아니라 소리도 든다**(`PatternEffectCue.Sfx`). 패턴마다 다른 임팩트음이 필요한데 `SfxTrigger` enum은 **키를 코드가 정해** 패턴 수만큼 못 늘린다(`SliceSet`이 enum 카탈로그를 안 두는 것과 같은 지점). 큐에 얹으면 **시각·조건·개수·툴 타임라인이 전부 공짜로 따라온다** — 새 시계도 새 저작 화면도 없다. 조건이 소리에 더 직접적이다: `Success`(Player) 촥 / `Success`(Enemy)·`Parry` 챙 / `Evade`는 **큐를 안 만들어** 무음.
  - **`IsUsable`이 `prefab != null || sfx != null`이다.** 이 값을 보는 곳이 예약·프리웜·툴 목록·툴 경고 **전부**라 여기만 넓히면 나머지가 따라온다. ⚠ 그래서 **`cue.Prefab`을 역참조하는 모든 지점에 null 가드가 필요하다**(프리웜·`OnValidate` 경고·툴 프리뷰 — 이번 확장의 유일한 회귀 지점).
  - **⚠ `Fire`는 소리가 먼저다.** 소리는 2D라 앵커가 필요 없는데 앵커 가드가 앞에 있으면 소리 전용 큐가 통째로 죽는다.
  - **⚠ 히트스톱은 소리를 안 얼린다.** 파티클은 `simulationSpeed = 0`으로 얼지만 오디오는 원래 `timeScale` 밖이고(§7-3), 타격감으로도 **멈추는 그 순간**에 울리는 것이 맞다 — 재생 중 끊으면 "정지"가 아니라 "소리가 끊겼다"로 읽힌다.
  - **⚠ 소리 큐가 하나라도 있으면 §7의 공용 `SfxTrigger.PatternImpact` 폴백이 물러난다**(`Pattern.HasSfxCue`). 안 그러면 둘 다 임팩트 시각이라 한 소리로 뭉쳐 들리고 저작자가 원인을 못 짚는다. 타이밍이 `Impact`인지까지는 안 본다 — **"소리를 직접 설계한 패턴"이라는 사실 하나**로 가르는 편이 규칙으로 단순하다.
  - **툴 프리뷰는 소리를 내지 않는다** — `ParticleSystem.Simulate`는 되감기가 되지만 오디오는 안 된다. 스크럽마다 소리가 튀면 저작을 방해한다(타임라인 막대로 시각만 보여 준다).
- **저장**: `Pattern Studio › 5 이펙트` — 패턴 진행 전체 타임라인 + 애니메이션·파티클 동시 프리뷰(`ParticleSystem.Simulate`라 **되감기가 된다**) + 칼날 경로 폴리라인(우클릭으로 그 프레임 시각을 `timeOffset`에 집기). 가이드: `docs/!Guides/Guide_PatternEffectTool.md` / 상세: `docs/PatternEffect/`
- **이펙트 라이브러리**(docs/EffectLibrary, `EffectLibrary` SO · `04. Datas/Effects/`): 원소 본체는 `PatternEffectCue` 그대로이고, 큐는 값을 복사하되 `libraryEntryId`로 연결된 채 남는다(§6-2 관용구). **라이브러리가 소유 = "무엇을"**(프리팹·소리·크기·배속·**풀 크기**, `EditorApplyLibraryValues` 하나) · **큐가 소유 = 이름·앵커·위치 보정·조건·시각**(원소 값은 놓을 때 기본값). 반영은 툴 버튼(`저장 · 패턴에 반영`)이 직접 한다 — 정적 이벤트 배관 없음. **풀 크기의 주인은 라이브러리**다 — `PatternEffectDirector.library`가 원소 전부를 프리웜하고 `prewarmPatterns`는 연결 안 된 큐용으로 남았다. 배치는 `5 이펙트` 팔레트에서 고르고 타임라인 클릭(가장 가까운 기준 눈금에 붙음, 노드 칼 닿음 `n′` 포함) · 막대 드래그 이동(Shift = 기준 갈아타기) · `Delete`/우클릭 메뉴(채보 툴 Loop와 같은 손놀림, `PatternEffectWindow.Library.cs`).

### 7-5. 게임플레이 카메라는 한 대다
- **게임플레이 vcam은 `Cam_ShoulderBack` 하나**(씬 우선순위 10)이고 `CameraDirector.gameplayCamera`가 가리킨다. 앵글 교체(`CameraAngleSwitcher`)와 측면·보조 vcam은 폐기됐다(설계 기록: `docs/CameraSwitch/` · `docs/CameraFixedAngle/` 5차).
- **우선순위는 씬이 든다** — 예전에는 스위처가 런타임에 0번을 10으로 올렸다. 10은 인트로(20)·시퀀스 샷(`CameraShotStep`, 15)에 지고 인트로 휴지값(−10)은 이긴다.
- **카메라를 마음껏 움직여도 되는 구조적 이유**: 루트 Canvas가 **`ScreenSpaceOverlay`**라 패턴인풋·포커스 링·가이드라인이 카메라와 완전히 독립이다. **카메라가 돌아도 플레이어가 봐야 할 것은 1픽셀도 안 움직인다.**
- **⚠ 쉐이크·펀치는 `brain.ActiveVirtualCamera`(live vcam)에 건다** — 게임플레이 vcam은 한 대지만 인트로·시퀀스 샷이 live일 수 있다. 휴지값(Perlin 진폭·주파수, 렌즈 FOV)은 **대상별로 캐시**하고, 대상이 바뀌면 **이전 vcam을 반드시 휴지값으로 되돌린다**. Brain/live 조회 실패 시 `gameplayCamera`로 폴백.
- `angleBlendDuration` · `cutBetweenAngles`는 이름이 앵글 교체 시절 것이지만 **인트로 마무리**가 읽는다(§7-2, `Brain.DefaultBlend`) — 지우면 안 된다.

### 7. 이펙트 시스템 (Effect)
- **`EffectManager`**: Canvas 이펙트의 유일 관리 지점. `PatternHandler`의 확장 이벤트(판정/라인연결/패턴완성)만 구독해 카탈로그에서 프리팹을 골라 재생. **PatternHandler는 이펙트를 위해 수정하지 않는다(관심사 분리).**
- **`EffectCatalog`**: `EffectTrigger` enum(Perfect/Good/Miss/PatternCompleteFull/PatternComplete/NodeConnected) + `EffectEntry`(트리거→프리팹+풀 크기). **이펙트 추가 = 카탈로그에 한 줄 추가**(코드 수정 없음). 프리팹 비면 무연출.
- **효과음도 여기서 낸다** — `SoundManager`는 게임플레이를 모르고(어느 씬에도 놓이는 싱글톤) `Play(SfxTrigger)` 요청만 받는다. **판정음(`Perfect`/`Good`/`Miss`)은 내지 않는다**(노트를 누를 때 소리가 없다 — `SfxTrigger` 값과 카탈로그 항목은 남아 있지만 부르는 곳이 없다). **`PatternImpact`는 `Deadline + ImpactOffset`에 예약해서** 낸다(§6·§11과 같은 `info.ImpactTime()`).
  - **⚠ 패턴 완료 순간에 울리면 안 된다.** 완료 = 마지막 노드 입력이고 칼이 닿는 것은 거기서 `goodWindow`(0.1초) + 보정만큼 뒤다. **예약은 최대 하나**(§7-1과 같은 근거), `OnDisable`에서 회수한다.
  - **⚠ 히트스톱과 시계가 안 어긋난다.** 예약이 `Time.time`이고 히트스톱은 `timeScale`을 안 쓰므로(§7-3) 정지 창 안에서도 제때 울린다 — 타격감 관점에서도 **멈추는 그 순간**에 나는 것이 맞다.
  - **⚠ 소리 층은 소리 층이 든다.** `HitStopDirector`가 이미 같은 시각에 예약하고 있어 거기 한 줄이 더 짧지만, §7-3의 층 분리("`HitStopDirector`는 카메라를 안 만지고 `CameraDirector`는 애니메이터를 안 만진다")를 깬다.
  - **⚠ `PatternImpact`는 폴백이다.** 패턴이 자기 소리를 들고 있으면(§7-4의 `Pattern.HasSfxCue`) 이 공용음은 예약조차 안 한다 — 겹치면 한 소리로 뭉쳐 들려 원인을 못 짚는다. **패턴별 소리는 `SfxTrigger`가 아니라 이펙트 큐로 낸다**(enum 키는 코드가 정해 패턴 수만큼 못 늘린다).
- 프리팹별 자체 풀 큐로 관리. 배경 앰비언트는 상시 루프 인스턴스로 배치하고 `SetIntensity`로 강도 조절. 상세: `docs/CanvasEffect/`

### 7-6. 목숨 (PlayerHealth)
- **`PlayerHealth`**(플레이어 프리팹): `CharacterActionPlayer.OnPlayerHit`만 구독한다. 그 이벤트가 **적 칼이 실제로 닿는 시각**에만, 그것도 `Attacker.Enemy` 패턴에서만 나오므로 "적 공격을 못 막았을 때만 깎인다"는 규칙이 이벤트 하나로 이미 표현돼 있다(§6).
- **`OnDepleted`는 `BattleSceneBootstrap`이 구독한다**(§9) — 곡을 끊고 **아무것도 기록하지 않은 채** 탐색 씬으로 되돌린다. **패배 화면이 없다**: 그 무대는 `Fresh` 그대로라 다시 들어서면 곧바로 시작된다. 사망 연출을 넣고 싶으면 여기가 그 자리다. `OnDamaged`(남은 수치)도 UI가 붙기 전까지 같은 상태다. (점수·콤보 쪽 HUD는 `ScoreHudView`로 이미 붙어 있다 — §12.)

### 8. 디버그 입력 (에디터 전용)
- `PatternHandler`의 `#if UNITY_EDITOR` 블록 + `PatternHandlerEditor` 커스텀 인스펙터. **빌드에는 포함되지 않는다.**
- **수동 강제 입력**: F1/F2/F3(인스펙터에서 변경 가능) 또는 Force 버튼으로 판정 대상의 다음 노드를 Perfect/Good/Miss로 강제 입력. `DebugForceInput(result)`가 `ExpectedPointIndex`에 `ForceDown()` → 기존 입력 파이프라인 재사용, `AddPattern`은 `result = debugForcedResult ?? Judge(delta)`로만 분기.
- **자동 Perfect(오토플레이) 토글**: 켜면 각 노드의 도달 타이밍(`ExpectedTime`)마다 자동 Perfect 처리되어 패턴이 저절로 진행.
- 인스펙터: On/Off 마스터 토글, 키 매핑, 마지막 사용 모드 색상 하이라이트, Force 버튼. 마스터가 꺼지면 전부 무반응. 상세: `docs/DebugInput/`

### 9. 씬 전환 / 곡 선택
- **`SongSelectManager`**: 곡 선택 씬에서 버튼으로 `SelectChart(chart)` → `GameSession.SelectedChart`에 등록 후 `BattleScene` 로드. 씬 이름은 `gameplaySceneName` 인스펙터 값이 진실의 원천이다(코드 기본값은 새 인스턴스용 폴백).
- **`GameSession`**(Singleton, DontDestroyOnLoad): 씬을 넘어 `SelectedChart`를 전달. `ChartPlayer`가 읽어 사용.

#### ⚠ 탐색 + 전투 씬 분리 구조 (씬 배선만 미구현 — 코드는 있다)

> **⚠ 이 구조는 폐기된 옛 스토리(심상세계)를 위해 만들어졌다.** 새 스토리(`docs/StoryRevenge/`, §13)도 **스테이지 사이를 탐색 씬으로 잇기로 정했다**(`Story_Revenge.md` §8-1) — 그래서 탐색 + 전투 씬 분리 코드는 그대로 쓸 후보다. 다만 아래의 서사적 근거로 적힌 문장(이음매·대사 프롬프트·엔딩 분기)은 옛 스토리의 것이고, **새 스토리는 엔딩이 하나다**.
> **구현됨 — §18 탐색 전투.** 탐색 씬은 열릴 때 `CombatRig.unity`(플레이어 · 전투 일습 · 카메라)를 가산으로 올린다.
> **⚠ 탐색 중 전투는 탐색 씬 안에서 일어난다 — 씬을 넘기지 않는다**(`Story_Revenge.md` §8-1). 탐색의 적은 **지금의 전투(포커스 링 · 키 베기 · 판정)를 그대로 쓰는, 짧은 패턴이 사슬로 이어진 적**이다. 마주치면 패턴으로 처치, 선공하면 막은 뒤(방어 패턴) 처리.
> **⚠ 그래서 아래의 "탐색 씬에 전투를 심지 않는다"·"잡몹·튜토리얼 전투도 `Encounter`다(전투 씬을 오간다)"는 탐색의 적에 대해 폐기된다.** 그 규칙의 근거(전투 오브젝트 일습을 한 벌만 유지)는 살아 있으므로, 유력한 길은 아래에 이미 적힌 문 — **전투 일습을 `CombatRig.unity`로 추출해 탐색 씬에 Additive로 올리는 것**이다. 구현(일습 추출 · 탐색 ↔ 전투 위치 주인 교대 · 무대 원점 전제 · 스테이지 전투와의 관계)은 설계(Research/Plan) 전이다.

**`곡 선택 씬 → 전투 씬 → 종료 → 다시 곡 선택 씬` 대신**, 플레이어가 **탐색 씬을 3인칭으로 걸어 다니고** 무대에 들어서면 곡이 시작되며, 끝나면 **떠난 그 자리에 선 채** 이어지는 구조다.

- **씬은 셋으로 나뉜다** — `Explore_Stage{N}`(탐색 + 그 무대의 복제 구조) / `BattleScene`(전투 오브젝트 일습 한 벌) / `StageBackground_Stage{N}`(프롭·라이트만, 전투 씬에 **가산 로드**).
  - **⚠ 나눈 이유는 하나뿐이다** — 전투 오브젝트 일습(Canvas·`PatternHandler`·`EnemyDirector`·`CameraDirector`·vcam들·`Pool`)을 **한 벌만 유지**하는 것. 탐색 씬마다 복제하면 노브 하나가 여섯 씬 수정이 된다. **그 이득이 사라지는 변경(탐색 씬에 전투를 심는 것)은 하지 않는다.**
  - **⚠ 배경이 프리팹이 아니라 씬인 이유**: 베이크 라이트맵은 씬에 딸린다. 실시간 전환은 불가하다 — `BattleScene`의 라이트가 **Point 12 + Directional 1**인데 URP `PC_RPAsset`의 `AdditionalLightsPerObjectLimit`이 **4**라, 오브젝트당 4개만 골라 쓰고 나머지를 버려 **바닥과 벽이 다른 라이트로 켜진다**.
  - **⚠ 성립 조건은 "이음매가 안 보인다" 하나다.** 경계에 로딩 화면·진행바·확인 창·스테이지 이름을 두지 않는다(`ScreenFader`의 검은 페이드뿐). (옛 스토리의 규율 — 세계가 스테이지들의 묶음이라고 자백하지 않는다.)
  - **⚠ 탐색 씬에도 그 무대를 같은 배치표로 세우고 중심을 월드 원점에 맞춘다**(§13 `Build Stage Layout`을 그 씬에서 한 번 더 돌린다). 전환 전후로 플레이어가 같은 자리에 서게 하는 것이 페이드의 일을 절반으로 줄인다.
  - **⚠ 한 스테이지에 무대가 둘이면 탐색 씬도 둘이다** — 원점에 놓을 수 있는 무대가 씬마다 하나뿐이라서다. 그래서 **스테이지 수와 탐색 씬 수가 다를 수 있고**, 씬 이름을 `stageIndex`에서 파생시키면 안 된다.
- **⚠ 스테이지가 끝나는 조건은 §16이 든다** — 스토리 모드는 `StageMode.Loop`(모든 패턴을 해결해야 끝난다)이고, 곡 길이로 끝나는 예전 동작은 `Linear`로 남았다. **`GameMode`와 `StageMode`는 직교한다**(§16). 목숨 0 외에 **포기**(`BattleSceneBootstrap.Abandon`)로도 나갈 수 있고, 그쪽도 아무것도 기록하지 않는다.
- **모드가 둘로 갈린다**(`GameMode`) — **Story**(곡 선택 없음) / **FreePlay**(해금된 곡만 다시 치기). **`SongSelectScene`·`SongSelectManager`는 삭제하지 않는다** — FreePlay 전용으로 소속만 바뀐다. **`GameSession.ReturnScene`이 비어 있는 것이 곧 FreePlay**이고, 그러면 `BattleSceneBootstrap`이 곡 선택 씬으로 돌아가며 **`GameProgress`에 아무것도 남기지 않는다**(쌓이면 서사가 성적표의 부산물이 된다).
- **곡은 고르는 것이 아니라 자리에 딸린다** — `Encounter`가 자기 `SongChart`를 들고, `EncounterDirector`가 진입 감지 → 복귀 정보 기입 → 전투 씬 로드를 맡는다. **`ChartPlayer`·`PatternHandler`는 한 줄도 안 고쳤다** — `GameSession.SelectedChart` 경로가 그대로 살아 있다(`SongSelectManager`가 이미 하던 일이라 **새 파이프라인이 아니라 그 경로의 재사용**이다).
- **무대의 상태는 넷이고 전부 `GameProgress`에서 파생된다**(`Encounter.State`는 게터다 — 저장하면 등급과 어긋난 상태가 표현 가능해진다):

| 상태 | 조건 | 일렁임 | 들어서면 |
|---|---|---|---|
| `Locked` | `unlockFlag`가 안 섰다 | 없음 | 아무 일도 안 일어난다 |
| `Fresh` | 해금됐고 **완곡한 적이 없다** | 있음 | **곧바로 시작된다** |
| `Retry` | 완곡했지만 `SSS`가 아니다 | 있음 | 프롬프트 → `Interact` → 재도전 |
| `Done` | `SSS` | 없음 | 아무 일도 안 일어난다 |

- **⚠ `Locked`과 `Done`은 화면에서 똑같이 조용하다.** 일렁임의 뜻이 "지금 여기 볼일이 있다"로 통일되기 때문이고, 그래서 자물쇠 아이콘·"아직 갈 수 없습니다" 문구가 하나도 필요 없다.
- **⚠ 재도전 프롬프트는 기능 안내가 아니라 대사다**(`Encounter.retryText`, 예: *"아직 전부 처리하지 않았어"*). `"E — 다시 도전"`을 띄우지 않는다 — 게임이 자기 구조를 설명하는 것이라 옛 스토리의 규율이 막았다. **찜찜함이 곧 유도**다.
    - **⚠ 멈춰 세우지 않는다.** 모드는 `Explore` 그대로이고 창을 띄워 확인받는 구조가 아니다 — 걸어 다니는 채로 한 줄이 떠 있고 키 하나가 살아 있는 것뿐이라 복구 경로가 필요 없다.
  - **⚠ 대사 창의 주인이 둘이 되는 문제는 `DialogUI`가 끝낸다** — `SetDialog`(브리핑)가 언제나 이기고, 그 대사가 끝나면 프롬프트가 되돌아온다(`ShowPrompt`/`HidePrompt`). 그래서 `Encounter`는 시퀀스가 도는지 알 필요가 없다.
  - **⚠ `Fresh`에는 프롬프트가 없다.** 처음에도 확인을 요구하면 그 확인 창이 곧 "스테이지 선언"이다. **새로 배우는 규칙은 "끝낸 자리는 말을 걸어야 다시 열린다" 하나뿐**이다.
- **진행의 조건은 완곡이지 성적이 아니다.** 등급이 `D`여도 다음으로 간다 — 성적으로 잠그면 못 깬 플레이어가 끝에 도달할 수 없다(옛 스토리에서는 배드 엔딩의 필수 조건이었다 — 새 스토리는 엔딩이 하나다, `Story_Revenge.md` §8-1).
  - **완곡은 플래그 하나를 세운다**(`Encounter.completeFlag`). **해금 플래그와 같은 이름 공간**이라 시퀀스의 `WaitFlagStep`도 다음 무대의 `unlockFlag`도 그대로 읽는다 — 세우는 주체만 다르다(`UnlockStep` vs `BattleSceneBootstrap`).
  - **⚠ 도중에 끊기면 아무것도 기록하지 않는다.** 목숨이 0이면(§7-6) 곡을 끊고 되돌아가며 등급도 완곡 플래그도 안 남는다. **패배 화면이 없다** — 그 무대는 `Fresh` 그대로라 다시 들어서면 곧바로 시작된다. ⚠ 여기서 `ReportGrade`가 새어 나가면 죽은 곡의 낮은 등급이 박혀 **`Fresh`가 `Retry`로 바뀐다**.
- **해금은 시퀀스가 하나씩 연다**(§15). 스토리 씬의 특정 지점을 지나면 `SequenceZoneTrigger`가 시퀀스를 재생하고, 그 시퀀스의 `UnlockStep`이 플래그를 세운다. **해금 순서표·의존 그래프를 만들지 않는다** — "하나씩"은 시퀀스가 재생되는 순서가 이미 표현하고 있고, 순서를 두 곳에 적으면 어긋난 조합이 조용히 만들어진다.
  - **⚠ 브리핑이 "그 장소를 처음 열 때만" 재생되는 것도 같은 플래그가 한다**(`SequenceZoneTrigger.onceFlag`). "들었다"를 기록하는 상태를 새로 만들지 않는다.
  - **⚠ `SequenceRunner.SetFlag`와 `GameProgress.SetFlag`는 다른 물건이다.** 러너 쪽은 **씬 한정 런타임 조건**이라 전투 씬을 다녀오면 사라지고, `GameProgress` 쪽은 영구 진행도다. 합치지 않는다.
- **(⚠ 탐색의 적에 대해서는 폐기 — 위 경고) 잡몹·튜토리얼 전투도 `Encounter`다** — 적 1~2마리(채보의 처치 엔트리 수가 그대로 총원이다, §11-6), 패턴 2~3개, 10초 안팎의 짧은 `SongChart`. **탐색 씬에 전투를 심지 않는다**: 이 게임에서 벤다는 것은 `PatternHandler` 입력 → 판정 → `CharacterActionPlayer` 재생이라 연습용 적 한 마리도 전투 오브젝트 일습을 통째로 요구한다.
  - **연습 모드를 따로 만들지 않는다** — `Retry` 상태가 이미 반복 진입이라 튜토리얼 자리가 그대로 연습장이다.
  - **⚠ 짧은 곡일수록 전환 비용이 도드라진다.** 잡몹은 길목마다 뿌리지 말고 몇 군데에만 둔다. 그것이 실제로 리듬을 끊으면 그때 여는 문은 **전투 일습을 `CombatRig.unity`로 추출해 Additive로 올리는 것**이다(그러면 전환이 통째로 사라진다).
- **진행도 저장은 `GameProgress` 하나가 든다**(자리별 최고 등급 + 플래그). **⚠ `PlayerPrefs`는 임시 백엔드**이고, 저장 시스템이 생길 때까지 **다른 클래스가 `PlayerPrefs`를 직접 부르지 않는다** — 창구가 하나라 교체가 그 파일 안에서 끝난다.
- **`ScreenFader`는 `Managers` 안에 산다**(§10). 씬이 언로드되는 동안에도 화면을 덮고 있어야 하므로 씬에 두면 자기가 먼저 사라진다.
- **⚠ 복귀 좌표는 트리거가 아니라 플레이어의 그 순간 위치다.** 트리거 위치를 쓰면 매번 같은 자리에서 되살아나 "그 자리에 선 채 이어진다"가 깨진다.
- **⚠ 복귀하면 플레이어는 대개 그 무대의 트리거 안에 서 있다.** 그대로 두면 같은 곡이 즉시 다시 시작되는 무한 루프라, `ExploreSceneBootstrap`이 그 자리를 `SuppressUntilExit`로 잠그고 **한 번 벗어나야** 다시 열린다. **이 개편에서 가장 미묘한 지점이다.**
- **⚠ 로드는 단일(Single)이다.** 탐색 씬을 켜 둔 채 전투를 얹으면 라이트·오디오 리스너·`EventSystem`·플레이어가 둘씩 생긴다. `StageBackground`만 가산이다.
- **무대 중심은 여전히 월드 원점**이라 §11-2의 배치·이격·프레이밍, §13의 배치표 좌표가 전부 그대로다 — **이 개편은 무대 안을 건드리지 않는다.** 씬 경계는 골목·계단참·안쪽 방의 문 같은 **좁고 시야가 막힌 통로**에만 둔다.
- **⚠ 씬이 나뉘면서 §11-2의 "유일한 위험 지점"(플레이어 위치의 소유권)이 구조적으로 소멸했다** — 두 무버가 같은 씬에 없다. `PlayerModeDirector`는 남는다(`Cutscene`/`Overlay`가 각 씬 안에서 여전히 필요하다).
- **아직 안 된 것은 씬 배선뿐이다** — `Explore_*`·`StageBackground_*` 씬이 없고 `BattleScene`에서 배경을 분리하지 않았다. 코드는 전부 있다(`Encounter`·`EncounterDirector`·`BattleSceneBootstrap`·`ExploreSceneBootstrap`·`GameProgress`·`ScreenFader`·`UnlockStep`·`SequenceZoneTrigger`).
- 상세: `docs/SceneSplit/`

### 9-1. 씬 전환 (SceneTransition)

- **모든 씬 전환은 `SceneTransition.Instance.Load(sceneName)` 하나로 간다.** `SceneManager.LoadScene`을 직접 부르는 곳은 이제 없다 — 유일한 예외는 `BattleSceneBootstrap.LoadStageBackground`의 **가산 배경 로드**이고, 그것은 씬 전환이 아니다.
- **덮기 → 비동기 로드 → 최소 지속시간 → 넘기기**가 한 코루틴이다. `LoadSceneAsync` + `allowSceneActivation = false`로 읽어 두고, `minBlackDuration`(0.5초)과 `progress >= 0.9f`를 **둘 다** 만족해야 켠다. 짧은 씬이 깜빡 지나가지 않게 하는 하한이지 로딩 화면이 아니다 — **진행바도 퍼센트도 문구도 없다**(§9의 "이음매가 안 보인다").
- **⚠ 페이드 인은 안 한다.** 걷어내는 것은 받는 씬의 부트스트랩이 든다(`CoverInstantly` → 준비 → `FadeIn`). 여기서 같이 걷으면 준비가 안 끝난 씬이 새어 보인다.
- **`ScreenFader`는 한 줄도 안 고쳤다** — 그 클래스의 규율("여기는 알파만 민다")이 그대로 남고, *무엇을 덮을지*를 정하는 쪽이 이 클래스다. **⚠ 이미 덮여 있으면 `FadeOut` 코루틴이 즉시 끝나므로**, 시퀀스가 먼저 덮어 둔 경로(`ScreenFadeStep` → `LoadSceneStep`)와 겹쳐도 화면이 두 번 깜빡이지 않는다.
- **로딩 링은 `Image` 하나다**(`Managers/ScreenFader/LoadingRing`, 우하단 고정). **재사용하는 것은 `FocusRing`의 그림이지 `FocusRingView` 클래스가 아니다** — 그쪽은 판정 타이밍 전용(`OnArrived`·`IPoolable`)이라 로딩과 아무 관계가 없다.
  - Radial360 `Image`가 주는 축은 셋뿐이라(`fillOrigin`·`fillClockwise`·`fillAmount`) 두 단계가 이렇게 갈린다 — **채움**은 `clockwise = true`로 0→1, **비움**은 `clockwise = false`로 1→0. **⚠ 비움이 반시계인 것이 요구 그 자체다**: 반시계로 잰 호가 줄면 *사라지는 쪽*이 하단부터 시계방향이 된다. `fillOrigin`은 두 단계가 같아서(Bottom) 코드가 안 건드린다.
  - 배선이 비면 **아이콘만 안 뜨고 전환은 성립한다**(`Managers` 없이 진입하는 `SongSelectScene` 경로).
- **⚠ 시계가 전부 unscaled다.** 마무리 실루엣(§14)이 `Time.timeScale = 0.1`을 걸어 둔 채로 전환에 들어올 수 있다.
- **시퀀스에서는 `LoadSceneStep`이 부른다.** ⚠ 그 스텝은 **일부러 안 끝난다**(`IsFinished`가 언제나 false) — 씬이 바뀌면 러너째 사라지므로 뒤에 올 스텝이 있을 수 없고, 끝났다고 말하면 로드가 도는 동안 남은 스텝이 실행된다. **시퀀스의 마지막에 둔다.**
- **튜토리얼은 마무리 실루엣이 걷히면 대사 없이 바로 넘어간다** — `Highlight(해제) → ScreenFadeStep(Out, waitForFinale) → UnlockStep → LoadSceneStep(Explore_Stage1)`. ⚠ `UnlockStep`이 **앞**이어야 한다(뒤면 씬이 넘어가 영영 안 돈다). 예전의 파편 배치·이동·페이드 인 네 스텝은 **오직 그 대사를 보여 주려고** 있었으므로 같이 지웠다 — 남기면 걷어냈다가 곧바로 다시 덮는다(`Rift`·`FinaleDebris` 슬롯도 그래서 사라졌다, **씬 오브젝트는 남아 있다**).
- 상세: `docs/SceneTransition/`

### 10. 인프라
- **`Singleton<T>`**: `Instance` 게터가 최초 1회 인스턴스를 캐시/생성. `DontDestroy` 플래그로 씬 유지 여부 결정.
- **⚠ `Awake`에서 만드는 순수 C# 객체는 지연 생성으로 둔다**(`EnsurePool`/`EnsureVoices` 관용구). 플레이 도중 스크립트가 리컴파일되면 직렬화 대상이 아닌 그 필드만 null·빈 상태가 된 채 오브젝트가 살아남고 **`Awake`는 다시 돌지 않는다**. 증상이 원인과 멀다 — `EnemyDirector.pool`이 null이면 `PrepareStage`가 죽고 그것을 기다리던 `ChartPlayer` 코루틴이 끊겨 **곡이 아예 시작되지 않는다**. 현재 이 방식으로 자기 복구하는 곳: `EnemyDirector.pool` · `PatternEffectDirector.pool` · `SfxManager.voices` · `InputHandler.inputActions`(해제 가드).
- **`Pool`**(Singleton): `PoolKey`(현재 `FallingNode`) → 프리팹 매핑(SerializedDictionary). `Get<T>(key, initializer)`로 대여, `Return(key, obj)`로 반납. 대여 대상은 `IPoolable`(OnSpawn/OnDespawn).
- **`Managers` 프리팹**(`03. Prefabs/Managers.prefab`): **씬을 넘어 살아남아야 하는** 매니저만 한 덩어리로 든다 — `GameSession` · `SoundManager` · `SfxManager` · `ScreenFader`. 씬마다 이 프리팹 인스턴스를 하나 놓는다. (⚠ `ScreenFader`가 여기 있는 이유는 **씬이 언로드되는 동안에도 화면을 덮고 있어야** 하기 때문이다 — 씬에 두면 자기가 먼저 사라진다.)
  - 자식들이 전부 `Singleton<T>`(`DontDestroy => true`)이고 `Singleton.Awake`가 **`transform.root`**에 `DontDestroyOnLoad`를 건다 → **루트째 씬을 넘어간다.**
  - **⚠ 그래서 루트에도 `ManagerRoot`(= `Singleton<ManagerRoot>`)가 붙는다.** 없으면 다음 씬의 인스턴스는 자식들만 각자 파괴되고 **빈 `Managers` 껍데기가 남아** 하이어라키에 같은 이름이 둘 보인다(디버깅할 때 엉뚱한 쪽을 연다). 새 로직은 0줄이다.
  - **⚠ 이 프리팹이 없는 씬은 조용히 무음이다** — `SoundManager.Instance` 게터가 카탈로그가 빈 인스턴스를 런타임에 만들어 낸다(에러가 안 난다).
  - **⚠ `Pool`과 `EventSystem`은 여기 들어가지 않는다 — 둘 다 씬에 묶여 있다.**
    - `Pool`은 `DontDestroy`가 **false**다. 대여한 `FocusRingView`를 `PatternHandler`가 씬 Canvas(`focusRingParent`) 밑으로 옮기고 `Return`은 **부모를 되돌리지 않으므로**, 풀이 씬을 넘어가면 큐에 **파괴된 오브젝트**가 남아 다음 대여가 터진다.
    - `EventSystem`은 입력 모듈이 씬마다 다르다(`BattleScene` = `InputSystemUIInputModule`, `SongSelectScene` = `StandaloneInputModule`). 공유하면 한쪽이 잘못된 모듈로 돈다.
- **`PrefabPool`**(`Util/`, 순수 C#): 프리팹별 인스턴스 풀. `EnemyDirector`·`SliceTargetDirector`가 필드로 하나씩 든다. 반납 시 원본을 되짚는 표식은 런타임에 붙는 `PooledInstance`다. **`Pool`(PoolKey)과 역할이 다르다** — 저쪽은 키가 고정된 소수의 `IPoolable`, 이쪽은 에셋이 데이터로 지정하는 임의 개수의 프리팹.
- **`CanvasEffectPool`**(`Effect/`, 순수 C#): `CanvasEffectView` 전용 풀. `EffectManager`(Canvas)와 `PatternEffectDirector`(월드)가 공유한다. 반납 훅(`OnDespawn`)과 `SourcePrefab` 규약 때문에 `PrefabPool`과 나뉜다.

### 11. 베이는 표적 (Slice)
- 패턴 성공 시 표적이 **미리 구운 조각으로 갈라지고**, 실패하면 충돌·소멸하는 **연출 전용** 시스템. 판정/점수에 개입하지 않는다.
- **`MeshSliceBaker`**(`Slice/Core`, asmdef): 메쉬를 평면 여러 장으로 절단하는 순수 기하 로직. 다중 평면 교차는 "이미 잘린 조각을 다시 자른다"는 **순차 적용**만으로 성립한다(가로+세로 = `┼` → 4조각). 앞 평면이 만든 **캡도 일반 지오메트리로 취급**해 다음 평면이 자르고(안 그러면 교차부가 뚫림), 캡은 몇 번을 잘라도 **서브메쉬 하나(인덱스 M)에 병합**한다(머티리얼 슬롯 `M+1` 규칙). 결과는 **연결 요소별로 분해**되므로 조각 수는 2개가 아니라 N개다.
- **`MeshSliceBakerWindow`**(`Pattern Studio › 메시 절단`): 씬 뷰에서 **직선 획을 그어** 평면을 만든다(획 길이는 무시 — 무한 평면). 재굽기는 에셋을 **제자리 수정해 GUID를 유지**한다. 카탈로그가 없어 이것이 배선을 지키는 유일한 장치다.
- **`SliceSet`**(SO): 굽기 산출물(원본·조각 프리팹 N개·오프셋·흩뿌림 방향·`bakedPlanes`·풀 크기). **참조 주체는 채보의 `EnemyCue.projectile`이다** — enum 키 카탈로그를 두지 않는다(`PlayerAttack`과 같은 성격). ⚠ 예전에는 `Pattern.sliceTarget`이 직접 참조했지만 그 경로는 죽어 있어 필드째 제거했다(부활 레시피: `docs/SliceTarget/Guide_RevivePatternTarget.md`). 발사 지점은 `Reserve`의 `spawnOverride`(쏘는 적의 위치)가, 도착 시각 보정은 패턴의 `impactOffset`(Deadline 대비 ±초 — 플레이어 칼·적 칼·시체 교체·투사체·카메라 큐가 전부 읽는 공통 앵커 보정)이 정한다.
- **`SliceTargetDirector`**: 표적의 유일한 관리 지점. **임팩트 시각 = `Deadline`**(판정 종료 시점)이라 표적이 닿는 순간 성패가 이미 확정돼 있다(`LastNodeTime`에 맞추면 정상적인 늦은 Good이 실패로 연출됨). **캐릭터 베기 애니메이션이 이 시각에 자신의 임팩트 프레임을 맞춘다**(§6) — 정렬 식이 양쪽에서 동일하므로 칼날이 지나가는 순간과 절단 순간이 구조적으로 일치한다. 접근시간은 `min(approachDuration, impactTime − StartTime)`으로 **클램프**된다 — 표적은 첫 노드보다 먼저 나타날 수 없기 때문. **등장 위치를 authoring하고 속도는 파생시킨다** — 도착 시각이 Deadline으로 고정이라 '거리 = 속도 × 시간'에서 하나만 정할 수 있고, `spawnAnchor`(씬 Transform, 비면 임팩트에서 +Z로 `fallbackSpawnDistance`)로 거리를 잡아 화면 구도를 일정하게 유지한다. 그 결과 **패턴이 짧을수록 표적이 빨리 날아온다**(의도된 결과). 씬 뷰 기즈모(`drawGizmos`)가 스폰·임팩트 지점과 파생 속도를 표시하고, 플레이 중에는 활성 표적의 실제 경로와 성패 확정 상태(노랑/초록/빨강)까지 그린다.
- **물리를 쓰지 않는다.** 조각은 콜라이더·Rigidbody 없이 `SlicePiece`가 경과 시간 t로 위치·회전을 **닫힌 식**으로 계산한다. 조각이 표적의 자식이라 −Z 진행 속도는 구조적으로 승계된다.
- 가이드: `docs/!Guides/Guide_MeshSliceBaker.md` / 상세: `docs/SliceTarget/`

### 11-1. 상대 배정 시점 (⚠ 어기면 조용히 어긋난다)
- **`EnemyDirector`는 큐 접수와 상대 배정을 분리한다.** `OnPatternQueued`에서는 토큰·cue·예약만 만들고(`opponent = null`), **상대는 그 패턴이 판정 대상이 되는 순간에 배정한다**(`BindReservation`).
- 이유: **큐 시점에는 상대를 알 수 없다.** 다음 패턴의 상대는 지금 패턴의 성패가 정하는데(성공+처치면 다음 적, **실패하거나 성공해도 사슬이 안 끝났으면 같은 적이 이어진다** — §11-5), 그 답은 지금 패턴이 완료돼야 나온다. 겹침 리드타임(`exposureDuration` 0.5초) 때문에 다음 패턴은 그보다 **먼저** 큐에 오르므로, 큐에서 `currentOpponent`를 잡으면 **한 명씩 밀린 상대**가 잡힌다(실측 채보 92%가 어긋났고, 링에 서 있던 엉뚱한 적이 갈라졌다).
- 배정 시각은 **새 이벤트가 아니다** — 선행 예약이 확정되는 순간(`ResolveReservation` 끝)이 곧 다음 패턴이 판정 대상이 되는 순간이다(§3 "같은 프레임에 즉시 승계"). 선두 예약(앞에 미확정 예약이 없음)만 접수 즉시 배정한다.
- **승격(`PromoteOpponent`)은 `KillOpponent` 안에 그대로 둔다.** 배정이 완료 시점으로 내려오면 승격과 배정이 한 호출 흐름에 들어와 순서가 뒤집힐 수 없다.
- **실패 후 후퇴는 짧다**(`failRetreatDistance`). 링 복귀(`ReturnToRing`)는 **상대 자격을 잃을 때만** 한다 — 교전이 이어지는데 링(6m)까지 가면 다음 패턴에서 다시 달려와야 한다. 후퇴가 곧바로 이어지는 `AssignAttack`에 덮이지 않도록 `EnemyView`가 **이동 구간을 둘** 든다(`ScheduleMoveAfter`).
- **결투 계획은 `EnemyView.Destination`(갈 곳)으로 세운다**, `transform.position`이 아니라. 배정 순간 적이 이동 중이면(후퇴·대기석 진입·링 등장) 현재 위치는 곧 떠날 위치라, 후퇴에서는 "둘 다 제자리"로 계산되어 플레이어가 안 붙는다.
- 상세: `docs/OpponentBinding/`

### 11-2. 무대와 결투 배치 (⚠ "플레이어 중앙 고정 · 전진 이동 없음"은 폐기됐다)
- **무대는 월드에 고정된 원형이다.** `EnemyDirector.arenaCenter`는 **씬의 `Stage` 오브젝트**(원점)를 가리킨다 — **절대 플레이어를 가리키면 안 된다.** 예전엔 플레이어였고, 그래서 배치·스폰·계획이 전부 플레이어를 따라다녔다. 거기에 월드 고정점(리시) 개념을 하나만 덧댄 탓에 **모델이 둘**이었고 표류 버그가 그 증상이었다. `Center`가 상수가 되면 그 부류가 원천 소멸한다.
- **적은 무대 원 '안'에 흩어져 선다**(`stageRadius` 8, `minSpacing` 2.5m). 링 궤도가 아니다. 배치는 `EnemyRing.PickStagePosition` — 원 안 2D 후보 샘플링이고, **시야 판정은 각도 근사가 아니라 실제 절두체**(`GeometryUtility`)다. 무대가 고정되면 적도 플레이어도 원 안 어디에나 있어 각도로는 화면 안인지 알 수 없다.
- **스폰은 화면 밖에서 일어난다**(`PickStagePosition` + `PickSpawnNearCluster`). ⚠ 플레이어가 홱 돌면 방금 나타난 적이 보일 수 있다(감수). 균열 등장(§11-11)이 배선돼 있으면 그쪽이 이기고 절두체 판정은 안 쓴다 — **거기서는 보이는 것이 목적**이라 근거가 반전된다.
- **적은 곡 시작 전에 전원 세워지고 무대 원 안에 흩어진다**(§11-6). 쉬는 적은 **무대 전체에 고르게 나눈 자기 자리** 주위를 돈다 — 플레이어를 따라다니지 않는다.
- **다음 표적은 가장 가까운 적이다 — 미리 와서 기다린 후보가 있으면 그것**(`TakeNearestTarget`, docs/SpreadAndStandby). 패턴이 판정 대상이 되는 순간(`BindReservation`) 결투 계획에서 **이 패턴이 끝날 플레이어 자리**(`적 자리 − 축 × 거리 커브 끝 값`)를 구하고, 거기에 가장 가까운 적 하나를 **다음 상대 후보**(`standbyOpponent`)로 정해 그 근처로 미리 보낸다. 처치되면 그 후보가 곧 다음 상대가 되어 **패턴 사이 이동이 최소**가 된다. ⚠ **예전의 속도감 규칙(`목표거리 = cruiseSpeed × 창 / playerShare`)은 폐기됐다** — '짧게라도 달린다'는 이제 후보가 기다리는 거리가 맡는다: `clamp(cruiseSpeed × 지금 패턴의 이동 창 + 기준 간격, standbyDistance 2.5, standbyMaxDistance 4)`. **⚠ 다음 패턴의 창은 지정 시점에 모른다**(아직 큐에 없다) — 지금 창으로 추정하고 상한이 오차를 묶는다. ⚠ 플레이어가 서 있는 시간이 늘어 **기습(§11-8) 기회가 늘어난다**(제동은 `cooldown`).
- **만나는 지점의 비율은 `playerShare`(현재 1.0 — 적은 제자리에 선다)**. 예전엔 0.5 고정 + 리시 1.5m라 플레이어가 **초속 1m, 걷는 것보다 느렸고**, 그 뒤 0.85로 올렸다. 지금 1인 이유: **적이 정지 표적으로 보이는 것을 막는 일을 '마중 한 걸음'이 아니라 견제 클립(`Pattern.EnemyFeint`, §11-4)이 한다.** 1보다 낮추면 적이 마중 나오는 만큼 견제 구간이 잘린다. `EnemyView.EarliestArrival`은 그대로 남아 있다 — 이동이 남는 경로(후퇴 후 복귀·링 등장)에서 여전히 필요하다.
- **상대 선택은 `BindReservation`이 한다** — 지금 패턴의 성패가 반영된 뒤의 유일한 시점이기 때문(§11-1). `KillOpponent`는 죽은 상대를 놓아주기만 한다. 둘은 `ResolveReservation` 한 호출 안이라 같은 프레임이다. **⚠ 다음 상대 후보는 확정이 아니다** — 처치가 안 되면 같은 상대가 이어지고 후보는 그 자리에서 계속 기다린다(다음 패턴의 끝 자리도 대개 같다).
- **⚠ `Attacker.Player`의 결말은 성패와 무관하게 제자리다**(`EnemyDirector.ResolveRetreatDistance`가 0을 돌려준다 → `EnemyView.Resolve`의 `parried` 식 → `Pattern.EnemyParry`, 없으면 `parryStateName`). **`Attacker.Enemy`는 실패에서만 물러난다**(벤 뒤의 여파 — 회피가 아니다). 성공(패링당함)은 예전에 밀려났지만 **넉백을 삭제했다** — 제자리에서 리액션(`Pattern.EnemyHit`, 없으면 `knockBackStateName`)만 재생한다.
- **근거가 둘이고 서로 다르다.** **실패**가 0인 것은 §6 때문이다 — 플레이어의 베기가 미스 뒤에도 임팩트까지 나가므로, 적이 물러나면 **닿고 있는 칼을 두고 혼자 뒷구르기하는 그림**이 된다. **성공(사슬 중간)**이 0인 것은 재접근이 `TakeNearestTarget`를 안 거쳐(같은 적이 유지되므로) **거리를 창에 맞추는 규율이 빠지기** 때문이다 — 창이 짧으면 **0.9 m/s로 기어가고** 그 사이 Attack 레이어 웨이트가 1이라(`recoveryHold`) **로코모션조차 안 보인다**. 제자리면 이동 거리가 `convergeMinDistance`(0.15m) 아래라 수렴 로코모션을 **아예 안 건다**.
- **⚠ 예전에는 실패만 다음 패턴의 창을 재서 회피와 패링을 갈랐다**(`retreatWindowMargin`). 그 전제가 *"플레이어가 헛스윙한다"*였고 지금은 참이 아니라 그 분기와 노브가 통째로 사라졌다 — 연타(§2-1)와 상호 공격(§11-10)이 각자 건너뛰던 조기 반환도 여기 흡수됐다. **`Attacker.Player`에서 `Evade`는 이제 상호 공격의 피격에만 뜬다**(§7-4의 이펙트 큐 조건도 그 뜻으로 읽는다). 상세: `docs/FailSwing/` · `docs/FailConverge/`
- **⚠ 적은 도착 시각까지 끌지 않고 `moveSpeed`(3 m/s)로 빨리 가서 선다**(`EnemyView.EarliestArrival`). 안 그러면 **도착하는 순간이 곧 베이는 순간**이라 서 있는 구간이 아예 없다 — `ScheduleMove`가 선형 보간이라 1m를 1.3초에 펴면 초속 0.77m로 기어가고, 화면에는 *"제자리에 선 것 같은데 Run이 계속 도는"* 그림이 된다(`moving`이 true인 동안 로코모션이 유지되므로). **앞당기는 건 언제나 안전하다** — "클립 시작 전에 도착"이라는 제약과 방향이 같다.
  - 다만 이건 **결투 접근(`ApproachDuel`)에만** 건다. 후퇴·등장은 "이만큼 걸리는 동작"이라 저작된 지속시간을 그대로 쓴다(후퇴를 속도로 자르면 회피의 날카로움이 죽는다).
- **⚠ 이동 창은 최소 `EnemyDirector.minTravelWindow`(0.1초)가 보장된다**(docs/ArrivalSnap). 출발은 직전 결정타가 마무리된 뒤(`ActionSettleTime`)지만 **상한이 있다** — `DuelPlan.PlayerLatestDepartTime = 도착 마감 − minTravelWindow`. 정착이 그보다 늦으면 **마무리(트림 꼬리·거리 커브 꼬리)를 자르고 떠난다**(`CharacterActionPlayer.CutForDeparture`가 트림 끝을 지금으로 당겨 기존 래치를 탄다). 예전엔 "직전 동작 끝까지" > "이동"이라 창이 0으로 접혀 **한 프레임 순간이동**(실측 0.65~5.65m, 곡당 7회)했다.
  - **⚠ 자를 수 없는 바닥**: 직전 결정타의 임팩트 + 히트스톱(`EarliestCutTime`) — 그 전에 끊으면 칼이 안 지나갔는데 몸이 갈라진다. 바닥이 마감 가까이 오면 창이 0.1초보다 짧아지는 것을 감수한다.
  - **관통 중인 커브 꼬리도 상한에서 끊는다** — 축이 뒤집히는 것은 같은 상대가 살아남았을 때뿐이고(§11-9), 그때 다음 자리는 커브가 향하던 뒤쪽이라 이동이 관통을 **같은 방향으로 이어 갈 뿐**이다. ⚠ 예전엔 관통 중이면 기다렸는데 그러다 다음 마감에 걸려 스냅이 났다(QA BUG-6). ⚠ 자를 수 없는 바닥(`EarliestCutTime`)은 무버·액션 플레이어가 **매 프레임 다시 읽는다** — 계획 시점 값은 정지가 실제로 걸리는 프레임(임팩트 다음 프레임)을 몰라 한 프레임 이르다.
  - **⚠ 출발 판단은 둘이 같은 규칙을 본다** — 무버(`ShouldDeferHandover`)와 액션 플레이어(`DepartTimeOf`) 모두 `min(지금 정착, 상한)`. 정착은 히트스톱이 밀 수 있어 매 프레임 다시 읽는다.
  - **⚠ 도착 마감은 결정타 실제 시작을 쓴다**(`CharacterActionPlayer.ResolveFinalStart`·`CurveRelToWorld` — 정지 예산 F 포함). `Pattern.PlayerSwingLead`(F 미포함)로 재면 결정타가 F만큼 먼저 시작해 미끄러지며 휘두르다 도착 순간 튄다. 그 식은 `pendingScheduleStart`와 **한 곳**(`FinalStartOf`)에 산다. `minTravelWindow = 0`이면 예전 동작.
- **플레이어 로코모션은 창으로 갈린다**(거리가 아니다): `창 > 대시클립 길이 → Sprint`(루프, 이동속도에 맞춰 배속) / `이하 → Quickshift`(단발, 창 안에 완주하도록 배속, **상한 없음**). 거리로 가르면 평균 창(1.48초) > Quickshift 클립(1초)이라 **클립이 먼저 끝나고 나머지는 미끄러진다.**
- **뒤로 빠질 때는 클립만 갈아 끼운다**(`Quickshift_B`). 예전에는 부호를 아무도 안 봐서 전진 클립으로 뒷걸음질했다. 판정은 `dot(목표−현재, 적−목표) < 0` 하나이고, 교체는 이미 있는 `AnimatorOverrideController`가 한다 — **새 스테이트가 없다**. ⚠ **뒤로 갈 때 Sprint 분기는 막는다**(달리기 루프로 뒤로 미끄러지면 그림이 통째로 깨진다). 배선(`quickshiftBackClip`)이 비면 예전 동작.
- **⚠ 결투 간격은 상수가 아니라 패턴이 노드마다 든 시간 함수다**(`Pattern.nodeDuelCurves`, §11-9).
- **⚠ `EnemyDirector.PlayerPosition`은 결투 앵커가 아니라 그 부모(플레이어 루트)다.** 앵커의 역할은 **기준 간격을 정하는 것**이지 플레이어의 자리가 아니다 — 앵커는 플레이어보다 그 간격만큼 **앞**(적 쪽)에 있어서, **현재 간격이 그보다 좁아지면 `BuildDuelPlan`의 `toEnemy`가 부호를 뒤집어 목표가 적 반대편에 잡힌다**(물러나야 할 때 **적을 관통해 건너간다**). 예전에는 결투 간격 = 앵커 거리라 경계값에 딱 붙어 증상이 안 났고, **거리 커브(§11-9)가 그 전제를 깼다**(임팩트 간격 0.4m로 저작하면 매 패턴 그 구간에 들어간다).
- **⚠ 플레이어 회전은 이동과 별개 스케줄이다**(`PlayerCombatMover.turnDuration` 0.15초). 한 벌로 묶으면 회전이 이동 시간(평균 1.5초)에 끌려가 **무대를 가로지르는 내내 목을 천천히 돌린다.** 예전엔 `OnOpponentChanged`의 회전이 같은 프레임 `OnDuelScheduled`에 통째로 덮여 `turnDuration`이 한 번도 안 쓰였다. 지금은 **먼저 상대를 보고 그 다음에 달린다.**
- **⚠ 탐색 이동(`PlayerExploreMover`, §9 · 미구현)과 전투 이동은 배타적으로만 켜진다.** 전투 중 플레이어 위치의 주인은 `PlayerCombatMover`(수렴)와 노드 거리 커브(`Pattern.nodeDuelCurves`, §11-9)이고 둘 다 `transform.position`을 **대입**한다 — 탐색 컨트롤러가 같은 프레임에 살아 있으면 대입이 서로를 덮어 **간격 커브·도착 시각 계약(§6 임팩트 정렬)이 통째로 깨진다.** 배타성의 경계는 곡 시작/종료가 아니라 **`EncounterDirector`가 무대 진입을 확정하는 순간**이며(카운트다운 3초 동안 이미 결투 계획이 선다), 반대로 곡 종료 후에는 **마지막 액션의 복귀가 끝난 뒤에** 탐색으로 넘긴다.
- **⚠ 몸이 겹치는 것은 콜라이더로 못 막는다.** 플레이어·적 둘 다 `transform.position`을 **대입**한다(닫힌 보간·커브 구동) — 물리가 밀어낸 값은 다음 프레임에 소멸하고, 이동을 물리로 옮기면 도착 시각 계약(§6 임팩트 정렬)이 깨진다. 이격은 위치 계산 층에서 한다.
- **불가침 영역은 원이 아니라 캡슐이다** — 플레이어 원 ∪ 현재 상대 원 ∪ **둘을 잇는 통로**(`EnemyRing.SeparationPush`, `separationRadius` 1m). 통로가 곧 대시 경로이자 칼이 지나가는 선이라, 비우면 겹친 뒤 밀어내는 게 아니라 **닿기 전에 비켜서 있다**. 상대가 없으면 두 끝점이 같아져 **그대로 원**이 된다(분기 없음).
- **⚠ 미는 것은 적뿐이고, 그것도 `IsIdle`인 적뿐이다.** 플레이어는 도착 시각과 거리 커브가 위치를 소유하고, 이동 중인 적은 `Destination`이 결투 계획의 입력이다(§11-1) — 밀면 플레이어가 밀린 자리로 달려간다. **현재 상대는 캡슐의 끝점이라 애초에 위반자가 아니다**(거리 커브의 음수 = 관통은 의도다, §11-9).
- **⚠ 밀어내는 방향은 선분에 수직이다.** 방사로 밀면 통로 한가운데 선 적이 통로를 **따라** 미끄러질 뿐이다. 수직이라야 옆으로 비켜서고, 그래야 화면에서 "군중이 갈라진다"가 된다.
- **⚠ `LateUpdate`에서 돈다**(`TickSeparation`). `Update`면 `EnemyView.TickMove`·`PlayerCombatMover`의 보간과 실행 순서가 안 정해져 밀어낸 값이 **같은 프레임 lerp에 덮인다**(§7-3 `TickPendingKills`와 같은 근거). 밀린 값이 살아남는 이유는 대상이 idle이라 이동 보간이 꺼져 있고 배회가 `+=` 증분 경로이기 때문 — **새 상태 필드가 없다.**
- 상세: `docs/ActorSeparation/` · 무대 배치: `docs/StageTraversal/` (폐기: `docs/DuelConverge/`의 리시·대기석 결정)
### 11-6. 무대의 적 — 전원 미리 세우고, 벨 때마다 준다 (CombatLegibility)
- **적은 곡 시작 전에 <b>전원</b> 태어나 무대 원 안에 흩어져 서고, 무대 전체에 고르게 나눈 자기 자리 주위를 배회한다.** 그중 지금 패턴이 요구하는 하나만 표적(`currentOpponent`)이 되고, 하나는 다음 상대 후보로 기다리며, 나머지는 예비 적이다. 목록은 **`ring` 하나뿐**이다.
- **⚠ 인원의 축이 둘이다** — **총원**은 채보가 정하고(`ChartPlayer.CountKills` = `killOnSuccess` 엔트리의 처치 수 합 → `PrepareStage(total, maxEngaged)`), **동시에 서 있는 수**는 씬이 정한다(`maxAliveEnemies`, 기본 10). 처치마다 하나씩 보충하되 **총원을 넘기지 않으므로**(`spawnedTotal < stageRosterCount && ring.Count < effectiveMaxAlive`) 인원이 0까지 마르고 **마지막 엔트리에서 무대가 정확히 빈다.** "정리했다"가 화면에 남는 것이 이 모델의 요구다.
  - **⚠ 총원을 그대로 세우면 안 된다** — 30명짜리 채보가 곡 시작에 30명을 한꺼번에 세운다. 첫 스폰은 `min(총원, 동시 인원)`이다.
  - **⚠ 동시 인원 상한이 교전 인원을 모르면 다음 상대 후보가 설 사람이 없다.** 그래서 `ResolveMaxAlive`가 `maxEngaged + 1`까지 **끌어올리고 경고를 찍는다** — 올리기만 하므로 크게 적은 쪽의 의도는 존중된다. `WarnPoolCapacity`가 `EnemyDefinition.MaxPoolSize`도 같이 본다(못 담으면 곡 도중 `Instantiate`, §5).
  - **⚠ 교전 인원은 `EnemyDirector`가 정의하지 않는다** — 그 수의 소유자는 **`Pattern`**이다(아직 필드는 없다). `PrepareStage`의 둘째 인자가 그 자리이고 지금은 호출부가 1을 넘긴다. 두 곳이 정의하면 어긋난 조합이 조용히 만들어진다(§5가 `Attacker`·`impactOffset`을 패턴에 둔 것과 같은 근거 — "이 획이 몇을 베는가"는 모션의 성질이다).
  - **⚠ 엔트리 수가 아니라 합이다**(`ChartPlayer.CountKills` = `killOnSuccess ? 패턴의 EngagedCount : 0`의 합). 처치는 **전원 또는 아무도**라(`killOnSuccess`가 bool로 남은 이유) 한 항이면 충분하다. `MaxEngagedOf`가 동시 인원 하한을 같이 센다.
  - **⚠ 마지막 엔트리가 `killOnSuccess`여야 한다**(굽기 툴이 저장을 막는다, §5). 그래야 마무리 실루엣(§14)이 터지는 프레임에 적이 하나도 안 남는다 — **런타임에 맞추는 코드가 0줄**이다.
  - **마름 방지 가드는 `TakeNearestTarget` 하나뿐이다.** 무대가 비었는데 처치 패턴이 남았으면 한 명 세우고 경고를 찍는다 — 채보와 런타임이 어긋난 경우이지 정상 경로가 아니다.
- **⚠ `StageMode.Loop`에서는 잔여가 구조적으로 0이다**(실패하면 재시도돼 결국 전부 성공한다, §16). `Linear`에서만 실패한 처치 엔트리만큼 남고, 그것은 `ChartPlayer.FinishRoutine`의 `DissolveAll`이 지운다 — **실루엣을 기다린 뒤, 오디오 페이드 앞**이라 소멸이 화면에 보인다.
- **쉬는 적은 무대 전체에 고르게 선다**(docs/SpreadAndStandby) — 예전의 거리 세 단계(교전 · 대기 `engageDistance` · 후방 `standoffDistance`, 플레이어 둘레 두 겹 궤도)는 **폐기됐다**. 슬롯이 플레이어 기준이라 플레이어가 달리면 적 전체가 우르르 따라오고 무대 반대편이 비었다.
  - **자리는 해바라기 배치다**(`EnemyRing.SpreadSlots` — 반경 `R·√((i+0.5)/N)`, 각도 `i × 137.5°`, `R = stageRadius − homeEdgeMargin`). 결정적이고 반발 계산이 없다.
  - **⚠ 인원이 바뀔 때만 다시 짠다**(`RebuildHomes` — 교전 진입·복귀·처치·보충·후보 지정). 매 프레임 짜면 서로 자리를 바꾸며 가로지른다. 배정은 **가까운 짝부터 탐욕 매칭**이라 인원이 하나 바뀌어도 이동이 작다.
  - 자리에 서 있으면 죽은 그림이라 **반경 `homeDriftRadius`(0.75m) 원을 천천히 돈다**(`orbitSpeed`·`orbitReverseInterval`, 개체마다 위상이 다르다).
  - **⚠ 목표가 플레이어–상대 통로 안이면 `KeepOutOfDuelLane`으로 비켜 선다** — 안 그러면 이격(`TickSeparation`)과 매 프레임 싸워 떤다(플레이어가 무대를 가로지르며 자리 위를 지나간다).
  - **다음 상대 후보(`standbyOpponent`)는 이 배치에서 빠진다** — 끝 자리에서 **자기가 원래 있던 쪽으로** 대기 거리만큼 떨어져 서고(다가오는 동안 방향이 안 바뀐다), 계획된 통로를 비키고 무대 안으로 잘린다. **기습 후보에서도 빠진다**(떠나면 기다린 의미가 없다). 기습 예약·교전 진입·풀 반납이면 비워지고 다음 `BindReservation`이 새로 뽑는다.
  - **⚠ 자리가 멀면 달려서 따라잡는다**(`EnemyDirector.WanderSpeedFor`). `catchUpStartDistance`(1m) 안쪽은 걷기 속도, 넘친 거리에 비례해 `maxWanderSpeed`(5 m/s)까지 빨라진다(비례 추종이라 감속 코드 0줄). `EnemyView`가 실제 속도(`smoothedSpeed`)로 Walk↔Run을 히스테리시스(`runEnterSpeed` 2.6 / `runExitSpeed` 2.0)로 가르고, **달리는 동안은 진행 방향을 본다**(`Run`은 전진 단일 클립 — 플레이어를 보며 달리면 게걸음이다, `TickGaze`가 물러난다). 배속은 `RunSpeed`(÷ `runClipSpeed` 3.44)이고 ⚠ **결투 접근의 `Run`과 같은 스테이트라 `ApplyLocomotion`이 1로 되돌린다**. 상세: `docs/WanderCatchUp/`
  - **⚠ 풀 반납에서 자리·후보를 지운다**(`ReleaseEnemy` 첫 줄) — 안 지우면 다음 대여가 예전 자리·후보 자격을 물려받는다.
  - **⚠ `separationRadius`는 `standbyDistance`보다 작아야 한다** — 크면 후보가 대기 자리에서 계속 밀린다.
  - **⚠ 기즈모가 목표를 다시 계산하지 않는다** — 위상·통로 회피를 복제하면 `TickWander`와 조용히 어긋나므로 `EnemyView.WanderTarget`을 읽는다. 자리(회색)·후보와 끝 자리(노랑)를 그린다.
- **⚠ "교전 중인 적"은 집합이다** — 지금 크기가 1인 것은 구현 상태일 뿐이고, 앞으로 한 패턴이 여럿을 상대한다. **묻는 곳은 `EnemyDirector.IsEngaged(view)` 하나**이고(배회 제외·거리 단계·이격 면제·기즈모 색이 전부 이것을 부른다) 여럿이 되면 **그 한 줄만 바뀐다.** `== currentOpponent`를 다른 곳에 새로 적으면 넷 중 하나를 빠뜨린다. 남은 자리(상태 필드·불가침 캡슐 N개·카메라 칸·거리 커브의 대표 하나·배정 루프)는 `docs/CombatLegibility/`의 표에 있다.
- **⚠ 표적에게는 가드 자세를 준다**(`EnemyView.BeginGuard`). 표적이 얻는 시각적 사실이 "배회를 멈춘다" 하나인데 나머지가 계속 도므로 **정지가 배경이 아니라 움직임이 배경**이라 멈춤은 신호가 못 된다. 무연출 폴백 경로(`AssignAttack`/`AssignFeint`에 클립이 없거나 창이 `minFeintWindow`보다 짧을 때)에서 `LookAtInstant` + `guardIdleClip`(`Samurai_BlockIdle`)을 상체 레이어(§11-7)에 얹는다.
  - **⚠ 그 클립은 배회 상체 후보에서 코드가 자동으로 뺀다**(`NextUpperIdleClip`). 비표적이 같은 자세를 쓰면 **"가드 = 지금 표적"의 뜻이 둘로 갈린다.** 에셋을 고치지 않는 이유는 배선이 한 곳(`guardIdleClip`)뿐이라 어긋날 수가 없어서다.
  - 해제는 따로 없다 — `Resolve`의 `reactionUntil`과 `MarkDying`의 `Phase.Dying`을 `TickUpperBody`가 이미 보고, 풀 반납은 `ResetState`가 되돌린다.
  - **⚠ `EnemyFeint`(§11-4)는 손대지 않는다** — 배선돼 있으면 그쪽이 이긴다. 바뀐 것은 **폴백이 Idle에서 가드로** 바뀐 것뿐이라 기존 패턴 회귀가 0이다.
- **스폰 자리는 `PickStagePosition`(무대 원 안, 화면 밖)이고 등장은 `SpawnAt` 하나로 격리돼 있다** — 균열 등장(§11-11)·화면 밖 걸어 들어오기·예산·시선 배선이 전부 그 안이다. `spawnStagger`로 한 명씩 시차를 둔다.
- **⚠ 무리(cluster) 모델은 폐기됐다.** `active`/`staged` 두 덩어리, 집결지(`DesignateStagedCenter`), 승격(`PromoteClusterIfEmpty`), 보충(`ReinforceActiveIfThin`), 사망 1 : 스폰 1이 전부 사라졌다. 이유는 셋이 한 덩어리였기 때문이다 — **인원이 안 줄고**(항상 `clusterSize × 2`), **후보 넷이 2m 안에 뭉쳐** 거리 선택이 임의로 보이며, **집결·승격·보충이라는 세 종류의 이동**이 상시 돌았다. 대가로 거리 이산화가 돌아오지만, 무대 원 전체(반경 8m)에 흩어지므로 오히려 선택지가 무리 모델보다 많다.
- 상세: `docs/CombatLegibility/` · 폐기된 무리 모델: `docs/EnemyCluster/`

### 11-11. 균열 등장 (EnemySpawnWarp)
- **적은 씬의 균열에서 태어나, 균열에 붙은 채 길게 늘어난 줄로 자기 자리까지 끌려 나온다.** 도착하면 그 줄이 몸으로 빨려 들어가며 원형이 된다(레퍼런스: 틱톡 Time Warp Scan). **연출 전용**이고 판정에 개입하지 않으며, 배선이 비면 조용히 예전 경로(화면 밖 스폰)로 돌아간다.
- **균열 목록은 `EnemyDirector.riftPoints`가 든다** — `RiftController`는 무늬와 발광만 미는 순수 연출이라 적을 내는 일을 모른다. 자리에서 **가장 가까운** 균열 하나가 그 적의 등장 지점이고, **꺼진 균열은 후보에서 빠진다**(`Encounter`가 상태에 따라 `SetActive`로 끄므로 §9의 상태 표가 그대로 따라온다).
- **⚠ 이 경로에서는 절두체 판정을 안 쓴다.** 화면 밖 스폰(`EnemyRing.PickSpawnNearCluster` + `spawnMaxOffset`)은 **팝인을 숨기는 장치**였는데 이 연출은 반대로 **보이는 것이 목적**이라 근거가 반전된다 — `SpawnAt` 주석이 예고해 둔 지점이 정확히 여기다. 균열이 없을 때만 그 경로가 남는다.
- **⚠ 길이는 상수가 아니라 균열까지의 실제 거리다.** 상수면(처음에 2m로 뒀다) 9~16m 떨어진 균열에 **닿을 수가 없어** 화면에는 "조금 찌그러진 적이 뛰어온다"만 남는다. `scan = 1`인 정점이 정확히 균열에 앉아야 **줄이 균열에 붙어 있다**가 성립한다.
- **⚠ 공간 변환은 렌더러마다 한다.** 정점은 **그 렌더러의** 오브젝트 공간에 있고 모델 자식은 FBX 보정으로 돌아가 있다(현재 적: X축 270도). 루트 기준으로 축을 넘기면 축이 몸의 **두께 방향**에 얹혀 스캔 좌표가 사실상 상수가 되고, 늘어나는 대신 **몸이 통째로 몇 cm 밀린다**(= 화면에서 아무 일도 안 일어난다). 길이도 같은 변환을 탄다(`InverseTransformVector` — 방향이 아니라 벡터라 모델 스케일이 1이 아니어도 끝이 균열에 앉는다).
- **⚠ 몸 길이를 바운즈로 재면 줄이 끊긴다.** 사람 메쉬는 AABB를 안 채워서 꼬리 정점의 스캔 좌표가 **0.69**에 그쳤고(= 거리의 69%에서 끊김), 그 측정을 **쉬는 포즈**로 하면 여전히 **0.84**다(A포즈가 재생 포즈보다 넓다). `BakeMesh(useScale: false)`로 **지금 포즈**를 굽고 정점 투영의 최소·최대로 재면 0..1에 정확히 펴진다. 작업용 `Mesh`·`List`는 정적으로 재사용해 **스폰마다 할당이 0**이다(§5).
- **구간이 둘이다 — 이동과 수축.** 이동(`spawnWarpDuration`, 기본 1초) 동안 꼬리가 균열에 앉은 채 줄이 길어지고, 도착 뒤 수축(`spawnRetractDuration`, 기본 0.35초)에서 길이가 0으로 줄며 스캔 띠가 꼬리에서 머리로 쓸려 온다. **⚠ 도착과 동시에 놓으면 줄이 끊기는 것으로 보인다** — 그 0.35초가 '원복'의 그림 전부다.
- **연출 중인 적은 아무 일도 맡지 않는다.** `EnemyView.BusyReasonBy`에 한 줄(`"등장 연출 중"`)이면 배회·기습 후보·매 프레임 이격이 **한 술어로 동시에** 빠진다(§11-2·§11-8과 같은 진실의 원천). **상대 배정(`TakeNearestTarget`)만 따로 막는다** — 거긴 일부러 좁은 술어(`HasPendingAction`)를 써서 이동 중을 안 막기 때문이고, 안 막으면 **늘어난 몸에 칼이 닿는다**. ⚠ 후보가 0일 때의 폴백은 그대로 둔다(상대가 없으면 그 패턴에 벨 대상이 아예 없다).
- **소멸(§11-3 `Dissolve`)의 시간축을 뒤집은 쌍둥이다.** `DissolveSwap` 인스턴스를 **같이 쓴다** — 죽는 것과 태어나는 것은 동시에 일어날 수 없고, 그래서 스왑·원복·**풀 반납 함정(`ResetState`)이 공짜로 따라온다**. ⚠ 평소 입는 툰 머티리얼에는 `_Warp`가 없다 — **갈아끼우는 단계가 있어야 화면에 보인다**.
- **⚠ 프리웜은 `PrepareStage`와 떼어 낼 수 있어야 한다**(`EnemyDirector.PrewarmStage`). 등장을 늦추는 연출(예: 컷신이 끝나는 순간에 적이 나온다)에서 `PrepareStage`를 늦추면 **적과 절단 세트의 `Instantiate`가 판정 직전에** 온다(§5). ⚠ `PrefabPool.Prewarm`은 **멱등이 아니라서** `Prewarm`에 `prewarmed` 가드가 있다 — 없으면 두 번째 호출이 인스턴스를 다시 만들고 상한 넘은 만큼 파기해 **피하려던 히치를 그대로 낸다**.
- 튜닝은 `EnemySpawnWarpMaterial` 한 곳(`_EdgeColor`·`_EdgeWidth`)과 디렉터의 시간 노브 둘뿐이다. ⚠ `_WarpStretch`·`_WarpSpan`·`_WarpAxisOS`·`_WarpCenterOS`는 **런타임이 채운다** — 인스펙터 값은 툴 미리보기용이다.
- 상세: `docs/EnemySpawnWarp/`

### 11-7. 배회 상하체 분리 (EnemyUpperBody)
- **배회 중에는 상체를 클립 하나가 덮는다.** `Walk` 블렌드 트리의 `WalkForward`는 칼을 **한 손**으로, 나머지 `_HS` 셋은 **두 손**으로 잡는데, 블렌드는 본 회전을 가중 평균하므로 대각선 이동에서 **두 파지 사이의 어중간한 포즈**가 나왔다. 배회는 궤도 슬롯 추적이라 대각선 성분이 상시 존재해 그 구간 대부분이 그 상태였다.
- **해결은 마스크 레이어 하나다** — `EnemyAnimator`의 `[1] Upper Body Layer`(Override, weight 0, `EnemyUpperBodyMask`) + `UpperIdle` 스테이트. 하체는 블렌드 트리가, 상체는 Idle 클립 하나가 소유하므로 **파지가 섞일 수가 없다**. 방향 클립이 몇 개로 늘어도 안 깨진다.
- **마스크는 body-part 토글만 쓴다**(현재 `LeftArm`·`RightArm`·`LeftFingers`·`RightFingers`). ⚠ 적(`Spine`/`Bip001…`)과 플레이어(`root/pelvis/spine_01…`)는 **본 이름 체계가 완전히 달라** transform path 마스크는 리그에 묶인다 — 둘 다 Humanoid라 body-part 마스크만이 양쪽에 붙는다(`PlayerAvatarMask`는 path 기반이라 재사용 불가하며 현재 미사용).
- **켜는 조건은 `walkingNow` 하나**다. 이미 히스테리시스를 통과한 "지금 배회 걷는 중인가"의 진실의 원천이라 새 판정을 만들면 그것과 어긋난다. **`Run`(결투 접근)은 단일 클립이라 켜지 않는다** — 켜면 오히려 달리기 상체가 죽는다.
- **⚠ 공격·사망·리액션에서는 반드시 내린다.** 그 클립들은 상체가 전부라 마스크가 덮으면 **칼을 휘두르지 않는 그림**이 된다. 조건은 `ApplyLocomotion`과 같은 식(`Windup || Dying || reactionUntil`)이며, 해제는 **두 곳**이다 — 진입 요청을 꺾는 `SetUpperBody`와, 이미 켜진 뒤 공격이 시작된 경우를 잡는 `TickUpperBody`.
- **⚠ 웨이트 보간은 `Update`에 있다(`TickWander` 안이 아니다).** 배회가 끝나면 `TickWander`가 즉시 return하므로 거기 두면 **웨이트가 1에 굳는다.**
- 상체 클립은 `Samurai_Idle`/`Samurai_BlockIdle` 중 **배회 진입마다** 하나를 뽑는다(직전 것 회피). 매 프레임 뽑으면 떨리고, 스폰 때 한 번만 뽑으면 그 적은 곡 내내 같은 자세다. 교체는 기존 `AnimatorOverrideController` placeholder 방식 그대로다.
- 풀 반납(`ResetState`)에서 웨이트·목표·직전 인덱스를 되돌린다 — 안 하면 **다음 대여가 상체가 굳은 채 나온다**.
- 상세: `docs/EnemyUpperBody/`

### 11-8. 기습과 회피 (EnemyAmbushDodge · AmbushVisibility)
- **`DodgeDirector`**: 플레이어 애니메이션 **공백**에 적 하나가 끼어들어 찌르고, 플레이어가 회피 키(Space)로 피하는 사건의 유일 관리 지점. 자리는 `CharacterActionPlayer.OnIdleWindow`가 준다(도착 뒤 ~ 다음 액션 클립 시작 전). **판정 파이프라인에 개입하지 않는다** — `PatternHandler`는 패턴 판정의 단일 소유자로 남고 회피는 자기 시계로 판정한다.
- **⚠ 경고 시간은 상수다**(`minRingExposure` = `maxRingExposure` = **1.0초**). "언제나 같은 시간"이 이 기능의 요구다.
  - **자격 검사가 안전장치다** — `RequiredLead = max(와인드업, minRingExposure)`이고 `PickClipWithin`이 그보다 리드가 짧은 클립을 거르므로, **발동한 기습은 반드시 리드 ≥ 노출**이다. 약속보다 짧게 보이는 경우가 구조적으로 안 생긴다.
  - **⚠ `lead`는 창 길이가 아니다** — `start`가 아니라 `now`부터 재므로 **대시 구간을 포함한다.** 링·적 클립은 플레이어가 이동 중이어도 성립한다(링이 `ScreenSpaceOverlay`라 이동과 무관). 공백에 요구되는 것은 **구르기뿐**이다(`minIdleWindow` = `dodgeWindow + rollMoveDuration + margin`).
  - 그래서 **노출을 늘려도 빈도가 안 깎이는 게 아니라 깎인다** — 그 대가는 후보 선정이 되찾는다. 지금 빈도를 붙잡는 유일한 장치는 `cooldown`(3초)이다.
- **후보 선정은 두 번 시도한다** — 사전 접근(`OnDuelScheduled`, 한 패턴 앞)과 늦은 선정(`HandleIdleWindow`). 한 번만 하면 그 순간 조건을 만족하는 적이 없을 때 창이 통째로 날아간다.
  - **후보는 무대에 선 적 전부다**(`PickIdleAmbusher`가 `ring`을 본다). 예전에는 무리로 갈려 있어(`active`/`staged`) 후보가 구조적으로 자주 0이었는데, 무리가 사라지며 그 구분 자체가 없어졌다(§11-6) — 남은 질문은 **거리가 아니라 도착 가능성** 하나다.
  - **⚠ 묻는 것은 "먼가"가 아니라 "제때 닿는가"다**(`canReach` → `EnemyView.TravelTime`). 집결지 거리는 창에 비례해 3~8m로 변하므로 거리로 뭉뚱그려 막으면 **가까울 때까지 버린다.** 마감은 임팩트가 아니라 **클립 시작**(`impact − lateStageWindup`)이다 — 와인드업 동안에는 이미 서 있어야 칼이 어긋나지 않는다.
  - **기습이 끝난 적은 제자리에 남는다**(`ReleaseAmbusher`는 예약만 푼다). 다음 프레임에 `TickWander`가 궤도 슬롯을 다시 주므로 돌려보낼 집결지가 없다 — 하나가 튀어나와 찌르고 그 자리에서 다시 섞이는 것이 그 사건의 전부다.
- **닷지 포인트는 화면 우하단에 고정된다**(`DodgePointView`). 예전에는 적을 따라다녔고 그래서 **적이 화면 밖이면 단서가 사라지고 중앙에 오면 패턴 링과 겹쳤다.** 자리를 고정하면 둘 다 존재하지 않는 문제가 되고, 그 클래스는 카메라를 아예 모르게 된다(월드→화면 투영·`LateUpdate` 규율이 통째로 사라졌다).
  - ⚠ **패턴인풋 밖이어야 한다** — Point_3이 (700,−700)이다. 씬에서 `Canvas` **직속**이어야 하며, `PatternHandler`(1400x1400)의 자식으로 두면 그 rect 기준 앵커가 되어 캔버스 좌표로는 패턴 영역 한가운데에 온다.
- **역할이 갈린다 — 아웃라인 = 누가·어디서 / 닷지 포인트 = 지금.** 링이 자리를 못 말하게 된 대신 기습자에게 아웃라인을 켠다(`EnemyView.SetHighlight`). 배선은 `Fire()`(= 텔레그래프 시작 = 카메라·소리와 같은 순간)이고 끄는 곳은 `Finish()`·`Abort()` **양쪽**이며 `ResetState`도 끈다(안 끄면 **다음 대여가 빛나는 적으로 나온다**).
  - 구현은 **레이어 스왑 하나**다 — URP `RenderObjects` 피처(`AmbushOutline` 레이어 → `AmbushOutlineMaterial`)가 그 레이어만 한 번 더 그린다. 프리팹·머티리얼·셰이더를 안 건드리고 튜닝은 머티리얼 한 곳(`_OutlineColor`·`_OutlineWidth`)에 모인다.
  - **⚠ 깊이 상태를 건드리면 안 된다.** `CelOutline`은 메쉬를 부풀려 **뒷면만**(`Cull Front`) 그리는 셸 방식이라 **깊이 테스트가 겹치는 부분을 잘라내야 테두리만 남는다.** `depthCompareFunction = Always`로 열면 셸이 앞면 위에 그려져 **적 표면 전체가 칠해진다.**
- **소리는 `SoundManager.Play(SfxTrigger)`만 부른다**(`AmbushTelegraph`/`DodgeSuccess`/`DodgeFail` — 각각 `Fire()`·`Succeed()`·`Fail()`). `DodgeDirector`가 오디오를 직접 만지지 않는다(카탈로그 조회·풀은 매니저 관할). ⚠ **클립이 아직 카탈로그에 미배선이라 지금은 무음**이다 — 버그가 아니라 에셋이 안 꽂힌 상태이며, 넣으면 코드 변경 없이 난다.
- **⚠ 찌르러 서는 자리도 통로를 비켜야 한다**(`EnemyDirector.KeepOutOfDuelLane`). `PlaceAround`는 플레이어와 기습자 자신의 방위만 보는데 **후보를 무대 전체에서 고르므로** 그 방위가 상대 방향과 겹치는 경우가 흔하다 — 그대로 두면 **둘 사이에 낀 채로 선다**. 그리고 기습자는 `hasPendingAttack`이라 매 프레임 이격이 **설계상 건너뛰므로**(찌르러 온 적을 밀면 칼이 빗나간다) **서기 전에 피하지 않으면 아무도 못 치운다**. 통로의 정의와 미는 식은 `EnemyRing.SeparationPush` 그대로 — **새 개념이 0개**다.
  - **⚠ 연타(§2-1)에서 특히 오래 굳는다.** `RaiseIdleWindow`가 공백의 끝을 마무리 일격의 시작으로 잡는데 연타 타격은 **예약이 아니라 입력이 모는 별개 경로**(`HandleMashHit`)라 모델에 안 잡힌다 — 실측 연타 창이 **3.2초**(일반 패턴 노드 스팬 p50 0.8초)라 그 구간이 통째로 "서 있는 공백"으로 신고되고, 기습 임팩트가 창 끝(−0.45초)에 박혀 **면제가 2.7초 지속된다**. 자리를 고칠 뿐 이 오보 자체는 남아 있다(연타 중 기습 빈도가 높은 것이 그 증상이다).
- **회피 착지점은 구르기 <b>시작</b> 시각에 비운다**(`EnemyDirector.ClearSpot` — 캡슐이 점으로 무너진 특수해). 원호 중심이 현재 상대라 착지점은 통로 **밖**이고, 그래서 §11-2의 매 프레임 이격에 안 걸린다. `ScoreSpot`이 좌/우 중 빈 쪽을 고르지만 그건 점수일 뿐 보장이 아니다. **도착이 아니라 출발 시각인 것이 핵심** — 도착 후에 밀면 겹친 프레임이 이미 나온 뒤다. **기습자에게 예외 처리가 없다**: `Fire()`의 `AssignAttack` 이후 `hasPendingAttack`이라 `IsIdle`이 false로 자동 제외되고, 사전 접근 중에는 `"이동 중"`으로 걸린다.
- 상세: `docs/EnemyAmbushDodge/` · `docs/AmbushVisibility/` · 측정 기록과 폐기된 대안(예보·슬롯 저작): `docs/AmbushSlot/` · `docs/AmbushLookahead/`

### 11-9. 결투 거리 커브 (DuelDistanceCurve)
- **간격은 노드마다 든 시간 함수다** — `Pattern.nodeDuelCurves`(원소 i = 노드 i, 거리·높이 쌍, docs/DuelDistanceCurve/Plan_NodeDuelCurve). **키 시간 = 그 노드가 끝나는 시각 기준 상대초**(0 = 노드 입력 + `goodWindow` + `ImpactOffset`, 마지막 노드면 임팩트), 값 = **절대 간격 m**. 노드 i는 `(노드 i−1 끝, 노드 i 끝]`을 그리고(노드 0은 그 이전, 마지막은 꼬리까지), 빈 칸은 앞 노드 커브를 이어 쓰며, 경계 단차는 `DuelGap.NodeBlendDuration`(0.1초) 동안 잇는다(툴은 경고). **시계는 그대로 임팩트 기준 `rel`이고** `nodeEndRel[i] = 노드 i 입력 − 마지막 노드 입력`(판정 창·보정이 상쇄 — 씬 값 불필요)으로 노드 기준을 만든다 — `PatternQueuedInfo.NodeTimes` → `Reservation.nodeEndRel` → `DuelPlan.NodeEndRel`. 계산은 `Pattern/Core/DuelGap`(asmdef·테스트됨) 하나이고 런타임·짝 에디터·슬라이서가 **같은 함수**를 부른다(툴은 노드 간격 근사 — 미리보기 BPM, 슬라이서·점검은 `Pattern.ToolNodeGapSeconds` 0.5초). **커브가 전부 비면 상수 경로**(`defaultDuelGap` 1.5m + `duelDistanceOffset`). 예전 패턴 단위 커브(`duelDistanceCurve`/`duelHeightCurve`)는 120 BPM · 1박으로 잘라 이관하고 삭제했다. 동작 패널이 노드 클립의 Impact 프레임 칼날 리치를 재 **추정값**을 보여 준다(`SlashPathAnalyzer.TryMeasureReach`, 런타임은 안 읽는다).
- **적은 고정, 플레이어만 움직인다.** 그래서 간격은 파생값이 아니라 `enemy − player(t)`라는 **정의**다. 음수면 플레이어가 적을 **지나쳐 뒤로** 나가고 **회전은 안 건드린다**(등 돌린 채 지나침 = 참격 후 잔심).
- **⚠ 결정타 재생 중 시각의 출처는 `CharacterActionPlayer.DuelCurveTime`이다** — `Time.time − impactTime`을 쓰면 셋이 어긋난다: ① 히트스톱은 `AttackSpeed = 0`으로만 걸려 **시계는 계속 흐른다**(캐릭터는 얼었는데 몸만 미끄러짐 = "렉") ② `AttackSpeed` 압축이 걸리면 칼 리치와 간격의 대응이 깨진다 ③ 다중 히트스톱 예산은 재생을 F만큼 일찍 시작한다. **재생 헤드에서 파생하면 셋 다 공짜로 성립한다**(`clipConsumed`·`playSpeed`·`playingBaseSpeed`). 액션이 없으면 `NaN` → 구동 정지 = 홀드.
  - **결정타 이전(합 구간)은 두 번째 시계다**(`CharacterActionPlayer.PendingDuelCurveTime` = `(Time.time − pendingScheduleStart) − pendingAuthored`). 재생 헤드가 없지만 그 구간엔 히트스톱도 압축도 없고 정지 예산은 예약 시각에 이미 들어 있어 위의 셋이 성립하지 않는다. **결정타가 시작하는 순간 두 시계가 같은 값(`−pendingAuthored`)이라 이음매가 없다.** 고르는 곳은 `PlayerCombatMover.ResolveCurveTime` 하나다(주인 대조 → 재생 중이면 헤드, 예약만 있으면 이쪽, 아니면 `NaN`). ⚠ **연타는 뺀다**(§2-1). ⚠ 예정 시각을 따르므로 늦게 친 노드는 합 클립이 Impact까지 따라잡는 동안 거리와 몇 프레임 어긋난다(Impact에서 다시 맞는다). ⚠ `DuelCurveTime`의 뜻은 넓히지 않았다 — `IsCurveDriving`(인수인계 보류)이 "재생 중인 결정타"만 묻는다. 합 구간에서 구르면 복귀가 첫 키가 아니라 **이동이 끝나는 시각의 커브 값**으로 간다(`ResumeBlend`). 상세: `docs/DuelDistanceCurve/Plan_ExchangeCurveDrive.md`
- **⚠ 커브가 음수로 끝나는 패턴은 그 교전이 끝날 때 결투 축이 뒤집힌다**(`Pattern.DuelCurveEndsBehind` → `EnemyDirector.ResolveReservation`). **뚫고 지나간 자리가 다음 패턴의 앞자리가 된다** — 안 뒤집으면 `BuildDuelPlan`이 다음 자리를 원래 앞에 잡아 **플레이어가 적을 관통해 되돌아온다**(`playerShare`가 1이라 플레이어 위치가 식에서 소거되고 **어느 쪽에 설지는 축만이 정한다**).
  - **⚠ 성패를 안 본다** — 조건은 "상대가 살아남았다 + 커브 끝이 음수"다. 사슬(§11-5, `killOnSuccess = false`)의 **성공**도 상대가 살아남아 증상이 같다. 성공+처치에서 안 보였던 것은 상대가 바뀌어 `BuildDuelPlan`이 이미 `previousAxis`를 비우기 때문이다.
  - **⚠ 비우는 게 아니라 뒤집는다.** 계획은 임팩트보다 이르게 잡히므로(완료 = 마지막 노드, 임팩트는 `goodWindow` 뒤) 비우면 **아직 관통 전인 위치**에서 축이 재파생돼 증상이 그대로 남는다. 뒤집으면 `DuelGap.ResolveAxis`가 관통 전/후 어느 쪽에서 물어도 같은 답을 준다(테스트가 지키는 지점).
  - **⚠ `ResolveAxis`의 기존 가드는 그대로 둔다** — 그것은 *전이 상태*(커브가 그리는 도중)에서 축이 파생되는 것을 막는 장치이고, 이쪽은 *저작된 최종 상태*를 반영하는 별개 사건이다. **둘을 가르는 정보가 끝 키의 부호다.**
  - **저작 필드가 0개다**(§2-1·§11-10과 같은 관용구 — 분기가 아니라 데이터로 갈린다). 돌아서는 회전도 새 코드가 0줄이다: 플레이어는 `PlayerCombatMover.ApplyPlan`의 기존 회전이, 적은 `EnemyView.TickGaze`가 한다.
- **높이도 같은 커브 관용구다**(`NodeDuelCurve.height`, `DuelGap.HeightAt`) — 키 시간·구간 규칙이 **간격 커브와 같다**(그 노드가 끝나는 시각 기준)이고 값은 **지면 기준 절대 높이 m**다. 비우면 0(지면)이라 회귀 0. 도약·낙하 참격이 이것으로 표현된다.
  - **⚠ 지면 Y를 구동 시작에 캐시한다**(`PlayerCombatMover.curveGroundY`) — 매 프레임 현재 Y를 읽으면 **자기 출력이 다음 프레임 입력이 되어 높이가 누적된다.**
  - **⚠ 높이를 `ResolveAxis`·`EndsBehind`에 섞지 않는다** — 그 둘은 **평면** 거리(관통 여부) 판정이라, 섞으면 공중에 뜬 것이 "지나쳐 뒤로 갔다"로 읽힌다.
  - **⚠ 구르기는 높이도 놓는다**(주인 순서 그대로) — 안 놓으면 도약 중 회피가 **공중에 뜬 채로 원을 그린다.**
  - **⚠ `Attacker.Enemy`에서는 저작자 책임이다**(간격과 같은 근거) — 적 칼은 예약 시점 자리를 겨냥하므로 임팩트에 플레이어가 공중이면 빗나간다. 카메라 프레이밍(§7-2)이 바운즈를 보므로 도약이 크면 두 높이 노브의 전제(머리 높이 1.5)가 흔들린다.
- **⚠ 결정타 예약이 없는 공격 패턴(특별 처치가 아닌 키 베기 패턴 · 모든 콤보)은 세 번째 시계를 탄다** — `rel = Time.time − 임팩트 − 히트스톱 누적`(`PlayerCombatMover.UsesWorldClock`/`WorldCurveTime`, docs/PatternStudio A-2·A-3). 계획(`CurveRelToWorld`: 슬롯이 비면 `impact + rel`)·에디터 `t`와 같은 축이고, 마지막 노드 키 베기가 같은 임팩트에 정렬돼 `t = 0`의 리치가 맞는다. 시계가 계획 자신의 임팩트에서 파생돼 '직전 헤드로 튀는' 대조가 필요 없다. ⚠ KeySlashCombat 이후 이것이 없어서 **특별 처치가 아닌 모든 공격 패턴의 커브가 죽어 있었다**. 히트스톱 중에는 `CharacterActionPlayer.IsHitStopped` 프레임만큼 시계를 멈춘다(칼은 얼었는데 몸이 미끄러지지 않게). 꼬리도 인수인계 보류(`IsCurveDriving`) 대상이다. 마지막 키 베기의 칼 닿는 순간은 `EarliestCutTime` 바닥이다(그 전에 출발 상한이 못 끊는다).
- **커브가 없으면 간격은 `EnemyDirector.defaultDuelGap`(1.5m) + `duelDistanceOffset`**이다 — 예전의 씬 앵커 거리(`DuelBaseDistance()`)는 지웠다. 툴 프리뷰도 `DefaultDuelGap`을 읽는다(씬이 없으면 같은 1.5).
- **교전 배치의 원점은 임팩트 순간 플레이어 자리**(`EnemyPosition − Axis × DuelGapAt(0)`)다 — `EngageSlots`의 정의이자 에디터 패드의 원점. 예전엔 `plan.PlayerPosition`(커브 첫 키 자리)이라 첫 키 간격 ≠ 임팩트 간격이면 적들이 밀려 섰다.
- **구동 구간 = 도착 이후 ~ 커브 끝**(합 구간 포함, 연타 제외). ⚠ 임팩트 이후 꼬리는 다음 교전 출발 상한(§11-2 `minTravelWindow`)에 잘릴 수 있다 — 관통 도중이어도 자른다(다음 자리가 관통 방향이라 이어 간다). 도착 목표 간격이 커브 첫 키 값이고 도착 마감이 첫 키 시각 이전이라(`BuildDuelPlan`) 이음매가 연속이고, 구간 밖은 `AnimationCurve`의 기본 Clamp가 **끝 키 값으로 홀드**한다(홀드 코드 0줄). 채보의 창 길이와는 무관하다.
- **위치의 주인 순서**: `rolling`(구르기) > **커브 구동** > 수렴 이동. 구르기는 진입 시 커브 구동을 놓는다(구른 뒤 자리는 구르기가 정한다).
- **⚠ `Attacker.Enemy`에서는 저작자 책임이다** — 적 칼은 예약 시점의 자리를 겨냥하므로 임팩트 시점 간격이 저작값과 다르면 빗나간다. 막지 않는 이유는 툴 프리뷰가 그 어긋남을 그대로 보여 주기 때문.
- 저작: `Pattern Studio › 3 동작`(타임라인 `t`와 같은 축) — 기준 거리는 씬 `EnemyDirector.DefaultDuelGap`(씬이 없으면 1.5)에서 자동으로 읽고, **프리뷰는 런타임과 같이 플레이어를 움직인다**(적은 임팩트 자리 고정). 가이드: `docs/!Guides/Guide_CharacterActionTrim.md` / 상세: `docs/DuelDistanceCurve/`

### 11-10. 상호 공격 — 실패하면 플레이어가 맞는 `Attacker.Player` 패턴 (PatternCounter)
- **`Attacker.Player` 패턴에 `enemyAttack` 클립이 배선돼 있으면 적이 견제 대신 진짜 공격을 같이 휘두른다.** 두 칼이 같은 시각(`Deadline + ImpactOffset`)을 겨누고, **실패하면 적의 칼이 닿아 `OnPlayerHit`이 난다** — 즉 §6의 "`Attacker.Player`면 피격 자체가 없다"의 **유일한 예외**다.
- **저작 필드가 0개다**(`Pattern.CountersOnFail`은 게터). `Attacker.Player` + `enemyAttack`은 원래 `WarnUnusedSlots`가 "재생되지 않는 슬롯"으로 경고만 하던 **무의미한 조합**이라, 거기에 의미를 준다. bool을 따로 두면 "켰는데 클립이 없다"/"클립은 있는데 껐다"가 새로 생기지만 **클립 유무가 곧 의도면 그 부류가 원천 소멸한다**(§2-1의 "분기가 아니라 데이터로 갈린다"와 같은 관용구).
- **⚠ 반격(실패를 보고 그때 휘두르기)이 아니라 상호 공격이다.** 첫 미스에 배정하면 임팩트까지 남는 실시간이 `goodWindow`(0.1초)뿐이라 사망 클립과 같은 함정에 빠진다(§11-3). **견제와 같은 구간**(`BindReservation` ~ 임팩트)에 놓으면 창이 `Attacker.Enemy` 패턴과 완전히 같아져 그 문제가 통째로 사라진다.
- **성공 경로에 새 코드가 0줄이다** — `ResolveReservation`이 이미 성공+`Attacker.Player`에 `Pattern.EnemyHit`을 `impactTime − ReactionLead`에 예약하고, 그것이 적의 공격 클립을 **자기 임팩트 직전에 끊는다**(= "플레이어가 더 빨랐다"). `killOnSuccess`면 `EnemyDeath`가 끊는다.
- **⚠ 손댈 곳은 실패 경로 하나다 — 적은 아무 반응도 하면 안 된다.** `EnemyView.Resolve`는 실패에서 **반드시** parry/evade로 크로스페이드하는데, `Deadline`과 임팩트가 `ImpactOffset`밖에 안 떨어져 있어 **적 칼이 닿기 직전 프레임에 회피 모션으로 튄다.** `keepAttackClip`이 그 크로스페이드만 건너뛴다.
  - **⚠ 그래도 `Resolve`를 불러야 한다.** `ApplyLocomotion`이 `Phase.Windup`에서 스스로 물러나므로, 건너뛰면 `Windup`을 빠져나오는 경로가 (`Resolve`·`MarkDying`뿐이라) 사라져 **적이 영구히 갇힌다**. 대신 `reactionUntil`을 걸어 그 사이 로코모션·상체 마스크가 따라베기 잔여를 못 덮게 한다 — 기존 노브라 **새 상태 필드가 0개다**.
  - **⚠ 아직 시작 안 한 공격 예약은 살려 둔다**(`attackStillPending`). `ImpactOffset`이 와인드업보다 크면 Deadline 시점에 클립이 대기 중일 수 있고, 그때 `hasPendingAttack`을 지우면 **적이 안 휘두른 채 플레이어만 맞는다**.
  - **⚠ 넉백은 0이다** — 물러나면 자기 칼이 안 닿는다. 성공(사슬 중간)과 값은 같지만 근거가 반대라 분기를 따로 둔다.
  - **⚠ `OnEnemyReacted`는 `Evade`로 보낸다.** 넉백 0이라 그냥 두면 `Parry`로 읽히는데 적은 막은 게 아니라 **벴다**. `Attacker.Player`에서 `Evade`의 뜻이 이미 "플레이어가 맞았다"라 저작 규칙이 안 늘어난다(§7-4).
- **⚠ 견제의 `minFeintWindow` 가드를 물려받지 않는다.** 견제는 창이 짧으면 깜빡임이라 안 거는 편이 나았지만, 상호 공격은 **안 걸면 실패해도 안 맞는다**(규칙 자체가 사라진다). 창이 짧으면 `AssignAttack`이 시작 시점에 남은 시간으로 배속을 재계산해 스스로 벌충한다.
- **`PlayerHealth`·`CameraDirector`·`PatternHandler`는 한 줄도 안 고쳤다** — `OnPlayerHit` 하나에 체력 감소와 `PatternMiss` 카메라 큐가 이미 매달려 있다(§7-6).
- 저작: `Pattern Studio › 3 동작`의 **적 보조 슬롯 → `Attack`**(ImpactTime을 플레이어와 같은 `t = 0`에 찍는다) · `Pattern Studio › 6 채보 배치`의 **`상호 공격 · 실패 시 피격`** 배지.
- 상세: `docs/PatternCounter/`

### 11-4. 견제 — 표적이 된 순간부터 임팩트까지 (EnemyFeint)
- **`Attacker.Player` 패턴에서 적은 휘두르지 않는다** → 그 구간에 클립이 없어 **표적이 된 순간부터 베이는 순간까지 가만히 서 있었다.** `Pattern.EnemyFeint`(`ClipAlignment` 슬롯)가 그 구간을 채운다.
- **임팩트가 없는 슬롯이다.** 닿지 않는 동작이라 `ImpactTime`을 찍지 않고, 그러면 `ClipAlignment`가 트림 끝을 임팩트로 폴백해 **클립 끝이 임팩트 시각에 붙는다**(§6과 같은 정렬 규칙, 새 수학 없음).
- **⚠ 적 합이 있는 패턴에서는 앵커가 첫 노드다**(`Pattern.HasEnemyExchange`) — 견제가 첫 노드를 '묻고' 그 뒤 구간은 막기(합, §6-1)가 쓴다. `beats`가 있으면 박 길이(배속 ≥ 1)로 재생된다. 합이 없으면 예전 그대로 임팩트에 붙는다(회귀 0).
- **새 애니메이터 스테이트를 만들지 않는다** — `Attacker.Player`에서는 `Attack` 슬롯이 비어 있으므로 그것을 쓴다. 예약 필드도 공격과 공유하며(`hasPendingAttack`), 그래서 `Resolve`·`MarkDying`의 정리 경로가 공짜로 따라온다.
- **시작은 표적이 되는 순간이다**(`BindReservation`) — 도착을 기다리지 않는다. `playerShare = 1`이라 적 이동이 0이라서 기다릴 도착이 없고, 그 차이가 창 전체(`W`)를 쓰느냐 `0.735 × W`만 쓰느냐를 가른다.
- **트림 0.8초 이하가 기준이다.** 실측(`Dreamer_Lv10`, 86엔트리): `W`는 min 0.50 / p50 1.30 / max 2.10초이고, 0.8초 클립이 배속 없이 들어가는 비율이 **97%**다(2초짜리는 23%). 원본이 긴 공격 모션이면 가장 읽히는 0.8초만 잘라 쓴다.
- **창이 `minFeintWindow`(0.35초)보다 짧으면 아예 안 건다** — 너무 짧은 재생은 동작이 아니라 깜빡임으로 보인다. 배속 클램프는 견제에서 **경고하지 않는다**(정렬이 깨질 것이 없고, 넘친 구간은 성패 확정의 리액션 크로스페이드가 끊는다).
- **클립이 없으면 기본 Idle** — 예약을 걸지 않고 자리만 잡으면 `ApplyLocomotion`이 이동 없는 상태에서 Idle을 유지한다(예전 동작 그대로).
- 저작: `Pattern Studio › 6 채보 배치`이 엔트리마다 **클립 트림 길이와 그 엔트리의 실제 창을 나란히** 보여 주고(길면 경고), `Pattern Studio › 3 동작`의 적 슬롯 선택기에서 `enemyFeint`를 골라 정밀 저작한다.
- 상세: `docs/EnemyFeint/`

### 11-5. 연계 공격 — 한 적에 짧은 패턴 여러 개 (PatternChain)
- **사슬 = `EnemyCue.killOnSuccess = false`의 연속.** 새 데이터 모델이 없다 — 상대가 비는 유일한 경로가 `KillOpponent`라, 안 죽이면 `BindReservation`의 `currentOpponent == null` 분기를 안 타고 **같은 적이 그대로 이어진다**(§11-1). 마무리는 `killOnSuccess`가 켜진 마지막 엔트리다.
- **긴 패턴을 쪼개는 게 아니라 짧은 패턴을 잇는다.** 사슬 전체가 1~2초라, 그 구간은 무대를 가로지르는 대시가 아니라 **근거리 난타**로 읽힌다. ⚠ 사슬 동안 `TakeNearestTarget`를 안 거치므로 **플레이어 이동이 0이다**(같은 적이 이어지므로 다음 상대 후보도 쓰이지 않는다). 길게 저작하면 그대로 정지로 보인다.
- **⚠ 아래 처치 규칙(비율)은 체력으로 대체됐다(§11-12)** — 처치 = 처치 엔트리에서 체력 0. `chainKillRatio`·사슬 카운터는 삭제됐다. 아래는 기록이다.
- **(폐기) 처치 = 마지막 타 성공 && 성공 수 >= `ceil(사슬 길이 × chainKillRatio)`.** 마지막 타 성공이 **필수**인 이유는 빗나간 임팩트에는 절단을 붙일 자리가 없기 때문이다(그 순간 적은 패링·회피 모션 중이다). 비율은 노브 하나로 "마지막 타만 본다"(0에 가까움)와 "전부 성공해야 한다"(1) 사이를 잇고, **비사슬 엔트리는 길이 1이라 어느 값에서도 1타 필요** — 기존 채보에 회귀가 없다.
- **⚠ 카운터는 사슬 경계에서 접힌다 — 상대의 수명이 아니라 저작의 사슬이 단위다.** 사슬은 `killOnSuccess = false`가 이어지다 `true`인 엔트리에서 끝나고, **그 마지막 타를 해결하면 처치하지 못했어도 카운터를 0으로 되돌린다**(`ResolveReservation`). 그래야 위의 "비사슬 엔트리는 어느 값에서도 1타 필요"가 실제로 성립한다 — 예전에는 상대가 살아 있는 동안 계속 누적해서, **실패 한 번이 다음 길이-1 엔트리의 요구치를 2로 올렸다**(`hits=2, succ=1, 필요=ceil(1.2)=2`). 화면에서는 *"성공했는데 안 잘린다"*로 보이고, **실패가 없는 오토플레이에서는 절대 재현되지 않는다**(실측 채보 88엔트리 중 80개가 길이 1이라 흔했다). 사슬 <b>안</b>의 누적은 그대로다 — 중간 타를 놓쳐도 마지막 타까지의 성공 수가 임계를 채우면 죽는다.
- **사슬 중간 타격에는 넉백이 없다**(`ResolveRetreatDistance`가 성공+`Attacker.Player`에 0을 돌려준다). 물러나면 재접근이 `TakeNearestTarget`를 안 거쳐 매 타격 기어가는 구간이 생긴다(`docs/FailConverge/`). `Attacker.Enemy`의 성공도 이제 넉백이 없다(§11-2). ⚠ 굽기 툴의 "사슬 안 역할 혼재" 경고는 그 넉백을 전제로 한 것이라 지금은 실패 시 후퇴에만 해당한다.
- **리액션은 패턴이 소유한다** — `Pattern.EnemyHit`(맞았는데 안 죽음) / `Pattern.EnemyParry`(막아냄). 고정 스테이트 이름이면 가로베기든 내려베기든 같은 모션이 나온다. 비우면 `EnemyView`의 `knockBack`/`parry` 스테이트로 폴백한다.
  - **⚠ `ImpactTime` 폴백 방향이 견제와 반대다.** 리액션은 **맞는 순간이 곧 시작**이라 미지정이면 임팩트에 시작한다(`ReactionLead`가 0). `ClipAlignment`의 기본 폴백(트림 끝 = 임팩트)을 그대로 쓰면 맞기도 전에 다 젖혀져 있다.
  - **재생은 `Attack` 슬롯 + `AttackSpeed`다**(견제와 같은 규율, 새 스테이트 없음). 그 덕에 히트스톱이 `AttackSpeed = 0` 하나로 리액션까지 얼린다.
  - **트림 0.5초 이하 권장** — 임팩트에 시작하므로 길면 다음 패턴의 견제 클립이 끊는다.
- **중간 타격도 히트스톱이 걸린다**(§7-3). `EnemyDirector.ApplyHitStop`이 `pendingKills` 뒤에 `currentOpponent`도 얼린다. 살아 있는 적은 **절단 시각을 밀지 않는다** — 밀 절단이 없다.
- **회피(`Evade`)는 승격하지 않았다** — 클립·후퇴 이동·무대 경계 클램프가 한 덩어리라 `ClipAlignment` 하나로 안 끝난다.
- 저작: `Pattern Studio › 6 채보 배치`의 **`사슬로 굽기`**(마지막 타가 마무리, `i % N == N-1`). ⚠ 옆의 `매 N번째만 처치`는 **위상이 반대다**(`i % N == 0` — 첫 타가 마무리라 사슬을 만들려고 쓰면 첫 타에 죽는다). 엔트리 행에 `사슬 2/3 · 2타 이상 필요` 뱃지와 미마감·역할 혼재 경고가 뜬다. 리액션 클립은 `Pattern Studio › 3 동작`의 **적 보조 슬롯** 선택기(Feint/Hit/Parry)에서 저작한다.
- 상세: `docs/PatternChain/`

### 11-12. 적 체력 — 처치는 체력 0, 남으면 잔여 패턴 (EnemyHealth)
- **⚠ (docs/KeySlashCombat) 체력 단위는 대미지다** — 사슬 HP = 공격 노트 수 × `matchDamage`(2), 정타 −2 · 변칙타 −1(`offKeyDamage`). 끼울 잔여 노트 = `ceil(남은 HP / matchDamage)`. 아래의 "한 타 = 1"은 이 단위로 읽는다. 값은 `EnemyDirector.MatchDamage` 하나에서 읽는다(`ChartPlayer`가 복제하지 않는다).
- **체력 = 사슬의 공격 노트 합**(연타 = 목표 타수, 방어 = 0). `ChartPlayer.BuildCursors`가 사슬 첫머리 엔트리에 찍고(`EnemyCue.chainHealth`, `[NonSerialized]`) `EnemyDirector.BindReservation`이 그 엔트리를 배정할 때 **통째로 잡는다** — 엔트리마다 더하면 바가 사슬 도중에 다시 차오른다. 처치 시점 값은 "처치 엔트리 노트 + 앞선 비처치 공격 엔트리 노트 − 맞힌 수"다.
- **Good/Perfect 한 타마다 1 감소**(`OnNodeJudged` · 연타는 `OnMashHit.Scored`). 지금 판정 대상 예약의 템플릿과 같을 때만, 0에서 멈춘다(초과 타격은 버린다). **Miss는 안 깎는다.**
- **처치 엔트리에서 체력 0이면 처치**다 — ⚠ `AllCorrect`를 안 본다(오답 인덱스를 스쳐도 노트는 다 맞혔을 수 있다). 방어 처치 엔트리는 체력 0 && 성공. **체력을 안 잡은 교전**(튜토리얼 드릴·디버그 — 채보를 안 거침)은 예전 처치식(성공 여부)이다.
- **남으면 잔여 패턴을 끼워 넣는다 — 재시도(되감기)를 대체한다**(§16). `ChartPlayer.InsertResidual`: `ResidualSplit`(잔여 1은 2로 올림, 마지막 조각이 1이 되지 않게) → 그 채보에 쓰인 템플릿 중 공격·비연타·비상호공격·교전 인원 같음에서 무작위 → `chartOffset += 박 격자로 올린 묶음 길이`(뒤따르는 엔트리 간격 보존) → 이미 큐에 오른 다음 엔트리는 다음 `Update`에서 취소돼 뒤로 되돌아간다. 끼운 엔트리는 체력을 새로 잡지 않고(`isResidual`) 채점·실루엣 카운트에서 빠진다. Linear는 끼우지 않고 사슬 끝에서 접는다(`SetCarryResidual`).
  - **⚠ 체력은 완료 이전(노드 판정)에 확정된다** — `ChartPlayer`·`EnemyDirector`·`FinaleSilhouetteDirector`가 같은 완료 이벤트에서 읽어도 구독 순서와 무관하다. 처치 뒤에도 추적 플래그를 안 내리는 이유가 그것이다(0으로 남아 "체력으로 끝났다"를 말한다).
- **체력 바**(`EnemyHealthBarView`, 씬에 하나, 프리팹 `03. Prefabs/UI/EnemyHealthBar`): 적 머리 위 **월드 공간 UI** — 배경 검정 · 받은 피해 빨강 · 남은 체력 초록. 성공한 타의 피해는 **그 박의 동작이 끝날 때** 보인다 — 합 노드는 플레이어 합 클립의 박 길이 뒤(임팩트 상한), 합이 없거나 마지막 노드면 임팩트, 연타는 즉시. 초록은 `healthLerpDuration`(0.2초)로 보간해 줄고 깎인 칸이 빨강으로 드러난다. **⚠ 늦추는 것은 표시뿐이다** — 논리 체력(`owed`)은 판정 순간에 깎인다(처치·잔여·실루엣이 완료 순간에 읽는다). 표시 이벤트는 `EnemyDirector`의 FIFO 큐가 순서를 지킨 채 미룬다(`Set`·`Carry`가 미룬 `Hit`을 앞지르면 죽는 적의 바가 갈라지기 전에 넘어간다, docs/DeferredHealthBar). **0이 되면 빨강을 즉시 빠르게** 걷고, **잔여가 남으면 다음 패턴이 시작하기 전에** 걷는다 — 둘 다 인스펙터의 `drainDuration`(0.15초) 하나다.
  - **⚠ 루트 Canvas에 넣지 않는다**(월드에 산다, §7-5). 채우기는 `anchorMax.x`다 — 스프라이트 없는 `Image`는 Filled가 안 된다. 빌보드는 카메라 회전 **복사**(바라보게 하면 가장자리에서 기운다).
  - **⚠ 처치 확정과 다음 상대의 체력 설정이 같은 프레임이다** — 곧바로 갈아타면 죽는 적의 빨강이 걷히는 모습이 잘리므로 그 적이 갈라질 때(`OnEnemyBurst`)까지 새 상대를 미룬다. 마무리 실루엣 중에는 `CanvasGroup` 알파로 감춘다(끄면 구독이 풀린다).
- 상세: `docs/EnemyHealth/` · 결정 기록: `docs/DuelStandoff/Decisions_DuelStandoff.md`

### 11-3. 적 사망 클립과 절단 시점
- **⚠ (docs/KeySlashCombat · docs/KeySlashTool) 절단은 마지막으로 적중한 키 베기의 면들이 우선이다** — `KeySlashSet.Resolve(key, pressCount).bladePlanes`(여러 장)가 있으면 그것으로, 없으면 아래의 `Pattern.BladePlane`(한 장). 매칭은 `SliceMatch.ScoreSet`(각 면의 최근접 점수 평균 + 장수 차 벌점) 하나이고 한 장끼리는 예전 `Score`와 같은 값이다. 세트 쪽은 `SliceSet.MatchPlanes`(`bakedBladePlanes`, 비면 한 장). 그 키 베기의 처치는 사망 클립도 변주의 적 클립이다. 특별 처치는 결정타(패턴의 평면·`EnemyDeath`) 그대로. **콤보를 전부 정타로 쳤으면 그보다 먼저 `Pattern.ComboAllPlanesFor`(노드 전체 칼질의 면)로 고르고, 고른 세트 점수가 `ComboAllMaxScore`(15)를 넘으면 버리고 내려간다**(docs/ComboAllCuts).
- **⚠ 어느 각도로 갈라지는가는 패턴의 스윙이 정한다.** `EnemyDefinition.deathSliceSets[]`가 각도별 세트를 들고, 패턴은 자기 `playerAttack` 임팩트 프레임에서 유도된 평면(`Pattern.BladePlane`) 하나만 든다 — `ResolveDeathSet`이 `SliceMatch`로 **가장 비슷한 각도로 구워진 세트**를 고른다.
  - **세트를 키가 아니라 기하로 고른다.** 인덱스·enum으로 고르면 패턴마다 키를 정해야 하고 새 각도마다 enum이 늘지만, 평면으로 고르면 **저작 필드가 0개**고 근처 각도가 이미 구워져 있으면 **굽기 0회로 재사용**된다. 굽는 횟수가 패턴 수(계속 증가)가 아니라 **서로 다른 각도 수**(포화)를 따라간다.
  - **⚠ 좌표계가 둘이고 섞으면 안 된다.** `SliceSet.BakedPlanes`는 **메쉬 로컬**(실제로 메쉬를 자르는 값), `Pattern.BladePlane`·`SliceSet.BakedBladePlane`은 **적 루트 로컬**(canonical — 비교 전용). 메쉬 로컬은 리그 구조에 종속이라 적 종류를 넘나들며 비교하면 조용히 헛것을 비교한다. 적 루트는 발바닥이라 휴머노이드끼리 의미가 같다.
  - **⚠ 절단 평면에는 부호가 없다** — `n`과 `−n`은 같은 절단면이다. 유도 법선은 칼의 진행 방향이 정하므로 같은 각도라도 좌우가 반대면 뒤집혀 나온다. `SliceMatch`가 두 부호를 함께 보지 않으면 그 둘이 180° 차이로 읽혀 **재사용이 전부 실패한다**(유닛테스트가 지키는 지점).
  - **⚠ 프리웜은 배열 전체를 돈다.** 하나만 채우면 나머지 각도가 뽑힐 때 곡 도중 `Instantiate`가 나고 그 히치가 그대로 판정 손실이다(§5).
  - **패턴은 여전히 `SliceSet`을 참조하지 않는다** — 시체 프리팹에 그 적의 스켈레톤 사본이 들어 있어 세트는 적 모델을 넘나들 수 없다. 패턴이 세트를 들면 "세트는 패턴이 고르고 죽는 적은 링에서 고른다"가 되어 **엉뚱한 몸이 갈라지는 상태가 표현 가능**해진다. 소유자는 `EnemyDefinition` 그대로고 **개수만 늘었다**.
  - 패턴에 평면이 없거나 후보가 없으면 **기존 단일 필드(`deathSliceSet`) 그대로** — 어느 한쪽만 이관해도 안전하다.
  - 저작: `Pattern Studio › 메시 절단`의 **`패턴 감사` 탭** — `스캔` 한 번이 전 패턴의 평면을 유도·기입하고 기존 세트와 매칭해 `재사용 / 굽기 필요`를 판정한다. 굽기가 필요한 것만 체크해 일괄 굽기.
- **`Pattern.EnemyDeath`는 런타임에 재생된다.** 임팩트 프레임이 플레이어 공격과 **같은 절대 시각**(`Deadline + ImpactOffset`)에 오도록 배속을 역산한다(§6의 두 배우 규칙).
- **절단(시체 교체·폭발)은 임팩트 프레임**이다 — 칼이 지나가는 그 순간 갈라진다. 사망 클립 유무와 무관하게 `burstTime = impactTime`이며(`EnemyView.AssignDeath`), 사망 클립은 처치 확정~임팩트 구간에만 보인다. (예전엔 트림 끝이라 쓰러지는 걸 다 본 뒤 갈라졌다.)
- **재생은 처치 확정 즉시 시작한다.** 그보다 이른 시각은 알 수 없다(성패가 마지막 노드에서 정해진다). 그래서 임팩트까지 남는 실시간은 `goodWindow`(0.1초) + `impactOffset`뿐이고, **사망 클립의 `ImpactTime`은 트림 시작 근처에 찍어야 한다.** 죽는 모션은 원래 '맞는 순간'이 시작점이라 자연스럽게 맞는다. 뒤에 찍으면 정렬이 깨지기 전에 **쓰러지는 속도부터 빨라진다**(§6의 배속 경고).
- **슬롯은 `Attack`과 나눈다**(`Death` 스테이트 + `DeathSlot_Placeholder` + `DeathSpeed`). 적이 공격 도중 죽을 때 같은 슬롯을 덮으면 진행 중인 클립이 튄다.
- **죽는 적은 결투 위치를 비켜 준다**(`deathClearOffset` 0.6m). 승격은 확정 즉시 일어나 다음 상대가 같은 자리로 들어오기 때문 — 예전엔 임팩트에 사라져 문제가 없었다. 루트 모션이 있는 사망 클립이면 0으로 끈다.
- **이벤트가 둘로 갈린다.** `OnEnemyKilled`는 **확정**(승격·링 보충과 같은 시점, 화면에는 아직 아무 일도 없다), `OnEnemyBurst`는 **절단 = 임팩트**(화면에서 사건이 일어나는 순간). **카메라 쉐이크는 `OnEnemyBurst`를 듣는다** — 확정에 걸면 칼이 닿기도 전에 화면이 흔들린다.
- **굽기 포즈는 사망 클립의 임팩트 프레임**이다(`MeshSliceBakerWindow.BakePoseTime`). 터지는 순간의 포즈로 구울수록 관절 뒤틀림이 준다 — 절단 시각이 트림 끝 → 임팩트로 옮겨졌으므로 굽기 포즈도 같이 옮겨야 한다.
  - **⚠ 평면을 유도하는 포즈와 메쉬를 자르는 포즈가 같아야 한다.** `TryDerivePlanes`는 적을 굽기와 **같은 포즈로 샘플링한 뒤** 좌표를 옮긴다 — 포즈를 안 잡으면 FBX 바인드 포즈(서 있지도 않다, 몸통 중심 y ≈ −0.09)를 기준으로 평면이 만들어져 **몸을 통째로 빗나간다**.
  - **⚠ 빗나간 평면은 굽기를 실패시키지 않는다** — `MeshSliceBaker`가 '원래 떨어져 있던 메쉬 섬들'을 그대로 돌려주므로 조각 수가 0이 아니고, 툴은 성공으로 끝나며 런타임은 멀쩡한 시체를 세운다(**몸통이 안 갈라진다**). 그래서 `TryDerivePlanes`가 유도 직후 **평면이 포즈 메쉬를 실제로 가르는지** 검사하고 아니면 그 행을 실패로 찍는다.
- **절단면에서 피가 계속 난다** — `CorpseView.Bleed`가 흩어진 조각마다 루프 파티클(`VFX_CorpseBleed`)을 **자식으로** 붙인다. 부모가 조각이라 조각이 구르면 피도 같이 돈다(추종 코드 0줄).
  - **발생원은 점이 아니라 절단면 자체다** — 캡(잘린 면)은 굽기가 **마지막 서브메쉬 하나**로 병합해 두므로(머티리얼 슬롯 M+1 규칙), 파티클 shape을 `MeshRenderer` + `useMeshMaterialIndex = subMeshCount − 1`로 주면 **면 전체에서 고르게 솟는다**. 방향은 캡의 면 법선이 그대로 준다 — **절단 평면도, 좌표계 변환도, 저작값도 필요 없다**(`BakedBladePlane`을 안 본다). 서브메쉬가 하나뿐인 조각은 **잘린 면이 없다**는 뜻이라 그냥 건너뛴다.
  - **⚠ 이펙트의 로컬 포즈는 항등이어야 한다.** `MeshRenderer` shape은 **그 렌더러의 트랜스폼으로** 메쉬를 샘플링하므로, 이펙트를 따로 옮기면 발생면과 그림이 어긋난다.
  - **⚠ 임팩트의 `VFX_BloodSplash`와 다른 물건이다.** 저쪽은 패턴의 이펙트 큐(§7-4)라 임팩트에 **고정 좌표에서 한 번** 터지고 아무것도 안 따라간다 — 큐를 손봐도 "절단면에서 계속"은 안 된다. 큐가 붙을 앵커(산 적)는 절단 순간 풀로 반납되고 화면에 남는 것은 **다른 오브젝트**(`CorpseView`)이기 때문.
  - **⚠ 소멸이 피를 삼키면 안 된다** — `Dissolve`의 렌더러 수집에서 `ParticleSystemRenderer`를 뺀다(안 빼면 머티리얼이 갈려 피가 통째로 사라진다). 대신 **방출만 멈추고**(`StopEmitting`) 떠 있는 입자는 제 수명대로 사라진다 — 즉시 파기하면 "탄다"가 아니라 "끊겼다"로 읽힌다.
  - **⚠ 풀 반납은 조각을 되돌리기 전이다**(`ResetState` 맨 앞). 안 떼면 이펙트가 시체와 함께 반납돼 **다음 대여가 피를 흘리며 나온다**(§11-8 아웃라인과 같은 함정). 프리팹 참조는 `EnemyDirector`가 필드 하나로 들고 프리웜에 얹는다 — 시체 프리팹 16개에 손으로 꽂으면 재굽기가 날린다.
- 상세: `docs/EnemyDeathClip/` · 각도 매칭: `docs/PatternSliceAngle/`


---

### 12. 점수 · 콤보 (ScoreCombo)
- **⚠ (docs/KeySlashCombat) `ScoreDirector`는 `OnNodeJudged`(키 일치 여부) + `OnMashHit`(Scored) + `OnKeySlash`(헛손질)를 듣는다** — `OnJudged`는 더 안 듣는다. 변칙타는 `offKeyWeight`(0.4)배이고 **콤보는 정타만 잇는다**(변칙타·헛손질·놓친 노트가 끊는다, 헛손질은 판정 대상이 있을 때만). SSS에 `offKey == 0`이 붙었다. 아래의 "오답 인덱스는 이벤트를 안 낸다"는 이제 "창 밖 입력"으로 읽는다.
- **`ScoreDirector`**: 채점의 유일 관리 지점. `PatternHandler`·`ChartPlayer`의 기존 이벤트만 구독하는 순수 소비자 — **`PatternHandler`는 채점을 위해 한 줄도 고치지 않는다**(§7의 관심사 분리와 같은 규율). 순수 계산은 `Score/Core/ScoreMath`(asmdef·테스트됨)에 있고, `JudgementResult`를 **모른다**(그 타입은 Assembly-CSharp라 asmdef가 참조할 수 없고, 들어오는 것은 이미 세어진 개수뿐이다).
- **⚠ 놓친 노트는 이벤트로 오지 않는다.** `OnJudged`는 **친 노트**에서만 나고 — 오답 인덱스는 발행조차 안 하며(`AddPattern`의 조기 return) 무입력은 아예 판정되지 않는다. 그래서 셈법은 **패턴이 끝날 때의 뺄셈** 하나다: `Template.AllData.Count − 그 패턴에서 난 OnJudged 수`(`ScoreMath.MissedNotes`).
- **⚠ `OnFocusRingMissedArrival`을 채점에 쓰면 안 된다.** 이름은 "놓쳤다"지만 아니다 — 링의 수축 완료는 **`ExpectedTime` 정각**에 발행되는데 판정 창은 거기서 `goodWindow`만큼 더 열려 있다. **늦은 쪽 Perfect/Good이 전부 이 이벤트를 먼저 발행**하므로, 이걸로 콤보를 끊으면 정확히 친 노트의 절반이 콤보를 끊는다.
- **⚠ 오답 인덱스 자체는 콤보를 안 끊는다.** 끊는 것은 그 결과로 놓치게 된 노트다. 즉시 끊으려면 `OnJudgeTargetFirstMiss`가 이미 있지만 안 쓴다 — 쓰면 패턴이 정체하는 동안 콤보가 두 번 끊긴 것으로 읽힌다.
- **점수는 정규화형이다** — 만점을 세 풀(노트 70% · 패턴 20% · 콤보 10%)로 나눈다. **⚠ 콤보를 노트 점수에 곱하지 않는다**: 곱하면 같은 Perfect라도 곡 후반이 몇 배 비싸져 초반 실수가 싸게 먹히고 "끝에서만 집중"이 유리해진다. 콤보 풀의 분모가 `N(N+1)/2`(= 풀콤보일 때의 값)라 **튜닝 테이블 없이 만점이 정확히 풀콤보에서 나온다.**
- **⚠ 달성도는 비중 합으로 나눈다.** `0.7f + 0.2f + 0.1f`는 부동소수점에서 `0.99999994f`다 — 그대로 쓰면 **퍼펙트인데 만점이 1점 모자라고 최고 등급이 영영 안 나온다.** 분자·분모가 같은 식이라 셋이 전부 1일 때 결과가 정확히 `1f`가 된다(덤으로 비중을 상대값으로 써도 된다).
- **만점은 곡이 소유한다**(`SongChart.maxScore`, 0 이하면 디렉터 기본값). 만점이 "이 곡을 완주하면 몇 점인가"라 채보의 성질이기 때문(`patternPool`과 같은 근거, §5).
- **⚠ 그래서 등급은 절대 점수가 아니라 달성 비율로 가른다** — `D/C/B/A/S/SS/SSS`, 문턱 `0.60/0.77/0.85/0.90/0.95`(이상). 점수로 가르면 만점 2M 곡의 60만 점과 500k 곡의 60만 점이 같은 등급을 받는다. **만점 값을 바꿔도 등급은 안 바뀐다** — 곡별 만점은 화면에 뜨는 숫자만 정한다.
- **⚠ `SSS`는 비율이 아니라 '사실'이다.** `ratio >= 1`로 판정하면 반올림 오차 하나로 영영 안 나올 수 있어, **정수 비교 셋의 논리곱**으로 정한다(Miss 0 · Good 0 · 실패 패턴 0 · 최대콤보 == 총 노트). 최고 등급의 유일성이 구조적으로 보장된다.
- **콤보 단계는 3단계**(문턱 10/30/60)이고 **점수와 무관하다** — 점수는 연속 함수, 단계는 순수 연출이라 섞으면 문턱 근처에서 점수가 계단식으로 튄다. **문턱 배열 길이가 곧 단계 수**라 코드는 3을 모른다. `OnComboTierChanged`는 **단계가 바뀔 때만** 발행한다.
- **화면 연출은 URP Volume 하나다**(`ComboPostFxView`) — 씬의 `ComboPostFxVolume`(priority 10 > `Global Volume` 0)에 붉은 `Vignette` + 약한 `ChromaticAberration`을 얹고 **`weight`만 민다**. **연출 추가 = 프로파일에 오버라이드 한 줄**(카탈로그 규율과 같은 결)이라 클래스 이름이 `ComboVignette`가 아니다.
  - **⚠ 프로파일을 코드가 수정하지 않는다.** `sharedProfile`을 건드리면 에디터에서 에셋에 그대로 저장된다. `weight`만 밀면 그 부류가 원천 소멸한다.
  - **⚠ 기존 `Global Volume`을 안 건드린다.** `weight = 0`이면 평소 화면이 1픽셀도 안 바뀌므로 콤보 시스템을 꺼도 원래 룩이 그대로 돌아온다. `OnDisable`에서 반드시 0으로 되돌린다(안 그러면 화면이 붉게 굳는다).
  - **⚠ 올라갈 때는 감쇠, 끊길 때는 즉시 0.** 감쇠로 사라지면 "서서히 식는다"로 읽혀 **끊겼다는 사실 자체가 안 보인다.**
  - **⚠ 색수차는 약해야 한다.** 타이밍 단서가 포커스 링의 **크기**(§4)인데 색수차는 화면 가장자리일수록 강하게 갈라진다 — 세게 걸면 링 가장자리가 번져 "딱 맞았다"가 흐려진다. **판정을 방해하는 순간 연출이 아니라 손해다.**
- **콤보가 앰비언트 강도를 민다**(`EffectManager.SetIntensity`) — 오래 비어 있던 그 호출자가 여기다.
- **⚠ 재시도본·잔여 삽입본은 채점되지 않는다**(§16·§11-12 — 둘 다 `IsRetry`로 들어온다). 그 엔트리의 성적은 **첫 시도로 확정된다** — 재시도는 진행을 위한 것이지 만회 수단이 아니라, **공격 패턴을 실패하면 그 엔트리의 노트는 전부 Miss로 확정된다**(연타의 "초과 타격은 애니메이션만 나오고 점수는 안 오른다"와 같은 관용구).
  - **⚠ 콤보는 갈라진다 — 표시는 다시 쌓이고 점수는 안 쌓인다.** 재시도 구간 내내 화면 콤보가 0에 박혀 있으면 안 되지만, 콤보 풀의 분모는 `N(N+1)/2`로 고정이라 재시도분을 더하면 달성도가 1을 넘는다. §12가 이미 둘을 갈라 놓아서 **구조 변경이 0이다** — `Combo`/`OnComboChanged`(HUD·포스트FX가 보는 표시값)는 오르고 `comboSum`·판정 개수·`successPatterns`는 안 오른다.
  - **⚠ `MaxCombo`도 안 올린다.** 그것은 점수가 아니라 `IsPerfect()`의 `MaxCombo == totalNotes`가 쓰는 값이라 **부풀면 SSS가 영영 안 나온다.**
  - **⚠ 취소된 패턴(§16)은 놓친 노트로 세지 않는다** — 입력 기회가 없었으므로, 세면 재시도마다 벌점이 쌓인다.
  - **⚠ 최종 확정은 한 번뿐이다**(`finalized`) — 완곡 신호가 곡 종료와 마무리 실루엣 종료 두 곳에서 올 수 있다(`BattleSceneBootstrap.resolved`와 같은 성격).
- **⚠ `GameSession.LastResult`는 아직 읽는 쪽이 없다** — 결과 화면이 미구현이며 그 화면이 붙을 진입점이다(`PlayerHealth.OnDepleted`와 같은 상태, §7-6). 오토플레이(§8)가 같은 파이프라인을 타므로 **디버그로 만점이 나온다** — 기록 저장이 붙을 때 막아야 한다.
- 상세: `docs/ScoreCombo/`

### 12-1. 필름 룩 — 채도 저하 + 외곽 세로선 (AnimeFilmLook)
- **1960~70년대 일본 애니메이션 필름의 느낌 둘이고, 계층이 완전히 다르다.** 채도는 URP가 이미 가진 기능이고 세로선만 수단이 없다 — 한 셰이더에 묶으면 **이미 있는 색 보정을 다시 구현**하게 되고 화면 복사 패스(`fetchColorBuffer`)를 켜야 한다.
- **채도는 전용 `FilmLookVolume`**(씬, priority 5)의 `Assets/Settings/FilmLookProfile.asset` → `ColorAdjustments`가 소유한다(Saturation −25 · Contrast +5 · Post Exposure −0.05). **코드가 0줄이다.**
  - **⚠ `Global Volume`(=`SampleSceneProfile`)에 넣으면 안 된다** — 거기엔 `Bloom`·`Tonemapping`·`MotionBlur`가 같이 살아서 §14가 weight로 끄는 순간 그것들까지 꺼진다. `ComboPostFxVolume`이 `Global Volume`을 안 건드리는 것과 같은 근거(§12).
  - **⚠ `DefaultVolumeProfile`에도 넣지 않는다** — 그쪽은 파이프라인 전역이라 곡 선택 씬·탐색 씬(§9)까지 따라온다.
- **세로선은 `Hidden/AnimeFilmScratch` 셰이더 + URP 내장 `FullScreenPassRendererFeature`(이름 `FilmScratch`)가 전부다. C#이 0줄이다** — "가끔씩"은 시간의 함수이고 셰이더가 `_Time.y`를 이미 안다(슬롯 × 열 해시). 매 프레임 값을 밀어 줄 MonoBehaviour가 필요한 것은 **게임 상태에 반응할 때**뿐이다.
  - **⚠ 화면을 읽지 않는다** — 선만 그려 하드웨어 블렌드로 얹으므로 `Fetch Color Buffer`를 끌 수 있고 **전체 화면 복사 패스가 통째로 사라진다**. 주입 시점은 `AfterRenderingPostProcessing`(필름은 색이 정해진 뒤에 긁힌다).
  - **⚠ 피처 이름이 두 렌더러에서 같아야 한다**(`PC_Renderer`·`Mobile_Renderer`) — §14가 **이름으로** 찾아 끈다.
  - 튜닝은 머티리얼 한 곳(`AnimeFilmScratchMaterial`)에 모인다(`_Columns`·**`_ScratchesPerSecond`**·`_FlickerRate`·`_EdgeStart`·`_Intensity`). **⚠ 빈도 노브는 확률이 아니라 초당 줄 수다**(기본 0.6 = 평균 1.7초에 한 줄) — 확률로 두면 쓸 만한 값이 열 수와 슬롯 수에 묻혀 0.0002대가 되어 슬라이더로 손댈 수가 없다. **⚠ 해시의 마지막 연산이 곱이면 안 된다**: 균일한 두 값의 곱은 0 근처에 몰려(`P(xy < t) = t(1 - ln t)`) 작은 문턱에서 **7배쯤 자주 걸린다** — 노브가 말하는 값과 실제 빈도가 어긋난다(실측으로 잡은 지점이다). 외곽 마스크가 화면 중앙을 0으로 두므로 **패턴인풋 주변에는 구조적으로 안 뜬다**.
- **⚠ 판정 단서는 원래 안전하다** — 루트 Canvas가 `ScreenSpaceOverlay`(§7-5)라 포커스 링·HUD는 포스트 프로세싱과 풀스크린 패스보다 뒤에 그려진다. §12의 색수차 규율("판정을 방해하는 순간 연출이 아니라 손해다")이 여기서는 구조적으로 자동 충족된다.
- **⚠ 히트스톱(§7-3)에 세로선이 안 언다** — `_Time`은 `timeScale` 밖이고, 필름 긁힘은 **화면(영사기)의 사건이지 게임 세계의 사건이 아니라** 안 어는 것이 맞다.
- **⚠ 마무리 실루엣(§14) 동안 둘 다 꺼진다.** 안 끄면 채도 저하가 실루엣의 빨강까지 바래게 하고, 그러면 **채도 값과 실루엣 머티리얼 색이 짝이 되어** 한쪽을 손볼 때마다 다른 쪽을 다시 맞춰야 한다.
- **툰 단색화는 셋째 층이다** — `Hidden/AnimeToonPosterize` + `FullScreenPassRendererFeature`(이름 `ToonPosterize`). **조명을 다시 계산하지 않고 이미 계산된 화면의 밝기를 N단계로 자른다**(기본 8). 그래서 **머티리얼을 한 개도 안 고치고** 포인트 라이트 12개·베이크 GI·에셋팩 셰이더가 전부 그대로 살아 있다.
  - **⚠ 피처 리스트 순서가 곧 설계다**: `ToonPosterize` → `FilmScratch`. 둘 다 `AfterRenderingPostProcessing`이라 **순서를 정하는 것이 리스트뿐**이고, 뒤집히면 **필름 긁힘까지 계단화돼** 선이 밴드에 먹힌다.
  - **⚠ `Fetch Color Buffer`가 세로선과 반대로 켜져 있다** — 이 패스는 화면을 **읽어서 고쳐 쓴다**. 전체 화면 복사 1회가 이 기능의 유일한 실질 비용이다.
  - **⚠ 자르기 전에 지각 공간으로 옮긴다**(`LinearToSRGB` → 양자화 → `SRGBToLinear`). 이 시점의 화면 값은 **선형**이라(sRGB 변환은 마지막 블릿이 한다) 균등 간격으로 그냥 자르면 눈에 보이는 중간 밝기가 실제로는 0.01~0.05여서 **화면이 통째로 검어진다**. 실측으로 확인했다.
  - `_PosterizeRGB`(채널별 자르기)는 기능만 남기고 **꺼 둔다** — 어두운 구간에서 색조가 무너진다(바닥이 빨강·노랑으로 튄다).
  - **⚠ §14는 이 층을 안 끈다** — 실루엣 구간 화면은 이미 빨강·검정 단색이라 계단화가 아무 일도 하지 않는다. 끄면 오히려 그 경계에서 룩이 튄다.
- **⚠ 머티리얼마다 툰 셰이더를 다는 길은 비싸다** — 이관 대상이 ~140개(URP/Lit 81 · `HS_Blend_CG` 41 · `HS_Blend_TwoSides` 21)이고, 이미 있는 `Custom/CelShader`는 **쓰는 머티리얼이 0개**인 데다 `GetMainLight()` 하나만 봐서(추가 라이트·라이트맵·앰비언트를 안 읽는다) 드롭인이 아니다. 물체마다 다른 음영 단계가 필요해지는 순간에만 여는 문이고, 두 층은 겹쳐도 충돌하지 않는다.
- 상세: `docs/AnimeFilmLook/`

---

## 이벤트 확장 포인트 (`PatternHandler`)
새 연출/시스템은 아래 이벤트만 구독해 붙인다(PatternHandler 본체 수정 없이 확장).
- `OnJudged(JudgementResult, int index)` — 판정 발생.
- `OnPatternComplete(PatternCompletionInfo)` — 패턴 완료(완주/만료). 성공/실패·타이밍·다음 패턴 정보 포함. (EffectManager, CameraDirector가 구독) **`Deadline`을 페이로드가 직접 든다**. 임팩트 시각은 세 페이로드 공통 확장 메서드 `info.ImpactTime()`(= `Deadline + Pattern.ImpactOffset`)으로 얻는다 — 식을 손으로 다시 조립하지 않는다.
- `OnPatternQueued(PatternQueuedInfo)` — 패턴이 **큐에 투입되는 순간**(판정 대상이 되기 훨씬 전). 등장에 시간이 걸리는 연출이 구독한다. `StartTime`(첫 노드 낙하 시작)과 `Deadline`(판정 종료)을 함께 준다. (SliceTargetDirector가 구독) ⚠ **이 시점에 "이 패턴의 적"을 정하면 안 된다** — §11-1 참조.
- `OnAllPatternsCleared` — `ClearAllPatterns()`로 전부 정리된 순간(곡 중단 등). 외부 연출의 잔존물 회수용.
- `OnNodeConnected(int index, Vector3 world)` — 노드가 라인에 연결.
- `OnNodeJudged(NodeJudgedInfo)` — 노드 판정 + **어느 패턴의 몇 번째 노드**(체력이 구독). 오답 인덱스·연타는 안 낸다.
- `OnExchangeCue(ExchangeCueInfo)` — 합 시작 신호(입력 또는 대체 재생, 노드 0 … n−2마다 한 번). 플레이어·적 합 클립과 `NodeHit` 이펙트가 구독한다(§6-1).
- `OnFocusRingSpawned / OnFocusRingResolved / OnFocusRingMissedArrival` — 포커스 링의 스폰/판정/미입력 수축완료.

## 네임스페이스
- `PatternSpace`: `Pattern`, `PatternData`, `NodeType`, `Point`, `ActivePattern`, `JudgementResult`, `PatternCompletionInfo`, `PatternQueuedInfo`, `ClipAlignment`
- `EnemySpace`: `Attacker`, `EnemyCue`, `EnemyDefinition`, `EnemyDirector`, `EnemyView`
- `SliceSpace`: `SliceSet`, `SlicePlane`, `SliceShape`, `MeshSliceBaker`, `SliceTargetDirector`, `SliceTargetView`, `SlicePiece`
- `ChartGen`: `SongChart`, `SongChartEntry`, `ChartPlayer`, 분석 코어/에디터
- 그 외(`PatternHandler`, `EffectManager`, `CharacterActionPlayer`, `GameSession`, `Singleton`, `Pool` 등)는 전역 네임스페이스

---

## Unity 에디터 조작 — Unity CLI가 먼저다

- **에디터를 조작할 때는 Unity CLI(`unity` 명령)를 먼저 쓴다.** 씬·게임오브젝트·에셋 편집, C# 실행(`unity command script eval`), 컴파일 확인(`unity recompile`), 테스트(`unity test`), 플레이 모드 등 대부분의 기능이 CLI로 된다. 시작 전에 `unity status`로 연결된 에디터를 확인한다.
- **UnityMCP(`mcp__UnityMCP__*`)는 CLI로 안 되는 것만 쓴다** — MCP 서버는 연결돼 있지만 기능이 CLI보다 좁다.
- 에디터가 연결돼 있으면 `.unity` · `.prefab` · `.asset` YAML을 손으로 고치지 않는다(에디터가 모르는 변경이 된다).
- 명령을 찾을 때는 `unity command --query <단어>`로 검색한다(`--help`를 grep하지 않는다).

## ⚠️ 개발 파이프라인 (가장 중요 — 반드시 준수)

새로운 기능/설계 작업을 시작할 때는 아래 절차를 예외 없이 따른다. 사용자가 명시적으로 절차를 생략하라고 요청하지 않는 한 절대 건너뛰지 않는다.

### 0단계 — 문서 위치 및 네이밍 규칙
- 모든 Research/Plan 문서는 **`docs/{주제폴더}/`** 하위에 작성한다. 주제폴더명은 작업 주제를 파스칼 케이스로 축약한다 (예: `PatternLine`, `ChartGen`).
- 파일명 규칙: `docs/{주제폴더}/Research_{주제}.md`, `docs/{주제폴더}/Plan_{주제}.md` (예: `docs/PatternLine/Plan_PatternLine.md`)
- Research와 Plan은 동일한 `{주제}` 이름과 동일한 폴더를 공유하여 한 쌍임을 알아볼 수 있도록 한다.
- 사용 방법/가이드 문서는 **`docs/!Guides/`** 하위에 작성한다. 파일명: `Guide_{주제}.md`
- **⚠ 새 용어를 함부로 만들지 않는다.** `CLAUDE.md`와 설계 문서는 코드베이스·엔진·이 문서에 **이미 있는 말**로 쓴다. 코드에 없는 비유(예: "리그", "티켓")를 새로 지으면 그 말을 아는 사람이 지은 사람 하나뿐이라, 읽는 쪽이 무엇을 가리키는지 코드에서 되짚을 수 없다.
- 그래도 새 용어가 꼭 필요하면 **첫 등장 자리 바로 아래에 한 줄 주석으로 정의한다** — 무엇을 가리키는지와 대응하는 실제 코드·에셋이 무엇인지. 정의 없이 두 번째 등장부터 쓰지 않는다.

### 1단계 — Research 문서 작성
- 설계를 시작하기 전, 해당 설계와 관련 있는 기존 파일들(스크립트, 씬, 에셋 등)을 분석한다.
- 분석 결과를 `docs/{주제폴더}/Research_{주제}.md` 파일로 정리한다.
- 관련 클래스/메서드/데이터 흐름, 현재 구현 상태, 제약사항 등을 포함한다.

### 2단계 — Plan 문서 작성
- Research 문서를 근거로 `docs/{주제폴더}/Plan_{주제}.md` 파일을 작성한다.
- Plan은 구현을 여러 **단계(Step)**로 나누어 문서화한다. 각 단계는 이후 구현 완료 여부를 표시할 수 있는 형태로 작성한다 (예: `- [ ] Step 1: ...`).

### 3단계 — 피드백 루프
- 사용자가 Plan 문서 내에 `>>>` (꺽쇠 괄호 3개)로 주석을 남겨 피드백한다.
- 해당 피드백을 반영하여 Plan 문서를 다시 작성하고, 다시 검토받는다.
- 사용자가 만족할 때까지 이 피드백 루프를 반복한다. **Plan이 확정되기 전까지는 절대 코드를 구현하지 않는다.**

### 4단계 — 구현
- 사용자가 "Plan대로 구현해줘"라고 요청하면, 확정된 Plan 문서를 기준으로 전체 구현을 진행한다.
- 구현 진행 시 Plan 문서의 각 단계 항목에 완료 표시(`- [x]`)를 반드시 갱신하여, 어떤 단계가 구현되었고 어떤 단계가 아직 구현되지 않았는지 항상 명확히 알 수 있도록 한다.
- **모든 단계가 완료될 때까지 중간에 멈추지 않고 끝까지 구현을 진행한다.** 확인을 위해 임의로 작업을 중단하지 않는다.
- 구현 도중 새로운 문제(버그, 사이드이펙트, 불필요한 리팩토링 등)를 만들지 않도록 주의하며, Plan에 명시된 범위를 벗어나는 변경을 하지 않는다.

### 5단계 — QA 검증
- 구현이 끝나면 **`game-qa-tester` 서브에이전트에 Plan 문서 경로를 넘겨 검증을 맡긴다**(사용자가 생략하라고 하지 않는 한 기본이다). Plan 대조 · 테스트 케이스 · 실제 플레이 결과가 `docs/{주제폴더}/QA_{주제}.md`에 남는다.
- QA는 코드를 고치지 않는다. 리포트된 버그는 메인이 수정하고, 수정 뒤 해당 케이스만 다시 검증을 맡긴다.
- 구현과 무관하게 특정 기능 검증·회귀 확인·버그 재현이 필요할 때도 같은 에이전트를 쓴다.

### 요약 규칙
1. 설계 요청 → `docs/{주제폴더}/Research_{주제}.md` 생성
2. Research 기반 → `docs/{주제폴더}/Plan_{주제}.md` 생성 (단계별로 분리)
3. 사용자가 Plan에 `>>>` 피드백 남김 → Plan 재작성 → 반복
4. "구현해줘" 요청 → 확정된 Plan 기준으로 전 단계 끝까지 구현, 각 단계 완료 여부(`[x]`/`[ ]`)를 Plan 문서에 계속 갱신, 새로운 문제 유발 금지
5. 구현 완료 → `game-qa-tester`로 검증 → `docs/{주제폴더}/QA_{주제}.md` → 버그 수정 → 재검증

### 16. 진행과 재시도 — 스테이지는 곡 길이가 아니라 패턴으로 끝난다 (StageClearCondition)
- **`StageMode`가 셋을 같이 정한다** — 종료 조건 · 재시도 활성 · **`audioSource.loop`**. **⚠ 따로 두면 "`Linear`인데 곡이 루프해서 영영 안 끝나는" 조합이 표현 가능해진다.** 이름이 *곡의 구조*를 가리키고 나머지가 거기서 따라온다.
  - **`Loop`**(기본): 곡이 무한 루프하고, 공격 실패는 재시도하며, **모든 엔트리가 소비되면** 끝난다.
  - **`Linear`**: 곡이 1회 재생되고 재시도가 없으며 **곡이 끝나면** 끝난다 — 예전 동작 그대로다(커스텀 모드용).
  - 진실의 원천은 씬의 `ChartPlayer`이고 `GameSession.StageModeOverride`가 덮는다(`SelectedChart ?? debugChart`와 같은 관용구). **⚠ `SongChart`에 두지 않는다**(같은 곡을 두 모드로 플레이하는 것이 요구다). **⚠ §9의 `GameMode`와 합치지 않는다** — 합치면 "자유 연주는 반드시 `Linear`"가 코드에 박혀 못 뗀다.
- **⚠ 재시도(사슬 되감기)는 체력의 잔여 삽입으로 대체됐다(§11-12)** — 모든 엔트리는 한 번 나오면 소비되고, 처치 엔트리에서 체력이 남으면 그만큼의 노트를 가진 패턴이 끼어든다. `RequestRetry`·`chainAttempts`·`OnPatternRetried`·`EntryCursor.chainHead`는 삭제됐다. 시계 밀기·격자 올림·큐 회수(취소)·`IsRetry` 표식은 **같은 배관을 그대로 쓴다**. `pending`의 정렬 키는 (스폰 시각, 인덱스)다(끼운 엔트리는 의미 있는 인덱스가 없다). 아래 재시도 항목은 기록이다.
- **(폐기) 소비의 기준은 역할이 아니라 "대가를 치렀는가"다.** `소비 = 성공 || Pattern.HitsOnFail`, 그 외는 재시도다.
  - **⚠ `HitsOnFail`은 게터 하나다**(`attacker == Enemy || CountersOnFail`). §6이 *"맞는 경우는 둘뿐"*을 이미 못박아 뒀으므로 **새 구독이 0개**다.
  - **⚠ `CharacterActionPlayer.OnPlayerHit`을 구독해 판단할 수 없다.** 그 이벤트는 `impactTime`에 예약돼 나므로 **`OnPatternComplete`(= `Deadline`)보다 늦다** — 완료 시점엔 아직 대미지가 안 들어와 있어서 *"맞을 예정인데 아직 안 맞았다"*를 재시도로 오판한다.
  - **⚠ 기습 회피(§11-8) 실패로 맞은 것은 여기 안 들어간다** — 패턴 밖의 사건이고 그 패턴의 대가가 아니다. 게터가 `Pattern`만 보므로 그 구분이 **공짜로 성립한다**.
- **재시도 단위는 엔트리가 아니라 사슬이다**(§11-5). 사슬 안에서 하나라도 재시도 사유가 나오면 **머리부터** 되돌린다 — 사슬 중간을 실패하면 그 뒤 타는 취소됐거나 투입도 안 됐고, 적은 안 죽은 채 리액션만 반복한다. 경계는 `killOnSuccess`가 이미 표현하고 있어 **새 저작 데이터가 0개**다(비사슬은 길이 1인 사슬이라 분기가 안 는다).
  - (폐기) `chainKillRatio`는 체력 도입과 함께 삭제됐다(§11-12).
- **⚠ 되감는 것은 채보 시계뿐이고 오디오는 손대지 않는다.** `ChartPlayer.chartOffset`을 밀어 `ChartTime`을 그 사슬의 스폰 시각으로 되돌린다 — **뒤따르는 엔트리의 간격이 보존**되어 "재시도 뒤에 전부 쏟아지는" 부류가 원천 소멸한다.
- **⚠ `audioSource.time`은 채보 시계로 못 쓴다** — 그것은 클립 **안의** 위치라 루프마다 0으로 되감기고, 그러면 채보가 곡 2회차에서 처음으로 돌아간다. `ChartPlayer`가 되감김을 세어(`time < prevTime`) `songTime = loops × clipLength + time`으로 **단조 증가**시키고, `ChartTime = songTime − chartOffset`이 투입 판단의 유일한 기준이다. 도입부가 있으면(§5) 반복부 시작 전까지는 도입부 재생 위치가 시계이고 이후는 `도입부 길이 + loops × 반복부 길이 + time`이다 — ⚠ 되감김 감지는 반복부에만 건다(도입부 → 반복부 전환을 루프로 세면 한 바퀴가 더해진다).
  - 오디오가 멈추면 `Time.deltaTime`으로 이어 간다. **⚠ `unscaledDeltaTime`이 아니다** — 스폰은 판정(`Time.time`)과 짝이 맞아야 하고, 그 덕에 일시정지에서 채보 시계도 **같이 언다**.
- **⚠ 드리프트는 박의 정수배로만 쌓인다.** 대기를 초가 아니라 **박 수**(`retryGapBeats`, 기본 4박 = 1마디)로 저작하고 되감기 양을 박(또는 마디, `rewindToBar`) 간격으로 **올림**한다 — 그래야 되감긴 온셋이 `BeatGrid` 위에 그대로 앉는다. **곡이 루프라 끝나지 않는 것과 이 둘이 같이 참일 때만 동기화가 유지된다.**
  - **⚠ `bpm <= 0`이면 격자 보존을 포기하고 박 수를 초로 읽는다**(경고 1회). 잠기는 것보다 낫다.
  - **⚠ `retryGapBeats`는 적 방어 클립이 들어갈 창이기도 하다** — BPM 180이면 1.33초, 90이면 2.67초라 **빠른 곡에서 패링 클립이 잘린다**. 적 방어 연출 자체에는 **코드가 0줄**이다: §11-2가 `Attacker.Player` 실패에 넉백 0을 돌려주고 그 0이 곧 패링이라 `Pattern.EnemyParry`가 자동으로 골라진다.
- **취소는 "완료의 한 종류"다**(`PatternCompletionInfo.Cancelled`). 되감기 시점에 이미 큐에 올라간 패턴(리드타임 0.5 > 간격 0.4라 **언제나 최대 1개**)을 회수하는 경로이며, **새 이벤트를 만들지 않는다** — 큐 시점에 상태를 만든 구독자가 전부 이미 `OnPatternComplete`를 구독하고 있어 **새 배선이 0개**다.
  - **⚠ 구독자는 연출을 건너뛴다.** 그냥 실패로 흘리면 **오지도 않은 칼에 적이 패링 모션을 한다.** 발행 쪽도 `AllCorrect = false`로 못박는다 — **손 안 댄 패턴은 그 값이 `true`**(초기값)라 그대로 두면 취소가 처치로 읽혀 적이 갈라진다.
  - **⚠ 취소 대상은 남아 있는 전부다**(선두 포함). 되감기를 결정한 패턴은 `CompletePattern`에서 이미 큐를 떠났고 **그 순간 뒤 패턴이 판정 대상으로 승계됐다**(§3) — 선두를 건너뛰면 취소가 통째로 no-op이 된다.
  - **⚠ 회수 순서는 FIFO다.** 구독자가 자기 큐를 앞에서 꺼내므로 역순으로 발행하면 통지와 예약의 짝이 어긋난다.
  - **⚠ `OnPatternComplete` 디스패치 안에서 부르면 안 된다.** 구독 순서가 보장되지 않아 실패 패턴의 토큰을 아직 못 꺼낸 구독자가 있으면 엉뚱한 예약이 버려진다 — `ChartPlayer`는 핸들러에서 플래그만 세우고 **자기 `Update` 첫머리**에서 부른다.
  - **⚠ `CharacterActionPlayer`도 예약을 끊는다.** 취소될 패턴이 한 프레임 동안 판정 대상이 되므로 `OnJudgeTargetBegan`이 이미 돌아 베기가 예약돼 있다 — 안 끊으면 **허공을 베는 스윙**이 나간다(되감기 간격이 1초 남짓이라 눈에 그대로 보인다). ⚠ **이미 시작한 재생은 안 끊는다**(§6의 "휘둘렀는데 막혔다"와 같은 결이고, 끊으면 `swingActive`가 내려가 히트스톱 가드와 트레일이 스윙 도중에 꺼진다).
  - **⚠ `EnemyView.AbortPendingAction`은 `Resolve`와 다른 물건이다.** `Resolve`는 실패에서 **반드시** 패링/회피로 크로스페이드한다. 다만 **`Phase.Windup`은 빠져나와야 한다** — `ApplyLocomotion`이 그 상태에서 스스로 물러나므로 예약만 지우면 **적이 영구히 갇힌다**(§11-10이 겪은 부류).
- **⚠ 재시도 표식(`IsRetry`)은 사슬이 아니라 엔트리별로 매긴다.** 뜻은 *"그 엔트리가 `OnPatternComplete`를 실제로 한 번이라도 겪었는가"*이고 **취소는 겪은 것으로 치지 않는다**(입력 기회가 없었다). 사슬 단위로 매기면 사슬 뒤쪽 엔트리가 **첫 시도를 해 본 적도 없이 영원히 채점 불가**가 된다.
- **종료는 상태기 하나다** — `cleared`(남은 엔트리 0 · 진행 중 0 · `PatternHandler.HasActivePatterns` false) → `outroHold`(1.5초, `goodWindow` + `ImpactOffset` + 절단 + 히트스톱 + 여운) → **마무리 실루엣이 안 바쁠 때**(§14의 `IsBusy`) → 오디오 페이드(`outroFade`) → `DissolveAll` → `OnSongEnded`.
  - **⚠ 이벤트를 새로 만들지 않았다.** 종점은 계속 `OnSongEnded` 하나이고 바뀐 것은 *언제 쏘는가*뿐이라 `ScoreDirector`·`BattleSceneBootstrap`의 구독이 한 줄도 안 바뀐다.
  - **⚠ 루프곡에서 `audioSource.Stop()`은 선택이 아니다** — `loop = true`면 곡이 스스로 끝나지 않으므로 **이 경로가 유일한 정지 지점이다**.
  - **⚠ `ChartPlayer.Stop()`을 재사용하지 않는다** — 그쪽은 `ClearAllPatterns`를 부르고 그것이 `OnAllPatternsCleared`로 **실루엣을 죽인다**. 여기서는 오디오만 멈춘다(큐는 이미 비어 있다).
  - **⚠ 페이드는 `audioSource.volume`에 직접 대입하지 않는다** — `MusicPlayerBase.ApplyMusicVolume`이 볼륨의 주인이라 페이드 도중 `OnVolumeChanged`가 오면 값이 되돌아간다. `VolumeFactor`(파생이 곱하는 계수) 하나로 둘이 서로를 덮지 않는다.
  - **⚠ 실루엣은 `outroHold`에 합치지 않는다** — `holdDuration`이 더 길 수 있고, 합치면 **실루엣이 없는 실패 경로가 이유 없이 길어진다**.
- **⚠ 등급 기록을 한 프레임 미룬다**(`BattleSceneBootstrap.ReportAndReturn`). `session.LastResult`는 `ScoreDirector`가 채우는데 두 클래스가 같은 이벤트를 구독하고 **호출 순서가 씬 오브젝트 순서**라, 먼저 불리면 **직전 곡의 등급**이 박힌다. `outroHold`는 *완료 뒤의 여유*이지 **같은 호출 흐름 안의 순서를 바꾸지 않는다** — 둘은 다른 문제다. `resolved` 가드는 코루틴 밖에서 **즉시** 세운다.
- **일시정지·포기는 `PauseDirector`가 든다**(`UI/`, `CameraDirector`와 같은 관례 — 배선이 비면 조용히 비활성). **무한 재시도가 설계상 정상이라 나가는 수단이 필수다** — 없으면 실력이 모자란 플레이어가 그 무대에 갇힌다.
  - **⚠ `Time.timeScale = 0`과 `audioSource.Pause()`를 같이 건다.** §7-3의 금지 근거는 *"게임 시계만 느려지고 오디오는 안 느려져 차이가 영구 누적된다"*인데 **오디오도 같이 멈추면 그 차이가 생기지 않는다** — §14가 "판정이 남아 있지 않다"로 얻은 것과 **다른 근거로** 얻는 예외다. **둘 중 하나만 걸면 안 된다.**
  - **⚠ 실루엣 중에는 일시정지를 막는다**(`IsBusy` 재사용). §14가 이미 `timeScale = 0.1`을 걸어 둔 상태라 해제가 그것을 1로 덮는다 — **복구 주체가 둘이 되는 문제를 진입을 막아 없앤다**(새 상태가 0개).
  - **⚠ `OnDisable`에서 되돌린다.** 정지 중에 꺼지면 게임이 영구히 0배속으로 굳는다.
  - **포기는 `BattleSceneBootstrap.Abandon()`이고 `HandleDepleted`와 같은 처리다** — 곡을 끊고 **아무것도 기록하지 않는다**(§9: 중단에서 등급이 새어 나가면 `Fresh`가 `Retry`로 바뀐다). **새 분기가 0개다.**
- **⚠ 튜토리얼과 절대 겹치지 않는다.** 종료 판정·재시도 판단은 `Play()`를 거친 경우에만 돌고(`pendingEntries == null`이면 `Update` 첫 줄에서 return), 드릴(`PatternDrillStep`)은 자체 재시도를 계속 쓴다.
- **⚠ 굽기 툴과 런타임이 짝이다** — "취소는 언제나 최대 1개"라는 전제가 엔트리 간격·노출에 기대는데 **그 값은 지금까지 강제된 적이 없다**(온셋이 음악에서 나와 실측상 그랬을 뿐이다). §5의 저장 차단이 그것을 강제한다.
- **⚠ 오토플레이(§8)는 실패 경로를 못 만든다** — 이 시스템의 검증에 쓸 수 없다.
- 상세: `docs/StageClearCondition/` · 격자 저작: `docs/LoopChartTool/`

---

### 14. 마무리 실루엣 (FinaleSilhouette)
- **곡의 마지막 패턴을 성공으로 끝내면 칼이 닿는 그 프레임에 화면이 뒤집힌다** — 배경은 빨갛게, 배우들만 검은 실루엣으로, 그리고 그 순간이 슬로우모션으로 늘어난다. 레퍼런스는 킬 빌.
- **`FinaleSilhouetteDirector`**(`Effect/`): `CameraDirector`·`HitStopDirector`와 같은 관례 — **기존 이벤트만 구독하는 순수 소비자**이고 판정에 개입하지 않으며 배선이 비면 조용히 비활성된다. `PatternHandler`·`ChartPlayer`·`ScoreDirector`를 한 줄도 안 고친다.
- **"마지막"은 채보를 직접 읽어 센다** — `ChartPlayer.ActiveChart.entries.Length`와 완료 횟수를 비교한다(`ScoreDirector`가 총량을 잡는 것과 같은 방식). ⚠ **`ChartPlayer.OnSongEnded`는 트리거로 못 쓴다** — 그것은 `audioSource.isPlaying`이 false가 돼야 나오므로 **아웃트로 길이만큼 늦다**. 카운터 리셋 지점은 `OnCountdownStarted`다.
- **⚠ 체력이 있는 교전은 '체력 0'이 곧 성공이다**(`AllCorrect`를 안 본다) — 채보를 끝까지 왔어도 체력이 남으면 잔여 패턴이 뒤에 오므로 무장하지 않는다(판정이 남은 채 timeScale 금지). 잔여 패턴이 처치하면 그때 무장한다. 드릴의 요청 무장은 예전처럼 `AllCorrect`다(§11-12).
- **⚠ 취소·재시도본은 완료 횟수에 안 들어간다**(§16). 세면 재시도 몇 번으로 총량에 먼저 도달해 **곡 중반에 실루엣이 터지고**, 그러면 timeScale 예외의 근거("판정이 남아 있지 않다")가 통째로 깨진다.
- **⚠ `ChartPlayer`가 이 연출이 끝나기를 기다린다**(`IsBusy`). `armed`도 봐야 한다 — `active`만 보면 완료~임팩트 사이(0.1초)에 스테이지 종료가 끼어들어 **실루엣이 시작조차 못 한다**.
- **터지는 시각은 `info.ImpactTime()`** — §6·§7-1·§7-3과 **같은 확장 메서드**다. 그래야 히트스톱·쉐이크·절단·임팩트음과 한 프레임에 붙는다.
- **⚠ 이 클래스만이 `Time.timeScale`을 건드린다.** §7-3의 금지 근거는 "판정·클립 정렬은 `Time.time`인데 채보는 `audioSource.time`으로 돌고 오디오는 timeScale 밖이라 차이가 **영구 누적**된다"인데, **여기서만 그 근거가 성립하지 않는다** — 마지막 노드가 이미 입력됐고 **판정할 패턴이 남아 있지 않아** 누적될 곳이 없다. 예외가 아니라 규칙의 경계다:
  - **`Time.timeScale`은 판정이 남아 있는 동안 못 쓴다. 곡의 마지막 판정이 끝난 뒤에는 쓸 수 있고, 되돌리는 책임만 남는다.**
  - 그래서 **트리거 조건(마지막 엔트리 + `AllCorrect`)이 곧 안전 조건**이다. 실패로 끝나면 시계도 안 건드린다.
  - ⚠ **복구 경로가 셋이다** — 노출 종료 · `OnAllPatternsCleared`(곡 중단) · `OnDisable`. 하나라도 빠지면 **게임이 0.1배속으로 굳는다.**
- **⚠ 마지막 일격의 히트스톱을 억제한다**(`HitStopDirector.SuppressNextMainImpact`). 해제 시각이 `Time.time + hitStopDuration`인데 **`Time.time`은 스케일된 시계**라 0.1초 정지가 **실시간 1초**가 되어 노출 창 전체를 먹는다 — 그러면 슬로우모션이 아니라 **정지 컷**이 된다. 슬로우가 타격감 강조를 대신하므로 여기서는 물러난다. 추가 스톱(`OnExtraImpact`)은 마지막 베기 *이전*이라 안 막는다.
- **⚠ 노출 타이머는 `Time.unscaledDeltaTime`이다.** `deltaTime`으로 재면 0.1배속에서 10배로 늘어난다. **프로젝트 안에서 unscaled 시간을 쓰는 유일한 곳**이다.
- **그림은 `RenderObjects` 피처 2장**(`FinaleBackground` 빨강 / `FinaleActors` 검정, 둘 다 `AfterRenderingOpaques`, 배경 → 배우 순서). §11-8의 레이어 스왑 관용구와 같다. ⚠ **깊이 상태를 건드리지 않는다**(`overrideDepthState = false`) — §11-8이 정확히 그걸로 데였다.
  - **레이어는 `Silhouette`(10)** 이고 배우 서브트리를 통째로 올린다. ⚠ **원래 레이어를 오브젝트별로 기록해서 그 기록으로만 되돌린다** — 일괄로 0을 대입하면 `AmbushOutline`(9)에 있던 기습자가 강조를 잃는다. 적은 풀에서 나오므로 원복이 어긋나면 **다음 대여가 검은 채로 나온다**(§11-8과 같은 함정).
  - **⚠ 절단 조각은 스왑 대상이 아니다.** `SlicePiece.Launch`가 부모에서 떼면서 `pieceLayer`(8)로 올리므로 **이미 전용 레이어에 있다** — `FinaleActors`의 LayerMask가 `Silhouette | SlicePiece`인 이유이고, 그래서 흩어진 조각을 되짚을 필요가 없다(그 목록은 아무도 안 든다).
  - 실루엣 대상은 `EnemyDirector.CollectActorRoots`가 준다 — **적이 어디에 몇이나 있는지는 그 클래스만 안다**는 규율 유지.
  - ⚠ **`SetActive`는 렌더러 <b>에셋</b>의 상태를 바꾼다.** 플레이 종료 시 반드시 false로 되돌린다(안 그러면 에디터 세션에 빨간 화면이 남는다).
- **HUD는 감춘다** — 루트 Canvas가 `ScreenSpaceOverlay`라(§7-5) 그냥 두면 점수판이 실루엣 위에 그대로 남는다. `ScoreHudView.SetHidden(bool)`이 `CanvasGroup` 알파만 민다. ⚠ **오브젝트를 끄지 않는다** — `OnDisable`이 구독을 풀어 감춘 사이의 점수 변화를 놓친다. 감출지 말지는 여전히 부르는 쪽이 정한다(표시 계층은 게임플레이를 모른다).
- **오디오는 안 느려진다**(timeScale 밖). `audioPitchScale` 노브가 있으나 기본 1 — ⚠ 내리면 `ChartPlayer`가 `audioSource.isPlaying`을 보므로 **곡 종료가 그만큼 늦어진다**.
- **필름 룩(§12-1)을 노출 동안 끈다** — `filmLookVolume.weight`를 0으로 내리고(원래 값을 캐시했다 되돌린다, `restoreTimeScale`과 같은 관용구) 세로선 피처는 `SetFeatures`가 **부호 반대로** `SetActive(!on)` 한다. **복구는 기존 `Restore()` 세 경로가 그대로 든다** — 새 상태도 새 복구 경로도 안 생긴다. ⚠ 그래서 실루엣의 빨강을 채도 저하만큼 보정할 필요가 없다.
- **`OnFinaleBegan`/`OnFinaleEnded`** — 결과 화면(§12의 `GameSession.LastResult`)·서사 연출이 붙을 진입점. 지금은 구독자가 없다.
- 상세: `docs/FinaleSilhouette/`

### 13. 서사와 배경 프롭 (Story · StoryProps)
- **서사의 진실의 원천은 `docs/StoryRevenge/`다** — `Story_Revenge.md`(설정·줄거리·인물·스테이지 구성·미정 사항·남은 작업) / `Character_Brief.md`(캐릭터 겉모습 — 모델 제작 브리프, 어긋나면 `Story_Revenge.md`를 따른다). **CLAUDE.md는 "어떻게 보이는가", 스토리 문서는 "왜 그렇게 보이는가"**를 다룬다.
  - **⚠ 옛 스토리(심상세계 · 미오 · 카시마 · 균열/봉인 · 「등을 보인 사람」 · 「면을 쓴 자」)는 폐기됐다.** `docs/Story/`의 문서와 `docs/StoryRework/`는 삭제됐고, 코드·문서에 남은 그 이름들은 옛 설계의 흔적이다(§9 탐색 구조, §11-11 균열 등장, 아래 `StageLayoutBuilder` 배치표). 새 기능의 근거로 인용하지 않는다.
- **한 줄 요약**: 1999년 12월, 일본의 가상 대도시. 스승(오가타)을 베라는 명령을 거절한 이름 없는 칼잡이 소녀 **키라**가, 가짜 이름과 자기 얼굴이 실린 절연장 한 장으로 조직(쿠로즈카파) 전체의 표적이 되는 복수극. 8곡(튜토리얼 0 + 스테이지 1~7), 연말 닷새.
- **이야기가 장르를 설명한다**(`Story_Revenge.md` §2) — 게임 시스템과의 대응은 그 문서 §7이 든다:
  - **포커스 링 = 상대가 움직이는 박자**(오가타의 검술 '拍子'). 정타 = 정해진 박에 정해진 칼, 변칙타 = 박은 맞았지만 칼이 흐트러져 막힌다, 헛손질 = 박을 못 읽었다(§1-1의 세 갈래 그대로).
  - **스테이지 곡 = 오가타가 남긴 테이프의 트랙**(0은 헌 테이프, 1~7은 새 테이프). 트랙 7 끝에 오가타의 목소리가 한 번 나온다.
- **스테이지 구조**: 각 스테이지는 **도입 → 전투(곡) → 대면(간부와 진실) → 마무리**. 스테이지 3~6은 간부 하나씩(정예 사슬 `EnemyCue.elite`), 7은 본가 — 친위대 「黒衣」와 친위대장(정예), 회장은 **칼을 뽑지 않고 앉은 채 베인다**(특별 처치 · 마무리 실루엣 §14).
- **핵심 규칙**(연출을 붙일 때 먼저 확인한다):
  - 주인공은 **대사가 없다**. 감정은 표정과 손으로만 — 얼굴은 화면에 나오지만 **팩스 사진 속 얼굴만은 뭉개진다**(서류 위에 없는 사람).
  - **진실은 간부의 입으로만 나온다** — 내레이션·회상 컷·일기를 쓰지 않는다. 모든 스테이지가 진실 한 조각을 내놓는다.
  - 1대 다수의 이유가 단계적으로 커진다(본대 → 현상금을 노리는 거리 → 간부 직속 → 친위대).
- **확정**(`Story_Revenge.md` §8-1):
  - 제목 **`KILLER TUNE`**. **엔딩은 하나**(등급·선택으로 갈리지 않는다).
  - 배경은 **일본의 가상 대도시** — 실제 지명을 쓰지 않는다(도시·동네 이름은 미정).
  - **스테이지 사이는 탐색 씬**이다(§9). 탐색 도중 만나는 적은 둘 — **마주친 적은 패턴으로 처치**, **선공하는 적은 공격을 막은 뒤 처리**(방어 패턴 → 처치). **전투는 씬을 넘기지 않고 탐색 씬 안에서** 하고, 탐색의 적은 **짧은 패턴이 사슬로 이어진 적**이다(구현은 설계 전, §9 상단 경고).
- ⚠ **새 연출은 판정을 방해하면 안 된다** — 콤보 포스트FX 색수차 규율(§12)과 같은 근거.
- **아직 런타임 코드가 없다.** 지금 있는 것은 **에디터 전용 파이프라인 셋**(`Assets/02. Scripts/Props/Editor/`, 네임스페이스 `StoryProps.EditorTools`)이고 빌드에 들어가지 않는다. 순서대로 쓴다:
  1. `Tools/Story Props/Setup Materials` — `06. Models/Props`의 FBX 임포트 설정 + URP/Lit 머티리얼(`07. Materials/Props`) 생성·리맵. **멱등**(재실행해도 값만 갱신).
  2. `Tools/Story Props/Extract Prefabs` — FBX 하나에 여러 프롭이 든 경우를 낱개 프리팹(`03. Prefabs/StoryProps`)으로 분해. **이미 있는 프리팹은 안 건드린다**(씬 배치의 참조가 끊기면 안 되므로).
  3. `Tools/Story Props/Build Stage Layout/…` — 스테이지별 배치표를 현재 씬에 세운다. ⚠ **지금 배치표(`StageLayoutBuilder.cs`의 좌표 테이블, 스테이지 1~5 + 병실)는 폐기된 옛 스토리의 것이다** — 새 스토리의 장소(`Story_Revenge.md` §5)로 다시 짜야 한다.
- **⚠ 무대 원 안은 반드시 평면이다**(반경 8m). 플레이어·적 이동이 전부 `transform.position` **대입**이라 경사면을 못 탄다(§11-2) — 경사·계단·단차는 **무대 원 밖 배경으로만** 놓는다.
- 무대 중심은 월드 원점이고 씬의 `Stage` 오브젝트가 거기 있다(§11-2) — 배치표도 그 전제 위에서 좌표를 적는다.
- 상세: `docs/StoryRevenge/`

### 15. 시퀀스 (SequenceSystem)
- **대사·브리핑·컷신을 에셋으로 저작하고 씬에서 재생한다.** 셋으로 갈린다 — **정의는 `SequenceAsset`(SO), 실행과 씬 배선은 `SequenceRunner`(씬), 로직은 `SequenceStep`(코드)**. 예전에는 씬에 상태 게임오브젝트를 여러 개 늘어놓는 방식이라 대사 한 줄 고치는 데 씬을 열어야 했고 씬 diff가 오염됐다.
- **⚠ 제약 하나가 설계 전체를 정한다 — ScriptableObject는 씬 오브젝트를 참조할 수 없다.** 시퀀스가 씬 전용 일회성이어도 마찬가지다. 그래서 **위치는 좌표(`Vector3`)로 박고**(무대 중심이 월드 원점 고정이라 그 씬의 그 자리는 영원히 같은 값이다 — §11-2 · §13), 오브젝트가 필요할 때만 러너의 **슬롯**을 거친다.
  - **슬롯 키가 전역 enum이 아니다** — 스테이지마다 시퀀스가 늘면 항목이 한 enum에 전부 쌓여 **대사 하나 추가하는 콘텐츠 작업이 코드 수정을 요구하게 된다.** 에셋이 `requiredBindings`로 자기 슬롯을 선언하고 러너 인스펙터가 그 이름마다 칸을 그린다. 스텝은 `[SequenceSlot]`이 붙은 문자열을 **드롭다운**으로 고르므로 오타가 불가능하다(스텝이 에셋 안에 직렬화돼 있어 드로어가 `serializedObject.targetObject`로 그 에셋을 되짚을 수 있다는 사실이 이걸 성립시킨다).
  - ⚠ 슬롯은 **이름**으로 참조한다(인덱스가 아니라). 인덱스는 저작 중 순서를 바꾸면 조용히 다른 것을 가리킨다.
- **⚠ `Time.timeScale`을 쓰지 않는다 — `SequenceAsset.holdMode`가 그 자리를 대신한다.** §7-3의 금지 사항이며(오디오는 timeScale 밖이라 판정이 영구 누적으로 어긋난다), 대사를 위해 시간을 멈출 것이 아니라 **조작과 위치의 주인을 정리**하면 된다. `Keep`(모드 유지 — 걸으면서 듣는 대사) / `Overlay`(멈춰 서서 보는 대사) / `Cutscene`(Timeline이 몬다).
  - **이 필드 하나가 두 문제를 동시에 푼다** — timeScale 금지(§7-3)와 위치 소유권(§11-2). `MoveToStep`이 플레이어를 옮기려면 어차피 두 무버가 다 꺼져 있어야 하는데 `holdMode`가 그걸 이미 보장한다. `Keep`인데 플레이어를 옮기는 조합은 `OnValidate`가 경고한다.
  - **⚠ 복구 경로가 셋이다** — 정상 종료 · `Stop()` · `OnDisable`. 하나라도 빠지면 *"시퀀스가 끝났는데 조작이 안 돌아온다"*가 된다(§14의 timeScale 복구와 같은 규율).
- **⚠ 런타임 상태는 값 타입만 둔다.** 러너가 `CreateRuntimeCopy`(`MemberwiseClone`)로 **얕은 복사본**을 만들어 돌린다 — 안 그러면 경과 시간·완료 플래그가 **에셋에 그대로 직렬화된다.** 값 타입 필드는 갈라지지만 참조 타입은 공유하므로 **리스트에 `Add` 하는 식으로 수정하면 에셋 원본이 바뀐다.**
- **⚠ 클래스 이름·네임스페이스를 바꾸면 저작해 둔 시퀀스가 끊긴다.** `[SerializeReference]`가 어셈블리·네임스페이스·이름으로 참조를 저장하기 때문(`Managed Reference missing`). 옮겨야 하면 `[MovedFrom]`을 붙인다. 네임스페이스는 `SequenceSpace`로 고정돼 있다.
- **⚠ `IState`/`StateMachine`(`02. Scripts/StateMachine/`)을 공유하지 않는다.** 시퀀스는 선형 큐라 조건 전이도 AnyState도 없어 그쪽 기능이 전부 죽고, 인터페이스만 공유하면 `FixedExecute` 같은 빈 구현이 스텝마다 붙는다. **그 FSM은 현재 사용처가 0이다** — HFSM(`CompositeStateBase`)은 계층 전이를 표현할 수 없어 삭제했고, 전이 구성은 **실행 전에 확정한다**(해제 API를 두지 않는 이유이며 헤더 주석에 못박혀 있다).
- **Timeline은 아래 계층이다 — 시퀀스가 위.** `TimelineStep`이 Timeline을 부르고 **Timeline은 시퀀스를 부르지 않는다**(양방향이면 주인이 둘이 된다). 조건부 대기·분기·대사는 시퀀스가, 정해진 시간축 연출·카메라 워크는 Timeline이 맡는다.
  - **Timeline의 트랙 바인딩은 Timeline이 알아서 한다** — `PlayableDirector`가 씬에 들고 있으므로(우리 슬롯과 같은 해법) 우리는 *"어느 director인가"*만 배선한다.
  - 타입이 `TimelineAsset`이 아니라 **`PlayableAsset`**이다(엔진 코어라 Timeline 패키지 어셈블리 의존이 안 생긴다). `extrapolationMode`는 재생 시작 시 코드가 `None`으로 못박는다 — 다른 값이면 끝나도 `Playing`이라 **스텝이 영원히 안 끝난다.**
  - ⚠ Timeline Signal이 필요하면 `runner.SetFlag(...)`를 부르는 **단방향**으로만 붙인다(`WaitFlagStep`이 받는다).
- **`WaitFlagStep`이 "스텝이 콜백을 직접 못 받는 조건"의 답이다** — 트리거 볼륨 진입, 버튼 누르기. 씬 쪽이 `SequenceRunner.SetFlag(name)`을 부르면 통과한다. 폴링이라 새 개념이 아니다(구 `FinishSequenceCondition`도 폴링이었다).
- **저작의 체감 비용은 씬 뷰 핸들이 없앤다** — 러너를 선택하면 모든 `MoveToStep` 목적지에 `Handles.PositionHandle`이 뜨고 목적지들을 잇는 경로 폴리라인이 그려진다. *"MonoBehaviour가 편했다"*의 실체는 MonoBehaviour가 아니라 `Handles`가 주던 것이고, **경로 전체를 한눈에 보는 것은 오히려 예전 방식으로 못 하던 일이다.**
- **대사 창은 `DialogUI` 하나이고 정적 `Instance`로 찾는다.** `Singleton<T>`를 안 쓰는 이유는 그 게터가 없을 때 **빈 게임오브젝트를 만들어 내기** 때문 — 자식 참조가 없는 껍데기보다 `null`이 낫다(`DialogStep`이 에러를 찍고 그 스텝만 건너뛴다). ⚠ 정렬 순서는 **`Canvas` 컴포넌트가 소유한다**(스크립트가 따로 들지 않는다). ⚠ 참조가 비면 `Awake`가 에러를 찍고 멈춘다 — 예전처럼 이름으로 자동 배선하면 인스펙터 배선을 매 실행 덮어써 프리팹 구조를 못 바꾼다.
  - **⚠ UI 레지스트리(`UIManager`/`SubUIManager`)는 폐기됐다.** 씬의 UI 계층 6개 중 편입 대상이 하나도 없어 클라이언트가 `DialogUI` 하나뿐인 추상화였다. 특히 **`ScoreHudView`는 넣으면 안 된다** — `SubUIManager.Hide()`가 `SetActive(false)`인데 §14가 그것을 금지한다(`OnDisable`이 구독을 풀어 감춘 사이의 점수 변화를 놓친다). 새 화면(결과·일시정지·수집)도 같은 정적 접근자 4줄을 쓰고, **실제 클라이언트가 여럿 모이면 그때 레지스트리를 다시 만든다.**
- **⚠ 아직 씬에 배선된 시퀀스가 하나도 없다.** 코드와 저작 도구만 있는 상태다. `SequenceRunner.Play()`를 부르는 것은 `SequenceZoneTrigger`(§9)이고 — **`EncounterDirector`가 아니다**(그쪽은 전투 진입만 맡는다) — 그 시퀀스의 마지막 `UnlockStep`이 다음 무대를 연다.
- 사용법: `docs/!Guides/Guide_SequenceSystem.md` / 상세: `docs/GameFramework/`

---

### 17. Pattern Studio — 저작 환경 하나 (PatternStudio)
- **패턴 저작 툴은 `Tools/Pattern Studio` 창 하나다.** 예전 창 8개(Pattern Action Editor · Slash Path Tool · Weapon Bone Bake · Key Slash Tool · Beat Clip Tool · Pattern Chart Tool · Pattern Effect Tool · Mesh Slice Baker)는 그 안의 **작업 흐름 단계**(1 클립 준비 · 2 패턴 만들기 · 3 동작 · 4 절단 · 5 이펙트 · 6 채보 배치)와 **자원**(박 라이브러리 · 키 세트 · 메시 절단 · 무기 본 굽기)이 됐고 옛 메뉴는 없다. 문서·코드의 옛 창 이름은 그 단계를 가리킨다.
- **각 툴은 `StudioPanel`(ScriptableObject)이고 본문은 예전 `EditorWindow` 그대로다** — 베이스가 본문이 쓰던 `EditorWindow` 멤버(`position` · `Repaint` · `ShowNotification` · `hasUnsavedChanges` · `SaveChanges`)만 같은 이름으로 대신하고, `OnGUI`/`Update`/`OnFocus`는 창이 리플렉션으로 부른다. ⚠ 클래스 이름은 `…Window`로 남았다(rename은 diff만 키운다). ⚠ `EditorPrefs` 키도 그대로다(저장된 설정 유지). ⚠ 패널은 `HideFlags.DontSave`라 **리컴파일을 넘어 살아남고 비직렬화 필드만 비워진다** — 편집 상태를 패턴에서 다시 읽어야 하는 패널은 `OnEnable`에서 다시 읽는다(동작 패널이 그렇게 한다).
- **선택한 패턴은 모든 단계가 공유한다**(`ContextPattern`/`ApplyContextPattern`). 동작 ↔ 이펙트는 스크럽 시각도 넘긴다(`ScrubTime`). 다른 툴로 보내는 버튼은 `PatternStudioWindow.Show(Page, pattern)` 하나다.
- **점검 목록(`StudioChecks`)은 읽기만 한다** — 런타임이 실제로 하는 폴백(적 클립 없음 → 기본 반응, 커브 없음 → 1.5m, 절단면 없음 → 기본 세트 …)을 글로 보여 줄 뿐 새 규칙을 만들지 않는다. 결과는 캐시하고 패턴 변경·창 포커스·`다시 점검`에서 비운다.
- **콤보는 동작 단계에서 노드별로 저작한다** — 노드마다 플레이어 클립 + 그 노드의 적 맞는 동작(`comboVariants[i].clip`/`.enemyClip`)이 짝으로 열리고, 자리·배속은 **런타임 `KeySlashPlayback.Resolve`/`ResolveEnemy`를 그대로 부른다**(노드 시각 = 미리보기 BPM × 노드 간격). 콤보 패턴에는 결정타·합 칸이 없다. ⚠ 콤보의 Impact 폴백은 **트림 시작**이다(키 베기 규약 — 합·결정타의 '트림 끝'과 반대). 마지막 노드 절단면은 `4 절단`이 키 세트와 **같은 함수**(`KeySlashToolWindow.BakeCuts`)로 굽는다.
- **일반 공격 패턴 → 콤보는 `3 동작`의 `콤보로 바꾸기`**(docs/PatternToCombo, `Pattern.EditorConvertToCombo`) — 노드 0…n−2 ← 합 슬롯, 마지막 ← 결정타. 옛 슬롯은 남는다(콤보 변주를 비우면 원래대로). 라이브러리 연결·절단면은 안 옮긴다.
- **노드 키 편집은 상단 바의 `노드 편집`**이다(docs/PatternNodeEdit) — 키 팝업(1~9) · 끝에 추가 · 삭제. 노드 수에 묶인 리스트(콤보 변주 · 합 · 노드 거리 커브 · 이펙트 큐 노드 번호 · 콤보 전체 칼질 면)는 `Pattern.EditorAddNode`/`EditorRemoveNode` 한 곳이 맞춘다(지운 노드를 가리키던 큐는 −1로). ⚠ 채보가 쓰는 패턴의 노드 수를 바꾸면 그 엔트리는 재생 때 건너뛰어진다(입력 시각 개수 불일치) — 확인 창이 채보·엔트리 수를 알려 주고 채보는 자동으로 안 고친다. 이름 끝 `(…)`는 편집 전 이름의 규칙(일반 = 0부터 인덱스, 콤보 = 1부터 키)으로 따라 바뀐다. 저장 안 된 패널이 있으면 막힌다.
- **마크 편집 UI는 `ClipMarkEditor` 한 벌**이다(박 라이브러리 · 키 세트 · 동작이 공유). 무엇을 저장하는가는 부르는 쪽이 정한다.
- 가이드: `docs/!Guides/Guide_PatternStudio.md` · 상세: `docs/PatternStudio/`

---

### 18. 탐색 전투 (ExploreCombat)
- **탐색 씬의 적과 그 자리에서 싸운다 — 씬을 넘기지 않는다.** 스토리 스테이지(0~7)는 지금처럼 `Encounter` → `BattleScene`이다. 가이드: `docs/!Guides/Guide_ExploreEnemy.md` · 설계: `docs/ExploreCombat/`
- **⚠ 전투 일습이 세 벌이다** — `BattleScene` · `CombatRig`(탐색용 복사본) · `Tutorial`. **조정값(판정 창 · 카메라 · 이펙트 · 히트스톱 · 키 세트 배선 등)을 바꾸면 각 씬에 따로 맞춰야 한다.** 스토리 스테이지도 씬 전환 없이 가기로 할 때 `BattleScene`을 리그로 합친다(Plan Step 1 결정).
  - `CombatRig`에는 맵·라이트·`Rift`·점수·콤보(`ScoreDirector` · `ScoreHudView` · `ComboPostFxView` · `ComboPostFxVolume`)가 없다. 목숨 HUD(`PlayerHealthBarView`, 임시 `Scrollbar`)가 있다.
  - 씬을 넘는 참조는 **탐색 씬 → 리그** 한 방향뿐이고 정적 접근자로 찾는다(`ExploreCombatDirector.Instance` · `MusicPlayer.Current`). 부트스트랩이 리그를 올린 뒤 `EncounterDirector.Bind` · `ExploreSceneDirector.Initialize`를 부른다.
- **진행은 채보가 아니라 드릴 일반화다** — `ExploreCombatDirector`가 적 프로필(`ExploreEnemyProfile`)의 패턴을 `EnqueueCue` → `SetPattern`으로 흘린다(`PatternDrillStep`과 같은 규율). 순서는 순수 클래스 `ExploreBoutSequencer`(`Enemy/Core`, 테스트됨) 하나가 정한다:
  - 적 선공이면 적 공격 패턴부터. 공격 패턴을 **전부 Perfect 정타**면 바로 다음 공격, 아니면 적 공격 패턴 하나(목록을 차례로) → 다음 공격. 공격을 다 쓰고 체력이 남으면 잔여(`ResidualSplit`).
  - 체력 = 공격 노트 합 × `matchDamage`, 첫 cue의 `chainHealth`로 한 번 잡는다. 처치 가능 패턴(마지막 공격 · 잔여)만 `killOnSuccess`이고 살아남으면 체력을 들고 간다(`carryResidual` 켜짐).
  - **⚠ 패턴은 겹치지 않는다** — 다음 패턴이 앞 패턴의 Perfect 여부로 정해지므로 완료 뒤에 고른다(그래서 패턴 사이가 최소 `leadSeconds`). 완료 디스패치 안에서 `SetPattern`을 부르지 않고 다음 프레임에 낸다.
- **박은 탐색 BGM이 준다** — `MusicPlayer.NextBeatTime`(BPM · `beatOffset` · 재생 위치 → `Time.time`)을 **패턴마다 한 번** 읽는다(`ponytail:` 패턴 안 드리프트 무시). 곡이 없으면 고정 템포 격자로 폴백한다.
- **누가 먼저 치는가**(`ExploreEnemy.Sense`): 시야(각·거리) 안 → 적 선공. 시야 밖 + `attackRange` 안 → 적 몸에 **개시 링**(`PatternHandler.ShowPromptRing`, 판정 대상 아님·줄지 않음) — 그 키(첫 공격 패턴의 첫 노드)를 누르면 플레이어 선공이고 **그 입력이 곧 첫 노드다**(첫 노드를 지금에 두고 `PatternHandler.InjectKey`로 판정 — 베기가 바로 나가고 다시 누르지 않는다. 나머지 노드는 0.5초 이상 뒤 박부터). 탐색 숫자키는 `InputHandler.OnExploreKeyPressed`(판정 입력 `OnKeyPressed`와 분리).
- **교전 상대는 언제나 하나** — 교전 중 시야에 든 적은 대기열에 올라 전투 구역 가장자리에서 기다리고(`EnemyDirector` 명단에 올라 **기존 기습의 후보**가 된다), 지금 적이 죽으면 곧바로 이어 싸운다(적 선공). 대기열이 비면 마지막 액션 복귀(`ActionSettleTime`) 뒤 탐색 모드.
- **`EnemyDirector`의 탐색 경로**(`EnemyDirector.Explore.cs`): `BeginExploreMode`(보충·배회·다음 상대 후보 끔, 프리웜) · `SetArena`(무대 중심·반경을 교전마다 옮긴다 — **교전 사이에만**) · `EngageExplore` · `AddExploreWaiting` · `ResetExploreBout`.
  - **⚠ 씬의 적은 풀에서 나온 게 아니다** — `ReleaseEnemy`는 `PooledInstance`가 없으면 파괴하지 않고 끈다. 재생성은 `ExploreEnemy.Respawn`이 같은 몸을 다시 켠다(바꿔치기 없음).
  - **⚠ 사망 재시작에서 `ClearAllPatterns(false)`다** — `true`면 `EnemyDirector`가 곡 종료로 읽어 `DissolveAll`로 명단의 적을 지운다.
- **체크포인트**(`ExploreSceneDirector`): 닿으면 언제나 전부 회복. **처음 도달한 앞쪽 체크포인트만** 적을 안 되살리고, 재방문 · 되돌아감 · 사망 재시작은 씬의 적 전부 재생성. 마지막 체크포인트는 가장 앞 도달 지점을 유지. 처치한 적·도달 체크포인트는 `GameSession`에 실려 스테이지 왕복을 넘는다(`ponytail:` 앱 재시작은 넘지 않는다 — 저장 시스템이 생기면 `GameProgress`로).
- **탐색에서는 Idle이 납도 자세로 바뀐다**(docs/ExploreLocomotion) — 탐색 중 `sheatheDelay`(3초) 서 있으면 납도 클립(`sheatheClip` = `Special/Release.anim`)을 Quickshift 스테이트로 끝까지 재생하고(블렌드 인 · 끝나면 `Katana_Idle`로 블렌드) Idle 클립을 `Katana_Idle`로 되돌린다(§6의 "Idle은 언제나 Idle_Anim"은 전투 자세에만 해당). 걷기는 **base 레이어의 `Walk` 스테이트**(`WalkSpeed`, 키 = `exploreWalkClip` = Walk_F_Anim — 납도 자세면 `exploreSheathedWalkClip` = Sp_Walk로 교체, 배속 기준 = 클립 자체 이동 속도), 대시는 `Sprint` 스테이트의 원본 `Sprint_HS`. ⚠ 걷기와 대시가 같은 스테이트의 클립 교체면 블렌드 없이 튄다 — 그래서 스테이트를 나눴다. Release 중 이동은 납도 취소. ⚠ 탐색의 base 레이어 래치는 시간 + 프레임 둘이다(시간만이면 0.1초 넘는 프레임 하나에 복귀 로직이 Release를 Idle로 덮는다). 탐색을 떠나면(`PlayerExploreMover.OnDisable` → `ExitExploreStance`) 즉시 `Idle_Anim`.
- **탐색 교전 카메라** — 전환 직전 `CameraDirector.SnapRigYaw(탐색 vcam yaw)`로 게임플레이 vcam이 홱 돌지 않게 한다. 복귀 때 탐색 궤도 yaw는 이어받지 않는다(`ponytail:`).
