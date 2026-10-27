# SOUL SHIFT QA와 미정 사항

구현 완료 여부와 기획 미정 항목을 한곳에서 관리한다. 게임 규칙은 [01_GAME_SPEC.md](01_GAME_SPEC.md)를 따른다.

## 1. 반드시 통과할 MVP 검사

### 게임 흐름

- [ ] 타이틀에서 시작하면 `PLAY`로 전환되고 영혼 상태로 시작한다.
- [ ] ESC로 일시정지하면 게임 시간, AI, 보스 타이머, 붕괴가 모두 멈춘다.
- [ ] 상점은 화면 진입과 타이틀 복귀가 가능하며 구매 기능은 없다.
- [ ] 게임 오버·클리어 후 재시작하면 모든 런 데이터와 월드 오브젝트가 초기화된다.

### 플레이어와 전투

- [ ] WASD 조합으로 8방향 이동과 방향 표시가 정상이다.
- [ ] 육체가 공격받으면 HP만 감소하고 붕괴는 변하지 않는다.
- [ ] 육체 HP 0에서 영혼 전환 없이 즉시 게임 오버된다.
- [ ] 영혼은 공격·넉백·상태 이상을 무시한다.
- [ ] 영혼은 일반 장애물과 적을 통과하지만 맵 경계는 통과하지 못한다.
- [ ] 영혼의 약한 자동 공격으로 일반 적에게 피해를 줄 수 있다.
- [ ] 영혼으로 60초 동안 빙의하지 못하면 게임 오버된다.
- [ ] 4종 육체의 기본 공격 방식이 서로 구분된다.

### 빙의와 붕괴

- [ ] 일반 적 시체가 10초 동안 남고 물리 충돌은 없다.
- [ ] 여러 시체 중 가장 가까운 유효 시체에 빙의한다.
- [ ] 보스와 잡몹에는 빙의 안내가 없고 E 입력도 무시된다.
- [ ] 육체→육체 직접 빙의 시 기존 몸이 사라지고 스킬은 유지된다.
- [ ] 새 육체는 최대 HP와 붕괴 100으로 시작한다.
- [ ] 붕괴는 육체 상태에서 약 2분 동안 100에서 0으로 감소한다.
- [ ] 붕괴 0과 자발 이탈은 몸 소멸·스킬 1개 상실·영혼 전환을 한 번만 실행한다.
- [ ] 붕괴 감소에 따라 시야 마스크가 플레이어의 화면 좌표를 따라간다.

### 능력

- [ ] 빙의 후 능력 선택 중 전체 플레이가 정지한다.
- [ ] 동일한 1-4레벨 스킬 재획득 시 같은 슬롯에서 1레벨 오른다.
- [ ] 10슬롯이 찬 상태에서 미보유 스킬을 얻으면 교체 화면이 열린다.
- [ ] 교체를 취소하면 빙의와 기존 스킬은 유지되고 새 스킬만 포기한다.
- [ ] 영혼 전환 시 무작위 스킬 하나를 슬롯째 잃는다.
- [ ] 적과 플레이어의 같은 스킬은 같은 효과와 수치를 사용한다.

### 적과 드롭

- [ ] 적이 카메라 밖, 맵 경계 안의 유효 위치에 생성된다.
- [ ] 잡몹은 사망 즉시 사라지고 코인 또는 물약을 드롭한다.
- [ ] 드롭은 시간으로 사라지지 않는다.
- [ ] 육체 상태에서만 드롭이 자석 이동 후 획득된다.
- [ ] 영혼이 드롭에 접근해도 획득·소비되지 않는다.
- [ ] 장시간 플레이 후 풀링되지 않은 적·투사체·드롭이 계속 증가하지 않는다.

### 보스와 시간

- [ ] 1차·2차·최종 보스가 각각 5:00, 10:00, 15:00에 생성된다.
- [ ] 이전 보스가 살아 있어도 예정된 다음 보스의 생성을 막지 않는다.
- [ ] 동시에 존재하는 보스가 서로 제거되거나 타이머를 공유하지 않는다.
- [ ] 각 중간 보스를 등장 후 5분 안에 처치하지 못하면 게임 오버된다.
- [ ] 중간·최종 보스전에도 일반 적과 잡몹이 계속 생성된다.
- [ ] 중간 보스는 일반 적과 크기·실루엣으로 구분된다.
- [ ] 최종 보스 처치 시 전투를 멈추고 `CLEAR`로 전환한다.

### UI와 그래픽

- [ ] HP와 붕괴 게이지가 별개로 읽힌다.
- [ ] 10개 스킬 슬롯이 640x360에서 식별된다.
- [ ] 중앙 선택 패널이 필수 전투 정보를 과도하게 가리지 않는다.
- [ ] 플레이어 청록 외곽선과 영혼광이 어두운 시야에서도 보인다.
- [ ] 모든 픽셀 에셋이 32 PPU, Point, 무압축, Mip Map Off 기준을 따른다.

## 2. 우선 확정해야 할 미정 사항

미정인 항목을 AI가 임의로 확정하지 않는다. 관련 기능을 만들기 전 팀이 값을 정하거나, Inspector 데이터와 한 곳의 정책 함수로 격리한다.

| 우선순위 | 미정 사항 | 필요한 시점 |
| --- | --- | --- |
| 높음 | 영혼 기본 공격의 공격력·사거리·주기·대상 선택 | 영혼 전투 완료 전 |
| 높음 | 4종에서 MVP에 실제 구현할 패시브 스킬 수 | 능력 작업 전 |
| 높음 | 스킬별 1-5레벨 수치와 5레벨 재획득 처리 | 능력 작업 전 |
| 높음 | 적이 보유한 공통 스킬 레벨 결정 방식 | 적 스킬 작업 전 |
| 높음 | 잡몹의 코인·물약 확률과 수량 | 드롭 작업 전 |
| 높음 | 자석 반경·속도, 최대 HP에서 물약 소비 여부 | 드롭 작업 전 |
| 높음 | 10:00·15:00에 보스 생성과 기존 보스 타임아웃이 같은 프레임에 발생할 때 처리 순서 | 보스 작업 전 |
| 높음 | 육체 공속 수치를 공격 주기(초)로 바꾸는 환산식 (제안: 주기 = 10 ÷ 공속, 팀 합의 대기) | 육체 3종 공격 구현 전 |
| 중간 | 붕괴 단계별 시야 반경과 암전 강도 | 시야 테스트 후 |
| 중간 | 적 생성 거리·수량·난이도 배율 | 첫 플레이 빌드 후 |
| 중간 | 맵 크기(임시 80x56타일, 이동 가능 70x46) | 맵 확정 전 / 적 생성 작업 전 |
| 중간 | 보스 패턴과 중간 보스 보상의 영혼 상태 처리·회복 상한 | 보스 프로토타입 후 |
| 낮음 | 상점 상품·가격·영구 재화 | MVP 이후 |
| 낮음 | 최종 BGM·효과음·연출 강도 | 기능 완성 후 |

### E 입력 우선순위 확정 (2026-10-26, #53)

- 영혼 상태의 E는 범위 안 가장 가까운 유효 시체에 빙의한다. 시체가 없으면 아무 동작도 하지 않는다.
- 육체 상태에서 범위 안에 유효 시체가 있으면 직접 빙의하고(몸 소멸 알림·스킬 상실 없음), 없으면 자발 이탈한다.
- 시체가 없을 때 E를 잘못 눌러도 바로 이탈한다. 오입력 방지 장치(별도 키·길게 누르기)는 두지 않기로 했다.
- 입력 분기는 `PossessionSystem`의 한 곳에서만 처리한다. 팀 확인은 PR 리뷰로 한다.

### 스킬 획득 구현의 미정 정책 분리 (2026-10-10)

- 5레벨 재획득은 `SkillInventory.EvaluateMaxLevelReacquisition`에 격리했다. 현재 `MaxLevelPolicyRequired`를 반환하고 슬롯·레벨·변경 알림을 변경하지 않는다. 이는 게임 규칙 확정이 아니라 호출자에게 결정을 요청하는 보류 상태다. 자동 포기·보상은 구현하지 않았다.
- 슬롯이 가득 찬 신규 스킬은 `ReplacementRequired`를 반환한다. 교체·취소 화면 및 공통 정지는 D 연결 작업으로 남는다. 후보 부족 처리도 여전히 미정이다.

### 공속 환산 구현의 미정 정책 분리 (2026-10-26)

- 기획서 §8은 육체별 공속을 수치(기사 10, 마법사 13, 암살자 5, 골렘 5)로만 정하고 공격 주기(초)로의 환산식은 정하지 않았다.
- 현재 `BodyDefinition.AttackIntervalSeconds` 한 곳에서 `공격 주기(초) = 환산 기준값 ÷ 공속`으로 계산한다. 환산 기준값은 Inspector의 `attackIntervalBase`이며 기본 10이다. 이는 게임 규칙 확정이 아니라 **제안값(팀 합의 대기)** 이다.
- 제안값 적용 결과: 공속 10 → 1초, 공속 5 → 2초, 공속 13 → 약 0.77초. 합의가 바뀌면 기준값 또는 `AttackIntervalSeconds`의 계산식만 고치면 된다.
- 마법사·암살자·골렘의 사거리·각도·투사체 속도도 기획서에 없으므로 구현 시 Inspector 임시값으로 두고 이 문서의 미정 사항에 추가한다.

### 육체별 스킬 후보 데이터 (2026-10-26)

- C의 `BodySkillCandidateCatalog.GetCandidates(bodyId, out candidates)`로 A의 `BodyDefinition.Id`에 대응하는 원본 후보를 조회한다. A의 데이터·어셈블리를 수정하지 않고 안정적인 ID로 연결한다.
- Inspector에서 육체별 스킬 목록을 설정한다. 조회 시 요청한 육체 항목만 검사하며, 해당 육체 ID가 중복되거나 그 목록에 중복 스킬 ID·잘못된 스킬·누락 참조가 있으면 `InvalidConfiguration`을 반환한다. 다른 육체 항목의 오류는 정상 육체 조회를 막지 않는다. 전체 설정 검사는 `IsValid`와 `OnValidate`에서 수행한다. 미등록 육체는 `BodyNotConfigured`, 명시적 빈 목록은 `Success`와 빈 목록으로 구분한다.
- 후보 개수·추첨·부족분 대체·5레벨 후보 제외 정책은 확정하지 않았다. 설정된 순서대로 전체 후보를 제공하며, 빈 목록·조회 실패를 자동 선택 완료나 보상으로 처리하지 않는다. 5레벨 재획득은 기존 `MaxLevelPolicyRequired`를 유지한다.
- 다음 연결 계약: A의 `PossessionSystem.Possessed`에서 새 육체 ID를 전달하고, C가 선택 세션·획득 처리를 담당한다. D는 후보 표시·교체 화면·공통 정지를 담당한다. 이벤트 구독·선택 세션·실제 UI·Scene 배치는 이번 구현에 포함하지 않는다.

## 3. 현재 확인된 문서 충돌

- 기획서 v2.1에는 최종 보스전에서 일반 적·잡몹 추가 생성을 중단한다고 적혀 있다.
- 2026-10-02 회의에서는 중간·최종 보스전에도 일반 적과 잡몹을 계속 생성하기로 결정했다.
- 개발 기준은 회의 결정이며, 위 QA도 계속 생성하는 동작을 기대한다.
- 원본 기획서를 다음 버전으로 개정할 때 진행 규칙, 예외 상황, MVP 목록, 기존 TC-31을 함께 수정해야 한다.

## 4. 테스트 결과 기록

별도 QA 문서를 만들지 말고 필요한 경우 이 표에 행을 추가한다.

| 날짜 | 빌드·커밋 | 검사 항목 | 결과 | 문제와 조치 |
| --- | --- | --- | --- | --- |
|  |  |  | `PASS / FAIL / BLOCKED / NOT_RUN` |  |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (로컬 변경) | 스킬 정의·10슬롯 런타임/테스트 코드 별도 C# 컴파일 | `PASS` | Unity 6000.0.82f1 제공 컴파일러, 실제 Unity/NUnit 및 .NET Standard 2.1 참조 사용. 에디터 import·테스트 실행 통과를 의미하지 않는다. |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (로컬 변경) | 스킬 기본 구조 EditMode 10개 테스트 사례 | `BLOCKED` | Unity CLI 실행 시 Rosetta 2 미설치로 에디터 시작 실패, 테스트 보고서 미생성. Rosetta 2가 준비된 환경에서 Test Runner 재실행 필요. |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (로컬 변경) | 스킬 기본 구조 플레이 모드, 실제 육체 전환·재시작 통합 | `NOT_RUN` | 개인 확인용 Scene 및 A/D 연결 후 실행 필요. 기본 저장·조회만 구현했으며 획득·교체·상실·실제 패시브 적용은 후속 범위. |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (동일 코드의 임시 복사본) | 스킬 기본 구조 Unity EditMode 10개 테스트 사례 재검증 | `PASS` | Rosetta 2 설치 후 Unity 6000.0.82f1에서 실행. 10개 통과, 실패·스킵 0개. 보고서: `/private/tmp/soulshift-skills-editmode.xml`. 열린 원본 에디터 보존을 위해 Assets/Packages/ProjectSettings 복사본 사용. 이전 EditMode BLOCKED 해소, 플레이 모드 통합은 여전히 NOT_RUN. |
| 2026-10-26 | #9 / feat/9-enemy-corpse-base | 적 1종 탐지·추적·공격 요청·피해·사망 1회·Trigger 시체와 10초 유효 시간 | `PASS` | 최신 `develop` 기준 Unity 6000.0.82f1 전체 EditMode 47개와 적 시체 PlayMode 3개 통과, 실제 `PossessionSystem` 탐색·소비 연동 8개 점검 통과. 실패·스킵 0개, 컴파일 성공, Console 오류·경고 0. 실제 E 키 수동 입력과 플레이어 피해 적용은 후속 통합 범위다. |
| 2026-10-26 | #38 / feat/38-enemy-melee-damage | 기사 적 공격 요청을 실제 플레이어 육체 HP 피해로 연결 | `PASS` | 최신 `develop` 기준 Unity 6000.0.82f1 전체 EditMode 48개와 적 시체 PlayMode 3개 통과. 실제 `PlayerStateController` 대상 정상 피해·동일 주기 중복 방지·범위 밖·영혼·일시정지·재구독 6개 통합 점검 통과. 실패·스킵 0개, 컴파일 성공, 최종 Console 오류·경고 0. 애니메이션·이펙트·사운드·넉백은 제외 범위다. |
| 2026-10-26 | #40 / feat/40-knight-auto-attack | 기사 육체의 자동 대상 선택과 부채꼴 근접 기본 공격 | `PASS` | Unity 6000.0.82f1 전체 EditMode 48개와 적 시체 PlayMode 3개 통과. 기사 데이터·전용 Scene, 최근접 방향, 부채꼴 다중 피해, 범위·각도 제외, 쿨타임, 영혼·일시정지·게임 오버·시체 제외 11개 점검 통과. 기존 빙의 8개와 적 근접 피해 6개 회귀 점검도 통과. 실패·스킵 0개, 컴파일 성공, 최종 Console 오류·경고 0. 영혼과 나머지 육체 3종의 공격은 후속 범위다. |
| 2026-10-26 | #46 / feat/46-attack-speed | 육체 공속 수치의 공격 주기 환산과 기사 기존 동작 유지 | `PASS` | Unity 6000.0.82f1 전체 EditMode 68개 통과. 기사 자동 공격 점검 12개(공속 10→1초·5→2초·13→10/13초·기준값 변경 환산 1개 추가) 통과, 기사 데이터의 공속 10·공격 주기 1초 유지 확인. 실패·스킵 0개, 컴파일 성공. 환산식(주기 = 10 ÷ 공속)은 팀 합의 대기 제안값이다. |
| 2026-10-10 | 스킬 획득·레벨업 로컬 변경 (동일 코드의 임시 복사본) | Unity 6000.0.82f1 Skills EditMode 기존 10개 + 신규 11개 | `PASS` | 총 21개 통과, 실패·스킵 0개. 신규 획득, 1~4레벨 재획득, 가득 찬 상태의 레벨업/교체 필요 결과, 5레벨 정책 보류, 입력 거부, 변경 알림, 개별 런 상태와 초기화 확인. 보고서: `/private/tmp/soulshift-skills-acquisition-editmode.xml`. 최초 라이선스 연결 지연 해소 후 실행. |
| 2026-10-10 | 스킬 획득·레벨업 로컬 변경 | 실제 빙의·선택 UI·공통 정지·재시작 Play 모드 통합 | `NOT_RUN` | C 획득 API만 구현. A 빙의 이벤트 및 D UI/정지 연결 후 팀 검증 필요. 교체·취소·상실·효과 적용은 이번 범위 밖. |
| 2026-10-10 | #11 / feat/11-skill-acquisition-levelup / develop 0d04d73 + 기능 변경 | 최신 develop 통합 Skills EditMode 21개 | `PASS` | Unity 6000.0.82f1 임시 복사본에서 21개 통과, 실패·스킵 0개. 보고서: `/private/tmp/soulshift-skills-acquisition-develop-editmode.xml`. 실제 A/D Play 모드 통합은 NOT_RUN. |
| 2026-10-10 | #16 / feat/16-forest-map | TC-21 맵 경계 이동과 카메라 (숲 맵 확인용 Scene) | `PASS` | 작성자가 Play 모드에서 육안 확인: 경계 이동 차단, 카메라 추적·맵 끝 정지, 소품 충돌, 정렬, 픽셀 표시. 항목별 수치 기록은 없음. 시야 마스크 중심 추적(FR-D04)은 마스크 미구현으로 `NOT_RUN`. 플레이어 충돌은 A의 PlayerMovement 연결 상태에서만 확인. |

### PR #12 EditMode 검증 요약 (2026-10-10)

로컬 XML을 열 수 없는 팀원을 위해 실행 결과를 아래에 기록한다. 기존 보고서를 확인한 문서 보완이며, 이번 문서 수정에서 Unity 테스트를 재실행하지 않았다.

- 검증 대상: `fd8ee6a`의 스킬 획득·레벨업 코드 (develop `0d04d73` + #11 기능 변경).
- 환경: Unity 6000.0.82f1, Assets/Packages/ProjectSettings를 복사한 임시 프로젝트, EditMode `SoulShift.Skills.Tests`.
- 실행 시각: 2026-10-10 15:28:08 KST. 총 21개, 통과 21개, 실패 0개, 스킵 0개, 판정 불가 0개.
- 재현: 해당 커밋을 열고 Window → General → Test Runner → EditMode에서 `SoulShift.Skills.Tests`를 실행한다. 기대 결과는 아래 21개 사례 모두 PASS다.
- 실제 빙의·선택 UI·공통 정지·재시작 Play 모드 통합: `NOT_RUN`. A/D 연결 후 별도 검증해야 한다.

| 테스트 사례 | 실제 결과 |
| --- | --- |
| `Acquire_FullInventoryRequestsReplacement_WithoutMutationOrNotification` | `PASS` |
| `Acquire_InvalidDefinitionsLeaveExistingSkillsUntouched` | `PASS` |
| `Acquire_InvalidOwnedDefinitionCannotBeUpgradedBySameIdAsset` | `PASS` |
| `Acquire_LevelUpIsLocalToRun_AndResetAllowsFreshAcquisition` | `PASS` |
| `Acquire_MaxLevelRequestsPolicy_WithoutMutationOrNotification(False)` | `PASS` |
| `Acquire_MaxLevelRequestsPolicy_WithoutMutationOrNotification(True)` | `PASS` |
| `Acquire_NewSkillStartsAtLevelOne_AndNotifiesCommittedStateOnce` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(1)` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(2)` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(3)` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(4)` | `PASS` |
| `Changes_NotifyOnlyAfterSuccessfulMutation_AndResetClearsAllSlots` | `PASS` |
| `Definition_MapsFiveLevels_AndRejectsInvalidEffectId` | `PASS` |
| `FullInventory_RejectsEleventhSkillWithoutChangingSlots` | `PASS` |
| `InvalidLevel_DoesNotChangeInventory(0)` | `PASS` |
| `InvalidLevel_DoesNotChangeInventory(6)` | `PASS` |
| `NullOrMissingId_IsRejected` | `PASS` |
| `SeparateAssetsWithSameId_DoNotCreateDuplicateOrLevelUp` | `PASS` |
| `SharedDefinition_HasIndependentRuntimeLevels_AndDisableKeepsInventory` | `PASS` |
| `Store_FindsByStableId_AndReturnsReadOnlySnapshot` | `PASS` |
| `TenSlots_StartEmpty_AndInvalidIndicesAreRejected` | `PASS` |

### PR #22 리뷰 수정 검증 (2026-10-26)

- Unity 6000.0.82f1 실행 중인 Editor에서 재컴파일 완료: 오류 0개.
- `Docs/Checks/CollapseReviewChecks.cs`: 임시 Preview Scene에서 12개 검사 PASS. 초기값·재활성화 시 20 유지·감소 재개·비활성 중 실제 전환·피해와 붕괴 분리·GameFlow 없는 HP 0 이후 정지·정지 중 이탈 거부·사라진 육체/enum 이벤트·중복 이탈·붕괴 0·직접 교체/런 초기화·실행 순서 속성 및 충돌하는 override 없음·최대값 고정·GameFlow 정지/재개를 검사한다.
- 재현: Unity에서 프로젝트를 Edit mode로 열고, 프로젝트 폴더에서 Unity CLI로 `unity command script run Docs/Checks/CollapseReviewChecks.cs`를 실행한다. GameFlow.Instance가 없는 Edit mode에서 실행한다.
- 검사는 생명주기 메서드와 LateUpdate를 명시적으로 호출하는 Editor 회귀 검사다. 실제 PlayerLoop의 LateUpdate 순서, Play mode 입력·시야 연동, 120초 실시간 진행 및 빌드: `NOT_RUN`.
- `PlayerTest` Scene을 Editor에서 다시 저장하고 플레이어의 CollapseSystem 연결을 확인했다. 기존에 열려 있던 미저장 ForestMapTest Scene은 그대로 보존했다.

### PR #25 시체 탐색 리뷰 수정 검증 (2026-10-26)

- 기존 32칸 배열을 재사용하는 `List<Collider2D>`로 바꿨다. `OverlapCircle`의 List 오버로드가 결과 수에 따라 확장하므로 일반 Collider가 많아도 뒤쪽 유효 시체를 누락하지 않는다.
- Collider 가장자리가 탐색 원과 겹쳐도 `IPossessableCorpse.Position`의 중심 거리가 `possessRange`를 넘으면 제외한다. 경계값은 포함한다.
- Unity 6000.0.82f1 Editor 재컴파일: `PASS`, 오류 0개. 관련 파일 `git diff --check`: `PASS`.
- `Docs/Checks/PossessionSearchChecks.cs`: Editor의 임시 additive Scene에서 실제 Physics2D 탐색으로 8개 검사 `PASS`. 빈 탐색, 중심 거리 2.4/범위 2 거부, 정확한 거리 2 허용, 무효 시체 제외와 최근접 선택, 레이어 필터, 64개 Collider에서 원래 32칸 결과에 없던 시체 탐색, 유효 시체 64개 중 최근접 선택, 결과 목록 재사용 후 잔존 항목 제거를 확인했다.
- 재현: 프로젝트를 Unity Edit mode로 열고 프로젝트 폴더에서 Unity CLI로 `unity command script run Docs/Checks/PossessionSearchChecks.cs`. 성공 결과는 `Possession search: 8 checks PASS`다. 임시 Scene은 저장하지 않고 닫으며 원래 활성 Scene과 미저장 상태를 보존한다.
- 이번 회귀 검증은 Editor 물리 쿼리 검사다. 실제 Play mode E 입력, B의 실제 시체, 능력 선택 HUD 및 빌드: `NOT_RUN`.

### 영혼 전환·스킬 상실 연결 (2026-10-26, 로컬 변경)

- C 소유 `Scripts/SkillsIntegration/PlayerSkillLossBinding`에서 A의 `BodyDissolved` → `TryLoseRandomSkill()`을 연결했다. A 코드와 공용 Scene/Prefab은 수정하지 않았다. Skills asmdef에서 기본 Assembly-CSharp의 Player를 참조할 수 없어 연결만 별도 폴더에 둔다.
- 별도 C# 컴파일: `PASS`. Unity 6000.0.82f1 제공 컴파일러와 실제 Unity/InputSystem/.NET Standard 참조로 스킬 데이터·A/C 연결 런타임·Editor 회귀 검사 코드를 컴파일했다. 기존 Inspector 직렬화 필드의 CS0649 경고만 발생했다. 에디터 import 또는 검사 실행 통과를 의미하지 않는다.
- Editor 회귀 검사 9개 항목: `BLOCKED`. Assets/Packages/ProjectSettings 임시 복사본에서 실행했다. 최초 실행은 Package Manager 로컬 IPC 소켓 생성 EPERM으로 중단됐다. 해당 실행 권한 적용 후 UPM 연결은 성공했으나 Unity Licensing Client 채널 연결·초기화가 실패하여 120초 제한 시간 종료, 검사 결과 미생성. 로그: `/private/tmp/soulshift-binding-check/editor.log`, `/private/tmp/soulshift-binding-check/editor-unsandboxed.log`.
- 재현: 활성 GameFlow가 없는 Edit mode에서 `Tools → Soul Shift → Check Player Skill Loss Binding`. 임시 Preview Scene과 실제 A/C API를 사용하며 생명주기 메서드는 명시적으로 호출한다. 정상 결과는 `9 checks PASS`이며, 이번에는 실행 통과를 확인하지 못했다.
- 검사 항목: 초기 영혼·직접 육체 교체 유지, A 초기화에서 무상실, 정지 중 이탈 거부, 자발 이탈 슬롯째 1개 상실·중복 이탈 거부, 비활성 중 붕괴·재활성화 중복 구독 방지, 빈 인벤토리 생략, HP 0 유지, D의 명시적 슬롯 초기화 후 새 런, 연결 파괴 후 구독 해제.
- 실제 Scene 배치·PlayMode 입력/붕괴 타이머/HUD/재시작 통합·빌드: `NOT_RUN`. 개인 확인용 Scene의 기존 PlayerStateController 오브젝트에 연결 컴포넌트를 추가한 뒤 검증한다. 같은 오브젝트의 SkillInventory를 사용하며, 메인 Scene 배치는 D와 협의한다. 기존 수동 상실 호출과 중복 연결하지 않는다.


### 육체별 스킬 후보 조회 검증 (2026-10-26, PR #32 리뷰 수정)

**현재 상태: 구현·별도 컴파일 완료. 리뷰어가 Unity EditMode 58개 PASS와 샘플 import 오류 없음을 보고했다. 작성자 환경의 실행 차단 이력과 구분하며, 이번 문서 수정에서 독립 재실행하지 않았다.**

- 대상: `BodySkillCandidateCatalog`, 후보 EditMode 20개 사례(기존 13개에서 7개 추가), 인벤토리 기존 38개. 리뷰어 보고 기준 총 58개 PASS(실패·스킵 0개).
- 별도 C# 컴파일: `PASS`. Unity 6000.0.82f1 Roslyn·실제 Unity/NUnit/TestRunner/.NET Standard 참조로 Skills 런타임과 전체 테스트 코드 컴파일 성공. Inspector 직렬화 필드 CS0649 경고 외 오류 없음. 이 결과는 Unity import·Test Runner 실행 통과를 뜻하지 않는다.
- 후보 검사 범위: 정확한 육체 ID·목록 순서, 공백/앞뒤 공백 입력 거부, 미등록 구분, 빈 목록·난수 보존, 요청 육체의 중복/잘못된 후보 거부, 다른 육체 오류·중복 격리, Inspector 경고의 항목/후보 인덱스, 읽기 전용 스냅샷, 보유 5레벨·만석·교체 대기·알림 보존, 참조 스킬 변경 후 재검증, null 배열·항목 처리.
- Unity Test Runner: `PASS`(리뷰어 실행 보고). heosyeon-cloud가 커밋 `982078b6227a0322b4387da8182cf14e503801f7`을 새로 체크아웃해 Unity 6000.0.82f1 batch mode에서 `SoulShift.Skills.EditorTests`를 실행했으며, 후보 20개 + 인벤토리 38개 = **58/58 PASS**, 실패·스킵 0개와 샘플 에셋 import 오류 없음을 보고했다. 출처: [PR #32 재리뷰](https://github.com/parkcy0720/SoulShift_2D/pull/32#pullrequestreview-5651844074). 이번 문서 수정에서 결과 XML 확인·독립 재실행은 하지 않았다.
- 작성자 환경 실행 이력: `BLOCKED`. 최초 51개 및 수정본 58개 실행 시도는 Licensing Client IPC 연결·초기화 실패 또는 90초 제한 종료(`TEST_TIMED_OUT`)로 XML을 생성하지 못했다. 이 이력은 위 리뷰어 실행 결과와 별개다.
- 정적 검사: `PASS`. 공백 오류 없음, Assets GUID 중복 없음. 샘플 이동 전후 에셋·meta 내용과 GUID 참조가 동일함을 확인했다.
- 직접 재현: Test Runner → EditMode → `SoulShift.Skills.EditorTests` 어셈블리(`SoulShift.Skills.Tests` 네임스페이스)를 실행한다. 후보 `BodySkillCandidateCatalogTests` 20개와 인벤토리 38개가 대상이다. PR과 이 문서에 결과 요약을 남기며, 개인 PC 임시 경로를 검증 근거로 사용하지 않는다.
- A 빙의 이벤트·D 선택 UI/정지/재시작 연결·PlayMode·빌드: `NOT_RUN`. 후보가 비거나 조회가 실패했을 때 선택 화면 생략·자동 보상을 임의로 확정하지 않는다. C는 상태와 목록을 제공하고 D(박서현)와 UI 처리·정지 정책을 후속 협의한다.
- 리뷰의 공통 검사 함수 제안: 육체 ID 규칙과 후보 유효성 검사를 각각 단일 함수로 모아 `IsValid`·조회·Inspector 경고가 공유한다. 효과 값 검사는 NaN/Infinity 등 별도 규칙을 가지므로 `SkillLevelData`의 기존 검사를 유지한다.


### 후보 카탈로그 테스트 에셋 설정 (2026-10-26)

- 사용자 설정 대행 요청으로 `Assets/_Project/ScriptableObjects/Skills/Samples/BodySkillCandidates_TestKnight.asset`를 생성했다. 기존 `Assets/Scenes/Test/Body__TestKnight.asset`의 실제 ID `test_knight`를 사용한다.
- 현재 저장소에 실제 SkillDefinition 에셋이 없어 `Skill_TestPlaceholder.asset`를 생성해 후보로 연결했다. ID는 `test.candidate.placeholder`, 이름은 `연결 확인용 (효과 없음)`, 5개 레벨은 설명만 있고 Effects는 모두 비어 있다. 후보 1개는 테스트용 예시이며 MVP 개수·종류·효과·밸런스 결정이 아니다. 다른 육체 ID는 추정 등록하지 않았다.
- 육체 ID 일치, 스크립트·스킬 GUID 참조 존재, GUID 중복 없음, 5개 레벨·빈 효과, 공백 검사: `PASS`(텍스트 정적 검사). 리뷰 수정에서 에셋·meta GUID를 보존해 ScriptableObjects 폴더로 옮겼다. Unity import 오류 없음은 위 PR #32 재리뷰의 `982078b` 실행 보고 기준이며, 이번 문서 수정에서 독립 재확인하지 않았다. Inspector 표시·PlayMode 실행: `NOT_RUN`.
- Project 창에서 `BodySkillCandidates_TestKnight`를 선택하면 Bodies[0]의 ID·후보 참조가 채워져 있어야 한다. 후보 스킬을 열면 레벨 1~5와 빈 Effects를 확인할 수 있다. 실제 빙의 이벤트·선택 UI 연결과 Scene/Prefab 배치는 별도 작업이다.

### PR #33 반복 애니메이션 경계 수정 (2026-10-26)

- 생성 키를 5개(첫 Sprite 중복)에서 4개로 변경하고, 반복 구간을 `0 ~ 4 / fps`로 명시했다. 첫 프레임·나머지 프레임 모두 정확히 `1 / fps` 동안 표시한다.
- 기존 영혼·기사·마법사·암살자·골렘의 Idle/Walk 8방향 클립 80개를 같은 공통 생성 함수로 재생성했다. 기사 Walk_S는 키 0·0.125·0.25·0.375초, 종료 0.5초다. 에셋 GUID는 유지했다.
- Unity 6000.0.82f1 재컴파일 `PASS`, 오류 0개. 80개 클립의 키 수·프레임 시각·동일한 유지 시간·반복 설정·clip.length 검사 `PASS`.
- Editor 임시 Preview Scene에서 실제 Animator를 수동 평가해 두 번의 반복 구간, 각 프레임의 앞/뒤 지점 총 1,280개 Sprite 표본 검사 `PASS`. 첫 프레임 중복 유지 없음.
- 재현: 프로젝트를 Edit mode로 열고 프로젝트 폴더에서 Unity CLI로 `unity command script run Docs/Checks/CharacterLoopChecks33.cs --entry CharacterLoopChecks33.Verify`. 정상 결과는 `PASS: 80 clips ... 1280 Animator samples`다. 기존 80개 클립만 재생성하려면 같은 파일의 `CharacterLoopChecks33.Regenerate`를 실행한다.
- 이번 검증은 Editor에서 Animator를 명시적으로 평가한 결과다. 실제 Play mode 프레임 진행·입력·일시정지·빌드의 재검증은 `NOT_RUN`이다.

### 빙의 후 스킬 선택 세션 (#64, 2026-10-27)

- 현재 기준: PR #69 `9205e38`의 선택 세션 27개, 전체 Skills 85개다. 아래 21/79개는 최초 구현 당시의 컴파일·실행 시도 이력이며, 교체 요청 소유권 회귀 6개를 추가한 현재 결과는 다음 블록을 따른다.

- `SkillSelectionSession`은 원본 후보 전체를 제안하고 선택·획득·레벨업·만석 교체·취소를 연결한다. 후보 개수·추첨·부족분 대체·5레벨 제외는 결정하지 않는다.
- 조회 오류는 `LookupFailed`와 `LookupResult`, 명시적 빈 후보는 `EmptyCandidatesPolicyRequired`, 5레벨 재획득은 `MaxLevelPolicyRequired`로 보류한다. 자동 완료·포기·보상·일반 선택 취소는 구현하지 않는다. D와 안내·복구·정지 처리를 협의해야 한다.
- C 소유 `PlayerSkillSelectionBinding`이 A의 Possessed를 구독한다. D가 UI/공통 정지와 RunResetRequested → Session.TryResetForNewRun을 연결한다. 빈 인벤토리에서도 세션 초기화를 호출해야 한다.
- 세션 ID로 이전 화면·중복 확정을 거부한다. 외부 인벤토리 변경·육체 상태 변경·사망은 진행 중 화면을 무효화한다. 교체 취소는 기존 슬롯·빙의를 유지한다.
- 공용 Scene·Prefab, A/D 코드 변경 없음. 실제 패시브 효과·UI·정지·재시작 배선·PlayMode·빌드는 별도 검증 대상이다.
- 별도 C# 컴파일: `PASS`. Unity 6000.0.82f1의 실제 Unity/NUnit 참조로 Skills 런타임·기존 58개+신규 선택 세션 21개(총 79개) 테스트 코드·현재 A API와 C 연결 코드를 컴파일했다. Inspector 주입 필드의 CS0649 경고만 발생했다. Unity Test Runner 실행 PASS를 의미하지 않는다.
- 신규 21개 사례: 신규 획득·중복 클릭·만석 중 레벨업·선택 슬롯 교체·취소 보존·잘못된 슬롯/후보·새 빙의의 이전 입력·5레벨 보류·빈 후보·조회 오류·정의 변경·외부 상실·빈/만석 초기화·다른 교체 대기 보존·재진입 거부·Dispose·소유 상태 무효화.
- Unity EditMode 실행: `BLOCKED`. 원본 Assets/Packages/ProjectSettings의 임시 복사본에서 검사했다. 기본 권한은 UPM 소켓 생성 EPERM, 권한 적용 재시도는 Licensing Client 초기화 대기·연결 소실로 90초 타임아웃. 결과 XML 없음. 신규/기존 사례 실행 PASS 미확인. 기존 #32의 리뷰어 58/58 PASS 기록과 이번 결과는 별개다.
- 공백·Assets GUID 중복·신규 C# meta 동반 검사: `PASS`(정적 검사). 실제 빙의 이벤트 구독의 PlayMode 검증·UI·정지·재시작 통합·빌드: `NOT_RUN`.
- 직접 재현(현재 기준): Test Runner → EditMode → `SoulShift.Skills.EditorTests`(총 85개). 신규 세션만 실행하려면 `SkillSelectionSessionTests`(27개)를 선택한다. A/C 이벤트 연결의 실제 플레이 검증은 SkillsIntegration/README의 절차를 따른다.


### PR #69 리뷰 반영: 교체 요청 소유권 (2026-10-27)

- 리뷰: https://github.com/parkcy0720/SoulShift_2D/pull/69#discussion_r4385944758
- 스킬 참조 대신 성공한 요청마다 증가하는 `ReplacementRequestVersion`으로 세션 소유권을 확인한다. 외부가 같은 스킬을 취소·재요청해도 이전 세션의 확정·취소를 거부하고 외부 대기를 보존한다. Dispose·무효화·새 제안도 외부 대기를 취소하지 않는다. 새 런에서도 번호는 재사용하지 않는다.
- 회귀 테스트 6개 추가: 동일 참조 외부 재요청 후 확정·취소·Dispose·무효화·새 제안에서 슬롯/대기 보존과 외부 요청 정상 확정, 새 런 후 번호 증가. 세션 27개, 전체 Skills 85개.
- 별도 C# 컴파일 `PASS`: Unity 6000.0.82f1 실제 Unity/NUnit 참조로 Skills 런타임·전체 85개 테스트 코드·A/C 연결 코드. Inspector 주입 필드 CS0649 경고만 발생. diff 공백 검사 `PASS`.
- Unity EditMode `BLOCKED`: 수정 코드의 임시 프로젝트에서 CLI로 실행했으나 라이선스 초기화 실패·Licensing Client 연결 소실로 90초 타임아웃. 결과 XML 없음, 테스트 실행 PASS 미확인. 로그: `/private/tmp/soulshift-pr69-check/editor.log`.
- PlayMode·실제 UI/정지/재시작 통합·빌드 `NOT_RUN`. Inspector와 A/D 인터페이스 변경 없음.


### PR #69 B 리뷰 반영·테스트 재시도 (2026-10-27)

- 리뷰: https://github.com/parkcy0720/SoulShift_2D/pull/69#issuecomment-6436125899
- `SkillsIntegration/README.md`에 `EnterBody` → `FormChanged` → `Possessed` 순서 전제와 A 변경 시 재검증 필요성을 명시했다. QA 첫 블록과 직접 재현 절차는 현재 선택 세션 27개·전체 Skills 85개를 기준으로 안내하고, 최초 21/79개 기록은 이력으로 보존했다.
- 실제 카탈로그: 샘플은 `test_knight` 전용이다. 미등록 육체의 `BodyNotConfigured` → `LookupFailed`를 명시했다. #66 메인 Scene 통합 전 B의 실제 `BodyDefinition.Id` 전달과 합의한 스킬 후보 설정이 필요하다. ID·후보·수치는 임의로 확정하지 않았다.
- Unity EditMode 재시도 `BLOCKED`: 최신 Unity CLI 1.0.0-beta.14와 Unity 6000.0.82f1을 사용했다. PR `9205e38`의 Skills C# 원문 9개와 바이트 일치하는 임시 프로젝트에서 `SoulShift.Skills.Tests` 전체 85개(선택 27개)를 요청했으나, 라이선스 초기화 60초 대기 오류 후 90초 `TEST_TIMED_OUT`으로 종료됐다. 결과 XML 없음, 실행 PASS 미확인. 로그: `/private/tmp/soulshift-pr69-check/review-retry-editor.log`. 당시에는 팀원 실행 결과가 필요했으며, 이후 B의 실행 보고는 아래 최신 기록을 따른다.
- 공백 검사 `PASS`. 이번 변경은 README·QA 문서만이며 런타임 코드·Inspector·공용 Scene/Prefab 변경 없음. PlayMode·UI/정지/재시작 통합·빌드 `NOT_RUN`. D 리뷰어 추가는 별도 요청이 필요하며 이번에는 리뷰 요청·댓글을 보내지 않았다.


### PR #69 B 실행 보고·실제 육체 ID 전달 (2026-10-27)

- 출처: https://github.com/parkcy0720/SoulShift_2D/pull/69#issuecomment-6436423921
- B(최호석/hosuck1012)가 PR head `d3eb970b9550847227f8fffd6e5955c65e3f84d1`을 detached로 받아 Unity 6000.0.82f1 batch mode(EditMode)에서 `SoulShift.Skills.EditorTests`를 실행했다고 보고했다. 전체 85개 통과, 실패·스킵·inconclusive 0, 선택 세션 27개 실행, 종료 코드 0, 컴파일 오류 0이다.
- 위 PASS는 B의 실행 보고다. 작성자 환경의 라이선스 BLOCKED 이력은 보존하며, 이번 문서 보완에서 독립 재실행·결과 XML 확인은 하지 않았다. 최신 보완은 문서만 변경한다.
- B가 실제 육체 ID를 전달했다: 기사 `knight`, 골렘 `golem`, 암살자 `assassin`, 마법사 `mage`. ID 전달은 완료됐고, 후보 구성 합의와 실제 카탈로그 설정은 #66 메인 Scene 통합 전 후속이다. 샘플 `test_knight`를 실제 카탈로그로 대체하지 않았으며 후보·수치를 임의로 정하지 않았다.
- D(박서현)는 `Session.Changed` 구독, `PauseReason.Selection`, `RunResetRequested` → `TryResetForNewRun()` 연결 계약을 확인해야 한다.
- PlayMode·실제 빙의/UI/정지/재시작 통합·빌드 및 병합 후 실행 검증은 `NOT_RUN`이다.
