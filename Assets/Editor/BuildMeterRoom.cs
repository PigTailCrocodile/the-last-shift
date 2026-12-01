using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using GameOff.Maps;
using Shift.Investigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class BuildMeterRoom
{
    private const string RoomName = "Room_MeterRoom";
    private const string SourceFolder = "Assets/Art/Rooms/MeterRoom";
    private const int PixelsPerUnit = 32;
    public const string PrefabPath = "Assets/Prefabs/Rooms/" + RoomName + ".prefab";

    [DataContract]
    private sealed class Layout
    {
        [DataMember(Name = "floor_tiles_size")] public int[] Size;
        [DataMember(Name = "back_wall_rows")] public int WallRows;
        [DataMember(Name = "tile_size_px")] public int TileSize;
        [DataMember(Name = "unity_ppu")] public int Ppu;
        [DataMember(Name = "floor_tile_grid_top_to_bottom")] public string[][] Floor;
        [DataMember(Name = "wall_tile_grid_top_to_bottom")] public string[][] Walls;
        [DataMember(Name = "instances")] public Placement[] Placements;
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
        [DataMember(Name = "interactable")] public bool Interactable;
        [DataMember(Name = "interact_role")] public string Role;
    }

    [MenuItem("Tools/MeterRoom/Build Meter Room")]
    public static void BuildFromMenu()
    {
        var prefab = Build();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
    }

    public static GameObject Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build the Meter Room prefab in Edit Mode.");

        Layout layout;
        var serializer = new DataContractJsonSerializer(typeof(Layout));
        using (var stream = File.OpenRead(Path.Combine(Application.dataPath, "Art/Rooms/MeterRoom/room_layout.json")))
            layout = (Layout)serializer.ReadObject(stream);
        Validate(layout);

        var sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        foreach (var row in layout.Floor) foreach (string file in row) ReadSprite("Tiles", file, true, sprites);
        foreach (var row in layout.Walls) foreach (string file in row) ReadSprite("Tiles", file, true, sprites);
        foreach (var item in layout.Placements) ReadSprite("Sprites", item.SpriteName, item.Pivot == "Center", sprites);

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Rooms")) AssetDatabase.CreateFolder("Assets/Prefabs", "Rooms");
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject(RoomName, typeof(Grid));
            SceneManager.MoveGameObjectToScene(root, preview);
            root.GetComponent<Grid>().cellSize = Vector3.one;
            int width = layout.Size[0];
            int height = layout.Size[1];
            var tiles = new Dictionary<string, Tile>(StringComparer.Ordinal);
            BuildTilemap(root.transform, "Floor", layout.Floor, height - 1, -100, sprites, tiles);
            BuildTilemap(root.transform, "BackWalls", layout.Walls, height + layout.WallRows - 1, -90, sprites, tiles);
            BuildWallRootShade(root.transform, width, height);

            var props = Child(root.transform, "Props");
            var decals = Child(root.transform, "FloorDecals");
            foreach (var item in layout.Placements)
                BuildPlacement(item, props, decals, sprites["Sprites/" + item.SpriteName]);
            BuildBoundaries(Child(root.transform, "Boundary"), width, height);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (prefab == null) throw new InvalidOperationException("Could not save " + PrefabPath);
            Debug.Log($"Built {PrefabPath} with {width * height} floor tiles, {width * layout.WallRows} wall tiles and " +
                      $"{layout.Placements.Length} placements.");
            return prefab;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static void Validate(Layout layout)
    {
        if (layout?.Size?.Length != 2 || layout.Size[0] != 15 || layout.Size[1] != 11 ||
            layout.TileSize != PixelsPerUnit || layout.Ppu != PixelsPerUnit || layout.WallRows != 2 ||
            layout.Floor?.Length != 11 || layout.Walls?.Length != 2 ||
            !Array.TrueForAll(layout.Floor, row => row?.Length == 15) ||
            !Array.TrueForAll(layout.Walls, row => row?.Length == 15) || layout.Placements?.Length != 15)
            throw new InvalidDataException("Expected the Meter Room 15×11 floor, two rear wall rows and 15 placements.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var roles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in layout.Placements)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id) ||
                item.Position?.Length != 2 || !Array.TrueForAll(item.Position, value => !float.IsNaN(value) && !float.IsInfinity(value)) ||
                (item.Layer != "FloorDecals" && item.Layer != "Props") ||
                (item.Pivot != "Center" && item.Pivot != "BottomCenter"))
                throw new InvalidDataException("Invalid or duplicate Meter Room placement.");
            if (item.Interactable && (item.Layer != "Props" || item.Pivot != "BottomCenter" ||
                (item.Role != "water_meter_history_terminal" && item.Role != "electric_meter_history_terminal") || !roles.Add(item.Role)))
                throw new InvalidDataException($"Unrecognized or duplicate history terminal at {item.Id}.");
        }
        if (roles.Count != 2) throw new InvalidDataException("The layout must include both history terminals.");
    }

    private static void ReadSprite(string folder, string file, bool center, Dictionary<string, Sprite> sprites)
    {
        if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file ||
            !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Expected a PNG filename in {folder}.");
        string key = folder + "/" + file;
        if (sprites.ContainsKey(key)) return;
        string path = SourceFolder + "/" + key;
        if (!TryReadSprite(path, center, out var sprite))
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (!TryReadSprite(path, center, out sprite))
                throw new InvalidDataException($"Invalid pixel import settings at {path}.");
        }
        if (folder == "Tiles" && sprite.rect.size != Vector2.one * PixelsPerUnit)
            throw new InvalidDataException($"Expected a 32×32 tile at {path}.");
        sprites.Add(key, sprite);
    }

    private static bool TryReadSprite(string path, bool center, out Sprite sprite)
    {
        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null || AssetImporter.GetAtPath(path) is not TextureImporter importer) return false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        return importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
               sprite.pixelsPerUnit == PixelsPerUnit && importer.filterMode == FilterMode.Point &&
               importer.textureCompression == TextureImporterCompression.Uncompressed && !importer.mipmapEnabled &&
               settings.spriteMeshType == SpriteMeshType.FullRect &&
               sprite.pivot == new Vector2(sprite.rect.width * .5f, center ? sprite.rect.height * .5f : 0f);
    }

    private static void BuildTilemap(Transform root, string name, string[][] grid, int top, int order,
        Dictionary<string, Sprite> sprites, Dictionary<string, Tile> tiles)
    {
        var layer = Child(root, name).gameObject;
        var map = layer.AddComponent<Tilemap>();
        layer.AddComponent<TilemapRenderer>().sortingOrder = order;
        for (int row = 0; row < grid.Length; row++)
        for (int column = 0; column < grid[row].Length; column++)
        {
            string key = "Tiles/" + grid[row][column];
            if (!tiles.TryGetValue(key, out var tile))
            {
                string path = Path.ChangeExtension(SourceFolder + "/" + key, ".asset");
                tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprites[key];
                    tile.colliderType = Tile.ColliderType.None;
                    AssetDatabase.CreateAsset(tile, path);
                }
                tiles.Add(key, tile);
            }
            map.SetTile(new Vector3Int(column, top - row, 0), tile);
        }
    }

    private static void BuildPlacement(Placement item, Transform props, Transform decals, Sprite sprite)
    {
        bool decal = item.Layer == "FloorDecals";
        var target = Child(decal ? decals : props, item.Id);
        target.localPosition = new Vector3(item.Position[0], item.Position[1], 0);
        var visual = target.gameObject.AddComponent<SpriteRenderer>();
        visual.sprite = sprite;
        visual.flipX = item.FlipX;
        visual.sortingOrder = item.Order;
        visual.spriteSortPoint = SpriteSortPoint.Pivot;

        if (decal)
        {
            target.gameObject.AddComponent<GroundMapVisual>();
            return;
        }
        if (item.Pivot == "Center") return; // Wall fixtures remain attached to the back wall, above the walkable floor.

        var footprint = target.gameObject.AddComponent<BoxCollider2D>();
        float depth = sprite.bounds.size.y * .4f;
        footprint.size = new Vector2(sprite.bounds.size.x * .90f, depth);
        footprint.offset = Vector2.up * (depth * .5f);
        target.gameObject.AddComponent<FacilityProximityFade>();

        if (!item.Interactable) return;
        bool water = item.Role == "water_meter_history_terminal";
        var trigger = Child(target, "HistoryTerminal");
        float screenOffsetPixels = water ? 55f : 31f;
        trigger.localPosition = new Vector3(screenOffsetPixels * (item.FlipX ? -1 : 1) / PixelsPerUnit, -.5f, 0);
        var zone = trigger.gameObject.AddComponent<BoxCollider2D>();
        zone.size = new Vector2((water ? 44f : 48f) / PixelsPerUnit, .75f);
        zone.isTrigger = true;
        var terminal = trigger.gameObject.AddComponent<MeterRoomHistoryTerminal>();
        terminal.Configure(water ? MeterHistoryChannel.Water : MeterHistoryChannel.Electric);
    }

    private static void BuildWallRootShade(Transform root, int width, int height)
    {
        // The native preview darkens the first three floor pixel rows just under the rear wall.
        string pixelPath = SourceFolder + "/WallRootMaskPixel.asset";
        var pixelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(pixelPath);
        if (pixelSprite == null)
        {
            var white = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/GameOff/Art/F06/Atmosphere/FloorShadeWhite.png");
            if (white == null) throw new InvalidDataException("The shared white floor mask is missing.");
            pixelSprite = Sprite.Create(white, new Rect(0, 0, 1, 1), Vector2.one * .5f, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            pixelSprite.name = "WallRootMaskPixel";
            AssetDatabase.CreateAsset(pixelSprite, pixelPath);
        }
        var shade = Child(root, "WallRootShade");
        float pixel = 1f / PixelsPerUnit;
        var opacity = QualitySettings.activeColorSpace == ColorSpace.Linear
            ? new[] { .455f, .394f, .20f }
            : new[] { .38f, .222f, .11f };
        for (int i = 0; i < opacity.Length; i++)
        {
            var strip = Child(shade, "Row" + (i + 1));
            strip.localPosition = new Vector3(width * .5f, height - (i + .5f) * pixel, 0);
            strip.localScale = new Vector3(width * PixelsPerUnit, 1, 1);
            var visual = strip.gameObject.AddComponent<SpriteRenderer>();
            visual.sprite = pixelSprite;
            visual.color = new Color(0, 0, 0, opacity[i]);
            visual.sortingOrder = -99;
        }
    }

    private static void BuildBoundaries(Transform root, int width, int height)
    {
        const float skin = .25f;
        AddEdge("North", width * .5f, height + skin * .5f, width, skin);
        AddEdge("South", width * .5f, -skin * .5f, width, skin);
        AddEdge("West", -skin * .5f, height * .5f, skin, height + 2f * skin);
        AddEdge("East", width + skin * .5f, height * .5f, skin, height + 2f * skin);

        void AddEdge(string name, float x, float y, float w, float h)
        {
            var edge = Child(root, name);
            edge.localPosition = new Vector3(x, y, 0);
            edge.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(w, h);
        }
    }

    private static Transform Child(Transform parent, string name)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }
}
