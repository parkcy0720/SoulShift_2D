# 보스 등장·처치 연출 에셋 제작 프롬프트 (2026-11-18, A)

> 대상 작업: 등장 충격파 링·먼지(#4), 일반 적 처치 파편·보스 처치 폭발(#9).
> **파일 이름·시트 규격은 코드가 이름으로 불러오므로 그대로 지켜 주세요.** 규격이 다르면 코드 연결 전에 먼저 알려 주세요.

## 0. 작업 위치 (꼭 읽기)

- **현재 브랜치에서 작업할 수 없으면 반드시 git worktree에서 작업하세요.** 다른 세션이 쓰는 중이거나, Unity 에디터가 그 프로젝트를 열고 있어 파일이 잠기거나, 미커밋 변경이 섞여 있을 때가 해당합니다.

```powershell
cd C:\Unity\SoulShift_2D
git fetch origin
git worktree add ..\SoulShift_wt_art -b art/boss-feel-fx origin/develop
cd ..\SoulShift_wt_art
```

- 에셋은 이 worktree의 `Assets/_Project/Art/...` 아래에 만들고, 이 브랜치로 PR을 올립니다. 병합은 팀원이 합니다.
- 같은 프로젝트 폴더를 Unity 에디터가 열고 있으면 배치 실행이 막힙니다(`another Unity instance`). 에디터로 열 때는 worktree 폴더를 별도 프로젝트로 추가하세요.
- 새 폴더를 만들면 `.meta`의 GUID가 다른 폴더와 겹치지 않게 하세요(복사해서 만들면 같은 GUID가 생깁니다. 과거에 SkillVfx 폴더 8개가 이 문제를 겪었습니다).
- 다른 사람의 소유 파일(`Prefabs/Bosses/*`, `Scripts/Bosses*`, `Scripts/Core/*`)은 수정하지 않습니다. 에셋 PNG와 새 폴더만 추가합니다. 프리팹·코드 연결은 별도 작업(A, 코드)에서 합니다.

## 1. 공통 규격 (프로젝트 기준)

- **PPU 32, Filter Mode Point(no filter), 압축 없음, Mipmap Off, Wrap Clamp, Mesh Type Full Rect.**
- 안티앨리어싱·그라데이션 번짐 없이 **픽셀 아트**. 배경은 완전 투명(알파 0).
- 한 줄(1행)짜리 시트: 프레임을 **왼쪽에서 오른쪽** 순서로 가로로 나열. 셀 크기는 정사각형.
- 이펙트는 모두 **방향 없음(방사형 대칭)**이라 8방향 시트가 필요 없습니다.
- 스타일 기준: 기존 `Assets/_Project/Art/Characters/Generated/FinalBossPatterns_v1/Sheets/hunter_shockwave_fx.png`(충격파)와 `BossCompletion_v1/Sheets/heavy_footstep_dust.png`(먼지)의 선 굵기·색 수·명암 단계를 따라 주세요. 새 색 팔레트를 임의로 늘리지 않습니다(이펙트당 5~7색).
- 화면은 640×360 기준이라 **작아져도 읽히는 큰 덩어리** 중심으로, 1~2픽셀짜리 잔 점은 피합니다.
- 완료 시 각 폴더에 `README.md`(셀 크기·프레임 수·FPS·피벗·재생 방식)를 남깁니다. `FinalBossPatterns_v1/README.md` 형식을 참고하세요.

## 2. 만들 에셋

### 2-1. 보스 등장 충격파 링 — `BossEntrance_Shockwave_v1.png`

- 저장: `Assets/_Project/Art/BossSkillVfx/BossEntrance/Resources/BossEntrance_Shockwave_v1.png`
- 셀 **256×256**, **8프레임 × 1행**(2048×256), **20 FPS, 1회 재생**, 피벗 **중앙(0.5, 0.5)**
- 내용: 보스가 나타나는 **발 아래 바닥**에서 퍼져 나가는 충격파 링. 프레임 0은 작고 밝은 중심 섬광, 프레임 1~6은 링이 점점 커지며 얇아지고 어두워짐, 프레임 7은 거의 투명한 끝 링.
- 링의 **최대 보이는 지름 약 224px(= 7유닛)**, 셀 가장자리에 닿지 않게 여백을 둡니다.
- 바닥에 놓이는 납작한 느낌(위에서 약간 내려다본 타원)이 아니라 **정원**으로 그립니다(코드에서 필요하면 세로로 눌러 씁니다).
- 색: 보스 등장 분위기(어두운 보라/흰색 섬광). 위험 영역(붉은색 예고선)과 헷갈리지 않게 **붉은색은 쓰지 않습니다.**

**프롬프트(이미지 생성용)**
```
Pixel art VFX sprite sheet, 8 frames in a single horizontal row, each frame 256x256 px, transparent background,
a ground shockwave ring expanding outward from the center for a boss arrival: frame 1 a small bright white
core flash, frames 2-7 a thick ring growing wider and thinner and darker each frame (dark violet with white
highlights), frame 8 a faint almost transparent thin ring. Perfect top-down circle, radially symmetric,
no red color, hard pixel edges, no anti-aliasing, no gradients, 6 colors maximum, max visible ring diameter
224 px, centered, consistent frame-to-frame size progression. Style: 32 PPU dark fantasy 2D action game.
```

### 2-2. 보스 등장 먼지 — `BossEntrance_Dust_v1.png`

- 저장: `Assets/_Project/Art/BossSkillVfx/BossEntrance/Resources/BossEntrance_Dust_v1.png`
- 셀 **256×256**, **8프레임 × 1행**, **16 FPS, 1회 재생**, 피벗 **중앙(0.5, 0.5)**
- 내용: 충격파와 같은 위치에서 **바깥쪽으로 밀려나며 흩어지는 먼지 덩어리**(둥근 덩어리 8~12개가 퍼졌다가 위로 살짝 올라가며 옅어짐). 충격파 링 **위에 겹쳐 그려도 읽히도록** 링보다 낮은 대비의 회갈색.
- 프레임 0은 중앙에 모인 작은 먼지, 마지막 프레임은 거의 사라진 옅은 점들.

**프롬프트**
```
Pixel art VFX sprite sheet, 8 frames in a single horizontal row, each frame 256x256 px, transparent background,
a dust burst for a heavy boss landing: frame 1 a small clump of dust at the center, frames 2-6 round dust puffs
(8-12 chunky blobs) pushed outward in all directions and rising slightly, frames 7-8 fading into sparse faint
specks. Gray-brown palette with 2 lighter highlight tones, lower contrast than a shockwave ring so it can be
layered on top of one. Hard pixel edges, no anti-aliasing, 5 colors maximum, radially symmetric, centered,
32 PPU dark fantasy 2D action game style.
```

### 2-3. 일반 적 처치 파편 — `EnemyDeath_Debris_v1.png`

- 저장: `Assets/_Project/Art/Effects/EnemyDeath/Resources/EnemyDeath_Debris_v1.png`
- 셀 **16×16**, **4종 × 1행**(64×16), 애니메이션 없음(코드가 회전·이동시킴), 피벗 중앙
- 내용: 적이 죽을 때 튀는 **작은 조각 4종**(뾰족한 조각, 둥근 조각, 가는 막대, 삼각형). 위에서 보는 어두운 회색~보라 + 가장자리 밝은 하이라이트 1색. 적 종류별 색은 코드가 입히므로 **거의 흑백(명도만)** 으로 만들어 주세요.

**프롬프트**
```
Pixel art sprite sheet, 4 tiny debris fragments in a single horizontal row, each 16x16 px, transparent background:
a sharp shard, a rounded chunk, a thin stick, a triangle. Grayscale only (3 value steps plus a single bright rim
highlight pixel) so the game can tint them per enemy type. Hard pixel edges, no anti-aliasing, centered in each
cell, 32 PPU dark fantasy 2D action game style.
```

### 2-4. 일반 적 처치 연기 — `EnemyDeath_Puff_v1.png`

- 저장: `Assets/_Project/Art/Effects/EnemyDeath/Resources/EnemyDeath_Puff_v1.png`
- 셀 **64×64**(잡몹 캔버스와 같음), **6프레임 × 1행**(384×64), **20 FPS, 1회 재생**, 피벗 중앙
- 내용: 적이 사라지는 자리에서 **둥글게 퍼졌다 흩어지는 연기/영혼 기운**. 프레임 0은 밝은 중심 섬광, 1~4는 퍼지며 옅어짐, 5는 거의 투명. 흑백 명도 위주(색은 코드가 입힘).

**프롬프트**
```
Pixel art VFX sprite sheet, 6 frames in a single horizontal row, each frame 64x64 px, transparent background,
a small enemy-death puff: frame 1 a bright white core flash, frames 2-5 a round puff of smoke / spirit energy
expanding outward and thinning, frame 6 almost transparent. Grayscale with 4 value steps so it can be tinted
in game. Hard pixel edges, no anti-aliasing, centered, radially symmetric, 32 PPU dark fantasy 2D action game style.
```

### 2-5. 보스 처치 폭발 — `BossDefeat_Burst_v1.png`

- 저장: `Assets/_Project/Art/BossSkillVfx/BossDefeat/Resources/BossDefeat_Burst_v1.png`
- 셀 **256×256**, **10프레임 × 1행**(2560×256), **16 FPS, 1회 재생**, 피벗 중앙
- 내용: 보스가 쓰러지는 순간의 **큰 폭발 + 영혼 기운 상승**. 프레임 0~1은 흰 섬광이 화면을 가득 채움(셀의 80%), 2~5는 둥근 충격 링과 파편이 바깥으로, 6~9는 영혼 기운이 위로 올라가며 사라짐. 슬로모션(0.3~0.5초)과 같이 재생되므로 **프레임 사이 변화가 부드럽게** 읽혀야 합니다.
- 색: 흰색·연보라·청록(영혼 계열). 붉은색 금지.
- **눈부심 주의:** 흰색 전체 채움은 프레임 0~1 두 장까지만, 나머지는 면적을 줄입니다(광과민 안전 기준).

**프롬프트**
```
Pixel art VFX sprite sheet, 10 frames in a single horizontal row, each frame 256x256 px, transparent background,
a boss defeat explosion with rising spirit energy: frames 1-2 a big white flash filling about 80% of the cell,
frames 3-6 a round shockwave ring and debris chunks flying outward, frames 7-10 pale violet and teal spirit wisps
rising upward and fading. No red color, hard pixel edges, no anti-aliasing, 7 colors maximum, centered,
smooth frame-to-frame progression because it plays in slow motion, 32 PPU dark fantasy 2D action game style.
```

## 3. 제작 후 확인할 것

1. 각 PNG의 임포트 설정이 §1과 같은지(Point, 무압축, PPU 32, Full Rect).
2. 시트 크기가 `셀 × 프레임 수`와 정확히 맞는지(예: 2-1은 2048×256).
3. 투명 배경에 반투명 가장자리 픽셀(안티앨리어싱)이 없는지.
4. Unity 에디터 Game 뷰 640×360에서 실제 크기로 봤을 때 읽히는지.
5. `.meta` GUID가 다른 에셋과 겹치지 않는지.
6. PR 본문에 파일 목록과 위 확인 결과, 직접 못 본 항목(NOT_RUN)을 적습니다.

## 4. 코드 연결 계획 (A, 에셋 완료 후)

| 에셋 | 연결 지점 | 비고 |
| --- | --- | --- |
| `BossEntrance_Shockwave_v1`, `BossEntrance_Dust_v1` | `BossArrivalSequence`의 보스 생성 순간(카메라 초점 PR #533과 같은 지점)에서 `BossSpriteFx`로 재생 | 파일 이름으로 `Resources.Load`. 없으면 연출 없이 동작 |
| `EnemyDeath_Debris_v1`, `EnemyDeath_Puff_v1` | `CombatImpactFeedback`의 처치(`lethal`) 연출 | 기존 파편(`SpawnBurst`)을 이 그림으로 교체·강화 |
| `BossDefeat_Burst_v1` | `BossDirector.BossDefeated` 구독 + 보스 처치 슬로모션 | 슬로모션 0.3~0.5초는 `GameFlow` 히트스톱과 구분해 별도 처리 |
