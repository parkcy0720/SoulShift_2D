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

## 2026-11-22 사용자 승인 v2

- WatcherEye_v1: 48×48 셀 6개·8FPS·288×48 유지, 금빛 홍채·보라 철제 테두리·렌즈 반짝임으로 교체.
- 신규 WatcherBolt_v2: 32×32 셀 4개·12FPS·128×32, 금빛 렌즈 탄. 실제 탄 판정 지름에 표시 셀을 맞추고 짧은 잔상 2개를 추가한다. 잔상은 비판정 장식이다.
- 실제 패턴은 탄이 날아가 피해를 주므로 즉시 길게 닿는 WatcherBeamFlash 호출을 짧은 발사구 섬광으로 바꿨다. 기존 WatcherEye_Beam_v1과 호환 도우미는 다른 참조를 위해 유지한다.
- 감시안 직선 탄과 유도탄이 쓰는 BossProjectileLauncher의 표시 연결만 바꿨다. 속도·개수·피해·판정·수명·프리팹은 유지한다.

제작 출처: 내장 image_gen, dark-fantasy chunky pixel-art / ivory-gold lens / violet runes / true transparency / 6-color palette / consistent cell anchors. 격자를 나눈 뒤 원본 비율을 유지해 정사각 여백에 넣고, 전체 프레임에 같은 배율·중심으로 최근접 축소·6색·이진 알파를 적용했다. 기존 PNG 규격·프레임 수·32 PPU·Point·GUID/internalID는 유지한다. 개별 모션의 재생 시간은 변경하지 않았다.

### 2026-11-22 탄 가독성 후속 보정

- 중심 탄의 판정 지름 0.5유닛은 유지하고, 약 0.95유닛 지름의 속이 빈 금빛 16각 장식 고리와 어두운 외곽선을 추가했다. LineRenderer(점들을 선으로 잇는 표시)로 만들며 충돌·피해 컴포넌트는 없다.
- 잔상 2개→3개, 알파 0.32/0.15→0.65/0.40/0.22, 위치 이력 최대 0.20→0.32초로 강화했다. 소리·원본 PNG/meta·탄 속도·개수·수명·판정은 유지한다.
- 표시 전용 BossProjectileTrailFx 수정이며 보스 패턴·공용 Scene/Prefab 변경 없음. 고리의 바깥 부분은 피격 범위가 아니다. 사용자 Main 화면 판독·청취는 NOT_RUN.
