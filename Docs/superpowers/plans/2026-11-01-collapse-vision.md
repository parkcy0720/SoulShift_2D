# Collapse Vision Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace translucent, stepped collapse darkness with a fully occluding mask whose radius decreases continuously.

**Architecture:** Put the deterministic collapse-to-radius mapping in a small UI vision runtime assembly so Edit Mode tests can exercise it without scene setup. `CollapseVisionMask` consumes that mapping, smooths only radius, and sends an always-opaque body mask to the existing full-screen shader.

**Tech Stack:** Unity 6, C#, NUnit Edit Mode tests, uGUI shader

**Spec:** `docs/superpowers/specs/2026-11-01-collapse-vision.md`

## Global Constraints

- Body-form pixels outside the feather must be fully black.
- Radius anchors are exactly 100→9, 50→7, 30→5, 10→3.5, 0→2.5 world units.
- Soul form remains unmasked and HUD/menu layering remains unchanged.

## Review Focus

- Collapse values outside 0–100 clamp to the nearest endpoint.
- Every interval interpolates continuously without stage jumps.
- Entering body form cannot expose enemies through a transient opacity fade.
- Pausing preserves the current mask state.
- Missing camera or non-run screens still disable the mask safely.

---

### Task 1: Continuous, fully occluding collapse vision

**Files:**
- Create: `Assets/_Project/Scripts/UI/Vision/SoulShift.UI.Vision.asmdef`
- Create: `Assets/_Project/Scripts/UI/Vision/CollapseVisionProfile.cs`
- Create: `Assets/_Project/Scripts/UI/Vision/Tests/Editor/SoulShift.UI.Vision.EditorTests.asmdef`
- Create: `Assets/_Project/Scripts/UI/Vision/Tests/Editor/CollapseVisionProfileTests.cs`
- Modify: `Assets/_Project/Scripts/UI/CollapseVisionMask.cs`
- Modify: `Assets/_Project/Art/UI/Shaders/VisionMask.shader`

**Interfaces:**
- Produces: `CollapseVisionProfile.EvaluateRadius(float collapseValue) -> float`
- Consumes: `CollapseSystem.Value` and the existing mask material properties

- [ ] **Step 1: Write failing radius-profile tests**

Test all five anchors, the four interval midpoints (75→8, 40→6, 20→4.25, 5→3), and endpoint clamping.

- [ ] **Step 2: Run the Edit Mode tests and verify RED**

Run the `SoulShift.UI.Vision.EditorTests` assembly in Unity batch mode.
Expected: FAIL because `CollapseVisionProfile` does not exist.

- [ ] **Step 3: Implement the minimal radius profile**

Add `public static float EvaluateRadius(float collapseValue)` using clamped piecewise-linear interpolation across the approved anchors.

- [ ] **Step 4: Run the Edit Mode tests and verify GREEN**

Run the same Unity test assembly.
Expected: all profile tests pass.

- [ ] **Step 5: Integrate the profile and opaque shader behavior**

Use the continuous radius in `CollapseVisionMask`, set body darkness immediately to 1, disable the mask for soul form, reduce `edgeSoftness` to 0.6, and remove shader opacity modulation that can reveal outside pixels.

- [ ] **Step 6: Verify compilation and tests**

Run the Edit Mode test assembly and inspect Unity logs for compile errors.
Expected: exit code 0 with all tests passing and no compiler errors.

- [ ] **Step 7: Commit**

Commit source, tests, shader, Unity metadata, spec, and plan with an issue-linked message.
