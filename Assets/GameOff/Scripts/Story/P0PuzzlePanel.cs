using System;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using Shift.F06;
using SHIFT.Journal;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Shift.Investigation
{
    internal sealed class P0PuzzlePanel
    {
        internal delegate bool ScenarioJudge(P0Puzzle.Scenario scenario, IEnumerable<P0Puzzle.Branch> branches, out string actual);
        private readonly RectTransform root;
        private readonly TMP_FontAsset font;
        private readonly P0Puzzle puzzle;
        private readonly F06ProgrammingProgress progress;
        private readonly List<P0Puzzle.Branch> program;
        private readonly Action read;
        private readonly ScenarioJudge judge;
        private F06BubbleDiscovery bubbles;
        private RectTransform controls;
        private string selected;
        private string message;

        private P0PuzzlePanel(RectTransform root, TMP_FontAsset font, P0Puzzle puzzle,
            F06ProgrammingProgress progress, Action read, ScenarioJudge judge)
        {
            this.root = root;
            this.font = font;
            this.puzzle = puzzle;
            this.progress = progress;
            this.read = read;
            this.judge = judge ?? puzzle.Passes;
            program = Enumerable.Range(0, puzzle.branchSlots).Select(index =>
            {
                var saved = index < progress.program.Count ? progress.program[index] : null;
                return new P0Puzzle.Branch { condition = saved?.moduleId, action = saved?.slotModuleIds?.FirstOrDefault() };
            }).ToList();
        }

        internal static void Open(JournalUIController view, string room, P0Puzzle puzzle,
            F06ProgrammingProgress progress, Action read, ScenarioJudge judge = null)
        {
            var root = view.OpenWorkspace(room, puzzle.title, puzzle.instructions, programming: true);
            if (root == null) return;
            var panel = new P0PuzzlePanel(root, view.WorkspaceFont, puzzle, progress, read, judge);
            panel.Build();
        }

        private void Build()
        {
            var modules = puzzle.conditions.Select(block => Module(block.id, block.label, F06BlockType.Condition))
                .Concat(puzzle.actions.Select(block => Module(block.id, block.label, F06BlockType.Action))).ToArray();
            bubbles = P0Panel.Rect(root, "InvestigationBubbles", 0f, 0f, 1f, 1f).gameObject.AddComponent<F06BubbleDiscovery>();
            bubbles.Build(font, progress, modules, UnityEngine.Object.FindObjectOfType<PlayerShiftState>(),
                () => { bubbles.Close(); progress.Save(); Refresh(); }, Refresh, compact: true);
            Refresh();
        }

        private static F06DiscoveryModule Module(string id, string label, F06BlockType kind)
        {
            return new F06DiscoveryModule { Id = id, Title = label, Type = kind, IsInvestigationModule = true,
                Description = kind == F06BlockType.Condition ? "条件成立时，执行同一行的动作。" : "左侧条件成立时执行此动作。" };
        }

        private void Refresh()
        {
            if (controls != null)
            {
                controls.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(controls.gameObject);
            }
            controls = P0Panel.Rect(root, "ProgramControls", 0, 0, 1, 1);
            if (bubbles.gameObject.activeSelf) bubbles.transform.SetAsLastSibling();
            P0Panel.Text(controls, font, "条件积木", .02f, .85f, .23f, .96f, 23);
            P0Panel.Text(controls, font, "动作积木", .25f, .85f, .46f, .96f, 23);
            var start = P0Panel.Rect(controls, "ProgramStart", .48f, .865f, .8f, .97f);
            P0Panel.ProgramBlock(start, font, "开始 · 逐条读取记录", F06SocketType.Body,
                new Color32(89, 67, 34, 255), new Color32(171, 127, 53, 255), true);
            P0Panel.Button(controls, font, "测试样本", .82f, .865f, .995f, .97f, () => ShowSamples(0));
            DrawSources(puzzle.conditions.Select(block => (block.id, block.label)), .01f, .23f, true);
            DrawSources(puzzle.actions.Select(block => (block.id, block.label)), .24f, .46f, false);
            for (int index = 0; index < program.Count; index++)
            {
                float top = .85f - .113f * index;
                var branch = program[index];
                DrawSlot(branch, true, top, .48f, .73f);
                DrawSlot(branch, false, top, .745f, .995f);
            }
            string help = progress.collected.Count == 0 ? "积木库是空的。打开「思维回响」寻找积木。" :
                "把条件和动作积木接在一起。可拖拽，也可选中后点击槽位。";
            P0Panel.Text(controls, font, message ?? help, .02f, .145f, .98f, .27f, 20);
            P0Panel.Button(controls, font, "思维回响", .01f, .015f, .235f, .135f, () =>
            {
                bubbles.transform.SetAsLastSibling();
                bubbles.Open();
            });
            P0Panel.Button(controls, font, "运行测试", .26f, .015f, .49f, .135f, Run);
            P0Panel.Button(controls, font, "清空工作区", .515f, .015f, .745f, .135f, () =>
            {
                foreach (var branch in program) { branch.condition = null; branch.action = null; }
                selected = null;
                Save();
                message = "工作区已清空。";
                Refresh();
            });
            var readButton = P0Panel.Button(controls, font, "读历史日志", .77f, .015f, .995f, .135f, read);
            readButton.interactable = progress.passed;
        }

        private void ShowSamples(int index)
        {
            var layer = P0Panel.Rect(controls, "SampleReader", 0, 0, 1, 1);
            F06ProgrammingStyle.Image(layer, new Color32(24, 39, 42, 255), true);
            var sample = puzzle.cases[index];
            var fields = string.Join(" | ", puzzle.fields);
            var values = sample.rows.Select(row => $"{row.tag}  {string.Join(" | ", row.values.Select(ExplainValue))}");
            var output = sample.expected.Length == 0 ? "无事件输出" : string.Join("，", sample.expected);
            if (!string.IsNullOrEmpty(sample.expectedState)) output += " · 最终位置 " + ExplainValue(sample.expectedState);
            var target = string.IsNullOrEmpty(sample.target) ? "" : $"目标请求 {sample.target}\n";
            P0Panel.Text(layer, font, $"样本 {index + 1}/{puzzle.cases.Length}  {sample.name}\n\n{target}{fields}\n" +
                string.Join("\n", values) + "\n\n预期  " + output, .03f, .18f, .97f, .94f, 25);
            var prev = P0Panel.Button(layer, font, "上一组", .03f, .03f, .26f, .145f, () => Change(index - 1));
            var next = P0Panel.Button(layer, font, "下一组", .28f, .03f, .51f, .145f, () => Change(index + 1));
            prev.interactable = index > 0;
            next.interactable = index + 1 < puzzle.cases.Length;
            P0Panel.Button(layer, font, "返回编程", .74f, .03f, .97f, .145f, () => Close());

            void Close()
            {
                layer.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(layer.gameObject);
            }
            void Change(int destination)
            {
                Close();
                ShowSamples(destination);
            }
        }

        private static string ExplainValue(string value) => value switch
        {
            "" => "未知",
            "on" => "正常",
            "off" => "停供",
            "submit" => "远程提交",
            "approve" => "人工批准",
            "cancel" => "取消",
            "time" => "时刻",
            "rate" => "升温速度",
            "outer" => "外门通过",
            "inner_ok" => "内门通过",
            "inner_no" => "内门拒绝",
            "exit" => "退回外门",
            "call" => "求援",
            "pg" => "P-G",
            "tr" => "TR-01",
            "damage" => "物理损坏",
            "normal" => "正常",
            "warning" => "自检异常",
            "initial" => "首次异常",
            "severe" => "严重异常",
            "core" => "主机区",
            "vestibule" => "气闸夹层",
            "outside" => "外门外",
            "unknown" => "未知",
            _ => value
        };

        private void DrawSources(IEnumerable<(string id, string label)> blocks, float left, float right, bool conditions)
        {
            int row = 0;
            foreach (var block in blocks.Where(item => progress.collected.Contains(item.id)))
            {
                float top = .85f - .085f * row++;
                var color = conditions ? new Color32(67, 95, 67, 255) : new Color32(59, 72, 104, 255);
                var edge = conditions ? new Color32(135, 180, 108, 255) : new Color32(104, 147, 191, 255);
                var shape = conditions ? F06SocketType.Boolean : F06SocketType.Body;
                var tile = P0Panel.Rect(controls, "Block_" + block.id, left, top - .073f, right, top);
                P0Panel.ProgramBlock(tile, font, block.label, shape, color, edge, true, () => Select(block.id, block.label));
                var drag = tile.gameObject.AddComponent<InvestigationBlockDrag>();
                drag.OnSelect = () => Select(block.id, block.label, false);
                drag.OnRelease = () => { if (selected == block.id) selected = null; };
                drag.CreateGhost = () =>
                {
                    var ghost = P0Panel.Rect(root, "DraggingBlock", .5f, .5f, .5f, .5f);
                    ghost.sizeDelta = tile.rect.size;
                    P0Panel.ProgramBlock(ghost, font, block.label, shape, color, edge, true);
                    return ghost;
                };
            }
        }

        private void Select(string id, string label, bool redraw = true)
        {
            selected = id;
            message = "已选中 " + label + "，点工作区的同类槽位。";
            if (redraw) Refresh();
        }

        private void DrawSlot(P0Puzzle.Branch branch, bool condition, float top, float left, float right)
        {
            string label = condition
                ? puzzle.conditions.FirstOrDefault(block => block.id == branch.condition)?.label
                : puzzle.actions.FirstOrDefault(block => block.id == branch.action)?.label;
            Action place = () =>
            {
                if (selected != null && (condition ? !puzzle.conditions.Any(block => block.id == selected)
                    : !puzzle.actions.Any(block => block.id == selected)))
                    return;
                if (condition) branch.condition = selected;
                else branch.action = selected;
                selected = null;
                message = "条件和动作可继续调整。";
                Save();
                Refresh();
            };
            var slot = P0Panel.Rect(controls, condition ? "ConditionSlot" : "ActionSlot", left, top - .098f, right, top);
            var edge = condition ? new Color32(113, 153, 94, 255) : new Color32(87, 124, 173, 255);
            var fill = new Color32(34, 53, 55, 255);
            if (label != null) fill = condition ? new Color32(67, 95, 67, 255) : new Color32(59, 72, 104, 255);
            P0Panel.ProgramBlock(slot, font, label ?? (condition ? "如果 · 条件槽" : "执行 · 动作槽"),
                condition ? F06SocketType.Boolean : F06SocketType.Body, fill, edge, label != null, place);
            slot.gameObject.AddComponent<InvestigationBlockSlot>().OnDropBlock = () => { if (selected != null) place(); };
        }

        private void Save()
        {
            progress.program.Clear();
            foreach (var branch in program)
                progress.program.Add(new F06ProgrammingProgress.DraftBlock { moduleId = branch.condition,
                    slotModuleIds = new[] { branch.action } });
            progress.Save();
        }

        private void Run()
        {
            var complete = program.Where(branch => !string.IsNullOrEmpty(branch.condition) && !string.IsNullOrEmpty(branch.action)).ToArray();
            bool hasLinkedHistory = puzzle.linkedHistory?.rows != null &&
                JournalService.Instance?.HasEntry(puzzle.linkedEvidence) == true;
            var history = hasLinkedHistory ? puzzle.linkedHistory : puzzle.history;
            var failed = puzzle.cases.OrderBy(_ => UnityEngine.Random.value).Append(history)
                .FirstOrDefault(scenario => !judge(scenario, complete, out _));
            if (failed == null)
            {
                progress.passed = true;
                Save();
                message = hasLinkedHistory
                    ? $"通过 {puzzle.cases.Length} 组测试。已按夹层缓存时刻筛选主机日志。"
                    : $"通过 {puzzle.cases.Length} 组测试及历史记录回放。现在可以读取日志。";
            }
            else
            {
                judge(failed, complete, out string actual);
                message = $"{failed.name}未通过。当前输出 {actual}。检查条件、槽位和顺序。";
            }
            Refresh();
        }
    }

    internal sealed class InvestigationBlockDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Action OnSelect;
        internal Action OnRelease;
        internal Func<RectTransform> CreateGhost;
        private RectTransform ghost;

        public void OnBeginDrag(PointerEventData eventData)
        {
            OnSelect?.Invoke();
            ghost = CreateGhost?.Invoke();
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)ghost.parent, eventData.position, eventData.pressEventCamera, out var local))
                ghost.localPosition = local;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            RemoveGhost();
            OnRelease?.Invoke();
        }

        private void OnDisable() => RemoveGhost();

        private void RemoveGhost()
        {
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
        }
    }

    internal sealed class InvestigationBlockSlot : MonoBehaviour, IDropHandler
    {
        internal Action OnDropBlock;
        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag != null && eventData.pointerDrag.GetComponent<InvestigationBlockDrag>() != null)
                OnDropBlock?.Invoke();
        }
    }
}
