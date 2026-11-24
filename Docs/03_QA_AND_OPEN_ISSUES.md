# SOUL SHIFT QA와 미정 사항

### #563 보스 공격 경고 분류와 발동 순간 고정 (2026-11-22, C 정원엽)

- **규칙(AD-BS02):** 보스 부착 경고는 발동 직전까지 보스를 따라 움직이고 발동 순간 위치가 고정된다. 지면 고정 경고는 예고 시작 때 위치를 확정하고 따라가지 않는다. 판정은 발동 순간의 위치를 쓰므로 경고와 일치한다.
- **구현:** `BossPatternController`가 `followBoss`로 등록된 예고를 보스 이동이 끝난 뒤(LateUpdate) 보스와의 간격을 유지하도록 옮긴다. 회전·크기는 그대로다. 발동하면 패턴이 예고를 지우므로 그 순간이 고정이다. 환경 공격 균열(`BossEnvironmentHazardDirector`)은 방향을 예고 시작 때 정하고 시작점만 보스를 따라가며 `BossHazardMath.BuildRiftFrom`이 예고와 판정에 같은 범위를 준다.
- **방향 해석(확인 필요):** "방향 고정"을 예고 시작 때 정한 방향을 발동까지 유지하는 것으로 해석했다(돌진·부채꼴·사슬 방향이 플레이어를 계속 조준하지 않는다). 발동 직전까지 플레이어를 다시 조준하는 방식은 난이도를 크게 바꾸므로 넣지 않았다.

| 분류 | 경고 | 처리 |
|---|---|---|
| 보스 부착(따라감) | 충격파, 돌진(`BossPatternController`) | `followBoss` |
| 보스 부착 | 사슬 돌진·당기기·휘두르기 경로, 나선 탄막 팔 선, 영혼 흡수 구역(예고), 유도 탄막 준비 원, 프리즘 십자 예고선(발동 때 중심도 보스 위치로 갱신) | `followBoss` |
| 보스 부착 | 환경 공격 영혼 사냥꾼 균열 | 시작점만 보스를 따라감(방향 유지), 판정과 일치 |
| 이미 실시간 | 추적 광선 | 매 프레임 보스 위치에서 다시 그림(변경 없음) |
| 지면 고정 | 내리찍기(플레이어 위치), 사슬 창살(플레이어 근처 중심), 순간이동 도착점, 사슬 행진(경로 띠와 충격 원 모두 시작 때 경로 전체를 확정하는 패턴이라 예외), 환경 공격 원·띠(화로·감시 광선) | 따라가지 않음(변경 없음) |
| 다른 대상에 부착 | 분신 돌진선(분신), 감시안 원(감시안 몸), 영혼 폭탄 원(구슬) | 보스가 아니라 각 대상에 붙어 있어 변경 없음 |
| 이 PR 범위 밖 | 도약 착지 표시(#554), 입력 반전 범위(#555) | 지면 고정 경고이므로 따라가지 않아야 한다. 해당 PR이 `followBoss`를 켜지 않으면 된다 |

### #414 상점 구매·보유·숫자키 슬롯 (2026-11-16, C 정원엽)

- **구현:** `ShopInventory`(Skills)가 상품 7종 가격·효과 수치(Inspector), `CoinWallet.TrySpend` 코인 차감 구매, 종류당 5개 보유, 숫자키 1~6 슬롯 자동 배치(비어 있는 가장 앞 번호, 기존 번호 유지, 비워진 번호 재사용), 부활권·최대 체력 증가 집계, 새 판 초기화를 맡는다. `ShopSlotInput`이 숫자키를 잇고 `ShopItemSlotsHud`가 HUD 하단 6칸을 표시한다. Main에는 `Apply Shop Inventory To Main`으로 연결했다.
- **연결 계약:** 효과는 각 상품 담당이 `SetUseEffect(id, Func<bool>)`로 등록한다(true=소비, false=수량 유지). 최대 체력 증가 적용(A)은 `Purchased`·`MaxHealthBonus`, 부활권 소비(A)는 `TryConsumeResurrectionTicket()`, 환경 공격(#423)은 `TryGrant`를 쓴다. 효과가 등록되지 않은 아이템은 숫자키로 쓰여도 수량이 줄지 않는다.
- **임시값:** 부활권 1,000코인 외 가격과 효과 수치는 01 §18.1 시험값이다. 상품 아이콘은 `Apply Shop Inventory To Main`이 HUD v2(#433) `SoulUI_ItemIcon_*_v1`(14px)을 `ShopProduct.icon`에 연결한다. 에셋이 없는 상품만 `placeholderTint` 색 칸으로 남는다. 환경 공격(#423) 아이콘은 연결 때 D(HUD)가 맞춘다.
- **이 PR에 없는 것:** 상점 패널 구매 버튼(#413 PR #439), 상품별 효과 실행(#415~#420, 메테오는 PR #449), 최대 체력 증가의 실제 HP 반영(A), 부활권 자동 발동(A).
- **리뷰 반영(2026-11-16):** 최신 develop(#439 상점 틀·#455 등)을 병합하고 Main.unity는 develop 쪽을 받은 뒤 `Apply Shop Inventory To Main`으로 다시 적용했다(`BuildInGameShop`·`BuildSoulSfxRig`·`BuildPossessionHeal` 뒤에 `BuildShopInventory`). `ValidateMainScene`에 `ShopInventory`·`ShopSlotInput`·`ShopItemSlotsHud`·`RunInventoryReset.shop` 연결 검사를 추가했고, HUD 탐색 경로를 `BottomPanel/ItemSlots`로 고쳤다. 앞서 적은 `ShopInventoryTests 61`은 오기이며 실제 27개다.
- **미정(팀 확인, P2):** 보스 등장 연출(`BossArrivalSequence.IsCinematic`) 중 숫자키 아이템 사용은 01 §18.1에 규칙이 없다(상점 열기만 금지). 지금은 허용 상태이며 버그로 보지 않는다. 막기로 정하면 `ShopSlotInput.CanUseNow`에 조건을 더한다.
- **슬롯 풀 일원화(P2, #456 협의):** 슬롯 수량의 기준은 `ShopInventory` 하나다. 환경 공격은 `TryGrant(kind)` + `SetUseEffect(kind, () => attack.Use(kind))`로 붙이는 안을 #456 쪽(B)이 맞춘다.
- **검증(macOS, Unity 6000.0.82f1, 임시 복사본, develop 병합본):** 전체 EditMode **1503/1503 PASS**, 전체 PlayMode **1147/1147 PASS**. `Apply Shop Inventory To Main` 뒤 Main 정적 연결 검사(신규 상점 검사 포함) 통과.
- **NOT_RUN:** Main 실제 플레이 육안(숫자키·HUD 칸·아이콘 표시), 상점 패널·실제 효과와의 통합, Windows 빌드.

### #561 회복 버섯 (2026-11-22, C 정원엽)

- **규칙(01 §19.4):** 맵에 무작위 20개, 직접 닿으면 기존 체력 물약과 같은 양(`Drop_Potion`) 회복, 자석 없음, 먹히면 30초 뒤 다른 무작위 위치에 재생성(동시 최대 20개), 숲 맵 장식 버섯 29개 제거, 기존 버섯 이미지·물약 획득 연출 재사용.
- **승인 시험값(2026-11-20, 플레이테스트 후 조정):** 획득 거리 0.6유닛, 영혼·만피 미소비, 재생성 타이머는 일시정지 중 정지. 모두 `HealMushroomField` Inspector 값이다.
- **구현:** `HealMushroomPlan`(개수·타이머, 순수 C#), `HealMushroomField`(위치 선택·판정, `DropSystemWithFeedback.prefab`에 부착해 Main.unity는 수정하지 않음), `DropCollectionFeedback.Play`(물약 획득 연출 재사용). 회복·영혼·만피 판정은 A의 `PlayerPotionReceiver`·`PlayerDropCollectionSource`가 그대로 맡는다. 장식 버섯은 `ForestMap.prefab`에서 29개를 지우고 `ForestMapSettings`(에셋·기본값)에서 규칙도 지웠다. 버섯 프리팹(`orange_mushrooms`)은 회복 버섯 그림으로 남긴다. 보스 맵 테마의 버섯 교체 규칙은 대상 소품이 없어 무해하다.
- **배치:** 이동 가능 영역 가장자리 1유닛 안쪽, Obstacle·MapBoundary에서 0.8유닛, 버섯끼리 2유닛 이상. 자리를 못 찾으면 1초 뒤 다시 시도한다.
- **시험:** EditMode `HealMushroomPlanTests` 8종, PlayMode `HealMushroomFieldTests` 6종(20개 배치·간격·기존 이미지, 닿으면 회복·재생성·최대 20, 자석 없음·영혼·만피 미소비, 일시정지 중 타이머 정지, 재시작 초기화, 막는 소품 회피·재시도)과 실제 Main 씬 `HealMushroomMainSceneTests`(연결·20개·장식 버섯 0).
- **참고:** `PossessionHealPlayModeTests.Main_RealBodyToBodyPossessionWithE_HealsFiveOnceThroughHitStopAndSelection`이 develop(`4972c727`)에서도 같은 값으로 실패한다(이번 변경과 무관한 기존 문제, 별도 확인 필요).
- **NOT_RUN:** Main 실제 플레이 육안(버섯 모양·밝기·획득 효과음 청취·20개 분포), 보스 맵·맵 변경 중 배치 확인, Windows 빌드.

### #417 #418 #423 상점 슬롯 연결 (2026-11-17, B 최호석)

- **수치 기준:** 메테오 피해(`Amount`)·얼리기 시간(`DurationSeconds`)은 상품 데이터가 기준이다. 실행기 Inspector 값은 사용할 때마다 상품 값으로 덮어써진다(메테오 개수·간격·반경은 실행기 값 유지).
- **환경 공격 지급 결과:** `ShopSlotWiring.TryGrantEnvironmentAttack`은 `EnvironmentGrantResult`(Granted/KindFull/SlotsFull/Invalid)를 돌려준다. 선택창은 KindFull(종류당 5개)과 SlotsFull(슬롯 6칸)을 다른 문구로 안내한다.
- **사용 소비 정책 차이(의도):** 메테오·얼리기는 화면에 대상이 없어도 발동하면 수량을 소비하고(범위 공격이라 "빗나가도 쓴 것"이며 보스 등장 직전 선사용 같은 전술 여지를 둔다), 환경 공격은 화면 안 대상이 없으면 거부되어 소비하지 않는다(대상 지정형이고 5개 제한 자원이라 낭비 방지). 팀이 한쪽으로 맞추기로 하면 `ShopMeteorEffect.Cast`/`PlayerEnvironmentAttack.Use`의 반환 조건만 바꾸면 된다.
- **연결은 인벤토리당 하나:** 같은 `ShopInventory`에는 `ShopSlotWiring`이 하나만 등록한다. 두 번째 연결은 등록하지 않고 대기하다가 첫 연결이 꺼지면 이어받는다(설치 경로가 겹쳐도 효과가 사라지지 않는다).

### #284 신규 스킬 7종 효과음 연결 (2026-11-16, C 정원엽)

- **범위:** #326에서 "음원 준비 / 기능 구현 후 연결"로 남긴 14개 음원(불굴의 의지·전장의 포효·정신 지배·망자의 발걸음·그림자 질주·가시 갑주·거석 폭주 × 발동·명중)을 각 스킬의 `ReportSound`에 연결했다. 피해량·쿨타임·지속·보상 규칙은 바꾸지 않았고 소리 알림만 추가했다.
- **발동 시점(실제 효과가 생길 때만, 빈 쿨타임·거부된 요청·적 시전자는 소리 없음):** 전장의 포효=버프가 걸릴 때 / 불굴의 의지=피해를 막았을 때(발동+명중·효과) / 정신 지배=1마리 이상 전환됐을 때(발동 1회, 효과음은 첫 아군 위치에서 1회) / 망자의 발걸음=1마리 이상 차단됐을 때(발동+효과 각 1회, 맵 전체 효과라 위치는 플레이어) / 그림자 질주=질주가 시작될 때 / 가시 갑주=갑주가 켜질 때 발동, 실제로 반사했을 때 명중·효과 / 거석 폭주=구르기 시작 때 발동, 접촉 피해가 들어갈 때 명중·효과(같은 적은 hit_interval 안에 다시 울리지 않음).
- **ID 불일치 수정:** 망자의 발걸음 음원이 `assassin.dead_mans_steps`였으나 스킬 ID는 `assassin.dead_footsteps`라 연결해도 소리가 나지 않는 구조였다. 음원 파일(`.wav`·`.meta` GUID 유지)과 `build_sfx.py`·`sfx_manifest.csv/json`·`preview.html`을 스킬 ID에 맞게 바꿨다. 음원 내용은 그대로다.
- **검사:** `SkillSoundCueTests`가 스킬 정의 20종 모두에 발동·명중 음원이 있는지 확인한다(이름 불일치 재발 방지). 각 스킬 시험에 소리 알림 시험을 하나씩 추가했다.
- **검증(Unity 6000.0.82f1, develop `2e6588a3` 기준):** 이번에 건드린 시험 묶음(7종 스킬 시험·`SkillSoundCueTests`·`AllSkillCatalogTests`) EditMode 108/108 통과. 새 시험 8개 모두 통과.
- **NOT_RUN:** 전체 EditMode·PlayMode 회귀, 실제 Main에서의 청취(발동음 구분·겹침·음량), 15분 최종 믹스, 동시 발동 시 12음성 상한 체감. 다음은 #284 목표의 "실제 청취로 구분·음량 확인"이며 이 항목이 끝나기 전에는 #284를 닫지 않는다.

### #284 효과음 PR #326 리뷰 반영 (2026-11-15, A 박채연)

- **보스 예고음 우선(정원엽 P2, 11-10 확정 규칙):** `SoulSfx.PlayPriority`를 추가했다. 12개 음성이 모두 차 있으면 표시용(UI·결과)·다른 우선 소리가 아닌 일반 전투음 중 가장 끝에 가까운 것을 끊고 재생한다. `SoulEnemySfx`의 `boss.warning`만 이 경로를 쓴다. 일반 소리는 여전히 꼬리를 끊지 않는다.
- **0초 패턴 실행음(정원엽 P2):** 실행음을 `Phase == Active` 관찰 대신 develop의 `BossPatternController.PatternActivated`(#372)에 연결했다. 실행 시간 0초인 방사형·충격파도 패턴마다 한 번 소리가 난다. 시험용으로 `SoulSfx.Accepted`(승인한 ID 알림, 게임 규칙은 구독하지 않음)를 추가했다.
- **예외 격리(최호석 P3):** `SoulSfx.Play`/`PlayPriority`와 `SoulEnemySfx`의 재생 처리를 try/catch로 감싸 효과음 예외가 적의 피해·사망 처리로 번지지 않게 했다.
- **UI·결과음 배수(박서현 제안 1):** `MenuCursor`·`ResultScreenView`의 `volume * 3f`를 `SoulSfx.LegacyVolumeToBankGain`(3) 상수로 뺐다. 뱅크 경로 최종 음량은 master 0.65 × volume × 3 ≈ volume × 1.95(폴백보다 약 +5.8dB)이며, 청취로 맞춘 임시값이고 측정 dB 근거는 없다. 최종 믹스는 AD-Q02에서 재조정한다.
- **효과음 오브젝트 배치 방침(박서현 ②로 확정, 2026-11-15):** 현재는 `SoulSfxBindings`가 Scene 로드 때 `SoulSfx`가 없으면 `SoulSfxRig`를 자동 생성한다. 이미 Scene에 `SoulSfx`가 있으면 만들지 않으므로, D가 권한 ②(`MainSceneBuilder`가 Main에 `SoulSfxRig` 배치·`ValidateMainScene` 검사 추가)를 병합 뒤 반영하면 Main은 배치본을 쓰고 자동 생성은 시험·확인용 Scene의 대체 경로로만 남는다. 공용 Scene은 A가 수정하지 않는다. **D가 이 PR 병합 뒤 반영한다(확정).**
- **크레딧:** 효과음 107종은 자체 절차적 합성(외부 샘플·다운로드·생성 모델 없음)이라 외부 라이선스 표기가 필요 없다고 판단해 크레딧(#339)에는 넣지 않는다. 팀이 제작자 표기를 원하면 별도로 추가한다.
- **신규 스킬 7종 음원 14개:** 연결 대상 목록은 `Audio/sfx_manifest.csv`의 "음원 준비 / 기능 구현 후 연결" 14행이다. develop에 7종 일부가 구현됐으므로 연결은 후속 작업으로 진행한다(이 PR 범위 밖 → 2026-11-16 위 "신규 스킬 7종 효과음 연결"에서 처리).
- **develop 병합:** `BossPatternController` 돌진 명중음은 develop의 `TakeDamage(amount, gameObject)` 공격자 전달을 유지하며 합쳤고, `CombatImpactFeedback.Clear`는 develop의 null 방어를 유지하고 제거된 자체 음성 정지 줄만 뺐다. 03은 양쪽 기록을 모두 살렸다.

### #298 가시 갑주 선행 수정 동기화 (2026-11-15)

- #381·#382와 같은 선행 피해 처리 코드를 포함하므로 투사체 수명 회귀와 완전 방어 false 계약을 이 브랜치에도 반영했다. 완전 방어 시 가시 갑주 반사가 발생하지 않는 검사를 유지한다.
- 최신 develop의 거석 폭주와 가시 갑주를 모두 보존했다. 골렘 후보 5종·기타 육체 4종·전체 17종이며 기존 프리팹 컴포넌트·후보를 지우지 않고 충돌을 해결했다.
- **검증(macOS, Unity 6000.0.82f1):** 전체 EditMode **1150/1150 PASS**. 전체 PlayMode 첫 실행은 **819/821 PASS·2 FAIL**이며 두 실패는 모두 `ProductionSkillLifecycleTests`의 `all[11]` 고정 인덱스가 카탈로그 증가 뒤 암살자 스킬을 가리켜 발생했다. 골렘 후보를 명시적으로 조회하도록 테스트만 보정한 뒤 **해당 클래스 27/27 PASS**(두 실패 포함). 나머지 PlayMode 테스트는 첫 전체 실행에서 통과했다. 최종 전체 PlayMode 재실행은 하지 않았다. 로그/XML: `/private/tmp/soulshift-comment-397-*`.
- 파괴된 공격자(Source의 Unity-null)는 기존 가시 갑주 구현에서 반사하지 않는다. Main 수동 플레이·보스 반사 밸런스·Windows 빌드는 NOT_RUN.


### #292 불굴의 의지 PR #382 리뷰 수정 (2026-11-15)

- 결정 근거는 PR #330과 현재 `01_GAME_SPEC.md` §16이다. #330은 이미 develop에 병합되어 이번 갱신에 포함된다. 매 피격마다 5%→20%, 쿨타임 없음, 공격자 null인 환경 피해도 방어 대상이며 영혼·무적·정지·게임 오버는 선행 거부한다.
- 선행 #381의 투사체 수명 회귀·완전 방어 반환값 수정과 최신 develop을 함께 병합했다. 완전 방어 통합 테스트도 false 계약으로 맞췄다.
- #379 그림자 질주·#380 거석 폭주·불굴의 의지를 모두 보존해 실제 카탈로그는 각 육체 4종·전체 16종이다. 프리팹의 기존 세 스킬 컴포넌트를 모두 유지하고 개수 검사를 갱신했다.
- **검증(macOS, Unity 6000.0.82f1):** 전체 EditMode **1132/1132 PASS**. 전체 PlayMode 첫 실행은 **809/811 PASS·2 FAIL**이며 두 실패는 모두 `ProductionSkillLifecycleTests`의 `all[11]` 고정 인덱스가 카탈로그 증가 뒤 암살자 스킬을 가리켜 발생했다. 골렘 후보를 명시적으로 조회하도록 테스트만 보정한 뒤 **해당 클래스 27/27 PASS**(두 실패 포함). 나머지 PlayMode 테스트는 첫 전체 실행에서 통과했다. 최종 전체 PlayMode 재실행은 하지 않았다. 로그/XML: `/private/tmp/soulshift-comment-382-*`.
- A·B 담당 확인은 #381 기록처럼 대기 중이다. Main 수동 플레이·환경 공격 체감 밸런스·Windows 빌드는 NOT_RUN.


### #363 피해 필터 PR #381 리뷰 수정 (2026-11-15)

- **타 담당 파일 수정:** C 스킬 연결을 위해 A 소유 `Player/PlayerStateController.cs`, B 소유 `Combat/`·`BossesIntegration/`·`EnemiesIntegration/`를 수정한다. A·B 담당의 최종 확인은 아직 받지 않았으며 이 기록은 승인을 대신하지 않는다.
- **투사체 수명 회귀:** 보스 방사형·일반 적 원거리 발사 시 공격자 GameObject를 지역 변수로 저장해 콜백에서 파괴된 발사 컴포넌트의 `gameObject`를 다시 읽지 않는다. 발사 컴포넌트만 파괴/발사 오브젝트 전체 파괴 후 실제 `EnemyProjectile2D.Step` 충돌을 각 발사 경로에서 검사한다(4건).
- **반환 계약:** `TakeDamage`는 실제 HP 피해를 적용한 경우에만 true다. 완전 방어는 HP를 보존하고 `DamageBlocked`를 1회 호출한 뒤 false를 반환하므로 기존 피해 횟수·피격 효과음 호출자의 의미를 보존한다. 투사체 충돌 어댑터는 플레이어 접촉 시 그대로 소모 처리한다.
- **환경 피해:** 공격자 null인 환경·바닥 피해도 거부 조건을 통과한 육체 피격이므로 필터의 방어 대상이다. 반사 가능한 공격자가 없다는 것과 방어 여부는 별개다. 무적·영혼·정지·게임 오버 거부는 필터 조회보다 먼저다.
- 같은 Order의 필터 순서를 유지하는 안정 정렬에 맞게 주석을 수정했다. `IsReflected`는 반사 출처 표시이며 실제 스킬 사용 경로는 #298 범위다.
- **검증(macOS, Unity 6000.0.82f1):** 최신 develop `57a03ae` 전체 PlayMode **790/790 PASS**, 수정 #381 전체 **EditMode 1124/1124·PlayMode 805/805 PASS**(실패·스킵 0). 이전의 157건 실패를 순서 의존으로 추정했던 기록은 이번 최신 develop 비교 결과로 대체한다. 새 회귀·필터 통합 검사 15/15도 통과했다.
- **변이 검증:** 두 투사체 콜백만 수정 전 코드로 되돌리면 발사 컴포넌트/오브젝트 파괴 테스트 4건이 모두 `MissingReferenceException`으로 실패한다. 검사 후 원복했다. 로그/XML은 `/private/tmp/soulshift-comment-*`에 보존했다.
- 최신 develop 병합으로 빙의 보호·피격 정지 및 기존 변경을 보존했다. Main 수동 플레이·Windows 빌드는 NOT_RUN.


## 팀 규칙 추가 확정 (2026-11-20, 박채연 사용자)

- 원문은 [01 §19](01_GAME_SPEC.md#19-2026-11-20-사용자-확정-규칙-보스-맵육체별-면역보스-신규-스킬), 요구사항은 명세서 v1.8 20장(AD-MP01~07·AD-BS01~06·AD-GP01~07), 새 TC는 TC-56~74, 담당 경계는 `TEAM_ROLES.md` §8이다. 상위 이슈는 #546, 문서 이슈는 #567, 구현 이슈는 #547~#566(수치 승인 #568, 대응표는 명세서 20.7)이다.
- 확정: 보스 맵 4종과 육체별 면역, 영혼 사냥꾼 30초 맵 변경, 최종 보스전 붕괴·영혼 시간 1.1배, 보스 HP 1,000/2,000/3,000·감찰관 이속 1.8·스킬 종료 후 2초·환경 공격 주기 3초(기존 보스 환경 공격, AD-Q34 확인), 경고 발동 순간 고정, 집행관 도약 착지(피해 20·반경 2), 사냥꾼 입력 반전(3초·영혼 포함), 쉴드 확장, 같은 계열 쿨타임 10%, HUD 배경 투명도 기본 30%, 맵별 잡몹 색, 회복 버섯(장식 버섯 제거·기존 이미지·획득 효과음), 시체 마지막 2초 깜빡임, 보스 등장 순서 재정리, 보스 스킬 효과음 연결은 B 담당(AD-Q35).
- **승인된 시험값(2026-11-20 박채연 승인, 플레이 후 조정):** 도약 시간, 입력 반전 범위·예고·재사용, 맵 전환 연출 시간·타이머 시작, 발판 크기·재생성 위치, 용암 형태·통로 폭·재진입 간격, 회복 버섯 획득 거리·소비 조건, 깜빡임 횟수·불투명도, 쿨타임 곱연산 중첩, 보스 대사, 맵별 잡몹 색(AD-Q24~Q33). 이 값은 실제 테스트 결과나 최종 밸런스가 아니다. 플레이테스트 후 조정 기록은 #568.
- **이전 기록의 해석:** 이전 문서·PR 기록의 보스 HP 900/1500, 감찰관 이속 1.9, 환경 공격 주기 4/5/3.5초, 이전 등장 순서(컷씬 → 적 도주 → 보스)는 당시 값이며 이력으로 남긴다. 그 PASS를 새 규칙의 PASS로 읽지 않는다. 현재 코드는 아직 이전 규칙대로 동작하며, 상점은 규칙(클릭 전용, AD-SH01)과 달리 마우스 올리기만으로 열린다(2026-11-20 박채연 확인, #559에서 수정).
- **이번 검증:** 문서만 변경했다. 코드·에셋·씬·프리팹은 바꾸지 않았고 Unity 테스트·Main 플레이·Windows 빌드는 `NOT_RUN`이다.

### 새 규칙 구현 후 확인할 사항 (2026-11-20)

- [ ] TC-56: 4개 맵에서 육체 4종·영혼 면역 표대로 효과를 받고, 맵 변경·재시작 후 이전 효과가 남지 않는다.
- [ ] TC-57~60: 용암(약 30%·즉시 10 + 1초 10), 발판(20개·가속 2배 5초·암살자·영혼 무반응), 공포 묘지(30% 감소·기사·영혼 면역), 마력 유적(3초·5개·1초 예고·피해 20).
- [ ] TC-61~62: 사냥꾼 30초 맵 변경(직전 맵 제외·전환 중 정지), 최종 보스전 붕괴·영혼 시간 1.1배(영혼 약 54.5초).
- [ ] TC-63~67: 보스 HP·이속·스킬 간격·환경 공격 3초, 경고 발동 순간 고정, 도약 착지, 입력 반전, 보스 등장 순서.
- [ ] TC-68~71: 쉴드 확장, 같은 계열 쿨타임 10%, HUD 배경 투명도, 상점 클릭 전용(마우스 올리기만으로 열리지 않음).
- [ ] TC-72~74: 맵별 잡몹 색, 회복 버섯(장식 버섯 없음·20개·30초 재생성·획득 효과음), 시체 마지막 2초 깜빡임.

## 팀 규칙 추가 확정 (2026-11-15, 박채연 사용자)

- 원문은 [01 §18](01_GAME_SPEC.md#18-2026-11-15-사용자-확정-규칙-인게임-상점보스-상자빙의-스택선택-취소서리-지대), 요구사항은 명세서 v1.7 19장(AD-SH01~08·AD-CH01~05·AD-PS01~03·AD-SK01~02·AD-FZ01~02), 새 TC는 TC-40~55, 담당 경계는 `TEAM_ROLES.md` §7이다. 문서 이슈는 #412, 구현 이슈는 #413~#432(상위 목록 #280, 대응표는 명세서 19.7)이다.
- 확정: 타이틀 상점 삭제와 인게임 상점, 중간 보스 보물상자(처치 즉시 보상 폐지), 육체별 빙의 스택, 만렙 코인 100 → 10과 일반 선택창 취소 버튼·Esc, 플레이어 서리 지대 1개 고정·반경 2.5→4. 부활권 가격 1,000코인.
- 시험값(첫 플레이테스트용, 실제 테스트 결과 아님): 부활권을 제외한 상품 가격 50/70/100/120/160/200, 효과 수치(체력 +30·순간이동 4유닛·쉴드 5초·메테오 8개/0.12초/지름 1/반경 2/피해 40·얼리기 5초·최대 HP +10×5), 상자 보상(100·30, 500·50), 스택 임계·5%, 코인 10. 플레이 후 재합의한다(AD-Q22).
- **이전 기록의 해석:** 아래 #160·#229·#243·#286·#289·#221 등 이전 PR의 기록에 있는 타이틀 SHOP, 처치 즉시 보상(코인 50·HP 30 / 100·50), 코인 100, 서리 지대 1→3개·반경 1.5→2.1, 선택 화면 Esc 일시정지 억제는 당시 값이며 이력으로 남긴다. 그 PASS를 새 규칙의 PASS로 읽지 않는다. 현재 코드는 아직 이전 규칙대로 동작한다.
- 2026-11-15 추가 확정: 상점은 버튼으로만 열기(단축키 없음), 슬롯 6칸이 찬 상태의 새 종류 구매는 거부·코인 불차감, 체력 포션만 영혼 상태 사용 불가, 영혼 상태에서도 상자 개봉 가능, 상자만 있으면 자발 이탈 대신 개봉.
- 추가 확정(2차, 01 §18.6): 상점은 플레이 진행 중에만 열기, 새 종류는 가장 앞 빈 슬롯, 순간이동 적 통과·쉴드 재사용 불가·메테오/얼리기 잡몹 포함, 부활 후 선택창 없음, 보스 상자 유지·코인 개당 10코인·물약 소멸 없음·선택창 닫기, 환경 공격 종류당 5개, 스택 HP 반올림·공격력 소수·최대 HP 합산·HUD 현재/50, 서리 지대 적 없어도 시전.
- 추가 확정(3차, 01 §18.6): 상점 버튼 HUD 코인 표시 옆, 상자 개봉 거리 2유닛(동거리 빙의 우선), 임계 스택 빙의는 보너스 반영 최대 HP로 초기화, 순간이동 착지 적 겹침 시 직전 지점, 메테오 본체 표시용, 얼리기·서리 둔화 둘 다 표시, 부활 복귀 기존 빙의 연출 재사용, 서리 반경 레벨마다 일정 증가.
- 추가 확정(4차, 01 §18.6): 50스택 스킨·이펙트·사운드 모두 신규, 상점 핵심 연출 신규·나머지 기존 재사용, 순간이동 벽=정적 충돌체·방향=표시 8방향, 눈송이 1개 아이콘·진한 냉기 고리, 가격·수치는 첫 플레이테스트 후 조정·03 기록.
- **미정:** 2026-11-15 추가 기획의 AD-Q13~23은 모두 결정했다. 구현 중 새로 생기는 세부는 임의로 확정하지 않고 Inspector·정책 함수로 분리해 이 문서에 기록한다.
- **이번 검증:** 문서만 변경했다. 링크·요구사항 ID·수치의 문서 간 일치와 `git diff --check`를 확인했다(PR 본문 참고). 코드·에셋·씬·프리팹은 바꾸지 않았고 Unity 테스트·Main 플레이·Windows 빌드는 `NOT_RUN`이다.

### 새 규칙 구현 후 확인할 사항 (2026-11-15)

- [ ] TC-40: 타이틀에 SHOP이 없고, PLAY 중 상점 열기/닫기·정지·보스 등장 연출 중 열기 금지·보스 전투 중 열기가 맞다.
- [ ] TC-41~46: 슬롯 1~6 자동 배치·종류당 5개, 체력 포션·순간이동·쉴드·메테오·얼리기·최대 체력·부활권 동작, 코인 부족·새 판 초기화.
- [ ] TC-47~49: 1·2차 보스만 상자 생성·즉시 지급 없음·개봉 때 드롭 1회·환경 공격 선택/사용·슬롯 없을 때 보류·시체와 상자 중 가까운 대상 우선.
- [ ] TC-50~52: 빙의 스택 집계(부활권 제외)·10단위 보너스·50스택 스킨·HUD.
- [ ] TC-53~54: 만렙 코인 10·코인만 있는 화면은 취소 불가, 일반 선택창 취소/Esc와 교체 화면 취소의 구분.
- [ ] TC-55: 플레이어 서리 지대 1개 고정·반경 2.5/4·적 마법사 기존 규칙·눈송이/냉기 고리/얼리기 파란 필터.
- [x] 이슈 #370(AD-U01)의 '선택 화면 Esc는 교체 취소로만' 문구를 AD-SK02에 맞게 2026-11-15에 갱신했다(일반 선택창 Esc = 이번 선택 포기, 교체 화면 Esc = 새 스킬만 포기). 구현은 #428·#370 작업자가 공유한다.

## 팀 규칙 추가 확정 (2026-11-12, 박채연 사용자)

- 원문은 [01 §17](01_GAME_SPEC.md#17-2026-11-12-사용자-확정-규칙-차주-목표), 요구사항은 명세서 18.8(AD-P01·AD-B07~09·AD-U01~02·AD-A03·AD-G01)이다. 아래 11-10 기록 중 "보스전 동안 생성·붕괴·영혼 60초 정지"는 이 결정으로 대체한다.
- 보스: 등장 연출(컷씬·필드 확장) 동안만 생성·붕괴·영혼 60초를 정지하고, 필드 확장 종료 후 보스전 중에도 재개한다. 화면 밖 적은 필드 확장 종료 시 복귀한다. 120초는 중간 보스만. `BossArrivalSequence` Main 적용은 이번 주(D).
- 빙의 연출 약 1~1.2초·영혼 이동·이펙트 확대·흔들림/플래시·효과음·0.08초 히트스톱(A, 정지 규칙은 D와 협의). 보스 패턴 보스당 4개·총 12개(B, 수치는 Inspector 임시값), 사냥꾼 영혼 흡수는 영혼도 끌어당김(피해 없음).
- 키보드 선택(화살표·WASD+마우스, Enter/Space 확정, 열린 뒤 약 0.3초 입력 무시, 교체 화면 Esc 취소), UI 4개 화면, 스킬 사운드 확장, 담당별 조정 후 팀 플레이테스트로 밸런스 확정.
- **후속 확인:** 보스 처치 시간 60~90초 시험 기준을 새 조건(보스전 중 생성·붕괴 진행)에서 다시 측정한다. 이번 변경은 문서뿐이며 Unity 테스트·Main 플레이는 `NOT_RUN`이다.

## 팀 규칙 추가 확정 (2026-11-10, 박채연 사용자)

- 최신 결정 원문은 [01 §12·§16](01_GAME_SPEC.md#16-2026-11-10-사용자-확정-규칙과-적용-기준)에 모았다. 신규7종의 발동/지속/대상/수치·레벨 균등 성장, 일반 적 기본 공격만, 기존12종 시험안 채택을 반영했다. 회복 장막 기존 결정은 유지한다.
- 변경 목표: 영혼 공격20/사거리5/간격1초, 잡몹 물약 확률10%/HP5/최대HP소비안함, 보스 기본 공격 사거리5/5.5/7. 기존 보스 보상·빙의2유닛·육체/적/스폰/시야 값은 유지하고 플레이 후 조정한다.
- BGM 구간 유지·선택 중 재생·ESC정지·결과 페이드 정책과 타이틀 크레딧 버튼(#322)을 채택했다. 효과음은 현재 연결 목록·음량으로 시작하고, 겹칠 때 보스 공격 예고음을 우선한다. 빠진/잘 들리지 않는 효과음은 플레이 후 보완한다. 화면 연출 세부는 현재 설정으로 플레이 후 조정한다.
- 영혼 60초는 컷씬(등장 연출·필드 확장) 동안만 멈추고, 필드 확장 종료 후 남은 시간부터 재개한다(2026-11-12 개정). 적 추적과 스킬 상실 표시는 현재 구현을 유지하며, 추적은 장애물에 걸리거나 뭉침이 확인될 때 조정한다. PR 승인은 COLLABORATION §8(작성자 외 1명 승인)을 유지한다.
- 아래 과거 '제안·팀 합의 대기'·'물약20%'·'영혼10/사거리4' 기록은 당시 상태다. 이번에 확정한 범위는 위 규칙으로 대체하고, 과거 PASS를 새 수치/기능의 PASS로 해석하지 않는다.
- **A 후속:** 영혼 공격 데이터20/5 적용, C와 불굴/가시갑주 피해 필터·공격자 정보, 정신지배 잡몹 행동, 질주/구르기 이동·충돌 연동. **B 후속:** 보스 기본 공격 사거리·연출/판정 검증, 정신지배 적 타깃, 망자의 발걸음 전역 배회·보스 적용·공격중단. **C 후속:** 신규7종 데이터/효과·기존12종 시험안 검증·물약10%·포효의 공격 스킬 배율. **D 후속:** Main 보스 연출/HUD/크레딧 연결·60FPS/30분 측정. 상대 시스템은 각 담당이 연동한다.
- 남은 구현 세부(구르기 밀쳐내기 강도, 동률 시체 선택 등)는 새 사용자 결정으로 포장하지 않는다. 검토 가능한 Inspector/정책으로 격리하며 필요 시 해당 구현 작업에서 확인한다.
- **이번 검증:** 문서 diff·변경 범위·충돌 문구를 검토했다. 런타임/Scene/Prefab은 변경하지 않았으며 신규 규칙 Unity테스트·Main플레이·성능측정·Windows빌드는 `NOT_RUN`이다. 별도 에셋 연결 작업의 결과는 해당 작업/PR로 구분한다.

### 새 규칙 구현 후 확인할 사항

- [ ] 불굴5~20%·쿨타임없음, 포효20초/5초·기본공격/공격스킬+10~30%가 실제 피해와 일치한다.
- [ ] 정신지배가 화면 안 잡몹의10~100%를 올림해20초마다5초간 전환하고 복귀·쌍방타깃·보스타깃유지·사망드롭을 처리한다.
- [ ] 망자의발걸음이 맵 전체 적/보스에 물음표·배회·새공격중단3초를 적용하고 기존 투사체는 유지한다. 발동간격20→15초와 복구를 확인한다.
- [ ] 질주15초/3초·속도+30~60%·피해수신·겹친적이탈후충돌복구, 가시갑주15초/5초·감소20~40%·반사30~100%·전부방어시미반사를 확인한다.
- [ ] 구르기30초/3초·속도1.5~3배·접촉10~30/0.5초·밀쳐내기·벽·기절중시간진행과 복구를 확인한다.
- [ ] 영혼20/5/1초·물약10%/HP5·보스기본사거리5/5.5/7과 외형/피해판정 일치를 확인한다.
- [ ] 타이틀크레딧·BGM정책 및 제출PC60FPS목표/30분반복플레이의 실제 결과와 사양을 기록한다.

## 보스전 정식 규칙 결정 (2026-11-10, #329)

- 박채연 사용자 결정: 별도 옵션을 늘리지 않고 기존 보스 연출·전투 정지 구현을 정식 규칙으로 정리한다. 중간 보스는 필드 확장 종료 후 120초 제한·만료 시 게임 오버, 최종 보스는 시간 제한 없음이다. DEC-01·FR-B04/B05와 TC-29~31의 현재 기준은 이 결정과 01 §12다.
- 등장 연출(컷씬·필드 확장) 동안 런 시간·이동·공격·일반 적/잡몹 생성·붕괴·영혼 60초 제한을 정지하고, 필드 확장이 끝나면 모두 재개한다. 보스전 중에도 생성·붕괴·영혼 시간이 흐른다(2026-11-12 개정). 화면 밖 적은 필드 확장 종료 후 다시 추적한다. ESC·능력 선택 중에는 보스 제한 시간도 정지한다. 통상 전투에서 같은 프레임의 처치가 먼저 확정되면 타임아웃보다 우선한다.
- AD-Q05/Q06 중 적용 대상·타이머 시작·스폰/붕괴/영혼 정지 정책을 확정했다. 컷씬 길이·이펙트는 기존 Inspector 설정으로 유지하고, 새로운 스킵 기능이나 연출 변경은 추가하지 않는다. 과거 기록의 '시간 제한 없음·스폰 지속' 및 '합의 전 Main 배치 금지'는 당시 이력이며 현재 규칙의 근거로 사용하지 않는다.
- **구현 후속(D — 박서현):** #318의 삭제된 `countdown` 필드에 대한 `BossArrivalTestScene` 생성기 연결을 수정하고, 최종 보스 무제한·HUD 단일 표시를 통합한다. `MainSceneBuilder.ValidateMainScene`의 배치 금지와 `MainScene_HasOneBossHudAndOneThemeControllerAndNoArrivalSequence`의 금지 기대를 새 기준으로 바꾼 뒤 Main에 연출을 연결한다. 기존 #328 체력바·맵 테마와 참조를 보존한다. 구현 상태(2026-11-13): #318(최종 보스 무제한·HUD 한 곳 표시)은 develop에 병합됐고, Main 연결·금지 검사 교체는 #335 병합 대기다. #335는 아직 11/10 규칙대로 보스전 동안 생성·붕괴를 정지하므로 11/12 개정(필드 확장 종료 후 재개)에 맞게 고친 뒤 병합해야 한다. 병합 전까지 develop의 Main에는 연출이 없어 정식 규칙 적용 완료가 아니다.
- **검증:** 이번 변경은 문서 5개 정합화다. 런타임·Scene·Prefab·게임 수치는 변경하지 않는다. 문서 diff·남은 현재형 충돌 문구를 검토하며 Unity 재실행·Main 플레이·Windows 빌드는 `NOT_RUN`이다. 기존 테스트 PASS는 당시 코드의 결과이며 새 규칙의 Main 검증으로 대체하지 않는다.

### Main 연결 후 직접 확인

- [ ] 5·10·15분에 연출을 시작하고 필드 확장 중 런 시간·영혼 시간·이동·공격이 멈춘다.
- [ ] 중간 보스 전투 시작 시 HUD 한 곳에서 120초가 줄고, 만료 시 영혼 무적과 무관하게 게임 오버가 한 번 발생한다.
- [ ] 최종 보스는 제한 시간 표시·타임아웃 없이 전투를 계속한다.
- [ ] 등장 연출(컷씬·필드 확장) 동안 스폰·붕괴·영혼 타이머가 멈추고, 필드 확장이 끝나면 보스전 중에도 스폰·붕괴가 재개되고 화면 밖 대기 적이 다시 추적하며 영혼 타이머는 남은 시간부터 재개한다(2026-11-12 개정).
- [ ] ESC·선택창 중에는 보스 시간이 줄지 않고, 같은 프레임 처치·만료가 겹치면 처치가 먼저 확정된 경우 성공한다.
- [ ] 컷씬·전투 중 게임 오버/재시작 후 입력 잠금·스폰 정지·붕괴 정지·보스 UI가 남지 않는다.

### 전체 PlayMode 실패 2건: 보스 테스트 간 오염 정리 (2026-11-10)
- **증상:** `BossPreviewPlayModeTests.Scene_HasCameraLightAndControllerWithAllBossReferences`, `BossRewardPlayModeTests.Bootstrap_CreatesOneGranterPerDirector_NoDuplicates`가 전체 실행에서만 실패했다(Granter 4개). 관련 PR #307·#323·#324.
- **기준선(Windows, Unity 6000.0.82f1, develop `0a52258`):** 전체 PlayMode 699개 중 697 통과·2 실패(위 2건), 종료 코드 2. 즉 PR 변경이 아니라 develop에 이미 있던 문제다. 같은 2건은 `SoulShift.Bosses.PlayModeTests` 어셈블리만(242개) 돌려도 재현된다.
- **원인(재현 근거):** `BossRewardGranter.Bootstrap`이 `sceneLoaded`마다 `EnsureForScene`을 불러 BossDirector가 있는 씬에서 Granter를 활성 씬에 하나씩 만든다. `BossArrivalSequencePlayModeTests` 3개가 각각 `BossArrivalTest` 씬을 로드해 Granter 3개를 만들었고, 정리(UnloadScene)는 씬만 닫아 활성 씬에 생긴 Granter를 지우지 않았다. `EnsureForScene`에 임시로 넣은 생성 로그로 확인: Arrival 씬 로드 3번에 Granter 생성 3번(existing 0·1·2), 그다음이 BossReward 테스트의 director(existing 3). 이 3개가 남은 채 Preview(Granter 3개 발견)와 Reward(자기 것 포함 4개)가 실패했다. 운영 코드는 의도대로 동작한다.
- **수정:** `BossArrivalSequencePlayModeTests`의 `[UnityTearDown]`에서 씬을 닫은 뒤 남은 `BossRewardGranter`를 지운다(테스트 파일 1개, 7줄). 두 실패 테스트의 검사는 그대로다.
- **검증:** 수정 후 전체 PlayMode 699/699 통과(2회 실행, 실패·스킵 0, 종료 코드 0), 전체 EditMode 1053/1053 통과(종료 코드 0). 변이 확인: 수정을 되돌리고 Bosses 어셈블리만 돌리면 같은 2건이 다시 실패(240/242).
- NOT_RUN: macOS 환경 실행, 다른 PR 브랜치에 합쳐진 상태의 전체 실행.

### #284 기본 공격 경량 음색 v4 (2026-11-10)

- 기본 공격 5종을 전용 합성으로 교체했다: 기사 공기 베기 0.14초, 마법 팝 0.17초, 표창 스침 0.10초, 골렘 자갈 타격 0.16초, 영혼 공기 스침 0.17초. 일반 스킬 악기의 공명·저음·잔향을 재사용하지 않고 짧고 가벼운 어택으로 제작했다. RMS 목표 0.055, Peak≤0.30. 나머지 102종의 원본은 v3 그대로다.
- `CombatImpactFeedback`는 플레이어가 가한 피해의 공통 명중 강조음을 50%, 처치 강조음을 30%로 낮춰 기본 공격을 덮는 문제를 줄였다. 공격 피해·타이밍·이벤트는 바꾸지 않았다. 미리듣기는 기본으로 `attack.` 5종만 표시하며 검색어를 지우면 전체가 표시된다. 기존 5개 ID/참조 및 자체 제작 출처를 유지한다. 적이 같은 공격 음원을 재사용하는 경우에도 새 음색이 적용된다.
- 확인: 107종 생성 시 Peak·finite·고음 에너지 검사 PASS, 기본 공격 5종 Peak 모두 약 -10.46dBFS(0.30), Unity 컴파일 오류 0, 실제 음원 및 재생 제한·정지/재시작 PlayMode **4/4 PASS**. 최종 음색의 사용자 청취 승인은 별도다.

### #284 음색 수정 v3와 기존 BGM 확인 (2026-11-10 사용자 피드백)

- 사용자는 둔탁한 소리가 아닌 경쾌한 소리를 원했다. `light-crisp-v3`로 107종을 재생성하고 기존 9개 WAV도 같은 버전으로 갱신했다. 어택·꼬리를 짧게 하고 맑은 배음·UI 플럭/차임·획득/확인의 상승 음형을 살렸다. 종전 2.8kHz 재생 필터는 6kHz로, 파일의 4kHz 초과 에너지 제한은 1%→15%로 바꿨다. Peak≤0.42·무손실 PCM·동시 재생 제한은 유지한다. 출처·해시·미리듣기·Inspector 설명도 갱신했다. 아래 최초 버전 검증 기록과 구분한다.
- BGM은 미구현이 아니라 **PR #316 (`codex/283-scene-bgm`)에 별도로 구현되어 병합 대기**였다. 현재 효과음 브랜치는 develop에서 분기해 그 변경이 없다. 현재 Main의 빈 4슬롯만 보고 음악 작업이 없다고 판단한 것은 정정한다. 새 BGM을 제작하거나 대체 연결을 추가하지 않았고 기존 BGM PR은 유지했다.
- v3 확인: 107종 생성 시 finite·Peak·고음 에너지 검사 PASS, Unity 컴파일 오류 0, 실제 음원·재생 제한·정지/재시작 효과음 전용 PlayMode **4/4 PASS**. 음색·필터 변경에 맞춘 검사이며 이전 전체 회귀 결과를 새 음색의 청취 승인으로 표시하지 않는다.

### #284 전체 효과음 교체·추가 (2026-11-10, A 박채연)

- 기존 UI 이동·확인·취소, 게임 오버·클리어, 코인·물약, 스킬 상실 2종을 포함해 **107종**의 원본 WAV를 제작했다. 기존 9개 파일의 경로·GUID는 유지하고 내용을 교체했다. 전체 용도·출처·SHA-256·음량은 `Assets/_Project/Audio/sfx_manifest.csv/json`, 설명과 청취 방법은 같은 폴더의 `README_SFX.md`, 미리듣기는 `preview.html`에 있다.
- **출처:** SOUL SHIFT 자체 제작. 박채연 요청으로 Codex가 `Tools/Audio/build_sfx.py`에서 절차적으로 합성했다. 외부 샘플·녹음·다운로드 음원·생성 모델은 사용하지 않았다. 전체 원본 약 6.5 MiB, Mono PCM16/44.1kHz. 부드러운 어택·저음 공명·대역 제한 질감을 사용하고 Peak≤0.42, 4kHz 초과 에너지<1%를 파일별 검사한다. Unity 압축에서 피크가 증가한 것을 발견해 PCM/Decompress On Load로 가져오도록 고쳤다.
- 현재 구현에 대응하는 93종을 연결했다. 신규 7종(불굴의 의지·전장의 포효·정신 지배·망자의 발걸음·그림자 질주·가시 갑주·거석 폭주)의 발동/명중 14종은 **음원만 준비**, 기능 구현 후 연결한다. 이 작업은 새 스킬의 게임 규칙을 구현하지 않는다. 보스 컷씬·필드·제한시간은 해당 컴포넌트가 있는 씬에서만 소리를 낸다.
- 전용 `Player/Resources/SoulSfxRig.prefab`과 `Audio/Resources/SoulSfxSettings.asset`. 공용 Scene·Player·적·보스 Prefab은 수정하지 않았다. A의 상태/빙의, B의 공격·피해·보스 이벤트, C의 스킬·인벤토리·드롭, D의 GameFlow/UI/맵 표시 상태를 읽고 소리만 재생한다. 스킬에는 `ReportSound` 알림, 투사체에는 선택적인 성공 명중 콜백을 추가했다. 타격감의 종전 실시간 합성음은 제거했다.
- 임시 청취 설정: 최대 12개 고정 AudioSource, 같은 ID 최소 간격 0.14초, 빈 소스가 없으면 생략(재생 중 꼬리 강제 절단 없음), master 0.65, 저역 통과 2.8kHz. 화면 밖 적 소리 생략, 겹칠 때 음량 감소. 정지·결과·타이틀·새 런 정리와 정지 중 UI/선택 확정 소리 분리. 숲 환경음은 작게 재생하고 정지·결과에서 중단한다. 수치는 전용 설정 Inspector에서 조정하고 다음 Play에 적용한다.
- **PASS:** Unity 6000.0.82f1 컴파일 오류 0. 효과음 전용 PlayMode **4/4**(실제 107클립 import/finite/비무음/끝점/Peak, 풀 제한·중복 억제·꼬리 보존, 실제 Pause/Resume/새 런/비활성, 비정상 gain). 전체 EditMode **1053/1053**. 파일 해시·전체 리터럴 재생 ID 검사 PASS.
- **전체 PlayMode:** **703개 중 701 PASS / 2 FAIL**(실패 0으로 표시하지 않음). `BossPreviewPlayModeTests.Scene_HasCameraLightAndControllerWithAllBossReferences`에서 보상 컴포넌트가 없어야 하는데 3개 검출, `BossRewardPlayModeTests.Bootstrap_CreatesOneGranterPerDirector_NoDuplicates`에서 기대 1개/실제 4개다. 이 실행만으로 기존 오류인지 원인은 확정하지 않았으며 B 영역을 임의 수정하지 않았다. 효과음·스킬·드롭·타격감 관련 검사는 통과했다. 결과 JSON은 로컬 `output/sfx_checks/`에 보관했다.
- **Main 실제 실행:** 프레임 1429→32105로 진행, 효과음 뱅크 1개·AudioListener 1개·적 소리 관찰자 15개, 재생 승인 593회·중복/상한으로 생략 205회. 영혼 시간 만료 후 GAME_OVER에서 전투음 활성 0개 확인. 확인 후 Play 종료. 직접 소리를 듣고 최종 음색을 승인한 검증과는 구분한다.
- **NOT_RUN:** 사람의 전체 107종 청취 승인, 15분 최종 믹스·성능, Windows 빌드 청취. #284는 리뷰·병합 전이므로 닫지 않았다. BGM은 범위 밖이다.

### #293 전장의 포효 구현 (AD-S04, 2026-11-14 개정)

- 규칙은 01 §16 그대로다: 발동 간격 20초 → 15초, 지속 5초, 기본 공격·공격 스킬 피해 +10% → +30%(레벨 균등), 끝나면 원복. 이전 보수안(15→12초/4→6초/+20→+50%, 기본 공격만)은 폐기했다. 버프 1개·재발동 시 갱신(중첩·영구 누적 없음), 영혼 상태는 발동·유지하되 배율 1.
- 기본 공격: C `KnightBattleRoarSkill` → `AutoSkillSource.TrySetOwnerAttackMultiplier` → C `PlayerAutoSkillSource`(B `IPlayerAttackModifier` 구현)로 전달하고 B `PlayerAutoAttackController`가 공격마다 곱한다. B·A 코드 변경 없음.
- 공격 스킬: 공통 `AutoSkillBehaviour.TryRead("damage")`가 `AutoSkillSource.OwnerSkillDamageMultiplier`를 곱한다(`PlayerAutoSkillSource`는 `AttackMultiplier`, 기본·적 시전자는 1). 발동 시점의 배율을 쓰며 개별 스킬 코드는 바꾸지 않았다.
- 적이 기사 공용 프리팹을 재사용하므로 `PlayerAutomaticSkills/PlayerOnlySkills`에만 배치했다. 기사 후보·전체 카탈로그는 4종이 된다. 이전 PR #331은 닫혔고, 최신 develop에서 새로 올린 PR이다. 연출은 #337에서 등록한 `Knight_BattleCry_v1`(포효 이미지)·아이콘을 연결했다.
- 검증(Unity 6000.0.82f1, 최신 develop 기준): 전체 EditMode 1096개 중 1095개 통과 후 실패 1건(적 시전자 기대값 오류, 테스트 수정)을 고쳐 `KnightBattleRoarTests` 14/14 재통과, `SoulShift.SkillsIntegration.Tests` PlayMode 170/170 PASS. 신규 공격 스킬 배율 테스트 포함. 전체 PlayMode·Main 실제 플레이·육안·Windows 빌드는 NOT_RUN. #296 PR과 후보 수(14→15종)·프리팹이 겹치므로 먼저 병합되는 쪽 기준으로 나머지를 갱신해야 한다.

### #293 기본 공격 배율 연결 지점 (AD-S04, 2026-11-09)

- **제안, 팀 합의 대기.** B 연결 지점만 구현했다. 스킬 본체·데이터·수치는 C 몫이라 만들지 않았다.
- 인터페이스: `SoulShift.Combat.IPlayerAttackModifier { float AttackMultiplier { get; } }` (`Assets/_Project/Scripts/Combat/IPlayerAttackModifier.cs`). 순수 규칙은 `PlayerAttackModifierRules.Resolve/Apply`다.
- C가 구현할 계약: Player 오브젝트에 이 인터페이스를 구현한 컴포넌트를 붙인다. 1이면 변화 없음, 0 이하·NaN·무한대는 1로 처리된다. 값은 공격마다 읽으므로 바꾸면 다음 공격부터 반영된다(영구 누적 금지·종료/상실/초기화 때 1로 복귀는 C 책임). 컴포넌트를 런타임에 붙이거나 뗀 직후에는 `PlayerAutoAttackController.RefreshAttackModifier()`를 부르면 즉시 다시 찾는다(육체 전환·컴포넌트 활성화 때는 자동).
- 적용 범위: `PlayerAutoAttackController`의 기본 공격 피해 생성 지점(근접 Slash, 범위 Heavy, 투사체, 표창, 발사기 없는 씬의 찌르기 폴백)이 모두 `ResolveAttackDamage` 한 곳을 지난다. **스킬 피해에는 적용하지 않는다**(스킬에 적용할지는 C 내부 규칙).
- 임시값(TBD): 표창은 `Min(육체 피해, 영혼 상한)`을 먼저 구한 뒤 배율을 곱한다(상한 안에서 배율이 무력화되지 않게). 크리티컬·반올림 규칙은 기존 코드에 없다.
- 영역: A 소유 파일·Skills·UI·Main.unity·ProjectSettings는 수정하지 않았다.
- 테스트 결과는 PR 본문과 `_coord/status_attack-worker.md`에 기록한다. 실제 Play 육안 확인은 `NOT_RUN`.

## 보스 등장 연출 리뷰 반영 (#309, 2026-11-09)

- 컷씬 동안 A의 `PlayerStateController.IsSoulTimerSuspended`로 영혼 제한 시간을 정지하고 종료·중단·비활성화 때 이전 값을 복구한다. 이동·공격·타이머를 복구한 뒤 보스전을 시작한다.
- 최신 develop의 표창 발사 오버로드를 유지하고 공통 private `Launch(..., Sprite)`에서 공격 정지를 검사한다.
- B(최호석) 변경 범위: `BossDirector` 생성 콜백, `BossEntrance.HoldCombatWhile`, `PlayerAutoAttackController` 및 `PlayerProjectileLauncher`의 공격 정지 검사. D(박서현) 파일 변경: `RunClock`, `SpawnDirector`, `BossMapThemeController`, `BossFieldSparkles`; 연출 컴포넌트가 없는 Main은 기존 규칙을 사용한다.
- #307 환경 공격은 아직 미병합이다. 해당 head `1b02ecf` 정적 확인상 `BossSpawned`에서 즉시 시작하며 `BossEntrance.IsPlaying`을 기다리지 않는다. 이 PR의 `BossSpawned`는 도주 종료·포탈 시작 시점이라, #307을 통합할 때 B가 `BossEntrance.IsPlaying` 종료까지 환경 공격 타이머·피해를 보류해야 한다(필드 확장 보류도 이 값에 포함). 통합 실행은 `NOT_RUN`; Main 배치 전 확인 항목이다.
- 당시 #309 구현은 컷씬 종료 뒤 영혼 타이머를 재개하고, 체력바를 `BossSpawned`(포탈 시작)부터 보였다. 2026-11-10 결정으로 영혼 타이머를 보스전 종료까지 정지하기로 했다가, 2026-11-12에 연출 동안만 정지하고 필드 확장 종료 후 재개하도록 개정했다. 체력바는 컷씬 종료 후 전투 시작과 함께 표시한다. 정상 진행에서는 보스가 겹치지 않으므로 우선순위 규칙은 두지 않는다. Main 연결은 #318 및 D 후속으로 추적한다.
- 최종 코드 검증(2026-11-09, Unity 6000.0.82f1): `BossArrivalSequencePlayModeTests` 3/3 + 기존 `BossMapThemePlayModeTests` 1/1, `BossMapThemeTests` EditMode 10/10 통과. 영혼 시간 정지·재개·기존 정지값 복구, 표창 발사 정지, 필드 확장 후 복구·처치·시간 만료를 확인했다. 실제 Unity 참조를 쓴 런타임/보스 테스트 별도 C# 컴파일도 통과했다.
- 검증은 최종 Assets를 동기화한 별도 복사본에서 수행했다. 첫 씬 로드의 180초 제한 초과 이후 캐시를 준비하고 재실행한 결과다. 테스트 복사본에만 백그라운드 실행을 켰다. 불씨의 실제 화면 수동 확인·Main 배치 후 플레이·#307 통합·Windows 빌드는 `NOT_RUN`.

구현 완료 여부와 기획 미정 항목을 한곳에서 관리한다. 게임 규칙은 [01_GAME_SPEC.md](01_GAME_SPEC.md)를 따른다.

### 보스전 제한 시간 표시와 최종 보스 제한 없음 (#315, 2026-11-08)

- **동작:** 보스 등장 연출이나 전투가 진행 중이면 HUD 상단의 "다음 보스 m:ss" 자리에 중간 보스는 "제한 시간 m:ss"(120초에서 줄어듦, 30초 이하 경고색)를, 최종 보스와 등장 연출 중에는 빈 칸을 보여 준다. 전투가 끝나거나 런이 초기화되면 "다음 보스"로 돌아온다. `BossArrivalSequence`가 없는 Scene(Main 등)은 기존 표시 그대로다.
- **최종 보스:** `BossDefinition.IsFinal` 보스는 제한 시간이 없다. 카운트다운이 흐르지 않고 타임아웃 게임 오버도 일어나지 않는다. 이를 위해 타 담당 파일 `BossArrivalSequence`(`IsEncounterActive`·`HasTimeLimit` 추가, 최종 보스는 타이머 건너뜀)와 `BossDirector`(`IsFinalBoss` 조회 1개)를 최소로 수정했다. 작성자 확인 필요.
- **임시값·미정:** 경고 기준 30초와 색은 `HUDController` Inspector 값이다. 문서의 DEC-01("중간 보스 처치 제한 없음")과 #309의 120초 규칙이 충돌하고, 후자는 추가 개발 테스트 규칙으로만 들어가 있어 정식 규칙으로 바꿀지 팀 결정이 필요하다. `BossArrivalSequence`가 따로 그리는 "보스 제한 시간" 글자(테스트 씬)와 HUD 표시가 겹칠 수 있다(최종 보스에서는 그 글자도 숨김).
- **리뷰 반영(2026-11-10):** 제한 시간 중복 표시(P2)를 없앴다. `BossArrivalSequence`의 자체 카운트다운 글자와 `countdown` 필드를 지우고 `BossArrivalTest.unity`의 연결도 제거해, 제한 시간은 HUD 한 곳에서만 보인다. #309 병합 후 develop(영혼 타이머 정지·복구 포함)을 합쳤고, 최종 head에서 EditMode `HudBossSlot`·`BossHealth` 10/10, PlayMode `BossArrivalSequencePlayModeTests` 5/5(develop 3 + 신규 2) 통과. 테스트 씬에는 안 쓰는 카운트다운 Text 오브젝트가 비활성으로 남아 있다.
- **씬 생성기 수정(2026-11-10, 2차 리뷰):** `BossArrivalTestScene.AddOverlay`가 지운 `countdown` 필드를 계속 연결해 `NullReferenceException`이 나던 문제를 고쳤다. `BossCountdown` 생성·연결을 제거했다. `BossArrivalTest.unity`가 없는 사본에서 Unity 6000.0.82f1 batch로 `BuildForBatch`를 실행해 예외 없이 저장까지 끝났고, 생성된 씬에 `BossCountdown`이 없음을 확인했다(확인 뒤 생성본은 버리고 저장소 씬 유지). 화면 육안은 `NOT_RUN`.
- **검증:** Unity 6000.0.82f1 batch. EditMode 문구 정책 5/5(신규 `HudBossSlotTests`). PlayMode `BossArrivalSequencePlayModeTests` 4/4(기존 2개 + 신규 2개: 중간 보스 전투 중 "제한 시간" 표시·"다음 보스" 없음·처치 후 "다음 보스" 복귀, 최종 보스는 제한 없음·빈 칸·1.2초(제한 0.4초) 후에도 Play 유지). 실제 화면 육안과 Main 배치는 `NOT_RUN`(Main에는 `BossArrivalSequence`가 없다). 이 브랜치는 #309 위에서 시작했으므로 #309 병합 후 병합한다.

### Main 보스 등장 연출 배치 (#329, 2026-11-10)

- **규칙(#329/#330, 박채연 결정):** 중간 보스는 등장 연출·필드 확장이 끝난 뒤 120초 제한(만료 시 게임 오버), 최종 보스는 제한 없음. 등장 연출(컷씬·필드 확장) 동안만 일반 적·잡몹 생성과 붕괴 정지, 필드 확장이 끝나면 보스전 중에도 재개(2026-11-12 개정, 01 §17), 도주한 일반 적은 제거. 영혼 제한 시간은 연출 중에만 정지. 위 문서 정리는 #330이 하며 이 변경은 Main 배치만 한다.
- **변경:** `MainSceneBuilder.BuildBossArrival`이 `BossDirector`에 `BossArrivalSequence`를 붙이고 flow·clock·spawner·collapse·movement·view·shake(Scene 안 오브젝트)와 경고 스프라이트·재질을 연결한다. 등장 대사·타임아웃 번쩍임 오버레이는 `BossArrivalTestScene.AddOverlay`를 public으로 열어 그대로 쓴다(B 파일 1단어 변경). 맵 테마 컨트롤러에는 연출 테스트 씬과 같은 포탈 테두리·불씨 설정을 켠다. `ValidateMainScene`의 "합의 전 Main 배치 금지" 검사를 "연출 하나 + 참조 연결 + BossDirector와 같은 오브젝트" 검사로 바꿨다.
- **그대로 둔 값:** 보스 시각은 Main의 300·600·900초(테스트 씬만 25·175·325초), 보스 `spawnDistance`는 처음에 Main 값(10)이었으나 아래 리뷰 반영으로 4로 맞췄다.
- **테스트:** Main PlayMode에 `MainScene_MidBossHasTwoMinuteLimitAndFinalBossHasNone`(실제 Main에서 연출 → 전투 진입 → 제한 시간 100~120초, 맵 테마·체력바 연결)을 추가하고, 체력바·맵 테마 단독 테스트는 연출을 끄고 보스가 바로 나오게 고쳤다. 최종 보스 무제한은 `BossArrivalSequencePlayModeTests`가 확인한다.
- **검증:** Unity 6000.0.82f1 batch. EditMode 전체 1079/1079, PlayMode `BossMapThemePlayModeTests`·`BossHealthHUDPlayModeTests`·`BossEnvironmentHazardPlayModeTests`·`BossArrivalSequencePlayModeTests` 26/26, `Validate Main Scene` 통과.
- **NOT_RUN:** 실제 화면 육안(연출 순서·도주·포탈 위치·타임아웃 충격 연출), 전체 PlayMode 회귀, Windows 빌드. 선행 PR #318(HUD 제한 시간 표시)은 병합됐다(아래 develop 통합 참고).
- **2026-11-12 규칙 반영(2026-11-14, #343, PR #335 리뷰 P1):** 생성·붕괴와 화면 밖 적은 이제 **등장 연출(컷씬·필드 확장) 동안만** 멈춘다. `BossArrivalSequence`가 Entrance → Fight로 넘어갈 때(필드 확장 종료) `ReleaseEncounterHolds`로 `SpawnDirector`·`CollapseSystem`을 다시 켜고 대기시킨 화면 밖 적을 되돌린다. 연출 도중 끝난 경우(재시작·게임 오버·중단)에도 같은 함수로 남은 정지를 푼다. 위 "규칙" 줄도 이 기준으로 고쳤다(01 §17, #330).
- **보스 등장 위치(2026-11-14, PR #335 리뷰 P2 — parkcy0720·hosuck1012):** Main의 `BossDirector.spawnDistance`가 10이라(카메라 세로 반경 5.625) 위·아래로 뽑히면 포탈이 화면 밖에 생길 수 있었다. `MainSceneBuilder.BossArrivalSpawnDistance` = 4(연출 테스트 씬과 같은 값, 임시값)로 맞췄다. `BossDirector`가 후보를 맵 안으로 당기므로 보스는 항상 플레이어에서 4유닛 이내, 화면 안에 생긴다. `Validate Main Scene`이 "생성 거리 < 카메라 세로 반경"을 검사하고, Main 테스트가 실제로 생성된 보스의 화면 좌표가 0~1 안인지 확인한다. 너무 가까워 바로 맞는지는 직접 플레이로 확인해야 한다. 재검증: 최신 develop 병합 후 같은 PlayMode 묶음 45/45(보스 화면 안 확인 포함), EditMode 전체 1082/1082, `Validate Main Scene` 통과.
- **연출 중 플레이어 보호·포탈 시야(2026-11-15, PR #335 리뷰 P1·P2 — parkcy0720·Wanaby4751):**
  - P1: 연출은 플레이어 이동을 끄지만 이미 날아오던 적 투사체는 계속 움직여, HP가 낮으면 피할 수 없이 죽을 수 있었다. `BossArrivalSequence.TryBegin`이 `EnemyProjectile2D.DestroyAll()`로 날아오던 적 투사체를 없애고, 연출(경고·등장) 동안 매 프레임 `PlayerStateController.GrantInvincibility(0.25초)`로 짧은 무적을 갱신한다. 전투가 시작되면 갱신이 멈춰 0.25초 안에 풀리고, 더 긴 다른 무적(빙의 연출 등)은 덮어쓰지 않는다(`GrantInvincibility`가 더 긴 쪽을 유지). A의 플레이어 코드는 바꾸지 않았다.
  - P2: 붕괴가 낮으면 시야 마스크가 4유닛 거리의 포탈을 가렸다. `CollapseVisionMask`가 등장 연출 동안 목표 반경을 화면 전체(`FullScreenRadius`)로 바꾸고, 전투가 시작되면 붕괴 값 반경으로 0.35초 보간해 돌아간다. 붕괴는 연출 동안 멈춰 있다. Main에서는 `BuildBossArrival`이 시야 마스크의 `bossArrival`을 연결하고 `Validate Main Scene`이 검사한다(비어 있으면 시작 때 한 번 찾는다).
  - 테스트: Main PlayMode `MainScene_CinematicProtectsPlayerAndShowsPortalAtLowCollapse` — 기사 육체·붕괴 6(시야 3.5 미만)에서 플레이어 쪽으로 적 투사체를 쏜 뒤 연출 시작 → 투사체 0, 피해 50 거부·HP 유지 → 연출 중 시야가 화면 모서리까지 → 나타난 보스 자리가 밝은 범위 안 → 전투 시작 뒤 시야가 다시 3.5 미만. 정리는 `finally`로 옮겨 실패해도 다음 테스트를 오염시키지 않게 했다.
  - 검증: Unity 6000.0.82f1 batch, 최신 develop(`57a03aec`) 병합 후. PlayMode 묶음(`BossMapTheme`·`BossArrivalSequence`·`SoulShift.UI.Tests`·`BossEnvironmentHazard`·`BossDirector`·`GameFlowHitStop`) 55/55, EditMode 전체 1112/1112, `Validate Main Scene` 통과. 화면 육안·전체 PlayMode·빌드 실행 확인은 `NOT_RUN`.
- **참고(hosuck1012 의견, C와 확인 필요):** 연출이 `PlayerMovement`를 끄면 `OnDisable`이 스킬 이동 요청을 지운다. 그림자 질주(#379)·거석 폭주(#380)가 연출 직전에 켜져 있었다면 남은 시간 동안 이동 효과 없이 이어질 수 있다. 두 PR은 2026-11-14에 병합됐지만, 스킬 이동 상태를 누가 보존·복구할지는 A(`PlayerMovement`)·C(스킬)와 정할 일이라 이 PR에서는 고치지 않고 별도 이슈로 추적한다.
- **develop 통합(2026-11-14):** #318이 병합돼 base를 develop으로 바꾸고 최신 develop(`702b954e`)을 합쳤다. Main.unity 충돌은 develop 쪽(#339에서 다시 생성)을 받고 `Apply Boss Presentation To Main`으로 이 변경의 배치를 다시 적용했다.
- **재검증(2026-11-14):** Unity 6000.0.82f1 batch, 최신 develop 병합 후. `MainScene_MidBossHasTwoMinuteLimitAndFinalBossHasNone`에 실제 Main 확인을 추가했다(연출 중 생성·붕괴 꺼짐·화면 밖 적 대기 → 전투 시작 뒤 보스전 중에 생성·붕괴 켜짐·화면 밖 적 복귀). `BossArrivalSequencePlayModeTests`의 기대값도 같은 기준으로 고쳤다. PlayMode 묶음(`BossMapTheme`·`BossArrivalSequence`·`SoulShift.UI.Tests`·`BossEnvironmentHazard`·`BossDirector`) 45/45, EditMode 전체 1082/1082, `Validate Main Scene` 통과. 전체 PlayMode·화면 육안·Windows 빌드는 `NOT_RUN`.

### Main 보스 환경 공격 Director 배치 (#286, 2026-11-10)

- **변경:** #307에서 병합된 `BossEnvironmentHazardDirector`가 Main에 없어 환경 공격이 게임에 나오지 않던 것을 배치했다. `MainSceneBuilder.BuildBossPresentation`이 Director를 만들고 bossDirector·gameFlow·mapBounds·player를 Scene 안 오브젝트로, `settings`를 `BossHazard_Mid1/Mid2/Final.asset` 순서(SpawnIndex 0·1·2)로, 예고 프리팹을 `Telegraph_Area`·`Telegraph_Charge`로 연결한다. `ValidateMainScene`이 참조·설정 3개·예고 프리팹을 검사한다. 적용은 `Tools > SoulShift > Main > Apply Boss Presentation To Main`(여러 번 실행해도 같음, 체력바·맵 테마를 다시 만들어 해당 Prefab 인스턴스 항목이 Scene 파일에서 재배열됨).
- **검증:** Unity 6000.0.82f1 batch. EditMode 전체 1074/1074, PlayMode `BossEnvironmentHazardPlayModeTests`·`BossMapThemePlayModeTests`·`BossHealthHUDPlayModeTests` 20/20(Main에 Director 하나만 있음 확인 추가), `Validate Main Scene` 통과.
- **NOT_RUN:** Main에서 실제 화면으로 예고·피해 위치 확인, 맵 테마와의 어울림, 보스 3종 실전 체감. 환경 공격 수치는 B의 임시안(AD-Q04, 팀 합의 대기)이다.

### Main 보스 체력바·맵 테마 배치 (#327, 2026-11-10)

- **변경:** `Main.unity`에 `BossHealthHUD`(HUD Canvas, HUD 바로 다음 순서)와 `BossMapThemes`(Scene 루트)를 배치하고 gameFlow·bossDirector·mapBounds를 Scene 안 오브젝트로 연결했다. `Tools > SoulShift > Main > Apply Boss Presentation To Main`은 Main을 다시 만들지 않고 덧붙이며(패널 Prefab ID 유지) 여러 번 실행해도 같다. `Create Main Scene`도 같은 배치를 한다. `ValidateMainScene`이 두 컴포넌트의 Scene 내부 참조를 검사한다.
- **당시 제외:** #328에서는 규칙 미합의로 `BossArrivalSequence`를 Main에 넣지 않고 검사로 막았다. 2026-11-10 #329에서 정식 규칙을 결정했으므로 D가 이 검사·테스트를 갱신하고 연결한다. 이 문서 PR에서는 Scene·검사 코드를 변경하지 않는다.
- **테스트:** 이미 Main에 있으면 그 인스턴스를 쓰도록 기존 Main PlayMode 2개를 고쳤고(둘을 두면 맵을 서로 덮어씀), 하나씩만 있고 보스 등장 시 체력바가 보이며 맵 테마가 0번으로 바뀌는 `MainScene_HasOneBossHudAndOneThemeControllerAndNoArrivalSequence`를 추가했다.
- **검증:** Unity 6000.0.82f1 batch. EditMode 전체 1053/1053, PlayMode `BossMapThemePlayModeTests` 2/2·`BossHealthHUDPlayModeTests` 1/1·`BossArrivalSequencePlayModeTests` 3/3, `Validate Main Scene` 통과. 화면 육안 확인은 하지 않았다(NOT_RUN). 보스 등장 위치가 Main 기본 10유닛이라 화면 밖일 수 있어 맵 전환은 직접 플레이로 확인이 필요하다.

### 보스별 환경 공격 사용자 결정 및 구현 기록 (#286, 2026-11-07 / 결정 2026-11-10)

- AD-B03의 환경 공격(B) 부분을 `BossEnvironmentHazardDirector`로 구현했다. 맵 테마 프리팹·MainSceneBuilder·Main Scene(#279, D), BossDefinition, 기존 보스 패턴 코드는 바꾸지 않았다. 2026-11-10 사용자가 환경 공격 종류·개수·주기·예고·피해 적용 규칙을 확정했다. 맵 테마는 바닥색·장식만 바꾸며 경계·장애물 충돌을 유지하고, 중간 보스 처치 때 쓰러진 자리에서 원형으로 숲 테마를 복구한다.
- 확정 목록과 유지 중인 크기 초기값(`Data/Bosses/BossHazard_*.asset`에서 조정):

| 보스 | 이름 | 모양 | 주기 | 예고 | 동시 | 피해 배율 | 기존 크기 초기값(플레이 후 조정) |
| --- | --- | --- | ---: | ---: | ---: | ---: | --- |
| 철쇄 집행관(Mid1) | 화로 불꽃 | 무작위 위치 원형 장판 4개 | 4초 | 1.0초 | 4 | 0.5 | 반경 1.5, 흩어짐 4 |
| 영혼 감찰관(Mid2) | 감시 광선 | 무작위 높이 가로 광선 5줄 | 5초 | 1.2초 | 5 | 0.5 | 폭 1.5, 길이 24, 높이 흩어짐 3 |
| 영혼 사냥꾼(Final) | 영혼 균열 | 예고 순간 플레이어 방향을 중심으로 보스에게서 뻗는 부채꼴 균열 3갈래 | 3.5초 | 1.0초 | 3 | 0.5 | 폭 1.5, 길이 10 |

- 피해 = 해당 보스 `EnemyDefinition.AttackDamage` × 피해 배율 × 난이도 배율(`EnemyLifecycle2D.DamageMultiplier`). 위치는 항상 `MapBounds.PlayableArea` 안쪽(원은 반경, 띠는 폭의 절반만큼 안쪽, 균열선은 경계까지만).
- 전투 시작(컷씬·필드 확장 종료)부터 주기를 세고 첫 주기가 끝난 뒤 첫 예고를 띄운다. 같은 발동에 속한 범위는 동시에 예고하고 예고 후 위치·방향을 고정한다. 범위마다 공격력의 50% 피해를 적용하며 겹치는 범위는 각각 피해를 준다. 피해 판정은 예고 종료 순간 플레이어 중심점 기준이다.
- 예고는 기존 `Telegraph_Area`(원)·`Telegraph_Charge`(띠·균열선)와 `BossTelegraphScale`을 쓴다. 피해는 `PlayerStateController.TakeDamage` 경로라 영혼(FR-P04)·정지 중에는 무시되고 육체 HP 0은 기존대로 즉시 게임 오버이며 붕괴 게이지는 건드리지 않는다.
- 정리: 보스 처치(`BossDefeated`)·보스 사망·컴포넌트 비활성·새 런·게임 오버·클리어·타이틀 복귀에서 진행 중인 예고와 판정을 지운다. 시간은 `PlayerPauseRule`(PLAY 아님 또는 timeScale 0)에서 멈춘다.
- 치명타 정리 경로(PR #307 리뷰 반영): 환경 공격 피해로 육체 HP가 0이 되면 같은 호출 안에서 게임 오버가 `StopAll`을 실행한다. 피해 처리(`Detonate`) 직후 해당 보스 진행 상태가 정리됐는지 확인해 안쪽·바깥쪽 순회와 새 예고 생성(`Begin`)을 모두 중단하므로, 동시 예고·보스 중첩에서도 예외가 없고 게임 오버·재시작 뒤 예고가 남지 않는다.
- 전투 시작 기준은 기존 제안(#307)과 사용자 결정을 합쳤다. `BossEntrance`가 재생 중이면 환경 공격 주기는 시작하지 않고, 컷씬과 필드 확장이 끝난 뒤 첫 주기를 센다.
- Main 배치(D 담당): Main에 빈 오브젝트를 만들어 `BossEnvironmentHazardDirector`를 붙이고 `BossDirector`·`MapBounds`(비우면 Scene에서 찾음), `settings`에 `BossHazard_Mid1/Mid2/Final.asset` 3개, `areaTelegraphPrefab`=`Telegraph_Area`, `lineTelegraphPrefab`=`Telegraph_Charge`를 연결한다. 이 PR은 Scene·Prefab을 바꾸지 않았다.
- 남은 일(`NOT_RUN`): Main에서 실제 화면으로 예고·피해 위치와 맵 테마(#279)의 어울림 확인, 보스 3종 전투 체감·환경 공격 크기 조정.

### #295 정신 지배 C 몫 구현 (AD-S06, 2026-11-14)

- 규칙은 01 §16 그대로다: 발동 간격 20초, 지속 5초, 현재 화면 안 전환 가능한 적 잡몹 중 무작위로 10% → 100%(Lv1→10 균등, 올림, 대상이 있으면 최소 1마리)를 B의 `IEnemyAllyConversion`(#332)으로 아군화하고 종료 시 복귀한다. 후보가 없으면 발동 효과가 없다.
- 화면 영역은 C `PlayerAutoSkillSource.TryGetVisibleArea`가 메인 카메라(정사영)에서 읽고, 전환 가능 여부는 `CanMindControl`이 B의 `EnemyStatusEffects.ImmuneToAllyConversion`을 읽기만 해서 판단한다(잡몹만 허용, 일반 적·보스 제외). B·A·D 코드는 수정하지 않았다.
- 재발동은 이전 전환을 풀고 새로 고른다(중첩 없음). 종료·상실·새 런·비활성화 때 이 스킬 출처의 전환만 해제하고(다른 출처 유지) 표시를 지운다. 정지 중에는 시간이 멈춘다. 적 시전자는 발동하지 않는다. 아군 표시는 `Mage_MindControl_v1.png`를 쓰는 임시 연출이다.
- 플레이어 전용 `PlayerAutomaticSkills/PlayerOnlySkills`와 마법사·전체 후보 카탈로그(마법사 5종, 실제 게임 풀 14종)에 등록했다.
- **선행 PR:** B의 #332(`IEnemyAllyConversion`)는 2026-11-15에 develop에 병합됐다. 이 브랜치의 #332 사본 커밋은 병합 시 develop의 최종본으로 정리했고, 이 PR의 변경은 C 몫(스킬·데이터·`AutoSkillSource` 가상 멤버)만 남는다.
- **B/A 후속(이번 범위 밖):** 아군 잡몹이 적 잡몹·일반 적·보스를 공격하는 규칙, 일반 적·적 잡몹이 아군 잡몹을 공격하는 규칙(보스는 플레이어 유지)은 #332가 아직 구현하지 않는다(현재 아군은 가장 가까운 비아군 적을 공격하고, 비아군 적은 아군을 공격하지 않는다). 아군 상태에서 죽었을 때 기존 잡몹 드롭 규칙 적용 여부도 확인이 필요하다.
- 검증(Unity 6000.0.82f1, 최신 develop + #332 선행 커밋): **전체 EditMode 1121/1121·전체 PlayMode 751/751 PASS**, 실패·스킵 0. 신규 `MageMindControlTests` EditMode 23개(수치, 올림·최소 1, 화면 안·면역 제외, 무작위성, 만료·출처별 해제, 재발동, 정지, 새 런·상실, 사망·파괴 정리, 후보·시야 없음, 적 시전자)를 포함한다. 일부 PlayMode만 묶어 돌렸을 때 #332의 `AllyWithAutoSkills_DoesNotHurtPlayer_AndSkillsResumeAfterExpiry`가 한 번 실패했으나 단독·전체 실행에서는 통과해 실행 순서 의존으로 보이며 B 확인이 필요하다. Main 실제 플레이·육안·Windows 빌드는 NOT_RUN.

### #296 망자의 발걸음 C 몫 구현 (AD-S07, 2026-11-14)

- 규칙은 01 §16 그대로다: 발동 간격 20초 → 15초(Lv1→10 균등), 지속 3초. 지속 중 맵 전체 적에게 B의 `IEnemyChaseBlock`(#324)으로 추적 차단을 건다. 이동 가능 영역을 읽을 수 있으면 영역 전체를, 못 읽으면 반경 200을 훑는다.
- 지속 중 새로 생긴 적도 0.25초 간격 재탐색으로 남은 시간만큼 차단한다. 재발동은 남은 시간을 다시 채울 뿐 중첩하지 않고, 종료·상실·새 런·비활성화 때 이 스킬이 건 출처만 해제한다(다른 출처는 유지). 정지 중에는 시간이 멈춘다. 적 시전자는 발동하지 않는다.
- 면역·사망으로 차단을 받지 못한 대상에는 표시도 달지 않는다. 물음표는 `Art/SkillVfx/Assassin_DeadMansSteps/Assassin_DeadMansSteps_v1.png`를 적 머리 위에 따라다니게 표시하는 임시 연출이며, 실제 화면 확인은 NOT_RUN이다.
- 플레이어 전용 `PlayerAutomaticSkills/PlayerOnlySkills`와 암살자·전체 후보 카탈로그(암살자 4종, 실제 게임 풀 14종)에 등록했다. A/B/D 코드·공용 Scene은 수정하지 않았다.
- 검증(Unity 6000.0.82f1, 변경 범위 한정): EditMode 75/75(신규 `DeadFootstepsTests` 15개 + 암살자·카탈로그 기존 테스트)·PlayMode 65/65(`AutoSkillSetBindingTests`·`ProductionSkillLifecycleTests`, 후보 14종 기준으로 갱신) PASS. 전체 스위트·Main 실제 플레이·육안·Windows 빌드는 NOT_RUN.
- **B 후속(이번 PR 범위 밖):** 현재 #324는 일반 적의 추적 이동만 막고 보스는 면역이며 새 공격 중단·배회·물음표 연출은 없다. §16의 보스 포함·새 공격 중단·주변 배회는 B가 연결 지점을 만들면 C가 호출만 추가한다. 잡몹 추적 차단은 A 쪽 연결이 필요하다. 직접 빙의 시 한시 효과 종료도 이번에 연결하지 않았다(영혼·정지·상실·새 런만 처리).

### #294 회복 장막 구현 (AD-S05, 2026-11-09)

- 사용자 결정: 대상은 플레이어 본인, 플레이어를 따라다니는 장막, 영혼 상태는 발동·유지하되 회복만 무효, 장막 1개·재발동 시 갱신(중첩 없음), 보수안 Lv1~10(15초/4초/1초당2 → 12초/6초/1초당4). 수치는 시험용 초기값이며 01 §9.2 표에 기록했다.
- 회복은 C `PlayerAutoSkillSource.TryHealOwner` → A 기존 `PlayerStateController.Heal`로 전달한다. A 코드 변경 없음. 최대 HP 상한·영혼/정지/게임오버 거부는 A가 판단한다.
- 공통 스케줄러에 `RequiresDamage`(기본 true) 추가: 피해 키가 없는 지원 스킬만 끈다. 기존 12종 동작 불변.
- 적은 마법사 공용 프리팹을 재사용하므로 장막을 넣지 않았다. 플레이어 전용 `PlayerAutomaticSkills/PlayerOnlySkills`에 두고, 적 시전자 설정이어도 발동하지 않는다. 마법사 후보 카탈로그·전체 카탈로그는 4종이 된다(실제 게임 풀 13종).
- 검증(Unity 6000.0.82f1, 독립 worktree `/private/tmp/soulshift-heal-veil-1109`): 전체 **EditMode 1021/1021·PlayMode 674/674 PASS**, 실패·스킵 0. 신규 EditMode 17개(Lv1·5·10 수치, 성장 단조, 첫 발동 주기, Lv1 4회·Lv10 6회 회복, 60fps 누적 마지막 tick, 긴 프레임 보정, 추적, 거부 시 유지, 재발동 갱신, 레벨업 다음 발동 반영, 정지, 새런·상실·연출 제거, 콜백 내 초기화, 적 미발동)와 실제 A HP 연결 PlayMode 5개(상한, 영혼 유지→빙의 후 회복, 공통 정지·새 런, 비활성화, 플레이어 전용 배치)를 추가했다. 카탈로그 개수 고정 C 테스트(마법사 3→4, 전체 12→13)를 갱신했다. B 적 설치 테스트는 수정하지 않았고 그대로 통과한다.
- 아이콘·장막 원형 이미지는 임시 픽셀 placeholder다. 효과음은 #284 범위. Main 실제 플레이 육안·청취·장기 밸런스·Windows 빌드는 NOT_RUN.

### #289 선택 UI 후속 구현 (2026-11-08)

- 후속 사용자 요청으로 기존 D 인계 범위를 구현했다. 최대5장·10레벨/10핍 표시, 생성기·기존 선택 프리팹과 UI 테스트12종의10레벨 설명을 함께 갱신했다. 패널620×284·카드110×180, 후보1~5장과 코인1장은 중앙 정렬한다. 기존405개 프리팹 오브젝트ID와GUID를 보존하고 Main·테스트Scene 파일은 수정하지 않았다.
- 신규 UI PlayMode **9/9 PASS**: 후보0~5개·카탈로그 순서·중앙정렬/겹침, 5번째 선택·중복확인, 만렙제외 후 인덱스·Lv9→10/10핍, 전부만렙 코인100 1회·빈/오류 무보상, 10슬롯 교체/취소, 가상ESC 허용/차단·Menu/Selection 중첩정지, 새런 초기화. 12종×10레벨 설명120개의 실제 폰트 줄바꿈 높이가 설명영역 이내인지 검사했다. 가상 입력용 InputSystem 설정은 검사 후 복원한다.
- 최종 Unity6000.0.82f1 전체 **Edit1000/1000 PASS·Play664/666 PASS**, 실패2개·스킵0·컴파일오류0. 실패는 아래 C 단계 및 변경 전 develop ee9adb0 원문 대조에서 확인한 동일 SkillLeapAdapterTests 2개다. 이번 UI 후속은 도약 코드를 수정하지 않았다.
- 640×360 선택5장/Lv9→10·교체·코인 렌더 육안확인. 별도로 Unity Editor에서 실제Main의 기존 flow/selection 참조·카드5개/60핍을 읽고, 검증용5종 카탈로그로 선택창을 직접 확인했다. 프레임증가(frameCount4)·선택중timeScale0도 확인했다. 검증용카탈로그·검사스크립트는 저장/커밋하지 않았다. 실제게임풀은 여전히 육체별3종이며 신규8종은 별도다.
- 로그/XML·렌더: `/private/tmp/soulshift-selection-ui-1108/edit-final.*`, `play-final.*`, `live-main.log`, `five-cards.png`, `replacement.png`, `coin.png`. Main에서 실제 빙의한 전체 플레이·실제장치 입력·청취·실전처치시간·Windows빌드는 NOT_RUN. Unity 생성 아트meta39개·미추적meta16개·TimeManager는 변경에서 제외했다.

### #289 PR #312 리뷰 반영 (2026-11-09)

- **도약 테스트 2개 원인 확인(최호석 리뷰 요청):** 같은 macOS·Unity 6000.0.82f1 환경에서 develop `ee9adb0` 전체 PlayMode 653/655(같은 2개 FAIL), develop `98ca779`(#305 병합 직전) `SkillLeapAdapterTests` 11/11 PASS, `0714283`(#305 병합) 9/11(같은 2개 FAIL)로 대조했다. 원인은 #305의 기본값(AD-Q09 허용 목록 빈 값)에서 `EnemySkillSetInstaller`가 `EnemyStatusAwareSkillSource`를 끄는데, C 테스트 fixture가 그 소스를 그대로 써서 `CanSimulate=false` → `TryBeginLeap=false`가 된 것이다. 이 PR(#289) 수치·UI 변경이나 실행 환경 문제는 아니다. #306 검증이 #305 이전 기준이면 통과한 것과 맞는다.
- **수정:** C 소유 `SkillLeapAdapterTests`의 적 도약 fixture 2개에서 소스를 명시적으로 켠다(설치 정책이 아니라 도약 어댑터를 검사). 게임 코드·B 설치기·프리팹·허용 목록 기본값은 바꾸지 않는다.
- **AD-Q08 표기:** 01 §9.2·03·02·요구사항 18.5의 #289 성장·밸런스 수치(피해×0.8·주기×1.25·2배 하한 해제)를 “C 담당 결정의 시험용 초기값, 제안·팀 합의 대기”로 명시했다. 합의가 다르면 에셋 레벨 데이터만 바꿔 조정한다.
- **재검증:** 수정 후 PR 브랜치 전체 PlayMode 666/666, 최신 develop `64d5e7a`(#308·#314·#317) 결합본 전체 EditMode 1005/1005·PlayMode 668/668 PASS(실패·스킵0·컴파일오류0). 결합 시 03 문서 충돌만 양쪽 보존으로 해결했다. 로그/XML `/private/tmp/soulshift-pr312-fix-1109/`(`dev-play.*`, `bis-*.xml`, `br-*.xml`, `mg-*.xml`). Main 실제 플레이·청취·실전 처치 시간·Windows 빌드는 NOT_RUN.

### #289 C 단계 구현·인계 기록 (AD-S01·02, 2026-11-08)

- C 담당 결정(제안, 팀 합의 대기 · AD-Q08): 기존 12종 플레이어 최대 Lv10, 피해 ×0.8·반복 주기 ×1.25, 최대 개수·범위는 기존 Lv5 유지. 정수 +4는 Lv4·6·8·10, +2는 Lv6·10에서 증가한다. 기본 공격 대비 2배 피해 하한은 해제한다. 이는 시험용 초기값이며 실전 밸런스 확정을 뜻하지 않는다.
- 적 수치: enemyLevels에 기존 Lv1~3 전체 효과를 보존하고 적 시전자일 때 해당 프로필을 읽는다. enemy_damage 우선 규칙도 유지한다. 피해뿐 아니라 개수·범위·주기·상태이상 값이 새 플레이어 성장에 따라 바뀌지 않는다.
- 후보: C 세션은 Lv10 제외 후 최대 5종을 순서대로 모두 제공한다. 추첨하지 않는다. 모두 만렙이면 기존 코인100, 잘못된/빈 설정이면 무보상이다. 실제 카탈로그는 아직 육체별3종이며 신규8종은 별도 구현이다. 후보5종은 테스트 정의로 검증한다.
- C 단계 인계 기록: 당시 사용자 지정으로 UI·프리팹을 제외하고 D 후속으로 넘겼다. 이후 사용자의 구현 요청으로 상단 선택 UI 후속 범위에 반영했다. 공용 Scene 파일은 그대로 유지한다.
- 회귀 구분: 기존 전투 기하·수명 테스트는 이전 수치를 고정한 LegacySkillMechanicsProfiles로 검사한다. 실제 신규 에셋은 ApprovedSkillGrowthProfiles를 이용해 플레이어120·적36레벨의 모든 효과 읽기와 실제 시전 주기를 대조한다. 실제 빙의로 Lv1→10 재획득·동일 슬롯 유지·만렙 후보 제외 및 실제 충격파 피해/정지/리셋을 추가로 검사한다.
- 1차 EditMode 832 중203 실패는 이전 수치/주기/최대5레벨 입력 전제에 따른 것으로 테스트 입력을 분리·갱신했다. 이후995/995 PASS. 1차 PlayMode655 중34실패에서 32개는 동일한 이전 스키마·Lv5 만렙·기존 플레이어 주기 전제였다. 해당 묶음과 신규 실피해 검사는113중111 PASS·도약2 FAIL.
- 잔여 도약2: SkillLeapAdapterTests.DisabledLiveEnemyRestoresChasingAndBasicAttack, ProductionEnemyAdapterMovesAndRestoresBrain의 TryBeginLeap가false인 실패. 변경 전 원격 develop ee9adb0 독립 원문에서도 같은2개 모두 FAIL로 대조했다. 도약·적 이동 코드는 이번 범위에서 수정하지 않는다. (2026-11-09 갱신: 원인은 #305 기본 설정의 소스 비활성화로 확인, 위 리뷰 반영 절에서 테스트 fixture 수정.)
- 최종 Unity6000.0.82f1 전체 EditMode **1000/1000 PASS**, PlayMode **655/657 PASS·기존 도약2 FAIL**(스킵0·컴파일오류0). 최종 실패2개의 이름·메시지는 변경 전 원격원문 대조와 같다. 신규/갱신된 #289 검증은 모두 통과했다. 로그·XML은 /private/tmp/soulshift-skill-growth-1107/edit-final.* 및 play-final.* / baseline-leap.* 이다. Main 육안/청취·보스 처치 시간·Windows 빌드: NOT_RUN. 스킬 효과 수치 검증은 실전 처치시간이나 화면 가독성을 보증하지 않는다.

### 보스 중앙 체력바 HUD (#239, AD-B06, 2026-11-07)

- **동작:** 컷씬 종료 후 보스가 살아 있는 전투 중 기존 상단 시간·다음 보스 아래에 이름과 긴 체력바를 표시한다. 비율은 `EnemyHealth.CurrentHealth/MaxHealth`를 읽는다. HP·보스·전투 데이터는 변경하지 않는다. 실제 HP 채움은 즉시 줄고 피해 잔상은 지연 후 따라간다.
- **범위·배치:** D 담당의 `UI/BossHealthHUD.cs`, `UI/Editor/BossHealthHUDBuilder.cs`와 전용 `Prefabs/UI/BossHealthHUD.prefab`을 추가했다. 기존 `UIPanel`과 Main Canvas를 사용한다. Main·기존 HUD·보스 Prefab은 수정하지 않았다. 전용 Prefab을 기존 Canvas 아래 한 개 배치하고 GameFlow/BossDirector를 연결한다(비우면 실행 때 검색). 실행 때 기존 HUD 다음으로 정렬되어 첫 자식인 시야 마스크 위, 메뉴 화면 아래에 그려진다.
- **설정·임시 정책:** 640×360에서 이름 y=54~66, 프레임 y=67~89, 너비 300px, 내부 채움 246×6px. 기본 HP 숫자 숨김(`showNumbers`). 집행관/감찰관/사냥꾼의 채움색은 황금/보라/자홍이다. 코드의 최고 생존 인덱스 선택은 중첩에 대비한 fallback이며, 정상 진행에서 보스는 겹치지 않아 우선순위 정책으로 사용하지 않는다. 피해 잔상 대기 0.25초/초당 0.8비율 감소는 Inspector 값이다.
- **상태 처리:** PAUSE에서도 HP 표시를 유지하고 잔상 진행은 멈춘다. GAME_OVER/CLEAR/Start/Shop 및 새 런에서 숨김·초기화한다. 상위 보스가 죽으면 남은 보스로 복귀하며, 전부 죽으면 숨긴다. 늦은 활성화·재활성화는 보스 정의와 생존 상태를 읽어 복구한다. 체력 HUD는 입력을 가로채지 않는다.
- **검증:** Unity 6000.0.82f1. 초기 EditMode 2개 실패 확인 후 구현. 최종 EditMode 3/3(비율 예외·범위, 기존 UIPanel/Canvas 재사용, 수평 Filled 레이어 및 기본 숨김)과 실제 Main PlayMode 1/1 통과(세 보스 생성·25% 피해·이름/75% HP 일치·최대 HP 불변, 피해 잔상 지연과 수렴, 중첩 우선순위, Pause 유지, 재활성화, 처치·GameOver·재시작·Clear, 시야 마스크 위 정렬과 기존 다음 보스 글자와 비중첩, Raycast 비활성). 전체 기존 테스트 회귀는 실행하지 않았다.
- **화면:** 테스트 중 Main에 Prefab을 임시 배치하고 기존 카메라/월드/기존 HUD를 640×360으로 렌더링했다. `Docs/Images/BossHealthHUD/boss_0.png`, `boss_1.png`, `boss_2.png`에서 상단 가독성과 다른 HUD와의 간격을 확인했다. 예시의 밝은 잔상 부분은 직전 피해가 줄어드는 연출이다.
- **사용법·재생성:** `Art/UI/BossHealth_v1/README_KO.md`. `Tools > SoulShift > UI > Boss Health > Build Prefab`은 전용 에셋 설정/Prefab만 재생성한다. 수동 설정을 보존하려면 먼저 복제한다.
- **남은 확인:** 담당자가 Main Canvas에 전용 Prefab을 직접 배치·저장하고 기본 Scene에서도 등장/처치·중첩을 확인한다. 공용 Scene을 수정하지 않는 규칙에 따라 이번 변경에는 영구 배치가 포함되지 않았다. 중첩 정책·정확한 위치·숫자 표시 여부는 팀 확인 대상이다.

### 보스 체력바 한글 이름·글자 시안 반영 (#313, 2026-11-08)

- **변경:** 시안(보스 전투 화면)에 맞춰 보스 이름을 한글로 보여 주고 글자를 키웠다. `BossHealthHUD`에 보스 번호별 표시 이름 목록 `bossDisplayNames`(Inspector)를 추가했고, 칸이 비어 있거나 번호가 범위 밖이면 기존처럼 `EnemyDefinition.DisplayName`, 그것도 없으면 "보스"를 쓴다(`ResolveName`). 이름 글자는 Galmuri11 12px·크림색(1, 1, 0.86)·그림자, 이름 상자 높이 12→14px, 체력바 위치 2px 아래(root 높이 45px). 체력바 에셋·채움 색·피해 잔상·숫자 숨김·Pause·재시작 처리는 그대로다.
- **이름 결정(2026-11-10):** 1차 `철쇄 집행관`·2차 `영혼 감찰관`·최종 `영혼 사냥꾼`. 체력바는 등장 컷씬 종료 후 전투 시작과 함께 표시한다. 기존 B 보스 데이터의 이름 변경·Main 반영은 별도 통합 작업이다.
- **범위 밖:** 시안에는 상단 시간 아래 "다음 보스" 칸이 없지만 이번에는 기존 HUD를 바꾸지 않았다(보스 생존 중 숨길지 미정). 시안의 나머지 HUD(생존 시간 표기, 코인·처치 칸 모양, 슬롯 바 프레임)도 이번 범위가 아니다.
- **검증:** Unity 6000.0.82f1 batch. EditMode `SoulShift.UI.BossHealth.EditorTests` 5/5(신규 2개: `ResolveName` 우선순위, Prefab의 이름 3개·글꼴·색). 실제 Main PlayMode `Main_AllBossesDamageOverlapPauseReenableAndReset` 1/1 통과: 세 보스의 이름이 번호별 한글 이름과 일치하도록 기대값을 고쳤고(기존은 영어 `DisplayName`), 이름·체력바가 기존 HUD 글자와 겹치지 않는 검사도 통과했다. 프리팹 재생성 후 640x360 렌더로 세 보스의 이름·채움 색·잔상도 확인했다(`Docs/Images/BossHealthHUD/names_0~2.png`, 체력바 영역만 그린 이미지). 전체 EditMode·PlayMode 회귀는 실행하지 않았다.
- **PR 순서:** #308(체력바 본체) 병합 후 이 변경을 병합한다.

### BGM 크레딧 화면 (#322, 2026-11-10)

> 2026-11-17 #518에서 CREDITS 버튼·`CreditsPanel`·`CreditsView`를 없애고 같은 출처 글자를 설정 화면 BGM 분류(`BgmCredits`)로 옮겼다. 아래는 당시 기록이다.

- **변경:** 시작 화면에 CREDITS 버튼(START·SHOP 아래, QUIT 위)을 추가하고, 누르면 `CreditsPanel`(`CreditsView`, 정렬 95)이 열려 BGM 7곡 곡명, Kevin MacLeod (incompetech.com), CC BY 4.0, 라이선스 주소를 보여 준다. BACK 버튼이나 ESC로 닫고 선택은 CREDITS 버튼으로 돌아간다. 시작 화면(START)에서만 열리며 게임 상태·일시정지는 바꾸지 않는다(`CreditsView.CanOpen`). `GameScreenBuilder.BuildCreditsPanel`·`ConnectCredits`, `MainSceneBuilder`(패널 생성·연결·검사)로 만든다.
- **곡 목록 출처:** #316의 `Audio/Bgm/ATTRIBUTION.md` 7곡과 #283 청음 목록. #316이 병합되기 전이라 이 저장소에는 그 파일이 아직 없고, 곡이 바뀌면 `CreditsView.Tracks`를 같이 고쳐야 한다.
- **Main:** 시작 화면이 바뀌어 `Create Main Scene`으로 다시 만들고 `Apply Map Mood To Main`을 이어서 실행했다(패널 Prefab 5개 내부 ID 변경, `CreditsPanel.prefab` 신규).
- **검증:** Unity 6000.0.82f1 batch. EditMode 전체 1076/1076(신규 2: 곡·라이선스 글자, 시작 화면에서만 열림), PlayMode 4/4(신규 `CreditsViewPlayModeTests`: 실제 Main에서 버튼으로 열기·BACK·가상 ESC로 닫기·게임 중에는 열리지 않음, 체력바·맵 테마 기존 테스트), 640x360 캡처 `Docs/Images/Credits/`.
- **NOT_RUN:** 실제 키보드·마우스 조작, Windows 빌드와 최종 제출물에서의 표시 확인(#322 완료 조건), 결과 화면에서의 크레딧(이번 범위는 시작 화면).

### 보스 능력치 유지·플레이 후 조정 결정 (AD-B01·AD-Q03, 2026-11-10; 변경 이력 #285)

- 사용자 결정: 현재 능력치·크기·충돌 범위·자체 공격 패턴·주기를 유지하고 플레이 후 조정한다. 목표 처치 시간 60~90초는 시험 기준이다.
- 변경 전 → 후: 1차 중간 HP 300→900·공격력 15→20(이속 1.5·주기 1.5 유지), 2차 중간 HP 500→1500·이속 1.8→1.9·공격력 30→35(주기 1.2 유지), 최종 HP 1000→3000·공격력 50→60(이속 2.0·주기 1.0 유지).
- 목표 처치 시간 측정은 시험 기준 60~90초를 참고한다. 이 값이 확정 밸런스 목표라는 뜻은 아니다.
- 같이 고친 곳: `BossAssetGenerator`의 기본값, `BossDefinitionTests`의 기대값(에셋을 다시 만들 때 값이 되돌아가지 않게).
- 처치 시간 측정 방법(Play 모드): 보유 스킬 수와 레벨·사용 육체를 기록한다. 시작은 전투 시작 후 첫 피해, 끝은 보스 사망 시점이다. 육체 4종을 각각 3회 측정해 평균을 적는다. 일반 적·잡몹 생성과 붕괴는 보스전 중에도 진행하는 조건(2026-11-12 개정)에서 잰다.
- 확인 결과: 실제 처치 시간 측정 `NOT_RUN`(Play 모드 필요). 스킬 보유·성장 조건은 테스트 때 함께 기록한다.
- 보스 보상·체력바·2분 제한 코드는 바꾸지 않았다.

### 적 추적 방식 변경 — AD-Q10 현재 구현 유지 결정 (#291, 2026-11-07 / 결정 2026-11-10)

- 2026-11-10 사용자 결정: 현재 구현된 추적 방식을 유지한다. 장애물에 걸리거나 한곳에 뭉치는 문제가 확인되면 조정한다. 일반 적 4종은 적마다 고정된 우회 각도로 곡선 접근하고, 수렴 거리 안에서는 직선으로 모인다. 보스 3종과 잡몹은 직선 추적이다.
- 생성 즉시 추적·유지(AlwaysChase, 박채연 결정)는 그대로다. 바뀐 것은 접근 경로의 모양뿐이며 추적 해제·재추적 조건은 만들지 않았다. 기절·밀쳐내기·ActionLocked·일시정지·사망·공격 사거리 판정과 맵 경계(벽 충돌) 규칙은 기존 코드 그대로다.
- 구현: EnemyChaseMath(순수 함수, 방향 계산)·EnemyDefinition의 chaseStyle(Straight 기본/Detour)·detourAngleMin/Max(20/55도)·convergeDistance(3). 각도는 GetInstanceID()에서 만들어 적마다 고정이고 부호(좌/우)도 적마다 다르다. 거리가 수렴 거리(공격 사거리보다 작으면 사거리) 이내면 직선, 그 바깥은 거리에 따라 각도까지 서서히 휜다. 각도는 80도 아래로 제한해 항상 대상에 가까워진다. 모든 값은 **임시값**이다.
- **되돌리는 방법:** 4종 에셋(Data/Enemies/Enemy_Warrior·Mage·Assassin·Golem.asset)의 chaseStyle을 Straight(0)로 바꾸면 이전 동작과 같다. 코드 수정은 필요 없다. 다른 행동(포위·거리 유지 등)으로 정하면 EnemyChaseStyle에 값을 추가한다.
- 건드리지 않음: 적 스킬 설치(#290), 보스 수치(#285)·패턴, SpawnDirector, 잡몹 에셋·프리팹.
- 검증 결과: Unity 6000.0.82f1 batch mode, 전체 EditMode 822/822 PASS(신규 EnemyChaseMathTests 10개: 같은 시드 같은 각도, 각도 범위·좌우, 수렴 거리 이내 직선, 직선 설정은 기존 결과와 같음, 에셋 설정) · 전체 PlayMode 641/641 PASS(신규 EnemyChasePlayModeTests 9개: 4종 모두 우회하며 공격 사거리 도달, 6마리가 서로 다른 방향으로 접근, 잡몹 직선, 기절·밀쳐내기 중 추적 안 함, 재설정 후 상태 유지 없음). 실패·스킵 0, 컴파일 오류 0. 기존 EnemyPrefabPlayModeTests·EnemyStatusEffectsPlayModeTests의 9개가 직선 접근(동쪽에서 접근해 Walk_E·Death_E, 밀쳐내기 후 y 위치)을 가정해 처음에 실패했고, 같은 두 묶음은 develop에서 19/19 통과했다. 이 변경 때문이라 해당 테스트의 인스턴스만 직선 정의 복제본으로 고정해 고쳤다(에셋은 그대로). 보스는 프리팹 직접 이동 테스트 없이 에셋의 chaseStyle=Straight만 확인했다. 맵 경계·장애물 옆 접근과 여러 적이 에워싸는 모습의 실제 Play 육안 확인은 `NOT_RUN`.

### 적 추적 차단 연결 지점 — AD-S07 B 쪽 (#296, 2026-11-09)

- **제안, 팀 합의 대기.** C(정원엽)의 답변 댓글이 아직 없어 B 제안 임시안대로 구현했다. 1) 대상은 일반 적 4종이고 보스는 제외 2) 차단 중에는 대상을 향한 이동만 멈추고 사거리 안이면 기존 공격은 계속 3) 끝나면 기존 AlwaysChase 추적으로 복구하며 여러 적·재시작·스킬 상실에서 상태가 남지 않음 4) 기절·밀쳐내기·ActionLocked·timeScale 0은 기존 동작 그대로. 스킬 본체·데이터·수치는 C 몫이라 만들지 않았다.
- **입구(계약):** `SoulShift.Combat.IEnemyChaseBlock`(구현체 `EnemyStatusEffects`). 스킬은 대상 Collider의 부모에서 `GetComponentInParent<IEnemyChaseBlock>()`를 찾아 호출한다. `ApplyChaseBlock(int sourceId, float seconds)`: 0 초과 유한 시간 동안 막는다. 사망·면역·잘못된 인자는 false. 같은 `sourceId`가 다시 걸면 남은 시간이 더 긴 쪽을 따르고, 다른 `sourceId`는 각자 만료되며 모두 끝나야 풀린다. `ReleaseChaseBlock(int sourceId)`: 그 출처만 즉시 해제(스킬 상실 시). `IsChaseBlocked`: 하나라도 남아 있으면 true. `sourceId`는 호출 스킬이 정하는 값이면 되고(예: 시전자 `GetInstanceID()`), 같은 스킬 인스턴스는 항상 같은 값을 써야 갱신·해제가 맞는다.
- **상한(임시, TBD):** 한 번의 지속 시간은 `MaxChaseBlockSeconds`(10초)로 잘려 무한 지속이 없고, 동시 출처는 `MaxChaseBlockSources`(8개)까지다. 시간은 `Time.deltaTime`으로 세므로 일시정지 중에는 줄지 않는다.
- **EnemyBrain2D:** 추적 분기(공격 사거리 밖)에서 방향 계산(`EnemyChaseMath`, 직선·우회) 앞에 차단을 확인해 이동 속도를 0으로 두고 상태를 Idle로 둔다. 풀리면 다음 FixedUpdate부터 바로 추적한다. 공격 사거리 판정·쿨다운, 기절·밀쳐내기·ActionLocked·timeScale 0·사망 처리 코드는 바꾸지 않았다. 차단은 AlwaysChase의 해제 조건이 아니라 일시적 덮어쓰기다.
- **보스 제외:** `EnemyStatusEffects.immuneToChaseBlock`(프리팹 값, 일반 적 기본 꺼짐, 보스 3종 켬, `EnemyStatusEffectsPrefabSetup`도 같은 값). 보스가 받으면 true를 돌려주지 않아 상태가 쌓이지 않는다.
- **정리:** 사망(`Died`)·컴포넌트 비활성(`OnDisable`, 풀·재사용 오브젝트 재활성 포함)·새 런(`EnemyStatusEffectsRunResetBinding`의 `ClearAll`)에서 모든 출처가 지워지고, 사망한 적은 새 차단을 받지 않는다.
- **잡몹(A 영역)은 건드리지 않았다.** 잡몹 프리팹(`Mob_*`)은 일반 적과 같은 기본 프리팹의 변형이라 같은 `EnemyBrain2D`·`EnemyStatusEffects`를 쓰고 `immuneToChaseBlock`은 꺼져 있다. 즉 입구를 호출하면 잡몹도 막힌다(스킬이 호출하지 않으면 동작 변화 없음). 잡몹을 막을지 말지는 A·C·팀이 정할 일이며, 제외하려면 잡몹 프리팹의 `immuneToChaseBlock`을 켜야 하고 그 프리팹은 A 영역이라 이번에 바꾸지 않았다.
- 열린 질문(C·팀 결정): 지속 시간·쿨다운·범위(일정 반경/전체/조준), 이미 발사된 투사체·진행 중 공격 처리, 보스 포함 여부, 대체 타깃(차단 중 적이 어디로 가는지) 처리.
- 검증 결과: Unity 6000.0.82f1 batch mode, 컴파일 오류 0. 전체 EditMode 1040/1040 PASS(신규 `EnemyChaseBlockTests` 19개: 켜기/끄기·겹침·출처별 만료·상한·면역·사망·ClearAll, 브레인의 이동 정지·사거리 안 공격 유지·기절/밀쳐내기/ActionLocked/정지 조합), 종료 코드 0. 전체 PlayMode 692/694(신규 `EnemyChaseBlockPlayModeTests` 17개 PASS: 4종 차단 중 정지·만료 후 재추적, 사거리 안 공격 유지, 지정한 적만 정지, 기절·밀쳐내기 조합 복구, 새 런·사망·재활성 후 상태 없음, 보스 3종 제외, 차단 없을 때 4종 직선·우회 추적 유지), 종료 코드 2.
- PlayMode 실패 2개(`BossPreviewPlayModeTests.Scene_HasCameraLightAndControllerWithAllBossReferences`, `BossRewardPlayModeTests.Bootstrap_CreatesOneGranterPerDirector_NoDuplicates`)는 `BossRewardGranter`가 1개가 아니라 4개로 중복돼 생기는 전체 실행 한정 실패이고, 두 클래스만 따로 돌리면 52/52 PASS다. 이 변경이 `BossRewardGranter`와 닿지 않고, 다른 세션(#293 워크트리, 이 변경이 없는 기준)의 전체 PlayMode 결과에도 같은 2개가 실패했다. 다만 develop에서 직접 대조 실행한 것은 아니다(추정).
- NOT_RUN: 실제 Play 육안 확인(메인 Scene에서 차단 중 적 움직임), 실제 스킬 호출을 통한 확인(C 스킬 본체 병합 후), 우회(Detour) 적이 차단 후 같은 우회 각도로 복귀하는 모습 육안 확인.

### 적 아군 전환 연결 지점 — AD-S06 B 쪽 (#295, 2026-11-10, PR #332 리뷰 반영 2026-11-14)

- **제안, 팀 합의 대기.** 수·지속·타깃·충돌·적대 관계·만료·드롭 규칙이 모두 미정이라 B는 연결 지점만 만들었다. 스킬 본체·데이터·수치는 C 몫이라 만들지 않았다. 아래 수치는 임시(TBD)다.
- **입구(계약):** `SoulShift.Combat.IEnemyAllyConversion`(구현체 `EnemyStatusEffects`). 스킬은 대상 Collider의 부모에서 `GetComponentInParent<IEnemyAllyConversion>()`를 찾아 `ConvertToAlly(int sourceId, float seconds)`를 부른다. 사망·면역·잘못된 시간·동시 상한 초과는 false. `ReleaseAlly(int sourceId)`는 그 출처만 해제하고, `IsAlly`는 하나라도 남아 있으면 true.
- **동작:** 아군은 ① 플레이어를 타깃·피해 대상으로 삼지 않고 ② 켜져 있는 가장 가까운 비아군 적(자신·아군·사망 제외)을 타깃으로 삼아 기존 사거리·쿨다운으로 근접/원거리 공격한다. 대상이 없으면 대기하고 플레이어를 쫓지 않는다. 원래 `target`은 건드리지 않아 풀리면 바로 플레이어 추적으로 돌아간다. 원거리는 발사 순간의 아군 여부를 투사체에 고정한다.
- **대상 판정 위치와 잡몹 한정(리뷰 P2, 박채연·박서현 반영):** 판정은 `EnemyStatusEffects.immuneToAllyConversion`(프리팹 필드)이 한다. `Enemy_Warrior` 프리팹이 켜고(Mage·Assassin·Golem·Mob_ShadowA·보스 3종은 모두 Warrior 변형), `Mob_ShadowA`만 override로 끈다(보스 3종은 override로 켠 채 유지). 그래서 일반 적 4종과 보스 3종은 `ConvertToAlly`가 false, 잡몹만 true다. `EnemyStatusEffectsPrefabSetup`도 같은 값을 만든다. **타 담당 파일 수정:** `Enemy_Warrior.prefab` 1줄(필드 추가)과 `Mob_ShadowA.prefab` override 1개(A 영역, 고쳐야만 "잡몹 한정"이 동작해서 최소 변경). 기본값은 꺼짐이라 호출자가 없으면 기존 동작은 같다.
- **자동 스킬 방어(리뷰 P1, 정원엽 반영):** 자동 스킬의 대상 레이어는 플레이어라 아군이 쏘면 플레이어가 맞는다. `EnemyStatusAwareSkillSource`가 아군인 동안(그리고 해제 후 Update가 정리하기 전까지) `CanSimulate`와 `CanStartNewCast`를 모두 거짓으로 해 새 시전·쿨다운·이미 날아간 효과의 진행을 멈추고, 아군 상태가 바뀌는 순간 `RequestReset`으로 비행 중 투사체·장판·경고를 정리한다. 해제·만료·사망·새 런 뒤에는 기존 정책으로 돌아간다. 면역이 풀린 적(잘못된 호출·후속 규칙 변경)이 전환돼도 플레이어에게 피해가 가지 않게 하는 이중 방어다.
- **#330 §16과의 차이(#365로 넘김):** §16은 "아군 잡몹이 일반 적·적 잡몹·보스도 공격, 일반 적·적 잡몹도 아군 잡몹을 공격(보스의 대상은 플레이어 유지), 전환 대상은 화면 안 잡몹, 아군 상태로 죽어도 기존 잡몹 드롭"이다. 이 PR은 ① **비아군 적은 아군을 공격하지 않는다**(계속 플레이어를 노림) ② 아군이 보스를 공격하는지 ③ 화면 안 대상 제한 ④ 아군 사망 드롭은 구현하지 않았다. 적이 아군을 공격하는 규칙과 아군 행동 전반은 이슈 #365의 몫이다. "잡몹만 전환"은 이 PR에서 맞췄다.
- **상한(임시, TBD):** 지속 `MaxAllySeconds` 30초로 잘림, 동시 아군 `MaxConcurrentAllies` 16, 적 하나당 출처 `MaxSourcesPerEnemy` 8. 시간은 `Time.deltaTime`이라 일시정지 중 줄지 않는다.
- **정리:** 사망·컴포넌트 비활성·새 런(`ClearAll`)·만료에서 원복한다.
- 열린 질문(C·A·팀 결정): 수·지속·쿨다운, 대상 지정 방식, 아군끼리·아군과 플레이어 충돌, 적이 아군을 공격할지(#365), 만료 시 처리, 아군 사망 드롭·시체.
- 참고(미해결): 몸집이 큰 적(골렘)은 콜라이더 때문에 근접 아군(사거리 0.8)이 사거리 안으로 못 들어가 공격하지 못할 수 있다. 일반 적끼리의 충돌 규칙이 정해질 때 함께 봐야 한다.
- 리뷰 반영 후 검증(Unity 6000.0.82f1 batch, develop `702b954` 병합 상태): 전체 EditMode 1098/1098 PASS, 종료 코드 0. 전체 PlayMode 751개 중 593 PASS·실패 156·보류(Inconclusive) 2·스킵 0, 종료 코드 2. 실패 156개는 이 변경을 임시로 치운 같은 HEAD의 PlayMode(748개 중 592 PASS·실패 156, 종료 코드 2)와 같은 클래스·개수이고 Boss·Mage 투사체 등 전체 실행에서만 나는 선행 실패다(`EnemyAllyConversionPlayModeTests.RangedAlly_ProjectileSkipsPlayer_HitsNonAlly` 포함, 새 PR 변경과 무관). develop 자체와의 직접 비교는 아니다. 신규: 잡몹 성공·일반 적 4종 거부, 자동 스킬 설치 마법사(면역을 시험에서만 해제)의 아군 중 플레이어 무피해·만료/해제/새 런/사망 뒤 복귀. 이 신규 테스트와 `EnemyAllyConversionPlayModeTests`·`EnemyMageProjectilePlayModeTests`만 따로 돌리면 33/33 PASS, 전체 실행에서는 마법사 공격이 안 나가는 선행 실패 때문에 대조군 2개가 Inconclusive가 된다.

#### 정신 지배된 잡몹의 아군 행동 (#365, 2026-11-14, 제안, 팀 합의 대기)

#332 위에서 시작한 브랜치다. #332는 아군이 플레이어 대신 가장 가까운 비아군 적(보스 포함)을 근접·원거리로 공격하고 플레이어에게 피해를 주지 않게까지 만들어 두었고, 아군 상태로 죽어도 `Died`는 그대로 한 번 나가 `MobDropOnDeath`의 기존 잡몹 드롭 규칙을 따른다. #365는 남은 한 가지, **비아군 적(보스 제외)이 아군을 공격하는 규칙**을 더한다: 살아 있는 아군 중 가장 가까운 것이 플레이어보다 엄격히 가까우면 그 아군을 노리고(근접·원거리 모두, 같은 편 적은 투사체가 통과), 아니면 기존대로 플레이어를 노린다. 보스는 `BossMeleeDamageAdapter`가 켜질 때 `EnemyBrain2D.TargetsAllies`를 꺼서 아군이 가까워도 계속 플레이어를 노린다. 임시값(TBD): "플레이어보다 가까울 때만 아군을 노린다"는 기준, 탐지 범위는 기존 `EnemyDefinition` 값 그대로, 아군이 받는 피해는 해당 적의 기존 공격 피해량. 이 PR에서 하지 않은 것: "전환 대상은 화면 안 잡몹" 제한은 전환을 호출하는 스킬(C)의 대상 선택이라 B 코드에 넣지 않았고, 아군 사망 시 별도 드롭·시체 규칙은 만들지 않았다(기존 드롭 유지). 처치 수 집계(D, `RunKillCounter`)는 이 브랜치에 아직 없고 열린 PR #384에 있다. 거기서는 사망 주체·아군 여부와 관계없이 모든 적 사망 이벤트를 세므로 아군이 죽어도 처치 수가 오른다. 그대로 둘지는 D와 병합 후 정할 사항이다.
- NOT_RUN: 실제 Play 육안 확인(메인 Scene), 실제 스킬 호출을 통한 확인(C 스킬 본체 병합 후), 일시정지·게임 오버 중 원복의 육안 확인.

### 보스별 숲 맵 테마 (#279, 2026-11-06)

- **담당·범위:** D — 박서현. 최신 develop `7d2e8214` 기준 `design/279-boss-map-themes`에서 작업. 공용 Scene·Prefab과 다른 담당 전투 코드는 변경하지 않고 `BossMapThemes.prefab`으로 제공한다. 메인 Scene 최종 배치는 담당자가 직접 한다.
- **구현·결정:** 집행관(0)=철쇄의 숲, 감찰관(1)=감시의 숲, 사냥꾼(2)=영혼의 성소. 원본 시트 3장, 32 PPU 분리 소품 48개, 테마 설정 3개. 테마는 바닥색·장식만 바꾸고 이동 경계와 장애물 충돌은 유지한다. 등장 연출 뒤 보스 자리에서 원이 퍼지며 테마가 바뀐다. 중간 보스 처치 시 쓰러진 자리에서 같은 방식으로 원래 숲을 복구한다. 보스는 정상 진행에서 겹치지 않는다. 처치 제한·보스전 정지 정책은 2026-11-10 #329로 정식 결정됐다.
- **보존 기준:** 전역광 RGB (0.5, 0.62, 0.78), 강도 0.24 및 현재 MapMoodVolumeProfile/플레이어 빛/랜턴/시야 효과를 사용한다. 새 Light2D나 Volume은 추가하지 않는다.
- **공개 연결:** `BossDirector.BossSpawned/BossDefeated`, `GameFlow.StateChanged/RunResetRequested`를 구독한다. 늦은 활성화·재활성화는 `EnemyLifecycle2D.Definition`, `Health.IsAlive` 읽기로 보완한다. 상대 시스템 코드는 수정하지 않는다.
- **자동 검증:** 새 EditMode 10/10 통과(중첩 보스 정책, 경계 확장·들쭉날쭉함·끝 색 정확성, 보스 위치에서 퍼지고 죽은 위치에서 돌아오는 방향, 테마별 번호·분리 소품·32 PPU·Point 설정, 원본 타일색/플래그/켜짐 상태 복원, 조명/충돌 유지, 중심 피벗·뒤집힘·크기 조정 정렬). 새 PlayMode 1/1 통과(실제 Main 보스 생성·피해에 따른 처치 이벤트, Pause, 중첩 보스 중 재활성화, 앞 보스 테마 복귀, 전환 중 GameOver 및 새 런 복원). 독립 정책 검사 12항목 통과. 전체 기존 테스트 회귀는 실행하지 않았다.
- **화면 확인:** 현재 Main을 저장하지 않고 기존 카메라·조명·후처리로 기본 숲/집행관/감찰관/사냥꾼 PNG를 렌더링하여 로컬 `reports/BossMapThemes`에 저장했다(저장소에는 올리지 않음). 소품·바닥색 차이와 기존 어두운 밝기 유지를 확인했다. 실제 그래픽 Play에서 움직이는 전환의 체감은 담당자 확인이 남아 있다.
- **사용:** `Assets/_Project/Art/Map/BossThemes_v1/README_KO.md`. Main에 전용 Prefab 한 개 배치 후 MapBounds/BossDirector/GameFlow 참조를 지정한다(비워 두면 시작 때 검색). `Tools > SoulShift > Map > Boss Themes > Preview`에서 보스 선택/Restore Forest로 빠르게 확인한다. 프리뷰 상태에서 Scene을 저장하지 않는다. 배치 후 TC-17~22의 보스 시간·Pause·재시작·카메라를 직접 확인한다.
- **필드 확장으로 변경 (2026-11-07):** 타일 무작위 뒤집기를 연출 시안 영상의 "포탈 개방 → 보스 등장 → 필드 전개" 흐름으로 바꿨다. 포탈은 B의 등장 FX를 그대로 쓰고 맵은 등장이 끝난 뒤 퍼진다(등장 중 반지름 -1 확인). 테두리는 조명을 받지 않는 `BossFieldRim.mat`(Sprite-Unlit)의 LineRenderer 빛 1줄+그림자 3겹이며, 타일 전환과 같은 경계 함수(`BossMapThemePolicy.EdgeOffset`)를 쓴다. 테두리 색은 테마 에셋 `rimColor`(집행관·감찰관 보라, 사냥꾼 청록). 검증: 임시 사본에서 EditMode 10/10·PlayMode 1/1, 실제 Main Play 캡처(등장 1.0초 동안 반지름 -1, 1.6초 3.8·2.0초 7.5·2.5초 13.9유닛, 소품 교체 확인). 실제 에디터 Play 체감은 담당자 확인이 남아 있다.
- **필드 효과 보강 (2026-11-07):** 연출 시안처럼 테두리를 픽셀 부스러기 띠 텍스처(`Fx/boss_field_rim.png`, 32×12, 흰색은 테마 색으로 물듦)로 바꾸고, 필드 안에 빛 알갱이 40개가 화면 안에서 반짝였다 사라지게 했다(`BossFieldSparkles`, 프레임 `Fx/boss_field_spark_0~3`). 어두운 띠의 타일 계단이 덜 보이게 edgeShade 0.55→0.75. 바닥은 그대로. 검증: 임시 사본 EditMode 10/10·PlayMode 1/1, 실제 Main Play 캡처(보스 거리 4로 낮춘 상태에서 포탈→등장→테두리 확장→반짝이 40개 표시).
- **보스별 색감 (2026-11-07):** 바닥 곱하기만으로는 초록이 남아 보스 색이 안 드러나서, 경계 원을 따라가는 반투명 필드 색 층(`BossFieldOverlay`, Sprite-Lit `BossFieldTint.mat`)을 추가했다. 집행관=핏빛 빨강·불씨 테두리, 감찰관=진보라, 사냥꾼=검정·청록 테두리(테마 `fieldColor`·`rimColor`, 임시 연출값). 보스가 바뀔 때 바깥쪽은 이전 보스 색이 남는다. 검증: 임시 사본 EditMode 10/10·PlayMode 1/1, Main Play 캡처(세 보스 필드 색 확인).
- **미정·남은 확인:** 중첩 보스 시 최고 생존 번호 우선은 `BossMapThemePolicy`에 격리한 임시 정책이다. 등장 후 대기 0.15초·시작 반지름 1.2·속도 4·가속 8·들쭉날쭉 1.1·어두운 띠 2/0.75·테두리 0.375/그림자 1.5·반짝이 40개/1.2초·장식 24개와 바닥색·테두리 색은 Inspector 연출 초깃값이다. 연출 시안은 필드 안이 어두운 벽돌 바닥으로 완전히 바뀌지만, 사용자 결정으로 지금 형태(숲 바닥에 `groundTint` 곱하기)를 유지하고 바닥만 약 25% 더 어둡게 했다: 집행관 (0.72, 0.65, 0.59), 감찰관 (0.68, 0.62, 0.74), 사냥꾼 (0.62, 0.72, 0.75)(임시 연출값). 메인 수동 배치·저장, 어두운 구간 가독성, 장식 문양과 공격 예고의 구별, 이동 중 전환 체감은 직접 확인한다. 맵 공격 피해/보스 스탯/타이머/스킬은 범위 밖이며 필요한 공격 인터페이스는 B — 최호석과 별도 연결한다.


### 숲 맵 분위기 조정 (#271, 2026-11-05)

- 기획서 그림 4에 가깝도록 화면을 어둡게 하고 플레이어 주변을 밝혔다. 흙 면적은 그대로 두고 조명만 바꾸기로 결정했다(맵 재생성 없음).
- 값은 모두 **임시값**이며 Inspector에서 조정한다: 전역 조명 (0.5, 0.62, 0.78)·0.24(기존 (0.6, 0.7, 0.82)·0.6), 플레이어 빛 (0.95, 1, 0.9)·0.86·반경 1.5~8.5, 청록빛 (0.35, 1, 0.95)·0.45·반경 2.4, 횃불 2.55·랜턴 2.1·버섯 1.05(기존의 1.5배), 대비 +12·채도 +8(`ScriptableObjects/Map/MapMoodVolumeProfile.asset`).
- 플레이어 빛은 Main의 Player 인스턴스 자식(`PlayerLight`·`PlayerSoulGlow`)이라 `Player.prefab`은 바뀌지 않는다. 전역 조명과 소품 빛은 맵 Prefab·Props Prefab·`ForestMapSettings`를 같은 값으로 맞췄다.
- `Tools > SoulShift > Main > Apply Map Mood To Main`으로 이미 있는 Main에 다시 적용한다. `Create Main Scene`도 같은 구성을 만들고 `Validate Main Scene`이 검사한다.
- 밝기(0~1, HUD가 있는 위아래 제외, 횃불 근처 Main 화면): 중심·중간·바깥쪽·가장자리가 0.40·0.30·0.20·0.13이다. 기획서 그림 4는 0.42·0.26·0.19·0.08, 변경 전은 0.26·0.27·0.26·0.25다.
- 맵 Prefab을 쓰는 다른 테스트 Scene(ForestMapTest·SpawnTest 등)은 플레이어 빛 없이 어두워진다.
- 남은 일: 직접 플레이로 어두운 영역의 적 식별, HUD 색 변화 없음 확인. 나무·소품 밀도는 범위 밖이다.

### 신규 스킬 기획 반영과 미정 수치 (2026-11-06)

- `01_GAME_SPEC.md` §9.2와 PDF v2.7 스킬 확장 개정 초안에 신규 8종의 이름·효과 방향을 반영했다. 기존 12종에 추가해 육체별 5종·총 20종을 목표로 하며 구현 완료 기록이 아니다.
- 결정됨(2026-11-10): 기존 12종의 플레이어 성장표는 시험 초기값으로 채택, 신규 8종의 발동·주기·지속·주요 수치·예외, 영혼 상태 발동, 직접 빙의 시 회복 장막을 제외한 신규 한시 효과 종료, 정신 지배의 무작위 대상 선택, 육체별 만렙 제외 후 최대 5종 후보 제시/추첨 없음/후보 0개 코인 100. 상세는 `01_GAME_SPEC.md` §9·§16과 #289~#299를 참조한다.
- 후속: 기존 12종과 신규 스킬 밸런스를 실제 플레이로 조정하고, 정하지 않은 구현 세부(예: 거석 폭주 밀쳐내기 강도)를 확정·검증한다. 관련 AD-Q08~12 구현·QA 연동은 합의 기록과 구분한다.
- 수치 확정 전에도 효과 기획을 기록한다. 기존 §9.1의 5레벨 수치는 현재 MVP 기준으로 보존하고 새 10레벨 수치로 임의 환산하지 않았다. 관련 구현 때 데이터·카드 설명·QA 기준을 함께 변경한다.
- PDF는 v2.7 개정 본문 6쪽 뒤에 v2.6 원문 35쪽을 참고 이력으로 보존한다. 이번 개정은 스킬 범위이며 기존 원문을 현재 코드와 모두 일치시킨 전면 개정이 아니다.
- 확인: 문서·PDF 텍스트/레이아웃 점검. 코드·에셋·Scene·Prefab 수정 및 Unity 실행 없음.

### 스킬 선택 카드 설명 플레이어용 문구 교체 (2026-11-03)

- #226 확인 사항 (1) 대응. 12종 `SkillDefinition`의 레벨별 `description` 60개를 개발용 문구(`— 기획서 v2.6 초기값`, `Lv1: 거석 투척`, `밀쳐내기 요청 거리` 등)에서 플레이어용 문구로 바꿨다. 카드가 이름·레벨을 따로 보여주므로 설명에는 이름·레벨을 넣지 않는다. Lv1은 기본 효과와 주기, Lv2~5는 그 레벨에서 늘어나는 점(개수·관통·둔화·기절 시간 등)을 적는다. 효과 수치·아이콘·ID는 바꾸지 않았다.
- 문구에 주기·개수·둔화율·기절 시간이 들어가 있으므로 **밸런스 수치를 바꾸면 같은 에셋의 `description`도 함께 고쳐야 한다**.
- 확인: 설명 칸(78x46px, Galmuri7 8px)에 macOS 글꼴 측정으로 60개 모두 3줄 이하. 다른 테스트가 `description` 문구에 의존하지 않음. Unity 실제 카드 렌더링·Main 육안은 `NOT_RUN`.
- (2) 육체→육체 직접 빙의에서도 선택 화면을 여는 현재 동작이 의도한 동작으로 확정(2026-11-03). 01 §6 직접 빙의 절에 문구를 추가했다. 코드 변경 없음.

### 육체 4종 능력치 재조정 (#251, 2026-11-03)

- 빙의 육체 4종의 체력·이동속도·1타 피해·공속을 `Body_*.asset`에서 다시 정했다. **#242(최대 HP 두 배)의 값을 대체한다.** 전부 **임시값(TBD-13), 팀 합의 대기, A 확인 필요**다.
- 이전 값 → 새 값(HP / 이속 / 1타 피해 / 공속): 기사 200/3/10/10 → 150/5/12/8, 마법사 200/2.1/7/13 → 150/5/8/12, 암살자 140/3.9/15/5 → 120/6/10/10, 골렘 300/1.5/15/5 → 180/4/10/10.
- 기준 계산식: 각 육체의 **환산 합계를 40**으로 맞췄다. HP는 15로 나누고(150→10, 120→8, 180→12), 이속은 2배 하고(5→10, 6→12, 4→8), 1타 피해와 공속은 그대로 더한다. 기사 10+10+12+8, 마법사 10+10+8+12, 암살자 8+12+10+10, 골렘 12+8+10+10으로 모두 40이다. 이 식은 기획서에 없는 제안이다.
- 영향: 적 `Enemy_*.asset`은 그대로라 같은 종류의 적과 육체 수치가 갈라진다(적 이속 기사 2·마법사 2.1·암살자 3.9·골렘 1.5, 육체 이속 4~6). 영혼 이속(4)과 같거나 더 빠른 육체가 생기고 일반 적을 모두 따돌릴 수 있다. 보스 보상 HP(30·50)와 물약(5)의 최대 HP 대비 비중도 바뀐다. 적 수치를 함께 바꿀지는 B와 협의 후 정한다.
- 01 §8 문구를 이 값으로 고쳤다. 아래 #242 절과 TBD-13 행·육체별 절의 "HP×10" 환산은 당시 값이며 이 절이 현재 값이다.

### 육체 최대 HP 두 배 상향 (#242, 2026-11-03)

- 플레이 피드백으로 `Body_*.asset`의 `maxHp`를 기사·마법사 100→200, 암살자 70→140, 골렘 150→300으로 올렸다(밸런스 임시값, A 확인 필요). 적 체력과 영혼 제한 시간은 그대로다. 보스 HP 보상·물약처럼 고정량인 회복과 화면 흔들림의 강한 피격 기준(최대 HP의 20%)은 값을 바꾸지 않아 상대적으로 약해진다.

### 붕괴 시간 1분 단축 (#270, 2026-11-05)

- 육체 붕괴 시간을 약 2분에서 약 1분으로 줄였다(임시값, Inspector에서 조정). 모든 Scene을 맞추기 위해 `Player.prefab`, `PlayerCombatTest`, `CollapseSystem` 기본값을 60초로 바꿨고 Main은 값을 덮어쓰지 않는다. `Validate Main Scene`이 60초인지 검사한다. `HUDTest`는 전환을 빨리 보려는 테스트용 10초를 유지한다.
- 시야 반경은 시간이 아니라 붕괴 `Value`로 계산하므로 1분에 자동으로 맞춰진다. 구간별 유지 시간은 절반이 된다.
- 완전 암전: 붕괴 10~1에서 반경을 3.5에서 -2.25(`-edgeSoftness/2`)까지 줄이고 1 이하는 유지한다. 반경 추종 지연이 있어 0이 아니라 1(`BlackoutCollapseValue`)에서 목표에 닿게 했다. 마지막 약 0.5초는 플레이어도 보이지 않고 그 사이 피격될 수 있어 체감 확인이 필요하다. HUD는 마스크 위라 계속 보인다.
- 전환 페이드: `CollapseVisionMask`가 빙의(영혼→육체, 육체→육체)와 자발 이탈에서 0.1초 어두워졌다가 0.3초 밝아지고, 붕괴 0은 검은 화면에서 0.3초 밝아진다(Inspector `fadeRiseSeconds`·`fadeFallSeconds`, 임시값 TBD-08). 실제 시간으로 진행해 선택 화면 정지 중에도 끝나고, 새 런 초기화에는 적용하지 않는다. 셰이더에 `_Fade`를 추가했고 Main·Prefab은 바꾸지 않았다.
- 확인: Main batch 실시간 실행에서 붕괴 91.67·반경 10.91(5초), 붕괴 50·반경 7.05(30.00초), 붕괴 0·영혼 전환(60.00초), `Validate Main Scene` 통과, EditMode 796/796. 적 생성을 끄고 `EnterBody`로 직접 빙의해 측정했다.
- 확인(마스크 머티리얼 실제 렌더, 플레이어 위치·화면 모서리 불투명도): 붕괴 0.2(59.88초)에서 둘 다 1.000, 전환 첫 프레임 1.000, 0.15초 뒤 0.243, 0.4초 뒤 마스크 꺼짐. 빙의는 0.05초 0.251·0.10초 0.984·0.60초 0. 좁은 시야(반경 4.33) 자발 이탈은 첫 프레임에 모서리 1.000 유지로 번쩍임 없음. 선택 화면 정지(timeScale 0) 중에도 0.65초 뒤 0, 새 런 초기화 페이드 없음. 값은 블렌드 때문에 어둡기의 제곱이다.
- 미실행: 화면 육안 확인과 플레이 체감(HUD를 포함한 전체 화면), 실제 E 키 빙의와 선택 화면이 함께 나올 때의 모습, PlayMode 전체. 기획서 PDF의 2분 표기가 있다면 함께 고쳐야 한다(미확인).

### 효과음 크기 맞춤 (#255, 2026-11-03)

- UI·결과음과 획득음의 실제 재생 크기가 약 24dB 달랐다(원본 차이 14dB + 재생 볼륨 0.8 대 0.25). 원본 WAV는 그대로 두고 재생 볼륨으로 약 -20에 맞췄다. 값은 **임시값(TBD-12)** 이며 BGM 음원이 정해지면 다시 조정한다.
- 크기는 K-weighting을 적용한 최대 400ms 구간 에너지(BS.1770 방식의 근사, 0.08초처럼 더 짧은 소리는 소리 길이 기준)에 재생 볼륨을 더한 계산값이다.

| 효과음 | 원본 크기 | 볼륨 전→후 | 재생 크기 전→후 |
| --- | ---: | ---: | ---: |
| 버튼 이동 | -5.1 | 0.8→0.18 | -7.0→-20.0 |
| 버튼 확인 | -5.9 | 0.8→0.18 | -7.8→-20.8 |
| 버튼 취소 | -5.0 | 0.8→0.18 | -6.9→-19.9 |
| 클리어 | -5.2 | 0.8→0.18 | -7.1→-20.1 |
| 게임 오버 | -6.0 | 0.8→0.18 | -7.9→-20.9 |
| 코인 획득 | -19.1 | 0.25→0.9 | -31.1→-20.0 |
| 물약 획득 | -19.7 | 0.25→0.9 | -31.7→-20.6 |

- 위치: `MenuCursor`·`ResultScreenView`의 `volume` 기본값과 패널 Prefab 5개. 획득음은 C의 Prefab 원본을 수정하지 않고 `MainSceneBuilder.PickupSfxVolume`으로 Main 인스턴스에서만 덮어쓴다(`Validate Main Scene`이 확인).
- 확인: Main의 저장 값 확인, `Validate Main Scene` 통과, EditMode 704/704 `PASS`(develop의 `BossRewardPlayModeTests` 159행 컴파일 오류를 이 실행에서만 임시로 막음). 소리를 직접 들어 보는 확인은 `NOT_RUN`. 공격·피격·보스 등 나머지 효과음은 음원이 없어 이번 대상이 아니다(FR-W06).

### Main Scene 스킬 선택 UI·자동 스킬 12종·드롭 획득 통합 (#226, 2026-11-03)

- 배경: C가 최신 develop 기준으로 확인한 결과 인벤토리·스킬 상실·HUD만 Main에 연결되어 있었다. `MainSceneBuilder`에 아래를 추가하고 Main.unity를 다시 만들었다(A·B·C 코드와 공용 Prefab 원본은 수정하지 않음).
- **선택 후보**: 플레이어에 `PlayerSkillSelectionBinding`을 추가하고 `BodySkillCandidates_All.asset`(4개 육체 통합)을 연결했다.
- **자동 스킬**: 플레이어에 `PlayerAutoSkillSource`(GameFlow·MapBounds 연결)를 두고 `PlayerAutomaticSkills.prefab` **하나만** 플레이어 아래에 배치했다. 루트 `AutoSkillSetBinding`의 Inventory·Source는 같은 플레이어, Target Layers는 `Enemy`다(0이면 연결되지 않으므로 정적 검사가 확인한다).
- **선택 UI**: `SkillSelectionPanel.prefab`을 Canvas에 배치하고 GameFlow·선택 Binding을 연결했다. `RunInventoryReset.selection`도 같은 Binding이라 새 런에서 선택 세션과 인벤토리가 함께 초기화된다.
- **코인 보상**: `SkillSelectionController`가 `wallet.TryAdd`를 직접 부르지 않고 C 세션의 `HasCoinReward`·`EmptyCandidateCoinReward`·`TrySelectCoinReward(sessionId, wallet)`를 쓴다. 컨트롤러에 따로 있던 `emptyCandidateCoinReward` 필드는 지급량이 두 곳에서 어긋나지 않게 제거했다(지급량은 `PlayerSkillSelectionBinding`의 값). 후보가 비었어도 코인 보상 대상이 아니면(원본 후보 목록이 빈 경우) 지급 없이 경고하고 화면을 닫는다. 지갑이 없거나 지급이 거절되면 정지된 채 갇히지 않도록 그 세션의 화면을 닫고 경고한다.
- **드롭**: 직접 만들던 `DropSystem` 대신 `DropSystemWithFeedback.prefab`(Item Prefab·획득 파티클·효과음 포함)을 배치했다. `DropCollector`는 Scene에서 Drops·Wallet·Source·카메라(Sleep)를 연결한다. 새 런 초기화(`RunInventoryReset`)가 `DropSystem.ResetForNewRun`에 이어 `DropCollectionFeedback.ResetForNewRun`도 부른다. `SfxPauseGate`(신규, `Core`)가 PAUSE 동안 획득음 AudioSource를 멈추고 재개한다.
- **임시값(TBD-12, 팀 합의 필요)**: 자석 반경 3·속도 8·획득 거리 0.5·Sleep 여유 2는 획득이 동작하도록 정한 값이며 `MainSceneBuilder` 상수(Main의 `DropCollector` Inspector)에서 바꾼다. SFX 믹서는 프로젝트에 없어 연결하지 않았고 AudioSource 볼륨은 C의 초기값(0.25)이다.
- **남은 연결(다른 담당 확인 필요)**: 물약은 A의 회복 수신기(`PlayerPotionReceiver`, PR #233으로 develop에 들어옴)를 Main의 Player에 붙이고 `DropCollector`에 연결하기 전까지(D 후속) 이동·획득되지 않는다. 최대 HP에서 물약을 소비할지는 TBD-07로 미정이다. 적 사망 → 드롭 생성은 잡몹만 A의 `MobDropOnDeath`로 연결되어 있다. 4종 적은 드롭하지 않고 보스는 드롭 대신 처치 즉시 지급한다(코인 #234, HP `Heal` 연결 #245, B 임시 결정 PR #224). 남은 것은 D의 `BossRewardGranter` Main 배치(`MainSceneBuilder`에 없음)와 `PlayerPotionReceiver` 부착이다.
- 확인(임시 worktree batch mode, 임시 스크립트 삭제, 최신 develop `3bd05ac` 병합 후): 가상 키보드·마우스 입력을 InputSystem에 넣어 실제 Main을 돌린 검사 52/52 `PASS`, Console 오류·예외 0. 시작 버튼 클릭 → PLAY / 시체에 실제 E → 선택 화면·`Selection` 정지·시간과 붕괴 정지·해당 육체 후보 3장과 아이콘·선택 중 ESC 무시 / 카드·확인 클릭으로 획득 / 직접 빙의 후 스킬 유지 / 시체 없을 때 E → 영혼·스킬 1개 상실 / 같은 스킬 Lv2 성장 / 10칸 교체 취소(육체·기존 스킬 유지)·확정 / 후보 Lv5 소진 → 코인 카드, 두 번 눌러도 +100 한 번 / 자동 스킬 피해, PAUSE 중 피해 없음 / 잡몹 실제 사망 → `DropSettings` 드롭 → 자석 획득·파티클·효과음 / `SfxPauseGate`가 재생 중 소리를 멈추고 재개 / 영혼은 획득 안 함 / 자연 스폰 20초(10칸 Lv5) / RESTART 클릭 후 코인·슬롯·드롭·파티클·선택 초기화, 재시작 뒤 빙의·선택 재동작. 선택·교체·코인 화면은 640x360 캡처로 배치 확인. `Validate Main Scene` 통과, EditMode 644/644, PlayMode 350/350 `PASS`. #228 병합 뒤 #212가 들어온 최신 develop `86d60cc`에서 같은 흐름 41/41 `PASS`(52개보다 11개 적다. 어떤 항목이 빠졌는지는 임시 스크립트를 삭제해 이 기록에 남기지 못했다 — 확인 필요). 진동 강하 도약도 Main에서 따로 확인했다: 플레이어가 실제로 이동(최대 1.86)하고 도약 중 이동 드라이버가 꺼졌다가 복구되며 적 HP가 줄고, 플레이어 자신은 피해를 받지 않는다. 가상 입력이라(재현 방법: Play 중 InputSystem에 `Keyboard`·`Mouse` 가상 장치를 추가해 이벤트를 넣고, batch mode에서는 `InputSystem.settings.editorInputBehaviorInPlayMode`를 `AllDeviceInputAlwaysGoesToGameView`로, 백그라운드 동작을 `IgnoreFocus`로 바꿔야 키가 들어간다. 설정은 저장하지 않는다) 실제 장치 입력·에디터 Game View 육안, 소리 청취, 15분 성능, 실행 빌드는 `NOT_RUN`.
- **확인이 필요한 점(이번에 고치지 않음)**: (1) 카드 설명에 `검기 파동 레벨 1 — 기획서 v2.6 초기값` 같은 개발용 문구가 그대로 보인다. 12종 `SkillDefinition`의 레벨별 `description` 데이터이며 플레이어용 문구는 C 담당이다. (2) 육체→육체 직접 빙의에서도 선택 화면이 열린다. 01 §6 직접 빙의 절에는 언급이 없지만 §9.1은 '빙의 성공 때'로 적혀 있어 C의 Binding 동작을 유지했다. 팀 확인 필요. (3) 드롭 정책은 B의 임시 결정(PR #224)을 따른다: 일반 적 4종은 드롭하지 않고, 보스 보상은 처치 즉시 지급하며(#234), 사망 드롭은 잡몹만 생성한다.
- Main.unity와 시작·결과·Pause 패널 Prefab은 생성 도구가 다시 저장해 내부 ID가 바뀌었다(#128과 같은 이유).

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

### Main Scene 보스·드롭 배치와 HUD 보스 진행 (#128, 2026-11-02)

- `MainSceneBuilder`: `BossDirector`(정의 `Boss_Mid1·Mid2·Final`을 RunClock 번호 순서로 연결, 막는 레이어 Obstacle·MapBoundary, 생성 부모 `Bosses`), `Drops` 오브젝트(`DropSystem`·`DropCollector`), 플레이어 인스턴스에 `PlayerDropCollectionSource`(GameFlow 연결)를 배치한다. `RunInventoryReset`에 선택 참조 `drops`를 추가해 새 런에서 `DropSystem.ResetForNewRun()`을 부른다. 정적 검사(`ValidateMainScene`)가 배치·참조·보스 정의 순서를 확인한다.
- `HUDController`: 선택 참조 `bossDirector`. 연결하면 보스 표시 3개가 대기(어두움, 다음 보스는 하늘색) → 등장(빨강) → 처치(금색)로 바뀌고, `RunResetRequested`에서 처음 상태로 돌아간다. 비우면 예전처럼 RunClock 시각만으로 표시한다. 결과 카드의 '처치한 보스'도 같은 `BossDirector`를 연결해 나타난다(#131).
- 확인(임시 worktree batch mode, Main 재생성 후 Play): 18/18 `PASS` — 시작 전 보스 없음, RunClock 300·600·900초 도달마다 보스가 한 번씩 생성되고 이전 보스가 살아 있어도 다음 보스가 생성됨, 생성 보스는 `Bosses` 아래, 중간 보스 처치 시 표시 금색·게임은 계속 PLAY, 최종 보스 처치 시 CLEAR, CLEAR → START → 재시작 후 남은 보스 0·표시 초기화, Console 오류 0. EditMode 전체 309/309 `PASS`. 실제 키·마우스 입력과 육안 확인은 `NOT_RUN`.
- Main.unity와 시작·게임 오버·클리어 패널 Prefab은 생성 도구가 다시 저장해 내부 ID가 바뀌었다(내용은 같음, 함께 커밋해야 Scene 참조가 맞다).
- **남은 연결(다른 담당 확인 필요)** (당시 #128 상태, 이후 #228·#234·#245로 해소, 현재 사실로 한 줄 정리): `Prefabs/Drops/DropItem.prefab`과 코인·물약 `DropDefinition`·`DropSettings` 에셋은 이제 있고, #228로 `DropSystemWithFeedback.prefab`이 Main에 들어가 itemPrefab·자석 수치(반경 3·속도 8·획득 거리 0.5, TBD-12)가 설정됐으며 `MainSceneBuilder`가 itemPrefab 연결을 검사한다(코드 확인). 적 사망 → 드롭 생성은 잡몹만 A의 `MobDropOnDeath`로 연결되어 있고, 4종 적은 드롭하지 않고(기획서 §13.2) 보스는 드롭이 아니라 처치 즉시 지급이다. 보스 `BossDefeated`의 코인 즉시 지급은 #234, HP 회복의 `Heal` 연결은 #245(`Heal` 자체는 #233)로 병합돼 연결됐다. 남은 것은 D의 `BossRewardGranter` Main 배치(`MainSceneBuilder`에 없음, 현재는 자동 생성)와 `PlayerPotionReceiver` 부착(어떤 프리팹·씬에도 없음)이다("B파트 임시 결정 (2026-11-03)" 절 참고). 드롭 획득 후 HUD 코인은 같은 `CoinWallet`을 보므로 지급 즉시 반영된다.

### 화면 흔들림 (#155, 2026-11-02)

- `Core/CameraShake`(FR-W04): 단계 Light·Medium·Heavy·Boss의 지속 시간 0.1·0.2·0.3·0.5초(ST-12 초기 권장값)와 최대 이동 거리(2·3·5·8픽셀)는 Inspector 값이다. 오프셋은 1픽셀 단위로 맞추고 시간이 지날수록 약해진다. 남은 흔들림보다 약한 요청은 무시하고 강한 요청은 덮어쓴다.
- `CameraFollow2D`: 추적 위치(`basePosition`)와 흔들림 오프셋(`ShakeOffset`)을 분리했다. 흔들림이 추적 보간에 되먹임되지 않고, 끝나면 추적 위치로 정확히 돌아온다.
- 연결(공개 이벤트만 구독, A·B·C 코드 수정 없음): 육체 HP 감소(`HpChanged`) → Light, 한 번에 최대 HP의 20% 이상이면 Medium / 보스 패턴 시작(`BossPatternController.PatternStarted`) → Heavy / 보스 처치(`BossDefeated`) → Boss. 정지·결과 화면·새 런에서는 즉시 끄고 오프셋 0. `shakeEnabled`·`intensityScale`로 끄거나 줄일 수 있다(설정 화면 연결용).
- **임시값(TBD-12)**: 단계별 세기, 강한 피격 기준 20%, 사건별 단계 배정. 요구사항의 '강공격'이 플레이어의 강한 공격인지 적의 강한 공격인지는 미정이고, 플레이어 공격 쪽 이벤트는 아직 없다(B). 생기면 `CameraShake.Shake(level)`만 호출하면 된다.
- 확인(임시 worktree batch mode, Main 재생성 후 Play): 23/23 `PASS` — 단계별 지속 시간 값, 피해 비율에 따른 단계 정책, 약한 피격 흔들림(남은 시간 ≤0.1초, 이동 거리 ≤ 단계 값, 오프셋 정수 픽셀), 흔들림 후 오프셋 0·카메라 추적 위치 복귀, 20% 피해의 Medium, 흔들림 중 정지하면 즉시 0, 보스 처치 시 0.5초 흔들림, Console 오류 0. EditMode 전체 309/309 `PASS`. 실제 화면 육안 확인은 `NOT_RUN`.
- Main.unity와 화면 패널 Prefab은 생성 도구가 다시 저장해 내부 ID가 바뀌었다(#128과 같은 이유).
- 리뷰 반영(PR #157): `CameraShake`의 HP 비교 기준(`lastHp`)을 `FormChanged`·`RunResetRequested`·재활성화 때 현재 육체의 HP로 맞춘다(영혼이면 -1). 최대 HP가 낮은 육체로 직접 빙의해도 피해로 오인하지 않는다. `RunResetRequested`에서 보스 패턴 구독 목록도 비운다. 확인(임시 Play 스크립트, 삭제함) 9/9 `PASS` — 골렘 150 → 암살자 70 직접 빙의 흔들림 없음, 실제 피해 10은 흔들림, 영혼을 거친 뒤 재빙의도 흔들림 없음. `03` 문서는 develop과 충돌해 #144 절과 #155 절을 모두 남기고 해결했다.

### 잡몹 Mob_ShadowA 생성 목록 추가 (#144, 2026-11-02)

- A의 요청(PR #143, #142)으로 `SpawnSettings`의 0·300·600초 세 구간에 `Mob_ShadowA`를 가중치 1로 추가했다(일반 적 4종과 같은 값, **임시값 TBD-09**). 잡몹은 일반 적과 같은 `maxAlive` 풀을 쓰므로 비율을 낮추거나 높이려면 가중치를 Inspector에서 조정한다. 잡몹 전용 구간·수량은 팀 합의 후 정한다.
- 생성 비율 조정(#219): 세 구간 모두 `Mob_ShadowA` 가중치를 6으로 올려 잡몹 60%, 기사·골렘·암살자·마법사 각 10%로 맞췄다(위 가중치 1 기록은 #144 당시 값, **임시값 TBD-09**). 최대 동시 수는 바꾸지 않았다.
- 확인(임시 worktree batch mode, #143 브랜치 기준): Main Play(게임 시간 약 80초)에서 `Mob_ShadowA`가 화면 밖에서 생성되고(정의 `Enemy_MobShadowA`), `SpawnDirector.CountAlive`에 포함되며, 처치하면 시체 없이 사라지고, 새 런에서 모든 적이 정리됨. 8/8 `PASS`, EditMode 전체 294/294 `PASS`. 사망 시 `DropSettings`가 비어 있어 경고가 한 번 나오는 것은 예상된 동작이다(C가 `DropSettings`를 만들어 프리팹에 연결하고, Main에 `DropSystem` 배치(#128) 후 실제 드롭 확인).
- 이 변경은 `SpawnSettings.asset`만 바꾼다. Main.unity는 같은 에셋을 가리키므로 다시 만들지 않았다. PR #143(프리팹)은 2026-11-02 병합되어 최신 develop 위에서 정리했다.

### Pause·상점 화면 SoulUI (#160, 2026-11-02)

- 에셋(`Art/UI/GameScreens`, 규격 `Docs/ArtPipeline/PauseShopAssets_v1.md`)으로 임시 모양이던 Pause·상점 화면을 다시 만들었다. `GameScreenBuilder.BuildPausePanel`·`BuildShopPanel`을 `MainSceneBuilder`와 `PausePanelGenerator`(TitleShopTest)가 함께 쓴다. 버튼 이름은 그대로라 `GameScreenController` 연결은 바뀌지 않는다.
- Pause: 반투명 덮개(뒤의 게임·HUD가 비침) + PAUSE 제목 + 중립 패널 240x176 + RESUME·SETTINGS·TITLE(176x30) + 선택 커서·효과음. SETTINGS는 TBD-12라 기존처럼 비활성(Disabled 그림). 덮개가 반투명이라 HUD 위쪽 시간·보스 표시가 제목 뒤로 어둡게 보인다.
- 상점: 배경 + SHOP 제목 + 중립 패널 276x180 + 준비 중 아이콘(96x64)·문구 + BACK. 상품·구매·영구 성장은 EX-01(추가 범위)라 자리 표시만 둔다.
- 확인(임시 worktree batch mode, Main 재생성 후 Play): 14/14 `PASS` — START → SHOP 화면 → BACK → START, ESC 대신 `Pause()`로 PAUSE 화면 표시·SETTINGS 비활성·RESUME 활성, RESUME → PLAY, PAUSE에서 TITLE → START, Console 오류 0. 640x360·1x 렌더 텍스처 캡처로 배치 확인. EditMode 전체 309/309 `PASS`. 실제 ESC·마우스 입력과 육안 확인은 `NOT_RUN`.
- Main.unity·TitleShopTest.unity와 화면 패널 Prefab 5개는 생성 도구가 다시 저장해 내부 ID가 바뀌었다.
- 남은 일: 설정 항목(TBD-12), Pause 열기·닫기 전용 효과음(없어서 기존 확인·취소음 사용), 상점 상품·구매(EX-01).

### 진행 구간별 BGM (2026-11-09, #170, #283, #316)

- D(박서현) 담당 `Core/BgmDirector` 연결 변경. #316 완료 범위는 6단계 자동 재생: Forest=숲(Myst on the Moor), Intensified1=5분 강화(The Descent), Intensified2=10분 강화(Volatile Reaction), FinalBoss=최종 보스(Darkling), Title=타이틀·상점(Mysterioso March), BossArrival=등장 대사(Chase Pulse). Story=도입·엔딩(Comfortable Mystery)은 음원·API만 제공하며 실제 연출 연결은 미구현이다.
- FR-W05 (#396에서 변경, D 확인(2026-11-15)): 보스 곡은 그 보스가 살아 있는 동안만 재생하고 처치하면 숲 곡으로 돌아온다. 살아 있는 보스 중 뒤 단계 곡이 우선이다. 보스 시각에 나온 보스는 바로, 앞당겨 생성한 보스는 포탈 종료 뒤 곡을 바꾼다. 최종 보스 처치 뒤에는 페이드 아웃한다. 새 런은 숲부터 시작한다. 이전 규칙(보스 처치 후에도 강화 곡 유지)은 대체됐다.
- 등장 대사 중에는 등장 곡을 우선하며 종료 후 진행 구간 곡으로 전환한다. 영혼 전환·능력 선택/교체(Selection) 중에는 재생 위치를 유지한다. ESC(Menu) 중에만 음악을 정지·재개한다. 스토리 곡은 현재 호출부·씬 이벤트 연결이 없어 자동 재생되지 않는다. D의 스토리 연출에서 시작 시 `BeginStoryCutscene()`을, 종료·건너뛰기 시 `EndStoryCutscene()`을 연결하고 실제 스토리 곡 전환·종료 후 해당 장면 곡 복귀를 검증해야 한다.
- 소스 2개로 크로스페이드(기본 2초), 게임 오버·클리어는 기본 1초 페이드 아웃. 페이드는 실제 시간 기준이라 timeScale 0에서도 끝난다. 비활성화·새 런 초기화는 즉시 정리한다.
- Inspector `clips`가 우선이며 빈 슬롯만 `Resources/SoulShiftBgm`의 7곡으로 대체한다. 기존 4칸의 순서는 유지한다. 음량 0.6·등장 곡 배율 0.35·페이드 시간은 TBD-12 임시값이다. MP3 7개는 총 43,799,283바이트(약 41.8 MiB), Streaming(loadType 2)이다. 빌드 용량 확인은 D의 제출물 점검에서 수행한다.
- 출처는 `Audio/Bgm/ATTRIBUTION.md`, 실행 빌드 내 크레딧 표시는 D 후속 [#322](https://github.com/parkcy0720/SoulShift_2D/issues/322)로 추적한다.
- 최종 코드 검증(2026-11-09, Unity 6000.0.82f1): `BgmPlaybackReviewTests` PlayMode 4/4 통과. 실제 음원 7개 로드, Main 타이틀·상점·숲·선택 중 재생 위치 진행·ESC 정지/재개·새 런 숲·게임 오버/클리어 페이드, 보스 등장 대사→전투곡, 301/601/901초 구간 및 처치 후 구간 유지·최종 처치 정지를 확인했다. 씬 단독 로드와 TearDown 정리로 테스트 간 전역 조명 중복을 방지했다.
- 별도 복사본에서 프로젝트 잠금·패키지/컴파일 초기화를 해결하고 재실행했다. 패키지는 기존과 같은 버전 캐시를 사용했고 임시 manifest·백그라운드 실행 설정·Unity가 재생성한 아트 메타데이터는 제출하지 않는다. 이전 #170 무음 클립 결과는 변경 전 이력이다. 실제 청취·Windows 빌드는 `NOT_RUN`. 스토리 컷씬 호출 연결은 미구현이며 위 4/4 결과는 스토리 연출 연동 검증을 포함하지 않는다.
- 리뷰 반영(2026-11-10): Assets의 C#·Scene·Prefab을 검색해 스토리 API 정의 외 호출·연결이 없음을 확인했다. 스토리 자동 재생은 D 후속 [#334](https://github.com/parkcy0720/SoulShift_2D/issues/334)에서 추적한다.
- D가 등장 연출을 별도 오브젝트에 두면 `BgmDirector`의 Inspector에서 `Arrival`에 해당 `BossArrivalSequence`를 지정한다. 비어 있으면 `BossDirector`와 같은 오브젝트를 확인한다. BGM 회귀 테스트의 유지보수는 D가 담당하고 보스 연출 테스트 씬의 구성이 바뀌면 B와 함께 확인한다. 결과 화면 테스트는 실제 재생이 멈출 때까지 최대 5초 기다린다.
- develop `4d49782b9` 통합 후 diff 공백 검사 통과. BGM 및 보스 등장 PlayMode 재실행은 Unity CLI에서 420초 시간 초과로 결과 파일을 얻지 못했다. 위 4/4는 이전 검증 기록이다.

## 코인 관리 API 구현·검증 (2026-10-27)

- 최신 develop `61b76bcb`에서 분리한 `codex/coin-wallet`에 `CoinWallet`을 구현했다. 미병합 스킬 선택 PR #69에 의존하지 않는다. 읽기 전용 잔액, 양수 획득, 변경 후 알림, 명시적 새 런 초기화를 제공한다.
- 수량 0·음수·int 범위 초과는 전체 거부하며 잔액과 알림을 보존한다. 저장 범위를 게임상의 코인 상한으로 정한 것은 아니다. 육체/영혼 획득 가능 판정은 후속 드롭 수집기가 A의 상태를 확인한다. 확률·수량·상점 소비·영구 저장 정책은 추가하지 않았다.
- 신규 EditMode 10개 사례: 초기 0, 누적/변경 후 알림, 0·음수·int.MinValue 거부, 저장 경계/오버플로 거부, 새 런 초기화·반복 초기화·재획득, 비활성/재활성 유지, 비활성 중 명시적 초기화, 인스턴스별 상태 격리를 다룬다.
- 별도 C# 컴파일 `PASS`: Unity 6000.0.82f1 Roslyn과 실제 Unity/NUnit/TestRunner 참조로 Skills 런타임·전체 테스트 코드(기존 58 + 신규 10) 컴파일 성공. 기존 Inspector 필드 CS0649 경고 외 오류 없음. 공백·Assets GUID 중복 검사 `PASS`.
- Unity Test Runner `BLOCKED`: Skills 폴더 복사본과 로컬 캐시 Test Framework/NUnit을 사용하는 별도 임시 프로젝트에서 전체 Skills EditMode를 시도했다. 권한 적용 실행에서도 라이선스 초기화 대기·연결 소실 후 90초 `TEST_TIMED_OUT`, 결과 XML 없음. 68개 테스트의 실행 PASS를 확인하지 못했다. CLI 업데이트 확인도 CDN DNS 오류로 실패해 설치된 1.0.0-beta.12를 사용했다.
- D(박서현) 후속: HUD가 동일한 지갑의 `Changed`를 구독하고 활성화 즉시 `Balance`를 조회한다. `GameFlow.RunResetRequested`에서 비활성 지갑에도 `ResetForNewRun()`을 호출한다. 자동 배선은 이번 범위에 포함하지 않는다.
- 직접 확인: Test Runner → EditMode → `SoulShift.Skills.Tests.CoinWalletTests`(10개). D 연결 후 획득 즉시 HUD 갱신, 재활성 시 현재 잔액 표시, 육체 전환 시 유지, 일반/비활성 중 재시작 시 0을 확인한다. 실제 Scene/HUD/재시작 통합·PlayMode·빌드 `NOT_RUN`. 공용 Scene·Prefab 및 A/B/D 코드는 수정하지 않았다.

### 실제 플레이어·드롭 획득 통합 검증 (2026-11-02, #173)

- 실제 `PlayerStateController`·`PlayerDropCollectionSource`·`GameFlow`·`RunInventoryReset`과 기존 DropSystem/DropItem Prefab·코인/물약/잡몹 DropSettings 에셋을 테스트에서 연결했다. 게임 코드·기존 에셋·공용 Scene/Prefab은 변경하지 않았다.
- 신규 Editor PlayMode **15건**: 영혼의 코인/물약 잔존(900초 분량의 ProcessDrops), 육체 자석 이동·코인 1회 지급·미연결 물약 보존, 이동 중 영혼 전환/다른 육체 진입, Selection/Menu 중첩 정지, GameOver/Clear와 HP0 사망 이벤트 시점 획득 차단, 화면 밖 Sleep/카메라 재진입, 활성/비활성 중 새 런 드롭·지갑 초기화/풀 재사용, 16개씩 60회 총960개 생성·획득 후 동일16개 재사용, 지급 콜백의 영혼 전환/새 런으로 이전 배치·알림 차단, 물약 명시적 거절/수락 계약, 실제 프레임/time 증가 및 Update 자동 획득.
- **PASS:** develop `c1efffa` 독립 복사본 Unity6000.0.82f1 전체 EditMode **620/620**, 최종 PlayMode **173/173**(신규15, 실패·스킵0). C#207개 원문/검증본 바이트일치·Assets GUID 중복없음·공백 검사 통과. XML `/private/tmp/soulshift-drop-integration-1102/edit-final.xml`, `play-final-fixed.xml`.
- 최초 전체 PlayMode 172/173의 1건은 새 HP0 테스트가 TakeDamage 후에도 GameFlow가 Play라고 가정한 검사 오류였다. 실제 코드는 사망 이벤트 직후 동기적으로 GameOver를 요청한다. 사망 이벤트 안에서 GameFlow가 Play일 때에도 획득이 차단되는 검사로 고쳤고 게임 코드는 변경하지 않았다.
- **제약:** 자석3/속도1/획득0.1은 테스트용 값이며 실제 밸런스를 정하지 않는다. 물약 테스트 수신기는 실제 HP를 바꾸지 않고 A의 최대HP 소비/회복 상한 정책을 정하지 않는다. 900초는 수집 함수에 넘긴 시뮬레이션 시간이며 실제 15분 플레이/프로파일링과 다르다. 반복 재사용은 고정된 동시 생성 수의 회귀 검사이며 풀 최대 저장량/메모리 성능 보증이 아니다.
- **D/A 후속 / NOT_RUN:** Main Source/Collector/Wallet/System/카메라/자석값/새런 배선, A 물약 회복 수신 및 정책, 실제 HUD·아이템 육안/획득음 청취, 실제15분 장기잔존·Profiler·Windows빌드. TC-12/13/20 전체 완료로 표시하지 않는다. 직접 실행/Inspector 연결은 `SkillsIntegration/README.md`의 #173 절.

## 1. 반드시 통과할 MVP 검사

### 게임 흐름

- [ ] 타이틀에서 시작하면 `PLAY`로 전환되고 영혼 상태로 시작한다.
- [ ] ESC로 일시정지하면 게임 시간, AI, 보스 타이머, 붕괴가 모두 멈춘다.
- [ ] ~~상점은 화면 진입과 타이틀 복귀가 가능하며 구매 기능은 없다.~~ (2026-11-15 폐기: 타이틀 SHOP 삭제, TC-40~46의 인게임 상점 검사로 대체)
- [ ] 게임 오버·클리어 후 재시작하면 모든 런 데이터와 월드 오브젝트가 초기화된다.

### 플레이어와 전투

- [ ] WASD 조합으로 8방향 이동과 방향 표시가 정상이다.
- [ ] 육체가 공격받으면 HP만 감소하고 붕괴는 변하지 않는다.
- [ ] 육체 HP 0에서 영혼 전환 없이 즉시 게임 오버된다.
- [ ] 영혼은 공격·넉백·상태 이상을 무시한다.
- [ ] 영혼은 일반 장애물과 적을 통과하지만 맵 경계는 통과하지 못한다.
- [ ] 영혼의 약한 자동 공격으로 일반 적에게 피해를 줄 수 있다.
- [ ] 영혼으로 60초 동안 빙의하지 못하면 게임 오버된다(2026-11-15: 부활권이 있으면 1개 소비 후 복귀, TC-45).
- [ ] 4종 육체의 기본 공격 방식이 서로 구분된다.

### 빙의와 붕괴

- [ ] 일반 적 시체가 10초 동안 남고 물리 충돌은 없다.
- [ ] 여러 시체 중 가장 가까운 유효 시체에 빙의한다.
- [ ] 보스와 잡몹에는 빙의 안내가 없고 E 입력도 무시된다.
- [ ] 육체→육체 직접 빙의 시 기존 몸이 사라지고 스킬은 유지된다.
- [ ] 새 육체는 최대 HP와 붕괴 100으로 시작한다.
- [ ] 붕괴는 육체 상태에서 약 1분 동안 100에서 0으로 감소한다.
- [ ] 붕괴 0과 자발 이탈은 몸 소멸·스킬 1개 상실·영혼 전환을 한 번만 실행한다.
- [ ] 붕괴 감소에 따라 시야 마스크가 플레이어의 화면 좌표를 따라간다.

### 능력

- [ ] 빙의 후 능력 선택 중 전체 플레이가 정지한다.
- [ ] 동일한 1-4레벨 스킬 재획득 시 같은 슬롯에서 1레벨 오른다.
- [ ] 10슬롯이 찬 상태에서 미보유 스킬을 얻으면 교체 화면이 열린다.
- [ ] 10슬롯 교체 화면에서 교체를 취소하면 빙의와 기존 스킬은 유지되고 새 스킬만 포기한다.
- [ ] (2026-11-15, TC-54) 빙의 후 처음 열리는 일반 선택창의 취소 버튼·Esc는 같은 동작으로 빙의·보유 스킬을 유지하고 이번 선택만 포기한다. 코인만 뜨는 화면(코인 10, TC-53)은 취소 없이 받아야 닫힌다.
- [ ] 영혼 전환 시 무작위 스킬 하나를 슬롯째 잃는다.
- [ ] 적과 플레이어의 같은 스킬은 같은 효과와 수치를 사용한다.
- [ ] 기사·마법사·암살자·골렘 각각 빙의하면 후보의 풀이 그 육체의 스킬 3종이고 다른 육체의 스킬이 섞이지 않는다(TC-35).
- [ ] 5레벨까지 오른 스킬은 같은 육체로 다시 빙의해도 후보에 나타나지 않는다(TC-34).

### 적과 드롭

- [ ] 적이 카메라 밖, 맵 경계 안의 유효 위치에 생성된다.
- [ ] 잡몹은 사망 즉시 사라지고 코인을 항상 드롭하며 10% 확률로 HP 5 물약도 추가 드롭한다(2026-11-10 사용자 결정으로 개정, 이전 2026-11-02: 20%).
- [ ] 드롭은 시간으로 사라지지 않는다.
- [ ] 코인은 육체·영혼 상태 모두 자석 이동 후 획득된다(2026-11-03 확정).
- [ ] 영혼이 물약에 접근해도 이동·소비되지 않는다.
- [ ] 장시간 플레이 후 풀링되지 않은 적·투사체·드롭이 계속 증가하지 않는다. (풀링 요구는 드롭에 한함, 적은 풀링 없이 Instantiate/Destroy로 `maxAlive`만 통제, 적 풀링 보류는 D 확인)

### 보스와 시간

- [ ] 런 시간 5:00, 10:00, 15:00에 각 보스 연출을 시작하고 도주 후 해당 보스를 한 번 생성한다.
- [ ] 중간 보스 120초 제한으로 정상 진행에서 보스가 겹치지 않는다.
- [ ] 중간 보스는 필드 확장 종료 후 120초가 만료되면 게임 오버이고, 최종 보스는 시간 제한이 없다(DEC-01 개정, #329).
- [ ] 중간·최종 보스 등장 연출(컷씬·필드 확장) 동안 일반 적·잡몹 생성·붕괴·영혼 타이머가 정지하고, 필드 확장이 끝나면 보스전 중에도 생성·붕괴가 재개되며 영혼 시간은 남은 값부터 재개된다(2026-11-12 개정).
- [ ] 중간 보스는 일반 적과 크기·실루엣으로 구분된다.
- [ ] 최종 보스 처치 시 전투를 멈추고 `CLEAR`로 전환한다.

### UI와 그래픽

- [ ] HP와 붕괴 게이지가 별개로 읽힌다.
- [ ] 10개 스킬 슬롯이 640x360에서 식별된다.
- [ ] 중앙 선택 패널이 필수 전투 정보를 과도하게 가리지 않는다.
- [ ] 플레이어 청록 외곽선과 영혼광이 어두운 시야에서도 보인다.
- [ ] 모든 픽셀 에셋이 32 PPU, Point, 무압축, Mip Map Off 기준을 따른다.

### 자동 스킬 횟수 해석 확정 (2026-11-02 사용자 정원엽)

- 번개 전이 2~6회는 첫 타격 뒤 추가 횟수로 총3~7명을 맞힌다. 비수 관통1~3은 최초 명중을 포함한 서로 다른 총 대상 수다. 두 항목 모두 사용자가 확정했으며 아래 과거 기록의 기획 확인 대기를 해소한다. 코드와 데이터는 이미 이 해석으로 구현돼 있으므로 동작을 변경하지 않는다.

## 2. 우선 확정해야 할 미정 사항

미정인 항목을 AI가 임의로 확정하지 않는다. 관련 기능을 만들기 전 팀이 값을 정하거나, Inspector 데이터와 한 곳의 정책 함수로 격리한다.

| 우선순위 | 미정 사항 | 필요한 시점 |
| --- | --- | --- |
| 결정됨(개정) | 영혼 기본 공격: 2026-11-10 사용자 결정으로 피해 20·사거리 5유닛·주기 0.5초(2026-11-21 개정, 당초 1초)·가장 가까운 1명(01 §16). 이전 임시값 피해 10·사거리 4(#107)는 이력 | 데이터 반영·검증은 후속 |
| 결정됨 | 육체별 스킬 12종 전부 MVP 구현, 후보 3개 중 1개 선택, 5레벨 스킬은 후보 제외, 수치는 게임 규칙 9.1절 초기값(2026-10-30) | 완료. 수치는 밸런스 테스트 후 조정 |
| 결정됨(개정) | 후보가 0개(유효 후보가 모두 만렙)이면 선택 화면에 코인 선택지를 표시하고 선택 시 지급. 2026-11-15 개정: 코인 100 → 10(시험값), 코인만 있는 화면은 취소 불가. 이전 2026-10-30: 3종이 모두 5레벨·코인 100 | 문서 개정 완료·코드 반영 후속. 지급 수치는 밸런스 테스트 후 조정 |
| 결정됨 | 적은 자기 종류의 스킬 3종을 쓰고 레벨은 시작 1·5:00 이후 2·10:00 이후 3(2026-10-30) | 완료. 적 스킬 구현 완료(develop 병합): B(레벨 제공 #149, 시전 정책 #193, 프리팹 부착 #194)·C(공격 예고 6종·진동 강하 도약 연결 #212, `SkillLeapAdapter`). 남은 검증은 "B파트 임시 결정 (2026-11-03)" 절의 "남은 검증·후속" 목록 참고 |
| 결정됨 | 보유 스킬은 영혼 상태에서도 발동(2026-10-30) | 완료 |
| 결정됨 | 육체는 적 스킬의 기절·둔화·밀쳐내기를 받고 영혼은 받지 않음(2026-10-30). A가 구현 | 구현됨: `PlayerStatusEffects`와 수신부가 Player 프리팹에 병합(#202) |
| 높음 | 잡몹 수치(HP 30·속도 2·공격력 3·주기 1.5초·사거리 0.8, 임시값 TBD-17), 잡몹 종류 수·생성 비율. 프리팹 `Mob_ShadowA`를 `SpawnSettings`에 넣는 일은 D, `DropSettings`는 C | 잡몹 밸런스 확인 전 |
| 결정됨(개정) | 잡몹 드롭: 1코인 확정 + 10% 확률로 HP 5 물약 추가(2026-11-10 사용자 결정, TBD-07). 이전 2026-11-02: 20%. Inspector에서 조정 | 밸런스 테스트 후 팀 확인 |
| 높음 | 자석 반경·속도, 최대 HP에서 물약 소비 여부 | 드롭 작업 전 |
| 결정됨 | 중간 보스는 필드 확장 종료 후 120초, 최종 보스 무제한. 같은 프레임 통상 전투에서 처치가 먼저 확정되면 만료보다 우선(2026-11-10, #329, DEC-01 개정) | 규칙 결정 완료. Main·#318 통합 검증은 후속 |
| 높음 | 육체 공속 수치를 공격 주기(초)로 바꾸는 환산식 (제안: 주기 = 10 ÷ 공속, 팀 합의 대기) | 육체 3종 공격 구현 전 |
| 중간 | 마법사 사거리·투사체 속도·최대 수명·명중 반지름 (제안: 사거리 5, 속도 8유닛/초, 수명 1초, 반지름 0.15, 팀 합의 대기) | 마법사 플레이 테스트 후 |
| 높음 | 골렘 원형 범위 공격 사거리 (제안: 반지름 2유닛 Inspector 임시값, 팀 합의 대기) | 골렘 밸런스 확인 전 |
| 결정됨 | 암살자 찌르기는 "좁은 범위"의 가장 가까운 1명. 사거리 1유닛이 너무 좁아 1.5유닛으로 늘렸다(2026-10-30, 임시값). 각도는 쓰지 않는다 (당시 결정, 2026-11-04 플레이어 육체 암살자 기본 공격은 표창 던지기로 변경, 사거리는 당시 1.5 유지, 2026-11-16 임시값 2.5로 변경, 아래 #260 절·사거리 증가 절) | 완료. 밸런스 확인 후 재합의 |
| 결정됨 | 암살자 판정은 사거리 안 최근접 1명이며 각도 개념은 쓰지 않는다(2026-10-30). 표창으로 바뀐 뒤에도 대상 선택(사거리 안 최근접 1명)과 각도 미사용은 그대로다 | 완료 |
| 중간 | 육체 HP·이속의 실제 단위 (TBD-13). 임시 환산 HP×10, 이속×0.3으로 4종 에셋을 통일했다(#75). 기획 §8 원본 → 에셋: 기사 10·10 → 100·3, 마법사 10·7 → 100·2.1, 암살자 7·13 → 70·3.9, 골렘 15·5 → 150·1.5. (2026-11-03 #251로 현재 값은 "육체 4종 능력치 재조정" 절이 대체한다.) 환산 비율은 기획서에 없는 **제안값, 팀 합의 대기**(박채연 확인 필요) | 육체 4종 데이터 확정 전 |
| 결정됨 | 생성된 적의 추적 — **결정(2026-10-27, A 박채연): 생성 즉시 플레이어 추적·유지**. B `EnemyDefinition.AlwaysChase`(#67)로 구현, D `SpawnDirector`는 이 옵션이 꺼진 적만 탐지 범위 경고(2026-10-28) | 완료 |
| 중간 | 붕괴 단계별 시야 반경과 암전 강도 (TBD-08). **임시값**(#232): 반경(절반 어두운 지점)은 `CollapseVisionProfile.EvaluateRadius`가 붕괴 `Value` 100에서 화면 전체(`FullScreenRadius`, 플레이어에서 가장 먼 모서리 + 경계 폭의 절반), 50·30·10에서 7·5·3.5유닛을 지나고 붕괴 1 이하에서 완전 암전(`-edgeSoftness/2`, #270)이 되도록 구간마다 직선으로 이어 연속 축소, 그라데이션 전체 폭 4.5(Inspector `edgeSoftness`), 그 바깥은 완전 불투명 검정, 반경 추종 0.35초(Inspector `transitionSeconds`) — #99·#124·#232. 단계별 경고 표시는 미구현. 영혼 상태는 미정이라 덮지 않음 | 시야 테스트 후 |
| 중간 | 적 생성 거리·수량·난이도 배율·적 종류 가중치 (TBD-09, 구간 배율 값은 미정. `SpawnSettings` 구간별 `healthMultiplier`·`damageMultiplier` 기본 1로 연결 완료 — #59·#66. 2026-11-17 분당 선형 배율 추가(임시값): 7분대 ×1.0 기준 1분마다 ±5%p, 하한 0.1, 구간 배율과 곱함, 보스·`Body_*` 제외, `SpawnSettings`의 `minuteScalingEnabled`를 끄면 되돌림 — 아래 "적 체력·공격력 분당 선형 배율" 절. 적 종류 가중치는 모든 구간 잡몹 `Mob_ShadowA` 6 : 기사·골렘·암살자·마법사 각 1, 즉 잡몹 60%·나머지 각 10%인 **임시값** — #84·#66·#144·#219. 구간별 최대 동시 수는 잡몹과 일반 적이 같은 풀) | 첫 플레이 빌드 후 |
| 중간 | 맵 크기(임시 80x56타일, 이동 가능 70x46) | 맵 확정 전 / 적 생성 작업 전 |
| 결정됨 | 적 탐지·추적 정책 — 박채연 결정: 생성 즉시 추적·유지(1안), `EnemyDefinition.AlwaysChase`로 구현 (#67) | 완료. 메인 Scene에서 생성 직후 추적·경고 없음 확인(2026-10-28, #66) |
| 결정됨(개정) | 중간 보스 보상: 처치 즉시 지급(영혼은 코인만·HP 건너뜀, 2026-11-10)에서 보물상자 드롭으로 개정(2026-11-15, 1차 코인 100·물약 30, 2차 코인 500·물약 50). 물약 수명·영혼 상태 획득 등 세부는 AD-Q18 | 구현 전 AD-Q18 결정. 보스 패턴은 별도 |
| 결정됨(개정) | 한 판 안의 인게임 상점 상품·가격·구매(2026-11-15, 명세서 19장). 부활권 1,000코인 확정, 나머지 가격·수치는 첫 플레이테스트용. 세부 미정은 AD-Q13~23 | 구현 전 AD-Q 결정 |
| 낮음 | 영구 재화·영구 성장 | MVP 이후 |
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
- 기사 사거리 확인 필요(2026-11-16 `attackRange`가 2.5로 바뀌어 불일치는 줄었으나 육안 확인은 남음, 아래 사거리 증가 절): `Body_Warrior.asset`의 `attackRange`는 당시 1.5였는데 기사 휘두르기 이펙트 아트는 지름 3~4유닛 크기라 범위와 맞지 않아 보인다. 사거리를 바꾸려면 `Body_Warrior.asset`·`Body__TestKnight.asset` 담당(B·C)과 합의가 필요하다. 이번 작업에서는 바꾸지 않았다.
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
- HP·이속 **(#75 당시 값, 현재 값은 위 "육체 4종 능력치 재조정(#251)" 절)**: 기획 §8 원본 수치는 HP 15·이속 5이고, 에셋에는 임시 환산 수치(HP×10, 이속×0.3)인 **HP 150·이속 1.5**를 넣었다(#75). 환산 비율은 제안값이며 팀 합의를 기다린다(TBD-13).
- 원형 공격 사거리는 기획서에 수치가 없다. `Body_Golem.attackRange`를 반지름 2유닛으로 둔 것(2026-11-16 임시값 3.3으로 변경, 아래 사거리 증가 절)은 **제안값(팀 합의 대기)** 이며 Inspector에서 바꾼다. 판정은 기사와 같이 적 Collider가 원과 겹치면 사거리 안으로 본다.
- 생성 위치가 적 탐지 범위(6)보다 멀어 생성된 적이 플레이어를 추적하지 않는 문제가 보고됐다. 2026-10-27 PR #50 리뷰에서 **1안: 생성 즉시 플레이어 추적**으로 정했다(A 박채연). 화면 밖에 생성된 일반 적은 플레이어가 탐지 범위 안으로 들어오기를 기다리지 않고 바로 접근하며, 멀어져도 추적을 유지한다. 공격은 기존 `AttackRange`·공격 주기를 쓰고, 일시정지·사망 시 멈추는 동작은 그대로다.
  - 구현 분담: B가 `EnemyBrain2D`에 탐지 거리 검사를 건너뛰는 추적 시작 API를 추가하고, D의 `SpawnDirector`가 생성 직후 이 API를 호출한다(Inspector 토글로 끌 수 있게). 대상 Transform만 지정하는 `SetTarget`은 탐지 거리 검사에서 다시 Idle이 되므로 부족하다.
  - 그 전까지 B의 #67(`Enemy_Warrior` 탐지 범위 6 → 25 임시 조정)으로 생성 직후 추적은 되지만, 25보다 멀어지면 추적이 멈춘다. `SpawnDirector`는 최소 생성 거리가 탐지 범위보다 멀면 Prefab별로 한 번 경고한다.
  - 검증 기준: 플레이어를 맵 중앙에 세워 둔 채 화면 밖에 생성된 적이 스스로 화면 안으로 들어와 접근하는지, 일시정지 시 멈추고 재개 시 다시 추적하는지 확인한다.

### 암살자 찌르기 공격의 미정 값 분리 (2026-10-27, #48, 당시 기록 — 2026-11-04 표창 던지기로 변경, 아래 #260 절. 이 절은 발사기가 없는 씬의 찌르기 폴백과 대상 선택 기준 이력)

- `Body_Assassin`의 공격력 15·공속 5는 기획서 §8 수치를 그대로 쓴다. 공격 주기는 #46 환산식으로 2초다.
- HP·이속 **(#75 당시 값, 현재 값은 위 "육체 4종 능력치 재조정(#251)" 절)**: 기획 §8 원본 수치는 HP 7·이속 13이고, 에셋에는 임시 환산 수치(HP×10, 이속×0.3)인 **HP 70·이속 3.9**를 넣었다(#75). 환산 비율은 제안값이며 팀 합의를 기다린다(TBD-13).
- 사거리 안에서 가장 가까운 살아 있는 적 1명만 찌르고 그 대상을 바라본다. 거리가 정확히 같으면 Physics2D 결과 순서와 무관하게 x, 그다음 y가 작은 적을 고른다. 이 기준은 `PlayerAutoAttackController.IsPreferredTarget` 한 곳에만 있고, 기사·골렘의 방향 선택도 같은 기준을 쓴다. 이전에는 거리가 같을 때 결과 순서에 따라 정해졌다.
- "좁은 범위"의 사거리 1유닛과 각도 30°는 **제안값(팀 합의 대기)** 이며 Inspector에서 바꾼다.
- 기획서 §8은 공격 중 대상 방향을 바라보게 하고, 찌르기는 그 대상 1명만 맞힌다. 그래서 현재 각도는 판정에 쓰이지 않는다. 각도를 이동 방향(`PlayerMovement.FacingDirection`) 기준으로 적용할지는 팀 합의 후 정한다.

### 마법사 투사체 구현의 미정 정책 분리 (2026-10-27, #49)

- 기획서 §8의 마법사 수치(공격력 7, 공속 13)는 `Body_Mage` 에셋에 그대로 넣었다. 공격 주기는 #46 환산 제안값으로 10 ÷ 13 ≈ 0.77초다.
- 기획서에 없는 값은 **제안값(팀 합의 대기)** 이다. 사거리 5는 `Body_Mage.attackRange`, 투사체 속도 8유닛/초·최대 수명 1초·명중 반지름 0.15는 플레이어의 `PlayerProjectileLauncher` Inspector 값이다.
- HP·이속 **(#75 당시 값, 현재 값은 위 "육체 4종 능력치 재조정(#251)" 절)**: 기획 §8 원본 수치는 HP 10·이속 7이고, 에셋에는 임시 환산 수치(HP×10, 이속×0.3)인 **HP 100·이속 2.1**을 넣었다. 기사 에셋(기획 10·10 → 100·3)과 같은 비율이며, #75에서 골렘·암살자도 이 비율로 맞췄다. 환산 비율은 제안값이며 팀 합의를 기다린다(TBD-13).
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

- **적 스킬:** 적 4종이 자기 종류의 스킬 3종을 플레이어와 같은 효과·수치로 쓴다. 적 스킬 레벨은 진행 시간으로 정한다: 시작 1레벨, 1차 중간 보스(5:00) 등장 이후 2레벨, 2차 중간 보스(10:00) 등장 이후 3레벨. 보스 처치 여부와 무관하다. "이후"는 보스 **등장** 시각 기준으로 해석했다. 보스의 스킬은 대상이 아니다(FR-S11, TC-38). 적 스킬 구현은 완료됐다: B(적 레벨 #149, 시전 정책 #193, 프리팹 부착 #194)와 C(스킬 데이터, 공격 예고 6종·진동 강하 도약 연결 #212)가 develop에 병합됐다(아래 각 임시값 섹션 참고). Main 직접 조작·다수 적 가독성·15분 전투·Profiler·Windows 빌드 등 남은 검증은 "B파트 임시 결정 (2026-11-03)" 절에 구분해 적었다.
- **영혼 상태 스킬:** 보유 스킬은 영혼 상태에서도 발동한다(FR-S12, TC-39).
- **플레이어 상태이상:** 육체는 적 스킬의 기절·둔화·밀쳐내기를 받고 영혼은 받지 않는다(FR-P10, TC-37). A가 `PlayerStatusEffects`로 구현하며 B·C의 스킬이 이 컴포넌트를 호출한다.
- **임시값(나중에 팀이 다시 합의):** 영혼 공격 피해 10·사거리 4·주기 1초(TBD-05), HP×10·이속×0.3·공격 주기 = 10 ÷ 공속·보스 HP ×10(TBD-13), 마법사 사거리 5·골렘 반경 2. 이 값들은 임시로 그대로 쓰고 다시 합의하기 전에는 확정하지 않는다.
- **암살자 사거리(당시 기록, 이후 표창으로 변경되어 대상 선택·사거리 1.5는 유지, 2026-11-16 이후 사거리 2.5):** 찌르기 판정은 사거리 안 최근접 1명이며 각도는 쓰지 않는다. 1유닛이 너무 좁아 1.5유닛으로 늘렸다(임시값). 위 #48 기록의 "각도 30°"는 판정에 쓰이지 않으므로 무시한다.
- **코인 100 지급 담당:** C가 후보 계산·지급, D가 선택 화면을 맡는다(제안대로).

### 적 상태이상 수신 인터페이스 임시값 (2026-11-02, #146)

문서(§9.1·FR-P10)는 플레이어가 받는 효과만 정의하고 적이 받는 규칙은 없어 아래를 모두 임시값(TBD)으로 정했다. 팀이 합의하면 바꾼다.

- **인터페이스:** `SoulShift.Combat.IEnemyStatusEffects`(`ApplyStun(초)`·`ApplySlow(배율, 초)`·`ApplyKnockback(방향, 거리, 초=0.15)`·`ClearAll`). 플레이어 `PlayerStatusEffects`와 같은 이름·시그니처·겹침 규칙이다. Skills.Automatic이 Combat만 참조하므로 Combat에 두었다. 구현은 `SoulShift.Enemies.EnemyStatusEffects`다.
- **겹침:** 기절은 남은 시간이 더 긴 쪽, 둔화는 더 작은 배율과 더 긴 시간(곱하지 않음), 밀쳐내기는 새 값으로 교체.
- **기절:** 이동·공격 요청(접촉 피해·마법사 발사 포함) 정지, 기절·밀쳐내기 중에는 남은 공격 쿨다운이 줄어들지 않는다(멈춘 FixedUpdate 한 칸마다 남은 쿨다운이 있을 때만 다음 공격 시각을 그 칸만큼 뒤로 밀며, 오차는 한 칸 0.02초 이내다. 일시정지에서는 시간이 멈춰 있어 밀지 않고, `EnemyBrain2D`가 꺼져 있는 동안(보스 패턴)은 이 컴포넌트가 돌지 않아 쿨다운이 그대로 흐른다). **둔화:** 추적 속도에만 배율(공격 주기 불변). **밀쳐내기:** 속도 = 거리 ÷ 시간으로 밀려나는 동안 이동·공격이 멈추고, 벽에는 물리로 막힌다.
- **보스(임시, TBD):** 기절·밀쳐내기 면역, 둔화는 받는다(프리팹의 `immuneToStun`·`immuneToKnockback`). 보스 패턴 컨트롤러는 면역을 풀면 기절·밀쳐내기 중 패턴 시간과 돌진을 멈추고 끝나면 이어서 진행한다. 돌진은 둔화 배율만큼 느려진다.
- **사망·새 런·일시정지:** 사망하면 효과가 끝나고 이후에는 받지 않아 시체는 영향이 없다. 새 런(`GameFlow.RunResetRequested`)은 Integration의 `EnemyStatusEffectsRunResetBinding`이 정리한다. 일시정지(timeScale 0)에서는 시간이 흐르지 않는다.
- **EnemyBrain2D 변경:** 상태이상 컴포넌트가 없으면 기존 동작 그대로다. 있으면 FixedUpdate에서 밀쳐내기 속도·기절 정지·둔화 배율만 반영한다.
- **범위 밖:** 효과 표시(아이콘·색)·효과음. 이 인터페이스를 부르는 스킬 쪽 코드는 C 범위다.

### 적 스킬 레벨 규칙 임시값 (2026-11-02, #149)

문서(§9.1·FR-S11)가 정한 규칙은 시작 1레벨, 1차 중간 보스(5:00) 등장 이후 2레벨, 2차 중간 보스(10:00) 등장 이후 3레벨, 보스 처치 여부와 무관이다. 그 밖의 구현 방식은 문서에 없어 아래를 임시값(TBD)으로 정했다.

- **제공 형태:** `SoulShift.Combat.IEnemySkillLevelSource.CurrentSkillLevel`(1~3). 스킬 코드는 스킬을 쓰는 순간 시전자에서 `GetComponentInParent<IEnemySkillLevelSource>()`로 읽는다. 구현은 `SoulShift.Integration.EnemySkillLevel`, 계산은 순수 함수 `SoulShift.Enemies.EnemySkillLevelRule.Compute(경과, 첫 보스 시각, 둘째 보스 시각)`이다.
- **시각 기준:** 5:00·10:00을 코드에 박지 않고 `RunClock`의 보스 시각 0번·1번을 쓴다. 판정은 RunClock과 같은 `경과 ≥ 등장 시각`이다. 최종 보스(2번)와 보스 처치 여부는 레벨에 영향이 없다.
- **살아 있는 적(TBD):** 질의 때마다 계산하므로 이미 살아 있는 적도 올라간 레벨을 쓴다("생성 시점 고정" 문구가 없다).
- **새 런·일시정지:** 상태를 저장하지 않아 RunClock이 0으로 초기화되면 1로 돌아가고, 일시정지 중에는 RunClock이 멈춰 레벨도 그대로다. 구독이 없다.
- **적용 대상:** Enemy_Warrior에 부착해 기사·마법사·암살자·골렘과 잡몹(모두 Warrior 변형)이 상속받는다. 보스 3종도 Warrior 변형이라 프리팹에 제거 오버라이드를 둔다(보스 스킬은 대상이 아니다). 메뉴 `Tools/SoulShift/Enemies/Setup Skill Level`로 재실행해도 결과가 같다. RunClock이 없는 Scene에서는 1레벨이다.
- **범위 밖(후속):** 실제 스킬 실행과의 연결은 C의 PR(#134~#138) 병합 뒤에 한다.

### 적 스킬 기절·밀쳐내기 정책·거리 gate·골렘 밀쳐내기 수신 임시값 (2026-11-03, #193)

문서(§9.1)는 적이 스킬을 쓴다는 것까지만 정하고 아래 정책은 없어 모두 임시값(TBD)이다. C(Skills/) 코드는 수정하지 않고 `EnemyAutoSkillSource`를 상속한 B 클래스 `EnemyStatusAwareSkillSource`(EnemiesIntegration)로 구현했다.

- **기절·밀쳐내기 중:** 새 스킬을 시전하지 않고 쿨다운도 줄지 않는다(기본 공격 쿨다운 보존 규칙과 같은 결). 둔화는 스킬에 영향이 없다.
- **게이트 분리(해결, C 소유 파일 최소 변경):** `AutoSkillSource.CanSimulate`는 공통 진행 조건(일시정지·사망·GameFlow, 거짓이면 쿨다운과 효과 진행이 모두 멈춤)으로 두고, 새 시전 조건을 `AutoSkillSource.CanStartNewCast`(기본 true, 플레이어 경로 불변)로 나눴다. `AutoSkillBehaviour.Step`은 `CanSimulate`가 true이면 효과를 항상 진행하고 `CanStartNewCast`가 false일 때만 쿨다운 누적과 새 시전을 건너뛴다(쿨다운 보존). 적 소스는 기절·밀쳐내기·거리 밖을 `CanStartNewCast`에, 사망·일시정지를 `CanSimulate`에 둔다. 그래서 이미 나간 투사체·장판·연속 충격파는 일반 Play 중 계속 진행·만료된다. C 소유 파일(`Skills/Automatic/Common`) 2개·11줄을 별도 커밋으로 수정했다(C 승인 필요).
- **거리 gate:** 플레이어가 발동 거리(인스펙터 `activationDistance`, 기본 12유닛 = 화면 가장자리 정도) 안에 있을 때만 시전한다. 0이면 거리를 보지 않고, 대상이 없으면 시전하지 않는다. 플레이어 위치는 `EnemyBrain2D.Target`을 읽는다(매 프레임 씬 검색 없음). 스킬별 거리 gate는 C 코드 수정 없이는 불가능해 적 한 마리당 값 하나다.
- **사망:** 사망은 일시 정지가 아니라 종료라서 `EnemyHealth.Died`에서 `RequestReset()`을 호출해 비행 중 효과를 즉시 정리한다(시체 10초 동안 얼려 두지 않는다. #159 리뷰 P2-B).
- **GameFlow·MapBounds 연결:** 프리팹은 씬 객체를 가질 수 없어 `GameFlow.Instance`가 생기면 한 번 지연 연결한다(#159 리뷰 P2-C). 참조(체력·상태이상·`EnemyBrain2D`·레벨 제공부)는 캐시해 스킬 3개 × 매 프레임의 `GetComponentInParent` 비용을 없앴다.
- **골렘 밀쳐내기 수신:** `EnemyKnockbackSkillReceiver`가 `ISkillKnockbackReceiver`를 구현해 `EnemyStatusEffects.ApplyKnockback(방향, 거리)`로 넘긴다. 보스(면역)·사망은 false를 돌려주며 이미 적용된 피해는 취소하지 않는다. 플레이어 쪽 수신부(`PlayerKnockbackSkillReceiver` 등 4종)는 #202로 Player 프리팹에 병합됐다.
- **주의:** 부모의 `Awake/OnEnable/Start/OnDestroy`는 private이라 상속 클래스에서 같은 이름을 정의하면 Unity가 부모 것을 부르지 않는다. 그래서 `Update/OnDisable`만 쓴다. 프리팹 부착은 단계 2(#194)다.
### 적 4종 스킬 부착·플레이어 피해 연결 임시값 (2026-11-03, #194)

문서(§9.1)가 정한 것은 적 4종이 자기 종류의 스킬 3개를 플레이어와 같은 수치로 쓰고 레벨은 시간으로 정한다는 점이다. 부착 방식과 아래 값은 문서에 없어 임시값(TBD)이다. #193(PR #197)이 먼저 병합돼야 한다.

- **부착 방식:** `Enemy_Warrior` 프리팹에 `EnemyStatusAwareSkillSource`(스킬 소스)·`EnemySkillSetInstaller`·상태이상 수신부 3개(`EnemyStunSkillReceiver`·`EnemySlowSkillReceiver`·`EnemyKnockbackSkillReceiver`)를 붙인다. 마법사·암살자·골렘은 Warrior 변형이라 상속받는다. 설치 컴포넌트가 생성 때 `EnemyDefinition`에 맞는 C의 스킬 세트 프리팹(`Knight/Mage/Assassin/Golem AutomaticSkills`)을 자식 `Skills`로 만들고 스킬마다 `Configure(null, 소스, 정의)`·대상 레이어를 연결한다. 정의가 표에 없는 보스·잡몹은 아무것도 만들지 않고 소스를 끈다. 그래서 A 소유 잡몹 프리팹이나 보스 프리팹을 수정하지 않았고, 스킬 수치·시각 설정은 C의 프리팹 한 곳에 남는다. 메뉴 `Tools/SoulShift/Enemies/Setup Skill Attach`는 재실행해도 결과가 같다(프리팹 해시 동일).
- **시작 레벨·사용 스킬:** 레벨은 `IEnemySkillLevelSource`(1 → 5:00 이후 2 → 10:00 이후 3). 3개 스킬 모두 처음부터 쓴다(TBD).
- **대상 레이어(TBD):** TagManager에 Player 레이어가 없어 새로 만들지 않고 **Default**를 임시로 쓴다. 플레이어(레이어 0) 외에 Default 레이어의 `IDamageable`이 없다: 적 4종·보스·잡몹 프리팹의 모든 충돌체가 Default가 아님을 테스트로 확인한다. Player 레이어가 생기면 `EnemySkillSetInstaller.targetLayers`만 바꾸면 된다.
- **발동 거리(TBD):** 종류별 스킬 정의의 사거리·반경 계열(`range`·`radius`·`search_radius`·`jump_distance`) 레벨 1~3 최댓값 + 1유닛. 기사 7·마법사 6·암살자 6·골렘 7. 값 하나는 적 한 마리의 모든 스킬에 공통이다.
- **피해 배율:** 적 스킬 피해에는 기본 공격에 곱하는 `EnemyLifecycle2D.DamageMultiplier`를 적용하지 않는다(플레이어와 같은 수치, TBD). 테스트는 배율을 ×100으로 걸어도 피해가 늘지 않음을 확인한다.
- **성능:** 소스가 체력·상태이상·`EnemyBrain2D`·레벨 제공부를 캐시한다. 적 40마리가 동시에 스킬을 쓸 때 평균 3.8ms/프레임(헤드리스, 오류 로그 없음)이다. 스킬 내부의 `GetComponentsInParent`(피해·밀쳐내기 수신부 탐색)는 C 코드라 그대로다.
- **알려진 한계(#194 당시, 이후 #212로 C의 `SkillLeapAdapter`가 연결됨):** 골렘 진동 강하의 도약(`ISkillLeapReceiver`)을 받는 적 쪽 어댑터는 당시 없었다(범위 밖). 플레이어 쪽 피해·기절·둔화·밀쳐내기 수신부는 #202로 Player 프리팹에 이미 붙어 있다(테스트는 프리팹의 것을 재사용하고 없을 때만 붙인다). 대상 레이어는 아직 Default이며 #199의 Player 레이어 전환은 A·D와 맞춰 별도 작업으로 한다.
## 3. 현재 확인된 문서 충돌

- 기획서 v2.1에는 최종 보스전에서 일반 적·잡몹 추가 생성을 중단한다고 적혀 있다.
- 2026-10-02 회의에서는 중간·최종 보스전에도 일반 적과 잡몹을 계속 생성하기로 결정했다.
- (이력) 당시 개발 기준은 회의 결정이었고, 기획서 v2.6 §16도 보스 등장 중에도 일반 적·잡몹을 계속 생성한다고 개정했다.
- 2026-11-10(#329): 보스전 동안 일반 적·잡몹 생성·붕괴·영혼 60초를 **정지**하는 것으로 개정했다.
- 2026-11-12: 다시 개정해 **등장 연출(컷씬·필드 확장) 동안만 정지**하고, 필드 확장 종료 후 보스전 중에도 생성·붕괴·영혼 시간을 재개한다. 현재 개발·QA 기준은 이 규칙이다([01 §17](01_GAME_SPEC.md#17-2026-11-12-사용자-확정-규칙-차주-목표)).
- v2.6 PDF에는 11/10·11/12 개정이 아직 반영되지 않았다. 원본 기획서를 다음 버전으로 개정할 때 진행 규칙, 예외 상황, MVP 목록, 기존 TC-31을 함께 수정해야 한다.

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
| 2026-10-27 | #75 / feat/75-body-stat-scale | 육체 HP·이속 임시 단위 통일(당시 값, 현재 값은 #251 절; HP×10, 이속×0.3, 제안값·팀 합의 대기) | `PASS` | `Body_Golem` HP 15→150·이속 5→1.5, `Body_Assassin` HP 7→70·이속 13→3.9. 기사·마법사와 공격력·공속·사거리는 그대로다. Unity 6000.0.82f1 batch mode에서 컴파일 오류 0, 전체 EditMode 85개 통과(실패·스킵 0). 기사 12개, 골렘 15개(에셋 기대값 150·1.5로 수정), 암살자 16개(70·3.9로 수정), 마법사 21개, 적 근접 피해 7개 점검 통과. Play 모드 체감 확인(이속·생존 시간)은 `NOT_RUN`. |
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
| 2026-11-02 | #139 / fix/139-assassin-visual-scale (develop bf40bb1 기준) | 적 암살자 스프라이트 크기 0.85배 | `PASS` (프리팹 값) | `Enemy_Assassin`의 `Visual` 스케일 0.85, 충돌체 0.75×0.75 유지. 기사·마법사·골렘 스케일 1·충돌체 그대로. `Tools/SoulShift/Enemies/Build Enemy Prefabs`를 다시 실행해도 암살자 0.85가 유지됨(프로젝트 복사본 batch mode, 컴파일 오류 0, 누락 스크립트 0). `NOT_RUN`: Main Scene에서 다른 적과 크기 비교 육안 확인, `EnemyPrefabAnimationTests` 실행. 적 프리팹은 B 담당이라 리뷰 요청. |
| 2026-11-02 | #142 / feat/142-mob-shadow-a (develop bf40bb1 기준) | 그림자 잡몹 A 정의·프리팹·컨트롤러·드롭 요청 (`Docs/Checks/MobShadowAChecks.cs` 44개) | `PASS` (자동 점검) | Unity 6000.0.82f1 batch mode(프로젝트 복사본)에서 빌더 실행 후 44개 통과: 정의(시체 없음·추적·HP 30·공격력 3이 4종 적 최저값보다 낮음), 시트 임포트(32 PPU·Point·64×64 칸 32개), 컨트롤러(방향별 Idle_·Walk_ 상태, Death_/Corpse_ 없음), 프리팹(정의 연결·Enemy 레이어·충돌체가 4종보다 작음·`MobDropOnDeath` 있음·빙의 어댑터 없음), 시체 활성화 거부, 드롭 요청(설정 없음·시스템 없음이면 실패, 코인·물약 샘플이면 드롭 1개씩 생성). 컴파일 오류 0. `NOT_RUN`: Main Scene에서 실제 추적·공격·처치 육안 확인(TC-12·14), 사망 시 드롭(Main에 `DropSystem`과 `DropSettings` 에셋이 아직 없음), `SpawnSettings` 생성 목록 반영(D), 수치 체감(임시값, TBD-17). |
| 2026-11-02 | #142 / feat/142-mob-shadow-a (a930476) | Main Scene에서 그림자 잡몹 A 육안 확인 (TC-12·TC-14) | `PASS` (일부) | 박채연이 `Main` Scene Play 모드에서 메뉴 `Spawn Shadow Mob A Near Player`로 잡몹을 만들어 직접 확인: 잡몹이 보이고, 플레이어에게 접근해 공격하며, 영혼 공격으로 처치하면 시체 없이 사라지고, 빙의할 수 없는 것. 확인 결과는 사용자 보고이며 세부 수치는 남기지 않았다. 처음에 Hierarchy로 끌어다 놓으면 월드 (0, 0)에 생겨 화면 밖이라 안 보였고, 확인용 메뉴로 해결했다. 여전히 `NOT_RUN`: 사망 시 실제 드롭(Main에 `DropSystem`·`DropSettings` 에셋이 없음), `SpawnSettings` 생성 목록 반영(D), 수치 체감(임시값 TBD-17). |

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
- 변경(2026-11-03, #232): 빙의 직후 화면 전체가 보이다가 시간에 따라 좁아지고, 경계는 기획서 그림 1처럼 넓은 그라데이션으로 바꿨다. 붕괴 100의 반경은 고정값 9 대신 `FullScreenRadius`로 계산해 맵 끝에서도 처음에는 덮이지 않는다. 반경의 뜻을 "어두워지기 시작하는 지점"에서 "절반 어두운 지점"으로 바꾸고 `edgeSoftness`를 0.6에서 4.5로 넓혔다. 붕괴 50·30·10·0의 반경 값은 유지했다. 붕괴 25%의 그라데이션은 약 2.4~6.9유닛으로, 그림 1의 밝기 측정(약 1유닛부터 감소, 7유닛에서 거의 어두움, 10유닛에서 검정)과 비슷하다. 그라데이션 바깥이 완전 불투명인 것은 #124 그대로다. 위의 "경계 폭 0.6·붕괴 100 반경 9"는 변경 전이다. Unity 6000.0.82f1 batch Main 검증 **46/46 PASS**(Console 오류 0): 붕괴 100 덮인 픽셀 0(중앙·맵 구석), 75·50·25·10·0.2에서 암전 증가와 그라데이션 안쪽 투명·바깥 불투명, 실제 감소 중 시야 증가 없음·끊김 없음, PAUSE 고정, 영혼 전환·GAME_OVER 숨김, 재빙의 즉시 전체 화면. 셰이더는 현재 카메라 화면에 마스크를 합성해 쟀다(선형 색공간이라 알파 0.5가 감마 값 기준 약 0.3 어둡기로 측정됨). 전체 EditMode **648/648 PASS**(시야 19개). 주의: batch에는 렌더 루프가 없어 `WorldToViewportPoint`가 렌더 전까지 이전 카메라 위치 기준 값을 돌려주므로 카메라를 옮긴 검증은 한 번 렌더한 뒤 측정해야 한다. 미실행: 에디터 Play에서 Canvas와 HUD를 포함한 육안 확인, 실시간 2분 진행(시간 10배로 80초 분량만 확인).
- 리뷰 반영(PR #235): 붕괴 100의 전체 화면 반경(`FullScreenRadius`)이 플레이어의 뷰포트 위치로 매 프레임 계산돼 맵 끝에서 카메라가 멈추면 같은 붕괴 값에도 시야가 넓어졌다. 같은 육체 안에서는 가장 작았던 값 아래로만 따라가도록 `CollapseVisionProfile.LimitFullScreenRadius`를 추가했다(새 육체·새 런에서 붕괴가 다시 차오르거나 마스크가 꺼졌다 켜지면 다시 잡는다). 맵 끝으로 먼저 걸어가면 붕괴 100 근처에서 먼 모서리가 아주 조금 어두워질 수 있다(시야가 넓어지는 것보다 낫다고 판단한 임시 선택, TBD-08). 최신 develop(`50d8e10`)을 합친 상태에서 Unity 6000.0.82f1 batch: 전체 EditMode **664/664 PASS**(시야 17개, 새 2개 포함), `Validate Main Scene` 정적 검사 통과. 실제 Main Play 재검증(붕괴 값별 캡처)과 그라데이션 폭 4.5의 육안 확인은 `NOT_RUN`이며, 앞선 Main 46/46은 #212·#228 병합 전 결과다.
- 생성: `Tools > SoulShift > UI > Create Vision Mask Prefab` → `Art/UI/VisionMask.mat`·`Prefabs/UI/VisionMask.prefab`. `MainSceneBuilder`가 배치하고 gameFlow·player·collapse·viewCamera를 연결·검사한다.
- Unity 6000.0.82f1 batch mode(별도 worktree, 열린 에디터와 분리) 검증 **38/38 PASS**(Console 오류 0): `StageIndex` 경계값 11개, 셰이더 렌더(원 안 투명·원 밖 암전), 마스크가 Canvas 첫 자식·런타임 머티리얼 복사본, START 숨김, 영혼 PLAY 암전 없음, 육체 빙의 후 붕괴 100·51·50·31·30·11·10·1에서 단계값 적용, 단계 변경 보간, PAUSE 중 반경 고정·표시 유지, 맵 구석(5.5, 5.5)에서 카메라가 멈춘 채 중심이 플레이어 뷰포트(0.37, 0.49)와 일치, GAME_OVER 숨김, RESTART 후 영혼 시야로 즉시 복귀. 전체 EditMode **172/172 PASS**.
- 미실행: 실제 화면 육안 확인(암전 정도·가장자리 모양), 실시간 2분 붕괴 진행. 플레이어 청록 오라가 암전 중에도 보이는지(FR-U07)는 A 오라 구현 후 확인.

## 마법사 투사체 8방향 스프라이트와 소멸 이벤트 (2026-10-30, #106)

- `PlayerProjectileLauncher`: `directionalSprites`(32칸, 행 우선: 행 0~7 = S,SW,W,NW,N,NE,E,SE × 4열)를 지정하면 이동 방향의 행을 골라 그린다(`DirectionRow`, 각 방향 ±22.5°, 경계각은 시계 방향 쪽 행). 비우거나 칸 수가 32가 아니면 기존처럼 `projectileSprite` 한 장으로 동작한다. 풀에서 꺼낼 때마다 스프라이트·프레임이 처음부터 다시 정해진다.
- 프레임 순환: 4열을 `frameRate`(12fps)로 순환한다. 12fps는 **임시값(TBD)**.
- `event Action<Vector2> ProjectileHit`: 적중·수명 종료·맵 경계 제거 때 소멸 위치를 투사체당 1회 발행한다. 런 초기화·비활성화의 `ClearAll`은 발행하지 않는다. 경계 소멸 발행은 조율 담당 결정(임시, A가 원하지 않으면 제거).
- 속도·수명·사거리는 바꾸지 않았다(TBD). 아트 `mage_projectile_8dir.png`와 폴더 `.meta`는 PR #108에서 가져온 동일 파일이며 32칸으로 이미 잘려 있다.
- 이 PR은 시트를 Scene/Prefab에 연결하지 않았다(`MainSceneBuilder`는 Core 영역). 연결은 #108 쪽에서 `directionalSprites`에 시트의 32칸(이름 숫자 순)을 넣는다.
- 검증(Unity 6000.0.82f1 batch mode): `Docs/Checks/PlayerMageProjectileChecks.cs` 21개 → **31개 PASS**(방향 행 8방향·경계각·180° 이음매, 적중/수명/경계 이벤트 각 1회·중복 없음·ClearAll 미발행·구독자 없음, 시트 32칸, 프레임 순환, 풀 재사용 시 초기화, 단일 스프라이트 폴백). 변이 2건(방향 부호 반전, 이벤트 발행 제거)에서 해당 점검이 실패함을 확인했다. 전체 EditMode **253 통과 / 실패 0 / 건너뜀 0**, 종료 코드 0(구현 전 기준선도 253). `unity command`는 Pipeline 패키지가 없어 쓰지 못해, 임시 실행 파일(커밋 안 함)로 batch mode `-executeMethod` 실행했다.
- 미실행: PlayMode 테스트, 실제 화면 육안 확인(방향별 모양·크기·애니메이션 속도).

## 보스 공격 예고를 Telegraph 프리팹으로 교체 (2026-11-02, #206)

- A의 PR #190 프리팹(`Art/CombatFeedback/v1/Prefabs`)을 `BossPatternController`의 예고로 연결했다. 이전에 코드로 만들던 사각형·원 스프라이트 예고(`telegraphColor`·`telegraphSortingOrder`, 런타임 스프라이트 생성)는 제거했다. 아트 에셋은 수정하지 않았다.
- 충격파는 `Telegraph_Area`, 돌진은 `Telegraph_Charge`. 스케일 계산은 순수 함수 `BossTelegraphScale`(Bosses asmdef)이 맡는다: 충격파 루트 스케일 = 반경 ÷ 1.375(보이는 반경), 돌진 X = 폭 ÷ 0.875, Y = 길이 ÷ 3.59375(manifest의 115px ÷ 32PPU. A 요청의 "3.59"는 이 값의 반올림이라 정확한 값을 썼다), 길이·반경·폭이 0 이하·NaN·무한대이면 예고를 만들지 않는다. 돌진 예고는 루트를 돌진 방향으로 회전(+Y가 방향)하고 보스 위치와 끝점의 중간에 놓는다.
- 예고 프리팹은 `shockwaveTelegraphPrefab`·`chargeTelegraphPrefab`(SerializeField)로 받고 `Tools > SoulShift > Bosses > Setup Final Boss Patterns`가 `Boss_Final`에 연결한다(여러 번 실행해도 같은 결과). 참조가 비어 있으면 예고 없이 패턴만 실행한다. 중간 보스는 패턴이 없어 건드리지 않았다.
- 정리: 예고는 항상 하나만 있고, 공격 시작·패턴 종료·보스 사망·새 런·컴포넌트 비활성(`OnDisable`)·보스 파괴에서 지운다. 지울 때 먼저 비활성화해서 같은 프레임에 새 예고가 생겨도 겹쳐 보이지 않는다. 일시정지(timeScale 0)에서는 프리팹의 Animator(Scaled Time)가 멈춘다. 기절·밀쳐내기는 보스 면역이라 예고와 상호작용이 없고, 둔화되어도 돌진 예고의 길이·위치는 시작 시점 경로 기준으로 변하지 않는다.
- **방사형은 원래 예고가 없어서(예고 시간 0) 건드리지 않았다.** 추가하려면 `Telegraph_Area` 재사용(반경 기준 같은 방식)이 임시 방침이다.
- **임시값(TBD)**: 돌진 예고 길이는 둔화를 반영하지 않는 기본 이동 거리(속도 × 배율 × 지속 시간), 예고 폭 2유닛(`chargeTelegraphWidth`), 예고 정렬 -20(A 프리팹 값)은 그대로 사용. 컨트롤러가 꺼졌다 다시 켜질 때(OnDisable→OnEnable) 진행 중이던 예고는 다시 그리지 않는다.
- 검증(Unity 6000.0.82f1 batch mode): 신규 EditMode `BossTelegraphScaleTests` 17개(스케일·무효 입력·회전), 신규 PlayMode `BossTelegraphPlayModeTests` 11개(실제 `Boss_Final` 프리팹으로 충격파·돌진 예고의 크기·회전·위치·정렬 -20, 공격 시작·사망·새 런·비활성·파괴 시 제거, 동시에 하나, 방사형 예고 없음, 프리팹 참조 없음, 둔화·기절 면역, timeScale 0에서 Animator 정지). 변이 3건(공격 시작 시 정리 제거, 충격파 스케일 계수 변경, 비활성화 정리 제거)에서 해당 테스트가 실패함을 확인했다.
- 미실행: 화면 캡처·육안 확인(예고 모양과 보스 몸의 어울림), 실제 플레이 체감.

## 최종 보스 패턴 3개 (2026-10-30, #112)

- 문서에는 "최종 보스 약 3개 기본 패턴"(FR-B07)만 있고 구체 동작은 **TBD-11**이다. 아래는 모두 **임시값(TBD)**이다. 01_GAME_SPEC은 "바닥 범위 예고 패턴은 추가 개발 범위"라고 하나 명세서 v1.1에는 그 제외가 없어 충격파 예고를 단색 플레이스홀더로 넣었다(리뷰어 확인 요청).
- `BossPatternScheduler`(Bosses asmdef, 순수 C#)가 쿨다운 4초 → 예고 → 실행을 돌진 → 방사형 → 충격파 순서로 반복한다. `BossPatternController`(BossesIntegration)가 이동·피해·투사체·예고를 맡고 `Boss_Final` 프리팹에만 붙는다(`Tools > SoulShift > Bosses > Setup Final Boss Patterns`, 멱등). 순서는 `patternOrder`로 바꿀 수 있다.
- 돌진: 1초 예고(방향 선) 후 시작 시점의 플레이어 방향으로 최대 1초, 이속 ×3, 피해 공격력 ×1.5, 한 번 닿으면 그 돌진에서는 추가 피해 없음, 맵 경계에서 종료. 방사형: 8방향 `EnemyProjectile2D`(속도 8·수명 2초·판정 0.2, 임시), 피해 공격력 ×1. 충격파: 1초 예고(원) 후 보스 중심 반지름 4 안의 플레이어에게 공격력 ×1.2(판정은 플레이어 중심 거리).
- 피해는 `PlayerStateController.TakeDamage`에 `lifecycle.DamageMultiplier`를 곱해 넘긴다(영혼·무적·일시정지·게임 오버는 TakeDamage가 처리). 패턴 시전 중에는 `EnemyBrain2D`를 껐다 켜서 추적·접촉 공격을 멈춘다(EnemyBrain2D는 수정하지 않음). 죽은 보스는 다시 켜지 않는다.
- 정리: 보스 사망 시 패턴 중단·예고·남은 투사체 제거. 새 런(`RunResetRequested`)에서 패턴 초기화·예고·투사체 제거(구독은 OnEnable/OnDisable 짝). 투사체는 `EnemyProjectileRunResetCleanup`을 달아 발사자가 먼저 파괴돼도 재시작에 사라진다. 일시정지 중 scaled time으로 정지.
- 검증(Unity 6000.0.82f1 batch mode): 전체 EditMode **269 통과 / 실패 0 / 건너뜀 0**(기준선 260 + 스케줄러 9), 전체 PlayMode **50 통과 / 실패 0 / 건너뜀 0**(기준선 39 + 패턴 11), 종료 코드 모두 0. 사망 시 투사체 정리·돌진 중복 피해·투사체 런 초기화 정리·쿨다운 재시작을 각각 제거한 변이에서 해당 테스트가 실패함을 확인했다.
- 미실행: 육안 확인(예고 모양·돌진 체감·충격파 범위), 패턴 컴포넌트가 붙은 실제 프리팹으로의 CLEAR 전 과정(기존 `BossDirector` PlayMode 테스트는 통과), 메인 Scene에서의 실제 플레이. 보스 HP 1000(명세서 100)은 기존 값 그대로다.

### 철쇄 집행관 사슬 당기기 (AD-B07, 2026-11-15, #350, 제안, 팀 합의 대기)

- **범위:** 보스 패턴 모듈 1개(`BossChainPullPattern`, `BossPatternKind.ChainPull = 200`, #358의 `IBossPatternModule`)와 순수 단계 계산(`BossChainPullSequence`·`BossChainPullMath`)을 추가했다. 끌어당김은 병합된 #362의 `IPlayerPullReceiver`(`PullKind.Chain`)를 쓰며 플레이어 쪽 코드는 고치지 않았다. #351 사슬 회전·#352 내리찍기·#353 창살 가두기, 효과음(#372), 보스 수치(#374)는 하지 않았다. **의존:** #358 PR #388(패턴 공통 구조)은 develop에 병합됐고, 이 브랜치에는 develop을 병합해 반영했다(처음 올릴 때 포함한 #388 커밋 3개는 내용이 같아 중복되지 않는다).
- **흐름:** 예고선(스케줄러 예고 단계, 방향은 예고 시작 때 플레이어 위치로 고정) → 사슬 던지기(끝이 `throwSpeed`로 사거리까지) → 사슬 선분이 육체 플레이어에 닿으면 수신 지점에 `BeginPull`을 걸고 그 순간 피해 1회(`AttackDamage × damageMultiplier`) → 끌려오는 동안 사슬은 보스–플레이어를 이어 보인다 → 끌어당김이 끝나면(도착·만료·기절·영혼 전환) 사슬 회수 → 끝. 놓치면(사거리 끝) 피해·끌림 없이 회수만 한다. 끌어당김 종료는 수신 쪽 `IsPulled`로 확인하고, 알림이 없어도 `pullMaxSeconds + 0.25초` 뒤 회수로 넘어간다(안전 시간).
- **규칙:** 맞은 순간 피해는 1회뿐이다. 영혼은 사슬을 통과한다(피해·끌림 없음, `Chain`은 육체만 받는다). 빙의 연출 중 무적인 육체도 수신 쪽이 거절해 맞지 않은 것으로 보고 사슬은 계속 날아간다. 끌림 이동·벽·장애물은 플레이어의 `Rigidbody2D`가 처리해 맵 경계를 넘지 않는다. 정지(ESC·선택창)·기절·밀쳐내기·사망 중에는 컨트롤러가 모듈 호출을 멈추고, 사망·새 런·게임 오버·클리어·비활성에서는 `Cancel`/`OnDisable`이 예고·사슬·끌어당김(`EndPull`)을 지운다. 사슬 동안 보스 속도는 0으로 고정한다(끌려온 플레이어가 보스 충돌체를 밀어 보스가 미끄러지는 것을 막기 위함, 큰 보스에서 확인).
- **임시값(TBD, Inspector):** 예고 1.0초 · 사거리 6 · 판정 반폭 0.35(예고선 폭 0.7) · 던지기 속도 18 · 회수 0.25초 · 피해 ×0.8 · 끌림 속도 10 · 멈춤 거리 1.2(보스 중심 기준, 보스 충돌체 반지름보다 작으면 충돌로 먼저 멈춘다) · 끌림 최대 1.5초 · 플레이어 판정 반지름 0.3. 사슬 표현은 최호석의 `feat/351-352-executioner-patterns` 브랜치에 있는 임시 `BossChainVisual`(LineRenderer)을 같은 내용·같은 `.meta`로 가져왔다(그쪽이 먼저 병합되면 충돌 없이 합쳐진다). 번호 `ChainPull = 200`도 그쪽이 예약한 값이다.
- **중간 보스 부착(2026-11-15 리뷰 반영):** #407이 병합돼 `BossExecutionerPatternPrefabSetup`(메뉴 `Setup Executioner Patterns (Boss_Mid1)`)에 사슬 당기기를 더했다. 모듈 `BossChainPullPattern`을 붙이고 기본 순서는 내리찍기 → 사슬 회전 → 사슬 당기기(임시, TBD)다. 설치를 다시 실행해도 프리팹에 창살 가두기(#353) 모듈이 있으면 순서 끝에 ChainFence를 유지한다. `Boss_Mid1.prefab`에는 이 설치를 실행한 결과(모듈 1개·순서 끝 `ChainPull`)를 반영했다. 창살 가두기 부착은 #353 쪽 메뉴(`Add Chain Fence Pattern (Boss_Mid1)`)로 따로 하며 이 PR에서는 붙이지 않았다.
- **열린 PR과 충돌 가능:** #388(선행), 351/352 브랜치(`BossPatternScheduler`의 enum 구역 주석 줄, `Boss_Mid1.prefab`), #381은 병합되어 이 모듈의 피해 호출도 호출 시점의 보스 `GameObject`를 attacker로 넘긴다(2026-11-15).
- 검증(Unity 6000.0.82f1 batch mode, macOS, develop `92a27a23` 병합 후 로컬): 신규 EditMode `BossChainPullSequenceTests` 14개·`BossChainPullMathTests` 8개 포함 전체 EditMode **1435 통과 / 실패 0 / 건너뜀 0**, 전체 PlayMode **1076 통과 / 실패 0 / 건너뜀 0**(`BossChainPullPlayModeTests` 12개와 집행관 부착 확인 테스트 포함, 종료 코드 모두 0). 전체 PlayMode 실행 중 일부 테스트가 `Boss_Final.prefab`·`TimeManager.asset`을 고쳐서 커밋 전에 되돌렸다. 게임 화면에서 사슬 당기기가 실제로 나오는지 눈으로는 확인하지 않았다(D 확인 예정).
- NOT_RUN: 화면 캡처·육안 확인(예고선과 사슬 모양, 끌림 체감), 중간 보스에 붙인 실제 Main 실행, 사슬 효과음(#372), 사슬·모션 아트(A), 전체 PlayMode, Windows 실행, 다른 PR 브랜치와 합친 상태의 실행.

### 보스 패턴 공통 구조와 #358 연속 돌진 (AD-B09, 2026-11-14, #358, 제안, 팀 합의 대기)

- **범위:** 나머지 보스 패턴 11개(#350~357, #359~361)가 서로 다른 파일에 쌓이도록 확장 지점을 만들고, 첫 사례로 영혼 사냥꾼 연속 돌진 1개만 구현했다. 중간 보스에 패턴을 붙이는 작업·다른 패턴·보스 수치(#374)·효과음(#372)·플레이어 끌어당김(#362)은 하지 않았다. **제안, 팀 합의 대기:** 구조·번호 규칙·기본 순서·수치 모두 임시안이다.
- **구조(선택지 B, 추천):** 패턴 하나 = `IBossPatternModule`을 구현한 MonoBehaviour 하나(새 파일). 컨트롤러(`BossPatternController`)는 순서·시간(`BossPatternScheduler`)과 공통 정지·정리를 맡고 모듈을 `GetComponents`로 찾아 위임한다. 기존 돌진·방사형·충격파는 컨트롤러에 그대로 두어 동작·수치·테스트가 바뀌지 않는다(기존 `BossPatternPlayModeTests`·`BossPatternSchedulerTests`는 수정 없이 통과). 다른 선택지: A 컨트롤러에 계속 추가(11개 PR이 같은 파일·switch를 건드려 병렬 불가), C ScriptableObject 패턴 에셋(기존 클래스·프리팹 대규모 개편). 추천 B의 이유는 "가장 작은 변경"이면서 기존 3패턴이 구조적으로 불변이고 새 패턴이 새 파일로만 늘어나기 때문이다.
- **계약(`IBossPatternModule`):** `Kind`·`Timing`(예고·실행 시간)·`Bind(host)`·`BeginTelegraph`·`BeginActive`·`Tick`·`FixedTick`·`Finished`·`Cancel`. 컨트롤러가 보장하는 것: 일시정지·기절·밀쳐내기·등장 연출·사망 중에는 `BeginTelegraph/BeginActive/Tick/FixedTick`을 부르지 않는다(시간 정지), 패턴 시작 때 추적(`EnemyBrain2D`)을 끄고 진행 중인 일반 공격을 피해 없이 취소한다, 사망·새 런·비활성에서 `Cancel`을 부르고 예고(슬롯 1개)·FX는 컨트롤러가 함께 지운다. 모듈이 만든 소환물·투사체는 `Cancel`에서 모듈이 직접 지운다.
- **호스트 API(컨트롤러 internal):** `DirectionToTarget`, `ScaledDamage`(= `BossPatternMath.ScaledDamage`: 공격력 × 패턴 배율 × `DamageMultiplier`), `CreateTelegraph/ClearTelegraph`, `PlayHeld/PlayTimed`, `ChargeWidthFor`, `StepCharge`(경계·충돌체 검사 포함 돌진 한 걸음), `TryDamagePlayerOnContact`(충돌체 겹침 시 피해 1회), `EndPattern`(실행 구간 조기 종료), `Body`·`MovementFx`·`MoveSpeed`·`ChargeTelegraphPrefab`.
- **공통 규칙 4가지(조율 담당 요청 반영):** ① **게임 상태 정리:** 컨트롤러가 `GameFlow.StateChanged`도 구독해 게임 오버·클리어·타이틀로 가면 모듈 `Cancel`·예고·추가 예고·투사체·FX를 지운다. **기존 3패턴 동작 변화:** 이전에는 게임 오버 중 정지한 화면에 예고·투사체가 남았고 이제는 사라진다. 몸체 자세 유지(결과 화면 뒤)·새 런에서 해제 정책과 스케줄러 초기화는 그대로 새 런이 맡는다(기존 `FinalBossVisualPlayModeTests.GameOverDuringCharge_KeepsPoseFrozen…` 통과). ② **추가 예고 API:** 슬롯 1개 경로(`CreateTelegraph`)는 그대로 두고 `CreateExtraTelegraph`/`RemoveExtraTelegraph`로 여러 개를 만든다. 호스트가 목록으로 추적해 실행 시작·패턴 종료·사망·새 런·게임 오버·비활성에서 전부 지운다(감시안·사슬 회전·창살용). ③ **돌진 한 스텝 계산 분리:** `BossChargeStepMath`(Bosses, 순수 C#: 속도·다음 이동량·충돌체 포함 경계 검사)를 새로 만들고 `StepCharge`와 연속 돌진이 쓴다. 기존 돌진 줄(`FixedUpdate` 돌진 분기·`TryChargeHit`)은 건드리지 않았다(정리는 후속). #361 분신은 같은 함수를 쓰면 된다. ④ **이벤트 규칙:** `PatternStarted`(예고 시작) → `PatternActivated`(실행 시작, 신규) → `PatternFinished`(종료)를 패턴마다 한 번씩, 모듈 패턴도 컨트롤러가 같은 시점에 낸다(모듈이 직접 부르지 않는다). 사망·새 런·게임 오버로 취소되면 Finished는 오지 않는다. #372 효과음은 `BossPatternKind` 값으로 매핑한다.
- **종류 번호 규칙:** `BossPatternKind`는 번호를 명시한다(Charge 0·Radial 1·Shockwave 2 불변). 영혼 사냥꾼 1xx(ChainCharge 100), 집행관 2xx, 감찰관 3xx 구역을 주석 줄로 나눠 병렬 PR이 같은 줄을 건드리지 않게 했다. 번호는 `patternOrder`에 직렬화되므로 한 번 정한 번호는 바꾸지 않는다. 모듈이 없는 종류가 순서에 있으면 경고 후 건너뛴다(전부 건너뛰면 기본 3패턴).
- **패턴 하나 추가하는 방법(5단계):** ① `BossPatternKind`의 보스 구역에 번호를 명시해 한 줄 추가 ② `BossesIntegration/`에 `IBossPatternModule` 구현 MonoBehaviour를 새 파일로 만든다(시간 계산은 `Bosses/`의 순수 클래스로 분리해 EditMode 테스트) ③ 피해는 `host.ScaledDamage`와 `PlayerStateController.TakeDamage` 경로로만, 만든 객체는 `Cancel`에서 지운다 ④ 프리팹에는 컴포넌트를 붙이고 `patternOrder` 끝에 넣는 설치 메서드를 `BossPatternPrefabSetup`에 추가(멱등) ⑤ **패턴마다 새 테스트 파일**을 만들어 EditMode(단계·취소) + PlayMode(예고→피해 1회·정지·사망·새 런·등장 연출·이벤트 순서)를 `BossChainChargePlayModeTests` 형식으로 추가(공통 규칙 테스트는 `BossPatternFoundationPlayModeTests`).
- **#358 연속 돌진(`ChainCharge`, `BossChainChargePattern`):** 신규 패턴으로 구현했다. 근거: 기존 `Charge`에 횟수를 넣으면 기존 돌진 동작·수치(`chargeHit` 1회, 1회 돌진)와 컨트롤러 핵심 줄이 바뀌고 열린 PR #381(피해 호출에 attacker 인자)과 충돌한다. 돌진 이동·경계 검사·접촉 피해는 컨트롤러 공용 메서드로 재사용한다. 흐름: 첫 예고(스케줄러 예고 단계) → 돌진 1 → 예고 → 돌진 2 → … → 끝. 방향은 예고가 시작될 때의 플레이어 위치로 고정하고 돌진 사이마다 다시 겨눈다. 돌진 한 번에 피해 최대 1회, 영혼·무적은 `TakeDamage`가 처리한다. 단계 계산은 `BossChainChargeSequence`(순수 C#).
- **임시값(TBD, Inspector):** 횟수 3(2~5 허용, 이슈 기준 2~3) · 첫 예고 0.8초 · 재예고 0.5초 · 돌진 0.6초(속도 배율 3 → 최대 거리 이속 2 × 3 × 0.6 = 3.6) · 피해 배율 1.0 · 예고 폭은 보스 충돌체 폭. `Boss_Final` 기본 순서는 돌진 → 방사형 → 충격파 → **연속 돌진**(앞 3개 순서 불변, 마지막 추가는 임시, Inspector에서 뺄 수 있다). `Tools > SoulShift > Bosses > Setup Final Boss Patterns`가 모듈을 붙이고 순서에 없으면 끝에 더한다(멱등).
- **중간 보스에 같은 컨트롤러를 붙일 수 있는가:** 코드상 가능하다(필수 의존은 `EnemyLifecycle2D`·`Rigidbody2D`뿐이고 몸체 모션이 없으면 `EnemyAnimator2D.PlayOneShot`이 false로 무시한다). 이번엔 붙이지 않았다. 붙일 때 필요한 것: 프리팹에 컨트롤러+모듈, 보스별 `patternOrder`, `BossPatternPlayModeTests.OnlyFinalBossPrefabHasPatternController` 갱신, `BossPatternPrefabSetup` 일반화.
- **열린 PR과 충돌 가능:** #381(`BossPatternController` 피해 호출 4줄 — 기존 줄은 건드리지 않았고 새 `TryDamagePlayerOnContact`의 `TakeDamage`는 병합 뒤 attacker 인자 추가 필요), #332(`Boss_Final.prefab` immuneToAllyConversion 한 줄), #335·#384·#330(Docs/03). 병합 순서에 따라 프리팹·문서는 수동 해결이 필요할 수 있다.
- **#381 병합 반영(2026-11-15):** 패턴 피해가 호출 시점에 잡은 보스 `GameObject`를 attacker 인자로 넘긴다(`TryDamagePlayerOnContact`에 `TakeDamage(amount, attacker)` 적용, 기존 돌진·충격파·투사체는 #381에서 이미 반영). 테스트 `BossPatternAttackerPlayModeTests`.
- 검증(Unity 6000.0.82f1 batch mode, Windows): 전체 EditMode **1102 통과 / 실패 0 / 건너뜀 0**(신규 20: `BossChainChargeSequenceTests` 12·`BossPatternMathTests` 4·`BossChargeStepMathTests` 4), 종료 코드 0. PlayMode는 신규 `BossChainChargePlayModeTests` 13개(예고 뒤 지정 횟수 돌진·돌진마다 피해 1회·재예고·재조준·영혼 무피해·일시정지·사망·새 런·등장 연출·환경 공격 동시·모듈 없는 종류 건너뜀·프리팹 순서)와 기존 `BossPatternPlayModeTests` 10개(수정 없음)를 포함해 패턴 관련 15개 클래스 **210 통과 / 실패 0 / 건너뜀 0**(공통 규칙 `BossPatternFoundationPlayModeTests` 9개 포함: 이벤트 순서·추가 예고·게임 오버/클리어 정리), 종료 코드 0. **전체 PlayMode는 이 환경에서 develop 기준선도 실패한다:** develop `702b954` 732개 중 576 통과·156 실패, 이 브랜치 744개 중 621 통과·123 실패, 종료 코드 모두 2. 실패는 `BossArrivalSequencePlayModeTests`가 먼저 `More than one global light on layer Default` 오류를 내며 뒤 테스트로 번지는 오염 유형이다. 이 브랜치에만 있는 실패 4건(신규 연속 돌진 3건 + `EnemySkillAttachPlayModeTests.DisabledThenEnabledEnemy_ResumesCasting`)은 같은 오염 구간의 시간 초과이며 단독·관련 묶음 실행에서는 통과한다(위 201). 오염 원인 정리는 이번 범위가 아니다.
- NOT_RUN: 화면 캡처·육안 확인(예고 모양·돌진 모션·카메라 흔들림 체감), 중간 보스에 붙인 실행, macOS 실행, 다른 PR 브랜치와 합친 상태의 전체 실행, 패턴 효과음(#372).

### 영혼 사냥꾼 나선형 탄막 (AD-B09, 2026-11-14, #360, 제안, 팀 합의 대기)

- 기존 방사형(`Radial`)은 그대로 두고 신규 패턴 `SpiralBarrage = 102`(`BossSpiralBarragePattern`, 모듈)를 `Boss_Final` 순서 맨 끝에 더했다(`Tools > SoulShift > Bosses > Setup Spiral Barrage Pattern (#360)`, 멱등). 흐름: 예고 0.9초(팔마다 방향 선 하나, 시작 방향 = 예고 때 플레이어 쪽) → 실행 시작과 함께 예고가 지워지고 첫 발사 → 0.12초마다 팔 2개(180° 간격)가 한 번에 14°씩 시계 방향으로 돌며 24회 발사(탄 48발) → 0.4초 마무리. 각도·간격 계산은 `BossSpiralMath`·`BossSpiralBarrageSequence`(순수 C#), 탄은 `BossSpiralProjectileFirer`가 `EnemyProjectile2D`(수정 없음)로 쏜다(감찰관 세션의 `BossProjectileLauncher`와 이름을 달리했고 통합 때 합친다). 탄 속도 6·수명 3.5초·판정 0.2·피해 배율 0.6(탄 하나에 최대 1회, 영혼·무적은 `TakeDamage`가 처리)은 모두 Inspector 임시값(TBD)이다. 일시정지(timeScale 0)에서는 발사와 탄이 함께 멈추고, 보스 사망·새 런·게임 오버·비활성에서는 예고와 날아가는 탄을 모두 지운다(정상 종료 때는 이미 쏜 탄이 수명·경계까지 남는다, 방사형과 같다). 이 PR은 육안 확인·효과음(#372)·전체 PlayMode를 실행하지 않았다.

### 영혼 감찰관 추적 광선·감시안 소환 (AD-B08, 2026-11-14, #354 #355, 제안, 팀 합의 대기)

- `Boss_Mid2`에 `BossPatternController`와 모듈 2개를 붙였다(순서 TrackingBeam=300 → WatcherEyes=301, 기존 돌진·방사형·충격파는 쓰지 않음). 두 패턴은 예고(조준선 추적·눈알 충전)에 시간이 흘러야 해서 스케줄러 예고 시간을 0으로 두고 예고·판정을 실행 구간 안에서 센다(그래서 `PatternActivated`가 추적·충전 시작에 온다, 효과음 #372 연결 시 유의). 추적 광선: 추적 1.6초(최대 90도/초) → 고정 0.5초(폭 1.2로 넓어짐) → 발사 0.9초, 틱 0.3초마다 빔 안 플레이어에게 피해 배율 0.5(틱당 최대 1회, 길이 16·맵 경계에서 자름). 감시안: 눈알 3개(동시 상한 6)를 플레이어 둘레 4~8에 설치, 충전 1.2초(예고 원) 뒤 조준 직선탄 2회(탄 속도 7·수명 3·배율 0.6). 눈알은 체력·충돌체가 없는 표시 전용이라 처치 수·드롭·아군 전환(#332)·스킬 대상이 아니며, 패턴 종료·사망·새 런·게임 오버·비활성에서 모두 사라진다(날아가던 탄은 정상 종료에서는 수명까지, 취소에서는 즉시 제거). 탄 발사는 #357과 공유할 `BossProjectileLauncher`로 분리했고 `EnemyProjectile2D`는 수정하지 않았다. 열린 질문: 눈알이 장애물 위에 놓여도 되는가, 눈알을 부술 수 있어야 하는가, #357 장애물 정의(§68 충돌). 모든 수치는 Inspector 임시값(TBD)이다.

### 영혼 감찰관 유도탄 살포·순간이동 (AD-B08, 2026-11-14, #357 #356, 제안, 팀 합의 대기)

- `Boss_Mid2` 순서가 추적 광선(300) → 감시안(301) → 유도탄 살포(303) → 순간이동(302)이 됐다(조율 담당이 확정한 추천안). 유도탄(`BossHomingBarragePattern`, `BossHomingProjectile`): 보스 둘레 예고 0.8초 뒤 플레이어 방향 90도 부채꼴로 4발, 탄은 속도 3.5·수명 4초·최대 회전 60도/초로 플레이어를 느리게 쫓고 수명이 끝나거나 맵 경계에 닿으면 사라진다. 장애물은 통과하고(GAME_SPEC §68) 영혼일 때도 유도는 계속되며 피해만 TakeDamage에서 무시된다. `EnemyProjectile2D`는 수정하지 않았고 발사·정리는 #355와 공유하는 `BossProjectileLauncher.FireHoming`이 맡는다(정상 종료에서는 탄이 수명까지 남고 취소·사망·새 런·게임 오버에서는 즉시 제거). 순간이동(`BossTeleportPattern`): 사라짐 0.4초(무적) → 숨음 0.6초(충돌체·스프라이트 끔, 도착 위치에 예고 원) → 도착해 나타남 0.6초(예고 유지, 무적 해제) → 반지름 3 원형 타격 1회(배율 1.0) → 마무리 0.3초. 도착 위치는 플레이어 둘레 2.5~5에서 몸체 전체가 맵 안이고 Obstacle 레이어와 겹치지 않는 곳만 쓰며 못 찾으면 제자리에 나타난다. 무적·충돌체·스프라이트는 이 모듈이 바꾼 것만 나타날 때·종료·취소(사망·새 런·게임 오버·비활성)에서 원복하며 `EnemyHealth`·`EnemyLifecycle2D`는 수정하지 않았다. 모든 수치는 Inspector 임시값(TBD)이다.

### #353 철쇄 집행관 창살 가두기 (2026-11-15, #353, 제안, 팀 합의 대기)

- 신규 패턴 `ChainFence = 203`(`BossChainFencePattern`, 순수 계산 `Bosses/BossFenceLayout`, 울타리 오브젝트 `BossChainFence`). 예고(Telegraph_Area, 위치 고정) → 실행 시작에 플레이어 주위 링 울타리 생성(플레이어가 링 안일 때만, 피했으면 울타리 없이 종료) → 지속 시간 유지 → 종료·취소 때 즉시 제거. 울타리는 Obstacle 레이어 충돌체라 육체만 막고 영혼은 기존 규칙대로 통과하며, 플레이어·맵 경계·카메라 코드는 수정하지 않는다. 피해는 주지 않는다. 링 중심은 맵 안쪽(PlayableArea)으로 당기되 플레이어가 링 밖이 되면 당기지 않고 맵 밖 조각만 뺀다. 임시값(TBD, Inspector): 예고 1초 · 지속 4초 · 반지름 3.5 · 두께 0.5 · 조각 16개. 집행관 프리팹 연결은 멱등 메뉴 `Tools/SoulShift/Bosses/Add Chain Fence Pattern (Boss_Mid1)`로 #351·#352 병합 뒤 한 번 실행한다(이 브랜치는 프리팹 무수정).

### 철쇄 집행관 내리찍기·사슬 회전 (#352 #351, 2026-11-14, 제안, 팀 합의 대기)

- **범위:** 중간 보스 1(`Boss_Mid1`)에 `BossPatternController`와 신규 모듈 `BossGroundSlamPattern`(`GroundSlam=202`)·`BossChainSweepPattern`(`ChainSweep=201`)을 붙였다(순서 내리찍기 → 사슬 회전, 멱등 설치 메뉴 `Setup Executioner Patterns`). 내리찍기: 예고 시작 때 플레이어 위치에 원형 예고(고정), 예고가 끝나면 원 안 육체에 피해 1회+기절, 놓쳐도 재시도 없음. 사슬 회전: 보스는 제자리, 사슬이 틱(프레임 누적 각도 구간)으로 훑으며 맞으면 재피격 간격, 영혼·무적은 `TakeDamage`가 걸러 피해 없음, 무적이 끝나면 다음 닿는 틱부터 맞음(Q6 추천). 사슬 표현은 임시 `BossChainVisual`(LineRenderer, #350도 재사용). #353 창살 가두기는 구현하지 않고 설계만 남겼다. **임시값(TBD):** 내리찍기 예고 1.2초·반경 2.5·피해 ×1.5·기절 1초·후딜 0.6초 / 사슬 회전 예고 1초·길이 4.5·굵기 0.8·180도/초·720도(두 바퀴)·시계 방향·피해 ×0.8·재피격 0.5초. 효과음은 #372, 모션·사슬 아트는 연결하지 않았다.

### 보스 패턴 추가 3종: 철쇄 진군·교차 광선·영혼 폭탄 (AD-B10~B12, 2026-11-17, #503 #504 #505, PR #506 #507 #508, 제안, 팀 합의 대기)

- **범위:** 팀장 요청으로 보스당 새 패턴 1개를 `IBossPatternModule` 모듈로 추가했다. 철쇄 집행관 철쇄 진군(`ChainMarch = 204`, #503, PR #506), 영혼 감찰관 교차 광선(`PrismCross = 304`, #504, PR #507), 영혼 사냥꾼 영혼 폭탄(`SoulBomb = 104`, #505, PR #508). 모두 각 보스 패턴 순서 끝에 추가했고 기존 패턴 순서·동작은 바꾸지 않았다. 기획서 항목은 명세서 18.8 AD-B10~12다. 이 절은 문서 PR이며 코드·프리팹·시험은 건드리지 않았다. PR #506은 2026-11-17 develop에 병합됐고 #507·#508은 열려 있다.
- **임시값(TBD, 모두 Inspector, 출처는 각 PR 브랜치의 패턴 클래스 기본값):**
  - 철쇄 진군(`BossChainMarchPattern`): 예고 0.9초 · 충격 5개 · 충격 반경 1.0 · 충격 간격 0.25초 · 첫 충격 거리 1.5 · 경로 상한 8(보스 기준) · 피해 배율 0.8(충격당 1회) · 후딜 0.5초 · 충격 표시 0.2초. 맵 경계는 충격 중심이 이동 가능 범위 밖이면 그 충격부터 뒤를 자르는 임시 규칙이다(원 전체 기준 아님).
  - 교차 광선(`BossPrismCrossPattern`): 예고 1.0초 · 발사(회전) 1.2초 · 회전 45도(선형) · 광선 폭 0.6 · 한쪽 최대 길이 40(맵 경계가 가까우면 경계) · 예고선 폭 비율 0.35 · 끝 위치 안내선 투명도 0.35 · 시작 각도 0도 · 회전 방향 시전마다 번갈아(첫 시전 반시계) · 피해 배율 1.0(광선당 1회, 최대 2회). 지속(틱) 피해 대신 광선당 1회로 구현한 것은 임시 선택이다.
  - 영혼 폭탄(`BossSoulBombPattern`): 구체 3개 · 소환 연출 0.8초 · 폭발까지 5초(마지막 1초가 폭발 예고 링, 구체 정지) · 폭발 반경 2.0 · 피해 배율 1.2(구체당 1회) · 구체 체력 = 육체 기본 공격 피해 × 2.5(없으면 12 기준) · 이동 속도 = 플레이어 육체 이속 × 0.5(없으면 5 기준) · 소환 반지름 3~4 · 구체 충돌 반지름 0.5 · 정지 거리 0.3. 구체는 처치 수·드롭·시체·빙의 대상이 아니며(분신과 같은 구조) 플레이어 자동 공격으로 부술 수 있다.
- **열린 규칙(AD-Q 후보, 합의 필요):** 교차 광선의 지속 피해 여부·회전 방향 규칙·환경 공격 감시 광선과의 시각 구분, 철쇄 진군의 인접 원 겹침 허용과 맵 경계 자르기 기준, 영혼 폭탄 구체가 장애물을 피해 가는지(현재는 맵 범위만 제한)와 보스 충돌체와의 상호작용. 모두 플레이 후 조정하며 수치 최종 확정은 AD-G01·#374 흐름을 따른다.
- **효과음:** 예고·실행 ID(`boss.warning.chain_march`/`boss.chain_march`, `boss.warning.prism_cross`/`boss.prism_cross`, `boss.warning.soul_bomb`/`boss.soul_bomb`)는 #372 훅에 연결했지만 전용 클립은 없고 기존 클립을 임시로 재사용한다(실제 청취는 NOT_RUN). 예고 도형·구체·폭발 아트도 임시 도형이며 아트는 #431류 후속이다.
- **시험(각 PR 작성자 보고, 범위 한정 필터):** 철쇄 진군 EditMode 145/0/0 · PlayMode 187/0/0, 교차 광선 EditMode 187/0/0 · PlayMode 279/0/0, 영혼 폭탄 EditMode 97/0/0 · PlayMode 162/0/0(통과/실패/건너뜀, 종료 코드 모두 0). 이 문서 PR은 문서만 바꾸었으므로 시험을 실행하지 않았다(NOT_RUN).
- **NOT_RUN:** Main 씬 직접 플레이, 육안 확인(철쇄 진군 예고 띠·원 모양과 정렬, 교차 광선 회전 가독성·색과 환경 공격 감시 광선과의 구분, 영혼 폭탄 구체 모양·폭발 예고 링 크기), 효과음 임시 클립 청취, 전체 EditMode·PlayMode, 세 PR을 합친 상태의 실행. 세 PR은 `BossPatternScheduler` 열거형, `SoulEnemySfx`·`SoulSfxTemporaryClips`, `BossPatternSfxPlayModeTests`의 인접 줄을 함께 고쳐 병합 순서에 따라 수동 병합이 필요할 수 있다.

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

### 획득 연출 실제 에셋 초기안 (2026-11-02, #178)

- **구현:** 기존 DropSystem을 기반으로 한 C 전용 `DropSystemWithFeedback.prefab` Variant. 같은 루트 DropCollectionFeedback·전용 World 공간 파티클2개·AudioSource·코인/물약 클립을 내부 연결했다. 기존 DropSystem/DropItem Prefab·확률/수량/HP 정책과 게임 코드는 보존했다.
- **초기 연출값:** 코인 금빛/물약 청록빛의 사각 조각6개, XY 확산, 수명0.2~0.35초, 종류별64개 상한, 자동방출/Play On Awake 없음. URP Particles/Unlit 알파 투명 머티리얼. 전용2D AudioSource Volume0.25/Priority160. Inspector 조정용 초기안이며 확정 밸런스가 아니다.
- **실제 효과음:** 외부 녹음·샘플 없이 사인파/엔벨로프로 로컬 합성한 Coin0.16초/Potion0.24초 Mono PCM16/44100Hz WAV. 개별 파일 peak0.45·시작/끝0. Unity PCM/Decompress On Load. 실제 게임 믹스의 음량/청취 검증과 구분한다.
- **PASS:** develop `c1efffa` 독립 복사본 Unity6000.0.82f1 전체 EditMode **620/620**, PlayMode **166/166**(신규8·실패/스킵0). 원본DropSystem 의존/참조, 실제클립 비무음·finite/peak/끝점/형식, 실제 엔진 재생, 종류별 방출·물약 거절, 32회 획득의 동일 emitter/AudioSource/풀1개 재사용·입자64개 상한, 초기화/비활성/재구독, 실제수명 소멸 확인. C#207개 원문/검증본 일치, GUID 중복없음·공백PASS.
- **독립 시각 PASS:** 실제 URP 그래픽 렌더 확대PNG를 열어 금빛/청록빛·투명도·XY 퍼짐 확인. 최초 수동 미리보기는 Play 시작 누락으로 비었고, XY 확산 보완 중 속도 곡선 모드 경고를 수정했다. 최종 렌더는 각6개/Shader지원/XY좌표와 경고 해소 확인. `/private/tmp/soulshift-drop-feedback-assets-1102/feedback-preview.png`, `preview-verified.log`.
- **산출물/직접 확인:** 같은 폴더의 `{edit-final,play-final}.xml`, `audio-check.json`, 합성 스크립트 `author_audio.py`. Test Runner → PlayMode → `DropFeedbackAssetTests`. Inspector/미리듣기/D 연결은 `Skills/README.md` #178 절.
- **D 후속 / NOT_RUN:** Main의 DropSystem 참조를 새 Variant 하나로 맞추고 기존시스템 중복배치 금지. 기존 RunInventoryReset에 `DropCollectionFeedback.ResetForNewRun()` 호출 추가 필요. PickupAudio의 D SFX믹서·공통Pause 정책 연결, 실제Main배경 가독성/청취·최종믹스·15분Profiler·Windows빌드 미검증. 물약 실제HP/최대HP정책은 A 소유다. 독립 확대 렌더와 Main 통합 완료를 구분하며 TC-12/13/20 전체 완료로 표시하지 않는다.

### 적 상태이상 수신 인터페이스 (2026-11-02, #146, develop a0c2072 기준)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-02 | feat/146-enemy-status-effects | 적 상태이상(기절·둔화·밀쳐내기) 인터페이스·구현·브레인·보스 패턴 연동, 프리팹 8종 부착 | PASS | Unity 6000.0.82f1 batch mode. 기준선 EditMode 294/294. 변경 후 EditMode 308/308(새 14개), PlayMode 75/75(새 8개), 종료 코드 0. 핵심 로직(기절 분기 제거·둔화 배율 무시)을 일부러 망가뜨리면 3개가 실패함을 확인했다. NOT_RUN: 실제 스킬 호출을 통한 확인(C 스킬 코드 병합 후), 시각 표시·효과음(범위 밖). |
| 2026-11-02 | feat/146-enemy-status-effects (PR #148 리뷰 수정, develop d8c3733 병합 후) | 기절·밀쳐내기 중 남은 공격 쿨다운 보존 | `PASS` | 리뷰어 재현(첫 공격 직후 `ApplyStun(AttackInterval+0.3)`)을 실제 `Enemy_Warrior` 프리팹 PlayMode 테스트로 추가해 수정 전 5개 실패를 확인했고 수정 후 통과했다. 새 PlayMode 6개: 기사 기절·마법사(원거리) 기절·밀쳐내기·기절 겹침 갱신·`EnemyBrain2D` 껐다 켜기·둔화는 공격 주기 불변. 전체 EditMode 323/323, PlayMode 86/86, 종료 코드 0. 쿨다운 보존 로직 중 밀쳐내기 분기를 제거하면 해당 테스트가 실패함을 확인했다. 오차는 FixedUpdate 한 칸(0.02초) 이내. |

### 적 스킬 레벨 규칙 (2026-11-02, #149, develop 4448922 기준)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-02 | feat/149-enemy-skill-level | 적 스킬 레벨 계산·제공 컴포넌트·인터페이스·프리팹 부착 | `PASS` | Unity 6000.0.82f1 batch mode. 기준선 EditMode 294/294. 변경 후 EditMode 309/309, PlayMode 71/71(새 5개), 종료 코드 0. RunClock으로 5분·10분 경계를 가속 시각(0.6·1.2초)으로 확인했고 재시작 후 1, 일시정지 중 유지, 살아 있는 적의 실시간 반영, 보스 프리팹 제외를 확인했다. 계산식을 일부러 망가뜨리면(경계 >·2차 단계 제거) 8개가 실패함을 확인했다. NOT_RUN: C의 실제 스킬 실행과의 연결(PR #134~ 병합 전). |

## 스킬 후보·소진 보상 세션 (#151, 2026-11-02)

- v2.6 §9·FR-S10: C 세션이 빙의 육체의 원본 후보에서 보유 Lv5만 제외하고 나머지 순서를 보존한다. 3종 풀에서 남은 3/2/1종을 그대로 제공하며, 난수를 소비하지 않는다. 원본 카탈로그 조회 계약과 직접 Acquire의 최대 레벨 보류 결과는 유지한다.
- `EmptyCandidatesPolicyRequired`에서 `HasCoinReward`가 true인 정상 후보 소진만 코인 카드 대상이다. 명시적 빈 설정·미등록·잘못된 정의에는 보상이 없다. `TrySelectCoinReward(화면을 열 때 저장한 ID, wallet)` 성공 시 Completed·Changed를 발행한다. C Binding의 Inspector 보상량은 초기100·양수이며 세션 생성 시 복사한다.
- 지갑 미연결/파괴·오버플로는 선택을 유지해 재시도한다. 성공 후 재클릭, 이전 빙의/새 런/무효화/Dispose 입력, 다른 교체 대기와 충돌, 지급 콜백 재진입은 거부한다. 지갑 알림 예외는 지급/세션 완료 후 전달하며 재지급하지 않는다. 외부 슬롯 변경은 소진 선택도 무효화한다.
- 검증: Unity 6000.0.82f1 임시 전체 복사본 EditMode **332/332 PASS**, PlayMode **75/75 PASS**, 실패·스킵0. 선택 세션50개(신규23), 신규 코인 선택 PlayMode 수명4개 포함. 전체 C# 제출본/실행본 바이트 일치·신규 GUID 유일성·공백 검사 PASS. 보고서 `/private/tmp/soulshift-selection-validation-1102/edit.xml`, `play.xml`, `verification-summary.json`. 원본 CLI beta.14를 보존하고 검증용 복사본만 beta.15로 갱신했다.
- **D 후속 / NOT_RUN**: SkillSelectionController의 직접 wallet.TryAdd를 세션 코인 명령으로 교체하고 HasCoinReward·C 보상량을 표시해야 한다. 현재 D UI는 직접 지급을 유지하므로 이번 PR만으로 UI 지급 안전성 통합은 완료되지 않는다. 연결 지점은 SkillsIntegration/README에 제공했다. 실제 선택 화면·HUD·ESC 중첩 정지·새 런·메인 Scene·실제 스킬 콘텐츠 연결·육안·빌드 검증은 하지 않았다. 공용 Scene/Prefab·A/B/D 시스템 변경 없음.

### PR #147 리뷰 반영 (2026-11-02)

- FR-E04·TC-12를 코인 확정 + 추가 물약 규칙으로 정합화했다. 이는 사용자 지정 초기값이며 팀 전체 밸런스 확정으로 간주하지 않는다. TBD-07은 최종 확률·수량·회복량 및 자석/최대 HP 소비 정책에 대해 유지한다.
- 최신 develop d8c3733의 적 스킬 레벨 QA와 기존 드롭 QA를 모두 보존해 문서 충돌을 해결했다.
- A 소유 Mob_ShadowA·MobDropOnDeath·MobShadowAChecks의 기존 최소 변경은 유지한다. 해당 소유자 A 검토·승인을 받은 뒤 병합하며 이번 수정에서 A 코드·Prefab을 추가 변경하지 않는다. 실제 Scene/회복·밸런스 플레이 검증은 미완료다.

- 결합 컴파일 점검에서 #134와 #147의 동일 Runtime 폴더에 두 asmdef가 놓이는 충돌을 발견했다. 잡몹 드롭 테스트와 asmdef를 Runtime/MobDrops 하위로 함께 이동하고 파일 meta/GUID를 보존했다. 공통 Tests/Runtime 폴더 meta는 #134 GUID로 통일했다. 런타임 게임 로직은 변경하지 않았다.

## 플레이어 자동 스킬 12종 일괄 연결 (2026-11-02, #175)

- **구현:** C 전용 `AutoSkillSetBinding`과 `Characters/PlayerAutomaticSkills.prefab`. 기존 4개 전용 Prefab을 중첩하고 12종 원래 정의를 참조한다. 루트의 Inventory·Source·Target Layers를 한 번 지정하면 모든 자식 스킬에 적용하며 스킬 지급/상태/정지/인벤토리 초기화를 중복 관리하지 않는다. 공통 `ConfiguredDefinition`은 기존 정의의 읽기 전용 조회다.
- **실패·수명주기:** 참조/레이어0 누락, 잘못된/중복 정의, 중첩 Binding, 적 외부 레벨 Source, 빈 집합은 연결하지 않는다. 재설정 실패 시 이 Binding의 기존 연결을 해제한다. Binding/루트 비활성 및 Binding 파괴 시 해제하며 재활성 시 새 쿨다운으로 연결한다. 비활성 중 Configure는 참조를 저장하고 false를 반환한다. 직접 육체 전환/공통 Pause에는 Configure를 다시 호출하지 않는다.
- **PASS:** 최신 develop `c1efffa` 독립 복사본, Unity6000.0.82f1 전체 EditMode **620/620**, PlayMode **173/173**, 신규 PlayMode15건·실패/스킵0. 4개 원본 Prefab 의존 관계/12개 정의 동일성, 일괄 배선·보유 스킬만 진행, 설정오류7종의 기존연결 해제, 컴포넌트/루트 비활성·재활성, Pause/새런·인벤토리 비변경, 소유자 재연결·이전구독 해제, Binding 파괴, 실제 PlayerAutoSkillSource/GameFlow와 frame 진행·정지/재개·새런 타이머 초기화를 확인했다.
- **검증 산출물:** `/private/tmp/soulshift-auto-skill-set-1102/{edit-final,play-final}.xml`. C#208개 원문/검증본 일치, Assets GUID 중복없음, 공백 검사 PASS. 전용 Prefab은 독립 Unity Editor에서 생성했다. 최초 신규15건 중 원본참조1건은 런타임 복사본에서 편집용 Prefab 연결 정보를 찾은 검사오류였으며, 에셋 의존관계·정의 동일성 검사로 수정해 통과했다.
- **경계·직접 확인:** `Skills/Automatic/README.md`의 #175 절. Main의 지속 플레이어 아래 통합 Prefab 하나만 두고 루트3필드를 연결한다. 기존 개별 스킬 Prefab과 중복 배치하지 않는다. `Configure`/`TryBind` 반환값 및 `IsBound`·`BoundSkillCount=12`를 확인한다. 선택 카탈로그 #172와 독립이다.
- **후속 / NOT_RUN:** D의 실제 Main 배치/적레이어/선택UI, A/B 실제 도약·상태이상 수신, 실제 전투 타격·아이콘/아트 육안·효과음·장기Profiler·Windows빌드. 기존 스킬별 타격 검사는 전체 회귀에 포함하지만 이 통합 Prefab으로 실제 Main 전투를 검증한 것은 아니다. 공용 Scene/Prefab·A/B/D 코드·기존4Prefab·SkillDefinition 수치/아이콘은 변경하지 않았다.

## 남은 자동 스킬8종 정책 확정 (2026-11-02, #161)

- 진동 강하는 효과만 이동하는 방식이 아니라 발동자 본체가 도약한다. C는 `ISkillLeapReceiver`에 요청하고 operation의 실제 착지 결과를 받아 피해를 적용한다. A/B 이동·충돌 수신기가 없거나 거절/취소하면 착지 피해를 발생시키지 않는다. 실제 이동 수신기는 A/B 협업 후속이다.
- 그림자 추격의 3~7명은 분신당 수다. 분신별 대상 중복은 허용하며 분신 하나 안에서는 중복 공격하지 않는다.
- 죽음의 표식은 시전자 전체를 통틀어 같은 대상에1개다. 이미 표식이 있으면 기존 것을 유지하고 후보를 건너뛴다. HP 사망 알림만 파편을 발생시키며 비활성/초기화/육체전환을 사망으로 간주하지 않는다.
- 낙검·서리·거석은 부족한 대상을 반복하지 않는다. 겹친 낙검/지대/착탄은 각 공격의 피해를 적용한다.
- 기획에 없는 검진 충돌폭·불씨 이동/접근/탐색·표식 탐색/파편속도·그림자 타격간격·거석 비행시간은 Inspector 임시값으로 분리하고 각 README에 명시한다. 정식 아트·연출·Scene 배치와 실제15분 플레이는 별도 후속이다.

### #161 최종 구현·검증 (2026-11-02)

- 최신 develop `bce8eb9`에 대표4종과 남은8종·기존 드롭/선택보상·B 상태이상을 결합해 Unity6000.0.82f1 EditMode **620/620**, PlayMode **158/158 PASS**(실패·스킵0). 서브에이전트3개+메인1개로 육체별 분리 구현하고 교차리뷰했다. 육체별 단독 Unity 재실행은 하지 않았으며 위 결과는12종 결합본이다.
- 검진 쿨다운 이전 접촉 소급피해1건·서리 긴프레임 과거둔화2건은 신규회귀가 수정전 FAIL함을 확인 후 수정했다. 표식은 disable→reenable/동일개체재초기화 사이클을 별도 생명무효화로 처리하고, 확정사망대기도 static reset에서 정리한다. EditMode 수명콜백과 실제PlayMode파괴 검증을 구분했다.
- 플레이어/적이 동일 Lv1~5 정의를 공유하고 적은 외부 Lv1~3 공급을 사용한다. C 전용3종 Prefab·육체별 후보카탈로그4개를 Unity AssetDatabase/PrefabUtility로 생성/검사했다. Prefab Source/Inventory는 비움·대상레이어0, 실제 배치 시 명시적 연결이 필요하다.
- C PlayerSlowSkillReceiver/PlayerStunSkillReceiver가 A 기존 API로, EnemySlowSkillReceiver/EnemyStunSkillReceiver가 B 기존 API로 전달한다. 적 생존·상태 적용과 플레이어 영혼거절을 실제 어댑터 테스트로 확인했다. SkillDeathNotifierAdapter는 B EnemyHealth.Died와 A BodyDied/FormChanged를 전달하며, disable없는 B 개체 재초기화 직전 InvalidateLifetime 연결은 후속이다.
- 전체 C#206개 제출본/실행본 바이트 일치·에셋/Prefab 바이트·GUID유일성·동일폴더asmdef유일성 PASS. 임시CLI beta15 최신확인·설치본보존. 보고서 `/private/tmp/soulshift-eight-skills-1102/{edit-final.xml,play-final.xml,verification-summary.json}`.
- **NOT_RUN/후속:** 실제 A/B 본체도약 operation 구현·배선(미연결시강하피해없음), 적 상태별 자동스킬 gate, 기존 맥동 실제밀쳐내기, D Main/선택카탈로그/상대레이어 배선, 정식아트·육안·청취·15분실제플레이·장기Profiler·Windows빌드. 공용Scene·공용Player/Enemy Prefab과 A/B/D 게임 코드는 새 변경에 포함하지 않았다.

### 적 스킬 기절·밀쳐내기 정책·골렘 밀쳐내기 수신 (2026-11-03, #193, develop da083c2 기준)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/193-enemy-skill-policy | 적 스킬 상태이상 정책·거리 gate·사망 정리·골렘 밀쳐내기 수신 어댑터 | `PASS` | Unity 6000.0.82f1 batch mode. 기준선 EditMode 620/620, PlayMode 196/196. 새 PlayMode 18개(실제 적 프리팹 4종 + 실제 AutoSkillBehaviour 스케줄러): 기절·밀쳐내기 중 시전 없음·남은 쿨다운 보존·재개, 둔화 무영향, 거리 gate(밖·안·0·대상 없음), 사망 즉시 정리, 일시정지, 레벨 캐시, 골렘 어댑터(전달·보스 면역·사망 false). 정책 로직 3곳을 망가뜨리면 8개 실패 확인. NOT_RUN(게이트 분리는 아래 리뷰 수정 행에서 해결): 프리팹 부착과 실제 스킬 3종 시전(단계 2), 플레이어 쪽 밀쳐내기 수신(A/C). |
| 2026-11-03 | feat/193-enemy-skill-policy (PR #197 리뷰 수정) | 시전 게이트와 효과 진행 게이트 분리(`CanStartNewCast`) | `PASS` | 리뷰어 재현(실제 `Enemy_Warrior`의 `KnightWaveSkill` 발사 → `ApplyStun(10)` → `Step(1)`)을 실제 스킬 PlayMode 테스트로 추가했다. 수정 전 11개 중 6개 실패(기사 검기·암살자 비수 기절/밀쳐내기/거리 밖 계속 진행, 서리 지대 지속 피해, 골렘 연속 충격파), 수정 후 통과. 새 PlayMode 11개 + 기존 정책 18개 29/29. `Step` 한 줄(`CanStartNewCast`)을 제거하는 변이에서 9개 실패. 기준선 develop a2e7869 EditMode 621/621, PlayMode 234/234. |

### 적 4종 스킬 부착·플레이어 피해 연결 (2026-11-03, #194, #193 브랜치 기준)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/194-enemy-skill-attach | 적 4종 스킬 3개 부착, 플레이어 피해, 레벨 1·2·3, 새 런, 일시정지, 기절 조합, 재사용, 성능 | `PASS` | Unity 6000.0.82f1 batch mode. 새 PlayMode 27개(실제 적 프리팹 4종 × 레벨 1·2·3 → 실제 PlayerStateController 피해, 영혼 무피해, 일시정지, 사망 후 추가 피해 없음, 새 런 1레벨, 기절 조합, 껐다 켜기, 파괴 후 재생성, 적 40마리 성능 3.8ms, 보스·잡몹 무스킬, Default 레이어 점검). 대상 레이어를 0으로 망가뜨리면 16개 실패 확인. NOT_RUN: 그래픽 에디터에서 Play한 화면 PNG(헤드리스만 가능), Player 레이어(#199)로의 대상 마스크 전환(A·D와 함께 별도 작업), 골렘 진동 강하 도약 수신. |

### 적·보스 상태이상 표시 연결 (2026-11-03, #221, develop 6a4efb4 기준)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/221-enemy-status-indicator | `EnemyStatusIndicator`(EnemiesIntegration)가 `IsStunned/IsSlowed/IsKnockedBack`을 따라 #190 `Status_*` 프리팹을 켜고 끔. Enemy_Warrior에 에디터 메뉴(`Tools/SoulShift/Enemies/Setup Status Indicator`, 재실행 동일)로 부착, 마법사·암살자·골렘·보스 3종·잡몹은 변형 상속 | `PASS` | Unity 6000.0.82f1 batch. 새 PlayMode 46개(적 4종·보스 3종 실제 프리팹: 각 상태 켜짐/꺼짐, 기절+둔화 동시, 연장 시 인스턴스 1개, 위치·크기 몸 비례, 밀쳐내기 4방향 반대쪽·회전, 보스 둔화만 표시·기절/밀쳐내기 거절 미표시, 사망 즉시·시체 미표시, 풀 반환·컴포넌트 비활성, 새 런 즉시 끔, 일시정지 Animator 정지·재개, 몸 뒤 정렬, 잡몹 상속). 로직 4곳을 일부러 망가뜨려 10개 실패 확인 후 원복. 전체 EditMode 638/638, PlayMode 347/347(새 46 포함, 실패·스킵 0). |

- **임시값(TBD):** 위치·크기는 몸(Collider2D 월드 크기) 비례, 기준 몸 0.85(플레이어·기사)에서 기절 +1.9·둔화 −0.95·밀쳐내기 뒤 0.6·배율 1(PlayerStatusIndicator와 같은 값). 보스 루트 2~3배 → 표시도 2~3배. 몸 뒤 Sorting Order −2. 아트 크기와 함께 조정될 수 있다. `EnemyStatusEffects.KnockbackSerial` 추가(연속 밀쳐내기 재생 재시작용).
- **NOT_RUN:** 그래픽 에디터 Play 화면 PNG(헤드리스만 가능), 실제 화면에서의 위치·크기 육안 확인.
- **참고:** A 소유 Mob_ShadowA 프리팹은 수정하지 않았고 Enemy_Warrior 상속으로 표시가 붙는다(테스트 확인).

## 실제 12종 스킬 통합 후보·수명주기 검증 (2026-11-02, #171)

- **구현:** `Skills/Automatic/Characters/BodySkillCandidates_All.asset`은 실제 BodyDefinition의 `knight/mage/assassin/golem` ID와 기존 4개 카탈로그의 12종 SkillDefinition을 그대로 참조한다. 기존 에셋·수치·아이콘·공용 Scene/Prefab·A/B/D 시스템은 변경하지 않았다. D의 연결 값과 실행 방법은 `Skills/Automatic/Characters/README.md`에 정리했다.
- **EditMode 신규 1건:** 실제 육체 ID → 통합/개별 카탈로그 → 전용 Prefab의 정의 참조, 중복 없는 12개 ID, 각 Lv1~5 데이터 정합성.
- **Editor PlayMode 신규 22건:** 실제 PlayerTestCorpse·PossessionSystem으로 네 육체별 빙의/직접 전환 → 후보 3개 → 같은 슬롯 Lv1~5 성장·최대 레벨 제외(4건), 실제 12종을 사용한 10슬롯 교체 취소/확정과 이전 세션 명령 거부(1건), 교체 대기 중 GameFlow 새 런으로 대기/슬롯 초기화·오래된 확인 거부(1건), 네 육체별 후보 소진 보상 100코인 1회 지급과 새 런 잔액/세션 초기화(4건), 실제 12종 Prefab 각각의 PlayerAutoSkillSource/GameFlow 연결로 정지/재개·직접 육체 교체 중 쿨다운 유지, BodyDissolved를 통한 슬롯 상실/쿨다운 초기화, 영혼 시뮬레이션 허용, 새 런 초기화(12건).
- **PASS:** 최신 develop `c1efffa` 독립 복사본, Unity 6000.0.82f1 전체 EditMode **621/621**, PlayMode **180/180**, 실패·스킵 0. 신규 1/22건 포함. C# 208개 원문·검증본 바이트 일치, Assets GUID 중복 없음, 공백 검사 통과. `/private/tmp/soulshift-skill-integration-1102/edit-final.xml`, `play-final.xml`. 최초 샌드박스 소켓 제한 및 이번 실행이 남긴 라이선스 프로세스 충돌은 해당 프로세스만 종료하고 권한 재실행하여 해소했다.
- **검사 한계:** PlayMode에서 결정적인 `Step(deltaTime)` 호출과 테스트 생성 오브젝트로 API 연결을 검사했다. 새 12종 수명주기 검사는 적 레이어 0으로 피해 대상을 제외한다. 실제 타격은 기존 개별 스킬 테스트 범위이며, 이번 신규 검사로 12종 동시 전투·성능이나 실제 게임 프레임 진행을 입증하지 않는다.
- **후속 / NOT_RUN:** D의 실제 Main 카탈로그/Prefab/레이어 배선, UI의 직접 `wallet.TryAdd`를 세션 `TrySelectCoinReward`로 연결, HUD·선택/교체·ESC 중첩 정지 육안, A/B 실제 도약/밀쳐내기 수신, 장기 잔존 드롭·Profiler·Windows 빌드. TC-15/TC-20 전체 완료를 뜻하지 않는다. 아이콘 #169는 최초 검증 당시 별도 OPEN PR이었다. 아래 재검증에서는 해당 PR이 병합된 최신 develop을 사용했다.

### PR #172 리뷰 충돌 해결·재검증 (2026-11-02)

- develop `da083c22a04f033d023e8504c2dbc4ef0d7beae5`를 PR 브랜치에 병합했다. Characters README의 통합 후보/수명주기 안내와 develop의 기존 12종 SoulUI 아이콘 안내를 모두 보존했고, #177의 `PlayerAutomaticSkills.prefab` 단일 배치 안내를 반영했다. 런타임 코드·에셋 추가 수정은 없다.
- Unity 6000.0.82f1 독립 복사본 전체 EditMode **621/621 PASS**, PlayMode **218/218 PASS**, 실패·스킵 0. `AllSkillCatalogTests` 1건과 `ProductionSkillLifecycleTests` 22건 포함. C# 215개 원문/실행본 바이트 동일·Assets GUID 중복 없음·최신 develop 대비 공백 검사 PASS.
- 결과: `/private/tmp/soulshift-pr172-validation-1102/{edit.xml,play.xml,source-check.json}`. Main 직접 조작·육안/청취·15분 실제 전투·Profiler·Windows 빌드는 NOT_RUN이며 기존 후속 항목은 유지한다.

## Player 레이어 추가 (2026-11-02, #199)

- `ProjectSettings/TagManager.asset`에 `Player` 레이어를 11번에 추가했다(Obstacle 8·MapBoundary 9·Enemy 10 다음 빈 칸, 기존 번호 불변). 충돌 매트릭스는 그대로라 동작 변화는 없다.
- Player Prefab의 레이어 지정과 각 담당 코드의 레이어 설정값(지금은 Default 임시 사용)은 A·B·C가 병합 후 각자 바꾼다.
- 검증: Unity 6000.0.82f1 batch에서 `LayerMask.NameToLayer("Player") == 11`, 기존 3개 번호 불변 확인.

## 중간 보스 기본 공격 애니메이션과 타격 시점 (2026-11-03, #222)

- **범위:** A의 `BossBasicAttack_v1`(PR #209)을 Boss_Mid1(집행관)·Boss_Mid2(감찰관)에 연결했다. 후속 단계는 최종 보스 패턴(#231), 피격·사망·등장(#237), 먼지·돌진 FX(단계 D)로 이어 간다.
- **구조:** `BossAttackTiming`(순수 함수: 타격 시각 = 프레임/FPS, 클립 길이, 피해 가능 조건) → `BossAttackSequence`(Bosses asmdef: 공격 요청 → 방향 클립 → 타격 프레임에 `HitReached` 한 번 → 끝) → `BossMeleeDamageAdapter`(Integration: 신호를 받아 `PlayerStateController.TakeDamage`). 두 프리팹에서 요청 즉시 피해를 주던 `EnemyMeleeDamageAdapter`는 뺐다(남기면 두 번 맞는다). `EnemyBrain2D.ActionLocked`(공격 중 이동·새 요청 잠금)와 `EnemyAnimator2D.PlayOneShot/CancelOneShot`(일회성 상태)을 추가했고 잡몹 동작은 바뀌지 않는다.
- **에디터 메뉴:** `Tools/SoulShift/Bosses/Build Boss Basic Attack (Mid1, Mid2)`. `Attack_{방향}.anim` 16개(몸체+`AttackFx` FX 곡선 한 클립), 컨트롤러 상태, 프리팹의 FX 자식·컴포넌트를 연결한다. 재실행해도 같은 결과이며 프리팹을 다시 만드는 `Create Boss Assets`는 호출하지 않는다.
- **임시값(TBD):** 집행관 12FPS(약 0.67초)·감찰관 16FPS(0.5초)·8프레임·타격 4번(README 값). 타격 순간 플레이어가 사거리(AttackRange) 밖이면 피해 없음(모션 중 피할 수 있음). 일시정지(timeScale 0) 중에는 타이머·애니메이션이 함께 멈췄다가 재개 뒤 이어진다(취소하지 않음). 공격 쿨다운은 기존 규칙(요청 시각 + AttackInterval) 그대로. 공격 방향은 시작 때 목표 쪽으로 고정한다.
- **함께 고친 것:** `EnemyAnimator2D`가 공격 중 방향을 Visual 자식 위치 기준으로 계산해, 몸 중심 보정으로 내려가 있는 보스는 반대 방향 대기로 돌아가던 문제를 루트(브레인) 위치 기준으로 바꿨다.
- **테스트:** EditMode `BossAttackTimingTests` 18건, PlayMode `BossBasicAttackPlayModeTests` 34건(클립 8방향·곡선 시간표, 프리팹 구성, 보스 2종×8방향 재생·타격 시각·대기 복귀, 공격 중 이동 정지, 사망·비활성·파괴 취소, 일시정지, 실제 Player 프리팹 피해 1회·사거리 밖). 변이: 타격 시각을 0으로 → 30개 실패, 일시정지 무시 → 2개 실패, 비활성 시 취소 제거 → 2개 실패. 사망 취소 제거는 실패하지 않는다(보스는 시체를 남기지 않아 사망 즉시 오브젝트가 사라지므로 아래 사망 연출 단계에서 다시 점검).
- **리뷰 반영(PR #230):** `BossMeleeDamageAdapter.DamageCount`는 `TakeDamage`가 true를 돌려줄 때만 올린다(영혼 상태·빙의 직후 무적이면 HP가 그대로인데 세던 문제). 실제 Player 프리팹의 영혼 상태 PlayMode 테스트 2건(HP·DamageCount 그대로)을 추가했고, 결과 확인을 제거하는 변이에서 2건 모두 실패했다. `BossAttackSequence.Reset`은 Unity 메시지 이름과 겹쳐 `ClearAttackState`로 바꿨다. #212 `SkillLeapAdapter`는 도약 중 `EnemyBrain2D.enabled`만 끄고 `ActionLocked`는 읽지 않으며(기본값 false), 보스 프리팹 3종에는 도약 어댑터가 없어 `ActionLocked`와 충돌·부작용이 없다(골렘 도약은 `ActionLocked`와 무관).
- **최신 develop 50d8e10 병합 후 전체 회귀:** EditMode 676/676, PlayMode 435/435(실패 0·건너뜀 0).
- **NOT_RUN:** 그래픽 에디터 화면 캡처·육안 확인(헤드리스 실행). 보스 크기·FX 겹침·타격 순간 체감 확인은 사용자 육안 확인 필요. 애니메이터가 타이머보다 최대 한 프레임 늦게 평가돼 타격 순간 스프라이트가 3번 프레임으로 보일 수 있다(피해는 정확히 4번 시각).


## 2026-11-03 C 적 스킬 예고·게이트 분리·진동 강하 어댑터

- 사용자 확정: 적 전용 예고 대기시간 초기값 0.8초(Inspector 조정 가능). 프리팹 애니메이션 반복 길이와 분리한다.
- C 구현: 6종 Area/Impact 예고, 레벨별 실제 반경 배율, 예고 위치 고정, 중단 시 대기 공격 취소, 시전/쿨다운과 기존 효과 진행 게이트 분리. 플레이어 스킬에는 예고 지연 없음.
- C 통합 어댑터: 기존 A/B Rigidbody2D·이동 드라이버를 사용해 진동 강하 본체 이동/충돌/실제 착지 연결. 예고 0.8초 후 도약을 시작하며 착지 후만 타격한다. 임시 도약 시간 0.4초는 Inspector에서 조정한다. HP·공통 정지·상태 수치를 중복 소유하지 않는다.
- #202는 develop에 병합되어 있으며 실제 Player 프리팹의 피해·기절·둔화·밀쳐내기 수신부를 재검증한다.
- 검증 수치와 결과는 이 변경의 PR 본문에 기록한다. Main 직접 조작·육안/청취·15분 전투·Profiler·Windows 빌드는 별도 후속이다. 작업 중 병합된 B #197/#198의 실제 적 설치·사거리 정책 및 CanStartNewCast API와 결합 검증한다.

- C 검증(독립 Unity 6000.0.82f1, CLI beta15): develop e933dfd 결합 전체 EditMode621/PlayMode324 PASS(실패·스킵0), 실제 #202 수신4종·Player/Enemy 본체 이동·벽·영혼·몸 전환·새 런·정지·기절·예고 위치/개수/사거리 이탈 포함. 640×360/32PPU 실제 예고 프리팹 정적 렌더 육안 확인. Assets 실행본 바이트일치·GUID 중복 없음. Main 직접 조작·15분·청취·Profiler·Windows 빌드 NOT_RUN.

- 최종 develop f6b8c27(#207/#209 포함) 결합 재검증: 전체 EditMode638/638·PlayMode335/335 PASS(실패·스킵0), C 신규34건 포함. 제품 C#238개 바이트동일·C 에셋 동일·GUID중복 없음. 새 보스시트 meta4개는 검증본 Unity가 기본 필드를 정규화했으며 원본/PR에는 반영하지 않음.

### 자동 스킬 게이트 리뷰 반영 (#210, C, 2026-11-03)

- Refs #193, #194. 최신 develop f6b8c27을 merge로 반영했다. B의 `CanStartNewCast`로 이름을 통일하고 C의 기존 효과 진행·종료 계약을 보강했다. B 소스/Prefab·A/D 코드·수치/이미지는 수정하지 않는다.
- C `EnemyAutoSkillSource.IsTerminal`은 확정 사망을 제공하고 공통 Step은 deltaTime 0·Pause 중에도 종료된 효과를 정리한다. B 사망 이벤트 즉시 정리는 유지한다. 시전 중 콜백 뒤의 미실행 배치는 `CanContinueCast`로 차단하고 기존 효과의 `IsRuntimeCurrent`는 시전 조건과 분리한다.
- 이슈 #193에 따라 이미 생성된 공전 검·장판·연속파는 시전 제한 중에도 진행·타격한다. 공통 Pause는 정지, 사망은 정리한다. 수락된 도약 operation 취소는 A/B 이동 수신기가 판정한다.
- 과거 기록 정정: 11/02의 결합 3/3 검사는 `badb8bf` 원문이 아니라 `33581c6b` 소스였다(보관본 blob bf6aaaa 확인). 최신 head 검증으로 잘못 표기한 PR/QA 기록을 정정했다. 이번 재검증은 최신 develop의 B 소스를 바이트 변경 없이 사용한다.
- Unity6000.0.82f1/임시CLIbeta15: 전체 Edit644/644·Play304/304 및 실제 B 원문+검기 결합3/3 PASS(실패·스킵0). 종료 처리/시전 중 게이트를 제거한 변이에서 새 회귀4건이 실패해 결함 검출을 확인했다. C#234개 검증본 바이트 동일·B 원문 blob d8911e7 동일·GUID 중복 없음·최신 develop 대비 공백 검사 PASS. 별도 결합 첫 시도는 테스트의 게이트 조회 순서가 B 지연 배선보다 앞서 실패했으며 실제 Step과 같은 공통 게이트 선조회로 검증 도구만 수정했다. 실제 Main·15분/Profiler·청취·Windows 빌드는 NOT_RUN. 실제 진동 강하 이동 수신기는 A/B 후속이며 Golem README의 연결·착지·취소·벽·재사용 계약을 따른다.

## B파트 임시 결정 (2026-11-03)

사용자 결정과 추천 임시값을 한 번에 기록한다. 모두 **임시값(TBD)이며 팀 확인 대기**다. 기획서 v2.6·요구사항 명세서의 FR/TC 의미는 바꾸지 않았다.

| # | 항목 | 결정 | 담당 |
|---|---|---|---|
| 1 | 보스 처치 보상 | 드롭 아이템이 아니라 **처치 즉시 지급**(사용자 결정). **코인은 영혼 상태와 무관하게** 지급(C 확인: 런 지갑 `TryAdd`, 영혼/육체 제한 없음, 성공 시 HUD 이벤트 자동, 보스 사망당 1회). **HP 회복**은 육체 상태일 때만 받는다. A의 `PlayerStateController.Heal`(#233 병합)이 영혼 상태·일시정지·게임 오버 요청 뒤·HP 0 이하·최대 HP·0 이하 값을 거절(false)하면 건너뛰고, 최대 HP를 넘지 않게 자른다. 영혼 상태에서 보스를 잡으면 코인만 받고 HP 회복은 건너뛴다(임시, 보류·재지급 없음). **HP 환산은 하지 않는다(사용자 결정, 임시값·팀 확인 대기):** 1차 30·2차 50을 그대로 쓴다. 근거: 환산 규칙이 팀에서 정해지지 않았고(TBD-10·13), ×10 환산은 사실상 항상 완전 회복이 되며, 비율 재정의는 기획서 값의 의미를 바꾼다. 현재 육체 최대 HP(#251: 기사·마법사 150, 암살자 120, 골렘 180) 기준으로 30·50은 기사·마법사 20%·약 33%, 암살자 25%·약 42%, 골렘 약 17%·28%다(계산, 코드 값은 `Body_*.asset` `maxHp`). 팀이 다른 방식(대안: ×10 환산 / 최대 HP 비율)을 정하면 `BossDefinition`(`Boss_Mid1`·`Boss_Mid2`)의 `rewardHp`만 바꾸면 된다. 최대 HP에서 물약 소비 여부는 현재 코드가 "소비하지 않음"(`Heal`이 false → 물약이 바닥에 남음)으로 구현돼 있으나 A 제안 단계이며 팀 확인 대기. 최종 보스는 보상 없이 클리어. `BossDefeated` 구독자 `BossRewardGranter`는 B(#234), HP 연결은 B(#245), `Heal`·`PlayerPotionReceiver`는 A(#233). D에게 남은 일: `MainSceneBuilder`에 `BossRewardGranter` 배치·검증, Player에 `PlayerPotionReceiver` 부착(현재 어떤 프리팹·씬에도 없음, grep), 그 뒤 Granter 자동 생성 제거(자동 생성 유지 이유·중복 방지 규칙은 아래 "#243" 섹션 참조) | B(구독자·연결) / C(코인) / A(`Heal`) / D(배치) |
| 2 | 4종 적 드롭 | 추가하지 않음(기획서 §13.2, 잡몹만 드롭). 보스는 즉시 지급이라 위치 전달 불필요 | — |
| 3 | 적 스킬 대상 레이어 | A가 Layer Collision Matrix를 확인한 뒤 Player 프리팹 레이어를 바꿀 예정. 현재 develop 확인: `Player.prefab` 루트 `m_Layer: 0`(Default), `Enemy_Warrior.prefab` 적 스킬 `targetLayers` `m_Bits: 1`(Default). `Player` 레이어(11)는 #201로 추가만 됐다. 전환 뒤 B가 `targetLayers`를 Player로 바꾸는 별도 작은 PR. 그때까지 Default | A → B |
| 4 | 골렘 도약 | 실제 도약은 #212에서 C 통합 `SkillLeapAdapter`로 **이미 연결됨**(적 `EnemyBrain2D`·플레이어 `PlayerMovement` 양쪽을 처리, Leap Receiver를 비우면 Source가 이 어댑터를 해석하고 명시적 수신기를 지정하면 그것이 우선; 코드 확인). A/B가 전용 도약 수신기를 만들어 교체할 수 있다. **#241 점검 결과(B, 병합됨, 실제 Enemy_Golem·Player·SeismicDive 헤드리스 테스트):** 도약 중 기절·밀쳐내기는 취소·피해 없음, 둔화는 유지, 사망·새 런·풀 반환·벽은 정상, 예고 중 기절·밀쳐내기·일시정지·사망은 예고 취소(쿨다운 소모로 취급). B는 **조건부 동의**: 도약 어댑터가 현재 골렘 한정이라 보스·다른 적에 붙일 때 `BossPatternController`의 `brain.enabled` 토글과 충돌할 수 있어 그때 전용 수신기를 재검토. B 테스트 전제 변경은 #241에서 점검됐다(`EnemySkillEffectGatePlayModeTests`의 골렘 충격파 테스트가 "기절 중에도 남은 연속 충격파 발생"에서 "예고된 후속 타격 취소"로 바뀜, B 정책과 맞아 동의). **남은 확인:** 도약 경로 위에 다른 적 콜라이더가 있으면 `SkillLeapAdapter`가 `blocked`로 취소해 착지 피해가 없는 동작이 의도인지 C 확인 대기(#241 PR 댓글에 요청). 그 밖에 이동 소유권 확인(01 §9.1)·A 동의, 도중 기절·밀쳐내기 정책 최종 확정(B 추천은 취소·피해 없음, 확정은 팀 확인 대기), Main 실측 | B / A / C |
| 5 | 보스 크기·충돌체 | 보스 Visual 크기는 유지하고 충돌체를 보이는 몸에 맞춰 키운다. 돌진 폭·예고, 생성 여유 반경, 접촉 공격 범위, 돌진 맵 경계를 한 PR로 조정. 보스 에셋 PR(#230·#236·#246 포함)이 모두 병합돼 진행 가능해졌으나, **별도 작업 예정**(아직 시작하지 않음, 이 PR 범위 아님) | B(A와 확인) |
| 6 | 적 풀링 | 기획서에 적 풀링 요구가 없어 도입하지 않음. 필요할 때 재사용 초기화 점검만 | D / B |
| 7 | 나머지 임시값 | 현재 임시값 유지: 적 스킬 발동 거리 7/6/6/7, `DamageMultiplier` 미적용, 기절 중 쿨다운 보존, 보스는 기절·밀쳐내기 면역·둔화만, 영혼 공격·골렘 반경·암살자 사거리 | 팀 확인 |

**이미 연결된 것 (develop 병합 기준, 병합 사실은 GitHub PR 상태·#212 본문 기준)**
- 적 스킬 레벨(#149)·시전 정책(#193)·프리팹 부착(#194)
- 적 스킬 6종 공격 예고(0.8초)와 진동 강하 도약(#212, C의 `SkillLeapAdapter`)
- #210의 `IsTerminal`/`CanContinueCast`/`CanAdvanceEffects` 게이트
- 적·보스 상태이상 표시(#221 → PR #225)
- 보스 공격 예고 Telegraph 프리팹(#206 → PR #207), 중간 보스 기본 공격(#222 → PR #230), 최종 보스 패턴·일반 공격(#231 → PR #236), 보스 피격·사망·등장(#237 → PR #246)
- 보스 처치 즉시 코인 지급(#229 → PR #234)과 HP 회복의 `Heal` 연결(#243 → PR #245), 플레이어 `Heal`·`PlayerPotionReceiver`(PR #233)
- #212 점검 테스트(#240 → PR #241), 육체 4종 최대 HP 두 배(#242 → PR #244, 보상 HP 비중에 영향)
- 위 PR은 모두 `gh pr list` 기준 MERGED로 확인(2026-11-03). 병합 사실만 확인했고 Main 씬에서의 실제 동작은 확인하지 못함

**남은 검증·후속 (아직 안 된 것)**
- Main 직접 조작, 그래픽 Play 확인, 다수 적 가독성, 15분 전투, Profiler/NFR-07, Windows 빌드
- 보스 FX 피벗, 최종 보스 예고 시트 선택(`hunter_*_warning` vs `Telegraph_*`, A), 충격파 피해 시점 vs FX 링 확장(TBD-11)
- A/B 이동 소유권 확인(01 §9.1)·A 동의(B는 #241에서 조건부 동의), 도약 경로 위 다른 적 콜라이더의 취소 동작 의도(C 확인 대기)
- 일시정지 시 예고 취소 정책 재확정(#212 후속)
- Player 레이어 전환(A)과 `targetLayers` 변경(B)
- D: `MainSceneBuilder`에 `BossRewardGranter` 배치·검증, Player에 `PlayerPotionReceiver` 부착, 그 뒤 Granter 자동 생성 제거. 보상 HP 환산 팀 결정(결정 1), 최대 HP 물약 소비 정책 확인
- 보스 충돌체 조정(결정 5, 별도 작업 예정)
- 팀 확인(D): 적 풀링 보류(결정 6) vs `02_IMPLEMENTATION_PLAN`의 "적·투사체·드롭은 풀링을 우선한다" 문구(02는 최소 수정으로 범위를 표시함)
- 확인하지 못함: `SkillLeapAdapter` 실제 동작(실행 없이 코드만 읽음), Main 연결


## 보스 처치 즉시 보상 지급 연결 (2026-11-03, #229)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/229-boss-reward | `BossRewardGranter`(BossesIntegration)가 `BossDirector.BossDefeated`를 구독해 코인(`CoinWallet.TryAdd`)과 HP 회복(`IBossRewardHealReceiver`)을 처치 즉시 지급. 순수 로직 `BossRewardMath`(Bosses) | `PASS` | Unity 6000.0.82f1 batch. 새 EditMode 14개(코인·HP 자르기 경계: 만피·0 회복·최대 HP 직전·영혼 최대 HP 0·NaN), 새 PlayMode 13개(실제 Boss_Mid1/Mid2/Final 정의·프리팹·실제 BossDirector: 코인 +50/+100, 회복 요청 30/50(최대 HP 자르기 10), 만피면 회복 없음, 영혼 상태 코인만, 최종 보스 지급 없음·클리어, 이벤트 중복 1회, 새 런 뒤 기록 초기화·이중 지급 없음, 구독 해제, 수신기 없으면 경고 1회·코인 지급, TryAdd 거절·회복 거절은 재시도·오류 없음, Player 지갑 사용, 씬 수정 없는 자동 연결 1개). 중복 방지·구독 해제·HP 자르기를 망가뜨려 3개 실패 확인 후 원복. 병합된 develop(2b43792) 기준 전체 EditMode 658/658, PlayMode 362/363: 실패 1개는 `EnemySkillAttachPlayModeTests.FortyEnemies...`의 프레임 시간 상한(100ms) 초과(전체 실행 중 131ms, 단독 재실행 2회 6.8·9.1ms로 통과, 이번 변경과 무관한 부하성 변동으로 판단). 보스 보상 13/13. |

- **임시값(TBD):** 보상은 처치 즉시 지급(드롭 아님, 사용자 결정). 1차 코인 50+HP 30, 2차 코인 100+HP 50, 최종 보스 없음(BossDefinition 에셋 값이 기획서와 같음을 확인). HP는 현재 최대 HP를 넘지 않게 자른다. **코인은 영혼 상태여도 지급, HP 회복은 영혼 상태에서 건너뛴다**(A의 Heal이 영혼 상태에서 거절, 보류·재지급 없음). Heal이 false여도 오류·경고 없음. 코인 `TryAdd`가 거절되면 경고만, 재시도 없음. 같은 런에서 같은 보스 번호는 1회만(새 런에서 초기화).
- **연결:** 코인은 HUD·DropCollector·RunInventoryReset이 쓰는 Player의 `CoinWallet` 하나에 지급(새 지갑 없음, HUD 갱신은 지갑 이벤트). Main.unity는 수정하지 않고 BossDirector가 있는 씬이 로드되면 Granter를 하나 자동 생성한다(중복 생성 방지).
- **NOT_RUN/후속:** `PlayerStateController.Heal`은 #233에서 병합됐다. 보스 보상용 어댑터 연결은 별도 후속 작업이다. 그때까지 수신기가 없어 HP 보상은 경고 1회 후 건너뛴다(당시 상태, 이후 #245로 `Heal`에 연결됨). 그래픽 Play 화면 확인은 NOT_RUN. boss-worker의 사망 알림 시점 변경(단계 C)과는 `BossDefeated` 시그니처가 같아 충돌하지 않지만 병합 후 재확인이 필요하다.

### PR #212 리뷰 후속 (2026-11-03)

- #210 공통 IsTerminal/CanContinueCast/CanAdvanceEffects에 통합하고 별도 IsRuntimeValid를 제거했다. 플레이어 기절·밀쳐내기에 새로 추가됐던 자동 시전 차단을 제거해 기절=이동 제한 규칙을 유지한다.
- 살아 있는 적이 도약 중 비활성화돼도 드라이버 enabled를 돌려 풀 재활성화 후 추적·기본 공격이 재개되도록 수정했다. 사망 시 AI 복구는 하지 않는다.
- #211의 일시정지 시 예고 취소 정책은 유지한다. 생성된 효과의 TC-37 동결과 다르며 ESC 회피 가능성 관련 정책 재확정은 미완료다.
- 사용자 요청에 따른 C 도약 어댑터 구현과 별개로 A/B 이동 소유권 동의·B 테스트 전제 변경 확인은 아직 받지 않았다. NFR-07 실제 다수 적 Profiler도 NOT_RUN이다.

- 리뷰 수정 검증: 최신 develop `3bd05ac`(#210/#225 포함) 결합, Unity6000.0.82f1/CLIbeta15 전체 Edit644/644 PASS. 전체 Play386 중 기존 및 새 플레이어 검사 385 PASS, AI재사용 신규1개는 테스트의 Rigidbody 이동 직후 Transform/Brain 평가 순서 문제로 처음 실패했다. 충돌 없는 별도 표적을 이동한 뒤 Brain.FixedUpdate를 명시 평가하도록 테스트만 수정한 개별1/1 PASS. 제품코드 추가 변경 없이 기존385PASS+수정회귀1PASS이며 최종 전체386 재실행은 하지 않았다.
- 첫 테스트 설정 진단: teleport 직후 enemyTransform.x=-7.96, Rigidbody.x=-0.10; 다음 물리 후 실제 거리0.664<공격범위1.25인데 이전 Chasing 상태를 검사했다. 동일 Brain.FixedUpdate 재평가 시 Attacking이 되어 테스트 순서 문제를 확인했다.
- 결함 검출: 검증본에서만 옛 활성상태 AI복구 조건·플레이어 기절 시전차단을 되살린 변이에서 신규2건 모두 FAIL, 제품원문으로 복원했다. 정확한 과거전체소스 baseline 검사가 아니라 해당 결함 조건 변이 검사다.
- 제품 C#243개 실행본 바이트 동일, C 예고/도약 에셋 동일, GUID중복0·자체공백PASS. upstream 보스시트meta39개는 검증본 Unity importer 기본필드 정규화만 발생했고 PR원문은 보존했다. 산출물 `/private/tmp/soulshift-review-1103-next/own-{edit,play,reuse,red,fixture-tick}.xml`, `own-source-check.json`, `own-fixture-evidence.txt`. Main 직접조작·장기전투/Profiler/Windows빌드·A/B동의/B테스트확인은 미완료다.

- 최종 #228 병합 develop `2b43792`를 추가 merge했다. QA의 #228 Main 연결 기록과 #212 리뷰 기록을 모두 보존했으며 C 스킬/통합 코드·에셋·테스트는 직전 검증본과 동일하다. Main/공용 UI/초기화 변경은 develop 원문 그대로이고 충돌 없이 결합됐다. 이 최종 merge 후 Unity 검사는 반복하지 않았으며 위 Edit/Play 결과는 `3bd05ac` 결합본 기준이다.

## 보스 보상 HP 회복을 플레이어 Heal에 연결·#234 리뷰 후속 (2026-11-03, #243)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/243-boss-reward-heal | `PlayerBossRewardHealReceiver`가 보상 HP를 `PlayerStateController.Heal(#233)`에 그대로 전달, 클램프를 `Heal` 한 곳으로 단순화(`BossRewardMath.HealAmount` 제거), Granter의 수신기 탐색을 Player 태그 오브젝트 우선으로 변경 | `PASS` | Unity 6000.0.82f1 batch, 전체 EditMode 649/649, PlayMode 406/406(보스 보상 20개: 실제 Player·Boss_Mid1/Mid2·BossDirector, HP +30/+50 최대 HP까지, 만피·영혼·일시정지·게임 오버 뒤 HP 불변, 코인 영혼 무관, 최종 보스 없음, 중복 1회, 새 런, Granter 단독 배치 중복 없음). 변이 3종(어댑터 호출·중복 방지·Player 탐색 제거) 실패 확인 후 원복. NOT_RUN: 그래픽 Play, Main 직접 조작. |

- **자동 생성 유지 이유와 중복 방지 규칙(임시, TBD):** `BossRewardGranter`의 `[RuntimeInitializeOnLoadMethod]` 자동 생성은 TEAM_ROLES §5(각자 기능 Prefab을 D가 Main에 배치)와 다르다. D가 `MainSceneBuilder`에 Granter를 배치하고 정적 검사를 넣기 전까지 씬 수정 없이 보상이 동작하게 하려고 **당장 유지**한다. 중복 방지: ① `BossDirector`마다 이미 `BossRewardGranter`가 있으면(director 참조 또는 구독 중인 director가 같음) 만들지 않는다. ② 단독 컴포넌트로 미리 배치해도 자동 생성이 하나 더 만들지 않음을 PlayMode 테스트로 고정했다. ③ 같은 런에서 같은 보스 번호는 한 번만 지급한다. **후속:** D가 Main에 Granter를 배치·검증하면 자동 생성을 제거한다.
- **보상 HP 환산 미정(TBD-10·13 갱신):** 육체 HP는 (당시 값, 현재는 #251 절 기준 150·150·120·180) 임시 환산 HP×10(기사·마법사 100, 암살자 70, 골렘 150, TBD-13)인데 `Boss_Mid1/2`의 rewardHp는 기획서 값 30·50 그대로다. 환산 여부는 임의로 정하지 않았다(30·50 그대로 지급, 최대 HP로 자름). TBD-10(중간 보스 보상)·TBD-13(능력치 단위)에 **"보상 HP 환산 미정, 팀(A·B·D) 결정 필요"**로 기록한다. **→ 갱신(2026-11-03, 사용자 결정, 임시값·팀 확인 대기): 환산하지 않고 30·50을 그대로 쓴다**(대안: ×10 환산 / 최대 HP 비율). 이후 #244로 육체 최대 HP가 두 배(기사·마법사 200, 암살자 140, 골렘 300)가 돼 위 "100" 표기는 옛 값이다. 근거와 비율은 위 "B파트 임시 결정" 결정 1 참조. 명세서의 TBD-10·13 문구 자체는 수정하지 않았다.
- **영혼·거절 처리(임시, TBD):** 코인은 영혼 상태와 상관없이 지급하고, HP 회복은 `Heal`이 영혼 상태·일시정지·게임 오버 요청 뒤·HP 0·만피를 거절(false)하므로 건너뛴다(보류·재지급 없음, 오류·경고 없음). Player 태그 오브젝트에서 `PlayerStateController`를 못 찾으면 경고 1회 후 HP만 건너뛴다.
- **후속(D):** `MainSceneBuilder`에 Granter 배치·검증, `PlayerPotionReceiver` 부착. **참고:** boss-worker의 사망 알림 시점 변경(단계 C)이 병합되면 `BossDefeated` 지급 시점을 다시 확인한다.

## 최종 보스 패턴·일반 공격 애니메이션 연결 (2026-11-03, #231)

- **범위:** A의 `FinalBossPatterns_v1`(#214)과 `BossCompletion_v1`의 `hunter_attack_*`(#218)를 Boss_Final에 연결했다. 단계 A(#222, PR #230)의 `BossAttackSequence`를 재사용하므로 #230 위에 쌓은 브랜치다(#230 병합 후 develop을 병합하면 이 단계 diff만 남는다).
- **구조:** `FinalBossMotion`(Bosses: 상태 이름·프레임 구간·FPS 표, 빌더와 컨트롤러가 공유) · `BossFxMath`(순수 함수: 충격파 FX 크기·재생 프레임) · `BossSpriteFx`(Integration: 한 번 재생 후 스스로 파괴, 일시정지 정지, 새 런 파괴). `BossPatternController`가 패턴 시점에 몸체 상태를 `EnemyAnimator2D.PlayOneShot`으로 재생하고 FX를 만든다(피해·투사체·예고 코드 시점은 그대로).
- **연출:** 돌진은 예고 중 `ChargeWindup`(1~2번, 4FPS로 1번 0.25초 후 2번 유지) → 돌진 중 `ChargeRun`(4~5번 반복) → 끝나면 `ChargeRecover`(6~7번 0.17초). 방사형은 Active 시작에 `RadialCast`(3~7번)와 cast FX(2~7번, 20FPS, 몸체와 같은 월드 배율 1.35). 충격파는 예고 중 `ShockwaveWindup`(1~3번, 마지막 유지) → Active 시작에 `ShockwaveStrike`(4~7번)와 충격파 FX(0~7번, 20FPS, 크기 = 반경×2×32÷224 → 반경 4에서 8/7배)를 함께 시작. 피해는 기존 코드 시점(Active 시작)에 한 번이며 FX 링에 맞춰 늦추지 않는다. 일반 공격은 중간 보스와 같은 `BossAttackSequence`/`BossMeleeDamageAdapter`(16FPS, 타격 4번)이고 패턴이 시작되면 진행 중인 일반 공격을 피해 없이 취소한다.
- **에디터 메뉴:** `Tools/SoulShift/Bosses/Build Boss Basic Attack (Mid1, Mid2, Final)`(일반 공격, 최종 보스 포함)과 `Build Final Boss Patterns (Charge, Radial, Shockwave)`(클립 48개, FX 프레임 배열 연결). 재실행해도 같은 결과(중간 보스 프리팹은 변경 없음)이고 `Create Boss Assets`는 호출하지 않는다.
- **임시값(TBD):** 돌진 예고 클립 속도 4FPS·3번(시작 동작) 미사용, 방사형·충격파 후속 모션은 패턴 시간과 무관한 시각 전용(방사형 0.31초, 충격파 0.25초 동안 brain 재개 후에도 재생), 패턴 시작이 일반 공격을 취소, 충격파 FX 크기는 예고 시트(224px)와 같은 보이는 지름 기준, FX 시트 20FPS(manifest).
- **충돌 확인:** #207이 연결한 `Telegraph_Area`(반경÷1.375)·`Telegraph_Charge`(폭÷0.875, 길이÷3.59)는 그대로 둔다. A가 이번 시트에 넣은 `hunter_charge_warning`·`hunter_shockwave_warning`(예고용)은 같은 용도라 **사용하지 않았다**(중복 방지, TBD: 둘 중 어느 쪽 예고를 쓸지는 A·사용자 판단). 투사체(`hunter_projectile_*`)·명중 FX·돌진 잔상(`hunter_charge_trail`)도 이번 범위 밖이라 쓰지 않았다.
- **테스트:** EditMode `BossFxMathTests` 19건(충격파 크기 8/7·재생 프레임·모션 표), PlayMode `FinalBossVisualPlayModeTests` 15건(48+8 클립의 프레임 이름·시간표, 프리팹 FX 프레임, 돌진 상태 순서와 예고 0.6초 유지, 돌진 중 4·5번만 반복, 방사형 상태·FX 2번·8발 동시, 충격파 예고 상태·Active 시작의 FX·피해 1회·FX 크기 8/7, 사망·비활성·파괴·새 런 FX 정리, 일시정지, FX 배열 비움, 일반 공격 타격 시각·실제 피해 1회, 패턴 시작이 일반 공격을 취소). 변이: 충격파 FX 호출 제거 → 6개 실패, FX 정리 제거 → 4개, 공격 취소 제거 → 1개.
- **NOT_RUN:** 그래픽 에디터 화면 캡처·육안 확인(헤드리스). 보스 크기 대비 FX 배율·돌진 모션 자연스러움은 육안 확인 필요. 투사체 시트 교체·돌진 잔상은 후속.

## 보스 피격·사망·등장 연출 연결 (2026-11-03, #237)

- **범위:** A의 `BossHitDeath_v2`(#216)·`BossCompletion_v1` 등장 시트(#218)를 보스 3종에 연결했다. #236(최종 보스 패턴) 위에 쌓은 브랜치라 #230 → #236 → 이 PR 순으로 병합한다. 상태 표시 에셋(#218)은 적 세션의 상태 표시 작업(#225)과 겹치지 않도록 이번에도 쓰지 않았다(TBD, 중복 방지).
- **문제(조사):** 보스 HP 0이면 `EnemyLifecycle2D.OnDied`가 시체를 남기지 않는 정의라 본체를 즉시 Destroy하고, 같은 사망 이벤트에서 `BossDirector`가 `GameFlow.Clear()`를 불러 `timeScale 0`이 되므로 사망 연출이 보일 수 없었다.
- **구조:** `BossLifeMotion`(상태 이름·시트 규격·시간 규칙, 순수 함수 `ShouldPlayHit`·`DeathPresentationDuration`), `BossHitReaction`(피격), `BossDeathSequence`(사망 연출 동안 본체 유지·충돌체 끔·공격 취소·끝나면 정리), `BossEntrance`(Integration: 등장). `EnemyHealth`에 `Damaged` 이벤트와 `IsInvulnerable`, `IEnemyDeathHold`를 추가했고 `EnemyLifecycle2D`는 이 컴포넌트가 켜져 있으면 본체를 바로 Destroy하지 않는다. Core/는 수정하지 않았다.
- **피격(결정 3):** `Hit_{방향}` 6프레임 18FPS를 오버레이처럼 재생하되 공격·패턴 모션(일회성 상태) 재생 중에는 재생하지 않는다(사망 > 패턴·공격 > 피격 > 이동·대기). 최소 간격 0.3초(임시), 패턴 취소·경직·무적 없음.
- **사망(결정 4):** 방향을 사망 시작 때 고정해 `Death_{방향}`(14프레임 12FPS, 약 1.17초) 1회 → `Corpse_{방향}`(처치 자세) 유지 0.5초(임시) 뒤 본체 정리. **`BossDirector`는 최종 보스 클리어 알림만 이 연출이 끝난 뒤로 늦춘다.** `BossDefeated`(보상, #234 `BossRewardGranter` 구독)는 처치 순간 그대로 1회 알리며 시그니처 불변. 연출 중 판정(충돌체)·AI·패턴·공격은 모두 꺼진다. 새 런이면 연출을 건너뛰고 즉시 정리하며 대기 중이던 클리어 알림은 취소된다. 일시정지(timeScale 0)는 즉시 정리가 아니라 연출 시간이 멈췄다가 재개 뒤 이어지도록 해석했다(TBD: 일시정지에서 본체를 지워야 하는 의도였다면 알려 주세요). 게임 오버 뒤에는 연출이 끝나도 클리어로 바뀌지 않는다(`GameFlow.IsPlaying` 조건).
- **등장(결정 5):** `BossDirector`가 보스를 생성·설정한 직후 한 번 `Entrance_{방향}`(12프레임 12FPS, 1초)과 발 위치의 등장 FX(몸 아래)를 재생한다. 연출 중 피해 무시(`IsInvulnerable`)·AI(`EnemyBrain2D`)와 패턴 정지·충돌체 비활성, 끝나면 켜 둔 것만 복구. 일시정지는 정지 후 이어짐, 비활성·풀 반환은 되돌리고 다시 등장하지 않음, 새 런은 보스 파괴. 프리팹을 직접 Instantiate하는 곳은 자동 시작하지 않는다.
- **에디터 메뉴:** `Tools/SoulShift/Bosses/Build Boss Hit, Death, Entrance`(클립 96개, 컨트롤러 상태, 프리팹 컴포넌트·등장 FX 프레임). 재실행해도 프리팹·컨트롤러·클립이 바이트 동일했다. 사망·등장 시트의 Max Size 4096 유지는 테스트로 확인.
- **기존 테스트 변경:** 보스 보상 테스트(`BossRewardPlayModeTests`)는 실제 보스 프리팹을 생성 직후 처치하므로 `Kill`이 등장 연출을 건너뛰고(`BossEntrance.Skip`) 최종 보스는 사망 연출 뒤 클리어를 기다리도록 바꿨고, 보상이 처치 순간·1회로 지급되는 테스트를 추가했다(이 파일은 보상 후속 PR을 하는 다른 세션과 겹칠 수 있다).
- **테스트(최신 develop 병합 후):** 전체 EditMode **707/707**, PlayMode **480/480**(실패 0·건너뜀 0). 신규 EditMode `BossLifeMotionTests`, PlayMode `BossLifeCyclePlayModeTests` 25·`BossDeathClearPlayModeTests` 6·보상 1건(실제 프리팹: 클립 규격, 피격 우선순위·간격·무적 없음, 사망 본체 유지·방향 고정·정리 시점·일시정지, 등장 무적·충돌체·FX·복구·비활성, 디렉터 클리어 지연·새 런·게임 오버). 변이: 클리어 지연 제거 → 실패(테스트가 멈춰 시간 초과로 중단), 등장 무적 제거 → 4개 실패, 피격 우선순위 제거 → 2개 실패. 사망 시 본체 유지·충돌체 끔 변이는 첫 시도에서 PlayMode가 멈춰 중단해 아직 확인하지 못했다.
- **NOT_RUN:** 그래픽 에디터 화면 캡처·육안 확인(헤드리스). 보스 크기 대비 사망·등장 FX 배율, 사망 자세 연결의 자연스러움은 육안 확인 필요.

## #212 적 스킬 예고·진동 강하 도약과 B 코드 정합성 점검 (2026-11-03, #240)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/240-verify-212 | 수정된 `EnemySkillEffectGatePlayModeTests` 의도 점검(변이 5종), 실제 Enemy_Golem·Player·SeismicDiveSkill 예고·도약 중 정책 테스트 22개 추가 | `PASS` | Unity 6000.0.82f1 batch. 기준선(develop 86d60cc 이후) EditMode 644/644, PlayMode 386/386. 새 PlayMode 22개: 정상 착지·피해·AI 복구·기본 공격 재개, 예고 중 기절/일시정지/사망/사거리 이탈, 도약 중 기절·밀쳐내기(취소·피해 없음)·둔화(유지)·사망·새 런·풀 반환·일시정지·벽, 골렘 외 적·보스에 도약 어댑터 없음. 도약 어댑터 변이 4종으로 해당 테스트 실패 확인 후 원복. C 코드 수정 없음. |

- **임시 정책(TBD) 확인:** 예고 중 기절·밀쳐내기·일시정지·사망은 예고 취소(소급 없음), 취소된 예고는 쿨다운을 소모한 것으로 본다(시전 시점에 쿨다운 0으로 복귀). 사거리 이탈은 예고를 취소하지 않는다(새 시전에만 적용). 도약 중 기절·밀쳐내기는 취소·피해 없음, 사망·새 런·비활성은 즉시 종료.
- **NOT_RUN:** Main 직접 조작, 그래픽 Play, 15분 실전, Profiler, 빌드.
- **발견(미수정, C 확인 필요):** 충돌 매트릭스가 전부 충돌이라 도약 경로(골렘→플레이어)에 다른 적 콜라이더가 있으면 `SkillLeapAdapter.FixedUpdate`가 `blocked`로 도약을 취소해 착지 피해가 없다(실제 Enemy_Golem + 경로에 Enemy_Warrior 재현). 플레이어 콜라이더는 목적지 직전에서 막히지 않고 정상 착지·피해를 준다(테스트 포함). 이 동작은 B 정책과 충돌하지는 않지만 의도인지 C 확인이 필요하다(재현 테스트는 병합 가능한 상태가 아니라 PR에서 제외).

## 보스 충돌체를 보이는 몸에 맞춰 조정 (2026-11-03, #247)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | feat/247-boss-collider | Boss_Mid1·Mid2·Final 충돌체를 보이는 몸통의 약 70%로 확대, 접촉 사거리(`AttackRange`) 재조정, 돌진 판정 폭=예고 폭, 돌진 맵 경계 종료에 충돌체 크기 반영, 생성 여유 반경에 충돌체 반지름 반영 | `PASS` | Unity 6000.0.82f1 batch, develop 병합 후 전체 EditMode 715/715, PlayMode 530/530(새 PlayMode 19·EditMode 11: 실제 Boss_Mid1/Mid2/Final·Player·BossDirector로 충돌체/몸통 비율 0.70~0.71, 대각선·축 접근 접촉 피해, 돌진 폭=예고 폭, 돌진 경계 종료, 생성 시 벽 비겹침, 플레이어 질의). 변이 6종(AttackRange 원복·폭 고정·경계 중심점·BodyRadius 0·clearance 미적용·충돌체 원복) 실패 확인 후 원복. 병합 중 develop의 컴파일 오류(#246 테스트가 #245에서 바뀐 SpyHealReceiver를 사용)와 육체 HP 두 배(#242)로 깨진 보스 보상 테스트 2개를 함께 고쳤다. NOT_RUN: 그래픽 Play·육안·밸런스 체감. |

- **측정(Idle 4방향 불투명 영역, 월드 유닛):** Mid1 몸통 약 3.7(높이 3.85·폭 평균 3.6), Mid2 3.8, Final 5.7. 기존 충돌체 1.7/1.7/2.55로 몸통의 약 0.45배였다.
- **임시값(TBD) — TBD-15 보스 Visual 크기·충돌체 갱신:** Visual 크기는 유지하고 충돌체를 몸통의 약 70%인 **2.6 / 2.7 / 4.0**(상자 한 변, 월드 유닛)으로 바꿨다(Variant의 BoxCollider2D 크기 override, 메뉴 `Tools/SoulShift/Bosses/Fit Colliders To Body`로 재현). 발·팔 끝이 아니라 몸통 중심에 맞춘 값이며 아트 확인 후 조정될 수 있다.
- **접촉·기본 공격:** 플레이어(상자 0.85)가 충돌체에 막혀 멈추는 중심 거리는 대각선 접근에서 (보스 반변 + 플레이어 반변)×√2다. `AttackRange`를 이 값 + 0.1(0.05 단위 올림)로 다시 정했다(`BossBodyFit.AttackRange`): Mid1 1.5 → **2.55**, Mid2 2.0 → **2.65**, Final 2.5 → **3.55**(Enemy_Boss*.asset, 보스 생성 스크립트 `BossAssetGenerator`도 같게). 기존 값이면 Mid1은 축 방향에서도 사거리에 못 들어와 공격이 나가지 않는다(테스트로 재현).
- **돌진:** 접촉 판정이 충돌체 겹침이라 예고 폭을 돌진 방향에 수직인 충돌체 폭(`BossPatternController.ChargeWidth()`)으로 맞췄다(기존 고정 2 → Final 4.0, 대각선은 투영 폭). 돌진 맵 경계 종료는 중심점 + 0.1에서 충돌체 앞쪽 가장자리 + 0.1로 바꿨다.
- **생성:** `BossDirector.Spawn`의 여유 반경을 `max(clearanceRadius, 프리팹 충돌체 반 대각선)`으로 한다(`FindSpawnPosition(Transform)` 시그니처 유지, 반경 지정 오버로드 추가). 인스펙터 값이 작아도 큰 보스가 벽에 끼지 않는다.
- **기록만(수정 안 함):** 플레이어 공격 판정은 충돌체 가장자리 기준이라 충돌체가 커지면 보스가 더 쉽게 맞는다(`SkillTargetQuery`·`OverlapCircle`). `SoulAutoAttack`은 `bounds.center` 거리 기준이라 변화가 적다. 충격파(중심 거리)·방사형 투사체(플레이어 판정)는 무관. 플레이어 이동은 더 넓은 충돌체에 막힌다. 밸런스 체감은 NOT_RUN.
- **프리팹 충돌 가능성:** `Boss_*.prefab`(boss-worker 단계 D 먼지·돌진 FX)와 같은 파일을 수정한다. 충돌 시 양쪽 유지(내 변경은 BoxCollider2D `m_Size` override 3줄)로 합친다.
- **기존 테스트 갱신(의도 유지):** `BossDefinitionTests`의 AttackRange 기대값, `BossVisualPlayModeTests` 렌더/충돌체 비율 상한 3→2, `BossTelegraphPlayModeTests` 돌진 예고 폭 기대값(`ChargeWidth()`).
- **A 확인 요청:** 화면에서 보스 몸과 충돌체(2.6/2.7/4.0)가 자연스러운지.

## 보스 먼지·돌진 FX 연결과 #236·#246 후속 (2026-11-03, #248)

- **범위:** A의 `BossCompletion_v1`(#218) 중 돌진 FX(`dash_launch_8dir`·`dash_brake_8dir`)와 걸음 먼지(`heavy_footstep_dust`)를 연결했다. 상태 표시(`status_*`)는 #225와 겹쳐 쓰지 않았고, `footstep_dust`·`landing_dust`는 대응하는 이벤트가 없어 쓰지 않았다(집행관 등장은 낙하가 아니고 보스 걸음 프레임 시각이 문서에 없다).
- **구조:** `BossDustFxMath`(Bosses: 시트 규격, 방향 행 시작 위치 `RowStart`, 걸음 시각 `StepTime`, 한 번만 만드는 판정 `ShouldFire`), `BossMovementFx`(Integration: 돌진 시작·종료·등장 걸음 먼지를 `BossSpriteFx`로 한 번씩 생성, `ClearAll`). 기존 파일 수정은 `BossPatternController`(필드 1개, 돌진 시작·종료 호출 2줄, `ClearVisuals`에 `ClearAll` 1줄)와 `BossEntrance`(걸음 시각에 한 번 호출)로 최소화했다. 에디터 메뉴 `Tools/SoulShift/Bosses/Build Boss Dust and Dash FX`(Boss_Final에 돌진 48프레임 2종, Boss_Mid1에 걸음 먼지 6프레임, 재실행해도 프리팹 바이트 동일).
- **연결(임시값 TBD):** 돌진 시작(Active 시작)에 `dash_launch`, 돌진이 정상 종료될 때 `dash_brake`를 한 번씩. 시트 행에 방향이 이미 그려져 있어 방향 행만 고르고 **회전하지 않는다**(테스트로 회전 0 확인). 집행관(Boss_Mid1) 등장의 무거운 걸음(manifest `wardenStepFrame` 7번, 12FPS → 0.58초)에 `heavy_footstep_dust` 한 번. 죽은 보스는 종료 FX를 만들지 않는다.
- **크기·위치(근거):** manifest가 `anchor: feet`·중앙 피벗(128px/64px 칸)이라 몸체 피벗(발)인 `Visual` 위치에 놓고, 몸체와 같은 PPU 32라 `Visual`의 월드 배율(Boss_Final 1.35)을 따르며, 바닥이라 몸 아래(정렬 −1)에 그린다. 실제 화면 크기 적정성은 확인하지 못했다(A에게 칸 안 먼지 위치 확인 요청).
- **정리:** 18FPS 6프레임(약 0.33초) 수명이 끝나면 `BossSpriteFx`가 스스로 파괴하고, 일시정지 중에는 멈추며 새 런에서 파괴된다. 사망·컴포넌트 비활성·보스 파괴에서는 `ClearAll`로 지운다.
- **#236 후속(병합 때 반영되지 않은 항목):** ① `PlayHeld` 무한 유지: 게임 오버·클리어는 `stopped`가 아니라 `timeScale 0`으로 멈추므로 돌진 자세가 그대로 정지하고(결과 화면 뒤에 가려짐), 새 런(`RunResetRequested`)에서 풀린다. 이 정책을 PlayMode 테스트로 고정했다. ② `FxCount` getter는 목록을 바꾸지 않는 읽기 전용으로 바꿨다(테스트 추가, `RemoveAll`을 되돌리는 변이에서 실패). ③ **TBD-11 "충격파 피해 시점 vs 링 확장"(담당 B):** 피해는 Active 시작에 한 번이고 충격파 FX 링은 8프레임(20FPS, 0.4초)에 걸쳐 커지므로 링 가장자리에 서 있던 플레이어는 링이 닿기 전에 맞는 것처럼 보일 수 있다. 문서(A README)가 "원 안 전체를 한 번에 타격, 링에 맞춰 늦추지 말 것"이라 임시로 유지한다. ④ **미정(담당 A): 예고 시트 선택** — #207의 `Telegraph_Area`·`Telegraph_Charge`와 A의 `hunter_charge_warning`·`hunter_shockwave_warning` 중 무엇을 쓸지. ⑤ **방사형 cast FX 위치(루트 유지의 근거):** A README가 cast·원형 FX 원점을 보스 `transform.position`(충돌체 중심)으로 명시하고, `Boss_Final`의 `Visual`은 몸 중심이 충돌체 중심에 오도록 루트 아래(local y −0.956 × 루트 배율 3 ≈ 2.87유닛)로 보정돼 있어 중앙 피벗 FX를 루트에 두는 것이 몸 중심과 맞는다(발 기준으로 두면 약 1.1유닛 위로 어긋남). 육안 확인은 하지 못했다(A 확인 요청). ⑥ **질문:** 일시정지(timeScale 0)에서 사망 연출 본체를 "즉시 정리"해야 하는 의도였는지(현재는 정지 후 재개로 해석).
- **테스트 시간 상한:** #246의 변이 검증이 PlayMode를 40분 넘게 멈춘 원인은 테스트에 시간 상한이 없어, 변이로 클리어가 즉시 일어나 `timeScale 0`이 되면 `WaitForSeconds`(scaled time)를 쓰는 테스트가 무한 대기하고 각 테스트가 Unity 기본 제한(3분)까지 기다렸기 때문이다. 보스 PlayMode 테스트(기본 공격·최종 보스·수명주기·사망 클리어·먼지)의 `UnityTest`에 `Timeout(30000)`을 넣고 사망 클리어 테스트의 대기를 실시간으로 바꿨다(제품 로직 변경 없음).
- **변이 검증(#246 남은 것 포함, 모두 실패 확인):** 수명주기 즉시 Destroy → 10개 실패, 클리어 지연 제거 → 4개, 사망 중 충돌체 유지 → 3개, 새 런에서 `DestroyNow` 제거 → 1개, `FxCount`가 목록을 바꾸게 → 1개. 먼지: 한 번만 만들기 판정 제거 → 1개, 방향 행 고정 → 5개, `ClearAll` 정리 제거 → 2개.
- **develop의 기존 실패(이 작업과 무관):** `BossRewardPlayModeTests.RealPlayer_FullHealth_HpUnchanged_CoinGranted_NoError`·`RealPlayer_Mid2_Heals50_ClampedToMaxHp`는 #242가 육체 최대 HP를 두 배(200)로 올려 HP 100을 가정한 #245 테스트가 실패한다(HP 130·140). 보상 쪽 파일이라 수정하지 않았다. 또 #246의 `Mid1_RewardIsGrantedAtDeathMoment...` 테스트가 #245가 지운 `spy.Current/Max`를 써서 develop이 컴파일되지 않던 것을 이 PR에서 그 두 줄을 지워 고쳤다.
- **테스트:** 전체 EditMode **718/718**, PlayMode **523/525**(위 develop 기존 실패 2건 외 전부 통과, 건너뜀 0). 신규: EditMode `BossDustFxMathTests`, PlayMode `BossDustFxPlayModeTests` 12(프리팹 프레임 순서, 돌진 3방향에서 시작·종료 FX 각 1회·회전 없음·수명 0.33초, 사망·비활성·파괴·새 런·일시정지 정리, 배열 비움, 집행관 걸음 먼지 1회 0.58초, 감찰관 없음) + 최종 보스 2건.
- **NOT_RUN:** 그래픽 에디터 화면 캡처·육안 확인(헤드리스). FX 크기·몸 대비 위치는 육안 확인이 필요하다.

## 자동 스킬 12종 스킬 이펙트 이미지 연결 (2026-11-03, #250)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-03 | codex/skill-vfx-link | #203 PNG 12종을 C 캐릭터 Prefab 4개에 연결, 연출 전용 `SkillSpriteEffects`, 낙검·거석 피해 프레임 착탄 이펙트(리뷰 반영) | `PASS` | Unity 6000.0.82f1 batch, #249 병합 후 develop `6e6a826` merge 기준. EditMode **739/739**(신규 `SkillVisualEffectTests` 21건), PlayMode **523/525**. 실패 2건은 develop 기존 `BossRewardPlayModeTests.RealPlayer_*`(#242 HP 두 배와 #245 테스트 가정 불일치, #248 기록과 동일)이며 이 PR 변경과 무관. 피해 판정·레벨 수치·AI·예고 정책 불변. |

- **임시값(TBD):** 이미지 크기(`*VisualSize`)·회전·지속시간(`*VisualDuration`·`impactDuration`)·착탄 확대 배율(`impactScale` 낙검 1.3/거석 1.4)·`arcHeight`는 Inspector 임시 연출값이다.
- **피해와 연출 시점:** 낙검·거석은 피해가 들어가는 프레임에 타격 지점에서 바로 착탄 이펙트를 보여 준다(공중에서 내려오기 시작하는 프레임에 피해가 들어가던 어긋남 해소). 플레이어 거석은 포물선 비행이 끝나는 프레임에 착탄 이펙트와 피해가 함께 난다.
- **정렬 순서:** 시간형 이미지·유령 검진의 `sortingOrder` 기본값은 10이다. 캐릭터·적·그림자·HUD와의 앞뒤 관계는 Main 육안 확인 필요.
- **성능:** 연출마다 `GameObject` 생성·파괴(수명 0.2~0.4초). 적 Prefab도 같은 스킬 Prefab을 쓰므로 다수 적 상황 Profiler 확인이 남아 있다. 풀링 도입은 팀 결정(B 임시 결정 6)과 함께 정한다.
- **NOT_RUN:** Main 직접 플레이 육안(크기·정렬·2D 조명 아래 밝기), 다수 적 장시간 Profiler, Windows 빌드.

### #253 리뷰 반영: 돌진 맵 경계 판정 (2026-11-04, #247)

- **지적(박채연·정원엽):** 돌진 경계 판정이 앞쪽 점 하나만 `IsInsidePlayable`로 검사해, 벽을 비스듬히 따라 돌진하면 점은 맵 안이어도 충돌체 옆면이 경계를 넘었다(Final, 방향 (0.995, 0.1)에서 윗면이 최대 약 1.77, 재현 테스트에서는 0.59 초과).
- **수정:** 다음 물리 이동 위치(+0.1 여유)로 충돌체 `bounds`를 옮겨 X·Y 양쪽 min/max가 모두 `PlayableArea` 안인지 본다(`BossBodyFit.IsInsideArea`, 순수 함수). 충돌체가 없으면 중심점만 본다.
- **테스트:** EditMode 10개 추가(면별 경계·모서리·얕은 각도·영역보다 큰 충돌체), PlayMode 10개 추가(실제 Boss_Final·실제 `MapBounds`: 동·서·윗벽·아랫벽·좌우벽 얕은 각도·대각선 9가지에서 충돌체 어느 면도 경계를 넘지 않음(초과 0.000~0.008, 허용 0.05), 여유가 있으면 실제로 전진). 검사를 점 하나로 되돌리는 변이에서 얕은 각도 5개가 초과 0.59로 실패, 원복 확인.
- **develop 병합:** `4d336fd`(#249 먼지·돌진 FX 병합 포함) 일반 merge, 충돌은 Docs/03 한 파일(양쪽 기록 유지)뿐이고 코드·프리팹은 자동 병합됐다. 병합본 전체 EditMode **760/760**, PlayMode **557/557**, 실패·스킵 0(보스 보상 RealPlayer 테스트 포함 통과). 이 섹션 위 #247 기록의 수치는 병합 전 값이며 최신 값은 이 줄이다.
- **NOT_RUN:** 그래픽 Play·육안. A 확인 요청(보스 몸과 충돌체가 화면에서 자연스러운지)은 유지.

## 맵 장애물(돌·나무) 통과 가능으로 변경 (2026-11-04, #259)

- **요청·결정:** 박채연 요청(맵 중간 돌 같은 것에 걸려 갇히고 적에게 둘러싸여 죽음). 사용자 결정: 플레이어·적(일반 적·잡몹·보스)이 돌을 통과하고(돌은 장식), 맵 가장자리(MapBoundary)는 그대로 막는다. 맵은 D 영역이라 수정 범위를 최소로 했고 맵 담당과 협의가 필요하다.
- **조사:** 메인 씬(`Main.unity`)의 `ForestMap`에 Obstacle 레이어(8) `BoxCollider2D` 242개(나무 194·돌 20·그루터기 5·기둥 5·쓰러진 통나무 5·랜턴 3·울타리 2·아치 2·계단 1, 연못·단차·낮은 벽 모듈 3)와 MapBoundary 레이어(9) 벽 4면이 있었다. 소품은 `Prefabs/Map/Props/*.prefab`의 인스턴스이고 모듈 충돌체는 `ForestMap.prefab`에 있다(모두 트리거 아님). Player는 Default 레이어, 적·보스는 Enemy 레이어이며 Physics2D 충돌 매트릭스에서 Obstacle과 모두 충돌했다. 영혼 상태의 플레이어는 `PlayerCollisionByForm`으로 이미 Obstacle을 통과하고, 막히던 쪽은 육체 상태다.
- **방식(추천 A):** Obstacle 레이어 충돌체를 소품 프리팹 9종과 `ForestMap.prefab`(Modules)에서 제거했다. 스프라이트·정렬·그림자·조명은 그대로이고 MapBoundary 4면은 건드리지 않았다. `Main.unity`·`ForestMapTest.unity`·ProjectSettings(물리 매트릭스)는 수정하지 않았다(씬은 프리팹 인스턴스라 자동 반영, 씬 diff 없음). 맵 생성 도구를 다시 실행해도 충돌체가 되살아나지 않도록 생성 입력 `ForestMapSettings.asset`의 소품 충돌 모양을 비우고 모듈 `blocking`을 끈 것이 이 PR에서 맵 담당 영역에 닿는 변경의 전부다(바꾼 파일: 프리팹 10개, 설정 에셋 1개).
- **코드 의존(읽기 전용 확인, 코드 수정 없음):** 적·보스 이동(`EnemyBrain2D`)과 보스 돌진은 Rigidbody 속도라 충돌체가 없으면 통과한다. 투사체(플레이어 스킬 `SkillProjectileRunner`·골렘·마법사 스킬·적 투사체)는 이미 MapBoundary만 막고 Obstacle은 무시한다(기존 정책 그대로, 돌은 완전 장식). 골렘 도약 `SkillLeapAdapter`는 몸 레이어의 충돌 마스크로 `Cast`하므로 Obstacle 충돌체가 없으면 돌에 막히거나 취소되지 않는다. 보스 생성 `BossDirector.FindSpawnPosition`(약 357행)과 일반 적 생성 `SpawnDirector.IsValidSpawnPosition`(Core, D 소유)은 `Obstacle·MapBoundary` 마스크로 겹침을 검사하므로, 이제 Obstacle 충돌체가 없어 **생성 위치가 돌·나무 위여도 허용된다**(장식이라 의미상 문제 없음, SpawnDirector는 D 소유라 수정하지 않았다). `PlayerCollisionByForm`의 영혼 통과 레이어 목록은 그대로 두어도 무해하다.
- **테스트:** EditMode `MapObstacleEditModeTests`(씬 2개·프리팹 순회로 Obstacle 충돌체 0개, MapBoundary 벽 4면이 켜져 있고 트리거가 아님, 나무·돌 장식은 그대로 배치, 생성 입력이 충돌체를 만들지 않음), PlayMode `MapObstaclePassablePlayModeTests` 13건(육체 상태 실제 Player 프리팹이 소품 5종을 통과, 대조군: 소품에 Obstacle 충돌체를 되돌리면 막힘, 일반 적(`Enemy_Warrior`)과 `Boss_Mid1`이 소품 3개를 지나 플레이어를 추적, `Boss_Final` 돌진이 소품에 걸리지 않고 끝까지 감, 실제 `ForestMap` 프리팹의 왼쪽 벽을 Player·Enemy_Warrior·Boss_Mid1·Boss_Final이 넘지 못함). 변이: 나무 프리팹에 충돌체 복구 → EditMode 3개·PlayMode 4개 실패, 맵 벽을 트리거로 → EditMode 2개·PlayMode 4개 실패.
- **회귀(develop 4d336fd 병합 상태):** 전체 EditMode **745/745**, PlayMode **542/542**.
- **NOT_RUN:** 그래픽 에디터 Play·체감·돌 모양과 통과의 어울림(걸어가는 몸이 돌 그림 위로 지나가는 모습)은 확인하지 못했다. 정렬은 소품 Pivot 기준이라 몸이 돌 뒤·앞으로 자연스럽게 가려지는지 육안 확인이 필요하다. 맵 영역 수정은 D(맵 담당)와 협의가 필요하다.

## 암살자 육체 기본 공격을 가장 가까운 적에게 표창 던지기로 변경 (2026-11-04, #260)

| 날짜 | 브랜치 | 범위 | 결과 | 비고 |
| --- | --- | --- | --- | --- |
| 2026-11-04 | feat/260-assassin-shuriken | 플레이어 육체 암살자 기본 공격을 "최근접 1명 찌르기"에서 "최근접 적에게 표창 던지기"로 변경(`PlayerAutoAttackController` 암살자 경로, 순수 규칙 `ShurikenRules`) | `PASS` | Unity 6000.0.82f1 batch. 새 EditMode 12개(`ShurikenRulesTests`), 새 PlayMode 14개(실제 Player·Enemy_Warrior: 최근접 발사·명중 1회·소멸, 피해 = Min(기본 공격, 영혼 기본 공격), 상한·하한 유지, 사거리·쿨다운 유지, 관통 없음, 수명 소멸, 영혼·일시정지·새 런, 발사기 없는 씬 찌르기 유지, 기사·골렘·마법사 불변). 변이 3종(최근접 선택→가장 먼 적, 피해 상한 제거, 새 런 정리 제거) 실패 확인 후 원복. develop 4d336fd 병합 상태 전체 EditMode 751/751, PlayMode 543/543(실패·스킵 0, 기준선은 새 테스트를 뺀 739/529). NOT_RUN: 그래픽 Play·표창 모양·체감. |
| 2026-11-05 | #271 / design/271-forest-map-mood (develop 8b7461c8 기준) | 숲 맵 분위기: 전역·플레이어·소품 조명, 대비·채도, 붕괴 시야 유지 (FR-D04·D05, TC-21, ST-07) | `PASS` (자동 점검) | Unity 6000.0.82f1 batch mode에서 `Validate Main Scene`·EditMode 786/786 통과. Main Play에서 전역 0.24, Post Processing 켜짐, 영혼·육체·이동 후 빛이 플레이어를 따라감, 붕괴 50·25·10 시야 반경 7.01·4.63·3.50 확인. `NOT_RUN`: 직접 플레이(적 식별, Overlay HUD 색 변화 없음, 맵 끝 체감). 캡처는 HUD를 렌더 텍스처에 넣으려고 Canvas 모드를 바꿔서 HUD 색 판단에 쓸 수 없다. |

- **기획서와 다름(팀 확인 필요):** 기획서 v2.6 §8·명세서 FR-C04는 암살자를 "좁은 범위의 가장 가까운 적 1명 찌르기"로 정의한다. 팀 합의(사용자 전달)로 표창으로 바꿨고 PR #262 시점에는 **기획서·명세서 원문을 수정하지 않았다**. → **갱신(2026-11-04, 이슈 #264, 팀 문구 변경 승인):** `01_GAME_SPEC` §8 표와 설명, 명세서 FR-C04·§13 육체 표를 표창 던지기로 고쳤다(적 암살자·다른 3종 변경 없음). **기획서 v2.6 원본 파일(PDF)은 최근접 1명 찌르기로 정의된 채 그대로이며, v2.6 이후 팀 합의로 표창으로 변경됐다. 다음 개정 때 반영이 필요하다(개정 시점은 팀 확인 필요).** 수치(표창 속도 8·수명 1·판정 반지름 0.15, 피해 10)는 TBD(임시)이고 스프라이트는 마법사 투사체 임시 재사용(A의 표창 스프라이트 대기)이다.
- **구현 위치:** `CombatIntegration/PlayerAutoAttackController`(암살자 `Stab` 분기 → `TryThrowShuriken`), `PlayerProjectileLauncher` 재사용(속도 8·수명 1초·판정 반지름 0.15는 마법사 투사체 값 그대로, 풀링·일시정지 정지·새 런 정리·맵 경계 소멸 포함). `Body_Assassin.asset`·Player/는 수정하지 않았다(종류는 기존 `Stab` 값 그대로이고 컨트롤러가 발사기 유무로 표창/찌르기를 고른다).
- **피해(임시값, TBD):** 표창 1발 = `Min(Body_Assassin 기본 공격 피해 10, 영혼 기본 공격 피해 10)` = **10**. 영혼 기본 공격 피해는 `Player/SoulAutoAttack.damage`(private, Player 프리팹 값 10)라 읽을 수 없어 컨트롤러의 `shurikenDamageLimit`(기본 10)에 같은 숫자를 두었다(출처 주석, A에게 값 공개 요청). 기존이 더 낮으면 기존 값 유지, 상한이 유효하지 않으면 상한 없음.

| 항목 | 값 | 출처 |
| --- | --- | --- |
| 암살자 기본 공격 피해 | 10 | `Body_Assassin.asset` |
| 영혼 기본 공격 피해 | 10 | `Player.prefab`의 `SoulAutoAttack.damage`(컨트롤러 `shurikenDamageLimit` 10에 복제) |
| 표창 피해 | Min(10, 10) = 10 | `ShurikenRules.Damage` |
| 사거리 | 1.5 → 2.5(2026-11-16 임시값) | `Body_Assassin.attackRange`(대상 선택 범위, 당시에는 기존 값 1.5 유지) |
| 쿨다운 | 1초 | 기존 `attackIntervalBase 10 ÷ attackSpeed 10` 유지 |
| 속도·수명·판정 반지름 | 8·1초·0.15 | `PlayerProjectileLauncher`(마법사와 공유) |

- **유지한 규칙:** 대상은 사거리 안 가장 가까운 1명(기존 최근접 로직 재사용), 1발 1명 명중 후 소멸(관통 없음), 수명 안에 맞히지 못하면 소멸, 영혼·일시정지·게임 오버에서는 발사하지 않고 일시정지 중 날아가던 표창은 정지, 새 런에서 정리. 적 암살자·잡몹·기사·마법사·골렘은 변경 없음.
- **발사기가 없는 씬(진단용):** 기존대로 즉시 찌른다(`Docs/Checks/PlayerAssassinAutoAttackChecks`의 #48 점검이 그대로 유효). Main·PlayerCombatTest·Test_Boss 씬에는 발사기가 있어 표창이 나간다.
- **한계·후속:** 표창이 **마법사 투사체 스프라이트·색**으로 보인다(A의 표창 아트 없음, 기존 `EnemySkillVfx`의 `Assassin_FourWayDaggers`는 적 스킬 이펙트). 표창 모양·체감은 NOT_RUN. 선택 사거리가 1.5로 짧아 표창이 근거리에서만 나간다(사용자 지시: 기존 사거리 유지).

## Main 회복 물약 수신기 연결 (2026-11-04, #254 일부)

- **원인과 수정:** Main의 `DropCollector.potionReceiver`가 비어 물약 이동·회복 요청을 건너뛰었다. Player 프리팹에 이미 있는 `PlayerPotionReceiver`를 Main 인스턴스에 연결하고, `MainSceneBuilder.BuildDrops`도 같은 Player의 기존 수신기를 필수 조회해 연결한다. 수신기를 중복 추가하지 않는다.
- **검증:** 최신 develop `2421048`에 이번 변경만 적용한 독립 복사본, Unity 6000.0.82f1 / CLI 1.0.0-beta.15. 저장된 Main의 참조 해석·수집 Source와 같은 Player인지·생성기의 참조 연결 PASS. PlayMode `ProductionDropCollectionTests` 18/18 PASS(실패·스킵 0): 기존 15건과 임시 검증 3건으로 실제 A 수신기의 부상 회복·최대 HP 제한·1회 소비, 최대 HP 미소비, 영혼 미소비를 확인했다. 추가 3건은 검증 복사본에만 있다. 전체 EditMode/PlayMode, Main 직접 입력·육안·청취·빌드는 NOT_RUN.
- **범위:** #254의 Main 부분만 처리한다. Test_Boss 수신기 및 자석 값 보정은 이 PR에 포함하지 않는다. 기존 로컬 물약 거절 페이드·영혼 코인 획득 미커밋 변경과 아트 meta 변경은 제외했다.
- **수동 확인:** Main 시작 → 육체 빙의·선택 종료 → HP 감소 → 물약 접근 시 회복 및 물약 소멸 → 최대 HP·영혼 상태에서는 미소비 확인.

## 장애물 충돌 문구를 돌 통과 동작에 맞게 갱신 (2026-11-04, #266)

- **기록:** 돌(장애물) 통과 가능으로 변경(박채연 요청: 걸려서 갇혀 죽음, #259 구현), 플레이어·적·보스 모두 통과, MapBoundary 유지. 박서현(D)이 #261(PR)을 승인했고 적 생성 위치가 돌 위여도 허용한다(일반 적은 화면 밖에서만 생성). 투사체는 원래부터 소품을 무시했다(변경 없음). 문구는 `01_GAME_SPEC` 이동·충돌 절(§4 영혼·육체 이동 2줄, §5 일반 장애물 줄), 명세서 FR-P02·FR-P03·FR-P09·FR-W01(추가 발견)·TC-08·TC-21을 갱신했다. 기획서 v2.6 원본 파일(PDF)은 수정하지 않았고 장애물 정의가 남아 있다면 다음 개정 때 반영이 필요하다(원문 확인 필요).
- **앞뒤 가림(Pivot 정렬) 에디터 확인은 아직 NOT_RUN(사용자 확인 필요).** 몸이 돌 그림 위로 지나갈 때 앞뒤로 자연스럽게 가려지는지는 육안 확인이 필요하다. 이 갱신은 문서만 바꿨고 Unity는 실행하지 않았다.
- **맵 재생성 주의(박서현 안내):** `ForestMapSettings`가 이제 소품 충돌 모양을 비우고 모듈 `blocking`을 끈 설정이다. 맵을 다시 생성하면 소품 352개 중 152개의 위치가 바뀌므로, 재생성했다면 커밋 전에 결과를 확인한다.
- **이력으로 남긴 옛 기록:** #16(TC-21 소품 충돌 육안 확인)·#73(TC-08 육체 장애물 정지 확인) 행은 당시 기록이라 고치지 않았다(그때는 소품에 충돌체가 있었다).

## 보스 등장·연출 미리보기 테스트 씬 (2026-11-04, #268)

- 보스 등장·연출을 에디터에서 눈으로 확인하는 테스트 씬 `Assets/Scenes/Test/BossPreviewTest.unity`와 `BossPreviewController`(IMGUI 패널)를 추가했다. **게임 동작 변경 없음**: 새 씬 1개와 새 스크립트만 추가했고 `Main.unity`·기존 씬·프리팹·ProjectSettings(Build Settings 포함)는 수정하지 않았다.
- 씬은 카메라(게임과 같은 크기 5.625, 픽셀 퍼펙트), 전체 조명, 컨트롤러뿐이다. 실제 Boss_Mid1/Mid2/Final 프리팹과 실제 `BossEntrance`·`BossSpriteFx` 경로를 쓰고 `BossDirector`·보상·적 생성은 넣지 않았다. 보스는 목표가 없어 등장 뒤 제자리에 있고 패턴·일반 공격은 꺼 둔다.
- 패널: 보스 3종 선택, 등장 방향 8종, [등장 재생](이전 보스·FX 정리 후 새로 생성), 속도 1×·0.5×·0.25×·0.1×(`Time.timeScale`), 일시정지/재개, 한 프레임 앞으로(등장 시트 1칸 = 1/12초, 프레임 단위 근사), 상태 줄(등장 경과·클립 이름·프레임 번호·무적·AI·충돌체·FX), 개별 연출 [피격][사망][돌진 FX 시작/종료][걸음 먼지]. 컨트롤러가 꺼지거나 파괴되면 `timeScale`을 1로 되돌리고 만든 보스·FX를 지운다.
- 에디터 메뉴: `SoulShift/Boss/Open Preview Scene`(씬을 열고 Play), `SoulShift/Boss/Rebuild Preview Scene`(씬 재생성, 동작은 같지만 파일 바이트는 달라질 수 있다).
- **테스트:** PlayMode `BossPreviewPlayModeTests` 31건(씬 구성, 3종×8방향 등장 재생이 실제 `BossEntrance`로 `Entrance_{방향}` 행·FX·무적·AI 정지, 끝까지 재생(0~11번)과 대기 복귀, 다시 재생·보스 교체 시 한 마리·FX 한 개, 속도·일시정지·재개·한 프레임이 `timeScale`에 반영, 컨트롤러 비활성·파괴 시 1로 복구, 피격·사망·돌진 FX·걸음 먼지 버튼). 변이: `timeScale` 복구 제거 → 1개, 이전 보스 정리 제거 → 1개, 방향 고정 → 21개 실패(원복 확인). 전체 회귀(develop 4032e24 병합 상태): EditMode 786/786, PlayMode 615/615.
- **함께 고친 것(테스트만):** 미리보기 테스트가 씬을 겹쳐 열어 둔 채 끝나면 그 씬의 전체 조명이 뒤 테스트(ForestMap 프리팹의 전체 조명)와 겹쳐 "More than one global light" 오류가 나서, 씬을 겹쳐 열고(Additive) 끝에 닫도록 했다. 또 보스 충돌체를 몸에 맞춘 변경 이후 `MapObstaclePassablePlayModeTests`의 맵 벽 테스트가 큰 보스 충돌체(반폭 약 2)에서 시작 위치가 벽에 너무 가까워 실패해 시작 위치를 벽에서 더 떨어뜨렸다(#261의 테스트, 검증 내용은 그대로).
- **NOT_RUN:** 그래픽 Play·육안 확인(헤드리스 실행). 패널 글자 크기·위치와 `PixelPerfectCamera` 화면 느낌은 에디터에서 직접 확인해야 한다.

- **리뷰 반영(PR #269, 박채연 P2):** `Rebuild Preview Scene`과 (씬 파일이 없을 때의) `Open Preview Scene`이 저장 확인보다 먼저 `NewScene`/`Build()`로 현재 씬을 교체해 저장하지 않은 변경을 잃을 수 있었다. 두 메뉴가 모두 **씬을 교체하기 전에** `SaveCurrentModifiedScenesIfUserWantsTo()`로 저장 여부를 확인하고, 사용자가 취소하면 Build·씬 열기·Play 진입을 모두 하지 않도록 순서를 순수 로직 `BossPreviewSceneFlow`(Bosses, 에디터 동작은 델리게이트)로 분리했다. EditMode `BossPreviewSceneFlowTests` 8건(확인이 Build·Open보다 먼저, 취소 시 확인 외 호출 없음, 승인 시 기존 동작, Play 중에는 묻지도 않음)이고 확인을 Build 뒤로 보내는 변이 → 4개, 취소 무시 변이 → 6개 실패했다(원복 확인). **NOT_RUN:** 에디터 저장 대화상자가 실제로 표시되는 것은 확인하지 못했다(델리게이트로 검증).

## 만피 물약 자석 차단·생성 시점 수명 (2026-11-05)

- **정책과 변경:** 물약은 플레이어 접근·회복 시도와 무관하게 생성 순간부터 10초(게임 시간) 동안 투명해지며 사라진다. 만피에서는 자석 이동·섭취만 차단하고 수명은 계속 흐른다. 사라지기 전에 체력이 줄면 이동·회복할 수 있다. 이동 중 만피가 되거나 첫 물약으로 만피가 되면 남은 물약의 이동·섭취를 멈춘다. 코인은 기존 수집·잔존 정책을 유지한다. A의 HP 값은 읽기만 한다.
- **구현:** `DropSystem.TrySpawn`에서 물약 페이드를 시작하고 `Time.deltaTime`으로 진행한다. 거절·반복 접근은 타이머를 초기화하지 않으며, 획득과 자연 소멸은 풀로 반환한다. 자연 소멸은 획득 알림·효과·소리를 내지 않는다. 풀 재사용·새 런에는 색과 수명을 복원한다. `potionFadeSeconds` 기본 10초, 이전 `rejectedPotionFadeSeconds`는 `FormerlySerializedAs`로 보존한다. 화면 밖·영혼·수신기 미연결에서도 수명은 흐르고 일시정지 중에는 멈춘다.
- **검증:** develop `8b7461c` 독립 복사본 Unity 6000.0.82f1 `DropCollectorTests` EditMode 71/71 및 `ProductionDropCollectionTests` PlayMode 20/20 PASS(실패·스킵 0). 무접촉 물약의 알파 1/0.75/0.5/0.01과 10초 소멸, 코인 잔존, 거절 후 수명 유지, 소멸 전 회복, 풀 재사용·새 런 복원, 만피 이동 차단·피해 후 실제 회복·연속 물약, 실제 프레임 소멸·일시정지를 검사했다. 전체 테스트·Main 직접 입력/육안/청취·빌드는 NOT_RUN.
- **범위:** 공용 Scene/Prefab·A/B/D 코드·아트 meta·드롭 확률/회복량은 변경하지 않는다. 기존 로컬 영혼 코인 허용은 PR에서 제외한다. 게임 명세·C README와 이 기록에 최종 물약 수명 정책을 반영했다. 산출물 `/private/tmp/soulshift-potion-lifetime-1105`.
- **수동 확인:** Main에서 물약 생성 → 접촉하지 않아도 서서히 투명해지며 소멸. 만피로 접근하면 물약은 제자리를 유지하면서 페이드한다. 소멸 전 피해 후 접근하면 회복·즉시 소비한다. 일시정지에서는 투명도가 멈추고 재개 시 이어진다. 코인은 기존처럼 잔존·획득한다.

## 명중 타격감 연출 (2026-11-06, 채연 요청)

- 담당 경계: 이번 요청에서 A가 전투·적·카메라 연동까지 진행하도록 승인. 공용 Scene·Prefab은 변경하지 않고, Scene 로드 시 Player에 `CombatImpactFeedback`을 자동 연결한다.
- `EnemyHealth`가 유효 피해 확정 직후(사망 처리 전) `ImpactEvents.Accepted`를 보낸다. 무효·무적·이미 죽은 대상은 알림을 보내지 않는다. 기본 공격은 `DamageInfo.Style`에 베기·찌르기·강타·마법·영혼을 기록하며 투사체도 발사 당시 스타일을 보존한다. 별도 정보 없는 자동 스킬은 공통 마법 타격을 쓴다.
- 피격 플래시: 원본 SpriteRenderer의 색·위치·크기를 수정하지 않고 동일 스프라이트의 옅은 공격 계열 색 실루엣을 겹친다. 마지막 타격에는 플래시를 종료하여 기존 사망 모션과 시체 색을 보존한다.
- 타격 파편은 32 PPU(월드 1유닛당 32픽셀) Point 방식의 코드 생성 픽셀을 재사용한다. 최대 24개 묶음 × 7개 파편, 플래시 최대 24개. 적 파괴 뒤에도 파편은 독립적으로 수명이 끝나면 반환된다.
- 짧은 타격음 6종은 실행 시 합성하며 외부 음원 라이선스가 필요 없다. 오디오 최대 6개, 최소 재생 간격 0.05초. Pause에서 소리를 멈추고 재개한다. 결과 화면·새 런·비활성에서 연출을 정리한다.
- 골렘 기본 공격 명중은 기존 `CameraShake.Light`를 호출한다(최소 간격 0.2초). 기존 플레이어 피격·보스 카메라 연출은 재사용한다. 피해·실제 넉백·HP·공격 주기·Time.timeScale은 변경하지 않는다. 전역 히트스톱은 이번 범위에서 제외했다.
- 임시 연출값(2026-11-06 사용자 피드백 반영): 플래시 0.05초·불투명도 0.22·동일 대상 최소 간격 0.16초, 파편 0.3초(처치 시 ×1.4)·크기 배율 1.5·이동 배율 1.5·정렬 보정 +120, 음량 0.22. Play 중 Player의 `Combat Impact Feedback` Inspector에서 조절 가능. 영구 조정은 해당 컴포넌트의 기본값으로 반영하거나 개인 기능 Prefab에 붙인다. 최종 밸런스 합의값은 아니다.
- 직접 확인: Main 실행 → 영혼으로 적 타격 → 4종 육체로 교체하며 명중 효과 비교 → 골렘 다수 명중 → 플레이어 피격 → ESC·빙의 선택 중 정지 → 재시작. 시체가 계속 빙의 가능하고, 회복·육체 교체가 피격으로 보이지 않는지 확인한다. `Feedback Enabled`를 끄면 비교 가능하고 `Heavy Camera Shake`를 끄면 강타 흔들림만 제외한다.
- 자동 검증: `CombatImpactFeedbackPlayModeTests` — 피해 수락·거절·사망 알림, 5종 스타일, 원본 색 보존, Pause·재개·정리, 동시 타격 상한, 비활성·재구독, 실제 Player Prefab의 피해·회복·육체 전환을 검사한다. 실행 결과는 검증 후 아래에 기록한다.
- 검증 결과: Unity 6000.0.82f1에 포함된 Roslyn과 프로젝트의 실제 컴파일 응답 파일로 Combat·Enemies·Assembly-CSharp 및 연출 테스트 어셈블리의 컴파일을 검사했다. `git diff --check`는 변경한 기존 파일 범위에서 통과. Unity PlayMode 실행은 분리한 복사본에서 2회 시도했으나 Initial AssetDatabase Refresh 단계에서 각각 300초 시간 초과(테스트 결과 XML 미생성). 따라서 런타임 테스트와 Main 육안·청음은 NOT_RUN이며 통과로 기록하지 않는다.
- 2026-11-06 타격감 조정: 사용자 실기 피드백(플래시가 너무 하얗고 파편이 잘 안 보임)에 따라 순백 몸체 플래시를 공격 계열의 옅은 색으로 바꾸고 불투명도 0.9→0.22, 지속 0.075→0.05초, 동일 대상 반복 간격 0.16초를 적용했다. 파편은 공격 FX(기본 100) 아래의 대상 +2 순서에서 +120으로 올렸고, 1픽셀로 빨리 줄던 두께를 2~3픽셀×크기 배율로 유지한다. 수명 0.18→0.3초, 크기·이동 배율 1.5, 수명의 앞 55%는 불투명도를 유지한다. 파편의 초기 순백 전환도 제거했다. 공유 Scene·Prefab 변경 없음. 프로젝트 응답 파일 기반 Assembly-CSharp 재컴파일 통과. 조정 후 Main 육안은 미확인. Play를 종료하고 다시 시작하면 자동 생성 컴포넌트에 새 기본값이 적용된다.

## 적은 기본 스킬만 사용 (2026-11-07, #290, AD-E01·AD-Q09)

- **제안, 팀 합의 대기.** AD-Q09("기본 스킬"의 의미)는 미정이라 임시안을 적용했다: 일반 적 4종은 기본 공격(`EnemyMeleeDamageAdapter`·`EnemyRangedAttackAdapter` 등 기존 공격)만 쓰고 스킬 세트는 설치하지 않는다. 보스는 예외(원래 별도 패턴), 잡몹은 원래 스킬이 없다.
- 구현: `EnemySkillSetInstaller.Entry`에 허용 스킬 목록 `allowedSkillIds`(`SkillDefinition.Id`)를 추가했다. 기본값은 빈 목록이고 빈 목록이면 설치하지 않는다. 목록에 ID가 있으면 비활성 보관소 아래에서 스킬 세트를 만든 뒤 허용되지 않은 스킬을 활성화 전에 제거하므로, 제거된 스킬은 Awake·예고·상태이상·골렘 도약 어댑터를 만들지 않는다. 설치된 스킬이 없으면 `EnemyStatusAwareSkillSource`를 꺼 둔다(보스와 같은 방식). 프리팹·스킬 에셋은 수정하지 않았다.
- 존치: `EnemySkillLevelRule`·`EnemySkillLevel`(5:00 이후 2, 10:00 이후 3)은 코드 그대로이고 허용 목록에 스킬이 있으면 그대로 쓰인다. 플레이어 스킬·`*AutomaticSkills` 프리팹·스킬 데이터(#289)는 변경 없음. 기본 공격, 기절·둔화·밀쳐내기 수신, 시체 처리, 재시작 정리는 코드 변경 없음.
- **되돌리는 방법:** `Enemy_Warrior.prefab`의 `EnemySkillSetInstaller` 항목 4개의 `allowedSkillIds`에 종류별 스킬 3개의 ID를 넣으면 이전 동작(스킬 3개)이 된다. "지정 스킬 1종"으로 정해지면 그 ID 1개만 넣는다. 스킬 ID는 `*AutomaticSkills` 프리팹 스킬의 `SkillDefinition.Id`다.
- 테스트: 스킬 설치를 기대하던 `EnemiesIntegration` PlayMode 시험은 시험용 도우미 `EnemySkillTestSpawn`(허용 목록을 채워 생성)을 쓰도록 바꿨다. 추가: 기본 설정 4종 설치 0개, 허용 ID만 설치(1개·3개·없는 ID), 골렘이 진동 강하 없이 도약 어댑터 없음, 플레이어 스킬 영향 없음, 재시작 뒤 적 스킬 오브젝트 없음. 보스·잡몹 무스킬은 기존 `BossesAndMob_GetNoSkills`가 확인한다.
- 결과(Unity 6000.0.82f1 배치 모드): EditMode 812개 전부 통과. PlayMode `SoulShift.EnemiesIntegration.PlayModeTests` 153개 중 148개 통과, 5개 실패는 모두 `CombatImpactFeedbackPlayModeTests.HitStyle_PreservesDamageAndSpriteColor_AndCreatesVisibleFlashAndSparks`(오버레이 `enabled`가 거짓). 이 시험은 적 스킬과 무관하며 develop 기준 실행으로 원인을 확인하지 못했다(`-nographics` 때문일 가능성, 미확인).
- **NOT_RUN:** 시작·5분·10분 구간에서 Main을 실제로 플레이해 일반 적이 기본 공격만 쓰는지 보는 확인. Windows 빌드·Profiler.

## 영혼 상태 코인 획득 허용 (2026-11-09, 2026-11-03 정원엽 확정)

- **정책:** 코인은 영혼·살아 있는 육체 모두 자석 이동·획득한다. 물약은 회복 가능한 육체(0<HP<최대 HP)에서만 이동·회복 요청하며 영혼에서는 맵에 남는다(생성 시점 10초 수명은 그대로 흐른다). PLAY·timeScale>0·게임 오버 요청 없음·활성 조건은 공통이다.
- **구현:** C `PlayerDropCollectionSource.CanCollect`에서 육체 전용 조건을 `영혼 || 살아 있는 육체`로 바꾸고, `CanCollectPotion`에 살아 있는 육체 조건을 분리했다. `DropCollector`·A HP 코드·공용 Scene/Prefab은 변경하지 않았다. 01 게임 규칙·02 계획·TEAM_ROLES·이 문서의 TC 체크리스트를 같은 정책으로 고쳤다.
- **검증:** develop `64d5e7a` 독립 복사본 Unity 6000.0.82f1 batch — `ProductionDropCollectionTests` PlayMode 20/20, 전체 EditMode 837/837 PASS, 전체 PlayMode 655/657(실패 2 = 기존 `SkillLeapAdapterTests` 도약 2건, 드롭과 무관하며 이전 원격 대조에서도 동일 FAIL·스킵 0).
- **NOT_RUN:** Main 직접 플레이(영혼으로 코인 획득·HUD 반영 육안), 획득음 청취, Windows 빌드. Test_Boss 자석 값 0 설정은 이 변경과 별개다.

## HUD 스킬 슬롯 쿨다운 표시 (2026-11-10, 정원엽 요청)

- 스킬이 발동하면 해당 HUD 슬롯 아이콘 전체가 어두워지고(기본 검정 60%), 남은 쿨다운 비율만큼 줄어들며 위쪽에서 반시계 방향으로 밝아진다. 다 밝아지면 다음 발동 가능. 첫 발동 전 대기도 같은 방식으로 표시한다.
- 남은 시간은 아이콘 가운데에 올림한 초로 표시한다. 일시정지 중에는 C 타이머가 멈추므로 표시도 멈춘다. 빈 슬롯에는 표시하지 않는다.
- C: `AutoSkillBehaviour.TryGetCooldown`, `AutoSkillSetBinding.TryGetCooldown(skillId, …)` 읽기 전용 API 추가(타이머 동작 불변).
- D 코드: `HUDController`가 플레이어 아래 `AutoSkillSetBinding`을 찾아 덮개를 런타임에 아이콘 바로 위 형제로 만든다. HUD Prefab·Main Scene은 바꾸지 않았다. 덮개 색은 Inspector `Skill Cooldown Color`. **D 확인 요청.**
- 검증: Unity 6000.0.82f1 독립 worktree 전체 EditMode 1075/1075·PlayMode 718/718 PASS(신규 2건 포함). Main 직접 플레이 육안·Windows 빌드 NOT_RUN.

## QA용 개발자 창 (2026-11-14, #393)

- 에디터·개발 빌드 전용. `Ctrl + Shift + D`로 열고 닫으며 `PauseReason.DeveloperTool`만 걸고 푼다(ESC·스킬 선택 정지 유지). 단축키로 누른 D는 뗄 때까지 이동 입력에서 뺀다.
- 보스 시점 이동(`RunClock.JumpTo` → 기존 `BossTimeReached` 경로), 스킬 관리(검색·추가·교체·제거·레벨 −/+), 플레이어 테스트(빙의용 시체·붕괴 100/30/10/1·무적)를 제공한다. 공용 Scene은 수정하지 않고 `Prefabs/Player/Resources/DeveloperWindow.prefab`을 자동 생성한다(batch mode·릴리스 빌드 제외).
- 다른 담당 API 추가(기존 동작 불변): D `PauseReason.DeveloperTool`·`RunClock.JumpTo`, C `SkillInventory.TryRemoveAt`·`TrySetLevel`. **C·D 확인 요청.**
- Main에는 `BossArrivalSequence`가 없어 중간 보스 120초 제한은 그 규칙을 연결한 Scene에서만 적용된다.
- 검증: Unity 6000.0.82f1 batch mode `Docs/Checks/DeveloperWindowChecks.cs` 60개 PASS, 전체 EditMode 1082/1082·PlayMode 732/732 PASS. 실제 키 입력(D 이동·단축키 D 차단)과 Main 직접 플레이 육안 확인은 NOT_RUN.

- **PR #395 리뷰 반영(2026-11-15):**
  - 릴리스 빌드 제외 규칙: 개발자 창 코드(`Player/DeveloperMode/*`, `DeveloperShortcut`)와 테스트용 API(`RunClock.JumpTo`, `SkillInventory.TryRemoveAt`·`TrySetLevel`, `CollapseSystem.TrySetValueForTesting`)는 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`로 감싸 릴리스 빌드에 컴파일되지 않는다. `PlayerStateController.IsDamageBlockedForTesting`은 릴리스에서 항상 false(설정 무시), `PlayerMovement`의 단축키 D 제외도 릴리스에서는 꺼진다. Development Build에서는 QA용으로 계속 열린다.
  - 릴리스 빌드에 남는 것(2026-11-15, PR #395 리뷰 P2 확인): `Resources/DeveloperWindow.prefab`(약 585KB)은 `Resources/` 규칙상 릴리스 빌드에도 포함된다. 이 프리팹을 불러오는 `DeveloperWindowBootstrap`이 릴리스에는 컴파일되지 않아 어디서도 로드·생성되지 않고, 단축키·창·테스트용 API도 모두 없다. 프리팹이 참조하는 글꼴·UI 스프라이트·육체 데이터는 기존 게임 에셋이다. 용량이 문제가 되면 릴리스 빌드 전처리로 이 프리팹을 빌드에서 빼는 방법이 있으나, 지금은 실패 시 파일이 옮겨진 채 남는 위험이 더 커서 적용하지 않았다.
  - `Prefabs/Player/Resources/DeveloperWindow.prefab`은 Resources라 릴리스 빌드에도 에셋으로 들어가지만, 로드하는 코드(`DeveloperWindowBootstrap`)가 컴파일되지 않아 쓰이지 않는다. 완전히 빼야 하면 빌드 전처리 단계로 후속 처리한다.
  - 최종 보스로 이동: 앞선 중간 보스 1·2를 건너뛰고 최종 보스만 알리며, 이동만으로는 클리어되지 않는다. 클리어는 `BossDirector`가 최종 보스 사망 때(`IsFinal`) 중간 보스 처치 여부와 무관하게 요청한다(코드 확인, 점검 `CheckFinalBossJump` 추가).
  - develop 병합: `PlayerStateController.TakeDamage`는 develop의 `IsInvincible` 판정을 유지하고 `IsDamageBlockedForTesting` 줄만 더했다. `PlayerMovement`는 끌어당김(#362)·구르기 벽 반사(#299)와 단축키 D 제외를 모두 살렸다.

## 육체→육체 직접 빙의 시 HP 비율 유지 (2026-11-10, 정원엽 사용자 확정·A 확인 필요)

- **정책:** 육체에서 다른 시체로 바로 빙의하면 직전 HP 비율을 새 최대 HP에 적용한다. 예: 50/150 → 60/180, 70/150 → 56/120. 정수로 일반 반올림(62.5 → 63)하고 최소 1을 보장한다. 영혼에서 빙의하면 기존처럼 최대치로 시작한다. 기존 01 '새 육체 HP는 최대치'(직접 빙의)를 대체한다.
- **이유:** 기존 규칙에서는 다른 시체로 갈아타는 것만으로 HP가 전부 회복되어 물약·회복 장막의 의미가 줄어들었다.
- **구현:** A `PlayerStateController.EnterBody`에서 `ResolveEntryHp`로 시작 HP를 정한다(살아 있는 육체에서 넘어올 때만 비율 적용). `HpChanged`는 새 (HP, 최대 HP)로 1회 발생하고, 무적 초기화·이동 속도·`Possessed` 이벤트 순서는 그대로다. 담당 경계상 A 소유 코드이므로 PR에서 A 확인을 요청한다.
- **자동 검증:** `PossessionHpRatioTests`(SkillsIntegration PlayMode) — 50/150→60/180, 영혼 경유 최대치, 최대 HP 유지, 반올림 5건, 최소 1, HpChanged 값, 교체 뒤 Heal 상한.
- **NOT_RUN:** Main 직접 플레이(HUD HP바 육안), Windows 빌드, 밸런스(교체 회복이 사라진 뒤 생존 난이도) 확인.

## 전투 HUD 수정: 처치 수 연결·육체 초상화 (2026-11-14, #366, AD-U02)

- 점검: 실제 Main을 640x360으로 그려 영혼·육체 4종·스킬 10칸(쿨다운 표시 포함)·코인 5자리·진행 14:59 상태를 확인했다. HUD 글자가 칸을 넘거나 겹치는 곳은 없었다. 고칠 곳은 아래 두 가지였다.
- 처치 수: `-`만 보이던 우상단 처치 수를 실제 값으로 연결했다. D의 `Core/RunKillCounter`가 적 담당의 공개 사망 이벤트(`EnemyDeathEvents.Died`)를 세고, 새 런(START·GAME_OVER → PLAY)에서 0으로 돌아간다. 일시정지 → 계속하기는 유지한다. 적 담당 코드는 바꾸지 않았다.
- 초상화: 회색 임시 이미지를 육체 문장(`SoulUI_BodyCrest_*_v1`, 32x32, 스킬 선택 화면과 같은 그림)으로 바꿨다. 1배로 그리도록 자리를 36x36 → 32x32(링 중심 그대로)로 맞췄다. 목록에 없는 육체는 초상화를 숨긴다.
- 적용 방법: `Tools > SoulShift > UI > Apply HUD Portraits and Kill Counter (existing prefab)`, `Tools > SoulShift > Main > Apply Run Stats To Main`. HUD.prefab과 Main.unity를 다시 생성하지 않아 내부 ID가 그대로다. `Create Main Scene`·HUD 생성 도구도 같은 구성으로 만든다. `Validate Main Scene`이 집계기와 HUD 연결을 검사한다.
- 임시로 정한 것(팀 확인 필요): 처치 수는 PLAY 중에 죽은 모든 적(일반 적 4종·잡몹·보스)을 세고, 누가 죽였는지는 구분하지 않는다(`RunKillCounter.CountsAsKill` 한 곳). 위 §2의 "처치 수 데이터 소유자 없음" 기록은 이 변경으로 HUD에 한해 해소했다. 결과 화면의 처치 수 카드는 아래 "결과 화면 처치 수 연결" 절에서 같은 집계기에 연결했다.
- 집계기가 없는 Scene(HUDTest 등)에서는 처치 수가 `-`로 남는다.
- 검증: Unity 6000.0.82f1 독립 worktree batch. 신규 `HudRunStatsPlayModeTests` 2/2 PASS(실제 Main: 적 사망마다 처치 수 증가·일시정지 후 유지·재시작 0, 육체 4종 초상화), UI PlayMode 묶음 13/13, 전체 EditMode 1082/1082, `Validate Main Scene` 통과.
- **NOT_RUN:** 실제 장치로 Main 직접 플레이, 화면 육안(초상화가 붕괴 링과 어울리는지), Windows 빌드.

## 결과 화면 처치 수 연결 (2026-11-14, #369 일부, AD-U02)

- 게임 오버·클리어 결과 카드의 "처치" 항목이 항상 숨겨져 있던 것을 HUD와 같은 `RunKillCounter`에 연결했다. `ResultScreenView.killCounter`가 비어 있으면 기존처럼 숨김(`hideUnavailable`) 또는 `-`다.
- 집계기는 다음 런이 시작될 때 0으로 돌아가므로, 결과 화면에서는 끝난 런의 값이 그대로 보인다.
- Main 적용: `Tools > SoulShift > Main > Apply Run Stats To Main`이 결과 화면 두 개에도 집계기를 연결한다(다시 생성하지 않음). `Validate Main Scene`이 이 연결을 검사한다.
- 지금 Main의 결과 카드는 생존 시간·처치·코인·처치한 보스·마지막 육체 5장(위 3·아래 2)이다. 어떤 항목을 보일지는 여전히 TBD-12(Inspector `stats`)다.
- 카드 그림·배치 디자인은 바꾸지 않았다. #369의 나머지(타이틀·결과·일시정지 화면 디자인 수정)는 에셋 작업과 함께 뒤에 한다.
- 검증: Unity 6000.0.82f1 독립 worktree batch. 신규 `Main_ResultScreenShowsKillCountOfFinishedRun` PASS(실제 Main: 3마리 처치 → 게임 오버 → 두 결과 화면 값 3·처치 카드 표시·카드끼리 겹치지 않음 → 재시작 뒤 0), UI PlayMode 묶음 14/14, 전체 EditMode 1082/1082, `Validate Main Scene` 통과.
- **NOT_RUN:** 실제 화면 육안(5장 배치가 버튼과 어울리는지), 전체 PlayMode, Windows 빌드.

## 빙의 순간 히트스톱 (2026-11-14, #348, AD-P01)

- 빙의에 성공한 순간 게임 시간을 약 0.08초(실제 시간) 멈춘다. 영혼→육체, 육체→육체 직접 빙의 모두 같다.
- 공통 정지 규칙(D): `GameFlow.RequestHitStop(seconds)`를 추가했다. PLAY 중에만 받고, 상태는 PLAY 그대로 두고 `timeScale`만 0으로 만든다. `timeScale`은 여전히 `GameFlow.ApplyTimeScale` 한 곳에서만 정한다.
- 다른 정지와의 관계: ESC·능력 선택·결과 화면처럼 상태가 바뀌면 히트스톱은 그 자리에서 끝나고 그 화면의 정지가 우선한다. 히트스톱이 끝날 시각이 지나도 일시정지·결과 화면을 풀지 않는다. PLAY가 아닐 때의 요청은 거부한다.
- 겹친 요청은 더 늦게 끝나는 쪽을 따르고, 한 번의 멈춤은 최대 0.5초(`GameFlow.MaxHitStopSeconds`)로 제한한다.
- 호출: `Core/PossessionHitStop`이 A의 공개 이벤트 `PossessionSystem.Possessed`를 구독해 요청한다. 빙의·플레이어 코드와 `Player.prefab`은 바꾸지 않고 Main의 Player 인스턴스에만 붙였다(`Tools > SoulShift > Main > Apply Possession Hit Stop To Main`, 다시 생성하지 않음). `Validate Main Scene`이 검사한다.
- 임시값(Inspector): 길이 `seconds` 0.08(01 §17 결정값), 켜고 끄기 `hitStopEnabled`. 타격 히트스톱 등 다른 곳에서도 같은 `RequestHitStop`을 쓸 수 있다.
- 알아 둘 점: 멈춘 동안 `Time.timeScale`이 0이라, 이 값을 정지로 보는 기존 코드(적 AI·투사체·자동 스킬·드롭 획득·플레이어 이동 입력)가 함께 멈춘다. 효과음은 상태 기준(`SfxPauseGate`)이라 끊기지 않는다. 시야 페이드·BGM처럼 실제 시간을 쓰는 연출은 계속 진행한다.
- 검증: Unity 6000.0.82f1 독립 worktree batch. 신규 `GameFlowHitStopPlayModeTests` 6/6(잠깐 멈췄다 재개·PLAY 유지 / PLAY 밖·잘못된 값 거부 / 히트스톱 중 일시정지 우선·재개 전까지 정지 유지 / 게임 오버 우선·새 런 정상 / 긴 요청 우선·최대 길이 / 실제 Main에서 빙의 이벤트로 멈췄다 재개), 관련 PlayMode 묶음 22/22, 전체 EditMode 1082/1082, `Validate Main Scene` 통과.
- **NOT_RUN:** 실제 플레이 체감(0.08초가 눈에 띄는지), 전체 PlayMode, Windows 빌드. 카메라 흔들림·플래시(#347), 효과음(#349), 연출 길이(#345)는 이 변경에 없다.

## 플레이어 끌어당김 수신 연결 지점 (2026-11-14, #362, 제안 · 팀 합의 대기)

- 보스 패턴(사슬 당기기 #350, 영혼 흡수 #359)이 플레이어를 한 지점으로 끌어당길 수 있는 수신 지점만 추가했다. 실제 보스 패턴 호출은 B가 나중에 붙인다. 호출자가 없으면 기존 이동은 바뀌지 않는다.
- **연결 지점:** `SoulShift.Combat.IPlayerPullReceiver`(`BeginPull(source, target, speed, maxSeconds, PullKind)`, `EndPull(source)`, `IsPulled`) — 구현은 `PlayerStatusEffects`(허용 판단)와 `PlayerMovement`(이동, `PullEnded(source, PullEndReason)` 이벤트). 순수 계산은 `PlayerPullRules`.
- **규칙(제안):** 육체는 `Chain`·`SoulAbsorb` 모두, 영혼은 `SoulAbsorb`만 받는다(피해 없음). 영혼의 기절·둔화·밀쳐내기 면역은 그대로다. 끌리는 동안은 입력·구르기보다 끌림이 우선하고, 이동은 Rigidbody2D 속도로만 하므로 맵 경계·장애물 충돌 규칙(영혼은 돌 통과·경계 불가, #259)을 그대로 따른다.
- **종료:** 도착(목표 0.1유닛 이내) / 최대 시간 / `EndPull` / 새 기절·밀쳐내기 / 형태 전환(빙의 포함)·새 런·비활성화·게임 오버. 일시정지 중에는 이동과 남은 시간이 함께 멈춘다. 빙의 연출 중(무적)인 육체와 게임 오버 요청 뒤에는 새 끌림을 거부한다.
- **미정(TBD):** 도착 반경 0.1, 다른 호출자 재호출 시 "새 호출이 대체", 기절·밀쳐내기가 끌림을 끊는 규칙, 속도·시간 수치(호출자가 정함), 끌림 중 표시·연출. 팀 합의 필요.
- **검증:** EditMode 전체 1088/1088 PASS(신규 6건 포함). PlayMode 신규 15건 PASS, 전체 PlayMode는 이 환경에서 기준선(develop 702b954)도 156건 실패(Bosses·Enemies 쪽, 조명 오류 등)로 동일해 새 실패 없음 — 불안정한 1건은 단독 재실행 PASS. NOT_RUN: Main 직접 플레이, Windows 빌드.

## 빙의 순간 카메라 흔들림·화면 플래시 (2026-11-14, #347, 제안·팀 합의 대기)

- `PossessionScreenFx`(CombatIntegration)가 `PossessionSystem.Possessed`를 구독해 빙의 1회당 `CameraShake.Shake` 1회(기본 Medium)와 전체 화면 플래시 1회를 낸다. 씬·프리팹은 바꾸지 않고 플레이어의 PossessionSystem에 자동으로 붙는다. 기존 D·A 파일은 수정하지 않았다(CameraShake는 공개 `Shake`만 호출). 겹친 흔들림은 CameraShake 규칙(약한 요청 무시·강한 요청 덮어쓰기)을 따라 원위치로 돌아온다.
- 플래시: 비PLAY 전환(일시정지·선택창·게임 오버)·새 런·비활성에서 즉시 지우고 timeScale 0(히트스톱)에서는 시간이 멈춘다. 임시값(TBD, Inspector): 색 청록 연한색, 불투명도 0.22(상한 0.35 고정), 0.14초 선형 감소, 재시작 최소 간격 0.34초(초당 3회 이하).
- 검증: 전체 EditMode 1085/1085, 신규 PlayMode 9/9. 전체 PlayMode는 develop 기준선(전역 라이트 오염)과 같은 실패 구간이다. 육안(Main 직접 플레이)·#348 히트스톱과 합친 상태 NOT_RUN.

## 영혼 60초 타이머 보스 등장 연출 중 정지 검증 (2026-11-14, #344)

- 정지 구현은 이미 develop에 있다(`PlayerStateController.IsSoulTimerSuspended`를 `BossArrivalSequence`가 컷씬 시작에 켜고 연출·필드 확장 종료 시 이전 값으로 복구). 이번 작업은 검증 테스트만 추가했고 A 파일(PlayerStateController)과 운영 코드는 수정하지 않았다.
- 추가 테스트 `BossArrivalSoulTimerPlayModeTests` 4건: 연출 전 구간 매 프레임 정지 후 남은 값부터 재개, 연출 중 게임 오버·재시작 뒤 정지 잔존 없음, 보스전 중 영혼 시간 만료 시 게임 오버(TC-16), 일시정지·능력 선택과 연출·전투가 겹쳐도 정지·재개 정상. 단독 실행 4/4 PASS. 전체 PlayMode에서는 기존 기준선의 전역 라이트 중복 오염으로 같이 실패한다(단독 실행 시 통과). Main 씬 실제 연결 검증은 #335 병합 전이라 NOT_RUN.

### 영혼 사냥꾼 분신 소환 (AD-B09, 2026-11-15, #361, 제안, 팀 합의 대기)

- 모듈 패턴 `BossShadowClonePattern`(`BossPatternKind.ShadowClone = 103`)으로 구현했다. 약한 분신 2기가 보스 양옆(플레이어를 보는 방향 ±90°, 거리 2.5)에 나타나 예고(0.8초, 분신마다 기존 Telegraph_Charge) 뒤 플레이어 쪽으로 0.6초 돌진하고, 돌진이 끝나거나 패턴이 취소되면 즉시 제거된다. 분신은 보스와 별도 GameObject인 `BossShadowClone`(IDamageable만 구현)이라 EnemyHealth·EnemyLifecycle2D·EnemyCorpse·MobDropOnDeath·IPossessableCorpse가 없다. 따라서 처치 수(EnemyDeathEvents→RunKillCounter)·코인/드롭·시체·빙의 대상에 들어가지 않으며 기존 로직은 수정하지 않았다. 영혼 상태는 `TakeDamage`에서 자동 면역. 임시값(TBD, Inspector): 분신 수 2, 예고 0.8초, 돌진 0.6초, 속도 배율 ×3, 피해 배율 0.5(분신 하나에 최대 1회), 분신 체력 20, 거리 2.5, 양옆 각도 90°. 피해 호출은 `BossShadowClone.TryDamagePlayerOnContact` 한 곳(#381 병합 뒤 attacker 인자 추가 필요). `Boss_Final` 순서는 설치 메뉴(`Tools/SoulShift/Bosses/Setup Shadow Clone Pattern`, 멱등)로 끝에 추가한다.

### 영혼 사냥꾼 영혼 흡수 (#359, 제안 · 팀 합의 대기)

- 신규 모듈 패턴 `BossSoulAbsorbPattern`(`BossPatternKind.SoulAbsorb = 101`, Boss_Final 순서 맨 끝)을 추가했다. 보스 중심 원형 구역(반지름 6) 안의 플레이어를 보스 쪽으로 끌어당기고(공용 수신 `IPlayerPullReceiver.BeginPull(..., PullKind.SoulAbsorb)`, 영혼도 끌린다), 육체만 0.5초마다 `AttackDamage × 0.25` 틱 피해를 받는다(영혼은 끌림만, FR-P10 예외). 예고 1초 → 흡수 3초(구역 표시 유지) → 마무리 0.4초. 임시값(TBD, 모두 Inspector): 반지름 6, 끌림 속도 2.5, 정지 거리 1.2, 틱 간격 0.5초, 틱 배율 0.25. 육체↔영혼 전환 때 수신 쪽이 끌림을 한 번 취소하고 구역 안이면 다음 물리 프레임에 다시 건다. 정지·사망·새 런·게임 오버·비활성에서 끌림·구역 표시를 해제한다. 효과음은 #372, 피해 공격자 인자는 #381 병합 뒤 `DealTickDamage` 한 곳에 붙인다.

## 키보드로 스킬 선택·교체 (2026-11-13, #370, AD-U01)

- 선택 화면: 화살표·A/D로 카드를 옮기면 그 카드가 고른 카드가 되고, Enter·Space로 확정한다(이동으로 고르기 → 확정의 2단계). 마우스는 그대로 쓴다. 코인 선택지는 Enter·Space로 받는다.
- 교체 화면(5열 2줄): 화살표·WASD로 칸을 옮기고 Enter로 확정, Esc로 취소한다. 선택 화면의 Esc는 아무 일도 하지 않고 일시정지도 열지 않는다(`GameFlow.allowMenuDuringSelection` 기본 false 유지).
- 열린 뒤 0.3초(`SkillSelectionController.inputIgnoreSeconds`, 실제 시간) 동안 키 입력을 무시한다. 키는 새로 눌린 것만 받으므로 빙의 전부터 누르고 있던 이동 키도 반응하지 않는다.
- D 코드: `SkillSelectionController`(키 처리, 이 화면 버튼의 UI 자동 이동 끔), `SkillSelectionRules.MoveInRow`·`MoveInGrid`. Prefab·Main Scene·C 세션 코드는 바꾸지 않았다. 키 처리는 `LateUpdate`에서 한다. Esc로 취소한 프레임에 `GameFlow.Update`가 같은 Esc로 일시정지를 여는 것을 막기 위해서다.
- 문서에 없어 임시로 정한 것(팀 확인 필요): 끝에서 반대편으로 넘어가지 않고 멈춘다 / 아직 고른 것이 없을 때 첫 이동은 방향과 무관하게 첫 카드·첫 칸 / 0.3초 무시는 키보드에만 적용하고 마우스 클릭은 바로 받는다 / 교체 화면 확정은 01 §17 문구대로 Enter만(Space 제외, `IsConfirmPressed` 한 곳). 01 §17 원문은 PR #330(미병합)에 있다.
- 검증: Unity 6000.0.82f1 독립 worktree batch, `SkillSelectionUIPlayModeTests` 15/15 PASS(신규 6: 카드 이동·끝에서 멈춤·Space 확정, 열린 직후 입력 무시, 코인 Enter 한 번 지급, 교체 격자 이동·Esc 취소·Enter 확정·메뉴 안 열림, 선택 화면 Esc 무시, 이동 규칙), 전체 EditMode 1082/1082 PASS. 키는 가상 키보드로 넣었다.
- **리뷰 반영(2026-11-15, PR #383 P2 — Wanaby4751):** `Navigation.Mode.None`은 방향 이동만 끄고 버튼의 Submit은 그대로라, 확인 버튼에 포커스가 있으면 EventSystem(`InputSystemUIInputModule`)이 Enter로 `onClick`을 불러 0.3초 잠금을 우회했다. 버튼 리스너에 `IsLockedKeyboardSubmit`(잠금 시간 안이고 이번 프레임에 Enter·Space가 눌렸으며 마우스 왼쪽 버튼 입력이 없으면 막음)을 넣어 카드·교체 칸·확인·취소 버튼 모두 같은 잠금을 따르게 했다. 마우스 클릭은 그대로 바로 받는다.
- 회귀 테스트 `UiSubmitRespectsOpeningGuardAndWorksAfterIt`: 실제 EventSystem + `InputSystemUIInputModule`로 확인 버튼에 포커스를 둔 채 Enter → 잠금 안에서는 확정 안 됨, 0.35초 뒤에는 확정. 수정을 끄면 리뷰 재현과 같이 실패(기대 0, 실제 1)하고 되돌리면 통과하는 것을 확인했다. 최신 develop(`57a03aec`) 병합 후 UI PlayMode 21/21 PASS.
- **의도한 동작(2026-11-15, PR #383 P3 — hosuck1012 확인 요청):** 이 화면에서는 EventSystem의 방향키·게임패드 UI 자동 이동(`Navigation.Mode.None`)을 일부러 끈다. 카드·칸 이동은 `SkillSelectionController`가 화살표·WASD로 직접 처리해야 고른 카드와 포커스가 하나로 맞고, 자동 이동이 켜져 있으면 같은 키에 두 번 움직인다. 01·명세서의 입력 대상은 키보드·마우스뿐이라 게임패드는 지원하지 않는다(필요해지면 `LateUpdate` 입력 처리에 추가).
- **NOT_RUN:** 실제 키보드로 Main 직접 플레이(빙의 직후 E·이동 키가 넘어오지 않는지 체감), 화면 육안, 전체 PlayMode, Windows 빌드. 키 안내 문구는 화면에 아직 없다(#367에서 배치와 함께 다룬다).

## Test_Boss 코인·물약 획득 보정 (2026-11-15, #254 나머지)

- 문제: 보스 확인용 `Test_Boss.unity`의 `DropCollector`가 물약 수신기 없이 자석 반경·속도·획득 반경이 모두 0이었고, `DropSystem.itemPrefab`도 비어 있었다. 그래서 Test_Boss에서는 코인과 물약을 하나도 줍지 못했다. Main은 #254 앞부분(2026-11-04)에서 이미 고쳤다.
- 수정: Main과 같은 값으로 맞췄다. 자석 반경 3·속도 8·획득 반경 0.5(`MainSceneBuilder`의 `MagnetRadius`·`MagnetSpeed`·`PickupRadius`와 같음, 임시값 TBD-12), 물약 수신기는 `Player.prefab`에 이미 있는 `PlayerPotionReceiver`를 연결, 드롭 Prefab은 `Prefabs/Drops/DropItem.prefab`.
- 범위: `Test_Boss.unity`만 바꿨다(A가 만든 테스트 씬이고 #254 범위). `Player.prefab`·드롭 코드(C)는 바꾸지 않았다. 2026-11-03에 `SoulShift_2D_reward`에서 하던 옛 수정은 바탕이 오래돼 쓰지 않고 최신 develop에서 새로 했다. 당시 API로 저장되지 않던 `itemPrefab`은 이번에는 `SerializedObject`로 정상 저장됐다.
- 검증: Unity 6000.0.82f1 독립 worktree batch, 최신 develop(`57a03aec`) 병합 후. 신규 `TestBossPickupPlayModeTests` PASS(실제 Test_Boss: 연결값 확인 → 기사 육체로 피해 20 → 코인·물약 생성 → 자석으로 코인 +1, HP +5), 함께 돌린 `BossRewardPlayModeTests` 포함 22/22, 전체 EditMode 1112/1112.
- **실제 적 사망 경로 확인(2026-11-15, PR #402 리뷰 참고 의견 — hosuck1012):** 위 테스트는 `TrySpawn`으로 드롭을 직접 만들어 `MobDropOnDeath` 경로를 거치지 않는다. `TestBoss_MobDeathDropIsCollected`를 추가했다. Test_Boss에서 `Mob_ShadowA`를 플레이어 옆에 만들고 `EnemyHealth.TryTakeDamage`로 죽이면 `MobDropOnDeath` → `DropSystem`이 코인을 떨어뜨리고(잡몹 `DropSettings`는 코인 확정) `DropCollector`가 자석으로 주워 지갑이 늘어나는지 본다. 01 §10 드롭 규칙상 바닥 드롭은 잡몹만 하고(일반 적은 시체, 보스는 처치 보상) 잡몹만 확인한다. 최신 develop(`eecadefe`) 병합 후 `SoulShift.UI.BossHealth.PlayModeTests` 7/7 PASS.
- **NOT_RUN:** 에디터에서 Test_Boss 직접 플레이(화면에서 드롭·획득 육안), 전체 PlayMode.

## 인게임 HUD v2 전면 배치 (2026-11-15, #368, #425·#413 일부)

- **배치(사용자 레퍼런스: 롤 인게임 화면):** 좌상단 프로필(초상화·육체 이름·플레이 타임·빙의 스택 4칸), 우상단 처치 수·코인·상점 버튼, 하단 중앙 스킬 10칸·HP 막대·붕괴 막대·아이템 6칸(숫자키 1~6), 상단 중앙 보스 체력판(왼쪽 원에 보스 얼굴)과 그 위 중간 보스 카운트다운. 상단 중앙의 보스 진행 표시 3칸은 사용자 결정으로 뺐다.
- **프로필의 보스 시간 제거(2026-11-15 사용자 결정):** 프로필 원본을 v3(`HUD_Rework_20261115_v3`, 오른쪽 2줄: 이름·플레이 타임)로 바꾸고 '다음 보스/제한 시간' 줄을 지웠다. 중간 보스 제한 시간은 체력판 위 카운트다운만 보여 준다. 그래서 HUD에 **다음 보스까지 남은 시간은 표시하지 않는다.** 명세서 FR-U01·01 §13의 'HUD에 다음 보스 시간 표시'와 01 §12의 "HUD는 '다음 보스' 대신 남은 제한 시간" 문구는 이 결정에 맞게 고쳐야 한다(문서 수정 필요). `HUDController.nextBossText`는 선택 항목으로 바꿨다(없어도 플레이 타임·카운트다운은 동작).
- **에셋:** `Art/UI/HUD_v2`(README_KO 참고). 요구사항 명세서 v1.7(#411) 기준 고해상도 원본 8장을 2배 텍스처로 줄이고 잘랐다. 원본·가공 스크립트는 커밋하지 않았다. 상품 7종·환경 공격 3종 아이콘(14px·32px)도 함께 넣었다.
- **적용 방식:** `Tools > SoulShift > UI > Apply HUD Layout v2 (existing prefab)`(`HUDLayoutV2Builder`)가 HUD.prefab의 기존 오브젝트(컨트롤러가 참조하는 Text·Image)를 새 자리로 옮기고 새 칸만 더한다. Prefab 내부 ID와 Main 연결이 유지되고, 두 번 실행해도 결과가 같다(파일 비교로 확인). BossHealthHUD.prefab도 같은 메뉴에서 바꾼다. Main은 `Tools > SoulShift > Main > Apply HUD Layout v2 To Main`이 보스 체력판 인스턴스의 루트 위치·크기를 Prefab 값으로 써 넣는다(루트 RectTransform은 되돌리기로 지워지지 않는 기본 덮어쓰기라서). `Validate Main Scene`이 이 값이 Prefab과 같은지 검사한다. `HUDGenerator`(새로 만들기)도 마지막에 같은 배치를 얹는다.
- **코드:** `HUDController`의 `nextBossText`를 선택 항목으로 바꾸고, `bossTimerRoot`·`bossTimerText`(제한 시간이 있는 중간 보스전에서만 켬, 30초 이하 경고 색), `possessionStackTexts`(4칸) 추가. `BossHealthHUD`에 `bossIcon`·`bossIconSprites` 추가. 보스 이름을 결정대로 "철쇄 집행관"으로 고쳤다(이전 "영혼 집행관"은 결정 전 문구).
- **아직 데이터가 없는 칸(자리만):** 빙의 스택은 '-'(집계 #424 후 `현재/50`·MAX), 아이템 6칸은 빈 칸과 키 번호만(상품·환경 공격 #414·#423 후), 상점 버튼은 누를 수 없음(#413 후).
- **임시로 정한 것:** 표시 크기(프로필 176×81, 카운터 150×22, 하단 판 320×70, 보스판 250×46, 타이머 100×16), HP 막대 초록·영혼 시간 청록·붕괴는 기존 단계 색, 스킬 아이콘 16px·아이템 아이콘 14px. 화면 차지 비율은 직접 플레이로 확인이 필요하다.
- **검증:** Unity 6000.0.82f1 batch, develop `6702f145` 기준. 적용 메뉴 2회 실행 후 HUD.prefab 동일, `Validate Generated SoulUI HUD`·`Validate Main Scene` 통과. EditMode 전체 1413/1413(보스 체력판 테스트 2개는 v2 규격으로 갱신: 이름 Galmuri9 10·결정 이름 3개, 너비 250), PlayMode 묶음(`BossMapTheme`·`BossArrivalSequence`·`SoulShift.UI.Tests`·`BossEnvironmentHazard`·`BossDirector`·`GameFlowHitStop`·`BossHealth`·`SkillSelection`) 70/70. 실제 Main을 640×360으로 렌더해 영혼·육체(스킬 7개)·보스 경고·중간 보스전(카운트다운·보스 얼굴)·일시정지 화면을 캡처로 확인했다.
- **NOT_RUN:** 에디터·빌드 직접 플레이(화면 차지 비율·글자 가독성 체감), 전체 PlayMode. 일시정지 화면의 큰 PAUSE 로고가 보스 체력판을 덮는 것은 #369(일시정지 화면 수정)에서 다룬다.

## 일시정지·크레딧 화면 수정 (2026-11-16, #369, AD-U02)

- **확인(640×360 실제 Main 캡처, HUD v2 기준):** 일시정지 화면의 PAUSE 로고(y 26~90)가 좌상단 프로필과 상단 중간 보스 카운트다운·체력판을 덮었다. 크레딧 화면은 배경이 단색이었다. 타이틀(#439 이후 START·CREDITS·QUIT)·게임 오버·클리어 화면은 HUD가 숨겨진 상태라 겹침·잘림이 없었고, 재시작 뒤 결과 카드 값(생존 시간·마지막 육체)이 초기화되는 것도 확인했다. 부활권 개정(AD-SH07)은 결과 화면을 바꾸지 않는다.
- **일시정지:** 일시정지 중에도 HUD를 뒤에 보이게 두는 기존 방식은 유지하고, 로고·메뉴를 HUD의 위(y 85까지)·아래(y 286부터) 띠 사이로 옮겼다. 로고 y 92(320×64), 메뉴 패널 y 160(240×120), RESUME·SETTINGS·TITLE 버튼 y 170·205·240.
- **크레딧:** 단색 대신 타이틀 배경 그림을 어둡게(색 0.32, 0.36, 0.44) 깔아 시작 화면과 이어 보이게 했다. 글자·패널·BACK은 그대로다.
- **적용:** `Tools > SoulShift > UI > Apply Pause and Credits Layout (existing prefabs)`가 PausePanel·CreditsPanel Prefab을 다시 만들지 않고 그 자리에서 고친다(Main·TitleShopTest·B의 Test_Boss·BossArrivalTest가 같은 Prefab의 버튼을 가리켜 내부 ID를 유지). Scene 파일은 바뀌지 않는다. 새로 만들기(`GameScreenBuilder.BuildPausePanel`·`BuildCreditsPanel`)도 같은 값을 쓴다.
- **임시로 정한 것:** 일시정지 배치 값, 크레딧 배경 색.
- **검증:** Unity 6000.0.82f1 batch, #433 브랜치 위. 신규 EditMode `PauseLayoutTests`(Prefab 값으로 640×360 화면 사각형을 계산해 PAUSE 로고·메뉴가 HUD 프로필·처치/코인·카운트다운·하단 판·보스 체력판과 겹치지 않고 버튼이 메뉴 패널 안에 있는지) 통과. EditMode 전체 1436/1436, PlayMode 묶음(`CreditsView`·`SoulShift.UI.Tests`·`BossArrivalSequence`·`MainBossArrival`·`GameFlowHitStop`·`BossHealth`·`HudRunStats`·`SkillSelection`) 40/40, `Validate Main Scene` 통과. 중간 보스전 중 일시정지·크레딧·게임 오버·클리어를 캡처로 확인했다.
- **NOT_RUN:** 에디터·빌드 직접 플레이, 전체 PlayMode. 설정 버튼은 TBD-12라 계속 비활성이다.

## 스킬 선택·교체 화면 수정 (2026-11-16, #367, AD-U02)

- **확인한 문제(640×360 실제 Main 캡처, HUD v2 기준):** 선택 패널(620×284, 화면 가운데)이 좌상단 프로필·하단 판·상단 보스 체력판에 걸쳐, 반쯤 가려진 HUD 테두리가 패널 밖으로 삐져나와 보였다. 조작 키 안내가 없었다. 카드 5장·교체 10칸·코인 카드 자체의 겹침·잘림은 없었다.
- **HUD 숨김:** 선택·교체 화면이 열린 동안(`PauseReason.Selection`) HUD와 보스 체력판을 숨기고, 닫히면(선택·교체·교체 취소) 다시 보인다. 규칙은 `SkillSelectionRules.HidesHud` 한 곳이고, 각 HUD의 Inspector `hideDuringSelection`(기본 켬)으로 끌 수 있다. ESC 메뉴·상점 정지에서는 HUD를 그대로 남긴다. 교체 화면은 자기 10칸을 보여 주므로 HUD 스킬 줄이 없어도 정보가 빠지지 않는다.
- **조작 키 안내:** 패널 아래 버튼 줄 밑에 한 줄(`KeyGuide`, Galmuri7). 선택 화면 "방향키 이동 · Enter 선택", 교체 화면 "방향키 이동 · Enter 교체 · Esc 취소", 코인 화면 "Enter 받기". 문구는 `SkillSelectionController`의 Inspector 값이다. **#428(일반 선택창 취소·Esc, C)이 들어오면 선택 화면 문구에 'Esc 취소'를 더한다.**
- **적용:** `Tools > SoulShift > UI > Apply Skill Selection Key Guide (existing prefab)`가 기존 SkillSelectionPanel.prefab에 안내 줄만 더한다(여러 번 실행해도 같음). Main의 패널은 Prefab 인스턴스라 Main 파일은 바뀌지 않는다. 새로 만들기(`Create Skill Selection Panel and Test Scene`)도 같은 줄을 만든다.
- **임시로 정한 것:** 선택 중 HUD 숨김 기본값, 안내 문구와 색(0.55, 0.65, 0.72).
- **남은 것(다른 담당):** 코인 카드가 "코인 100"으로 나온다. 01 §18.4 개정값 10은 C의 `PlayerSkillSelectionBinding.emptyCandidateCoinReward`이며 #428에서 바뀐다.
- **검증:** Unity 6000.0.82f1 batch, #433 브랜치 위. 신규 `SkillSelectionScreenLayoutPlayModeTests` 2개(숨김 규칙 조합, 실제 Main에서 선택·교체·코인 화면 각각 HUD 숨김·안내 문구, 선택·교체 취소 뒤 HUD 복귀) 통과. PlayMode 묶음(`SkillSelection`·`SoulShift.UI.Tests`·`BossHealth`·`BossArrivalSequence`·`MainBossArrival`·`BossMapTheme`·`GameFlowHitStop`·`HudRunStats`·`CreditsView`·`BossDirector`) 55/55, EditMode 전체 1435/1435, `Validate Main Scene` 통과. 640×360 캡처로 선택(카드 5장)·교체·코인 화면에 HUD가 걸치지 않고 안내 줄이 패널 띠 안에 들어가는 것을 확인했다.
- **NOT_RUN:** 보스전 중 선택 화면에서 체력판 숨김의 실제 화면(규칙 테스트로 대신), 에디터·빌드 직접 플레이, 전체 PlayMode.

## 육체별 빙의 스택·10단위 보너스 (2026-11-16, #424, TC-50·TC-51)

- 성공한 빙의마다 새 육체 종류에 +1(영혼→육체·육체→육체, 부활 복귀 제외), 50에서 집계 중단, 새 런 초기화. 10스택마다 최대 HP·공격력 +5%(50스택 ×1.25, HP는 정수 반올림·공격력은 소수 유지). 값(10·50·5%)은 01 §18.3 확정값이며 플레이테스트 후 조정한다. `PossessionStacks`가 값을 관리하고 HUD(#425)는 읽기만 한다.
- **ID가 없는 육체:** `BodyDefinition.Id`가 비어 있으면 스택 집계만 건너뛰고 빙의는 그대로 진행한다(PR #435 리뷰 P1). `GetStacks(string bodyId)`로 ID로도 읽을 수 있다.
- **남은 연결:** 공격력 배율은 B가 `GetAttackMultiplier`를 기본 공격 피해에 곱해야 게임에 반영된다(수리검 상한·스킬 피해 적용 여부는 기획 확인). HUD는 D(#425), 이펙트·사운드는 #426·#427(`TierReached`), 상점 가산(#419)은 `ResolveMaxHp`에서 합산한다.
- **검증:** Editor 점검 `PossessionStackChecks`(`-executeMethod SoulShift.Player.Editor.PossessionStackChecks.Run`)에 ID 없는 육체 검사를 추가했다.

## 인게임 상점 틀 (2026-11-16, #413, AD-SH01·AD-SH02, TC-40)

- **열기:** HUD 코인 표시 옆 상점 버튼(#368의 `ShopButton`)을 마우스로 눌러서만 연다. 단축키는 없고 버튼의 키보드 이동(Navigation)은 꺼 두었다. 열기 규칙은 `InGameShopRules.CanOpen` 한 곳에서 정한다. PLAY 중(육체·영혼 모두)에만 열리고 Pause·선택·교체·결과·타이틀에서는 GameState가 PLAY가 아니라 막힌다. 보스 등장 연출(`BossArrivalSequence.IsCinematic`, 컷씬~필드 확장 종료)·빙의 연출(`PossessionEffect.IsPlaying`)·히트스톱(`GameFlow.IsHitStopActive`) 중에도 막는다. 연출이 끝난 보스 전투 중에는 열 수 있다. 열 수 없을 때는 상점 버튼을 눌러도 반응하지 않는다(`interactable` 끔).
- **정지:** 새 정지 사유 `PauseReason.Shop`. 열린 동안 PAUSE라 진행 시간·붕괴·영혼 잔여·적·중간 보스 120초가 멈추고, 닫을 때 자기가 건 정지만 푼다(다른 정지 사유가 남으면 PAUSE 유지). BGM은 `BgmDirector`가 Menu 사유에서만 멈추므로 상점 중에도 계속되고, 게임 효과음은 기존 PAUSE 규칙(`SfxPauseGate`·`SoulSfx`)대로 멈춘다(01 §18.1). 코드 변경 없이 기존 규칙으로 맞는 것을 확인했다.
- **닫기:** 패널의 CLOSE 버튼, 또는 ESC. ESC는 `GameFlow`의 ESC 처리가 끝난 뒤(LateUpdate) 닫아서, 같은 ESC로 Pause 메뉴가 열리지 않는다. 타이틀로 나가거나 새 판을 시작하면 닫힌 채로 돌아간다.
- **화면:** `Prefabs/UI/InGameShopPanel.prefab`(정렬 95, HUD·선택 위, PAUSE 아래). 반투명 덮개와 위·아래 HUD 사이(y 90~280)의 중립 패널 하나에 SHOP 글자, 상품 자리 `ProductList`, '상품 준비 중', CLOSE를 둔다. 기존 상점 화면 에셋(#160)의 패널·빈 상자 그림을 재사용했다. 우상단 코인 표시는 가리지 않는다.
- **타이틀 SHOP 삭제(FR-U04·TC-22 폐기):** 시작 화면은 START·CREDITS·QUIT. `StartPanel.prefab`은 다시 만들지 않고 그 자리에서 SHOP 버튼만 지우고 CREDITS·QUIT를 한 칸씩 올렸다(B의 `Test_Boss`·`BossArrivalTest` Scene이 같은 Prefab의 다른 버튼을 가리켜서 내부 ID를 유지). Main의 ShopPanel 인스턴스와 `GameScreenController`의 SHOP 연결을 지웠다. `GameScreenController`의 타이틀 SHOP 참조는 선택 항목이 되어 여는 버튼이 없으면 경고 없이 쓰지 않는다. `GameState.Shop`과 `GameFlow.OpenShop`은 A·C 파일(`SoulSfx` 등)도 참조해 이번에는 남겼다(UI로 들어갈 길은 없음, 정리는 후속).
- **적용:** `Tools > SoulShift > Main > Apply In-Game Shop To Main`(Main 재생성 없음). `Validate Main Scene`이 타이틀 SHOP이 남지 않았는지, 상점이 HUD `ShopButton`·`GameFlow`·연출 참조를 가졌는지, 버튼 키보드 이동이 꺼졌는지 검사한다. `Create Main Scene`도 같은 함수로 상점을 둔다.
- **임시로 정한 것:** ESC로 닫기(`closeWithEscape`, 01 §13 'ESC는 이전 화면' 해석, 문서 미정), 패널 크기 320×190.
- **#414(C)와 연결:** 상품 목록·가격·구매·보유 수량은 `ProductList` 안에 채운다. 채우면 `EmptyIcon`·`EmptyLabel`을 숨긴다. 상점이 열렸는지는 `InGameShopController.IsOpen`, 구매 중 정지는 이미 걸려 있다.
- **검증:** Unity 6000.0.82f1 batch, #433 브랜치(develop `bb5bd4d9` 병합) 위. 신규 `InGameShopPlayModeTests` 4개(열기 규칙 조합, 실제 Main에서 HUD 버튼으로 열기·진행 시간과 영혼 잔여 정지·닫으면 재개, Pause 메뉴·히트스톱 중 거부·다른 정지 사유 유지·타이틀 복귀 시 닫힘, 가상 키보드 ESC로 닫고 Pause 메뉴 안 열림) 통과. EditMode 전체 1435/1435, PlayMode 묶음(상점·크레딧·`SoulShift.UI.Tests`·`GameFlowHitStop`·`MainBossArrival`·`BossArrivalSequence`·`SkillSelection`·`HudRunStats`·`BossHealth`) 44/44, `Validate Main Scene` 통과. 640×360 렌더 캡처로 상점이 위·아래 HUD와 겹치지 않는 것, 타이틀 버튼 3개를 확인했다.
- **NOT_RUN:** 실제 마우스로 상점 버튼 클릭(테스트는 `onClick` 호출), 보스 등장 연출·빙의 연출 중 실제 거부(규칙 함수 테스트로 대신), 에디터·빌드 직접 플레이, 전체 PlayMode.
- **리뷰 반영(2026-11-16, parkcy0720·Wanaby4751 P2):** 상점과 Pause 메뉴가 함께 열린 상태에서 ESC 한 번에 두 화면이 모두 닫혔다(`GameFlow.Update`가 Menu를 푼 뒤 상점 `LateUpdate`가 같은 ESC로 Shop까지 풂). `GameFlow.EscapeHandledFrame`(ESC로 메뉴를 열거나 닫은 프레임)을 공개하고 상점은 같은 프레임이면 건너뛰어, ESC 한 번에 맨 위 화면 하나만 닫는다. 또 `allowMenuDuringSelection`을 이름대로 선택 화면 정지(`PauseReason.Selection`)일 때만 적용해, 이 값을 켜도 상점 정지에서는 ESC가 메뉴를 열지 않고 상점을 닫는다. 회귀 테스트 `Main_EscapeWithMenuOverShopClosesOnlyMenu`(가상 ESC: 메뉴+상점 → 메뉴만 닫힘 → 다음 ESC에 상점 닫힘, 허용값 켠 상태에서 상점 ESC → 상점만 닫힘)를 추가했고, 수정 줄을 빼면 이 테스트가 실패하는 것을 확인했다.

## Main 효과음 묶음 배치 (2026-11-16, #326 배치 방침 ②)

- #326(효과음) 리뷰에서 확정한 방침 ②대로 D가 Main에 `SoulSfxRig.prefab`(`SoulSfx`·`SoulSfxBindings`·`SoulAmbientSfx`)을 Scene 최상위 인스턴스로 배치했다. Scene에 `SoulSfx`가 있으면 `SoulSfxBindings`의 자동 생성이 건너뛰므로 Main은 배치본을 쓰고, 자동 생성은 시험·확인용 Scene의 대체 경로로만 남는다. 효과음 컴포넌트는 Start에서 플레이어·보스·지갑을 직접 찾아 Scene에서 연결할 값은 없다. A의 Prefab·코드는 바꾸지 않았다.
- **적용:** `Tools > SoulShift > Main > Apply Soul SFX Rig To Main`(Main 재생성 없음, 이미 있으면 그대로 둠). `Create Main Scene`도 같은 함수로 둔다. `Validate Main Scene`이 Main의 `SoulSfx`가 하나이고 SoulSfxRig.prefab 인스턴스인지, 세 컴포넌트가 있는지 검사한다.
- **검증:** Unity 6000.0.82f1 batch, #439 브랜치 위. 적용 메뉴 2회 실행 후 Main.unity 동일, `Validate Main Scene` 통과. 신규 `MainSoulSfxRigPlayModeTests`(실제 Main 로드 후 `SoulSfx`가 배치본 하나뿐이고 자동 생성 복제본이 없음) 통과. PlayMode 묶음(`SoulSfx`·상점·크레딧·`MainBossArrival`·`GameFlowHitStop`·`SoulShift.UI.Tests`·`HudRunStats`·`BossHealth`) 39/39, EditMode 전체 1435/1435.
- **NOT_RUN:** 실제 청취(배치본과 자동 생성본의 소리가 같은 Prefab이라 차이는 없을 것으로 보지만 확인 안 함), 릴리스 빌드.
- **리뷰 반영(2026-11-16, parkcy0720·Wanaby4751 P2):** 적용 메뉴가 기존 `SoulSfx`를 모두 `DestroyImmediate(gameObject)`로 지워, 다른 컴포넌트·자식이 붙은 일반 오브젝트까지 삭제한 뒤 Main을 저장할 수 있었다. 이제 지우는 것은 이 도구가 관리하는 리그(Scene 최상위의 SoulSfxRig.prefab 바깥쪽 인스턴스 루트)의 중복뿐이고, 그 밖의 위치에 붙은 `SoulSfx`는 지우지 않고 위치를 오류로 알린 뒤 저장 전에 멈춘다. 신규 EditMode `MainSoulSfxRigBuilderTests` 4개(빈 Scene 1개 배치·반복 유지, 관리 리그 중복 정리, 관리 밖 SoulSfx와 자식 보존·오류 중단, 다른 오브젝트 아래 둔 리그는 관리 대상 아님) 통과. 빈 임시 Scene에서만 실행하고 Main에는 실행하지 않았다.

## 빙의할 때마다 현재 HP +5 회복 (2026-11-16, #450, 박서현 결정·시험값)

- **결정:** 플레이해 보니 체력이 너무 약해, 빙의에 성공할 때마다(영혼→육체·육체→육체) **현재 HP를 5 회복**한다. 최대 HP는 바뀌지 않고 회복 후 HP는 최대 HP를 넘지 않는다. 회복량 5는 Inspector(`healPerPossession`) 시험값이다.
- **실제 효과 범위:** 영혼→육체 빙의는 기존 규칙(01 §6)상 HP가 가득 찬 상태로 시작하므로, 체감되는 효과는 육체→육체 직접 빙의(기존 HP 비율 유지)에서 난다. 영혼 빙의 때도 효과를 주려면 시작 HP 규칙(A)을 바꿔야 한다.
- **구현:** D의 `Core/PossessionHeal`이 `PossessionSystem.Possessed`를 구독하고 A의 공개 API `PlayerStateController.Heal`만 호출한다(A 파일 변경 없음, `PossessionHitStop`과 같은 방식). 빙의 직후 히트스톱(0.08초)으로 시간이 멈춘 동안은 `Heal`이 거부되므로 회복량을 들고 있다가 시간이 다시 흐르면 회복한다. 그 사이 영혼으로 돌아가거나 새 판이 시작되면 취소한다. 부활권 복귀는 빙의 이벤트를 거치지 않아 회복하지 않는다.
- **적용:** `Tools > SoulShift > Main > Apply Possession Heal To Main`(Main 재생성 없음, 멱등). `Create Main Scene`도 같은 함수를 쓰고, `Validate Main Scene`이 빙의 히트스톱과 같은 Player 인스턴스에 참조가 연결됐는지 검사한다.
- **유지:** 잡몹 회복 물약 확률은 현재 게임 값 20%(`DropSettings_MobShadowA.asset`, 2026-11-02 #145)를 그대로 둔다. 01 §8·§16의 "10%"(2026-11-10 결정)는 에셋에 반영된 적이 없어 문서와 실제 값이 다르다. 문서 정리는 C 확인이 필요하다.
- **검증:** Unity 6000.0.82f1 batch, #440 브랜치 위. 신규 `PossessionHealPlayModeTests` 2개(실제 Main: 히트스톱이 먼저 시간을 멈춰도 끝난 뒤 HP +5·최대 HP 그대로, 최대 HP 직전에서는 최대까지만, 히트스톱 중 게임 오버 후 새 판에서 대기 회복 취소) 통과. 적용 메뉴 2회 실행 후 Main.unity 동일, `Validate Main Scene` 통과. PlayMode 묶음(`PossessionHeal`·`GameFlowHitStop`·`MainSoulSfxRig`·`InGameShop`·`MainBossArrival`·`SoulShift.UI.Tests`·`SkillSelection`·`HudRunStats`) 42/42, EditMode 전체 1435/1435.
- **NOT_RUN:** 실제 빙의 입력으로 회복되는 화면 확인, 체감 밸런스(직접 플레이 필요, #376·#377과 함께).
- **리뷰 반영(2026-11-16, parkcy0720·Wanaby4751):** 기존 테스트가 빙의 이벤트 구독자만 직접 불러서, 실제 E 빙의 통합 테스트 2개를 더했다. (1) 실제 Main에서 마법사 육체 HP를 30 깎고 오른쪽 1유닛의 시체(기사)에 가상 키보드 E로 빙의 → 빙의 연출·히트스톱 → 스킬 선택 창이 열리면 카드를 골라 닫은 뒤 HP가 "직접 전환 시작 HP(이전 HP 비율 유지) + 5"와 같고 0.3초 뒤에도 그대로인지(한 번만 회복). (2) 영혼 상태에서 만피로 E 빙의하면 HP가 최대이고 대기 회복이 남지 않는지. 두 테스트 모두 통과했다.

### #374 B 수치 현황과 조정 제안 (2026-11-16, 임시)

- **범위:** 적·보스·보스 패턴·환경 공격 수치를 `develop 4d8377fd`의 에셋·프리팹·코드에서 읽어 현황표와 이론 분석을 만들고 조정 후보를 적었다. **값은 바꾸지 않았다**(제안만). 전체 표와 계산식·파일:줄은 [BALANCE_BASELINE_B.md](BALANCE_BASELINE_B.md)에 있다. 모든 제안은 **임시값이며 팀 플레이테스트(#377)에서 확정**한다.
- **현황 요약:** 일반 적 HP 70~150·접촉/투사체 DPS 7.5~10·이속 1.5~3.9, 잡몹 HP 30·DPS 2. 보스 HP 900/1500/3000, 접촉 DPS 13.3/29.2/60. 새 패턴은 Mid1 3·Mid2 4·Final 4개가 프리팹에 배치돼 있고 사슬 가두기(ChainFence)는 어느 프리팹에도 없다.
- **분석 요약(이론, 스킬 제외·전부 직격 가정, 실측 아님):** 기본 공격만으로 처치하면 Mid1 90~94초, Mid2 150~156초(120초 제한 초과), Final 300~312초다. 보스전 동안 직격률이 Mid1 25%, Mid2 약 7~11%, Final 약 2~8% 이하여야 육체 HP 150으로 버틴다. Final은 접촉 60/초·돌진 90·연속 돌진 3×60 등 단일 직격이 크다.
- **제안(임시값 후보):** ① Mid2 HP 1500→1100 ② Final HP 3000→2000 ③ Final 공격력 60→45 ④ Final 연속 돌진 배율 1.0→0.6 ⑤ Mid1 사슬 회전 재피격 간격 0.5→0.75. 겹치는 효과가 있어 하나씩 측정한다. 근거와 측정 항목은 BALANCE_BASELINE_B.md §6.
- **불일치와 팀 결정 필요:** 환경 공격 개수 결정문(발동당 4/5줄/3갈래)과 코드(주기당 1개)가 다르다. 처치 시간 60~90초는 시험 기준뿐이고 받는 피해·난이도 목표는 문서에 기준이 없다. 질문 목록은 BALANCE_BASELINE_B.md §8.
- **플레이테스트 측정:** 육체 4종 × 3회 처치 시간, 스킬 수·레벨, 보스전 중 받은 총 피해, 패턴별 피격 횟수, 사망 패턴, 중간 보스 120초 만료 여부(§7).
- **NOT_RUN:** Unity 실행·Play 모드·테스트는 하지 않았다(문서 작업). 위 숫자는 모두 이론 값이다.

## 기존 12종 스킬 효과음 교체 (2026-11-16, #371, AD-A03, 담당자 청취 확인 · 팀 청취 대기)

- **방법:** 기존 12종 스킬의 발동·명중음 24개 WAV를 읽어 ① 200Hz 이하에 몰린 에너지 비율 ② A특성 가중 레벨(작은 스피커에서의 들림 대용) ③ 1/3옥타브 대역 스펙트럼 상관(비슷한 소리 판별)을 계산했다. 사람이 듣고 한 판단이 아니라 **수치 선별**이며, 실제로 구분되는지는 팀 청취로 확인해야 한다.
- **고른 이유:** 골렘 3종(대지의 맥동·진동 강하·거석 투척)은 에너지의 60~77%가 200Hz 이하(기본음 91·112·140Hz)이고 A특성 레벨이 -32~-36 dB로 가장 낮아 노트북 스피커에서 잘 안 들릴 가능성이 컸다. 떠도는 불씨·그림자 추격·죽음의 표식은 스펙트럼 상관이 0.98~0.99라 서로 비슷했다(불씨와 검기 파동도 0.97).
- **바꾼 음원(12개 WAV, ID는 그대로):**

| 스킬 | 이전 → 이후 | 수치 변화 (발동 / 명중) |
| --- | --- | --- |
| 대지의 맥동 | stone 91Hz → stone 300Hz(2단), 명중 560Hz | 200Hz 이하 77/61% → 1.5/1.6%, A레벨 -33.6/-34.1 → -30.8/-29.0 dB |
| 진동 강하 | stone 112Hz → dark 380Hz | 72/71% → 2.7/3.1%, -36.2/-33.8 → -28.3/-29.4 dB |
| 거석 투척 | stone 140Hz → stone 460Hz(2단), 명중 860Hz | 70/64% → 1.6/1.0%, -32.4/-33.3 → -29.7/-29.0 dB |
| 그림자 추격 | air 246Hz → leaf 200Hz(3단) | 불씨·표식과의 상관 0.99 → 0.94 이하, A레벨 -25.5/-27.4 → -28.4/-29.4 dB(**조금 작아짐**) |
| 죽음의 표식 | dark 234Hz → pluck 800Hz(2단) | 상관 0.99 → 0.83 이하, A레벨 -28.5/-30.4 → -23.9/-26.1 dB |
| 낙검의 비 (명중만) | metal 235Hz → 800Hz | A레벨 -33.0 → -27.5 dB |
| 사방 비수 (명중만) | metal 470Hz → 500Hz | A레벨 -32.6 → -29.8 dB |

- **결과 요약:** 24개 중 가장 작은 A레벨이 -36.2 → -31.7 dB(유령 검진 명중, 바꾸지 않음)다. 서로 가장 닮은 쌍의 상관은 발동음 0.992 → 0.969(검기 파동~떠도는 불씨, 바꾸지 않음), 명중음 0.982 → 0.976(대지의 맥동~떠도는 불씨)이다. 골렘 3종은 들림은 좋아졌지만 다른 소리와의 상관이 0.95~0.98로 여전히 높다. 구분 문제는 그림자 추격·죽음의 표식 쪽만 크게 줄었다.
- **바꾸지 않은 것:** 길이(발동 0.7초·명중 0.42초), 연결 ID, 코드·씬·음량·동시 재생 제한(D 소관), 나머지 스킬 6종, 신규 8종 음원(#284).
- **재생성:** `Tools/Audio/build_sfx.py`의 `SKILL_CLARITY`·`SKILL_IMPACT_PITCH`. 같은 시드라 다른 95개 음원은 그대로이며(전체 재빌드 뒤 바뀐 WAV 12개뿐), `sfx_manifest`의 `timbre_revision`이 `skill-clarity-v4`로 표시된다. 이전 소리로 되돌리려면 두 딕셔너리를 지우고 다시 빌드한다. NumPy가 필요하다.
- **청취:** 2026-11-16 C 정원엽이 이전/교체 12개를 비교해 들었고 교체한 소리 모두 마음에 든다고 확인했다(구분·들림·거슬림 모두 문제 없음으로 판단). 어떤 스피커·헤드폰으로 들었는지는 기록하지 않았다.
- **NOT_RUN:** 다른 팀원의 청취, Main에서 15분 믹스, 스피커·헤드폰 비교. 위 수치는 들림을 보장하지 않는다. 팀 청취에서 골렘 소리가 작다고 들리면 `SKILL_CLARITY` 피치를 더 올리거나 음량을 D와 조정한다.

## 스킬·드롭 수치 조정 (2026-11-16, #375, AD-G01, 임시값 · 팀 플레이테스트 대기)

- **방법:** 플레이어 스킬 20종의 Lv1·5·10 데이터를 읽고, 모든 타격이 한 대상에 맞는다고 가정한 `피해×발수÷주기`(비교용, 실제 DPS 아님)로 이상치만 골랐다. 플레이 측정은 하지 않았다.
- **바꾼 값(1건):** 사방 비수 `interval` **3.125 → 5**(Lv1~10 전부). 피해·개수·관통·사거리 유지, 적 `enemyLevels` 유지. 이유: 같은 계산으로 Lv1 30.7·Lv10 98.3이라 검기 파동(6.4→30.7)·낙검의 비(11.2→35.8)·유령 검진(16→25.6)의 2~3배였다. 조정 후 Lv1 19.2·Lv10 61.4. 적용 근거와 되돌리는 방법은 01 §9.2 #375 항목.
- **바꾸지 않은 것:** 진동 강하(Lv1 4→Lv10 6.4로 가장 낮지만 기절 1→2초가 값이다)와 나머지 공격·보조 스킬은 비교 계산만으로 고칠 근거가 없어 그대로 둔다. 잡몹 드롭(코인 1 확정·물약 HP 5, 확률은 01 §16 10%이나 `DropSettings_MobShadowA.asset` 실제값은 20%로 문서와 다르다 — #451에서 확인)은 #450(PR #451, 2026-11-16 병합, 빙의 성공마다 현재 HP +5)이 이미 반영된 상태에서 물약과 빙의 회복을 합친 회복 총량을 플레이로 보기 전이라 건드리지 않았다.
- **팀 플레이테스트에 가져갈 것:** 사방 비수가 실제로 같은 계열보다 강한지(비수가 퍼지므로 한 대상 명중 수), 조정 후 너무 약하지 않은지, 물약(문서 10%·실제 에셋 20%, HP 5)이 #450(#451 병합분)의 빙의 시 HP +5와 합쳐서도 적당한지.
- **파일:** `Skill_Assassin_FanDaggers.asset`, `ApprovedSkillGrowthProfiles.json`(승인 프로필), `UITest_Skill_Assassin_FourWayDaggers.asset`(선택창 시험 설명 글), 01 §9.2, 03.
- **검증:** Unity 6000.0.82f1 batch EditMode, 프로젝트 임시 복사본(열려 있는 에디터와 분리). `SkillGrowthTests`(에셋과 승인 프로필 일치 등 159)·`FanDaggersSkillTests`(22)·`SkillVisualEffectTests`(32) 합계 203/203 통과.
- **NOT_RUN:** 직접 플레이·청취, 팀 플레이테스트, 보스 처치 시간 재측정(#377).

### 신규 8종 점검 (2026-11-16, #375, 수치 변경 없음)

- **방법:** `Skill_*.asset`의 Lv1·5·10 값을 읽고 `지속÷주기`(발동 중인 시간 비율)와 그 평균 효과를 계산했다. 비교용 계산이며 실제 효과가 아니다. 신규 8종은 모두 01 §16(2026-11-10)에서 확정한 값과 에셋이 일치했다.
- **결과: 에셋 수치는 바꾸지 않았다.** 신규 8종은 피해 스킬처럼 `피해×발수÷주기`로 줄 세울 수 없고(버프·방어·이동·회복·제어), 같은 축에서 튀는 값이 없다. 확정 수치를 플레이 근거 없이 바꾸면 팀이 확정한 값을 근거 없이 바꾸는 일이 되므로 플레이테스트에서 확인할 항목만 남긴다.

| 스킬 | 발동 중 비율 Lv1 → Lv10 | 평균 효과 Lv1 → Lv10 (비교용) |
| --- | --- | --- |
| 불굴의 의지 | 상시(피격마다) | 받는 피해 기대 감소 5% → 20% |
| 전장의 포효 | 25% → 33.3% (5/20 → 5/15) | 평균 공격력 +2.5% → +10% |
| 정신 지배 | 25% (5/20 고정) | 발동 중 화면 안 잡몹 10% → 100% 아군화 |
| 회복 장막 | 26.7% → 50% (4/15 → 6/12) | 평균 회복 0.53 → 2.0 HP/초, 1회 8 → 24 HP |
| 망자의 발걸음 | 15% → 20% (3/20 → 3/15) | 발동 중 맵 전체 추적·새 공격 정지 |
| 그림자 질주 | 20% (3/15 고정) | 발동 중 이동 +30% → +60%, 적 통과 |
| 가시 갑주 | 33.3% (5/15 고정) | 평균 피해 감소 6.7% → 13.3%, 발동 중 반사 30% → 100% |
| 거석 폭주 | 10% (3/30 고정) | 한 대상 접촉 시 발동 중 최대 20 → 60/초(접촉 10 → 30, 간격 0.5초), 30초당 60 → 180 |

- **플레이테스트에서 볼 것(우선순위 순):**
  1. 회복 장막 Lv10의 평균 2 HP/초가 잡몹 물약(HP 5, 확률 문서 10%·실제 에셋 20%)과 #450(PR #451 병합분, 빙의 시 HP +5, 육체→육체 빙의에서 체감)에 더해져 너무 안전하지 않은지. 이 계산에서 가장 두드러진 값이다.
  2. 거석 폭주는 발동 비율 10%라 낮아 보이지만 이동 ×1.5~3과 접촉 피해의 체감을 봐야 한다. 같은 적 재피해 간격 0.5초는 01 §16에 명시된 확정값이고, 이 중 미확정인 것은 밀쳐내기 거리(현재 시험값 1유닛, 에셋 `knockback_distance`)뿐이다.
  3. 정신 지배 Lv10 100%가 화면 안 잡몹 전체인 만큼 한 판에서 잡몹 처치·드롭 수가 크게 늘어나지 않는지.
  4. 방어 계열(불굴 20%, 가시 갑주 13.3%, 회복 장막)이 한 판에 겹쳐 쌓일 때의 생존력. 한 육체의 후보는 3종이라 같은 육체 안에서는 겹침이 제한적이다.
- **NOT_RUN:** 직접 플레이, 팀 플레이테스트, 육체 HP 대비 회복량 확인(육체 최대 HP는 이 점검에서 읽지 않았다), 전체 테스트. 문서만 바꿨으므로 Unity 테스트는 실행하지 않았다.

## 빙의 스택 HUD (2026-11-16, #425, AD-PS03)

- **표시:** 좌상단 프로필의 스택 4칸(기사·마법사·암살자·골렘, #433에서 만든 `Stack_0~3`)에 `현재/50`을 쓰고, 상한에 도달하면 `MAX`(노란 강조 색)로 바꾼다(AD-Q20 결정). 집계가 없으면(`PossessionStacks`가 없는 Scene) 예전처럼 '-'다. 상한 값은 `PossessionStacks.MaxStacks`(Inspector)를 따른다.
- **연결:** `HUDController`가 플레이어의 `PossessionStacks`(#424, `PossessionSystem`이 실행 중에 붙임)를 찾아 `StackChanged`·`Reset`을 구독한다. HUD가 먼저 켜져 아직 없으면 Update에서 다시 찾는다. 칸 순서는 Inspector `possessionStackBodyIds`(knight·mage·assassin·golem), 값은 `GetStacks(id)`로 읽는다. 표시 형식은 `HUDController.FormatPossessionStack`(정적) 한 곳이다. **Main·HUD.prefab은 바뀌지 않는다**(칸 글자는 #433에서 이미 가로 넘침 허용).
- **임시로 정한 것:** MAX 강조 색(1, 0.84, 0.32).
- **검증:** Unity 6000.0.82f1 batch, develop `6bd06d0a` 기준. 신규 `PossessionStackHudPlayModeTests` 2개(표시 형식 0/50·12/50·49/50·MAX·음수·상한 0, 실제 Main에서 기록·알림 순서대로 칸별 증가·50에서 MAX와 강조 색·50 이후 집계 멈춤·게임 오버 후 재시작 시 0/50과 원래 색) 통과. PlayMode 묶음(`PossessionStackHud`·`SoulShift.UI.Tests`·`HudRunStats`·`BossHealth`·`SkillSelection`·`InGameShop`·`PossessionHeal`·`MainBossArrival`) 50/50, EditMode 전체 1474/1474, `Validate Main Scene` 통과. 640×360 캡처로 두 자리 값(49/50·12/50)과 MAX가 칸 안에 들어가는 것을 확인했다(기사 칸은 아이콘과 숫자 사이가 약 1px로 빠듯).
- **NOT_RUN:** 실제 E 빙의 반복으로 오르는 화면(스택 기록·알림은 `PossessionSystem`과 같은 순서로 호출), 에디터·빌드 플레이.

## 마법사 제외 육체 기본 공격 사거리 증가 (2026-11-16, 사용자 결정, 임시값 · 팀 플레이테스트 대기)

- **바꾼 값:** `Body_Warrior.attackRange` 1.5 → **2.5**, `Body_Assassin.attackRange` 1.5 → **2.5**, `Body_Golem.attackRange` 2 → **3.3**(약 +67%). `Body_Mage`(5)는 그대로. 피해·공속·공격 각도·판정 방식은 바꾸지 않았다. 되돌리려면 위 세 에셋의 `attackRange`를 이전 값으로 돌린다.
- **이유:** 마법사(5) 외 육체는 사거리가 짧아 접근해야만 공격할 수 있었다. 기사 휘두르기 이펙트 아트(지름 3~4유닛)와 사거리 1.5가 맞지 않는다는 기존 확인 필요 항목도 함께 완화된다. 수치는 사용자가 세 후보 중 +67%를 골랐으며 기획서에 근거 수치가 없는 임시값이다.
- **팀 플레이테스트에서 볼 것:** 근접 육체가 너무 안전하게 싸우지 않는지(특히 기사·암살자와 일반 적 사거리 1~1.25), 골렘 360° 원형이 3.3이 되어 한 번에 맞는 적 수가 지나치게 늘지 않는지, 기사 휘두르기 이펙트가 새 사거리와 어긋나지 않는지.
- **검증:** Unity 6000.0.82f1 batch, 프로젝트와 분리한 작업 사본. EditMode 전체 1527/1527, PlayMode(CombatIntegration·Player·육체별 스킬·SkillsIntegration·EnemiesIntegration) 통과. 사거리 1.5를 가정하던 `AssassinShurikenPlayModeTests.Range_AndCooldown_AreKept`의 사거리 밖 적 위치를 2.2→3.2로 고쳤다.
- **NOT_RUN:** 직접 플레이, 이펙트 크기와 사거리 일치 육안 확인, 팀 플레이테스트.
- **리뷰 반영(2026-11-17):**
  - `Docs/Checks`의 육체별 점검이 새 값을 단정하도록 고쳤다: 기사 `AttackRange`가 1.5가 아니라 2.5(항상 실패하던 줄), 암살자 2.5·골렘 3.3은 전에는 `> 0`만 봤다.
  - `AssassinShurikenPlayModeTests.Range_AndCooldown_AreKept`에 사거리 끝 안쪽(2.4) 경계 케이스를 추가했다. 사거리 밖 3.2와의 사이(판정 거리 = 사거리 + 적 반경)가 이제 양쪽으로 확인된다.
  - 옛 사거리 1.5가 남은 문서(`01_GAME_SPEC` 표창 문단, FR-C04, 이 문서의 암살자 찌르기·기사 사거리 확인 필요·골렘 원형·표창 표)에 2026-11-16 변경을 덧붙였다. 당시 기록은 이력이라 값은 그대로 두었다.
  - 판정은 `OverlapCircle`이라 실제 닿는 거리는 사거리 + 적 콜라이더 반경(기사·암살자 약 2.9, 골렘 약 3.7)이다. 기사 휘두르기 이펙트(약 1.5~2)보다 커서 이펙트 밖 적도 맞을 수 있으므로 육안 확인은 계속 필요하다(NOT_RUN).
  - 알려진 한계: `EnemyPrefabBuilder`가 새 `Enemy_*` 정의를 만들 때 `Body_*`의 `attackRange`를 복사한다. 지금은 기존 적 정의가 있어 번지지 않지만, `Enemy_*` 에셋을 지우고 다시 만들면 새 사거리가 적에게 들어간다(이 PR에서는 바꾸지 않음).
  - 검증: Unity 6000.0.82f1 batch, develop `ab7ed67b` 병합 위. `AssassinShurikenPlayModeTests` 15/15 통과. NOT_RUN: `Docs/Checks` 점검 실행(프로젝트 밖 스크립트), 이 병합 위 EditMode·PlayMode 전체, 육안 확인.

## Main에 상점 메테오 실행기 배치 (2026-11-16, #417 후속, D)

- #449(B, 메테오 실행기)는 Scene 배치를 D에 맡겼다(TEAM_ROLES §5). Main 최상위 `ShopEffects` 오브젝트에 `ShopMeteorEffect`와 `ShopEffectRunResetBinding`(새 판에 운석·폭발 표시 정리)을 두고, `viewCamera`에 Main 카메라를 연결했다. 정리 연결은 실행기가 켜질 때 자동으로도 붙지만, Scene에 미리 두어 검사할 수 있게 했다. 메테오 수치는 실행기 기본값(01 §18.1 시험값) 그대로다.
- **적용:** `Tools > SoulShift > Main > Apply Shop Meteor To Main`(Main 재생성 없음). `Create Main Scene`도 같은 함수를 쓴다. 이미 있으면 그 오브젝트를 다시 쓰고, 실행기가 여러 개면 저장하지 않고 멈춘다. `Validate Main Scene`은 실행기가 1개인지, 정리 연결이 있는지, `viewCamera`가 Main 카메라인지 검사한다.
- **상점 구매 연결:** 구매·숫자키 슬롯(#414, PR #453)은 병합됐고, 메테오 상품의 사용 효과 등록은 B의 PR #467(`ShopSlotWiring`)이 맡는다. `ShopSlotWiring`은 Scene에 있는 실행기를 먼저 찾으므로 이 배치본을 쓴다. #467 병합 전까지 Main에서 메테오는 개발 메뉴(`Tools/SoulShift/Dev/Shop/Cast Meteor (Play Mode)`)로만 시전된다.
- Main.unity에는 #454가 추가한 `PlayerAutoAttackController` 필드 2개(`applyPossessionStackMultiplier: 1`, `shurikenStackPolicy: 0`, 둘 다 코드 기본값)가 Unity 재직렬화로 함께 저장됐다. 값은 바뀌지 않았다.
- **검증:** Unity 6000.0.82f1 batch, develop `6bd06d0a` 위. 적용 메뉴 2회 실행 후 Main.unity 동일(줄끝 제외), `Validate Main Scene` 통과. 신규 `MainShopMeteorPlayModeTests`(실제 Main에서 시전 → 떨어지는 중 게임 오버 → 재시작하면 진행 중 시전과 운석 오브젝트가 모두 사라짐) 통과. EditMode 전체 1474/1474, PlayMode 전체 1142/1143. 실패 1개(`BossBasicAttackPlayModeTests.Attack_…("Boss_Mid1",2)`)는 같은 클래스만 다시 돌리면 develop과 이 브랜치 모두 통과해서, 실행 순서에 따라 결과가 흔들리는 기존 테스트로 본다.
- **NOT_RUN:** 화면에서 운석·폭발 모양 확인, 실제 상점 구매 경로(#453 병합 후).

## 보스 상자 일회용 환경 공격 선택창 (2026-11-16, #461, AD-CH03·AD-CH04)

- **범위(D, TEAM_ROLES §7 "일회용 선택창·재개방"):** 상자를 열면 뜨는 선택창 화면만 만든다. 화로 불꽃·감시 광선·영혼 균열 3장(순서 = #456 `EnvironmentAttackKind`), 카드마다 32px 아이콘(#433 `SoulUI_ItemIcon_*_Large_v1`)·이름·"1회 사용"·설명(01 §12·§18.2를 줄인 시험 문구).
- **동작:** `ChestSelectionController.Open(onChoose, onDeferred)`. PLAY에서만 열리고 `PauseReason.Selection`으로 멈춘다(닫을 때 자기 정지만 해제, 선택 화면 정지라 HUD도 숨는다 #442). 카드를 고르고 '선택'을 누르면 `onChoose(번호)` 결과를 따른다: `Granted`면 닫고 진행, `SlotsFull`(새 종류를 받을 슬롯 없음)·`KindFull`(종류당 5개)이면 창 안 안내만 바꾸고 열어 둔다(같은 종류를 가진 카드로는 받을 수 있어서). '닫기'·Esc는 `onDeferred`를 한 번 부르고 닫는다(상자가 남아 다시 E로 열 수 있음, 01 §18.2 "선택창은 닫고 다시 열 수 있다"). 받는 쪽 콜백이 예외를 던지면 미룬 것으로 닫아 게임이 멈춘 채 남지 않게 한다. 결과·타이틀·새 판에서는 화면만 닫는다.
- **키보드:** 좌우(방향키·A/D) 이동, Enter·Space 선택, Esc 닫기. 열린 직후 0.3초 입력 무시(상자를 연 E가 넘어오지 않게), Pause 메뉴가 위에 있으면 키는 메뉴가 쓴다. 스킬 선택창과 같은 규칙(`SkillSelectionRules.MoveInRow`)이다.
- **생성:** `Tools > SoulShift > UI > Create Chest Selection Panel Prefab` → `Prefabs/UI/ChestSelectionPanel.prefab`(스킬 선택창과 같은 판·카드·버튼 그림, 400×284, 정렬 90). **Main에는 아직 두지 않았다.**
- **연결(병합 후 별도):** #448 `BossChest.SelectionRequested` → `Open`, 받음 → `chest.CompleteSelection()`, 닫기 → `chest.DeferSelection()`. 받기 판단은 #456 `EnvironmentAttackHoldings.TryAdd`·#453 슬롯 `TryGrant` 결과로 `ChestChoiceOutcome`을 돌려준다. Main 배치도 그때 한다.
- **임시로 정한 것:** 카드 설명·안내 문구, 입력 무시 0.3초(스킬 선택창과 같음), 판 크기.
- **검증:** Unity 6000.0.82f1 batch, develop `2e6588a3` 기준. 신규 `ChestSelectionPlayModeTests` 7개(3종 순서·아이콘·정지, 받음 후 닫힘·미룸 없음, 슬롯 없음·종류 한도 안내 후 다른 카드로 받음, 닫기 미룸 1회·재개방 시 선택 초기화, 키보드 입력 무시·이동·선택·Esc 미룸·같은 Esc로 메뉴 안 열림, PLAY 밖 거부·메뉴 위 키 무시, 받는 쪽 오류 시 미룸으로 닫힘) 통과. PlayMode 묶음(`ChestSelection`·`SkillSelection`·`SoulShift.UI.Tests`·`GameFlowHitStop`·`CreditsView`) 52/52, EditMode 전체 1445/1445. Main 위에 띄운 640×360 캡처로 카드 3장·안내·키 안내가 판 안에 들어가고 HUD가 숨는 것을 확인했다.
- **NOT_RUN:** 실제 상자 E 개봉으로 열리는 흐름(#448 병합 후), 마우스 직접 클릭, 에디터·빌드 플레이.
- **리뷰 반영(2026-11-17, A·B 리뷰):**
  - 열린 채 컨트롤러가 꺼지면 닫기와 같이 자기 정지를 놓고 미룸을 한 번 알린다. 전에는 `Selection` 정지가 남아 영구 정지되고 상자가 잠긴 채 남았다.
  - 상자 창과 스킬 선택창이 같은 `PauseReason.Selection`을 쓰므로 `GameFlow.Hold(reason, holder)`·`Release(reason, holder)`를 추가했다. 마지막 보유자가 놓을 때만 사유를 푼다. `Hold` 전에 `Pause(reason)`로 걸린 정지(디버그 패널 등)는 `Release`로 풀리지 않는다(기존 규칙 유지). PAUSE를 벗어나면 보유자도 지운다. `SkillSelectionController`도 같은 방식으로 바꿨다.
  - 선택 중 메뉴 허용(`allowMenuDuringSelection`)일 때 Esc 한 번에 메뉴와 상자 창이 함께 닫히지 않게 `GameFlow.EscapeHandledFrame`을 확인한다.
  - 다른 카드를 고르면 '가득 참' 안내를 기본 안내로 되돌린다.
  - 상자 연결 코드(`BossChest.SelectionRequested` → `Open`, `Open`이 false면 `DeferSelection`)는 B가 #448·#463 병합 뒤 맡는다(B 리뷰 코멘트).
  - 검증: Unity 6000.0.82f1 batch, develop `5d58d7aa` 병합 위. `ChestSelectionPlayModeTests` 12개(신규 5개: 열린 채 비활성화, 다른 보유자가 있을 때 정지 유지, Hold 전 정지 보존·상태 전환 후 정리, 안내 되돌리기, 메뉴 Esc 한 번에 화면 하나)를 포함한 관련 PlayMode 119/119, EditMode 전체 1532/1532. NOT_RUN: 실제 상자 연결, 에디터 플레이.
- **3차 리뷰 반영(2026-11-17):**
  - `ChestSelectionPanel.prefab` 루트 Canvas의 정렬 덮어쓰기가 0으로 저장돼 있었다(루트 Canvas는 이 값을 무시해서). 생성 메뉴가 임시 부모 Canvas 아래에서 만들도록 고쳐 `overrideSorting: 1`·정렬 90으로 저장되는 것을 batch 생성으로 확인했고, Prefab은 그 한 줄만 고쳤다(다시 만들면 내부 ID가 모두 바뀌므로).
  - 상자 창과 스킬 선택창이 겹쳐 열리면 `GameFlow.IsLatestHolder`로 가장 나중에 연 창 하나만 키를 받는다(보유자는 건 순서대로 저장).
  - `panel`·`gameFlow` 연결이 없으면 `Open`이 경고를 남긴다.
  - 결과·타이틀로 나갈 때 미룸을 알리지 않는 것은 그대로다. 그때 상자는 새 판 시작 시 B의 `ClearChests`가 지운다. `Resume(reason)`이 보유자를 모두 지우는 것은 의도한 동작이다(디버그 패널 Selection Resume은 강제 해제).
  - 검증: 관련 PlayMode 70/70(신규 2개: Prefab 정렬, 맨 위 창만 키 입력·범위 밖 선택 무시), EditMode 전체 1532/1532.
- **4차 리뷰 반영(2026-11-17, A 리뷰, #463 병합 뒤 후속 PR):**
  - 맨 위 창이 Enter·Esc로 닫히며 보유자에서 빠지면 같은 프레임에 아래 창이 최신 보유자가 되어 같은 키를 다시 받았다(상자 창 위 스킬 선택창을 Esc로 취소하면 상자 창까지 닫힘). `GameFlow.TryClaimSelectionInput()`을 추가해, 선택 화면이 키를 읽기 전에 이번 입력 갱신의 키를 가져가고 이미 다른 선택 화면이 가져갔으면 건너뛴다. 키 한 번에 선택 화면 하나만 반응한다. 기준은 프레임 번호가 아니라 `InputState.updateCount`다(`wasPressedThisFrame`과 같은 기준, 한 프레임에 입력 갱신을 여러 번 하는 시험에서도 맞음).
  - 시험 `EscapeOnSkillScreenAboveChestScreenClosesOnlyTheSkillScreen`: 실제 `ChestSelectionController`와 `SkillSelectionController`를 겹쳐 열고 Esc 한 번에 스킬 선택창만 닫히고 상자 창·`Selection` 정지가 남는지 본다. 두 창의 LateUpdate 순서가 정해져 있지 않아 두 순서를 모두 돌린다. 수정 전 코드에서는 스킬 창이 먼저 읽는 순서가 실패했다.

## 하단 빠른 구매 상점 (2026-11-17, #488, PR #489)

- **범위(D):** 기존 인게임 상점(#413)·상품 데이터와 구매(#414)를 그대로 쓰고, 화면만 하단 아이템창 위 빠른 구매로 바꿨다. 아이템창·`구매 ▴` 핸들에 마우스를 올리거나 클릭하면 상품 7종 줄과 상세 카드가 펼쳐지고, `구매` 버튼에서만 `ShopInventory.TryPurchase`를 부른다. 별도 상점 페이지·전체 화면 덮개는 없앴다. 상품 효과 코드(#415~#420)와 `ShopInventory`·`ShopSlotInput`·`ShopItemSlotsHud`는 바꾸지 않았다.
- **동작:** 아이템창·상품 줄·상세 카드를 한 호버 영역으로 보고, 모두 벗어나면 0.22초 뒤 닫는다(실제 시간). 펼침 0.12초. ESC·×로 닫는다. 정지는 기존 `PauseReason.Shop`, 보스 등장·빙의 연출·히트스톱·선택·메뉴 중에는 열지 않고, 메뉴가 겹치면 결제도 막는다. 안내는 `CheckPurchaseLimits` 뒤 코인 순서(코인 부족·최대 보유·슬롯 가득·구매 한도·지갑 없음).
- **생성:** `Tools > SoulShift > Main > Apply Quick Buy Shop To Main`. 기존 `Apply In-Game Shop To Main`·`Apply Shop Inventory To Main`도 빠른 구매 참조를 다시 연결한다.
- **임시로 정한 것:** 닫힘 지연 0.22초·펼침 0.12초(Inspector `exitDelay`·`openDuration`), 상품 설명·안내 문구.
- **리뷰 반영(2026-11-17, A 리뷰):** 닫힐 때 Exit를 받지 못한 영역 기록이 남아 다시 연 뒤 자동 닫힘이 막히던 문제는, 닫힌 상태에서 새로 열 때 이전 기록을 비우는 방식으로 고쳤다(닫는 순간 비우면 숨은 카드 아래 핸들로 넘어가는 Enter 차단이 풀려 바로 다시 열린다). 구매 한도 문구는 상품의 `MaxPurchasesPerRun`을 따른다. `targetGraphic` null 검사, 추가됐던 UTF-8 BOM 제거, Docs의 작업 계획 메모 삭제.
- **검증:** Unity 6000.0.82f1 batch(-nographics), develop `5d58d7aa` 위. 리뷰 반영 후 EditMode 전체 1533/1533, PlayMode 전체 1197/1197(신규 `StaleHoverFromPreviousOpen_DoesNotBlockAutoCloseAfterReopen` 포함).
- **2차 리뷰 반영(2026-11-17):** 지금 열 수 없으면(메뉴 정지, 보스·빙의 연출) 영역 기록을 비우지 않는다. 마우스로 연 하단 상점은 버튼을 미리 선택하지 않아 열린 직후 Space·Enter로 닫히지 않는다. 호버만으로 `PauseReason.Shop` 정지가 걸리는 것은 #488 범위(기존 Shop 정지 유지)대로이며, 실제 마우스 플레이에서 체감 확인이 필요하다. 상점 관련 PlayMode 23/23(신규 2개).
- **3차 리뷰 반영(2026-11-17, A 리뷰, #489 병합 뒤 후속 PR):**
  - 카드 위에 포인터를 둔 채 ESC·×로 닫으면 숨은 상품 줄·카드에서 Exit가 오지 않아 영역 기록이 남고, 핸들로 옮겨도 다시 열리지 않았다. 닫힐 때 숨은 영역(상품 줄·카드) 기록을 지우고, 그 뒤에는 포인터가 실제로 움직이거나(2픽셀 이상) 영역을 한 번 벗어나야 호버 막음을 푼다. 숨은 카드 아래 핸들로 포인터가 넘어가는 순간의 재열림 방지(`ClosedShop_DoesNotReopenWhenPointerHandsOffToHandle`)는 그대로다. 포인터를 움직였을 때 아직 아이템창·핸들 위라면 바로 다시 연다.
  - #488 "아이템창에 마우스를 올리거나 클릭하면 펼침"에 맞춰 하단 아이템 6칸 영역 클릭으로도 연다(핸들 클릭처럼 호버 막음과 상관없음).
  - 최대 체력 증가 상품의 플레이어 반영(#480)은 이 PR보다 먼저 병합돼 코인 차감과 최대 HP 반영이 함께 일어난다.
  - 시험: `ClosedOverCard_ReopensOverHandleOnlyAfterPointerMoves`(가상 마우스), `ItemAreaClick_OpensEvenWhileHoverIsBlocked`. 빠른 구매 PlayMode 15/15.
- **NOT_RUN:** 실제 마우스로 호버·이탈·구매, 에디터·빌드 플레이.

## Main에 보스 상자 생성기·상자 선택창 배치 (2026-11-17, #461 남은 완료 조건)

- **범위(D, TEAM_ROLES §5 기능 Prefab Main 배치):** B의 `BossChestSpawner`(#421, PR #448)를 Main의 `BossDirector` 오브젝트에 두고 `director`·`settings`(`Data/Bosses/Resources/BossChestSettings.asset`)를 연결했다. 그동안은 실행 중 자동 생성에만 기대고 있었다. 상자 선택창(`ChestSelectionPanel.prefab`, #461·PR #463)을 Main Canvas에 Prefab 인스턴스로 두고 `gameFlow`를 연결했다(스킬 선택창 바로 뒤, 그리는 순서는 두 Prefab의 정렬 90).
- **B 파일 변경 없음:** 자동 생성(`EnsureForScene`)은 같은 director를 가리키는 생성기가 있으면 새로 만들지 않는다.
- **연결은 B:** 상자를 열면 선택창이 뜨게 하는 연결(`BossChest.SelectionRequested` → `ChestSelectionController.Open`, `Open`이 false면 `DeferSelection`, 받음은 `CompleteSelection`, 환경 공격 지급 결과 → `ChestChoiceOutcome`)은 #463 리뷰 합의대로 B 연결 PR이 맡는다. 연결 전까지 선택창은 숨어 있고, 상자에 구독자가 없으므로 상자는 선택 잠금 없이 드롭만 낸다(B `BossChestRules.ShouldLockSelection`).
- **적용:** `Tools > SoulShift > Main > Apply Boss Chest To Main`(Main 재생성 없음, 엉뚱한 곳에 있거나 여러 개면 저장하지 않고 멈춤). `Create Main Scene`도 같은 배치를 한다. `Validate Main Scene`은 생성기·선택창이 하나씩 있고 Main의 `BossDirector`·`GameFlow`를 가리키는지 검사한다.
- **검증:** Unity 6000.0.82f1 batch, develop `ab7ed67b` 기준. 적용 메뉴 2회 실행 후 Main.unity 동일, `Validate Main Scene` 통과. 신규 `MainBossChestPlayModeTests`(생성기 1개·자동 생성 중복 없음, 선택창 1개, Main GameFlow로 열면 PAUSE·닫으면 미룸 1회·PLAY) 포함 PlayMode `Main|BossChest|ChestSelection|SkillSelection|QuickBuy|InGameShop` 103/103, EditMode 전체 1568/1568.
- **NOT_RUN:** 실제 보스 처치 → 상자 E 개봉 → 선택창 흐름(B 연결 후), 에디터 화면 확인.

## Main에 상점 얼리기 실행기 배치 (2026-11-17, #418 후속)

- **범위(D, TEAM_ROLES §5):** B의 `ShopFreezeEffect`(#418, PR #452)를 메테오 실행기와 같은 Main의 `ShopEffects` 오브젝트에 두고 `viewCamera`에 Main 카메라를 연결했다(메테오 #473과 같은 방식). 그동안 Main에는 얼리기 실행기가 없었다.
- **연결:** 숫자키 슬롯에서 얼리기를 실제로 쓰게 하는 등록(`ShopInventory.SetUseEffect`)은 B의 #467(`ShopSlotWiring`)이 하고, Scene에 있는 실행기를 먼저 쓴다. 새 판 얼림 정리는 `EnemyStatusEffects` 쪽이 하므로 정리 연결은 붙이지 않았다. 쉴드(#482)·부활권(#485)·최대 체력(#480)은 실행 중 플레이어에 자동으로 붙어 Main 배치가 필요 없다.
- **적용:** `Tools > SoulShift > Main > Apply Shop Freeze To Main`(Main 재생성 없음, ShopEffects가 아닌 곳에 있으면 저장하지 않고 멈춤). `Create Main Scene`도 같은 배치를 한다. `Validate Main Scene`은 실행기가 1개이고 메테오와 같은 오브젝트에서 Main 카메라를 쓰는지 검사한다.
- **검증:** Unity 6000.0.82f1 batch, #496(`feat/461-main-chest`) 위. 적용 메뉴 2회 실행 후 Main.unity 동일, `Validate Main Scene` 통과. 신규 `MainShopFreezePlayModeTests`(실행기 1개·ShopEffects 오브젝트, 플레이어 옆 적을 Main 카메라 범위로 얼림) 포함 PlayMode `Main|ShopFreeze|ShopMeteor|ShopEffect|EnemyStatus` 127/127, EditMode 전체 1568/1568.
- **NOT_RUN:** 숫자키로 실제 사용(#467 병합 후), 파란 필터 화면 확인.

## 아이템 칸 HUD 환경 공격 아이콘 (2026-11-17, #423·#467 후속)

- **문제:** B의 #467은 보스 상자 환경 공격 3종을 숫자키 슬롯에 상품이 아닌 키(`env.brazier_flame`·`env.watcher_beam`·`env.soul_rift`)로 넣는다. `ShopItemSlotsHud`는 상품 데이터에서만 아이콘을 찾아, 이 칸은 흰 사각형으로 보였을 것이다.
- **변경(D):** `ShopItemSlotsHud.extraIcons`(키·아이콘 표)를 추가했다. 상품이면 상품 아이콘이 우선이고, 상품이 아닌 키만 이 표에서 찾는다. 표에 없는 키는 지금처럼 흰 칸이다. Main의 아이템 칸 HUD에는 환경 공격 3종을 상자 선택창과 같은 `HUD_v2` 작은 아이콘으로 넣었다. 키는 B의 `ShopSlotWiringRules` 상수와 같아야 한다(바뀌면 `MainSceneBuilder.EnvironmentSlotIcons`를 함께 고친다).
- **적용:** 기존 `Tools > SoulShift > Main > Apply Shop Inventory To Main`이 표를 채운다(전체를 다시 써서 여러 번 실행해도 같다). `Validate Main Scene`은 3종 아이콘이 있는지 검사한다.
- **검증:** Unity 6000.0.82f1 batch, #498 브랜치 위. 적용 메뉴 2회 실행 후 Main.unity 동일(+7줄), `Validate Main Scene` 통과. 신규 `Hud_ShowsExtraIconForNonProductSlotKey`(env 키는 표 아이콘, 상품은 상품 아이콘, 표에 없는 키는 빈 아이콘 칸) 포함 PlayMode `ShopSlots|QuickBuy|InGameShop|Main` 47/47, EditMode 전체 1568/1568.
- **NOT_RUN:** #467 병합 뒤 상자에서 받은 환경 공격이 실제 칸에 보이는 화면 확인.

## 마우스 조준 기본 공격 시험 모드와 공격 주기 시험 제안 (2026-11-17, A, PR #499 병합, 시험값)

- **범위(A):** 개발자 창 > 플레이어 테스트에 `마우스 공격 ON/OFF`를 추가했다(`MouseAimAttack`, 기본 OFF·새 런 OFF·릴리스 빌드에서는 켤 수 없다). ON이면 왼쪽 버튼을 누르는 동안(꾹 누르면 쿨타임마다 연속) 커서 방향으로 기본 공격하고 자동 공격은 멈춘다. 기사=커서 방향 부채꼴, 마법사·암살자=커서 방향 투사체(적이 없어도 발사), 골렘=방향 없는 원형이라 클릭 시 주변 범위, 영혼=커서 방향 40°(`SoulAutoAttack.aimConeDegrees`) 안 가장 가까운 적(없으면 연출만). 적이 없어도 쿨타임은 돈다.
- **함께 올린 시험값(최신 develop 기준 현황):** 영혼 공격 주기 1초→0.5초는 #499 병합으로 `Player.prefab`에 **이미 반영됐다**(#483 확정값 1초와 달라 회의에서 유지·복귀를 정해야 한다). 일반 적 4종·잡몹 공격 주기 절반(전사 1→0.5·마법사 0.769→0.385·암살자 2→1·골렘 2→1·`Mob_ShadowA` 1.5→0.75, 보스 3종 제외)은 **현재 `Enemy_*.asset`에 반영돼 있지 않은 제안**이다(현재 전사 1·마법사 0.769·암살자 2·골렘 2·잡몹 1.5). 적 4종 데이터는 B 담당이다. 안건은 `BALANCE_MEETING_373_A.md`.
- **변경 파일:** `Player/MouseAimAttack.cs`(신규), `SoulAutoAttack.cs`, `CombatIntegration/PlayerAutoAttackController*.cs`(`aimed` 분기만 추가, 기존 자동 공격 경로 유지), 개발자 창 View·Window·Player 부분·프리팹 빌더, `Player.prefab`(영혼 주기), `Enemy_*.asset`.
- **검증:** 개발자 창 프리팹 재생성 배치 실행 성공·컴파일 오류 없음. 게임 안 동작은 NOT_RUN.
- **NOT_RUN:** 육체 4종·영혼에서 클릭·꾹 누르기, OFF 복구·재시작 후 OFF, 적 공격 2배 체감 난이도.

## 상점 순간이동 사용 효과 등록과 자취 연출 (2026-11-17, #415, PR #509 병합)

- **범위(A, B와 합의한 #415의 플레이어 쪽 연결):** `PlayerShopLink`가 `ShopProductIds.Teleport` 사용 효과를 `PlayerMovement.TryTeleport(상품 Amount, 기본 4)`로 등록한다(#481의 이동 코드를 상점에 연결). 영혼 상태 사용 가능, 이동 컴포넌트가 꺼져 있거나 정지·빙의 연출·끌려가는 중이면 거절해 수량을 유지하고, 공간이 없어도 사용은 성립한다.
- **연출(기존 재사용, 01 §18.6):** 효과음은 `skill.assassin.shadow_dash`를 `Teleported`에 연결(`SoulSfxBindings`), 시각은 `PlayerTeleportTrail`이 출발→도착으로 늘인 보라색 돌진 줄기를 0.3초 보였다 지운다. 그림은 `Assassin_ShadowDash_v1`을 `Art/Effects/ShopFx/Resources/`로 복사했다(원본과 C 스킬 아트 등록은 그대로).
- **검증:** Unity 배치 `ShopPlayerLinkChecks` 통과(체력 포션·최대 HP 기존 점검 + 이동 컴포넌트 꺼짐 거절), PlayMode `ShopShield;ShopMeteor;ShopFreeze;BossChest;EnemyStatusIndicator;PlayerTeleport;MainShop` 137/137. 이동 성공 경로는 기존 `PlayerTeleportPlayModeTests`.
- **NOT_RUN:** 상점 UI 구매·숫자키 사용, 효과음 청취, 자취 길이·두께 화면 확인.

## 상점 핵심 연출 에셋 연결 (2026-11-17, #431, AD-Q23, PR #513 병합)

- **범위:** 만들어 둔 `PossessionShop_v1` 연출을 연결했다. 쉴드 방어막(`ShopShieldPlaceholderVisual`: 나타남 3프레임→유지 4프레임 반복), 메테오(`ShopMeteorEffect`·`ShopEffectFlash`: 낙하 6프레임 반복·폭발 5프레임 1회), 얼리기 파란 필터(`EnemyStatusIndicator`: `FrozenSprite` 머티리얼, 못 쓰면 예전 색조), 보스 상자 열림(`BossChestSpawner`: 닫힘→열림 6프레임, 판정은 그대로). 에셋이 없으면 기존 자리 표시로 동작한다.
- **파일 이동:** 시트 4개·머티리얼·셰이더를 `PossessionShop_v1/Resources/`로 옮겼다(.meta째, GUID 유지). 소유가 B·C·D인 파일은 그리기 부분만 최소로 바꿨다. `ShopFreezePlayModeTests`는 '얼리기 머티리얼 또는 파란 색조'로 맞췄다.
- **검증:** Unity 배치 PlayMode `ShopShield;ShopMeteor;ShopFreeze;BossChest;EnemyStatusIndicator;PlayerTeleport;MainShop` 137/137.
- **NOT_RUN:** 크기 추정값(메테오 바위 비율 0.42·폭발 0.85, 상자 1.1유닛) 화면 확인, `FrozenSprite` 셰이더 실제 표시(URP 2D), 640×360 식별, 일시정지 중 정지.

## 철쇄 집행관 사슬 고리 스프라이트 (2026-11-17, #491, PR #511 열림·리뷰 수정 요청 반영 중, 미병합)

- **범위(A 아트 + B 폴더 그리기만):** 사슬 고리 한 쌍(정면+옆면, 28×8px, 32 PPU·Point·가로 Repeat) `BossChainLink_v1.png`를 새로 만들어 `Art/BossSkillVfx/ChainWarden/Resources/`에 두고, `BossChainVisual`(사슬 당기기·회전)과 `BossChainFence`(창살 가두기)가 `LineRenderer` Tile 모드로 이어 붙인다. 굵기에 맞춰 한 쌍의 길이를 이미지 비율로 정해 늘어나거나 찌그러지지 않는다. 이미지가 없으면 예전 회색 선. 공개 시그니처·판정·피해·`Boss_Mid1.prefab`은 그대로.
- **리뷰 수정:** 고리 비율 배율을 `material.mainTextureScale`이 아니라 `LineRenderer.textureScale`로 준다(Sprites/Default가 `_MainTex_ST`를 쓰지 않아 반영되지 않았다). 사슬·창살 모두 같다.
- **검증:** Unity 배치 PlayMode `BossChain` 80/80(수정 전). 수정 뒤 재실행·화면 확인은 NOT_RUN.
- **NOT_RUN:** 세 패턴 실제 화면 모양(고리 비율), 일시정지·사망·재시작 후 잔존은 기존 테스트로만 확인.

## 거석 폭주 접촉 Impact (2026-11-17, #299, PR #514 병합)

- **범위(A):** C의 `GolemBoulderRampageSkill.ContactHit`(#493)을 `GolemRampageVisual`이 듣고 Impact 5프레임(20fps)을 맞은 적 위치에서 골렘→적 방향 8방향으로 1회 재생한다. 거절된 접촉은 신호가 없어 Impact도 없다. 새 런·비활성화에서 먼지와 같이 정리한다. 셋업 도구가 Impact 시트를 `Player.prefab`에 연결한다.
- **검증:** 셋업 메뉴 실행·`GolemRampageVisualChecks` 통과.
- **NOT_RUN:** Main에서 실제 접촉 Impact 위치·방향·크기, 일시정지·빙의 연출 겹침.

## 적 체력·공격력 분당 선형 배율 (2026-11-17, 사용자 결정, 임시값 TBD-09 · 팀 합의 대기)

- **규칙:** 일반 적·잡몹(`SpawnDirector`가 만드는 적)의 체력·공격력에 생성 순간의 진행 시간 기준 배율을 곱한다. 배율 = `1 + 0.05 × (현재 분 − 7)`, 하한 0.1. 7분대(7:00~7:59)가 현재 값(×1.0)이고 분 안에서는 일정한 계단식이다(0분대 ×0.65 → 5분대 ×0.90 → 10분대 ×1.15 → 14분대 ×1.35). 15:00 최종 보스 등장 뒤에도 보스전(최대 120초) 동안 일반 적 생성이 이어지므로 15분대 ×1.40, 16분대 ×1.45까지 계속 증가한다. 기존 구간 배율(지금은 모두 1)과 곱해진다. 이동 속도·공격 간격·스킬 수치는 바뀌지 않는다.
- **적용 범위:** 체력·공격력은 같은 기울기를 쓴다. 이미 살아 있는 적은 바뀌지 않는다. 보스는 `SpawnDirector`가 만들지 않아 해당 없다. 빙의한 육체는 `Body_*` 에셋을 쓰므로 기존 값 그대로이고, 공유 `EnemyDefinition` 원본도 바뀌지 않는다(시험으로 확인).
- **데이터:** `SpawnSettings`에 `minuteScalingEnabled`(코드 기본값 꺼짐, `SpawnSettings.asset`은 켬)·`baselineMinute` 7·`healthStepPerMinute` 0.05·`damageStepPerMinute` 0.05·`minimumMinuteScale` 0.1을 추가했다. 되돌리려면 `minuteScalingEnabled`를 끈다.
- **기사 예(체력 100·공격력 10):** 0분대 65/6.5, 5분대 90/9, 7분대 100/10, 10분대 115/11.5, 14분대 135/13.5. 골렘 150/15, 암살자 70/15, 마법사 100/7, 잡몹 30/3이 7분대 값이다.
- **팀 플레이테스트에서 볼 것:** 초반(0~3분대)이 지금보다 쉬워지는 것이 괜찮은지, 14분대 ×1.35가 최종 보스 직전 난이도로 적당한지, 적 스킬 피해는 이 배율을 받지 않는 것(`EnemySkillSetInstaller`)이 의도에 맞는지.
- **검증:** Unity 6000.0.82f1 batch, develop `338476fc` 위. 신규 `SpawnMinuteScalingPlayModeTests` 5개(분별 배율 경계·음수/NaN·하한, 실제 에셋 구간 배율 곱, 코드 기본값 꺼짐, 기사 체력·공격력 분별 값과 `EnemyDefinition`·`Body_Warrior` 불변) 통과. EditMode 전체 1580/1580, PlayMode 묶음(`Core.Tests`·`BossesIntegration`·`Enemies`·`Combat.Tests`·`MapThemes`) 332/332.
- **NOT_RUN:** PlayMode 전체, 실제 Main에서 시간이 지나며 적 수치가 바뀌는 화면 확인, 팀 플레이테스트.

## 교차 광선 연출 연결 (2026-11-18, #507·#504 후속, PR #526)

- **변경:** 승인된 시안 PNG 8장(광선 타일 48x19, 예고선 48x7, 프리즘 40x40 6프레임)을 `BossPrismCrossPattern`에 연결했다. 발사 광선은 `LineRenderer` Tile로 타일을 길이에 맞춰 반복하고 폭 0.6을 유지한다(가로 Wrap = Repeat). 예고선은 그림 한 장을 선 길이만큼 늘리고(Clamp), 시작선·끝 안내선의 농도 차이를 그대로 쓴다. 프리즘은 고정 중심에서 6프레임을 반복한다. 판정·피해·시간(예고 1초·발사 1.2초)·45° 회전·맵 경계 자르기는 그대로이고, 그림이 없으면 기존 예고 프리팹 표시로 돌아간다. 새 코드는 `BossPrismCrossArt`·`BossPrismCrossLineVisual`·`BossPrismCrossHubAnimator`, Import 설정 도구는 `Tools/SoulShift/Art/Apply Prism Cross Fx Import`다.
- **정리:** 선 그림·프리즘은 호스트가 추적하는 예고 오브젝트의 자식이라 종료·취소·사망·새 런에서 예고와 함께 지워진다.
- **검증:** Unity 6000.0.82f1 batch, develop `daf5889` 위, 원본 PR과 같은 필터(BossPrismCross·BossPattern·BossChain·BossShadowClone·BossEnvironment·BossPrefab·BossTrackingBeam·BossWatcherEyes·BossHomingBarrage·BossTeleport·BossSoulAbsorb·BossGroundSlam·BossTelegraph). EditMode 204/204, PlayMode 305/305 통과(원본 PR 187/279에서 develop에 병합된 테스트만큼 늘었다). 신규 `PrismCross_Art_WarningStretchedThenBeamTiled_HubAnimates_AndCleansUp` 포함.
- **NOT_RUN:** 640×360 실제 게임 화면 확인(`화면 확인 필요`): 그림 크기·선명도, 예고선을 한 장으로 늘렸을 때 모양, 광선 타일 이음새, 프리즘 크기·겹침, 회전 중 가독성. 사망·재시작 중 연출이 남지 않는지 직접 플레이 확인. 전체 EditMode·PlayMode.
- **직접 확인:** Main에서 영혼 감찰관(Boss_Mid2)과 교차 광선 패턴을 만나(개발자 창의 보스 호출 사용) ① 예고 1초 동안 얇은 선 두 줄과 끝 위치 안내선이 보이고 중심에 프리즘이 도는지 ② 발사 1.2초 동안 광선이 폭 0.6으로 타일이 이어져 보이고 45° 도는지 ③ 맵 끝에서 광선이 잘리는지 ④ 보스를 죽이거나 패턴 도중 게임 오버·재시작을 해서 선·프리즘이 남지 않는지 본다.

## 영혼 폭탄 연출 연결 (2026-11-18, #508·#505 후속, PR #527)

- **변경:** 승인된 시안 PNG 13장(구체 32x32 6프레임, 폭발 128x128 7프레임)을 `BossSoulOrb`·`BossSoulBombPattern`에 연결했다. 구체는 6프레임을 반복하고 표시 지름은 기존 `orbRadius x 2`를 따른다(충돌체와 같은 크기, 그림이 없으면 자리표시 원). 폭발은 실제로 폭발한 구체 위치에서 지름 = 폭발 반지름 x 2(기본 4유닛)로 7프레임을 한 번 재생하고 스스로 사라진다. 공격으로 파괴된 구체는 폭발이 없으므로 그림도 없다. 기존 원형 예고 링은 유지하고 파괴 파편은 이번 범위에서 뺐다. 새 코드는 `BossSoulBombArt`·`BossSoulBombBlastFx`, Import 설정 도구는 `Tools/SoulShift/Art/Apply Soul Bomb Fx Import`다.
- **정리:** 폭발 그림은 정상 종료 뒤에도 끝까지 재생되고, 패턴 취소·보스 사망·게임 오버·새 런·컨트롤러 비활성화에서는 즉시 지운다. 구체와 예고 링 정리는 기존 그대로다.
- **검증:** Unity 6000.0.82f1 batch, develop `daf5889` 위, 원본 PR과 같은 필터(BossSoulBomb·BossPattern·BossChain·BossShadowClone·BossEnvironment·BossPrefab). EditMode 114/114, PlayMode 193/193 통과(원본 PR 97/162에서 develop 병합분과 신규 7개만큼 늘었다). 신규 PlayMode 7개: 구체 그림·지름·충돌체 크기·프레임 변화, 폭발 구체당 1개·위치·지름 4유닛·재생 뒤 사라짐, 파괴된 구체(일부·전부)는 폭발 그림 없음, 재생 중 컨트롤러 비활성화·보스 사망·게임 오버에서 지워짐.
- **NOT_RUN:** 640×360 실제 게임 화면 확인(`화면 확인 필요`): 구체 크기·선명도, 폭발 그림 크기가 폭발 범위(예고 링)와 맞는지, 재생 속도, 보스·플레이어와 겹침 정렬. 새 런 재시작의 직접 플레이 확인. 전체 EditMode·PlayMode.
- **직접 확인:** Main에서 영혼 사냥꾼(Boss_Final)과 영혼 폭탄 패턴을 만나 ① 구체 3개가 6프레임으로 움직이며 따라오는지 ② 마지막 1초에 원형 예고 링이 뜨고 폭발 그림의 크기가 링과 맞는지 ③ 구체를 공격으로 부수면 폭발 그림이 나오지 않는지(남은 구체만 폭발) ④ 폭발 그림 재생 중 보스를 죽이거나 게임 오버·재시작을 해서 그림이 남지 않는지 본다.
- **참고:** `Art/BossSkillVfx.meta`는 #511·#526·#527이 각자 만들어 GUID가 달랐으므로 모두 `b14562fb...`(#511)로 맞췄다.
## 보스 상자 흐름 Main 통합 확인 (2026-11-17, #461 완료 확인)

- **확인한 흐름(실제 Main):** 1차 중간 보스 처치 알림 → 상자 생성(B #448) → 개봉 → 선택창(D #463, Main 배치 #496) → 연결(B #500) → 화로 불꽃 슬롯 지급 `env.brazier_flame`(B #467) → 아이템 칸 아이콘(D #501). 받은 뒤 선택창이 닫히고 PLAY로 돌아오며 상자는 소비된다.
- **시험:** 신규 `MainBossChestFlowPlayModeTests`. 개봉은 E 입력 대신 `TryOpen`을 직접 부른다.
- **참고(B, 막는 문제 아님):** `ChestSelectionWiring`은 새 상자를 0.5초마다 찾아 구독한다. 상자가 생기고 0.5초 안에 E를 누르면 구독자가 없어 선택창이 뜨지 않고 상자는 '보류'로 남는다(다시 E로 열면 정상). 시험은 0.6초 기다린 뒤 연다. 바로 열리게 하려면 `BossChestSpawner.ChestCreated` 구독으로 바꾸면 된다.
- **검증:** Unity 6000.0.82f1 batch, develop `daf5889a` 기준. PlayMode `MainBossChest|ChestSelection|ShopSlots|BossChest` 50/50(신규 1개 포함, 대기 추가 전 1회 실패는 위 0.5초 구독 지연).
- **NOT_RUN:** 실제 E 입력·화면 확인.
## 맵 장애물 — 기둥·나무·우물(연못)만 막기 (2026-11-17, #524, #259 대체)

- **결정(박서현):** 막는 것은 숲 나무 `forest_tree`(가장자리 숲 포함)·쓰러진 통나무 `fallen_log`·이끼 기둥 `mossy_pillar`·돌 테두리 연못(우물) `depth_pond`. 플레이어(육체)·일반 적·보스 모두 막는다. 나머지(그루터기·바위·덤불·꽃·버섯·횃불 아치·랜턴 기둥·울타리·돌계단·흙 단차·낮은 돌벽)는 지나가며, 캐릭터가 그 위에 그려진다. 영혼은 원래 규칙(A `PlayerCollisionByForm`)대로 장애물을 통과한다.
- **충돌:** 막는 소품은 발 닿는 부분에만 Obstacle 레이어 상자(#259 이전 값: 나무 1×0.5, 통나무 2.1×0.45, 기둥 1.2×0.5)를 둔다. 수관·기둥 윗부분 뒤로는 지금처럼 지나가며 가려진다. 연못은 테두리 안쪽 4.5×3.5(반 칸 여백)를 막는다.
- **그리기 순서:** 지나가는 소품은 정렬 순서 -50(`ForestMapGenerator.PassablePropOrder`, 그림자 -80 위·캐릭터 0 아래). 막는 소품은 0으로 두어 캐릭터와 발밑 높이(Custom Axis)로 앞뒤를 정한다. 흙 단차·낮은 벽 모듈은 이미 -90이라 그대로 캐릭터 아래.
- **적용 방식:** 맵을 다시 만들지 않는다(다시 만들면 소품 위치가 바뀜). `Tools > SoulShift > Map > Apply Map Obstacles (existing prefabs)`가 설정(ForestMapSettings)대로 소품 프리팹 12종과 ForestMap의 Modules를 그 자리에서 고친다(있는 충돌 상자를 다시 써서 여러 번 실행해도 같다). 소품은 ForestMap 안에 프리팹 인스턴스로 있어 Main·ForestMapTest에 그대로 반영된다. ForestMapSettings 에셋과 코드 기본값도 같은 규칙으로 맞춰, 맵을 다시 생성해도 되돌아가지 않는다.
- **B 시험 수정:** #259가 넣은 `MapObstacleEditModeTests`(Bosses/Tests)·`MapObstaclePassablePlayModeTests`(BossesIntegration/Tests)를 새 규칙으로 바꿨다(막는 3종·연못에 충돌, 나머지 충돌 없음·캐릭터 아래 순서, 플레이어·적·중간/최종 보스가 기둥에 막힘, 지나가는 소품 통과·돌진 통과, 맵 벽 유지, 새 소품은 막는지 정해야 통과).
- **플레이로 볼 것:** 적·보스는 길찾기가 없어 나무·기둥에 걸릴 수 있다(좁은 나무 사이, 보스 돌진이 기둥에 막힘). 적 생성·보스 등장 위치는 이미 Obstacle과 겹치지 않게 고른다.
- **검증:** Unity 6000.0.82f1 batch, develop `daf5889a` 기준. 적용 메뉴 2회 실행 후 맵 프리팹 동일, `Validate Main Scene` 통과. EditMode 전체 1641/1641(장애물 19개 포함), PlayMode `MapObstacle` 18/18, `Main` 27/27, `Spawn|BossArrival|BossChest|BossDirector|MapTheme` 58/58, `Enemy|PossessionStack|Teleport|PlayerMovement` 384/384.
- **NOT_RUN:** 에디터에서 직접 걸어 보는 확인·화면 캡처.


## 타이틀 종료 확인 (#531, 2026-11-18)

- QUIT → 픽셀 확인 창(180×80 가상 픽셀). 문구는 "게임을 종료하시겠습니까?"만 표시한다. 기본 선택은 취소이며 종료 확인 후에만 기존 종료 처리를 실행한다.
- 취소·Escape는 창을 닫고 QUIT 선택을 복원한다. 확인 중 뒤의 메뉴는 입력할 수 없다. 중복 확인은 한 번만 처리하고 화면 변경·비활성화 시 취소한다.
- `GameScreenController`가 최초 클릭 때 공통 `UIPanel` 기반 창을 생성하므로 기존 Main Scene을 다시 만들 필요가 없다. `Resources/UI/QuitConfirmation`의 픽셀 PNG·9-slice 임포트 규칙과 생성 원본을 포함한다.
- 검증: Unity 6000.0.82f1, 신규 PlayMode 7/7(실제 Main의 QUIT 연결·취소 복귀·뒤 START 차단 포함). 먼저 구현 전 5개 실패를 확인했다. 상세 범위·추가 실행 8/9의 기존 로컬 스토리 연동 HUD 시험 실패는 `reports/QuitConfirmation_v3/Verification.json`에 기록했다.
- NOT_RUN: 전체 테스트, 빌드 플레이어의 실제 프로세스 종료, Unity 직접 마우스·화면 확인.

## 설정 화면 — 소리 크기·키 설정·스토리·BGM 출처 (2026-11-17, #518)
- **변경(D):** 시작 화면 CREDITS 버튼을 SETTINGS로 바꿨다(같은 자리, `StartPanel.prefab` 제자리 수정). 일시정지 SETTINGS(예전 TBD-12로 비활성)도 켜서 같은 화면을 연다. 설정 화면(`SettingsPanel.prefab`, `UI/SettingsView`, 정렬 110)은 왼쪽 분류 3개(BGM·조작/키 설정·스토리)와 오른쪽 내용, BACK으로 되어 있다. 예전 크레딧 화면은 없앴고 출처 글자는 `UI/BgmCredits`로 옮겨 BGM 분류 아래에 보여 준다.
- **소리:** 믹서 없이 나눴다. `BgmDirector`의 두 소스만 `ignoreListenerVolume`으로 전체 볼륨을 무시하고 `곡 크기 × 배경음 크기`(`EffectiveVolume`)로 재생한다. 나머지 모든 소리(효과음·환경음·UI)는 `AudioListener.volume = 효과음 크기`를 따른다. 그래서 A·B·C 소리 코드는 고치지 않았다. 슬라이더를 움직이면 BGM은 크로스페이드를 기다리지 않고 같은 비율로 바로 바뀐다.
- **키:** 이동 4방향(WASD 묶음)과 빙의·상자 열기(Interact, E)만 바꿀 수 있다(InputSystem_Actions 덮어쓰기, 저장은 `SaveBindingOverridesAsJson`). 방향키(보조 이동)·아이템 1~6(C `ShopSlotInput`)·Esc(`GameFlow`)는 코드가 키를 직접 읽어 '고정된 키'로 안내만 한다. 규칙(`Core/KeyBindingRules`, 임시): 다른 바꿀 수 있는 키와 겹치거나 고정 키·키보드 밖 입력이면 거절하고 안내한다. 기본값 버튼으로 되돌린다. 저장한 배치는 `SettingsView.Awake`가 같은 InputActionAsset에 적용한다.
- **스토리:** 켜기/끄기 값만 저장한다(`GameSettings.StoryEnabled`, 기본 켜짐). 도입·엔딩 스토리 연출이 아직 없어(#334) 그 연출이 이 값을 읽어 건너뛰면 된다.
- **저장:** `Core/GameSettings`가 PlayerPrefs(`settings.bgmVolume`·`sfxVolume`·`storyEnabled`·`inputOverrides`)에 저장하고, 첫 Scene 전에 효과음 크기를 적용한다.
- **Esc:** `GameFlow.AddEscapeOwner`를 추가했다. 설정 화면이 열려 있으면 GameFlow가 Esc를 처리하지 않고 설정 화면만 닫힌다(일시정지 메뉴는 남음). 키 바꾸기를 Esc로 취소한 프레임에는 화면을 닫지 않는다.
- **에셋:** 기존 SoulUI 버튼·패널 색으로 슬라이더 바·채움·손잡이, 키캡 4상태(기본·선택·누름·고정)를 새로 만들었다(`Art/UI/GameScreens/SoulUI_Settings_*`, 9-slice 테두리는 `GameScreenAssetImporter`, 규격은 `Docs/ArtPipeline/GameScreenAssets_v1.md`).
- **적용:** `Tools > SoulShift > Main > Apply Settings To Main`(Prefab이 없을 때만 만들고 있으면 배치·연결만, 여러 번 실행해도 같다. Main의 예전 CreditsPanel 삭제). 배치를 바꾼 뒤에는 `Rebuild Settings Panel In Main`. `Validate Main Scene`은 설정 화면 1개, 두 SETTINGS 버튼 연결, 일시정지 SETTINGS 켜짐, 예전 크레딧 없음을 검사한다.
- **임시로 정한 것:** 기본 크기 100%, 키 변경 규칙, 안내 문구, 배치(왼쪽 판 44~188, 오른쪽 판 196~588).
- **A와 공유할 점:** 개발 빌드 전용 D 단축키 처리(`PlayerMovement.WithoutShortcutD`)는 WASD를 직접 읽어서, 이동 키를 바꾸면 개발 빌드에서만 이동이 어긋날 수 있다(릴리스 빌드는 해당 없음).
- **검증:** Unity 6000.0.82f1 batch, develop `daf5889a` 기준. 적용 메뉴 2회 실행 후 Main·StartPanel·SettingsPanel 동일, `Validate Main Scene` 통과. 신규 `SettingsScreenPlayModeTests` 5개(시작 화면에서 열기·분류 전환·Esc 닫기, 효과음→AudioListener·배경음→BGM 적용과 저장, 키 배정·겹침·고정 키 거절·기본값, 스토리 저장, 일시정지 위에서 Esc가 설정만 닫음)와 EditMode `BgmCreditsTests` 4개 포함, PlayMode `SettingsScreen|Main|InGameShop|QuickBuy|Bgm|GameFlow|ChestSelection|SkillSelection|Pause|ShopSlots` 202/202, EditMode 전체 1630/1630. 640×360 캡처로 세 분류 배치를 확인했다.
- **NOT_RUN:** 실제 키보드로 키 바꾸기(대화형 재지정은 시험에서 `TryAssignKey`로 대신 확인), 실제 청취, 빌드에서 저장 유지.
- **리뷰 반영(2026-11-18, 원엽):** 열 때 키보드 포커스를 첫 분류 탭으로 옮기고, 열린 동안 여는 버튼이 있는 화면(시작 화면·일시정지 메뉴)의 CanvasGroup을 조작할 수 없게 했다가 닫을 때 되돌린다(뒤 메뉴가 Submit·이동으로 눌리던 문제). 시험 `OpeningMovesFocusInside_AndBlocksTheMenuBehindUntilClosed` 추가. 스토리 끄기의 실제 재생 연결은 스토리 재생 코드가 있는 #519에서 한다(#519가 이 PR 위에 쌓임).
- **리뷰 반영 2(2026-11-18, 채연 P2):** 배경음을 0%로 낮추면 `BgmDirector`가 지금 곡까지 `Stop()`해서 다시 올려도 다음 곡 전환까지 무음이었다. 지금 곡은 0%여도 멈추지 않고 소리만 0으로 두며, 멈춰 있으면 다시 재생한다. 멈추는 것은 지금 곡이 아닌 소스(크로스페이드로 나가는 곡·결과 화면 페이드 아웃)뿐이다. 시험 `BgmMutedToZeroThenRaised_ResumesTheSameTrack`(수정 전 코드에서 실패 확인). PlayMode `SettingsScreen|Bgm` 12/12.


## 스토리 끄기 연결과 Main 시험 정리 (2026-11-18, #519 리뷰 반영, #512·#518)
- **스토리 끄기:** `StoryGameplayController`가 `GameSettings.StoryPlaybackAllowed`(설정 화면의 스토리 켜기/끄기 #518 && 테스트 중 막기 아님)를 읽는다. 꺼져 있으면 새 런 시작·클리어 전환을 붙잡지 않고 바로 진행하며(결과 화면 진입 그대로), 첫 빙의·붕괴 경고·보스 등장 스토리도 쌓지 않는다. 이 PR은 #521(설정 화면) 위에 쌓여 있어 #521이 먼저 병합돼야 한다.
- **Main 시험:** 도입 스토리가 StartGame을 붙잡으면서 게임 진행을 확인하는 Main 시험 23개(A·B·C·D 폴더, 리뷰에서 본 2개 포함)가 멈췄다. 시험 파일을 하나씩 고치는 대신 테스트 실행 동안만 스토리 자동 재생을 막는다: `GameSettings.SuppressStoryForTests`(에디터 SessionState, 저장 안 함, 빌드에서는 항상 false)를 `Core/Editor/StoryTestRunGuard`가 실행 시작에 켜고 끝에 끈다. 스토리 시험(`StoryGameplayTests`·`StoryMainGameplayTests`)은 SetUp에서 이 값을 꺼서 스토리를 켜고 TearDown에서 되돌린다.
- **시험 추가:** `StoryDisabledInSettings_StartsAndClearsWithoutStory`(설정에서 끄면 도입 없이 PLAY, 보스 스토리 없음, 엔딩 없이 Clear).
- **검증:** Unity 6000.0.82f1 batch, #519 + #521(`f1080a22`) + develop `8e9e48d8` 병합 위. PlayMode `Main|Story|SettingsScreen` 49/49(병합 직후 23개 실패 → 0), `Shop|Chest|SkillSelection|GameFlow|Bgm|Possession|HUD|Hud` 250/250, EditMode 전체 1643/1643.
- **NOT_RUN:** 실제 Main에서 도입부터 엔딩까지 화면·입력으로 보기.
### 도입·엔딩 스토리 BGM 확인 (2026-11-18, #334)
- #519의 `StoryGameplayController`가 스토리 시작에 `BgmDirector.BeginStoryCutscene()`, 끝·건너뛰기·중단에 `EndStoryCutscene()`을 부른다(#316 API). 이로써 #334 범위가 들어왔다.
- 시험 `StoryBgmPlayModeTests`(실제 Main): 타이틀 곡 → 도입 스토리 동안 스토리 곡(`BgmStage.Story`) → 건너뛰면 숲 곡 → 재시작 도입 중 타이틀로 나가면 스토리를 닫고 타이틀 곡(이전 곡이 남지 않음). PlayMode `Story` 18/18.
- NOT_RUN: 실제 청취, 엔딩 컷에서 곡 확인(엔딩 전환은 기존 `StoryMainGameplayTests`가 컷 순서만 본다).

### 겹친 선택창 키 점유 — 다른 키를 누른 채일 때 (2026-11-18, #497 리뷰 반영)
- `keyboard.anyKey.wasPressedThisFrame`은 키보드 전체가 안 눌림→눌림으로 바뀔 때만 true라, W를 누른 채 Esc를 누르면 false였다. 그래서 두 선택 화면이 모두 입력 점유를 건너뛰어 Esc 한 번에 스킬 창과 상자 창이 함께 닫혔다(스킬→상자 순서).
- `SkillSelectionRules.AnySelectionKeyPressed`(Esc·Enter·숫자패드 Enter·Space·방향키·WASD 각각의 눌림)로 바꿨다. 스킬 선택창·상자 선택창 모두 사용.
- 시험 `EscapeWithAnotherKeyHeldStillClosesOnlyTheTopScreen`(두 실행 순서, 재현 조건 anyKey=false 단언 포함). PlayMode `SkillSelection|ChestSelection|QuickBuy|GameFlow` 74/74.

## 보스 등장 순서·컷씬 대사 연결 (2026-11-22, #565, AD-BS05·AD-Q32)
- **순서:** ① 화면 안 적 느낌표·도주(기존 Warning) → ② 보스 포탈 상승(기존 `BossEntrance`) → ③ **컷씬 대사(신규)** → ④ 필드 확장(`BossMapThemeController`) → ⑤ 전투. 이전에는 포탈이 끝나자마자 필드가 퍼졌고 컷씬 단계가 없었다.
- **대사:** `Bosses/BossArrivalDialogue`(상태 없는 정책 클래스)에 승인된 등장 대사 3종×2줄(명세서 20.5.1)과 길이를 둔다. 한 줄 `SecondsPerLine` 2.2초는 **시험값**(플레이테스트 후 조정, 보스 번호 0·1·2 = 집행관·감찰관·사냥꾼).
- **연결:** `BossArrivalSequence`가 기존 등장 대사 화면(`dialogue`, Scene 수정 없음)에 컷씬 대사를 띄우고, 컷씬 동안 `BossEntrance` 전투 잠금을 유지한다(`HoldCombatWhile`). `BossMapThemeController`는 필드 확장 시작 지연에 컷씬 길이를 더한다(`CutsceneSecondsFor`). 컷씬 중에는 기존 등장 연출 규칙대로 런 시간·붕괴·생성·영혼 시간·플레이어 이동과 공격이 정지돼 있다.
- **스토리 끄기:** 설정 화면의 스토리 끄기(#518, `GameSettings.StoryPlaybackAllowed`)면 컷씬 대사와 그 시간을 건너뛰고 기존 순서로 진행한다(등장마다 시작 때 한 번 판단).
- **이번에 안 한 것:** 전투 중 대사(도약·발판 작동·입력 반전·맵 변경·처치)는 해당 스킬·맵 이벤트가 있어야 해서 B(#554·#555)·D(#552) 구현 뒤 연결한다. 기존 등장 경고 대사("땅이 흔들려…")와 느낌표·도주 연출은 그대로다.
- **시험:** EditMode `BossArrivalDialogueTests`(원문·길이·범위 밖), PlayMode `BossArrivalSequencePlayModeTests`에 `CutsceneShowsApprovedLinesAfterPortalAndBeforeFightStarts`(대사 2줄이 순서대로 뜨고 그 뒤 전투 시작)·`CutsceneIsSkippedWhenStoryIsOff` 추가.
- **검증:** Unity 6000.0.82f1 batch(점검용 복사본, develop `a1ee64873` 기준). EditMode `BossArrivalDialogue|MapTheme` 18/18, PlayMode `BossArrival|BossMapTheme|MainBoss|BossPreview` 48/48(새 컷씬 시험 2개 포함).
- **NOT_RUN:** 실제 Main에서 5·10·15분 보스 등장을 눈으로 보기(대사 위치·길이·필드 확장 타이밍·카메라), 대사 문구가 화면 폭에 들어가는지, BGM 등장곡과의 어울림.

## 최종 보스전 붕괴·영혼 시간 소모 1.1배 (2026-11-22, #553, AD-MP07)
- **규칙:** 최종 보스(영혼 사냥꾼) 전투 내내 육체 붕괴와 영혼 제한 시간이 1.1배 빨리 줄어든다. 시간에 배율을 곱하므로 60초 영혼은 60÷1.1≈54.5초에 소모된다(54초 고정 아님). 정지 중(`deltaTime` 0)에는 배율과 무관하게 소모하지 않는다.
- **구현:** `PlayerDrainRules`(배율 상수·계산, 상태 없음), `PlayerStateController.DrainSpeedMultiplier`(평소 1, `ResetForNewRun`에서 1로 원복), `CollapseSystem`·영혼 타이머가 배율 적용. `BossArrivalSequence`가 최종 보스 전투 시작(등장 연출 뒤 `Phase.Fight`, `limited == false`)에 1.1배로 올리고 `EndEncounter`(처치·중단·재시작·게임 오버)에서 1배로 돌린다. 등장 연출(컷씬·필드 확장) 중에는 기존 정지 규칙대로 소모 자체가 멈춰 있다.
- **시험:** EditMode `PlayerDrainRulesTests` 5/5(54.5초, 정지 0, 잘못된 배율). PlayMode `PlayerDrainPlayModeTests`: 영혼 시간·붕괴 감소 속도가 1.0배→1.1배, 정지 중 소모 없음, 새 런 원복. 관련 `BossArrival`·`PossessionSequence` 시험 통과.
- **참고:** `StoryGameplayTests`·`StoryMainGameplayTests` 일부가 develop(`a1ee64873`)에서도 단독 실행 시 실패한다(이번 변경과 무관한 기존 문제, 별도 확인 필요).
- **NOT_RUN:** 실제 Main에서 최종 보스전 중 영혼 시간이 약 54.5초에 끝나는지 눈으로 확인, 보스 처치·재시작 뒤 1배 복귀 확인.

<<<<<<< HEAD

## 2026-11-23 · 적 4종 스킬 아트 20종·효과음 보완

- 브랜치 `art/enemy-skill-vfx-v2` / 기준 `52daabd02`(develop). 기사·마법사·암살자·골렘 각 5종, PNG 20개와 발동/효과 WAV 40개를 보완했다. 기사 청백 검날·금빛, 마법사 속성별 밝은 중심, 암살자 은색 날·보라 윤곽·붉은 표식, 골렘 돌 모서리·균열을 강조했다.
- 크기/프레임 변화 없음: 단일 19 PNG는 128×128, 거석 폭주 Roll_v2는 768×128/6프레임. baseline 25 PNG의 .meta 바이트 동일(32 PPU·Point·pivot·GUID·internalID·슬라이스 포함). 기존 경고 이미지, 사거리·판정·재생 시간·스킬 수치·적 AI·공용 Scene/Prefab 수정 없음.
- 오디오: 기존 40 WAV의 경로·GUID·PCM 파라미터·샘플 수 유지, 다른 WAV 110개 SHA 동일. 외부 음원 없이 직접 합성했으며 README_SFX와 manifest에 기록했다. 기존 SoundRequested/Resources 연결을 사용하며 연결 코드는 수정하지 않았다. 전체 생성기 재실행 시 승인 v5 음원과 다른 전용 생성기 manifest 행을 보존한다.
- PASS: 별도 Unity 검증 복사본(6000.0.82f1)에서 EditMode `SkillVisualEffectTests;SkillSoundCueTests` **29/29**, PlayMode `SoulSfxPlayModeTests` **7/7**. 기존 12종 시연 시퀀스의 렌더링 384프레임, 활성 Sprite 존재·Stop 정리·물리 컴포넌트 없음 확인. PNG 경계 여백·이진 알파·roll 6개 고유 프레임, WAV finite/무음 아님/끝점/peak/manifest SHA 검사 PASS. 전용 오디오 복사본에서 전체 생성기 재생성 후 v5 **40/40** SHA 보존 PASS.
- 미리보기: 캐릭터별 5종 영상 4개(8초, 오디오 포함). 1~3은 연출 전용 갤러리 시연, 4~5는 현재 이미지(거석 폭주는 기존 6프레임)이며 소리는 1→5 순서로 별도 비교 재생한다. 실제 Main 녹화·시전 타이밍·적 5종 사용의 증거가 아니다.
- NOT_RUN: 실제 Main에서 화면/청취, 밝은/어두운 맵에서 여러 적 동시 사용, 플레이어 육체/영혼 상태의 공유 이미지, 경고와 HUD 가림, Windows 빌드 및 전체 시험. 사용자 직접 확인 필요.
- B 최호석·C 정원엽 확인: 원래 12종 이미지는 플레이어 스킬에서도 공유한다. 추가 8종에는 플레이어 전용 구현이 포함되어 있으며 적이 5종 모두 사용하도록 새로 등록하지 않았다. 적의 기존 허용 스킬·예고/판정과 새 윤곽의 일치, 플레이어에서 공유 이미지의 크기·가독성·음량을 확인한다. 전용 적 이미지 분리가 필요하면 별도 연결 작업으로 협의한다.


### 2026-11-23 · 적 스킬 색상 추가 조정

- 사용자 요청: 암살자 5종 적색, 마법사 정신 지배 청색. 이미 적색인 죽음의 표식은 유지하고 비수/분신/발자국/질주 4 PNG와 정신 지배 PNG를 교체했다.
- PASS: 5 PNG 128×128/단일 프레임, 기존 .meta 바이트 동일(GUID/internalID/32 PPU/Point/pivot), 투명 여백. 다른 15종 이미지와 150 WAV는 직전 커밋 대비 그대로이며 코드/씬/프리팹 변경 없음.
- 이전 29개 EditMode·7개 PlayMode 결과는 직전 20종 보완 시점의 결과다. 이번 색상 조정 후 Unity 재실행 및 Main 화면/청취는 NOT_RUN. 공유 스킬의 실제 색/가림 최종 확인 필요.


### 2026-11-23 · 그림자 질주 이미지 실제 연결

- 누락된 붉은 그림자 질주 PNG를 새 Resources 설정에서 직접 참조하고 실제 질주 성공·종료에 연결했다. A의 PlayerShadowDashVisual/Settings를 추가했으며 C 소유 PlayerAutoSkillSource의 134·144행에 Begin/End 호출만 추가했다. 공용 Scene/Prefab·적/보스 AI·이동/통과 수치·스킬 시간·사운드 연결은 유지했다. 신규 .meta 함께 추가, 기존 GUID/internalID 보존.
- PASS: Unity 6000.0.82f1 검증 복사본 PlayMode `PlayerShadowDashIntegrationTests` **5/5**. 실제 Player 프리팹에서 원본 적색 Sprite 연결·속도/적 통과 원복·종료/직접 빙의/상실 시 숨김·일시정지 동결·비활성화 정리·6회 반복 시 고정 8개 렌더러 재사용을 확인했다.
- PASS: EditMode `ShadowDashSkillTests;SkillVisualEffectTests;SkillSoundCueTests` **41/41**. 기존 주기·배율·지속시간·적 사용 제한 및 20종 음원 ID/이미지 참조 회귀 통과.
- 아트 20종의 실제 스킬/플레이어/설정 참조를 확보했다. 적 4종에 플레이어 전용 추가 스킬을 새로 등록하는 작업은 하지 않았다.
- NOT_RUN: 실제 Main에서 이동하며 잔상 두께/밝기·지형/HUD/예고 가림·구르기와 겹침·화면 청취, Windows 빌드 및 전체 시험. 사용자 확인 필요.
=======
## 영혼 감찰관 관측 유적·발판 맵 (2026-11-22, #549)

- 사용자 승인 v2 기반 환경 소품·발판 16종, 연결형 32×32 바닥 256장(32 PPU·Point). 기존 숲·용암·보스 영역은 보존하고 Main에 전용 프리팹 1개를 연결했다.
- 발판 20개, 반경 0.6, 이동만 2배·5초 및 재발동 갱신, 암살자·영혼 무반응 통과, 쉴드 상태 발동, 소비 후 2유닛 이상 떨어진 다른 위치로 즉시 재생성한다. 큰 유적·수관 아래에 숨는 배치를 차단한다.
- #547 공통 관리자·면역을 재사용한다. 일시정지·연출·확산 중 정지, 처치·비활성·재시작·다른 맵 전환 시 정리, 발판 맵으로 재진입할 때 새 효과 생성을 검증했다. 감찰관 이동은 1.8→3.6이며 공격 시간 배율·간격은 유지한다.
- 검증: Unity 6000.0.82f1 EditMode 68/68, PlayMode 35/35(감찰관·일반 적 이동·기존 숲/용암/테마), 순수 규칙 7/7. 실제 URP 렌더·XML·구체적인 재현/수정 기록은 `reports/InspectorMap_v2/README_KO.md`.
- 선행 변경 #585·#587·#573은 로컬 브랜치에 통합했으며 원격 병합하지 않았다. 전체 사냥꾼 맵 전환(#552), 장시간 직접 조작 플레이테스트·Windows 빌드는 이번 범위에서 실행하지 않았다.
>>>>>>> origin/develop
