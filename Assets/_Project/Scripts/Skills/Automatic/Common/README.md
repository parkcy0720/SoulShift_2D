# 자동 발동 스킬 공통 계약

- `AutoSkillBehaviour.Configure(inventory, source, definition)`으로 C 소유 인벤토리·플레이 상태 읽기 어댑터·정의를 연결한다. Inspector로도 연결할 수 있다.
- 정의는 기존 `SkillDefinition`의 레벨별 effects를 사용한다. 공통 키 `interval`은 초, `damage`는 고정 피해다. 현재 슬롯이 소유한 정의에서 값을 읽으며 동일 ID의 다른 에셋으로 수치를 덮어쓰지 않는다.
- 첫 발동은 전체 주기 뒤다. 프레임이 길어도 한 번만 발동하고 누적 지연은 버린다. 기존 효과를 먼저 진행한 뒤 새로 발동한다.
- 육체 교체는 인벤토리나 타이머를 초기화하지 않는다. 영혼 상태 발동 가능 여부는 `AutoSkillSource.CanCast`가 읽기 전용으로 제공한다. HP·정지 상태를 이 모듈에 복제하지 않는다.
- `CanCast=false`는 새 시전·쿨다운만 멈춘다. 기존 효과는 `CanAdvanceEffects`가 허용하면 계속 진행한다. 두 속성의 기본값은 기존 `CanSimulate`를 따라 기존 소스와 호환한다. `EnemyAutoSkillSource.CanAdvanceEffects`는 생존·공통 정지 조건을 독립해서 읽는다. 기절·밀쳐내기·거리 조건은 B의 `CanCast`에 둔다.
- 공통 정지 중 타이머·투사체·연속 효과는 유지한 채 멈춘다. 스킬 상실·컴포넌트 비활성화·새 런의 `source.RequestReset()`·재설정은 즉시 타이머와 효과를 정리한다. 비활성화 중에도 명시적 새 런 정리를 받는다.
- 파생 스킬은 `Cast(level)`, `AdvanceEffects(deltaTime)`, `ClearEffects()`를 구현한다. 외부 피해·이벤트 호출 전에 `RuntimeVersion`을 보관하고 뒤에 `IsRuntimeCurrent(version)`을 확인해 이전 런의 나머지 피해를 중단한다.
- `SkillTargetQuery`는 활성 생존 `IDamageable`을 부모에서 찾고 다중 Collider를 대상 하나로 합친다. 소유자 Transform과 그 자식은 제외한다. 아군 여부는 Inspector `targetLayers`로 명시한다. `Collect`는 대상 중심 거리순, `CollectAlong`은 이동 구간 접촉 거리순이다.
- 이 폴더는 공통 Scene/Prefab을 변경하지 않는다. 실제 GameFlow·플레이어 연결은 C 소유 어댑터, 메인 Scene 배치는 D와 연결한다.

소스 오브젝트가 파괴되면 일시정지와 구분해 남은 효과를 정리한다. `deltaTime == 0`이어도 정리하며, 투사체 소유자가 파괴되면 시뮬레이션 gate보다 먼저 정리한다.

현재 구현의 `SkillDefinition` 검증과 물리 조회에는 임시 컬렉션 할당이 있다. 장시간·다수 스킬/적 환경의 Profiler 검증은 별도로 수행해야 하며, 성능 목표를 만족했다고 간주하지 않는다.
