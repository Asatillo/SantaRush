using UnityEditor;
using UnityEngine;

namespace SantaRush.Presentation.Editor
{
    /// <summary>Import settings for world models and audio: metre scale, no imported cameras/lights, material remaps.</summary>
    public static class ModelImportSetup
    {
        public const int MaxTextureSize = 1024;
        private static readonly string[] ModelFolders = { BuildUtil.KenneyDir, BuildUtil.GeneratedArtDir, "Assets/Art/Characters" };

        public static void Apply()
        {
            var kenney = BuildUtil.KenneyMaterial();
            var santaTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Santa/Santa_Albedo.png");
            var remap = new System.Collections.Generic.Dictionary<string, Material>
            {
                { "Kenney", kenney },
                { "colormap", kenney },
                { "Santa", BuildUtil.Material("M_Santa", Color.white, santaTex, null, 0.1f) },
                { "WindowGlow", BuildUtil.Material("M_WindowGlow", new Color(1f, 0.75f, 0.4f), null, new Color(1f, 0.62f, 0.22f) * 3.5f, 0f) },
                { "SleighRed", BuildUtil.Material("M_SleighRed", new Color(0.72f, 0.06f, 0.08f), null, null, 0.45f) },
                { "SleighGold", BuildUtil.Material("M_SleighGold", new Color(0.95f, 0.72f, 0.25f), null, new Color(0.25f, 0.17f, 0.04f), 0.6f) },
                { "SleighDark", BuildUtil.Material("M_SleighDark", new Color(0.18f, 0.1f, 0.08f), null, null, 0.2f) },
                { "SackBrown", BuildUtil.Material("M_SackBrown", new Color(0.55f, 0.38f, 0.22f), null, null, 0.05f) },
                { "NoseRed", BuildUtil.Material("M_NoseRed", new Color(1f, 0.1f, 0.08f), null, new Color(1f, 0.05f, 0.03f) * 2.5f, 0.5f) },
            };

            foreach (var guid in AssetDatabase.FindAssets("t:Model", ModelFolders))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter mi) continue;
                mi.globalScale = 1f;
                mi.useFileScale = true;
                mi.importCameras = false;
                mi.importLights = false;
                mi.addCollider = false;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                foreach (var id in mi.GetExternalObjectMap().Keys) if (id.type == typeof(Material)) mi.RemoveRemap(id);
                foreach (var kv in remap)
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                mi.SaveAndReimport();
            }

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { BuildUtil.AudioDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not AudioImporter ai) continue;
                var s = ai.defaultSampleSettings;
                var isMusic = path.Contains("/Music/");
                s.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = isMusic ? 0.5f : 0.7f;
                ai.defaultSampleSettings = s;
                ai.forceToMono = !isMusic;
                ai.loadInBackground = isMusic;
                ai.SaveAndReimport();
            }
            // WebGL budget (Devin Arcade): every world/UI texture <= 1024 px.
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art", "Assets/UI", "Assets/Environment" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                if (ti.maxTextureSize <= MaxTextureSize) continue;
                ti.maxTextureSize = Mathf.Min(ti.maxTextureSize, MaxTextureSize);
                ti.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }
    }
}
