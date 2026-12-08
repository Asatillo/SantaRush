using System;
using System.Collections.Generic;
using System.IO;
using SantaRush.Core;
using SantaRush.Gameplay;
using SantaRush.Gameplay.DebugTools;
using SantaRush.Interfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SantaRush.Gameplay.Editor
{
    public static class GrayboxBuilder
    {
        private const string MaterialsFolder = "Assets/Prefabs/Gameplay/Materials";
        private const string HousePrefabPath = "Assets/Prefabs/Gameplay/House_Graybox.prefab";
        private const string SantaPrefabPath = "Assets/Prefabs/Gameplay/Santa_Graybox.prefab";
        private const string ScenePath = "Assets/Scenes/Gameplay_Graybox.unity";
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";
        private const float HouseHighestLocalY = 10.2f;
        private const float ZoneHalfHeight = 2f;

        [MenuItem("SantaRush/Build Graybox")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("Graybox build cancelled");
                return;
            }

            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Prefabs/Gameplay");
            EnsureFolder(MaterialsFolder);

            var materials = BuildMaterials();
            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
                throw new InvalidOperationException($"Missing input actions asset at {InputActionsPath}.");

            var housePrefab = BuildHousePrefab(materials);
            var santaPrefab = BuildSantaPrefab(materials.Sleigh, inputActions);
            BuildScene(housePrefab, santaPrefab, inputActions);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Graybox built: {ScenePath}");
        }

        public static void CaptureScreenshots()
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var cameraObject = GameObject.Find("GrayboxCamera");
            if (cameraObject == null)
                throw new InvalidOperationException("GrayboxCamera was not found in the graybox scene.");
            var camera = cameraObject.GetComponent<Camera>();
            var playerObject = GameObject.FindWithTag("Player");
            if (camera == null || playerObject == null)
                throw new InvalidOperationException("The graybox camera or player is missing.");

            var player = playerObject.transform;
            camera.transform.position = player.position - player.forward * 19f + Vector3.up * 9f;
            camera.transform.LookAt(player.position + Vector3.up * 2f);
            Capture(camera, ScreenshotPath("spawn.png"));

            var houseObjects = GameObject.FindGameObjectsWithTag("Untagged");
            var bounds = new Bounds(Vector3.zero, Vector3.one);
            var foundHouse = false;
            foreach (var houseObject in houseObjects)
            {
                if (!houseObject.name.StartsWith("house_", StringComparison.Ordinal))
                    continue;
                var renderers = houseObject.GetComponentsInChildren<Renderer>();
                foreach (var renderer in renderers)
                {
                    if (!foundHouse)
                    {
                        bounds = renderer.bounds;
                        foundHouse = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            if (!foundHouse)
                bounds = new Bounds(Vector3.zero, new Vector3(100f, 10f, 100f));
            camera.transform.position = bounds.center + Vector3.up * 125f + Vector3.back * 38f;
            camera.transform.LookAt(bounds.center);
            Capture(camera, ScreenshotPath("overview.png"));

            var house = GameObject.Find("house_03");
            var deliveryZone = house != null ? house.transform.Find("DeliveryZone") : null;
            if (deliveryZone == null)
                throw new InvalidOperationException("DeliveryZone on house_03 was not found in the graybox scene.");
            var target = player.position + Vector3.up;
            var direction = (target - deliveryZone.position).normalized;
            camera.transform.position = deliveryZone.position - direction * 10f;
            camera.transform.LookAt(target);
            camera.fieldOfView = 35f;
            Capture(camera, ScreenshotPath("delivery-zone.png"));
            Debug.Log("Graybox screenshots captured.");
        }

        private static MaterialSet BuildMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("Universal Render Pipeline/Lit shader was not found.");

            return new MaterialSet
            {
                Snow = CreateMaterial("Assets/Prefabs/Gameplay/Materials/M_Snow.mat", shader, new Color(0.78f, 0.9f, 1f)),
                Walls = CreateMaterial("Assets/Prefabs/Gameplay/Materials/M_HouseWalls.mat", shader, new Color(0.72f, 0.37f, 0.22f)),
                Roof = CreateMaterial("Assets/Prefabs/Gameplay/Materials/M_Roof.mat", shader, new Color(0.18f, 0.25f, 0.42f)),
                Sleigh = CreateMaterial("Assets/Prefabs/Gameplay/Materials/M_Sleigh.mat", shader, new Color(0.75f, 0.1f, 0.12f)),
                Trigger = CreateMaterial("Assets/Prefabs/Gameplay/Materials/M_Trigger.mat", shader, new Color(0.15f, 0.8f, 1f, 0.14f), true)
            };
        }

        private static Material CreateMaterial(string path, Shader shader, Color color, bool transparent = false)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.name = Path.GetFileNameWithoutExtension(path);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            material.renderQueue = transparent ? (int)UnityEngine.Rendering.RenderQueue.Transparent : -1;
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            if (transparent)
            {
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            else
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject BuildHousePrefab(MaterialSet materials)
        {
            var root = new GameObject("House_Graybox");
            CreateCube("Walls", root.transform, new Vector3(0f, 3f, 0f), new Vector3(8f, 6f, 8f), Quaternion.identity, materials.Walls, true);
            var roofAngle = Mathf.Atan2(3f, 4f) * Mathf.Rad2Deg;
            CreateCube("RoofLeft", root.transform, new Vector3(-2f, 7.5f, 0f), new Vector3(5f, 0.5f, 8.4f), Quaternion.Euler(0f, 0f, roofAngle), materials.Roof, true);
            CreateCube("RoofRight", root.transform, new Vector3(2f, 7.5f, 0f), new Vector3(5f, 0.5f, 8.4f), Quaternion.Euler(0f, 0f, -roofAngle), materials.Roof, true);
            CreateCube("Chimney", root.transform, new Vector3(2.6f, 8.8f, 0f), new Vector3(1.4f, 2.8f, 1.4f), Quaternion.identity, materials.Walls, true);

            var zone = new GameObject("DeliveryZone");
            zone.transform.SetParent(root.transform, false);
            zone.transform.localPosition = new Vector3(0f, HouseHighestLocalY + 1f + ZoneHalfHeight, 0f);
            var triggerCollider = zone.AddComponent<BoxCollider>();
            triggerCollider.size = new Vector3(6f, 4f, 6f);
            triggerCollider.isTrigger = true;
            zone.AddComponent<DeliveryTrigger>();
            var zoneVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            zoneVisual.name = "ZoneVisual";
            zoneVisual.transform.SetParent(zone.transform, false);
            zoneVisual.transform.localScale = triggerCollider.size;
            var zoneRenderer = zoneVisual.GetComponent<MeshRenderer>();
            zoneRenderer.sharedMaterial = materials.Trigger;
            zoneRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            zoneRenderer.receiveShadows = false;
            UnityEngine.Object.DestroyImmediate(zoneVisual.GetComponent<Collider>());

            var deliveryPoint = new GameObject("DeliveryPoint");
            deliveryPoint.transform.SetParent(root.transform, false);
            deliveryPoint.transform.localPosition = new Vector3(0f, HouseHighestLocalY + 0.5f, 0f);

            var house = root.AddComponent<HouseDeliveryPoint>();
            house.Configure("graybox-house", triggerCollider, deliveryPoint.transform);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, HousePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildSantaPrefab(Material sleighMaterial, InputActionAsset inputActions)
        {
            var root = new GameObject("Santa_Graybox");
            root.tag = "Player";
            var body = root.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0f;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = 1.2f;
            capsule.height = 3f;

            var bankPivot = new GameObject("BankPivot").transform;
            bankPivot.SetParent(root.transform, false);
            var sleigh = CreateCube("Sleigh", bankPivot, new Vector3(0f, 0f, 0f), new Vector3(3f, 0.8f, 5f), Quaternion.identity, sleighMaterial, false);
            CreateCube("ReindeerLeft", bankPivot, new Vector3(-1.7f, 0.35f, 2.5f), new Vector3(0.8f, 0.9f, 2.1f), Quaternion.identity, sleighMaterial, false);
            CreateCube("ReindeerRight", bankPivot, new Vector3(1.7f, 0.35f, 2.5f), new Vector3(0.8f, 0.9f, 2.1f), Quaternion.identity, sleighMaterial, false);
            UnityEngine.Object.DestroyImmediate(sleigh.GetComponent<Collider>());

            var controller = root.AddComponent<PlayerController>();
            var controllerSerialized = new SerializedObject(controller);
            controllerSerialized.FindProperty("bankPivot").objectReferenceValue = bankPivot;
            controllerSerialized.ApplyModifiedPropertiesWithoutUndo();

            var flightInput = root.AddComponent<FlightInput>();
            var inputSerialized = new SerializedObject(flightInput);
            inputSerialized.FindProperty("inputActions").objectReferenceValue = inputActions;
            inputSerialized.ApplyModifiedPropertiesWithoutUndo();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, SantaPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildScene(GameObject housePrefab, GameObject santaPrefab, InputActionAsset inputActions)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var snow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            snow.name = "SnowGround";
            snow.transform.position = new Vector3(0f, -0.5f, 0f);
            snow.transform.localScale = new Vector3(300f, 1f, 300f);
            snow.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/Gameplay/Materials/M_Snow.mat");

            var positions = new[]
            {
                new Vector3(-66f, 0f, -28f),
                new Vector3(-45f, 0.2f, 30f),
                new Vector3(-20f, 0f, -48f),
                new Vector3(8f, 0.3f, 4f),
                new Vector3(32f, 0f, 50f),
                new Vector3(58f, 0.4f, -24f),
                new Vector3(70f, 0f, 20f),
                new Vector3(4f, 0.1f, 67f)
            };
            var scales = new[]
            {
                new Vector3(1f, 1f, 1f),
                new Vector3(0.9f, 1.1f, 1f),
                new Vector3(1.1f, 0.95f, 1.05f),
                new Vector3(1f, 1.15f, 0.9f),
                new Vector3(1.05f, 1f, 1.1f),
                new Vector3(0.95f, 1.08f, 1f),
                new Vector3(1.1f, 1.05f, 0.95f),
                new Vector3(1f, 0.9f, 1.05f)
            };
            var rotations = new[] { 0f, 24f, 52f, 86f, 132f, 177f, 226f, 285f };
            var houses = new List<HouseDeliveryPoint>(positions.Length);
            for (var i = 0; i < positions.Length; i++)
            {
                var houseObject = (GameObject)PrefabUtility.InstantiatePrefab(housePrefab, scene);
                houseObject.name = $"house_{i + 1:00}";
                houseObject.transform.SetPositionAndRotation(positions[i], Quaternion.Euler(0f, rotations[i], 0f));
                houseObject.transform.localScale = scales[i];

                var deliveryZone = houseObject.transform.Find("DeliveryZone");
                deliveryZone.localPosition = new Vector3(
                    0f,
                    HouseHighestLocalY + ZoneHalfHeight + 1f / houseObject.transform.localScale.y,
                    0f);
                var deliveryPoint = houseObject.transform.Find("DeliveryPoint");
                deliveryPoint.localPosition = new Vector3(0f, HouseHighestLocalY + 0.5f, 0f);

                var house = houseObject.GetComponent<HouseDeliveryPoint>();
                house.Configure($"house_{i + 1:00}", deliveryZone.GetComponent<BoxCollider>(), deliveryPoint);
                houses.Add(house);
            }

            var santa = (GameObject)PrefabUtility.InstantiatePrefab(santaPrefab, scene);
            santa.name = "Santa";
            santa.transform.SetPositionAndRotation(new Vector3(0f, 20f, -70f), Quaternion.identity);

            var lightObject = new GameObject("Directional Light");
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.92f, 0.82f);

            var cameraObject = new GameObject("GrayboxCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 29f, -89f);
            cameraObject.transform.LookAt(new Vector3(0f, 22f, -70f));
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 65f;
            camera.farClipPlane = 500f;
            camera.clearFlags = CameraClearFlags.Skybox;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<GrayboxFollowCamera>();
            cameraObject.AddComponent<GameplayDebugHud>();

            var managerObject = new GameObject("GameManager");
            var manager = managerObject.AddComponent<GameManager>();
            var managerSerialized = new SerializedObject(manager);
            managerSerialized.FindProperty("player").objectReferenceValue = santa.GetComponent<PlayerController>();
            managerSerialized.FindProperty("inputActions").objectReferenceValue = inputActions;
            managerSerialized.FindProperty("startInMainMenu").boolValue = false;
            var housesProperty = managerSerialized.FindProperty("houses");
            housesProperty.arraySize = houses.Count;
            for (var i = 0; i < houses.Count; i++)
                housesProperty.GetArrayElementAtIndex(i).objectReferenceValue = houses[i];
            managerSerialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureBuildSettingsScene(ScenePath);
        }

        private static GameObject CreateCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material, bool solidCollider)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localRotation = localRotation;
            cube.transform.localScale = localScale;
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!solidCollider)
                UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
            return cube;
        }

        private static void EnsureBuildSettingsScene(string path)
        {
            var existingScenes = EditorBuildSettings.scenes;
            var scenes = new List<EditorBuildSettingsScene>();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) != null)
                scenes.Add(GetOrCreateBuildSettingsScene(MainScenePath, existingScenes));
            scenes.Add(GetOrCreateBuildSettingsScene(path, existingScenes));
            foreach (var scene in existingScenes)
            {
                if (!string.Equals(scene.path, MainScenePath, StringComparison.Ordinal) &&
                    !string.Equals(scene.path, path, StringComparison.Ordinal))
                    scenes.Add(scene);
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static EditorBuildSettingsScene GetOrCreateBuildSettingsScene(string path, EditorBuildSettingsScene[] existingScenes)
        {
            foreach (var scene in existingScenes)
            {
                if (string.Equals(scene.path, path, StringComparison.Ordinal))
                    return new EditorBuildSettingsScene(path, scene.enabled);
            }

            return new EditorBuildSettingsScene(path, true);
        }

        private static void Capture(Camera camera, string path)
        {
            const int width = 1280;
            const int height = 720;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                RenderTexture.active = target;
                camera.Render();
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                image.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static string ScreenshotPath(string filename)
        {
            var root = Directory.Exists("/out")
                ? "/out/shots"
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "unity-verify", "shots");
            return Path.Combine(root, filename);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private sealed class MaterialSet
        {
            public Material Snow;
            public Material Walls;
            public Material Roof;
            public Material Sleigh;
            public Material Trigger;
        }
    }
}
