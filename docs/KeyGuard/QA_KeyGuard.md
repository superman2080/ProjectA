# QA_KeyGuard

검증일 2026-11-13 · 대상 `docs/KeyGuard/Plan_KeyGuard.md` · 코드·씬·에셋 수정 없음.

**검증 환경과 한계**
- Unity 에디터(6000.3.11f1) 연결됨. 편집 모드 `RunCommand`로 `Resolve` 전수 검사, 플레이 모드에서 `CharacterActionPlayer.PlayKeySlash`(테스트 벤치 진입점)를 직접 호출해 애니메이터·트레일을 프레임 단위로 측정했다.
- 열린 씬이 **`KeySlashTest.unity`(저장 안 된 변경 있음)**라 씬을 바꾸지 않았다(전환하면 사용자 변경을 버리거나 저장해야 한다). 그래서 **`BattleScene` 채보 플레이(적 반응·사망·`PlayerParry` 승계)는 실행하지 못했다** — 그 항목은 정적 분석으로만 확인했고 아래 표에 "미실행(정적 확인)"으로 적었다.
- 판정 창 값은 이번 검증과 무관하다(판정 파이프라인을 거치지 않고 `KeySlashInfo`를 직접 만들어 넣었다). 플레이 중 리컴파일 없음. 플레이 중 바꾼 직렬화 값 없음, 씬 저장 안 함.
- 유닛테스트(`*/Tests/`)는 이번 변경 범위(`KeySlashSet`·`EnemyDirector`·`CharacterActionPlayer`)를 덮는 것이 없어 돌리지 않았다.

## Plan 대조
| Step | 상태 | 근거(파일:줄) |
|---|---|---|
| 1 데이터 | 완료 | `KeySlashSet.cs` `Slot.guardVariants`(79), `defaultGuardClip`·`DefaultGuardVariant`(88~103), `Resolve(key,press,guard)`(128), `EditorGuardVariants`(172), `EnsureSlots` null 보정(191) |
| 1-1 에셋 배선 | 완료 | `KeySlashSet.asset:265` — BlockIdle, start 0 / dur 1.1 / impact 0 / speed 1 / beats 1. 런타임 조회값 동일 |
| 2 선택 | 완료 | `KeySlashSet.cs` `Resolve(in KeySlashInfo)` 콤보 → 방어 → 베기(144~161), `IsGuard`(110) |
| 3 플레이어 | **불일치(결과)** | 코드는 `CharacterActionPlayer.cs:1784`에서 트레일 메시지를 건너뛰지만, **BlockIdle 클립 자체의 애니메이션 이벤트가 트레일을 켠다** → BUG-1 |
| 4 적 | 완료 | `EnemyDirector.cs:2394~2403` — 방어면 `variant.enemyClip`만, 없으면 return(`keyReactionNode` 안 씀) |
| 5 사망·절단 격리 | 완료 | `EnemyDirector.cs:2427`(`LastNodeVariant`), `:2747`(`ResolveDeathSet`) |
| 6 툴 | 완료(정적) | `KeySlashToolWindow.cs:170`(토글), `:219`(기본 방어 동작), `:327`("막히는 적 공격"), `:345/353/361`(절단·굽기 숨김), `:240`(Summary). 창을 열어 조작하지는 않았다 |
| 7 문서 | 완료 | `CLAUDE.md:163`, `docs/!Guides/Guide_KeySlashSet.md:75` |
| 범위 밖 변경 | 없음 | 위 4개 런타임/툴 파일 diff는 Plan 항목만 담고 있다 |

## 테스트 케이스
| ID | 분류 | 전제 조건 | 절차 | 기대 결과 | 결과 |
|---|---|---|---|---|---|
| TC-01 | 정상 | 편집 모드, 씬 KeySlashSet 에셋 | 방어 패턴 2종(`PatternBlock(1, 4)`·`(3, 4, 5)`) × 노드 전부 × 키 1~9 × 정타/변칙타/헛손질 × pressCount 0~2로 `Resolve(info)` | 전부 기본 방어 변주(BlockIdle, 적 클립 없음), `IsGuard` true (D2·D3) | Pass (실패 0건) |
| TC-02 | 회귀 | 동일 | 공격 패턴 전부 6561조합에서 `Resolve(info)`를 기존 규칙(콤보 정타 → 콤보, 아니면 `Resolve(key,press)`)과 비교 | 완전 일치, `IsGuard` false | Pass (불일치 0건) |
| TC-03 | 경계 | 동일 | `Template = null` 헛손질 | `IsGuard` false, 베기 반환 | Pass |
| TC-04 | 정상 | 플레이 모드 `KeySlashTest`, `PatternBlock(1, 4)` | 정타·변칙타·헛손질 각각 `PlayKeySlash` 후 60ms에 애니메이터 클립 확인 | Attack Layer = `BlockIdle` | Pass (3/3, `L1:BlockIdle(1.00)`) |
| TC-05 | 정상 | TC-04와 같음 | 방어 입력 후 0.8초간 `HS_SwordMeshTrail.IsEmitting` 샘플 | 한 번도 안 켜짐 (D7) | **Fail** — 3/3 켜짐 → BUG-1 |
| TC-06 | 회귀 | 같은 플레이 세션, `Pattern(0, 4, 8)` | 정타 `PlayKeySlash` | 베기 클립(`Attack_Combo_01_03_Anim`) 재생, 트레일 켜짐 | Pass |
| TC-07 | 정상 | — | `PlayKeyReaction` 정적 추적: 방어 + 적 클립 없는 변주 | `hitClip == null` → return, `keyReactionNode` 미기록 → 그 노드 적 합 유지 (D4) | 미실행(정적 확인 Pass) |
| TC-08 | 정상 | — | 방어 + 적 클립 있는 방어 변주 | `ResolveEnemy`로 적 임팩트 = 막기 임팩트 정렬 | 미실행 — 에셋에 방어 변주가 0개(`guardVariants` 합 0)라 데이터 자체가 없음 |
| TC-09 | 회귀 | — | 방어 처치 엔트리 완료 경로(`EnemyDirector.cs:2545`) | `LastNodeVariant` null → `r.template.EnemyDeath` (D5) | 미실행(정적 확인 Pass). 참고: 두 방어 패턴 모두 `EnemyDeath`가 비어 있어 실제로는 사망 클립 없이 절단만 난다 |
| TC-10 | 회귀 | — | 방어 처치 절단 세트 선택 | 키 변주 평면 대신 패턴 `BladePlane` | 미실행(정적 확인 Pass) |
| TC-11 | 정상 | — | 방어 패턴 마지막 노드 | `PlayerParry` 결정타가 이긴다 — `HandleKeySlash`가 `finalStarted`면 버리고, 먼저 들어온 막기는 결정타 `PlaySlot`이 끊는다 (D6) | 미실행(정적 확인). 두 방어 패턴 모두 `PlayerParry` 배선됨. BattleScene 플레이로 확인 필요 |
| TC-12 | 실패 | — | F4 변칙타가 방어 패턴에서 임팩트 피격으로 끊기는지 | 기존 경로 그대로 | 미실행 — 판정 코드 변경 없음(diff 확인) |

## 버그
### BUG-1: 방어 패턴의 막기(BlockIdle)에서 칼날 트레일이 켜진다
- 심각도: Minor(연출 어긋남) — Plan D7("확정") 위반
- 재현율: 3/3회(정타·변칙타·헛손질 각 1회), 추가 타임라인 측정 1/1회
- 환경: `KeySlashTest.unity` 플레이 모드, 씬 `CharacterActionPlayer`(`Char_School_Katana_FullBody-Magica cloth2`), `KeySlashSet.asset`, 패턴 `PatternBlock(1, 4)`, BPM 120, 디버그 입력 미사용(직접 호출)
- 재현 스텝:
  1. `KeySlashTest` 씬에서 플레이 진입. 트레일(`HS_SwordMeshTrail`)이 꺼져 있는지 확인.
  2. `CharacterActionPlayer.PlayKeySlash(new KeySlashInfo(4, 0, KeySlashKind.Matched, PatternBlock(1, 4), 0, false, Time.time + 3, 120))` 호출.
  3. 이후 2초간 `HS_SwordMeshTrail.IsEmitting`을 50ms 간격으로 기록.
- 기대 결과: 트레일이 한 번도 켜지지 않는다 (Plan D7, CLAUDE.md §1-1 방어 동작 "막기는 트레일을 안 켠다").
- 실제 결과: 입력 후 약 0.14초~0.33초 동안 `IsEmitting = true`, 0.36초부터 꺼짐. 애니메이터 Attack Layer는 `BlockIdle`.
- 증거: 콘솔 `[KGQA2] 0.14:ON … 0.30:ON 0.36:off …`, `[KGQA] guard-matched/offkey/whiff trailEmittedWithin0.8s=True`. 클립 이벤트: `Assets/05. Animations/Actions/Block/BlockIdle.anim:41439~41452` — `t=0 StartSwordTrail`, `t=0.4288 StopSwordTrail`.
- 추정 원인(확인함): CLAUDE.md §6 "칼날 트레일은 애니메이션 클립 이벤트가 켜고 끈다". 구현은 코드 경로(`SendTrailMessage("StartSwordTrail")`)만 막았고, BlockIdle에 박힌 클립 이벤트는 그대로 `HS_SwordTrailAnimationEvents.StartSwordTrail`을 부른다. 그 경로는 `keySlashTrailOn`을 거치지 않으므로 다음 입력이 0.43 클립초 전에 끊으면 `StopSwordTrail` 이벤트도 지나치지 않아 트레일이 남을 여지도 있다(이 잔류는 재현하지 않았다 — 추측). 참고: BlockIdle은 다른 패턴 6개·BeatClipLibrary에서도 쓰이므로 이벤트를 지우는 쪽은 그 사용처 영향을 같이 봐야 한다.

## 의견(근거 없는 기대 · 현재 데이터로는 발생 안 함)
- `IsGuard`는 "방어 패턴인가"만 본다. 기본 방어 동작이 비어 베기로 폴백하거나, 방어 패턴에 `comboVariants`가 있으면 **베기가 트레일 없이** 나가고 적은 `defaultEnemyClip` 폴백 없이 적 합을 유지한다. 지금 에셋은 기본 방어 동작이 배선돼 있고 방어 콤보가 없어 발생하지 않는다.

## 재검증 — BUG-1 (2026-11-13)
수정 내용: `CharacterActionPlayer.HandleKeySlash`가 방어 입력이면 `animator.fireEvents = false`로 끄고 `StopSwordTrail`을 보낸 뒤 return한다. `PlaySlot`이 매번 `fireEvents = true`로 되켜고, `OnDisable`에서도 되돌린다. BlockIdle.anim은 손대지 않았다.
환경: `KeySlashTest.unity` 플레이 모드(씬 저장 안 함, 플레이 중 리컴파일 없음), `PatternBlock(1, 4)` / `Pattern(0, 4, 8)`, BPM 120. `PlayKeySlash`를 직접 불렀고 매 에디터 업데이트마다 `HS_SwordMeshTrail.IsEmitting`과 `Animator.fireEvents`를 기록했다.

| ID | 절차 | 기대 결과 | 측정 | 결과 |
|---|---|---|---|---|
| RT-1 | 트레일이 꺼진 상태에서 막기 입력, 0.8초 관찰 | 트레일이 켜진 프레임 0 | onFrames=0, fireEvents=False | Pass |
| RT-2 | RT-1 직후 공격 패턴 베기 | 트레일이 켜지고 fireEvents가 True로 돌아온다 | 입력 프레임부터 켜짐(onFrames=69), fireEvents=True | Pass |
| RT-3 | 베기로 트레일이 켜진 프레임에 막기로 끊음 | 그 프레임에 바로 꺼지고 이후로도 안 켜진다 | 막기 직후 emitting=False, 20ms 이후 켜진 프레임 0 | Pass (주석 참고) |
| RT-4 | RT-3 뒤 다시 베기 | 정상 복귀 | onFrames=72, fireEvents=True | Pass |

- RT-3 주석: 이번에 끊은 베기의 트레일은 코드 경로(`keySlashTrailOn`)로 켜진 것이다. 클립 이벤트만으로 켜진 트레일을 따로 만들지는 못했다. 대신 수정본은 막기에서 `StopSwordTrail`을 직접 보내므로 어느 경로로 켜졌든 같은 메시지로 꺼진다. RT-1(BlockIdle의 t=0 이벤트 차단)과 합치면 이벤트 경로도 막힌 것으로 본다.
- 관찰: 막기가 끝나고 다음 `PlaySlot`이 오기 전까지는 `fireEvents = false`가 유지된다. 지금 프로젝트 클립의 이벤트는 트레일 둘뿐이라 영향이 없다(수정 담당이 확인한 내용이며 QA가 다시 세지는 않았다).
- BUG-1: **수정 확인** (TC-05 → Pass).
