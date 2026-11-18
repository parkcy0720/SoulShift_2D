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
