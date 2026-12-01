using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class MapLayoutJson
    {
        [Serializable] private class Reference { public string guid; public long localId; }
        [Serializable] private class Cell
        {
            public Vector2Int position; public MapLayer layer; public Reference tile;
            public int rotation; public bool flipX; public bool flipY;
        }
        [Serializable] private class Facility
        {
            public string id; public Reference prefab; public Vector2Int cell; public Vector2 offset;
            public float rotation; public Vector2 scale;
        }
        [Serializable] private class Document
        {
            public int schemaVersion; public string roomId; public Vector2Int size; public Vector2 cellSize;
            public List<Cell> tiles; public List<Facility> facilities;
            public Reference floorAppearance;
        }

        private static Reference Encode(Object asset)
        {
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id))
                throw new InvalidOperationException("Only saved project assets can be exported: " + asset.name);
            return new Reference { guid = guid, localId = id };
        }

        private static T Decode<T>(Reference value) where T : Object
        {
            if (value == null || string.IsNullOrEmpty(value.guid)) throw new InvalidOperationException("Missing asset GUID.");
            string path = AssetDatabase.GUIDToAssetPath(value.guid);
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("Missing project asset GUID: " + value.guid);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path).OfType<T>())
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long id) && id == value.localId)
                    return obj;
            throw new InvalidOperationException("Cannot resolve asset " + value.guid + ":" + value.localId + ". Import the asset and its .meta first.");
        }

        public static string Export(MapLayout layout)
        {
            layout.ValidateData();
            var value = new Document { schemaVersion = MapLayout.CurrentVersion, roomId = layout.roomId,
                size = layout.size, cellSize = layout.cellSize,
                floorAppearance = layout.floorAppearance == null ? null : Encode(layout.floorAppearance),
                tiles = layout.tiles.OrderBy(c=>c.layer).ThenBy(c=>c.position.y).ThenBy(c=>c.position.x).Select(c => new Cell {
                    position=c.position, layer=c.layer, tile=Encode(c.tile), rotation=c.rotation, flipX=c.flipX, flipY=c.flipY }).ToList(),
                facilities=layout.facilities.Select(f=>new Facility {id=f.id,prefab=Encode(f.prefab),cell=f.cell,
                    offset=f.offset,rotation=f.rotation,scale=f.scale}).ToList() };
            return JsonUtility.ToJson(value, true);
        }

        // Resolve and validate everything before changing the target: bad JSON leaves it intact.
        public static void Import(string json, MapLayout target)
        {
            var value = JsonUtility.FromJson<Document>(json);
            if (value == null || value.schemaVersion != MapLayout.CurrentVersion || value.tiles == null || value.facilities == null)
                throw new InvalidOperationException("Unsupported or incomplete map JSON.");
            var temporary = ScriptableObject.CreateInstance<MapLayout>();
            try
            {
                temporary.roomId=value.roomId;temporary.size=value.size;temporary.cellSize=value.cellSize;
                temporary.floorAppearance=value.floorAppearance==null ? null : Decode<RoomFloorAppearance>(value.floorAppearance);
                temporary.tiles=value.tiles.Select(c=>new MapCell {position=c.position,layer=c.layer,tile=Decode<TileBase>(c.tile),
                    rotation=((c.rotation%4)+4)%4,flipX=c.flipX,flipY=c.flipY}).ToList();
                temporary.facilities=value.facilities.Select(f=>new MapFacility {id=f.id,prefab=Decode<GameObject>(f.prefab),
                    cell=f.cell,offset=f.offset,rotation=f.rotation,scale=f.scale}).ToList();
                temporary.ValidateData();
                temporary.name = target.name;
                Undo.RegisterCompleteObjectUndo(target,"Import map JSON");
                EditorUtility.CopySerialized(temporary,target); EditorUtility.SetDirty(target);
            }
            finally { Object.DestroyImmediate(temporary); }
        }
    }
}
