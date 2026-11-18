# WatcherEyes

감시안의 최대 폭은 38px(약 1.2 월드 유닛)입니다. 광선은 +X 기준으로 회전하며 좌우 반복이 가능합니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| WatcherEye_v1 | 감시안 본체 | 48×48 | 6 | 8 | 반복 |
| WatcherEye_Beam_v1 | 감시안 광선 (+X 반복 타일) | 48×24 | 4 | 16 | 반복 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## WatcherEye_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 3 columns 2 rows. Floating occult horizontal almond eye with warm white sclera, dark crimson-brown vein marks, amber iris and black narrow pupil, all dark edged. Same approximate bounding circle; animation cycles gaze center, left, closing, closed, reopening with pupil right, gaze center with pupil slightly offset. One eye only per cell.
~~~

## WatcherEye_Beam_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 2 by 2 grid. Thin horizontal hot amber eye ray, pale yellow centerline with traveling zigzag notches, red-brown shadow edges. Crop cleanly at both ends with same edge profile so the line repeats seamlessly. Different from thick white main tracking beam. Leave vertical padding only.
~~~
