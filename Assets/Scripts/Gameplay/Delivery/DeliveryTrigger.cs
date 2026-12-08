using UnityEngine;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A2. Lives on the DeliveryZone trigger child; forwards trigger callbacks to the parent house.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class DeliveryTrigger : MonoBehaviour
    {
        public HouseDeliveryPoint House { get; private set; }
    }
}
