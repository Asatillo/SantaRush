using System;
using UnityEngine;

namespace SantaRush.Interfaces
{
    /// <summary>A house that can receive one gift. Implemented by HouseDeliveryPoint.</summary>
    public interface IDeliveryPoint
    {
        /// <summary>Unique, stable ID (e.g. "house-01").</summary>
        string HouseId { get; }
        bool IsDelivered { get; }
        /// <summary>World position above the chimney/roof used for VFX and navigation markers.</summary>
        Vector3 DeliveryPosition { get; }
        /// <summary>Raised when IsDelivered changes (true on delivery, false on reset).</summary>
        event Action<IDeliveryPoint> DeliveredStateChanged;
    }
}
