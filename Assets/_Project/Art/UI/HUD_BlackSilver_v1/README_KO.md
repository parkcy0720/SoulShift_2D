# SOUL SHIFT 블랙·실버 HUD 에셋 v1

사용자 첨부 화면의 리벳과 은색 이중 베벨 프레임을 참고해 내장 imagegen으로 6개 구성 요소를 제작했다. 생성 프롬프트와 원본은 reports/HUD_BlackSilver_20261116/GenerationPrompts.json 및 Source에 있다.

- 플레이어 프로필·이름 영역 제거. 빙의 스택 4종(기사·마법사·암살자·골렘)을 좌상단으로 독립.
- 플레이 타임은 상단 중앙, 중간 보스 카운트다운은 그 아래 별도 판, 보스 체력판은 그 아래.
- 처치·코인·상점은 우상단. 하단 스킬 10칸·HP·붕괴·아이템 6칸 유지.
- UI 프레임·패널·카운터 심볼은 무채색 블랙·실버. 체력·영혼·경고 등 의미가 있는 막대와 스킬·아이템 그림은 구분색을 유지.
- 플레이어 프로필은 제거하지만 보스 체력판의 보스 아이콘·이름은 유지.

## 파일과 설정

- PNG 23개: 스택판, 플레이 타임판, 보스 타이머·체력판, 카운터, 하단판, 아이템·스킬 슬롯 3상태, 상점 버튼, 공통 9-slice 판, 게이지 채움 7종 및 원본 역할 판.
- Manifest.json: 파일 크기, GUID, 해시, 화면 표시 크기. Layout.json: 화면 배치와 숫자·스킬·아이템 영역.
- 640×360 화면 기준 2배 텍스처, Sprite Single, PPU 64, Point, 압축 없음, Mipmap Off, Clamp, Full Rect. 전체 패널은 Simple Image로 사용.
- Panel_9Slice와 개별 슬롯은 .meta의 Border로 Sliced Image에 사용할 수 있다. 여러 칸이 포함된 BottomPanel·Stacks 전체를 9-slice로 늘리지 않는다.
- PNG에 대사·이름·숫자·수량은 구워 넣지 않았다. Galmuri9 텍스트와 실제 스킬·아이템 그림은 별도로 올린다.
- Layout.json의 screenRect는 640×360 기준 좌상단 원점이다. 각 판 안 local Rect는 2배 텍스처 픽셀 단위이므로 Unity UI에서는 나누기 2 후 사용한다.

## 연결과 검증

에셋 납품이다. 현재 사용 중인 HUD_v2, HUD.prefab, HUDLayoutV2Builder, Scene을 변경하지 않았다. 새 배치는 별도 연결이 필요하다.

- 기존 PlayerStatus의 초상화·육체명·시간 UI 대신 Stacks 숫자 4칸을 연결하고, 플레이 시간 Text를 PlayTime 판으로 이동한다.
- 스택은 현재/50, 50은 MAX. 새 런에서 기존 시스템의 초기화를 따른다.
- 중간 보스 카운트다운은 현재 규칙의 120초를 표시한다. 최종 보스에서는 카운트다운을 숨기는 기존 정책을 유지한다.
- HP·붕괴 채움은 Layout의 각 track 안에서 Image Filled 또는 폭 조절 방식으로 표시한다. 프로토타입 값은 예시다.
- 프레임 무채색 여부, 이진 알파, 슬롯 수 4/10/6, 파일 참조·가져오기 설정·압축 묶음은 파일 검사 대상으로 한다.
- Unity 에디터 임포트와 실제 Play는 이번 작업에서 확인하지 않았다.

재출력: python Docs/ArtPipeline/build_hud_black_silver.py
