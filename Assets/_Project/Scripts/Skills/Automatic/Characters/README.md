# 자동 발동 스킬 12종과 통합 후보 카탈로그

| 육체 ID | 스킬 | 전용 Prefab |
| --- | --- | --- |
| `knight` | 검기 파동 · 유령 검진 · 낙검의 비 | `Knight/KnightAutomaticSkills.prefab` |
| `mage` | 연쇄 번개 · 떠도는 불씨 · 서리 지대 | `Mage/MageAutomaticSkills.prefab` |
| `assassin` | 사방 비수 · 그림자 추격 · 죽음의 표식 | `Assassin/AssassinAutomaticSkills.prefab` |
| `golem` | 대지의 맥동 · 진동 강하 · 거석 투척 | `Golem/GolemAutomaticSkills.prefab` |

각 하위 폴더의 SkillDefinition은 Lv1~5의 공유 수치다. 개별 Inspector 설정·미정 연출값·이동 인터페이스는 하위 README를 따른다.

## D의 메인 배치에서 연결할 값

- 플레이어의 `PlayerSkillSelectionBinding.Catalog`에 **`BodySkillCandidates_All.asset`**을 연결한다. A의 실제 `Body_Warrior/Mage/Assassin/Golem` ID 4개에 각각 기존의 3종 정의를 참조한다. 육체별 카탈로그도 독립 검증·적 배치용으로 유지한다.
- 기존 테스트용 카탈로그 대신 이 에셋을 사용한다. 복사한 스킬 데이터를 만들지 않으므로 레벨 수치·아이콘 수정은 원래 SkillDefinition에서 한다. Scene·공용 Prefab의 참조는 이 변경으로 자동 교체되지 않는다.
- 플레이어에는 `PlayerAutomaticSkills.prefab` 하나를 배치하고 루트 `AutoSkillSetBinding`의 Inventory·Source·Target Layers를 지정한다. 내부 네 전용 Prefab의 12종은 현재 육체와 무관하게 같은 인벤토리·공급자에 연결된다. 기존 개별 Prefab을 함께 배치하면 중복 발동하므로 한 구성만 사용한다. 개별 구성에서는 각 `AutoSkillBehaviour.Configure(inventory, source, definition)`와 실제 적 레이어를 직접 지정한다. 기본 Target Layers=0은 명시적 연결 전 오작동 방지용이다.
- D의 선택 UI는 세션의 `Candidates`, `HasCoinReward`, `EmptyCandidateCoinReward`를 읽고, 화면을 열 때 잡은 SessionId로 선택/교체/취소/`TrySelectCoinReward`를 호출한다. 코인은 C 세션 API로 지급한다.
- D의 `RunInventoryReset`에 선택 Binding·동일 Inventory·Wallet·DropSystem을 연결하고, `PlayerAutoSkillSource`에는 동일 GameFlow를 연결한다. 공통 정지는 GameFlow가 소유한다.

## 직접 확인

1. Test Runner → EditMode → `AllSkillCatalogTests`: 실제 육체 ID, 4개 원본 카탈로그, 4개 Prefab, 12개의 고유 스킬, Lv1~5 참조를 확인한다.
2. Test Runner → PlayMode → `ProductionSkillLifecycleTests`: 실제 시체 빙의 → 3후보 → 같은 슬롯 Lv5 성장/후보 제외, 10슬롯 교체 취소/확정, 후보 소진 보상 1회, 새 런과 오래된 명령 차단을 확인한다.
3. 같은 PlayMode 테스트는 12종 Prefab 각각의 쿨다운을 실제 PlayerAutoSkillSource/GameFlow에 연결해 정지·재개·직접 육체 교체·영혼 전환 상실·새 런 초기화를 확인한다. 에셋 로딩을 사용하는 Editor PlayMode 전용이며 실행 빌드에는 테스트를 포함하지 않는다.
4. D 배치 후 실제 Main에서 네 육체 빙의 시 올바른 3종 이름/아이콘, 선택 중 전체 정지, 취소 후 육체 유지, HUD·코인 표시, 새 런 초기화를 육안으로 확인한다.

이 검증은 독립 복사본의 코드/데이터 연결 검사다. Main UI·실제 전투 타격·본체 도약·효과음·장기 Profiler·Windows 빌드까지 완료했다는 뜻은 아니다. 각 스킬의 타격 테스트는 기존 개별 테스트를 따른다. A/B 도약/밀쳐내기 수신과 D의 Main 배치는 별도 확인한다.

## 12종 SoulUI 아이콘 연결 (2026-11-02)

각 캐릭터 폴더의 실제 `SkillDefinition` 12개에 기존
`Assets/_Project/Art/UI/SkillSelection/SoulUI_SkillIcon_*_v1.png` Sprite를 연결했다.
새 이미지는 추가하지 않으며, 기존 Single Sprite 임포트 설정을 사용한다.

| 육체 | 스킬 → 아이콘 파일의 이름 부분 |
| --- | --- |
| 기사 | 유령 검진 → Knight_GhostSword, 검기 파동 → Knight_SwordWave, 낙검의 비 → Knight_SwordRain |
| 마법사 | 연쇄 번개 → Mage_ChainLightning, 떠도는 불씨 → Mage_WanderingEmber, 서리 지대 → Mage_FrostField |
| 암살자 | 사방 비수 → Assassin_FourWayDaggers, 그림자 추격 → Assassin_ShadowPursuit, 죽음의 표식 → Assassin_DeathMark |
| 골렘 | 대지의 맥동 → Golem_EarthPulse, 진동 강하 → Golem_SeismicDrop, 거석 투척 → Golem_BoulderThrow |

`SkillSelectionController`의 후보 카드·교체 슬롯과 `HUDController`는 이미
`SkillDefinition.Icon`을 읽으므로 같은 실제 스킬 데이터를 사용하면 연결된 아이콘이 표시된다.
UI 테스트용 스킬 데이터와 실제 자동 스킬 데이터는 별개다. 이 작업은 후보 카탈로그나
Main Scene 배선을 변경하지 않는다.

직접 확인:
1. Project에서 각 캐릭터의 `Skill_*.asset`을 선택하고 Inspector의 Icon이 해당 Sprite인지 확인한다.
2. Inspector에서 Icon을 클릭하면 대응하는 기존 SoulUI 이미지로 이동한다. 추가 설정은 필요 없다.
3. 실제 스킬 데이터가 연결된 선택 화면·교체 화면·HUD에서 이름·아이콘·레벨이 일치하는지 확인한다.

검증: 최신 develop c1efffa 기준 독립 복사본의 Unity 6000.0.82f1 batch 실행에서
12/12 Definition의 유효성·고유 ID·Icon 비어 있지 않음·기대 Sprite 동일성·실제 GUID/fileID·
64×64 Sprite 영역을 확인했다. 12개 에셋은 검증본과 바이트가 일치하며 아이콘 참조 외 데이터 변경은 없다.
검증 스크립트는 임시 복사본에만 두었다. 실제 Main 선택·교체·HUD 육안, PlayMode, 실행 빌드는 NOT_RUN이다.
