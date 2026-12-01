using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace GameOff.Editor
{
    public static class ShiftUISetup
    {
        const string Status="Assets/GameOff/Art/UI/Status/",Shifter="Assets/GameOff/Art/UI/Shifter/";
        [MenuItem("GameOff/Shift/Install Radiation HUD And Shifter")]
        public static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Exit Play mode first");
            var player=Object.FindObjectOfType<PlayerMoveRight>();
            if(player==null)throw new Exception("Open the existing player scene.");
            if(Object.FindObjectOfType<PlayerStatusUI>() != null || Object.FindObjectOfType<MouseShifterUI>() != null)
            {
                Debug.Log("Radiation HUD or shifter already present.");
                return;
            }
            var state=player.GetComponent<PlayerShiftState>();
            if(state==null)state=Undo.AddComponent<PlayerShiftState>(player.gameObject);
            if(player.GetComponent<ShiftDebugInput>()==null)Undo.AddComponent<ShiftDebugInput>(player.gameObject);
            if(player.GetComponent<PlayerRadiationCollapse>()==null)Undo.AddComponent<PlayerRadiationCollapse>(player.gameObject);
            var hud=CreateHUD();
            SceneManager.MoveGameObjectToScene(hud,player.gameObject.scene);
            AddUI(hud,state);
            Undo.RegisterCreatedObjectUndo(hud,"Install radiation HUD and shifter");
        }
        static GameObject CreateHUD()
        {
            var root = new GameObject("PlayerHUD", typeof(RectTransform), typeof(Canvas), typeof(PixelHUDScale));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;
            canvas.pixelPerfect = true;
            return root;
        }
        static RectTransform RectUI(string name,Transform parent,Vector2 size,Vector2 position)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.sizeDelta=size;rect.anchoredPosition=position;return rect;
        }
        static Image Picture(string name,Transform parent,Sprite sprite,Vector2 size,Vector2 position,bool fill=false)
        {
            var image=RectUI(name,parent,size,position).gameObject.AddComponent<Image>();image.sprite=sprite;image.raycastTarget=false;
            if(fill){image.type=Image.Type.Filled;image.fillMethod=Image.FillMethod.Horizontal;image.fillOrigin=0;}return image;
        }
        static Text Label(string name,Transform parent,Vector2 size,Vector2 position)
        {
            var text=RectUI(name,parent,size,position).gameObject.AddComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=12;text.color=new Color(.8f,.86f,.88f);text.raycastTarget=false;return text;
        }
        static Sprite SpriteAt(string path)=>AssetDatabase.LoadAssetAtPath<Sprite>(path);
        public static void AddUI(GameObject hud,PlayerShiftState state)
        {
            foreach(string child in new[]{"StatusPanels","ShifterPopup"}){var old=hud.transform.Find(child);if(old!=null)Object.DestroyImmediate(old.gameObject);}
            foreach(var old in hud.GetComponents<PlayerStatusUI>())Object.DestroyImmediate(old);
            foreach(var old in hud.GetComponents<MouseShifterUI>())Object.DestroyImmediate(old);
            var root=RectUI("StatusPanels",hud.transform,new Vector2(180,56),new Vector2(12,-12));
            var sprites=AssetDatabase.LoadAllAssetsAtPath(Status+"Radiation.png").OfType<Sprite>().ToArray();
            var panel=RectUI("Radiation",root,new Vector2(160,36),Vector2.zero);
            Picture("Frame",panel,SpriteAt("Assets/GameOff/Art/UI/Health/HealthFrame.png"),new Vector2(160,18),Vector2.zero);
            Picture("Icon",panel,sprites.Single(s=>s.name=="RadiationIcon"),new Vector2(16,16),new Vector2(1,-1));
            var background=Picture("Slot",panel,null,new Vector2(140,12),new Vector2(17,-3));background.color=new Color(.025f,.045f,.065f);
            var fill=Picture("Fill",panel,sprites.Single(s=>s.name=="RadiationFill"),new Vector2(140,12),new Vector2(17,-3),true);
            var radiation=Label("Readout",panel,new Vector2(180,16),new Vector2(0,-20));
            var gear=Label("GearReadout",root,new Vector2(200,16),new Vector2(0,-37));
            hud.AddComponent<PlayerStatusUI>().Configure(state,fill,radiation,gear);
            var popup=RectUI("ShifterPopup",hud.transform,new Vector2(320,210),Vector2.zero);popup.anchorMin=popup.anchorMax=new Vector2(.5f,.5f);
            var board=Picture("Board",popup,SpriteAt(Shifter+"shifter.png"),new Vector2(320,180),Vector2.zero);
            var active=new Sprite[5];var failures=new Image[5];string[] names={"N","1","2","3","R"};
            for(int i=0;i<5;i++)
            {
                active[i]=SpriteAt(Shifter+"shifter_"+names[i]+"_activate.png");
                if(i>0)failures[i]=Picture("Locked_"+names[i],popup,SpriteAt(Shifter+"shifter_"+names[i]+"_fail.png"),new Vector2(320,180),Vector2.zero);
            }
            var knob=Picture("Stick",popup,SpriteAt(Shifter+"shifter_stick.png"),new Vector2(29,29),Vector2.zero).rectTransform;knob.pivot=new Vector2(.5f,.5f);
            var hint=Label("Hint",popup,new Vector2(320,24),new Vector2(0,-184));hint.alignment=TextAnchor.UpperCenter;
            hud.AddComponent<MouseShifterUI>().Configure(state,popup,knob,board,active,failures,hint);
        }
        static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
        [MenuItem("GameOff/Shift/Validate Status And Shifter")]
        public static void Validate()
        {
            var scene=EditorSceneManager.NewPreviewScene();GameObject actor=null,hud=null;
            try
            {
                actor=new GameObject("StatusTest");SceneManager.MoveGameObjectToScene(actor,scene);
                var state=actor.AddComponent<PlayerShiftState>();
                hud=CreateHUD();SceneManager.MoveGameObjectToScene(hud,scene);AddUI(hud,state);
                var shifter=hud.GetComponent<MouseShifterUI>();state.ResetState();
                Require(!state.CanSelect(ShiftGear.Two)&&!state.CanSelect(ShiftGear.Three)&&!state.CanSelect(ShiftGear.R),"Initial locks");
                state.SetRadiation(35);Require(state.CanSelect(ShiftGear.Two)&&!state.CanSelect(ShiftGear.Three),"Second gear threshold");
                state.SetRadiation(70);Require(state.CanSelect(ShiftGear.Three),"Third gear threshold");
                int rewind=0;state.RewindRequested+=()=>rewind++;
                Require(state.TrySelect(ShiftGear.N)&&state.TrySelect(ShiftGear.R)&&rewind==1,"N to R");
                state.TrySelect(ShiftGear.R);Require(rewind==1,"Duplicate R request");
                state.ResetState();state.SetRadiation(65);
                shifter.Open(new Vector2(Screen.width/2,Screen.height/2));shifter.DragTo(new Vector2(160,74));
                Require(state.CurrentGear==ShiftGear.One&&shifter.Candidate==ShiftGear.Two,"Preview changed actual gear");
                Require(shifter.Confirm()&&state.CurrentGear==ShiftGear.Two&&!shifter.IsOpen,"Right confirm");
                shifter.Open(Vector2.zero);shifter.DragTo(new Vector2(160,112));Require(!shifter.Confirm()&&state.CurrentGear==ShiftGear.Two,"Locked gear accepted");
                shifter.Close();Require(state.CurrentGear==ShiftGear.Two,"Cancel committed candidate");
                shifter.Open(Vector2.zero);shifter.DragTo(new Vector2(115,92));Require(!shifter.Confirm(),"Gate center accepted as gear");shifter.Close();
                state.SetRadiation(-50);Require(state.Radiation==0&&state.CurrentGear==ShiftGear.N,"Radiation clamp/downgrade");
                state.SetRadiation(150);Require(state.IsRadiationFull&&!state.CanSelect(ShiftGear.One),"Maximum radiation locks");
                state.ResetState();state.SetRadiation(65);
                Require(Mathf.Abs(hud.transform.Find("StatusPanels/Radiation/Fill").GetComponent<Image>().fillAmount-.65f)<.001f,"Radiation UI sync");
                Require(hud.transform.Find("StatusPanels/Instability")==null,"Unexpected instability panel");
                Capture(scene,hud,shifter);
                File.WriteAllText("../assets/ui/shifter/validation.txt","PASS: radiation UI sync and range; gear thresholds; N/R entry and single event; drag preview; confirmation; locked rejection; cancellation and neutral gate rejection.");
                Debug.Log("SHIFT_UI_VALIDATION_PASS");
            }
            finally{if(hud!=null)Object.DestroyImmediate(hud);if(actor!=null)Object.DestroyImmediate(actor);EditorSceneManager.ClosePreviewScene(scene);}
        }
        static void Capture(Scene scene,GameObject hud,MouseShifterUI shifter)
        {
            Object.DestroyImmediate(hud.GetComponent<PixelHUDScale>());
            var camObject=new GameObject("StatusPreview",typeof(Camera));SceneManager.MoveGameObjectToScene(camObject,scene);
            var camera=camObject.GetComponent<Camera>();camera.scene=scene;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.09f,.12f,.14f);camera.orthographic=true;
            var target=new RenderTexture(1280,720,24);camera.targetTexture=target;
            var canvas=hud.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;canvas.scaleFactor=2;
            Canvas.ForceUpdateCanvases();shifter.Open(new Vector2(Screen.width/2,Screen.height/2));shifter.DragTo(new Vector2(160,74));
            var previous=RenderTexture.active;var image=new Texture2D(1280,720,TextureFormat.RGBA32,false);
            try{Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes("../assets/ui/shifter/status_shifter_preview.png",image.EncodeToPNG());}
            finally{RenderTexture.active=previous;camera.targetTexture=null;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
    }
}
