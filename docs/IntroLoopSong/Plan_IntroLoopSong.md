# Plan — 도입부 + 반복부 곡 (IntroLoopSong)

근거: `docs/IntroLoopSong/Research_IntroLoopSong.md`

## 결정 요약

| # | 결정 | 근거 |
|---|---|---|
| D1 | `SongChart`에 `public AudioClip intro;`를 **추가**하고 `song`은 그대로 **반복부**를 뜻한다. `intro == null`이면 지금과 완전히 같다 | 직렬화 이름을 안 바꿔야 기존 채보 회귀 0. "곡 = 반복되는 것, 도입부 = 앞에 한 번"이 `StageMode.Loop`의 의미와도 맞다 |
| D2 | 이어 재생은 **`PlayScheduled` 두 개**(도입부 소스 · 반복부 소스), 시각은 **샘플 수로** 계산 | 틈 없는 이음의 유일한 정확한 방법(Research §2) |
| D3 | 도입부 소스는 **런타임에 같은 오브젝트에 생성**한다(`EnsureIntroSource`, 지연 생성 — CLAUDE.md §10 관용구). 기존 `audioSource`가 반복부다 | 씬 배선 0개. 기존 `SongSource` 소비자가 반복부를 그대로 본다 |
| D4 | 채보 시계: 반복부 시작 DSP 시각 전이면 `songTime = 도입부.timeSamples / 주파수`(도입부 길이로 상한), 이후는 `도입부 길이 + loops × 반복부 길이 + 반복부.time` — **되감김 감지는 반복부 소스에만** | Research §3-1·3-2. `ChartTime` 이후 로직(투입·잔여 삽입·격자 올림)은 한 줄도 안 바뀐다 |
| D5 | 일시정지는 `ChartPlayer.PauseSong()` / `ResumeSong()` 하나로 모은다. 도입부 중이면 반복부 예약을 취소했다가 재개 때 **남은 샘플로 둘 다 다시 예약**한다 | `timeScale = 0`이 DSP 시계를 안 멈춰서 예약된 반복부가 정지 중에 시작된다(Research §2) |
| D6 | 볼륨은 `MusicPlayerBase.ApplyMusicVolume`을 `virtual`로 열고 `ChartPlayer`가 도입부 소스에 같은 값을 복사한다 | 볼륨의 주인을 하나로 유지(페이드 포함) |
| D7 | 굽기 툴은 **Loop(격자) 모드만** 도입부를 지원한다. Linear 모드에서 도입부가 지정되면 경고만 띄우고 분석은 반복부만 한다 (**확정** — Linear는 범위 밖) | 이번 곡이 격자 저작이고, Linear 분석은 두 클립 샘플을 잇는 별도 작업(Research §3-8) |
| D10 | Loop 화면에 **`반복 바퀴 수`** 필드(기본 1)를 둔다. 캔버스 마디 수 = 도입부 마디 + 바퀴 수 × 반복부 마디로 다시 세운다(기존 `barCount`를 덮는다 — 마디 수 직접 수정은 그대로 가능) | 사용자 요구: 채보 길이는 반복부 1바퀴가 기본이고 바꿀 수 있어야 한다 |
| D8 | 도입부 ↔ 반복부 시각 계산(경계 목록 · 채보 시각 → 어느 클립의 몇 초)은 **순수 함수 하나**(`ChartGen/Core/IntroLoopTime`)에 둔다 — 툴 미리듣기·경계선이 쓰고 테스트 하나가 지킨다 | 툴과 런타임이 같은 식을 각자 적으면 어긋난다 |
| D9 | `FinaleSilhouetteDirector`의 피치 조절(`audioPitchScale`, 기본 1)은 **반복부 소스에만** 건다 — 손대지 않는다 | 마무리는 마지막 엔트리라 도입부(16초) 안에서 일어날 일이 사실상 없고, 기본값이 1이라 효과도 없다. `ponytail:` 주석으로 한계를 남긴다 |


## 단계

### Step 1 — 데이터 · 순수 계산
- [x] `SongChart.intro` 추가(툴팁: 비우면 예전 동작 · 마디 정수배 · PCM 권장).
- [x] `ChartGen/Core/IntroLoopTime.cs`(asmdef 안): `Locate(double chartTime, double introLength, double loopLength) → (bool inIntro, double clipTime)` (경계선은 `도입부 + k × 반복부` 한 줄이라 함수로 빼지 않았다). 도입부 길이 0이면 기존 `t mod loop`과 같다.
- [x] `ChartGen/Tests`에 테스트 하나 (MCP Test Runner가 시작 전에 멈춰 같은 네 단언을 에디터 eval로 직접 확인 — 전부 통과. Test Runner 창에서 한 번 더 돌릴 것): 도입부 안 · 경계 정확히 · 반복 2바퀴째 · 도입부 0.

### Step 2 — 런타임 재생 (`ChartPlayer`)
- [x] `EnsureIntroSource()` — 같은 오브젝트에 `AudioSource` 추가, 기존 소스의 출력 믹서 그룹·`spatialBlend`·`priority` 복사, `playOnAwake = false`, `loop = false`.
- [x] `PlayRoutine`: `intro != null`이면 `t0 = dspTime + 0.1`, 도입부 `PlayScheduled(t0)`, 반복부 `PlayScheduled(t0 + intro.samples / (double)intro.frequency)`, `bodyStartDsp` 기록. 반복부 `loop`는 지금처럼 `StageMode`가 정한다. `intro == null`이면 지금 코드 그대로.
- [x] `TickSongClock`: D4. `intro == null` 경로는 그대로.
- [x] `Stop` · `FinishRoutine`: 두 소스 모두 정지(예약 취소 포함).
- [x] `TickFinish`(Linear) — QA 확인: 예약된 반복부도 `isPlaying`이라 도입부 중 안 끝나고 반복부 끝 + `outroHold` 뒤 종료. 원문: 예약된 반복부도 `isPlaying == true`라 조건이 그대로 성립하는지 QA에서 확인. 아니면 `dspTime < bodyStartDsp`를 "아직 재생 중"으로 친다.
- [x] D6: `ApplyMusicVolume` virtual + override.

### Step 3 — 일시정지 (`ChartPlayer` · `PauseDirector`)
- [x] `PauseSong()` / `ResumeSong()` 추가(D5). 도입부 중 재개는 `introSource.timeSamples = 정지 위치` 후 둘 다 `PlayScheduled`로 다시 예약.
- [x] `PauseDirector`의 `SongSource?.Pause()` / `UnPause()` 두 줄을 이 메서드로 교체.

### Step 4 — 굽기 툴
- [x] 클립 필드 아래 `Intro Clip` 필드. 불러오기·저장에서 `intro` 읽고 쓰기.
- [x] Loop 모드: `반복 바퀴 수` 필드(기본 1, D10) — 바꾸면 마디 수를 `도입부 마디 + 바퀴 수 × 반복부 마디`로 다시 세운다.
- [x] Loop 모드: 마디 수 추정 · 요약 줄 · 경계선이 `도입부 + 반복부`를 쓴다. 경계선은 도입부 끝(다른 색) + 반복부 바퀴 끝마다.
- [x] `WarnLoopLength`: 도입부 · 반복부를 **각각** 검사.
- [x] 미리듣기: 시작 마디를 `IntroLoopTime.Locate`로 클립·위치로 바꿔 재생하고, 도입부 끝을 넘으면 `Update`에서 반복부 클립 0샘플로 갈아 끼운다(에디터라 미세한 틈 허용). 반복부 끝에서 정지(지금과 같음).
- [x] Linear 모드에서 `intro`가 있으면 HelpBox 경고(D7).

### Step 5 — 곡 에셋 반입
- [x] `BattleBGM_Rhythm_NoBreak_Intro.wav` · `_Loop.wav`를 `Assets/10. Sounds/Music/`로 복사.
- [x] 임포트 설정(`.meta`에 직접 기입 — 임포트 후 `samples` 705,600 / 5,292,000 · 44.1kHz · DecompressOnLoad **확인됨**): `Load Type = Decompress On Load`, `Compression Format = PCM`, `Preload Audio Data` 켬. 임포트 후 `samples`가 705,600 / 5,292,000인지 확인.

### Step 6 — 채보 저작
- [x] (에디터 무응답이라 스크립트로 YAML을 직접 생성 — 같은 저장 검사 ③④·마지막 엔트리 규칙을 스크립트가 검사) Pattern Studio › 6 채보 배치(Loop 모드)로 `SongChart` 에셋 생성(`Assets/04. Datas/Song/`), `bpm 120 · beatOffset 0 · beatsPerBar 4`.
- [x] 노트 배치 — ~~도입부 16초는 비운다~~ → **도입부도 같은 밀도로 채운다**(사용자 변경, 2026-11-13): 첫 온셋 1.0초(스폰 0.5초 ≥ 0) ~ 마지막 135.0초, 53엔트리 · 176온셋(연타 포함). 같은 밀도(≈1.31 NPS)를 맞추려고 일반 템플릿 6개를 3회째로 더 넣었다(나머지 2회 · 연타 1회). 길이는 반복부 1바퀴(D10 기본값, 확정).

- [x] **레벨 5**. 밀도 기준은 Linear 굽기와 같은 식(`ChartDensity.TargetNps(5, 0.8, 5.0)` ≈ 1.38 NPS) → 반복부 120초에 **약 165노트**를 목표로 한다(Loop 모드는 레벨을 표시용으로만 쓰므로 이 값은 배치 목표로만 쓴다).
- [x] **패턴 풀 = 현재 템플릿 중 `PatternChain*` 4개를 뺀 24개**(일반 13 · 콤보 8 · 방어 `PatternBlock` 2 · 연타 1) — `patternPool`에 저장한다.
- [x] **고르게 분포**: 템플릿마다 등장 횟수를 같게(연타는 20타라 1회, 나머지 각 2회 내외) 하고, 순서는 섞되 같은 템플릿이 연달아 나오지 않게 한다. 노드 간격 기본 1박, 엔트리 사이는 저장 검사(③ 간격 · ④ 노출)를 통과하도록 띄운다.
- [x] 저장 검사 조건: 마지막 엔트리는 **공격 + `killOnSuccess`**(방어·연타 아님). 사슬 없이 엔트리마다 `killOnSuccess` 켬(기본값) — `PatternChain`을 뺀 의도와 맞춘다.

### Step 7 — 문서
- [x] `CLAUDE.md` §5(`SongChart.intro`) · §16(시계 식) 갱신.
- [x] `docs/!Guides/Guide_PatternChartTool.md`에 도입부 클립 사용법 한 단락.

### Step 8 — QA
- [x] (`QA_IntroLoopSong.md` — BUG-1 도입부 중 재개 0.1초 어긋남 수정·재검증 완료. 미실행: 툴 경계선·미리듣기 화면 확인, 청감 클릭 확인) `game-qa-tester`로 검증 → `docs/IntroLoopSong/QA_IntroLoopSong.md`. 핵심 케이스: 경계에서 틈·클릭 없음 · 도입부/반복부 경계를 넘는 노트의 판정 시각 · 반복부 2바퀴째 시각 · 도입부 중 일시정지/재개 · 기존 채보(`intro` 없음) 회귀 · Linear 모드 종료.
