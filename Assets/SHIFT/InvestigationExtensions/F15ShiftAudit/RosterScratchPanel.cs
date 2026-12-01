using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using Shift.F06;
using TMPro;
using UnityEngine;

namespace Shift.F15Audit
{
    internal sealed partial class RosterScratchPanel
    {
        private const string DiscoveryKey = "SHIFT_P0_F01_ROSTER_DISCOVERY_V1";
        private readonly ScratchWorkbench workbench;
        private readonly RectTransform root;
        private readonly TMP_FontAsset font;
        private readonly RosterData data;
        private readonly RosterSession session;
        private readonly RosterProgram program;
        private readonly RosterProgress progress;
        private readonly F06ProgrammingProgress discoveryProgress;
        private readonly Dictionary<string, RosterCatalog.Entry> catalog;
        private readonly Action<RosterProgress> showReport;
        private readonly Action onComplete;
        private readonly Func<RosterProgram, string> validatePractice;
        private RosterRun currentRun;
        private string selectedRow, picked;
        private int moving, activeNode;
        private bool automatic;
        private Coroutine routine;

        private RosterScratchPanel(ScratchWorkbench workbench, RosterData data, RosterCatalog catalog,
            RosterSession session, Action<RosterProgress> showReport, Action onComplete = null,
            Func<RosterProgram, string> validatePractice = null)
        {
            this.workbench = workbench;
            root = workbench.Content;
            this.data = data;
            this.session = session;
            this.showReport = showReport;
            this.onComplete = onComplete;
            this.validatePractice = validatePractice;
            font = workbench.Font;
            this.catalog = catalog.blocks.ToDictionary(value => value.blockId, StringComparer.Ordinal);
            program = session.LoadProgram();
            progress = session.LoadProgress();
            discoveryProgress = F06ProgrammingProgress.Load(session.Numeric ? "SHIFT_P0_F04_ANOMALY_DISCOVERY_V1" : DiscoveryKey);
            if (session.Numeric)
            {
                discoveryProgress.collected.Remove("B06");
                discoveryProgress.pendingCycle.RemoveAll(id => id == "B06");
                foreach (string block in NumericPalette.Skip(1).Take(BasicNumericBlockCount - 1))
                    if (!discoveryProgress.collected.Contains(block)) discoveryProgress.collected.Add(block);
            }
            foreach (string block in program.nodes.Select(node => node.block).Distinct())
                if (block != "B01" && VisiblePalette.Contains(block) && !discoveryProgress.collected.Contains(block))
                    discoveryProgress.collected.Add(block);
            discoveryProgress.Save();
        }

        internal static bool HasCatalog(RosterCatalog catalog) =>
            catalog?.blocks != null && PaletteOrder.All(id => catalog.blocks.Count(entry => entry?.blockId == id) == 1);

        internal static void Open(PlayerMoveRight player, TMP_FontAsset font, RosterData data, RosterCatalog catalog,
            RosterSession session, Action<RosterProgress> showReport)
        {
            var module = ScratchWorkbench.Create("F01_RosterProgrammingCanvas", "排班编程 / F01 中控排班系统", player, font);
            new RosterScratchPanel(module, data, catalog, session, showReport).Build();
            module.Open();
        }

        internal static void OpenNumeric(PlayerMoveRight player, TMP_FontAsset font, RosterData data, RosterCatalog catalog,
            RosterSession session, Action<RosterProgress> showReport, Action completed, Func<RosterProgram, string> validatePractice)
        {
            var module = ScratchWorkbench.Create("F04_AnomalyProgrammingCanvas", "异常检测 / F04 柴油机黑匣子", player, font);
            new RosterScratchPanel(module, data, catalog, session, showReport, completed, validatePractice).Build();
            module.Open();
        }

        private void Select(string block, int source = 0)
        {
            picked = block;
            moving = source;
            RefreshConnections();
        }

        private void Place(int parent, RosterPort port, int before)
        {
            if (picked == null) return;
            int node = program.Connect(picked, parent, port, before, moving);
            if (node == 0)
            {
                SetStatus("积木不能接到这里。", F06ProgrammingStyle.Invalid);
                return;
            }
            StopRun();
            Select(null);
            session.SaveProgram(program);
            RenderProgram();
            SetStatus("已连接 " + CaptionFor(program.Find(node).block));
        }

        private void Remove(int node)
        {
            StopRun();
            program.Remove(node);
            Select(null);
            session.SaveProgram(program);
            RenderProgram();
            SetStatus("已移除积木及其内部连接。");
        }

        private void Clear()
        {
            StopRun();
            program.nodes.Clear();
            Select(null);
            session.SaveProgram(program);
            RenderProgram();
            SetStatus("程序已重置。");
        }

        private void SelectRow(string rowId)
        {
            StopRun();
            selectedRow = rowId;
            UpdateCounts();
            SetStatus(session.Numeric ? "已选择采样。「读取当前采样」会读取这条记录。" :
                "已选择工号。运行时由「获取当前选中工号」读取这一行。");
        }

        private void StopRun()
        {
            automatic = false;
            currentRun = null;
            activeNode = 0;
            RefreshConnections();
        }

        private void StartAutomatic()
        {
            if (automatic) return;
            Select(null);
            if (currentRun == null || currentRun.Finished) currentRun = session.CreateRun(program, selectedRow);
            automatic = true;
            if (routine == null) routine = workbench.StartCoroutine(AdvanceAutomatically());
        }

        private IEnumerator AdvanceAutomatically()
        {
            yield return null;
            while (root != null && root.gameObject.activeInHierarchy && automatic)
            {
                Advance();
                yield return new WaitForSecondsRealtime(.055f);
            }
            automatic = false;
            routine = null;
        }

        private void SingleStep()
        {
            automatic = false;
            Select(null);
            if (currentRun == null || currentRun.Finished) currentRun = session.CreateRun(program, selectedRow);
            Advance();
        }

        private void Advance()
        {
            bool stepping = currentRun.Advance();
            activeNode = stepping ? currentRun.Current.Node : 0;
            RefreshConnections();
            if (stepping)
            {
                if (blocks.TryGetValue(activeNode, out var block)) KeepStepVisible(block.rectTransform);
                SetStatus(currentRun.Current.Text);
                return;
            }

            automatic = false;
            if (!currentRun.Validate(out string message))
            {
                SetStatus(message, F06ProgrammingStyle.Invalid);
                return;
            }
            if (validatePractice == null)
            {
                if (RosterTraining.GradePractice(program, currentRun.UsedLoop, out message)) message = null;
            }
            else message = validatePractice(program);
            if (message != null)
            {
                SetStatus(message, F06ProgrammingStyle.Invalid);
                return;
            }

            progress.Accept(data, currentRun, session.Numeric);
            session.SaveProgress(progress);
            if (progress.complete) onComplete?.Invoke();
            UpdateCounts();
            if (!progress.complete)
                SetStatus($"本次结果已保存。已核查 {progress.checkedRows.Count}/{data.paper.Length} " +
                    (session.Numeric ? "条采样。" : "行。"), F06ProgrammingStyle.Connect);
            else
                SetStatus(CompletionText(), F06ProgrammingStyle.Connect);
        }

        private string CompletionText()
        {
            if (session.Numeric)
                return progress.complete ? "核查完成。已恢复三条历史记录，并加入时间线。" :
                    "选择一条采样，用「读取当前采样」加载；循环内可用「读取列表第 N 项」。达到或超过阈值时记录时间。";
            if (!progress.complete) return "选一条工号逐次运行，或把核查步骤接入重复积木。";
            string completed = progress.usedAutomation ? "程序已自动核对全部工号。" : "所有工号都核对完了。";
            if (progress.differences.Count > 0)
                return completed + $"发现 {progress.differences.Count} 个岗位与签发原表不符。可在核查报告对照原定安排。";
            if (progress.checkedRows.Any(row => row.result == Verdict.Unverified))
                return completed + "未核实的记录已列在报告中。";
            return completed + "两份记录一致。";
        }
    }
}
