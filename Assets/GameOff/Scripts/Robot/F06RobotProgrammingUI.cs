using System.Collections.Generic;
using SHIFT.Interaction;
using GameOff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.F06
{
    /// <summary>
    /// 机器人编程面板：打开/关闭、重置、运行反馈（阶段 04：结构编译 + 三轮 GradeAll 结果）。
    /// 运行入口统一由 F06RobotRepairCoordinator 绑定，本脚本不自行监听 Run 按钮。
    /// 面板打开时作为 IInteractionBlocker 屏蔽场景 F 交互。
    /// </summary>
    public sealed class F06RobotProgrammingUI : MonoBehaviour, IRobotProgrammingPanel, IInteractionBlocker
    {
        [Header("Root")]
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private F06BlockWorkspace workspace;

        [Header("Buttons")]
        [SerializeField] private Button resetButton;
        [SerializeField] private Button closeButton;

        [Header("Status")]
        [SerializeField] private TMP_Text stateText;
        [SerializeField] private TMP_Text tempText;
        [SerializeField] private TMP_Text trialText;
        [SerializeField] private TMP_Text errorText;
        [SerializeField] private TMP_Text programText;
        [SerializeField] private Image faultPreview;
        [SerializeField] private Sprite connectorPreview;
        [SerializeField] private Sprite cablePreview;
        [SerializeField] private Sprite terminalPreview;

        [Header("Highlight")]
        [SerializeField] private Color highlightColor = new Color(0.85f, 0.28f, 0.24f, 1f);

        private readonly List<Graphic> highlighted = new List<Graphic>();
        private readonly List<Color> restoreColors = new List<Color>();
        private readonly List<F06DiscoveryModule> modules = new List<F06DiscoveryModule>();
        private F06ProgrammingProgress progress;
        private ScratchWorkbench workbench;
        private F06RobotRepairCoordinator coordinator;
        private Button discoveryButton;
        private TMP_Text libraryTitle;
        private TMP_Text libraryHint;
        private ScrollRect paletteScroll;
        private readonly List<GameObject> referenceRows = new List<GameObject>();

        public bool IsOpen => workbench?.IsOpen == true;
        public bool BlocksInteraction => IsOpen;
        internal bool DiscoveryOpen => workbench?.DiscoveryOpen == true;

        private void Awake()
        {
            if (resetButton != null) resetButton.onClick.AddListener(ResetProgram);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (rootGroup != null)
                workbench = ScratchWorkbench.Attach(rootGroup, FindObjectOfType<PlayerMoveRight>(), () => progress?.Save(true));
            ResetStatus();
            BuildDiscoveryEntry();
        }

        public void Open()
        {
            workbench?.Open();
            ResetStatus();
        }

        public void Close() => workbench?.Close();

        public void ResetProgram()
        {
            if (DiscoveryOpen) return;
            if (workspace != null) workspace.Clear();
            ClearHighlight();
            ResetStatus();
            SaveDraft();
        }

        private void BuildDiscoveryEntry()
        {
            if (rootGroup == null || workspace == null) return;
            var root = (RectTransform)rootGroup.transform;
            var viewport = root.Find("PaletteViewport") as RectTransform;
            var palette = viewport != null ? viewport.Find("PaletteContent") as RectTransform : null;
            if (palette == null) return;
            var sources = palette.GetComponentsInChildren<F06BlockDragView>(true);
            if (sources.Length == 0) return;
            coordinator = GetComponent<F06RobotRepairCoordinator>();
            progress = F06ProgrammingProgress.Load();
            paletteScroll = viewport.GetComponent<ScrollRect>();
            libraryTitle = root.Find("PaletteTitle")?.GetComponent<TMP_Text>();
            var font = libraryTitle != null ? libraryTitle.font : stateText.font;

            var layout = palette.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 7;
            foreach (var source in sources)
            {
                if (!source.IsPaletteSource) continue;
                var slot = (RectTransform)source.transform.parent;
                string title = source.BlockType == F06BlockType.Container ? "三分支维修判断" :
                    source.BlockType == F06BlockType.Assignment ? "记录检测结果" :
                    ShiftLanguage.Original(source.transform.Find("Label").GetComponent<TMP_Text>()).TrimEnd('(', ')');
                var sprite = source.GetComponent<Image>().sprite;
                var row = BuildPaletteRow(slot, font, title, source.BlockType, sprite);
                var hit = row.gameObject.AddComponent<F06BlockDragView>();
                hit.SetPaletteTemplate(source);
                source.gameObject.SetActive(false);
                slot.sizeDelta = new Vector2(342, 46);
                if (slot.TryGetComponent<LayoutElement>(out var size)) size.preferredHeight = 46;
                modules.Add(new F06DiscoveryModule
                {
                    Id = F06DiscoveryModule.IdFor(source), Title = title, Description = F06DiscoveryModule.Describe(source),
                    Type = source.BlockType, Preview = sprite, Palette = hit
                });
            }

            AddReference(palette, font, "reference.pump", "请求启动水泵", "给有独立供电的水泵发送启动指令。此配电箱的断线维修用不上它。");
            AddReference(palette, font, "reference.alarm", "广播故障告警", "把设备告警发给监听终端。它可以报告故障，无法接好线路。");

            var buttonRect = F06ProgrammingStyle.Rect(root, "DiscoverModules");
            F06ProgrammingStyle.Place(buttonRect, 300, 182, 162, 40);
            discoveryButton = F06ProgrammingStyle.Button(buttonRect, font, "发现模块", new Color32(76, 64, 107, 255), OpenDiscovery);
            var helper = F06ProgrammingStyle.Rect(root, "LibraryHint");
            F06ProgrammingStyle.Place(helper, 124, 852, 332, 35);
            libraryHint = F06ProgrammingStyle.Label(helper, font, "", 18, F06ProgrammingStyle.Muted);
            var countTitle = root.Find("PaletteTitle") as RectTransform;
            if (countTitle != null) countTitle.sizeDelta = new Vector2(180, 32);
            viewport.sizeDelta = new Vector2(viewport.sizeDelta.x, 617);
            var baseHelp = root.Find("HelpText")?.GetComponent<TMP_Text>();
            if (baseHelp != null) ShiftLanguage.Set(baseHelp, "拖动积木连接程序  ·  可用插槽亮起  ·  右键移除已放置积木");
            if (trialText != null)
                F06ProgrammingStyle.Place(trialText.rectTransform, 1459, 500, 339, 87);
            if (errorText != null)
                F06ProgrammingStyle.Place(errorText.rectTransform, 1459, 592, 339, 120);
            var rootLayout = workspace.RootSocket.GetComponent<VerticalLayoutGroup>();
            if (rootLayout != null)
            {
                rootLayout.padding = new RectOffset(26, 8, 20, 8);
                rootLayout.spacing = 1;
            }

            workbench.ConfigureDiscovery(font, progress, modules, FindObjectOfType<PlayerShiftState>(), RefreshLibrary);
            RefreshLibrary();
            foreach (var draft in progress.program)
                F06ProgrammingProgress.Restore(draft, workspace.RootSocket, modules);
            if (paletteScroll != null)
            {
                paletteScroll.verticalNormalizedPosition = Mathf.Clamp01(progress.paletteScroll);
                paletteScroll.onValueChanged.AddListener(_ => progress.paletteScroll = paletteScroll.verticalNormalizedPosition);
            }
        }

        private static RectTransform BuildPaletteRow(RectTransform slot, TMP_FontAsset font, string title,
            F06BlockType type, Sprite sprite)
        {
            var row = F06ProgrammingStyle.Rect(slot, "Module");
            F06ProgrammingStyle.Stretch(row, Vector2.zero, Vector2.zero);
            F06ProgrammingStyle.Image(row, new Color32(30, 47, 50, 255), true);
            Color accent = F06ProgrammingStyle.Category(type);
            var badge = F06ProgrammingStyle.Rect(row, "ModuleShape");
            F06ProgrammingStyle.Place(badge, 8, 9, 53, 28);
            var icon = F06ProgrammingStyle.Image(badge, sprite != null ? Color.white : accent);
            icon.sprite = sprite;
            icon.preserveAspect = true;
            var text = F06ProgrammingStyle.Rect(row, "ModuleTitle");
            F06ProgrammingStyle.Stretch(text, new Vector2(73, 0), new Vector2(-8, 0));
            F06ProgrammingStyle.Label(text, font, title, 22, F06ProgrammingStyle.Ink);
            return row;
        }

        private void AddReference(RectTransform palette, TMP_FontAsset font, string id, string title, string copy)
        {
            var slot = F06ProgrammingStyle.Rect(palette, "Reference");
            slot.sizeDelta = new Vector2(342, 46);
            var shape = modules.Find(module => module.Type == F06BlockType.Action)?.Preview;
            var row = BuildPaletteRow(slot, font, title + "  ·  参考", F06BlockType.Action, shape);
            row.GetComponent<Image>().raycastTarget = false;
            modules.Add(new F06DiscoveryModule
            {
                Id = id, Title = title, Description = copy, Type = F06BlockType.Action, Preview = shape
            });
            referenceRows.Add(slot.gameObject);
        }

        internal void RefreshLibrary()
        {
            int found = 0, total = 0, referenceIndex = 0;
            foreach (var module in modules)
            {
                bool unlocked = progress.collected.Contains(module.Id) || module.Type == F06BlockType.Event;
                if (module.Required)
                {
                    module.Palette.transform.parent.gameObject.SetActive(unlocked);
                    total++;
                    if (unlocked) found++;
                }
                else referenceRows[referenceIndex++].SetActive(unlocked);
            }
            if (libraryTitle != null) ShiftLanguage.Set(libraryTitle, $"积木库 {found}/{total}");
            ShiftLanguage.Set(libraryHint, found < total ? "去思维回响发现更多模块" : "维修积木齐全，可以运行程序");
        }

        internal void OpenDiscovery()
        {
            if (!IsOpen || DiscoveryOpen || (coordinator != null && coordinator.IsRunning)) return;
            SaveDraft();
            if (paletteScroll != null) paletteScroll.StopMovement();
            workbench.OpenDiscovery();
        }

        internal void CloseDiscovery()
        {
            if (!DiscoveryOpen) return;
            workbench.CloseDiscovery();
            progress.Save(true);
        }

        internal void SaveDraft()
        {
            if (progress == null) return;
            progress.program.Clear();
            foreach (var block in workspace.GetRootBlocks())
                progress.program.Add(F06ProgrammingProgress.Capture(block));
            progress.Save();
        }
        public void ShowRunning()
        {
            if (stateText != null) ShiftLanguage.Set(stateText, "运行中…");
            if (errorText != null) ShiftLanguage.Set(errorText, string.Empty);
            ClearHighlight();
        }

        public void ShowBusy()
        {
            if (errorText != null) ShiftLanguage.Set(errorText, F06ErrorCatalog.Message(F06ErrorCatalog.Busy) + "  [" + F06ErrorCatalog.Busy + "]");
        }

        /// <summary>显示一行执行提示（例如修复完成说明）。</summary>
        public void ShowNotice(string text)
        {
            if (stateText != null) ShiftLanguage.Set(stateText, text);
        }

        /// <summary>执行期错误（机器人路径、配电箱引用、动画中断等）。</summary>
        public void ShowError(string code, string detail = null)
        {
            if (stateText != null) ShiftLanguage.Set(stateText, "执行错误");
            if (errorText != null)
                ShiftLanguage.Set(errorText, (string.IsNullOrEmpty(detail) ? string.Empty : detail + "  ") + F06ErrorCatalog.Message(code) + "  [" + code + "]");
        }

        public void ShowCompileError(F06CompileResult result)
        {
            if (result == null) return;
            if (stateText != null) ShiftLanguage.Set(stateText, "结构错误");
            if (errorText != null) ShiftLanguage.Set(errorText, result.Message + "  [" + result.ErrorCode + "]");
            if (programText != null) ShiftLanguage.Set(programText, string.Empty);
            ClearHighlight();
            HighlightNode(result.Node);
        }

        public void ShowTrial(int index, OneTrialResult trial)
        {
            if (trial == null) return;
            if (stateText != null) ShiftLanguage.Set(stateText, "诊断中…（第 " + (index + 1) + " 轮）");
            if (tempText != null) ShiftLanguage.Set(tempText, "故障类型 ← " + FaultName(trial.inputFault));
            if (trialText != null) ShiftLanguage.Set(trialText, TrialLine(index, trial));
            if (faultPreview != null)
            {
                switch (trial.inputFault)
                {
                    case FaultKind.ConnectorDetached: faultPreview.sprite = connectorPreview; break;
                    case FaultKind.CableSevered: faultPreview.sprite = cablePreview; break;
                    case FaultKind.TerminalBridgeBroken: faultPreview.sprite = terminalPreview; break;
                }
            }
        }

        public void ShowGrade(GradeReport report)
        {
            if (report == null) return;
            var lines = new List<string>();
            for (int i = 0; i < report.trials.Count; i++) lines.Add(TrialLine(i, report.trials[i]));
            if (trialText != null) ShiftLanguage.Set(trialText, string.Join("\n", lines));

            var failing = F06RobotRepairCoordinator.FirstFailing(report);
            if (report.allPassed)
            {
                if (stateText != null) ShiftLanguage.Set(stateText, "三轮测试通过");
                if (errorText != null) ShiftLanguage.Set(errorText, string.Empty);
                if (tempText != null) ShiftLanguage.Set(tempText, "故障类型 = 三轮全部匹配");
            }
            else if (failing != null)
            {
                string code = F06RobotRepairCoordinator.ErrorCodeFor(failing);
                if (stateText != null) ShiftLanguage.Set(stateText, "语义错误");
                if (errorText != null) ShiftLanguage.Set(errorText, FailureDetail(failing) + "  [" + code + "]");
                if (tempText != null) ShiftLanguage.Set(tempText, "故障类型 ← " + FaultName(failing.inputFault));
            }
        }

        public void HighlightNode(Component node)
        {
            if (node == null) return;
            Graphic graphic = node.GetComponentInChildren<F06SocketOutline>();
            if (!(node is F06TypedSocket) || graphic == null) graphic = node.GetComponent<Image>();
            if (graphic == null) return;
            highlighted.Add(graphic);
            restoreColors.Add(graphic.color);
            float alpha = graphic.color.a;
            var adjusted = Color.Lerp(graphic.color, highlightColor, 0.55f);
            adjusted.a = alpha;
            graphic.color = adjusted;
        }

        public void ClearHighlight()
        {
            for (int i = 0; i < highlighted.Count; i++)
                if (highlighted[i] != null) highlighted[i].color = restoreColors[i];
            highlighted.Clear();
            restoreColors.Clear();
        }

        private void ResetStatus()
        {
            if (errorText != null) ShiftLanguage.Set(errorText, string.Empty);
            if (stateText != null) ShiftLanguage.Set(stateText, "等待运行");
            if (tempText != null) ShiftLanguage.Set(tempText, "故障类型 = —");
            if (trialText != null) ShiftLanguage.Set(trialText, "测试 0 / 3");
            if (programText != null) ShiftLanguage.Set(programText, string.Empty);
            if (faultPreview != null && connectorPreview != null) faultPreview.sprite = connectorPreview;
        }

        public static string FaultName(FaultKind fault)
        {
            switch (fault)
            {
                case FaultKind.ConnectorDetached: return "接头脱落";
                case FaultKind.CableSevered: return "线束中段断裂";
                case FaultKind.TerminalBridgeBroken: return "连接桥损坏";
                default: return "未知故障";
            }
        }

        public static string FunctionName(RepairFunction function)
        {
            switch (function)
            {
                case RepairFunction.ReconnectConnector: return "重新连接插头";
                case RepairFunction.ReplaceCableHarness: return "更换完整线束";
                case RepairFunction.ReplaceTerminalModule: return "更换接线模块";
                default: return function.ToString();
            }
        }

        private static string TrialLine(int index, OneTrialResult trial)
        {
            if (trial == null) return "第 " + (index + 1) + " 轮：—";
            string called = trial.called != null && trial.called.Count > 0
                ? string.Join("、", trial.called.ConvertAll(FunctionName))
                : "未执行维修";
            return "第 " + (index + 1) + " 轮：" + FaultName(trial.inputFault) + " → " + called + (trial.passed ? "  ✓" : "  ✘");
        }

        private static string FailureDetail(OneTrialResult trial)
        {
            if (trial == null) return "测试失败";
            if (trial.called == null || trial.called.Count == 0)
                return "检测为【" + FaultName(trial.inputFault) + "】，没有执行任何维修函数";
            if (trial.called.Count > 1)
                return "检测为【" + FaultName(trial.inputFault) + "】，执行了多个维修函数";
            return "检测为【" + FaultName(trial.inputFault) + "】，执行了【" + FunctionName(trial.called[0]) +
                   "】，预期【" + FunctionName(trial.expected) + "】";
        }
    }
}
