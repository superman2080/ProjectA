# Research — 도입부 + 반복부 곡 (IntroLoopSong)

## 0. 요구

- 곡을 **파일 두 개**로 든다: 도입부(한 번만 재생) + 반복부(끝없이 반복).
- 재생은 `도입부 → 반복부 → 반복부 → …`이고 **경계에 틈이 없어야 한다**(리듬게임이라 수 ms 틈도 들린다).
- 채보는 도입부 시작을 0초로 하는 **하나의 시계** 위에 그대로 배치된다 — 도입부 구간에도 노트를 놓을 수 있다.
- 첫 대상 곡: `BattleBGM_Rhythm_NoBreak` — 도입부 8마디(16초, 705,600샘플), 반복부 60마디(120초, 5,292,000샘플), 120BPM, 4/4, 44.1kHz 24bit WAV. 둘 다 정확한 마디 정수배이고 첫 박이 0초다(`beatOffset = 0`).

## 1. 현재 구조 — 곡은 클립 하나다

### 1-1. 데이터 (`SongChart.cs`)
- `public AudioClip song;`(:32) 하나뿐. 도입부 개념이 없다.
- `bpm` · `beatOffset` · `beatsPerBar`는 곡 전체에 하나씩. 도입부와 반복부가 같은 템포·박자라는 전제에서는 그대로 쓸 수 있다.
- 엔트리 시각(`onsetTimes` · `spawnTimes`)은 **곡 시작 기준 절대초**이고, 루프를 넘어서는 시각(곡 2바퀴째)도 그대로 적힌다 — 그것을 가능하게 하는 것이 아래의 단조 시계다.

### 1-2. 런타임 (`ChartPlayer.cs`)
| 위치 | 하는 일 | 도입부가 생기면 |
|---|---|---|
| :97-103 필드 | `loops` · `prevAudioTime` · `songTime` · `clipLength` | 길이가 둘(도입부 · 반복부)이 된다 |
| :231 | `audioSource.loop = activeMode == StageMode.Loop` | 도입부 소스는 루프하면 안 된다 |
| :241 | `clipLength = ActiveChart.song.length` | 반복부 길이 |
| :266-269 | `audioSource.clip = song; Play()` | 도입부 재생 + 반복부 **예약 재생** |
| :373-388 `TickSongClock` | `songTime = loops × clipLength + audioSource.time`, 되감김 = `time < prevAudioTime` | `도입부 길이 + loops × 반복부 길이 + 반복부.time` (도입부 중에는 `도입부.time`) |
| :660-668 `TickFinish` | Linear 종료 = `!audioSource.isPlaying` | 도입부가 끝났는데 반복부가 아직 시작 전인 **틈 프레임**에 둘 다 false일 수 있다 |
| :738-764 `FinishRoutine` | 페이드 후 `audioSource.Stop()` | 소스 둘 다 멈춰야 한다 |
| :189-205 `Stop` | `audioSource.Stop()` | 소스 둘 다 + **예약 취소** |

- `ChartTime = songTime − chartOffset`(:134)이 투입·잔여 삽입·격자 올림의 유일한 기준이다. **`songTime`만 올바르게 단조 증가하면 나머지(잔여 삽입 `InsertResidual`, `CeilToBeatGrid`, `CeilToGrid`)는 한 줄도 안 바뀐다** — 셋 다 `ChartTime`과 `bpm` · `beatOffset`만 본다.
- 폴백 `songTime += Time.deltaTime`(:387) — 오디오가 멈추면 이어 간다. 도입부→반복부 이음 프레임에서 이 폴백을 타면 `songTime`이 오디오와 어긋날 수 있다(아래 §3-3).

### 1-3. 오디오 소스를 직접 만지는 바깥 소비자
| 위치 | 하는 일 | 영향 |
|---|---|---|
| `MusicPlayerBase.ApplyMusicVolume`(:91-97) | `audioSource.volume`에 채널 볼륨 × `volumeScale` × `VolumeFactor` | 반복부 소스에도 같은 볼륨이 가야 한다(페이드 포함) |
| `MusicPlayerBase.SongSource`(:36) · `IsPlaying`(:39) | 소스 하나를 노출 | 소비자 둘이 이것으로 소스를 만진다 |
| `PauseDirector`(:96, :109) | `SongSource.Pause()` / `UnPause()` | **반복부 소스와 예약을 같이 멈춰야 한다** — 안 그러면 일시정지 중에 반복부가 시작된다 |
| `FinaleSilhouetteDirector`(:291-295, :327-329) | `SongSource.pitch`를 `audioPitchScale`배로 했다가 되돌림(기본 1) | 마무리 실루엣은 거의 언제나 반복부 재생 중에 일어난다 — 지금 울리는 소스에 걸려야 한다 |
| `RiftController` | `MusicPlayerBase.Bpm`만 읽는다 | 영향 없음 |
| `MusicPlayer`(배경음 파생) | 자기 소스로 루프 | 영향 없음(이번 범위 밖) |

### 1-4. 굽기 툴 (`PatternChartWindow` · `.Loop.cs`)
- 클립 필드 하나(`PatternChartWindow.cs:182`), 불러오기 `clip = existingChart.song`(:480), 저장 `target.song = clip`(:1610).
- **Linear 모드**: 클립 샘플을 `GetData`로 읽어 온셋 분석(:386-406), 타임라인 가로축 = `clip.length`(:604-663).
- **Loop 모드**(격자 저작):
  - `EstimateBarCount`(:124-130) — `(clip.length − beatOffset) / 마디 초`로 시작 마디 수.
  - `DrawLoopBoundary`(:296-307) — `clip.length`에 **곡 1바퀴 경계선 하나**를 긋는다. 도입부가 생기면 경계가 `도입부 끝`, `도입부 + 반복부 × k`로 여럿이 된다.
  - 요약 줄(:557) — `곡 N마디`, `꼬리` 계산이 `clip.length`.
  - `WarnLoopLength`(:819-839) — 곡 길이가 마디 정수배인지 경고. 도입부·반복부 **각각** 정수배여야 한다(도입부가 어긋나면 반복부 첫 박부터 전부 격자에서 밀린다).
  - 미리듣기(:862-925, :958) — `UnityEditor.AudioUtil.PlayPreviewClip`(리플렉션)로 **클립 하나**를 시작 샘플부터 재생하고, 커서는 `EditorApplication.timeSinceStartup`으로 계산. `PreviewTime > clip.length`면 정지. **에디터 미리듣기 채널이 하나뿐**이라(문서 §5) 두 클립을 동시에 걸 수 없다.

## 2. 틈 없는 이어 재생 — Unity 방법

- **`AudioSource.PlayScheduled(double dspTime)`**: 오디오 스레드의 DSP 시계(`AudioSettings.dspTime`)로 샘플 단위 정확 시작. 도입부를 `PlayScheduled(t0)`, 반복부(`loop = true`)를 `PlayScheduled(t0 + 도입부 샘플 수 / 주파수)`로 걸면 이음새에 틈이 없다. 리듬게임 인트로-루프의 표준 해법이다.
  - 시각은 **초가 아니라 샘플로** 계산해야 한다(`clip.samples / (double)clip.frequency`). `clip.length`는 float라 2분 곡에서 오차가 샘플 단위를 넘을 수 있다.
  - 예약 시점이 너무 가까우면(오디오 버퍼보다 짧으면) 늦게 시작한다 — 시작을 수십 ms 뒤로 잡는다.
- **`clip.length` 하나를 바꿔 끼우는 방식은 안 된다**: 도입부 끝에서 `clip`을 바꾸고 `Play()`하면 메인 스레드 프레임 경계라 수~수십 ms 틈이 난다.
- **클립을 하나로 이어 붙이는 방식**: Unity `AudioSource`는 클립 중간 구간만 루프하는 기능이 없다(`loop`는 클립 전체). 런타임에 `AudioClip.Create`로 합치는 것은 가능하지만 루프 구간 지정은 여전히 안 된다.
- **DSP 시계와 일시정지**: `Time.timeScale = 0`은 `AudioSettings.dspTime`을 멈추지 않는다. 예약만 걸린 반복부 소스는 일시정지 중에도 예약 시각이 오면 시작될 수 있다 — 일시정지 시 **예약을 취소(`Stop`)하고 재개 때 남은 도입부 시간으로 다시 예약**(`PlayScheduled` 재호출 또는 `SetScheduledStartTime`)해야 한다. 이미 반복부가 울리는 중이면 기존처럼 `Pause`/`UnPause`.
- **임포트 설정**: 정확한 샘플 수가 보존돼야 한다. Vorbis/MP3 압축은 앞뒤 패딩으로 길이가 달라질 수 있다(기존 `WarnLoopLength` 메시지가 이미 지적). PCM 또는 ADPCM, `Load Type = Decompress On Load`, `Preload Audio Data` 켬이 안전하다(예약 시점에 데이터가 메모리에 있어야 한다).

## 3. 제약과 위험

1. **채보 시계의 단조성** — 도입부 → 반복부 전환 프레임에서 `songTime`이 뒤로 가거나 튀면 그 프레임에 투입 판단이 어긋난다. 반복부 소스의 `time`은 시작 전 0이므로 "도입부 끝났고 반복부 아직 0"인 프레임을 `도입부 길이 + 0`으로 읽어야 한다.
2. **되감김 감지 규칙**(`t < prevAudioTime`)은 반복부 소스에만 적용해야 한다 — 도입부 → 반복부 전환에서 `time`이 16 → 0으로 떨어지는 것을 루프로 세면 한 바퀴(120초)가 더해진다.
3. **폴백 시계와의 이음** — 둘 다 `isPlaying == false`인 프레임(예약 직전 틈)에 `+= deltaTime` 폴백이 돌면 오디오와 미세하게 어긋난다. DSP 시계(`AudioSettings.dspTime − 시작 dsp`)로 `songTime`을 구하면 소스 상태와 무관하게 단조이고 정확하다 — 단 일시정지 동안 dsp가 흐르므로 정지 시간을 빼야 한다.
4. **기존 채보 회귀** — 도입부 필드가 비면 지금과 완전히 같아야 한다(기존 채보 17개 + `ComboShowcase_Dreamer`).
5. **Linear 모드** — 도입부 + 반복부 1회 재생 후 끝. `TickFinish`의 `!audioSource.isPlaying`을 "두 소스 모두 끝남"으로 바꿔야 하고, 예약 틈 프레임에 조기 종료되지 않아야 한다.
6. **씬 배선** — 반복부용 `AudioSource`가 하나 더 필요하다. 씬마다 배선을 늘리면 누락이 생긴다(`ChartPlayer`가 있는 씬: `BattleScene`, `KeySlashTest` 등). 런타임에 같은 오브젝트에 복제 생성하면 배선 0개.
7. **에디터 미리듣기 채널 하나** — 도입부 → 반복부 경계를 넘어 듣는 미리듣기는 경계에서 클립을 갈아 끼우는 수밖에 없다(에디터라 수 ms 틈은 허용). 시작 위치가 반복부 안이면 반복부 클립의 `(t − 도입부) mod 반복부` 샘플부터.
8. **Linear 굽기(온셋 분석)** — 도입부까지 분석하려면 두 클립의 샘플을 이어 붙여 분석해야 한다. 이번 대상 곡은 Loop(격자) 저작이므로 범위 결정이 필요하다.

## 4. 관련 문서
- `docs/StageClearCondition/` — `StageMode` · 단조 채보 시계 · 잔여 삽입의 배관.
- `docs/LoopChartTool/` — 격자 저작 화면 · 미리듣기 · 루프 규격 검사.
- `docs/MusicPlayback/` — `MusicPlayerBase` 분리.
