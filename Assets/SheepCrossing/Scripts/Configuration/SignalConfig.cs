using UnityEngine;

namespace SheepCrossing.Configuration
{
    [CreateAssetMenu(fileName = "SignalConfig", menuName = "Sheep Crossing/Signal Config")]
    public sealed class SignalConfig : ScriptableObject
    {
        [Header("Automatic mode (simulation seconds)")]
        [Min(1f)] public float cycleLengthSeconds = 36f;
        [Min(0f)] public float pedestrianRedClearanceDelaySeconds = 2f;
        [Min(0f)] public float vehicleYellowSeconds = 3f;
        [Min(0f)] public float allRedSeconds = 1f;

        [Tooltip("The 36-second cycle includes both green phases and their clearance intervals.")]
        public bool cycleLengthIncludesClearance = true;

        [Header("Mode switching")]
        [Tooltip("When returning to automatic mode, hold all-red for this duration before starting the next phase.")]
        [Min(0f)] public float manualToAutoAllRedSeconds = 1f;
    }
}
