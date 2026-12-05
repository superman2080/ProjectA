# QA_AssetPipeline

검증일 2026-12-03. Unity 6000.3.11f1 에디터 연결됨(CLI). 플레이 모드 · 씬 전환 · 씬 저장은 하지 않았다(에셋 파이프라인이라 플레이 대상 아님). 코드 · 에셋은 수정하지 않았다 — 메뉴 `Setup Imported Props`를 두 번 돌렸으나 산출물 35개 파일의 md5가 전후 동일(변경 0).

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 0 예산 | 완료 | `Tools/AssetPipeline/props.json` budgets near 12000/1024 · mid 3500/512 · background 800/256 |
| 1 출처 규칙 | 완료 | `Guide_AssetPipeline.md` §0, `simple_box.py` |
| 2 컨셉(WebUI) | 완료(불일치 소) | `concept.py:84-85`가 `propConcept3D`의 `localPrefix`/`positive`/`localNegative`/`negative`를 읽어 조립(키 4개 모두 ArtDirection.json에 존재). 기본 체크포인트 `sd_xl_base_1.0`(WebUI 폴더에 존재). 불일치: Plan은 "배경 제거는 Step 3으로 옮겼다"인데 `concept.py`에 `key_background`와 `concept_<seed>.png` 저장이 아직 있다(미사용 산출물) |
| 3 TripoSG | 완료(실행 미시험) | `shape.py` — rembg `isnet-general-use`, `rmbg_net=None`로 RMBG-1.4 미사용. `C:/AI/TripoSG/pretrained_weights`에 `RMBG-1.4` 폴더가 내려받아져 있으나 코드가 로드하지 않음 |
| 4 Blender 정리 | 완료 | `bake.py` — 최대 덩어리 · 실측 · 피벗 · Decimate · UV · 노멀 굽기 |
| 5 팔레트 재질 | 불일치(소) | Plan "3~6덩어리"인데 `bake.py` `--clusters` 기본 3(가이드는 3). 팔레트는 `ArtDirection.json` surface(base/mid) 읽음 확인 |
| 6 Unity | 완료 | `PipelinePropSetup.cs`, 멱등 확인(TC-12) |
| 7 시범 | 완료(표 일부 미확인) | Plan 표의 삼각형 새 값 3개 · 색 비율은 실제와 일치. "기존 Tripo" 값(9,738 · 93,903 · 300)은 검증하지 않음 |
| 8 가이드 · 정리 | 완료 | 가이드 · `Assets_Tripo.md:3` · `Guide_TripoPropAssets.md:3` · 루트 CLAUDE.md §13 줄 확인 |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상(재현성) | 임시 폴더 | `bake.py --prop Prop_BarStool --out <임시>` (28초) | 삼각형 3500 · palette_area 동일 | Pass — report.json 바이트 동일(low 3500, fadedWood 1.0, iou 0.697), `_Base.png` · `_Normal.png` 바이트 동일 |
| TC-02 | 정상(재현성) | 임시 폴더 | 같은 결과의 FBX 비교 | 동일 | 부분 — FBX는 바이트가 다름(316번째 바이트부터, 파일 크기 157,020 대 156,892). 헤더 메타(타임스탬프 · 경로 추정, 추측)로 보이며 텍스처 · 보고서는 동일. 지오메트리 동일성은 FBX로 직접 비교하지 않았다 |
| TC-03 | 정상(재현성) | 임시 폴더 | `simple_box.py ... --out <임시>` | 삼각형 108 · 동일 색 | Pass — REPORT 108 · concrete, `_Base.png` 동일. FBX는 TC-02와 같은 양상 |
| TC-04 | 경계(크기) | Unity 프리팹 월드 바운즈 | 가장 긴 변 측정 | 0.36 / 0.75 / 1.6 | Pass — 0.36 · 0.75 · 1.60 |
| TC-05 | 경계(피벗) | 프리팹 바운즈 | 바닥 중심 | min.y≈0, 중심 x·z≈0 | 부분 — 팩스 · 의자 Pass(min.y −0.0002/−0.0003). **WheelStop은 피벗이 몸통 중심**(BUG-1) |
| TC-06 | 경계(예산) | 프리팹 메시 | 삼각형 합 | ≤ 예산 | Pass — 11,999 ≤ 12,000 · 3,500 ≤ 3,500 · 108 ≤ 800. 메시 1개 · 렌더러 1개 · 머티리얼 1개씩 |
| TC-07 | 정상(머티리얼) | 머티리얼 에셋 | 셰이더 · 값 | URP/Lit · Smoothness 0 · Metallic 0 · 노멀 연결 | Pass — 3종 URP/Lit, Smoothness 0, 팩스 · 의자 `_BumpMap` 연결 + `_NORMALMAP` 켜짐, WheelStop은 노멀 없음(설계대로, 기본색 상수 `#6A6D70`) |
| TC-08 | 정상(리맵) | FBX 임포터 | 외부 오브젝트 맵 | 머티리얼 에셋 사용 | Pass — remaps=1, 렌더러 머티리얼 == `.mat` 에셋 |
| TC-09 | 정상(팔레트) | `_Base.png` 픽셀 | 팔레트와 대조 | 표면색(base/mid)만 | 부분 — WheelStop은 100% 정확히 `concrete`. 팩스 · 의자는 검은 미사용 영역(각 78% · 62%)을 제외하고 허용오차 ±5에서 85.7% · 93.8%, ±2에서 39.3% · 93.4%가 표면 팔레트색. 주색이 팔레트와 1~4/255 어긋남(예: paper `#D8D0BF` → `#D4CDBC`, fadedWood `#5B4636` → `#594535`)(BUG-3). 비표면색(강조 · 광원색) 픽셀은 발견되지 않음(경계 블렌드 제외) |
| TC-10 | 정상(이미지 검사) | art_check | `--mode image Pipeline` | 3/3 PASS, `_Normal` 제외 | Pass — 3 PASS, 노멀은 `skipSuffixes` 제외 |
| TC-11 | 경계(검은 영역) | `_Base.png` | 미사용 UV 영역 색 | 의도된 값 | 부분 — 미사용 영역이 순흑(#000000). 밉맵 아래 이음새에 검정 번짐 가능(BUG-4, 육안 미확인) |
| TC-12 | 회귀(멱등) | 에디터 | `PipelinePropSetup.SetupAll()` 2회 연속 | `.mat` · `.prefab` 중복 0 · 리맵 유지 · 파일 변경 0 | Pass — 머티리얼 3 · 프리팹 3 유지, remaps=1 유지, 35개 파일 md5 전후 동일, 콘솔 error 0 |
| TC-13 | 회귀(기존 자산) | git status | `Assets/06. Models/Props/Tutorial` · 씬 | 파이프라인이 안 바꿈 | Pass — Tutorial 소품 폴더 변경 0. 씬 3개는 작업 시작 전부터 수정 상태(`git status` 스냅샷)이며 신규 프리팹 · FBX GUID를 참조하는 씬 0개 |
| TC-14 | 보안 | 코드 grep | 외부 호출 | 127.0.0.1만 | Pass — 네트워크 호출은 `concept.py:36`(기본 `http://127.0.0.1:7860`, `--url`로 바꿀 수 있음) 하나. `shape.py`에 업로드 없음 |
| TC-15 | 라이선스 | 가이드 vs 실제 | 모델 | 가이드와 일치 | 부분 — TripoSG `LICENSE` MIT 확인, `sd_xl_base_1.0.safetensors` 존재, `~/.u2net/isnet-general-use.onnx` 존재. SDXL의 RAIL++ · rembg IS-Net의 Apache-2.0은 가이드 기재 그대로이며 원문은 대조하지 않았다(확인 필요) |
| TC-16 | 문서 | Plan 표 · 가이드 | 값 대조 | 일치 | Pass(새 값) — Fax 11,999 · 종이 48.9% · 짙은회색 51.1% · Stool 3,500 · Wheel 108 일치. CLAUDE.md §13 줄 · 경로 · 메뉴명 일치 |
| TC-17 | 미실행 | WebUI 꺼짐 | `concept.py` · `shape.py` 실행 | — | 미실행 — 지시대로 코드 · 프롬프트 조립만 정적 검토(TC 2열) |

## 버그
### BUG-1: Prop_WheelStop 피벗이 바닥 중심이 아니라 몸통 중심
- 심각도: Major(배치 오류 — 바닥에 반쯤 묻힘)
- 재현율: 3/3
- 환경: 에디터 정적 검사, `simple_box.py` 산출물
- 재현 스텝: 1. `Prop_WheelStop.prefab` 로드 2. 루트 위치 · 메시 로컬 바운즈 확인
- 기대 결과: 피벗 = 바닥 중심(요구 확인 항목 2 · Plan Step 4 "피벗 바닥 중심")
- 실제 결과: 프리팹 루트 `m_LocalPosition.y = 0.06`, 메시 로컬 바운즈 center (0,0,0) extents (0.8, 0.08, 0.06) — 메시가 피벗 주위에 중심. 루트를 y=0에 놓으면 바닥이 −0.06
- 증거: `Prop_WheelStop.prefab:17`, 월드 바운즈 min.y −7e-9는 루트 0.06 오프셋 때문에 0으로 보인 것
- 추정 원인(코드 확인): `simple_box.py`가 큐브를 `location=(0,0,size.z/2)`에 두고 `transform_apply(location=False)`라 오브젝트 원점이 중심에 남는다. 가이드 · Plan이 피벗 바닥 중심을 보장한다고 쓴 부분과 어긋난다. `bake.py` 산출물 2종은 정상

### BUG-2: 프리팹 루트가 (-90, 0, 0) 회전으로 저장됨
- 심각도: Minor
- 재현율: 3/3
- 재현 스텝: 세 프리팹의 `m_LocalRotation.x = -0.7071`(`bake_space_transform=False`의 임포트 규칙)
- 기대 결과: 확정된 기준 없음 — 의견: 씬에 배치할 때 루트 회전 −90°가 보이면 헷갈린다. 기존 Tripo 소품과 같은 규칙인지 확인 필요
- 실제 결과: 시각 크기 · 방향은 정상(바운즈 TC-04 통과)이라 기능 문제는 아님

### BUG-3: `_Base.png` 색이 팔레트 값과 정확히 일치하지 않음
- 심각도: Minor
- 재현율: 2/2(bake.py 산출물)
- 재현 스텝: `_Base.png` 최빈 색을 `ArtDirection.json`과 비교
- 기대 결과: 요구 확인 항목 2 "기본색이 팔레트 표면색(base/mid)만" — 의견: 바이트 일치를 기대할 수 있다
- 실제 결과: `#D4CDBC`(paper `#D8D0BF`), `#2A2D33`(darkGrey `#2B2E34`), `#594535`(fadedWood `#5B4636`) 등 1~4/255 어긋남. 시각적으로는 같은 색
- 추정 원인(추측): 베이크 이미지 저장 시 색 공간 변환 · 8비트 반올림. 확인하지 않음

### BUG-4: 텍스처의 미사용 영역이 순흑이고 비율이 큼
- 심각도: Trivial
- 재현율: 2/2
- 실제 결과: 팩스 78%, 의자 62%가 `#000000`. 노멀 · 기본색 해상도 낭비(팩스 1024², 사용 22%) 및 밉맵 이음새 검정 번짐 가능성(육안 검증 못 함)
- 추정 원인: 베이크 마진 8px 바깥은 채움이 없음(`bake.py:236` margin 설정)

### 관찰 (버그 아님)
- BarStool 시점 일치 `iou 0.697`(가이드 기준 0.8 미만 → 색 위치가 어긋날 수 있음), `visible_faces 0.319`. 결과가 단색이라 영향은 없다. 파이프라인이 낮은 iou를 경고 없이 통과시킨다(출력은 `REPORT`에만).
- `props.json`의 `note`에 "로컬 Pony 체크포인트용"이라는 낡은 표현이 남아 있다(체크포인트는 `sd_xl_base_1.0`).
- WheelStop에는 `_report.json`이 없다(`simple_box.py`는 stdout만) — 가이드가 `_report.json`을 산출물로 적은 부분은 `bake.py` 경로에만 해당.
- 작업 트리에 Pandazole 에셋 삭제 6,857건이 이전부터 있다(파이프라인과 무관, 확인용 기록).

## 요약
Pass 10 / 부분 5 / 미실행 1(TC-17). 재현성(텍스처 · 보고서 바이트 동일) · 크기 · 예산 · 머티리얼 · 멱등 · 기존 자산 불변 · 외부 전송 없음은 통과. 수정 필요: **BUG-1(WheelStop 피벗)**. 나머지는 Minor 이하.

---

## 재검증 (BUG-1 · 2 · 3 · 4 수정 후, 팔레트 변경 포함)
코드 · 씬 수정 없음, 씬 열기 · 저장 · 전환 없음(프리팹 내용은 로드 후 해제만 함). `Explore_Tutorial`이 가산으로 열려 있는 상태에서 검사했고 씬 파일 상태는 이전과 같다.

| ID | 대상 | 절차 | 기대 | 결과 |
|---|---|---|---|---|
| RT-01 | BUG-1 | `simple_box.py:39` `transform_apply(location=True)` 확인, 임시 폴더로 재생성 후 Unity에서 메시 로컬 바운즈 · 프리팹을 y=0에 놓았을 때 바운즈 | 바닥 = 0 | 부분 — 메시 로컬 바운즈 center z=+0.06(= 피벗이 바닥)이고 프리팹을 y=0에 놓으면 min.y=0.00 · max.y=0.12 로 Pass. 그러나 **BUG-5** 참조 |
| RT-02 | BUG-3 | 저장소 `_Base.png`와 임시 폴더 재굽기 결과의 색 집합 | ArtDirection.json HEX와 정확히 일치 | Pass — 의자 `{#5B4636 fadedWood 95.6%, #6E4A3C fadedRedBrown 4.4%}`, 팩스 `{#2B2E34 darkGrey 89.6%, #D8D0BF paper 10.4%}`, WheelStop `{#6A6D70}` — 고유 색 수 2/2/1, 전부 팔레트 HEX와 바이트 일치 |
| RT-03 | BUG-3 재현성 | `bake.py` 의자 · 팩스를 임시 폴더로 재실행 | 저장소와 동일 | Pass — `_Base.png` · `_Normal.png` 바이트 동일, report 삼각형 3500 / 11999, 의자 palette_area `fadedWood 0.79 · fadedRedBrown 0.21`, 팩스 `darkGrey 0.511 · paper 0.489` |
| RT-04 | BUG-4 | 빈 영역 채움 | 기본색(가장 넓은 팔레트 색) · 노멀 #8080FF | Pass — 순흑 0%. 팩스 빈 영역은 darkGrey(`#2B2E34`, 얼굴 면적으로는 paper가 49%인데 텍스처 칸으로는 darkGrey가 가장 넓은 색 — 규칙 해석은 구현 담당 확인), 노멀 모서리 픽셀 `(128,128,255)`, 평평한 노멀 비율 의자 62.2% · 팩스 74.5% |
| RT-05 | BUG-2 | 가이드 문구 | 배치 요령 기재 | Pass — `Guide_AssetPipeline.md:50` "FBX 루트에 X −90°… `Euler(0, yaw, 0) * 원본 루트 회전`… 통째로 덮어쓰면 눕는다". 프리팹 3종 루트 회전은 그대로(−90° X) |
| RT-06 | 새 팔레트 | `ArtDirection.md` §2-1 표 vs JSON | 같음 · 표면 채도 ≤ 0.45 | 부분 — 표 · JSON 둘 다 `fadedRedBrown #6E4A3C`(mid) · `fadedYellow #A8935E`(mid), HEX 일치, `surfaceSaturationMax` 0.45. HSV 채도: fadedYellow 0.440 Pass, **fadedRedBrown 0.4545 > 0.45** (BUG-6) |
| RT-07 | concept.py | `ast.parse` 4개 스크립트 · import 대조 | 문법 · 미사용 import 없음 | Pass — 문법 OK. import는 argparse · base64 · io · json · urllib.request · Path · PIL.Image로 모두 사용(`deque` · numpy 제거됨), docstring도 "배경 제거는 shape.py" 로 갱신. pyflakes는 미설치라 린트는 못 함 |
| RT-08 | 회귀 | `art_check --mode image` · 삼각형 · 크기 · 기존 자산 | 유지 | Pass — 3/3 PASS, 삼각형 11999 / 3500 / 108, 크기 0.36 · 0.75 · 1.60 불변, `Props/Tutorial` 변경 0 |

### BUG-5: Prop_WheelStop 프리팹에 옛 피벗 보정 위치(y=0.06)가 남아 있다
- 심각도: Minor(배치 시 6cm 뜸)
- 재현율: 1/1
- 재현 스텝: 1. `Prop_WheelStop.prefab`을 위치 지정 없이 인스턴스화 2. 월드 바운즈 확인
- 기대 결과: 피벗이 바닥이므로 루트 y=0(BUG-1 수정 의도)
- 실제 결과: `Prop_WheelStop.prefab:17` `m_LocalPosition.y = 0.06`이 그대로라 에셋 바운즈 min.y=0.06(center 0.12). 위치를 0으로 직접 놓아야 바닥이 0
- 추정 원인: `PipelinePropSetup`이 프리팹이 이미 있으면 다시 만들지 않는다(`if prefab == null`) — 옛 FBX 기준으로 저장된 루트 위치 오버라이드가 갱신되지 않음. 프리팹을 지우고 메뉴를 다시 돌리면 풀릴 것으로 보이나 시험하지 않았다(코드 · 에셋 수정 금지)

### BUG-6: fadedRedBrown 채도가 표면 상한을 근소하게 넘는다
- 심각도: Trivial
- 재현율: 1/1
- 기대 결과: 요구 "표면 채도 0.45 이하"(JSON `surfaceSaturationMax` 0.45)
- 실제 결과: `#6E4A3C` HSV S = 50/110 = 0.4545. `art_check`는 HSV 채도로 판정하므로 이 색의 면이 경계에 있다(이미지 검사는 PASS). 값을 `#6E4C3E`(0.436) 등으로 약간 낮추거나 상한 해석을 확인할 것(의견)

**재검증 요약**: BUG-2 · 3 · 4 해결 확인, BUG-1은 메시 피벗은 수정됐으나 프리팹 위치 오버라이드가 남아 부분 해결(BUG-5). 새 이슈 BUG-5 · 6.

## 2차 수정 확인 (메인, 2026-12-03)
- BUG-5: `PipelinePropSetup`이 프리팹을 매번 다시 저장(같은 경로 — GUID 유지) → 세 프리팹 루트 `localPosition` (0, 0, 0), 인스턴스 바닥 y = 0.000 확인.
- BUG-6: 바랜 적갈색 `#6E4A3C` → `#6E4B3D`(HSV 채도 0.4455 ≤ 0.45). ArtDirection.md · JSON · 가이드 · Plan 갱신, 의자 다시 굽기.
- BUG-4 보충: 빈 영역 채움색을 면 개수가 아니라 **면적** 기준으로 바꿨다(팩스는 면적으로도 짙은 회색 51% > 종이 49%라 결과 같음).
