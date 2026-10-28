# QA_DuelStandoff

검증일: 2026-10-28 · 대상 Plan: `Plan_DuelStandoff.md`(Step 0·0-b) · `_1_BeatClip` · `_2_PlayerExchange` · `_3_EnemyExchange` · (Plan 4 EnemyHealth는 `docs/EnemyHealth/QA_EnemyHealth.md`)

## 실행 환경과 방법

- EditMode 테스트 전체: **265/265 통과**(BeatClip·MissPairPicker·ResidualSplit·ClipSequence 포함).
- 씬 `BattleScene`(perfect 0.05 / good 0.10). 채보 `Dreamer_Lv10`(150 BPM). 리컴파일 없음.
- 입력: 오토플레이 끄고, `EditorApplication.update`에 건 계측 드라이버가 각 노드의 `ExpectedTime`에 `PatternHandler.DebugForceInput`(기본 Perfect, 지정 노드 Miss / +0.08초 Good / 오답 인덱스 `AddPattern`)을 호출. 이벤트(`OnNodeJudged`·`OnExchangeCue`·`OnPatternComplete`·`OnHealthChanged`·`OnPlayerHit`)와 플레이어 Attack 레이어·현재 상대 Base 레이어의 클립 전환, `PatternEffectDirector` 활성 뷰 수를 `[QA]` 로그로 남김.
- **임시 테스트 데이터(플레이 모드 메모리에만 — 에셋 저장 없음)**: `SongChart`를 `Instantiate`한 `QA_Chart`를 `GameSession.SelectedChart`로, 각 템플릿 사본(`*_QA`)에 플레이어 합 `LightAttk1~4`(beats 1) · 적 합 `Block_GetHit_Left/Right, GetHit_Front1, GetHit_Left`(beats 1) · `NodeHit` 이펙트 큐(`Slash Fire VFX`, Always, Player 앵커), 공용 밀림 세트 `QA_MissSet` 3짝 `(Dodge_Back, Swipe_3To7) (Dodge_Left, Swipe_4To6) (Dodge_Right, Swipe_7To3)`을 `PatternHandler.defaultExchangeMissSet`에 반사로 주입. Run B는 `StageModeOverride = Linear`(삽입이 없어 판정 대상 순번이 엔트리 순번과 같게).
- `BattleSceneBootstrap`은 계측 설치를 위해 플레이 동안 꺼 두고 `ChartPlayer.Play()`를 직접 호출, 끝난 뒤 다시 켬. 씬 저장 안 함.
- 에디터 툴(Plan 1) 검사는 `Assets/QA_Tmp/`에 임시 라이브러리·패턴 사본을 만들어 `BeatClipSync`/`BeatClipAssign`을 직접 호출, 끝나고 폴더째 삭제(git status로 잔여 0 확인).
- ⚠ 실행 중 에디터가 포커스를 잃어 Run B의 Time.time 11.3~14.7초 구간이 거의 멈췄다(`Application.runInBackground = true`로 이후 해결). 그 구간의 판정 대상은 결과 해석에 쓰지 않았다.

## Plan 대조

| Plan · Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 상위 Step 0 `NodeJudgedInfo`·`OnNodeJudged` | 완료 | `Pattern/NodeJudgedInfo.cs`, `UI/PatternHandler.cs:852`(OnJudged 옆, Advance 전) |
| 상위 Step 0-b `ExchangeMissSet`·`ExchangeCueInfo`·`OnExchangeCue`·`MissPairPicker` | 완료 | `PatternHandler.cs:923-973`, `Pattern/Core/MissPairPicker.cs`, Update에서 `EmitFallbackCues`가 `ExpireOverduePatterns` 앞(`PatternHandler.cs:331-332`) |
| 상위 Step 0-b 공용 세트 **씬 배선** | **누락** | `BattleScene.unity:14900`, `Tutorial.unity:17467` 모두 `defaultExchangeMissSet: {fileID: 0}` — BUG-1 |
| Plan 1 Step 1 `BeatClip` + 테스트 | 완료 | `Pattern/Core/BeatClip.cs`, `Pattern/Tests/BeatClipTests.cs` |
| Plan 1 Step 2 `ClipAlignment.beats` + 정렬 슬롯 경고 | 완료 | `ClipAlignment.cs:53,62,214`, `Pattern.cs:559-576` |
| Plan 1 Step 3 라이브러리 에셋 | 완료 | `Pattern/BeatClipLibrary.cs`, `04. Datas/BeatClips/BeatClipLibrary.asset`(비어 있음) |
| Plan 1 Step 4 Beat Clip Tool | 완료(정적) | `Pattern/Editor/BeatClipToolWindow.cs` — 수집 멱등(`AddClips`가 클립으로 중복 제거), 박 입력을 `MaxBeats`로 클램프·0.25 내림(`:346-348`), 곡 검사(`:363-376`) |
| Plan 1 Step 4-b 배정 도우미 · 밀림 세트 인스펙터 | 완료 | `BeatClipAssign.cs`, `ExchangeMissSetEditor.cs` |
| Plan 1 Step 4-c 연결·동기화 | 완료 | `BeatClipSync.cs` |
| Plan 2 Step 1 `playerExchangeClips`(FormerlySerializedAs) · OnValidate | 완료 | `Pattern.cs:52-53, 588-626` |
| Plan 2 Step 2 예약형 리드인 제거 | 완료 | `inLeadIn`·`leadInQueue`·`AuthoredEndOffset` grep 0건. `ClipSequence.ResolveRatio`는 결정타가 아직 쓰므로 남음(Plan "더 쓰이지 않으면 삭제"와 부합) |
| Plan 2 Step 3 노드 반응 재생 | 완료 | `CharacterActionPlayer.cs:1239-1278, 518-526, 1055-1058` |
| Plan 2 Step 4 도착 마감 | 완료(정적) | `EnemyDirector.cs:1667-1668`(`IsMash || HasExchange`) |
| Plan 2 Step 5 액션 에디터 — 합 칸·빈 칸 채우기·미리보기 BPM·노드 간격 | 완료 | `PatternActionEditorWindow.cs:371, 470-510` |
| Plan 2 Step 5 액션 에디터 — **밀림 세트 칸 · `공용 세트 사용` · 타임라인 `놓치면: …` 줄** | **누락** | 창에 `exchangeMissSet`/`ExchangeMissSet` 참조 0건(grep). 필드는 Pattern 기본 인스펙터에서만 보임 — BUG-5 |
| Plan 2 Step 6 굽기 툴 `합 N` 배지 · FitsAt 경고 | 완료(정적) | `PatternChartWindow.cs:942-979, 1017` |
| Plan 3 Step 1 `enemyExchangeClips` | 완료 | `Pattern.cs:57, 209, 221` |
| Plan 3 Step 2 견제 앵커 = 첫 노드 | 완료(정적) | `EnemyDirector.cs:1864-1876`, `EnemyView.cs:835-861` |
| Plan 3 Step 3 `PlayExchange` + 구독 | 완료 | `EnemyView.cs:990-1003`, `EnemyDirector.cs:1996-2013` |
| Plan 3 Step 3-b 적 공격 패턴 규칙 · 와인드업 경고 | 완료 | `EnemyView.cs:993-995`, `PatternChartWindow.cs:979` |
| Plan 3 Step 4 `NodeHit` | 완료 | `PatternEffectCue.cs:66, 216`(enum 끝), `PatternEffectDirector.cs:323-338` |
| Plan 3 Step 5 액션 에디터 적 칸 | 불일치(경미) | 칸 이름이 Plan의 `막기 [노드 i]`가 아니라 `적 합 [노드 i]`(`PatternActionEditorWindow.cs:672`) — 방어 패턴에서는 '치기'라 오히려 맞는 이름이다(의견) |
| Plan 3 Step 6 문서 | 완료(정적) | CLAUDE.md 변경 있음 |

## 테스트 케이스

Run B 로그의 `Target#N`은 판정 대상 순번(= Linear에서 엔트리 순번).

| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| S0-01 | 정상 | 3노드 합 패턴 | 전부 Perfect(Target#7) | 노드 0·1마다 `Cue byInput=True` 1회, 마지막 노드에는 없음 | Pass |
| S0-02 | 정상 | 전 패턴 | Run B 33개 대상 | 노드당 정확히 1회, 총 n−1회 | Pass(중복 0, 누락 0 — 진행 중이던 마지막 1개 제외) |
| S0-03 | 실패 | Target#9 노드 1 Miss | 강제 Miss | 창 끝(예정 +0.1)에 `byInput=False`, 세트·짝 번호 실림 | Pass — `late=0.119`, `set=QA_MissSet pair=1` |
| S0-04 | 경계 | Target#12 노드 1 | +0.093초 Good | 그 순간 `byInput=True`, 창 끝 대체 재생 **없음** | Pass |
| S0-05 | 실패 | Target#13(5노드) 노드 0에 오답 인덱스, 이후 무입력 | — | 노드 0~3 대체 재생이 각 창 끝마다, 만료 전에 전부 | Pass — late 0.103~0.116, 마지막 Cue 25.537 < Complete 25.942 |
| S0-06 | 경계 | 노드 i를 일찍 Miss, 노드 i+1을 노드 i 창 끝 전에 Good | — | 노드 i의 합도 나옴 | 미실행(채보 간격 0.4초라 재현 불가) — 정적 분석상 Fail(BUG-4) |
| S0-07 | 정상 | 짝 3개 세트, 연속 놓침 | Run B 전체 | 한 바퀴 안 중복 없음, 바퀴 경계 연속 없음, 패턴이 달라도 기록 공유 | Pass — 순서 `1,0,2 | 0,1,2 | 0,2,1 | 0,2` |
| P1-01 | 정상 | 라이브러리 원소 트림 0.7→0.5, 연결 슬롯 박 1.5 | `BeatClipSync.SyncLibrary` | 연결 슬롯 트림 갱신, 박 1.5→1.0 클램프 + 경고 | Pass(`synced=1 dur=0.5 beats=1`) |
| P1-02 | 정상 | `연결 끊기`한 슬롯 | 위와 같은 변경 | 안 바뀜 | Pass(`dur=0.7 id=null`) |
| P1-03 | 실패 | 원소 삭제 | `FindDrift` | 값 유지, `Missing` 1 | Pass. 컴파일마다 경고 재출력은 미실행 |
| P1-04 | 정상 | 공격 3·수비 2 원소 | `Candidates(Attack)`·`FillEmpty` 30회 | 수비 안 나옴, 채워진 칸 안 덮음, 한 번 안 중복 없음 | Pass(30/30) — 후보 수 = 빈 칸 수라 분포 균등성은 의미 있게 측정 못 함 |
| P1-05 | 정상 | 수집 두 번 · Undo · 곡 검사 수동 대조 · 읽기 전용 패턴 배너 | — | Plan 1 Step 6 | 미실행(정적만: 수집은 클립 기준 중복 제거라 멱등). 읽기 전용 패턴은 **정적 분석상 배너가 안 뜬다** — BUG-6 |
| P2-01 | 정상 | Target#7 | 전부 Perfect | 노드 0·1에서 `LightAttk1/2` 처음부터, 결정타가 이어 받음 | Pass — `exchangeActive=True`, 결정타 `Swipe_2To8`은 노드 1 합 0.046초 뒤 시작(`fin=True`) |
| P2-02 | 실패 | Target#9 노드 1 Miss | — | 원소 1이 아니라 **밀림 짝의 플레이어 클립** | Pass — `Dodge_Left`(짝 1), 결정타 나감 |
| P2-03 | 실패 | 세트 없음(공용 세트 미배선 실제 씬) | 정적 | 원소 i 폴백 | 정적 Pass — 단 실제 씬이 언제나 이 경로(BUG-1) |
| P2-04 | 경계 | 결정타가 이미 시작한 뒤 신호 | Target#12 노드 2, Target#13 노드 3, Target#17 노드 1 | 플레이어는 버림 | Pass(클립 전환 없음) |
| P2-05 | 회귀 | §6-1 여섯 항목 — Release 누출 | Target#11(상호 공격) 노드 1 Miss | 합 사이에 Release 안 나옴 | **Fail** — BUG-2 |
| P2-06 | 회귀 | 첫 노드에 서 있는가(D-4) | — | — | 미실행(위치 계측 안 함) |
| P2-07 | 회귀 | 합이 없는 기존 템플릿 | — | 예전과 같음 | Pass(Run A·초기 오토 구간 — 합 신호는 나가지만 클립이 없어 재생 없음, 경고·에러 없음) |
| P3-01 | 정상 | Target#7 | 전부 Perfect | 적이 노드마다 원소 재생 + 이펙트 | Pass — `Block_GetHit_Left/Right`, `FX active` 증가 |
| P3-02 | 실패 | Target#9 노드 1 / Target#29 노드 0 | Miss | 같은 짝의 적 클립이 **같은 프레임**에 | Pass — `Swipe_4To6`(짝 1), `Swipe_7To3`(짝 2) 플레이어와 같은 t |
| P3-03 | 실패 | 대체 재생에서도 이펙트 | — | 이펙트 발사 | Pass(`FX active 2` at fallback) |
| P3-04 | 정상 | 방어 패턴 Target#25 | 전부 Perfect | 노드 0·1 적 합, 마지막 뒤 `EnemyAttack` | Pass — 합 2개 뒤 `Swipe_3To7`(적 결정타), 플레이어 `BlockIdle`(패링) |
| P3-05 | 실패 | 방어 패턴 Target#29 노드 0 Miss | — | 피격 | Pass(`PlayerHit` t=45.152) |
| P3-06 | 회귀 | 상호 공격 Target#11 노드 1 Miss | — | 합 뒤에도 피격(§11-10) | **Fail** — BUG-3(기존 코드 원인) |
| P3-07 | 경계 | 견제가 첫 노드에서 끝남 · 짧은 창 · 다수 교전 · 연타 OnValidate 에러 · 와인드업 긴 방어 패턴 | — | — | 미실행(견제는 Target#7에서 첫 노드 0.26초 전 시작한 것만 관찰). 연타 에러는 코드로만 확인(`Pattern.cs:595-601`) |
| P3-08 | 관찰 | 플레이어만 결정타로 신호를 버린 노드 | Target#17 노드 1 대체 재생 | — | 적은 밀림 짝 `Swipe_7To3`을 재생, 플레이어는 결정타 — 짝의 한쪽만 나온다. Plan의 "배우마다 결정타가 이긴다" 규칙대로라 버그 아님(의견) |

## 버그

### BUG-1: 공용 밀림 세트가 두 씬 어디에도 배선되지 않았다 — **수정 확인**
- 심각도: Major(Plan 규칙 미반영 — 대체 재생이 언제나 합 원소 폴백으로 떨어진다)
- 재현율: 정적 2/2(두 씬 파일), 런타임 1/1(`defaultExchangeMissSet` 읽기 = null)
- 환경: `BattleScene.unity`, `Tutorial.unity`(디스크 · 열린 씬 모두)
- 재현 스텝: 1. `BattleScene` 열기 2. `PatternHandler` 인스펙터의 `Default Exchange Miss Set` 확인
- 기대 결과: `DefaultExchangeMissSet.asset` 배선(상위 Plan Step 0-b `[x]` 항목 "공용 세트 에셋 1개를 `BattleScene`·`Tutorial`에 배선").
- 실제 결과: `defaultExchangeMissSet: {fileID: 0}` (`BattleScene.unity:14900`, `Tutorial.unity:17467`). 에셋 GUID `7683049e1c1c3024da5c882707fd1456`가 두 씬에 0회 등장.
- 증거: 위 줄, 플레이 중 `SerializedObject` 조회 결과 빈 값.
- 참고: 에셋 자체도 짝이 0개라 배선해도 지금은 폴백과 결과가 같다 — 배선 누락은 데이터를 채우는 순간 드러난다.

### BUG-2: 결정타가 취소된 패턴(상호 공격·방어 실패)에서 합과 합 사이에 Release가 샌다 — **수정 확인**
- 심각도: Minor(연출 — §6-1 "Release 누출" 항목)
- 재현율: 1/1(Target#11)
- 환경: `BattleScene`, QA_Chart(Linear), 상호 공격 템플릿 `Pattern(3, 4, 5)` 사본 + 합 원소, 공용 세트 주입
- 재현 스텝: 1. 상호 공격 3노드 패턴의 노드 0 Perfect 2. 노드 1 Miss(F3) 3. 노드 2 Perfect
- 기대 결과: 노드 0 합 → (창 끝) 노드 1 밀림 짝 사이에 Release가 끼지 않는다(Plan 2 QA "Release 누출이 없는가").
- 실제 결과:
  ```
  t=21.449 PClip →LightAttk1 ex=True      (합 0)
  t=21.827 Judged pos=1 Miss              → 첫 미스로 hasPending=false
  t=21.849 PClip LightAttk1->Release ex=False   ← 합 0의 박(0.4초) 끝에서 복귀 경로 진입
  t=21.925 Cue pos=1 byInput=False pair=0 → PClip →Dodge_Back ex=True (새 액션으로 블렌드 인 다시)
  t=22.237 PClip Dodge_Back->Release
  ```
- 추정 원인(코드 확인): 게이트 `if (exchangeActive && hasPending)`(`CharacterActionPlayer.cs:518`)가 첫 미스에서 `hasPending=false`가 되면 열리고, 바로 아래 `exchangeActive && Time.time >= actionEndTime`(`:526`)가 합 모드를 내려 복귀 3경로(Release 포함)로 들어간다. 남은 노드의 합이 아직 남아 있다는 것을 보지 않는다.

### BUG-3(Plan 범위 밖 · 기존 코드): 다음 패턴이 임팩트 전에 판정 대상이 되면 예약된 피격이 사라진다 — **수정 확인**
- 심각도: Major(규칙 위반 — §11-10 상호 공격 실패 · §7-6 방어 실패의 피격·체력 감소가 안 난다)
- 재현율: 1/1(Target#11, 다음 패턴이 큐에 있음). 다음 패턴이 임팩트 뒤에 승계된 Target#29는 정상 피격 — 조건부 결정적
- 환경: 위와 같음
- 재현 스텝: 1. 다음 엔트리가 이미 큐에 오른 상호 공격(또는 방어) 패턴에서 1. 중간 노드 Miss 2. 마지막 노드 입력
- 기대 결과: 임팩트(`Deadline + ImpactOffset`)에 `OnPlayerHit`(§11-10, Plan 3 QA "상호 공격 패턴: 합 뒤에도 실패 시 플레이어가 맞는가").
- 실제 결과: Target#11 완료 t=22.237, 다음 판정 대상 시작 t=22.272, 임팩트 ≈ 22.32 이후 — `PlayerHit` 없음.
- 추정 원인(코드 확인): `SchedulePendingSuccess`가 `hasPendingHit = false`로 시작한다(`CharacterActionPlayer.cs:969`). 마지막 노드 입력 = 완료 = 다음 패턴 승계가 같은 프레임이고 임팩트는 `goodWindow`+보정 뒤라, 큐에 다음 패턴이 있으면 예약된 피격을 늘 지운다. **HEAD에도 같은 줄이 있다**(이번 작업이 만든 것은 아님) — 합과 무관하게 재현될 것으로 추정(미확인).

### BUG-4(정적 분석): 일찍 Miss한 노드의 합이, 다음 노드를 그 창 끝 전에 맞히면 통째로 건너뛰어진다 — **수정 확인(실플레이 재현 후 Pass)**
- 심각도: Minor(규칙 위반 — "노드 0 … n−2마다 정확히 한 번")
- 재현율: 0/0(미재현 — 현재 채보 간격 0.4초로는 조건 불성립)
- 조건: 노드 i를 `goodWindow`보다 일찍 쳐서 Miss(진행됨) → 노드 i+1을 노드 i의 창 끝(`t_i + goodWindow`) 전에 Good/Perfect. 노드 간격 < 2×`goodWindow`(0.2초, 튜토리얼 0.5초)일 때 가능 — Lv21+ 16분 격자(150 BPM에서 0.1초)·튜토리얼 넓은 창에서 성립.
- 기대 결과: 노드 i의 대체 재생 → 노드 i+1의 합(상위 Plan).
- 실제(코드): `EmitInputCue`가 `position(i+1) ≥ NextCueNode(i)`이면 `NextCueNode = i+2`로 뛰어(`PatternHandler.cs:927-929`) 노드 i의 신호가 영영 안 나간다. 주석 "그보다 앞 노드는 이미 냈다"가 이 경우 거짓. 같은 이유로 노드 i의 `NodeHit` 이펙트도 안 난다.

### BUG-5: Pattern Action Editor에 밀림 세트 칸·`놓치면:` 줄이 없다 — **수정 확인(정적)**
- 심각도: Minor(저작 UI 누락)
- 근거: Plan 2 Step 5 "**밀림 세트** 칸(`Pattern.exchangeMissSet` 오브젝트 필드) … 비우면 `공용 세트 사용` … 타임라인에 `놓치면: 세트 이름 · 짝 N개`". `PatternActionEditorWindow.cs`에 `exchangeMissSet`/`ExchangeMissSet` 0건. 필드는 Pattern 기본 인스펙터(툴팁 포함)에서만 편집된다.

### BUG-6(정적 분석): 저장에 실패한 패턴의 어긋남을 영구 알림이 못 잡는다 — **수정 반영(정적 확인 · 실제 저장 실패 경로는 재현 못 함)**
- 심각도: Minor(Plan 1 D-7 영구 알림 경로 하나가 성립하지 않음)
- 근거: `BeatClipSync.SyncLibrary`는 메모리의 슬롯 값을 먼저 덮고(`EditorCopyLibraryOwned`) 그다음 `SaveAssetIfDirty`를 부른다. 저장이 실패해도(읽기 전용·VCS 잠금) 메모리 값은 이미 라이브러리와 같아 `FindDrift`가 0을 돌려준다 — 배너·컴파일 경고가 에디터 재시작 전까지 안 뜬다. Plan 1 QA "패턴 에셋을 읽기 전용으로 두고 수정 → 배너에 어긋남 표시"는 Fail 예상(미실행).

## 확인하지 못한 것

견제가 정확히 첫 노드에서 끝나는지(시각 계측 없음) · 대체 재생 클립의 시작 위치(감은 양)가 실제 `normalizedTime`에 반영됐는지(코드상 `skip × speed`를 시작 오프셋에 더함 — 식은 맞다) · 첫 노드 도착(D-4) · 다수 교전 · 연타 `OnValidate` 에러 실행 · Beat Clip Tool 창 UI 조작(수집 두 번·Undo·곡 검사 수치 대조) · 튜토리얼 씬 · 곡 끝까지(실루엣·`DissolveAll`).

## 재검증 (2026-10-28, 수정 반영 후)

같은 하네스. Run C = Loop·원본 채보(EnemyHealth 쪽), Run D = Linear·`QA_Chart`(합·짝 주입 동일, 엔트리 7의 노드 1 온셋만 노드 0 + 0.15초로 당긴 사본). 둘 다 `BattleScene`(0.05/0.10), 리컴파일 없음. 임시 데이터는 플레이 모드 메모리에만 두었고, Plan 1 검사용 `Assets/QA_Tmp/`는 지웠다(git status 잔여 0). `BattleSceneBootstrap`은 다시 켰고 씬은 저장하지 않았다.

| 버그 | 재검증 | 결과 · 근거 |
|---|---|---|
| BUG-1 공용 세트 배선 | 씬 파일 + 런타임 | **Pass** — `BattleScene.unity:14900`·`Tutorial.unity:17467` 모두 `guid: 7683049e1c1c3024da5c882707fd1456`. 플레이 중 `defaultExchangeMissSet` = `DefaultExchangeMissSet`. (에셋의 짝은 여전히 0개라, 데이터를 채우기 전에는 대체 재생이 합 원소 폴백이다 — 버그 아님) |
| BUG-3 상호 공격 피격 소실 | Run D Target#11 `Pattern(3, 4, 5)` 노드 1 Miss | **Pass** — 완료 t=47.196, 다음 판정 대상 시작 t=47.216 뒤에도 `pendHit=True` 유지, `PlayerHit` t=47.290(Deadline 47.282, `ImpactOffset` 0). 방어 패턴 Target#29 노드 0 Miss도 `PlayerHit` t=70.133(Deadline 70.099). |
| BUG-2 합 사이 Release | 같은 두 케이스 | **Pass** — Target#11: `LightAttk1 → Dodge_Right`(대체 재생)로 바로 이어지고 그 사이 Release 없음. Release는 마지막 합 노드가 끝난 완료 시점(t=47.196)에만 나오고, 곧이어 피격 클립. Target#29의 첫 `Release`(t=69.640)는 이 패턴의 합이 시작되기 전, 직전 패턴(`Swipe_1To9`) 복귀 경로의 것이다. |
| BUG-4 일찍 Miss 뒤 빠른 입력 | Run D Target#7: 노드 0을 예정 −0.12초에 Miss, 노드 1(노드 0 + 0.15초)을 예정 −0.09초에 Good | **Pass** — 같은 프레임(t=40.467)에 `Cue pos=0 byInput=False pair=0` → `Cue pos=1 byInput=True` 순서로 노드마다 정확히 한 번. 화면에는 노드 1의 합 `LightAttk2`가 남는다(노드 0 대체 재생은 같은 프레임에 끊김 — 의도). |
| BUG-5 액션 에디터 밀림 세트 칸 | 정적 | **Pass(정적)** — `PatternActionEditorWindow.cs:505, 523-547`: `밀림 세트` 오브젝트 필드, 비면 `공용 세트 사용`, `놓치면: {세트} · 짝 N개` / 씬 없으면 `공용(씬 없음)`. 창을 띄워 보지는 않았다. |
| BUG-6 저장 실패 드리프트 | 정적 + 시도 | **부분** — 코드: `BeatClipSync.cs:40-51`(`IsUnsaved` = 더티 + `IsOpenForEdit` 거짓 또는 파일 ReadOnly), 동기화 직후 경고(`:138`), `DriftOf`가 `Unsaved` 반환(`:180`), 툴 목록 `저장 안 됨(읽기 전용)`(`BeatClipToolWindow.cs:129`). 시도: 임시 패턴 파일에 Windows ReadOnly 속성을 걸고 동기화하면 **Unity가 속성을 해제하고 저장에 성공**해(`synced=1`, 저장 뒤 ReadOnly 꺼짐, drift 0) 저장 실패 상황이 만들어지지 않았다. VCS 잠금(`IsOpenForEdit` 거짓) 경로는 환경이 없어 미실행. |

### 새 관찰 (재검증 중, 미확정)

- **OBS-1(Minor 후보)**: 방어 패턴 `PatternBlock(1, 4)`(Target#29)에서 첫 합이 대체 재생(감아 시작)일 때, 합 재생 중(`exchangeActive=True`)인데 Attack 레이어가 **직전 패턴의 결정타 클립 `Swipe_1To9`로 전이**하는 프레임이 잡혔다(`PClip Dodge_Left->Swipe_1To9`, Run B t=44.914 · Run D t=69.863 — 2/2). 코드가 그 클립을 다시 재생한 기록은 없어서(`ex=True fin=False`), 애니메이터 전이(다른 슬롯 placeholder에 남은 이전 클립)로 보인다(추측). 0.14초 안에 `Release`로 넘어가 눈에 띄는지는 확인 못 했다. 원인 확인이 필요하다.
