using System.Collections.Generic;
using System.Linq;
using SHIFT.Journal;

namespace Shift.Investigation
{
    internal static class F16SmallJump
    {
        internal const string EventId = "handoff";
        internal const string TranscriptId = "APPROACH/F16-1824-TRANSCRIPT";
        internal const string TranscriptSourceLabel = "感知回溯";

        internal static void Record(JournalService journal, string timestamp, IEnumerable<string> lines)
        {
            var records = P0Story.Current.Records("F16-TIMELINE-1824", "jump");
            journal.RecordApproach(new ApproachNote
            {
                id = TranscriptId,
                chapter = "F16",
                title = timestamp + " · 对话",
                text = string.Join("\n", lines),
                sourceLabel = TranscriptSourceLabel
            }, records.Select(record => record.id));
        }
    }
}
