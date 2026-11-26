# Guide — 컷신 대역이 손으로 오브젝트 집기 (HandGrab)

컷신 대역 · 연출 배우가 IK로 손을 뻗어 물건을 집고, 들고, 놓는 장면을 Timeline으로 만든다. 설계: `docs/HandGrab/`. 규칙 요약: `Assets/02. Scripts/Character/CLAUDE.md` §6-3.

> 전투 플레이어(`Player_KiraGirl`)에는 쓰지 않는다. 탐색 중 물건을 집는 장면도 대역을 세워 Timeline 컷으로 만든다.

## 1. 대역에 리그 붙이기 (한 번)
1. 대역의 **Humanoid Animator가 붙은 오브젝트**를 선택한다(예: `Kira_CutsceneDouble/Model`). 서 있는 자세일 때 누른다 — 시선 축을 지금 자세에서 고른다.
2. 메뉴 `Tools/Hand Grab/Setup Rig On Selected`.
   - 생기는 것: `RigBuilder` · `Rig_HandGrab`(시선 셋 · 허리 숙임 · 양팔 IK) · `HandGrabTargets`(목표 · 팔꿈치 힌트) · `HandGrabRig`.
   - 다시 누르면 지우고 다시 만든다.
3. `Vrm10Instance`가 있으면 도구가 눈동자 LookAt 대상을 `HandGrabTargets/LookTarget`으로 자동 연결한다(인스펙터에 타입이 옛 이름 `CalcYawPitchToGaze`로 보일 수 있다 — 값은 `SpecifiedTransform`과 같다).
4. 허리 숙임 최대 각도 `maxLeanDegrees`(기본 45°)는 배우마다 조절한다 — 책상 높이 물건은 45~50°(사무실 배우 50°).

## 2. 집힐 물건에 `GrabPoint`(= `IGrabbable`) 달기
1. 물건(또는 그 자식 빈 오브젝트)에 `GrabPoint`를 붙인다. 이 Transform이 `MoveTo` · `PutDown`에서 "물건이 올 자세"의 기준이다. 쥐었을 때 특별한 반응이 필요하면 `IGrabbable`을 직접 구현한 컴포넌트를 쓴다.
2. 손마다 **접촉점**(`Left` / `Right`, 안 쓰는 손은 비운다):
   - `palm` — **손바닥 가운데가 올 자리**. 파란 축(forward) = 손가락 방향, 초록 축(up) = 손등.
   - `fingers` 0 엄지 · 1 검지 · 2 중지 · 3 약지 · 4 소지 — 그 손가락의 **끝마디 관절**(손톱 뿌리 쯤)이 닿을 자리. 손가락 IK가 거기로 보낸다. 비운 손가락은 쥐기 포즈 각도로 굽는다.
   - ⚠ 손가락 자리는 **손가락 뿌리보다 앞**(손가락 방향으로 3~6cm), 손바닥 쪽으로 굽혀 닿는 곳에 둔다. 뿌리 뒤 · 손바닥 안쪽에 두면 손가락이 손등 쪽으로 꺾인다. 사슬 길이는 약 6cm.
   - 씬 뷰 기즈모(왼손 하늘색 · 오른손 주황)가 손바닥 축과 손가락 자리를 선으로 잇는다.
   - 예(종이 왼쪽 가장자리를 왼손으로): 손바닥은 가장자리 바깥 3.5cm에 세워 종이 쪽을 보게, 손가락은 가장자리를 따라. 엄지 끝마디는 종이 위 7mm, 검지 · 중지 끝마디는 종이 아래 6~9mm, 가장자리 안쪽 1.5~2cm.
3. `grip`(접촉점 없는 손가락의 각도표): 주먹 `Grip` / 집기 `Pinch` / 편 손 `Flat`. `gripAmount`로 세기.
4. `attachRoot`: 손에 붙어 따라갈 루트(비우면 `GrabPoint` 자신).

## 3. Timeline에 마커 놓기
1. Timeline 창에서 `+` → **Hand Grab Track**, 바인딩에 대역의 `HandGrabRig`를 끈다.
2. 트랙 위 우클릭 → **Add Hand Grab** 마커. 인스펙터에서 동작 · 손 · 대상 · 시간을 고른다.

| 동작 | 대상 | 하는 일 |
|---|---|---|
| `LookAt` | 볼 것 | 머리 · 목 · 가슴 · 눈이 그쪽을 본다 |
| `Reach` | `GrabPoint`가 붙은 오브젝트 | 그 손을 손 자세로 뻗는다(`duration` 초, `lean` 만큼 허리 숙임) |
| `Grab` | — | 쥔다. 먼저 쥔 손에 물건이 붙는다. 손가락이 쥐기 포즈로 굽는다 |
| `MoveTo` | 목적지 자세 | 쥔 물건(의 `GrabPoint`)이 그 자세로 오게 옮긴다 |
| `Release` | (`PutDown`일 때) 내려놓을 자세 | `PutDown` 옮겨 놓기 · `Drop` 떨어뜨리기 · `Hide` 끄기 · `Keep` 쥔 채 IK만 풀기 |
| `LookAway` | — | 시선을 푼다 |

- 보통 순서: `LookAt`(0.0) → `Reach` 0.6s(0.2) → `Grab`(0.8) → `MoveTo` 0.5s · `lean` 0.4(0.85).
- **양손**: 같은 `GrabPoint`에 왼손 · 오른손 `Reach` → 둘 다 `Grab`. 먼저 쥔 손이 주인이고 `MoveTo`는 주인이 받는다.
- **떨어뜨리기**는 놓는 순간의 손 속도로 던져지듯 떨어지고, 대역 발 높이(또는 그보다 높은 콜라이더 면)에서 멈춘다.
- 쥔 물건을 시퀀스 `SetActive`로 끄면 손은 저절로 놓인다.

## 4. 주의
- **닿는 범위는 어깨에서 약 0.65m**(허리 숙임 최대 45° 포함, `maxLeanDegrees`). 그 밖이면 손이 못 미치고, 너무 가까우면 팔이 몸 안으로 접힌다 — 물건은 **같은 쪽 어깨 앞, 팔 길이쯤**에 둔다. 걸어와서 집거나 몸을 낮추려면 같은 Timeline에 배우 Animation 트랙을 더한다(예: `TL_TakePaper`, docs/FaxWalkPickup · Character/CLAUDE.md §6-3).
- 마커는 **재생 중 지나갈 때만** 발동한다. Timeline 창에서 커서를 끌어(스크럽) 보면 손 상태가 맞지 않는다 — 플레이 모드에서 확인한다.
- 예: 사무실 팩스 장면(`Office/Kira_OfficeActor` · 종이 `PaperAnchor`의 `GrabPoint` · `TL_TakePaper`).
