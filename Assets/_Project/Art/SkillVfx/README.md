# 신규 스킬 연출·아이콘 등록

`NewSkillPresentationCatalog.json`은 신규 8종의 연출 PNG와 선택 아이콘을 짝지은 작업용 목록이다. 경로와 Unity GUID를 함께 기록했다. 런타임 스킬 목록이나 선택 후보 카탈로그가 아니며 자동으로 스킬을 활성화하지 않는다.

| 스킬 | 파일 이름 부분 | 연결 상태 |
| --- | --- | --- |
| 불굴의 의지 | Knight_IndomitableWill_v1 | 아트만 등록 |
| 전장의 포효 | Knight_BattleCry_v1 | 아트만 등록 |
| 회복 장막 | Mage_HealVeil_v2 | 실제 플레이어 스킬에 연결 |
| 정신 지배 | Mage_MindControl_v1 | 아트만 등록 |
| 망자의 발걸음 | Assassin_DeadMansSteps_v1 | 아트만 등록 |
| 그림자 질주 | Assassin_ShadowDash_v1 | 아트만 등록 |
| 가시 갑주 | Golem_ThornArmor_v1 | 아트만 등록 |
| 거석 폭주 | Golem_BoulderRampage_v1 | 아트만 등록 |

연출 경로는 이 폴더의 `<이름>.png`, 아이콘 경로는 `../UI/SkillSelection/SoulUI_SkillIcon_<이름>.png`다. 모두 Sprite (2D and UI), Single, 32 PPU, Point, Compression None, Mip Maps Off, Clamp 설정이다. PPU는 게임 공간 1칸에 대응하는 픽셀 수이며, Point 필터는 픽셀 경계가 흐려지지 않게 한다. PNG와 `.meta`는 원본을 함께 복사했다.

회복 장막은 `Scripts/Skills/Automatic/Characters/PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills` 아래 `MageHealVeilSkill.veilSprite`와 `Mage/Skill_MageHealVeil.asset`의 `icon`만 교체했다. 기존 표시 크기·투명도, 회복량·주기·지속시간·후보 등록을 유지한다. UI는 같은 스킬 정의의 Icon을 읽는다. 적이 재사용하는 `MageAutomaticSkills.prefab`과 공용 Scene은 수정하지 않는다.

직접 확인:

1. Project에서 `PlayerAutomaticSkills.prefab`을 열고 `PlayerOnlySkills`의 Veil Sprite가 `Mage_HealVeil_v2`인지 확인한다.
2. `Skill_MageHealVeil.asset`을 선택해 Icon이 `SoulUI_SkillIcon_Mage_HealVeil_v2`인지 확인한다.
3. 실제 플레이에서 회복 장막을 획득해 초록 원형 장막이 플레이어를 따라다니는지, 선택 화면·HUD에 새 아이콘이 표시되는지 확인한다.
4. 나머지 7종은 C 담당이 기능과 스킬 정의를 구현할 때 이 목록의 아이콘·연출을 연결한다. 이 작업에서는 게임 수치나 발동 규칙을 추가하지 않는다.

검증(2026-11-10, Unity 6000.0.82f1의 독립 worktree): 16개 Sprite의 실제 로딩·크기·GUID·32 PPU·Point 설정, 플레이어 전용 장막 Sprite·실제 스킬 Icon 참조, 적 프리팹의 장막 미설치를 확인했다. 기존 `MageHealVeilTests` EditMode 16/16, `PlayerHealVeilIntegrationTests` PlayMode 5/5 통과. 정적 검사에서 원본 PNG 동일성·프로젝트 전체 GUID 충돌 없음·기존 프리팹과 정의의 참조 외 데이터 미변경을 확인했다. Main 화면에서의 직접 육안 확인과 실행 빌드는 수행하지 않았다.
