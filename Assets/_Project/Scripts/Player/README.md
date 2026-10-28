# Player (A — 박채연)

플레이어 이동·육체/영혼 상태·붕괴·빙의·애니메이션. 메인 Scene에는 `Prefabs/Player/Player.prefab`을 그대로 배치한다.

## Player Prefab

| 구성 | 역할 |
| --- | --- |
| `PlayerMovement` | WASD 8방향 이동. 입력은 `Player/Move` 액션 |
| `PlayerStateController` | 육체·영혼 상태, 육체 HP, 영혼 60초 제한. 상태 전환은 이 컴포넌트에서만 수행 |
| `CollapseSystem` | 붕괴 100→0 (기본 120초), 0이 되면 영혼 전환 요청 |
| `PossessionSystem` | E(`Player/Interact`) 한 키로 처리. 범위 안 시체가 있으면 빙의(육체면 직접 전환), 육체인데 시체가 없으면 자발 이탈 |
| `PlayerRunReset` | `GameFlow.RunResetRequested`를 받아 영혼 상태·시작 위치·이동 입력을 초기화 |
| `PlayerSpriteAnimator` | 이동·빙의 상태에 맞춰 8방향 대기/이동 애니메이션 |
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

## 알려진 임시값·미정

- 충돌체 크기: 적(`Enemy_Warrior`)의 0.85에 맞춘 임시값
- 빙의 범위 2유닛, 영혼 이동속도 4: 기획 수치 미정
- E 우선순위는 확정(2026-10-26, #53): 시체가 있으면 빙의, 없으면 자발 이탈. 별도 이탈 키는 없다
- 청록 외곽선·오라·Light 2D(FR-U07): 후속 작업
