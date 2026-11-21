# Shaders — 화면 룩 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 12-1. 필름 룩 — 채도 저하 + 외곽 세로선 (AnimeFilmLook)
- **1960~70년대 일본 애니메이션 필름의 느낌 둘이고, 계층이 다르다.** 채도는 URP 색 보정, 세로선만 셰이더다 — 한 셰이더에 묶으면 색 보정을 다시 구현하고 화면 복사 패스(`fetchColorBuffer`)를 켜야 한다.
- **채도는 전용 `FilmLookVolume`**(씬, priority 5)의 `Assets/Settings/FilmLookProfile.asset` → `ColorAdjustments`가 소유한다(Saturation −25 · Contrast +5 · Post Exposure −0.05).
  - **⚠ `Global Volume`(=`SampleSceneProfile`)에 넣으면 안 된다** — 거기엔 `Bloom`·`Tonemapping`·`MotionBlur`가 같이 살아서 §14가 weight로 끄는 순간 그것들까지 꺼진다.
  - **⚠ `DefaultVolumeProfile`에도 넣지 않는다** — 파이프라인 전역이라 곡 선택 씬·탐색 씬(§9)까지 따라온다.
- **세로선은 `Hidden/AnimeFilmScratch` 셰이더 + URP 내장 `FullScreenPassRendererFeature`(이름 `FilmScratch`)가 전부다** — 시간 함수라 셰이더가 `_Time.y`로 푼다(슬롯 × 열 해시). MonoBehaviour는 게임 상태에 반응해야 할 때만 필요하다.
  - **⚠ 화면을 읽지 않는다** — 선만 그려 하드웨어 블렌드로 얹으므로 `Fetch Color Buffer`가 꺼져 있다. 주입 시점은 `AfterRenderingPostProcessing`.
  - **⚠ 피처 이름이 두 렌더러에서 같아야 한다**(`PC_Renderer`·`Mobile_Renderer`) — §14가 **이름으로** 찾아 끈다.
  - 튜닝은 머티리얼 한 곳(`AnimeFilmScratchMaterial`)에 모인다(`_Columns`·**`_ScratchesPerSecond`**·`_FlickerRate`·`_EdgeStart`·`_Intensity`). **⚠ 빈도 노브는 확률이 아니라 초당 줄 수다**(기본 0.6 = 평균 1.7초에 한 줄) — 확률이면 쓸 만한 값이 0.0002대라 손댈 수 없다. **⚠ 해시의 마지막 연산이 곱이면 안 된다** — 균일한 두 값의 곱은 0 근처에 몰려(`P(xy < t) = t(1 - ln t)`) 노브와 실제 빈도가 어긋난다. 외곽 마스크가 화면 중앙을 0으로 두므로 **패턴인풋 주변에는 안 뜬다**.
- **⚠ 판정 단서는 원래 안전하다** — 루트 Canvas가 `ScreenSpaceOverlay`(§7-5)라 포커스 링·HUD는 포스트 프로세싱과 풀스크린 패스보다 뒤에 그려진다.
- **⚠ 히트스톱(§7-3)에 세로선이 안 언다** — `_Time`은 `timeScale` 밖이고, 필름 긁힘은 화면(영사기)의 사건이라 안 어는 것이 맞다.
- **⚠ 마무리 실루엣(§14) 동안 둘 다 꺼진다** — 안 끄면 채도 저하가 실루엣의 빨강을 바래게 해 채도 값과 실루엣 색이 짝이 된다.
- **툰 단색화는 셋째 층이다** — `Hidden/AnimeToonPosterize` + `FullScreenPassRendererFeature`(이름 `ToonPosterize`). **조명을 다시 계산하지 않고 이미 계산된 화면의 밝기를 N단계로 자른다**(기본 8). 그래서 머티리얼·라이트·베이크 GI·에셋팩 셰이더가 그대로다.
  - **⚠ 피처 리스트 순서가 곧 설계다**: `ToonPosterize` → `FilmScratch`. 둘 다 `AfterRenderingPostProcessing`이라 **순서를 정하는 것이 리스트뿐**이고, 뒤집히면 필름 긁힘까지 계단화된다.
  - **⚠ `Fetch Color Buffer`가 세로선과 반대로 켜져 있다** — 화면을 **읽어서 고쳐 쓴다**. 전체 화면 복사 1회가 이 기능의 유일한 실질 비용이다.
  - **⚠ 자르기 전에 지각 공간으로 옮긴다**(`LinearToSRGB` → 양자화 → `SRGBToLinear`). 이 시점의 화면 값은 **선형**이라 그냥 자르면 **화면이 통째로 검어진다**.
  - `_PosterizeRGB`(채널별 자르기)는 기능만 남기고 **꺼 둔다** — 어두운 구간에서 색조가 무너진다.
  - **⚠ §14는 이 층을 안 끈다** — 실루엣 화면은 이미 단색이고, 끄면 그 경계에서 룩이 튄다.
- **⚠ 머티리얼마다 툰 셰이더를 다는 길은 비싸다** — 이관 대상이 ~140개(URP/Lit 81 · `HS_Blend_CG` 41 · `HS_Blend_TwoSides` 21)이고, 기존 `Custom/CelShader`는 **쓰는 머티리얼이 0개**인 데다 `GetMainLight()`만 봐서(추가 라이트·라이트맵·앰비언트를 안 읽는다) 드롭인이 아니다. 물체마다 다른 음영 단계가 필요할 때만 여는 문이고, 두 층은 겹쳐도 충돌하지 않는다.
- 상세: `docs/AnimeFilmLook/`
