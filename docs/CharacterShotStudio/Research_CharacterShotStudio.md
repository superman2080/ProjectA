# Research — Character Shot Studio (캐릭터 일러스트 · 대사 초상 자동 생성 툴)

## 0. 목적
대사 창의 얼굴 그림과 전신 · 토르소 일러스트를 **같은 인물 · 같은 그림체 · 같은 구도**로 반복해서 뽑는다. 사람이 고르는 것은 자세(클립 · 프레임 · 다듬기) · 카메라 · 표정뿐이고, 3D 모델 캡처 → 로컬 Stable Diffusion 생성 → 프로젝트 저장은 Unity 에디터 창 하나가 처리한다.
- 규칙 원천: `docs/ArtDirection/ArtDirection.md` · 수동 절차: `docs/!Guides/Guide_AIArtWorkflow.md`

## 1. 수동 테스트로 확인한 것 (2026-11-28)
| 단계 | 방법 | 결과 |
|---|---|---|
| 모델 캡처 | `EditorSceneManager.NewPreviewScene` + 프리팹 인스턴스 + 카메라 `scene` 지정 + `Camera.Render` → RenderTexture → PNG | URP · MToon 그대로 렌더됨. 열린 씬 무변경 |
| 모델 → 그림 | img2img(렌더, denoise 0.55) + ControlNet canny 0.7 | 형태 · 색이 모델과 같다 |
| 배경 있는 그림 | txt2img + canny 0.65(끝 0.8) + depth 0.5(끝 0.7) | 자세 유지, 색은 가중치 태그가 필요 |
| 필름 룩 그림체 | 1990s · retro · flat color · muted 태그 + 선명함 계열 부정 | 방향 확정. 배경이 빠지는 경향 → 배경 가중치 태그 |
| 표정 차분 | img2img denoise 0 + ADetailer 얼굴만 다시 그리기(denoise 0.55, 표정 태그) | 몸 · 옷 · 배경 동일, 얼굴만 바뀜. 4표정 모두 읽힘 |

## 2. 재사용할 코드
- **`ClipMarkPreview`**(`Pattern/Editor/`) — `PreviewRenderUtility` 3D 프리뷰 + 클립 샘플링(Animator + PlayableGraph, 루트 모션 끔 — 게임과 같은 포즈) + 스크러버. 프리뷰 사본에서 게임 스크립트를 떼는 `StripBehaviours` 포함. ⚠ `Sampler`가 private 중첩 클래스이고, 렌더 해상도 · 카메라를 밖에서 정할 수 없다(뷰 크기 · 회전 드래그 고정). 캡처용 고해상도 렌더는 별도로 필요하다.
- **휴머노이드 근육값 포즈** — 선례: `Kira_HalfCrouch.anim`(StandIdle과 CrouchIdle 근육값 55% 섞기, docs/FaxWalkPickup). 다듬기 슬라이더(고개 · 상체 비틀기)는 `HumanPoseHandler`로 근육값을 더하는 방식이 같은 길이다. 현재 코드에 `HumanPoseHandler` 사용처는 없다.
- **VRM 표정** — `KiraExpressionTest`가 `Vrm10Instance.Runtime.Expression.SetWeight(ExpressionKey, w)`를 쓴다. ⚠ `Runtime`은 플레이 중 초기화되는 객체라 **에디터 프리뷰 사본에서는 확인 필요**. 대안: VRM 표정 에셋의 모프 바인딩(블렌드셰이프 이름 · 가중치)을 읽어 `SkinnedMeshRenderer.SetBlendShapeWeight`로 직접 쓴다.
- **서 있는 자세** — `99. External Assets/Samurai_Katana/Animations/Basic/StandIdle.FBX`(컷신 `CutsceneStandIdle.controller`가 쓰는 자세). 토르소 기본 자세 후보.
- **칼** — `Player_KiraGirl`은 칼이 손 뼈(`hand.R/WeaponSocket_R`)에 붙어 있다(§6). 토르소 · 대사 초상에는 칼을 숨겨야 한다(소켓 하위 렌더러 끄기).

## 3. 자세 재료 (프로젝트에 있는 클립)
| 폴더 | 수 | 쓰임 |
|---|---|---|
| `99. External Assets/Dialogue_Anims/Animations` | 106 | 대화 몸짓 — HandOnHip 17 · Casual 20 · ToughGuy 15 · Expressive 19 · ElbowRest 8 · Creep 10 등 |
| `05. Animations/Clip/Idle` · `Samurai_Katana/.../Basic` | 10+ | 서 있기 · 대기 · 반쯤 웅크림 |
| `05. Animations/Clip/Move` | 20 | 걷기 · 달리기 · 회피 |
| 전투 클립(키 베기 · 패턴) | 다수 | 전투 장면 일러스트용(라이브러리 폴더 하나로만) |
- **없는 자세**: 앉기 · 팔짱 · 물건 들기 → 외부 클립(Mixamo 등, 사용자가 직접 받아 폴더에 넣음)으로 채운다.

## 4. 로컬 생성 환경
- WebUI reForge: `C:\Program Files\Stable Diffusion\stable-diffusion-webui-reForge` — 실행 `venv\Scripts\python.exe launch.py --no-half-vae --api --skip-install`(ADetailer 의존성 설치 완료). API `http://127.0.0.1:7860`.
  - 준비 확인: `GET /sdapi/v1/scripts`에 `adetailer` 포함 · `GET /controlnet/model_list`에 `xinsir_canny_v2_sdxl` 등 포함.
  - ⚠ 설치 경로는 PC마다 다르다 → 프로젝트에 저장하지 않고 `EditorPrefs`에 둔다.
- 생성 시간(RTX 3060): 832×1216 한 장 약 30~60초, 얼굴만 다시 그리기 약 10~15초.
- 보안: 요청은 이 PC 안(127.0.0.1)으로만 간다. 외부 전송 없음.

## 5. 제약 · 위험
- 생성은 수십 초 — 에디터를 멈추면 안 된다(비동기 요청 + 진행 표시 + 취소).
- 생성 결과 PNG를 `Assets/` 안에 두면 저장소에 커밋된다(장당 1~3MB).
- ControlNet 모델 이름에 해시가 붙는다(`xinsir_canny_v2_sdxl [ab7dc06d]`) — 이름 앞부분으로 찾아야 한다.
- VRM 스프링 본은 에디터 프리뷰에서 안 돈다 — 머리카락 · 머플러는 기본 자세로 렌더된다(그림 단계에서 문제 없음).
- 체크포인트 · LoRA의 상업 라이선스는 별도 확인 필요(`Guide_AIArtWorkflow.md` §7).
