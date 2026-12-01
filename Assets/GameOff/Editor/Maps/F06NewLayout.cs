using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using GameOff.Maps;
using Object=UnityEngine.Object;
namespace GameOff.Editor.Maps {
public static class F06NewLayout {
const string Art="Assets/GameOff/Art/F06/NewLayout";
const string Pref="Assets/GameOff/Prefabs/F06NewLayout";
static Dictionary<string,GameObject> assets=new Dictionary<string,GameObject>();
static MapLayout map;static int id;
public static void Apply(){
Directory.CreateDirectory(Pref);AssetDatabase.Refresh();
foreach(string file in Directory.GetFiles(Art,"*.png")){
string path=file.Replace('\\','/');string key=Path.GetFileNameWithoutExtension(path);
var im=(TextureImporter)AssetImporter.GetAtPath(path);im.textureType=TextureImporterType.Sprite;im.spriteImportMode=SpriteImportMode.Single;im.spritePixelsPerUnit=32;im.filterMode=FilterMode.Point;im.mipmapEnabled=false;im.npotScale=TextureImporterNPOTScale.None;im.textureCompression=TextureImporterCompression.Uncompressed;im.alphaIsTransparency=true;im.SaveAndReimport();
var go=new GameObject(key);var sr=go.AddComponent<SpriteRenderer>();sr.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);sr.sortingOrder=6;
var info=go.AddComponent<FacilityAssetInfo>();info.facilityId="F06N-"+key;info.displayName=key;info.region="F06";
var box=go.AddComponent<BoxCollider2D>();box.size=key.StartsWith("pump")?new Vector2(1.5f,1.1f):key=="filter"||key=="valve"?new Vector2(.65f,1.8f):new Vector2(.7f,.4f);
go.AddComponent<FacilityProximityFade>().MinimumSortingOrder=6;
assets[key]=PrefabUtility.SaveAsPrefabAsset(go,Pref+"/"+key+".prefab");Object.DestroyImmediate(go);
}
foreach(var key in new[]{"tank","pipeH","pipeV"})assets[key]=AssetDatabase.LoadAssetAtPath<GameObject>(F06FacilityDesigner.Prefabs+"/After/"+key+".prefab");
var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);map=station.parts.Single(p=>p.id=="F06").layout;
string backup=Path.GetFullPath("../design/station_layouts/F06_svg/before_new_layout.json");if(!File.Exists(backup))File.WriteAllText(backup,MapLayoutJson.Export(map));
Undo.RecordObject(map,"Rebuild F06 from f06new.svg");map.facilities.Clear();id=0;
Put("tank",3.5f,13);Put("tank",10.5f,13);
Put("elbowRU",3.5f,12);Put("elbowLU",10.5f,12);Put("teeD",7,12);
V(3.5f,12.5f,13);V(10.5f,12.5f,13);H(4,6.5f,12);H(7.5f,10,12);
V(7,11,11.5f);Put("filter",7,10);
Put("teeU",7,8.5f);Put("elbowRD",4,8.5f);Put("elbowLD",10,8.5f);H(4.5f,6.5f,8.5f);H(7.5f,9.5f,8.5f);
V(4,7.5f,8);V(10,7.5f,8);Put("pumpA",4.375f,6.625f);Put("pumpB",10.375f,6.625f);
V(4,5.5f,5.75f);V(10,5.5f,5.75f);Put("elbowRU",4,5);Put("elbowLU",10,5);Put("teeD",7,5);H(4.5f,6.5f,5);H(7.5f,9.5f,5);
Put("teeU",7,4,270);Put("pressure",8.5f,4.09375f);H(7.5f,8,4);
Put("flow",7,3);Put("valve",7,1.5f);V(7,.25f,.5f);
EditorUtility.SetDirty(map);AssetDatabase.SaveAssets();
// Rebuild only F06; other rooms and their hand edits are preserved.
var fresh=MapLayoutFactory.Create(map,null,(p,t)=>(GameObject)PrefabUtility.InstantiatePrefab(p,t));
PrefabUtility.SaveAsPrefabAsset(fresh,StationLayoutBuilder.Prefabs+"/F06.prefab");Object.DestroyImmediate(fresh);
string stationPath=StationLayoutBuilder.Prefabs+"/WhiteCapeStation.prefab";
var contents=PrefabUtility.LoadPrefabContents(stationPath);try{Replace(contents.transform);PrefabUtility.SaveAsPrefabAsset(contents,stationPath);}finally{PrefabUtility.UnloadPrefabContents(contents);}
foreach(var root in Object.FindObjectsOfType<StationAssemblyRoot>()){
if(!PrefabUtility.IsPartOfPrefabInstance(root.gameObject))Replace(root.transform);
root.RefreshWalls();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);EditorSceneManager.SaveScene(root.gameObject.scene);
}
File.WriteAllText(Path.GetFullPath("../design/station_layouts/json/F06.json"),MapLayoutJson.Export(map));
F06FacilityDesigner.Capture();F06FacilityDesigner.FocusRoom();AssetDatabase.SaveAssets();
}
static void Replace(Transform root){var old=root.Find("Map_F06");if(old==null)return;var pos=old.localPosition;Object.DestroyImmediate(old.gameObject);var obj=MapLayoutFactory.Create(map,root,(p,t)=>(GameObject)PrefabUtility.InstantiatePrefab(p,t));obj.transform.localPosition=pos;}
static void Put(string key,float x,float y,int rotation=0,Vector2? scale=null){var cell=new Vector2Int(Mathf.FloorToInt(x),Mathf.Max(0,Mathf.FloorToInt(y)));var item=map.Place(assets[key],cell,rotation,scale??Vector2.one);item.id="F06N_"+(id++).ToString("D3");item.offset=new Vector2(x-cell.x-.5f,y-cell.y-.5f);}
static void H(float a,float b,float y){for(float x=a;x<b-.001f;){float len=Mathf.Min(1,b-x);Put("pipeH",x+len/2,y,0,new Vector2(len,1));x+=len;}}
static void V(float x,float a,float b){for(float y=a;y<b-.001f;){float len=Mathf.Min(1,b-y);Put("pipeV",x,y+len/2,0,new Vector2(1,len));y+=len;}}
}}

