# Plan — 판정과 무관하게 재생되는 콤보 (ComboAlwaysPlay)

근거: `Research_ComboAlwaysPlay.md`

## 결정

### D1. 패턴 단위로 켠다 — `Pattern.comboPlaysAlways`(bool, 기본 꺼짐)
- 켜면 그 콤보는 **정타·변칙타·무입력 어느 경우든 노드마다 콤보 변주가 나간다.**
- 꺼진 콤보는 지금 그대로다(변칙타 = 키의 일반 베기 = 막히는 그림, §1-1 방어). 기존 패턴 회귀 0.
- `HasCombo`가 아니면 의미가 없다 — `OnValidate`가 경고만 한다.

### D2. 변주 선택은 여전히 `KeySlashSet.Resolve(info)` 하나
- 조건: `Matched` **또는** (`comboPlaysAlways` && 변칙타·예정 시작). 플레이어 베기 · 적 맞는 동작 · 사망 클립 · 절단면 · 노드 임팩트 이펙트가 전부 이 한 줄을 따라온다.
- 변칙타도 콤보 변주의 절단면을 쓴다. 단 `comboAllCuts`(전부 정타일 때 한꺼번에 가르기)는 지금처럼 전부 정타일 때만이다.

### D3. 무입력이면 노드의 **예정 시각**에 시작한다 — 옛 합과 다른 점
- 노드 i의 클립은 **입력과 예정 시각 중 먼저 오는 쪽에서 한 번만** 시작한다.
  - 예정 시각보다 일찍 쳤다 → 입력 순간 시작(지금과 같다).
  - 예정 시각까지 입력이 없다 → 예정 시각에 시작한다. 이것을 "예정 시작"이라 부른다(= 그 노드를 정시에 친 것과 같은 재생).
  - 예정 시작 뒤에 늦게 쳤다 → **클립을 다시 틀지 않는다**(판정·점수·대미지는 그대로 들어간다).
- 옛 합은 창이 닫힐 때(+`goodWindow`) 감아서 틀었다. 그대로 가져오면 **마지막 노드의 와인드업이 사라진다**(창 끝 = `Deadline`, 임팩트까지 `ImpactOffset`뿐 — Research §3). 예정 시각에 틀면 감기·따라잡기(`ExchangePlayback`)가 필요 없고 모든 노드가 같은 규칙이다.
- 마지막 노드 예정 시작은 정타와 같은 정렬 경로(임팩트 = 절단 순간)를 탄다.

### D4. 타이머는 `PatternHandler`가 든다 — 새 이벤트 `OnComboNodeCue(KeySlashInfo)`
- 커서 `ActivePattern.NextComboNode`. 판정 대상이 `comboPlaysAlways`면 `Update`에서 `Time.time ≥ 노드 예정 시각`인 커서 노드마다 신호를 내고 커서를 민다. 입력으로 노드 p를 치면 `p ≥ 커서`일 때만 그 입력이 클립을 틀고 커서 = p + 1.
- 페이로드는 `KeySlashInfo` 그대로, `Kind = KeySlashKind.Scheduled`(enum 끝에 추가). 키 = 그 노드의 링 키. `Lands`는 false(대미지 없음).
- `OnKeySlash`에 섞지 않는다 — 점수(헛손질 판정)·적 반응 취소 등 기존 구독자가 전부 오해한다.
- `OnExchangeCue`도 재사용하지 않는다 — 범위(0…n−2)·시각(창 끝)·소비자(적 합·`NodeHit`)가 다 다르다.

### D5. 콤보 클립을 끊지 않을 입력은 `KeySlashInfo.Animates = false`
- 판정 대상이 `comboPlaysAlways`인 동안 **헛손질** · **이미 시작한 노드에 대한 늦은 입력**은 `Animates = false`로 낸다. 정하는 곳은 `PatternHandler` 하나.
- 소비자: 플레이어 베기(안 튼다) · 적 반응 취소(`CancelPendingKeyReactions` 안 한다) · 적 반응(안 튼다) · 노드 임팩트 이펙트 예약·취소(안 한다).
- **안 바뀌는 것**: 점수·콤보 끊김(`ScoreDirector`), `lastVariant`·`lastNodeLanded` 기록(사망 클립·절단 선택에 필요).

### D6. 예정 시작에서 적은 변주의 적 클립만 튼다
- 변주에 적 클립이 있으면 맞는 동작과 같은 식(`KeySlashPlayback.ResolveEnemy`)으로 튼다 — 물러나는 노드의 경계 자세 같은 짝 안무.
- 비어 있으면 아무것도 안 한다 — 세트 기본값(`Block_Break`)은 **맞았을 때만**이다.
- 마지막 노드: `lastVariant`만 적고 `lastNodeLanded`는 안 세운다(안 맞았다). 체력이 남으므로 처치는 안 되고 기존 리액션·잔여 경로를 탄다.
- 노드 임팩트 이펙트는 예정 시작에서 안 낸다(조건이 전부 적중 결과다).

### D7. 체력 바 — 콤보는 마지막 노드 임팩트에 한 번에 (명시화)
- 지금도 콤보는 합 원소가 없어 우연히 그렇게 보인다(Research §4). `HitShowTime`이 `HasCombo`면 곧장 임팩트를 돌려주게 해 **우연에 기대지 않게** 한다(모든 콤보, 플래그와 무관 — 지금 동작 유지).
- 논리 체력은 지금처럼 판정 순간에 깎는다(처치·잔여·실루엣 계약 유지).
- 적의 노드별 맞는 동작은 그대로 나간다(바만 모은다).

### D8. 손대지 않는 것
- 거리 커브·축 뒤집기(이미 입력과 무관하다). 변칙타·무입력이어도 관통한다 — 체력이 남아 잔여 패턴이 뒤따른다. 실패 시 관통을 막는 것은 이번 범위 밖.
- 판정·점수·대미지 수치.

## 단계
- [x] Step 1: `Pattern.comboPlaysAlways` 필드 + 게터 `ComboPlaysAlways` + `OnValidate` 경고(콤보 아님).
- [x] Step 2: `KeySlashKind.Scheduled`(끝에 추가) · `KeySlashInfo.Animates`(생성자 기본 true). `KeySlashSet.Resolve(info)` 조건을 D2로. `KeySlashPlayback.Resolve`의 정렬 조건을 `IsLastNode && (Lands || Scheduled)`로.
- [x] Step 3: `PatternHandler` — `ActivePattern.NextComboNode` 커서, `Update`의 예정 시작 신호(`EmitFallbackCues` 옆, 만료보다 먼저), `OnComboNodeCue` 이벤트, `JudgeInput`/헛손질의 `Animates` 결정(D5).
- [x] Step 4: `CharacterActionPlayer` — `HandleKeySlash`가 `!Animates`면 무시, `OnComboNodeCue` 구독 → 같은 재생 경로(`HandleKeySlash` 본문 재사용).
- [x] Step 5: `EnemyDirector` — `HandleKeySlash`의 취소·반응을 `Animates`로 가르고(기록은 유지), `OnComboNodeCue`에서 D6.
- [x] Step 6: `PatternEffectDirector.HandleKeySlash` — `!Animates`면 예약도 취소도 안 한다.
- [x] Step 7: `EnemyDirector.HitShowTime` — `HasCombo`면 임팩트(D7).
- [x] Step 8: `Pattern Studio › 3 동작` 콤보 노드 선택기에 `판정과 무관하게 재생` 토글.
- [x] Step 9: 검증 — `KeySlashPlayback`·`KeySlashSet`이 Assembly-CSharp라 `Pattern.Tests`(Core만 참조)에 못 넣어 에디터 eval로 확인했다(정타·예정 시작 모두 임팩트 10.0 = `Deadline + ImpactOffset`, 선택 표 8가지 기대대로). `KeySlashPlayback.Resolve`가 마지막 노드 `Scheduled`를 정타와 같은 자리(임팩트 = `Deadline + ImpactOffset`)에 정렬하는가.
- [x] Step 10: CLAUDE.md §1-1 콤보 항목 · `Guide_ComboPattern.md`에 한 단락.

## 알려진 한계
- 예정 시작 뒤의 늦은 정타는 노드 임팩트 이펙트가 안 나온다(클립을 다시 안 트니 칼 닿는 시각을 새로 못 잡는다).
  ⚠ 범위: 예정 시작은 예정 시각을 넘긴 첫 프레임에 나가므로 **판정 창의 늦은 쪽 절반 전체**(Perfect 포함)가 여기에 든다(QA OBS-1). 클립은 정시에 이미 나가 그림은 같다.
- 패턴 사이 공백에서 다음 콤보의 첫 노드 전에 친 헛손질도 판정 대상이 그 콤보면 애니메이션이 안 나간다.
