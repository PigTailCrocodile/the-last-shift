using GameOff;
using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 示例条件钩子（按用户要求）：玩家必须处于指定挡位才能调查。
    /// 默认要求三档；挡位来自现有 PlayerShiftState，不新建挡位系统。
    /// 留空 shiftState 时，从 InvestigationContext.player 上自动查找。
    /// </summary>
    public sealed class PlayerShiftGearConditionHook : InvestigationConditionHook
    {
        [SerializeField] private ShiftGear requiredGear = ShiftGear.Three;

        [Tooltip("留空时自动从 context.player 上查找 PlayerShiftState。")]
        [SerializeField] private PlayerShiftState shiftState;

        public ShiftGear RequiredGear => requiredGear;

        public override bool CanInvestigate(InvestigationContext context)
        {
            var state = shiftState;
            if (state == null && context != null && context.player != null)
                state = context.player.GetComponentInParent<PlayerShiftState>();
            if (state == null) return false;
            return state.CurrentGear == requiredGear;
        }
    }
}
