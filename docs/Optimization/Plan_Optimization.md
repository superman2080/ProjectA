# Plan — 튜토리얼 프레임 드랍 최적화 (2026-11-26)

근거: `Research_Optimization.md`. 사용자 결정(2026-11-26): **제안 전부 진행 + 실시간 조명은 Mixed로 굽는다.**

## 단계
- [x] Step 1: **Tripo HD 소품 감면**(Blender MCP Decimate) — 형광등 · 바퀴 멈춤턱 · 사무실 책상 · 의자 · 서류함 · 블라인드 창. 같은 경로 FBX 덮어쓰기. ⚠ 다시 내보내면 임포트 축이 바뀔 수 있다 → 감면 전후 **씬 인스턴스의 월드 바운드를 비교**해 어긋나면 인스턴스 회전을 맞춘다.
- [x] Step 2: **카메라 원거리로 구역 분리**(제안 2 · 4 통합) — 사무실 vcam 넷 원거리 30m, 주차장 vcam(게임플레이 · 낙하 컷 셋) 60m. 사무실(z −60)과 주차장(원점)은 60m 넘게 떨어져 서로 안 그린다(오클루전 굽기 · 루트 끄기보다 단순하고 적 배치 순서와 무관).
- [x] Step 3: **그림자 정리** — 점광원 `DeckTop_B` 그림자 끔, 형광등 · 멈춤턱 · 펜스의 그림자 드리우기 끔, URP `PC_RPAsset` 캐스케이드 4 → 2 · 그림자 거리 50 → 30(⚠ 이 에셋은 전 씬 공용).
- [x] Step 4: 사무실 연출 배우 `Kira_OfficeActor`를 사무실 장면 뒤 끔(시퀀스 `SetActive` — `OfficeCams` 끄는 자리에).
- [x] Step 5: **적 로우폴리** — Blender MCP로 `HannyaYakuza.fbx` 몸 · 가면 감면(웨이트 유지, 목표 몸 2만 이하), `Tools/Tutorial Enemy/Build Hannya Yakuza` 재실행, 시체 12세트 재굽기(제자리 수정 — GUID 유지).
- [x] Step 6: **Mixed 조명 굽기** — 실시간 조명 전부 `Mixed`, 조명 모드 Shadowmask, 정적 배경(주차장 · 사무실 · 네온 거리)에 Contribute GI + 해당 FBX `Generate Lightmap UVs`, 동적 물체(플레이어 · 적 · 배우)용 라이트 프로브(주차장 · 사무실), 굽기.
- [x] Step 7: **스파이크** — 플레이 한 바퀴의 셰이더 변형을 `ShaderVariantCollection`으로 저장해 그래픽 설정의 미리 불러오기에 넣는다.
- [x] Step 8: **재측정** — Research와 같은 방법(구간 셋) + GPU 프로파일러 모듈. 전후 표를 Research에 덧붙인다. 개발 빌드 측정은 수동 절차로 문서화.
- [x] Step 9: 문서 — `Assets_Tripo.md`에 "배경 소품은 임포트 전 감면" 규칙, `Plan_TutorialScenario` G-4 형광등 수 메모.
- [x] Step 10: QA — 감면 소품 외형 · 위치, 그림자 · 라이트맵 결과 화면, 적 모션 · 절단, 컷 구도(원거리에 잘리는 것 없음).

## 구현하며 바뀐 것 (2026-11-26)
- Step 1: 감면 — 형광등 103,956 → 1,161 · 멈춤턱 96,458 → 300 · 책상 106,214 → 3,998 · 의자 99,076 → 4,000 · 서류함 103,375 → 2,999 · 블라인드 122,871 → 5,993. 내보내기는 `bake_space_transform` 끔 · `FBX_SCALE_UNITS`(이 조합이라야 Tripo 원본의 루트 X 270° · 크기가 그대로 — 임시 폴더로 검증). 씬 인스턴스 50개 월드 바운드 차이 ≤ 8mm. 원본 백업은 작업 scratchpad `props_before/`.
- Step 2: 구역 끄기는 루트를 끄는 대신 **원거리**로 — 사무실 vcam 30m · 주차장 vcam 60m(+ Main Camera 60m). 두 구역은 60m 넘게 떨어져 서로 안 그린다.
- Step 3: 그림자 드리우기 끈 렌더러 120개(`UnderDeck` · `WheelStops` · `Fence` · `StreetLights` · 사무실 형광등), `DeckTop_B` 그림자 끔, `PC_RPAsset` 캐스케이드 2 · 거리 30(⚠ 전 씬 공용).
- Step 5: 적 몸 66,662 → 15,999 · 가면 32,796 → 3,998(합친 메시 정점 5.8만 → 1.4만, 삼각형 9.9만 → 2만). 아바타 · 본 위치 · 바운드 원본과 같음(임시 폴더 검증). 시체 12세트 제자리 재굽기(99MB → 32MB). 고폴리 원본 백업 scratchpad `HannyaYakuza_highpoly.fbx`.
- Step 6: 조명 38개 Mixed, 조명 모드 Shadowmask, 큰 면 20개(주차장 바닥 · 데크 · 네온 건물 · 사무실 벽/바닥/천장)만 라이트맵 + UV2 생성, 나머지 정적 248개는 라이트 프로브(UV2 불필요), 프로브 그룹 `Garage/Probes_Garage` · `Office/Probes_Office`(484개). 라이트맵 1장. 실시간으로 남은 것은 Directional 3개(그림자 없음). ⚠ 씬이 쓰던 `DojoLighting.lighting`은 `BattleScene` · `CombatRig`와 공용이라 **되돌리고** 튜토리얼 전용 `Assets/01. Scenes/Tutorial_Lighting.lighting`을 만들었다. ⚠ 품질 설정 `shadowmaskMode` Distance Shadowmask → Shadowmask(전 씬 공용).
- Step 7: `Assets/Settings/Tutorial_ShaderVariants.shadervariants`(셰이더 41 · 변형 71, 튜토리얼 사무실 → 드릴 한 바퀴) → 그래픽 설정 Preloaded Shaders.
- Step 8: 결과는 `Research_Optimization.md` §5. 개발 빌드 측정은 수동 절차(§5 끝).
- Step 10: QA 결과 `QA_Optimization.md` — 확정 버그 0. 미확인: 플레이 중 절단 · 파란 적 사망, 키라 실루엣이 어두운 것(원래 검정 의상인지 확인 필요). QA가 남긴 `tutorial_done` 플래그는 지웠다.
