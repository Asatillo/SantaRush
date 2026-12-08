using System;
using SantaRush.Core;
using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Gameplay
{
    /// <summary>Owned by A1. Arcade sleigh flight on a gravity-free Rigidbody. See INTEGRATION_CONTRACT.md §3.</summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class PlayerController : MonoBehaviour, IPlayerFlight, IGiftCarrier
    {
        [SerializeField] private FlightSettings flightSettings = new FlightSettings();

        public FlightSettings Settings => flightSettings;

        public Transform Transform => transform;
        public Vector3 Velocity { get; }
        public float Speed { get; }
        public float NormalizedSpeed { get; }
        public float Altitude { get; }
        public float BankAngle { get; }
        public bool ControlsEnabled { get; }
        public BoostState Boost { get; }
        public event Action<BoostState> BoostStateChanged;

        /// <summary>Spawn pose captured in Awake.</summary>
        public Pose SpawnPose { get; }

        /// <summary>When false, input is ignored and the sleigh glides to a hover.</summary>
        public void SetControlsEnabled(bool enabled) { throw new NotImplementedException(); }

        /// <summary>Teleport to SpawnPose, zero velocity, refill boost.</summary>
        public void ResetToSpawn() { throw new NotImplementedException(); }
    }
}
