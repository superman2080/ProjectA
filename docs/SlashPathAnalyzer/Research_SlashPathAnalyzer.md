# Research — 검 경로 분석 · 임팩트 자동 추정 (SlashPathAnalyzer)

## 요구
1. 지정 폴더의 모든 애니메이션에서 **칼이 어느 방향으로 지나가는지** 판정한다 — 키패드 9방향(상·하·좌·우·대각 4·중앙).
2. **임팩트 시각이 어디쯤인지** 추정하고, 버튼 하나로 **적용**까지 한다.
3. 무기 본(`add_weapon_r`) 커브가 안 구워진 클립은 **자동으로 굽는다**.
4. 목표는 "다른 작업 중에 빠르게 적용" — 독립 툴보다 **기존 마크 편집 화면에서 한 번에 부를 수 있는 것**이 더 중요하다.

## 방향 규약 (이미 정해져 있다 — 새로 정하지 않는다)
`KeySlashSet` 헤더 · CLAUDE.md §1-1: **키패드 자리 = 칼이 끝나는 방향**.

| 키 | 칼 진행 방향(화면, 플레이어 등 뒤에서 봄) |
|---|---|
| 7 8 9 | 좌상 · 상 · 우상 |
| 4 5 6 | 좌 · **찌르기** · 우 |
| 1 2 3 | 좌하 · 하 · 우하 |

예: 1 = 우상 → 좌하, 9 = 좌하 → 우상. 카메라는 플레이어 후면 반구에 있으므로(§7-2) **플레이어 루트의 right/up 평면 = 화면 평면**으로 봐도 된다.

### 이름·기존 마크는 정답이 아니다
이름에 방향이 박힌 클립(`Swipe_9To1`, `..._Key=1/4/9`, `KeySlash9_Iai`, `Stab_5`)과 손으로 찍은 마크(`KeySlashSet` 변주·`BeatClipLibrary` 원소의 `ImpactTime`)가 있지만 **둘 다 틀렸을 수 있다**(사용자 확인). 검증 오라클로 쓰지 않는다 — 참고값으로만 표에 나란히 둔다.

정답을 확실히 아는 경우는 둘뿐이다:
- **합성 궤적** — 방향·중심선 통과 시각을 알고 만든 점열. 판정 로직이 Unity 없이 점열만 받으면(`Pattern.Core` asmdef, 기존 `BeatClip`·`DuelGap`처럼) 유닛테스트로 확정할 수 있다.
- **사람이 화면에서 보는 것** — 플레이어 뒤에서 본 칼끝 경로 그림과 임팩트 프레임 포즈. 실제 클립의 정답은 결국 이것이고, 툴이 그 확인을 1초 안에 끝나게 보여 줘야 한다.

정답 없이 쓸 수 있는 **물리 정합성 신호**도 있다 — 임팩트 프레임에서 칼끝이 빨라야 한다(느리면 엉뚱한 프레임), 진행 방향이 45° 경계에 붙어 있으면 키가 쉽게 뒤집힌다.

## 관련 기존 코드

### 무기 본 굽기 — `Character/Editor/WeaponBoneBaker.cs`
- 정적 API가 이미 UI와 분리돼 있다: `WeaponBoneBaker.Bake(prefab, reference, target, katana, sheath, fps, backup, gripTime)`. 스크립트에서 그대로 부를 수 있다.
- 원리: 정상 참조 클립에서 `hand_r⁻¹ · add_weapon_r` 그립을 역산 → 대상 클립의 손을 따라 `root/add_weapon_r` 커브를 기록. 되읽기 잔차·백업(`Clip/_Backup`)까지 한다.
- **굽혔는지 판정 함수는 없다.** 커브 경로 상수 `WeaponBoneBaker.PathWeaponR = "root/add_weapon_r"`가 있으므로 `AnimationUtility.GetCurveBindings`에 그 경로가 있는지 보면 된다(`RemoveWeaponCurves`가 같은 방식으로 찾는다).
- 정상 참조 클립: `Swipe_9To1`(Research_WeaponBoneBake 표의 r+l 정상군 중 현재 폴더에 남은 것). 칼 참조로 검집 꽂힌 클립(Run/Release/Idle)을 쓰면 안 된다는 경고가 이미 있다.
- 기본값: 칼 굽기 on, 검집 `SheathMode.Waist`, `sampleFps` 120, 백업 on.
- `ClipSampler`(PlayableGraph로 한 시각을 평가)는 `private` 중첩 클래스다 — 분석기가 같은 샘플링이 필요하다.
- **커브가 없으면 무기 본은 root 직계 자식이라 바인드 포즈에 얼어붙는다** → 그 상태로 칼끝 궤적을 재면 전부 정지(속도 0)다. 굽기는 분석의 **전제 조건**이다.

### 칼날 위의 점 — `Effect/BladePath.cs`
- `new BladePath(weaponTransform).WorldPoint(1f)` = 칼끝. 축은 렌더러 `localBounds` 최장 축으로 유도(하드코딩 없음). 런타임·툴 공용이라 분석기도 이것을 쓰면 규칙이 하나로 남는다.
- 칼날 노드: `root/add_weapon_r/Weapon_Katana_01_Blade/...`(PatternEffectDirector 툴팁). 렌더러를 자식에서 찾으므로 `add_weapon_r`을 넘기면 된다.

### 플레이어 프리팹
`Assets/03. Prefabs/Char_School_Katana_FullBody-Magica cloth2.prefab` — `KeySlashToolWindow.DefaultPlayerPath` · `PatternActionEditorWindow.DefaultPlayerPrefabPath`에 같은 값이 두 번 있다.

### 마크가 사는 곳 (= "적용" 대상)
| 저장소 | 필드 | 쓰는 API | 후속 |
|---|---|---|---|
| `BeatClipLibrary` 원소 | `Alignment.ImpactTime`, `extraImpactTimes` | `ClipAlignment.EditorAssign(...)` · `EditorSetExtraImpacts` | `BeatClipSync.Notify(library)` → 연결된 패턴 슬롯으로 전파(`UsesImpact` 슬롯만) |
| `KeySlashSet` 변주 | `clip.ImpactTime`, `extraImpactTimes` | 같은 API (`set.EditorVariants(key)`) | 임팩트가 바뀌면 절단면이 낡는다 — Key Slash Tool이 `variant.ClearCuts()` + 경고로 처리한다(`KeySlashToolWindow.Apply` 618행). 같은 규율을 따라야 한다 |

### 기존 툴
- `Tools/Beat Clip Tool`(`BeatClipToolWindow`): 이미 **폴더 수집**(`collectFolder`, 기본 `Actions`)과 원소별 **마크 편집기**(`ClipMarkPreview` 프리뷰 + Mark Start/Impact/End)가 있다.
- `Tools/Key Slash Tool`(`KeySlashToolWindow`): 변주 편집 패널에 `Mark Impact (판정·마지막 베기)` · `+ 임팩트 추가`(extras) 버튼이 있다. 클립은 `ObjectField`로 직접 꽂는다(라이브러리 경유가 아니다).
- `Tools/Weapon Bone Bake`: 클립 한 개씩 수동.

## 임팩트를 무엇으로 정의할 수 있나
- **칼끝 속도 최대 프레임**: 계산이 단순하지만 스윙 후반의 팔로스루에서 튈 수 있다.
- **칼끝이 몸 중심선을 지나는 프레임**: 적은 플레이어 정면 중앙(결투 축 위)에 선다. 진행 방향 성분이 골반 기준 0을 지나는 순간이 "칼이 적을 지나는 순간"에 가장 가깝다. 찌르기(5)는 진행 방향이 전방이므로 **전방 최대 신장 프레임**이 같은 정의다.
- 둘 다 계산하고 후자를 쓰되, 안 지나가면(한쪽에서 시작해 끝나는 짧은 칼질) 전자로 폴백한다.
- 루트 모션(돌진·옆걸음)이 칼끝 궤적에 섞이므로 **골반 위치를 빼고** 잰다(회전은 빼지 않는다 — 몸을 돌려 베는 것도 칼의 방향이다).

## 여러 번 베는 클립
`SlashCombo`·`Flurry_Slashes`·`Swipe_DoubleTime` 등. 칼끝 속도 곡선에서 문턱 이상 구간을 **스윙 하나**로 끊으면 다중 히트가 그대로 나온다. 규약(§7-3-1): 마지막 스윙 = `ImpactTime`, 그 앞 = `extraImpactTimes`. 방향은 **마지막 스윙** 것을 키로 쓴다(판정 임팩트가 그것이다).

## 제약
- 분석은 플레이어 리그 전용이다(`add_weapon_r`이 있는 리그). 적 리그(`Bip001…`)·비공격 클립(Block/GetHit)은 스윙이 안 잡히거나 의미가 없다 → "스윙 없음"으로 표시만 한다.
- 굽기는 `.anim` 에셋을 수정한다(백업 있음). 일괄 실행 전 대상 목록을 확인받아야 한다.
- 에디터 전용. 런타임 코드·직렬화 스키마 변경 없음.
