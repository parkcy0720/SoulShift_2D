# 적 스킬 이펙트 12종 · v1

이미지 12종과 연출 전용 프리팹 12종, 캐릭터별 시연 씬 4개로 구성한다. PNG는 실제 128×128 · 32 PPU · Point · 투명 배경 · 무압축 · 밉맵 없음이다.

| 캐릭터 | 파일 ID | 연출 |
| --- | --- | --- |
| 기사 | Knight_GhostSwords | 유령 검 3개가 몸 주변을 공전 |
| 기사 | Knight_SwordWave | 은빛·금빛 검기가 앞으로 연속 비행 |
| 기사 | Knight_SwordRain | 세 지점 예고 → 검 낙하 → 착탄 섬광 |
| 마법사 | Mage_ChainLightning | 첫 대상 → 다음 두 대상에 차례로 전이·섬광 |
| 마법사 | Mage_WanderingEmber | 불씨 3개가 떠돌다가 대상에 접근해 폭발 |
| 마법사 | Mage_FrostField | 세 위치의 서리 지대 생성·유지·소멸 |
| 암살자 | Assassin_FourWayDaggers | 비수 4개가 네 방향으로 날아가며 잔상 |
| 암살자 | Assassin_ShadowPursuit | 보라색 그림자 분신이 세 지점을 연속 추격·찌르기 |
| 암살자 | Assassin_DeathMark | 표식 부착 → 대상 소멸 시연 → 비수 파편 확산 |
| 골렘 | Golem_EarthPulse | 돌·흙 충격파가 발밑에서 세 번 확산 |
| 골렘 | Golem_SeismicDrop | 지점 예고 → 도약·착지 시연 → 돌 파편·충격파 |
| 골렘 | Golem_BoulderThrow | 바위 3개가 포물선 비행 → 먼지·돌 착탄 |

## 폴더

- `Sprites`: 개별 투명 PNG. 다른 스킬 코드의 Sprite 필드에도 직접 사용할 수 있다.
- `Prefabs`: Sprite를 조합해 공전·낙하·비행·분신·폭발 등을 재생하는 프리팹. 스프라이트 풀을 재사용한다.
- `Scenes`: `EnemySkills_knight`, `EnemySkills_mage`, `EnemySkills_assassin`, `EnemySkills_golem`. 씬을 열고 Play하면 각 캐릭터의 세 연출이 4초 주기로 반복된다. 왼쪽 캐릭터가 시전자이고, 오른쪽 영혼 머리 표시가 있는 기사가 시연용 대상이다.
- `generation-prompts.json`: 내장 image_gen 도구로 개별 생성한 이미지의 전체 프롬프트. 고해상도 원본은 배포 묶음의 `Sources`에도 보관한다.
- 움직이는 GIF 4개는 배포 묶음의 `Previews`에 있다. 각 960×320, 64개 원본 프레임으로 인코딩한 4초 무한 반복이다. 동일한 정지 프레임은 GIF 인코더가 합칠 수 있다.

## 실제 게임 연결 시 구분할 것

이 결과물은 아트와 시각 연출 시퀀스다. 기존 4종 적 AI·스킬 피해 판정·레벨별 개수·사거리·쿨타임·상태이상·사망 판정을 변경하지 않았다. 시연 씬의 점프와 대상 소멸도 실제 전투 판정이 아니다. 기존 적·보스 프리팹이나 Main Scene에는 자동으로 연결하지 않았다.

- `EnemySkillVfx`는 피해·충돌·Rigidbody·AI를 추가하지 않는다. `Play()`로 재생, `Stop()`으로 즉시 숨김, `Sample(0~1)`로 연출 시점을 지정할 수 있다. 0~1은 시연 시퀀스의 진행률이며 실제 피해 발생 시간을 뜻하지 않는다.
- 실제 발동 이벤트에 연결하는 B/C는 기존 스킬의 대상·개수·진행 상태에 맞춰 Sprite나 시퀀스를 사용한다. `SetTargetWorld(index, worldPosition)`으로 시연용 세 대상 위치를 바꿀 수 있다. 레벨에 따른 실제 개수·판정은 기존 스킬 데이터가 계속 결정한다.
- 지속형 장판·유령 검은 실제 지속 시간 동안 유지하고, 표식의 파편은 실제 대상 사망 이벤트에서만 재생해야 한다. 전체 4초 시연을 그대로 실제 판정으로 사용하지 않는다.
- 진동 강하의 실제 이동은 기존 도약 어댑터가 담당한다. `PreviewCasterOffset`은 시연 씬에서 도약 모습을 보여 주기 위한 값이다.
- 캐릭터를 가리지 않도록 연출 기본 Order는 -10, 지면 예고와 그림자는 그보다 뒤다. 실제 배치에서는 대상과 같은 Sorting Layer를 쓰고 몸보다 낮은 Order로 맞춘다.
- 기존 공격 예고 `CombatFeedback/v1/Sprites/Telegraph_Impact.png`를 낙검·진동 강하에 재사용한다. 효과 패키지로 옮길 때 이 PNG와 메타 파일도 포함한다.
- 비활성화와 `Stop`은 모든 입자를 숨긴다. 일시정지 시 Unity timeScale 0에서는 자동 진행이 멈추며, 다른 정지 정책은 호출 시스템이 동일하게 적용한다.

## 재생성·검증

- `Tools > SoulShift > Art > Build Enemy Skill VFX (12)`로 이미지 임포트·프리팹을 재생성한다.
- `Docs/Checks/EnemySkillVfxChecks.cs`는 별도 검증 프로젝트의 Editor 폴더에서 실행한다. 12종 이미지의 투명도·픽셀 크기·PPU, 동적 시퀀스 차이, 정지 시 입자 정리, 물리 컴포넌트 없음, 시연 씬 위치 저장을 확인한다.
- Unity가 렌더링한 256장의 프레임을 `Docs/Checks/encode_enemy_skill_gifs.py`로 GIF로 인코딩한다. Pillow를 사용하며 이미지 에셋을 다시 그리지 않는다. GIF 프레임 수·크기·4초 길이·프레임 변화도 검사한다.
