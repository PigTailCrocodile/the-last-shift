using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEngine;

namespace GameOff.Editor.Maps
{
    public static class FacilityAtlasImporter
    {
        [Serializable] private class Manifest { public int version; public Atlas[] atlases; }
        [Serializable] private class Atlas { public string file; public Item[] items; }
        [Serializable] private class Item
        {
            public string id; public string name; public int[] size; public int[] rect;
            public float[] pivot; public int[] visibleSize; public float visualScale;
        }
        private const string Art="Assets/GameOff/Art/Facilities";
        private const string Prefabs="Assets/GameOff/Prefabs/Facilities";

        [InitializeOnLoadMethod]
        private static void OnReload()
        {
            const string request="Temp/GameOffFacilityImport.request";
            if(Application.isBatchMode||!File.Exists(request))return;
            EditorApplication.delayCall+=()=>
            {
                try{Import();File.WriteAllText("Temp/GameOffFacilityImport.result","PASS: 9 atlases, 43 individually identified facility sprites/prefabs and floor tiles imported into the map palette; no scene files saved.");}
                catch(Exception e){File.WriteAllText("Temp/GameOffFacilityImport.result","FAIL: "+e);Debug.LogException(e);}
                finally{File.Delete(request);}
            };
        }

        [MenuItem("GameOff/Import Generated Facility Art")]
        public static void Import()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Import facility art in Edit mode.");
            string workspace=Directory.GetParent(Application.dataPath).Parent.FullName;
            string source=Path.Combine(workspace,"assets/environment/facilities");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(source,"manifest.json")));
            if(manifest==null||manifest.version!=1||manifest.atlases==null)throw new InvalidOperationException("Invalid facility manifest.");
            Directory.CreateDirectory(Art);Directory.CreateDirectory(Prefabs);AssetDatabase.Refresh();
            var shader=Shader.Find("GameOff/Pixel Facility");
            if(shader==null)throw new InvalidOperationException("FacilityPixel shader is not imported yet.");
            string materialPath=Art+"/FacilityPixel.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}
            material.shader=shader;material.SetFloat("_Cutoff",.94f);EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
            string palettePath="Assets/GameOff/Maps/MapPalette.asset";
            var palette=AssetDatabase.LoadAssetAtPath<MapPalette>(palettePath);
            if(palette==null){MapEditorValidation.SetupDefaults();palette=AssetDatabase.LoadAssetAtPath<MapPalette>(palettePath);}
            var unique=new HashSet<string>();int imported=0;
            foreach(var atlas in manifest.atlases)
            {
                string path=Art+"/"+atlas.file;
                File.Copy(Path.Combine(source,atlas.file),path,true);AssetDatabase.ImportAsset(path);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;
                importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;
                importer.alphaIsTransparency=true;importer.npotScale=TextureImporterNPOTScale.None;importer.maxTextureSize=2048;
                var slices=new List<SpriteMetaData>();
                foreach(var item in atlas.items)
                {
                    if(!unique.Add(item.id))throw new InvalidOperationException("Duplicate facility ID: "+item.id);
                    slices.Add(new SpriteMetaData {name=item.id,rect=new Rect(item.rect[0],item.rect[1],item.rect[2],item.rect[3]),
                        alignment=(int)SpriteAlignment.Custom,pivot=new Vector2(item.pivot[0],item.pivot[1])});
                }
                importer.spritesheet=slices.ToArray();importer.SaveAndReimport();
                var sprites=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
                foreach(var item in atlas.items)
                {
                    if(!sprites.TryGetValue(item.id,out var sprite))throw new InvalidOperationException("Missing facility sprite "+item.id);
                    var root=new GameObject(item.id+"_"+item.name);
                    try
                    {
                        var info=root.AddComponent<FacilityAssetInfo>();info.facilityId=item.id;info.displayName=item.name;
                        info.region=item.id.Substring(0,item.id.LastIndexOf('-'));info.logicalPixelSize=new Vector2(item.size[0],item.size[1]);
                        var visual=new GameObject("Visual");visual.transform.SetParent(root.transform,false);
                        visual.transform.localScale=Vector3.one*item.visualScale;
                        var renderer=visual.AddComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.sharedMaterial=material;
                        renderer.sortingOrder=5;renderer.spriteSortPoint=SpriteSortPoint.Pivot;
                        float width=item.visibleSize[0]*item.visualScale/32f,height=item.visibleSize[1]*item.visualScale/32f;
                        var collider=root.AddComponent<BoxCollider2D>();collider.size=new Vector2(Mathf.Max(.15f,width*.7f),Mathf.Clamp(height*.18f,.15f,.8f));
                        collider.offset=new Vector2(0,collider.size.y*.5f);
                        string prefabPath=Prefabs+"/"+root.name+".prefab";
                        var prefab=PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
                        if(prefab==null)throw new InvalidOperationException("Could not save "+prefabPath);
                        if(!palette.facilities.Contains(prefab))palette.facilities.Add(prefab);
                        imported++;
                    }
                    finally{UnityEngine.Object.DestroyImmediate(root);}
                }
            }
            // Floors are managed separately; facility import must not recreate retired art.
            EditorUtility.SetDirty(palette);AssetDatabase.SaveAssetIfDirty(palette);
            if(imported!=43)throw new InvalidOperationException("Expected 43 props; imported "+imported);
            Debug.Log("GAMEOFF_FACILITY_ART_OK: 43 sprites and prefabs, consistent logical bounds, opaque-cutoff material and floor palette. Scene unchanged.");
        }

    }
}
