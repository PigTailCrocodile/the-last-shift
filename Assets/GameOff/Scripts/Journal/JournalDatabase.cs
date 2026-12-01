using System.Collections.Generic;
using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 笔记条目数据库，通过 Inspector 编辑。UI 只读取这里的数据，不得写死图片或正文。
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT/Journal Database", fileName = "JournalDatabase")]
    public sealed class JournalDatabase : ScriptableObject
    {
        [SerializeField] private List<JournalEntryData> entries = new List<JournalEntryData>();
        [SerializeField] private bool includeFirstTierEvidence;

        public IReadOnlyList<JournalEntryData> Entries => entries;

        private IEnumerable<JournalEntryData> AllEntries()
        {
            foreach (var entry in entries) yield return entry;
            if (includeFirstTierEvidence)
                foreach (var entry in Shift.Investigation.P0Story.Current.JournalEntries) yield return entry;
        }

        /// <summary>按 entryId 查找；找不到或参数为空时返回 null，不抛异常。</summary>
        public JournalEntryData FindById(string entryId)
        {
            if (string.IsNullOrEmpty(entryId)) return null;
            foreach (var entry in AllEntries())
            {
                if (entry != null && entry.entryId == entryId) return entry;
            }
            return null;
        }

        /// <summary>返回某章节的全部条目，按 displayOrder 升序；跳过空条目与重复 ID。</summary>
        public List<JournalEntryData> GetChapterEntries(string chapterId)
        {
            var result = new List<JournalEntryData>();
            if (string.IsNullOrEmpty(chapterId)) return result;
            foreach (var entry in AllEntries())
            {
                if (entry == null || entry.chapterId != chapterId || string.IsNullOrEmpty(entry.entryId)) continue;
                bool duplicate = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (result[j].entryId == entry.entryId) { duplicate = true; break; }
                }
                if (!duplicate) result.Add(entry);
            }
            result.Sort((a, b) => a.displayOrder.CompareTo(b.displayOrder));
            return result;
        }

        /// <summary>调试入口：检查空条目、空 ID、重复 ID，并在 Console 给出提示。</summary>
        [ContextMenu("Debug/Validate Entries")]
        public void ValidateEntries()
        {
            var seen = new HashSet<string>();
            int nullEntries = 0, emptyIds = 0, duplicates = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null) { nullEntries++; continue; }
                if (string.IsNullOrEmpty(entry.entryId))
                {
                    emptyIds++;
                    Debug.LogWarning("[JournalDatabase] Entry at index " + i + " has an empty entryId.", this);
                    continue;
                }
                if (!seen.Add(entry.entryId))
                {
                    duplicates++;
                    Debug.LogWarning("[JournalDatabase] Duplicate entryId: " + entry.entryId, this);
                }
            }
            Debug.Log("[JournalDatabase] ValidateEntries: total=" + entries.Count + " null=" + nullEntries + " emptyIds=" + emptyIds + " duplicates=" + duplicates, this);
        }
    }
}
