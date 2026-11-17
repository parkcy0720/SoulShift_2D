# 하단 빠른 구매 인게임 적용 (#488)

브랜치: `codex/488-quick-buy-shop`
기준 시안: `reports/Shop_QuickBuy_v2/Design.md`.

Main 씬을 다시 열고 플레이를 시작한다. 하단 아이템 여섯 칸 또는 `구매 ▴` 핸들에 마우스를 올리면 상품 일곱 종이 펼쳐진다. 상품을 올리거나 누르면 위 상세 카드가 바뀌고, `구매` 버튼에서 실제 코인을 차감한다. 구매된 아이템은 기존 슬롯 HUD에 바로 반영된다. 최대 체력 증가와 부활권은 기존 규칙대로 별도 집계된다.

아이템창·상품줄·카드는 하나의 호버 영역으로 취급한다. 영역을 벗어나면 220ms 후 닫히고, 펼침 120ms는 게임 정지와 무관하게 재생된다. ESC·×로도 닫는다. 상점은 기존 `PauseReason.Shop`을 사용하고 BGM은 유지한다. 보스 등장·빙의·히트스톱·선택·메뉴 중 열기 금지를 유지한다. 메뉴가 겹치면 결제도 막는다.

표시는 `ShopInventory.CheckPurchaseLimits` 뒤 코인 확인 순서다. 코인 부족·최대 보유·슬롯 가득·최대 체력 구매 한도·지갑 연결 상태를 안내한다. 슬롯 가득 시 기존 종류 추가 구매와 슬롯 미사용 상품은 허용한다. 코인/수량 변경 이벤트로 재표시하며 별도 구매 상태를 복제하지 않는다.

기존 상점 버튼도 같은 빠른 구매 패널을 연다. 별도 상점 페이지와 전체 화면 덮개는 없다. 기존 숫자키 1~6 사용 경로와 개별 상품 효과 실행기는 변경하지 않는다. 이 작업은 구매 UI 연결이며 #415~#420 등의 효과 구현을 새로 추가하지 않는다.

재적용: `Tools > SoulShift > Main > Apply Quick Buy Shop To Main`. 기존 `Apply In-Game Shop To Main` 및 `Apply Shop Inventory To Main` 경로도 빠른 구매 참조를 다시 연결한다.

변경 파일: QuickBuyShopView(표시·구매·호버), QuickBuyHoverArea(포인터 전달), QuickBuyShopBuilder(레이아웃·Main 연결), GameScreenBuilder/MainSceneBuilder(기존 생성 경로), HUD.prefab/InGameShopPanel.prefab/Main.unity. ShopInventory·ShopProduct·ShopSlotInput·ShopItemSlotsHud와 상품 효과 코드는 수정하지 않는다.

검증 기록은 Verification.json 및 Unity 게임 캡처를 참고한다. 검증은 원본 에디터를 닫지 않고 Temp/Hud472Verification 사본에서 실행한다. 사본은 원본 Assets/Packages/ProjectSettings를 동기화한 후 필요한 UI만 생성했다.

최종 검증: EditMode 1,525/1,525, 그래픽 포함 UI PlayMode 55/55(신규 빠른 구매 10개 포함). 전체 PlayMode에서는 1,175/1,176 통과했고 유일한 실패는 같은 프레임 타이틀→재시작 때 호버 차단 상태가 남는 새 UI 테스트였다. RunResetRequested에서 이를 초기화하도록 수정 후 해당 테스트를 포함한 UI 전체를 다시 통과했다. UI 외 테스트는 수정 후 반복하지 않았다. 단독 생성 메뉴 연결, 스킬 영역의 오호버, 닫기 직후 재오픈 문제도 실패를 먼저 재현하고 수정했다. 기존 그래픽 포함 전체 실행은 느려 중단했고 최종 전체 실행은 nographics로 분리했다.

Main 정적 연결 검사도 통과했다. 최종 독립 검토에서 남은 P1/P2 없음. 원본에 반영한 Main·HUD·상점 Prefab 및 관련 구현 소스가 검증 사본과 동일한지도 해시로 확인했다.

PR 준비: 최신 develop을 78cf55be로 통합한 뒤 EditMode1,533/1,533, 그래픽 포함 UI PlayMode55/55를 다시 통과했다. 이 통합 후 전체 PlayMode는 다시 실행하지 않았다.
