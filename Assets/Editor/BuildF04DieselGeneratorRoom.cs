using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class BuildF04DieselGeneratorRoom
{
    private const string RoomName = "Room_F04_DieselGenerator";
    private const string SourceFolder = "Assets/Art/Rooms/F04_DieselGenerator";
    public const string PrefabPath = "Assets/Prefabs/Rooms/" + RoomName + ".prefab";
    private const int PixelsPerUnit = 32;

    [DataContract]
    private sealed class RoomLayout
    {
        [DataMember(Name = "floor_tiles_size")] public int[] FloorSize;
        [DataMember(Name = "back_wall_rows")] public int WallRows;
        [DataMember(Name = "tile_size_px")] public int TileSize;
        [DataMember(Name = "unity_ppu")] public int PixelsPerUnit;
        [DataMember(Name = "floor_tile_grid_top_to_bottom")] public string[][] Floor;
        [DataMember(Name = "wall_tile_grid_top_to_bottom")] public string[][] Walls;
        [DataMember(Name = "instances")] public Placement[] Instances;
    }

    [DataContract]
    private sealed class Placement
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "sprite")] public string SpriteName;
        [DataMember(Name = "sorting_layer")] public string Layer;
        [DataMember(Name = "sorting_order")] public int Order;
        [DataMember(Name = "pivot")] public string Pivot;
        [DataMember(Name = "flip_x")] public bool FlipX;
        [DataMember(Name = "unity_world_pos")] public float[] Position;
    }

    [MenuItem("Tools/F04/Build Diesel Generator Room")]
    public static void BuildFromMenu()
    {
        var prefab = Build();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
    }

    public static GameObject Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build the F04 prefab in Edit Mode.");

        string layoutPath = Path.Combine(Application.dataPath, "Art/Rooms/F04_DieselGenerator/room_layout.json");
        var serializer = new DataContractJsonSerializer(typeof(RoomLayout));
        RoomLayout layout;
        using (var stream = File.OpenRead(layoutPath))
            layout = (RoomLayout)serializer.ReadObject(stream);

        if (layout?.FloorSize == null || layout.FloorSize.Length != 2 ||
            layout.FloorSize[0] != 20 || layout.FloorSize[1] != 14 || layout.WallRows != 2 ||
            layout.TileSize != PixelsPerUnit || layout.PixelsPerUnit != PixelsPerUnit ||
            layout.Instances == null || layout.Instances.Length == 0)
            throw new InvalidDataException("Expected the F04 20×14 floor, two back-wall rows and 32-pixel tiles.");

        int width = layout.FloorSize[0];
        int height = layout.FloorSize[1];
        var sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        ValidateGrid(layout.Floor, width, height, sprites);
        ValidateGrid(layout.Walls, width, layout.WallRows, sprites);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in layout.Instances)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id) ||
                item.Position?.Length != 2 || !Array.TrueForAll(item.Position, IsFinite) ||
                (item.Layer != "Props" && item.Layer != "FloorDecals"))
                throw new InvalidDataException("Invalid or duplicate F04 placement.");

            string path = AssetPath("Sprites", item.SpriteName);
            bool flat = item.Layer == "FloorDecals" || item.SpriteName == "cable_coil.png";
            string pivot = flat ? "Center" : "BottomCenter";
            if (item.Pivot != pivot)
                throw new InvalidDataException($"Unexpected pivot for {item.Id}. Expected {pivot}.");
            if (!sprites.ContainsKey(path))
                sprites.Add(path, LoadSprite(path, flat));
        }

        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null && (existing.name != RoomName || existing.GetComponent<Grid>() == null ||
            existing.transform.Find("Floor") == null || existing.transform.Find("BackWalls") == null ||
            existing.transform.Find("Props") == null))
            throw new InvalidOperationException("The requested path already holds a different prefab.");

        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "Rooms");
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject(RoomName);
            SceneManager.MoveGameObjectToScene(root, preview);
            root.AddComponent<Grid>().cellSize = Vector3.one;

            var tiles = new Dictionary<string, Tile>(StringComparer.Ordinal);
            BuildTilemap(root.transform, "Floor", layout.Floor, height - 1, -100, sprites, tiles);
            BuildTilemap(root.transform, "BackWalls", layout.Walls, height + layout.WallRows - 1, -90, sprites, tiles);

            var props = Child(root.transform, "Props");
            var decals = Child(root.transform, "FloorDecals");
            foreach (var item in layout.Instances)
                BuildPlacement(item, props, decals, sprites[AssetPath("Sprites", item.SpriteName)]);

            AddBoundaries(root.transform, width, height);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (prefab == null)
                throw new InvalidOperationException("Failed to save the F04 diesel-generator room prefab.");

            AssetDatabase.SaveAssets();
            Debug.Log($"Built {PrefabPath}: {width * height} floor cells, {width * layout.WallRows} wall cells, " +
                      $"{layout.Instances.Length} placements.");
            return prefab;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static void ValidateGrid(string[][] grid, int width, int height, Dictionary<string, Sprite> sprites)
    {
        if (grid == null || grid.Length != height || !Array.TrueForAll(grid, row => row?.Length == width))
            throw new InvalidDataException("The F04 tile grid does not match the layout dimensions.");

        foreach (var row in grid)
        foreach (string file in row)
        {
            string path = AssetPath("Tiles", file);
            if (sprites.ContainsKey(path)) continue;
            var sprite = LoadSprite(path, center: true);
            if (sprite.rect.size != new Vector2(PixelsPerUnit, PixelsPerUnit))
                throw new InvalidDataException($"Tile {file} must be 32×32 pixels.");
            sprites.Add(path, sprite);
        }
    }

    private static string AssetPath(string folder, string file)
    {
        if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file ||
            !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Expected a PNG filename in {folder}.");
        return $"{SourceFolder}/{folder}/{file}";
    }

    private static Sprite LoadSprite(string path, bool center)
    {
        if (!SpriteIsReady(path, center, out var sprite))
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (!SpriteIsReady(path, center, out sprite))
                throw new InvalidDataException($"Missing sprite or invalid pixel import settings at {path}.");
        }
        return sprite;
    }

    private static bool SpriteIsReady(string path, bool center, out Sprite sprite)
    {
        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null || AssetImporter.GetAtPath(path) is not TextureImporter importer)
            return false;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        var pivot = new Vector2(sprite.rect.width * .5f, center ? sprite.rect.height * .5f : 0f);
        return importer.textureType == TextureImporterType.Sprite &&
               importer.spriteImportMode == SpriteImportMode.Single &&
               sprite.pixelsPerUnit == PixelsPerUnit && sprite.pivot == pivot &&
               importer.filterMode == FilterMode.Point && !importer.mipmapEnabled &&
               importer.textureCompression == TextureImporterCompression.Uncompressed &&
               settings.spriteMeshType == SpriteMeshType.FullRect;
    }

    private static void BuildTilemap(Transform root, string name, string[][] grid, int top, int order,
        Dictionary<string, Sprite> sprites, Dictionary<string, Tile> tiles)
    {
        var layer = Child(root, name).gameObject;
        var map = layer.AddComponent<Tilemap>();
        var renderer = layer.AddComponent<TilemapRenderer>();
        renderer.sortingLayerID = 0;
        renderer.sortingOrder = order;
        for (int row = 0; row < grid.Length; row++)
        for (int column = 0; column < grid[row].Length; column++)
        {
            string path = AssetPath("Tiles", grid[row][column]);
            if (!tiles.TryGetValue(path, out var asset))
            {
                string tilePath = Path.ChangeExtension(path, ".asset");
                asset = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(asset, tilePath);
                }
                asset.sprite = sprites[path];
                asset.colliderType = Tile.ColliderType.None;
                EditorUtility.SetDirty(asset);
                tiles.Add(path, asset);
            }
            map.SetTile(new Vector3Int(column, top - row, 0), asset);
        }
    }

    private static void BuildPlacement(Placement item, Transform props, Transform decals, Sprite sprite)
    {
        bool decal = item.Layer == "FloorDecals";
        var t = Child(decal ? decals : props, item.Id);
        t.localPosition = new Vector3(item.Position[0], item.Position[1], 0);
        var renderer = t.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.flipX = item.FlipX;
        renderer.sortingLayerID = 0;
        renderer.sortingOrder = item.Order;
        renderer.spriteSortPoint = SpriteSortPoint.Pivot;

        if (decal || item.SpriteName == "cable_coil.png")
        {
            t.gameObject.AddComponent<GroundMapVisual>();
            return;
        }

        float footprintHeight = sprite.bounds.size.y * .4f;
        var collider = t.gameObject.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(sprite.bounds.size.x * .86f, footprintHeight);
        collider.offset = new Vector2(0, footprintHeight * .5f);
        t.gameObject.AddComponent<FacilityProximityFade>();
    }

    private static void AddBoundaries(Transform root, int width, int height)
    {
        const float thickness = .25f;
        var walls = Child(root, "Boundary");
        AddBoundary(walls, "North", new Vector2(width * .5f, height + thickness * .5f),
            new Vector2(width, thickness));
        AddBoundary(walls, "South", new Vector2(width * .5f, -thickness * .5f),
            new Vector2(width, thickness));
        AddBoundary(walls, "West", new Vector2(-thickness * .5f, height * .5f),
            new Vector2(thickness, height + 2f * thickness));
        AddBoundary(walls, "East", new Vector2(width + thickness * .5f, height * .5f),
            new Vector2(thickness, height + 2f * thickness));
    }

    private static void AddBoundary(Transform root, string name, Vector2 position, Vector2 size)
    {
        var t = Child(root, name);
        t.localPosition = position;
        t.gameObject.AddComponent<BoxCollider2D>().size = size;
    }

    private static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
            AssetDatabase.CreateFolder(parent, child);
    }
}
