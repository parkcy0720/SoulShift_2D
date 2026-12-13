# 보스 등장 FX

모든 시트는 **1행**, 왼쪽부터 순서대로 잘랐습니다. 피벗(스프라이트 배치 기준점)은 모두 중앙 (0.5, 0.5)입니다. 방향 구분은 없습니다.

Unity 설정: Sprite (Multiple), 32 Pixels Per Unit(32px = 월드 1유닛), Point(픽셀 경계를 선명하게 유지), 무압축, Mipmap Off, Wrap Clamp, Full Rect. 배경과 픽셀 경계의 알파는 0 또는 255만 사용합니다. 끝 장면은 실루엣 면적과 밝기를 줄여 표현합니다.

| 파일 | 셀 (px) | 열×행 | FPS | 재생 |
|---|---:|---:|---:|---|
| BossEntrance_Shockwave_v1.png | 256×256 | 8×1 | 20 | 1회 |
| BossEntrance_Dust_v1.png | 256×256 | 8×1 | 16 | 1회 |

카메라 선이동과 몸체·포탈 표시 후 착지 구간에서 발밑에 함께 1회 재생합니다. 링 최대 지름은 224px(7유닛)이고 원형입니다. 2026-11-22 승인 수정: 먼지는 밝은 회갈색 가장자리와 짙은 내부의 6색 픽셀 덩어리로, 발밑에서 바깥으로 퍼지고 중심이 비워진 뒤 작은 조각으로 소멸합니다. 보스 몸통을 가리지 않도록 낮은 지면 형태를 유지합니다.

파일 이름·2048×256 PNG·256×256 셀 8개·16FPS·32 PPU·Point 및 기존 `.meta`의 GUID·internalID·슬라이스를 유지했습니다. 내장 ImageGen의 4×4 원본 중 첫 8칸을 공통 배율로 Nearest 변환·6색 제한·0/255 알파·1행 재배치했습니다. 프레임별 크롭·재중앙 정렬은 하지 않습니다.

수정 프롬프트 요약: transparent pixel-art boss landing dust only, eight sequential fixed-anchor cells, six warm gray/taupe solid colors; compact ground impact → six to eight chunky outward puffs with pale rims → low broken ring with empty center → sparse dark grains; no body, portal, shockwave, ground, text, gradients or soft smoke. Keep the original 256px cell and 16FPS contract.

Resources 경로는 확장자 없는 파일명입니다. 스프라이트 이름의 끝 번호(00부터)가 왼쪽 열 순서와 같습니다. 실제 게임의 이벤트 연결은 별도 작업입니다.

## 제작 프롬프트

내장 ImageGen으로 원본을 제작했습니다. 투명 경계 정리, 팔레트 제한, 픽셀 정렬 후 Unity용 1행 시트로 다시 배열했습니다.

### BossEntrance_Shockwave_v1

> Use case: stylized-concept. Production pixel-art VFX for SoulShift 32 PPU dark fantasy top-down 2D game. Actual transparent background alpha, no checkerboard, no ground, no text or guides, no antialiasing gradients or soft glow. Deliberate chunky hard-edged pixel clusters. Output a square canvas contact sheet; use the exact grid below even though the delivered Unity sheet will be repacked into one horizontal row. Each frame has its own cell and no overlap; frames sit centered precisely in cells with safe margins. Keep size progression clear at 640x360 game view.
> 3 by 3 grid, row-major. Exactly 8 frames, leave bottom right blank. Boss arrival circular ground shockwave. The first frame is a small white jagged core flash; frames 2 to 8 expand in perfectly concentric circular shape at approx 28%, 42%, 53%, 64%, 73%, 82%, 87.5% cell width. Ring thins and darkens each time; last ring nearly gone, sparse but visible. Dark violet outer edge, violet, cool lavender and white glints no red, max 6 colors. Pixel chipped lightning ring but contiguous clear wide silhouette, pure top-down circle, no elliptic perspective.

### BossEntrance_Dust_v1

> Use case: stylized-concept. Production pixel-art VFX for SoulShift 32 PPU dark fantasy top-down 2D game. Actual transparent background alpha, no checkerboard, no ground, no text or guides, no antialiasing gradients or soft glow. Deliberate chunky hard-edged pixel clusters. Output a square canvas contact sheet; use the exact grid below even though the delivered Unity sheet will be repacked into one horizontal row. Each frame has its own cell and no overlap; frames sit centered precisely in cells with safe margins. Keep size progression clear at 640x360 game view.
> 3 by 3 grid, row-major. 8 frames, leave bottom right blank. Heavy boss landing dust burst, starts tight centered plum of gray-brown dust then 8 to 12 chunky scalloped puffs spread outward in a radially balanced circle and drift slightly upwards. Growth/expansion then thinning, last frame almost gone but with a few wisps. Low contrast warm gray-brown, taupe and muted khaki, 5 colors maximum. Spaced large blobs, avoid lone 1px marks. Closely maintain continuity from frame to frame.
