# Open Forest Clearing Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans to implement this approved plan inline.

**Goal:** Apply the approved v02 low passable decoration layout to the existing forest, with trees only at the perimeter.

**Architecture:** Preserve ground, world bounds, camera, lighting and boss systems. Extend forest settings/generation with a deterministic sparse clearing layout and update only the ForestMap prefab through a dedicated prop-layout rebuild command. Never recreate Main or rewrite UI assets.

**Tech stack:** Unity 6000.0.82f1, C#, existing Forest Kit v6 art, Editor/PlayMode tests.

- [x] Register issue; preserve unrelated local changes and use separate feature branch.
- [x] Add a meaningful regression test that rejects current interior blockers/landmarks, checks low passable groups and tree-only perimeter. Observe failure.
- [x] Add approved layout settings and deterministic clusters using existing passable art at reduced size; remove interior landmarks/depth modules in clearing mode. Preserve original generic prop collider rules.
- [x] Add dedicated rebuild of ForestMap props/modules only so Main references, ground Tilemaps, boundaries and existing boss prefab remain intact. Update settings and actual prefab.
- [x] Verify edit/play behavior, generation repeatability, safe spawn, collision-free interior, border boundary and boss regressions; render actual overview/gameplay.
- [x] Document issue, changes, verification and actual limitations. Preserve v01/v02 preview source versions.
