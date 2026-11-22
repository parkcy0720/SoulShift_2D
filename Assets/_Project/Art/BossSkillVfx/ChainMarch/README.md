# ChainMarch

충격 발생 지점의 발밑에 링을 중앙 정렬합니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| ChainMarch_Step_v1 | 철쇄 진군 발밑 충격 | 128×128 | 6 | 12 | 1회 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## ChainMarch_Step_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 3 columns 2 rows. Warden iron-gray and ember orange heavy footfall shock ring, top-down long ellipse expanding on the ground, heavy segmented charcoal scallops, sharp orange chips and sparse hot cream glints, ring breaks apart and then fades into cinders.
~~~

## 2026-11-22 사용자 승인 v2

철쇄 진군 충격을 밝은 타격별·굵은 원형 파편 링·흩어지는 잿불로 재제작했다. 기존 128×128 셀 6개·20FPS·시트 768×128·meta/internalID는 유지한다. 사용자 승인으로 실제 충격 반경과 연출을 1.5배로 함께 확대하고 개별 원형 예고·원형 잔광은 끈다. 경로 예고는 유지한다.

제작: 내장 image_gen. 프롬프트 핵심: dark-fantasy chunky pixel-art, white-orange impact, open round shock ring, gray iron/stone chips, transparent center, 6-color palette, ample cell margins, chronological frames. 격자 분리 후 모든 프레임에 같은 배율·중심을 적용하고 최근접 축소·6색 팔레트·이진 알파로 내보냈다. 프레임별 임의 확대나 판정 변경은 없다. 보이는 파편은 비판정 장식이며 실제 피해는 패턴의 원형 판정이다.

### 가독성 재수정

사용자의 추가 피드백으로 6프레임 재생을 20→12FPS(0.3→0.5초)로 늘린다. 실제 충격 5회·0.25초 간격·반경 1.5는 유지하고 표시만 겹쳐 읽히게 한다. 밝은 링이 첫 4프레임 동안 남도록 그림도 보강한다. 기존 시트 크기·셀·프레임 수·meta는 유지한다.
