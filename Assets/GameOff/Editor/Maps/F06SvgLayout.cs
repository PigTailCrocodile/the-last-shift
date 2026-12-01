using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class F06SvgLayout
    {
        static string Report=>Path.GetFullPath("../design/station_layouts/F06_svg");
        public static bool Matches(MapLayout layout)=>layout.facilities.Any(f=>f.id=="F06R_T01");
        public static void Apply()
        {
            Directory.CreateDirectory(Report);ImportTank();
            var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
            var part=station.parts.Single(p=>p.id=="F06");var map=part.layout;
            if(!File.Exists(Report+"/layout_before.json"))File.WriteAllText(Report+"/layout_before.json",MapLayoutJson.Export(map));
            Undo.RecordObject(map,"Apply supplied F06 schematic");map.facilities.Clear();
            Add(map,"tank",4.5f,11.5f,"F06R_T01");Add(map,"tank",11.5f,11.5f,"F06R_T02");Add(map,"tank",19.5f,11.5f,"F06R_T03");
            Add(map,"terminal",20.5f,3.5f,"F06R_C10");
            // Schematic coordinates adapted to the existing room's 24x18 footprint.
            // Gaps are reserved for unmade V0, A/B pumps and the recovery sump.
            var supply=new HashSet<Vector2Int>();
            Route(supply,4,11,4,10);Route(supply,4,10,11,10);Route(supply,11,10,11,11);
            Route(supply,8,10,8,9);
            Route(supply,8,7,8,6);Route(supply,4,6,11,6);Route(supply,4,6,4,5);Route(supply,11,6,11,5);
            Route(supply,4,3,4,2);Route(supply,4,2,11,2);Route(supply,11,2,11,3);
            Route(supply,8,2,8,1);Route(supply,8,1,9,1);Route(supply,9,1,9,0);
            BuildPipes(map,supply,"Supply");
            var recovery=new HashSet<Vector2Int>();Route(recovery,19,11,19,8);Route(recovery,19,8,21,8);Route(recovery,21,8,21,6);
            BuildPipes(map,recovery,"Recovery");
            part.purpose="按用户SVG布局：T-01主供水、T-02备用水、T-03污染回收置于北侧；供水双支路与右侧独立回收管线，C10控制台在东南。V0总阀门、A/B泵、集水坑仅预留空位，不放置未生成设施。";
            EditorUtility.SetDirty(map);EditorUtility.SetDirty(station);AssetDatabase.SaveAssets();
            File.WriteAllText(Report+"/layout_after.json",MapLayoutJson.Export(map));
            F06FacilityDesigner.Publish();F06FacilityDesigner.FocusRoom();
            File.Copy(Path.GetFullPath("../design/station_layouts/F06_equipment/F06_after.png"),Report+"/F06_layout.png",true);
        }
        static void Route(HashSet<Vector2Int> cells,int x0,int y0,int x1,int y1)
        {
            if(x0!=x1&&y0!=y1)throw new Exception("Pipe segment must be cardinal");
            int dx=Math.Sign(x1-x0),dy=Math.Sign(y1-y0);
            for(var p=new Vector2Int(x0,y0);;p+=new Vector2Int(dx,dy)){cells.Add(p);if(p==new Vector2Int(x1,y1))break;}
        }
        static void BuildPipes(MapLayout map,HashSet<Vector2Int> cells,string circuit)
        {
            foreach(var p in cells.OrderBy(p=>p.y).ThenBy(p=>p.x))
            {
                int mask=(cells.Contains(p+Vector2Int.up)?1:0)|(cells.Contains(p+Vector2Int.right)?2:0)|(cells.Contains(p+Vector2Int.down)?4:0)|(cells.Contains(p+Vector2Int.left)?8:0);
                string kind;int rotation=0;
                if(mask==3||mask==9||mask==12||mask==6){kind="pipeL";rotation=mask==3?0:mask==9?90:mask==12?180:270;}
                else if(mask==11||mask==13||mask==14||mask==7){kind="pipeT";rotation=mask==11?0:mask==13?90:mask==14?180:270;}
                else kind=(mask&5)!=0?"pipeV":"pipeH";
                Add(map,kind,p.x+.5f,p.y+.5f,"F06R_"+circuit+"_"+p.x+"_"+p.y,rotation);
            }
        }
        static void Add(MapLayout map,string kind,float x,float y,string id,int rotation=0)
        {
            var cell=new Vector2Int(Mathf.FloorToInt(x),Mathf.FloorToInt(y));
            var f=map.Place(AssetDatabase.LoadAssetAtPath<GameObject>(F06FacilityDesigner.Prefabs+"/After/"+kind+".prefab"),cell,rotation,Vector2.one);
            f.id=id;f.offset=new Vector2(x-cell.x-.5f,y-cell.y-.5f);
        }
        static void ImportTank()
        {
            string target=F06FacilityDesigner.Art+"/Native/tank_after.png";
            var input=new Texture2D(2,2,TextureFormat.RGBA32,false);
            input.LoadImage(File.ReadAllBytes(F06FacilityDesigner.Art+"/Source/tank_after.png"));
            // Retain the established 128x160 canvas and feet pivot so saved prefabs
            // keep their size/collision relationship when replacing the shared sprite.
            var output=new Texture2D(128,160,TextureFormat.RGBA32,false);
            try
            {
                int x0=input.width,y0=input.height,x1=0,y1=0;
                for(int y=0;y<input.height;y++)for(int x=0;x<input.width;x++)if(input.GetPixel(x,y).a>.7f)
                {x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}
                string[] hex={"202E2E","2C3B39","394B46","4B5C53","69786A","849386","173B3B","254A47","52736A","5A3A31","784B36","925C3D","736253"};
                var palette=new Color[hex.Length];for(int i=0;i<hex.Length;i++)ColorUtility.TryParseHtmlString("#"+hex[i],out palette[i]);
                output.SetPixels(new Color[128*160]);float scale=Math.Min(124f/(x1-x0+1),156f/(y1-y0+1));
                int w=Mathf.RoundToInt((x1-x0+1)*scale),h=Mathf.RoundToInt((y1-y0+1)*scale);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    var c=input.GetPixel(x0+Math.Min(x1-x0,Mathf.FloorToInt((x+.5f)/scale)),y0+Math.Min(y1-y0,Mathf.FloorToInt((y+.5f)/scale)));
                    if(c.a<=.7f)continue;Color best=palette[0];float distance=float.MaxValue;
                    foreach(var p in palette){float d=(p.r-c.r)*(p.r-c.r)+(p.g-c.g)*(p.g-c.g)+(p.b-c.b)*(p.b-c.b);if(d<distance){distance=d;best=p;}}
                    output.SetPixel((128-w)/2+x,y+2,best);
                }
                // The center must be solid metal, unlike the discarded generated tank.
                for(int y=45;y<115;y++)for(int x=48;x<80;x++)if(output.GetPixel(x,y).a<1)throw new Exception("Unexpected transparent hole in tank shell");
                output.Apply();File.WriteAllBytes(target,output.EncodeToPNG());
            }
            finally{Object.DestroyImmediate(input);Object.DestroyImmediate(output);}
            AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceUpdate);
            var importer=(TextureImporter)AssetImporter.GetAtPath(target);importer.filterMode=FilterMode.Point;importer.spritePixelsPerUnit=32;
            importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        }
    }
}
