# 일반 적 처치 FX

모든 시트는 **1행**, 왼쪽부터 순서대로 잘랐습니다. 피벗(스프라이트 배치 기준점)은 모두 중앙 (0.5, 0.5)입니다. 방향 구분은 없습니다.

Unity 설정: Sprite (Multiple), 32 Pixels Per Unit(32px = 월드 1유닛), Point(픽셀 경계를 선명하게 유지), 무압축, Mipmap Off, Wrap Clamp, Full Rect. 배경과 픽셀 경계의 알파는 0 또는 255만 사용합니다. 끝 장면은 실루엣 면적과 밝기를 줄여 표현합니다.

| 파일 | 셀 (px) | 열×행 | FPS | 재생 |
|---|---:|---:|---:|---|
| EnemyDeath_Debris_v1.png | 16×16 | 4×1 | — | 파편 4종 / 프레임 재생 없음 |
| EnemyDeath_Puff_v1.png | 64×64 | 6×1 | 20 | 1회 |

파편 네 종류는 개별 이미지를 골라 코드로 이동·회전합니다. 연기는 적이 사라지는 위치에서 한 번 재생합니다. 둘 다 회색 명도로 제작해 코드에서 색을 입힐 수 있습니다.

Resources 경로는 확장자 없는 파일명입니다. 스프라이트 이름의 끝 번호(00부터)가 왼쪽 열 순서와 같습니다. 실제 게임의 이벤트 연결은 별도 작업입니다.

## 제작 프롬프트

내장 ImageGen으로 원본을 제작했습니다. 투명 경계 정리, 팔레트 제한, 픽셀 정렬 후 Unity용 1행 시트로 다시 배열했습니다.

### EnemyDeath_Debris_v1

> Use case: stylized-concept. Production pixel-art VFX for SoulShift 32 PPU dark fantasy top-down 2D game. Actual transparent background alpha, no checkerboard, no ground, no text or guides, no antialiasing gradients or soft glow. Deliberate chunky hard-edged pixel clusters. Output a square canvas contact sheet; use the exact grid below even though the delivered Unity sheet will be repacked into one horizontal row. Each frame has its own cell and no overlap; frames sit centered precisely in cells with safe margins. Keep size progression clear at 640x360 game view.
> 2 by 2 grid, row-major. Exactly 4 separate neutral grayscale tiny RPG enemy death debris sprites intended to downsample to 16x16 each, occupying about 65% of each cell. Top left: sharp asymmetrical broken shard, top right: rounded jagged chunk, bottom left: narrow diagonal broken sliver, bottom right: solid angular triangular fragment. Four monochrome tones with single bright rim accent and dark shadow. Each distinct legible silhouette; no white border. No extra pieces, no labeling.

### EnemyDeath_Puff_v1

> Use case: stylized-concept. Production pixel-art VFX for SoulShift 32 PPU dark fantasy top-down 2D game. Actual transparent background alpha, no checkerboard, no ground, no text or guides, no antialiasing gradients or soft glow. Deliberate chunky hard-edged pixel clusters. Output a square canvas contact sheet; use the exact grid below even though the delivered Unity sheet will be repacked into one horizontal row. Each frame has its own cell and no overlap; frames sit centered precisely in cells with safe margins. Keep size progression clear at 640x360 game view.
> 3 columns by 2 rows, row-major. Exactly 6 frames. Small enemy-death puff, intended to downsample to 64x64 per frame. Frame 1 compact bright white 4-point core flash, frame 2 opens into a short chunky rounded smoky bloom with bright middle, frames 3-5 expands into a broken round smoke ring of rounded puffs thinning and darkening, frame 6 only a few faint smoke chunks. Centered radially balanced. Neutral grayscale only, 4 value steps. No extra particles around the individual cloud. Clear evolution throughout.
