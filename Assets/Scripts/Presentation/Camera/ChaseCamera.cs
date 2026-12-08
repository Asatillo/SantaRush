using System.Collections.Generic;
using UnityEngine;

namespace SantaRush.Presentation
{
    /// <summary>
    /// Third-person chase camera for the flying sleigh. Purely presentational:
    /// reads the target's transform, never writes to it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChaseCamera : MonoBehaviour
    {
        [Header("Targets")]
        [Tooltip("Transform the camera follows (sleigh root).")]
        public Transform target;
        [Tooltip("Optional transform to aim at. Falls back to target.")]
        public Transform lookTarget;

        [Header("Framing")]
        [Tooltip("Distance behind the target along the heading (m).")]
        [Min(0f)] public float distance = 14f;
        [Tooltip("Height above the target (m).")]
        public float height = 6f;
        [Tooltip("Distance ahead of the look target along the flight direction (m).")]
        public float lookAhead = 6f;
        [Tooltip("Vertical offset of the look point above the look target (m).")]
        public float lookHeight = 1f;
        [Tooltip("How much flight pitch tilts the camera offset (0 = pure yaw, 1 = full pitch).")]
        [Range(0f, 1f)] public float pitchInfluence = 0.15f;

        [Header("Heading")]
        [Tooltip("Speed (m/s) above which heading is taken from velocity instead of target.forward.")]
        [Min(0f)] public float velocityHeadingThreshold = 1f;
        [Tooltip("Sharpness of the velocity smoothing filter (higher = more responsive).")]
        [Min(0f)] public float velocitySharpness = 6f;
        [Tooltip("A per-frame target jump larger than this (m) snaps the camera instead of smoothing.")]
        [Min(0f)] public float teleportDistance = 50f;

        [Header("Smoothing")]
        [Tooltip("SmoothDamp time for camera position (s).")]
        [Min(0f)] public float positionSmoothTime = 0.15f;
        [Tooltip("Exponential sharpness for camera rotation (higher = snappier).")]
        [Min(0f)] public float rotationSharpness = 10f;

        [Header("Field of View")]
        [Tooltip("Field of view when not boosting (deg).")]
        [Range(1f, 179f)] public float baseFov = 60f;
        [Tooltip("Field of view at full boost (deg).")]
        [Range(1f, 179f)] public float boostFov = 72f;
        [Tooltip("Exponential sharpness for the boost FOV blend.")]
        [Min(0f)] public float fovSharpness = 4f;

        [Header("Collision")]
        [Tooltip("Layers the camera is kept out of. Triggers are always ignored.")]
        public LayerMask collisionMask = ~0;
        [Tooltip("Radius of the anti-clipping sphere cast (m).")]
        [Min(0f)] public float collisionRadius = 0.4f;
        [Tooltip("Extra distance kept from hit surfaces (m).")]
        [Min(0f)] public float collisionPadding = 0.2f;
        [Tooltip("Minimum height of the camera above the ground (m).")]
        [Min(0f)] public float minHeightAboveGround = 2f;
        [Tooltip("How far above the camera the ground probe starts (m).")]
        [Min(0f)] public float groundProbeUp = 50f;
        [Tooltip("How far below the camera the ground probe reaches (m).")]
        [Min(0f)] public float groundProbeDown = 100f;

        const int MaxHits = 16;
        static readonly RaycastHit[] s_Hits = new RaycastHit[MaxHits];
        static readonly HitDistanceComparer s_Comparer = new HitDistanceComparer();

        Camera _cam;
        Vector3 _lastTargetPos;
        Vector3 _smoothedVelocity;
        Vector3 _dampVelocity;
        Vector3 _smoothedPos;
        float _boostTarget;
        float _boostCurrent;
        bool _hasState;

        /// <summary>Boost amount 0..1 that drives the FOV kick.</summary>
        public float Boost01
        {
            get => _boostTarget;
            set => _boostTarget = Mathf.Clamp01(value);
        }

        /// <summary>Convenience toggle for the FOV kick.</summary>
        public void SetBoost(bool boosting) => _boostTarget = boosting ? 1f : 0f;

        void Awake() => _cam = GetComponent<Camera>();

        void OnEnable() => SnapToTarget();

        void Start() => SnapToTarget();

        /// <summary>Instantly places the camera at its desired pose (e.g. on restart).</summary>
        public void SnapToTarget()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (target == null) { _hasState = false; return; }

            _lastTargetPos = target.position;
            _smoothedVelocity = Vector3.zero;
            _dampVelocity = Vector3.zero;
            _boostCurrent = _boostTarget;

            ComputeDesired(out Vector3 desiredPos, out Vector3 lookPoint);
            _smoothedPos = desiredPos;
            Vector3 finalPos = ResolveCollisions(lookPoint, desiredPos);
            transform.SetPositionAndRotation(finalPos, LookRotationSafe(lookPoint - finalPos, transform.rotation));
            ApplyFov();
            _hasState = true;
        }

        void LateUpdate()
        {
            if (target == null) { _hasState = false; return; }
            if (!_hasState) { SnapToTarget(); return; }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 pos = target.position;
            Vector3 delta = pos - _lastTargetPos;
            _lastTargetPos = pos;
            if (teleportDistance > 0f && delta.sqrMagnitude > teleportDistance * teleportDistance)
            {
                SnapToTarget();
                return;
            }

            _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, delta / dt, Decay(velocitySharpness, dt));

            ComputeDesired(out Vector3 desiredPos, out Vector3 lookPoint);
            _smoothedPos = Vector3.SmoothDamp(_smoothedPos, desiredPos, ref _dampVelocity, positionSmoothTime, Mathf.Infinity, dt);
            Vector3 finalPos = ResolveCollisions(lookPoint, _smoothedPos);

            Quaternion desiredRot = LookRotationSafe(lookPoint - finalPos, transform.rotation);
            transform.SetPositionAndRotation(finalPos,
                Quaternion.Slerp(transform.rotation, desiredRot, Decay(rotationSharpness, dt)));

            _boostCurrent = Mathf.Lerp(_boostCurrent, _boostTarget, Decay(fovSharpness, dt));
            ApplyFov();
        }

        void ComputeDesired(out Vector3 desiredPos, out Vector3 lookPoint)
        {
            Vector3 dir = _smoothedVelocity.sqrMagnitude > velocityHeadingThreshold * velocityHeadingThreshold
                ? _smoothedVelocity.normalized
                : target.forward;

            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            flat.Normalize();

            // Blend toward the true flight direction by pitchInfluence; keep away from vertical.
            Vector3 heading = Vector3.Slerp(flat, dir, pitchInfluence);
            if (heading.sqrMagnitude < 1e-6f || Mathf.Abs(Vector3.Dot(heading.normalized, Vector3.up)) > 0.98f)
                heading = flat;
            heading.Normalize();

            Quaternion frame = Quaternion.LookRotation(heading, Vector3.up);
            desiredPos = target.position + frame * new Vector3(0f, height, -distance);

            Transform look = lookTarget != null ? lookTarget : target;
            lookPoint = look.position + heading * lookAhead + Vector3.up * lookHeight;
        }

        Vector3 ResolveCollisions(Vector3 origin, Vector3 desired)
        {
            Vector3 result = desired;
            Transform root = target.root;

            Vector3 toCam = desired - origin;
            float dist = toCam.magnitude;
            if (dist > 1e-4f)
            {
                Vector3 dir = toCam / dist;
                int count = Physics.SphereCastNonAlloc(origin, collisionRadius, dir, s_Hits, dist,
                    collisionMask, QueryTriggerInteraction.Ignore);
                if (count > 0)
                {
                    System.Array.Sort(s_Hits, 0, count, s_Comparer);
                    for (int i = 0; i < count; i++)
                    {
                        RaycastHit hit = s_Hits[i];
                        if (hit.distance <= 0f || IsTargetPart(hit, root)) continue; // skip start-overlaps & self
                        result = origin + dir * Mathf.Max(0f, hit.distance - collisionPadding);
                        break;
                    }
                }
            }

            // Minimum height above ground.
            Vector3 probeStart = result + Vector3.up * groundProbeUp;
            int gCount = Physics.RaycastNonAlloc(probeStart, Vector3.down, s_Hits, groundProbeUp + groundProbeDown,
                collisionMask, QueryTriggerInteraction.Ignore);
            if (gCount > 0)
            {
                System.Array.Sort(s_Hits, 0, gCount, s_Comparer);
                for (int i = 0; i < gCount; i++)
                {
                    RaycastHit hit = s_Hits[i];
                    if (IsTargetPart(hit, root)) continue;
                    // Only respect surfaces at or below the camera (ignore roofs/overhangs above it).
                    if (hit.point.y > result.y + collisionRadius) continue;
                    result.y = Mathf.Max(result.y, hit.point.y + minHeightAboveGround);
                    break;
                }
            }

            return result;
        }

        static bool IsTargetPart(in RaycastHit hit, Transform root)
        {
            Transform t = hit.collider != null ? hit.collider.transform : hit.transform;
            return t != null && t.IsChildOf(root);
        }

        void ApplyFov()
        {
            if (_cam != null) _cam.fieldOfView = Mathf.Lerp(baseFov, boostFov, _boostCurrent);
        }

        static float Decay(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);

        static Quaternion LookRotationSafe(Vector3 forward, Quaternion fallback)
        {
            return forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward, Vector3.up) : fallback;
        }

        sealed class HitDistanceComparer : IComparer<RaycastHit>
        {
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
