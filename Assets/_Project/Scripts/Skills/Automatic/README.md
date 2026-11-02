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




## 적 스킬 리뷰 연결과 선행 순서 (2026-11-02)

공통 기반 #134는 플레이어 슬롯 기반 실행까지 제공한다. 적용할 순서는 #134 → 적 외부 레벨·플레이어 피해 어댑터 #159이며, 대표 캐릭터 #135~138은 #134 이후에 병합한다. #159는 별도 PR이므로 #134만으로 적의 플레이어 타격·외부 레벨 연결이 완료되지는 않는다.

#159의 C 소유 `EnemyAutoSkillSource`는 B `IEnemySkillLevelSource`(1~3), 생존 상태와 D GameFlow를 읽는다. 적은 Inventory를 비우고 Source와 같은 SkillDefinition을 지정한다. Player 루트의 `PlayerSkillDamageReceiver`는 A TakeDamage로 전달한다. 실제 설치·레이어 구성은 A/B/D 협의 후 진행한다. Target Layers는 상대 전용 레이어만 지정하며 기본 ~0을 실사용하지 않는다. Player 레이어가 없으면 D가 레이어를 준비하고 B가 적의 마스크를 연결해야 한다.

적의 기절·밀쳐내기·사거리별 발동/효과 진행 정책은 B가 Source.CanSimulate에서 base 조건과 함께 결정한다. C가 이동·상태를 중복 관리하지 않는다. 실제 밀쳐내기는 B의 적 이동 수신기와 A의 플레이어 상태이상 수신 어댑터가 필요하며 공통 피해 연결만으로 구현 완료되지 않는다. #148 이동 구현을 병합하더라도 ISkillKnockbackReceiver 연결 및 벽·맵 경계·상태 충돌 검증이 별도로 필요하다.
