using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Maps
{
    // An optional per-room profile, so shared floor art and other rooms stay unchanged.
    [CreateAssetMenu(menuName = "GameOff/Room Floor Appearance")]
    public sealed class RoomFloorAppearance : ScriptableObject
    {
        public Color floorTint = Color.white;
        public TileBase overlayTile;
        public Sprite tankContactShadow;
        public Color pipeTint = new Color32(220,228,224,255);
        public bool adjustWalls;
        public Color wallTint = new Color32(212,220,216,255);
        public Color overlayColor = new Color(18f/255,38f/255,43f/255,.10f);

        public void Apply(GameObject room)
        {
            var floorTransform = room.transform.Find("Floor");
            if (floorTransform == null || overlayTile == null) return;
            var floor = floorTransform.GetComponent<Tilemap>();
            var floorRenderer = floor.GetComponent<TilemapRenderer>();
            floor.color = floorTint;
            var existing = room.transform.Find("FloorDarkOverlay");
            var obj = existing != null ? existing.gameObject : new GameObject("FloorDarkOverlay");
            obj.transform.SetParent(room.transform, false);
            obj.transform.localPosition = floorTransform.localPosition;
            var map = obj.GetComponent<Tilemap>();
            if (map == null) map = obj.AddComponent<Tilemap>();
            var renderer = obj.GetComponent<TilemapRenderer>();
            if (renderer == null) renderer = obj.AddComponent<TilemapRenderer>();
            map.ClearAllTiles();
            map.tileAnchor = floor.tileAnchor;
            // Only cover occupied floor cells; never bridge door gaps or spill into adjacent rooms.
            foreach (var cell in floor.cellBounds.allPositionsWithin)
                if (floor.HasTile(cell)) map.SetTile(cell, overlayTile);
            map.color = overlayColor;
            renderer.sortingLayerID = floorRenderer.sortingLayerID;
            renderer.sortingOrder = floorRenderer.sortingOrder + 1;
            renderer.sharedMaterial = floorRenderer.sharedMaterial;
            if(tankContactShadow!=null)
            {
                var shadowRoot=room.transform.Find("ContactShadows");
                if(shadowRoot==null){shadowRoot=new GameObject("ContactShadows").transform;shadowRoot.SetParent(room.transform,false);}
                var equipment=room.transform.Find("Facilities");
                if(equipment!=null)foreach(var info in equipment.GetComponentsInChildren<FacilityAssetInfo>())
                {
                    if(info.facilityId.StartsWith("F06R-pipe"))
                        foreach(var pipe in info.GetComponentsInChildren<SpriteRenderer>())pipe.color=pipeTint;
                    if(info.facilityId!="F06R-tank")continue;
                    // Keep ground shadows outside facility fade/sorting logic.
                    string key="ContactShadow_"+info.transform.GetSiblingIndex();
                    var contact=shadowRoot.Find(key);
                    if(contact==null){contact=new GameObject(key).transform;contact.SetParent(shadowRoot,false);}
                    contact.position=info.transform.TransformPoint(Vector3.zero);
                    contact.localRotation=Quaternion.identity;contact.localScale=Vector3.one;
                    var sr=contact.GetComponent<SpriteRenderer>();if(sr==null)sr=contact.gameObject.AddComponent<SpriteRenderer>();
                    sr.sprite=tankContactShadow;sr.color=new Color(14f/255,29f/255,32f/255,.25f);
                    sr.sortingLayerID=floorRenderer.sortingLayerID;sr.sortingOrder=floorRenderer.sortingOrder+3;
                }
            }
            if (adjustWalls)
            {
                var walls=room.transform.Find("Walls");
                if(walls!=null)walls.GetComponent<Tilemap>().color=wallTint;
                if(walls!=null)RoomFrontWalls.Apply(room,walls.GetComponent<Tilemap>(),wallTint);
                var edge=room.transform.Find("Shade_WallRoot");
                var shade=edge!=null?edge.gameObject:new GameObject("Shade_WallRoot");
                shade.transform.SetParent(room.transform,false);
                var shadeMap=shade.GetComponent<Tilemap>();
                if(shadeMap==null)shadeMap=shade.AddComponent<Tilemap>();
                var shadeRenderer=shade.GetComponent<TilemapRenderer>();
                if(shadeRenderer==null)shadeRenderer=shade.AddComponent<TilemapRenderer>();
                shadeMap.ClearAllTiles();
                var layout=room.GetComponent<MapLayoutRoot>().layout;
                for(int x=1;x<layout.size.x-1;x++)
                {
                    var p=new Vector3Int(x,layout.size.y-2,0);
                    if(floor.HasTile(p))shadeMap.SetTile(p,overlayTile);
                }
                shadeMap.color=new Color(16f/255,29f/255,33f/255,.12f);
                shadeRenderer.sortingLayerID=floorRenderer.sortingLayerID;
                shadeRenderer.sortingOrder=floorRenderer.sortingOrder+2;
                shadeRenderer.sharedMaterial=floorRenderer.sharedMaterial;
                var facilities=room.transform.Find("Facilities");
                if(facilities!=null)
                {
                    int order=walls!=null?walls.GetComponent<TilemapRenderer>().sortingOrder+1:6;
                    foreach(var visual in facilities.GetComponentsInChildren<SpriteRenderer>())
                    {
                        if(visual.GetComponentInParent<GroundMapVisual>()!=null)continue;
                        var f=visual.GetComponentInParent<FacilityProximityFade>();
                        visual.sortingOrder=GroundOcclusion.DepthOrder(f!=null?f.GroundAnchor.y:visual.transform.position.y);
                    }
                    foreach(var fade in facilities.GetComponentsInChildren<FacilityProximityFade>())fade.MinimumSortingOrder=order;
                }
            }
        }
    }
}
