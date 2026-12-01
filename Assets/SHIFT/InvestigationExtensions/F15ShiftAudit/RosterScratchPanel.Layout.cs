using GameOff;
using System;
using System.Collections.Generic;
using System.Linq;
using Shift.F06;
using Shift.Investigation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift.F15Audit
{
    internal sealed partial class RosterScratchPanel
    {
        private static readonly Color PanelColor = new Color32(42, 60, 64, 255);
        private static readonly Color RowColor = new Color32(30, 47, 50, 255);
        private static readonly Color Edge = new Color32(87, 112, 109, 255);
        private static readonly Color Running = new Color32(231, 185, 94, 255);
        private static readonly string[] PaletteOrder =
        {
            "B01", "B06", "B07", "B10", "B09", "B15", "B16", "B11",
            "B03", "B04", "B05", "B12", "B21", "B08", "B13", "B14"
        };
        private const int BasicNumericBlockCount = 7;
        internal static readonly string[] NumericPalette =
        {
            "B01", "B07", "B10", "B09", "B15", "B16", "B11",
            "B03", "B04", "B05", "B12", "B21"
        };
        private string[] VisiblePalette => session.Numeric ? NumericPalette : PaletteOrder;

        private readonly Dictionary<int, F06SocketOutline> blocks = new();
        private readonly Dictionary<string, Image> paletteRows = new(StringComparer.Ordinal);
        private readonly List<(int owner, RosterPort port, int before, Graphic graphic)> connectors = new();
        private readonly Dictionary<string, (Button button, TMP_Text label)> selections = new(StringComparer.Ordinal);
        private ScrollRect workspace;
        private ScrollRect palette;
        private TMP_Text monitor, counts, libraryTitle, libraryHint;
        private Button report;

        private void Build()
        {
            var library = Column("RosterLibrary", "", .005f, .223f);
            var stack = Column("RosterProgram", "程序工作区", .232f, .772f);
            var status = Column("RosterStatus", "状态", .781f, .995f);
            libraryTitle = Text(library, "LibraryCount", "", .045f, .888f, .50f, .994f, 22, F06ProgrammingStyle.Ink, true);
            libraryHint = Text(library, "LibraryHint", "", .045f, .018f, .95f, .072f, 17, F06ProgrammingStyle.Muted, true);
            var discovery = P0Panel.Rect(library, "DiscoverModules", .55f, .9f, .957f, .988f);
            F06ProgrammingStyle.Button(discovery, font, "发现模块", new Color32(76, 64, 107, 255), () =>
            {
                automatic = false;
                Select(null);
                palette.StopMovement();
                workbench.OpenDiscovery();
            });
            palette = Scroll(library, "RosterPalette", .08f, .878f, 0);
            RefreshLibrary();

            workspace = Scroll(stack, "RosterWorkspace", .04f, .878f, 0);
            var well = P0Panel.Rect(status, "ExecutionState", .055f, .54f, .945f, .87f);
            F06ProgrammingStyle.Image(well, F06ProgrammingStyle.Well);
            counts = Text(well, "Counters", "", .07f, .68f, .93f, .96f, 20, F06ProgrammingStyle.Ink);
            monitor = Text(well, "Monitor", "", .07f, .07f, .93f, .67f, 19, F06ProgrammingStyle.Ink);
            Text(status, "SelectionTitle", session.Numeric ? "训练采样 · 选择一项" : "手动选择工号",
                .055f, .458f, .945f, .53f, 18, F06ProgrammingStyle.Ink);
            var rows = Scroll(status, "RosterSelections", .046f, .45f, data.paper.Length * 29 + 4).content;
            for (int i = 0; i < data.paper.Length; i++)
            {
                var row = data.paper[i];
                var target = Fixed(rows, "Select_" + row.rowId, .025f, .975f, i * 29 + 2, 27);
                var choice = F06ProgrammingStyle.Button(target, font, "", RowColor, () => SelectRow(row.rowId));
                choice.transition = Selectable.Transition.None;
                var label = choice.GetComponentInChildren<TMP_Text>();
                Fit(label, 17, true);
                selections.Add(row.rowId, (choice, label));
            }

            Text(root, "Shortcuts", "拖放或点选连接\n右键移除积木", .011f, .022f, .272f, .087f, 17, F06ProgrammingStyle.Muted);
            P0Panel.Button(root, font, "重置", .41f, .018f, .51f, .079f, Clear);
            P0Panel.Button(root, font, "单步", .519f, .018f, .609f, .079f, SingleStep);
            P0Panel.Button(root, font, "暂停", .618f, .018f, .708f, .079f, () =>
            {
                automatic = false;
                if (currentRun != null && !currentRun.Finished) SetStatus("已暂停。可单步查看或继续运行。");
            });
            report = P0Panel.Button(root, font, session.Numeric ? "恢复记录" : "核查报告", .717f, .018f, .843f, .079f, () =>
            {
                automatic = false;
                workbench.Close();
                showReport(progress);
            });
            P0Panel.Button(root, font, "运行测试", .852f, .018f, .991f, .079f, StartAutomatic, new Color32(153, 98, 67, 255));
            RenderProgram();
            SetStatus(CompletionText());
            workbench.ConfigureDiscovery(font, discoveryProgress, VisiblePalette.Select(id =>
            {
                var item = catalog[id];
                return new F06DiscoveryModule
                {
                    Id = id, Title = item.label, Description = item.description, Type = Kind(item),
                    Preview = workbench.Theme?.Block(Kind(item)), IsInvestigationModule = true
                };
            }).ToArray(), UnityEngine.Object.FindObjectOfType<GameOff.PlayerShiftState>(), RefreshLibrary);
        }

        private void RefreshLibrary()
        {
            var scroll = palette.verticalNormalizedPosition;
            foreach (Transform child in palette.content)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            paletteRows.Clear();
            int y = 4, found = 0;
            bool advancedHeader = false;
            for (int i = 0; i < VisiblePalette.Length; i++)
            {
                string id = VisiblePalette[i];
                if (id != "B01" && !discoveryProgress.collected.Contains(id)) continue;
                if (i >= (session.Numeric ? BasicNumericBlockCount : 8) && !advancedHeader)
                {
                    Caption(palette.content, "Advanced", "进阶与辅助", y);
                    y += 26;
                    advancedHeader = true;
                }
                BuildPaletteRow(palette.content, catalog[id], y);
                y += 42;
                found++;
            }
            palette.content.sizeDelta = new Vector2(0, y + 4);
            ShiftLanguage.Set(libraryTitle, $"积木库 {found}/{VisiblePalette.Length}");
            ShiftLanguage.Set(libraryHint, found < VisiblePalette.Length ? "去思维回响发现更多模块" :
                session.Numeric ? "检测积木齐全" : "排班积木齐全");
            Canvas.ForceUpdateCanvases();
            palette.verticalNormalizedPosition = scroll;
        }

        private RectTransform Column(string name, string label, float left, float right)
        {
            var pane = P0Panel.Rect(root, name, left, .117f, right, .988f);
            F06ProgrammingStyle.Image(pane, PanelColor);
            Text(pane, "Title", label, .045f, .88f, .951f, .994f, 23, F06ProgrammingStyle.Ink);
            return pane;
        }

        private static ScrollRect Scroll(RectTransform pane, string name, float bottom, float top, float height)
        {
            var viewport = P0Panel.Rect(pane, name, .037f, bottom, .963f, top);
            F06ProgrammingStyle.Image(viewport, F06ProgrammingStyle.Well, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = P0Panel.Rect(viewport, "Content", 0, 1, 1, 1);
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(0, height);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36;
            return scroll;
        }

        private void BuildPaletteRow(RectTransform parent, RosterCatalog.Entry item, int y)
        {
            var row = Fixed(parent, "Palette_" + item.blockId, .017f, .984f, y, 37);
            var button = F06ProgrammingStyle.Button(row, font, CaptionFor(item.blockId), RowColor, () =>
            {
                Select(item.blockId);
                SetStatus("选中 " + CaptionFor(item.blockId));
            });
            button.transition = Selectable.Transition.None;
            paletteRows.Add(item.blockId, (Image)button.targetGraphic);
            var badge = F06ProgrammingStyle.Image(P0Panel.Rect(row, "Plate", .042f, .16f, .24f, .84f), Color.white);
            badge.sprite = workbench.Theme?.Block(Kind(item));
            badge.preserveAspect = true;
            F06ProgrammingStyle.Image(P0Panel.Rect(row, "Category", 0, 0, .015f, 1), Accent(item));
            var label = (RectTransform)row.Find("Label");
            label.anchorMin = new Vector2(.27f, 0);
            label.anchorMax = new Vector2(.97f, 1);
            Fit(label.GetComponent<TMP_Text>(), 18, true, TextAlignmentOptions.MidlineLeft);
            WireDrag(row, item.blockId);
        }

        private void RenderProgram()
        {
            float position = workspace.verticalNormalizedPosition;
            workspace.StopMovement();
            var content = workspace.content;
            foreach (Transform child in content)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            blocks.Clear();
            connectors.Clear();
            content.sizeDelta = new Vector2(0, LaneHeight(0, RosterPort.Stack) + 18);
            RenderLane(content, 0, RosterPort.Stack, 9);
            Canvas.ForceUpdateCanvases();
            workspace.verticalNormalizedPosition = position;
            RefreshConnections();
            UpdateCounts();
        }

        private float LaneHeight(int owner, RosterPort port)
        {
            var items = program.Children(owner, port).ToArray();
            return items.Length == 0 ? 36 : items.Sum(item => NodeHeight(item) + 14) + 14;
        }

        private float InputHeight(RosterNode parent, RosterPort port) =>
            NodeHeight(program.Input(parent.id, port));

        private float NodeHeight(RosterNode node)
        {
            if (node == null) return 34;
            return node.block switch
            {
                "B01" => 58,
                "B04" => 94 + LaneHeight(node.id, RosterPort.Body),
                "B05" => 43,
                "B09" => 77,
                "B10" => 94 + InputHeight(node, RosterPort.Condition) +
                    LaneHeight(node.id, RosterPort.Then) + LaneHeight(node.id, RosterPort.Else),
                _ => 36
            };
        }

        private void RenderLane(RectTransform parent, int owner, RosterPort port, float y)
        {
            var items = program.Children(owner, port).ToArray();
            foreach (var item in items)
            {
                Snap(parent, owner, port, item.id, y, 14, null);
                y += 14;
                RenderNode(parent, item, y);
                y += NodeHeight(item);
            }
            Snap(parent, owner, port, 0, y, items.Length == 0 ? 36 : 14, items.Length == 0 ? "接入积木" : null);
        }

        private void RenderNode(RectTransform parent, RosterNode node, float y, float left = .045f, float right = .96f)
        {
            var rect = Fixed(parent, "Block_" + node.id, left, right, y, NodeHeight(node));
            var item = catalog[node.block];
            var accent = Accent(item);
            bool container = node.block == "B04" || node.block == "B10";
            if (container)
            {
                F06ProgrammingStyle.Image(rect, RowColor);
                var spine = P0Panel.Rect(rect, "Spine", 0, 0, 0, 1);
                spine.offsetMax = new Vector2(3, 0);
                F06ProgrammingStyle.Image(spine, accent);
                F06ProgrammingStyle.Image(Fixed(rect, "BottomEdge", 0, 1, NodeHeight(node) - 3, 3), accent);
            }
            bool eventCap = node.block == "B01";
            var header = Fixed(rect, $"Node_{node.id}_{node.block}", container ? .04f : 0,
                eventCap ? .45f : 1, 0, eventCap ? 52 : 34);
            var outline = header.gameObject.AddComponent<F06SocketOutline>();
            outline.Shape = Shape(item);
            outline.Edge = accent;
            outline.color = Color.Lerp(F06ProgrammingStyle.Well, accent, .43f);
            outline.raycastTarget = true;
            blocks.Add(node.id, outline);
            AddButton(header, outline, () => Select(node.block, node.id));
            header.gameObject.AddComponent<RosterSlotPointer>().OnRemove = () => Remove(node.id);
            WireDrag(header, node.block, node.id);
            var sprite = workbench.Theme?.Block(Kind(item));
            if (sprite != null && !container)
            {
                var art = F06ProgrammingStyle.Image(P0Panel.Rect(header, "BlockArt", .008f, .06f, .992f, .94f), Color.white);
                art.sprite = sprite;
            }
            Text(header, "Label", CaptionFor(node.block), .065f, 0, node.block == "B05" ? .66f : .955f, 1,
                18, F06ProgrammingStyle.Ink, true);

            switch (node.block)
            {
                case "B04":
                    Input(rect, node, RosterPort.Index, 39, .10f, .52f, "序号输入");
                    Caption(rect, "RepeatBody", "重复执行", 74);
                    RenderLane(rect, node.id, RosterPort.Body, 87);
                    break;
                case "B05":
                    Input(rect, node, RosterPort.Index, 0, .68f, .96f, "序号输入");
                    break;
                case "B09":
                    Input(rect, node, RosterPort.Left, 40, .02f, .49f, session.Numeric ? "左侧数值" : "左侧岗位");
                    Input(rect, node, RosterPort.Right, 40, .51f, .98f, session.Numeric ? "右侧数值" : "右侧岗位");
                    break;
                case "B10":
                    Input(rect, node, RosterPort.Condition, 39, .065f, .96f, "判断条件");
                    float body = 39 + InputHeight(node, RosterPort.Condition);
                    Caption(rect, "Then", "成立", body + 3);
                    RenderLane(rect, node.id, RosterPort.Then, body + 23);
                    float other = body + 23 + LaneHeight(node.id, RosterPort.Then);
                    Caption(rect, "Else", "否则", other + 2);
                    RenderLane(rect, node.id, RosterPort.Else, other + 23);
                    break;
            }
        }

        private void Input(RectTransform parent, RosterNode owner, RosterPort port, float y,
            float left, float right, string hint)
        {
            var node = program.Input(owner.id, port);
            if (node != null) RenderNode(parent, node, y, left, right);
            else Snap(parent, owner.id, port, 0, y, 34, hint, left, right);
        }

        private void Snap(RectTransform parent, int owner, RosterPort port, int before, float y, float height,
            string label, float left = .045f, float right = .96f)
        {
            var target = Fixed(parent, $"Snap_{owner}_{port}_{before}", left, right, y, height);
            Graphic graphic;
            if (label != null && (port == RosterPort.Condition || port == RosterPort.Index ||
                port == RosterPort.Left || port == RosterPort.Right))
            {
                var well = target.gameObject.AddComponent<F06SocketOutline>();
                well.Shape = port == RosterPort.Condition ? F06SocketType.Boolean : F06SocketType.Value;
                well.Edge = Edge;
                graphic = well;
            }
            else graphic = F06ProgrammingStyle.Image(target, RowColor, true);
            graphic.raycastTarget = true;
            AddButton(target, graphic, () => Place(owner, port, before));
            target.gameObject.AddComponent<InvestigationBlockSlot>().OnDropBlock = () => Place(owner, port, before);
            connectors.Add((owner, port, before, graphic));
            if (label != null && port == RosterPort.Stack && workbench.Theme?.emptySlot != null)
            {
                var art = F06ProgrammingStyle.Image(P0Panel.Rect(target, "EmptySlotArt", .02f, .08f, .98f, .92f),
                    new Color(1, 1, 1, .45f));
                art.sprite = workbench.Theme.emptySlot;
            }
            if (label != null)
                Text(target, "Hint", label, .09f, .02f, .95f, .98f, 16, F06ProgrammingStyle.Muted, true);
        }

        private static void AddButton(RectTransform rect, Graphic graphic, Action click)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click.Invoke);
        }

        private void WireDrag(RectTransform rect, string block, int source = 0)
        {
            var drag = rect.gameObject.AddComponent<InvestigationBlockDrag>();
            drag.OnSelect = () => Select(block, source);
            drag.OnRelease = () => Select(null);
            drag.CreateGhost = () =>
            {
                var item = catalog[block];
                var ghost = P0Panel.Rect(root, "RosterDrag", .5f, .5f, .5f, .5f);
                ghost.sizeDelta = new Vector2(Mathf.Clamp(rect.rect.width, 170, 315), 38);
                var graphic = ghost.gameObject.AddComponent<F06SocketOutline>();
                graphic.Shape = Shape(item);
                graphic.color = Color.Lerp(F06ProgrammingStyle.Well, Accent(item), .55f);
                graphic.Edge = Accent(item);
                graphic.raycastTarget = false;
                var sprite = workbench.Theme?.Block(Kind(item));
                if (sprite != null)
                {
                    var art = F06ProgrammingStyle.Image(P0Panel.Rect(ghost, "BlockArt", .012f, .08f, .988f, .92f), Color.white);
                    art.sprite = sprite;
                }
                Text(ghost, "Label", CaptionFor(block), .08f, .05f, .92f, .96f, 18, F06ProgrammingStyle.Ink, true);
                return ghost;
            };
        }

        private void RefreshConnections()
        {
            foreach (var item in connectors)
            {
                bool allowed = program.CanConnect(picked, item.owner, item.port, item.before, moving);
                if (item.graphic is F06SocketOutline well)
                {
                    var edge = allowed ? F06ProgrammingStyle.Connect : Edge;
                    if (well.Edge != edge)
                    {
                        well.Edge = edge;
                        well.SetVerticesDirty();
                    }
                    well.color = F06ProgrammingStyle.Well;
                }
                else item.graphic.color = allowed ? new Color32(66, 117, 101, 255) : RowColor;
            }
            foreach (var item in blocks)
            {
                var block = program.Find(item.Key);
                if (block == null) continue;
                var edge = item.Key == activeNode ? Running : item.Key == moving ? F06ProgrammingStyle.Connect : Accent(catalog[block.block]);
                if (item.Value.Edge == edge) continue;
                item.Value.Edge = edge;
                item.Value.SetVerticesDirty();
            }
            foreach (var item in paletteRows)
                item.Value.color = moving == 0 && picked == item.Key ? new Color32(57, 87, 81, 255) : RowColor;
        }

        private void UpdateCounts()
        {
            var results = progress.Results;
            ShiftLanguage.Set(counts, $"已核查  {results.Count} / {data.paper.Length}");
            report.interactable = progress.complete;
            foreach (var row in data.paper)
            {
                var choice = selections[row.rowId];
                string state = results.TryGetValue(row.rowId, out var outcome) ? outcome switch
                {
                    Verdict.Match => session.Numeric ? "正常" : "一致",
                    Verdict.Mismatch => session.Numeric ? "异常已记录" : "不一致",
                    _ => "未核实"
                } : "待核查";
                ShiftLanguage.Set(choice.label, session.Numeric ? $"{row.visibleNotes}　{state}" :
                    $"{row.writtenEmployeeId} · {row.stationSlotId}　{state}");
                choice.button.targetGraphic.color = row.rowId == selectedRow ? new Color32(57, 87, 81, 255) : RowColor;
            }
        }

        private void SetStatus(string text, Color? color = null)
        {
            ShiftLanguage.Set(monitor, text);
            monitor.color = color ?? F06ProgrammingStyle.Ink;
        }

        private void KeepStepVisible(RectTransform row)
        {
            var content = workspace.content;
            float viewHeight = workspace.viewport.rect.height;
            float scrollable = content.rect.height - viewHeight;
            if (viewHeight <= 0 || scrollable <= 0) return;
            float top = -content.InverseTransformPoint(row.TransformPoint(new Vector3(0, row.rect.yMax))).y;
            float bottom = top + row.rect.height;
            float viewTop = content.anchoredPosition.y;
            if (top < viewTop) workspace.verticalNormalizedPosition = 1 - Mathf.Clamp01((top - 5) / scrollable);
            else if (bottom > viewTop + viewHeight)
                workspace.verticalNormalizedPosition = 1 - Mathf.Clamp01((bottom + 5 - viewHeight) / scrollable);
        }

        private string CaptionFor(string block) => catalog[block].label;

        private static F06SocketType Shape(RosterCatalog.Entry item) => item.shape switch
        {
            "boolean" => F06SocketType.Boolean,
            "reporter" => F06SocketType.Value,
            _ => F06SocketType.Body
        };

        private static Color Accent(RosterCatalog.Entry item) => F06ProgrammingStyle.Category(Kind(item));

        private static F06BlockType Kind(RosterCatalog.Entry item) => item.shape switch
        {
            "hat" => F06BlockType.Event,
            "assignment" => F06BlockType.Assignment,
            "boolean" => F06BlockType.Condition,
            "reporter" => F06BlockType.Reporter,
            "c" or "c_else" => F06BlockType.Container,
            _ => F06BlockType.Action
        };

        private void Caption(RectTransform parent, string name, string label, float y)
        {
            var rect = Fixed(parent, name, .06f, .95f, y, 21);
            Fit(F06ProgrammingStyle.Label(rect, font, label, 16, F06ProgrammingStyle.Muted), 16, true);
        }

        private static RectTransform Fixed(RectTransform parent, string name, float left, float right, float y, float height)
        {
            var rect = P0Panel.Rect(parent, name, left, 1, right, 1);
            rect.offsetMin = new Vector2(0, -y - height);
            rect.offsetMax = new Vector2(0, -y);
            return rect;
        }

        private TMP_Text Text(RectTransform parent, string name, string text, float left, float bottom,
            float right, float top, int size, Color color, bool singleLine = false)
        {
            var rect = P0Panel.Rect(parent, name, left, bottom, right, top);
            var label = F06ProgrammingStyle.Label(rect, font, text, size, color);
            Fit(label, size, singleLine);
            return label;
        }

        private static void Fit(TMP_Text label, int size, bool singleLine,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            label.alignment = alignment;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = size;
            label.enableWordWrapping = !singleLine;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    internal sealed class RosterSlotPointer : MonoBehaviour, IPointerClickHandler
    {
        internal Action OnRemove;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) OnRemove?.Invoke();
        }
    }
}
