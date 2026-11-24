# 보스 환경 공격 v2 — 2026-11-23 사용자 승인

화로 불꽃·감시 광선·영혼 균열의 실제 발동 연출과 전용 예고/실행음을 연결했다. PNG 경로·크기·프레임 수·기존 meta/GUID/internalID는 유지한다. 32 PPU(32픽셀=1유닛)·Point 필터·이진 알파, 각 재제작 시트8색 이내. 기존 양 끝 조각 PNG2개는 그대로 사용한다.

| 파일 | 시트/셀 | 프레임·재생 | 변경 |
| --- | --- | --- | --- |
| FurnaceFlame_v1.png | 1024×128 /128×128 | 8장·16FPS·0.5초1회 | 발동 첫 프레임 금빛 섬광, 굵은 불꽃과 잔불, 상단 여백 확보 |
| WatchBeamTile_v1.png | 256×288 /256×48 | 6장·20FPS·0.3초1회 | 첫 프레임 전폭 섬광, 큰 눈 문양·보라 몸통, 가로 반복 |
| WatchBeamCapLeft/Right_v1.png | 각48×48 | 각1장 | 원본 유지, 판정 길이 안쪽 배치 |
| SoulRift_v1.png | 288×320 /48×320 | 6장·16FPS·0.375초1회 | 청백색 틈·어두운 지면 파편·보라 가장자리, 가장 밝은 전체 길이 프레임부터 재생 |

기존에는 PNG만 있었으므로 위 FPS/시간은 이번 최초 연결의 시험값이며 BossHazardVfxLibrary에서 조정한다. 프레임 수나 기존 재생 시간을 바꾼 것이 아니다. 피해는 기존대로 예고 종료 때1회이며, 이후 불꽃/잔불은 추가 피해가 없는 후속 표시다. 첫 프레임부터 실제 판정이 일어난 범위를 보여주고 원형 테두리는0.13초 안에 사라진다.

## 범위·기준점

- BossHazard_Mid1.asset: 원래radius1.5 × 새 Art Range Scale1.3333334 = 실제반경2(지름4).
- BossHazard_Final.asset: 원래length10 × Art Range Scale1.3 = 길이13, 폭1.5 유지.
- 감시 광선은 길이24·폭1.5 유지. 맵이 좁으면 기존 BossHazardMath의 경계 제한을 그대로 따른다.
- 새배율은 화로반경/균열길이에만 적용되며 새 미지정 설정은1배다. 예고와 판정이 같은 Settings getter를 읽는다. 피해량·주기3초·수량·예고시간은 변경하지 않았다.
- 화로는 셀 전체를 지름에 맞추고, 발동 순간 금빛 테두리의 외곽이 정확히 판정 반경이다. 영혼 균열은 기존 하단중앙 피벗을 유지하고 Shape.Center에서 길이절반 뒤를 시작점으로 사용한다.
- 광선은 Tiled(같은 그림을 반복하는 방식)로 배치하고 매 프레임 size를 다시 적용해 길이가 타일1칸으로 줄지 않게 했다. 끝 조각은 판정 길이 안쪽에 들어간다.

## 연결·설정

공용 Scene/Prefab 변경 없이 BossEnvironmentHazardDirector.Awake가 A의 BossHazardFeedback을1개 붙인다. B의 HazardTelegraphed/HazardResolved/HazardsCleared 이벤트로 예고음/실행음·그림/정리를 분리한다. 적중 여부와 관계없이 표시하고, 게임오버 뒤에는 새 표시를 만들지 않는다. 보스처치·재시작·비활성에서 FX와 해당 소리 정리, 일시정지에서 프레임 정지.

Resources/BossHazardVfxLibrary.asset은 기존 스프라이트의 GUID/internalID를 직접 참조한다. 기존 PNG를 Resources로 이동하거나 이름으로 다시 자르지 않았다. 라이브러리 재생성이 필요하면 점검 복사본에서 SOUL SHIFT > Art > Build Boss Hazard VFX Library 메뉴를 사용한다. 빌더는 PNG import설정·Scene·Prefab을 수정하지 않는다.

Inspector: 기본 반경/길이를 보존하려면 두 BossHazardSettings 에셋의 Art Range Scale을 조정한다. 재생FPS는 Resources/BossHazardVfxLibrary, 음량은 런타임에 자동 부착되는 BossHazardFeedback의 Warning Gain/Impact Gain(시험값0.5/0.7)에 분리되어 있다.

## v2 생성·내보내기 기록

내장 image_gen으로 제작. 핵심 지시: SoulShift dark-fantasy 16-bit chunky pixel art, true transparency, fixed centers, no text/background/blur, maximum8flat colors, full-range impact on first frame.

- 화로:4×2격자. 석재/용암 바닥을 그리지 않도록 수정하고 섬광→실제 불꽃→고립된 잿불 순서로 제작. 모든 프레임에 같은 배율/중심, 최근접 축소·불투명도230임계값·8색 팔레트 적용.
- 광선: 실제 알파 경계에서6행을 추출·중심 정렬. 생성본 내부 반복 구간x244..938을 잘라256×48로 정리, 좌우 반복 경계 차이를 최소화했다. 한 칸 전체를 매번늘리는 대신 반복표시.
- 균열:6개 논리셀을48×320에 맞추고 하단 기준점을 유지. 생성 프레임 순서를4→3→5→2→1→6으로 재배치해 피해가 생기는 첫 프레임이 가장 강하며 이후 좁아지게 했다.

B 확인 필요: 문서는 화로4곳/광선5줄/균열3갈래지만 현재 Begin은 매주기1범위를 만든다. maxConcurrent는 생성 개수가 아니라 동시에 남는 예고의 상한이다. 예고가 생성 순간 고정되는 것과 최신 문서의 보스 추적 예고 규칙 차이도 그대로 보고한다. 이번 아트/음원 작업에서 패턴 수량·추적 정책을 임의 변경하지 않았다.

---

## 아래는 v1 제작 이력 (미연결 설명은 당시 상태)
# 보스 환경 공격 피해 연출 v1

Codex 내장 ImageGen으로 원본 세 장을 생성했다. 실제 프레임 경계를 확인한 뒤 픽셀을 보간하지 않는 최근접 방식으로 규격에 맞춰 재배치했다. 투명 채널은 0 또는 255로 정리했다.

| 에셋 | 시트 크기 | 프레임 크기·순서 | 기준점 |
| --- | --- | --- | --- |
| `FurnaceFlame_v1.png` | 1024 × 128 | 128 × 128, 왼쪽 → 오른쪽 8장 | 원형 바닥 중심 |
| `WatchBeamTile_v1.png` | 256 × 288 | 256 × 48, 위 → 아래 6장 | 중앙 |
| `WatchBeamCapLeft_v1.png`, `WatchBeamCapRight_v1.png` | 각 48 × 48 | 전개 상태용 양 끝 조각, 각 1장 | 중앙 |
| `SoulRift_v1.png` | 288 × 320 | 48 × 320, 왼쪽 → 오른쪽 6장 | 하단 중앙 |

Unity에서 PNG를 선택하면 Inspector에 Sprite (2D and UI), 32 PPU, Point (no filter), Compression None으로 설정되어 있다. Sprite Editor에서 위 프레임 순서와 기준점을 확인할 수 있다. 원형의 데미지 지름 3유닛은 96픽셀 바닥을 기준으로 한다(128픽셀 셀의 투명 여백은 제외). 광선은 몸체를 가로로 반복하고 끝 조각을 쓸 경우 전체 연출 길이가 판정을 넘지 않도록 몸체 길이 안에 배치한다. 균열은 한 갈래 전체 길이가 10유닛인 스프라이트로, 하단을 시작점에 놓고 +Y 축이 판정 방향을 향하게 회전한다.

B 연동: 예고 종료 시 나온 `BossHazardShape`로 재생 위치와 크기를 맞춘다. 보스 경로에는 `BossEnvironmentHazardDirector.HazardResolved` 이벤트가 있으며, 피해 적중 여부와 별개로 연출을 시작할 수 있다. PNG를 추가한 단계이므로 애니메이션 클립과 피해 연출 재생 연결은 아직 필요하다.

## 생성 프롬프트

### Furnace

Use case: stylized-concept. Production 2D game VFX sprite animation atlas for SOUL SHIFT, pixel-art forest survival game. Top-down three-quarter perspective except footprints are top-down accurate. Hand-placed pixel clusters, restrained 16-bit shading, sparse thin dark outlines. TRUE transparent alpha background (do not paint checkerboards). No antialiasing, interpolation look, blur, bloom, fog, smooth gradient, background, text, label, grid lines, characters, UI, or red warning zones. This is the bright ACTIVE DAMAGE animation after the warning. Bright cores and readable bodies under Unity cool global light RGB .6,.7,.82 intensity .6. Reuse art style and apparent pixel size across frames.
IRONCHAIN WARDEN furnace flame eruption, a circular ground fire with warm iron-gray soot ring, ochre rust sparks, orange flames and pale yellow center, tiny dark embers. Not lava and no explosion cloud. EXACTLY eight frames, arrange as 4 columns by 2 rows of equal square logical 128×128 pixels cells with their centers precisely on the grid. Use 2-by-4 packing simply as source for extraction to one horizontal row. Keep distinct transparent gutters on all sides of every cell; the peak 96×96 logical pixel circular fire footprint is centered in its cell. All frames share exact origin and round ground footprint, never an ellipse. Read left to right row 1: (1) small ember ring ignites, (2) flames rise, (3) full disc of fire, (4) peak with tall flame tongues. Row 2: (5) peak hold slight flicker, (6) flames shrink, (7) embers and soot ring, (8) faint round scorch mark broken into crisp dark patches. Flat overhead, readable orange fire, enough pixels to convey flame texture. Draw all eight distinct frames in the exact grid, no other graphics.

### Beam

Use case: stylized-concept. Production 2D game VFX sprite animation atlas for SOUL SHIFT, pixel-art forest survival game. Top-down three-quarter perspective except footprints are top-down accurate. Hand-placed pixel clusters, restrained 16-bit shading, sparse thin dark outlines. TRUE transparent alpha background (do not paint checkerboards). No antialiasing, interpolation look, blur, bloom, fog, smooth gradient, background, text, label, grid lines, characters, UI, or red warning zones. This is the bright ACTIVE DAMAGE animation after the warning. Bright cores and readable bodies under Unity cool global light RGB .6,.7,.82 intensity .6. Reuse art style and apparent pixel size across frames.
SOUL INSPECTOR watching beam, horizontal violet-magenta energy hugging the ground, bright sharp white-lavender core line, violet body, tiny floating eye-rune sparks near the edges, no halo. Produce EXACTLY SIX distinct continuous horizontal beams stacked as six evenly spaced rows, all aligned left and right. Each row is a source strip for a seamless tile 256×48 logical pixels; the interior of each strip must run across the full width, without fades or interruptions, and the horizontal core should be exactly level, so an interior crop can repeat seamlessly. Order from top: 1 hair-thin bright line, 2 wider with violet body, 3 full height with eye sparks, 4 full height with pulse variation, 5 full height with shifted pulse, 6 thin vanishing strand. Separate each with clean transparent gutters. Below the six rows, place exactly two ISOLATED horizontal rounded pixel end cap sprites side-by-side with large transparent margins, left one rounded on the left with flat open right edge, right one rounded on the right with flat open left edge, 48×48 logical px each. They match the beam core height, colors and body. Do not round the horizontal beam tiles themselves. No borders, extra rows, labels or checkerboard.

### Rift

Use case: stylized-concept. Production 2D game VFX sprite animation atlas for SOUL SHIFT, pixel-art forest survival game. Top-down three-quarter perspective except footprints are top-down accurate. Hand-placed pixel clusters, restrained 16-bit shading, sparse thin dark outlines. TRUE transparent alpha background (do not paint checkerboards). No antialiasing, interpolation look, blur, bloom, fog, smooth gradient, background, text, label, grid lines, characters, UI, or red warning zones. This is the bright ACTIVE DAMAGE animation after the warning. Bright cores and readable bodies under Unity cool global light RGB .6,.7,.82 intensity .6. Reuse art style and apparent pixel size across frames.
SOUL HUNTER soul rift, a jagged ground fissure tearing outward from the BOTTOM (boss origin) toward the TOP (+Y). Pale cyan glowing interior, lavender core, dark umber fissure edges, scattered ash-sage and pale slate debris, a few wisps of pale soul light. Ground crack, not ice or lightning. EXACTLY six frames in one row side by side, six equal narrow cells, each 48×320 logical px, total logical atlas 288×320 near square. Every frame shows one long, slender, mostly vertical fissure centered within its own cell and nearly full height at all stages; widest and brightest near bottom, tapers to a narrow tip at the top, stays within its cell. Bottom and top align across six cells, center x is fixed. Leave clear transparent vertical gutters between columns; no painting outside the cells. Left to right: 1 hairline dark crack, 2 spreading with dim cyan, 3 fully open bright cyan jagged trench, 4 peak hold with rising soul wisps, 5 wisps fade and slit narrows, 6 closes into faint dark jagged scar. No forks outside the narrow column or fans; one branch per frame.

