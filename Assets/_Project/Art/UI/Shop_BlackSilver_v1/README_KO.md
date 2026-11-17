# 블랙·실버 인게임 상점 화면 에셋 v1

## 구성
- SoulUI_ShopBS_Panel_v1.png: 제목·상품 영역·하단 안내가 분리된 상점 판.
- SoulUI_ShopBS_ProductCard_v1.png: 상품 카드 바탕. 상품 이름·효과·가격·보유 수량은 별도 텍스트.
- SoulUI_ShopBS_BuyButton_v1.png: 구매 버튼 바탕. 글자를 굽지 않아 구매/코인 부족/보유 한도로 재사용한다.
- Manifest.json: 원본 크기·해시·GUID·스프라이트 Rect.
- Layout.json: 640×360 기준 화면 좌표와 상품 7종 매핑.

## Unity 가져오기
PNG 원본은 보존했다. 불필요한 투명 여백은 각 .meta의 Sprite Mode Multiple, 단일 Sprite Rect로 제외한다. PNG를 통째로 Single로 바꾸면 특히 구매 버튼의 여백이 커진다.

PPU64 / Point / 무압축 / Mipmap Off / Clamp. 스프라이트 이름은 파일명과 같다. UI Image는 Simple로 설정하고 Layout.json의 명시 크기에 맞춘다. 메인 판은 536×226, 일반 상품 카드는 122×62, 부활권 카드는 252×62, 구매 버튼은 54×16 화면 픽셀이다. 원본 해상도는 Manifest를 따른다.

버튼 상태 제안(Color Tint): Normal (0.85,0.85,0.85,1), Highlighted (1,1,1,1), Pressed (0.65,0.65,0.65,1), Disabled (0.35,0.35,0.35,1). 텍스트는 정상 밝은 실버, 사용 불가 어두운 회색. 의미를 가격·상태 글자로 함께 표시한다.

## 재사용 에셋
상품은 기존 Assets/_Project/Art/UI/HUD_v2/SoulUI_ItemIcon_*_Large_v1.png의 HealthPotion, Teleport, MaxHealth, Shield, Meteor, Freeze, RevivalTicket을 사용한다. 상품 그림의 색은 유지한다. 코인은 GameScreens/SoulUI_ResultIcon_Coins_v1.png, 글꼴은 Fonts/Galmuri9.ttf이다. 기존 에셋을 중복 GUID로 복사하지 않는다.

## 요구사항
근거: #413(인게임 상점), #414(상품·슬롯), #415~#420(7종 효과), #432(가격·효과 조정). #431 월드 연출은 별도 범위다.

체력 포션50, 순간이동70, 최대 체력100, 쉴드120, 메테오160, 얼리기200은 첫 플레이테스트용 값이다. 부활권1000은 확정 가격이다. 가격을 PNG에 넣지 않았다.

상품 이름은 정식 표시에서 '최대 체력 증가'를 사용한다. 최대 HP는 구매 횟수, 부활권은 보유 수량으로 표시한다. 일반 소비 상품은 1~6 슬롯에 들어간다. 슬롯 6개가 모두 찬 경우 새 종류 구매 거부는 실제 ShopInventory의 결과를 따른다. 미리보기는 상점 상품만 보여 주므로 환경 공격까지 포함한 슬롯 포화 상황을 모사하지 않는다.

## 미리보기와 확인 범위
reports/Shop_BlackSilver_v1/ShopPreview.html을 연다. 구매 가능/코인 부족/보유 한도 전환, 구매 후 코인·수량·슬롯 표시, 닫기·ESC·재열기를 제공하는 에셋 검토용 UI다. 게임 실행과 연결된 화면은 아니다.

PNG 읽기·알파·잘림 Rect·파일 참조·좌표 범위를 정적으로 검사했다. 브라우저 자동 확인은 file URL 접근 제한으로 수행하지 못했다. Unity 임포트·런타임 배치 검증은 아직 하지 않았다. 기존 Scene·Prefab·게임 코드는 수정하지 않았다.

전체 생성 프롬프트: reports/Shop_BlackSilver_v1/Prompts.json.
