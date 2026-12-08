using System;
using System.Collections.Generic;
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
        private readonly Dictionary<IGiftCarrier, HashSet<Collider>> occupants = new Dictionary<IGiftCarrier, HashSet<Collider>>();
        private readonly Dictionary<Collider, IGiftCarrier> carrierByCollider = new Dictionary<Collider, IGiftCarrier>();
        private bool warnedMissingReceiver;

        public string HouseId => houseId;
        public bool IsDelivered { get; private set; }
        public Vector3 DeliveryPosition => deliveryPoint != null ? deliveryPoint.position : transform.position;
        public BoxCollider DeliveryTrigger => deliveryTrigger;

        public event Action<IDeliveryPoint> DeliveredStateChanged;

        /// <summary>Receiver used for attempts; defaults to SantaRushServices.Game as IDeliveryReceiver. Tests may override.</summary>
        public IDeliveryReceiver Receiver { get; set; }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            SantaRushServices.RegisterDeliveryPoint(this);
        }

        private void OnDisable()
        {
            SantaRushServices.UnregisterDeliveryPoint(this);
        }

        /// <summary>Called by the receiver when a delivery is accepted.</summary>
        public void MarkDelivered()
        {
            if (IsDelivered)
                return;

            IsDelivered = true;
            DeliveredStateChanged?.Invoke(this);
        }

        /// <summary>Called on round reset.</summary>
        public void ResetDelivery()
        {
            occupants.Clear();
            carrierByCollider.Clear();
            if (!IsDelivered)
                return;

            IsDelivered = false;
            DeliveredStateChanged?.Invoke(this);
        }

        /// <summary>Editor/test setup helper.</summary>
        public void Configure(string id, BoxCollider trigger, Transform point)
        {
            houseId = id;
            deliveryTrigger = trigger;
            deliveryPoint = point;
            ResolveReferences();
        }

        /// <summary>Called by DeliveryTrigger (or tests) when a collider enters/exits the zone.</summary>
        public void HandleZoneEnter(Collider other)
        {
            if (other == null)
                return;

            var carrier = FindCarrier(other);
            if (carrier == null)
                return;

            if (!occupants.TryGetValue(carrier, out var colliders))
            {
                colliders = new HashSet<Collider>();
                occupants.Add(carrier, colliders);
            }

            if (!colliders.Add(other))
                return;

            carrierByCollider[other] = carrier;
            if (colliders.Count > 1)
                return;

            var receiver = Receiver;
            if (receiver == null)
                receiver = SantaRushServices.Game as IDeliveryReceiver;
            if (receiver == null)
            {
                if (!warnedMissingReceiver)
                {
                    Debug.LogWarning($"No delivery receiver is registered for house '{houseId}'.", this);
                    warnedMissingReceiver = true;
                }
                return;
            }

            receiver.TryDeliver(this);
        }

        public void HandleZoneExit(Collider other)
        {
            if (other == null)
                return;

            if (!carrierByCollider.TryGetValue(other, out var carrier))
                carrier = FindCarrier(other);
            carrierByCollider.Remove(other);
            if (carrier == null || !occupants.TryGetValue(carrier, out var colliders))
                return;

            colliders.Remove(other);
            if (colliders.Count == 0)
                occupants.Remove(carrier);
        }

        private void ResolveReferences()
        {
            if (deliveryTrigger == null)
            {
                var zone = transform.Find("DeliveryZone");
                if (zone != null)
                {
                    deliveryTrigger = zone.GetComponent<BoxCollider>();
                    if (deliveryTrigger == null)
                        deliveryTrigger = zone.gameObject.AddComponent<BoxCollider>();
                }
            }

            if (deliveryPoint == null)
                deliveryPoint = transform.Find("DeliveryPoint");

            if (deliveryTrigger == null)
                return;

            deliveryTrigger.isTrigger = true;
            var trigger = deliveryTrigger.GetComponent<DeliveryTrigger>();
            if (trigger == null)
                trigger = deliveryTrigger.gameObject.AddComponent<DeliveryTrigger>();
            trigger.Bind(this);
        }

        private static IGiftCarrier FindCarrier(Collider other)
        {
            var attachedRigidbody = other.attachedRigidbody;
            if (attachedRigidbody != null)
                return attachedRigidbody.GetComponent<IGiftCarrier>();
            return other.GetComponentInParent<IGiftCarrier>();
        }

        private void OnDrawGizmos()
        {
            if (deliveryTrigger == null)
                return;

            var previousColor = Gizmos.color;
            var previousMatrix = Gizmos.matrix;
            Gizmos.color = IsDelivered ? Color.green : Color.yellow;
            Gizmos.matrix = deliveryTrigger.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(deliveryTrigger.center, deliveryTrigger.size);
            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }
    }
}
