# Plan — 화면 공간 외곽선 (ScreenOutline)

> 근거: `Research_ScreenOutline.md`. 셰이더 1개 + 두 렌더러에 같은 이름의 `FullScreenPassRendererFeature` 1개 + §14에서 끄는 이름 1개. 머티리얼 · 에셋은 건드리지 않는다.

## 단계

- [x] **Step 1: 셰이더 `Hidden/AnimeScreenOutline`** (`Assets/Shaders/AnimeScreenOutline.shader`)
  - 입력: 깊이(`DeclareDepthTexture.hlsl`) · 노멀(`DeclareNormalsTexture.hlsl`).
  - 판정: 이웃 4픽셀(대각 십자)과 비교 — 선형 깊이 차이 / 그 픽셀 깊이 > `_DepthThreshold`면 실루엣 선, 노멀 사이 각 > `_NormalAngle`(기본 40°)이면 안쪽 선. 하늘(최대 깊이)은 뺀다.
  - 출력: 화면을 읽지 않고 선 픽셀만 `_LineColor`(기본: 팔레트의 거의 검정 남색)로, 알파 블렌드(`fetchColorBuffer` 끔).
  - 노브(머티리얼 한 곳 `AnimeScreenOutlineMaterial`): `_LineColor` · `_LineWidth`(화면 높이 비율, 1080p 기준 1.5px) · `_DepthThreshold` · `_NormalAngle` · `_FadeStart`/`_FadeEnd`(먼 곳 선 흐리게) · `_Intensity`.

- [x] **Step 2: 렌더러 피처 `ScreenOutline`** — `PC_Renderer` · `Mobile_Renderer` 둘 다, **같은 이름**
  - `FullScreenPassRendererFeature`, 주입 `AfterRenderingPostProcessing`(600), requirements = Depth + Normal, `fetchColorBuffer` 끔.
  - 순서: `… FinaleActors` → **`ScreenOutline`** → `ToonPosterize` → `FilmScratch` (화면 통일 우선 — 선도 포스터화를 거친다).
  - Mobile은 노멀 사전 패스가 새로 돈다 — Step 5에서 재고, 비싸면 Mobile만 깊이 전용(실루엣 선만)으로 낮춘다.

- [x] **Step 3: 마무리 실루엣(§14)에서 끄기**
  - `FinaleSilhouetteDirector`에 `outlineFeatureName = "ScreenOutline"` 필드 하나를 더하고, `FilmScratch`와 같은 자리(실루엣 켜짐 → 끔, 꺼짐 → 원복)에서 같이 끈다.

- [x] **Step 4: 캐릭터 · 기습 확인**
  - 결과(2026-12-03): 키라 · 오노 · 오가타 MToon 외곽선 **전부 꺼짐** → 두 겹 없음. 기습 강조는 `BattleScene`에서 확인 남음.
  - 키라 · 오노 VRM(MToon) 재질의 자체 외곽선 상태 확인 — 켜져 있으면 화면 외곽선과 두 겹인지 보고, 두 겹이면 MToon 쪽을 끄는 대신 **보고만** 하고 사용자 결정을 받는다(재질 변경이라 범위 밖).
  - 기습 강조(주황 띠)가 어두운 선과 함께 또렷한지 `BattleScene`에서 스크린샷.

- [x] **Step 5: 튜닝 · 측정** — QA(`QA_ScreenOutline.md`): 선 생성 · 하늘 경계 없음 · 판정 UI 안 덮음 · 기습 주황 띠 유지 확인. GPU(에디터, 3840×2160) 켬 7.82ms / 끔 7.52ms ≈ +0.30ms(참고값). 남은 관찰: 좁은 네온 간판 글자에 선이 겹침(OBS-1) · 검은 실루엣 위 남색 선이 거의 안 보임(OBS-2). Mobile · 빌드 측정은 안 함
  - 장면 3곳(`Tutorial` 주차장 · 술집 탐색 · `BattleScene`)에서 켬/끔 스크린샷 비교 → 임계값 · 굵기 조정. 잔굴곡에 선이 몰리는 소품이 있으면 기록(에셋 파이프라인의 노멀 맵 세기와 같이 본다).
  - GPU 프레임 시간 켬/끔 비교(`docs/Optimization` 측정 방법).

- [x] **Step 6: 문서**
  - `Assets/Shaders/CLAUDE.md` §12-1에 넷째 층(외곽선)과 순서 · 함정 몇 줄. 루트 CLAUDE.md 표는 §12-1 그대로(위치 변화 없음).

## 결정 (2026-12-03 확정 — 추천안대로)
1. **하늘 경계에는 선을 안 그린다**(먼 건물 실루엣이 하늘에 붙어 지저분해진다).
2. **캐릭터에도 넣는다**(셀 애니메이션은 인물에 선이 있다). MToon 외곽선과 겹치면 Step 4에서 다시 묻는다.
3. **선 색은 팔레트의 거의 검정 남색**(순검정 아님). 정확한 값은 아트 디렉션 팔레트를 따른다.

## 후속 (2026-12-03, 사용자 요청)
- **얼굴 안쪽 선 제거**: 얼굴 렌더러에 스텐실 표시(`ScreenOutlineFaceMask` + `Hidden/ScreenOutlineFaceMask`), 외곽선 셰이더가 표시된 픽셀을 건너뛴다, 두 렌더러 `ScreenOutline` 피처에 Bind Depth-Stencil 켬. 확인: 플레이 중 키라 · 오가타 얼굴 근접 렌더에서 표시 켬/끔 차이가 얼굴 안쪽 선(눈 · 코 · 볼 · 귀)뿐(화면의 0.5~0.6%), 몸 · 머리카락 · 얼굴 윤곽 선은 그대로.
