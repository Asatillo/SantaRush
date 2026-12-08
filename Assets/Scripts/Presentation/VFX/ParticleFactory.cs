using UnityEngine;
using UnityEngine.Rendering;

namespace SantaRush.Presentation.VFX
{
    /// <summary>
    /// Code-side presets for the game's particle systems. Used by editor prefab builders and
    /// usable at runtime. Only touches ParticleSystem modules and the ParticleSystemRenderer.
    /// Pass a null material to keep the renderer's current material.
    /// </summary>
    public static class ParticleFactory
    {
        static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        static readonly Color Red = new Color(0.95f, 0.15f, 0.12f);
        static readonly Color Green = new Color(0.15f, 0.85f, 0.3f);
        static readonly Color IceBlue = new Color(0.6f, 0.85f, 1f);

        /// <summary>
        /// Night snowfall: box volume of area x height x area metres centred on the emitter,
        /// world space, prewarmed, looping, slow fall (1.5-3 m/s) with noise drift.
        /// </summary>
        public static void ConfigureSnow(ParticleSystem ps, Material mat, float area = 120f, float height = 40f, int maxParticles = 1500)
        {
            if (ps == null) return;
            Prepare(ps);
            area = Mathf.Max(1f, area);
            height = Mathf.Max(1f, height);
            float lifetime = height / 2.25f; // average fall speed

            var main = ps.main;
            main.duration = lifetime;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime * 1.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.9f), new Color(0.88f, 0.94f, 1f, 0.6f));
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(1, maxParticles);
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = main.maxParticles / lifetime * 0.95f;
            emission.rateOverDistance = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(area, height, area);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(-3f, -1.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, Color.white, 0.1f, 0.85f, 1f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.15f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var r = GetRenderer(ps, mat);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 0.1f;
        }

        /// <summary>
        /// One-shot ~40 particle burst of gold/red/green/white confetti-stars over ~1 s with gravity.
        /// Not looping, no play on awake (pooled and played by DeliveryEffects).
        /// </summary>
        public static void ConfigureDeliveryBurst(ParticleSystem ps, Material mat)
        {
            if (ps == null) return;
            Prepare(ps);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.prewarm = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = RandomPalette(Red, Green, Gold, Color.white);
            main.gravityModifier = 0.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)28, (short)32),
                new ParticleSystem.Burst(0.1f, (short)8, (short)12),
            });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // dome opens upward
            shape.scale = Vector3.one;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-Mathf.PI * 2f, Mathf.PI * 2f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, Color.white, 0f, 0.7f, 1f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1f;
            noise.frequency = 1.5f;
            noise.scrollSpeed = 0.5f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            GetRenderer(ps, mat).renderMode = ParticleSystemRenderMode.Billboard;
        }

        /// <summary>
        /// Looping gold/white magic dust left behind the sleigh (world space, gentle fall).
        /// SleighVisualAnimator drives emission.rateOverTime by speed.
        /// </summary>
        public static void ConfigureSparkleTrail(ParticleSystem ps, Material mat)
        {
            if (ps == null) return;
            Prepare(ps);

            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.prewarm = false;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = RandomPalette(Gold, Color.white, new Color(1f, 0.9f, 0.55f));
            main.gravityModifier = 0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 30f;
            emission.rateOverDistance = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;
            shape.scale = Vector3.one;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, Gold, 0.05f, 0.6f, 1f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 1f;
            noise.scrollSpeed = 0.4f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            GetRenderer(ps, mat).renderMode = ParticleSystemRenderMode.Billboard;
        }

        /// <summary>
        /// Looping stretched icy-blue/gold streaks emitted backwards (-Z of the emitter) while boosting.
        /// No play on awake; SleighVisualAnimator plays/stops it.
        /// </summary>
        public static void ConfigureBoostTrail(ParticleSystem ps, Material mat)
        {
            if (ps == null) return;
            Prepare(ps);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.prewarm = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = RandomPalette(IceBlue, Color.white, Gold);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 500;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 120f;
            emission.rateOverDistance = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(0f, 180f, 0f); // emit backwards
            shape.scale = Vector3.one;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, IceBlue, 0f, 0.4f, 1f));

            var r = GetRenderer(ps, mat);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 2f;
            r.velocityScale = 0.15f;
            r.cameraVelocityScale = 0f;
        }

        /// <summary>
        /// Soft grey looping chimney smoke: slow rise, growth, wind drift, prewarmed.
        /// Orient the emitter so +Z points up (rotation X = -90), or leave as is: the cone is pre-rotated.
        /// </summary>
        public static void ConfigureChimneySmoke(ParticleSystem ps, Material mat)
        {
            if (ps == null) return;
            Prepare(ps);

            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.75f, 0.8f, 0.5f), new Color(0.55f, 0.55f, 0.6f, 0.35f));
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 6f;
            emission.rateOverDistance = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // cone axis +Z -> world up
            shape.scale = Vector3.one;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(2.5f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, Color.white, 0.15f, 0.5f, 1f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.5f;
            noise.scrollSpeed = 0.2f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            GetRenderer(ps, mat).renderMode = ParticleSystemRenderMode.Billboard;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Stops and clears so duration/prewarm can be changed safely.</summary>
        static void Prepare(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        static ParticleSystemRenderer GetRenderer(ParticleSystem ps, Material mat)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.alignment = ParticleSystemRenderSpace.View;
            return r;
        }

        /// <summary>Alpha 0 -> 1 at fadeIn -> 1 at fadeOutStart -> 0 at end; colour blends from c0 to c1.</summary>
        static Gradient Fade(Color c0, Color c1, float fadeIn, float fadeOutStart, float peakAlpha)
        {
            var g = new Gradient();
            var alphas = fadeIn > 0f
                ? new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(peakAlpha, fadeIn),
                    new GradientAlphaKey(peakAlpha, fadeOutStart),
                    new GradientAlphaKey(0f, 1f),
                }
                : new[]
                {
                    new GradientAlphaKey(peakAlpha, 0f),
                    new GradientAlphaKey(peakAlpha, fadeOutStart),
                    new GradientAlphaKey(0f, 1f),
                };
            g.SetKeys(new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 1f) }, alphas);
            return g;
        }

        /// <summary>Start colour picked randomly from a discrete palette (fixed-mode gradient, max 8 colours).</summary>
        static ParticleSystem.MinMaxGradient RandomPalette(params Color[] colors)
        {
            int n = Mathf.Clamp(colors.Length, 1, 8);
            var keys = new GradientColorKey[n];
            for (int i = 0; i < n; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / n);
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }
    }
}
