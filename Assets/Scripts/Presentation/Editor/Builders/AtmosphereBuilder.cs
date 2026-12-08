using System.IO;
using System.Reflection;
using SantaRush.Presentation.Atmosphere;
using SantaRush.Presentation.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaRush.Presentation.Editor.Builders
{
    /// <summary>
    /// Night lighting, sky, post-processing, snow and delivery VFX for Main.unity.
    /// URP / Core RP types are only touched through reflection (this assembly does not reference them).
    /// Every method is idempotent: children are found by name, components reused, assets overwritten in place.
    /// </summary>
    public static class AtmosphereBuilder
    {
        // ------------------------------------------------------------------ paths

        const string LightingDir = BuildUtil.EnvironmentDir + "/Lighting";
        const string TexturesDir = BuildUtil.GeneratedArtDir + "/Textures";
        const string MeshesDir = BuildUtil.GeneratedArtDir + "/Meshes";
        const string VfxPrefabDir = BuildUtil.PrefabsDir + "/VFX";

        public const string SoftCirclePath = TexturesDir + "/SoftCircle.png";
        public const string SparkleTexturePath = TexturesDir + "/SparkleStar.png";
        public const string NightSkyTexturePath = TexturesDir + "/NightSky.png";
        public const string BeamTexturePath = TexturesDir + "/BeaconBeam.png";
        public const string VolumeProfilePath = LightingDir + "/NightVolumeProfile.asset";
        public const string LightingSettingsPath = LightingDir + "/NightLighting.lighting";
        public const string SourceProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        public const string DeliveryBurstPrefabPath = VfxPrefabDir + "/DeliveryBurst.prefab";
        public const string GiftDropPrefabPath = VfxPrefabDir + "/GiftDrop.prefab";
        public const string BeaconPrefabPath = VfxPrefabDir + "/RooftopBeacon.prefab";
        public const string ChimneySmokePrefabPath = VfxPrefabDir + "/ChimneySmoke.prefab";

        const string SkyboxShader = "Skybox/Panoramic";
        const string VolumeTypeName = "UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime";
        const string VolumeProfileTypeName = "UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime";
        const string CameraDataTypeName = "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime";
        const string UrpTypePrefix = "UnityEngine.Rendering.Universal.";
        const string UrpAssemblySuffix = ", Unity.RenderPipelines.Universal.Runtime";

        /// <summary>Set true to regenerate generated textures even if the PNG already exists.</summary>
        public static bool ForceRegenerateTextures = false;

        // ------------------------------------------------------------------ look

        const float MoonElevation = 35f;     // deg above horizon
        const float MoonAzimuth = 20f;       // deg from +Z towards +X (ahead of the spawn camera)
        const float MoonRadiusDeg = 2.6f;    // apparent radius in the sky texture
        const int SkyWidth = 4096;
        const int SkyHeight = 2048;
        const int StarCount = 1400;
        const float SnowHeight = 20f;        // emitter centre; snow box spans 0..40 m
        const float SnowArea = 120f;
        const float SnowBoxHeight = 40f;

        static readonly Color MoonlightColor = Hex("9DB4FF");
        static readonly Color AmbientSky = Hex("2A3F7A");
        static readonly Color AmbientEquator = Hex("1B2A55");
        static readonly Color AmbientGround = Hex("0E1426");
        static readonly Color FogColor = Hex("1B2A55");
        static readonly Color SkyZenith = Hex("07102E");
        static readonly Color SkyHorizon = Hex("1E3A7A");
        static readonly Color CameraBackground = Hex("0B1640");
        static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        static readonly Color Green = new Color(0.2f, 0.95f, 0.4f);

        // ================================================================== Lighting

        /// <summary>Moonlight, ambient, fog, baked night skybox, GI off, global post volume, camera post.</summary>
        public static void BuildLighting(Transform lighting, UnityEngine.Camera cam)
        {
            if (lighting == null) { Debug.LogError("[WorldBuild] AtmosphereBuilder.BuildLighting: lighting root is null"); return; }
            BuildUtil.EnsureFolder(LightingDir);

            // Moonlight
            var moonGo = GetOrCreateChild(lighting, "Moonlight");
            moonGo.transform.localPosition = new Vector3(0f, 60f, 0f);
            moonGo.transform.rotation = Quaternion.Euler(MoonElevation, MoonAzimuth + 180f, 0f);
            var moon = GetOrAdd<Light>(moonGo);
            moon.type = LightType.Directional;
            moon.color = MoonlightColor;
            moon.intensity = 0.7f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;
            moon.renderMode = LightRenderMode.ForcePixel;
            RenderSettings.sun = moon;

            // Ambient + fog + reflections
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.008f;   // ~90% visibility at 40 m, ~50% at 100 m
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.35f;

            // Sky (skybox is not affected by fog, unlike a mesh dome with URP Unlit)
            Vector3 toMoon = -moonGo.transform.forward;
            var sky = BuildSkyboxMaterial(toMoon);
            RenderSettings.skybox = sky;

            if (cam != null)
            {
                cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = CameraBackground;
                cam.allowHDR = true;
                ConfigureCameraPost(cam);
            }

            ConfigureLightingSettings();

            var profile = EnsureVolumeProfile(out string profileSummary);
            bool volumeOk = BuildGlobalVolume(lighting, profile);

            DynamicGI.UpdateEnvironment();
            Debug.Log($"[WorldBuild] Lighting: Moonlight {moon.intensity} soft shadows, Trilight ambient, ExpSq fog {RenderSettings.fogDensity}, " +
                      $"skybox={(sky != null ? sky.name : "none (solid colour)")}, volume={(volumeOk ? "ok" : "missing")}, profile=[{profileSummary}]");
        }

        static void ConfigureLightingSettings()
        {
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (ls == null)
            {
                ls = new LightingSettings { name = "NightLighting" };
                AssetDatabase.CreateAsset(ls, LightingSettingsPath);
            }
            ls.bakedGI = false;
            ls.realtimeGI = false;
            ls.autoGenerate = false;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        static void ConfigureCameraPost(UnityEngine.Camera cam)
        {
            var type = System.Type.GetType(CameraDataTypeName);
            if (type == null) { Debug.LogWarning("[WorldBuild] UniversalAdditionalCameraData type not found; enable Post Processing on the camera manually."); return; }
            var data = cam.GetComponent(type);
            if (data == null) data = cam.gameObject.AddComponent(type);
            SetMember(data, "renderPostProcessing", true);
            SetMember(data, "dithering", true);
            SetMember(data, "antialiasing", "FastApproximateAntialiasing");
            EditorUtility.SetDirty(data);
        }

        // ------------------------------------------------------------------ sky

        static Material BuildSkyboxMaterial(Vector3 toMoon)
        {
            var shader = Shader.Find(SkyboxShader);
            if (shader == null) { Debug.LogWarning($"[WorldBuild] Shader '{SkyboxShader}' not found; using solid colour background."); return null; }

            var tex = EnsureTexture(NightSkyTexturePath, SkyWidth, SkyHeight,
                px => PaintNightSky(px, SkyWidth, SkyHeight, toMoon.normalized),
                ti =>
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = true;
                    ti.alphaSource = TextureImporterAlphaSource.None;
                    ti.mipmapEnabled = false;            // avoids the lat-long seam
                    ti.wrapModeU = TextureWrapMode.Repeat;
                    ti.wrapModeV = TextureWrapMode.Clamp;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.maxTextureSize = ModelImportSetup.MaxTextureSize; // WebGL budget
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                });

            BuildUtil.EnsureFolder(BuildUtil.MaterialsDir);
            var path = BuildUtil.MaterialsDir + "/M_NightSky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) mat.shader = shader;

            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));   // x2 in shader = neutral
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1f);
            if (mat.HasProperty("_Rotation")) mat.SetFloat("_Rotation", 0f);
            if (mat.HasProperty("_Mapping")) mat.SetFloat("_Mapping", 1f);       // Latitude-Longitude
            if (mat.HasProperty("_ImageType")) mat.SetFloat("_ImageType", 0f);   // 360 degrees
            if (mat.HasProperty("_MirrorOnBack")) mat.SetFloat("_MirrorOnBack", 0f);
            if (mat.HasProperty("_Layout")) mat.SetFloat("_Layout", 0f);
            mat.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
            mat.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Equirectangular night sky matching Skybox/Panoramic: u = 0.5 - atan2(z, x) / 2pi, v = 1 - acos(y) / pi.
        /// Gradient (zenith -> horizon -> fog-coloured horizon band -> ground), faint milky way, moon disc + halo, stars.
        /// </summary>
        static void PaintNightSky(Color32[] px, int w, int h, Vector3 m)
        {
            Color glowCol = new Color(0.45f, 0.58f, 1f);
            Color moonBright = new Color(0.97f, 0.97f, 1f);
            Color moonDark = new Color(0.68f, 0.72f, 0.82f);
            Color bandCol = new Color(0.3f, 0.36f, 0.6f);

            Vector3 right = Vector3.Cross(Vector3.up, m).normalized;
            Vector3 upM = Vector3.Cross(m, right);
            float tanR = Mathf.Tan(MoonRadiusDeg * Mathf.Deg2Rad);
            float cosGlow = Mathf.Cos(40f * Mathf.Deg2Rad);
            Vector2 mFlat = new Vector2(m.x, m.z).normalized;
            Vector3 band = new Vector3(0.35f, 0.55f, -0.75f).normalized;

            var cosLon = new float[w];
            var sinLon = new float[w];
            for (int x = 0; x < w; x++)
            {
                float lon = (0.5f - (x + 0.5f) / w) * Mathf.PI * 2f;
                cosLon[x] = Mathf.Cos(lon);
                sinLon[x] = Mathf.Sin(lon);
            }

            for (int y = 0; y < h; y++)
            {
                float theta = (1f - (y + 0.5f) / h) * Mathf.PI;
                float sinT = Mathf.Sin(theta);
                float dy = Mathf.Cos(theta);
                Color baseCol = SkyGradient(dy);
                float horizonWeight = dy > -0.1f && dy < 0.35f ? 1f - Mathf.Clamp01(dy / 0.35f) : 0f;
                float bandFade = Mathf.Clamp01(dy * 4f + 0.2f);

                for (int x = 0; x < w; x++)
                {
                    var d = new Vector3(sinT * cosLon[x], dy, sinT * sinLon[x]);
                    Color c = baseCol;

                    if (bandFade > 0f)
                    {
                        float bd = Vector3.Dot(d, band);
                        float b = Mathf.Exp(-(bd * bd) / 0.03f);
                        if (b > 0.01f)
                        {
                            float n = Mathf.PerlinNoise(d.x * 4f + d.z * 2f + 20f, d.y * 4f - d.z * 3f + 20f);
                            c += bandCol * (b * n * 0.12f * bandFade);
                        }
                    }

                    if (horizonWeight > 0f && sinT > 1e-3f)
                    {
                        float hd = (d.x * mFlat.x + d.z * mFlat.y) / sinT;
                        if (hd > 0f) c += glowCol * (Mathf.Pow(hd, 6f) * 0.07f * horizonWeight);
                    }

                    float md = Vector3.Dot(d, m);
                    if (md > cosGlow)
                    {
                        float ang = Mathf.Acos(Mathf.Clamp(md, -1f, 1f)) * Mathf.Rad2Deg;
                        float glow = Mathf.Exp(-ang / 9f) * 0.22f + Mathf.Exp(-ang / 2.2f) * 0.35f;
                        c += glowCol * glow;

                        if (ang < MoonRadiusDeg + 0.5f)
                        {
                            float a = Mathf.SmoothStep(0f, 1f, (MoonRadiusDeg + 0.25f - ang) / 0.5f);
                            float lx = Vector3.Dot(d, right) / tanR;
                            float ly = Vector3.Dot(d, upM) / tanR;
                            float n = Mathf.PerlinNoise(lx * 1.8f + 5f, ly * 1.8f + 5f) * 0.6f
                                    + Mathf.PerlinNoise(lx * 5f + 11f, ly * 5f + 11f) * 0.4f;
                            float limb = Mathf.Sqrt(Mathf.Max(0f, 1f - (lx * lx + ly * ly)));
                            Color surface = Color.Lerp(moonDark, moonBright, Mathf.SmoothStep(0.2f, 0.8f, n)) * (0.8f + 0.2f * limb);
                            c = Color.Lerp(c, surface, a);
                        }
                    }

                    px[y * w + x] = ToColor32(c, Dither(x, y));
                }
            }

            PaintStars(px, w, h, m);
        }

        static Color SkyGradient(float dy)
        {
            if (dy >= 0f)
            {
                Color c = Color.Lerp(SkyHorizon, SkyZenith, Mathf.Pow(dy, 0.5f));
                float haze = 1f - Mathf.SmoothStep(0f, 1f, dy / 0.12f);
                return Color.Lerp(c, FogColor, haze * 0.6f);
            }
            Color under = Color.Lerp(SkyHorizon, FogColor, 0.6f);
            return Color.Lerp(under, AmbientGround, Mathf.SmoothStep(0f, 1f, -dy / 0.2f));
        }

        static void PaintStars(Color32[] px, int w, int h, Vector3 m)
        {
            var rng = new System.Random(1225);
            float cosMoonExclusion = Mathf.Cos(10f * Mathf.Deg2Rad);
            var warm = new Color(1f, 0.85f, 0.7f);
            var cool = new Color(0.75f, 0.85f, 1f);

            for (int s = 0; s < StarCount; s++)
            {
                float zy = (float)rng.NextDouble();               // uniform area over the upper hemisphere
                float lon = (float)rng.NextDouble() * Mathf.PI * 2f;
                float b = Mathf.Pow((float)rng.NextDouble(), 2.5f);
                float tintRoll = (float)rng.NextDouble();
                if (zy < 0.04f) continue;

                float sinT = Mathf.Sqrt(1f - zy * zy);
                var d = new Vector3(sinT * Mathf.Cos(lon), zy, sinT * Mathf.Sin(lon));
                if (Vector3.Dot(d, m) > cosMoonExclusion) continue;

                float fade = Mathf.SmoothStep(0f, 1f, (zy - 0.04f) / 0.26f);
                float bright = (0.35f + 0.65f * b) * fade;
                Color tint = tintRoll < 0.15f ? warm : tintRoll < 0.35f ? cool : Color.white;
                float sigma = 0.45f + 0.6f * b;

                float u = 0.5f - Mathf.Atan2(d.z, d.x) / (Mathf.PI * 2f);
                u -= Mathf.Floor(u);
                float v = 1f - Mathf.Acos(zy) / Mathf.PI;
                float cx = u * w - 0.5f;
                float cy = v * h - 0.5f;
                float xs = 1f / Mathf.Max(sinT, 0.2f);             // lat-long horizontal stretch
                float ry = sigma * 3f + 1f;
                float rx = ry * xs;

                for (int iy = Mathf.FloorToInt(cy - ry); iy <= Mathf.CeilToInt(cy + ry); iy++)
                {
                    if (iy < 0 || iy >= h) continue;
                    for (int ix = Mathf.FloorToInt(cx - rx); ix <= Mathf.CeilToInt(cx + rx); ix++)
                    {
                        float dx = (ix - cx) / xs;
                        float dyy = iy - cy;
                        float a = Mathf.Exp(-(dx * dx + dyy * dyy) / (2f * sigma * sigma)) * bright;
                        if (b > 0.8f) a += Mathf.Exp(-Mathf.Abs(dx) * 1.5f) * Mathf.Exp(-dyy * dyy * 3f) * 0.2f * bright
                                         + Mathf.Exp(-Mathf.Abs(dyy) * 1.5f) * Mathf.Exp(-dx * dx * 3f) * 0.2f * bright;
                        if (a < 0.004f) continue;
                        int wx = ((ix % w) + w) % w;
                        int idx = iy * w + wx;
                        px[idx] = AddColor(px[idx], tint * a);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ post-processing (reflection / SerializedObject)

        static ScriptableObject EnsureVolumeProfile(out string summary)
        {
            summary = "none";
            var profileType = System.Type.GetType(VolumeProfileTypeName);
            if (profileType == null) { Debug.LogWarning("[WorldBuild] VolumeProfile type not found (Core RP missing?); skipping post-processing."); return null; }

            var profile = AssetDatabase.LoadAssetAtPath(VolumeProfilePath, profileType) as ScriptableObject;
            string origin = "existing";
            if (profile == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(SourceProfilePath) != null && AssetDatabase.CopyAsset(SourceProfilePath, VolumeProfilePath))
                    origin = "copied from SampleSceneProfile";
                else
                {
                    var created = ScriptableObject.CreateInstance(profileType);
                    created.name = "NightVolumeProfile";
                    AssetDatabase.CreateAsset(created, VolumeProfilePath);
                    origin = "new";
                }
                AssetDatabase.ImportAsset(VolumeProfilePath, ImportAssetOptions.ForceSynchronousImport);
                profile = AssetDatabase.LoadAssetAtPath(VolumeProfilePath, profileType) as ScriptableObject;
            }
            if (profile == null) { Debug.LogWarning("[WorldBuild] Could not load/create " + VolumeProfilePath); return null; }

            var bloom = EnsureVolumeComponent(profile, "Bloom", true);
            SetFloat(bloom, "threshold", 0.9f);
            SetFloat(bloom, "intensity", 0.8f);
            SetFloat(bloom, "scatter", 0.65f);
            SetBool(bloom, "highQualityFiltering", true);

            var tonemap = EnsureVolumeComponent(profile, "Tonemapping", true);
            SetInt(tonemap, "mode", 1);              // TonemappingMode.Neutral (keeps the dark night readable)

            var vignette = EnsureVolumeComponent(profile, "Vignette", true);
            SetFloat(vignette, "intensity", 0.25f);
            SetFloat(vignette, "smoothness", 0.4f);

            var color = EnsureVolumeComponent(profile, "ColorAdjustments", true);
            SetFloat(color, "postExposure", 0.1f);
            SetFloat(color, "contrast", 8f);
            SetFloat(color, "saturation", 12f);

            var motionBlur = EnsureVolumeComponent(profile, "MotionBlur", false);
            SetActive(motionBlur, false);

            SetMember(profile, "isDirty", true);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            summary = origin + ": " + DescribeProfile(profile);
            return profile;
        }

        /// <summary>Finds a component in VolumeProfile.components by type name, optionally creating it as a sub-asset.</summary>
        static ScriptableObject EnsureVolumeComponent(ScriptableObject profile, string shortName, bool create)
        {
            var so = new SerializedObject(profile);
            var list = so.FindProperty("components");
            if (list == null || !list.isArray) { Debug.LogWarning("[WorldBuild] VolumeProfile.components not found"); return null; }

            for (int i = 0; i < list.arraySize; i++)
            {
                var e = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (e != null && e.GetType().Name == shortName) return e as ScriptableObject;
            }
            if (!create) return null;

            var type = System.Type.GetType(UrpTypePrefix + shortName + UrpAssemblySuffix);
            if (type == null) { Debug.LogWarning($"[WorldBuild] URP volume component '{shortName}' type not found"); return null; }

            var comp = ScriptableObject.CreateInstance(type);
            comp.name = type.Name;
            comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(comp, profile);

            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = comp;
            so.ApplyModifiedPropertiesWithoutUndo();
            return comp;
        }

        static string DescribeProfile(ScriptableObject profile)
        {
            var so = new SerializedObject(profile);
            var list = so.FindProperty("components");
            if (list == null) return "?";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.arraySize; i++)
            {
                var e = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (e == null) continue;
                var active = new SerializedObject(e).FindProperty("active");
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(e.GetType().Name);
                if (active != null && !active.boolValue) sb.Append("(off)");
            }
            return sb.ToString();
        }

        static bool BuildGlobalVolume(Transform lighting, ScriptableObject profile)
        {
            var go = GetOrCreateChild(lighting, "GlobalVolume");
            var type = System.Type.GetType(VolumeTypeName);
            if (type == null) { Debug.LogWarning("[WorldBuild] Volume type not found; GlobalVolume has no Volume component."); return false; }
            var vol = go.GetComponent(type);
            if (vol == null) vol = go.AddComponent(type);
            SetMember(vol, "isGlobal", true);
            SetMember(vol, "priority", 0f);
            SetMember(vol, "weight", 1f);
            if (profile != null) SetMember(vol, "sharedProfile", profile);
            EditorUtility.SetDirty(vol);
            return profile != null;
        }

        static void SetFloat(Object comp, string param, float value) =>
            SetParam(comp, param, p => { if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value; else p.intValue = Mathf.RoundToInt(value); });

        static void SetInt(Object comp, string param, int value) =>
            SetParam(comp, param, p => { if (p.propertyType == SerializedPropertyType.Enum) p.enumValueFlag = value; else p.intValue = value; });

        static void SetBool(Object comp, string param, bool value) =>
            SetParam(comp, param, p => p.boolValue = value);

        /// <summary>Writes VolumeParameter {param}.m_Value, enables its override and the component.</summary>
        static void SetParam(Object comp, string param, System.Action<SerializedProperty> set)
        {
            if (comp == null) return;
            var so = new SerializedObject(comp);
            var value = so.FindProperty(param + ".m_Value");
            if (value == null) { Debug.LogWarning($"[WorldBuild] {comp.GetType().Name}.{param} not found"); return; }
            set(value);
            var over = so.FindProperty(param + ".m_OverrideState");
            if (over != null) over.boolValue = true;
            var active = so.FindProperty("active");
            if (active != null) active.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetActive(Object comp, bool active)
        {
            if (comp == null) return;
            var so = new SerializedObject(comp);
            var p = so.FindProperty("active");
            if (p == null) return;
            p.boolValue = active;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================== Snow

        /// <summary>World-space snow box (120 x 40 x 120 m, 1500 flakes) that follows the camera on X/Z.</summary>
        public static void BuildSnow(Transform environment, Transform cameraTransform)
        {
            if (environment == null) { Debug.LogError("[WorldBuild] AtmosphereBuilder.BuildSnow: environment root is null"); return; }

            var mat = ParticleMaterial("M_Snowflake", EnsureSoftCircle(), false, new Color(0.82f, 0.87f, 0.96f, 1f));
            var go = GetOrCreateChild(environment, "SnowParticles");
            Vector3 c = cameraTransform != null ? cameraTransform.position : Vector3.zero;
            go.transform.SetPositionAndRotation(new Vector3(c.x, SnowHeight, c.z), Quaternion.identity);
            go.transform.localScale = Vector3.one;

            var ps = GetOrAdd<ParticleSystem>(go);
            ParticleFactory.ConfigureSnow(ps, mat, SnowArea, SnowBoxHeight, 1500);

            var follower = GetOrAdd<SnowFollower>(go);
            follower.snow = ps;
            follower.target = cameraTransform;
            follower.height = SnowHeight;
            follower.heightRelativeToTarget = false;
            EditorUtility.SetDirty(follower);

            Debug.Log($"[WorldBuild] Snow: {go.name} under {environment.name}, box {SnowArea}x{SnowBoxHeight}x{SnowArea} m, follows {(cameraTransform != null ? cameraTransform.name : "Camera.main")}");
        }

        // ================================================================== Effects

        /// <summary>DeliveryEffects on the Effects root with burst / gift / beacon prefabs; also authors the chimney smoke prefab.</summary>
        public static void BuildEffects(Transform effects, GameObject player)
        {
            if (effects == null) { Debug.LogError("[WorldBuild] AtmosphereBuilder.BuildEffects: effects root is null"); return; }

            var sparkleMat = ParticleMaterial("M_ParticleSparkle", EnsureSparkleTexture(), true, Color.white);
            ParticleMaterial("M_ParticleAdditive", EnsureSoftCircle(), true, Color.white);

            var burst = BuildDeliveryBurstPrefab(sparkleMat);
            var gift = BuildGiftDropPrefab();
            var beacon = BuildBeaconPrefab();
            EnsureChimneySmokePrefab();

            var fx = GetOrAdd<DeliveryEffects>(effects.gameObject);
            fx.burstPrefab = burst != null ? burst.GetComponent<ParticleSystem>() : null;
            fx.giftPrefab = gift;
            fx.beaconPrefab = beacon;
            fx.giftDropPoint = FindGiftDropPoint(player);
            EditorUtility.SetDirty(fx);

            Debug.Log($"[WorldBuild] Effects: DeliveryEffects burst={(fx.burstPrefab != null)} gift={(gift != null)} beacon={(beacon != null)} " +
                      $"giftDropPoint={(fx.giftDropPoint != null ? fx.giftDropPoint.name : "auto (runtime search / fallback)")}");
        }

        static Transform FindGiftDropPoint(GameObject player)
        {
            if (player == null) return null;
            Transform visual = player.transform.Find("PlayerVisual");
            return FindDeep(visual != null ? visual : player.transform, "Attach_GiftDrop");
        }

        static GameObject BuildDeliveryBurstPrefab(Material mat)
        {
            var root = new GameObject("DeliveryBurst");
            var ps = root.AddComponent<ParticleSystem>();
            ParticleFactory.ConfigureDeliveryBurst(ps, mat);
            return BuildUtil.SavePrefab(root, DeliveryBurstPrefabPath);
        }

        static GameObject BuildGiftDropPrefab()
        {
            var root = new GameObject("GiftDrop");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BuildUtil.KenneyDir + "/present-a-cube.fbx");
            GameObject visual;
            if (model != null)
            {
                visual = BuildUtil.Spawn(model, root.transform, Vector3.zero, Vector3.zero, 2f, "Present");
                if (PrefabUtility.IsPartOfPrefabInstance(visual))
                    PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                BuildUtil.SetMaterial(visual, BuildUtil.KenneyMaterial());
            }
            else
            {
                Debug.LogWarning("[WorldBuild] present-a-cube.fbx missing; GiftDrop uses a cube.");
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Present";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = Vector3.one * 0.6f;
                BuildUtil.SetMaterial(visual, BuildUtil.Material("M_GiftFallback", new Color(0.85f, 0.1f, 0.1f)));
            }
            BuildUtil.RemoveColliders(root);

            // Centre the pivot so the spin looks right (root sits at the origin while building).
            var b = BuildUtil.RendererBounds(visual);
            visual.transform.localPosition -= b.center;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

            return BuildUtil.SavePrefab(root, GiftDropPrefabPath);
        }

        /// <summary>Gold ring + green down-arrow (twinkle Steady), additive light beam and a small point light.</summary>
        static GameObject BuildBeaconPrefab()
        {
            var goldMat = BuildUtil.Material("M_BeaconGold", Gold, null, Gold * 3f, 0.4f);
            var greenMat = BuildUtil.Material("M_BeaconGreen", Green, null, Green * 3f, 0.4f);
            SetCullOff(goldMat);
            SetCullOff(greenMat);
            var beamMat = ParticleMaterial("M_BeaconBeam", EnsureBeamTexture(), true, new Color(1f, 0.85f, 0.45f, 0.45f));
            SetCullOff(beamMat);

            var ringMesh = MeshAsset("BeaconRing", BuildTorus);
            var arrowMesh = MeshAsset("BeaconArrow", BuildDownCone);
            var beamMesh = MeshAsset("BeaconBeam", BuildOpenCylinder);

            var root = new GameObject("RooftopBeacon");
            var ring = MeshChild(root.transform, "Ring", ringMesh, goldMat, new Vector3(0f, 1.35f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            var arrow = MeshChild(root.transform, "Arrow", arrowMesh, greenMat, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshChild(root.transform, "Beam", beamMesh, beamMat, new Vector3(0f, 0.4f, 0f), Quaternion.identity, new Vector3(1f, 30f, 1f));

            var lightGo = BuildUtil.Child(root.transform, "Glow", new Vector3(0f, 0.8f, 0f));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Gold;
            light.range = 7f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;

            var twinkle = root.AddComponent<ChristmasLightsTwinkle>();
            twinkle.renderers = new Renderer[] { ring, arrow };
            twinkle.palette = new[] { Gold, Green };
            twinkle.mode = ChristmasLightsTwinkle.TwinkleMode.Steady;
            twinkle.emissionIntensity = 3.5f;
            twinkle.minBrightness = 0.6f;
            twinkle.twinkleSpeed = 0.8f;
            twinkle.setBaseColor = true;

            return BuildUtil.SavePrefab(root, BeaconPrefabPath);
        }

        /// <summary>Authors (or refreshes) Assets/Prefabs/VFX/ChimneySmoke.prefab. Safe to call from other builders.</summary>
        public static GameObject EnsureChimneySmokePrefab()
        {
            var mat = ParticleMaterial("M_ParticleSmoke", EnsureSoftCircle(), false, Color.white);
            var root = new GameObject("ChimneySmoke");
            var ps = root.AddComponent<ParticleSystem>();
            ParticleFactory.ConfigureChimneySmoke(ps, mat);
            return BuildUtil.SavePrefab(root, ChimneySmokePrefabPath);
        }

        static Renderer MeshChild(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = BuildUtil.Child(parent, name, pos);
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ------------------------------------------------------------------ materials

        /// <summary>URP Particles/Unlit transparent material (alpha blended or additive).</summary>
        static Material ParticleMaterial(string name, Texture tex, bool additive, Color color)
        {
            var mat = BuildUtil.Material(name, color, tex, null, 0f, BuildUtil.ParticlesUnlitShader);
            float src = (float)BlendMode.SrcAlpha;
            float dst = additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha;
            SetIfHas(mat, "_Surface", 1f);
            SetIfHas(mat, "_Blend", additive ? 2f : 0f);
            SetIfHas(mat, "_SrcBlend", src);
            SetIfHas(mat, "_DstBlend", dst);
            SetIfHas(mat, "_SrcBlendAlpha", additive ? (float)BlendMode.One : src);
            SetIfHas(mat, "_DstBlendAlpha", dst);
            SetIfHas(mat, "_ZWrite", 0f);
            SetIfHas(mat, "_AlphaClip", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetCullOff(Material mat)
        {
            SetIfHas(mat, "_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
        }

        static void SetIfHas(Material mat, string prop, float value)
        {
            if (mat.HasProperty(prop)) mat.SetFloat(prop, value);
        }

        // ------------------------------------------------------------------ textures

        /// <summary>64x64 radial-alpha circle. Same path/check as PlayerBuilder; never overwrites an existing asset.</summary>
        public static Texture2D EnsureSoftCircle()
        {
            const int size = 64;
            return EnsureTexture(SoftCirclePath, size, size, px =>
            {
                float c = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }, ConfigureAlphaTexture);
        }

        /// <summary>64x64 four-point star with a soft core (sparkles / delivery burst).</summary>
        static Texture2D EnsureSparkleTexture()
        {
            const int size = 64;
            return EnsureTexture(SparkleTexturePath, size, size, px =>
            {
                float c = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-(r * r) / (2f * 0.12f * 0.12f));
                    float halo = Mathf.Exp(-(r * r) / (2f * 0.35f * 0.35f)) * 0.25f;
                    float spikeH = Mathf.Exp(-Mathf.Abs(dy) / 0.04f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dx)), 2f);
                    float spikeV = Mathf.Exp(-Mathf.Abs(dx) / 0.04f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dy)), 2f);
                    float edge = 1f - Mathf.SmoothStep(0f, 1f, (r - 0.85f) / 0.15f);
                    float a = Mathf.Clamp01(core + halo + 0.8f * (spikeH + spikeV)) * edge;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }, ConfigureAlphaTexture);
        }

        /// <summary>4x64 vertical fade (bright at the bottom, gone at the top) for the beacon beam.</summary>
        static Texture2D EnsureBeamTexture()
        {
            const int w = 4, h = 64;
            return EnsureTexture(BeamTexturePath, w, h, px =>
            {
                for (int y = 0; y < h; y++)
                {
                    float v = y / (h - 1f);
                    float a = Mathf.SmoothStep(0f, 1f, v / 0.06f) * Mathf.Pow(1f - v, 1.6f);
                    var col = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                    for (int x = 0; x < w; x++) px[y * w + x] = col;
                }
            }, ti =>
            {
                ConfigureAlphaTexture(ti);
                ti.mipmapEnabled = false;
            });
        }

        static void ConfigureAlphaTexture(TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Default;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
        }

        /// <summary>Creates a PNG once (unless ForceRegenerateTextures), configures its importer, returns the asset.</summary>
        static Texture2D EnsureTexture(string assetPath, int w, int h, System.Action<Color32[]> paint, System.Action<TextureImporter> configure)
        {
            if (!ForceRegenerateTextures)
            {
                var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (existing != null) return existing;
            }

            var fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            if (ForceRegenerateTextures || !File.Exists(fullPath))
            {
                BuildUtil.EnsureFolder(Path.GetDirectoryName(assetPath));
                var px = new Color32[w * h];
                paint(px);
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(fullPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                configure(ti);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static float Dither(int x, int y)
        {
            unchecked
            {
                uint hsh = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                hsh ^= hsh >> 13;
                hsh *= 0x5bd1e995;
                hsh ^= hsh >> 15;
                return (hsh & 1023u) / 1023f - 0.5f;
            }
        }

        static Color32 ToColor32(Color c, float dither) => new Color32(
            ToByte(c.r * 255f + dither), ToByte(c.g * 255f + dither), ToByte(c.b * 255f + dither), 255);

        static Color32 AddColor(Color32 p, Color add) => new Color32(
            ToByte(p.r + add.r * 255f), ToByte(p.g + add.g * 255f), ToByte(p.b + add.b * 255f), 255);

        static byte ToByte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);

        // ------------------------------------------------------------------ meshes (saved as assets so prefabs can reference them)

        static Mesh MeshAsset(string name, System.Action<Mesh> fill)
        {
            BuildUtil.EnsureFolder(MeshesDir);
            var path = $"{MeshesDir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = mesh == null;
            if (create) mesh = new Mesh();
            else mesh.Clear();
            mesh.name = name;
            fill(mesh);
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Torus in the XZ plane (R 0.55, tube 0.08).</summary>
        static void BuildTorus(Mesh mesh)
        {
            const int seg = 24, side = 8;
            const float R = 0.55f, r = 0.08f;
            var verts = new Vector3[(seg + 1) * (side + 1)];
            var uvs = new Vector2[verts.Length];
            for (int i = 0; i <= seg; i++)
            {
                float th = i / (float)seg * Mathf.PI * 2f;
                for (int j = 0; j <= side; j++)
                {
                    float ph = j / (float)side * Mathf.PI * 2f;
                    float ring = R + r * Mathf.Cos(ph);
                    int k = i * (side + 1) + j;
                    verts[k] = new Vector3(ring * Mathf.Cos(th), r * Mathf.Sin(ph), ring * Mathf.Sin(th));
                    uvs[k] = new Vector2(i / (float)seg, j / (float)side);
                }
            }
            var tris = new int[seg * side * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < side; j++)
            {
                int a = i * (side + 1) + j;     // (theta, phi)
                int b = a + 1;                  // (theta, phi+1)
                int c = a + side + 1;           // (theta+1, phi)
                int d = c + 1;                  // (theta+1, phi+1)
                tris[t++] = a; tris[t++] = b; tris[t++] = c;   // outward-facing
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
        }

        /// <summary>Flat-shaded 8-sided cone pointing down: tip at the origin, base (r 0.4) at y = 0.8.</summary>
        static void BuildDownCone(Mesh mesh)
        {
            const int seg = 8;
            const float radius = 0.4f, height = 0.8f;
            var verts = new Vector3[seg * 6];
            var tris = new int[seg * 6];
            var top = new Vector3(0f, height, 0f);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                var b0 = new Vector3(radius * Mathf.Cos(a0), height, radius * Mathf.Sin(a0));
                var b1 = new Vector3(radius * Mathf.Cos(a1), height, radius * Mathf.Sin(a1));
                int k = i * 6;
                verts[k] = Vector3.zero; verts[k + 1] = b0; verts[k + 2] = b1;   // side, normal outward/down
                verts[k + 3] = top; verts[k + 4] = b1; verts[k + 5] = b0;        // cap, normal up
                for (int n = 0; n < 6; n++) tris[k + n] = k + n;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
        }

        /// <summary>Open (capless) cylinder, radius 0.35, y 0..1, uv.y along height, white vertex colours (for Particles/Unlit).</summary>
        static void BuildOpenCylinder(Mesh mesh)
        {
            const int seg = 16;
            const float radius = 0.35f;
            var verts = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float x = radius * Mathf.Cos(a), z = radius * Mathf.Sin(a);
                verts[i * 2] = new Vector3(x, 0f, z);
                verts[i * 2 + 1] = new Vector3(x, 1f, z);
                uvs[i * 2] = new Vector2(i / (float)seg, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
                cols[i * 2] = Color.white;
                cols[i * 2 + 1] = Color.white;
            }
            var tris = new int[seg * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
        }

        // ------------------------------------------------------------------ helpers

        static GameObject GetOrCreateChild(Transform parent, string name)
        {
            var t = parent.Find(name);
            return t != null ? t.gameObject : BuildUtil.Child(parent, name);
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            return c;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindDeep(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;

        /// <summary>Sets a public/non-public instance property or field by name (reflection, for URP types).</summary>
        static bool SetMember(object target, string name, object value)
        {
            if (target == null) return false;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var type = target.GetType();
            object converted;

            PropertyInfo prop = null;
            try { prop = type.GetProperty(name, flags); }
            catch (AmbiguousMatchException) { }
            if (prop != null && prop.CanWrite && TryConvert(value, prop.PropertyType, out converted))
            {
                prop.SetValue(target, converted);
                return true;
            }

            var field = type.GetField(name, flags);
            if (field != null && TryConvert(value, field.FieldType, out converted))
            {
                field.SetValue(target, converted);
                return true;
            }

            Debug.LogWarning($"[WorldBuild] Could not set {type.Name}.{name}");
            return false;
        }

        static bool TryConvert(object value, System.Type type, out object result)
        {
            result = null;
            if (value == null) return !type.IsValueType;
            if (type.IsInstanceOfType(value)) { result = value; return true; }
            try
            {
                if (type.IsEnum)
                {
                    result = value is string s ? System.Enum.Parse(type, s) : System.Enum.ToObject(type, value);
                    return true;
                }
                result = System.Convert.ChangeType(value, type);
                return true;
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
