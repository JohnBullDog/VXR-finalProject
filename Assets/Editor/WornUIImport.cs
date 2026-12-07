using UnityEditor;
using UnityEngine;

namespace VXR.EditorTools
{
    /// <summary>
    /// Import settings for the worn-tech UI textures (Assets/Resources/WornUI, made by Tools/MakeWornUI.py): sprites,
    /// with 9-slice borders so the frames and bevels keep their size however big the panel or button is.
    /// </summary>
    class WornUIImport : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/WornUI/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 1024;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            var name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            ti.wrapMode = name == "Hazard" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            float b = name switch { "Panel" => 112, "Button" => 40, "Track" => 16, "Fill" => 6, _ => 0 };
            ti.spriteBorder = new Vector4(b, b, b, b);
        }
    }
}
