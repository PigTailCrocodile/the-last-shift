using System;
using System.Collections.Generic;
using GameOff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SHIFT.Journal
{
    internal sealed class ProtagonistSpeech : MonoBehaviour
    {
        private RectTransform panel;
        private RectTransform home;
        private TMP_Text text;
        private TMP_Text speaker;
        private RawImage portrait;
        private IReadOnlyList<string> lines;
        private int lineIndex;
        private int characterCount;
        private float revealTime;
        private Action onComplete;
        private Action onEnded;
        private IReadOnlyList<string> speakers;
        private IReadOnlyList<Sprite> portraits;
        private IReadOnlyList<Rect> portraitWindows;
        private PlayerMoveRight movement;

        public bool IsReading => lines != null;

        public void Initialize(RectTransform host, TMP_FontAsset font)
        {
            home = host;
            panel = CreateRect(host, "ProtagonistThought", new Vector2(.12f, 0), new Vector2(.88f, 0),
                Vector2.up * 38, Vector2.up * 248);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color32(24, 39, 42, 250);
            background.raycastTarget = true;
            var border = panel.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(114, 137, 130, 255);
            border.effectDistance = new Vector2(2, -2);

            var portraitFrame = CreateRect(panel, "PortraitFrame", Vector2.zero, Vector2.zero,
                new Vector2(22, 27), new Vector2(177, 182));
            var frame = portraitFrame.gameObject.AddComponent<Image>();
            frame.color = new Color32(39, 58, 60, 255);
            frame.raycastTarget = false;
            portrait = AddPortrait(portraitFrame, Vector2.one * 8, Vector2.one * -8, null);

            speaker = AddText(panel, "主角", font, 26, new Vector2(205, 155), new Vector2(-22, 196),
                TextAlignmentOptions.MidlineLeft);
            speaker.color = new Color32(173, 203, 194, 255);
            text = AddText(panel, "", font, 31, new Vector2(205, 66), new Vector2(-22, 154),
                TextAlignmentOptions.TopLeft);
            text.enableAutoSizing = true;
            text.fontSizeMin = 22;
            text.fontSizeMax = 31;
            var advance = CreateRect(panel, "AdvanceThought", Vector2.right, Vector2.right,
                new Vector2(-238, 16), new Vector2(-22, 59));
            var buttonImage = advance.gameObject.AddComponent<Image>();
            buttonImage.color = new Color32(60, 91, 86, 255);
            var button = advance.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Advance);
            AddText(advance, "继续  [空格]", font, 23, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, true);
            var dismiss = CreateRect(panel, "DismissThought", Vector2.right, Vector2.right,
                new Vector2(-443, 16), new Vector2(-250, 59));
            var dismissImage = dismiss.gameObject.AddComponent<Image>();
            dismissImage.color = new Color32(45, 62, 65, 255);
            var close = dismiss.gameObject.AddComponent<Button>();
            close.targetGraphic = dismissImage;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(EndObservation);
            AddText(dismiss, "关闭  [Esc]", font, 23, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center, true);
            panel.gameObject.SetActive(false);
        }

        public void Play(IReadOnlyList<string> messages, Sprite playerSprite, PlayerMoveRight player, Action complete,
            IReadOnlyList<string> historicalSpeakers = null, IReadOnlyList<Sprite> historicalPortraits = null,
            Action ended = null, RectTransform foreground = null, IReadOnlyList<Rect> portraitWindows = null)
        {
            if (IsReading || messages == null || messages.Count == 0) return;
            lines = messages;
            lineIndex = 0;
            movement = player;
            if (movement != null) movement.SetDialogueLocked(true);
            onComplete = complete;
            onEnded = ended;
            speakers = historicalSpeakers;
            portraits = historicalPortraits;
            this.portraitWindows = portraitWindows;
            if (foreground != null) panel.SetParent(foreground, false);
            SetPortrait(portrait, playerSprite);
            ShowCurrentLine();
        }

        private void ShowCurrentLine()
        {
            ShiftLanguage.Set(speaker, speakers != null ? speakers[lineIndex] : "主角");
            if (portraits != null) SetPortrait(portrait, portraits[lineIndex], portraitWindows?[lineIndex] ?? default);
            ShowLine(lines[lineIndex]);
        }

        internal void EndObservation() => Finish(false);

        private void ShowLine(string message)
        {
            panel.SetAsLastSibling();
            panel.gameObject.SetActive(true);
            ShiftLanguage.Set(text, message);
            text.maxVisibleCharacters = int.MaxValue;
            text.ForceMeshUpdate();
            characterCount = text.textInfo.characterCount;
            text.maxVisibleCharacters = Mathf.Min(1, characterCount);
            revealTime = 0f;
        }

        private void Update()
        {
            if (!IsReading || panel == null || !panel.gameObject.activeSelf) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Finish(false); return; }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) { Advance(); return; }
            if (text.maxVisibleCharacters < characterCount)
            {
                revealTime += Time.unscaledDeltaTime;
                text.maxVisibleCharacters = Mathf.Min(characterCount, 1 + Mathf.FloorToInt(revealTime * 32f));
            }
        }

        private void Advance()
        {
            if (!IsReading) return;
            if (text.maxVisibleCharacters < characterCount)
            {
                text.maxVisibleCharacters = characterCount;
                return;
            }
            if (++lineIndex < lines.Count) ShowCurrentLine();
            else Finish(true);
        }

        private void OnDisable() => Finish(false);

        private void Finish(bool completed)
        {
            var continuation = onComplete;
            var ended = onEnded;
            lines = null;
            onComplete = null;
            onEnded = null;
            speakers = null;
            portraits = null;
            portraitWindows = null;
            if (movement != null) movement.SetDialogueLocked(false);
            movement = null;
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                if (home != null && panel.parent != home) panel.SetParent(home, false);
            }
            ended?.Invoke();
            if (completed) continuation?.Invoke();
        }

        public static RawImage AddPortrait(RectTransform parent, Vector2 minOffset, Vector2 maxOffset, Sprite frame)
        {
            var target = CreateRect(parent, "ProtagonistPortrait", Vector2.zero, Vector2.one, minOffset, maxOffset)
                .gameObject.AddComponent<RawImage>();
            target.raycastTarget = false;
            SetPortrait(target, frame);
            return target;
        }

        private static void SetPortrait(RawImage target, Sprite frame, Rect window = default)
        {
            target.enabled = frame != null;
            if (frame == null) return;
            var r = frame.rect;
            var original = frame.texture;
            target.texture = original;
            if (window.width <= 0) window = new Rect(.28f, .55f, .50f, .40f);
            target.uvRect = new Rect((r.x + r.width * window.x) / original.width, (r.y + r.height * window.y) / original.height,
                r.width * window.width / original.width, r.height * window.height / original.height);
        }

        private static TMP_Text AddText(RectTransform parent, string value, TMP_FontAsset font, int size,
            Vector2 min, Vector2 max, TextAlignmentOptions align, bool fill = false)
        {
            var child = CreateRect(parent, "Text", Vector2.zero, fill ? Vector2.one : Vector2.right, min, max);
            var label = child.gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            ShiftLanguage.Set(label, value);
            label.font = font;
            label.fontSize = size;
            label.alignment = align;
            label.color = new Color32(225, 223, 205, 255);
            return label;
        }

        private static RectTransform CreateRect(RectTransform parent, string name, Vector2 anchorMin,
            Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var child = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            child.SetParent(parent, false);
            child.anchorMin = anchorMin;
            child.anchorMax = anchorMax;
            child.offsetMin = offsetMin;
            child.offsetMax = offsetMax;
            return child;
        }
    }
}
