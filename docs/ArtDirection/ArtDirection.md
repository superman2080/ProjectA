# 아트 디렉션 — KILLER TUNE

> 게임에 들어가는 그림(일러스트 · 대사 초상 · 로딩 · 문서 소품 · UI 그림)과 AI 이미지 생성이 **먼저 읽는 문서**다.
> 이야기 설정의 원천은 `docs/StoryRevenge/Story_Revenge.md`, 인물 겉모습은 `docs/StoryRevenge/Characters/Character_Brief.md`, 3D 화면 룩은 `Assets/Shaders/CLAUDE.md` §12-1이다. 이 문서는 그것들을 **2D 그림 규칙**으로 모은다. 어긋나면 그 원천을 따른다.
> 툴이 읽는 값(그림체 태그 · 표정 프리셋)은 `Assets/04. Datas/ShotStudio/ShotStyleProfile.asset`에 있고, 이 문서와 같아야 한다(`docs/CharacterShotStudio/`).

## 1. 한 줄 방향
**1999년 겨울밤의 바랜 셀 애니메이션 필름.** 1990년대 셀 애니메이션의 굵은 선 · 평면 채색 · 큰 색 덩어리에, 낮은 채도와 필름 질감. 인게임 3D 화면(채도 −25 · 밝기 8단계 · 필름 세로선)과 한 작품으로 보여야 한다.

- 결정 근거: 그림체 비교 테스트(2026-11-28) — 현대 일러스트풍은 칼이 빛나고 보라 조명이 끼어 강조색 규칙이 깨졌고, 게임 화면보다 훨씬 선명해 따로 놀았다.

## 2. 색
| 구분 | 규칙 |
|---|---|
| 기본색 | 검정 · 짙은 회색 · 남색 · 바랜 흰색(종이색). 화면의 대부분을 차지한다 |
| 강조색 | **인물마다 하나**(`Character_Brief.md` 표). 키라 = 진홍(머플러 · 머리끈 · 눈) |
| 한 그림의 강조색 | 등장 인물의 강조색만. 배경 · 조명 · 이펙트가 새 강조색을 만들지 않는다 |
| 채도 | 낮게. 원색 · 형광 · 네온 발광 금지(간판은 빛이 바랜 색) |
| 빛 | 가로등 · 형광등 · 차가운 달빛. 컬러 림라이트 · 보라/분홍 조명 금지 |
| 질감 | 필름 그레인 정도. 광택 피부 · 글로시 · 블룸 금지 |

## 3. 선과 채색
- 굵고 일정한 외곽선, 평면 채색 2~3단 음영(셀). 그라데이션 음영 · 사실적 질감 금지.
- 색은 몇 개의 큰 덩어리로 읽혀야 한다 — 잔무늬 · 가는 줄무늬 · 작은 로고는 뭉개진다(`Character_Brief.md` 공통 규칙과 같다).
- 이미지 안 글자는 넣지 않는다(AI는 일본어를 못 쓴다). 간판 · 문서 글자는 나중에 얹는다.

## 4. 배경
- **그림마다 고른다**: 없음(단색 · 종이색) / 있음(장소 컨셉).
- 배경이 있으면: 1999년 일본의 가상 대도시, 한겨울. 실제 지명 · 실존 간판 금지. 스테이지 장소는 `Story_Revenge.md` §5.
- 대사 초상은 배경 없음이 기본이다(대사 창 위에 얹힌다).

## 5. 구도와 자세
- 기본 자세는 **서 있기**. 다른 자세는 그때그때 고른다.
- 자세는 3D 모델 렌더를 밑그림으로 잡는다(옷 · 색 · 손이 모델과 같아진다). 태그만으로 자세를 시키지 않는다.
- 카메라 프리셋: 얼굴 · 상반신 · 토르소 · 전신 · 초상화(얼굴 구도 + 각도 25° · 높이 −5 · 줌 1 — 대사 초상 기본). 대사 초상은 같은 인물이면 **같은 프리셋 · 같은 각도**로 뽑는다.

## 6. 표정
**표정 = 기본 표정 + 시선 + 덧붙임.** 인물 제한은 두지 않는다(어느 인물이든 전 표정 사용 가능).

### 6-1. 기본 표정
| 분류 | 표정 | VRM 표정(세기) | 태그 |
|---|---|---|---|
| 기본 | 무표정 | Neutral | `expressionless, closed mouth, cold eyes` |
| | 경계 | Angry 0.2 | `serious, narrowed eyes, closed mouth` |
| | 피곤 | Relaxed 0.4 | `tired, half-closed eyes, parted lips` |
| 약한 감정 | 희미한 미소 | Happy 0.3 | `light smile, closed mouth smile` |
| | 비웃음 | Happy 0.2 + Angry 0.2 | `smirk, half-closed eyes, disdain` |
| | 불편한 찡그림 | Angry 0.3 | `frown, furrowed brow, wavy mouth` |
| | 곤란함 | Sad 0.3 | `troubled eyebrows, closed mouth, sweatdrop` |
| | 망설임 | Sad 0.2 | `biting lip, looking down, hesitant` |
| | 의아함 | Surprised 0.3 | `raised eyebrow, slightly open mouth, confused` |
| 강한 감정 | 웃음 | Happy 0.8 | `smile, open mouth, closed eyes` |
| | 분노 | Angry 0.8 | `angry, v-shaped eyebrows, glaring, clenched teeth` |
| | 경멸 | Angry 0.5 | `disgust, scowl, looking down on viewer` |
| | 슬픔 | Sad 0.7 | `sad, downcast eyes, trembling lips` |
| | 놀람 | Surprised 0.8 | `surprised, wide-eyed, open mouth, constricted pupils` |
| | 고통 | Angry 0.4 + Sad 0.4 | `wince, one eye closed, clenched teeth, pain` |
| | 절망 | Sad 0.5 | `empty eyes, shaded face, parted lips` |
| 몰린 감정(오노 초상에서 추가, 이름 = 대사 표정 키) | Plead(애원) | Sad 0.6 + Surprised 0.3 | `(begging:1.2), pleading, (raised eyebrows:1.2), worried eyebrows, open mouth, desperate` |
| | Grudge(원망) | Angry 0.7 | `bitter, resentful, angry, furrowed brow, glaring, (clenched teeth:1.2)` |
| | Curse(저주) | Angry 0.9 | `(hateful:1.3), (furious:1.2), (shouting:1.2), open mouth, teeth, v-shaped eyebrows, furrowed brow, glaring, wrinkled nose` — 웃음으로 읽히면 안 된다(미소 태그 금지, 생성 시 부정에 `smile, grin, smirk, happy, laughing`) |
| | Fear(공포) | Surprised 0.9 | `(terrified:1.3), scared, (wide-eyed:1.2), constricted pupils, (open mouth:1.2), shocked, raised eyebrows` |

- **오노 초상**: 표정마다 얼굴을 다시 그리므로(face denoise 0.55) 수염 모양이 매번 새로 나온다 — 인물 태그에 `(neatly trimmed short mustache:1.3), (black mustache:1.1)`, 부정에 `handlebar mustache, curled mustache, long mustache, pencil mustache`로 고정한다. 머리가 커 보여 **줌 0.9**(Portrait 카메라)로 찍는다.

### 6-2. 시선
정면 `looking at viewer` · 옆 `looking away` · 아래 `looking down` · 뒤돌아봄 `looking back` · 눈 감음 `closed eyes`

### 6-3. 덧붙임 (여러 개 가능)
눈물 `tears, tearing up` · 소리 없는 울음 `streaming tears, expressionless` · 땀 `sweat` · 상처 `bruise, blood on face` · 얼굴 그늘 `shaded face` · 홍조 `blush`

## 7. 금지 목록 (모든 그림)
성인 등급 표현 · 노출 · 형광/네온 발광 · 빛나는 칼 · 보라/분홍 조명 · 원색 배경 · 글로시/블룸 · 사실풍 질감 · 이미지 안 글자 · 실존 지명/브랜드 · 인물 강조색 외의 강조색 · 교복(키라).

## 8. 그림체 태그 (Pony 계열 체크포인트 기준)
- 앞: `score_9, score_8_up, score_7_up, source_anime, rating_safe, 1990s \(style\), retro artstyle, anime screencap, cel shading, flat color, limited palette, muted colors, film grain, hand-drawn`
- ⚠ `desaturated`는 넣지 않는다 — 강조색(키라의 진홍)까지 갈색으로 바랜다(2026-11-28 테스트). 채도는 `muted colors`로만 누르고, 인물 강조색은 인물 태그에서 가중치로 지킨다.
- 부정: `score_4, score_5, score_6, source_furry, source_pony, rating_explicit, nsfw, worst quality, low quality, signature, watermark, text, vibrant colors, saturated, glossy, shiny skin, bloom, 3d, realistic, detailed shading, gradient, glowing weapon, neon lights`
- 배경을 넣을 때는 `(detailed background:1.3), (scenery:1.2)`를 더하고 부정에서 `simple background`를 뺀다 — 옛 그림체 태그가 배경을 밀어내는 경향이 있다(테스트에서 2장 중 1장 배경이 비었다).

## 9. 미정
- [ ] 인물별 기준 그림(대사 초상 정면 무표정) 확정 — 툴 완성 뒤 한 장씩
- [ ] 문서 소품(팩스 · 절연장) 종이색 · 잉크색 규칙
- [ ] UI 일러스트(로딩 화면 등) 구도 규칙
