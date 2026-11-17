# 사방 비수 — 암살자 첫 자동 발동 스킬

`FanDaggersSkill`을 인벤토리 소유자에 추가하고 `Inventory`, `Source`, `Definition`을 연결한다. 정의는 이 폴더의 `Skill_Assassin_FanDaggers.asset`을 쓴다. `targetLayers`는 피해를 줄 대상 레이어만 선택한다. 스킬을 인벤토리에 획득해야 발동한다.

- 최초 발동까지 2.5초를 기다리고, 대상 유무와 관계없이 사방으로 균등 발사한다. Lv1은 4방향, Lv5는 8방향이다.
- 확정 초기값: 고정 피해 30/34.5/39/43.5/48, 주기 2.5초, 사거리 5, 비수 수 4/5/6/7/8, 관통 수 1/1/2/2/3.
- 관통 수는 **한 비수가 명중할 수 있는 서로 다른 대상 수**로 해석한다. 동일 대상의 여러 Collider나 같은 비수와의 재접촉은 중복 피해를 주지 않는다. 2026-11-02 사용자가 최초 명중을 포함한 총 대상 수로 확정했다.
- 미정 연출값은 조정 가능하게 분리했다. 비수 속도 8유닛/초, 정의의 width 0.2유닛, 첫 방향 0도는 임시값이다. 폭은 판정 원의 지름이다. Sprite·Color·Sorting Order도 Inspector에서 설정한다.
- 영혼 상태에서도 발동 가능하며 육체 변경 시 보유 상태를 유지한다. 실제 상태 판정은 C 소유 Source 어댑터가 A/D 상태를 읽는다.
- 정지 중 타이머와 비수 이동을 멈춘다. 상실·비활성화·새 런에는 비수를 즉시 정리한다. 외부 피해 콜백에서 새 런이 시작되면 이전 비수의 나머지 피해를 중단한다.

## 직접 확인

1. 격리한 테스트 Scene에서 인벤토리·플레이 Source·FanDaggersSkill을 연결하고 정의를 획득한다.
2. 임시 Sprite를 지정하고 2.5초 뒤 네 방향 비수가 보이는지 확인한다.
3. Lv3/5로 올려 여섯/여덟 방향 및 관통 두/세 대상을 확인한다.
4. 정지·영혼 전환·상실·새 런을 각각 실행한다. 정지는 이동을 멈추고, 유지 중인 스킬은 영혼에서도 발동하며, 상실·새 런에는 잔여 비수가 없어야 한다.

구현·자동 테스트 코드 작성과 실제 메인 Scene/아트/빌드 검증 완료는 별개다. 공용 Scene·Prefab·다른 담당 시스템은 변경하지 않는다. 빙의 후보 카탈로그와 메인 Scene 배선은 별도 통합 작업이다.

## 리뷰 수정 (2026-11-02)

위치 조회는 `TryGetPosition(index, out position)`을 권장한다. 미발사/초기화 뒤/범위 밖 인덱스이면 false이며, 기존 `GetPosition`은 잘못된 인덱스에 ArgumentOutOfRangeException을 반환한다. 관통 수는 사용자 확정(2026-11-02)에 따라 최초 명중을 포함한 전체 피격 대상 수다.


## 추가 리뷰 대응 (2026-11-02)

#159 적용 후 적도 Inventory 없이 EnemyAutoSkillSource와 동일 정의로 실행한다. PlayerSkillDamageReceiver와 상대 전용 Target Layers 연결은 A/B/D 후속이다. 대상 유무와 무관한 전방위 발사는 기존 동작이며 사거리 내에서만 발동할지는 B가 Source.CanStartNewCast 정책으로 결정한다.

관통1~3은 현재 비수 한 발이 맞힐 수 있는 서로 다른 대상의 총수다(최초 명중 포함). 2026-11-02 사용자 정원엽이 이 해석을 확정했다. 이전 기획 확인 대기는 해소됐다. 러너 미생성/초기화 후 위치 조회는 TryGetPosition=false, GetPosition=ArgumentOutOfRangeException으로 이미 보호되어 있다.


## 그림자 추격·죽음의 표식 추가 (2026-11-02)

두 스킬은 이 폴더의 `Skill_Assassin_ShadowPursuit.asset`·`Skill_Assassin_DeathMark.asset`을 사용한다. 플레이어는 Inventory/Source/Definition을 연결하고 해당 정의를 획득한다. 적은 Inventory 없이 EnemyAutoSkillSource(외부 Lv1~3)/동일 Definition을 연결한다. Target Layers는 상대만 지정한다. Source가 영혼을 허용하면 스킬도 유지·발동한다.

### 그림자 추격

- 5초 주기, 대상당 피해 40/46/52/58/64, 탐색 반경 4, 분신 1/1/2/2/3개.
- 사용자 확정: **각 분신이 가까운 서로 다른 3/4/5/6/7명을 각각 공격**한다. 예를 들어 Lv3에서 분신 둘이 가까운 5명을 각각 찌르므로 각 대상은 2회, 전체 10회 피해를 받는다. 한 분신이 같은 대상을 반복 선정하지 않는다. 대상이 부족하면 존재하는 대상만 공격한다.
- 본체 위치는 바꾸지 않는다. 분신 시각화 Sprite/색/Sorting Order는 Inspector에서 지정한다. 찌르기 간격 0.15초는 임시 연출값이다. 첫 찌르기는 발동 시, 이후 간격마다 분신들이 병렬로 다음 대상을 공격한다. 사망/파괴/맵 밖으로 이동한 대상은 해당 순서를 건너뛴다.
- `ShadowTargetBudget.PerClone`이 확정 기본값이다. `SharedByClones`는 명시적 정책 변경용이며 현재 기획값으로 사용하지 않는다.

### 죽음의 표식

- 6초 주기, 지속 5초, 표식 2/2/3/3/4개, 사망 시 파편 3/4/5/6/7개, 파편 피해 30/34.5/39/43.5/48, 사거리 2. 이미 붙인 표식은 부여 당시 레벨을 유지한다.
- 표식 부여는 피해를 주지 않는다. IDamageable과 **동일 GameObject**의 `ISkillDeathNotifier.SkillDied(Vector2)`가 확정 사망을 전달해야 한다. 수신기 없는 대상은 건너뛰며 후보 수를 소모하지 않는다. EnemyHealth용 C 어댑터의 실제 부착은 A/B/D 배선 후속이다.
- `ISkillDeathNotifier.SkillDeathInvalidated`는 disable/pool 복귀/Reset/육체 변경처럼 현재 대상 생명이 사망 없이 끝났을 때 표식을 즉시 폐기한다. 따라서 disable→reenable이 시전자 Step 사이에 일어나도 이전 표식이 재사용 개체로 넘어가지 않는다. C 어댑터는 OnDisable와 플레이어 FormChanged에서 이를 전달한다. 적을 비활성화하지 않고 같은 인스턴스에 `EnemyHealth.Initialize`를 호출하는 사용자는 그 직전에 C 어댑터의 `InvalidateLifetime()`을 호출해야 한다(B 배선 후속). 이미 확정된 사망은 불변 대기 결과로 분리하므로 사망 직후 Destroy에도 보존한다.
- 사망 위치에서 파편을 360도 균등 발사한다. 파편 한 발은 첫 유효 대상 1명에게 피해를 준다. 이동·맵 경계 제거는 기존 공통 러너를 사용한다.
- 사망은 다음 정상 시뮬레이션 Step에서 처리한다. 정지 중 확인된 사망은 재개까지 보관하지만 새 런/상실/비활성화는 구독과 대기 파편을 폐기한다. 단순 disable/despawn/Destroy/영혼 전환을 사망으로 추정하지 않는다. 계약 구현도 그런 경우 사망 이벤트를 보내면 안 된다.
- 미정 Inspector 값: 표식 탐색 반경 4, 파편 속도 8, 파편 충돌 지름 0.2, 첫 방향 0도. 파편 Sprite/색/Sorting Order는 선택 설정이다.
- 사용자 확정: **한 대상의 표식은 시전자 전체를 통틀어 총 1개**다. `KeepExisting`이 기본값이며 기존 표식의 수명·수치를 유지하고 중복 부여를 건너뛴다. 다른 시전자가 표식을 붙인 후보도 건너뛰며 이번 시전의 후보 수를 소모하지 않는다. 만료/사망 처리/상실/Reset/비활성화는 전역 예약을 해제한다. 이전 예약의 지연 정리가 새 예약을 지우지 않도록 토큰을 확인한다. 전역 `allMarks`는 살아 있는 예약과 확정 사망 대기를 모두 추적한다. SubsystemRegistration은 둘 다 무효화하므로 Domain Reload·Scene Reload를 모두 끄고 다시 Play해도 이전 사망 대기의 파편이 생기지 않는다.

### 직접 확인 순서

1. 격리 Scene에서 스킬/정의/Source와 상대 Collider·IDamageable을 연결하고, 표식 대상에는 확정 사망 수신기도 연결한다.
2. ShadowPursuit Lv1/3/5를 획득해 5초 후 각각 분신 1/2/3개가 가까운 대상 3/5/7명씩 찌르는지 확인한다. 본체 Transform은 변하지 않아야 한다.
3. DeathMark를 획득하고 6초에 표식을 붙이고 5초 안에 대상을 처치해 파편 발생을 확인한다. 만료 후 사망, 단순 비활성화/파괴에는 파편이 없어야 한다.
4. 정지·Source.RequestReset·스킬 상실·컴포넌트 비활성화 각각에서 남은 공격/표식/파편과 사망 구독이 정리되는지 확인한다.

EditMode의 수치·고유 대상·분신별 예산·외부 레벨·실제 사망/만료/중복 사망·경계·정지/재진입·복수 시전자 중복 거절/후보 건너뛰기/예약 재사용 테스트와 PlayMode의 실제 OnDisable/재활성화/파괴 구독 정리 테스트를 추가했다. 실행 결과는 상위 결합 검증 기록을 따른다. 실제 메인 Scene/최종 아트/육안·청취/15분 플레이/Profiler/빌드는 이 코드 작성만으로 완료되지 않는다.


## C 전용3종 구성 템플릿 (#161)

`AssassinAutomaticSkills.prefab`은 해당 육체3종 Definition을 연결한 전용템플릿이다. **Inventory/Source는 비어 있고 Target Layers는0**으로 저장해 미배선상태에서 오발동하지 않는다. 플레이어 슬롯·PlayerAutoSkillSource 또는 적 EnemyAutoSkillSource(Inventory 없음)를 실제소유자 기준으로 주입하고, 상대레이어만 지정한다. 별도스킬오브젝트를 사용할 때 Source는 실제캐릭터루트다.

`BodySkillCandidates_Assassin.asset`은 bodyId=`assassin`의3종 원본후보 카탈로그다. D가 실제선택카탈로그에 통합한다. 공용 Scene·Player/Enemy Prefab은 바꾸지 않았다. 정식아트/사운드·메인실제플레이·장기Profiler·Windows빌드는 별도후속이다.

최종 자동검증: 최신 develop bce8eb9 + 12종 결합, Unity6000.0.82f1 Edit620/620·Play158/158 PASS(실패/스킵0), C#206개 바이트/GUID/asmdef PASS. 육체별 단독 재실행·Main실제플레이·육안/청취/Profiler/빌드는 NOT_RUN. XML·요약은 `/private/tmp/soulshift-eight-skills-1102`에 보관했다.


## 망자의 발걸음 (#296, 2026-11-14)

`AssassinDeadFootstepsSkill`에 `Skill_Assassin_DeadFootsteps.asset`(ID `assassin.dead_footsteps`)을 지정한다. 적 설치기가 재사용하는 `AssassinAutomaticSkills.prefab`에는 넣지 않고, 플레이어 전용 `PlayerAutomaticSkills.prefab`의 `PlayerOnlySkills`에 두었다. 암살자 후보 카탈로그와 전체 카탈로그에 네 번째 후보로 추가했다.

- 발동 간격 20초 → 15초(Lv1→10 균등), 지속 3초(01 §16). 데이터 키는 `interval`, `duration`뿐이며 피해 키가 없어 `RequiresDamage`를 끈다.
- 지속 중 맵 전체 적에게 B의 `IEnemyChaseBlock`을 건다. 면역(현재 보스)·사망이면 건너뛰며 표시도 달지 않는다. 지속 중 새로 생긴 적은 0.25초 간격 재탐색으로 남은 시간만큼 차단한다.
- 재발동은 남은 시간을 새로 채울 뿐 중첩하지 않는다. 종료·상실·새 런·비활성화에서 이 스킬 출처의 차단만 해제하고 물음표를 지운다. 정지 중에는 시간이 멈춘다. 적 시전자는 발동하지 않는다.
- 물음표(`markSprite`)는 `Art/SkillVfx/Assassin_DeadMansSteps/Assassin_DeadMansSteps_v1.png`, 크기·높이는 Inspector의 임시 값이다.
- B 후속: 보스 포함·새 공격 중단·주변 배회. A 후속: 잡몹 추적 차단.

직접 확인: 암살자에 빙의해 망자의 발걸음을 고르고 20초 기다리면 적 머리 위에 물음표가 뜨고 3초 동안 적이 따라오지 않아야 한다. 정지·영혼 전환·스킬 상실·재시작에서 물음표가 남지 않는지 확인한다.

## 그림자 질주 (#297, 2026-11-10 결정 §16)

- `AssassinShadowDashSkill` + `Skill_Assassin_ShadowDash`(Lv1~10). 15초마다 3초 동안 이동 속도 +30%(Lv1)→+60%(Lv10), 적 통과. 무적이 아니며 피해는 평소처럼 받는다. 레벨 사이 값은 일정하게 증가한다.
- 데이터 키: `interval`, `duration`, `speed_multiplier`(1.3~1.6). 피해 키가 없으므로 `RequiresDamage`를 끈다. 아이콘은 그림자 추격 아이콘을 임시로 재사용한다(전용 아트 후속).
- 이동·충돌은 A의 #364 연결 지점을 쓴다: `AutoSkillSource.TryBeginPhaseDash/EndPhaseDash` → `PlayerAutoSkillSource` → `PlayerMovement.SetSkillSpeedMultiplier`, `PlayerCollisionByForm.RequestEnemyPass`. 종료 시 속도는 즉시 원복하고, 적과 겹쳐 있으면 빠져나올 때까지만 통과가 유지된다. 장애물·맵 경계는 계속 막는다.
- 상실·새 런·인벤토리 초기화·비활성화·직접 빙의(`OwnerFormChanged`)에서 즉시 해제한다. 공통 정지 중에는 지속시간이 멈춘다. 적 시전자는 발동하지 않는다. 적에게 재사용되는 `AssassinAutomaticSkills.prefab`이 아니라 `PlayerAutomaticSkills.prefab/PlayerOnlySkills`에 배치했다.
- 직접 확인: 암살자에 빙의해 그림자 질주를 고르고 15초 뒤 3초 동안 평소보다 빠르고 적을 통과하는지, 끝난 뒤 겹친 적에서 빠져나오면 다시 막히는지, 직접 빙의·재시작 시 즉시 정상 속도인지 확인한다. 연출·소리는 없다.
