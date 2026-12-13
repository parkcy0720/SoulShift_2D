# HomingBarrage

본체는 방향 없이 반복합니다. 적중 또는 소멸 지점에는 Hit를 한 번 재생합니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| HomingOrb_v1 | 유도탄 본체 | 32×32 | 4 | 12 | 반복 |
| HomingOrb_Hit_v1 | 유도탄 적중·소멸 | 48×48 | 5 | 20 | 1회 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## HomingOrb_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 2 by 2 grid. Compact spherical sentient eyeball projectile, ivory sclera, vivid yellow ring, dark pupil, burnt amber rim, tiny paired wisps orbiting with a quarter turn in each frame; body stable, no implied permanent forward direction.
~~~

## HomingOrb_Hit_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 3 by 2 grid with bottom-right EMPTY. Golden eyeball orb impact: compact white core ignition, outward jagged amber petal burst, wide broken ring, scattered golden splinters, a few dark orange embers. Each successive frame readable against dark green.
~~~

## 2026-11-22 사용자 승인 v2

- HomingOrb_v1: 32×32 셀 4개·12FPS·128×32·meta/internalID 유지. 상아색 눈·굵은 금빛 홍채·보라 테두리·작은 룬으로 교체했다.
- 표시 셀을 실제 hitRadius×2에 맞추고 이동 경로의 짧은 잔상 2개로 방향을 읽게 한다. 현재 판정 반경 0.25·표시 셀 지름 0.5유닛. 잔상은 비판정 장식이며 Pause 때 함께 멈춘다.
- 속도·추적 회전·개수·수명·피해는 유지한다. 명중 시트 HomingOrb_Hit_v1은 유지한다.

제작 출처: 내장 image_gen, dark-fantasy chunky pixel-art / ivory-gold lens / violet runes / true transparency / 6-color palette / consistent cell anchors. 격자를 나눈 뒤 원본 비율을 유지해 정사각 여백에 넣고, 전체 프레임에 같은 배율·중심으로 최근접 축소·6색·이진 알파를 적용했다. 기존 PNG 규격·프레임 수·32 PPU·Point·GUID/internalID는 유지한다. 개별 모션의 재생 시간은 변경하지 않았다.

### 2026-11-22 탄 가독성 후속 보정

- 중심 탄의 판정 지름 0.5유닛은 유지하고, 약 0.95유닛 지름의 속이 빈 금빛 16각 장식 고리와 어두운 외곽선을 추가했다. LineRenderer(점들을 선으로 잇는 표시)로 만들며 충돌·피해 컴포넌트는 없다.
- 잔상 2개→3개, 알파 0.32/0.15→0.65/0.40/0.22, 위치 이력 최대 0.20→0.32초로 강화했다. 소리·원본 PNG/meta·탄 속도·개수·수명·판정은 유지한다.
- 표시 전용 BossProjectileTrailFx 수정이며 보스 패턴·공용 Scene/Prefab 변경 없음. 고리의 바깥 부분은 피격 범위가 아니다. 사용자 Main 화면 판독·청취는 NOT_RUN.
