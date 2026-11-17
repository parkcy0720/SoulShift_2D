# 검기 파동 — 첫 자동 발동 스킬

- `KnightWaveSkill`에 공통 기반의 inventory/source/definition을 연결하고 Definition에는 `Skill_Knight_SwordWave`를 지정한다. Target Layers에는 적의 피해 Collider 레이어를 지정한다. 인벤토리에 이 정의를 획득하면 3초 후 첫 발사하며, 이후 3초마다 주변의 가장 가까운 생존 대상 방향으로 발사한다.
- 피해는 Lv1 30 → Lv5 48, 사거리 6, 검기 폭 0.6 → 1.0, 발사 수 1/1/2/2/3이다. 관통 제한은 없다. 각 투사체는 같은 피해 대상을 여러 Collider나 여러 프레임에 걸쳐 중복 타격하지 않는다.
- **기획 미정 임시값**: 탐색 반경 6, 이동 속도 8유닛/초, 추가 검기 부채꼴 전체 각도 20도, 동시 발사 방식. 첫 검기는 항상 선택 대상 방향을 향하고, 2발이면 중심/+10도, 3발이면 중심/+10도/-10도이다. Inspector 값으로 분리했다. 기획 확정이나 밸런스 합의를 대신하지 않는다.
- Sprite는 선택 사항이다. 미지정이면 피해 판정만 실행한다. 지정하면 월드 공간 SpriteRenderer를 만들며, 색·정렬 순서는 Inspector로 조정한다. 최종 아트·사운드는 후속이다.
- 공통 source가 정지하면 발사 주기와 비행을 함께 멈춘다. 스킬 상실·비활성화·새 런 초기화는 남은 투사체를 제거한다. 육체 직접 전환과 영혼 상태는 source의 허용 상태를 따른다.
- 직접 확인: 정의 획득 후 적 둘을 같은 방향에 놓고 관통 피해 확인 → Lv3·Lv5 발사 수 확인 → Pause 중 비행/주기 정지 확인 → 스킬 상실·새 런 때 남은 비행 제거 확인. 메인 Scene 배치는 D 후속이며 공용 Scene/Prefab은 수정하지 않았다.
- `SkillProjectileRunner`는 `Launch`/`Step`/`Clear`/`Dispose`를 제공한다. `width`는 충돌 지름, `maxTargets <= 0`은 무제한 관통이다. `Step` 자체는 pause를 판단하지 않으므로 공통 기반의 허용된 step에서만 호출한다.


## 추가 리뷰 대응 (2026-11-02)

#134 이후 #159를 함께 적용하면 같은 스킬을 적도 사용할 수 있다. Inventory는 비우고 EnemyAutoSkillSource·동일 정의를 지정하며 Target Layers는 Player 전용 마스크로 제한한다. 실제 Player 피해 어댑터 설치는 A/D 협의 후 진행한다. 적의 최근접 목표 검색이 아군을 잡지 않는지 B가 확인한다.

TBD: Projectile Speed 8, Fan Angle 20도(추가 발사 ±10도), 탐색 반경은 Inspector 초기값이며 최종 밸런스 합의가 아니다. 테스트에서 Lv1/3/5 명중을 확인한 것과 실제 속도·각도 체감 검증은 구분한다.

## 추가 2종: 유령 검진·낙검의 비 (2026-11-02)

- `OrbitingSwordsSkill`은 상시 공전하며 모든 검이 대상별 0.8초 재피격 제한을 공유한다. Lv1~5 검 1~5개, 반경 1.5~2.5, 피해20~32, 180도/초. 프레임 사이 공전 궤적도 검사한다. 긴 프레임에는 대상당 최대 한 번 피해를 요청하고 누락 시간을 소급 다중 타격하지 않는다.
- `bladeHitRadius=0.25`는 기획에 없는 임시 검 충돌 반경으로 Inspector에서 조정한다. 대상의 피해 수신 컴포넌트 중심과 검 궤적 사이 거리로 접촉을 판정한다.
- `FallingSwordsSkill`은 4초마다 탐색반경5 안 가까운 서로 다른 대상 2/2/3/3/4개 위치에 즉시 낙검한다. 피해35/40.25/45.5/50.75/56, 반경0.8~1.2. 낙검의 지연·비행 연출 수치는 기획에 없어 추가하지 않았다.
- 사용자 확정: 대상이 적으면 있는 대상마다 한 개만 생성하고 남은 수는 반복하지 않는다. 낙검 범위가 겹치면 각 검 피해를 별도로 적용한다. 여러 Collider가 한 수신기에 연결된 것은 검 하나당 한 번만 적용한다.
- Source의 맵 Rect를 제공하면 경계선은 포함하고 영역 밖 대상 중심은 제외한다. 장애물은 공격을 막지 않는다.
- 두 스킬 모두 플레이어 Inventory Lv1~5, `EnemyAutoSkillSource`의 외부 Lv1~3에서 동일 Definition을 쓴다. 직접 육체 전환은 유지하고, 스킬 상실·비활성·새 런 Reset은 공전 각도와 재피격 기록을 정리한다. Pause 중 각도·시간은 진행하지 않는다.

### 연결 및 직접 확인

C 전용 `KnightAutomaticSkills.prefab`은 3종 Definition을 연결한 구성 템플릿이다. Source/Inventory를 실제 소유자에 맞춰 연결하고, 초기값0인 Target Layers를 상대 레이어로 설정해야 동작한다. `BodySkillCandidates_Knight.asset`은 기사3종 원본 후보이며 D 선택 세션의 카탈로그에 통합한다. 공용 Scene·Player/Enemy Prefab은 수정하지 않았다.

1. Player 루트의 C 스킬 컴포넌트에서 Inventory와 PlayerAutoSkillSource를 지정하고 각 Definition을 연결한다. 자동 스킬 GameObject를 별도로 두면 Source는 플레이어 루트를 지정한다.
2. 적은 Inventory를 비우고 EnemyAutoSkillSource를 지정한다. Player 쪽 Collider 루트의 PlayerSkillDamageReceiver와 Target Layers(Player 전용)를 연결한다. 플레이어 스킬은 적 레이어만 선택한다.
3. 각 레벨을 지급해 공전검 수/반경/피해·같은 적0.8초 제한, 낙검2/3/4개·범위중첩을 확인한다. 스킬을 지급하지 않으면 발동하지 않는다.
4. 정지 후 공전이 멈추는지, 재개·직접육체전환에서 유지되는지, 영혼전환으로 해당스킬 상실시 멈추는지 확인한다. 영혼 상태에 남은 스킬은 계속 발동한다.
5. 새 런에서 Source.RequestReset을 호출하고 이전 각도/재피격 기록/피해가 남지 않는지 확인한다.

실제 Main Scene·15분 플레이·육안·아트·효과음·장기 Profiler·Windows 빌드는 이번 자동 테스트와 별도이며 미검증이다. 검진·낙검의 정식 표시 연출은 후속이다.

최종 자동검증: 최신 develop bce8eb9 + 12종 결합, Unity6000.0.82f1 Edit620/620·Play158/158 PASS(실패/스킵0), C#206개 바이트/GUID/asmdef PASS. 육체별 단독 재실행·Main실제플레이·육안/청취/Profiler/빌드는 NOT_RUN. XML·요약은 `/private/tmp/soulshift-eight-skills-1102`에 보관했다.

## 전장의 포효 (#293, 2026-11-14 개정: 01 §16)

`KnightBattleRoarSkill`에 `Skill_Knight_BattleRoar.asset`(ID `knight.battle_roar`)을 지정한다. 적 설치기가 재사용하는 `KnightAutomaticSkills.prefab`에는 넣지 않고, 플레이어 전용 `PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills` 자식에 두었다. `AutoSkillSetBinding`이 자식 전체를 연결하므로 Main에는 추가 배치가 필요 없다. 기사 후보 카탈로그와 전체 카탈로그에도 네 번째 후보로 추가했다.

- 효과: 발동 간격 20초 → 15초(Lv1→10 균등), 지속 5초 동안 플레이어 **기본 공격과 공격 스킬 피해** ×(1 + `attack_bonus`), `attack_bonus` +10% → +30%(균등). 끝나면 원복한다.
- 기본 공격: 스킬은 `AutoSkillSource.TrySetOwnerAttackMultiplier`로 배율만 요청하고, `PlayerAutoSkillSource`가 B의 `IPlayerAttackModifier`를 구현한다. B의 `PlayerAutoAttackController`가 공격마다 곱한다. B 코드는 변경하지 않았다.
- 공격 스킬: 공통 `AutoSkillBehaviour.TryRead("damage")`가 플레이어 소유자의 `AutoSkillSource.OwnerSkillDamageMultiplier`(`PlayerAutoSkillSource`는 `AttackMultiplier`)를 곱한다. 발동 시점의 값을 읽으므로 이미 발동한 효과는 발동 당시 배율을 유지하고, 적 시전자는 항상 1이다. 개별 스킬 코드는 바꾸지 않았다.
- 버프는 1개만 존재한다. 재발동 시 지속시간·레벨 수치를 갱신하고 배율을 다시 곱하지 않는다. 진행 중 버프는 발동 당시 수치를 쓰므로 레벨업은 다음 발동부터 반영된다.
- 영혼 상태에서도 버프는 발동·유지되고 시간이 흐르지만, 영혼일 때 배율은 1이다. 빙의하면 남은 시간 동안 새 육체에 적용된다.
- 정지 중 멈추고, 지속 종료·스킬 상실·새 런·비활성화·파괴에서 즉시 배율 1로 되돌린다. 적 시전자(`IsEnemyCaster`)는 발동하지 않는다.
- 레벨 데이터 키: `interval`, `duration`, `attack_bonus`(0.1 = +10%). 피해 키가 없으므로 `RequiresDamage`를 끈다.
- 연출: Aura Sprite `Art/SkillVfx/Knight_BattleCry/Knight_BattleCry_v1.png`, 선택 아이콘 `Art/UI/SkillSelection/SoulUI_SkillIcon_Knight_BattleCry_v1.png`. 크기·투명도는 Aura Diameter·Aura Color로 조정한다. 효과음은 #284 범위다.

직접 확인: 기사에 빙의해 전장의 포효를 고르고 20초 기다리면 5초 동안 포효 이미지가 플레이어를 따라다니며 기본 공격과 검기 파동 같은 공격 스킬 피해가 1.1배가 된다(Console이나 적 체력바로 확인). 끝나면 원래 피해로 돌아오는지, 영혼일 때 이미지는 남지만 영혼 공격은 그대로인지, ESC·선택 화면에서 멈추는지, 재시작·스킬 상실 시 이미지와 배율이 사라지는지 확인한다.

## 불굴의 의지 (#292, 2026-11-12)

- `KnightIndomitableWillSkill`(`PlayerDamageFilterSkill` 기반)은 `Skill_Knight_IndomitableWill`의 `block_chance`(Lv1 5% → Lv10 20%, 레벨마다 일정 증가, 0~1 값)로 **피격마다 쿨타임 없이** 해당 피해 전부를 방어한다. 죽을 피해에만 한정하지 않는다(01 §16).
- #363 피해 필터(`IPlayerDamageFilter`, Order -100)로 `PlayerStateController.TakeDamage`가 영혼·무적·정지·게임 오버 거부 뒤 HP를 깎기 전에 호출한다. 막히면 HP 변화 없이 `DamageBlocked`가 발생하고 `Damaged`가 없으므로 가시 갑주는 반사하지 않는다. 영혼 무적·120초 만료 패배는 이 경로로 막히지 않는다.
- 플레이어 전용이라 `PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills`에 있고 `AutoSkillSetBinding`이 Inventory·Source를 연결한다. Source(`PlayerAutoSkillSource`)가 플레이어를 피해 필터 호스트로 제공하므로 스킬 오브젝트가 플레이어의 자식일 필요는 없다. 스킬 상실·새 런 초기화·정지 중에는 방어하지 않는다. 기사 후보는 4종(`BodySkillCandidates_Knight`/`_All`)이다.
- 방어 연출은 `blockSprite`를 지정하면 플레이어 위치에 확대되는 원으로 표시한다. 미지정이면 판정만 한다. 전용 아이콘·방어 이펙트 아트는 후속이며 `Blocked(amount, attacker)` 이벤트를 HUD/연출이 구독할 수 있다.
- 임시/미확인: 난수는 `UnityEngine.Random`(테스트는 `SetRandomSource`로 주입). Main Scene 실제 플레이·육안 연출은 미검증.
