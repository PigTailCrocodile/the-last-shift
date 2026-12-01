using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 可选扩展基类：返回 false 时该对象当前不可调查。
    /// 默认允许；派生类可根据 InvestigationContext 增加条件（如挡位、设备状态）。
    /// </summary>
    public abstract class InvestigationConditionHook : MonoBehaviour
    {
        public virtual bool CanInvestigate(InvestigationContext context)
        {
            return true;
        }
    }
}
