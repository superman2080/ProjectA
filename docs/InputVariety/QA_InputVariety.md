[대외비] 외부 배포 금지

# QA_InputVariety (패리)

- 대상: `docs/InputVariety/Plan_InputVariety.md`
- 환경: Unity 6000.3.11f1, 에디터 연결 정상. 플레이는 `BattleScene`(창 0.05 / 0.10), 채보 `BattleBGM_Rhythm_NoBreak_Lv5`.
- 키 세트 에셋 상태: `parryVariants` 9키 전부 0개, `defaultParryVariant` 비어 있음 → 패리 변주 없는 폴백(막기 + 반격 대미지) 상태에서 검증했다.
- 플레이 중 리컴파일 없음. 코드·씬·에셋 수정 없음(BattleScene·Tutorial 저장 안 함). 입력 드라이버는 에디터 eval(임시 폴더)로만 돌렸다.
- 하네스 주의: BattleScene은 `debugAutoPerfect`가 직렬화로 켜져 있다(확인함). 플레이 중 런타임으로 끄고 내 입력 스크립트를 썼다. 오토플레이가 켜진 채로는 기습 회피(DodgeDirector)도 자동 처리되므로, 끈 실행에서는 PlayerHealth를 비활성화하고 `PLAYER_HIT` 이벤트로만 피격을 봤다.

## Plan 대조
| Step | 상태 | 근거 |
|---|---|---|
| 1 페이로드·술어 | 완료 | `KeySlashInfo.cs` NodeTime·Perfect, `PatternHandler.cs:735,760-764,779-786`(채우기만), `KeySlashSet.IsParry` |
| 2 패리 변주 데이터 | 완료 | `KeySlashSet.cs` `parryVariants`·`defaultParryVariant`·`Pick`·`ResolveParry`·`EnsureSlots`. 패리 변주는 `PressCount` 순환 |
| 3 접촉 시각 정렬+블렌딩 | 완료(실측은 BUG-1 확인 필요) | `ImpactAnchor.cs`, `KeySlashPlayback.AnchorTime`, `CharacterActionPlayer.cs` guardBlendMin/Max. 유닛 5개 통과 |
| 4 적 공격 예정 출발 | 완료 | `EnemyDirector.TickGuardAttacks`, `HandleExchangeCue` 건너뜀 |
| 5 반응·반격 대미지 | 완료 | `PlayParryReaction`, `parryDamage`, `SpendHealth` 바닥, `EnemyView.Resolve(parriedHit)` |
| 6 연출 | 완료(미배선 부분은 미확인) | `SfxTrigger.Parry=7`·`EffectTiming.Parry`(끝에 추가), `HitStopDirector` 패리 정지 둘 |
| 7 저작 툴 | 부분 확인 | 코드 존재 확인(`KeySlashToolWindow`, `StudioChecks`). 에디터 창 조작은 미실행 → 확인 필요 |
| 8 문서·검증 | 완료 | CLAUDE.md §1-1·§11-12 패리 줄 확인. Guide_KeySlashSet 패리 절은 미확인 |

범위 밖 변경: 없음. (`bash.exe.stackdump`·`docs/EnemyTiers/`는 QA 변경이 아님.)

## 테스트 케이스
| ID | 분류 | 절차 | 기대 | 결과 |
|---|---|---|---|---|
| TC-01 | 단위 | `unity command run_tests --mode editor` | 전부 통과 | Pass (354/354, ImpactAnchor 5개 포함) |
| TC-02 | 회귀 | 회귀 기록(§8) 기준 `base1`과 diff | 판정 결과 불변 | 부분 Pass — BUG-2 참조 (1~818줄 동일, 819~846줄 이후 차이는 처치/잔여 삽입) |
| TC-03 | 정상 | 패리 없이 전부 정타(공격 엔트리 e0~e9 등) | 원콤, 체력 정확히 0 | Pass (예: e0 8→6→4→2→0 처치) |
| TC-04 | 경계 | 방어 e10 노드0 일찍 Perfect(−0.027), 노드1·마지막 Perfect | 접촉 시각 = 노드 예정 시각 | Pass(분석값): `impactAt - expect` 0.0000~0.0067. 애니메이터 실측은 BUG-1 |
| TC-05 | 경계 | 늦은 Good(+0.084) 방어 노드 | 막기, 패리·반격 대미지 없음 | Pass: `parry=False`, owed 8 유지, 피격 없음 |
| TC-06 | 실패 | 방어 노드 변칙타(Perfect+다른 키) | 패리 아님, 막기 흐트러짐 → 임팩트에 피격 | Pass: `parry=False`, 마지막 노드 무입력과 함께 86.124 `PLAYER_HIT` 한 번 |
| TC-07 | 정상 | 무입력 방어 노드에서 적 칼 | 노드 예정 시각에 임팩트 | Pass: e31 노드0·1·2 적 임팩트 diff 0.000 (입력이 늦거나 변칙타여도) |
| TC-08 | 경계 | 변칙타 1 + 패리 다수 → 잔여 삽입 | 잔여 없음 | Pass: e10 패리3(4→2→1→1), e11 노드0 변칙타(바닥 1 유지)·노드1 정타 → 0 처치, 잔여 없음 |
| TC-09 | 경계 | 패리로 넘친 대미지 + 처치 엔트리 마지막 노드 놓침 | 안 죽음(바닥 1) | Pass: e45 패리 2회(6→4→2), e46 노드0 2→1, 마지막 무입력 → `Carry 1/6`, 잔여 1노트 삽입 후 처치 |
| TC-10 | 정상 | 패리 변주 비어 있음 | 조용히 막기 폴백 + 반격 대미지만 | Pass: 콘솔 에러·예외 0, 막기 클립(Block_GetHit_Left 등)으로 나가고 `HEALTH Hit` 발생 |
| TC-11 | 정상 | 오토플레이(직렬화로 켜진 `debugAutoPerfect`) | 패리를 친다 | Pass: 1차 실행에서 `parry=True` 확인(e10 노드0~2) |
| TC-12 | 경계 | 튜토리얼 씬(창 0.10/0.25) 블렌딩·패리 | 깨지지 않음 | 확인 필요 (미실행 — 씬 전환 시 저장 안 된 Tutorial을 건드릴 위험을 피하려 BattleScene 중심으로 진행) |
| TC-13 | 정상 | 정예 사슬 + Good 막기 → 결정타 | 결정타 나감 | 확인 필요 (BattleScene 채보에 정예 사슬 없음. 코드상 `OnJudgeTargetFirstMiss`는 Good 정타에서 안 나므로 `ChainAllMatched` 조건 불변 — 정적 확인만) |
| TC-14 | 정상 | 패리 변주를 실제로 채운 상태(반격 마크 · 트레일 · 정지 둘) | 반격 프레임에 적 클립 임팩트 | 확인 필요 (현재 에셋엔 변주 없음) |
| TC-15 | 정상 | SFX/불꽃 큐 배선 | 미배선이면 무음·무효과 | 부분: 에러 없음. 실제 발사는 확인 필요 |
| TC-16 | 정상 | 마지막 노드 패리 → 적이 튕겨나며 맞기 | 적만 반응, 플레이어는 `PlayerParry` | 확인 필요 (코드 경로만 확인, 시각 확인 못 함) |

## 버그 / 관찰

### BUG-1: 막기·패리 클립의 임팩트 프레임이 애니메이터 실측에서 노드 예정 시각보다 늦게 옴 (확인 필요)
- 심각도: Minor (측정 방식 한계로 확정 못 함)
- 재현율: 6/6 패리 노드 (가정: 측정 방식이 맞다면)
- 환경: BattleScene, 채보 Lv5, e10(히트스톱 켬)·e32·e45(히트스톱 꺼 둠), 오토플레이 끔
- 재현 스텝: 1. 패리 가능한 방어 노드를 정시 Perfect로 친다. 2. `OnKeySlash`에서 `KeySlashPlayback.Resolve(...).ImpactAt`을 로그한다(= 노드 시각과 일치, diff 0.000~0.007). 3. 매 프레임 플레이어 공격 레이어의 상태 시각(`normalizedTime*length`)이 클립 `ImpactTime`을 넘는 시각을 보간한다.
- 기대: 임팩트 프레임이 노드 예정 시각에 온다(Plan D3·D4).
- 실제: 실측 교차 시각이 +0.066(e10 노드0, 히트스톱 켬), +0.235(e10 노드1), +0.094/+0.110(e32), +0.096/+0.108(e45, 히트스톱 꺼도 발생).
- 증거: `play_log` 의 `IMPACT player-guard` 줄. 코드: `CharacterActionPlayer.cs` HandleKeySlash guard 분기.
- 추정 원인: 추측 — `CrossFadeInFixedTime` 전이 중 Next 상태 시각 측정이 부정확하거나, 배속 1.5/2.0 클립의 `length` 환산 오차일 수 있다. 측정 자체가 틀렸을 가능성이 커서 눈으로 확인 필요(프레임 단위 녹화).

### BUG-2: 패리가 없어도 "잔여 패턴이 처치 엔트리 마지막 노드를 놓치면 처치" 동작이 바뀜 (Plan 서술과 불일치)
- 심각도: Minor (의도된 변화로 Plan §6에 일부 기재, 단 D7·제약 확인의 "기존 동작 불변" 서술과 충돌)
- 재현율: 1/1 (회귀 기록 819줄 이후)
- 환경: BattleScene, 채보 Lv5, 회귀 기록(스크립트 입력, label `inputvariety_after`)
- 재현 스텝: 1. `SessionState "JudgeRegression.Label"`에 label을 넣고 플레이. 2. 곡 종료 후 `docs/NodeKindRefactor/Regression/BattleBGM_Rhythm_NoBreak_Lv5_inputvariety_after.txt`를 `..._base1.txt`와 diff.
- 기대: 판정 결과가 하나도 안 바뀐다(Plan Step 1).
- 실제: 1~818줄 동일. 819줄에서, 기준은 첫 retry(4)가 실패(ok=False)한 뒤 잔여 없이 다음 엔트리로 갔지만, 이번엔 retry(4)가 한 번 더 삽입됐다. 이후 입력 순서 어긋남으로 총 867줄(기준 846). 판정(Perfect/Good/변칙타) 값 자체는 같은 입력에서 같다.
- 증거: 위 두 파일 diff. 코드: `EnemyDirector.SpendHealth`의 `floor`(`lastNode && killOnSuccess ? 0 : 1`).
- 추정 원인: 확인한 경위 — 잔여 패턴이 남은 체력보다 큰 노트 수(예: 체력 2, 4노트)이면, 기준은 앞 노드에서 체력 0이 돼 마지막 노드를 놓쳐도 처치였고 이제 바닥 1이라 처치 안 됨. 방향성은 Plan 의도(바닥 1)와 같으나 "패리 없으면 기존 동작 불변" 문구는 거짓이다. 설계 문서 정정 또는 결정 필요. 회귀 기준 파일도 갱신 필요.

### 관찰 (버그 아님 / 의견)
- 의견: 패리로 체력이 바닥 1까지 내려가면 뒤따르는 공격 노드(마지막 제외)의 정타가 체력 바에 아무 변화를 안 준다(e11 노드0, e46 노드1). 의도라면 문제 없음.
- 하네스 한계: 적 공격 임팩트 실측은 패리 직후 클립이 교체된 경우(e10 노드2, e45 노드1) 교차 판정이 엉뚱한 값(−9, −8.5)을 냈다. 무시한 값.
- 적 공격 임팩트 실측(정상 케이스)은 노드 시각과 diff 0.000으로 일치(e10 노드1, e31 노드0·1·2).
- 기존 경고(ClipAlignment, 연타 클립 없음, Convex Mesh)는 이번 변경과 무관. 에러 0건.

## 확인하지 못한 것
- 튜토리얼 씬 플레이(TC-12), 정예 사슬 결정타(TC-13), 패리 변주가 채워진 상태(TC-14), SFX/불꽃/히트스톱의 실제 발사 시각, 마지막 노드 패리의 적 반응 시각 확인, 저작 툴 창 조작.

## 정리
- Tutorial 씬은 저장되지 않은 상태로 열려 있었고, 플레이 전 메모리 상태를 임시 폴더에 복사해 둔 뒤 BattleScene으로 전환했다. 종료 후 Tutorial을 디스크 버전으로 다시 열었다(저장되지 않은 메모리 변경은 복사본에만 있음).
- 추가된 산출물: `docs/NodeKindRefactor/Regression/BattleBGM_Rhythm_NoBreak_Lv5_inputvariety_after.txt`.
