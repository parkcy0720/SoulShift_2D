# 검기 파동 — 첫 자동 발동 스킬

- `KnightWaveSkill`에 공통 기반의 inventory/source/definition을 연결하고 Definition에는 `Skill_Knight_SwordWave`를 지정한다. Target Layers에는 적의 피해 Collider 레이어를 지정한다. 인벤토리에 이 정의를 획득하면 3초 후 첫 발사하며, 이후 3초마다 주변의 가장 가까운 생존 대상 방향으로 발사한다.
- 피해는 Lv1 30 → Lv5 48, 사거리 6, 검기 폭 0.6 → 1.0, 발사 수 1/1/2/2/3이다. 관통 제한은 없다. 각 투사체는 같은 피해 대상을 여러 Collider나 여러 프레임에 걸쳐 중복 타격하지 않는다.
- **기획 미정 임시값**: 탐색 반경 6, 이동 속도 8유닛/초, 추가 검기 부채꼴 전체 각도 20도, 동시 발사 방식. Inspector 값으로 분리했다. 기획 확정이나 밸런스 합의를 대신하지 않는다.
- Sprite는 선택 사항이다. 미지정이면 피해 판정만 실행한다. 지정하면 월드 공간 SpriteRenderer를 만들며, 색·정렬 순서는 Inspector로 조정한다. 최종 아트·사운드는 후속이다.
- 공통 source가 정지하면 발사 주기와 비행을 함께 멈춘다. 스킬 상실·비활성화·새 런 초기화는 남은 투사체를 제거한다. 육체 직접 전환과 영혼 상태는 source의 허용 상태를 따른다.
- 직접 확인: 정의 획득 후 적 둘을 같은 방향에 놓고 관통 피해 확인 → Lv3·Lv5 발사 수 확인 → Pause 중 비행/주기 정지 확인 → 스킬 상실·새 런 때 남은 비행 제거 확인. 메인 Scene 배치는 D 후속이며 공용 Scene/Prefab은 수정하지 않았다.
- `SkillProjectileRunner`는 `Launch`/`Step`/`Clear`/`Dispose`를 제공한다. `width`는 충돌 지름, `maxTargets <= 0`은 무제한 관통이다. `Step` 자체는 pause를 판단하지 않으므로 공통 기반의 허용된 step에서만 호출한다.
