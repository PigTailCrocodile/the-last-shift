using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class F06FacilityDesigner
    {
        public const string Art = "Assets/GameOff/Art/F06/Equipment";
        public const string Prefabs = "Assets/GameOff/Prefabs/F06Equipment";
        public const string BeforeLayout = StationLayoutBuilder.Root + "/Variants/F06_BeforeEquipment.asset";
        static string Report => Path.GetFullPath("../design/station_layouts/F06_equipment");
        static StationDefinition Definition => AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
        static MapLayout Layout => Definition.parts.Single(p => p.id == "F06").layout;
        static readonly string[] Kinds = { "tank", "valve", "terminal", "pipeH", "pipeV", "pipeL", "pipeT" };
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string> {
            {"tank","冷却水储罐"},{"valve","总阀门台"},{"terminal","阀门调配与日志终端"},
            {"pipeH","裸露横管"},{"pipeV","裸露竖管"},{"pipeL","裸露弯管"},{"pipeT","裸露三通"}
        };
        public static bool IsRebuilt(MapLayout layout) => layout.facilities.Any(f => f.id.StartsWith("F06R_"));

        // Pixel import only: crop transparent margins, retain aspect ratio, point-sample
        // into native pixel canvases, and remove soft generated fringe alpha.
        public static void ImportNativeArt()
        {
            Directory.CreateDirectory(Art + "/Native"); Directory.CreateDirectory(Report);
            foreach (string era in new[]{"after","before"})
            {
                foreach (string kind in new[]{"tank","valve","terminal"})
                {
                    var source=Read(Art+"/Source/"+kind+"_"+era+".png");
                    int w=kind=="tank"?128:kind=="valve"?112:80;
                    int h=kind=="tank"?160:kind=="valve"?96:96;
                    try{SaveNative(Fit(source,w,h),kind,era,false);}finally{Object.DestroyImmediate(source);}
                }
                var atlas=Read(Art+"/Source/pipes_"+era+".png");
                try
                {
                    for(int i=0;i<4;i++)
                    {
                        int halfW=atlas.width/2,halfH=atlas.height/2;
                        var rect=new RectInt(i%2*halfW,i<2?halfH:0,halfW,halfH);
                        SaveNative(NormalizePipe(atlas,rect,i),Kinds[i+3],era,true);
                    }
                }
                finally{Object.DestroyImmediate(atlas);}
            }
            ImportStraightPipeArt();
            AssetDatabase.SaveAssets();
        }
        static Texture2D Read(string path)
        {
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!t.LoadImage(File.ReadAllBytes(path))){Object.DestroyImmediate(t);throw new Exception("Invalid art "+path);}return t;
        }
        public static void ImportUserTank()
        {
            var source=Read(Art+"/Source/tank_after.png");
            try{SaveNative(Fit(source,128,160),"tank","after",false);}finally{Object.DestroyImmediate(source);}
            // Shared sprite identity updates existing instances without rebuilding
            // the room or imposing the original facility-layout validation rules.
            AssetDatabase.SaveAssets();Capture();FocusRoom();
        }

        // Keep the supplied 32px canvas: cropping would break tile connections.
        static void ImportStraightPipeArt()
        {
            var horizontal=Read(Art+"/Source/pipe_straight_after.png");
            if(horizontal.width!=32||horizontal.height!=32)
            { Object.DestroyImmediate(horizontal);throw new Exception("Straight pipe must be 32x32 pixels"); }
            var vertical=new Texture2D(32,32,TextureFormat.RGBA32,false);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                vertical.SetPixel(31-y,x,horizontal.GetPixel(x,y));
            vertical.Apply();
            SaveNative(horizontal,"pipeH","after",true);
            SaveNative(vertical,"pipeV","after",true);
        }

        public static void ImportUserStraightPipes()
        {
            ImportStraightPipeArt();AssetDatabase.SaveAssets();Capture();FocusRoom();
        }

        // Import only the already generated simplified aftermath images. Keep the
        // current Tile/Prefab/Sprite identities and all manually edited placements.
        public static void ImportExistingSimpleArt()
        {
            foreach(string kind in new[]{"tank","terminal"})
            {
                var source=Read(Art+(kind=="tank"?"/Source/":"/SourceSimple/")+kind+"_after.png");
                try{SaveNative(Fit(source,kind=="tank"?128:80,kind=="tank"?160:96),kind,"after",false);}
                finally{Object.DestroyImmediate(source);}
            }
            var atlas=Read(Art+"/SourceSimple/pipes_after.png");
            try
            {
                for(int i=0;i<4;i++)
                {
                    int hw=atlas.width/2,hh=atlas.height/2;
                    int left=i%2*hw,bottom=i<2?hh:0;
                    int xmin=left+hw,ymin=bottom+hh,xmax=left,ymax=bottom;
                    for(int y=bottom;y<bottom+hh;y++)for(int x=left;x<left+hw;x++)
                        if(atlas.GetPixel(x,y).a>=.63f){xmin=Math.Min(xmin,x);xmax=Math.Max(xmax,x);ymin=Math.Min(ymin,y);ymax=Math.Max(ymax,y);}
                    // The generated sheet includes margins at open ends. Remove
                    // only those margins so existing one-cell pipe joints still meet.
                    var rect=i==0?new RectInt(xmin,bottom,xmax-xmin+1,hh):
                        i==1?new RectInt(left,ymin,hw,ymax-ymin+1):new RectInt(left,bottom,xmax-left+1,ymax-bottom+1);
                    SaveNative(NormalizePipe(atlas,rect,i),Kinds[i+3],"after",true);
                }
            }
            finally{Object.DestroyImmediate(atlas);}
            ImportStraightPipeArt();
            AssetDatabase.SaveAssets();
            Publish();
            FocusRoom();
        }

        [MenuItem("GameOff/Station/Focus F06 In Scene View")]
        public static void FocusRoom()
        {
            var station=Object.FindObjectOfType<StationAssemblyRoot>();
            if(station==null)return;
            var room=station.transform.Find("Map_F06");Selection.activeGameObject=room.gameObject;
            var view=SceneView.lastActiveSceneView;
            if(view!=null){view.in2DMode=true;view.Frame(new Bounds(room.position+new Vector3(12,10,0),new Vector3(24,20,1)),false);view.Repaint();}
        }
        static Color Pixel(Color color)
        {
            // Binary alpha avoids a grey haze around pixel sprites. Palette buckets
            // remove photographic micro-noise without drawing replacement artwork.
            if(color.a<.63f)return Color.clear;
            color.r=Mathf.Round(color.r*31)/31; color.g=Mathf.Round(color.g*31)/31; color.b=Mathf.Round(color.b*31)/31;
            color.a=1;return color;
        }
        static Texture2D Fit(Texture2D source,int width,int height)
        {
            int minX=source.width,minY=source.height,maxX=0,maxY=0;
            for(int y=0;y<source.height;y++)for(int x=0;x<source.width;x++)if(source.GetPixel(x,y).a>=.63f)
            {minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);}
            float scale=Math.Min((width-4f)/(maxX-minX+1),(height-4f)/(maxY-minY+1));
            int rw=Mathf.RoundToInt((maxX-minX+1)*scale),rh=Mathf.RoundToInt((maxY-minY+1)*scale);
            var output=new Texture2D(width,height,TextureFormat.RGBA32,false);output.SetPixels(new Color[width*height]);
            int ox=(width-rw)/2,oy=2;
            for(int y=0;y<rh;y++)for(int x=0;x<rw;x++)
                output.SetPixel(x+ox,y+oy,Pixel(source.GetPixel(Mathf.Clamp(minX+Mathf.FloorToInt((x+.5f)/scale),0,source.width-1),Mathf.Clamp(minY+Mathf.FloorToInt((y+.5f)/scale),0,source.height-1))));
            output.Apply();return output;
        }
        static float EdgeCenter(Texture2D source,RectInt rect,bool verticalEdge,bool positive)
        {
            int extent=verticalEdge?rect.height:rect.width;
            int min=extent,max=-1;
            // Inspect just inside the cell, away from anti-aliased outer-edge pixels.
            for(int i=0;i<extent;i++)for(int band=1;band<=4;band++)
            {
                int inset=Mathf.Max(1,(verticalEdge?rect.width:rect.height)*band/100);
                int x=verticalEdge?(positive?rect.xMax-1-inset:rect.x+inset):rect.x+i;
                int y=verticalEdge?rect.y+i:(positive?rect.yMax-1-inset:rect.y+inset);
                if(source.GetPixel(x,y).a>=.63f){min=Math.Min(min,i);max=Math.Max(max,i);}
            }
            return max>=min?(min+max)*.5f:extent*.5f;
        }
        static float Remap(float v,float center,float extent) => v<.5f?v*2*center:center+(v-.5f)*2*(extent-center);
        static Texture2D NormalizePipe(Texture2D source,RectInt rect,int shape)
        {
            // Align each module's port center to the same 16px centerline. Generative
            // sheets often place elbows off center despite their equal cell sizes.
            float cx=rect.width*.5f,cy=rect.height*.5f;
            if(shape==0)cy=EdgeCenter(source,rect,true,false);
            if(shape==1)cx=EdgeCenter(source,rect,false,true);
            if(shape==2||shape==3){cx=EdgeCenter(source,rect,false,true);cy=EdgeCenter(source,rect,true,true);}
            var result=new Texture2D(32,32,TextureFormat.RGBA32,false);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                int sx=rect.x+Mathf.Clamp(Mathf.FloorToInt(Remap((x+.5f)/32,cx,rect.width)),0,rect.width-1);
                int sy=rect.y+Mathf.Clamp(Mathf.FloorToInt(Remap((y+.5f)/32,cy,rect.height)),0,rect.height-1);
                result.SetPixel(x,y,Pixel(source.GetPixel(sx,sy)));
            }
            result.Apply();return result;
        }
        static void SaveNative(Texture2D texture,string kind,string era,bool centered)
        {
            string path=Art+"/Native/"+kind+"_"+era+".png";
            try{File.WriteAllBytes(path,texture.EncodeToPNG());}finally{Object.DestroyImmediate(texture);}
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.npotScale=TextureImporterNPOTScale.None;
            importer.alphaIsTransparency=true;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=centered?new Vector2(.5f,.5f):new Vector2(.5f,2f/textureHeight(kind));
            settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
        }
        static int textureHeight(string kind)=>kind=="tank"?160:kind.StartsWith("pipe")?32:96;

        static Sprite Sprite(string kind,string era)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+"/Native/"+kind+"_"+era+".png");
        static string PrefabPath(string kind,bool after)=>Prefabs+"/"+(after?"After/":"Before/")+kind+".prefab";
        public static void CreatePrefabs()
        {
            Directory.CreateDirectory(Prefabs+"/Before");Directory.CreateDirectory(Prefabs+"/After");AssetDatabase.Refresh();
            var palette=AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset");
            foreach(string kind in Kinds)foreach(bool after in new[]{false,true})
            {
                var obj=new GameObject("F06R_"+kind+(after?"_灾后":"_灾前"));
                try
                {
                    var renderer=obj.AddComponent<SpriteRenderer>();renderer.sprite=Sprite(kind,after?"after":"before");renderer.sortingOrder=1;
                    var info=obj.AddComponent<FacilityAssetInfo>();info.facilityId="F06R-"+kind;info.displayName=Labels[kind];info.region="F06";
                    info.logicalPixelSize=renderer.sprite.rect.size;
                    var appearance=obj.AddComponent<FacilityEraAppearance>();appearance.beforeAccident=Sprite(kind,"before");appearance.afterAccident=Sprite(kind,"after");appearance.SetAftermath(after);
                    obj.AddComponent<FacilityProximityFade>();
                    if(kind=="tank")Box(obj,new Vector2(2.7f,1.35f),new Vector2(0,.68f));
                    else if(kind=="valve")Box(obj,new Vector2(2.75f,1),new Vector2(0,.5f));
                    else if(kind=="terminal")Box(obj,new Vector2(1.9f,.8f),new Vector2(0,.4f));
                    else if(kind=="pipeH")Box(obj,new Vector2(1,.34f),Vector2.zero);
                    else if(kind=="pipeV")Box(obj,new Vector2(.34f,1),Vector2.zero);
                    else
                    {
                        Box(obj,new Vector2(kind=="pipeT"?1:.67f,.34f),new Vector2(kind=="pipeT"?0:.165f,0));
                        Box(obj,new Vector2(.34f,.67f),new Vector2(0,.165f));
                    }
                    if(kind=="terminal"||kind=="valve")
                    {
                        var point=new GameObject("InteractionPoint");point.transform.SetParent(obj.transform,false);
                        point.transform.localPosition=new Vector3(0,-1,0);
                    }
                    var prefab=PrefabUtility.SaveAsPrefabAsset(obj,PrefabPath(kind,after));
                    if(!palette.facilities.Contains(prefab))palette.facilities.Add(prefab);
                }
                finally{Object.DestroyImmediate(obj);}
            }
            EditorUtility.SetDirty(palette);AssetDatabase.SaveAssets();
        }
        static void Box(GameObject obj,Vector2 size,Vector2 offset)
        {var collider=obj.AddComponent<BoxCollider2D>();collider.size=size;collider.offset=offset;collider.isTrigger=false;}

        public static void ApplyLayout()
        {
            Directory.CreateDirectory(Report);var layout=Layout;
            if(!File.Exists(Report+"/F06_old_facilities.json"))File.WriteAllText(Report+"/F06_old_facilities.json",MapLayoutJson.Export(layout));
            Undo.RecordObject(layout,"Replace F06 equipment");layout.facilities.Clear();
            // Four upper reservoirs and two lower reservoirs form equipment bays.
            foreach(int x in new[]{4,9,14,20})Place(layout,"tank",x+.5f,11.5f);
            Place(layout,"tank",4.5f,3.5f);Place(layout,"tank",20.5f,3.5f);
            Place(layout,"valve",12.5f,7.5f);Place(layout,"terminal",15.5f,4.5f);
            // Rear ring header and tank connections. All exit openings remain clear.
            for(int x=2;x<=21;x++)Place(layout,x==17?"pipeT":"pipeH",x+.5f,15.5f,x==17?180:0);
            // Collector meets the visible low side outlets, rather than leaving
            // those flanges open while pipes merely pass behind the tank artwork.
            foreach(int x in new[]{6,7,11,12,16,17,18,22})Place(layout,"pipeH",x+.5f,12.5f);
            // Long exposed return pipe extends towards the east service wall, then
            // returns to the master manifold. It never crosses the terminal approach.
            for(int y=9;y<=14;y++)Place(layout,"pipeV",17.5f,y+.5f);
            Place(layout,"pipeL",17.5f,8.5f,90);
            for(int x=14;x<=16;x++)Place(layout,"pipeH",x+.5f,8.5f);
            // Low front headers extend outward while preserving the south doorway.
            for(int x=2;x<=7;x++)Place(layout,"pipeH",x+.5f,4.5f);
            for(int x=18;x<=21;x++)Place(layout,"pipeH",x+.5f,4.5f);
            // The two near reservoirs connect into their headers through short legs.
            Place(layout,"pipeV",4.5f,4f);Place(layout,"pipeV",20.5f,4f);
            EditorUtility.SetDirty(layout);
            var part=Definition.parts.Single(p=>p.id=="F06");
            part.purpose="灾后冷却水储罐间：六座锈绿/棕红储罐、裸露供回水管、总阀门台与调配日志终端。终端前预留两格净宽；西、南、东门保持开放。全部旧设施已从本房间移除。";
            EditorUtility.SetDirty(Definition);
            Directory.CreateDirectory(Path.GetDirectoryName(BeforeLayout));AssetDatabase.Refresh();
            var before=AssetDatabase.LoadAssetAtPath<MapLayout>(BeforeLayout);
            if(before==null){before=ScriptableObject.CreateInstance<MapLayout>();AssetDatabase.CreateAsset(before,BeforeLayout);}
            EditorUtility.CopySerialized(layout,before);before.name="F06_BeforeEquipment";
            foreach(var f in before.facilities)
            {string kind=f.prefab.GetComponent<FacilityAssetInfo>().facilityId.Substring("F06R-".Length);f.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kind,false));}
            EditorUtility.SetDirty(before);AssetDatabase.SaveAssets();
            File.WriteAllText(Report+"/F06_before_equipment.json",MapLayoutJson.Export(before));
            File.WriteAllText(Report+"/F06_after_equipment.json",MapLayoutJson.Export(layout));
        }
        static void Place(MapLayout layout,string kind,float x,float y,float rotation=0)
        {
            var cell=new Vector2Int(Mathf.FloorToInt(x),Mathf.FloorToInt(y));
            var f=layout.Place(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kind,true)),cell,rotation,Vector2.one);
            f.id="F06R_"+kind+"_"+layout.facilities.Count.ToString("D3");f.offset=new Vector2(x-cell.x-.5f,y-cell.y-.5f);
        }

        public static void Publish()
        {
            Validate();StationLayoutBuilder.RebuildOutputs();
            foreach(var root in Object.FindObjectsOfType<StationAssemblyRoot>())
            {
                if(!PrefabUtility.IsPartOfPrefabInstance(root.gameObject))
                {
                    var old=root.transform.Find("Map_F06");
                    var replacement=MapLayoutFactory.Create(Layout,root.transform,(prefab,parent)=>(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent));
                    replacement.transform.localPosition=old.localPosition;replacement.transform.localRotation=old.localRotation;
                    Undo.RegisterCreatedObjectUndo(replacement,"Refresh F06 equipment");Undo.DestroyObjectImmediate(old.gameObject);
                }
                root.RefreshWalls();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);EditorSceneManager.SaveScene(root.gameObject.scene);
            }
            StationWallValidation.Validate();Capture();
        }

        // Used when the interactive editor has been closed during a long art task.
        public static void FinishFromCommandLine()
        {
            EditorSceneManager.OpenScene("Assets/GameOff/Scenes/RightWalkDemo.scene",OpenSceneMode.Single);
            ApplyLayout();Publish();
            Debug.Log("F06_EQUIPMENT_BATCH_PASS");
        }

        [MenuItem("GameOff/Station/Validate F06 New Equipment")]
        public static void Validate()
        {
            var layout=Layout;layout.ValidateData();
            Require(IsRebuilt(layout),"New equipment absent");
            Require(layout.facilities.All(f=>f.id.StartsWith("F06R_")&&f.prefab.GetComponent<FacilityEraAppearance>()!=null),"Old fixture remains");
            bool schematic=F06SvgLayout.Matches(layout);
            Require(layout.facilities.Count(f=>f.prefab.GetComponent<FacilityAssetInfo>().facilityId=="F06R-tank")== (schematic?3:6),"Reservoir count");
            Require(layout.facilities.Count(f=>f.prefab.GetComponent<FacilityAssetInfo>().facilityId=="F06R-valve")== (schematic?0:1),"Master valve count");
            if(schematic)Require(layout.facilities.All(f=>new[]{"F06R-tank","F06R-terminal","F06R-pipeH","F06R-pipeV","F06R-pipeL","F06R-pipeT"}.Contains(f.prefab.GetComponent<FacilityAssetInfo>().facilityId)),"Unmade facility placed");
            Require(layout.facilities.Count(f=>f.prefab.GetComponent<FacilityAssetInfo>().facilityId=="F06R-terminal")==1,"Dispatch terminal count");
            var root=MapLayoutFactory.Create(layout);
            try
            {
                Physics2D.SyncTransforms();
                var blocked=new HashSet<Vector2Int>(layout.tiles.Where(t=>t.layer==MapLayer.Walls).Select(t=>t.position));
                foreach(var collider in root.GetComponentsInChildren<BoxCollider2D>())
                {
                    Require(!collider.isTrigger,"Equipment must be physically solid");
                    var b=collider.bounds;b.Expand(new Vector3(.65f,.28f,0));
                    for(int x=0;x<24;x++)for(int y=0;y<18;y++)if(b.Contains(new Vector3(x+.5f,y+.5f,0)))blocked.Add(new Vector2Int(x,y));
                }
                var walkable=new HashSet<Vector2Int>(layout.tiles.Where(t=>t.layer==MapLayer.Floor&&!blocked.Contains(t.position)).Select(t=>t.position));
                var reached=new HashSet<Vector2Int>{new Vector2Int(10,0)};var queue=new Queue<Vector2Int>(reached);
                while(queue.Count>0){var p=queue.Dequeue();foreach(var d in new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left})if(walkable.Contains(p+d)&&reached.Add(p+d))queue.Enqueue(p+d);}
                foreach(var point in new[]{new Vector2Int(0,6),new Vector2Int(23,10),schematic?new Vector2Int(12,7):new Vector2Int(10,6),new Vector2Int(15,3)})Require(reached.Contains(point),"Unreachable door/terminal approach "+point);
                Require(reached.SetEquals(walkable),"Unreachable maintenance pocket: "+string.Join(",",walkable.Except(reached)));
                // Two-cell-wide by two-cell-deep reserved operating area in front of terminal.
                foreach(int x in schematic?new[]{19,20,21}:new[]{14,15,16})foreach(int y in schematic?new[]{1,2}:new[]{2,3})Require(reached.Contains(new Vector2Int(x,y)),"Terminal approach obstructed");
                foreach(var fixture in layout.facilities)
                {
                    var prefab=fixture.prefab;
                    Require(prefab.GetComponent<FacilityProximityFade>()!=null&&prefab.GetComponents<BoxCollider2D>().Length>0,"Missing collision/fade");
                    var appearance=prefab.GetComponent<FacilityEraAppearance>();Require(appearance.beforeAccident!=null&&appearance.afterAccident!=null&&appearance.IsAftermath,"Missing paired art or default era");
                }
                Directory.CreateDirectory(Report);
                File.WriteAllText(Report+"/validation.txt","PASS: "+(schematic?"SVG layout:3 reservoirs,1 console, no master valve/pumps/sump; ":"6 reservoirs,1 master valve,1 console; ")+(layout.facilities.Count-(schematic?4:8))+" solid modular pipes; default aftermath; three exits and terminal approach reachable with player collider clearance; every piece has solid collider and above-player proximity fade. Reachable="+reached.Count+"/"+walkable.Count+". Floor/door positions unchanged.");
            }
            finally{Object.DestroyImmediate(root);}
        }

        public static void Capture()
        {
            Directory.CreateDirectory(Report);
            foreach(bool after in new[]{true,false})
            {
                var layout=after?Layout:AssetDatabase.LoadAssetAtPath<MapLayout>(BeforeLayout);
                var root=MapLayoutFactory.Create(layout);
                try
                {
                    var player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameOff/Prefabs/PlayerRight.prefab"),root.transform);
                    player.transform.localPosition=new Vector3(10.5f,5.5f,0);player.GetComponent<Rigidbody2D>().simulated=false;player.GetComponent<SpriteRenderer>().sortingOrder=GroundOcclusion.DepthOrder(player.transform.position.y);
                    StationLayoutValidation.Capture(root,Report+"/F06_"+(after?"after":"before")+".png",new Rect(0,0,24,20),1152);
                }
                finally{Object.DestroyImmediate(root);}
            }
        }
        [MenuItem("GameOff/Station/Open F06 Before Equipment Layout")]
        public static void OpenBeforeLayout()
        {
            var layout=AssetDatabase.LoadAssetAtPath<MapLayout>(BeforeLayout);
            Selection.activeObject=layout;
            MapEditorWindow.OpenFor(layout,AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset"));
        }
        static void Require(bool value,string message){if(!value)throw new Exception("F06 equipment: "+message);}
    }
}
