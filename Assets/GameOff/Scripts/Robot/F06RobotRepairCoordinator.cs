using GameOff;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.F06
{
    /// <summary>机器人任务状态机：单一枚举管理，避免多个 bool 互相打架。</summary>
    public enum RobotTaskState
    {
        Dormant = 0,
        Ready = 1,
        Walking = 2,
        Diagnosing = 3,
        Repairing = 4,
        Completed = 5,
        Failed = 6
    }

    /// <summary>一次运行的结果：编译 + 三轮评分 + 真实现场故障的单轮结果。</summary>
    public sealed class F06RunOutcome
    {
        public F06CompileResult Compile;
        public GradeReport Report;
        public OneTrialResult LiveTrial;
        public bool Passed => Compile != null && Compile.Success && Report != null && Report.allPassed &&
                              LiveTrial != null && LiveTrial.passed;
    }

    /// <summary>
    /// 唯一运行入口：编译 → 行走 → 诊断（GradeAll + RunOne）→ 维修动画 → 配电箱提交。
    /// 逻辑失败绝不提交场景维修；失败后回到可编辑界面并保留原积木。
    /// </summary>
    public sealed class F06RobotRepairCoordinator : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private F06RobotProgrammingUI ui;
        [SerializeField] private F06BlockWorkspace workspace;
        [SerializeField] private Button runButton;

        [Header("Robot")]
        [SerializeField] private Transform robotRoot;
        [SerializeField] private F06RobotFrameAnimator animator;
        [SerializeField] private F06RobotMover mover;
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private RobotInteractableF06 robotInteractable;

        [Header("Target")]
        [SerializeField] private RepairableDistributionBox repairableBox;

        [Header("Flow")]
        [SerializeField, Min(0f)] private float diagnoseDelay = 0.35f;
        [SerializeField, Min(0.5f)] private float repairTimeout = 5f;
        [SerializeField] private string liveFaultKey = "F06_LIVE_FAULT";
        private bool initialized;

        public RobotTaskState CurrentState { get; private set; } = RobotTaskState.Dormant;
        public FaultKind LiveFault { get; private set; } = FaultKind.ConnectorDetached;
        public bool IsRunning => CurrentState == RobotTaskState.Walking ||
                                 CurrentState == RobotTaskState.Diagnosing ||
                                 CurrentState == RobotTaskState.Repairing;
        public F06RunOutcome LastOutcome { get; private set; }
        internal event System.Action ProgramPassed;
        internal System.Func<bool> ProgrammingGate { get; set; }

        private void Awake()
        {
            if (ui == null) ui = GetComponent<F06RobotProgrammingUI>();
            if (workspace == null && ui != null) workspace = ui.GetComponentInChildren<F06BlockWorkspace>(true);
            if (robotRoot != null)
            {
                if (animator == null) animator = robotRoot.GetComponentInChildren<F06RobotFrameAnimator>(true);
                if (mover == null) mover = robotRoot.GetComponent<F06RobotMover>();
                if (robotInteractable == null) robotInteractable = robotRoot.GetComponent<RobotInteractableF06>();
            }
            LoadLiveFault();
            CurrentState = RobotTaskState.Ready;
        }

        private void OnEnable()
        {
            if (runButton != null) runButton.onClick.AddListener(RunProgram);
            if (initialized) EnterStandby();
        }

        private void Start()
        {
            initialized = true;
            EnterStandby();
        }

        private void EnterStandby()
        {
            CurrentState = repairableBox != null && repairableBox.IsRepaired
                ? RobotTaskState.Completed
                : RobotTaskState.Ready;
            if (robotInteractable != null) robotInteractable.SetBusy(false);
            if (animator != null) animator.PlayLoop(F06RobotAnimState.Ready);
        }

        private void OnDisable()
        {
            if (runButton != null) runButton.onClick.RemoveListener(RunProgram);
            StopAllCoroutines();
            if (IsRunning) CurrentState = RobotTaskState.Ready;
            if (robotInteractable != null) robotInteractable.SetBusy(false);
        }

        /// <summary>调试/测试入口：固定本场景的现场故障。</summary>
        public void SetLiveFault(FaultKind fault)
        {
            LiveFault = fault;
            ShiftSave.SetInt(liveFaultKey, (int)fault);
            ShiftSave.Save();
        }

        private void LoadLiveFault()
        {
            if (ShiftSave.HasKey(liveFaultKey))
                LiveFault = (FaultKind)ShiftSave.GetInt(liveFaultKey);
            else
            {
                LiveFault = (FaultKind)Random.Range(1, 4);
                ShiftSave.SetInt(liveFaultKey, (int)LiveFault);
                ShiftSave.Save();
            }
        }

        public void RunProgram()
        {
            if (ProgrammingGate?.Invoke() == false)
            {
                if (ui != null) ui.ShowNotice("请先确认总配电箱的现场故障。");
                return;
            }
            if (ui != null && ui.DiscoveryOpen) return;
            if (IsRunning)
            {
                if (ui != null) ui.ShowBusy();
                return;
            }
            if (CurrentState == RobotTaskState.Completed)
            {
                if (ui != null) ui.ShowNotice("配电箱已修复，无需重复维修");
                return;
            }
            StartCoroutine(RunRoutine());
        }

        /// <summary>同步编译 + 三轮评分 + 现场故障单轮（供测试与动画前校验复用）。</summary>
        public F06RunOutcome GradeNow()
        {
            var outcome = new F06RunOutcome();
            if (workspace == null)
            {
                outcome.Compile = new F06CompileResult
                {
                    Success = false,
                    ErrorCode = F06ErrorCatalog.BoxReference,
                    Message = "工作区未绑定"
                };
                return outcome;
            }
            outcome.Compile = F06WorkspaceCompiler.TryCompile(workspace);
            if (!outcome.Compile.Success) return outcome;
            outcome.Report = F06RepairInterpreter.GradeAll(outcome.Compile.Program);
            outcome.LiveTrial = F06RepairInterpreter.RunOne(outcome.Compile.Program, LiveFault);
            return outcome;
        }

        private IEnumerator RunRoutine()
        {
            if (ui != null) ui.ShowRunning();
            var outcome = GradeNow();
            LastOutcome = outcome;

            if (!outcome.Compile.Success)
            {
                if (ui != null) ui.ShowCompileError(outcome.Compile);
                CurrentState = RobotTaskState.Ready;
                yield break;
            }

            if (!outcome.Report.allPassed || !outcome.LiveTrial.passed)
            {
                if (ui != null)
                {
                    ui.ShowGrade(outcome.Report);
                    var failing = FirstFailing(outcome.Report) ?? outcome.LiveTrial;
                    var condition = FindConditionBlock(workspace, failing.inputFault);
                    ui.HighlightNode(FindActionBlock(condition) ?? condition);
                }
                CurrentState = RobotTaskState.Ready;
                yield break;
            }

            ProgramPassed?.Invoke();
            if (ui != null) ui.Close();
            if (robotInteractable != null) robotInteractable.SetBusy(true);
            CurrentState = RobotTaskState.Walking;

            bool moved = false;
            if (mover != null && waypoints != null && waypoints.Length > 0)
                yield return mover.MoveAlong(waypoints, ok => moved = ok);
            if (!moved)
            {
                FailRun(F06ErrorCatalog.RobotPath, "机器人无法到达配电箱检修点");
                yield break;
            }

            CurrentState = RobotTaskState.Diagnosing;
            if (animator != null) animator.PlayLoop(F06RobotAnimState.Ready);
            if (diagnoseDelay > 0f) yield return new WaitForSeconds(diagnoseDelay);

            if (animator == null || repairableBox == null)
            {
                FailRun(repairableBox == null ? F06ErrorCatalog.BoxReference : F06ErrorCatalog.RobotPath);
                yield break;
            }

            CurrentState = RobotTaskState.Repairing;
            bool repairDone = false;
            animator.PlayRepairOnce(() => repairDone = true);
            float elapsed = 0f;
            while (!repairDone && elapsed < repairTimeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!repairDone)
            {
                FailRun(F06ErrorCatalog.RobotPath, "维修动画未完成");
                yield break;
            }

            repairableBox.HandleRepairCompleted(outcome.LiveTrial.expected);
            CurrentState = RobotTaskState.Completed;
            if (ui != null)
            {
                ui.Open();
                ui.ShowGrade(outcome.Report);
                ui.ShowNotice("总配电箱已修复，维护电源可读取历史档案。水泵仍受独立供电与许可限制。");
            }
            if (robotInteractable != null) robotInteractable.SetBusy(false);
        }

        private void FailRun(string code, string detail = null)
        {
            if (ui != null)
            {
                ui.Open();
                ui.ShowError(code, detail);
            }
            CurrentState = RobotTaskState.Ready;
            if (robotInteractable != null) robotInteractable.SetBusy(false);
            if (animator != null) animator.PlayLoop(F06RobotAnimState.Ready);
        }

        public static string FailureDetail(OneTrialResult trial)
        {
            if (trial == null) return "测试失败";
            if (trial.called == null || trial.called.Count == 0)
                return "检测为【" + F06RobotProgrammingUI.FaultName(trial.inputFault) + "】，没有执行任何维修函数";
            if (trial.called.Count > 1)
                return "检测为【" + F06RobotProgrammingUI.FaultName(trial.inputFault) + "】，执行了多个维修函数";
            return "检测为【" + F06RobotProgrammingUI.FaultName(trial.inputFault) + "】，执行了【" +
                   F06RobotProgrammingUI.FunctionName(trial.called[0]) + "】，预期【" +
                   F06RobotProgrammingUI.FunctionName(trial.expected) + "】";
        }

        public static OneTrialResult FirstFailing(GradeReport report)
        {
            if (report == null || report.trials == null) return null;
            for (int i = 0; i < report.trials.Count; i++)
                if (report.trials[i] != null && !report.trials[i].passed) return report.trials[i];
            return null;
        }

        public static string ErrorCodeFor(OneTrialResult trial)
        {
            if (trial == null) return F06ErrorCatalog.WrongAction;
            if (trial.called == null || trial.called.Count == 0) return F06ErrorCatalog.MissingBranch;
            if (trial.called.Count > 1) return F06ErrorCatalog.MultipleActions;
            if (trial.called[0] != trial.expected) return F06ErrorCatalog.WrongAction;
            return F06ErrorCatalog.WrongAction;
        }

        public static F06BlockDragView FindConditionBlock(F06BlockWorkspace ws, FaultKind fault)
        {
            if (ws == null) return null;
            var roots = ws.GetRootBlocks();
            for (int i = 0; i < roots.Count; i++)
            {
                var root = roots[i];
                if (root == null || root.BlockType != F06BlockType.Container) continue;
                foreach (var socket in root.GetComponentsInChildren<F06TypedSocket>(true))
                    if (socket.SocketType == F06SocketType.Boolean && socket.Occupant != null && socket.Occupant.FaultKind == fault)
                        return socket.Occupant;
            }
            return null;
        }

        public static F06BlockDragView FindActionBlock(F06BlockDragView condition)
        {
            if (condition == null) return null;
            var conditionSocket = condition.GetComponentInParent<F06TypedSocket>();
            if (conditionSocket == null || conditionSocket.transform.parent == null) return null;
            var row = conditionSocket.transform.parent;
            foreach (var socket in row.GetComponentsInChildren<F06TypedSocket>(true))
                if (socket.SocketType == F06SocketType.Body) return socket.Occupant;
            return null;
        }
    }
}
