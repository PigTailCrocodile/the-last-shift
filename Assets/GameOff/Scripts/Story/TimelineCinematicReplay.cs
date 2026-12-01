using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using SHIFT.Journal;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.Investigation
{
    internal sealed class TimelineCinematicReplay : MonoBehaviour
    {
        private const string ResourceRoot = "Story/Cinematics/";
        private const float FadeSeconds = .55f;

        [Serializable] private sealed class Catalog
        {
            public EventReplay[] events;
            public Portrait[] portraits;
            public Shot[] shots;
        }

        [Serializable] internal sealed class EventReplay
        {
            public string eventId, targetId, briefTitle, briefBody;
            public string[] requiresAny, shotIds;

            public bool IsAvailable(JournalService journal) =>
                requiresAny.Length == 0 || requiresAny.Any(journal.HasEntry);
        }

        [Serializable] private sealed class Portrait
        {
            public string id, name;
            public Rect head;
        }

        [Serializable] private sealed class Shot
        {
            public string id;
            public Line[] lines;
        }

        [Serializable] private sealed class Line
        {
            public string speakerId, text;
        }

        private sealed class PreparedShot
        {
            public Sprite Image;
            public string[] Lines, Speakers;
            public Sprite[] Portraits;
            public Rect[] HeadWindows;
        }

        private static Catalog catalog;
        private static TimelineCinematicReplay active;
        private CanvasGroup surface;
        private JournalUIController view;
        private PlayerMoveRight player;
        private PlayerShiftState shift;
        private bool cancelled, showingDialogue;

        internal static bool IsPlaying => active != null;
        private static Catalog Data => catalog ??= JsonUtility.FromJson<Catalog>(
            Resources.Load<TextAsset>(ResourceRoot + "ReplayCatalog").text);
        internal static IReadOnlyList<EventReplay> Events => Data.events;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            active = null;
            catalog = null;
        }

        internal static bool TryStart(EventReplay entry, TimelineRewindRequest request, JournalUIController view,
            JournalService journal, PlayerMoveRight player, PlayerShiftState shift, Action closeTimeline)
        {
            if (IsPlaying || view.IsReadingDialogue || !entry.IsAvailable(journal) || view.DialogueHost == null)
                return false;

            var playerPortrait = player.GetComponent<SpriteRenderer>()?.sprite;
            var portraits = Data.portraits.ToDictionary(portrait => portrait.id);
            var portraitSprites = new Dictionary<string, Sprite>();
            var prepared = new List<PreparedShot>();
            foreach (string shotId in entry.shotIds)
            {
                var shot = Data.shots.FirstOrDefault(candidate => candidate.id == shotId);
                var image = Resources.Load<Sprite>(ResourceRoot + "Shots/" + shotId);
                if (shot == null || image == null || shot.lines.Length == 0)
                {
                    Debug.LogError($"[Timeline] Missing cinematic shot {shotId}");
                    return false;
                }

                int count = shot.lines.Length;
                var frame = new PreparedShot
                {
                    Image = image, Lines = new string[count], Speakers = new string[count],
                    Portraits = new Sprite[count], HeadWindows = new Rect[count]
                };
                for (int index = 0; index < count; index++)
                {
                    var line = shot.lines[index];
                    frame.Lines[index] = line.text;
                    if (line.speakerId == "PLAYER")
                    {
                        frame.Speakers[index] = "主角";
                        frame.Portraits[index] = playerPortrait;
                        continue;
                    }
                    if (!portraits.TryGetValue(line.speakerId, out var portrait))
                    {
                        Debug.LogError($"[Timeline] Unknown cinematic speaker {line.speakerId}");
                        return false;
                    }
                    if (!portraitSprites.TryGetValue(portrait.id, out var sprite))
                    {
                        sprite = Resources.Load<Sprite>(ResourceRoot + "Portraits/" + portrait.id);
                        portraitSprites[portrait.id] = sprite;
                    }
                    if (sprite == null)
                    {
                        Debug.LogError($"[Timeline] Missing cinematic portrait {portrait.id}");
                        return false;
                    }
                    frame.Speakers[index] = portrait.name;
                    frame.Portraits[index] = sprite;
                    frame.HeadWindows[index] = portrait.head;
                }
                prepared.Add(frame);
            }
            if (prepared.Count == 0) return false;

            closeTimeline();
            var root = P0Panel.Rect(view.DialogueHost, "TimelineCinematicReplay", 0, 0, 1, 1);
            var replay = root.gameObject.AddComponent<TimelineCinematicReplay>();
            active = replay;
            replay.view = view;
            replay.player = player;
            replay.shift = shift;
            player.SetTimelineLocked(true);
            shift.SetSelectionLocked(true);
            replay.StartCoroutine(replay.Play(prepared, request, journal));
            return true;
        }

        private IEnumerator Play(List<PreparedShot> shots, TimelineRewindRequest request, JournalService journal)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingLayerID = view.DialogueHost.GetComponentInParent<Canvas>().sortingLayerID;
            canvas.sortingOrder = 30000;
            gameObject.AddComponent<GraphicRaycaster>();
            surface = gameObject.AddComponent<CanvasGroup>();
            surface.alpha = 0;
            var black = P0Panel.Rect(transform, "Black", 0, 0, 1, 1).gameObject.AddComponent<Image>();
            black.color = Color.black;
            var front = Picture("PictureA");
            var back = Picture("PictureB");
            yield return Fade(surface, 0, 1, true);

            foreach (var shot in shots)
            {
                if (cancelled) break;
                back.sprite = shot.Image;
                back.transform.SetAsLastSibling();
                yield return Fade(back.GetComponent<CanvasGroup>(), 0, 1, true);
                if (cancelled) break;
                front.GetComponent<CanvasGroup>().alpha = 0;
                (front, back) = (back, front);

                bool finished = false, advanced = false;
                showingDialogue = view.PlayHistoricalSpeech(shot.Lines, shot.Speakers, shot.Portraits,
                    (RectTransform)transform, shot.HeadWindows, () => advanced = true, () => finished = true);
                if (showingDialogue)
                    while (!finished) yield return null;
                showingDialogue = false;
                if (advanced) continue;
                cancelled = true;
                break;
            }

            bool completed = !cancelled;
            if (completed && request.EventId == F16SmallJump.EventId)
                F16SmallJump.Record(journal, request.Timestamp,
                    shots.SelectMany(shot => shot.Lines.Select((line, index) => shot.Speakers[index] + "：" + line)));

            // Keep the photograph opaque while it fades to the black backing.
            yield return Fade(front.GetComponent<CanvasGroup>(), front.GetComponent<CanvasGroup>().alpha, 0, false);
            yield return Fade(back.GetComponent<CanvasGroup>(), back.GetComponent<CanvasGroup>().alpha, 0, false);
            if (completed && view != null) P0Timeline.Open(view, journal, player, request.EventId);
            yield return Fade(surface, surface.alpha, 0, false);
            Destroy(gameObject);
        }

        private Image Picture(string name)
        {
            var rect = P0Panel.Rect(transform, name, 0, 0, 1, 1);
            var image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            rect.gameObject.AddComponent<CanvasGroup>().alpha = 0;
            return image;
        }

        private IEnumerator Fade(CanvasGroup layer, float start, float end, bool interruptible)
        {
            layer.alpha = start;
            if (Mathf.Approximately(start, end)) yield break;
            float elapsed = 0;
            while (elapsed < FadeSeconds && !(interruptible && cancelled))
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                layer.alpha = Mathf.Lerp(start, end, Mathf.SmoothStep(0, 1, elapsed / FadeSeconds));
            }
        }

        private void Update()
        {
            if (!showingDialogue && Input.GetKeyDown(KeyCode.Escape)) cancelled = true;
        }

        private void OnDestroy()
        {
            if (active != this) return;
            if (showingDialogue && view != null) view.EndObservation();
            if (player != null && (view == null || view.Timeline == null)) player.SetTimelineLocked(false);
            if (shift != null)
            {
                shift.SetSelectionLocked(false);
                if (shift.CurrentGear == ShiftGear.R) shift.TrySelectSilently(ShiftGear.N);
            }
            active = null;
        }
    }
}
