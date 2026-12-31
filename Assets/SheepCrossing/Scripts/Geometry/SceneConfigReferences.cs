using UnityEngine;
using SheepCrossing.Configuration;

namespace SheepCrossing.Geometry
{
    /// <summary>
    /// Makes the phase configuration assets easy to locate from the generated scene.
    /// No runtime simulation is started by this component.
    /// </summary>
    public sealed class SceneConfigReferences : MonoBehaviour
    {
        public GeometryConfig geometry;
        public GameConfig game;
        public SignalConfig signals;
        public TrafficConfig traffic;

        public void SetReferences(
            GeometryConfig geometryConfig, GameConfig gameConfig,
            SignalConfig signalConfig, TrafficConfig trafficConfig)
        {
            geometry = geometryConfig;
            game = gameConfig;
            signals = signalConfig;
            traffic = trafficConfig;
        }
    }
}
