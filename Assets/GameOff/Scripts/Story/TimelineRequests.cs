using System;
using UnityEngine;

namespace Shift.Investigation
{
    public readonly struct TimelineTextActionRequest
    {
        public string EventId { get; }
        public string EvidenceId { get; }
        public string TermId { get; }

        internal TimelineTextActionRequest(string eventId, string evidenceId, string termId)
        {
            EventId = eventId;
            EvidenceId = evidenceId;
            TermId = termId;
        }
    }

    public readonly struct TimelineRewindRequest
    {
        public string EventId { get; }
        public string Timestamp { get; }
        public int ElapsedSeconds { get; }
        public string RewindTargetId { get; }

        internal TimelineRewindRequest(string eventId, string timestamp, int elapsedSeconds, string rewindTargetId)
        {
            EventId = eventId;
            Timestamp = timestamp;
            ElapsedSeconds = elapsedSeconds;
            RewindTargetId = rewindTargetId;
        }
    }

    /// <summary>Subscribe here to implement individual timeline effects.</summary>
    public static class TimelineRequests
    {
        public static event Action<TimelineTextActionRequest> TextActionRequested;
        public static event Action<TimelineRewindRequest> RewindRequested;
        public static event Action TimelineOpened;
        public static event Action<string> NodeSelected;

        internal static void Send(TimelineTextActionRequest request) => TextActionRequested?.Invoke(request);
        internal static void Send(TimelineRewindRequest request) => RewindRequested?.Invoke(request);
        internal static void Opened() => TimelineOpened?.Invoke();
        internal static void Select(string eventId) => NodeSelected?.Invoke(eventId);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            TextActionRequested = null;
            RewindRequested = null;
            TimelineOpened = null;
            NodeSelected = null;
        }
    }
}
