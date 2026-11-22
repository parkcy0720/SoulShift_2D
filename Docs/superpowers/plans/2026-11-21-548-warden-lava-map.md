# Issue 548 Warden lava map implementation plan

**Goal:** Install the approved Ashfall Chainwood art as the first boss map, with random fixed lava pools covering about 30% of navigable floor, two-unit safe routes, immediate/one-second 10 damage and golem/soul immunity.

**Authority:** User approved the art direction and explicitly requested implementation. Live #548 and #547 were read on 2026-11-21 using authenticated GitHub CLI. #548's two-unit routes and player-wide one-second re-entry gate are approved trial values. Source is develop d12e36cc; work is isolated in `Implementation`, branch `feat/548-warden-lava-map`. No push, merge or issue messages are part of this request.

**Architecture:** Existing BossDirector events and BossMapThemeController expansion remain the source of lifecycle/visual timing. Add a read-only point visibility query to the theme controller. A separate WardenLavaMap component owns generated tile layers and lava exposure. It uses existing PlayerStateController.TakeDamage and does not change boss attacks or player state ownership. Preserve existing colliders, spawn bounds, lights and postprocessing. The as-yet-unmerged #547 shared interface is isolated behind the local lava immunity/exposure boundary; do not claim #547 complete or implement other map effects.

**Tech stack:** Unity 6000.0.82f1 URP 2D; 32 PPU; NUnit EditMode/PlayMode; standalone C# rules assembly.

## Tasks

- [x] Baseline: run existing map-theme EditMode tests in the isolated checkout. Sandbox account cannot resolve the Unity license; use the user's existing licensed editor without altering licensing settings.
- [x] Write rules tests first: multiple seeds, deterministic maps, approx. 30% **visible damaging molten area**, static layout, minimum two-unit routes, blocked original props, mask orientation, soul/golem immunity, continuous exposure/re-entry/pause/reset.
- [x] Implement `LavaLayout.Generate(columns, rows, seed, blocked)` on two-unit blocks. Choose irregular multi-pool candidates without disconnecting safe blocks. Calculate molten area from the same 32px shore geometry used by the supplied lava tiles, excluding the safe rock rim. Do not silently equate raw pool bounding boxes with hazardous area.
- [x] Add runtime adapter and visibility query. One fixed generated layout per boss entry. Wait for entrance/field transition, pause all exposure time while suspended, clear damage immediately on defeat and reset all generated state on restart/disable/terminal states. Visual restoration follows existing expanding front.
- [x] Import approved PNG/meta files into a new map art folder. Add art/settings asset, standalone WardenLavaMap prefab, approved Warden prop replacements and one explicit instance in Main. Supply an idempotent editor builder and preview capture utility. Do not recreate the shared Main scene.
- [x] Verify: rules suite, asset/prefab/scene wiring tests, actual player HP integration and lifecycle PlayMode tests, and an actual Unity-rendered overview/camera capture. Record environment limitations and distinguish passes from unexecuted checks.

## Review focus

1. Existing trees/logs/pillars have blocking colliders in this develop snapshot (#524): rasterize them conservatively and preserve them; do not rely on superseded all-props-passable notes.
2. Damaging pixels must match molten interior, not transparent outer shore or cool rock rim. Use top-down image pixel Y versus world Y correctly.
3. Pause/field expansion must freeze the re-entry gate, not merely suppress HP subtraction while allowing the clock to elapse.
4. Defeat, restart, disable and a later boss must leave no lava damage or generated-object leaks; another boss's map must not be recolored/replaced.
5. A missing/misconfigured art set or disconnected collision raster must fail safely and explicitly, without silently drawing lava that cannot be damaged or damaging invisible ground.

## Work log

- Setup: made an independent local clone under the writable workspace; existing checkouts were not edited. Remote develop was fetched, unchanged at d12e36cc.
- Scope ruling: #547 is assigned to another contributor and no linked PR exists. Keep #548's narrow receiver boundary replaceable and document the outstanding shared-interface integration; do not duplicate four map systems.

- RED evidence: pure rules tests failed before the rules existed; PlayMode wiring/HP tests failed before WardenLavaMap existed.
- Review: a separate read-only code review found loss of layout on overlapping boss entry. Preserve the same layout during suppression and resume only after another boss dies and theme 0 returns. The normal-encounter PlayMode test now checks identical layout identity through this path.
- Integration test also caught cleanup being skipped by the stable-visual early return after the final restoration frame. Cleanup now precedes the cache return; actual EnemyHealth death and eventual null layout pass.
- Verified in Unity 6000.0.82f1: EditMode 28/28 (15 rules, 3 asset/prefab, 10 existing theme tests); new PlayMode 5/5. Graphics-enabled normal Main entry produced gameplay.png and overview.png using the existing URP pipeline and lighting.
- Main serialization cleanup: retain only the new prefab document/root (58 added lines); remove unrelated auto-saved default fields/document ordering. Restore unrelated Unity importer/settings upgrades after testing.
- Render review: viewed both actual PNGs. Boss/player remain visible; original global lighting retained. Generated lava is block-based with pixel shore transitions; the capture is a static environment render without overlay HUD, not a gameplay recording.
- Final existing map-theme PlayMode regression: 4/4 passed, including actual boss entry, cinematics, pause/reactivation, defeat and restart. Final total: 37 distinct Unity tests passed. Standalone rules rerun: 15/15 passed. `git diff --check` passed after restoring unrelated importer/settings changes.
