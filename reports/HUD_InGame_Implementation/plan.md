# 블랙·실버 HUD 및 슬림 보스 UI 적용 계획

## 승인된 사양
사용자가 확인한 HUD_BlackSilver_CompactBoss_v2 시안을 실제 게임에 적용한다. 좌상단 4종 빙의 스택, 상단 중앙 플레이 타임, 200×28 보스 통합판(이름·중간 보스 남은 시간·체력), 우상단 카운터·상점, 하단 스킬10·HP·붕괴·아이템6. 플레이어 초상화·이름은 숨긴다.

## 범위와 원칙
- 최신 origin/develop 기준 codex/472-black-silver-hud, 이슈 #472.
- 기존 프리팹 오브젝트 ID와 런타임 참조를 유지하는 생성기 수정. Main에는 필요한 UI 루트 배치 오버라이드만 갱신한다.
- 전투·스택 집계·아이템 효과는 수정하지 않고 공개 데이터와 이벤트를 구독한다.
- 기존 패키지 변경과 다른 미추적 파일은 이번 작업에 포함하지 않는다. 커밋·푸시·PR은 별도 요청 전 만들지 않는다.
- 새 요청은 시안 승인과 바로 구현 지시를 포함하므로 추가 디자인 승인 없이 이 세션에서 직접 구현한다.

## 작업
- [x] 실제 프리팹 배치·스택 표시·슬림 보스 데이터 표시를 검증하는 회귀 검사를 추가하고 기존 상태의 실패를 확인한다.
- [x] HUDLayoutV2Builder와 BossHealthHUDBuilder를 승인 배치·새 에셋으로 전환하고 생성 반복 시 참조·이벤트 연결을 보존한다.
- [x] HUDController의 프로필 필수 참조를 선택 사항으로 바꾸고 스택 변경·초기화와 붕괴 남은 시간을 읽어 표시한다. 보스 패널은 표시 중인 보스와 일치하는 타이머만 표시한다.
- [x] Unity에서 HUD·BossHealthHUD 프리팹에 적용하고 Main의 UI 루트 위치를 동기화한다. 에디터/PlayMode 검사와 화면 캡처를 수행한다.
- [x] 수정 범위와 검증 결과를 기록하고 전체 변경을 검토한다.

## 주요 회귀 조건
영혼/육체 전환, 스택50→MAX/새 런 초기화, 선택창·Pause, 중첩 보스/최종 보스, 아이템·상점 연결과 생성기 재실행. UI 출력이 게임 데이터를 수정하면 안 된다.

## 구현 및 확인
- 이슈: https://github.com/parkcy0720/SoulShift_2D/issues/472
- 브랜치: `codex/472-black-silver-hud` (origin/develop 기준).
- 실제 `HUD.prefab`와 `BossHealthHUD.prefab`에 적용 완료. Main 변경은 보스 루트 너비·높이·상단 위치 3개 값이다.
- 스택은 PossessionStacks 변경/초기화 이벤트를 읽고, 꺼졌다 켜질 때 다시 읽는다. 50은 MAX. 플레이 타임은 00:00 형식.
- 붕괴 시간은 CollapseSystem의 설정된 지속 시간과 현재 게이지로 계산하는 읽기 전용 속성을 추가했다.
- 보스 시간은 BossArrivalSequence의 읽기 전용 EncounterBossIndex와 현재 표시 보스를 비교해 같은 전투일 때만 출력한다. 최종 보스·등장 연출에는 비운다.
- 메뉴: `Tools > SoulShift > Main > Apply HUD Layout v2 To Main`으로 재적용. 기존 메뉴/API 이름은 호환성을 위해 유지한다.
- 초기 RED 검사에서 신규 요구 검사 5개 실패를 확인했고, 적용 후 EditMode 11개가 통과했다.
- 실행 검사에서 보스 3종·중첩·HP 피해 잔상·Pause·다시 켜기·새 런·선택 상태·스택 이벤트·MAX/리셋을 확인했다.
- 코드 리뷰: 동작·참조·이벤트 수명·좌표·반복 적용 점검에서 수정 필요 사항 없음.
- 실제 Unity 화면은 같은 폴더의 `boss_0.png`, `boss_1.png`, `boss_2.png`에 저장했다.
- 기존 Packages 변경은 이번 HUD 커밋에서 제외한다. 사용자 확인 후 커밋·푸시·develop 대상 PR 작성을 진행한다.

### 최종 검증 결과
- EditMode: 11/11 통과 (`edit-tests.xml`).
- PlayMode: 16/16 통과 (`play-tests.xml`). 보스 동작 6개와 상점/아이템 슬롯 10개.
- 실제 카운트다운 화면: `boss_countdown.png`. 이름과 시간이 겹치지 않고 별도 시간 판 없이 표시됨을 확인.
- C#·문서 변경의 공백 검사 통과. Unity 직렬화 파일은 Unity가 출력하는 기본 공백 형식을 유지했다.

### develop 통합
- develop의 #425(빙의 스택 HUD)를 병합했다. 두 UI 파일의 충돌은 새 배치를 유지하면서 설정 가능한 육체 ID·FormatPossessionStack·MAX 강조 색·집계 없음 표시를 보존하도록 해결했다.
- 열려 있는 사용자 Unity를 유지하기 위해 Temp/Hud472Verification에 Git 추적 파일과 충돌 해결 결과로 검증 복사본을 구성했다. 기존 미커밋 Packages 변경은 복사본에서 제외했다.
- 통합 후 PlayMode 18/18 통과 (`merge-play-tests.xml`). 스택 전용 검사 2개를 추가 포함했다.
- 통합 후 EditMode 11/11 통과 (`merge-edit-tests.xml`). 관련 검사 합계 29개 통과.
