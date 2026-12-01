using UnityEditor;
using UnityEngine;

namespace Shift.TacticalDuty.Editor
{
    internal sealed class TacticalDutyArtImport : AssetPostprocessor
    {
        private const string Root = "Assets/GameOff/Resources/Story/TacticalDuty/Art/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.spriteBorder = assetPath.StartsWith(Root + "Frames/", System.StringComparison.Ordinal)
                ? Vector4.one * 9 : Vector4.zero;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }
    }
}
