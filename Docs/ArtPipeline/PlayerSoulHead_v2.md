# 플레이어 머리 위 영혼 v2

- 기준: 사용자가 첨부한 게임 UI 예시에서 중앙 기사 머리 위의 영혼.
- 원본: `Assets/_Project/Art/Characters/PlayerIdentity/SoulHead_Round_v2.png`.
- 생성: built-in `image_gen` 편집 모드, 투명 배경. 원본 생성 파일은 별도 보존했다.
- Unity: Single Sprite, 최대 64px, 32 PPU, Point, 무압축, 밉맵 없음. 플레이어 표시 크기 0.4, 높이 1.45유닛.
- 기존 영혼 캐릭터 이미지는 수정하지 않는다. 전용 머리는 그대로 표시하며 UV 절단·반타원 마스크·몸통 채색 처리는 제거했다.
- 적용 대상: 기사·마법사·암살자·골렘에 빙의한 플레이어. 같은 전용 영혼 이미지를 공용으로 사용한다.
- 영혼 상태에서는 `PlayerIdentityVisual`이 추가 외곽선과 머리 위 표시를 모두 끈다. 원래 영혼 스프라이트·색상·애니메이션은 유지한다.
- 4종 투명 PNG 미리보기와 비교 이미지는 `output/player-identity-four-forms`에 저장한다. 실제 게임에서는 기존 8방향 캐릭터 애니메이션 위에 영혼 이미지를 별도로 띄운다.

## 생성 프롬프트

Use case: precise-object-edit. Create a production game sprite, ONE SINGLE isolated floating SOUL HEAD, using the tiny cyan spirit floating immediately above the central knight in the attached screenshot as the exact design reference. Extract and faithfully redraw ONLY that little spirit. It has a round pear-shaped bulb head with a perfectly closed smoothly rounded U-shaped bottom, one narrow curling flame on the TOP, TWO simple dark navy vertical oval eyes. Pale icy cyan luminous body with white-blue outer edge and restrained cyan halo, matching the reference closely. NO mouth, NO chin, NO neck, NO tail below, NO band, NO horizontal line, NO extra ornament, NO separate ring. The flame connects seamlessly to the head at the top. Preserve original screenshot's charming high quality 2D pixel-art game style. Crisp intentional pixel steps, coherent 48x64 pixel sprite design shown enlarged without blur. Center the WHOLE single spirit in a square transparent canvas, fill about 65% canvas height with the spirit, generous transparent padding all around. Not a sprite sheet, not a character standing on ground, not a skull. No text, no background, no knight, no UI, no other objects. Actual transparent background. Target the reference spirit's clean smooth rounded bottom contour, not the old blue skull sprite.
