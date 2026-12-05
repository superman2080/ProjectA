# ShotStudio — 캐릭터 일러스트 · 대사 초상 생성 툴

> 루트 `CLAUDE.md` 섹션 표의 §19. 이 폴더 파일을 다룰 때 자동으로 읽힌다.

### 19. Character Shot Studio (에디터 전용)
- **그림 규칙의 원천은 `docs/ArtDirection/ArtDirection.md`다** — 그림체 · 배경 태그는 그 데이터 사본 `Assets/04. Datas/ArtDirection/ArtDirection.json`의 프롬프트 블록(`illustration2D` · `illustrationBackground`)에서 **읽는다**(`ShotStyleProfile.StylePositive` 등, `ArtDirectionData`). 프로필 에셋의 같은 필드는 JSON이 없을 때의 예비값이다. 생성 설정(체크포인트 · denoise 등)과 표정 프리셋은 프로필 에셋에 있다.
- **흐름**: 프리뷰 씬에 인물 사본(`ShotPoser`, 열린 씬 무변경) → 자세 · 표정 · 칼 표시 → 카메라 프리셋 렌더 → 로컬 WebUI(`ShotWebUiClient`, 127.0.0.1만) → ① 기준 그림(언제나 img2img + canny, 단색 배경 — 배경을 켜면 그 그림의 배경 칸만 인페인트로 다시 그린다, 투명이면 배경 칸 알파 0) ② 표정마다 기준 그림의 얼굴만 다시 그리기(img2img denoise 0 + ADetailer) → `문서/KillerTuneShots/{캐릭터}/`에 PNG + 같은 이름 `.json`(`ShotGenerator`).
- **창의 미리보기 · 썸네일 · 생성 캡처는 `ShotPoser.Render` 한 경로다** — 따로 만들면 미리보기와 결과가 어긋난다.
- ⚠ **자세는 `AnimationClip.SampleAnimation`이다**(`ClipMarkPreview`의 PlayableGraph 경로가 아니다) — 프리뷰 씬 사본에서 그래프 평가가 뼈를 안 움직이는 모델이 있다(`Enemy_HannyaYakuza` 실측). 구도는 몸 경계 · 머리 뼈 기준이라 루트 모션 이동과 무관하다. 다듬기는 `HumanPoseHandler` 근육값 더하기.
- ⚠ **VRM 표정은 표정 에셋의 모프 바인딩을 직접 쓴다**(`Vrm10Instance.Runtime`은 플레이 중에만 선다). 슬롯이 비면 블렌드셰이프 **이름**으로 찾는다 — `Kira_Girl`은 슬롯이 비고 `EA_happy_eye` · `EA_brow_happy` 같은 눈 · 눈썹만 있다(입 없음).
- ⚠ **그림체 태그에 `desaturated`를 넣지 않는다** — 인물 강조색(키라 진홍)이 갈색으로 바랜다. 채도는 `muted colors`로만, 강조색은 인물 태그 가중치로 지킨다.
- **배경 칸은 `ShotMask` 하나가 찾는다**(가장자리 색과 가까운 픽셀을 가장자리부터 이어 칠하기) — 배경 인페인트 마스크 · 투명 PNG가 같은 함수다. ⚠ 인물을 처음부터 배경과 함께 그리면 강조색이 머리로 번진다(QA BUG-2) · 배경이 단색으로 남는다(BUG-7).
- **칼**: 이름에 `weaponKeywords`(Weapon · Katana · Sword · Sheath · Blade)를 포함한 오브젝트 아래 렌더러.
- **[초상 세트에 등록]** = 가져오기 + 대사 초상 세트(`04. Datas/Portraits/{id}.asset`)의 그 표정 칸(docs/DialogPortrait). 표정 = 기록의 `expression` → 파일 이름 끝 조각 → `base`면 기본 표정.
- **결과는 프로젝트 밖에 쌓고**, 쓸 그림만 [프로젝트로 가져오기] → `Assets/06. Sprites/Portraits/{캐릭터}/`(스프라이트). 출력 · WebUI 경로는 `EditorPrefs`(PC별).
- **Claude 재생성 진입점**: `ShotStudio.ShotGenerator.RegenerateFromJson(jsonPath, overridesJson)`(`ShotOverrides`, -1 = 그대로) — 비동기, 새 PNG 경로를 즉시 돌려주고 실패면 `.error.txt`. 툴 안에서 외부 API를 부르지 않는다.
- ⚠ 생성 중 리컴파일되면 진행 중인 비동기 생성이 끊긴다.
- 가이드: `docs/!Guides/Guide_CharacterShotStudio.md`
