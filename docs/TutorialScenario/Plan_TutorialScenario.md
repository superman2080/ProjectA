# Plan — 튜토리얼 레벨 디자인 (주차장 진입 컷신 · 전투 대사 창)

근거: `Research_TutorialScenario.md` · `Scenario_Tutorial.md`. 피드백은 `>>>`로 남겨 주세요.
범위: **주차장 구역의 경로·컷신 · 전투 대사 창**. 적 배치(드릴 구성 · 스폰 위치)는 다음 단계다.

---

## A. 확정 (2026-11-25 피드백)

**A-1. 노천 주차장 + 위층 데크 하나.** 키라는 위층 데크 가장자리(높이 7m)에 서 있고, 오노 일행은 아래 1층 평면(= 무대 원)의 세단 옆에 있다. 건물은 **위층 데크 하나로 단순하게** 구성한다(다층 구조·경사로 없음).
- **1층 바닥 평면 · 텍스처 · 위층 데크는 Blender MCP로 만든다**(B-4). 기둥·배관·형광등·멈춤턱·세단은 기존 Tripo 에셋.
- 함께 바뀌는 것: 팩스 문면 「…駐車場 B2」 → 「…駐車場」(층 표기 삭제), 「B2」 페인트 글씨 → 「1F」.

**A-2. 오노는 연출용 배우.** 컷신~드릴 20까지 오노는 **연출용 배우**(사무실 키라와 같은 방식, Animator만)로 세단 옆에 둔다. 21에서 배우를 끄고 같은 자리에 적 오노를 세운다 — 이 교체는 다음 단계(적 배치)에서 `EnemyDirector` 스폰 위치를 보고 정한다.

**A-3. "위로 올라간다" = 감속 보간.** `Vector3.Slerp`는 원점 기준 호를 그려 UI 좌표에선 칸이 옆으로 휜다. **빠르게 출발해 부드럽게 멈추는 지수 감쇠**(`1 - exp(-k·dt)`)로 구현한다.

---

## B. 주차장 진입 — 경로와 컷

### B-1. 레벨 배치 (월드 좌표 — 무대 중심 = 원점, 씬 루트 `Garage`)

| 자리 | 좌표 | 내용 |
|---|---|---|
| 뛰어내리는 자리 | (0, 7, −10.2) | 위층 데크 앞 가장자리, 난간 틈(폭 2.4m) 바로 뒤. 플레이어 씬 배치 위치 |
| 착지점 | (0, 0, −2) | 무대 원 안 평면(`PlayerDropStep.landPosition`) |
| 오노 배우 `Actor_Ono` | (0.8, 0, 8.6) | 세단 앞. 모델은 임시로 `Stage1Enemy.fbx`(Animator만) |
| 오노 세단 `Sedan_Ono` | (0, 0, 12.5) | 뒷줄 가운데 칸(Tripo `Prop_SedanBlack` ×5) |
| 입체 주차장 `Garage_Deck` | (0, 7, −9) 기준, **x −13.4 ~ 17, z −9 ~ −28.5** (G) | 1F · **2F(y 3.5)** · 옥상(y 7). 기둥 12 · 보 · 난간+강관 · 안전 줄무늬 · 층별 주차선 · 앞 보 「2F」 표지(이제 2F 층 높이) · 옥상 바닥 「R」「徐行」 · 2F 바닥 「2F」 · **오른쪽 경사로 2단**(1F→2F · 2F→옥상) + 뒤 연결층(y 3.5) + 옥상 옆 연결층(y 7) · **왼쪽 앞 계단실 탑**(층마다 문 + 「非常口」) · 입구 차단기 · 발권기 · 「入口」「空」 |

- 무대 원 안은 평면(§13) — 데크·차·펜스는 전부 원 밖.
- 기존 골목(`Map/Alley` · `Map/RunBackdrop` · `Street_Lights` · `FillLight_Alley_*`)은 껐다(지우지 않음). `ArenaFloor`는 렌더러만 껐다(콜라이더 유지). `Cam_Call` · `Cam_Arrival`은 껐다(도입부에서 빠짐).
- 라이트: 데크 밑 형광등 6(차가운 흰색) · 데크 위 2 · 가로등 4(나트륨색). 무대의 `FillLight_Arena_*`는 그대로.

### B-2. 컷 순서 (시나리오 8을 대체) — ⚠ 구현은 E(Timeline + 대역)로 대체됐다. 컷 순서·시간은 그대로다

| # | 스텝 | 카메라 | 화면 |
|---|---|---|---|
| 0–1 | `Cue` PrewarmStage · PrepareStage ×3 | — | 경호원이 1층에 선다(무대는 재워 둔다) |
| 8-1 | `Cam` 2.5s | `Cam_DropBack` — 키라 **등 뒤 로우앵글**(데크 바닥 높이에서 올려다봄) | 데크 끝에 선 키라, 머리 위로 밤하늘 |
| 8-2 | `Act` HandFax 켬 · `Cam` 3.0s | `Cam_FaxShoulder` — **오른 어깨 위**에서 팩스를 내려다본다 | 「絶縁状」 · 사진 · 「大野」 · 「組の金 横領」 · 「…駐車場」 |
| 8-3 | `Act` HandFax 끔 · `Cam` 1.0s (`restoreOnExit` 끔) | `Cam_DropBack` 그대로 | 다시 등 뒤 로우앵글 — 이 샷이 점프까지 이어진다 |
| 8-4 | `PlayerDrop` | **뒤 샷 유지 → 발이 y 4.8 아래(데크 가장자리 밑으로 몸이 다 가려짐)에서 `Cam_DropFall`로 컷** | 뛰어내림(`Falling`) → 착지(`FallToGround`) · 임펄스 |
| 8-5 | `Bark` | `Cam_DropFall` | 경호원 「…누구냐.」 → 오노 「뭐, 뭐 해! 막아!」 (시퀀스는 안 기다린다) |
| — | `Cam` DropFall · DropBack 우선순위 −1 · `Cue` RunOff | 게임 카메라로 0.6초 블렌드 | 재워 둔 무대를 깨운다 |
| 9 → | 기존 드릴(다음 단계 — 적 배치에서 시나리오대로 다시 짠다) | | |

- 카메라 전환: `TutorialCameraBlends`(`04. Datas/Sequences/Tutorial/`)를 `CinemachineBrain.CustomBlends`에 걸었다 — 아무 샷 → DropBack · DropBack ↔ FaxShoulder · DropBack → DropFall은 **컷**, DropFall → 아무 샷은 0.6초.
- ⚠ 컷신 vcam 셋의 평소 우선순위는 **−1**이다 — 게임플레이 vcam(0)과 같으면 "가장 최근 활성"이 이겨 컷신이 끝나도 컷신 샷이 남는다.
- 팩스 `HandFax`: 월드 공간 Canvas(210×297mm, TMP 일본어 폰트) — 텍스처 없이 양식을 그린다. 플레이어 가슴 앞 허공에 고정(손 뼈에 붙이지 않음 — 읽는 자세 클립이 없어 손이 종이 자리에 안 온다). 샷에 손이 안 걸리게 잡았다.

### B-3. ~~신규 스텝 `PlayerDropStep`~~ — E로 대체되어 삭제됐다(아래는 기록)

`SequenceSpace`, `SequenceSystem/Steps/PlayerDropStep.cs`.

- 필드: `landPosition` · `facingYaw` · `hopHeight`(0.6m) · `gravity`(20) · `fallClip` · `landClip` · `impulseSlot` · **`cutCameraSlot` · `cutBelowY`(4.8) · `cutPriority`(16)** — 공중에서 발이 `cutBelowY` 아래로 내려가는 순간 넘겨받을 샷을 올린다(시퀀스가 직렬이라 "점프 도중 컷"을 스텝 안에서 한다).
- `Enter`: `PlayerMode.Cutscene`(무버 · 숫자키 차단) · 공중 시간 계산(수평 등속 + 수직 탄도) · `PlayOneShot(fallClip)`.
- `Tick`: 위치 대입 → 착지 프레임에 착지점 고정 · 방위 · `PlayOneShot(landClip)` · 임펄스.
- `IsFinished`: 착지 + `landClip` 길이. `Exit`: 공중이면 착지점에 세우고 모드 복원(`Stop` 경로는 러너가 `Exit`를 부른다 — 확인함. `OnDisable` 경로는 안 불러 씬 언로드 때만 Cutscene이 남는다, `ponytail:` 주석).
- 씬 뷰: 러너 선택 시 `landPosition` 핸들(`SequenceRunnerEditor`).

### B-4. 에셋 — Toon Suburban Pack → Tripo → Blender 순 (2026-11-25 피드백)

| 무엇 | 출처 |
|---|---|
| 주차된 차 6대 · 콘크리트 펜스 · 가로등 · 쓰레기 컨테이너 · 표지판 | **Toon Suburban Pack** |
| 오노 세단(검은 세단 — TSP엔 스포츠카뿐) · 바퀴 멈춤턱 · 형광등 · 천장 배관 | Tripo(1m 정규화라 실제 크기로 스케일: 세단 ×5, 멈춤턱 ×1.65, 형광등 ×1.22) |
| 위층 데크 `Garage_Deck` · 1층 바닥 `Garage_Ground`(TSP에 주차장 바닥 없음) · 카세트 `Prop_Cassette` | **Blender MCP** |

- 데크(일본풍 입체 주차장): 노출 콘크리트 슬래브 · 보 · 기둥(아래 2m 황흑 줄무늬) · 난간 벽 + 아연 강관 · 틈 양끝 줄무늬 · 녹색 「2F」 표지 · 바닥 「徐行」 「2F」 · 주차선.
- 바닥: 60×60m 아스팔트 · 주차선(뒷줄 · 양옆 · 데크 밑) · 「1F」 · 「止まれ」. 무대 원 안은 선 없이 평면.
- 텍스처: numpy로 **주기 노이즈**(이음매 없음)를 만들어 PNG로 저장 — `Garage_Concrete_D` · `Garage_Asphalt_D`(1024). UV는 월드 4m 박스 투영.
- 카세트: Tripo 결과(구멍·텍스처 매핑 오류)를 **폐기**하고 레퍼런스 이미지대로 다시 모델링 — 실제 치수 100.4×63.8×12mm, 눕힌 자세(라벨 면 위). 반투명 스모크 셸 · 흰 라벨(왼쪽 모서리 깎임) · 6톱니 허브 · 갈색 테이프(왼쪽 큼 · 오른쪽 작음) · 테이프 경로 · 하단 사다리꼴 · 헤드 구멍 4 · 압착 패드 · 나사 5 · 롤러 2. **텍스처 없이 머티리얼 6개**(UV 문제가 생길 자리가 없다).
- 머티리얼: `07. Materials/Props/Tutorial/`(URP/Lit, 셸은 Transparent). FBX 3개만 리맵했다 — `Tools/Story Props/Setup Materials`는 Props 전체(Tripo 포함)를 다시 임포트해서 쓰지 않았다.

---

## C. 전투 대사 창 `CombatBarkView`

### C-1. 보이는 것
- 화면 **오른쪽 중단**(앵커 오른쪽 가운데, 레인 · 회피 지점 · 체력 바와 안 겹친다). 칸 하나 = **일러스트(정사각) + 이름 + 대사 한두 줄**.
- 새 대사는 맨 아래 자리에 페이드인(0.15초). 그때 위에 있던 칸들이 한 칸씩 **위로 감속 이동**하며 알파가 준다:

  | 자리 | 알파 |
  |---|---|
  | 0 (최신) | 1.0 |
  | 1 | 0.55 |
  | 2 | 0.3 |
  | 넘침 | `fadeOutDuration`(0.25초) 페이드아웃 — 수명 만료와 같은 값 후 제거 |

- 각 칸은 표시 시간(`duration`, 기본 3초)이 지나면 스스로 0.25초 페이드아웃 → 제거, 남은 칸은 그대로(아래로 내려오지 않는다).
- **최소 체류 1초**: 새 대사가 와도 지금 최신 칸이 뜬 지 1초가 안 됐으면 새 대사는 **대기열**에서 기다렸다가 1초가 되는 순간 들어온다. 대기열이 여러 개면 1초 간격으로 차례로.
- 시간은 `Time.deltaTime`(일시정지에 같이 멈춘다).

### C-2. 코드
- `UI/CombatBarkView.cs` — `DialogUI`와 같은 관용구: 정적 `Instance`(Awake 등록 · OnDestroy 해제), 참조 누락은 에러. 칸 프리팹 하나(`CombatBarkEntry` — 자식 `Image` · `TMP` 둘 · `CanvasGroup`)를 최대 3개 미리 만들어 돌려 쓴다(풀 클래스 없이 배열).
  - API: `Show(BarkLine line)` 하나. `BarkLine` = `{ Sprite portrait; string speaker; string text; float duration; }`(직렬화 가능 struct, 같은 파일).
  - 칸을 반납할 때 알파 · 위치 · 텍스트를 되돌린다(공통 규칙).
  - 잔존물을 지울 `Clear()`는 공개만 해 두었다 — 지금 튜토리얼엔 재시작 경로가 없어 부르는 곳이 없다(드릴 실패는 같은 드릴을 다시 돌 뿐 대사 창을 안 건드린다). 재시작 경로가 생기면 거기서 부른다.
- `SequenceSystem/Steps/BarkStep.cs` — `List<BarkLine>`을 `CombatBarkView.Instance.Show`로 차례로 넘기고 **즉시 끝난다**(시퀀스가 안 기다린다 → 바로 다음 드릴). 대기·1초 간격은 뷰가 처리한다. `Instance`가 없으면 경고만 찍고 넘어간다.
- 오노 · 경호원 일러스트는 아직 없다 — 지금은 칸의 **어두운 일러스트 틀(`PortraitFrame`)만** 보인다(`portrait`가 비면 이미지가 꺼진다). 에셋이 오면 `BarkStep` 줄마다 `portrait`에 넣는다.
- 다른 스테이지 전투(`EnemyDirector` 이벤트로 대사 띄우기)는 이번 범위 밖 — `Show`가 공개라 나중에 붙이면 된다.

### C-3. 시나리오 대사 이관

| 시나리오 # | 지금 | 바꾼 뒤 |
|---|---|---|
| 9 | `D` 경호원 · 오노 | 8-5 `Bark` (두 줄, 1초 간격으로 쌓인다) |
| 13 | `D` 경호원 B | `Bark` — 14 드릴 직전 |
| 16 | `D` 경호원 C | `Bark` — 17 드릴 직전 |
| 20 | `D` 오노 + `Cam_Ono` 2.0s | `Cam_Ono` 2.0s 동안 `Bark`(카메라 샷 스텝 앞에 둔다) |
| 24 | `D` 오가타 | 그대로 `DialogStep`(전투가 아니다) |

---

## D. 단계

- [x] Step 1: `CombatBarkView` + 칸 프리팹 + `BarkLine` (C-1 · C-2). 튜토리얼 Canvas에 배치, 임시 일러스트.
- [x] Step 2: `BarkStep` (C-2).
- [x] Step 3: `PlayerDropStep` + 씬 뷰 핸들 (B-3). 러너 `Stop` 경로의 `Exit` 호출 확인.
- [x] Step 4: Blender MCP — `Garage_Ground` · `Garage_Deck` · `Prop_Cassette`(재제작) · 텍스처 · FBX/PNG 내보내기 (B-4).
- [x] Step 5: 주차장 배치 — Step 4 산출물 + 머티리얼, 기둥 · 세단 · 형광등 · 배관 · 멈춤턱 · 오노 배우, 플레이어를 `DropStart`에 (B-1). 기존 골목·도장 오브젝트는 끈다(지우지 않는다).
- [x] Step 6: vcam 셋(`Cam_DropBack` · `Cam_FaxShoulder` · `Cam_DropFall`) + Brain Custom Blends(컷) + `HandFax` 쿼드 + 착지 임펄스 (B-2).
- [x] Step 7: `Seq_Tutorial` 주차장 구간 재저작 — 8-1~8-5. **대사 이관(C-3)의 13 · 16 · 20은 드릴을 시나리오대로 다시 짜는 다음 단계(적 배치)로 넘긴다** — 지금 드릴은 옛 튜토리얼 것이라 붙일 자리가 없다.
- [x] Step 8: 문서 — `Scenario_Tutorial.md` 표 3·8·9·13·16·20 갱신(B2 → 1F 포함), `SequenceSystem/CLAUDE.md` §15에 `BarkStep`·`PlayerDropStep`·`CombatBarkView` 한 줄씩, `CLAUDE.md` 폴더 구조에 새 파일.
- [x] Step 9: QA(`game-qa-tester`) — 컷 순서 · 낙하 중 키 입력 무시 · 착지 후 첫 드릴 정상 · 대사 4개 연속(3칸 상한 · 1초 체류) · 일시정지 중 대사 정지. 결과 `QA_TutorialScenario.md`, BUG-05(머티리얼 리맵)까지 처리.

---

## E. 주차장 컷신을 Timeline + 대역 모델로 (2026-11-25 피드백 — B안)

> 피드백: 컷신 애니메이션이 전투 모델에 섞이면 데이터 관리가 힘들다 → **Timeline 전용 플레이어 모델(대역)과 전투 모델을 나눈다.**

### E-1. 왜 대역인가
- 전투 플레이어의 Animator는 `CharacterActionPlayer`가 자기 PlayableGraph로 몬다. Timeline Animation 트랙을 같은 Animator에 붙이면 그래프가 둘이 된다(B-3에서 Timeline을 피한 이유).
- **대역은 전투 컴포넌트가 하나도 없는 별개 오브젝트**라 Timeline이 유일한 주인이다. 컷신 클립·경로 데이터는 대역과 Timeline 에셋에만 남고 전투 프리팹(`PlayerAnimator`·`KeySlashSet`)은 안 건드린다.
- 에디터 Timeline 창에서 **스크럽 미리보기**가 된다(카메라·대역·팩스 전부).

### E-2. 대역 `Kira_CutsceneDouble` (씬 `Garage` 밑)
- 모델: `06. Models/Kira_Girl/Kira_Girl.vrm` 그대로 인스턴스(지금 씬 플레이어와 같은 모델 — 플레이어 오브젝트 이름은 옛 것이지만 VRM Kira다). 붙는 것: `Animator`(컨트롤러 없음 — Timeline이 몬다) · `Vrm10Instance`(스프링 본) · `VrmAutoBlink`. **전투·이동 컴포넌트는 안 붙인다.**
- 칼: 플레이어의 `WeaponHolder`가 쥔 칼·칼집 메시를 손·허리 뼈에 그대로 복제해 붙인다(정적 자식, 스크립트 없음).
- 계층: `Kira_CutsceneDouble`(빈 루트 — **위치 경로 전용 Animator**) > `Model`(VRM, 인간형 Animator — **클립 전용**). 위치 곡선과 인간형 클립이 서로의 루트를 덮어쓰지 않게 둘로 나눈다.
- 평소 꺼져 있다. Timeline Activation 트랙이 켠다.

### E-3. 진짜 플레이어 숨기기 · 넘겨주기 — `CutsceneDouble.cs` (새 컴포넌트, 대역 루트)
- `OnEnable`: 지정한 플레이어의 **렌더러만** 끈다(GameObject를 끄면 `OnDisable`이 이벤트 구독을 풀어 전투가 깨진다).
- `OnDisable`: 플레이어를 **대역의 위치·방위로 옮기고** 렌더러를 되켠다. 착지 클립 끝 자세 ≈ 서 있는 자세라 플레이어의 Idle로 바로 이어진다(어긋나면 착지 클립 끝을 조금 자른다).
- Activation 트랙의 Post-playback = **Inactive** → Timeline이 끝나면 꺼지며 넘겨준다. 중단(`Stop`)도 같은 경로라 BUG-02(공중 중단 시 잔존)가 없어진다.
- 필드: `player`(Transform) 하나. 렌더러 목록은 `OnEnable`에서 `GetComponentsInChildren<Renderer>`로 모은다(켜져 있던 것만 기억해 되켠다).

### E-4. Timeline `TL_Tutorial_GarageDrop` (`04. Datas/Timeline/`)

| 트랙 | 바인딩 | 내용 |
|---|---|---|
| Activation | `Kira_CutsceneDouble` | 전체 구간 켬 |
| Animation(위치) | 대역 루트 Animator | `Drop_Path.anim` — 데크 위 정지 → 살짝 뜸 → 탄도 낙하 → 착지점 (0, 0, −2), 방위 0. **스크립트로 지금 `PlayerDropStep`의 식(hop 0.6 · g 20)을 샘플링해 만든다** — 이후엔 Timeline에서 키를 직접 고친다 |
| Animation(클립) | 대역 `Model` | `Talking_Casual_Idle`(데크) → `Weapon_Deployment_Anim`(칼 뽑기) → `Falling` → `FallToGround` (E-6-2) |
| Activation | `HandFax` | 8-2 구간만 켬 |
| Cinemachine | `CinemachineBrain` | `Cam_DropBack` → `Cam_FaxShoulder` → `Cam_DropBack` → (몸이 데크 끝 아래로 사라지는 프레임) `Cam_DropFall`. 샷 사이는 겹치지 않게 = 컷 |
| Signal | `LandImpulse`(SignalReceiver) | 착지 프레임 → `CinemachineImpulseSource.GenerateImpulse` |

- 시간: 8-1 2.5s · 8-2 3.0s · 8-3 1.0s · 낙하 ≈1.26s · 착지 클립 길이 — 지금과 같다.
- `PlayableDirector`는 씬 오브젝트 `Director_GarageDrop`(Play On Awake 끔), 바인딩은 director가 든다.

### E-5. 시퀀스 · 모드
- `Seq_Tutorial` 2~10번(샷 · HandFax · PlayerDrop · 샷 내리기)을 **`TimelineStep` 하나**로 바꾼다 → `Cue`×2 → **Timeline** → `Bark` → `Cue RunOff` → 드릴.
- **`TimelineStep`에 `cutsceneMode`(bool) 추가** — 켜면 재생 동안 `PlayerMode.Cutscene`, `Exit`에서 이전 모드로(지금 `PlayerDropStep`과 같은 방식). 튜토리얼 시퀀스가 `Keep`이라 이게 없으면 팩스 컷 중 숫자키가 헛손질 베기를 낸다(QA 의견) — 이번에 같이 해결된다.
- Timeline이 끝나면 Brain이 게임 카메라로 돌아간다. 블렌드는 `TutorialCameraBlends`에서 **`Cam_DropFall` → 아무 샷 0.6s 한 줄만 남긴다**(나머지 컷 항목은 Timeline이 대신한다). 컷신 vcam 우선순위 −1은 그대로 둔다(Timeline 밖에서 안 이기게).

### E-6. 지우는 것
- `PlayerDropStep.cs` · `SequenceRunnerEditor`의 착지점 핸들 · §15의 `PlayerDropStep` 줄. ⚠ **시퀀스에서 스텝을 먼저 뺀 뒤** 클래스를 지운다(`[SerializeReference]` 누락 방지). 다른 사용처 없음.
- 슬롯 `CamDropBack` · `CamFaxShoulder` · `CamDropFall` · `HandFax` · `LandImpulse` → `DirectorGarageDrop` 하나로.

### E-6-1. 구현하며 바뀐 것
- **카메라 복귀 0.6s 블렌드는 Timeline 안에서 한다** — 마지막 샷(`Cam_DropFall`)을 0.6s 늘리고 ease-out 0.6s(대역 · 경로도 0.6s 연장, 착지 클립은 Hold). Timeline 오버라이드가 풀릴 때는 Brain 블렌드가 안 걸려 컷이 되기 때문이다. 총 길이 8.78s, 컷 시각 7.27s(발 y 4.8), 착지 7.62s.
- `Cam_DropFall`의 추적·조준 대상 = **대역 `Model`**(진짜 플레이어는 숨은 채 데크 위에 있다).
- 넘겨주기 기준 `handOffPoint` = 대역 `Model`(인간형 클립 루트 모션 때문에 루트와 ~0.12m 어긋난다).
- **`TimelineStep` 버그 수정** — 씬 첫 프레임에 `Play()`하면 그 프레임엔 `state`가 Playing이 아니라 스텝이 즉시 끝났다(옛 `started` 플래그는 같은 프레임 `Tick`에서 켜져 무효). `Play()`한 프레임의 상태 폴링을 버린다(`enterFrame`).
- **착지 신호에서 플레이어를 미리 옮긴다**(QA BUG-06) — 게임 카메라가 플레이어를 따라가므로, 끝 블렌드 전에 숨은 플레이어를 착지점으로 옮겨 둔다(`LandImpulse` SignalReceiver → `CutsceneDouble.MovePlayerHere`). 보이게 하는 것은 여전히 Timeline 끝.
- 경로 클립의 `removeStartOffset`을 끈다(켜져 있으면 경로가 시작점 기준 상대 좌표가 된다).

### E-6-2. 대기 자세 · 칼 뽑기 (2026-11-25 피드백)
> 피드백: 뒤에 서 있을 때 꼿꼿이 서 있는 애니메이션으로, 컷 전환 후 칼을 뽑고 점프.

- **대기 = `Dialogue_Anims/Talking_Casual_Idle`**(0~5.5s, 등 뒤 · 팩스 샷). 후보 8개(StandIdle · SamuraiAnimsetPro Idle · CombatGirls Idle · Talking 4종 · StandIdle_Break)를 대역에 샘플링해 비교 — 팔을 내린 채 가장 곧게 서고 3.3s 내내 자세가 안 흐트러진다.
- **칼 뽑기 = `SamuraiAnimsetPro/Weapon_Deployment_Anim`**(5.5~7.05s). 5.5s 컷(팩스 → 등 뒤)과 같은 프레임에 블렌드 없이 넘어간다(자세가 튀어도 컷에 가려진다). 점프는 6.9s(뽑기 끝 0.15s와 블렌드).
- **칼은 처음엔 칼집 안이다** — 대역 칼집을 납도 자리(`hips/WeaponSocket_WaistSheathed`, 플레이어 것과 같은 로컬 자세)로 옮기고 칼집 안(`SheathedBladeSocket`)에 칼 사본 `Blade_Sheathed`를 둔다. 손 칼은 `Blade_Hand`. Activation 트랙 둘이 **5.60s**(뽑기 클립 0.10s — 손 소켓과 칼집 속 칼의 거리가 2.9cm로 가장 가까운 프레임)에 바꾼다.
- 시간이 0.4s 밀렸다: 컷 7.67s · 착지 8.02s · 총 9.18s.
- 한계: 뽑는 도중(5.7~5.9s) 칼이 손 소켓 기준이라 칼집을 따라 미끄러져 나오지 않고 손 방향으로 돈다(등 뒤 샷이라 거의 안 보인다). 뽑은 뒤 낮은 자세에서 칼집이 허리 옆으로 튀어나와 보인다. 신경 쓰이면 칼집 쪽 뽑기 구간을 굽는다(`WeaponHolder` Release 표와 같은 방식).

### E-7. 범위 밖
- 팩스를 손에 쥐는 것(읽는 자세 클립이 없다 — 지금처럼 가슴 앞 고정). 클립이 생기면 대역 손 뼈에 붙이면 된다.
- 다른 스테이지 도입 컷신 — 같은 틀(대역 + Timeline + `TimelineStep`)을 쓰면 된다.

### E-8. 단계
- [x] Step 10: `CutsceneDouble.cs` + 대역 `Kira_CutsceneDouble` 배치(모델 · 칼 복제 · 계층) (E-2 · E-3).
- [x] Step 11: `Drop_Path.anim` 생성(스크립트 샘플링) + `TL_Tutorial_GarageDrop` 트랙 6개 + `Director_GarageDrop` 바인딩 (E-4).
- [x] Step 12: `TimelineStep.cutsceneMode` + `Seq_Tutorial` 2~10 → TimelineStep 교체 + 슬롯 정리 + 블렌드 정리 (E-5).
- [x] Step 13: `PlayerDropStep` · 핸들 제거, 문서(§15 · 루트 CLAUDE.md 폴더 구조 · B-2/B-3에 "E로 대체" 표시) (E-6).
- [x] Step 14: QA — 컷 순서 · 사라지는 프레임 컷 · 착지 뒤 플레이어 위치/방위 일치 · 넘겨주기 순간 튐 · 컷신 내내 숫자키 무시 · 첫 드릴 정상. 결과 `QA_TutorialScenario.md` E절, BUG-06 수정.

---

## F. 사무실 → 낙하 — 이어폰 · 워크맨 · 하드 컷 (2026-11-26 피드백)

근거: `Research_TutorialScenario.md` §4. 시나리오 4~8의 **소리와 컷 흐름**을 정한다.

### F-1. 흐름 (시나리오 4~8 대체)

| # | 화면 | 소리 | 스텝 |
|---|---|---|---|
| 1~3 | (기존 시나리오 그대로) | 창밖 번화가 앰비언스 + **전투 전 곡**(`Tutorial_PreBattle`, 건조·비장)이 **같이** 흐른다(1에서 둘 다 켬) | `Act` OfficeAmbience 켬 · `Act` OfficeScore 켬 |
| 4 | `Cam_KiraOffice` — 키라가 종이를 넣고 오른쪽 귀에 이어폰 | 둘 다 **1.2초 동안 먹먹해지며 줄어든다**(로우패스 22000 → 600Hz, 음량 → 0) | `AudioFade` OfficeScore(→0, 1.2s, 로우패스 600, 안 기다림) · `AudioFade` OfficeAmbience(같은 값, 기다림) |
| 5 | `Cam_Walkman` — 워크맨 클로즈업. 손은 화면 밖(또는 가장자리에 멈춘 채). 키캡 「1–9」 | 무음 | `Cam` · `Act` KeyCap_Any 켬 · `WI` anyNode ×1 |
| 6 | 누르는 순간 화면이 2~3프레임 툭 튄다 | 「딸깍」 + **테이프 곡 즉시 시작(페이드 없음)** | `Act` KeyCap_Any 끔 · `TL` `TL_WalkmanPress`(0.5s) |
| 7 | ~~`F` Out~~ **삭제** | — | — |
| 8 | **하드 컷**으로 `TL_Tutorial_GarageDrop` 첫 샷 | 곡이 끊기지 않고 이어진다 | `TL` `TL_Tutorial_GarageDrop`(기존) |

- 누르는 동작은 **플레이어의 키 입력이 대신한다** — 손을 안 보여 주고, 「딸깍」 · 화면 튐 · 곡 첫 음을 같은 프레임에 겹친다. 이어폰도 애니메이션 없이 **먹먹해지는 소리**로 보인다.
- `PrewarmStage` · `PrepareStage(3)` 큐는 **5 앞(사무실 구역)**으로 옮긴다 — 지금은 낙하 Timeline 바로 앞이라 하드 컷 사이에 끼면 안 된다(카메라가 사무실에 있어 주차장 적이 안 보인다).

### F-2. 새 스텝 `AudioFadeStep` (`SequenceSystem/Steps/`, `SequenceSpace`)
- 필드: `[SequenceSlot] sourceSlot`(AudioSource가 붙은 오브젝트) · `targetVolume` · `duration` · `lowPassCutoff`(0이면 로우패스 안 건드림) · `waitForEnd` · `stopAtZero`(음량 0에 닿으면 `Stop`).
- 시작 음량에서 `targetVolume`까지 선형, 로우패스는 같은 진행도로 22000Hz → `lowPassCutoff`(지수 보간 — 귀에 고르게 들린다). `AudioLowPassFilter`는 없으면 붙인다.
- 시간은 `Time.deltaTime`(일시정지에 같이 멈춘다, §2-6과 같은 규율).
- `waitForEnd` 끄면 `Enter` 직후 끝나고 페이드는 러너 `Update`가 아니라 **대상 오브젝트에 붙는 작은 구동 컴포넌트**가 이어 간다 — 시퀀스가 다음 스텝으로 가도 페이드가 끊기지 않게. ⚠ 이 구동 컴포넌트는 끝나면 스스로 지운다.
- 러너 `Stop` 경로: 진행 중이면 목표값으로 즉시 맞추고 끝낸다.
- **대상에 `MusicPlayer`가 있으면 `audioSource.volume` 대신 `MusicPlayer.FadeFactor`를 움직인다** — `MusicPlayerBase`가 음량의 주인이라 직접 쓰면 채널 변경 때 되돌아간다(`VolumeFactor` 주석). `MusicPlayer`에 `FadeFactor`(0~1, 기본 1, 대입 시 `ApplyMusicVolume`) + `VolumeFactor => FadeFactor` 오버라이드를 더한다(`ChartPlayer.fadeFactor`와 같은 모양).

### F-3. 새 씬 오브젝트 · 에셋
- `OfficeAmbience` — AudioSource(`Tutorial_DowntownAmbience.ogg`, Loop, Play On Awake, 2D, volume 0.6) + `AudioLowPassFilter`(22000). 평소 꺼짐. 환경음이라 BGM 채널에 안 묶는다 — `AudioFadeStep`이 `audioSource.volume`을 직접 쓴다.
- `OfficeScore` — **전투 전 곡**(2026-11-26 확정): AudioSource(`Assets/10. Sounds/Music/Tutorial_PreBattle.ogg` — 앞서 만든 비장한 곡 v2, 이름만 바꿈, Loop, 2D) + `MusicPlayer`(`playOnStart` 켬, `bpm` 85). 평소 꺼짐. 4에서 `AudioFade`로 0까지 줄이고 끝나면 `Stop`.
- `TapeMusic` — **워크맨 곡 = 새로 생성**(2026-11-26 확정, 샤미센 × 서프록 `RefB_v1` → `Assets/10. Sounds/Music/Tutorial_OldTape.ogg`, Research §4-3). AudioSource(Loop, 2D) + `MusicPlayer`(`playOnStart` 켬, `bpm` 120). 평소 꺼짐 — 켜지는 순간 재생. 22에서 끈다(시나리오 그대로).
- 두 곡 모두 **BGM(Music 채널)으로 관리**한다. 곡마다 음량은 `MusicPlayer.volumeScale` 하나로 맞춘다 — **초깃값 1, 사용자가 들어 보고 정한다.**
  - `MusicPlayer.Current`(정적, 마지막에 켜진 것)를 이 둘이 번갈아 차지하지만, 그것을 읽는 `ExploreCombatDirector`는 튜토리얼 씬에 없다 — 무해.
- `TL_WalkmanPress`(`04. Datas/Timeline/`, 0.5s): Audio 트랙 「딸깍」(0.0) · Activation 트랙 `TapeMusic`(0.0~끝, Post-playback **Active**) · Signal `LandImpulse` 재사용(0.0, 약하게 — 별도 Impulse Source `WalkmanImpulse` 0.15 세기).
- 「딸깍」 SFX — audio-studio로 생성(카세트 재생 버튼, 0.3초, 건조).
- 워크맨 — `Prop_Walkman` **Blender MCP로 재제작**(2026-11-26, Tripo 산출물 폐기 — 같은 경로 덮어씀). Tripo S2 지시대로: 실제 크기 112×80×28mm, 건메탈 몸체 · 투명 창(안에 `Prop_Cassette` 그대로) · 윗면 버튼 5개(무광 검정) · 오른쪽 옆면 이어폰 잭. 피벗 바닥 중심, 창은 Unity +Z.
  - 자식: `Walkman_Body` · `Walkman_Glass` · `Walkman_Cassette` · `Walkman_Buttons`(4개) · **`Walkman_PlayButton`(따로 — 나중에 눌리는 연출용)**.
  - 머티리얼: `M_Walkman_Body` · `M_Walkman_Button` · `M_Walkman_Glass`(반투명 — Unity에서 URP Transparent로 바꿔야 한다) · `M_Walkman_Metal` · 카세트 6종.
  - 연출용 키라 앞 책상 위(또는 손 옆)에 둔다.
  - 릴은 돌리지 않는다 — **화면 튐 + 소리만으로 끝낸다**(2026-11-26 확정).
  - 카세트 `Prop_Cassette`(Blender 재제작, 실제 크기 10×6cm)는 술집 인서트(23-④ · 24)용이라 이 절에서 안 쓴다.
- `TutorialCameraBlends.asset`: `Cam_Walkman → Cam_DropBack` = **Cut**.

### F-3-1. 사무실 구석 세트 (2026-11-26 확정 — 기존 Tripo 에셋으로)
- 프롭은 **전부 있다**(`06. Models/Props/Tutorial/`, Tripo H1~H5 · S1). 씬에는 아직 안 놓였다. Tripo 산출물은 최장변 약 1m로 정규화돼 있어 **실제 치수로 스케일**한다:

  | 프롭 | 임포트 크기 | 목표(최장변) |
  |---|---|---|
  | `Prop_OfficeDesk` | 0.98×0.58×0.57 | 1.2m |
  | `Prop_OfficeChair` | 0.66×0.65×0.98 | 0.95m(높이) |
  | `Prop_FilingCabinet` | 0.36×0.46×0.98 | 1.3m(높이) |
  | `Prop_BlindWindow` | 0.97×0.10×0.79 | 1.4m |
  | `Prop_FluorescentLight` | 0.98×0.11×0.17 | 1.2m |
  | `Prop_FaxMachine` | 0.98×0.62×1.00 | 0.35m |

- 자리: 씬 루트 `Office`, 주차장 무대에서 멀리(예: `(0, 0, -60)`) — 카메라가 서로 안 비친다. 벽 두 면 + 바닥은 프리미티브(Assets_Tripo "Tripo로 만들지 않는 것"과 같은 규율). 형광등 하나(Point/Spot Light 하나), 블라인드 창 뒤 네온 빛(앰비언스 소리의 출처).
- 연출용 키라 `Kira_OfficeActor` — `Kira_Girl` 모델 사본(전투 컴포넌트 없음, 시나리오 확정). Idle 자세 고정(종이 접기 · 이어폰 클립은 없다 — 4는 Idle로 대신, 시나리오 표 그대로).
- 카메라 둘: `Cam_KiraOffice`(키라 허리 위 측면) · `Cam_Walkman`(워크맨 클로즈업). 시나리오 1~3의 `Cam_FaxClose` · `Cam_FaxInsert`는 이 절에서 같이 놓되 팩스 종이(텍스처)는 범위 밖.
- 범위 밖: 팩스 종이 문면 · 종이 나오는 애니메이션 · 새벽 조명(26) · `TL_Burn`(29).

### F-4. 일시정지 때 곡도 멈춘다 (2026-11-26 확정)
- 지금 `PauseDirector`는 `ChartPlayer` 곡만 멈춘다(Research §4-2) → 튜토리얼 곡이 일시정지 중에도 흐른다.
- `PauseDirector.Pause`: 지금 재생 중인 `MusicPlayer`를 전부 찾아(`FindObjectsByType`, 일시정지 때 한 번) `SongSource.Pause()`하고 목록에 든다. `Resume`: 그 목록만 `UnPause`하고 비운다. 멈춘 적 없는 것은 안 건드린다(꺼져 있던 곡이 살아나지 않게).
  - 탐색 씬 BGM(`MusicPlayer`)도 같은 규칙으로 일시정지에 멈춘다 — 의도한 변화다.
  - 포기(`abandon`)로 씬을 떠나면 목록은 씬과 같이 버려진다.
- ponytail: `OfficeAmbience`(일반 AudioSource)는 안 멈춘다 — 사무실 구간에만 흐르고 4에서 꺼진다. 사무실 일시정지가 문제되면 같은 목록에 넣는다.

### F-6. 구현하며 바뀐 것 (2026-11-26)
- **`TapeMusic`은 새로 만들지 않고 기존 `Manager/TutorialMusic`(AudioSource + `MusicPlayer`, 옛 곡 `Citadel`)을 이름만 바꿔 재사용했다** — `Rift.RiftController.musicSource`가 이것을 참조하고 있어 참조를 살렸다. 평소 꺼짐, `TL_WalkmanPress`의 Activation 트랙이 켠다(Post-playback Active).
- **튜토리얼 씬에는 `PauseDirector`가 없다** — F-4의 일시정지 변경은 `PauseDirector`가 있는 씬(전투 · 탐색 리그)에서만 효과가 있다. 튜토리얼에 일시정지를 넣는 것은 이 절 범위 밖(확인 필요).
- `AudioFadeDriver`는 끝나면 스스로 지우지 않고 **꺼진다**(`enabled = false`) — 다음 페이드가 같은 컴포넌트를 다시 켠다.
- 사무실 카메라 넷은 `Camera/OfficeCams` 아래에 모았다. 샷은 `CameraShotStep` 우선순위 15 → 16 → 17 → 18(`restoreOnExit` 끔)로 쌓고, **낙하 Timeline 직전에 `OfficeCams`를 통째로 끈다**(같은 프레임 — Timeline의 Cinemachine 트랙이 Brain의 LateUpdate 전에 덮으므로 컷 사이에 게임 카메라가 안 끼고, 끝난 뒤 사무실 카메라가 게임 카메라를 이기지도 않는다). 블렌드는 `TutorialCameraBlends`에 Any → 사무실 샷 넷 Cut + `Cam_Walkman → Cam_DropBack` Cut.
- 연출용 키라 `Office/Kira_OfficeActor`는 `Garage/Kira_CutsceneDouble/Model`의 사본 — 손 칼(`Blade_Hand`) 끔 · 칼집 속 칼(`Blade_Sheathed`) 켬, 컨트롤러 `Talking_Casual_Idle`(E-6-2에서 고른 대기 자세).
- 워크맨은 책상 위에 **창이 위로 오게 눕혔다**(버튼이 카메라 쪽). `M_Walkman_Glass`는 반사가 카세트를 가려 스페큘러를 껐다(Smoothness 0.3, 알파 0.15).
- 화면 튐: `Office/WalkmanImpulse`(착지 임펄스 정의 복사, 0.12초 · 세기 0.06) + `Cam_Walkman`에 Impulse Listener. 시그널은 `LandImpulse.signal`을 재사용하고 수신기는 `Director_WalkmanPress`에만 있다(주차장 착지 소스는 안 울린다).
- `KeyCap_Any` UI는 아직 없어 스텝에서 뺐다(키캡 UI는 별도 작업).
- `Tutorial_PreBattle`(85 BPM, 99.8초)은 박의 정수배가 아니라 `MusicPlayer.OnValidate`가 경고한다 — 이 곡은 박 질의에 안 쓰여 무해.
- 「딸깍」 SFX: `Assets/10. Sounds/VFX/Walkman_PlayClick.wav`(audio-studio 후보 v3, 0.25초 mono).

### F-7. 글 안내 정리 · BUG-07 (2026-11-26 피드백)
- **원칙: 조작 안내는 글이 아니라 아이콘·간접 정보로 한다. 콤보 같은 특수 시스템만 글로, 그것도 오른쪽 전투 대사 창(`BarkStep`)에 적 대사처럼 띄운다.**
- `Seq_Tutorial`에서 뺀 것: 캡션 「링이 점 크기가 될 때 누른다」 · 「반투명한 길이 그을 순서다」 · 「저쪽이 휘두를 땐 같은 순서로 받아낸다」 · 「구석에 표식이 뜨면 Space로 피한다」, 카시마 대사 5개(옛 스토리 + 조작 설명).
- 연타(특수 시스템)만 남겼다 — `BarkStep` 「아무 숫자키나 빠르게 연타」(화자 없음, 3초) + 레인 가운데 강조 링(`HighlightStep` Point5, 캡션 없음).
- 씬의 옛 노드 자리 `PatternHandler/Point_1~9`(UI Image만, 참조 0)를 지웠다.
- ⚠ 방어 · 회피는 이제 글 안내가 없다 — 키캡 UI(`KeyCapPrompt` · Space 키캡, 시나리오 표)가 그 자리를 채울 다음 작업이다.
- BUG-07(시작 0.1초 주차장 노출): 시퀀스 맨 앞에 `CameraShot` CamFaxClose(0초, 복원 안 함)를 넣어 첫 프레임부터 사무실 샷이 이기게 했다.

### F-5. 단계
- [x] Step 15: `AudioFadeStep` + 구동 컴포넌트 + `MusicPlayer.FadeFactor` (F-2). §15 `SequenceSystem/CLAUDE.md`에 한 줄.
- [x] Step 15-1: `PauseDirector` — 재생 중인 `MusicPlayer` 일시정지/재개 (F-4).
- [x] Step 16: 사무실 구석 세트 — 프롭 6종 스케일 배치 · 벽/바닥 · 조명 · `Kira_OfficeActor` · `Prop_Walkman` · 카메라 넷 (F-3-1).
- [x] Step 17: 「딸깍」 SFX 생성 · `OfficeAmbience` · `OfficeScore` · `TapeMusic` 오브젝트 (F-3).
- [x] Step 18: `TL_WalkmanPress` + `WalkmanImpulse` + 블렌드 Cut (F-3).
- [x] Step 18-1: `Seq_Tutorial` 앞부분 재저작 — 사무실 페이드 인 · 앰비언스 켬 → 샷 1~4 → `AudioFade` → 워크맨 샷 · `WI` → `TL_WalkmanPress` → `TL_Tutorial_GarageDrop`, `PrewarmStage`·`PrepareStage` 이동 (F-1).
- [x] Step 19: 문서 — `Scenario_Tutorial.md` 1 · 4~8 갱신.
- [x] Step 20: QA — 앰비언스 · 전투 전 곡이 같이 먹먹해짐 · 누름과 워크맨 곡 시작이 같은 프레임 · 하드 컷 · 곡이 낙하 내내 이어짐 · 22에서 곡 멈춤 · 키 입력 전 무음 · 드릴 중 일시정지에 곡 멈춤/재개 · 설정 Music 볼륨 변경이 두 곡에 반영.

---

## G. 주차장 데크를 쓸 수 있는 건물로 · 낙하 뒤 0.5초 (2026-11-26 피드백)

근거: `Research_TutorialScenario.md` §5.

### G-1. 데크 구조 — 일본 자주식 입체 주차장(1F + 2F + 옥상)
**고정하는 것**(카메라 · 낙하 경로가 기댄다): 옥상 높이 **y 7**, 앞 가장자리 **z −9**, 난간 틈(x≈0, 폭 2.4m), 데크가 무대 원(반경 8m) 밖.

| 부분 | 내용 |
|---|---|
| 층 | **2F 슬래브 y 3.5**를 새로 넣는다 → 1F(지면) · 2F(3.5) · 옥상(7). 표지: 2F 층에 「2F」, 옥상에 「R」/「屋上」(지금의 「2F」 표지는 옥상이라 틀렸다) |
| 크기 | 폭 x −10 ~ 10 그대로, **깊이를 z −9 ~ −25로 늘린다**(8m → 16m — 한 층에 차 두 줄 + 통로). 뒤 `Fence`(z −20) · `NeonStreet`와 겹치면 펜스를 뒤로 민다 |
| 경사로 | **오른쪽 바깥(x 10 ~ 13.5)에 직선 경사로 2단** — 1F→2F, 2F→옥상. 각 3.5m를 길이 16m로(경사 약 22% → 실제 상한 17%를 맞추려면 반층씩 꺾는 **스킵 플로어**는 과하다 — 게임 화면에서 차가 오르내리지 않으므로 16m 직선으로 둔다). 난간 · 「↑2F」「↑R」 노면 화살표 |
| 계단실 | **왼쪽 앞 모서리(x −10 ~ −7, z −12 ~ −9) 바깥에 콘크리트 계단실 탑** — 층마다 문 + 녹색 「非常口」 표지, 옥상 출입구 펜트하우스(키라가 옥상에 온 길) |
| 입구 | 1F 경사로 앞에 차단기 · 발권기 · 「入口」 「満/空」 간판(전광 — 「空」 켜짐) |
| 층마다 | 2F 슬래브 밑 형광등 줄(지금 `UnderDeck`과 같은 방식) · 2F 둘레 난간 벽 + 강관 · 기둥 줄무늬 · 2F에 주차된 차 2~3대(Toon Suburban Pack 재사용) |

- 제작: 지금처럼 **Blender MCP로 `Garage_Deck` FBX를 다시 만들어 같은 경로에 덮어쓴다**(씬 참조 유지). 텍스처는 기존 `Garage_Concrete_D`를 그대로 쓴다.
- `UnderDeck`(조명 · 배관)은 2F·옥상 사이(y 6.x)에 그대로 두고, 2F 밑(y 3.2 부근)에 한 벌 더.
- ⚠ 무대 원 안은 평면 · 경사로 · 계단은 원 밖(§13) — 오른쪽 경사로 x 10 ~ 13.5는 원(반경 8) 밖이다.

- 배치 확정(2026-11-26): 깊이 16m · 경사로 오른쪽 · 계단실 왼쪽 앞.

### G-2. 낙하 뒤 0.5초 — 빈 가장자리를 보여 주고 컷
- **해석**: 키라가 뛰어 데크 밑으로 사라진 뒤(7.674) 바로 컷하지 않고, **빈 옥상 가장자리를 0.5초 보여 준 다음** `Cam_DropFall`로 넘어간다.
- `TL_Tutorial_GarageDrop`에 **7.674 자리에 0.5초를 끼운다**:
  - `Cam_DropBack` 끝 7.674 → **8.174**, `Cam_DropFall` 시작 → 8.174.
  - 7.674 이후에 시작하는 것을 전부 +0.5: `FallToGround` 8.517 · `LandImpulse` 8.517 · 끝나는 클립(`Double` · `Blade_Hand` · `Cam_DropFall` · `Drop_Path`) 9.683. `Falling` 끝 8.667(클립 2초 안이다).
  - `Drop_Path`: 7.674 이후 키를 +0.5 밀고, 7.674 ~ 8.174는 **그 자리(y≈4.8)에 멈춘다** — 화면에 안 보이는 동안 공중에 세워 두는 편집 속임수. 컷 뒤 `Cam_DropFall`에서는 지금과 똑같이 떨어져 착지한다.
- 시퀀스는 Timeline이 끝날 때까지 기다리므로 다른 수정은 없다.

- 해석 확정(2026-11-26): 사라진 뒤 0.5초 빈 화면.

### G-4. 구현하며 바뀐 것 (2026-11-26)
- 데크는 새로 짓지 않고 **기존 FBX의 앞부분(앞 기둥 줄 · 앞 보와 「2F」 표지 · 난간 틈 · 옥상 앞 절반)을 그대로 살리고** 뒤 한 줄만 잘라 늘렸다 — 낙하 컷 세 샷이 그대로 유지된다. 옥상 난간은 오른쪽(경사로 연결층, z −12.3 ~ −9.8)과 왼쪽(계단실 문, z −11.4 ~ −10.2)을 불리언으로 뚫었다. 옥상 바닥의 「2F」 글자는 지우고 「R」을 칠했다.
- 표지 글자는 Blender 텍스트(Yu Gothic Bold)를 메시로 굽고 `Garage_PaintWhite`. 새 머티리얼 `Garage_SignRed`(「空」, 발광) — FBX 리맵 추가.
- 경사 실측: 1F→2F 16m에 3.5m(약 22%), 2F→옥상 12.5m에 3.5m(약 28%) — 게임 화면에서 차가 오르내리지 않아 실제 상한(17%)은 맞추지 않았다.
- Unity: 2F 뒤 절반 조명 6 · 1F(2F 슬래브 밑) 조명 12 + 형광등 프롭, 「空」 빨간 점광원, 데크 밑 차 2대를 z −14.5 → −13.4(새 가운데 기둥 줄 회피), 2F에 차 2대(`Car2F_A` · `Car2F_B`).
- 소스: `ArtSource/Tutorial_GarageDeck.blend`. 이전 FBX · Timeline · `Drop_Path` 백업은 작업 세션 scratchpad.
- ⚠ 작업 중 Blender가 한 번 강제 종료됐다(되돌리기 호출 뒤) — 다시 켜진 Blender는 빈 파일이었다. 직전 자동 저장(`%TEMP%/52028_autosave.blend`)을 scratchpad에 복사해 두었다(네온 거리 · 카타나 · 워크맨 · 원래 데크 씬 포함).

- QA(Step 25) BUG-08·09(2F 차가 난간 · 뒤 기둥에 파고듦): TSP 차는 길이 5.9m라 4.6m 칸에 안 들어간다 → `Car2F_A`는 앞 끝을 난간 0.1m 앞, `Car2F_B`는 뒤 끝을 뒤 기둥 줄 0.1m 앞 · 가운데 기둥 사이로 옮겼다(렌더러 바운드로 확인).

### G-3. 단계
- [x] Step 21: Blender MCP — `Garage_Deck` 재제작(2F 슬래브 · 깊이 16m · 경사로 2단 · 계단실 탑 · 입구 · 표지), 같은 경로 FBX (G-1).
- [x] Step 22: Unity 배치 — 펜스 · 2F 조명 · 2F 차 · 입구 간판, 카메라 셋에서 새 구조가 어색하게 걸리는지 렌더로 확인 (G-1).
- [x] Step 23: `TL_Tutorial_GarageDrop` 0.5초 끼우기 + `Drop_Path` 멈춤 구간 (G-2).
- [x] Step 24: 문서 — Plan B-1 표 · `Scenario_Tutorial.md` 8행.
- [x] Step 25: QA — 컷 순서 · 빈 가장자리 0.5초 · 착지 임펄스 시각 · 넘겨주기 위치 · 새 구조가 세 샷에 걸리는 모습 · 무대 원 평면.

---

## H. 튜토리얼 적을 한냐 가면 야쿠자로 (2026-11-26 피드백)

근거: `Research_TutorialScenario.md` §6.

### H-0. 적을 씬에 미리 배치한다 (2026-11-26 피드백)
- 지금은 `TutorialCue PrepareStage(n)`가 풀에서 꺼내 **무대 원 둘레에 무작위 자리**로 세운다(화면에 걸리면 밖에서 걸어 들어오거나 균열 등장). 드릴의 상대는 `TakeNearestTarget` — 플레이어에게 **가장 가까운 적**이다.
- 바꾸는 것: **적이 설 자리를 씬에 저작하고, 튜토리얼 시작(사무실 구간, 화면 밖)에 그 자리에 전원을 세운다.** 낙하 컷신부터 경호원들이 오노 주위에 서 있고, 등장 연출(걸어 들어오기 · 균열)이 없다. 드릴은 그 순간 플레이어에게 가장 가까운 적을 상대한다 → 착지점에서 가까운 자리부터 **대략** 그 순서로 싸운다(플레이어가 교전마다 움직여 정확한 순서는 런타임이 정한다).
- 방식 둘:
  - **(a) 자리 마커(권장)** — `Garage/EnemySpots/Spot_1…N`(빈 Transform, 위치 · 방향). `EnemyDirector.PlaceAtSpots(spots)`가 각 자리에 **풀에서 꺼낸 적**을 정확히 그 자세로 세운다(등장 연출 없음, 배회 없음 — 그 자리에 선다). 처치 · 시체 · 회수는 지금 경로 그대로. 씬 뷰에서는 마커마다 **적 모델 미리보기 기즈모**(메시 와이어)를 그려 자리를 보며 옮길 수 있다. 코드: `PlaceAtSpots` + 기즈모 + `TutorialCue`에 `PlaceAtSpots` 액션 하나.
  - **(b) 실제 적 인스턴스를 씬에 둔다** — 프리팹 인스턴스를 직접 놓고 `EnemyDirector`가 시작 때 넘겨받는다. 편집 화면은 가장 직관적이지만, 풀이 만든 적이 아니라 **풀 반납 · 회수 · 프리웜 경로에 예외**가 생긴다(풀 표식이 없는 적을 반납하는 경로) — 고칠 곳이 넓다.
- 지금 시퀀스의 `PrepareStage(3)`과 드릴 사이 `PrepareStage(1/2)`(보충)는 **시작 때 한 번 전원 배치**로 바뀐다. 튜토리얼 적 수 = 드릴의 처치 수(시나리오: 경호원 A~E + 다수 교전 2 = 대략 7, 시퀀스에서 세어 확정) + 기습 1.
- 오노(`Actor_Ono`)는 지금처럼 따로 선 배우다.

>>> (a) 자리 마커 / (b) 실제 인스턴스 중 고른다. 권장 (a).

### H-1. 가면을 몸 렌더러에 합친다 (절단에 가면이 남게)
- 에디터 스크립트로 `Body` + `HannyaMask`를 **SkinnedMesh 하나**로 합친 메시 에셋 `HannyaYakuza_Combined`(서브메시 5 = 몸 4 + 가면 1, 가면 정점은 몸의 `head` 본 100%)을 만든다. FBX는 그대로 둔다(재임포트해도 안 깨진다).
- 프리팹은 이 메시 하나를 쓴다 → 굽기가 가면까지 자른다(가면 절단면도 생긴다).
- 텍스처는 임포트 상한 2048로 낮춘다(4K × 6은 메모리 과다 — 화면에서 적이 그렇게 크지 않다).

### H-2. 적 프리팹 `Enemy_HannyaYakuza`
- `Enemy_Stage1`과 같은 구성 — `Animator`(같은 컨트롤러, 새 아바타, 루트 모션 끔) · `EnemyView`(직렬화 값 전부 복사) · `HS_SwordTrailAnimationEvents`. 칼 트레일(`HS_SwordMeshTrail`)은 **카타나 칼날**에 붙인다.
- 카타나는 `Socket_Katana_R` 자식(지금 테스트 프리팹과 같은 자세).

### H-3. 빨강/파랑 — 정의 둘, 시체 세트는 하나
- 굽기는 **빨강 한 벌(26세트)**만 한다.
- `EnemyDefinition`에 **머티리얼 바꿔치기 목록**(`materialSwaps`: 원본 → 대체, 기본 비어 있음)을 더한다. `EnemyDirector`가 그 정의의 적을 풀에서 만들 때 살아 있는 렌더러에, **시체를 꺼낼 때 조각 렌더러에** 같은 목록을 적용한다(`sharedMaterials` 교체 — 반납 때 원래대로, §10 풀 규칙).
- 정의: `TutorialHannya_Red`(목록 비움) · `TutorialHannya_Blue`(`Mat_HannyaMask_Red` → `_Blue`). 둘 다 같은 프리팹 · 같은 `deathSliceSets`.
- 튜토리얼 `EnemyDirector.rosterPool` = [Red, Blue].

- 색 확정(2026-11-26): **무작위** — `rosterPool` 기본 규칙에 맡긴다(코드 0). 단 H-0의 자리 배치를 쓰면 자리마다 무작위로 뽑는다.

### H-4. 시체 굽기 (26세트)
- `Pattern Studio › 메시 절단 › 패턴 감사` — `스캔` → 전부 `굽기 필요` → 일괄 굽기, 대상 프리팹 `Enemy_HannyaYakuza`. 산출 `04. Datas/Slice/TutorialHannya/`.
- 굽기 포즈 = 각 패턴의 사망 클립 임팩트 프레임(§11-3) — 기존 Stage1Enemy와 같은 절차.

### H-5. 칼은 처치 때 어떻게 되는가
- 확정(2026-11-26): **처치 순간 칼만 바닥에 떨어뜨린다.**
- `EnemyView`에 선택 필드 `droppedWeapon`(Transform, 비우면 지금처럼 같이 사라짐). **절단 순간(`burstTime`, 임팩트)** 에 칼을 월드로 떼어 **닫힌 식**으로 떨어뜨린다 — 처치 순간 칼의 속도(직전 프레임 위치 차) + 중력 + 약한 회전, 바닥(y 0)에 닿으면 눕혀 멈춘다. 물리(Rigidbody) 없음(§11과 같은 규율).
- 바닥의 칼은 **시체가 사라질 때 같이 사라진다**(시체 디졸브 · 회수 시점, `EnemyDirector.Recycle`). 풀 반납(`ResetState`)에서 부모 · 로컬 자세를 원래대로 되돌린다(§10 — 안 그러면 다음 대여가 칼 없이 나온다).
- 칼 트레일은 떨어지는 동안 끈다.

### H-7. 구현하며 바뀐 것 (2026-11-26)
- 배치(a) — 새 큐 액션을 만들지 않았다. `TutorialDirector.enemySpots`(씬 `Garage/EnemySpots/Spot_1~9`)가 연결돼 있으면 기존 `PrepareStage` 큐가 `EnemyDirector.PlaceAtSpots`를 탄다(예산 = 자리 수). 자리 수 9 = 드릴 처치 합(다수 교전 2 포함). 자리는 착지점(0, 0, −2)에서 오노 쪽으로 가까운 순, 방향은 착지점을 본다.
- 프리팹 · 합친 메시는 메뉴 `Tools/Tutorial Enemy/Build Hannya Yakuza`(`Enemy/Editor/TutorialEnemyBuilder.cs`)가 만든다 — 텍스처 2048 · 가면 합치기(`HannyaYakuza_Combined`, 서브메시 5) · `Enemy_Stage1`의 애니메이터 컨트롤러 · `EnemyView` 값 복사 · 카타나 + 트레일 · `droppedWeapon`. 모델을 다시 받으면 메뉴 한 번.
- 시체 세트는 **12개**(Stage1Enemy의 패턴 세트 14개와 같은 패턴 목록 — 콤보 세트 12개는 튜토리얼에 콤보가 없어 뺐다). `Pattern(7, 4, 1)`은 이 모델에서 유도 평면이 몸을 빗나가 실패(그 패턴은 ImpactTime이 트림 밖이라는 기존 경고가 있다), `PatternChain(4)`는 그 이름의 패턴 에셋이 없다. 매칭은 가장 가까운 각도라 12개로 덮인다.
- ⚠ 감사 탭의 `스캔`은 **쓰지 않았다** — 프로젝트 전 패턴의 칼 평면을 새 모델 기준으로 다시 기입해 기존 적 매칭이 흔들린다. 대신 평면 유도 + `BakeForPlanes`를 직접 불렀다.
- ⚠ 세트 하나가 약 8.4MB(정점 5.8만 — 옛 적 1.5MB의 5.6배), 12개 ≈ 99MB. 줄이려면 모델 폴리곤을 낮춰 다시 굽는다.
- 정의: `04. Datas/EnemyDefinitions/TutorialHannya_Red`(바꿔치기 없음) · `TutorialHannya_Blue`(`Mat_HannyaMask_Red → _Blue`), 프리웜 각 5(같은 프리팹 풀 10), 기습 클립 등 나머지는 Stage1Enemy 값 복사.
- 처음 만든 테스트 프리팹 `Enemy_HannyaYakuza_Red/Blue`는 지웠다(정의 둘 + 프리팹 하나로 대체).

- QA(Step 32) 결과 반영:
  - BUG-11(떨어진 칼이 바닥에 1.7cm 박힘): 고정 여유(2cm)가 코등이 반지름보다 작았다 → 눕는 동안 렌더러 바운드의 최저점을 바닥 위로 올린다(`WeaponDrop.LowestPoint`).
  - BUG-10(상대 순서 ≠ 자리 번호): 상대는 **그 순간 플레이어에게 가장 가까운 적**이라(`TakeNearestTarget` — 플레이어는 교전마다 움직인다) 자리 번호와 정확히 같지 않다. 의도대로 두고 H-0의 "자리 순서 = 상대 순서"를 "대략 가까운 자리부터"로 고친다 — 특정 경호원을 특정 드릴에 묶는 저작은 이 경로에 없다.
  - 쉬는 적이 교전 통로에 걸리면 비켜 선다(`KeepOutOfDuelLane`이 고정 자리에도 걸린다, 0.1~2.4m) — 플레이어가 그들을 관통하지 않게 하는 기존 규칙이라 그대로 둔다. 통로가 비면 자리로 돌아간다.

### H-6. 단계
- [x] Step 25-1: 적 자리 배치(H-0 결정안) — 마커/인스턴스 · `EnemyDirector` 배치 경로 · 시퀀스의 `PrepareStage` 교체 · 씬 뷰 미리보기.
- [x] Step 26: 텍스처 상한 2048 · `HannyaYakuza_Combined` 메시 생성 스크립트(에디터 메뉴 한 줄) (H-1).
- [x] Step 27: `Enemy_HannyaYakuza` 프리팹 — 컨트롤러 · `EnemyView` 복사 · 카타나 + 트레일 (H-2).
- [x] Step 27-1: `EnemyView.droppedWeapon` — 절단 순간 칼 떨어뜨리기 · 시체와 함께 사라짐 · 반납 복원 (H-5).
- [x] Step 28: `EnemyDefinition.materialSwaps` + `EnemyDirector` 적용/복원(살아 있는 적 · 시체 조각) + 유닛테스트 없음(연출) (H-3).
- [x] Step 29: 시체 26세트 굽기 (H-4).
- [x] Step 30: 정의 Red/Blue · 튜토리얼 `rosterPool` 교체 (H-3).
- [x] Step 31: 문서 — `Enemy/CLAUDE.md`(materialSwaps 한 줄) · 시나리오 적 표기.
- [x] Step 32: QA — 드릴마다 적 등장 · 공격/막기/피격/사망 모션 · 베였을 때 가면까지 갈라짐 · 파랑 시체 가면이 파랑 · 풀 반납 뒤 색이 안 섞임 · 칼 트레일 · 처치 때 칼이 떨어져 바닥에 눕고 시체와 함께 사라짐 · 재대여 적이 칼을 쥠 · 낙하 컷신부터 적이 자리에 서 있음 · 드릴 상대 순서.

---

## I. 대사 장면 · 화자별 타이핑 효과음 (2026-11-26 피드백)

근거: `Research_TutorialScenario.md` §7.

### I-1. 타이핑 효과음 (스토리 결정과 무관하게 진행 가능)
- 장르 레퍼런스: Undertale의 캐릭터별 대화음, Katana ZERO의 글자마다 나는 음 — **소리를 베끼지 않고** 방식(글자마다 짧은 음, 화자마다 음색 · 음높이)만 가져온다.
- **화자 목소리 에셋 `DialogVoice`**(SO, `UI/`): 짧은 음 클립 1~3개(번갈아/무작위), 기본 음높이, 음높이 흔들림(±), 몇 글자마다 한 번(기본 2 — 매 글자는 시끄럽다), 음량, 공백 · 문장부호에서는 안 낸다.
- **화자 → 목소리 표 `DialogVoiceTable`**(SO, 화자 이름 문자열 → `DialogVoice`, 기본값 하나). `DialogData.name`을 그대로 키로 쓴다 → **이미 저작한 대사가 고칠 곳 없이 소리를 얻는다.** 한 줄만 다르게 하고 싶으면 `DialogData`에 선택 필드 `voiceOverride`(비우면 표).
- 재생: `DialogUI.PrintDialogScript`의 글자 루프에서 `SfxManager.Play(clip, volume, pitch)` — Sfx 채널 음량을 따른다. 넘김(스킵)으로 전문이 한 번에 찰 때는 소리 없음.
- 소리 제작: audio-studio로 짧은 음(40~80ms) 두세 벌 — **맑은 음**(높은 목소리용) · **둔한 음**(낮은 목소리용) · **목탁/건조한 음**(특정 인물용). 음높이는 표에서:

  | 화자 | 음색 | 음높이 | 메모 |
  |---|---|---|---|
  | 키라 | 맑은 음 | 1.35 | 높고 짧게 — 대사가 생길 때만(I-2) |
  | 오가타 | 건조한 음 | 0.6 | 느리게(3글자마다), 흔들림 적게 |
  | 오노(표적) | 둔한 음 | 0.95 | 흔들림 크게 — 초조함 |
  | 경호원 · 조직원(남자) | 둔한 음 | 0.75 | 기본값 |
  | 그 밖(기본) | 둔한 음 | 0.85 | 표에 없는 이름 |

- **전투 대사 창(`CombatBarkView`)에도 타자기를 단다**(2026-11-26 확정) — 한 글자씩(`charsPerSecond`, TMP `maxVisibleCharacters`) + 같은 목소리 표의 음. 판정 박을 흐리지 않게 음량 배율을 낮춘다(`blipVolumeScale`).
- **가이드 대사는 예외**(`BarkLine.guide`) — 한 번에 다 뜨고 소리가 없다(예: 연타 안내).
- 소리는 audio-studio 대신 **합성**(사인/삼각파 + 짧은 감쇠, 40~60ms, `Assets/10. Sounds/VFX/Dialog/`) — 생성 모델은 이 길이에서 깨끗한 음을 못 낸다. 재현 스크립트는 문서에 둔다.

### I-2. 대사 장면 — ⚠ 스토리 규칙을 바꾸는지 먼저 정한다
- **결정(2026-11-26): 표적 정보는 지금처럼 팩스로. 대사 장면은 보류 — 효과음부터.** 아래 질문은 대사 장면을 다시 열 때 답한다.
요청(중간중간 오가타와의 대사 · 표적 정보 대사 · 주인공 높은 목소리)은 스토리 확정 사항 셋과 부딪힌다(Research §7-2).

>>> 1. **주인공 대사** — (a) 규칙 유지: 키라는 끝까지 말이 없다(키라 목소리는 만들어 두되 안 쓴다) (b) 규칙 변경: 키라에게 짧은 대사를 준다(어느 정도까지인지 — 단답만? 일반 대화?).
>>> 2. **오가타 대사** — (a) 규칙 유지: 오가타는 술집 장면 하나(대사를 그 장면 안에서 늘리는 것은 가능 — 지금 한 줄) (b) 규칙 변경: 임무 중에도 오가타가 나온다 — 어떤 수단으로? 예: 사무실 전화 · 삐삐 뒤 공중전화 · 워크맨 테이프에 녹음된 말(테이프 끝 목소리 반전이 약해진다).
>>> 3. **표적 정보 대사** — 누가 말하는가? (a) 조직 사무실의 연락책(새 인물, 남자 — 팩스와 함께 전화로 표적을 알려 준다) (b) 오가타 (c) 대사 없이 지금처럼 팩스 문면만.
>>> 4. **튜토리얼 안 위치** — 후보: ① 사무실 팩스 직후(표적 정보) ② 주차장 낙하 전 옥상(표적을 내려다보며) ③ 술집(오가타) ④ 드릴 사이(오노 · 경호원 — 지금은 전투 대사 창). 어디에 대사 장면을 둘지 골라 달라.

- 정해지면: 대사 원문은 `script-direction-writer`로 인물 성향 · 그 시점까지의 서사에서 파생해 쓰고(시나리오 문서에 넣는다), 스토리 규칙을 바꾸는 항목은 `Story_Revenge.md`의 확정 사항을 같이 고친다.

- 구현(2026-11-26): `UI/DialogVoice.cs` · `UI/DialogVoiceTable.cs` · `DialogUI`(글자 루프에서 `OnCharacter`) · `CombatBarkView`(TMP `maxVisibleCharacters` 타자기 30자/초, 음량 ×0.5, `BarkLine.guide`) · `CombatBarkEntry.Text`(반납 때 `maxVisibleCharacters` 복원).
  - 에셋: `04. Datas/Dialog/Voice_Kira`(맑은 음 1.35) · `Voice_Ogata`(건조한 음 0.6, 3글자마다) · `Voice_Ono`(둔한 음 0.95, 흔들림 0.15) · `Voice_Guard`(둔한 음 0.75) · `Voice_Default`(0.85) · `DialogVoiceTable`(키라 · 오가타 · 오노 · 경호원 → 각 목소리, 나머지 기본).
  - 소리: `10. Sounds/VFX/Dialog/Blip_Clear · Blip_Soft · Blip_Dry`(합성, 재현 `docs/TutorialScenario/DialogBlipSynth.py`).
  - 배선: `Tutorial`(대사 창 · 전투 대사 창) · `Explore_Stage1` · `Explore_GizmoTest`(대사 창). 연타 안내 바크 = 가이드.

### I-3. 단계 (I-2 결정 뒤 확정)
- [x] Step 33: `DialogVoice` · `DialogVoiceTable` + `DialogUI` 글자 훅 + `CombatBarkView` 타자기 · 음 · `BarkLine.guide` (I-1).
- [x] Step 34: 대화음 세 벌 합성 · 목소리 4 + 기본 · 표 저작 · 튜토리얼 씬 배선 · 연타 안내 바크를 가이드로 (I-1).
- [ ] Step 35: 대사 장면 — **보류**(I-2).
- [x] Step 36: QA — 글자마다 소리 · 화자별 음높이 · 스킵 시 무음 · Sfx 음량 반영 · 일시정지(시간 멈춤) 중 타자기.

---

## J. 팩스 — 방향 · 종이 분리 · 종이가 나오는 컷 (2026-11-26 피드백)

### J-0. 한 것 (바로 고침)
- **방향**: `Office/Prop_FaxMachine`이 뒤를 보고 있었다(모델 앞면 = FBX −Y → Unity +Z, 카메라는 −Z 쪽). y 180도로 돌렸다.
- **종이 분리**: Tripo 모델에 종이 두 장이 붙어 있었다 — 뒤 급지대에 꽂힌 종이(16면) · 앞 출력 트레이에 말려 나온 종이(32면). 둘 다 따로 떨어진 메시 조각이라 Blender MCP로 그 조각만 지우고 같은 경로로 다시 내보냈다(메시 이름 유지 → 씬 참조 그대로). 트레이 텍스처의 옅은 종이 그림자는 원본 그대로. 원본 FBX 백업은 작업 scratchpad.

### J-1. 종이 `Office/FaxPaper`
- 주차장 `HandFax`(월드 공간 Canvas 210×297mm — 머리글 「受信 11.12.27 23:41」 · 「絶 縁 状」 · 사진 · 「大野」 · 「組の金 横領」 · 「場所 …駐車場」 · 「黒塚組 本部」)를 **복제**한다 — 같은 팩스라 두 장면의 문면이 어긋나지 않는다(문면을 고치면 둘 다 고친다 — 나중에 프리팹으로 묶을 후보).
- 시작 자세: 팩스 몸통 안(출력구 뒤) — 몸통에 가려 안 보인다.

### J-2. 나오는 움직임 — Timeline `TL_FaxPrint`(약 3초)
- 0.0 삐삐 진동 두 번(시나리오 1) → 0.6 팩스 수신음(짧은 연결음) → 1.2~3.0 인쇄 모터 소리와 함께 **종이가 앞 출력구에서 비스듬히 위로 밀려 나와**(출력구 각도 그대로) 끝까지 나온 뒤 트레이에 눕는다. 등속 — 인쇄 속도로 읽히게.
- 트랙: Activation(`FaxPaper`) · Animation(`FaxPaper` 위치·회전 키) · Audio(삐삐 · 수신음 · 인쇄음 — audio-studio로 생성).

>>> "종이 올라오게"를 **앞 출력구에서 비스듬히 위로 밀려 나와 트레이에 눕는 것**(실제 팩스 수신 방식)으로 읽었다. 뒤쪽 급지대에서 위로 솟아오르는 뜻이면 적어 달라.

### J-3. 카메라 · 시퀀스
- `Cam_FaxClose`(팩스 정면) 동안 `TL_FaxPrint` → 컷 → `Cam_FaxInsert`를 **트레이 위 종이를 내려다보는 자리**로 옮겨 3.5초(문면을 읽는 샷, 시나리오 3).
- `Seq_Tutorial` 앞부분: `Shot CamFaxClose 3s` → `Shot CamFaxClose 0s` + `TL TL_FaxPrint` + `Shot CamFaxInsert 3.5s`. 슬롯 `DirectorFaxPrint` 하나 추가.

- 구현(2026-11-26):
  - `Office/FaxPaper` = `HandFax` 복제(월드 Canvas 210×297, 스케일 0.001) + 자식 `Mask`(`RectMask2D`, 위쪽 가장자리 = 출력구, 아래로 40 더 연장) + `Mask/Paper`. 루트는 출력구(사무실 로컬 −0.261, 0.777, 0.732)에 놓고, **다 나왔을 때 끝이 책상에 닿는 기울기**(출력구 높이 0.057m ÷ 노출 길이 0.337m)로 눕혔다. 문면 위쪽(머리글)이 팩스 쪽 — Insert 샷에서 바로 읽힌다.
  - 움직임은 Timeline Animation 트랙이 아니라 `UI/FaxPaperFeed.cs`(켜질 때부터 `duration` 2.0초 등속, `endY` −40 = 출력구 밖으로 4cm 더) — Animation 트랙은 재생이 끝나면 값을 되돌려 종이가 빨려 들어갈 수 있다.
  - `TL_FaxPrint`(4.2초): 삐삐 0.0 · 팩스 수신음+인쇄음 0.9(한 클립 3초) · Activation `FaxPaper` 1.6~4.2(Post-playback Active). 소리는 audio-studio(`Tutorial_PagerBuzz` · `Tutorial_FaxReceive`, 후보 v1). 계획의 소리 3종은 수신음과 인쇄음을 한 클립으로 합쳐 2종.
  - `Cam_FaxInsert`는 다 나온 종이 한가운데 위 0.5m에서 내려다본다(위쪽 = 팩스 쪽, FOV 38).
  - `Seq_Tutorial` 6번 `Shot CamFaxClose 3s` → `Timeline TL_FaxPrint`(슬롯 `DirectorFaxPrint`). 팩스 정면 샷은 0번 스텝부터 살아 있다.

### J-4. 단계
- [x] Step 37: 팩스 방향 · 종이 두 장 제거(J-0).
- [x] Step 38: `FaxPaper`(HandFax 복제) · 시작 자세 (J-1).
- [x] Step 39: 소리 3종 생성 · `TL_FaxPrint` + `Director_FaxPrint` (J-2).
- [x] Step 40: `Cam_FaxInsert` 재배치 · 시퀀스 재저작 · 시나리오 1~3 갱신 (J-3).
- [x] Step 41: QA — 종이가 몸통 밖으로 새지 않음(시작 · 끝) · 등속 · 소리 시각 · 문면 가독(Insert 샷) · 컷 순서.

---

## K. 팩스 종이를 보고 · 손으로 집는다 — IK (2026-11-26 피드백)

### K-0. 지금 상태 (조사)
- 연출용 키라 `Office/Kira_OfficeActor`(VRM 사본, Humanoid) — 컨트롤러는 외부 에셋 `Dialogue_Anims/…/Talking_Casual_Idle.controller`(대기 한 클립, **IK Pass 꺼짐**). 프로젝트에 IK 코드는 없다(`OnAnimatorIK` 0개). Animation Rigging 패키지는 없다 → 추가해서 쓴다(K-1).
- 자리: 키라 (0.3, 0, 0.05) +Z를 봄, 팩스 출력구 (−0.26, 0.78, 0.73), 다 나온 종이의 끝(책상 쪽) 약 (−0.26, 0.72, 0.40) — **키라의 왼쪽 앞**.
- 지금 컷 순서: 팩스 정면 + `TL_FaxPrint`(종이 나옴, 키라 안 보임) → `Cam_FaxInsert` 3.5초(트레이 위 종이를 내려다봄) → `Cam_KiraOffice` 0.8초 → 이어폰 페이드.

### K-1. Animation Rigging으로 시선 · 손 (2026-11-26 사용자 결정: Animation Rigging 사용)
- 패키지 `com.unity.animation.rigging`(Unity 공식 레지스트리) 추가. 배우에 `RigBuilder` + 자식 `Rig_Office`:
  - **시선**: `MultiAimConstraint` 셋 — 가슴(0.15) · 목(0.35) · 머리(0.6), 목표 `LookTarget`. 눈은 VRM `Vrm10Instance` LookAt 대상을 같은 `LookTarget`으로.
  - **왼손**: `TwoBoneIKConstraint`(위팔 · 아래팔 · 손), 목표 `HandTarget`, 팔꿈치 힌트 `HandHint`(바깥 아래).
  - **종이 붙이기**: 집는 순간 종이 루트를 왼손 뼈 밑으로 옮긴다(월드 자세 유지) — 제약 하나 더 두는 것보다 단순.
- 무게(`Rig.weight` · 제약별 `weight`)와 목표 위치는 **작은 컴포넌트 `OfficeActorRig`**가 Signal을 받아 0.3초 보간한다(`LookAt` · `Reach` · `Grab` · `Lift` · `ResetPose`). Timeline Animation 트랙으로 무게를 키하지 않는 이유: 배우 Animator에 트랙을 걸면 대기 컨트롤러와 주인이 둘이 된다(§15 대역 원칙과 같은 이유).
- 애니메이터 설정은 건드리지 않는다(Animation Rigging은 IK Pass가 필요 없다) — `AC_OfficeActor` 복사본 불필요.
- Mecanim IK(`OnAnimatorIK`)와는 **병용하지 않는다** — 같은 뼈를 두 단계에서 덮어 결과를 예측하기 어렵다. 시선 · 손 모두 Rigging 하나로.
- ⚠ 구현 첫 단계에서 확인: VRM10 `ControlRig`/스프링 본이 Rigging 결과를 덮지 않는지(VRM은 `LateUpdate`, Rigging은 애니메이션 단계라 순서상 괜찮을 것으로 본다 — 확인 필요).

### K-2. 컷 · Timeline (2026-11-26 결정: 문면은 (a), 집어 든 순간 문서 UI)
- `TL_FaxPrint` 안: 0.9초(수신음)에 `LookAt(팩스 출력구)` Signal — 키라는 화면 밖이지만 다음 샷에서 이미 팩스를 보고 있게.
- 순서: 팩스 정면 + `TL_FaxPrint` → **`Cam_FaxInsert`(트레이 위 문면, 지금 그대로)** → `Cam_KiraOffice` + **새 Timeline `TL_TakePaper`(약 1.6초)** — 0.0 시선이 종이로 · 0.2 `Reach`(0.6초) · 0.8 `Grab` · 0.8~1.3 `Lift` · 1.3 끝(들어 올린 자세 유지).
- `Cam_KiraOffice`는 손과 종이가 다 들어오게 조금 넓힌다(가슴 위 측면, 왼쪽에서).
- 들어 올린 순간 → 문서 UI(K-3) → 찢기 → 이어폰 페이드(I-1, 지금 그대로).

### K-3. 문서 UI — `DocumentView` (`UI/`)
- 화면 가운데 문서 한 장(스크린 공간 Canvas, 정렬은 대사 창 위). **지금은 이미지 한 장만**(`Sprite`) — 표적 정보 문면은 이미지에 그려 둔다. 첫 이미지: 사무실 `FaxPaper` 월드 Canvas 문면(絶縁状 · 사진 · 大野 · 組の金 横領 · 駐車場)을 PNG로 떠서 `06. Sprites/Document/Doc_Tutorial_Ono.png` — 팩스 문면과 어긋나지 않는다. 나중에 사용자 그림으로 갈아끼운다.
- 등장: 아래에서 살짝 올라오며 페이드 인(0.25초). 오른쪽 아래에 **다음 아이콘**(화살표, 글자 없음 — 안내는 아이콘 규칙) — 등장이 끝나면 숨쉬듯 깜빡인다.
- **다음 입력 = 아무 숫자키**(워크맨 누르기와 같다 — `WaitInputStep` Node · anyNode). 입력 경로는 `PatternHandler` 하나 그대로, `DocumentView`는 입력을 모른다.
- **찢기**(`Tear()`): 문서를 세로 가운데의 **들쭉날쭉한 선**으로 반을 가른다 — 같은 이미지 둘을 stencil `Mask` 반쪽(톱니 가장자리 스프라이트, 코드로 생성해 에셋으로 저장)으로 가린 조각 둘(`KeyLaneCutPiece`와 같은 방식). 0.12초 동안 양쪽으로 몇 px 당겨지며 떨리고(찢어지는 저항) → 좌우로 벌어지며 반대 방향으로 기울고 아래로 떨어지며 페이드(0.7초). 찢는 소리 한 번(`audio-studio`로 생성, Sfx 채널).
- 찢기가 끝나면 키라 손의 3D 종이(`FaxPaper`)도 끈다(찢어 버렸다) — 화면이 문서에 가려진 동안 바꾸므로 3D 찢기 모델은 안 만든다. 손 IK는 `LookAway` · 손 무게 0으로.
- 시퀀스 스텝 **`DocumentStep`**(`SequenceSpace`): `Show(이미지)`는 즉시 끝남 / `Tear`는 연출 끝까지 기다림. 그 사이에 기존 `WaitInputStep`. 정적 `Instance` 관용구(§15 `DialogUI`와 같음). 일시정지 중엔 멈춘다(`Time.deltaTime`).
- ⚠ 결정 기본값(바꿀 거면 `>>>`): 다음 입력은 숫자키(마우스 없음 — 게임 입력이 숫자키뿐), 찢는 선은 세로.

### K-4. 단계
- [x] Step 42: Animation Rigging 패키지 · 배우 `RigBuilder`/`Rig_Office`(Aim 셋 · Two Bone IK) · `OfficeActorRig`(LookAt · Reach · Grab · Lift · LookAway · ResetPose) · VRM 덮어쓰기 확인 (K-1).
- [x] Step 43: `TL_FaxPrint` 시선 Signal · `TL_TakePaper` + `Director_TakePaper` · `SignalReceiver` 배선 · `Cam_KiraOffice` 재배치 (K-2).
- [x] Step 44: `DocumentView`(등장 · 다음 아이콘 · 찢기 조각 둘) + 톱니 마스크 스프라이트 + 문서 이미지 PNG + 찢는 소리 + `DocumentStep` (K-3).
- [x] Step 45: 시퀀스 재저작(`TL_TakePaper` → `Document Show` → `WaitInput` → `Document Tear` → 종이 끔 → 이어폰 페이드) · 시나리오 3~4 · SequenceSystem `CLAUDE.md` 갱신 (K-2 · K-3).
- [x] Step 46: QA — 시선이 팩스/종이를 향함 · 손이 종이 집는 점에 닿음(관통 · 허공 없음) · 집은 뒤 종이가 손을 따라감 · 무게 튐 없음 · 문서 등장/다음 아이콘/숫자키로 찢기 · 찢긴 뒤 3D 종이 없음 · 일시정지 중 멈춤. ⚠ 튜토리얼 끝(`Unlock`) 전에 멈출 것.

### K-5. 구현하며 바뀐 것 (2026-11-26)
- **배우 자리를 옮겼다** — 원래 자리(0.3, 0, 0.05)에선 어깨→종이 0.83m로 팔(0.44m)이 안 닿는다. 사무실 로컬 (−0.05, 0, 0.20) · 방위 −20°(팩스 쪽)로 옮기고 허리 숙임 Aim 무게 0.75(1이면 너무 접힌다). 들어 올린 뒤엔 숙임을 0.4배만 남긴다.
- 제약 축은 설정 스크립트가 뼈의 현재 자세에서 골랐다(척추 Y · 가슴/목 Z · 머리 −Z — 이 VRM은 뼈마다 앞 축이 다르다).
- `ResetPose`는 뺐다 — 재시작은 씬을 다시 불러 자세가 처음으로 돌아간다. `LookAway`는 `Release`(종이가 꺼지면 스스로)로 합쳤다.
- `Cam_KiraOffice`는 **그대로** 둔다 — 오른 뒤쪽에서 든 종이가 어깨 너머로 보이고, 들어 올린 직후 문서 UI가 화면을 덮는다.
- `TL_TakePaper` 1.4초(시선 0 · 뻗기 0.2 · 집기 0.8 · 들기 0.85). 기존 `Shot CamKiraOffice 0.8s`는 찢은 뒤 여운으로 남겼다.
- 문서 캔버스 정렬 100(`ScreenFader` 32000 아래). 찢는 소리 `10. Sounds/VFX/Doc_PaperTear.wav`(audio-studio, 0.43초).
- 시퀀스 슬롯 추가: `DirectorTakePaper` · `FaxPaper`.
- QA(Step 46) 수정: **BUG-K2** 손이 종이에 못 미침 → 배우를 사무실 로컬 (−0.07, 0, 0.25)로 5cm 더 붙이고 집는 손목을 45°로 세워 높였다 — 손 IK 오차 4.8 → 2.7cm, 가운데 손가락 끝이 종이 아래 가장자리 6mm 안 · 면 위 1.8cm(게임 샷 `Cam_KiraOffice`에선 몸에 가려 안 보인다). **BUG-K1** 집는 순간 숙임 0.75 → 0.3 한 프레임 튐 → `leanScale`을 들기 시간에 걸쳐 보간. VRM 눈 시선은 연결돼 있다(인스펙터 enum 이름 `CalcYawPitchToGaze` = 값 0 = `SpecifiedTransform`의 옛 이름).
- 사용자 피드백(손이 반대로 돌고 팔이 몸에 들어감) 진단 · 수정:
  - **손 뒤집힘** — 집는 손목 회전을 "손바닥 = 손 뼈 로컬 −X"로 가정했는데 실측은 **−Z**(검지→새끼 = +X, 손가락 = +Y)였다. 손이 손가락 축으로 약 90° 돌았고, Two Bone IK 회전 무게 1이 그 비틀림을 손목 한 관절에 몰았다(팔뚝 비틀림 뼈 없음). → 설정 스크립트가 손가락 뼈 위치로 손 축을 **실측**해 회전을 만든다(손바닥 = 종이 면 아래, 손가락 = 종이 앞쪽 45° 아래), 회전 무게 0.7.
  - **팔이 몸 안** — BUG-K2 수정으로 배우를 붙인 탓에 목표가 어깨 바로 아래(옆 0 · 앞 0.16 · 아래 0.53m)였고, 팔꿈치 힌트가 몸 뒤(−0.05)라 위팔이 뒤로 가며 아래팔이 옆구리를 뚫었다. → 배우를 사무실 로컬 (0.07, 0, 0.15)로 되물려 목표가 어깨 기준 왼쪽 앞(−0.12, −0.54, +0.26)에 오게 하고, 숙임 무게 1(손 뻗는 동안 시선 무게 0.5배 — `lookScaleWhileLeaning`), 힌트를 몸 바깥 왼쪽 앞(−0.45, 1.0, +0.15)으로. 들기 자리(`LiftPoint`)도 몸에서 떼어 종이 가운데 (−0.14, 1.22, 0.42).
  - 재측정: 뻗기 손 IK 오차 1.7cm · 회전 오차 23°(무게 0.7 의도), 팔꿈치가 어깨 바깥(x −0.20 < −0.17), 들기 손이 가슴 앞 0.26m.
- (2026-11-26) `OfficeActorRig`는 일반화된 손 집기 시스템(docs/HandGrab)으로 대체됐다 — 종이는 `GrabPoint`(Pinch, 왼손), `TL_TakePaper` · `TL_FaxPrint`는 `HandGrabTrack` 마커. Signal 에셋 5개 · `SignalReceiver` 삭제.
