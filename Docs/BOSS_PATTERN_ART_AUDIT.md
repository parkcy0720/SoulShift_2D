# 보스 패턴 아트 연결 감사 (2026-11-18, A, 읽기 전용)

> 기준: `origin/develop` `f698d5922`. 방법은 (1) 보스 아트 시트의 GUID가 프리팹·애니메이션·에셋에서 참조되는지, (2) 코드가 이름으로 불러오는지, (3) 패턴 코드가 어떤 프리팹·도형을 쓰는지 대조했다.
> **게임 안 화면 확인은 하지 않았다(NOT_RUN).** "연결됨"은 데이터·코드 연결을 뜻하고 실제로 보이는지는 별도 확인이 필요하다.
> 열린 PR의 에셋은 연결 대기로 적었다: #511(사슬 고리), #527(영혼 폭탄).

## 한 줄 결론

**전부 연결돼 있지 않다.** 패턴 18개 중 전용 연출까지 연결된 것은 교차 광선(`PrismCross`) 1개와 최종 보스 3패턴의 몸체·FX 일부다. 나머지는 공용 예고 프리팹(`Telegraph_Area`/`Telegraph_Charge`)과 공용 투사체(`EnemyProjectile_Circle`)에 의존하거나, 코드로 만든 임시 도형이다.

## 패턴별 표

연결 상태: ● 전용 연결됨 / ◐ 일부(공용 예고·투사체와 섞임) / ○ 공용·임시만 / ⏳ 에셋은 있으나 PR 대기

| 보스 | 패턴 | 상태 | 쓰는 것 | 빠진 것 |
| --- | --- | :-: | --- | --- |
| 최종(사냥꾼) | Charge | ◐ | 몸체 `hunter_charge_8dir`, `dash_launch/brake`, 예고는 공용 `Telegraph_Charge` | `hunter_charge_warning`, `hunter_charge_trail` 미참조 |
| 최종 | Radial | ◐ | 몸체 `hunter_radial_8dir`, `hunter_radial_cast_fx`, 투사체는 공용 원 | `hunter_projectile_8dir`, `hunter_projectile_hit_fx` 미참조 |
| 최종 | Shockwave | ◐ | 몸체 `hunter_shockwave_8dir`, `hunter_shockwave_fx`, 예고는 공용 `Telegraph_Area` | `hunter_shockwave_warning` 미참조 |
| 사냥꾼 모듈 | ChainCharge | ○ | 공용 돌진 예고 | 전용 없음 |
| | SoulAbsorb | ○ | 공용 `Telegraph_Area` | 구역 전용 그림 없음 |
| | SpiralBarrage | ○ | 공용 원 투사체 | 투사체·발사 FX 없음 |
| | ShadowClone | ○ | 보스 스프라이트 복사, 공용 돌진 예고 | 소환·소멸 FX 없음 |
| | SoulBomb | ⏳ | 구체·폭발 그림 #527 | 병합 전엔 도형(원) |
| 집행관 모듈 | ChainPull | ⏳ | 사슬 `LineRenderer` 단색, 고리 그림 #511 | 병합 전엔 회색 선 |
| | ChainSweep | ⏳ | 위와 같음(공용 원형 예고) | 휘두름 FX 없음 |
| | GroundSlam | ○ | 공용 `Telegraph_Area` | 충격 FX 없음 |
| | ChainFence | ⏳ | 링 예고 + 창살, 고리 그림 #511 | 병합 전엔 회색 선 |
| | ChainMarch | ○ | 공용 원·돌진 예고 | 임팩트 FX 없음 |
| 감찰관 모듈 | TrackingBeam | ○ | 공용 `Telegraph_Charge`를 빔으로 사용 | 전용 빔 그림 없음 |
| | WatcherEyes | ○ | **코드로 만든 임시 도형**(`BossWatcherEye.cs` 주석: "A 담당") | 눈알 그림 없음 |
| | Teleport | ○ | 스프라이트 숨김 + 공용 예고 | 사라짐·나타남 FX 없음 |
| | HomingBarrage | ○ | 공용 원 투사체 | 유도탄 그림 없음 |
| | PrismCross | ● | `PrismCross_*`(광선 타일·예고·허브 6프레임) | — |

## 보스 공통 (패턴과 별개)

- 연결됨: 등장(`*_entrance_8dir`·`*_entrance_fx`), 피격·사망·패배(`*_hit/death/defeated_8dir`), 기본 공격(`warden/inspector/hunter_attack`), 걸음 먼지, 돌진 `dash_launch/brake`.
- 임시 도형: 보스 처치 상자(`BossChestSpawner` 단색 사각형, 열림 그림은 #513에서 연결).
- 미참조(보스 전용 아님): `status_stun/slow/knockback`(상태 표시, 다른 곳에서 쓰는지 별도 확인 필요).
- `PrismCross_Hub_v1_01~06`은 이름 묶음(`BossPrismCrossArt.cs`)으로 불러 오므로 연결된 것으로 본다.

## 우선순위 제안

1. **이미 만든 에셋 연결(제작 없이 효과 큼):** 최종 보스 `hunter_projectile`·`hit_fx`·`shockwave_warning`·`charge_warning`·`charge_trail` 5개. 코드는 B 담당이라 연결 지점 협의가 필요하다.
2. **열린 PR 병합:** #511·#527로 집행관 3패턴과 영혼 폭탄이 해소된다.
3. **임시 도형 교체(제작 필요):** `WatcherEyes` 눈알이 가장 눈에 띈다.
4. **패턴 전용 FX 신규 제작:** GroundSlam·ChainMarch 충격, Teleport 사라짐·나타남, SpiralBarrage·HomingBarrage 투사체, TrackingBeam 빔, SoulAbsorb 구역, ShadowClone 소환.

## 한계

- 예고선이 공용인 것은 의도된 기본값일 수 있다(01 §18.6에서 공용 예고 규격). 이 문서는 "전용 그림이 있는가"를 본 것이며 기획 요구 여부는 판단하지 않았다.
- 효과음은 감사하지 않았다.
