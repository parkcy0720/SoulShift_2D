# ShadowClone

분신의 생성과 소멸 위치에서 각각 한 번 재생합니다. 분신 몸체는 포함되지 않습니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| ShadowClone_Spawn_v1 | 분신 소환 | 128×128 | 6 | 16 | 1회 |
| ShadowClone_Fade_v1 | 분신 소멸 | 128×128 | 6 | 16 | 1회 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## ShadowClone_Spawn_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 3 columns 2 rows. Hunter shadow clone summons, no character. Low dark-purple floor rift sweeps open, violet crescent split and thin pale mint highlights resolve into tall negative-space silhouette of the portal, tears into wisps. Purple dominates, teal accent only, no ground depicted.
~~~

## ShadowClone_Fade_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 3 columns 2 rows. Shadow clone disappearance VFX alone, no character. Two close charcoal-plum spectral crescents fracture diagonally into purple fragments with sparse teal pinpoints, fragments loosen and sink into a low disappearing coil.
~~~
