using System;
using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace GameOff.Editor.Maps
{
    public enum FacilitySnap { Free, Cell, HalfCell, Pixel }
    public static class SceneFacilityPlacement
    {
        public static Vector3 Snap(Vector3 p,Vector2 cellSize,FacilitySnap mode)
        {
            if(mode==FacilitySnap.Cell){p.x=(Mathf.Round(p.x/cellSize.x-.5f)+.5f)*cellSize.x;p.y=(Mathf.Round(p.y/cellSize.y-.5f)+.5f)*cellSize.y;}
            else if(mode==FacilitySnap.HalfCell){p.x=Mathf.Round(p.x/(cellSize.x*.5f))*cellSize.x*.5f;p.y=Mathf.Round(p.y/(cellSize.y*.5f))*cellSize.y*.5f;}
            else if(mode==FacilitySnap.Pixel){p.x=Mathf.Round(p.x*32)/32;p.y=Mathf.Round(p.y*32)/32;}
            p.z=0;return p;
        }
        public static Vector2 Step(Vector2 cellSize,FacilitySnap mode)
        {return mode==FacilitySnap.Cell?cellSize:mode==FacilitySnap.HalfCell?cellSize*.5f:Vector2.one/32;}
        public static Transform Parent(MapLayoutRoot room)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("退出 Play 后才能放置。");
            if(room==null||room.layout==null||EditorUtility.IsPersistent(room)||string.IsNullOrEmpty(room.gameObject.scene.path))
                throw new InvalidOperationException("请选择已保存场景中的 MapLayoutRoot 房间。");
            var parent=room.transform.Find("Facilities");
            if(parent==null||parent.localPosition.sqrMagnitude>.000001f||Quaternion.Angle(parent.localRotation,Quaternion.identity)>.001f||Vector3.Distance(parent.localScale,Vector3.one)>.0001f)
                throw new InvalidOperationException("Facilities 容器缺失或有额外变换，请先核对；不会自动修改它。");
            return parent;
        }
        public static bool InBounds(MapLayoutRoot room,Vector3 p)
        {return room.layout.Contains(new Vector2Int(Mathf.FloorToInt(p.x/room.layout.cellSize.x),Mathf.FloorToInt(p.y/room.layout.cellSize.y)));}
        public static string PrefabError(GameObject prefab)
        {
            if(prefab==null||!EditorUtility.IsPersistent(prefab)||!PrefabUtility.IsPartOfPrefabAsset(prefab))return "请选择 Project 中的设施 Prefab 资产。";
            if(prefab.GetComponentsInChildren<SpriteRenderer>(true).Length==0)return "该 Prefab 没有 SpriteRenderer，当前工具只支持 2D 设施。";
            return null;
        }
        public static GameObject Place(MapLayoutRoot room,GameObject prefab,Vector3 localPosition,float angle,Vector2 scale)
        {
            var parent=Parent(room);string error=PrefabError(prefab);if(error!=null)throw new InvalidOperationException(error);
            if(!InBounds(room,localPosition)||scale.x<=0||scale.y<=0)throw new InvalidOperationException("设施锚点超出房间或缩放无效。");
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Place scene facility");
            try
            {
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
                Undo.RegisterCreatedObjectUndo(obj,"Place scene facility");
                obj.transform.localPosition=new Vector3(localPosition.x,localPosition.y,0);
                obj.transform.localRotation=Quaternion.Euler(0,0,angle);obj.transform.localScale=new Vector3(scale.x,scale.y,1);
                var marker=obj.GetComponent<FacilityPlacement>();if(marker==null)marker=Undo.AddComponent<FacilityPlacement>(obj);else Undo.RecordObject(marker,"Set new facility identity");
                marker.Bind(room.layout,Guid.NewGuid().ToString("N"),prefab,SceneLayoutSync.ObjectId(obj));
                if(!obj.TryGetComponent<GroundMapVisual>(out _) && !obj.TryGetComponent<FacilityProximityFade>(out _))
                    Undo.AddComponent<FacilityProximityFade>(obj);
                RefreshDisplay(obj,room);
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                EditorSceneManager.MarkSceneDirty(room.gameObject.scene);Undo.CollapseUndoOperations(group);
                return obj;
            }
            catch{Undo.RevertAllDownToGroup(group);throw;}
        }
        public static void Move(MapLayoutRoot room,GameObject obj,Vector3 localPosition)
        {
            var parent=Parent(room);
            if(obj==null||obj.transform.parent!=parent||obj.GetComponent<FacilityPlacement>()==null)
                throw new InvalidOperationException("请选择本房间已登记的设施根对象。");
            if(!InBounds(room,localPosition))throw new InvalidOperationException("移动后的锚点超出房间，已取消。");
            Undo.RecordObject(obj.transform,"Move scene facility");obj.transform.localPosition=new Vector3(localPosition.x,localPosition.y,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);RefreshDisplay(obj,room);EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        }
        public static void RefreshDisplay(GameObject obj,MapLayoutRoot room)
        {
            if(obj.TryGetComponent<GroundMapVisual>(out _))return;
            var fade=obj.GetComponent<FacilityProximityFade>();float y=fade!=null?fade.GroundAnchor.y:obj.transform.position.y;
            var info=obj.GetComponent<FacilityAssetInfo>();
            foreach(var sr in obj.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sr.sortingOrder=GroundOcclusion.DepthOrder(y);
                if(info!=null&&info.facilityId.StartsWith("F06R-pipe")&&room.layout.floorAppearance!=null)sr.color=room.layout.floorAppearance.pipeTint;
                if(PrefabUtility.IsPartOfPrefabInstance(sr))PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }
        }
    }
}
