# 사운드 전체 재점검과 추가 사운드 (#637)

2026-11-29, C(정원엽) 담당. 결정 문서: `Docs/MEETING_2026-11-26_27_통합정리.md` [27-12] 사운드 재점검, [27-21] 용암, [26] 발판, [27-22] 사망 슬로우, [27-26] 상점, [27-27] 환경 공격.
사운드 제작·조정은 C가 맡고, 다른 담당(A·B·D)은 재생 호출 지점만 남긴다. 이 문서는 현재 목록, 이번에 추가한 소리, 볼륨 점검 결과, 아직 연결하지 못한 호출 지점을 한곳에 모은다.

> **청취는 하지 못했다.** 아래 수치는 `sfx_manifest.json`의 측정값(RMS·Peak)과 코드 읽기로 확인한 것이다. 소리의 구분·거슬림·겹침은 사람이 직접 들어야 하며 맨 아래 "청취 확인 목록"에 적었다.

## 1. 재생 구조

모든 게임 효과음은 `SoulSfx`(`Scripts/Player/SoulSfx.cs`) 한 곳을 지나가고, 무엇을 언제 낼지는 `SoulSfxBindings`가 다른 시스템의 이벤트를 **읽기만 해서** 정한다.

| 규칙 | 값 | 비고 |
| --- | --- | --- |
| 동시 재생 | 최대 12개(`maxVoices`) | 가득 차면 새 소리는 건너뛴다. 재생 중인 꼬리를 끊지 않는다 |
| 같은 ID 반복 간격 | 0.14초 | 같은 소리가 한 프레임에 여러 번 요청돼도 한 번만 난다 |
| 겹칠 때 음량 | `÷ √(재생 중 개수 + 1)` | 많이 겹칠수록 새 소리가 작아진다 |
| 우선 재생 | `PlayPriority` | 보스 예고음·환경 공격 예고음만. 일반 전투음의 꼬리 하나를 끊고 들어간다 |
| 표시용(`presentation`) | UI·결과·빙의·상점·슬로우 | 정지(PAUSE) 중에도 재생. 전투 소리는 정지 중 재생 거부, 정지로 들어가면 재생 중이던 전투 소리를 끊는다 |
| 재시작·타이틀 | `RunResetRequested`·`Start` 상태에서 전체 정지 | 새 런에 지난 소리가 남지 않는다 |
| 최종 음량 | `masterVolume`(설정 에셋 0.9) × gain ÷ √(겹침) × `AudioListener.volume`(설정 효과음) | 고주파는 6kHz 저역 통과 |

뱅크를 지나지 않는 소리는 **BGM**(`BgmDirector`, 곡별 보정 `trackGains`)과 **환경음**(`SoulAmbientSfx`의 바람·나뭇잎 2개 AudioSource)뿐이다. 뱅크가 없을 때만 쓰는 대체 경로(`MenuCursor`·`ResultScreenView`·`SkillLossShatter`·`DropCollectionFeedback`의 자체 AudioSource)가 있고, 정상 실행에서는 뱅크를 쓴다.

## 2. 현재 사운드 목록(매니페스트 172행)

`Assets/_Project/Audio/sfx_manifest.csv`가 기준이다(ID·용도·길이·RMS·Peak·SHA-256). 미리듣기는 `Audio/preview.html`. 측정값은 모두 44.1kHz 모노 PCM16이다.

| 묶음 | 개수 | RMS 중앙값(dBFS) | RMS 범위 | Peak 최대 | 길이(초) | 연결 위치 |
| --- | --- | --- | --- | --- | --- | --- |
| ui (이동·확인·취소·Pause·Resume) | 5 | -22.5 | -25.6 ~ -22.5 | -7.5 | 0.14~0.32 | `MenuCursor`, `SoulSfx`(Pause·Resume), 상자 선택창 |
| result (클리어·게임 오버) | 2 | -25.8 | -27.5 ~ -24.0 | -7.5 | 1.70~2.20 | `ResultScreenView` |
| item (코인·물약) | 2 | -22.5 | -22.5 | -8.0 | 0.23~0.38 | `DropCollectionFeedback` → `SoulSfxBindings.DropSound` |
| skill.ui (획득·레벨업·교체·코인 보상·상실 2종) | 6 | -23.1 | -26.9 ~ -20.9 | -7.5 | 0.32~0.65 | `SoulSfxBindings.InventoryChanged`, `SkillLossShatter` |
| skill.cast (스킬 발동) | 20 | -27.8 | -31.1 ~ -22.6 | -10.5 | 0.70 | `AutoSkillBehaviour.SoundRequested` |
| skill.impact (스킬 명중) | 20 | -26.0 | -29.9 ~ -22.3 | -8.9 | 0.42 | 같음 |
| attack (기본 공격 5종) | 5 | -28.1 | -29.0 ~ -26.0 | -10.5 | 0.10~0.17 | `SoulAttack`·`BodyAttack`, 적 기본 공격 재사용 |
| impact (공통 타격·처치) | 6 | -25.7 | -26.0 ~ -21.4 | -7.5 | 0.18~0.38 | `CombatImpactFeedback` |
| player (피격·사망·빙의·이탈·붕괴·영혼 만료·스택 2종은 별도) | 7 | -26.7 | -28.5 ~ -26.0 | -7.5 | 0.25~0.90 | `SoulSfxBindings` |
| warning (붕괴·영혼 시간·보스 제한시간) | 3 | -23.4 | -23.4 ~ -23.3 | -7.5 | 0.65~0.70 | `SoulSfxBindings.Update` |
| status (기절·둔화·밀치기) | 3 | -24.9 | -25.2 ~ -22.2 | -7.5 | 0.30~0.35 | `SoulSfxBindings.Update` |
| step (육체·적·보스 발걸음) | 3 | -22.5 | -24.4 ~ -22.5 | -7.5 | 0.16~0.34 | `SoulSfxBindings`, `SoulEnemySfx` |
| mob / enemy (잡몹·적 사망) | 4 | -24.5 | -25.8 ~ -22.9 | -7.5 | 0.16~0.40 | `SoulEnemySfx` |
| boss (등장·기본 공격·피격·사망·보상·패턴 실행) | 27 | -26.0 | -30.3 ~ -22.5 | -7.5 | 0.30~5.65 | `SoulEnemySfx`, `BossPatternController`, `SoulSfxBindings` |
| boss.warning (패턴 예고) | 17 | -29.1 | -29.9 ~ -22.1 | -7.5 | 0.65~0.75 | `SoulEnemySfx`(우선 재생) |
| boss.hit (패턴 피격) | 18 | -23.7 | -26.6 ~ -20.1 | -7.5 | 0.20~0.60 | `SoulEnemySfx.PatternHit` |
| boss.action (도약 착지·입력 반전·맵 전환 3) | 5 | -22.1 | -27.5 ~ -18.1 | -8.9 | 0.30~1.50 | `BossAddedPatternPresentation`, `HunterMapChangePresentation` |
| hazard (보스 환경 공격 실행) | 3 | -24.6 | -26.0 ~ -24.5 | -7.5 | 0.38~0.68 | `BossHazardFeedback` |
| hazard.warning (환경 공격 예고) | 3 | -28.6 | -28.6 | -12.8 | 0.65~0.75 | `BossHazardFeedback`(우선 재생) |
| cinematic (진동·경보·필드·포탈·도주) | 5 | -27.7 | -28.6 ~ -27.3 | -7.5 | 0.25~2.00 | `SoulSfxBindings`, `BossArrivalSequence` |
| ambient (바람·나뭇잎) | 2 | -28.2 | -28.4 ~ -28.1 | -7.5 | 6.00~8.00 | `SoulAmbientSfx`(뱅크 밖 AudioSource) |
| **shop (이번 추가)** | 3 | -23.1 | -26.0 ~ -21.9 | -9.3 | 0.10~0.62 | `SoulSfxBindings` ← `QuickBuyShopView` |
| **map (이번 추가)** | 2 | -23.7 | -25.4 ~ -21.9 | -9.9 | 0.46~0.80 | `SoulSfxBindings` ← 용암·발판 |
| **death (이번 추가)** | 1 | -23.0 | -23.0 | -8.0 | 1.15 | `SoulSfxBindings` ← `GameFlow` 슬로모션 |

빙의 스택 소리 2종(`player.stack_levelup`·`player.stack_unlock`)은 매니페스트에 없는 별도 파일이다(#427). 위 표에는 넣지 않았다.

## 3. 이번 요청 항목별 정리: 이미 있는 소리와 새로 만든 소리

| 항목 | 회의 번호 | 기존 소리 | 이번에 한 일 | 재생 시점(호출 지점) |
| --- | --- | --- | --- | --- |
| 상점 열릴 때 | [27-26] | 없음 | `shop.open` 추가(0.42초, 딸깍 + 상승 두 음) | `QuickBuyShopView.Opened` (버튼·P 키 모두 같은 지점) |
| 상점 커서 올림 | [27-26] | 없음(`ui.move`는 메뉴용) | `shop.hover` 추가(0.10초, 작고 높은 틱) | `QuickBuyShopView.ProductHovered` |
| 상점 구매 | [27-26] | 코인 획득음 `item.coin`만 있음 | `shop.purchase` 추가(0.62초, 동전 두 번 + 낮은 확인 화음) | `QuickBuyShopView.Purchased` (구매 성공 때만) |
| 용암 치이익 | [27-21] | 없음 | `map.lava_sizzle` 추가(0.80초, 대역 제한 잡음 + 탁탁 + 기포) | `WardenLavaMap.PlayerDamagedByLava` (실제 용암 피해가 들어간 순간, 접촉 즉시 + 1초 간격). 돌 육체 면역·쉴드·정지 중에는 피해가 없으니 소리도 없다 |
| 발판 밟기 | [26] | 없음 | `map.plate_step` 추가(0.46초, 딸깍 + 쿵 + "어이쿠" 올라가는 경고음) | `InspectorObservationMap.PlateStepped` (발판이 작동한 순간 한 번) |
| 보스 환경 공격 | [27-27] | `hazard.*` 6종이 이미 있고 보스 쪽(`BossHazardFeedback`)에 연결돼 있다 | **새로 만들지 않음.** 상자 보상 일회용 환경 공격이 터질 때 같은 소리를 연결 | `PlayerEnvironmentAttack.Detonated` → 화로 불꽃 `hazard.furnace`, 감시 광선 `hazard.watch_beam`, 영혼 균열 `hazard.soul_rift` |
| 사망 슬로우 | [27-22] | `boss.death`·`player.death`는 있으나 슬로우용은 없음 | `death.slow` 추가(1.15초, 낮은 쿵 + 음높이가 내려가는 테이프 정지음 + 닫히는 필터) | `GameFlow.IsSlowMotionActive`가 꺼짐→켜짐이 되는 순간 한 번. 슬로우를 거는 곳(보스 처치 `BossDefeatSlowMotion`, 이후 D의 플레이어·보스 사망 연출)이 어디든 같은 소리가 난다 |
| 새 UI 소리 | — | 메뉴(`MenuCursor`)는 `ui.*` 있음. 보스 상자 환경 공격 선택창은 소리 없음 | 상자 선택창에 기존 `ui.move`·`ui.confirm`·`ui.cancel`을 메뉴와 같은 음량으로 연결(새 음원 없음) | `ChestSelectionController` 한 줄씩 5곳 |

### 아직 연결하지 못한 것(병합 뒤 연결)

| 대상 | 이유 | 연결에 필요한 것 |
| --- | --- | --- |
| 스킬 가득 참·버리기·취소·스킬 정보 팝업 소리 | PR #665(`SkillSelectionController`·`SkillInfoPopup`·`HUDController`)가 아직 미병합이고 `origin/develop`에 없는 UI다 | 병합 뒤 `ui.move`·`ui.confirm`·`ui.cancel` 재사용 호출을 UI 버튼 핸들러에 추가하거나 `SoulSfxBindings`에서 구독. 새 음원이 필요한지는 청취 후 결정 |
| 영혼 혼잣말 UI 표시 소리 | PR #650이 아직 미병합 | 표시 시점 이벤트가 생기면 알림음 여부를 정한다(없어도 됨) |
| 보스 맵 전환 포탈 | PR #666이 미병합. 포탈 외곽선 제거 뒤 `boss.action.map_*` 3종 연결은 그대로 유지된다 | 없음(확인만) |
| 용암 발바닥 불(#630, PR #659) | 표시 변경이며 소리는 이번 `map.lava_sizzle`이 같은 피해 이벤트를 쓴다 | 병합 뒤 두 표시가 같은 순간에 나는지 청취 |
| 환경 공격 **사용 시점**(예고) 소리 | `PlayerEnvironmentAttack`에는 예고 시작 이벤트가 없다. 터질 때(`Detonated`)만 연결했다 | 필요하면 `Use()` 성공 지점(`ShopSlotWiring`)에 예고 소리 호출 한 줄 |
| 상점 구매 실패(코인 부족 등) 소리 | `Purchased`는 성공 때만 온다. 실패 이벤트가 없다 | 필요하면 `PurchaseSelected`의 실패 분기에 `ui.cancel` 호출 한 줄 |
| 플레이어·보스 사망 슬로우 호출 | D가 연출을 만들고 A(플레이어)·B(보스)가 호출을 연결한다 [27-22] | `GameFlow.RequestSlowMotion`을 호출하면 소리는 자동으로 난다. 단 슬로우를 켠 프레임에 곧바로 게임 오버 상태로 바뀌면 슬로우가 지워지므로 소리가 나지 않는다(슬로우 동안 PLAY 상태를 유지해야 한다) |

## 4. 볼륨 균형 점검

### 4-1. #614·#615와 겹치는지

- #615는 **BGM 곡별 보정**(`BgmDirector.trackGains`)과 **효과음 `masterVolume` 0.65 → 0.9**만 바꿨다. 효과음 클립 자체의 수치는 바꾸지 않았다.
- 이번에 추가한 6종은 기존 효과음과 같은 뱅크·같은 `masterVolume`을 지나므로 BGM 보정과 겹치지 않는다. **이번 작업에서 `masterVolume`·`trackGains`는 바꾸지 않았다**(청취 없이 숫자만 건드리면 #615 보정과 이중으로 어긋난다).
- 확인할 점: `SoulSfxRig.prefab`의 `masterVolume`은 아직 0.65지만 `SoulSfx.Awake`가 `SoulSfxSettings.asset`(0.9)으로 덮어쓰므로 실제 값은 0.9다. 두 값이 다르게 보여 혼동하기 쉽다.
- **#615 후 남는 어긋남:** `SoulSfx.LegacyVolumeToBankGain`(×3)과 `×2` 배수들(`CombatImpactFeedback`·`SkillLossShatter`)은 `masterVolume` 0.65에서 청취로 맞춘 값이다. 0.9로 올라가면서 UI·결과·상실·피격 소리가 그때보다 약 +2.8dB(0.9 ÷ 0.65) 커졌고, `LegacyVolumeToBankGain` 주석의 "≈ volume × 1.95"는 지금 ≈ 2.7이다. 너무 크게 들리면 `LegacyVolumeToBankGain`을 3 → 약 2.2로 낮추면 된다(A·D 소유 파일이라 이번에는 바꾸지 않았다).

### 4-2. 측정값에서 보이는 편차

- RMS 범위는 -31.1 ~ -18.1dBFS(중앙값 약 -25.7), Peak는 대부분 -7.5dBFS로 맞춰져 있다. 새 소리 6종은 UI·아이템(-22.5)과 환경 소리(-24.6) 근처인 -26.0 ~ -21.9에 맞췄다.
- **큰 쪽:** `boss.action.input_reversal` -18.1(전체에서 가장 큼, 중앙값보다 약 7dB), `boss.shockwave_hit` -20.2, `skill.acquire`·`skill.level_up` -20.9. 보스 입력 반전은 한 번만 나지만 다른 보스 소리보다 확실히 크다. 청취 후 gain 조정 후보.
- **작은 쪽:** 자주 나는 스킬 발동음이 -31 ~ -30(`skill.knight.battle_roar` -31.1, `skill.mage.chain_lightning` -30.8, `skill.assassin.shadow_dash` -30.8, `skill.knight.sword_wave` -30.4)로, UI(-22.5)·스킬 획득(-20.9)보다 8~10dB 작다. 전투 중 가장 자주 들리는 소리라 묻히는지 확인이 필요하다. 보스 `homing_barrage`·`soul_bomb` 실행음도 -30 안팎이다.
- 같은 묶음 안의 편차가 큰 곳: `skill.cast`(-31.1 ~ -22.6), `boss`(-30.3 ~ -22.5), `boss.action`(-27.5 ~ -18.1).
- 자동 점검: `SoulSfxIssue637Tests`가 모든 클립이 RMS -33 ~ -17dBFS, Peak ≤ -7.4dBFS 안에 있고 새 소리가 UI·환경 소리 근처인지 확인한다. 이 숫자는 새 소리가 튀는 것만 막으며 청취 승인이 아니다.

### 4-3. 동시 재생

- 한 번에 겹칠 수 있는 최악 상황(보스전 + 용암 + 상점)에서도 뱅크가 12개로 막는다. 새 소리 중 전투 소리(`map.lava_sizzle`·`map.plate_step`·환경 공격)는 풀이 가득 차면 건너뛴다. 표시용 소리(`shop.*`·`death.slow`)도 풀이 가득 차면 건너뛰며 우선권은 없다.
- `map.lava_sizzle`은 1초 간격, `shop.hover`는 같은 프레임에 20번 요청돼도 한 번, 환경 공격은 한 번에 여러 곳이 터져도 같은 소리 한 번이다.
- 정지: 상점은 `PauseReason.Shop`으로 게임을 멈추므로 `shop.*`는 표시용으로 재생해 정지 중에도 들린다. 상점에 들어가면 재생 중이던 용암·발판 소리는 끊긴다.
- 새 런·타이틀: `SoulSfxBindings.ResetRun`이 슬로우 감시 상태를 지우고 뱅크가 전체 정지한다.

## 5. 호출 지점 요약(코드)

| 파일 | 변경 |
| --- | --- |
| `Scripts/Player/SoulSfxExtraIds.cs`(신규) | 새 ID 상수, 환경 공격 종류별 소리 매핑, 슬로우 시작 판정(순수 함수) |
| `Scripts/Player/SoulSfxBindings.cs` | 상점·용암·발판·환경 공격 구독과 슬로모션 감시 추가, `OnDestroy`에서 모두 해제 |
| `Scripts/UI/ChestSelectionController.cs` | 상자 선택창에 `ui.*` 재생 호출 5줄(열기·카드 이동·받기·실패·닫기). 흐름·상태는 바꾸지 않음 |
| `Audio/Resources/SoulSfx/{shop.open,shop.hover,shop.purchase,map.lava_sizzle,map.plate_step,death.slow}.wav(.meta)` | 새 음원 6종 |
| `Tools/Audio/build_issue637_sfx.py` | 6종 생성기(Python 3 + NumPy) |

## 6. 만든 방법

- 기존 방식 그대로 **자체 절차 합성**이다. 사인파·비정수배 배음·대역 제한 잡음·짧은 반사만 쓰고, 외부 샘플·녹음·다운로드 음원·음원 생성 모델은 쓰지 않았다. 외부 저작자 표시 의무가 없다. 크레딧 표기는 기존 `README_SFX.md`의 문구를 따른다.
- 재생성: `python Tools/Audio/build_issue637_sfx.py` (`--only <ID...>`로 일부만). 같은 ID는 같은 시드라 같은 파일이 나온다. 자기 6개 WAV·`.meta`와 매니페스트 행만 바꾸고 나머지는 보존한다. 이 실행에서 `preview.html`이 그동안 갱신되지 않았던 도약 착지 등 행까지 함께 갱신됐다.
- 규격: 44.1kHz·모노·PCM16, 시작·끝 샘플 0, 끝 페이드, Peak ≤ 0.42, 4kHz 초과 에너지 < 15%. `timbre_revision`은 `issue637-v1`.

## 7. 청취 확인 목록(NOT_RUN — 사람이 들어야 함)

1. **상점**: 열기·상품 올림·구매가 서로 구분되는지, `item.coin`(코인 획득)과 `shop.purchase`가 헷갈리지 않는지. 상점을 연 채 마우스를 훑을 때 `shop.hover`가 거슬리지 않는지. 열자마자 커서가 상품 위에 있을 때 `shop.open`과 `shop.hover`가 겹쳐 지저분하지 않은지.
2. **용암**: 걸어 들어갈 때 치이익이 맞는 느낌인지, 1초마다 반복돼도 거슬리지 않는지. 피해 틱과 어긋나지 않는지, 골렘(면역)에서 소리가 나지 않는지.
3. **발판**: 두 번째 보스 맵에서 발판을 연달아 밟을 때(발판을 아주 많이 늘리는 결정 [26]) 소리가 겹쳐 시끄럽지 않은지. 가속 3배·화면 흔들림과 같이 들어도 괜찮은지.
4. **환경 공격**: 상자에서 받은 환경 공격이 터질 때 `hazard.*`가 보스 환경 공격과 같은 소리라 위협으로 오해되지 않는지(플레이어가 쓰는 쪽인데 보스 공격과 같은 소리). 새 음원이 필요하면 알려 주세요.
5. **사망 슬로우**: 보스 처치 때 `boss.death`·`boss.reward`·`death.slow`가 한꺼번에 나도 뭉개지지 않는지, 1초 슬로우(0.3배)와 길이·분위기가 맞는지. 플레이어 사망 연출이 붙은 뒤에도 다시 확인.
6. **상자 선택창**: 카드 이동·선택·닫기 소리가 메뉴와 같은 크기로 들리는지.
7. **전체 볼륨 균형**: 4-2의 큰 쪽(`boss.action.input_reversal`)과 작은 쪽(스킬 발동음)이 전투 중 BGM(#615 보정 후) 위에서 적당한지, `LegacyVolumeToBankGain`을 낮출 필요가 있는지.
8. **동시 재생**: 15분 플레이 중 보스전 + 웨이브 + 용암 구간에서 소리가 끊기거나 중요한 소리(보스 예고)가 사라지지 않는지.
