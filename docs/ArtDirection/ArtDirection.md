# 아트 디렉션 — KILLER TUNE

> **게임의 모든 그래픽(2D 그림 · 3D 무대 · 3D 인물 · UI · VFX)과 모든 생성 프롬프트의 원천이다.** 무엇을 만들든 이 문서를 먼저 읽고, 이 문서와 어긋나는 결과물은 쓰지 않는다.
> 데이터 사본: `Assets/04. Datas/ArtDirection/ArtDirection.json`(팔레트 · 검사 기준 · 비율 · 프롬프트 블록). **생성 도구는 이 JSON에서만 프롬프트 · 색을 읽는다** — 지금 읽는 곳은 Character Shot Studio(`ArtDirectionData`). 에셋 파이프라인(`docs/AssetPipeline/`) · 화면 외곽선(`docs/ScreenOutline/`)은 구현할 때 같은 창구로 연결한다. 문서를 고치면 같은 커밋에서 JSON도 고친다(§9).
> 검사: `Tools/ArtCheck/art_check.py`(이미지) · Unity 메뉴 `Tools/Art Direction/Scene Check`(장면). **검사에 실패한 결과물은 쓰지 않는다.**
> 이야기 설정은 `docs/StoryRevenge/Story_Revenge.md`, 인물 겉모습은 `Characters/Character_Brief.md`, 화면 후처리 구현은 `Assets/Shaders/CLAUDE.md` §12-1. 색 · 빛 · 비율이 그 문서들과 어긋나면 **이 문서가 이긴다**.
> 개정 경위: `Research_ArtDirection.md` · `Plan_ArtDirection.md`(2026-12-03).

## 1. 한 줄 방향
**1999년 연말 밤, 어둠 속 제한된 빛 — 바랜 셀 애니메이션 필름.** 화면 대부분은 먹색 · 짙은 남색이고, 정해진 광원만 큰 색 덩어리로 빛난다. 인물은 그 빛 웅덩이 안에서 실루엣과 강조색 하나로 읽힌다.

- 결정 근거: 그림체 비교 테스트(2026-11-28) — 현대 일러스트풍은 칼이 빛나고 보라 조명이 끼어 강조색 규칙이 깨졌다. 무대 톤 결정(2026-12-03) — 네온이 전혀 없는 바랜 필름(A)과 지금 화면의 네온 누아르(B)의 절충.

## 2. 색

### 2-1. 팔레트 (값은 JSON `palette`가 원천)
| 역할 | 이름 | HEX | 쓰임 |
|---|---|---|---|
| 바탕 | 먹 | `#0A0A0A` | 그림자 · 밤하늘 |
| 바탕 | 밤 남색 | `#151B2B` | 그늘진 벽 · 바닥 |
| 바탕 | 짙은 회색 | `#2B2E34` | 콘크리트 · 정장 |
| 바탕 | 바랜 종이 | `#D8D0BF` | 종이 · 하이라이트 · 셔츠 · HUD 글자 |
| 중간 | 콘크리트 회색 | `#6A6D70` | 밝은 면 |
| 중간 | 바랜 나무 | `#5B4636` | 나무 · 가구 |
| 중간 | 바랜 강철 남색 | `#4A586B` | 금속 · 차 |
| 중간 | 바랜 적갈색 | `#6E4B3D` | 소품의 빨간 부분(비닐 · 천 · 칠) — 빨강 대신(2026-12-03 추가). 색상 16°라 키라 · 적의 빨강과 구분된다 |
| 중간 | 바랜 노랑 | `#A8935E` | 소품의 노란 부분(띠 · 표지 · 칠) — 노랑 네온 대신(2026-12-03 추가) |
| 광원 | 나트륨 주황 | `#D98A3D` | 가로등 · 건물 벽 반사(주 광원) |
| 광원 | 형광 청백 | `#CFE0DA` | 실내 · 주차장 형광등 |
| 광원 | 네온 청록 | `#4FB0AE` | 간판 |
| 광원 | 네온 주황 | `#E07A3C` | 간판 |
| 광원 | 자홍 | `#FF2D95` | 간판 · 창 너머 빛 · 콤보 HUD |
| 인물 | 키라 진홍 | `#9B1C26` | 키라 전용(머플러 · 머리끈 · 눈) |
| 인물 | 적 빨강 | `#6E1A1C` | 적 가면 · 피 — 키라보다 어둡고 탁하게 |
| 인물 | 미네기시 쪽빛 | `#007BA7` | 미네기시 전용 |
| 선 | 외곽선 | `#10131C` | 화면 외곽선(`docs/ScreenOutline/`) |

### 2-2. 규칙
| 구분 | 규칙 |
|---|---|
| 화면 비율 | 어둠(명도 15% 미만) **55~75%**, 유채색 빛(명도 25%+ · 채도 35%+) **30% 이하**. 클로즈업 · 인서트 샷은 비율 대신 색상만 본다 |
| 채도 | 표면(벽 · 옷 · 소품)은 채도 0.45 이하. 광원 · 인물 강조색은 표의 값 그대로 — 채도가 높은 자홍 · 쪽빛은 **작은 덩어리로만** |
| 빨강 | **키라 진홍과 적(가면 · 피)만.** 배경 · 간판 바탕 · HUD에 빨강 금지 |
| 금지 색상 | (검사: 유채색 픽셀 중 비율이 상한을 넘고 **동시에** 화면 전체의 0.2% 이상이면 실패 — 작은 점 하나로는 안 떨어진다) 보라(260~300°) · 초록 네온 · 노랑 네온 · 밝은 핑크(자홍과 다르다 — 명도가 높고 채도가 낮은 분홍) · 원색 · 형광 |
| 강조색 | **인물마다 하나**(`Character_Brief.md` 표 — 단, 광원 색과 겹치는 것은 §2-3으로 바꿨다). 한 그림 · 한 장면의 강조색은 등장 인물의 것만 |
| 질감 | 필름 그레인 정도. 광택 피부 · 글로시 · 블룸 · 사실 질감 · 해칭 금지 |

### 2-3. 인물 강조색 (광원과 겹치지 않게 — 2026-12-03 확정)
| 인물 | 강조색 | 바꾼 이유 |
|---|---|---|
| 키라 | 진홍 `#9B1C26` | — |
| 이누카이 | **바랜 노랑**(안전 조끼 반사띠) | 형광 주황은 나트륨 · 네온 주황에 묻힌다 |
| 미네기시 | **쪽빛 `#007BA7`** | 짙은 자주는 자홍 광원과 가깝다 |
| 카가 | **은색**(밝은 회색 덩어리) | 보라 광택은 금지 색상 · 블룸 금지와 충돌 |
| 시라이시 | 녹색 | 초록 네온이 없어 유일하다(인물 전용 예외) |
| 오노 · 쿠로즈카 · 오가타 | 바랜 금 · 짙은 금 · 바랜 갈색 | 나트륨 주황보다 어둡고 탁하게 |

## 3. 빛
- **광원은 4종만**: ① 나트륨 가로등(바랜 주황, 주 광원, 위에서 아래로) ② 형광등(청백, 실내 · 주차장) ③ 네온 간판(청록 · 주황) ④ 자홍(간판 · 창 너머 빛).
- 네온은 **빛나는 간판이 아니라 색 덩어리**로 칠한다 — 발광 후광 · 글로우 · 블룸 · 렌즈 플레어 금지.
- 컬러 림라이트 금지. 인물 얼굴을 따로 밝히지 않는다 — 인물은 빛 웅덩이 안의 실루엣으로 읽힌다.
- 낮 장면 · 파란 하늘은 없다(연말 밤 닷새, 마지막 새벽만 예외 — 그때는 차가운 청회색 한 톤).

## 4. 형태 · 비율
- **인물은 애니 비율, 키라 VRM이 기준이다.** 키는 설정대로(키라 155 · 오노 170 · 오가타 178 · 경호원 180cm), 머리 크기 · 다리 길이 비율을 맞춘다.
- 측정법(JSON `proportions`): 목 기준 등신 = (발바닥 ~ 머리 꼭대기, 머리카락 포함) ÷ (머리 꼭대기 − 목 뼈 높이), 모델 원본 바인드 자세.

| 인물 | 모델 | 목 기준 등신 | 목표 | 판정 |
|---|---|---|---|---|
| 키라 | `Kira_Girl.vrm` | 5.1 | 소녀 4.8~5.5 | 기준 |
| 오노 | `Ono.vrm` | 5.4 | 성인 남성 5.4~6.6 | 범위 안 — **화풍(텍스처 해칭 · 사실 명암)이 어긋난다** |
| 오가타 | `Ogata.vrm` | 6.1 | 성인 남성 | 범위 안 |
| 한냐 적 | `Enemy_HannyaYakuza.prefab` | 6.4 | 성인 남성 | 범위 안 — 사실 질감이 어긋난다 |

- 비율보다 **화풍**이 더 크게 어긋난다 — 얼굴 · 손은 애니 셀처럼 단순하게, 피부 · 옷에 사실 질감 · 해칭을 넣지 않는다.
- 소품은 실측 크기, 실루엣 우선. 화면에서 손가락 굵기보다 작은 디테일 · 잔무늬 · 작은 로고는 만들지 않는다(뭉개진다).
- 글자는 모델 · 그림에 넣지 않는다 — 간판 · 문서 글자는 텍스처 · 데칼로 나중에 얹는다(AI는 일본어를 못 쓴다).

## 5. 재질 · 선 · 음영
- **3D 텍스처는 팔레트 색만**이다 — 음영 · 선 · AO를 굽지 않는다. 음영은 화면의 `ToonPosterize`(밝기 8단계), 선은 화면 외곽선(`docs/ScreenOutline/`, 색 `outline`), 채도는 `FilmLookVolume`이 맡는다(§12-1).
- 머티리얼은 광택 0(Smoothness 0), 발광(Emission)은 광원 4종의 색만.
- 2D 그림은 굵고 일정한 외곽선, 평면 채색 2~3단 음영(셀). 그라데이션 음영 금지.

## 6. 매체별 적용

### 6-1. 2D 초상 · 일러스트 (Character Shot Studio)
- 프롬프트: JSON `illustration2D`(앞 · 부정), 배경을 넣으면 `illustrationBackground`를 덧붙인다. **툴이 이 블록을 읽는다** — 손으로 태그를 고치지 않는다.
- ⚠ `desaturated`는 넣지 않는다 — 키라 진홍까지 갈색으로 바랜다(2026-11-28 테스트). 채도는 `muted colors`로만, 인물 강조색은 인물 태그 가중치로 지킨다.
- ⚠ 옛 그림체 태그가 배경을 밀어내는 경향이 있다(테스트에서 2장 중 1장 배경이 비었다) — 배경 블록의 `(detailed background:1.3), (scenery:1.2)`가 그것을 누른다.
- 배경: 그림마다 고른다 — 없음(단색 · 종이색) / 있음(장소 컨셉, §3의 빛). 대사 초상은 배경 없음이 기본.

#### 구도와 자세
- 기본 자세는 **서 있기**. 다른 자세는 그때그때 고른다.
- 자세는 3D 모델 렌더를 밑그림으로 잡는다(옷 · 색 · 손이 모델과 같아진다). 태그만으로 자세를 시키지 않는다.
- 카메라 프리셋: 얼굴 · 상반신 · 토르소 · 전신 · 초상화(얼굴 구도 + 각도 25° · 높이 −5 · 줌 1 — 대사 초상 기본). 대사 초상은 같은 인물이면 **같은 프리셋 · 같은 각도**로 뽑는다.

**표정 = 기본 표정 + 시선 + 덧붙임.** 인물 제한은 두지 않는다(어느 인물이든 전 표정 사용 가능).

#### 표정 — 기본 표정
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

#### 표정 — 시선
정면 `looking at viewer` · 옆 `looking away` · 아래 `looking down` · 뒤돌아봄 `looking back` · 눈 감음 `closed eyes`

#### 표정 — 덧붙임 (여러 개 가능)
눈물 `tears, tearing up` · 소리 없는 울음 `streaming tears, expressionless` · 땀 `sweat` · 상처 `bruise, blood on face` · 얼굴 그늘 `shaded face` · 홍조 `blush`

### 6-2. 3D 소품 컨셉 이미지 (형상 추출용)
- 프롬프트: JSON `propConcept3D`. ⚠ **형상 추출용(TripoSG)이라 3D 렌더풍이다 — 최종 룩이 아니다.** 형상 생성 모델은 명암으로 깊이를 읽는다. 색은 에셋 파이프라인이 팔레트로 다시 칠한다(`docs/AssetPipeline/`).
- 배경은 투명(알파)으로 저장한다.

### 6-3. 3D 인물
- 컨셉 이미지 프롬프트: JSON `characterConcept3D`(A-pose · 애니 비율 · 무늬 없는 옷).
- 모델: §4 비율 표 범위, 텍스처는 팔레트 평면색 + 강조색 하나. VRM은 MToon 그대로 쓰되 텍스처 규칙은 같다.

### 6-4. 3D 무대 조명
- 라이트는 §3의 4종 색만. 간판 머티리얼 발광은 팔레트 광원 색, 블룸이 걸리지 않는 세기.
- 장면 검사(`Tools/Art Direction/Scene Check`)를 통과해야 한다 — 실패 항목은 §2-2의 숫자로 나온다.

### 6-5. UI · HUD
- 글자 · 숫자는 바랜 종이색, 강조는 자홍(콤보 단계)만. 빨강 금지(키라 · 적 전용).
- 판정 단서(포커스 링 · 레인 숫자)는 이 규칙보다 **가독성이 먼저**다 — 바꿀 때는 판정 가독성을 먼저 확인한다(§13 "새 연출은 판정을 방해하면 안 된다").

### 6-6. VFX
- 광원 4종 색 + 피(적 빨강) + 키라 칼의 바랜 종이색. 빛나는 칼 · 보라 · 초록 이펙트 금지.

## 7. 금지 목록 (모든 그래픽)
성인 등급 표현 · 노출 · 보라 조명 · 초록/노랑 네온 · 발광 후광 · 블룸 · 렌즈 플레어 · 빛나는 칼 · 컬러 림라이트 · 원색 배경 · 글로시 · 사실풍 질감 · 해칭 · 잔무늬 · 이미지 · 모델 안 글자 · 실존 지명/브랜드 · 인물 강조색 외의 강조색 · 배경 · HUD의 빨강 · 교복(키라).

## 8. 검사
- **이미지**: `python Tools/ArtCheck/art_check.py --mode image <png 또는 폴더>` — 거의 원색인 픽셀 비율 · 금지 색상 비율. 생성 결과 · 텍스처는 이것을 통과해야 가져온다.
- **장면**: Unity 메뉴 `Tools/Art Direction/Scene Check (open scenes)` — 열린 씬의 `Cam_` 카메라 자리마다 렌더(`Temp/ArtCheck/{씬}/`) → `--mode scene` 검사 → 콘솔. 어둠 비율 · 유채색 빛 비율 · 금지 색상 · 빨강 경고.
- ⚠ 편집 모드의 카메라 자리는 플레이 중 구도와 다를 수 있다(시네머신이 움직이는 카메라) — 실패가 나오면 그 샷이 실제로 쓰이는 구도인지 먼저 본다.
- 검사 기준 숫자는 JSON `screen` · `image` · `hues`에 있다.

## 9. 변경 절차
1. 이 문서를 고친다.
2. 같은 커밋에서 `ArtDirection.json`을 고친다(팔레트 · 기준 · 프롬프트 블록).
3. 검사를 다시 돌려 기존 결과물이 새 규칙에서 어떻게 되는지 본다.
- 규칙을 다른 문서 · 에셋에 **베껴 적지 않는다** — 필요하면 이 문서를 가리킨다.

## 10. 미정
- [ ] 인물별 기준 그림(대사 초상 정면 무표정) 확정 — 툴 완성 뒤 한 장씩
- [ ] 문서 소품(팩스 · 절연장) 종이색 · 잉크색 규칙
- [ ] UI 일러스트(로딩 화면 등) 구도 규칙
- [ ] 팔레트 제안 값(확정 3색 외) — 장면 검사 결과로 조정
