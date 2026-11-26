# 폰트 바꾸기 · 새 텍스트에 폰트 붙이기

게임의 TMP 텍스트는 폰트를 직접 들지 않는다. **역할**만 고르고, 실제 폰트는 `Assets/04. Datas/Resources/FontLibrary.asset` 한 곳에서 받는다(UI/CLAUDE.md §4-1).

## 역할
| 역할 | 쓰는 곳 | 지금 폰트 |
|---|---|---|
| `Body` | 한글 본문 — 대사 · 바크 · 안내 | NotoSansKR SDF |
| `Display` | 숫자 · 일본어 · HUD 강조(레인 숫자, 콤보) | mplus-2c-bold SDF Dynamic |
| `Basic` | 라틴 기본(옛 TMP 기본 텍스트) | LiberationSans SDF |
| `DialogName` | 대사 창 이름표 | NotoSansKR SDF |

## 폰트를 바꾸려면
1. 새 폰트로 TMP Font Asset을 만든다(`Window > TextMeshPro > Font Asset Creator`, 한글은 Dynamic 권장).
2. `FontLibrary.asset`의 해당 역할 칸에 넣는다. 끝 — 그 역할의 모든 텍스트가 다음 실행부터(에디터에선 바로) 바뀐다.
3. ⚠ 외곽선 · 그림자 같은 머티리얼 프리셋을 쓰던 텍스트는 새 폰트 기본 머티리얼로 바뀐다 — 필요하면 새 폰트용 프리셋을 다시 만든다.

## 새 텍스트를 만들면
- TMP 텍스트에 `FontRoleBinding`을 붙이고 역할을 고른다.
- 여럿이면 `Tools/Fonts/Bind TMP Texts (Open Scenes)` / `(All Prefabs)` — 지금 폰트를 보고 역할을 추정해 붙인다(이미 붙은 건 건드리지 않는다). 씬은 직접 저장한다.

## 역할을 더하려면
`FontLibrary.cs`의 `FontRole` 끝에 값을 붙이고(서수가 직렬화 키다 — 중간에 끼우지 않는다) `FontLibrary.asset`에 칸을 더한다.
