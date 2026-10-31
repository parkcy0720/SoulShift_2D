# Collapse Vision Design

## Goal

Make collapse-driven vision denial hide world information outside the player's visible radius instead of merely dimming it.

## Approved behavior

- While the player is in a body, pixels outside the vision radius are fully black.
- A narrow 0.6-world-unit feather separates the visible area from the black area.
- The vision radius changes continuously with collapse value through these anchors: 100→9, 50→7, 30→5, 10→3.5, 0→2.5 world units.
- Radius movement is smoothed so normal collapse changes do not pop, but opacity is never interpolated through a translucent state.
- Soul form has no collapse mask.
- The mask continues to follow the player's viewport position and stays below HUD and menu panels.

## Validation

- Edit Mode tests cover every anchor, midpoint interpolation, and clamping outside 0–100.
- Unity compilation and the relevant Edit Mode test assembly must pass.

