# Plan — 대사 창 개선 (DialogRestyle)

근거: `Research_DialogRestyle.md`. 확정: 디자인 **(가)**, 아래 개선 범위 전부 + 폰트 정리(Step 0, 사용자 추가 요청).

## 목표
1. 이름이 대사보다 먼저, 크게 읽힌다.
2. 화면의 다른 UI(먹 · 붓 · 네온)와 같은 결로 보인다.
3. 타자 · 넘기기가 일반적인 게임처럼 동작하고, 넘길 수 있을 때 표시가 뜬다.
4. 타자기 코드를 `CombatBarkView`와 같은 방식(`maxVisibleCharacters`)으로 정리한다.

## 디자인안 — **(가) 확정** 용과 같이식 이름표 + 먹 띠

```
                                                   (화면 아래쪽)
  ┌──────────┐
  │  오 노    │  ← 이름표: 띠 위로 튀어나온 먹빛 판, 이름 64 · 굵게 · 화자 색
 ━┷━━━━━━━━━━┷━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┓
   빌린 거라고, 이 새끼야! 연말에 다 채워 넣을 거였어!                                  ┃ ← 먹빛 띠(레인 PlateBand와 같은 질감), 대사 48
                                                                            ▼     ┃ ← 넘김 표시(타자 끝나면 위아래로 까딱)
 ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┛
```
- 띠: 화면 폭 거의 전부(3200 × 340), 아래 여백 80. 단색 사각형 → **레인 뒷판의 먹빛 띠 스프라이트**(알파 0.75)로 — 어두운 배경 위에서도 글자 뒤가 정리된다.
- 이름표: 띠 왼쪽 위로 반쯤 걸친 판(먹빛 원판 질감), **이름 TMP 64 · Bold**, 글자 사이 넓게. 이름표 왼쪽에 화자 색 세로 획 하나.
- 대사: TMP **48**(지금 36), 줄 간격 약간 넓게, 왼쪽 정렬.
- 화자 색 표(`DialogSpeakerStyle` — 아래 Step 2): 오노 = 붉은 네온(#FF3B5C 근처), 경호원 = 회색(#B8B8C0), 오가타 = 바랜 금색, 기본 = 흰색. 없으면 흰색.
- 넘김 표시: 띠 오른쪽 아래 작은 역삼각형(스프라이트 · 도형, 이모지 아님) — **타자가 끝났을 때만** 뜨고 위아래로 까딱인다.
- 강조 줄(`emphasis`): 효과음 · 쉐이크에 더해 **대사 글자가 한 번 펀치**(1.15배 → 1, 0.12초)와 화자 색으로 잠깐 물든다.
- 열고 닫기: 0.15초 아래에서 올라오며 페이드 인, 닫을 때 페이드 아웃.

다른 안:
- (나) 세키로식 자막 — 상자 없이 아래 가운데 글자 + 앞에 색 이름(「오노 ─ 빌린 거라고…」). 가장 덜 가리지만 밝은 배경에서 외곽선 · 그림자 의존.
- (다) 지금 사각형 유지, 크기 · 색만 — 이름 64 · 화자 색 · 대사 48 · 넘김 표시만 더한다. 가장 작은 변경.

## Steps

- [x] **Step 0 — 폰트 정리 파일** (사용자 요청: 폰트를 직접 박지 않고 한 곳에서 불러온다)
  - 지금 씬 · 프리팹의 TMP 텍스트 36개가 폰트를 **각자 직접 참조**한다 — `mplus-2c-bold SDF Dynamic` 18 · TMP 기본 `LiberationSans SDF` 13 · `NotoSansKR SDF` 5. 바꾸려면 하나씩 고쳐야 한다.
  - **`FontLibrary`**(SO, `UI/`) — 역할(`FontRole` enum, 서수 = 직렬화 키라 끝에 붙인다) → `TMP_FontAsset`. 역할: `Body`(한글 본문 — 대사 · 바크 · 안내, 지금 NotoSansKR) · `Display`(숫자 · 일본어 · HUD 강조, 지금 mplus-2c-bold) · `Basic`(라틴 기본, 지금 LiberationSans) · `DialogName`(대사 이름표 — 처음엔 Body와 같은 폰트, 따로 바꿀 수 있게). 에셋은 `04. Datas/Resources/FontLibrary.asset` 하나 — `Resources.Load`로 찾는다(씬마다 배선하지 않게).
  - **`FontRoleBinding`**(컴포넌트) — TMP 텍스트에 붙여 역할을 고른다. `Awake`에서 라이브러리 폰트를 넣는다(같은 폰트면 안 건드린다 — 머티리얼 프리셋 보존). 에디터에선 `OnValidate`로 바로 반영돼 보인다.
  - **에디터 툴** `Tools/Fonts/Bind All TMP Texts` — 열린 씬 · 프리팹의 TMP를 훑어 지금 폰트로 역할을 추정해 `FontRoleBinding`을 붙인다(NotoSansKR → Body, mplus → Display, Liberation → Basic). 멱등. 코드가 런타임에 만드는 TMP(복제)는 원본의 바인딩을 같이 복제한다.
  - ⚠ 라이브러리 폰트를 바꾸면 그 텍스트의 머티리얼이 새 폰트 기본 머티리얼로 바뀐다(외곽선 등 프리셋은 새 폰트용으로 다시 만들어야 한다) — 가이드에 적는다.
  - 가이드 `docs/!Guides/Guide_Fonts.md`(폰트 바꾸는 법 · 새 텍스트에 역할 붙이는 법).

- [x] **Step 1 — 타자기 정리** (`DialogUI.cs`)
  - 글자 붙이기 → `dialogScript.text = 전문` 한 번 + `maxVisibleCharacters`를 시간으로 늘린다(`CombatBarkView`와 같은 방식). 직접 파싱(`<...>`) · `CountVisibleChars` 삭제 — 글자 수는 `textInfo.characterCount`.
  - 대기: 코루틴 글자 간격 대기 → `unscaledDeltaTime` 누적(프레임보다 짧은 간격에서도 `printTime`을 지킨다). 시간이 멈춘 화면에서도 흐르는 것은 그대로.
  - 넘기기 규칙: 타자 중 입력 = **전문 채우기**, 다 찬 뒤 입력 = 다음 줄. `skipProgress`는 직렬화 호환으로 필드만 남기고 쓰지 않는다(`[HideInInspector]` + 주석). 연타로 한 번에 두 줄 넘어가지 않게 줄이 바뀐 직후 0.1초 입력을 버린다.
  - 대화음(`DialogVoice.OnCharacter`)은 새 글자가 보일 때마다 그대로 부른다.
  - 공개 API(`SetDialog` · `Advance` · `ShowPrompt` · `HidePrompt` · `onEmphasisLine`)와 `DialogData` 필드 이름은 바꾸지 않는다.

- [x] **Step 2 — 화자 스타일 표** `DialogSpeakerStyle`(SO, `UI/`)
  - 이름 → 이름 색(+ 나중에 초상 칸). `DialogVoiceTable`과 같은 "이름 문자열로 고른다" 관용구. `DialogUI`에 직렬화 필드 하나.
  - ponytail: 초상(일러스트)은 칸만 두지 않는다 — 그림이 생기면 그때 붙인다.

- [x] **Step 3 — 프리팹화 + 디자인 적용**
  - 지금 `Dialog`는 씬마다 따로 있다(Tutorial · Explore_Stage1 · Explore_GizmoTest). 디자인을 한 번 바꾸면 셋 다 바뀌게 **`03. Prefabs/UI/DialogBox.prefab`** 으로 묶고 세 씬을 그 인스턴스로 바꾼다(배선은 프리팹 안).
  - 위 디자인안대로 오브젝트 구성: `Band`(먹 띠) · `NamePlate`(판 + 색 획 + `Name`) · `Script` · `NextMark` · 전체 `Next` 버튼(기존 그대로).
  - 넘김 표시 · 열고 닫기 · 강조 펀치는 `DialogUI`가 직접 돌린다(`Update`, `unscaledDeltaTime`) — 애니메이터 안 씀.
  - 프롬프트(`ShowPrompt`)는 이름표를 숨긴 띠만.

- [x] **Step 4 — 문서**: `SequenceSystem/CLAUDE.md` §15 대사 창 줄 · `UI/CLAUDE.md`(폰트 규칙 — 새 TMP에는 `FontRoleBinding`) · 루트 `CLAUDE.md` 폴더 구조(`FontLibrary` · `FontRoleBinding` · `DialogSpeakerStyle` · 프리팹) · 가이드 `Guide_Fonts.md`.

- [x] **Step 5 — QA** (`game-qa-tester`, `QA_DialogRestyle.md`): 튜토리얼 오노 대화(강조 줄 포함) · 탐색 씬 대사와 재도전 프롬프트 · 리치 텍스트 줄 · 매우 긴 줄 줄바꿈 · 연타로 넘기기 · 튜토리얼 오토.

## 범위 밖
- 전투 대사 창(`CombatBarkView`) — 이번엔 안 바꾼다(원하면 같은 화자 색 표를 쓰게 할 수 있다).
- 선택지 · 로그(백로그) · 자동 넘김 설정.

---

## 구현 결과 (Plan과 달라진 점 · 실측)
- 이름 **84**(Plan 64 — 첫 캡처에서 작아 보여 키움), 이름표 640 × 140. 대사 48, 띠 3200 × 340(아래 80).
- `DialogUI`가 **Canvas 자체에 붙어 있었다** → 대사 창만 프리팹 `03. Prefabs/UI/DialogBox`(루트에 `DialogUI`)로 떼고, 세 씬(Tutorial · Explore_Stage1 · Explore_GizmoTest)의 Canvas에서 옛 `DialogUI`와 `Dialog`를 지우고 인스턴스로 바꿨다. 튜토리얼의 강조 효과 배선(`OnoShoutFx` 2개)과 목소리 표는 옮겼다.
- 폰트 바인딩: 프리팹 2개(`FocusRing` · `KeyLane`) + 씬 7개(Tutorial 23 · BattleScene 6 · CombatRig 3 · KeySlashTest 3 · Explore 2 · GizmoTest 2 · SongSelect 0 — 이 씬은 TMP가 없다)의 TMP 전부에 `FontRoleBinding`.
- 넘김 표시 스프라이트 `06. Sprites/Dialog/Dialog_NextMark.png`(역삼각형, 새로 그림).
- 실측(튜토리얼 오노 대화, 오토): 이름표 · 화자 색(오노 붉은색 · 경호원 회색) · 대사 · 넘김 표시가 뜬다. QA(GarageOnoTalk) 의견 BUG-01(타자 중 입력이 다음 줄로 건너뜀) · BUG-02(대사 창이 눈에 안 띔)를 이 작업이 고쳤다.

## QA 뒤 수정 (`QA_DialogRestyle.md`)
- BUG-01(Major) 탐색 두 씬에서 대사가 안 보임 — 대사 창의 부모 Canvas가 World Space였다(교체 전부터). `Explore_Stage1` · `Explore_GizmoTest`의 그 Canvas(대사 창 하나뿐)를 `DialogCanvas` · ScreenSpaceOverlay · 3840×2160(match 0.5) · 정렬 10으로 바꿨다.
- BUG-02 줄이 바뀐 첫 프레임에 넘김 표시가 남음 — `BeginLine`에서 바로 끈다.
- BUG-03 아주 긴 대사가 띠 밖으로 넘침 — 대사 TMP 자동 크기 48 → 34 + 넘치면 말줄임.
