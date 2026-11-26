# Plan — 컷신 대역이 손으로 오브젝트를 집는다 (2026-11-26)

근거: `Research_HandGrab.md`. 범위: 컷신 대역 · 연출 배우만, Timeline 구동, 쥐기 포즈 포함.

## 1. 구성
- **`GrabPoint`**(집히는 오브젝트에 붙인다) — 손이 갈 자리.
  - 자식 자세 둘: `왼손` · `오른손` 손목 자세(없으면 그 손으로는 못 집는다). 씬 뷰에 손 모양 기즈모(손바닥 · 손가락 방향)를 그려 눈으로 맞춘다.
  - `grip` — 쥐기 포즈(`Grip` 주먹 쥐기 / `Pinch` 엄지 · 검지 집기 / `Flat` 편 손) + 세기.
  - `attachRoot` — 손 뼈 밑으로 옮길 루트(비면 자기 자신).
- **`HandGrabRig`**(대역의 Animator 오브젝트에 붙인다, `OfficeActorRig` 대체) — 양손 · 시선 · 허리 숙임의 무게와 목표를 움직이는 유일한 곳.
  - 손마다 상태 하나: 대기 → 뻗기 → 쥠(손 뼈 밑으로 붙임) → 옮기기 → 놓기.
  - 동작: `Reach(손, GrabPoint, 시간)` · `Grab(손)` · `MoveTo(손, 자세, 시간)`(쥔 물체가 그 자세로 오게 손 목표를 역산 — 지금 `Lift`와 같은 식) · `Release(손, 놓는 법, 시간)` · `LookAt(대상)` · `LookAway()`.
  - 놓는 법: `PutDown`(그 자리 · 지정 자세에 내려놓고 원래 부모로) / `Hide`(물체를 끈다) / `Keep`(쥔 채 손만 IK 해제 — 클립이 이어받을 때).
  - **손가락 쥐기**는 `LateUpdate`에서 — 손 축 실측(Research §2) · 마디별 굽힘 각도 × 쥐기 무게(0.15초 보간). 쥐는 순간 오르고 놓을 때 내린다.
  - 숙이는 동안 시선 무게 축소, 모든 무게 시간 보간, 회전 무게 0.7(Research §2 규칙).
- **Timeline**: 트랙 `HandGrabTrack`(바인딩 = `HandGrabRig`) + 마커 `HandGrabMarker` 하나.
  - 마커 필드: 동작(뻗기 / 쥐기 / 옮기기 / 놓기 / 보기 / 시선 해제) · 손(왼 / 오른) · 대상(`ExposedReference<Transform>` — `GrabPoint` 또는 자세 · 시선 대상) · 시간(초) · 놓는 법.
  - `HandGrabRig`가 `INotificationReceiver`로 받는다. Signal · `SignalReceiver`는 안 쓴다.
  - 보통 쓰는 법: `Reach` 0.6s → (0.6초 뒤) `Grab` → `MoveTo` 0.5s → … → `Release`.
- **설정 도구** `Tools/Hand Grab/Setup Rig On Selected`(에디터) — 선택한 Humanoid Animator에 `RigBuilder` · `Rig_HandGrab`(시선 Aim 셋 · 허리 숙임 Aim · 양팔 Two Bone IK) · 목표 · 힌트(몸 바깥 · 약간 앞)를 만든다. Aim 축은 뼈의 현재 자세에서 고른다(이 VRM은 뼈마다 앞 축이 다르다). 다시 누르면 다시 만든다(멱등).

## 2. 이관
- 사무실 배우: `OfficeActorRig` → `HandGrabRig`, 종이에 `GrabPoint`(`Pinch`, 왼손 자세 = 지금 `GrabHand`), `TL_TakePaper` · `TL_FaxPrint`의 Signal 트랙 → `HandGrabTrack` 마커. 동작은 지금과 같게(찢은 뒤 손을 내리는 것은 시퀀스가 종이를 끄면 **자동 해제** — `TL_TakePaper`는 들기에서 끝나고 그 뒤 문서 UI · 찢기는 시퀀스 단계라 마커를 둘 Timeline이 없다). `OfficeActorRig.cs` · Signal 에셋 5개 · `SignalReceiver` 삭제.
- 주차장 대역 `Kira_CutsceneDouble/Model`: 설정 도구로 리그만 붙인다(지금 집는 장면은 없다 — 검증용).

## 3. 단계
- [x] Step 1: **검증** — Timeline Animation 트랙이 모는 `Kira_CutsceneDouble/Model`에 `RigBuilder`를 붙여 IK가 Timeline 출력 위에 적용되는지(안 되면 여기서 멈추고 대안 보고).
- [x] Step 2: `GrabPoint`(손 자세 둘 · 쥐기 포즈 · 기즈모).
- [x] Step 3: `HandGrabRig`(양손 상태 · 시선 · 숙임 · 손가락 쥐기 `LateUpdate` · 놓는 법 셋).
- [x] Step 4: `HandGrabTrack` · `HandGrabMarker`(`INotificationReceiver`, `ExposedReference` 풀기).
- [x] Step 5: 설정 도구 `Tools/Hand Grab/Setup Rig On Selected`.
- [x] Step 6: 사무실 배우 이관(§2) — 팩스 장면이 지금과 같게 도는지 렌더로 비교.
- [x] Step 7: 주차장 대역에 리그 + 시험용 컷(빈 Timeline에서 물건 하나 집기)으로 확인 후 시험 컷 삭제.
- [x] Step 8: 문서 — `Character/CLAUDE.md`(§6 옆 새 항목) · `docs/!Guides/Guide_HandGrab.md`(저작 순서: 설정 도구 → GrabPoint 손 자세 맞추기 → 마커 배치) · Plan_TutorialScenario K 메모.
- [ ] Step 9: QA — 양손 · 쥐기 포즈 셋 · 놓는 법 셋 · Timeline 스크럽/정지/재시작 때 손 · 물체 상태가 남지 않는지 · 팩스 장면 회귀.

### 피드백 반영 (2026-11-26)
- 놓는 법에 **`Drop`(떨어뜨리기)** 추가 — 물리 없이 닫힌 식으로 떨어진다(놓는 순간 손 속도 + 중력, 약한 회전, 아래로 쏜 레이가 닿는 바닥 · 없으면 대역 발 높이에서 멈추고 렌더러 바닥이 지면에 닿게 들어 올린다 — `WeaponDrop`과 같은 식, 칼 전용 눕히기는 뺀다).
- **양손 잡기** — 두 손이 같은 `GrabPoint`의 각자 자세를 잡는다. 먼저 `Grab`한 손이 물체의 주인(손 뼈 밑으로 붙는다)이고, 다른 손은 쥔 뒤 **매 프레임 그 물체 위 자기 자세를 따라간다**. `MoveTo`는 주인 손이 받는다(다른 손을 지정해도 주인에게 넘긴다). `Drop` · `Hide` · `PutDown`은 그 물체를 쥔 손을 모두 놓는다.
- 스크럽은 기본안(재생 중에만 정확).
- 구현 규칙 추가: 손 자세(`GrabPoint`의 손 자식)는 **모델과 무관한 규약** — `forward` = 손가락 방향, `up` = 손등. 뼈 회전으로의 변환은 `HandGrabRig`가 실측 축으로 한다. 쥔 물체가 밖에서 꺼지면(시퀀스 `SetActive` 등) 그 손을 스스로 놓는다(팩스 장면이 기대는 규칙).

## 구현하며 바뀐 것 (2026-11-26)
- Step 1 검증: 낙하 Timeline 재생 중(t 5.0) `Model`에 런타임 Two Bone IK → 손-목표 오차 0.000. Timeline 출력 위에 Rigging이 적용된다.
- 마커의 숙임은 동작마다 `lean` 필드(뻗기 1 · 들기 0.4 등) — 숙이는 방향은 뻗는 손 목표의 수평 방향(양손이면 평균)으로 매 프레임 잡는다(옛 고정 `LeanTarget` 대신).
- `Drop` 바닥: 처음엔 레이가 가장 높은 면을 골랐으나 주차장 데크에 콜라이더가 없어 1층까지 떨어졌다 → **대역 발 높이가 하한**, 그보다 높은 콜라이더 면만 받는다. 자기 콜라이더는 뺀다.
- 사무실 배우 이관: 옛 `LiftPoint` → 배우 자식 `PaperReadPose`(`MoveTo` 목적지), 종이 `GrabHand`(뼈 회전) → `GrabPoint/LeftHand`(규약 자세 = 뼈 회전 × 실측 프레임). 눈 LookAt 대상도 새 `HandGrabTargets/LookTarget`.
- 시험(플레이 중 임시 상자, 저장 안 함): 양손 뻗기 → 쥐기(왼손 주인 · 오른손 따라감 오차 0) → 오른손에 `MoveTo` 지정 → 주인(왼손)이 받아 25cm 들어 올림 → `Drop` 데크 바닥 y 7.000 착지 → 다시 집어 `PutDown`(옆 25cm · 30° 회전, 원래 부모로) → `Hide`.
- 쥐기 포즈 각도는 `HandGrabRig.GripAngles` 상수(인스펙터 노출 안 함 — 필요해지면 `GrabPoint`로 옮긴다).

## 피드백 2 (2026-11-26) — 접촉점 · 손가락 관절 IK
- 사용자: "쥘 물체에 인터페이스를 구현하고 손이 맞닿는 지점을 만들어 그 위치에서 쥐어지게. 지금은 종이 아래에 손이 가 있는데 잡지도 않고 손이 아래를 향한다." / "쥔다는 것은 손가락 관절 IK로 쥐라는 뜻. 종이는 왼손이니 왼쪽을 쥐게."
- 바꾼 것:
  - `IGrabbable` 인터페이스(+ `HandContact` — 손바닥 자리 + 손가락 다섯 끝마디 자리). `GrabPoint`가 기본 구현, `HandGrabRig`는 인터페이스만 안다.
  - 손목 목표 = 손바닥 자리에서 역산(손바닥 가운데 실측). **손가락마다 Two Bone IK**(설정 도구가 손당 다섯 개 추가, 무게 0 — 쥘 때 쥐기 × 팔 무게). 접촉점 없는 손가락만 옛 각도표로 굽힌다.
  - 허리 숙임 최대 각도를 설정값으로(`maxLeanDegrees` 45°) — 종이 높이(0.73m)는 33°로는 못 닿았다.
  - 종이: **왼쪽 가장자리**, 아래 끝에서 20cm(책상에서 3.4cm 뜬 곳)를 손바닥을 세워(종이 쪽을 보게, 손가락은 가장자리를 따라) 잡는다 — 엄지 끝마디는 종이 위, 검지 · 중지는 종이 아래, 가장자리 안쪽 1.5~2cm. 배우는 손이 닿게 옮기되 발이 책상 밖에 오게(사무실 z −59.76).
- 측정(플레이): 뻗기 손 오차 2.7cm · 쥔 뒤 손가락 끝마디 오차 검지 0.1cm · 중지 0.5cm · 엄지 1.8cm, 들기 손 오차 0.
- 처음 접촉점을 "가상 손을 굽혀 본 위치"로 만들었더니 끝마디 자리가 손가락 뿌리 뒤(손바닥 안)에 찍혀 IK가 손가락을 손등 쪽으로 꺾었다 → 손바닥 기준 좌표로 직접 둔다(규칙은 Character CLAUDE §6-3).

## QA 수정 (2026-11-26, `QA_HandGrab.md`)
- BUG-01 수정: 밖에서 꺼진 쥔 물체를 원래 부모로 돌려놓고 놓는다(`PutBack` — 다시 켜면 손이 아니라 제자리). 재측정: 종이를 끈 뒤 부모 = `Office`.
- BUG-04 수정: 팔 IK 회전 무게 0.7 → **1**(설정 도구 · 두 리그). 재측정: 들기 뒤 종이 기준 자세와 `PaperReadPose` 오차 0cm · 0°.
  - 그 대신 뻗기가 3.4cm 모자라 사무실 배우 `maxLeanDegrees` 45 → **50**. 재측정: 뻗기 손 오차 0.6cm, 쥔 뒤 끝마디 오차 엄지 1.4 · 검지 0.6 · 중지 0.2cm.
- BUG-03 완화: 종이 `gripAmount` 1 → 0.4 — 접촉점 없는 약지 · 소지가 덜 굽어 책상 쪽으로 덜 내려간다.
- BUG-02(Timeline 재시작 때 손 상태 유지): **고치지 않음** — 마커는 지나갈 때만 발동한다는 설계(스크럽과 같은 이유). 재생이 끝나도 쥔 채 남아야 하는 장면(팩스)이 있어 정지 때 초기화할 수도 없다. 규칙으로 기록.
- BUG-05(발끝이 책상 모서리 1.5~2cm 넘음): 고치지 않음 — 사무 책상 아래는 발 공간이고, 더 물리면 손이 안 닿는다.
- BUG-06(손가락 관절 한계 없음): 저작 규칙으로 기록(손가락 자리는 뿌리보다 앞).
- 문서 불일치 정정: Plan §2(자동 해제), 가이드 §1(VRM 자동 연결 · 숙임 각도).

