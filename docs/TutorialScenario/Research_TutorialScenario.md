# Research — 튜토리얼 레벨 디자인 (주차장 진입 컷신 · 전투 대사 창)

근거 시나리오: `Scenario_Tutorial.md`(같은 폴더). 이 문서는 그 표 중 **주차장 구역(8~21)**을 다시 짜기 위해 기존 장치를 조사한 것이다.

## 1. 사용자 요구 (2026-11-25)

1. **주차장 진입 컷신** — 카메라 셋을 잇는다.
   1. 플레이어 **뒤에서** 보는 샷으로 시작
   2. 플레이어 **우상단(오른 어깨 위)** 시점 — 손에 든 **종이(팩스)**를 내려다본다
   3. 다시 플레이어 **뒤쪽** 샷
   4. 플레이어가 **건물 위에서 뛰어내려** 오노가 있는 자리로 기습 착지(슈퍼히어로 랜딩)
   - 착지 클립: `99. External Assets/Samurai_Katana/Animations/Basic/Falling.FBX` · `FallToGround.FBX`
2. **전투 전용 대사 창** — 전투 중 적의 대사는 `DialogUI`(`DialogStep`)를 쓰지 않는다.
   - 화면 **오른쪽 빈 공간**, **적 일러스트 + 대사**가 한 칸
   - 몇 초 보이고 사라진다
   - 새 대사가 오면 이전 대사는 **알파가 줄고 위로 부드럽게 올라간다**
   - 최대 **3칸** 겹침, 넘치면 가장 오래된 것 제거
   - 새 대사가 와도 **직전 대사는 최소 1초**는 보인다(그 전엔 새 대사가 기다린다)

## 2. 현재 상태

### 2-1. 씬 · 시퀀스
- `Tutorial.unity`는 아직 **옛 튜토리얼 구성**(골목 `Alley` · `ArenaFloor` · `IntroCamera`/`IntroSpline` · `Cam_Arrival`·`Cam_Call` 등)이다. 주차장 세트는 없다.
- 시퀀스는 `04. Datas/Sequences/Tutorial/Seq_Tutorial.asset` 하나, **`holdMode: Keep`**(0) — 튜토리얼 전체가 한 시퀀스이고 드릴(`PatternDrillStep`)이 전투 모드에서 돌기 때문이다.
- 주차장 에셋(Tripo 발주분)은 `Assets/06. Models/Props/Tutorial/`에 들어와 있다(세단 · 바퀴 멈춤턱 · 천장 배관 · 형광등 등, 미커밋).

### 2-2. 카메라 컷 — `CameraShotStep`
- 슬롯의 `CinemachineCamera` 우선순위를 15로 올리고 `duration`만큼 기다린다. `restoreOnExit`를 끄면 다음 샷이 이어받는다.
- vcam에 `CinemachineSplineDolly`가 있으면 0→1로 민다(느린 이동은 돌리로).
- ⚠ 블렌드 시간은 `CinemachineBrain.DefaultBlend`(= `CameraDirector.angleBlendDuration`)가 주인이다. 스텝에서 못 바꾼다. **컷(즉시 전환)이 필요하면 Brain의 Custom Blends에 vcam 쌍별로 `Cut`을 넣는다**(Cinemachine 기본 기능, 코드 없음).
- → 요구 1-1~1-3은 **`CameraShotStep` 셋 + vcam 셋**으로 코드 없이 된다.

### 2-3. 뛰어내리기 — 위치·입력의 주인
- 플레이어 이동은 `transform.position` 대입(공통 규칙). `PlayerCombatMover.Update`는 `moving`/`rolling`/거리 커브가 있을 때만 위치를 쓴다 — 튜토리얼 시작 시점엔 셋 다 없어 **그냥 두면 위치를 안 건드린다**.
- 하지만 `holdMode: Keep`이라 플레이어 모드가 `Combat`이고 **키 입력이 살아 있다** — 떨어지는 중에 숫자키를 누르면 `OnKeySlash` → 베기 클립이 낙하 클립을 끊는다. `SequenceRunner`의 모드 전환은 **에셋 단위**(`holdMode`)라 시퀀스 중간에 `Cutscene`으로 바꿀 스텝이 없다.
  - `PlayerModeDirector.SetMode(Cutscene)`는 무버 둘을 끄고 입력을 막는다(`PlayerModeDirector.cs:88-92`).
- **Timeline으로 떨어뜨리기**는 맞지 않는다 — 플레이어 Animator를 `CharacterActionPlayer`가 `AnimatorOverrideController` 슬롯으로 몰고 있어, Timeline Animation 트랙이 붙으면 끝난 뒤 그래프 주인이 둘이 된다. 또 적은 풀(`PrepareStage`)에서 나와 트랙에 못 묶인다(`CameraShotStep` 주석과 같은 이유).
- 이미 있는 것: **`CharacterActionPlayer.PlayOneShot(clip, speed)`** — 임의 클립을 일회성으로 튼다(회피 구르기가 쓴다). 낙하·착지 클립을 이것으로 틀 수 있다.
- 착지 클립 확인:

  | 파일 | 클립 | 길이 | 루프 | 리그 |
  |---|---|---|---|---|
  | `Falling.FBX` | `Falling` | 0~60f | 켬 | Humanoid |
  | `FallToGround.FBX` | `FallToGround` | 0~34f | 끔 | Humanoid |

  ⚠ `PlayOneShot`은 루프 클립도 길이 한 번만 튼다. 낙하 시간은 높이 8m 기준 √(2h/g) ≈ 1.3초라 `Falling`(약 2초) 한 번 안에 끝난다 — 더 높으면 낙하 동안 다시 틀어야 한다.
- 착지 쉐이크: `CameraDirector`에 외부용 쉐이크 API가 없다(트리거는 `CameraTrigger` enum, 전투 이벤트 구독 전용). **확인 필요** — Cinemachine Impulse(`CinemachineImpulseSource` + vcam의 `CinemachineImpulseListener`)가 씬에 붙어 있는지.

### 2-4. "건물 위"와 시나리오의 충돌
- 시나리오는 **지하 주차장 B2**(팩스 문면 「…駐車場 B2」, 「B2」 페인트 글씨)다. 지하엔 "건물 위"가 없다.
- 무대 규칙: **무대 원(반경 8m) 안은 평면**, 중심은 월드 원점. 착지점은 무대 원 안, 뛰어내리는 자리는 원 밖 높은 곳이면 된다.

### 2-5. 대사 창 — `DialogUI`
- 큐 + 타자기 출력 + **다음 버튼으로 넘김** + 완료 콜백. `DialogStep`은 끝날 때까지 시퀀스를 막는다 → 전투 중엔 못 쓴다(드릴이 안 시작한다).
- 접근 관용구: 정적 `Instance`(Awake 등록, OnDestroy 해제), 참조 누락은 에러. `Singleton<T>`는 안 쓴다(§15). 새 화면도 이 관용구를 쓰라고 §15가 정했다.
- 시나리오의 적 대사(9 · 13 · 16 · 20)는 지금 `DialogStep`이다 — 전부 전투 대사 창으로 옮길 대상.
- 비블로킹 스텝은 이미 성립한다 — `IsFinished`가 `Enter` 직후 `true`면 러너가 같은 프레임에 다음 스텝(드릴)로 넘어간다(`SequenceRunner.Update`, 한 프레임 상한 `MaxStepsPerFrame`).

### 2-6. 시간
- 일시정지는 `Time.timeScale = 0`(§16). 대사 창이 일시정지 중에 멈춰야 하므로 **`Time.deltaTime`**(스케일 시간)을 쓴다. 튜토리얼 슬로우(`ArmSlowMo`)는 timeScale을 안 쓰므로 영향 없음.

## 3. 제약 요약
- 새 enum 값은 끝에(서수 직렬화). 새 스텝은 `SequenceSpace` 네임스페이스, 이름 변경 금지(`[SerializeReference]`).
- 위치 주인은 하나 — 낙하 동안은 `Cutscene` 모드여야 입력·무버가 끼지 않는다.
- 연출이 판정을 방해하면 안 된다 — 대사 창은 레인(하단 가운데)·회피 지점(우하단)·체력 바를 가리지 않는 오른쪽 중단.
- 적 일러스트 에셋은 아직 없다(오노 · 경호원).

## 4. 사무실 → 낙하 사운드 (2026-11-26 — 이어폰 · 워크맨 · 하드 컷)

### 4-1. 지금 상태
- **사무실 구역(시나리오 1~7)은 아직 없다** — `Seq_Tutorial`은 `TutorialCue`(PrewarmStage · PrepareStage) 다음 바로 `TimelineStep`(`TL_Tutorial_GarageDrop`)으로 시작한다. 씬에 `TapeMusic` · 워크맨 · 사무실 오브젝트 · `Cam_KiraOffice` · `Cam_Walkman`이 없다.
- **워크맨 모델** `Assets/06. Models/Props/Tutorial/Prop_Walkman/Prop_Walkman.fbx`는 Tripo 산출물로 **메시 하나 · 서브메시 하나**다(버튼·릴이 안 나뉨). 크기 1.00×0.79×0.27(임포트 단위 그대로 — 배치 때 스케일 필요).
- **누르는 애니메이션은 없다**(키라 손 클립 없음).

### 4-2. 소리를 다루는 기존 수단
- 시퀀스 스텝(`Steps/`)에 **오디오 스텝이 없다** — 음량 페이드 · 로우패스를 거는 수단이 없다. `SetActiveStep`으로 `Play On Awake` AudioSource를 켜는 것만 된다(즉시 재생).
- **AudioMixer가 프로젝트에 없다**(`.mixer` 0개, 외부 에셋 제외). 음량 채널은 `SoundManager.GetEffectiveVolume(VolumeChannel)`이고, `MusicPlayerBase`가 Music 채널 × `volumeScale` × `VolumeFactor`를 자기 AudioSource에 쓴다.
- Timeline Audio 트랙은 **자기 클립의 음량**만 다룬다 — 씬에 따로 도는 AudioSource(앰비언스)를 줄이지 못한다.
- 드릴(`PatternDrillStep`)은 `Time.time` 기준이다 — 테이프 곡과 동기화하지 않는다(시나리오 확정 "판정 박은 패턴 간격").
- **일시정지**(`PauseDirector`)는 `Time.timeScale = 0` + **`ChartPlayer`의 곡만** `Pause`한다. 따로 켠 AudioSource(테이프 곡 · 앰비언스)는 일시정지 중에도 계속 흐른다.
- 카메라 블렌드는 Brain Custom Blends(`TutorialCameraBlends.asset`)가 정한다 — 하드 컷은 그 표에 Cut 항목이 있어야 한다.
- 화면 흔들림: 착지에 쓰는 `LandImpulse` 시그널(Cinemachine Impulse)이 이미 있다(`TL_Tutorial_GarageDrop`).

### 4-3. 에셋 (생성 완료)
- 전투 전 곡: `Assets/10. Sounds/Music/Tutorial_PreBattle.ogg` — 99.8초, 루프 크로스페이드 200ms, −16 LUFS, Streaming. (audio-studio `Tutorial_OldTape_Grim_v2` — 처음엔 테이프 곡으로 만들었다가 사무실 곡으로 바뀌어 이름을 바꿨다)
- 워크맨 곡: `Assets/10. Sounds/Music/Tutorial_OldTape.ogg` — **120 BPM**, 118.0초(=236박, 박의 정수배 — `MusicPlayer.OnValidate` 경고 회피), 루프 크로스페이드 150ms, −16 LUFS, Streaming. (audio-studio `Tutorial_OldTape_RefB_ShamisenSurfRock_v1` — 1998~99 레퍼런스: 츠가루 샤미센(요시다 형제 『Ibuki』 1999) × 서프록 기타(호테이 『사무라이 픽션』 1998) × 관악 스탭(『카우보이 비밥』 1998))
  - ⚠ 생성 곡의 첫 박이 0초에 있는지는 확인 안 됨 — 판정과 무관(드릴은 패턴 간격)이라 루프 이음매만 귀로 확인한다.
- 번화가 앰비언스: `Assets/10. Sounds/Ambience/Tutorial_DowntownAmbience.ogg` — 28.5초, 루프 크로스페이드 1.5초, −24 LUFS, Streaming. (`Tutorial_DowntownCrowd_v1`)
- 「딸깍」 재생 버튼 SFX는 아직 없다.

## 5. 주차장 데크 구조 · 낙하 컷 타이밍 (2026-11-26)

### 5-1. 지금 데크 `Garage/Garage_Deck`
- Blender MCP 산출 FBX 하나(Plan B-4). 월드 범위 **x −10 ~ 10, z −17 ~ −8.9, 윗면 y 7(난간 8.2)** — 20×8m 슬래브 한 장을 기둥 8개가 받친 **"탁자"** 모양이다.
- **올라가는 길이 없다** — 경사로 · 계단 · 중간층(2F)이 없고 1층에서 바로 7m 위 옥상이다. 표지는 「2F」인데 높이는 층 둘 분량(일본 자주식 입체 주차장 층고 약 3~3.5m).
- 딸린 것: `UnderDeck`(데크 밑 형광등 · 배관, y 5.4~6.6), 데크 밑에 주차된 차 2대, 앞 가장자리 난간 틈(폭 2.4m, x≈0) — 키라가 뛰는 자리(0, 7, −10.2).
- 둘레: `Fence`(±22m), `NeonStreet`(뒤 · 옆 네온 건물, Blender `Tutorial_NeonStreet`), 무대 원(반경 8m, 원점)은 평면 — 데크는 원 밖이어야 한다(§13).
- 카메라 의존: `Cam_DropBack`(0.6, 7.3, −12.6 — 옥상 바닥 높이 로우앵글) · `Cam_FaxShoulder`(0.3, 9.0, −10.5) · `Cam_DropFall`(2.4, 0.7, 4.0). **옥상 높이 7 · 앞 가장자리 z −9 · 난간 틈 자리를 바꾸면 세 샷과 `Drop_Path`가 같이 틀어진다.**

### 5-2. 낙하 컷 (`TL_Tutorial_GarageDrop`, 9.183초)
- 트랙: Double Motion `Weapon_Deployment_Anim` 5.5–7.05 · `Falling` 6.9–8.167 · `FallToGround` 8.017–8.583 / Cameras `Cam_DropBack` 5.5–**7.674** · `Cam_DropFall` **7.674**–9.183 / Signal `LandImpulse` 8.017 / Activation `Double` · `Blade_Hand` 끝 9.183.
- `Drop_Path`(대역 루트 위치): 6.9 이륙(y 7, z −10.2) → 7.1 최고점(y 7.58) → 7.4 가장자리 높이(y 6.95, z −6.5) → **7.674 y≈4.8(데크 밑으로 다 가려짐) = 컷** → 8.0 y 0.29 → 8.1 착지(z −2).
- 즉 **몸이 가려지는 프레임에 바로 컷**이 넘어간다 — 뛰는 것을 본 뒤 빈 가장자리를 볼 틈이 없다.

## 6. 튜토리얼 적 교체 — 한냐 가면 야쿠자 (2026-11-26)

### 6-1. 지금 튜토리얼 적
- `EnemyDirector.rosterPool` = [`04. Datas/EnemyDefinitions/Stage1Enemy`] — 프리팹 `03. Prefabs/Stage1Enemy/Enemy_Stage1`(Tripo 괴물, 칼이 팔과 한 몸), **`deathSliceSets` 26개**(패턴 각도별로 구운 시체), `ambushAttacks` 2, 풀 4~12.
- `Enemy_Stage1` 구성: `Animator`(Humanoid, 컨트롤러는 `Enemy_Stage1`, 루트 모션 끔) · `EnemyView`(클립 자리 — 공격/사망 플레이스홀더, 상체 대기 `Samurai_Idle`·`Samurai_BlockIdle`, 이동 수치) · `HS_SwordTrailAnimationEvents` + 팔뚝의 `HS_SwordMeshTrail` · `SkinnedMeshRenderer` **하나**.
- `eliteDefinition`은 비어 있다. 오노(표적)는 따로 선 배우 `Actor_Ono`다 — 이번 교체 대상이 아니다.

### 6-2. 새 모델 (charakuru 산출, 임포트 완료)
- `Assets/06. Models/Tutorial/Enemy_HannyaYakuza/HannyaYakuza.fbx` — Humanoid 아바타 유효(본 54개 자동 매핑, 손가락 포함), 키 1.8m.
- 렌더러 **둘**: `Body`(34,318정점, 재질 4) · `HannyaMask`(16,950정점, 재질 1, head 본 100%). 텍스처 4K × 6.
- 머티리얼: `Materials/Mat_UpperBody·LowerBody·Head·Hair`, 가면 `Mat_HannyaMask_Red`(원본) · `Mat_HannyaMask_Blue`(붉은 픽셀 색조만 222°로 돌린 텍스처).
- 테스트 프리팹: `03. Prefabs/TutorialEnemy/Enemy_HannyaYakuza_Red/Blue` — 카타나(`Weapon_Katana_Enemy`)를 `hand.R/Socket_Katana_R` 밑에. `Samurai_Idle`에서 두 손으로 자루를 쥐는 것을 렌더로 확인.

### 6-3. 교체를 막는 제약
- **절단 굽기는 렌더러 하나만 자른다** — `MeshSliceBakerWindow`는 `SkinnedMeshRenderer` 중 **본이 가장 많은 것 하나**(몸)를 골라 굽는다. 가면(별도 렌더러) · 카타나(`MeshRenderer`)는 시체에 안 들어간다 → **베이면 가면이 사라진다.**
- **시체 조각의 머티리얼은 굽기 때 박힌다**(조각 프리팹의 `MeshRenderer.sharedMaterials`). 빨강으로 구운 세트를 파랑 적이 쓰면 **시체 가면이 빨갛게 바뀐다.**
- 각도별 세트가 26개라 색마다 따로 구우면 52개(조각 메시가 정점 5만 규모 — 에셋이 크다).
- 칼: 살아 있는 적의 자식이라 처치(시체 교체) 순간 같이 사라진다.

## 7. 대사 장면 · 화자별 타이핑 효과음 (2026-11-26)

### 7-1. 지금 대사 창 `DialogUI`
- `DialogStep` → `DialogUI.SetDialog(List<DialogData>)`. `DialogData` = `printTime`(한 줄 전체 출력 시간) · `name`(화자 이름 문자열) · `script` · `skipProgress`.
- 타자기는 코루틴 `PrintDialogScript` — 리치 텍스트 태그를 건너뛰며 **보이는 글자 하나씩** 붙이고 `WaitForSecondsRealtime(printTime / 글자 수)`로 기다린다(시간이 멈춘 화면에서도 흐른다). **글자마다 부르는 훅이 이 루프 하나**다.
- 효과음은 없다. 화자 정보는 `name` 문자열뿐이다(화자 에셋 · 초상화 없음).
- 소리 재생 수단: `SfxManager.Play(AudioClip, volume, pitch)`(Sfx 채널 음량을 따른다, AudioSource 풀). `SoundManager`는 `SfxTrigger`만 받는다.
- 전투 대사 창 `CombatBarkView`(오른쪽)는 타자기 없이 한 줄을 통째로 띄운다.
- 지금 `Seq_Tutorial`에 `DialogStep`은 0개다(F-7에서 조작 설명 대사를 뺐다).

### 7-2. 스토리 규칙과의 충돌 (`docs/StoryRevenge/Story_Revenge.md`, 확정 사항)
- **주인공은 게임 내내 대사가 없다**(§3 l.60 · §2 l.51 "말이 없는 주인공의 감정을 음악이 대신한다"). → "주인공이면 높은 음" 효과음은 키라 대사가 있어야 쓸 곳이 생긴다.
- **오가타는 튜토리얼 뒤 술집 장면 하나에만 나오고, 그 장면 대사는 「……문 닫는다.」 한 줄**(l.99 · l.199). 이후 목소리는 테이프 끝 한 번. → "중간중간 오가타와의 대사"는 이 규칙을 바꾼다.
- **진실은 간부의 입으로만, 내레이션 · 회상 컷 금지**(l.63). 표적 정보(오노)는 지금 팩스 한 장(이름 · 사진 · 사유 · 장소)으로만 온다.
