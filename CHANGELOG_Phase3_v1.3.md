# Sheep Crossing — Phase 3 v1.3

## Phase 3 implementation

- Added configurable pedestrian-yield probability for vehicles approaching their first crosswalk.
- Yield decisions are sampled once per vehicle/crosswalk encounter and remain stable while the encounter is active.
- Yielding vehicles brake smoothly toward the stop line and resume after the conflicting pedestrian clears the crosswalk.
- Added vehicle deceleration and time-headway settings to GameConfig.
- Added vehicle following control using leader speed, available gap, minimum gap, and time headway.
- Prevented a new vehicle from spawning on top of a vehicle still occupying its lane entrance.
- Exposed yield decision and yielding state in SheepInspectorState.

## Camera correction

- Set Main Camera Z position to -10 in both the scene generator and the committed MainScene.

## Initial tunable values

These are provisional starting values, not validated balance values:
- Vehicle pedestrian-yield probability: 0.50
- Vehicle deceleration: 3.0 world units/s²
- Minimum following gap: 0.55 world units (existing Phase 2 value)
- Vehicle following time headway: 1.5 simulation seconds

## Deferred

- Vehicle-vehicle collision adjudication.
- Vehicle-pedestrian collision adjudication.
- Accident event handling and score effects.

## Verification status

Source and serialized scene/configuration changes were reviewed for consistency. Unity Editor compilation and runtime playtesting have not been performed from this environment.
