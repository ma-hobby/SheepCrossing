using UnityEngine;
using SheepCrossing.Geometry;

namespace SheepCrossing.Runtime
{
    public enum SheepMotionState
    {
        Moving,
        WaitingForPedestrianSignal,
        WaitingForVehicleSignal,
        WaitingAtCornerForSecondCrossing,
        FollowingAnotherSheep,
        YieldingForPedestrians,
        Completed
    }

    /// <summary>
    /// Runtime state mirror for inspecting an individual sheep in the Unity Inspector.
    /// Values are updated by Phase2RuntimeController; this component does not control movement.
    /// </summary>
    public sealed class SheepInspectorState : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private RouteId routeId;
        [SerializeField] private ParticipantType participantType;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float distanceAlongRoute;
        [SerializeField] private float currentSpeed;
        [SerializeField] private float routeLength;
        [SerializeField, Range(0f, 1f)] private float normalizedProgress;

        [Header("Pedestrian crossing")]
        [SerializeField] private int crossingLeg;
        [SerializeField] private bool crossingCommitted;
        [SerializeField] private SignalGroup currentSignalGroup;
        [SerializeField] private SignalAspect currentSignalAspect;

        [Header("State")]
        [SerializeField] private SheepMotionState motionState;
        [SerializeField] private string stopReason;

        [Header("Vehicle yielding (Phase 3)")]
        [SerializeField] private bool yieldDecisionMade;
        [SerializeField] private bool yieldingForPedestrians;

        public void UpdateSnapshot(
            RouteId route, ParticipantType participant, float distance, float speed,
            float totalLength, int leg, bool committed, SignalGroup signalGroup,
            SignalAspect signalAspect, SheepMotionState state, string reason,
            bool hasYieldDecision, bool isYielding)
        {
            routeId = route;
            participantType = participant;
            distanceAlongRoute = distance;
            currentSpeed = speed;
            routeLength = totalLength;
            normalizedProgress = totalLength > 0.0001f ? Mathf.Clamp01(distance / totalLength) : 0f;
            crossingLeg = leg;
            crossingCommitted = committed;
            currentSignalGroup = signalGroup;
            currentSignalAspect = signalAspect;
            motionState = state;
            stopReason = reason;
            yieldDecisionMade = hasYieldDecision;
            yieldingForPedestrians = isYielding;
        }
    }
}
