# SOUL SHIFT 구현 계획

목표는 빠르게 플레이 가능한 수직 슬라이스를 만든 뒤 기능을 한 단계씩 추가하는 것이다. 규칙은 [01_GAME_SPEC.md](01_GAME_SPEC.md), 테스트는 [03_QA_AND_OPEN_ISSUES.md](03_QA_AND_OPEN_ISSUES.md)를 따른다.

## 1. 구현 원칙

- 한 기능에는 상태를 소유하는 주체를 하나만 둔다.
- 게임 전체 정지는 `GameFlow`가 제어한다.
- 플레이어의 육체·영혼 전환은 `PlayerStateController` 한 곳에서만 수행한다.
- 밸런스 수치는 ScriptableObject 또는 직렬화된 설정 데이터로 관리한다.
- UI는 게임 데이터를 직접 변경하지 않고 명령 또는 이벤트만 보낸다.
- 적·투사체·드롭은 풀링을 우선한다(기획서·NFR-07 요구는 드롭·장기 잔존 아이템에 한함. 적 풀링은 요구가 없어 보류, 팀 확인(D)).
- 먼저 단순한 동작을 완성하고 연출과 최적화는 뒤에 추가한다.
- 미정 규칙은 하드코딩하지 말고 [03_QA_AND_OPEN_ISSUES.md](03_QA_AND_OPEN_ISSUES.md)에 남긴다.

## 2. 최소 폴더 구조

```text
Assets/_Project/
  Scenes/
  Scripts/
    Core/
    Player/
    Combat/
    Enemies/
    Bosses/
    Skills/
    UI/
    Data/
  Prefabs/
  ScriptableObjects/
  Art/
  Audio/
```

이보다 깊은 폴더는 실제 파일이 많아질 때만 추가한다.

## 3. 핵심 책임

| 구성 요소 | 책임 |
| --- | --- |
| `GameFlow` | START·SHOP·PLAY·PAUSE·GAME_OVER·CLEAR 전이, 전체 시간 정지, 재시작 |
| `RunClock` | 플레이 시간과 보스 등장 시각 제공 |
| `PlayerStateController` | 육체·영혼 상태, HP 0·붕괴 0·자발 이탈 처리 |
| `PlayerMovement` | 8방향 이동과 충돌 |
| `PlayerStatusEffects` | 육체가 받는 기절·둔화·밀쳐내기(`ApplyStun`·`ApplySlow`·`ApplyKnockback`). 영혼·무적 중에는 받지 않고, 적·스킬은 이 함수만 호출한다 |
| `AutoAttackController` | 대상 검색, 쿨타임, 현재 육체 공격 실행 |
| `PossessionSystem` | 유효 시체 검색, 빙의, 직접 전환, 시체 만료 검사 |
| `CollapseSystem` | 100-0 감소, 약 1분 수명, 시야 이벤트 |
| `SkillInventory` | 10슬롯, 획득·레벨업·교체·상실 |
| `SpawnDirector` | 구간별 일반 적·잡몹 생성과 난이도 데이터 |
| `BossDirector` | 5·10·15분 보스 생성, 사망 이벤트 발행·최종 보스 처치 시 클리어 요청(처치 제한 시간 없음). 보상은 B(`BossRewardGranter`)가 사망을 구독해 C의 `CoinWallet` 코인·A의 `Heal` HP로 즉시 지급 |
| `DropSystem` | 코인·물약 생성, 잔존, 육체 상태 자석 획득 |
| `HUDController` | 상태를 읽어 표시하고 UI 입력만 전달 |

클래스명은 프로젝트 관례에 맞게 바꿀 수 있지만 책임을 여러 관리자에 중복시키지 않는다.

## 4. 데이터 정의

아래 데이터는 코드 상수 대신 Inspector에서 편집 가능하게 둔다.

- `BodyDefinition`: 최대 HP, 이동속도, 공격력, 공격 주기, 사거리, 공격 방식, 외형
- `SkillDefinition`: ID, 이름, 1-5레벨 효과, 아이콘
- `EnemyDefinition`: 육체 데이터, AI, 스킬 후보, 시체 생성 여부
- `BossDefinition`: 등장 시각, HP, 공격력, 패턴, 보상
- `SpawnSettings`: 시간 구간, 생성 간격, 최대 수, 생성 거리, 종류별 가중치
- `DropSettings`: 코인·물약 확률, 수량, 자석 반경·속도

모든 런타임 판정은 표시 이름이 아니라 안정적인 ID 또는 참조를 사용한다.

## 5. 상태 전이 순서

한 프레임에 여러 조건이 발생할 때 중복 전환하지 않도록 상태 전이를 요청하고 프레임 끝에 한 번만 확정한다.

권장 우선순위:

1. 최종 보스 처치 → `CLEAR`
2. 육체 HP 0 → `GAME_OVER`
3. 영혼 60초 만료 → `GAME_OVER`
4. 붕괴 0 또는 자발 이탈 → 영혼 전환
5. 빙의 성공 → 육체 전환

E 입력의 판정 순서는 확정됐다(2026-10-26, #53). 영혼은 빙의만, 육체는 범위 안에 유효 시체가 있으면 직접 빙의하고 없으면 자발 이탈한다. 입력 분기는 `PossessionSystem`의 한 곳에 둔다.

### 붕괴·육체 이탈 연동 (PR #22 리뷰 반영)

- `CollapseSystem.Max`는 100 고정이다. `Value`는 FR-D05의 절대값 단계 판정(100~51, 50~31, 30~11, 10~1, 0)에, `Normalized`(0~1)는 연속 시야·게이지 보간에 사용한다. 지속 시간만 Inspector에서 조정한다.
- 재활성화는 남은 붕괴 값을 유지한다. 비활성 중에도 `FormChanged`를 구독해 실제 새 육체 진입·런 초기화를 반영하며, 파괴 시 구독을 해제한다.
- HP 0 이후에는 `IsGameOverRequested`를 확인해 붕괴 감소·변경 알림을 중단한다.
- `CollapseSystem`은 `DefaultExecutionOrder(10000)`의 `LateUpdate`에서 처리한다. 전투 피해를 주는 스크립트의 실행 순서는 반드시 10000 미만이어야 하며, 별도 Script Execution Order 설정으로 뒤집지 않는다. 이 순서 안의 Update/LateUpdate 피해가 붕괴 0보다 먼저 확정된다. 이후 단계에서 피해를 적용하는 시스템은 통합 시 상태 전이 중재가 필요하다.
- 자발 이탈은 `player.LeaveBody(BodyLeaveReason.Voluntary)`를 사용한다. 붕괴는 `BodyLeaveReason.Collapse`를 사용한다. 정지·사망·영혼 상태에서는 두 요청 모두 거부된다.
- `BodyDissolved`의 형식은 `Action<BodyDefinition, BodyLeaveReason>`이다. 구독 예: `player.BodyDissolved += (lostBody, reason) => { /* C: 스킬 1개 상실 */ };`. 이벤트 시점에는 영혼 전환이 끝나 `CurrentBody`가 null이므로 사라진 육체는 `lostBody` 인자를 읽는다. 초기화·직접 육체 교체·HP 0에서는 이벤트가 발생하지 않는다.

## 6. 단계별 구현

### 단계 1. 프로젝트 기반

- URP 2D 프로젝트와 Pixel Perfect Camera 구성
- 640x360 Canvas와 16:9 검증
- `GameFlow` 상태 전이와 시간 정지
- START → PLAY → PAUSE → START 기본 이동

완료 조건: 빈 맵에서 상태 전이와 일시정지가 오류 없이 동작한다.

### 단계 2. 플레이어 수직 슬라이스

- 영혼 시작, 8방향 이동, 맵 경계
- 임시 일반 적 1종과 약한 영혼 자동 공격
- 시체 10초, E 빙의, 육체 이동과 자동 공격
- 육체 HP 0 게임 오버

완료 조건: 영혼으로 적을 처치하고 빙의한 뒤 전투할 수 있다.

### 단계 3. 육체 전환과 붕괴

- 육체→육체 직접 빙의
- 자발 영혼 전환
- 붕괴 100-0, 약 1분, 0에서 영혼 전환
- 영혼 60초 제한
- 붕괴 시야 마스크

완료 조건: 모든 전환 경로에서 육체, HP, 붕괴, 충돌 설정이 한 번만 갱신된다.

### 단계 4. 육체 4종과 전투

- 기사·마법사·암살자·골렘 데이터
- 4종 기본 공격과 자동 대상 선택
- 피격·사망·시체·투사체 처리
- 공격 방향을 반영한 8방향 표시

완료 조건: 같은 전투 틀에서 데이터 교체만으로 4종 공격이 구분된다.

### 단계 5. 패시브 능력

- 스킬 데이터와 10슬롯
- 육체별 스킬 3종(총 12종) 데이터와 자동 발동. 수치는 게임 규칙 9.1절
- 빙의 후 선택(후보 3개 중 1개, 5레벨 스킬 제외), 보유 스킬 레벨업
- 가득 찬 슬롯의 교체와 취소
- 영혼 전환 시 무작위 스킬 상실
- 선택 중 전체 플레이 정지

완료 조건: 획득·레벨업·교체·상실·취소 후 데이터와 HUD가 일치한다.

### 단계 6. 적 생성과 드롭

- 카메라 밖 유효 위치 생성
- 시간 구간별 난이도
- 잡몹, 코인, 물약
- 코인 육체·영혼 자석 획득, 물약 영혼 획득 차단
- 풀링과 화면 밖 Sleep

완료 조건: 15분을 가속 실행해도 생성 수와 장기 잔존 드롭이 통제된다.

### 단계 7. 보스와 런 진행

- 5분·10분 중간 보스, 15분 최종 보스
- 중간 보스 처치 제한 시간 없음(DEC-01)
- 이전 보스가 살아 있어도 예정 보스 생성
- 모든 보스전에서 일반 적·잡몹 생성 유지
- 최종 보스 처치 시 클리어(중간 보스가 남아 있어도 클리어)

완료 조건: 시간 가속 테스트에서 보스 중첩과 클리어 전이가 정확하다.

### 단계 8. 화면과 제출 품질

- HUD, 능력 선택·교체, 게임 오버, 클리어
- 상점 화면과 뒤로가기만 구현
- 플레이어 청록 외곽선, 보스 크기와 실루엣 구분
- 필수 효과음과 최소 BGM 전환
- 재시작 초기화와 전체 QA

완료 조건: 새 실행부터 클리어·게임 오버·재시작까지 끊기지 않는다.

## 7. 기능 구현 요청 형식

AI에게 작업을 요청할 때 아래 네 가지만 제공한다.

```text
작업 단계: 단계 번호와 이름
목표: 이번에 끝낼 한 기능
관련 규칙: 01_GAME_SPEC.md의 절 번호
완료 조건: 03_QA_AND_OPEN_ISSUES.md의 검사 항목
```

한 요청에서 서로 다른 단계의 기능을 섞지 않는다.

## 8. 완료 정의

기능은 다음 조건을 모두 만족할 때만 완료다.

- 플레이 모드에서 정상 경로와 실패 경로를 확인했다.
- 일시정지와 재시작 뒤에도 올바르게 동작한다.
- 수치를 Inspector에서 바꿀 수 있다.
- 상태 전이가 중복 실행되지 않는다.
- 콘솔에 새 오류가 없다.
- 관련 QA 항목에 결과를 기록했다.

## 9. 보스별 숲 맵 테마 (#279, D 담당)

- 독립 `Prefabs/Map/BossThemes/BossMapThemes.prefab`을 사용한다. 공용 Main/ForestMap/Player/보스 Prefab과 전투 코드는 수정하지 않는다. 메인 Scene 배치는 담당자가 직접 한다.
- `Core/MapThemes/BossMapThemeController`는 기존 `BossDirector.BossSpawned/BossDefeated`와 `GameFlow.StateChanged/RunResetRequested`만 구독한다. 늦은 활성화/재활성화 때는 공개된 `EnemyLifecycle2D.Definition`, `Health.IsAlive`를 읽는다.
- 최신 develop `7d2e8214`의 전역광 RGB (0.5, 0.62, 0.78)·강도 0.24, MapMoodVolumeProfile, 기존 플레이어/랜턴 빛과 붕괴 시야를 유지한다. 바닥 타일색과 소품 표시물만 교체한다. 보스 등장 연출(B `BossEntrance`)이 끝나면 보스 자리에서 들쭉날쭉한 빛 테두리 원이 가속하며 퍼지고 원 안쪽이 테마로 바뀐다. 테두리는 `BossFieldRim.mat`(조명 영향 없음)을 쓴다.
- 번호: 집행관=0, 감찰관=1, 사냥꾼=2. 중첩 시 최고 생존 번호 우선은 `BossMapThemePolicy`에 격리한 임시 정책이다. 등장 후 대기·시작 반지름·속도·가속·들쭉날쭉함·어두운 띠·테두리 폭과 장식 24개는 Prefab, 바닥색·테두리 색은 테마 에셋 Inspector에서 조정한다.
- `Core/Editor/BossMapThemeBuilder`의 Build Assets and Prefab 메뉴는 전용 소품 48종·테마 3종·Prefab을 재생성한다. 수동 테마 설정은 덮어쓰므로 필요하면 복제한 뒤 사용한다.
- 사용법·담당 인터페이스·설정·남은 확인은 `Assets/_Project/Art/Map/BossThemes_v1/README_KO.md`에 정리했다. 프리뷰 메뉴에서 테마 선택/기본 숲 복원을 확인한다. 기존 무봉제 지면 타일은 유지한다.
- 보스별 맵 공격 피해/스탯/타이머/스킬은 범위 밖이다. 필요한 공격 인터페이스는 B 담당과 별도로 연결한다.
