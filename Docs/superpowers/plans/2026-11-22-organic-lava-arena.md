# Organic lava and compact boss arena implementation plan

**Goal:** Restore the approved reference's flowing fissures and fractured basalt shores; reduce the playable area only during boss encounters.

**Authority:** User directly requested new lava assets and implementation on 2026-11-22. Design decisions below are implementation choices, not previously approved issue values. Initial arena size 50x34 versus 70x46, exposed in Inspector; optional size feedback requested while art work proceeds.

**Design:** Replace the runtime's block pool renderer with seeded continuous meandering channels. Protect a connected network of ordinary two-unit floor blocks around existing collisions. Sample one signed field for the visible hot interior and damage queries, so cool basalt banks are safe. Generated material art supplies restrained flowing lava and broad basalt plates. Bake seamless per-cell sprites from a shared world atlas at 32 PPU, Point filtering. Keep v1 sources and captures for comparison.

BossCombatArena owns temporary bounds, four physical boundary colliders and visible boundary props. MapBounds exposes runtime overrides to camera, spawns and patterns without changing serialized exploration extents. Apply before Warden generation, retain through overlapping bosses and restore only when no boss survives; reset on new run, terminal states and disable. Keep current shared scene and UI edits intact. Reuse existing boss events; no change to attacks, immunity or normal exploration size.

**Tech:** Unity 6000.0.82f1, URP 2D, C# rules assembly, NUnit, built-in image generation.

- [x] Preserve v1, current Main/UI edits and reference.
- [x] Generate new lava/basalt source and versioned material PNGs; save prompt and generation provenance.
- [x] RED then GREEN: organic layout coverage, deterministic generation, non-grid contour, blocked props, connected protected two-unit routes and exact hot-field queries.
- [x] Implement texture/shore rasterizer and connect Warden runtime with same field for art/damage.
- [x] RED then GREEN: temporary MapBounds overrides, encounter size/colliders, actors/camera/spawn consistency, overlap/defeat/restart cleanup.
- [x] Connect prefab/settings/Main through existing editor without replacing other edits; preserve old screenshots.
- [x] Run new and related Unity suites; capture actual 640x360 gameplay and compact arena overview, inspect and adjust.
- [x] Review final changes, record limitations and comparison. No push or PR before user reviews.

## Verified results

- User approved 50x34 on 2026-11-22 while work continued; exploration remains 70x46.
- Preserved pre-request Main/UI changes; did not restore unrelated existing user edits.
- Built-in image generation produced the new source. Four readable Point material PNGs were exported/imported. Prompt saved in ArtDeliverables/v2/Source/generation.json.
- Rules RED: missing LavaRiftLayout, then GREEN. Arena RED: actual Unity smoke assertion missing component, then GREEN PlayMode.
- Review found subpixel visual/damage disagreement; regression RED, then quantized query GREEN. Capsule shores and mixed BFS tie order remove the block/grid contour.
- Actual render exposed final-front ash update being skipped by cache: PlayMode RED 1/1 failed, then transition-completion refresh GREEN.
- Latest Unity EditMode 35/35, PlayMode 11/11 (7 Warden + 4 existing theme), pure rules 21/21. Current gameplay and overview saved; prior v1 and two v2 iterations preserved.
- Runtime snapshots/captures have no overlay HUD; no long manual balance session performed. No push/PR or issue messages.
