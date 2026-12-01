using System.Collections.Generic;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.V52.P06
{
    public sealed class F06ValveInspection : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        public const string Note = "NOTE_F06_MV01_POSITION";

        public bool CanInteract(InvestigationContext context) => isActiveAndEnabled && JournalService.Instance != null;
        public string GetInteractPrompt() => "F 检查 MV-01";
        public ApproachStory GetApproachStory(InvestigationContext context) =>
            new("MV-01 混合总阀", "总阀的指示还看得清。", "F06", "MV-01");

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context)
        {
            var journal = JournalService.Instance;
            return new[] { journal.HasEntry(Note) ? "关闭标记还在原位。" : journal.Database.FindById(Note).body };
        }

        public void Interact(InvestigationContext context)
        {
            var view = FindObjectOfType<JournalUIController>();
            if (!CanInteract(context) || view == null) return;
            JournalService.Instance.UnlockInvestigatedEntries(new[] { Note });
            view.OpenChapterAtEntry("F06", Note);
        }
    }
}
