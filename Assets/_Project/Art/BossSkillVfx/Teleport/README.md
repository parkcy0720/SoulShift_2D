# Teleport

출발 위치와 도착 위치에 각각 Out과 In을 배치합니다. 보스 몸체는 포함되지 않습니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| TeleportOut_v1 | 순간이동 출발 (위로 빨려 올라감) | 128×128 | 8 | 20 | 1회 |
| TeleportIn_v1 | 순간이동 도착 (바닥에서 솟아오름) | 128×128 | 8 | 20 | 1회 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## TeleportOut_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 4 columns 2 rows. Inspector teleport departure, dark amethyst vortex and pale lilac angular shards suction upward on screen. Reads as a substantial spectral rupture breaking from a grounded ellipse into thin elevated broken pixel streams, then a few dark trailing embers. No character, no body.
~~~

## TeleportIn_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 4 columns 2 rows. Inspector teleports in: first faint ground-level violet crack and ellipsoid lock-on locus, then lilac jagged shards erupt up from ground in blooming fountain, settle to drifting motes. Strong near-black plum scaffold. No character, no body.
~~~
