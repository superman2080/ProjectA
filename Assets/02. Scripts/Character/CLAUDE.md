# Character — 캐릭터 액션 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 6. 캐릭터 액션 (CharacterActionPlayer)
- **⚠ (docs/KeySlashCombat) 공격 패턴의 결정타는 특별 처치일 때만 예약된다** — 그 외에는 마지막 키 베기가 마무리 일격이다(§1-1). 아래 결정타 정렬 규칙은 특별 처치·방어(`PlayerParry`)·연타 마무리에 적용된다.
- **⚠ 구독하는 것은 `OnJudgeTargetBegan`이다**(`OnPatternComplete`는 이 클래스에 배선돼 있지 않다). 판정 대상이 되는 순간 **패턴별 베기 클립(`Pattern.PlayerAttack`, 적이 공격자면 `PlayerParry`)을 예약**하고, 임팩트에서 와인드업만큼 역산한 시각에 시작한다. 슬롯이 비면 무연출이다.
- **⚠ 실패해도 칼은 나간다 — 취소는 '맞는 패턴'에서만 한다.** 예약 시작이 대개 마지막 노드보다 이르므로, 첫 미스에서 버리면 미스 시점에 따라 클립이 나오거나 사라지는 비대칭이 난다. 화면의 사실은 **"휘둘렀는데 막혔다"**다. **⚠ 그 경로에서 `RaiseSwingEnded`를 부르면 안 된다** — `swingActive`가 내려가 히트스톱 가드가 풀리고 칼날 트레일이 스윙 도중에 꺼진다.
- **⚠ 정렬은 실패 경로에서도 그대로 성립한다** — 미스는 `Deadline`을 움직이지 않으므로 `impact = Deadline + ImpactOffset`이 불변이다.
- **⚠ 취소하는 경우는 둘뿐이고 둘 다 '맞는다'.** 피격(Hit) 클립은 **`Attacker.Enemy`**(막기 실패)와 **상호 공격**(`Pattern.CountersOnFail`, §11-10)에서만, 첫 미스 순간이 아니라 **`impactTime`에 예약해서** 재생한다. 그 외에는 `OnPlayerHit`이 안 나므로 **카메라 피격 큐(`PatternMiss`)도 체력 감소도 없다**(§11-2).
- **⚠ 두 배우를 맞추는 규칙 — 공유하는 것은 임팩트 순간 하나뿐이다.** 플레이어와 적 클립은 길이·배속·제약이 달라 시작이나 끝을 맞추는 정렬은 성립하지 않는다. 각 배우는 `Deadline + Pattern.ImpactOffset`이라는 **같은 절대 시각**에 **자기 임팩트 프레임**이 오도록 **자기 시작 시점과 자기 배속을 역산**한다(`ClipAlignment.ResolveScheduleStart` / `ResolvePlaySpeed`가 전부 `impactAlignTime`을 받는다).
- **⚠ 배속은 클립 전체에 걸린다**(Animator Speed Multiplier). `ResolvePlaySpeed`는 **임팩트 이전** 구간만 보고 정하지만 이후에도 적용된다 → **`ImpactTime`을 뒤에 찍을수록 마무리 동작까지 빨라진다.** 사망 클립에서 특히 직접적이다(§11-3).
- **정렬 앵커는 '임팩트 프레임'이다.** 칼날이 표적을 지나가는 프레임(`ClipAlignment.ImpactTime`, 클립 절대 초)이 **표적이 갈라지는 시각과 같은 식**(`Deadline + Pattern.ImpactOffset`)에 오도록 시작 시점과 배속을 역산한다. 임팩트 **이후** 잔여 트림 구간은 같은 배속으로 이어 재생된다. 미오서링(0 이하/범위 밖)이면 트림 끝으로 폴백. 오서링은 `Pattern Studio › 3 동작`(Start/**Impact**/End 세 마크). 상세: `docs/SliceImpactFrame/`
- `AnimatorOverrideController`로 단일 슬롯(`Attack`) 스테이트의 placeholder 클립을 런타임에 덮어쓴 뒤 그 스테이트를 `CrossFadeInFixedTime`으로 재생. Attack Layer는 휴지 시 웨이트 0, 재생 중 1, 종료 후 0으로 페이드.
- **합이 있는 패턴은 첫 노드에 이미 서 있어야 한다** — `EnemyDirector.BindReservation`의 도착 마감이 연타와 같이 `firstNodeTime`으로 당겨진다(`Pattern.HasExchange`). **결정타 예약이 없는 키 베기 공격 패턴(콤보 포함)도 같다** — 달리면서 베지 않게(docs/PatternStudio D3).
- **겹침 방지 배속**: 다음 패턴까지의 여유(`NextLastNodeTime`)보다 클립이 길면 `AttackSpeed`로 압축하되 `maxAttackSpeed`(기본 2.5) 상한. 상한으로도 안 담기면 다음 액션 CrossFade가 현재 액션을 끊는다(의도된 동작). 상세: `docs/CharacterAction/`
- **공격 종료 후 복귀**: (⚠ 다음 교전 출발이 상한에 걸리면 `CutForDeparture`가 트림 끝을 지금으로 당긴다 — §11-2 · docs/ArrivalSnap) 트림 끝(`actionEndTime`)은 재생 끝이 아니라 **복귀 시작점**이다. 여기서 `AttackSpeed`를 1로 되돌리고, `recoveryHoldDuration` 동안 마무리 동작을 노출한 뒤 **세 경로**로 갈린다 — ① 다음 공격이 `comboLinkWindow`(1.0초) 안이면서 `minRunExposure`(0.35초)보다 촘촘히 붙으면 **웨이트 1을 유지**한 채 바로 잇고(깜빡임 방지), ② `comboLinkWindow` 안이되 여유가 있으면 웨이트를 0으로 내려 **그 사이 Sprint(`Sprint_HS`)를 노출**한 뒤 다음 공격에서 다시 올리며, ③ `comboLinkWindow` 밖(곡 공백)이면 **곧바로 Idle로 페이드**한다. ⚠ 납도(`Release`)는 전투 복귀에 안 쓴다(애니메이터의 `Release` 스테이트는 남아 있다). **Idle은 언제나 `Idle_Anim`이다** — `Awake`가 base Idle 스테이트(`Katana_Idle`)의 클립을 `endPoseIdleClip`으로 한 번 갈아 끼운다. 클립의 끝 포즈가 `Idle_Anim` 첫 프레임과 같으면(`CharacterActionPlayer.idleEndingClips` — 에디터 컨텍스트 메뉴 `끝 포즈 Idle 클립 계산`이 구워 둔 목록, 루프 클립 제외) **클립을 끝까지** 재생하고 그 순간 base Idle을 0초부터 재생, 웨이트를 즉시 0으로 내린다. 클립을 추가·수정하면 메뉴를 다시 눌러야 한다. 상세: `docs/IdleEndPose/` **base 로코모션 클립은 경로에 따라 갈린다** — 경로 ②는 Sprint, 경로 ③은 Idle로 코드가 base `Running Layer`를 CrossFade(`SwitchBaseState`). ⚠ **경로 ②의 Sprint는 '수렴 중일 때만' 참이다** — `SwitchBaseStateUnlessConverging`는 수렴 중에는 물러나므로, 이미 도착해 서 있으면 Idle로 떨어진다(제자리에서 다리만 젓지 않게). 옛 Release 설계: `docs/ReleaseRecovery/`
- **확장 포인트**: `OnSwingBegan` / `OnSwingEnded` — 스윙(베기) 트림 구간의 시작·끝. **성공 베기에서만** 발행되고(피격 클립은 제외), **인터럽트(연계·미스)에서도 종료가 나온다**. ⚠ 지금은 **구독자가 없다** — 그래도 `swingActive` 플래그가 히트스톱 가드로 쓰이므로 발행 경로를 지우면 안 된다.
- **⚠ 칼은 손 뼈에 붙어 있다**(`Player_KiraGirl`: `hand.R/WeaponSocket_R`, 칼집 `hips/WeaponSocket_Waist`, docs/PlayerModelSwap). **납도 자세·Release에서는 `WeaponHolder`가 월드 자세를 덮어쓴다**(docs/WeaponSheathe — 칼은 칼집 안 `SheathedBladeSocket`, 칼집은 `WeaponSocket_WaistSheathed`, Release는 옛 프리팹에서 구운 표, `Tools/Weapon Sheathe/Bake Player_KiraGirl`). ⚠ Animator 계층 안에서 `SetParent`로 옮기지 않는다 — 부모만 남기고 `LateUpdate`에서 자세를 쓴다. 클립의 `root/add_weapon_r/l` 커브는 옛 리그 경로라 새 모델에서 바인딩되지 않는다. 에디터 툴(`WeaponBoneBaker`·`SlashPathAnalyzer`·키 세트 굽기)은 여전히 옛 프리팹·옛 뼈 이름으로 돈다.
- **막기·패리는 접촉 시각에 자세가 완성된다**(docs/InputVariety D4) — 방어 노드 키 베기는 임팩트를 노드 예정 시각에 맞추고(`KeySlashPlayback.AnchorTime`), 크로스페이드 = `clamp(접촉까지 남은 시간, guardBlendMin, guardBlendMax)`(기본 0.04 / 0.12초). 패리 변주에 반격 마크(`counterImpact`)가 있으면 반격 칼이 닿을 때까지 트레일을 켠다(막기는 트레일 없음 그대로).
- **칼날 트레일은 애니메이션 클립 이벤트가 켜고 끈다.** ⚠ **키 베기(§1-1)만 예외**다 — 이벤트가 없는 클립(MediumAttk1·2)이 있고 Start보다 뒤에 찍힌 이벤트는 준비 동작 동안 트레일을 안 켜므로, `HandleKeySlash`가 같은 메시지를 Animator 오브젝트에 보내 켜고 **그 베기의 마지막 임팩트(`KeySlashPlayback.Play.ImpactAt`)에서 끈다**(`Update`, 히트스톱 분기보다 앞). 임팩트 전에 끊기면 `RaiseSwingEnded`(인터럽트)가 끈다. 옛 설계: `docs/WeaponTrail/`
- **⚠ 트레일은 전투 중에만 켜진다** — ① 수신기(`HS_SwordTrailAnimationEvents`)의 `workWithoutAnimation`(애니메이션 없이 상시 켜기)은 **언제나 끈다**(켜 두면 게임 시작부터 계속 그린다 — `Player_KiraGirl` · `Enemy_Samurai_Male` · 튜토리얼 플레이어가 그랬다) ② 키 베기 트레일은 판정 대상이 있을 때만(`KeySlashInfo.Template != null` — 문서 넘기기 · 탐색 키 입력은 베기만) ③ 시체 칼은 `CorpseView.Start`가 끈다(시체엔 Animator가 없어 HS가 상시 켜기 수신기를 스스로 만든다). 남는 경로는 전투 클립의 애니메이션 이벤트뿐이다.

### 6-1. 합 — 노드마다 재생되는 클립 (DuelStandoff)
- **⚠ (docs/KeySlashCombat) 플레이어 쪽 합은 꺼졌다** — 입력이면 키 베기(§1-1)가, 무입력이면 Idle이 대신한다(`CharacterActionPlayer`가 `OnExchangeCue`를 구독하지 않는다). 아래는 **적 쪽 합**과 신호 규칙으로만 유효하다. 특별 처치 예약 중에는 적도 합을 받지 않는다.
- **노드 i마다 두 배우가 짧은 공방(합)을 한 번 주고받는다.** 데이터는 `Pattern.playerExchangeClips` / `enemyExchangeClips`(원소 i = 노드 i, 0 … 노드 수 − 2). **마지막 노드에는 합이 없다** — 그 자리는 결정타(`PlayerAttack`/`PlayerParry`, 적은 `EnemyAttack`)가 든다.
- **시작은 둘 중 먼저 오는 쪽이고 노드마다 정확히 한 번이다**(`PatternHandler.OnExchangeCue`, `ExchangeCueInfo`) — ① **입력**: 노드 i가 Good/Perfect인 순간 — 일찍 쳤으면 처음부터, **늦게 쳤으면 Impact까지 배속을 올려 따라잡아** 예정 시각에 시작했을 때와 같은 순간에 칼이 닿게 하고(Impact 뒤는 원래 박 배속), 못 따라잡으면 늦은 만큼 시작선을 자른다(`ExchangePlayback`, 테스트됨) ② **대체 재생**: 그 노드의 Good 창이 닫힐 때(`NodeTime + goodWindow`)까지 입력이 없으면, **지난 시간만큼 앞으로 감아** 예정 시각에 시작한 것과 같은 프레임에서. **Miss 입력은 '입력 없음'으로 친다** — 그래서 어느 노드든 합은 반드시 나온다.
  - **⚠ 타이머는 `PatternHandler` 하나다**(`ActivePattern.NextCueNode` 커서). `Update`에서 `ExpireOverduePatterns`보다 **먼저** 돌아 정체된 패턴도 만료 전에 남은 합을 다 낸다. 입력으로 노드 i를 내면 커서는 i + 1로 간다.
  - **⚠ 판정 이벤트(`OnNodeJudged`)와 섞지 않는다** — 섞으면 대체 재생이 체력(§11-12)을 깎거나 소비자마다 타이머를 하나씩 든다.
- **놓친 노드는 다른 클립을 재생한다 — 밀림 짝**(`ExchangeMissPair { player, enemy }`, 목록 = `ExchangeMissSet` 에셋). 세트는 **패턴 지정(`Pattern.exchangeMissSet`) → 없으면 공용(`PatternHandler.defaultExchangeMissSet`, 씬 값) → 둘 다 없으면 합 원소 i**.
  - **지금까지 나온 짝과 다른 짝을 고른다**(`MissPairPicker`, 테스트됨) — 세트마다 '이번 바퀴' 기록이 있고(공용 세트는 모든 패턴이 공유), 다 돌면 새 바퀴를 열되 직전 짝은 새 바퀴 첫 번째에서도 뺀다. 기록 범위는 곡 하나(`PatternHandler.BeginSong`).
  - **⚠ 고르는 곳은 `PatternHandler` 하나다** — 짝 번호와 세트를 페이로드에 싣고, 플레이어·적은 같은 짝의 자기 쪽만 꺼낸다(`ExchangeCueInfo.ResolveClip`). 각자 고르면 다른 짝을 재생한다.
- **합의 Impact는 정렬 앵커가 아니라 따라잡기 기준이다** — 안 찍으면 트림 끝, 라이브러리의 Impact가 합·밀림 칸에도 연결·동기화된다(`BeatClipAssign.UsesImpact`; 견제만 제외). 추가 칼질(다중 히트스톱)은 합에서 안 쓴다.
- **길이는 박이다**(`ClipAlignment.beats`, `BeatClip`) — 배속 = `max(1, 자연 길이 / (박 × 60/BPM))`, **1 미만 금지**. BPM은 `ChartPlayer.Play` → `PatternHandler.BeginSong(bpm)`이 신호에 싣는다. 박이 다 지나도 아무것도 안 한다 — 클립은 이어 재생되고 다음 합이나 결정타가 끊는다.
- **⚠ 결정타가 이미 시작한 배우에게 온 합 신호는 버린다** — 와인드업이 길면 결정타가 마지막 합 신호보다 먼저 시작할 수 있고, 합이 끊으면 칼이 임팩트에 안 닿는다. 결정타가 늘 이긴다.
- **플레이어**(`CharacterActionPlayer`): 첫 합은 새 액션(블렌드 인 · 스윙 발행), 둘째부터와 결정타는 **이어지는 시퀀스**(`PlaySlot(continuesSequence: true)`). ⚠ 그 경로가 건너뛰는 다섯(복귀 스케줄 · 레이어 블렌드 · `hitStopped` · 스윙 재발행 · 헤드 리셋) 중 하나라도 빠지면 증상이 다 다르다. **게이트는 `exchangeActive && hasPending`**이다 — 결정타가 남아 있는 동안 복귀를 막고, 결정타가 없으면(빈 슬롯·첫 미스 취소) 합의 트림 끝부터 일반 복귀가 주인이 된다.
  - 합은 정렬 대상이 아니다(`impactAuthored = 0`) — 정지 예산도 결정타 것만 센다. **그래도 거리 커브는 합 구간에서 구동된다**(§11-9의 결정타 이전 시계).
- **적**(`EnemyView.PlayExchange`): 예약하지 않고 `Phase`를 안 건드리며 `reactionUntil`로 로코모션을 막는다. ⚠ **아직 시작 안 한 견제 예약만 지운다** — 공격 예약은 지우면 적이 안 휘둘러 막을 것도, 실패 시 피격도 사라진다. 교전 상대 전원이 같은 원소를 재생한다.
  - **방어 패턴에서도 노드마다 반응한다** — 적이 노드마다 치고(속성 공격) 플레이어가 받아낸다(수비). ⚠ 방어 패턴의 적 동작은 **노드에 편성된 키의 막기 적 클립**이 먼저다(docs/DefenseNodeAttack, `KeySlashSet.GuardEnemyClip`) — 중간 노드는 그것이 없을 때만 적 합 칸, 결정타(임팩트 정렬)는 그것이 없을 때만 `EnemyAttack`. 와인드업이 첫 노드보다 길면 합이 안 나온다 — 굽기 툴이 경고한다. 상호 공격(§11-10)도 같은 규칙.
  - **견제는 합이 있으면 첫 노드를 묻는다**(§11-4) — 앵커가 임팩트에서 첫 노드로 옮겨진다.
- **노드 합 이펙트**: `EffectTiming.NodeHit`(enum 끝) — 합 신호에서 `PatternEffectDirector.Fire`로 바로 발사한다. `NodeIndex` −1 = 모든 합 노드. 조건은 `Always`만. 대체 재생에서도 뜬다.
- **저작**: 클립은 `Pattern Studio › 박 라이브러리`이 라이브러리로 모은다(§6-2). `Pattern Studio › 3 동작`의 `합 [노드 i]` 칸(노드 수 − 1칸 고정) · 적 보조 `Exchange` · 미리보기 BPM/노드 간격 · `빈 칸 채우기`(무작위).
- 상세: `docs/DuelStandoff/` · 가이드: `docs/!Guides/Guide_CharacterActionTrim.md` §2-1

### 6-2. 박 클립 라이브러리 (BeatClip)
- **`Pattern Studio › 박 라이브러리`이 클립마다 몇 박인지 모은다** — `BeatClipLibrary`(`Assets/04. Datas/BeatClips/`) 하나에 트림 · 자연 박 · 지정 박 · **속성(공격/수비 플래그 — 둘 다 가능, `BeatClipRole` 명시 정수)**. 지정 박은 **최대 박(배속 ≥ 1)으로 클램프**되고 박 단위는 **0.25(16분음표)** 하나다(가장 촘촘한 채보 격자에 맞춤). **곡 검사**가 이 박이 배속 1로 떨어지는 곡을 센다.
- **계산은 `Pattern/Core/BeatClip` 하나다**(테스트됨) — 런타임과 툴이 같은 함수를 부른다.
- **배정은 속성으로 거른다**(`BeatClipAssign.RoleFor(slot, attacker)`) — 공격 패턴: 플레이어 합 = 공격 · 적 합 = 수비 / 방어 패턴: 반대 / 밀림 짝 플레이어 = 수비 · 적 = 공격 / 견제 = 공격. **패턴의 `ClipAlignment`에는 속성 필드가 없다** — 슬롯이 곧 속성이다. `빈 칸 채우기`는 **무작위**(채운 칸은 안 덮는다, 한 번 안에서 중복 없음).
- **⚠ 패턴은 값을 복사하되 라이브러리와 연결된 채로 남는다**(`ClipAlignment.libraryEntryId` = `BeatClipEntry.id`, 절대 안 바뀌는 GUID). 라이브러리를 고치면 연결된 **모든 패턴·밀림 세트**가 따라 바뀌고(`BeatClipSync`, 클립 · 트림 · 저작 배속만 — 박은 슬롯 것) 콘솔에 로그가 찍힌다. **런타임은 라이브러리를 모른다** — 연결과 동기화는 에디터 전용이다.
  - **⚠ Start/Impact/End는 클립마다 Beat Clip Tool의 마크 편집에서 한 번 찍는다** — `Pattern Action Editor`는 그 데이터를 골라(모든 슬롯, 정렬 슬롯은 속성으로 거르지 않는다) 슬롯에 넣는다. 정렬 슬롯·연타 타격은 Impact까지 연결·동기화되고(`BeatClipAssign.UsesImpact`), 합·밀림·견제는 Impact를 비운다. 액션 에디터에서 다듬어 Apply해도 라이브러리 원소에 쓰여 퍼진다. `패턴에서 마크 채우기`가 기존 패턴의 마크로 라이브러리를 채우고 값이 같은 슬롯을 연결한다.
  - **⚠ 어긋남은 저장하지 않고 매번 다시 계산한다** — 원소 삭제·에셋 저장 실패·반영 전 끊김이면 컴파일마다 경고 · 툴 배너 · 액션 에디터 표시가 고칠 때까지 남는다.
  - ⚠ 런타임 어셈블리는 에디터를 참조할 수 없어 `BeatClipLibrary.EditorChanged`(정적 이벤트)가 그 이음매다. 툴이 코드로 고친 경로는 `OnValidate`를 안 거쳐 `BeatClipSync.Notify`를 직접 부른다.
- 가이드: `docs/!Guides/Guide_BeatClipTool.md`

### 6-3. 손 집기 (HandGrab, docs/HandGrab)
- **컷신 대역 · 연출 배우 전용**(`Kira_OfficeActor` · `Kira_CutsceneDouble/Model`). ⚠ 전투 플레이어 프리팹에는 붙이지 않는다 — `CharacterActionPlayer`와 Animator 주인이 겹친다. 탐색 중 집는 장면도 대역 + Timeline 컷으로 만든다.
- **유일 관리 지점은 `HandGrabRig`**(Animator 오브젝트) — 양팔 · 손가락 열 개 Two Bone IK · 시선 Aim 셋 · 허리 숙임 Aim의 **무게와 목표만** 움직인다. 제약 구성은 `Tools/Hand Grab/Setup Rig On Selected`(`HandGrabSetup`)가 만든다(멱등, Aim 축은 뼈의 지금 자세에서 고른다 — 이 VRM은 뼈마다 앞 축이 다르다).
- **쥐는 물체는 `IGrabbable`**(기본 구현 `GrabPoint`) — `Reference`(`MoveTo` · `PutDown` 기준 자세) · `AttachRoot` · 손마다 **접촉점 `HandContact`**(손바닥 자리 + 손가락 다섯의 **끝마디 관절** 자리) · 접촉점 없는 손가락의 쥐기 포즈(`Grip`/`Pinch`/`Flat`) · `OnGrabbed`/`PutBack`/`Drop`. `HandGrabRig`는 이 인터페이스만 안다.
  - **손이 닿는 자리는 물체가 정한다** — 손바닥 자리에 손바닥 가운데(손목→가운데 첫마디 60%, 실측)가 오게 손목 목표를 역산하고, **손가락 Two Bone IK**(첫마디 → 가운데 → 끝마디, 힌트 = 가운데 마디 + 손등 쪽 3cm)가 끝마디를 손가락 자리로 보낸다. 무게 = 쥐기 × 팔 무게.
  - ⚠ **손바닥 자세는 모델과 무관한 규약**(`forward` = 손가락, `up` = 손등)이고 뼈 회전 변환은 **손가락 뼈로 실측한 축**으로 한다 — 뼈 축을 가정하면 손이 90° 돌아간다(docs/TutorialScenario K-5).
  - ⚠ **손가락 자리는 손가락 뿌리보다 앞**(손가락 방향)에, 손바닥 쪽으로 굽혀 닿는 곳에 둔다 — 뿌리 뒤 · 손바닥 안쪽에 두면 IK가 손가락을 손등 쪽으로 꺾는다. 손가락 사슬 길이 약 6cm.
- **Timeline으로만 구동한다** — 트랙 `HandGrabTrack`(바인딩 = `HandGrabRig`) + 마커 `HandGrabMarker`(동작 Reach/Grab/MoveTo/Release/LookAt/LookAway · 손 · 대상 `ExposedReference<Transform>` · 시간 · 숙임 · 놓는 법). `HandGrabRig`가 `INotificationReceiver`로 받는다. Signal은 인자를 못 실어 안 쓴다. ⚠ 마커는 지나갈 때만 발동한다 — 에디터 스크럽으로 손 상태를 되감지 않는다.
- **양손**: 먼저 `Grab`한 손이 주인(물체를 손 뼈 밑으로 붙인다), 다른 손은 물체 위 자기 자세를 매 프레임 따라간다. `MoveTo`는 주인 손이 받는다. ⚠ 주인 손의 IK 목표는 쥐는 순간 **고정**한다 — 손에 붙은 물체의 자세를 따라가면 IK 오차만큼 끌려간다.
- **놓는 법**: `PutDown`(지정 자세로 옮긴 뒤 원래 부모로) · `Drop`(닫힌 식 낙하 — 바닥 = 대역 발 높이, 그보다 높은 콜라이더 면이 있으면 그 면. 콜라이더 없는 데크를 뚫지 않게 발 아래는 안 본다) · `Hide`(끈다) · `Keep`(쥔 채 IK만 해제). ⚠ 쥔 물체가 밖에서 꺼지면(시퀀스 `SetActive`) **원래 부모로 돌려놓고** 손을 스스로 놓는다(다시 켜면 제자리). ⚠ Timeline을 `Stop` 후 처음부터 다시 재생해도 손 상태는 되감지 않는다 — 마커는 지나갈 때만 발동한다(재시작이 필요한 컷은 `Release` 마커로 끝낸다).
- **접촉점이 없는 손가락만** `LateUpdate`에서 쥐기 포즈 각도로 굽힌다(굽힘 축 = 마디 방향 × 손바닥, 각도표 `HandGrabRig.GripAngles`). Animator가 매 프레임 손가락을 다시 쓰므로 누적되지 않는다.
- 규칙(팩스 장면에서 배운 것): 팔 IK 회전 무게 1(0.7이면 쥔 물체가 `MoveTo` 자세에서 수 cm · 수십 ° 어긋난다 — 옛 0.7은 손 축을 가정하던 때의 완화책), 힌트는 몸 바깥 · 약간 앞, 숙이는 동안 시선 무게 0.5배, 숙임 1 = 척추 `maxLeanDegrees`(사무실 배우 50°), 모든 무게 시간 보간. **닿는 범위 ≈ 어깨에서 0.5m**(키라 팔 0.44m + 손바닥).
- **숙임 · 팔 무게는 마커 `duration`을 따른다**(`Reach`/`MoveTo`, 숙임은 SmoothStep) — `blendDuration`은 시선 · 놓기에만 쓴다.
- ⚠ **숙임은 척추 한 마디(`Spine`)만 꺾는다** — 깊게 숙이면 골반 · 다리가 서 있어 어색하다. 낮은 물건은 **몸을 낮추는 동작을 같은 Timeline의 Animation 트랙에 깔고** 숙임은 0.2 ~ 0.35로 둔다(팩스: 반쯤 웅크린 정지 자세 `Kira_HalfCrouch` — StandIdle과 CrouchIdle 근육값 55% 섞기, docs/FaxWalkPickup).
- **걸어와서 집기 = 같은 Timeline의 Animation 트랙**(배우 바인딩, `ApplySceneOffsets`) — 걷기는 루트 모션으로 옮기고, 뒤 클립은 클립 `position`에 도착 지점을 넣는다(Timeline은 클립 사이 루트 모션을 잇지 않아 안 넣으면 시작점으로 튄다). ⚠ IK 목표 커브가 없는 클립(생성한 정지 자세)과 섞이는 클립은 `applyFootIK`를 꺼야 한다 — 켜 두면 전환 중 두 발이 원점 쪽으로 끌려 뜬다.
- 가이드: `docs/!Guides/Guide_HandGrab.md`

### 6-4. 대화 배우 (DialogActor, docs/DialogActors)
- **일반 대사(`DialogUI`) 동안 말하는 사람이 몸짓을 한다** — `DialogActor`가 `DialogUI.LineStarted`를 듣고, 줄의 화자(`DialogData.name`)가 자기(`speaker`)면 제스처 하나(직전과 다른 것), 강조 줄(`emphasis`)이면 `emphasisGestures`, 남의 줄이면 대기. 대화가 끝나면(`LineStarted(null)`) 손을 뗀다.
- **Animator를 대화 동안만 빌린다** — 첫 줄에 원래 컨트롤러를 기억하고 공용 컨트롤러 `05. Animations/Animator/DialogActor.controller`(`Idle` · `GestureA` · `GestureB`, 제스처는 Exit Time 0.92로 Idle)의 런타임 오버라이드로 바꿨다가 되돌린다 — 대화 밖 동작은 그대로. 제스처는 A/B를 번갈아(재생 중인 상태의 클립을 갈면 튄다). ⚠ 오버라이드 키는 자리표시 클립 **이름**(`Idle` · `GestureA` · `GestureB`)이다.
- ⚠ **전투 적에는 붙이지 않는다**(Animator 주인 `EnemyView`) — 대화 전용 모델에만. 튜토리얼: `Garage/Actor_Ono`(이미 연출 배우, Expressive 세트 + 강조 FullBody) · `Garage/Actor_TalkGuard`(`Enemy_HannyaYakuza` 사본에서 전투 컴포넌트 · 칼을 뺀 대화 전용 경호원, ToughGuy 세트 중 작은 몸짓 5개 — 낙하 Timeline 직전 시퀀스 `SetActive 'TalkGuard' = False`로 끈다).
- 클립: `99. External Assets/Dialogue_Anims`(휴머노이드, Root Bake Into Pose — 제자리).

### 6-5. 눈 깜빡임 (VrmAutoBlink)
- **VRM `Blink` 표정을 민다**(키라 · 오가타 — 이 둘에 `blinkRenderer`를 채우면 VRM 런타임이 매 프레임 0으로 덮어 안 깜빡인다). **표정이 비어 있는 VRM은 `blinkRenderer`에 따로 구운 블렌드셰이프(`blinkShape`, 기본 `Blink`)를 민다** — 오노(`Ono.vrm`, Charakuru 산출물)는 표정 · 블렌드셰이프가 하나도 없고 눈이 텍스처에 그려져 있어, 머리 메시 사본 `06. Models/Ono/Ono_Head_Blink.asset`에 윗눈꺼풀 선을 아랫눈꺼풀 쪽으로 눌러 내리는 셰이프를 구워 튜토리얼의 오노 배우 둘(`Actor_Ono` · `Ono_Plea`)에 끼웠다. ⚠ VRM을 다시 가져오면 사본은 안 바뀐다 — 셰이프를 다시 구워야 한다(한 번 쓴 굽기 스크립트는 저장소에 없다 — 정면 카메라로 투영한 눈꺼풀 선 안의 정점을 그 선 쪽으로 누르고, 위 피부 16px를 따라 늘인다).

### 6-6. 대화 얼굴 — 표정 · 입 (DialogFace, docs/FaceExpression)
- **자기 줄이면 `DialogData.expression`의 표정을 짓고, 글자가 찍히는 동안 입을 움직인다.** 남의 줄에서는 입만 다물고 표정은 유지, 대화가 끝나면 무표정. `DialogUI.CurrentLine` · `IsVoicing`(「……」 같은 문장부호에서는 거짓)을 매 프레임 읽는다. 음성이 없어 발음과 맞추지 않는다.
- 표정 이름 → 감정 다섯의 세기는 `FaceExpressionTable`(`04. Datas/Dialog`) 하나 — 값의 원천은 `docs/ArtDirection/ArtDirection.md` §6-1. 표에 없는 이름은 무표정. ⚠ 같은 이름을 초상(`PortraitSet`)과 샷(`DialogShotSwitcher`)도 쓴다.
- 셰이프는 세 모델 공통 이름 `Face_Happy/Angry/Sad/Relaxed/Surprised`(눈 · 눈썹 · 입 합본) · `Mouth_Aa/Ih/Ou/Ee/Oh`. ⚠ **VRM 표정에 연결된 셰이프(키라 `EA_*`)는 직접 밀지 않는다** — VRM 런타임이 매 프레임 덮어쓴다.
- **굽기 두 단계**: `Tools/FaceShapes/face_shapes.py`(블렌더 백그라운드, VRM은 읽기만 → `Data/{이름}.bytes`) → 메뉴 `Tools/Face/Bake Face Shapes`(`FaceShapeBaker`: 정점 자리를 대조하고 `{모델}_Head_Face.asset`을 구워 열린 씬의 `DialogFace`에 끼운다). 윗니는 `Teeth`, 오가타 · 오노의 입안은 `MouthInner` 머티리얼 서브메시다(`07. Materials/Characters`).
- ⚠ 원본은 키라 = VRM, 오가타 = `Ogata_HeadJawWeighted`, 오노 = `Ono_Head_Blink`. **이 둘을 다시 구우면 얼굴도 다시 굽는다**(오가타 턱 메뉴는 씬의 머리 메시를 자기 사본으로 되돌린다 — 그 뒤 얼굴 메뉴를 누르면 다시 끼워진다).
- **얼굴 노멀은 공 모양이다**(`FaceShapeBaker.RoundNormals`, 2026-12-23 사용자 결정) — 머리 중심에서 뻗는 방향이라 코 · 볼 · 눈두덩 굴곡이 음영 얼룩을 안 만든다. 목은 원래 노멀로 이어지고, 원본 깜빡임 셰이프의 노멀 이동량은 얼굴에서 지운다. 볼 홍조가 계단으로 끊기는 것은 노멀이 아니라 화면 단색화라 거기서 얼굴을 뺀다(§12-1). ⚠ `EditorUtility.CopySerialized`는 바뀐 노멀을 안 옮긴다 — 따로 대입한다.
- 붙은 곳: `Tutorial`의 `Actor_Ono` · `Ono_Plea` · `Kira_PleaDouble`, `Explore_Tutorial`의 `Actor_Ogata` · `Kira_BarDouble`. 전투 플레이어 · 적에는 붙이지 않는다.
- **구운 머리 메시는 키라 전원이 쓴다**(`Player_KiraGirl.prefab` · `Kira_OfficeActor` · `Kira_CutsceneDouble`, 재질 `Material_head` + `Teeth`) — 컷신 · 대화 · 게임에서 얼굴 음영이 같아야 한다. 새 키라 대역도 이 메시로 바꾼다.
