# Plan — 검 경로 분석 · 임팩트 자동 추정 (SlashPathAnalyzer)

근거: `Research_SlashPathAnalyzer.md`

## 구조 한 줄
**분석은 정적 함수 하나**(`SlashPathAnalyzer.Analyze(clip)`)이고, 그것을 부르는 입구가 셋이다 —
① 새 창 `Tools/Slash Path Tool`(폴더 일괄) ② Key Slash Tool 변주 편집의 `자동 임팩트` 버튼 ③ Beat Clip Tool 마크 편집기의 `자동 임팩트` 버튼.
②③이 "다른 작업 중에 빠르게"의 답이다 — 창을 바꾸지 않고 지금 편집 중인 클립에 바로 채운다(적용 전 프리뷰로 확인 가능).

무기 본이 안 구워졌으면 분석 함수가 먼저 굽는다(일괄 경로는 확인 창 한 번).

## 파일
| 파일 | 변경 |
|---|---|
| `Pattern/Core/SlashPath.cs` | **신규(순수 코어, `Pattern.Core` asmdef)** — 칼끝 점열 → 스윙 분할·방향·임팩트. Unity 씬·에셋을 모른다 |
| `Pattern/Tests/SlashPathTests.cs` | **신규** — 합성 궤적 유닛테스트(검증 기준 ①) |
| `Character/Editor/SlashPathAnalyzer.cs` | **신규** — 굽기 판정·자동 굽기·칼끝 샘플링 → `SlashPath` 호출 |
| `Character/Editor/SlashPathWindow.cs` | **신규** — `Tools/Slash Path Tool` 폴더 일괄 표 + 적용 |
| `Character/Editor/WeaponBoneBaker.cs` | `ClipSampler`를 `internal`로, `HasWeaponCurves(clip)` 추가 |
| `Pattern/Editor/KeySlashToolWindow.cs` | 변주 편집에 `자동 임팩트` 버튼 1개 |
| `Pattern/Editor/BeatClipToolWindow.cs` | 마크 편집기에 `자동 임팩트` 버튼 1개 |
| `docs/!Guides/Guide_SlashPathTool.md` | **신규** 가이드 |

런타임 코드·에셋 스키마 변경 없음.

## 알고리즘
1. **굽기 확인**: `root/add_weapon_r` 커브가 없으면 `WeaponBoneBaker.Bake(플레이어 프리팹, 참조=Swipe_9To1, 대상, katana, Waist, 120fps, backup)`.
2. **샘플링**: 120fps로 전 구간. 프레임마다 `tip = BladePath(add_weapon_r).WorldPoint(1)`, `p = tip − pelvis.position`을 **인스턴스 루트 공간**으로(루트 모션 제거, 몸 회전은 유지).
3. **스윙 분할**: 칼끝 속도(3프레임 이동평균)가 `클립 최대 속도 × swingThreshold(0.35)` 이상인 연속 구간 = 스윙. `minSwingDuration`(0.05초) 미만은 버린다. 최대 속도가 `minTipSpeed`(2 m/s) 미만이면 "스윙 없음".
4. **방향(스윙마다)**: `d = p(끝) − p(시작)`. 평면 성분 `(d.x, d.y)`와 전방 `d.z`를 비교 —
   - `|평면| < stabRatio(0.5) × d.z` → **5(찌르기)**
   - 아니면 `atan2(d.y, d.x)`를 45° 8구간으로: 0°=6, 45°=9, 90°=8, 135°=7, 180°=4, 225°=1, 270°=2, 315°=3.
5. **임팩트(스윙마다)**: 진행 방향 단위벡터 `u`에 대해 `dot(p, u)`가 **0을 지나는 프레임**(칼끝이 몸 중심선 통과 = 적 위치). 찌르기는 `p.z` 최대 프레임. 안 지나가면 속도 최대 프레임으로 폴백(표에 `폴백` 표시). 프레임 사이는 선형 보간.
6. **결과**: 마지막 스윙 → `ImpactTime`·대표 키, 그 앞 스윙들 → `extraImpactTimes`. 각 스윙의 키도 함께 보고.

**구현 중 실측으로 바뀐 것**(실제 `Actions/Attack` 27클립을 돌려 보고):
- **칼질 = 적 자리를 지나는 스윙**(QA BUG-1 수정) — 임팩트 순간 칼끝이 골반에서 `StrikeReach`(0.8m) 이상 앞, 몸 중심선에서 `StrikeRadius`(0.5m) 안, 최고 속도가 클립 최대의 `StrikeMinRatio`(0.4) 이상, 폴백 아님. 처음엔 **속도 비율(0.7)** 하나로 준비·회수 동작을 뺐는데(MediumAttk1 0.47 → 0.88 방지), 연속 베기의 마지막 칼질이 첫 칼질의 0.4~0.6배라 같이 버려졌다(SlashCombo · Swipe_DoubleTime · MediumAttk2). 속도로는 둘을 못 가르고 노브를 어떻게 돌려도 한쪽이 깨진다 — 회수는 느려서가 아니라 **적 자리를 안 지나서** 칼질이 아니다. 적 자리 칼질이 하나도 없는 클립(회전 베기 등)만 예전 속도 비율(`MainSwingRatio` 0.7)로 고르고 `속도 규칙` 경고를 띄운다. 판정 임팩트 뒤에 뺀 빠른 스윙이 있으면 `뒤에 뺀 칼질` 경고(썸네일에 옅은 빨강).
- **순간이동 배수(5) 추가** — 한 샘플 구간 속도가 양옆의 5배를 넘으면 커브 불연속으로 보고 0. 클립 끝 루프 경계에 277 m/s 스파이크가 있어 최대 속도를 부풀렸다. ⚠ 절대 속도(처음 50 m/s)로 거르면 안 된다 — 진짜 칼질이 60~130 m/s다(Swipe_9To1이 통째로 사라졌다).
- **최소 스윙 길이 0.05 → 0.02초** — 빠른 칼질은 문턱 이상 구간이 0.03~0.05초뿐이다(SlashCombo · Stab_5가 '스윙 없음'이 됐다).
- 축 확인: 프리팹 오른손 x = +0.47, 발끝 +z — 캐릭터 프레임이 맞다(좌우 반전 없음).

노브(위 괄호 값)는 `SlashPathWindow` 상단에 노출하고 `EditorPrefs`에 둔다 — 시각 검토(검증 기준 ②)에서 틀린 클립이 나오면 조정할 손잡이다.

**3~5는 `SlashPath`(순수 코어)에 있다** — 입력은 `(시각, 골반 기준 칼끝 위치)` 배열뿐이라 합성 궤적으로 정답을 알고 테스트할 수 있다. 1~2(굽기·샘플링)만 에디터 쪽이다.

## 단계
- [x] **Step 1: 굽기 판정 · 샘플러 공개** — `WeaponBoneBaker.HasWeaponCurves(clip)`(바인딩에 `PathWeaponR` 존재), `ClipSampler` `private` → `internal`. 동작 변경 없음.
- [x] **Step 2: `SlashPath` 순수 코어 + `SlashPathAnalyzer`** — 알고리즘 3~6은 `SlashPath.Analyze(float[] times, Vector3[] tip, Settings)`(순수), 1~2는 `SlashPathAnalyzer`(에디터)가 점열을 만들어 넘긴다. 반환 `SlashAnalysis { bool Baked; bool BakedNow; Swing[] Swings; int Key; float Impact; float[] Extras; bool Fallback; string Error; }`. 프리팹 인스턴스는 `HideAndDontSave` + `finally` 파기(`WeaponBoneBaker`와 같은 규율). 자동 굽기 여부는 인자(`autoBake`)로 받는다.
- [x] **Step 3: 합성 궤적 유닛테스트** — 정답을 **만들어서** 아는 입력으로 코어를 검증한다(클립 이름·기존 마크는 정답으로 쓰지 않는다 — 틀렸을 수 있다).
  - 9방향 직선 스윙(속도 종 모양, 중심선 통과 시각을 알고 만든다) → 키 9/9 일치, 임팩트 오차 ≤ 1샘플.
  - 원호 스윙(같은 시작·끝, 곡선 경로) → 직선과 같은 키.
  - 노이즈(±1cm)·루트 이동 성분(전방 0.5m 이동을 골반·칼끝에 같이 더함) → 결과 불변.
  - 2·3연속 스윙(사이 정지) → 스윙 수 일치, 마지막 = Impact, 앞 = Extras 순서.
  - 중심선을 안 지나는 짧은 칼질 → 폴백 플래그 + 속도 최대 프레임.
  - 정지 클립(속도 < `minTipSpeed`) → 스윙 없음.
  - 경계 각도(22.5° 근처) → 가까운 쪽 키로 결정적.
- [x] **Step 4: `Tools/Slash Path Tool` 창** — 폴더(기본 `Assets/05. Animations/Actions/Attack`) · 플레이어 프리팹 · 참조 클립 · 노브. `분석` → 표: 클립 / 굽기 상태(구움·지금 구움·없음) / 키(스윙별 `1 → 9 → 1`) / 자동 Impact · Extras / 경고 / 현재 마크(라이브러리·KeySlashSet, **참고값**) / 차이.
  - **궤적 썸네일**(행마다 작은 사각형): 플레이어 뒤에서 본 칼끝 경로를 그린다 — 스윙 구간 굵게, 시작 점·끝 화살촉(선분 두 개, 아이콘 아님), 임팩트 위치에 십자, 중심선(몸 중앙)에 옅은 십자선. 키가 맞는지 **눈으로 1초에 판단**하는 용도다(검증 기준 ②).
  - **`임팩트 보기`**: 하단 `ClipMarkPreview`로 그 클립을 자동 Impact 프레임에 세워 보여 준다(앞뒤 스크럽 가능). 칼이 몸 앞 중앙을 지나는 순간인지 확인한다.
  - **경고 열(물리 정합성)**: ⓐ 임팩트 프레임의 칼끝 속도 < 그 스윙 최대 속도의 50% → `느린 임팩트` ⓑ 폴백 ⓒ 스윙의 진행 방향 성분이 경계 각도 ±7.5° 안 → `경계 방향`. 정답 없이도 의심 행을 골라내는 장치다. 굽기 필요 클립이 있으면 **목록을 보여 주는 확인 창 한 번** 뒤 일괄 굽기. 행 클릭 = 클립 Ping.
- [x] **Step 5: 적용** — 행별 체크 + `선택 적용`. 그 클립을 쓰는 **모든** 마크에 Impact·Extras를 쓴다:
  - `BeatClipLibrary` 원소(클립 일치) → `EditorAssign`(Start/Duration/Speed/Beats 유지)로 **Impact만**(추가 칼질은 슬롯 소유라 라이브러리에 없다) → `BeatClipSync.SyncLibrary`(즉시 동기화 — Beat Clip Tool `ApplyMarks`와 같은 경로).
  - `KeySlashSet` 변주(`clip.Clip` 일치) → 같은 API + **임팩트가 바뀌었으면 `ClearCuts()` + 경고**(Key Slash Tool `Apply`와 같은 규율). 재굽기가 필요한 키 목록을 결과에 찍는다.
  - Undo 등록(`Undo.RecordObject`) · `SetDirty`. Start/End는 건드리지 않는다.
- [x] **Step 5-1: 후보 분류 저장 — 에셋 라벨** — 분석이 끝난 클립마다 Unity 에셋 라벨을 단다(`AssetDatabase.SetLabels`, `.meta`에 저장).
  - `SlashKey1` ~ `SlashKey9` — **대표 키(마지막 스윙)** 하나. `SlashMulti` — 스윙이 2개 이상. `SlashNone` — 스윙 없음.
  - 다시 분석하면 `Slash*` 라벨만 갈아 끼우고 다른 라벨은 보존한다(재분석이 멱등).
  - 보는 법: Project 창 검색 `l:SlashKey9`(엔진 기본 기능), 그리고 Step 6의 후보 목록.
  - **폴더 분류를 안 쓰는 이유**: ① 한 클립이 한 폴더에만 있을 수 있어 `SlashMulti`처럼 겹치는 분류를 못 한다 ② `WeaponBoneBaker.ClipDir`·Beat Clip Tool `collectFolder` 등 경로를 아는 코드가 있고, 파일이 움직이면 그 기본값이 조용히 빈 폴더를 가리킨다 ③ 재분석으로 키가 바뀌면 파일을 또 옮겨야 한다. 라벨은 셋 다 없다. 별도 데이터 에셋(SO 카탈로그)도 안 만든다 — 라벨이 같은 정보를 클립 자체에 붙여 두므로 어긋날 사본이 생기지 않는다.
- [x] **Step 6: 빠른 입구 — Key Slash Tool** — 변주 편집 패널 Mark 버튼 줄에 `자동 임팩트`: 현재 플레이어 클립을 분석해 편집 중 값(`pImpact`·`extras`)만 채운다(저장은 기존 `적용`/`적용 + 굽기`). 미굽기면 이 클립 하나만 확인 창 후 굽기. 감지 키가 편집 중인 키와 다르면 경고 한 줄. 결과 라벨도 갱신(Step 5-1).
  - **후보 목록**: `플레이어 클립` 필드 아래에 `후보 (키 N)` 드롭다운 — `FindAssets("l:SlashKey{N} t:AnimationClip")`. 고르면 클립 필드에 꽂힐 뿐 저장·배정은 하지 않는다(배정은 사람이 `적용`으로). 다중 스윙 클립은 이름 뒤에 `(다단)`. 후보가 0이면 "Slash Path Tool로 폴더를 분석하세요" 한 줄.
- [x] **Step 7: 빠른 입구 — Beat Clip Tool** — 마크 편집기에 `자동 임팩트`: `editImpact`만 채운다(저장은 기존 버튼). 같은 굽기·경고 규칙.
- [x] **Step 8: 가이드** — `docs/!Guides/Guide_SlashPathTool.md`(사용 순서·노브 뜻·폴백 표시의 의미), CLAUDE.md 폴더 구조·§1-1 저작 줄에 한 줄씩.
- [x] **Step 9: FBX 내장 클립 복제** — FBX 안의 클립은 읽기 전용이라 무기 본을 굽지도, 마크를 저장하지도 못한다(지금은 `FBX 내장 클립은 굽기 불가` 오류 행). 외부 팩(`99. External Assets/CombatGirlsCharacterPack/.../Animations/*.fbx` 등)이 전부 이 형태다.
  - 창 상단 `복제 대상 폴더`(기본 `Assets/05. Animations/Actions/Attack`, EditorPrefs).
  - FBX 클립 행에 `복제` 버튼, 표 아래 `FBX 클립 전부 복제`. `new AnimationClip` + `EditorUtility.CopySerialized`로 휴머노이드 머슬 커브·이벤트·루프 설정을 통째로 옮기고 `AssetDatabase.CreateAsset`(이름 충돌은 `GenerateUniqueAssetPath`). `__preview__` 클립은 뺀다.
  - 복제 직후 그 클립을 분석 대상으로 바꿔 다시 분석한다(굽기 확인 창 → 굽기 → 라벨). 그 행이 복제본 행으로 바뀌고 현재 마크 칸에 `FBX에서 복제: 원본 경로 / 클립`이 붙는다.
  - **중복 복제 금지(사용자 요청으로 강화)** — 복제본 `.meta` userData에 원본 표식(`SlashPathSource:FBX GUID/클립 이름`)을 남기고, 프로젝트의 모든 `.anim`을 한 번 훑은 색인(`SlashPathAnalyzer.CopyIndex`)으로 기존 복제본을 찾는다: ① 표식 일치(이름·폴더가 바뀌어도 잡힌다) ② 표식 없는 `.anim`이 같은 이름(예전에 손으로 복제한 것). 표식이 **다른 원본**을 가리키면 이름이 같아도 다른 클립이다(FBX마다 `Take 001`이 흔하다) — 그때는 `FBX이름_클립이름`으로 복제한다. 기존 복제본이 있으면 **절대 새로 만들지 않는다**(예전의 '새 이름으로 복제' 선택지는 삭제).
  - 분석 표: `이미 복제된 FBX 클립 제외`(기본 켜짐) — 켜면 복제본이 있는 FBX 클립 행을 빼고 개수를 로그로 알린다. 끄면 그 자리에 기존 복제본을 `이미 있음 ← 원본` 표시와 함께 보여 준다. 복제본이 이미 표에 있으면 어느 쪽이든 FBX 행은 안 나온다(같은 클립 두 줄 금지). 복제 버튼은 복제본이 없는 FBX 클립에만 남는다.
- [x] **Step 10: 제자리 재생 맞추기**(사용자 요청 — 가져온 클립이 제자리가 아니라 골격째 앞으로 나감)
  - 원인: 외부 팩 클립은 `Root Transform Position (XZ) · Bake Into Pose`가 켜져 있어(+ Based Upon Original, Loop Time 켜짐) 플레이어 Animator의 `Apply Root Motion`이 꺼져 있어도 수평 이동이 포즈에 남는다. 기존 클립(`Swipe_9To1` 등)은 XZ를 루트 모션으로 분리해 버린다.
  - **판정은 실측이다** — 분석 샘플링(런타임 경로, Apply Root Motion 꺼짐)에서 골반 수평 이동이 `DriftLimit` 0.5m를 넘고 XZ 설정이 참조 클립과 다르면 `루트 이동 구워짐 (N m)`. 설정만 보면 안 된다: SlashCombo는 XZ가 구워져 있어도 실측 0.14m로 제자리다. Loop Time이 참조와 다르면 `루프 켜짐`.
  - `제자리 재생으로 맞추기 (N)` — 위 클립의 **XZ 설정 2개 · Loop Time만** 참조 클립 값으로(확인 창, Undo). **회전·높이(Y) 설정은 안 건드린다** — Stab_5 · Swipe_DoubleTime은 회전·Y를 루트 모션으로 분리해 둔 정상 클립이라, 처음 구현이 6개를 다 맞췄을 때 그 둘의 모양이 바뀔 뻔했다(되돌림).
  - FBX 복제 시 자동으로 맞춘다.
  - **공용 프리뷰(`ClipMarkPreview`)를 런타임 경로로 바꿨다** — `SampleAnimation`은 XZ를 분리한 휴머노이드 클립도 골격째 보낸다(Attack_Combo_03_02_Anim: 게임 0.16m / SampleAnimation 2.09m). 지금은 Animator + PlayableGraph(Apply Root Motion 꺼짐)라 Key Slash Tool · Beat Clip Tool · Slash Path Tool 프리뷰가 게임과 같이 움직인다.
  - 적용 결과: `Actions/Attack`의 `Attack_Combo_*_Anim` 5개 · `Air_Attack_*_Anim` 5개 — 골반 이동 2.09m → 0.16m(런타임 경로).

## 하지 않는 것
- **Key Slash Set 키 자동 배정** — 하지 않는다(확정). 대신 분석 결과가 라벨로 남아(Step 5-1) Key Slash Tool이 그 키의 후보만 골라 보여 준다(Step 6).
- **Start/End 자동 추정** — 요구 밖. 스윙 구간 경계가 이미 계산되므로 나중에 붙이기 쉽다.
- **방향을 별도 에셋에 저장** — 키는 클립 라벨에만 남긴다(Step 5-1). 임팩트 값은 라벨이 아니라 적용(Step 5) 때 마크에 쓴다. 런타임은 둘 다 안 읽는다.
- 적 리그 분석 — `add_weapon_r`이 없는 리그는 "무기 본 없음"으로 표시만 한다.

## 검증 (QA 기준)
클립 이름의 방향 표기와 기존 수동 마크는 **정답이 아니다**(틀렸을 수 있다). 기준은 셋이다.

**① 코어 정확성 — 합성 궤적 유닛테스트(자동, 합격/불합격)**: Step 3 케이스 전부 통과. 정답을 만들어서 알기 때문에 판정 로직 자체의 맞고 틀림은 여기서만 확정된다.

**② 실제 클립 — 사람의 시각 검토(합격 기준은 일치율)**: `Actions/Attack` 전 클립을 분석한 뒤 궤적 썸네일 + `임팩트 보기`로 한 클립씩 판정한다.
  - 키: "칼이 화면에서 끝나는 방향"이 표시 키와 같은가. 임팩트: 그 프레임에 칼이 몸 앞 중앙(적 자리)을 지나고 있는가 — 아니면 몇 프레임 어긋나는가.
  - 결과(클립별 맞음/틀림·어긋난 프레임 수)를 `QA_SlashPathAnalyzer.md` 표로 남긴다. 스윙이 있는 클립에서 키 일치 ≥ 90%, 임팩트 ±2프레임(120fps 기준) 이내 ≥ 90%. 미달이면 틀린 클립의 궤적을 보고 노브를 조정하거나 규칙을 고친다.
  - 판단이 애매한 클립(경계 방향·다단)은 "애매"로 따로 센다 — 툴이 `경계 방향` 경고를 띄웠는지 함께 기록한다(경고가 애매한 클립을 잡아내면 경고가 일한 것이다).

**③ 경고의 유효성**: ②에서 틀린 클립 중 경고(느린 임팩트·폴백·경계 방향)가 붙은 비율을 기록한다 — 경고 없이 틀린 클립이 있으면 경고 규칙을 보강한다.

기존 수동 마크와의 차이는 **참고로만** 표에 남긴다(어느 쪽이 맞는지는 ②로 정한다).

**기능 검증**
- 미굽기 클립(백업에서 커브를 뺀 복사본)으로 자동 굽기 → 분석 성공, `_Backup`에 원본.
- 분석 후 Project 창 `l:SlashKey{N}` 검색 결과가 표의 키 N 행과 정확히 같다 / 재분석해도 라벨이 중복되지 않고 다른 라벨은 남는다 / Key Slash Tool 키 N 편집에서 후보 드롭다운에 같은 목록이 뜬다.
- 적용 후: 라이브러리 연결 패턴이 동기화 로그를 찍는다 / KeySlashSet 변주가 낡은 면을 지우고 경고한다 / Undo로 되돌아간다.
