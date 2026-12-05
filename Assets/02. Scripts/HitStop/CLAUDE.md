# HitStop — 히트스톱 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 7-3. 히트스톱 (HitStop)
- **`HitStopDirector`**: 히트스톱의 유일 관리 지점. `OnPatternComplete`만 구독하는 순수 연출. **성공(`AllCorrect`)에서만** `Deadline + ImpactOffset`(§6·§11과 같은 식)에 예약하고, 그 순간 두 배우에게 "멈춰라"를 지시한다.
- **⚠ `Time.timeScale`은 "판정이 남아 있고 오디오가 흐르는 동안" 못 쓴다.** 판정·클립 정렬·표적 운동은 `Time.time`인데 채보는 `audioSource.time`이고 오디오는 timeScale 밖이라, 시계를 내리면 차이가 **영구 누적**되고 한 번으로 판정(`perfectWindow` 0.05초)이 무너진다. 예외는 둘 — §14(판정이 남아 있지 않다)와 §16 일시정지(오디오도 같이 멈춘다), 둘 다 되돌릴 책임만 남는다. 그래서 히트스톱이 멈추는 것은 **Animator의 Speed Multiplier**(`AttackSpeed`/`DeathSpeed`) 둘뿐이다. 판정·오디오·포커스 링·이동은 계속 흐른다.
- **두 배우 모두 '밀기'다**(캐치업 아님) — 임팩트 시점에 정지 창 안으로 흡수할 잔여가 양쪽 다 없다.
  - **플레이어**(`actionEndTime`·`recoveryEndTime += D`): 임팩트가 트림 **끝** 근처라 잔여가 정지보다 짧다. 클립은 멈춘 자리에서 원래 배속으로 이어진다. **임팩트는 이미 지나갔으므로 §6 정렬은 안 깨진다** — 미는 것은 마무리 동작과 복귀뿐이고, 다음 공격은 자기 Deadline에서 독립 예약이다.
  - **적**(`burstTime += D`): 절단이 **임팩트 바로 그 순간**이라(§11-3) 안 밀면 멈춘 프레임에 몸이 갈라진다. 사망 클립은 `DeathSpeed = 0`으로 얼렸다가 해제 시 원래 배속으로 이어진다.
  - **⚠ `EnemyDirector.TickPendingKills`는 `LateUpdate`에 있다.** 절단과 히트스톱 발사가 **같은 임팩트 프레임**이라, `HitStopDirector.Fire`(Update)가 `burstTime`을 민 뒤에 보게 하는 순서 보장이다.
  - **한쪽만 멈춰도 된다.** 사망 클립이 없는 패턴은 적이 빠지고 플레이어만 멈춘다.
- **연출 토글**: `HitStopDirector.hitStopEnabled`, `CameraDirector`의 `shakeEnabled`/`punchEnabled`/`framingEnabledOption`/`introEnabled`. 전부 인스펙터 bool이며 끄면 해당 층만 죽는다.
- **`EnemyView.ApplyHitStop`은 새 `burstTime`을 반환하고 `EnemyDirector`가 그걸로 `PendingKill.burstTime`을 갱신한다.** **갱신을 빠뜨리면 클립이 도는 중에 먼저 갈라진다.**
- **노드 정타도 멈춘다**(`nodeHitStopEnabled`, 기본 켜짐) — `OnKeySlash`의 정타(마지막 노드·연타 제외)를 그 칼이 닿는 순간(`KeySlashPlayback.Resolve(...).ImpactAt`, 적 키 반응·`NodeImpact` 이펙트와 같은 식)에 예약해 플레이어와 교전 중인 적을 같이 얼린다(절단은 안 민다). ⚠ 다음 키 입력이 오면 아직 안 뜬 노드 정지를 버린다(그 베기가 끊겨 칼이 안 닿는다). 마지막 노드는 패턴 성공 정지(메인)가 맡는다. 촘촘하면 `minHitStopGap`이 버린다.
- **패리는 정지가 둘이다**(docs/InputVariety Step 6) — 접촉 시각(`parryContactStopDuration`)과 반격 프레임(`parryCounterStopDuration`, 패리 변주에 반격 마크가 있을 때 · 접촉 정지만큼 뒤에 건다). 노드 정지와 같은 취소 규칙. 반격 대미지의 체력 바 표시는 접촉 정지만큼 이를 수 있다(0.05초).
- **카메라는 히트스톱에 멈추지 않는다** — 예전의 카메라 잠금(`CameraDirector.HoldForHitStop`, Brain 끄기 · 큐 미루기)은 삭제됐다. 쉐이크·펀치·프레이밍은 제 시각에 그대로 돈다. 멈추는 것은 배우와 파티클뿐이다.
- **카메라 펀치는 `CameraDirector`가 낸다**(`CameraCueEntry.punchFovDelta`/`punchDuration`). `HitStopDirector`는 카메라를, `CameraDirector`는 애니메이터를 안 만진다. 펀치는 **`Lens.FieldOfView`에만** 건다(돌리에 걸면 `GroupFraming`과 싸운다). `DollyOnly`의 "Zoom 금지"는 상시 프레이밍 얘기지 0.1초 전환이 아니다.
- **월드 이펙트도 같은 창만큼 언다**(§7-4). `PatternEffectDirector.ApplyHitStop`이 활성 뷰의 `simulationSpeed`를 0으로 내렸다가 각 큐의 `speed`로 되돌린다(큐마다 배속이 달라 복귀값을 뷰가 든다). `HitStopDirector`는 파티클을 직접 안 만진다.
- **⚠ 남은 이음매**: `SlicePiece`(표적 조각)는 닫힌 식이라 안 멈춘다(0.08초라 안 보인다고 보고 뺐다 — 보이면 그때 붙인다). 적 사망 폭발(`burstTime`)은 정지 창 **끝**으로 밀리므로 조각이 정지 중에 날아갈 일은 없다.
- 상세: `docs/HitStop/`

### 7-3-1. 한 클립 안의 다중 히트스톱 (MultiHitStop)
- **여러 번 베는 클립은 칼질마다 멈춘다.** **`ClipAlignment.ImpactTime`은 언제나 '마지막 베기'**에 찍고(절단·사망·카메라의 정렬 앵커), 그 **이전**의 칼질들을 `extraImpactTimes`(클립 절대 초)에 찍는다. 마지막 베기 이후의 마크는 런타임·툴 양쪽에서 버린다 — 남기면 **몸이 갈라진 뒤에 화면이 멈춘다**.
- **⚠ 정지 시간은 어디선가 나와야 한다.** 정지 N회 × `hitStopDuration` = **F** 동안 클립이 안 흐르는데 마지막 베기는 여전히 `Deadline + ImpactOffset`에 도착해야 한다. 둘을 **같이** 쓴다:
  - **예산(주 경로)** — 재생을 **F만큼 일찍 시작**한다(`pendingScheduleStart`·시작 배속 양쪽에서 뺀다). 배속을 안 건드린다.
  - **따라잡기(보정)** — 정지 해제마다 `남은 임팩트 스팬 ÷ 남은 실시간`으로 배속 재계산. 스톱이 버려지거나 창이 모자라도 **자기 수정**된다.
- **⚠ 임팩트 이전 정지는 복귀 스케줄을 밀지 않는다** — 밀면 마지막 베기가 절단보다 늦는다. `CharacterActionPlayer.IsBeforeImpact()`가 두 경로를 가른다.
- **⚠ 추가 스톱은 적을 얼리지 않는다** — 적 클립도 같은 `impactAlignTime`에 정렬돼 있는데 예산도 따라잡기도 없어 함께 얼리면 적 쪽 정렬만 밀린다. 마지막 베기(메인)에서는 전원 정지한다. **파티클은 추가 스톱에서도 얼린다**.
- **⚠ 절단을 미는 것은 메인 하나뿐이다** — `EnemyView.ApplyHitStop(..., pushBurst)`. 스톱마다 밀면 갈라지는 순간이 마지막 칼질보다 한참 뒤가 된다.
- **칼질 시각을 아는 것은 배우뿐이다** — `CharacterActionPlayer.OnExtraImpact(float)`가 알리고 `HitStopDirector`가 예약한다. **한 번에 하나씩** 발행한다 — 미리 다 발행하면 첫 정지 시간만큼 나머지가 이르게 터진다. "얼마나 · 누구를 멈출까"는 디렉터 하나가 정한다.
- **`HitStopDirector.HitStopDuration`은 꺼져 있으면 0을 돌려준다** — 그래야 "예산만큼 일찍 시작했는데 안 멈추는" 어긋남이 없다. 예약은 **리스트**다(한 패턴이 스톱을 N개 낸다). 너무 촘촘한 예약은 `minHitStopGap`으로 **버린다**(연장하면 "한 번 길게 멈춤"이 된다).
- 저작: `Pattern Studio › 3 동작`의 `+ Mark Extra` · 타임라인 `◆ N타` 배지 · **정지 예산 표시**(F > 0.3초면 경고 — 엔트리 간 최소 간격이 0.4초다).
- 상세: `docs/MultiHitStop/`
