# 캐릭터 애니메이션 적용

`Assets/Scenes/Test/PlayerTest.unity`의 Player에 Animator와 PlayerSpriteAnimator가 연결되어 있습니다. Play 후 WASD로 8방향 이동, 정지 시 마지막 방향의 Idle, 빙의 상태 변경 시 해당 몸의 외형을 재생합니다. 기존 테스트 B 키의 `test_knight`도 기사 Controller에 연결됩니다.

- 시트 10개: 32 PPU, Point, 무압축, Mip Maps Off, Clamp, Full Rect.
- 고정 셀: 적 128×128 / 영혼 64×64, 모두 4열×8행, 중심 피벗.
- 행 방향: S, SW, W, NW, N, NE, E, SE.
- 캐릭터별 16개 Clip과 1개 Controller: Idle 8방향 / Walk 8방향.
- Idle 4 FPS, Walk 8 FPS, 영혼 Walk 6 FPS. 모든 Clip 반복.
- 클립은 SpriteRenderer의 Sprite만 바꾸며 위치나 충돌체를 움직이지 않습니다.
- 시간 정지, GameFlow가 Play가 아닌 상태, 게임 오버 요청 시 애니메이션도 정지합니다.

`PlayerSpriteAnimator`의 Forms에는 BodyDefinition.Id와 Controller를 매핑합니다. 기본 ID는 soul, knight, mage, assassin, golem이며 기존 테스트용 test_knight를 별칭으로 지원합니다. 새 몸 ID를 추가하면 Inspector에서 매핑을 추가합니다.

`Assets/_Project/Prefabs/Characters/Generated`의 5개 Visual 프리팹은 렌더링용입니다. 적 AI·충돌·공격은 포함하지 않습니다. 새 적에는 필요한 게임플레이 컴포넌트를 연결하고 Animator의 `Idle_S`, `Walk_NW` 같은 상태를 선택합니다.

Unity 메뉴 `SoulShift > Art > Apply Character Sprites`로 생성 과정을 다시 실행할 수 있습니다. 이 명령은 해당 생성 에셋을 갱신하고 현재 열린 씬의 PlayerMovement + PlayerStateController 오브젝트에 외형을 연결합니다. 기존 Sprite ID와 Clip/Controller 에셋 참조는 유지합니다. 씬은 검토 후 저장합니다.

검증: 10개 시트의 셀·피벗·임포트 설정, 80개 Clip 반복·키프레임 구성 확인. Play 모드에서 실제 프레임 진행을 확인하고 5종 + 테스트 기사 별칭의 Idle/Walk × 8방향 96개 상태와 192개 프레임 표본, 일시정지·재개를 검사했습니다. 플레이 검증 구간의 신규 콘솔 오류는 없었습니다.

## 적 4종 애니메이션 (#84)

기사·골렘·암살자·마법사 적은 `Assets/_Project/Animations/Enemies/<knight|golem|assassin|mage>/`의 전용 Controller `Enemy_<종류>.controller`를 쓴다. 위의 플레이어용 Controller와 Visual 프리팹은 수정하지 않는다.

- 상태 32개: `Idle_<방향>`, `Walk_<방향>`(위 Clip을 재사용), `Death_<방향>`, `Corpse_<방향>`. 방향은 S, SW, W, NW, N, NE, E, SE.
- Death: 방향당 6프레임(시트 6열×8행), 10 FPS, 반복 없음. Corpse: 방향당 1프레임(1열×8행). 스프라이트 이름은 `<종류>_death_8dir_<행×6+열>`, `<종류>_corpse_8dir_<행>`.
- `EnemyAnimator2D`(SoulShift.Enemies)가 이동 속도 벡터로 방향을 정해 Walk/Idle을 고르고, 멈추면 마지막 방향(공격 중에는 대상 방향)을 유지한다. 사망하면 Death를 재생하고 끝나면 Corpse로 전환한다. Animator가 Scaled Time이라 일시정지(timeScale 0)에서 함께 멈춘다.
- 프리팹: `Prefabs/Enemies/Enemy_Warrior`(기사)와 그 Variant `Enemy_Golem`·`Enemy_Assassin`·`Enemy_Mage`. 외형은 자식 `Visual`(SpriteRenderer·Animator·EnemyAnimator2D)에 있다.
- 재생성: `Tools > SoulShift > Enemies > Build Enemy Animations`, `Build Enemy Prefabs`. 여러 번 실행해도 기존 GUID와 참조를 유지한다.
- **임시값(TBD)**: 골렘·암살자·마법사 능력치(Body_*.asset 기본값), 충돌체 크기. 마법사 원거리 투사체는 미구현이며 기존 근접 피해 어댑터로 임시 처리한다. 자세한 내용은 `Docs/03_QA_AND_OPEN_ISSUES.md`.

팀 공유 시 PNG와 `.meta`, Animations 폴더, 생성 Visual 프리팹, PlayerSpriteAnimator.cs, CharacterSpriteSetup.cs, PlayerTest.unity를 함께 커밋합니다.
