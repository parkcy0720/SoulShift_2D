# QuickBuy v2 Implementation Plan

> For agentic workers: use superpowers:executing-plans. 승인된 시안을 이 세션에서 직접 구현한다.

**Goal:** #488, 승인된 하단 빠른 구매 시안을 실제 Main에 적용한다.
**Architecture:** 기존 InGameShopController의 정지/금지 규칙을 재사용한다. QuickBuyShopView는 실제 ShopInventory와 CoinWallet을 구독하고 구매를 위임한다. 전용 생성기가 기존 상점 Prefab과 Main 참조를 최소 변경한다.
**Tech Stack:** Unity 6000.0.82f1, uGUI, Input System, NUnit.
**Spec:** reports/Shop_QuickBuy_v2/Design.md

## Global Constraints
- 640×360 좌표: 상세 (384,114,248,108), 상품줄 (384,226,248,60), 하단 구매 핸들.
- 전체 화면 덮개 없이 7상품, 선택과 결제 분리, 220ms 닫기/120ms 펼침은 unscaled time.
- C 구매/슬롯 데이터와 A/B 상품 효과는 수정하지 않는다. 기존 Shop 정지/연출 중 금지 유지.
- 기존 미커밋 변경 보존. 사용자 요청 전 커밋/푸시/PR은 만들지 않는다.

## Review Focus
- 상점 정지 상태에서도 포인터 이동/이탈 처리가 계속되는가.
- 슬롯 가득 시 기존 종류·슬롯 미사용 상품은 구매할 수 있는가.
- 코인 이벤트와 구매 이벤트의 호출 순서에도 수량·버튼이 최종 상태를 보이는가.
- 메뉴 중 구매/호버가 열리지 않으며 Shop만 해제하는가.
- 재시작·비활성화 후 구독이나 정지가 남지 않는가.

### Task 1: 실제 구매 UI 계약
- [x] UI/Tests/Runtime/QuickBuyShopPlayModeTests.cs에 Main 연결·코인 변경·결제/한도·호버 이동/이탈·재시작 테스트 작성.
- [x] 검증 사본 최신화 후 새 테스트를 실행해 QuickBuyShopView 부재로 실패 확인.
- [x] UI/QuickBuyShopView.cs와 QuickBuyHoverArea.cs 구현: SelectProduct, PurchaseSelected, EnterArea, ExitArea. 실제 구매 결과로 상태를 표시한다.

### Task 2: 승인 레이아웃과 Main 연결
- [x] UI/Editor/QuickBuyShopBuilder.cs에서 기존 Prefab 내용 교체, 하단 핸들과 호버 영역 설치. 기존 controller 참조 보존.
- [x] GameScreenBuilder 생성 경로에서 신규 레이아웃을 사용한다. MainSceneBuilder의 구매 인벤토리 생성 후 연결한다.
- [x] 별도 사본에서 생성기를 실행, Prefab·Main 결과만 원본에 가져온다. 원본 열린 에디터는 종료하지 않는다.

### Task 3: 회귀 검증과 검토
- [x] 새 PlayMode 테스트 통과; 전체 EditMode/PlayMode 검증 및 실패 기록.
- [x] 실제 Main 구매 화면 캡처로 배치/글자/버튼을 확인한다.
- [x] requesting-code-review 스킬에 따라 독립 검토 후 문제 수정. 사용법과 검증 기록 작성.

## Execution ledger
- #488 생성, codex/488-quick-buy-shop 브랜치. 기존 변경은 보존하고 별도 Unity 검증 사본을 사용했다.
- 신규 뷰 부재로 첫 PlayMode 5개 실패(RED)를 확인한 후 구현했다.
- 기존 ItemSlots가 하단 전체 stretch인 것을 실제 Raycast 테스트로 재현했다(실패 1개). 아이템 칸만 덮는 독립 영역으로 수정했다.
- 기존 상점 생성 경로의 데이터 미연결을 Editor 테스트로 재현했다(RED). ConnectInGameShop에서도 재연결하도록 수정 후 전체 EditMode 1525/1525 통과.
- 닫기 직후 flyout→핸들 raycast 전환으로 자동 재오픈하는 조건을 재현했다(RED). 닫힘을 한 번 소비하고 영역 이탈까지 자동 열기를 차단한다. 직접 핸들 클릭은 허용한다.
- Ruling: 작업은 승인된 시안을 이 세션에서 직접 구현한다. 별도 승인·커밋·PR 단계는 이번 요청에 포함하지 않는다. 런타임 Bind API 대신 Inspector 연결을 사용하여 동적 상태 모델을 추가하지 않는다.
- 그래픽 포함 전체 PlayMode는 실행 시간이 길어 중단하고, 최종 전체 검증을 nographics로 분리했다. UI 캡처는 별도 그래픽 실행에서 확인한다.

- 최종: 전체 PlayMode1175/1176에서 유일한 빠른 재시작 실패를 확인, RunResetRequested에서 hover 상태 초기화로 수정. 이후 전체 UI55/55와 EditMode1525/1525 PASS. 신규 빠른 구매 PlayMode10개 포함. UI 외 테스트는 변경 영향이 없어 재실행하지 않았다.


- 사용자가 후속 요청으로 커밋·푸시·PR 게시를 승인했다. 상품 효과·패키지 등 기존 변경은 포함하지 않고 빠른 구매 UI와 관련 에셋·검증 기록만 게시한다.
