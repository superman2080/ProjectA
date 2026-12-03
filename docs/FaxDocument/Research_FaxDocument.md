# Research — 팩스 절연장(문서) · 외곽선 비침 · 다국어 · 사진

요청(2026-12-03):
1. 튜토리얼에서 종이 뒤로 팩스(기계) 외곽선이 보인다.
2. 오노 절연장 문면을 일본어 고정이 아니라 한국어 · 다른 언어도 쉽게 붙이게.
3. 절연장에 오노 이미지를 넣는다.

## 1. 지금 있는 것

### 3D 종이 둘 — 같은 문면을 손으로 복제해 둠
| 경로 | 쓰임 | 구조 |
|---|---|---|
| `Office/FaxPaper` (Tutorial 씬) | 팩스 출력 → 집기(`TL_FaxPrint` · `TL_TakePaper`) | 월드 Canvas 210×297, 스케일 0.001 · `FaxPaperFeed` · `Mask`(`RectMask2D`, 출력구) / `Paper`(Image) / 문면 |
| `Garage/HandFax` (꺼짐) | 옛 주차장 어깨 샷(`Cam_FaxShoulder`) | 월드 Canvas, 같은 `Paper` / 문면 |

문면 = `Paper` 자식: `Header`(受信 11.12.27 23:41 P.01) · `Rule` · `Title`(絶 縁 状) · `Photo`(회색 상자 + `PhotoHead` · `PhotoBody` 상자 둘 = 사진 자리 표시) · `Name`(大野) · `Reason`(組の金 横領) · `Place`(場所　…駐車場) · `Footer`(黒塚組 本部). 전부 TMP + `FontRoleBinding`(Display, `mplus-2c-bold`).

### 문서 UI — `DocumentView` (`UI/DocumentView.cs`, `DocumentCanvas` Overlay 정렬 100)
- `Root` / `Dim`(검정 0.55) / `Sheet` 630×891 / `HalfLeft` · `HalfRight`(톱니 stencil `Mask`) / 각 `Image` = **`Doc_Tutorial_Ono.png`**(3D 문면을 PNG로 뜬 것 — 일본어가 구워져 있다).
- `DocumentStep`(`SequenceSpace`, `[SerializeReference]`)이 `Sprite image`를 넘겨 `Show(Sprite)`.
- 630×891 = 3D 종이 210×297의 정확히 3배.

### 언어
- 언어 설정이 없다(Localization 패키지 없음, `SystemLanguage` 사용처 없음). 대사는 한국어 문자열 그대로.
- 설정 저장 창구는 `GameProgress` 하나(`ShowRingKeyLabel`과 같은 방식).
- 폰트: Display 폰트(`mplus-2c-bold`)는 한글이 없지만 **TMP Settings 전역 폴백 = Body(한글) 폰트**라 한글이 그대로 찍힌다. 라틴도 된다.

### 오노 이미지
- `04. Datas/Portraits/Ono.asset`(`PortraitSet`) 기본 표정 `무표정` = `06. Sprites/Portraits/Ono/서있기_…_r195926.png`(1024², 투명 배경, 컬러 일러스트).
- 시나리오 원문: 사진은 **흑백 망점, 얼굴은 알아볼 수 있다**(`Scenario_Tutorial.md` 3행). 루트 CLAUDE.md §13: 팩스 사진 속 얼굴이 뭉개지는 건 **키라**뿐.

## 2. 외곽선 비침의 원인
- 외곽선은 `ScreenOutline`(풀스크린 패스, `Assets/Shaders/CLAUDE.md`) — **카메라 깊이 텍스처**의 차이로 선을 찾는다.
- 3D 종이는 **월드 공간 Canvas(UI = 투명 큐, 깊이를 안 쓴다)** → 깊이 텍스처에는 종이가 없고 그 뒤의 팩스기 · 책상만 있다 → **팩스기 실루엣 선이 종이 위에 그려진다**.
- 해결 방향: 종이 바로 뒤에 **깊이를 쓰는 불투명 판**(쿼드)을 둔다. Canvas는 판보다 앞(0.5mm)이라 ZTest를 통과한다. 그러면 선은 종이 테두리에서만 생긴다.
  - 판은 `Paper` 자식이라 출력 애니메이션 · 손 집기를 그대로 따라간다. 출력구 안쪽(마스크 밖)은 팩스기 몸통에 가려진다 — 확인 필요.

## 3. 제약
- `DocumentStep`은 `[SerializeReference]` — 클래스 이름 · 네임스페이스 유지. 필드 추가/삭제는 괜찮다.
- 문서 UI는 두 반쪽이 **같은 문면을 각각** 그려야 한다(stencil Mask 둘).
- 씬 `Tutorial`이 지금 저장 안 된 변경이 있는 상태(dirty)다 — 씬 저장 시 같이 저장된다.
