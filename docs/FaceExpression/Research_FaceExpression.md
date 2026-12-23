# Research — 대화 중 3D 얼굴 표정 · 입 모양 (FaceExpression)

대화 배우(`DialogActor`)는 몸짓만 하고 얼굴은 깜빡임뿐이라 말하는 사람이 굳어 보인다. 무엇이 없고 무엇을 다시 쓸 수 있는지 정리한다.

## 1. 모델 (실측, 2026-12-23)

| | 키라 `Kira_Girl.vrm` | 오가타 `Ogata.vrm` | 오노 `Ono.vrm` |
|---|---|---|---|
| Head 정점 / 서브메시 | 10437 / 1 | 12364 / 2(얼굴 · 안경) | 12902 / 1 |
| 블렌드셰이프 | 눈 · 눈썹 16개(`EA_*`) | `Blink` 1개 | 0개 |
| VRM 표정 | 깜빡임 + 커스텀(`angry_eye` · `brow_angry` …). `happy` · `angry` · `aa` 등은 바인딩 0 | 깜빡임만 | 전부 바인딩 0 |
| 씬에서 쓰는 메시 | VRM 원본 | 사본 `Ogata_HeadJawWeighted.asset`(턱 웨이트) | 사본 `Ono_Head_Blink.asset`(깜빡임) |
| 입안 · 윗니 | 있음 | 있음 | 있음 |
| 머티리얼 | MToon10 | MToon10 | MToon10 |

- **윗니는 셋 다 얼굴과 떨어진 덩어리다** — 이만 골라 머티리얼을 따로 줄 수 있다. 지금은 텍스처가 갈색으로 뭉개져 있다(`Prototype/MouthInterior.png` 맨 아래 줄).
- 아랫니: 오가타는 떨어진 덩어리다. 키라는 좌표가 입안 면과 맞닿아 있어 면 방향까지 봐야 나뉜다. 오노는 덩어리가 다섯이라 어느 것이 아랫니인지 렌더로 확인해야 한다.
- 블렌더로 불러온 정점 수가 Unity와 같다 → 정점별 이동량을 옮길 수 있어 보인다. 순서가 같은지는 위치 대조로 확인해야 한다.

## 2. 시안 (키라)
`Prototype/kira_mouth.py` → `Prototype/Kira_Prototype.png`. 「아」와 분노 입을 셰이프로 만들었고, 메시를 자르지 않고도 입이 벌어진다.
- ⚠ **윗입술과 아랫입술이 같은 좌표에 맞닿아 있다** — 높이나 좌표 합치기로 나누면 입술 사이에 면이 늘어난다. 겉은 메시 연결 거리, 틈 안쪽은 면 방향으로 나눈다.
- 남은 흠: 화면 오른쪽 입꼬리의 실금.
- ⚠ **키라의 윗니 끝(z 1.4690)이 윗입술 끝(약 1.468)보다 위라 이를 하얗게만 칠하면 거의 안 보인다.** 입 모양에서 윗입술을 더 올리거나 이를 조금 내려야 한다.
- Unity 셰이더 · 조명에서는 아직 안 봤다.

## 3. 코드
- `DialogUI.LineStarted(DialogData)`: 줄 시작 / 대화 끝(`null`). `DialogActor` · `DialogShotSwitcher`가 이미 듣는다. 타자 진행(`typing` · `shown`)은 비공개다.
- `DialogData.expression`: 초상(`PortraitSet`)과 샷(`DialogShotSwitcher`)이 쓰는 표정 이름. **값을 바꾸면 초상과 샷도 바뀔 수 있다.**
- **표정 이름 → 감정 세기 표가 이미 있다** — `docs/ArtDirection/ArtDirection.md` §6-1(예: `Plead` = Sad 0.6 + Surprised 0.3). ⚠ 키라 초상의 `찡그림`은 표의 `불편한 찡그림`과 이름이 다르다.
- `VrmAutoBlink`: VRM `Blink` 또는 메시 셰이프 하나를 민다.
- ⚠ **VRM 런타임은 자기가 바인딩한 셰이프를 매 프레임 다시 쓴다**(`MorphTargetBindingMerger.Apply`). 키라의 `EA_*`를 직접 밀면 0으로 덮인다. 바인딩 안 된 새 셰이프는 안전하다.
- 굽기 관용구: `Character/Editor/OgataJawWeightBaker` — 원본에서 다시 읽어 사본 `.asset`을 굽고 씬 인스턴스에 끼운다. ⚠ 이 메뉴를 다시 누르면 `sharedMesh`를 자기 사본으로 되돌린다.

## 4. 대사와 배우

| 씬 | 말하는 3D 배우 | 대사 | 표정이 적힌 줄 |
|---|---|---|---|
| `Tutorial` | `Actor_Ono` · `Ono_Plea` · `Kira_PleaDouble`(+ 가면 쓴 `Actor_TalkGuard`) | 오노 8 · 키라 4 · 경호원 3 | 오노 5(Plead 2 · Grudge · Curse · Fear) |
| `Explore_Tutorial` | `Actor_Ogata` · `Kira_BarDouble` | 오가타 14 · 키라 9 | **0** |

키라와 오가타의 줄에는 표정이 하나도 적혀 있지 않다. 코드만 붙이면 둘은 입만 움직인다.
