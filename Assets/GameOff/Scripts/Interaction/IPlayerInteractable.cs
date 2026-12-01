using System.Collections.Generic;
using SHIFT.Journal;

namespace SHIFT.Interaction
{
    /// <summary>
    /// 玩家 2D 交互目标的统一接口：由 PlayerInvestigator2D 选取最近目标并触发。
    /// 具体交互逻辑在实现方（笔记调查 / 机器人编程面板等）。
    /// </summary>
    public interface IPlayerInteractable
    {
        /// <summary>靠近时显示的提示，例如「F 调查：联动控制箱」。</summary>
        string GetInteractPrompt();

        /// <summary>当前是否可交互（距离之外的额外条件，如挡位、忙碌状态）。</summary>
        bool CanInteract(InvestigationContext context);

        /// <summary>执行交互。</summary>
        void Interact(InvestigationContext context);
    }

    /// <summary>
    /// 可选的交互屏蔽源：BlocksInteraction 为 true 时（如机器人编程面板已打开），
    /// PlayerInvestigator2D 不选择目标也不响应 F。
    /// </summary>
    public interface IInteractionBlocker
    {
        bool BlocksInteraction { get; }
    }

    public interface IApproachStory
    {
        ApproachStory GetApproachStory(InvestigationContext context);
    }

    /// <summary>可选。提供远距离感知资格，实际操作仍由 CanInteract 检查近身交互区。</summary>
    public interface IInteractionHintAvailability
    {
        bool CanShowInteractionHint { get; }
    }

    /// <summary>Optional dialogue for actively using an object, separate from its proximity hint.</summary>
    public interface IInteractionNarration
    {
        // Null uses the shared introduction. An empty list denotes a target with its own dialogue flow.
        IReadOnlyList<string> GetInteractionLines(InvestigationContext context);
    }
}
