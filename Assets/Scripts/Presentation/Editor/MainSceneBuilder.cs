using SantaRush.Gameplay;
using SantaRush.Presentation.Editor.Builders;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SantaRush.Presentation.Editor
{
    /// <summary>
    /// Builds every world/presentation asset and (re)creates Assets/Scenes/Main.unity.
    /// Menu: SantaRush/World/Build Main Scene. Batch: -executeMethod SantaRush.Presentation.Editor.MainSceneBuilder.BuildAllBatch
    /// </summary>
    public static class MainSceneBuilder
    {
        [MenuItem("SantaRush/World/Build Main Scene")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            ModelImportSetup.Apply();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var environment = new GameObject("Environment").transform;
            VillageBuilder.Build(environment);

            var player = PlayerBuilder.Build();

            var cameraGo = new GameObject("Camera", typeof(UnityEngine.Camera), typeof(AudioListener));
            cameraGo.tag = "MainCamera";
            var cam = cameraGo.GetComponent<UnityEngine.Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 60f;
            var chase = cameraGo.AddComponent<ChaseCamera>();
            chase.target = player.transform;
            var camTarget = player.transform.Find("PlayerVisual/Attach_CameraTarget");
            chase.lookTarget = camTarget != null ? camTarget : player.transform;
            cameraGo.AddComponent<ChaseCameraPlayerBinder>();
            cameraGo.transform.position = player.transform.position + new Vector3(0f, 6f, -14f);
            cameraGo.transform.LookAt(player.transform);

            var lighting = new GameObject("Lighting").transform;
            AtmosphereBuilder.BuildLighting(lighting, cam);
            AtmosphereBuilder.BuildSnow(environment, cameraGo.transform);
            var effects = new GameObject("Effects").transform;
            AtmosphereBuilder.BuildEffects(effects, player);

            var audio = new GameObject("Audio").transform;
            UIBuilder.BuildAudio(audio);

            var gameSystems = new GameObject("GameSystems").transform;
            var manager = BuildUtil.Child(gameSystems, "GameManager").AddComponent<GameManager>();
            var managerSo = new SerializedObject(manager);
            managerSo.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
            managerSo.FindProperty("inputActions").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(PlayerBuilder.InputActionsPath);
            managerSo.FindProperty("startInMainMenu").boolValue = true;
            managerSo.ApplyModifiedPropertiesWithoutUndo();

            var ui = new GameObject("UI").transform;
            UIBuilder.BuildUI(ui);

            EditorSceneManager.MarkSceneDirty(scene);
            BuildUtil.EnsureFolder("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, BuildUtil.MainScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[WorldBuild] Main scene built: " + BuildUtil.MainScenePath);
        }

        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
