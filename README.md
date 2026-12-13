# SOUL SHIFT

**붕괴하는 육체를 갈아타며 살아남고, 추격해 오는 세 보스를 쓰러뜨리는 2D 탑다운 액션 생존 로그라이트입니다.**

당신은 육체가 없는 영혼입니다. 적을 쓰러뜨려 남은 시체에 빙의하면 그 몸의 공격과 스킬을 쓸 수 있습니다. 하지만 빙의한 몸은 시간이 지나면 무너지기 때문에 계속 다른 몸을 찾아야 합니다.

- 장르: 2D 탑다운 액션 생존 로그라이트
- 플랫폼: PC (Windows), 키보드와 마우스
- 한 판 길이: 약 15분
- 개발 엔진: Unity 6 (URP 2D)

## 1. 실행 방법

**빌드 파일로 실행:** 압축을 풀고 `SoulShift_2D.exe`를 실행합니다.

**Unity 프로젝트로 실행**

1. Unity Hub에서 **Unity 6000.0.82f1**로 이 프로젝트 폴더를 엽니다.
2. `Assets/Scenes/Main.unity` 씬을 엽니다.
3. 상단의 Play 버튼을 누릅니다.

## 2. 조작법

| 키 | 동작 |
| --- | --- |
| `W` `A` `S` `D` | 8방향 이동 |
| `Space` | 시체에 빙의 / 육체에서 빠져나오기 / 보물상자 열기 |
| `P` | 상점 열기 (화면의 상점 버튼도 가능) |
| `1` ~ `6` | 상점 아이템·환경 공격 사용 |
| `Esc` | 일시정지 / 뒤로 |
| 마우스 | 메뉴와 스킬 카드 선택 |

공격과 스킬은 **자동으로 발동**합니다. 이동과 빙의할 몸 고르기에 집중하면 됩니다. 빙의 키와 상점 키는 설정에서 바꿀 수 있습니다.

## 3. 게임 방법

### 기본 흐름

1. **영혼**으로 시작합니다. 영혼은 무적이고 약한 공격을 할 수 있지만, **30초** 안에 몸을 찾아야 합니다. 남은 시간이 20초 아래로 내려가면 시야가 점점 좁아집니다.
2. 적을 쓰러뜨리고, 남은 시체 가까이에서 `Space`를 눌러 **빙의**합니다. 시체는 10초 뒤 사라집니다.
3. 제시된 스킬 중 하나를 고릅니다. 코인을 내고 후보를 다시 뽑을 수도 있습니다.
4. 육체의 **붕괴 게이지**가 시간에 따라 줄어들고, 30 이하가 되면 화면이 흔들립니다. 0이 되기 전에 다른 몸으로 갈아탑니다.
5. 붕괴 게이지나 체력이 0이 되면 영혼으로 돌아오고, 가진 스킬 하나를 잃습니다.

### 빙의할 수 있는 육체

| 육체 | 특징 | 기본 공격 |
| --- | --- | --- |
| 기사 | 균형형 | 주변의 적을 검으로 휘둘러 공격 |
| 마법사 | 원거리, 빠른 공격 | 마법 투사체 |
| 암살자 | 빠른 이동, 낮은 체력 | 표창 던지기 |
| 골렘 | 높은 체력, 느린 이동 | 주변을 내려찍기 |

같은 종류의 몸에 여러 번 빙의하면 **빙의 스택**이 쌓여 그 육체의 체력과 공격력이 올라갑니다. 10·20·30스택에서 강해지고, 30스택에서는 외형이 바뀝니다.

### 보스

| 등장 시각 | 보스 | 제한 시간 |
| --- | --- | --- |
| 3분 | 철쇄 집행관 | 120초 |
| 8분 | 영혼 감찰관 | 120초 |
| 13분 | 영혼 사냥꾼 (최종 보스) | 5분 |

보스전에서는 용암, 발판, 공포 묘지, 마력 유적 같은 **특수 맵**이 펼쳐집니다. 육체마다 버틸 수 있는 맵이 다르므로 상황에 맞는 몸을 고르는 것이 중요합니다.

| 맵 효과 | 영향을 받지 않는 몸 |
| --- | --- |
| 용암 (밟으면 피해) | 골렘, 영혼 |
| 발판 (밟으면 보스가 빨라짐) | 암살자, 영혼 |
| 공포 묘지 (이동이 느려짐) | 기사, 영혼 |
| 마력 유적 (바닥 문양이 폭발) | 마법사, 영혼 |

### 그 밖의 요소

- **상점:** 모은 코인으로 체력 포션, 순간이동, 최대 체력 증가, 쉴드, 메테오, 얼리기, 부활권을 삽니다.
- **보물상자:** 중간 보스를 쓰러뜨리면 코인·체력·일회용 환경 공격을 얻습니다.
- **웨이브:** 첫 번째 보스를 처치한 뒤부터 적이 한꺼번에 몰려옵니다. 두 번째 보스 이후에는 빨간 외곽선의 강한 **엘리트**가 섞여 나오며, 엘리트에게는 빙의할 수 없습니다.

### 승리와 패배

- **승리:** 최종 보스를 쓰러뜨립니다.
- **패배:** 영혼 상태의 30초가 다 지나거나(부활권이 있으면 부활), 보스를 제한 시간 안에 쓰러뜨리지 못합니다.

### 처음 플레이할 때의 팁

- 붕괴 게이지가 낮아지기 전에 주변에 시체를 만들어 두세요.
- 영혼이 되면 적과 싸우기보다 가까운 시체를 먼저 찾으세요.
- 보스가 등장하면 맵을 확인하고 그 맵에 강한 몸으로 갈아타세요.

## 4. 팀 구성

| 이름 | 담당 |
| --- | --- |
| 박채연 | 플레이어 이동, 영혼·빙의·붕괴, 잡몹 |
| 최호석 | 전투, 적, 보스 |
| 정원엽 | 스킬, 아이템 |
| 박서현 | 게임 진행, UI, 맵 |

## 5. 사용한 외부 소스와 도구

### 배경음악

모든 곡은 **Kevin MacLeod** ([incompetech.com](https://incompetech.com))의 작품이며 [Creative Commons Attribution 4.0 (CC BY 4.0)](https://creativecommons.org/licenses/by/4.0/) 라이선스를 따릅니다. 원본 파일을 그대로 사용했습니다.

| 곡명 | 원본 |
| --- | --- |
| Mysterioso March | [링크](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1100143) |
| Comfortable Mystery | [링크](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1100287) |
| Myst on the Moor | [링크](https://www.incompetech.com/music/royalty-free/index.html?isrc=USUAN1600007) |
| Chase Pulse | [링크](https://www.incompetech.com/music/royalty-free/index.html?isrc=USUAN1100383) |
| The Descent | [링크](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1200094) |
| Volatile Reaction | [링크](https://incompetech.com/music/royalty-free/index.html?isrc=USUAN1400039) |
| Darkling | [링크](https://www.incompetech.com/music/royalty-free/index.html?isrc=USUAN1700050) |

### 효과음

| 항목 | 출처 |
| --- | --- |
| 웨이브 경고 사이렌 | [Alarm](https://pixabay.com/sound-effects/film-special-effects-alarm-301729/) — Sound Effect by 8footdino_on_scratch from Pixabay ([Pixabay Content License](https://pixabay.com/service/license-summary/)). 앞 3초를 잘라 편집 |
| 그 밖의 효과음 | 자체 제작. AI 코딩 도구(Codex)로 작성한 Python(NumPy) 스크립트로 소리를 합성 |

### 글꼴

- **Galmuri** — Copyright © 2019–2025 Lee Minseo (quiple), [SIL Open Font License 1.1](https://openfontlicense.org)

### 생성형 AI 사용

- **그림:** 캐릭터, 보스 연출, 이펙트 등의 그림에 AI 이미지 생성 도구를 사용했고, 생성한 결과를 픽셀 크기·색·투명도에 맞게 다듬었습니다.
- **코드:** AI 코딩 도구(Claude Code, Codex)의 도움을 받아 개발했습니다.

### 엔진

- Unity 6000.0.82f1 (Universal Render Pipeline 2D)
