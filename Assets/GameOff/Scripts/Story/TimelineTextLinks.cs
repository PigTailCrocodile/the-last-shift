using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Shift.Investigation
{
    internal sealed class TimelineTextLinks : MonoBehaviour, IPointerClickHandler
    {
        private TMP_Text text;
        private Action<string> open;

        internal void Initialize(TMP_Text label, Action<string> clicked)
        {
            text = label;
            open = clicked;
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.RectangleContainsScreenPoint(text.rectTransform, pointer.position, pointer.pressEventCamera))
                return;
            int index = TMP_TextUtilities.FindIntersectingLink(text, pointer.position, pointer.pressEventCamera);
            if (index >= 0) open?.Invoke(text.textInfo.linkInfo[index].GetLinkID());
        }
    }

    internal sealed class TimelineHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Action<bool> hover;

        internal void Initialize(Action<bool> changed) => hover = changed;
        public void OnPointerEnter(PointerEventData pointer) => hover?.Invoke(true);
        public void OnPointerExit(PointerEventData pointer) => hover?.Invoke(false);
    }
}
