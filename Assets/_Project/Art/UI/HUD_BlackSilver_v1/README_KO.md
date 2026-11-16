# SOUL SHIFT 블랙·실버 HUD 에셋 v1

리벳과 은색 이중 베벨을 사용한 인게임 HUD 에셋 모음이다. 실제 보스 표시는 옆 폴더 `HUD_BlackSilver_CompactBoss_v2`의 통합판을 사용한다(#472).

- 플레이어 프로필·이름 영역 제거. 빙의 스택 4종(기사·마법사·암살자·골렘)을 좌상단으로 독립.
- 플레이 타임은 상단 중앙. 보스 이름·남은 시간·체력은 그 아래 슬림 통합판(v2)에 표시한다.
- 처치·코인·상점은 우상단. 하단 스킬 10칸·HP·붕괴·아이템 6칸 유지.
- UI 프레임·패널·카운터 심볼은 무채색 블랙·실버. 체력·영혼·경고 등 의미가 있는 막대와 스킬·아이템 그림은 구분색을 유지.
- 플레이어 프로필과 보스 아이콘은 표시하지 않는다. 보스 이름은 통합판 왼쪽에 표시한다.

## 파일과 설정

- PNG 23개: 스택판, 플레이 타임판, 보스 타이머·체력판, 카운터, 하단판, 아이템·스킬 슬롯 3상태, 상점 버튼, 공통 9-slice 판, 게이지 채움 7종 및 원본 역할 판.
- Manifest.json: 파일 크기, GUID, 해시, 화면 표시 크기. Layout.json: 화면 배치와 숫자·스킬·아이템 영역.
- 640×360 화면 기준 2배 텍스처, Sprite Single, PPU 64, Point, 압축 없음, Mipmap Off, Clamp, Full Rect. 전체 패널은 Simple Image로 사용.
- Panel_9Slice와 개별 슬롯은 .meta의 Border로 Sliced Image에 사용할 수 있다. 여러 칸이 포함된 BottomPanel·Stacks 전체를 9-slice로 늘리지 않는다.
- PNG에 대사·이름·숫자·수량은 구워 넣지 않았다. Galmuri9 텍스트와 실제 스킬·아이템 그림은 별도로 올린다.
- Layout.json의 screenRect는 640×360 기준 좌상단 원점이다. 각 판 안 local Rect는 2배 텍스처 픽셀 단위이므로 Unity UI에서는 나누기 2 후 사용한다.

## 연결과 검증

`HUDLayoutV2Builder`가 `HUD.prefab`에 이 에셋을 적용한다. `BossHealthHUDBuilder`는 v2의 보스 통합판을 적용한다. 기존 보스 타이머·체력 프레임 PNG는 원본 호환용이며 현재 화면에는 표시하지 않는다.

- 스택 4칸은 PossessionStacks 이벤트를 읽어 현재/상한과 MAX를 표시한다. 새 런과 비활성 후 복귀에도 동기화한다.
- 시간은 PlayTimePanel, 처치·코인·상점은 KillCounter, 스킬10·아이템6은 BottomPanel에 연결한다.
- HP·영혼 시간·붕괴는 기존 Image Filled를 사용한다. 붕괴 라벨은 설정된 수명과 현재 게이지로 계산한다.
- 재적용: `Tools > SoulShift > Main > Apply HUD Layout v2 To Main`.
- 실제 Unity 테스트와 게임 캡처는 `reports/HUD_InGame_Implementation`에 기록했다.
