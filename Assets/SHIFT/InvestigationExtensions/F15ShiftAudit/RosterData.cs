using System;
using System.Collections.Generic;
using System.Linq;

namespace Shift.F15Audit
{
    public enum LookupStatus { Ok, NotFound, Stale, Invalid, Unavailable }
    public enum Verdict { Match, Mismatch, Unverified }

    [Serializable]
    public sealed class RosterData
    {
        [Serializable]
        public sealed class PaperRow
        {
            public string rowId, stationSlotId, stationLabel, shiftWindowId, writtenEmployeeId, visibleNotes, sourceId, snapshotVersion;
        }

        [Serializable]
        public sealed class OfficialRow
        {
            public string employeeId, employeeDisplayName, officialStationSlotId, shiftWindowId, recordVersion;
            public string signedSourceId, queryStatus, stationLabel;
        }

        [Serializable]
        public sealed class Approval
        {
            public string stationSlotId, shiftWindowId, newEmployeeId, approvalStatus, approvalSourceId;
            public bool validSignature, completeSearch;
        }

        public bool demoOnly, available;
        public string title, catalogVersion, defaultWindow;
        public string displayedAt, signedAt, signedDocumentId, paperDocumentId;
        public string[] marginNotes;
        public string[] authorizedSourceIds;
        public PaperRow[] paper;
        public OfficialRow[] official;
        public Approval[] approval;

        public bool HasPaper => paper?.Length > 0 && paper.All(row => row != null &&
            !string.IsNullOrWhiteSpace(row.rowId) && !string.IsNullOrWhiteSpace(row.writtenEmployeeId) &&
            !string.IsNullOrWhiteSpace(row.stationSlotId) && !string.IsNullOrWhiteSpace(row.shiftWindowId) &&
            !string.IsNullOrWhiteSpace(row.sourceId) && !string.IsNullOrWhiteSpace(row.snapshotVersion)) &&
            paper.Select(row => row.rowId).Distinct(StringComparer.Ordinal).Count() == paper.Length;

        public readonly struct Lookup
        {
            public Lookup(LookupStatus status, OfficialRow row = null) { Status = status; Row = row; }
            public LookupStatus Status { get; }
            public OfficialRow Row { get; }
        }

        public Lookup QueryByEmployeeId(string employee, string window)
        {
            if (!available || official == null || official.Length == 0) return new Lookup(LookupStatus.Unavailable);
            string key = employee?.Trim();
            if (string.IsNullOrEmpty(key)) return new Lookup(LookupStatus.NotFound);
            var matches = official.Where(row => row != null && string.Equals(key, row.employeeId,
                StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0) return new Lookup(LookupStatus.NotFound);
            var current = matches.Where(row => row.shiftWindowId == window).ToArray();
            if (current.Length == 0) return new Lookup(LookupStatus.Stale);
            if (current.Length != 1) return new Lookup(LookupStatus.Invalid);
            var record = current[0];
            if (record.queryStatus == "Unavailable") return new Lookup(LookupStatus.Unavailable);
            if (record.queryStatus == "Stale") return new Lookup(LookupStatus.Stale);
            if (record.queryStatus == "NotFound") return new Lookup(LookupStatus.NotFound);
            return IsVerified(record) ? new Lookup(LookupStatus.Ok, record) : new Lookup(LookupStatus.Invalid);
        }

        private bool IsVerified(OfficialRow record) =>
            record.queryStatus == "Ok" && !string.IsNullOrWhiteSpace(record.signedSourceId) &&
            !string.IsNullOrWhiteSpace(record.recordVersion) && !string.IsNullOrWhiteSpace(record.officialStationSlotId) &&
            (demoOnly || authorizedSourceIds?.Contains(record.signedSourceId, StringComparer.Ordinal) == true);

        public Lookup QueryOriginalBySlot(string slot, string window)
        {
            if (!available || official == null) return new Lookup(LookupStatus.Unavailable);
            var rows = official.Where(row => row != null && row.shiftWindowId == window &&
                row.officialStationSlotId == slot && IsVerified(row)).ToArray();
            return rows.Length == 1 ? new Lookup(LookupStatus.Ok, rows[0]) :
                new Lookup(rows.Length == 0 ? LookupStatus.NotFound : LookupStatus.Invalid);
        }

        public Approval FindApproval(PaperRow row)
        {
            var matches = (approval ?? Array.Empty<Approval>()).Where(item => item != null &&
                item.shiftWindowId == row.shiftWindowId && item.stationSlotId == row.stationSlotId &&
                item.newEmployeeId == row.writtenEmployeeId).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        public static Verdict Compare(PaperRow paperRow, Lookup lookup)
        {
            if (lookup.Status != LookupStatus.Ok || lookup.Row?.shiftWindowId != paperRow.shiftWindowId ||
                !string.Equals(lookup.Row.employeeId, paperRow.writtenEmployeeId, StringComparison.OrdinalIgnoreCase))
                return Verdict.Unverified;
            return lookup.Row.officialStationSlotId == paperRow.stationSlotId ? Verdict.Match : Verdict.Mismatch;
        }
    }
}
