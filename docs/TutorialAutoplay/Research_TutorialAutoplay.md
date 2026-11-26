# Research — 튜토리얼 오토플레이 (2026-11-26)

요청: 튜토리얼을 디버그할 때 손을 안 대고 끝까지 돌게 한다. 스위치 둘 — **전투만 자동**, **그 외 입력(종이 찢기 · 테이프 누르기 등) 자동**. 기본은 **둘 다 켬**.

## 1. 지금 있는 자동 입력 — 전투
- `PatternHandler`의 에디터 전용 블록(`#if UNITY_EDITOR`, docs/DebugInput): `debugInputEnabled`(마스터) + `debugAutoPerfect`(오토플레이) — 켜면 판정 대상의 노드마다 `ExpectedTime`에 `DebugForceInput(Perfect)`. 연타는 마감 전까지 매 프레임 친다.
- `DebugAutoPerfect`(둘 다 켜졌는가)를 기습 회피(`DodgeDirector`)도 따른다 — 패턴 밖 판정도 한 스위치.
- 켜는 곳은 인스펙터(`PatternHandlerEditor`)뿐이다. 씬 직렬화 값이라 튜토리얼에서 켜 두면 그 씬의 모든 플레이가 오토가 된다 — 지금 `Tutorial` 씬은 꺼져 있다.

## 2. 튜토리얼에서 입력을 기다리는 곳
`Seq_Tutorial`(43스텝)에서 사람 입력을 기다리는 스텝:

| 스텝 | 기다리는 것 | 자동이 필요한 쪽 |
|---|---|---|
| `WaitInputStep` Node any ×2 | 문서 찢기(숫자키) · 워크맨 누르기(숫자키) | 입력 |
| `PatternDrillStep` ×N | 드릴 패턴(실패하면 다시) | 전투 |
| (`DialogStep`) | 대사 넘기기(`DialogUI` 버튼) — **지금 튜토리얼엔 없다** | — |

- `WaitInputStep`은 노드 입력을 `PatternHandler.OnNodeConnected`로 듣는다(가드를 통과한 키 입력마다 한 번). 그 밖의 종류(회피 · 이동 · 상호작용)는 `InputHandler` 이벤트/상태.
- 키 입력 경로는 `InputHandler.OnKeyPressed → PatternHandler.HandleKey`(private) 하나다 — 자동 입력도 이 경로를 타야 진짜 입력과 같은 부수 효과(`OnKeySlash` · `OnNodeConnected`)가 난다.

## 3. 스위치를 어디에 둘까
- 전투 · 입력 둘 다 **시퀀스가 기다리는 동안**만 의미가 있다 → 시퀀스 실행 주체 `SequenceRunner`(씬에 배선된 것은 `Tutorial`의 `Seq_Tutorial` 러너 하나, §15)에 두면 "튜토리얼에서만"이 저절로 된다. `BattleScene` 등 다른 씬의 전투는 영향이 없다.
- `SequenceRunnerEditor`는 `DrawPropertiesExcluding(…, "bindings")`라 새 직렬화 필드가 인스펙터에 그대로 그려진다.
- 새 필드를 추가하면 기존 씬 오브젝트는 필드 초기값을 받는다 → 기본 켬이 그대로 적용된다.

## 4. 주의
- 오토가 튜토리얼을 끝까지 돌면 마지막 `UnlockStep`이 `Progress.Flag.tutorial_done`을 기록한다(QA · 프로파일링 때 반복된 문제). 디버그 기본 켬이면 에디터에서 튜토리얼을 열 때마다 기록된다.
- 빌드에 섞이면 안 된다 → 에디터 전용(`#if UNITY_EDITOR`), 빌드에서는 언제나 꺼짐.
