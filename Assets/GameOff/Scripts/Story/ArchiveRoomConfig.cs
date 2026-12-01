using System;
using System.Linq;
using UnityEngine;

namespace Shift.Investigation
{
    [CreateAssetMenu(menuName = "GameOff/Story/Archive Room Config")]
    public sealed class ArchiveRoomConfig : ScriptableObject
    {
        public enum Category { Blueprint, Maintenance }

        [Serializable]
        public sealed class Record
        {
            public string id, title, storageId, location;
            public Category category;
            [Tooltip("An existing, official notebook entry. Leave blank for a calibration record.")]
            public string journalEntryId;
            [TextArea] public string sampleText;
            public string NoteId => string.IsNullOrEmpty(journalEntryId) ? "ARCHIVE_SAMPLE/" + id : journalEntryId;
            public string CategoryLabel => category == Category.Blueprint ? "工程图纸" : "维修记录";
        }

        [Serializable]
        public sealed class Part
        {
            public string id, label;
            public bool availableAsSample;
            public string[] recordIds;
        }

        [Tooltip("Expose a local maintenance power button on the query terminal.")]
        public bool allowLocalService;
        public Record[] records = Array.Empty<Record>();
        public Part[] parts = Array.Empty<Part>();

        internal Part FindPart(string id) => Array.Find(parts, part => part != null && part.id == id);
        internal Record FindRecord(string id) => Array.Find(records, record => record != null && record.id == id);
        internal Record[] Match(Part part) => (part.recordIds ?? Array.Empty<string>()).Distinct()
            .Select(FindRecord).Where(record => record != null).ToArray();
    }
}
