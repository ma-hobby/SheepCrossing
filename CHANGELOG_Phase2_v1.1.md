# Phase 2 Changelog v1.1

Date: 2026-12-31

## Inspector state
- Added `SheepInspectorState` MonoBehaviour to every spawned sheep.
- Inspector fields expose route ID, participant type, distance, speed, route length, normalized progress, pedestrian crossing leg, crossing commitment, current signal group/aspect, motion state, and stop reason.
- No on-screen debug overlay or debug Console output was added.

## Pedestrian crossing behavior
- Removed pedestrian signal stopping at the route midpoint.
- Pedestrians now wait before entering a crosswalk when its signal is red.
- Once committed to a crosswalk, pedestrians continue to its end even if the signal changes to red.
- For composite routes, pedestrians wait at the corner between crossings when the second crosswalk signal is red, then complete the second crossing once admitted.
- Following-gap constraints remain active and are exposed as `FollowingAnotherSheep` / `Following gap` in the Inspector state.

## Validation
- Static source checks and ZIP integrity checks performed.
- Unity Editor compilation and Play-mode tests not performed in this environment.
