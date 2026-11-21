# Art: 레인 UI 이미지 정의 (Tripo 이미지 생성)

근거: `docs/FocusRingLane/Plan_FocusRingLane.md`(범위 밖 "표시·테두리·조각의 최종 아트") · 프리팹 `Assets/03. Prefabs/UI/KeyLane.prefab` · `Assets/03. Prefabs/FocusRing.prefab`
생성 도구: Tripo 이미지 생성(Claude in Chrome으로 조작)

지금 레인 그림은 전부 임시다. 테두리·표시 둘 다 `Assets/06. Sprites/Focus.png` 하나를 늘려 쓰고, 칼선은 흰 사각형이다. 이 문서는 그 자리를 채울 이미지를 정한다.

---

## 1. 공통 규칙

| 항목 | 규칙 | 근거 |
|---|---|---|
| 색 | **흰색 단색 + 검은 배경**으로 뽑는다 | 색은 코드·인스펙터가 입힌다(`Image.color` — 표시는 `focusRingColorPalette` 순환색). 그림에 색이 있으면 틴트가 탁해진다 |
| 투명 | 검은 배경을 알파로 바꾼다 — Unity 임포트 설정 **`Alpha Source = From Gray Scale`** | Tripo 출력에 알파가 없을 수 있다. 밝기 = 알파라 후처리 스크립트가 필요 없다 |
| 화풍 | **먹 붓(스미에) 획** — 마른 붓 끝이 갈라지는 거친 가장자리 | 오가타의 검술 '拍子'(`Story_Revenge.md` §2-1), 1999년 일본 무대. 필름 룩(§12-1)·툰 단색화와도 맞는다 |
| 글자 | **그림에 글자·숫자를 넣지 않는다** | 숫자는 TMP가 그린다(아래 §3). 이미지 생성은 글자 모양이 믿을 만하지 않다 |
| 가독성 | 가운데 숫자를 가리지 않는다 · 가장자리가 지저분해도 **실루엣은 한눈에 읽힌다** | §13 "새 연출은 판정을 방해하면 안 된다" |
| 해상도 | 생성 1024×1024 → 임포트 후 Sprite(Single), `Mesh Type = Full Rect` 해제, 여백은 Sprite Editor로 잘라 낸다 | 레인 실제 크기는 140 캔버스 단위 안팎이라 1024면 충분하다 |
| 저장 위치 | `Assets/06. Sprites/Lane/` | 기존 `Focus.png`와 같은 폴더 계열 |

---

## 2. 생성할 이미지

### A. `Lane_Frame.png` — 가운데 숫자 테두리
- **쓰는 곳**: `KeyLane.prefab › ShakeRoot/Frame`(`Image`, 140×140), `KeyLaneView.frame`. 판정 대상이 있을 때만 보이고 정타·변칙타에 쉐이크로 흔들린다.
- **모양**: 한 붓에 그은 **원(엔소, 円相)**. 끝이 살짝 열려 있고 획 두께는 원 지름의 약 8%. 안쪽은 비어 있다(숫자 자리).
- **주의**: 획이 너무 두꺼우면 숫자와 다툰다. 원 안쪽 지름 ≥ 전체의 75%.
- **프롬프트(영)**:
  > A single enso circle painted with one confident stroke of a dry sumi ink brush, white ink on a pure black background, slightly open gap at the top right, rough bristle texture at the edges, hollow empty center, flat 2D, centered, no text, no letters, no shading, high contrast
- **네거티브**: text, letters, numbers, color, gradient background, 3D, shadow, frame border, multiple circles

### B. `Lane_Marker.png` — 다가오는 표시(좌·우 공용)
- **쓰는 곳**: `FocusRing.prefab › LeftMarker` / `RightMarker`(`Image`, 16×96). 노드마다 한 쌍이 양옆에서 가운데로 다가와 테두리에 닿는 순간이 입력 정각이다. 대기 쌍은 알파 0.45(`queuedMarkerAlpha`).
- **모양**: **세로로 내려 그은 짧은 붓 획 하나**(위 굵고 아래로 가늘어지는 칼날 같은 획). 좌우가 대칭에 가까워야 오른쪽 표시가 그대로 쓰인다 — 비대칭이면 `RightMarker`의 `localScale.x = -1`로 뒤집는다(프리팹만 바꾸면 된다).
- **주의**: 위치가 타이밍 단서다 — **획의 가로 중심이 분명해야** 테두리에 닿는 순간이 읽힌다. 번짐·튀김을 옆으로 퍼뜨리지 않는다.
- **프롬프트(영)**:
  > A single vertical sumi ink brush stroke shaped like a short katana blade, thick at the top tapering to a sharp point at the bottom, white ink on a pure black background, crisp dry-brush edges, perfectly vertical, centered, narrow, flat 2D, no text, no splatter, high contrast
- **네거티브**: text, letters, horizontal stroke, splashes, droplets, color, sword handle, realistic sword, 3D

### C. `Lane_SlashLine.png` — 베어짐 칼선
- **쓰는 곳**: `KeyLane.prefab › ShakeRoot/CutTemplate/SlashLine`(`Image`, 240×4 → 아트에 맞춰 240×24 정도로 키운다). 정타·변칙타 순간 누른 키 방향(`PatternHandler.KeyDirection`)으로 회전해 숫자를 가로지른다. 키 5(찌르기)에는 안 나온다.
- **모양**: **가로로 빠르게 그은 가늘고 긴 획** — 가운데가 가장 밝고 양 끝이 바늘처럼 가늘어진다. 칼이 지나간 섬광 느낌.
- **주의**: 수평이어야 한다(회전은 코드가 한다). 세로 두께는 전체 높이의 10% 이하.
- **프롬프트(영)**:
  > A single fast horizontal brush slash, a thin sharp streak of white light like a katana cut, brightest in the middle and tapering to needle-thin points at both ends, faint dry-brush texture, perfectly horizontal, centered, on a pure black background, flat 2D, no text, high contrast
- **네거티브**: text, letters, vertical, curved, color, sparks scattered, multiple lines, 3D, sword

---

## 3. 생성하지 않는 것

| 대상 | 이유 · 대신 |
|---|---|
| 숫자 1~9(가운데 숫자 · 표시의 작은 숫자 · 조각 사본) | 이미지 생성은 글자 모양이 흔들린다. **TMP 폰트**로 그린다 — 지금은 `LiberationSans SDF`. 붓글씨 느낌이 필요하면 폰트 교체로 다룬다(별도 결정) |
| 개시 링 고리(`FocusRing.prefab` 루트 `background`) | 적 몸에 붙는 링이라 레인과 성격이 다르다. 필요하면 A(`Lane_Frame`)를 그대로 쓴다 |
| 판정 색 이펙트(Perfect/Good) | `EffectManager` 카탈로그 소관 — 이번 범위 밖 |

---

## 4. 적용 절차 (생성 후)
1. Tripo에서 A·B·C를 각각 생성(시드·변형 여러 장 중 고른다) → PNG 다운로드.
2. `Assets/06. Sprites/Lane/`에 넣고 임포트: Texture Type `Sprite (2D and UI)` · `Alpha Source = From Gray Scale` · `Alpha Is Transparency` 켬.
3. Sprite Editor로 여백 자르기(B·C는 획만 남게 좁게).
4. 프리팹 배선(Unity CLI): `KeyLane › Frame` ← A, `FocusRing › LeftMarker/RightMarker` ← B, `KeyLane › CutTemplate/SlashLine` ← C(크기 조정). `Image.preserveAspect` 켬.
5. BattleScene 플레이로 확인 — 테두리가 숫자를 안 가리는지, 표시가 닿는 순간이 읽히는지, 칼선 방향이 보이는지.

## 5. 체크리스트
- [x] A `Lane_Frame` 생성 · 선택 (4장 중 3번째)
- [x] B `Lane_Marker` 생성 · 선택 (4장 중 1번째)
- [x] C `Lane_SlashLine` 생성 · 선택 (2장 중 2번째)
- [x] 임포트 설정 · 여백 자르기 (`Alpha Source = From Gray Scale`, 스프라이트 rect = 밝기 25% 이상 바운딩 박스 + 4px)
- [x] 프리팹 배선 · 플레이 확인 (BattleScene)

## 6. 가시성 개선 (기획 제안 반영, 2026-11-21)
- 원인: 크기(720p에서 테두리 지름 ≈ 화면 높이 6~8%, 표시 폭 ≈ 2px) + 뒷판 없음(나뭇결 판자 선과 세로 표시가 같은 모양이라 묻힘).
- 적용: `KeyLane` 루트 배율 1.9 · 표시 높이 96 → 200(원본 비율) · 도착 자리 ±149 · 시작 거리 420 → 685 · 표시 키 번호 폰트 26 → 50 · 대기 쌍 알파 0.45 → 0.6.
- 뒷판 이미지 2장(Tripo, 각 2장 중 2번째): `Lane_PlateBand`(가로 먹 띠, 4:3 생성) · `Lane_PlateDisc`(먹 원판). 흰 획 + 검은 배경 → 밝기 = 알파, 색은 `Image.color` 먹빛 #0B0A0A(띠 0.55 · 원판 0.7).
- 남은 제안(미적용): 표시 본체 상아색 #F2EBDD 고정 + 팔레트는 끝 악센트, 숫자·표시 어두운 외곽선.

## 7. 작업 메모
- ⚠ **Tripo 다운로드 파일은 확장자만 `.png`이고 실제는 WebP다** — Unity가 못 읽는다(텍스처가 비어 나온다). `ffmpeg -i in.png -c:v png out.png`로 진짜 PNG로 바꿔 넣었다.
- 생성 모델: Nano Banana 2, 1:1. A 엔소는 프롬프트(획 = 지름 8%)보다 획이 두껍게 나왔다(약 15%).
- 배선 크기: 표시 9.8×96(원본 비율 유지), 칼선 240×19.75. 1280×720 캡처에서 표시가 가늘고 레인 전체가 작다 — 크기 조정은 다음 결정.
