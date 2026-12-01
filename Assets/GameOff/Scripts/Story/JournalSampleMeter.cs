using System.Collections.Generic;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class JournalSampleMeter : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        [SerializeField] private bool currentMeter;

        private string EntryId => currentMeter ? JournalSampleThoughts.Current : JournalSampleThoughts.Flow;
        private string DisplayName => currentMeter ? "F16 检测电流表" : "F06 检测仪表";

        public void Configure(bool measuresCurrent) => currentMeter = measuresCurrent;
        public bool CanInteract(InvestigationContext context) => isActiveAndEnabled;
        public string GetInteractPrompt() => "F 调查 " + DisplayName;

        public ApproachStory GetApproachStory(InvestigationContext context) =>
            new(DisplayName, "这块仪表还留着一段读数。", "Z-B", EntryId);

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context)
        {
            var entry = JournalService.Instance?.Database?.FindById(EntryId);
            return entry == null ? null : new[] { entry.body };
        }

        public void Interact(InvestigationContext context)
        {
            var journal = JournalService.Instance;
            var view = FindObjectOfType<JournalUIController>();
            if (journal?.Database?.FindById(EntryId) == null || view == null) return;
            journal.UnlockInvestigatedEntries(new[] { EntryId });
            view.OpenChapterAtEntry("Z-B", EntryId);
        }
    }
}
