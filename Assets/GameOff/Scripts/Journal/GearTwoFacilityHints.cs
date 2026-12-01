using System;
using System.Collections.Generic;
using GameOff;
using SHIFT.Interaction;
using UnityEngine;

namespace SHIFT.Journal
{
    [DisallowMultipleComponent]
    internal sealed class GearTwoFacilityHints : MonoBehaviour
    {
        private const string FrameResourcePath = "Interaction/FacilitySense";
        private const int IntroFrames = 4;
        private const int TotalFrames = 40;
        private const float FramesPerSecond = 24f;
        private const float ScanInterval = .08f;
        private const float MarkerSize = 1.25f;

        private readonly List<Collider2D> colliders = new List<Collider2D>(64);
        private readonly Dictionary<MonoBehaviour, string> facilityIds = new Dictionary<MonoBehaviour, string>();
        private readonly InvestigationContext context = new InvestigationContext();
        private PlayerInvestigator2D investigator;
        private PlayerShiftState shift;
        private PlayerCircularVision vision;
        private ContactFilter2D filter;
        private Sprite[] frames;
        private SpriteRenderer marker;
        private MonoBehaviour activeFacility;
        private float nextScan;
        private float playbackTime;

        internal void Initialize(PlayerInvestigator2D player, PlayerShiftState state, PlayerCircularVision playerVision,
            LayerMask layers)
        {
            investigator = player;
            shift = state;
            vision = playerVision;
            filter.SetLayerMask(layers);
            filter.useTriggers = true;
            context.player = gameObject;
        }

        private void LateUpdate()
        {
            if (shift == null || shift.CurrentGear != ShiftGear.Two || vision == null || !vision.isActiveAndEnabled)
            {
                StopHint();
                nextScan = 0f;
                return;
            }

            var journal = JournalService.Instance;
            if (journal == null || investigator.BlocksGameplayInput)
            {
                if (marker != null) marker.enabled = false;
                nextScan = 0f;
                return;
            }

            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + ScanInterval;
                Scan(journal);
            }

            if (activeFacility == null || marker == null) return;
            int frame = Mathf.FloorToInt(playbackTime * FramesPerSecond);
            if (frame >= TotalFrames)
            {
                float introDuration = IntroFrames / FramesPerSecond;
                float loopDuration = (TotalFrames - IntroFrames) / FramesPerSecond;
                playbackTime = introDuration + Mathf.Repeat(playbackTime - introDuration, loopDuration);
                frame = Mathf.Clamp(Mathf.FloorToInt(playbackTime * FramesPerSecond), IntroFrames, TotalFrames - 1);
            }
            marker.sprite = frames[frame];
            marker.enabled = true;
            playbackTime += Time.unscaledDeltaTime;
        }

        private void Scan(JournalService journal)
        {
            float radius = Mathf.Max(.1f, vision.visionRadius);
            Vector2 feet = transform.position;
            Vector2 origin = feet + vision.centerOffset;
            Physics2D.OverlapCircle(origin, radius, filter, colliders);
            MonoBehaviour nearest = null;
            Vector2 anchor = default;
            float bestDistance = float.PositiveInfinity;
            var camera = vision.viewCamera != null ? vision.viewCamera : Camera.main;

            foreach (var collider in colliders)
            {
                var facility = PlayerInvestigator2D.ResolveTarget(collider);
                if (facility == null || facility.gameObject.scene != gameObject.scene) continue;

                Vector2 pad = collider.ClosestPoint(feet);
                float distance = (pad - feet).sqrMagnitude;
                if (distance >= bestDistance) continue;
                context.target = facility.gameObject;
                bool available = facility is IInteractionHintAvailability preview
                    ? preview.CanShowInteractionHint
                    : ((IPlayerInteractable)facility).CanInteract(context);
                if (!available || (facility != activeFacility && journal.HasConsumedFacilityHint(IdOf(facility)))) continue;

                Vector2 focus = facility.TryGetComponent<SpriteRenderer>(out var visual) && visual.enabled && visual.sprite != null
                    ? (Vector2)visual.bounds.center : collider.bounds.center;
                // Prefer the visible part of the facility if its sprite center is outside the vision circle.
                if ((focus - origin).sqrMagnitude >= radius * radius) focus = collider.ClosestPoint(origin);
                if ((focus - origin).sqrMagnitude >= radius * radius || !IsOnScreen(camera, focus)) continue;

                nearest = facility;
                anchor = focus;
                bestDistance = distance;
            }

            if (nearest == null)
            {
                StopHint();
                return;
            }
            if (nearest != activeFacility)
            {
                if (!PrepareMarker() || !journal.ConsumeFacilityHint(IdOf(nearest))) return;
                activeFacility = nearest;
                playbackTime = 0f;
                ExplorationAudio.Play(ExplorationSound.Scan);
            }
            marker.transform.position = new Vector3(anchor.x, anchor.y, nearest.transform.position.z);
        }

        private static bool IsOnScreen(Camera camera, Vector2 point)
        {
            if (camera == null) return false;
            Vector3 viewport = camera.WorldToViewportPoint(point);
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        private bool PrepareMarker()
        {
            if (frames == null)
            {
                frames = Resources.LoadAll<Sprite>(FrameResourcePath);
                Array.Sort(frames, (left, right) => string.CompareOrdinal(left.name, right.name));
                if (frames.Length != TotalFrames)
                    Debug.LogError($"Expected {TotalFrames} facility marker frames, found {frames.Length}.", this);
            }
            if (frames.Length != TotalFrames) return false;
            if (marker != null) return true;
            marker = new GameObject("FacilitySenseMarker").AddComponent<SpriteRenderer>();
            marker.transform.localScale = new Vector3(MarkerSize, MarkerSize, 1f);
            marker.sortingOrder = short.MaxValue;
            marker.enabled = false;
            return true;
        }

        private string IdOf(MonoBehaviour facility)
        {
            if (!facilityIds.TryGetValue(facility, out string id))
            {
                id = ApproachStory.InstanceId(facility, distinguishPlacementChildren: true);
                facilityIds.Add(facility, id);
            }
            return id;
        }

        internal void RecordInteraction(MonoBehaviour facility)
        {
            if (facility == null) return;
            JournalService.Instance?.ConsumeFacilityHint(IdOf(facility));
            if (facility != activeFacility) return;
            StopHint();
            nextScan = 0f;
        }

        private void StopHint()
        {
            activeFacility = null;
            if (marker != null) marker.enabled = false;
        }

        private void OnDisable() => StopHint();

        private void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
        }
    }
}
