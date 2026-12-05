# Effect — 이펙트·마무리 연출 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 7. 이펙트 시스템 (Effect)
- **`EffectManager`**: Canvas 이펙트의 유일 관리 지점. `PatternHandler`의 패턴 완성 이벤트와 `EnemyDirector.OnEnemyKilled`만 구독해 카탈로그에서 프리팹을 골라 재생. **PatternHandler는 이펙트를 위해 수정하지 않는다.**
- **`EffectCatalog`**: `EffectTrigger` enum(Perfect/Good/Miss/PatternCompleteFull/PatternComplete/NodeConnected/EnemyKilled — 명시 정수가 직렬화 키) + `EffectEntry`(트리거→프리팹+풀 크기). ⚠ `Perfect`/`Good`/`Miss`/`NodeConnected`는 레인 숫자 위에서 터져 구독을 끊었다(항목은 남아 있지만 안 쓰인다). **이펙트 추가 = 카탈로그에 한 줄.** 프리팹 비면 무연출.
- **효과음도 여기서 낸다** — `SoundManager`는 게임플레이를 모르고 `Play(SfxTrigger)` 요청만 받는다. **판정음(`Perfect`/`Good`/`Miss`)은 내지 않는다**(값·카탈로그 항목은 남아 있지만 부르는 곳이 없다). **`PatternImpact`는 `Deadline + ImpactOffset`에 예약해서** 낸다(`info.ImpactTime()`).
  - **⚠ 패턴 완료 순간에 울리면 안 된다**(칼은 `goodWindow` + 보정 뒤에 닿는다). **예약은 최대 하나**, `OnDisable`에서 회수한다.
  - **⚠ 예약이 `Time.time`이라 히트스톱 정지 창 안에서도 제때 울린다**(히트스톱은 `timeScale`을 안 쓴다, §7-3).
  - **⚠ 소리 예약은 `HitStopDirector`에 넣지 않는다**(§7-3의 층 분리).
  - **⚠ `PatternImpact`는 폴백이다.** 패턴이 자기 소리를 들고 있으면(`Pattern.HasSfxCue`) 예약조차 안 한다. **패턴별 소리는 `SfxTrigger`가 아니라 이펙트 큐로 낸다.**
- 프리팹별 자체 풀 큐로 관리. 배경 앰비언트는 상시 루프 인스턴스로 배치하고 `SetIntensity`로 강도 조절. 상세: `docs/CanvasEffect/`

### 7-4. 패턴별 월드 이펙트 (PatternEffect)
- **`Pattern.effectCues`(리스트)가 소유한다.** 큐 하나가 "**언제 · 어디에 · 어떤 조건에서** 무엇을 재생할지"를 든다(`PatternEffectCue`, `Pattern/Core`). 이펙트는 동시에 여럿 뜨므로 슬롯이 아니라 리스트다.
- **조건은 판정 결과가 아니라 적의 반응 클립을 따라간다**(`Always`/`Success`/`Parry`/`Evade`) — 칼이 만났느냐가 기준. `Attacker.Player`의 `Success`는 베는 이펙트, `Attacker.Enemy`의 `Success`는 받아친 스파크, `Evade`는 피격.
- **"뒷구르기는 무연출"은 큐를 안 만드는 것**이지 코드 분기가 아니다.
- **⚠ 패링/회피는 `EnemyDirector.OnEnemyReacted(Pattern, EnemyReaction, impactTime)`로만 안다.** 반응 판정은 `EnemyView.Resolve`의 `parried` 식과 **같은 `retreat` 값**을 보고, **임팩트 시각**을 실어 보낸다.
- **시각 기준점 다섯**(`PatternStart`/`FirstNode`/`Node[i]`/`LastNode`/`Impact`) ± `timeOffset`. 전부 `PatternQueuedInfo`(`NodeTimes` 포함)에서 나온다. `PatternEffectDirector`는 **`OnPatternQueued` 하나로 예약을 다 만들고** 조건만 나중에 채운다.
- **⚠ 예약은 최대 하나가 아니다** — 앞 패턴의 임팩트 큐와 다음 패턴의 시작 큐가 겹친다(리드타임 0.5 > 간격 0.4).
- **⚠ 결과 조건 큐는 `LastNode`보다 이른 시각에 걸 수 없다.** 런타임은 조용히 폐기하고 `OnValidate`·툴 타임라인이 잡는다.
- **앵커 넷**(`ImpactAnchor`/`Player`/`PlayerWeapon`/`Opponent`) + `follow`(자식으로 붙어 따라감). `Opponent`는 **발사 순간에** 조회한다(§11-1). **`PlayerWeapon`은 안쪽 칼날 노드**를 배선한다(동명 2단 — 트레일 클립 이벤트가 붙은 노드).
- **칼날은 선분이다** — `bladeT`(0=손잡이, 1=칼끝). **축은 유도한다**: `BladePath`가 칼 렌더러 `localBounds`의 **최장 축 = 날 길이** 규칙을 쓰며(`MeshSliceBakerWindow.SampleWeapon`과 동일), 런타임과 툴이 **같은 클래스**를 공유한다. 계산은 스폰 때 한 번, 추종은 부모 관계.
- **⚠ 포커스 링 자리는 앵커가 아니다** — 루트 Canvas가 `ScreenSpaceOverlay`다(§7-5). 링 자리 이펙트는 `EffectManager` 관할.
- **⚠ `NodeTimes`는 '예정'이지 '실제'가 아니다.** 입력 순간에 붙는 연출은 판정 이벤트를 쓴다.
- **사건에 붙는 타이밍이 둘이다** — `MashHit`(연타 타격마다)과 `NodeHit`(합이 나가는 노드마다, §6-1). 예약 없이 사건에서 `Fire`로 바로 발사하며 조건은 `Always`만 유효하다. ⚠ 연타 경로는 `Timing == MashHit`으로 걸러야 한다(`IsEventDriven`만 보면 `NodeHit` 큐까지 쏜다).
- **노드마다 칼이 닿는 순간은 `NodeImpact`다**(docs/NodeImpactEffect) — `OnKeySlash`에서 적중(정타·변칙타)이면 `KeySlashPlayback.Resolve(...).ImpactAt`(+ `timeOffset`)에 예약한다(변주는 `EnemyDirector.KeySlashSet`의 `Resolve(info)` — 플레이어 베기·적 맞는 동작과 같은 함수·같은 입력). **다음 입력이 오면 아직 안 뜬 예약을 버린다.** 조건은 **노드 결과** `Matched`(정타)·`OffKey`(변칙타)·`Always`(적중 전부)만 유효하고, 노드 결과는 `NodeImpact`에서만 유효하다(`PatternEffectCue.IsConditionValidForTiming`). 놓친 노드 조건은 없다(필요하면 enum 끝에 추가). ⚠ 세 값 모두 enum 끝에 붙었다(서수가 직렬화 키).
- **패리 접촉 시각은 `Parry`다**(docs/InputVariety Step 6, enum 끝) — 방어 노드를 패리(`KeySlashSet.IsParry`)하면 `NodeImpact`와 같은 시각(막기·패리 클립의 Impact = 노드 예정 시각)·같은 취소 규칙으로 뜬다. 조건은 `Always`만. 같은 순간 `SfxTrigger.Parry`(7)도 여기서 낸다(카탈로그 미배선이면 무음).
- **공통 정타 큐**(`PatternEffectDirector.matchedHitCue`, 씬 값): 일반 공격 패턴(`Attacker.Player` · 콤보 아님)의 **정타**마다 칼이 닿는 순간(`NodeImpact`와 같은 시각·같은 취소 규칙)에 뜬다 — 패턴 에셋에 안 넣는다(일반 패턴의 피 튀김 큐는 이것으로 옮겼다 — 다시 넣으면 두 번 뜬다. 콤보 패턴은 대상이 아니라 자기 큐를 든다). 라이브러리 원소(피 튀김)에 연결돼 **시작 때 "무엇을" 값을 받는다**(`EditorApplyLibraryValues` — 이름과 달리 런타임에도 쓴다). 앵커 `Opponent` · 위치 보정 (0, 0.8, 0)은 씬 값. 큐의 타이밍·조건 칸은 무시한다. 발사 시각은 다음 노트보다 0.1초 앞을 넘지 않는다(`MatchedHitLead` — 다음 입력이 예약을 지우기 전에, 노드마다 반드시 뜨게). ⚠ **`EnemyDirector.keySlashSet`이 비면 이 큐(와 `NodeImpact` 전부)가 조용히 안 뜬다** — 변주를 거기서 고른다. 튜토리얼 씬이 비어 있었다(키 반응 · 변주 사망 · 절단면도 같이 빠졌다).
- 뷰는 `CanvasEffectView`를 **재사용**한다(월드 경로 `SetWorldPose`/`SetSpeed`). ⚠ 이름을 바꾸지 않는다(프리팹 스크립트 참조가 클래스명에 묶여 있다). ⚠ `MainModule`은 구조체 사본이라 **되대입해야** 배속이 반영되고, **반납 시 부모·크기·배속을 원복**해야 한다(안 하면 따라가기 이펙트가 앵커와 함께 파괴되고 다음 큐가 배속을 물려받는다).
- **큐는 소리도 든다**(`PatternEffectCue.Sfx`) — `SfxTrigger` enum은 패턴 수만큼 못 늘린다. `Success`(Player) 촥 / `Success`(Enemy)·`Parry` 챙 / `Evade`는 **큐를 안 만들어** 무음.
  - **`IsUsable`이 `prefab != null || sfx != null`이다**(예약·프리웜·툴 목록·툴 경고가 전부 본다). ⚠ **`cue.Prefab`을 역참조하는 모든 지점에 null 가드가 필요하다**(프리웜·`OnValidate` 경고·툴 프리뷰).
  - **⚠ `Fire`는 소리가 먼저다** — 앵커 가드가 앞에 있으면 소리 전용 큐가 죽는다.
  - **⚠ 히트스톱은 소리를 안 얼린다**(오디오는 `timeScale` 밖, §7-3).
  - **⚠ 소리 큐가 하나라도 있으면 §7의 `SfxTrigger.PatternImpact` 폴백이 물러난다**(`Pattern.HasSfxCue`) — 타이밍이 `Impact`인지는 안 본다.
  - **툴 프리뷰는 소리를 내지 않는다**(`ParticleSystem.Simulate`는 되감기가 되지만 오디오는 안 된다).
- **저작**: `Pattern Studio › 5 이펙트` — 패턴 진행 전체 타임라인 + 애니메이션·파티클 동시 프리뷰(`ParticleSystem.Simulate`라 **되감기가 된다**) + 칼날 경로 폴리라인(우클릭으로 그 프레임 시각을 `timeOffset`에 집기). 가이드: `docs/!Guides/Guide_PatternEffectTool.md` / 상세: `docs/PatternEffect/`
- **이펙트 라이브러리**(docs/EffectLibrary, `EffectLibrary` SO · `04. Datas/Effects/`): 원소 본체는 `PatternEffectCue`이고, 큐는 값을 복사하되 `libraryEntryId`로 연결된 채 남는다(§6-2 관용구). **라이브러리 소유 = "무엇을"**(프리팹·소리·크기·배속·**풀 크기**, `EditorApplyLibraryValues` 하나) · **큐 소유 = 이름·앵커·위치 보정·조건·시각**(원소 값은 놓을 때 기본값). 반영은 툴 버튼(`저장 · 패턴에 반영`)이 직접 한다. **풀 크기의 주인은 라이브러리**다 — `PatternEffectDirector.library`가 원소 전부를 프리웜하고 `prewarmPatterns`는 연결 안 된 큐용이다. 배치는 `5 이펙트` 팔레트에서 고르고 타임라인 클릭(가장 가까운 기준 눈금에 붙음, 노드 칼 닿음 `n′` 포함) · 막대 드래그 이동(Shift = 기준 갈아타기) · `Delete`/우클릭 메뉴(`PatternEffectWindow.Library.cs`).

### 14. 마무리 실루엣 (FinaleSilhouette)
- **곡의 마지막 패턴을 성공으로 끝내면 칼이 닿는 그 프레임에 화면이 뒤집힌다** — 배경은 빨강, 배우들은 검은 실루엣, 그 순간이 슬로우모션. 레퍼런스는 킬 빌.
- **`FinaleSilhouetteDirector`**(`Effect/`): **기존 이벤트만 구독하는 순수 소비자**이고 판정에 개입하지 않으며 배선이 비면 조용히 비활성된다.
- **"마지막"은 채보를 직접 읽어 센다** — `ChartPlayer.ActiveChart.entries.Length`와 완료 횟수 비교. ⚠ **`ChartPlayer.OnSongEnded`는 트리거로 못 쓴다**(아웃트로만큼 늦다). 카운터 리셋 지점은 `OnCountdownStarted`다.
- **⚠ 체력이 있는 교전은 '체력 0'이 곧 성공이다**(`AllCorrect`를 안 본다) — 체력이 남으면 잔여 패턴이 오므로 무장하지 않고, 잔여 패턴이 처치하면 그때 무장한다. 드릴의 요청 무장은 `AllCorrect`다(§11-12).
- **⚠ 취소·재시도본은 완료 횟수에 안 들어간다**(§16) — 세면 곡 중반에 실루엣이 터져 timeScale 예외의 근거가 깨진다.
- **⚠ `ChartPlayer`가 이 연출이 끝나기를 기다린다**(`IsBusy`). `armed`도 봐야 한다 — `active`만 보면 완료~임팩트 사이에 스테이지 종료가 끼어든다.
- **터지는 시각은 `info.ImpactTime()`**(히트스톱·쉐이크·절단·임팩트음과 한 프레임).
- **⚠ 이 클래스만이 `Time.timeScale`을 건드린다** — 판정할 패턴이 남아 있지 않아 §7-3의 누적 문제가 없다:
  - **`Time.timeScale`은 판정이 남아 있는 동안 못 쓴다. 곡의 마지막 판정이 끝난 뒤에는 쓸 수 있고, 되돌리는 책임만 남는다.**
  - **트리거 조건(마지막 엔트리 + `AllCorrect`)이 곧 안전 조건**이다. 실패로 끝나면 시계도 안 건드린다.
  - ⚠ **복구 경로가 셋이다** — 노출 종료 · `OnAllPatternsCleared`(곡 중단) · `OnDisable`. 하나라도 빠지면 **게임이 0.1배속으로 굳는다.**
- **⚠ 마지막 일격의 히트스톱을 억제한다**(`HitStopDirector.SuppressNextMainImpact`) — 스케일된 `Time.time`이라 0.1초 정지가 실시간 1초가 되어 정지 컷이 된다. 추가 스톱(`OnExtraImpact`)은 안 막는다.
- **⚠ 노출 타이머는 `Time.unscaledDeltaTime`이다.**
- **그림은 `RenderObjects` 피처 2장**(`FinaleBackground` 빨강 / `FinaleActors` 검정, 둘 다 `AfterRenderingOpaques`, 배경 → 배우 순서). ⚠ **깊이 상태를 건드리지 않는다**(`overrideDepthState = false`, §11-8).
  - **레이어는 `Silhouette`(10)** 이고 배우 서브트리를 통째로 올린다. ⚠ **원래 레이어를 오브젝트별로 기록해서 그 기록으로만 되돌린다** — 일괄로 0을 대입하면 `AmbushOutline`(9)의 기습자가 강조를 잃고, 원복이 어긋나면 **다음 대여가 검은 채로 나온다**.
  - **⚠ 노출 동안 반투명을 아예 안 그린다**(`SetFeatures`가 렌더러 에셋의 `transparentLayerMask`를 0, 끌 때 전부로) — 두 피처는 불투명 큐만 덮어 그 뒤에 그려지는 파티클 이펙트 · 차 전조등 · 유리가 제 색으로 남았다. 화면에는 빨강 · 검정만 남는다.
  - **⚠ 검정 재질(`FinaleSilhouetteBlack`)은 양면(`_Cull` 0)이다** — VRM MToon은 양면이라 감김이 뒤집힌 메시(음수 스케일 렌더러에서 구운 절단 조각 — 오노 참수 머리 · 목)도 평소엔 멀쩡히 보이는데, 뒷면을 버리는 검정이면 그 면만 색이 남는다.
  - **⚠ 절단 조각은 스왑 대상이 아니다** — `SlicePiece.Launch`가 이미 `pieceLayer`(8)로 올린다. 그래서 `FinaleActors`의 LayerMask가 `Silhouette | SlicePiece`다.
  - 실루엣 대상은 `EnemyDirector.CollectActorRoots`가 준다.
  - ⚠ **`SetActive`는 렌더러 <b>에셋</b>의 상태를 바꾼다** — 플레이 종료 시 반드시 false로 되돌린다.
- **HUD는 감춘다** — `ScoreHudView.SetHidden(bool)`이 `CanvasGroup` 알파만 민다. ⚠ **오브젝트를 끄지 않는다**(`OnDisable`이 구독을 푼다). 감출지는 부르는 쪽이 정한다.
- **오디오는 안 느려진다**(timeScale 밖). `audioPitchScale` 기본 1 — ⚠ 내리면 **곡 종료가 그만큼 늦어진다**(`ChartPlayer`가 `audioSource.isPlaying`을 본다).
- **필름 룩(§12-1)을 노출 동안 끈다** — `filmLookVolume.weight`를 0으로(원래 값 캐시 후 복원), 세로선 피처와 화면 외곽선 피처(`ScreenOutline`)는 `SetFeatures`가 **부호 반대로** `SetActive(!on)`. 복구는 기존 `Restore()` 세 경로가 든다. 실루엣의 빨강을 채도 저하만큼 보정할 필요가 없다.
- **`OnFinaleBegan`/`OnFinaleEnded`** — 결과 화면(§12의 `GameSession.LastResult`)·서사 연출의 진입점. 지금은 구독자가 없다.
- 상세: `docs/FinaleSilhouette/`
