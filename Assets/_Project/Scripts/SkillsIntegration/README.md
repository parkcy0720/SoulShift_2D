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

## 빙의 후 스킬 선택 연결 (#64)

C 소유 `PlayerSkillSelectionBinding`을 기존 플레이어와 동일한 GameObject에 추가하고 **Catalog**에
`Assets/_Project/ScriptableObjects/Skills/Samples/BodySkillCandidates_TestKnight.asset`을 연결한다.
`PossessionSystem`과 `SkillInventory`가 필요하며, 획득·상실·HUD는 모두 같은 인벤토리를 사용한다.
샘플은 `test_knight`만 등록되어 있고 실제 패시브 효과는 없다. 다른 육체는 `BodyNotConfigured` → `LookupFailed`가 된다. B(최호석)가 전달한 실제 `BodyDefinition.Id`는 기사 `knight`, 골렘 `golem`, 암살자 `assassin`, 마법사 `mage`다. 메인 Scene 통합(#66) 전에 후보 구성을 합의한 뒤 실제 카탈로그를 설정해야 한다. ID 전달은 완료됐지만 후보 합의는 남아 있으므로 샘플에 임의로 추가하지 않는다.

- A(박채연): 기존 `PossessionSystem.Possessed`의 새 육체 ID를 사용한다. 영혼→육체·육체→육체 모두 새 선택 세션을 연다. A 코드 수정 없음.
- 이벤트 순서 전제: `PossessionSystem.PossessCorpse`가 `player.EnterBody`를 먼저 호출하여 `FormChanged`로 이전 세션을 무효화한 뒤 `Possessed`를 발행해 새 세션을 연다. A가 이 순서를 바꾸면 새 세션이 즉시 무효화될 수 있으므로 연결을 재검증해야 한다.
- C: `Awake`에서 1회 구독, `OnDestroy`에서 해제·세션 Dispose. 최초 Awake 이후 비활성 중에도 확정 이벤트를 받는다. 아직 Awake가 실행되지 않은 비활성 GameObject는 연결되지 않는다.
- C: `FormChanged`·`BodyDied`로 남아 있는 선택을 무효화한다. 스킬이 0개라 상실 알림이 없어도 이전 선택을 실행할 수 없다. 직접 육체 전환 후에는 뒤이어 오는 Possessed가 새 제안을 연다.
- D(박서현): `Start` 이후 `binding.Session.Changed`를 구독하고 현재 상태도 읽는다. 후보·교체 UI, `PauseReason.Selection` 추가/해제는 D가 소유한다. C 연결만 추가하면 화면이나 정지가 생기지는 않는다.
- D: `GameFlow.RunResetRequested`에서 `Session.TryResetForNewRun()`을 호출한다. 빈 인벤토리라도 선택 대기 정리가 필요하다. D의 구독 수명은 비활성 중 새 런도 놓치지 않게 구성한다. C가 GameFlow를 자동 검색하거나 별도 정지 시스템을 만들지 않는다.

명령·상태 표는 `Skills/README.md`의 "빙의 후 선택 세션"을 참고한다. 공용 Scene/Player Prefab 배치는 D와 협의한다.

PlayMode 직접 확인(D UI 연결 후):
1. test_knight 시체에 빙의 → 후보 선택 → 같은 인벤토리의 첫 빈 슬롯에 Lv.1 저장.
2. 다시 빙의해 동일 스킬 선택 → 같은 슬롯 Lv.2. 직접 전환으로 기존 스킬이 사라지지 않는지 확인.
3. 테스트용 유효 스킬 10개를 채운 뒤 미보유 후보 선택 → 교체 확정은 선택 슬롯만 Lv.1, 취소는 기존 슬롯·빙의 유지.
4. 화면을 열 때 저장한 세션 ID로 중복 클릭·이전 화면의 명령이 거부되는지 확인.
5. 육체별 3종을 Lv5로 만들면 코인 카드만 나오고, 명시적 선택으로 100을 한 번 받는지 확인. 후보 1~2개면 코인 카드가 없어야 한다. 빈 설정·미등록은 보상 없이 오류 안내를 확인.
6. 재시작 후 슬롯·후보·교체 대기가 비고, 다른 정지 사유가 선택 종료 때문에 해제되지 않는지 확인.

실제 UI·GameFlow 초기화 배선, Scene 배치, 패시브 효과 적용은 이번 변경 범위 밖이다.


## 코인·물약 자석 획득 상태 연결 (2026-11-02 갱신)

C 소유 `PlayerDropCollectionSource`를 육체 교체에도 유지되는 플레이어에 추가하고 D의 `GameFlow`를 Inspector에 연결한다.
`DropCollector.Source`에 이 컴포넌트를 연결한다. A의 `PlayerStateController`는 RequireComponent로 같은 오브젝트에서 읽는다.
이 컴포넌트는 상태를 변경하거나 이벤트를 구독하지 않는다. 활성·육체·유효 육체 데이터·HP>0·게임 오버 요청 없음·PLAY·timeScale>0일 때만 획득을 허용한다.
GameFlow 미지정, 타이틀/상점/선택 정지/ESC 정지/종료, 영혼, 플레이어 또는 Source 비활성화에서는 허용하지 않는다.

A(박채연)의 기존 읽기 API와 D(박서현)의 IsPlaying을 사용하며 상대 코드는 수정하지 않았다.
D 후속: 메인 Scene의 Source/Collector/Wallet/System 배치와 참조 연결, 새 런 시 드롭·지갑 각각 초기화, 실제 선택 정지·재시작 통합 검증.
A 후속: 물약 회복 요청 API·최대 HP 소비 정책 협의. Collector는 연결한 `PotionReceiver`에 물약 수량을 전달하며, 수신기가 없거나 비활성이면 물약을 이동·소비하지 않는다. 명시적으로 거절(false)하면 물약을 보존한다. 최대 HP에서 소비할지는 수신기가 결정하며 C가 정하지 않는다.
전체 Inspector 설정과 직접 확인 순서는 `../Skills/README.md`의 코인 자석 획득 절을 따른다.

### 드롭 통합 검증과 D 배선 (#173)

`ProductionDropCollectionTests`는 기존 `DropSystem`/`DropItem` Prefab과 실제 `Drop_Coin`/`Drop_Potion`/`DropSettings_MobShadowA` 에셋을 사용한다. 실제 A 플레이어 상태·D GameFlow·RunInventoryReset을 테스트에서 연결하며 공용 Scene/Prefab은 변경하지 않는다.

D의 배치에서 연결할 값:

- 플레이어의 `PlayerDropCollectionSource.Game Flow`에 런의 GameFlow를 연결한다.
- `DropCollector`에 같은 Source·Wallet·DropSystem을 연결한다. Inspector의 Magnet Radius/Speed·Pickup Radius는 합의한 실제 수치로 입력해야 하며, 0이면 `IsConfigured=false`로 동작하지 않는다. Pickup Radius는 Magnet Radius 이하여야 한다. 테스트의 3/1/0.1은 검증 전용 값이다.
- `DropSystem.Item Prefab`에는 기존 비활성 `DropItem.prefab`을 연결한다. 잡몹의 DropSettings는 기존 코인 확정 + 추가 물약 설정을 유지한다.
- 화면 밖 Sleep을 쓰려면 Collector의 Sleep Camera에 게임 카메라를 연결하고 Sleep Margin을 설정한다. 카메라가 없으면 전체 목록을 검사한다. Sleep은 드롭을 삭제하거나 GameObject를 비활성화하지 않는다.
- `RunInventoryReset`에 동일 GameFlow·Wallet·DropSystem을 연결한다. 플레이어 상태 초기화는 A의 PlayerRunReset 연결을 따르며 C가 중복 관리하지 않는다.
- 물약은 A의 회복 수신기를 `Potion Receiver`에 연결한 뒤 확인한다. 테스트의 `DropIntegrationPotionProbe`는 수락/거절 계약만 검사하고 실제 HP를 변경하지 않는다.

직접 확인:

1. Test Runner → PlayMode → `ProductionDropCollectionTests`를 실행한다.
2. Main 배선 후 영혼으로 코인·물약 위에 서도 이동/소비되지 않는지, 육체 빙의 후 코인은 자석 이동·HUD 반영되는지 확인한다. 물약은 합의한 A 정책으로 따로 확인한다.
3. 선택 정지와 ESC 정지가 겹친 경우 하나만 닫아서는 획득이 재개되지 않아야 한다. 이동 중 영혼 전환·HP0·종료에서도 멈춰야 한다.
4. 카메라 밖 드롭이 남았다가 화면에 들어오면 다시 반응하는지, 새 런에서 잔액과 바닥 드롭이 비고 재사용한 아이템의 수량/종류가 맞는지 확인한다.

자동 검사는 900초 분량의 `ProcessDrops` 호출과 960개 반복 생성/획득, 실제 프레임 진행·Update 획득을 각각 확인한다. **실제 15분 플레이·장기 Profiler·Main HUD 육안·Windows 빌드 검증은 별도**다. 풀의 최대 저장량을 제한하거나 줄이는 기능을 추가한 것은 아니다.

## D 선택 화면 연결 변경 지점 (#151)

C의 `SkillSelectionSession.Candidates`는 이제 보유 Lv5를 제외한다. 화면에 표시한 목록의 인덱스를 `TrySelect`에 넘긴다. 원본 카탈로그의 인덱스로 되돌리지 않는다. 후보의 현재 레벨·카드 문구는 D가 계속 표시한다.

1. `SkillSelectionController.ShowChoose`의 코인 화면 판정은 `offers.Count == 0`만으로 정하지 않고 `session.HasCoinReward`를 확인한다. false인 빈 설정·조회 오류는 오류/복구 동선으로 처리하며 보상을 지급하지 않는다.
2. 코인 카드 이름/설명/힌트는 `session.EmptyCandidateCoinReward`를 읽는다. D의 `emptyCandidateCoinReward` 필드는 C Binding 설정으로 이동하고 이중 설정하지 않는다. C Binding Inspector의 **Empty Candidate Coin Reward**(기본100)가 기준이다.
3. `ConfirmChoice`의 Coin 분기에서 직접 `wallet.TryAdd`·무조건 `dismissedSessionId` 설정·`Close()`하는 코드를 `session.TrySelectCoinReward(openedSessionId, wallet)`로 교체한다. true면 세션이 Completed·Changed를 발행하므로 기존 Refresh 완료 분기가 화면을 닫는다. false면 실패 안내 후 현재 선택/Selection 정지를 유지해 재시도한다. 지갑 구독자 예외는 지급 후 전달되므로 재지급하지 않는다.
4. 새 런은 기존 `Session.TryResetForNewRun`과 `CoinWallet.ResetForNewRun` 배선을 유지한다. 선택 종료는 `PauseReason.Selection`만 해제해야 한다.

공용 Scene/Prefab과 D 코드 수정은 포함하지 않았다. 현재 D UI는 여전히 직접 지급하므로 이 연결 후 실제 클릭·HUD·ESC 동시 정지·재시작 통합을 검증해야 한다. 이 C PR을 적용하는 것만으로 UI 통합 완료를 뜻하지 않는다.

직접 실행: Test Runner EditMode `SkillSelectionSessionTests`, PlayMode `SkillSelectionCoinLifecycleTests`. UI 연결 후 후보 3/2/1/0개, 중복 클릭, 지갑 미연결/오버플로 후 재시도, 이전 화면 클릭·재시작 입력을 확인한다.


## 자동 스킬 시전 / 효과 게이트 분리

`EnemyAutoSkillSource`의 파생 소스는 병합된 B #197과 같은 `CanStartNewCast`에 기절·밀쳐내기·발동 거리 조건을 둔다. 공통 생존·PLAY·Pause 조건은 `CanSimulate`가 제공하고 `CanAdvanceEffects`는 기본적으로 이를 따른다. C 베이스는 부모 `IDamageable.IsAlive=false`를 `IsTerminal`로 알려 B 사망 구독 없이도 다음 `Step(0)`에서 효과를 정리한다. B의 Died→RequestReset은 이벤트 즉시 정리를 위해 유지한다. 새 런·비활성화·소스 파괴·상실의 기존 초기화 계약도 유지한다.

진동 강하 실제 이동 수신기는 A/B 소유이며 [골렘 연결 계약](../Skills/Automatic/Characters/Golem/README.md)의 `ISkillLeapReceiver`/`ISkillLeapOperation`으로 연결한다. C가 상대 이동·충돌을 구현하거나 공용 Prefab을 변경하지 않는다.
