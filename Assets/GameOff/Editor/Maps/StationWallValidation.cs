using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using GameOff.Maps;
using GameOff.Tiles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object=UnityEngine.Object;

namespace GameOff.Editor.Maps
{
    public static class StationWallValidation
    {
        static string Report=>Path.GetFullPath("../design/station_layouts/wall_fix");
        static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
        public static void StartRuntimeValidation()
        {
            var controller=Object.FindObjectOfType<PlayerWallOcclusion>();
            if(!Application.isPlaying||controller==null)throw new Exception("Play mode and wall controller required");
            controller.StartCoroutine(CheckRuntime(controller));
        }
        static IEnumerator CheckRuntime(PlayerWallOcclusion controller)
        {
            var actor=Object.FindObjectOfType<PlayerMoveRight>();var body=actor.GetComponent<Rigidbody2D>();
            var renderer=actor.GetComponent<SpriteRenderer>();var origin=actor.transform.position;
            bool previousEnabled=actor.enabled,simulated=body.simulated;
            string error=null;bool completed=false;
            try
            {
                actor.enabled=false;body.simulated=false;actor.transform.position=new Vector3(5.5f,49.8f,0);
                yield return new WaitForSecondsRealtime(.4f);
                if(controller.FadedCellCount==0)error="No foreground fade in actual LateUpdate";
                var overlays=controller.GetComponentsInChildren<SpriteRenderer>().Where(r=>r.name.StartsWith("ForegroundWall_")&&r.enabled).ToArray();
                if(!overlays.Any(r=>r.sortingOrder>renderer.sortingOrder&&Mathf.Abs(r.color.a-.35f)<.01f))error="Incorrect runtime alpha or order";
                yield return new WaitForSecondsRealtime(.3f);
                if(controller.FadedCellCount==0)error="Foreground flickers/resets across frames";
                controller.enabled=false;
                if(controller.FadedCellCount!=0)error="Disable did not restore runtime wall tiles";
                controller.enabled=true;yield return new WaitForSecondsRealtime(.3f);
                if(controller.FadedCellCount==0)error="Re-enable failed";
                actor.transform.position=new Vector3(6.5f,55,0);yield return new WaitForSecondsRealtime(.4f);
                if(controller.FadedCellCount!=0)error="Back wall fades or front wall fails to restore";
                completed=true;
            }
            finally
            {
                actor.transform.position=origin;body.position=origin;body.simulated=simulated;actor.enabled=previousEnabled;
                controller.enabled=false;controller.enabled=true;
                Directory.CreateDirectory(Report);
                File.WriteAllText(Report+"/runtime_validation.txt",completed&&error==null?"PASS: real Play-mode LateUpdate places lower walls above the player, fades to 35%, stays stable across frames, restores on disable, resumes on enable, and restores full opacity after leaving; upper walls remain opaque.":"FAIL: "+(error??"Unexpected coroutine abort"));
            }
        }
        public static void RepairAndValidate()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Exit Play mode first");
            StationSkinEditor.Apply(AssetDatabase.LoadAssetAtPath<StationTileLibrary>(StationLayoutBuilder.LibraryPath));
            StationLayoutBuilder.RebuildOutputs();
            foreach(var station in Object.FindObjectsOfType<StationAssemblyRoot>())
            {
                if(station.GetComponent<PlayerWallOcclusion>()==null)Undo.AddComponent<PlayerWallOcclusion>(station.gameObject);
                station.RefreshWalls();
                EditorSceneManager.MarkSceneDirty(station.gameObject.scene);EditorSceneManager.SaveScene(station.gameObject.scene);
            }
            Validate();
        }
        [MenuItem("GameOff/Station/Validate Wall Corners And Occlusion")]
        public static void Validate()
        {
            Directory.CreateDirectory(Report);
            var definition=AssetDatabase.LoadAssetAtPath<StationDefinition>(StationLayoutBuilder.DefinitionPath);
            var preview=EditorSceneManager.NewPreviewScene();GameObject assembly=null,actor=null;
            try
            {
                assembly=StationLayoutBuilder.BuildAssembly(definition);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(assembly,preview);
                var context=assembly.GetComponent<StationAssemblyRoot>();context.RefreshWalls();
                var entries=new Dictionary<Vector2Int,RuinedWallTile>();
                foreach(var part in definition.parts)foreach(var cell in part.layout.tiles.Where(c=>c.layer==MapLayer.Walls))entries[cell.position+part.origin]=(RuinedWallTile)cell.tile;
                int seamCells=0,cornerCells=0;
                foreach(var part in definition.parts)
                {
                    var map=assembly.transform.Find("Map_"+part.id+"/Walls").GetComponent<Tilemap>();
                    foreach(var cell in part.layout.tiles.Where(c=>c.layer==MapLayer.Walls))
                    {
                        var wall=(RuinedWallTile)cell.tile;var position=new Vector3Int(cell.position.x,cell.position.y,0);var world=cell.position+part.origin;
                        Func<Vector2Int,TileBase> at=p=>entries.TryGetValue(p,out var tile)?tile:null;
                        int expected=wall.Mask(at(world+Vector2Int.up),at(world+Vector2Int.right),at(world+Vector2Int.down),at(world+Vector2Int.left));
                        int local=wall.Mask(map.GetTile(position+Vector3Int.up),map.GetTile(position+Vector3Int.right),map.GetTile(position+Vector3Int.down),map.GetTile(position+Vector3Int.left));
                        Require(wall.ConnectedMask(map,position)==expected,"Cross-map mask mismatch "+part.id+position);
                        Require(map.GetSprite(position)==wall.SpriteForMaskAt(expected,position.x),"Wrong rendered wall variant "+part.id+position);
                        if(local!=expected)seamCells++;
                        if(expected==3||expected==6||expected==9||expected==12)cornerCells++;
                    }
                }
                Require(seamCells>=40&&cornerCells>=20,"Seam/corner coverage too small");
                var cornerMap=assembly.transform.Find("Map_F00/Walls").GetComponent<Tilemap>();
                Require(((RuinedWallTile)cornerMap.GetTile(new Vector3Int(11,7,0))).ConnectedMask(cornerMap,new Vector3Int(11,7,0))==3,"Entrance upper jamb must be NE corner");
                Require(((RuinedWallTile)cornerMap.GetTile(new Vector3Int(11,3,0))).ConnectedMask(cornerMap,new Vector3Int(11,3,0))==6,"Entrance lower jamb must be SE corner");
                StationLayoutValidation.Capture(assembly,Report+"/door_corners.png",new Rect(8,49,12,11),960);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameOff/Prefabs/PlayerRight.prefab");
                actor=(GameObject)PrefabUtility.InstantiatePrefab(prefab,preview);actor.GetComponent<Rigidbody2D>().simulated=false;
                var player=actor.GetComponent<SpriteRenderer>();player.sprite=AssetDatabase.LoadAllAssetsAtPath("Assets/GameOff/Art/Player/protagonist_walk_right.png").OfType<Sprite>().OrderBy(s=>s.name).ElementAt(1);
                actor.transform.position=new Vector3(5.5f,49.8f,0);
                var controller=assembly.GetComponent<PlayerWallOcclusion>();controller.RebuildWalls();
                // Place actor under the same capture root so it is rendered in each temporary preview scene.
                actor.transform.SetParent(assembly.transform,true);
                StationLayoutValidation.Capture(assembly,Report+"/before.png",new Rect(1,47,9,9),720);
                controller.UpdateForPlayer(player,1);
                Require(controller.FadedCellCount>0,"Foreground wall did not fade");
                var overlays=assembly.GetComponentsInChildren<SpriteRenderer>().Where(r=>r.name.StartsWith("ForegroundWall_")&&r.enabled).ToArray();
                Require(overlays.Length==controller.FadedCellCount,"Overlay count mismatch");
                foreach(var overlay in overlays)
                {
                    Require(overlay.sortingOrder>player.sortingOrder,"Foreground wall is behind player");
                    Require(Mathf.Abs(overlay.color.a-controller.OccludedAlpha)<.001f,"Wall alpha incorrect");
                }
                Require(cornerMap.GetComponent<TilemapCollider2D>()!=null&&cornerMap.GetColliderType(new Vector3Int(5,0,0))==Tile.ColliderType.Grid,"Wall collision lost during fade");
                Require(cornerMap.GetColor(new Vector3Int(5,0,0)).a==0,"Opaque base tile still visible under faded overlay");
                StationLayoutValidation.Capture(assembly,Report+"/faded.png",new Rect(1,47,9,9),720);
                actor.transform.position=new Vector3(6.5f,55,0);controller.UpdateForPlayer(player,1);
                Require(controller.FadedCellCount==0,"Back wall must stay opaque / foreground failed to restore");
                Require(cornerMap.GetColor(new Vector3Int(5,0,0)).a==1,"Tile color not restored");
                actor.transform.position=new Vector3(5.5f,49.8f,0);controller.UpdateForPlayer(player,1);controller.enabled=false;
                Require(controller.FadedCellCount==0&&cornerMap.GetColor(new Vector3Int(5,0,0)).a==1,"Disabling controller did not restore tiles");
                File.WriteAllText(Report+"/validation.txt","PASS: "+seamCells+" cross-map seam cells select global neighbors; "+cornerCells+" corner cells; correct NE/SE entrance jambs; front wall sorts above player and fades to 35%; opaque base tile hidden; upper/back wall remains opaque; wall collision retained; movement away restores alpha; disabling restores tile colors and flags.");
                Debug.Log("STATION_WALL_VALIDATION_PASS");
            }
            finally{if(actor!=null)Object.DestroyImmediate(actor);if(assembly!=null)Object.DestroyImmediate(assembly);EditorSceneManager.ClosePreviewScene(preview);}
        }
    }
}
