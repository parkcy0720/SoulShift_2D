# 엘리트 아트 인계 (#677 · #679 그림 부분)

- 기반: PR #724 `feat/677-elite` (작업 시작 시 미병합). 브랜치 `art/677-elite-fx`.
- B의 4종 적 프리팹·EnemiesIntegration, C 드롭·획득·코인 수, 공용 Scene/Prefab 변경 없음.
- AD4-01·AD4-03·22.5 AD-Q57 및 2026-12-04 정정: 엘리트는 시체 없이 즉시 사라짐. 소멸 그림만 0.4초 독립 재생.

## 에셋

| 용도 | 프로젝트 경로 | 설정 |
| --- | --- | --- |
| 외곽선 | `Assets/_Project/Art/Effects/Elite/Resources/EliteFx/EliteOutline.shader` 및 `.mat` | URP 2D, 알파 외부 1px 빨강(빙의 파란 외곽선과 같은 기본 두께). `_OutlinePixels` 1 또는 2 |
| 소멸 | `Assets/_Project/Art/Effects/Elite/Resources/EliteFx/EliteVanish.png` | 1024×128, 128×128 8프레임, 32 PPU, 20 FPS, 0.4초 1회 |
| 주머니 | `Assets/_Project/Art/Items/EliteCoinBag/EliteCoinBag.png` | 128×32, 32×32 4프레임, 32 PPU |
| 주머니 반짝임 | `Assets/_Project/Art/Items/EliteCoinBag/EliteCoinBag_Sparkle.anim` | 4 FPS, 1초 루프, 루트 SpriteRenderer의 m_Sprite만 변경 |

새 스프라이트: Point·압축 없음·Mipmap Off·Clamp·Full Rect·중앙 피벗·알파 0/255. PPU는 1유닛에 해당하는 픽셀 수이며 32px=1유닛이다. 주머니 권장 Transform Scale=(1,1,1), 캔버스 폭 1유닛(그림 실루엣은 여백을 제외하고 약 0.7유닛). 바닥 가독성을 더 키우려면 C가 1.2배까지 조정할 수 있다.

Sorting Layer는 그림의 겹침 순서다. 외곽선은 적 SpriteRenderer의 정렬·그림·애니메이션·색조를 유지한다. 몸과 같은 오브젝트의 EnemyAnimator2D로 대상을 골라 체력바·그림자·스킬 연출을 제외한다. 기존 4종의 Full Rect 시트 투명 여백 안에서 외부 알파를 1픽셀 확장하며, 현재 셀 바깥 샘플은 0으로 처리해 이웃 프레임이 번지지 않는다. 이 머티리얼은 회전/타이트 패킹 SpriteAtlas용이 아니다(현재 4종은 원본 시트 사용).

## 연결

`MobElite.SetOutline(true)`가 슬롯이 비어 있으면 Resources `EliteFx/EliteOutline`을 로드하고, false면 개체별 원래 머티리얼로 돌아간다. 임시 빨간 틴트는 제거했다. 머티리얼은 표시 설정, 셰이더는 알파 주변을 빨갛게 그리는 계산이다. Inspector에서 `Outline Pixels`를 1~2로 바꾸면 두께를 조정할 수 있다.

`MobElite.OnEliteDied`에서 같은 장면·사망 위치에 `BossSpriteFx`를 한 번 생성한다. 프레임은 20FPS, 실제 엘리트 몸의 월드 크기로 맞춘다. `Time.deltaTime`을 써 일시정지·슬로우를 따르고, `GameFlow.RunResetRequested`와 장면 종료에서 정리한다. `deathSound`는 빈 슬롯만 제공하며 무음이다. A의 일반 처치 연출은 엘리트를 제외해 중복을 막는다.

## C에게 필요한 연결 (#679)

- 위 주머니 시트의 `EliteCoinBag_00`을 SpriteRenderer에 연결. Animator/AnimationClip은 **주머니 SpriteRenderer와 같은 오브젝트**에서 사용한다(clip 경로가 빈 문자열).
- 주머니 프리팹·드롭·획득·코인 수는 C가 구현한다. 이 작업에는 포함하지 않았다.
- `MobElite.EliteDied(string enemyId, Vector3 position)` 또는 `EnemyDeathEvents.Died` 중 **한 이벤트만** 구독해 중복 드롭을 피한다. EliteDied는 엘리트만 1회 전달한다. 일반 이벤트는 C가 엘리트 여부를 판별해야 한다.
- 재시작 후 주머니 정리는 C 드롭 시스템에서 담당한다.

## 직접 확인

1. worktree 프로젝트를 Unity 6000.0.82f1로 연다. Main Scene에서 Play한다.
2. 이번 브랜치에서 엘리트 전용 개발자 소환 메뉴는 찾지 못했다. 테스트하려면 장면을 저장하지 않고 Play 중 4종 `Enemy_Warrior/Mage/Assassin/Golem`을 하나씩 복제해 `MobElite`를 추가하고 `MakeElite(복제 오브젝트)`를 호출하는 임시 소환 도구를 사용하도록 제안한다. 기존 시체 소환 메뉴는 엘리트 확인용이 아니다. 실제 웨이브는 B 연결 뒤 두 번째 보스 처치 후 확인한다.
3. 8방향 걷기·대기·공격에서 빨간 외곽선과 원래 몸 색·정렬 유지 확인. `SetOutline(false)` → 원래 머티리얼 복원, true → 외곽선 복귀.
4. 처치 → 시체·빙의 안내 없이 본체 제거, 사망 위치에 빨간 소멸 연출 0.4초 1회. 주머니는 C 드롭 연결 전에는 생기지 않는 것이 정상이다.
5. 소멸 도중 ESC/선택창/상점에서 멈추고 이어지는지, 재시작 후 이전 연출이 없는지 확인.
6. 주머니 PNG를 선택해 Sprite Editor의 4프레임, PPU 32, Point, Compression None 확인. 클립 Preview에서 1초 반짝임 루프 확인. 드롭 프리팹에 위 클립을 연결하는 것은 C 작업이다.

## 제작·미리보기

내장 ImageGen으로 신규 원본 두 개를 생성했다. 원본을 Unity용 1행 시트로 재배열하고 Nearest 축소·제한 팔레트·이진 알파로 정리했다. 에셋 .meta와 머티리얼·클립은 Unity Editor API로 생성한다. 에셋 생성 진입점: `SoulShift.Mobs.EditorTools.EliteFxAssets.Build`(기존 Scene/Prefab을 편집하지 않음).

- `EliteCoinBag_Preview.png`: 3배 확대 시트, 실제 게임 캡처 아님.
- `EliteVanish_Preview.png`: 3배 확대 시트, 실제 게임 캡처 아님.
- `EliteVanish_Ring_v3_Preview.gif`: 사람 실루엣·세로 연기 없는 둥근 연기 링의 확대 미리보기.
- `EliteCoinBag_Restored_Preview.gif`: 첫 디테일 버전으로 복원한 주머니 루프.

### 생성 프롬프트 요약

- 주머니: production pixel art, transparent 2×2 four equal cells, brown leather drawstring coin pouch with visible gold coins, leather folds and tiny changing golden sparkle, 32×32 target per cell, cream/gold/ochre/deep brown palette matching existing coin, crisp limited colors, safe margins, no labels/background/soft glow.
- 소멸: production pixel art, transparent 4×2 eight equal cells, centered small hollow ring → expanding low elliptical ring of separate red smoke puffs → broken ring → sparse radial motes → two embers; center remains empty, no humans/ghosts/skulls/vertical wisps, 128×128 target per cell, cream/vermilion/ruby/burgundy/dark plum, no labels/background/bloom.

## 검증 결과

- PASS: Unity 6000.0.82f1 전용 복사본 `C:\Unity\SoulShift_check_elitefx`, Assets·Packages·ProjectSettings 복사, Library `/MT:32` 복사. 매 실행 직전 전용 잠금 생성·종료 후 해제, 실행마다 480초 제한.
- PASS: 스크립트 컴파일, 셰이더 컴파일, Unity 생성 `.meta`·머티리얼, 소멸 8프레임·주머니 4프레임과 1초 루프 클립 생성.
- PASS: `SoulShift.Mobs.Tests.MobElitePlayModeTests` 8/8. 크기·HP·공격력 배율과 난이도 보존, 시체 제거·사망 이벤트 1회, 4종×8방향 외곽선/정렬/그림 유지와 머티리얼 복원, 소멸 1회·정지·자동 삭제·재시작 정리.
- PASS: 복사본의 격리된 Editor 장면에서 4종 외곽선 렌더, 각 캐릭터 영역의 빨간 픽셀 검출. `EliteOutline_Unity.png`는 실제 Unity 렌더이며 Main 플레이 캡처는 아니다.
- NOT_RUN: Main Scene에서 직접 조작하는 통합 플레이, B 웨이브와 두 번째 보스 처치 후 실제 등장, C 주머니 드롭·획득(이번 범위 밖).
- 참고: 기존 `BossAddedActionBuilder`의 obsolete Sprite API 경고는 남아 있다. 첫 빌더 컴파일의 `HasDataProvider` API 호출 오류는 설치된 버전의 `HasDataProvider(typeof(...))`로 수정 후 통과했다.

최종 사용자 피드백 반영: 주머니는 첫 디테일 버전으로 복원, 소멸의 사람 실루엣·세로 연기 제거, 빈 중심의 둥근 연기 링으로 재제작, 빨간 외곽선을 파란 빙의 외곽선(`CorpsePossessionHighlight.outlinePixels = 1`)과 같은 기본 1픽셀로 변경. 두 GIF는 확대 아트 미리보기이며 실제 게임의 소멸 재생은 1회다.

## 실제 Unity 예시 영상

`EliteDeaths_UnityPlayMode_v3.mp4` (1600×600, 30FPS, 5.5초) 및 `.gif`는 전용 복사본 PlayMode에서 실제 Enemy_Warrior/Mage/Assassin/Golem 프리팹에 `MobElite.MakeElite`를 적용하고, 실제 `EnemyLifecycle2D.ApplyDamage`로 순서대로 처치하며 카메라 프레임을 촬영한 자료다. 1픽셀 외곽선 → 본체/시체 즉시 제거 → 빈 중심의 둥근 소멸 연출을 확인할 수 있다. 합성 애니메이션이 아니며 Main 통합 플레이 촬영도 아니다. 코인 주머니는 C 드롭 미연결이라 영상에 등장하지 않는다.

PASS: 영상용 PlayMode 검증 1/1(4종 실제 사망·시체 잔존 없음), 165프레임 촬영·FFmpeg MP4 인코딩, 첫/소멸 중간/다른 종류 처치 프레임 시각 확인. 최종 아트(주머니 첫 버전 복원·둥근 소멸 링)로 Unity 가져오기와 실제 런타임 재생을 확인했다. 영상용 임시 검증 코드는 복사본에만 두었으며 PR에 포함하지 않는다.

### 이전 연기 버전 비교

`EliteDeaths_UnityPlayMode_Smoke_v2_Comparison.mp4` 및 `.gif`는 사용자가 지정한 이전 연기 덩어리 버전을 복사본에서만 적용한 비교 영상이다. 같은 실제 프리팹·1픽셀 외곽선·0.4초 소멸 조건, PlayMode 검증 1/1 통과. 이 영상의 연기 덩어리 그림은 최종 `EliteVanish.png`(빈 중심의 둥근 연기 링)와 구분한다. 촬영 후 복사본도 최종 에셋으로 복원했다.
