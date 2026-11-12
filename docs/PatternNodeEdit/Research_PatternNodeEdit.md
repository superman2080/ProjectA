# Research — Pattern Studio에서 노드 키 편집 (PatternNodeEdit)

## 0. 요구
Pattern Studio 안에서 패턴의 노드 키(1~9)를 바꾸고 노드를 추가·삭제한다. 지금은 Unity 인스펙터의 `Pattern Datas` 배열이 유일한 수단이다.

## 1. 지금 노드 키를 쓰는 곳
- 데이터: `Pattern.patternDatas`(`PatternData[]`, `index` 0~8 = 키 1~9). 읽기는 `Pattern.AllData`.
- 쓰는 코드: `Pattern.EditorSetNodes(IReadOnlyList<int>)` 하나 — 호출자는 `ComboFinder.cs:351`(콤보 자동 생성)뿐.
- Studio 상단 바(`PatternStudioWindow.DrawHeader`, `:154`)는 `노드 N`을 읽기 전용으로 보여 준다.
- 노드 수 제약: 연타가 아니면 `Pattern.MinNodeCount`(2) 이상, 연타는 정확히 1칸(게이지 자리, `OnValidate`가 에러). 같은 키 반복은 허용(§1).

## 2. 노드 수에 묶인 리스트 (노드를 추가·삭제하면 같이 맞춰야 하는 것)
| 데이터 | 길이 규칙 | 짧을 때 런타임 |
|---|---|---|
| `comboVariants` | 노드 수 (원소 i = 노드 i) | 그 노드는 키 베기 |
| `playerExchangeClips` / `enemyExchangeClips` | 노드 수 − 1 | 합 없음 |
| `nodeDuelCurves` | 노드 수 이하 (원소 i = 노드 i) | 빈 칸은 앞 노드 커브를 이어 씀, 넘치면 `OnValidate` 경고(`Pattern.cs:626`) |
| `effectCues[].nodeIndex` | 노드 번호를 값으로 든다(−1 = 전체) | 범위 밖이면 안 뜸 |
| `comboAllCuts` | 노드 전체 칼질에서 구운 결과 | 노드 구성이 바뀌면 낡는다 |

- 툴 쪽 보정은 이미 둘 있다: `EditorEnsureExchangeLength`(합 칸), `EditorEnsureComboLength`(콤보 칸) — 둘 다 **늘리기만** 하고 `3 동작`의 `LoadFromPattern`이 부른다.

## 3. 채보와의 결합 (가장 큰 위험)
- `SongChartEntry.onsetTimes` 개수 = 노드 수여야 한다. 다르면 `PatternHandler.SetPattern`이 에러를 찍고 **그 엔트리를 통째로 건너뛴다**(`PatternHandler.cs:412~418`).
- 즉 이미 채보에 들어간 패턴의 노드 수를 바꾸면 그 채보들이 조용히 구멍 난다. 키만 바꾸는 것은 안전하다.
- 채보 → 패턴 참조는 `entries[].template`. 툴이 `AssetDatabase.FindAssets("t:SongChart")`로 역참조를 셀 수 있다.

## 4. 파일 이름
- 템플릿 이름이 키 나열을 담는다(`Pattern(1, 4, 7)`, `Combo_Stab_5 (8, 5, 3)`).
- `ComboFinder`는 키가 바뀌면 `AssetDatabase.RenameAsset`으로 이름을 따라 바꾼다(`ComboFinder.cs:333~340`, GUID 유지라 채보 참조 안 끊김). 인스펙터 편집은 이름을 안 바꾼다.
- 콤보 자동 생성 패턴은 `.meta` `userData`에 원본 표식이 있고, 같은 콤보를 다시 생성하면 노드 키를 **덮어쓴다**(`ComboFinder.cs:287`, `:351`).
