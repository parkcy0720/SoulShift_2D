# GroundSlam

내리찍는 위치에 충격을 중앙 정렬합니다. 효과 이미지 크기는 피해 판정 범위를 결정하지 않습니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| GroundSlam_Impact_v1 | 내리찍기 충격 | 256×256 | 8 | 20 | 1회 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## GroundSlam_Impact_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 4 columns 2 rows. Warden top-down heavy ground slam: central jagged cream-hot strike, gray broken iron/stone plates, ember orange branching fissures, low elliptical ragged shockwave expanding, begins dense and dangerous, ends as separate ash and embers. Ground itself transparent and no character.
~~~

## 2026-11-22 사용자 승인 v2

내리찍기 충격을 밝은 단발 섬광 → 중심이 열린 원형 돌·쇠 충격 링 → 잿불로 재제작했다. 기존 256×256 셀 8개·20FPS·시트 2048×256·meta/internalID는 유지한다.

제작: 내장 image_gen. 프롬프트 핵심: dark-fantasy chunky pixel-art, white-orange impact, open round shock ring, gray iron/stone chips, transparent center, 6-color palette, ample cell margins, chronological frames. 격자 분리 후 모든 프레임에 같은 배율·중심을 적용하고 최근접 축소·6색 팔레트·이진 알파로 내보냈다. 프레임별 임의 확대나 판정 변경은 없다. 보이는 파편은 비판정 장식이며 실제 피해는 패턴의 원형 판정이다.
