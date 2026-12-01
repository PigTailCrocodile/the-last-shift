using System.Collections.Generic;
using System.Linq;
using Shift.F06;
using Shift.F15Audit;
using Shift.Investigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.V52.P09
{
    internal sealed partial class DecoderLessonPanel
    {
        private static readonly (string op, string label, F06BlockType kind)[] Blocks =
        {
            ("event", "当点击运行", F06BlockType.Event),
            ("clear", "清空输出", F06BlockType.Action),
            ("term", "累加地址", F06BlockType.Assignment),
            ("select", "按地址选中分区", F06BlockType.Action),
            ("if", "如果 · 否则", F06BlockType.Container),
            ("match", "输入地址匹配", F06BlockType.Condition),
            ("set", "选中分区 Y", F06BlockType.Action),
            ("enabled", "使能 E = 1", F06BlockType.Condition),
            ("module", "调用两个 2-4 模块", F06BlockType.Action)
        };
        private static readonly int[] Weights = { 1, 2, 4 };
        private static readonly Color SlotIdle = new Color32(45, 65, 66, 255);
        private static readonly Color SlotReady = new Color32(66, 117, 101, 255);
        private readonly List<(int parent, DecoderPort port, int before, Graphic graphic)> connectors = new();
        private DecoderBlockTree Tree => new DecoderBlockTree(Program);
        private string picked;
        private int moving;
        private bool dragging;

        private void DrawPalette()
        {
            var pane = Bay("BlockLibrary", .01f, .23f);
            Text(pane, "积木库", .055f, .88f, .95f, .984f, 22);
            int line = 0;
            foreach (var item in Blocks)
            {
                if (item.op == "module" && !advanced) continue;
                float top = .865f - .093f * line++;
                var area = P0Panel.Rect(pane, "Add_" + item.op, .04f, top - .083f, .96f, top);
                var button = F06ProgrammingStyle.Button(area, Font, "", F06ProgrammingStyle.Well, () => Pick(item.op));
                button.interactable = !busy;
                Plate(P0Panel.Rect(area, "BlockPreview", .045f, .18f, .23f, .82f), item.kind).preserveAspect = true;
                Text(area, item.label, .27f, 0, .98f, 1, 20).alignment = TextAlignmentOptions.MidlineLeft;
                WireDrag(area, item.op);
            }
        }

        private void DrawProgram(float scroll)
        {
            var pane = Bay("Program", .245f, .666f);
            Text(pane, "程序工作区", .047f, .88f, .96f, .984f, 23);
            var viewport = P0Panel.Rect(pane, "ProgramViewport", .03f, .17f, .97f, .87f);
            F06ProgrammingStyle.Image(viewport, F06ProgrammingStyle.Well, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            stack = viewport.gameObject.AddComponent<ScrollRect>();
            stack.viewport = viewport;
            stack.horizontal = false;
            stack.movementType = ScrollRect.MovementType.Clamped;
            stack.scrollSensitivity = 40;
            var content = Top(viewport, "BlockStack", 0, 1, 0, LaneHeight(0, DecoderPort.Stack) + 14);
            stack.content = content;
            DrawLane(content, 0, DecoderPort.Stack, 7);
            Text(pane, "拖动积木拼接 · 右键移除", .04f, .032f, .62f, .149f, 17)
                .alignment = TextAlignmentOptions.MidlineLeft;
            Button(pane, "Reset", "清空草稿", .68f, .02f, .96f, .151f, () =>
            {
                Program.Clear();
                Pick(null);
                Edit();
            });
            Canvas.ForceUpdateCanvases();
            stack.verticalNormalizedPosition = scroll;
            RefreshConnections();
        }

        private float LaneHeight(int parent, DecoderPort port)
        {
            var items = Tree.Children(parent, port).ToArray();
            return items.Length == 0 ? 33 : items.Sum(node => BlockHeight(node) + 16) + 18;
        }

        private float BlockHeight(DecoderBlock block) => block.op == "if"
            ? 134 + LaneHeight(block.id, DecoderPort.Then) + LaneHeight(block.id, DecoderPort.Else)
            : 47;

        private void DrawLane(RectTransform container, int parent, DecoderPort port, float y)
        {
            var items = Tree.Children(parent, port).ToArray();
            foreach (var item in items)
            {
                Snap(container, parent, port, item.id, y, 16);
                y += 16;
                DrawNode(container, item, y, .035f, .965f);
                y += BlockHeight(item);
            }
            string hint = port == DecoderPort.Stack && items.Length == 0 ? "拖入积木，搭建程序" :
                items.Length == 0 ? "拖入分支动作" : null;
            Snap(container, parent, port, 0, y, items.Length == 0 ? 33 : 18, hint);
        }

        private void DrawNode(RectTransform parent, DecoderBlock block, float y, float left, float right)
        {
            var item = Blocks.First(value => value.op == block.op);
            var row = Top(parent, "Block_" + block.id, left, right, y, BlockHeight(block));
            var header = Top(row, "Node_" + block.id + "_" + block.op, 0, block.op == "event" ? .62f : 1, 0, 45);
            var background = Plate(header, item.kind);
            background.raycastTarget = true;
            var pick = header.gameObject.AddComponent<Button>();
            pick.targetGraphic = background;
            pick.transition = Selectable.Transition.None;
            pick.navigation = new Navigation { mode = Navigation.Mode.None };
            pick.onClick.AddListener(() => Pick(block.op, block.id));
            header.gameObject.AddComponent<RosterSlotPointer>().OnRemove = () =>
            {
                if (busy) return;
                Tree.Remove(block.id);
                Pick(null);
                Edit();
            };
            WireDrag(header, block.op, block.id);

            string label = block.op == "if" ? "如果" : item.label;
            Text(header, label, .075f, .065f, .965f, .94f, 19).alignment = TextAlignmentOptions.MidlineLeft;
            DrawParameters(header, block);
            if (block.op != "if") return;

            var accent = F06ProgrammingStyle.Category(F06BlockType.Container);
            F06ProgrammingStyle.Image(Top(row, "BranchSpine", .013f, .021f, 39, BlockHeight(block) - 42), accent);
            F06ProgrammingStyle.Image(Top(row, "BranchBottom", .013f, .27f, BlockHeight(block) - 3, 3), accent);
            var condition = Tree.Children(block.id, DecoderPort.Condition).FirstOrDefault();
            if (condition != null) DrawNode(row, condition, 46, .08f, .96f);
            else Snap(row, block.id, DecoderPort.Condition, 0, 46, 40, "判断条件", .08f);

            var branches = P0Panel.Rect(row, "Branches", .07f, 0, .98f, 1);
            Caption(branches, "成立", 84);
            DrawLane(branches, block.id, DecoderPort.Then, 105);
            float elseTop = 107 + LaneHeight(block.id, DecoderPort.Then);
            Caption(branches, "否则", elseTop);
            DrawLane(branches, block.id, DecoderPort.Else, elseTop + 21);
        }

        private void DrawParameters(RectTransform header, DecoderBlock block)
        {
            int id = block.id;
            switch (block.op)
            {
                case "term":
                    BlockInput(header, $"Bit_{id}", ((char)('A' + block.pin)).ToString(), .52f, .14f, .693f, .86f, () =>
                    { block.pin = (block.pin + 1) % Width; Edit(); });
                    BlockInput(header, $"Weight_{id}", "×" + block.weight, .72f, .14f, .92f, .86f, () =>
                    { block.weight = Weights[(System.Array.IndexOf(Weights, block.weight) + 1) % Weights.Length]; Edit(); });
                    break;
                case "match":
                    for (int pin = 0; pin < Width; pin++)
                    {
                        int index = pin;
                        float x = .53f + pin * .123f;
                        string value = block.pattern[pin] < 0 ? "*" : block.pattern[pin].ToString();
                        BlockInput(header, $"Match_{id}_{index}", $"{(char)('A' + index)}{value}",
                            x, .14f, x + .115f, .86f, () => { block.pattern[index] = Cycle(block.pattern[index]); Edit(); });
                    }
                    break;
                case "set":
                    BlockInput(header, $"Line_{id}", "Y" + block.output, .63f, .14f, .92f, .86f, () =>
                    { block.output = (block.output + 1) % (1 << Width); Edit(); });
                    break;
                case "module":
                    BlockInput(header, $"Bank_{id}", block.pin == 0 ? "C=0→低组" : "C=0→高组",
                        .58f, .14f, .96f, .86f, () => { block.pin ^= 1; Edit(); });
                    break;
            }
        }

        private void WireDrag(RectTransform handle, string operation, int source = 0)
        {
            var drag = handle.gameObject.AddComponent<InvestigationBlockDrag>();
            drag.OnSelect = () => { dragging = !busy; Pick(operation, source); };
            drag.OnRelease = () => { dragging = false; Pick(null); };
            drag.CreateGhost = () =>
            {
                if (busy) return null;
                var item = Blocks.First(value => value.op == operation);
                var ghost = P0Panel.Rect(Root, "DecoderDrag", .5f, .5f, .5f, .5f);
                ghost.sizeDelta = new Vector2(265, 42);
                Plate(ghost, item.kind);
                Text(ghost, item.label, .08f, .02f, .96f, .96f, 18).alignment = TextAlignmentOptions.MidlineLeft;
                ghost.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                return ghost;
            };
        }

        private void Pick(string operation, int source = 0)
        {
            if (busy || journalView.IsReadingDialogue) return;
            picked = operation;
            moving = source;
            if (operation == "module") Cue("T07-02");
            RefreshConnections();
        }

        private void Snap(RectTransform container, int parent, DecoderPort port, int before, float y, float height,
            string hint = null, float left = .035f)
        {
            var area = Top(container, $"Snap_{parent}_{port}_{before}", left, .965f, y, height);
            Graphic graphic;
            if (port == DecoderPort.Condition)
            {
                var well = area.gameObject.AddComponent<F06SocketOutline>();
                well.Shape = F06SocketType.Boolean;
                well.Edge = SlotIdle;
                well.color = F06ProgrammingStyle.Well;
                graphic = well;
            }
            else graphic = F06ProgrammingStyle.Image(area, SlotIdle);
            graphic.raycastTarget = true;
            var place = area.gameObject.AddComponent<Button>();
            place.targetGraphic = graphic;
            place.transition = Selectable.Transition.None;
            place.navigation = new Navigation { mode = Navigation.Mode.None };
            place.onClick.AddListener(() => Connect(parent, port, before));
            area.gameObject.AddComponent<InvestigationBlockSlot>().OnDropBlock = () => Connect(parent, port, before);
            connectors.Add((parent, port, before, graphic));
            if (hint != null)
                Text(area, hint, .08f, 0, .98f, 1, 17).alignment = TextAlignmentOptions.MidlineLeft;
        }

        private void Connect(int parent, DecoderPort port, int before)
        {
            if (busy || journalView.IsReadingDialogue || picked == null) return;
            var placed = Tree.Connect(picked, parent, port, before, moving);
            if (placed == null) return;
            dragging = false;
            Pick(null);
            Edit();
        }

        private void RefreshConnections()
        {
            var tree = Tree;
            foreach (var target in connectors)
            {
                Color color = tree.CanConnect(picked, target.parent, target.port, target.before, moving)
                    ? SlotReady : SlotIdle;
                if (target.graphic is F06SocketOutline condition)
                {
                    condition.Edge = color;
                    condition.SetVerticesDirty();
                }
                else target.graphic.color = color;
            }
        }

        private void ScrollDuringDrag()
        {
            if (!dragging || stack == null || stack.content.rect.height <= stack.viewport.rect.height) return;
            var viewport = stack.viewport;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, Input.mousePosition, null, out var pointer) ||
                !viewport.rect.Contains(pointer)) return;
            const float edge = 34;
            float direction = pointer.y > viewport.rect.yMax - edge ? 1 :
                pointer.y < viewport.rect.yMin + edge ? -1 : 0;
            stack.verticalNormalizedPosition = Mathf.Clamp01(stack.verticalNormalizedPosition +
                direction * 310f * Time.unscaledDeltaTime / (stack.content.rect.height - viewport.rect.height));
        }

        private static RectTransform Top(RectTransform parent, string name, float left, float right, float y, float height)
        {
            var rect = P0Panel.Rect(parent, name, left, 1, right, 1);
            rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -y);
            rect.sizeDelta = new Vector2(0, height);
            return rect;
        }

        private void Caption(RectTransform parent, string label, float y) =>
            Text(Top(parent, label, .045f, .95f, y, 20), label, 0, 0, 1, 1, 17);

        private Image Plate(RectTransform rect, F06BlockType kind)
        {
            var sprite = workbench.Theme?.Block(kind);
            var background = F06ProgrammingStyle.Image(rect, sprite != null ? Color.white : F06ProgrammingStyle.Category(kind));
            background.sprite = sprite;
            return background;
        }

        private Button BlockInput(Transform parent, string id, string label, float x0, float y0, float x1, float y1,
            System.Action change)
        {
            var button = Button(parent, id, label, x0, y0, x1, y1, change);
            var plate = (Image)button.targetGraphic;
            plate.sprite = workbench.Theme?.Block(F06BlockType.Reporter);
            if (plate.sprite != null) plate.color = new Color32(183, 209, 199, 255);
            return button;
        }
    }
}
