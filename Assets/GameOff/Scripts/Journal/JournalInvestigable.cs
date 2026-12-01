using System.Collections.Generic;
using SHIFT.Interaction;
using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 可调查对象：挂在物件根上（或独立 InvestigationTrigger 子物体上）。
    /// 本组件不自行监听按键；由 PlayerInvestigator2D 统一触发调查。
    /// 支持可选的条件/结果钩子：钩子为空时使用默认条目并直接允许调查。
    /// </summary>
    public sealed class JournalInvestigable : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        [SerializeField] private string displayName = "联动控制箱";
        [SerializeField] private string interactPromptFormat = "F 调查：{0}";

        [Tooltip("调查成功后授予的默认条目 ID；结果钩子返回非空列表时优先使用钩子。")]
        [SerializeField] private List<string> defaultEntryIds = new List<string>();

        [Tooltip("调查成功后自动打开的笔记章节。")]
        [SerializeField] private string journalChapterId = "F06";

        [SerializeField] private bool openJournalAfterInvestigation = true;

        [Header("Optional Hooks")]
        [Tooltip("可选：返回 false 时该对象不可调查。留空表示无条件允许。")]
        [SerializeField] private InvestigationConditionHook conditionHook;

        [Tooltip("可选：返回本次调查解锁的条目。留空或返回 null 时使用默认 ID。")]
        [SerializeField] private InvestigationResultHook resultHook;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public IReadOnlyList<string> DefaultEntryIds => defaultEntryIds;
        public string JournalChapterId => journalChapterId;
        public bool OpenJournalAfterInvestigation => openJournalAfterInvestigation;
        public InvestigationConditionHook ConditionHook => conditionHook;
        public InvestigationResultHook ResultHook => resultHook;

        public bool TryBindResultHook(InvestigationResultHook hook)
        {
            if (resultHook != null || hook == null || hook.gameObject != gameObject) return false;
            resultHook = hook;
            return true;
        }

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context) =>
            (resultHook as IInteractionNarration)?.GetInteractionLines(context);

        public string GetInteractPrompt()
        {
            return string.Format(interactPromptFormat, DisplayName);
        }

        public ApproachStory GetApproachStory(InvestigationContext context)
        {
            return new ApproachStory(DisplayName, $"{DisplayName}上有一处值得查看。", journalChapterId);
        }

        /// <summary>当前是否允许调查；条件钩子存在且启用时由它决定。</summary>
        public bool CanInvestigate(InvestigationContext context)
        {
            if (!isActiveAndEnabled) return false;
            if (conditionHook != null && conditionHook.isActiveAndEnabled)
                return conditionHook.CanInvestigate(context);
            return true;
        }

        /// <summary>IPlayerInteractable 实现：条件与调查逻辑复用 CanInvestigate/Investigate。</summary>
        public bool CanInteract(InvestigationContext context)
        {
            return CanInvestigate(context);
        }

        /// <summary>IPlayerInteractable 实现：自动查找服务与界面后执行调查。</summary>
        public void Interact(InvestigationContext context)
        {
            Investigate(context);
        }

        /// <summary>执行一次调查：按钩子/默认值解锁条目，并按配置打开笔记章节。</summary>
        public void Investigate(InvestigationContext context, JournalService service, JournalUIController journal)
        {
            if (!CanInvestigate(context)) return;
            if (service == null)
            {
                Debug.LogWarning("[JournalInvestigable] JournalService is missing; entries for '" + name + "' were not unlocked.", this);
                return;
            }
            var ids = ResolveEntryIds(context);
            int added = service.UnlockInvestigatedEntries(ids);
            if (openJournalAfterInvestigation && journal != null)
                journal.OpenChapterAtEntry(journalChapterId, ids.Find(service.HasEntry));
            Debug.Log("[JournalInvestigable] Investigated '" + DisplayName + "', newly unlocked: " + added);
        }

        /// <summary>便捷重载：自动查找场景中的 JournalService 与 JournalUIController。</summary>
        public void Investigate(InvestigationContext context)
        {
            var service = JournalService.Instance != null ? JournalService.Instance : FindObjectOfType<JournalService>();
            var journal = FindObjectOfType<JournalUIController>();
            Investigate(context, service, journal);
        }

        private List<string> ResolveEntryIds(InvestigationContext context)
        {
            if (resultHook != null && resultHook.isActiveAndEnabled)
            {
                var ids = resultHook.GetEntryIds(context);
                if (ids != null) return ids;
            }
            return defaultEntryIds;
        }
    }
}
