using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using GameOff.Tiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object=UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class StationLayoutValidation
    {
        static string Report=>Path.GetFullPath("../design/station_layouts");
        static readonly Vector2Int[] Directions={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
        static void Require(bool value,string message){if(!value)throw new Exception(message);}
        [MenuItem("GameOff/Station/Validate All Rooms And Connections")]
        public static void Validate()
        {
            var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
            var library=AssetDatabase.LoadAssetAtPath<StationTileLibrary>(StationLayoutBuilder.LibraryPath);
            Require(station.parts.Count==16,"Expected eight rooms and eight corridor layouts");
            Require(station.parts.Count(p=>!p.corridor)==8,"Room count");
            var otherFacilities=station.parts.Where(p=>p.id!="F06").SelectMany(p=>p.layout.facilities).ToArray();
            Require(otherFacilities.Length==34&&otherFacilities.Select(f=>f.prefab.GetComponent<FacilityAssetInfo>().facilityId).Distinct().Count()==34,"Missing/duplicate fixture outside F06");
            var pumpLayout=station.parts.Single(p=>p.id=="F06").layout;
            if(F06FacilityDesigner.IsRebuilt(pumpLayout))
            {
                Require(pumpLayout.facilities.All(f=>f.prefab.GetComponent<FacilityEraAppearance>()!=null&&f.id.StartsWith("F06R_")),"Legacy or unpaired F06 equipment");
                Require(pumpLayout.facilities.Count(f=>f.prefab.GetComponent<FacilityAssetInfo>().facilityId=="F06R-tank")>=2,"F06 needs multiple water reservoirs");
                foreach(string id in F06SvgLayout.Matches(pumpLayout)?new[]{"F06R-terminal"}:new[]{"F06R-valve","F06R-terminal"})Require(pumpLayout.facilities.Count(f=>f.prefab.GetComponent<FacilityAssetInfo>().facilityId==id)==1,"F06 control fixture count: "+id);
            }
            else Require(pumpLayout.facilities.Count==9,"Legacy F06 facility count");
            var floor=new HashSet<Vector2Int>();var walls=new HashSet<Vector2Int>();var registered=new HashSet<TileBase>(library.styles.Select(s=>(TileBase)s.tile));
            foreach(var part in station.parts)
            {
                part.layout.ValidateData();
                var clone=ScriptableObject.CreateInstance<MapLayout>();
                try{MapLayoutJson.Import(MapLayoutJson.Export(part.layout),clone);Require(clone.tiles.Count==part.layout.tiles.Count&&clone.facilities.Count==part.layout.facilities.Count,"JSON roundtrip: "+part.id);}
                finally{Object.DestroyImmediate(clone);}
                foreach(var cell in part.layout.tiles)
                {
                    Require(registered.Contains(cell.tile),"Unregistered surface in "+part.id);
                    if(cell.layer==MapLayer.Floor)Require(floor.Add(cell.position+part.origin),"Overlapping room floor at "+(cell.position+part.origin));
                    if(cell.layer==MapLayer.Walls)walls.Add(cell.position+part.origin);
                }
                foreach(var item in part.layout.facilities)
                {
                    var bounds=MapFacilityGeometry.BoundsOf(item,part.layout.cellSize);
                    Require(bounds.xMin>=0&&bounds.xMax<=part.layout.size.x&&bounds.yMin>=0&&bounds.yMax<=part.layout.size.y+1,"Facility outside room: "+item.id);
                }
            }
            var scene=EditorSceneManager.NewPreviewScene();GameObject assembly=null;
            try
            {
                assembly=StationLayoutBuilder.BuildAssembly(station);SceneManager.MoveGameObjectToScene(assembly,scene);Physics2D.SyncTransforms();
                var blocked=new HashSet<Vector2Int>(walls);
                foreach(var collider in assembly.GetComponentsInChildren<BoxCollider2D>())
                {
                    var bounds=collider.bounds;bounds.Expand(new Vector3(.65f,.28f,0));
                    foreach(var point in floor)if(bounds.Contains(new Vector3(point.x+.5f,point.y+.5f,0)))blocked.Add(point);
                }
                var walkable=new HashSet<Vector2Int>(floor);walkable.ExceptWith(blocked);
                var start=Vector2Int.FloorToInt(station.playerStart);Require(walkable.Contains(start),"Entrance spawn blocked");
                var reached=new HashSet<Vector2Int>{start};var queue=new Queue<Vector2Int>();queue.Enqueue(start);
                while(queue.Count>0){var at=queue.Dequeue();foreach(var dir in Directions){var next=at+dir;if(walkable.Contains(next)&&reached.Add(next))queue.Enqueue(next);}}
                foreach(var part in station.parts)
                {
                    var center=part.origin+part.layout.size/2;
                    var nearest=walkable.Where(p=>p.x>=part.origin.x&&p.y>=part.origin.y&&p.x<part.origin.x+part.layout.size.x&&p.y<part.origin.y+part.layout.size.y).OrderBy(p=>(p-center).sqrMagnitude).First();
                    Require(reached.Contains(nearest),"Unreachable room/corridor: "+part.id);
                }
                // Cutting F16 must still leave the K2 alternative connected to the pump room.
                var f16=station.parts.Single(p=>p.id=="F16");var withoutIsolation=new HashSet<Vector2Int>(walkable.Where(p=>!new RectInt(f16.origin,f16.layout.size).Contains(p)));
                var bypass=Flood(withoutIsolation,start);var pump=station.parts.Single(p=>p.id=="F06");
                Require(bypass.Contains(pump.origin+(F06SvgLayout.Matches(pump.layout)?new Vector2Int(12,7):new Vector2Int(10,6))),"K2 bypass fails when F16 is blocked");
                var tile=library.styles.First(s=>!s.wall).tile;var original=tile.sprite;string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(tile));
                try
                {
                    var replacement=library.styles.First(s=>s.key=="Floor_Damaged").source;tile.sprite=replacement;
                    foreach(var map in assembly.GetComponentsInChildren<Tilemap>())map.RefreshAllTiles();
                    int checkedCells=0;
                    foreach(var part in station.parts)foreach(var cell in part.layout.tiles.Where(c=>c.tile==tile))
                    {
                        var map=assembly.transform.Find("Map_"+part.id+"/Floor").GetComponent<Tilemap>();
                        Require(map.GetSprite(new Vector3Int(cell.position.x,cell.position.y,0))==replacement,"Shared appearance failed");checkedCells++;
                    }
                    Require(checkedCells>100&&AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(tile))==guid,"Stable tile identity failed");
                }
                finally{tile.sprite=original;foreach(var map in assembly.GetComponentsInChildren<Tilemap>())map.RefreshAllTiles();}
                var sharedWall=(RuinedWallTile)library.styles.First(s=>s.key=="Wall_Concrete").tile;
                var otherWall=(RuinedWallTile)library.styles.First(s=>s.key=="Wall_Metal").tile;
                var originalVariants=sharedWall.variants;var originalSprite=sharedWall.sprite;
                string wallGuid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sharedWall));
                try
                {
                    sharedWall.variants=otherWall.variants;sharedWall.sprite=otherWall.sprite;
                    foreach(var map in assembly.GetComponentsInChildren<Tilemap>())map.RefreshAllTiles();
                    int checkedWalls=0;
                    foreach(var part in station.parts)foreach(var cell in part.layout.tiles.Where(c=>c.tile==sharedWall))
                    {
                        var map=assembly.transform.Find("Map_"+part.id+"/Walls").GetComponent<Tilemap>();
                        Require(otherWall.variants.Contains(map.GetSprite(new Vector3Int(cell.position.x,cell.position.y,0))),"Shared wall appearance failed");checkedWalls++;
                    }
                    Require(checkedWalls>100&&AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sharedWall))==wallGuid,"Stable wall identity failed");
                }
                finally{sharedWall.variants=originalVariants;sharedWall.sprite=originalSprite;foreach(var map in assembly.GetComponentsInChildren<Tilemap>())map.RefreshAllTiles();}
                Directory.CreateDirectory(Report);
                File.WriteAllText(Report+"/validation.txt","PASS: 8 rooms + 8 corridor layouts; 34 original fixtures outside F06 retained, "+pumpLayout.facilities.Count+" current F06 equipment instances; independent asset/JSON roundtrip; shared registered surfaces only; no overlapping floor cells; fixture bounds; entrance spawn; all rooms/corridors reachable with wall and facility collision footprints; K2 remains usable with F16 cut off; global floor and wall appearance replacement across hundreds of cells retains both Tile GUIDs. Walkable cells="+walkable.Count+", reachable="+reached.Count+".");
                File.WriteAllText(Report+"/station_manifest.json",JsonUtility.ToJson(new Manifest{rooms=station.parts.Select(p=>new Summary{id=p.id,name=p.displayName,x=p.origin.x,y=p.origin.y,width=p.layout.size.x,height=p.layout.size.y,tiles=p.layout.tiles.Count,facilities=p.layout.facilities.Count,corridor=p.corridor,purpose=p.purpose}).ToArray()},true));
                Debug.Log("STATION_LAYOUT_VALIDATION_PASS");
            }
            finally{if(assembly!=null)Object.DestroyImmediate(assembly);EditorSceneManager.ClosePreviewScene(scene);}
        }
        static HashSet<Vector2Int> Flood(HashSet<Vector2Int> walkable,Vector2Int start)
        {var reached=new HashSet<Vector2Int>{start};var queue=new Queue<Vector2Int>();queue.Enqueue(start);while(queue.Count>0){var at=queue.Dequeue();foreach(var d in Directions){var p=at+d;if(walkable.Contains(p)&&reached.Add(p))queue.Enqueue(p);}}return reached;}
        [Serializable]sealed class Manifest{public Summary[] rooms;}
        [Serializable]sealed class Summary{public string id,name,purpose;public int x,y,width,height,tiles,facilities;public bool corridor;}
        public static void Capture(GameObject root,string path,Rect bounds,int width)
        {
            var originalScene=root.scene;var preview=EditorSceneManager.NewPreviewScene();SceneManager.MoveGameObjectToScene(root,preview);
            var cameraObject=new GameObject("StationPreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,preview);
            var camera=cameraObject.GetComponent<Camera>();camera.scene=preview;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.055f,.075f,.09f);
            int height=Mathf.RoundToInt(width*bounds.height/bounds.width);camera.orthographicSize=bounds.height*.5f;camera.transform.position=new Vector3(bounds.center.x,bounds.center.y,-10);
            var target=new RenderTexture(width,height,24);camera.targetTexture=target;
            var previous=RenderTexture.active;var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try{camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{RenderTexture.active=previous;camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);SceneManager.MoveGameObjectToScene(root,originalScene);EditorSceneManager.ClosePreviewScene(preview);}
        }
    }
}
