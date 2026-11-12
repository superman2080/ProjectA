# QA_IntroLoopSong

- 대상 Plan: `docs/IntroLoopSong/Plan_IntroLoopSong.md`
- 일시: 2026-11-12 · Unity 6000.3.11f1 · 씬 `BattleScene`(판정 창 0.05 / 0.10) · 채보 `BattleBGM_Rhythm_NoBreak_Lv5`(도입부 16초 + 반복부 120초, BPM 120)
- 방법: 정적 분석 + 플레이 모드에서 `eval`로 `ChartPlayer` 내부 상태(`songTime`·`ChartTime`·`bodyStartDsp`·두 소스의 `timeSamples`)를 프레임마다 기록. 채보는 플레이 중 `GameSession.SelectedChart`를 바꾸고 `Stop()` → `Play()`로 다시 시작했다(씬 저장 없음).
- 리컴파일: 플레이 중 리컴파일 없음.
- `run_tests`는 호출하지 않았다(MCP에서 멈춤 — 지시). `IntroLoopTime` 네 단언·클립 샘플 수·채보 에셋 로드는 호출자가 이미 확인한 것으로 받았다.
- 씬 상태: 마지막 플레이 종료 뒤 `BattleScene`이 dirty로 표시돼(원인 미확인 — 시작 시점에는 clean) **저장하지 않고 다시 열어** 되돌렸다. 에셋·코드·씬은 수정하지 않았다.
- 오토플레이·디버그 강제 입력은 쓰지 않았다(이번 검증 대상은 시계·오디오라 판정 입력이 필요 없음). 무입력이라 Loop 모드에서 잔여 삽입이 일어나 `chartOffset`이 움직이는 구간이 있다 — 그 구간의 시계 비교는 `songTime`으로 했다.

## Plan 대조

| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 `SongChart.intro` | 완료 | `ChartGen/SongChart.cs:35-42` |
| 1 `IntroLoopTime.Locate` | 완료 | `ChartGen/Core/IntroLoopTime.cs` (테스트 단언은 호출자 확인) |
| 2 `EnsureIntroSource` | 완료 | `ChartPlayer.cs:220-231` — 믹서 그룹·spatialBlend·priority·pitch 복사, loop false |
| 2 `PlayRoutine` 예약 | 완료 | `ChartPlayer.cs:351-371` — `bodyStartDsp = start + samples/frequency`(double) |
| 2 `TickSongClock` | 완료 | `ChartPlayer.cs:482-495` |
| 2 `Stop`·`FinishRoutine` 두 소스 정지 | 완료 | `ChartPlayer.cs:206`, `:870`, `StopAudio` `:234-238` |
| 2 `TickFinish`(Linear) 확인 항목 `[ ]` | **확인됨 — 코드 변경 불필요** | 예약된 반복부의 `isPlaying`이 `true`(플레이 실측, TC-06). Plan의 체크박스를 `[x]`로 바꿀 수 있다 |
| 2 D6 `ApplyMusicVolume` virtual + override | 완료 | `MusicPlayerBase.cs:91`, `ChartPlayer.cs:241-245` (실측 두 소스 volume 0.1/0.1) |
| 3 `PauseSong`/`ResumeSong` | 완료(버그 1건, BUG-1) | `ChartPlayer.cs:251-282` |
| 3 `PauseDirector` 교체 | 완료 | `UI/PauseDirector.cs:96`, `:109` |
| 4 Intro Clip 필드·불러오기·저장 | 완료 | `PatternChartWindow.cs:185-189`, `:489`, `:1620` |
| 4 반복 바퀴 수 | 완료 | `PatternChartWindow.Loop.cs:43`, `:244-250` |
| 4 마디 수·요약·경계선 | 완료 | `.Loop.cs:133-139`, `:587`, `:320-338` |
| 4 `WarnLoopLength` 각각 검사 | 완료 | `.Loop.cs:856-882` |
| 4 미리듣기 경계 넘기 | 완료(정적만) | `.Loop.cs:950-990`, `:1032-1040` |
| 4 Linear 경고 | 완료 | `PatternChartWindow.cs:188-189` |
| 5 곡 반입 | 완료 | 호출자 확인 |
| 6 채보 | 완료 | 47엔트리, 첫 온셋 16.000 · 마지막 `Combo_Stab_5` 공격·killOnSuccess(실측) |
| 7 문서 | 완료 | CLAUDE.md §5·§16 문구 확인 |
| 범위 밖 변경 | 없음 | `FinaleSilhouetteDirector.cs`는 `ponytail:` 주석 2줄만(D9) |

## 테스트 케이스

| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | BattleScene, NoBreak 채보, Loop | 재생 시작 후 `bodyStartDsp − 도입부 시작 DSP`와 경계 프레임의 두 소스 `timeSamples`를 기록 | 반복부가 도입부 시작 + 705,600/44,100 = 16.000초에 정확히 시작, 틈 없음 | **Pass** |
| TC-02 | 정상 | 같음 | 15.6~16.6초 구간 매 프레임 `ChartTime` 기록 | 단조 증가, 경계에서 바퀴 수 추가 없음(136으로 안 튐) | **Pass** |
| TC-03 | 정상 | 같음 | `OnPatternQueued`마다 `ChartTime`과 `16 + (dspTime − bodyStartDsp)` 비교 | 일치(음악 위치 = 채보 시계) | **Pass** |
| TC-04 | 경계 | 같음 | 반복부를 118.5초로 점프, 120→0 되감김 구간 기록 | `loops`가 1 증가, `songTime = 16 + 120 + t` | **Pass** |
| TC-05 | 실패/경계 | 같음, 도입부 12.7초 | `timeScale = 0` + `PauseSong()`(PauseDirector와 동일 호출), 원래 반복부 시작 DSP를 지나도록 15초 대기 → `ResumeSong()` | 정지 중 반복부 미시작·시계 정지, 재개 후 남은 샘플로 재예약 | **Pass** |
| TC-05b | 회귀 | TC-05 직후 | 재개 전후 `Time.time − ChartTime` 비교 | 재개 전후 동일(기존 Pause/UnPause와 같은 동작) | 1차 **Fail** (BUG-1) → 수정 후 **Pass**(재검증 절) |
| TC-06 | 경계 | `StageModeOverride = Linear` | 도입부 중 `isPlaying`·`finishAt` 확인 → 반복부 117초로 점프 → `OnSongEnded` 시각 기록 | 도입부 중 종료 안 됨, 반복부 끝 + `outroHold` 뒤 종료 | **Pass** |
| TC-07 | 회귀 | debugChart `ComboShowcase_Dreamer`(intro 없음) | 재생, 끝 1초 전 점프, 일시정지/재개 | 도입부 소스 미생성, `songTime = loops × len + t`, Pause/UnPause 경로 | **Pass** |
| TC-08 | 정상 | 에디터(플레이 아님) | 패널 인스턴스로 NoBreak 채보 `LoadExisting` → `ValidateForSave` | Loop 모드, intro/반복부 로드, 마디 68, 검사 통과·경고 0 | **Pass** |
| TC-09 | 경계 | TC-08 | `loopLaps = 2`로 `EstimateBarCount` | (16 + 2×120)/2 = 128 | **Pass** |
| TC-10 | 정상 | Pattern Studio 창 | 캔버스 경계선(도입부 끝 하늘색 · 바퀴 끝 주황) 육안 확인 | 8마디 끝·68마디 끝에 선 | **미실행**(에디터 창 캡처 수단 없음 — 계산식만 정적 확인) |
| TC-11 | 정상 | Pattern Studio 창 | 미리듣기를 7마디에서 시작해 도입부→반복부 넘어가기 청취 | 반복부로 이어짐 | **미실행**(청취 불가 — 코드만 정적 확인) |
| TC-12 | 정상 | 반복부 중(intro 채보) | `PauseSong`/`ResumeSong` | `audioSource.Pause/UnPause` 경로 | **Pass**(재검증 RT-4d에서 수치 확인) |
| TC-13 | 경계 | PauseDirector UI | 씬의 PauseDirector로 실제 키 입력 | — | **미실행** — `BattleScene`에 `PauseDirector`가 없다(`FindObjectsOfTypeAll` 0개). 같은 두 호출을 eval로 대신했다 |

### 증거 요약

- TC-01/02 경계(재시작 2회차):
  ```
  frame dsp       bodyStart chart    intro.timeSamples/isPlaying  body.timeSamples
  2658  235.6693  235.6840  15.9640  704953/True                  0
  2659  235.6907  235.6840  15.9853  705600/False                 293   (= (235.6907-235.6840)*44100)
  2660  235.7120  235.6840  16.0066  0/False                      1234
  ```
  도입부가 정확히 705,600(끝)에서 멈추고 반복부가 `bodyStartDsp`에 샘플 단위로 시작. `ChartTime` 역행 0회.
- TC-03: `Pattern(0, 4, 8)` chart=61.0200 / musicByDsp=61.0200 / bodyT=45.0200 — 다섯 패턴 모두 소수 넷째 자리까지 일치.
- TC-04: `song=135.9933 loops=0 bodyT=0.0146` → `song=136.0146 loops=1 bodyT=0.0360`.
- TC-05: 정지 시 `pausedIntroSample=567596`, 두 소스 isPlaying false. 원래 bodyStart 338.83을 지난 dsp 351.30에서 `body=False/0`, chart 12.7427 고정. 재개 시 `bodyStartDsp = 351.296 + 0.1 + (705600 − 567596)/44100 = 354.5253`(실측 일치). 이후 dsp 358.528에서 body.timeSamples 176,517 = (358.528 − 354.5253) × 44100 → 재예약 시각에 정확히 시작.
- TC-06: Linear에서 도입부 10.7초 시점 `loop=False body.isPlaying=True finishAt=NaN`. 반복부를 dsp 419.563에 117초로 점프 → 끝 ≈422.56 → `OnSongEnded` dsp 424.128(+`outroHold` 1.5). 이후 `BattleSceneBootstrap`이 `SongSelectScene`으로 전환.
- TC-07: `hasIntro=False introSrc=null AudioSource 1개 introLen=0`, 랩 후 `song=131.61 = 124.81 + 6.80, loops=1`.
- TC-08: `mode=Loop intro=…_Intro clip=…_Loop barCount=68 introSec=16 songSec=136 drafts=47 validate=True`, 콘솔에 저장 검사 경고·에러 없음.

## 버그

### BUG-1: 도입부 중 일시정지 → 재개하면 음악이 게임 시계보다 0.1초 늦어져, 그때 이미 큐에 있던 패턴의 판정이 음악보다 0.1초 이르다
- 상태: **수정 확인(Closed)** — 아래 "재검증" 절. 수정: 도입부는 `Pause()`/`UnPause()`, 재개 때 반복부만 `dspTime + 남은 샘플`로 재예약(`ChartPlayer.cs` `PauseSong`/`ResumeSong`).
- 심각도: Major(판정 오류) — 단, 발생 조건이 좁다(아래)
- 재현율: 1/1회(정적 분석으로 원인 확정, 플레이 수치 1회 관측)
- 환경: BattleScene(0.05/0.10), `BattleBGM_Rhythm_NoBreak_Lv5`, Loop, 디버그 입력 끔
- 재현 스텝:
  1. BattleScene 플레이, `GameSession.SelectedChart`를 NoBreak 채보로 바꾸고 `ChartPlayer.Stop()` → `Play()`.
  2. 채보 시각 15.5~16.0초 사이(첫 엔트리 `Combo_Attack_Combo_02`가 스폰 15.5초에 큐에 오른 뒤, 반복부 시작 전)에 `Time.timeScale = 0; chartPlayer.PauseSong();`(= PauseDirector.Pause).
  3. 잠시 뒤 `Time.timeScale = 1; chartPlayer.ResumeSong();`(= PauseDirector.Resume).
  4. 첫 엔트리 첫 노드(16.000초, 반복부 첫 박)에 맞춰 키 입력.
- 기대 결과: 재개 전후로 음악 위치와 `Time.time`의 관계가 같아야 한다 — 기존 `Pause()/UnPause()` 경로가 그렇고(Plan D5는 "남은 샘플로 다시 예약"까지만 바꾼다), CLAUDE.md §16 "`Time.timeScale = 0`과 `audioSource.Pause()`를 같이 건다… 오디오도 같이 멈추면 그 차이가 생기지 않는다".
- 실제 결과: `ResumeSong`이 도입부를 `dspTime + IntroScheduleLead(0.1)`에 예약하는데 `timeScale`은 그 전에 1로 돌아와 `Time.time`은 즉시 흐른다. 관측: 재개 전 `Time.time − ChartTime` ≈ 3.520, 재개 직후 ≈ 3.62~3.63(+0.10). 큐에 이미 있던 패턴의 `ExpectedTime`(`Time.time` 기준)은 그대로라 음악보다 0.1초 이르게 판정된다 — Perfect 창(0.05)의 두 배라 음악에 정확히 맞춰 치면 Good/Miss가 난다. 재개 뒤 새로 투입되는 패턴은 `ChartTime`(오디오) 기준으로 투입되므로 맞는다(영향은 재개 시점에 이미 큐에 있던 패턴뿐). 정지할 때마다 누적된다.
- 증거: eval 프레임 기록(`timeScale,Time.time−ChartTime,ChartTime`) — `1,3.5204,8.007 / PAUSE / 0,3.5205,8.028 / RESUME / 1,3.6329,8.184 / 1,3.6291,8.205 …`. 코드: `ChartPlayer.cs:276-281`(`start = dspTime + IntroScheduleLead`), `PauseDirector.cs:108-109`(timeScale 복구가 `ResumeSong` 앞).
  - 주의: 이 측정 환경은 eval 실행 동안 프레임이 끊겨 `Time.time`이 오디오보다 뒤처지는 잡음이 있다(반복부 일시정지 측정은 그 잡음 때문에 판정 불가였다). 위 +0.10은 잡음 없는 연속 프레임에서 관측된 값이고 코드상 리드 상수와 일치한다.
- 추정 원인(코드로 확인): 도입부 재개를 `PlayScheduled`로 0.1초 뒤에 거는 동안 게임 시계는 멈추지 않는다. 현재 NoBreak 채보에서는 도입부에 노트가 없어 **스폰 15.5초~반복부 시작 16.0초 사이에 정지했을 때만** 증상이 난다(첫 엔트리 4노트). 도입부에 노트를 둔 채보가 생기면 범위가 넓어진다.

## 재검증 — BUG-1 수정 후 (케이스 4)

- 환경: BattleScene(0.05/0.10), NoBreak 채보, Loop, 리컴파일 후 새로 진입한 플레이(플레이 중 리컴파일 없음), 디버그 입력 끔.
- 방법: 1차와 같다(플레이 중 `SelectedChart` 교체 → `Stop()`/`Play()`, `Time.timeScale = 0` + `PauseSong()` / `Time.timeScale = 1` + `ResumeSong()` = PauseDirector와 같은 호출). 1차의 eval 지연 잡음을 없애려고 **정지·재개를 `EditorApplication.update` 콜백 안에서 프레임 번호로** 걸었다(eval 컴파일 대기가 끼지 않음). 오프셋은 정지 전 80프레임 / 재개 5프레임 뒤부터 80프레임의 `Time.time − ChartTime` 중앙값.
- 수정 코드 확인: `PauseSong`은 도입부 `Pause()` + 반복부 `Stop()`, `ResumeSong`은 `bodyStartDsp = dspTime + (705600 − 정지 샘플)/44100` → 도입부 `UnPause()` → 반복부 `PlayScheduled(bodyStartDsp)`. `TickSongClock`은 정지 중 `introSource.isPlaying == false`라 시계를 멈춘다.

| ID | 확인 내용 | 결과 | 측정값 |
|---|---|---|---|
| RT-4a | 재개 전후 `Time.time − ChartTime` 불변(+0.1초 없음) | **Pass** | 콜백으로 정지·재개: 전 104.6786 → 후 104.6644(**−0.014초**). eval로 정지·재개한 1회: 3.7087 → 3.7267(+0.018초). 두 값 모두 오디오 버퍼 한 칸(21.3ms) 양자화 범위 안이고 부호도 일정하지 않다. 수정 전은 +0.10초 |
| RT-4b | 정지 중 반복부 미시작 | **Pass** | 정지 샘플 444,351, 원래 반복부 시작 dsp 729.2733을 지난 dsp 739.1360에서 `body=False/0`, 도입부 `False/444351`(일시정지 위치 유지), chart 10.0547 고정 |
| RT-4c | 재예약 시각에 반복부 시작 · 이음 오차 | **Pass** | 재개 dsp 843.00800 → `newBs` 851.00136. 경계: 도입부 704,953 @ dsp 850.98667 → 705,600 도달 예상 dsp 851.00134(= `newBs` − **약 1샘플**). 반복부 293샘플 @ dsp 851.00800 → (851.00800 − 851.00136) × 44100 = 292.8 → 예약 시각에서 **1샘플 미만**. 1회차(eval 정지)도 같은 계산으로 0~2샘플. `ChartTime` 15.9853 → 16.0066 단조 증가 |
| RT-4d | 회귀: 반복부 중 정지·재개 | **Pass** | chart 71.5초에서 콜백 정지 → 반복부 `isPlaying=False`, `pausedInIntro` 안 섬 → 재개 후 정상 진행. 오프셋 3.7281 → 3.7315(+0.003초) |

- 한계: 이음 오차는 `AudioSource.timeSamples`와 `AudioSettings.dspTime`(믹서 시계)로 잰 값이다. `UnPause`의 실제 출력 지연(코드의 `ponytail:` 주석이 말하는 버퍼 한 칸)은 이 두 API로는 보이지 않으며 청감 확인은 하지 못했다. 측정 범위에서는 도입부 위치가 재개 직후부터 dsp와 같은 속도로 진행했고(941샘플/버퍼) 예약 시각과 어긋나지 않았다.

## 의견(근거 없는 기대 · 낮은 위험)

1. **Linear 모드로 저장해도 `intro`가 기록된다**(`PatternChartWindow.cs:1620`). D7대로 경고는 뜨지만, Linear 분석 온셋은 반복부 기준 시각이라 런타임에서 도입부 길이(16초)만큼 음악보다 이르게 된다. 저장 시 Linear + intro를 막거나 한 번 더 경고하는 편이 안전해 보인다.
2. **`loopLaps`는 채보를 불러올 때 복원되지 않는다**(저장 필드가 없음). 불러온 뒤 `barCount`는 엔트리가 덮는 범위로 잡혀(NoBreak 68마디) 실사용 문제는 없었다.
3. **Linear + 도입부 중 일시정지**: `PauseSong`이 반복부 예약을 `Stop()`하므로 정지 동안 `audioSource.isPlaying == false`다. `TickFinish`는 정지 중에도 돈다 — `pending`이 비어 있는 채보(모든 엔트리가 도입부 안에서 이미 투입된 채보)라면 정지 중 종료 조건이 성립한다. 지금 채보에서는 불가능(첫 온셋 16초)하고 정지 중 `Time.time`이 멈춰 `outroHold`도 안 지나므로 실제 종료로는 이어지지 않는다. 기록만 남긴다.
4. 도입부 소스는 `AddComponent`로 만든 컴포넌트를 비직렬화 private 필드로 든다. 플레이 중 리컴파일 시 이 참조가 살아남는지는 확인하지 못했다(미실행). 끊기면 도입부 구간 `TickSongClock`에서 NullReference가 날 수 있다.

## 확인하지 못한 것
- 경계의 청감상 클릭 유무(청취 불가). 샘플 위치상 틈은 0으로 확인했다.
- Pattern Studio 창의 경계선·미리듣기 화면/소리(TC-10·11).
- `PauseDirector` 실제 UI 경로(BattleScene에 없음, TC-13).
- 유닛테스트 러너 실행(지시로 생략).
