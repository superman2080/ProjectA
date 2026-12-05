# Guide — 대사 초상 (DialogPortrait)

> 설계: `docs/DialogPortrait/Plan_DialogPortrait.md` · 그림 만들기: `Guide_CharacterShotStudio.md`

대사 띠 안 왼쪽에 화자 얼굴(400 × 400, 위로 살짝 튀어나옴)이 뜬다. 줄마다 표정을 고른다. 초상이 없는 화자는 예전 모양 그대로다.

## 1. 그림 넣기 (Character Shot Studio)
1. 인물 → 카메라 [초상화] → 표정 체크 → [배경 투명] → [생성].
2. 마음에 드는 결과의 **[초상 세트에 등록]** — 프로젝트로 가져오고(`Assets/06. Sprites/Portraits/{id}/`) 인물 초상 세트 `Assets/04. Datas/Portraits/{id}.asset`의 그 표정 칸에 넣는다(같은 표정이면 교체, 세트가 없으면 만든다). 기준 그림(`base`)은 세트의 기본 표정으로 들어간다.
3. 초상 세트 인스펙터에서 표정 썸네일과 **아직 없는 표정(회색)** 을 본다. `*` = 기본 표정.

## 2. 화자와 세트 잇기 (한 번)
`Assets/04. Datas/Dialog/DialogSpeakerStyle` → 화자 이름(대사의 `name`과 같은 글자) 줄의 `Portraits`에 세트를 넣는다. 지금: `키라` → Kira · `경호원` → HannyaYakuza · `오노` → Ono.

## 3. 대사에 표정 고르기
시퀀스 에셋의 `DialogStep` 줄마다 **Expression** 드롭다운 — 그 화자의 세트에 **있는 표정만** 나온다. "(기본)" = 기본 표정. 세트에 없는 표정이 적혀 있으면 빨간 경고가 뜨고, 게임에서는 기본 표정으로 대신 뜬다.

## 4. 점검
`Tools/Dialog/Check Portraits` — 모든 시퀀스의 대사 줄에서 세트가 없는 화자 · 없는 표정을 콘솔에 모은다.

## 5. 움직임 (`DialogUI` 인스펙터 `Portrait` 칸에서 조절)
화자가 바뀌면 왼쪽에서 밀려 들어오며 나타난다(0.12초) · 같은 화자가 표정만 바꾸면 살짝 튄다(1.05배, 0.08초) · 강조 줄은 대사와 함께 펀치. 프롬프트 · 초상 없는 줄은 칸을 숨기고 이름표 · 대사가 제자리로.
