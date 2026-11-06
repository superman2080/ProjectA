# Research — 키 베기 배정 툴 (KeySlashTool)

## 지금 저작 방식

- 데이터는 `KeySlashSet`(SO, `Pattern/KeySlashSet.cs`) 하나다.
  - `Slot[] keys`(길이 9, 인덱스 = 키 − 1, `[SerializeField] private`).
  - `Slot.variants : List<Variant>` — 같은 키를 다시 누르면 다음 변주.
  - `Variant.clip : ClipAlignment`, `Variant.bladePlane : SlicePlane`.
- 지금은 인스펙터에서 `keys[i].variants[j].clip` 안의 `clip`·`startOffset`·`duration`·`impactTime`·`speed`를 손으로 친다. 시각을 보면서 찍을 방법이 없어 다른 창(Animation 창 등)에서 초를 읽어 와야 한다.

## 재사용할 수 있는 것

- **`ClipAlignment.EditorAssign(clip, start, duration, impact, speed)`** — 툴 기입 경로가 이미 있다(`#if UNITY_EDITOR`). `End`는 `duration = End − Start`로 넣는다.
- **`BeatClipToolWindow`의 마크 편집 패널**(`DrawMarkEditor`·`DrawPreview`·`DrawScrubber`·`TickPreview`, 약 150줄).
  - `PreviewRenderUtility`로 프리팹을 띄우고 `clip.SampleAnimation`으로 포즈를 샘플링한다(루트 위치 잠금).
  - 스크러버(Play · ±1f · Start/Impact/End로 점프) + 색 마커 + `Mark Start/Impact/End` 버튼.
  - 전부 `private`라 지금은 다른 창에서 못 쓴다.
- 클립 시각 규약: Start/Impact/End 모두 **클립 절대 초**. Impact 0 = 미지정(런타임에서 트림 시작이 임팩트, `CharacterActionPlayer.HandleKeySlash`).

## 절단의 현재 구조

- **평면 하나 = 임팩트 프레임 한 장.** `MeshSliceBakerWindow.TryDerivePlanes`가 결정타 클립의 `ImpactTime` 한 프레임에서 칼을 샘플링한다.
  - 법선 = 칼날 장축 × 진행 방향(임팩트 ±1프레임 칼 위치 차분).
  - 장축은 칼 렌더러 `localBounds`의 최장 축이다(`SampleWeapon`).
  - 배치는 표준 결투 배치다: 플레이어는 원점에서 +Z를 보고, 적은 결투 거리 앞에서 마주 본다.
  - 적 포즈 = 패턴 `EnemyDeath`의 임팩트 프레임(`BakePoseTime`).
  - 평면이 포즈 메쉬를 실제로 가르는지 버텍스로 검사한다(`PlaneCrossesMesh`).
- 평면은 두 좌표계로 나온다. 메쉬 로컬은 실제로 자르는 값이고, 적 루트 로컬(canonical)은 매칭용이다.
- **굽기는 평면 여러 장을 이미 받는다.**
  - `MeshSliceBaker.Slice(mesh, planes, …)`는 평면을 순차 적용하고 연결 요소별로 나눠 조각 N개를 돌려준다(가로 + 세로 = 4조각).
  - 평면은 **무한 평면**이다. 칼이 몸 일부만 지나가도 평면은 몸 전체를 가른다.
- `BakeHumanoid`는 창 상태(`targetPattern`·`planes`·`setName`·`enemyPrefab`)를 읽는다. 감사 탭의 일괄 굽기(`BakeSelectedRows`)는 행마다 그 상태를 세운 뒤 비대화형으로 굽는다. 굽고 나면 `WireToDefinition`이 `EnemyDefinition.deathSliceSets`에 세트를 넣는다.
- **매칭은 평면 하나끼리만 한다.**
  - `SliceSet`은 canonical 평면을 하나(`bakedBladePlane`)만 든다.
  - `EnemyDirector.MatchDeathSet`은 `SliceMatch.Score`(각도 + 위치 가중 × 거리, 부호 무시)로 가장 가까운 세트를 고른다.
  - 키 변주는 `Variant.bladePlane` 하나로 이 경로를 탄다(`ResolveDeathSet`). 지금 채워진 변주는 0개다.
- 적 포즈는 패턴(`EnemyDeath`)이 정한다. 키 베기에는 자기 적 포즈가 없다.

## 제약

- `keys`가 `private`라 툴이 접근할 길이 필요하다(에디터 전용 접근자 또는 `SerializedObject`).
- 같은 에셋이 플레이어 프리팹·씬 `EnemyDirector` 두 곳에 꽂혀 있다 — 툴은 에셋만 고치므로 배선은 안 건드린다.
- `bladePlane`은 적 루트 로컬 평면이라 클립 마크와 별개의 저작이다(`Tools/Mesh Slice Baker` 좌표계). 이번 범위에서 값을 지우면 안 된다.
- 기존 값: 키 1 `Swipe_9To1`(start 0.333, dur 0.397, impact 0.657, speed 1.5), 키 5 `Stab_5`(미저작).
