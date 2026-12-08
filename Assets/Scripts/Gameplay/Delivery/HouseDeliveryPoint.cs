using System;
using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A2. One per house root. See INTEGRATION_CONTRACT.md §4-5.</summary>
    [DisallowMultipleComponent]
    public class HouseDeliveryPoint : MonoBehaviour, IDeliveryPoint
    {
        [SerializeField] private string houseId = "";
        [SerializeField] private BoxCollider deliveryTrigger;
        [SerializeField] private Transform deliveryPoint;

        public string HouseId => houseId;
        public bool IsDelivered { get; private set; }
        public Vector3 DeliveryPosition => deliveryPoint != null ? deliveryPoint.position : transform.position;
        public BoxCollider DeliveryTrigger => deliveryTrigger;

        public event Action<IDeliveryPoint> DeliveredStateChanged;

        /// <summary>Receiver used for attempts; defaults to SantaRushServices.Game as IDeliveryReceiver. Tests may override.</summary>
        public IDeliveryReceiver Receiver { get; set; }

        /// <summary>Called by the receiver when a delivery is accepted.</summary>
        public void MarkDelivered() { throw new NotImplementedException(); }

        /// <summary>Called on round reset.</summary>
        public void ResetDelivery() { throw new NotImplementedException(); }

        /// <summary>Editor/test setup helper.</summary>
        public void Configure(string id, BoxCollider trigger, Transform point) { throw new NotImplementedException(); }

        /// <summary>Called by DeliveryTrigger (or tests) when a collider enters/exits the zone.</summary>
        public void HandleZoneEnter(Collider other) { throw new NotImplementedException(); }
        public void HandleZoneExit(Collider other) { throw new NotImplementedException(); }
    }
}
