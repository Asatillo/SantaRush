using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SantaRush.Presentation.Editor
{
    /// <summary>
    /// Visual QA: renders Main.unity from fixed viewpoints (and with each UI screen visible) to PNG files.
    /// Batch: -executeMethod SantaRush.Presentation.Editor.WorldQA.CaptureBatch -qaOut &lt;folder&gt;
    /// </summary>
    public static class WorldQA
    {
        private const int Width = 1600, Height = 900;

        [MenuItem("SantaRush/World/Capture QA Screenshots")]
        public static void Capture() => Capture(Path.GetFullPath("Temp/WorldQA"));

        public static void CaptureBatch()
        {
            var args = System.Environment.GetCommandLineArgs();
            var outDir = Path.GetFullPath("Temp/WorldQA");
            for (var i = 0; i < args.Length - 1; i++) if (args[i] == "-qaOut") outDir = args[i + 1];
            try { Capture(outDir); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void Capture(string outDir)
        {
            Directory.CreateDirectory(outDir);
            EditorSceneManager.OpenScene(BuildUtil.MainScenePath, OpenSceneMode.Single);
            var cam = UnityEngine.Camera.main;
            if (cam == null) throw new System.Exception("No MainCamera in Main.unity");
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.Simulate(6f, true, true);

            var player = GameObject.FindWithTag("Player");
            var p = player != null ? player.transform.position : Vector3.zero;
            var canvas = Object.FindFirstObjectByType<Canvas>();
            var groups = canvas != null ? canvas.GetComponentsInChildren<CanvasGroup>(true) : new CanvasGroup[0];

            SetUI(groups, null);
            Shot(cam, outDir, "01_chase_spawn", p + new Vector3(0f, 6f, -14f), p + new Vector3(0f, 1f, 6f));
            Shot(cam, outDir, "02_overview", new Vector3(-70f, 55f, -95f), new Vector3(0f, 0f, 0f));
            Shot(cam, outDir, "03_village_flyover", new Vector3(0f, 22f, -55f), new Vector3(0f, 8f, 0f));
            Shot(cam, outDir, "04_house_closeup", new Vector3(14f, 14f, -60f), new Vector3(0f, 7f, -37f));
            Shot(cam, outDir, "05_topdown", new Vector3(0f, 140f, -1f), Vector3.zero);
            Shot(cam, outDir, "06_plaza_street", new Vector3(-10f, 3f, -22f), new Vector3(0f, 6f, 0f));
            Shot(cam, outDir, "07_player_closeup", p + new Vector3(5f, 2.5f, 7f), p + new Vector3(0f, 0.5f, 1.5f));

            if (canvas != null)
            {
                var mode = canvas.renderMode;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                foreach (var name in new[] { "MainMenu", "GameplayHUD", "ResultsScreen", "PausePanel" })
                {
                    SetUI(groups, name);
                    Shot(cam, outDir, "ui_" + name, p + new Vector3(0f, 6f, -14f), p + new Vector3(0f, 1f, 6f));
                }
                canvas.renderMode = mode;
            }
            Debug.Log("[WorldQA] Screenshots written to " + outDir);
        }

        private static void SetUI(CanvasGroup[] groups, string visible)
        {
            foreach (var g in groups)
            {
                var on = visible != null && (g.name == visible || (visible == "PausePanel" && g.name == "GameplayHUD"));
                g.alpha = on ? 1f : 0f;
            }
            Canvas.ForceUpdateCanvases();
        }

        private static void Shot(UnityEngine.Camera cam, string dir, string name, Vector3 pos, Vector3 lookAt)
        {
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos, Vector3.up));
            var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = active;
            cam.targetTexture = prev;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
