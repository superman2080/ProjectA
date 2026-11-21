# Slice — 절단 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 11. 베이는 표적 (Slice)
- 패턴 성공 시 표적이 **미리 구운 조각으로 갈라지고**, 실패하면 충돌·소멸하는 **연출 전용** 시스템. 판정/점수에 개입하지 않는다.
- **`MeshSliceBaker`**(`Slice/Core`, asmdef): 메쉬를 평면 여러 장으로 자르는 순수 기하 로직. 다중 평면은 **순차 적용**(가로+세로 = `┼` → 4조각). 앞 평면의 **캡도 일반 지오메트리로 취급**해 다음 평면이 자르고(안 그러면 교차부가 뚫림), 캡은 **서브메쉬 하나(인덱스 M)에 병합**한다(머티리얼 슬롯 `M+1` 규칙). 결과는 **연결 요소별로 분해**되어 조각 수는 N개다.
- **`MeshSliceBakerWindow`**(`Pattern Studio › 메시 절단`): 씬 뷰에서 **직선 획을 그어** 평면을 만든다(무한 평면). 재굽기는 에셋을 **제자리 수정해 GUID를 유지**한다(배선을 지키는 유일한 장치).
- **`SliceSet`**(SO): 굽기 산출물(원본·조각 프리팹 N개·오프셋·흩뿌림 방향·`bakedPlanes`·풀 크기). **참조 주체는 채보의 `EnemyCue.projectile`이다** — enum 키 카탈로그를 두지 않는다. `Pattern.sliceTarget`은 제거됐다(부활 레시피: `docs/SliceTarget/Guide_RevivePatternTarget.md`). 발사 지점은 `Reserve`의 `spawnOverride`(쏘는 적의 위치), 도착 시각 보정은 패턴의 `impactOffset`(Deadline 대비 ±초 — 공통 앵커 보정).
- **`SliceTargetDirector`**: 표적의 유일 관리 지점. **임팩트 시각 = `Deadline`**(성패가 이미 확정된 순간 — `LastNodeTime`이면 늦은 Good이 실패로 연출됨). **캐릭터 베기 애니메이션이 이 시각에 임팩트 프레임을 맞춘다**(§6, 같은 정렬 식). 접근시간은 `min(approachDuration, impactTime − StartTime)`으로 **클램프**된다(첫 노드보다 먼저 못 나타난다). **등장 위치를 저작하고 속도는 파생시킨다** — `spawnAnchor`(씬 Transform, 비면 임팩트에서 +Z로 `fallbackSpawnDistance`). **패턴이 짧을수록 표적이 빨리 날아온다**(의도). 기즈모(`drawGizmos`)가 스폰·임팩트 지점·파생 속도를, 플레이 중에는 실제 경로와 성패 상태(노랑/초록/빨강)를 그린다.
- **물리를 쓰지 않는다.** 조각은 콜라이더·Rigidbody 없이 `SlicePiece`가 경과 시간 t로 위치·회전을 **닫힌 식**으로 계산한다. 조각이 표적의 자식이라 −Z 진행 속도가 승계된다.
- 가이드: `docs/!Guides/Guide_MeshSliceBaker.md` / 상세: `docs/SliceTarget/`

### 11-3. 적 사망 클립과 절단 시점
- **⚠ (docs/KeySlashCombat · docs/KeySlashTool) 절단은 마지막으로 적중한 키 베기의 면들이 우선이다** — `KeySlashSet.Resolve(key, pressCount).bladePlanes`(여러 장)가 있으면 그것, 없으면 `Pattern.BladePlane`(한 장). 매칭은 `SliceMatch.ScoreSet`(각 면의 최근접 점수 평균 + 장수 차 벌점) 하나. 세트 쪽은 `SliceSet.MatchPlanes`(`bakedBladePlanes`, 비면 한 장). 그 키 베기의 처치는 사망 클립도 변주의 적 클립이다. 특별 처치는 결정타(패턴의 평면·`EnemyDeath`) 그대로. **콤보를 전부 정타로 쳤으면 먼저 `Pattern.ComboAllPlanesFor`(노드 전체 칼질의 면)로 고르고, 세트 점수가 `ComboAllMaxScore`(15)를 넘으면 버리고 내려간다**(docs/ComboAllCuts).
- **⚠ 어느 각도로 갈라지는가는 패턴의 스윙이 정한다.** `EnemyDefinition.deathSliceSets[]`가 각도별 세트를 들고, 패턴은 `playerAttack` 임팩트 프레임에서 유도된 평면(`Pattern.BladePlane`) 하나만 든다 — `ResolveDeathSet`이 `SliceMatch`로 **가장 비슷한 각도의 세트**를 고른다.
  - **세트를 키가 아니라 기하로 고른다** — 근처 각도가 구워져 있으면 재사용되고, 굽는 횟수는 서로 다른 각도 수를 따라간다.
  - **⚠ 좌표계가 둘이고 섞으면 안 된다.** `SliceSet.BakedPlanes`는 **메쉬 로컬**(실제로 자르는 값), `Pattern.BladePlane`·`SliceSet.BakedBladePlane`은 **적 루트 로컬**(비교 전용 — 메쉬 로컬은 리그에 종속이다).
  - **⚠ 절단 평면에는 부호가 없다** — `n`과 `−n`은 같은 면이다. `SliceMatch`가 두 부호를 함께 보지 않으면 **재사용이 전부 실패한다**(유닛테스트가 지킨다).
  - **⚠ 프리웜은 배열 전체를 돈다**(곡 도중 `Instantiate`는 판정 손실, §5).
  - **패턴은 `SliceSet`을 참조하지 않는다** — 시체 프리팹에 그 적의 스켈레톤 사본이 들어 있어 세트는 적 모델을 넘나들 수 없다(패턴이 들면 엉뚱한 몸이 갈라진다). 소유자는 `EnemyDefinition`.
  - 패턴에 평면이 없거나 후보가 없으면 **기존 단일 필드(`deathSliceSet`) 그대로**.
  - 저작: `Pattern Studio › 메시 절단`의 **`패턴 감사` 탭** — `스캔`이 전 패턴의 평면을 유도·기입하고 기존 세트와 매칭해 `재사용 / 굽기 필요`를 판정한다. 필요한 것만 체크해 일괄 굽기.
- **`Pattern.EnemyDeath`는 런타임에 재생된다.** 임팩트 프레임이 플레이어 공격과 **같은 절대 시각**(`Deadline + ImpactOffset`)에 오도록 배속을 역산한다(§6).
- **절단(시체 교체·폭발)은 임팩트 프레임**이다 — 사망 클립 유무와 무관하게 `burstTime = impactTime`(`EnemyView.AssignDeath`). 사망 클립은 처치 확정~임팩트 구간에만 보인다.
- **재생은 처치 확정 즉시 시작한다**(성패가 마지막 노드에서 정해진다). 임팩트까지 남는 실시간은 `goodWindow`(0.1초) + `impactOffset`뿐이라 **사망 클립의 `ImpactTime`은 트림 시작 근처에 찍어야 한다** — 뒤에 찍으면 **쓰러지는 속도부터 빨라진다**(§6의 배속 경고).
- **슬롯은 `Attack`과 나눈다**(`Death` 스테이트 + `DeathSlot_Placeholder` + `DeathSpeed`) — 공격 도중 죽을 때 클립이 튀지 않게.
- **죽는 적은 결투 위치를 비켜 준다**(`deathClearOffset` 0.6m) — 승격이 확정 즉시라 다음 상대가 같은 자리로 들어온다. 루트 모션이 있는 사망 클립이면 0으로 끈다.
- **이벤트가 둘로 갈린다.** `OnEnemyKilled`는 **확정**(승격·링 보충과 같은 시점), `OnEnemyBurst`는 **절단 = 임팩트**. **카메라 쉐이크는 `OnEnemyBurst`를 듣는다.**
- **굽기 포즈는 사망 클립의 임팩트 프레임**이다(`MeshSliceBakerWindow.BakePoseTime`).
  - **⚠ 평면을 유도하는 포즈와 메쉬를 자르는 포즈가 같아야 한다.** `TryDerivePlanes`는 굽기와 **같은 포즈로 샘플링한 뒤** 좌표를 옮긴다 — 안 잡으면 FBX 바인드 포즈 기준이라 **몸을 통째로 빗나간다**.
  - **⚠ 빗나간 평면은 굽기를 실패시키지 않는다**(원래 떨어진 메쉬 섬들이 조각으로 나와 성공으로 끝나고 몸통이 안 갈라진다). 그래서 `TryDerivePlanes`가 **평면이 포즈 메쉬를 실제로 가르는지** 검사하고 아니면 그 행을 실패로 찍는다.
- **절단면에서 피가 계속 난다** — `CorpseView.Bleed`가 흩어진 조각마다 루프 파티클(`VFX_CorpseBleed`)을 **자식으로** 붙인다(조각과 같이 돈다).
  - **발생원은 절단면 자체다** — 캡이 **마지막 서브메쉬 하나**라(M+1 규칙) shape을 `MeshRenderer` + `useMeshMaterialIndex = subMeshCount − 1`로 준다. 방향은 캡의 면 법선(`BakedBladePlane`을 안 본다). 서브메쉬가 하나뿐인 조각은 잘린 면이 없어 건너뛴다.
  - **⚠ 이펙트의 로컬 포즈는 항등이어야 한다**(shape이 렌더러 트랜스폼으로 샘플링한다).
  - **⚠ 임팩트의 `VFX_BloodSplash`와 다른 물건이다** — 저쪽은 이펙트 큐(§7-4)로 고정 좌표에서 한 번 터진다(산 적 앵커는 절단 순간 풀로 반납되고 남는 것은 `CorpseView`다).
  - **⚠ 소멸이 피를 삼키면 안 된다** — `Dissolve`의 렌더러 수집에서 `ParticleSystemRenderer`를 빼고, **방출만 멈춘다**(`StopEmitting`, 떠 있는 입자는 제 수명대로).
  - **⚠ 풀 반납은 조각을 되돌리기 전이다**(`ResetState` 맨 앞) — 안 떼면 **다음 대여가 피를 흘리며 나온다**. 프리팹 참조는 `EnemyDirector`가 필드 하나로 들고 프리웜에 얹는다(시체 프리팹에 꽂으면 재굽기가 날린다).
- 상세: `docs/EnemyDeathClip/` · 각도 매칭: `docs/PatternSliceAngle/`
