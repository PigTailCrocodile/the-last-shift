using System.Collections.Generic;
using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 可选扩展基类：返回本次调查解锁的条目 ID。
    /// 返回 null 时由调用方使用 JournalInvestigable 的默认 ID 列表。
    /// </summary>
    public abstract class InvestigationResultHook : MonoBehaviour
    {
        public virtual List<string> GetEntryIds(InvestigationContext context)
        {
            return null;
        }
    }
}
