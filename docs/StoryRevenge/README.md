# KILLER TUNE — 스토리 문서

서사의 진실의 원천은 이 폴더다. 어긋나면 `Story_Revenge.md` → 인물 문서 → 그 밖의 순서로 따른다.

## 구조

```
docs/StoryRevenge/
├── README.md               이 문서(목차)
├── Story_Revenge.md        설정 · 줄거리 · 스테이지 구성 · 미정 사항 · 남은 작업
├── Characters/             인물 하나에 문서 하나
│   ├── Character_Brief.md  겉모습 브리프(그림 · 모델 제작용, 공통 규칙 포함)
│   ├── Kira.md             키라 — 주인공
│   ├── Ogata.md            오가타 소이치 — 스승
│   ├── Kurozuka.md         쿠로즈카 겐조 — 회장
│   ├── Inukai.md           이누카이 다케시 — 간부(3)
│   ├── Shiraishi.md        시라이시 주지 — 간부(4)
│   ├── Minegishi.md        미네기시 사요코 — 간부(5)
│   ├── Kaga.md             카가 레이지 — 간부(6)
│   ├── Ono.md              오노 — 튜토리얼 표적
│   ├── Kuroko.md           친위대 「黒衣」 · 친위대장(7)
│   └── AmamiyaShin.md      아마미야 신 — 존재하지 않는 이름
└── TutorialStory/          튜토리얼 서사 확장(Research · Plan)
```

## 읽는 순서
1. `Story_Revenge.md` §1~3 — 무엇에 대한 이야기인가, 왜 리듬게임인가, 깨면 안 되는 규칙
2. `Story_Revenge.md` §6 — 인물 표 → 필요한 인물 문서
3. `Story_Revenge.md` §4~5 — 스테이지별 줄거리

## 인물 문서 규칙
- 모든 인물 문서는 **컨셉(한 줄) → 게임에서 맡는 역할 → 처지 → 성격 → 말투 → 대사** 순서로 쓴다.
- **대사는 말투 규칙에서 파생시킨다.** 말투가 정해지지 않은 인물의 대사는 쓰지 않는다.
- 말줄임표(「……」)는 머뭇거림 자체가 사건인 줄에만 쓴다. 과묵함은 행동으로 보인다.
- 겉모습은 `Characters/Character_Brief.md`에만 적고, 인물 문서는 거기로 링크한다.

## 스토리를 화면에 옮긴 작업 문서 (이 폴더 밖)
구현 파이프라인 문서라 각자 주제 폴더에 있다.

| 문서 | 내용 |
|---|---|
| `docs/TutorialScenario/Scenario_Tutorial.md` | 튜토리얼 시퀀스 표(`Seq_Tutorial`의 진실의 원천) |
| `docs/GarageOnoTalk/` | 주차장 낙하 전 오노 일행 대사 |
| `docs/DialogPortrait/` · `docs/DialogRestyle/` · `docs/DialogActors/` | 대사 창 · 초상 · 대화 배우 |
| `docs/ArtDirection/` | 2D 그림 규칙 |
| `docs/CharacterShotStudio/` | 일러스트 · 대사 초상 생성 툴 |

> 옛 스토리(심상세계 · 미오 · 카시마 등)는 폐기됐다. 옛 튜토리얼 문서(`docs/TutorialCall` · `TutorialFinale` · `TutorialGuide` · `TutorialScene`)의 대사 · 캡션은 쓰지 않는다.
