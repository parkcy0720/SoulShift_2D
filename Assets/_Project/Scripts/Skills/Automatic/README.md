# 자동 발동 스킬 공통 기반 (#133)

기획서 v2.6 §9.1의 대표 스킬 4종을 별도 worktree에서 구현하기 위한 C 소유 기반이다.
`SoulShift.Skills.Automatic`은 기존 Skills/Combat만 참조하고 A/B/D 값을 소유하지 않는다.

## 연결

1. 육체 교체 때 파괴되지 않는 Player 오브젝트에 기존 `SkillInventory`를 둔다.
2. 같은 오브젝트에 C 소유 `PlayerAutoSkillSource`를 추가하고 D의 `GameFlow`를 지정한다.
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
- 파생 스킬은 Cast/AdvanceEffects/ClearEffects를 구현한다. 피해 콜백 뒤에는 RuntimeVersion을 검사해 이전 런의 남은 타격을 중단한다.
- `SkillTargetQuery`: 2D Collider의 부모 IDamageable을 찾고 다중 Collider를 중복 제거하며 죽은/비활성/발사자를 제외한다.
- 정지 상태에서 수동 Step을 불러도 진행하지 않는다. Step은 초 단위의 유한한 양수 시간만 받는다.

첫 발동은 획득 후 전체 주기가 지난 뒤이며, 긴 프레임에는 최대 1회 발동하고 밀린 발동은 누적하지 않는다.
이 두 항목은 구현상의 현재 동작이며 기획 확정 수치가 아니다. 플레이테스트 후 조정할 수 있다.
피해·레벨별 수치는 기존 SkillDefinition의 5레벨 데이터에서 Inspector로 수정한다.

## 이번 단계 범위

대표 4종은 기사 검기 파동 / 마법사 연쇄 번개 / 암살자 사방 비수 / 골렘 대지의 맥동이다.
각 스킬은 별도 PR이며 공통 기반이 선행한다. 최종 MVP 목표는 12종이다.
후보 3종/최대 레벨 제외/후보 없음 코인 보상, 적 스킬 시간별 스케줄러,
나머지 8종, 실제 아트/효과음과 메인 Scene 배치는 별도 작업이다.
검증 결과는 PR에 기록한다. 공통 단위 테스트는 실제 메인 플레이 완료를 의미하지 않는다.
