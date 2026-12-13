# 영혼 사냥꾼 — 용암·발판 게임용 아트 패키지 — 피드백 반영본

승인 시안에서 제작한 전용 아트와 2026-11-26의 어두운 바닥·빛나는 회색 용암 수정을 실제 최종 보스 런타임에 연결했다. 승인 이미지와 생성 원본·프롬프트는 이 폴더에 보존한다.

## 현재 런타임 연결 (2026-11-26)

- `WardenLavaMap.prefab.hunterArt`는 `Hunter_Final_Lava_v1/HunterLavaArt.asset`을 참조한다. Hunter 모드에서만 전용 256장 바닥·소품·은회색 용암 재질을 사용한다. 바닥 색 배수는 0.5다.
- `InspectorObservationMap.prefab.hunterArt`는 `HunterPlatformRuntimeArt.asset`을 참조한다. 전용 흰 고목·눈 제단·발판과 실제 `HunterPlatform_SensorAnimated` 프리팹의 Halo/Wisp를 사용한다. 바닥 색 배수는 0.75, Wisp 알파는 기존 0.28이다.
- 기존 `art` 참조는 보존했다. 첫 보스는 기존 아트·30% 용암, 둘째 보스는 기존 감찰관 아트를 사용한다.
- Hunter 용암은 `GenerateWithCoverage(..., .18)`의 동일한 Layout을 렌더와 `IsHotAt` 피해 판정이 공유한다. 표시만 줄여 투명한 바닥에서 피해를 받는 불일치를 방지한다.
- 설치 도구: `Tools > SoulShift > Map > Hunter > Connect Final Boss Lava and Platform Art`. 두 맵 프리팹과 전용 카탈로그 연결만 갱신하며 Main을 열거나 저장하지 않는다.
- 회귀 검증과 실제 런타임 캡처는 `Revisions/2026-11-26`에 보존한다. 같은 폴더의 `connection-audit.json`은 수정 전 조사 기록이다.
- 최종 검증: PlayMode 32/32(전용 아트·재질·표시/피해 일치·면역·재배치·해제·기존 보스 회귀), Editor 연결 검사 3/3, 독립 용암 규칙 9/9 통과. `runtime-connection-validation.json`과 `Runtime/*.png` 참고. 수정 전부터 존재하던 변경 파일 7개는 해시가 동일하다.

## 초기 아트 제작 및 검증 기록 (2026-11-22)

| 패키지 | PNG | Unity Tile | 소품 | 프리팹 | 애니메이션 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 용암 | 386 | 367 | 16 | 16 | 0 |
| 발판 | 280 | 256 | 16 | 19 | 2 |
| 합계 | 666 | 623 | 32 | 35 | 2 |

용암 PNG 수에는 기존 연속 지형 생성기를 새 재질로 렌더한 샘플 이미지 1장이 포함된다. 소품 수는 PNG 수에 포함된다. 생성 원화 7장은 이 합계와 별도로 Source에 보존한다.

- Unity 6000.0.82f1에서 두 카탈로그·소품·발판 프레임·Tile·임포트 설정 검증 PASS.
- 바닥 PNG 재조립 원본 일치 및 반복 경계 일치 PASS.
- 두 샘플 씬의 바닥 Tile 참조 256개씩 저장/재로드 확인 PASS.
- 재생성 전후 에셋/폴더 GUID 1,351개 모두 보존.
- 원래 작업 폴더의 기존 수정 파일 26개는 SHA-256 비교에서 모두 동일. 기존 Main과 UI를 변경하지 않았다.
- 실제 캡처: `Previews/Hunter_Lava_UnityOverview.png`, `Previews/Hunter_Platform_UnityOverview.png`(1792×1008), 각 `Unity640.png`(640×360). 두 규격 모두 월드 유닛당 32픽셀이다.
- 검증 기록: `Reports/png-validation.json`, `unity-validation.json`, `rebuild-validation.json`, `final-delivery-validation.json`.

초기 조립에서 바닥 저장 누락을 발견해 모든 임포트 후 일괄 타일 배치·저장 참조 검사를 추가했다. 최종 이미지는 수정 후 저장된 씬을 다시 열어 에디터 갱신을 기다린 뒤 촬영했다. 실제 게임 연결·보스 전투·장시간 플레이 검증은 이번 아트 제작에 포함하지 않았다.

## 패키지 위치

- `Assets/_Project/Art/Map/Hunter_Final_Lava_v1`
- `Assets/_Project/Art/Map/Hunter_Final_Platform_v1`
- 원화: `Source/`, 승인 이미지: `ApprovedPreview/`, 생성 지시 전문: `generation-prompts.json`
- 재현 스크립트: `build_assets.py`, 분할 결과: `asset-manifest.json`
- Unity 도구: `Assets/_Project/Scripts/Core/HunterMapAssets/Editor/HunterMapAssetBuilder.cs`

기존 첫 보스와 감찰관의 아트·카탈로그·씬을 덮어쓰지 않는다. 초기 전달물은 아트 전용이었고 2026-11-26에 위 런타임 연결을 추가했다. 맵 전환·피해·가속·면역·발판 위치 갱신은 기존 시스템을 유지한다. 공포 묘지·마력 유적은 이 연결 변경 범위에 포함하지 않는다.

## 아트 규격

- 32 PPU, Point, Mipmap Off, 무압축, Clamp, NPOT 리사이즈 없음, Full Rect.
- 두 맵 각각 32×32 바닥 PNG 256장. 인덱스는 원본 PNG의 좌상단부터 행 우선, 16×16 필드다. Unity의 Y-up 타일 배치에서는 행 인덱스를 뒤집는다. 독립 무작위 타일이 아니라 연결 필드를 이루는 조각이므로 무작위 섞기를 하지 않는다.
- 용암 내부 PNG 64장: 8×8 연결 필드. `Materials`의 잿빛 용암·회색 조약돌 원본은 각각 128×128, Read/Write On이다. Hunter 전용 아트 래스터로 샘플링한다.
- 용암 경계 47종: 기존 `LavaTileGeometry.NormalizeMask`/`ShoreDistance`를 이용해 새 원화 재질을 클리핑한 32×32 타일. 256 슬롯 중 정규화된 47개만 채운다. 이 마스크 표는 Unity RuleTile의 자동 연결 규칙 자체는 아니므로 기존 마스크 계산과 함께 사용한다. 실제 연속 지형에는 기존 연속 래스터 방식을 우선한다.
- 소품 16종씩 총 32종. 고목은 폭 160px(5유닛), 초승달 아치 128px, 눈 제단 144px. 화로 80px, 철창 96px, 경계 기둥 48px. 작은 바닥 장식은 32~64px 중심이다.
- 고목·건축물은 발밑 피벗, 바닥 장식·철판은 중앙 피벗. 아트 프리팹에는 충돌체가 없다. 향후 게임 배치에서 필요한 충돌체만 별도 설계한다.
- 발판 본체 폭 40px(1.25유닛). 반경 0.6유닛 판정과 가까운 크기다. 밝은 눈·이중 테두리의 휴면/활성 타일, 세 칸 연결 트랙이 있다. 세 칸 트랙은 장식 조립용이며 발판 3개 판정을 포함하지 않는다.
- 발광 Halo 4프레임과 상승 Wisp 4프레임, 프레임당 64×64 공통 캔버스. 같은 시퀀스는 공통 크롭으로 분리해 프레임별 바운드 이동을 방지했다. 생성 원본의 부드러운 알파는 효과에만 보존한다.
- 효과 루프 8fps는 아트 확인용 재생 속도다. 보스 가속 5초 등의 게임 타이머와 별개다. `HunterPlatform_SensorAnimated`는 아트 레이어와 반복 애니메이션만 포함한다.

## Unity 사용

1. 프로젝트에서 `Tools > SoulShift > Map > Hunter > Build Approved Lava and Platform Art`를 실행한다. 새 폴더의 임포트 설정·Tile·소품 프리팹·카탈로그를 만들고 검증한다. Play 모드에서는 실행하지 않는다.
2. `HunterLavaArt.asset` 또는 `HunterPlatformArt.asset` 카탈로그에서 바닥·소품·FX·재질 참조를 확인한다.
3. `Tiles/Ground`, `Tiles/Molten`, `Tiles/Shore47`을 Tile Palette/기존 배치 코드에 연결할 수 있다. 타일은 충돌 판정을 포함하지 않는다.
4. `Prefabs`에 소품별 프리팹과 발판 효과 샘플이 있다.
5. 배치 검토용 `Hunter_Lava_ArtPreview.unity`, `Hunter_Platform_ArtPreview.unity`는 별도 사본에서 배치 모드 빌더가 생성한다. 기존 Main은 수정하지 않는다. 샘플은 40×28 작업 영역이며 최종 보스의 게임 영역 크기를 확정하지 않는다.

샘플 씬은 고정된 아트 조립 예이며 플레이 가능한 보스 맵이 아니다. 용암 샘플은 기존 연속 지형 생성기의 seed 548을 기반으로 Hunter 전용 아트 래스터에서 면적을 축소한다. 발판 샘플은 최근 감찰관 시안의 28개 배치 밀도를 참고한 아트 검토용이며 최종 보스의 게임 규칙 수량을 변경하지 않는다.

`Previews/*UnityOverview.png`는 실제 분리 에셋을 조립한 전체 렌더, `*Unity640.png`는 640×360·직교 크기 5.625에서의 가독성 확인이다. 실제 렌더 검증 결과는 `Reports/unity-validation.json`에 기록한다.

## 재현 및 보존

Pillow가 있는 Python으로 `python Docs/HunterMapAssets/build_assets.py`를 실행하면 생성 원본에서 PNG를 다시 만든다. 처리 과정은 고정 격자 크롭·알파 정리·nearest 리사이즈·제한 팔레트·반전 연결 필드 분할이며, 새 소품을 코드로 그리지 않는다. PNG `.meta`의 최초 GUID는 경로 기반으로 고정하고 기존 GUID를 보존한다. Unity 빌더는 기존 Tile·카탈로그·프리팹 경로를 갱신하므로 같은 패키지 안의 수동 수정은 원화/생성 파이프라인에도 반영해야 한다.

승인 시안, 생성 원화, 패키지 v1을 보존하고 이후 아트 수정은 버전 단위로 관리한다. 기존 Unity 파일을 보호하기 위해 검증용 프로젝트 사본에서 임포트·샘플 씬 생성과 캡처를 수행한다.


## 최신 피드백 반영 (2026-11-22)

- 용암 영역을 약 30%에서 18%로 축소했다. 원래 안전 동선을 침범하지 않는 침식과 완만한 필드 보정을 적용한다.
- 선명한 주황 용암 대신 낮은 채도의 은회색·잿빛 흐름과 소량의 옅은 아이보리 열기를 사용한다.
- 검은 연속 윤곽선·검정 그림자·주황 가장자리 발광을 제거했다. 경계 폭은 0.55에서 0.18유닛으로 축소하고, 중간 회색 조약돌을 불규칙한 낮은 알파로 바닥에 연결한다. 47종 경계 타일도 두꺼운 검정 띠를 없앤다.
- 발판의 Wisp 레이어만 불투명도 28%로 낮췄다. Halo, 발판 본체, 원본 FX PNG와 프레임 구성은 유지한다. 조합 프리팹과 독립 Wisp 프리팹에 동일하게 적용한다.
- 변경 전 두 재질과 네 Unity 캡처는 `History/v1`에 보존했다. Unity 에셋 경로의 `_v1`은 참조 안정성을 위해 유지한다.
- 최초 아트 샘플의 면적 18%를 2026-11-26 Hunter 런타임에도 적용했다. 렌더와 피해 판정은 같은 마스크를 사용하며 첫 보스의 30% 규칙은 유지한다.
- 재검증: Unity 빌더의 레이어 알파 검사 및 `verify_delivery.py`의 실제 PNG 면적·재질·GUID·기존 수정 파일 보존 검사. 독립 코드 리뷰에서 요구 누락·오류는 발견되지 않았다.
