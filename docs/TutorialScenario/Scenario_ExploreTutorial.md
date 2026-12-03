# Scenario — 튜토리얼 탐색 씬 (`Explore_Tutorial` · 12/28 0시 ~ 새벽)

`Tutorial` 씬이 끝나면(오노 처형 → 페이드) 이 씬을 로드한다. 서사: `docs/StoryRevenge/TutorialStory/Plan_TutorialStory.md` T4 ~ T6 · 에셋: `docs/ExploreTutorial/Research_ExploreTutorial.md`.
등장인물은 키라와 오가타뿐이다. 조작은 키캡(화면 · 머리 위 E)으로만 보인다.

## 배치

| 구역 | 자리 | 내용 |
|---|---|---|
| 골목 `Alley` | z 0 → 32(걷기 영역 x ±1.6) | `Set_BackAlley` · 전봇대(깨끗함) · 자판기 · 끝에 `Set_BarFacade`(노렌 「拍子」 · 등 · 영업 팻말 「営業中」/「準備中」) · **`Alley/Dressing`**(2026-12-03, 메뉴 `Tools/Explore Tutorial/Dress Alley` — 창 · 철문 · 발코니 · 철계단 · 간판 · 전선 · 생활 소품 · 벽등, `docs/ExploreTutorialStreet/`). 씬 환경광 · 달빛을 낮춰 골목 끝 술집 등불이 가장 밝다 |
| 술집 `Bar` | x = 40, 실내 9 × 6.5m(걷기 영역 카운터 앞 x 36 ~ 44 · z 0.4 ~ 2.6, 카운터 z 3.4, 오가타 z 4.3) | `Set_BarInterior`(천장 · 정면 벽은 안쪽에서만 보이는 한쪽 면) · 카운터 · 의자 여섯 · 술병 선반 · 레코드 플레이어 · 브라운관 TV(「2000年まで あと5日」) · 벽시계 · 빈 칼걸이 · 술잔 · 오가타(`Actor_Ogata`, `DialogActor`) |
| 새벽 사무실 `OfficeDawn` | x = +80 | `Tutorial` 사무실 세트 사본(푸른 조명) · `FaxPaper_Ogata`(「指 令 / 緒方宗一 / 場所 酒場「拍子」」) |

## 흐름 (`Flow/` 러너 · 트리거)

| # | 트리거 | 시퀀스 | 내용 |
|---|---|---|---|
| 1 | `Trigger_Intro`(시작 자리, 지나가기) | `Seq_ET_Intro`(Keep) | 화면 키캡 W A S D → 이동하면 사라지고 Shift + W → 달리면 사라진다 |
| 2 | `Trigger_Door`(술집 문, **E**) | `Seq_ET_Door`(Overlay) | 페이드 → 술집 안 입구로(`BarEntryMark` 켜고 끄기) → 페이드 인 |
| 3 | `Trigger_Ogata`(카운터 앞, **E**) | `Seq_ET_Ogata`(Overlay) | 키라 대역이 카운터에 기댄다 → 넓은 샷 → 대화 14줄(오가타 줄 = 키라 어깨 너머, 키라 줄 = 오가타 어깨 너머, `DialogShotSwitcher`) → 나가기 트리거 켬 |
| 4 | `Trigger_TV` · `Trigger_Records` · `Trigger_Rack`(**E**, 아무 때나, 한 번) | `Seq_ET_TV` · `_Records` · `_Rack` | 키라 한 줄 · 오가타 한 줄 |
| 5 | `Trigger_Exit`(술집 입구, **E**, 대화 뒤) | `Seq_ET_Exit` | 폴라로이드가 나타났다 사라짐 → 카세트 → 「이건 뭐예요? 라벨도 없네요.」 / 「가는 길에 들어 봐라.」 → 「내일도 들러라.」 → 외경 샷: 팻말 「営業中」→「準備中」 → 새벽 사무실: 팩스 도착 → 인서트 → 키라 → 라이터 불꽃으로 팩스가 탄다 → `UnlockStep tutorial_done` → `Explore_Stage1` |

## 간략화한 것
- 앉는 클립이 없어 키라는 카운터 앞에 서서 말한다(`Talking_Casual_*`).
- 폴라로이드 · 테이프 · 팻말은 손 동작 없이 물건이 나타나거나 바뀐다.
- 새벽 거절의 태우기는 라이터 소품 + 불꽃 · 연기 VFX(`OfficeDawn/BurnFx`)로만 보인다 — 손 동작은 없다.

## 모델 메모 (2026-12-02)
- **Tripo 소품은 FBX 루트에 X −90°가 들어 있다** — 배치할 때 회전을 통째로 덮어쓰면 눕는다. 방향은 `Euler(0, yaw, 0) * 원본 루트 회전`으로 준다(의자 · 술병 선반 · 레코드 플레이어).
- **오가타 코트 어깨가 떠 있던 원인**: 흔들림 부위로 분리된 `Spring_02_coat`의 어깨 · 소매 정점이 `upperChest`에 묶여 팔을 내려도 T포즈 자리에 남았다. `Tools/Ogata/Bake Coat Arm Weights (open scenes)`(`OgataCoatWeightBaker`)가 가슴 위 정점은 몸 웨이트로, 팔 축 위 정점은 팔 뼈로 다시 굽는다(`Ogata_CoatArmWeighted.asset`, 씬의 `Actor_Ogata`에 끼움). 오가타 VRM을 다시 내보내면 메뉴를 다시 누른다.
