# 보스 처치 FX

모든 시트는 **1행**, 왼쪽부터 순서대로 잘랐습니다. 피벗(스프라이트 배치 기준점)은 모두 중앙 (0.5, 0.5)입니다. 방향 구분은 없습니다.

Unity 설정: Sprite (Multiple), 32 Pixels Per Unit(32px = 월드 1유닛), Point(픽셀 경계를 선명하게 유지), 무압축, Mipmap Off, Wrap Clamp, Full Rect. 배경과 픽셀 경계의 알파는 0 또는 255만 사용합니다. 끝 장면은 실루엣 면적과 밝기를 줄여 표현합니다.

| 파일 | 셀 (px) | 열×행 | FPS | 재생 |
|---|---:|---:|---:|---|
| BossDefeat_Burst_v1.png | 256×256 | 10×1 | 16 | 1회 |

보스 사망 지점에서 1회 재생합니다. 2026-11-22 사용자 승인 수정안: 짧고 강한 타격 → 중심이 열린 충격 링 → 파편·영혼 소멸 순서입니다. 파일 이름의 v1은 기존 연결을 보존하기 위해 유지했습니다.

| 프레임 | 표현 |
| --- | --- |
| 00~01 | 기존보다 압축한 백색 섬광, 보라·청록 파편. 두 번째 장에서 백색 면적 감소 |
| 02~04 | 백색 중심을 없애고 중심 64×64px를 완전히 비운 충격 링이 확산·분해 |
| 05~07 | 끊어진 외곽 파편과 가는 영혼 기운이 위로 사라짐 |
| 08~09 | 작은 청록·보라 잔여 조각만 남기고 소멸 |

PNG 전체 2560×256px, 256×256px 셀 10개, 중앙 피벗, 16FPS(0.625초), 32 PPU, Point와 기존 `.meta`의 GUID·internalID·슬라이스를 유지했습니다. 게임 코드·공용 Scene·Prefab·사운드·피해 판정은 변경하지 않았습니다. 세 보스가 함께 사용하는 공통 처치 폭발입니다.

제작은 내장 ImageGen으로 했습니다. 생성 원본의 4×4 격자 중 첫 10칸을 같은 기준으로 읽고, 각 칸을 Nearest 방식으로 128→256px 변환한 뒤 1행으로 내보냈습니다. 최종 팔레트는 8색, 알파는 0/255이며 백색은 첫 두 장에만 사용했습니다. 프레임마다 개별 자동 크롭·중심 이동을 하지 않습니다.

Resources 경로는 확장자 없는 파일명입니다. 스프라이트 이름의 끝 번호(00부터)가 왼쪽 열 순서와 같습니다. 현재 게임은 `BossFeelFx`가 `BossDirector.BossKilled`를 받아 이 시트를 재생합니다. 이번 교체에서는 이 연결을 변경하지 않았습니다.

## 수정 제작 프롬프트 요약 (2026-11-22)

> Production pixel-art boss defeat VFX for SoulShift, dark fantasy, 32 PPU. Transparent 4×4 grid, first ten cells in row-major order, six unused cells empty. Same center anchor and uniform cell scale. Frames 0–1: compact strong ivory-white impact and violet/mint radial shards, white area contracting. Frames 2–4: expanding broken circular annulus with an empty transparent center and outward fragments. Frames 5–7: ring fragments fade while three narrow mint/violet soul wisps rise. Frames 8–9: sparse small dim remnants. Eight solid colors, chunky pixel clusters, binary alpha; no characters, ground, text, grids, gradients or soft glow. Export ten 256×256 cells as one 2560×256 row; preserve original Unity metadata and 16FPS playback.

## 최초 제작 프롬프트 (수정 전 이력)

내장 ImageGen으로 원본을 제작했습니다. 투명 경계 정리, 팔레트 제한, 픽셀 정렬 후 Unity용 1행 시트로 다시 배열했습니다.

### BossDefeat_Burst_v1

> Use case: stylized-concept. Production pixel-art VFX for SoulShift 32 PPU dark fantasy top-down 2D game. Actual transparent background alpha, no checkerboard, no ground, no text or guides, no antialiasing gradients or soft glow. Deliberate chunky hard-edged pixel clusters. Output a square canvas contact sheet; use the exact grid below even though the delivered Unity sheet will be repacked into one horizontal row. Each frame has its own cell and no overlap; frames sit centered precisely in cells with safe margins. Keep size progression clear at 640x360 game view.
> 4 columns by 3 rows, row-major. Exactly 10 frames, last two cells empty. Boss defeat spirit explosion: frame 1 spiky large white flash about 80% of cell width; frame 2 expands to fullest white impact flash about 80% with pale violet border; frame 3 transition to an open round lavender/teal impact ring; frames 4-6 ring and chunky shards fly outward and go hollow; frames 7-10 pale violet and teal wisps rise gradually and disappear into a few faint ascending fragments. Same center, motion continuity, width under 89% of cell. Whites only intense on first two frames, 7 colors maximum, no red. Dark fantasy with jagged silhouettes and saturated muted teal.
