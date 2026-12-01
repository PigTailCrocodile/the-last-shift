using System;
using System.Collections.Generic;
using System.Linq;
using Shift.F06;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.TacticalDuty
{
    internal sealed partial class TacticalDutyBoard
    {
        [Serializable] private sealed class TutorialCopy { public TutorialPage[] pages; }
        [Serializable] private sealed class TutorialPage
        {
            public string title;
            public string[] text;
        }

        private void OpenTutorial(int page)
        {
            CloseTutorialOverlay();
            State.tutorialPage = page;
            Save();
            Canvas.ForceUpdateCanvases();
            tutorial = Rect(board, "DutyTutorial", 0, 0, 1, 1);
            var highlight = page switch
            {
                0 => new[] { (RectTransform)posts[0].transform },
                1 => new[] { roster, station, console },
                2 => new[] { (RectTransform)cards[1].transform, (RectTransform)posts[1].transform, actionAnchor },
                3 => new[] { (RectTransform)readout.transform, (RectTransform)posts[4].transform },
                4 => new[] { (RectTransform)posts[2].transform, (RectTransform)posts[0].transform },
                _ => new[] { console, actionAnchor }
            };
            var holes = highlight.Select(LocalBounds).ToArray();
            var shade = tutorial.gameObject.AddComponent<DutyTutorialShade>();
            shade.color = new Color(0, 0, 0, page == 5 ? .50f : .38f);
            shade.SetHoles(holes);
            for (int i = 0; i < holes.Length; i++)
                Highlight(holes[i], i + 1);
            if (page == 2 || page == 4) Arrow(holes[0].center, holes[1].center);

            var overlay = Panel(tutorial, "TutorialCard", .20f, .026f, .80f, .268f, new Color32(19, 35, 40, 252));
            var copy = tutorialCopy.pages[page];
            Text(overlay, "TutorialTitle", $"{page + 1} / 6   {copy.title}", .047f, .72f, .958f, .955f, 26, Gold);
            string text = page == 1
                ? "左侧是待命职员，中间是五个岗位，右侧是中控数据。底部可查操作提示和日志。"
                : string.Join("\n", copy.text);
            Text(overlay, "TutorialText", text, .047f, .265f, .956f, .73f, 20, Paper, TextAlignmentOptions.TopLeft);
            Control(overlay, "TutorialBack", "上一页", .046f, .055f, .252f, .231f,
                () => OpenTutorial(page - 1)).interactable = page > 0;
            Control(overlay, "TutorialSkip", "跳过", .282f, .055f, .476f, .231f, FinishTutorial);
            Control(overlay, "TutorialNext", page == 5 ? "开始值班" : "下一页", .715f, .055f, .958f, .231f,
                page == 5 ? (Action)FinishTutorial : () => OpenTutorial(page + 1), "confirm");
        }

        private Rect LocalBounds(RectTransform element)
        {
            var corners = new Vector3[4];
            element.GetWorldCorners(corners);
            var min = board.InverseTransformPoint(corners[0]);
            var max = board.InverseTransformPoint(corners[2]);
            return UnityEngine.Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void Highlight(Rect box, int number)
        {
            float size = 3f;
            Line(new Vector2(box.xMin, box.yMin), new Vector2(box.xMax, box.yMin), size);
            Line(new Vector2(box.xMin, box.yMax), new Vector2(box.xMax, box.yMax), size);
            Line(new Vector2(box.xMin, box.yMin), new Vector2(box.xMin, box.yMax), size);
            Line(new Vector2(box.xMax, box.yMin), new Vector2(box.xMax, box.yMax), size);
            var badge = Rect(tutorial, "Callout_" + number, .5f, .5f, .5f, .5f);
            badge.anchoredPosition = new Vector2(box.xMin + 16f, box.yMax - 15f);
            badge.sizeDelta = Vector2.one * 25f;
            F06ProgrammingStyle.Image(badge, Paper);
            Text(badge, "Number", number.ToString(), 0, 0, 1, 1, 17, Background, TextAlignmentOptions.Center);
        }

        private void Arrow(Vector2 start, Vector2 end)
        {
            var direction = (end - start).normalized;
            var side = new Vector2(-direction.y, direction.x);
            start += direction * 65f;
            end -= direction * 60f;
            Line(start, end, 2f);
            Line(end, end - direction * 12f + side * 6f, 2f);
            Line(end, end - direction * 12f - side * 6f, 2f);
        }

        private void Line(Vector2 start, Vector2 end, float width)
        {
            var stroke = Rect(tutorial, "TutorialMark", .5f, .5f, .5f, .5f);
            stroke.anchoredPosition = (start + end) * .5f;
            stroke.sizeDelta = new Vector2(Vector2.Distance(start, end), width);
            var direction = end - start;
            stroke.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            F06ProgrammingStyle.Image(stroke, Gold);
        }

        private void FinishTutorial()
        {
            bool first = !State.tutorialSeen;
            State.tutorialSeen = true;
            State.tutorialPage = -1;
            CloseTutorialOverlay();
            Save();
            if (first) StartCoroutine(FirstTip("countdown", copy.firsts?.countdown));
        }

        private void CloseTutorialOverlay()
        {
            if (tutorial == null) return;
            var overlay = tutorial.gameObject;
            tutorial = null;
            overlay.SetActive(false);
            Destroy(overlay);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class DutyTutorialShade : MaskableGraphic
    {
        private Rect[] holes = Array.Empty<Rect>();
        internal void SetHoles(Rect[] value) { holes = value; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area = rectTransform.rect;
            var x = new SortedSet<float> { area.xMin, area.xMax };
            var y = new SortedSet<float> { area.yMin, area.yMax };
            foreach (var hole in holes)
            {
                x.Add(hole.xMin); x.Add(hole.xMax);
                y.Add(hole.yMin); y.Add(hole.yMax);
            }
            var columns = x.ToArray();
            var rows = y.ToArray();
            for (int i = 1; i < columns.Length; i++)
                for (int j = 1; j < rows.Length; j++)
                {
                    var cell = Rect.MinMaxRect(columns[i - 1], rows[j - 1], columns[i], rows[j]);
                    if (holes.Any(hole => hole.Contains(cell.center))) continue;
                    int index = mesh.currentVertCount;
                    mesh.AddVert(new Vector3(cell.xMin, cell.yMin), color, Vector2.zero);
                    mesh.AddVert(new Vector3(cell.xMin, cell.yMax), color, Vector2.up);
                    mesh.AddVert(new Vector3(cell.xMax, cell.yMax), color, Vector2.one);
                    mesh.AddVert(new Vector3(cell.xMax, cell.yMin), color, Vector2.right);
                    mesh.AddTriangle(index, index + 1, index + 2);
                    mesh.AddTriangle(index, index + 2, index + 3);
                }
        }
    }
}
