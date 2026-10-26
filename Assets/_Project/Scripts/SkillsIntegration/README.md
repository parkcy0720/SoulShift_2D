# 영혼 전환과 스킬 상실 연결 (C 소유)

`PlayerSkillLossBinding`은 A의 `PlayerStateController.BodyDissolved`를 구독하고 C의 `SkillInventory.TryLoseRandomSkill()`을 한 번 호출한다. 초기 영혼 시작, 직접 육체 교체, HP 0, A의 상태 초기화는 이 이벤트를 발생시키지 않으므로 스킬을 상실하지 않는다. 빈 인벤토리는 변경 알림·난수 소비 없이 생략한다.

## 배치와 Inspector

1. 개인 확인용 Scene에서 **기존 PlayerStateController가 있는 플레이어 GameObject**에 `PlayerSkillLossBinding`을 추가한다. `SkillInventory`가 없으면 자동 추가된다. 참조를 별도로 지정할 Inspector 필드는 없다.
2. 스킬 획득·HUD는 반드시 이 GameObject의 동일한 `SkillInventory`를 사용한다. 기존 인벤토리가 다른 오브젝트에 있다면 D와 배치를 조정하고, 두 개의 인벤토리를 운영하지 않는다.
3. 이 GameObject는 육체 외형 교체로 파괴하지 않는다. 공용 Scene·Prefab 및 메인 Scene 배치는 D(박서현)와 협의한다. 이번 변경은 자동으로 Scene에 배치하지 않는다.
4. 기존에 A/D의 연결 코드에서 `TryLoseRandomSkill()`을 직접 호출하고 있다면 같은 전환을 중복 처리하지 않도록 이 연결 하나만 사용한다.

`DisallowMultipleComponent`로 같은 플레이어에 중복 추가할 수 없다. Awake에서 한 번 구독하고 OnDestroy에서 해제한다. 컴포넌트 비활성화는 게임 규칙을 끄지 않는다. 최초 Awake 이후에는 비활성 중에도 확정된 육체 소멸을 처리하며, 재활성화로 추가 구독하지 않는다. 처음부터 비활성인 GameObject는 Unity가 Awake를 실행하기 전까지 연결되지 않는다.

새 런의 슬롯 초기화는 계속 D가 `ResetInventory()`를 명시적으로 호출한다. 이 컴포넌트는 플레이어 상태나 HP, 공통 정지, 재시작을 소유하지 않는다.

## 폴더와 담당 경계

`Skills/`의 `SoulShift.Skills` asmdef에서는 기본 `Assembly-CSharp`에 있는 A의 플레이어를 참조할 수 없다. 따라서 연결 컴포넌트만 기본 어셈블리로 컴파일되는 `SkillsIntegration/`에 둔다. 기존 asmdef와 A 코드는 수정하지 않는다. 이 폴더도 C가 관리한다.

## 확인 방법

- Edit mode에서 `Tools → Soul Shift → Check Player Skill Loss Binding`을 실행한다. 활성 GameFlow가 없는 상태가 필요하다. Preview Scene에서 A/C의 실제 API를 호출하고, 생명주기 메서드는 명시적으로 호출한다. 성공하면 Console에 `9 checks PASS`가 표시된다. 임시 오브젝트·에셋은 정리하고 Time.timeScale·Random.state를 복원한다.
- 검사 범위: 초기 영혼·직접 교체 유지, A 초기화에서 무상실, 정지 중 두 이탈 거부, 자발 이탈 1개 상실·중복 이탈 거부, 비활성 중 붕괴·재활성화, 빈 상태 생략, HP 0 유지, D 초기화 후 새 런, 파괴 후 구독 해제.
- 이 Editor 검사는 실제 PlayerLoop·입력·붕괴 타이머를 실행하는 PlayMode 검사가 아니다. Play mode에서는 스킬을 2개 이상 저장한 뒤 자발 이탈·붕괴 0에서 각각 한 슬롯만 사라지는지, 직접 빙의와 HP 0에서 유지되는지 확인한다. `Log Skill Slots` 메뉴로 슬롯을 확인할 수 있다. 스킬 0개, 일시정지, 재시작도 확인한다.

실행 결과와 제한은 `Docs/03_QA_AND_OPEN_ISSUES.md`에 기록한다.
