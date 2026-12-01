using System;
using System.IO;
using System.Linq;
using System.Reflection;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace GameOff.Editor.Maps
{
    public static class SceneFacilityPlacementValidation
    {
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
        [MenuItem("GameOff/Maps/Validate Scene Facility Placement")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("退出 Play 后运行测试。");
            var paths=new[]{"Assets/GameOff/Maps/Station/Rooms/F06.asset","Assets/GameOff/Scenes/RightWalkDemo.scene","Assets/GameOff/Prefabs/Station/F06.prefab","Assets/GameOff/Prefabs/Station/WhiteCapeStation.prefab"};
            var hashes=paths.ToDictionary(p=>p,p=>File.ReadAllBytes(p));
            string dir="Assets/GameOff/Editor/PlacementTest_"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            var active=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            GameObject ghost=null;
            try
            {
                var layout=ScriptableObject.CreateInstance<MapLayout>();layout.size=new Vector2Int(20,20);layout.roomId="PlacementTest";
                var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameOff/Prefabs/F06NewLayout/teeD.prefab");
                layout.Place(source,new Vector2Int(1,1),0,Vector2.one);AssetDatabase.CreateAsset(layout,dir+"/Layout.asset");
                var root=MapLayoutFactory.Create(layout,null,(p,t)=>(GameObject)PrefabUtility.InstantiatePrefab(p,t));SceneManager.MoveGameObjectToScene(root,scene);
                root.transform.position=new Vector3(68,10,0);var room=root.GetComponent<MapLayoutRoot>();var facilities=root.transform.Find("Facilities");
                EditorSceneManager.SaveScene(scene,dir+"/Test.scene");
                var existing=facilities.GetChild(0);var originalJson=EditorJsonUtility.ToJson(existing);int instance=existing.gameObject.GetInstanceID();string data=MapLayoutJson.Export(layout);
                var pixel=SceneFacilityPlacement.Snap(new Vector3(5.13f,6.08f,0),Vector2.one,FacilitySnap.Pixel);
                Check(Mathf.Abs(pixel.x*32-Mathf.Round(pixel.x*32))<.001f,"Pixel X grid failed");
                Check(Mathf.Abs(pixel.y*32-Mathf.Round(pixel.y*32))<.001f,"Pixel Y grid failed");
                Check(SceneFacilityPlacement.Snap(new Vector3(3.2f,4.8f),Vector2.one,FacilitySnap.Cell)==new Vector3(3.5f,4.5f,0),"Cell center failed");
                Check(SceneFacilityPlacement.Snap(new Vector3(3.2f,4.8f),Vector2.one,FacilitySnap.HalfCell)==new Vector3(3,5,0),"Half cell failed");
                var a=SceneFacilityPlacement.Place(room,source,pixel,90,new Vector2(1.25f,1.25f));
                Check(facilities.childCount==2,"Not incremental");Check(SceneLayoutSync.PrefabOf(a)==source,"Prefab link lost");
                var b=SceneFacilityPlacement.Place(room,source,new Vector3(9.5f,6.5f,0),0,Vector2.one);
                Check(a.GetComponent<FacilityPlacement>().PlacementId!=b.GetComponent<FacilityPlacement>().PlacementId,"IDs not unique");
                Undo.PerformUndo();Check(facilities.childCount==2,"Single-placement undo failed");Undo.PerformRedo();Check(facilities.childCount==3,"Redo failed");
                var pos=a.transform.localPosition;var step=SceneFacilityPlacement.Step(Vector2.one,FacilitySnap.Pixel);
                SceneFacilityPlacement.Move(room,a,pos+new Vector3(step.x,0,0));Check(Mathf.Abs(a.transform.localPosition.x-pos.x-1f/32)<.00001f,"Pixel nudge failed");
                Undo.PerformUndo();Check(Vector3.Distance(a.transform.localPosition,pos)<.0001f,"Move undo failed");
                bool blocked=false;try{SceneFacilityPlacement.Place(room,source,new Vector3(-1,2,0),0,Vector2.one);}catch(InvalidOperationException){blocked=true;}
                Check(blocked&&facilities.childCount==3,"Invalid placement mutated scene");
                // Real preview uses complete sprite geometry; no textureRect stretching.
                ghost=new GameObject("TestVisualOnly");
                typeof(SceneFacilityPaletteWindow).GetMethod("CopyVisuals",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{source.transform,ghost.transform});
                ghost.transform.position=a.transform.position;ghost.transform.rotation=a.transform.rotation;ghost.transform.localScale=a.transform.lossyScale;
                var visual=ghost.GetComponentInChildren<SpriteRenderer>();var actual=a.GetComponentInChildren<SpriteRenderer>();
                Check(visual.sprite==actual.sprite&&Vector3.Distance(visual.bounds.center,actual.bounds.center)<.0001f&&Vector3.Distance(visual.bounds.size,actual.bounds.size)<.0001f,"Ghost geometry mismatch");
                Check(ghost.GetComponentsInChildren<MonoBehaviour>(true).Length==0&&ghost.GetComponentsInChildren<Collider2D>(true).Length==0,"Ghost has gameplay side effects");
                Check(existing.gameObject.GetInstanceID()==instance&&EditorJsonUtility.ToJson(existing)==originalJson,"Existing object changed");
                Check(MapLayoutJson.Export(layout)==data,"Placement wrote layout implicitly");
                var review=SceneLayoutSync.Inspect(room);Check(review.CanSave&&review.rows.Count(r=>r.added)==2,"New objects not ready for incremental sync");
                foreach(var p in paths)Check(hashes[p].SequenceEqual(File.ReadAllBytes(p)),"Production file modified: "+p);
                Debug.Log("SCENE_PLACEMENT_PASS: full/half/pixel snap; incremental placement; prefab link and unique IDs; Undo/Redo; nudge; invalid placement blocked; ghost matches real bounds; original objects/layout unchanged; sync integration; production files unchanged.");
            }
            finally
            {
                if(ghost!=null)Object.DestroyImmediate(ghost);
                if(scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);
                if(active.IsValid()&&active.isLoaded)SceneManager.SetActiveScene(active);AssetDatabase.DeleteAsset(dir);
            }
        }
    }
}
