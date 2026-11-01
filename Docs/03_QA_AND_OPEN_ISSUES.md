# SOUL SHIFT QA와 미정 사항

구현 완료 여부와 기획 미정 항목을 한곳에서 관리한다. 게임 규칙은 [01_GAME_SPEC.md](01_GAME_SPEC.md)를 따른다.

### SoulUI HUD 적용 (#118, 2026-10-30)

- 제공된 SoulUI 런타임 이미지 5개를 32 PPU, Point, Clamp, 무압축, Mip Map Off로 가져왔다. 카운터 2개, 스킬 10개, 붕괴 3단계를 이름이 고정된 스프라이트로 분할한다.
- 640x360 HUD를 육체 상태 프레임, 보스 타이머·3단계 진행 표시, 처치·코인 배지, 붕괴 상태 링, 하단 스킬 10칸으로 교체했다. 코인·스킬·붕괴는 플레이어의 기존 컴포넌트를 읽기 전용으로 자동 탐색하며, 선택 데이터가 없는 Scene의 기존 HUD 동작은 유지한다.
- 붕괴 링은 100~51 안정, 50~11 경고, 10~1 위험, 0 숨김으로 표시한다. 시야 마스크의 상세 5단계 판정은 변경하지 않았다. 처치 수 데이터 소유자는 아직 없어 배지만 자리 표시로 둔다.
- 자동 검사 `PASS`: 원본 5개·분할 스프라이트 15개 임포트 설정, 생성 프리팹의 프레임·카운터·붕괴 3상태·보스 마커 3개·스킬 10칸 연결, HUDTest Scene 존재를 확인했다. Unity EditMode 전체 **260/260 PASS**, 실패·스킵 0.
- 직접 확인: `Assets/Scenes/Test/HUDTest.unity`에서 StartGame 후 B(육체 전환), K(피해), ESC(일시정지)로 상태 전환과 10초 붕괴 링 변화를 확인한다. 실제 게임 화면 육안 조정과 처치 수 연결은 후속이다.

### SoulUI HUD 배치 보정 (#123, 2026-10-31)

- 글자·막대 좌표를 프레임 이미지의 칸 위치(원본 픽셀을 재서 표시 크기 1/2로 환산)에 맞췄다. 진행 시간은 모래시계 장식 오른쪽 시간 칸, 다음 보스는 아래 긴 칸, 보스 진행 표시 3개는 링 중심, 처치·코인 값은 배지의 어두운 칸 안(코인은 이전에 칸 오른쪽 바깥), 초상화·붕괴 링은 프레임 링 중심(이전 12px 위)에 둔다.
- 좌상단 프레임 두 칸의 용도: 위 칸은 HP 막대+수치(영혼은 남은 시간 수치), 아래 칸은 육체일 때 붕괴 게이지(FR-U02 "HP와 분리된 붕괴 게이지", 색은 링과 같은 안정·경고·위험), 영혼일 때 남은 영혼 시간 게이지. `HUDController`에 선택 참조 `collapseFillImage`·`collapseFillColors`·`soulFillImage` 추가(비어 있어도 기존 동작). FR-U02는 붕괴 게이지 위치를 "하단 중앙"으로 적고 있어 위치 차이는 팀 확인 필요.
- 처치 수는 데이터 담당이 없어 코인과 같은 모양으로 `-`를 표시한다. 스킬 빈 칸은 불투명 어두운 배경 + 밝은 1px 테두리(`Outline`)로 구분한다.
- `SoulUIAssetImporter`: 사용 중단된 `TextureImporter.spritesheet`(CS0618) 대신 `ISpriteEditorDataProvider`로 분할한다. 같은 이름의 기존 spriteID를 재사용해 스프라이트 15개의 ID·HUD.prefab 참조가 바뀌지 않는다(재임포트 후 `.meta`에서 바뀐 것은 Multiple 모드에서 쓰지 않는 상위 `spriteID` 한 줄뿐).
- 확인(열린 에디터에서 Unity CLI로): 컴파일 경고·Console 오류 0, SoulUI 에셋 검증 15개 `PASS`, 생성 HUD 검증 `PASS`(게이지 2개 연결 검사 추가), Main.unity Play 1280x720 캡처로 영혼(시간 0:54·영혼 게이지)·육체(HP 63/100·붕괴 40 경고색 링·게이지) 배치 확인. EditMode 전체는 다시 돌리지 않음(HUD를 쓰는 테스트 없음). 스킬 아이콘이 찬 칸 모습은 스킬 획득 연결 후 확인.
- 글자(2026-11-01): 한글 픽셀 폰트 Galmuri v2.40.4(OFL, `Art/UI/Fonts/`, 라이선스 `Galmuri_OFL.txt` 동봉)를 적용했다. 육체명·영혼은 Galmuri9 크기 10(글자 높이 9px), HP·시간·다음 보스·카운터·스킬 레벨은 Galmuri7 크기 8(7px). 이 폰트는 해당 크기의 정수배에서만 선명하므로 크기를 바꿀 때 주의. 폰트 Import는 `HintedRaster`(안티에일리어싱 없음)로 생성 도구가 맞춘다. 모든 글자에 오른쪽 아래 1px 어두운 `Shadow`만 붙이고 외곽선은 쓰지 않는다. 다음 보스는 장식선과 아래 테두리에 걸치지 않게 아래 긴 칸 안쪽(7px)에 맞췄고, 보스 진행 표시 좌표를 정수로 바꿔 HUD의 모든 RectTransform 위치·크기가 정수다.
- 글자 확인: Game View를 640x360 고정 해상도·1x로 두고 Main Play 캡처(글자 켜고 끈 두 장의 차이)로 글자 영역을 픽셀 단위로 측정했다. 모든 글자가 칸 안에 있고 Console 오류·경고 0. Game View 설정은 에디터 개인 설정이라 커밋 대상이 아니다(Game 탭 해상도 목록에서 `640x360`, Scale 1x).

### 스킬 선택·교체 UI (#129, 2026-11-01)

- `UI/SkillSelectionController`: C의 `PlayerSkillSelectionBinding.Session` 상태를 따라 화면을 고른다. 선택(Choosing)은 후보 카드(아이콘·이름·새 스킬 / Lv.n → Lv.n+1·다음 레벨 효과·레벨 점 5개·NEW 표시)와 선택 버튼, 교체(Replacing)는 새 스킬 카드·보유 10칸·교체/취소다. 명령은 화면을 열 때 저장한 세션 ID로만 보낸다. 완료·취소·무효·조회 실패·START/결과 화면이면 닫는다. 열린 동안 `PauseReason.Selection`으로 정지하고 닫을 때 자기 사유만 푼다.
- 후보 표시 규칙 `UI/SkillSelectionRules`(정책 함수): 이미 5레벨인 스킬은 빼고 최대 3개(`maxCandidates`). 남은 후보가 0개면 코인 선택지 1장(`emptyCandidateCoinReward` 초기 100, FR-S10)을 보여 주고 고르면 같은 지갑에 한 번 지급한다. 두 규칙은 확정 사항이지만 C 세션에 아직 없어 UI 쪽에 두었다. 세션으로 옮길지 C와 협의 필요.
- 조회 실패(카탈로그에 없는 육체)는 화면을 열지 않고 경고만 남긴다. 게임이 멈추지 않게 하기 위해서다.
- 생성: `Tools > SoulShift > UI > Create Skill Selection Panel and Test Scene` → `Prefabs/UI/SkillSelectionPanel.prefab`(공통 화면 패널, 정렬 90으로 PAUSE 아래)·`Scenes/Test/SkillSelectionTest.unity`. 패널의 gameFlow·selection은 Scene에서 연결한다. 확인용 Scene에는 UI 확인용 스킬 12종·카탈로그(`Scenes/Test/SkillSelection/UITest_*`, 효과 수치 없음)를 만들고, 왼쪽 디버그 버튼(육체별 빙의, 10칸 채우기, 기사 3종 Lv.5, 비우기)으로 확인한다.
- 에셋: `Art/UI/SkillSelection`(원본 2배, 화면 50%). `SkillSelectionAssetImporter`가 Import 설정과 9-slice 테두리(패널 48, 카드 24, 버튼 18/10)를 맞추고, 화면에서는 `pixelsPerUnitMultiplier` 6.25로 테두리를 절반 두께로 그린다. NEW 배지 그림은 16px 폭발 모양이라 글자를 얹지 않았다. 카드는 가로 정렬이라 1·2장일 때도 가운데에 온다.
- HUD 스킬 10칸: 교체 화면과 같은 슬롯 틀로 바꾸고, 보유 스킬 아이콘(`SkillDefinition.Icon`)을 틀 안쪽 24x24에 둔다. 생성 HUD 검증은 칸 틀을 검사한다.
- 확인: 열린 에디터의 Pipeline 연결이 끊겨 임시 worktree batch mode로 확인. Play 검증 35/35 `PASS`(선택 정지·timeScale 0, 고른 뒤 재개, 빈 칸 Lv.1·레벨업 표시와 다음 레벨 설명, 이전 세션 ID 명령 거부, 10칸 교체는 고른 칸만 바뀜, 취소 시 10칸 유지, 5레벨 제외 2장, 후보 0개 코인 +100 한 번, Menu 정지 유지, 조회 실패 시 열지 않음, START에서 닫힘·새 런 초기화, 인벤토리 변경 시 무효화, HUD 10칸 아이콘·레벨), EditMode 전체 283/283 `PASS`. 640x360 렌더 텍스처 캡처로 선택·교체·코인·HUD 화면 배치를 확인했다. 실제 마우스 클릭·키보드 이동과 Main 배치는 `NOT_RUN`.
- 남은 일: C의 실제 스킬 12종 데이터·육체 4종 카탈로그가 들어오면 Main에 `PlayerSkillSelectionBinding`과 패널 배치. 선택 중 ESC는 기존 결정(`allowMenuDuringSelection` false)을 따른다.

### 시작·게임 오버·클리어 화면 SoulUI (#131, 2026-11-01)

- 에셋 `Art/UI/GameScreens`(640x360 1배 원본, 화면에 그대로 표시)·효과음 `Audio/UI/GameScreens`. `GameScreenAssetImporter`가 Point·압축 없음·Full Rect와 9-slice(메뉴 버튼 6/5, 결과 패널 8, 결과 카드 6)를 맞춘다. 로고(2172x724)만 336x112로 줄여 쓰므로 밉맵·Trilinear다.
- `GameScreenBuilder`가 화면을 만들고, `MainSceneBuilder`(Main)와 `ResultPanelGenerator`(TitleShopTest)가 같은 함수를 쓴다. 버튼 이름은 그대로라 `GameScreenController` 연결은 바뀌지 않는다. 결과 제목 v2는 문서 권장 300x60 대신 원본 320x64(1배)로 둬 픽셀 배율을 정수로 유지했다.
- 시작: 새벽 숲 배경·로고(위에서 40px, 336x112)·START/SHOP/QUIT. 메뉴 버튼(176x30, 글자 Galmuri11 크기 12 = 11px, 결과 화면 버튼도 같음)은 기본·선택·누름·비활성 4상태, 마우스를 올리면 선택(`SelectOnHover`)되어 키보드 선택과 같은 그림을 쓴다. 선택된 버튼 왼쪽에 커서 애니메이션(`MenuCursor`·`SpriteFrameAnimator`, unscaled 10fps). `GameScreenController`가 START·SHOP에서도 첫 버튼을 선택한다.
- 결과: 붉은/금빛 덮개, 제목, 결과 카드(`ResultScreenView`), RESTART·TITLE / TITLE, 클리어 반짝임 4개. 화면에 들어갈 때 값을 한 번 읽어 고정하고, 처치한 보스·마지막 육체는 진행 중에 모은다(Awake~OnDestroy 구독, 새 런에서 초기화).
- 결과 항목(TBD-12): Inspector `stats`(기본 5종 순서)·`hideUnavailable`(기본 켬). 데이터 연결이 없는 항목은 숨겨 지금 Main은 생존 시간·코인·마지막 육체 3장이 한 줄로 보인다. 처치 수는 집계 담당이 없어 항상 없음, 처치한 보스는 `bossDirector`를 연결하면(#128) 자동으로 나온다. 카드는 위 3·아래 2로 가운데 정렬하고 패널 높이를 줄 수에 맞춘다.
- 효과음: 버튼 이동·확인·취소, 게임 오버·클리어 진입. 볼륨 0.8·믹서 없음은 사운드 연결(FR-W05) 전 임시값이다. 화면이 열리며 첫 버튼이 자동 선택될 때는 이동 소리를 내지 않는다.
- 확인: 에디터 Pipeline 연결이 끊겨 임시 worktree batch mode. Main 재생성·정적 검사(결과 화면 데이터 참조 포함) 통과, Play 검증 26/26 `PASS`(START 표시·배경·첫 버튼 선택·커서 이동, START→PLAY, GAME_OVER 카드 3장·숨김 2장·코인 1,200·마지막 육체 기사 아이콘·생존 시간, 패널 한 줄 크기·카드 정수 좌표, 전체 표시 시 '-'와 아래 줄 좌표, RESTART 초기화 후 새 값, TITLE→START, CLEAR 표시·반짝임·커서, CLEAR→START), EditMode 전체 283/283 `PASS`. 640x360 렌더 텍스처 캡처로 화면 배치 확인. 실제 마우스·키보드 입력과 소리는 `NOT_RUN`(에디터 직접 확인 필요).
- 남은 일: 결과 항목 확정(TBD-12), 처치 수 집계 담당, 사운드 볼륨·믹서, Pause·상점 화면에도 같은 버튼·패널 적용(후속).

### 코인 관리 API 구현·검증 (2026-10-27)

- 최신 develop `61b76bcb`에서 분리한 `codex/coin-wallet`에 `CoinWallet`을 구현했다. 미병합 스킬 선택 PR #69에 의존하지 않는다. 읽기 전용 잔액, 양수 획득, 변경 후 알림, 명시적 새 런 초기화를 제공한다.
- 수량 0·음수·int 범위 초과는 전체 거부하며 잔액과 알림을 보존한다. 저장 범위를 게임상의 코인 상한으로 정한 것은 아니다. 육체/영혼 획득 가능 판정은 후속 드롭 수집기가 A의 상태를 확인한다. 확률·수량·상점 소비·영구 저장 정책은 추가하지 않았다.
- 신규 EditMode 10개 사례: 초기 0, 누적/변경 후 알림, 0·음수·int.MinValue 거부, 저장 경계/오버플로 거부, 새 런 초기화·반복 초기화·재획득, 비활성/재활성 유지, 비활성 중 명시적 초기화, 인스턴스별 상태 격리를 다룬다.
- 별도 C# 컴파일 `PASS`: Unity 6000.0.82f1 Roslyn과 실제 Unity/NUnit/TestRunner 참조로 Skills 런타임·전체 테스트 코드(기존 58 + 신규 10) 컴파일 성공. 기존 Inspector 필드 CS0649 경고 외 오류 없음. 공백·Assets GUID 중복 검사 `PASS`.
- Unity Test Runner `BLOCKED`: Skills 폴더 복사본과 로컬 캐시 Test Framework/NUnit을 사용하는 별도 임시 프로젝트에서 전체 Skills EditMode를 시도했다. 권한 적용 실행에서도 라이선스 초기화 대기·연결 소실 후 90초 `TEST_TIMED_OUT`, 결과 XML 없음. 68개 테스트의 실행 PASS를 확인하지 못했다. CLI 업데이트 확인도 CDN DNS 오류로 실패해 설치된 1.0.0-beta.12를 사용했다.
- D(박서현) 후속: HUD가 동일한 지갑의 `Changed`를 구독하고 활성화 즉시 `Balance`를 조회한다. `GameFlow.RunResetRequested`에서 비활성 지갑에도 `ResetForNewRun()`을 호출한다. 자동 배선은 이번 범위에 포함하지 않는다.
- 직접 확인: Test Runner → EditMode → `SoulShift.Skills.Tests.CoinWalletTests`(10개). D 연결 후 획득 즉시 HUD 갱신, 재활성 시 현재 잔액 표시, 육체 전환 시 유지, 일반/비활성 중 재시작 시 0을 확인한다. 실제 Scene/HUD/재시작 통합·PlayMode·빌드 `NOT_RUN`. 공용 Scene·Prefab 및 A/B/D 코드는 수정하지 않았다.

## 1. 반드시 통과할 MVP 검사

### 게임 흐름

- [ ] 타이틀에서 시작하면 `PLAY`로 전환되고 영혼 상태로 시작한다.
- [ ] ESC로 일시정지하면 게임 시간, AI, 보스 타이머, 붕괴가 모두 멈춘다.
- [ ] 상점은 화면 진입과 타이틀 복귀가 가능하며 구매 기능은 없다.
- [ ] 게임 오버·클리어 후 재시작하면 모든 런 데이터와 월드 오브젝트가 초기화된다.

### 플레이어와 전투

- [ ] WASD 조합으로 8방향 이동과 방향 표시가 정상이다.
- [ ] 육체가 공격받으면 HP만 감소하고 붕괴는 변하지 않는다.
- [ ] 육체 HP 0에서 영혼 전환 없이 즉시 게임 오버된다.
- [ ] 영혼은 공격·넉백·상태 이상을 무시한다.
- [ ] 영혼은 일반 장애물과 적을 통과하지만 맵 경계는 통과하지 못한다.
- [ ] 영혼의 약한 자동 공격으로 일반 적에게 피해를 줄 수 있다.
- [ ] 영혼으로 60초 동안 빙의하지 못하면 게임 오버된다.
- [ ] 4종 육체의 기본 공격 방식이 서로 구분된다.

### 빙의와 붕괴

- [ ] 일반 적 시체가 10초 동안 남고 물리 충돌은 없다.
- [ ] 여러 시체 중 가장 가까운 유효 시체에 빙의한다.
- [ ] 보스와 잡몹에는 빙의 안내가 없고 E 입력도 무시된다.
- [ ] 육체→육체 직접 빙의 시 기존 몸이 사라지고 스킬은 유지된다.
- [ ] 새 육체는 최대 HP와 붕괴 100으로 시작한다.
- [ ] 붕괴는 육체 상태에서 약 2분 동안 100에서 0으로 감소한다.
- [ ] 붕괴 0과 자발 이탈은 몸 소멸·스킬 1개 상실·영혼 전환을 한 번만 실행한다.
- [ ] 붕괴 감소에 따라 시야 마스크가 플레이어의 화면 좌표를 따라간다.

### 능력

- [ ] 빙의 후 능력 선택 중 전체 플레이가 정지한다.
- [ ] 동일한 1-4레벨 스킬 재획득 시 같은 슬롯에서 1레벨 오른다.
- [ ] 10슬롯이 찬 상태에서 미보유 스킬을 얻으면 교체 화면이 열린다.
- [ ] 교체를 취소하면 빙의와 기존 스킬은 유지되고 새 스킬만 포기한다.
- [ ] 영혼 전환 시 무작위 스킬 하나를 슬롯째 잃는다.
- [ ] 적과 플레이어의 같은 스킬은 같은 효과와 수치를 사용한다.
- [ ] 기사·마법사·암살자·골렘 각각 빙의하면 후보의 풀이 그 육체의 스킬 3종이고 다른 육체의 스킬이 섞이지 않는다(TC-35).
- [ ] 5레벨까지 오른 스킬은 같은 육체로 다시 빙의해도 후보에 나타나지 않는다(TC-34).

### 적과 드롭

- [ ] 적이 카메라 밖, 맵 경계 안의 유효 위치에 생성된다.
- [ ] 잡몹은 사망 즉시 사라지고 코인 또는 물약을 드롭한다.
- [ ] 드롭은 시간으로 사라지지 않는다.
- [ ] 육체 상태에서만 드롭이 자석 이동 후 획득된다.
- [ ] 영혼이 드롭에 접근해도 획득·소비되지 않는다.
- [ ] 장시간 플레이 후 풀링되지 않은 적·투사체·드롭이 계속 증가하지 않는다.

### 보스와 시간

- [ ] 1차·2차·최종 보스가 각각 5:00, 10:00, 15:00에 생성된다.
- [ ] 이전 보스가 살아 있어도 예정된 다음 보스의 생성을 막지 않는다.
- [ ] 동시에 존재하는 보스가 서로 제거되거나 타이머를 공유하지 않는다.
- [ ] 중간 보스를 처치하지 않아도 시간 제한 게임 오버가 발생하지 않는다(DEC-01).
- [ ] 중간·최종 보스전에도 일반 적과 잡몹이 계속 생성된다.
- [ ] 중간 보스는 일반 적과 크기·실루엣으로 구분된다.
- [ ] 최종 보스 처치 시 전투를 멈추고 `CLEAR`로 전환한다.

### UI와 그래픽

- [ ] HP와 붕괴 게이지가 별개로 읽힌다.
- [ ] 10개 스킬 슬롯이 640x360에서 식별된다.
- [ ] 중앙 선택 패널이 필수 전투 정보를 과도하게 가리지 않는다.
- [ ] 플레이어 청록 외곽선과 영혼광이 어두운 시야에서도 보인다.
- [ ] 모든 픽셀 에셋이 32 PPU, Point, 무압축, Mip Map Off 기준을 따른다.

## 2. 우선 확정해야 할 미정 사항

미정인 항목을 AI가 임의로 확정하지 않는다. 관련 기능을 만들기 전 팀이 값을 정하거나, Inspector 데이터와 한 곳의 정책 함수로 격리한다.

| 우선순위 | 미정 사항 | 필요한 시점 |
| --- | --- | --- |
| 높음 | 영혼 기본 공격의 공격력·사거리·주기·대상 선택. 임시값 적용 중: 피해 10·사거리 4·주기 1초·가장 가까운 1명 (#107, **제안값, 팀 합의 대기**) | 영혼 전투 완료 전. 2026-10-30: 임시값을 그대로 쓰고 나중에 팀이 다시 합의 |
| 결정됨 | 육체별 스킬 12종 전부 MVP 구현, 후보 3개 중 1개 선택, 5레벨 스킬은 후보 제외, 수치는 게임 규칙 9.1절 초기값(2026-10-30) | 완료. 수치는 밸런스 테스트 후 조정 |
| 결정됨 | 후보가 0개(빙의한 육체의 스킬 3종이 모두 5레벨)이면 선택 화면에 코인 100 선택지를 표시하고 선택 시 지급(2026-10-30, 초기값) | 완료. 지급 수치는 밸런스 테스트 후 조정 |
| 결정됨 | 적은 자기 종류의 스킬 3종을 쓰고 레벨은 시작 1·5:00 이후 2·10:00 이후 3(2026-10-30) | 완료. 적 스킬 구현은 B·C가 협의 |
| 결정됨 | 보유 스킬은 영혼 상태에서도 발동(2026-10-30) | 완료 |
| 결정됨 | 육체는 적 스킬의 기절·둔화·밀쳐내기를 받고 영혼은 받지 않음(2026-10-30). A가 구현 | 구현 대기 |
| 높음 | 잡몹 수치(HP 30·속도 2·공격력 3·주기 1.5초·사거리 0.8, 임시값 TBD-17), 잡몹 종류 수·생성 비율·드롭 확률. 프리팹 `Mob_ShadowA`를 `SpawnSettings`에 넣는 일은 D, `DropSettings`는 C | 잡몹 밸런스 확인 전 |
| 높음 | 잡몹의 코인·물약 확률과 수량 | 드롭 작업 전 |
| 높음 | 자석 반경·속도, 최대 HP에서 물약 소비 여부 | 드롭 작업 전 |
| 결정됨 | 보스 처치 제한 시간(타임아웃)은 없다(DEC-01). 보스 생성과 타임아웃의 처리 순서 문제는 해당 없음 | 완료 |
| 높음 | 육체 공속 수치를 공격 주기(초)로 바꾸는 환산식 (제안: 주기 = 10 ÷ 공속, 팀 합의 대기) | 육체 3종 공격 구현 전 |
| 중간 | 마법사 사거리·투사체 속도·최대 수명·명중 반지름 (제안: 사거리 5, 속도 8유닛/초, 수명 1초, 반지름 0.15, 팀 합의 대기) | 마법사 플레이 테스트 후 |
| 높음 | 골렘 원형 범위 공격 사거리 (제안: 반지름 2유닛 Inspector 임시값, 팀 합의 대기) | 골렘 밸런스 확인 전 |
| 결정됨 | 암살자 찌르기는 "좁은 범위"의 가장 가까운 1명. 사거리 1유닛이 너무 좁아 1.5유닛으로 늘렸다(2026-10-30, 임시값). 각도는 쓰지 않는다 | 완료. 밸런스 확인 후 재합의 |
| 결정됨 | 암살자 판정은 사거리 안 최근접 1명이며 각도 개념은 쓰지 않는다(2026-10-30) | 완료 |
| 중간 | 육체 HP·이속의 실제 단위 (TBD-13). 임시 환산 HP×10, 이속×0.3으로 4종 에셋을 통일했다(#75). 기획 §8 원본 → 에셋: 기사 10·10 → 100·3, 마법사 10·7 → 100·2.1, 암살자 7·13 → 70·3.9, 골렘 15·5 → 150·1.5. 환산 비율은 기획서에 없는 **제안값, 팀 합의 대기**(박채연 확인 필요) | 육체 4종 데이터 확정 전 |
| 결정됨 | 생성된 적의 추적 — **결정(2026-10-27, A 박채연): 생성 즉시 플레이어 추적·유지**. B `EnemyDefinition.AlwaysChase`(#67)로 구현, D `SpawnDirector`는 이 옵션이 꺼진 적만 탐지 범위 경고(2026-10-28) | 완료 |
| 중간 | 붕괴 단계별 시야 반경과 암전 강도 (TBD-08). **임시값**(#124): 반경은 `CollapseVisionProfile.EvaluateRadius`가 붕괴 `Value` 100·50·30·10·0에서 9·7·5·3.5·2.5유닛을 지나도록 구간마다 직선으로 이어 연속 축소, 육체 상태의 원 밖은 완전 불투명 검정, 가장자리 폭 0.6(Inspector `edgeSoftness`), 반경 추종 0.35초(Inspector `transitionSeconds`). 붕괴 100에서도 반경 9라 16:9 화면 모서리는 조금 가려진다 — #99·#124. 단계별 경고 표시는 미구현. 영혼 상태는 미정이라 덮지 않음 | 시야 테스트 후 |
| 중간 | 적 생성 거리·수량·난이도 배율·적 종류 가중치 (TBD-09, 배율 값은 미정. `SpawnSettings` 구간별 `healthMultiplier`·`damageMultiplier` 기본 1로 연결 완료 — #59·#66. 적 4종은 모든 구간 가중치 1(균등)인 **임시값** — #84·#66) | 첫 플레이 빌드 후 |
| 중간 | 맵 크기(임시 80x56타일, 이동 가능 70x46) | 맵 확정 전 / 적 생성 작업 전 |
| 결정됨 | 적 탐지·추적 정책 — 박채연 결정: 생성 즉시 추적·유지(1안), `EnemyDefinition.AlwaysChase`로 구현 (#67) | 완료. 메인 Scene에서 생성 직후 추적·경고 없음 확인(2026-10-28, #66) |
| 중간 | 보스 패턴과 중간 보스 보상의 영혼 상태 처리·회복 상한 | 보스 프로토타입 후 |
| 낮음 | 상점 상품·가격·영구 재화 | MVP 이후 |
| 낮음 | 최종 BGM·효과음·연출 강도 | 기능 완성 후 |

### E 입력 우선순위 확정 (2026-10-26, #53)

- 영혼 상태의 E는 범위 안 가장 가까운 유효 시체에 빙의한다. 시체가 없으면 아무 동작도 하지 않는다.
- 육체 상태에서 범위 안에 유효 시체가 있으면 직접 빙의하고(몸 소멸 알림·스킬 상실 없음), 없으면 자발 이탈한다.
- 시체가 없을 때 E를 잘못 눌러도 바로 이탈한다. 오입력 방지 장치(별도 키·길게 누르기)는 두지 않기로 했다.
- 입력 분기는 `PossessionSystem`의 한 곳에서만 처리한다. 팀 확인은 PR 리뷰로 한다.

### 적 탐지·추적 정책 (2026-10-27, #67)

- 문제: `SpawnDirector`는 카메라 화면 밖(여유 2 + 띠 4)에서 적을 생성한다. 가장 먼 생성 위치는 카메라 중심에서 약 20유닛인데, `Enemy_Warrior`의 `detectionRange`가 6이라 `EnemyBrain2D`가 생성 직후 Idle로 남아 플레이어가 6 안에 들어오기 전에는 추적하지 않았다(PR #50 리뷰에서 확인).
- **박채연 결정: 생성 즉시 추적·유지(1안).** 일반 적은 화면 밖에서 생성된 직후부터 플레이어를 추적하고, 거리와 무관하게 추적을 유지한다. 탐지 범위 안에 들어오기를 기다리지 않는다. 결정 출처: [PR #50 코멘트](https://github.com/parkcy0720/SoulShift_2D/pull/50#discussion_r4385872281).
- 구현: `EnemyDefinition.AlwaysChase`(기본 꺼짐)를 켜면 `EnemyBrain2D`가 탐지 범위 검사를 건너뛰고 대상이 있는 동안 계속 추적한다. 옵션이 꺼진 적은 기존 탐지 범위 동작 그대로다. `Enemy_Warrior`만 켰고 `detectionRange`는 원래 값 6을 유지한다.
- 유지되는 동작: 공격은 기존 `AttackRange`와 공격 주기를 따르고, 일시정지·사망 시 정지한다. 대상이 없으면 여전히 Idle이다.
- D(박서현) 확인 필요: `AlwaysChase`가 켜진 적에게는 #50의 "최소 생성 거리 > 탐지 범위" 경고가 의미 없다. 경고 조건 정리는 D가 `Scripts/Core/`에서 처리한다. B는 `Scripts/Core/`를 수정하지 않았다.

### 영혼 자동 공격의 미정 값 분리 (2026-10-30, #107)

- 기획서 §영혼은 "영혼 공격의 수치는 아직 미정"이라고만 적고 있다. `SoulAutoAttack`의 값은 모두 Inspector 임시값이며 **게임 규칙 확정이 아니라 제안값(팀 합의 대기)** 이다.
- 임시값: 피해 10, 사거리 4유닛, 주기 1초(맞힌 적이 있을 때만 쿨타임 시작), 대상은 사거리 안 살아 있는 적 중 가장 가까운 1명. 방향과 무관하게 사거리 안이면 공격한다. 대상 레이어는 `Enemy`. 시체(`IsAlive` false)는 대상이 아니다.
- 정한 근거: 피해 10은 `Enemy_Warrior` HP 100을 약 10초에 잡게 하는 값이다. 영혼 제한 시간 60초 안에 여러 마리를 잡을 수 있는지 보려는 임시 기준이다. 사거리 4는 카메라 세로 10유닛 화면 안쪽 적이 닿도록 잡은 값이다. 둘 다 기획 근거는 없다.
- 영혼 공격 연출 `SoulAttackEffect`와 육체 4종 연출 `BodyAttackEffect`는 아트 연결일 뿐 수치에 영향을 주지 않는다. 합의로 값이 바뀌면 `SoulAutoAttack`의 Inspector 값만 고친다.
- 기사 사거리 확인 필요: `Body_Warrior.asset`의 `attackRange`는 1.5인데 기사 휘두르기 이펙트 아트는 지름 3~4유닛 크기라 범위와 맞지 않아 보인다. 사거리를 바꾸려면 `Body_Warrior.asset`·`Body__TestKnight.asset` 담당(B·C)과 합의가 필요하다. 이번 작업에서는 바꾸지 않았다.
- 마법사 투사체 8방향 스프라이트·적중 이펙트는 `PlayerProjectileLauncher` 수정이 필요해 #106으로 분리했다. 적 4종 공격 모션은 B와 합의 후 진행한다.

### 스킬 획득 구현의 미정 정책 분리 (2026-10-10)

- 5레벨 재획득은 `SkillInventory.EvaluateMaxLevelReacquisition`에 격리했다. 현재 `MaxLevelPolicyRequired`를 반환하고 슬롯·레벨·변경 알림을 변경하지 않는다. 이는 게임 규칙 확정이 아니라 호출자에게 결정을 요청하는 보류 상태다. 자동 포기·보상은 구현하지 않았다.
- 슬롯이 가득 찬 신규 스킬은 `ReplacementRequired`를 반환한다. 교체·취소 화면 및 공통 정지는 D 연결 작업으로 남는다. 후보 부족 처리도 여전히 미정이다.

### 공속 환산 구현의 미정 정책 분리 (2026-10-26)

- 기획서 §8은 육체별 공속을 수치(기사 10, 마법사 13, 암살자 5, 골렘 5)로만 정하고 공격 주기(초)로의 환산식은 정하지 않았다.
- 현재 `BodyDefinition.AttackIntervalSeconds` 한 곳에서 `공격 주기(초) = 환산 기준값 ÷ 공속`으로 계산한다. 환산 기준값은 Inspector의 `attackIntervalBase`이며 기본 10이다. 이는 게임 규칙 확정이 아니라 **제안값(팀 합의 대기)** 이다.
- 제안값 적용 결과: 공속 10 → 1초, 공속 5 → 2초, 공속 13 → 약 0.77초. 합의가 바뀌면 기준값 또는 `AttackIntervalSeconds`의 계산식만 고치면 된다.
- 마법사·암살자·골렘의 사거리·각도·투사체 속도도 기획서에 없으므로 구현 시 Inspector 임시값으로 두고 이 문서의 미정 사항에 추가한다.

### 골렘 원형 범위 공격의 미정 값 분리 (2026-10-27, #47)

- `Body_Golem`의 공격력 15·공속 5는 기획서 §8 수치를 그대로 쓴다. 공격 주기는 #46 환산식으로 2초다.
- HP·이속: 기획 §8 원본 수치는 HP 15·이속 5이고, 에셋에는 임시 환산 수치(HP×10, 이속×0.3)인 **HP 150·이속 1.5**를 넣었다(#75). 환산 비율은 제안값이며 팀 합의를 기다린다(TBD-13).
- 원형 공격 사거리는 기획서에 수치가 없다. `Body_Golem.attackRange`를 반지름 2유닛으로 둔 것은 **제안값(팀 합의 대기)** 이며 Inspector에서 바꾼다. 판정은 기사와 같이 적 Collider가 원과 겹치면 사거리 안으로 본다.
- 생성 위치가 적 탐지 범위(6)보다 멀어 생성된 적이 플레이어를 추적하지 않는 문제가 보고됐다. 2026-10-27 PR #50 리뷰에서 **1안: 생성 즉시 플레이어 추적**으로 정했다(A 박채연). 화면 밖에 생성된 일반 적은 플레이어가 탐지 범위 안으로 들어오기를 기다리지 않고 바로 접근하며, 멀어져도 추적을 유지한다. 공격은 기존 `AttackRange`·공격 주기를 쓰고, 일시정지·사망 시 멈추는 동작은 그대로다.
  - 구현 분담: B가 `EnemyBrain2D`에 탐지 거리 검사를 건너뛰는 추적 시작 API를 추가하고, D의 `SpawnDirector`가 생성 직후 이 API를 호출한다(Inspector 토글로 끌 수 있게). 대상 Transform만 지정하는 `SetTarget`은 탐지 거리 검사에서 다시 Idle이 되므로 부족하다.
  - 그 전까지 B의 #67(`Enemy_Warrior` 탐지 범위 6 → 25 임시 조정)으로 생성 직후 추적은 되지만, 25보다 멀어지면 추적이 멈춘다. `SpawnDirector`는 최소 생성 거리가 탐지 범위보다 멀면 Prefab별로 한 번 경고한다.
  - 검증 기준: 플레이어를 맵 중앙에 세워 둔 채 화면 밖에 생성된 적이 스스로 화면 안으로 들어와 접근하는지, 일시정지 시 멈추고 재개 시 다시 추적하는지 확인한다.

### 암살자 찌르기 공격의 미정 값 분리 (2026-10-27, #48)

- `Body_Assassin`의 공격력 15·공속 5는 기획서 §8 수치를 그대로 쓴다. 공격 주기는 #46 환산식으로 2초다.
- HP·이속: 기획 §8 원본 수치는 HP 7·이속 13이고, 에셋에는 임시 환산 수치(HP×10, 이속×0.3)인 **HP 70·이속 3.9**를 넣었다(#75). 환산 비율은 제안값이며 팀 합의를 기다린다(TBD-13).
- 사거리 안에서 가장 가까운 살아 있는 적 1명만 찌르고 그 대상을 바라본다. 거리가 정확히 같으면 Physics2D 결과 순서와 무관하게 x, 그다음 y가 작은 적을 고른다. 이 기준은 `PlayerAutoAttackController.IsPreferredTarget` 한 곳에만 있고, 기사·골렘의 방향 선택도 같은 기준을 쓴다. 이전에는 거리가 같을 때 결과 순서에 따라 정해졌다.
- "좁은 범위"의 사거리 1유닛과 각도 30°는 **제안값(팀 합의 대기)** 이며 Inspector에서 바꾼다.
- 기획서 §8은 공격 중 대상 방향을 바라보게 하고, 찌르기는 그 대상 1명만 맞힌다. 그래서 현재 각도는 판정에 쓰이지 않는다. 각도를 이동 방향(`PlayerMovement.FacingDirection`) 기준으로 적용할지는 팀 합의 후 정한다.

### 마법사 투사체 구현의 미정 정책 분리 (2026-10-27, #49)

- 기획서 §8의 마법사 수치(공격력 7, 공속 13)는 `Body_Mage` 에셋에 그대로 넣었다. 공격 주기는 #46 환산 제안값으로 10 ÷ 13 ≈ 0.77초다.
- 기획서에 없는 값은 **제안값(팀 합의 대기)** 이다. 사거리 5는 `Body_Mage.attackRange`, 투사체 속도 8유닛/초·최대 수명 1초·명중 반지름 0.15는 플레이어의 `PlayerProjectileLauncher` Inspector 값이다.
- HP·이속: 기획 §8 원본 수치는 HP 10·이속 7이고, 에셋에는 임시 환산 수치(HP×10, 이속×0.3)인 **HP 100·이속 2.1**을 넣었다. 기사 에셋(기획 10·10 → 100·3)과 같은 비율이며, #75에서 골렘·암살자도 이 비율로 맞췄다. 환산 비율은 제안값이며 팀 합의를 기다린다(TBD-13).
- 무작위 대상 선택은 `PlayerAutoAttackController.SetProjectileTargetPicker` 한 곳에서 바꿀 수 있다. 기본은 사거리 안 살아 있는 후보 중 균등 무작위다.
- 투사체는 발사 시점 대상 방향으로 직진하며 추적하지 않는다. 진행 경로에서 처음 닿은 살아 있는 적에게 한 번 피해를 주고 사라진다(선택한 대상이 아니어도 먼저 닿은 적이 맞는다). 일반 장애물은 무시한다.
- 투사체는 프레임마다 유효 이동 거리 = min(속도×deltaTime, 남은 수명×속도, 이동 방향의 이동 가능 범위 끝까지 남은 거리)만 명중 검사한다. 그 구간 안의 대상은 그대로 한 번 맞고, 구간 끝에서 수명이 다했거나 경계에 닿으면 회수한다. 수명·경계 너머의 대상은 맞히지 않는다.
- `BodyBasicAttackKind.RandomProjectile`은 에셋 정수값 충돌을 피하려고 4로 고정했다. `CircleArea`(2, 골렘 #47)와 `Stab`(3, 암살자 #48)은 develop에 병합됐고 값은 그대로 유지한다.
- 재현: 프로젝트를 Edit mode로 열고 `unity command script run Docs/Checks/PlayerMageProjectileChecks.cs`를 실행한다. 정상 결과는 `Player mage projectile: 21 checks PASS`다. 저장된 Scene이 열려 있고 GameFlow.Instance가 없는 Edit mode여야 한다. 테스트 Scene에서는 M 키로 마법사 육체로 전환한다.

### 적 구간별 난이도 배율 API (2026-10-27, #59)

- **배율 값은 미정(TBD-09)이며 API만 제공한다.** 구간별 체력·공격력 배율 값은 확정하지 않았다.
- `EnemyLifecycle2D.ApplyDifficulty(float healthMultiplier, float damageMultiplier)`로 개체별 배율을 적용한다. 공유 원본인 `EnemyDefinition` 값은 바꾸지 않고 런타임 값에만 곱한다. 배율은 누적되지 않고 원본 기준으로 덮어쓰며 기본값은 1이다.
- 체력 배율은 `EnemyHealth`의 최대·현재 체력에 적용한다(생성 직후 호출 가정, 그 외에는 현재 체력 비율 유지). 공격력 배율은 `EnemyMeleeDamageAdapter`가 `definition.AttackDamage × DamageMultiplier`로 적용한다.
- 0 이하·NaN·무한대 값이 하나라도 있거나 사망한 적이면 아무것도 바꾸지 않고 `false`를 반환한다. `Configure`로 정의를 다시 적용하면 배율은 1로 돌아간다.
- 호출 연결은 D(박서현) 담당이다. `SpawnSettings`의 구간 항목에 배율(기본 1)을 추가하고 `SpawnDirector`가 `Instantiate` 직후 호출하면 된다. B는 `Scripts/Core/`를 수정하지 않았다.

### 적 4종 프리팹·애니메이션 임시값 (2026-10-28, #84)

- **아래 수치는 모두 임시값(TBD)이다.** `Enemy_Golem`·`Enemy_Assassin`·`Enemy_Mage` EnemyDefinition은 `Body_*.asset`의 체력·이동속도·공격력·사거리와 공격 주기(`attackIntervalBase ÷ attackSpeed`)를 그대로 옮겼고, 탐지 범위 6·항상 추적·시체 10초는 `Enemy_Warrior`와 같다. 기사는 기존 `Enemy_Warrior` 수치를 유지한다.
- 충돌체 크기(골렘 1.2, 암살자 0.75, 마법사 0.8, 기사 0.85)도 임시값이다.
- **마법사 적의 원거리 투사체는 이번 범위가 아니다.** 기존 `EnemyMeleeDamageAdapter`로 사거리 5 안에서 즉시 피해를 주는 임시 처리다.
- `SpawnSettings.asset`은 수정하지 않았다. 새 프리팹 3종이 스폰되려면 D(박서현)가 `SpawnSettings`의 구간별 항목에 `Enemy_Golem`·`Enemy_Assassin`·`Enemy_Mage` 프리팹과 가중치(TBD-09)를 추가해야 한다.
- 구성: 루트는 물리·AI·시체(SpriteRenderer 없음), 자식 `Visual`에 SpriteRenderer·Animator·`EnemyAnimator2D`. 3종은 `Enemy_Warrior`의 Variant(정의, Body 연결, 충돌체 크기, controller만 override). 적 전용 controller는 `Animations/Enemies/<종류>/Enemy_<종류>.controller`이며 플레이어용 controller·Visual 프리팹은 수정하지 않았다.
- 사망 시 `EnemyLifecycle2D`의 회색 색칠은 `EnemyAnimator2D`가 있는 프리팹에서는 하지 않는다. 시체 빙의 가능 시간·소비·만료는 기존 `EnemyCorpse` 그대로다.
- 재생성: `Tools > SoulShift > Enemies > Build Enemy Animations`, 이어서 `Build Enemy Prefabs` (여러 번 실행해도 결과 동일).

### 보스 3종 BossDirector 임시값 (2026-10-28, #86)

- 기준은 `Soul_Shift_요구사항_명세서.md` v1.1(DEC-01)이다. 01·02·03 문서의 "등장 후 5분 내 처치, 실패 시 게임 오버" 규칙은 폐기된 규칙이라 구현하지 않았고 `BossDefinition`에 제한 시간 필드를 두지 않았다. 위 문서들의 옛 규칙은 2026-10-30 문서 정리(PR #113)에서 제거했다.
- **모든 수치는 임시값(TBD)이며 팀 합의 대기다.** HP는 기획서 값에 육체와 같은 ×10 환산(TBD-13)을 쓰고 공격력은 그대로 쓴다.

| 보스 | 등장 | HP(기획→에셋) | 공격력 | 이속 | 공격 범위 | 공격 주기 | 보상 | 크기 |
|---|---|---|---|---|---|---|---|---|
| `Boss_Mid1` | 5분 | 30→300 | 15 | 1.5 | 1.5 | 1.5초 | 코인 50·HP 30 | 2배 |
| `Boss_Mid2` | 10분 | 50→500 | 30 | 1.8 | 2.0 | 1.2초 | 코인 100·HP 50 | 2배 |
| `Boss_Final` | 15분 | 100→1000 | 50 | 2.0 | 2.5 | 1.0초 | 클리어 | 3배 |

- 이동·공격 수치, 크기 배율, 틴트 색(연붉은/연파랑/보라), `AlwaysChase` 켬, 탐지 범위 10(미사용), 생성 거리 10·여유 반경 1.5·위치 시도 16회는 기획서에 없는 임시값이다. 보상 지급은 구현하지 않았고 `BossDirector.BossDefeated(index, coin, hp)` 이벤트만 발행한다(인스턴스당 1회). 지급은 구독하는 팀원이 처리한다.
- 구조: `BossDefinition`(ScriptableObject, `EnemyDefinition` 참조·등장 인덱스·IsFinal·보상·프리팹·크기 배율)과 `EnemyDefinition`을 수정하지 않는 별도 에셋 3세트, `Enemy_Warrior` Prefab Variant 3종(루트 2/2/3배, `Visual` 틴트). 보스는 `EnemyDefinition.LeavesPossessableCorpse=false`로만 시체·빙의를 막고 프리팹의 `EnemyCorpse`는 남겼다. 에셋·프리팹은 `Tools > SoulShift > Bosses`로 재생성한다.
- `RunClock.BossTimeReached(i)`와 `BossDefinition.SpawnIndex`를 1:1로 매핑해 인덱스별 1회 생성하고, 이전 보스가 살아 있어도 정시에 생성한다(FR-B05). 최종 보스 사망 시 중간 보스가 남아 있어도 `GameFlow.Clear()`를 호출한다(TC-18, 같은 런 중복 방어). 재시작(`RunResetRequested`)에서 보스·구독·기록을 정리한다.
- 생성 위치는 `SpawnDirector.TryFindSpawnPosition`이 public이지만 카메라가 확정되기 전에 호출하면 오류가 나서 재사용하지 않고, `BossDirector`가 플레이어 기준 거리·맵 범위 클램프·겹침 검사로 정한다. `Core/`·`SpawnSettings`·`SpawnDirector`·`EnemyDefinition`은 수정하지 않았다.
- **확인하지 못한 것:** 메인 Scene에 `BossDirector`를 배치·연결한 실제 플레이(배치는 이 작업 범위 밖), 보스 프리팹의 시각·충돌체 체감, 실전 접촉 피해(`EnemyMeleeDamageAdapter` 연결 확인), 최종 보스 패턴 3개·등장 배너·HP 바·효과음·BGM·보상 지급(후속), 보스 사망 시 일반 적 동시 처리 같은 같은 프레임 경합 사례.

### 육체별 스킬 후보 데이터 (2026-10-26)

- C의 `BodySkillCandidateCatalog.GetCandidates(bodyId, out candidates)`로 A의 `BodyDefinition.Id`에 대응하는 원본 후보를 조회한다. A의 데이터·어셈블리를 수정하지 않고 안정적인 ID로 연결한다.
- Inspector에서 육체별 스킬 목록을 설정한다. 조회 시 요청한 육체 항목만 검사하며, 해당 육체 ID가 중복되거나 그 목록에 중복 스킬 ID·잘못된 스킬·누락 참조가 있으면 `InvalidConfiguration`을 반환한다. 다른 육체 항목의 오류는 정상 육체 조회를 막지 않는다. 전체 설정 검사는 `IsValid`와 `OnValidate`에서 수행한다. 미등록 육체는 `BodyNotConfigured`, 명시적 빈 목록은 `Success`와 빈 목록으로 구분한다.
- 후보 개수·추첨·부족분 대체·5레벨 후보 제외 정책은 확정하지 않았다. 설정된 순서대로 전체 후보를 제공하며, 빈 목록·조회 실패를 자동 선택 완료나 보상으로 처리하지 않는다. 5레벨 재획득은 기존 `MaxLevelPolicyRequired`를 유지한다.
- 다음 연결 계약: A의 `PossessionSystem.Possessed`에서 새 육체 ID를 전달하고, C가 선택 세션·획득 처리를 담당한다. D는 후보 표시·교체 화면·공통 정지를 담당한다. 이벤트 구독·선택 세션·실제 UI·Scene 배치는 이번 구현에 포함하지 않는다.

### 육체별 스킬 12종 확정 (2026-10-30)

- 기획서 v2.6 §13.1 기준으로 육체 4종이 각각 자동 발동 스킬 3개(총 12개)를 갖는 것으로 확정했다. 기사: 유령 검진·검기 파동·낙검의 비, 마법사: 연쇄 번개·떠도는 불씨·서리 지대, 암살자: 사방 비수·그림자 추격·죽음의 표식, 골렘: 대지의 맥동·진동 강하·거석 투척. 규칙은 [01_GAME_SPEC.md §9.1](01_GAME_SPEC.md), 요구사항은 FR-S09·TC-35이다.
- 빙의 후보의 풀은 빙의한 육체의 스킬 3종이다. `BodySkillCandidateCatalog`의 육체 ID(`knight`·`mage`·`assassin`·`golem`)별 후보를 이 12종으로 채우는 일은 C 작업이다. 현재 카탈로그는 `test_knight` 샘플뿐이며 A의 코드·데이터는 수정하지 않는다.
- 같은 날 추가 결정(박채연): 12종 모두 MVP에 구현하고, 후보는 3개씩 보여주고 1개를 고른다. **5레벨 보유 스킬은 후보에서 제외**한다(TBD-03). 피해량·주기·범위·성장 수치는 박채연이 정하도록 위임해 [01_GAME_SPEC.md §9.1](01_GAME_SPEC.md)에 **초기값**으로 기록했다(TBD-04). 스킬 한 번 피해는 소속 육체 기본 공격력의 2배 이상으로 정했다. 밸런스 테스트 후 조정한다.
- 후보가 0개이면 스킬 선택 화면에 "코인 100" 선택지를 표시하고, 선택하면 코인 100을 지급한다(FR-S10, TC-36). 선택 중 플레이 정지는 다른 선택 화면과 같다. 화면 표시는 D, 후보 계산과 코인 지급 결정은 C의 선택 세션이 맡는 것이 자연스럽고, 지급은 코인 관리 API로 처리한다. 담당은 C·D와 협의해 정하며 이번 PR에서는 코드를 수정하지 않았다. 현재 `SkillSelectionSession`은 빈 후보를 `EmptyCandidatesPolicyRequired`로 보류하므로 "코인 선택지" 상태로 바꿔야 한다.
- 적 스킬 레벨 지정과 영혼 상태 스킬 발동은 같은 날 추가로 확정했다(아래 "스킬·상태이상·임시값 추가 결정").
- C 구현에 필요한 변경: 현재 `SkillSelectionSession`은 5레벨 재획득을 `MaxLevelPolicyRequired`로 보류한다. 확정 규칙에 맞춰 후보 목록에서 5레벨 보유 스킬을 빼야 한다. 코드는 C 담당이라 이번 PR에서 수정하지 않았다.
- 스킬 조합은 추후 개발 범위다.

### 스킬·상태이상·임시값 추가 결정 (2026-10-30)

- **적 스킬:** 적 4종이 자기 종류의 스킬 3종을 플레이어와 같은 효과·수치로 쓴다. 적 스킬 레벨은 진행 시간으로 정한다: 시작 1레벨, 1차 중간 보스(5:00) 등장 이후 2레벨, 2차 중간 보스(10:00) 등장 이후 3레벨. 보스 처치 여부와 무관하다. "이후"는 보스 **등장** 시각 기준으로 해석했다. 보스의 스킬은 대상이 아니다(FR-S11, TC-38). 구현은 B(적)·C(스킬 데이터)가 협의한다.
- **영혼 상태 스킬:** 보유 스킬은 영혼 상태에서도 발동한다(FR-S12, TC-39).
- **플레이어 상태이상:** 육체는 적 스킬의 기절·둔화·밀쳐내기를 받고 영혼은 받지 않는다(FR-P10, TC-37). A가 `PlayerStatusEffects`로 구현하며 B·C의 스킬이 이 컴포넌트를 호출한다.
- **임시값(나중에 팀이 다시 합의):** 영혼 공격 피해 10·사거리 4·주기 1초(TBD-05), HP×10·이속×0.3·공격 주기 = 10 ÷ 공속·보스 HP ×10(TBD-13), 마법사 사거리 5·골렘 반경 2. 이 값들은 임시로 그대로 쓰고 다시 합의하기 전에는 확정하지 않는다.
- **암살자 사거리:** 찌르기 판정은 사거리 안 최근접 1명이며 각도는 쓰지 않는다. 1유닛이 너무 좁아 1.5유닛으로 늘렸다(임시값). 위 #48 기록의 "각도 30°"는 판정에 쓰이지 않으므로 무시한다.
- **코인 100 지급 담당:** C가 후보 계산·지급, D가 선택 화면을 맡는다(제안대로).

## 3. 현재 확인된 문서 충돌

- 기획서 v2.1에는 최종 보스전에서 일반 적·잡몹 추가 생성을 중단한다고 적혀 있다.
- 2026-10-02 회의에서는 중간·최종 보스전에도 일반 적과 잡몹을 계속 생성하기로 결정했다.
- 개발 기준은 회의 결정이며, 위 QA도 계속 생성하는 동작을 기대한다.
- 원본 기획서를 다음 버전으로 개정할 때 진행 규칙, 예외 상황, MVP 목록, 기존 TC-31을 함께 수정해야 한다.

## 4. 테스트 결과 기록

별도 QA 문서를 만들지 말고 필요한 경우 이 표에 행을 추가한다.

| 날짜 | 빌드·커밋 | 검사 항목 | 결과 | 문제와 조치 |
| --- | --- | --- | --- | --- |
|  |  |  | `PASS / FAIL / BLOCKED / NOT_RUN` |  |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (로컬 변경) | 스킬 정의·10슬롯 런타임/테스트 코드 별도 C# 컴파일 | `PASS` | Unity 6000.0.82f1 제공 컴파일러, 실제 Unity/NUnit 및 .NET Standard 2.1 참조 사용. 에디터 import·테스트 실행 통과를 의미하지 않는다. |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (로컬 변경) | 스킬 기본 구조 EditMode 10개 테스트 사례 | `BLOCKED` | Unity CLI 실행 시 Rosetta 2 미설치로 에디터 시작 실패, 테스트 보고서 미생성. Rosetta 2가 준비된 환경에서 Test Runner 재실행 필요. |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (로컬 변경) | 스킬 기본 구조 플레이 모드, 실제 육체 전환·재시작 통합 | `NOT_RUN` | 개인 확인용 Scene 및 A/D 연결 후 실행 필요. 기본 저장·조회만 구현했으며 획득·교체·상실·실제 패시브 적용은 후속 범위. |
| 2026-10-10 | #6 / feat/6-skill-data-inventory (동일 코드의 임시 복사본) | 스킬 기본 구조 Unity EditMode 10개 테스트 사례 재검증 | `PASS` | Rosetta 2 설치 후 Unity 6000.0.82f1에서 실행. 10개 통과, 실패·스킵 0개. 보고서: `/private/tmp/soulshift-skills-editmode.xml`. 열린 원본 에디터 보존을 위해 Assets/Packages/ProjectSettings 복사본 사용. 이전 EditMode BLOCKED 해소, 플레이 모드 통합은 여전히 NOT_RUN. |
| 2026-10-26 | #9 / feat/9-enemy-corpse-base | 적 1종 탐지·추적·공격 요청·피해·사망 1회·Trigger 시체와 10초 유효 시간 | `PASS` | 최신 `develop` 기준 Unity 6000.0.82f1 전체 EditMode 47개와 적 시체 PlayMode 3개 통과, 실제 `PossessionSystem` 탐색·소비 연동 8개 점검 통과. 실패·스킵 0개, 컴파일 성공, Console 오류·경고 0. 실제 E 키 수동 입력과 플레이어 피해 적용은 후속 통합 범위다. |
| 2026-10-26 | #38 / feat/38-enemy-melee-damage | 기사 적 공격 요청을 실제 플레이어 육체 HP 피해로 연결 | `PASS` | 최신 `develop` 기준 Unity 6000.0.82f1 전체 EditMode 48개와 적 시체 PlayMode 3개 통과. 실제 `PlayerStateController` 대상 정상 피해·동일 주기 중복 방지·범위 밖·영혼·일시정지·재구독 6개 통합 점검 통과. 실패·스킵 0개, 컴파일 성공, 최종 Console 오류·경고 0. 애니메이션·이펙트·사운드·넉백은 제외 범위다. |
| 2026-10-27 | #67 / fix/67-enemy-detection | 생성 즉시 추적·유지 정책(`EnemyDefinition.AlwaysChase`, `Enemy_Warrior`만 켬) | `PASS` | Unity 6000.0.82f1 batch mode 전체 EditMode 73개 통과(신규 5개: 거리 100·극단 거리 추적 유지, 옵션 꺼짐 시 기존 탐지 범위 동작, 일시정지·재개, 사망 정지, `AttackRange`·공격 주기 유지), 실패·스킵 0개, 컴파일 오류 0. 적 근접 피해 6개·빙의 연동 8개·기사 자동 공격 12개 점검 통과. 박채연 결정(PR #50)이며 임시 탐지 범위 25 조정은 되돌려 6으로 복원했다. 정지한 플레이어 대상 실제 접근·일시정지·재개 확인은 `SpawnDirector`(PR #50) 병합 후 가능해 `NOT_RUN`. |
| 2026-10-26 | #40 / feat/40-knight-auto-attack | 기사 육체의 자동 대상 선택과 부채꼴 근접 기본 공격 | `PASS` | Unity 6000.0.82f1 전체 EditMode 48개와 적 시체 PlayMode 3개 통과. 기사 데이터·전용 Scene, 최근접 방향, 부채꼴 다중 피해, 범위·각도 제외, 쿨타임, 영혼·일시정지·게임 오버·시체 제외 11개 점검 통과. 기존 빙의 8개와 적 근접 피해 6개 회귀 점검도 통과. 실패·스킵 0개, 컴파일 성공, 최종 Console 오류·경고 0. 영혼과 나머지 육체 3종의 공격은 후속 범위다. |
| 2026-10-26 | #46 / feat/46-attack-speed | 육체 공속 수치의 공격 주기 환산과 기사 기존 동작 유지 | `PASS` | Unity 6000.0.82f1 전체 EditMode 68개 통과. 기사 자동 공격 점검 12개(공속 10→1초·5→2초·13→10/13초·기준값 변경 환산 1개 추가) 통과, 기사 데이터의 공속 10·공격 주기 1초 유지 확인. 실패·스킵 0개, 컴파일 성공. 환산식(주기 = 10 ÷ 공속)은 팀 합의 대기 제안값이다. |
| 2026-10-27 | #47 / feat/47-golem-area | 골렘 육체의 원형 범위 자동 기본 공격과 기사 회귀 | `PASS` | Unity 6000.0.82f1 batch mode에서 컴파일 오류 0, 전체 EditMode 68개 통과(실패·스킵 0). `Docs/Checks/PlayerGolemAutoAttackChecks.cs` 15개 점검 통과: 골렘 데이터(HP 15·이속 5·공격력 15·공속 5→2초)와 `PlayerCombatTest` G 키 연결, 사방 4명 동시 피해·이벤트 1회, 최근접 방향, 사거리 밖 제외, 2초 쿨타임과 동일 주기 중복 방지, 대상 없음 시 쿨타임 미시작, 시체 제외, 영혼·일시정지·게임 오버 미공격. 기존 `PlayerKnightAutoAttackChecks.cs` 12개 그대로 통과. 사거리 2유닛은 제안값이다. Play mode 수동 확인(G 키 전환 후 실제 적 처치)은 `NOT_RUN`. |
| 2026-10-27 | #48 / feat/48-assassin-stab (#47 위에 작업) | 암살자 육체의 최근접 1명 찌르기 자동 기본 공격과 기사·골렘 회귀 | `PASS` | Unity 6000.0.82f1 batch mode에서 컴파일 오류 0, 전체 EditMode 68개 통과(실패·스킵 0). `Docs/Checks/PlayerAssassinAutoAttackChecks.cs` 16개 점검 통과: 암살자 데이터(HP 7·이속 13·공격력 15·공속 5→2초)와 `PlayerCombatTest` H 키 연결, 최근접 1명만 피해·이벤트 1회, 대상 방향, 같은 방향·뒤쪽·사거리 밖 적 미피해, 2초 쿨타임과 동일 주기 중복 방지, 같은 거리에서 생성 순서와 무관한 선택, 대상 없음 시 쿨타임 미시작, 더 가까운 시체 건너뛰기, 영혼·일시정지·게임 오버 미공격. 기사 12개·골렘 15개 점검 그대로 통과. 사거리 1유닛·각도 30°는 제안값이다. Play mode 수동 확인(H 키 전환 후 실제 적 처치)은 `NOT_RUN`. |
| 2026-10-27 | #49 / feat/49-mage-projectile (develop 61b76bc 병합 후, #60 골렘·#63 암살자 포함) | 마법사 육체의 무작위 대상 투사체 기본 공격 | `PASS` | Unity 6000.0.82f1 batch mode에서 컴파일 오류 0, 전체 EditMode 68개 통과(실패·스킵 0). `Docs/Checks/PlayerMageProjectileChecks.cs` 21개 통과(리뷰 [P2] 반영으로 수명이 0.01초일 때 0.6유닛 앞 대상 제외, 경계 x=1에서 x=0.8 발사 시 x=1.4 대상 제외, 유효 구간 안 대상은 한 번만 피해를 받는 점검 3개 추가): 마법사 데이터(공격력 7·공속 13·주기 10/13초)와 `PlayerCombatTest` 연결, 사거리 안 발사·명중 시 피해 7을 한 번만 적용, 쿨타임, 무작위 선택 고정 함수와 후보가 사거리 안 대상뿐임, 사거리 밖은 발사·쿨타임 시작 없음, 맵 경계·최대 수명 제거, 일반 장애물 무시, 일시정지 중 이동·명중 정지 후 재개, `RunResetRequested`로 투사체 정리, 12회 발사 후 생성 오브젝트 1개(풀링), 영혼·게임 오버·시체 제외. 회귀: 기사 자동 공격 12개, 골렘 15개, 암살자 16개, 빙의 탐색 8개, 적 빙의 8개, 적 근접 피해 6개 통과. `BodyBasicAttackKind`는 None 0·MeleeCone 1·CircleArea 2·Stab 3·RandomProjectile 4로 양쪽 변경을 모두 유지했다. 투사체 속도·수명·사거리·HP·이속은 제안값(팀 합의 대기). |
| 2026-10-27 | #49 / feat/49-mage-projectile | #49 점검 중 실행하지 못한 항목 | `NOT_RUN` | 적 시체 PlayMode 3개, `CollapseReviewChecks`(batch mode에는 프레임 루프가 없어 `deltaTime`이 0이라 "Need nonzero deltaTime" 점검이 성립하지 않음), Play 모드 육안 확인(M 키 마법사 전환 후 발사·피격·경계 제거). 새 점검 3개를 수정 전 코드에 돌려 실패하는지는 확인하지 않았다. 임포트 로그에 `com.unity.2d.pixel-perfect` 5.0.3 Editor 변환기의 CS0234 8건이 있었으나 프로젝트 코드 오류는 없고 이 PR이 패키지를 바꾸지 않았다. |
| 2026-10-27 | #75 / feat/75-body-stat-scale | 육체 HP·이속 임시 단위 통일(HP×10, 이속×0.3, 제안값·팀 합의 대기) | `PASS` | `Body_Golem` HP 15→150·이속 5→1.5, `Body_Assassin` HP 7→70·이속 13→3.9. 기사·마법사와 공격력·공속·사거리는 그대로다. Unity 6000.0.82f1 batch mode에서 컴파일 오류 0, 전체 EditMode 85개 통과(실패·스킵 0). 기사 12개, 골렘 15개(에셋 기대값 150·1.5로 수정), 암살자 16개(70·3.9로 수정), 마법사 21개, 적 근접 피해 7개 점검 통과. Play 모드 체감 확인(이속·생존 시간)은 `NOT_RUN`. |
| 2026-10-27 | #59 / feat/59-enemy-difficulty | 적 구간별 난이도 배율 API (체력·공격력 배율, 잘못된 값 거부, 사망 후 무시, 배율 1 회귀) | `PASS` | 최신 `develop` 기준 Unity 6000.0.82f1 batch mode 전체 EditMode 80개 통과(신규 난이도 사례 12개 포함), 실패·스킵 0개, 프로젝트 스크립트 컴파일 오류 0. 실제 `PlayerStateController` 대상 적 근접 피해 통합 점검 7개(공격력 배율 1.5 → 피해 15, 원본 공격력 유지 1개 추가) 통과. 배율 값은 미정(TBD-09)이며 API만 제공한다. `SpawnDirector` 호출 연결·PlayMode는 D 후속 범위라 `NOT_RUN`이다. |
| 2026-10-10 | 스킬 획득·레벨업 로컬 변경 (동일 코드의 임시 복사본) | Unity 6000.0.82f1 Skills EditMode 기존 10개 + 신규 11개 | `PASS` | 총 21개 통과, 실패·스킵 0개. 신규 획득, 1~4레벨 재획득, 가득 찬 상태의 레벨업/교체 필요 결과, 5레벨 정책 보류, 입력 거부, 변경 알림, 개별 런 상태와 초기화 확인. 보고서: `/private/tmp/soulshift-skills-acquisition-editmode.xml`. 최초 라이선스 연결 지연 해소 후 실행. |
| 2026-10-10 | 스킬 획득·레벨업 로컬 변경 | 실제 빙의·선택 UI·공통 정지·재시작 Play 모드 통합 | `NOT_RUN` | C 획득 API만 구현. A 빙의 이벤트 및 D UI/정지 연결 후 팀 검증 필요. 교체·취소·상실·효과 적용은 이번 범위 밖. |
| 2026-10-10 | #11 / feat/11-skill-acquisition-levelup / develop 0d04d73 + 기능 변경 | 최신 develop 통합 Skills EditMode 21개 | `PASS` | Unity 6000.0.82f1 임시 복사본에서 21개 통과, 실패·스킵 0개. 보고서: `/private/tmp/soulshift-skills-acquisition-develop-editmode.xml`. 실제 A/D Play 모드 통합은 NOT_RUN. |
| 2026-10-10 | #16 / feat/16-forest-map | TC-21 맵 경계 이동과 카메라 (숲 맵 확인용 Scene) | `PASS` | 작성자가 Play 모드에서 육안 확인: 경계 이동 차단, 카메라 추적·맵 끝 정지, 소품 충돌, 정렬, 픽셀 표시. 항목별 수치 기록은 없음. 시야 마스크 중심 추적(FR-D04)은 마스크 미구현으로 `NOT_RUN`. 플레이어 충돌은 A의 PlayerMovement 연결 상태에서만 확인. |
| 2026-10-27 | #58 / feat/58-run-reset (60fa91a) | TC-03·04·05·06·07·10·11·16 플레이어 담당 QA (`PlayerTest` Play 모드, 테스트 육체 `test_knight`) | `PASS` | 피격 시 HP 30→25·붕괴 100 유지(03), HP 0 즉시 GameOver·영혼 전환·소멸 알림 없음(04), 붕괴 0에서 영혼 전환(05), 시체 없이 E로 자발 이탈·소멸 알림 1회·영혼 60초(06), 영혼 피해 미적용(07), 시체 E로 육체·HP 최대·이동속도 적용(10), 육체에서 다른 시체 E로 직접 전환·소멸 알림 없음(11), 영혼 시간 만료 GameOver(16). 적 피격은 `TakeDamage` 호출로 대체, 붕괴·영혼 시간은 내부 값을 줄여 확인(실제 2분·60초 대기 아님). 기본 공격 적용과 스킬 유지는 B·C 범위라 확인하지 않음. 콘솔 오류 0. |
| 2026-10-27 | #58 / feat/58-run-reset (60fa91a) | TC-20 플레이어 부분: 게임 오버 후 재시작·일시정지 후 계속·비활성 중 재시작 | `PASS` | 재시작 시 영혼 상태·영혼 60초·붕괴 0·시작 위치·속도 0·게임 오버 표시 해제, 다시 빙의 가능. 계속하기는 상태 유지. 플레이어·컴포넌트를 끈 채 재시작해도 초기화, 같은 런에서 껐다 켜기는 초기화하지 않음. 적·시체·아이템 등 월드 초기화는 각 담당 범위. |
| 2026-10-27 | #73 / feat/73-soul-collision (bc987ba) | TC-08 영혼 장애물·적 통과, 맵 경계 차단 | `PASS` | 임시 벽(Obstacle·Enemy·MapBoundary 레이어)과 실제 `Enemy_Warrior` 프리팹으로 Play 모드 확인. 영혼: 장애물·적 통과, 경계 앞에서 정지. 육체: 장애물·적·경계 모두 앞에서 정지. 재시작 후 영혼 충돌 재적용, 콘솔 오류 0. `Enemy` 레이어(10번) 신설 팀 합의. |
| 2026-10-27 | #58 / develop | TC-02 WASD 8방향 이동·방향 애니메이션 | `PASS` | 박채연이 `PlayerTest`에서 키보드로 직접 확인(자연스러움). |
| 2026-10-27 | #71 / feat/71-possession-effect (d042f7e) | 빙의 연출(8방향 일어서기 + 이펙트)과 연출 중 무적 | `PASS` | Play 모드 확인: 빙의 직후 연출·무적·피해 없음, 종료 후 기본 애니메이션 복귀·피해 적용, 육체→육체 직접 전환에서 재생, 일시정지 중 연출·무적 정지, 연출 중 이탈 시 끊김·무적 미잔존, 콘솔 오류 0. 화면 자연스러움은 박채연이 직접 확인. 기사만 연출(나머지 육체는 아트 대기). |
| 2026-10-28 | #84 / feat/84-enemy-prefabs-animation | 적 4종 프리팹·Death/Corpse clip·적 전용 controller·`EnemyAnimator2D` | `PASS` (EditMode·PlayMode 자동 검사) | `develop` 기준선 EditMode 138개 통과 → 신규 34개 포함 172개 통과, 실패 0, 종료 코드 0. PlayMode 16개(기존 3 + 신규 13) 통과, 실패 0. 신규 검사: 4종 구성 요소·Variant·정의·Body id 연결, id 중복 없음, controller 상태 32개×4, Death 6프레임(10FPS, 반복 없음)·Corpse 1프레임·스프라이트 누락 없음, 방향 매핑, 추적 중 Walk·사거리 안 Idle, 사망→Death→Corpse 전환, 시체 빙의 가능·소비, 일시정지(timeScale 0) 중 사망 애니메이션 정지. 생성 메뉴 2회 실행 시 clip·controller·프리팹·정의 파일 해시 동일. `NOT_RUN`: 눈으로 보는 Play 확인(외형·크기·충돌체 체감), `SpawnDirector` 실제 스폰 경로(`SpawnSettings` 미수정), 실제 `PlayerStateController`로의 시체 빙의 E 입력 흐름, 마법사 투사체(범위 아님). |
| 2026-10-30 | #107 / feat/107-attack-effects (694e5b3) | 영혼 자동 공격 기본 동작 (`PlayerTest`, Unity Editor Play 모드, `Enemy_Warrior` 소환) | `PASS` (일부) | 영혼 상태에서 사거리 안 `Enemy_Warrior`에 주기마다 피해가 들어가 HP가 줄어드는 것을 확인(임시값 피해 1일 때 100→92→81→76, 피해 10으로 올린 뒤 40까지 감소). 방향과 무관하게 사거리 안이면 공격하고 Play를 끄면 소환한 적도 사라져 Scene이 바뀌지 않음. 컴파일 오류 0. 임시값은 피해 10·사거리 4·주기 1초(팀 합의 대기). `NOT_RUN`: 시체 제외·빙의 후 공격 중지·일시정지 중 중지·게임 오버 중 중지, 수치 근거 없는 상태의 밸런스 체감, 자동 테스트(EditMode/PlayMode) 작성. |
| 2026-10-30 | #107 / feat/107-attack-effects (694e5b3) | 영혼·육체 4종 공격 연출(`SoulAttackEffect`, `BodyAttackEffect`)과 시트 연결 | `NOT_RUN` | 컴파일 오류 0, Player.prefab 연결 확인(영혼: 자세 48·시전 7·적중 7·끈 56 프레임, 기사·테스트 기사: 몸동작 48·이펙트 56, 골렘: 48·7, 암살자: 48·56, 마법사: 48·0). 시트는 AI로 제작된 이미지라 칸 크기(영혼 64px·육체 128px·골렘 이펙트 256px)와 행 순서(S,SW,W,NW,N,NE,E,SE)를 이미지 크기와 모양으로 추정했다. 방향이 맞는지, 프레임 위치가 튀지 않는지, 빙의·일시정지 중 연출 정리는 `Main` Scene에서 육안 확인이 필요해 `NOT_RUN`. `PlayerCombatTest` Scene의 Player는 prefab이 아니라 연출이 동작하지 않는다. 마법사 투사체·적중 이펙트는 #106, 적 공격 모션은 미구현. |
| 2026-10-30 | #107 / feat/107-attack-effects (278fdfc + 점검 파일 추가) | 영혼 자동 공격 자동 점검 `Docs/Checks/PlayerSoulAutoAttackChecks.cs` 17개 | `PASS` | Unity 6000.0.82f1 batch mode(임시 폴더 복사 실행 후 삭제)에서 17개 통과. 최근접 1명만 피해 10·사거리 밖 제외·주기 1초와 동일 주기 중복 방지·`AttackPerformed` 1회·방향 갱신, 대상 없음 시 쿨타임 미시작, 가까운 시체를 건너뛰고 산 적 공격·시체만 있으면 미공격, 빙의 중 영혼 공격 중지와 영혼 복귀 직후 재공격, 일시정지·게임 오버 중 미공격. 이로써 위 #107 `NOT_RUN` 중 시체 제외·빙의 후 중지·일시정지·게임 오버·자동 테스트 항목을 닫는다. 여전히 `NOT_RUN`: 공격 연출 방향·프레임 위치 육안 확인(`Main` Scene), 밸런스 체감. 참고: 빙의 연출은 마법사·암살자·골렘 시트(`PossessionBodies_v1`, 48칸)도 #71(e6d0e07)에서 `Player.prefab`에 연결돼 있어 위 #71 행의 "기사만"은 현재 해당하지 않는다. |
| 2026-10-28 | #86 / feat/86-boss-director (#85 브랜치 `bc63f96` merge 위) | 보스 3종 생성·사망·클리어 연결과 보스 프리팹 | `PASS` | Unity 6000.0.82f1 batch mode에서 컴파일 오류 0, 전체 EditMode 182개(기준선 develop 138 + #85·신규 포함)와 PlayMode 25개 통과, 실패·스킵 0. 신규 PlayMode 9개: 5·10·15분 각 1회 생성, 이전 보스 생존 중 다음 보스 생성, 일반 적 생성 지속, Pause 중 정지·재개, 재시작 후 잔존 보스 0과 이벤트 중복 없음, 빙의 불가·시체 없음, 보상 이벤트 1회, 최종 보스 처치 시 CLEAR(중간 보스 생존), Clear 중복 방어. 일부러 버그를 넣어 테스트 7개가 실패함을 확인했다. 메인 Scene 배치 플레이·체감 확인은 `NOT_RUN`. 수치는 모두 임시값(TBD). |
| 2026-10-30 | feat/player-status-effects (develop 629d869 기준) | 육체 상태이상(기절·둔화·밀쳐내기, FR-P10)과 암살자 사거리 1→1.5 | `PASS` | Unity 6000.0.82f1 batch mode(프로젝트 복사본)에서 `Docs/Checks/PlayerStatusEffectChecks.cs` 35개 통과: 기절 중 이동 0·더 긴 기절 유지·해제 후 이동 복귀, 둔화 30%→속도 2.1·더 강한 둔화만 적용(곱하지 않음)·해제, 밀쳐내기 속도 = 거리÷시간·입력 이동과 합산·종료 후 복귀, 영혼·빙의 연출 무적은 면역, 영혼 전환·새 육체 진입 때 해제, 일시정지 중 지속 시간 정지, 잘못된 인자 거부. 암살자 16개·기사 12개 점검 회귀 통과. `Player.prefab`에 `PlayerStatusEffects` 추가(13줄). `NOT_RUN`: Play 모드에서 실제 적 스킬로 받는 상태이상(적·스킬 구현 후), 벽 앞 밀쳐내기 체감, 암살자 1.5유닛 체감. 적·스킬 쪽 호출은 B·C 구현 범위. 직접 확인용으로 테스트 키 컴포넌트 `PlayerTestStatusKeys`(1 기절·2 둔화·3 밀쳐내기)를 추가했고 컴파일 확인. Scene에는 붙이지 않았다. |
| 2026-11-02 | #107 / feat/107-attack-effects (develop 23d2022 병합 후) | 병합 후 `Player.prefab`의 영혼 자동 공격이 실제 적 프리팹을 맞히는지 | `PASS` (수정 후) | develop 병합 중 `Player.prefab` 충돌을 풀면서 `SoulAutoAttack` 컴포넌트 머리 8줄(`m_GameObject`·`m_Enabled` 등)이 빠져 컴포넌트가 꺼져 영혼 공격이 나가지 않았다(Main Scene에서 사용자가 확인). 머리를 복원했고, 실제 Player·Enemy_Warrior 프리팹을 쓰는 점검 5개를 `PlayerSoulAutoAttackChecks`에 추가해 총 22개 PASS(영혼 상태에서 적 체력 100→90). 깨진 프리팹으로는 이 점검이 실패함을 확인했다. 상태이상 35개도 PASS. 기존 점검은 `targetLayers`를 직접 덮어써서 프리팹 직렬화 오류를 잡지 못했었다. `NOT_RUN`: Main Scene 육안 확인. |
| 2026-11-02 | #107 / feat/107-attack-effects (f33a7a3) | Main Scene에서 영혼 자동 공격과 육체 4종(기사·마법사·암살자·골렘) 공격 연출 육안 확인 | `PASS` (일부) | 박채연이 `Main` Scene Play 모드에서 직접 확인: 영혼 상태 자동 공격이 나가는 것과 육체 4종 공격 연출. 위 2026-10-30 연출 행의 `NOT_RUN` 중 연출 방향·프레임 위치 확인을 닫는다. 확인 결과는 사용자 보고이며 세부 수치·스크린샷은 남기지 않았다. 여전히 `NOT_RUN`: 빙의·일시정지·영혼 복귀 직후 연출 정리를 항목별로 확인한 기록, 수치 밸런스 체감(영혼 공격은 임시값, 팀 합의 대기). |
| 2026-11-02 | #107 / feat/107-attack-effects (PR #108 리뷰 P2 반영) | 공격 연출 정리: 게임 종료·타이틀 전환·새 런·비활성화·파괴에서 공격 자세 덮어쓰기와 이펙트 정리 | `PASS` | `SoulAttackEffect`·`BodyAttackEffect`가 생성한 이펙트를 목록으로 추적하고, `GameFlow.StateChanged`(PLAY·PAUSE 외 전환)·`RunResetRequested`·`OnDisable`·`OnDestroy`에서 공격 자세(외형 덮어쓰기)·코루틴·이펙트를 함께 정리한다. 일시정지는 정리하지 않고 이어서 재생한다. `Docs/Checks/PlayerAttackEffectCleanupChecks.cs` 88개 PASS: 실제 Player 프리팹으로 GameOver·Clear·Start 전환, 새 런, 비활성화, 소유자 파괴 후 영혼·육체 각각 이펙트와 자세 덮어쓰기가 남지 않음, 일시정지는 유지. 수정 전 코드에서는 "GameOver 후 영혼 이펙트가 남음"으로 실패함을 확인했다(리뷰 지적 재현). 영혼 22개·상태이상 35개·암살자 16개·기사 12개·골렘 15개·마법사 21개 회귀 PASS. 편집 모드에서 코루틴을 직접 진행시켜 검증했으며 실제 Play 모드 연속 플레이는 `NOT_RUN`. |
| 2026-11-02 | #142 / feat/142-mob-shadow-a (develop bf40bb1 기준) | 그림자 잡몹 A 정의·프리팹·컨트롤러·드롭 요청 (`Docs/Checks/MobShadowAChecks.cs` 44개) | `PASS` (자동 점검) | Unity 6000.0.82f1 batch mode(프로젝트 복사본)에서 빌더 실행 후 44개 통과: 정의(시체 없음·추적·HP 30·공격력 3이 4종 적 최저값보다 낮음), 시트 임포트(32 PPU·Point·64×64 칸 32개), 컨트롤러(방향별 Idle_·Walk_ 상태, Death_/Corpse_ 없음), 프리팹(정의 연결·Enemy 레이어·충돌체가 4종보다 작음·`MobDropOnDeath` 있음·빙의 어댑터 없음), 시체 활성화 거부, 드롭 요청(설정 없음·시스템 없음이면 실패, 코인·물약 샘플이면 드롭 1개씩 생성). 컴파일 오류 0. `NOT_RUN`: Main Scene에서 실제 추적·공격·처치 육안 확인(TC-12·14), 사망 시 드롭(Main에 `DropSystem`과 `DropSettings` 에셋이 아직 없음), `SpawnSettings` 생성 목록 반영(D), 수치 체감(임시값, TBD-17). |

### PR #12 EditMode 검증 요약 (2026-10-10)

로컬 XML을 열 수 없는 팀원을 위해 실행 결과를 아래에 기록한다. 기존 보고서를 확인한 문서 보완이며, 이번 문서 수정에서 Unity 테스트를 재실행하지 않았다.

- 검증 대상: `fd8ee6a`의 스킬 획득·레벨업 코드 (develop `0d04d73` + #11 기능 변경).
- 환경: Unity 6000.0.82f1, Assets/Packages/ProjectSettings를 복사한 임시 프로젝트, EditMode `SoulShift.Skills.Tests`.
- 실행 시각: 2026-10-10 15:28:08 KST. 총 21개, 통과 21개, 실패 0개, 스킵 0개, 판정 불가 0개.
- 재현: 해당 커밋을 열고 Window → General → Test Runner → EditMode에서 `SoulShift.Skills.Tests`를 실행한다. 기대 결과는 아래 21개 사례 모두 PASS다.
- 실제 빙의·선택 UI·공통 정지·재시작 Play 모드 통합: `NOT_RUN`. A/D 연결 후 별도 검증해야 한다.

| 테스트 사례 | 실제 결과 |
| --- | --- |
| `Acquire_FullInventoryRequestsReplacement_WithoutMutationOrNotification` | `PASS` |
| `Acquire_InvalidDefinitionsLeaveExistingSkillsUntouched` | `PASS` |
| `Acquire_InvalidOwnedDefinitionCannotBeUpgradedBySameIdAsset` | `PASS` |
| `Acquire_LevelUpIsLocalToRun_AndResetAllowsFreshAcquisition` | `PASS` |
| `Acquire_MaxLevelRequestsPolicy_WithoutMutationOrNotification(False)` | `PASS` |
| `Acquire_MaxLevelRequestsPolicy_WithoutMutationOrNotification(True)` | `PASS` |
| `Acquire_NewSkillStartsAtLevelOne_AndNotifiesCommittedStateOnce` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(1)` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(2)` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(3)` | `PASS` |
| `Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(4)` | `PASS` |
| `Changes_NotifyOnlyAfterSuccessfulMutation_AndResetClearsAllSlots` | `PASS` |
| `Definition_MapsFiveLevels_AndRejectsInvalidEffectId` | `PASS` |
| `FullInventory_RejectsEleventhSkillWithoutChangingSlots` | `PASS` |
| `InvalidLevel_DoesNotChangeInventory(0)` | `PASS` |
| `InvalidLevel_DoesNotChangeInventory(6)` | `PASS` |
| `NullOrMissingId_IsRejected` | `PASS` |
| `SeparateAssetsWithSameId_DoNotCreateDuplicateOrLevelUp` | `PASS` |
| `SharedDefinition_HasIndependentRuntimeLevels_AndDisableKeepsInventory` | `PASS` |
| `Store_FindsByStableId_AndReturnsReadOnlySnapshot` | `PASS` |
| `TenSlots_StartEmpty_AndInvalidIndicesAreRejected` | `PASS` |

### PR #22 리뷰 수정 검증 (2026-10-26)

- Unity 6000.0.82f1 실행 중인 Editor에서 재컴파일 완료: 오류 0개.
- `Docs/Checks/CollapseReviewChecks.cs`: 임시 Preview Scene에서 12개 검사 PASS. 초기값·재활성화 시 20 유지·감소 재개·비활성 중 실제 전환·피해와 붕괴 분리·GameFlow 없는 HP 0 이후 정지·정지 중 이탈 거부·사라진 육체/enum 이벤트·중복 이탈·붕괴 0·직접 교체/런 초기화·실행 순서 속성 및 충돌하는 override 없음·최대값 고정·GameFlow 정지/재개를 검사한다.
- 재현: Unity에서 프로젝트를 Edit mode로 열고, 프로젝트 폴더에서 Unity CLI로 `unity command script run Docs/Checks/CollapseReviewChecks.cs`를 실행한다. GameFlow.Instance가 없는 Edit mode에서 실행한다.
- 검사는 생명주기 메서드와 LateUpdate를 명시적으로 호출하는 Editor 회귀 검사다. 실제 PlayerLoop의 LateUpdate 순서, Play mode 입력·시야 연동, 120초 실시간 진행 및 빌드: `NOT_RUN`.
- `PlayerTest` Scene을 Editor에서 다시 저장하고 플레이어의 CollapseSystem 연결을 확인했다. 기존에 열려 있던 미저장 ForestMapTest Scene은 그대로 보존했다.

### PR #25 시체 탐색 리뷰 수정 검증 (2026-10-26)

- 기존 32칸 배열을 재사용하는 `List<Collider2D>`로 바꿨다. `OverlapCircle`의 List 오버로드가 결과 수에 따라 확장하므로 일반 Collider가 많아도 뒤쪽 유효 시체를 누락하지 않는다.
- Collider 가장자리가 탐색 원과 겹쳐도 `IPossessableCorpse.Position`의 중심 거리가 `possessRange`를 넘으면 제외한다. 경계값은 포함한다.
- Unity 6000.0.82f1 Editor 재컴파일: `PASS`, 오류 0개. 관련 파일 `git diff --check`: `PASS`.
- `Docs/Checks/PossessionSearchChecks.cs`: Editor의 임시 additive Scene에서 실제 Physics2D 탐색으로 8개 검사 `PASS`. 빈 탐색, 중심 거리 2.4/범위 2 거부, 정확한 거리 2 허용, 무효 시체 제외와 최근접 선택, 레이어 필터, 64개 Collider에서 원래 32칸 결과에 없던 시체 탐색, 유효 시체 64개 중 최근접 선택, 결과 목록 재사용 후 잔존 항목 제거를 확인했다.
- 재현: 프로젝트를 Unity Edit mode로 열고 프로젝트 폴더에서 Unity CLI로 `unity command script run Docs/Checks/PossessionSearchChecks.cs`. 성공 결과는 `Possession search: 8 checks PASS`다. 임시 Scene은 저장하지 않고 닫으며 원래 활성 Scene과 미저장 상태를 보존한다.
- 이번 회귀 검증은 Editor 물리 쿼리 검사다. 실제 Play mode E 입력, B의 실제 시체, 능력 선택 HUD 및 빌드: `NOT_RUN`.

### 영혼 전환·스킬 상실 연결 (2026-10-26, 로컬 변경)

- C 소유 `Scripts/SkillsIntegration/PlayerSkillLossBinding`에서 A의 `BodyDissolved` → `TryLoseRandomSkill()`을 연결했다. A 코드와 공용 Scene/Prefab은 수정하지 않았다. Skills asmdef에서 기본 Assembly-CSharp의 Player를 참조할 수 없어 연결만 별도 폴더에 둔다.
- 별도 C# 컴파일: `PASS`. Unity 6000.0.82f1 제공 컴파일러와 실제 Unity/InputSystem/.NET Standard 참조로 스킬 데이터·A/C 연결 런타임·Editor 회귀 검사 코드를 컴파일했다. 기존 Inspector 직렬화 필드의 CS0649 경고만 발생했다. 에디터 import 또는 검사 실행 통과를 의미하지 않는다.
- Editor 회귀 검사 9개 항목: `BLOCKED`. Assets/Packages/ProjectSettings 임시 복사본에서 실행했다. 최초 실행은 Package Manager 로컬 IPC 소켓 생성 EPERM으로 중단됐다. 해당 실행 권한 적용 후 UPM 연결은 성공했으나 Unity Licensing Client 채널 연결·초기화가 실패하여 120초 제한 시간 종료, 검사 결과 미생성. 로그: `/private/tmp/soulshift-binding-check/editor.log`, `/private/tmp/soulshift-binding-check/editor-unsandboxed.log`.
- 재현: 활성 GameFlow가 없는 Edit mode에서 `Tools → Soul Shift → Check Player Skill Loss Binding`. 임시 Preview Scene과 실제 A/C API를 사용하며 생명주기 메서드는 명시적으로 호출한다. 정상 결과는 `9 checks PASS`이며, 이번에는 실행 통과를 확인하지 못했다.
- 검사 항목: 초기 영혼·직접 육체 교체 유지, A 초기화에서 무상실, 정지 중 이탈 거부, 자발 이탈 슬롯째 1개 상실·중복 이탈 거부, 비활성 중 붕괴·재활성화 중복 구독 방지, 빈 인벤토리 생략, HP 0 유지, D의 명시적 슬롯 초기화 후 새 런, 연결 파괴 후 구독 해제.
- 실제 Scene 배치·PlayMode 입력/붕괴 타이머/HUD/재시작 통합·빌드: `NOT_RUN`. 개인 확인용 Scene의 기존 PlayerStateController 오브젝트에 연결 컴포넌트를 추가한 뒤 검증한다. 같은 오브젝트의 SkillInventory를 사용하며, 메인 Scene 배치는 D와 협의한다. 기존 수동 상실 호출과 중복 연결하지 않는다.


### 육체별 스킬 후보 조회 검증 (2026-10-26, PR #32 리뷰 수정)

**현재 상태: 구현·별도 컴파일 완료. 리뷰어가 Unity EditMode 58개 PASS와 샘플 import 오류 없음을 보고했다. 작성자 환경의 실행 차단 이력과 구분하며, 이번 문서 수정에서 독립 재실행하지 않았다.**

- 대상: `BodySkillCandidateCatalog`, 후보 EditMode 20개 사례(기존 13개에서 7개 추가), 인벤토리 기존 38개. 리뷰어 보고 기준 총 58개 PASS(실패·스킵 0개).
- 별도 C# 컴파일: `PASS`. Unity 6000.0.82f1 Roslyn·실제 Unity/NUnit/TestRunner/.NET Standard 참조로 Skills 런타임과 전체 테스트 코드 컴파일 성공. Inspector 직렬화 필드 CS0649 경고 외 오류 없음. 이 결과는 Unity import·Test Runner 실행 통과를 뜻하지 않는다.
- 후보 검사 범위: 정확한 육체 ID·목록 순서, 공백/앞뒤 공백 입력 거부, 미등록 구분, 빈 목록·난수 보존, 요청 육체의 중복/잘못된 후보 거부, 다른 육체 오류·중복 격리, Inspector 경고의 항목/후보 인덱스, 읽기 전용 스냅샷, 보유 5레벨·만석·교체 대기·알림 보존, 참조 스킬 변경 후 재검증, null 배열·항목 처리.
- Unity Test Runner: `PASS`(리뷰어 실행 보고). heosyeon-cloud가 커밋 `982078b6227a0322b4387da8182cf14e503801f7`을 새로 체크아웃해 Unity 6000.0.82f1 batch mode에서 `SoulShift.Skills.EditorTests`를 실행했으며, 후보 20개 + 인벤토리 38개 = **58/58 PASS**, 실패·스킵 0개와 샘플 에셋 import 오류 없음을 보고했다. 출처: [PR #32 재리뷰](https://github.com/parkcy0720/SoulShift_2D/pull/32#pullrequestreview-5651844074). 이번 문서 수정에서 결과 XML 확인·독립 재실행은 하지 않았다.
- 작성자 환경 실행 이력: `BLOCKED`. 최초 51개 및 수정본 58개 실행 시도는 Licensing Client IPC 연결·초기화 실패 또는 90초 제한 종료(`TEST_TIMED_OUT`)로 XML을 생성하지 못했다. 이 이력은 위 리뷰어 실행 결과와 별개다.
- 정적 검사: `PASS`. 공백 오류 없음, Assets GUID 중복 없음. 샘플 이동 전후 에셋·meta 내용과 GUID 참조가 동일함을 확인했다.
- 직접 재현: Test Runner → EditMode → `SoulShift.Skills.EditorTests` 어셈블리(`SoulShift.Skills.Tests` 네임스페이스)를 실행한다. 후보 `BodySkillCandidateCatalogTests` 20개와 인벤토리 38개가 대상이다. PR과 이 문서에 결과 요약을 남기며, 개인 PC 임시 경로를 검증 근거로 사용하지 않는다.
- A 빙의 이벤트·D 선택 UI/정지/재시작 연결·PlayMode·빌드: `NOT_RUN`. 후보가 비거나 조회가 실패했을 때 선택 화면 생략·자동 보상을 임의로 확정하지 않는다. C는 상태와 목록을 제공하고 D(박서현)와 UI 처리·정지 정책을 후속 협의한다.
- 리뷰의 공통 검사 함수 제안: 육체 ID 규칙과 후보 유효성 검사를 각각 단일 함수로 모아 `IsValid`·조회·Inspector 경고가 공유한다. 효과 값 검사는 NaN/Infinity 등 별도 규칙을 가지므로 `SkillLevelData`의 기존 검사를 유지한다.


### 후보 카탈로그 테스트 에셋 설정 (2026-10-26)

- 사용자 설정 대행 요청으로 `Assets/_Project/ScriptableObjects/Skills/Samples/BodySkillCandidates_TestKnight.asset`를 생성했다. 기존 `Assets/Scenes/Test/Body__TestKnight.asset`의 실제 ID `test_knight`를 사용한다.
- 현재 저장소에 실제 SkillDefinition 에셋이 없어 `Skill_TestPlaceholder.asset`를 생성해 후보로 연결했다. ID는 `test.candidate.placeholder`, 이름은 `연결 확인용 (효과 없음)`, 5개 레벨은 설명만 있고 Effects는 모두 비어 있다. 후보 1개는 테스트용 예시이며 MVP 개수·종류·효과·밸런스 결정이 아니다. 다른 육체 ID는 추정 등록하지 않았다.
- 육체 ID 일치, 스크립트·스킬 GUID 참조 존재, GUID 중복 없음, 5개 레벨·빈 효과, 공백 검사: `PASS`(텍스트 정적 검사). 리뷰 수정에서 에셋·meta GUID를 보존해 ScriptableObjects 폴더로 옮겼다. Unity import 오류 없음은 위 PR #32 재리뷰의 `982078b` 실행 보고 기준이며, 이번 문서 수정에서 독립 재확인하지 않았다. Inspector 표시·PlayMode 실행: `NOT_RUN`.
- Project 창에서 `BodySkillCandidates_TestKnight`를 선택하면 Bodies[0]의 ID·후보 참조가 채워져 있어야 한다. 후보 스킬을 열면 레벨 1~5와 빈 Effects를 확인할 수 있다. 실제 빙의 이벤트·선택 UI 연결과 Scene/Prefab 배치는 별도 작업이다.

### PR #33 반복 애니메이션 경계 수정 (2026-10-26)

- 생성 키를 5개(첫 Sprite 중복)에서 4개로 변경하고, 반복 구간을 `0 ~ 4 / fps`로 명시했다. 첫 프레임·나머지 프레임 모두 정확히 `1 / fps` 동안 표시한다.
- 기존 영혼·기사·마법사·암살자·골렘의 Idle/Walk 8방향 클립 80개를 같은 공통 생성 함수로 재생성했다. 기사 Walk_S는 키 0·0.125·0.25·0.375초, 종료 0.5초다. 에셋 GUID는 유지했다.
- Unity 6000.0.82f1 재컴파일 `PASS`, 오류 0개. 80개 클립의 키 수·프레임 시각·동일한 유지 시간·반복 설정·clip.length 검사 `PASS`.
- Editor 임시 Preview Scene에서 실제 Animator를 수동 평가해 두 번의 반복 구간, 각 프레임의 앞/뒤 지점 총 1,280개 Sprite 표본 검사 `PASS`. 첫 프레임 중복 유지 없음.
- 재현: 프로젝트를 Edit mode로 열고 프로젝트 폴더에서 Unity CLI로 `unity command script run Docs/Checks/CharacterLoopChecks33.cs --entry CharacterLoopChecks33.Verify`. 정상 결과는 `PASS: 80 clips ... 1280 Animator samples`다. 기존 80개 클립만 재생성하려면 같은 파일의 `CharacterLoopChecks33.Regenerate`를 실행한다.
- 이번 검증은 Editor에서 Animator를 명시적으로 평가한 결과다. 실제 Play mode 프레임 진행·입력·일시정지·빌드의 재검증은 `NOT_RUN`이다.

### 빙의 후 스킬 선택 세션 (#64, 2026-10-27)

- 현재 기준: PR #69 `9205e38`의 선택 세션 27개, 전체 Skills 85개다. 아래 21/79개는 최초 구현 당시의 컴파일·실행 시도 이력이며, 교체 요청 소유권 회귀 6개를 추가한 현재 결과는 다음 블록을 따른다.

- `SkillSelectionSession`은 원본 후보 전체를 제안하고 선택·획득·레벨업·만석 교체·취소를 연결한다. 후보 개수·추첨·부족분 대체·5레벨 제외는 결정하지 않는다.
- 조회 오류는 `LookupFailed`와 `LookupResult`, 명시적 빈 후보는 `EmptyCandidatesPolicyRequired`, 5레벨 재획득은 `MaxLevelPolicyRequired`로 보류한다. 자동 완료·포기·보상·일반 선택 취소는 구현하지 않는다. D와 안내·복구·정지 처리를 협의해야 한다.
- C 소유 `PlayerSkillSelectionBinding`이 A의 Possessed를 구독한다. D가 UI/공통 정지와 RunResetRequested → Session.TryResetForNewRun을 연결한다. 빈 인벤토리에서도 세션 초기화를 호출해야 한다.
- 세션 ID로 이전 화면·중복 확정을 거부한다. 외부 인벤토리 변경·육체 상태 변경·사망은 진행 중 화면을 무효화한다. 교체 취소는 기존 슬롯·빙의를 유지한다.
- 공용 Scene·Prefab, A/D 코드 변경 없음. 실제 패시브 효과·UI·정지·재시작 배선·PlayMode·빌드는 별도 검증 대상이다.
- 별도 C# 컴파일: `PASS`. Unity 6000.0.82f1의 실제 Unity/NUnit 참조로 Skills 런타임·기존 58개+신규 선택 세션 21개(총 79개) 테스트 코드·현재 A API와 C 연결 코드를 컴파일했다. Inspector 주입 필드의 CS0649 경고만 발생했다. Unity Test Runner 실행 PASS를 의미하지 않는다.
- 신규 21개 사례: 신규 획득·중복 클릭·만석 중 레벨업·선택 슬롯 교체·취소 보존·잘못된 슬롯/후보·새 빙의의 이전 입력·5레벨 보류·빈 후보·조회 오류·정의 변경·외부 상실·빈/만석 초기화·다른 교체 대기 보존·재진입 거부·Dispose·소유 상태 무효화.
- Unity EditMode 실행: `BLOCKED`. 원본 Assets/Packages/ProjectSettings의 임시 복사본에서 검사했다. 기본 권한은 UPM 소켓 생성 EPERM, 권한 적용 재시도는 Licensing Client 초기화 대기·연결 소실로 90초 타임아웃. 결과 XML 없음. 신규/기존 사례 실행 PASS 미확인. 기존 #32의 리뷰어 58/58 PASS 기록과 이번 결과는 별개다.
- 공백·Assets GUID 중복·신규 C# meta 동반 검사: `PASS`(정적 검사). 실제 빙의 이벤트 구독의 PlayMode 검증·UI·정지·재시작 통합·빌드: `NOT_RUN`.
- 직접 재현(현재 기준): Test Runner → EditMode → `SoulShift.Skills.EditorTests`(총 85개). 신규 세션만 실행하려면 `SkillSelectionSessionTests`(27개)를 선택한다. A/C 이벤트 연결의 실제 플레이 검증은 SkillsIntegration/README의 절차를 따른다.


### PR #69 리뷰 반영: 교체 요청 소유권 (2026-10-27)

- 리뷰: https://github.com/parkcy0720/SoulShift_2D/pull/69#discussion_r4385944758
- 스킬 참조 대신 성공한 요청마다 증가하는 `ReplacementRequestVersion`으로 세션 소유권을 확인한다. 외부가 같은 스킬을 취소·재요청해도 이전 세션의 확정·취소를 거부하고 외부 대기를 보존한다. Dispose·무효화·새 제안도 외부 대기를 취소하지 않는다. 새 런에서도 번호는 재사용하지 않는다.
- 회귀 테스트 6개 추가: 동일 참조 외부 재요청 후 확정·취소·Dispose·무효화·새 제안에서 슬롯/대기 보존과 외부 요청 정상 확정, 새 런 후 번호 증가. 세션 27개, 전체 Skills 85개.
- 별도 C# 컴파일 `PASS`: Unity 6000.0.82f1 실제 Unity/NUnit 참조로 Skills 런타임·전체 85개 테스트 코드·A/C 연결 코드. Inspector 주입 필드 CS0649 경고만 발생. diff 공백 검사 `PASS`.
- Unity EditMode `BLOCKED`: 수정 코드의 임시 프로젝트에서 CLI로 실행했으나 라이선스 초기화 실패·Licensing Client 연결 소실로 90초 타임아웃. 결과 XML 없음, 테스트 실행 PASS 미확인. 로그: `/private/tmp/soulshift-pr69-check/editor.log`.
- PlayMode·실제 UI/정지/재시작 통합·빌드 `NOT_RUN`. Inspector와 A/D 인터페이스 변경 없음.


### PR #69 B 리뷰 반영·테스트 재시도 (2026-10-27)

- 리뷰: https://github.com/parkcy0720/SoulShift_2D/pull/69#issuecomment-6436125899
- `SkillsIntegration/README.md`에 `EnterBody` → `FormChanged` → `Possessed` 순서 전제와 A 변경 시 재검증 필요성을 명시했다. QA 첫 블록과 직접 재현 절차는 현재 선택 세션 27개·전체 Skills 85개를 기준으로 안내하고, 최초 21/79개 기록은 이력으로 보존했다.
- 실제 카탈로그: 샘플은 `test_knight` 전용이다. 미등록 육체의 `BodyNotConfigured` → `LookupFailed`를 명시했다. #66 메인 Scene 통합 전 B의 실제 `BodyDefinition.Id` 전달과 합의한 스킬 후보 설정이 필요하다. ID·후보·수치는 임의로 확정하지 않았다.
- Unity EditMode 재시도 `BLOCKED`: 최신 Unity CLI 1.0.0-beta.14와 Unity 6000.0.82f1을 사용했다. PR `9205e38`의 Skills C# 원문 9개와 바이트 일치하는 임시 프로젝트에서 `SoulShift.Skills.Tests` 전체 85개(선택 27개)를 요청했으나, 라이선스 초기화 60초 대기 오류 후 90초 `TEST_TIMED_OUT`으로 종료됐다. 결과 XML 없음, 실행 PASS 미확인. 로그: `/private/tmp/soulshift-pr69-check/review-retry-editor.log`. 당시에는 팀원 실행 결과가 필요했으며, 이후 B의 실행 보고는 아래 최신 기록을 따른다.
- 공백 검사 `PASS`. 이번 변경은 README·QA 문서만이며 런타임 코드·Inspector·공용 Scene/Prefab 변경 없음. PlayMode·UI/정지/재시작 통합·빌드 `NOT_RUN`. D 리뷰어 추가는 별도 요청이 필요하며 이번에는 리뷰 요청·댓글을 보내지 않았다.


### PR #69 B 실행 보고·실제 육체 ID 전달 (2026-10-27)

- 출처: https://github.com/parkcy0720/SoulShift_2D/pull/69#issuecomment-6436423921
- B(최호석/hosuck1012)가 PR head `d3eb970b9550847227f8fffd6e5955c65e3f84d1`을 detached로 받아 Unity 6000.0.82f1 batch mode(EditMode)에서 `SoulShift.Skills.EditorTests`를 실행했다고 보고했다. 전체 85개 통과, 실패·스킵·inconclusive 0, 선택 세션 27개 실행, 종료 코드 0, 컴파일 오류 0이다.
- 위 PASS는 B의 실행 보고다. 작성자 환경의 라이선스 BLOCKED 이력은 보존하며, 이번 문서 보완에서 독립 재실행·결과 XML 확인은 하지 않았다. 최신 보완은 문서만 변경한다.
- B가 실제 육체 ID를 전달했다: 기사 `knight`, 골렘 `golem`, 암살자 `assassin`, 마법사 `mage`. ID 전달은 완료됐고, 후보 구성 합의와 실제 카탈로그 설정은 #66 메인 Scene 통합 전 후속이다. 샘플 `test_knight`를 실제 카탈로그로 대체하지 않았으며 후보·수치를 임의로 정하지 않았다.
- D(박서현)는 `Session.Changed` 구독, `PauseReason.Selection`, `RunResetRequested` → `TryResetForNewRun()` 연결 계약을 확인해야 한다.
- PlayMode·실제 빙의/UI/정지/재시작 통합·빌드 및 병합 후 실행 검증은 `NOT_RUN`이다.

### 드롭 데이터·생성 기반 (2026-10-27, 로컬 변경)

- C의 `DropDefinition`에 코인/물약 종류·1개당 지급/회복 요청량·Sprite를 분리하고, `DropSettings`에 코인 확률 p와 코인/물약 정의를 둔다. 물약 확률은 1-p다. 수량 0·확률 -1 기본값은 미설정이며 생성이 거부된다. 실제 수치·확률은 팀 합의 전까지 에셋으로 확정하지 않는다.
- `DropSystem.TrySpawn`/`TrySpawnFromSettings`는 명시적 위치에 드롭 하나를 생성한다. 후자는 외부 sample [0,1)을 사용하며 코인 또는 물약 중 하나를 선택한다. 보스 보상·최대 HP 물약 소비·회복 상한·자석 수치는 결정하지 않았다.
- 외부 참조 없이 Skills 내부에서 동작하며 #69/#70 미병합 상태에서 개발했다. 생성된 종류·수량은 스냅샷이고, 시간 만료/자동 소비는 없다. `ResetForNewRun`은 비활성 중에도 자신의 생성물을 정리한다.
- B(최호석)의 사망 위치·종류 전달과 중복 방지, D(박서현)의 Scene/재시작 배선, A(박채연)의 물약 회복 인터페이스, C의 #70 코인 지급 연결은 후속이다. 자석 획득·풀링·화면 밖 Sleep도 이번 범위 밖이므로 TC-12/13 전체 완료로 표시하지 않는다.
- 전용 Prefab/실제 콘텐츠 에셋·공용 Scene은 만들거나 수정하지 않았다. 설정 및 직접 확인 순서는 `Scripts/Skills/README.md`의 드롭 절차를 따른다.
- 검증: Unity 6000.0.82f1 실제 Unity/NUnit/.NET Standard 참조로 Skills 런타임과 전체 74개 테스트 사례 코드(신규 드롭 16개 포함) 별도 C# 컴파일 `PASS`. Inspector 직렬화 필드 CS0649 경고만 발생했다. 신규 파일 포함 공백·충돌 마커·Assets GUID 중복 검사 `PASS`.
- 실행: Unity CLI 1.0.0-beta.14 최신 확인 후 Skills만 복사한 임시 프로젝트에서 EditMode를 시도했다. 라이선스 초기화 실패·Licensing Client 연결 소실로 90초 `TEST_TIMED_OUT`, 결과 XML 없음(`BLOCKED`). 컴파일/테스트 실행 통과와 구분한다. 로그: `/private/tmp/soulshift-drop-spawn-check/editor.log`. 원본 프로젝트·열린 에디터 제어 없음. PlayMode·실제 이미지/장기 잔존·적 사망/재시작 통합·빌드 `NOT_RUN`.
- PR 준비 시 최신 develop `cc006f3`(#69 병합 포함) 기준으로 별도 임시 저장소에 적용했다. 드롭 코드/meta 10개 파일이 최초 컴파일·Unity 실행 시도 복사본과 바이트 일치함을 확인했고, 기존 develop 문서를 보존한 채 드롭 섹션만 추가했다. 해당 통합 기준 Skills 런타임·전체 101개 테스트 사례 코드(기존 85+신규 16) 별도 C# 컴파일 `PASS`. 이번 PR 준비 중 Unity 재실행은 하지 않았으며 기존 라이선스 `BLOCKED`와 PlayMode/빌드 `NOT_RUN`을 유지한다.

### #66 메인 Scene 통합 (2026-10-27)

- `Tools > SoulShift > Main > Create Main Scene`으로 `Assets/Scenes/Main.unity`와 START·SHOP Prefab을 재현 가능하게 생성한다. `Main.unity`는 Build Settings의 활성 첫 Scene이다.
- ForestMap, Player, GameFlow, RunClock, SpawnDirector, Pixel Perfect Camera, HUD, Pause, GAME_OVER, CLEAR, EventSystem을 배치했다. 공격·스킬 상실 연결은 Player Prefab 원본을 바꾸지 않고 Scene 인스턴스에 추가했다.
- 생성 직후 필수 컴포넌트와 SpawnDirector·카메라·HUD·화면 컨트롤러의 모든 직렬화 참조를 다시 열어 검사한다. 누락 시 생성 명령이 실패한다.
- Unity 6000.0.82f1 깨끗한 임시 프로젝트에서 생성·정적 연결 검사 `PASS`. 전체 EditMode **68/68 PASS**, 실패·스킵 0개. `git diff --check` 오류 없음.
- 실제 키보드 입력으로 START→전투→시체→E 빙의, ESC Pause, 게임 오버·클리어·타이틀 복귀를 연속 수행하는 수동 PlayMode QA와 실행 빌드 산출은 `NOT_RUN`이다.

### PR #79 리뷰 반영: START/SHOP 참조 (2026-10-28)

- 리뷰: https://github.com/parkcy0720/SoulShift_2D/pull/79#discussion_r4391104694
- `RebuildPanel`이 `SaveAsPrefabAssetAndConnect`의 반환값(Prefab 에셋) 대신 Scene의 패널 인스턴스를 돌려준다. `GameScreenController`의 START/SHOP 패널·버튼 6개가 이제 `Main.unity` 내부 오브젝트를 가리킨다.
- 정적 검사에 `RequireSceneReferences`를 추가했다. null뿐 아니라 참조가 Prefab 에셋이거나 다른 Scene 오브젝트이면 실패한다(SpawnDirector `settings`는 에셋이라 null만 검사).
- develop 병합으로 들어온 B `PlayerProjectileLauncher`를 Player Scene 인스턴스에 추가하고 자동 공격·맵 경계와 연결했다(PlayerCombatTest와 같은 배치). 재시작 시 플레이어 초기화는 Player.prefab의 A `PlayerRunReset`이 맡는다.
- Unity 6000.0.82f1 batch mode에서 `Main.unity` 재생성·정적 검사 `PASS`. Play 검증 9개 `PASS`(Console 오류 0): 패널이 Scene 인스턴스, 시작 시 START 표시, SHOP·BACK·START 버튼 전환, 영혼 시간 만료 → GAME_OVER → RESTART 후 영혼 시간 초기화·PLAY 유지, Play 중 StartPanel.prefab 파일 변경 없음. 버튼은 `onClick` 호출로 눌렀고 실제 마우스·키보드 입력은 직접 확인이 필요하다.
- 전체 EditMode **138/138 PASS**, 실패·스킵 0개.
- 범위 밖(후속): C 스킬 선택 세션(`PlayerSkillSelectionBinding`·선택 UI·`PauseReason.Selection`·`TryResetForNewRun`)과 드롭·코인(`DropSystem`·`CoinWallet`) Scene 배치, 실행 빌드.

### 마법사 적 원거리 투사체 (2026-10-29, #93)

- 위 "적 4종 프리팹·애니메이션 임시값(#84)"의 마법사 근접 즉시 피해 임시 처리를 대체한다. `Enemy_Mage`에서 `EnemyMeleeDamageAdapter`를 빼고 `EnemyRangedAttackAdapter`를 붙였다. 기사·골렘·암살자는 근접 그대로다.
- **아래 수치와 규칙은 모두 임시값(TBD)이다. 기획서에는 적 마법사 투사체 규칙이 없다**(§8 마법사 항목은 육체 기준). 플레이어 마법사 투사체의 값(속도 8·수명 1초·반지름 0.15)을 참고하되 별도 값이다.
- 임시값: 투사체 속도 8유닛/초, 수명 2초, 명중 반지름 0.15, 피해량 = `EnemyDefinition.attackDamage`(× 난이도 `DamageMultiplier`), 발사 간격 = `attackInterval`(브레인이 공격 상태일 때 간격마다 1발), 크기 0.3유닛·보라색 원형 플레이스홀더(외형·효과음은 범위 밖).
- 발사 순간의 대상 위치로 직선 비행하며 추적하지 않는다. 플레이어에게 명중하면 한 번 피해를 주고 소멸한다. 플레이어가 아닌 대상(다른 적 포함)은 맞히지 않고 통과한다. 영혼 상태·무적·일시정지라 `TakeDamage`가 무시해도 투사체는 소멸한다.
- 피해는 근접과 같은 `PlayerStateController.TakeDamage` 경로다. 일시정지 중에는 투사체도 멈추고(scaled time), 새 런(`GameFlow.RunResetRequested`)에는 남은 투사체를 모두 제거한다. 이 정리는 발사자가 아니라 각 투사체의 `EnemyProjectileRunResetCleanup`(EnemiesIntegration)이 구독하므로 마법사가 이미 파괴된 뒤에 재시작해도 동작한다. 풀링은 쓰지 않고 Instantiate/Destroy다.
- 마법사가 죽으면 더 발사하지 않고, 이미 날아간 투사체는 수명까지 간다. 맵 경계(`MapBounds.PlayableArea`, FR-C07 / ST-04)에 닿으면 투사체를 제거하고, 같은 프레임에 경계 너머에 플레이어가 있어도 피해를 주지 않는다(`PlayerProjectileLauncher`와 같은 방식: 경계까지 남은 거리로 명중 구간을 제한). 일반 장애물은 계속 통과한다. Scene에 `MapBounds`가 없으면 이전처럼 수명(2초)으로만 제거한다.
- 제외(후속): 마법사가 거리를 유지하며 물러나는 행동, 투사체 외형·효과음, 다른 적의 원거리 공격.
- 재생성: `Tools > SoulShift > Enemies > Build Enemy Projectile Prefab`, 이어서 `Build Enemy Prefabs`(여러 번 실행해도 결과가 같다).
- 코드: `EnemyProjectile2D`(SoulShift.Enemies, 판정 함수를 주입받는 순수 비행·수명·정지·정리), `EnemyRangedAttackAdapter`(Scripts/EnemiesIntegration, 플레이어 피해 연결). 플레이어의 `PlayerProjectileLauncher`는 풀링·적 대상 전용이라 재사용하지 않았고 수정하지 않았다.
- 검증(Unity 6000.0.82f1, batch mode): PR #97 리뷰 수정 후 최신 develop 병합 상태에서 EditMode **260/260 PASS**, PlayMode **39/39 PASS**, 실패·스킵 0개(종료 코드 0). 마법사 PlayMode: 간격마다 1발, 명중 시 피해 1회·소멸, 다른 적 통과·피해 없음, 사망 후 발사 중단·수명 소멸, 일시정지 정지, 재시작 후 잔존 0, 발사자 파괴 후 재시작에도 잔존 0, 기사·골렘·암살자 근접 유지, 맵 경계에서 제거·경계 너머 플레이어 무피해·경계 안 플레이어 피해·장애물 통과.
- 일부러 망가뜨린 확인: 피해 호출 제거, 재시작 정리 제거, 수명 소멸 제거, 일시정지를 unscaled 시간으로 변경 → 각각 해당 테스트가 실패했다(복구 후 통과). 서로 다른 로직 4곳 중 `timeScale` 검사만 지우는 변형은 `deltaTime`이 0이라 동치였다.
- 확인하지 못한 것: Play 모드 육안 확인(NOT_RUN, batch mode). 마법사 사망 가드(`Health.IsAlive`)는 브레인이 사망 시 꺼져 단독 검증 불가(이중 안전장치). 난이도 배율 값(TBD-09)은 검증하지 않았다. 발사자 파괴 후 재시작 테스트는 수정 전 코드에서, 경계 테스트 2개(경계 제거·경계 너머 무피해)는 `SetBounds` 연결을 일부러 뺀 코드에서 실패함을 확인했다.

## 보유 스킬 현재 레벨 효과 스냅샷 (2026-10-29, #103)

- 최신 develop `f32acd0`에서 분리한 `codex/skill-effect-snapshot`에 `SkillInventory.TryCaptureEffects`와 읽기 전용 `SkillEffectSnapshot`을 추가했다. 드롭 PR #91/#96/#100/#102에 의존하지 않는다.
- 현재 보유 슬롯의 스킬 ID·레벨·효과 ID·값을 슬롯/효과 배열 순서로 복사한다. 동일 효과 ID를 합산하지 않고, 교체 대기 후보·빈 슬롯·효과 없는 유효 정의는 결과에 포함하지 않는다. 영혼/육체 gate나 실제 적용 정책은 조회에 추가하지 않는다.
- 캡처는 원본 에셋 참조를 결과에 보관하지 않으며 이전 결과는 슬롯·에셋 변경/파괴 후에도 유지된다. Changed 뒤 명시적으로 재조회한다. 런타임 에셋 편집은 별도로 재조회해야 한다. 매번 할당하므로 매 프레임 호출 용도가 아니다.
- 잘못되거나 파괴된 보유 정의가 하나라도 있으면 전체 조회 `false`·빈 결과다. 실패를 '효과 없음'으로 적용하지 말고 오류로 구분한다. 기존 정의 검증과 같아 비선택 레벨의 오류도 실패하며, 슬롯 자동 정리·부분 적용은 하지 않는다.
- **미정 유지:** 실제 효과 ID·단위·합산/곱산·플레이어/적 적용 대상·영혼 상태 효과 정책·레벨 수치. A/B와 합의 후 소비자 인터페이스·패시브 1개 실제 적용을 연결한다. HP·이동·공격 및 UI·정지는 상대 소유로 유지한다.
- Unity CLI `1.0.0-beta.14` 최신 확인. Skills만 복사한 임시 Unity `6000.0.82f1` 프로젝트 EditMode **128/128 PASS**(신규 스냅샷 17, 실패·스킵 0). 신규 검사: 레벨 1~5 값/출처/순서·동일 ID 비합산·빈/placeholder·레벨업 Changed 시 조회·교체 대기/취소/확정·상실/빈 슬롯/재획득·비활성 중 초기화·에셋 편집/파괴 후 이전 결과 유지·읽기 전용·무부작용·오류 시 전체 실패.
- C# 18개 원본/검사 복사본 바이트 일치·Assets GUID 중복 없음·변경 공백 검사 PASS. XML: `/private/tmp/soulshift-effect-snapshot-check/editmode.xml`.
- **NOT_RUN:** 실제 패시브 적용, A/B/D 통합, 실제 Scene·PlayMode·빌드. TC-15·스킬 효과 적용 전체 완료로 표시하지 않는다. 공용 Scene/Prefab·상대 코드 변경 없음.
- 직접 확인: Test Runner → EditMode → `SkillEffectSnapshotTests`. Inspector 추가 필드 없음. Levels Element 0~4의 팀 합의 효과 데이터를 입력하고, 인벤토리 변경 후 API를 재호출한다. 실패/성공 빈 결과를 구분하고 이전 결과가 자동 변경되지 않는지 확인한다.


### 코인 자석 획득 (2026-10-29, codex/drop-magnet-collection)

- C의 `DropCollector`·`DropCollectionSource` 및 C 소유 연결 `PlayerDropCollectionSource`를 추가했다. 육체·HP>0·게임 오버 요청 없음·PLAY·활성 상태에서만 XY 거리 기반 자석 이동과 코인 지급을 허용한다. 드롭 Z는 보존한다.
- A의 `PlayerStateController`와 D의 `GameFlow.IsPlaying`을 읽을 뿐 HP·상태·정지를 중복 관리하지 않는다. 영혼·정지·게임 오버/클리어·비활성에서는 이동·획득하지 않고 남겨둔다. 직접 육체 교체는 초기화를 호출하지 않는다.
- 코인은 `CoinWallet.TryAdd` 성공 시 한 번 지급하고 제거한다. 잔액 오버플로면 소비하지 않는다. 지급 중 claim으로 재진입 중복 지급을 막으며, 잔액 반영 후 `Changed` 수신자 예외가 나도 지급된 드롭을 제거한다. 지급 알림 중 상태 변경/재시작·새 드롭 생성을 검사했다.
- 자석 반경·속도·획득 거리는 Inspector 값으로 분리했다. 기본 0은 미설정으로 차단하며 유한 양수 및 획득 거리≤자석 반경만 허용한다. 테스트의 3/1/0.1은 검사 입력이며 게임 수치 합의가 아니다.
- 물약은 회복 API·최대 HP 소비 정책 합의 전까지 이동·소비하지 않는다. A(박채연)의 회복 API와 정책, B(최호석)의 사망 위치·종류 전달/중복 방지, D(박서현)의 공용 Scene/Prefab 배치·GameFlow 참조·새 런 드롭/지갑 초기화 배선은 후속이다. 풀링·화면 밖 Sleep·보스 보상도 이번 범위 밖이다.
- 별도 C# 컴파일: Unity 6000.0.82f1 실제 Unity/NUnit/.NET Standard 참조로 Skills 런타임·전체 133개 테스트 사례 코드 및 실제 A/D 소스 기반 상태 연결 컴파일 `PASS`. Inspector 직렬화 필드 CS0649 경고만 있다. 초기 검사 스크립트의 참조 누락/중복은 수정 후 통과했다.
- Unity EditMode: Skills만 복사한 `/private/tmp/soulshift-drop-magnet-check/project`에서 Unity 6000.0.82f1 **133/133 PASS**, 신규 `DropCollectorTests` **22/22 PASS**, 실패·스킵 0. 첫 샌드박스 실행은 라이선스 IPC/초기화 실패로 90초 `TEST_TIMED_OUT`·XML 없음이었고, 권한 적용 재시도로 실행 `PASS`를 확인했다. 결과: `/private/tmp/soulshift-drop-magnet-check/editmode.xml`.
- 검사 범위: 자석 범위·속도·Z 보존·획득 1회, 영혼을 나타내는 허용 gate 전환/접근, timeScale=0, 잘못된 시간·미설정/잘못된 값·참조, 물약 보존, 오버플로 보존/재시도, 두 Collector 재진입, 알림 예외, 지급 중 gate 변경/드롭 초기화/새 드롭 생성, 비활성 중 명시적 초기화.
- 위 자동 검사는 테스트용 `DropCollectionSource`를 사용한다. 실제 A/D 연결의 정적 컴파일과 구분하며, 실제 육체/영혼·GameFlow·선택 UI·재시작 배선 PlayMode, 장기 잔존/성능, 빌드는 `NOT_RUN`이다. TC-12/13 전체 완료로 표시하지 않는다.
- Unity CLI beta.14 최신 확인 완료. 개인 `.gitignore` 보존, 공용 Scene/Prefab·A/B/D 코드 변경 없음. Commit·Push·PR 없음. Inspector 설정과 직접 실행 절차는 Skills 및 SkillsIntegration README를 따른다.


### 드롭 풀링 (2026-10-29, codex/drop-pooling)

- 코인 자석 획득 브랜치 `8f519321`을 기준으로 C 담당 드롭 생명주기만 확장했다. 코인 지급 성공·새 런 초기화 시 파괴 대신 비활성 풀 반환, 동일 Prefab의 반환 오브젝트 우선 재사용을 구현했다. 부족하면 새로 생성하며 획득 전 드롭을 개수/시간 때문에 제거하지 않는다.
- `Count`는 월드 보상 수, `PooledCount`는 비활성 재사용 대기 수다. 반환 오브젝트의 종류·수량·Sprite·위치·회전·크기·DropItem 활성 상태를 새 생성 시 다시 설정한다. 풀은 소유 GameObject 수명 동안 유지되며, 소유 GameObject 파괴 시 자식과 함께 정리한다. 별도 수치·정책·추가 Inspector 필드는 없다.
- 지급 알림 중 초기화될 때 지급 중인 오브젝트는 처리가 끝날 때까지 재사용하지 않는다. Collector가 생성 세대를 저장해, 다른 Collector가 획득·재생성하거나 재시작 후 재사용된 새 드롭을 오래된 목록으로 처리하지 않는다. 알림 예외 뒤 반환·다음 획득, 오버플로 보존 등 기존 동작을 유지한다.
- 신규 테스트 9개: 보상/이미지/변환/claim 초기화, 같은 12개를 5회 생성·초기화해 최대 동시 개수만 재사용, 잘못된 입력 시 풀 보존·외부 파괴 항목 건너뛰기, Prefab 변경 시 풀 구분, 소유자 파괴 시 정리, 획득 후 새 수량 지급, 지급 중 재시작 후 재사용 목록 보호, 중첩 Collector 획득·재사용 목록 보호, 지급 알림 예외 후 1회 반환·재사용.
- Unity 6000.0.82f1 Skills 임시 복사본 `/private/tmp/soulshift-drop-pooling-check/project` EditMode **142/142 PASS**(기존 133+신규 9), 실패·스킵 0. DropSystemTests 21/21·DropCollectorTests 26/26 PASS. 원본과 검사 복사본의 모든 C# 파일 바이트 일치, diff 공백·Assets GUID 중복 검사 PASS. 테스트 프레임워크의 기존 deprecated API 경고와 잘못된 카탈로그 입력 검사에서 발생하는 경고가 있으며 C# 컴파일 오류는 없다.
- 최초 샌드박스 실행은 라이선스 IPC/초기화 실패로 90초 TEST_TIMED_OUT·XML 없음. 권한 적용 재시도에서 PASS를 확인했다. Unity CLI beta.14 최신 확인 완료. 보고서: `/private/tmp/soulshift-drop-pooling-check/editmode.xml`, 로그: `/private/tmp/soulshift-drop-pooling-check/editor.log`.
- 실제 A/D 상태 연결·Scene 통합·PlayMode·장기 Profiler 성능·빌드 **NOT_RUN**. 풀의 메모리 자동 축소/최대 보관 개수·화면 밖 Sleep은 구현하지 않았으며 대량 장기 잔존 성능 완료를 의미하지 않는다. 물약 회복/최대 HP 소비 정책(A), 적 사망 전달/중복 방지(B), 공용 Scene/Prefab·재시작 배선(D), 보스 보상은 후속이다. TC-12/13 전체 완료로 표시하지 않는다.
- 공용 Scene/Prefab·A/B/D 코드·SkillsIntegration·개인 .gitignore 보존. Commit·Push·PR·원격 최신 조회 없음. 사용법·직접 확인 순서는 Skills README의 드롭 풀링 절을 따른다.

- PR 준비: 작업 이슈 #95(현재 사용자 Wanaby4751 담당)를 생성했다. 원격 develop은 `f32acd0`이며 선행 PR #91은 OPEN·head `8f519321`이다. 풀링은 이 선행 변경에 의존하므로 develop 대상 PR에 #91 변경이 함께 표시될 수 있다. #91 → 풀링 PR 순서로 검토·병합하고, #91 병합 후 풀링 diff를 다시 확인한다. 이번 게시 준비에서 Unity 테스트를 재실행하지 않았으며 기존 142/142 PASS 보고서와 C# 복사본 바이트 일치를 다시 확인했다.


### 화면 밖 드롭 Sleep (#98, 2026-10-29)

- 선행 풀링 `d16f466` 기반 `codex/drop-screen-sleep`에서 `DropCollector`의 선택적 게임 카메라/여유 거리 설정과 `DropSystem`의 화면 밖 수집 스냅샷 제외를 구현했다. 기존 “화면 밖 Sleep 후속” 기록 중 이 범위를 대체한다.
- 드롭 중심 주변의 여유 거리 AABB와 카메라 절두체로 판정한다. 프레임별 유효 수집 처리 시작 시 게임 카메라를 읽으며 Scene 뷰·다른 카메라의 가시성은 사용하지 않는다. 미지정/비활성 카메라·잘못된 여유 거리는 Sleep만 끄고 기존 수집을 유지한다.
- 화면 밖에서도 드롭은 활성·Count·보상 데이터를 보존하며 자동 소멸/풀 반환하지 않는다. 카메라 이동·줌/위치 변경 후 다음 유효 처리에 복귀한다. 영혼·일시정지·게임 오버 gate, 물약 보존, 풀 재사용·비활성 중 새 런 초기화는 유지한다.
- 전체 드롭 화면 판정 O(N)은 남으며 화면 밖 수집 스냅샷과 자석·획득 처리를 줄이는 범위다. 공간 인덱스·저빈도 검사 및 실제 장기 성능 개선 수치를 확정하지 않는다. 카메라 참조 미설정인 기존 Scene/Prefab에는 자동 적용하지 않는다.
- Unity CLI `1.0.0-beta.14` 최신 확인. Skills만 복사한 임시 프로젝트 Unity `6000.0.82f1` EditMode **155/155 PASS**(신규 Sleep 13개, 실패·스킵 0). 최초 샌드박스 실행의 라이선스/UPM IPC 실패 후 권한 재시도 성공. XML `/private/tmp/soulshift-drop-sleep-check/editmode.xml`, 로그 같은 폴더 `editor.log`, 최초 실패 로그 `sandbox-editor.log`. 검증 복사본과 원본 C# 19개 바이트 일치·공백 검사 PASS.
- 검사: 화면 밖 보존·화면 안 이동, 카메라 이동/줌 및 다른 카메라 격리, 여유 거리, 미지정/비활성 카메라와 잘못된 설정의 기존 동작 유지, 비활성 중 초기화·풀 재사용, 영혼/정지/물약 유지, 원근 카메라, 이동 도중 카메라 이탈·복귀. 기존 142개 회귀도 통과했다.
- 실제 Scene 통합·PlayMode·장기 Profiler·빌드 **NOT_RUN**. TC-12/13 전체 완료를 의미하지 않는다. D(박서현)가 게임 카메라 참조·공용 Scene 배치·새 런 배선을 담당한다. 물약 회복/소비 정책(A), 적 사망 전달(B), 실제 스킬 합의·패시브 적용은 후속이다.
- 공용 Scene/Prefab·A/B/D 코드·SkillsIntegration·개인 .gitignore를 수정하지 않았다. 사용법·직접 확인 순서는 Skills README의 Sleep 절을 따른다. 선행 PR #91 → #96 → 이 작업 순서로 검토·병합하며, develop 대상 diff에 선행 변경이 포함된다.


### 물약 수집 요청 인터페이스 (#101, 2026-10-29)

- C 소유 `PotionReceiver.TryReceivePotion(int amount)` 계약과 Collector의 선택적 참조를 추가했다. 수신기 미연결/비활성 상태에서는 기존처럼 물약을 이동·소비하지 않는다. 외부 수신기가 true로 수락한 드롭만 풀에 반환하며 false로 거절하면 보존·재시도한다.
- 양의 요청량은 생성 시 스냅샷이다. A(박채연)가 동일 플레이어의 실제 회복 수신기와 최대 HP 소비·회복 상한 정책을 구현/협의한다. **실제 HP 회복·정책은 이번에 구현/확정하지 않았다.** C가 HP 상태를 중복 관리하지 않는다.
- 요청 중 claim으로 중복 회복을 막고, 초기화 중 생성된 새 드롭을 이전 요청이 회수하지 않는다. 외부 요청 예외는 회복 여부 불명으로 간주해 해당 물약을 회수하고 전파한다(중복 회복 방지). A 수신기는 회복 확정 후 알림 예외를 내부 처리해야 한다. 코인과 같은 육체/PLAY gate·자석 수치·Sleep 규칙을 따른다.
- Unity CLI 1.0.0-beta.14 최신 확인, Unity 6000.0.82f1 Skills 임시 복사본 EditMode **165/165 PASS**(신규 10·실패/스킵 0). C# 20개 바이트 일치·공백·Assets GUID 중복 검사 PASS. XML: `/private/tmp/soulshift-potion-contract-check/editmode.xml`.
- 실제 A/D 상태·HP 연결/Scene/PlayMode/장기 Profiler/빌드 **NOT_RUN**. D(박서현)가 Collector 수신기 참조·공용 Scene·새 런 배선을 담당한다. TC-12/13 전체 완료로 표시하지 않는다. 선행 PR #91 → #96 → #100 기반이며 develop 대상 diff에는 해당 선행 변경이 포함된다.

### 최신 develop 반영: 메인 Scene 임시 처리 갱신 (2026-10-28, #66)

- 병합된 #59·#61(난이도 API), #67·#68(항상 추적), #64·#69(스킬 선택 세션), #70(코인 지갑) 기준으로 메인 Scene의 임시 처리를 다시 확인했다. 이번 갱신 시점 develop 이후 새 병합은 없다.
- 난이도 배율: `SpawnSettings.Phase`에 `healthMultiplier`·`damageMultiplier`(기본 1, 값은 TBD-09)를 추가하고 `SpawnDirector`가 `Instantiate` 직후 B `EnemyLifecycle2D.ApplyDifficulty`를 호출한다. 실패하면 경고한다. 기존 `SpawnSettings.asset`은 다시 저장하지 않아도 배율 1로 읽힌다.
- 추적: `SpawnDirector`의 탐지 범위 경고는 `AlwaysChase`가 꺼진 적만 대상으로 한다. `Enemy_Warrior`는 켜져 있어 경고가 나오지 않는다.
- 새 런 초기화: D `Core/RunInventoryReset`가 `RunResetRequested`에서 스킬 선택 세션(연결된 경우 `TryResetForNewRun`) 또는 `SkillInventory.ResetInventory()`와 `CoinWallet.ResetForNewRun()`을 호출한다. Awake~OnDestroy 동안 구독한다. 메인 Scene Player 인스턴스에 `CoinWallet`·`RunInventoryReset`를 추가했다(Player.prefab 원본은 그대로).
- Unity 6000.0.82f1 batch mode 재생성·정적 검사 `PASS`. Play 검증 10개 `PASS`(Console 오류 0): 기존 설정 배율 1, START 후 적 생성, 체력 배율 2 적용·`EnemyDefinition` 원본 불변, 스킬 1개·코인 7 → GAME_OVER → RESTART 후 슬롯 0·코인 0·적 정리. 전체 EditMode **138/138 PASS**.
- 적 4종 스폰(#84 병합 후): `SpawnSettings.asset`의 0·300·600초 구간 모두에 `Enemy_Golem`·`Enemy_Assassin`·`Enemy_Mage`를 추가했다. 가중치는 기사 포함 4종 모두 1(균등)인 **임시값(TBD-09)** 이며 Inspector에서 바꾼다. 마법사 적은 투사체 없이 사거리 5 안 즉시 피해인 B의 임시 처리(#84)라 Play 체감이 다를 수 있다.
- 4종 스폰 검증 `PASS`(Console 오류 0): 구간마다 4종 항목·가중치 1, `PickEnemy`가 4종을 모두 고름, Main Scene Play에서 생성 간격 0.1초로 낮춘 런타임 복사본으로 60마리 생성(기사 15·골렘 7·암살자 20·마법사 18), 4종 모두 체력 배율 2 적용·`EnemyAnimator2D` 있음, GAME_OVER → RESTART 후 적 정리. 최신 develop(#85 포함) 기준 전체 EditMode **172/172 PASS**.
- 아직 배치하지 않음: C `PlayerSkillSelectionBinding`(선택·교체 UI와 `PauseReason.Selection`이 아직 없고, 실제 육체 후보 카탈로그가 합의 전이라 샘플 `test_knight`만 있음), `DropSystem`(B 사망 위치 전달·`DropSettings` 수치 미정), HUD 코인·슬롯·붕괴 표시(HUD 기능 작업). `RunInventoryReset`는 선택 바인딩을 선택 참조로 받아, 배치하면 바로 세션까지 초기화한다.

### 메인 Scene 플레이 보완 (2026-10-29, #92)

- 재시작 카메라: `CameraFollow2D`에 선택 참조 `gameFlow`를 추가했다. `RunResetRequested`(START·GAME_OVER → PLAY)를 받으면 다음 `LateUpdate`에서 보간 없이 대상 위치(맵 경계 제한 적용)로 옮긴다. 플레이어 위치 초기화(A `PlayerRunReset`)와 구독 순서에 상관없게 한 프레임 늦춘다. PAUSE → PLAY는 새 런이 아니라 그대로 보간한다. 비워 두면 예전처럼 동작한다.
- ESC: SHOP에서 ESC를 누르면 START로 돌아간다(01 §13 "이전 화면", FR-U04와 같은 전이). START·GAME_OVER·CLEAR에서는 아무 일도 하지 않는다.
- 투사체 표시: `MainSceneBuilder`가 B `PlayerProjectileLauncher.projectileSprite`에 `Art/UI/UI_White.png`(PlayerCombatTest와 같은 **임시 sprite**, 발사기 색으로 칠함)를 연결한다. 최종 투사체 아트는 미정이다.
- Unity 6000.0.82f1 batch mode에서 `Main.unity` 재생성·정적 검사 `PASS`. Play 검증 16개 `PASS`(Console 오류 0): 실제 ESC 키 입력으로 SHOP → START, START·GAME_OVER 유지, 투사체에 sprite 표시, 플레이어를 멀리 옮겨 카메라가 따라간 뒤 GAME_OVER → RESTART 다음 프레임에 카메라가 시작 위치로 즉시 이동, PAUSE → RESUME은 런 초기화·즉시 이동 없음. CLEAR의 ESC는 코드 경로만 확인했다. 전체 EditMode **172/172 PASS**.
- 참고: batch mode에서 키 입력을 넣으려면 `editorInputBehaviorInPlayMode=AllDeviceInputAlwaysGoesToGameView`와 함께 `backgroundBehavior=IgnoreFocus`도 필요하다(포커스가 없으면 키보드가 꺼짐). 둘 다 저장하지 않았다.

### 붕괴 시야 마스크 (2026-10-29, #99)

- `UI/CollapseVisionMask`: 빙의 직후(붕괴 100)에는 화면 전체가 보이고, 반경은 A `CollapseSystem.Normalized`에 비례해 붕괴가 줄수록 조금씩 좁아진다(`RadiusFor`, 02 문서 합의대로 연속 시야는 `Normalized`). 시작 반경은 플레이어에서 가장 먼 화면 모서리까지 거리라 맵 끝에서 카메라가 멈춰도 처음엔 덮이는 곳이 없다. 원 밖 어둡기는 `darkness`(0.8) 하나로 고정한다. FR-D05 단계(100~51, 50~31, 30~11, 10~1, 0)는 `Value`로 판정해 `CurrentStage`로만 노출한다(경고 표시용, `StageIndex`). 빙의로 100이 되거나 영혼으로 바뀔 때처럼 크게 바뀌면 `transitionSeconds`(0.5초) 동안 부드럽게 잇는다. 중심은 플레이어 월드 위치를 카메라 뷰포트로 바꾼 값이라 맵 끝에서 카메라가 멈춰도 플레이어를 따라간다(FR-D04). 붕괴 값은 읽기만 하고 다른 수치는 건드리지 않는다(FR-D06).
- 표시: 전체 화면 UI 이미지 + 셰이더 `SoulShift/UI/VisionMask`(`Art/UI/Shaders`). 메인 Scene Canvas 첫 자식이라 HUD·화면 패널이 위에 그려진다. START·SHOP·GAME_OVER·CLEAR에서는 숨기고 PAUSE에서는 유지(전환도 멈춤). 새 런 시작 시 보간 없이 초기 시야로 맞춘다.
- 영혼 상태: 붕괴가 없어 가장 좁은 시야로 보지 않고 덮지 않는다. **기획 미정**.
- 변경(2026-10-30): 처음에는 단계마다 반경과 암전을 함께 바꿨는데, 의도는 "처음엔 화면 전체가 보이고 붕괴 시간 동안 시야가 차근차근 좁아짐, 어둡기 0.8"이라 시작 반경 화면 전체 자동 계산 + 연속 축소 + 어둡기 고정으로 바꿨다. batch mode 재검증 **21/21 PASS**(Console 오류 0, batch 화면비 4:3이라 시작 반경 9.38): 셰이더를 실제로 그려 붕괴 100에서 덮인 픽셀 0, 75부터 모서리 암전 시작, 75·50·25·1에서 반경 7.66·5.94·4.22·2.57·어둡기 0.8·단계 일치, 원 밖 어둡기 0.8(렌더 텍스처 alpha 0.64 = 0.8²), 실제 감소 1.5초 동안 붕괴 78.59→77.34·반경 7.883→7.845(조금씩), PAUSE 반경 고정, 맵 구석(플레이어 뷰포트 0.37, 0.49)에서도 붕괴 100이면 덮인 픽셀 0, GAME_OVER 숨김, RESTART 후 영혼 마스크 없음. 아래 38/38은 변경 전 기록.
- 변경(2026-11-01, #124): 어둡기 0.8 반투명이라 시야 밖 적 실루엣·배경이 비쳐 보여서, 육체 상태에서는 원 밖을 완전 불투명 검정으로 덮는다(셰이더 `_Darkness`·`darkness` 제거). 경계 폭은 0.6유닛으로 좁혔다. 반경은 화면 전체 자동 계산·`Normalized` 비례 대신 `CollapseVisionProfile.EvaluateRadius`(별도 어셈블리 `SoulShift.UI.Vision`)가 붕괴 `Value` 100·50·30·10·0에서 9·7·5·3.5·2.5유닛을 지나는 구간별 직선으로 계산한다. 반경은 0.35초로 따라가고, 영혼 상태·런 밖에서는 마스크를 끄며 다시 육체가 되면 보간 없이 맞춘다. 단계(`StageIndex`·`CurrentStage`)는 그대로 경고용이다. EditMode `SoulShift.UI.Vision.EditorTests` 11개가 앵커 5곳·구간 사이 4곳·범위 밖 2곳을 검사한다. 위의 "시작 반경 화면 전체·어둡기 0.8" 설명과 21/21·38/38 기록은 변경 전이다.
- 생성: `Tools > SoulShift > UI > Create Vision Mask Prefab` → `Art/UI/VisionMask.mat`·`Prefabs/UI/VisionMask.prefab`. `MainSceneBuilder`가 배치하고 gameFlow·player·collapse·viewCamera를 연결·검사한다.
- Unity 6000.0.82f1 batch mode(별도 worktree, 열린 에디터와 분리) 검증 **38/38 PASS**(Console 오류 0): `StageIndex` 경계값 11개, 셰이더 렌더(원 안 투명·원 밖 암전), 마스크가 Canvas 첫 자식·런타임 머티리얼 복사본, START 숨김, 영혼 PLAY 암전 없음, 육체 빙의 후 붕괴 100·51·50·31·30·11·10·1에서 단계값 적용, 단계 변경 보간, PAUSE 중 반경 고정·표시 유지, 맵 구석(5.5, 5.5)에서 카메라가 멈춘 채 중심이 플레이어 뷰포트(0.37, 0.49)와 일치, GAME_OVER 숨김, RESTART 후 영혼 시야로 즉시 복귀. 전체 EditMode **172/172 PASS**.
- 미실행: 실제 화면 육안 확인(암전 정도·가장자리 모양), 실시간 2분 붕괴 진행. 플레이어 청록 오라가 암전 중에도 보이는지(FR-U07)는 A 오라 구현 후 확인.

## 최종 보스 패턴 3개 (2026-10-30, #112)

- 문서에는 "최종 보스 약 3개 기본 패턴"(FR-B07)만 있고 구체 동작은 **TBD-11**이다. 아래는 모두 **임시값(TBD)**이다. 01_GAME_SPEC은 "바닥 범위 예고 패턴은 추가 개발 범위"라고 하나 명세서 v1.1에는 그 제외가 없어 충격파 예고를 단색 플레이스홀더로 넣었다(리뷰어 확인 요청).
- `BossPatternScheduler`(Bosses asmdef, 순수 C#)가 쿨다운 4초 → 예고 → 실행을 돌진 → 방사형 → 충격파 순서로 반복한다. `BossPatternController`(BossesIntegration)가 이동·피해·투사체·예고를 맡고 `Boss_Final` 프리팹에만 붙는다(`Tools > SoulShift > Bosses > Setup Final Boss Patterns`, 멱등). 순서는 `patternOrder`로 바꿀 수 있다.
- 돌진: 1초 예고(방향 선) 후 시작 시점의 플레이어 방향으로 최대 1초, 이속 ×3, 피해 공격력 ×1.5, 한 번 닿으면 그 돌진에서는 추가 피해 없음, 맵 경계에서 종료. 방사형: 8방향 `EnemyProjectile2D`(속도 8·수명 2초·판정 0.2, 임시), 피해 공격력 ×1. 충격파: 1초 예고(원) 후 보스 중심 반지름 4 안의 플레이어에게 공격력 ×1.2(판정은 플레이어 중심 거리).
- 피해는 `PlayerStateController.TakeDamage`에 `lifecycle.DamageMultiplier`를 곱해 넘긴다(영혼·무적·일시정지·게임 오버는 TakeDamage가 처리). 패턴 시전 중에는 `EnemyBrain2D`를 껐다 켜서 추적·접촉 공격을 멈춘다(EnemyBrain2D는 수정하지 않음). 죽은 보스는 다시 켜지 않는다.
- 정리: 보스 사망 시 패턴 중단·예고·남은 투사체 제거. 새 런(`RunResetRequested`)에서 패턴 초기화·예고·투사체 제거(구독은 OnEnable/OnDisable 짝). 투사체는 `EnemyProjectileRunResetCleanup`을 달아 발사자가 먼저 파괴돼도 재시작에 사라진다. 일시정지 중 scaled time으로 정지.
- 검증(Unity 6000.0.82f1 batch mode): 전체 EditMode **269 통과 / 실패 0 / 건너뜀 0**(기준선 260 + 스케줄러 9), 전체 PlayMode **50 통과 / 실패 0 / 건너뜀 0**(기준선 39 + 패턴 11), 종료 코드 모두 0. 사망 시 투사체 정리·돌진 중복 피해·투사체 런 초기화 정리·쿨다운 재시작을 각각 제거한 변이에서 해당 테스트가 실패함을 확인했다.
- 미실행: 육안 확인(예고 모양·돌진 체감·충격파 범위), 패턴 컴포넌트가 붙은 실제 프리팹으로의 CLEAR 전 과정(기존 `BossDirector` PlayMode 테스트는 통과), 메인 Scene에서의 실제 플레이. 보스 HP 1000(명세서 100)은 기존 값 그대로다.

### 드롭 획득 완료 알림 (2026-10-30, #110)

- C `DropSystem.Collected`는 코인/물약 요청이 true로 완료되고 풀 반환까지 끝난 후 종류·생성 시 요청량·획득 좌표의 불변 값 스냅샷을 1회 전달한다. 물약 요청량과 실제 HP 회복량은 구분한다.
- 거절·미연결·영혼·정지·Sleep·초기화 정리는 알리지 않는다. 지급 예외는 기존 중복 방지 반환을 유지하되 성공 알림은 생략한다. 지급/반환/알림 중 새 런 초기화는 이전 런의 남은 알림을 억제한다. 연출 구독자 예외는 개별 로그 후 계속하며 재지급하지 않는다.
- 미정 수치·최대 HP 물약 소비·보스 보상 정책 유지. Inspector 추가 설정 없음. C 연출 에셋/재생 구현·D Scene/구독 수명·A 실제 회복 수신기는 후속이다. 공용 Scene/Prefab·A/B/D 코드 변경 없음.
- 검증: Unity 6000.0.82f1 임시 Skills EditMode **196/196 PASS**(신규 14, 실패·스킵 0). C# 24개 원문/복사본 바이트 일치·Assets GUID 중복·공백 검사 PASS. XML `/private/tmp/soulshift-drop-event-check/editmode.xml`. 최초 샌드박스 소켓 제한과 잔여 라이선스 프로세스 mutex 충돌은 이번 검증 프로세스만 종료 후 권한 재실행으로 해소했다. 실제 이펙트·효과음·Scene 통합·PlayMode·빌드 `NOT_RUN`. TC-12/13 전체 완료로 표시하지 않는다.

## 획득 파티클·효과음 재생 연결 (2026-10-30, #114)

- C `DropCollectionFeedback` 추가. #111 `DropSystem.Collected` 선행 의존이며, 스냅샷 종류·월드 위치로 전용 파티클과 코인/물약별 클립을 재생한다. 지급·HP·공통 정지 정책을 변경하지 않는다.
- 재사용 World 공간 ParticleSystem에 설정한 개수만 Emit한다. Emitter 이동·매 획득 Instantiate 없음. Max Particles로 동시 개수를 제한한다. 비활성/Local/Custom 시스템·0 이하 방출량·누락된 오디오 참조는 해당 연출을 생략하며 획득에는 영향이 없다.
- 활성 시 구독·비활성 시 해제 및 연출 정리. D가 새 런 정리에서 DropSystem과 함께 `ResetForNewRun`을 호출해야 한다. 전용 파티클·AudioSource만 연결한다. 공용 Scene/Prefab·A/B/D 코드 변경 없음.
- 실제 파티클/클립 에셋·수치·믹서·Scene 배치는 미확정/미연결이다. C가 에셋을 설정하고 D가 배치·초기화·공통 Pause 오디오 정책을 연결한다. 사용법과 수동 확인은 `Skills/README.md`를 따른다. TC-12/13·전체 게임 통합 완료로 표시하지 않는다.
- Unity `6000.0.82f1` 임시 Skills 프로젝트 최종 EditMode **196/196 PASS**, 신규 PlayMode **16/16 PASS**(실패·스킵 0). 위치/종류 분리·연속 방출/용량·구독 수명/파괴·거절/오버플로·이전 런·누락 참조·World/Local/Custom·0 이하 개수·AudioSource 클립 분기/비활성/재생/정지·실제 파티클 수명 소멸을 확인했다. 오디오는 생성한 무음 클립의 엔진 재생 상태 검사이며 실제 효과음 청취를 뜻하지 않는다.
- 최초 샌드박스 라이선스 IPC 대기는 이번 검증 프로세스만 종료하고 권한 재실행으로 해소했다. 최초 EditMode 연출 검사 6건 실패 후 런타임 테스트를 PlayMode로 분리하고 방출 시 재생 시작을 보완했다. 추가 오디오 2건의 초기 상태 실패는 명시적 Stop 사전조건을 추가해 해소했으며 위 최종 결과를 기준으로 한다.
- 원본/검증 복사본 C# 26개 바이트 일치·Assets GUID 중복 없음·변경 공백 검사 PASS. XML `/private/tmp/soulshift-drop-feedback-check/editmode.xml`, `playmode.xml`. Unity CLI beta.15 업데이트 확인(설치 beta.14 유지).
- **NOT_RUN:** 실제 연출 에셋 육안·효과음 청취, 메인 Scene/A/B/D 통합, 공통 Pause 오디오·새 런 실제 배선, 장기 Profiler, 실행 빌드.
