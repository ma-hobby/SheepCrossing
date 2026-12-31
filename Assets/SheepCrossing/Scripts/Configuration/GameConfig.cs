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

        [Header("Sheep movement (world units / simulation second)")]
        [Min(0.1f)] public float vehicleSheepSpeed = 3.2f;
        [Min(0.1f)] public float pedestrianSheepSpeed = 1.25f;
        [Min(0.1f)] public float vehicleSheepAcceleration = 5f;
        [Min(0.1f)] public float pedestrianSheepAcceleration = 2f;
        [Min(0.05f)] public float minimumFollowingGap = 0.55f;
        [Min(0.1f)] public float vehicleDeceleration = 3f;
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
