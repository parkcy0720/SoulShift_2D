# Player (A — 박채연)

플레이어 이동·육체/영혼 상태·붕괴·빙의·애니메이션. 메인 Scene에는 `Prefabs/Player/Player.prefab`을 그대로 배치한다.

## Player Prefab

| 구성 | 역할 |
| --- | --- |
| `PlayerMovement` | WASD 8방향 이동. 입력은 `Player/Move` 액션 |
| `PlayerStateController` | 육체·영혼 상태, 육체 HP, 영혼 60초 제한. 상태 전환은 이 컴포넌트에서만 수행 |
| `CollapseSystem` | 붕괴 100→0 (기본 120초), 0이 되면 영혼 전환 요청 |
| `PossessionSystem` | E(`Player/Interact`)로 가장 가까운 유효 시체에 빙의 |
| `PlayerSpriteAnimator` | 이동·빙의 상태에 맞춰 8방향 대기/이동 애니메이션 |
| `PossessionEffect` | 빙의 성공 시 8방향 일어서기 연출과 청록 이펙트를 재생하고, 연출 시간(프레임 수 ÷ fps, 기본 0.75초) 동안 무적. 아트가 등록된 육체(현재 기사)만 재생하며, 나머지는 Inspector의 Visuals에 추가 |
| `Rigidbody2D`, `BoxCollider2D(0.85)` | 맵 경계·장애물과 충돌. 임시값이라 Inspector에서 조정 가능 |

테스트 전용 컴포넌트(`PlayerTestBodyKeys`, `PlayerSoulTimerDebugLabel`, `PlayerTestPauseToggle`)는 Prefab에 없다. 필요하면 Scene의 인스턴스에만 추가한다. 예: `PlayerTest` Scene.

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
| D — 재시작 | `PlayerStateController.ResetForNewRun()` |

## 알려진 임시값·미정

- 충돌체 크기: 적(`Enemy_Warrior`)의 0.85에 맞춘 임시값
- 빙의 범위 2유닛, 영혼 이동속도 4: 기획 수치 미정
- E 우선순위(빙의 vs 자발 이탈)와 자발 이탈 키: 미정, 이번 범위 아님
- 청록 외곽선·오라·Light 2D(FR-U07): 후속 작업
