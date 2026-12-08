using System;
using UnityEngine;

namespace SantaRush.Core
{
    /// <summary>Round rules. Serialized on the GameManager inspector.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        [Min(1)] public int totalHouses = 8;
        [Min(1)] public int requiredDeliveries = 6;
        [Min(1f)] public float timeLimitSeconds = 90f;
        [Min(1)] public int giftsPerHouse = 1;

        public int TotalGifts => Math.Max(0, totalHouses) * Math.Max(0, giftsPerHouse);

        public GameSettings Clone() => (GameSettings)MemberwiseClone();
    }
}
