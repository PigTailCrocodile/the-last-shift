using System;
using System.Collections.Generic;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.F06
{
    /// <summary>机器人编程面板的抽象：UI 在阶段 03 实现后由 Inspector 赋给 RobotInteractableF06。</summary>
    public interface IRobotProgrammingPanel
    {
        bool IsOpen { get; }
        void Open();
        void Close();
    }

    /// <summary>
    /// 机器人 F 交互入口：只负责打开编程面板，不监听按键（由 PlayerInvestigator2D 统一路由）。
    /// 预留 CanInteract 扩展；当前仅在忙碌时拒绝。
    /// </summary>
    public sealed class RobotInteractableF06 : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        [Header("Display")]
        [SerializeField] private string displayName = "维修机器人";
        [SerializeField] private string interactPromptFormat = "F 启动{0}";

        [Header("Panel")]
        [Tooltip("实现 IRobotProgrammingPanel 的组件（阶段 03 的 F06RobotProgrammingUI）；未赋值时交互只给出警告。")]
        [SerializeField] private MonoBehaviour programmingPanel;

        [Tooltip("可选：交互时切换为 Ready 动画。")]
        [SerializeField] private F06RobotFrameAnimator animator;

        [Header("State")]
        [SerializeField] private bool busy;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<F06RobotFrameAnimator>();
        }

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public IRobotProgrammingPanel Panel => programmingPanel as IRobotProgrammingPanel;
        public bool IsBusy => busy;
        internal Func<bool> ProgrammingGate { get; set; }

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context) =>
            ProgrammingGate?.Invoke() == false ? new[] { "故障原因还没查清，机器人暂时无法执行维修。" } : null;

        public string GetInteractPrompt()
        {
            return string.Format(interactPromptFormat, DisplayName);
        }

        public ApproachStory GetApproachStory(InvestigationContext context) =>
            new ApproachStory(DisplayName, "角落里的维修机器人还在待机。", "F06");

        public bool CanInteract(InvestigationContext context)
        {
            return enabled && gameObject.activeInHierarchy && !busy;
        }

        public void Interact(InvestigationContext context)
        {
            if (ProgrammingGate?.Invoke() == false) return;
            var panel = Panel;
            if (panel == null)
            {
                Debug.LogWarning("[RobotInteractableF06] Programming panel is not assigned; cannot open the robot UI yet.", this);
                return;
            }
            if (panel.IsOpen) return;
            if (animator != null) animator.PlayLoop(F06RobotAnimState.Ready);
            panel.Open();
        }

        /// <summary>由协调器在维修流程期间设置，避免重复开启面板。</summary>
        public void SetBusy(bool value)
        {
            busy = value;
        }
    }
}
