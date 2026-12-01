using UnityEngine;

namespace GameOff
{
    // Follow after movement/animation. No smoothing or dead zone: the player stays centered.
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private float cameraZ = -10f;
        private SpriteRenderer projection;
        private Vector3 blendStart;
        private float blendDuration, blendElapsed;
        public Vector3 FocusPosition => projection != null ? projection.bounds.center : targetRenderer != null ? targetRenderer.bounds.center :
            target != null ? target.position : Vector3.zero;

        public void Configure(Transform player)
        {
            target = player;
            targetRenderer = player != null ? player.GetComponent<SpriteRenderer>() : null;
            cameraZ = transform.position.z;
            SnapToTarget();
        }
        private void OnEnable() { SnapToTarget(); }
        private void LateUpdate()
        {
            if (target == null) return;
            Vector3 center = FocusPosition;
            center.z = cameraZ;
            blendElapsed += Time.unscaledDeltaTime;
            transform.position = blendElapsed < blendDuration
                ? Vector3.Lerp(blendStart, center, Mathf.SmoothStep(0f, 1f, blendElapsed / blendDuration)) : center;
        }

        internal void SetProjectionTarget(SpriteRenderer visual, float seconds)
        {
            projection = visual;
            blendStart = transform.position;
            blendElapsed = 0f;
            blendDuration = seconds;
            if (seconds <= 0f) SnapToTarget();
        }
        public void SnapToTarget()
        {
            if (target == null) return;
            blendElapsed = blendDuration;
            // Player pivot is at the feet; center the artwork instead of the feet.
            Vector3 center = FocusPosition;
            transform.position = new Vector3(center.x, center.y, cameraZ);
        }
    }
}
