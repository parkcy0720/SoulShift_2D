# 영혼 감찰관 관측 유적 맵 구현 계획

> **For agentic workers:** Use superpowers:executing-plans to implement this plan task by task.

**Goal:** 승인된 v2의 보라 숲·눈 문양·초승달 유적을 실제 32 PPU 맵으로 옮기고 #549 발판 효과를 연결한다.

**Architecture:** #585·#587의 기존 숲/용암/보스 영역을 보존한다. #573 공통 MapEffectManager/MapImmunity를 그대로 사용하고 독립 InspectorObservationMap에서 환경 시각과 발판 생명주기를 관리한다. 이동 전용 배율을 EnemyBrain2D에 추가해 공격·패턴 시간은 바꾸지 않는다.

**Tech Stack:** Unity 6000.0.82f1, URP 2D, 32 PPU, Point, C#, NUnit, 생성 원화와 Pillow 기반 분리/크기 정리.

**Spec:** Docs/01_GAME_SPEC.md §19, GitHub #549·#547, 승인된 boss2-inspector-map-v2.png.

## Global Constraints

- 발판 20개, 반경 0.6, 보스 이동만 2배·5초, 재발동은 5초로 갱신.
- 암살자·영혼은 발판을 소비하지 않음. 쉴드는 작동을 막지 않음.
- 소비 직후 다른 무작위 위치로 재생성, 플레이어와 최소 2유닛 거리.
- 원본 맵·조명·카메라·일반 적 생성·다른 보스 패턴 변경 금지.
- 승인한 구도·색·랜드마크를 방향 기준으로 유지하되 실제 20×11.25유닛 카메라와 50×34 보스 영역에 맞춘다.
- 일반 장식 버섯은 #561과 혼동되므로 새 에셋/배치에 넣지 않는다.
- 기존 PR은 원격 병합하지 않음. 현재 로컬 브랜치에는 #587 및 선행 #573을 의존 변경으로 통합했다.

## Review Focus

- 일시정지·등장 연출·필드 전환 도중 발판과 가속 타이머 정지.
- 처치·비활성·재시작·다른 맵으로 전환 시 가속·발판·시각 잔존 없음.
- 몸 교체 직후 면역 갱신, 상점 방어막과 발판 작동의 독립성.
- 공유 EnemyDefinition과 ActionTimeScale·공격 간격 변경 금지.
- 무작위 생성의 유효 범위·겹침·무한 재시도·시작 발밑 생성 방지.

### Task 1: 승인 원화와 발판 규칙

**Files:** Art/Map/Inspector_Observation_v1, Docs/Inspector549Art, MapEffects/InspectorPlateBoost.cs, MapEffects/Tests/Editor/InspectorPlateRulesTests.cs.

- [x] 승인 v1/v2를 보존하고 생성 원화에서 스프라이트·재질을 분리한다.
- [x] 가속·갱신·면역·타이머 초기화 테스트를 먼저 추가하고 실패를 확인한다.
- [x] InspectorPlateBoost를 구현하고 테스트를 통과시킨다.

### Task 2: 맵 시각·발판 런타임

**Files:** Core/InspectorMap/InspectorMapArt.cs, InspectorObservationMap.cs, InspectorPlateEffect.cs, Enemies/EnemyBrain2D.cs.

- [x] 실제 플레이어 몸과 공통 면역 판정을 사용하고 MapEffectManager에 Platform 효과를 등록한다.
- [x] 모든 발판을 플레이 영역 안에서 배치하고 소비 위치를 즉시 교체한다.
- [x] 이동 전용 배율을 연결하고 다른 시간 배율·공격 설정 불변을 검증한다.
- [x] 보라 숲·끊어진 석판·초승달 아치·눈 유적·낮은 풀을 바깥에 배치하고 기존 확산 연출에 맞춰 표시/복원한다.

### Task 3: 설치·회귀·실제 렌더

**Files:** Core/InspectorMap/Editor/InspectorMapInstaller.cs, Tests/Editor·PlayMode, Prefabs/Map/InspectorObservationMap.prefab, Main.unity.

- [x] 반복 설치 가능한 에디터 메뉴로 전용 아트/프리팹/테마를 연결하고 Main에 인스턴스 한 개만 배치한다.
- [x] Main 직접 로드에서 20개·이동 배율·면역·갱신·Pause·재시작·처치 복원 검증.
- [x] 기존 공통 기반·맵 테마·숲·용암 시험 회귀.
- [x] 실제 URP 카메라 렌더와 생성형 시안 차이를 확인하고 필요한 아트/배치 조정.
- [x] 구현·검증·남은 한계를 문서에 기록한다. 원격 업로드/PR/병합은 별도 요청이 없으면 하지 않는다.

## 실행 기록

- 원래 체크아웃 d12e36cc에는 11/20 규칙이 없었다. 최신 develop dccffc77의 §19와 원격 #549에서 정확한 값을 확인했다. 이전 대화의 약 3초는 이슈 확정값 5초로 정정한다.
- #547 공통 기반은 원래 개발자의 PR #573 커밋을 재사용한다. 별도 면역 규칙을 만들지 않는다.

- 완료: EditMode 68/68, PlayMode 35/35, 순수 발판 규칙 7/7. 실제 URP 렌더를 확인했다. 재등록/보스 비활성 회귀와 유적 아래 숨은 발판을 재현 후 수정했다. 원격 푸시·PR·병합은 수행하지 않았다.
