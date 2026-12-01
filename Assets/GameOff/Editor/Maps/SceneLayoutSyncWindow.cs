using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEngine;

namespace GameOff.Editor.Maps
{
    public sealed class SceneLayoutSyncWindow:EditorWindow
    {
        [SerializeField] MapLayoutRoot room;
        SceneLayoutSync.Review review;
        readonly Dictionary<int,string> choices=new Dictionary<int,string>();
        Vector2 scroll;
        string message;
        [MenuItem("GameOff/Maps/Scene to MapLayout")]
        public static void Open()
        {
            var w=GetWindow<SceneLayoutSyncWindow>("场景回写布局");w.minSize=new Vector2(640,420);
            if(Selection.activeGameObject!=null)w.room=Selection.activeGameObject.GetComponentInParent<MapLayoutRoot>();
        }
        void OnEnable(){Undo.undoRedoPerformed+=Invalidate;}
        void OnDisable(){Undo.undoRedoPerformed-=Invalidate;}
        void Invalidate(){review=null;Repaint();}
        void Check()
        {
            try{review=SceneLayoutSync.Inspect(room,choices);message=null;}
            catch(Exception ex){review=null;message=ex.Message;}
        }
        void OnGUI()
        {
            EditorGUILayout.HelpBox("只将当前房间 Facilities 的 Prefab 引用与根变换回写布局。不会重建场景，不会自动删除缺失记录，也不回写地板/墙或 Prefab 子物体与组件参数。",MessageType.Info);
            var next=(MapLayoutRoot)EditorGUILayout.ObjectField("场景房间",room,typeof(MapLayoutRoot),true);
            if(next!=room){room=next;review=null;choices.Clear();}
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("使用当前选中房间"))
                {room=Selection.activeGameObject!=null?Selection.activeGameObject.GetComponentInParent<MapLayoutRoot>():null;review=null;choices.Clear();}
                using(new EditorGUI.DisabledScope(room==null||EditorApplication.isPlayingOrWillChangePlaymode))
                    if(GUILayout.Button("检查场景差异"))Check();
            }
            if(EditorApplication.isPlayingOrWillChangePlaymode)EditorGUILayout.HelpBox("请退出 Play 再使用回写。",MessageType.Warning);
            if(!string.IsNullOrEmpty(message))EditorGUILayout.HelpBox(message,MessageType.Info);
            if(review==null)return;
            EditorGUILayout.ObjectField("目标 MapLayout",room.layout,typeof(MapLayout),false);
            EditorGUILayout.LabelField($"新增 {review.rows.Count(r=>r.added)} ｜ 更新 {review.rows.Count(r=>r.changed&&!r.added)} ｜ 待绑定 {review.rows.Count(r=>r.needsBinding)} ｜ 场景缺失但保留 {review.missing.Count}");
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var error in review.errors)EditorGUILayout.HelpBox(error,MessageType.Error);
            bool recheck=false;
            foreach(var row in review.rows)
            {
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.ObjectField(row.obj,typeof(GameObject),true);
                    if(!string.IsNullOrEmpty(row.error))EditorGUILayout.HelpBox(row.error,MessageType.Error);
                    else
                    {
                        EditorGUILayout.LabelField(row.note+" | ID: "+row.value.id);
                        EditorGUILayout.LabelField($"格 {row.value.cell} / 偏移 {row.value.offset} / 旋转 {row.value.rotation:0.###}° / 缩放 {row.value.scale}");
                        var previous=room.layout.facilities.FirstOrDefault(f=>f.id==row.value.id);
                        if(previous!=null&&row.changed)EditorGUILayout.LabelField($"原值：格 {previous.cell} / 偏移 {previous.offset} / 旋转 {previous.rotation:0.###}° / 缩放 {previous.scale}");
                    }
                    if(row.prefab==null)continue;
                    var entries=room.layout.facilities.Where(f=>f.prefab==row.prefab).ToArray();
                    var labels=new List<string>{"自动匹配 / 保留已登记 ID","明确登记为新设施（不覆盖旧记录）"};
                    labels.AddRange(entries.Select(e=>"绑定原记录 "+e.id+" @ "+e.cell+" + "+e.offset));
                    int index=0;
                    if(choices.TryGetValue(row.obj.GetInstanceID(),out var choice))index=choice==""?1:Array.FindIndex(entries,e=>e.id==choice)+2;
                    int selected=EditorGUILayout.Popup("实例身份",Mathf.Max(0,index),labels.ToArray());
                    if(selected!=index)
                    {
                        if(selected==0)choices.Remove(row.obj.GetInstanceID());
                        else choices[row.obj.GetInstanceID()]=selected==1?"":entries[selected-2].id;
                        recheck=true;
                    }
                }
            }
            if(review.missing.Count>0)
            {
                EditorGUILayout.HelpBox("下列布局记录未在当前场景匹配：本次一律保留，不等于确认删除。请核对是否移到其他父级或尚未绑定。",MessageType.Warning);
                foreach(var f in review.missing)EditorGUILayout.LabelField(f.id+" | "+f.prefab.name+" | "+f.cell);
            }
            EditorGUILayout.EndScrollView();
            if(recheck){Check();return;}
            using(new EditorGUI.DisabledScope(!review.CanSave||EditorApplication.isPlayingOrWillChangePlaymode))
            if(GUILayout.Button("确认增量保存到 MapLayout（不删缺失项）",GUILayout.Height(30)))
            {
                try
                {
                    string backup=SceneLayoutSync.Save(review);choices.Clear();Check();
                    message="MapLayout 已保存，未重建场景。请 Ctrl+S 保存新增的实例身份组件。备份："+backup;
                }
                catch(Exception ex){message=ex.Message;review=null;}
            }
        }
    }
}
