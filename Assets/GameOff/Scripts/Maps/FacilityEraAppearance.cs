using UnityEngine;

namespace GameOff.Maps
{
    [DisallowMultipleComponent]
    public sealed class FacilityEraAppearance : MonoBehaviour
    {
        public Sprite beforeAccident;
        public Sprite afterAccident;
        [SerializeField] private bool aftermath = true;
        public bool IsAftermath => aftermath;
        public void SetAftermath(bool value)
        {
            aftermath = value;
            var renderer = GetComponentInChildren<SpriteRenderer>();
            if (renderer != null) renderer.sprite = value ? afterAccident : beforeAccident;
        }
        private void Awake() { SetAftermath(aftermath); }
        private void OnValidate() { SetAftermath(aftermath); }
    }
}
