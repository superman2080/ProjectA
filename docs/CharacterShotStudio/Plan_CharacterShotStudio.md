# Plan — Character Shot Studio

근거: `Research_CharacterShotStudio.md` · 규칙: `docs/ArtDirection/ArtDirection.md`
메뉴: `Tools/Character Shot Studio` · 코드: `Assets/02. Scripts/ShotStudio/Editor/`(에디터 전용, 빌드 제외) · 데이터: `Assets/04. Datas/ShotStudio/`

## 결정 사항
| 항목 | 결정 |
|---|---|
| 방식 | Unity 에디터 창 하나(A안). 캡처 → 로컬 WebUI → 결과 저장까지 |
| 그림체 | 필름 룩(ArtDirection §1). 배경은 그림마다 켜고 끈다 |
| 자세 | 포즈 라이브러리(폴더의 휴머노이드 클립 썸네일 격자) → 프레임 띠 → 스크러버 → 다듬기 슬라이더. 키 베기 고르기 없음 |
| 기본 | 열면 서 있기 자세 + 전신 카메라 |
| 토르소 바로 뽑기 | 클립 고르기 없이 버튼 하나 — 서 있기 자세 · 칼 숨김 · 토르소 카메라 · 측면으로 살짝(약 20°) 돌린 각도 |
| 표정 | 기본 16 × 시선 5 × 덧붙임 6 조합(ArtDirection §6). 인물 제한 없음. 여러 개 체크하면 한 번에 차분 생성 |
| 일관성 | 기준 그림 1장(무표정) → 표정마다 얼굴만 다시 그리기. 같은 체크포인트 · 시드 · 그림체 태그 · 카메라 프리셋 |
| 자동 세팅 | 생성 시 WebUI 확인 → 꺼져 있으면 API 모드로 실행 · 준비 대기 → ADetailer · ControlNet 모델 확인, 없으면 빠진 것을 알림 |
| 자세 북마크 | 클립 · 프레임 · 다듬기 · 카메라 · 칼 표시 · 배경을 이름 붙여 저장, 불러와 다시 뽑기 |
| 저장 위치 | 시도한 결과는 프로젝트 밖(`문서/KillerTuneShots/{캐릭터}/`), 쓸 그림만 [프로젝트로 가져오기]로 `Assets/06. Sprites/Portraits/{캐릭터}/`에 스프라이트로 복사 — 시도작이 저장소에 커밋되지 않게 |
| 다른 인물 | 캐릭터 칸은 아무 휴머노이드 프리팹이나 받는다. 인물별 설정(강조색 태그 등)은 모델이 생길 때 프로필에 추가 |
| Claude에게 맡기기 | 툴 안에서 API를 부르지 않는다(키 관리 · 새 외부 경로 없음). 결과 옆 메모 칸 + [Claude에게 맡기기](요청 문장 클립보드 복사) → Claude Code가 결과 PNG · `.json`을 보고 수정 값으로 CLI 재생성 진입점을 부른다. 좋은 값은 북마크 · 표정 프리셋에 저장 |
| 보류 | 플레이 중 스냅샷(나중에) · 팔/손 끌어 옮기기(안 함) |

## 데이터
- **`ShotStyleProfile`**(SO, 하나): 그림체 앞 태그 · 부정 태그 · 배경 태그 · 표정 프리셋(이름 · VRM 표정 가중치들 · 태그) · 시선 · 덧붙임 · 카메라 프리셋(대상 뼈 · 화면 높이 비율 · 기본 각도) · 생성 설정(체크포인트 · 크기 · 스텝 · CFG · ControlNet 가중치 · 얼굴 denoise). 값은 ArtDirection과 같게 채운다.
- **`PoseLibrary`**(SO, 하나): 라이브러리 폴더 목록 · 북마크 목록.
- **`PoseBookmark`**(직렬화 클래스): 이름 · 캐릭터 프리팹 · 클립 · 시각 · 다듬기(고개 좌우/상하 · 상체 비틀기) · 카메라 프리셋 · 각도 · 줌 · 칼 표시 · 배경 켜기 · 배경 프롬프트 · 기본 표정.

## 단계
- [x] Step 1: 문서 — `ArtDirection.md` 확정본 반영, `Guide_AIArtWorkflow.md` 첫머리에 "ArtDirection을 먼저 읽는다" 한 줄.
- [x] Step 2: 데이터 클래스 — `ShotStyleProfile` · `PoseLibrary` · `PoseBookmark` + 기본 에셋 생성(ArtDirection 값으로 채움, 라이브러리 폴더 기본값 = Dialogue_Anims · Idle · Samurai_Katana/Basic · Move).
- [x] Step 3: WebUI 연결(`ShotWebUiClient`) — 상태 확인(`/sdapi/v1/sd-models`) · 자동 실행(설치 경로 `EditorPrefs`, 처음 한 번 폴더 선택) · 준비 대기(최대 3분) · 준비 점검(`/sdapi/v1/scripts`의 adetailer, `/controlnet/model_list`의 canny · depth — 이름 앞부분으로) · txt2img/img2img 비동기 호출 · 취소. 에디터는 멈추지 않는다(진행 표시줄).
- [x] Step 4: 포즈 샘플링 · 다듬기 — 프리팹 사본에 클립 시각 샘플링(`ClipMarkPreview`와 같은 Animator + PlayableGraph 경로, 루트 모션 끔), 그 위에 `HumanPoseHandler`로 고개 · 상체 근육값 더하기, 칼 소켓 렌더러 끄기, VRM 표정 가중치 적용(에디터 사본에서 `Runtime`이 안 되면 블렌드셰이프 직접 쓰기 — Research §2).
- [x] Step 5: 캡처(`ShotCapture`) — 프리뷰 씬에서 카메라 프리셋대로 프레이밍(얼굴 · 상반신 · 토르소는 머리 뼈 기준, 전신은 렌더러 경계) → 생성 크기 렌더 → PNG 바이트. 열린 씬 무변경.
- [x] Step 6: 생성 파이프라인(`ShotGenerator`) — ① 기준 그림: 배경 끔 = img2img(렌더) + canny / 배경 켬 = txt2img + canny + depth ② 체크한 표정마다: 기준 그림을 img2img denoise 0 + ADetailer(표정 · 시선 · 덧붙임 태그)로 얼굴만 다시 그리기 ③ 결과 저장. 같은 시드.
- [x] Step 7: 저장 — `문서/KillerTuneShots/{캐릭터}/{북마크}_{표정}_{시각}.png` + 같은 이름 `.json`(프롬프트 · 부정 · 시드 · 북마크 값 · 표정 · 체크포인트 · ControlNet 설정 · 메모). 출력 폴더는 `EditorPrefs`로 바꿀 수 있다. [프로젝트로 가져오기] = `Assets/06. Sprites/Portraits/{캐릭터}/`에 복사 + 스프라이트 임포트(`.json`은 복사하지 않는다).
- [x] Step 7-1: Claude에게 맡기기 — 결과 칸마다 메모 한 줄(`.json`에 저장) + [Claude에게 맡기기] 버튼: "`{PNG 경로}`를 보고 메모대로 고쳐서 다시 뽑아줘. 설정은 같은 이름 `.json`" 문장을 클립보드에 복사. CLI 진입점 `ShotGenerator.RegenerateFromJson(jsonPath, overridesJson)`(정적, `unity command eval`로 호출) — 덮어쓸 값(추가 태그 · 부정 태그 · 가중치 · denoise · 시드)만 받아 같은 파이프라인으로 다시 생성하고 새 결과 경로를 돌려준다. [이 값을 북마크/표정 프리셋에 저장] 버튼.
- [x] Step 8: 창 UI — 왼쪽: 캐릭터 · 라이브러리(폴더 탭 · 검색 · 썸네일 격자, 썸네일은 처음 한 번 구워 캐시) · 북마크 목록. 가운데: 3D 프리뷰 · 프레임 띠(8칸) · 스크러버(±1프레임) · 다듬기 슬라이더 · 카메라(프리셋 · 각도 · 높이 · 줌) · 칼 표시. 오른쪽: 표정 체크 · 시선 · 덧붙임 · 배경 · 캡처 미리보기 · [생성] · 결과 격자(클릭 = 폴더에서 보기). 맨 위: WebUI 상태 · [토르소 바로 뽑기].
- [x] Step 9: 토르소 바로 뽑기 — 서 있기(StandIdle 0프레임) · 칼 숨김 · 토르소 프리셋 · 각도 20° · 체크된 표정으로 바로 생성.
- [x] Step 10: 가이드 `docs/!Guides/Guide_CharacterShotStudio.md` + 루트 `CLAUDE.md` 폴더 구조와 섹션 표에 한 줄씩.
- [x] Step 11: QA(`game-qa-tester`) — 캡처 일관성(같은 북마크 두 번 = 같은 렌더), WebUI 꺼진 상태에서 자동 실행, 표정 4종 차분, 토르소 버튼, 취소, 프로젝트로 가져오기(스프라이트 임포트), CLI 재생성 진입점이 덮어쓴 값으로 다시 뽑는지.

## 확인 완료
1. 저장 위치 — 추천안(프로젝트 밖 + 가져오기 버튼)으로 확정.
2. 다른 인물 — 추천안(아무 프리팹 + 인물 설정은 나중)으로 확정.
3. Claude에게 맡기기 — 메모 · 복사 버튼 · CLI 재생성 진입점으로 확정(Step 7-1).

## 구현 메모 (Plan과 달라진 점)
- Step 4: 자세 샘플링은 `SampleAnimation` — PlayableGraph 경로가 `Enemy_HannyaYakuza` 프리뷰 사본에서 뼈를 안 움직였다(T포즈). VRM 표정 슬롯이 빈 모델(키라)은 블렌드셰이프 이름(`EA_happy_eye` 등)으로 찾는다 — 키라는 눈 · 눈썹만 있고 입이 없다.
- Step 6: 표정이 하나면 기준 그림부터 그 표정(렌더도 그 VRM 표정), 여러 개면 무표정 기준 + 얼굴 다시 그리기. 기준 그림도 얼굴을 약하게(0.35) 한 번 다듬는다.
- 그림체 태그에서 `desaturated`를 뺐다 — 키라 진홍이 갈색으로 바랬다(ArtDirection §8에 기록).
- 인물 설정(키라 · 한냐 야쿠자)은 지금 모델 기준으로 프로필에 넣었다(한냐는 `hasFace` 꺼짐 — 가면).
- 배경: 인물은 언제나 단색 배경 img2img로 그리고, 배경을 켜면 그 그림의 배경 칸만 인페인트한다(QA BUG-2 · BUG-7). 같은 배경 칸 찾기(`ShotMask`)로 **배경 투명** 저장을 더했다(배경 넣기보다 우선, 북마크 `transparent`).
- 테스트 결과(2026-11-28): 키라 상반신 표정 6종 · 키라 토르소 · 한냐 야쿠자 토르소 — `문서/KillerTuneShots/`.
