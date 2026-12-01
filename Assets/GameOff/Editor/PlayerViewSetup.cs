using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Editor
{
    public static class PlayerViewSetup
    {
        public static void StartRuntimeValidation()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Play mode required.");
            var follow = Camera.main.GetComponent<PlayerCameraFollow>();
            follow.StartCoroutine(CheckRuntime(follow));
        }
        private static IEnumerator CheckRuntime(PlayerCameraFollow follow)
        {
            var player=UnityEngine.Object.FindObjectOfType<PlayerMoveRight>();
            var body=player.GetComponent<Rigidbody2D>();
            var hud=UnityEngine.Object.FindObjectOfType<PlayerStatusUI>();
            var panel=(RectTransform)hud.transform.Find("StatusPanels");
            var original=player.transform.position;bool simulated=body.simulated,enabled=player.enabled;
            var corners=new Vector3[4];panel.GetWorldCorners(corners);var startCorner=corners[1];
            string error=null;
            try
            {
                player.enabled=false;body.simulated=false;
                foreach(var delta in new[]{Vector3.right*3,Vector3.left*3,Vector3.up*3,Vector3.down*3,new Vector3(2,2,0)})
                {
                    player.transform.position=original+delta;
                    yield return null; yield return null; // Let the real LateUpdate run.
                    var point=Camera.main.WorldToViewportPoint(follow.FocusPosition);
                    if(Mathf.Abs(point.x-.5f)*Camera.main.pixelWidth>1||Mathf.Abs(point.y-.5f)*Camera.main.pixelHeight>1){error="Player not centered: "+point.ToString("F8");break;}
                    panel.GetWorldCorners(corners);
                    if((corners[1]-startCorner).sqrMagnitude>.01f){error="HUD moved";break;}
                }
                var shift=player.GetComponent<PlayerShiftState>();
                float previous=shift.Radiation;
                shift.SetRadiation(10);
                var fill=panel.Find("Radiation/Fill").GetComponent<Image>();
                if(Mathf.Abs(fill.fillAmount-.1f)>.001f)error="Radiation UI regression";
                shift.SetRadiation(previous);
            }
            finally
            {
                player.transform.position=original;body.position=original;body.simulated=simulated;player.enabled=enabled;follow.SnapToTarget();
            }
            File.WriteAllText("../tools/player_view_runtime.txt",error==null?"PASS: camera centered, HUD fixed and radiation display synchronized.":"FAIL: "+error);
        }
        [MenuItem("GameOff/Camera/Center Player And Pin Radiation HUD")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            var player = UnityEngine.Object.FindObjectOfType<PlayerMoveRight>();
            var camera = Camera.main;
            var ui = UnityEngine.Object.FindObjectOfType<PlayerStatusUI>();
            if (player == null || camera == null || ui == null) throw new InvalidOperationException("Open the existing player scene with its radiation HUD.");
            Undo.RecordObject(camera.transform,"Center player camera");
            var follow = camera.GetComponent<PlayerCameraFollow>();
            if (follow == null) follow = Undo.AddComponent<PlayerCameraFollow>(camera.gameObject);
            Undo.RecordObject(follow,"Set camera target");
            follow.Configure(player.transform);
            var body = player.GetComponent<Rigidbody2D>();
            Undo.RecordObject(body,"Interpolate player rendering");
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var canvas = ui.GetComponent<Canvas>();
            Undo.RecordObject(canvas,"Pin HUD to screen");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            canvas.sortingOrder = 100;
            canvas.pixelPerfect = true;
            var panel = ui.transform.Find("StatusPanels") as RectTransform;
            if (panel == null) throw new InvalidOperationException("Missing StatusPanels");
            Undo.RecordObject(panel,"Anchor radiation top left");
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0,1);
            panel.anchoredPosition = new Vector2(12,-12);
            EditorUtility.SetDirty(follow);
            PrefabUtility.RecordPrefabInstancePropertyModifications(body);
            EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
            EditorSceneManager.SaveScene(camera.gameObject.scene);
            Debug.Log("PLAYER_VIEW_INSTALLED: camera follow and radiation HUD at top-left.");
        }
    }
}
