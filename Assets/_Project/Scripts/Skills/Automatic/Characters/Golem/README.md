# 대지의 맥동 첫 구현

게임 규칙 §9.1 초기값을 사용한다. 주기 5초, 피해 Lv1 35 / Lv2 40.25 / Lv3 45.5 / Lv4 50.75 / Lv5 56, 반경 2.5→3.5, 발생 횟수 1/1/2/2/3회, 연속 발생 간격 0.4초, 밀쳐내기 요청 거리 1.0이다. 각 충격파는 현재 시전자 발밑에서 발생하며 같은 피해 수신자를 한 번씩 맞힌다. 여러 Collider는 중복 피해를 만들지 않는다. 다음 충격파는 이전과 같은 대상을 다시 맞힐 수 있다.

`GolemPulseSkill`의 Inventory·Source·Definition을 연결하고 Definition에 동봉 `Skill_GolemEarthPulse.asset`을 지정한다. 인벤토리에 같은 ID를 획득시킨다. 수치는 실제 소유 정의에서 읽는다. Target Layers는 상대 피해 수신자 레이어만 지정한다. Source는 PLAY·생존 판정 및 새 런 정리 요청을 담당하고 영혼 상태에서도 발동을 허용한다. Scene 배치는 D가 맡는다.

첫 충격파는 획득 뒤 전체 주기 5초가 지나야 발생한다. 한 시전의 피해·반경·횟수는 첫 발생 때 스냅샷으로 고정하며 레벨업은 다음 시전부터 적용한다. Pause·선택 화면에서는 연속 발생 간격·잔상도 멈춘다. 스킬 상실·비활성·새 런 요청은 연속 발생과 잔상을 즉시 지운다. 피해·밀쳐내기 수신 중 새 런이 시작되면 이전 대상 목록의 남은 피해를 중단한다.

기획에 명시되지 않은 시간 처리 정책: 긴 프레임은 추가 충격파를 한 번만 내고 초과 시간을 버린다. 렉 이후 여러 회를 한 프레임에 몰아 맞히지 않는다. 데이터 오류 보호용 발생 횟수 상한은 64이며 제공 에셋은 1~3이다.

## 밀쳐내기 연결 상태

이 작업은 C 소유 `ISkillKnockbackReceiver.TryKnockback(direction, distance)` 요청 계약까지 제공한다. 피해를 수락하고 살아 있는 대상의 같은 오브젝트 또는 부모에 활성 수신기가 있으면 방향을 정규화해 1.0 거리 요청을 보낸다. 수신기가 없거나 거부해도 피해는 취소되지 않는다. 시전자와 정확히 겹친 대상은 방향이 없으므로 피해만 준다. 사망 대상·피해 거부 대상에는 밀쳐내기를 요청하지 않는다.

**실제 EnemyBrain2D에는 이 계약의 수신기가 아직 없어 적이 실제로 밀려나지는 않는다.** B가 이동·충돌·AI 제어와 함께 수신 어댑터를 구현해야 한다. C는 상대 Rigidbody·Transform·이동 상태를 직접 변경하지 않는다. 플레이어 육체에 적용하려면 A의 PlayerStatusEffects를 호출하는 별도 어댑터가 필요하다. 적 스킬 발동·시간별 레벨 연결도 이번 범위 밖이다.

선택적으로 Pulse Ring에 이 스킬 전용 LineRenderer를 연결하면 반경을 32분할 원으로 표시한다. Material·색·폭은 렌더러에서 지정한다. Visual Duration 0.2초는 Inspector 조정 가능한 임시 연출값이다. 미연결이면 판정만 실행한다. 최종 이미지·사운드는 포함하지 않는다.

직접 확인: Lv1은 5초 뒤 반경 2.5 안 적에게 35 피해 한 번, Lv3은 45.5 피해를 0.4초 간격 두 번, Lv5는 반경 3.5에 56 피해 세 번이 적용되어야 한다. 범위 밖·사망·자기 자신은 제외한다. 중간 Pause·상실·재시작 시 연속 발생과 잔상 정리를 확인한다. 실제 밀쳐내기는 B 수신기 연결 후 별도로 검증한다.

검증: Editor 회귀 테스트를 제공한다. Unity 실행·실제 Scene 통합·육안·빌드는 상위 통합 작업에서 별도 기록한다.

## 리뷰 후속 범위 (2026-11-02)

이번 C PR은 피해·연속 맥동과 밀쳐내기 요청 계약까지로 한정한다. 실제 적 밀쳐내기 완성은 B 후속 작업이다. B 수신기는 EnemyBrain2D의 일반 이동과 밀쳐내기 우선순위, 장애물 충돌, MapBounds/MapBoundary 제한을 함께 검증해야 한다. 수신기 없이 피해만 적용되는 현재 상태를 밀쳐내기 완료로 간주하지 않는다.

사용자 확정으로 매 충격파에서 맵 영역 밖 중심의 대상은 피해와 밀쳐내기 요청 모두에서 제외한다. Source.TryGetPlayableArea의 월드 Rect를 충격파마다 한 번 읽으며 경계선 위 중심은 포함한다. Collider 일부가 맵 안에 걸쳐도 중심이 밖이면 제외한다. 반복 사이에 이동한 대상은 현재 위치로 다시 판정한다. PlayerAutoSkillSource의 Map Bounds를 연결하거나 같은 Scene에서 찾도록 둔다. 경계 정보를 제공하지 않는 테스트 Source는 기존 반경 판정을 유지한다.


## 추가 리뷰 대응 (2026-11-02)

#159의 외부 레벨·PlayerSkillDamageReceiver 연결은 적의 피해 판정까지만 해결한다. 플레이어 밀쳐내기에는 A PlayerStatusEffects/PlayerMovement로 전달하는 ISkillKnockbackReceiver 어댑터가 별도로 필요하다. 적 대상 수신기는 B가 EnemyBrain2D 이동·기절/둔화와의 우선순위 및 장애물·맵 경계를 처리한다. #148에 이동 API가 추가돼도 이 계약을 자동으로 구현하지 않는다.

이번 PR에서 실제 이동 어댑터는 후속으로 분리한다. C는 요청·피해·연속 발생만 소유하며, 수신기 미연결 상태를 밀쳐내기 완료로 표시하지 않는다. 육체는 받고 영혼은 받지 않는 기존 정책은 A가 유지한다.

## 거석 투척·진동 강하 (추가 2종)

두 스킬 모두 `AutoSkillBehaviour`의 동일한 소유 규칙을 사용한다. 플레이어는 Inventory·Source·Definition을 연결하고 해당 정의를 슬롯에 획득한다. 적은 Inventory를 비우고 `EnemyAutoSkillSource`와 같은 Definition을 연결한다. 적 Source는 실제 B 레벨 공급자의 1~3, 플레이어는 슬롯의 1~5를 읽는다. Target Layers는 상대 피해 수신자 레이어만 지정한다. A/B/D 소유 Scene·Prefab 및 HP·이동·정지 상태는 수정하지 않았다.

### 거석 투척

`BoulderThrowSkill`에 `Skill_GolemBoulderThrow.asset`을 연결한다. 4초마다 사거리 6 안의 유효 대상 위치를 가까운 순으로 캡처하고, 비행 시간이 지난 뒤 캡처 지점의 현재 대상에게 광역 피해를 준다. 이동한 원래 대상을 추적해 피해를 주지 않는다. 피해는 45/51.75/58.5/65.25/72, 반경은 1.2/1.35/1.5/1.65/1.8, 투척 수는 1/1/2/2/3이다. 각 바위는 별개의 범위 피해이므로 여러 착탄 범위에 걸친 대상은 여러 번 맞을 수 있다.

`Flight Duration` 0.4초는 기획에 없는 **임시 시간값**이다. Inspector에서 조정한다. 사용자 확정으로 대상이 투척 수보다 적으면 **있는 대상마다 1개씩만** 투척하며 같은 대상 위치를 반복 배분하지 않는다. 서로 다른 바위의 착탄 범위가 겹치면 각각 피해를 적용한다. 각 시전의 피해·반경·비행시간은 캡처되므로 도중 레벨업은 다음 시전부터 반영된다. 새 바위는 생성 프레임의 이전 deltaTime을 사용하지 않는다.

Source의 맵 Rect가 있으면 발사자와 목표 중심이 안에 있어야 한다. 경계선 중심은 포함한다. `MapBoundary` Collider를 가로지르는 경로는 제거하며 일반 Obstacle은 무시한다. 착탄 때도 현재 맵 Rect와 현재 피해 대상 중심을 다시 검사한다. 공용 투사체 Runner의 직선 접촉 피해와 달리 비행 중 일반 대상과 충돌하지 않고 착탄 범위만 판정한다.

### 진동 강하와 실제 이동 계약

사용자 확정 규칙은 **발동자 본체의 실제 도약**이다. `SeismicDiveSkill`에 `Skill_GolemSeismicDive.asset`을 지정하고, `Leap Receiver`에는 A/B가 제공하는 `ISkillLeapReceiver` 구현 MonoBehaviour를 넣는다. 8초마다 탐색 반경 5 안의 가장 가까운 유효 대상 위치로 `TryBeginLeap(destination, out operation)`을 요청한다. 성공한 operation의 `Advance(deltaTime, out landingPosition)`을 PLAY 중에만 호출한다. `Pending` 동안 피해가 없으며 `Landed`가 반환한 **실제 착지 위치**에서만 광역 피해와 기절을 요청한다. 취소는 `Cancelled`로 구분한다. **수신기 미연결·비활성·요청 거부 시 순간 이동이나 제자리 피해로 대체하지 않으며 강하가 발동하지 않는다.**

이동 operation은 A/B가 본체의 이동·충돌·경계·장애물·일반 이동과의 우선순위 및 실제 착지 판정을 소유한다. `Advance`는 전달된 deltaTime만 소비하며 별도 Update/코루틴으로 진행해 Pause를 무시하면 안 된다. C가 스킬 상실·비활성·새 런·Source 파괴에서 `Cancel()`을 호출하면 이전 이동을 정리해야 한다. C는 상대 Transform/Rigidbody를 직접 변경하지 않는다. 착지 위치가 비정상 값이거나 맵 밖이면 착지 피해를 거부한다. 도약 중 레벨업은 진행 중인 착지 수치에 영향을 주지 않는다.

착지 피해는 50/57.5/65/72.5/80, 범위 반경은 2/2.25/2.5/2.75/3, 기절은 1/1.25/1.5/1.75/2초다. 피해를 수락하고 살아 있는 대상의 같은 오브젝트/부모에서 활성 `ISkillStunReceiver.TryStun(seconds, source)`를 한 번 요청한다. 수신기 없음·거절은 이미 적용한 피해를 취소하지 않는다. 사망/피해 거부 대상에는 기절을 요청하지 않는다. 기절 면역·시간·이동/공격 중단은 A/B가 관리한다.

**현재 실제 A/B 도약 이동 어댑터는 후속이다.** B 적 기절은 C `EnemyStunSkillReceiver`가 기존 `EnemyStatusEffects.ApplyStun`에 전달하며 실제 부착이 필요하다. A 플레이어 기절은 C `PlayerStunSkillReceiver`가 A의 기존 `PlayerStatusEffects.ApplyStun`에 전달한다. 플레이어 루트에 해당 어댑터를 배치하는 실제 Scene 연결은 별도 후속이다. C operation 계약·가짜 수신기를 통한 착지/취소/정지 테스트 제공과 실제 게임 도약 검증 완료를 구분한다. A는 플레이어 육체의 이동·기절·영혼 면역을, B는 적 도약·충돌·상태이상 우선순위를, D는 Scene 배치·레이어·정지/재시작 연결을 담당한다. 전용 스킬 아트·바위 비행/도약 연출·소리도 후속이다.

### 직접 확인

1. 별도 테스트 환경에 상대 레이어 Collider + IDamageable, 플레이어 Inventory + Source, 각 스킬·공유 Definition을 연결한다. 처음에는 4초/8초 전체 주기가 지나야 발동한다.
2. 거석 Lv1은 캡처한 위치에 비행시간 뒤 45 피해, Lv5는 72 피해·반경 1.8·3개 투척을 확인한다. 비행 중 대상을 이동시켜 기존 위치의 다른 대상이 맞는지 확인한다.
3. A/B 실제 Leap Receiver를 연결한 뒤 진동 강하가 본체를 이동시키고 실제 착지에서만 피해·기절을 적용하는지 확인한다. 이동 거부/중단은 착지 피해가 없어야 한다. 미연결 상태로 강하가 보이지 않는 것은 계약상 의도다.
4. Pause/선택 화면에서는 비행·도약 operation 호출이 멈추고 재개 후 이어져야 한다. 스킬 상실·비활성·새 런에서는 바위와 도약 operation이 정리되어야 한다. 맵 밖 중심·자기 자신·잘못된 레이어·사망 대상 및 다중 Collider 중복을 확인한다.
5. 적은 Source 외부 Lv1/2/3에서 같은 Definition의 피해를 사용하고 플레이어 육체 교체/영혼 상태의 발동은 Source 정책을 따라야 한다.

Editor 회귀는 Lv1~5 데이터·지연 위치/피해·적 Lv1~3·Pause·Reset·상실·수신기 거절/취소·콜백 재진입·경계·다중 Collider·레벨업 스냅샷을 포함한다. PlayMode 회귀는 실제 disable·destroy·Source 파괴·수신기 비활성의 정리를 확인한다. Unity 실행 결과는 상위 통합 작업에서 기록한다. 실제 Main Scene·도약/기절 어댑터·육안/청취·15분·Profiler·빌드는 아직 검증하지 않았다.


## C 전용3종 구성 템플릿 (#161)

`GolemAutomaticSkills.prefab`은 해당 육체3종 Definition을 연결한 전용템플릿이다. **Inventory/Source는 비어 있고 Target Layers는0**으로 저장해 미배선상태에서 오발동하지 않는다. 플레이어 슬롯·PlayerAutoSkillSource 또는 적 EnemyAutoSkillSource(Inventory 없음)를 실제소유자 기준으로 주입하고, 상대레이어만 지정한다. 별도스킬오브젝트를 사용할 때 Source는 실제캐릭터루트다.

`BodySkillCandidates_Golem.asset`은 bodyId=`golem`의3종 원본후보 카탈로그다. D가 실제선택카탈로그에 통합한다. 공용 Scene·Player/Enemy Prefab은 바꾸지 않았다. 정식아트/사운드·메인실제플레이·장기Profiler·Windows빌드는 별도후속이다.

최신 develop에 B 상태이상 수신기가 병합되어 `EnemyStunSkillReceiver`도 제공한다. EnemyHealth 루트에 부착하면 B EnemyStatusEffects.ApplyStun로 전달하며, B의 생존·면역·중첩 규칙을 따른다. A/B 게임 코드는 변경하지 않는다. 실제 Scene/Enemy Prefab 부착은 D/B 배선 후속이다.

최종 자동검증: 최신 develop bce8eb9 + 12종 결합, Unity6000.0.82f1 Edit620/620·Play158/158 PASS(실패/스킵0), C#206개 바이트/GUID/asmdef PASS. 육체별 단독 재실행·Main실제플레이·육안/청취/Profiler/빌드는 NOT_RUN. XML·요약은 `/private/tmp/soulshift-eight-skills-1102`에 보관했다.

### 2026-11-03 C 실체 도약 연결

실제 `PlayerAutoSkillSource`/`EnemyAutoSkillSource`는 Leap Receiver가 비어 있을 때 C 통합 `SkillLeapAdapter`를 해석한다. 기존 이동 드라이버와 Rigidbody2D를 사용하며 요청 거부 시 타격하지 않는다. 벽을 고려한 착지 예정점을 먼저 구해 적 예고 중심으로 쓰고, 예고 중 장애물이 이동해 예정점이 달라지면 시전을 취소한다. 도약 중 새 장애물에 막혀도 예고 밖에서 타격하지 않고 취소한다. 실제 착지·취소/정지/몸 전환·수신부 검증과 Inspector 설정은 `SkillsIntegration/README.md`를 따른다. 공용 Scene·Prefab은 수정하지 않는다.

### 도약 수신 계약 — A/B 이동 담당

C는 `ISkillLeapReceiver.TryBeginLeap(destination, out operation)`을 요청하고 수락된 `ISkillLeapOperation`을 효과 진행 게이트로 호출한다. 새 시전이 기절·밀쳐내기·거리로 막혀도 이미 수락한 operation에는 `Advance`가 전달된다. 이동 담당은 도중 기절·밀쳐내기의 취소/착지 정책을 자신의 이동 시스템에서 판정하고 `Pending`/`Cancelled`/`Landed`로 보고한다. A/B 이동 시스템이 장기 소유하는 계약은 유지한다. 이 PR의 C 어댑터는 사용자 요청에 따른 실제 연결 구현이며 A/B의 별도 구현으로 교체할 수 있다.

- B(최호석): 적 본체 이동·벽/맵 경계·실제 착지 판정 수신기를 구현하고 적의 `SeismicDiveSkill.SetLeapReceiver(receiver)`에 연결한다.
- A(박채연): 플레이어 이동 수신기를 같은 계약으로 제공한다. D는 플레이어 전용 Prefab의 Leap Receiver 배선을 협의한다.
- `Advance`는 유한한 양수 deltaTime으로만 호출되며 공통 Pause 중에는 호출되지 않는다. 비활성화·스킬 상실·새 런·수신기 교체는 C가 `Cancel()`을 요청한다. `Cancel`은 반복 호출해도 안전해야 하고 이동 잠금·속도·이전 생명의 비동기 콜백을 정리해야 한다.
- `Landed`의 landingPosition은 요청 목적지가 아닌 **실제** 착지 좌표다. 착지 전 피해 없음, 취소 시 피해 없음, 착지 1회 피해·기절, Pause/재개, 죽음·풀 재사용·새 런·벽/맵 경계를 A/B 실제 이동 수신기로 검증한다.

현재 PR은 C SkillLeapAdapter를 제공한다. A/B가 관리하는 전용 이동 수신기로의 대체와 Main 배선·장기전투 검증은 후속이다. 담당자 동의를 받았다는 뜻은 아니며 리뷰에서 A/B 확인이 요청된 상태다.

## 가시 갑주 (#298, 2026-11-14)

- `GolemThornArmorSkill`(`PlayerDamageFilterSkill` 기반)은 `Skill_Golem_ThornArmor`로 **15초마다 5초 동안** 켜지는 자동 주기 효과다(상시 적용 아님, 01 §16). 발동 간격은 시작부터 다음 시작까지다. 켜진 동안 받는 피해 감소(`damage_reduction`, Lv1 20% → Lv10 40%)와 반사(`reflect_rate`, Lv1 30% → Lv10 100%)가 적용되며 두 값은 레벨마다 일정하게 증가한다. 켜진 순간의 수치가 그 효과가 끝날 때까지 유지된다.
- **감소**는 #363 피해 필터(Order 0)다. 불굴의 의지(Order -100)가 전부 막은 피해는 이 필터까지 오지 않는다.
- **반사**는 `IPlayerDamageNotifier.Damaged`(HP에 실제로 반영된 피해)에서만 일어나고, 기준은 **방어 전 원래 피해**(`PlayerDamageResult.OriginalAmount`)다. 그래서 불굴로 전부 막힌 피해·영혼 무적·정지 중 거부된 피해는 반사하지 않는다. 공격자가 없는 환경·바닥 피해(Source null)와 파괴된 공격자도 반사하지 않는다. 반사 피해는 `DamageInfo.IsReflected`를 달아 공격자(`IDamageable`, 자식 Source는 부모에서 찾음)에게만 가며 플레이어에게 되돌아오지 않는다.
- 직접 빙의(육체→다른 육체)하면 진행 중인 효과를 즉시 끝낸다(`AutoSkillSource.OwnerBodyToken` 변화로 감지). 영혼을 거치는 빙의는 끝내지 않는다. 스킬 상실·새 런·비활성화는 즉시 끝내고 공통 정지 중에는 지속시간이 흐르지 않는다. 영혼 상태에서도 주기·지속시간은 흐르지만 영혼은 피해를 받지 않는다.
- 플레이어 전용이라 `PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills`에 있고 적 공용 `GolemAutomaticSkills.prefab`에는 없다. 골렘 후보는 5종(`BodySkillCandidates_Golem`/`_All`)이다.
- 연출은 `Golem_ThornArmor_v1` 스프라이트를 플레이어를 따라다니는 임시 표시로 쓴다(`armorSprite`·`armorColor`·`armorVisualSize`는 Inspector). 반사 연출은 `Reflected(amount, attacker)` 이벤트를 구독해 붙이면 되며 아직 없다.
- 임시/미확인: 15/5초, 감소·반사 Lv1~10은 01 §16 확정값이지만 실전 밸런스는 플레이 후 조정한다. 반사가 보스에도 들어가는지·보스 투사체 공격자 정보(B)·Main Scene 실제 플레이·육안 연출·효과음은 미검증.
## 거석 폭주 (#299, 2026-11-10 결정 §16)

- `GolemBoulderRampageSkill` + `Skill_Golem_BoulderRampage`(Lv1~10). 30초마다 3초 동안 구르기: 현재 육체 이동 속도 ×1.5(Lv1)→×3(Lv10), 접촉 피해 10→30, 같은 적 재피해 간격 0.5초. 레벨 사이 값은 일정하게 증가한다. 아이콘은 대지의 맥동 것을 임시로 재사용한다.
- 데이터 키: `interval`, `duration`, `speed_multiplier`, `contact_damage`, `hit_interval`, `contact_radius`(0.6), `knockback_distance`(1.0). **접촉 반경과 밀쳐내기 거리는 정하지 않은 값이라 시험용 임시값**이며 에셋에서 조정한다.
- 이동은 A의 #364 연결 지점을 쓴다: `AutoSkillSource.TryBeginRoll/EndRoll` → `PlayerAutoSkillSource` → `PlayerMovement.BeginRoll`. WASD는 관성 없이 방향을 즉시 바꾸고, 벽·장애물(적 제외)에 닿으면 법선 기준으로 방향을 바꿔 계속 구른다. 맵 경계는 통과하지 않는다. 기절 중 이동은 멈추지만 3초는 계속 흐르며 풀리면 남은 시간 동안 다시 구른다. 피해는 평소처럼 받는다.
- 상실·새 런·인벤토리 초기화·비활성화·직접 빙의(`OwnerFormChanged`)에서 즉시 종료한다. 공통 정지 중에는 지속시간이 멈춘다. 적 시전자는 발동하지 않으며 적이 재사용하는 `GolemAutomaticSkills.prefab`이 아니라 `PlayerAutomaticSkills.prefab/PlayerOnlySkills`에 배치했다.
- 직접 확인: 골렘에 빙의해 거석 폭주를 고르고 30초 뒤 3초 동안 WASD로 즉시 방향이 바뀌며 빠르게 구르는지, 적에게 피해·밀쳐내기가 들어가는지(적 쪽 밀쳐내기 수신기 유무 확인), 벽에서 튕기는지, 기절 중 멈췄다 재개되는지, 직접 빙의·재시작 시 즉시 정상 이동인지 확인한다. 연출·소리는 없다.
