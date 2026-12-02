# Research — 튜토리얼 탐색 씬 에셋 정리 (ExploreTutorial)

목표: `docs/StoryRevenge/TutorialStory/Plan_TutorialStory.md` T4(귀갓길) · T5(「拍子」) · T6(새벽 거절)을 새 탐색 씬 `Explore_Tutorial`로 만든다(D3 = 가, D2 = 가 — 사무실 세트를 이 씬에 둔다).
이 문서는 **필요한 에셋 목록과 있는 것/없는 것**만 정리한다. 없는 모델은 Blender MCP로 만든다.

---

## 1. 씬 골격 — 전부 있다(코드)

| 필요 | 있는 것 | 비고 |
|---|---|---|
| 탐색 씬 시작 · `CombatRig` 가산 로드 · 페이드 | `ExploreSceneBootstrap` | `Explore_Stage1` 구조를 그대로 따른다 |
| 플레이어 · 탐색 이동 · 카메라 | `CombatRig.unity`(플레이어 + `PlayerExploreMover` · `PlayerModeDirector`) | 걷기 · 대시 · 납도 자세 |
| 자리 진입 시 시퀀스 | `SequenceZoneTrigger` + `SequenceRunner` | |
| 탐색 BGM | `MusicPlayer` | T4는 동네 소리만(곡 없음) |
| 씬 전환 | `SceneTransition` · `LoadSceneStep` | 끝에서 `Explore_Stage1` |
| 사망 · 체크포인트 | `ExploreSceneDirector` · `ExploreCheckpoint` | 교전이 없어 체크포인트 불필요 |

## 2. 코드 — 새로 필요한 것

| 필요 | 방식 | 근거 |
|---|---|---|
| **E 상호작용으로 시퀀스 재생** | `SequenceZoneTrigger`에 "안에 들어가 E를 눌러야 재생" 옵션 하나(`InputHandler.OnInteractPressed`, 이미 있음) | Plan Step 5 |
| **머리 위 E 키캡** | 트리거 안에 있을 때만 대상 위에 뜨는 월드 UI(키캡 그림 — 아이콘 규칙) | `guidance-icons-not-text` |
| **이동 · 대시 키캡** | 처음 한 번만 발밑에 뜨는 화면 UI(플래그로 한 번) | Plan Step 6 |
| 앉은 키라 · 오가타 대화 | 기존 `DialogStep` · `DialogActor` · `DialogShotSwitcher` | T3에서 만든 것 재사용 |

## 3. 세트 · 프롭

### 3-1. 이미 있다

| 에셋 | 경로 | 쓰는 곳 |
|---|---|---|
| 술집 카운터 · 의자 | `06. Models/Props/Tutorial/Prop_BarCounter` · `Prop_BarStool` | T5 |
| 술병 선반 | `Prop_LiquorShelf` | T5 |
| 레코드 플레이어 | `Prop_RecordPlayer` | T5 선택 상호작용 |
| 폴라로이드 · 카세트 · 술잔 세트 · 라이터 | `Prop_PolaroidCamera` · `Prop_Cassette` · `Prop_SakeSet` · `Prop_Lighter` | T5 마무리 · T6 |
| 노렌 · 등 · 간판(가로 · 세로 · 입간판) | `03. Prefabs/StoryProps/Prop_Noren` · `Prop_Lantern` · `Prop_Sign_*` | T4 외경 · 골목 |
| 칼걸이 | `Prop_KatanaRack` | T5 빈 칼걸이(칼을 빼고 쓴다 — 확인 필요) |
| 네온 건물 | `Prop_Tutorial/Env_NeonBldg` | T4 골목 배경 |
| 자판기 | `06. Models/Props/Prop_VendingMachine` | T4 골목 |
| 사무실 세트 전부 | `Tutorial` 씬 `Office`(책상 · 의자 · 캐비닛 · 블라인드 · 형광등 · 팩스 · 워크맨) | T6 — 프리팹으로 묶어 옮긴다 |
| 도시 건물 · 도로 | `99. External Assets/Pandazole_Lowpoly_Asset_Bundle`(`Env_CommercialBuilding_*` · `Env_Road_*`) | 먼 배경(그림체가 다르면 안 쓴다) |

### 3-2. 없다 — Blender MCP로 만든다

| # | 모델 | 쓰는 곳 | 요점 |
|---|---|---|---|
| B1 | **술집 실내 셸** `Set_BarInterior` | T5 | 바닥 · 벽 · 천장 · 정면 미닫이문 틀 · 뒷문. 9 × 6.5m, 천장 2.8m(2026-12-02 확장 — 6.5 × 4.5m는 좁아 오가타가 카운터와 선반 사이에 끼었다). 카운터 6m · 카운터 뒤 통로 약 2m · 뒷벽 하부장. 걸어 다닐 바닥은 평면 |
| B2 | **술집 외벽(정면)** `Set_BarFacade` | T4 끝 | 목조 미닫이문 · 작은 창 · 노렌 거는 봉 · 등 거는 고리. 문 = E 상호작용 대상 |
| B3 | **골목 셸** `Set_BackAlley` | T4 | 폭 3~4m · 길이 약 30m의 직선 골목. 양쪽 건물 뒷벽(배관 · 환풍구 · 셔터), 바닥 아스팔트. 끝에 술집 정면이 온다 |
| B4 | **전봇대** `Prop_UtilityPole` | T4 | 깨끗한 콘크리트 전봇대 + 변압기 + 전선. **절연장이 붙지 않은** 상태(2스테이지와 대비) |
| B6 | **브라운관 TV** `Prop_CRTTV` | T5 · T6 | 1990년대 14인치 브라운관. 화면은 따로 머티리얼(자막 텍스처 「2000年まで あと5日」/「あと4日」을 끼운다) |
| B7 | **벽시계** `Prop_WallClock` | T5 | 둥근 벽시계, 바늘 두 개를 따로 오브젝트로(0시 40분) |
| B8 | **영업 팻말** `Prop_OpenSign` | T5 마무리 | 양면 나무 팻말 — 앞 「営業中」 · 뒤 「準備中」. 뒤집는 연출용으로 회전축이 위쪽 |

- 공통 규칙: 셀 셰이딩 그림체(굵은 색 덩어리, 잔무늬 없음 — `Character_Brief.md` §1), 1999년 일본 시대 물건. 실제 상호 · 로고 없음.
- 글자(TV 자막 · 팻말 · 간판)는 모델에 굽지 않고 텍스처로 끼운다 — 바꾸기 쉽게.
- 출력: FBX → `Assets/06. Models/Props/Tutorial/{이름}/`, 그 뒤 `Tools/Story Props/Setup Materials`(§13).

## 4. 인물

| 인물 | 있는 것 | 없는 것 |
|---|---|---|
| 오가타 | `06. Models/Ogata/Ogata.vrm` | 술 따르기 · 잔 닦기 · 카메라 꺼내기 · 테이프 밀기 · 간판 돌리기 클립(대사 중엔 `DialogActor` 제스처) |
| 키라(대화 · 컷) | `Kira_CutsceneDouble` 사본 | 앉기 · 일어서기 클립 |

## 5. 결정이 필요한 것

- **E2**: Blender MCP로 B1 → B8(B5 제외)을 만든다.
