using System.Collections;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameOff.Maps
{
    [DisallowMultipleComponent]
    public sealed class WalkableStairPair : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D player;
        [SerializeField] private PlayerCameraFollow playerCamera;
        [SerializeField] private JournalUIController journal;
        [SerializeField] private MonoBehaviour interactionBlocker;
        [SerializeField] private Transform lowerCrossing;
        [SerializeField] private Transform upperCrossing;
        [SerializeField] private Transform lowerLanding;
        [SerializeField] private Transform upperLanding;
        [SerializeField, Min(0.1f)] private float crossingWidth = 1.3f;
        [SerializeField, Min(0f)] private float fadeSeconds = .16f;

        private Vector2 previousPosition;
        private bool hasPreviousPosition;
        private Coroutine transition;
        private PlayerMoveRight movement;
        private Canvas blackoutCanvas;
        private Image blackout;

        private void OnDisable()
        {
            if (transition != null) StopCoroutine(transition);
            transition = null;
            if (movement != null) movement.SetStairTransitionLocked(false);
            if (blackoutCanvas != null) blackoutCanvas.enabled = false;
            hasPreviousPosition = false;
        }

        private void OnDestroy()
        {
            if (blackoutCanvas != null) Destroy(blackoutCanvas.gameObject);
        }

        private void FixedUpdate()
        {
            if (player == null || transition != null) return;
            if (movement == null) movement = player.GetComponent<PlayerMoveRight>();
            Vector2 current = player.position;
            bool blocked = (journal != null && journal.IsOpen) ||
                (movement != null && movement.IsRecoveringFromRadiation) ||
                (interactionBlocker is IInteractionBlocker blocker && blocker.BlocksInteraction);
            if (hasPreviousPosition && !blocked)
            {
                if (CanCross(lowerCrossing, upperLanding, previousPosition, current))
                {
                    BeginTransition(upperLanding);
                    return;
                }
                else if (CanCross(upperCrossing, lowerLanding, previousPosition, current))
                {
                    BeginTransition(lowerLanding);
                    return;
                }
            }
            previousPosition = current;
            hasPreviousPosition = !blocked;
        }

        private bool CanCross(Transform crossing, Transform landing, Vector2 before, Vector2 after)
        {
            return crossing != null && landing != null &&
                landing.gameObject.activeInHierarchy &&
                CrossesStep(crossing.InverseTransformPoint(before), crossing.InverseTransformPoint(after), crossingWidth * 0.5f);
        }

        // Local +Y points in the travel direction. Interpolate where the feet crossed the line
        // so a fast step cannot skip a thin trigger and a diagonal can still use the lane.
        public static bool CrossesStep(Vector2 before, Vector2 after, float halfWidth)
        {
            if (before.y >= 0f || after.y < 0f) return false;
            float fraction = -before.y / (after.y - before.y);
            return Mathf.Abs(Mathf.LerpUnclamped(before.x, after.x, fraction)) <= halfWidth;
        }

        private void BeginTransition(Transform landing)
        {
            hasPreviousPosition = false;
            if (fadeSeconds <= 0f)
            {
                previousPosition = MoveTo(landing);
                hasPreviousPosition = true;
                return;
            }
            transition = StartCoroutine(FadeAcross(landing));
        }

        private IEnumerator FadeAcross(Transform landing)
        {
            if (movement != null) movement.SetStairTransitionLocked(true);
            player.velocity = Vector2.zero;
            CreateBlackout();
            blackoutCanvas.enabled = true;
            yield return Fade(0f, 1f);
            if (player != null && landing != null && landing.gameObject.activeInHierarchy)
                previousPosition = MoveTo(landing);
            yield return Fade(1f, 0f);
            blackoutCanvas.enabled = false;
            if (movement != null) movement.SetStairTransitionLocked(false);
            hasPreviousPosition = player != null;
            if (hasPreviousPosition) previousPosition = player.position;
            transition = null;
        }

        private IEnumerator Fade(float from, float to)
        {
            SetBlackout(from);
            float duration = Mathf.Max(.01f, fadeSeconds);
            for (float time = 0; time < duration;)
            {
                yield return null;
                time += Time.unscaledDeltaTime;
                SetBlackout(Mathf.SmoothStep(from, to, time / duration));
            }
        }

        private void SetBlackout(float alpha) => blackout.color = new Color(0f, 0f, 0f, alpha);

        private void CreateBlackout()
        {
            if (blackoutCanvas != null) return;
            var host = new GameObject("StairFade", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(host, gameObject.scene);
            blackoutCanvas = host.GetComponent<Canvas>();
            blackoutCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            blackoutCanvas.sortingOrder = -50; // Above circular vision, below the HUD.
            var panel = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(host.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            blackout = panel.GetComponent<Image>();
            blackout.raycastTarget = false;
        }

        private Vector2 MoveTo(Transform landing)
        {
            Vector2 point = landing.position;
            player.velocity = Vector2.zero;
            player.position = point;
            player.transform.position = new Vector3(point.x, point.y, player.transform.position.z);
            Physics2D.SyncTransforms();
            if (playerCamera != null) playerCamera.SnapToTarget();
            return point;
        }
    }
}
