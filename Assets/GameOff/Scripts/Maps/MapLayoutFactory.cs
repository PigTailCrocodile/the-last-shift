using System;
using UnityEngine;
using UnityEngine.Tilemaps;
using GameOff.Tiles;

namespace GameOff.Maps
{
    // The same saved layout can be built in the editor or loaded by the future room system.
    public static class MapLayoutFactory
    {
        public static GameObject Create(MapLayout layout, Transform parent = null,
            Func<GameObject, Transform, GameObject> instantiateFacility = null)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            layout.ValidateData();
            var root = new GameObject("Map_" + layout.roomId);
            root.SetActive(false);
            try
            {
                root.transform.SetParent(parent, false);
                root.AddComponent<MapLayoutRoot>().layout = layout;
                var grid = root.AddComponent<Grid>();
                grid.cellSize = new Vector3(layout.cellSize.x, layout.cellSize.y, 1f);
                var maps = new Tilemap[3];
                foreach (MapLayer layer in Enum.GetValues(typeof(MapLayer)))
                {
                    var obj = new GameObject(layer.ToString()); obj.transform.SetParent(root.transform, false);
                    var map = obj.AddComponent<Tilemap>(); maps[(int)layer] = map;
                    var renderer = obj.AddComponent<TilemapRenderer>();
                    renderer.sortingOrder = layer == MapLayer.Floor ? -20 : layer == MapLayer.Walls ? 5 : 15;
                    if (layer == MapLayer.Walls) obj.AddComponent<TilemapCollider2D>();
                }
                foreach (var cell in layout.tiles)
                {
                    var map = maps[(int)cell.layer];
                    var position = new Vector3Int(cell.position.x, cell.position.y, 0);
                    map.SetTile(position, cell.tile);
                    map.SetTileFlags(position, TileFlags.None);
                    if(cell.tile is RuinedWallTile wall)
                    {
                        if(wall.wallMaterial!=null)map.GetComponent<TilemapRenderer>().sharedMaterial=wall.wallMaterial;
                        if(wall.autoConnect||wall.fixedPerspective)continue;
                    }
                    map.SetTransformMatrix(position, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0,0,cell.rotation * 90f),
                        new Vector3(cell.flipX ? -1 : 1, cell.flipY ? -1 : 1, 1)));
                }
                var facilities = new GameObject("Facilities").transform; facilities.SetParent(root.transform, false);
                foreach (var item in layout.facilities)
                {
                    var obj = instantiateFacility != null ? instantiateFacility(item.prefab, facilities)
                        : UnityEngine.Object.Instantiate(item.prefab, facilities);
                    obj.name = item.prefab.name + "_" + item.id.Substring(0, Math.Min(8,item.id.Length));
                    obj.transform.localPosition = new Vector3((item.cell.x + .5f + item.offset.x) * layout.cellSize.x,
                        (item.cell.y + .5f + item.offset.y) * layout.cellSize.y, 0);
                    obj.transform.localRotation = Quaternion.Euler(0,0,item.rotation);
                    obj.transform.localScale = new Vector3(item.scale.x, item.scale.y, 1);
                    var placement = obj.GetComponent<FacilityPlacement>();
                    if (placement == null) placement = obj.AddComponent<FacilityPlacement>();
                    placement.Bind(layout, item.id, item.prefab);
                }
                if (layout.floorAppearance != null) layout.floorAppearance.Apply(root);
                root.SetActive(true);
                // Grid cell centers are valid after activation; refresh copied wall visuals
                // before immediate editor captures, rather than waiting for LateUpdate.
                foreach(var front in root.GetComponentsInChildren<RoomFrontWalls>())front.RefreshVisuals();
                return root;
            }
            catch
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }
    }
}
