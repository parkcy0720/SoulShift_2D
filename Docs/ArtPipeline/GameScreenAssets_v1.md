# 시작·게임 오버·클리어 화면 에셋 v1

## 공통 기준

- 기준 화면: 640×360, 16:9
- 출력: 1920×1080에서 3배 정수 확대
- 이미지: PNG, 32 PPU, Point, Compression None, Mip Maps Off, Clamp, Full Rect
- 스타일: 안티앨리어싱 없는 픽셀 아트, 기존 SoulUI의 어두운 청남색과 영혼 청록 강조색
- 글자: 메뉴·결과 수치는 Galmuri7·9로 코드에서 표시

## 시작 화면

- `SoulShift_Logo_2D.png`
  - 사용자가 제공한 파일을 가공하거나 다시 저장하지 않고 그대로 복사함
- `SoulUI_TitleBackground_v1.png`
  - 640×360px
  - 로고와 버튼을 올릴 수 있도록 화면 중앙의 시각 밀도를 낮춘 새벽 숲 배경
- `SoulUI_StartScreen_Preview_v1.png`
  - 실제 배치 참고용. 게임에서 직접 사용할 합성 화면은 아님

## 공통 버튼

- 원본: 48×16px
- Unity 9-slice Border: Left 6 / Right 6 / Top 5 / Bottom 5
- 상태:
  - `SoulUI_MenuButton_Normal_9Slice_v1.png`
  - `SoulUI_MenuButton_Selected_9Slice_v1.png`
  - `SoulUI_MenuButton_Pressed_9Slice_v1.png`
  - `SoulUI_MenuButton_Disabled_9Slice_v1.png`
- 통합 시트: `SoulUI_MenuButtonStates_v1.png`
- START·SHOP·QUIT(2026-11-15: 타이틀 SHOP 버튼은 삭제 예정, 명세서 19장), RESTART·TITLE, RESUME·SETTINGS·TITLE, BACK에 공통 사용

## 공통 패널

- 원본: 32×32px
- Unity 9-slice Border: Left 8 / Right 8 / Top 8 / Bottom 8
- `SoulUI_ResultPanel_Neutral_9Slice_v1.png`: Pause·상점 등 공통
- `SoulUI_ResultPanel_GameOver_9Slice_v1.png`: 붉은 강조
- `SoulUI_ResultPanel_Clear_9Slice_v1.png`: 금빛 강조
- 결과 화면 기준 표시 크기: 약 240×140px

## 게임 오버·클리어

- `SoulUI_Title_GameOver_v1.png`, `SoulUI_Title_Clear_v1.png`
  - 원본 240×48px, 권장 표시 약 200×40px
- `SoulUI_ScreenDim_GameOver_v1.png`, `SoulUI_ScreenDim_Clear_v1.png`
  - 1×1px 반투명 오버레이. 화면 전체로 늘려 사용
- `SoulUI_ResultIcons5_v1.png`
  - 80×16px, 각 셀 16×16px
  - 순서: 생존 시간, 처치 수, 코인, 처치한 보스, 마지막 육체
  - 항목 확정 전에도 필요한 조합을 선택할 수 있도록 후보 5종을 모두 제공
- `SoulUI_ClearSparkle6_v1.png`
  - 96×16px, 16×16px 6프레임
  - 선택 연출이며 8~12fps 권장

## 결과 화면 v2 개편

- `SoulUI_Title_GameOver_v2.png`, `SoulUI_Title_Clear_v2.png`
  - 원본 320×64px
  - 화면 표시 300×60px 기준으로 v1보다 약 1.5배 크게 배치
- `SoulUI_ResultStatCard_GameOver_9Slice_v2.png`, `SoulUI_ResultStatCard_Clear_9Slice_v2.png`
  - 원본 36×24px
  - Unity 9-slice Border: Left 6 / Right 6 / Top 6 / Bottom 6
  - 표시 크기 88×42px
  - 결과 5개를 동일 크기 카드로 표시하고, 위 3개·아래 2개를 중앙 대칭 배치
- `SoulUI_ResultBodies4_v2.png`
  - 64×16px, 각 셀 16×16px
  - 기사·마법사·암살자·골렘 순서
  - 마지막 육체 카드에서 실제 육체 아이콘과 이름을 함께 표시
- `SoulUI_GameOverScreen_Preview_v2.png`, `SoulUI_ClearScreen_Preview_v2.png`
  - 개편된 결과 화면 배치 참고용

## 선택 커서

- `SoulUI_SelectCursor4_v1.png`
  - 32×8px, 8×8px 4프레임
  - 개별 프레임 PNG도 포함
  - 8~12fps 권장

## 효과음

- 경로: `Assets/_Project/Audio/UI/GameScreens`
- 형식: WAV, PCM 16-bit, 44.1kHz, mono
- `SoulSFX_UI_Move_v1.wav`: 버튼 선택 이동
- `SoulSFX_UI_Confirm_v1.wav`: 확인·시작
- `SoulSFX_UI_Cancel_v1.wav`: 취소·뒤로가기
- `SoulSFX_GameOver_v1.wav`: 결과 실패 진입
- `SoulSFX_Clear_v1.wav`: 클리어 진입
- BGM은 FR-W05 연결 담당 범위이며 이번 세트에는 포함하지 않음

## TBD 처리

- 결과 항목: 후보 5종 아이콘을 모두 제작함. 데이터가 준비된 항목만 표시 가능
- 스토리 도입: 방식이 확정되지 않아 컷 이미지는 제작하지 않음
- 설정 버튼: 공통 버튼의 비활성 상태를 사용 가능. 설정 기능 확정 후 같은 프레임을 그대로 재사용

## 참고

- `SoulUI_GameOverScreen_Preview_v1.png`, `SoulUI_ClearScreen_Preview_v1.png`: 결과 화면 배치 참고용
- `Source/`: 생성 원본. 실제 게임에는 상위 폴더의 정리된 에셋을 사용

## 설정 화면 에셋 (#518)

기존 메뉴 버튼·결과 패널과 같은 색(외곽선 #04070D, 테두리 #25333F, 청록 #00546A, 시안 #00CAE2·#92FAFF)으로 만든 1배 픽셀 에셋이다.

| 파일 | 크기 | 9-slice(L,B,R,T) | 쓰임 |
| --- | --- | --- | --- |
| `SoulUI_Settings_SliderTrack_9Slice_v1.png` | 16x8 | 3,3,3,3 | 소리 크기 슬라이더 홈 |
| `SoulUI_Settings_SliderFill_9Slice_v1.png` | 12x4 | 2,1,2,1 | 슬라이더 채움 |
| `SoulUI_Settings_SliderHandle_v1.png` | 8x12 | - | 슬라이더 손잡이 |
| `SoulUI_Settings_KeyCap_{Normal,Selected,Pressed,Fixed}_9Slice_v1.png` | 24x16 | 4,4,4,4 | 키 버튼(기본·마우스 올림/선택·누름·키 입력 기다림, 고정 키는 회색) |
