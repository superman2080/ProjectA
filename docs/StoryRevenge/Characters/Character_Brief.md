# 캐릭터 제작 브리프 — KILLER TUNE

> 캐릭터 제작 키트(Charakuru)로 3D 모델을 만들 때 에이전트가 먼저 읽는 문서다.
> 이야기 설정의 원천은 `Story_Revenge.md`이고, 이 문서는 그중 **겉모습**만 옮긴다. 둘이 어긋나면 `Story_Revenge.md`를 따른다.

## 1. 공통 규칙

### 시대와 분위기

- 1999년 12월, 일본의 가상 대도시. 한겨울 밤. 버블 붕괴 뒤의 야쿠자 세계.
- 옷차림은 1990년대 말 실제 복식을 따른다(어깨가 넓은 코트, 더블 정장, 기모노, 작업복). 2000년대 이후 유행(슬림핏, 테크웨어, 스니커즈 브랜드 로고)은 쓰지 않는다.
- 소품도 그 시대 물건이다: 워크맨, 카세트테이프, 삐삐, 폴라로이드, 팩스 용지.

### 그림체

- 셀 셰이딩 애니메이션 풍. 게임 화면은 채도를 낮추고 밝기를 단계로 자르는 필름 룩을 씌운다(`CLAUDE.md` §12-1).
- 그래서 **색은 몇 가지 큰 덩어리로 읽혀야 한다.** 잔무늬, 가는 줄무늬, 작은 로고는 화면에서 뭉개진다.
- 기본 색은 검정·짙은 회색·남색·바랜 흰색. 캐릭터마다 강조색 **하나**만 둔다(아래 표).

### 키트 제약 (Charakuru)

- 원본 그림은 **전신이 보이는 한 장**이다. 얼굴과 머리카락이 머리 부위, 목·옷·손발이 몸 부위로 나뉜다.
- 몸은 **T포즈**로 다시 그려지고 발은 어깨너비로 조금 벌린다. 원본 그림의 자세는 자유지만, 옷 구조가 앞뒤로 다 읽혀야 한다.
- **얼굴은 무표정**으로 다시 그려진다(입 다묾, 눈썹 힘 뺌).
- **칼은 모델에 넣지 않는다.** 게임의 무기는 따로 붙는다. 칼집도 몸에 붙이지 않는다(허리띠에 거는 고리 정도만).
- **땀 · 피 · 눈물 · 얼룩 같은 체액은 원본 그림에 넣지 않는다.** 텍스처 생성이 그것을 무늬나 재질로 잘못 읽는다. 땀 · 피는 게임에서 이펙트로 붙인다.
- 흔들리는 부위(머리카락, 코트 자락, 머플러 끝, 기모노 소매)는 키트가 흔들림 뼈를 넣는다. 너무 길거나 많으면 몸에 파고든다 — 무릎 아래로 내려오는 자락은 피한다.

## 2. 키라 (キラー) — 주인공, 플레이어 캐릭터

### 꼭 지킬 것

- **19세 소녀.** 마른 체형, 키는 작은 편(155cm 안팎). 작은 몸으로 조직 전체를 베어 넘기는 대비가 이 캐릭터의 그림이다.
- **얼굴은 화면에 나온다.** 서브컬처 주인공으로서 기억에 남는 얼굴이어야 한다 — 큰 눈, 가늘고 차가운 눈매, 적안. 기본 표정은 무표정(키트 규칙과 같다).
  - 얼굴이 숨는 곳은 팩스 사진 하나뿐이다(이야기 규칙, `Story_Revenge.md` §3). 모델은 숨기지 않는다.
- **이름이 적힌 것을 몸에 달지 않는다.** 명찰, 이니셜, 문신, 조직 배지 없음 — 이름이 없다는 설정은 그대로다.
- **조직의 히트맨 복장이다 — 모든 것이 효율로 설명돼야 한다.** 장식은 없고, 있는 것마다 쓰임이 있다. 기준은 셋이다.
  - **움직임을 막지 않는다**: 몸에 맞는 옷, 걸리거나 펄럭이는 부분 최소.
  - **소리가 안 난다**: 금속·장신구 없음, 고무 밑창.
  - **흔적이 안 남고 군중에 섞인다**: 장갑, 1999년 연말 대도시 거리에 흔한 검정 겨울옷.
  - 예외는 고른 포인트 셋(빨강 머플러·머리끈, 한쪽 이어폰)뿐이다 — 이것들은 효율이 아니라 키라라는 사람의 흔적이고, 그래서 눈에 띈다.

### 겉모습

| 부위     | 내용                                                                                                                                                                                                         | 쓰임                                                      |
| -------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | --------------------------------------------------------- |
| 머리카락 | 검정. 등 날개뼈까지 오는 머리를 높이 묶은 포니테일. 앞머리는 눈썹 길이(눈을 안 덮는다), 옆머리 두 가닥이 뺨선까지. **머플러와 같은 빨강 끈으로 묶고, 끈 끝 두 가닥을 늘어뜨린다**(날개뼈 위에서 끝남)        | 높이 묶어 시야와 목덜미를 비운다                          |
| 얼굴     | 큰 눈, 가늘고 차가운 눈매, **짙은 적안(진홍색 눈동자)**. **눈 하이라이트는 얇은 고리 모양**(포커스 링과 같은 모양 — 박자가 보이는 눈). **왼쪽 광대에 살색 반창고 하나.** 피부는 창백한 편. 점·흉터·화장 없음 | 반창고 = 일하는 몸                                        |
| 목       | 짙은 빨강 니트 머플러를 목에 **바짝 두 번** 감는다. 위쪽이 턱 아래까지. 끝 한 자락이 등 뒤로 짧게(허리 위에서 끝남)                                                                                          | 겨울 거리에서 얼굴 아래를 가리는 평범한 방한구            |
| 겉옷     | 검정 울 코트. **몸에 맞는 품**, 허벅지 중간 길이, 뒤트임으로 다리가 자유롭다. 싱글 브레스트, 숨김 단추, 앞을 연 상태. 소매는 손목에서 끝난다                                                                 | 칼을 뽑는 팔과 다리가 걸리지 않는다. 거리에 섞인다        |
| 안       | 얇은 짙은 남색 터틀넥 니트, **검정 플리츠 스커트(무릎 위 한 뼘)**, 비치는 검정 스타킹                                                                                                                        | 주름이 다리 가동 범위를 막지 않는다. 짧아서 걸리지 않는다 |
| 손       | 얇은 검정 가죽 장갑(손목까지, 손가락에 딱 맞음)                                                                                                                                                              | 지문이 안 남고 칼자루가 안 미끄러진다                     |
| 발       | 검정 가죽 끈 부츠, 정강이 중간 길이, 굽 낮음, **고무 밑창**                                                                                                                                                  | 발소리가 안 난다                                          |
| 허리     | 가는 검정 가죽 벨트. 왼쪽에 칼집을 거는 작은 고리(칼집 자체는 없음), **오른쪽에 검정 삐삐를 끼운다**                                                                                                         | 명령은 삐삐로 온다(`Story_Revenge.md` §4)                 |
| 소품     | 워크맨풍 카세트 플레이어를 코트 오른쪽 주머니에 넣고, 이어폰 줄이 머플러 안쪽으로 올라간다. 1990년대식 작은 귀걸이형 헤드폰(네크밴드·머리띠 없음). **오른쪽 귀에만 끼고 왼쪽은 머플러 위로 늘어뜨린다**      | 한쪽 귀로 오가타의 곡을, 다른 쪽 귀로 적의 박자를 듣는다  |
| 강조색   | **짙은 빨강 하나(머플러 · 머리끈 · 눈).** 나머지는 검정·남색                                                                                                                                                 | 필름 룩에서도 멀리서 읽히는 실루엣 표지                   |

### 피할 것

- 후드, 마스크, 선글라스 — 얼굴을 가리는 장치. 이 캐릭터의 얼굴은 보여야 한다.
- 큰 옷, 긴 소매, 무릎 아래로 내려오는 스커트, 넓은 바짓단 — 걸리고 펄럭인다.
- 교복 — 19세이고 학교 밖 사람이다. 스커트까지만 그 인상을 빌린다.
- 장신구, 금속 장식, 체인, 지퍼 장식, 벨트 버클이 큰 것 — 소리가 나고 빛을 반사한다.
- 파우치·벨트를 여러 개 두른 전술 장비 차림 — 1999년 거리에 섞이지 못하고 '특수부대'로 읽힌다. 효율은 장비 개수가 아니라 덜어 낸 것으로 보여 준다.
- 머플러·머리끈 외의 빨강 — 강조색이 둘이 된다.
- 양쪽 귀에 다 낀 이어폰 — 비대칭이 사라진다.
- 무릎 아래로 내려오는 코트·허리 아래 포니테일·날개뼈 아래 리본 끝 — 흔들림 뼈가 몸에 파고든다.
- 노출이 많은 옷 — 한겨울 1999년 일본 대도시라는 시대 규칙이 먼저다.

### 원본 그림 생성 프롬프트 (초안)

이미지 생성 도구에 그대로 넣는 용도. 키트의 이미지 공정은 이 그림을 기준으로 머리·몸 부위 이미지를 다시 그린다.

```
Full-body character illustration, anime cel-shaded style, single character, plain light gray background, standing straight facing the viewer, arms slightly away from the body, feet shoulder-width apart, whole body visible from head to boots with margin.

A 19-year-old Japanese girl, a professional hitwoman, petite slim build, short height. Expressionless, cool face with large eyes, a sharp cold gaze and deep crimson red irises with thin ring-shaped highlights instead of dot highlights, pale skin, a small skin-colored adhesive bandage on her left cheekbone, no makeup, no scars. Black hair tied in a high ponytail reaching her shoulder blades with a deep red cord whose two ends hang down to the shoulder blades, eyebrow-length bangs that keep the eyes clear, two side locks framing her cheeks.

Practical, efficient late-1990s Japanese winter clothing with nothing decorative: a fitted black wool single-breasted coat ending at mid-thigh with a back vent, concealed buttons, worn open, sleeves ending at the wrists; a thin dark navy turtleneck sweater; a short black pleated skirt ending a hand-width above the knees; sheer black stockings; black lace-up leather boots reaching mid-shin with low heels and rubber soles; thin black leather gloves fitted tightly to the fingers; a thin black leather belt with a small empty loop on the left hip and a small black 1990s pager clipped on the right hip. A deep red knit muffler wrapped tightly twice around the neck up to just below the chin, with one short end hanging down her back above the waist.

A small 1990s portable cassette player in the right coat pocket, with a thin earphone cord running up inside the muffler; a small clip-on earphone is worn only in her right ear, and the left earphone hangs loose over the muffler.

Muted palette of black, charcoal and navy, with deep red on the muffler, hair cord and eyes as the only accent color, no jewelry, no metal accessories, no tactical gear, no pouches, no logos, no text, no badges, no weapons, no hood, no mask, no sunglasses, no school uniform.
```

## 3. 오가타 소이치 (緒方 宗一) — 스승 (초안)

> 이야기 설정은 `Story_Revenge.md` 「오가타 소이치」. 게임에는 튜토리얼 뒤 술집 「拍子」 컷신 하나로만 나온다.

### 참고한 중-노년 캐릭터

같은 구조("평범한 지금" 아래 "최강이었던 과거")를 가진 인물에서 겉모습 장치만 뽑았다. 모양을 베끼지 않는다.

| 인물 (작품) | 오가타와 겹치는 점 | 가져올 장치 |
| --- | --- | --- |
| 핫토리 한조 (킬 빌) | 은퇴한 최고의 칼(장인)이 가게 주인으로 산다 | 가게 주인의 평범한 작업복이 과거를 덮는다 |
| 월터 C. 도르네즈 (헬싱) | 서비스업 복장의 노인이 최강의 전투자 | 단정한 흰 셔츠 · 꼿꼿한 자세가 주는 갭 |
| 카자마 신타로 (용과 같이) | 굶주린 고아를 거두어 야쿠자의 길로 키운 양부 | 말없는 무게, 표정 대신 자세로 말한다 |
| 히지카타 토시조 (골든 카무이) | 백발의 노검사, 나이를 몸에 들이지 않는다 | 얼굴은 늙고 몸은 현역 — 곧은 척추, 마른 근육 |
| 아시나 잇신 (세키로) | 은퇴한 검성 | 백발, 굵은 팔뚝, 오래된 흉터 |
| 자토이치 (기타노 다케시판) | 짧게 깎은 밝은 머리의 무뚝뚝한 검객 | 짧은 머리가 노인이 아니라 칼잡이로 읽힌다 |

### 서브컬처 '중년간지'에서 뽑은 원칙

0. **그림체는 반사실풍 세이넨 만화**(가는 펜선 · 빗금 음영 · 눈이 반쯤 감긴 피곤하고 날카로운 눈 · 거친 짧은 수염 · 광대와 턱선의 깊은 그림자). 키트는 납작한 셀 룩으로 다시 그리므로 3D 변환에서 어디까지 살아남는지는 확인이 필요하다.
0. **잘생기되 남성적이어야 한다**(3차 "너무 아저씨다" → 4차 "너무 게이 같다"). 동네 아저씨도, 미소년도 아니다 — **40대 중반의 거칠고 단단한 미남**: 각진 턱, 굵고 진한 눈썹, 날카롭고 무거운 눈매, 굵은 목, 정돈된 짧은 수염. 갸름한 얼굴 · 긴 속눈썹 · 부드러운 입술 · 화장한 듯한 피부는 피한다(꽃미남화 금지).

1. **나이는 얼굴에 조금만, 몸에는 없다.** 슬림하되 근육이 붙은 몸 — 넓은 어깨, 곧은 척추, 굵은 목과 팔뚝. 배가 나오지 않는다. 굽은 등 · 마른 노인 체형이 되면 "할아버지"로 읽힌다.
2. **주름은 적게, 깊게.** 팔자 주름 · 눈가 두세 줄 · 미간 세로 한 줄만. 잔주름이 많으면 셀 셰이딩에서 지저분해지고 노쇠로 읽힌다.
3. **눈은 무겁고 날카롭다.** 처진 눈꺼풀에 작은 눈동자(삼백안 기미), 짙은 회색의 굵은 눈썹. 졸린 듯 보이는데 피할 수 없는 시선.
4. **절제가 곧 멋이다.** 다림질한 옷, 장식 없음, 색 덩어리 셋. 꾸민 흔적이 보이면 중년간지가 아니다.
5. **흔적은 대표 하나가 말한다.** 서비스업 차림 + 칼잡이의 흔적. 대표는 **눈을 세로로 지나는 베인 흉터**이고, 팔뚝 흉터 · 한 마디 없는 검지는 가까이서만 보이는 보조다. 흔적을 같은 크기로 늘어놓으면 '설정 과시'가 된다.

### 꼭 지킬 것

- **설정 나이는 58세지만 겉모습은 40대 중반으로 그린다**(게임 화면에서 '노인'이 아니라 '중년간지'로 읽히도록 — 2·4차 시안 피드백). 키 178cm 안팎, **슬림하지만 근육이 붙은 체격**(군살 없음, 팔뚝·어깨·가슴의 선이 보인다). 키라(155cm)와 나란히 섰을 때 머리 하나 반 차이.
- **은퇴한 칼잡이가 아니라 '술집 주인'으로 보여야 한다.** 칼잡이였다는 것은 몸과 손에서만 읽힌다.
- **강조색은 바랜 갈색 하나(앞치마).**

### 겉모습

| 부위 | 내용 | 쓰임 |
| --- | --- | --- |
| 머리카락 | 검은 머리에 관자놀이 쪽 흰머리가 섞인 소금후추색(40대 중반). **날개뼈까지 오는 긴 머리를 반묶음**(윗머리만 뒤통수에서 묶고 나머지는 어깨 뒤로 늘어뜨림, 6차 시안 — 흔들림 뼈 대상이니 날개뼈 아래로는 내리지 않는다). 1cm 안팎 짧게 깎은 크루컷, 옆·뒤는 더 짧고 정수리만 조금 서 있다 | 흔들림 뼈가 필요 없다 |
| 얼굴 | 각진 턱, 높은 광대, 옅은 팔자 주름, 눈가 한두 줄(40대 중반~50대 중반으로 보이는 정도, 피부는 탄탄하다). 무거운 눈꺼풀의 가는 눈, 짙은 갈색 눈동자, 굵은 회색 눈썹. **턱과 입가에 짧게 다듬은 흰 수염**(턱선을 가리지 않는 길이). **왼쪽 눈 위 이마에서 눈썹 · 눈꺼풀을 지나 광대 아래까지 세로로 길게 베인 오래된 흉터 하나**(눈은 멀쩡하다, 아문 흰 선) | 무표정이 기본. 흉터 = 대표 흔적 |
| 기모노 | 짙은 먹색(검정에 가까운 숯색) 기모노, 단정하게 다림질한 상태, 깃을 정확히 여민다. **좁은 통소매가 팔뚝 중간까지**, 기장은 정강이 중간(발목까지 내리지 않는다) | 흔들림 뼈가 다리·소매에 파고들지 않게 짧게 정리. 소매가 안 펄럭여 T포즈에서도 깔끔하다 |
| 팔 | 굵은 팔뚝, 힘줄. **양쪽 팔뚝에 오래된 가는 베인 흉터 두세 줄**(아문 흰 선) | 걷지 않아도 드러나는 과거 |
| 손 | 맨손. 크고 마디가 굵다. **오른손 검지 끝 한 마디가 없다** | 이유는 끝까지 말하지 않는다 |
| 오비 | **바랜 갈색 폭 넓은 무지 오비**, 뒤에서 단정하게 묶는다 | 강조색(앞치마를 대신한다, 6차 시안) |
| 발 | 흰 다비, 검정 조리 | |

### 피할 것

- 조끼 · 나비넥타이 · 정장 — 호텔 바텐더가 된다. 「拍子」는 카운터 여섯 자리의 동네 술집이다.
- 허리 아래로 내려오는 장발 · 긴 수염 — '선인 · 사부' 클리셰로 읽힌다(반묶음 긴 머리는 6차 시안에서 허용).
- 과한 근육, 문신 노출, 선글라스, 금속 장신구, 시계, 담배.
- 굽은 등 · 지팡이 · 배 나온 체형 — 노쇠로 읽힌다.
- 칼 · 칼집 — 모델에 넣지 않는다(공통 규칙). 은퇴했으므로 몸에 칼 고리도 없다.
- 바랜 갈색 외의 강조색, 가는 줄무늬 · 체크 셔츠.

### 키트 주의

- **잘린 검지는 이미지 생성에서 무시되기 쉽다.** 원본 그림에 반영되지 않으면 모델 완성 뒤 Blender에서 오른손 검지 끝 마디를 따로 처리한다(컷신이 손을 가까이 비출 때만 필요).
- 흔들림 부위는 앞치마 자락과 늘어뜨린 머리카락이다.
- 흉터는 머리 부위 텍스처에 그려진다. 키트가 얼굴을 무표정으로 다시 그릴 때 흉터 위치(왼쪽 눈)가 지켜지는지 부위 이미지 확인에서 본다.

### 원본 그림 생성 프롬프트 (초안 — Tripo 이미지 생성용)

```
Full-body character illustration, semi-realistic Japanese seinen manga illustration style with fine ink linework, light hatching shading and soft cel coloring in a muted desaturated palette, single character, plain light gray background, strict T-pose facing the viewer with both arms stretched straight out horizontally to the sides, feet shoulder-width apart, whole body visible from head to feet with margin.

A ruggedly handsome Japanese man in his mid 40s, a retired master swordsman who now runs a small bar, about 178 cm tall with a slim but visibly muscular build: broad shoulders, defined chest and arms, straight upright posture, thick neck and strong veined forearms, no belly, no excess fat. Expressionless stoic masculine face, sharp narrow piercing eyes with a cold intense gaze and small dark brown irises, thick dark straight eyebrows, a strong squared jaw, prominent cheekbones with deep defined shadows, a straight nose, thin firm lips with a calm neutral mouth, a short rough stubble beard in salt-and-pepper on the jaw and around the mouth that does not hide the jawline. A single long old healed sword scar clearly visible, running vertically over his left eye from the forehead through the eyebrow and eyelid down to below the cheekbone, a pale thin line, the eye itself intact. Long dark hair with gray streaks at the temples, reaching the shoulder blades, half-up half-down style: the top half tied back into a small knot at the back of the head with the rest hanging loose behind the shoulders, a few loose strands framing the face.

Neat, clean, crisply pressed traditional Japanese kimono in plain dark charcoal-black cloth, worn with a precise cross-collar, narrow straight sleeves (tsutsusode) ending at mid-forearm so the forearms are bare, kimono hem ending at mid-shin with a straight narrow cut, no hakama, no haori. A wide flat obi in faded brown tied neatly at the back, plain with no pattern. Clearly visible old healed scars on both bare forearms, two or three long thin pale slash lines. Bare large hands with thick knuckles, hands fully visible; the tip of the right index finger is missing above the first joint. White tabi socks and plain black zori sandals, both feet fully visible.

Muted palette of charcoal-black and white with faded brown on the obi as the only accent color, no apron, no vest, no bow tie, no suit jacket, no hakama, no long flowing sleeves, no jewelry, no watch, no tattoos, no sunglasses, no cigarette, no ponytail, no long beard, no weapons, no sword, no logos, no text.
```

## 4. 다른 인물 (나중 차례)

순서대로 만든다. 이 표는 원본 그림을 그릴 때의 요점만 적는다 — 세부는 그 차례가 오면 2장처럼 채운다.

| 인물                 | 강조색                      | 요점                                                                                                                                 |
| -------------------- | --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------ |
| 오가타 소이치 (58)   | 바랜 갈색                   | 짧게 깎은 백발. 술집 주인 차림 — 흰 셔츠 소매를 걷고 짙은 앞치마. 게임에는 컷신 하나만 나온다                                        |
| 쿠로즈카 겐조 (67)   | 짙은 금색(하오리 끈)        | 작은 체구. 검정 기모노와 하오리. 손이 깨끗하다. 정좌 장면이 많아 기모노 자락은 짧게 정리                                             |
| 이누카이 다케시 (46) | 형광 주황(안전 조끼 띠)     | 거구. 작업복 위에 정장 상의, 안전모                                                                                                  |
| 시라이시 주지 (44)   | 녹색(파친코 홀 유니폼 조끼) | 금테 안경, 소매 토시, 셔츠와 조끼                                                                                                    |
| 미네기시 사요코 (59) | 짙은 자주                   | 기모노, 은 담뱃대(소품, 모델에는 안 붙인다)                                                                                          |
| 카가 레이지 (28)     | 보라 광택                   | 화려한 더블 정장, 넓은 칼라. 유일하게 직접 칼을 드는 간부                                                                            |
| 친위대 「黒衣」      | 없음                        | 검은 하오리와 하카마, 얼굴을 반쯤 가린 검은 천. 일반 적 모델로 여럿 쓴다                                                             |
| 친위대장             | 없음                        | **기존 남자 키라 모델을 쓴다.** 키라와 같은 검은 코트 실루엣 — "키라가 될 수도 있었던 사람". 모델 이름은 주인공과 겹치지 않게 바꾼다 |
| 거리의 조직원        | 스테이지마다 다름           | 1990년대 야쿠자 하급원 차림(펀치파마, 짙은 셔츠, 금목걸이). 일반 적 모델                                                             |

## 5. 오노 (大野) — 튜토리얼 표적 (초안)

> 인물: `Ono.md`(컨셉 「종이 한 장에 지워지는 사람」). 튜토리얼 주차장 마지막에 무릎 꿇고 목숨을 구걸하다 참수된다.

### 꼭 지킬 것

- **40대 중반의 중간 브로커.** 버블 때 번 돈으로 차려입었지만 지금은 낡았다. "한때 잘나가던 사람이 사흘째 쫓기는 중"으로 읽혀야 한다.
- **얼굴을 알아볼 수 있어야 한다.** 팩스 사진(흑백 망점)과 같은 얼굴이 주차장에 나온다(`Story_Revenge.md` §3 — 얼굴이 뭉개지는 건 키라뿐).
- **겁이 많은 얼굴.** 기본 표정은 무표정(키트 규칙)이지만, 처진 눈과 얇은 입술처럼 겁먹은 표정을 지어도 어울리는 생김새로 그린다.
- **강조색은 바랜 금색 하나**(손목시계 · 넥타이핀 · 반지). 버블의 흔적이다.

### 겉모습

| 부위 | 내용 | 쓰임 |
| --- | --- | --- |
| 머리카락 | 젤로 넘긴 올백, 정수리가 살짝 비어 간다. 사흘째 손질을 못 해 앞머리 몇 가닥이 이마로 흘러내렸다. 짙은 검정에 흰머리 조금 | 흔들림 뼈가 필요 없는 짧은 머리 |
| 얼굴 | 둥글고 살이 오른 얼굴, 처진 눈, 굵은 눈 밑 다크서클, 짧게 다듬은 콧수염, 얇은 입술. 수염이 하루치 자랐다. 피부는 깨끗하고 마른 상태(땀은 그리지 않는다 — 공통 규칙) | 팩스 사진으로 알아볼 수 있는 얼굴 |
| 체형 | 키 170cm 안팎, 배가 조금 나온 중년 체형. 어깨가 좁다 | 경호원(1.8m)보다 작아 보인다 |
| 상의 | **회갈색 더블 브레스트 정장**, 넓은 라펠, 어깨 패드가 큰 버블 시대 재단. 구겨졌다(얼룩 · 먼지는 그리지 않는다). 단추는 풀었다 | 낡은 버블 |
| 셔츠 · 넥타이 | 누렇게 바랜 흰 셔츠, 첫 단추를 풀고 넥타이(짙은 와인색 무지)를 느슨하게 내렸다. **금색 넥타이핀** | 쫓기는 사흘 |
| 하의 | 정장과 같은 천의 통 넓은 바지 | |
| 손 | 맨손. **왼손 금색 손목시계, 오른손 새끼손가락 금반지** | 강조색 |
| 발 | 닳은 갈색 가죽 구두 | |

### 피할 것

- 칼, 총, 가방 — 모델에 넣지 않는다(공통 규칙). 돈가방은 따로 프롭으로 둔다.
- 무릎 아래로 내려오는 코트 — 무릎 꿇고 앉는 자세에서 자락이 몸에 파고든다.
- 펀치파마 · 문신 · 금목걸이 — 거리의 하급 조직원(일반 적)으로 읽힌다. 오노는 칼을 쓰는 사람이 아니라 돈을 만지는 사람이다.
- 깨끗한 새 정장 — 사흘째 쫓기는 처지가 안 보인다.
- 금색 외의 강조색, 줄무늬 · 체크 정장(필름 룩에서 뭉개진다).

### 키트 · 게임 주의

- **참수된다.** 절단 굽기는 `SkinnedMeshRenderer` 하나만 자른다(`docs/TutorialScenario/Research_TutorialScenario.md` §6-3). 시계 · 반지 · 넥타이핀이 따로 렌더러로 나오면 몸 하나로 합친다(`TutorialEnemyBuilder`와 같은 방식).
- 구걸 장면은 `Male Sitting Pose` 클립 + 손 IK다(`../TutorialStory/Plan_TutorialStory.md` T3). 상의 자락이 엉덩이 아래로 길면 앉은 자세에서 바닥을 뚫는다 — 정장 기장은 엉덩이를 덮는 정도로 둔다.

### 원본 그림 생성 프롬프트 (2차 — Tripo 이미지 생성용)

- 2차 변경: 그림체를 서브컬처(애니메이션 게임 캐릭터) 풍으로 바꿨다. 땀 · 얼룩을 빼고 체액 금지 문구를 넣었다. 1차 결과 중 2번 이미지의 디자인(옷 · 얼굴 구성)을 기준으로 다시 생성한다.
- **채택(2026-12-01): `ono-source-v2-2.png`**(Charakuru 키트 `local/ono-source/`). 참고 이미지가 그림체를 붙잡아 결과는 세이넨 풍으로 남았고, 반지는 왼손이다 — 사용자가 이대로 쓰기로 했다.

```
Full-body character illustration, Japanese anime subculture style (anime game character art) with clean lineart and flat cel shading, appealing stylized anime proportions and face, muted desaturated palette, single character, plain light gray background, strict T-pose facing the viewer with both arms stretched straight out horizontally to the sides, feet shoulder-width apart, whole body visible from head to feet with margin.

A Japanese man in his mid 40s, a small-time money broker who got rich in the bubble era and is now on the run for three days, about 170 cm tall with a soft middle-aged build: narrow shoulders, a slightly protruding belly. Expressionless face with a timid, nervous look: a round fleshy face, drooping eyes with heavy dark circles underneath, a neatly trimmed short mustache, thin lips, one day of stubble, clean dry matte skin. Black slicked-back hair with gel and a few gray strands, slightly thinning at the crown, a few loose strands falling over the forehead.

A rumpled late-1980s bubble-era grayish-brown double-breasted suit with wide lapels and big shoulder pads, unbuttoned and worn open, jacket length just covering the hips; matching wide-leg trousers; a yellowed white dress shirt with the top button undone and a plain dark wine-red tie pulled loose, a gold tie clip; a gold wristwatch on the left wrist and a gold pinky ring on the right hand; bare hands fully visible; worn brown leather dress shoes, both feet fully visible.

Muted palette of grayish-brown, off-white and dark wine-red, with tarnished gold on the watch, ring and tie clip as the only accent color, no long coat, no bag, no weapons, no gold necklace, no tattoos, no punch perm, no sunglasses, no stripes, no checks, no logos, no text, no sweat, no sweat drops, no wet or shiny skin, no blood, no tears, no bodily fluids, no stains, no dirt marks.
```
