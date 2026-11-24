# 영혼 사냥꾼 공포 묘지 맵 구현 (#550)

승인 시안 `Docs/HunterRemainingMapAssets/ApprovedPreview/03-cemetery-silent-burial-v2.png`와 PNG 패키지 `Assets/_Project/Art/Map/Hunter_Final_Cemetery_v1`(280장)을 실제 게임 맵으로 연결한다. 새 PNG는 만들지 않았다.

## 확인한 기준
- 기존 용암·발판 Hunter 맵(#593)의 전투 영역은 **40×28, 중심 원점**이고 경계 소품은 가장자리(±19.5)에 놓인다. 묘지 배치는 같은 40×28을 기준으로 손으로 놓고, 다른 크기의 영역에서는 비율로 늘이고 줄인다.
- 바닥은 16×16 연결 필드(32×32 조각 256장)다. 원본이 좌상단 행 우선이라 Unity 셀(좌하단 원점)에서는 `원본 행 = 15 − (셀 y % 16)`으로 뒤집어 필드를 그대로 이어 붙인다. 조각을 섞지 않는다.
- 32 PPU, Point 필터, 기존 카메라 규격을 유지한다. 임포트 설정은 PNG에 이미 지정된 값을 검사만 하고 덮어쓰지 않는다.
- 기획서 §19.1·§19.2, 명세서 AD-MP04: 기사·영혼 면역, 나머지 육체 이동 속도 30% 감소(마법사 3.5·암살자 4.2·골렘 2.8), 다른 둔화와 겹치면 더 강한 하나만, 상점 쉴드가 막는다, 맵 이탈·전환 시 해제.

## 구성
| 파일 | 역할 |
|---|---|
| `Core/HunterCemetery/HunterCemeteryLayout.cs` | 승인 시안 배치(순수 데이터). 막는 구조물은 외곽, 중앙 28×16은 비움, 묘비는 불규칙 간격 |
| `HunterCemeteryVisuals.cs` | 연결 바닥·소품·충돌체·낮은 안개/영혼 입자를 한 루트 아래 만들고 `Destroy` 한 번으로 모두 지움 |
| `HunterFearGraveyardEffect.cs` | `IMapEffect`. 맵이 켜진 동안 둔화(0.7)를 걸고 Remove에서 해제 |
| `HunterCemeteryMap.cs` | 어댑터. `Activate()`/`Deactivate()`, 공통 맵 효과 관리자(#547)에 등록 |
| `Player/PlayerStatusEffects.cs` | 맵 전용 지속 둔화 채널(`SetMapSlow`·`ClearMapSlow`). 시간 둔화와 곱하지 않고 더 강한 하나만 쓴다 |

## 충돌체
막는 구조물만 충돌체를 갖는다: 묘실문·종루·고목 2종(몸통 아래)·열린 석관·십자 묘비·낫 묘비(총 21개, `Obstacle` 레이어). 묘판·흙더미·돌판·꽃·뼈·돌무더기·작은 묘비·부러진 십자가·가시덤불·바닥 장식은 통과한다. 막는 구조물은 캐릭터와 같은 정렬 순서(0)로 Y 정렬해 캐릭터가 앞뒤로 지나간다. 안개는 캐릭터·적·투사체보다 아래에서 가장자리 띠에만 둔다.

## 수명 관리
맵 전환(`SetMap`), 새 판·게임 오버·클리어·타이틀(`ResetRun`), 최종 보스 처치, 컴포넌트 비활성에서 효과가 제거되고 화면·충돌체·안개가 모두 사라진다.

## 아직 연결하지 않은 것
- 사냥꾼의 첫 맵 랜덤·30초 전환·낫 연출(#552)은 이 PR에 없다. 묘지는 `Activate()`로만 켜지고, Main에는 꺼진 상태로 한 번 배치되어 있다.
- 사냥꾼 전투 영역 크기(현재 `BossCombatArena`는 사냥꾼에 50×34)는 확정되지 않아 바꾸지 않았다.
- 확산 연출(맵이 퍼져 나가는 전환)은 #552 범위라 묘지는 켜는 즉시 전체가 보인다.

## 검증
- EditMode `HunterCemeteryLayoutTests` 7개, PlayMode `HunterCemeteryPlayModeTests` 9개(캡처 1개는 `SOULSHIFT_CAPTURE=1`일 때만 이미지를 쓴다).
- 실제 Unity 캡처: `Docs/HunterCemetery/Previews`(전체 / 플레이어 카메라 640×360 / 북서 모서리). 붕괴 시야 마스크가 켜져 있어 다른 맵 캡처와 같이 어둡게 보인다.
