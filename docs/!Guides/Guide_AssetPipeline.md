# Guide_AssetPipeline — 소품을 무료 · 로컬로 만들기

> 설계: `docs/AssetPipeline/`. 색 · 비율 · 프롬프트의 원천은 `docs/ArtDirection/ArtDirection.md`(+ `ArtDirection.json`).
> 전부 이 PC에서 돈다(외부 서비스 · 유료 크레딧 없음, 컨셉 이미지가 밖으로 나가지 않는다).

> ⚠ **기존 Tripo 소품(`06. Models/Props/Tutorial` 등)은 교체하지 않는다** — 이 파이프라인은 이후 새로 만드는 소품에만 쓴다(2026-12-03).

## 0. 무엇으로 만들지부터 (출처 결정 순서)
1. **있는 것** — 식물 · 조경 · 일본풍은 `Assets/99. External Assets/Stylized Asia RG`, 그 밖에 기존 팩 · Poly Haven(CC0, Blender MCP 패널에서 켬).
2. **상자 · 원통 조합으로 충분하면 Blender 직접** — `simple_box.py`(주차 멈춤턱 · 블록 · 상자). ⚠ 생성 모델은 단순한 긴 막대를 쐐기로 읽는다(시범의 주차 멈춤턱).
3. **고유한 물건만 로컬 생성** — 아래 1~5.

## 역할별 예산 (`Tools/AssetPipeline/props.json` `budgets`)
| 역할 | 삼각형 | 텍스처 |
|---|---|---|
| near(가까이 · 클로즈업) | 12,000 | 1024 |
| mid(중간) | 3,500 | 512 |
| background(배경) | 800 | 256 |

## 설치 (PC당 한 번)
- **TripoSG**: `C:\AI\TripoSG`(공식 저장소, MIT). `uv venv --python 3.10 .venv` → PyTorch cu124 → `requirements.txt`에서 `diso`만 빼고 설치 + `rembg[cpu]`.
  - 윈도우용 수정 2곳(저장소 밖 로컬 수정): `triposg/inference_utils.py`의 `from diso import DiffDMC`를 flash 디코더 함수 안으로 옮김, `scripts/inference_triposg.py`에 `use_flash_decoder=False`. `diso`는 윈도우용 빌드가 없다.
  - 가중치는 첫 실행에 `pretrained_weights/`로 받는다(약 6GB).
- **컨셉 이미지 모델**: 로컬 WebUI(`C:\Program Files\Stable Diffusion\stable-diffusion-webui-reForge`)에 **`sd_xl_base_1.0`**(Stability AI 공식, CreativeML Open RAIL++-M). ⚠ Pony 계열 체크포인트는 물건 대신 사람 · 차를 그린다(시범에서 확인).
- **배경 제거**: rembg IS-Net(`isnet-general-use`, Apache-2.0) — 첫 실행에 `~/.u2net`으로 받는다. TripoSG의 RMBG-1.4(라이선스 확인 필요)는 쓰지 않는다.
- **Blender 5.3**(헤드리스로 쓴다).

## 1개 소품 만들기
작업 폴더(기본 `C:/AI/AssetPipelineWork/<이름>/`)는 저장소 밖이다.

1. `props.json`에 항목 추가 — `name` · `tier` · `longest`(실측 가장 긴 변, m) · `description`(물건만, 톤은 JSON 블록이 붙인다) · `tags`(짧은 태그).
2. **컨셉** — WebUI를 API 모드로 켜고(`venv/Scripts/python.exe launch.py --no-half-vae --api --skip-install`):
   `python Tools/AssetPipeline/concept.py --only Prop_X --seeds 3`
   → `concept_<seed>_raw.png` 중 하나를 골라 **`concept_source.png`로 복사**한다(바닥 · 사람 · 잘린 물건이 없는 것).
3. **형상** — WebUI의 모델을 내린다(`POST /sdapi/v1/unload-checkpoint`, 12GB에 둘이 같이 안 올라간다):
   `C:/AI/TripoSG/.venv/Scripts/python.exe Tools/AssetPipeline/shape.py --only Prop_X` (소품당 약 1.5분)
4. **정리 · 색 · 굽기** —
   `"C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --factory-startup --python Tools/AssetPipeline/bake.py -- --prop Prop_X` (약 1분)
   → `Assets/06. Models/Props/Pipeline/Prop_X/`에 FBX · `_Base.png` · `_Normal.png` · `_report.json`.
   - 단순 형상: `blender ... --python Tools/AssetPipeline/simple_box.py -- --name Prop_X --size 1.6 0.16 0.12 --bevel 0.025 --color concrete`
5. **Unity** — 메뉴 `Tools/Asset Pipeline/Setup Imported Props`(URP/Lit · 기본색 · 노멀 · 광택 0 머티리얼 + 프리팹). 검사: `python Tools/ArtCheck/art_check.py --mode image "Assets/06. Models/Props/Pipeline"`.

## 무엇을 하는가 (`bake.py`)
- 가장 큰 덩어리만 남김 → 실측 크기 · 피벗 바닥 중심 → 예산까지 감면 → Smart UV.
- **색**: 컨셉은 3/4 시점이라, 메시 실루엣과 이미지 알파를 비교해 시점을 찾는다(`_report.json`의 `view.iou` — 0.8 미만이면 색 위치가 어긋날 수 있다). 보이는 면은 이미지에서 색을 읽고, 안 보이는 면은 가장 가까운 면을 따른다 → 색을 3덩어리로 묶어 **팔레트의 표면색(base · mid)으로 스냅**(Lab, 밝기 가중 0.35 — 그늘 · 하이라이트가 한 재질을 둘로 쪼개지 않게) → 얼룩 제거(이웃 다수결 + 표면의 3% 미만 조각 병합).
- **노멀 맵**은 고해상 원본에서 굽는다 — 감면으로 깎인 굴곡이 보인다.

## 알려진 한계
- 빨강 · 노랑 부분은 **바랜 적갈색 · 바랜 노랑**(소품 전용 표면색)으로 스냅된다 — 진짜 빨강은 키라 · 적 전용이다.
- **배치 방향**: FBX 루트에 X −90°가 들어 있다(블렌더 FBX 기본, 기존 Tripo 소품도 같다) — 방향은 `Euler(0, yaw, 0) * 원본 루트 회전`으로 준다. 회전을 통째로 덮어쓰면 눕는다.
- 시점 찾기는 좌우 대칭 물체에서 반대쪽을 고를 수 있다(색 위치만 영향, 대칭이라 대개 무해).
- 가짜 글자 · 로고는 색 스냅으로 사라진다(글자는 데칼로, 아트 디렉션 §4).

## 건물 키트 — 세부 모델은 파츠별로 (docs/ExploreTutorialStreet)
- **세부가 있는 모델(창문 · 철문 · 발코니 · 철계단 · 간판 · 물탱크)은 한 덩어리로 만들지 않는다** — 파츠(창틀 · 유리 · 창턱 · 십자살 · 블라인드 · 방범창 …)를 하나씩 FBX로 만들고 Unity에서 조립 프리팹으로 합친다.
- 만들기: `blender -b --factory-startup --python Tools/AssetPipeline/kit_building.py` → `Assets/06. Models/Props/AlleyKit/Parts/*.fbx` + `kit.json`(모듈 → 파츠 · 위치 · 팔레트 재질).
- 조립: 메뉴 `Tools/Explore Tutorial/Assemble Alley Kit` → `Assets/03. Prefabs/AlleyKit/Mod_*.prefab`. 파츠 재질은 팔레트 재질(`07. Materials/Palette/PAL_{id}`, 색 하나짜리 URP/Lit — 광원 색은 발광 0.8배, 블룸 문턱 아래).
- 새 모듈: `kit_building.py`에 `@part` 함수와 `MODULES` 한 줄. 좌표는 X = 벽을 따라, Y = 벽에서 바깥, Z = 위(벽면 y = 0, 바닥 z = 0).
- **⚠ Z파이팅 검사**: 조립 상태의 모든 파츠 면을 서로 · 벽면 · 바닥면과 비교해 같은 평면(3 mm 안) · 같은 방향 · 겹치는 면이 있으면 **내보내기 전에 실패**한다. 맞닿는 파츠는 3 mm 이상 파고들거나 3 mm 이상 띄운다. 벽 모듈 뒷면은 벽에서 5 mm, 바닥 판은 5 mm 위.
- 배치: 메뉴 `Tools/Explore Tutorial/Dress Alley`(`Explore_Tutorial`을 연 상태) — `Alley/Dressing`을 지우고 다시 세운다. 기존 평면 창(`Win_*`)은 같은 자리에 새 창을 달고 끈다.
