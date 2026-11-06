# Plan — 키 베기를 Start부터 재생 (KeySlashStartPlayback)

근거: `Research_KeySlashStartPlayback.md`

## 목표

- 마지막 노드가 아닌 키 베기는 **저작한 Start부터 End까지** 재생한다. 임팩트 앞의 준비 동작(4번 키 두 번째의 회전 등)이 보인다.
- 적 맞는 동작은 **플레이어 칼이 닿는 순간에 적 Impact가 오도록 시작을 늦춘다.** 지금처럼 같은 배수로 빨라진다.
- 배속 규칙(창 = `min(박, 다음 노트까지)` 안에 끝나도록 올림, 상한 없음)은 그대로다. 그래서 임팩트는 언제나 다음 노트 전에 온다.

## 결정

- **D1. 일반 노드는 `from = trimStart`다.** `preRoll` 인자를 없앤다. Start가 비어 있으면(0) 클립 처음부터다 — `ClipAlignment`의 기존 의미 그대로다.
- **D2. 마지막 노드(앵커 경로)는 바꾸지 않는다.** 절단 순간이 정렬 앵커라 못 옮기고, Start부터 맞추면 x3 안팎으로 빨라져 회전이 감긴 것처럼 보인다. 지금처럼 역산한 시작점이 Start보다 앞이면 Start에서 출발한다.
  >>> 마지막 노드도 Start부터 보이게 할지(배속을 크게 올려서) 정해 주세요. 기본안은 "안 바꿈"입니다.
- **D3. 적 반응은 늦춰서 시작한다.** `ResolveEnemy`가 `delay`(지금부터 몇 초 뒤에 적 클립을 시작할지)를 함께 돌려준다.
  - `delay = max((ImpactAt − now) − (적Impact − 적Start) / 적배속, 0)`.
  - `delay`가 0이면 지금처럼 `skip`만큼 건너뛰고 바로 재생한다(적 Impact까지가 더 길 때).
- **D4. 늦춘 적 반응은 `EnemyView`가 하나 들고 있다가 시각이 되면 재생한다.** 새 예약은 이전 것을 덮는다(키 베기는 한 번에 하나).
  - 기다리는 동안 `reactionUntil`을 걸어 배회·로코모션이 끼어들지 않게 한다(지금 반응과 같은 노브).
  - **`Resolve`·`MarkDying`·`ResetState`에서 지운다.** 안 지우면 죽는 적이 맞는 동작을 하거나 다음 대여가 물려받는다.
- **D5. 다음 키 입력이 오면 시작 전인 적 반응을 지운다.** 헛손질도 포함한다. 새 입력이 플레이어 베기를 끊으므로 그 칼은 안 닿는다. 새 입력이 적중이면 D4가 새 반응으로 덮는다.
- **D6. `KeySlashSet.preRoll` 필드를 지운다.** 쓰는 곳이 없어진다. 에셋에 남은 값은 Unity가 다음 저장 때 버린다. 연타의 `CharacterActionPlayer.mashPreRoll`은 그대로다.
- **D7. 트레일 예외 처리(`HandleKeySlash`의 `StartSwordTrail` 전송)는 남긴다.** MediumAttk1·2에 이벤트가 없고, 이벤트가 Start보다 뒤에 찍힌 클립(4번 키 첫 번째 0.38초 등)은 준비 동작 동안 트레일이 없다. 클립 이벤트와 겹쳐도 `StartTrail`이 이미 켜져 있으면 반환한다.
  >>> 트레일을 클립 이벤트 위치(저작값)대로만 켜고 싶으면 알려 주세요. 그러면 코드 전송을 지우고 MediumAttk1·2에 이벤트를 추가합니다.

## 단계

- [x] **Step 1. `KeySlashPlayback` 계산 변경**
  - `Resolve`에서 `preRoll` 인자를 지운다. 비앵커 경로를 `from = trimStart`로 바꾼다.
  - `ResolveEnemy`에 `out float delay`를 더한다(D3). `skip`은 `delay > 0`이면 0이다.
  - 클래스·인자 주석을 새 규칙으로 고친다.
- [x] **Step 2. 적 반응 지연 재생 — `EnemyView`**
  - `PlayKeyReaction(clip, speed, skip, delay)`. `delay > 0`이면 대기 상태(클립·배속·시작 시각)로 두고 `reactionUntil`을 시작 시각 + 클립 길이까지 건다.
  - `Update`에서 시작 시각이 되면 기존 본문(가드 포함)으로 재생한다. 가드(`Phase.Dying`, 적 결정타 시작)는 재생 순간에 다시 본다.
  - `CancelPendingKeyReaction()`을 연다(D5). `Resolve`·`MarkDying`·`ResetState`에서 대기를 지운다(D4).
- [x] **Step 3. 호출부 갱신**
  - `EnemyDirector.PlayKeyReaction`: 새 `ResolveEnemy` 출력으로 교전 상대 전원에 `delay`를 넘긴다.
  - `EnemyDirector.HandleKeySlash`: 어떤 키 입력이든 들어오면 교전 상대 전원의 대기 반응을 먼저 지운다(D5). 그 뒤 기존 분기.
  - `CharacterActionPlayer.HandleKeySlash`: `preRoll` 인자 제거.
  - `KeySlashTestBench`: 같은 계산 + 대기 반응 지우기.
  - `KeySlashToolWindow` 배속 미리보기(:411): 시작점을 `pStart`로.
- [x] **Step 4. `KeySlashSet.preRoll` 제거**(D6). 필드·툴팁·`PreRoll` 게터.
- [x] **Step 5. 문서**
  - `CLAUDE.md` §1-1 "배속은 박이 정한다" 항목의 `preRoll` 문장을 "일반 노드는 Start부터, 적 반응은 늦춰서 시작"으로 바꾼다. §6의 트레일 예외 문장의 근거를 고친다.
  - `docs/!Guides/Guide_KeySlashSet.md`: Start = 재생 시작점(마지막 노드 제외)이라고 적는다.
- [x] **Step 6. 검증(에디터 실측)**
  - 결과: 적 클립이 있는 6개 변주 모두 Start에서 시작, 적−플레이어 임팩트 차 0~−12ms(프레임 8~11ms). 4번 키 두 번째는 0.82초 시작·칼 +304ms.
  - 결과: 4번 키 0.1초 뒤 1번 키 → 적 맞는 동작 안 나옴(D5).
  - 결과: `BattleScene` 오토플레이 40초, 키 베기 63회(마지막 노드 24회) — 게임 코드 에러 0.
  - `KeySlashTest` 씬, BPM 120: 4번 키 두 번째가 0.82초부터 재생되는지(Animator 상태 시각).
  - 적이 맞는 시각과 플레이어 `ImpactAt`의 차이가 한 프레임 이내인지(적 클립이 있는 변주 6개).
  - 빠르게 4 → 헛손질: 적이 맞지 않는지(D5).
  - `BattleScene` 오토플레이 한 곡: 에러 없음, 마지막 노드 절단·사망 정렬이 그대로인지(D2).
  - [x] 이후 `game-qa-tester`로 Plan 대조 QA(`QA_KeySlashStartPlayback.md`).
    - BUG-1(헛손질 취소가 앞선 반응의 잠금까지 지워 적이 마지막 프레임에 굳음) 수정: 대기를 걸기 전 `reactionUntil`을 보관했다가 취소 시 되돌린다. 단독 재현 재검증 — 취소 후 0.79초에 Idle 복귀(수정 전 2.5초 넘게 굳음).

## 범위 밖

- 연타 타격(`HandleMashHit`)의 재생 방식.
- 체력 바 표시 시각(`HitShowTime`) — 원래 키 베기 칼 시각과 연결돼 있지 않다.
- 클립별 트레일 이벤트 위치 수정(MediumAttk3의 `StopSwordTrail` 등).
