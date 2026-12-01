using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class SceneLayoutSync
    {
        public sealed class Row
        {
            public GameObject obj, prefab;
            public MapFacility value;
            public string note, error;
            public bool changed, added, needsBinding;
        }
        public sealed class Review
        {
            public MapLayoutRoot room;
            public string layoutSnapshot, sceneSnapshot;
            public List<Row> rows=new List<Row>();
            public List<string> errors=new List<string>();
            public List<MapFacility> missing=new List<MapFacility>();
            public bool CanSave => errors.Count==0 && rows.All(r=>string.IsNullOrEmpty(r.error));
        }
        public static string ObjectId(GameObject obj) => GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
        public static string SceneSnapshot(MapLayoutRoot room)
        {
            // Include inactive objects and non-Transform overrides: reject stale reviews.
            return string.Join("\n",room.GetComponentsInChildren<Component>(true).Select(c=>c==null?"MissingScript":
                c.GetInstanceID()+":"+EditorJsonUtility.ToJson(c)));
        }
        public static GameObject PrefabOf(GameObject obj)
        {
            if(PrefabUtility.GetNearestPrefabInstanceRoot(obj)==obj)
                return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(obj));
            return null;
        }
        static bool Same(MapFacility a,MapFacility b,Vector2 size)
        {
            Vector2 pa=new Vector2(a.cell.x+.5f+a.offset.x,a.cell.y+.5f+a.offset.y);
            Vector2 pb=new Vector2(b.cell.x+.5f+b.offset.x,b.cell.y+.5f+b.offset.y);
            return a.prefab==b.prefab && Vector2.Distance(Vector2.Scale(pa,size),Vector2.Scale(pb,size))<.0001f
                && Mathf.Abs(Mathf.DeltaAngle(a.rotation,b.rotation))<.001f && Vector2.Distance(a.scale,b.scale)<.0001f;
        }
        static MapFacility Read(Transform t,MapLayout layout,GameObject prefab)
        {
            Vector2 units=new Vector2(t.localPosition.x/layout.cellSize.x,t.localPosition.y/layout.cellSize.y);
            var cell=new Vector2Int(Mathf.FloorToInt(units.x),Mathf.FloorToInt(units.y));
            return new MapFacility{prefab=prefab,cell=cell,offset=units-(Vector2)cell-Vector2.one*.5f,
                rotation=t.localEulerAngles.z,scale=new Vector2(t.localScale.x,t.localScale.y)};
        }
        // Explicit choices: existing placement ID, or empty string to register a new object.
        public static Review Inspect(MapLayoutRoot room,Dictionary<int,string> choices=null)
        {
            if(room==null||room.layout==null)throw new InvalidOperationException("请选择带 MapLayoutRoot 的场景房间。");
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorUtility.IsPersistent(room))
                throw new InvalidOperationException("请退出 Play，选择场景实例，不能直接回写 Prefab 资产。");
            var r=new Review{room=room,layoutSnapshot=EditorJsonUtility.ToJson(room.layout),sceneSnapshot=SceneSnapshot(room)};
            var layout=room.layout;layout.ValidateData();
            var parent=room.transform.Find("Facilities");
            if(parent==null){r.errors.Add("未找到 Facilities，禁止空场景回写。");return r;}
            if(parent.localPosition.sqrMagnitude>.000001f||Quaternion.Angle(parent.localRotation,Quaternion.identity)>.001f||
                Vector3.Distance(parent.localScale,Vector3.one)>.0001f)
                r.errors.Add("Facilities 容器存在变换；请先由开发确认坐标，不能静默归零。");
            if(string.IsNullOrEmpty(room.gameObject.scene.path))r.errors.Add("请先保存当前场景，使实例身份可持久化。");
            var used=new HashSet<string>();
            foreach(Transform t in parent)
            {
                var row=new Row{obj=t.gameObject,prefab=PrefabOf(t.gameObject)};r.rows.Add(row);
                var marker=t.GetComponent<FacilityPlacement>();
                if(row.prefab==null){row.error="无独立 Prefab 来源；请先保存为设施 Prefab 并接回实例。";continue;}
                if(t.localScale.x<=0||t.localScale.y<=0||Mathf.Abs(t.localScale.z-1)>.0001f||Mathf.Abs(t.localPosition.z)>.0001f||
                    Mathf.Abs(Mathf.DeltaAngle(t.localEulerAngles.x,0))>.001f||Mathf.Abs(Mathf.DeltaAngle(t.localEulerAngles.y,0))>.001f)
                {row.error="仅支持 XY 平移、Z 轴旋转与正 XY 缩放；检测到其他变换。";continue;}
                row.value=Read(t,layout,row.prefab);
                if(!layout.Contains(row.value.cell)){row.error="落点超出布局边界，未自动裁切或移动。";continue;}
                bool chosen=choices!=null&&choices.TryGetValue(t.gameObject.GetInstanceID(),out _);
                string id=null;
                if(chosen)id=choices[t.gameObject.GetInstanceID()];
                else if(marker!=null)
                {
                    if(marker.Layout!=layout){row.error="实例属于其他布局；请明确选择匹配记录或登记为新设施。";continue;}
                    // A duplicated serialized component retains the original global ID.
                    bool originalPresent=!string.IsNullOrEmpty(marker.SceneObjectId)&&marker.SceneObjectId!=ObjectId(t.gameObject)
                        && parent.GetComponentsInChildren<FacilityPlacement>(true).Any(m=>m!=marker&&m.PlacementId==marker.PlacementId&&ObjectId(m.gameObject)==marker.SceneObjectId);
                    if(originalPresent){id="";row.note="检测到复制实例，将分配新 ID";}
                    else id=marker.PlacementId;
                }
                else
                {
                    var candidates=layout.facilities.Where(f=>Same(f,row.value,layout.cellSize)).ToArray();
                    if(candidates.Length==1)id=candidates[0].id;
                    else {row.error="未绑定或匹配不唯一：请选择原布局记录，或明确登记为新增。";continue;}
                }
                if(string.IsNullOrEmpty(id))id=Guid.NewGuid().ToString("N");
                if(!used.Add(id)){row.error="实例 ID 重复：请把复制件明确登记为新增。";continue;}
                row.value.id=id;
                var previous=layout.facilities.FirstOrDefault(f=>f.id==id);
                row.added=previous==null;row.changed=row.added||!Same(previous,row.value,layout.cellSize);
                row.needsBinding=marker==null||marker.PlacementId!=id||marker.Layout!=layout||marker.SourcePrefab!=row.prefab||marker.SceneObjectId!=ObjectId(t.gameObject);
                if(row.note==null)row.note=row.added?"新增":row.changed?"更新位置/旋转/缩放/Prefab":"保持原记录";
            }
            r.missing=layout.facilities.Where(f=>!used.Contains(f.id)).ToList();
            foreach(var misplaced in room.GetComponentsInChildren<FacilityPlacement>(true))
                if(misplaced.transform.parent!=parent)r.errors.Add("已登记设施不在 Facilities 直接子级："+misplaced.name+"；请核对父级，未自动删除。");
            return r;
        }
        static void CopyAsset(string path,string folder)
        {
            if(string.IsNullOrEmpty(path)||!File.Exists(path))return;
            string target=Path.Combine(folder,path);Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(path,target,true);if(File.Exists(path+".meta"))File.Copy(path+".meta",target+".meta",true);
        }
        public static string Save(Review r)
        {
            if(r==null||!r.CanSave)throw new InvalidOperationException("先解决差异列表中的错误。");
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("运行时禁止回写。");
            if(r.layoutSnapshot!=EditorJsonUtility.ToJson(r.room.layout)||r.sceneSnapshot!=SceneSnapshot(r.room))
                throw new InvalidOperationException("检查后场景或布局又发生变化，请重新检查差异，未写入任何数据。");
            var layout=r.room.layout;
            string folder=Path.GetFullPath("../design/recovery/scene_sync_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"layout_before.json"),MapLayoutJson.Export(layout));
            CopyAsset(AssetDatabase.GetAssetPath(layout),folder);
            CopyAsset(r.room.gameObject.scene.path,folder);
            CopyAsset(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(r.room.gameObject),folder);
            var outer=PrefabUtility.GetOutermostPrefabInstanceRoot(r.room.gameObject);
            if(outer!=null)CopyAsset(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(outer),folder);
            foreach(var path in r.rows.Select(x=>AssetDatabase.GetAssetPath(x.prefab)).Distinct())CopyAsset(path,folder);
            File.WriteAllText(Path.Combine(folder,"scene_components_before.txt"),r.sceneSnapshot);
            // Capture unsaved scene changes as a separate copy before touching IDs.
            string snapshot="Assets/GameOff/Scenes/SceneSyncSnapshot_"+Guid.NewGuid().ToString("N")+".scene";
            try
            {
                if(!EditorSceneManager.SaveScene(r.room.gameObject.scene,snapshot,true))throw new IOException("场景快照保存失败，未回写。");
                CopyAsset(snapshot,folder);
            }
            finally{if(File.Exists(snapshot))AssetDatabase.DeleteAsset(snapshot);}
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Scene to MapLayout (设施增量回写)");
            Undo.RegisterCompleteObjectUndo(layout,"Scene to MapLayout");
            try
            {
                foreach(var row in r.rows)
                {
                    var old=layout.facilities.FirstOrDefault(f=>f.id==row.value.id);
                    if(old==null)layout.facilities.Add(row.value);
                    else if(row.changed){old.prefab=row.value.prefab;old.cell=row.value.cell;old.offset=row.value.offset;old.rotation=row.value.rotation;old.scale=row.value.scale;}
                    if(row.needsBinding)
                    {
                        var marker=row.obj.GetComponent<FacilityPlacement>();
                        if(marker==null)marker=Undo.AddComponent<FacilityPlacement>(row.obj);else Undo.RecordObject(marker,"Bind facility identity");
                        marker.Bind(layout,row.value.id,row.prefab,ObjectId(row.obj));EditorUtility.SetDirty(marker);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                    }
                }
                layout.ValidateData();EditorUtility.SetDirty(layout);AssetDatabase.SaveAssetIfDirty(layout);
                EditorSceneManager.MarkSceneDirty(r.room.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                File.WriteAllText(Path.Combine(folder,"result.txt"),"Only facilities added/updated; missing records retained; scene needs Ctrl+S.\n"+string.Join("\n",r.rows.Select(x=>x.value.id+" "+x.note)));
                return folder;
            }
            catch{Undo.RevertAllDownToGroup(group);EditorUtility.SetDirty(layout);AssetDatabase.SaveAssetIfDirty(layout);throw;}
        }
    }
}
