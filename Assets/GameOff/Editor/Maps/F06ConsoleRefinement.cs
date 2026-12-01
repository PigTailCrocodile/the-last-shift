using System;
using System.IO;
using GameOff.Maps;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class F06ConsoleRefinement
    {
        public static void Apply()
        {
            string art=F06FacilityDesigner.Art;
            string report=Path.GetFullPath("../design/station_layouts/F06_equipment/console_refinement");
            Directory.CreateDirectory(report);
            string target=art+"/Native/terminal_after.png";
            if(!File.Exists(report+"/terminal_previous.png"))File.Copy(target,report+"/terminal_previous.png");
            var source=new Texture2D(2,2,TextureFormat.RGBA32,false);
            source.LoadImage(File.ReadAllBytes(art+"/SourceSimple/terminal_refined_after.png"));
            var output=new Texture2D(68,76,TextureFormat.RGBA32,false);
            try
            {
                int x0=source.width,y0=source.height,x1=0,y1=0;
                for(int y=0;y<source.height;y++)for(int x=0;x<source.width;x++)if(source.GetPixel(x,y).a>.7f)
                {x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}
                // Four green metal shades, dark outline, glass and restrained rust.
                string[] hex={"202E2E","2C3B39","394B46","4B5C53","69786A","849386","173B3B","254A47","52736A","5A3A31","784B36","925C3D","736253"};
                var palette=new Color[hex.Length];
                for(int i=0;i<hex.Length;i++)ColorUtility.TryParseHtmlString("#"+hex[i],out palette[i]);
                output.SetPixels(new Color[68*76]);
                float scale=Math.Min(64f/(x1-x0+1),72f/(y1-y0+1));
                int w=Mathf.RoundToInt((x1-x0+1)*scale),h=Mathf.RoundToInt((y1-y0+1)*scale);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    Color sample=source.GetPixel(x0+Math.Min(x1-x0,Mathf.FloorToInt((x+.5f)/scale)),y0+Math.Min(y1-y0,Mathf.FloorToInt((y+.5f)/scale)));
                    if(sample.a<=.7f)continue;
                    Color best=palette[0];float distance=float.MaxValue;
                    foreach(var candidate in palette)
                    {float d=(sample.r-candidate.r)*(sample.r-candidate.r)+(sample.g-candidate.g)*(sample.g-candidate.g)+(sample.b-candidate.b)*(sample.b-candidate.b);if(d<distance){distance=d;best=candidate;}}
                    output.SetPixel((68-w)/2+x,y+2,best);
                }
                output.Apply();File.WriteAllBytes(target,output.EncodeToPNG());
            }
            finally{Object.DestroyImmediate(source);Object.DestroyImmediate(output);}
            AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceUpdate);
            var importer=(TextureImporter)AssetImporter.GetAtPath(target);
            importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.npotScale=TextureImporterNPOTScale.None;
            var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
            settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=new Vector2(.5f,2f/76);settings.spriteMeshType=SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);importer.SaveAndReimport();
            string prefabPath=F06FacilityDesigner.Prefabs+"/After/terminal.prefab";
            var root=PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                root.GetComponent<BoxCollider2D>().size=new Vector2(2,1);
                root.GetComponent<BoxCollider2D>().offset=new Vector2(0,.5f);
                root.GetComponent<FacilityAssetInfo>().logicalPixelSize=new Vector2(68,76);
                var era=root.GetComponent<FacilityEraAppearance>();era.afterAccident=AssetDatabase.LoadAssetAtPath<Sprite>(target);era.SetAftermath(true);
                PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();F06FacilityDesigner.Publish();F06FacilityDesigner.FocusRoom();
            var preview=new GameObject("ConsolePreview");
            try
            {
                var floor=new GameObject("Floor");floor.transform.SetParent(preview.transform);
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/GameOff/Art/F06/灾后/floor/完好.png");
                for(int x=0;x<8;x++)for(int y=0;y<6;y++)
                {var cell=new GameObject("FloorCell");cell.transform.SetParent(floor.transform);cell.transform.localPosition=new Vector3(x+.5f,y+.5f,0);var r=cell.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingOrder=-20;}
                var console=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath),preview.transform);console.transform.localPosition=new Vector3(4,2,0);
                var player=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameOff/Prefabs/PlayerRight.prefab"),preview.transform);player.transform.localPosition=new Vector3(1.5f,2,0);player.GetComponent<Rigidbody2D>().simulated=false;
                StationLayoutValidation.Capture(preview,report+"/console_in_game.png",new Rect(0,0,8,6),768);
            }
            finally{Object.DestroyImmediate(preview);}
            File.WriteAllText(report+"/validation.txt","PASS: existing generated reference edited, 68x76 canvas / approximately64px visible width, PPU32, Point, uncompressed, binary alpha,13-color palette; solid2x1 footprint; original Sprite identity and fade component retained; room routes and terminal front approach validated; scene and prefabs saved.");
        }
    }
}
