# SoulBomb

영혼 사냥꾼의 파괴 가능한 영혼 폭탄 구체와 폭발.

| 파일 | 셀 | 수 | FPS | 재생 |
| --- | ---: | ---: | ---: | --- |
| Resources/SoulBomb_Orb_v1_01~06.png | 32×32 | 6 | 10 | 반복 |
| Resources/SoulBomb_Blast_v1_01~07.png | 128×128 | 7 | 14 | 1회 0.5초 |

구체 몸은 실제 피격 지름1유닛, 폭발 셀은 판정 지름4유닛에 맞춘다. 폭발 예고는 마지막1초에 구체가 멈추고 별도 링으로 표시한다. Armed에서는 표시 잔광의 맥동만 빨라지고 Collider2D(2D 충돌/피격 영역)와 중심 탄 크기는 바뀌지 않는다.
## 2026-11-23 영혼 사냥꾼 v2 (사용자 승인)

- 기존 PNG 크기·셀·프레임 수·FPS·모든 기존 meta/GUID/internalID 유지. 32 PPU·Point·Clamp·Mipmap Off 규격 유지.
- 아트: 청백색 강한 중심·청록 가장자리·보라 균열·어두운 윤곽의 6색, 이진 알파(0/255). 이미지 생성 원본의 같은 격자를 자르고 정사각 여백에 넣어 비율 유지, 전체 프레임 공통 배율/중심으로 최근접 축소했다. 흐린 광원/경계는 불투명도 임계값으로 제거했다. 고해상도 생성 원본을 게임에 그대로 사용하지 않는다.
- 출처: 내장 image_gen. 핵심 지시: SoulShift top-down dark-fantasy pixel-art / Soul Hunter final boss / chunky white-cyan core / violet rune shards / transparent isolated evenly spaced cells / fixed pivot / limited six colors. 원본 생성 격자: 탄 2×2, 발사 3×2 중5개, 흡수4×2, 소환/소멸3×2, 폭탄구체3×2, 폭발4×2 중7개. 다른 시트의 프레임을 끌어다 쓰지 않는다.
- 돌진·분신 이동/나선 도달 거리는 사용자 승인 후 새 Inspector `artRangeScale=1.25` 기본값으로 보정했다. 시간/피해/개수 유지, 돌진 예고도 실제 길이에 동일 배율. 나선 탄은 `artBodyScale=1.5`로 중심 셀 지름과 실제 판정을 함께 0.4→0.6유닛으로 바꾼다. 이 값은 최종 밸런스 확정이 아니며 B 확인 요청 대상이다.
- 장식용 탄 모양 청백색 잔광(1.45배·알파0.4)·잔상에는 판정이 없다. 폭탄 구체 피격 반경0.5·폭발 반경2, 흡수 반경6은 그대로다. 경고는 기존 별도 표시를 유지한다.
- 사운드: 전용 실행5+예고5, 기존 ID를 사용한다. B의 재생 연결은 수정하지 않았다. README_SFX.md의 출처와 타이밍 한계를 따른다.
- 관련 표시 연결은 BossAttackVfx, BossProjectileTrailFx, BossHunterDashTrailFx. B 패턴에는 거리 보정·표시 호출만 최소 적용, 공용 Scene/Prefab 변경 없음. 게임 안 최종 화면/청취는 사용자 확인 대상이다.
