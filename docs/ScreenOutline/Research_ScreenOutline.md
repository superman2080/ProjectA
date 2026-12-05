# Research — 화면 공간 외곽선 (ScreenOutline)

> 목적: 3D 화면에 2D 규칙(`docs/ArtDirection/ArtDirection.md` §3 "굵고 일정한 외곽선")을 **모든 물체에 같은 굵기로** 입힌다. 머티리얼은 바꾸지 않는다.
> 출발점: `docs/AssetPipeline/Plan_AssetPipeline.md`의 결정 사항 2 — 물체마다 툰 셰이더 · 외곽선을 다는 대신 화면 한 곳에서 처리하기로 했다(2026-12-03 사용자 결정).

## 1. 방식
- **화면 공간 외곽선** = 장면을 다 그린 뒤 풀스크린 패스 하나가 픽셀마다 이웃 픽셀의 **깊이**와 **노멀**을 비교해, 차이가 큰 곳을 선으로 칠한다.
  - 깊이 차이 → 물체와 뒤의 경계(실루엣 선)
  - 노멀 차이 → 같은 물체 안의 꺾인 모서리(안쪽 선)
- 지금 있는 `Custom/CelOutline`(노멀 방향으로 부풀린 사본의 뒷면을 그리는 방식)과 다르다 — 그쪽은 물체마다 패스가 필요하고, 노멀이 끊긴 곳에서 선이 갈라지며, 안쪽 선이 없다.

## 2. 지금 렌더러 (`Assets/Settings/PC_Renderer.asset` · `Mobile_Renderer.asset`)

### 2-1. PC 피처 리스트(순서 = 실행 순서가 같은 주입 시점 안에서의 순서)
| # | 이름 | 종류 | 시점 | 켜짐 | 비고 |
|---|---|---|---|---|---|
| 1 | `ScreenSpaceAmbientOcclusion` | SSAO | — | 켜짐 | **Source = DepthNormals** → 노멀 버퍼를 이미 만든다 |
| 2 | `CharacterOutline` | RenderObjects(레이어 8) | AfterOpaque(300) | 꺼짐 | — |
| 3 | `AmbushOutline` | RenderObjects(레이어 9 `AmbushOutline`) | 300 | 켜짐 | 기습 강조(§11-8). 주황빛 빨강(1, 0.35, 0.25) · 굵기 0.035 · 깊이 안 씀 |
| 4 | `WatercolorFx` | 외부 팩(Watercolor) | — | 켜짐 | |
| 5 | `FlowFx` | 외부 팩 | 600 | 켜짐 | |
| 6 | `FinaleBackground` | | | 꺼짐 | §14가 켠다 |
| 7 | `FinaleActors` | | | 꺼짐 | §14가 켠다 |
| 8 | `ToonPosterize` | FullScreenPass | 600 | 켜짐 | `fetchColorBuffer` 1 |
| 9 | `FilmScratch` | FullScreenPass | 600 | 켜짐 | `fetchColorBuffer` 0, §14가 끈다 |

- 렌더링 모드: PC = Forward+(2), Mobile = Forward(0).
- `PC_RPAsset`: `m_RequireDepthTexture` 1 · `m_RequireOpaqueTexture` 1 — **깊이 버퍼는 이미 있다.**
- **Mobile 렌더러에는 SSAO가 없다** → 노멀을 쓰면 Mobile에서만 노멀 사전 패스(DepthNormals prepass)가 새로 돈다.

### 2-2. 지켜야 할 규칙(`Assets/Shaders/CLAUDE.md` §12-1)
- 피처 이름이 두 렌더러에서 같아야 한다(§14가 이름으로 찾아 켜고 끈다 — `FinaleSilhouetteDirector`의 `scratchFeatureName`처럼).
- 같은 주입 시점(600)에서는 **리스트 순서가 곧 설계**다. 지금 `ToonPosterize` → `FilmScratch`.
- 화면을 읽지 않고 선만 얹을 수 있으면 `fetchColorBuffer`를 끈다(`FilmScratch`처럼 하드웨어 블렌드) — 전체 화면 복사 1회를 아낀다.
- 판정 단서(포커스 링 · HUD)는 루트 Canvas가 `ScreenSpaceOverlay`라 풀스크린 패스보다 뒤에 그려진다 → 외곽선이 덮지 않는다.

## 3. 다른 시스템과 겹치는 곳
- **기습 강조**(§11-8): 주황 테두리는 깊이를 안 쓰므로(`enableWrite` 0) 깊이 경계는 몸의 실제 실루엣이다. 화면 외곽선은 몸 경계에 어두운 선, 주황 띠는 그 바깥에 남는다 → 서로 안 지운다. 색이 달라(어두운 선 vs 주황) 신호가 묻히지 않는다. 실제 화면 확인 필요.
- **마무리 실루엣**(§14): 배우는 검정, 배경은 단색이 된다. 외곽선이 켜져 있으면 실루엣 위에 선이 겹친다 → `FilmScratch`처럼 §14 동안 끈다(이름으로).
- **반투명**(이펙트 · 파티클 · 절단 디졸브)은 깊이를 안 써서 선이 안 생긴다 — 이펙트에 선이 없는 편이 맞다.
- **캐릭터 VRM(MToon)**: MToon은 자체 외곽선 기능이 있다. 키라 · 오노 재질에서 켜져 있는지 **확인 필요**(에디터 미연결로 못 봤다). 켜져 있으면 선이 두 겹이 된다.
- **하늘**: 깊이가 최대인 곳은 비교에서 뺀다(하늘과 먼 배경 경계에 선이 안 생기게, 또는 생기게 — 결정 사항).

## 4. 알려진 함정
- **선이 너무 많아진다**: 고해상 형상 · 노멀 맵의 잔굴곡도 "꺾인 모서리"로 읽힌다. URP DepthNormals 패스는 Lit 재질의 노멀 맵을 반영한다 → 노멀 임계값을 각도로 두고(예: 40° 이상만) 조정한다.
- **깊이 차이는 거리에 비례해 커진다**: 고정 임계값이면 먼 곳 바닥 경사 전체가 선이 된다 → 깊이 차이를 그 픽셀 깊이로 나눈 **상대값**으로 판정한다.
- **선 굵기**: 픽셀 단위라 해상도가 오르면 가늘어진다 → 화면 높이 기준 비율로 둔다(1080p에서 1.5~2px).
- **포스터화 순서**: 외곽선을 `ToonPosterize`보다 앞에 두면 선 색도 같이 단계화된다(어두운 색이라 거의 변화 없음). 뒤에 두면 선 경계의 안티에일리어싱이 그대로 남는다. 선의 부드러움을 남기려면 뒤, 화면 통일을 우선하면 앞.

## 5. 정리
- 깊이는 이미 있고, PC는 노멀도 이미 있다(SSAO). **추가 비용 = 풀스크린 패스 1회**(PC), Mobile은 + 노멀 사전 패스.
- 구현은 `Hidden/AnimeToonPosterize`·`Hidden/AnimeFilmScratch`와 같은 방식(셰이더 + `FullScreenPassRendererFeature`)이라 새 C# 코드 없이 된다. §14에서 끄는 이름 하나만 `FinaleSilhouetteDirector`에 더한다.
