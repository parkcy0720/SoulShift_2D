# Story gameplay integration #512

Implement inline using the executing-plans workflow. Preserve the approved fourteen-cut artwork and the user's existing workspace changes; no commit or publish requested.

- [ ] Add regression tests for start/clear deferral, sequence skip, pause ownership and run reset.
- [ ] Export exact native world frames, palette, bitmap font and dialogue into Unity Resources. Keep 320×180 and Point filtering; composite the dialogue and bottom skip label in the same pixel buffer.
- [ ] Add a Main-only automatic story controller. Defer new-run and clear transitions, subscribe to existing possession/collapse/RunClock signals, queue non-boss interstitials behind selection and arrival cinematics.
- [ ] Verify in Unity: intro six cuts, first successful possession, first remaining-collapse threshold (Inspector-configurable default 25%), scheduled 300/600/900-second bosses, ending three cuts before results. Skip ends only the current group.
- [ ] Record actual verification and remaining limitations in issue #512 and this report.

Files: Core/GameFlow.cs (optional transition deferral), Core/PauseReason.cs (Story ownership), UI/Story/* (renderer/view/controller), Resources/StoryCutscenes/* (generated runtime data), UI/Tests/Story/* (reflection-based integration tests), reports/... (export and validation).
