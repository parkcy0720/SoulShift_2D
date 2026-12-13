# Player (A — 박채연)

플레이어 이동·육체/영혼 상태·붕괴·빙의·애니메이션. 메인 Scene에는 `Prefabs/Player/Player.prefab`을 그대로 배치한다.

## Player Prefab

| 구성 | 역할 |
| --- | --- |
| `PlayerMovement` | WASD 8방향 이동. 입력은 `Player/Move` 액션 |
| `PlayerStateController` | 육체·영혼 상태, 육체 HP, 영혼 30초 제한(#620, 복귀마다 새로 시작), 육체 HP 0도 영혼으로 복귀. 상태 전환은 이 컴포넌트에서만 수행 |
| `CollapseSystem` | 붕괴 100→0 (기본 60초), 0이 되면 영혼 전환 요청 |
| `PossessionSystem` | E(`Player/Interact`) 한 키로 처리. 범위 안 시체가 있으면 빙의(육체면 직접 전환), 육체인데 시체가 없으면 자발 이탈 |
| `PlayerRunReset` | `GameFlow.RunResetRequested`를 받아 영혼 상태·시작 위치·이동 입력을 초기화 |
| `PlayerSpriteAnimator` | 이동·빙의 상태에 맞춰 8방향 대기/이동 애니메이션 |
| `PlayerIdentityVisual` | 육체 상태에서만 몸의 실루엣을 따라가는 청록 1픽셀 외곽선과 머리 위 전용 영혼 이미지를 표시. 기사·마법사·암살자·골렘 공통. 공격·빙의·붕괴 경고 외형을 따라가며 영혼 상태에서는 외곽선과 머리 위 표시를 모두 끄고 원래 영혼 외형을 유지 |
| `PlayerStatusIndicator` | 육체가 기절·둔화·밀쳐내기에 걸린 동안 `Art/CombatFeedback/v1`의 `Status_Stun`·`Status_Slow`·`Status_Knockback` 프리팹을 켜고 풀리면 끈다(`PlayerStatusEffects` 값을 매 프레임 따라감). 영혼·게임 오버에서는 표시하지 않고, 영혼 전환·육체 교체·재시작은 상태가 풀려 표시도 사라진다. 프리팹은 처음 한 번 만들어 켜고 끄는 방식이며 루트 크기(암살자 0.85배 등)와 무관하게 같은 월드 크기를 유지 |
| `PossessionEffect` | 빙의 성공 시 8방향 일어서기 연출과 청록 이펙트를 재생하고, 연출 시간(프레임 수 ÷ fps, 기본 0.75초) 동안 무적. 기사·마법사·암살자·골렘 모두 연결됨. 발 위치는 육체별(Visuals의 Feet Offset Y). 아트가 없는 육체는 연출 없이 전환 |
| `CollapseEffect` | 붕괴 10 이하·0 초과면 경고 시트(4프레임 반복, 20 FPS)로 외형을 바꾸고, 붕괴 0·자발 이탈로 육체가 사라지면 소멸 시트(14프레임, 20 FPS)를 제자리에서 한 번 재생. 직접 전환·HP 0은 연출 없음. 시작값·속도는 Inspector |
| `PlayerCollisionByForm` | 영혼은 `Obstacle`·`Enemy` 레이어를 통과하고 육체는 모두에 막힘. `MapBoundary`는 항상 막음. 통과 레이어는 Inspector 값 |
| `Rigidbody2D`, `BoxCollider2D(0.85)` | 맵 경계·장애물과 충돌. 임시값이라 Inspector에서 조정 가능 |

테스트 전용 컴포넌트(`PlayerTestBodyKeys`, `PlayerSoulTimerDebugLabel`, `PlayerTestPauseToggle`)는 Prefab에 없다. 필요하면 Scene의 인스턴스에만 추가한다. 예: `PlayerTest` Scene.
Play 중 4종 테스트 시체는 메뉴 `Tools/SoulShift/테스트 시체 소환`(Ctrl+Alt+1~4: 기사·마법사·암살자·골렘)으로 플레이어 옆에 소환한다. 씬 파일은 바뀌지 않는다.

## 다른 담당이 읽는 값과 이벤트

값은 읽기만 한다. 직접 바꾸지 않는다.

| 필요한 쪽 | 읽을 것 |
| --- | --- |
| D — HUD·붕괴 시야 | `CollapseSystem.Value`(0~100), `Normalized`(0~1), `Changed` 이벤트 |
| D — HUD HP·상태 | `PlayerStateController.CurrentHp`, `MaxHp`, `Form`, `HpChanged`, `FormChanged`, `SoulTimeRemaining` |
| D — 빙의 대상 안내 | `PossessionSystem.FindNearestCorpse()` |
| C·D — 빙의 후 능력 선택 | `PossessionSystem.Possessed(BodyDefinition, PossessionKind)` (영혼→육체는 `FromSoul`) |
| C — 영혼 전환 시 스킬 상실 | `PlayerStateController.BodyDissolved(BodyDefinition, BodyLeaveReason)` |
| B — 피해 | `PlayerStateController.TakeDamage(amount)`, 영혼은 `IsInvincible` |
| B — 시체 | `IPossessableCorpse` 구현 + Trigger Collider2D |
| D — 재시작 | `GameFlow.RunResetRequested`를 `PlayerRunReset`이 받아 플레이어를 초기화한다. D는 플레이어를 직접 호출하지 않아도 된다 |

## QA용 개발자 창 (#393)

- 에디터와 Development Build에서만 동작한다. `Ctrl + Shift + D`로 열고 닫으며, 열린 동안 `PauseReason.DeveloperTool`로 정지한다. 닫을 때는 이 사유만 풀어 ESC·스킬 선택 정지는 유지된다.
- Main 등 GameFlow와 플레이어가 있는 Scene을 열면 `DeveloperWindowBootstrap`이 `Prefabs/Player/Resources/DeveloperWindow.prefab`을 자동으로 띄운다. 공용 Scene은 수정하지 않는다. batch mode(자동 테스트)와 릴리스 빌드에서는 만들지 않는다.
- 화면을 바꾸려면 `DeveloperWindowPrefabBuilder`를 고친 뒤 메뉴 `SoulShift/Player/Build Developer Window Prefab`으로 다시 만든다. 기존 화면과 같은 SoulUI 9-slice 패널·메뉴 버튼과 Galmuri 폰트, 640x360 Canvas를 쓴다.
- 보스 시점 이동: `RunClock.JumpTo`로 런 시간을 그 보스 시각으로 바꾸고, 다음 PLAY 프레임에 기존 `BossTimeReached` 경로로 그 보스만 등장한다. 보스 등장 연출(`BossEntrance`)·보스 등장 규칙(`BossArrivalSequence`) 진행 중이거나 이번 런에 이미 등장한 보스는 버튼을 끄고 이유를 보여 준다.
- 스킬 관리: 플레이어 자동 스킬 세트(`PlayerAutomaticSkills`)에 붙은 스킬을 검색해 `SkillInventory.TryStore`로 추가한다. 교체·제거·레벨은 `TryRemoveAt`·`TrySetLevel`을 쓰고, HUD·자동 발동은 `SkillInventory.Changed`로 갱신된다. 스킬 선택 화면이 열려 있으면 바꾸지 않는다.
- 플레이어 테스트: 시체는 `PlayerTestCorpse`(처치 수·드롭과 무관)를 플레이어 옆에 만들고 실제 E 입력으로 빙의한다. 붕괴는 `CollapseSystem.TrySetValueForTesting`(영혼이면 거부), 무적은 `PlayerStateController.IsDamageBlockedForTesting`(피해만 차단, 새 런에서 꺼짐)이다.
- 점검: `Docs/Checks/DeveloperWindowChecks.cs`(60개). Editor 폴더에 복사한 뒤 batch mode `-executeMethod DeveloperWindowChecks.Run`으로 실행하고, 끝나면 복사본을 지운다.

## 알려진 임시값·미정

- 충돌체 크기: 적(`Enemy_Warrior`)의 0.85에 맞춘 임시값
- 빙의 범위 2유닛, 영혼 이동속도 4: 기획 수치 미정
- E 우선순위는 확정(2026-10-26, #53): 시체가 있으면 빙의, 없으면 자발 이탈. 별도 이탈 키는 없다
- 플레이어 구분: `PlayerIdentityVisual`의 Outline Color/Pixels로 외곽선 색·두께, Soul Scale/Height로 영혼 크기·월드 높이, Bob Height/Frequency로 위아래 움직임을 조절한다. 기본값은 청록 1픽셀·영혼 0.4배·높이 1.45유닛. 바람·오라·Light 2D는 추가하지 않는다.
- 상태이상 표시: `PlayerStatusIndicator`의 Stun Height(기본 1.9)·Slow Height(기본 -0.95)·Knockback Trail Offset(0.6)으로 위치를, Scale로 크기를 조절한다. 연결 재적용: Play 모드를 끈 뒤 `Tools > SoulShift > Art > Apply Player Status Indicator`. 밀쳐내기 표시는 0.24초 한 번 재생되며 연속으로 밀려나면 새로 재생한다(`PlayerStatusEffects.KnockbackSerial`). 적 쪽 표시와 공격 예고는 B·C가 연결한다.
- 머리 위 영혼은 `Art/Characters/PlayerIdentity/SoulHead_Round_v2.png` 전용 이미지(64px 임포트·32 PPU·Point)를 그대로 표시한다. 둥근 머리·위쪽 불꽃·눈 두 개로 구성하며, 기존 영혼 시트를 자르거나 셰이더로 몸통·테두리를 덧그리지 않는다. 실제 영혼 상태 캐릭터의 원본 이미지와 애니메이션에는 영향을 주지 않는다.
- 외곽선은 현재 스프라이트의 알파 실루엣을 8방향으로 1픽셀씩 이동시켜 몸 뒤에 그린다. PPU는 스프라이트의 픽셀을 월드 거리로 바꾸는 값이고, Sorting Order는 그리는 순서다. 원본 이미지·적 프리팹·공용 Scene은 수정하지 않는다.
- 연결 재적용: Play 모드를 끈 뒤 `Tools > SoulShift > Art > Apply Player Identity Visual`. 플레이어 전용 프리팹에만 컴포넌트·공용 외곽선 재질·전용 영혼 머리 이미지를 연결한다. Main의 Player가 프리팹 인스턴스이면 바로 반영된다. 독립 테스트 오브젝트에는 이 컴포넌트와 같은 재질·영혼 이미지를 별도로 연결해야 한다.
