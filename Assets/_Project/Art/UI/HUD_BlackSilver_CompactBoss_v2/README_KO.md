# 슬림 보스 HUD v2

기존 블랙·실버 HUD의 보스 표시만 변경했다. 스택·플레이 타임·처치·코인·스킬·아이템·HP·붕괴는 기존 화면과 동일하다.

- 별도 보스 타이머 판과 보스 얼굴·복잡한 장식을 하나의 가로 판으로 통합.
- 640×360 기준 x220, y32, 200×28. 플레이 타임 바로 아래. 기존 보스 영역은 y34~99 높이65, 새 판은 y32~60 높이28.
- 왼쪽 보스 이름, 오른쪽 남은 시간, 아래 얇은 체력바. 숫자 HP는 표시하지 않는다.
- 기존 타이머 프레임을 9-slice 방식으로 재구성해 동일한 실버 질감을 유지했다.
- 중간 보스는 기존 120초 제한을 표시하고, 최종 보스는 시간 Text만 숨긴다.
- PNG는 2배 텍스처. Sprite Single / PPU64 / Point / 무압축 / Mipmap Off.
- Layout.json의 화면 위치는 640×360 기준, 판 내부 Rect는 2배 텍스처 픽셀 기준이다.

## 연결

기존 BossFrame·BossTimer Image를 숨기고 BossCompact Image 하나와 Track·Fill Image를 배치한다. nameRect·timerRect에는 기존 Text 값을 연결하며 hpFillRect에는 기존 HP 정규화 값을 사용한다. 기존 Fill_Boss PNG를 재사용한다.

## 검증과 범위

`BossHealthHUD.prefab`에 적용했고 Main의 보스 루트 크기·상단 위치도 동기화했다(#472). 보스 시간은 현재 표시 보스와 실제 제한 전투의 번호가 일치할 때만 보인다. 중첩 보스가 다른 전투의 시간을 잘못 표시하지 않는다.

실제 Unity 테스트 및 캡처: `reports/HUD_InGame_Implementation`.
