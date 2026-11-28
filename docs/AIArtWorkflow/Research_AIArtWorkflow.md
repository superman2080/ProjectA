# Research — AI 이미지 워크플로(현업 사례 · 로컬 환경)

## 1. 현업에서 쓰는 방식 (2025~2026 공개 자료 기준)
- **AI는 초안, 마무리는 사람** — 컨셉·무드 탐색에 AI를 쓰고, 최종 에셋은 페인트오버(덧칠)로 끝낸다. AI 바탕에 덧칠하는 방식이 표준이 돼 가고 있다는 분석이 있다.
- **3D 블록아웃 → ControlNet** — 회색 블록아웃이나 렌더를 depth/canny 입력으로 넣어 구도·원근·스케일을 고정하고, AI에게는 칠만 맡긴다. AI 단독 그림은 스케일이 틀리기 쉬워 블록아웃으로 검증하라는 권고도 있다.
- **역할 분담** — 탐색은 클라우드 모델(Midjourney 등), 통제가 필요한 생성은 SD/Flux + ControlNet(ComfyUI 또는 WebUI).
- **일관성** — 스튜디오는 자체 그림체 LoRA를 학습시켜 세트 전체의 톤을 맞춘다. 남의 스타일 LoRA는 라이선스·출처 문제로 상용 에셋에 잘 쓰지 않는다.
- ⚠ 확인 필요: 아래 출처는 대부분 툴 벤더·교육 블로그라, 특정 대형 스튜디오의 실제 파이프라인으로 검증된 내용은 아니다.

출처
- https://altheragames.com/en/blog/ai-asset-pipeline-stable-diffusion-ue5
- https://www.ixiegaming.com/blog/from-sketch-to-screen-the-evolution-of-game-art-pipelines/
- https://metabulagames.com/en/blog/game-art-outsourcing-in-2026-2027-hybrid-ai-pipelines-qa-and-data-security/
- https://www.findaiverse.com/blog/ai-game-concept-art-2026/
- https://jobzonerisk.com/roles/concept-artist
- https://huggingface.co/xinsir/controlnet-union-sdxl-1.0

## 2. 로컬 환경 (점검 결과)
- GPU: RTX 3060 12GB — SDXL(Pony) 1024px 생성 + ControlNet 1개는 무리 없이 돌아간다.
- 프로그램: Stable Diffusion WebUI reForge (`C:\Program Files\Stable Diffusion\stable-diffusion-webui-reForge`)
- 체크포인트(Pony 계열 4종): `waiANIPONYXL_v140` · `hassakuXLPony_v13BetterEyesVersion` · `autismmixSDXL_autismmixPony` · `prefectPonyXL_v6`
- 내장 확장: ControlNet(sd_forge_controlnet) · IP-Adapter · Fooocus inpaint · Marigold/NormalBAE 전처리기 · MultiDiffusion · soft-inpainting
- 비어 있던 것: ControlNet 모델 · 얼굴·손 자동 보정(ADetailer)

## 3. Pony 계열 특성
- 품질 태그(`score_9, score_8_up, …`)와 `source_anime`, `rating_safe` 태그가 결과를 크게 좌우한다.
- 캐릭터에는 강하지만 배경·소품·아이콘에는 약하다 → ControlNet으로 형태를 잡아 주면 보완된다.
- 이미지 안 글자(일본어)는 거의 못 쓴다 → 문서·팩스 소품의 글자는 나중에 직접 얹는다.
- 커뮤니티 Pony 모델·LoRA는 라이선스가 제각각이다 — 출시할 에셋에 쓸 모델은 원문 라이선스를 확인해야 한다.

## 4. 결정
- 추가: SDXL ControlNet 4종(xinsir, Apache-2.0) + ADetailer + 프롬프트 프리셋(styles) 6종.
- 추가 안 함: 커뮤니티 스타일 LoRA — 라이선스 불명확, 그림체 통일은 자체 LoRA 학습이 정답. 필요해지면 따로 진행.
- 설정 기본값은 기존 것을 유지한다(가이드에 권장값만 적는다).
