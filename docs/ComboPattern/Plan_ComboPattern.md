# Plan — 콤보 애니메이션 → 패턴 자동 생성 (ComboPattern)

근거: `Research_ComboPattern.md`

## 구조 한 줄
- **런타임**: `Pattern`에 노드별 변주 리스트(`comboVariants`)를 두고, 변주 선택을 `KeySlashSet.Resolve(KeySlashInfo)` **한 곳**으로 모은다 — 판정 대상 패턴에 그 노드의 콤보 변주가 있고 **정타**면 그것, 아니면 지금처럼 키의 변주.
- **툴**: Slash Path Tool에 `콤보` 탭 — 콤보 후보 찾기(연속 클립 묶음 + 다단 클립) → 표로 검토 → 골라서 `Pattern` 에셋 생성/갱신(`Templates/Combos/`).

## 런타임 규칙
- 콤보 변주는 **정타(`KeySlashKind.Matched`)에서만** 쓴다. 변칙타·헛손질은 그 키의 일반 베기(편성된 키가 아니면 막히는 그림 — §1-1 방어 규칙과 같은 결).
- `comboVariants`가 비면 예전 동작 그대로(기존 템플릿 40개 회귀 0). 길이가 노드 수와 다르면 `OnValidate` 경고 + 런타임은 있는 칸만 쓴다.
- 콤보 변주도 `KeySlashSet.Variant`다(플레이어 클립 · 적 클립 · 절단면) — 재생 구간·배속(`KeySlashPlayback`), 적 맞는 동작(`HitClipOf` — 비면 세트의 기본 클립), 마지막 노드 절단 각도·사망 클립이 **같은 코드로** 따라온다.
- `EnemyDirector`는 마지막 적중의 `lastKey`/`lastKeyPress` 대신 **그 입력에서 고른 변주 자체**(`lastVariant`)를 저장한다 — 완료 시점에 다시 고르면 페이로드(패턴·노드)가 없어 콤보 변주를 못 찾는다.

## 콤보 감지 규칙 (툴)
- **다단 클립**: Slash Path 분석에서 칼질 ≥ 2인 클립. 노드 = 칼질. 노드 i의 구간 = Start: 앞 칼질 끝(첫 노드는 0) / Impact: 칼질 i의 임팩트 / End: 다음 칼질 시작(마지막은 클립 끝). 키 = 칼질 i의 키.
- **연속 클립 묶음**:
  - 후보: 이름 끝의 번호·`In/Loop/Out`을 뗀 접두가 같은 클립들을 번호 순(`In < Loop < Out`)으로. **이름은 후보 선별에만** 쓴다.
  - 확정: 이웃한 두 클립의 **끝 포즈 ↔ 시작 포즈** 차이(주요 휴머노이드 본 로컬 회전 평균, °)가 `poseJoinLimit`(기본 15°) 이하일 때만 잇는다. 넘으면 그 자리에서 묶음을 끊는다(끊긴 조각이 2개 이상이면 각자 콤보).
  - 칼질 없는 조각(`Loop` 등 스윙 없음)은 노드가 되지 않는다 — 앞 노드 구간에 붙지 않고 빠진다(경고로 표시).
  - 노드 = 칼질이 있는 클립 하나. 구간 = 클립 전체(Start 0 · End 끝), Impact = 그 클립의 판정 임팩트, 추가 임팩트 = 그 클립의 앞선 칼질.
- 모든 노드의 키는 Slash Path 분석 결과다(같은 키 반복 허용 — `Pattern(1, 5, 1)`). 노드 2개 미만이면 콤보가 아니다(`Pattern.MinNodeCount`).

### 구현 중 실측으로 바뀐 것
- **이음은 앞 클립의 '끝'이 아니라 '칼질 직후'와 잰다.** 콤보 조각 클립은 끝에 제자리로 돌아가는 꼬리가 붙어 있어서 끝 포즈끼리는 34~68°로 다르고, 다음 조각의 시작 포즈는 앞 클립의 판정 임팩트 이후 어딘가(클립의 20~55% 지점)와 0~21°로 같다. 그래서 `ComboFinder.FindJoin`이 앞 클립의 임팩트~끝을 1/30초 간격으로 훑어 다음 조각 시작 포즈와 가장 가까운 시각을 찾는다.
- **그 시각이 앞 노드의 End(끊는 지점)다** — 콤보가 회수 동작 없이 이어진다. 마지막 노드만 클립 끝까지(마무리 동작).
- **포즈 이음 한계 15° → 25°** — 실측 이어지는 조각 0~22°(Attack_Combo_03_03→04 22°), 안 이어지는 조각 36°(Air_Attack_03→04).
- **칼질 없는 조각은 이음을 재기 전에 뺀다**(QA BUG-1) — 처음엔 노드 생성 때 빼서, `In → Loop → Out`이면 In의 End가 In→Loop 이음 지점인데 패턴에선 In 다음에 Out이 바로 나와 그 경계를 아무도 안 쟀다. 지금은 In→Out을 직접 잰다.
- **새 패턴 생성은 Undo에 올리지 않는다**(QA BUG-2) — `RegisterCreatedObjectUndo`는 메모리 오브젝트만 파기하고 디스크 파일을 남겨, 다시 생성하면 원본 표식을 못 찾아 중복이 생겼다. Undo는 갱신만 되돌린다.
- 포즈 탐침은 `SlashPathAnalyzer`가 아니라 `ComboFinder.PoseProbe`에 뒀다(콤보 전용).
- 실측 결과(`Actions/Attack`, 생성 없이): 묶음 — `Attack_Combo_01`(5조각) · `02` · `03` · `LightAttk1~4` · `MediumAttk1~3` · `StrongAttk1~2` · `Air_Attack_01~03` · `Air_Attack_05`(In/Loop/Out) · `Air_Attack_06`(Loop는 칼질 없어 제외). 다단 11개.

## 생성 규칙
- 위치 `Assets/04. Datas/Patterns/Templates/Combos/`(없으면 만든다) — 하위 폴더라 굽기 툴의 템플릿 탐색에 자동 포함.
- 이름 `Combo_{접두 또는 클립명} ({키 1 기반 나열})`, 예: `Combo_Attack_Combo_01 (1, 9, 6, 2)`.
- 필드: `patternDatas` = 노드 키(0 기반) · `attacker = Player` · `comboVariants` = 노드별 변주(플레이어 클립 + 마크, 적 클립·절단면은 비움) · 나머지 기본값.
- **중복 생성 금지**: 패턴 `.meta` userData에 원본 표식(`ComboSource:` + 클립 GUID 나열)을 남긴다. 같은 표식의 패턴이 있으면 새로 만들지 않고 **그 패턴의 `patternDatas`·`comboVariants`만 갱신**한다(다른 필드 — 손으로 넣은 적 클립·이펙트 큐 등 — 는 보존). 표에 `있음 → 경로` 표시.
- 콤보에 쓰인 클립에 라벨 `SlashCombo`를 단다(후보 검색용, 기존 `Slash*` 라벨 규칙과 같이 갈아 끼움).

## 단계
- [x] **Step 1: `Pattern.comboVariants`** — `List<KeySlashSet.Variant>` 필드 + `ComboVariantAt(int node)`(없거나 클립 미사용이면 null) + `HasCombo` + `OnValidate` 길이 경고. 툴팁에 "정타에서만 · 비면 KeySlashSet".
- [x] **Step 2: 변주 선택 한 곳** — `KeySlashSet.Resolve(in KeySlashInfo info)`: `info.Kind == Matched`이고 `info.Template?.ComboVariantAt(info.NodePosition)`이 있으면 그것, 아니면 `Resolve(info.PointIndex, info.PressCount)`. `CharacterActionPlayer.HandleKeySlash` · `EnemyDirector.PlayKeyReaction` · `KeySlashTestBench`가 이것을 부른다.
- [x] **Step 3: `EnemyDirector` 마지막 변주 저장** — `Reservation.lastVariant`(적중 입력에서 Step 2로 고른 것). `LastNodeVariant` · `LastNodeHitClip` · `ResolveDeathSet`이 그것을 읽는다. `lastKey`/`lastKeyPress`는 다른 사용처가 없으면 지운다(풀 반납·리셋 경로 함께).
- [x] **Step 4: 포즈 이음 측정** — `SlashPathAnalyzer.PoseAt(clip, time)`(주요 휴머노이드 본 로컬 회전 배열, 런타임 경로) + `PoseDistance(a, b)`(평균 각도).
- [x] **Step 5: 콤보 감지** — `ComboFinder`(에디터, 순수 로직은 함수로 분리): 이름 후보 묶기(접두·번호·In/Loop/Out 정렬) → 포즈 이음으로 확정·분할 → 다단 클립 → `ComboCandidate { 종류, 클립들, 노드(키·구간·임팩트·추가), 이음 각도들, 경고 }`.
- [x] **Step 6: 이름 묶기 · 노드 구간 테스트** — 접두 정렬(`_01 < _02 < _10`, `In < Loop < Out`, 번호 없음), 다단 클립 노드 구간 경계(첫 노드 Start 0, 마지막 End = 길이), 노드 2개 미만 거름. `Pattern.Tests`(순수 함수만).
- [x] **Step 7: Slash Path Tool `콤보` 탭** — 같은 폴더·설정을 쓴다. `콤보 찾기` → 표: 종류(묶음/다단) · 클립(들) · 키 나열 · 노드 수 · 이음 각도(최대) · 경고(이음 끊김·칼질 없는 조각·경계 방향 등) · 기존 패턴(있음 → 경로). 행 클릭 = 콤보를 처음부터 끝까지 이어 재생하는 프리뷰(노드 경계 표시). 체크 + `선택 생성/갱신`.
- [x] **Step 8: 생성/갱신** — 위 생성 규칙. Undo, 결과 로그(생성 N · 갱신 N · 경로). 생성 전에 클립의 무기 본 굽기·제자리 재생 상태를 확인해, 안 된 것이 있으면 한 번에 처리할지 묻는다(Slash Path 기존 경로 재사용).
- [x] **Step 9: 가이드 · CLAUDE.md** — `docs/!Guides/Guide_ComboPattern.md`, CLAUDE.md §1-1(콤보 변주 = 정타에서만, 선택은 `KeySlashSet.Resolve(KeySlashInfo)` 한 곳)·§3(Pattern 필드)에 한 줄씩.

## 하지 않는 것
- **채보 자동 배치** — 콤보의 칼질 간격(박)은 표에 참고로만 보여 준다. 엔트리 배치는 굽기 툴의 일이다.
- **콤보 노드 절단면 굽기** — 폴백으로 처치는 된다. 필요하면 다음에 Key Slash Tool의 굽기를 패턴 변주에도 쓰게 넓힌다.
- **적 클립 자동 배정** — 비우면 세트의 기본 맞는 동작(Block_Break)이 나온다.
- 기존 템플릿 수정 — 새 필드가 비면 회귀 0.

## 검증 (QA 기준)
- 유닛테스트(Step 6) 통과.
- 런타임: 콤보 패턴을 정타로 치면 노드마다 콤보 구간이 재생된다 / 변칙타면 그 키의 일반 베기 / 마지막 노드 처치 시 사망 클립·절단이 같은 변주에서 나온다 / `comboVariants` 빈 기존 패턴은 예전과 같다.
- 툴: `Attack_Combo_01~03` 묶음과 다단 클립이 후보로 나온다 / 이음 각도가 큰 곳에서 묶음이 끊긴다 / 같은 콤보를 두 번 생성해도 패턴이 하나다(갱신) / 갱신이 손으로 넣은 다른 필드를 보존한다.
- 프리뷰에서 콤보를 이어 재생해 이음이 튀지 않는지 눈으로 본다(이름·마크는 정답이 아니다 — 판정은 사람이).
