using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace GameOff.Editor.Maps
{
    public static class SceneLayoutSyncValidation
    {
        static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
        static void Reject(Action action,string message)
        {bool rejected=false;try{action();}catch(InvalidOperationException){rejected=true;}Require(rejected,message);}
        [MenuItem("GameOff/Maps/Validate Scene to MapLayout")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("退出 Play 再测试。");
            string folder="Assets/GameOff/Editor/SyncValidation_"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var active=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            var protectedPaths=new[]{"Assets/GameOff/Maps/Station/Rooms/F06.asset","Assets/GameOff/Scenes/RightWalkDemo.scene","Assets/GameOff/Prefabs/Station/F06.prefab","Assets/GameOff/Prefabs/Station/WhiteCapeStation.prefab"};
            var before=protectedPaths.ToDictionary(p=>p,p=>File.ReadAllBytes(p));
            try
            {
                var layout=ScriptableObject.CreateInstance<MapLayout>();layout.roomId="SyncTest";layout.size=new Vector2Int(20,20);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameOff/Prefabs/F06Equipment/After/tank.prefab");
                var first=layout.Place(prefab,new Vector2Int(2,2),0,Vector2.one);first.id="original-A";
                var second=layout.Place(prefab,new Vector2Int(7,2),0,Vector2.one);second.id="original-B";
                AssetDatabase.CreateAsset(layout,folder+"/Layout.asset");
                var root=MapLayoutFactory.Create(layout,null,(p,t)=>(GameObject)PrefabUtility.InstantiatePrefab(p,t));SceneManager.MoveGameObjectToScene(root,scene);
                var room=root.GetComponent<MapLayoutRoot>();var parent=root.transform.Find("Facilities");
                string scenePath=folder+"/Test.scene";EditorSceneManager.SaveScene(scene,scenePath);
                var a=parent.GetChild(0);var b=parent.GetChild(1);int oldInstance=a.gameObject.GetInstanceID();
                // Legacy objects without instance metadata: exact transforms match safely.
                Object.DestroyImmediate(a.GetComponent<FacilityPlacement>());Object.DestroyImmediate(b.GetComponent<FacilityPlacement>());
                var review=SceneLayoutSync.Inspect(room);Require(review.CanSave&&review.rows.All(r=>r.needsBinding&&!r.changed),"Legacy exact binding failed");
                SceneLayoutSync.Save(review);Require(layout.facilities.Count==2&&a.gameObject.GetInstanceID()==oldInstance,"Binding rebuilt existing objects");
                a.localPosition+=new Vector3(.25f,.5f,0);a.localRotation=Quaternion.Euler(0,0,90);a.localScale=new Vector3(1.25f,1.25f,1);
                review=SceneLayoutSync.Inspect(room);Require(review.CanSave&&review.rows.Count(r=>r.changed)==1,"Transform diff incorrect");
                SceneLayoutSync.Save(review);Require(Mathf.Abs(layout.facilities[0].offset.x-.25f)<.001f&&Mathf.Abs(layout.facilities[0].rotation-90)<.001f,"Transform roundtrip failed");
                Require(second.cell==new Vector2Int(7,2)&&second.scale==Vector2.one,"Other record changed");
                Undo.PerformUndo();Require(Mathf.Abs(layout.facilities.First(f=>f.id=="original-A").rotation)<.001f,"Undo layout failed");
                Undo.PerformRedo();Require(Mathf.Abs(layout.facilities.First(f=>f.id=="original-A").rotation-90)<.001f,"Redo layout failed");
                // Duplicating a registered instance must not reuse its original ID.
                var clone=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);clone.transform.localPosition=new Vector3(12.5f,2.5f,0);
                var m=a.GetComponent<FacilityPlacement>();clone.AddComponent<FacilityPlacement>().Bind(layout,m.PlacementId,prefab,m.SceneObjectId);
                review=SceneLayoutSync.Inspect(room);Require(review.CanSave&&review.rows.Count(r=>r.added)==1,"Clone detection failed");
                SceneLayoutSync.Save(review);Require(clone.GetComponent<FacilityPlacement>().PlacementId!=m.PlacementId&&layout.facilities.Count==3,"Duplicate ID retained");
                b.gameObject.SetActive(false);Require(SceneLayoutSync.Inspect(room).missing.Count==0,"Inactive object treated as deleted");
                Object.DestroyImmediate(b.gameObject);review=SceneLayoutSync.Inspect(room);Require(review.missing.Count==1,"Missing not reported");SceneLayoutSync.Save(review);
                Require(layout.facilities.Any(f=>f.id=="original-B"),"Missing item was deleted");
                review=SceneLayoutSync.Inspect(room);a.localPosition+=Vector3.right;Reject(()=>SceneLayoutSync.Save(review),"Scene conflict not blocked");a.localPosition-=Vector3.right;
                review=SceneLayoutSync.Inspect(room);layout.size+=Vector2Int.one;Reject(()=>SceneLayoutSync.Save(review),"Layout conflict not blocked");layout.size-=Vector2Int.one;
                a.localPosition=new Vector3(-1,2,0);Require(!SceneLayoutSync.Inspect(room).CanSave,"Out of bounds accepted");a.localPosition=new Vector3(2.75f,3,0);
                var unknown=new GameObject("Unknown");unknown.transform.SetParent(parent,false);Require(!SceneLayoutSync.Inspect(room).CanSave,"Unknown prefab accepted");Object.DestroyImmediate(unknown);
                // New unregistered same-prefab object requires an explicit decision.
                var fresh=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);fresh.transform.localPosition=new Vector3(15.5f,3.5f,0);
                Require(!SceneLayoutSync.Inspect(room).CanSave,"Unregistered addition silently inferred");
                var choices=new Dictionary<int,string>{{fresh.GetInstanceID(),""}};review=SceneLayoutSync.Inspect(room,choices);Require(review.CanSave,"Explicit new binding rejected");SceneLayoutSync.Save(review);
                EditorSceneManager.SaveScene(scene,scenePath);
                string id=fresh.GetComponent<FacilityPlacement>().PlacementId;EditorSceneManager.CloseScene(scene,true);
                scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
                Require(scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FacilityPlacement>(true)).Any(x=>x.PlacementId==id),"Instance identity lost after reload");
                Require(layout.facilities.Count==4,"Final count mismatch");
                foreach(var p in protectedPaths)Require(before[p].SequenceEqual(File.ReadAllBytes(p)),"Production asset changed: "+p);
                string report=Path.GetFullPath("../design/scene_sync_validation.txt");
                File.WriteAllText(report,"PASS: legacy exact binding; move/rotate/scale; preserve originals; Undo/Redo; clone unique ID; inactive retained; missing retained; scene/layout conflicts rejected; out-of-bounds/unknown blocked; explicit new object; scene reload identity; production assets unchanged.\n"+DateTime.Now.ToString("s"));
                Debug.Log("SCENE_LAYOUT_SYNC_VALIDATION_PASS");
            }
            finally
            {
                if(scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);
                if(active.IsValid()&&active.isLoaded)SceneManager.SetActiveScene(active);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
