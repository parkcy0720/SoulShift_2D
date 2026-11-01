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
