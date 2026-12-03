# Assets — 튜토리얼 Tripo 발주 (이미지 생성 → 모델)

> ⚠ **2026-12-03부터 색 · 빛 · 비율 · 프롬프트 블록의 원천은 `docs/ArtDirection/ArtDirection.md`(+ `ArtDirection.json`)다.** 이 문서의 프롬프트 꼬리는 그 `propConcept3D` · `characterConcept3D` 블록으로 옮겨졌고, 새 소품은 `docs/AssetPipeline/`(로컬 생성)로 만든다. 아래는 기록이다.

근거: `Scenario_Tutorial.md`의 에셋 열. 이미지 규칙은 `docs/!Guides/Guide_TripoPropAssets.md` §3 · `Guide_TripoEnemyAssets.md` §1-b를 따른다.

## 절차

| 갈래 | 대상 | Tripo 단계 |
|---|---|---|
| **S** (Smart Mesh) | 카메라가 가까이 비추거나 화면 가운데 오는 것 | 이미지 생성 → 모델 생성 → **Smart Mesh** |
| **H** (HD) | 배경에 깔리는 것 | 이미지 생성 → 모델 생성 → **HD Model** |

- 저장: `Assets/06. Models/Props/Tutorial/{이름}.fbx` (캐릭터는 `Assets/06. Models/Tutorial/`). Export는 FBX, 피벗은 바닥 중심.
- **이미지는 3D 렌더처럼 뽑는다** — Tripo는 명암 그라데이션으로 깊이를 읽는다. 셀 룩은 Unity 머티리얼과 필름 룩이 낸다. 그래서 아래 프롬프트에 `cel-shaded` 토큰을 넣지 않는다.
- **빼고 싶은 것은 긍정문으로 적는다** — `no logo` 대신 `blank unmarked surfaces`.
- 글자가 필요한 것(팩스 문면 · 노렌의 「拍子」 · 주차장 「B2」)은 모델에 넣지 않는다 — 텍스처·데칼로 붙인다.

- ⚠ **HD Model 결과물은 개당 약 10만 삼각형이다 — 임포트 전에 감면한다**(Blender Decimate, 배경 소품 300~5,000). 원본 그대로 넣었다가 주차장 · 사무실이 화면 삼각형 900만이 됐다(`docs/Optimization/`). 내보내기는 `bake_space_transform` 끔 · `FBX_SCALE_UNITS`(Tripo 원본의 루트 X 270° 유지).

**공통 꼬리**(모든 소품 이미지 프롬프트 끝):
```
Single object isolated, three-quarter front view from slightly above, the whole object fully visible with margin around it. Soft 3D render with smooth shading gradients and subtle ambient occlusion, flat even studio lighting, sharp focus, realistic real-world proportions, late 1990s Japan, blank unmarked surfaces. Isolated product cutout floating on a pure uniform light grey background that fills the whole frame, no floor, no wall, no horizon line, no cast shadow, nothing behind or under the object.
```
> ⚠ 마지막 문장(바닥·벽·그림자 없음)이 없으면 바닥 그림자 · 벽 · 받침면이 같이 찍혀 모델에 판으로 붙을 수 있다. 1차 생성에서 배관(벽 그림자) · 블라인드 창(배경 비침) · 캐비닛 · 라이터 · 스토퍼 · 세단(바닥) · 술잔(받침면) · 카운터를 이 문장을 붙여 다시 뽑았다.
> 카운터는 높이가 낮게 나와 `bar-height … one point one meters tall` · `tall closed front panel`을 더했다(결과는 L자 카운터). 세단은 `generic unbranded design`을 더했다.

## Tripo로 만들지 않는 것

| 무엇 | 어떻게 |
|---|---|
| 팩스 종이(문면 둘) | Unity 쿼드 + 텍스처 |
| 키캡 UI (`KeyCapPrompt` · `KeyCap_Any` · Space) | UI 스프라이트 |
| 콘크리트 기둥 · 벽 · 바닥 · 주차선 | Unity 프리미티브 + 머티리얼 · 데칼 |
| 노렌 · 외등 | 있음(`Prop_Noren` · `Prop_Lantern`) — 노렌에 「拍子」 텍스처만 |
| 불꽃 · 재 | VFX |

---

## S — Smart Mesh (8)

| # | 이름 | 나오는 샷 | 이미지 프롬프트 (+ 공통 꼬리) |
|---|---|---|---|
| S1 | `Prop_FaxMachine` | 1 · 2 · 26 · 29 클로즈업 | `A compact late-1990s office thermal fax machine with a corded telephone handset resting on its left side, a small grey LCD panel, a row of rubber number keys, a paper feed slot on top and a curved paper output tray at the front. Off-white beige plastic body slightly yellowed with age, dark grey handset and keys.` |
| S2 | `Prop_Walkman` | 5 · 6 클로즈업 | `A late-1990s portable cassette player, slim rectangular metal-and-plastic body slightly larger than a cassette tape, a small transparent window showing the tape inside, a row of five small mechanical buttons along the top edge (play, stop, rewind, fast forward, record), a headphone jack on the side. Dark gunmetal grey body with matte black buttons.` |
| S3 | `Prop_PolaroidCamera` | 23-③ 오가타 손 | `A boxy 1990s instant film camera, chunky rectangular body with a fold-up flash bar on top, a large round lens in the front, a viewfinder window, and a wide film ejection slot below the lens. Matte black plastic body with a pale grey front panel and one red shutter button.` |
| S4 | ~~`Prop_Cassette`~~ **폐기 — Blender로 재제작**(구멍·텍스처 매핑 오류, `Plan_TutorialScenario.md` B-4) | 23-④ 카운터 인서트 · 24 | `A single audio cassette tape lying flat, clear smoky-grey transparent shell showing the two white reels and brown magnetic tape inside, a blank plain white paper label across the top half, five small screws on the front face.` |
| S5 | `Prop_Lighter` | 29 클로즈업 | `A single disposable plastic cigarette lighter standing upright, smooth translucent dark red plastic body with the fuel visible inside, a plain silver metal top with a ridged spark wheel and a small black gas button.` |
| S6 | `Prop_SedanBlack` | 8 와이드 · 18-20 `Cam_Ono` | `A late-1990s Japanese full-size luxury sedan, long boxy four-door body with a long hood, chrome grille and bumpers, square headlights, polished glossy black paint, dark tinted windows, plain chrome wheels. Whole car visible, parked straight.` |
| S7 | `Prop_BarCounter` | 23-② 카운터 와이드 | `A long straight wooden counter of a small Japanese neighborhood bar, about four meters long, thick plain solid wood top with rounded edges, a low shelf ledge behind on the bartender side, a darker wooden front panel with a narrow footrest rail along the bottom. Warm honey-brown polished wood, worn smooth on the top edge, empty.` |
| S8 | `Prop_SakeSet` | 23-② 따르기 | `A small set of Japanese sake ware on a plain wooden tray: one slender ceramic sake flask (tokkuri) and two small round sake cups (ochoko). Matte off-white glazed ceramic with a soft indigo glaze on the flask neck, simple and modest.` |

## H — HD Model (10)

| # | 이름 | 구역 | 이미지 프롬프트 (+ 공통 꼬리) |
|---|---|---|---|
| H1 | `Prop_OfficeDesk` | 사무실 | `A plain grey steel office desk from a 1990s Japanese office, flat laminate top in light grey, a stack of three metal drawers on the right side, open knee space on the left, squared metal edges.` |
| H2 | `Prop_OfficeChair` | 사무실 | `A simple 1990s office swivel chair with a dark grey fabric seat and low backrest, black plastic armrests, a five-star base with small casters.` |
| H3 | `Prop_FilingCabinet` | 사무실 | `A tall grey steel filing cabinet with four drawers, each with a small recessed handle and an empty label holder, squared industrial shape.` |
| H4 | `Prop_BlindWindow` | 사무실 | `A rectangular office window in a plain aluminium frame with horizontal venetian blinds half closed, thin grey metal slats evenly spaced, a pull cord hanging at one side.` |
| H5 | `Prop_FluorescentLight` | 사무실 · 주차장 | `A bare ceiling-mounted fluorescent light fixture with two long white tubes side by side on a narrow white metal base, about one point two meters long, plain industrial design.` |
| H6 | `Prop_CeilingPipes` | 주차장 | `A straight section of ceiling utility pipes for an underground parking garage: three parallel round pipes of different thickness held by simple metal brackets, painted dull grey, one pipe with a faded yellow band.` |
| H7 | `Prop_WheelStop` | 주차장 | `A single concrete parking wheel stop block, long low rectangular shape with chamfered top edges, plain grey concrete with two faded yellow painted stripes.` |
| H8 | `Prop_BarStool` | 술집 (×6) | `A simple round wooden bar stool with four straight legs, a footrest ring between the legs, and a round seat with a thin dark red vinyl cushion, plain and slightly worn.` |
| H9 | `Prop_LiquorShelf` | 술집 | `A plain wooden back-bar shelf unit of a small Japanese bar, three long open shelves holding rows of sake bottles and whisky bottles of different shapes, dark brown and green glass bottles with plain blank paper labels.` |
| H10 | `Prop_RecordPlayer` | 술집 | `An old record player and a reel-to-reel tape recorder sitting side by side on a low wooden cabinet: the turntable with a black vinyl record and a thin tone arm, the tape recorder with two large open reels on its face and a row of chunky silver knobs. Walnut wood and brushed metal.` |

## 캐릭터 — 적 파이프라인 (2)

리그·절단이 걸려 있어 `Guide_TripoEnemyAssets.md` 절차를 따른다(A-pose · 이음매 없는 단일 볼륨 · 무기 없음 · 리그는 Biped). 화면 중심에 오므로 **S**.

**공통 꼬리**(캐릭터 이미지 프롬프트 끝):
```
Full-body front view, standing in A-pose with arms held out at 45 degrees and a clear gap between the arms and the sides, both feet fully visible, empty hands. Soft 3D render with smooth shading gradients and subtle ambient occlusion, flat even studio lighting, plain solid light grey background, sharp focus, orthographic front view.
```

| # | 이름 | 이미지 프롬프트 (+ 캐릭터 꼬리) |
|---|---|---|
| C1 | `Enemy_Ono` | `A nervous Japanese man in his early fifties, a mid-level money broker, slightly heavy build, thinning slicked-back hair, a sweaty round face. A loose grey double-breasted suit from the 1990s with wide shoulders, a white shirt, a loosened dark brown tie, brown leather shoes.` |
| C2 | `Enemy_Guard` | `A Japanese yakuza foot soldier in his late twenties, solid build, short tight punch-perm hair, a hard face. A dark navy shirt with the top buttons open, a black double-breasted jacket with wide shoulders, loose black slacks, black leather shoes.` |
