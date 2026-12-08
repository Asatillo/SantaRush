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
        [SerializeField] private Transform bankPivot;

        private Rigidbody body;
        private FlightInput flightInput;
        private BoostMeter boostMeter;
        private Pose spawnPose;
        private bool controlsEnabled;
        private float bankAngle;
        private BoostState lastPublishedBoostState;

        public FlightSettings Settings => flightSettings;

        public Transform Transform => transform;
        public Vector3 Velocity => body != null ? body.linearVelocity : Vector3.zero;
        public float Speed
        {
            get
            {
                if (body == null)
                    return 0f;
                var velocity = body.linearVelocity;
                return new Vector3(velocity.x, 0f, velocity.z).magnitude;
            }
        }
        public float NormalizedSpeed => flightSettings.maxSpeed > 0f ? Speed / flightSettings.maxSpeed : 0f;
        public float Altitude => transform.position.y;
        public float BankAngle => bankAngle;
        public bool ControlsEnabled => controlsEnabled;
        public BoostState Boost => boostMeter != null ? boostMeter.State : default;
        public event Action<BoostState> BoostStateChanged;

        /// <summary>Spawn pose captured in Awake.</summary>
        public Pose SpawnPose => spawnPose;

        private void Awake()
        {
            flightSettings = flightSettings ?? new FlightSettings();
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints |= RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0f;

            flightInput = GetComponent<FlightInput>();
            boostMeter = new BoostMeter(flightSettings);
            spawnPose = new Pose(transform.position, transform.rotation);
            lastPublishedBoostState = boostMeter.State;
            SantaRushServices.RegisterPlayer(this);
        }

        private void FixedUpdate()
        {
            if (body == null || Time.timeScale <= 0f)
                return;

            var deltaTime = Time.fixedDeltaTime;
            if (deltaTime <= 0f)
                return;

            var move = controlsEnabled && flightInput != null ? flightInput.Move : Vector2.zero;
            move.x = Mathf.Clamp(move.x, -1f, 1f);
            move.y = Mathf.Clamp(move.y, -1f, 1f);
            var vertical = controlsEnabled && flightInput != null ? Mathf.Clamp(flightInput.Vertical, -1f, 1f) : 0f;
            var wantBoost = controlsEnabled && flightInput != null && flightInput.BoostHeld;

            var boostBefore = boostMeter.State;
            var boostChanged = boostMeter.Tick(deltaTime, wantBoost);
            var boost = boostMeter.State;
            var cooldownFinished = boostBefore.CooldownRemaining > 0f && boost.CooldownRemaining <= 0f;
            if (boostChanged || cooldownFinished || Mathf.Abs(boost.Charge01 - lastPublishedBoostState.Charge01) >= 0.01f)
            {
                lastPublishedBoostState = boost;
                BoostStateChanged?.Invoke(boost);
            }

            var forwardSpeed = Vector3.Dot(body.linearVelocity, transform.forward);
            var targetSpeed = 0f;
            var acceleration = flightSettings.acceleration;
            if (move.y > 0f)
            {
                var boostingForward = boost.IsBoosting;
                targetSpeed = move.y * flightSettings.maxSpeed * (boostingForward ? flightSettings.boostSpeedMultiplier : 1f);
                if (boostingForward)
                    acceleration = flightSettings.boostAcceleration;
            }
            else if (move.y < 0f)
            {
                targetSpeed = move.y * flightSettings.reverseMaxSpeed;
            }
            var speed = FlightMath.ApproachSpeed(
                forwardSpeed,
                targetSpeed,
                acceleration,
                flightSettings.deceleration,
                flightSettings.brakeDeceleration,
                deltaTime);

            var yaw = body.rotation.eulerAngles.y + move.x * flightSettings.turnRate * deltaTime;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            body.MoveRotation(rotation);

            var bankTarget = move.x * flightSettings.maxBankAngle;
            var bankAlpha = 1f - Mathf.Exp(-flightSettings.bankResponsiveness * deltaTime);
            bankAngle = Mathf.Lerp(bankAngle, bankTarget, bankAlpha);
            if (bankPivot != null)
                bankPivot.localRotation = Quaternion.Euler(0f, 0f, -bankAngle);

            var verticalVelocity = Mathf.MoveTowards(
                body.linearVelocity.y,
                vertical * flightSettings.verticalSpeed,
                flightSettings.verticalAcceleration * deltaTime);
            var position = body.position;
            var predictedAltitude = position.y + verticalVelocity * deltaTime;
            var altitude = FlightMath.ClampAltitude(
                predictedAltitude,
                verticalVelocity,
                flightSettings.minAltitude,
                flightSettings.maxAltitude);
            if (altitude.Altitude != predictedAltitude)
            {
                position.y = altitude.Altitude;
                body.position = position;
            }

            body.linearVelocity = rotation * Vector3.forward * speed + Vector3.up * altitude.VerticalVelocity;
        }

        private void OnDestroy()
        {
            SantaRushServices.UnregisterPlayer(this);
        }

        /// <summary>When false, input is ignored and the sleigh glides to a hover.</summary>
        public void SetControlsEnabled(bool enabled)
        {
            controlsEnabled = enabled;
        }

        /// <summary>Teleport to SpawnPose, zero velocity, refill boost.</summary>
        public void ResetToSpawn()
        {
            transform.SetPositionAndRotation(spawnPose.position, spawnPose.rotation);
            if (body != null)
            {
                body.position = spawnPose.position;
                body.rotation = spawnPose.rotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            bankAngle = 0f;
            if (bankPivot != null)
                bankPivot.localRotation = Quaternion.identity;

            boostMeter?.Reset();
            if (boostMeter != null)
            {
                lastPublishedBoostState = boostMeter.State;
                BoostStateChanged?.Invoke(lastPublishedBoostState);
            }
        }
    }
}
