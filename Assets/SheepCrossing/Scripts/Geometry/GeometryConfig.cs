using UnityEngine;

namespace SheepCrossing.Geometry
{
    [CreateAssetMenu(fileName = "GeometryConfig", menuName = "Sheep Crossing/Geometry Config")]
    public sealed class GeometryConfig : ScriptableObject
    {
        [Header("All geometry dimensions are ratios of the camera viewport short side (S).")]
        [Min(0.01f)] public float roadWidthRatio = 0.32f;
        [Min(0.01f)] public float laneWidthRatio = 0.16f;
        [Min(0.001f)] public float laneCenterOffsetRatio = 0.08f;

        [Header("Crosswalk")]
        [Min(0.001f)] public float crosswalkCenterOffsetRatio = 0.16f;
        [Min(0.001f)] public float crosswalkBandWidthRatio = 0.04f;
        [Min(0.01f)] public float crosswalkSpanLengthRatio = 0.32f;
        [Range(3, 9)] public int zebraStripeCount = 5;

        [Header("Stop line and signals")]
        [Min(0.01f)] public float stopLineOffsetRatio = 0.22f;
        [Min(0.01f)] public float stopLineLengthRatio = 0.32f;
        [Min(0.01f)] public float signalOffsetRatio = 0.27f;

        [Header("Camera and layout")]
        [Min(1f)] public float cameraShortSideWorldUnits = 10f;
        [Range(0.5f, 0.9f)] public float gameViewportWidthRatio = 0.70f;

        public bool ValidateConfiguration(out string message)
        {
            if (roadWidthRatio <= 0f || laneWidthRatio <= 0f)
            {
                message = "Road width and lane width must be positive.";
                return false;
            }

            if (Mathf.Abs(roadWidthRatio - 2f * laneWidthRatio) > 0.001f)
            {
                message = "For the current two-way, one-lane-per-direction layout, roadWidthRatio must equal 2 * laneWidthRatio.";
                return false;
            }

            if (laneCenterOffsetRatio >= roadWidthRatio * 0.5f)
            {
                message = "Lane centers must remain inside the road.";
                return false;
            }

            if (crosswalkCenterOffsetRatio <= 0f ||
                crosswalkBandWidthRatio <= 0f ||
                crosswalkSpanLengthRatio <= 0f ||
                stopLineOffsetRatio <= crosswalkCenterOffsetRatio + crosswalkBandWidthRatio * 0.5f)
            {
                message = "Crosswalk and stop-line dimensions/positions are inconsistent.";
                return false;
            }

            message = "OK";
            return true;
        }
    }
}
