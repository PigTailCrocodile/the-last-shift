using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using GameOff.Maps;
using Shift.Investigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class BuildDispatchArchiveProps
{
    private const string RoomId = "Z-A";
    private const string SourceFolder = "Assets/Art/Rooms/DispatchArchiveRoom";
    private const string PropsParent = "Assets/Prefabs/Rooms";
    private const string PropsFolder = PropsParent + "/DispatchArchiveProps";
    private const string StationFolder = "Assets/GameOff/Prefabs/Station/";
    private const string RoomPrefab = StationFolder + RoomId + ".prefab";
    private const string StationPrefab = StationFolder + "WhiteCapeStation.prefab";
    private const string LayoutPath = "Assets/GameOff/Maps/Station/Rooms/" + RoomId + ".asset";
    private const string BlueprintId = "ZA_DISPATCH_BLUEPRINT";
    private const string MaintenanceId = "ZA_DISPATCH_MAINTENANCE";
    private const int Ppu = 32;

    [DataContract]
    private sealed class SourceLayout
    {
        [DataMember(Name = "floor_tiles_size")] public int[] Size;
        [DataMember(Name = "unity_ppu")] public int PixelsPerUnit;
        [DataMember(Name = "instances")] public SourceProp[] Props;
    }

    [DataContract]
    private sealed class SourceProp
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "sprite")] public string File;
        [DataMember(Name = "sorting_layer")] public string Layer;
        [DataMember(Name = "sorting_order")] public int Order;
        [DataMember(Name = "pivot")] public string Pivot;
        [DataMember(Name = "unity_world_pos")] public float[] Position;
        [DataMember(Name = "flip_x")] public bool Flip;
        [DataMember(Name = "interactable")] public bool Interactable;
        [DataMember(Name = "interact_role")] public string Role;
        [DataMember(Name = "pixel_size")] public int[] PixelSize;
    }

    [MenuItem("Tools/DispatchArchive/Replace Room Props")]
    public static void ReplaceRoomProps()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Replace Z-A room props in Edit Mode.");

        var source = ReadSource();
        var ids = new HashSet<string>(source.Props.Select(p => p.Id), StringComparer.Ordinal);
        var sprites = source.Props.ToDictionary(p => p.Id, LoadSprite, StringComparer.Ordinal);
        var layout = AssetDatabase.LoadAssetAtPath<MapLayout>(LayoutPath);
        if (layout == null || layout.roomId != RoomId || layout.cellSize != Vector2.one)
            throw new InvalidDataException("Expected the existing Z-A layout with a 1×1 tile grid.");
        layout.ValidateData();

        var interior = new Vector2Int(source.Size[0], source.Size[1]);
        var inset = (layout.size - interior) / 2;
        ValidateInterior(layout, inset, interior);
        var roomAsset = FindRoom(AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefab), layout);
        var stationAsset = FindRoom(AssetDatabase.LoadAssetAtPath<GameObject>(StationPrefab), layout);
        CheckFacilities(roomAsset, layout);
        CheckFacilities(stationAsset, layout);
        var liveRooms = Object.FindObjectsOfType<MapLayoutRoot>(true)
            .Where(r => r.layout == layout && r.gameObject.scene.isLoaded && !EditorSceneManager.IsPreviewScene(r.gameObject.scene))
            .ToArray();
        foreach (var room in liveRooms) CheckFacilities(room, layout);

        var config = GetArchiveConfig();
        if (!AssetDatabase.IsValidFolder(PropsParent)) AssetDatabase.CreateFolder("Assets/Prefabs", "Rooms");
        if (!AssetDatabase.IsValidFolder(PropsFolder)) AssetDatabase.CreateFolder(PropsParent, "DispatchArchiveProps");
        var placements = CreateFacilityAssets(source, sprites, config, inset);
        var next = layout.facilities.Where(p => !ids.Contains(p.id) && !IsLegacyPlaceholder(p)).Concat(placements).ToList();
        SaveRoom(RoomPrefab, layout, placements);
        SaveRoom(StationPrefab, layout, placements);
        layout.facilities = next;
        layout.ValidateData();
        EditorUtility.SetDirty(layout);
        AssetDatabase.SaveAssetIfDirty(layout);

        foreach (var room in Object.FindObjectsOfType<MapLayoutRoot>(true).Where(r => r.layout == layout &&
                     r.gameObject.scene.isLoaded && !EditorSceneManager.IsPreviewScene(r.gameObject.scene)))
            CheckFacilities(room, layout);
        Debug.Log($"Installed {placements.Count} archive props in existing Z-A, using interior offset ({inset.x}, {inset.y}).");
    }

    private static SourceLayout ReadSource()
    {
        using var stream = File.OpenRead(SourceFolder + "/room_layout.json");
        var layout = (SourceLayout)new DataContractJsonSerializer(typeof(SourceLayout)).ReadObject(stream);
        if (layout?.Size?.Length != 2 || layout.Size[0] != 12 || layout.Size[1] != 8 ||
            layout.PixelsPerUnit != Ppu || layout.Props?.Length != 8)
            throw new InvalidDataException("Expected the V3 12×8 archive layout and eight props.");

        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (var prop in layout.Props)
        {
            if (prop == null || string.IsNullOrWhiteSpace(prop.Id) || Path.GetFileName(prop.Id) != prop.Id ||
                !unique.Add(prop.Id) || string.IsNullOrEmpty(prop.File) || Path.GetFileName(prop.File) != prop.File ||
                !prop.File.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                prop.Position?.Length != 2 || !Array.TrueForAll(prop.Position, p => !float.IsInfinity(p) && !float.IsNaN(p)) ||
                prop.Position[0] < 0 || prop.Position[0] >= layout.Size[0] ||
                prop.Position[1] < 0 || prop.Position[1] >= layout.Size[1] || prop.PixelSize?.Length != 2 ||
                (prop.Layer != "Props" && prop.Layer != "FloorDecals") ||
                (prop.Layer == "FloorDecals" ? prop.Pivot != "Center" : prop.Pivot != "BottomCenter"))
                throw new InvalidDataException("Invalid or duplicate archive facility.");
            string role = prop.Id switch
            {
                "archive_cabinet_hero_1" or "archive_cabinet_hero_2" => "dispatch_archive_vault",
                "decoder_dispatch_desk_hero" => "cipher_decoder_and_blueprint_desk",
                _ => null
            };
            if (prop.Role != role || prop.Interactable != (role != null))
                throw new InvalidDataException("Unexpected archive interaction role at " + prop.Id);
        }
        if (!unique.Contains("archive_cabinet_hero_1") || !unique.Contains("archive_cabinet_hero_2") ||
            !unique.Contains("decoder_dispatch_desk_hero") || layout.Props.Select(p => p.File).Distinct().Count() != 7)
            throw new InvalidDataException("Both archive cabinets, a decoder desk, and seven distinct sprites are required.");
        return layout;
    }

    private static Sprite LoadSprite(SourceProp prop)
    {
        string path = SourceFolder + "/Sprites/" + prop.File;
        if (!TryReadSprite(path, prop, out var sprite))
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (!TryReadSprite(path, prop, out sprite)) throw new InvalidDataException("Incorrect pixel import at " + path);
        }
        return sprite;
    }

    private static bool TryReadSprite(string path, SourceProp prop, out Sprite sprite)
    {
        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null || AssetImporter.GetAtPath(path) is not TextureImporter importer) return false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        var pivot = new Vector2(sprite.rect.width / 2, prop.Pivot == "Center" ? sprite.rect.height / 2 : 0);
        return importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
               sprite.pixelsPerUnit == Ppu && importer.filterMode == FilterMode.Point && !importer.mipmapEnabled &&
               importer.textureCompression == TextureImporterCompression.Uncompressed &&
               settings.spriteMeshType == SpriteMeshType.FullRect && sprite.pivot == pivot &&
               sprite.rect.size == new Vector2(prop.PixelSize[0], prop.PixelSize[1]) &&
               importer.npotScale == TextureImporterNPOTScale.None;
    }

    private static void ValidateInterior(MapLayout layout, Vector2Int inset, Vector2Int size)
    {
        var floors = new HashSet<Vector2Int>(layout.tiles.Where(t => t.layer == MapLayer.Floor).Select(t => t.position));
        var walls = new HashSet<Vector2Int>(layout.tiles.Where(t => t.layer == MapLayer.Walls).Select(t => t.position));
        for (int y = 0; y < size.y; y++)
        for (int x = 0; x < size.x; x++)
        {
            var cell = inset + new Vector2Int(x, y);
            if (!floors.Contains(cell) || walls.Contains(cell))
                throw new InvalidDataException($"The original floor does not have a clear 12×8 interior at {cell}.");
        }
    }

    private static ArchiveRoomConfig GetArchiveConfig()
    {
        const string path = SourceFolder + "/ArchiveRoomConfig.asset";
        var existing = AssetDatabase.LoadAssetAtPath<ArchiveRoomConfig>(path);
        if (existing != null) return existing;

        var original = AssetDatabase.LoadAssetAtPath<ArchiveRoomConfig>(
            "Assets/GameOff/Maps/Station/ZBArchive/ArchiveRoomConfig.asset");
        if (original == null) throw new InvalidDataException("The original archive configuration is missing.");
        var copy = Object.Instantiate(original);
        copy.name = "DispatchArchiveRoomConfig";
        foreach (var record in copy.records)
        {
            if (record == null) continue;
            switch (record.storageId)
            {
                case "ARCHIVE_VAULT_BLUEPRINT":
                    record.storageId = BlueprintId;
                    record.location = "Z-A 东北侧左柜";
                    break;
                case "ARCHIVE_SHELF_A":
                    record.storageId = MaintenanceId;
                    record.location = "Z-A 东北侧右柜";
                    break;
                default:
                    throw new InvalidDataException("No corresponding dispatch cabinet for " + record.storageId);
            }
        }
        AssetDatabase.CreateAsset(copy, path);
        return copy;
    }

    private static List<MapFacility> CreateFacilityAssets(SourceLayout source, Dictionary<string, Sprite> sprites,
        ArchiveRoomConfig config, Vector2Int inset)
    {
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var placements = new List<MapFacility>();
            foreach (var prop in source.Props)
            {
                var node = new GameObject(prop.Id);
                SceneManager.MoveGameObjectToScene(node, preview);
                var sprite = sprites[prop.Id];
                BuildProp(node, prop, sprite, config);
                var prefab = PrefabUtility.SaveAsPrefabAsset(node, PropPath(prop.Id));
                if (prefab == null) throw new InvalidOperationException("Failed to save prefab " + prop.Id);

                var position = inset + new Vector2(prop.Position[0], prop.Position[1]);
                var cell = Vector2Int.FloorToInt(position);
                placements.Add(new MapFacility { id = prop.Id, prefab = prefab, cell = cell,
                    offset = position - (Vector2)cell - Vector2.one * .5f, scale = Vector2.one });
            }
            return placements;
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }

    private static void BuildProp(GameObject node, SourceProp prop, Sprite sprite, ArchiveRoomConfig config)
    {
        var visual = node.AddComponent<SpriteRenderer>();
        visual.sprite = sprite;
        visual.flipX = prop.Flip;
        visual.sortingOrder = prop.Order;
        visual.spriteSortPoint = SpriteSortPoint.Pivot;
        if (prop.Layer == "FloorDecals")
        {
            node.AddComponent<GroundMapVisual>();
            return;
        }

        var footprint = node.AddComponent<BoxCollider2D>();
        float depth = sprite.bounds.size.y * .4f;
        footprint.size = new Vector2(sprite.bounds.size.x * .86f, depth);
        footprint.offset = Vector2.up * depth * .5f;
        var depthSort = node.AddComponent<FacilityProximityFade>();
        if (sprite.rect.height < 64)
        {
            var settings = new SerializedObject(depthSort);
            settings.FindProperty("fadeMode").enumValueIndex = (int)FacilityProximityFade.FadeMode.Disabled;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        if (!prop.Interactable) return;

        var point = new GameObject("ArchiveInteraction");
        point.transform.SetParent(node.transform, false);
        bool desk = prop.Role == "cipher_decoder_and_blueprint_desk";
        float screenOffset = desk ? -37f / Ppu : 0f;
        point.transform.localPosition = new Vector3(prop.Flip ? -screenOffset : screenOffset, desk ? -.62f : -.55f, 0);
        var zone = point.AddComponent<BoxCollider2D>();
        zone.isTrigger = true;
        zone.size = new Vector2(desk ? 1.25f : 1.1f, .70f);
        var device = point.AddComponent<ArchiveRoomDevice>();
        if (desk)
            device.Configure(config, ArchiveRoomDevice.Kind.Terminal, "ZA_DISPATCH_DECODER", "译码器蓝图工作台",
                null, null, null, RoomId, includeSampleTray: true);
        else if (prop.Id == "archive_cabinet_hero_1")
            device.Configure(config, ArchiveRoomDevice.Kind.Vault, BlueprintId, "密集档案柜 · 图纸", null, null, null, RoomId);
        else
            device.Configure(config, ArchiveRoomDevice.Kind.Shelf, MaintenanceId, "密集档案柜 · 维护记录", null, null, null, RoomId);
        device.BindInteractionZone(zone);
    }

    private static MapLayoutRoot FindRoom(GameObject root, MapLayout layout)
    {
        if (root == null) throw new InvalidDataException("The existing Z-A prefab is missing.");
        return root.GetComponentsInChildren<MapLayoutRoot>(true).Single(r => r.layout == layout);
    }

    private static string PropPath(string id) => PropsFolder + "/" + id + ".prefab";
    private static Vector2 Position(MapFacility item) => (Vector2)item.cell + Vector2.one * .5f + item.offset;

    private static bool IsLegacyPlaceholder(MapFacility item) =>
        item.id.StartsWith("Z-A_Z-A-E0", StringComparison.Ordinal) &&
        item.prefab.name.StartsWith("Z-A-E0", StringComparison.Ordinal);

    private static void CheckFacilities(MapLayoutRoot room, MapLayout layout)
    {
        var group = room.transform.Find("Facilities");
        if (group == null) throw new InvalidDataException("The existing Z-A Facilities group is missing.");
        var placements = group.GetComponentsInChildren<FacilityPlacement>(true).ToDictionary(p => p.PlacementId);
        if (group.childCount != layout.facilities.Count || placements.Count != layout.facilities.Count)
            throw new InvalidOperationException("Z-A has scene-only facility changes. Sync their placements before rebuilding.");
        foreach (var item in layout.facilities)
            if (!placements.TryGetValue(item.id, out var p) || p.transform.parent != group || p.Layout != layout ||
                p.SourcePrefab != item.prefab || Vector2.Distance(p.transform.localPosition, Position(item)) > .0001f ||
                Quaternion.Angle(p.transform.localRotation, Quaternion.Euler(0, 0, item.rotation)) > .01f ||
                p.transform.localScale != new Vector3(item.scale.x, item.scale.y, 1))
                throw new InvalidOperationException("Z-A facility differs between layout and prefab or scene at " + item.id);
    }

    private static void SaveRoom(string path, MapLayout layout, List<MapFacility> replacements)
    {
        var contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var group = FindRoom(contents, layout).transform.Find("Facilities");
            var existing = group.GetComponentsInChildren<FacilityPlacement>(true).ToDictionary(p => p.PlacementId);
            foreach (var old in layout.facilities.Where(IsLegacyPlaceholder))
                Object.DestroyImmediate(existing[old.id].gameObject);
            foreach (var item in replacements)
            {
                if (!existing.TryGetValue(item.id, out var placement))
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(item.prefab, group);
                    placement = instance.AddComponent<FacilityPlacement>();
                    placement.Bind(layout, item.id, item.prefab);
                }
                else if (placement.SourcePrefab != item.prefab)
                    throw new InvalidOperationException("Different prefab already uses " + item.id);

                placement.transform.localPosition = Position(item);
                placement.transform.localRotation = Quaternion.identity;
                placement.transform.localScale = Vector3.one;
                PrefabUtility.RecordPrefabInstancePropertyModifications(placement.transform);
            }
            if (PrefabUtility.SaveAsPrefabAsset(contents, path) == null)
                throw new InvalidOperationException("Failed to save existing room in " + path);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }
}
