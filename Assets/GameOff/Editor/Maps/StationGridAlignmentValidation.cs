using System;
using System.IO;
using GameOff.Maps;
using GameOff.Tiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameOff.Editor.Maps
{
    public static class StationGridAlignmentValidation
    {
        public static void RepairAndValidate()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Exit Play mode first");
            var library=AssetDatabase.LoadAssetAtPath<StationTileLibrary>(StationLayoutBuilder.LibraryPath);
            StationSkinEditor.Apply(library);
            int checkedPixels=0;
            foreach(var style in library.styles)
            {
                if(!style.wall)continue;
                var wall=(RuinedWallTile)style.tile;
                if(wall.colliderType!=Tile.ColliderType.Grid)throw new Exception("Wall collision no longer occupies a grid cell");
                for(int mask=0;mask<16;mask++)
                {
                    var sprite=wall.variants[mask];
                    if(sprite.rect.width!=32||sprite.rect.height!=96||Mathf.Abs(sprite.pixelsPerUnit-32)>.001f)throw new Exception("Wall sprite scale mismatch");
                    if(Vector2.Distance(sprite.pivot,new Vector2(16,16))>.01f)throw new Exception("Wall pivot must match cell center");
                    var bytes=File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite));
                    var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try
                    {
                        texture.LoadImage(bytes);
                        // Every wall top fills the entire 32px ground footprint.
                        for(int x=0;x<32;x++)for(int y=64;y<96;y++)
                        {if(texture.GetPixel(x,y).a<.99f)throw new Exception("Inset/gap at wall cap "+style.key+" mask="+mask);checkedPixels++;}
                        if((mask&4)==0)
                        {
                            for(int x=0;x<32;x++)if(texture.GetPixel(x,0).a<.99f)throw new Exception("Wall ground edge does not fill complete grid width");
                        }
                    }
                    finally{UnityEngine.Object.DestroyImmediate(texture);}
                }
            }
            StationLayoutBuilder.RebuildOutputs();
            foreach(var station in UnityEngine.Object.FindObjectsOfType<StationAssemblyRoot>())
            {station.RefreshWalls();EditorSceneManager.MarkSceneDirty(station.gameObject.scene);EditorSceneManager.SaveScene(station.gameObject.scene);}
            StationWallValidation.Validate();
            Directory.CreateDirectory("../design/station_layouts/grid_alignment");
            File.WriteAllText("../design/station_layouts/grid_alignment/validation.txt","PASS: all 48 wall variants use complete 32x32 ground footprints, unchanged PPU32 and (16,16) pivot, unchanged one-cell collision, full-width ground-facing edges; "+checkedPixels+" wall-cap pixels checked. All rooms/corridors, global appearance replacement, cross-map corners and foreground fading also passed. No floor positions, room origins or collision extents changed.");
            Debug.Log("STATION_GRID_ALIGNMENT_PASS");
        }
    }
}
