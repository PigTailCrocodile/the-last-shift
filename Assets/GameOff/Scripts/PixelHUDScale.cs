using UnityEngine;

namespace GameOff
{
    [RequireComponent(typeof(Canvas))]
    public sealed class PixelHUDScale : MonoBehaviour
    {
        private void OnEnable() { Apply(); }
        private void Update() { Apply(); }
        private void Apply()
        {
            GetComponent<Canvas>().scaleFactor = Mathf.Max(1, Mathf.Floor(Mathf.Min(Screen.width / 640f, Screen.height / 360f)));
        }
    }
}
