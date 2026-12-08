using SantaRush.Interfaces;

namespace SantaRush.Gameplay
{
    /// <summary>Gameplay-internal seam: houses report carrier entries here (implemented by GameManager).</summary>
    public interface IDeliveryReceiver
    {
        /// <summary>Returns null when accepted (the point has already been marked delivered), otherwise the rejection reason.</summary>
        DeliveryRejectionReason? TryDeliver(HouseDeliveryPoint point);
    }
}
