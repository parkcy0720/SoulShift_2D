# 빙의 가능한 시체의 파란 외곽선

기사·마법사·암살자·골렘의 현재 시체 스프라이트에 파란색 1픽셀 외곽선을 표시합니다. 기존 플레이어 외곽선과 같은 실루엣 재질을 사용하며, 원본 스프라이트를 주변 8방향에 1픽셀씩 이동해 몸 뒤에 그립니다. 색은 RGB(89, 230, 255)입니다. 8방향 시체 자세, 좌우 반전, 육체별 실제 크기를 따라갑니다.

`PossessionSystem`이 실행될 때 `CorpsePossessionHighlight`를 자동으로 추가합니다. 표시 대상은 `PossessionSystem.FindNearestCorpse()`가 반환하는 실제 E 키 대상 하나입니다. 빙의 거리 밖, 만료·소비·비활성화된 시체, 보스·잡몹에는 외곽선을 켜지 않습니다. 영혼 상태와 육체 상태 모두에서 빙의 대상을 표시합니다.

색상과 선 굵기는 `CorpsePossessionHighlight`의 `Outline Color`, `Outline Pixels`로 조정할 수 있습니다. 자발 이탈 여부와 빙의 거리의 판정은 기존 `PossessionSystem`을 따릅니다.

확인할 때 Play에서 시체에 접근하면 선이 켜지고, 떨어지거나 시체가 만료되면 꺼지는지 확인합니다. 가까운 시체가 여러 개면 E 키가 선택할 가장 가까운 대상 하나를 표시합니다. `Tools > SoulShift > 테스트 시체 소환` 메뉴로 육체 4종을 불러올 수 있습니다.

함께 전달할 파일은 이 폴더 및 메타, `Scripts/Player/CorpsePossessionHighlight.cs` 및 메타, `Scripts/Player/PossessionSystem.cs`의 자동 연결 변경입니다. Resources 폴더 구조를 유지해야 실행 시 재질을 읽을 수 있습니다.
