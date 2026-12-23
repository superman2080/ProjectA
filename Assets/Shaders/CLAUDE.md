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
  - **⚠ PC_Renderer에서는 `BeforeRenderingPostProcessing`(톤매핑 · 색 보정 앞)에 찍힌다**(2026-12-03). 톤매핑이 끝난 화면을 텍스처 색으로 나누면 나눗셈이 안 맞아 텍스처 얼룩이 빛 값에 섞이고, 단계 경계가 물결처럼 흔들린다(Garage 데크 천장 — 라이트맵을 다시 구워도 그대로였고, 이 자리로 옮기자 곡선이 됐다). 그래서 블룸 · 톤매핑 · 채도 저하가 계단 위에 걸리고, 외곽선 · 긁힘(`AfterRenderingPostProcessing`)은 자연히 그 뒤다. 이 시점의 값은 HDR이라 1을 넘는 밝기는 자르지 않는다. ⚠ Mobile_Renderer는 아직 옛 자리(`AfterRenderingPostProcessing`, 리스트에서 `FilmScratch`보다 앞이어야 함)다.
  - **⚠ `Fetch Color Buffer`가 세로선과 반대로 켜져 있다** — 화면을 **읽어서 고쳐 쓴다**. 전체 화면 복사 1회가 이 기능의 유일한 실질 비용이다.
  - **⚠ 자르기 전에 지각 공간으로 옮긴다**(`LinearToSRGB` → 양자화 → `SRGBToLinear`). 이 시점의 화면 값은 **선형**이라 그냥 자르면 **화면이 통째로 검어진다**.
  - `_PosterizeRGB`(채널별 자르기)는 기능만 남기고 **꺼 둔다** — 어두운 구간에서 색조가 무너진다.
  - **⚠ 빛만 자른다**(`_LightOnly`, 시제품 2026-12-03). 화면 색 = 텍스처 색 × 빛이라 화면 밝기를 자르면 **텍스처 얼룩이 단계 경계가 된다**(경계가 빛 모양이 아니라 얼룩 모양, 어두운 평면에서는 점으로 흩어진다 — Garage 바닥). `SceneAlbedoFeature`(Effect/, `AfterRenderingOpaques`)가 불투명 물체를 `Hidden/SceneAlbedo`로 한 번 더 그려 텍스처 색 버퍼 `_SceneAlbedoTexture`를 만들고(카메라 깊이에 맞는 면만), 포스터화가 화면 색을 그것으로 나눠 빛만 자른 뒤 다시 곱한다. 알베도가 없는 픽셀(하늘 · 인물 MToon · 모르는 셰이더)은 예전처럼 화면 밝기를 자른다.
    - **⚠ 오버라이드 셰이더의 속성은 `UnityPerMaterial` 안에 있어야 원래 머티리얼 값을 받는다**(밖에 두면 SRP 배처가 안 넘긴다). **원래 셰이더에 없는 속성은 0으로 온다**(Properties 기본값이 아니다) — 그래서 셰이더 판별은 그 셰이더에만 있고 늘 0보다 큰 속성으로 한다(MToon `_ShadingToonyFactor` · UTS `_BaseColor_Step` · TSP `_AlphaCutoff` · Lit `_BaseColor.a`, 이 순서 — TSP 머티리얼에 옛 `_BaseColor`가 남아 있다). 새 셰이더 계열은 이 판별에 한 줄 더한다.
    - `_LightRange`(기본 2) 위의 빛(네온 · 발광 · 강한 반사)은 안 자른다 — 자르면 위 단계에 눌려 어두워진다.
    - 단계를 고를 빛 값은 주변 17탭(두 겹 고리, 바깥 = 2 x `_LightBlur`) 평균이다(`_LightBlur` 기본 6 · `_LightBlurRange` 기본 1밴드). 섞는 이웃은 같은 물체 면(알베도 있음 · 선형 깊이 5% 안쪽)이고 빛 차가 `_LightBlurRange` 밴드 안쪽인 탭이다 — 기준을 좁히면(예전 1/3밴드) 경계 근처에서 이웃이 다 빠져 효과가 없다. 깊이를 읽으므로 피처 requirements = Depth(외곽선이 이미 만든다).
    - ⚠ **PC_Renderer에만 있다.** 피처를 코드로 끄면 `_SceneAlbedoReady`가 1로 남아 지난 텍스처를 읽는다(인스펙터 토글은 `Create`가 0으로 돌린다). 마무리 실루엣(§14) 화면과의 상호작용은 확인 전.
  - **인물 얼굴은 건너뛴다**(2026-12-23) — 피부의 홍조 그라데이션이 단계로 끊겨 얼룩이 됐다. 외곽선과 같은 얼굴 스텐실(비트 64, `ScreenOutlineFaceMask`)을 `NotEqual`로 보므로 **두 렌더러의 `ToonPosterize`도 Bind Depth-Stencil이 켜져 있어야 한다**. 스텐실은 플레이 중에만 붙어 편집 화면에는 얼룩이 보인다. 실루엣(§14) 인물은 검정이라 얼굴만 달라 보이지 않는다.
  - **⚠ §14는 이 층을 안 끈다** — 실루엣 화면은 이미 단색이고, 끄면 그 경계에서 룩이 튄다.
- **외곽선은 넷째 층이다** — `Hidden/AnimeScreenOutline` + `FullScreenPassRendererFeature`(이름 `ScreenOutline`, docs/ScreenOutline). 장면을 다 그린 뒤 대각 이웃의 **선형 깊이 상대 차이**(실루엣)와 **노멀 사이 각**(안쪽 선)으로 경계를 찾아 선 픽셀만 얹는다 — 머티리얼 · 에셋은 그대로라 기존 소품 · 외부 팩 · 새 모델이 같은 굵기로 선을 얻는다.
  - **⚠ 순서**: `… FinaleActors` → **`ScreenOutline`** → `FilmScratch`(PC는 `ToonPosterize`가 후처리 앞이라 선은 포스터화를 안 거친다 · Mobile은 `ScreenOutline` → `ToonPosterize` → `FilmScratch`). 두 렌더러에서 이름이 같다.
  - **⚠ 화면을 읽지 않는다**(`Fetch Color Buffer` 끔, 알파 블렌드). requirements = Depth | Normal — PC는 SSAO(Source = DepthNormals)가 노멀을 이미 만들어 추가 사전 패스가 없고, **Mobile은 노멀 사전 패스가 새로 돈다**.
  - **⚠ 하늘(깊이 최대)이 샘플에 하나라도 끼면 선을 안 그린다** — 먼 건물 실루엣이 하늘에 붙지 않게.
  - 굵기는 **1080p 기준 픽셀**(`_LineWidth`)이라 해상도가 바뀌어도 화면 대비 같다. 먼 곳은 `_FadeStart`~`_FadeEnd`(m)로 흐려진다. 선 색은 아트 디렉션 팔레트 `outline`(`#10131C`) — 순검정 바닥(`#0A0A0A`) 위에서는 **선이 바닥보다 살짝 밝은 남색으로 보인다**(어둠 속 실루엣이 읽히는 쪽으로 의도된 값).
  - **⚠ §14가 노출 동안 끈다**(`FinaleSilhouetteDirector.outlineFeatureName`, 긁힘과 같이 부호 반대) — 실루엣 위에 선이 겹치지 않게.
  - 인물 VRM의 MToon 자체 외곽선은 전부 꺼져 있다(2026-12-03 확인) — 켜면 선이 두 겹이 된다.
  - **얼굴 안쪽에는 선을 긋지 않는다**(2026-12-03 사용자 결정 — 눈 · 코 · 입 굴곡까지 선이 생겨 과했다). `ScreenOutlineFaceMask`(Effect/, 런타임 정적 · 씬 로드마다)가 VRM 얼굴(`Head` 렌더러의 `Material_head` 서브메시)에 스텐실 비트 64를 찍고(`Hidden/ScreenOutlineFaceMask` · `04. Datas/Resources/ScreenOutlineFaceMask.mat`, 색 · 깊이 안 씀), 외곽선 셰이더는 그 픽셀을 건너뛴다(`Stencil Comp NotEqual` — **피처의 Bind Depth-Stencil이 켜져 있어야 한다**). 얼굴 윤곽은 배경 쪽 픽셀에서 그대로 그려진다. 얼굴이 마지막 서브메시면 재질을 한 장 덧붙이고(표정 블렌드셰이프까지 정확), 아니면(오가타: 얼굴 0번 · 장신구 1번) 같은 메시 · 뼈대의 숨은 사본 렌더러(`FaceMaskProxy`, 블렌드셰이프 따라감)가 얼굴만 찍는다. ⚠ 이름 규칙에 기댄다 — 다른 얼굴 모델이 생기면 `FaceSubmesh`에 더한다. 한냐 적(가면, 몸과 한 메시)은 대상이 아니다.
  - 튜닝은 머티리얼 한 곳(`AnimeScreenOutlineMaterial`): `_LineColor` · `_LineWidth` · `_DepthThreshold` · `_NormalAngle` · `_FadeStart/_FadeEnd` · `_Intensity`.
- **⚠ 머티리얼마다 툰 셰이더를 다는 길은 비싸다** — 이관 대상이 ~140개(URP/Lit 81 · `HS_Blend_CG` 41 · `HS_Blend_TwoSides` 21)이고, 기존 `Custom/CelShader`는 **쓰는 머티리얼이 0개**인 데다 `GetMainLight()`만 봐서(추가 라이트·라이트맵·앰비언트를 안 읽는다) 드롭인이 아니다. 물체마다 다른 음영 단계가 필요할 때만 여는 문이고, 두 층은 겹쳐도 충돌하지 않는다.
- 상세: `docs/AnimeFilmLook/`
