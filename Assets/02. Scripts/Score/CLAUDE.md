# Score — 점수·콤보 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 12. 점수 · 콤보 (ScoreCombo)
- **⚠ (docs/KeySlashCombat) `ScoreDirector`는 `OnNodeJudged`(키 일치 여부) + `OnMashHit`(Scored) + `OnKeySlash`(헛손질)를 듣는다** — `OnJudged`는 안 듣는다. 변칙타는 `offKeyWeight`(0.4)배이고 **콤보는 정타만 잇는다**. SSS에 `offKey == 0`이 붙는다.
- **`ScoreDirector`**: 채점의 유일 관리 지점. `PatternHandler`·`ChartPlayer`의 기존 이벤트만 구독하는 순수 소비자 — **`PatternHandler`를 채점 때문에 고치지 않는다**(§7의 관심사 분리). 순수 계산은 `Score/Core/ScoreMath`(asmdef·테스트됨)에 있고, `JudgementResult`를 **모른다**(Assembly-CSharp 타입이라 asmdef가 참조할 수 없다 — 이미 세어진 개수만 받는다).
- **⚠ 놓친 노트는 이벤트로 오지 않는다.** `OnNodeJudged`는 **친 노트**(정타·변칙타)에서만 나고 헛손질·`SkipMissedNodes`로 넘어간 노드·무입력은 판정 이벤트를 안 낸다. 그래서 셈법은 **패턴이 끝날 때의 뺄셈** 하나다: `노드 수 − 그 패턴에서 센 노트 수`(`ScoreMath.MissedNotes`).
- **⚠ `OnFocusRingMissedArrival`을 채점에 쓰면 안 된다.** 링 수축 완료는 **`ExpectedTime` 정각**에 나는데 판정 창은 `goodWindow`만큼 더 열려 있다 — **늦은 쪽 Perfect/Good이 전부 이 이벤트를 먼저 발행**한다.
- **콤보를 끊는 것은 셋이다** — 변칙타(`OnNodeJudged.KeyMatched = false`) · 헛손질(`OnKeySlash`, 판정 대상이 있을 때만) · 놓친 노트(완료 때 뺄셈). `OnJudgeTargetFirstMiss`는 안 쓴다.
- **점수는 정규화형이다** — 만점을 세 풀(노트 70% · 패턴 20% · 콤보 10%)로 나눈다. **⚠ 콤보를 노트 점수에 곱하지 않는다** — 곱하면 곡 후반이 몇 배 비싸진다. 콤보 풀의 분모가 `N(N+1)/2`(= 풀콤보일 때의 값)라 **만점이 정확히 풀콤보에서 나온다.**
- **⚠ 달성도는 비중 합으로 나눈다.** `0.7f + 0.2f + 0.1f`는 `0.99999994f`라 그대로 쓰면 **퍼펙트인데 최고 등급이 영영 안 나온다.** 분자·분모가 같은 식이라 셋이 전부 1일 때 정확히 `1f`가 된다.
- **만점은 곡이 소유한다**(`SongChart.maxScore`, 0 이하면 디렉터 기본값).
- **⚠ 등급은 절대 점수가 아니라 달성 비율로 가른다** — `D/C/B/A/S/SS/SSS`, 문턱 `0.60/0.77/0.85/0.90/0.95`(이상). **만점 값을 바꿔도 등급은 안 바뀐다** — 곡별 만점은 화면에 뜨는 숫자만 정한다.
- **⚠ `SSS`는 비율이 아니라 '사실'이다** — 반올림 오차를 피해 **정수 비교의 논리곱**으로 정한다(Miss 0 · Good 0 · 실패 패턴 0 · 최대콤보 == 총 노트 · `offKey == 0`).
- **콤보 단계는 3단계**(문턱 10/30/60)이고 **점수와 무관하다**(섞으면 문턱 근처에서 점수가 계단식으로 튄다). **문턱 배열 길이가 곧 단계 수**다. `OnComboTierChanged`는 **단계가 바뀔 때만** 발행한다.
- **화면 연출은 URP Volume 하나다**(`ComboPostFxView`) — 씬의 `ComboPostFxVolume`(priority 10 > `Global Volume` 0)에 붉은 `Vignette` + 약한 `ChromaticAberration`을 얹고 **`weight`만 민다**. **연출 추가 = 프로파일에 오버라이드 한 줄**.
  - **⚠ 프로파일을 코드가 수정하지 않는다.** `sharedProfile`을 건드리면 에디터에서 에셋에 그대로 저장된다.
  - **⚠ 기존 `Global Volume`을 안 건드린다.** `OnDisable`에서 반드시 weight를 0으로 되돌린다(안 그러면 화면이 붉게 굳는다).
  - **⚠ 올라갈 때는 감쇠, 끊길 때는 즉시 0** — 감쇠로 사라지면 끊겼다는 사실이 안 보인다.
  - **⚠ 색수차는 약해야 한다** — 타이밍 단서가 포커스 링의 **크기**(§4)라, 세게 걸면 링 가장자리가 번져 판정을 방해한다.
- **콤보가 앰비언트 강도를 민다**(`EffectManager.SetIntensity`).
- **⚠ 잔여 삽입본은 채점되지 않는다**(§11-12 — `IsRetry`로 들어온다). 그 엔트리의 성적은 **첫 시도로 확정된다**.
  - **⚠ 콤보는 갈라진다 — 표시는 다시 쌓이고 점수는 안 쌓인다.** 콤보 풀 분모가 `N(N+1)/2`로 고정이라 더하면 달성도가 1을 넘는다. `Combo`/`OnComboChanged`(HUD·포스트FX 표시값)는 오르고 `comboSum`·판정 개수·`successPatterns`는 안 오른다.
  - **⚠ `MaxCombo`도 안 올린다** — `IsPerfect()`의 `MaxCombo == totalNotes`가 쓰는 값이라 **부풀면 SSS가 영영 안 나온다.**
  - **⚠ 취소된 패턴(§16)은 놓친 노트로 세지 않는다** — 입력 기회가 없었다.
  - **⚠ 최종 확정은 한 번뿐이다**(`finalized`) — 완곡 신호가 곡 종료와 마무리 실루엣 종료 두 곳에서 올 수 있다.
- **⚠ `GameSession.LastResult`는 아직 읽는 쪽이 없다** — 결과 화면이 붙을 진입점이다(§7-6). 오토플레이(§8)가 같은 파이프라인을 타므로 **디버그로 만점이 나온다** — 기록 저장이 붙을 때 막아야 한다.
- 상세: `docs/ScoreCombo/`
