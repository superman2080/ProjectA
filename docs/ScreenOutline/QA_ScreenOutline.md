# QA_ScreenOutline

검증일 2026-12-03 · Unity 6000.3.11f1 · 에디터 연결됨(Unity CLI) · GPU RTX 3060 · 코드 · 씬 · 에셋 수정 없음(QA 중 켜고 끈 피처 활성은 전부 원복, 씬 저장 없음).
최종 상태: `Tutorial` 씬이 열려 있음(dirty = false), `ScreenOutline` 활성 = True(PC · Mobile), 플레이 모드 종료.

판정 요약: **Plan 대조 통과(Step 5만 Plan 표시대로 부분 완료). 버그 없음(Major 이상 0). 관찰 3건(Minor/의견).**

## Plan 대조

| Step | 상태 | 근거 |
|---|---|---|
| 1 셰이더 | 완료 | `Assets/Shaders/AnimeScreenOutline.shader:11` `Hidden/AnimeScreenOutline` · 대각 4샘플(`:78-81`) · 상대 깊이 차이(`:94-97`) · 노멀 각(`:99-105`) · 하늘 제외(`:60-67`, `:87`) · 1080p 기준 굵기(`:75`) · 거리 페이드(`:108`) · `Blend SrcAlpha OneMinusSrcAlpha`(`:35`). 셰이더 컴파일 `isSupported = true`. |
| 1 머티리얼 | 완료 | `AnimeScreenOutlineMaterial.mat` `_LineColor` = (0.0627, 0.0745, 0.1098) = #10131C, 팔레트 `outline`(`ArtDirection.json:20`)과 일치. `_LineWidth 1.5` · `_DepthThreshold 0.06` · `_NormalAngle 40` · `_FadeStart/End 25/80` · `_Intensity 1` = Plan 기본값. |
| 2 피처 · 두 렌더러 | 완료 | `PC_Renderer`(10개) · `Mobile_Renderer`(5개) 모두 `ScreenOutline` = `FullScreenPassRendererFeature`, injection `AfterRenderingPostProcessing`, `fetchColorBuffer` = False, requirements = `Depth, Normal`, 재질 `AnimeScreenOutlineMaterial`. 이름 두 렌더러 동일. |
| 2 순서 | 완료 | PC: `… FinaleBackground, FinaleActors, ScreenOutline, ToonPosterize, FilmScratch`. Mobile: `FinaleBackground, FinaleActors, ScreenOutline, ToonPosterize, FilmScratch`. |
| 2 에셋 무결성 | 완료 | `m_RendererFeatureMap`이 `m_RendererFeatures`와 항목별 localId 일치(PC 10/10 · Mobile 5/5, `AssetDatabase.TryGetGUIDAndLocalFileIdentifier` 대조). `m_Active: 0`은 기존 `CharacterOutline` · `FinaleBackground` · `FinaleActors`뿐(PC 3 · Mobile 2). |
| 2 Mobile 노멀 | 완료(문서 확인) | PC SSAO `Source: 1`(DepthNormals)이라 PC는 사전 패스 추가 없음 — CLAUDE.md 서술과 일치. Mobile 비용 측정은 Step 5 미완. |
| 3 §14 끄기 | 완료 | `FinaleSilhouetteDirector.cs:66-69` `outlineFeatureName = "ScreenOutline"`, `:414` `scratchFeatureName` 과 같은 분기에서 `SetActive(!on)`. 복구는 `SetFeatures(false)`(`:328` `Restore`) — 기존 세 경로(노출 종료 · `OnAllPatternsCleared` · `OnDisable`)가 그대로 든다. |
| 4 캐릭터 · 기습 | 부분 | MToon 외곽선 꺼짐은 Plan 기록만 확인(재질 직접 조회는 이번에 안 함 — 확인 필요). 두 겹 여부는 플레이 렌더에서 키라 · 적에 선이 한 겹만 보임. 기습 강조 겹침은 아래 TC-12로 확인. |
| 5 튜닝 · 측정 | 부분(Plan 표시와 동일) | 이번에 한 것과 못 한 것은 아래. |
| 6 문서 | 완료 | `Assets/Shaders/CLAUDE.md` §12-1 넷째 층(순서 · 함정 · 굵기 · 색), `Effect/CLAUDE.md` §14 줄이 `ScreenOutline`을 긁힘과 같이 부호 반대로 끈다고 갱신. 문서의 "SSAO = DepthNormals"는 에셋과 일치. |
| 범위 밖 | 없음 | 변경: 셰이더 · 머티리얼 · 렌더러 2 · `FinaleSilhouetteDirector` 한 줄 + 필드 · 문서 2. Plan 외 변경 없음. (`ArtDirection` 폴더 등은 별개 작업.) |

## 테스트 케이스

환경 표기: 씬 · 렌더 방식. 판정 창 값은 이 기능과 무관(해당 없음).

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 에디터 연결 | 셰이더 `Shader.Find("Hidden/AnimeScreenOutline")` | 존재 · `isSupported` | Pass |
| TC-02 | 정상 | | 머티리얼 `_LineColor` vs 팔레트 `outline` | #10131C 동일 | Pass |
| TC-03 | 회귀 | | 두 렌더러 피처 이름 · 순서 · 주입점 · requirements 조회 | Plan 표와 동일, 이름 동일(§14가 이름으로 찾음) | Pass |
| TC-04 | 회귀 | | `m_RendererFeatureMap` vs 리스트 localId | 전부 일치 | Pass |
| TC-05 | 정상 | `BattleScene` 열림, 리플렉션으로 `FinaleSilhouetteDirector.SetFeatures(true)` | 두 렌더러의 `ScreenOutline`/`FilmScratch`/`ToonPosterize`/`FinaleActors`/`FinaleBackground` 활성 · `transparentLayerMask` 기록 | 노출 중 `ScreenOutline` 꺼짐 · `FilmScratch` 꺼짐 · `ToonPosterize` 유지 · 두 Finale 피처 켜짐 | Pass (PC · Mobile 동일: Outline False, Scratch False, Toon True, Background/Actors True, mask 0) |
| TC-06 | 회귀 | TC-05 직후 `SetFeatures(false)` | 활성 상태 원복 | Outline True · Scratch True · Background/Actors False · mask −1 | Pass |
| TC-07 | 정상 | `Tutorial` 편집 모드, `Cam_` 13곳, 임시 카메라 렌더(1280x720) 켬/끔 | 선이 생김 · 변화 픽셀 > 0 | 0.4~5.4% 픽셀 변화, 건물 · 인물 · 차 · 기둥 모서리에 어두운 남색 선 | Pass |
| TC-08 | 경계 | `Cam_DropBack`(밤하늘 + 옥상) | 하늘과 건물 윗선 경계 | 하늘 경계에 선 없음(결정 1) | Pass (눈으로 확인, 상단 150px 변화 0). 단 근경 카메라(`OnoTalk` 등)의 상단 변화는 하늘이 아니라 건물 외벽 모서리 |
| TC-09 | 정상 | `BattleScene` 플레이, `timeScale = 0`으로 프레임 고정, `capture_game_view source=screen` 켬/끔/켬 | 선 생김, 재현(켬 vs 켬2 차이 ≈ 0) | 켬 vs 끔 1.86% 픽셀 차이, 켬 vs 켬2 0.05% | Pass |
| TC-10 | 회귀 | TC-09 같은 프레임 | 판정 UI(오버레이 Canvas: 중앙 숫자 링, 양옆 표시, 점수 · 콤보) 가림 | 켬/끔에서 UI 동일 | Pass (UI 영역 눈으로 동일, 오버레이는 풀스크린 패스 뒤) |
| TC-11 | 경계 | 같은 프레임 | 어두운 인물 위 선 가시성 | 선이 읽힌다 | 의견: 검은 실루엣 적 위에서는 남색 선이 거의 안 보임(OBS-2) |
| TC-12 | 회귀 | 같은 프레임, 비치는 적 한 명에 `EnemyView.SetHighlight(true)` | 주황 기습 띠와 화면 외곽선 공존 | 주황 띠가 또렷하게 남음 | Pass (켬: 띠 안쪽에 어두운 선이 얇게 겹칠 뿐 띠 가림 없음) — 실제 기습 발동 경로(`DodgeDirector`)가 아니라 강조 함수 직접 호출 |
| TC-13 | 정상 | 3씬 · 아트 디렉션 `ArtSceneCheck.Run()` | 실행 · 결과 | `Tutorial` 실행됨 · 나머지 둘은 메인 카메라 없음 | 결과는 `docs/ArtDirection/Violations_ArtDirection.md` 1-1 |
| TC-14 | 정상 | `Explore_Tutorial` · `Explore_Stage1` 편집 모드 | 켬/끔 스크린샷 | 두 씬 모두 편집 모드엔 카메라 없음(`CombatRig` 플레이 중 가산) | `Explore_Tutorial`은 `Cam_` 13곳을 임시 카메라로 렌더해 Pass(선 생김). `Explore_Stage1`은 편집 모드 씬뷰 위치에서 하늘 + 바닥뿐 — 의미 있는 비교 불가, **미실행으로 간주** |
| TC-15 | 정상 | `BattleScene` 플레이 | 피처 켬/끔 GPU 프레임 시간 | 증가분이 작음 | 아래 TC-15 표. 결론: 증가 약 +0.3ms(4%), 노이즈 큼 — 참고값 |
| TC-16 | 정상 | `Mobile_Renderer` | 모바일 노멀 사전 패스 비용 | Plan이 요구(Step 5) | 미실행 — 에디터 PC 품질로만 실행, 모바일 기기 · 빌드 없음 |
| TC-17 | 회귀 | 플레이 종료 후 | 렌더러 에셋 피처 상태가 원래대로 | `ScreenOutline` 켬 · 다른 피처 원래 값 | Pass (PC · Mobile) |
| TC-18 | 회귀 | 실제 마무리 실루엣 발사(`Fire()`) 경로 | 곡 중단 · OnDisable 복구 | 정적 코드 리뷰로 `Restore()` 세 경로가 `SetFeatures(false)`를 부른다 확인 | 부분(정적 분석만). 실제 실루엣 발사 · 곡 중단 플레이는 하지 않음 |

### TC-15 GPU 측정

방법: 플레이 중 `FrameTimingManager`(`IsFeatureEnabled = True`)로 상태당 300프레임(전환 후 30프레임 버림) 평균 `gpuFrameTime`, 켬/끔을 번갈아 두 번 실행. `timeScale` 0(연출 고정). 조건: 에디터 Game 뷰 3840x2160, vsync 0, `PC_Renderer`, RTX 3060.

| 실행 | 켬(ms) | 끔(ms) |
|---|---|---|
| 1 (켬 시작, 3쌍) | 1.18 / 4.83 / 7.11 | 1.22 / 6.74 / 6.86 |
| 2 (끔 시작, 4쌍) | 8.14 / 7.56 / 7.37 / 8.22 | 7.77 / 7.32 / 7.35 / 7.64 |

- 실행 1은 앞 구간(1.2ms → 4.8ms)이 워밍업 · 에디터 상태로 흔들려 **버린다**. 실행 2(안정 구간): 켬 평균 7.82ms, 끔 평균 7.52ms, **차이 +0.30ms(약 4%)**.
- 한계: 에디터 측정이라 CPU 프레임 시간이 10~24ms로 크게 흔들림, 쌍 사이 편차(±0.4ms)가 증가분과 같은 크기. 모바일 · 빌드 · 1080p는 안 함. 즉 "큰 비용은 없다" 정도만 말할 수 있고 정밀 수치로는 쓰지 않는다.

### 스크린샷 · 산출물(전부 `Temp/`, 저장소 밖)

- 편집 모드 켬/끔: `Temp/QA_ScreenOutline/{Tutorial,ExploreTutorial,BattleScene,Explore_Stage1}/*_on.png|*_off.png`
- 플레이: `Temp/QA_ScreenOutline/play/frz_on.png` · `frz_off.png`(같은 프레임 켬/끔) · `amb_on.png` · `amb_off.png`(기습 강조) · `battle_on/off.png`(정지 안 한 비교용)
- ⚠ `play/pause_*.png`는 `isPaused`로 멈춘 Game 뷰가 재렌더를 안 해서 켬/끔이 동일한 캡처다(무효). 비교는 `timeScale = 0`으로 한 `frz_*`와 `amb_*`를 쓴다.

## 버그

없음(Critical · Major · Minor 재현 가능한 결함 없음).

## 관찰(버그 아님, 의견 · 후속 후보)

### OBS-1 (Minor, 의견): 네온 간판의 글자가 선에 묻힌다
- 환경: `Tutorial`/`Explore_Tutorial` `Cam_OnoTalk`, 편집 모드 켬/끔 렌더(`Temp/QA_ScreenOutline/Tutorial/Cam_OnoTalk_on.png`).
- 현상: 좁은 네온 간판(세로 "カラオケ" · "ホテル" 등)의 글자 가장자리와 외곽 틀에 선이 겹쳐 끔 상태보다 글자가 읽기 어렵다. 밝은 간판 안쪽 노멀/깊이 변화(발광 후광 메쉬 추정 — 확인 필요)에 선이 몰린다.
- 근거: Plan Step 5의 "잔굴곡에 선이 몰리는 소품이 있으면 기록". 규칙 위반은 아님.
- 후속: 임계값 상향 또는 소품별 제외 여부는 사용자 결정.

### OBS-2 (Minor, 의견): 검은 실루엣 적 위 선이 거의 안 보인다
- 환경: `BattleScene` 플레이, `frz_on.png`. 선 색 #10131C가 검은 적(≈#0A0A0A) 위에서 대비가 거의 없다 — `Shaders/CLAUDE.md`가 "의도된 값"이라 적은 것과 일치. 외곽선이 적 윤곽에 도움이 되지 않으므로 기대 효과(셀 느낌)는 배경 · 키라 쪽에서만 난다.

### OBS-3 (정보): 아트 디렉션 검사 영향
- `ArtSceneCheck`(`Tutorial`)에서 선 켠 상태의 어둠 비율은 끔과 ±1%p 이내. 외곽선이 검사 통과 여부를 바꾼 곳은 없음(`Explore_Tutorial` 대체 렌더의 `DropFall` 경계값 55% 하나가 켬/끔에서 PASS↔FAIL로 갈린 것은 소수점 차이).

## 확인하지 못한 것

- Step 4: 키라 · 오노 · 오가타 MToon 외곽선 "전부 꺼짐"을 재질에서 직접 재확인하지 않았다(Plan 기록 신뢰).
- Step 5: `BattleScene` 실제 기습 발동(`DodgeDirector` 경로)과의 겹침 — `SetHighlight(true)` 직접 호출로만 확인. `Explore_Stage1` 의미 있는 켬/끔 비교 · 모바일 비용 · 빌드 · 1080p 측정 미실행. 실제 마무리 실루엣 발사 시의 화면(선이 실제로 꺼지는지 시각 확인) 미실행.
- 플레이 중 리컴파일 없음(해당 없음).
- 작업 중 에디터가 한 차례 재시작 · 씬 목록이 바뀌어 보인 구간이 있었다(내가 연 씬이 아님). 사용자의 미저장 변경 유무는 내가 확인하지 못함.
