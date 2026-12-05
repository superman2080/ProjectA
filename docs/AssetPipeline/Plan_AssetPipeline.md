# Plan — 3D 에셋 파이프라인 (로우폴리 · 컨셉 불일치 · 비용)

> 근거: `Research_AssetPipeline.md`. 한 줄 요약: **출처는 무료로 고르고(있는 것 → Blender 직접 → 로컬 생성), 형상은 고해상에서 역할별 예산까지 줄이며 노멀 맵으로 디테일을 살리고, 재질은 컨셉 팔레트로 다시 칠한다.**

## 전체 흐름

```
[0 분류] 역할(가까이 · 중간 · 배경) → 삼각형 예산
   │
[1 출처] 있는 것(Stylized Asia RG · 기존 팩 · Poly Haven) ─┐
        단순한 모양 → Blender 직접 모델링 ───────────────┤
        고유한 물건 → [2 컨셉 이미지] → [3 TripoSG] ──────┤
                                                          ▼
[4 Blender 정리] 크기 · 피벗 → 예산까지 감면 → UV → 노멀 맵 굽기(고해상 → 저해상)
   │
[5 팔레트 재질] 컨셉 이미지 색을 면마다 읽어 팔레트 색으로 스냅 → 큰 색 덩어리
   │
[6 Unity] 같은 경로 FBX → 머티리얼 설정 → 필름 룩 화면에서 확인 · 삼각형 측정
```

- **팔레트 재질** = 이 Plan에서 새로 쓰는 말. `ArtDirection.md` §2의 색 규칙(기본색 + 낮은 채도 + 강조색 제한)을 **색 몇 개짜리 목록**(팔레트)으로 만들고, 모델의 각 면을 그 목록의 색 하나로 칠한 재질. 실체는 작은 팔레트 텍스처(예: 16×16) 하나 + 면마다 그 텍스처의 한 칸을 가리키는 UV다.

## 단계

- [x] **Step 0: 역할별 삼각형 예산 확정**
  - 결과: near 12,000 · mid 3,500 · background 800 삼각형, 텍스처 1024/512/256(`Tools/AssetPipeline/props.json` `budgets`).
  - 제안: 가까이(화면 중앙 · 클로즈업) 8,000~20,000 / 중간 2,000~5,000 / 배경 300~1,500. 적 몸은 기존 1.5~2만 유지.
  - `Assets_Tripo.md`의 S(Smart Mesh) · H(HD) 분류를 이 셋으로 바꿔 적는다.

- [x] **Step 1: 출처 결정 규칙 문서화**
  - 결과: `docs/!Guides/Guide_AssetPipeline.md` §0. 시범에서 주차 멈춤턱은 생성 모델이 쐐기로 읽어 '단순 형상 → Blender 직접'(`simple_box.py`)으로 만들었다.
  - 순서: ① `Stylized Asia RG`(식물 · 조경 · 일본풍, 루트 CLAUDE.md §13) · 기존 팩 ② Poly Haven(CC0, Blender MCP 패널에서 켬) ③ 상자 · 원통 조합으로 충분하면 Blender 직접 ④ 그 외 고유한 물건만 로컬 생성.
  - 외부 팩 소품도 Step 5의 팔레트 재질을 입혀 화풍을 맞춘다(팩 원본 재질은 안 건드리고 사본에).

- [x] **Step 2: 컨셉 이미지 — 로컬 WebUI**
  - 결과: `Tools/AssetPipeline/concept.py`(WebUI API, JSON `propConcept3D` 블록 + 소품 `tags`). ⚠ Pony 체크포인트는 사람 · 차를 그려 못 쓴다 → `sd_xl_base_1.0`(공식, Open RAIL++-M)을 받아 기본으로. 배경 제거는 Step 3으로 옮겼다(바닥 · 그라데이션 배경을 단색 키로는 못 지운다).
  - 기존 로컬 WebUI(Character Shot Studio가 쓰는 것)로 뽑는다. 프롬프트 규칙은 `Assets_Tripo.md`의 소품 꼬리(3D 렌더풍 · 단색 배경 · 바닥/그림자 없음)를 그대로 쓴다 — 형상 생성 모델은 명암으로 깊이를 읽는다.
  - **배경을 투명(알파)으로 저장한다** — TripoSG가 배경 제거 모델(RMBG-1.4, 라이선스 확인 필요)을 쓰지 않게 된다.

- [x] **Step 3: TripoSG 로컬 생성 — 일괄 스크립트**
  - 결과: `Tools/AssetPipeline/shape.py`(TripoSG + rembg IS-Net 배경 제거). 소품당 약 90~115초(모델 로딩 제외), 고해상 72만~165만 삼각형.
  - 설치는 끝났다(`C:\AI\TripoSG`, 윈도우용 수정 2곳: `diso` 지연 import · flash decoder 끔).
  - 폴더 단위 일괄 생성 스크립트(입력 폴더의 PNG 전부 → GLB)를 만든다. 모델을 한 번만 올려 반복 로딩을 없앤다. 생성 시간을 잰다.
  - 위치: 저장소 밖 `C:\AI\TripoSG`에 두고, 사용법은 가이드에 적는다(저장소에는 외부 도구 코드를 넣지 않는다).

- [x] **Step 4: Blender 정리 — 헤드리스 일괄 스크립트**
  - 결과: `Tools/AssetPipeline/bake.py`(헤드리스 약 1분) — 가장 큰 덩어리만 · 실측 크기 · 피벗 · 감면 · UV · 노멀 굽기.
  - `blender -b -P` 로 도는 파이썬 스크립트 하나: GLB 가져오기 → 실제 크기로 맞춤(이름 · 높이 표) → 피벗 바닥 중심 → Decimate로 Step 0 예산까지 → Smart UV → **고해상 원본에서 노멀 맵 굽기** → FBX 내보내기(`bake_space_transform` 끔).
  - 위치: 저장소 `Tools/AssetPipeline/`(Assets 밖 — Unity가 임포트하지 않는다).

- [x] **Step 5: 팔레트 재질**
  - 결과: 같은 `bake.py` — 실루엣 대조로 시점 찾기 → 면 색 → Lab(밝기 가중 0.35) 3덩어리 → 팔레트 표면색 스냅 → 얼룩 병합. 팔레트는 `ArtDirection.json`을 읽는다. MV-Adapter는 생략(결정 3).
  - 팔레트는 `Assets/04. Datas/ArtDirection/ArtDirection.json`의 `palette`를 읽는다(아트 디렉션 개정으로 따로 파일을 두지 않는다).
  - 자동 칠하기: 컨셉 이미지를 정면에서 메시에 투영해 면마다 색을 읽고 → 비슷한 색끼리 묶어 3덩어리(기본, `--clusters`)로 → 각 덩어리를 팔레트의 가장 가까운 색으로 스냅 → 팔레트 텍스처 + UV.
  - 옆 · 뒤처럼 정면에서 안 보이는 면은 가까운 덩어리 색을 따른다. 결과가 어긋나면 Blender에서 덩어리만 손으로 고친다.
  - 주인공급 소품만 선택적으로 MV-Adapter(SD2.1)로 텍스처를 뽑고 같은 팔레트 스냅을 거친다 — **CUDA Toolkit 설치가 필요해 보류**(아래 결정 사항).

- [x] **Step 6: Unity 임포트 · 확인**
  - 결과: 메뉴 `Tools/Asset Pipeline/Setup Imported Props`(`Props/Editor/PipelinePropSetup.cs`) — URP/Lit · 기본색 · 노멀 · 광택 0 + 프리팹. 이미지 검사 3/3 PASS(노멀 맵은 검사 제외).
  - 같은 경로 FBX 덮어쓰기(씬 · 프리팹 참조 유지). 머티리얼: URP/Lit + 팔레트 텍스처 + 노멀 맵, 광택 0(`Props/Editor`의 Setup Materials를 이 규칙으로 확장).
  - 확인: 필름 룩이 켜진 실제 씬에서 전·후 스크린샷 비교 · `UnityStats` 화면 삼각형 측정(`docs/Optimization` 방법).

- [x] **Step 7: 시범 — 3개로 검증**
  - 결과: 아래 '시범 결과' 표.
  - 가까이 `Prop_FaxMachine` · 중간 `Prop_BarStool` · 배경 `Prop_WheelStop`을 이 파이프라인으로 다시 만들어 지금 것과 비교한다.
  - 통과 기준: 실루엣이 지금보다 매끈 · 필름 룩 화면에서 주변과 같은 화풍 · 예산 안 · 비용 0.

- [x] **Step 8: 가이드 · 정리**
  - 결과: 가이드 작성 · `Assets_Tripo.md` · `Guide_TripoPropAssets.md` 머리 안내 · 루트 CLAUDE.md §13 한 줄.
  - `docs/!Guides/Guide_AssetPipeline.md`(설치 · 실행 순서 · 문제 해결). `Assets_Tripo.md` · `Guide_TripoPropAssets.md`에 "새 소품은 이 파이프라인" 한 줄.
  - 루트 CLAUDE.md §13에 한 줄.

## 결정 (2026-12-03 확정 — 추천안대로)
1. **기존 Tripo 소품은 교체하지 않는다**(2026-12-03 사용자 결정) — 이 파이프라인은 **이후 새로 만드는 소품에만** 쓴다.
5. **소품용 표면색 둘 추가**(2026-12-03) — 바랜 적갈색 `#6E4B3D` · 바랜 노랑 `#A8935E`(아트 디렉션 §2-1). 빨강 · 노랑이던 부분이 단색으로 사라지지 않게.
2. ~~3D 외곽선을 넣을지~~ **결정(2026-12-03)**: 물체마다 툰 셰이더 · `CelOutline`을 다는 대신 **화면 공간 외곽선 하나로 전부에 같이** 입힌다 — 별도 주제 `docs/ScreenOutline/`. 이 파이프라인의 모델은 텍스처에 음영 · 선을 넣지 않는다(팔레트 색만).
3. **MV-Adapter(AI 텍스처)는 생략** — 팔레트 재질로 간다. 시범에서 부족하면 다시 연다(CUDA Toolkit 12.4 설치 필요).
4. 팔레트 · 빛 · 비율 값은 **아트 디렉션 문서가 원천**이다(`palette.json`은 그 사본) — 아트 디렉션 확정 뒤 구현한다.

## 시범 결과 (Step 7, 2026-12-03)

| 소품 | 경로 | 삼각형 (기존 Tripo → 새것) | 색 | 판정 |
|---|---|---|---|---|
| `Prop_FaxMachine`(near) | 로컬 생성 | 9,738 → 11,999 | 바랜 종이 49% · 짙은 회색 51% | 실루엣 매끈 · 가짜 글자 사라짐. 키패드 쪽에 작은 짙은 얼룩이 남는다 |
| `Prop_BarStool`(mid) | 로컬 생성 | 93,903 → 3,500 | 바랜 나무 100% | 형상 깨끗. **빨간 쿠션이 나무색이 됐다**(빨강은 키라 · 적 전용 — 규칙대로지만 단색) |
| `Prop_WheelStop`(background) | Blender 직접(`simple_box.py`) | 300 → 108 | 콘크리트 | 생성은 쐐기로 나와 버렸다. 노란 띠 없음(노랑 제한) |

- 통과 기준: 실루엣 매끈(O) · 같은 화풍(팔레트 색만, O) · 예산 안(O) · 비용 0(O, 외부 전송 0).
- 비교 렌더: 게임 화면(외곽선 · 필름 룩)에서 기존 Tripo 것과 나란히 — `Temp/cmp2_*.png`(작업용, 저장소 밖).
- 산출물: `Assets/06. Models/Props/Pipeline/{이름}/` — **기존 씬의 소품은 바꾸지 않았다**(교체 범위는 결정 1 — 사용자 판단).
