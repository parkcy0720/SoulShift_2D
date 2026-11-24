# TrackingBeam

몸통은 +X 방향으로 같은 프레임을 48px(월드 1.5유닛) 단위로 반복합니다. 발사구와 착탄은 빔 시작점과 끝점에 놓습니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| TrackingBeam_Tile_v1 | 추적 광선 몸통 (+X 반복 타일) | 48×24 | 4 | 16 | 반복 |
| TrackingBeam_Origin_v1 | 추적 광선 발사구 (+X) | 48×48 | 4 | 16 | 반복 |
| TrackingBeam_Impact_v1 | 추적 광선 착탄 (+X) | 48×48 | 4 | 16 | 반복 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## TrackingBeam_Tile_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 2 by 2 grid; each cell contains a horizontal yellow-gold laser strip, perfectly straight white centerline, jagged thin warm yellow ridges, outlined with burnt amber. Leave vertical padding only. The left and right ends have identical profile and must be clean horizontal cuts through the active beam so it can repeat without seam. No rounded endcaps. Each frame a different crawling interior streak.
~~~

## TrackingBeam_Origin_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 2 by 2 grid. Inspector beam origin, circular warm gold focusing iris aperture, white-hot center diamond, broken amber outer aperture, dark rust edging; beam firing toward right, keep glyph centered and compact. Animate outer aperture sparks around the persistent center.
~~~

## TrackingBeam_Impact_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 2 by 2 grid. Inspector yellow-white laser impact bloom, incoming from left, forked animated amber splinters directed toward right, near-black burnt rim and white hot epicenter. Keep center stable and spark crown shifting.
~~~

## 2026-11-22 사용자 승인 v2

- 기존 발사구·몸통·착탄 PNG와 meta는 모두 유지한다. 조준이 고정되는 Lock 순간에 기존 발사구 4프레임을 짧게 번쩍여 고정 시점을 강조한다.
- 몸통의 Tiled 길이·스케일은 기존 방식이며 실제 beamWidth와 같게 유지한다(현재 1.2유닛). 잠금 섬광 크기도 이 폭을 기준으로 하며 범위·추적·Lock/Fire 시간·피해는 바꾸지 않는다.
- 잠금 섬광은 취소·초기화 시 정리한다. 공유 예고 프리팹과 Scene은 수정하지 않는다.
