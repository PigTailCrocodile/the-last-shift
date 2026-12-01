using System;
using System.Collections;
using System.IO;
using System.Linq;
using GameOff.Menus;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameOff.Cutscenes
{
    public sealed class CutscenePlayer : MonoBehaviour
    {
        private enum Phase { Transition, Typing, Holding }
        private static CutscenePlayer active;
        private bool advanceRequested, skipRequested, finishing;
        private Phase phase;

        [SerializeField] private GameObject content;
        [SerializeField] private Image artwork;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private Image nextPrompt;
        [SerializeField] private Button skip;
        [SerializeField] private CanvasGroup blackout;
        [SerializeField] private Sprite[] illustrations;
        [Tooltip("Advance automatically after the complete subtitle has been held for auto_hold_seconds.")]
        [SerializeField] private bool autoAdvance = true;

        public static bool IsPlaying => active != null;
        public bool AutoAdvance { get => autoAdvance; set => autoAdvance = value; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayback() => active = null;

        public void Configure(GameObject frameContent, Image CG, TMP_Text caption, Image next, Button skipButton,
            CanvasGroup black, Sprite[] frames)
        {
            content = frameContent;
            artwork = CG;
            subtitle = caption;
            nextPrompt = next;
            skip = skipButton;
            blackout = black;
            illustrations = frames;
        }

        public static bool PlayIntro(Func<IEnumerator> onComplete) => TryPlay(script => script.intro, onComplete);

        public static bool PlayEnding(Func<IEnumerator> onComplete) => TryPlay(script => script.ending, onComplete);

        internal static bool PlayCaseReturn(Func<IEnumerator> onComplete) =>
            TryPlay(script => script.case_return, onComplete);

        private static bool TryPlay(Func<CutsceneScript, CutsceneScript.Frame[]> selectFrames,
            Func<IEnumerator> onComplete)
        {
            if (IsPlaying) return false;
            var registry = Resources.Load<ShiftMenuRegistry>("ShiftMenuRegistry");
            var script = CutsceneScript.Load();
            var frames = script == null ? null : selectFrames(script);
            if (registry == null || registry.cutscene == null || frames == null || frames.Length == 0)
                return false;
            var sprites = frames.Select(registry.cutscene.GetArtwork).ToArray();
            if (sprites.Any(sprite => sprite == null)) return false;
            active = Instantiate(registry.cutscene);
            active.name = "CutsceneCanvas";
            DontDestroyOnLoad(active.gameObject);
            EventSystem.current?.SetSelectedGameObject(null);
            active.StartCoroutine(active.Play(frames, sprites, script.default_typewriter_chars_per_sec, onComplete));
            return true;
        }

        private Sprite GetArtwork(CutsceneScript.Frame frame)
        {
            if (!string.IsNullOrEmpty(frame.resource_sprite)) return Resources.Load<Sprite>(frame.resource_sprite);
            string name = Path.GetFileNameWithoutExtension(frame.cg_sprite);
            return Array.Find(illustrations, sprite => sprite != null && sprite.name == name);
        }

        private void Update()
        {
            if (active != this || finishing) return;
            bool click = Input.GetMouseButtonDown(0) &&
                !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)skip.transform, Input.mousePosition, null);
            if (click || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter))
                Advance();
        }

        public void Advance()
        {
            if (!finishing && (phase == Phase.Typing || phase == Phase.Holding)) advanceRequested = true;
        }

        public void Skip()
        {
            if (!finishing) skipRequested = true;
        }

        private IEnumerator Play(CutsceneScript.Frame[] frames, Sprite[] sprites, float charsPerSecond,
            Func<IEnumerator> onComplete)
        {
            blackout.alpha = 1;
            if (ShiftLanguage.English)
            {
                subtitle.fontSizeMin = Mathf.Min(subtitle.fontSizeMin, 11f);
                var caption = new GameObject("EnglishSkip", typeof(RectTransform)).GetComponent<RectTransform>();
                caption.SetParent(skip.transform, false);
                caption.anchorMin = new Vector2(.12f, .16f);
                caption.anchorMax = new Vector2(.88f, .84f);
                caption.offsetMin = caption.offsetMax = Vector2.zero;
                Shift.F06.F06ProgrammingStyle.Image(caption, new Color32(23, 31, 42, 255));
                var text = Shift.Investigation.P0Panel.Rect(caption, "Label", 0, 0, 1, 1);
                Shift.F06.F06ProgrammingStyle.Label(text, subtitle.font, "Skip >>", 9, subtitle.color,
                    TextAlignmentOptions.Center);
            }
            float fadeSeconds = frames[0].fade_duration;
            for (int i = 0; i < frames.Length && !skipRequested; i++)
            {
                var frame = frames[i];
                fadeSeconds = frame.fade_duration;
                phase = Phase.Transition;
                advanceRequested = false;
                nextPrompt.enabled = false;
                artwork.sprite = sprites[i];
                int visiblePrefix = string.IsNullOrEmpty(frame.timestamp) ? 0 : frame.timestamp.Length;
                ShiftLanguage.Set(subtitle, visiblePrefix == 0 ? frame.text : frame.timestamp + "\n" + frame.text);
                subtitle.maxVisibleCharacters = visiblePrefix;
                yield return Fade(0, fadeSeconds, true);
                if (skipRequested) break;
                yield return TypeLine(Mathf.Max(1, charsPerSecond), visiblePrefix);
                if (skipRequested) break;
                yield return Hold(frame.auto_hold_seconds);
                if (i < frames.Length - 1 && !skipRequested)
                {
                    phase = Phase.Transition;
                    nextPrompt.enabled = false;
                    yield return Fade(1, fadeSeconds, true);
                }
            }
            finishing = true;
            skip.interactable = false;
            nextPrompt.enabled = false;
            yield return Fade(1, fadeSeconds, false);
            content.SetActive(false);
            if (onComplete != null) yield return onComplete();
            yield return Fade(0, fadeSeconds, false);
            Destroy(gameObject);
        }

        private IEnumerator TypeLine(float charsPerSecond, int visiblePrefix)
        {
            subtitle.ForceMeshUpdate();
            int length = subtitle.textInfo.characterCount;
            phase = Phase.Typing;
            float count = visiblePrefix;
            while (count < length && !skipRequested && !advanceRequested)
            {
                yield return null;
                count += charsPerSecond * Time.unscaledDeltaTime;
                subtitle.maxVisibleCharacters = Mathf.Min(length, (int)count);
            }
            subtitle.maxVisibleCharacters = length;
            advanceRequested = false;
        }

        private IEnumerator Hold(float seconds)
        {
            phase = Phase.Holding;
            float elapsed = 0;
            while (!skipRequested && !advanceRequested && (!autoAdvance || seconds <= 0 || elapsed < seconds))
            {
                nextPrompt.enabled = (int)(elapsed / .4f) % 2 == 0;
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
        }

        private IEnumerator Fade(float target, float duration, bool canSkip)
        {
            float start = blackout.alpha;
            if (Mathf.Approximately(start, target)) yield break;
            for (float elapsed = 0; elapsed < duration;)
            {
                if (canSkip && skipRequested) yield break;
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                blackout.alpha = Mathf.SmoothStep(start, target, elapsed / duration);
            }
            blackout.alpha = target;
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
        }
    }
}
