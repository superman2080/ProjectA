# Plan — EnemyHealth (적 체력 · 잔여 패턴 끼워 넣기 · 재시도 대체)

근거: `docs/EnemyHealth/Research_EnemyHealth.md` · 상위: `docs/DuelStandoff/Plan_DuelStandoff.md`(Step 0 `OnNodeJudged` 선행)

## 설계 결정

### D-1. 체력은 '갚아야 할 타수'로 쌓는다

```
교전 체력 owed (EnemyDirector, 교전 하나에 하나 — 상대 전원 공유)

사슬의 첫 엔트리가 판정 대상이 될 때(BindReservation, 이전 사슬이 끝난 뒤 첫 바인드):
    max = owed = 그 사슬의 체력     (ChartPlayer가 Play에서 엔트리마다 찍어 둔 EnemyCue.chainHealth)
사슬 체력 = 그 사슬 안 Attacker.Player 엔트리의 노트 수 합 (연타 = MashTargetHits, 그 외 = AllData.Count)
노드가 Good/Perfect일 때(OnNodeJudged / OnMashHit.Scored):
    Attacker.Player             →  owed = max(owed − 1, 0)
처치 엔트리(killOnSuccess)를 해결할 때:
    owed == 0                   →  처치
    owed > 0, 잔여 이월 켜짐     →  안 죽는다. owed 유지 → ChartPlayer가 잔여 패턴을 끼운다
    owed > 0, 잔여 이월 꺼짐     →  안 죽는다. owed = 0 (사슬 끝 — 예전 '카운터 접기'와 같은 자리)
```

- 처치 엔트리 시점의 `owed`는 정확히 **"처치 엔트리 노트 + 같은 사슬 앞선 비처치 공격 엔트리 노트 − 맞힌 수"**다(요구 그대로). 방어(`Attacker.Enemy`)는 더하지도 빼지도 않는다.
- **사슬 첫머리에 전체를 한 번에 잡는다**(엔트리마다 더하지 않는다) — 처치 시점의 값은 같고, 체력 바(D-4)가 **가득 찬 채로 시작해 줄어들기만** 한다. 엔트리마다 더하면 사슬 도중에 바가 다시 차오른다. 사슬 체력은 채보만으로 정해지므로 `ChartPlayer.Play`가 사슬을 한 번 훑어 `EnemyCue`의 `[NonSerialized] int chainHealth`에 찍는다(`CountKills`와 같은 자리).
- **삽입본은 체력을 새로 잡지 않는다**(사슬 첫머리가 아니다) — 잔여를 갚는 패턴이라 잡으면 이중으로 센다. `max`도 그대로라 바는 남은 칸에서 이어진다. 그래서 잔여 1을 2노드로 올리면 **1타만 맞혀도 0이 되어 처치**된다(초과 타격은 `max(·, 0)`이 버린다).
- **처치 판정은 `owed`만 본다 — `AllCorrect`를 안 본다.** 오답 인덱스를 스치면 `AllCorrect`가 거짓이 되지만 노트는 다 맞혔을 수 있다. `>>>` 그 경우 처치는 되지만 `AllCorrect`를 보는 연출(히트스톱·카메라 성공 큐·이펙트 `Success` 조건)은 실패 쪽으로 나온다 — 드물고, 맞추려면 `PatternHandler`의 오답 규칙을 건드려야 해서 범위 밖으로 둔다.
- 방어 엔트리가 처치 엔트리면: `owed == 0 && 성공`(예전 조건 유지).
- `chainKillRatio`·`chainHits`·`chainSuccesses`·`RequiredHits` 삭제.

### D-2. 재시도를 삭제하고 잔여 삽입으로 바꾼다 (Loop만)

`ChartPlayer.HandlePatternComplete`:
- 소비/재시도 분기 삭제 — **모든 엔트리는 한 번 나오면 소비된다.**
- 처치 엔트리(`killOnSuccess`)이고 `Attacker.Player`이며 `enemyDirector.OwedHits > 0`이면 → `InsertResidual(done, owed)`.
- Linear는 삽입하지 않는다(곡 길이로 끝나는 모드라 뒤로 밀 시간이 없다). Play 시 `enemyDirector.SetCarryResidual(activeMode == Loop)` — 이월 여부를 디렉터에 알려 D-1의 마지막 분기를 고른다. **튜토리얼 드릴은 `Play()`를 안 거쳐 기본값(꺼짐)** → 사슬 끝에서 리셋, 누적되지 않는다.

`InsertResidual` — **재시도 배관을 그대로 쓴다**:
1. **크기 나누기**: `ResidualSplit.Split(owed, 후보 노드 수 집합)` → 예) 1 → [2], 4 → [4], 7 → [4, 3](최대 5 기준 5+2도 가능 — 큰 것부터 채우되 마지막이 1이 되지 않게). 순수 함수, 테스트됨.
2. **템플릿 고르기**: 크기마다 후보(Research §6 조건)에서 `UnityEngine.Random`으로 하나. 후보가 없으면 경고 1회 후 그 크기를 건너뛴다 — 다음 처치 엔트리 해결 때 다시 남으므로 막히지 않는다(실무상 그 채보에 쓰인 크기만 나온다).
3. **엔트리 만들기**: 새 `SongChartEntry` — 노드 간격 `residualNodeGapBeats`(기본 1박) · 노출은 처치 엔트리의 `exposureDurations[0]` · `enemyCue = { killOnSuccess = 마지막 조각만 true }` + 런타임 표식 `isResidual`(`[NonSerialized]`). 조각이 여럿이면 그 묶음이 하나의 사슬이 된다.
4. **시계 밀기**: 묶음 길이 `L = 대기 + 노드 구간들 + 조각 간 간격`을 **박 격자로 올림**해 `chartOffset += L` — 뒤따르는 엔트리가 통째로 L만큼 밀리고 **간격·격자가 보존**된다(재시도와 같은 규칙). 대기는 기존 `retryGapBeats`를 그대로 쓴다(이름 변경 `>>>` — 적 반응 클립이 들어갈 창이라는 뜻은 같다).
   - ⚠ 첫 노드 스폰이 지금보다 이르면 안 된다 — 대기(4박 ≥ 1.33초 @180BPM) > 노출(0.5초)이라 성립한다. 검사로 막는다.
5. **큐 회수**: 이미 큐에 오른 다음 엔트리는 다음 `Update` 첫머리에서 `CancelQueuedPatterns()`(기존 경로 · 기존 이유).
6. **삽입**: `pending` 맨 앞. 정렬 키를 `index` → **(채보 스폰 시각, index)**로 바꾼다(삽입본에는 의미 있는 index가 없다).
7. **표식**: 삽입본은 `experienced = true`로 디스패치 → `IsRetry` → **채점·실루엣 카운트 제외**(재시도본과 같은 대우 — §12 "만회 수단이 아니다").

삭제: `RequestRetry`·`chainAttempts`·`OnPatternRetried`(구독자 0)·`EntryCursor.chainHead`·`BuildCursors`의 사슬 계산.

### D-3. 마무리 실루엣 게이트

`FinaleSilhouetteDirector` — `if (!info.AllCorrect) return;` → **`EnemyDirector`가 있으면 `OwedHits == 0`, 없으면 `AllCorrect`**.
- 앞선 미스로 체력이 남은 채 마지막 엔트리를 끝내면 **잔여가 뒤에 오므로 무장하지 않는다**(§14 "판정이 남아 있지 않다" 보존).
- 삽입본이 마지막 처치를 하면 무장한다 — 카운트는 이미 총량에 도달해 있고(삽입본은 안 세지만 게이트에서 물러나지 않는 기존 규칙, 라인 186 주석), 체력 0이 곧 "마지막 판정이 끝났다"다.
- 체력은 완료 이전에 확정되므로 구독 순서와 무관하다(Research §4).
- 드릴의 `armedByRequest` 경로는 `AllCorrect` 그대로.

### D-4. 체력 바 — 적 머리 위 월드 공간 UI

`Assets/02. Scripts/Enemy/EnemyHealthBarView.cs`(뷰, 게임플레이를 모른다) + 프리팹 `03. Prefabs/UI/EnemyHealthBar.prefab`.

**구성** — 월드 공간 `Canvas`(`RenderMode.WorldSpace`) 하나에 `Image` 셋, 아래에서 위 순서:

| 층 | 색 | 뜻 | 값 |
|---|---|---|---|
| 배경 | 검정 | 바 전체 | 언제나 가득 |
| 피해 | 빨강 | 방금 깎인 만큼(아직 안 걷힌 피해) | `shown` — 아래 규칙으로 따라 내려온다 |
| 체력 | 초록 | 남은 체력 | `owed / max` — 즉시 |

- 채움은 `Image.Type.Filled`(Horizontal, 왼쪽 원점)의 `fillAmount` 둘뿐이다. 레이아웃·마스크가 없다.
- ⚠ **루트 Canvas(`ScreenSpaceOverlay`)에 넣지 않는다** — 요구가 "적 위에 존재하는" 월드 오브젝트다. 별도 월드 공간 Canvas라 패턴인풋·포커스 링과 섞이지 않고, 카메라가 돌아도 **판정 단서는 그대로다**(§7-5의 근거는 루트 Canvas 쪽이라 안 흔들린다).

**변화 규칙**

| 사건 | 초록 | 빨강 |
|---|---|---|
| 사슬 첫머리 바인드(체력 설정) | 가득 | 가득(초록과 같음) — 바를 켠다 |
| Good/Perfect 한 타(`owed − 1`) | **즉시** 한 칸 줄어든다 | 그대로 — 줄어든 칸이 빨강으로 드러난다 |
| Miss · 방어 패턴의 노드 | 그대로 | 그대로 |
| `owed`가 **0이 되는 순간** | 0 | **즉시** 0까지 빠르게 Lerp(`drainDuration`) |
| 처치 엔트리 해결 시 `owed > 0`(잔여 삽입) | 그대로 | **남은 패턴이 시작하기 전에** 초록까지 Lerp(`drainDuration`) |
| 상대가 바뀜 · 사망 절단(`OnEnemyBurst`) · 곡 정리(`OnAllPatternsCleared`) | — | 바를 끈다 |

- **빨강이 걷히는 시간은 노브 하나다** — `EnemyHealthBarView.drainDuration`(`[SerializeField]`, 기본 **0.15초**, `[Min(0f)]`). 처치와 잔여가 같은 값을 쓴다(둘 다 "받은 피해가 걷힌다"는 같은 그림이라 나눌 이유가 없다). 인스펙터에서 플레이 중에도 바꿔 볼 수 있다(매 Lerp 시작 때 읽는다).
- **빨강은 피해가 '쌓인' 표시다** — 여러 타를 맞혀도 빨강은 떨어지지 않고 칸이 계속 늘어난다. 걷히는 순간은 둘뿐이다: 0이 됐을 때(처치) · 잔여가 남아 다음 패턴으로 넘어갈 때.
- **"남은 패턴이 시작하기 전에"가 구조적으로 성립한다** — 잔여 삽입의 대기(`retryGapBeats`, 기본 4박 = 180 BPM에서 1.33초)가 노출(0.5초)보다 길어서, 처치 엔트리 해결(= 완료) 순간 Lerp를 시작하면 첫 스폰까지 최소 0.8초가 남는다. `drainDuration`이 그 아래인지 `EnemyHealthBarView.OnValidate`가 기본 BPM 가정으로 경고한다(굽기 툴의 복제 기본값 관용구, §5).
- Lerp 시계는 `Time.deltaTime`이다 — 히트스톱은 `timeScale`을 안 쓰므로(§7-3) 정지 중에도 흐르고, 마무리 실루엣 중에는 바를 감춘다(아래).

**위치**
- 따라가는 대상은 **현재 상대 하나**(`EnemyDirector.OnOpponentChanged`). 다수 교전(`engageOffsets`)은 체력이 교전 하나에 하나라(D-1) **바도 하나**이고, 대표(`currentOpponent`) 위에 뜬다.
- 앵커는 머리 본(`HumanBodyBones.Head`, 휴머노이드가 아니면 루트) + 위로 `heightOffset`(0.35m). 대상이 바뀔 때만 다시 찾는다(§7-2의 골반 앵커와 같은 관용구).
- **빌보드** — `LateUpdate`에서 카메라 회전을 그대로 복사한다(카메라를 '바라보게' 하면 화면 가장자리에서 기울어 보인다). `LateUpdate`라 카메라·적 이동이 끝난 뒤의 자리다.
- 풀(`PrefabPool`)과 무관하다 — 적 프리팹에 붙이지 않고 **씬에 한 개**를 두고 대상만 갈아 끼운다. 적이 풀로 반납돼도 바가 따라 사라지거나 다음 대여에 묻어 나오지 않는다(§11-8 아웃라인의 함정을 원천 회피).

**데이터 통로** — `EnemyDirector`가 이벤트 하나를 낸다:
- `OnHealthChanged(EnemyHealthInfo)` — `Current`(owed) · `Max` · `Reason`(`Set` / `Hit` / `Carry` / `Cleared`). `Carry`는 처치 엔트리 해결에서 `owed > 0`일 때 한 번. 바는 이것만 구독하고 `Reason`으로 위 표의 행을 고른다.
- 마무리 실루엣(§14)은 `FinaleSilhouetteDirector.OnFinaleBegan`/`OnFinaleEnded`로 바를 감춘다(HUD와 같은 이유 — 실루엣 위에 초록·빨강이 남는다). ⚠ `CanvasGroup` 알파로 감춘다 — 오브젝트를 끄면 `OnDisable`이 구독을 풀어 그사이의 체력 변화를 놓친다(§14 `ScoreHudView.SetHidden`과 같은 규율).

## 단계

- [x] **Step 1 — 순수 계산** `Enemy/Core/ResidualSplit.cs`(asmdef `Enemy.Core`) + 테스트: 1→[2] · 정확히 있는 크기 · 최대 초과 분할 · 마지막 조각이 1이 되지 않음 · 후보 집합이 비면 빈 결과.
- [x] **Step 2 — 체력** `EnemyDirector`: `owed` · `OwedHits` 게터 · `SetCarryResidual(bool)` · 바인드 가산 · `OnNodeJudged`/`OnMashHit` 감산(템플릿이 지금 판정 대상 예약과 같을 때만) · `ResolveReservation` 처치식 교체 · 사슬 카운터·`chainKillRatio` 삭제(씬 직렬화 값은 Unity가 버린다).
  - `EnemyCue`에 `[NonSerialized] public bool isResidual`.
- [x] **Step 3 — 삽입** `ChartPlayer`: D-2 전부 · `residualNodeGapBeats` 노브 · 재시도 코드 삭제 · 정렬 키 변경 · 삽입 로그(디버그용 한 줄: 잔여 · 조각 · 템플릿).
- [x] **Step 3-b — 사슬 체력 찍기** `ChartPlayer.Play`: 사슬마다 공격 엔트리 노트 합 → `EnemyCue.chainHealth`(`[NonSerialized]`) · `EnemyDirector`가 사슬 첫머리 바인드에서 `max = owed = chainHealth`(D-1).
- [x] **Step 4 — 실루엣 게이트** `FinaleSilhouetteDirector`(D-3).
- [x] **Step 4-b — 체력 바** `EnemyDirector.OnHealthChanged` + `EnemyHealthInfo` · `EnemyHealthBarView`(D-4: 세 층 · 즉시 초록 · 0이면 빨강 빠른 Lerp · 잔여면 다음 패턴 전 Lerp(둘 다 인스펙터 노출 `drainDuration` 0.15초) · 머리 앵커 · 빌보드 · 실루엣 중 감춤) · 프리팹 · `BattleScene`·`Tutorial` 배선.
- [x] **Step 5 — 굽기 툴** `PatternChartWindow`: `chainKillRatio` 필드·`RequiredHits`·사슬 비율 배지 삭제 → 사슬 행에 **`체력 N`**(사슬 공격 노트 합) · `재시도`/`통과` 배지 → `공격`/`방어`(`>>>` 문구) · ③④ 검사 메시지의 근거 문구를 "재시도 취소" → "잔여 삽입의 큐 회수"로. 요약 줄의 `재시도/통과` 수 → `공격/방어` 수.
- [x] **Step 6 — 문서** CLAUDE.md §16(재시도 → 잔여 삽입으로 재작성) · §11-5(사슬 처치 = 체력) · §12(삽입본 채점 제외) · §14(게이트) · §5(툴 배지·검사 근거). `docs/!Guides/Guide_ChartPlayback.md` 재시도 절.
- [x] **Step 7 — QA**(`game-qa-tester`) — ⚠ 오토플레이(§8)는 미스를 못 만들어 이 시스템의 핵심 경로를 못 탄다. F3 강제 Miss를 쓴다.
  - 3노드 단독 처치 엔트리에서 1개 Miss → 처치 안 됨 → 2노드 잔여 패턴 삽입 → 1타만 맞혀도 처치.
  - 사슬(3 + 3, 마지막이 처치)에서 앞 엔트리 2개 Miss → 처치 엔트리 전부 성공해도 잔여 2 → 2노드 삽입.
  - 삽입본도 놓치면 다시 삽입(무한히 막히지 않음).
  - 방어 엔트리 실패 → 체력 불변 · 피격 · 진행.
  - 삽입 뒤 다음 엔트리가 원래 간격대로 오는가(시계 밀기) · 큐에 있던 엔트리가 연출 없이 회수되고 다시 나오는가.
  - 점수: 삽입본 노트가 총점·콤보 분모에 안 들어가는가 · 화면 콤보는 오르는가.
  - 마지막 엔트리를 성공했는데 체력이 남은 경우 실루엣이 **안** 나오고, 잔여를 처치할 때 나오는가.
  - Linear 모드: 삽입 없이 남은 체력이 리셋되고, 처치 못 한 적은 종료 시 `DissolveAll`.
  - 튜토리얼 드릴이 예전처럼 도는가.
  - **체력 바**: 사슬 시작에 가득(초록) · Good/Perfect마다 즉시 한 칸이 초록 → 빨강 · Miss는 변화 없음 · 0이 되는 순간 빨강이 빠르게 사라짐 · 잔여가 남으면 빨강이 초록까지 줄어든 **뒤에** 잔여 패턴의 첫 링이 뜸 · 방어 패턴에서 바 불변 · 상대 교체·사망·곡 중단에 바가 꺼짐 · 마무리 실루엣 중 안 보임 · 카메라가 돌아도 바가 화면을 향함.

## 하지 않는 것

- 마지막 엔트리 '통과 패턴 금지' 저장 검사(§5 ②)의 재검토 — 체력 도입으로 근거가 약해졌지만 지금은 그대로 둔다.
- `SongChart.patternPool`을 런타임이 읽게 하는 것(Research §6 — 채보에 쓰인 템플릿으로 충분).
