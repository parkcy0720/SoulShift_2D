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

팀 공유 시 PNG와 `.meta`, Animations 폴더, 생성 Visual 프리팹, PlayerSpriteAnimator.cs, CharacterSpriteSetup.cs, PlayerTest.unity를 함께 커밋합니다.
