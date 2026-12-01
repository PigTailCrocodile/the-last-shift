using SHIFT.Journal;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff
{
    // All pointer coordinates are converted to canvas space; the panel does not chase the mouse.
    public sealed class MouseShifterUI:MonoBehaviour
    {
        [SerializeField] private PlayerShiftState state;
        [SerializeField] private RectTransform panel, stick;
        [SerializeField] private Image board;
        [SerializeField] private Sprite[] activated;
        [SerializeField] private Image[] locked;
        [SerializeField] private Text hint;
        private ShiftGear? candidate;
        private bool dragging;
        private RectTransform canvasRect;
        private JournalUIController journal;
        private bool IsJournalShifterBlocked => journal != null && journal.IsNotebookOrTimelineOpen;
        public bool IsOpen=>panel!=null&&panel.gameObject.activeSelf;
        public ShiftGear? Candidate=>candidate;
        private static readonly Vector2[] Endpoints={new Vector2(72,74),new Vector2(72,112),new Vector2(160,74),new Vector2(160,112),new Vector2(248,112)};
        public void Configure(PlayerShiftState source,RectTransform popup,RectTransform knob,Image image,Sprite[] active,Image[] failures,Text label)
        {state=source;panel=popup;stick=knob;board=image;activated=active;locked=failures;hint=label;canvasRect=GetComponent<RectTransform>();Close();}
        private void Awake()
        {
            canvasRect = GetComponent<RectTransform>();
            journal = FindObjectOfType<JournalUIController>();
            Close();
        }
        private void OnDisable(){Close();}
        private void OnApplicationFocus(bool focus){if(!focus)Close();}

        private void Update()
        {
            if (Cutscenes.CutscenePlayer.IsPlaying || IsJournalShifterBlocked) { Close(); return; }
            if (state != null && state.CanUseFieldRecall && Input.GetKeyDown(KeyCode.R))
                state.TrySelect(ShiftGear.R);
            HandleInput(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift),
                Input.GetKeyDown(KeyCode.LeftShift)||Input.GetKeyDown(KeyCode.RightShift),
                Input.GetMouseButtonDown(0),Input.GetMouseButton(0),Input.GetMouseButtonUp(0),Input.GetMouseButtonDown(1),Input.mousePosition);
        }

        private void LateUpdate()
        {
            if (IsOpen && IsJournalShifterBlocked) Close();
        }
        // One input snapshot is also usable by automated checks and future input adapters.
        public void HandleInput(bool shiftHeld,bool shiftPressed,bool leftPressed,bool leftHeld,bool leftReleased,bool rightPressed,Vector2 mousePosition)
        {
            if(state==null||panel==null)return;
            if(state.SelectionLocked || IsJournalShifterBlocked){Close();return;}
            if(shiftPressed)Open(mousePosition);
            if(!shiftHeld){Close();return;}
            if(!IsOpen)return;
            if(leftPressed&&RectTransformUtility.RectangleContainsScreenPoint(panel,mousePosition,null))dragging=true;
            if(dragging&&leftHeld)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,mousePosition,null,out Vector2 local);
                DragTo(new Vector2(local.x,-local.y));
            }
            if(leftReleased)dragging=false;
            RefreshAvailability();
            if(rightPressed)Confirm();
        }
        public void Open(Vector2 screenPoint)
        {
            if (IsJournalShifterBlocked) { Close(); return; }
            if(canvasRect==null)canvasRect=GetComponent<RectTransform>();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screenPoint,null,out Vector2 local);
            Vector2 topLeft=local-new Vector2(160,-90);
            Rect area=canvasRect.rect;
            topLeft.x=Mathf.Clamp(topLeft.x,area.xMin+4,Mathf.Max(area.xMin+4,area.xMax-panel.sizeDelta.x-4));
            topLeft.y=Mathf.Clamp(topLeft.y,Mathf.Min(area.yMax-4,area.yMin+panel.sizeDelta.y+4),area.yMax-4);
            // Popup uses centered anchors and a top-left pivot.
            panel.anchoredPosition=topLeft;panel.gameObject.SetActive(true);dragging=false;
            candidate=state.CurrentGear;PlaceStick(Endpoints[(int)state.CurrentGear]);RefreshAvailability();
        }
        public void Close(){if(panel!=null)panel.gameObject.SetActive(false);dragging=false;candidate=null;}
        public void DragTo(Vector2 topLeftPoint)
        {
            if(!IsOpen)return;
            Vector2 nearest=OnSegment(topLeftPoint,new Vector2(72,92),new Vector2(248,92));
            foreach(float x in new[]{72f,160f,248f})
            {
                Vector2 point=OnSegment(topLeftPoint,new Vector2(x,x==248?92:74),new Vector2(x,112));
                if((point-topLeftPoint).sqrMagnitude<(nearest-topLeftPoint).sqrMagnitude)nearest=point;
            }
            PlaceStick(nearest);candidate=null;
            float distance=12*12;
            for(int i=0;i<Endpoints.Length;i++)if((Endpoints[i]-nearest).sqrMagnitude<=distance){candidate=(ShiftGear)i;distance=(Endpoints[i]-nearest).sqrMagnitude;}
            RefreshAvailability();
        }
        private static Vector2 OnSegment(Vector2 point,Vector2 a,Vector2 b)
        {return a+(b-a)*Mathf.Clamp01(Vector2.Dot(point-a,b-a)/(b-a).sqrMagnitude);}
        private void PlaceStick(Vector2 point){stick.anchoredPosition=new Vector2(point.x,-point.y);}
        public bool Confirm()
        {
            if (IsJournalShifterBlocked) { Close(); return false; }
            if(!IsOpen||!candidate.HasValue){if(hint!=null)hint.text="DRAG TO A GEAR";return false;}
            if(!state.TrySelect(candidate.Value)){hint.text="GEAR UNAVAILABLE";return false;}
            Close();return true;
        }
        private void RefreshAvailability()
        {
            for(int i=0;i<locked.Length;i++)if(locked[i]!=null)locked[i].enabled=!state.CanSelect((ShiftGear)i);
            ShiftGear visible=candidate??state.CurrentGear;board.sprite=activated[(int)visible];
            hint.text=candidate.HasValue?(state.CanSelect(candidate.Value)?"RMB: CONFIRM "+PlayerShiftState.Label(candidate.Value):"GEAR UNAVAILABLE"):"DRAG TO A GEAR";
        }
    }
}
