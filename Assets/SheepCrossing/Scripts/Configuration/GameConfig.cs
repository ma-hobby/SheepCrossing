using UnityEngine;

namespace SheepCrossing.Configuration
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Sheep Crossing/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Game duration (real time) and simulation") ]
        [Min(1f)] public float gameDurationRealSeconds = 60f;
        [Min(0.1f)] public float gameTimeScale = 3f;
        [Min(0.001f)] public float simulationStepSeconds = 0.05f;

        [Header("Sheep movement (real-world units)")]
        [Tooltip("Vehicle speed in km/h.")]
        [Min(0.1f)] public float vehicleSheepSpeed = 21.6f;
        [Tooltip("Pedestrian speed in km/h.")]
        [Min(0.1f)] public float pedestrianSheepSpeed = 8.44f;
        [Tooltip("Vehicle acceleration in m/s².")]
        [Min(0.1f)] public float vehicleSheepAcceleration = 28.125f;
        [Tooltip("Pedestrian acceleration in m/s².")]
        [Min(0.1f)] public float pedestrianSheepAcceleration = 11.25f;
        [Tooltip("Minimum following distance in meters.")]
        [Min(0.05f)] public float minimumFollowingGap = 1.03f;
        [Tooltip("Vehicle braking deceleration magnitude in m/s².")]
        [Min(0.1f)] public float vehicleDeceleration = 16.875f;
        [Range(0f, 1f)] public float vehiclePedestrianYieldProbability = 0.5f;
        [Min(0f)] public float pedestrianVehicleVisibilityDistanceMeters = 5f;
        [Min(0.1f)] public float vehicleFollowingTimeHeadway = 1.5f;

        [Header("Participant dimensions (real-world reference)")]
        [Min(0.1f)] public float referenceLaneWidthMeters = 3f;
        [Range(0.1f, 1f)] public float vehicleWidthLaneRatio = 0.60f;
        [Min(0.1f)] public float vehicleLengthWidthRatio = 2f;
        [Min(0.1f)] public float pedestrianSizeMeters = 0.60f;

        [Header("Presentation")]
        [Range(0.5f, 0.9f)] public float gameViewportWidthRatio = 0.70f;
    }
}
