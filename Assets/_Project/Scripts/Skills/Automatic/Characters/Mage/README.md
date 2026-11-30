# 연쇄 번개 첫 구현

게임 규칙 §9.1 초기값을 사용하는 자동 발동 스킬이다. 주기 3초, 첫 대상 탐색 반경 4, 첫 피해 Lv1 20 → Lv5 32, 전이 거리 2.5 → 3.5, 전이당 피해 ×0.9를 적용한다. 한 번의 시전에 같은 피해 수신자는 다시 맞지 않는다. Collider가 여러 개여도 한 대상으로 계산한다.

`MageChainLightningSkill`의 Inventory·Source·Definition을 연결한다. Definition에는 동봉 `Skill_MageChainLightning.asset`을 지정하고 인벤토리에 같은 ID의 스킬을 획득시킨다. 실제 수치는 인벤토리에 저장된 정의를 읽으므로 같은 ID의 다른 에셋이 수치를 바꾸지 않는다. Target Layers는 상대 팀의 피해 대상 레이어만 지정한다. 공통 Source가 PLAY·생존 여부를 판단하며, 영혼 상태에서도 발동할 수 있다. Scene 배치는 D가 연결한다.

자동 발동은 획득 후 전체 주기 3초가 지나야 시작한다. 별도 키 입력은 없다. 선택·Pause 중에는 주기와 잔상 시간이 멈춘다. 스킬 상실·비활성·새 런 요청은 잔상을 즉시 지운다. 피해 처리 도중 초기화나 스킬 상실이 발생하면 남은 전이를 중단한다.

선택 사항으로 이 스킬 전용 LineRenderer를 Lightning Line에 연결하면 짧은 선으로 경로를 보여 준다. Material·색·폭은 해당 렌더러에서 설정한다. Visual Duration의 0.12초는 기획에 없는 임시 연출값이며 Inspector에서 바꿀 수 있다. 미지정 시 피해는 적용되고 선은 표시하지 않는다. 최종 아트·음향은 포함하지 않는다.

정책 해석: 기획의 전이 2→6회는 **첫 타격 뒤 추가 이동 횟수**로 해석했다. 따라서 최대 피격 대상은 Lv1 3명 → Lv5 7명이다. 2026-11-02 사용자가 확정했으며 `jump_count`는 추가 전이 횟수다. 전이마다 가장 가까운 아직 맞지 않은 대상을 선택한다. 피해 수신기가 피해 요청을 거부해도 해당 대상을 방문한 것으로 계산하고 다음 전이를 진행한다. 이것은 면역 대상에게 재요청을 반복하지 않기 위한 구현 정책이다. 데이터 오류 보호용 전이 상한은 64이며 제공 에셋은 2~6이다. 실제 적 스킬 연결·적 레벨 시간표는 이 작업 범위 밖이다.

직접 확인: Lv1로 획득 후 가까운 적과 2.5 이내 간격의 적을 배치하여 20→18→16.2 피해를 확인한다. Lv5는 32부터 시작해 최대 6번 전이한다. 범위 밖·사망·자기 자신·이미 맞은 대상은 선택하지 않아야 한다. Pause 중 정지, 스킬 상실과 재시작 시 남은 선 제거를 확인한다.

검증: Editor 회귀 테스트를 포함한다. Unity 실행·실제 Scene 통합·육안·빌드는 상위 통합 작업에서 별도로 기록한다.

## 리뷰 확인 및 맵 경계 확정 (2026-11-02)

전이 횟수는 사용자 확정(2026-11-02)에 따라 첫 타격 후 추가 이동 횟수로 센다.

사용자 확정으로 첫 타격과 모든 전이에서 맵 영역 밖 중심의 대상을 제외한다. Source.TryGetPlayableArea의 월드 Rect를 시전당 한 번 읽으며, 경계선 위 중심은 포함한다. 맵 밖 후보는 전이 횟수에 넣지 않고 다음 유효 후보를 찾는다. Collider 일부가 맵 안에 걸쳐도 중심이 밖이면 타격하지 않는다. PlayerAutoSkillSource의 Map Bounds를 연결하거나 같은 Scene에서 찾도록 둔다. 경계 정보를 제공하지 않는 테스트 Source는 기존 반경 판정을 유지한다.


## 추가 리뷰 대응 (2026-11-02)

#159를 적용하면 슬롯 없이 적 Source의 현재 레벨로 동일 정의를 사용할 수 있다. 플레이어 타격에는 PlayerSkillDamageReceiver 설치와 Player 전용 Target Layers가 필요하며 실제 부착은 A/B/D 연결 후속이다.

전이 2~6회는 현재 코드에서 첫 타격 뒤 추가 횟수(최대 총3~7명)다. 2026-11-02 사용자 정원엽이 이 해석을 확정했다. 이전 기획 확인 대기는 해소됐으며 기존 코드·정의·회귀가 이 규칙과 일치하므로 수치는 변경하지 않는다. 영역 밖 중심은 사용자 결정에 따라 첫 타격/매 전이에서 제외한다. 영역 밖 후보는 전이 횟수를 소비하지 않는다.

## 떠도는 불씨·서리 지대 (2026-11-02)

`MageWanderingEmbersSkill`과 `MageFrostFieldSkill`에 각각 동봉 `Skill_MageWanderingEmbers.asset`, `Skill_MageFrostField.asset`을 지정한다. Inventory·Source·Target Layers 연결은 연쇄 번개와 같다. 플레이어는 보유 슬롯 Lv1~5, 적은 #159의 외부 Source Lv1~3을 읽으며 동일 에셋을 공유한다. 새 육체로 바꾸어도 슬롯이 남아 있으면 계속 발동하고, 영혼 상태의 발동 허용은 Source가 판단한다. C 스킬이 HP·플레이어 상태·공통 정지를 별도로 관리하지 않는다.

### 떠도는 불씨

5초마다 불씨 1/1/2/2/3개를 생성한다. 각 불씨는 6초 동안 유지되고 주변 유효 대상을 찾아 접근한 뒤 폭발한다. 폭발 피해는 Lv1~5 30/34.5/39/43.5/48, 반경은 1.0/1.15/1.3/1.45/1.6이다. 생성 당시 피해·반경·수명을 저장하므로 레벨이 올라가도 이미 생성한 불씨 수치는 바뀌지 않는다. 목표가 없으면 생성 위치 주변을 떠돌고 수명이 끝나면 폭발 없이 사라진다. 긴 프레임에서도 이동 구간을 훑어 지나친 대상을 감지한다. 일반 장애물은 막지 않으며 맵 Rect 경계 또는 MapBoundary에 닿으면 폭발 없이 제거한다. 맵 밖 중심의 대상은 탐색·폭발에서 제외한다.

떠도는 불씨는 플레이어를 따라다닌다(#635, 회의 [27-9]). 스킬 쿨타임마다 불씨가 플레이어 주변에 새로 생성되고, 대상이 없으면 매 프레임 `Source.transform`의 현재 위치 주변을 돌며 따라간다. 소유자(플레이어, 적 마법사면 그 적) 위치 기준 반경 5(Search Radius, 마법사 기본 스킬 반경과 같음) 안에서 대상을 발견하면 날아가 타격하고 폭발한 뒤 사라진다. 쫓던 대상이 소유자 기준 반경 밖으로 나가면 추적을 포기하고 따라가기로 복귀한다. 적 마법사(`Enemy_Mage`)도 같은 스킬을 쓰므로 적 불씨는 적 마법사를 따라다니다 플레이어를 발견하면 날아간다(의도된 동작). 대상을 못 찾으면 lifetime이 끝날 때 폭발 없이 사라진다. 플레이 영역이 있으면 따라가는 목적지를 영역 안으로 맞춰 벽에 붙은 플레이어를 따라가다 사라지지 않게 하며, 대상을 쫓는 중 영역 밖이나 MapBoundary에 막힌 불씨는 기존처럼 폭발 없이 사라지고, 따라가는 중 경계에 닿은 불씨는 사라지지 않고 그 자리에 멈춘다.

기획에 없는 이동값은 Inspector의 **Temporary movement tuning**으로 분리했다. Move Speed 3(추적 속도), Contact Radius 0.2, Wander Radius 0.75(플레이어 주변 거리), Wander Degrees Per Second 90, Follow Speed 5(따라가는 속도), Max Follow Distance 3(대상이 없을 때 플레이어에게서 벗어날 수 있는 최대 거리)는 모두 임시값이며 플레이테스트 후 바꿀 수 있다. Search Radius 5는 확정값이다. Search Radius 밖 대상은 추적하지 않는다. Ember Sprite가 있으면 스킬 전용 월드 SpriteRenderer를 생성하고 종료·초기화 때 정리한다. 없으면 피해 판정만 수행한다. Ember Color도 임시 연출값이다.

직접 확인: Lv1 획득 후 5초 기다려 생성된 불씨가 적에게 접근해 30 피해를 주는지 확인한다. Lv3/5에서는 2/3개가 생기며 각각 독립 폭발한다. 대상 없이 6초가 지나면 해당 불씨가 사라져야 한다. Pause 중 이동·수명이 멈추고, 스킬 상실·disable·새 런 요청 시 전부 정리되는지 확인한다.

### 서리 지대

**플레이어 사용분 개정 (2026-11-15, #429·AD-FZ01):** 플레이어(적이 아닌 시전자)는 7.5초마다 주변 적 유무와 상관없이 **시전 순간 플레이어 위치에 지대 1개**를 만들고 그 자리에 고정한다(플레이어가 움직여도 따라오지 않음). 지대 개수 성장은 반경 성장으로 대체해 반경이 Lv1 2.5 → Lv10 4(레벨당 약 0.167)로 커지며, 정의 에셋 플레이어 `levels`에는 `field_count`·`search_radius`를 두지 않는다. 틱당 피해·둔화율·지속시간은 #289 적용값 그대로이고 지속(3~5초)이 주기(7.5초)보다 짧아 지대가 겹치지 않는다. 시전 위치가 `TryGetPlayableArea` 밖이면 시전하지 않고, 틱마다 맵 밖 대상은 제외하는 기존 규칙은 같다. **적 마법사(`IsEnemyCaster`)는 아래 이력 규칙(`enemyLevels`, 유효 대상 위치·지대 1/1/2개·반경 1.5~1.8·탐색 반경 5)을 그대로 쓴다.**

아래 문단은 적 마법사 규칙과 지대 공통 동작(tick·둔화·정리)이며, 플레이어에게는 "대상 위치" 대신 위의 "플레이어 위치"를 적용한다.

6초마다 유효 대상 위치에 지대 1/1/2/2/3개를 만든다. 시전 시 가장 가까운 서로 다른 대상을 선택하고 **시전 위치에 고정**되며 대상을 따라가지 않는다. 반경 1.5→2.1, 지속 3→5초, 0.5초마다 피해 10→16, 둔화 30→50%를 레벨별로 적용한다. 탐색 반경 5는 기획에 없으므로 정의 에셋 `search_radius`에 분리한 임시값이다. 2026-11-02 사용자 확정: 대상마다 지대 1개만 생성하며, 대상이 지대 수보다 적으면 부족분을 반복 생성하지 않는다. 서로 다른 지대가 겹치면 각 지대 피해를 각각 받는다. 각 지대 한 tick에서는 다중 Collider를 한 대상으로 센다.

첫 피해는 생성 0.5초 뒤 발생하고 수명 마지막 0.5초 경계까지 포함한다(Lv1은 6회). 긴 프레임은 그 사이의 tick을 순서대로 처리한다. 지대의 피해·크기·수명·둔화는 생성 시점 값을 사용한다. 움직여 맵 밖으로 나간 대상은 이후 tick에서도 피해·둔화를 받지 않는다.

둔화는 피해를 수락한 살아 있는 대상의 선택적 `ISkillSlowReceiver.TryApplySkillSlow(speedMultiplier, seconds, source)`에 요청한다. 30% 둔화는 multiplier=0.7이다. 매 tick에서 다음 tick 또는 지대 종료까지의 시간(최대 0.5초)을 요청하며 마지막 종료 tick에는 잔여 둔화를 남기지 않는다. 긴 프레임의 과거 tick은 해당 tick 이후 이미 지난 프레임 시간을 빼고 현재 시점에 남은 둔화 시간만 요청한다. 예를 들어 Lv1에서 2.9초를 한 번에 진행하면 마지막 0.1초만 요청하고, 3초를 한 번에 진행해 지대가 끝나면 과거 둔화를 새로 요청하지 않는다. receiver가 없거나 거절해도 이미 적용한 피해를 취소하지 않는다. 실제 A/B 상태이상·중첩·영혼 면역은 상대 수신기가 관리한다. C 소유 `SkillsIntegration/PlayerSlowSkillReceiver`가 A의 `PlayerStatusEffects.ApplySlow`로 전달하는 어댑터를 제공한다. 플레이어 피해 루트(또는 같은 피해 수신기의 부모 경로)에 추가하고 Status 참조를 연결한다. 기존 A 수신기가 영혼·무적·중첩 정책을 판정한다. C EnemySlowSkillReceiver도 B EnemyStatusEffects.ApplySlow에 전달하며, 실제 부착은 D/B 후속이다. 이 PR은 상대 이동 코드를 수정하거나 어댑터를 자동 부착하지 않는다. 수신기 요청과 피해 처리에서 새 런 초기화/스킬 상실이 발생하면 남은 타격을 중단한다. Field Sprite를 연결하면 지대 크기에 맞춘 선택적 월드 표시를 생성한다.

직접 확인: Lv1을 획득하고 반경 5 이내 적을 두어 6초 뒤 지대가 생기는지 확인한다. 적을 지대 밖으로 이동시켜 피해가 멈추는지, 고정 위치가 유지되는지 확인한다. 수신기 연결 후 0.7 이동 배율 요청·Pause 정지·3초 뒤 지대 소멸·새 런 즉시 정리를 확인한다.

검증 파일: `Tests/MageRemainingSkillsTests.cs`는 5레벨 수치·피해, 적 외부 Lv1~3, 범위/수명/tick, 다중 Collider, 경계, 정지·초기화·상실, 콜백 재진입, 둔화 거절·수신기 누락을 다룬다. `Tests/Runtime/MageRemainingLifecycleTests.cs`는 실제 PlayMode의 disable/재활성·Source 파괴·정지 중 초기화를 다룬다. Unity 실행 결과는 상위 통합 검증 후 기록한다. 공용 Scene/Prefab 배치·최종 아트/사운드·플레이어 둔화 어댑터 실제 배치·B 적 둔화 어댑터 연결·육안·장기 Profiler·빌드는 별도 후속이다.


## C 전용3종 구성 템플릿 (#161)

`MageAutomaticSkills.prefab`은 해당 육체3종 Definition을 연결한 전용템플릿이다. **Inventory/Source는 비어 있고 Target Layers는0**으로 저장해 미배선상태에서 오발동하지 않는다. 플레이어 슬롯·PlayerAutoSkillSource 또는 적 EnemyAutoSkillSource(Inventory 없음)를 실제소유자 기준으로 주입하고, 상대레이어만 지정한다. 별도스킬오브젝트를 사용할 때 Source는 실제캐릭터루트다.

`BodySkillCandidates_Mage.asset`은 bodyId=`mage`의3종 원본후보 카탈로그다. D가 실제선택카탈로그에 통합한다. 공용 Scene·Player/Enemy Prefab은 바꾸지 않았다. 정식아트/사운드·메인실제플레이·장기Profiler·Windows빌드는 별도후속이다.

최신 develop에 B 상태이상 수신기가 병합되어 `EnemySlowSkillReceiver`도 제공한다. EnemyHealth 루트에 부착하면 B EnemyStatusEffects.ApplySlow로 전달하며, B의 생존·면역·중첩 규칙을 따른다. A/B 게임 코드는 변경하지 않는다. 실제 Scene/Enemy Prefab 부착은 D/B 배선 후속이다.

최종 자동검증: 최신 develop bce8eb9 + 12종 결합, Unity6000.0.82f1 Edit620/620·Play158/158 PASS(실패/스킵0), C#206개 바이트/GUID/asmdef PASS. 육체별 단독 재실행·Main실제플레이·육안/청취/Profiler/빌드는 NOT_RUN. XML·요약은 `/private/tmp/soulshift-eight-skills-1102`에 보관했다.

## 회복 장막 (#294, 2026-11-09)

`MageHealVeilSkill`에 `Skill_MageHealVeil.asset`(ID `mage.heal_veil`)을 지정한다. 적 설치기가 재사용하는 `MageAutomaticSkills.prefab`에는 넣지 않고, 플레이어 전용 `PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills` 자식에 두었다. `AutoSkillSetBinding`이 자식 전체를 연결하므로 Main에는 추가 배치가 필요 없다. 마법사 후보 카탈로그와 전체 카탈로그에도 네 번째 후보로 추가했다.

- 대상: 플레이어 본인만. 장막은 플레이어를 따라다니고, 지속시간 동안 1초마다 `AutoSkillSource.TryHealOwner`를 호출한다. 실제 회복은 `PlayerAutoSkillSource`가 A의 `PlayerStateController.Heal`로 전달한다. HP·최대 HP 상한·영혼/정지/게임오버 거부는 A가 판단하며 C는 HP를 따로 관리하지 않는다.
- 영혼 상태에서도 장막은 발동·유지되며 회복 요청만 거부된다. 빙의하면 남은 시간 동안 새 육체가 회복된다.
- 장막은 1개만 존재한다. 재발동 시 지속시간·레벨 수치를 갱신하고 진행 중인 tick 시간은 유지한다. 펼친 장막은 생성 당시 수치를 쓰므로 레벨업은 다음 발동부터 반영된다.
- 정지 중 멈추고, 스킬 상실·새 런·비활성화에서 즉시 제거된다. 적 시전자(`IsEnemyCaster`)는 발동하지 않으며, 적 설치기의 허용 ID 목록에도 넣지 않는다.
- 레벨 데이터 키: `interval`, `duration`, `tick_interval`, `heal`, `radius`(표시 반경). 피해 키가 없으므로 공통 스케줄러의 `RequiresDamage`를 끈다. Lv1~10 수치표는 01 §9.2 회복 장막 결정을 따른다(시험용 초기값).
- 연출: 플레이어 전용 `PlayerAutomaticSkills.prefab`의 Veil Sprite에 `Art/SkillVfx/Mage_HealVeil/Mage_HealVeil_v2.png`, 실제 스킬 정의의 Icon에 `Art/UI/SkillSelection/SoulUI_SkillIcon_Mage_HealVeil_v2.png`를 연결했다. Veil Color로 투명도를 조정한다. 효과음은 #284 범위다.

직접 확인: 마법사에 빙의해 회복 장막을 고르고 피해를 입은 뒤 15초 기다리면 초록 원이 플레이어를 따라다니며 1초마다 HP 2씩 4회 회복된다. 최대 HP에서 멈추는지, 영혼일 때 원은 남지만 HP가 바뀌지 않는지, ESC·선택 화면에서 원과 회복이 멈추는지, 재시작 시 원이 사라지는지 확인한다.


## 정신 지배 (#295, 2026-11-14)

`MageMindControlSkill`에 `Skill_MageMindControl.asset`(ID `mage.mind_control`)을 지정한다. 적 설치기가 재사용하는 `MageAutomaticSkills.prefab`에는 넣지 않고, 플레이어 전용 `PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills`에 두었다. 마법사 후보 카탈로그와 전체 카탈로그에 다섯 번째 후보로 추가했다.

- 발동 간격 20초, 지속 5초, 화면 안 잡몹 `ratio` 10% → 100%(Lv1→10 균등). 데이터 키는 `interval`, `duration`, `ratio`이며 피해 키가 없어 `RequiresDamage`를 끈다.
- 대상: 현재 화면(`AutoSkillSource.TryGetVisibleArea`) 안에서 B의 `IEnemyAllyConversion`을 가진 전환 가능 대상(`CanMindControl`: 잡몹만)을 무작위로 `올림(ratio × 후보 수)`마리(후보가 있으면 최소 1) 아군으로 전환한다. 거부(상한·면역)되면 다음 후보로 넘어간다.
- 재발동은 이전 전환을 풀고 새로 고른다. 종료·상실·새 런·비활성화 때 이 스킬 출처의 전환만 해제한다. 정지 중 멈춘다. 적 시전자는 발동하지 않는다.
- 아군 표시(`markSprite`)는 `Art/SkillVfx/Mage_MindControl/Mage_MindControl_v1.png`, 크기·높이는 Inspector의 임시 값이다.
- 아군의 행동(적·보스 공격)과 적의 아군 공격은 B/A 후속이다.

직접 확인: 마법사에 빙의해 정신 지배를 고르고 20초 기다리면 화면 안 그림자 잡몹 일부가 5초 동안 플레이어를 공격하지 않고 표시가 붙어야 한다. 일반 적·보스는 전환되지 않는지, 정지·영혼 전환·상실·재시작에서 표시와 아군 상태가 남지 않는지 확인한다.
