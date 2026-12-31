# Sheep Crossing Changelog v1.2

Date: 2026-12-31

## Camera rendering fix
- Positioned Main Camera at world Z=+10 while retaining its default -Z viewing direction.
- Set explicit near/far clipping planes so SpriteRenderer geometry at Z=0 to negative Z remains in front of the camera.
- `CameraShortSideFitter` remains responsible only for orthographic framing, not camera position.

## Specification correction
- Corrected the Phase 2 specification to state that vehicle yielding to pedestrians is not implemented yet.
- Added Phase 3 scope: configurable probabilistic yielding, yielding stop position, pedestrian-clearance restart, and smooth vehicle following/braking.
- Deferred vehicle rear-end and vehicle-pedestrian collision judgement to Phase 4 or later.
- Removed the previous README statement that implied yielding and collision events were already implemented.

## Validation
- Static source and documentation checks performed.
- ZIP integrity checked.
- Unity Editor compilation, Play-mode behavior, and actual Game-view rendering were not run in this environment.
