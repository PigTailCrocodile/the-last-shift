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
    public static class StationLayoutBuilder
    {
        public const string Root="Assets/GameOff/Maps/Station";
        public const string DefinitionPath=Root+"/WhiteCapeStation.asset";
        public const string LibraryPath=Root+"/StationTileLibrary.asset";
        public const string Prefabs="Assets/GameOff/Prefabs/Station";
        static string Report=>Path.GetFullPath("../design/station_layouts");
        static StationTileLibrary library;
        static readonly Dictionary<string,RectInt> rooms=new Dictionary<string,RectInt>();
        static readonly Dictionary<string,GameObject> facilities=new Dictionary<string,GameObject>();
        static Tile Tile(string key)=>library.styles.Single(s=>s.key==key).tile;
        [MenuItem("GameOff/Station/Create Initial Room Layouts")]
        public static void CreateInitial()
        {
            if(AssetDatabase.LoadAssetAtPath<StationDefinition>(DefinitionPath)!=null)throw new Exception("Layouts already exist. Use the map editor to edit them and Rebuild Outputs to refresh; initialization never overwrites edited rooms.");
            Directory.CreateDirectory(Root+"/Rooms");Directory.CreateDirectory(Root+"/Corridors");Directory.CreateDirectory(Root+"/Tiles");Directory.CreateDirectory(Prefabs);Directory.CreateDirectory(Report+"/json");Directory.CreateDirectory(Report+"/previews");AssetDatabase.Refresh();
            library=ScriptableObject.CreateInstance<StationTileLibrary>();AssetDatabase.CreateAsset(library,LibraryPath);
            MakeStyle("Floor_Clean","Floor_Complete.png",false,Color.white);
            MakeStyle("Floor_Metal","iron_floor_test/iron_floor1.png",false,Color.white);
            MakeStyle("Floor_Damaged","Floor_Ruined.png",false,Color.white);
            MakeStyle("Wall_Concrete","Floor_Complete.png",true,new Color(.34f,.4f,.46f));
            MakeStyle("Wall_Metal","iron_floor_test/iron_floor1.png",true,new Color(.43f,.49f,.55f));
            MakeStyle("Wall_Damaged","Floor_Ruined.png",true,new Color(.55f,.63f,.68f));
            StationSkinEditor.Apply(library);
            facilities.Clear();foreach(var id in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/GameOff/Prefabs/Facilities"}))
            {var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));var info=prefab.GetComponent<FacilityAssetInfo>();if(info!=null)facilities.Add(info.facilityId,prefab);}
            if(facilities.Count!=43)throw new Exception("Expected 43 existing facility prefabs");
            var station=ScriptableObject.CreateInstance<StationDefinition>();AssetDatabase.CreateAsset(station,DefinitionPath);
            rooms.Clear();
            rooms.Add("F00",new RectInt(0,48,12,10));rooms.Add("F15",new RectInt(16,48,16,12));rooms.Add("Z-B",new RectInt(36,48,14,12));rooms.Add("F01",new RectInt(54,48,20,14));rooms.Add("Z-A",new RectInt(78,48,16,12));
            rooms.Add("F04",new RectInt(16,10,22,16));rooms.Add("F16",new RectInt(44,10,14,12));rooms.Add("F06",new RectInt(68,10,24,18));
            var f00=Room(station,"F00","入口安全点","入口缓冲、独立电源、医疗存档和外界通信；中心通道连接值班室。","Floor_Clean","Wall_Concrete",new[]{new Vector2Int(11,5)});
            Place(f00,"F00-E01",3,6);Place(f00,"F00-E02",8,6);Place(f00,"F00-E03",3,2);Place(f00,"F00-E04",8,2);
            var f15=Room(station,"F15","值班与医护区","北侧排班与回执，南侧医疗与更衣；中央留东西通道，南门通检修走廊。C09人员证据。","Floor_Clean","Wall_Concrete",new[]{new Vector2Int(0,5),new Vector2Int(15,5),new Vector2Int(7,0)});
            Place(f15,"F15-E01",4,8);Place(f15,"F15-E02",11,8);Place(f15,"F15-E03",4,2);Place(f15,"F15-E04",11,2);
            var zb=Room(station,"Z-B","调度档案区","北侧正式任务与授权，南侧原件和实验转运记录；东西贯通中轴。C09/P01原始证据。","Floor_Clean","Wall_Concrete",new[]{new Vector2Int(0,5),new Vector2Int(13,5)});
            Place(zb,"Z-B-E01",3,8);Place(zb,"Z-B-E02",10,8);Place(zb,"Z-B-E03",3,2);Place(zb,"Z-B-E04",10,2);
            var f01=Room(station,"F01","中央控制室","北侧全局趋势与应急操作，南侧授权和证据发送；中央为空的管理走道。主角大跳接替席位位于中轴。","Floor_Clean","Wall_Metal",new[]{new Vector2Int(0,5),new Vector2Int(19,5)});
            Place(f01,"F01-E01",5,9);Place(f01,"F01-E02",12,9);Place(f01,"F01-E03",4,2);Place(f01,"F01-E04",13,2);Place(f01,"BG-E04",17,9);
            var za=Room(station,"Z-A","仪表区","北侧供电与独立来源，南侧端点标识与备件；右门经K1返回泵房。B10/B05。","Floor_Metal","Wall_Metal",new[]{new Vector2Int(0,5),new Vector2Int(15,5)});
            Place(za,"Z-A-E01",4,8);Place(za,"Z-A-E02",11,8);Place(za,"Z-A-E03",4,2);Place(za,"Z-A-E04",11,2);
            var f04=Room(station,"F04","应急柴油机房","中北部主机与冷却，东侧状态检查，南部工具与备件；北接J0、南接K2。B02维修未完成证据。","Floor_Metal","Wall_Metal",new[]{new Vector2Int(9,15),new Vector2Int(15,0)});
            Place(f04,"F04-E01",7,8);Place(f04,"F04-E02",15,9);Place(f04,"F04-E03",19,9);Place(f04,"F04-E04",4,2);Place(f04,"F04-E04B",7,2);Place(f04,"F04-E04C",10,2);Place(f04,"F04-E05A",3,12);Place(f04,"F04-E05B",18,12);Place(f04,"F04-E05C",19,2);
            var f16=Room(station,"F16","支路隔离间","北侧检查通信，南侧阀组与记录；可经K2绕行，本室不是通往泵房的唯一路径。A03/C04位置独立。","Floor_Metal","Wall_Damaged",new[]{new Vector2Int(6,11),new Vector2Int(13,6)});
            Place(f16,"F16-E01",4,2);Place(f16,"F16-E02",3,8);Place(f16,"F16-E03",10,8);Place(f16,"F16-E04",10,2);
            var f06=Room(station,"F06","注水设备间","中部泵与阀路径，东侧现场反馈，南侧工具与规程；东北为不可进入背景设施边界。西接F16、南接K2、东接K1。B04/B11。","Floor_Metal","Wall_Metal",new[]{new Vector2Int(0,6),new Vector2Int(10,0),new Vector2Int(23,10)});
            Place(f06,"F06-E01",6,9);Place(f06,"F06-E02",12,9);Place(f06,"F06-E03",5,2);Place(f06,"F06-E04",19,6);Place(f06,"F06-E05A",15,2);Place(f06,"F06-E05B",19,2);
            Place(f06,"BG-E01",18,11);Place(f06,"BG-E02",15,14);Place(f06,"BG-E03",21,14);
            // Small foreground wear patches; leave primary routes visually quiet.
            foreach(var part in station.parts)
            {
                if(part.id=="F00"||part.id=="Z-B")continue;
                var map=part.layout;
                foreach(var point in new[]{new Vector2Int(2,2),new Vector2Int(map.size.x-3,map.size.y-3)})map.Paint(point,MapLayer.Floor,Tile("Floor_Damaged"),0,false,false);
            }
            Bridge(station,"C01","入口联络通道",new RectInt(12,51,4,5));Bridge(station,"C02","值班至档案通道",new RectInt(32,51,4,5));Bridge(station,"C03","档案至控制通道",new RectInt(50,51,4,5));Bridge(station,"C04","控制至仪表通道",new RectInt(74,51,4,5));Bridge(station,"C05","隔离至注水通道",new RectInt(58,14,10,5));
            Corridor(station,"J0","检修主走廊","三向分流：F15人员区、F04柴油机房、F16隔离间。",new[]{new[]{new Vector2Int(23,46),new Vector2Int(23,36),new Vector2Int(50,36),new Vector2Int(50,23)},new[]{new Vector2Int(25,36),new Vector2Int(25,27)}});
            Corridor(station,"K2","备用绕行通道","连接F04与F06；避开F16环境危险，保持可用。",new[]{new[]{new Vector2Int(31,8),new Vector2Int(31,4),new Vector2Int(78,4),new Vector2Int(78,8)}});
            Corridor(station,"K1","泵房返回短廊","F06到Z-A的回路；当前几何先开放，后续可在泵房端增加单向解锁门。",new[]{new[]{new Vector2Int(93,20),new Vector2Int(100,20),new Vector2Int(100,53),new Vector2Int(95,53)}});
            foreach(var part in station.parts){part.layout.ValidateData();EditorUtility.SetDirty(part.layout);}
            EditorUtility.SetDirty(station);EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();
            var palette=AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset");
            foreach(var style in library.styles)if(!palette.tiles.Contains(style.tile))palette.tiles.Add(style.tile);
            EditorUtility.SetDirty(palette);AssetDatabase.SaveAssets();
            RebuildOutputs();
        }
        static void MakeStyle(string key,string file,bool wall,Color tint)
        {
            string path="Assets/GameOff/Art/Floor/"+file;AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;importer.SaveAndReimport();
            Tile tile=wall?(Tile)ScriptableObject.CreateInstance<RuinedWallTile>():ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile,Root+"/Tiles/"+key+".asset");
            library.styles.Add(new StationTileStyle{key=key,source=AssetDatabase.LoadAssetAtPath<Sprite>(path),wall=wall,tile=tile,tint=tint});
        }
        static MapLayout NewMap(StationDefinition station,string id,string label,string purpose,Vector2Int origin,Vector2Int size,bool corridor)
        {
            var map=ScriptableObject.CreateInstance<MapLayout>();map.roomId=id;map.size=size;
            AssetDatabase.CreateAsset(map,Root+(corridor?"/Corridors/":"/Rooms/")+id+".asset");
            station.parts.Add(new StationPart{id=id,displayName=label,purpose=purpose,origin=origin,layout=map,corridor=corridor});return map;
        }
        static MapLayout Room(StationDefinition station,string id,string name,string purpose,string floorKey,string wallKey,Vector2Int[] doors)
        {
            var rect=rooms[id];var map=NewMap(station,id,name,purpose,rect.position,rect.size,false);
            for(int x=0;x<rect.width;x++)for(int y=0;y<rect.height;y++)
            {
                var cell=new Vector2Int(x,y);map.Paint(cell,MapLayer.Floor,Tile(floorKey),0,false,false);
                if(x!=0&&x!=rect.width-1&&y!=0&&y!=rect.height-1)continue;
                bool door=doors.Any(d=>(d.x==0||d.x==rect.width-1)?x==d.x&&Mathf.Abs(y-d.y)<=1:y==d.y&&Mathf.Abs(x-d.x)<=1);
                if(!door)map.Paint(cell,MapLayer.Walls,Tile(wallKey),0,false,false);
            }
            return map;
        }
        static void Place(MapLayout layout,string id,int x,int y)
        {
            var item=layout.Place(facilities[id],new Vector2Int(x,y),0,Vector2.one);
            item.id=layout.roomId+"_"+id;
        }
        static void Bridge(StationDefinition station,string id,string label,RectInt bounds)
        {
            var map=NewMap(station,id,label,"三格净宽的联络通道，无额外强制谜题。",bounds.position,bounds.size,true);
            for(int x=0;x<bounds.width;x++)for(int y=0;y<bounds.height;y++)
            {
                var cell=new Vector2Int(x,y);map.Paint(cell,MapLayer.Floor,Tile("Floor_Metal"),0,false,false);
                if(y==0||y==bounds.height-1)map.Paint(cell,MapLayer.Walls,Tile("Wall_Concrete"),0,false,false);
            }
        }
        static void Corridor(StationDefinition station,string id,string label,string purpose,Vector2Int[][] routes)
        {
            var floor=new HashSet<Vector2Int>();
            foreach(var route in routes)for(int i=1;i<route.Length;i++)
            {
                var from=route[i-1];var to=route[i];var step=new Vector2Int(Math.Sign(to.x-from.x),Math.Sign(to.y-from.y));
                for(var point=from;;point+=step)
                {
                    for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)if(!rooms.Values.Any(r=>r.Contains(point+new Vector2Int(dx,dy))))floor.Add(point+new Vector2Int(dx,dy));
                    if(point==to)break;
                }
            }
            var walls=new HashSet<Vector2Int>();foreach(var point in floor)for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
            {
                var other=point+new Vector2Int(dx,dy);if(!floor.Contains(other)&&!rooms.Values.Any(r=>r.Contains(other)))walls.Add(other);
            }
            var all=floor.Concat(walls).ToArray();var origin=new Vector2Int(all.Min(p=>p.x),all.Min(p=>p.y));
            var size=new Vector2Int(all.Max(p=>p.x)-origin.x+1,all.Max(p=>p.y)-origin.y+1);
            var map=NewMap(station,id,label,purpose,origin,size,true);
            foreach(var point in floor)map.Paint(point-origin,MapLayer.Floor,Tile("Floor_Metal"),0,false,false);
            foreach(var point in walls)map.Paint(point-origin,MapLayer.Walls,Tile("Wall_Metal"),0,false,false);
        }
        public static GameObject BuildAssembly(StationDefinition station)
        {
            var root=new GameObject("WhiteCapeStation");var context=root.AddComponent<StationAssemblyRoot>();context.definition=station;
            root.AddComponent<PlayerWallOcclusion>();
            foreach(var part in station.parts)
            {
                var room=MapLayoutFactory.Create(part.layout,root.transform,(prefab,parent)=>(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent));
                room.transform.localPosition=new Vector3(part.origin.x,part.origin.y,0);
            }
            context.RefreshWalls();return root;
        }
        [MenuItem("GameOff/Station/Rebuild Outputs From Edited Layouts")]
        public static void RebuildOutputs()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Exit Play mode first");
            var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(DefinitionPath);if(station==null)throw new Exception("Station not initialized");
            Directory.CreateDirectory(Prefabs);Directory.CreateDirectory(Report+"/json");Directory.CreateDirectory(Report+"/previews");AssetDatabase.Refresh();
            foreach(var part in station.parts)
            {
                part.layout.ValidateData();File.WriteAllText(Report+"/json/"+part.id+".json",MapLayoutJson.Export(part.layout));
                var root=MapLayoutFactory.Create(part.layout,null,(prefab,parent)=>(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent));
                try{PrefabUtility.SaveAsPrefabAsset(root,Prefabs+"/"+part.id+".prefab");StationLayoutValidation.Capture(root,Report+"/previews/"+part.id+".png",new Rect(0,0,part.layout.size.x,part.layout.size.y+2),960);}
                finally{Object.DestroyImmediate(root);}
            }
            var assembly=BuildAssembly(station);
            try
            {
                PrefabUtility.SaveAsPrefabAsset(assembly,Prefabs+"/WhiteCapeStation.prefab");
                StationLayoutValidation.Capture(assembly,Report+"/station_overview.png",new Rect(-2,0,108,66),2160);
            }
            finally{Object.DestroyImmediate(assembly);}
            AssetDatabase.SaveAssets();StationLayoutValidation.Validate();
        }
        [MenuItem("GameOff/Station/Open Room Navigator")]
        public static void OpenNavigator(){EditorWindow.GetWindow<StationNavigator>("核电站房间导航");}
        [MenuItem("GameOff/Station/Place Station In Current Scene")]
        public static void InstallInScene()
        {
            var existing=Object.FindObjectOfType<StationAssemblyRoot>();if(existing!=null)throw new Exception("Station already present. Select its root and use the navigator to refresh the assembled map.");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"/WhiteCapeStation.prefab");
            if(prefab==null)throw new Exception("Build room outputs first");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);Undo.RegisterCreatedObjectUndo(instance,"Place station");
            var player=Object.FindObjectOfType<PlayerMoveRight>();
            if(player!=null)
            {
                Undo.RecordObject(player.transform,"Move player to station entrance");player.transform.position=new Vector3(6.5f,52.5f,0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
                var follow=Camera.main!=null?Camera.main.GetComponent<PlayerCameraFollow>():null;if(follow!=null){Undo.RecordObject(follow.transform,"Center station player");follow.SnapToTarget();}
            }
            // Preserve the old prototype geometry as an inactive group, rather than deleting user work.
            var scene=instance.scene;var old=new GameObject("PreviousPrototypeGeometry");Undo.RegisterCreatedObjectUndo(old,"Preserve prototype");
            foreach(var obj in scene.GetRootGameObjects())if(obj!=instance&&(obj.name=="Floor"||obj.name=="RightWall"||obj.name.StartsWith("FloorLine_")))Undo.SetTransformParent(obj.transform,old.transform,"Preserve prototype geometry");
            old.SetActive(false);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Selection.activeGameObject=instance;
        }
        public static void FinishInExistingScene()
        {
            StationLayoutValidation.Validate();
            EditorSceneManager.OpenScene("Assets/GameOff/Scenes/RightWalkDemo.scene",OpenSceneMode.Single);
            InstallInScene();
            var root=Object.FindObjectOfType<StationAssemblyRoot>();
            var player=Object.FindObjectOfType<PlayerMoveRight>();
            if(root==null||player==null||Object.FindObjectOfType<PlayerStatusUI>()==null||Object.FindObjectOfType<MouseShifterUI>()==null||Camera.main.GetComponent<PlayerCameraFollow>()==null)throw new Exception("Existing player/camera/HUD regression");
            if(root.GetComponentsInChildren<MapLayoutRoot>().Length!=16)throw new Exception("Scene room count mismatch");
            File.WriteAllText(Report+"/scene_validation.txt","PASS: original RightWalkDemo.scene now contains the complete 16-part station; player at F00; original health/status/shifter UI and centered follow camera retained; previous Floor/FloorLine/RightWall prototype geometry preserved inactive.");
            Debug.Log("STATION_EXISTING_SCENE_PASS");
        }
        public static void ValidateFinal()
        {
            StationLayoutValidation.Validate();
            var navigator=ScriptableObject.CreateInstance<StationNavigator>();
            try{if(MonoScript.FromScriptableObject(navigator)==null)throw new Exception("Room navigator script is not persistable");}
            finally{Object.DestroyImmediate(navigator);}
            EditorSceneManager.OpenScene("Assets/GameOff/Scenes/RightWalkDemo.scene",OpenSceneMode.Single);
            var station=Object.FindObjectOfType<StationAssemblyRoot>();
            if(station==null||station.GetComponentsInChildren<MapLayoutRoot>().Length!=16)throw new Exception("Saved scene station missing");
            var player=Object.FindObjectOfType<PlayerMoveRight>();
            if(player==null||Vector2.Distance(player.transform.position,new Vector2(6.5f,52.5f))>.01f)throw new Exception("Saved player spawn");
            if(Object.FindObjectOfType<MouseShifterUI>()==null||Object.FindObjectOfType<PlayerStatusUI>()==null)throw new Exception("Saved HUD regression");
            Debug.Log("STATION_FINAL_VALIDATION_PASS");
        }
    }
}
