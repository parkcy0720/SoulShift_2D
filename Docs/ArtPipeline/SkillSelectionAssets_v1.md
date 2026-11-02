# 스킬 선택·교체 UI 에셋 v1

## 제작 기준

- 기준 해상도: 기존 SoulUI와 동일한 2배 원본
- 화면 표시: 원본 크기의 50%
- 형식: 투명 RGBA PNG
- 스타일: 어두운 청남색 바탕, 청록 영혼 에너지, 작은 금색 고정 장식
- 텍스트: 이미지에 포함하지 않음. 이름·효과·레벨·버튼 문구는 Galmuri 폰트로 표시
- 권장 Unity Import: Sprite (2D and UI), PPU 32, Point, Compression None, Mip Maps Off

## 필수 에셋

### 스킬 아이콘

- 개별 크기: 64×64px
- 표시 크기: 32×32px
- 통합 시트: `SoulUI_SkillIcons12_v1.png` (768×64px)
- 통합 시트 순서:
  1. 기사: 유령 검진, 검기 파동, 낙검의 비
  2. 마법사: 연쇄 번개, 떠도는 불씨, 서리 지대
  3. 암살자: 사방 비수, 그림자 추격, 죽음의 표식
  4. 골렘: 대지의 맥동, 진동 강하, 거석 투척

### 중앙 패널

- 파일: `SoulUI_SkillPanel_9Slice_v1.png`
- 원본: 800×440px
- 기준 표시: 400×220px
- Unity 9-slice Border: Left 48 / Right 48 / Top 48 / Bottom 48
- 모든 장식은 48px 모서리 영역 안에 있어 중앙·변 확장 시 늘어나지 않음

### 후보 카드

- 파일: `SoulUI_CandidateCard_Normal_9Slice_v1.png`, `SoulUI_CandidateCard_Hover_9Slice_v1.png`
- 원본: 220×300px
- 기준 표시: 110×150px
- Unity 9-slice Border: Left 24 / Right 24 / Top 24 / Bottom 24
- 상태 시트: `SoulUI_CandidateCardStates_v1.png` (기본, 호버·선택)

### 교체 슬롯

- 파일: `SoulUI_ReplaceSlot_Normal_v1.png`, `SoulUI_ReplaceSlot_Hover_v1.png`, `SoulUI_ReplaceSlot_Replace_v1.png`
- 원본: 64×64px
- 기준 표시: 32×32px
- 상태 시트: `SoulUI_ReplaceSlotStates_v1.png` (기본, 호버, 교체 대상)
- 교체 대상은 붉은 테두리와 네 모서리 X로 표현

### 버튼

- 파일: `SoulUI_Button_Normal_9Slice_v1.png`, `SoulUI_Button_Hover_9Slice_v1.png`, `SoulUI_Button_Pressed_9Slice_v1.png`
- 원본: 140×36px
- 기준 표시: 70×18px
- Unity 9-slice Border: Left 18 / Right 18 / Top 10 / Bottom 10
- 상태 시트: `SoulUI_ButtonStates_v1.png` (기본, 호버, 누름)

## 보조 에셋

- 레벨 점: `SoulUI_LevelPip_Filled_v1.png`, `SoulUI_LevelPip_Empty_v1.png`
  - 원본 10×10px, 표시 5×5px
- NEW 배지 바탕: `SoulUI_NewBadgeBlank_v1.png`
  - 원본 64×32px, 텍스트는 코드에서 표시
- 코인 100 아이콘: `SoulUI_Coin100_v1.png`
  - 원본 64×64px, 표시 32×32px
- 육체 문장: `SoulUI_BodyCrest_Knight_v1.png`, `SoulUI_BodyCrest_Mage_v1.png`, `SoulUI_BodyCrest_Assassin_v1.png`, `SoulUI_BodyCrest_Golem_v1.png`
  - 원본 32×32px, 표시 16×16px
  - 통합 시트: `SoulUI_BodyCrests4_v1.png`

## 색 구분

- 기사: 은색, 빙청색
- 마법사: 왕청색, 보라색, 마법 속성색
- 암살자: 진홍색, 짙은 자주색
- 골렘: 황토색, 사암색, 이끼색

## 참고 파일

- `SoulUI_SkillSelection_Preview_v1.png`: 선택 카드·버튼·교체 슬롯 배치 확인용 미리보기
- `Source/`: 생성 원본 아틀라스. 실제 게임에는 상위 폴더의 정리된 PNG를 사용

