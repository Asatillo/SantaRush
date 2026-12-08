using System.IO;
using UnityEditor;
using UnityEngine;

namespace SantaRush.Presentation.Editor
{
    /// <summary>Shared helpers for the world/presentation builders (materials, folders, prefabs).</summary>
    public static class BuildUtil
    {
        public const string KenneyDir = "Assets/Art/Kenney/HolidayKit";
        public const string GeneratedArtDir = "Assets/Art/Generated";
        public const string MaterialsDir = "Assets/Materials";
        public const string PrefabsDir = "Assets/Prefabs";
        public const string EnvironmentDir = "Assets/Environment";
        public const string AudioDir = "Assets/Audio";
        public const string UIDir = "Assets/UI";
        public const string MainScenePath = "Assets/Scenes/Main.unity";

        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";
        public const string ParticlesUnlitShader = "Universal Render Pipeline/Particles/Unlit";

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Loads or creates a material asset at Assets/Materials/{name}.mat and (re)applies the given settings.</summary>
        public static Material Material(string name, Color color, Texture texture = null, Color? emission = null,
            float smoothness = 0.1f, string shader = LitShader)
        {
            EnsureFolder(MaterialsDir);
            var path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader) ?? Shader.Find(LitShader);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh) mat.shader = sh;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (texture != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Shared URP Lit material for every Kenney Holiday Kit mesh (single colormap atlas).</summary>
        public static Material KenneyMaterial()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KenneyDir}/Textures/colormap.png");
            return Material("M_KenneyColormap", Color.white, tex, null, 0.15f);
        }

        public static GameObject LoadModel(string assetPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (go == null) Debug.LogError($"[WorldBuild] Missing model: {assetPath}");
            return go;
        }

        /// <summary>Instantiates a model (as a prefab instance link when possible) under parent.</summary>
        public static GameObject Spawn(GameObject source, Transform parent, Vector3 localPos, Vector3 localEuler,
            float uniformScale = 1f, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            if (go == null) go = Object.Instantiate(source, parent);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = Vector3.one * uniformScale;
            if (name != null) go.name = name;
            return go;
        }

        public static void SetMaterial(GameObject root, Material mat)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        public static void RemoveColliders(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }

        public static GameObject Child(Transform parent, string name, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        /// <summary>Saves root as a prefab asset (overwriting) and destroys the temporary scene object.</summary>
        public static GameObject SavePrefab(GameObject root, string assetPath, bool destroySource = true)
        {
            EnsureFolder(Path.GetDirectoryName(assetPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, assetPath);
            if (destroySource) Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>World-space bounds of all renderers under root.</summary>
        public static Bounds RendererBounds(GameObject root)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
