using System;
using System.Collections.Generic;
using UnityEngine;
using SheepCrossing.Geometry;

namespace SheepCrossing.Configuration
{
    [Serializable]
    public sealed class RouteSpawnSetting
    {
        public RouteId route;
        [Min(0f)] public float spawnRatePerSimulationSecond = 0f;
    }

    [CreateAssetMenu(fileName = "TrafficConfig", menuName = "Sheep Crossing/Traffic Config")]
    public sealed class TrafficConfig : ScriptableObject
    {
        [Tooltip("One independent spawn rate for each of the 20 demand patterns (4 vehicle + 8 single-crossing + 8 two-crossing pedestrian patterns). Values are not tuned in Phase 1; zero means disabled.")]
        public RouteSpawnSetting[] routeSettings = Array.Empty<RouteSpawnSetting>();

        [Tooltip("0 means not yet configured. Set a positive cap before enabling traffic simulation.")]
        [Min(0)] public int maxConcurrentSheep = 0;

        [Tooltip("Relative random variation in route demand. 0 means no variation.")]
        [Range(0f, 1f)] public float demandVariationRatio = 0f;

        [Tooltip("Number of demand changes during one game. 0 means no scheduled changes.")]
        [Min(0)] public int demandChangeEvents = 0;

        [Header("Reproducibility")]
        public bool useFixedRandomSeed = true;
        public int randomSeed = 12345;

        public void EnsureAllRoutesExist()
        {
            RouteId[] ids = (RouteId[])Enum.GetValues(typeof(RouteId));
            var existing = new Dictionary<RouteId, RouteSpawnSetting>();

            if (routeSettings != null)
            {
                foreach (RouteSpawnSetting setting in routeSettings)
                {
                    if (setting != null)
                        existing[setting.route] = setting;
                }
            }

            var rebuilt = new RouteSpawnSetting[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                if (existing.TryGetValue(ids[i], out RouteSpawnSetting setting))
                {
                    rebuilt[i] = setting;
                }
                else
                {
                    bool vehicle = ids[i].ToString().StartsWith("Vehicle_");
                    rebuilt[i] = new RouteSpawnSetting
                    {
                        route = ids[i],
                        spawnRatePerSimulationSecond = vehicle ? 0.12f : 0.10f
                    };
                }
            }

            routeSettings = rebuilt;
            if (maxConcurrentSheep <= 0) maxConcurrentSheep = 36;
            if (demandVariationRatio <= 0f) demandVariationRatio = 0.20f;
            if (demandChangeEvents <= 0) demandChangeEvents = 2;
        }
    }
}
