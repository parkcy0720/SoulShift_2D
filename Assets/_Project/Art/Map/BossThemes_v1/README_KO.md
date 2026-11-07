# 보스별 숲 맵 테마 — #279

기존 숲의 표현만 바꾸는 독립 기능이다. 공용 Scene·Prefab, 조명, 후처리, 충돌체, 이동과 스폰 규칙은 변경하지 않는다.

## 배치 및 확인

1. Main.unity에 Assets/_Project/Prefabs/Map/BossThemes/BossMapThemes.prefab을 한 개 배치한다. 기존 ForestMap은 그대로 둔다.
2. Inspector의 Map Bounds=기존 ForestMap, Boss Director=보스 진행 오브젝트, Game Flow=현재 GameFlow를 지정한다. 비워 두면 시작 시 찾는다. 여러 맵이 있으면 직접 지정한다.
3. Play에서 기존 5·10·15분 보스 생성 이벤트로 전환된다.
4. 빠른 확인은 Tools > SoulShift > Map > Boss Themes > Preview에서 보스를 선택한다. 기존 숲과 이 Prefab을 배치한 Edit 모드에서도 가능하다.
5. Restore Forest로 복원한다. 에디터 프리뷰 상태에서는 Scene을 저장하지 않는다. 메인 Scene 최종 배치·저장은 담당자가 직접 한다.

## 테마

| 보스 | 번호 | 표현 |
|---|---|---|
| 철쇄 집행관 | Boss_Mid1 / 0 | 사슬 나무·철창·등불·화로·충격 흔적 |
| 감찰관 | Boss_Mid2 / 1 | 보라 잎·눈 문양·초승달 유적·뿌리 침식 |
| 영혼 사냥꾼 | Boss_Final / 2 | 잿빛 잎·청록 영혼석·염주 아치·제단·동심원 균열 |

중첩 보스의 우선순위는 가장 높은 생존 번호 우선이라는 **임시 정책**으로 BossMapThemePolicy에 격리했다. 상위 보스 처치 후 남은 보스 테마로 돌아간다. 재활성화 때 기존 적의 공개된 정의·생존 상태를 읽어 테마를 복구한다.

## 조명 및 설정

최신 develop 7d2e8214 기준 전역광 RGB (0.5, 0.62, 0.78), 강도 0.24와 MapMoodVolumeProfile, 플레이어·랜턴 빛, 붕괴 시야 마스크를 그대로 사용한다. 새 Light2D/Volume을 추가하지 않는다. 소품은 원래 머티리얼·색·정렬·뒤집기를 보존한다.

| Inspector 위치 | 값 | 기본값 |
|---|---|---|
| Prefab | fieldStartDelay | 0.15초 (보스 등장 연출이 끝난 뒤 더 기다리는 시간) |
| Prefab | startRadius / frontSpeed / frontAcceleration | 1.2유닛 / 4유닛/초 / 8유닛/초² (처음엔 보스 발밑 크기, 갈수록 빨라짐) |
| Prefab | edgeJaggedness | 1.1유닛 (경계가 들쭉날쭉한 정도, 반지름 6유닛부터 최대) |
| Prefab | edgeBand / edgeShade | 2유닛 / 0.75 (경계 안쪽 어두운 띠 폭 / 가장 어두운 밝기) |
| Prefab | rimMaterial / rimShadowMaterial | BossFieldRim.mat(픽셀 부스러기 띠 `Fx/boss_field_rim.png`) / BossFieldShadow.mat(그림자·반짝이용 단색) |
| Prefab | rimWidth / rimShadowWidth | 0.375 / 1.5유닛 (띠 12px이 32 PPU로 1:1 / 안쪽 그림자 3겹) |
| Prefab | sparkleFrames / sparkleCount / sparkleLifetime / sparkleDrift | `Fx/boss_field_spark_0~3` / 40개 / 1.2초 / 0.25유닛/초 (필드 안 빛 알갱이, 화면 안에서만) |
| Prefab | detailCount | 24개 |
| 테마 에셋 | detailOpacity / detailWidth | 0.55 / 2.5유닛 |
| Warden.asset | groundTint | (0.72, 0.65, 0.59) |
| Inspector.asset | groundTint | (0.68, 0.62, 0.74) |
| Hunter.asset | groundTint | (0.62, 0.72, 0.75) |
| 테마 에셋 | rimColor | 집행관 (1, 0.36, 0.24) 불씨 빨강 / 감찰관 (0.8, 0.42, 1) 보라 / 사냥꾼 (0.45, 0.95, 0.9) 청록 |
| 테마 에셋 | fieldColor (알파=세기) | 집행관 (0.62, 0.04, 0.06, 0.38) 핏빛 / 감찰관 (0.4, 0.08, 0.75, 0.42) 진보라 / 사냥꾼 (0.02, 0.03, 0.06, 0.55) 검정 |
| Prefab | fieldTintMaterial | BossFieldTint.mat (Sprite-Lit, 필드 색 층이 바닥과 같은 조명을 받음) |

연출용 초깃값이며 확정 밸런스 수치가 아니다. 바닥은 원래 타일색에 groundTint를 곱해 어둡게 하고 기존 연속 타일을 유지한다. 곱하기만으로는 초록 숲이 보라·빨강이 되지 않아, 퍼지는 원 모양을 따라가는 반투명 필드 색 층(fieldColor)을 그 위에 덮어 보스 색을 낸다. 보스가 생기면 B의 등장 연출(포탈 FX·등장 동작)이 먼저 끝나고, 그 자리에서 들쭉날쭉한 빛 테두리 원이 가속하며 퍼진다. 테두리가 지난 칸은 잠깐 어두운 띠로 남았다가 목표색에 자리 잡고, 소품·장식도 그때 바뀐다. 보스가 죽으면 죽은 자리에서 같은 방식으로 숲이 돌아온다. Pause면 전환도 멈춘다. 재시작/Start/GameOver/Clear/비활성화 시 원래 타일색·플래그·렌더러 상태를 복원한다.

## 에셋과 재생성

- 원본 시트 3장: 각 1254×1254 투명 PNG, 4×4 구성. PROMPTS.md에 제작 설명을 보관한다.
- Sprites/Warden, Inspector, Hunter: 16개씩 총 48개 분리 PNG. 32 PPU / Point / 압축 없음 / Mipmap Off.
- ScriptableObjects/Map/BossThemes: 보스 정의, 소품 교체표, 바닥 장식과 색.
- Core/MapThemes: 전환·복원 코드와 테스트.
- Core/Editor/BossMapThemeBuilder: 격자 분리, 투명 여백 정리, 픽셀 밀도 조정 및 전용 Prefab 생성.

Apply Field FX to Prefab 메뉴는 테두리 띠·반짝이 텍스처 가져오기 설정과 머티리얼 2개를 맞추고 Prefab에 연결만 한다(테마·소품은 그대로). Build Assets and Prefab 메뉴는 **전용 에셋/Prefab만 재생성**한다. 수동 수정한 테마 설정은 초깃값으로 돌아가므로 먼저 별도 복제한다. 기존 숲 생성기는 실행하지 않는다.

첫 행 바닥 패치는 무봉제 타일이 아닌 장식이다. ForestGroundTiles를 대체하거나 반복해서 깔지 않는다. 가시·덫·균열도 비충돌 장식이며 피해는 없다.

## 담당 연결과 남은 확인

보스 등장·처치는 BossDirector 이벤트, 상태·재시작은 GameFlow 이벤트를 구독한다. B — 최호석의 전투 코드는 수정하지 않는다. 보스별 맵 공격 피해가 필요하면 공격/예고 인터페이스를 받아 별도 작업한다.

담당자 확인: 메인 Scene 배치·저장, 그래픽 Play에서 전환 속도와 어두운 구간 가독성, 장식과 공격 예고의 구별. 확인 화면과 자동 검증 결과는 로컬 `reports/`에 남기며 저장소에는 올리지 않는다. 검증 요약은 `Docs/03_QA_AND_OPEN_ISSUES.md`의 #279 항목에 있다.
