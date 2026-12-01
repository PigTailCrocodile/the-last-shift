using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 自动将 DispatchArchiveRoom 目录下的成品像素 PNG 按硬边像素规范导入 Unity：
/// - Sprite (2D and UI), Single, Point (no filter), Compression = None, MipMaps = Off
/// - Pixels Per Unit = 32, Full Rect
/// - 地面散落纸张使用 Center Pivot，其余立式设施使用 BottomCenter Pivot
/// </summary>
public class DispatchArchiveSpritePostprocessor : AssetPostprocessor
{
    private const string TargetFolderMarker = "DispatchArchiveRoom";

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

        string fileName = Path.GetFileName(assetPath).ToLowerInvariant();
        if (fileName.Contains("scattered_papers"))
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
