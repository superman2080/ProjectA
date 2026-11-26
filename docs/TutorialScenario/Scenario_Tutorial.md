# Scenario — 튜토리얼 (스테이지 0 · 12/27 밤 ~ 12/28 새벽)

`Seq_Tutorial`을 이 표 그대로 다시 저작한다. 서사 근거는 `docs/StoryRevenge/Story_Revenge.md` §4-0 · 컷신 「거절」.
옛 튜토리얼 문서(`docs/TutorialCall` · `TutorialFinale` · `TutorialGuide` · `TutorialScene`)의 대사·캡션은 옛 스토리라 쓰지 않는다 — 스텝·씬 장치만 이어 쓴다.

**확정**
- **적은 한냐 가면 정장 경호원**(빨강/파랑 가면 무작위, `TutorialHannya_Red/Blue`) — 주차장 `Garage/EnemySpots`의 9자리에 처음부터 서 있고(등장 연출 없음), 처치되면 칼을 떨어뜨린다(Plan H).
- 씬은 `Tutorial` 하나, 구역 셋(**사무실 팩스 자리 · 노천 주차장(위층 데크 + 1층) · 술집 「拍子」**). 구역 사이는 검은 화면.
- 전투는 드릴(`PatternDrillStep`, 성공할 때까지 반복). 헌 테이프 곡은 배경으로 흐른다 — 판정 박은 패턴 간격.
- **조작은 글로 설명하지 않는다 — 키캡 UI가 보여 준다.** 긴장은 **경호원·오노의 외침(전투 대사 창 `BarkStep` — 화면 오른쪽, 시퀀스를 안 막는다)**. 키라는 말하지 않는다. 오가타는 「……문 닫는다.」 한 줄. 화면 설명 문구(`HighlightStep` 캡션)는 쓰지 않는다.
- 가르치는 것: 기본 베기 → 여러 타(+ 변칙타는 막히는 모습으로만) → 방어 → 다수 → 회피. 마지막은 오노 처치(마무리 실루엣).
- 사무실·술집의 키라는 **연출용 배우**(`Kira_Girl` 모델 사본, 플레이어 아님)다. 플레이어는 주차장에만 있다 — 구역 이동 때 플레이어를 순간이동시키지 않기 위해서다.

**키캡 UI** (신규 — 튜토리얼 씬에만 둔다)
- `KeyCapPrompt`: 레인 가운데 숫자 **바로 옆**에 키보드 키 모양 하나. 판정 대상의 지금 노드 키를 그린다(레인 숫자와 늘 같은 값). 키를 누르면 **누른 키**가 키캡에 눌리는 모양으로 0.15초 찍힌다 — 맞으면 판정 색, 다른 키면 빨강으로 흔들린다(이것이 변칙타 안내다). 판정 대상이 없으면 숨는다.
- 기습 창이 열리면 우하단 회피 지점(`DodgePointView`) 옆에 **Space 키캡**이 뜨고, 누르면 같은 방식으로 눌린다.
- `KeyCap_Any`: 「**1–9**」가 적힌 정적 키캡 하나. 워크맨 장면에서만 켠다(아무 숫자키나 받는다).
- 켜고 끄는 것은 `SetActive`다. 새 스텝은 없다.

`표기` 스텝 약어 — `F` ScreenFade · `Cam` CameraShot · `Act` SetActive · `D` Dialog · `W` Wait · `WI` WaitInput · `Cue` TutorialCue · `Drill` PatternDrill · `TL` Timeline · `U` Unlock · `L` LoadScene
에셋 열: **있음** = 프로젝트에 있다 · **신규** = 만들어야 한다

| # | 구역 | 스텝 | 카메라 | 내용 (화면 · 대사 · 키캡) | 에셋 |
|---|---|---|---|---|---|
| **1** | 사무실 | `F` In · `Act` OfficeAmbience 켬 · `Act` OfficeScore 켬 · `Cue` PrewarmStage · PrepareStage(3) · `Cam` 3.0s | `Cam_FaxClose` — 팩스기 정면 클로즈업, 형광등 하나 | 어두운 사무실 구석. **창밖 번화가 앰비언스 + 전투 전 곡(`Tutorial_PreBattle`)이 같이 흐른다**. 삐삐 진동음 두 번 | 있음: 사무실 구석 세트(`Office`, Tripo 프롭) · 앰비언스 · 전투 전 곡 · 신규: 삐삐 SFX |
| 2 | 사무실 | `TL` `TL_FaxPrint`(4.2s) | 같은 샷 | 삐삐 진동 두 번 → 팩스 수신음 → **종이가 출력구에서 비스듬히 위로 밀려 나와** 책상에 눕는다(2초, 등속) | 있음: `Office/FaxPaper`(HandFax 문면) · `FaxPaperFeed` · `Tutorial_PagerBuzz` · `Tutorial_FaxReceive` |
| 3 | 사무실 | `Cam` 3.5s | `Cam_FaxInsert` — 종이 인서트(위에서 내려다봄) | 팩스 머리글 날짜 도장 **「11.12.27」**. 표적 사진(흑백 망점, 얼굴은 알아볼 수 있다) · 「**大野**」 · 사유 「組の金 横領」 · 장소 「…駐車場」 | 신규: 팩스 문면 텍스처(원문은 이 칸이 정답) |
| 3-1 | 사무실 | `Cam` 0s · `TL` `TL_TakePaper`(6.8s) → `Doc` Show → `WaitInput`(아무 숫자키) → `Doc` Tear → `Act` FaxPaper 끔 | `Cam_KiraOffice` | 키라가 **화면 왼쪽 밖에서 천천히 걸어 들어와**(종이를 보며) 팩스 앞에 서고, **무릎을 굽혀 몸을 낮추며** 왼손으로 집어 일어서며 가슴 앞에 든다(docs/FaxWalkPickup) → 그 순간 화면 가운데 **문서 UI**(팩스 문면 이미지, 오른쪽 아래 다음 화살표) → 숫자키에 **반으로 찢긴다**(톱니 선, 찢는 소리) → 손의 종이도 사라지고 손을 내린다 | 신규: `HandGrabRig`(docs/HandGrab) · 종이 `GrabPoint`(Pinch) · `TL_TakePaper` · `DocumentView` · `Doc_Tutorial_Ono.png` · `Doc_PaperTear.wav` |
| 4 | 사무실 | `Cam` 0.8s → `AudioFade` OfficeScore(→0, 1.2s, 로우패스 600, 안 기다림) · `AudioFade` OfficeAmbience(같은 값, 기다림) | `Cam_KiraOffice` — 키라 허리 위, 측면 | 연출용 키라(`Kira_OfficeActor`)가 이어폰을 낀다 — **바깥 소리와 곡이 1.2초 동안 먹먹해지며 꺼진다**(애니메이션 없이 소리로 보인다) | 있음: `Kira_Girl` 사본(Idle `Talking_Casual_Idle`) · 신규: 종이 접는 클립(없으면 Idle로 대신) |
| 5 | 사무실 | `Cam` 0s(유지) · `Act` KeyCap_Any 켬 · `WI` Node anyNode ×1 | `Cam_Walkman` — 책상 위 워크맨 클로즈업(창 위로) | 무음. 화면 하단에 키캡 「**1–9**」가 천천히 깜빡인다 | 있음: `Prop_Walkman`(Blender) · 신규: `KeyCap_Any` UI |
| 6 | 사무실 | `Act` KeyCap_Any 끔 · `TL` `TL_WalkmanPress`(0.5s) | 같은 샷 | **누르는 순간** 「딸깍」 + 화면이 툭 튐 + 헌 테이프 곡(`Tutorial_OldTape`) **즉시 시작**. 누르는 손은 안 보인다 — 키 입력이 엄지다 | 있음: `TL_WalkmanPress` · `Walkman_PlayClick` · `TapeMusic`(`MusicPlayer`) |
| 7 | → 주차장 | `Act` OfficeCams 끔 — ~~`F` Out~~ **하드 컷** | — | 검은 화면 없이 바로 8로 | |
| **8** | 주차장 | `Timeline` `TL_Tutorial_GarageDrop`(대역 `Kira_CutsceneDouble`, 컷신 모드) — **(앞에 `Cam` `Cam_OnoTalk` · `D` 오노 일행 대화 6줄 — docs/GarageOnoTalk, 화자가 몸짓 — docs/DialogActors · `Act` TalkGuard 끔)** → 샷 2.5s → 칼 뽑기 1.4s → 낙하 (팩스 샷은 뺐다 — 종이는 사무실에서 찢었다) | `Cam_DropBack`(등 뒤 로우앵글) → `Cam_FaxShoulder`(오른 어깨 위) → `Cam_DropBack` → 데크 밑으로 사라지면 `Cam_DropFall` | 위층 데크 끝에 선 키라 → 팩스(「絶縁状」 · 「大野」)를 내려다본다 → 다시 등 뒤에서 칼을 뽑고 → 틈으로 뛰어내린다 → **빈 옥상 가장자리 0.5초** → 오노 일행 앞에 슈퍼히어로 착지(`Falling` → `FallToGround`) · 쉐이크 | 있음: 입체 주차장(1F · 2F · 옥상, 경사로 · 계단실 · 입구) · 1층 바닥 · 카세트(Blender) · Toon Suburban Pack 차/펜스/가로등 · Tripo 세단/멈춤턱/형광등/배관 · 임시 오노 배우. 상세 `Plan_TutorialScenario.md` B · E |
| 9 | 주차장 | `Bark` | `Cam_DropFall` | 경호원 — 「**…누구냐.**」 / 오노 — 「**뭐, 뭐 해! 막아!**」 (전투 대사 창) | |
| 10 | 주차장 | `Cue` PrepareStage(1) · `Act` KeyCapPrompt 켬 · `Cue` ArmSlowMo | 게임 카메라 | 키캡 UI가 이 줄부터 21까지 켜져 있다 | 신규: `KeyCapPrompt` UI |
| 11 | 주차장 | `Drill` `Pattern(4, 1)` (키 5 → 2) · `killOnSuccess` 끔 | | 경호원 A. 첫 노드에서 슬로우 — 링이 다가오는 동안 레인 숫자 옆 키캡 「5」가 깜빡인다 | 있음 |
| 12 | 주차장 | `Drill` `Pattern(3, 4, 5)` (키 4 → 5 → 6) | | 노드가 넘어갈 때마다 키캡이 4 → 5 → 6으로 바뀐다. 다른 키를 누르면 칼이 막히고 키캡이 빨갛게 흔들린다 — 경호원 A 처치 | 있음 |
| 13 | 주차장 | `Bark` | 게임 카메라 | 경호원 B — 「**이 계집이…!**」 (칼을 치켜든다) | |
| 14 | 주차장 | `Drill` `PatternBlock(3, 4, 5)` · `killOnSuccess` 끔 | | 상대가 먼저 벤다. 키캡은 공격이 오는 방향의 키를 그대로 보여 준다 — 같은 방식으로 누르면 막힌다 | 있음 |
| 15 | 주차장 | `Drill` `Pattern(7, 4)` (키 8 → 5) | | 경호원 B 처치 | 있음 |
| 16 | 주차장 | `Bark` · `Cue` PrepareStage(2) | 게임 카메라 | 경호원 C — 「**같이 쳐!**」 | |
| 17 | 주차장 | `Drill` `Pattern(0, 4, 8)` (키 1 → 5 → 9, 둘 교전) | | 둘이 동시에 붙어도 키캡은 하나 — C·D 처치 | 있음 |
| 18 | 주차장 | `Cue` PrepareStage(1) · `Cue` ArmAmbush | 게임 카메라 | (보이는 것 없음 — 다음 드릴에 기습을 건다) | |
| 19 | 주차장 | `Drill` `Pattern(8, 4, 0)` (키 9 → 5 → 1) | | 경호원 E. 드릴 도중 기둥 뒤에서 다른 경호원이 덮친다 — 우하단 회피 지점 옆에 **Space 키캡**이 뜬다 → 회피 → E 처치 | 있음: `DodgePointView` · 신규: Space 키캡 |
| 20 | 주차장 | `Bark` (`Cam_Ono` 스텝 앞) | `Cam_Ono` 2.0s — 세단 문에 붙은 오노, 아래에서 | 오노 — 「**도, 돈은 돌려줄게! 기다려—**」 | |
| 21 | 주차장 | `Cue` PrepareStage(1) · `Cue` ArmFinale · `Drill` `Pattern(6, 7, 3, 4)` (키 7 → 8 → 4 → 5) | 게임 카메라 | 오노 처치 → 마무리 실루엣 | 있음 |
| 22 | → 술집 | `F` Out (`waitForFinale` 켬) · `Act` KeyCapPrompt 끔 · `Act` TapeMusic 끔 | — | 실루엣이 걷힌 뒤 검은 화면. 곡이 멈춘다 | |
| **23** | 술집 | `Act` 술집 배우 켬 · `F` In · `TL` `TL_Bar` | Timeline 안의 샷 넷(아래) | **① 외경**: 비 젖은 골목, 노렌과 등 「拍子」 (2s) **② 카운터 와이드**: 여섯 자리, 키라 혼자. 오가타가 말없이 술을 따른다 (4s) **③ 오가타 손**: 카운터 밑에서 폴라로이드를 꺼낸다 → **키라 얼굴**: 고개를 돌린다 → 오가타가 셔터를 안 누른 척 내려놓는다 (5s) **④ 카운터 위 인서트**: 키라가 일어서려는 순간, 오가타가 라벨 없는 카세트를 밀어 놓는다. 둘 다 말이 없다 (4s) | 신규: 술집 세트(카운터 여섯 자리·술병 선반·레코드와 녹음기·노렌·외등) · 폴라로이드 프롭 · 카세트 프롭 · 술잔·술병 · `TL_Bar` · 애니메이션(오가타: 따르기·카메라 꺼내기/내려놓기·테이프 밀기 / 키라: 앉기·고개 돌리기·일어서기) · 있음: `Ogata.vrm`, `Kira_Girl` |
| 24 | 술집 | `D` | `TL_Bar` 끝 샷 — 오가타 등 너머로 키라 | 오가타 — 「**……문 닫는다.**」 키라가 테이프를 집어 주머니에 넣고 나간다 | |
| 25 | → 사무실 | `F` Out · `Act` 술집 배우 끔 · `Act` 사무실 배우 켬 · `W` 1.0 | — | 검은 화면. 소리 없음 | |
| **26** | 사무실 | `F` In · `Cam` 2.5s | `Cam_FaxClose` (1과 같은 샷) — 블라인드 사이로 푸른 새벽빛 | 삐삐 진동음 두 번 → 팩스 수신음. **1과 같은 샷·같은 소리**로 반복이 보이게 한다 | 신규: 새벽 조명 변형(같은 세트) |
| 27 | 사무실 | `Act` FaxPaper2 켬 · `Cam` 4.0s | `Cam_FaxInsert` | 날짜 도장 「**11.12.28**」. 사진은 오가타. 「**緒方宗一**」. 다른 칸은 3과 같은 양식 | 신규: 오가타 팩스 문면 텍스처 |
| 28 | 사무실 | `Cam` 4.0s | `Cam_KiraOffice` | 키라가 한참 종이를 본다(움직이지 않는다) | |
| 29 | 사무실 | `TL` `TL_Burn` | `Cam_FaxClose` | 라이터 불 → 종이 끝이 탄다 → 재가 팩스기 위로 떨어진다 | 신규: `TL_Burn` · 라이터 프롭 · 불꽃·재 VFX · 라이터 SFX · 애니메이션(키라: 라이터 켜기·종이 들기) |
| 30 | 사무실 | `F` Out · `U` `tutorial_done` · `L` `Explore_Stage1` | — | 검은 화면 그대로 1스테이지 앞 탐색으로 | |

## 메모

- **화면 글자 원문**: 3·27의 팩스 양식은 1스테이지 절연장과 같은 양식이다(머리글 날짜 도장 · 사진 · 이름 · 사유 · 장소). 연도 표기는 헤이세이 11년(`11.12.27`). 날짜를 자막으로 따로 쓰지 않는다.
- **오노 사진은 알아볼 수 있다** — 얼굴이 뭉개지는 것은 키라의 사진뿐이다(`Story_Revenge.md` §3). 오가타 사진도 알아볼 수 있다.
- **곡**: 1~4는 전투 전 곡(`Tutorial_PreBattle`) + 번화가 앰비언스, 4에서 이어폰과 함께 먹먹해지며 꺼진다. 워크맨 곡(`Tutorial_OldTape`)은 6에서 시작해 22에서 멈춘다. 술집과 거절에는 음악이 없다. 둘 다 BGM(Music 채널)이고 곡별 음량은 `MusicPlayer.volumeScale`.
- **드릴 패턴 이름은 인덱스다** — `Pattern(4, 1)`은 키 5 → 2. 표의 괄호에 실제 키를 적었다.
- **안 죽이는 드릴 뒤에는 같은 적이 이어진다**(11 → 12 경호원 A, 14 → 15 경호원 B). `EnemyDirector`의 사슬 규칙 그대로다 — 사슬은 `killOnSuccess`가 켜진 엔트리에서 끝나고, 그때까지 같은 상대가 남는다. 적 체력도 사슬 전체의 공격 노트 수로 잡힌다.
- **연출용 배우 둘**(사무실 · 술집 키라)은 Animator만 있고 전투 컴포넌트가 없어야 한다 — 키 입력에 반응하면 안 된다.
- **안 하는 것**: 연타 · 콤보 패턴 설명(1스테이지 이후에 처음 만난다) · 스킵 버튼 · 진행도 표시 · 실패마다 뜨는 힌트.
