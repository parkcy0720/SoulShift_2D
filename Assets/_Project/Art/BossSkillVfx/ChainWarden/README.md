# 집행관 사슬 끝 연출 v2

- 기존 `Resources/BossChainLink_v1.png`(28×8 반복 고리)와 meta는 유지한다.
- 신규 `Resources/BossChainHook_v2.png`: 32×32 단일 스프라이트, 32 PPU·Point·Clamp·무압축·이진 알파. 끝점 안쪽에 별도로 배치해 반복 고리 끝에서 갈고리가 잘리지 않게 한다. 원본 그림은 내장 image_gen으로 생성했다.
- 생성 프롬프트 핵심: dark fantasy chunky pixel-art heavy steel J-shaped grappling hook, left attachment / right tip, silver edge / charcoal shadow / small ember rivet, true transparency, full silhouette with margins. 알파 경계를 정리하고 최근접 축소·6색 팔레트로 내보냈다.
- `BossChainVisual`은 전체 사슬에 정수 개수의 반복 고리를 배치한다. 끝의 반쪽 고리는 없애며 고리 비율은 가장 가까운 정수 반복 수에 맞춰 조금 조정된다. 사슬 굵기 변경·정지·회수·취소 때 끝 갈고리도 함께 갱신한다.
- 적용은 B 담당 사슬 표시 코드와 협의하는 변경이다. 피해·도달 거리·방향은 패턴이 결정하며 갈고리는 판정 끝점 바깥으로 나가지 않게 배치한다. 창살 울타리는 기존 반복 고리를 유지한다.

- 추가 피드백: 끝 갈고리 길이는 사슬 굵기의 1.8→3배(`hookLengthScale` Inspector 시험값)로 확대한다. 갈고리 끝은 계속 사거리 끝점 안쪽이며 피해 판정은 늘리지 않는다.
