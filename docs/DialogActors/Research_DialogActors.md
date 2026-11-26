# Research — 대화 중 배우 애니메이션 (DialogActors)

요청: 오노 일행 대화(docs/GarageOnoTalk) 동안 말하는 적들이 `Dialogue_Anims`의 어울리는 클립으로 **대화하는 동작**을 한다. **대화하는 경호원과 오노 둘만** 따로 대화 모델을 만들어 쓴다.

---

## 1. 지금의 대화 장면
- 시퀀스 22 ~ 25(`Seq_Tutorial`): `Shot 'CamOnoTalk'` → `Dialog x6`(일반 대사 창 `DialogUI`, 숫자키 · 오토로 넘김) → 낙하 Timeline → `SetActive 'CamOnoTalk' = False`.
- 화자: 경호원 3줄(1 · 3 · 5) · 오노 3줄(2 · 4 · 6, 2 · 4 강조).
- 화면(`Cam_OnoTalk` (3.4, 1.55, 6.6) → (0.6, 1.35, 8.4)): 왼쪽에 한냐 경호원 둘, 가운데 오노, 오른쪽 세단.
- **경호원들은 진짜 전투 적이다** — 튜토리얼 시작에 `EnemyDirector.PlaceAtSpots`가 `Garage/EnemySpots/Spot_1 ~ 9`에 풀에서 꺼낸 `Enemy_HannyaYakuza`를 세운다(docs/TutorialScenario H). Animator 주인은 `EnemyView`(전투 클립 · 사망 · 절단)다 — **대화 클립을 직접 틀면 주인이 둘이 된다**(Character §6-3 "전투 프리팹에는 붙이지 않는다"와 같은 이유).
- **오노는 이미 따로 선 연출 배우다** — `Garage/Actor_Ono`(0.8, 0, 8.6), 모델은 임시로 `Stage1Enemy.fbx`(Animator만, 휴머노이드). 컷신 ~ 드릴 20까지 이 배우이고 21에서 끄고 전투 적으로 바꾼다(Plan_TutorialScenario A-2).

## 2. 쓸 수 있는 것
- `99. External Assets/Dialogue_Anims/Animations/` — 휴머노이드 FBX(`animationType: Human`). 세트마다 `Idle` + `HandGesture01..N`(+ 일부 `Enter`/`Exit`, `FullBody`):

  | 세트 | 클립 | 성격 |
  |---|---|---|
  | Casual | Idle + HandGesture 19개 | 일상 대화(사무실 키라가 쓰던 Idle — 끄덕임이 많다) |
  | Expressive | Idle + HandGesture 11 + **FullBody 8** | 크고 감정적인 몸짓 |
  | ToughGuy | Idle + HandGesture 14 + ChestPound | 버티고 선 위압적인 자세 |
  | HandOnHip | Enter/Exit/Idle + HandGesture 15 | 허리에 손, 거만 |
  | Cheesy | 엄지 · 주먹 · 가리키기 | 과장된 개그 몸짓 |
  | Creep · Goblin | Idle + 제스처 | 기괴 · 캐릭터 연기 |
  | ElbowRest | 팔꿈치 기대기 | 기댈 곳 필요 |
- `Enemy_HannyaYakuza.prefab`(휴머노이드 아바타, 컨트롤러 = 전투용, MonoBehaviour 3개) — 경호원 겉모습의 원본.
- 선례: 사무실 키라 배우(`Kira_OfficeActor`) · 컷신 대역(`Kira_CutsceneDouble/Model`) — **전투 컴포넌트 없는 사본 모델 + 자기 Animator**(Character §6-3, SequenceSystem §15 "대역 + Timeline").
- `DialogUI`는 줄이 시작될 때 이벤트를 하나 낸다(`onEmphasisLine`, 강조 줄만). **모든 줄의 시작을 알리는 이벤트는 없다** — 화자별 동작을 붙이려면 필요하다. `DialogData.name`이 화자 이름이다(`DialogVoiceTable` · `DialogSpeakerStyle`이 같은 키를 쓴다).

## 3. 제약
- 대화 클립 Import: Root 세 축 Bake Into Pose(제자리) — `Talking_Casual_Idle`이 이미 그렇다(docs/FaxWalkPickup Research). 다른 클립도 같은지 구현 때 맞춘다.
- 위치 주인은 하나(루트 공통 규칙) — 대화 배우는 루트 모션 없이 제자리.
- 표시 계층(`DialogUI`)은 누가 말하는지 · 배우가 누구인지 모른다(§15).
