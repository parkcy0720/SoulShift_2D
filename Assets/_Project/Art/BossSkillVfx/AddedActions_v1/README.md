# 신규 보스 행동 연출 v1

2026-11-24 점검 후 제작. 도약 착지(#554), 입력 반전(#555), 사냥꾼 맵 전환(#552)의 누락된 A 연출을 보완한다. 기존 보스 연출 PR #579는 작업 중 develop에 병합되어 최신 develop 위에 새 작업 커밋만 재정렬했다. 환경 공격 #598의 미병합 변경은 합치지 않았다.

| 새 이미지 | 규격 | 프레임·재생 | 연결 |
| --- | --- | --- | --- |
| LeapLandingImpact_v1 | 2048×256, 셀256 | 8·20FPS·1회 | 실제 착지 위치, 보이는 최대 지름=판정 반경×2 |
| InputReversalMark_v1 | 64×64 | 단일 | 바닥 예고 보조 화살표·발동 회전 화살표·플레이어 반전 상태 |
| HunterMapFlash_v1 | 1536×256, 셀256 | 6·20FPS·0.3초 | 전환 Flash 단계 |
| HunterMapFront_v1 | 256×256 | 단일 | 반전 발동 파동 (맵 전환은 기존 등장 포탈 재사용) |

공통: 32 PPU(32픽셀=월드 1유닛)·Point·2D 텍스처·Full Rect·무압축·밉맵 없음·중앙 pivot·투명/불투명 알파·프레임별 최대10색. 표시 최대 지름은 고정 투명 여백 12.5%를 제외한 범위에 맞춘다. .meta와 신규 internalID를 함께 관리하며 기존 에셋 GUID는 변경하지 않는다.

## 재사용과 범위

- 도약 시작 먼지: 기존 `BossEntrance_Dust_v1` 8프레임을 재사용한다. 공중에는 실제 몸체의 자식 그림만 실제 이동 진행도에 따라 띄우며 물리 루트·판정 위치는 바꾸지 않는다. 기존 `Map/Forest/Props/contact_shadow_small.png`를 지면 그림자로 참조만 한다. 제자리 도약이면 공중 높이를 유지한다.
- 맵 전환 낫 들기: 기존 `hunter_shockwave_8dir`의 각 방향 1~3번, 총24개 자세를 0.7초 Raise 단계에 사용한다. 보스 그림만 LateUpdate에서 덮어쓰고 종료 시 돌려준다. Animator·Prefab은 수정하지 않는다.
- 맵 교체는 D의 기존 Spread 시작 시점 그대로다. A는 기존 `hunter_entrance_fx` 12프레임으로 발밑 포탈을 열고, 등장 필드의 `BossFieldRim.mat`·픽셀 띠 질감으로 보라색 포탈 경계를 가속 확장한다. 테두리 폭 0.375유닛·텍스처 픽셀 크기는 반지름과 무관하게 유지한다. A는 포탈·섬광을 얹으며 타일을 순차 마스킹하는 새 맵 시스템이나 맵 소품을 만들지 않았다.
- #574 도약 기능은 아직 미병합이다. A 어댑터는 선택적인 공개 표시 계약(`LeapCount`, `LandCount`, `LandingPosition`, `LandingRadius`, `Step`, enum205)을 늦게 연결하므로 develop에서도 컴파일된다. B의 패턴 코드를 합치거나 복사하지 않았다. #574 병합/설치 후 기존 prefab에서 자동 연결된다.
- 점검에서 `Boss_Final.prefab`에 `BossInputReversalPattern`과 패턴 순서105 등록이 없는 것을 확인했다. B 소유 프리팹은 수정하지 않았다. 입력 반전은 현재 시험용 등록으로 검증했으며 B의 실제 등록 후 A 연출이 자동으로 연결된다.
- 입력 반전은 실제 ImpactCount가 바뀌는 발동에서 표시하고 빗나가도 바닥 파동을 재생한다. 실제 상태 표시는 PlayerInputReversal만 읽으므로 영혼·빙의·이탈 후에도 상태가 남은 동안 보인다. 기존 빨간 예고 원·반경·시점은 유지한다.
- 일반 일시정지에는 표시가 멈추고, MapChange 사유로 멈춘 동안 맵 연출만 D의 실제 경과 시간에 맞춰 진행한다. 종료·게임 오버·비활성화 시 생성 객체·보유 자세·전용 소리를 정리한다.

- 2026-11-24 사용자 결정: PR #606의 구 입력 반전 표시는 이 PR의 새 화살표로 대체한다. #606에서는 반전 표시 아트/애니메이션/표시 연결/표시 전용 시험만 제외하고 실제 PlayerInputReversal 기능과 공포·용암 등 다른 표시를 보존해야 한다. 타 작업 브랜치를 여기서 수정하지 않았다. 두 표시가 함께 병합되는 조합은 중복 표시 위험이 있으므로 #606 수정 후 통합 확인 필요.

## 설정과 연결

`Resources/BossAddedActionLibrary.asset`가 새 Sprite와 기존 자세/그림자를 직접 참조한다. Inspector의 markerSize/Height, leapLiftHeight, 효과음 gain, 포탈 색/폭/시작 반경/굴곡는 표시용 초기값이다. 실제 피해·반경·주기·3초 반전·0.7/0.3/1.5 전환 시간은 변경하지 않는다.

설치기는 Scene 로드와 보스 생성 때 필요한 A 컴포넌트를 붙인다. 공용 Scene/Prefab은 수정하지 않는다. D `HunterMapChangeController`에는 ActiveBoss/TransitionElapsed 읽기 속성 2개만 추가했다. B/C 보스·스킬·사운드 연결 코드는 수정하지 않았다. 최신 develop의 기존 오디오 시험을 그대로 사용하며 manifest와 기존 스택 2종 전체 경로를 대조한다.

신규 에셋 빌더: `Tools > SoulShift > Art > Build Added Boss Action Library`. 새 이미지 4개만 임포트하며 8방향 낫 자세는 참조만 한다. 기존 파일 교체 시 이름/크기/프레임/internalID를 유지해야 한다.

## 제작 기록

내장 image_gen으로 제작했고 Pillow는 셀 추출·공통 배율 내보내기·10색 양자화·이진 알파 정리에만 사용했다. 먼지/별도 반전 시트의 불량 출력은 폐기하고 기존 먼지와 화살표/링 조합을 사용했다. 최종 섬광은 수정 생성본의 셀 내부를 추출해 도표 테두리를 제외했다. 모든 원본 시안은 게임에서 참조하지 않는다.

### LeapLandingImpact

생성 원본: `exec-d61e00a5-5164-4b73-a6f6-1ba7b19e5080.png`

```text
Production game VFX asset for SoulShift_2D, matching crisp chunky limited-palette top-down dark fantasy pixel art. 8 sequential animation frames in EXACT 4 columns by 2 rows, row-major. A top-down heavy iron warden landing impact: first ivory-hot central strike with orange-gold fissures, then expanding LOW circular iron/stone fragment shock ring and chunky warm gray landing dust puffs; center becomes transparent and final frame sparse settling embers. Ground is transparent. No actual chain, no character. Every cell square and identical sized, aligned fixed center and common scale, exact grid, ample 10% transparent cell margin, no overlaps between cells. Animation must progress rather than repeat identical frames. Pixel clusters readable when reduced to 256x256 per frame at 32 PPU, max 10 colors, hard stepped edges, no blur/gradient/airbrush, no black background, no checkerboard. True transparent RGBA. No character, scenery, labels, numbers, grid borders or UI. Artwork only.
```

### InputReversalMark

생성 원본: `exec-4d8cbed8-489c-4072-a779-84f99e1c12a9.png`

```text
Production game VFX asset for SoulShift_2D, matching crisp chunky limited-palette top-down dark fantasy pixel art. ONE single isolated floating status indicator for inverted movement: TWO interlocking curved opposing arrows in a circular exchange, saturated magenta-purple with pale lavender-white center accents and dark purple outline. Clear unmistakable opposing arrows at tiny 64px. No letters, no eye, no skull. Square image with 10% clear transparent margin. Pixel clusters readable when reduced to 64x64 per frame at 32 PPU, max 10 colors, hard stepped edges, no blur/gradient/airbrush, no black background, no checkerboard. True transparent RGBA. No character, scenery, labels, numbers, grid borders or UI. Artwork only.
```

### HunterMapFlash

생성 원본: `exec-94dd2d46-aa87-4a7d-b77b-9e1124008fe3.png`

```text
Production game VFX asset for SoulShift_2D, matching crisp chunky limited-palette top-down dark fantasy pixel art. 6 sequential frames in EXACT 3 columns by 2 rows, row-major. Final soul hunter reality shift flash: jagged near-white cyan-violet four-direction starburst at center, curls into a hollow broken magical pressure ring with sharp rune sparks and spectral whispers, dispersing to tiny fragments. Exciting high contrast impact, not soft lens bloom. Transparent empty background. Every cell square and identical sized, aligned fixed center and common scale, exact grid, ample 10% transparent cell margin, no overlaps between cells. Animation must progress rather than repeat identical frames. Pixel clusters readable when reduced to 256x256 per frame at 32 PPU, max 10 colors, hard stepped edges, no blur/gradient/airbrush, no black background, no checkerboard. True transparent RGBA. No character, scenery, labels, numbers, grid borders or UI. Artwork only.
```

수정 프롬프트:

```text
Precisely edit this production sprite strip: REMOVE ALL haze, bloom, dark colored background, translucent fog and surrounding bands. Keep ONLY the central solid pixel-art cyan-white flash stars, violet sharp rune shards and small ghost silhouettes. EXACTLY SIX square frames in a SINGLE HORIZONTAL ROW, equal square cells and fixed centers, chronological original animation, ample transparent margin around every frame. TRUE TRANSPARENT background, absolutely no color in empty regions. ONLY hard fully opaque pixel clusters, no antialiasing, no soft glow of any kind, max six flat solid colors, no gradients. Clearly separate six cells. Final each cell 256px. Strong pale highlights and dark thin outlines. The current fog is a defect and must disappear completely.
```

### HunterMapFront

생성 원본: `exec-1aa8b1a3-f9ff-425a-9b83-d385520cde05.png`

```text
Production game VFX asset for SoulShift_2D, matching crisp chunky limited-palette top-down dark fantasy pixel art. ONE single isolated perfectly circular hollow reality-transition wavefront viewed directly top-down. Thick broken ivory-white and pale cool gray rim, sparse sharp magical rune notches and tiny outward shards. 12 separated arc segments form a full precise circle with very large EMPTY transparent center. Neutral pale coloring designed for runtime tint by lava orange, steel blue-gray, grave violet, ruins cyan-blue. NOT an ellipse, no filled disk, no ground. Square image with 10% clear transparent margin. Pixel clusters readable when reduced to 256x256 per frame at 32 PPU, max 10 colors, hard stepped edges, no blur/gradient/airbrush, no black background, no checkerboard. True transparent RGBA. No character, scenery, labels, numbers, grid borders or UI. Artwork only.
```
