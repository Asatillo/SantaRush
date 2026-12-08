using UnityEngine;

namespace SantaRush.Presentation.Atmosphere
{
    /// <summary>
    /// Keeps a world-space snow ParticleSystem centred above a target (usually the camera).
    /// Only X/Z follow the target; the emitter height is fixed so flakes never "swim" with
    /// the camera. The particle simulation space is forced to World.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SnowFollower : MonoBehaviour
    {
        [Tooltip("Snow particle system to move. Falls back to the ParticleSystem on this GameObject.")]
        public ParticleSystem snow;
        [Tooltip("Transform to follow on X/Z (camera). Falls back to Camera.main.")]
        public Transform target;
        [Tooltip("World Y of the emitter centre when not relative to the target (m).")]
        public float height = 20f;
        [Tooltip("If true the emitter Y is target.y + height instead of a fixed world height.")]
        public bool heightRelativeToTarget;
        [Tooltip("Extra horizontal offset applied after following (m).")]
        public Vector2 horizontalOffset = Vector2.zero;

        void Awake()
        {
            if (snow == null) snow = GetComponent<ParticleSystem>();
            if (snow != null)
            {
                var main = snow.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
            }
        }

        void OnEnable() => Follow();

        void LateUpdate() => Follow();

        /// <summary>Moves the emitter to its target position immediately.</summary>
        public void Follow()
        {
            Transform t = target;
            if (t == null)
            {
                Camera cam = Camera.main;
                if (cam == null) return;
                t = cam.transform;
            }

            Vector3 p = t.position;
            float y = heightRelativeToTarget ? p.y + height : height;
            Transform self = snow != null ? snow.transform : transform;
            self.position = new Vector3(p.x + horizontalOffset.x, y, p.z + horizontalOffset.y);
        }
    }
}
