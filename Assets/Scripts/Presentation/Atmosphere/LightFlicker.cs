using UnityEngine;

namespace SantaRush.Presentation.Atmosphere
{
    /// <summary>
    /// Subtle warm flicker for street lamps, lanterns and window lights. Intensity follows
    /// per-instance Perlin noise; optionally tints the light and drives the emission of
    /// window/lamp renderers through a MaterialPropertyBlock.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LightFlicker : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Light")]
        [Tooltip("Light to flicker. Falls back to the Light on this GameObject.")]
        public Light targetLight;
        [Tooltip("Base intensity. 0 or less = use the light's intensity at Awake.")]
        public float baseIntensity;
        [Tooltip("Slow flicker depth as a fraction of the base intensity.")]
        [Range(0f, 1f)] public float flickerAmount = 0.12f;
        [Tooltip("Slow flicker speed (noise units per second).")]
        [Min(0f)] public float flickerSpeed = 2.5f;
        [Tooltip("Fast jitter depth as a fraction of the base intensity.")]
        [Range(0f, 1f)] public float jitterAmount = 0.04f;
        [Tooltip("Fast jitter speed (noise units per second).")]
        [Min(0f)] public float jitterSpeed = 14f;

        [Header("Colour")]
        [Tooltip("If true the light colour blends between dimColor and brightColor with the flicker.")]
        public bool tintLight = true;
        [Tooltip("Colour at the dimmest point of the flicker.")]
        public Color dimColor = new Color(1f, 0.55f, 0.25f);
        [Tooltip("Colour at the brightest point of the flicker.")]
        public Color brightColor = new Color(1f, 0.78f, 0.45f);

        [Header("Emissive renderers (optional)")]
        [Tooltip("Window/lamp renderers whose _EmissionColor follows the flicker.")]
        public Renderer[] emissiveRenderers;
        [Tooltip("Emission colour at full brightness (multiplied by emissionIntensity).")]
        public Color emissionColor = new Color(1f, 0.7f, 0.35f);
        [Tooltip("HDR multiplier applied to emissionColor.")]
        [Min(0f)] public float emissionIntensity = 2f;

        [Header("Randomness")]
        [Tooltip("Noise seed. 0 = random per instance.")]
        public int seed;

        MaterialPropertyBlock _mpb;
        float _seedX;
        float _seedY;
        float _base;

        void Awake()
        {
            if (targetLight == null) targetLight = GetComponent<Light>();
            _base = baseIntensity > 0f ? baseIntensity : (targetLight != null ? targetLight.intensity : 1f);
            var rng = seed != 0 ? new System.Random(seed) : new System.Random(GetInstanceID() ^ System.Environment.TickCount);
            _seedX = (float)rng.NextDouble() * 1000f;
            _seedY = (float)rng.NextDouble() * 1000f;
        }

        void Update()
        {
            float t = Time.time;
            float slow = Mathf.PerlinNoise(_seedX, t * flickerSpeed) * 2f - 1f;
            float fast = Mathf.PerlinNoise(_seedY, t * jitterSpeed) * 2f - 1f;
            float factor = Mathf.Max(0f, 1f + slow * flickerAmount + fast * jitterAmount);
            float range = flickerAmount + jitterAmount;
            float blend = range > 1e-4f ? Mathf.Clamp01((factor - (1f - range)) / (2f * range)) : 1f;

            if (targetLight != null)
            {
                targetLight.intensity = _base * factor;
                if (tintLight) targetLight.color = Color.Lerp(dimColor, brightColor, blend);
            }

            if (emissiveRenderers == null || emissiveRenderers.Length == 0) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Color e = emissionColor * (emissionIntensity * factor);
            e.a = 1f;
            for (int i = 0; i < emissiveRenderers.Length; i++)
            {
                Renderer r = emissiveRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, e);
                r.SetPropertyBlock(_mpb);
            }
        }

        void OnDisable()
        {
            if (targetLight != null) targetLight.intensity = _base;
        }
    }
}
