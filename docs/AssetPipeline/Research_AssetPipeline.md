# Research — 3D 에셋 파이프라인 (로우폴리 · 컨셉 불일치 · 비용)

> 목적: 인게임 3D 모델의 세 문제 — **너무 로우폴리**, **게임 컨셉과 안 맞는 그래픽**, **비용** — 를 한 파이프라인으로 같이 푼다.
> 근거 문서: `docs/ArtDirection/ArtDirection.md`(그림 규칙) · `Assets/Shaders/CLAUDE.md` §12-1(화면 룩) · `docs/TutorialScenario/Assets_Tripo.md`(지금 발주 방식) · `docs/!Guides/Guide_TripoPropAssets.md` · `docs/Optimization/`(삼각형 예산의 교훈).

## 1. 지금 에셋이 어디서 오는가

| 출처 | 예 | 방식 | 비용 |
|---|---|---|---|
| Tripo3D 웹(유료 크레딧) | `06. Models/Props/Tutorial/Prop_*`(20여 종) · 튜토리얼 적 | 이미지 생성 → Tripo 모델 생성 → Smart Mesh(가까운 것) / HD Model(배경) → Blender Decimate → FBX. `Tripo3d_Unity_Bridge` 플러그인 | 개당 크레딧 |
| Blender로 직접(Blender MCP 파이썬) | `Prop_Cassette`(Tripo 결과 폐기 후 재제작), 단순 소품 | 기본 도형 조합 | 무료 |
| 외부 에셋팩 | `Stylized Asia RG` · `Toon Suburban Pack` · `19th Century Town and Courtyards` · `SkySeries` 등 | 그대로 배치 | 무료(구매분) |
| 옛 스토리 프롭 | `06. Models/Props/Prop_*.fbx`(지장 · 자판기 · 병원 등) | `Props/Editor` 파이프라인(§13) | — |

- **Blender MCP의 AI 생성기는 전부 꺼져 있다**(2026-12-03 확인: tripo · hunyuan3d · hyper3d · meshy 모두 off, Premium 없음). 그래서 Blender MCP로 "만든" 모델은 AI 생성이 아니라 기본 도형 조합이다 — 로우폴리일 수밖에 없다.

## 2. 문제 셋의 실제 원인

### 2-1. 로우폴리로 보인다
- **Smart Mesh**(Tripo의 저폴리 리토폴로지 출력)는 실루엣이 각지다.
- **HD Model은 개당 약 10만 삼각형**이라 그대로 넣었다가 사무실 한 장면이 900만 삼각형이 됐고(`docs/Optimization/Research_Optimization.md` §2-1), 그 뒤 **배경 소품을 300~5,000으로 감면**했다. 감면은 실루엣과 면 디테일을 같이 깎는다.
- 기본 도형 조합 모델은 처음부터 디테일이 없다.
- ⇒ **해법은 "삼각형을 늘린다"가 아니다.** 같은 실수(900만)를 되풀이한다. 고해상 원본에서 **역할별 예산까지만 줄이고, 깎인 디테일은 노멀 맵으로 구워 되살리는** 것이 맞다.
  - 노멀 맵 굽기 = 고폴리 원본의 표면 굴곡을 저폴리 메시의 텍스처(노멀 맵)에 옮겨 적는 Blender 기능(Bake → Normal). 삼각형을 늘리지 않고 굴곡이 보인다.

### 2-2. 컨셉과 안 맞는다
- 컨셉(`ArtDirection.md` §1~3): **1999년 겨울밤의 바랜 셀 애니메이션 필름** — 큰 색 덩어리, 평면 채색 2~3단, 낮은 채도, 검정 · 짙은 회색 · 남색 · 종이색 바탕, 강조색은 인물마다 하나, 잔무늬 · 로고 · 형광 · 광택 금지.
- 3D 화면은 이 룩을 **화면 후처리로** 만든다(§12-1): 채도 −25 · 밝기 8단계 자르기(`ToonPosterize`) · 필름 세로선. 머티리얼은 그대로 둔다.
- 그런데 에셋 쪽이 제각각이다.
  - **Tripo 텍스처**: 발주 규칙상 이미지를 "Soft 3D render … smooth shading gradients … ambient occlusion"으로 뽑는다(`Assets_Tripo.md` — Tripo가 명암으로 깊이를 읽어서). 그 명암·AO가 **텍스처에 구워져** 들어온다 → 셀 룩 위에 사진풍 음영이 한 겹 더 얹힌다.
  - **외부 팩마다 화풍이 다르다**: 툰 팩(밝은 원색) · 사실풍 팩(19세기 마을) · Stylized Asia(채도 높은 스타일라이즈드). 채도 −25로는 서로 안 맞춰진다.
  - 잔무늬·작은 로고·글자가 박힌 텍스처는 8단계 자르기에서 **노이즈**가 된다.
- ⇒ **해법은 텍스처를 정밀하게 하는 것이 아니라, 재질을 컨셉 팔레트의 큰 색 덩어리로 다시 칠하는 것**이다. 정밀 텍스처(사진풍)는 오히려 컨셉과 멀어진다.
- 외곽선: 2D 규칙은 "굵고 일정한 외곽선"인데 3D는 외곽선이 없다. `Assets/Shaders/CelOutline.shader`가 있지만 쓰는 머티리얼이 1개다. 넣을지는 별도 결정(화면 단서와 판정을 방해하지 않는지 확인 필요 — §13 "새 연출은 판정을 방해하면 안 된다").

### 2-3. 비용
- Tripo는 개당 크레딧, 재생성(바닥판 붙음 · 구멍 · 매핑 오류 — `Assets_Tripo.md`의 재발주 기록)마다 다시 든다.
- 이 PC: **RTX 3060 12GB**, Python 3.10, uv, Git, VS 2022. CUDA Toolkit(nvcc) **없음**. 디스크 C 여유 128GB.
- 로컬 이미지 생성(WebUI)은 이미 있다 — Character Shot Studio(§19)가 쓴다.
- 로컬 생성은 **사내 이미지를 외부 서비스에 올리지 않는다**는 장점도 있다(Tripo 웹은 컨셉 이미지를 외부로 보낸다 — 사내 보안 지침 §2의 외부 전송).

## 3. 로컬 무료 생성 후보 (2026-12-03 조사)

| 후보 | 라이선스 | VRAM | 이 PC에서 | 결론 |
|---|---|---|---|---|
| **TripoSG** (VAST-AI) | 코드 · 가중치 **MIT**, 지역 · 상업 제한 없음 | 8GB+ | **설치 완료** `C:\AI\TripoSG`. `diso`(윈도우 빌드 없음)를 지연 import로 빼고 hierarchical 추출(scikit-image)로 돈다 — 첫 생성 시험 중 | **채택 — 형상** |
| Hunyuan3D-2 / 2.1 (Tencent) | Community License — **허가 지역에서 EU · 영국 · 한국 제외**, 결과물 사용도 지역 제한 | 형상 6GB / 텍스처 포함 16GB | 가능은 함 | **제외**(라이선스) |
| TRELLIS (Microsoft) | MIT(코드 · 가중치) | 공식 16GB+, 윈도우 미지원 | 개인 포크(바이너리 휠)만 가능 | 보류(사내 지침상 출처 불분명 바이너리) |
| TRELLIS.2 | MIT | 24GB+ | 불가 | 제외 |
| **MV-Adapter**(텍스처) | 코드 Apache-2.0, 가중치 **확인 필요** | SD2.1 판 10GB 미만 | `nvdiffrast` 빌드에 **CUDA Toolkit 필요**, `cvcuda_cu12` 윈도우 지원 **확인 필요** | 선택 — 주인공급 소품만 |
| RMBG-1.4(TripoSG의 배경 제거) | **확인 필요**(비상업일 가능성) | — | 입력 PNG에 알파가 있으면 쓰이지 않는다(`scripts/image_process.py`) | 알파 PNG로 우회 |
| Poly Haven | CC0 | — | Blender MCP에서 켜면 검색 · 가져오기 | 채택 — 범용 소품 · 재질 |

- **TripoSG 시험 결과**(저장소 예제 이미지 1장, 2026-12-03): 삼각형 **139만** · 닫힌 메시(watertight) · 이빨 · 비늘 줄 · 발톱까지 형상이 살아 있다. 첫 실행 15.5분은 가중치 다운로드 포함 — 순수 생성 시간은 **확인 필요**(다음 실행에서 잰다). 디코딩 격자 512³.
- TripoSG는 **형상만** 만든다(UV · 텍스처 없음). → 텍스처를 어차피 다시 칠해야 하는 2-2의 결론과 맞는다.

## 4. 지켜야 할 제약
- **역할별 삼각형 예산**: 배경 소품 300~5,000(`Optimization`), 적 몸 1.5~2만. 화면 합계를 다시 재야 한다.
- **FBX 규칙**(`Assets_Tripo.md`): 피벗 바닥 중심, `bake_space_transform` 끔, 글자는 모델에 넣지 않고 텍스처 · 데칼로.
- **무대 원 안은 평면**(§13), 위치는 `transform.position` 대입 — 소품이 바닥 콜리전에 기대지 않는다.
- **씬 참조 보호**: 기존 소품을 바꿀 때는 같은 경로 FBX를 덮어쓴다(프리팹 · 씬 참조 유지).
- Unity 쪽 기존 도구: `Props/Editor`(Setup Materials · Extract Prefabs · Build Stage Layout — 옛 스토리 배치표).
- 화면 룩은 후처리가 맡는다 — 머티리얼마다 툰 셰이더를 다는 길은 비싸다(§12-1, 이관 대상 ~140개).

## 5. 정리 — 파이프라인이 해야 할 일
1. 출처를 고른다: **있는 것(팩 · Poly Haven) → 단순하면 Blender 직접 → 고유하면 로컬 생성(TripoSG)**.
2. 고해상 형상을 **역할별 예산까지 줄이고 노멀 맵으로 디테일을 되살린다**(로우폴리 해결, 900만 재발 방지).
3. 재질을 **컨셉 팔레트의 큰 색 덩어리로 다시 칠한다**(컨셉 해결 — 출처가 달라도 같은 화풍이 된다).
4. 전부 로컬 · 무료(비용 해결, 외부 전송도 사라진다).
