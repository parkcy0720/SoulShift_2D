# 거석 폭주 연출 v2

기획: [01_GAME_SPEC §9·§16](../../../../../Docs/01_GAME_SPEC.md). 바위 조각이 한 덩어리로 모이고, 구르는 동안 먼지와 파편이 뒤따른다. 피해가 적용된 접촉에만 임팩트를 표시한다.

| 파일 이름 부분 | 프레임 | 임시 재생 속도 | 사용 |
| --- | ---: | ---: | --- |
| Roll | 6 | 12 fps (0.5초/회전) | 방향 공통 루프. 3초 지속시간은 별도의 게임 상태가 관리 |
| Start | 5 × 8방향 | 20 fps (0.25초) | 발동 시 1회. 돌조각이 모여 바위가 됨 |
| Trail | 5 × 8방향 | 16 fps (약 0.31초) | 이동 중 뒤로 흩어지는 월드 공간 먼지·파편. 발생 간격은 임시 0.09초 |
| Impact | 5 × 8방향 | 20 fps (0.25초) | 접촉점에서 밀쳐내기 방향으로 1회 |
| End | 5 × 8방향 | 20 fps (0.25초) | 바위가 돌조각으로 흩어질 때 1회 |
| SoulUI_SkillIcon | 64 × 64 | — | 기존 v1 아이콘의 주황색 바위와 속도선에 이끼를 추가 |

스프라이트 한 칸은 128×128, PNG는 투명 배경이다. Roll의 보이는 바위 지름은 약 80 px(임시)이다. 방향별 행은 위에서부터 **S, SW, W, NW, N, NE, E, SE**이며 프레임은 왼쪽에서 오른쪽이다. 원본과 같은 중앙 Pivot(스프라이트를 붙이는 기준점)을 사용한다. 32 PPU는 게임 공간 1유닛에 32픽셀, Point는 픽셀을 흐리지 않는 필터다. Multiple은 PNG 한 장에서 여러 프레임을 읽는 모드다. 아이콘은 Single이다. Compression None, Mip Maps Off, Clamp로 임포트한다.

## 직접 확인

1. Unity Project의 Assets/_Project/Art/SkillVfx/Golem_BoulderRampage에서 ..._Roll_v2.png를 선택한다. Inspector에서 Sprite Mode → Multiple, Pixels Per Unit → 32, Filter Mode → Point, Compression → None을 확인한다.
2. Sprite Editor에서 128×128 프레임 6개가 잘렸는지 본다. Start·Trail·Impact·End는 각각 5열×8행이다.
3. .anim을 선택해 Inspector Preview의 ▶로 재생한다. Preview가 보이지 않으면 Animation 창에서 검증용 SpriteRenderer의 클립으로 미리 본다. Roll_Loop_v2만 Loop Time이 설정된다.

## 필요한 연결 목록

- **A 박채연 / C 정원엽:** 연출용 SpriteRenderer에 Start → Roll → End를 재생한다. 클립은 지정한 GameObject의 SpriteRenderer m_Sprite에 바인딩한다. 연출 중에는 기존 몸 렌더러를 숨기고 종료 시 현재 몸 표시를 복구한다. 그림자·상태 표시·충돌체는 별도로 유지한다. 상태 교체·재시작 등 강제 종료는 즉시 정리한다.
- **C 정원엽:** 이동할 때만 루프를 진행하고 Trail을 방출한다. 유효 피해 신호에만 접촉점에서 Impact를 재생한다. 실제 이동/밀쳐내기 방향으로 클립을 선택한다. 연출이 3초 지속시간을 늘리지 않도록 발동 신호에 맞춰 시작한다. 일시정지와 강제 종료에 개별 파편도 정지 또는 정리한다.
- **C 정원엽 / D 박서현:** 스킬 정의의 Icon에 v2를 연결해 획득 화면과 HUD에서 확인한다. 적 적용이 필요하면 **B 최호석**과 적 프리팹 연결을 협의한다.

v1 PNG 및 카탈로그를 유지한다. v1 바위와 아이콘을 바탕으로 제작했다. Start·Roll·End는 바위와 돌조각으로 구성했다. 예시는 스프라이트 합성 미리보기다.
