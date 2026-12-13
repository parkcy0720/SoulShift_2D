# SOUL SHIFT Forest Kit — Final v6

v5 검수 피드백을 반영한 에셋·연결 자료입니다. 기존 ForestMapGenerator를 대체하지 않습니다.

## 피드백 반영 결과
| 문제 | 변경 |
|---|---|
| 특정 예시 좌표에서만 사용할 수 있는 흙 87장 | 256개 잔디 위상 × 모서리 16조합 = 4096개 완전한 세트 |
| 다른 풀을 쓰는 dirt_wang과 단색 흙 | 잔디·흙 모두 같은 좌표 위상으로 원본 질감을 샘플링 |
| 소품 알파가 대부분 240~254 | 일반 소품 12종에 threshold 128 적용: 알파 0/255만 허용 |
| 접지 그림자 | 2종 반투명 유지 |
| 소품 가운데 pivot | 발밑 pivot 메타데이터와 명시적으로 실행하는 임포트 함수 제공 |
| 데모 씬 생성 도구 | 제거. 새 씬·레이어·충돌·MapBounds를 만드는 코드 없음 |
| 원본 22MB | 게임용 Assets에서 제외. 재생성에 필요한 입력 2장만 Authoring에 제공 |
| 연못 2개 | forest_pond 타원 소품 제거. 석재 둑 depth_pond 모듈 하나로 통일 |
| 단차 주변 사각 배경 | 연못·단차의 바깥 잔디를 투명하게 분리하여 아래 지면이 보이도록 수정 |

## 폴더
- Assets/SoulShiftForest/: 실제 게임용 PNG. 이 폴더만 Unity Assets에 복사합니다.
- Integration/Editor/ForestArtV6.cs: ForestMapGenerator에서 호출할 선택적 연결 함수. 프로젝트의 Editor 폴더에 복사합니다.
- Authoring/rebuild/depth_grass.png 및 dirt_texture.png: 요청한 입력 2장의 실제 원본 바이트.
- Authoring/generate_ground.py: 위 두 입력만으로 전체 지면 타일을 재생성하는 독립 스크립트. Pillow 필요.
- Preview/: 전체 예시 맵, 640×360 중앙 범위, 깊이 타일 확대, 다른 80×56 맵과 부분 확대.
- example_layout.json: 기존 예시 맵의 새 타일 이름과 소품 좌표.
- depth_modules.json: 고정 모듈 조립 순서.
- prop_import_metadata.json: 소품별 크기·알파 정책·발밑 pivot.
- QA.json: 실제 수치 검사 결과. Unity 실행 검증은 별도입니다.

## 새 흙길 만드는 규칙
`ground_pPPP_mMM.png` 에서 PPP는 0~255의 지면 위상, MM은 0~15의 흙 마스크입니다.
위상 = mod(y,16) × 16 + mod(x,16). 좌표는 왼쪽 위 원점, x 오른쪽, y 아래쪽입니다.
흙 모서리 비트: NW=1, NE=2, SE=4, SW=8. 0=잔디, 15=전부 흙.
필요한 모서리 조합을 고르고 같은 위상 파일을 사용합니다. 모서리는 인접 셀과 공유하는 **정점 데이터**에서 읽어야 합니다. 각 셀에서 모서리를 독립적으로 랜덤 설정하면 틈이 납니다.

예: (x=17,y=18) 은 phase 33. 북서·북동만 흙이면 mask 3 → ground_p033_m03.png.
80×56 크기에 제한되지 않습니다. 16칸마다 연속 지면 패턴을 반복합니다.
Unity 아래쪽 원점 셀을 쓴다면 topY = mapHeightTiles - 1 - unityY 로 변환합니다. 좌표계를 섞지 마세요.

재생성:
`python Authoring/generate_ground.py --output /원하는/출력폴더`
다른 곳에 둔 입력을 쓰려면 `--inputs /입력/rebuild` 를 추가합니다. 이전 v5 폴더나 작업자의 절대 경로가 필요하지 않습니다.

## ForestMapGenerator 연결
실제 ForestMapGenerator 소스가 제공되지 않아 그 클래스에 대한 직접 패치는 하지 않았습니다.
1. PNG를 복사한 뒤 ForestArtV6.ConfigureImports() 를 명시적으로 한 번 호출합니다.
2. 기존 생성기의 모서리 정점 데이터로 Mask(nw,ne,se,sw)를 만듭니다.
3. GroundPath 또는 GetGroundTile 로 타일을 받아 **기존 Ground Tilemap에** 놓습니다.
4. 기존 Props 정렬, 충돌, MapBounds, 적 스폰 검사 로직을 유지합니다.

C# 연결 함수는 Editor 전용입니다. 런타임에 AssetDatabase를 사용할 수 없습니다. 생성된 Tile을 런타임에 쓰려면 기존 생성기의 저장/직렬화 또는 런타임 로딩 방식에 맞춰야 합니다.
GetGroundTile은 메모리 Tile을 캐시에 반환하므로, 생성기가 씬/프로젝트 에셋을 영구 저장하려면 그 생성기의 기존 저장 절차가 필요합니다. 이 도구는 임의의 Tile 에셋이나 씬을 만들지 않습니다.

## 발밑 기준과 그림자
일반 소품의 pivotY는 실제 불투명 영역의 맨 아래를 기준으로 계산했습니다. 그림자는 가운데 기준입니다.
전체 예시 미리보기의 소품 좌표는 PNG 왼쪽 위 픽셀 위치이므로, 그대로 발밑 위치에 넣으면 어긋납니다. PropWorldPosition 또는 메타데이터로 변환하세요.
발밑 pivot만으로 Y 정렬이 활성화되지는 않습니다. 기존 프로젝트의 SortingGroup/투명 정렬 정책을 그대로 연결해야 합니다.
기본 Import: 32 PPU / Point / None compression / Mipmap Off / Clamp / Full Rect / Single Sprite.

## 고정 모듈과 충돌
연못 5×4, 흙 단차 4×3, 벽 3×1은 랜드마크 모듈입니다. 모듈 크기를 임의 확장하는 RuleTile은 아닙니다.
반드시 지면을 남긴 채 Depth Details 같은 별도 Tilemap 위에 얹습니다. 바깥이 투명합니다.
물·벽·단차의 충돌은 기존 생성기에서 별도 지정해야 합니다. 그림의 높낮이는 실제 상층 보행/점프 기능이 아닙니다.

## 저장소에 올릴 범위
기본: Assets/SoulShiftForest, 필요한 Integration 코드와 메타데이터. Preview는 선택입니다.
Authoring은 Unity Assets 밖의 별도 제작 자료로 보관합니다. 과거의 22MB 생성 원본은 이 패키지에 복제하지 않았습니다.

## 검증 범위
전체 조합 존재, 타일 크기, 마스크 경계 호환, 소품 알파 분포, 입력 파일 해시, 80×56의 다른 흙길 배치를 확인했습니다.
Unity 에디터 컴파일·렌더링·기존 ForestMapGenerator 통합은 실제 프로젝트에서 확인해야 합니다.
조명은 질감에 그린 명암만 포함합니다. 최종 어두운 숲 분위기는 프로젝트 URP 2D 조명에서 맞춥니다.
