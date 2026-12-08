using UnityEngine;

namespace SantaRush.Interfaces
{
    /// <summary>Why a delivery attempt was refused.</summary>
    public enum DeliveryRejectionReason
    {
        /// <summary>The game is not in <see cref="GameState.Playing"/>.</summary>
        GameNotRunning = 0,
        /// <summary>This house has already received its gift.</summary>
        AlreadyDelivered = 1,
        /// <summary>Santa has no gifts left in the sleigh.</summary>
        NoGiftsRemaining = 2,
        /// <summary>The house ID is not registered with the game manager.</summary>
        UnknownHouse = 3,
    }

    /// <summary>Snapshot of delivery progress for HUD/score display.</summary>
    public readonly struct DeliveryProgress
    {
        public DeliveryProgress(int delivered, int required, int totalHouses, int giftsRemaining)
        {
            Delivered = delivered;
            Required = required;
            TotalHouses = totalHouses;
            GiftsRemaining = giftsRemaining;
        }

        /// <summary>Gifts delivered so far this round.</summary>
        public int Delivered { get; }
        /// <summary>Deliveries needed to win.</summary>
        public int Required { get; }
        /// <summary>Houses registered for this round.</summary>
        public int TotalHouses { get; }
        /// <summary>Gifts still in the sleigh.</summary>
        public int GiftsRemaining { get; }
        /// <summary>Delivered / Required, clamped to 0..1.</summary>
        public float Normalized => Required <= 0 ? 1f : Mathf.Clamp01((float)Delivered / Required);

        public override string ToString() => $"{Delivered}/{Required} (houses {TotalHouses}, gifts left {GiftsRemaining})";
    }

    /// <summary>Raised once per successful delivery.</summary>
    public readonly struct GiftDeliveredEvent
    {
        public GiftDeliveredEvent(string houseId, Vector3 position, DeliveryProgress progress, float timeRemaining)
        {
            HouseId = houseId;
            Position = position;
            Progress = progress;
            TimeRemaining = timeRemaining;
        }

        public string HouseId { get; }
        /// <summary>World position of the house's delivery point (for VFX/SFX).</summary>
        public Vector3 Position { get; }
        public DeliveryProgress Progress { get; }
        public float TimeRemaining { get; }
    }

    /// <summary>Raised when Santa passes a delivery trigger but the delivery is refused.</summary>
    public readonly struct DeliveryRejectedEvent
    {
        public DeliveryRejectedEvent(string houseId, Vector3 position, DeliveryRejectionReason reason)
        {
            HouseId = houseId;
            Position = position;
            Reason = reason;
        }

        public string HouseId { get; }
        public Vector3 Position { get; }
        public DeliveryRejectionReason Reason { get; }
    }
}
