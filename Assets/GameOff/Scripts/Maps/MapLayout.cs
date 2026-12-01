using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Maps
{
    public enum MapLayer { Floor, Walls, Decoration }

    [Serializable]
    public sealed class MapCell
    {
        public Vector2Int position;
        public MapLayer layer;
        public TileBase tile;
        public int rotation;
        public bool flipX;
        public bool flipY;
    }

    [Serializable]
    public sealed class MapFacility
    {
        public string id;
        public GameObject prefab;
        public Vector2Int cell;
        public Vector2 offset;
        public float rotation;
        public Vector2 scale = Vector2.one;
    }

    [CreateAssetMenu(menuName = "GameOff/Map Layout", fileName = "NewRoom")]
    public sealed class MapLayout : ScriptableObject
    {
        public const int CurrentVersion = 1;
        public int schemaVersion = CurrentVersion;
        public string roomId = "NewRoom";
        public Vector2Int size = new Vector2Int(32, 24);
        public Vector2 cellSize = Vector2.one;
        public RoomFloorAppearance floorAppearance;
        public List<MapCell> tiles = new List<MapCell>();
        public List<MapFacility> facilities = new List<MapFacility>();

        public bool Contains(Vector2Int cell)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < size.x && cell.y < size.y;
        }

        public void Paint(Vector2Int cell, MapLayer layer, TileBase tile, int rotation, bool flipX, bool flipY)
        {
            if (!Contains(cell)) return;
            int index = tiles.FindIndex(t => t.layer == layer && t.position == cell);
            if (tile == null) { if (index >= 0) tiles.RemoveAt(index); return; }
            var value = new MapCell { position = cell, layer = layer, tile = tile,
                rotation = ((rotation % 4) + 4) % 4, flipX = flipX, flipY = flipY };
            if (index >= 0) tiles[index] = value; else tiles.Add(value);
        }

        public MapFacility Place(GameObject prefab, Vector2Int cell, float rotation, Vector2 scale)
        {
            if (prefab == null || !Contains(cell)) return null;
            var item = new MapFacility { id = Guid.NewGuid().ToString("N"), prefab = prefab,
                cell = cell, rotation = rotation, scale = scale };
            facilities.Add(item);
            return item;
        }

        public void ValidateData()
        {
            if (schemaVersion != CurrentVersion) throw new InvalidOperationException("Unsupported map schema version.");
            if (size.x < 1 || size.y < 1 || size.x > 256 || size.y > 256 || cellSize.x <= 0 || cellSize.y <= 0)
                throw new InvalidOperationException("Map size must be 1..256 and cell size must be positive.");
            var cells = new HashSet<string>();
            foreach (var tile in tiles)
            {
                if (tile == null || tile.tile == null || !Contains(tile.position) || !Enum.IsDefined(typeof(MapLayer), tile.layer))
                    throw new InvalidOperationException("Invalid or out-of-bounds tile entry.");
                if (!cells.Add(tile.layer + ":" + tile.position)) throw new InvalidOperationException("Duplicate tile in the same layer/cell.");
            }
            var ids = new HashSet<string>();
            foreach (var facility in facilities)
                if (facility == null || facility.prefab == null || !Contains(facility.cell) || string.IsNullOrEmpty(facility.id)
                    || !ids.Add(facility.id) || facility.scale.x <= 0 || facility.scale.y <= 0)
                    throw new InvalidOperationException("Invalid facility, scale, location or duplicate ID.");
        }
    }

}
