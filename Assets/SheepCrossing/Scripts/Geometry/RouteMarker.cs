using UnityEngine;

namespace SheepCrossing.Geometry
{
    public enum RouteId
    {
        Vehicle_NorthToSouth,
        Vehicle_SouthToNorth,
        Vehicle_EastToWest,
        Vehicle_WestToEast,

        Ped_NorthCross_EastToWest,
        Ped_NorthCross_WestToEast,
        Ped_SouthCross_EastToWest,
        Ped_SouthCross_WestToEast,
        Ped_EastCross_NorthToSouth,
        Ped_EastCross_SouthToNorth,
        Ped_WestCross_NorthToSouth,
        Ped_WestCross_SouthToNorth,

        // Two-crosswalk pedestrian trips, named by their origin and destination arms.
        Ped_Trip_NorthToWest,
        Ped_Trip_NorthToEast,
        Ped_Trip_SouthToEast,
        Ped_Trip_SouthToWest,
        Ped_Trip_EastToNorth,
        Ped_Trip_EastToSouth,
        Ped_Trip_WestToSouth,
        Ped_Trip_WestToNorth
    }

    public enum ParticipantType
    {
        Vehicle,
        Pedestrian
    }

    public enum SignalGroup
    {
        VehicleNorthSouth,
        VehicleEastWest,
        PedestrianNorthSouthCrossings,
        PedestrianEastWestCrossings
    }

    /// <summary>
    /// Phase-1 route metadata. Later traffic simulation uses these world-space points.
    /// This component does not move or spawn agents.
    /// </summary>
    public sealed class RouteMarker : MonoBehaviour
    {
        public RouteId routeId;
        public ParticipantType participantType;
        public SignalGroup signalGroup;
        public Vector3 startPoint;
        public Vector3 stopLinePoint;
        public Vector3 exitPoint;

        [Header("Optional second crossing for composite pedestrian trips")]
        public bool isCompositePedestrianTrip;
        public Vector3 cornerPoint;
        public Vector3 secondStopLinePoint;
        public SignalGroup secondSignalGroup;
    }
}
