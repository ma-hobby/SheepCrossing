# Sheep Crossing - Phase 2

Unity 6 (6000.6.12f1) project.

1. Open this folder in Unity Hub.
2. Wait for script compilation.
3. Run `Sheep Crossing > Phase 2 > Generate Main Scene`.
4. Open `Assets/Scenes/MainScene.unity` and press Play.
5. Tune `GameConfig`, `SignalConfig`, and `TrafficConfig` under `Assets/SheepCrossing/ScriptableObjects/`.

See `Documentation/SheepCrossing_Spec_v1.2.md` for the Phase 2 specification.

Pedestrian demand patterns: 8 single-crosswalk routes + 8 two-crosswalk corner-to-corner trips. Each pattern has an independent spawn rate in TrafficConfig.

Note: Source-level static checks were performed, but Unity Editor compilation and play testing have not been performed in the package-generation environment.

Pedestrians already on a crosswalk continue to clear it after the pedestrian signal turns red. Probabilistic vehicle yielding and smooth following/braking are planned for Phase 3. Collision and rear-end crash judgement are deferred to Phase 4 or later. The Main Camera is placed at Z=+10 and looks toward the XY scene plane.
