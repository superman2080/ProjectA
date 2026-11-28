# Guide — 로컬 SD(reForge)로 게임 이미지 만들기

근거: `docs/AIArtWorkflow/Research_AIArtWorkflow.md`

> **먼저 `docs/ArtDirection/ArtDirection.md`(그림 규칙)를 읽는다.** 인물 일러스트 · 대사 초상은 수동 절차 대신 `Tools/Character Shot Studio`(`Guide_CharacterShotStudio.md`)를 쓴다 — 이 문서는 그 밖의 그림(배경 · 소품 · 아이콘)과 수동 실험용이다.

## 0. 실행
`C:\Program Files\Stable Diffusion\stable-diffusion-webui-reForge\webui-user.bat` → 브라우저 `http://127.0.0.1:7860`

## 1. 기본 설정 (매번 확인)
| 항목 | 값 |
|---|---|
| 체크포인트 | 애니 캐릭터 `waiANIPONYXL_v140` · 눈/얼굴 `hassakuXLPony` |
| Clip skip (상단) | **2** (Pony 권장) |
| Sampler | Euler a (또는 DPM++ 2M, Karras) |
| Steps / CFG | 25~30 / 6~7 |
| 크기 | 세로 832×1216 · 가로 1216×832 · 정사각 1024×1024 |
| Hires. fix | 1.5배, Upscaler `R-ESRGAN 4x+ Anime6B`, Denoising 0.35~0.45 |

## 2. 프롬프트 프리셋 (Styles)
프롬프트 칸 아래 **Styles**에서 고른다. 프리셋이 품질 태그·부정 프롬프트를 채우고, **내가 쓴 프롬프트는 `{prompt}` 자리에 들어간다** → 무엇을 그릴지만 쓰면 된다.

| 프리셋 | 용도 | 프롬프트 예 |
|---|---|---|
| `Game_Character` | 캐릭터 일러스트 | `1girl, black hair, school uniform, holding katana, night city, rain` |
| `Game_CharacterSheet` | 캐릭터 설정화(앞/옆/뒤) | `1girl, long coat, katana sheath on back` |
| `Game_Environment` | 배경·장소 컨셉 | `parking garage, concrete, fluorescent light, night, 1990s japan` |
| `Game_Icon` | UI 아이콘 | `katana, glowing blade` |
| `Game_Prop` | 소품(종이·팩스 등) | `old fax paper, crumpled, office desk` |
| `Game_Keyart` | 로딩 화면·키 비주얼 | `1girl, katana, slashing, neon city, from below` |

- 모든 프리셋은 `rating_safe`를 넣고 성인 등급 태그를 부정 프롬프트로 뺀다(게임 에셋용).
- 원본 `styles.csv`는 `styles.csv.before-game-presets`로 백업돼 있다.

## 3. 현업 방식 — Unity 화면을 밑그림으로 (ControlNet)
구도·원근·포즈를 내가 정하고 AI에게는 칠만 맡기는 방식이다.

1. Unity에서 원하는 구도로 Game View 캡처(블록아웃·회색 모델이어도 된다).
2. txt2img 아래 **ControlNet Unit 0** → 이미지 넣기 → `Enable` · `Pixel Perfect` 켜기.
3. 목적에 맞게 고른다.

| 목적 | Preprocessor | Model | Weight |
|---|---|---|---|
| 배경 구도·원근 유지 | `depth_anything` 또는 `depth_marigold` | `xinsir_depth_sdxl` | 0.6~0.8 |
| 윤곽선 그대로 | `canny` | `xinsir_canny_v2_sdxl` | 0.5~0.7 |
| 캐릭터 포즈만 | `dw_openpose_full` | `xinsir_openpose_sdxl` | 0.7~1.0 |
| 러프 스케치 → 완성 | `none`(흰 바탕 검은 선) | `xinsir_anime_painter_sdxl` | 0.7~0.9 |

- 이미지 크기를 캡처 비율에 맞춘다. 처음 실행 때 전처리기 모델이 자동으로 내려받아진다.
- Weight가 너무 높으면 그림이 딱딱해지고, 낮으면 구도가 무너진다. `Ending Control Step`을 0.6~0.8로 내리면 디테일이 자연스러워진다.
- ⚠ Pony 계열과의 호환은 공식 보증이 없다 — 결과가 깨지면 Weight를 낮춘다.

### 3-1. 검증된 레시피 — 키라 모델 렌더로 일러스트 (2026-11-28 테스트)
1. 모델 캡처: `unity command eval_file --file docs/AIArtWorkflow/CapturePrefabRender.cs` — 열린 씬을 건드리지 않고 프리뷰 씬에서 `Player_KiraGirl`을 832×1216 회색 배경으로 찍는다(임시 폴더 `kira_render.png`).
2. 생성: `docs/AIArtWorkflow/kira_controlnet_example.py`(WebUI를 `--api`로 켜 둔 상태).
   - **배경 있는 일러스트**: txt2img + canny(0.65, 끝 0.8) + depth(0.5, 끝 0.7) + ADetailer. 포즈·실루엣은 모델 그대로, 배경은 프롬프트대로.
   - **모델 충실한 단독 그림**: img2img(렌더를 그대로 넣고 Denoising 0.55) + canny(0.7). 색까지 모델과 같다.
3. ⚠ txt2img는 색을 모른다 — 다리·머플러 색이 바뀌면 `(black pantyhose:1.3)`처럼 색에 가중치를 주고 틀린 색을 부정 프롬프트에 넣는다.

## 4. 얼굴·손 자동 보정 (ADetailer)
생성 패널 아래 **ADetailer** → `Enable`.
- 1번 모델 `face_yolov8n.pt`(얼굴), 2번 탭 `hand_yolov8n.pt`(손). 첫 사용 때 자동 다운로드.
- 작은 얼굴(전신·원경)이 뭉개질 때 특히 효과가 크다.

## 5. 일부만 고치기 (img2img › Inpaint)
- 망가진 부분만 칠하고 다시 생성. `Masked content: original`, Denoising 0.4~0.6, `Inpaint area: Only masked`.
- 생성 결과는 바로 쓰지 말고 **덧칠(페인트오버)로 마무리**한다 — 현업 기준 최종 단계.

## 6. 팁
- 일본어 간판·문서 글자는 AI가 못 쓴다 → 글자 없는 상태로 뽑고 나중에 얹는다.
- 같은 캐릭터를 여러 장: 시드 고정 + 같은 프롬프트, 또는 ControlNet `ip-adapter`(내장)로 기준 이미지를 참조한다. 완전히 맞추려면 캐릭터 LoRA를 학습해야 한다.
- 텍스처(이음매 없는 타일)는 Pony가 약하다 — 필요하면 별도 SDXL 체크포인트를 추가한다.

## 7. 출시 전 체크
- 쓴 체크포인트·LoRA의 **상업적 이용 라이선스 원문** 확인(커뮤니티 모델은 제각각). ControlNet 4종은 Apache-2.0.
- 스팀 등록 시 AI 생성 콘텐츠 사용 여부 고지.
