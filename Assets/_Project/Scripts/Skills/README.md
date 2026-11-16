> #289 적용 안내 (2026-11-08): 플레이어는 명시적인 Lv1~10 데이터와 피해20%감소·반복주기25%증가를 사용한다. 적은 enemyLevels에 보존한 기존 Lv1~3의 모든 수치를 유지한다. 만렙을 제외한 후보를 최대5종 모두 제공하며 추첨하지 않는다. 아래의 과거5레벨/3장 관련 기록보다 Docs/01 §9의 현재 규칙이 우선한다. 사용자 지정에 따라 UI5장/10레벨 표시와 테스트UI 데이터 갱신은 D 후속이다.

# 스킬 데이터와 10슬롯 기본 구조

C 담당 작업이다. 구현 계획 단계 5 중 데이터·저장 구조, 신규 획득·재획득 레벨업, 교체·취소, 무작위 스킬 상실 API를 구현한다.

## Inspector 설정

1. Project 창에서 Create → Soul Shift → Skills → Skill Definition을 선택한다. 데이터 에셋은 `Assets/_Project/ScriptableObjects/Skills/`에 생성한다.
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
- `Changed`는 성공적인 저장·획득·레벨업·교체·상실 및 비어 있지 않은 인벤토리 초기화 후 한 번 발생한다. D는 값을 읽어 표시하고, 구독 해제도 관리한다.
- D의 새 런 시작/재시작 요청에서 `ResetInventory()`를 호출한다. 육체 교체나 컴포넌트 비활성화로 자동 초기화하지 않는다. A/B는 스킬 정의를 읽어 효과 적용을 연결한다.
- 런 데이터는 에셋에 기록하지 않으며 저장 게임 기능은 없다. SkillInventory는 육체와 별개로 유지되는 플레이어/런 오브젝트에 둔다. 오브젝트를 파괴하면 인벤토리도 사라진다.
- Inspector에 런 슬롯을 편집 가능한 데이터로 노출하지 않는다. 컴포넌트 메뉴의 `Log Skill Slots`로 10슬롯을 Console에서 확인한다.
- 다른 asmdef에서 사용할 때 `SoulShift.Skills` 참조를 추가한다. 기본 Assembly-CSharp에서는 바로 사용할 수 있다.

## 육체별 원본 후보 조회

`BodySkillCandidateCatalog`은 C가 관리하는 육체 ID → 스킬 후보 목록 데이터다.

`Assets/_Project/ScriptableObjects/Skills/Samples/BodySkillCandidates_TestKnight.asset`에 기존 테스트 육체 `test_knight`와
`Assets/_Project/ScriptableObjects/Skills/Samples/Skill_TestPlaceholder.asset`의 연결을 준비했다. Project 창에서 카탈로그를 선택하면
Bodies와 Candidates가 이미 채워져 있다. 스킬은 `test.candidate.placeholder` ID와
효과 없는 레벨 1~5 설명만 가진 연결 확인용 데이터다. 후보 1개는 테스트 예시이며,
MVP 후보 개수나 실제 기사 패시브를 확정한 것이 아니다. 실제 콘텐츠가 합의되면 교체한다.
다른 육체 ID는 아직 에셋으로 확인되지 않아 등록하지 않았다. Scene·Prefab에는 자동 배치되지 않는다.

1. Create → Soul Shift → Skills → Body Skill Candidate Catalog로 에셋을 만든다.
2. Bodies에 육체별 항목을 추가하고 Body Id에 A의 `BodyDefinition.Id`를 정확히 입력한다. 표시 이름이 아니라 대소문자까지 같은 ID를 사용한다.
3. Candidates에 기존 Skill Definition 에셋을 원하는 순서대로 연결한다. 실제 패시브 종류·수치·후보 개수는 합의된 데이터로 설정한다.

```csharp
// A의 빙의 정보에서 받은 body.Id를 전달한다. 이 카탈로그는 A 어셈블리에 의존하지 않는다.
SkillCandidateLookupResult lookup = catalog.GetCandidates(body.Id, out var candidates);
// D는 Success를 확인한 뒤 이름·아이콘·레벨 데이터를 읽는다.
// 실제 선택 확정 시 기존 inventory.Acquire(selectedSkill, out slotIndex)를 사용한다.
```

| 조회 결과 | 의미 |
| --- | --- |
| `Success` | 설정된 원본 후보 전체를 Inspector 순서대로 반환 |
| `InvalidBodyId` | null·빈 문자열·공백 또는 앞뒤 공백이 있는 ID 입력 |
| `BodyNotConfigured` | ID에 대응하는 육체 항목 없음 |
| `InvalidConfiguration` | Bodies 배열이 null이거나, 요청한 육체 ID가 중복되거나 해당 후보 배열·스킬 정의·스킬 ID에 오류가 있음 |

- `IsValid`는 카탈로그 전체를 검사하고, Inspector 편집 시 `OnValidate`가 Bodies 인덱스·육체 ID·문제 후보 인덱스를 Console 경고로 알려 준다. 조회는 요청한 ID의 중복 여부와 해당 후보 목록만 검사한다. 다른 육체의 오류·null 항목은 정상 육체 조회를 막지 않는다. 캐시를 사용하지 않아 참조 스킬이 변경되면 다음 조회에 반영된다.
- 잘못된 설정은 부분 후보를 반환하지 않는다. 모든 실패 결과의 목록은 비어 있다. 같은 스킬을 서로 다른 육체 목록에 넣는 것은 허용한다.
- 반환 목록은 배열 복사본을 감싼 읽기 전용 목록이다. 이후 Inspector 목록 편집은 이전 조회 결과에 영향을 주지 않는다. 내부 SkillDefinition은 공유 에셋 참조이므로 런타임에 수정하지 않는다. 다음 조회에서는 데이터 유효성을 다시 검사한다.
- 명시적으로 빈 Candidates는 `Success`와 빈 목록을 반환한다. 이는 후보 부족을 전달하는 데이터 상태이며, 선택 생략·자동 보상·다른 육체 후보 대체를 허가하는 게임 규칙이 아니다. 미등록·실패·후보 부족을 자동 선택 완료로 처리하지 않는다.
- 보유 스킬·5레벨 스킬도 원본 목록에 남는다. 자동 제외·추첨·정해진 개수로 자르기·부족분 채우기는 구현하지 않았다. 원본 조회 API의 동작이며, 선택 세션은 아래 #151 규칙으로 5레벨을 제외한다. 직접 `Acquire` 호출은 기존 `MaxLevelPolicyRequired` 결과를 유지한다.
- 조회는 슬롯·교체 대기·난수·정지 상태를 변경하지 않는다. 빙의 이벤트 구독, 선택 세션과 오래된 선택 무효화, D의 UI·공통 정지는 다음 연결 작업이다. 이번 에셋은 Scene에 자동 연결되지 않는다.
- 직접 확인: Test Runner → EditMode → `BodySkillCandidateCatalogTests` 실행. 제공된 샘플은 `test_knight` 하나로 조회한다. 목록 순서·두 육체 분리·미등록 ID·빈 목록·중복 ID 오류는 자동 테스트가 별도 데이터를 만들어 검사한다.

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
- 5레벨 재획득 처리는 `EvaluateMaxLevelReacquisition` 정책 함수에 격리했다. 직접 호출은 데이터와 획득 대상을 유지하는 보류 결과를 반환한다. 실제 선택 세션은 확정된 v2.6 규칙으로 5레벨을 제외하고 소진 보상을 제공한다(#151).
- 이 API는 스킬 데이터만 변경한다. 후보 생성, 빙의 이벤트 연결, 선택·교체 UI, 정지, 실제 패시브 적용은 담당별 후속 연결이다.
- A(박채연)가 빙의 성공 정보를 전달하고, C가 선택된 스킬로 `Acquire`를 호출한다. D(박서현)는 결과와 `Changed`를 이용해 UI를 표시하고 공통 정지를 관리한다. `ReplacementRequired` 자체로 화면이 열리지는 않는다.
- Inspector 추가 설정은 없다. 기존 Skill Definition의 고유 ID와 5개 레벨을 설정한다.

## 10슬롯 교체와 취소

```csharp
// Acquire가 ReplacementRequired를 반환한 뒤, 같은 selectedSkill로 시작한다.
if (inventory.TryBeginReplacement(selectedSkill))
{
    // D: PendingReplacement와 Slots를 읽어 교체 화면을 표시한다.
}

// D의 슬롯 선택 확정 시(0~9). 성공한 경우에만 선택 완료로 처리한다.
bool confirmed = inventory.TryConfirmReplacement(selectedSlotIndex, out SkillSlot replacedSkill);

// 위 확정과 별개인 취소 버튼 경로:
inventory.CancelReplacement();
```

- `Acquire`의 기존 계약은 유지한다. `ReplacementRequired`는 슬롯·대기 상태를 변경하지 않으며 자동으로 교체를 시작하지 않는다.
- `TryBeginReplacement`는 만석·유효한 미보유 스킬·기존 대기 없음 조건에서만 true를 반환한다. 슬롯과 Count는 유지하고 `PendingReplacement`만 보관한다. 다른 스킬로 바꾸려면 먼저 취소한다.
- `TryConfirmReplacement`는 현재 대기 스킬의 유효성·중복 ID·슬롯 범위·만석을 다시 검사한다. 성공 시 선택한 슬롯만 레벨 1로 교체하고 제거 전 스냅샷을 반환한다. Count는 10을 유지하며, 대기를 비운 뒤 `Changed`가 1회 발생한다. 재확정은 실패한다.
- 잘못된 확정은 false와 빈 `replacedSkill`을 반환한다. 기존 슬롯과 대기는 그대로 유지하므로 잘못된 슬롯 선택은 다시 시도할 수 있다. 에셋 자체가 잘못되었다면 취소하고 데이터를 수정한다.
- `CancelReplacement`는 새 스킬 대기만 버린다. 기존 슬롯·레벨·Count에 변화가 없으며 `Changed`도 발생하지 않는다. 여러 번 취소해도 안전하다. 빙의는 A의 소유이므로 되돌리는 호출을 하지 않는다.
- 대기 중 성공적인 저장·획득·레벨업·상실 또는 초기화가 발생하면 대기를 해제한다. 오래된 화면 선택으로 다른 상태를 덮어쓰지 않도록 D는 확정 반환값을 확인하고 화면을 갱신한다. 실패한 획득은 대기를 지우지 않는다.
- 대기 시작·취소에는 `Changed`가 발생하지 않으므로 D가 해당 명령의 결과로 화면을 열고 닫는다. 정지는 D의 사유별 공통 정지를 이용하며, 취소 시 다른 정지 사유까지 해제하지 않는다. A/D 코드와 공용 Scene/Prefab은 이번 변경에 포함하지 않는다.
- Inspector 추가 설정은 없다. 실제 효과의 제거·적용은 A/B 연결 후 검증한다.

## 무작위 스킬 상실

```csharp
// A가 육체 → 영혼 전환을 확정한 지점에서 한 번만 호출한다.
if (inventory.TryLoseRandomSkill(out int slotIndex, out SkillSlot lostSkill))
{
    Debug.Log($"Slot {slotIndex}: {lostSkill.Definition.Id} Lv.{lostSkill.Level} 상실");
}
```

- 보유 중인 슬롯만 동일한 확률로 선택하며, 레벨 1~5 모두 슬롯째 제거한다. 나머지 슬롯의 위치·레벨은 유지한다.
- 성공하면 true, 제거된 슬롯 번호와 제거 전 스냅샷을 반환한다. Count를 줄이고 슬롯을 비운 뒤 `Changed`를 한 번 발생시킨다. D는 갱신된 슬롯을 읽어 HUD에 반영한다.
- 보유 스킬이 없으면 false, slotIndex = -1, 빈 lostSkill을 반환하고 변경 알림과 난수 소비를 생략한다.
- 빈 슬롯은 다음 신규 획득 때 다시 사용한다. 잃은 스킬을 재획득하면 레벨 1부터 시작한다. 공유 SkillDefinition 에셋은 변경하지 않는다.
- 추가 Inspector 설정은 없다. A(박채연)는 붕괴 0·자발 이탈 등 **확정된 육체 → 영혼 전환마다 한 번만** 호출한다. 초기 영혼 시작·육체 간 직접 전환·매 프레임 상태 조회에서는 호출하지 않는다. 이 API는 매 호출마다 상실을 처리하므로 중복 전환 방지는 A의 확정 지점이 담당한다.
- A 이벤트 연결은 C의 별도 [PlayerSkillLossBinding](../SkillsIntegration/README.md)으로 제공한다. 기존 호출 코드와 중복 연결하지 않는다. 공용 Scene/Prefab 배치는 D와 협의하며, 실제 효과 해제는 A/B 효과 적용 시스템 연결 후 확인해야 한다.

## 직접 확인

1. Window → General → Test Runner → EditMode에서 SoulShift.Skills.Tests를 실행한다.
2. 테스트는 10슬롯 초과 거부, ID 중복, 잘못된 입력, 레벨 데이터 대응, 공유 데이터와 개별 런 상태 분리, 변경 알림, 초기화를 확인한다.
3. 개인 확인용 Scene에서 Play에 들어가 SkillInventory의 `Log Skill Slots`로 10개 빈 슬롯을 확인한다.
4. 개인 연결 코드에서 `Acquire`를 호출한 뒤 동일 메뉴로 ID·레벨을 확인한다. 처음에는 1레벨, 같은 스킬을 4번 더 획득하면 같은 슬롯에서 5레벨이 되는지 확인한다.
5. 5레벨에서 한 번 더 호출하면 `MaxLevelPolicyRequired`이며 슬롯이 유지되는지 확인한다. 10개를 채운 뒤 신규 스킬은 `ReplacementRequired`, 보유한 1~4레벨 스킬은 `LeveledUp`인지 확인한다.
6. 비활성화 후 재활성화해도 유지되고 `ResetInventory` 후에는 비는지 확인한다. 이후 다시 획득하면 1레벨로 시작해야 한다.
7. 10슬롯을 채운 뒤 신규 스킬로 `TryBeginReplacement`를 호출한다. 취소 시 기존 ID·레벨이 유지되는지, 다시 시작하고 `TryConfirmReplacement(선택한 0~9 슬롯, out ...)`를 호출하면 그 슬롯만 신규 스킬 1레벨이 되는지 확인한다. 인덱스 -1·10 또는 대기 없는 확정은 실패해야 한다.

영혼 전환 이벤트 연결은 `SkillsIntegration/`에서 제공하며, Scene 배치와 PlayMode 검증은 별도다. 교체 UI·실제 패시브 적용·드롭은 후속 작업이다. 현재 콘텐츠·수치와 최대 레벨 제외 규칙은 최신 게임 규칙 9절을 따른다. 기존 `Docs/03_QA_AND_OPEN_ISSUES.md`의 미정 항목을 따른다.

## 이번 검증 결과 (2026-10-10)

- 런타임 코드와 테스트 코드: Unity 6000.0.82f1 제공 컴파일러와 실제 Unity/NUnit 참조로 별도 C# 컴파일 성공.
- EditMode 10개 테스트 사례: PASS. 최초 실행은 Rosetta 2 미설치로 차단되었지만 설치 후 Unity 6000.0.82f1에서 재실행해 10개 통과, 실패·스킵 0개를 확인했다. 열린 원본 에디터를 보존하기 위해 동일한 Assets/Packages/ProjectSettings 임시 복사본에서 실행했다. 결과 보고서는 `/private/tmp/soulshift-skills-editmode.xml`이다.
- 플레이 모드와 A/D 연결 검증: NOT_RUN. 팀 완료 기준 충족은 아직 확인되지 않았다.

## 획득·레벨업 검증 결과 (2026-10-10)

- Unity 6000.0.82f1 EditMode: 기존 10개 + 획득·레벨업 11개, 총 21개 PASS. 실패·스킵 0개. 원본 Assets/Packages/ProjectSettings를 복사한 임시 프로젝트에서 실행했다.
- 최초 실행의 라이선스 연결 지연은 테스트용 프로세스 정리와 실행 권한 조정 후 해소됐다. 결과 보고서: `/private/tmp/soulshift-skills-acquisition-editmode.xml`.
- 실제 빙의·선택 UI·공통 정지·재시작 Play 모드 통합: NOT_RUN.
- PR 준비 시 최신 develop `0d04d73` + #11 기능 변경으로 EditMode 21개 재검증 PASS(실패·스킵 0개). 보고서: `/private/tmp/soulshift-skills-acquisition-develop-editmode.xml`.

## 무작위 상실 검증 결과 (2026-10-26)

- 런타임·테스트 코드: Unity 6000.0.82f1의 C# 컴파일러 및 실제 Unity/NUnit/.NET Standard 참조로 별도 컴파일 성공. 런타임 컴파일의 CS0649는 기존 Inspector 직렬화 필드 경고다.
- 신규 EditMode 테스트 7개 사례: 빈 상태의 무변경·알림 없음·난수 미소비, 레벨 1~5 슬롯 전체 제거·변경 후 알림·재획득, 10슬롯부터 반복 상실 중 빈 슬롯 제외·나머지 슬롯 유지·빈 자리 재사용·초기화 후 상실을 검사한다.
- Unity Test Runner 실행: BLOCKED. Assets/Packages/ProjectSettings 임시 복사본에서 실행했으나 Package Manager 소켓 생성이 `EPERM`으로 차단되어 결과 XML을 생성하지 못했다. 이번 테스트는 PASS로 처리하지 않는다.
- 직접 검증: Window → General → Test Runner → EditMode에서 `SoulShift.Skills.Tests` 실행(기존 21 + 신규 7 = 28개 사례). A 연결 후 PlayMode에서 영혼 전환 1회에 1개 상실, 0개일 때 생략, 육체 간 직접 전환 시 유지, 재시작 후 빈 상태를 확인한다.
- 실제 A/D 연결·PlayMode·빌드: NOT_RUN.

## 교체·취소 검증 결과 (2026-10-26)

- 런타임 및 테스트 코드: Unity 6000.0.82f1의 Roslyn 컴파일러와 실제 Unity/NUnit/.NET Standard 참조로 별도 컴파일 성공. 기존 Inspector 직렬화 필드 CS0649 경고 외 오류 없음.
- 신규 EditMode 10개 사례 추가(기존 28개와 총 38개): 선택 슬롯만 레벨 1로 교체·10개 유지·제거 전 데이터 반환·변경 후 알림 1회, 중복 확정 방지, 취소 및 재시도, 인덱스 -1/10, 만석·유효성·중복 ID 검사, 대기 덮어쓰기 거부, 확정 시 재검사, 레벨업·초기화·상실에 따른 대기 무효화를 다룬다.
- Unity Test Runner: BLOCKED. 원본 Assets/Packages/ProjectSettings의 임시 복사본에서 Unity CLI로 실행했지만 라이선스 IPC 연결이 실패했고 90초 제한으로 종료됐다. 결과 XML 없음. 38개 테스트를 PASS로 처리하지 않는다.
- 직접 검증: Window → General → Test Runner → EditMode에서 `SoulShift.Skills.Tests` 실행. UI 연결 후 취소 시 빙의와 기존 스킬 유지, 확정 시 선택한 슬롯만 변경, 공통 정지 사유 유지, 재시작 시 슬롯·교체 대기 초기화를 확인한다.
- 실제 A/D UI·정지·빙의 연결, PlayMode·빌드: NOT_RUN. 추가 Inspector 설정 없음.

## 런 단위 코인 관리

`CoinWallet`은 C가 소유하는 런타임 코인 잔액이다. 시작 잔액은 0이며 드롭·선택 보상 모두 같은 지갑을 사용한다.

| API | 계약 |
| --- | --- |
| `Balance` | 현재 잔액 읽기 전용 조회 |
| `TryAdd(int amount)` | 양수 전체를 더하면 true. 0·음수·int 범위 초과는 false이며 잔액과 알림에 변화 없음 |
| `Changed` | 잔액을 변경한 뒤 1회 발생. HUD는 `Balance`를 다시 읽음 |
| `ResetForNewRun()` | 새 런에서 0으로 초기화. 이미 0이면 알림 생략. 비활성 중 직접 호출 가능 |

### 배치와 D 연결

1. 플레이어 수명과 육체 교체에 걸쳐 유지되는 오브젝트 하나에 `CoinWallet`을 추가한다. 육체·드롭마다 별도 지갑을 만들지 않는다. 별도 Inspector 수치 설정은 없다.
2. D의 HUD와 이후 C의 드롭 수집기에 **같은 인스턴스**를 연결한다. HUD는 활성화 때 `Changed`를 구독하고 즉시 `Balance`를 읽어 표시하며, 비활성화 때 구독을 해제한다. 비활성 중 놓친 알림은 재활성 시 현재 잔액 조회로 복구한다.
3. D의 `GameFlow.RunResetRequested` 처리에서 `ResetForNewRun()`을 호출한다. 새 런을 시작할 때 지갑 오브젝트가 비활성이어도 호출해야 한다. 비활성인 지갑의 `OnEnable`에만 초기화를 맡기지 않는다.
4. 육체 교체·영혼 전환·정지·컴포넌트/오브젝트 비활성화는 잔액을 초기화하지 않는다. 지갑 자체를 파괴하면 런타임 잔액도 사라지므로 동일 인스턴스를 유지한다.

```csharp
// 이후 드롭 수집기에서 육체 상태와 획득 가능 여부를 먼저 판정한다.
if (wallet.TryAdd(coinAmount))
{
    // 성공한 드롭만 획득 완료 처리하고 풀로 반환한다.
}

// D의 새 런 시작/재시작 처리
wallet.ResetForNewRun();
```

- `int.MaxValue`는 저장 형식의 한계이며 게임상의 코인 상한을 정한 것이 아니다. 범위를 넘는 요청은 일부만 더하거나 수량을 자르지 않고 전체 거부한다.
- 지갑은 육체·영혼 상태를 판정하지 않는다. 영혼 상태 획득 차단은 이후 드롭 수집기가 A의 상태를 조회해 처리한다. 드롭 확률·수량은 아직 정하지 않았다.
- 이번 범위는 잔액·획득·알림·명시적 초기화 API까지다. 상점 소비·영구 저장·실제 드롭·HUD 표시·GameFlow 구독 배선은 포함하지 않는다. 공용 Scene·Prefab 및 A/D 코드는 수정하지 않았다.
- 직접 확인: Window → General → Test Runner → EditMode에서 `SoulShift.Skills.Tests.CoinWalletTests` 실행(10개 사례). 실제 D 연결 후에는 획득 즉시 HUD 갱신, HUD 재활성 시 현재 잔액 표시, 육체 교체 시 유지, 재시작 시 0, 지갑 비활성 중 재시작 후에도 0을 확인한다.

## 최대 레벨 후보 제외·소진 보상 (#151)

- `PlayerSkillSelectionBinding`의 **Empty Candidate Coin Reward**는 초기값 100이다. Awake에서 세션으로 복사되므로 변경 후 새 플레이를 시작한다. 0 이하 설정은 허용하지 않는다.
- 코인 명령은 세션 ID·소진 여부·다른 교체 요청·지갑 존재·저장 한계를 검사한다. 지급 실패는 선택을 보존한다. 완료/무효화/새 런/Dispose 이후의 입력과 지급 중 재진입은 거부한다.
- 지갑 `Changed`는 잔액 변경 후 발생한다. 구독자 예외가 나도 보상은 이미 지급됐고 세션은 완료되며 세션 `Changed`도 호출한다. 예외는 기존 지갑 계약대로 전달되므로 같은 보상을 재지급하지 않는다.
- 외부 슬롯 변경은 소진 선택도 무효화한다. 런 초기화는 기존대로 세션·지갑 각각 호출하며, 이 API는 HP·영혼 상태·정지를 별도로 소유하지 않는다.
- D #129의 `SkillSelectionController`는 아직 지갑을 직접 지급한다. 아래 API로 전환하기 전에는 현재 UI에 코인 명령의 중복/실패 처리가 적용되지 않는다. 이번 변경은 C API와 검증까지이며 실제 화면 통합은 D 후속이다. 자세한 교체 지점은 `SkillsIntegration/README.md`에 제공한다.

## 빙의 후 선택 세션 (#64)

`SkillSelectionSession`은 C의 후보 조회·선택·획득·교체 진행을 관리한다. 생성자에 기존 `SkillInventory`와 선택적 코인 보상량(기본 100, 양수)을 전달한다.
실제 빙의 연결은 `SkillsIntegration/PlayerSkillSelectionBinding`을 사용한다. A/D 코드나 공용 Scene/Prefab을 자동 변경하지 않는다.

```csharp
// D: Start 이후 binding.Session을 가져와 Changed를 구독하고 현재 상태도 즉시 읽는다.
var session = binding.Session;
// 화면을 열 때 ID를 저장한다. 버튼을 누를 때 최신 ID를 다시 읽으면 오래된 입력을 막을 수 없다.
long displayedSessionId = session.SessionId;

bool processed = session.TrySelect(displayedSessionId, candidateIndex, out var result, out int slotIndex);
bool replaced = session.TryConfirmReplacement(displayedSessionId, slotIndexToReplace, out var removed);
bool cancelled = session.TryCancelReplacement(displayedSessionId);
// 위 세 명령은 각각 선택·교체 확정·교체 취소 버튼의 별도 경로다.
// HasCoinReward일 때만 코인 카드를 표시한다. 카드 문구도 C의 값을 읽는다.
int coinAmount = session.EmptyCandidateCoinReward;
bool paid = session.TrySelectCoinReward(displayedSessionId, wallet);
// false면 지급되지 않았으므로 화면/Selection 정지를 유지하고 재시도한다.

// D: 새 런의 RunResetRequested에서 호출. 빈 인벤토리여도 반드시 호출한다.
bool reset = session.TryResetForNewRun();
```

- `SessionId`, `BodyId`, `Candidates`는 현재 제안의 정보다. 후보는 해당 육체의 원본 목록에서 보유 5레벨만 제외한 읽기 전용 스냅샷이다. 나머지 순서를 유지하며 난수를 소비하지 않는다. 육체별 풀은 기획대로 3종을 설정하고, 남은 후보가 1~2개면 그 개수만 제시한다. 원본 `catalog.GetCandidates`는 필터 없이 기존 계약을 유지한다. 에셋 참조 자체는 공유하므로 런 중 ID·정의를 변경하지 않는다.
- `Changed`는 세션 상태 변경 뒤 발생한다. HUD의 슬롯 갱신은 기존 `inventory.Changed`를 사용한다. D는 구독 해제도 담당한다. `inventory.Changed` 처리 도중에는 세션 명령이 false를 반환하므로 그 안에서 선택·초기화를 중첩 실행하지 않는다.
- `TrySelect`는 후보 인덱스만 받는다. 제안 밖의 스킬, 범위를 벗어난 인덱스, 이전 세션 ID, 완료 후 재클릭은 거부한다. 반환값 true는 처리 성공이며, 획득 완료 여부는 아래 상태와 result로 판정한다.

| State | D의 처리 |
| --- | --- |
| `Choosing` | 후보 화면 표시, Selection 정지 사유 유지 |
| `Replacing` | 기존 10슬롯·PendingReplacement 표시, Selection 정지 사유 유지 |
| `Completed` | 획득/레벨업/교체/코인 지급 완료. 화면 닫기, Selection 사유만 해제 |
| `Cancelled` | 교체 취소 완료. 빙의·기존 슬롯 유지, Selection 사유만 해제 |
| `LookupFailed` | `LookupResult`의 미등록/잘못된 ID/설정 오류 표시. 자동 완료·보상 없음 |
| `EmptyCandidatesPolicyRequired` | `HasCoinReward`가 true면 코인 카드 표시. false면 빈 설정/유효성 오류 복구 안내. 자동 지급 없음 |
| `MaxLevelPolicyRequired` | 5레벨 재획득 보류. 다른 후보 선택은 가능, 자동 포기·보상 없음 |
| `Invalidated` | 오래된 화면/입력 폐기. 소유 스킬에는 추가 변경 없음 |
| `Idle` | 새 런 초기화 상태. 후보 화면 없음 |

조회 실패·명시적 빈 설정·5레벨 보류에서도 C가 정지를 풀거나 자동 완료하지 않는다. 정상적인 비어 있지 않은 풀이 모두 5레벨이면 `HasCoinReward`를 제공하고 명시적 코인 선택 성공 때만 완료한다. D는 오류/보류 안내와 복구 동선을 연결해야 한다.
일반 후보 화면의 취소·자동 건너뛰기는 미정이므로 제공하지 않는다. 확정된 교체 취소 규칙만 제공한다.

`TryBegin(bodyId, catalog)`은 확정된 다음 빙의의 새 제안으로 기존 선택·교체 대기를 대체한다. 보유 슬롯은 유지한다.
외부 인벤토리 변경은 진행 중 선택을 `Invalidated`로 만든다. 다른 호출자가 만든 교체 대기는 덮어쓰거나 취소하지 않는다.
교체 요청마다 증가하는 `inventory.ReplacementRequestVersion`을 저장해 소유권을 확인한다. 같은 스킬 참조로 취소·재요청해도 새 요청으로 구분하며, 이전 세션의 확정·취소는 false와 `Invalidated`를 반환한다. Dispose·상태 무효화도 외부 요청을 보존한다. 요청 번호는 새 런에서도 초기화하지 않는다. 직접 `SkillInventory` API를 쓰는 호출자는 자기 요청만 확정·취소하도록 관리하고, 선택 UI는 `SkillSelectionSession` 명령을 사용한다.
`TryInvalidate(id)`는 소유 플레이어 상태 변경으로 화면을 폐기할 때 사용하며 획득·상실을 실행하지 않는다.
`TryResetForNewRun()`은 세션과 인벤토리를 함께 초기화한다. 직접 육체 전환에서 호출하지 않는다.
세션을 직접 생성한 소유자는 파괴 시 `Dispose()`를 호출한다. UI를 숨기거나 비활성화했다는 이유로 Dispose하지 않는다.

직접 검사: Test Runner → EditMode → `SkillSelectionSessionTests`. 실제 빙의·선택 UI·정지는 아래 연결 README에 따라 D 통합 후 PlayMode에서 별도 확인한다.

### PR #69 교체 요청 소유권 회귀 검사 (2026-10-27)

- 동일 스킬 취소·재요청 후 이전 세션의 확정·취소·Dispose·무효화·새 제안에서 외부 요청과 기존 10슬롯 보존, 새 요청 정상 확정, 새 런 이후 요청 번호 재사용 방지 6개 사례를 추가했다.
- Test Runner → EditMode → `SkillSelectionSessionTests` 27개 또는 전체 Skills 85개를 실행한다. Inspector 설정 변경은 없다.
- 별도 런타임·전체 테스트 코드·A/C 연결 컴파일 및 공백 검사 PASS. 임시 Unity EditMode는 라이선스 초기화 실패로 90초 타임아웃(BLOCKED, 결과 XML 없음). PlayMode·빌드 NOT_RUN. 실행 PASS와 구분한다.

## 드롭 데이터와 명시적 생성 API (2026-10-27)

`DropDefinition`, `DropSettings`, `DropItem`, `DropSystem`은 #69 선택 세션과 #70 CoinWallet을 참조하지 않는다.
이번 범위는 월드 드롭 생성까지다. 획득·코인 지급·HP 회복·자석·풀링·화면 밖 Sleep·적 사망 이벤트 구독은 후속 구현이다.
`DropItem`에는 시간 만료·자동 소비·이동 코드가 없다. 장기 잔존 시 성능 완료를 의미하지 않으며, 대량 배치 전 풀링·Sleep을 구현해야 한다.

### 개인 확인용 설정

1. Create → Soul Shift → Skills → Drop Definition으로 코인·물약 정의를 각각 만든다. Kind를 Coin/Potion으로 지정한다.
2. Amount는 드롭 오브젝트 **한 개**가 갖는 코인 지급량 또는 물약 회복 요청량(양의 정수)이다. 오브젝트 생성 개수가 아니다.
   초기 0은 미설정이므로 생성이 거부된다. 회복 상한·최대 HP 물약 소비 정책을 의미하지 않는다. Sprite는 비워도 생성되지만 화면에는 보이지 않는다.
3. Drop Settings를 생성해 Coin/Potion에 각 정의를 연결하고 Coin Probability를 팀 합의 값 0~1로 설정한다.
   초기 -1은 미설정이다. 코인 확률 p, 물약 확률 1-p로 **둘 중 하나**를 고른다. 무드롭·동시 드롭·보스 보상 정책은 추가하지 않았다.
4. 개인 확인용 GameObject에 SpriteRenderer와 DropItem을 붙이고 전용 Prefab으로 저장한다.
   **Prefab 루트를 비활성화**해 저장한다. SpriteRenderer의 정렬·크기 등은 해당 Prefab에서 설정한다.
5. 개인 확인용 빈 GameObject에 DropSystem을 추가하고 Item Prefab을 연결한다. 루트는 이동·회전하지 않고 Scale (1,1,1)로 둔다.
   생성된 드롭은 이 오브젝트의 자식이다. 육체가 바뀌어도 유지되는 월드 오브젝트에 배치한다. 공용 Scene/Prefab 배치는 D와 협의한다.

```csharp
// 이미 결정한 종류·수량의 정의로 지정된 월드 위치에 하나 생성한다.
bool created = drops.TrySpawn(coinDefinition, deathPosition, out DropItem item);
// 잡몹용 설정에서 외부 난수 sample [0,1)로 코인/물약 중 하나를 고른 뒤 하나 생성한다.
// UnityEngine.Random.value는 1을 포함하므로 그대로 전달하면 드물게 거부된다.
float sample = UnityEngine.Random.Range(0, 1 << 24) / (float)(1 << 24);
bool rolled = drops.TrySpawnFromSettings(settings, sample, deathPosition, out item);
// 명시적 새 런 요청에서 D가 호출한다. 비활성 상태에서도 호출 가능하다.
drops.ResetForNewRun();
```

- `TryChoose(sample, out definition)`은 전역 난수를 소비하지 않고 정의만 고른다. sample은 유한한 0 이상 1 미만이다.
- null·0 이하 수량·알 수 없는 종류·잘못 연결된 설정·미설정/범위 밖 확률·NaN/무한대 좌표·비활성 시스템·미지정/활성 Prefab은 false와 null을 반환한다. 기존 드롭은 유지한다.
- 정의의 종류·수량·Sprite는 생성 시 복사한다. 에셋을 나중에 바꿔도 이미 생성된 보상은 바뀌지 않는다.
- `Count`는 시스템이 생성해 아직 파괴되지 않은 드롭 개수다. 시스템 비활성화만으로 보상을 지우지 않는다.
- `ResetForNewRun()`은 자신이 생성한 드롭만 즉시 비활성화하고 제거한다. PlayMode의 실제 Destroy는 프레임 끝에 완료된다. 연속 호출은 안전하다.
- B(최호석): 사망 위치·적 종류를 전달하고 중복 사망 요청을 막는다. 일반 적·잡몹·보스 중 적용 대상은 연결 시 명시한다. 이 API는 적 종류를 추측하거나 사망 중복을 판별하지 않는다.
- D(박서현): Scene 배치·재시작 배선 담당. A(박채연): 물약 회복 API·소비 정책 협의. C: #70 병합 후 코인 지급 및 획득 연결. 이번에는 상대 시스템을 수정하지 않았다.
- 직접 확인: Test Runner → EditMode → `DropSystemTests` 실행. 이후 개인 Scene의 별도 호출 스크립트에서 위 API를 호출해 지정 위치·이미지·Count를 확인한다.
  오브젝트를 기다려도 유지되는지, 시스템을 껐다 켜도 보상이 유지되는지, 비활성 중 ResetForNewRun 후 재활성화하면 이전 드롭이 없는지 확인한다.
  현재 영혼/육체 모두 획득 기능이 없으며 자석·회복 검증은 아직 할 수 없다.

## 현재 보유 레벨 효과 스냅샷 (#103)

`SkillInventory.TryCaptureEffects(out IReadOnlyList<SkillEffectSnapshot> effects)`는
보유 슬롯의 **현재 레벨**에 설정된 효과를 독립적인 읽기 전용 목록으로 복사한다.
각 항목에는 `SlotIndex`(0~9), `SkillId`, `Level`(1~5), `EffectId`, `Value`가 있다.
슬롯 번호 순서 → 해당 레벨 Effects 배열 순서를 유지한다. 서로 다른 스킬의 동일 EffectId는
별도 항목으로 남기며 합산·곱산·단위 변환·실제 수치 적용은 하지 않는다.
빈 슬롯과 효과가 없는 유효 테스트 스킬은 항목을 만들지 않는다. 따라서 목록 길이는 스킬 개수가 아니다.

```csharp
if (inventory.TryCaptureEffects(out var effects))
{
    foreach (var effect in effects)
    {
        // A/B와 합의한 소비자가 effect.SkillId, Level, EffectId, Value를 읽는다.
        // 이 API 자체는 HP/이동/공격/정지 상태를 바꾸지 않는다.
    }
}
else
{
    // 보유 정의가 잘못되거나 파괴됨: 성공한 빈 목록과 구분해 오류를 처리한다.
    // 부분 결과를 적용하거나 이 실패를 '효과 없음'으로 간주하지 않는다.
}
```

- 인벤토리 `Changed`를 받은 뒤 재조회하면 획득·레벨업·교체 확정·상실·초기화가 반영된다.
  교체 대기 후보는 제외하며 취소는 기존 효과를 유지한다. 직접 육체 교체는 인벤토리를 초기화하지 않는다.
- 결과는 자동 갱신되지 않는다. 이전 결과는 슬롯 변경·에셋 편집/파괴 후에도 캡처 당시 ID·레벨·값을 유지한다.
  런타임 에셋 편집은 Changed를 발행하지 않으므로 이 경우도 명시적 재조회가 필요하다.
- 하나라도 파괴되거나 유효하지 않은 보유 정의가 있으면 `false`와 빈 목록을 반환한다.
  검증은 기존 SkillDefinition.TryGetLevelData와 같아 **다른 레벨의 잘못된 데이터도** 실패시킨다.
  슬롯을 자동 제거하거나 정상 슬롯만 부분 반환하지 않는다.
- 조회는 슬롯·교체 대기·이벤트·난수·원본 에셋을 변경하지 않는다. 매번 복사/할당하므로 매 프레임 호출하지 않고
  변경 시점에 조회한다. Unity 메인 스레드에서 호출한다.
- Inspector 추가 설정은 없다. SkillDefinition의 Levels Element 0~4에 기존 형식으로 효과 ID·수치를 입력한다.
  테스트의 shared/other·10 등은 검사용 데이터이며 실제 게임 효과/밸런스 합의가 아니다.
- A/B 후속: 효과 ID·단위·중첩 계산·적용 대상·영혼 상태 적용 정책·실제 HP/이동/공격 인터페이스 합의.
  D 후속: 같은 인벤토리의 Changed 구독/HUD·Scene 배선. 이번 API가 자동 적용·HUD·정지를 추가하지 않는다.

직접 확인: Test Runner → EditMode에서 `SkillEffectSnapshotTests`를 실행한다.
현재 레벨별 값·동일 ID 비합산·레벨업 전 결과 보존·교체 대기/취소/확정·상실 후 빈 슬롯·비활성 중 초기화·
에셋 변경/파괴·오류 시 전체 실패·읽기 전용/무부작용을 확인한다.
실제 패시브 적용과 PlayMode 검증은 별도다.

검증: 임시 Skills Unity 6000.0.82f1 EditMode **128/128 PASS**(신규 17, 실패·스킵 0).
C# 18개 복사본 바이트·공백·Assets GUID 검사 PASS. XML `/private/tmp/soulshift-effect-snapshot-check/editmode.xml`.
실제 효과 적용·A/B/D 통합·Scene·PlayMode·빌드 NOT_RUN.


## 코인 자석 획득 (2026-10-29)

`DropCollector`가 `DropSystem`의 코인만 자석 이동하고 `CoinWallet.TryAdd` 성공 시 한 번 지급한 뒤 제거한다.
이 절은 위 생성 API 최초 구현 당시의 “자석·코인 지급 후속” 설명을 대체한다. 물약 회복·화면 밖 Sleep·사망 이벤트 구독은 여전히 후속이다. 풀링은 아래 절을 따른다.
물약은 A의 회복 API와 최대 HP 소비 정책 합의 전까지 **이동·획득·소비 모두 하지 않는다**.

### Inspector 설정 및 연결

1. 기존 생성 절차대로 `DropSystem`과 비활성 `DropItem` 전용 Prefab을 준비한다. 코인 정의의 Amount와 Sprite를 설정한다.
2. 런 동안 유지되는 월드 오브젝트에 `CoinWallet`과 `DropCollector`를 추가한다. Collector의 Drops·Wallet에 해당 컴포넌트를 연결한다.
3. 육체를 교체해도 유지되는 `PlayerStateController` 오브젝트에 C의 `SkillsIntegration/PlayerDropCollectionSource`를 추가한다.
   Game Flow에 D의 실제 `GameFlow`를 연결하고, Collector의 Source에는 이 컴포넌트를 연결한다.
   GameFlow가 없으면 획득하지 않는다. A의 Form·CurrentBody·CurrentHp·IsGameOverRequested를 읽기만 하며 HP나 정지를 별도로 관리하지 않는다.
4. Magnet Radius(월드 유닛), Magnet Speed(유닛/초), Pickup Radius(월드 유닛)를 합의한 값으로 입력한다.
   기본값 0은 미설정으로 획득을 차단한다. 세 값 모두 유한한 양수여야 하며 Pickup Radius는 Magnet Radius 이하여야 한다.
   자동 검사용 3·1·0.1은 테스트 데이터이며 게임 밸런스 확정값이 아니다.
5. D는 새 런 초기화에서 `DropSystem.ResetForNewRun()`과 `CoinWallet.ResetForNewRun()`을 **각각** 호출해야 한다.
   Collector와 Source는 런 보상을 저장하지 않는다. 비활성 중에도 위 두 초기화 API를 호출할 수 있다.
   공용 Scene/Prefab 배치와 `RunResetRequested` 구독은 이번 변경에 포함하지 않았다.

`Update`에서 scaled `Time.deltaTime`을 사용한다. `ProcessDrops(deltaTime)`은 동일한 조건 검사를 하는 명시적 처리 API이며,
수동 호출 시에도 scaled 시간을 전달한다. 자동 Update와 동시에 별도로 호출하면 이동이 두 번 처리될 수 있으므로 한 경로만 사용한다.
2026-11-03 정책: 코인은 영혼과 살아 있는 육체 모두 이동/획득한다. 물약은 `DropCollectionSource.CanCollectPotion`이 허용하는 살아 있는 육체에서만 이동/회복 요청한다. PLAY·활성 컴포넌트 조건은 공통이며, 선택/ESC 정지, 게임 오버/클리어, 비활성화 시 현재 위치에 남고 재개하면 다시 반응한다.
2D XY 거리로 검사하고 드롭의 Z 값은 보존한다. 범위에 들어온 후에도 범위를 벗어나면 추적하지 않는다.

- 코인 지급 오버플로 시 잔액과 드롭을 보존한다. 지급 중에는 해당 드롭을 잠가 `Changed` 알림에서 다른 Collector가 재진입해도 중복 지급하지 않는다.
- `Changed`는 잔액 반영 후 발생하므로 알림 수신자의 예외가 나도 지급된 드롭을 제거한다. 예외 자체는 호출자에게 전달한다.
- 지급 알림에서 상태 변경/초기화가 일어나면 이전 드롭 목록을 안전하게 처리한다. 그 알림에서 새로 생성한 드롭은 해당 Collector의 다음 처리부터 검사한다.
- 시간 만료는 추가하지 않았다. 풀링은 아래 절에서 구현했으며 Sleep은 후속이다. TC-12/13과 장기 성능 전체 완료를 의미하지 않는다.

### 직접 확인

- Test Runner → EditMode → `DropCollectorTests` 22개, 또는 Skills 전체 133개를 실행한다.
- D와 연결한 개인 확인 Scene에서 GameFlow가 PLAY이고 플레이어가 육체일 때 코인을 생성한다. 반경 밖에서는 멈추고, 안에서는 설정 속도로 접근한 뒤 Amount만큼 잔액이 한 번 증가해야 한다.
- 코인이 이동 중일 때 자발 이탈한다. 영혼으로 전환된 뒤에도 코인 이동과 획득이 계속돼야 한다. 물약은 영혼에서 이동/소비되지 않아야 한다.
- ESC·선택 정지 및 게임 오버에서 겹쳐도 획득하지 않아야 한다. 물약은 육체/영혼 모두 현 위치에 남아야 한다.
- Collector/System을 비활성화한 상태에서도 두 ResetForNewRun을 호출한 뒤 재활성화하면 이전 드롭과 코인이 없어야 한다.
- 검증 결과와 미실행 항목은 `Docs/03_QA_AND_OPEN_ISSUES.md`의 같은 날짜 항목을 참고한다.


## 드롭 풀링 (2026-10-29, codex/drop-pooling)

이 절은 앞선 생성·자석 획득 절의 삭제/풀링 후속 설명을 대체한다.
`DropSystem`은 코인 지급 성공과 `ResetForNewRun()` 때 드롭을 파괴하지 않고 비활성 풀에 반환한다.
다음 생성은 **같은 Item Prefab에서 만든 반환 오브젝트**를 우선 재사용하고, 부족한 경우에만 Instantiate한다.
추가 Inspector 설정·Prefab 변경은 없다. 기존 비활성 DropItem 전용 Prefab과 생성/획득 API를 그대로 사용한다.

- `Count`: 획득·초기화되지 않은 월드 드롭 수. `PooledCount`: 재사용 대기 중인 비활성 드롭 수. 지급 알림 도중 예약된 오브젝트는 반환 완료 전까지 풀 수에 포함되지 않는다.
- 생성 시 종류·수량·Sprite를 새 정의에서 복사하고, 위치·회전·Prefab 크기와 DropItem 활성 상태를 다시 설정한다. 생성 후 에셋을 수정해도 해당 보상 스냅샷은 유지한다.
- 지급 실패(잔액 오버플로)는 풀에 반환하지 않는다. 영혼·정지·물약 보존 규칙도 유지한다.
- 새 런 초기화는 비활성 중에도 월드 드롭을 모두 반환한다. 지갑 초기화는 계속 별도로 호출한다. 지급 알림 중 재시작되면 지급 중인 오브젝트는 지급 처리가 끝날 때 반환한다.
- 생성 세대 번호로 이전 목록과 재사용된 새 보상을 구분한다. 지급 알림에서 재시작·다른 Collector 호출·새 생성이 겹쳐도 새 보상을 이전 보상으로 이동/지급/제거하지 않는다.
- 반환된 DropItem 참조는 나중에 다른 보상으로 재사용된다. 외부에서는 반환된 참조를 보유해 파괴·활성화·이동하지 말고 시스템 API를 사용한다. 커스텀 연출 컴포넌트의 별도 상태 초기화는 이번 범위에 포함하지 않는다.
- 풀은 해당 시스템 수명 동안 생성된 최대 동시 개수만큼 유지할 수 있다. 시간 만료·드롭 개수 제한·자동 축소·워밍업은 추가하지 않았다. DropSystem을 둔 **소유 GameObject**를 파괴하면 자식인 월드 드롭과 풀도 함께 제거된다. 컴포넌트만 제거해 정리하는 방식은 사용하지 않는다.
- 화면 밖 Sleep·카메라 연동·장기 성능 측정은 후속이다. 풀링만으로 화면 밖 활성 드롭의 처리 비용이 줄었다고 판단하지 않는다.

### 직접 확인

1. Test Runner → EditMode에서 `SoulShift.Skills.Tests` 전체를 실행한다. 신규 풀링 테스트는 DropSystemTests 5개·DropCollectorTests 4개다.
2. 개인 확인 Scene에서 같은 코인을 생성 → 획득 → 재생성한다. Hierarchy에서 동일 오브젝트가 비활성 후 재활성화되고, 새 위치와 보상 수량으로 한 번만 지급되는지 확인한다.
3. 여러 드롭을 남긴 채 새 런 초기화를 호출한다. Count=0, 드롭 비활성, 이후 생성 시 PooledCount 감소를 확인한다. 지갑 초기화도 함께 호출한다.
4. 시스템/소유 GameObject 비활성 중 초기화 후 재활성화해 이전 보상이 나타나지 않는지 확인한다. 물약은 획득되지 않고 새 런 초기화 때만 반환되어야 한다.
5. 같은 개수의 생성·초기화를 반복할 때 보관 오브젝트가 계속 증가하지 않는지 확인한다. 실제 플레이·Profiler에서의 장기 메모리/프레임 검증은 별도로 수행한다.

검증: Unity 6000.0.82f1 임시 Skills 프로젝트 EditMode **142/142 PASS**(신규 9, 실패·스킵 0).
원본과 테스트 복사본 C# 바이트 일치·공백·Assets GUID 중복 검사 PASS.
실제 Scene 통합·PlayMode·장기 Profiler 성능·빌드는 NOT_RUN이다. 보고서: `/private/tmp/soulshift-drop-pooling-check/editmode.xml`.


## 화면 밖 드롭 Sleep (2026-10-29, #98)

이 절은 앞선 “화면 밖 Sleep 후속” 설명을 대체한다. `DropCollector`의 선택적 수집 최적화이며 스킬 콘텐츠 합의와 무관하다.

- `Sleep Camera`: 실제 게임 화면을 출력하는 Camera를 직접 지정한다. Camera.main 자동 탐색이나 Renderer.isVisible을 쓰지 않으므로 Scene 뷰·다른 카메라가 수집 대상을 깨우지 않는다.
- `Sleep Margin`: 화면 경계 주변의 깨어 있을 여유 거리(월드 유닛, 0 이상). 수치는 확정하지 않았다. 드롭 중심을 이 거리만큼 확장한 월드 AABB와 카메라 절두체를 검사하므로 경계 모서리에서는 보수적으로 더 깨어 있을 수 있다. 스프라이트 크기·레이어 가시성·장애물은 판정하지 않는다.
- Camera 미지정·비활성, 음수/NaN/무한대 Margin은 Sleep만 끄고 기존 수집을 유지한다. 기존 Prefab/Scene은 참조를 지정하기 전까지 기존 동작이다.
- 화면 밖 드롭은 수집 스냅샷에서 제외된다. GameObject·렌더러를 끄거나 보상 데이터를 바꾸지 않으며, 시간 만료·풀 반환도 하지 않는다. Count에는 계속 포함된다.
- 카메라 이동·줌 또는 드롭 위치 변경을 다음 유효 수집 처리에서 다시 검사한다. 화면에 돌아와도 기존 자석 반경·육체/PLAY/생존·공통 정지 검사를 통과해야 이동·획득된다. 물약 이동·소비는 계속 보류한다.
- 화면 밖이어도 새 런 초기화 때 풀로 반환되며 재사용 시 이전 Sleep 상태를 저장하지 않는다. 지급 재진입과 생성 세대 보호는 유지한다.
- 전체 N개 드롭의 화면 판정 순회는 매 유효 처리마다 남는다(O(N)). 화면 밖 드롭의 수집 스냅샷·후속 자석/획득 작업을 줄이며, 공간 인덱스·저빈도 깨우기·장기 성능 수치는 이번 범위가 아니다. 렌더링은 Unity의 기존 컬링을 따른다.

### Inspector 및 직접 확인

1. 기존 자석·풀링 설정을 유지하고 DropCollector의 Sleep Camera에 실제 게임 카메라를 지정한다. 공용 Scene 배치와 카메라 참조 연결은 D(박서현) 담당이다. C는 상대 코드·공용 Scene/Prefab을 수정하지 않았다.
2. Sleep Margin은 팀에서 정한 여유 거리로 입력한다. 화면 밖 자석 획득이 필요하면 해당 범위를 포함하도록 Margin을 조정한다. 작은 값은 화면 경계 밖 자석 이동을 멈출 수 있다.
3. 테스트용 코인을 화면 밖에 놓고, 수집 위치를 코인 근처에 두어도 보상·위치·Count가 유지되는지 확인한다. 게임 카메라를 코인 쪽으로 옮기면 이동·획득돼야 한다. Scene 뷰에서 보이는 것만으로 깨어나면 안 된다.
4. 일시정지에서는 카메라가 돌아와도 획득하지 않고 PLAY 복귀 때 재개되는지 확인한다. 코인은 영혼에서도 획득하고, 물약은 영혼에서 그대로 남아야 한다.
5. 화면 밖 드롭을 둔 상태로 새 런 초기화하고 같은 인스턴스를 화면 안에 재생성해 정상 획득되는지 확인한다. Camera 참조 제거/비활성화 후에는 기존 수집 방식이어야 한다.
6. Test Runner → EditMode에서 `SoulShift.Skills.Tests`를 실행한다. 실제 Scene 통합·PlayMode·장기 Profiler·빌드는 별도다.

검증: Skills 임시 복사본 Unity 6000.0.82f1 EditMode 155/155 PASS(신규 Sleep 13개, 실패·스킵 0). C# 19개 원본/복사본 바이트 일치. XML `/private/tmp/soulshift-drop-sleep-check/editmode.xml`. 실제 Scene 통합·PlayMode·장기 Profiler·빌드 NOT_RUN.


## 물약 수집 요청 계약 (#101, 2026-10-29)

이 절은 앞선 “물약 이동·획득·소비 모두 보류” 설명을 **외부 수신기를 연결한 경우에만** 대체한다. 실제 HP 회복은 구현하지 않았다. 미연결 상태의 기존 동작은 유지된다.

- `PotionReceiver`는 C가 제공하는 추상 MonoBehaviour다. A(박채연)가 동일 플레이어의 HP 시스템에 요청을 전달하는 파생 컴포넌트를 구현한다. `TryReceivePotion(int amount)`에는 생성 당시의 양의 회복 요청량 스냅샷을 전달한다. C는 HP·회복 상한을 저장하거나 변경하지 않는다.
- `true`는 외부에서 물약 수락을 확정했다는 뜻이며 해당 드롭은 한 번만 풀에 반환된다. `false`는 HP 등 외부 상태 변경 없이 거절했다는 뜻이며 드롭을 남겨 다음 유효 처리에서 재시도한다. 최대 HP에서의 소비 여부는 A의 정책 합의 후 수신기가 판단한다.
- 수신기가 없거나 비활성이면 물약은 이동·소비하지 않는다. 연결 후에는 코인과 같은 자석 수치·XY 이동/Z 보존·육체/PLAY/생존 gate·화면 밖 Sleep을 따른다. 거절된 물약은 현재 위치에 남는다. 미정 자석 수치를 새로 지정하지 않았다.
- 요청 중 다른 Collector가 재진입해도 동일 물약은 중복 요청되지 않는다. 회복 콜백에서 새 런 초기화/새 드롭 생성이 일어나도 이전 요청이 새 드롭을 회수하지 않는다. 요청 후 영혼으로 바뀌면 남은 물약 처리를 건너뛰고 코인은 계속 처리한다. 정지되면 모두 중단한다.
- 수신기 구현은 회복 확정 후 알림 예외가 바깥으로 나오지 않도록 처리해야 한다. **수신기 호출이 예외를 던지면 회복 여부를 확정할 수 없으므로 중복 회복 방지를 위해 해당 물약을 회수하고 예외는 전파한다.** 예외 후 자동 재요청하지 않는다. 이는 최대 HP 소비 정책과 별개인 오류 처리 계약이다.

### Inspector와 직접 확인

1. D(박서현)가 기존 Collector의 Drops/Wallet/Source 및 합의한 자석 수치를 연결한다. 기존 `IsConfigured` 조건상 Wallet도 여전히 필요하다.
2. A가 구현한 동일 플레이어의 `PotionReceiver` 파생 컴포넌트를 Collector의 **Potion Receiver**에 연결한다. 기본 참조는 비어 있으므로 이 PR만으로 실제 회복이 켜지지는 않는다.
3. 수신기 미연결/비활성 상태에서는 코인만 수집되고 물약이 남는지 확인한다. 유효 수신기를 연결한 육체/PLAY 상태에서는 성공 요청 한 번 후 물약만 풀에 반환되는지 확인한다.
4. 수신기가 false로 거절하면 HP·드롭이 소비되지 않고 다시 수락할 때 획득되는지 확인한다. 영혼·정지·게임 오버와 화면 밖에서는 요청이 없어야 한다. 재시작 후 이전 드롭·요청이 남지 않는지 확인한다.

### 검증과 후속

- Unity 6000.0.82f1 임시 Skills 프로젝트 EditMode **165/165 PASS**(신규 10, 실패·스킵 0). 수신기 대역으로 요청량 스냅샷·Z 보존·풀 반환 1회·거절 후 재시도·비활성·영혼/정지·재진입·성공/거절 중 초기화·예외·상태 변경·Sleep 회귀를 검사했다.
- 원본 C# 20개와 검사 복사본 바이트 일치, 공백·Assets GUID 중복 검사 PASS.
- 실제 A 회복 수신기·HP 통합·Scene·PlayMode·장기 Profiler·빌드 **NOT_RUN**. A 회복 상한/최대 HP 소비 정책·D 배치/재시작 배선·B 사망 전달은 후속이다. TC-12/13 전체 완료로 표시하지 않는다.

## 획득 완료 알림 (#110)

`DropSystem.Collected`는 코인 지급 또는 물약 수신기가 `true`를 반환하고,
드롭을 목록에서 제거해 풀로 반환한 뒤 한 번 발생한다. 연출 소비자는
`DropCollectionSnapshot.Kind`, `Amount`, `Position`을 읽어 획득 이펙트·효과음을 연결한다.
`Amount`는 생성 당시의 지급/회복 **요청량**이며 물약의 실제 HP 증가량이 아니다.
`Position`은 자석 이동 후 획득 판정 시점의 월드 좌표(Z 포함)다.
지급 콜백에서 위치를 바꿔도 그 이전 좌표를 유지한다.

```csharp
// D/연출 소비자의 OnEnable에서 구독, OnDisable에서 해제한다.
drops.Collected += OnDropCollected;
// ...
drops.Collected -= OnDropCollected;

void OnDropCollected(DropCollectionSnapshot collected)
{
    // collected.Kind에 맞는 연출을 collected.Position에 재생한다.
    // 보상은 이미 처리됐다. 여기서 코인 지급/회복을 다시 요청하지 않는다.
}
```

- 값 형식에 종류·수량·좌표만 복사한다. DropItem/정의 에셋 참조가 없으므로
  풀 재사용·에셋 편집·파괴 후에도 보관한 값은 유지된다.
- 코인 오버플로, 물약 거절/미연결/비활성, 영혼·정지·화면 밖 Sleep,
  새 런 정리만으로는 알리지 않는다. 지급 요청이 예외로 끝나면 기존 중복 방지대로
  드롭을 반환하지만 성공 여부를 확인할 수 없어 완료 알림은 생략한다.
- 지급 콜백·풀 반환 중 `ResetForNewRun()`이 호출되면 이전 런 알림을 생략한다.
  Collected 구독자가 초기화하면 남은 구독자에게도 이전 런 알림을 전달하지 않는다.
  구독 목록은 런 초기화로 자동 삭제하지 않으므로 소비자가 수명을 관리한다.
- 구독자 예외는 각각 `Debug.LogException`으로 기록하고 다음 구독자를 호출한다.
  이미 확정된 지급·풀 반환은 유지된다. 연출 콜백은 예외 없이 짧게 처리한다.
- 콜백에서 새 드롭을 생성하거나 다른 Collector를 실행할 수 있으나, 새 보상의
  알림은 별개의 획득이다. 같은 Collector의 처리 중 재호출은 기존 규칙대로 무시한다.
- Inspector 추가 설정 없음. 기존 DropSystem·Collector 배선을 사용한다.
  D(박서현): Scene·연출 소비자 구독 수명 연결. C: 연출 에셋과 재생 구현 후속.
  A(박채연): 실제 물약 회복 수신기·회복 상한 정책 후속.
  실제 이펙트·효과음·공용 Scene/Prefab·상대 담당 코드는 이번 변경에 포함하지 않는다.

직접 확인: Test Runner → EditMode → `DropCollectorTests.CollectionEvent_` 사례를 실행한다.
성공 시 1회, 거절 후 재시도, 풀 재사용, 재시작·재진입·구독 해제와 예외 격리를 확인한다.
실제 Scene에서의 연출·PlayMode·빌드 검증은 별도다.

검증: Unity 6000.0.82f1 임시 Skills EditMode **196/196 PASS**(신규 14, 실패·스킵 0).
C# 24개 원문/복사본 바이트·Assets GUID 중복·공백 검사 PASS.
XML `/private/tmp/soulshift-drop-event-check/editmode.xml`. 실제 연출·Scene 통합·PlayMode·빌드 NOT_RUN.

## 획득 연출 실제 에셋 초기안 (#178, 2026-11-02)

`Assets/_Project/Prefabs/Drops/DropSystemWithFeedback.prefab`은 기존 C DropSystem Prefab을 기반으로 한 **별도 Variant**다. 같은 루트의 DropSystem·DropCollectionFeedback과 전용 파티클2개·AudioSource·코인/물약 클립을 내부 연결했다. 기존 DropSystem/DropItem Prefab, 드롭 정의/확률/수량은 변경하지 않는다. 실제 HP 수신기가 없는 물약은 기존대로 획득되지 않는다.

| 에셋/설정 | 초기안 |
| --- | --- |
| CoinPickupParticles | 금빛 사각 조각, XY 평면으로 퍼짐 |
| PotionPickupParticles | 청록빛 사각 조각, XY 평면으로 퍼짐 |
| 두 파티클 | World 공간, 자동방출/Play On Awake 없음, 획득당6개, 수명0.2~0.35초, 종류별 최대64개 |
| DropPickupParticles.mat | URP Particles/Unlit, 알파 투명, 정렬 순서30 |
| SoulSFX_CoinPickup_v1.wav | 0.16초, 짧은 금속성 상승음 |
| SoulSFX_PotionPickup_v1.wav | 0.24초, 부드러운 상승음 |
| PickupAudio | 전용2D OneShot, Play On Awake/Loop 없음, Volume0.25, Priority160 |

색/개수/수명/크기/속도/정렬/볼륨은 **Inspector에서 조정할 초기 연출안**이며 게임 보상량과 무관하다. Audio/Skills의 두 WAV는 외부 녹음·샘플 없이 사인파와 엔벨로프로 로컬 합성했다. Mono PCM16/44100Hz, 개별 파일 peak0.45·시작/끝0으로 만들고 Unity는 PCM/Decompress On Load로 임포트한다. 이는 개별 파일 검사이며 최종 게임 믹스의 음량 검증을 뜻하지 않는다.

D 연결:

1. 기존 Main의 DropSystem 대신 새 Variant **하나만** 사용하고, 기존 Collector·사망 드롭 요청·RunInventoryReset의 `DropSystem` 참조를 이 루트 컴포넌트로 맞춘다. 기존 시스템을 동시에 남겨 중복 생성/구독하지 않는다. 공용 Scene/Prefab은 이 변경으로 자동 수정되지 않는다.
2. Collector의 Source/Wallet/자석값/카메라 및 물약 수신은 기존 연결을 유지한다. 이 Prefab은 Collector·HP 수신기·GameFlow를 추가하지 않는다.
3. 새 런 정리에서 `drops.ResetForNewRun()`과 함께 **`drops.GetComponent<DropCollectionFeedback>()?.ResetForNewRun()`**을 호출한다. 기존 D RunInventoryReset은 피드백 호출을 아직 포함하지 않는다. C가 HP·공통 정지/런 상태를 중복 소유하지 않는다.
4. 자식 PickupAudio의 Output을 D의 SFX 믹서에 연결하고, 공통 Pause 오디오 정책을 적용한다. 믹서 참조는 기본 미지정이며 이 에셋만으로 전체 Pause 음향 처리를 완료하지 않는다.
5. 개인 확인 Scene에서 코인/수락된 물약을 획득해 종류별 색·소리, 거절 시 무연출, 연속 획득 시 입자 상한, 재시작 시 이전 연출 정리, 실제 게임 배경 위 가독성을 확인한다.

자동 검사: Test Runner → PlayMode → `DropFeedbackAssetTests`. 실제 새 Prefab/클립/머티리얼의 참조, 원본 DropSystem 의존성, 코인/물약 분기, 물약 거절, 방출 상한/재사용, 초기화/재구독, 실제 수명 소멸과 WAV 비무음/peak/끝점·엔진 재생 상태를 검사한다. 물약 테스트 수신기는 계약 확인용이며 실제 HP 정책이 아니다.

URP 확대 렌더 미리보기는 개별 파티클의 색/투명도/형태 확인용이다. **실제 Main 배치/화면 가독성·청취·믹스·공통 Pause 음향·15분 Profiler·Windows 빌드는 NOT_RUN**이다.

## 획득 파티클·효과음 연결 (#114)

`DropCollectionFeedback`은 #111의 `DropSystem.Collected`를 구독하는 C 소유 연출 컴포넌트다. 보상 지급·HP·UI·정지 상태는 관리하지 않는다. 성공하고 풀에 반환된 드롭의 복사된 위치·종류만 사용한다. 거절·영혼/정지 gate·이전 런 억제는 기존 수집 계약을 따른다. #111을 먼저 병합해야 한다.

Inspector 설정과 직접 확인:

1. 개인 테스트 오브젝트에 `DropCollectionFeedback`을 추가하고 `Drops`에 수집을 담당하는 `DropSystem`을 연결한다. C 전용 연출 오브젝트로 준비하며, 공용 Scene 배치는 D와 협의한다. `Drops` 교체는 컴포넌트를 끈 뒤 수행하고 다시 켠다.
2. `Coin Particles`·`Potion Particles`에 **획득 연출 전용** ParticleSystem을 각각 연결한다. `Simulation Space = World`, `Play On Awake = Off`, `Emission = Off`, `Looping = On`, `Stop Action = None`으로 설정한다. 활성 오브젝트를 사용하며 Start Lifetime·색·크기·머티리얼·정렬 레이어는 C가 에셋에 맞춰 조정한다. 다른 연출과 공유하지 않는다. Sub Emitters/자식 파티클 재생은 이 컴포넌트의 기능 범위가 아니다.
3. `Particles Per Collection`은 획득 1회당 방출 개수다(초기 1, 게임 보상량과 무관). 0 이하는 방출하지 않는다. `Max Particles`로 동시에 남을 수 있는 파티클 수를 조정한다. 매 획득마다 오브젝트를 생성하지 않고 같은 시스템에 방출하며 기존 파티클·Emitter Transform은 이동하지 않는다. Local/Custom 공간 또는 비활성 시스템은 건너뛴다. [Unity EmitParams.position API](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/particlesystem/emitparams/position)를 사용한다.
4. `Audio Source`에 획득음 **전용** AudioSource를 연결하고 Play On Awake를 끈다. Coin Clip·Potion Clip을 지정한다. 소스의 볼륨·Spatial Blend·D의 SFX 믹서 연결을 Inspector에서 정한다. 소스·클립 미지정 또는 소스 비활성 시 소리만 생략한다. 클립 파일·실제 아트는 이번 PR에서 추가하거나 확정하지 않는다. 이 경로는 수집 위치를 AudioSource 위치로 옮기지 않으므로 HUD 획득음에는 2D 소스를 사용한다.
5. 코인·수락된 물약을 획득해 종류별 파티클과 소리를 확인한다. 물약 거절·코인 오버플로에는 새 연출이 없어야 한다. 영혼에서는 코인 획득 연출만 발생해야 한다. 여러 위치에서 연속 획득해 이전 파티클이 새 위치로 끌려가지 않는지 확인한다.
6. D는 새 런 정리에서 `DropSystem.ResetForNewRun()`과 함께 `feedback.ResetForNewRun()`을 호출한다. 후자는 전용 파티클과 하위 시스템을 정지·삭제하고 전용 AudioSource의 재생을 멈춘다. 비활성 중에도 명시적으로 호출할 수 있다. 컴포넌트 비활성화도 구독 해제·연출 정리를 수행하며, 재활성화 시 한 번만 다시 구독한다. 일반 Pause의 믹서·오디오 정지는 D의 공통 규칙을 따른다.

자동 검사는 Test Runner → PlayMode → `DropCollectionFeedbackTests`에서 실행한다. Skills만 복사한 임시 프로젝트에서 동작을 검사하며, 실제 아트·청취·메인 Scene·빌드 검증은 별도다. Inspector 미연결 상태에서도 보상은 정상 처리된다.

검증(2026-10-30): 임시 Unity 6000.0.82f1 Skills EditMode **196/196 PASS**, 신규 PlayMode **16/16 PASS**(실패·스킵 0). 오디오는 생성 무음 클립으로 AudioSource 재생·정지·종류 분기를 검사했다. 실제 효과음 청취·아트 육안·메인 Scene/공통 Pause/새 런 통합·장기 Profiler·빌드 **NOT_RUN**. 상세 경과는 QA 기록을 참고한다.


## Mob_ShadowA 드롭 에셋 연결 (2026-11-02, #145)

- `Assets/_Project/Data/Drops/DropSettings_MobShadowA.asset`을 A의 `Mob_ShadowA` → `MobDropOnDeath.dropSettings`에 연결한다. 잡몹의 AI·HP·사망 처리는 바꾸지 않는다.
- 같은 폴더의 `Drop_Coin.asset`·`Drop_Potion.asset`이 1개당 지급량·회복 요청량과 Sprite를 소유한다. 초기값은 **처치마다 1코인 확정 + 20% 확률로 HP 5 물약 추가**다(정원엽 수정, 2026-11-02). 물약이 나오면 코인과 물약이 각각 하나씩 같은 사망 위치에 생성된다. 이후 Inspector에서 수정할 수 있다. DropSettings의 Policy는 Coin And Optional Potion, Potion Probability는 0~1 단위인 0.2다. 지급량·회복 요청량은 각 DropDefinition의 Amount를 수정한다. 이미 생성된 드롭은 생성 당시 값 스냅샷을 유지하고 새 드롭부터 변경값을 쓴다.
- `Drop_Coin.asset`·`Drop_Potion.asset`의 Sprite는 같은 폴더의 `Coin_Pixel_v1.png`(금빛 코인)·`Potion_Pixel_v1.png`(붉은 HP 물약)를 사용한다. 정원엽이 생성·정리한 16×16 투명 픽셀 이미지이며, 내장 이미지 생성 도구로 단순화한 뒤 실제 16px 격자에서 색과 알파를 정리했다. 코인은 9색, 물약은 11색이며 외부 이미지 원본을 사용하지 않았다. 32 PPU·Point·압축 없음·Mip Maps Off·Clamp·Full Rect다. 원본 캔버스의 월드 크기는 이전과 같은 0.5×0.5 유닛이다.
- 기존 `Placeholder_Coin.asset`·`Placeholder_Potion.asset`은 보존하지만 두 DropDefinition은 새 PNG를 참조한다. 드롭 지급량·확률·자석 값·HP 정책·획득 연출은 이 이미지 교체로 바뀌지 않는다.
- 교체 검증(2026-11-02): Unity 6000.0.82f1 실제 Sprite/임포트/XY 크기/생성·풀 재사용 35항목 및 기존 `MobShadowDropTests` PlayMode 8/8 PASS. 임시 독립 Scene의 URP 렌더에서 원본 크기·확대 모습을 확인했다. 실제 Main 육안 플레이·빌드는 별도 검증 대상이다.
- `Assets/_Project/Prefabs/Drops/DropItem.prefab`은 루트가 비활성인 풀 템플릿이다. 비활성 상태를 유지한다. `DropSystem.prefab`에는 이 템플릿이 연결돼 있다.

### D가 메인 Scene에 연결할 항목

1. `DropSystem.prefab`을 런 수명 동안 유지되는 월드 루트에 **한 개만** 배치한다. 잡몹마다 추가하지 않는다. 현재 `MobDropOnDeath`는 활성 DropSystem을 검색한다.
2. 플레이어의 `DropCollector`에 이 DropSystem, 기존 HUD와 같은 CoinWallet, C의 PlayerDropCollectionSource를 연결한다. 상태 Source의 GameFlow도 명시적으로 연결한다. 자석 반경·속도·획득 거리는 팀이 정한 값을 입력한다(이 Prefab은 Collector를 중복 생성하지 않는다).
3. 물약 실제 회복은 A의 PotionReceiver 구현을 연결한다. 미연결 물약은 이동·소비되지 않고 남는다. 최대 HP 소비·회복 상한은 별도 합의 항목이다.
4. 새 런에서 `DropSystem.ResetForNewRun()`을 호출한다. 기존 스킬·지갑·선택 초기화 요청과 함께 D가 배선한다. 시스템 비활성화만으로 보상을 지우지 않는다.
5. `Mob_ShadowA`를 SpawnSettings 생성 목록에 등록하는 것은 D의 #144다. 이번 작업은 생성 목록·공용 Scene을 수정하지 않는다.

### 직접 확인

- Scene에 DropSystem을 배치한 뒤 Play 모드에서 `Tools/SoulShift/Mobs/Spawn Shadow Mob A Near Player (Play Mode)`로 잡몹을 생성하고 처치한다. 처치 위치에 코인이 항상 남고, 20% 확률로 물약도 추가되며 시체는 생기지 않아야 한다. 같은 위치에 겹쳐 생성될 수 있으므로 DropSystem 자식 목록도 확인한다. 물약 경로를 확실히 검사하려면 Potion Probability를 잠시 1로 바꿨다가 0.2로 복원한다.
- 육체와 영혼 상태 모두 코인에 접근해 지갑 지급 후 사라지는지 확인한다. 물약은 영혼에서 이동·소비되지 않아야 하며 A 수신기를 연결한 육체에서 별도로 확인한다.
- 새 런 초기화 후 이전 드롭이 사라지고, 새 잡몹 처치로 새 보상을 만들 수 있는지 확인한다.

기존 Coin Or Potion 정책과 단일 결과 API `TryChoose`·`TrySpawnFromSettings`는 유지한다. 새 정책에서는 두 보상을 지원하는 `TryChooseRewards`·`SpawnRewardsFromSettings`를 사용한다. 단일 결과 API는 새 정책을 거부해 물약을 조용히 누락하지 않는다. `SpawnRewardsFromSettings`의 반환값은 실제 생성에 성공한 개수(0~2)이며, 첫 생성 콜백 중 새 런 초기화가 발생하면 이전 런의 추가 물약을 생성하지 않는다. 생성은 각 보상별로 처리하므로 콜백이 시스템을 비활성화하면 코인만 생성될 수 있다. 일괄 재시도하지 않는다.

메인 Scene 배치·육안 플레이·실제 HP 회복·수치 체감·장기 Profiler·빌드는 후속이다. 자동 검사는 실제 에셋 참조·추가 물약 확률 경계·실제 사망 시 코인 단독/코인+물약과 제거 후 잔존·새 런 풀 재사용을 대상으로 한다.

## 물약 생성 시점부터 페이드아웃 (2026-11-05 사용자 확정)

- 모든 물약은 생성 즉시 **10초(게임 시간) 동안 알파를 1→0으로 선형 감소**시키고, 0이 되면 풀로 반환해 사라진다. 플레이어 접근·회복 시도 여부와 무관하다. 코인은 이 수명 제한을 적용하지 않는다.
- 만피일 때는 `CanCollectPotion=false`이므로 물약을 끌어오거나 먹지 않는다. 만피·영혼·수신기 미연결·화면 밖에서도 물약 수명은 흐른다. 피해 후에는 남은 수명 동안 이동·획득할 수 있고, 회복이 수락되면 즉시 소비된다.
- 수신기 거절·반복 접근·자석 이동은 생성 당시 타이머를 초기화하지 않는다. 풀 재사용·새 런 초기화 때 색과 수명을 복원한다. 자연 소멸은 `Collected` 알림·획득 효과·소리를 내지 않는다.
- 시간은 `DropSystem.Update`의 `Time.deltaTime`을 사용하므로 일시정지·선택 정지 중에는 멈춘다. Inspector `potionFadeSeconds`(기본 10)로 조정하며 이전 `rejectedPotionFadeSeconds` 값은 `FormerlySerializedAs`로 보존한다.
- 이 절은 앞선 개발 이력 중 물약의 영구 보존 및 회복 거절 시 페이드 시작 설명을 대체한다. A의 HP 값은 읽기만 하며 회복·상한은 기존 수신기를 따른다.

## 상점 구매·보유·숫자키 슬롯 (#414, 01 §18.1)

`ShopInventory`가 한 판의 상점 구매 상태를 소유한다. 플레이어의 `CoinWallet`과 같은 오브젝트에 두며(`Tools > SoulShift > Main > Apply Shop Inventory To Main`이 Main에 붙인다), 새 판 초기화는 `RunInventoryReset`의 `shop` 참조로 호출된다.

- **상품 데이터:** Inspector `products`(`ShopProduct` 목록). 비우면 01 §18.1 가격표 기본 7종(체력 포션 50·순간이동 70·최대 체력 증가 100·쉴드 120·메테오 160·얼리기 200·부활권 1,000)을 쓴다. 부활권 외 가격과 `amount`·`durationSeconds` 수치는 첫 플레이테스트 시험값이다.
- **구매:** `TryPurchase(id)`. 코인 부족·종류당 5개 보유 한도·슬롯 6칸 가득(새 종류)·최대 체력 증가 5회 한도에서는 거부하고 코인을 차감하지 않는다. 결과는 `ShopPurchaseResult`.
- **슬롯:** 슬롯을 쓰는 상품(체력 포션·순간이동·쉴드·메테오·얼리기)은 비어 있는 가장 앞 번호에 놓고 같은 종류는 수량으로 센다. 기존 번호는 바꾸지 않고, 0개가 되어 비워진 번호는 재사용한다. 부활권·최대 체력 증가는 슬롯을 쓰지 않는다.
- **효과 연결(각 상품 담당):** `SetUseEffect(id, Func<bool>)`로 효과를 등록한다. 효과가 실제로 쓰였으면 true(수량 -1), 막혔으면 false(수량 유지: 만피 포션·영혼 상태·지속 중 쉴드). 등록하지 않은 아이템은 `NoEffect`로 수량을 유지한다. 순간이동처럼 공간이 없어도 소비하는 아이템은 true를 돌려준다.
- **최대 체력 증가(A):** 구매 성공 때 `Purchased` 이벤트가 오고, 누적량은 `MaxHealthBonus`로 읽는다. 같은 판의 모든 육체에 적용하고 새 판 초기화 때 0이 된다.
- **부활권(A):** 영혼 제한 시간 만료 처리에서 `TryConsumeResurrectionTicket()`을 호출한다.
- **환경 공격(#423):** 보스 상자 보상은 `TryGrant(itemId)`로 같은 슬롯 풀에 넣는다(코인 없음).
- **입력·HUD:** `SkillsIntegration/ShopSlotInput`이 숫자키 1~6을 `TryUseSlot`으로 잇고, GameFlow가 PLAY(히트스톱 아님)일 때만 받는다. `UI/ShopItemSlotsHud`가 HUD 하단 `ItemSlots/Item_1~6`의 아이콘·수량을 갱신한다. 아이콘 에셋이 없는 상품은 `placeholderTint` 색 칸으로 보이며 이는 임시 표시다.
- **직접 확인:** Test Runner EditMode `SoulShift.Skills.Tests.ShopInventoryTests`·`CoinWalletTests`, PlayMode `SoulShift.UI.Tests.ShopSlotsPlayModeTests`. 상점 패널(#413)·상품 효과(#415~#420)가 연결된 뒤 실제 구매→슬롯→숫자키 사용을 Main에서 확인한다.
