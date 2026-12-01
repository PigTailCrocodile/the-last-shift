using System;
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
    public static class F06FloorSetup
    {
        const string Folder = "Assets/GameOff/Art/F06/Atmosphere";
        [MenuItem("GameOff/Station/Apply F06 Floor Atmosphere")]
        public static void Apply()
        {
            Directory.CreateDirectory(Folder);
            string imagePath = Folder + "/FloorShadeWhite.png";
            var texture = new Texture2D(32,32,TextureFormat.RGBA32,false);
            texture.SetPixels(Enumerable.Repeat(Color.white,1024).ToArray());texture.Apply();
            File.WriteAllBytes(imagePath,texture.EncodeToPNG());Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(imagePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency=true;importer.SaveAndReimport();
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(Folder+"/FloorShade.asset");
            if(tile==null){tile=ScriptableObject.CreateInstance<Tile>();AssetDatabase.CreateAsset(tile,Folder+"/FloorShade.asset");}
            tile.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);tile.color=Color.white;tile.colliderType=Tile.ColliderType.None;
            EditorUtility.SetDirty(tile);
            var profile=AssetDatabase.LoadAssetAtPath<RoomFloorAppearance>(Folder+"/F06FloorAppearance.asset");
            if(profile==null){profile=ScriptableObject.CreateInstance<RoomFloorAppearance>();AssetDatabase.CreateAsset(profile,Folder+"/F06FloorAppearance.asset");}
            // Match the current dark blue-grey tank; retain floor seam readability.
            profile.floorTint=new Color32(208,222,217,255);
            // Six logical pixels high, with hard stair-step ends, no blurred texture.
            string shadowPath=Folder+"/TankContactShadow.png";
            var shadow=new Texture2D(64,6,TextureFormat.RGBA32,false);
            shadow.SetPixels(new Color[64*6]);
            for(int y=0;y<6;y++)for(int x=0;x<64;x++)
            {
                int inset=(y==0||y==5)?8:(y==1||y==4)?3:0;
                if(x>=inset&&x<64-inset)shadow.SetPixel(x,y,Color.white);
            }
            shadow.Apply();File.WriteAllBytes(shadowPath,shadow.EncodeToPNG());Object.DestroyImmediate(shadow);
            AssetDatabase.ImportAsset(shadowPath);
            var si=(TextureImporter)AssetImporter.GetAtPath(shadowPath);
            si.textureType=TextureImporterType.Sprite;si.spriteImportMode=SpriteImportMode.Single;
            si.spritePixelsPerUnit=32;si.filterMode=FilterMode.Point;si.mipmapEnabled=false;
            si.npotScale=TextureImporterNPOTScale.None;si.textureCompression=TextureImporterCompression.Uncompressed;
            si.alphaIsTransparency=true;si.SaveAndReimport();
            profile.tankContactShadow=AssetDatabase.LoadAssetAtPath<Sprite>(shadowPath);
            profile.pipeTint=new Color32(220,228,224,255);
            // Dark cyan-grey environment anchored to the current tank artwork.
            profile.adjustWalls=true;profile.wallTint=new Color32(162,183,181,255);
            profile.overlayColor=new Color(20f/255,38f/255,42f/255,.12f);profile.overlayTile=tile;
            EditorUtility.SetDirty(profile);
            var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
            var layout=station.parts.Single(p=>p.id=="F06").layout;
            layout.floorAppearance=profile;EditorUtility.SetDirty(layout);AssetDatabase.SaveAssets();

            // Edit only appearance in saved prefabs; preserve any manually edited placement.
            foreach(string path in new[]{StationLayoutBuilder.Prefabs+"/F06.prefab",StationLayoutBuilder.Prefabs+"/WhiteCapeStation.prefab"})
            {
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach(var room in root.GetComponentsInChildren<MapLayoutRoot>(true))
                        if(room.layout==layout){profile.Apply(room.gameObject);Validate(room.gameObject);}
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            foreach(var room in Object.FindObjectsOfType<MapLayoutRoot>())
                if(room.layout==layout)
                {
                    profile.Apply(room.gameObject);Validate(room.gameObject);
                    EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
                    EditorSceneManager.SaveScene(room.gameObject.scene);
                }
            // Confirm regenerated rooms and JSON round trips retain the same optional profile.
            var fresh=MapLayoutFactory.Create(layout);
            var roundTrip=ScriptableObject.CreateInstance<MapLayout>();
            try
            {
                Validate(fresh);MapLayoutJson.Import(MapLayoutJson.Export(layout),roundTrip);
                if(roundTrip.floorAppearance!=profile)throw new Exception("Floor appearance lost in JSON");
            }
            finally{Object.DestroyImmediate(fresh);Object.DestroyImmediate(roundTrip);}
            File.WriteAllText(Path.GetFullPath("../design/station_layouts/json/F06.json"),MapLayoutJson.Export(layout));
            F06FacilityDesigner.Capture();F06FacilityDesigner.FocusRoom();
            AssetDatabase.SaveAssets();
        }
        static void Validate(GameObject room)
        {
            var floor=room.transform.Find("Floor").GetComponent<Tilemap>();
            var overlay=room.transform.Find("FloorDarkOverlay").GetComponent<Tilemap>();
            if(room.GetComponentsInChildren<Tilemap>().Count(t=>t.name=="FloorDarkOverlay")!=1)
                throw new Exception("Duplicate floor overlays");
            foreach(var p in floor.cellBounds.allPositionsWithin)
                if(floor.HasTile(p)!=overlay.HasTile(p))throw new Exception("Floor shade footprint mismatch");
            if(Mathf.Abs(overlay.color.a-room.GetComponent<MapLayoutRoot>().layout.floorAppearance.overlayColor.a)>.001f||overlay.GetComponent<Collider2D>()!=null)
                throw new Exception("Invalid overlay alpha or collision");
            if(overlay.GetComponent<TilemapRenderer>().sortingOrder!=floor.GetComponent<TilemapRenderer>().sortingOrder+1)
                throw new Exception("Invalid floor shade order");
        }
    }
}
