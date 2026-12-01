using UnityEditor;
using UnityEngine;

/// <summary>
/// 自动将 TheLastSHIFT_Cutscenes 目录下的所有 640x360 剧情 CG 与过场 UI 贴图按硬边像素规范导入 Unity：
/// - Sprite (2D and UI), Single, Point (no filter), Compression = None, MipMaps = Off
/// - Pixels Per Unit = 32, Full Rect, Pivot = Center
/// </summary>
public class ShiftCutsceneSpritePostprocessor : AssetPostprocessor
{
    private const string TargetFolderMarker = "TheLastSHIFT_Cutscenes";
    private const string CaseReturnFolder = "Assets/Resources/Cutscenes/CaseReturn/";

    private void OnPreprocessTexture()
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        string path = assetPath.Replace("\\", "/");
        bool caseReturn = path.StartsWith(CaseReturnFolder, System.StringComparison.Ordinal);
        if (!caseReturn && !path.Contains(TargetFolderMarker)) return;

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
        if (caseReturn) importer.maxTextureSize = 4096;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spritePivot = new Vector2(0.5f, 0.5f);
        importer.SetTextureSettings(settings);
    }
}
