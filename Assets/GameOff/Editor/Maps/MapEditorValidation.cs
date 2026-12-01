using System;
using System.IO;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class MapEditorValidation
    {
        [InitializeOnLoadMethod]
        private static void OnReload()
        {
            const string request="Temp/GameOffMapEditor.request";
            if(Application.isBatchMode||!File.Exists(request))return;
            EditorApplication.delayCall+=()=>
            {
                try
                {
                    if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play mode before validation.");
                    Validate(); SetupDefaults();
                    File.WriteAllText("Temp/GameOffMapEditor.result","PASS: map data/JSON/scene reconstruction; Erase left-click and right-click in all five tools, cross-cell picking with zoom/pan, facility-first/tile-only/facility-only routing, drag deduplication, Undo and preserved floors. No scene files saved.");
                }
                catch(Exception exception){File.WriteAllText("Temp/GameOffMapEditor.result","FAIL: "+exception);Debug.LogException(exception);}
                finally{File.Delete(request);}
            };
        }

        [MenuItem("GameOff/Initialize Map Editor")]
        public static void SetupDefaults()
        {
            var currentFloor=AssetDatabase.LoadAssetAtPath<Tile>("Assets/GameOff/Art/Floor/Floor_Ruined.asset");
            if(currentFloor!=null)
            {
                var currentPalette=AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset");
                var currentMap=AssetDatabase.LoadAssetAtPath<MapLayout>("Assets/GameOff/Maps/Room_Empty.asset");
                if(!Application.isBatchMode)MapEditorWindow.OpenFor(currentMap,currentPalette);
                return;
            }
            const string folder="Assets/GameOff/Maps";
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            string pixelPath=folder+"/editor_swatch.png";
            if(!File.Exists(pixelPath))
            {
                var image=new Texture2D(1,1);image.SetPixel(0,0,Color.white);image.Apply();
                File.WriteAllBytes(pixelPath,image.EncodeToPNG());Object.DestroyImmediate(image);AssetDatabase.ImportAsset(pixelPath);
                var importer=(TextureImporter)AssetImporter.GetAtPath(pixelPath);
                importer.textureType=TextureImporterType.Sprite;importer.spritePixelsPerUnit=1;importer.filterMode=FilterMode.Point;
                importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;importer.SaveAndReimport();
            }
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(pixelPath);
            Tile floor=GetOrCreate<Tile>(folder+"/PlaceholderFloor.asset",out bool newFloor);
            if(newFloor){floor.sprite=sprite;floor.color=new Color(.55f,.52f,.45f);floor.colliderType=Tile.ColliderType.None;EditorUtility.SetDirty(floor);AssetDatabase.SaveAssetIfDirty(floor);}
            Tile wall=GetOrCreate<Tile>(folder+"/PlaceholderWall.asset",out bool newWall);
            if(newWall){wall.sprite=sprite;wall.color=new Color(.27f,.33f,.35f);wall.colliderType=Tile.ColliderType.Grid;EditorUtility.SetDirty(wall);AssetDatabase.SaveAssetIfDirty(wall);}
            var palette=GetOrCreate<MapPalette>(folder+"/MapPalette.asset",out bool newPalette);
            if(newPalette){palette.tiles.Add(floor);palette.tiles.Add(wall);EditorUtility.SetDirty(palette);AssetDatabase.SaveAssetIfDirty(palette);}
            var map=GetOrCreate<MapLayout>(folder+"/Room_Empty.asset",out bool newMap);
            if(newMap){map.roomId="NewRoom";EditorUtility.SetDirty(map);AssetDatabase.SaveAssetIfDirty(map);}
            if(!Application.isBatchMode)MapEditorWindow.OpenFor(map,palette);
            Debug.Log("GAMEOFF_MAP_EDITOR_READY: GameOff > Map Editor; empty layout and placeholder palette only, no demo scene.");
        }

        private static T GetOrCreate<T>(string path,out bool created)where T:ScriptableObject
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);created=asset==null;
            if(created){asset=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(asset,path);}
            return asset;
        }

        [MenuItem("GameOff/Validate Map Editor")]
        public static void Validate()
        {
            string folder="Assets/GameOff/Maps/__Validation_"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var preview=EditorSceneManager.NewPreviewScene();
            MapLayout source=null,target=null;GameObject model=null,root=null;
            try
            {
                var tile=ScriptableObject.CreateInstance<Tile>();tile.colliderType=Tile.ColliderType.Grid;
                AssetDatabase.CreateAsset(tile,folder+"/Tile.asset");
                model=new GameObject("Facility");var prefab=PrefabUtility.SaveAsPrefabAsset(model,folder+"/Facility.prefab");
                Object.DestroyImmediate(model);model=null;
                source=ScriptableObject.CreateInstance<MapLayout>();source.size=new Vector2Int(4,3);source.cellSize=new Vector2(2,3);
                source.roomId="F01_Test";AssetDatabase.CreateAsset(source,folder+"/Layout.asset");
                source.Paint(new Vector2Int(0,0),MapLayer.Floor,tile,0,false,false);
                source.Paint(new Vector2Int(0,0),MapLayer.Floor,tile,3,true,false);
                Require(source.tiles.Count==1,"Painting replaced an existing cell incorrectly.");
                source.Paint(new Vector2Int(-1,0),MapLayer.Floor,tile,0,false,false);
                Require(source.tiles.Count==1,"Out-of-bounds paint was accepted.");
                for(int x=0;x<3;x++)source.Paint(new Vector2Int(x,1),MapLayer.Walls,tile,-1,false,true);
                source.Paint(new Vector2Int(1,1),MapLayer.Walls,null,0,false,false);
                Require(source.tiles.Count==3,"Rectangle/erase model mismatch.");
                var facility=source.Place(prefab,new Vector2Int(2,1),90,new Vector2(2,1));facility.offset=new Vector2(.25f,-.25f);
                var other=source.Place(prefab,new Vector2Int(2,1),0,Vector2.one);
                Require(facility.id!=other.id,"Facility IDs are not unique.");source.facilities.Remove(other);
                source.ValidateData();EditorUtility.SetDirty(source);AssetDatabase.SaveAssetIfDirty(source);
                string json=MapLayoutJson.Export(source);
                target=ScriptableObject.CreateInstance<MapLayout>();target.name="Target";
                MapLayoutJson.Import(json,target);
                Require(MapLayoutJson.Export(target)==json,"JSON roundtrip changed layout values or asset references.");
                Require(target.name=="Target","Import renamed the target asset.");
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(tile,out string guid,out long localId);
                bool rejected=false;
                try{MapLayoutJson.Import(json.Replace(guid,"ffffffffffffffffffffffffffffffff"),target);}catch(InvalidOperationException){rejected=true;}
                Require(rejected&&MapLayoutJson.Export(target)==json,"Missing-reference import changed existing layout.");
                rejected=false;
                try{MapLayoutJson.Import(json.Replace("\"schemaVersion\": 1","\"schemaVersion\": 999"),target);}catch(InvalidOperationException){rejected=true;}
                Require(rejected&&MapLayoutJson.Export(target)==json,"Unsupported schema was accepted.");
                model=new GameObject("ValidationParent");model.hideFlags=HideFlags.HideAndDontSave;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model,preview);
                root=MapLayoutFactory.Create(target,model.transform,(asset,parent)=>(GameObject)PrefabUtility.InstantiatePrefab(asset,parent));
                var walls=root.transform.Find("Walls").GetComponent<Tilemap>();
                Require(walls.GetTile(new Vector3Int(0,1,0))==tile&&walls.GetTile(new Vector3Int(1,1,0))==null,"Tilemap cell reconstruction failed.");
                Require(root.transform.Find("Walls").GetComponent<TilemapCollider2D>()!=null,"Walls collider missing.");
                var matrix=walls.GetTransformMatrix(new Vector3Int(0,1,0));
                var expected=Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(0,0,270),new Vector3(1,-1,1));
                for(int i=0;i<16;i++)Require(Mathf.Abs(matrix[i]-expected[i])<.001f,"Tile rotation/flip mismatch.");
                var placed=root.transform.Find("Facilities").GetChild(0);
                Require((placed.localPosition-new Vector3(5.5f,3.75f,0)).sqrMagnitude<.0001f,"Facility cell/offset reconstruction mismatch.");
                Require(Quaternion.Angle(placed.localRotation,Quaternion.Euler(0,0,90))<.001f&&placed.localScale==new Vector3(2,1,1),"Facility rotation/scale mismatch.");
                Require(PrefabUtility.IsPartOfPrefabInstance(placed.gameObject),"Facility prefab link was lost.");
                ValidateFacilityLayers(folder,preview);
                ValidateEraseInput(folder);
                Debug.Log("GAMEOFF_MAP_VALIDATION_OK: paint/replace/bounds/erase, versioned JSON, atomic import, Tilemaps, matrices, collider and prefab placement.");
            }
            finally
            {
                if(root!=null)Object.DestroyImmediate(root);if(model!=null)Object.DestroyImmediate(model);
                if(target!=null){Undo.ClearUndo(target);Object.DestroyImmediate(target);}
                EditorSceneManager.ClosePreviewScene(preview);
                // This uniquely named directory contains only assets created above.
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private static void ValidateFacilityLayers(string folder,UnityEngine.SceneManagement.Scene preview)
        {
            var map=ScriptableObject.CreateInstance<MapLayout>();
            GameObject model=null,root=null;
            try
            {
                map.size=new Vector2Int(12,10);
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GameOff/Maps/editor_swatch.png");
                Require(sprite!=null,"Initialize Map Editor before validating facility geometry.");
                var tile=AssetDatabase.LoadAssetAtPath<Tile>(folder+"/Tile.asset");tile.sprite=sprite;
                for(int x=0;x<12;x++)for(int y=0;y<10;y++)map.Paint(new Vector2Int(x,y),MapLayer.Floor,tile,0,false,false);
                model=new GameObject("MultiCellFacility");
                var visual=new GameObject("Visual");visual.transform.SetParent(model.transform,false);
                visual.transform.localPosition=new Vector3(.25f,.5f,0);visual.transform.localScale=new Vector3(4,2,1);
                visual.AddComponent<SpriteRenderer>().sprite=sprite;
                var prefab=PrefabUtility.SaveAsPrefabAsset(model,folder+"/MultiCell.prefab");
                Object.DestroyImmediate(model);model=null;
                var facility=map.Place(prefab,new Vector2Int(4,3),0,Vector2.one);
                Rect bounds=MapFacilityGeometry.BoundsOf(facility,map.cellSize);
                Require(Mathf.Abs(bounds.width-4)<.001f&&Mathf.Abs(bounds.height-2)<.001f,"Facility preview was shrunk to one cell or child scale lost.");
                Vector2 offAnchor=new Vector2(bounds.xMax-.1f,bounds.center.y);
                Require(offAnchor.x>facility.cell.x+1&&MapFacilityGeometry.ContainsPoint(facility,map.cellSize,offAnchor),"Cannot select facility away from its anchor cell.");
                facility.rotation=90;facility.scale=new Vector2(2,1);facility.offset=new Vector2(.25f,-.25f);
                map.cellSize=new Vector2(2,3);
                bounds=MapFacilityGeometry.BoundsOf(facility,map.cellSize);
                Require(Mathf.Abs(bounds.width-2)<.001f&&Mathf.Abs(bounds.height-8)<.001f,"Facility rotated/scaled bounds are inconsistent.");
                Require(MapFacilityGeometry.ContainsPoint(facility,map.cellSize,bounds.center),"Rotated facility picking failed.");
                model=new GameObject("FacilityLayersParent");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model,preview);
                root=MapLayoutFactory.Create(map,model.transform);
                var actual=root.transform.Find("Facilities").GetChild(0).GetComponentInChildren<SpriteRenderer>().bounds;
                Require(Vector2.Distance(actual.center,bounds.center)<.001f&&Vector2.Distance(actual.size,bounds.size)<.001f,"Editor geometry differs from generated scene.");
                var floor=root.transform.Find("Floor").GetComponent<Tilemap>();
                Require(map.tiles.Count==120&&floor.GetUsedTilesCount()==1&&floor.HasTile(new Vector3Int(4,3,0)),"Facility construction overwrote floor tiles.");
                Object.DestroyImmediate(root);root=null;
                int count=map.tiles.Count;
                Undo.RegisterCompleteObjectUndo(map,"Delete facility validation");map.facilities.Remove(facility);
                Require(map.tiles.Count==count&&map.facilities.Count==0,"Deleting a facility erased the floor.");
                Undo.PerformUndo();Require(map.facilities.Count==1&&map.tiles.Count==count,"Undo did not restore independent facility data.");
                map.facilities.Clear();
                root=MapLayoutFactory.Create(map,model.transform);
                Require(root.transform.Find("Floor").GetComponent<Tilemap>().HasTile(new Vector3Int(4,3,0)),"Rebuild after deletion lost underlying floor.");
            }
            finally
            {
                if(root!=null)Object.DestroyImmediate(root);if(model!=null)Object.DestroyImmediate(model);
                Undo.ClearUndo(map);Object.DestroyImmediate(map);
            }
        }

        private static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}

        private static void ValidateEraseInput(string folder)
        {
            var map=ScriptableObject.CreateInstance<MapLayout>();map.size=new Vector2Int(12,10);
            var window=ScriptableObject.CreateInstance<MapEditorWindow>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            try
            {
                var tile=AssetDatabase.LoadAssetAtPath<Tile>(folder+"/Tile.asset");
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/MultiCell.prefab");
                Action<string,object> set=(name,value)=>typeof(MapEditorWindow).GetField(name,flags).SetValue(window,value);
                set("layout",map);set("pan",new Vector2(17,23));set("layer",MapLayer.Floor);
                var handle=typeof(MapEditorWindow).GetMethod("HandleInput",flags);
                var canvas=new Rect(100,80,960,720);const float step=64;
                var cell=new Vector2Int(6,4);
                // MultiCell Visual spans beyond anchor (4,3); click a different covered grid cell.
                Vector2 point=new Vector2(6.4f,4.1f);
                Vector2 mouse=new Vector2(17+point.x*step,23+(map.size.y-point.y)*step);
                Action<EventType,int> send=(type,button)=>
                {
                    set("hover",cell);
                    var input=new Event {type=type,button=button,mousePosition=canvas.position+mouse};
                    handle.Invoke(window,new object[]{canvas,mouse,step,input});
                };
                foreach(string tool in new[]{"Paint","Rectangle","Facility","Select","Erase"})
                {
                    map.facilities.Clear();map.tiles.Clear();
                    map.Paint(cell,MapLayer.Floor,tile,0,false,false);
                    var underneath=map.Place(prefab,new Vector2Int(4,3),0,Vector2.one);
                    var top=map.Place(prefab,new Vector2Int(4,3),0,Vector2.one);
                    var toolField=typeof(MapEditorWindow).GetField("tool",flags);
                    set("tool",Enum.Parse(toolField.FieldType,tool));
                    set("eraseTarget",MapEraseTarget.FacilityFirst);
                    Undo.IncrementCurrentGroup();
                    send(EventType.MouseDown,tool=="Erase"?0:1);
                    Require(map.facilities.Count==1&&map.facilities[0].id==underneath.id&&map.tiles.Count==1,tool+" did not delete just the top facility and preserve its floor.");
                    Require((bool)typeof(MapEditorWindow).GetField("suppressPlacementPreview",flags).GetValue(window),"Ghost remained visible immediately after deletion.");
                    send(EventType.MouseDrag,tool=="Erase"?0:1);
                    Require(map.facilities.Count==1&&map.tiles.Count==1,"Same-cell drag deleted another stacked facility or floor.");
                    send(EventType.MouseUp,tool=="Erase"?0:1);
                    Undo.PerformUndo();Require(map.facilities.Count==2&&map.tiles.Count==1,"Erase Undo did not restore facility while retaining floor.");
                    Undo.ClearUndo(map);
                    if(tool=="Erase")
                    {
                        send(EventType.MouseDown,1);send(EventType.MouseUp,1);
                        Require(map.facilities.Count==1&&map.tiles.Count==1,"Erase right-click failed.");Undo.ClearUndo(map);
                    }
                }
                map.facilities.Clear();map.tiles.Clear();map.Paint(cell,MapLayer.Floor,tile,0,false,false);
                var first=MapEditorOperations.Erase(map,point,cell,MapLayer.Floor,MapEraseTarget.FacilitiesOnly);
                Require(!first.changed&&map.tiles.Count==1,"Facility-only mode erased an empty floor.");
                map.Place(prefab,new Vector2Int(4,3),0,Vector2.one);
                var tileOnly=MapEditorOperations.Erase(map,point,cell,MapLayer.Floor,MapEraseTarget.CurrentTileLayer);
                Require(tileOnly.changed&&map.tiles.Count==0&&map.facilities.Count==1,"Tile-only mode removed a facility.");
                map.facilities.Clear();map.Paint(cell,MapLayer.Floor,tile,0,false,false);
                var empty=MapEditorOperations.Erase(map,point,cell,MapLayer.Floor,MapEraseTarget.FacilityFirst);
                Require(empty.changed&&map.tiles.Count==0,"Facility-first mode cannot erase an unoccupied tile.");
            }
            finally
            {
                Undo.ClearUndo(map);Object.DestroyImmediate(window);Object.DestroyImmediate(map);
            }
        }
    }
}
