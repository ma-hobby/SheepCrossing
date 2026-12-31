using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SheepCrossing.Geometry;
using SheepCrossing.Configuration;
using SheepCrossing.Runtime;

namespace SheepCrossing.Editor
{
    public static class IntersectionSceneGenerator
    {
        private const string ScenePath = "Assets/Scenes/MainScene.unity";
        private const string ConfigFolder = "Assets/SheepCrossing/ScriptableObjects";
        private const string SpriteFolder = "Assets/Resources/SheepCrossing/Art/Generated";
        private const string DirectionalSpriteSheetPath = "Assets/SheepCrossing/Art/sheeps-tile.png";
        private const string DirectionalSpriteSetPath = "Assets/Resources/SheepCrossing/Art/SheepSpriteSet.asset";

        private static Sprite squareSprite;
        private static Sprite circleSprite;
        private static Sprite backgroundSprite;
        private static Sprite pedestrianStopSprite;
        private static Sprite pedestrianWalkSprite;

        [MenuItem("Sheep Crossing/Phase 2/Generate Main Scene")]
        public static void GenerateMainScene()
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder(ConfigFolder);
            EnsureFolder(SpriteFolder);

            GeometryConfig geometry = LoadOrCreate<GeometryConfig>(
                ConfigFolder + "/GeometryConfig.asset");
            GameConfig game = LoadOrCreate<GameConfig>(
                ConfigFolder + "/GameConfig.asset");
            SignalConfig signals = LoadOrCreate<SignalConfig>(
                ConfigFolder + "/SignalConfig.asset");
            TrafficConfig traffic = LoadOrCreate<TrafficConfig>(
                ConfigFolder + "/TrafficConfig.asset");

            traffic.EnsureAllRoutesExist();
            EditorUtility.SetDirty(traffic);
            AssetDatabase.SaveAssets();

            if (!geometry.ValidateConfiguration(out string validationMessage))
            {
                EditorUtility.DisplayDialog("Geometry configuration error",
                    validationMessage, "OK");
                return;
            }

            squareSprite = LoadOrCreateSprite("Square.png", false);
            circleSprite = LoadOrCreateSprite("Circle.png", true);
            CreatePlaceholderArt();
            CreateOrUpdateDirectionalSpriteSet();
            pedestrianStopSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + "/PedestrianStopIcon.png");
            pedestrianWalkSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + "/PedestrianWalkIcon.png");
            backgroundSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                SpriteFolder + "/BackgroundPlaceholder.png");

            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject world = new GameObject("World");
            Transform roadRoot = Child(world.transform, "RoadAndMarkings").transform;
            Transform routesRoot = Child(world.transform, "Routes").transform;
            Transform signalRoot = Child(world.transform, "Signals").transform;

            float s = geometry.cameraShortSideWorldUnits;
            float roadWidth = geometry.roadWidthRatio * s;
            float laneOffset = geometry.laneCenterOffsetRatio * s;
            float crossOffset = geometry.crosswalkCenterOffsetRatio * s;
            float crossBand = geometry.crosswalkBandWidthRatio * s;
            float crossSpan = geometry.crosswalkSpanLengthRatio * s;
            float stopOffset = geometry.stopLineOffsetRatio * s;
            float stopSpan = geometry.stopLineLengthRatio * s;
            float signalOffset = geometry.signalOffsetRatio * s;
            float lateralSignalOffset = roadWidth * 0.5f + 0.04f * s;
            float roadLength = 3.0f * s;

            CreateCameraRig(geometry, game);

            // Grass/background is supplied by the full-screen background camera.
            AddRect(roadRoot, "Road_NorthSouth", Vector3.zero,
                new Vector2(roadWidth, roadLength), Hex("#45484B"), -10);
            AddRect(roadRoot, "Road_EastWest", Vector3.zero,
                new Vector2(roadLength, roadWidth), Hex("#45484B"), -9);

            // Road center markings. Dashed center lines are intentionally kept outside the junction.
            CreateCenterDashes(roadRoot, s);

            // Four crosswalk bands, each rendered as zebra stripes.
            CreateZebraCrossing(roadRoot, "Crosswalk_North", new Vector2(0f, crossOffset),
                true, crossSpan, crossBand, geometry.zebraStripeCount);
            CreateZebraCrossing(roadRoot, "Crosswalk_South", new Vector2(0f, -crossOffset),
                true, crossSpan, crossBand, geometry.zebraStripeCount);
            CreateZebraCrossing(roadRoot, "Crosswalk_East", new Vector2(crossOffset, 0f),
                false, crossSpan, crossBand, geometry.zebraStripeCount);
            CreateZebraCrossing(roadRoot, "Crosswalk_West", new Vector2(-crossOffset, 0f),
                false, crossSpan, crossBand, geometry.zebraStripeCount);

            // Stop lines: before the corresponding crosswalk on each approach.
            float stopThickness = 0.012f * s;
            AddRect(roadRoot, "StopLine_North", new Vector3(0f, stopOffset, -0.2f),
                new Vector2(stopSpan, stopThickness), Hex("#F2F2E8"), 3);
            AddRect(roadRoot, "StopLine_South", new Vector3(0f, -stopOffset, -0.2f),
                new Vector2(stopSpan, stopThickness), Hex("#F2F2E8"), 3);
            AddRect(roadRoot, "StopLine_East", new Vector3(stopOffset, 0f, -0.2f),
                new Vector2(stopThickness, stopSpan), Hex("#F2F2E8"), 3);
            AddRect(roadRoot, "StopLine_West", new Vector3(-stopOffset, 0f, -0.2f),
                new Vector2(stopThickness, stopSpan), Hex("#F2F2E8"), 3);

            // Four vehicle signal heads.
            CreateVehicleSignal(signalRoot, "VehicleSignal_North",
                new Vector2(lateralSignalOffset, signalOffset));
            CreateVehicleSignal(signalRoot, "VehicleSignal_South",
                new Vector2(-lateralSignalOffset, -signalOffset));
            CreateVehicleSignal(signalRoot, "VehicleSignal_East",
                new Vector2(signalOffset, -lateralSignalOffset));
            CreateVehicleSignal(signalRoot, "VehicleSignal_West",
                new Vector2(-signalOffset, lateralSignalOffset));

            // Eight pedestrian signal heads: both ends of each of the four crosswalks.
            CreatePedSignal(signalRoot, "PedSignal_North_EastEnd", new Vector2(crossSpan * 0.5f + 0.08f * s, crossOffset));
            CreatePedSignal(signalRoot, "PedSignal_North_WestEnd", new Vector2(-crossSpan * 0.5f - 0.08f * s, crossOffset));
            CreatePedSignal(signalRoot, "PedSignal_South_EastEnd", new Vector2(crossSpan * 0.5f + 0.08f * s, -crossOffset));
            CreatePedSignal(signalRoot, "PedSignal_South_WestEnd", new Vector2(-crossSpan * 0.5f - 0.08f * s, -crossOffset));
            CreatePedSignal(signalRoot, "PedSignal_East_NorthEnd", new Vector2(crossOffset, crossSpan * 0.5f + 0.08f * s));
            CreatePedSignal(signalRoot, "PedSignal_East_SouthEnd", new Vector2(crossOffset, -crossSpan * 0.5f - 0.08f * s));
            CreatePedSignal(signalRoot, "PedSignal_West_NorthEnd", new Vector2(-crossOffset, crossSpan * 0.5f + 0.08f * s));
            CreatePedSignal(signalRoot, "PedSignal_West_SouthEnd", new Vector2(-crossOffset, -crossSpan * 0.5f - 0.08f * s));

            // Route metadata: left-hand traffic is reflected in the lane-center positions.
            float routeExtent = 1.25f * s;
            AddRoute(routesRoot, RouteId.Vehicle_NorthToSouth, ParticipantType.Vehicle,
                SignalGroup.VehicleNorthSouth,
                new Vector3(+laneOffset, +routeExtent, 0f),
                new Vector3(+laneOffset, +stopOffset, 0f),
                new Vector3(+laneOffset, -routeExtent, 0f));
            AddRoute(routesRoot, RouteId.Vehicle_SouthToNorth, ParticipantType.Vehicle,
                SignalGroup.VehicleNorthSouth,
                new Vector3(-laneOffset, -routeExtent, 0f),
                new Vector3(-laneOffset, -stopOffset, 0f),
                new Vector3(-laneOffset, +routeExtent, 0f));

            // In Unity world coordinates (+Y=north), westbound traffic uses the south lane (-Y).
            AddRoute(routesRoot, RouteId.Vehicle_EastToWest, ParticipantType.Vehicle,
                SignalGroup.VehicleEastWest,
                new Vector3(+routeExtent, -laneOffset, 0f),
                new Vector3(+stopOffset, -laneOffset, 0f),
                new Vector3(-routeExtent, -laneOffset, 0f));
            AddRoute(routesRoot, RouteId.Vehicle_WestToEast, ParticipantType.Vehicle,
                SignalGroup.VehicleEastWest,
                new Vector3(-routeExtent, +laneOffset, 0f),
                new Vector3(-stopOffset, +laneOffset, 0f),
                new Vector3(+routeExtent, +laneOffset, 0f));

            // Pedestrian routes on the north/south crosswalks (east-west movement).
            AddPedRoute(routesRoot, RouteId.Ped_NorthCross_EastToWest,
                new Vector2(+routeExtent, +crossOffset), new Vector2(-routeExtent, +crossOffset),
                SignalGroup.PedestrianNorthSouthCrossings);
            AddPedRoute(routesRoot, RouteId.Ped_NorthCross_WestToEast,
                new Vector2(-routeExtent, +crossOffset), new Vector2(+routeExtent, +crossOffset),
                SignalGroup.PedestrianNorthSouthCrossings);
            AddPedRoute(routesRoot, RouteId.Ped_SouthCross_EastToWest,
                new Vector2(+routeExtent, -crossOffset), new Vector2(-routeExtent, -crossOffset),
                SignalGroup.PedestrianNorthSouthCrossings);
            AddPedRoute(routesRoot, RouteId.Ped_SouthCross_WestToEast,
                new Vector2(-routeExtent, -crossOffset), new Vector2(+routeExtent, -crossOffset),
                SignalGroup.PedestrianNorthSouthCrossings);

            // Pedestrian routes on the east/west crosswalks (north-south movement).
            AddPedRoute(routesRoot, RouteId.Ped_EastCross_NorthToSouth,
                new Vector2(+crossOffset, +routeExtent), new Vector2(+crossOffset, -routeExtent),
                SignalGroup.PedestrianEastWestCrossings);
            AddPedRoute(routesRoot, RouteId.Ped_EastCross_SouthToNorth,
                new Vector2(+crossOffset, -routeExtent), new Vector2(+crossOffset, +routeExtent),
                SignalGroup.PedestrianEastWestCrossings);
            AddPedRoute(routesRoot, RouteId.Ped_WestCross_NorthToSouth,
                new Vector2(-crossOffset, +routeExtent), new Vector2(-crossOffset, -routeExtent),
                SignalGroup.PedestrianEastWestCrossings);
            AddPedRoute(routesRoot, RouteId.Ped_WestCross_SouthToNorth,
                new Vector2(-crossOffset, -routeExtent), new Vector2(-crossOffset, +routeExtent),
                SignalGroup.PedestrianEastWestCrossings);

            // Composite pedestrian trips: cross one arm, turn at the corner, cross the adjacent arm.
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_NorthToWest,
                new Vector2(+routeExtent, +crossOffset), new Vector2(-crossOffset, +crossOffset),
                new Vector2(0f, +crossOffset), new Vector2(-crossOffset, 0f),
                new Vector2(-crossOffset, -routeExtent),
                SignalGroup.PedestrianNorthSouthCrossings, SignalGroup.PedestrianEastWestCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_NorthToEast,
                new Vector2(-routeExtent, +crossOffset), new Vector2(+crossOffset, +crossOffset),
                new Vector2(0f, +crossOffset), new Vector2(+crossOffset, 0f),
                new Vector2(+crossOffset, -routeExtent),
                SignalGroup.PedestrianNorthSouthCrossings, SignalGroup.PedestrianEastWestCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_SouthToEast,
                new Vector2(-routeExtent, -crossOffset), new Vector2(+crossOffset, -crossOffset),
                new Vector2(0f, -crossOffset), new Vector2(+crossOffset, 0f),
                new Vector2(+crossOffset, +routeExtent),
                SignalGroup.PedestrianNorthSouthCrossings, SignalGroup.PedestrianEastWestCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_SouthToWest,
                new Vector2(+routeExtent, -crossOffset), new Vector2(-crossOffset, -crossOffset),
                new Vector2(0f, -crossOffset), new Vector2(-crossOffset, 0f),
                new Vector2(-crossOffset, +routeExtent),
                SignalGroup.PedestrianNorthSouthCrossings, SignalGroup.PedestrianEastWestCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_EastToNorth,
                new Vector2(+crossOffset, -routeExtent), new Vector2(+crossOffset, +crossOffset),
                new Vector2(+crossOffset, 0f), new Vector2(0f, +crossOffset),
                new Vector2(-routeExtent, +crossOffset),
                SignalGroup.PedestrianEastWestCrossings, SignalGroup.PedestrianNorthSouthCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_EastToSouth,
                new Vector2(+crossOffset, +routeExtent), new Vector2(+crossOffset, -crossOffset),
                new Vector2(+crossOffset, 0f), new Vector2(0f, -crossOffset),
                new Vector2(-routeExtent, -crossOffset),
                SignalGroup.PedestrianEastWestCrossings, SignalGroup.PedestrianNorthSouthCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_WestToSouth,
                new Vector2(-crossOffset, +routeExtent), new Vector2(-crossOffset, -crossOffset),
                new Vector2(-crossOffset, 0f), new Vector2(0f, -crossOffset),
                new Vector2(+routeExtent, -crossOffset),
                SignalGroup.PedestrianEastWestCrossings, SignalGroup.PedestrianNorthSouthCrossings);
            AddCompositePedRoute(routesRoot, RouteId.Ped_Trip_WestToNorth,
                new Vector2(-crossOffset, -routeExtent), new Vector2(-crossOffset, +crossOffset),
                new Vector2(-crossOffset, 0f), new Vector2(0f, +crossOffset),
                new Vector2(+routeExtent, +crossOffset),
                SignalGroup.PedestrianEastWestCrossings, SignalGroup.PedestrianNorthSouthCrossings);

            // Keep references discoverable in the scene hierarchy.
            GameObject configRoot = new GameObject("ConfigurationReferences");
            configRoot.AddComponent<SceneConfigReferences>().SetReferences(
                geometry, game, signals, traffic);
            configRoot.AddComponent<Phase2RuntimeController>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log("Sheep Crossing Phase 2 scene generated. Routes: 4 vehicle + 16 pedestrian demand patterns; signals: 4 vehicle + 8 pedestrian.");
            EditorUtility.DisplayDialog("Sheep Crossing",
                "MainScene was generated with Phase 2 runtime. The scene contains fixed intersection geometry, 20 route markers (including 8 composite pedestrian trips), 12 signal heads, sheep spawning, signal control, and the runtime UI.",
                "OK");
        }

        private static void CreateCameraRig(GeometryConfig geometry, GameConfig game)
        {
            GameObject background = new GameObject("Background Camera");
            Camera bgCamera = background.AddComponent<Camera>();
            bgCamera.orthographic = true;
            bgCamera.orthographicSize = 5f;
            bgCamera.rect = new Rect(0f, 0f, 1f, 1f);
            bgCamera.depth = -2f;
            bgCamera.clearFlags = CameraClearFlags.SolidColor;
            bgCamera.backgroundColor = Hex("#252B2D");
            bgCamera.cullingMask = 0;

            GameObject backgroundImage = new GameObject("BackgroundImage");
            SpriteRenderer backgroundRenderer = backgroundImage.AddComponent<SpriteRenderer>();
            backgroundRenderer.sprite = backgroundSprite;
            backgroundRenderer.sortingOrder = -100;
            backgroundImage.transform.position = new Vector3(0f, 0f, 5f);
            backgroundImage.transform.localScale = new Vector3(14f, 11f, 1f);

            GameObject main = new GameObject("Main Camera");
            main.tag = "MainCamera";
            // Keep the camera at z=-10, as verified in the Unity Game view.
            // SpriteRenderer geometry is at z=0 or slightly negative z.
            main.transform.position = new Vector3(0f, 0f, -10f);

            Camera camera = main.AddComponent<Camera>();
            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.orthographicSize = 5f;
            camera.rect = new Rect(0f, 0f, game.gameViewportWidthRatio, 1f);
            camera.depth = -1f;
            camera.clearFlags = CameraClearFlags.Depth;
            camera.cullingMask = ~0;
            CameraShortSideFitter fitter = main.AddComponent<CameraShortSideFitter>();
            fitter.SetShortSide(geometry.cameraShortSideWorldUnits);

            GameObject placeholder = new GameObject("UI Placeholder - Right 30 Percent");
            placeholder.transform.position = new Vector3(0f, 0f, 0f);
        }

        private static void CreateCenterDashes(Transform parent, float s)
        {
            float dashLength = 0.09f * s;
            float gap = 0.055f * s;
            float thickness = 0.006f * s;
            float exclusion = 0.34f * s;

            for (float y = -1.45f * s; y <= 1.45f * s; y += dashLength + gap)
            {
                if (Mathf.Abs(y) < exclusion)
                    continue;
                AddRect(parent, "CenterDash_NS", new Vector3(0f, y, -0.15f),
                    new Vector2(thickness, dashLength), Hex("#D8B64B"), 1);
            }

            for (float x = -1.45f * s; x <= 1.45f * s; x += dashLength + gap)
            {
                if (Mathf.Abs(x) < exclusion)
                    continue;
                AddRect(parent, "CenterDash_EW", new Vector3(x, 0f, -0.15f),
                    new Vector2(dashLength, thickness), Hex("#D8B64B"), 1);
            }
        }

        private static void CreateZebraCrossing(
            Transform parent, string name, Vector2 center, bool horizontalBars,
            float span, float band, int stripeCount)
        {
            GameObject group = Child(parent, name);
            float gap = band * 0.12f;
            float stripeThickness = (band - gap * (stripeCount - 1)) / stripeCount;

            for (int i = 0; i < stripeCount; i++)
            {
                float offset = -band * 0.5f + stripeThickness * 0.5f
                               + i * (stripeThickness + gap);
                Vector2 position = horizontalBars
                    ? new Vector2(center.x, center.y + offset)
                    : new Vector2(center.x + offset, center.y);

                Vector2 size = horizontalBars
                    ? new Vector2(span, stripeThickness)
                    : new Vector2(stripeThickness, span);

                AddRect(group.transform, "ZebraStripe_" + (i + 1),
                    new Vector3(position.x, position.y, -0.18f),
                    size, Hex("#F3F3EA"), 2);
            }
        }

        private static void CreateVehicleSignal(Transform parent, string name, Vector2 position)
        {
            GameObject group = Child(parent, name);
            // Japanese-style horizontal three-aspect vehicle signal.
            AddRect(group.transform, "Housing", new Vector3(position.x, position.y, -0.4f),
                new Vector2(0.94f, 0.40f), Hex("#171C20"), 20);
            AddRect(group.transform, "Visor", new Vector3(position.x, position.y + 0.155f, -0.43f),
                new Vector2(0.90f, 0.045f), Hex("#30383D"), 21);

            float[] x = { -0.29f, 0f, 0.29f };
            string[] labels = { "Lamp_Red", "Lamp_Yellow", "Lamp_Green" };
            for (int i = 0; i < 3; i++)
            {
                AddSprite(group.transform, "Socket_" + labels[i], circleSprite,
                    new Vector3(position.x + x[i], position.y, -0.46f),
                    new Vector2(0.29f, 0.29f), Hex("#080B0D"), 22);
                Color tint = i == 0 ? new Color(1f, 0f, 0f) :
                    i == 1 ? new Color(1f, 1f, 0f) : new Color(0f, 1f, 0f);
                AddSprite(group.transform, labels[i], circleSprite,
                    new Vector3(position.x + x[i], position.y, -0.5f),
                    new Vector2(0.22f, 0.22f), tint, 23);
            }
        }

        private static void CreatePedSignal(Transform parent, string name, Vector2 position)
        {
            GameObject group = Child(parent, name);
            // Japanese pedestrian signal: two vertically stacked windows with stop/walk figures.
            AddRect(group.transform, "Housing", new Vector3(position.x, position.y, -0.4f),
                new Vector2(0.42f, 0.78f), Hex("#171C20"), 20);
            AddRect(group.transform, "Visor", new Vector3(position.x, position.y + 0.36f, -0.43f),
                new Vector2(0.38f, 0.035f), Hex("#30383D"), 21);
            AddSprite(group.transform, "Lamp_Stop", pedestrianStopSprite,
                new Vector3(position.x, position.y + 0.18f, -0.5f),
                new Vector2(0.29f, 0.29f), new Color(1f, 0f, 0f), 22);
            AddSprite(group.transform, "Lamp_Walk", pedestrianWalkSprite,
                new Vector3(position.x, position.y - 0.18f, -0.5f),
                new Vector2(0.29f, 0.29f), new Color(0f, 1f, 0f), 22);
        }

        private static void AddRoute(
            Transform parent, RouteId id, ParticipantType type, SignalGroup group,
            Vector3 start, Vector3 stop, Vector3 exit)
        {
            GameObject route = new GameObject(id.ToString());
            route.transform.SetParent(parent, false);
            route.transform.position = (start + exit) * 0.5f;
            RouteMarker marker = route.AddComponent<RouteMarker>();
            marker.routeId = id;
            marker.participantType = type;
            marker.signalGroup = group;
            marker.startPoint = start;
            marker.stopLinePoint = stop;
            marker.exitPoint = exit;
        }

        private static void AddPedRoute(
            Transform parent, RouteId id, Vector2 start, Vector2 exit, SignalGroup group)
        {
            Vector3 start3 = new Vector3(start.x, start.y, 0f);
            Vector3 exit3 = new Vector3(exit.x, exit.y, 0f);
            Vector3 midpoint = (start3 + exit3) * 0.5f;
            AddRoute(parent, id, ParticipantType.Pedestrian, group,
                start3, midpoint, exit3);
        }

        private static void AddCompositePedRoute(
            Transform parent, RouteId id, Vector2 start, Vector2 corner,
            Vector2 firstStop, Vector2 secondStop, Vector2 exit,
            SignalGroup firstSignal, SignalGroup secondSignal)
        {
            AddPedRoute(parent, id, start, exit, firstSignal);
            RouteMarker marker = parent.Find(id.ToString()).GetComponent<RouteMarker>();
            marker.isCompositePedestrianTrip = true;
            marker.cornerPoint = new Vector3(corner.x, corner.y, 0f);
            marker.stopLinePoint = new Vector3(firstStop.x, firstStop.y, 0f);
            marker.secondStopLinePoint = new Vector3(secondStop.x, secondStop.y, 0f);
            marker.secondSignalGroup = secondSignal;
        }

        private static GameObject AddRect(
            Transform parent, string name, Vector3 position, Vector2 size, Color color, int sortingOrder)
        {
            return AddSprite(parent, name, squareSprite, position, size, color, sortingOrder);
        }

        private static GameObject AddSprite(
            Transform parent, string name, Sprite sprite, Vector3 position,
            Vector2 size, Color color, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return go;
        }

        private static GameObject Child(Transform parent, string name)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;

            asset = ScriptableObject.CreateInstance<T>();
            if (asset is GeometryConfig geometry)
            {
                // Keep the approved geometry ratios as the editable source of truth.
                geometry.roadWidthRatio = 0.32f;
                geometry.laneWidthRatio = 0.16f;
                geometry.laneCenterOffsetRatio = 0.08f;
                geometry.crosswalkCenterOffsetRatio = 0.16f;
                geometry.crosswalkBandWidthRatio = 0.04f;
                geometry.crosswalkSpanLengthRatio = 0.32f;
                geometry.stopLineOffsetRatio = 0.22f;
                geometry.stopLineLengthRatio = 0.32f;
                geometry.signalOffsetRatio = 0.27f;
                geometry.cameraShortSideWorldUnits = 10f;
                geometry.gameViewportWidthRatio = 0.70f;
            }
            else if (asset is GameConfig game)
            {
                game.gameDurationRealSeconds = 60f;
                game.gameTimeScale = 3f;
                game.simulationStepSeconds = 0.05f;
                game.gameViewportWidthRatio = 0.70f;
            }
            else if (asset is SignalConfig signal)
            {
                signal.cycleLengthSeconds = 36f;
                signal.pedestrianRedClearanceDelaySeconds = 2f;
                signal.vehicleYellowSeconds = 3f;
                signal.allRedSeconds = 1f;
                signal.cycleLengthIncludesClearance = true;
            }
            else if (asset is TrafficConfig traffic)
            {
                traffic.maxConcurrentSheep = 0;
                traffic.demandVariationRatio = 0f;
                traffic.demandChangeEvents = 0;
                traffic.EnsureAllRoutesExist();
            }

            AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Sprite LoadOrCreateSprite(string fileName, bool circle)
        {
            string path = SpriteFolder + "/" + fileName;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
                return sprite;

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = true;
                    if (circle)
                    {
                        float dx = (x + 0.5f - size * 0.5f) / (size * 0.5f);
                        float dy = (y + 0.5f - size * 0.5f) / (size * 0.5f);
                        inside = dx * dx + dy * dy <= 1f;
                    }
                    texture.SetPixel(x, y, inside ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            }
            texture.Apply();

            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }


        private static void CreateOrUpdateDirectionalSpriteSet()
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(DirectionalSpriteSheetPath)
                .OfType<Sprite>().ToArray();
            if (sprites.Length == 0)
            {
                Debug.LogWarning("Directional sprite sheet not found or not sliced: " +
                                 DirectionalSpriteSheetPath);
                return;
            }

            Sprite Find(string suffix)
            {
                string expected = "sheeps-tile_" + suffix;
                foreach (Sprite sprite in sprites)
                    if (sprite.name == expected) return sprite;
                return null;
            }

            SheepSpriteSet set = AssetDatabase.LoadAssetAtPath<SheepSpriteSet>(
                DirectionalSpriteSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<SheepSpriteSet>();
                AssetDatabase.CreateAsset(set, DirectionalSpriteSetPath);
            }

            set.vehicleRight = Find("Vright");
            set.vehicleForward = Find("Vforward");
            set.vehicleRear = Find("Vrear");
            set.vehicleLeft = Find("Vleft");
            set.pedestrianRight = Find("Pright");
            set.pedestrianForward = Find("Pforward");
            set.pedestrianRear = Find("Prear");
            set.pedestrianLeft = Find("Pleft");

            int assigned = new Sprite[]
            {
                set.vehicleRight, set.vehicleForward, set.vehicleRear, set.vehicleLeft,
                set.pedestrianRight, set.pedestrianForward, set.pedestrianRear, set.pedestrianLeft
            }.Count(sprite => sprite != null);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            if (assigned != 8)
                Debug.LogWarning("Directional sprite set assigned " + assigned +
                    "/8 sprites. Check sprite names in sheeps-tile.png.");
            else
                Debug.Log("Directional sprite set updated with all 8 sliced sprites.");
        }

        private static void CreatePlaceholderArt()
        {
            CreatePlaceholderTexture("BackgroundPlaceholder.png", 256, (x, y) =>
            {
                float variation = ((x / 16 + y / 16) % 2 == 0) ? 0.025f : -0.015f;
                return new Color(0.22f + variation, 0.38f + variation, 0.20f, 1f);
            });

            CreatePlaceholderTexture("SheepPlaceholder.png", 64, (x, y) =>
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                bool body = Mathf.Pow((px - 29f) / 21f, 2f) + Mathf.Pow((py - 34f) / 17f, 2f) <= 1f;
                bool head = Mathf.Pow((px - 49f) / 9f, 2f) + Mathf.Pow((py - 40f) / 9f, 2f) <= 1f;
                bool leg = (px > 17f && px < 22f || px > 36f && px < 41f) && py > 43f && py < 59f;
                if (leg) return new Color(0.18f, 0.17f, 0.16f, 1f);
                if (head) return new Color(0.28f, 0.27f, 0.25f, 1f);
                if (body) return new Color(0.96f, 0.94f, 0.86f, 1f);
                return Color.clear;
            });

            // White pedestrian silhouettes are tinted red/green by the live signal state.
            CreatePlaceholderTexture("PedestrianStopIcon.png", 64, (x, y) =>
            {
                float px = x + 0.5f, py = y + 0.5f;
                bool head = (px - 32f) * (px - 32f) + (py - 49f) * (py - 49f) <= 7f * 7f;
                bool torso = px >= 27f && px <= 37f && py >= 23f && py <= 43f;
                bool arms = py >= 35f && py <= 40f && px >= 15f && px <= 49f;
                bool legs = (px >= 27f && px <= 32f || px >= 33f && px <= 38f) && py >= 7f && py <= 24f;
                return head || torso || arms || legs ? Color.white : Color.clear;
            });
            CreatePlaceholderTexture("PedestrianWalkIcon.png", 64, (x, y) =>
            {
                float px = x + 0.5f, py = y + 0.5f;
                bool head = (px - 32f) * (px - 32f) + (py - 49f) * (py - 49f) <= 7f * 7f;
                bool torso = px >= 27f && px <= 37f && py >= 25f && py <= 43f;
                bool arms = (py >= 35f && py <= 40f && px >= 15f && px <= 30f) ||
                            (py >= 37f && py <= 42f && px >= 34f && px <= 49f);
                bool legs = (py >= 7f && py <= 27f && px >= 25f && px <= 31f) ||
                            (py >= 7f && py <= 27f && px >= 34f && px <= 40f);
                return head || torso || arms || legs ? Color.white : Color.clear;
            });
        }

        private static void CreatePlaceholderTexture(string fileName, int size, System.Func<int, int, Color> pixel)
        {
            string path = SpriteFolder + "/" + fileName;
            if (AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) return;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                texture.SetPixel(x, y, pixel(x, y));
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }
    }
}
