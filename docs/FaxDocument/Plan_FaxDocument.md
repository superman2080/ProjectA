# Plan — 팩스 절연장(문서) · 외곽선 비침 · 다국어 · 사진

근거: `Research_FaxDocument.md`

## A. 외곽선 비침 고침
- 3D 종이 둘(`Office/FaxPaper` · `Garage/HandFax`)의 `Paper` 밑에 **깊이판** `DepthBacker`(Quad, 210×297, 로컬 z +0.5 = 0.5mm 뒤, 그림자 끔)을 둔다. 머티리얼 `07. Materials/FaxPaperBacker.mat` = URP/Unlit 불투명, 종이 색(0.93, 0.92, 0.88).
- 코드 없음.

## B. 문면 데이터 — `DocumentContent` (SO, `UI/`)
```
DocumentContent : ScriptableObject
  Sprite photo
  Page[] pages            // 언어마다 한 장
    SystemLanguage language
    string header, title, name, reason, place, footer
  Page Resolve(SystemLanguage)   // 그 언어 → 없으면 첫 장
```
- 언어 키는 Unity 내장 `SystemLanguage`(새 enum을 안 만든다).
- 첫 에셋 `04. Datas/Documents/Doc_Tutorial_Ono.asset`: 한국어 · 일본어(지금 문면) · 영어 세 장. 첫 장 = 한국어(없는 언어의 폴백).
  - 한국어 안: 「수신 11.12.27 23:41 P.01」 · 「절 연 장」 · 「오노」 · 「조직 돈 횡령」 · 「장소 …주차장」 · 「쿠로즈카파 본부」
  - 영어 안: 「RCVD 11.12.27 23:41 P.01」 · 「NOTICE OF EXPULSION」 · 「ONO」 · 「Embezzled clan funds」 · 「Location …Parking lot」 · 「Kurozuka-gumi HQ」
- 언어 추가 = 에셋에 장 하나 더하기. 코드 수정 없음.

## C. 현재 언어 — `GameProgress.Language`
- `SystemLanguage` 속성 하나(PlayerPrefs, **기본값 한국어**). 설정 화면은 아직 없다(만들 때 이걸 쓴다). 바뀌면 기존 `OnSettingsChanged`.
- 스팀 발매 때: 시작 시 스팀 언어(`SteamApps.GetCurrentGameLanguage()` 문자열 → `SystemLanguage`)로 이 값을 한 번 채우면 된다 — 이번 범위 밖.

## D. 문면 뷰 — `DocumentSheetView` (MonoBehaviour, `UI/`)
- 종이 `Paper`에 붙는다. 참조: TMP 6개 + 사진 `Image`. `[SerializeField] DocumentContent content`.
- `Apply(DocumentContent)` — 현재 언어 장의 글자와 사진을 채운다. `OnEnable`과 `OnSettingsChanged`에 다시 채운다.
- 3D 종이 둘에 붙이고 같은 에셋을 꽂는다 → **문면을 한 곳에서 고친다**(복제 문면 문제도 해결).
- 사진 자리: `PhotoHead` · `PhotoBody` 상자를 지우고 `Photo` Image에 스프라이트(배경 회색은 그대로 액자 역할 → 사진 Image는 그 안 자식, 여백 3).

## E. 문서 UI를 살아 있는 문면으로
- `DocumentView`: `Image imageLeft/Right` → `DocumentSheetView sheetLeft/Right`. `Show(DocumentContent)` = 두 반쪽에 `Apply`.
- 씬: 두 반쪽의 `Image`를 지우고 그 자리에 3D 종이 `Paper` 사본(문면 + `DocumentSheetView`, 깊이판 · `PaperAnchor` 제외)을 **배율 3**으로 넣는다(앵커 0.25 / 0.75 — 지금 Image와 같은 자리). TMP는 stencil Mask를 따른다.
- `DocumentStep`: `Sprite image` → `DocumentContent content`(필드 이름 바뀜 → 튜토리얼 시퀀스의 그 스텝에 에셋을 다시 꽂는다).
- `Doc_Tutorial_Ono.png` 삭제(구운 일본어 문면).

## F. 오노 사진
- `무표정` 초상에서 만든 **흑백 · 망점 · 대비 높인** 사진 PNG `06. Sprites/Document/Doc_Photo_Ono.png`(Python PIL, 로컬 처리) — 밝은 회색 배경에 합성, 머리~어깨로 0.84:1(사진 칸 비율) 자르기. 컬러 일러스트를 그대로 넣으면 팩스로 안 읽힌다.

## 구현 메모
- 한글이 Display 폰트 폴백으로 찍히면 속이 빈 글자가 된다 → 장마다 폰트 역할(`Page.font`)을 두고 문면 TMP의 `FontRoleBinding`을 뗐다.
- 깊이판은 마스크에 안 잘려 출력 시작 때 출력구 안쪽으로 삐져나온다 → `FaxPaperFeed.depthBacker`가 보이는 부분에 맞춰 줄인다.
- 확인: 문서 UI 한 · 일 · 영 캡처, 3D 종이 깊이판 끔/켬 비교(끄면 팩스 선이 종이를 관통, 켜면 깨끗).

## G. 문서
- `UI/CLAUDE.md`가 아니라 `SequenceSystem/CLAUDE.md`의 문서 줄을 갱신(이미지 한 장 → `DocumentContent` · 언어 · 깊이판).

## 단계
- [x] Step 1: 깊이판(A) — 두 종이 + 머티리얼, 게임 화면 캡처로 팩스 선이 사라졌는지 확인.
- [x] Step 2: `DocumentContent` · `GameProgress.Language` · `DocumentSheetView`(B · C · D) + 에셋 세 언어.
- [x] Step 3: 오노 사진 PNG(F) + 3D 종이 사진 칸 교체.
- [x] Step 4: `DocumentView` · `DocumentStep` 교체 + 씬 반쪽 재구성 + 시퀀스 스텝 재배선 + PNG 삭제(E).
- [x] Step 5: 문서 갱신(G) · 컴파일 · 언어 바꿔 3D 종이와 문서 UI 캡처(일 · 한 · 영).
- [ ] Step 6: QA(`game-qa-tester`).

결정(2026-12-03): 기본 언어 한국어(스팀 발매 때 언어 추가가 쉬운 구조가 목적) · 문구 그대로 · 씬 저장됨.

---

## H. 절연장 문면을 구체적으로 · 글자 크기 위계 (2026-12-04 피드백)

요청: 내용을 더 구체적으로, 핵심은 크게 · 세부는 작게, **왜 이 사람이 죽어야 하는지**를 자세히.

### H-1. 근거(새로 지은 설정 없음)
- 절연장 규칙(`Story_Revenge.md` §절연장): 이 종이가 돈 사람은 누구도 숨겨 주거나 써 주면 안 되고, **그 목을 가져오는 자는 회장에게 은혜를 입는다.** 돈은 걸지 않는다. 양식 = 이름 · 사진 · 사유 · 날짜 · 대문 도장.
- 오노(`Characters/Ono.md`): 조직 돈을 빼돌린 중간 브로커, 30년 조직 생활. 트렁크에 「삼천」, 「빌린 거다, 연말에 채워 넣을 거였다」(GarageOnoTalk 4), 「절연장 돌고 사흘」 → 절연장 날짜 = 팩스 수신(12/27) 사흘 전 **12/24**.
- 지은 것 둘(확인 바람): 직함 「자금 담당」(돈을 만지는 사람), 「거듭된 호출에도 응하지 않고 종적을 감췄다」(오늘 밤 도망치려 경호원을 샀다는 처지에서).

### H-2. 글자 위계 (종이 210×297, 숫자 = 글자 크기)
| 칸 | 크기 | 비고 |
|---|---|---|
| 머리글(수신) | 7 | 팩스 기계가 찍은 줄 |
| **제목** | 22 | |
| **이름** | 30 | 사진 오른쪽 |
| 직함 | 8 | 이름 아래 |
| **사유(한 줄)** | 13 | 사진 오른쪽, 굵게 |
| 사유 상세 | 7.5 | 사진 아래 문단 |
| 처분(왜 죽어야 하나) | 7.5 | 테두리 상자 안 문단 — 규칙의 무게 |
| 소재 | 9 | 오늘 밤 팩스가 덧붙인 줄 |
| 날짜 · 발신 | 7 · 9 | 오른쪽 아래 |

### H-3. 문안
| 칸 | 한국어(기본) | 일본어 | 영어 |
|---|---|---|---|
| 머리글 | 수신 11.12.27  23:41   P.01 | 受信 11.12.27  23:41   P.01 | RCVD 11.12.27  23:41   P.01 |
| 제목 | 절 연 장 | 絶 縁 状 | NOTICE OF EXPULSION |
| 이름 | 오노 | 大野 | ONO |
| 직함 | 전 쿠로즈카파 자금 담당 | 元 黒塚組 資金係 | Former treasurer, Kurozuka-gumi |
| 사유 | 조직 자금 3천만 엔 횡령 | 組の金 三千万円 横領 | Embezzled ¥30 million of clan funds |
| 사유 상세 | 위 사람은 조직의 자금을 맡은 몸으로서 3천만 엔을 사사로이 빼돌리고, 거듭된 호출에도 응하지 않은 채 종적을 감추었다. | 右の者 組の資金を預かる身でありながら 三千万円を私に流用し 再三の呼び出しにも応じず 行方を晦ました。 | Entrusted with the clan's funds, the above diverted ¥30 million for his own use, ignored repeated summons, and has disappeared. |
| 처분 | 오늘부로 본 조직과의 연을 일절 끊는다. 이 자를 숨기거나, 쓰거나, 거래하는 자는 본 조직의 적으로 본다. 이 자의 목을 가져오는 자는 회장께서 은혜로 갚는다. | 本日をもって 当組との縁を一切断つ。この者を匿い 使い 取引する者は 当組の敵とみなす。この者の首を取った者には 会長より恩義をもって報いる。 | As of this day, all ties with this clan are severed. Whoever shelters, employs, or deals with him is an enemy of the clan. Whoever brings his head will be repaid with the Chairman's gratitude. |
| 소재 | 소재　…주차장 (오늘 밤) | 所在　…駐車場（今夜） | Location　…Parking lot (tonight) |
| 날짜 | 평성 11년 12월 24일 | 平成十一年十二月二十四日 | December 24, 1999 |
| 발신 | 쿠로즈카파 본부 | 黒塚組 本部 | Kurozuka-gumi HQ |

- 대문 도장은 빼 둔다(문장 디자인이 없다 — 아트가 생기면 발신 옆에 이미지 한 칸).

### H-4. 구현
- 종이 넷(사무실 · 주차장 3D 종이, 문서 UI 두 반쪽)이 같은 문면을 **각자 손으로 배치**하고 있다 → 문면을 **프리팹 하나**(`03. Prefabs/UI/Doc_FaxSheet`, 글자 · 사진 · `DocumentSheetView`)로 묶고 넷 다 그 인스턴스로 바꾼다. 배치는 프리팹에서 한 번 고친다.
- `DocumentContent.Page`에 칸 넷 추가(`role` · `details` · `ruling` · `date`). 사유 상세 · 처분은 TMP 자동 크기(최소 5.5)로 언어마다 길이가 달라도 칸 안에 든다.

- [x] Step 7: `Page` 칸 추가 · `DocumentSheetView` 갱신.
- [x] Step 8: 프리팹 `Doc_FaxSheet`(H-2 배치) + 종이 넷 교체 · 배선.
- [x] Step 9: 에셋 문안(H-3) · 세 언어 캡처 확인 · 문서 갱신.

>>> 확인: 지은 두 가지(직함 「자금 담당」 · 「호출에 응하지 않고 종적을 감췄다」)와 문안을 고칠 곳이 있으면 적어 달라.

결정(2026-12-04): 문안 확정. 구현은 `docs/Localization/Plan_Localization.md` E절로 옮긴다(문면 데이터가 문자열 테이블로 바뀐다). Step 7~9는 그쪽 Step 5에서 같이 체크한다.
