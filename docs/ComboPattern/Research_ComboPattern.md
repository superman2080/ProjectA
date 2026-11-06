# Research — 콤보 애니메이션 → 패턴 자동 생성 (ComboPattern)

## 요구
- 가져온 애니메이션 중 **콤보 동작**을 자동으로 찾는다. 범위(사용자 결정): **둘 다**
  - **연속 클립 묶음** — 한 콤보가 여러 클립으로 나뉜 것(`Attack_Combo_01_01~05_Anim`, `02_01~04`, `03_01~04`, `Air_Attack_05_In/Loop/Out` 등).
  - **다단 클립** — 한 클립 안에 칼질이 여러 번(`SlashCombo`, `Flurry_Slashes` 등. Slash Path Tool의 `SlashMulti` 라벨).
- 찾은 콤보를 **패턴 데이터(`Pattern` 에셋)** 로 만든다.
- 재생(사용자 결정): **패턴 노드별 클립** — 그 패턴을 칠 때는 키 베기 대신 콤보의 해당 구간이 재생된다. 런타임 수정이 필요하다.

## 지금의 키 베기 경로 (docs/KeySlashCombat · CLAUDE.md §1-1)
- 키 입력 → `PatternHandler`가 `OnKeySlash(KeySlashInfo)` 발행. 페이로드에 **`Template`(판정 대상 패턴)·`NodePosition`(판정한 노드)·`Kind`(정타/변칙타/헛손질/연타)·`PointIndex`·`PressCount`** 가 이미 있다(`Pattern/KeySlashInfo.cs`).
- 변주 선택은 `KeySlashSet.Resolve(key, pressCount)` 하나 — 그런데 **부르는 곳이 넷**이다:
  | 위치 | 용도 |
  |---|---|
  | `CharacterActionPlayer.HandleKeySlash` (1613행) | 플레이어 베기 클립 |
  | `EnemyDirector.PlayKeyReaction` (2355행) | 적 맞는 동작(`HitClipOf`) |
  | `EnemyDirector.LastNodeVariant` / `LastNodeHitClip` (2382·2390행) | 마지막 노드로 처치될 때 사망 클립 |
  | `EnemyDirector.ResolveDeathSet` (2686행) | 절단 각도(변주 `bladePlanes`) |
- `EnemyDirector`는 마지막 적중 키를 `Reservation.lastKey`/`lastKeyPress`로 들고 있다가 완료 시점에 `Resolve`를 **다시** 부른다(442·2335행). 같은 입력에서 같은 변주가 나오는 것은 "같은 함수 + 같은 인자"라서다.
- 재생 구간·배속은 `KeySlashPlayback.Resolve(alignment, info, …)` — `ClipAlignment`(Start/Impact/End/beats)만 있으면 된다. 마지막 노드는 임팩트를 `Deadline + ImpactOffset`에 맞춘다.
- `KeySlashSet.Variant` = 플레이어 `clip`(ClipAlignment) + `enemyClip` + `bladePlanes` + `definitionCuts`. 적 클립이 비면 세트의 `defaultEnemyClip`(Block_Break), 면이 비면 패턴의 `BladePlane` → 적 정의의 기본 절단 세트로 폴백한다.

## Pattern 에셋 (`Pattern/Pattern.cs`)
- `patternDatas`(키 인덱스 0~8 나열, 같은 키 반복 허용) · `attacker` · 클립 슬롯들 · `engageOffsets` · `isMash` 등. `MinNodeCount = 2`.
- 노드별 클립 저장소가 **없다**. `playerExchangeClips`(합, 노드별)가 비슷해 보이지만 플레이어 합은 꺼져 있고(`CharacterActionPlayer`가 `OnExchangeCue`를 안 듣는다), 의미가 "노드 사이 공방"이라 다르다.
- 템플릿 폴더 `Assets/04. Datas/Patterns/Templates`(40개, 이름 관례 `Pattern(0, 4, 8)` — 0 기반 인덱스). 굽기 툴은 `FindAssets("t:Pattern", [TemplateFolder])`로 찾는데 **하위 폴더도 포함**된다 → `Templates/Combos/`에 두면 기존 툴이 그대로 쓴다.

## 이미 있는 재료 (docs/SlashPathAnalyzer)
- `SlashPathAnalyzer.Analyze(clip)` — 런타임 경로 샘플링, 칼질(스윙)별 키·임팩트·구간(`StartTime`/`EndTime`), 무기 본 자동 굽기, 골반 이동량.
- 라벨 `SlashMulti` = 다단 클립 후보.
- FBX 복제 시 `.meta` userData에 원본 표식을 남겨 중복을 막는 방식 — 콤보 패턴의 중복 생성 방지에도 같은 방식을 쓸 수 있다.
- 클립 이름의 방향 표기·기존 마크는 정답이 아니다(사용자 확인) — 콤보 판정도 이름을 **후보 선별**에만 쓴다.

## 연속 클립이 같은 콤보인지 — 이름 말고 무엇으로
- 같은 콤보의 이어지는 조각이면 **앞 클립의 끝 포즈 ≈ 다음 클립의 시작 포즈**다(그래야 이어 재생해도 안 튄다).
- 휴머노이드라 리그와 무관하게 비교할 수 있다: 주요 본(골반·척추·팔·손)의 로컬 회전 차이 평균(°). 샘플링은 Slash Path와 같은 런타임 경로.
- 이름은 후보만 정한다: 끝의 숫자/`In·Loop·Out`을 뗀 접두가 같은 클립을 번호 순으로. 포즈가 안 이어지면 그 자리에서 묶음을 끊는다.

## 제약 · 위험
- 런타임 수정은 **변주 선택을 한 곳으로 모으는 것**으로 끝나야 한다 — 네 곳이 각자 "패턴 노드 클립이 있나"를 보면 하나만 빠져도 애니메이션과 절단 각도가 다른 변주를 쓴다(KeySlashSet이 `Resolve` 하나로 고르는 이유와 같다).
- 변칙타(다른 키)에 콤보 클립을 쓰면 "편성된 키가 아니면 맞는다"(§1-1 방어)와 그림이 어긋난다 — 정타에서만 콤보 구간이 나와야 한다.
- 다단 클립을 노드로 쪼개면 한 클립의 구간 여러 개가 된다 — 노드마다 Start/Impact/End가 다르다(`ClipAlignment` 하나씩).
- 콤보 노드의 절단면(`bladePlanes`)은 이번 자동화로 안 생긴다 — 폴백(패턴 평면 → 적 기본 절단)으로 처치는 된다.
- 다른 시스템(굽기 툴의 `Pattern Chart Tool`, `Pattern Action Editor`)은 새 필드를 몰라도 동작해야 한다(비면 예전 경로).
