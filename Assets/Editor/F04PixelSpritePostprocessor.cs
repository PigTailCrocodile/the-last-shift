using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 自动将 F04_DieselGenerator 目录下的所有像素 PNG（含墙地砖与13件设施）按硬边像素规范导入 Unity：
/// - Sprite (2D and UI), Single, Point (no filter), Compression = None, MipMaps = Off
/// - Pixels Per Unit = 32 (1 tile = 32x32 px = 1 Unity Unit), Full Rect
/// - 墙地砖、油污滩、电缆盘使用 Center Pivot；其余立式设备与油桶使用 Bottom Center Pivot
/// </summary>
public class F04PixelSpritePostprocessor : AssetPostprocessor
{
    private const string TargetFolderMarker = "F04_DieselGenerator";

    private void OnPreprocessTexture()
    {
        if (string.IsNullOrEmpty(assetPath) || !assetPath.Replace("\\", "/").Contains(TargetFolderMarker))
            return;

        var importer = assetImporter as TextureImporter;
        if (importer == null)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 32f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;

        string pathNorm = assetPath.Replace("\\", "/").ToLowerInvariant();
        string fileName = Path.GetFileName(pathNorm);
        if (pathNorm.Contains("/tiles/") || fileName.Contains("puddle") || fileName.Contains("cable_coil"))
        {
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
        }
        else
        {
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            settings.spritePivot = new Vector2(0.5f, 0.0f);
        }

        importer.SetTextureSettings(settings);
    }
}
