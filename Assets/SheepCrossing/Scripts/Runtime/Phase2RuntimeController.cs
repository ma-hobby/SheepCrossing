using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SheepCrossing.Configuration;
using SheepCrossing.Geometry;

namespace SheepCrossing.Runtime
{
    public enum SignalMode { Automatic, Manual }
    public enum SignalPhase { NorthSouth, EastWest }
    public enum SignalAspect { Red, Yellow, Green }
    public enum SignalStage { Green, PedestrianClearance, Yellow, AllRed, ManualReturnAllRed }

    /// <summary>Phase 2 runtime: fixed-step simulation, signals, demand generation and simple sheep rendering.</summary>
    public sealed class Phase2RuntimeController : MonoBehaviour
    {
        private sealed class Sheep
        {
            public GameObject gameObject;
            public GameObject visualObject;
            public RouteMarker route;
            public float distance;
            public float speed;
            public Vector3[] points;
            public float[] cumulativeLengths;
            public float[] stopDistances;
            public SignalGroup[] crossingGroups;
            public SheepInspectorState inspectorState;
            public bool pedestrianCrossingCommitted;
            public int pedestrianLegIndex;
            public bool yieldDecisionMade;
            public bool yieldingForPedestrians;
            public bool yellowDecisionMade;
            public bool proceedOnYellow;
            public Vector3 previousPosition;
            public Quaternion previousRotation;
            public bool accident;
            public bool completed;
        }

        private sealed class RouteDemand
        {
            public RouteMarker marker;
            public float nextSpawn;
            public float multiplier = 1f;
        }

        private SceneConfigReferences config;
        private readonly List<Sheep> sheep = new List<Sheep>();
        private readonly List<RouteDemand> demands = new List<RouteDemand>();
        private System.Random random;
        private Texture2D sheepTexture;
        private Font uiFont;
        private Sprite sheepSprite;
        private SheepSpriteSet directionalSprites;
        private float realElapsed;
        private float simulationElapsed;
        private float accumulator;
        private float signalElapsed;
        private float demandElapsed;
        private int demandChangesDone;
        private int score;
        private int completedVehicles;
        private int completedPedestrians;
        private int accidentCount;
        private int accidentVehicleCount;
        private int accidentPedestrianCount;
        private float totalWaitingSeconds;
        private int remainingAtEnd;
        private int finalScore;
        private bool finished;
        private bool initialized;
        private bool gameStarted;

        private SignalMode mode = SignalMode.Automatic;
        private SignalPhase phase = SignalPhase.NorthSouth;
        private SignalStage stage = SignalStage.Green;
        private float stageElapsed;
        private SignalPhase phaseAfterAllRed = SignalPhase.EastWest;

        private float DurationReal => config != null && config.game != null ? config.game.gameDurationRealSeconds : 60f;
        private float TimeScale => config != null && config.game != null ? config.game.gameTimeScale : 3f;
        private float Step => config != null && config.game != null ? config.game.simulationStepSeconds : 0.05f;
        // Converts real-world meters to the scene's world units using the configured lane width.
        private float WorldUnitsPerMeter =>
            config.geometry.laneWidthRatio * config.geometry.cameraShortSideWorldUnits /
            Mathf.Max(0.001f, config.game.referenceLaneWidthMeters);

        private void Start()
        {
            config = GetComponent<SceneConfigReferences>();
            if (config == null)
            {
                config = FindObjectOfType<SceneConfigReferences>();
            }
            if (config == null || config.geometry == null || config.game == null || config.signals == null || config.traffic == null)
            {
                Debug.LogError("Phase 2: configuration references are missing. Regenerate MainScene using the Phase 2 project.");
                enabled = false;
                return;
            }
            int seed = config.traffic.useFixedRandomSeed ? config.traffic.randomSeed : Environment.TickCount;
            random = new System.Random(seed);
            uiFont = Resources.Load<Font>("NotoSansJP-Regular");
            if (uiFont == null)
                Debug.LogError("Japanese UI font was not found in Resources/NotoSansJP-Regular.");
            BuildDemands();
            BuildSheepSprite();
            initialized = true;
            UpdateSignalVisuals();
        }

        private void Update()
        {
            if (!initialized || !gameStarted || finished) return;
            float dt = Time.unscaledDeltaTime;
            realElapsed += dt;
            if (realElapsed >= DurationReal)
            {
                realElapsed = DurationReal;
                EndGame();
                return;
            }
            accumulator += dt * TimeScale;
            while (accumulator >= Step)
            {
                SimulateStep(Step);
                accumulator -= Step;
                if (finished) break;
            }
            UpdateSignalVisuals();
        }

        private void BuildDemands()
        {
            RouteMarker[] markers = FindObjectsOfType<RouteMarker>();
            Array routeIds = Enum.GetValues(typeof(RouteId));
            foreach (RouteId id in routeIds)
            {
                RouteMarker marker = markers.FirstOrDefault(m => m.routeId == id);
                if (marker == null) continue;
                RouteSpawnSetting setting = config.traffic.routeSettings == null ? null :
                    config.traffic.routeSettings.FirstOrDefault(x => x != null && x.route == id);
                float rate = setting == null ? 0f : Mathf.Max(0f, setting.spawnRatePerSimulationSecond);
                demands.Add(new RouteDemand { marker = marker, nextSpawn = NextInterval(rate) });
            }
        }

        private float NextInterval(float rate)
        {
            if (rate <= 0f) return float.PositiveInfinity;
            double u = Math.Max(1e-9, random.NextDouble());
            return (float)(-Math.Log(u) / rate);
        }

        private void BuildSheepSprite()
        {
            directionalSprites = Resources.Load<SheepSpriteSet>(
                "SheepCrossing/Art/SheepSpriteSet");
            sheepSprite = Resources.Load<Sprite>("SheepCrossing/Art/Generated/SheepPlaceholder");
            if (sheepSprite != null) return;

            const int size = 32;
            sheepTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            sheepTexture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / (size * 0.48f);
                float dy = (y + 0.5f - size * 0.5f) / (size * 0.42f);
                bool body = dx * dx + dy * dy <= 1f;
                sheepTexture.SetPixel(x, y, body ? new Color(0.96f, 0.94f, 0.86f, 1f) : Color.clear);
            }
            sheepTexture.Apply();
            sheepSprite = Sprite.Create(sheepTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void SimulateStep(float dt)
        {
            simulationElapsed += dt;
            UpdateSignals(dt);
            UpdateDemand(dt);
            SpawnSheep();
            MoveSheep(dt);
        }

        private void UpdateSignals(float dt)
        {
            if (mode == SignalMode.Manual) return;
            stageElapsed += dt;
            float green = Mathf.Max(0f, (config.signals.cycleLengthSeconds -
                2f * (config.signals.pedestrianRedClearanceDelaySeconds + config.signals.vehicleYellowSeconds + config.signals.allRedSeconds)) * 0.5f);
            switch (stage)
            {
                case SignalStage.Green:
                    if (stageElapsed >= green) SetStage(SignalStage.PedestrianClearance);
                    break;
                case SignalStage.PedestrianClearance:
                    if (stageElapsed >= config.signals.pedestrianRedClearanceDelaySeconds) SetStage(SignalStage.Yellow);
                    break;
                case SignalStage.Yellow:
                    if (stageElapsed >= config.signals.vehicleYellowSeconds) SetStage(SignalStage.AllRed);
                    break;
                case SignalStage.AllRed:
                    if (stageElapsed >= config.signals.allRedSeconds)
                    {
                        phase = phase == SignalPhase.NorthSouth ? SignalPhase.EastWest : SignalPhase.NorthSouth;
                        SetStage(SignalStage.Green);
                    }
                    break;
                case SignalStage.ManualReturnAllRed:
                    if (stageElapsed >= config.signals.manualToAutoAllRedSeconds)
                    {
                        phase = phaseAfterAllRed;
                        SetStage(SignalStage.Green);
                    }
                    break;
            }
        }

        private void SetStage(SignalStage value) { stage = value; stageElapsed = 0f; }

        private void UpdateDemand(float dt)
        {
            if (demandChangesDone >= config.traffic.demandChangeEvents) return;
            demandElapsed += dt;
            float interval = DurationSimulation / Mathf.Max(1, config.traffic.demandChangeEvents + 1);
            if (demandElapsed >= interval * (demandChangesDone + 1))
            {
                foreach (RouteDemand d in demands)
                    d.multiplier = 1f + ((float)random.NextDouble() * 2f - 1f) * config.traffic.demandVariationRatio;
                demandChangesDone++;
            }
        }

        private float DurationSimulation => DurationReal * TimeScale;

        private void SpawnSheep()
        {
            int cap = Mathf.Max(1, config.traffic.maxConcurrentSheep);
            foreach (RouteDemand d in demands)
            {
                if (sheep.Count >= cap) break;
                float rate = GetRate(d.marker.routeId) * d.multiplier;
                if (rate <= 0f) continue;
                if (simulationElapsed >= d.nextSpawn)
                {
                    // Prevent a newly spawned vehicle from overlapping the vehicle already at the lane entrance.
                    float laneWidth = config.geometry.laneWidthRatio *
                                      config.geometry.cameraShortSideWorldUnits;
                    float vehicleLength = laneWidth * config.game.vehicleWidthLaneRatio *
                                          config.game.vehicleLengthWidthRatio;
                    float minimumSpawnCenterDistance = vehicleLength +
                        config.game.minimumFollowingGap * WorldUnitsPerMeter + 0.22f;
                    if (d.marker.participantType == ParticipantType.Vehicle &&
                        sheep.Any(s => s.route == d.marker && !s.completed &&
                            s.distance < minimumSpawnCenterDistance))
                    {
                        d.nextSpawn = simulationElapsed + Step;
                        continue;
                    }
                    Spawn(d.marker);
                    d.nextSpawn = simulationElapsed + NextInterval(rate);
                }
            }
        }

        private float GetRate(RouteId id)
        {
            RouteSpawnSetting setting = config.traffic.routeSettings == null ? null :
                config.traffic.routeSettings.FirstOrDefault(x => x != null && x.route == id);
            return setting == null ? 0f : setting.spawnRatePerSimulationSecond;
        }

        private void Spawn(RouteMarker marker)
        {
            Vector3[] points = marker.isCompositePedestrianTrip
                ? new[] { marker.startPoint, marker.stopLinePoint, marker.cornerPoint,
                          marker.secondStopLinePoint, marker.exitPoint }
                : new[] { marker.startPoint, marker.stopLinePoint, marker.exitPoint };
            float[] cumulative = new float[points.Length];
            for (int i = 1; i < points.Length; i++)
                cumulative[i] = cumulative[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            float total = cumulative[cumulative.Length - 1];
            if (total < 0.01f) return;
            float[] stopDistances = marker.isCompositePedestrianTrip
                ? new[] { cumulative[1], cumulative[2] }
                : new[] { cumulative[1] };
            SignalGroup[] crossingGroups = marker.isCompositePedestrianTrip
                ? new[] { marker.signalGroup, marker.secondSignalGroup }
                : new[] { marker.signalGroup };
            bool vehicle = marker.participantType == ParticipantType.Vehicle;
            GameObject go = new GameObject("Sheep_" + marker.routeId);
            GameObject visual = new GameObject("DirectionalSprite");
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 20;

            float laneWidth = config.geometry.laneWidthRatio *
                              config.geometry.cameraShortSideWorldUnits;
            if (vehicle)
            {
                // Keep the collision root aligned to travel, but render the directional
                // artwork independently so its authored screen orientation is not rotated.
                float vehicleWidth = laneWidth * config.game.vehicleWidthLaneRatio;
                float vehicleLength = vehicleWidth * config.game.vehicleLengthWidthRatio;
                go.transform.localScale = new Vector3(vehicleWidth, vehicleLength, 1f);
                Vector3 direction = (points[1] - points[0]).normalized;
                if (direction.sqrMagnitude > 0.0001f)
                    go.transform.up = direction;
            }
            else
            {
                float pedestrianSize = laneWidth *
                    config.game.pedestrianSizeMeters /
                    Mathf.Max(0.1f, config.game.referenceLaneWidthMeters);
                go.transform.localScale = new Vector3(pedestrianSize, pedestrianSize, 1f);
            }

            go.transform.position = marker.startPoint;
            visual.transform.position = marker.startPoint;
            SheepInspectorState inspectorState = go.AddComponent<SheepInspectorState>();
            Sheep sheepState = new Sheep
            {
                gameObject = go, visualObject = visual, route = marker, distance = 0f,
                speed = 0f, points = points, cumulativeLengths = cumulative,
                stopDistances = stopDistances, crossingGroups = crossingGroups,
                inspectorState = inspectorState,
                previousPosition = marker.startPoint,
                previousRotation = go.transform.rotation
            };
            UpdateDirectionalSprite(sheepState, (points[1] - points[0]).normalized);
            sheep.Add(sheepState);
        }

        private void MoveSheep(float dt)
        {
            foreach (Sheep s in sheep)
            {
                if (s.gameObject != null)
                {
                    s.previousPosition = s.gameObject.transform.position;
                    s.previousRotation = s.gameObject.transform.rotation;
                }
            }

            // Process front-most agents first so each vehicle lane forms a stable queue.
            foreach (RouteDemand demand in demands)
            {
                List<Sheep> lane = sheep.Where(s => s.route == demand.marker && !s.completed)
                    .OrderByDescending(s => s.distance).ToList();
                float aheadDistance = float.PositiveInfinity;
                float aheadSpeed = 0f;

                foreach (Sheep s in lane)
                {
                    bool vehicle = s.route.participantType == ParticipantType.Vehicle;
                    // Inspector values use km/h, meters and m/s²; simulation uses world units and seconds.
                    float desiredSpeed = (vehicle
                        ? config.game.vehicleSheepSpeed
                        : config.game.pedestrianSheepSpeed) / 3.6f * WorldUnitsPerMeter;
                    float acceleration = (vehicle
                        ? config.game.vehicleSheepAcceleration
                        : config.game.pedestrianSheepAcceleration) * WorldUnitsPerMeter;
                    float deceleration = (vehicle
                        ? config.game.vehicleDeceleration
                        : config.game.pedestrianSheepAcceleration) * WorldUnitsPerMeter;

                    float totalLength = s.cumulativeLengths[s.cumulativeLengths.Length - 1];
                    float limit = totalLength;
                    float targetSpeed = desiredSpeed;
                    int signalIndex;
                    SignalGroup currentGroup;
                    SignalAspect aspect;
                    SheepMotionState motionState = SheepMotionState.Moving;
                    string stopReason = "None";

                    if (vehicle)
                    {
                        signalIndex = 0;
                        while (signalIndex < s.stopDistances.Length &&
                               s.distance > s.stopDistances[signalIndex] + 0.001f)
                            signalIndex++;

                        currentGroup = signalIndex < s.crossingGroups.Length
                            ? s.crossingGroups[signalIndex] : s.route.signalGroup;
                        aspect = signalIndex < s.crossingGroups.Length
                            ? GetAspect(currentGroup) : SignalAspect.Green;

                        if (signalIndex < s.stopDistances.Length)
                        {
                            float stopDistance = s.stopDistances[signalIndex];
                            SignalGroup conflictingPedestrianGroup =
                                GetConflictingPedestrianGroup(currentGroup);
                            bool pedestrianOnCrosswalk = HasPedestrianOnCrosswalk(conflictingPedestrianGroup);

                            // A decision is made once per approach/crosswalk encounter, not every frame.
                            float detectionRange = Mathf.Max(2f,
                                desiredSpeed * desiredSpeed / (2f * Mathf.Max(0.1f, deceleration)) + 0.5f);
                            if (!s.yieldDecisionMade &&
                                s.distance >= stopDistance - detectionRange &&
                                s.distance <= stopDistance + 0.02f &&
                                pedestrianOnCrosswalk)
                            {
                                s.yieldDecisionMade = true;
                                s.yieldingForPedestrians =
                                    random.NextDouble() < Mathf.Clamp01(config.game.vehiclePedestrianYieldProbability);
                            }

                            // Decide once when this vehicle first encounters yellow.
                            // Include one simulation step of travel as a small reaction/discretization margin.
                            if (aspect == SignalAspect.Yellow && !s.yellowDecisionMade)
                            {
                                float safeDeceleration = Mathf.Max(0.1f, deceleration);
                                float stoppingDistance =
                                    s.speed * s.speed / (2f * safeDeceleration) +
                                    s.speed * Step + 0.05f;
                                float distanceToStopLine = Mathf.Max(0f, stopDistance - s.distance);
                                s.yellowDecisionMade = true;
                                s.proceedOnYellow = distanceToStopLine < stoppingDistance;
                            }

                            bool mustStopForSignal = aspect == SignalAspect.Red &&
                                !(s.yellowDecisionMade && s.proceedOnYellow);
                            bool mustYield = s.yieldDecisionMade &&
                                s.yieldingForPedestrians && pedestrianOnCrosswalk;

                            if (mustStopForSignal || mustYield ||
                                (aspect == SignalAspect.Yellow &&
                                 s.yellowDecisionMade && !s.proceedOnYellow))
                            {
                                limit = stopDistance;
                                targetSpeed = 0f;
                                motionState = mustYield
                                    ? SheepMotionState.YieldingForPedestrians
                                    : SheepMotionState.WaitingForVehicleSignal;
                                stopReason = mustYield
                                    ? "Yielding to pedestrian on crosswalk"
                                    : "Stopping for yellow signal";
                            }

                            // Retire the encounter only after the vehicle has cleared its approach crosswalk.
                            float shortSide = config.geometry.cameraShortSideWorldUnits;
                            float clearDistance =
                                Mathf.Abs(config.geometry.stopLineOffsetRatio -
                                          config.geometry.crosswalkCenterOffsetRatio) * shortSide +
                                config.geometry.crosswalkBandWidthRatio * shortSide + 0.2f;
                            if (s.distance > stopDistance + clearDistance)
                            {
                                s.yieldDecisionMade = false;
                                s.yieldingForPedestrians = false;
                                s.yellowDecisionMade = false;
                                s.proceedOnYellow = false;
                            }
                        }
                    }
                    else
                    {
                        // Pedestrian legs are start -> corner/exit. Once committed, red cannot stop a sheep mid-crossing.
                        int legCount = s.route.isCompositePedestrianTrip ? 2 : 1;
                        float[] legEnds = s.route.isCompositePedestrianTrip
                            ? new[] { s.cumulativeLengths[2], totalLength }
                            : new[] { totalLength };
                        signalIndex = Mathf.Clamp(s.pedestrianLegIndex, 0, legCount - 1);
                        currentGroup = s.crossingGroups[signalIndex];
                        aspect = GetAspect(currentGroup);
                        float legEnd = legEnds[signalIndex];

                        if (!s.pedestrianCrossingCommitted)
                        {
                            bool vehicleInView = HasConflictingVehicleNearPedestrianStopLine(s, currentGroup);
                            if (aspect == SignalAspect.Red || vehicleInView)
                            {
                                limit = signalIndex == 0 ? 0f : s.cumulativeLengths[2];
                                motionState = signalIndex == 0
                                    ? SheepMotionState.WaitingForPedestrianSignal
                                    : SheepMotionState.WaitingAtCornerForSecondCrossing;
                                stopReason = vehicleInView
                                    ? "Waiting for vehicle within pedestrian sight distance"
                                    : signalIndex == 0
                                        ? "Waiting before entering first crosswalk (red)"
                                        : "Waiting at corner for second crosswalk (red)";
                                targetSpeed = 0f;
                            }
                            else
                            {
                                s.pedestrianCrossingCommitted = true;
                            }
                        }

                        if (s.pedestrianCrossingCommitted)
                        {
                            limit = legEnd;
                            if (aspect == SignalAspect.Yellow)
                                targetSpeed = desiredSpeed * 0.45f;
                        }
                    }

                    // Vehicle car-following: brake according to available gap and leader speed.
                    if (vehicle && !float.IsPositiveInfinity(aheadDistance))
                    {
                        float centerGap = aheadDistance - s.distance;
                        float bumperGap = config.game.minimumFollowingGap * WorldUnitsPerMeter;
                        float followerHalfLength = s.gameObject != null
                            ? s.gameObject.transform.localScale.y * 0.5f : 0f;
                        Sheep leader = lane.FirstOrDefault(candidate =>
                            Mathf.Abs(candidate.distance - aheadDistance) < 0.0001f);
                        float leaderHalfLength = leader != null && leader.gameObject != null
                            ? leader.gameObject.transform.localScale.y * 0.5f : followerHalfLength;
                        // Route distance is measured between vehicle centres. Convert the
                        // desired bumper-to-bumper gap into the required centre distance.
                        float minimumCenterGap = followerHalfLength + leaderHalfLength + bumperGap;
                        float availableGap = Mathf.Max(0f, centerGap - minimumCenterGap);
                        float safeSpeed = Mathf.Sqrt(Mathf.Max(0f,
                            aheadSpeed * aheadSpeed + 2f * deceleration * availableGap));
                        float headway = Mathf.Max(0.1f, config.game.vehicleFollowingTimeHeadway);
                        float headwaySpeed = aheadSpeed + availableGap / headway;
                        targetSpeed = Mathf.Min(targetSpeed, Mathf.Min(safeSpeed, headwaySpeed));
                        limit = Mathf.Min(limit, aheadDistance - minimumCenterGap);
                        if (centerGap <= minimumCenterGap + 0.001f)
                        {
                            targetSpeed = Mathf.Min(targetSpeed, aheadSpeed);
                            motionState = SheepMotionState.FollowingAnotherSheep;
                            stopReason = "Following vehicle at minimum bumper gap";
                        }
                        else if (targetSpeed < desiredSpeed - 0.01f &&
                                 motionState == SheepMotionState.Moving)
                        {
                            motionState = SheepMotionState.FollowingAnotherSheep;
                            stopReason = "Braking to maintain following distance";
                        }
                    }
                    else if (!vehicle && !float.IsPositiveInfinity(aheadDistance))
                    {
                        float followingLimit = aheadDistance - config.game.minimumFollowingGap * WorldUnitsPerMeter;
                        if (followingLimit < limit)
                        {
                            limit = Mathf.Max(s.distance, followingLimit);
                            targetSpeed = 0f;
                            motionState = SheepMotionState.FollowingAnotherSheep;
                            stopReason = "Following gap";
                        }
                    }

                    float rate = targetSpeed < s.speed ? deceleration : acceleration;
                    s.speed = Mathf.MoveTowards(s.speed, targetSpeed, rate * dt);

                    float next = s.distance + s.speed * dt;
                    if (next > limit)
                    {
                        next = Mathf.Max(s.distance, limit);
                        if (vehicle && !float.IsPositiveInfinity(aheadDistance))
                            s.speed = Mathf.Min(s.speed, aheadSpeed);
                        else
                            s.speed = 0f;
                    }
                    s.distance = next;

                    if (!vehicle && s.pedestrianCrossingCommitted)
                    {
                        float legEnd = s.route.isCompositePedestrianTrip && s.pedestrianLegIndex == 0
                            ? s.cumulativeLengths[2] : totalLength;
                        if (s.distance >= legEnd - 0.001f)
                        {
                            if (s.route.isCompositePedestrianTrip && s.pedestrianLegIndex == 0)
                            {
                                s.pedestrianLegIndex = 1;
                                s.pedestrianCrossingCommitted = false;
                                s.speed = 0f;
                                motionState = SheepMotionState.WaitingAtCornerForSecondCrossing;
                                stopReason = "At corner; checking second-crosswalk signal";
                            }
                            else if (!s.route.isCompositePedestrianTrip)
                            {
                                s.completed = true;
                                motionState = SheepMotionState.Completed;
                                stopReason = "Crosswalk completed";
                            }
                        }
                    }

                    if (s.distance >= totalLength - 0.001f)
                    {
                        s.distance = totalLength;
                        s.completed = true;
                        motionState = SheepMotionState.Completed;
                        stopReason = "Route completed";
                    }

                    aheadDistance = s.distance;
                    aheadSpeed = s.speed;
                    s.gameObject.transform.position = PositionOnRoute(s, s.distance);
                    Vector3 travelDirection = GetDirectionOnRoute(s, s.distance);
                    UpdateDirectionalSprite(s, travelDirection);
                    if (s.visualObject != null)
                        s.visualObject.transform.position = s.gameObject.transform.position;
                    if (s.speed <= 0.01f && motionState != SheepMotionState.Moving &&
                        motionState != SheepMotionState.Completed)
                        totalWaitingSeconds += dt;

                    s.inspectorState.UpdateSnapshot(
                        s.route.routeId, s.route.participantType, s.distance, s.speed,
                        totalLength, s.pedestrianLegIndex + 1, s.pedestrianCrossingCommitted,
                        currentGroup, aspect, motionState, stopReason,
                        s.yieldDecisionMade, s.yieldingForPedestrians);
                }
            }

            DetectAccidents();

            for (int i = sheep.Count - 1; i >= 0; i--)
            {
                Sheep s = sheep[i];
                if (s.accident)
                {
                    if (s.gameObject != null) Destroy(s.gameObject);
                    if (s.visualObject != null) Destroy(s.visualObject);
                    sheep.RemoveAt(i);
                    continue;
                }
                if (!s.completed) continue;
                if (s.route.participantType == ParticipantType.Vehicle) completedVehicles++;
                else completedPedestrians++;
                score++;
                Destroy(s.gameObject);
                if (s.visualObject != null) Destroy(s.visualObject);
                sheep.RemoveAt(i);
            }
        }

        /// <summary>
        /// Detects vehicle-vehicle and vehicle-pedestrian collisions using swept positions
        /// between simulation steps, so fast agents cannot pass through each other unnoticed.
        /// Sheep involved in an accident are removed without being counted as successful crossings.
        /// </summary>
        private void DetectAccidents()
        {
            // Match collision geometry to the same configurable dimensions used by rendering.
            float laneWidth = config.geometry.laneWidthRatio *
                              config.geometry.cameraShortSideWorldUnits;
            float vehicleWidth = laneWidth * config.game.vehicleWidthLaneRatio;
            float vehicleLength = vehicleWidth * config.game.vehicleLengthWidthRatio;
            float pedestrianSize = laneWidth *
                config.game.pedestrianSizeMeters /
                Mathf.Max(0.1f, config.game.referenceLaneWidthMeters);

            float vehicleHalfWidth = vehicleWidth * 0.5f;
            float vehicleHalfLength = vehicleLength * 0.5f;
            float pedestrianHalfSize = pedestrianSize * 0.5f;

            for (int i = 0; i < sheep.Count; i++)
            {
                Sheep a = sheep[i];
                if (a.completed || a.accident || a.gameObject == null) continue;

                bool aVehicle = a.route.participantType == ParticipantType.Vehicle;
                float aHalfWidth = aVehicle ? vehicleHalfWidth : pedestrianHalfSize;
                float aHalfLength = aVehicle ? vehicleHalfLength : pedestrianHalfSize;

                for (int j = i + 1; j < sheep.Count; j++)
                {
                    Sheep b = sheep[j];
                    if (b.completed || b.accident || b.gameObject == null) continue;

                    bool bVehicle = b.route.participantType == ParticipantType.Vehicle;
                    if (!aVehicle && !bVehicle) continue;

                    float bHalfWidth = bVehicle ? vehicleHalfWidth : pedestrianHalfSize;
                    float bHalfLength = bVehicle ? vehicleHalfLength : pedestrianHalfSize;

                    // Sweep the interval to reduce tunnelling between fixed simulation steps.
                    bool collided = false;
                    const int sweepSamples = 8;
                    for (int sample = 0; sample <= sweepSamples; sample++)
                    {
                        float t = sample / (float)sweepSamples;
                        Vector3 aPosition = Vector3.Lerp(a.previousPosition,
                            a.gameObject.transform.position, t);
                        Vector3 bPosition = Vector3.Lerp(b.previousPosition,
                            b.gameObject.transform.position, t);
                        Quaternion aRotation = Quaternion.Slerp(a.previousRotation,
                            a.gameObject.transform.rotation, t);
                        Quaternion bRotation = Quaternion.Slerp(b.previousRotation,
                            b.gameObject.transform.rotation, t);

                        collided = RectanglesOverlap(
                            aPosition, aRotation, aHalfWidth, aHalfLength,
                            bPosition, bRotation, bHalfWidth, bHalfLength);
                        if (collided) break;
                    }

                    if (!collided) continue;

                    // A pedestrian brushing against a vehicle that has already crossed
                    // the stop line and come to a complete stop is treated as obstruction,
                    // not as a collision accident. Moving-vehicle impacts remain accidents.
                    if (IsStoppedVehicleBeyondStopLine(a) && !bVehicle) continue;
                    if (IsStoppedVehicleBeyondStopLine(b) && !aVehicle) continue;

                    a.accident = true;
                    b.accident = true;
                    accidentCount++;
                    if (aVehicle) accidentVehicleCount++;
                    else accidentPedestrianCount++;
                    if (bVehicle) accidentVehicleCount++;
                    else accidentPedestrianCount++;
                    break; // Each sheep can belong to only one accident event.
                }
            }
        }

        private bool IsStoppedVehicleBeyondStopLine(Sheep vehicle)
        {
            if (vehicle == null ||
                vehicle.route.participantType != ParticipantType.Vehicle ||
                vehicle.stopDistances == null ||
                vehicle.stopDistances.Length == 0 ||
                vehicle.speed > 0.05f)
                return false;

            // The stop-line distance is measured to the vehicle centre's route position.
            // Treat the vehicle as having entered the crossing once its front edge passes
            // the line; requiring the centre to pass it misses vehicles stopped astride it.
            float vehicleHalfLength = vehicle.gameObject != null
                ? vehicle.gameObject.transform.localScale.y * 0.5f
                : 0f;
            return vehicle.distance + vehicleHalfLength >
                vehicle.stopDistances[0] + 0.01f;
        }

        private static bool RectanglesOverlap(
            Vector3 positionA, Quaternion rotationA, float halfWidthA, float halfLengthA,
            Vector3 positionB, Quaternion rotationB, float halfWidthB, float halfLengthB)
        {
            Vector2 rightA = rotationA * Vector3.right;
            Vector2 upA = rotationA * Vector3.up;
            Vector2 rightB = rotationB * Vector3.right;
            Vector2 upB = rotationB * Vector3.up;
            Vector2[] axes = { rightA, upA, rightB, upB };
            Vector2 centerDelta = positionB - positionA;

            foreach (Vector2 axis in axes)
            {
                float distance = Mathf.Abs(Vector2.Dot(centerDelta, axis));
                float radiusA = halfWidthA * Mathf.Abs(Vector2.Dot(rightA, axis)) +
                                halfLengthA * Mathf.Abs(Vector2.Dot(upA, axis));
                float radiusB = halfWidthB * Mathf.Abs(Vector2.Dot(rightB, axis)) +
                                halfLengthB * Mathf.Abs(Vector2.Dot(upB, axis));
                if (distance > radiusA + radiusB) return false;
            }
            return true;
        }

        private SignalGroup GetConflictingPedestrianGroup(SignalGroup vehicleGroup)
        {
            return vehicleGroup == SignalGroup.VehicleNorthSouth
                ? SignalGroup.PedestrianNorthSouthCrossings
                : SignalGroup.PedestrianEastWestCrossings;
        }

        private bool HasPedestrianOnCrosswalk(SignalGroup pedestrianGroup)
        {
            float shortSide = config.geometry.cameraShortSideWorldUnits;
            float offset = config.geometry.crosswalkCenterOffsetRatio * shortSide;
            float halfBand = config.geometry.crosswalkBandWidthRatio * shortSide * 0.5f + 0.15f;
            float halfSpan = config.geometry.crosswalkSpanLengthRatio * shortSide * 0.5f + 0.15f;

            foreach (Sheep pedestrian in sheep)
            {
                if (pedestrian.completed ||
                    pedestrian.route.participantType != ParticipantType.Pedestrian ||
                    !pedestrian.pedestrianCrossingCommitted)
                    continue;

                int leg = Mathf.Clamp(pedestrian.pedestrianLegIndex, 0,
                    pedestrian.crossingGroups.Length - 1);
                if (pedestrian.crossingGroups[leg] != pedestrianGroup)
                    continue;

                Vector3 position = PositionOnRoute(pedestrian, pedestrian.distance);
                bool onCrosswalk = pedestrianGroup == SignalGroup.PedestrianNorthSouthCrossings
                    ? Mathf.Abs(Mathf.Abs(position.y) - offset) <= halfBand &&
                      Mathf.Abs(position.x) <= halfSpan
                    : Mathf.Abs(Mathf.Abs(position.x) - offset) <= halfBand &&
                      Mathf.Abs(position.y) <= halfSpan;
                if (onCrosswalk) return true;
            }
            return false;
        }

        private bool HasConflictingVehicleNearPedestrianStopLine(
            Sheep pedestrian, SignalGroup pedestrianGroup)
        {
            // Convert the Inspector distance in metres to this scene's world units.
            float laneWidthWorld = config.geometry.laneWidthRatio *
                                   config.geometry.cameraShortSideWorldUnits;
            float worldUnitsPerMetre = laneWidthWorld /
                Mathf.Max(0.1f, config.game.referenceLaneWidthMeters);
            float visibleDistance = Mathf.Max(0f,
                config.game.pedestrianVehicleVisibilityDistanceMeters) * worldUnitsPerMetre;

            float stopPositionDistance = pedestrian.route.isCompositePedestrianTrip &&
                pedestrian.pedestrianLegIndex > 0
                    ? pedestrian.cumulativeLengths[2]
                    : 0f;
            Vector3 stopPosition = PositionOnRoute(pedestrian, stopPositionDistance);
            float laneWidth = laneWidthWorld;
            float vehicleWidth = laneWidth * config.game.vehicleWidthLaneRatio;
            float vehicleHalfLength = vehicleWidth *
                config.game.vehicleLengthWidthRatio * 0.5f;

            foreach (Sheep vehicle in sheep)
            {
                if (vehicle.completed || vehicle.accident ||
                    vehicle.route.participantType != ParticipantType.Vehicle)
                    continue;

                if (GetConflictingPedestrianGroup(vehicle.route.signalGroup) != pedestrianGroup)
                    continue;

                Vector3 vehiclePosition = PositionOnRoute(vehicle, vehicle.distance);
                // Count the vehicle as visible when any part of its body enters the
                // configured range, rather than requiring its center to enter it.
                float effectiveRange = visibleDistance + vehicleHalfLength;
                if ((vehiclePosition - stopPosition).sqrMagnitude <= effectiveRange * effectiveRange)
                    return true;
            }
            return false;
        }

        private Vector3 GetDirectionOnRoute(Sheep s, float distance)
        {
            for (int i = 1; i < s.points.Length; i++)
            {
                if (distance <= s.cumulativeLengths[i] + 0.0001f)
                    return (s.points[i] - s.points[i - 1]).normalized;
            }
            return (s.points[s.points.Length - 1] -
                    s.points[s.points.Length - 2]).normalized;
        }

        private void UpdateDirectionalSprite(Sheep s, Vector3 direction)
        {
            if (s.visualObject == null) return;
            SpriteRenderer renderer = s.visualObject.GetComponent<SpriteRenderer>();
            if (renderer == null) return;

            bool vehicle = s.route.participantType == ParticipantType.Vehicle;
            Sprite selected = null;
            bool horizontal = Mathf.Abs(direction.x) > Mathf.Abs(direction.y);

            if (vehicle && directionalSprites != null)
            {
                selected = horizontal
                    ? (direction.x >= 0f ? directionalSprites.vehicleRight : directionalSprites.vehicleLeft)
                    : (direction.y >= 0f ? directionalSprites.vehicleForward : directionalSprites.vehicleRear);
            }
            else if (!vehicle && directionalSprites != null)
            {
                selected = horizontal
                    ? (direction.x >= 0f ? directionalSprites.pedestrianRight : directionalSprites.pedestrianLeft)
                    : (direction.y >= 0f ? directionalSprites.pedestrianForward : directionalSprites.pedestrianRear);
            }

            renderer.sprite = selected != null ? selected : sheepSprite;
            s.visualObject.transform.rotation = Quaternion.identity;

            // Sprite source rectangles are not necessarily square. Normalize by the
            // sprite's native bounds so its rendered world-space footprint matches
            // the collision dimensions exactly, independent of source aspect ratio.
            float laneWidth = config.geometry.laneWidthRatio *
                              config.geometry.cameraShortSideWorldUnits;
            float targetWidth;
            float targetHeight;
            if (vehicle)
            {
                float width = laneWidth * config.game.vehicleWidthLaneRatio;
                float length = width * config.game.vehicleLengthWidthRatio;
                targetWidth = horizontal ? length : width;
                targetHeight = horizontal ? width : length;
            }
            else
            {
                float size = laneWidth * config.game.pedestrianSizeMeters /
                             Mathf.Max(0.1f, config.game.referenceLaneWidthMeters);
                targetWidth = size;
                targetHeight = size;
            }

            Vector2 sourceSize = renderer.sprite != null
                ? renderer.sprite.bounds.size
                : Vector2.one;
            float sourceWidth = Mathf.Max(0.0001f, sourceSize.x);
            float sourceHeight = Mathf.Max(0.0001f, sourceSize.y);
            s.visualObject.transform.localScale = new Vector3(
                targetWidth / sourceWidth,
                targetHeight / sourceHeight,
                1f);
        }

        private Vector3 PositionOnRoute(Sheep s, float distance)
        {
            for (int i = 1; i < s.points.Length; i++)
            {
                if (distance <= s.cumulativeLengths[i] + 0.0001f)
                {
                    float segmentLength = s.cumulativeLengths[i] - s.cumulativeLengths[i - 1];
                    float t = segmentLength <= 0.001f ? 1f :
                        (distance - s.cumulativeLengths[i - 1]) / segmentLength;
                    return Vector3.Lerp(s.points[i - 1], s.points[i], Mathf.Clamp01(t));
                }
            }
            return s.points[s.points.Length - 1];
        }


        private void UpdateSignalVisuals()
        {
            SetVehicleSignalVisual("VehicleSignal_North", SignalGroup.VehicleNorthSouth);
            SetVehicleSignalVisual("VehicleSignal_South", SignalGroup.VehicleNorthSouth);
            SetVehicleSignalVisual("VehicleSignal_East", SignalGroup.VehicleEastWest);
            SetVehicleSignalVisual("VehicleSignal_West", SignalGroup.VehicleEastWest);

            SetPedSignalVisual("PedSignal_North_EastEnd", SignalGroup.PedestrianNorthSouthCrossings);
            SetPedSignalVisual("PedSignal_North_WestEnd", SignalGroup.PedestrianNorthSouthCrossings);
            SetPedSignalVisual("PedSignal_South_EastEnd", SignalGroup.PedestrianNorthSouthCrossings);
            SetPedSignalVisual("PedSignal_South_WestEnd", SignalGroup.PedestrianNorthSouthCrossings);
            SetPedSignalVisual("PedSignal_East_NorthEnd", SignalGroup.PedestrianEastWestCrossings);
            SetPedSignalVisual("PedSignal_East_SouthEnd", SignalGroup.PedestrianEastWestCrossings);
            SetPedSignalVisual("PedSignal_West_NorthEnd", SignalGroup.PedestrianEastWestCrossings);
            SetPedSignalVisual("PedSignal_West_SouthEnd", SignalGroup.PedestrianEastWestCrossings);
        }

        private void SetVehicleSignalVisual(string headName, SignalGroup group)
        {
            Transform head = GameObject.Find(headName)?.transform;
            if (head == null) return;
            SignalAspect aspect = GetAspect(group);
            SetLamp(head, "Lamp_Red", aspect == SignalAspect.Red, new Color(1f, 0f, 0f));
            SetLamp(head, "Lamp_Yellow", aspect == SignalAspect.Yellow, new Color(1f, 1f, 0f));
            SetLamp(head, "Lamp_Green", aspect == SignalAspect.Green, new Color(0f, 1f, 0f));
        }

        private void SetPedSignalVisual(string headName, SignalGroup group)
        {
            Transform head = GameObject.Find(headName)?.transform;
            if (head == null) return;
            bool walk = GetAspect(group) == SignalAspect.Green;
            SetLamp(head, "Lamp_Stop", !walk, new Color(1f, 0f, 0f));
            SetLamp(head, "Lamp_Walk", walk, new Color(0f, 1f, 0f));
        }

        private static void SetLamp(Transform head, string lampName, bool on, Color litColor)
        {
            Transform lamp = head.Find(lampName);
            if (lamp == null) return;
            SpriteRenderer renderer = lamp.GetComponent<SpriteRenderer>();
            if (renderer == null) return;
            renderer.color = on ? litColor : litColor * 0.20f;
        }

        private SignalAspect GetAspect(SignalGroup group)
        {
            if (stage == SignalStage.AllRed || stage == SignalStage.ManualReturnAllRed) return SignalAspect.Red;
            bool ns = phase == SignalPhase.NorthSouth;
            bool vehicleGreen = group == SignalGroup.VehicleNorthSouth ? ns :
                group == SignalGroup.VehicleEastWest ? !ns : false;
            bool pedestrianGreen = group == SignalGroup.PedestrianNorthSouthCrossings ? !ns :
                group == SignalGroup.PedestrianEastWestCrossings ? ns : false;
            if (stage == SignalStage.Green)
                return vehicleGreen || pedestrianGreen ? SignalAspect.Green : SignalAspect.Red;
            if (stage == SignalStage.PedestrianClearance)
                // Keep the non-conflicting pedestrian crossing green while only the
                // crossing that conflicts with the active vehicle phase clears.
                return vehicleGreen || pedestrianGreen ? SignalAspect.Green : SignalAspect.Red;
            if (stage == SignalStage.Yellow)
                return vehicleGreen ? SignalAspect.Yellow : SignalAspect.Red;
            return SignalAspect.Red;
        }

        public void ManualToggle()
        {
            if (!initialized || finished) return;
            phase = phase == SignalPhase.NorthSouth ? SignalPhase.EastWest : SignalPhase.NorthSouth;
            mode = SignalMode.Manual;
            SetStage(SignalStage.Green);
        }

        public void ReturnToAutomatic()
        {
            if (!initialized || finished) return;
            mode = SignalMode.Automatic;
            phaseAfterAllRed = phase == SignalPhase.NorthSouth ? SignalPhase.EastWest : SignalPhase.NorthSouth;
            SetStage(SignalStage.ManualReturnAllRed);
        }

        private void EndGame()
        {
            if (finished) return;

            finished = true;
            remainingAtEnd = sheep.Count;
            finalScore = score * 100
                - Mathf.CeilToInt(totalWaitingSeconds)
                - accidentCount * 5000;

            // Freeze the traffic indication in all-red while the result is displayed.
            SetStage(SignalStage.AllRed);
            UpdateSignalVisuals();
        }

        private void RestartGame()
        {
            // Remove every active participant before rebuilding the simulation state.
            foreach (Sheep s in sheep)
            {
                if (s.gameObject != null)
                {
                    s.gameObject.SetActive(false);
                    Destroy(s.gameObject);
                }
                if (s.visualObject != null)
                {
                    s.visualObject.SetActive(false);
                    Destroy(s.visualObject);
                }
            }
            sheep.Clear();

            int seed = config.traffic.useFixedRandomSeed
                ? config.traffic.randomSeed : Environment.TickCount;
            random = new System.Random(seed);
            demands.Clear();
            BuildDemands();

            realElapsed = 0f;
            simulationElapsed = 0f;
            accumulator = 0f;
            signalElapsed = 0f;
            demandElapsed = 0f;
            demandChangesDone = 0;

            score = 0;
            completedVehicles = 0;
            completedPedestrians = 0;
            accidentCount = 0;
            accidentVehicleCount = 0;
            accidentPedestrianCount = 0;
            totalWaitingSeconds = 0f;
            remainingAtEnd = 0;
            finalScore = 0;

            mode = SignalMode.Automatic;
            phase = SignalPhase.NorthSouth;
            stage = SignalStage.Green;
            stageElapsed = 0f;
            phaseAfterAllRed = SignalPhase.EastWest;

            finished = false;
            gameStarted = true;
            UpdateSignalVisuals();
        }

        private void OnGUI()
        {
            if (!initialized) return;
            if (uiFont != null) GUI.skin.font = uiFont;

            float sx = Screen.width / 1280f;
            float sy = Screen.height / 720f;
            float scale = Mathf.Min(sx, sy);

            // Leave enough vertical room for the bundled Japanese font's glyphs.
            GUI.skin.label.fontSize = Mathf.Max(12, Mathf.RoundToInt(16 * scale));
            GUI.skin.button.fontSize = Mathf.Max(12, Mathf.RoundToInt(16 * scale));
            GUI.skin.label.normal.textColor = Color.white;
            GUI.skin.label.hover.textColor = Color.white;
            GUI.skin.label.active.textColor = Color.white;
            GUI.skin.label.focused.textColor = Color.white;
            GUI.skin.label.wordWrap = false;

            if (!gameStarted)
            {
                float boxWidth = Mathf.Min(800f * scale, Screen.width * 0.9f);
                float boxHeight = Mathf.Min(440f * scale, Screen.height * 0.88f);
                float x = (Screen.width - boxWidth) * 0.5f;
                float y = (Screen.height - boxHeight) * 0.5f;
                GUI.color = new Color(0.08f, 0.11f, 0.12f, 0.97f);
                GUI.Box(new Rect(x, y, boxWidth, boxHeight), GUIContent.none);
                GUI.color = Color.white;

                float margin = 36f * scale;
                float left = x + margin;
                float width = boxWidth - margin * 2f;
                GUI.Label(new Rect(left, y + 28f * scale, width, 42f * scale),
                    "SHEEP CROSSING");

                GUI.skin.label.wordWrap = true;
                GUI.Label(new Rect(left, y + 88f * scale, width, boxHeight - 164f * scale),
                    "羊さんたちが安全に草原を走れるように、交通管理しましょう！\n" +
                    "信号機はありますが、羊さんは横断開始時しか信号を見ません。\n" +
                    "黄色の時間や歩行者信号との時間差を調整して安全な交差点を目指そう！\n" +
                    "自信があるあなたは手動モードで。あなたはオンデマンドな交通管理で羊さんの毎日をスムーズにできるでしょうか？");

                GUI.skin.label.wordWrap = false;
                if (GUI.Button(new Rect(left, y + boxHeight - 66f * scale,
                    width, 46f * scale), "ゲームスタート"))
                    gameStarted = true;
                return;
            }

            if (finished)
            {
                float boxWidth = 620f * scale;
                float boxHeight = 500f * scale;
                float x = (Screen.width - boxWidth) * 0.5f;
                float y = (Screen.height - boxHeight) * 0.5f;
                GUI.color = new Color(0.08f, 0.11f, 0.12f, 0.97f);
                GUI.Box(new Rect(x, y, boxWidth, boxHeight), GUIContent.none);
                GUI.color = Color.white;

                float left = x + 36f * scale;
                float width = boxWidth - 72f * scale;
                float line = 40f * scale;
                float top = y + 24f * scale;
                GUI.Label(new Rect(left, top, width, line), "ゲーム終了 - RESULT");
                GUI.Label(new Rect(left, top + line, width, line), $"総合スコア：{finalScore} 点");
                GUI.Label(new Rect(left, top + line * 2f, width, line), $"通過加点：歩行者＋車両 {score} 件 × 100 = {score * 100} 点");
                GUI.Label(new Rect(left, top + line * 3f, width, line), $"歩行者通過：{completedPedestrians} 頭");
                GUI.Label(new Rect(left, top + line * 4f, width, line), $"車両通過：{completedVehicles} 台");
                GUI.Label(new Rect(left, top + line * 5f, width, line), $"待ち時間：{totalWaitingSeconds:F1} 秒（−{Mathf.CeilToInt(totalWaitingSeconds)} 点）");
                GUI.Label(new Rect(left, top + line * 6f, width, line), $"事故：{accidentCount} 件（−{accidentCount * 5000} 点）");
                GUI.Label(new Rect(left, top + line * 7f, width, line), $"終了時に残った羊：{remainingAtEnd} 頭（減点なし）");
                GUI.Label(new Rect(left, top + line * 8f, width, line), $"事故退場：車両 {accidentVehicleCount} 台 / 歩行者 {accidentPedestrianCount} 頭");

                if (GUI.Button(new Rect(left, top + line * 9f + 8f * scale,
                    width, 48f * scale), "もう一度プレイ"))
                    RestartGame();
                return;
            }

            // A wider panel keeps longer Japanese labels on a single line.
            float xPanel = Screen.width * 0.655f;
            float yPanel = Screen.height * 0.06f;
            float panelWidth = Screen.width * 0.325f;
            Color previousColor = GUI.color;
            GUI.color = new Color(0.10f, 0.13f, 0.14f, 0.96f);
            GUI.Box(new Rect(xPanel - 12f * scale, yPanel - 12f * scale,
                panelWidth + 24f * scale, 620f * scale), GUIContent.none);
            GUI.color = Color.white;

            GUI.Label(new Rect(xPanel, yPanel, panelWidth, 36f * scale), "SHEEP CROSSING");
            GUI.Label(new Rect(xPanel, yPanel + 38f * scale, panelWidth, 36f * scale),
                $"残り時間  {Mathf.CeilToInt(Mathf.Max(0f, DurationReal - realElapsed))} 秒");
            GUI.Label(new Rect(xPanel, yPanel + 74f * scale, panelWidth, 36f * scale),
                $"シミュレーション  {simulationElapsed:F1} / {DurationSimulation:F0} 秒");
            GUI.Label(new Rect(xPanel, yPanel + 110f * scale, panelWidth, 36f * scale),
                $"モード：{(mode == SignalMode.Manual ? "手動" : "自動")}");
            GUI.Label(new Rect(xPanel, yPanel + 146f * scale, panelWidth, 36f * scale),
                $"現示：{(phase == SignalPhase.NorthSouth ? "南北青" : "東西青")} / {stage}");
            GUI.Label(new Rect(xPanel, yPanel + 182f * scale, panelWidth, 36f * scale),
                $"交差点内・接近中：{sheep.Count} 頭");
            GUI.Label(new Rect(xPanel, yPanel + 218f * scale, panelWidth, 36f * scale),
                $"通過完了：{score} 件（車両 {completedVehicles} / 歩行者 {completedPedestrians}）");
            GUI.Label(new Rect(xPanel, yPanel + 254f * scale, panelWidth, 36f * scale),
                $"事故：{accidentCount} 件（車両 {accidentVehicleCount} / 歩行者 {accidentPedestrianCount} 頭退場）");

            if (GUI.Button(new Rect(xPanel, yPanel + 296f * scale,
                panelWidth, 46f * scale), "現示切替（手動モード）"))
                ManualToggle();
            if (GUI.Button(new Rect(xPanel, yPanel + 350f * scale,
                panelWidth, 46f * scale), "全赤 → 自動モード"))
                ReturnToAutomatic();

            // Signal timing controls are placed below the mode buttons.
            GUI.Label(new Rect(xPanel, yPanel + 410f * scale, panelWidth, 34f * scale),
                $"黄色時間：{config.signals.vehicleYellowSeconds:F1} 秒");
            float yellow = GUI.HorizontalSlider(
                new Rect(xPanel, yPanel + 438f * scale, panelWidth, 22f * scale),
                config.signals.vehicleYellowSeconds, 0f, 10f);
            config.signals.vehicleYellowSeconds = Mathf.Clamp(
                Mathf.Round(yellow * 2f) * 0.5f, 0f, 10f);

            GUI.Label(new Rect(xPanel, yPanel + 472f * scale, panelWidth, 34f * scale),
                $"歩行者赤 → 車両黄：{config.signals.pedestrianRedClearanceDelaySeconds:F1} 秒");
            float clearance = GUI.HorizontalSlider(
                new Rect(xPanel, yPanel + 500f * scale, panelWidth, 22f * scale),
                config.signals.pedestrianRedClearanceDelaySeconds, 0f, 10f);
            config.signals.pedestrianRedClearanceDelaySeconds = Mathf.Clamp(
                Mathf.Round(clearance * 2f) * 0.5f, 0f, 10f);

            if (GUI.Button(new Rect(xPanel, yPanel + 540f * scale,
                panelWidth, 46f * scale), "リスタート"))
                RestartGame();

            GUI.color = previousColor;
        }

        private void OnDestroy()
        {
            if (sheepTexture != null) Destroy(sheepTexture);
        }
    }
}
