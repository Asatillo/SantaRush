using SantaRush.Interfaces;
using UnityEngine;

namespace SantaRush.Presentation.Player
{
    /// <summary>
    /// Procedural sleigh animation for the PlayerVisual child (never the gameplay root).
    /// Reads <see cref="SantaRushServices.Player"/> for bank, vertical velocity, speed and boost;
    /// without a registered player it plays a lively idle loop (main menu).
    ///
    /// Bank: IPlayerFlight.BankAngle is the desired visual roll. Because the gameplay root's
    /// rotation is code-driven and may or may not already roll, <see cref="compensateParentRoll"/>
    /// subtracts whatever roll the parent already has, so the visual never double-banks.
    /// Disable <see cref="applyBank"/> entirely if gameplay owns the roll.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SleighVisualAnimator : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("Child transform that tilts/hovers (the sleigh visual). Defaults to this transform. Must not be the player root.")]
        public Transform visualRoot;
        [Tooltip("Reindeer transforms (gallop bob + hop).")]
        public Transform[] reindeer;
        [Tooltip("Santa transform (sway).")]
        public Transform santa;

        [Header("Bank & Pitch")]
        [Tooltip("Apply IPlayerFlight.BankAngle as roll on visualRoot.")]
        public bool applyBank = true;
        [Tooltip("Subtract the roll the parent (gameplay root) already has, to avoid double banking.")]
        public bool compensateParentRoll = true;
        [Tooltip("Multiplier on BankAngle.")]
        [Range(0f, 2f)] public float bankMultiplier = 1f;
        [Tooltip("Maximum visual roll (deg).")]
        [Range(0f, 80f)] public float maxBank = 45f;
        [Tooltip("Pitch the sleigh by vertical velocity (nose up when climbing).")]
        public bool applyPitch = true;
        [Tooltip("Pitch degrees per m/s of vertical velocity.")]
        [Min(0f)] public float pitchPerVerticalSpeed = 1.5f;
        [Tooltip("Maximum pitch (deg).")]
        [Range(0f, 45f)] public float maxPitch = 12f;
        [Tooltip("Exponential smoothing sharpness for roll/pitch (higher = snappier).")]
        [Min(0f)] public float rotationSharpness = 6f;

        [Header("Hover")]
        [Tooltip("Vertical hover bob of visualRoot (m).")]
        [Min(0f)] public float hoverAmplitude = 0.08f;
        [Tooltip("Hover cycles per second.")]
        [Min(0f)] public float hoverFrequency = 0.5f;

        [Header("Reindeer")]
        [Tooltip("Bob height when idle/slow (m).")]
        [Min(0f)] public float reindeerIdleBob = 0.05f;
        [Tooltip("Bob height at full speed (m).")]
        [Min(0f)] public float reindeerGallopBob = 0.18f;
        [Tooltip("Bob cycles per second when idle/slow.")]
        [Min(0f)] public float reindeerIdleFrequency = 0.8f;
        [Tooltip("Gallop cycles per second at full speed.")]
        [Min(0f)] public float reindeerGallopFrequency = 2.6f;
        [Tooltip("Phase offset between consecutive reindeer (radians).")]
        public float reindeerPhaseStep = 0.9f;
        [Tooltip("Hop pitch amplitude at full speed (deg).")]
        [Range(0f, 30f)] public float reindeerHopAngle = 8f;

        [Header("Santa")]
        [Tooltip("Idle side-to-side sway (deg).")]
        [Range(0f, 20f)] public float santaSwayAngle = 3f;
        [Tooltip("Sway cycles per second.")]
        [Min(0f)] public float santaSwayFrequency = 0.6f;
        [Tooltip("Extra lean into turns as a fraction of the bank angle.")]
        [Range(0f, 1f)] public float santaBankLean = 0.15f;
        [Tooltip("Vertical bounce at full speed (m).")]
        [Min(0f)] public float santaBounce = 0.03f;

        [Header("Trails")]
        [Tooltip("Magic-dust trail, always emitting; rate scales with speed.")]
        public ParticleSystem sparkleTrail;
        [Tooltip("Sparkle emission rate at rest (particles/s).")]
        [Min(0f)] public float sparkleIdleRate = 6f;
        [Tooltip("Sparkle emission rate at full speed (particles/s).")]
        [Min(0f)] public float sparkleMaxRate = 60f;
        [Tooltip("Boost streak trail; plays only while IsBoosting.")]
        public ParticleSystem boostTrail;
        [Tooltip("Optional sleigh runner trails; emitting above runnerTrailMinSpeed.")]
        public TrailRenderer[] runnerTrails;
        [Tooltip("Normalized speed above which runner trails emit.")]
        [Range(0f, 1f)] public float runnerTrailMinSpeed = 0.25f;

        [Header("Idle (no player registered)")]
        [Tooltip("Normalized speed used for the idle/menu animation.")]
        [Range(0f, 1.5f)] public float idleNormalizedSpeed = 0.4f;
        [Tooltip("Gentle idle roll amplitude (deg).")]
        [Range(0f, 20f)] public float idleBankAngle = 6f;
        [Tooltip("Idle roll cycles per second.")]
        [Min(0f)] public float idleBankFrequency = 0.15f;
        [Tooltip("Exponential smoothing sharpness for speed changes.")]
        [Min(0f)] public float speedSharpness = 3f;

        IPlayerFlight _player;
        IBoostSource _boost;
        bool _boosting;

        Vector3 _rootRestPos;
        Quaternion _rootRestRot;
        Vector3[] _reindeerRestPos;
        Quaternion[] _reindeerRestRot;
        Vector3 _santaRestPos;
        Quaternion _santaRestRot;
        bool _hasRest;

        float _roll;
        float _pitch;
        float _speed01;
        float _gallopPhase;

        /// <summary>True while a player is registered and alive.</summary>
        public bool HasPlayer => IsAlive(_player);

        void Awake()
        {
            if (visualRoot == null) visualRoot = transform;
            CaptureRestPose();
        }

        void OnEnable()
        {
            if (SantaRushServices.Player != null) Bind(SantaRushServices.Player);
            SantaRushServices.PlayerRegistered += Bind;
            _speed01 = HasPlayer ? Mathf.Max(0f, _player.NormalizedSpeed) : idleNormalizedSpeed;
        }

        void OnDisable()
        {
            SantaRushServices.PlayerRegistered -= Bind;
            Unbind();
            ResetPose();
        }

        void Bind(IPlayerFlight player)
        {
            Unbind();
            _player = player;
            if (_player == null) return;
            _boost = _player as IBoostSource;
            if (_boost != null)
            {
                _boost.BoostStateChanged += OnBoostStateChanged;
                _boosting = _boost.Boost.IsBoosting;
            }
        }

        void Unbind()
        {
            if (_boost != null) _boost.BoostStateChanged -= OnBoostStateChanged;
            _boost = null;
            _player = null;
            _boosting = false;
        }

        void OnBoostStateChanged(BoostState state) => _boosting = state.IsBoosting;

        /// <summary>Records the current local poses as the rest pose (call after re-rigging at runtime).</summary>
        public void CaptureRestPose()
        {
            if (visualRoot != null)
            {
                _rootRestPos = visualRoot.localPosition;
                _rootRestRot = visualRoot.localRotation;
            }
            int n = reindeer != null ? reindeer.Length : 0;
            _reindeerRestPos = new Vector3[n];
            _reindeerRestRot = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                if (reindeer[i] == null) continue;
                _reindeerRestPos[i] = reindeer[i].localPosition;
                _reindeerRestRot[i] = reindeer[i].localRotation;
            }
            if (santa != null)
            {
                _santaRestPos = santa.localPosition;
                _santaRestRot = santa.localRotation;
            }
            _hasRest = true;
        }

        /// <summary>Restores all animated transforms to their rest pose.</summary>
        public void ResetPose()
        {
            if (!_hasRest) return;
            if (visualRoot != null && !IsPlayerRoot(visualRoot)) visualRoot.SetLocalPositionAndRotation(_rootRestPos, _rootRestRot);
            if (reindeer != null)
            {
                for (int i = 0; i < reindeer.Length && i < _reindeerRestPos.Length; i++)
                    if (reindeer[i] != null) reindeer[i].SetLocalPositionAndRotation(_reindeerRestPos[i], _reindeerRestRot[i]);
            }
            if (santa != null) santa.SetLocalPositionAndRotation(_santaRestPos, _santaRestRot);
            _roll = 0f;
            _pitch = 0f;
        }

        void LateUpdate()
        {
            // Pick up re-registrations / destroyed players (there is no PlayerUnregistered event).
            IPlayerFlight current = SantaRushServices.Player;
            if (!ReferenceEquals(current, _player)) Bind(current);

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (reindeer != null && (_reindeerRestPos == null || _reindeerRestPos.Length != reindeer.Length)) CaptureRestPose();

            float t = Time.time;
            bool live = IsAlive(_player);
            float targetSpeed, targetRoll, targetPitch;
            if (live)
            {
                targetSpeed = Mathf.Max(0f, _player.NormalizedSpeed);
                targetRoll = applyBank ? Mathf.Clamp(_player.BankAngle * bankMultiplier, -maxBank, maxBank) : 0f;
                targetPitch = applyPitch ? Mathf.Clamp(_player.Velocity.y * pitchPerVerticalSpeed, -maxPitch, maxPitch) : 0f;
            }
            else
            {
                targetSpeed = idleNormalizedSpeed;
                targetRoll = applyBank ? Mathf.Sin(t * idleBankFrequency * Mathf.PI * 2f) * idleBankAngle : 0f;
                targetPitch = applyPitch ? Mathf.Sin(t * idleBankFrequency * 1.3f * Mathf.PI * 2f) * maxPitch * 0.2f : 0f;
            }

            _speed01 = Mathf.Lerp(_speed01, targetSpeed, Decay(speedSharpness, dt));
            _roll = Mathf.Lerp(_roll, targetRoll, Decay(rotationSharpness, dt));
            _pitch = Mathf.Lerp(_pitch, targetPitch, Decay(rotationSharpness, dt));
            float s = Mathf.Clamp01(_speed01);

            AnimateRoot(t);
            AnimateReindeer(s, dt);
            AnimateSanta(t, s);
            UpdateTrails(s, live);
        }

        void AnimateRoot(float t)
        {
            if (visualRoot == null || IsPlayerRoot(visualRoot)) return; // never move the gameplay root

            float roll = _roll;
            if (applyBank && compensateParentRoll && visualRoot.parent != null)
                roll -= ParentRoll(visualRoot.parent);

            float hover = Mathf.Sin(t * hoverFrequency * Mathf.PI * 2f) * hoverAmplitude;
            // Positive BankAngle = bank right = right side down = negative Z rotation. Nose up = negative X.
            visualRoot.SetLocalPositionAndRotation(
                _rootRestPos + Vector3.up * hover,
                _rootRestRot * Quaternion.Euler(-_pitch, 0f, -roll));
        }

        void AnimateReindeer(float s, float dt)
        {
            float freq = Mathf.Lerp(reindeerIdleFrequency, reindeerGallopFrequency, s);
            _gallopPhase = Mathf.Repeat(_gallopPhase + freq * Mathf.PI * 2f * dt, Mathf.PI * 2f);
            if (reindeer == null) return;

            float bob = Mathf.Lerp(reindeerIdleBob, reindeerGallopBob, s);
            float hop = reindeerHopAngle * Mathf.Lerp(0.25f, 1f, s);
            for (int i = 0; i < reindeer.Length; i++)
            {
                Transform r = reindeer[i];
                if (r == null || IsPlayerRoot(r)) continue;
                float p = _gallopPhase + i * reindeerPhaseStep;
                // Bounding gait: lift is the positive half of the wave; pitch leads the lift.
                float lift = Mathf.Abs(Mathf.Sin(p)) * bob;
                float pitch = Mathf.Cos(p * 2f) * hop * 0.5f;
                r.SetLocalPositionAndRotation(
                    _reindeerRestPos[i] + Vector3.up * lift,
                    _reindeerRestRot[i] * Quaternion.Euler(pitch, 0f, 0f));
            }
        }

        void AnimateSanta(float t, float s)
        {
            if (santa == null || IsPlayerRoot(santa)) return;
            float sway = Mathf.Sin(t * santaSwayFrequency * Mathf.PI * 2f) * santaSwayAngle;
            float lean = -_roll * santaBankLean;
            float bounce = Mathf.Abs(Mathf.Sin(_gallopPhase)) * santaBounce * s;
            santa.SetLocalPositionAndRotation(
                _santaRestPos + Vector3.up * bounce,
                _santaRestRot * Quaternion.Euler(0f, 0f, sway + lean));
        }

        void UpdateTrails(float s, bool live)
        {
            if (sparkleTrail != null)
            {
                var emission = sparkleTrail.emission;
                emission.rateOverTime = Mathf.Lerp(sparkleIdleRate, sparkleMaxRate, s);
                if (!sparkleTrail.isPlaying) sparkleTrail.Play(true);
            }

            if (boostTrail != null)
            {
                bool boost = live && _boosting;
                if (boost && !boostTrail.isEmitting) boostTrail.Play(true);
                else if (!boost && boostTrail.isEmitting) boostTrail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (runnerTrails != null)
            {
                bool emit = s > runnerTrailMinSpeed;
                for (int i = 0; i < runnerTrails.Length; i++)
                    if (runnerTrails[i] != null && runnerTrails[i].emitting != emit) runnerTrails[i].emitting = emit;
            }
        }

        /// <summary>World roll of a transform in degrees, positive = right side down.</summary>
        static float ParentRoll(Transform parent)
        {
            float rightY = Mathf.Clamp(parent.right.y, -1f, 1f);
            return -Mathf.Asin(rightY) * Mathf.Rad2Deg;
        }

        bool IsPlayerRoot(Transform t) => IsAlive(_player) && t == _player.Transform;

        static bool IsAlive(object o) => o is UnityEngine.Object uo ? uo != null : o != null;

        static float Decay(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);
    }
}
