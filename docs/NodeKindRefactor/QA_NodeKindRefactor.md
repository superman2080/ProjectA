[대외비] 외부 배포 금지

# QA_NodeKindRefactor

검증 범위: `Plan_NodeKindRefactor.md` Step 0~9 (동작 보존 리팩토링). 대상은 커밋 안 된 작업 트리 `git diff`(폰트 .asset · `EnemyView.cs` · `Enemy/CLAUDE.md` 제외).
환경: Unity 6000.3.11f1, 에디터 연결 확인(`unity status` ready). 판정 창은 `BattleScene` 직렬화 값(0.05/0.10) 그대로. 플레이 중 리컴파일 없음.

## 요약
- 버그 없음. 정적 대조 · EditMode 349/349 · 데이터 · 플레이 회귀(기준과 846줄 diff 0) 모두 통과.
- 사소한 관찰 2건(아래 "의견").

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 0 기록기 · 기준 기록 | 완료 | `UI/Debug/JudgeRegressionRecorder.cs`, `PatternHandler.cs` `debugAutoScript`/`ProcessDebugScript`(% 6 규칙, 창 닫힌 뒤 `HandleKey(0)` 헛손질), `Regression/_base1,_base2,_after` 존재 |
| 1 NodeJudge | 완료 | `Pattern/Core/NodeJudge.cs`(`Timing`·`InWindow`·`KeyMatches`), `PatternHandler.Judge`/`JudgeInput` 창 검사·`matched`가 호출. `JudgementResult.cs`는 Core로 이동(git R, .meta 유지). `Tests/NodeJudgeTests.cs` 존재 |
| 2 PatternKind | 완료 | `Pattern.cs` enum `Normal=0, Mash=1` + `kind` 필드. `isMash` 필드 코드에서 삭제(`.cs`에서 `isMash`·`"isMash"` 문자열 grep 0건). 이관 메뉴 삭제됨(1회성, Plan 의도). 툴팁 "연타 패턴인가" → kind 문구로 교체 |
| 3 NoteCount / ChartTimeCount | 완료 | `ChartPlayer.NotesOf`(방어 0 호출부 유지), `ScoreDirector` 167(`IsMash ? NoteCount : onsetTimes.Length` 유지)·364, `PatternChartWindow.ChainHealth`·`RequiredOnsets`, `PatternHandler.SetPattern` 개수. `PatternDrillStep` 363 `IsMash` 그대로 |
| 4 HasNodeReactions | 완료 | 7곳 전부 교체: `EnemyDirector.PlayKeyReaction`, `HitStopDirector`, `CharacterActionPlayer.HandleExchangeCue`, `EmitInputCue`/`EmitFallbackCues`/`EmitComboNodeCues`(`target.Template.HasNodeReactions`), `Pattern.HasExchange`. `info.Kind == KeySlashKind.Mash` 입력 종류 검사 유지 |
| 5 AlwaysReservesFinisher | 완료 | `CharacterActionPlayer` 1275, `PlayerCombatMover` 2곳, `EnemyDirector` 2024, `ChartPlayer` 427. `EnemyDirector` 2013 `IsMash \|\| HasExchange` 그대로 |
| 6 입력 분배 | 완료 | `HandleKey`가 `switch (target != null ? Template.Kind : Normal)`. 가드 2개(`IsWithinHandover`, 채터링 `!mash`)는 분배 앞에서 그대로. `Pattern.Kind` 게터 공개 |
| 7 레인 | 완료 | `LaneShow`·`LaneKeyAt`·`LaneDropOnExpire` 추가, `UpdateLane`/`NextLaneKey`/`ExpireOverduePatterns`가 사용. `KeyLaneView` 무변경 |
| 8 회귀 비교 | 완료 | 아래 TC-12·13 |
| 9 문서 | 완료(제한적 확인) | `CLAUDE.md`·`UI/CLAUDE.md`·`Guide_CoreArchitecture.md`가 수정 목록에 있음. 문구 내용은 미정독 |

남겨 두기로 한 곳 확인(전부 원본 그대로): `ChartPlayer` 592·684(잔여 후보 `IsMash`), `ExploreEnemyProfile` 76, `PatternDrillStep` 363, `ActivePattern` 53·58·118, `PatternHandler` 182·183·214·234(디버그), 666(가드용 `mash`).
범위 밖 변경: 없음(`Pattern.cs`의 `IsMash` 직접 참조 → `IsMash` 프로퍼티 치환은 Step 2 항목).

## 동치성 검토 (구식 → 신식)
- `ScoreDirector` 364: 구 `IsMash→MashTargetHits / AllData!=null→Count / else judgedInPattern` ↔ 신 `(IsMash || AllData != null) ? NoteCount : judgedInPattern`. `NoteCount`의 일반 값은 `patternDatas.Length`(= `AllData.Count`). null 처리 동일. 템플릿 null 분기 유지. 동치.
- `PatternChartWindow.RequiredOnsets`: 구 null→0, Mash→2, else Count ↔ `ChartTimeCount`(null→0, Mash→2). 동치. `ChainHealth`는 구식이 `AllData` null에서 NRE였으나 신식은 0 — 방어적 차이뿐.
- `NextLaneKey`: 일반 대상은 동일. 연타 대상은 구식이 첫 분기를 건너뛰고, 신식은 `cur+1 < NodeCount`(1칸이라 false)이거나 `LaneKeyAt==null`이라 다음 분기로 — 동일. 다음 패턴이 연타면 둘 다 null. 동치.
- `LaneDropOnExpire`: 일반은 `!IsComplete`일 때만 `Drop(KeyText)`(구식은 같은 `if` 블록 안), 연타는 `MashHits < target`일 때 `Drop(null)`. 동치. 순서만 `MarkIncorrect`/`OnJudgeTargetFirstMiss` 뒤로 이동(UI 호출뿐, 이벤트 순서 무영향).
- `HandleKey`: `mash` ↔ `Kind == Mash`, 판정 대상 null이면 `JudgeInput`(헛손질). 구식은 `return`, 신식은 `break` 후 끝 — 뒤따르는 코드 없음. 동치.
- `HasExchange`, 결정타 예약 5곳, 반응 7곳: 연타에서만 값이 다르고 일반은 구식 `!IsMash`와 같은 값.

## 테스트 케이스
| ID | 분류 | 전제 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 에디터 연결 | `unity command run_tests --mode editor` | 전부 통과(NodeJudgeTests 포함) | Pass (349/349) |
| TC-02 | 경계 | NodeJudge | 테스트 코드 확인(0, perfect, +ε, good, +ε, 음수, 키 일치/불일치) | 경계 포함 | Pass(TC-01 안, 13개) |
| TC-03 | 회귀 | 패턴 에셋 29개 | eval로 전 `Pattern` 순회: `kind` 속성 존재, `isMash` 속성 부재, 일반 패턴 `NoteCount==ChartTimeCount==AllData.Count`·`HasNodeReactions`·`!AlwaysReservesFinisher` | 이상 0 | Pass (patterns=29, bad=0) |
| TC-04 | 정상 | 연타 에셋 | `PatternMash(Stage1Enemy, 24Hit)` 값 | `kind: 1`, 노트 24, 시각 2, 반응 없음, 결정타 상시 | Pass (에셋 YAML `kind: 1`, 속성 값 일치) |
| TC-05 | 회귀 | 코드 전체 | `isMash`/`"isMash"` 문자열 grep (cs) | 참조 0 | Pass |
| TC-06 | 회귀 | 에셋 YAML | 다른 28개 에셋의 `isMash: 0` 잔존 | Unity가 무시 | Pass(에디터 로드·테스트 정상). 연타 에셋에도 `isMash: 0`이 남음 |
| TC-07 | 정상 | Pattern 인스펙터 | `PatternEditor` 제외 목록 확인 | `kind`는 제외 안 됨 → `DrawPropertiesExcluding`이 그림 | Pass(코드 확인; 화면 캡처는 안 함) |
| TC-08 | 정상 | 연타 구간 | 플레이 기록에서 연타 | `mash ... n/24` 순차, `slash Mash` | Pass (연타 줄 50개, 1/24부터) |
| TC-09 | 정상 | 연타 완주 | 기록 | 연타 패턴 `complete` 성공 | Pass(기준과 동일 줄) |
| TC-10 | 실패 | 스크립트 입력 5(놓침)·4(변칙타) | 기록의 `slash Whiff`, 변칙타 줄 | 기준과 동일 | Pass(diff 0) |
| TC-11 | 정상 | 레인 표시(연타 남은 타수) | 직접 관찰하지 않음 | 남은 타수 표시 | 미실행(화면 미확인. 정적으로 `LaneShow`→`SetMashCount` 확인) |
| TC-12 | 회귀 | `BattleScene`, `BattleBGM_Rhythm_NoBreak_Lv5`, `debugAutoScript`(기록기), 시드 12345 | SessionState `JudgeRegression.Label=qa` → `open_scene` → `editor_play` → 곡 끝 | `_qa.txt` 생성 | Pass |
| TC-13 | 회귀 | TC-12 산출 | `diff _base1 _qa` | 0줄 | Pass (846줄 동일, `end score=333306 maxCombo=27`) |
| TC-14 | 회귀 | 플레이 후 콘솔 | `console --level error` | 게임 코드 오류 없음 | Pass(남은 항목은 CLI 호출 오류뿐: 없는 명령 이름, eval 5초 타임아웃) |
| TC-15 | 정리 | 기록 후 | `_qa.txt` 삭제, SessionState 키 삭제, `editor_stop` | 원상복구 | Pass (키 값 `[]`, `Regression/`에 `_qa` 없음) |
| TC-16 | 회귀 | 사슬 체력 표시(`PatternChartWindow`) | 창에서 직접 확인 | 전과 동일 | 미실행(정적 동치만 확인) |

한계: 회귀 기록은 일반 · 연타 · 콤보 · 방어 · 다수 교전을 지나지만 `Time.time` 값과 밀림 짝 번호, 재시도 패턴 이름은 기록에서 가려져 있다(Plan §3). 오토 입력 기반이라 이 기록은 판정 분기·이벤트 순서의 동치를 보증하고 연출 시각까지는 보증하지 않는다. Tutorial 씬(0.10/0.25)은 플레이하지 않았다.

## 버그
없음.

## 의견 (버그 아님, 근거 약함)
1. `Pattern.cs` `IsMash` 앞에 `<summary>` 블록이 연달아 둘 있다(연타 설명 summary 뒤에 `Kind`용 summary가 이어짐). 연타 설명이 `Kind`에 붙은 것처럼 읽힌다. 문서 주석 정리 필요.
2. `Pattern.cs` 인스펙터에 `[Header("Mash (연타)")]` 바로 아래에 빈 줄만 있고 첫 필드(`mashTargetHits`)가 이어진다 — 표시는 문제 없음. 또 `PatternHandler`의 `IsMash` 잔존(496·516·821)은 Plan 목록에 없던 곳이라 원본 그대로 남아 있다. 새 종류를 더할 때 이 세 곳이 종류 분기에서 빠진다는 점은 다음 노드 작업 Plan에서 다룰 것.
