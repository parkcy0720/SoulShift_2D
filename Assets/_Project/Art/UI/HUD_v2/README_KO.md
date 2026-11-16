# 인게임 HUD v2 에셋 (#368)

롤 인게임 화면을 참고한 배치용 HUD 그림이다. 좌상단 프로필, 우상단 처치 수·코인·상점, 하단 중앙 스킬·HP·붕괴·아이템, 상단 중앙 보스 체력판과 중간 보스 카운트다운으로 나뉜다.

- 원본은 요구사항 명세서 v1.7(#411 문서, 커밋 `50352bc7`) 기준으로 만든 고해상도 PNG 8장이다. 원본과 가공 스크립트는 저장소에 넣지 않았다(`reports/SoulShift_HUD_Rework_20261115_v2`, 로컬).
- 원본의 투명 여백을 자르고, 640×360 화면 기준 표시 크기의 **2배 텍스처**로 줄였다. 프리멀티플 알파 LANCZOS 축소 뒤 알파를 이진화해 테두리를 또렷하게 했다. 화면에서는 절반 크기로 표시한다.
- Import: Sprite Single, Point, 무압축, 밉맵 없음, PPU 64, Full Rect. `HUDLayoutV2Builder.ImportArt`가 맞춘다.

| 파일 | 표시 크기(1배) | 쓰는 곳 |
| --- | --- | --- |
| `SoulUI_HUD2_Profile` | 176×80 | 좌상단: 초상화·이름·플레이 타임·보스 시간, 빙의 스택 4칸(기사·마법사·암살자·골렘) |
| `SoulUI_HUD2_Counters` | 150×22 | 우상단: 처치 수·코인·상점 가방 |
| `SoulUI_HUD2_BottomPanel` | 320×70 | 하단 중앙: 스킬 10칸, HP·붕괴 막대, 아이템 6칸 |
| `SoulUI_HUD2_BossFrame` | 250×46 | 상단 중앙 보스 체력판(왼쪽 원에 보스 얼굴) |
| `SoulUI_HUD2_BossTimer` | 100×16 | 체력판 위 중간 보스 카운트다운(최종 보스는 숨김) |
| `SoulUI_HUD2_ItemSlot_Empty/Ready/Disabled` | 18×18 | 아이템 칸 3상태 |
| `SoulUI_HUD2_Fill_Hp/Soul/Trail/Collapse` | 막대 길이에 맞춰 늘림 | HP·영혼 시간·잔상·붕괴(회색조, 단계 색을 곱함) |
| `SoulUI_HUD2_BossIcon_Warden/Inspector/Hunter` | 20×20 | 보스 스프라이트 남쪽 첫 프레임의 윗부분 |
| `SoulUI_ItemIcon_*_v1` / `_Large_v1` | 14×14 / 32×32 | 상점 상품 7종·환경 공격 3종. 아이템 칸·상점(#413·#414·#423)에서 쓴다 |

- 칸 좌표는 원본 금테를 재서 1배로 바꾼 값이며 `HUDLayoutV2Builder`에 있다. 원본 칸 간격이 조금 불규칙해 스킬 칸 너비가 19~21px로 다르다.
- 프로필의 스택 심볼은 종류 구분용이고 숫자는 그림에 없다. `현재/50`(50은 MAX) 글자는 HUD가 따로 쓴다.
