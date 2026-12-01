using UnityEditor;
using UnityEngine;

/// <summary>
/// 自动将 TheLastSHIFT_UI 目录下的所有像素 UI 贴图按硬边像素规范导入 Unity：
/// - Sprite (2D and UI), Single, Point (no filter), Compression = None, MipMaps = Off
/// - Pixels Per Unit = 32, Full Rect, Pivot = Center
/// </summary>
public class ShiftUISpritePostprocessor : AssetPostprocessor
{
    private const string TargetFolderMarker = "TheLastSHIFT_UI";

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
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spritePivot = new Vector2(0.5f, 0.5f);
        importer.SetTextureSettings(settings);
    }
}
