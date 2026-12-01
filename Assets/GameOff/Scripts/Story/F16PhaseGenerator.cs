using System.Collections.Generic;
using System.Linq;
using GameOff;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class F16PhaseGenerator : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionHintAvailability
    {
        private static readonly string[] InspectionRecords =
        {
            "NOTE_F16_FACILITY_FUSE", "NOTE_F16_EMPTY_CORE_SEAT"
        };

        private static readonly string[] MaintenanceRecords =
        {
            "NOTE_F16_TEMP_EARLY", "NOTE_F16_TR_DAMAGE", "NOTE_F16_DAY_VISITS",
            "NOTE_F16_SLOWDOWN", "NOTE_F16_PROTECTION_FEEDBACK", "NOTE_F16_SECOND_EVENT"
        };

        public bool CanShowInteractionHint => isActiveAndEnabled;

        public bool CanInteract(InvestigationContext context)
        {
            if (!CanShowInteractionHint || context?.player == null) return false;
            Vector3 feet = transform.InverseTransformPoint(context.ActorPosition);
            return Mathf.Abs(feet.x) <= 1.75f && feet.y <= .1f && feet.y >= -1.55f;
        }

        public string GetInteractPrompt() => "F 调查相位主机";

        public ApproachStory GetApproachStory(InvestigationContext context) =>
            CanInteract(context)
                ? new ApproachStory("相位主机", "主机底座上的控制面板还有反应。", "F16", "F16-PG-01")
                : null;

        public void Interact(InvestigationContext context)
        {
            if (!CanInteract(context)) return;
            var view = FindObjectOfType<JournalUIController>();
            if (view == null) return;
            var journal = JournalService.Instance;
            if (journal?.Database == null) return;
            var surface = view.OpenWorkspace("F16", "相位主机", "现场检查与检修记录", lockMovement: true);
            if (surface == null) return;

            var player = context.player.GetComponent<PlayerMoveRight>();
            P0Panel.Button(surface, view.WorkspaceFont, "检查设施熔断", .06f, .57f, .94f, .75f,
                () => Read(view, journal, player, InspectionRecords));
            P0Panel.Button(surface, view.WorkspaceFont, "查看检修日志", .06f, .31f, .94f, .49f,
                () => Read(view, journal, player, MaintenanceRecords));
        }

        private static void Read(JournalUIController view, JournalService journal, PlayerMoveRight player,
            IReadOnlyList<string> ids)
        {
            var records = ids.Select(journal.Database.FindById).Where(record => record != null).ToArray();
            if (records.Length == 0) return;
            var unread = records.Where(record => !journal.HasEntry(record.entryId)).ToArray();
            if (unread.Length == 0)
            {
                view.OpenChapterAtEntry("F16", records[0].entryId);
                return;
            }
            view.PresentInteractionLines(unread.Select(record => record.body).ToArray(), player, () =>
            {
                journal.UnlockInvestigatedEntries(unread.Select(record => record.entryId));
                view.OpenChapterAtEntry("F16", records[0].entryId);
            });
        }
    }
}
