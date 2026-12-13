# 교차 광선 v2

- 실제 공격은 양방향 선 2개(4갈래)가 45도 회전한다. 기존 여러 갈래 예고는 시작 방향 4갈래와 끝 방향 4갈래를 함께 그린 것이다.
- 사용자 요청으로 `showEndDirectionGuide=false`를 기본으로 해 시작 방향 4갈래만 보여 준다. 보조선 기능은 Inspector에서 다시 켤 수 있다. 예고 명도는 `telegraphArtAlpha=0.9` 시험값으로 높이고 폭·길이·회전·피해는 유지한다.
- 프리즘 중심 6개 PNG(`PrismCross_Hub_v1_01~06`)는 각각 40×40·12FPS·기존 meta/GUID 유지. 상아색 핵·보라 수정·금빛 네 방향 룬으로 교체하고 보스 몸보다 앞에 표시한다.
- 기존 BeamTile 48×19, Warning 48×7의 PNG·meta·반복 설정은 유지한다. 발사 폭 0.6유닛은 실제 판정과 그대로 같다. 예고와 발사가 모두 같은 두 선(네 갈래)을 사용한다.

제작 출처: 내장 image_gen, dark-fantasy chunky pixel-art / ivory-gold lens / violet runes / true transparency / 6-color palette / consistent cell anchors. 격자를 나눈 뒤 원본 비율을 유지해 정사각 여백에 넣고, 전체 프레임에 같은 배율·중심으로 최근접 축소·6색·이진 알파를 적용했다. 기존 PNG 규격·프레임 수·32 PPU·Point·GUID/internalID는 유지한다. 개별 모션의 재생 시간은 변경하지 않았다.
