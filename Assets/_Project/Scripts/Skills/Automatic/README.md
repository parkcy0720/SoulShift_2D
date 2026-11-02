# 자동 발동 스킬 공통 기반 (#133)

기획서 v2.6 §9.1의 대표 스킬 4종을 별도 worktree에서 구현하기 위한 C 소유 기반이다.
`SoulShift.Skills.Automatic`은 기존 Skills/Combat만 참조하고 A/B/D 값을 소유하지 않는다.

## 연결

1. 육체 교체 때 파괴되지 않는 Player 오브젝트에 기존 `SkillInventory`를 둔다.
2. 같은 오브젝트에 C 소유 `PlayerAutoSkillSource`를 추가하고 D의 `GameFlow`를 지정한다.
   Map Bounds는 선택적으로 지정한다. 비우면 같은 Scene의 D 소유 `MapBounds`를 찾아 `PlayableArea`를 읽는다.
   조회 실패도 캐시한다. 런 중 맵을 늦게 추가/교체했다면 `RefreshMapBounds()`를 호출한다. 새 런·Configure·Source의 Scene 변경 시에도 실패 캐시를 무효화한다.
3. 캐릭터별 PR의 스킬 컴포넌트에서 Inventory, Source, Definition, Target Layers를 지정한다.
   스킬을 자식 오브젝트에 두어도 Source는 Player 루트여야 한다. 대상 레이어는 적으로 제한한다.
4. 기존 획득/선택 연결로 정의를 인벤토리에 넣으면 현재 슬롯 레벨로 자동 발동한다.
   테스트/코드 연결은 `Configure(inventory, source, definition)`과 `SetTargetLayers(layers)`를 쓴다.
5. D의 새 런 요청은 Source → 스킬 타이머/잔존 효과 정리로 전달된다.
   인벤토리 초기화는 기존 D 연결의 책임이며 Source가 중복 초기화하지 않는다.

공용 Scene/Prefab은 수정하지 않았다. 실제 메인 Scene 연결은 D와 협의한다.
공통 정지/종료와 A의 사망 상태를 읽으며 영혼 상태를 발동 금지 조건에 넣지 않는다.
직접 육체 전환에는 쿨타임을 초기화하지 않는다. 영혼 전환 상실은 기존 PlayerSkillLossBinding을 사용한다.
스킬 상실·교체·비활성·새 런은 해당 실행 상태를 정리한다. Pause 중에는 쿨타임과 효과 진행을 보존한다.

## 실행 계약

- `AutoSkillBehaviour`: 실제 보유 정의의 현재 레벨 효과를 읽는다. 같은 ID의 다른 asset 수치를 대신 쓰지 않는다.
- 공통 효과 키는 `damage`(양수 고정 피해), `interval`(양수 초)다. 누락/잘못된 데이터는 발동하지 않는다.
- `AutoSkillSource`: 외부 게임 상태를 읽어 `CanSimulate`를 제공하고 명시적 `RequestReset()`을 전달한다.
  `TryGetPlayableArea(out Rect)`는 선택적 월드 좌표 경계 조회다. 기본 Source는 경계를 제공하지 않는다.
- `SkillProjectileRunner`는 발사자 Transform의 `AutoSkillSource`에서 경계를 읽는다. 기사·암살자는 이미 Source Transform을 발사자로 사용한다.
  사거리·이번 프레임 이동·PlayableArea 끝점·`MapBoundary` Collider 중 가장 가까운 곳까지 명중을 검사하고 경계 도달 즉시 제거한다.
  넓은 투사체가 경계 밖 대상 Collider와 겹쳐도 대상 중심이 영역 밖이면 피해를 주지 않는다. 영역 밖에서 시작한 투사체는 피해 없이 제거한다.
  `MapBoundary` 레이어만 충돌 경계로 사용하며 일반 `Obstacle`은 통과한다. MapBounds/MapBoundary 모두 없으면 기존 사거리 제한만 사용한다.
- 파생 스킬은 Cast/AdvanceEffects/ClearEffects를 구현한다. 피해 콜백 뒤에는 RuntimeVersion을 검사해 이전 런의 남은 타격을 중단한다.
- `SkillTargetQuery`: 2D Collider의 부모 IDamageable을 찾고 다중 Collider를 중복 제거하며 죽은/비활성/발사자를 제외한다.
  검색 List/HashSet/부모 조회 List/정렬 비교자를 재사용한다. 중첩 검색은 별도 작업 버퍼를 빌리고 종료 시 참조·중복 집합을 비워 반환한다.
  최초 사용·버퍼 용량 확장에는 할당이 생길 수 있으므로 전체 무할당/장기 성능 검증으로 간주하지 않는다.
- Runner의 영역 조회는 활성 Step당 1회이며 MapBoundary 마스크는 생성 시 캐시한다. `CanContinueEffects`는 현재 소유/정지 상태만 검사하고, 실행 도중 초기화는 Runner generation 또는 캡처한 RuntimeVersion으로 차단한다.
- 정지 상태에서 수동 Step을 불러도 진행하지 않는다. Step은 초 단위의 유한한 양수 시간만 받는다.

첫 발동은 획득 후 전체 주기가 지난 뒤이며, 긴 프레임에는 최대 1회 발동하고 밀린 발동은 누적하지 않는다.
이 두 항목은 구현상의 현재 동작이며 기획 확정 수치가 아니다. 플레이테스트 후 조정할 수 있다.
피해·레벨별 수치는 기존 SkillDefinition의 5레벨 데이터에서 Inspector로 수정한다.

## 이번 단계 범위

대표 4종은 기사 검기 파동 / 마법사 연쇄 번개 / 암살자 사방 비수 / 골렘 대지의 맥동이다.
각 스킬은 별도 PR이며 공통 기반이 선행한다. 최종 MVP 목표는 12종이다.
후보 3종/최대 레벨 제외/후보 없음 코인 보상, 적 프리팹의 실제 스킬 배선,
나머지 8종, 실제 아트/효과음과 메인 Scene 배치는 별도 작업이다.
검증 결과는 PR에 기록한다. 공통 단위 테스트는 실제 메인 플레이 완료를 의미하지 않는다.


## 적의 스킬 실행 연결 (#156, B 요청)

- `AutoSkillBehaviour.TryResolveLevel(out int)`은 protected virtual 훅이다. 기본은 기존 보유 슬롯 레벨이며, `Source.UsesExternalSkillLevel == true`이면 `Source.TryGetSkillLevel(out int)`을 사용한다. 외부 모드에서 공급자가 없거나 레벨/정의가 잘못되면 발동과 잔존 효과를 정리하며 플레이어 슬롯으로 대체하지 않는다.
- 외부 모드는 인벤토리를 요구하지 않는다. `TryRead`는 Inspector에 지정한 같은 `SkillDefinition`의 레벨 데이터를 읽는다. 플레이어는 계속 실제 보유 정의를 읽으며 동일 ID의 다른 에셋 수치로 바뀌지 않는다.
- C 소유 `EnemyAutoSkillSource`를 적 루트에 두고 Game Flow와 Map Bounds를 지정한다. 기존 B의 `EnemySkillLevel`과 `IDamageable`은 같은 오브젝트 또는 부모에 있어야 한다. 레벨은 조회마다 `IEnemySkillLevelSource.CurrentSkillLevel`을 읽으며 1~3만 허용한다. 공급자 누락·비활성 시 발동하지 않는다. 보스에는 일반 적 레벨 규칙을 자동 적용하지 않는다.
- 해당 종류의 스킬 컴포넌트에서 **Inventory는 비우고**, Source에 적 루트의 Source, Definition에 플레이어와 같은 스킬 정의, Target Layers에 **플레이어 레이어만** 지정한다. 코드에서는 `skill.Configure(null, enemySource, sharedDefinition)`과 `skill.SetTargetLayers(playerMask)`를 쓴다. 투사체도 Source 루트의 맵 영역을 읽으므로 Source를 스킬 자식에 분산하지 않는다.
- 이 Source는 D의 PLAY/정지/종료·양수 timeScale과 B의 활성/생존 여부를 읽고 새 런 요청을 전달한다. 기절/밀쳐내기 중 적의 스킬 발동·진행 정책은 B 소유다. B는 `EnemyAutoSkillSource.CanSimulate`를 override하여 `base.CanSimulate`와 적 행동 상태를 함께 검사할 수 있다. #148에 직접 의존하거나 정책을 중복 구현하지 않는다.
- 실행 중 레벨 상승은 다음 발동의 수치에 반영한다. 이미 발사된 투사체/맥동 시퀀스는 기존 캐릭터 구현대로 발동 당시 수치를 유지한다. 레벨 변화만으로 쿨다운을 초기화하지 않는다.

### 플레이어 피해 대상 연결 (A 협의·배치 지점)

C 소유 `PlayerSkillDamageReceiver`를 **PlayerStateController가 있는 루트**에 추가한다. 플레이어 Collider는 이 루트 또는 자식에 있어야 한다. 기존 `SkillTargetQuery`가 부모의 `IDamageable`을 찾아 원형/투사체 검색과 다중 Collider 중복 제거를 그대로 사용한다. Query에 플레이어 특례는 추가하지 않았다.

어댑터는 별도 HP를 저장하지 않고 `CurrentHp/MaxHp`를 읽으며, 유한한 양수 피해만 A의 `TakeDamage(amount)`로 전달한다. 영혼·사망·비활성은 대상에서 제외하고, 무적·공통 정지 중 피해 거절과 HP 0 처리는 A의 함수를 따른다. `DamageInfo.Source`를 별도로 처리할 A API는 현재 없으므로 기존 amount API로 전달한다. 상태이상 수신은 이 피해 어댑터의 기능이 아니며 A의 `PlayerStatusEffects`가 계속 소유한다.

### 적 상태이상 / 골렘 (#148 / #138)

#148의 `IEnemyStatusEffects.ApplyStun(seconds)`, `ApplySlow(speedMultiplier, seconds)`, `ApplyKnockback(direction, distance, seconds)`와 bool 거절 계약은 스킬에서 사용 가능한 형태다. 30% 둔화는 배율 0.7이며, 보스 면역·겹침 규칙은 B/팀 정책을 따른다. 이번 PR은 해당 PR을 승인·병합하거나 정책을 확정하지 않는다.

#138의 `ISkillKnockbackReceiver.TryKnockback(direction, distance)` 요청은 유지한다. B가 후속 어댑터에서 `IEnemyStatusEffects.ApplyKnockback`으로 연결한다. 현재 #138 호출은 피해 수락 후 살아 있는 대상에만 요청하며 수신기가 없거나 false를 반환해도 피해는 취소하지 않는다. 이동·벽·경계 처리는 B, 플레이어 상태이상은 A 소유다.

### 직접 확인

1. 테스트용 적에 B 레벨 공급자와 C Source, 자기 종류 스킬을 연결하고 Inventory를 비운다. Player 루트에 피해 어댑터를 붙이고 대상 레이어를 Player로 제한한다.
2. PLAY에서 적이 해당 스킬의 주기 후 플레이어 육체를 맞히는지 확인한다. 5:00/10:00 경계 후 다음 발동 레벨은 2/3이고, 기존 투사체 수치는 유지돼야 한다.
3. 영혼은 피해를 받지 않고, 무적·Pause·선택 화면에서는 HP가 줄지 않는지 확인한다. 재시작 뒤에는 이전 효과와 쿨다운이 정리돼야 한다.
4. B의 밀쳐내기 수신기 연결 전에는 골렘 피해만, 연결 후에는 피해와 실제 이동을 함께 확인한다.

공용 Scene/Prefab·A/B/D 코드는 변경하지 않았다. 실제 배치·메인 플레이·상태이상 정책 연결·육안/빌드 검증은 별도 통합 항목이다.
