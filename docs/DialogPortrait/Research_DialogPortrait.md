# Research — 대사 초상 (DialogPortrait)

요청: 대사 창에 화자 초상을 넣는다. 화면을 크게 차지하지 않게, 줄마다 표정을 골라 쓰고, 인물마다 가진 표정이 달라도 잘 배정해 쓸 수 있게.

## 1. 지금 대사 시스템
| 파일 | 역할 | 초상과의 관계 |
|---|---|---|
| `UI/DialogUI.cs` | 대사 창 하나(정적 `Instance`). 줄 큐 · 타자기(`maxVisibleCharacters`) · 열고 닫기 0.15초 · 강조 펀치 · 프롬프트 | 줄 시작(`BeginLine`)에서 이름 · 색 · 목소리를 고른다 → 초상도 여기서 고르면 된다 |
| `DialogData`(같은 파일) | `printTime` · `name` · `script` · `emphasis`(+ 안 쓰는 `skipProgress`) | 표정 칸이 없다 |
| `UI/DialogSpeakerStyle.cs` | SO, **화자 이름 문자열 → 이름 색**. `DialogUI` 직렬화 필드 하나 | DialogRestyle Plan Step 2가 "나중에 초상 칸"을 예고했다 |
| `UI/DialogVoiceTable.cs` | 화자 이름 → 대화음 | 같은 관용구(이름 문자열이 키) |
| `Character/DialogActor.cs` | 줄 시작(`DialogUI.LineStarted`)을 듣고 자기 줄이면 몸짓 | 같은 이름 키 |
| `SequenceSystem/Steps/DialogStep.cs` | `List<DialogData> lines`를 `SetDialog`로 넘기고 끝날 때까지 기다림 | 저작 위치. 줄마다 표정을 고를 곳 |
| `UI/CombatBarkView.cs` | 전투 중 오른쪽 대사 칸 3개(`BarkLine.speaker`) | 범위 밖(Plan 결정 사항) |

- **화자 키는 언제나 이름 문자열이다**(`DialogData.name` = 색 · 목소리 · 배우 키). 초상도 같은 키를 쓰면 대사 데이터에 인물 참조를 따로 넣지 않아도 된다.
- 현재 저작된 화자: `오노` · `경호원`(튜토리얼). 스토리상 앞으로 간부 · 친위대 · 오가타(테이프 목소리).
- ⚠ 주인공 키라는 **대사가 없다**(루트 CLAUDE.md §13) — "감정은 표정과 손으로만". 대사 창에 키라 초상이 뜰 일은 지금 규칙상 없다(Plan 결정 사항).

## 2. 대사 창 레이아웃(프리팹 `03. Prefabs/UI/DialogBox`, Canvas 기준 3840 × 2160)
- `Dialog` 띠 3200 × 340, 아래 여백 80 → 화면 높이의 약 16%.
- `NamePlate` 640 × 140, 띠 왼쪽 위로 반쯤 걸침(x 130).
- `Script` 띠 안쪽(가로 −390 여백), 대사 48pt. `NextMark` 오른쪽 아래.
- 디자인 결(DialogRestyle (가)): 용과 같이식 이름표 + 먹 띠.

## 3. 초상 그림의 출처 — Character Shot Studio(§19)
- [프로젝트로 가져오기] → `Assets/06. Sprites/Portraits/{캐릭터 id}/{북마크}_{시각}_{표정}.png`(Sprite · Single · 알파). 같은 이름 `.json`은 프로젝트에 안 들어온다 — **표정 이름은 파일 이름 끝 조각에만 남는다**.
- 표정 이름은 `ArtDirection.md` §6의 기본 16개(무표정 · 경계 · 피곤 · 희미한미소 · 비웃음 · 분노 · 찡그림 · 경멸 · 절망 …) — `ShotStyleProfile.expressions`(에디터 전용 에셋, 런타임은 못 읽는다).
- 초상화 카메라 프리셋(얼굴 구도 · 25° · −5 · 1배) + 배경 투명 = 대사 초상의 기본 산출물. 1024 × 1024.
- 가면 인물(한냐 야쿠자, `hasFace` 꺼짐)은 표정이 **하나뿐**이다.
- 지금 가져온 것: `Kira/`(무표정 · 경멸 · 찡그림 · 절망 · base) · `HannyaYakuza/`(base · ⚠ `_render.png` 하나는 Unity 밑그림).

## 4. 다른 게임 참고
| 게임 | 방식 | 가져올 점 |
|---|---|---|
| Persona 5 | 큰 흉상이 화면 옆에서 튀어나오고 대사 상자는 기울어진 만화 칸 | 표정 전환이 빠르고 상자와 초상이 한 덩어리 — 다만 크기가 크다 |
| Hi-Fi Rush / Zenless Zone Zero | 플레이 중 통신은 화면 구석의 작은 얼굴 칸 + 짧은 대사 | 리듬 액션이라 **화면을 가리지 않는 작은 얼굴 칸** — 이 게임과 장르가 가깝다 |
| Fire Emblem · Octopath Traveler | 상자 옆 흉상, 줄마다 표정 교체 | 줄 단위 표정 지정, 같은 화자면 표정만 갈아 끼움 |
| Undertale / Deltarune · Stardew Valley | 상자 안 왼쪽 작은 얼굴, 4~8개 표정 | 상자 높이를 안 늘린다. 인물마다 표정 수가 다르다 |
| 용과 같이 | 이름표 + 자막 띠(초상 없음, 3D 연출) | 지금 디자인의 바탕 |

공통 관행(게임 UI 글 모음): 상자 = 이름 · 초상 · 대사 · 넘김 표시 넷, 초상은 **얼굴 위주로 작게** 두어 화자를 한눈에, 인물당 표정 4~8개, 데이터로 저작(코드 수정 없이). 줄에 박은 초상 지정은 그 줄을 다른 인물에 재사용하기 어렵다는 단점이 알려져 있다.
- [abratabia — Dialogue UI](https://www.abratabia.com/game-ui-design/dialogue-ui.php) · [PC Gamer — The evolving art of dialogue in games](https://www.pcgamer.com/the-evolving-art-of-dialogue-in-games) · [Inven Global — Hi-Fi RUSH writing](https://www.invenglobal.com/articles/25109/characters-drive-the-story-the-writing-lessons-left-by-hi-fi-rush)

## 5. 제약
- 표시 계층은 게임플레이를 모른다(`DialogUI` 주석) — 초상 선택은 데이터(화자 이름 + 표정 이름)만 본다.
- `DialogData` 필드 이름은 바꾸지 않는다(시퀀스 에셋 직렬화). 새 필드는 끝에 더한다. `SequenceSpace`는 `[SerializeReference]`(§15) — 스텝 타입 이름도 그대로.
- 시간은 `unscaledDeltaTime`(대사 창 관용).
- 런타임은 `ShotStyleProfile`(에디터 전용)을 못 읽는다 → 인물별 초상 표는 런타임 SO가 따로 든다.
- 폰트 · 이름표 · 띠 디자인은 DialogRestyle 그대로.
