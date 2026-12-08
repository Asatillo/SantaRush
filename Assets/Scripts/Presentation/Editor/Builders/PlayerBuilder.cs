using System.Collections.Generic;
using System.IO;
using SantaRush.Gameplay;
using SantaRush.Presentation.Player;
using SantaRush.Presentation.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaRush.Presentation.Editor.Builders
{
    /// <summary>
    /// Builds Assets/Prefabs/Player/PlayerVisual.prefab from Assets/Art/Generated/PlayerVisual.fbx and
    /// places the scene "Player" gameplay root (tag Player, solid BoxCollider, PlayerVisual child).
    /// Rigidbody / PlayerController / FlightInput are added by Gameplay (see INTEGRATION_CONTRACT section 3).
    ///
    /// Prefab hierarchy:
    /// PlayerVisual                      (SleighVisualAnimator; transform stays identity)
    /// +- TiltPivot                      (SleighVisualAnimator.visualRoot: bank/pitch/hover)
    /// |  +- Sleigh                      (body + runners + sack + presents)
    /// |  |  +- RunnerTrail_L, RunnerTrail_R   (TrailRenderer)
    /// |  +- Santa                       (origin at hips on the seat)
    /// |  +- Reindeer                    (group)
    /// |  |  +- Reindeer_FL, Reindeer_FR, Reindeer_BL, Reindeer_BR   (origin at body centre)
    /// |  |  +- Harness
    /// |  +- Attach_GiftDrop
    /// |  |  +- SparkleTrail             (ParticleSystem)
    /// |  +- Attach_BoostFX
    /// |  |  +- BoostTrail               (ParticleSystem)
    /// |  +- Attach_Lantern
    /// |     +- LanternLight             (Point light)
    /// +- Attach_CameraTarget            (not tilted; MainSceneBuilder uses "PlayerVisual/Attach_CameraTarget")
    /// </summary>
    public static class PlayerBuilder
    {
        public const string FbxPath = BuildUtil.GeneratedArtDir + "/PlayerVisual.fbx";
        public const string PrefabPath = BuildUtil.PrefabsDir + "/Player/PlayerVisual.prefab";
        public const string SoftCirclePath = BuildUtil.GeneratedArtDir + "/Textures/SoftCircle.png";
        public const string ParticleSoftMaterial = "M_ParticleSoft";   // alpha blended (shared, safe for smoke etc.)
        public const string ParticleGlowMaterial = "M_ParticleGlow";   // additive (sleigh magic dust / boost / runners)

        public const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        public static readonly Vector3 SpawnPosition = new Vector3(0f, 15f, -70f);
        static readonly Vector3 FallbackColliderSize = new Vector3(1.8f, 1.8f, 3.7f);
        static readonly string[] ReindeerNames = { "Reindeer_FL", "Reindeer_FR", "Reindeer_BL", "Reindeer_BR" };

        /// <summary>Builds/overwrites the PlayerVisual prefab and returns the scene "Player" root.</summary>
        public static GameObject Build()
        {
            var prefab = BuildVisualPrefab();
            return BuildScenePlayer(prefab);
        }

        // ------------------------------------------------------------------ prefab

        public static GameObject BuildVisualPrefab()
        {
            var glow = ParticleMaterial(ParticleGlowMaterial, additive: true);
            ParticleMaterial(ParticleSoftMaterial, additive: false);

            var root = new GameObject("PlayerVisual");
            var tilt = BuildUtil.Child(root.transform, "TiltPivot").transform;

            var model = BuildUtil.LoadModel(FbxPath);
            Transform sleigh = null, santa = null, harness = null;
            Transform giftDrop = null, boostFx = null, camTarget = null, lantern = null;
            var reindeer = new List<Transform>();

            if (model != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                if (inst == null) inst = Object.Instantiate(model);
                if (PrefabUtility.IsPartOfPrefabInstance(inst))
                    PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                // Keep any importer-added root rotation/scale (axis conversion); children are re-parented with
                // worldPositionStays so their final poses are what the FBX describes.
                inst.transform.position = Vector3.zero;

                // Unity may or may not keep the FBX "PlayerVisual" empty as an extra level -> search recursively.
                sleigh = FindDeep(inst.transform, "Sleigh");
                santa = FindDeep(inst.transform, "Santa");
                harness = FindDeep(inst.transform, "Harness");
                giftDrop = FindDeep(inst.transform, "Attach_GiftDrop");
                boostFx = FindDeep(inst.transform, "Attach_BoostFX");
                camTarget = FindDeep(inst.transform, "Attach_CameraTarget");
                lantern = FindDeep(inst.transform, "Attach_Lantern");

                var group = BuildUtil.Child(tilt, "Reindeer").transform;
                Reparent(sleigh, tilt);
                Reparent(santa, tilt);
                foreach (var n in ReindeerNames)
                {
                    var r = FindDeep(inst.transform, n);
                    if (r == null) { Debug.LogWarning($"[PlayerBuild] FBX is missing '{n}'"); continue; }
                    Reparent(r, group);
                    reindeer.Add(r);
                }
                Reparent(harness, group);
                Reparent(giftDrop, tilt);
                Reparent(boostFx, tilt);
                Reparent(lantern, tilt);
                Reparent(camTarget, root.transform);   // keep the camera target out of the tilt

                if (sleigh == null) Debug.LogWarning("[PlayerBuild] FBX is missing 'Sleigh'");
                if (santa == null) Debug.LogWarning("[PlayerBuild] FBX is missing 'Santa'");
                Object.DestroyImmediate(inst);   // leftover empty FBX root
            }

            // Missing attach points fall back to sensible spots (metres, sleigh-centred, +Z forward).
            if (giftDrop == null) giftDrop = BuildUtil.Child(tilt, "Attach_GiftDrop", new Vector3(0f, -0.67f, -1.28f)).transform;
            if (boostFx == null) boostFx = BuildUtil.Child(tilt, "Attach_BoostFX", new Vector3(0f, -0.27f, -2.23f)).transform;
            if (lantern == null) lantern = BuildUtil.Child(tilt, "Attach_Lantern", new Vector3(0f, 0.44f, 1.62f)).transform;
            if (camTarget == null) camTarget = BuildUtil.Child(root.transform, "Attach_CameraTarget", new Vector3(0f, 1.49f, -0.13f)).transform;
            if (sleigh == null) sleigh = BuildUtil.Child(tilt, "Sleigh").transform;
            if (santa == null) santa = BuildUtil.Child(tilt, "Santa").transform;
            if (tilt.Find("Reindeer") == null) BuildUtil.Child(tilt, "Reindeer");

            BuildUtil.RemoveColliders(root);   // visual only

            // Effects
            var sparkle = NewParticles("SparkleTrail", giftDrop);
            ParticleFactory.ConfigureSparkleTrail(sparkle, glow);
            var boost = NewParticles("BoostTrail", boostFx);
            ParticleFactory.ConfigureBoostTrail(boost, glow);
            var runners = BuildRunnerTrails(sleigh, glow);
            BuildLanternLight(lantern);

            // Animator
            var anim = root.AddComponent<SleighVisualAnimator>();
            anim.visualRoot = tilt;
            anim.reindeer = reindeer.ToArray();
            anim.santa = santa;
            anim.sparkleTrail = sparkle;
            anim.boostTrail = boost;
            anim.runnerTrails = runners;
            // PlayerController banks the PlayerVisual root (bankPivot); the animator only adds pitch/hover/secondary motion.
            anim.applyBank = false;
            // Harness is a single static mesh: keep the reindeer bob small so straps stay visually attached.
            anim.reindeerIdleBob = 0.035f;
            anim.reindeerGallopBob = 0.08f;
            anim.reindeerHopAngle = 4f;

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            return BuildUtil.SavePrefab(root, PrefabPath);
        }

        static void Reparent(Transform t, Transform parent)
        {
            if (t != null) t.SetParent(parent, true);
        }

        /// <summary>Depth-first search by exact name (includes t itself).</summary>
        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            var direct = t.Find(name);
            if (direct != null) return direct;
            for (var i = 0; i < t.childCount; i++)
            {
                var f = FindDeep(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        static ParticleSystem NewParticles(string name, Transform parent)
        {
            var go = BuildUtil.Child(parent, name);
            go.transform.localRotation = Quaternion.identity;
            return go.AddComponent<ParticleSystem>();   // also adds ParticleSystemRenderer
        }

        static TrailRenderer[] BuildRunnerTrails(Transform sleigh, Material mat)
        {
            // Runner rear tips: x = +/-0.66 m; z / y taken from the sleigh mesh bounds (fallback to FBX values).
            // Positions are in the sleigh's parent (TiltPivot) space; the trails are parented to the sleigh.
            float rearZ = -1.68f, bottomY = -0.84f;
            var r = sleigh.GetComponent<Renderer>();
            if (r != null)
            {
                var min = sleigh.parent.InverseTransformPoint(r.bounds.min);
                rearZ = min.z + 0.05f;
                bottomY = min.y + 0.04f;
            }

            var trails = new TrailRenderer[2];
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                var go = BuildUtil.Child(sleigh, i == 0 ? "RunnerTrail_L" : "RunnerTrail_R");
                go.transform.position = sleigh.parent.TransformPoint(new Vector3(side * 0.66f, bottomY, rearZ));
                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = mat;
                tr.time = 0.6f;
                tr.minVertexDistance = 0.2f;
                tr.widthMultiplier = 1f;
                tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(1f, 0f));
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(new Color(1f, 0.78f, 0.25f), 1f) },
                    new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
                tr.colorGradient = g;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.alignment = LineAlignment.View;
                tr.textureMode = LineTextureMode.Stretch;
                tr.emitting = false;   // SleighVisualAnimator toggles by speed
                trails[i] = tr;
            }
            return trails;
        }

        static void BuildLanternLight(Transform lantern)
        {
            var go = BuildUtil.Child(lantern, "LanternLight");
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.38f);
            light.range = 5f;        // WebGL Forward: <= 4 additional lights per object, keep it local
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        // ------------------------------------------------------------------ scene

        static GameObject BuildScenePlayer(GameObject prefab)
        {
            // Reuse an existing scene root named "Player" (idempotent, keeps Gameplay components) or create one.
            GameObject player = null;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == "Player") { player = go; break; }
            if (player == null) player = new GameObject("Player");

            player.tag = "Player";
            player.transform.SetPositionAndRotation(SpawnPosition, Quaternion.identity);
            player.transform.localScale = Vector3.one;

            for (var i = player.transform.childCount - 1; i >= 0; i--)
            {
                var c = player.transform.GetChild(i);
                if (c.name == "PlayerVisual") Object.DestroyImmediate(c.gameObject);
            }

            GameObject visual = null;
            if (prefab != null)
            {
                visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform);
                visual.name = "PlayerVisual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
            }

            // One solid (non-trigger) BoxCollider covering the sleigh only.
            var box = player.GetComponent<BoxCollider>();
            if (box == null) box = player.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = Vector3.zero;
            box.size = FallbackColliderSize;
            var sleigh = visual != null ? FindDeep(visual.transform, "Sleigh") : null;
            var sr = sleigh != null ? sleigh.GetComponent<Renderer>() : null;
            if (sr != null)
            {
                var b = sr.bounds;   // world space; player has identity rotation / unit scale
                box.center = player.transform.InverseTransformPoint(b.center);
                box.size = new Vector3(
                    Mathf.Max(b.size.x + 0.1f, 1.6f),
                    Mathf.Max(b.size.y + 0.05f, 1.6f),
                    Mathf.Max(b.size.z + 0.07f, 3.2f));
            }

            // Gameplay components (INTEGRATION_CONTRACT section 3; agreed with Devin A in COORDINATION.md).
            var inputActions = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(InputActionsPath);
            if (inputActions == null) Debug.LogError($"[WorldBuild] Missing input actions at {InputActionsPath}");
            if (player.GetComponent<Rigidbody>() == null) player.AddComponent<Rigidbody>();
            var controller = player.GetComponent<PlayerController>();
            if (controller == null) controller = player.AddComponent<PlayerController>();
            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("bankPivot").objectReferenceValue = visual != null ? visual.transform : null;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();
            var flightInput = player.GetComponent<FlightInput>();
            if (flightInput == null) flightInput = player.AddComponent<FlightInput>();
            var inputSo = new SerializedObject(flightInput);
            inputSo.FindProperty("inputActions").objectReferenceValue = inputActions;
            inputSo.ApplyModifiedPropertiesWithoutUndo();
            return player;
        }

        // ------------------------------------------------------------------ particle material / texture

        /// <summary>URP Particles/Unlit transparent material with the soft circle texture.</summary>
        public static Material ParticleMaterial(string name, bool additive)
        {
            var tex = EnsureSoftCircle();
            var mat = BuildUtil.Material(name, Color.white, tex, null, 0f, BuildUtil.ParticlesUnlitShader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            var src = (float)BlendMode.SrcAlpha;
            var dst = additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha;
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", src);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", dst);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", additive ? (float)BlendMode.One : src);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", dst);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;   // 3000
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Creates the 64x64 radial-alpha PNG once (shared with other builders), returns the texture.</summary>
        public static Texture2D EnsureSoftCircle()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftCirclePath);
            if (tex != null) return tex;

            var fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, SoftCirclePath);
            if (!File.Exists(fullPath))
            {
                BuildUtil.EnsureFolder(Path.GetDirectoryName(SoftCirclePath));
                const int size = 64;
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var px = new Color32[size * size];
                var c = (size - 1) * 0.5f;
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (size * 0.5f);
                    var a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(fullPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }

            AssetDatabase.ImportAsset(SoftCirclePath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(SoftCirclePath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftCirclePath);
        }
    }
}
