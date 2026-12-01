using System;
using UnityEngine;

namespace SHIFT.Journal
{
    public enum JournalEvidenceKind { Observation, Comparison, Inference }
    public enum JournalArchiveEvent { None, RemoteBufferPermitRevoked, RemoteWaterPumpLocked, EarthquakeGridOutage }

    /// <summary>
    /// 一条调查笔记记录。所有内容来自 JournalDatabase 资产，UI 不写死任何条目。
    /// </summary>
    [Serializable]
    public sealed class JournalEntryData
    {
        [Tooltip("不可变且唯一的条目 ID，存档只保存这个值。")]
        public string entryId;

        [Tooltip("所属章节 ID，例如 F06。")]
        public string chapterId;

        public string title;

        [TextArea(2, 6)]
        public string body;

        [Tooltip("笔记图片。存档不保存 Sprite，只保存 entryId。")]
        public Sprite image;

        public int displayOrder;

        public string sourceLabel;

        [Tooltip("Only a world investigation can unlock this entry.")]
        public bool requiresInvestigation;

        public JournalEvidenceKind evidenceKind;
        [Tooltip("Shared physical archive. Empty for entries that are not obtained by reading it.")]
        public string archiveId;
        public JournalArchiveEvent archiveEvent;
        [Min(0)] public int timelineDay;
        [Range(0, 1439)] public int minuteOfDay;

        public long TimelineMinute => (long)timelineDay * 1440 + minuteOfDay;
        public bool HasArchiveTime => archiveEvent != JournalArchiveEvent.None &&
            timelineDay >= 0 && minuteOfDay >= 0 && minuteOfDay < 1440;
    }
}
