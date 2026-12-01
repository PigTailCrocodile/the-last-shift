using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace Shift.F06
{
    /// <summary>类型化插槽：只接受形状匹配的积木；Root 槽可容纳多个语句块。</summary>
    [DisallowMultipleComponent]
    public sealed class F06TypedSocket : MonoBehaviour, IDropHandler
    {
        [SerializeField] private F06SocketType socketType = F06SocketType.Body;
        [SerializeField] private RectTransform content;

        private F06SocketOutline well;
        private TMP_Text emptyLabel;
        private Image rootDropFeedback;

        public F06SocketType SocketType => socketType;
        public F06BlockDragView Occupant { get; private set; }
        public RectTransform Content => content != null ? content : (RectTransform)transform;

        private void Awake()
        {
            if (content == null) content = transform as RectTransform;
        }

        public bool Accepts(F06BlockDragView block)
        {
            if (block == null) return false;
            switch (socketType)
            {
                case F06SocketType.Root:
                    return block.BlockType == F06BlockType.Event ||
                           block.BlockType == F06BlockType.Assignment ||
                           block.BlockType == F06BlockType.Container;
                case F06SocketType.Value:
                    return block.BlockType == F06BlockType.Reporter;
                case F06SocketType.Boolean:
                    return block.BlockType == F06BlockType.Condition;
                case F06SocketType.Body:
                    return block.BlockType == F06BlockType.Action;
                default:
                    return false;
            }
        }

        /// <summary>接受积木；单槽被替换时旧积木会被移除。Root 槽允许多个语句块。</summary>
        public bool TryAccept(F06BlockDragView block)
        {
            if (block == null || !Accepts(block)) return false;
            if (socketType == F06SocketType.Root)
            {
                block.AttachToSocket(this);
                block.transform.SetAsLastSibling();
                return true;
            }
            if (Occupant != null && Occupant != block)
            {
                var previous = Occupant;
                previous.DetachFromSocket(this);
                Destroy(previous.gameObject);
            }
            block.AttachToSocket(this);
            Occupant = block;
            RefreshPrompt();
            return true;
        }

        public void Release(F06BlockDragView block)
        {
            if (Occupant != block) return;
            Occupant = null;
            RefreshPrompt();
        }

        /// <summary>积木被拖回原槽时恢复占用登记。</summary>
        public void Restore(F06BlockDragView block)
        {
            if (socketType != F06SocketType.Root) Occupant = block;
            RefreshPrompt();
        }

        internal void StyleWell()
        {
            if (socketType == F06SocketType.Root || well != null) return;
            var image = GetComponent<Image>();
            if (image != null) image.enabled = false;
            var frame = F06ProgrammingStyle.Rect(transform, "SocketWell");
            F06ProgrammingStyle.Stretch(frame, Vector2.zero, Vector2.zero);
            frame.SetAsFirstSibling();
            well = frame.gameObject.AddComponent<F06SocketOutline>();
            well.Shape = socketType;
            well.color = F06ProgrammingStyle.Well;
            well.raycastTarget = true;

            var label = F06ProgrammingStyle.Rect(frame, "SocketPrompt");
            F06ProgrammingStyle.Stretch(label, new Vector2(16, 0), new Vector2(-16, 0));
            var font = GetComponentInParent<F06BlockDragView>().GetComponentInChildren<TMP_Text>().font;
            string prompt = socketType == F06SocketType.Value ? "放入检测结果" :
                socketType == F06SocketType.Boolean ? "放入故障判断" : "放入维修动作";
            emptyLabel = F06ProgrammingStyle.Label(label, font, prompt, 20,
                F06ProgrammingStyle.Muted, TextAlignmentOptions.Center);
            RefreshPrompt();
        }

        internal void PreviewDrop(F06BlockDragView block)
        {
            var edge = block == null ? new Color32(87, 112, 109, 255) :
                Accepts(block) ? (Color32)F06ProgrammingStyle.Connect : (Color32)F06ProgrammingStyle.Invalid;
            if (well != null)
            {
                well.Edge = edge;
                well.SetVerticesDirty();
            }
            else if (socketType == F06SocketType.Root)
            {
                if (block != null && rootDropFeedback == null)
                {
                    var line = F06ProgrammingStyle.Rect(Content, "DropIndicator");
                    line.anchorMin = new Vector2(0, 0);
                    line.anchorMax = new Vector2(1, 0);
                    line.offsetMin = new Vector2(0, 0);
                    line.offsetMax = new Vector2(0, 4);
                    line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    rootDropFeedback = F06ProgrammingStyle.Image(line, edge);
                }
                if (rootDropFeedback != null)
                {
                    rootDropFeedback.gameObject.SetActive(block != null);
                    rootDropFeedback.color = edge;
                }
            }
        }

        private void RefreshPrompt()
        {
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(Occupant == null);
        }

        public void OnDrop(PointerEventData eventData)
        {
            var block = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<F06BlockDragView>() : null;
            if (block != null) block.DropOnSocket(this);
        }
    }

    public enum F06SocketType
    {
        Root = 0,
        Value = 1,
        Boolean = 2,
        Body = 3
    }
}
