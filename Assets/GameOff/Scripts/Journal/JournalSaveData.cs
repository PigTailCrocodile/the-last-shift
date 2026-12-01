using System;
using System.Collections.Generic;
using Shift.Investigation;

namespace SHIFT.Journal
{
    /// <summary>
    /// 调查事实使用数据库 ID，首次靠近的现场记录随存档保存。
    /// </summary>
    [Serializable]
    public sealed class JournalSaveData
    {
        public List<string> unlockedEntryIds = new List<string>();
        public List<string> investigatedEntryIds = new List<string>();
        public List<ApproachNote> approachNotes = new List<ApproachNote>();
        public List<StoryDialogueRecord> dialogues = new List<StoryDialogueRecord>();
        public List<string> consumedFacilityHints = new List<string>();
        public ArchiveRoomProgress archiveRoom;
    }

    [Serializable]
    public sealed class ArchiveRoomProgress
    {
        public bool powered;
        public List<string> poweredArchiveRooms = new List<string>();
        public List<string> parts = new List<string>();
        public List<string> indexedRecords = new List<string>();
    }

    [Serializable]
    public sealed class StoryDialogueRecord
    {
        public string id;
        public bool alternate;
    }

    [Serializable]
    public sealed class ApproachNote
    {
        public string id, chapter, title, text, sourceLabel;

        internal JournalEntryData ToEntry() => new JournalEntryData
        {
            entryId = id,
            chapterId = chapter,
            title = title,
            body = text,
            displayOrder = 800,
            sourceLabel = id == F16SmallJump.TranscriptId ? F16SmallJump.TranscriptSourceLabel :
                string.IsNullOrEmpty(sourceLabel) ? "首次靠近" : sourceLabel
        };
    }
}
