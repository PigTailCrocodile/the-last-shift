using System;
using System.Collections.Generic;
using System.Linq;
using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using TMPro;
using UnityEngine;

namespace Shift.V52.P03
{
    internal sealed class ShiftAuditPanel
    {
        private static readonly Color32 ConditionFill = new(67, 95, 67, 255);
        private static readonly Color32 ConditionEdge = new(135, 180, 108, 255);
        private static readonly Color32 ActionFill = new(59, 72, 104, 255);
        private static readonly Color32 ActionEdge = new(104, 147, 191, 255);
        private readonly RectTransform root;
        private readonly TMP_FontAsset font;
        private readonly ShiftAudit audit;
        private readonly Action readRecord;
        private readonly F06ProgrammingProgress progress = F06ProgrammingProgress.Load(ShiftAudit.ProgressKey);
        private readonly ShiftAudit.Program program = new();
        private readonly Dictionary<string, string> labels;
        private RectTransform controls;
        private string selected, feedback;

        private ShiftAuditPanel(RectTransform root, TMP_FontAsset font, ShiftAudit audit, Action readRecord)
        {
            this.root = root;
            this.font = font;
            this.audit = audit;
            this.readRecord = readRecord;
            labels = new Dictionary<string, string>
            {
                [ShiftAudit.Initialize] = "令复核数 = 0",
                [ShiftAudit.Loop] = "逐行读取排班",
                [ShiftAudit.TrainingRisk] = $"培训且（≥ {audit.reviewHours} 小时或审批待核）",
                [ShiftAudit.NotTraining] = "常规换班",
                [ShiftAudit.LongDuty] = $"工时 ≥ {audit.reviewHours}",
                [ShiftAudit.ApprovalMissing] = "审批待核",
                [ShiftAudit.Count] = "标记本行，复核数 + 1",
                [ShiftAudit.Skip] = "跳过本行"
            };
            program.initialize = progress.collected.Contains(ShiftAudit.Initialize);
            program.loop = progress.collected.Contains(ShiftAudit.Loop);
            program.branches = Enumerable.Range(0, 3).Select(index =>
            {
                var saved = index < progress.program.Count ? progress.program[index] : null;
                return new ShiftAudit.Branch
                {
                    condition = saved?.moduleId,
                    action = saved?.slotModuleIds?.FirstOrDefault()
                };
            }).ToArray();
        }

        internal static void Open(JournalUIController view, ShiftAudit audit, Action readRecord)
        {
            var page = view.OpenWorkspace("F15", "排班检测 · Scratch",
                "标记临时培训换班中，接班人连续工时达到阈值或审批待核的记录。", programming: true, lockMovement: true);
            if (page != null) new ShiftAuditPanel(page, view.WorkspaceFont, audit, readRecord).Draw();
        }

        private void Draw()
        {
            if (controls != null)
            {
                controls.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(controls.gameObject);
            }
            controls = P0Panel.Rect(root, "ShiftAuditControls", 0f, 0f, 1f, 1f);
            P0Panel.Text(controls, font, "积木库", .02f, .89f, .45f, .99f, 22);
            P0Panel.Text(controls, font, "从上到下检查。每行命中首条规则后进入下一行。", .47f, .89f, .99f, .99f, 20);
            int row = 0;
            foreach (var pair in labels)
            {
                string id = pair.Key;
                float top = .87f - row++ * .076f;
                bool isCondition = ShiftAudit.IsCondition(id);
                string label = pair.Value;
                var tile = MakeBlock("Palette_" + id, label, isCondition, .015f, top - .067f, .44f, top,
                    () => { selected = id; feedback = "已拿起「" + labels[id] + "」。点击右侧对应插槽。"; Draw(); },
                    active: selected == id);
                var drag = tile.gameObject.AddComponent<InvestigationBlockDrag>();
                drag.OnSelect = () => selected = id;
                drag.OnRelease = () => { if (selected == id) selected = null; };
                drag.CreateGhost = () =>
                {
                    var ghost = P0Panel.Rect(root, "DraggingBlock", .5f, .5f, .5f, .5f);
                    ghost.sizeDelta = tile.rect.size;
                    P0Panel.ProgramBlock(ghost, font, label, isCondition ? F06SocketType.Boolean : F06SocketType.Body,
                        isCondition ? ConditionFill : ActionFill, isCondition ? ConditionEdge : ActionEdge, true);
                    return ghost;
                };
            }
            MakeSlot("Slot_Initialize", program.initialize ? labels[ShiftAudit.Initialize] : "变量初值",
                false, .47f, .765f, .99f, .87f, () => Place(ShiftAudit.Initialize));
            MakeSlot("Slot_Loop", program.loop ? labels[ShiftAudit.Loop] : "循环入口",
                false, .47f, .644f, .99f, .744f, () => Place(ShiftAudit.Loop));
            for (int index = 0; index < program.branches.Length; index++)
            {
                var branch = program.branches[index];
                float top = .623f - index * .115f;
                MakeSlot("Slot_Condition_" + index, Label(branch.condition, "条件"), true,
                    .49f, top - .10f, .728f, top, () => Place(ShiftAudit.TrainingRisk, branch));
                MakeSlot("Slot_Action_" + index, Label(branch.action, "动作"), false,
                    .745f, top - .10f, .985f, top, () => Place(ShiftAudit.Count, branch));
            }
            P0Panel.Text(controls, font, feedback ?? "可拖放积木，也可先选积木再点插槽。空手点击已放置积木可移除。",
                .015f, .15f, .985f, .27f, 20);
            P0Panel.Button(controls, font, "测试样本", .015f, .025f, .23f, .13f, () => ShowSample(0));
            P0Panel.Button(controls, font, "运行测试", .265f, .025f, .48f, .13f, Run);
            P0Panel.Button(controls, font, "清空工作区", .515f, .025f, .73f, .13f, Clear);
            var readButton = P0Panel.Button(controls, font, "记录复核标记", .765f, .025f, .985f, .13f, readRecord);
            readButton.interactable = progress.passed;
        }

        private void ShowSample(int index)
        {
            var sample = audit.trainingSamples[index];
            var overlay = P0Panel.Rect(controls, "TrainingSample", 0f, 0f, 1f, 1f);
            F06ProgrammingStyle.Image(overlay, new Color32(24, 39, 42, 255), true);
            var rows = sample.rows.Select(item => $"{item.id}　{item.employee} → {item.replacement}　{item.hours} 小时　" +
                $"{(item.training ? "培训" : "常规")}　{(item.approved ? "已批准" : "审批待核")}");
            P0Panel.Text(overlay, font, sample.title + "\n\n" + string.Join("\n", rows) +
                $"\n\n训练阈值为连续 {audit.reviewHours} 小时。此表只用于检验程序。",
                .035f, .20f, .96f, .96f, 26);
            var previous = P0Panel.Button(overlay, font, "上一组", .025f, .035f, .25f, .145f, () => Change(index - 1));
            var next = P0Panel.Button(overlay, font, "下一组", .27f, .035f, .50f, .145f, () => Change(index + 1));
            previous.interactable = index > 0;
            next.interactable = index + 1 < audit.trainingSamples.Length;
            P0Panel.Button(overlay, font, "返回编程", .73f, .035f, .98f, .145f, Close);
            void Close()
            {
                overlay.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(overlay.gameObject);
            }
            void Change(int destination)
            {
                Close();
                ShowSample(destination);
            }
        }

        private string Label(string id, string fallback) =>
            id != null && labels.TryGetValue(id, out string label) ? label : fallback;

        private void MakeSlot(string name, string label, bool condition, float x0, float y0, float x1, float y1,
            Action click)
        {
            var rect = MakeBlock(name, label, condition, x0, y0, x1, y1, click);
            rect.gameObject.AddComponent<InvestigationBlockSlot>().OnDropBlock = () =>
            {
                if (selected != null) click();
            };
        }

        private RectTransform MakeBlock(string name, string label, bool condition, float x0, float y0, float x1, float y1,
            Action click, bool active = false)
        {
            var rect = P0Panel.Rect(controls, name, x0, y0, x1, y1);
            var edge = active ? new Color32(222, 182, 98, 255) : condition ? ConditionEdge : ActionEdge;
            P0Panel.ProgramBlock(rect, font, label, condition ? F06SocketType.Boolean : F06SocketType.Body,
                condition ? ConditionFill : ActionFill, edge, true, click);
            return rect;
        }

        private void Place(string kind, ShiftAudit.Branch branch = null)
        {
            bool condition = kind == ShiftAudit.TrainingRisk;
            bool compatible = selected == null || (branch == null ? selected == kind :
                condition ? ShiftAudit.IsCondition(selected) : ShiftAudit.IsAction(selected));
            if (!compatible) feedback = "这块积木要接入相同类型的插槽。";
            else
            {
                if (branch == null)
                {
                    if (kind == ShiftAudit.Initialize) program.initialize = selected != null;
                    else program.loop = selected != null;
                }
                else if (condition) branch.condition = selected;
                else branch.action = selected;
                selected = null;
                feedback = null;
                Save();
            }
            Draw();
        }

        private void Run()
        {
            if (audit.Grade(program, out feedback))
            {
                progress.passed = true;
                Save();
            }
            Draw();
        }

        private void Clear()
        {
            program.initialize = false;
            program.loop = false;
            foreach (var branch in program.branches) branch.condition = branch.action = null;
            selected = null;
            feedback = "工作区已清空。";
            Save();
            Draw();
        }

        private void Save()
        {
            progress.collected.Clear();
            if (program.initialize) progress.collected.Add(ShiftAudit.Initialize);
            if (program.loop) progress.collected.Add(ShiftAudit.Loop);
            progress.program = program.branches.Select(branch => new F06ProgrammingProgress.DraftBlock
            {
                moduleId = branch.condition,
                slotModuleIds = new[] { branch.action }
            }).ToList();
            progress.Save(flush: true);
        }
    }
}
