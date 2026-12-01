using GameOff;
using UnityEngine;

namespace Shift.Investigation
{
    [DefaultExecutionOrder(9200)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class P0GearHighlight : MonoBehaviour
    {
        private PlayerShiftState shift;
        private SpriteRenderer source, outline;

        private void Start()
        {
            shift = FindObjectOfType<PlayerShiftState>();
            source = GetComponent<SpriteRenderer>();
            outline = new GameObject("Second gear highlight").AddComponent<SpriteRenderer>();
            outline.transform.SetParent(transform, false);
            outline.transform.localScale = new Vector3(1.12f, 1.07f, 1f);
            outline.sprite = source.sprite;
            outline.color = new Color32(97, 211, 192, 150);
            outline.enabled = false;
        }

        private void LateUpdate()
        {
            if (outline == null) return;
            outline.enabled = shift != null && shift.CurrentGear == ShiftGear.Two && source.enabled;
            outline.sortingLayerID = source.sortingLayerID;
            outline.sortingOrder = source.sortingOrder - 1;
        }

        private void OnDisable()
        {
            if (outline != null) outline.enabled = false;
        }
    }
}
