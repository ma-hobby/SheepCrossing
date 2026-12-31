# Phase 4 v1.4 — Collision detection and accident handling

## Scope

Phase 4 implements collision detection and the selected accident response:

- When a collision occurs, only the sheep involved in that collision are removed.
- The simulation, signal controller, and all unrelated sheep continue.
- Accident-involved sheep are not counted as successful route completions.
- Accident count and the number of removed vehicles/pedestrians are displayed in the runtime panel.

## Collision detection

- Vehicle–pedestrian collisions are detected.
- Vehicle–vehicle collisions are detected.
- Pedestrian–pedestrian contact is not treated as an accident in this phase.
- Detection uses the relative movement segment between consecutive simulation steps (swept-position check), reducing the chance that fast-moving sheep pass through one another between checks.
- Collision radii are based on the current rendered sheep sizes: vehicle 0.11 world units and pedestrian 0.08 world units.

## Validation status

- Repository source updated on `main`.
- Unity Editor compilation and Play Mode tests have **not** been run as part of this change.
- Collision thresholds and behavior require in-Unity testing and may need tuning.
