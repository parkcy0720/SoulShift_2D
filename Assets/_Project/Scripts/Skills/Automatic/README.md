> #289 적용 안내 (2026-11-08): 플레이어는 명시적인 Lv1~10 데이터와 피해20%감소·반복주기25%증가를 사용한다. 적은 enemyLevels에 보존한 기존 Lv1~3의 모든 수치를 유지한다. 만렙을 제외한 후보를 최대5종 모두 제공하며 추첨하지 않는다. 아래의 과거5레벨/3장 관련 기록보다 Docs/01 §9의 현재 규칙이 우선한다. 사용자 지정에 따라 UI5장/10레벨 표시와 테스트UI 데이터 갱신은 D 후속이다.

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

## 플레이어 12종 일괄 연결 (#175)

`Characters/PlayerAutomaticSkills.prefab`은 기존 네 캐릭터 전용 Prefab을 중첩 참조한다. 스킬 정의·레벨 수치·아이콘을 복사하지 않는다. 공용 Scene/Player Prefab은 자동 변경하지 않는다.

D의 배치 절차:

1. 육체 교체에도 유지되는 플레이어 아래에 **PlayerAutomaticSkills 하나만** 배치한다. 같은 인벤토리에 기존 개별 스킬 Prefab까지 중복 배치하면 두 번 발동할 수 있으므로 한 구성만 사용한다.
2. 루트 `AutoSkillSetBinding`의 **Inventory**, **Source**, **Target Layers**에 동일 플레이어의 SkillInventory·PlayerAutoSkillSource·적 전용 레이어를 지정한다. Source의 GameFlow는 기존대로 연결한다. 레이어0은 미설정으로 취급하고 연결하지 않는다.
3. 코드 생성은 `set.Configure(inventory, playerSource, enemyLayers)`를 호출한다. true면 모든 자식 스킬에 적용됐고 `IsBound`/`BoundSkillCount`로 확인할 수 있다. 통합 Prefab은12종이며, 보유하지 않은 스킬은 실행되지 않는다. 이 API는 스킬을 지급하지 않는다.
4. Inspector/계층을 런타임에서 바꿨다면 `TryBind()`로 명시적으로 재적용한다. 자식 스킬에 별도로 Configure하지 않는다. 잘못된 설정이면 이 컴포넌트가 이전에 설정한 연결을 모두 해제한다. 빈 집합·잘못된/중복 스킬 정의·중첩 Binding·외부 레벨 적 Source도 거부한다.
5. 공통 정지와 직접 육체 교체에는 재연결하지 않는다. Source의 기존 gate와 reset 이벤트를 그대로 사용해 쿨다운을 보존/정리한다. Binding 또는 Prefab 루트를 끄면 연결·잔존 효과를 정리하고, 켜면 새 쿨다운으로 연결한다. 비활성 중 Configure는 참조만 저장하고 false를 반환하며, OnEnable에서 적용한다.
6. D의 새 런 인벤토리/선택/지갑 초기화와 A/B 도약·상태이상 수신은 기존 연결을 따르며 이 컴포넌트가 대신하지 않는다. 선택 후보 카탈로그는 #172의 별도 `BodySkillCandidates_All`을 사용할 수 있지만 이 기능의 의존성은 아니다.

직접 확인: Test Runner → PlayMode → `AutoSkillSetBindingTests`. 12종 참조/일괄 배선, 보유 스킬만 실행, 잘못된 설정 해제, 비활성/재연결/이전 구독 해제, 실제 PlayerAutoSkillSource/GameFlow와 프레임 진행·정지/재개·새 런 타이머 초기화를 검사한다. 실제 Main 전투·레이어·도약·아이콘 육안·음향·장기 Profiler·빌드는 별도다.

## 실행 계약

- `AutoSkillBehaviour`: 실제 보유 정의의 현재 레벨 효과를 읽는다. 같은 ID의 다른 asset 수치를 대신 쓰지 않는다.
- 공통 효과 키는 `damage`(양수 고정 피해), `interval`(양수 초)다. 누락/잘못된 데이터는 발동하지 않는다.
- `AutoSkillSource`: 외부 게임 상태를 읽어 `CanStartNewCast`(새 시전·쿨다운)와 `CanAdvanceEffects`(기존 효과 진행)를 제공하고 명시적 `RequestReset()`을 전달한다.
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

적의 기절·밀쳐내기·발동 거리 조건은 B가 `Source.CanStartNewCast`에서 결정한다. `CanAdvanceEffects`에는 공통 정지·생존 조건만 적용하므로 이미 발사된 투사체·지대·표식·연속 타격·수락된 도약은 시전 제한 중에도 진행한다. 유령 검진처럼 상시 유지되는 효과도 효과 진행 게이트를 따른다. 쿨다운은 시전 제한 동안 보존하며 해제 뒤 남은 시간부터 진행한다. 이미 병합된 B #197의 `CanStartNewCast`를 공통 시전 이름으로 사용한다. `CanAdvanceEffects`는 기본적으로 공통 `CanSimulate`를 읽는다. C 베이스 적 소스의 `IsTerminal`은 사망을 알리며 다음 `Step`에서 deltaTime 0·Pause 중에도 남은 효과를 정리한다. B의 사망 이벤트 즉시 정리는 유지한다. C가 이동·상태를 중복 관리하지 않는다. 실제 밀쳐내기는 B의 적 이동 수신기와 A의 플레이어 상태이상 수신 어댑터가 필요하며 공통 피해 연결만으로 구현 완료되지 않는다. #148 이동 구현을 병합하더라도 ISkillKnockbackReceiver 연결 및 벽·맵 경계·상태 충돌 검증이 별도로 필요하다.

### 시전 중 제한과 이미 생성된 효과

새 시전의 미실행 타격·발사는 `CanContinueCast`로 중단한다. 이미 생성된 검기·장판·표식·공전 검·예약된 연속파는 효과 진행 조건으로 계속 동작한다(이슈 #193 정책). 따라서 기절한 적의 공전 검도 일반 PLAY 중에는 타격할 수 있다. 공통 Pause·사망은 각각 정지·정리한다. 수락된 도약 operation의 취소 여부는 A/B 이동 수신기 정책이며 C가 기절만으로 취소하지 않는다.

## 스킬 이펙트 이미지 연결 (2026-11-03)

`Art/EnemySkillVfx/v1/Sprites`의 12종 PNG를 네 캐릭터 Prefab(`Knight/Mage/Assassin/GolemAutomaticSkills`)에 연결했다. Main의 `PlayerAutomaticSkills`와 적 Prefab이 같은 캐릭터 Prefab을 쓰므로 플레이어와 적 모두에 적용된다. 공용 Scene과 #203의 `EnemySkillVfx` 연출 Prefab은 수정하지 않았다(그 타입은 기본 Assembly에 있어 이 asmdef에서 참조할 수 없다).

| 스킬 | 필드 | 이미지 | 표시 방식 |
| --- | --- | --- | --- |
| 검기 파동 | projectileSprite | Knight_SwordWave | 투사체 |
| 유령 검진 | swordSprite | Knight_GhostSwords | 공전 위치·궤도 접선 방향 |
| 낙검의 비 | swordSprite | Knight_SwordRain | 피해 프레임에 타격 지점 착탄 이펙트 |
| 연쇄 번개 | boltSprite | Mage_ChainLightning | 타격 구간마다 번개(기존 LineRenderer 유지) |
| 떠도는 불씨 | emberSprite | Mage_WanderingEmber | 불씨 |
| 서리 지대 | fieldSprite | Mage_FrostField | 지대 |
| 사방 비수 | projectileSprite | Assassin_FourWayDaggers | 투사체 |
| 그림자 추격 | cloneSprite | Assassin_ShadowPursuit | 분신 |
| 죽음의 표식 | shardSprite | Assassin_DeathMark | 파편 투사체 |
| 대지의 맥동 | pulseSprite | Golem_EarthPulse | 충격파 확산 |
| 진동강하 | landingSprite | Golem_SeismicDrop | 실제 착지 뒤 폭발 |
| 거석 투척 | boulderSprite | Golem_BoulderThrow | 플레이어: 포물선 비행 뒤 착탄 / 적: 예고 뒤 피해 프레임 착탄 |

- 이미지는 피해 판정과 무관하다. `*VisualSize`·`*VisualDuration`·`impactScale`·`impactDuration`·`arcHeight` 등은 임시 연출값이며 Inspector에서 조정한다. 투사체/불씨/분신의 `VisualSize`가 0이면 기존처럼 충돌 폭(또는 원본 크기)을 쓴다.
- 이미지에 원래 색이 있으므로 연결한 스킬의 Color는 흰색으로 바꿨다(서리 지대 0.85, 분신 0.9 알파).
- 새 시간형 이미지(`SkillSpriteEffects`)는 효과 진행 게이트에서만 진행하므로 공통 Pause 중 멈추고, 새 런·스킬 상실·사망 정리(`ResetRuntime`) 때 함께 제거된다.
- 낙검·거석은 피해 프레임에 타격 지점에서 바로 착탄 이펙트(`impactScale`배로 커지며 사라짐, `impactDuration`초)를 표시한다. 공중에서 내려오는 프레임에 피해가 들어가 보이던 어긋남을 없앴고 피해 판정 시점은 그대로다. 충격파·번개도 실제 피해 시점에 생성된다.
- 모든 시간형 이미지와 유령 검진의 `sortingOrder` 기본값은 10이다. 캐릭터·적·그림자·HUD와의 앞뒤 관계는 Main 육안 확인이 필요하다(NOT_RUN).
