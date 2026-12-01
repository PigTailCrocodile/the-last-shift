using GameOff.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace GameOff.Editor.Maps
{
    public sealed class StationNavigator:EditorWindow
    {
        Vector2 scroll;
        private void OnGUI()
        {
            var station=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
            if(station==null){EditorGUILayout.HelpBox("尚未创建核电站布局。",MessageType.Info);return;}
            EditorGUILayout.HelpBox("每个房间/通道都有独立MapLayout。编辑保存后，刷新输出以更新预制体、组合地图和预览。替换素材请打开统一瓦片库。",MessageType.Info);
            if(GUILayout.Button("打开统一瓦片素材库"))Selection.activeObject=AssetDatabase.LoadAssetAtPath<StationTileLibrary>(StationLayoutBuilder.LibraryPath);
            if(GUILayout.Button("从已编辑布局刷新全部输出"))StationLayoutBuilder.RebuildOutputs();
            if(GUILayout.Button("刷新当前场景的核电站（保留玩家和UI）"))
            {
                var old=Object.FindObjectOfType<StationAssemblyRoot>();
                if(old!=null){var next=StationLayoutBuilder.BuildAssembly(station);next.transform.position=old.transform.position;Undo.RegisterCreatedObjectUndo(next,"Refresh station");Undo.DestroyObjectImmediate(old.gameObject);EditorSceneManager.MarkSceneDirty(next.scene);}
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var part in station.parts)
            {
                EditorGUILayout.LabelField(part.id+"  "+part.displayName,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(part.layout.size.x+"×"+part.layout.size.y+"格  /  "+part.layout.facilities.Count+"设施");
                EditorGUILayout.LabelField(part.purpose,EditorStyles.wordWrappedLabel);
                if(GUILayout.Button("编辑布局："+part.id))MapEditorWindow.OpenFor(part.layout,AssetDatabase.LoadAssetAtPath<MapPalette>("Assets/GameOff/Maps/MapPalette.asset"));
                EditorGUILayout.Space();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
