# 스킬 데이터와 10슬롯 기본 구조

C 담당 작업이다. 구현 계획 단계 5 중 데이터·저장 구조와 신규 획득·재획득 레벨업을 구현한다.

## Inspector 설정

1. Project 창에서 Create → Soul Shift → Skills → Skill Definition을 선택한다. 데이터 에셋은 C의 작업 폴더에 생성해도 된다.
2. Id는 표시 이름과 별개의 고유 ID로 입력한다. 다른 스킬과 중복시키거나 실행 중 변경하지 않는다.
3. Display Name과 Icon을 설정한다. 아이콘은 비어 있어도 저장할 수 있다.
4. Levels의 Element 0~4가 레벨 1~5다. 각 레벨에 Description과 Effects를 입력한다.
5. Effects는 Effect Id와 Value로 구성된다. 효과 ID의 의미·단위·적용 순서·레벨별 밸런스는 A/B와 합의해야 한다. 이 코드는 값을 적용하지 않는다. 빈 Effects는 임시 데이터로 허용된다.

에셋을 만들면 5개 레벨이 준비된다. 레벨 배열 크기를 바꾸면 5개로 복구하므로, 크기를 줄이지 말고 각 원소를 편집한다. 효과 ID가 비었거나 레벨 안에서 중복되거나 값이 NaN/Infinity이면 저장이 거부된다.

## 저장과 조회

`SoulShift.Skills` 네임스페이스를 사용한다. 개인 확인용 Scene의 빈 GameObject에 SkillInventory를 추가한다. 공용 Scene과 Prefab 배치는 D와 협의한다.

```csharp
// 첫 빈 슬롯에 신규 스킬을 명시한 레벨로 저장한다.
bool stored = inventory.TryStore(definition, 1, out int slotIndex);
// 0~9는 유효한 슬롯이며 빈 슬롯도 true를 반환한다.
if (inventory.TryGetSlot(0, out SkillSlot slot) && !slot.IsEmpty)
{
    Debug.Log($"{slot.Definition.Id}: Lv.{slot.Level}");
}
int found = inventory.FindSlotIndex(definition.Id); // 미보유: -1
```

- `Capacity`: 10, `Count`: 보유 개수, `IsFull`: 가득 찼는지, `Slots`: 읽기 전용 조회 목록. SkillSlot은 읽기 전용 값 스냅샷이다.
- 저장 실패는 false와 slotIndex = -1을 반환하며 기존 데이터는 유지한다. null, 유효하지 않은 정의·레벨, 동일 ID, 가득 찬 인벤토리를 거부한다.
- `TryStore`는 초기 데이터 저장용 API로, 중복 ID를 거부한다. 실제 획득에는 아래 `Acquire`를 사용한다.
- `Changed`는 성공적인 저장·획득·레벨업 및 비어 있지 않은 인벤토리 초기화 후 한 번 발생한다. D는 값을 읽어 표시하고, 구독 해제도 관리한다.
- D의 새 런 시작/재시작 요청에서 `ResetInventory()`를 호출한다. 육체 교체나 컴포넌트 비활성화로 자동 초기화하지 않는다. A/B는 스킬 정의를 읽어 효과 적용을 연결한다.
- 런 데이터는 에셋에 기록하지 않으며 저장 게임 기능은 없다. SkillInventory는 육체와 별개로 유지되는 플레이어/런 오브젝트에 둔다. 오브젝트를 파괴하면 인벤토리도 사라진다.
- Inspector에 런 슬롯을 편집 가능한 데이터로 노출하지 않는다. 컴포넌트 메뉴의 `Log Skill Slots`로 10슬롯을 Console에서 확인한다.
- 다른 asmdef에서 사용할 때 `SoulShift.Skills` 참조를 추가한다. 기본 Assembly-CSharp에서는 바로 사용할 수 있다.

## 획득과 레벨업

```csharp
SkillAcquisitionResult result = inventory.Acquire(selectedSkill, out int slotIndex);
```

| 결과 | 슬롯 처리 | 호출자 처리 |
| --- | --- | --- |
| `Acquired` | 첫 빈 슬롯에 레벨 1 저장 | 획득 완료 |
| `LeveledUp` | 같은 ID의 기존 슬롯에서 1~4 → 2~5 | 레벨업 완료 |
| `ReplacementRequired` | 변경 없음, slotIndex = -1 | D가 교체 화면을 연결할 때 사용 |
| `MaxLevelPolicyRequired` | 변경 없음, slotIndex = 보유 슬롯 | 정책 미정. 자동 포기·보상·선택 완료로 처리하지 않음 |
| `InvalidDefinition` | 변경 없음, slotIndex = -1 | 잘못된 입력·정의 데이터 확인 |

- 10슬롯이 가득 차도 보유 스킬의 레벨업은 가능하다. 신규 스킬만 교체가 필요하다.
- 같은 ID의 다른 에셋을 전달해도 보유 슬롯의 원래 정의를 유지한다. ID가 같은 에셋에 다른 효과 데이터를 넣지 않는다.
- 5레벨 재획득 처리는 `EvaluateMaxLevelReacquisition` 정책 함수에 격리했다. 팀 합의 전에는 데이터와 획득 대상을 그대로 유지하는 보류 결과만 반환한다. 후보 부족 정책도 미정이다.
- 이 API는 스킬 데이터만 변경한다. 후보 생성, 빙의 이벤트 연결, 선택·교체 UI, 정지, 실제 패시브 적용은 담당별 후속 연결이다.
- A(박채연)가 빙의 성공 정보를 전달하고, C가 선택된 스킬로 `Acquire`를 호출한다. D(박서현)는 결과와 `Changed`를 이용해 UI를 표시하고 공통 정지를 관리한다. `ReplacementRequired` 자체로 화면이 열리지는 않는다.
- Inspector 추가 설정은 없다. 기존 Skill Definition의 고유 ID와 5개 레벨을 설정한다.

## 직접 확인

1. Window → General → Test Runner → EditMode에서 SoulShift.Skills.Tests를 실행한다.
2. 테스트는 10슬롯 초과 거부, ID 중복, 잘못된 입력, 레벨 데이터 대응, 공유 데이터와 개별 런 상태 분리, 변경 알림, 초기화를 확인한다.
3. 개인 확인용 Scene에서 Play에 들어가 SkillInventory의 `Log Skill Slots`로 10개 빈 슬롯을 확인한다.
4. 개인 연결 코드에서 `Acquire`를 호출한 뒤 동일 메뉴로 ID·레벨을 확인한다. 처음에는 1레벨, 같은 스킬을 4번 더 획득하면 같은 슬롯에서 5레벨이 되는지 확인한다.
5. 5레벨에서 한 번 더 호출하면 `MaxLevelPolicyRequired`이며 슬롯이 유지되는지 확인한다. 10개를 채운 뒤 신규 스킬은 `ReplacementRequired`, 보유한 1~4레벨 스킬은 `LeveledUp`인지 확인한다.
6. 비활성화 후 재활성화해도 유지되고 `ResetInventory` 후에는 비는지 확인한다. 이후 다시 획득하면 1레벨로 시작해야 한다.

교체·영혼 전환 상실·실제 패시브 적용·UI·드롭은 후속 작업이다. 팀 전체 개발 단계와 패시브 개수·수치·5레벨 재획득 정책은 미확정이다. 기존 `Docs/03_QA_AND_OPEN_ISSUES.md`의 미정 항목을 따른다.

## 이번 검증 결과 (2026-10-10)

- 런타임 코드와 테스트 코드: Unity 6000.0.82f1 제공 컴파일러와 실제 Unity/NUnit 참조로 별도 C# 컴파일 성공.
- EditMode 10개 테스트 사례: PASS. 최초 실행은 Rosetta 2 미설치로 차단되었지만 설치 후 Unity 6000.0.82f1에서 재실행해 10개 통과, 실패·스킵 0개를 확인했다. 열린 원본 에디터를 보존하기 위해 동일한 Assets/Packages/ProjectSettings 임시 복사본에서 실행했다. 결과 보고서는 `/private/tmp/soulshift-skills-editmode.xml`이다.
- 플레이 모드와 A/D 연결 검증: NOT_RUN. 팀 완료 기준 충족은 아직 확인되지 않았다.

## 획득·레벨업 검증 결과 (2026-10-10)

- Unity 6000.0.82f1 EditMode: 기존 10개 + 획득·레벨업 11개, 총 21개 PASS. 실패·스킵 0개. 원본 Assets/Packages/ProjectSettings를 복사한 임시 프로젝트에서 실행했다.
- 최초 실행의 라이선스 연결 지연은 테스트용 프로세스 정리와 실행 권한 조정 후 해소됐다. 결과 보고서: `/private/tmp/soulshift-skills-acquisition-editmode.xml`.
- 실제 빙의·선택 UI·공통 정지·재시작 Play 모드 통합: NOT_RUN.
- PR 준비 시 최신 develop `0d04d73` + #11 기능 변경으로 EditMode 21개 재검증 PASS(실패·스킵 0개). 보고서: `/private/tmp/soulshift-skills-acquisition-develop-editmode.xml`.
