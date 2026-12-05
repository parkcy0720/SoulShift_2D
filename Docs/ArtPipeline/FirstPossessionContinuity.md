# 첫 빙의 컷씬 연속성 수정 (#700)

## 그림·출력 기준
- 실제 게임의 Walk8Direction_v1 4종과 기존 첫 빙의 그림을 기준으로 장비·색·작은 체형을 유지한다.
- 어두운 숲과 폐허, 청록 영혼광. 빙의한 종류는 관찰자·추격자에서 제외하고 나머지 3종만 배치한다.
- 첫 빙의 4장 유지, 발각 4장과 저지 4장 추가. 빌트인 image_gen으로 제작했다. 생성 지시와 입력/출력 경로는 FirstPossessionContinuity_prompts.json에 기록한다.
- 인게임 기준 해상도 640×360과 기존 컷씬의 320×180 합성 격자를 구분한다. 컷씬은 320×180에서 정수 배율로 표시한다.
- 큰 원본도 StoryIllustrationPixel 셰이더가 320×180 픽셀 중심에서만 샘플링한다. UI 글자·SKIP 버튼은 기존 픽셀 합성을 유지한다.
- PNG: Sprite Single, 32 PPU, Point, 압축 없음, Mipmap 꺼짐, Clamp, Full Rect.
- PPU는 월드 1칸을 몇 픽셀로 표현할지 정하는 값이다. 화면 컷씬은 UI 크기로 배치하며 캐릭터용 128×128 캔버스를 컷씬 전체에 적용하지 않는다.
- 카탈로그 label은 편집용 정보이며 화면에 표시하지 않는다. 번호·영문 제목은 그림에도 포함하지 않는다.

## 담당 영역과 연결
- D: FirstPossessionCutsceneArt, StoryGameplayController, StoryPixelScreen과 UI 테스트만 최소 수정.
- Resources의 몸별 SO에 발각·저지 Sprite와 화자 이름을 추가. 기존 PossessionSystem.Possessed가 제공한 최초 BodyDefinition을 재사용한다.
- 새 이벤트 없음. Player 코드·공용 Scene·Prefab 수정 없음. 보스·엔딩 흐름과 #739 제외 컷 유지.
- 후속 Sprite 누락: 같은 몸의 첫 빙의 Sprite. 모든 그림 누락/알 수 없는 몸: 해당 컷의 기존 압축 프레임.
- 화자: 기사 빙의 시 저지 화자는 암살자, 마법사 빙의 시 발각 화자는 암살자. 나머지는 기존 화자. 대사 내용은 유지한다.
- #750에서 병합한 몸별 첫 대사 선택과 글꼴 검사를 그대로 유지한다.

## Unity에서 직접 확인
1. 이 브랜치의 별도 프로젝트를 열고 컴파일·임포트가 끝날 때까지 기다린다. Play를 먼저 종료했다가 다시 시작한다.
2. 설정의 스토리를 켜고 새 게임 시작. 도입은 SKIP 또는 Esc로 건너뛴다.
3. 기사·마법사·암살자·골렘 중 하나에 최초 빙의하고 능력 선택을 마친다.
4. Enter/Space로 빙의 → 발각 → 저지를 끝까지 본다. 세 장면 모두 최초 몸이어야 하며 관찰/추격자는 나머지 3종이어야 한다.
5. 왼쪽 위 장면 제목·번호 없음, 오른쪽 위 SKIP ESC와 하단 대사/삼각형 있음. 픽셀 확대 시 그림 가장자리와 글자 격자가 일치해야 한다.
6. 같은 게임에서 다시 빙의하면 재생되지 않는다. 게임 오버 후 재시작하여 다른 몸에 최초 빙의하면 세 장면이 새 몸으로 바뀌어야 한다.
7. Window > General > Test Runner > PlayMode에서 StoryGameplayTests 실행. GPU 픽셀 검사는 그래픽 장치가 있는 Editor에서 실행한다.
8. Resources/FirstPossessionCutsceneArt를 선택하면 몸별 첫 빙의·발각·저지 그림과 화자를 Inspector에서 교체할 수 있다.

첨부 스크린샷에는 최신 develop에서 이미 없앤 장면 제목·ENTER 안내가 보인다. 기존 실행 파일을 다시 실행하는 것과 소스 변경 반영은 별개다. 수정 브랜치에서 재생성한 실행 파일 또는 해당 프로젝트의 Editor Play로 확인한다.

## 검증 결과 (2026-12-05)
- Unity 6000.0.82f1, 전용 복사본, Direct3D 11 / Intel Arc 130V GPU.
- StoryGameplayTests PlayMode: 39개 중 38개 통과, 1개 실패, 건너뜀 0개. 4종 × 3컷 연속 선택, 재시작, 누락 대체, 제목 비표시, GPU 픽셀 격자 검사는 모두 통과했다.
- 실패: TitleCancelsPendingStoryWithoutRestartingRun — Start를 기대하지만 Play. 수정 전 develop d869dad53에서도 같은 검사를 단독 실행해 동일 실패를 확인했다. 이번 PR에서 타이틀 흐름은 변경하지 않는다.
- 12장 그림의 GUID 참조·16:9 비율·Point/32 PPU/무압축/Mipmap Off·한글 글꼴 검사 통과. Scene/Prefab 변경 없음.
- Main 씬에서 직접 플레이 조작: NOT_RUN. PlayMode 구성요소 자동 검사와 구분한다.
- 사례별 결과와 기존 실패 재현 정보: FirstPossessionContinuity_validation.json.
