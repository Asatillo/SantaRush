using System;
using UnityEngine;

namespace SantaRush.Core
{
    /// <summary>Owned by A1. Tunables for the arcade flight model (fields chosen by A1, all serialized, with sensible defaults).</summary>
    [Serializable]
    public sealed class FlightSettings
    {
        [Min(0f), Tooltip("Maximum forward speed in metres per second.")]
        public float maxSpeed = 20f;

        [Min(0f), Tooltip("Maximum reverse speed in metres per second.")]
        public float reverseMaxSpeed = 8f;

        [Min(0f), Tooltip("Acceleration while increasing speed in metres per second squared.")]
        public float acceleration = 14f;

        [Min(0f), Tooltip("Deceleration with no input in metres per second squared.")]
        public float deceleration = 10f;

        [Min(0f), Tooltip("Deceleration when input opposes current motion in metres per second squared.")]
        public float brakeDeceleration = 24f;

        [Min(0f), Tooltip("Yaw turn rate in degrees per second.")]
        public float turnRate = 90f;

        [Min(0f), Tooltip("Maximum visual bank angle in degrees.")]
        public float maxBankAngle = 30f;

        [Min(0f), Tooltip("Exponential bank response rate in inverse seconds.")]
        public float bankResponsiveness = 6f;

        [Min(0f), Tooltip("Vertical target speed in metres per second.")]
        public float verticalSpeed = 9f;

        [Min(0f), Tooltip("Vertical acceleration in metres per second squared.")]
        public float verticalAcceleration = 18f;

        [Min(0f), Tooltip("Minimum world altitude in metres.")]
        public float minAltitude = 6f;

        [Min(0f), Tooltip("Maximum world altitude in metres.")]
        public float maxAltitude = 60f;

        [Min(1f), Tooltip("Forward speed multiplier while boosting.")]
        public float boostSpeedMultiplier = 1.75f;

        [Min(0f), Tooltip("Forward acceleration while boosting in metres per second squared.")]
        public float boostAcceleration = 30f;

        [Min(0.01f), Tooltip("Seconds of continuous use to drain a full boost charge.")]
        public float boostDuration = 2.5f;

        [Min(0.01f), Tooltip("Seconds to recharge an empty boost charge to full.")]
        public float boostRechargeTime = 4f;

        [Min(0f), Tooltip("Seconds after boost ends before recharging begins.")]
        public float boostCooldown = 1.5f;
    }
}
