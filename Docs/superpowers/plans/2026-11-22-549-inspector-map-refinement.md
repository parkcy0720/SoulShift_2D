# Inspector map refinement implementation plan

Goal: Preserve approved art; move large props to the edge, increase plates 20→28, guarantee repeated random respawn, compact Inspector arena 50×34→40×28 using existing encounter boundaries. Other boss arenas remain 50×34; exploration restores on exit.

User requested these changes directly. Values 28 and 40×28 are implementation choices.

- [x] Run modified Main PlayMode tests to reproduce count, bounds and prop placement failures.
- [x] Add per-Inspector size in BossCombatArena; place raised props using arena extents; increase plate count.
- [x] Verify repeated consumption maintains 28 plates and changes only consumed location with ≥2-unit clearance.
- [x] Run Inspector tests and existing arena regression tests, preserve earlier capture, capture revised Unity view and record results.

Final verification: EditMode 68/68, PlayMode 22/22. Latest develop integrated in isolated PR worktree.
