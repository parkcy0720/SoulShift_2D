# 엘리트 아트 최종 인계 (#677 · #679 그림 부분)

최종 사용자 선택: **1픽셀 빨간 외곽선 + 붉은 연기 덩어리 소멸 + 첫 디테일 코인 주머니**. 둥근 연기 링(v3)은 비교안으로만 남기며 게임에는 연결하지 않는다.

## 에셋과 연결

| 용도 | 프로젝트 경로 | 설정 |
| --- | --- | --- |
| 빨간 외곽선 | `Assets/_Project/Art/Effects/Elite/Resources/EliteFx/EliteOutline.shader` 및 `.mat` | URP 2D, 알파 외부 기본 1px 빨강, 1~2px 조절 가능 |
| 소멸 | `Assets/_Project/Art/Effects/Elite/Resources/EliteFx/EliteVanish.png` | 1024×128, 128×128 8프레임, 20FPS, 0.4초 1회 |
| 주머니 | `Assets/_Project/Art/Items/EliteCoinBag/EliteCoinBag.png` | 128×32, 32×32 4프레임 |
| 주머니 반짝임 | `Assets/_Project/Art/Items/EliteCoinBag/EliteCoinBag_Sparkle.anim` | 4FPS, 1초 루프 |

스프라이트는 32 PPU·Point·압축 없음·Mipmap Off·Clamp·Full Rect·중앙 피벗·알파 0/255. PPU는 게임 1유닛에 해당하는 픽셀 수(32px=1유닛)다. 새 .meta는 Unity가 생성했다.

`MobElite.SetOutline(true)`는 `outlineMaterial` 슬롯이 비어 있으면 Resources `EliteFx/EliteOutline`을 런타임에 불러온다. false는 원래 머티리얼로 복원한다. 머티리얼은 표시 설정, 셰이더는 그림 알파 주변을 빨갛게 그리는 계산이다. 임시 빨간 틴트는 제거했다. 몸과 같은 오브젝트의 EnemyAnimator2D로 대상을 골라 체력바·그림자·스킬 자식을 제외한다. Sorting Layer(겹쳐 그리는 순서)·색·스프라이트·애니메이션은 유지한다.

기존 파란 빙의 외곽선 `CorpsePossessionHighlight.outlinePixels=1`과 같은 기본 두께다. 기존 4종 Full Rect 시트의 투명 여백 안에 외부 1픽셀을 그린다. 현재 프레임 UV 바깥의 알파는 0으로 처리해 이웃 프레임 번짐을 막는다. 회전·타이트 패킹 SpriteAtlas용은 아니다(현재 4종은 원본 시트 사용).

`MobElite.OnEliteDied`에서 실제 사망 위치·같은 장면에 `BossSpriteFx`를 한 번 생성하며 실제 엘리트 몸의 월드 크기로 맞춘다. 본체·시체는 즉시 제거되고, 그림만 0.4초 독립 재생한다. `Time.deltaTime`으로 일시정지·슬로우를 따르고, `GameFlow.RunResetRequested`·장면 종료에서 정리한다. `deathSound`는 빈 슬롯만 제공해 무음이다. A의 `Player/EnemyDeathFx.cs`는 엘리트를 제외해 일반 소멸 연기가 중복되지 않게 했다.

B의 4종 적 프리팹·EnemiesIntegration, C 드롭·획득·코인 수, 공용 Scene/Prefab 변경 없음. AD4-01·AD4-03·22.5 AD-Q57과 12/4 정정(시체 없이 즉시 소멸)을 따른다.

## C 인계 (#679)

- 주머니 시트 `EliteCoinBag_00`을 SpriteRenderer에 연결한다. 권장 Transform Scale=(1,1,1), 캔버스 폭 1유닛(실루엣은 여백 제외 약 0.7유닛). 필요하면 C가 1.2배까지 가독성을 조정한다.
- 위 클립은 루트 SpriteRenderer의 m_Sprite만 변경한다. Animator와 SpriteRenderer를 같은 오브젝트에 둔다(클립 path가 빈 문자열).
- 프리팹·드롭·획득·코인 수·재시작 주머니 정리는 C 담당이며 이번 작업에는 만들지 않았다.
- `MobElite.EliteDied(string enemyId, Vector3 position)` 또는 `EnemyDeathEvents.Died` 중 한 이벤트만 구독해 중복 드롭을 피한다. EliteDied는 엘리트 사망 때 종류·위치를 1회 전달한다. 일반 이벤트를 고르면 C가 엘리트를 판별해야 한다.

## 직접 확인 순서

1. worktree 프로젝트를 Unity 6000.0.82f1로 열고 Main Scene에서 Play한다.
2. 엘리트 전용 개발자 소환 메뉴는 찾지 못했다. 임시 소환 도구에서 Play 중 기존 Enemy_Warrior/Mage/Assassin/Golem을 복제하고 `MobElite.MakeElite(복제 오브젝트)`를 호출하도록 제안한다. 공용 장면·프리팹을 저장하지 않는다. 기존 시체 소환 메뉴는 엘리트 확인용이 아니다. 실제 웨이브는 B 연결 뒤 두 번째 보스 처치 후 확인한다.
3. 8방향 걷기·대기·공격에서 외곽선·몸 색·정렬을 확인한다. `SetOutline(false)`로 원래 머티리얼 복원, true로 외곽선 복귀.
4. 처치하면 본체·시체·빙의 안내 없이 사라지고 붉은 연기만 0.4초 1회 재생되는지 본다. 주머니는 C 연결 전에는 생기지 않는다.
5. 소멸 도중 ESC·선택창·상점에서 정지/재개, 재시작 후 이전 연출 정리를 확인한다.
6. 주머니 PNG의 Sprite Editor에서 4프레임, PPU 32, Point, Compression None을 확인한다. 클립 Preview에서 반짝임 루프를 확인한다.

## 검증·실제 영상

- PASS: 전용 `C:\Unity\SoulShift_check_elitefx`에 Assets·Packages·ProjectSettings 복사, Library `/MT:32` 복사. 실행 직전 잠금 생성·끝난 뒤 해제. 실행마다 480초 제한. 다른 사람의 Unity를 종료하지 않음.
- PASS: Unity 6000.0.82f1 스크립트·셰이더 컴파일, 8/4프레임 가져오기, 1초 클립과 머티리얼 생성.
- PASS: `SoulShift.Mobs.Tests.MobElitePlayModeTests` 8/8. 배율·난이도 보존, 시체 제거·이벤트 1회, 4종×8방향 외곽선·정렬·그림 유지·머티리얼 복원, 소멸 1회·정지·자동 삭제·재시작 정리.
- PASS: 4종 실제 Unity Editor 외곽선 렌더와 빨간 픽셀 검출(`EliteOutline_Unity.png`).
- PASS: 최종 연기 버전 PlayMode 영상 검증 1/1. 실제 Enemy_Warrior/Mage/Assassin/Golem 프리팹에 MakeElite를 적용하고 EnemyLifecycle2D.ApplyDamage로 처치하며 카메라 165프레임 촬영. 최종 영상 `EliteDeaths_UnityPlayMode_Final.mp4`/`.gif`(1600×600, 30FPS, 5.5초). 합성 애니메이션이 아니며 Main 통합 플레이 촬영은 아니다. C 드롭 미연결이라 주머니는 영상에 없다. 영상용 임시 검증 코드는 복사본에만 두었다.
- NOT_RUN: Main 직접 조작 통합 플레이, 두 번째 보스 후 실제 웨이브 등장, C 주머니 드롭·획득(이번 범위 밖).
- 기존 BossAddedActionBuilder의 obsolete Sprite API 경고는 남아 있다. 첫 빌더의 HasDataProvider API 호출 오류는 설치 버전의 `HasDataProvider(typeof(...))`로 수정 후 통과했다.

`EliteVanish_Smoke_Final_Preview.gif`·`EliteVanish_Preview.png`는 최종 확대 아트 미리보기다. `EliteCoinBag_Restored_Preview.gif`는 최종 첫 주머니 버전이다. v3 영상·링 GIF는 비교안이다.

## 제작 방식·프롬프트

내장 ImageGen으로 원본을 생성하고 Unity용 1행 시트 재배열·Nearest 축소·제한 팔레트·이진 알파로 정리했다. Unity 에셋 생성 진입점은 `SoulShift.Mobs.EditorTools.EliteFxAssets.Build`이며 기존 Scene/Prefab을 편집하지 않는다.

- 주머니: transparent 2×2 four cells; brown leather drawstring pouch with visible gold coins, folds, tiny changing golden sparkle; 32px target per cell; cream/gold/ochre/deep brown; crisp limited palette; safe margins; no labels, background or soft glow.
- 최종 소멸: transparent 4×2 eight cells, same crimson/ruby/plum/cream pixel style; compact flash → abstract curling smoke → turbulent broken smoke cloud (no humanoid figure/head/arms/legs/skull) → broken smoke ring → dispersed curls → sparse motes → two embers; centered 128px cells, hard edges, no labels or bloom. 실제 최종 적용 결과는 Final 영상을 기준으로 본다.
