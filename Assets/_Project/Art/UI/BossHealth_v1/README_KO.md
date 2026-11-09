# 보스 체력바 에셋 — #239

기존 SoulUI의 금속 테두리·작은 청록 장식을 사용한 얇고 긴 체력바다. 프레임·어두운 바탕·집행관 황금색·감찰관 보라색·사냥꾼 자홍색·피해 잔상으로 분리했다. 이름과 HP 숫자는 이미지에 포함하지 않는다.

- 원본 시트는 SoulUI_BossHealth_Components_v1.png. 분리 PNG는 원본을 다시 그리지 않고 투명 여백을 잘라 추출했다. sprite_rects.json의 좌표는 원본 왼쪽 위 기준이다.
- 프레임 중앙은 투명하다. Track → DamageTrail → Fill → Frame → 별도 텍스트 순서로 쌓는다.
- Fill과 DamageTrail은 UI Image의 Filled / Horizontal / Left로 쓴다. 체력 비율은 현재 HP / 최대 HP이며 프레임 전체를 줄이지 않는다.
- 640×360 기준 이름은 위에서 54~66px, 프레임은 67~89px, 너비 300px를 초깃값으로 쓴다. 기존 상단 중앙 HUD 바로 아래이며 픽셀 폰트는 기존 Galmuri9 10px를 사용한다.
- Sprite (2D and UI), Single, Point, 압축 없음, Mipmap Off를 사용한다. 실제 설정은 BossHealthHUDBuilder에서 적용한다.
- 임시 연출값: 피해 잔상 대기 0.25초, 초당 0.8 비율 감소. 실제 HP 채움은 즉시 갱신한다. Pause 동안 잔상도 멈춘다.

배치: BossHealthHUD.prefab을 기존 Main Canvas 아래 HUD 다음에 한 개 배치한다. 공용 Main·HUD Prefab과 전투 코드는 변경하지 않는다. 최종 사용법·검증은 Docs/03_QA_AND_OPEN_ISSUES.md에 기록한다.

최초 배치 이미지는 디자인 예시이며 실제 게임 캡처가 아니다. 실제 캡처는 reports/BossHealthHUD에 보관한다.

보스 이름(#313): `BossHealthHUD`의 `Boss Display Names`(번호 0=집행관·1=감찰관·2=사냥꾼)를 Inspector에서 바꾼다. 비우면 보스 정의의 DisplayName을 쓴다. 이름은 Galmuri11 12px·크림색이며 문구는 임시다.
