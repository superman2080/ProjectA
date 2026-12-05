# 위반 목록 — 개정 아트 디렉션 기준 (2026-12-03)

> `Plan_ArtDirection.md` Step 6. 고치는 작업은 이 목록을 보고 따로 계획한다.
> 검사 도구: 장면 = 메뉴 `Tools/Art Direction/Scene Check`, 이미지 = `Tools/ArtCheck/art_check.py --mode image`.

## 1. 장면 — `Tutorial` (13개 카메라 자리, 편집 모드)

| 카메라 | 결과 | 내용 | 원인(눈으로 확인) |
|---|---|---|---|
| `Cam_DropBack` | FAIL | 초록 9.6% · 빨강 11% · 노랑 7% | 건물 외벽의 **초록 네온**, 노랑 · 검정 줄무늬 기둥 |
| `Cam_OnoTalk` | FAIL | 초록 1.3% · 빨강 17% | 초록 네온 소량, **간판 바탕 빨강**(居酒屋 · 焼肉), 발광 후광 |
| `Cam_DropFall` | FAIL | 어둠 47% | 확인 필요(편집 모드 구도) |
| `Cam_FaxShoulder` | FAIL | 어둠 43% | 편집 모드 구도가 실제 연출과 다름(키라 머리 위) — 무효 가능 |
| `Cam_Plea_OnoOTS` | FAIL | 어둠 44% | 형광등이 밝힌 주차장 내부 + **노란 차**(Tripo 소품, 채도 높음) |
| `Cam_Plea_KiraOTS` | FAIL | 어둠 75.x% | 경계값(상한 75%) — 허용 범위 조정 후보 |
| `Cam_ShoulderBack` | FAIL | 어둠 0% | 편집 모드 위치가 바닥 안 — **무효**(플레이 중 확인 필요) |
| `Cam_KiraOffice` · `Cam_Walkman` · `Cam_Plea_Wide` · `Cam_Plea_OnoClose` · `Cam_FaxClose` · `Cam_FaxInsert` | PASS | `Plea_Wide` 빨강 23% · `OnoClose` 19% 경고 | 사무실 자홍은 허용. 빨강 경고는 간판 · 한냐 가면 |

- ⚠ 편집 모드 카메라 자리라 시네머신이 움직이는 샷은 플레이 중 구도와 다르다. 확정 판정은 플레이 중 캡처로 다시 한다.
- `Explore_Tutorial` · `BattleScene` · `Explore_Stage1`은 아래 1-1에 돌린 결과를 적었다(2026-12-03, `ScreenOutline` 피처 켠 상태).

### 1-1. 장면 — 나머지 세 씬 + `Tutorial` 재실행 (`ArtSceneCheck.Run()`, 편집 모드, 1280x720)

> 검사기 기준은 위 1절과 같다(어둠 55~75% · 채색 광원 30% 이하 · 금지 색상). 위 1절 표는 `ScreenOutline` 도입 전 실행이고, 아래 `Tutorial` 표는 피처를 켠 상태의 재실행이라 `Plea_KiraOTS`가 FAIL → PASS로 바뀌었다(어둠 75.x% → 75%, 경계값 — 선이 밝힌 것이 아니라 검사기 계산 차이일 수 있어 확인 필요).

| 씬 | `Cam_` 자리 | `ArtSceneCheck.Run()` 결과 | 비고 |
|---|---|---|---|
| `Tutorial` | 13 | 7 PASS · 6 FAIL | 아래 표 |
| `BattleScene` | 1 (`Cam_ShoulderBack`) | FAIL — 어둠 22% | 편집 모드의 `BattleScene`은 배경이 **플레이 중에 가산 로드**라 빈 방이다 — 무효. 확정 판정은 플레이 중 캡처 필요 |
| `Explore_Tutorial` | 13 (`Cam_*`) | **실행 불가** — `[ArtCheck] 메인 카메라가 없다.` (카메라는 `CombatRig`에 있고 가산 로드는 플레이 중) | 대체: 같은 `Cam_` 자리에서 임시 카메라(FOV 60, 에디터 전용 · 저장 안 함)로 렌더해 `art_check.py`를 돌림 → 아래 표. 정식 결과 아님 |
| `Explore_Stage1` | 0 | **실행 불가** — `[ArtCheck] 메인 카메라가 없다.` | `Cam_` 자리도 없음. 편집 모드엔 하늘 + 바닥뿐이라 검사 의미 없음 |

`Tutorial` 재실행(피처 켬):

| 카메라 | 결과 | 사유 |
|---|---|---|
| `Cam_DropBack` | FAIL | 초록 10.1%(채색 픽셀 중, 상한 1%) |
| `Cam_DropFall` | FAIL | 어둠 47% |
| `Cam_FaxShoulder` | FAIL | 어둠 43% |
| `Cam_OnoTalk` | FAIL | 초록 1.3% |
| `Cam_Plea_OnoOTS` | FAIL | 어둠 44% |
| `Cam_ShoulderBack` | FAIL | 어둠 0%(편집 모드 위치가 바닥 안 — 위와 같이 무효) |
| 나머지 7개 | PASS | `Plea_Wide` 빨강 25% · `OnoClose` 20% · `OnoTalk` 18% 경고 |

`Explore_Tutorial` 대체 렌더(`Cam_` 자리 13곳, 임시 카메라, **정식 `ArtSceneCheck` 아님**): 피처 켬 기준 PASS 3(`FaxClose` · `FaxInsert` · `Walkman`, 모두 클로즈업) · FAIL 10 — 대부분 어둠 비율(26~55%)과 `DropBack` · `OnoTalk`의 초록 · 보라 금지 색상. **외곽선 켬/끔 차이**: 어둠 비율은 같거나 ±1%p이고 `DropFall`만 55%(PASS, 끔) → 55%(FAIL, 켬)로 경계에서 넘어갔다 — 외곽선이 어둠 비율을 **올리지 않는다**(선이 바닥보다 살짝 밝은 남색이라 오히려 비율이 근소하게 내려갈 수 있다).


## 2. 대사 초상 — `Assets/06. Sprites/Portraits`

| 대상 | 결과 | 내용 |
|---|---|---|
| 키라 7장 · 오노 5장 | PASS | — |
| `HannyaYakuza/…113451_render.png` · `…115055_base.png` | FAIL | 거의 원색인 픽셀 18~19%(상한 8%) — **한냐 가면 빨강이 밝고 채도가 높다**. 규칙: 적 빨강은 `#6E1A1C`처럼 어둡고 탁하게 |

## 3. 눈으로 확인한 것 (검사 숫자로는 안 잡힘)

| 항목 | 위치 | 규칙 |
|---|---|---|
| 네온 간판 발광 후광 · 블룸 | 주차장 · 외벽 간판 | §3 발광 후광 금지 |
| 점수 HUD 핫핑크 숫자 | `ScoreHudView`(전투 화면 좌상단) | §6-5 바랜 종이색, 콤보 단계만 자홍 |
| 오노 텍스처의 펜 해칭 · 사실 명암 | `Ono.vrm`(Charakuru) | §4 · §5 해칭 · 사실 질감 금지 |
| 한냐 적 사실 질감 | `Enemy_HannyaYakuza` | §4 |
| 소품에 박힌 가짜 글자 | `Prop_FaxMachine`(Tripo) 버튼 · 패널 | §4 글자는 모델에 넣지 않는다 |
| 노랑 · 검정 줄무늬 | 주차장 기둥 | §4 잔무늬 · §2 노랑 제한 |
| 노란 차 | 주차장 소품 | §2-2 표면 채도 0.45 이하 |
