using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VXR.EditorTools
{
    /// <summary>
    /// Import settings for everything exported from Blender into Assets/Environment/Hallway.
    /// Applied automatically on (re)import, so re-running the Blender export keeps them.
    /// </summary>
    public class HallwayImportSettings : AssetPostprocessor
    {
        const string Root = "Assets/Environment/Hallway/";
        const int QuestMaxTexture = 2048;

        const string StreetRoot = "Assets/Environment/Street/";
        static bool InHallway(string path) { var p = path.Replace('\\', '/'); return p.StartsWith(Root) || p.StartsWith(StreetRoot); }
        static bool InStreet(string path) => path.Replace('\\', '/').StartsWith(StreetRoot);
        static bool IsFx(string path) => System.IO.Path.GetFileName(path).StartsWith("FX_");

        void OnPreprocessModel()
        {
            if (!InHallway(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.bakeAxisConversion = true;
            mi.useFileScale = true;
            mi.preserveHierarchy = true;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            mi.indexFormat = ModelImporterIndexFormat.Auto;

            if (IsFx(assetPath))
            {
                mi.importAnimation = true;
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.animationCompression = ModelImporterAnimationCompression.Off;
            }
            else
            {
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                // UV2 for baked lightmaps (the street outside isn't lightmapped)
                mi.generateSecondaryUV = !InStreet(assetPath);
                mi.secondaryUVHardAngle = 88f;
                mi.secondaryUVPackMargin = 4f;
                mi.secondaryUVAngleDistortion = 8f;
                mi.secondaryUVAreaDistortion = 15f;
            }
        }

        // Make every clip in the FX files loop, matching the Cycles modifiers in Blender.
        void OnPreprocessAnimation()
        {
            if (!InHallway(assetPath) || !IsFx(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var c in clips)
            {
                c.loopTime = true;
                c.loopPose = false;
                c.name = System.IO.Path.GetFileNameWithoutExtension(assetPath) + "_Loop";
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!InHallway(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            string n = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (new[] { "normal", "_nrm", "nrm", "_norm", "_n" }.Any(k => n.Contains(k) && !n.Contains("nrml_ignore")) &&
                !n.EndsWith("_color"))
            {
                if (n.Contains("normal") || n.Contains("nrm") || n.EndsWith("_n") || n.Contains("_norm"))
                    ti.textureType = TextureImporterType.NormalMap;
            }
            if (n.Contains("cobweb") || n.Contains("alpha") || n.Contains("opacity") || n.Contains("grime"))
                ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 4096;

            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = QuestMaxTexture;
            android.format = ti.textureType == TextureImporterType.NormalMap
                ? TextureImporterFormat.ASTC_5x5
                : TextureImporterFormat.ASTC_6x6;
            android.compressionQuality = 50;
            ti.SetPlatformTextureSettings(android);
        }
    }
}
