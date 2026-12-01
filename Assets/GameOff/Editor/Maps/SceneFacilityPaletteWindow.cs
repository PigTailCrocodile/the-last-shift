using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Maps;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace GameOff.Editor.Maps
{
    public sealed class SceneFacilityPaletteWindow:EditorWindow
    {
        [SerializeField] MapLayoutRoot room;
        [SerializeField] MapPalette palette;
        [SerializeField] GameObject prefab;
        [SerializeField] FacilitySnap snap=FacilitySnap.Pixel;
        [SerializeField] float angle;
        [SerializeField] Vector2 scale=Vector2.one;
        bool placing,fineMove,ownsToolsHidden,oldToolsHidden;
        string search="",message="";
        Vector2 scroll;
        GameObject ghost;
        [MenuItem("GameOff/Maps/Scene Facility Palette")]
        public static void Open()
        {
            var w=GetWindow<SceneFacilityPaletteWindow>("Scene 设施调色板");w.minSize=new Vector2(380,430);
            if(Selection.activeGameObject!=null)w.room=Selection.activeGameObject.GetComponentInParent<MapLayoutRoot>();
            if(w.palette==null)w.palette=AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset");
        }
        void OnEnable(){SceneView.duringSceneGui+=SceneGUI;EditorApplication.playModeStateChanged+=PlayChanged;Undo.undoRedoPerformed+=UndoChanged;}
        void OnDisable(){SceneView.duringSceneGui-=SceneGUI;EditorApplication.playModeStateChanged-=PlayChanged;Undo.undoRedoPerformed-=UndoChanged;Stop();}
        void PlayChanged(PlayModeStateChange state){Stop();Repaint();}
        void UndoChanged(){Repaint();SceneView.RepaintAll();}
        void OnSelectionChange(){if(Selected()==null)ReleaseHandles();Repaint();}
        void ReleaseHandles(){if(ownsToolsHidden){Tools.hidden=oldToolsHidden;ownsToolsHidden=false;}}
        void Stop(){placing=false;fineMove=false;ReleaseHandles();ClearGhost();SceneView.RepaintAll();}
        void ClearGhost(){if(ghost!=null)Object.DestroyImmediate(ghost);ghost=null;}
        GameObject Selected()
        {
            if(room==null||Selection.activeGameObject==null)return null;
            var marker=Selection.activeGameObject.GetComponentInParent<FacilityPlacement>();
            return marker!=null&&marker.transform.parent==room.transform.Find("Facilities")?marker.gameObject:null;
        }
        void Do(Action action){try{action();}catch(Exception ex){message=ex.Message;}Repaint();SceneView.RepaintAll();}
        void OnGUI()
        {
            EditorGUILayout.HelpBox("在真实 Scene 中放置与微调。仅新增或移动选中实例；完成后使用“场景回写”保存 MapLayout。预览不包含碰撞或行为脚本。",MessageType.Info);
            var next=(MapLayoutRoot)EditorGUILayout.ObjectField("场景房间",room,typeof(MapLayoutRoot),true);
            if(next!=room){Stop();room=next;}
            if(GUILayout.Button("使用当前选中房间")){Stop();room=Selection.activeGameObject!=null?Selection.activeGameObject.GetComponentInParent<MapLayoutRoot>():null;}
            palette=(MapPalette)EditorGUILayout.ObjectField("可选调色板",palette,typeof(MapPalette),false);
            var chosen=(GameObject)EditorGUILayout.ObjectField("设施 Prefab",prefab,typeof(GameObject),false);
            if(chosen!=prefab){ClearGhost();prefab=chosen;}
            snap=(FacilitySnap)EditorGUILayout.EnumPopup("吸附精度",snap);
            EditorGUILayout.LabelField("Free=自由；Cell=格中心；HalfCell=半格；Pixel=1/32单位",EditorStyles.wordWrappedMiniLabel);
            angle=EditorGUILayout.FloatField("新设施旋转角度",angle);
            scale=EditorGUILayout.Vector2Field("新设施缩放",scale);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode||room==null))
            {
                if(GUILayout.Button(placing?"停止放置（Esc）":"开始在 Scene 放置",GUILayout.Height(28)))
                    Do(()=>{if(placing){Stop();return;}SceneFacilityPlacement.Parent(room);string error=SceneFacilityPlacement.PrefabError(prefab);if(error!=null)throw new InvalidOperationException(error);if(scale.x<=0||scale.y<=0)throw new InvalidOperationException("缩放必须大于零。");fineMove=false;ReleaseHandles();placing=true;message="Scene 单击左键放一件，可连续放置；右键或 Esc 停止；Alt 导航。";});
                bool newFine=EditorGUILayout.Toggle("选中设施：吸附移动手柄",fineMove);
                if(newFine!=fineMove){if(newFine){placing=false;ClearGhost();}else ReleaseHandles();fineMove=newFine;}
                var selected=Selected();
                EditorGUILayout.ObjectField("微调对象",selected,typeof(GameObject),true);
                using(new EditorGUI.DisabledScope(selected==null||placing))
                {
                    if(GUILayout.Button("将选中物件吸附到当前精度"))Do(()=>SceneFacilityPlacement.Move(room,selected,SceneFacilityPlacement.Snap(selected.transform.localPosition,room.layout.cellSize,snap)));
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        foreach(var pair in new[]{("←",Vector2.left),("→",Vector2.right),("↑",Vector2.up),("↓",Vector2.down)})
                            if(GUILayout.Button(pair.Item1))Do(()=>{var delta=Vector2.Scale(pair.Item2,SceneFacilityPlacement.Step(room.layout.cellSize,snap));SceneFacilityPlacement.Move(room,selected,selected.transform.localPosition+(Vector3)delta);});
                    }
                }
                if(selected==null)EditorGUILayout.LabelField("旧实例需先完成场景回写的首次身份登记，才能使用微调按钮。",EditorStyles.wordWrappedMiniLabel);
                if(GUILayout.Button("打开场景回写窗口")){if(room!=null)Selection.activeGameObject=room.gameObject;SceneLayoutSyncWindow.Open();}
            }
            if(!string.IsNullOrEmpty(message))EditorGUILayout.HelpBox(message,MessageType.Info);
            search=EditorGUILayout.TextField("筛选设施",search);
            var list=new List<GameObject>();if(palette!=null)list.AddRange(palette.facilities);
            if(room!=null&&room.layout!=null)list.AddRange(room.layout.facilities.Select(f=>f.prefab));
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var item in list.Where(p=>p!=null).Distinct().Where(p=>p.name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0))
            {
                var content=new GUIContent(item.name,AssetPreview.GetMiniThumbnail(item));
                if(GUILayout.Button(content, GUILayout.Height(30))){prefab=item;ClearGhost();Repaint();}
            }
            EditorGUILayout.EndScrollView();
        }
        // Copy visual hierarchy only: no prefab behaviours, physics, identities or OnEnable side effects.
        static void CopyVisuals(Transform source,Transform target)
        {
            foreach(var sr in source.GetComponents<SpriteRenderer>())
            {
                var r=target.gameObject.AddComponent<SpriteRenderer>();r.sprite=sr.sprite;r.sharedMaterial=sr.sharedMaterial;
                r.color=new Color(sr.color.r,sr.color.g,sr.color.b,sr.color.a*.6f);r.flipX=sr.flipX;r.flipY=sr.flipY;
                r.drawMode=sr.drawMode;r.size=sr.size;r.spriteSortPoint=sr.spriteSortPoint;r.sortingLayerID=sr.sortingLayerID;r.sortingOrder=sr.sortingOrder;r.enabled=sr.enabled;
            }
            foreach(Transform child in source)
            {
                var copy=new GameObject(child.name){hideFlags=HideFlags.HideAndDontSave};copy.transform.SetParent(target,false);
                copy.transform.localPosition=child.localPosition;copy.transform.localRotation=child.localRotation;copy.transform.localScale=child.localScale;copy.SetActive(child.gameObject.activeSelf);
                CopyVisuals(child,copy.transform);
            }
        }
        void SceneGUI(SceneView view)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||room==null||room.layout==null){if(placing||fineMove||ghost!=null)Stop();return;}
            var e=Event.current;
            if((placing||fineMove)&&e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){Stop();e.Use();Repaint();return;}
            if(placing)
            {
                if(SceneFacilityPlacement.PrefabError(prefab)!=null){Stop();return;}
                if(e.alt){if(ghost!=null)ghost.SetActive(false);return;}
                if(e.type==EventType.MouseDown&&e.button==1){Stop();e.Use();Repaint();return;}
                var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);var plane=new Plane(room.transform.forward,room.transform.position);
                if(!plane.Raycast(ray,out float distance))return;
                var local=SceneFacilityPlacement.Snap(room.transform.InverseTransformPoint(ray.GetPoint(distance)),room.layout.cellSize,snap);
                bool valid=SceneFacilityPlacement.InBounds(room,local)&&scale.x>0&&scale.y>0;
                if(ghost==null){ghost=new GameObject("FacilityPlacementPreview"){hideFlags=HideFlags.HideAndDontSave};CopyVisuals(prefab.transform,ghost.transform);}
                ghost.SetActive(valid&&view.position.Contains(GUIUtility.GUIToScreenPoint(e.mousePosition)));
                ghost.transform.position=room.transform.TransformPoint(local);ghost.transform.rotation=room.transform.rotation*Quaternion.Euler(0,0,angle);
                ghost.transform.localScale=Vector3.Scale(room.transform.lossyScale,new Vector3(scale.x,scale.y,1));
                var fade=prefab.GetComponent<FacilityProximityFade>();var ground=ghost.transform.TransformPoint(fade!=null?(Vector3)fade.groundAnchorOffset:Vector3.zero);
                var info=prefab.GetComponent<FacilityAssetInfo>();
                foreach(var sr in ghost.GetComponentsInChildren<SpriteRenderer>())
                {
                    if(!prefab.TryGetComponent<GroundMapVisual>(out _))sr.sortingOrder=GroundOcclusion.DepthOrder(ground.y);
                    if(info!=null&&info.facilityId.StartsWith("F06R-pipe")&&room.layout.floorAppearance!=null)
                    {var color=room.layout.floorAppearance.pipeTint;color.a*=.6f;sr.color=color;}
                }
                Handles.color=valid?Color.cyan:Color.red;Handles.DrawWireDisc(room.transform.TransformPoint(local),room.transform.forward,.12f);
                Handles.Label(room.transform.TransformPoint(local),valid?$"放置 {prefab.name}  ({local.x:0.#####}, {local.y:0.#####})":"超出房间");
                if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
                if(e.type==EventType.MouseDown&&e.button==0)
                {
                    if(valid)Do(()=>{var obj=SceneFacilityPlacement.Place(room,prefab,local,angle,scale);Selection.activeGameObject=obj;message="已新增 1 件；尚未写入 MapLayout。结束放置后检查场景差异并保存。";});
                    e.Use();
                }
                if(e.type==EventType.MouseMove||e.type==EventType.MouseDrag)view.Repaint();
                return;
            }
            var selected=Selected();
            if(!fineMove||selected==null){ReleaseHandles();return;}
            if(!ownsToolsHidden){oldToolsHidden=Tools.hidden;ownsToolsHidden=true;Tools.hidden=true;}
            EditorGUI.BeginChangeCheck();var moved=Handles.PositionHandle(selected.transform.position,room.transform.rotation);
            if(EditorGUI.EndChangeCheck())Do(()=>SceneFacilityPlacement.Move(room,selected,SceneFacilityPlacement.Snap(room.transform.InverseTransformPoint(moved),room.layout.cellSize,snap)));
        }
    }
}
