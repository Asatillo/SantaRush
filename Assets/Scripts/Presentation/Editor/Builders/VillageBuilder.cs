using System.Collections.Generic;
using SantaRush.Presentation.Atmosphere;
using SantaRush.Presentation.VFX;
using SantaRush.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SantaRush.Presentation.Editor.Builders
{
    /// <summary>
    /// Builds the house + environment prefabs and lays out the snowy village under the scene "Environment" root.
    ///
    /// House prefab (Assets/Prefabs/Houses/House_X.prefab), origin = ground centre of footprint, door faces +Z:
    /// House_X
    /// +- Model            (House_X.fbx instance: Body + WindowGlow; static)
    /// +- Colliders        (solid BoxColliders: Walls, Roof_Front, Roof_Back, Chimney_n; static)
    /// +- DeliveryPoint    (empty, ~1 m above the main chimney top)
    /// +- DeliveryZone     (BoxCollider isTrigger, bottom 1.5 m above the ridge)
    /// +- ChimneySmoke[_n] (ParticleSystem, ParticleFactory.ConfigureChimneySmoke)
    /// +- DoorLight        (warm point light + LightFlicker)
    /// HouseDeliveryPoint (root) and DeliveryTrigger (DeliveryZone) per INTEGRATION_CONTRACT section 4; houseId house_01..08 is set on scene instances.
    ///
    /// Unity-local house metrics come from Docs/World/house_metrics.json:
    /// unity = (-blender.x, blender.z, -blender.y). A mesh probe checks the chimney X sign at build time
    /// and flips it (with a warning) if the imported model disagrees.
    /// </summary>
    public static class VillageBuilder
    {
        const string HousesDir = BuildUtil.PrefabsDir + "/Houses";
        const string EnvDir = BuildUtil.PrefabsDir + "/Environment";
        const string TerrainMeshDir = BuildUtil.EnvironmentDir + "/Meshes/Terrain";
        const float TerrainCell = 5f;       // global vertex lattice spacing (m), shared by every chunk
        const float VillageHalf = 80f;      // fine-tile region |x|,|z| <= 80 m
        const float VillageTile = 20f;
        static readonly float[] TerrainCoarseEdges = { -500f, -360f, -220f, -VillageHalf, VillageHalf, 220f, 360f, 500f };
        const int Seed = 1225;
        const float FlatRadius = 70f;

        // WebGL (Mobile_RPAsset, Forward) lights at most 4 additional lights per object: keep ranges tight.
        // SantaRush/World/Validate Light Budget (LightBudgetCheck) verifies every MeshRenderer.
        const float DoorLightRange = 5.5f;
        const float StreetLampRange = 7f;
        const float StarLightRange = 10f;

        static readonly Color WarmLight = new Color(1f, 0.70f, 0.36f); // #FFB35C

        sealed class HouseSpec
        {
            public string Key;
            public float WallW, WallD, Eave, Ridge;   // walls outer footprint (m), eave + snow-ridge heights (m)
            public Vector3[] Chimneys;                // chimney top centres, Unity local; [0] = DeliveryPoint chimney
            public float LanternX;                    // x of the porch light (door side is +Z)
            public Vector2 ZoneXZ;                    // DeliveryZone centre (x,z)
            public Vector3 ZoneSize;
        }

        static readonly HouseSpec[] Specs =
        {
            new HouseSpec { Key = "A", WallW = 9.2f, WallD = 9.2f, Eave = 4f, Ridge = 9.35f,
                Chimneys = new[] { new Vector3(-2f, 9.08f, -2.817f) }, LanternX = 0.04f,
                ZoneXZ = new Vector2(-1f, -1.41f), ZoneSize = new Vector3(6f, 4f, 6f) },
            new HouseSpec { Key = "B", WallW = 13.2f, WallD = 9.2f, Eave = 4f, Ridge = 9.35f,
                Chimneys = new[] { new Vector3(4f, 9.08f, -2.817f) }, LanternX = -1.68f,
                ZoneXZ = new Vector2(1.5f, -1f), ZoneSize = new Vector3(8f, 4f, 8f) },
            new HouseSpec { Key = "C", WallW = 9.2f, WallD = 9.2f, Eave = 8f, Ridge = 13.35f,
                Chimneys = new[] { new Vector3(2f, 13.08f, -2.817f) }, LanternX = 0.32f,
                ZoneXZ = new Vector2(1f, -1.41f), ZoneSize = new Vector3(6f, 4f, 6f) },
            new HouseSpec { Key = "D", WallW = 13.2f, WallD = 9.2f, Eave = 8f, Ridge = 13.35f,
                Chimneys = new[] { new Vector3(0f, 13.08f, 2.817f), new Vector3(-4f, 13.08f, -2.817f) }, LanternX = 0f,
                ZoneXZ = new Vector2(0f, 0f), ZoneSize = new Vector3(10f, 4f, 8f) },
        };

        // House_01..08: plaza loop, variants A,B,C,D,A,C,B,D, door turned toward the plaza.
        static readonly Vector3[] HouseSlots =
        {
            new Vector3(0, 0, 38), new Vector3(27, 0, 27), new Vector3(38, 0, 0), new Vector3(27, 0, -27),
            new Vector3(0, 0, -38), new Vector3(-27, 0, -27), new Vector3(-38, 0, 0), new Vector3(-27, 0, 27),
        };
        static readonly string[] HouseVariants = { "A", "B", "C", "D", "A", "C", "B", "D" };

        static System.Random _rng;
        static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        // ------------------------------------------------------------------ entry point
        public static void Build(Transform environment)
        {
            if (environment == null) { Debug.LogError("[WorldBuild] VillageBuilder.Build: environment is null"); return; }
            _rng = new System.Random(Seed);
            BuildUtil.EnsureFolder(HousesDir);
            BuildUtil.EnsureFolder(EnvDir);

            var houses = new Dictionary<string, GameObject>();
            foreach (var s in Specs)
            {
                var p = BuildHousePrefab(s);
                if (p != null) houses[s.Key] = p;
            }
            var env = BuildEnvironmentPrefabs();

            // idempotent inside the scene too
            foreach (var n in new[] { "Terrain", "Village" })
            {
                var old = environment.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            int terrainChunks = BuildTerrain(environment);
            var village = BuildUtil.Child(environment, "Village").transform;
            var housesT = BuildUtil.Child(village, "Houses").transform;
            var treesT = BuildUtil.Child(village, "ChristmasTrees").transform;
            var lightsT = BuildUtil.Child(village, "StreetLights").transform;
            var decoT = BuildUtil.Child(village, "Decorations").transform;

            // ---- houses
            var housePositions = new List<Vector3>();
            int placedHouses = 0;
            for (int i = 0; i < HouseSlots.Length; i++)
            {
                var pos = HouseSlots[i] + new Vector3(R(-3f, 3f), 0f, R(-3f, 3f));
                if (i == 4) { pos.x = Mathf.Clamp(pos.x, -1.5f, 1.5f); pos.z = Mathf.Clamp(pos.z, -39f, -35f); } // House_05: centred, clear of the spawn corridor (z < -45)
                housePositions.Add(pos);
                if (!houses.TryGetValue(HouseVariants[i], out var prefab)) continue;
                var rot = Quaternion.LookRotation(new Vector3(-pos.x, 0f, -pos.z).normalized, Vector3.up);
                var h = Place(prefab, housesT, pos, rot, 1f, $"House_{i + 1:00}");
                if (h == null) continue;
                var hdp = h.GetComponent<HouseDeliveryPoint>();
                if (hdp != null)
                {
                    var so = new SerializedObject(hdp);
                    so.FindProperty("houseId").stringValue = $"house_{i + 1:00}";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                placedHouses++;
            }

            // ---- plaza
            Place(env, "PlazaTree", treesT, Vector3.zero, Quaternion.identity, 1f, "PlazaTree");
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 20f) * Mathf.Deg2Rad;
                Place(env, "PresentPile", decoT, new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 5.5f,
                    Quaternion.Euler(0, i * 90f + R(-30, 30), 0), 1f, $"PresentPile_{i + 1:00}");
                float b = (i * 90f + 45f) * Mathf.Deg2Rad;
                var bp = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b)) * 11f;
                Place(env, "Bench", decoT, bp, Quaternion.LookRotation(-bp.normalized), 1f, $"Bench_{i + 1:00}");
            }
            Place(env, "Snowman", decoT, new Vector3(12.8f, 0, -2.5f), Quaternion.Euler(0, 260, 0), 1f, "Snowman_01");
            Place(env, "Snowman", decoT, new Vector3(-13f, 0, 6f), Quaternion.Euler(0, 110, 0), 0.85f, "Snowman_02");

            // ---- street lamps: ring r=20 + approach path (outside the spawn corridor |x|<8 and clear of House_05)
            int lamps = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 20f;
                if (Place(env, "StreetLamp", lightsT, p, Quaternion.LookRotation(-p.normalized), 1f, $"StreetLamp_{++lamps:00}") == null) lamps--;
            }
            // south of House_05 (z ~ -37, body to z ~ -45) so no lamp reaches its body: keeps every renderer <= 4 lights (WebGL)
            foreach (var p in new[] { new Vector3(-12f, 0, -50f), new Vector3(12f, 0, -50f), new Vector3(-12f, 0, -62f), new Vector3(12f, 0, -62f) })
                if (Place(env, "StreetLamp", lightsT, p, Quaternion.Euler(0, p.x < 0 ? 90 : -90, 0), 1f, $"StreetLamp_{++lamps:00}") == null) lamps--;

            // ---- decorated trees between houses (r 40, between slots)
            int decorated = 0;
            for (int i = 0; i < 8; i++)
            {
                if (i == 3 || i == 4) continue; // keep the two gaps next to House_05 open (spawn approach)
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * R(38f, 44f);
                Place(env, "ChristmasTree_Decorated", treesT, p, Quaternion.Euler(0, R(0, 360), 0), R(0.9f, 1.1f), $"DecoratedTree_{++decorated:00}");
            }

            // ---- snowy pine forest ring r 55..120 (natural boundary)
            var trees = new List<Vector3>();
            string[] pines = { "ChristmasTree_Snow", "ChristmasTree_Snow_B", "ChristmasTree_Snow_C" };
            for (int attempt = 0; attempt < 2000 && trees.Count < 60; attempt++)
            {
                float a = R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(R(55f * 55f, 120f * 120f));
                var p = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (InSpawnCorridor(p, 4f)) continue;
                bool ok = true;
                foreach (var t in trees) if ((t - p).sqrMagnitude < 7f * 7f) { ok = false; break; }
                if (!ok) continue;
                p.y = Height(p.x, p.z) - 0.1f;
                trees.Add(p);
                Place(env, pines[_rng.Next(pines.Length)], treesT, p, Quaternion.Euler(0, R(0, 360), 0), R(0.75f, 1.25f), $"Pine_{trees.Count:00}");
            }

            // ---- snow piles + rocks
            int piles = 0, rocks = 0;
            for (int attempt = 0; attempt < 600 && piles < 24; attempt++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(8f, 65f);
                var p = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (InSpawnCorridor(p, 0f) || NearAny(p, housePositions, 10.5f) || p.magnitude < 13f) continue;
                p.y = Height(p.x, p.z);
                Place(env, "SnowPile", decoT, p, Quaternion.Euler(0, R(0, 360), 0), R(0.7f, 1.4f), $"SnowPile_{++piles:00}");
            }
            for (int attempt = 0; attempt < 600 && rocks < 12; attempt++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(48f, 115f);
                var p = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (InSpawnCorridor(p, 2f) || NearAny(p, housePositions, 12f) || NearAny(p, trees, 4f)) continue;
                p.y = Height(p.x, p.z) - 0.2f;
                Place(env, "Rocks", decoT, p, Quaternion.Euler(0, R(0, 360), 0), R(0.7f, 1.5f), $"Rocks_{++rocks:00}");
            }

            Debug.Log($"[WorldBuild] Village built: {houses.Count} house prefabs, {env.Count} environment prefabs, " +
                      $"{placedHouses} houses, {lamps} street lamps, {decorated} decorated trees, {trees.Count} pines, " +
                      $"{piles} snow piles, {rocks} rock clusters, terrain {terrainChunks} chunks under Environment/Terrain.");
        }

        // ------------------------------------------------------------------ houses
        static GameObject BuildHousePrefab(HouseSpec s)
        {
            var fbx = BuildUtil.LoadModel($"{BuildUtil.GeneratedArtDir}/House_{s.Key}.fbx");
            if (fbx == null) return null;

            var root = new GameObject("House_" + s.Key);
            var model = BuildUtil.Spawn(fbx, root.transform, Vector3.zero, Vector3.zero, 1f, "Model");
            BuildUtil.RemoveColliders(model);
            SetStatic(model);

            // sanity: imported height + chimney X sign (flip if the import mirrored X relative to our table)
            var b = BuildUtil.RendererBounds(model);
            if (Mathf.Abs(b.max.y - s.Ridge) > 0.75f || b.min.y < -0.25f)
                Debug.LogWarning($"[WorldBuild] House_{s.Key}: model bounds {b.min}..{b.max} differ from metrics (ridge {s.Ridge} m). Check FBX import scale/rotation.");
            var chimneys = (Vector3[])s.Chimneys.Clone();
            float lanternX = s.LanternX;
            Vector2 zoneXZ = s.ZoneXZ;
            int hit = ProbeChimney(model, chimneys[0]);
            if (hit == 0)
            {
                var mirrored = new Vector3(-chimneys[0].x, chimneys[0].y, chimneys[0].z);
                if (ProbeChimney(model, mirrored) > 0)
                {
                    Debug.LogWarning($"[WorldBuild] House_{s.Key}: chimney found at mirrored X; flipping X of chimney/zone/lantern data.");
                    for (int i = 0; i < chimneys.Length; i++) chimneys[i].x = -chimneys[i].x;
                    lanternX = -lanternX; zoneXZ.x = -zoneXZ.x;
                }
                else Debug.LogWarning($"[WorldBuild] House_{s.Key}: chimney probe found no geometry near {chimneys[0]} (mesh unreadable or import differs); using table values.");
            }

            // solid colliders: walls box (floor->eave), two roof slabs (eave->ridge), chimney stacks
            var cols = BuildUtil.Child(root.transform, "Colliders");
            var walls = cols.AddComponent<BoxCollider>();
            walls.center = new Vector3(0f, s.Eave * 0.5f, 0f);
            walls.size = new Vector3(s.WallW, s.Eave, s.WallD);
            float roofLen = s.WallW + 0.4f;
            float eaveZ = s.WallD * 0.5f + 0.64f;
            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? 1f : -1f;
                var p0 = new Vector3(0f, s.Eave + 0.56f, eaveZ * sgn); // eave top edge
                var p1 = new Vector3(0f, s.Ridge - 0.05f, 0f);           // ridge top
                var dir = (p1 - p0).normalized;
                var n = Vector3.Cross(dir, Vector3.right * sgn).normalized;
                if (n.y < 0f) n = -n;
                const float thick = 1.2f;
                var slab = BuildUtil.Child(cols.transform, side == 0 ? "Roof_Front" : "Roof_Back", (p0 + p1) * 0.5f - n * (thick * 0.5f));
                slab.transform.localRotation = Quaternion.LookRotation(dir, n);
                var bc = slab.AddComponent<BoxCollider>();
                bc.size = new Vector3(roofLen, thick, Vector3.Distance(p0, p1) + 0.3f);
            }
            for (int i = 0; i < chimneys.Length; i++)
            {
                var c = chimneys[i];
                float h = c.y - (s.Eave + 1f);
                var cc = BuildUtil.Child(cols.transform, $"Chimney_{i + 1}", new Vector3(c.x, c.y - h * 0.5f, c.z)).AddComponent<BoxCollider>();
                cc.size = new Vector3(1.9f, h, 1.9f);
            }
            SetStatic(cols);

            // delivery anchors + gameplay components (INTEGRATION_CONTRACT section 4; ids are set per scene instance)
            BuildUtil.Child(root.transform, "DeliveryPoint", chimneys[0] + Vector3.up * 1f);
            var top = Mathf.Max(s.Ridge, b.max.y);
            foreach (var c in chimneys) top = Mathf.Max(top, c.y);
            var zone = BuildUtil.Child(root.transform, "DeliveryZone",
                new Vector3(zoneXZ.x, top + 1.5f + s.ZoneSize.y * 0.5f, zoneXZ.y)).AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.size = s.ZoneSize;
            zone.gameObject.AddComponent<DeliveryTrigger>();
            root.AddComponent<HouseDeliveryPoint>().Configure("", zone, root.transform.Find("DeliveryPoint"));

            // chimney smoke
            var smokeMat = PlayerBuilder.ParticleMaterial(PlayerBuilder.ParticleSoftMaterial, false);
            for (int i = 0; i < chimneys.Length; i++)
            {
                var go = BuildUtil.Child(root.transform, i == 0 ? "ChimneySmoke" : $"ChimneySmoke_{i + 1}", chimneys[i] + Vector3.up * 0.2f);
                ParticleFactory.ConfigureChimneySmoke(go.AddComponent<ParticleSystem>(), smokeMat);
            }

            // warm porch light by the door lantern
            AddPointLight(root.transform, "DoorLight", new Vector3(lanternX, 2.8f, s.WallD * 0.5f + 1.4f), DoorLightRange, 3f, true);

            return BuildUtil.SavePrefab(root, $"{HousesDir}/House_{s.Key}.prefab");
        }

        /// <summary>Counts Body vertices near the expected chimney top (-1 if the mesh is unreadable).</summary>
        static int ProbeChimney(GameObject model, Vector3 chimneyTop)
        {
            int count = 0;
            try
            {
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.name.Contains("Glow")) continue;
                    var m = mf.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var w = m.MultiplyPoint3x4(v);
                        if (Mathf.Abs(w.y - chimneyTop.y) < 0.35f && new Vector2(w.x - chimneyTop.x, w.z - chimneyTop.z).sqrMagnitude < 1.4f * 1.4f) count++;
                    }
                }
            }
            catch (System.Exception) { return -1; }
            return count;
        }

        // ------------------------------------------------------------------ environment prefabs
        static Dictionary<string, GameObject> BuildEnvironmentPrefabs()
        {
            var d = new Dictionary<string, GameObject>();
            void Add(string name, GameObject prefab) { if (prefab != null) d[name] = prefab; }

            Add("ChristmasTree_Snow", Tree("ChristmasTree_Snow", "tree-snow-a", 4f));
            Add("ChristmasTree_Snow_B", Tree("ChristmasTree_Snow_B", "tree-snow-b", 4f));
            Add("ChristmasTree_Snow_C", Tree("ChristmasTree_Snow_C", "tree-snow-c", 4f));
            Add("ChristmasTree_Decorated", Tree("ChristmasTree_Decorated", "tree-decorated-snow", 4f));
            Add("PlazaTree", PlazaTree());
            Add("StreetLamp", StreetLamp());
            Add("Snowman", Simple("Snowman", ("snowman-hat", Vector3.zero, 0f, 2.5f)));
            Add("Rocks", Simple("Rocks", ("rocks-medium", Vector3.zero, 0f, 2f), ("rocks-small", new Vector3(2.4f, 0f, 1.2f), 40f, 1.5f)));
            Add("Bench", Simple("Bench", ("bench", Vector3.zero, 0f, 2.5f)));
            Add("SnowPile", Simple("SnowPile", ("snow-pile", Vector3.zero, 0f, 3f)));
            Add("PresentPile", Simple("PresentPile",
                ("present-a-cube", new Vector3(0f, 0f, 0f), 10f, 2.5f),
                ("present-b-round", new Vector3(1.3f, 0f, 0.3f), 0f, 2.5f),
                ("present-a-rectangle", new Vector3(-0.6f, 0f, 1.2f), 35f, 2.5f),
                ("present-b-cube", new Vector3(0.5f, 0f, -1.2f), -20f, 2.2f),
                ("present-a-round", new Vector3(-1.3f, 0f, -0.4f), 0f, 2f)));
            return d;
        }

        static GameObject KenneyModel(string piece, Transform parent, Vector3 pos, float yaw, float scale, string name = "Model")
        {
            var src = BuildUtil.LoadModel($"{BuildUtil.KenneyDir}/{piece}.fbx");
            if (src == null) return null;
            var go = BuildUtil.Spawn(src, parent, pos, new Vector3(0f, yaw, 0f), scale, name);
            BuildUtil.RemoveColliders(go);
            BuildUtil.SetMaterial(go, BuildUtil.KenneyMaterial());
            SetStatic(go);
            return go;
        }

        static GameObject Tree(string prefabName, string piece, float scale)
        {
            var root = new GameObject(prefabName);
            var model = KenneyModel(piece, root.transform, Vector3.zero, 0f, scale);
            if (model == null) { Object.DestroyImmediate(root); return null; }
            AddCapsule(root, model, 0.22f, 0.5f);
            return BuildUtil.SavePrefab(root, $"{EnvDir}/{prefabName}.prefab");
        }

        static GameObject Simple(string prefabName, params (string piece, Vector3 pos, float yaw, float scale)[] parts)
        {
            var root = new GameObject(prefabName);
            int ok = 0;
            for (int i = 0; i < parts.Length; i++)
                if (KenneyModel(parts[i].piece, root.transform, parts[i].pos, parts[i].yaw, parts[i].scale, parts.Length == 1 ? "Model" : $"Model_{i + 1}") != null) ok++;
            if (ok == 0) { Object.DestroyImmediate(root); return null; }
            return BuildUtil.SavePrefab(root, $"{EnvDir}/{prefabName}.prefab");
        }

        static GameObject PlazaTree()
        {
            var root = new GameObject("PlazaTree");
            var model = KenneyModel("tree-decorated-snow", root.transform, Vector3.zero, 0f, 6.5f);
            if (model == null) { Object.DestroyImmediate(root); return null; }
            AddCapsule(root, model, 0.22f, 1.2f);
            var b = BuildUtil.RendererBounds(model);

            var starMat = BuildUtil.Material("M_StarGold", new Color(1f, 0.8f, 0.3f), null, new Color(1f, 0.72f, 0.2f) * 4f, 0.6f);
            var star = BuildUtil.Child(root.transform, "Star", new Vector3(0f, b.max.y + 0.6f, 0f));
            var renderers = new List<Renderer>();
            // 8-point star: two crossed square plates, doubled at 90 deg yaw so it reads from every side
            for (int i = 0; i < 4; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.name = $"StarPlate_{i + 1}";
                p.transform.SetParent(star.transform, false);
                p.transform.localRotation = Quaternion.Euler(0f, i >= 2 ? 90f : 0f, i % 2 == 0 ? 0f : 45f);
                p.transform.localScale = new Vector3(1.1f, 1.1f, 0.25f);
                var r = p.GetComponent<Renderer>();
                r.sharedMaterial = starMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                renderers.Add(r);
            }
            var tw = star.AddComponent<ChristmasLightsTwinkle>();
            tw.renderers = renderers.ToArray();
            tw.palette = new[] { new Color(1f, 0.78f, 0.25f) };
            tw.mode = ChristmasLightsTwinkle.TwinkleMode.Steady;
            tw.emissionIntensity = 4f;
            tw.minBrightness = 0.6f;
            tw.twinkleSpeed = 0.5f;
            var l = AddPointLight(star.transform, "StarLight", Vector3.zero, StarLightRange, 4f, false);
            l.color = new Color(1f, 0.82f, 0.5f);
            return BuildUtil.SavePrefab(root, $"{EnvDir}/PlazaTree.prefab");
        }

        static GameObject StreetLamp()
        {
            var root = new GameObject("StreetLamp");
            var model = KenneyModel("lantern", root.transform, Vector3.zero, 0f, 2.5f);
            if (model == null) { Object.DestroyImmediate(root); return null; }
            var b = BuildUtil.RendererBounds(model);
            var cap = root.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = 0.3f;
            cap.height = b.size.y;
            cap.center = new Vector3(0f, b.center.y, 0f);

            // lamp head sits in the top ~25% of the lantern post
            var headY = b.max.y - b.size.y * 0.16f;
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "Glow";
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(b.center.x, headY, b.center.z);
            glow.transform.localScale = Vector3.one * 0.45f;
            var gr = glow.GetComponent<Renderer>();
            gr.sharedMaterial = BuildUtil.Material("M_LampGlow", new Color(1f, 0.8f, 0.5f), null, WarmLight * 3f, 0f);
            gr.shadowCastingMode = ShadowCastingMode.Off;
            var light = AddPointLight(root.transform, "LampLight", glow.transform.localPosition, StreetLampRange, 3.8f, false);
            var fl = light.GetComponent<LightFlicker>();
            fl.emissiveRenderers = new[] { gr };
            fl.emissionColor = new Color(1f, 0.7f, 0.36f);
            fl.emissionIntensity = 3f;
            return BuildUtil.SavePrefab(root, $"{EnvDir}/StreetLamp.prefab");
        }

        // ------------------------------------------------------------------ terrain
        static float Height(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlatRadius, FlatRadius + 30f, r));
            if (t <= 0f) return 0f;
            float n = Mathf.PerlinNoise(x * 0.018f + 31.7f, z * 0.018f + 11.3f) * 0.7f
                    + Mathf.PerlinNoise(x * 0.05f + 5.1f, z * 0.05f + 9.4f) * 0.3f;
            float h = t * 1.5f * Mathf.Clamp01(n);
            // far rolling hills (r > 140 m, beyond the pine ring): rise gently towards the 1 km edge so the
            // ground meets the fog well before the mesh ends and the border is never seen from altitude.
            float far = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(140f, 450f, r));
            if (far > 0f)
            {
                float fn = Mathf.PerlinNoise(x * 0.006f + 3.3f, z * 0.006f + 47.1f) * 0.75f
                         + Mathf.PerlinNoise(x * 0.017f + 81.2f, z * 0.017f + 2.6f) * 0.25f;
                h += far * (6f + 22f * fn);
            }
            return h;
        }

        /// <summary>
        /// Snow ground split into chunks so each renderer is touched by few point lights (WebGL Forward: 4 per object).
        /// Village (|x|,|z| &lt;= 80): 20 m tiles; outside: coarse 140-160 m tiles out to the 1 km edge.
        /// Every chunk samples the same global 5 m lattice in world space (vertex = integer index * 5 m, chunk transform
        /// identity) with analytic normals from Height(), so shared edges are bit-identical and shade without seams.
        /// </summary>
        static int BuildTerrain(Transform environment)
        {
            BuildUtil.EnsureFolder(TerrainMeshDir);
            var mat = BuildUtil.Material("M_Snow", new Color(0.918f, 0.949f, 1f), null, null, 0.2f);
            var root = new GameObject("Terrain");
            root.transform.SetParent(environment, false);

            var used = new HashSet<string>();
            for (int cz = 0; cz < TerrainCoarseEdges.Length - 1; cz++)
            for (int cx = 0; cx < TerrainCoarseEdges.Length - 1; cx++)
            {
                float x0 = TerrainCoarseEdges[cx], x1 = TerrainCoarseEdges[cx + 1];
                float z0 = TerrainCoarseEdges[cz], z1 = TerrainCoarseEdges[cz + 1];
                bool village = x0 == -VillageHalf && x1 == VillageHalf && z0 == -VillageHalf && z1 == VillageHalf;
                if (!village)
                {
                    BuildTerrainChunk(root.transform, mat, x0, z0, x1, z1, used);
                    continue;
                }
                for (float tz = z0; tz < z1 - 0.01f; tz += VillageTile)
                for (float tx = x0; tx < x1 - 0.01f; tx += VillageTile)
                    BuildTerrainChunk(root.transform, mat, tx, tz, tx + VillageTile, tz + VillageTile, used);
            }

            // drop chunk meshes from an older layout
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { TerrainMeshDir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!used.Contains(p)) AssetDatabase.DeleteAsset(p);
            }
            SetStatic(root);
            return used.Count;
        }

        static void BuildTerrainChunk(Transform parent, Material mat, float x0, float z0, float x1, float z1, HashSet<string> used)
        {
            int ix0 = Mathf.RoundToInt(x0 / TerrainCell), iz0 = Mathf.RoundToInt(z0 / TerrainCell);
            int nx = Mathf.RoundToInt(x1 / TerrainCell) - ix0, nz = Mathf.RoundToInt(z1 / TerrainCell) - iz0;
            int vc = (nx + 1) * (nz + 1);
            var verts = new Vector3[vc];
            var normals = new Vector3[vc];
            var uvs = new Vector2[vc];
            var colors = new Color[vc];
            const float d = TerrainCell;
            for (int z = 0, i = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++, i++)
            {
                float px = (ix0 + x) * TerrainCell, pz = (iz0 + z) * TerrainCell;
                verts[i] = new Vector3(px, Height(px, pz), pz);
                float hx = Height(px + d, pz) - Height(px - d, pz);
                float hz = Height(px, pz + d) - Height(px, pz - d);
                normals[i] = new Vector3(-hx, 2f * d, -hz).normalized;
                uvs[i] = new Vector2(px, pz) / 10f;
                float c = Mathf.PerlinNoise(px * 0.03f + 70f, pz * 0.03f + 70f);
                colors[i] = Color.Lerp(new Color(0.86f, 0.92f, 1f), Color.white, c);
            }
            var tris = new int[nx * nz * 6];
            for (int z = 0, t = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + nx + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }

            string name = $"Chunk_{Mathf.RoundToInt(x0)}_{Mathf.RoundToInt(z0)}";
            string path = $"{TerrainMeshDir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.indexFormat = vc > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            used.Add(path);

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
        }
        // ------------------------------------------------------------------ helpers
        static bool InSpawnCorridor(Vector3 p, float margin) =>
            Mathf.Abs(p.x) < 8f + margin && p.z > -90f - margin && p.z < -45f + margin;

        static bool NearAny(Vector3 p, List<Vector3> pts, float dist)
        {
            foreach (var q in pts)
                if (new Vector2(p.x - q.x, p.z - q.z).sqrMagnitude < dist * dist) return true;
            return false;
        }

        static GameObject Place(Dictionary<string, GameObject> env, string key, Transform parent, Vector3 pos, Quaternion rot, float scale, string name)
        {
            if (!env.TryGetValue(key, out var prefab)) return null;
            return Place(prefab, parent, pos, rot, scale, name);
        }

        static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float scale, string name)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (go == null) return null;
            go.name = name;
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static Light AddPointLight(Transform parent, string name, Vector3 localPos, float range, float intensity, bool strongFlicker)
        {
            var go = BuildUtil.Child(parent, name, localPos);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = WarmLight;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            var f = go.AddComponent<LightFlicker>();
            f.targetLight = l;
            f.baseIntensity = intensity;
            f.dimColor = new Color(1f, 0.6f, 0.3f);
            f.brightColor = WarmLight;
            f.flickerAmount = strongFlicker ? 0.12f : 0.08f;
            return l;
        }

        static void AddCapsule(GameObject root, GameObject model, float radiusFrac, float minRadius)
        {
            var b = BuildUtil.RendererBounds(model);
            var c = root.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.radius = Mathf.Max(minRadius, Mathf.Min(b.size.x, b.size.z) * radiusFrac);
            c.height = Mathf.Max(b.size.y, c.radius * 2f);
            c.center = root.transform.InverseTransformPoint(b.center);
        }

        /// <summary>Batching/occlusion static on renderers' objects; skips objects with lights or particle systems.</summary>
        static void SetStatic(GameObject go)
        {
            if (go.GetComponent<Light>() == null && go.GetComponent<ParticleSystem>() == null)
                GameObjectUtility.SetStaticEditorFlags(go,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform c in go.transform) SetStatic(c.gameObject);
        }
    }
}
