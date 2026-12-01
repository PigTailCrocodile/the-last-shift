using GameOff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.F06
{
    internal static class F06ProgrammingStyle
    {
        internal static readonly Color Ink = new Color32(226, 233, 222, 255);
        internal static readonly Color Muted = new Color32(152, 174, 174, 255);
        internal static readonly Color Well = new Color32(22, 38, 43, 255);
        internal static readonly Color Connect = new Color32(133, 225, 193, 255);
        internal static readonly Color Invalid = new Color32(233, 159, 136, 255);

        internal static RectTransform Rect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        internal static Image Image(RectTransform rect, Color color, bool receivesInput = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = receivesInput;
            return image;
        }

        internal static TMP_Text Label(RectTransform rect, TMP_FontAsset font, string text,
            float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            ShiftLanguage.Set(label, text);
            label.fontSize = size;
            if (ShiftLanguage.English && size >= 14)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = Mathf.Max(9, size * .68f);
                label.fontSizeMax = size;
            }
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        internal static Button Button(RectTransform rect, TMP_FontAsset font, string text, Color color,
            UnityEngine.Events.UnityAction onClick)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Image(rect, color, true);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);
            var label = Rect(rect, "Label");
            Stretch(label, Vector2.zero, Vector2.zero);
            Label(label, font, text, 22f, Ink, TextAlignmentOptions.Center);
            return button;
        }

        internal static Color Category(F06BlockType type)
        {
            switch (type)
            {
                case F06BlockType.Event: return new Color32(218, 178, 100, 255);
                case F06BlockType.Assignment: return new Color32(186, 156, 222, 255);
                case F06BlockType.Reporter: return new Color32(124, 213, 195, 255);
                case F06BlockType.Condition: return new Color32(167, 208, 138, 255);
                case F06BlockType.Container: return new Color32(225, 161, 104, 255);
                default: return new Color32(131, 179, 230, 255);
            }
        }

        internal static void SetLabel(RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, Vector2 padding)
        {
            var rect = Rect(parent, "Label");
            Stretch(rect, padding, -padding);
            Label(rect, font, text, size, color);
        }

        internal static void StyleWorkspaceBlock(F06BlockDragView block)
        {
            foreach (var socket in block.GetComponentsInChildren<F06TypedSocket>(true))
                socket.StyleWell();

            if (block.BlockType == F06BlockType.Assignment)
            {
                var label = block.transform.Find("Label") as RectTransform;
                Place(label, 19, 0, 170, 64);
                var text = label.GetComponent<TMP_Text>();
                ShiftLanguage.Set(text, "记录故障  ←");
                text.fontSize = 21;
                text.enableWordWrapping = false;
                var well = (RectTransform)block.GetComponentInChildren<F06TypedSocket>().transform;
                Place(well, 192, 4, 334, 54);
                return;
            }

            if (block.BlockType != F06BlockType.Container) return;
            var rect = (RectTransform)block.transform;
            rect.sizeDelta = new Vector2(730, 444);
            var image = block.GetComponent<Image>();
            image.sprite = null;
            image.color = new Color32(30, 42, 43, 255);
            var title = rect.Find("Label") as RectTransform;
            var titleText = title.GetComponent<TMP_Text>();
            Place(title, 26, 8, 650, 36);
            ShiftLanguage.Set(titleText, "按故障选择维修动作");
            titleText.fontSize = 24;
            titleText.color = Ink;
            var accent = Category(F06BlockType.Container);
            Bar(rect, "TopRule", 0, 0, 730, 4, accent);
            Bar(rect, "BranchSpine", 0, 4, 7, 436, accent);
            Bar(rect, "BottomRule", 0, 440, 730, 4, accent);
            for (int i = 0; i < 3; i++)
            {
                var row = rect.Find("Branch_" + i) as RectTransform;
                int top = 48 + i * 121;
                Place(row, 24, top, 682, 116);
                Bar(rect, "BranchRule" + i, 7, top + 4, 20, 2, accent);
                if (i > 0) Bar(rect, "Divider" + i, 24, top - 4, 682, 1, new Color32(75, 82, 78, 255));
                var rowLabel = row.Find("RowLabel") as RectTransform;
                Place(rowLabel, 4, 0, 100, 46);
                var condition = row.Find("ConditionSlot") as RectTransform;
                Place(condition, 102, 0, 310, 48);
                var action = row.Find("BodySlot") as RectTransform;
                Place(action, 124, 52, 410, 59);
                Bar(rect, "ActionIndent" + i, 137, top + 43, 2, 40, accent);
                Bar(rect, "ActionLink" + i, 137, top + 81, 10, 2, accent);
            }
            var fallback = rect.Find("ElseLabel") as RectTransform;
            Place(fallback, 26, 411, 650, 24);
            fallback.GetComponent<TMP_Text>().color = Muted;
        }

        private static void Bar(RectTransform parent, string name, float x, float y, float width, float height, Color color)
        {
            var rect = Rect(parent, name);
            Place(rect, x, y, width, height);
            Image(rect, color);
            rect.SetAsFirstSibling();
        }
    }
}
