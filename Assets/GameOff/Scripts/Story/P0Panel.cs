using System;
using Shift.F06;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.Investigation
{
    internal static class P0Panel
    {
        internal static RectTransform Rect(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            var rect = F06ProgrammingStyle.Rect(parent, name);
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        internal static TMP_Text Text(Transform parent, TMP_FontAsset font, string text,
            float x0, float y0, float x1, float y1, int size)
        {
            var label = F06ProgrammingStyle.Label(Rect(parent, "Text", x0, y0, x1, y1), font, text, size,
                F06ProgrammingStyle.Ink, TextAlignmentOptions.TopLeft);
            label.enableAutoSizing = true;
            label.fontSizeMin = GameOff.ShiftLanguage.English ? Mathf.Min(13, size) : 16;
            label.fontSizeMax = size;
            return label;
        }

        internal static Button Button(Transform parent, TMP_FontAsset font, string text,
            float x0, float y0, float x1, float y1, Action click, Color? color = null)
        {
            return F06ProgrammingStyle.Button(Rect(parent, "Button", x0, y0, x1, y1), font, text,
                color ?? new Color32(59, 82, 79, 255), click.Invoke);
        }

        internal static Button ProgramBlock(RectTransform rect, TMP_FontAsset font, string label,
            F06SocketType shape, Color fill, Color edge, bool filled, Action click = null)
        {
            var graphic = rect.gameObject.AddComponent<F06SocketOutline>();
            graphic.Shape = shape;
            graphic.color = fill;
            graphic.Edge = edge;
            graphic.raycastTarget = click != null;
            if (filled && shape == F06SocketType.Body)
            {
                var tooth = Rect(rect, "Connector", .12f, 0f, .23f, 0f);
                tooth.offsetMin = new Vector2(0f, -4f);
                tooth.offsetMax = new Vector2(0f, 1f);
                F06ProgrammingStyle.Image(tooth, edge);
            }
            var text = Text(rect, font, label, .085f, 0f, .915f, 1f, 23);
            text.alignment = TextAlignmentOptions.Center;
            if (click == null) return null;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click.Invoke);
            return button;
        }
    }
}
