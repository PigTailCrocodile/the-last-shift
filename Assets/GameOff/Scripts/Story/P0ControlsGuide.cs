using System;
using SHIFT.Journal;
using Shift.F06;
using UnityEngine;

namespace Shift.Investigation
{
    internal static class P0ControlsGuide
    {
        [Serializable]
        private sealed class Copy
        {
            public string title, subtitle, keysHeading, shiftsHeading, shifter, radiation;
            public Row[] keys, shifts;
        }

        [Serializable]
        private sealed class Row
        {
            public string label, description;
        }

        internal static RectTransform Open(JournalUIController view)
        {
            var resource = Resources.Load<TextAsset>("Story/ControlsGuide");
            var copy = resource != null ? JsonUtility.FromJson<Copy>(resource.text) : null;
            if (copy?.keys == null || copy.shifts == null)
            {
                Debug.LogWarning("[SHIFT] Missing Story/ControlsGuide configuration.");
                return null;
            }

            var page = view.OpenWorkspace("操作说明", copy.title, copy.subtitle, lockMovement: true);
            if (page == null) return null;

            var keys = Column(page, "Keyboard", .025f, .485f);
            var shifts = Column(page, "Shifter", .505f, .975f);
            P0Panel.Text(keys, view.WorkspaceFont, copy.keysHeading, .04f, .85f, .96f, .97f, 31);
            DrawRows(keys, view, copy.keys, .84f, .03f, .33f);

            P0Panel.Text(shifts, view.WorkspaceFont, copy.shiftsHeading, .04f, .85f, .96f, .97f, 31);
            P0Panel.Text(shifts, view.WorkspaceFont, copy.shifter, .04f, .68f, .96f, .84f, 23);
            DrawRows(shifts, view, copy.shifts, .665f, .025f, .14f);

            P0Panel.Text(page, view.WorkspaceFont, copy.radiation, .027f, .025f, .76f, .136f, 21);
            P0Panel.Button(page, view.WorkspaceFont, "返回现场", .79f, .022f, .975f, .133f, view.Close);
            return page;
        }

        private static RectTransform Column(RectTransform page, string name, float left, float right)
        {
            var rect = P0Panel.Rect(page, name, left, .175f, right, .98f);
            F06ProgrammingStyle.Image(rect, new Color32(29, 50, 53, 255));
            return rect;
        }

        private static void DrawRows(RectTransform column, JournalUIController view, Row[] rows,
            float top, float bottom, float keyWidth)
        {
            if (rows.Length == 0) return;
            float step = (top - bottom) / rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                float rowTop = top - i * step;
                var row = P0Panel.Rect(column, "ControlRow", .04f, rowTop - step * .90f, .96f, rowTop);
                F06ProgrammingStyle.Image(row, new Color32(21, 38, 41, 255));
                var label = P0Panel.Text(row, view.WorkspaceFont, rows[i].label, .025f, .02f, keyWidth, .98f, 24);
                label.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                label.color = new Color32(234, 205, 142, 255);
                var description = P0Panel.Text(row, view.WorkspaceFont, rows[i].description,
                    keyWidth + .018f, .02f, .975f, .98f, 22);
                description.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            }
        }
    }
}
