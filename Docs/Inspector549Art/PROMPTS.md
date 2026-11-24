# Built-in image_gen prompts

Reference for both calls: `ApprovedPreview/boss2-inspector-map-v2.png`. These are production prompts for source generation, not a promise of pixel-exact sprite geometry. The raw returned PNGs are retained in `Source`.

## Environment atlas (transparent_background=true)

Use case: stylized-concept. Produce production SPRITE SOURCE ART for the exact supplied SoulShift 2D approved map. The input is a STYLE AND OBJECT DESIGN reference, not an edit target. Create a SQUARE 4 by 4 sprite atlas with exactly 16 isolated objects, one object centered within each equal square cell, generous transparent gutters of at least 15% cell width. TRUE TRANSPARENT RGBA background, no checkerboard, no text, labels, borders or grid lines. Keep the approved map's muted mauve stone, purple foliage, indigo shadows, carved eye and crescent iconography, top-down orthographic RPG camera. Consistent crisp medium resolution 16-bit pixel clusters, no smooth digital painting, no soft bloom, no anti-aliasing. These will be downscaled with nearest-neighbor into 32 PPU assets. Each object entirely inside its cell, no overlap, no ground rectangle or scenery backdrop. Ground objects are flat overhead, upright structures show their front and top matching the reference.

Strict reading order rows 1 through 4:

ROW1: (1) full purple-leaf gnarled ancient tree A with exposed dark brown roots and dark contact shadow; (2) full purple-leaf ancient tree B, different silhouette, same density, no cut off; (3) the broken left crescent eye arch from reference, open curved stone crescent arch with eye carving and sparse moss, include base stones; (4) the right low broken eye shrine from reference, eye-carved upright stone on low broad cracked slab with sparse moss and 2 broken short column stubs.

ROW2: (5) small weathered tree stump with a few purple leaves, NO mushrooms; (6) partially buried gray-violet eye-marked stone; (7) compact violet fern cluster, no rocks; (8) low gray-purple rubble and moss cluster.

ROW3: (9) sparse purple fallen leaf scatter, isolated transparent spaces; (10) short curved fragment of ancient circular flat paving, broken separated slate slabs; (11) flat thin dark root with a few tiny leaves, no trunk; (12) small ruined column stump, silver-gray weathered stone.

ROW4: (13) single dormant special sensor plate: flat rectangular inlaid dark slate tile, thin muted pale violet border and clearly engraved simple watching eye, shallow foreshortening, no cast pillar or raised pedestal, NO glow spill; (14) IDENTICAL plate geometry, same size and orientation as cell13, triggered version with amber orange eye and thin amber rim; (15) short horizontal three-segment track made of THREE plates matching cell13 with faint violet grooves between them, flush ground, NO glow spill; (16) sparse low muted moss and pale lavender grass cluster, no flowers or mushrooms.

Do not add any characters, floors, glowing magic circles, lanterns or unrelated assets. The two plate states must be exactly same silhouette. All sixteen isolated source objects are distinct, large and legible inside their equal cells. Background genuinely transparent; crisp hard alpha edges except restrained contact shadows.

## Ground material (transparent_background=false)

Use case: stylized-concept. Production seamless TOP-DOWN GROUND MATERIAL texture for the approved SoulShift2D inspector forest screenshot reference. Generate ONE square full-bleed seamless material, no scene or objects. Match ONLY the reference's central muted gray-mauve packed earth and desaturated indigo moss ground. Crisp medium resolution pixel art with small 1-3 pixel irregular clusters at a logical 256x256 pixel scale; output can be enlarged but pixel edges remain sharp, no blur. Uniform overhead orthographic texture, no perspective, no lighting gradient, no vignette, no focal composition. Low contrast, muted mid-dark values, not too dark under game lights. Predominantly slate mauve-gray soil (#55505f approximate) with intermittent subdued blue-green moss (#3e5051), charcoal tiny pebbles and a few muted mauve small leaf fragments; broad subtle organic material variation, NOT dense noisy confetti, checkerboard, bricks, repeated tiles or strongly colored purple carpet. No plants, tree roots, ruins, slabs, eyes, glyphs, characters, shadows, mist or glow. The entire canvas is ground, edges must repeat seamlessly on all four sides. Intended to be divided into contiguous 32x32 tiles at 32 PPU. Preserve clear combat VFX readability: small ground detail amplitude, no bright pixels.
