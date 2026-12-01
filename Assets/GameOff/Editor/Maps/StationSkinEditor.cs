using System;
using System.IO;
using System.Linq;
using GameOff.Maps;
using GameOff.Tiles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object=UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    [CustomEditor(typeof(StationTileLibrary))]
    public sealed class StationSkinInspector:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("替换某个Source精灵后点击应用。共享Tile资产保持不变，全部房间会统一换肤；不改动布局和碰撞。墙壁方形素材会自动投影成2.5D墙。",MessageType.Info);
            var library=(StationTileLibrary)target;
            foreach(var style in library.styles)
            {
                EditorGUILayout.LabelField(style.key,EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                var source=(Sprite)EditorGUILayout.ObjectField("Source（替换图片）",style.source,typeof(Sprite),false);
                var tint=EditorGUILayout.ColorField("色调",style.tint);
                if(EditorGUI.EndChangeCheck()){Undo.RecordObject(library,"Change shared station appearance");style.source=source;style.tint=tint;EditorUtility.SetDirty(library);}
                using(new EditorGUI.DisabledScope(true))EditorGUILayout.ObjectField("共享Tile（保持不变）",style.tile,typeof(Tile),false);
                EditorGUILayout.Space();
            }
            if(GUILayout.Button("应用全部分类素材到所有地图"))StationSkinEditor.Apply((StationTileLibrary)target);
        }
    }
    public static class StationSkinEditor
    {
        const string Art="Assets/GameOff/Art/StationGenerated";
        public static void Apply(StationTileLibrary library)
        {
            Directory.CreateDirectory(Art);
            foreach(var style in library.styles)
            {
                if(style.source==null||style.tile==null)throw new Exception("Missing source/tile: "+style.key);
                if(!style.wall)
                {
                    if(Mathf.Abs(style.source.rect.width-style.source.rect.height)>.01f)throw new Exception("Floor source must be square: "+style.key);
                    var path=AssetDatabase.GetAssetPath(style.source);
                    var importer=AssetImporter.GetAtPath(path) as TextureImporter;
                    if(importer!=null)
                    {
                        importer.spritePixelsPerUnit=style.source.rect.width;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
                    }
                    style.tile.sprite=style.source;style.tile.color=style.tint;style.tile.colliderType=Tile.ColliderType.None;EditorUtility.SetDirty(style.tile);continue;
                }
                var tile=style.tile as RuinedWallTile;if(tile==null)throw new Exception("Wall type mismatch");
                var source=ReadSprite(style.source);
                try
                {
                    tile.autoConnect=true;tile.fixedPerspective=true;tile.family="station_shared_walls";
                    tile.variants=new Sprite[16];tile.facadeVariations=new Sprite[0];
                    for(int mask=0;mask<16;mask++)
                    {
                        var baked=Bake(source,mask,style.tint);
                        string path=Art+"/"+style.key+"_"+mask.ToString("D2")+".png";
                        File.WriteAllBytes(path,baked.EncodeToPNG());Object.DestroyImmediate(baked);
                        AssetDatabase.ImportAsset(path);
                        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                        importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
                        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.npotScale=TextureImporterNPOTScale.None;
                        importer.alphaIsTransparency=true;
                        var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);
                        settings.spriteAlignment=(int)SpriteAlignment.Custom;settings.spritePivot=new Vector2(.5f,16f/96);settings.spriteMeshType=SpriteMeshType.FullRect;
                        importer.SetTextureSettings(settings);importer.SaveAndReimport();
                        tile.variants[mask]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    }
                    tile.sprite=tile.variants[0];tile.color=Color.white;tile.colliderType=Tile.ColliderType.Grid;EditorUtility.SetDirty(tile);
                }
                finally{Object.DestroyImmediate(source);}
            }
            AssetDatabase.SaveAssets();
            foreach(var map in Resources.FindObjectsOfTypeAll<Tilemap>())if(map.gameObject.scene.IsValid())map.RefreshAllTiles();
            foreach(var station in Resources.FindObjectsOfTypeAll<StationAssemblyRoot>())if(station.gameObject.scene.IsValid())station.RefreshWalls();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
        static Texture2D ReadSprite(Sprite sprite)
        {
            var rect=sprite.rect;var render=RenderTexture.GetTemporary(sprite.texture.width,sprite.texture.height,0,RenderTextureFormat.ARGB32);
            var previous=RenderTexture.active;Texture2D result=null;
            try
            {
                Graphics.Blit(sprite.texture,render);RenderTexture.active=render;
                result=new Texture2D((int)rect.width,(int)rect.height,TextureFormat.RGBA32,false);
                result.ReadPixels(rect,0,0);result.Apply();return result;
            }
            catch{if(result!=null)Object.DestroyImmediate(result);throw;}
            finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(render);}
        }
        static bool Foot(int mask,int x,int y)
        {
            // Collision already occupies one complete grid cell. Render that same
            // footprint instead of a centered 12px strip: room floors no longer
            // protrude outside it and corridor floors meet its inner edge exactly.
            // Adjacent occupied cells form elbows/T junctions on the ordinary grid.
            if(x<0)return x==-1&&(mask&8)!=0;
            if(x>31)return x==32&&(mask&2)!=0;
            if(y<0)return y==-1&&(mask&4)!=0;
            if(y>31)return y==32&&(mask&1)!=0;
            return true;
        }
        static Color Sample(Texture2D source,int x,int y,bool cap)
        {
            if(source.height==source.width*3)
                return source.GetPixel(Mathf.Clamp(x*source.width/32,0,source.width-1),cap?source.height-source.width+y*source.width/32:y*(source.height-source.width)/64);
            return source.GetPixel((x*source.width/32)%source.width,(y*source.height/32)%source.height);
        }
        // Rasterize fixed-view wall geometry using existing textures; originals remain unchanged.
        static Texture2D Bake(Texture2D source,int mask,Color tint)
        {
            var result=new Texture2D(32,96,TextureFormat.RGBA32,false);result.SetPixels(new Color[32*96]);
            for(int y=31;y>=0;y--)for(int x=0;x<32;x++)
                if(Foot(mask,x,y)&&!Foot(mask,x,y-1))
                    for(int h=0;h<64;h++){Color c=Sample(source,x,h,false)*tint;if(h<3)c*=.65f;c.a=1;result.SetPixel(x,y+h,c);}
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)if(Foot(mask,x,y))
            {Color c=Sample(source,x,y,true)*tint*1.25f;if(!Foot(mask,x-1,y)||!Foot(mask,x+1,y)||!Foot(mask,x,y-1)||!Foot(mask,x,y+1))c*=.75f;c.a=1;result.SetPixel(x,y+64,c);}
            result.Apply();return result;
        }
    }
}
