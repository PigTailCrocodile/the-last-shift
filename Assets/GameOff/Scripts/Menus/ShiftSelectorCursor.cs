using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameOff.Menus
{
    public sealed class ShiftSelectorCursor : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        [SerializeField] private RectTransform cursor;
        [SerializeField] private float spacing;

        public void Configure(RectTransform icon, float distance)
        {
            cursor = icon;
            spacing = distance;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!GetComponent<Selectable>().IsInteractable()) return;
            EventSystem.current?.SetSelectedGameObject(gameObject, eventData);
            Align();
        }

        public void OnSelect(BaseEventData eventData) => Align();

        public void Align()
        {
            if (cursor == null || !GetComponent<Selectable>().IsInteractable()) return;
            cursor.gameObject.SetActive(true);
            var rect = (RectTransform)transform;
            cursor.anchoredPosition = rect.anchoredPosition - Vector2.right * (rect.rect.width * .5f + spacing);
        }
    }
}
