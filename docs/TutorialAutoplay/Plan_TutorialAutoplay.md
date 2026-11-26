# Plan — 튜토리얼 오토플레이 (2026-11-26)

근거: `Research_TutorialAutoplay.md`. 범위: 에디터 디버그 전용, 시퀀스가 도는 씬(튜토리얼)에서만.

## 1. 구성
- **`SequenceRunner`에 에디터 전용 스위치 둘**(인스펙터 `Debug Autoplay (Editor Only)`, 기본 둘 다 켬):
  - `debugAutoCombat` — 전투 자동.
  - `debugAutoInput` — 그 외 입력 자동(+ `debugAutoInputDelay` 0.6초: 기다리기 시작한 뒤 이만큼 있다 누른다 — 화면이 한 번 보이게).
  - 공개 읽기 `AutoCombat` · `AutoInput` — 빌드에서는 언제나 `false`.
- **전투**: `PatternDrillStep`이 들어갈 때 `AutoCombat`이면 `PatternHandler.DebugSetAutoPlay(true)`(에디터 전용 새 메서드 — 마스터 · 오토 둘 다 켬, 이전 값을 돌려준다), 나갈 때 이전 값으로 되돌린다 → 드릴 사이 · 컷신 중에는 원래 값. 회피(`DodgeDirector`)는 이미 같은 스위치를 따른다.
- **입력**: `WaitInputStep`이 `AutoInput`이면 지연 뒤 스스로 통과한다.
  - `Node`: **진짜 키 입력 경로로 누른다** — `PatternHandler.DebugPressKey(index)`(에디터 전용 새 메서드 → `HandleKey(index, ignoreGuards: true)`). `anyNode`면 키 5(인덱스 4). `requiredCount`만큼 0.15초 간격.
  - `Dodge` · `Interact` · `Move`: 입력 이벤트 흉내 없이 개수만 채운다(지금 튜토리얼엔 없다 — 막히지 않게만).
- `DialogStep`(대사 넘기기)은 **안 한다** — 지금 튜토리얼에 대사 스텝이 없다. 생기면 같은 스위치로 붙인다.

## 2. 단계
- [x] Step 1: `SequenceRunner` 스위치 · 지연 · 공개 읽기(에디터 전용).
- [x] Step 2: `PatternHandler.DebugSetAutoPlay` · `DebugPressKey`(에디터 전용), `PatternDrillStep` 켜고 되돌리기.
- [x] Step 3: `WaitInputStep` 자동 통과(Node는 진짜 키 경로) · `UnlockStep` 오토면 기록 안 함.
- [x] Step 4: 문서 — SequenceSystem `CLAUDE.md` §15 · UI `CLAUDE.md` §8(디버그 입력) 한 줄씩.
- [x] Step 5: QA — 손 안 대고 사무실 → 낙하 → 드릴 전부 → 끝까지 도는지, 스위치 하나씩 끄면 그쪽만 사람 입력을 기다리는지, 드릴 밖에서 오토가 꺼져 있는지.

- **결정(2026-11-26): 오토로 끝났을 때는 기록하지 않는다** — `UnlockStep`이 러너의 오토 스위치가 하나라도 켜져 있으면 플래그를 세우지 않고 로그만 남긴다(에디터 전용 판단, 빌드는 언제나 기록).

## 검증 (2026-11-26, 메인 — 사용자 지시로 QA 에이전트 대신 직접 플레이)
- 둘 다 켬: 손 안 대고 사무실 → 낙하 → 드릴 전부 → `Explore_Stage1` 전환까지 약 131초. 로그 `[UnlockStep] 오토플레이 중이라 'tutorial_done'을(를) 기록하지 않습니다`, 플래그 미기록 확인.
- 입력 자동만 끔: 문서 찢기 대기(스텝 11)에서 50초 넘게 멈춰 사람 입력을 기다림.
- 콘솔: 게임 쪽 에러 0(기존 경고만).

