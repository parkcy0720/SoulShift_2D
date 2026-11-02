# 캐릭터별 첫 자동 발동 스킬

공통 기반을 선행으로 두고 아래 네 기능을 각각 별도 PR에서 추가한다.

| 캐릭터 | 이번 스킬 | 런타임 컴포넌트 |
| --- | --- | --- |
| 기사 | 검기 파동 | KnightWaveSkill |
| 마법사 | 연쇄 번개 | MageChainLightningSkill |
| 암살자 | 사방 비수 | FanDaggersSkill |
| 골렘 | 대지의 맥동 | GolemPulseSkill |

각 하위 폴더의 SkillDefinition 에셋에는 1~5레벨 수치가 들어 있다.
공통 기반만 병합된 단계에는 이 네 구현이 포함되지 않는다.
각 기능의 Inspector 설정과 미정 연출값·검증 범위는 해당 README와 PR을 따른다.
후보 카탈로그·UI·Scene 배치는 별도 연결이며, 네 개 구현이 12종 MVP 완료를 의미하지 않는다.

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
