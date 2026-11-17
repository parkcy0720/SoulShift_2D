# Story gameplay integration #512

Implement inline using the executing-plans workflow. Preserve the approved first eleven cuts and the user's existing workspace changes; use the revised five-cut liberation ending. The user authorized publishing to the existing PR #519 and reporting the completed game integration.

- [x] Add regression tests for start/clear deferral, sequence skip, pause ownership and run reset.
- [x] Export exact native world frames, palette, bitmap font and dialogue into Unity Resources. Keep 320×180 and Point filtering; composite the dialogue and bottom skip label in the same pixel buffer.
- [x] Add a Main-only story controller and directly connect it in Main and MainSceneBuilder. Defer new-run and clear transitions, subscribe to existing possession/collapse/RunClock signals, queue non-boss interstitials behind selection and possession animations.
- [x] Verify in Unity: intro six cuts, actual possession animation and selection, first collapse threshold, scheduled 300/600/900-second bosses and their real entrances/deaths, five revised ending cuts and visible Clear results. 15/15 PASS.
- [x] Record actual verification in PlayMode_Final15.json and Main_Playthrough.txt; update existing issue #512 and PR #519.

Files: Core/GameFlow.cs (optional transition deferral), Core/PauseReason.cs (Story ownership), UI/Story/* (renderer/view/controller), Resources/StoryCutscenes/* (generated runtime data), UI/Tests/Story/* (reflection-based integration tests), reports/... (export and validation).
