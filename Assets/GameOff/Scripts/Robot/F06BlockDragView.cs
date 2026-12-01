using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift.F06
{
    /// <summary>
    /// 积木拖动：调色板原型拖出时复制实例，工作区积木直接移动。
    /// 拖动实例放到 DragLayer 顶层并关闭射线屏蔽，结束后由插槽接受或还原。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class F06BlockDragView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] private F06BlockType blockType;
        [SerializeField] private FaultKind faultKind;
        [SerializeField] private RepairFunction repairFunction;
        [SerializeField] private bool paletteSource = true;
        [SerializeField] private RectTransform rectTransform;

        private CanvasGroup canvasGroup;
        private Canvas canvas;
        private RectTransform dragLayer;
        private F06RobotProgrammingUI programmingUI;
        private F06BlockDragView template;
        private F06TypedSocket previewSocket;
        private Transform originalParent;
        private int originalIndex;
        private Vector2 originalPosition;
        private Vector3 originalScale;
        private Vector2 pointerOffset;
        private F06BlockDragView dragged;
        private bool accepted;

        public F06BlockType BlockType => blockType;
        public FaultKind FaultKind => faultKind;
        public RepairFunction RepairFunction => repairFunction;
        public bool IsPaletteSource => paletteSource;

        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (rectTransform == null) rectTransform = transform as RectTransform;
            canvas = GetComponentInParent<Canvas>();
            programmingUI = GetComponentInParent<F06RobotProgrammingUI>();
        }

        internal void SetPaletteTemplate(F06BlockDragView source)
        {
            template = source;
            blockType = source.BlockType;
            faultKind = source.FaultKind;
            repairFunction = source.RepairFunction;
        }

        internal F06BlockDragView CreateWorkspaceBlock(Transform parent)
        {
            var source = template != null ? template : this;
            var clone = Instantiate(source.gameObject, parent, false);
            clone.name = source.name;
            var block = clone.GetComponent<F06BlockDragView>();
            block.paletteSource = false;
            clone.transform.localScale = Vector3.one;
            clone.SetActive(true);
            F06ProgrammingStyle.StyleWorkspaceBlock(block);
            return block;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || dragged != null) return;
            if (programmingUI != null && programmingUI.DiscoveryOpen) return;
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            if (dragLayer == null) dragLayer = FindDragLayer(canvas.transform);
            if (dragLayer == null) dragLayer = canvas.transform as RectTransform;
            if (dragLayer == null) return;

            originalParent = transform.parent;
            originalIndex = transform.GetSiblingIndex();
            originalPosition = rectTransform != null ? rectTransform.anchoredPosition : Vector2.zero;
            originalScale = transform.localScale;
            pointerOffset = Vector2.zero;

            var ownerSocket = originalParent != null ? originalParent.GetComponentInParent<F06TypedSocket>() : null;
            if (!paletteSource && ownerSocket != null) ownerSocket.Release(this);

            if (paletteSource)
            {
                dragged = CreateWorkspaceBlock(dragLayer);
            }
            else
            {
                dragged = this;
                transform.SetParent(dragLayer, true);
                Vector2 position = dragLayer.InverseTransformPoint(transform.position);
                if (TryGetPointer(eventData, out var pointer)) pointerOffset = position - pointer;
            }

            dragged.accepted = false;
            dragged.canvasGroup.blocksRaycasts = false;
            dragged.canvasGroup.alpha = 0.86f;
            Follow(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragged == null) return;
            Follow(eventData);
            var hit = eventData.pointerCurrentRaycast.gameObject;
            var socket = hit != null ? hit.GetComponentInParent<F06TypedSocket>() : null;
            if (socket == previewSocket) return;
            previewSocket?.PreviewDrop(null);
            previewSocket = socket;
            previewSocket?.PreviewDrop(dragged);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (dragged == null) return;
            previewSocket?.PreviewDrop(null);
            previewSocket = null;
            dragged.canvasGroup.blocksRaycasts = true;
            dragged.canvasGroup.alpha = 1f;
            var active = dragged;
            dragged = null;
            if (active.accepted)
            {
                programmingUI?.SaveDraft();
                return;
            }

            if (active != this)
            {
                Destroy(active.gameObject);
                return;
            }

            if (originalParent != null)
            {
                transform.SetParent(originalParent, false);
                transform.SetSiblingIndex(originalIndex);
                if (rectTransform != null) rectTransform.anchoredPosition = originalPosition;
                transform.localScale = originalScale;
                var socket = originalParent.GetComponentInParent<F06TypedSocket>();
                if (socket != null) socket.Restore(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Follow(PointerEventData eventData)
        {
            if (TryGetPointer(eventData, out var local)) dragged.rectTransform.localPosition = local + pointerOffset;
        }

        private bool TryGetPointer(PointerEventData eventData, out Vector2 position) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dragLayer, eventData.position, eventData.pressEventCamera, out position);

        /// <summary>递归查找 DragLayer（它可能在 ProgrammingRoot 之下，而不是 Canvas 直属子级）。</summary>
        private static RectTransform FindDragLayer(Transform root)
        {
            var direct = root.Find("DragLayer") as RectTransform;
            if (direct != null) return direct;
            var all = root.GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == "DragLayer") return all[i];
            return null;
        }

        /// <summary>由插槽 OnDrop 调用；pointerDrag 可能是调色板原型，转发到实际拖动实例。</summary>
        public void DropOnSocket(F06TypedSocket socket)
        {
            if (socket != null && dragged != null && socket.TryAccept(dragged)) dragged.accepted = true;
        }

        public void AttachToSocket(F06TypedSocket socket)
        {
            transform.SetParent(socket.Content, false);
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.anchoredPosition = Vector2.zero;
            float scale = 1f;
            if (socket.SocketType != F06SocketType.Root)
            {
                Vector2 opening = socket.Content.rect.size - new Vector2(8f, 6f);
                Vector2 size = rectTransform.rect.size;
                scale = Mathf.Clamp(Mathf.Min(opening.x / size.x, opening.y / size.y), 0.1f, 1f);
            }
            transform.localScale = Vector3.one * scale;
            accepted = true;
        }

        public void DetachFromSocket(F06TypedSocket socket)
        {
            if (socket != null) socket.Release(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Right) return;
            if (paletteSource) return;
            var socket = transform.parent != null ? transform.parent.GetComponentInParent<F06TypedSocket>() : null;
            if (socket != null) socket.Release(this);
            transform.SetParent(null, false);
            gameObject.SetActive(false);
            Destroy(gameObject);
            programmingUI?.SaveDraft();
        }
    }
}
