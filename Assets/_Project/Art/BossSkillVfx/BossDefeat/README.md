# 보스 처치 FX

모든 시트는 **1행**, 왼쪽부터 순서대로 잘랐습니다. 피벗(스프라이트 배치 기준점)은 모두 중앙 (0.5, 0.5)입니다. 방향 구분은 없습니다.

Unity 설정: Sprite (Multiple), 32 Pixels Per Unit(32px = 월드 1유닛), Point(픽셀 경계를 선명하게 유지), 무압축, Mipmap Off, Wrap Clamp, Full Rect. 배경과 픽셀 경계의 알파는 0 또는 255만 사용합니다. 끝 장면은 실루엣 면적과 밝기를 줄여 표현합니다.

| 파일 | 셀 (px) | 열×행 | FPS | 재생 |
|---|---:|---:|---:|---|
| BossDefeat_Burst_v1.png | 256×256 | 10×1 | 16 | 1회 |

보스 사망 지점에서 1회 재생합니다. 강한 백색 섬광은 0~1번 두 장에만 사용했습니다. 이후 충격 링과 파편이 퍼지고, 보라·청록색 영혼 기운이 위로 사라집니다.

Resources 경로는 확장자 없는 파일명입니다. 스프라이트 이름의 끝 번호(00부터)가 왼쪽 열 순서와 같습니다. 실제 게임의 이벤트 연결은 별도 작업입니다.

## 제작 프롬프트

내장 ImageGen으로 원본을 제작했습니다. 투명 경계 정리, 팔레트 제한, 픽셀 정렬 후 Unity용 1행 시트로 다시 배열했습니다.

### BossDefeat_Burst_v1

> Use case: stylized-concept. Production pixel-art VFX for SoulShift 32 PPU dark fantasy top-down 2D game. Actual transparent background alpha, no checkerboard, no ground, no text or guides, no antialiasing gradients or soft glow. Deliberate chunky hard-edged pixel clusters. Output a square canvas contact sheet; use the exact grid below even though the delivered Unity sheet will be repacked into one horizontal row. Each frame has its own cell and no overlap; frames sit centered precisely in cells with safe margins. Keep size progression clear at 640x360 game view.
> 4 columns by 3 rows, row-major. Exactly 10 frames, last two cells empty. Boss defeat spirit explosion: frame 1 spiky large white flash about 80% of cell width; frame 2 expands to fullest white impact flash about 80% with pale violet border; frame 3 transition to an open round lavender/teal impact ring; frames 4-6 ring and chunky shards fly outward and go hollow; frames 7-10 pale violet and teal wisps rise gradually and disappear into a few faint ascending fragments. Same center, motion continuity, width under 89% of cell. Whites only intense on first two frames, 7 colors maximum, no red. Dark fantasy with jagged silhouettes and saturated muted teal.
