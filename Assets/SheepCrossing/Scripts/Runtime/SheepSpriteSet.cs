using UnityEngine;

namespace SheepCrossing.Runtime
{
    /// <summary>
    /// Runtime-loadable references to the eight direction-specific sprites sliced
    /// from sheeps-tile.png. Screen right is Right; screen up is Forward.
    /// </summary>
    public sealed class SheepSpriteSet : ScriptableObject
    {
        public Sprite vehicleRight;
        public Sprite vehicleForward;
        public Sprite vehicleRear;
        public Sprite vehicleLeft;
        public Sprite pedestrianRight;
        public Sprite pedestrianForward;
        public Sprite pedestrianRear;
        public Sprite pedestrianLeft;
    }
}