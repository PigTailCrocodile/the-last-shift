using System;
using System.Linq;
using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P01
{
    public enum ApprovalFeedback { SourceUnavailable, ReadyForFirstRead, AlreadyRecorded }

    public readonly struct PuzzleStateBridge
    {
        internal PuzzleStateBridge(bool passed, bool evidenceRead)
        {
            Passed = passed;
            EvidenceRead = evidenceRead;
        }

        public bool Passed { get; }
        public bool EvidenceRead { get; }

        internal static PuzzleStateBridge Read(ApprovalBinding binding, JournalService journal) =>
            new PuzzleStateBridge(F06ProgrammingProgress.Load("SHIFT_P0_PUZZLE_" + binding.auditPuzzleId).passed,
                journal.HasEntry(binding.auditEvidenceId));
    }

    [Serializable]
    internal sealed class ApprovalBinding
    {
        internal const string ResourcePath = "ShiftV52/P01/F01Approval";
        public string scenePath, carrierId, suspenseId, evidenceId, eventId, questId, auditPuzzleId, auditEvidenceId;

        internal bool Matches(P0Story story, TimelineDatabase timeline, JournalDatabase journal)
        {
            if (journal == null || timeline == null || timeline.entries == null || story.quests == null ||
                string.IsNullOrEmpty(carrierId) || string.IsNullOrEmpty(evidenceId) || string.IsNullOrEmpty(eventId))
                return false;

            var evidence = journal.FindById(evidenceId);
            return evidence != null && evidence.evidenceKind == JournalEvidenceKind.Observation &&
                story.Records(carrierId, "direct").Any(record => record.id == evidenceId && record.clue == suspenseId &&
                    record.eventId == eventId && !record.hideTiming && !record.requiresInvestigation) &&
                story.GetEvent(eventId) != null &&
                timeline.entries.Any(node => node != null && node.eventId == eventId && node.markupEvidence == evidenceId) &&
                story.quests.Any(quest => quest.id == questId && quest.requires != null && quest.requires.Contains(evidenceId));
        }
    }

    /// <summary>Observes the F01 carrier without becoming a second interaction target.</summary>
    [DisallowMultipleComponent]
    public sealed class F01ApprovalBridge : MonoBehaviour
    {
        private ApprovalBinding binding;
        private JournalService journal;
        private EvidenceBridge evidence;

        public string EvidenceId => binding?.evidenceId;
        public string HistoryEventId => binding?.eventId;
        public string QuestId => binding?.questId;
        public ApprovalFeedback Feedback => !isActiveAndEnabled || journal == null || evidence == null
            ? ApprovalFeedback.SourceUnavailable
            : evidence.IsRecorded ? ApprovalFeedback.AlreadyRecorded : ApprovalFeedback.ReadyForFirstRead;

        // The event means journal availability changed. A reload can also change availability.
        public event Action<bool> ApprovalAvailabilityChanged;

        public bool TryReadAuditState(out PuzzleStateBridge state)
        {
            state = default;
            if (binding == null || journal == null || P0Puzzle.Find(binding.auditPuzzleId) == null ||
                journal.Database?.FindById(binding.auditEvidenceId) == null)
                return false;
            state = PuzzleStateBridge.Read(binding, journal);
            return true;
        }

        private void Bind(ApprovalBinding source, JournalService store)
        {
            if (binding != null) return;
            binding = source;
            journal = store;
            Connect();
        }

        private void OnEnable() => Connect();

        private void Connect()
        {
            if (!isActiveAndEnabled || binding == null || journal == null || evidence != null) return;
            evidence = new EvidenceBridge(journal.HasEntry(binding.evidenceId));
            evidence.AvailabilityChanged += Forward;
            journal.EntriesChanged += ObserveJournal;
        }

        private void OnDisable()
        {
            if (journal != null) journal.EntriesChanged -= ObserveJournal;
            if (evidence == null) return;
            evidence.AvailabilityChanged -= Forward;
            evidence = null;
        }

        private void ObserveJournal() => evidence?.Observe(journal.HasEntry(binding.evidenceId));
        private void Forward(bool available) => ApprovalAvailabilityChanged?.Invoke(available);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSceneSubscription() => SceneManager.sceneLoaded -= HandleSceneLoad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoad;
            SceneManager.sceneLoaded += HandleSceneLoad;
            Install(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoad(Scene scene, LoadSceneMode mode) => Install(scene);

        private static void Install(Scene scene)
        {
            if (!scene.isLoaded) return;
            var config = Resources.Load<TextAsset>(ApprovalBinding.ResourcePath);
            if (config == null) return;
            var source = JsonUtility.FromJson<ApprovalBinding>(config.text);
            if (source == null || scene.path != source.scenePath) return;

            var store = JournalService.Instance;
            var timeline = Resources.Load<TimelineDatabase>("Story/Timeline/TimelineDatabase");
            var carriers = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<P0InvestigationCarrier>(true))
                .Where(carrier => carrier.CarrierId == source.carrierId)
                .ToArray();
            if (store == null || carriers.Length != 1 || !source.Matches(P0Story.Current, timeline, store.Database))
            {
                Debug.LogWarning("[SHIFT V5.2] F01 S15 bridge binding unavailable.");
                return;
            }

            var carrier = carriers[0];
            if (!carrier.TryGetComponent<F01ApprovalBridge>(out var adapter))
                adapter = carrier.gameObject.AddComponent<F01ApprovalBridge>();
            adapter.Bind(source, store);
        }
    }
}
