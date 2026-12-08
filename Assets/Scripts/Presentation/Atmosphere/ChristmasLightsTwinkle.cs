using UnityEngine;

namespace SantaRush.Presentation.Atmosphere
{
    /// <summary>
    /// Animates string lights / tree stars by writing _EmissionColor (and optionally _BaseColor)
    /// through a MaterialPropertyBlock. Each renderer is one bulb (or bulb group) and gets its
    /// own phase and palette slot. Materials must have emission enabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChristmasLightsTwinkle : MonoBehaviour
    {
        public enum TwinkleMode
        {
            /// <summary>Each bulb fades independently; colours slowly cross-fade through the palette.</summary>
            Twinkle = 0,
            /// <summary>Colours step along the string like a marquee.</summary>
            Chase = 1,
            /// <summary>Constant brightness with a gentle pulse.</summary>
            Steady = 2,
        }

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Bulb renderers. Each renderer is animated as one bulb.")]
        public Renderer[] renderers;
        [Tooltip("Bulb colours, assigned round-robin along the renderers array.")]
        public Color[] palette =
        {
            new Color(1f, 0.12f, 0.1f),   // red
            new Color(0.15f, 1f, 0.3f),   // green
            new Color(1f, 0.75f, 0.2f),   // gold
            new Color(0.2f, 0.45f, 1f),   // blue
        };
        [Tooltip("Animation style.")]
        public TwinkleMode mode = TwinkleMode.Twinkle;
        [Tooltip("HDR emission multiplier at full brightness (drives bloom).")]
        [Min(0f)] public float emissionIntensity = 4f;
        [Tooltip("Lowest brightness a bulb fades to (0..1).")]
        [Range(0f, 1f)] public float minBrightness = 0.25f;
        [Tooltip("Twinkle/pulse speed (noise units or cycles per second).")]
        [Min(0f)] public float twinkleSpeed = 1.2f;
        [Tooltip("Twinkle: seconds before a bulb cross-fades to the next palette colour (0 = never). Chase: seconds per step.")]
        [Min(0f)] public float colorCycleInterval = 6f;
        [Tooltip("Also write _BaseColor so bulbs read as coloured glass when not blooming.")]
        public bool setBaseColor = true;
        [Tooltip("Material slot to affect. -1 = all slots of each renderer.")]
        public int materialIndex = -1;
        [Tooltip("Phase seed. 0 = random per instance.")]
        public int seed;

        MaterialPropertyBlock _mpb;
        float[] _phases;
        float[] _offsets;

        void Awake() => BuildPhases();

        /// <summary>Recomputes per-bulb phases (call after changing the renderers array at runtime).</summary>
        public void BuildPhases()
        {
            int n = renderers != null ? renderers.Length : 0;
            _phases = new float[n];
            _offsets = new float[n];
            var rng = seed != 0 ? new System.Random(seed) : new System.Random(GetInstanceID() ^ System.Environment.TickCount);
            for (int i = 0; i < n; i++)
            {
                _phases[i] = (float)rng.NextDouble() * 100f;
                _offsets[i] = (float)rng.NextDouble();
            }
        }

        void Update()
        {
            if (renderers == null || renderers.Length == 0 || palette == null || palette.Length == 0) return;
            if (_phases == null || _phases.Length != renderers.Length) BuildPhases();
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            float t = Time.time;
            int n = palette.Length;
            int chaseStep = colorCycleInterval > 0f ? Mathf.FloorToInt(t / colorCycleInterval) : 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;

                Color color;
                float brightness;
                switch (mode)
                {
                    case TwinkleMode.Chase:
                        color = palette[(i + chaseStep) % n];
                        brightness = Mathf.Lerp(minBrightness, 1f, 0.75f + 0.25f * Mathf.Sin((t * twinkleSpeed + _offsets[i]) * Mathf.PI * 2f));
                        break;
                    case TwinkleMode.Steady:
                        color = palette[i % n];
                        brightness = Mathf.Lerp(minBrightness, 1f, 0.85f + 0.15f * Mathf.Sin((t * twinkleSpeed + _offsets[i]) * Mathf.PI * 2f));
                        break;
                    default:
                        if (colorCycleInterval > 0f && n > 1)
                        {
                            float c = t / colorCycleInterval + _offsets[i];
                            int k = Mathf.FloorToInt(c);
                            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, c - k));
                            color = Color.Lerp(palette[(i + k) % n], palette[(i + k + 1) % n], blend);
                        }
                        else
                        {
                            color = palette[i % n];
                        }
                        float noise = Mathf.PerlinNoise(_phases[i], t * twinkleSpeed);
                        brightness = Mathf.Lerp(minBrightness, 1f, Mathf.SmoothStep(0f, 1f, noise));
                        break;
                }

                Color emission = color * (emissionIntensity * brightness);
                emission.a = 1f;
                Color baseColor = color * Mathf.Lerp(0.5f, 1f, brightness);
                baseColor.a = 1f;

                if (materialIndex >= 0) r.GetPropertyBlock(_mpb, materialIndex);
                else r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, emission);
                if (setBaseColor) _mpb.SetColor(BaseColorId, baseColor);
                if (materialIndex >= 0) r.SetPropertyBlock(_mpb, materialIndex);
                else r.SetPropertyBlock(_mpb);
            }
        }
    }
}
