using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 自动将 MeterRoom 目录下的像素 PNG（含 4 张原图墙地砖与 10 件设施）按硬边像素规范导入 Unity：
/// - Sprite (2D and UI), Single, Point (no filter), Compression = None, MipMaps = Off
/// - Pixels Per Unit = 32 (1 tile = 32x32 px = 1 Unity Unit), Full Rect
/// - 墙地砖、地面线槽、积水滩、挂墙表箱/分电箱使用 Center Pivot；其余落地立式设备使用 BottomCenter Pivot
/// </summary>
public class MeterRoomPixelSpritePostprocessor : AssetPostprocessor
{
    private const string TargetFolderMarker = "MeterRoom";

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
        if (pathNorm.Contains("/tiles/")
            || fileName.Contains("puddle")
            || fileName.Contains("cable_tray")
            || fileName.Contains("gauge_panel_wall")
            || fileName.Contains("breaker_box_small"))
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
