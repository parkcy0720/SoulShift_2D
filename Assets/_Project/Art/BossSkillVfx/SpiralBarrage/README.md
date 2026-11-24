# SpiralBarrage

화살촉은 오른쪽(+X)이 기본입니다. 투사체를 진행 방향으로 회전하고 Muzzle은 발사 위치에 놓습니다.

| 시트 | 용도 | 셀(px) | 프레임 | FPS | 재생 |
| --- | --- | ---: | ---: | ---: | --- |
| SpiralBolt_v1 | 나선 탄막 투사체 (+X) | 24×24 | 4 | 12 | 반복 |
| SpiralBolt_Muzzle_v1 | 나선 탄막 발사 | 64×64 | 5 | 20 | 1회 |

Unity 설정: 32 PPU(32픽셀 = 월드 1유닛), Sprite (Multiple), Point, Clamp, 무압축, Mipmap Off, 중앙 피벗. 프레임은 왼쪽부터 _00 순서입니다. FPS와 반복 방식은 연결 시 지정합니다.

제작: 내장 이미지 생성 → 투명 경계 정리 → 제한 팔레트와 픽셀 격자 적용 → 1행 배열. 투명도는 0 또는 255입니다.

Unity에서 시트를 선택하고 Sprite Editor를 열면 프레임 이름, 셀 경계, 중앙 피벗을 확인할 수 있습니다. 코드 연결은 별도(B 보스 패턴 코드·A 연결).

## SpiralBolt_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 2 by 2 grid. A tiny dark amethyst obsidian energy arrowhead with bright pale mint core, deep plum outline, and a very short violet/teal tail at left. Tip faces right (+X) in ALL frames. Fixed silhouette, varied tail and blink of bright facet. No saturated bright blue.
~~~

## SpiralBolt_Muzzle_v1

~~~text
Use case: stylized-concept. Production sprite VFX for SoulShift, a top-down 2D dark fantasy pixel game, 32 PPU. Isolated true transparent RGBA, no checkerboard, no ground, no words, no dividers, no glow/anti-aliasing. Crisp deliberately chunky pixel clusters and at most 6 colors, near-black outline and bright core legible over dark forest. Perfect evenly spaced centered square cells with generous margins, no overlap; render precisely the indicated grid in reading order. 3 by 2 grid with bottom-right EMPTY. Hunter's violet and mint spiral shot muzzle flash, near black plum, tight mint star on first frame, expands as a serrated split amethyst spiral, finishes as sparse dark violet and teal sparks. Top-down round from center.
~~~

## 2026-11-23 영혼 사냥꾼 v2 (사용자 승인)

- 기존 PNG 크기·셀·프레임 수·FPS·모든 기존 meta/GUID/internalID 유지. 32 PPU·Point·Clamp·Mipmap Off 규격 유지.
- 아트: 청백색 강한 중심·청록 가장자리·보라 균열·어두운 윤곽의 6색, 이진 알파(0/255). 이미지 생성 원본의 같은 격자를 자르고 정사각 여백에 넣어 비율 유지, 전체 프레임 공통 배율/중심으로 최근접 축소했다. 흐린 광원/경계는 불투명도 임계값으로 제거했다. 고해상도 생성 원본을 게임에 그대로 사용하지 않는다.
- 출처: 내장 image_gen. 핵심 지시: SoulShift top-down dark-fantasy pixel-art / Soul Hunter final boss / chunky white-cyan core / violet rune shards / transparent isolated evenly spaced cells / fixed pivot / limited six colors. 원본 생성 격자: 탄 2×2, 발사 3×2 중5개, 흡수4×2, 소환/소멸3×2, 폭탄구체3×2, 폭발4×2 중7개. 다른 시트의 프레임을 끌어다 쓰지 않는다.
- 돌진·분신 이동/나선 도달 거리는 사용자 승인 후 새 Inspector `artRangeScale=1.25` 기본값으로 보정했다. 시간/피해/개수 유지, 돌진 예고도 실제 길이에 동일 배율. 나선 탄은 `artBodyScale=1.5`로 중심 셀 지름과 실제 판정을 함께 0.4→0.6유닛으로 바꾼다. 이 값은 최종 밸런스 확정이 아니며 B 확인 요청 대상이다.
- 장식용 탄 모양 청백색 잔광(1.45배·알파0.4)·잔상에는 판정이 없다. 폭탄 구체 피격 반경0.5·폭발 반경2, 흡수 반경6은 그대로다. 경고는 기존 별도 표시를 유지한다.
- 사운드: 전용 실행5+예고5, 기존 ID를 사용한다. B의 재생 연결은 수정하지 않았다. README_SFX.md의 출처와 타이밍 한계를 따른다.
- 관련 표시 연결은 BossAttackVfx, BossProjectileTrailFx, BossHunterDashTrailFx. B 패턴에는 거리 보정·표시 호출만 최소 적용, 공용 Scene/Prefab 변경 없음. 게임 안 최종 화면/청취는 사용자 확인 대상이다.
