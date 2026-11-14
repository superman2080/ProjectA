# Research — 전투 카메라 가시성 (CombatCameraReadability)

> 적과 교전하는 동안 카메라 워킹·연출 때문에 **봐야 할 것이 안 보인다**는 문제를 모티브 게임(Dead as Disco · Hi-Fi Rush, 그리고 그 원류인 Arkham · God of War 등)의 카메라 기법과 대조한다.
> 이 문서는 조사 결과다. 무엇을 고칠지는 Plan에서 정한다.

---

## 0. 출처의 신뢰도

두 모티브 게임 모두 **카메라 설계를 다룬 1차 자료(GDC·CEDEC 발표, 개발자 포스트모템)가 없다.**
- Hi-Fi Rush의 GDC/CEDEC 발표는 렌더링(3D Toon Rendering)과 기획 철학(Developing Backwards)만 다루고 카메라는 다루지 않는다.
- Dead as Disco는 2026-05 얼리 액세스라 리뷰·프리뷰뿐이다.

그래서 이 문서는 근거를 셋으로 나눠 적는다.

| 표기 | 뜻 |
|---|---|
| **[출처]** | 아래 Sources의 리뷰·기사·분석 글에 적혀 있다 |
| **[관찰]** | 플레이 영상·플레이 경험에서 일반적으로 알려진 내용이고 문서 출처는 없다 — **Plan 전에 영상으로 다시 확인할 것** |
| **[코드]** | 이 저장소의 코드·CLAUDE.md에서 확인했다 |

---

## 1. 이 게임에서 "가시성"이 뜻하는 것

다른 액션 게임과 결정적으로 다른 점이 하나 있다 — **카메라가 입력 UI의 위치를 움직인다.**

- 포커스 링은 Overlay Canvas에 그려지지만 **자리는 적 골반의 화면 투영 + 키패드 방향 고정 오프셋**이다(`PatternHandler.ringKeyOffset` 180px, `ringScreenMargin` 120px) **[코드]**. 링 위치는 `LateUpdate`에서 매 프레임 따라가고 **스무딩이 없다**(CLAUDE.md §1).
- 즉 카메라가 0.1초에 30° 돌면 **아홉 개의 키 링이 통째로 화면을 가로질러 미끄러진다.** 타이밍 단서는 크기라 판정은 안 깨지지만, 플레이어가 "어느 키인가"를 읽는 데는 위치가 필요하다.
- 적이 화면 가장자리로 가면 앵커가 `(ringKeyOffset + ringScreenMargin) × scale` 안쪽으로 붙잡힌다(`PatternHandler.cs:749`) **[코드]** → **링이 적 몸에서 떨어져 뜬다.** "적 둘레의 링"이라는 약속이 깨지는 순간이다.

그래서 가시성은 세 가지로 나뉜다.

| 대상 | 무엇이 보여야 하나 | 깨지는 원인 |
|---|---|---|
| **입력 단서** | 링 9자리가 제자리에 가만히 있다 | 카메라 회전·돌리·쉐이크가 앵커를 움직인다 |
| **교전 대상** | 지금 베는 적의 몸 전체 | 플레이어 몸·다른 적이 가린다, 너무 작다, 화면 밖이다 |
| **위협** | 다음에 칠 적·기습자 | 프레임 밖, 배경에 묻힌다 |

---

## 2. 현재 카메라가 하는 일 (요약)

CLAUDE.md §7-1 · §7-2 · §7-3 · §7-5와 `CameraDirector.cs`(1269줄)를 정리했다 **[코드]**.

| 층 | 현재 값 | 비고 |
|---|---|---|
| 게임플레이 vcam | `Cam_ShoulderBack` 한 대, `FollowOffset (0, 3.5, −11)` | 앵글 교체는 폐기됐다(`docs/CameraSwitch/`) |
| yaw | 후면 180° 안이면 정지, 넘으면 경계로 끌림(`rearHalfAngle` 90°, `rearFollowSpeed` 360°/s) · 시작 `shoulderYaw` 30° | `docs/CameraFixedAngle/` |
| 프레이밍 | `TargetGroup` 2칸(플레이어 w=1 · 상대 w=0~1, 골반), `GroupFraming` DollyOnly `DollyRange (0, 8)` | `alwaysFrameOpponent` 켜짐 |
| 큰 회전 | `yawCutThreshold` 90° 넘으면 컷 | `docs/CameraCalm/` Step 3 |
| 임팩트 줌 | FOV −8°, **임팩트 0.3초 전부터** 조인다, 노드 3개 이상 패턴 | 리드 구간이 마지막 노드 판정 창과 겹친다 |
| 쉐이크·펀치 | 카탈로그별 · Perlin freq 1.6 · FOV 펀치 | 히트스톱 동안 Brain 정지 |
| 플레이어 이동 | 패턴마다 다음 상대로 대시(대기 거리 2.5~4m), 거리 커브로 관통 가능 | 관통 끝이면 결투 축이 뒤집힌다(§11-9) |
| 다수 교전 | `Pattern.engageOffsets`로 2명 이상 | **카메라 그룹은 상대 1칸뿐** |

이미 거친 시도:
- **CameraCalm** — 앵글 교체를 사건에 묶기 · 180도 법칙 · 큰 회전은 컷 · 프레이밍 2단 히스테리시스 · 전환 속도 노브. **대시 구간 yaw 정지(Step 7)는 롤백됐다** — 도착 뒤 회전이 몰려 "따라붙는" 그림이 더 늘어졌다.
- **CameraFixedAngle** — 후면 반구 안에서는 안 도는 구도.
- **CameraSwitch** — 측면 vcam·앵글 교체 폐기(교체 자체가 어지러움의 원인이었다).

### 2-1. 지금 구조에서 의심되는 원인 (가설 — 측정 전)

| # | 가설 | 근거 |
|---|---|---|
| H1 | **판정 창 동안 카메라가 움직인다** | yaw 끌림·돌리·줌 리드(0.3초)가 링 노출(0.5초)과 겹친다. 이동이 패턴 **사이**로 몰려 있지 않다 |
| H2 | **플레이어 몸이 적을 가린다** | 등 뒤 카메라에서 플레이어–적이 일직선이면 적 골반 투영이 플레이어 몸 위에 온다 → 링이 플레이어 위에 뜬다. 후면 반구 안에서는 카메라가 안 돌아서, 플레이어가 돌면 일직선이 쉽게 생긴다 |
| H3 | **적의 화면 크기가 매번 다르다** | 링 오프셋은 픽셀 고정(180px)인데 돌리가 0~8m를 오가 적 크기가 바뀐다 → 링이 몸보다 크게 벌어지거나 몸을 덮는다 |
| H4 | **관통·축 뒤집힘에서 화면이 크게 움직인다** | 축이 뒤집히면 플레이어가 반대를 보고, 후면 반구 경계를 넘으면 360°/s로 끌린다 |
| H5 | **다수 교전에서 적이 프레임 밖** | 그룹이 상대 1칸이라 `engageOffsets`의 나머지 적은 담기지 않는다 |
| H6 | **배회하는 비교전 적이 시야를 가린다** | 무대에 최대 10명이 서 있고 가림 처리가 없다 |
| H7 | **연출이 겹친다** | 쉐이크·펀치·줌·히트스톱 정지가 같은 임팩트에 몰린다(CameraCalm 표의 층 7개) |

---

## 3. 레퍼런스 분석

### 3-1. Hi-Fi Rush (Tango Gameworks, 2023)

- **[출처]** 적이 체력이 낮아지면 **패리 배틀**을 건다 — 적이 리듬을 먼저 보여 주고(call) 플레이어가 그 박에 패리·회피로 받는다(response). 공격 예고는 대부분 이 call & response 리듬으로 온다.
- **[출처]** 콤보는 **원이 겹치는 순간 누르는 피니셔**로 끝난다. 박에 맞추면 강화된다.
- **[출처]** 컷신·배경 오브젝트까지 거의 모든 시각 요소가 박에 맞춰 움직인다. 컷신은 의도적으로 24fps다.
- **[관찰]** 평소 전투는 플레이어가 조작하는 3인칭 카메라 + 락온이다. 대신 **입력이 정해진 구간(패리 배틀, 피니셔, 동료 합동 공격)에 들어가면 카메라를 플레이어에게서 빼앗아** 둘을 측면이나 정면에서 담는 고정 구도로 넘긴다. 입력이 끝나면 돌려준다.
- **[관찰]** 텔레그래프는 화면 가장자리가 아니라 **적의 몸에** 붙는다(발광·아이콘). 박 표시(리듬 인디케이터)는 화면에 고정돼 있어 카메라와 무관하다.

**가져올 원칙**: *입력을 요구하는 구간은 카메라가 연출하지 않고 구도를 고정한다. 카메라 연출은 입력이 없는 구간에만 한다.*
우리 게임은 **모든 패턴이 Hi-Fi Rush의 패리 배틀 같은 구조다**(정해진 키를 정해진 박에 누른다). 그런데 카메라는 자유 전투처럼 계속 움직인다 — 이 어긋남이 문제의 뿌리일 가능성이 크다.

### 3-2. Dead as Disco (Brain Jar Games, 2026 얼리 액세스)

- **[출처]** 전투는 **Arkham식 프리플로우**다 — 공격하고, 들어오는 공격을 회피·카운터한다. 입력은 음악에 자동 동기화된다.
- **[출처]** 뮤직비디오 스테이지는 **비트가 떨어지는 순간에 맞춰 강제 카메라 전환**으로 하이라이트와 구간 전환을 보여 준다 — 리뷰에서 칭찬받은 지점이다.
- **[출처]** 반면 어떤 스테이지는 **카메라가 잠겨 있고 화면 밖 적이 레이저를 쏘는데, 레이저가 배경에 묻혀** 읽기 어렵다는 비판을 받았다. QTE 타이밍이 프롬프트와 어긋나 보인다는 지적, 카메라 문제가 가끔 있다는 지적도 있다.

**가져올 원칙**:
1. **컷은 음악 구간의 경계(비트 드롭)에만** 쓴다 — 아무 때나 끊지 않는다.
2. **카메라를 잠그면 화면 밖 위협을 어떻게 알릴지 같이 정해야 한다.** 잠근 채 위협을 화면 밖에 두면 실패한다.
3. 프롬프트가 보이는 순간과 실제 입력 창이 어긋나 보이면 안 된다 — 우리 링도 마찬가지다.

### 3-3. Batman: Arkham 시리즈 (Dead as Disco의 원류)

- **[출처]** 카운터는 **적 머리 위 표식**으로 알린다. 적들은 칠 때를 분명히 예고하고, 카운터 창이 넓다(40~50프레임).
- **[관찰]** 위협 위치를 화면이 아니라 **적의 몸**에 붙이므로 카메라가 어디를 보든 정보가 같이 따라간다. 마지막 적 처치 때는 슬로우 + 시네마틱 카메라로 넘어간다(입력이 없는 순간).

### 3-4. God of War (2018) · Ragnarök

- **[출처]** 1:1이 아니라 **무리**와 싸운다는 전제다. 후열 적이 전열 적 뒤로 보이게 배치하고, 화면 밖 적은 Kratos 기준 **마지막으로 있던 사분면**에 머물게 해 공간감을 유지한다. 화면 밖 위협은 방향 화살표로 알린다.
- **[출처]** Ragnarök는 공격 경고 시스템을 쓴다.

**가져올 원칙**: *카메라를 넓히는 대신 적의 배치를 카메라에 맞춘다.*

### 3-5. Bayonetta · 일반론 (Signals and Light)

- **[출처]** 카메라 민감도로 세 갈래가 있다 — **화면 밖 적은 공격하지 않는다**(Bayonetta) / 화면 밖 공격이 가능하지만 확률을 낮춘다(공격 티켓 비용을 높인다) / 아무 방향에서나 친다(소리·인지에 기댄다).
- **[출처]** 전투 원(combat circle): 플레이어 둘레에 자리를 두고 가까운 적이 그 자리로 흩어진다. 카메라를 돌리면 **공격 전에 화면 안 자리로 들어오게** 하는 규칙을 덧붙일 수 있다.
- **[출처]** 화살표는 공격 종류와 거리를 못 알린다 — 적을 직접 보는 것보다 정보가 적다.

---

## 4. 기법 카탈로그 — 우리 게임에 대입

각 기법의 우리 쪽 접점과 위험을 적는다. 가설 번호(H)는 §2-1.

### T1. 판정 구간 구도 동결 (Hi-Fi Rush 패리 배틀) — H1 · H4 · H7
- **무엇**: 링이 떠 있는 동안(`OnPatternQueued`의 스폰 ~ `Deadline`) 카메라 yaw·돌리 갱신을 멈추거나 아주 느리게 한다. 카메라 이동은 패턴과 패턴 사이에만.
- **접점**: `CameraDirector`가 이미 `PatternHandler` 이벤트를 듣는다. 링 노출 구간은 `PatternQueuedInfo.StartTime`·`Deadline`으로 안다.
- **⚠ 위험**: CameraCalm Step 7(대시 구간 yaw 정지)이 **"도착 뒤 회전이 몰린다"**로 롤백됐다. 동결은 같은 함정에 빠질 수 있다 — 패턴은 거의 쉬지 않고 이어지므로(노출 0.5초 > 엔트리 간 최소 간격 0.4초라 링은 **거의 항상** 떠 있다, §3) "사이"가 사실상 없다. **동결 대신 "구도가 애초에 안 움직여도 되는 배치"(T2)가 먼저다.**

### T2. 결투 축 측면 2샷 (대전격투 · Hi-Fi Rush 패리 배틀) — H2 · H3 · H4
- **무엇**: 카메라를 플레이어 등 뒤가 아니라 **결투 축에 수직인 쪽**에 둔다. 플레이어와 적이 화면 좌우에 서므로 **몸이 겹칠 수가 없다**. 링은 적 쪽 반 화면에 뜬다.
- **접점**: 축은 `DuelPlan`에 이미 있다(§11-2). 관통으로 축이 뒤집혀도(§11-9) **카메라는 같은 쪽을 유지**하면 좌우만 바뀌고 화면은 안 돈다(180도 법칙). 상대가 바뀌는 경계에서만 축이 크게 바뀐다.
- **⚠ 위험**: 측면 vcam은 한 번 폐기됐다(`docs/CameraSwitch/`) — 단, 그때 문제는 **시간마다 앵글을 바꾼 것**이었지 측면 구도 자체가 아니다. 대시 방향이 화면 깊이 방향이 되면 이동이 안 읽힐 수 있다. 다수 교전에서 적이 축 위에 일렬로 서면 다시 겹친다.

### T3. 컷은 경계에서만, 회전은 하지 않는다 (Dead as Disco 비트 드롭) — H4
- **무엇**: 상대가 바뀌어 구도를 크게 바꿔야 하면 **돌리지 말고 끊는다.** 끊는 시점은 마디 경계·처치 직후처럼 입력이 비는 순간.
- **접점**: `yawCutThreshold`(90°)가 이미 있다. 남은 것은 *언제* 끊느냐 — 지금은 각도만 본다. 처치 순간(`OnEnemyBurst`) 또는 마디 시작(`SongChart.beatsPerBar`)에 묶을 수 있다.
- **⚠ 위험**: 컷 직후 링 9개가 한 프레임에 다른 자리로 순간이동한다 — 링이 떠 있는 동안 끊으면 키 위치를 다시 찾아야 한다.

### T4. 교전 적 전원 + 다음 상대 후보를 담는다 (God of War 후열 가시) — H5
- **무엇**: `TargetGroup`에 교전 적 전원을 넣는다. 다음 상대 후보(`standbyOpponent`)를 낮은 가중치로 넣으면 대시 방향이 미리 보인다.
- **접점**: CLAUDE.md §11-6이 "카메라 칸"을 다수 교전의 남은 자리로 적어 뒀다. `EnemyDirector.IsEngaged`가 집합의 유일한 질문 지점.
- **⚠ 위험**: §7-2 — 멤버를 넣었다 뺐다 하면 바운드가 튄다(그래서 고정 2칸). 고정 N칸 + 가중치 램프가 필요하다.

### T5. 적 화면 크기를 고정한다 — H3
- **무엇**: 돌리를 "둘을 담는 거리"가 아니라 **"교전 적이 화면 높이의 X%"**로 정한다. 링 오프셋이 픽셀 고정이므로 적 크기가 고정되면 링–몸 관계가 매 패턴 같아진다.
- **접점**: `GroupFraming`(DollyOnly)을 쓰는지, 직접 거리 계산으로 바꾸는지가 결정점. 반대로 링 오프셋을 **적의 화면 크기에 비례**시키는 길도 있다(`PatternHandler`, 카메라를 안 건드림).
- **⚠ 위험**: 대시 중(11m) 플레이어가 화면 밖으로 나갈 수 있다.

### T6. 흔들림 예산 — 판정 중에는 흔들지 않는다 — H7
- **무엇**: 쉐이크·펀치·줌은 **임팩트 이후**에만. 지금 임팩트 줌은 임팩트 0.3초 전부터 조이는데, 그 구간은 마지막 노드 판정 창이다(`Deadline` = 마지막 노드 + `goodWindow` 0.1초, 임팩트는 그 뒤).
- **접점**: `zoomLeadTime`(0.3), 카탈로그 값. 다음 패턴의 링이 이미 떠 있는 동안의 쉐이크도 같은 문제다.
- **⚠ 위험**: 타격감 감소 — 히트스톱(애니메이터만 멈춤)이 그 몫을 대신할 수 있는지 봐야 한다.

### T7. 가림 처리 — H2 · H6
- **무엇**: 카메라–교전 적 사이를 가리는 플레이어·비교전 적을 디더/투명 처리하거나, 비교전 적을 카메라–적 선분에서 비켜 세운다.
- **접점**: 비켜 세우기는 이미 있는 관용구다 — `EnemyRing.SeparationPush`·`KeepOutOfDuelLane`(§11-2)이 플레이어–상대 **통로**를 비운다. 같은 식으로 **카메라–상대 통로**를 하나 더 비우면 새 개념이 0개다. God of War의 "적 배치를 카메라에 맞춘다"와 같은 방향.
- **⚠ 위험**: 플레이어 몸 가림은 이격으로 못 푼다(플레이어는 안 민다) — 그건 T2 구도나 셰이더 처리가 필요하다.

### T8. 화면 밖 위협 — Dead as Disco 실패 사례 대비
- 기습은 이미 **우하단 고정 닷지 포인트 + 아웃라인**이다(§11-8) — Arkham·GoW 쪽 해법과 같은 결이고, Dead as Disco의 "잠긴 카메라 + 배경에 묻힌 위협" 실패를 피하고 있다.
- 남은 질문: 기습자가 화면 밖일 때 아웃라인이 무의미하다. 우하단 포인트에 방향을 더할지, Bayonetta처럼 **화면 안 적만 기습 후보**로 할지(`PickIdleAmbusher`에 절두체 조건 한 줄).

### T9. 박 동기 카메라 (Hi-Fi Rush의 세계 박 동기) — 범위 밖 권고
- 세계가 박에 맞춰 움직이는 것은 Hi-Fi Rush의 정체성이지만, **카메라를 박에 흔들면 링 앵커도 박마다 흔들린다.** 가시성 개선이 아니라 반대다. 하려면 배경·프롭 쪽에서 한다.

### T10. 시네마틱 컷인은 입력이 없는 순간에만 (Arkham 마지막 일격 · Hi-Fi Rush 피니셔)
- 이미 그렇게 하고 있다 — 마무리 실루엣(§14)은 곡의 마지막 판정이 끝난 뒤, 인트로(§7-2)는 곡 시작 전. 새 컷인을 만든다면 같은 규칙(판정이 남아 있지 않은 구간)을 지킨다.

---

## 5. Plan 전에 잴 것

가설(H1~H7) 중 무엇이 실제로 큰지 모르는 상태다. 감으로 고르면 CameraCalm Step 7처럼 되돌릴 수 있으니 먼저 잰다. 전부 `PatternHandler.LateUpdate`(링 앵커 계산 지점)와 `CameraDirector`에 디버그 로그 몇 줄이면 된다.

| 측정 | 가설 | 방법 |
|---|---|---|
| 링 노출 중 앵커 화면 이동 속도(px/s) 분포 | H1 · H4 · H7 | 노출 중 링 앵커의 프레임 간 이동량 |
| 링 노출 중 카메라 yaw 변화량 | H1 · H4 | 패턴별 노출 구간 `rigYaw` 최대−최소 |
| 앵커 클램프 발생 비율 | H3 · H5 | `ringScreenMargin` 클램프에 걸린 프레임 수 |
| 적 골반 투영이 플레이어 화면 바운즈 안에 든 비율 | H2 | 플레이어 렌더러 바운즈 투영과 비교 |
| 교전 적 화면 높이 분포 | H3 | 적 렌더러 바운즈의 화면 높이 |
| 노출 중 쉐이크·줌·펀치가 켜져 있던 비율 | H7 | 각 오프셋이 0이 아닌 프레임 |

⚠ 오토플레이(§8)는 패턴을 실패하지 않아 관통·축 뒤집힘이 정상 경로로 나온다 — 측정에는 오히려 충분하다. 실패 경로(후퇴 없음 = 제자리)는 카메라에 차이를 거의 안 낸다.

---

## 6. 정리 — 권고 방향

1. **근본 진단**: 우리 게임의 모든 패턴은 Hi-Fi Rush의 **패리 배틀과 같은 성질**(정해진 키·정해진 박)인데, 카메라는 **자유 전투용**(등 뒤 추종·그룹 프레이밍·임팩트 연출)으로 짜여 있다. 그리고 링이 적 몸에 붙어 있어 카메라 움직임이 곧 **입력 UI의 움직임**이 된다.
2. **우선 후보**: T2(결투 축 측면 2샷) — 가림·크기·관통 회전(H2 · H3 · H4)을 구도 하나로 동시에 없앨 수 있다. T6(판정 중 흔들림 금지)은 값 조정 위주라 싸다.
3. **조심할 것**: T1(동결)은 CameraCalm Step 7 롤백과 같은 함정이 있다. T3(컷)은 링이 떠 있는 동안이면 링이 순간이동한다.
4. **결정이 필요한 질문**(Plan 단계):
   - 등 뒤 3인칭 시점을 유지할 것인가, 측면 2샷으로 갈 것인가? (게임의 인상이 바뀌는 결정이다)
   - 카메라를 바꾸는 대신 **링 쪽을 카메라에 덜 묶는** 길(링 앵커에 약한 스무딩, 링 오프셋을 적 화면 크기에 비례)도 같이 볼 것인가? CLAUDE.md §1은 스무딩을 일부러 안 걸었다.
   - 측정(§5)을 먼저 할 것인가?

---

## Sources

- [3D Toon Rendering in Hi-Fi RUSH — GDC Vault](https://gdcvault.com/play/1034330/3D-Toon-Rendering-in-Hi)
- [Developing 'Hi-Fi RUSH' Backwards and Finding Our Positive Gameplay Loop](https://navi.worldtradeshow.tv/?p=280461)
- [CEDEC 2023 Hi-Fi RUSH 강연 기사 — Game*Spark](https://www.gamespark.jp/article/2023/08/30/133508.html)
- [Hi-Fi Rush review — Gaming Trend](https://gamingtrend.com/reviews/hi-fi-rush-review-is-your-heart-pounding-with-the-beat/)
- [Hi-Fi Rush review — Prima Games](https://primagames.com/gaming/hi-fi-rush-review)
- [Hi-Fi RUSH Review Summary — Vaporlens](https://vaporlens.app/app/1817230/hi_fi_rush)
- [Dead as Disco Early Access Review — Indiecator](https://indiecator.org/2026/06/25/dead-as-disco-early-access-review/)
- [Dead as Disco Early Access Review — indie-games.eu](https://www.indie-games.eu/?p=40688)
- [Dead as Disco Early Access Review — Neowin](https://www.neowin.net/reviews/dead-as-disco-early-access-review-brawl-to-the-beat-inside-incredible-music-videos/)
- [Dead as Disco Preview — Fingerguns](https://fingerguns.net/features/2026/04/14/dead-as-disco-preview-pc/)
- [5 ways Dead as Disco will get you brawling — Epic Games Store](https://store.epicgames.com/news/5-ways-dead-as-disco-will-get-you-brawling-on-the-dance-floor)
- [Batman: Arkham Asylum Combat — StrategyWiki](https://strategywiki.org/wiki/Batman:_Arkham_Asylum/Combat)
- [Batman Arkham Design Analysis Part 1 — Game Developer](https://gamedeveloper.com/design/batman-arkham-design-analysis-part-1-)
- [Evolving Combat in 'God of War' for a New Perspective (GDC)](https://videohighlight.com/v/hE5tWF-Ou2k)
- [How God of War's combat evolved to match its new camera — Game Developer](https://gamedeveloper.com/design/see-how-i-god-of-war-i-s-combat-evolved-to-match-its-new-camera-system-at-gdc-)
- [How do enemy attacks work with the CAMERA? — Signals and Light](https://signalsandlight.substack.com/p/how-do-enemy-attacks-work-with-the)
- [Six ingredients for a dynamic third person camera — Unreal Engine](https://www.unrealengine.com/en-US/tech-blog/six-ingredients-for-a-dynamic-third-person-camera)
