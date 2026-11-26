# Research — 팩스 걸어가서 집기 (FaxWalkPickup)

요청: ① 튜토리얼 컷신 Idle이 빨라 보이고 몸이 계속 흔들리는 원인 분석 ② 숙일 때 하반신이 안 따라와 부자연스러움 ③ 손 집기(IK) 속도를 늦추고, 멀리서 천천히 걸어와 팩스 앞에서 집도록 변경.

측정은 전부 에디터(Unity 6000.3.11f1, `Tutorial.unity`)에서 `unity command eval`로 했다.

---

## 1. Idle 흔들림 — 원인 분석

### 1-1. 쓰는 곳
| 배우 | 구동 | 클립 |
|---|---|---|
| `Office/Kira_OfficeActor` | Animator 컨트롤러 `Talking_Casual_Idle.controller`(상태 하나, speed 1, 배속 파라미터 없음) | `Talking_Casual_Idle`(3.33초 루프, 30fps) |
| `Garage/Kira_CutsceneDouble/Model` | `TL_Tutorial_GarageDrop` `Double Motion` 트랙(컨트롤러 없음) | 같은 클립, 0 ~ 5.5초, timeScale 1 |

### 1-2. 재생 속도는 정상이다 (측정)
- 플레이 중 사무실 배우를 프레임마다 기록(12.1 ~ 14.2초, 89프레임): `Animator.speed = 1`, `normalizedTime`이 초당 0.30씩 증가 = 1 / 3.33초 → **정확히 1배속**. `Time.timeScale = 1`.
- 클립 자체 품질(100등분 샘플링): 프레임 간 가속도 최대 0.4mm, 끊김·튐 없음. 루프 처음/끝 포즈 일치(`loopPose` 꺼짐이어도 hips 차 0).
- 카메라: 사무실 vcam 4개(`Cam_KiraOffice` · `Cam_FaxInsert` · `Cam_FaxClose` · `Cam_Walkman`)와 `Cam_FaxShoulder` · `Cam_DropBack`은 **추적 대상·노이즈 없는 고정 카메라**. 화면이 흔들리는 게 아니다.
- `Drop_Path`(대역 위치)는 0 ~ 6초 동안 상수 — 대역이 미끄러지지도 않는다.

### 1-3. 흔들려 보이는 진짜 원인 — 클립의 내용
`Talking_Casual_Idle`은 **"말하는 중" 대기 동작**이다(Dialogue_Anims 팩, 제스처 클립들과 섞어 쓰는 베이스). 숨쉬기 대기가 아니라 대화 리듬의 끄덕임·손 움직임이 들어 있다.

| 뼈 | 한 루프(3.33초) 동안 | 
|---|---|
| Head | 회전 누적 **12.4°**, 앞뒤 2.3cm — 플레이 기록에서 2초 안에 피치 338° → 345° 끄덕임 |
| Chest | 회전 누적 6.5°, 앞뒤 1.8cm |
| 손 (L/R) | 회전 누적 **25° / 31°**, 2.5cm |

- 3.33초짜리 짧은 루프라 같은 끄덕임이 **분당 18번** 반복된다 → "빠르게 계속 흔든다"로 읽힌다.
- 사무실 샷이 **허리 위·인서트 근접 고정 샷**(FOV 38~40)이라 2cm·12°가 화면에서 크게 보인다.
- ~~주차장 `Cam_FaxShoulder`에서 손에 든 팩스가 같이 흔들린다~~ — 정정: `HandFax`는 화면 Canvas라 손과 무관하다. 어깨 위 근접 샷에서 몸 · 머리 끄덕임이 보이는 것은 같다.

**결론**: 배속 문제가 아니라 **대화용 Idle을 '가만히 서 있는' 장면에 쓴 것**이 원인이다. 대처는 둘 중 하나:
- (가) 조용한 대기 클립으로 교체 — 후보: `99. External Assets/CombatGirlsCharacterPack/School_Katana_Girl/Animations/Normal/Idle.fbx`, `Samurai_Katana/Animations/Basic/StandIdle.FBX`(칼 없는 자세 여부는 눈으로 확인 필요).
- (나) 같은 클립을 느리게 — 컨트롤러 상태 speed / Timeline clip timeScale 0.5 ~ 0.6. 끄덕임 주기만 늘고 폭은 그대로라 근접 샷의 팩스 흔들림은 남는다.

---

## 2. 지금의 팩스 집기 (`TL_TakePaper`, 1.4초)

| 시각 | 마커 | 시간 | 숙임 |
|---|---|---|---|
| 0.00 | LookAt(종이) | 0.5 | — |
| 0.20 | Reach(왼손, 종이) | 0.6 | 1 |
| 0.80 | Grab | — | — |
| 0.85 | MoveTo(가슴 앞) | 0.5 | 0.4 |
| 0.85 | LookAt(가슴 앞) | 0.5 | — |

- 배우 위치 `(-0.07, 0, -59.76)` yaw 340° — **책상 앞에 이미 서 있고 걸어가지 않는다**. 종이 `PaperAnchor` `(-0.26, 0.73, -59.56)`, 오른 어깨에서 **0.69m**(닿는 범위 0.65m를 넘어서 숙임 1이 필요했다).
- 사무실 크기: 왼벽 x = −1.75, 뒷벽 z = −58.75, 책상 `(0, 0, -59.25)`, 의자 `(1.05, 0, -59.7)`, 서류장 `(-1.25, 0, -59.1)`, 팩스 `(-0.3, 0.72, -59.2)`. 카메라 쪽(−z)에 벽이 없다.
- 시퀀스(`Seq_Tutorial` 3-1): `Cam_KiraOffice` 0초 → `TL_TakePaper` → `Doc` Show → … (`Scenario_Tutorial.md` 3-1).

### 2-1. "빠르다"의 원인 (코드)
`HandGrabRig.Update`:
```csharp
float step = dt / blendDuration;          // blendDuration = 0.3 (씬 값)
leanWeight = Mathf.MoveTowards(leanWeight, leanGoal, step);
```
- **숙임·시선 무게는 마커의 `duration`을 안 본다** — 손은 0.6초에 걸쳐 가는데 허리는 언제나 **0.3초에 0 → 1**(= 50°)로 꺾인다. 팔 무게(`h.weight`)도 같은 0.3초.
- 마커 간격 자체도 짧다 — 보고(0) → 뻗고(0.2) → 쥐고(0.8) → 들기(0.85)가 1.4초 안.

### 2-2. 하반신이 안 따라오는 원인 (리그 구성)
- 숙임 제약 `Lean`은 `MultiAimConstraint` **하나**, 대상 뼈 **`Spine` 하나**(한계 ±60°). `maxLeanDegrees` = **50**(씬 값; Character/CLAUDE.md는 45로 적혀 있다).
- 그래서 숙임 1이면 **척추 한 마디가 50° 꺾이고 골반·다리는 Idle 그대로 수직**이다. 사람은 같은 높이를 집을 때 골반을 뒤로 빼며 고관절로 숙이고 무릎을 약간 굽힌다 — 이 차이가 "몸만 기울어진" 느낌이다.
- 다리 IK(발 고정) · 골반 제약은 없다. 골반을 돌리면 다리가 통째로 따라 돌아 발이 뜬다 → 골반을 쓰려면 발 고정 Two Bone IK가 같이 필요하다.

### 2-3. 걷기에 쓸 수 있는 것
- 배우는 `applyRootMotion = false`, 컨트롤러 = 대기 상태 하나. 걷기 상태 없음.
- 걷기 클립: `05. Animations/Clip/Move/Walk.anim` · `WalkForward.anim` · `Walk_F_Anim.anim` · `Sp_Walk.anim`(루트 모션 유무·속도는 확인 필요).
- `SequenceSystem/Steps/MoveToStep`은 `transform.position` 대입 이동만 한다 — **걷는 애니메이션을 안 튼다**(플레이어는 무버가 다리를 움직이지만 배우는 Idle 그대로 미끄러진다).
- 선례: 주차장 컷은 **Timeline이 위치(`Drop_Path`)와 동작(`Double Motion`)을 둘 다 몬다**(`Plan_TutorialScenario.md` E). 사무실도 이미 `TL_TakePaper`가 배우를 `HandGrabTrack`으로 몰고 있다.
- ⚠ Timeline Animation 트랙이 끝나면 Animator는 컨트롤러로 돌아간다 — 위치를 Transform 커브로 몰면 Timeline 종료 시 값이 되돌아갈 수 있다(`Drop_Path`는 끝 키 `Hold` + `CutsceneDouble` 넘겨주기로 해결). 루트 모션 클립이면 Timeline이 실제 Transform을 옮기므로 끝난 자리에 남는다.

---

## 3. 부수 사항
- 측정 중 사무실 배우 뼈를 샘플링해 바뀐 자세는 구현 시작 때 저장본 값으로 되돌렸다(35개 Transform).
