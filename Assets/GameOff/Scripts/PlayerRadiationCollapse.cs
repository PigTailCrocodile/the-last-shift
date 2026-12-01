using System.Collections;
using System.Collections.Generic;
using GameOff.Maps;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace GameOff
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMoveRight), typeof(PlayerShiftState), typeof(BoxCollider2D))]
    public sealed class PlayerRadiationCollapse : MonoBehaviour
    {
        [SerializeField] private string medicalRoomId = "F15";
        [SerializeField] private Vector2 medicalPoint = new(9.5f, 3.5f);
        [SerializeField, Min(.05f)] private float secondsPerFallFrame = .26f;
        [SerializeField, Min(.1f)] private float fadeOutSeconds = 1.8f;
        [SerializeField, Min(0f)] private float blackHoldSeconds = .25f;
        [SerializeField, Min(.1f)] private float fadeInSeconds = 1.05f;

        private static readonly float[] EyelidOpacity = { 0f, .43f, .26f, .79f, .65f, 1f };
        private readonly List<Collider2D> hits = new();
        private PlayerShiftState shift;
        private PlayerMoveRight movement;
        private Rigidbody2D body;
        private BoxCollider2D footprint;
        private Animator animator;
        private SpriteRenderer visual;
        private Sprite[] frames;
        private Coroutine recovery;
        private Image blackout;
        private Sprite standingSprite;
        private bool animatorWasEnabled, flipBefore, posing;

        public bool IsRecovering => recovery != null;

        private void Awake()
        {
            shift = GetComponent<PlayerShiftState>();
            movement = GetComponent<PlayerMoveRight>();
            body = GetComponent<Rigidbody2D>();
            footprint = GetComponent<BoxCollider2D>();
            animator = GetComponent<Animator>();
            visual = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (!shift.IsRadiationFull || IsRecovering || movement.HasWorldInputLock || shift.SelectionLocked) return;

            if (frames == null)
            {
                frames = new Sprite[6];
                for (int i = 0; i < frames.Length; i++)
                    frames[i] = Resources.Load<Sprite>("Player/RadiationCollapse/fall" + (i + 1));
            }
            recovery = StartCoroutine(Recover());
        }

        private IEnumerator Recover()
        {
            if (shift.IsProjected) shift.FinishProjection();
            movement.SetRecoveryLocked(true);
            shift.SetSelectionLocked(true);
            GetComponent<PlayerGearOneAttack>()?.FinishAttack();
            standingSprite = visual.sprite;
            flipBefore = visual.flipX;
            animatorWasEnabled = animator.enabled;
            animator.enabled = false;
            visual.flipX = movement.FacingLeft;
            posing = true;

            foreach (var frame in frames)
            {
                if (frame != null) visual.sprite = frame;
                yield return new WaitForSecondsRealtime(secondsPerFallFrame);
            }

            CreateBlackout();
            for (int i = 1; i < EyelidOpacity.Length; i++)
                yield return Fade(EyelidOpacity[i - 1], EyelidOpacity[i], fadeOutSeconds / (EyelidOpacity.Length - 1));

            if (!TryMoveToMedicalFloor())
                Debug.LogError($"[Radiation] No clear recovery floor in {medicalRoomId}.", this);

            RestorePose();
            shift.RecoverFromRadiation();
            if (Camera.main != null && Camera.main.TryGetComponent<PlayerCameraFollow>(out var follow))
                follow.SnapToTarget();

            yield return new WaitForSecondsRealtime(blackHoldSeconds);
            yield return Fade(1f, 0f, fadeInSeconds);
            FinishRecovery();
        }

        private void CreateBlackout()
        {
            var canvasObject = new GameObject("RadiationRecoveryFade", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            blackout = new GameObject("Blackout", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = blackout.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            blackout.color = Color.clear;
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            for (float elapsed = 0f; elapsed < duration;)
            {
                elapsed += Time.unscaledDeltaTime;
                blackout.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(from, to, elapsed / duration));
                yield return null;
            }
            blackout.color = new Color(0f, 0f, 0f, to);
        }

        internal bool TryMoveToMedicalFloor()
        {
            if (!TryFindMedicalFloor(out var point)) return false;
            MoveTo(point);
            return true;
        }

        internal bool TryMoveToCheckpoint(Vector2 point)
        {
            if (float.IsNaN(point.x) || float.IsNaN(point.y) ||
                float.IsInfinity(point.x) || float.IsInfinity(point.y)) return false;
            foreach (var room in FindObjectsOfType<MapLayoutRoot>())
            {
                if (room.gameObject.scene != gameObject.scene) continue;
                var floor = room.transform.Find("Floor")?.GetComponent<Tilemap>();
                if (floor == null || !floor.HasTile(floor.WorldToCell(point)) || !IsClear(point)) continue;
                MoveTo(point);
                return true;
            }
            return false;
        }

        private void MoveTo(Vector2 point)
        {
            body.velocity = Vector2.zero;
            body.position = point;
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            Physics2D.SyncTransforms();
        }

        private bool TryFindMedicalFloor(out Vector2 destination)
        {
            foreach (var room in FindObjectsOfType<MapLayoutRoot>())
            {
                if (room.gameObject.scene != gameObject.scene || room.layout == null ||
                    room.layout.roomId != medicalRoomId)
                    continue;
                var floor = room.transform.Find("Floor")?.GetComponent<Tilemap>();
                if (floor == null) continue;

                Vector3 preferred = room.transform.TransformPoint(medicalPoint);
                Vector3Int preferredCell = floor.WorldToCell(preferred);
                if (floor.HasTile(preferredCell) && IsClear(preferred))
                {
                    destination = preferred;
                    return true;
                }

                float best = float.PositiveInfinity;
                destination = default;
                foreach (var cell in floor.cellBounds.allPositionsWithin)
                {
                    if (!floor.HasTile(cell)) continue;
                    Vector3 point = floor.GetCellCenterWorld(cell);
                    float distance = (point - preferred).sqrMagnitude;
                    if (distance >= best || !IsClear(point)) continue;
                    best = distance;
                    destination = point;
                }
                return !float.IsPositiveInfinity(best);
            }
            destination = default;
            return false;
        }

        private bool IsClear(Vector2 point)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
            Vector2 center = point + (Vector2)transform.TransformVector(footprint.offset);
            Physics2D.OverlapBox(center, footprint.bounds.size, transform.eulerAngles.z, filter, hits);
            foreach (var hit in hits)
                if (hit.attachedRigidbody != body) return false;
            return true;
        }

        private void RestorePose()
        {
            if (!posing) return;
            visual.sprite = standingSprite;
            visual.flipX = flipBefore;
            animator.enabled = animatorWasEnabled;
            posing = false;
        }

        private void FinishRecovery()
        {
            if (blackout != null) Destroy(blackout.transform.parent.gameObject);
            blackout = null;
            RestorePose();
            movement.SetRecoveryLocked(false);
            shift.SetSelectionLocked(false);
            recovery = null;
        }

        private void OnDisable()
        {
            if (!IsRecovering) return;
            StopCoroutine(recovery);
            FinishRecovery();
        }
    }
}
