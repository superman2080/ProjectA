# Studio — Pattern Studio 상세

> 루트 `CLAUDE.md`에서 옮겨 온 섹션이다(§ 번호 유지). 이 폴더 파일을 다룰 때 자동으로 읽힌다. 다른 §는 루트의 '섹션 위치' 표를 본다.

### 17. Pattern Studio — 저작 환경 하나 (PatternStudio)
- **패턴 저작 툴은 `Tools/Pattern Studio` 창 하나다.** 옛 창 8개(Pattern Action Editor · Slash Path Tool · Weapon Bone Bake · Key Slash Tool · Beat Clip Tool · Pattern Chart Tool · Pattern Effect Tool · Mesh Slice Baker)는 **작업 흐름 단계**(1 클립 준비 · 2 패턴 만들기 · 3 동작 · 4 절단 · 5 이펙트 · 6 채보 배치)와 **자원**(박 라이브러리 · 키 세트 · 메시 절단 · 무기 본 굽기)이 됐다. 문서·코드의 옛 창 이름은 그 단계를 가리킨다.
- **각 툴은 `StudioPanel`(ScriptableObject)이고 본문은 `EditorWindow` 시절 그대로다** — 베이스가 `EditorWindow` 멤버(`position` · `Repaint` · `ShowNotification` · `hasUnsavedChanges` · `SaveChanges`)를 같은 이름으로 대신하고, `OnGUI`/`Update`/`OnFocus`는 창이 리플렉션으로 부른다. ⚠ 클래스 이름은 `…Window`로 남았다. ⚠ `EditorPrefs` 키도 그대로다. ⚠ 패널은 `HideFlags.DontSave`라 **리컴파일을 넘어 살아남고 비직렬화 필드만 비워진다** — 편집 상태를 패턴에서 다시 읽어야 하는 패널은 `OnEnable`에서 다시 읽는다(동작 패널).
- **선택한 패턴은 모든 단계가 공유한다**(`ContextPattern`/`ApplyContextPattern`). 동작 ↔ 이펙트는 스크럽 시각도 넘긴다(`ScrubTime`). 다른 툴로 보내는 버튼은 `PatternStudioWindow.Show(Page, pattern)` 하나다.
- **점검 목록(`StudioChecks`)은 읽기만 한다** — 런타임 폴백(적 클립 없음 → 기본 반응, 커브 없음 → 1.5m, 절단면 없음 → 기본 세트 …)을 글로 보여 줄 뿐 새 규칙을 만들지 않는다. 결과는 캐시하고 패턴 변경·창 포커스·`다시 점검`에서 비운다.
- **콤보는 동작 단계에서 노드별로 저작한다** — 노드마다 플레이어 클립 + 적 맞는 동작(`comboVariants[i].clip`/`.enemyClip`)이 짝으로 열리고, 자리·배속은 **런타임 `KeySlashPlayback.Resolve`/`ResolveEnemy`를 그대로 부른다**(노드 시각 = 미리보기 BPM × 노드 간격). 콤보 패턴에는 결정타·합 칸이 없다. ⚠ 콤보의 Impact 폴백은 **트림 시작**이다(합·결정타의 '트림 끝'과 반대). 마지막 노드 절단면은 `4 절단`이 키 세트와 **같은 함수**(`KeySlashToolWindow.BakeCuts`)로 굽는다.
- **일반 공격 패턴 → 콤보는 `3 동작`의 `콤보로 바꾸기`**(docs/PatternToCombo, `Pattern.EditorConvertToCombo`) — 노드 0…n−2 ← 합 슬롯, 마지막 ← 결정타. 옛 슬롯은 남는다(콤보 변주를 비우면 원래대로). 라이브러리 연결·절단면은 안 옮긴다.
- **노드 키 편집은 상단 바의 `노드 편집`**이다(docs/PatternNodeEdit) — 키 팝업(1~9) · 끝에 추가 · 삭제. 노드 수에 묶인 리스트(콤보 변주 · 합 · 노드 거리 커브 · 이펙트 큐 노드 번호 · 콤보 전체 칼질 면)는 `Pattern.EditorAddNode`/`EditorRemoveNode` 한 곳이 맞춘다(지운 노드를 가리키던 큐는 −1로). ⚠ 채보가 쓰는 패턴의 노드 수를 바꾸면 그 엔트리는 재생 때 건너뛰어진다(입력 시각 개수 불일치) — 확인 창이 채보·엔트리 수를 알려 주고 채보는 자동으로 안 고친다. 이름 끝 `(…)`는 편집 전 이름의 규칙(일반 = 0부터 인덱스, 콤보 = 1부터 키)으로 따라 바뀐다. 저장 안 된 패널이 있으면 막힌다.
- **마크 편집 UI는 `ClipMarkEditor` 한 벌**이다(박 라이브러리 · 키 세트 · 동작이 공유). 무엇을 저장하는가는 부르는 쪽이 정한다.
- 가이드: `docs/!Guides/Guide_PatternStudio.md` · 상세: `docs/PatternStudio/`
