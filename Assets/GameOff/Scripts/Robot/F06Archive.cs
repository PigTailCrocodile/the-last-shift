using System.Collections.Generic;
using System.Linq;
using SHIFT.Journal;

namespace Shift.F06
{
    public static class F06Archive
    {
        public const string ArchiveId = "F06_HISTORY";
        public const string ConclusionId = "INF_B_BEFORE_QUAKE";

        public enum ComparisonResult { Success, MissingRecord, DuplicateRecord, WrongDevice, WrongReference, NotEarlier }

        public static JournalEntryData[] GetRecords(JournalDatabase database, string chapterId)
        {
            if (database == null) return System.Array.Empty<JournalEntryData>();
            return database.GetChapterEntries(chapterId)
                .Where(entry => entry.archiveId == ArchiveId && entry.evidenceKind == JournalEvidenceKind.Observation)
                .ToArray();
        }

        public static ComparisonResult Compare(JournalEntryData device, JournalEntryData reference)
        {
            if (device == null || reference == null || !device.HasArchiveTime || !reference.HasArchiveTime)
                return ComparisonResult.MissingRecord;
            if (device.entryId == reference.entryId) return ComparisonResult.DuplicateRecord;
            if (device.archiveEvent != JournalArchiveEvent.RemoteBufferPermitRevoked) return ComparisonResult.WrongDevice;
            if (reference.archiveEvent != JournalArchiveEvent.EarthquakeGridOutage) return ComparisonResult.WrongReference;
            return device.TimelineMinute < reference.TimelineMinute ? ComparisonResult.Success : ComparisonResult.NotEarlier;
        }

        public static bool TryRecordComparison(JournalService journal, string deviceId, string referenceId,
            out ComparisonResult result)
        {
            if (journal == null || journal.Database == null || !journal.HasEntry(deviceId) || !journal.HasEntry(referenceId))
            {
                result = ComparisonResult.MissingRecord;
                return false;
            }
            var device = journal.Database.FindById(deviceId);
            var reference = journal.Database.FindById(referenceId);
            result = Compare(device, reference);
            if (result != ComparisonResult.Success) return false;
            return journal.RecordValidatedComparison(ConclusionId) || journal.HasEntry(ConclusionId);
        }

        public static string FormatTime(JournalEntryData entry)
        {
            string day = entry.timelineDay == 0 ? "前夜" : entry.timelineDay == 1 ? "次日" : $"第 {entry.timelineDay + 1} 日";
            return $"{day} {entry.minuteOfDay / 60:00}:{entry.minuteOfDay % 60:00}";
        }
    }
}
