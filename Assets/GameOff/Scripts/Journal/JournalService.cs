using GameOff;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 场景内唯一的笔记数据服务：持有 JournalDatabase，负责解锁、查询与 调查存档。
    /// 不负责 UI 与按键；任何脚本都可以通过 JournalService.Instance 调用。
    /// </summary>
    public sealed class JournalService : MonoBehaviour
    {
        public const string SaveKey = "SHIFT_JOURNAL_V1";

#if UNITY_EDITOR
        private static string editorSessionSave;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEditorSessionSave() => editorSessionSave = null;
#endif

        [SerializeField] private JournalDatabase database;

        [Tooltip("勾选后跨场景保留（DontDestroyOnLoad）；当前单场景项目保持关闭。")]
        [SerializeField] private bool persistAcrossScenes;

        public static JournalService Instance { get; private set; }
        internal ArchiveRoomProgress ArchiveProgress { get; private set; } = new ArchiveRoomProgress();
        internal void SaveArchiveProgress() => Save();
        internal bool HasSavedProgress => unlocked.Count != 0 || dialogues.Count != 0 ||
            investigated.Count != 0 || approachNotes.Count != 0;
        internal void SaveCurrentLog() { if (EnsureInitialized()) Save(); }

        public JournalDatabase Database
        {
            get => database;
            set => database = value;
        }

        /// <summary>当前已解锁的全部条目 ID（只读视图，用于调试与外部查询）。</summary>
        public IReadOnlyCollection<string> UnlockedEntryIds => unlocked;

        /// <summary>解锁集合发生变化时触发（新增条目或清理进度）。</summary>
        public event Action EntriesChanged;
        internal event Action<bool> EvidenceChanged;

        private readonly HashSet<string> unlocked = new HashSet<string>();
        private readonly HashSet<string> investigated = new HashSet<string>();
        private readonly HashSet<string> consumedFacilityHints = new HashSet<string>();
        private readonly Dictionary<string, ApproachNote> approachNotes = new Dictionary<string, ApproachNote>();
        private readonly Dictionary<string, StoryDialogueRecord> dialogues = new Dictionary<string, StoryDialogueRecord>();
        private bool initialized;
        private bool rejected;

        private void Awake()
        {
            if (!EnsureInitialized()) return;
            if (persistAcrossScenes) DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 惰性初始化：加载存档。场景内重复挂载时只保留第一个实例，其余禁用并给出 Warning。
        /// </summary>
        private bool EnsureInitialized()
        {
            if (initialized) return true;
            if (rejected) return false;
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                rejected = true;
                enabled = false;
                Debug.LogWarning("[JournalService] Duplicate JournalService on '" + name + "' disabled; keep a single service instance.", this);
                return false;
            }
            initialized = true;
            Load();
            return true;
        }

        /// <summary>解锁一条记录。返回 true 表示本次新增；重复 ID 幂等返回 false。</summary>
        public bool UnlockEntry(string entryId)
        {
            if (string.IsNullOrEmpty(entryId))
            {
                Debug.LogWarning("[JournalService] UnlockEntry called with an empty entryId.", this);
                return false;
            }
            return UnlockEntries(new[] { entryId }) != 0;
        }

        /// <summary>批量解锁，返回本次新增数量；重复或不存在 ID 会被跳过并给出 Warning。</summary>
        private enum UnlockSource { Direct, Investigation, Comparison }

        public int UnlockEntries(IEnumerable<string> entryIds) => UnlockEntries(entryIds, UnlockSource.Direct);

        internal int UnlockInvestigatedEntries(IEnumerable<string> entryIds) =>
            UnlockEntries(entryIds, UnlockSource.Investigation);

        internal bool RecordValidatedComparison(string entryId) =>
            UnlockEntries(new[] { entryId }, UnlockSource.Comparison) != 0;

        internal bool HasApproachNote(string id) => EnsureInitialized() && approachNotes.ContainsKey(id);

        internal string RecordedChapter(string id) =>
            approachNotes.TryGetValue(id, out var note) ? note.chapter : database?.FindById(id)?.chapterId;

        internal bool TryGetDialogue(string id, out StoryDialogueRecord record) => dialogues.TryGetValue(id, out record);

        internal bool HasConsumedFacilityHint(string id) =>
            EnsureInitialized() && consumedFacilityHints.Contains(id);

        internal bool ConsumeFacilityHint(string id)
        {
            if (!EnsureInitialized() || !consumedFacilityHints.Add(id)) return false;
            Save();
            return true;
        }

        internal void ArchiveDialogues(IEnumerable<StoryDialogueRecord> records)
        {
            bool changed = false;
            foreach (var record in records)
            {
                if (dialogues.ContainsKey(record.id)) continue;
                dialogues.Add(record.id, record);
                changed = true;
            }
            if (changed) Save();
        }

        internal void RecordApproach(ApproachNote note, IEnumerable<string> evidenceIds = null)
        {
            if (!EnsureInitialized() || approachNotes.ContainsKey(note.id)) return;
            approachNotes.Add(note.id, note);
            if (evidenceIds != null) UnlockEntries(evidenceIds, UnlockSource.Direct, notify: false);
            Save();
            RaiseChanged(collected: true);
        }

        internal int CountApproachNotes(string chapterId)
        {
            if (!EnsureInitialized()) return 0;
            int count = 0;
            foreach (var note in approachNotes.Values)
                if (note.chapter == chapterId) count++;
            return count;
        }

        private int UnlockEntries(IEnumerable<string> entryIds, UnlockSource source, bool notify = true)
        {
            if (!EnsureInitialized() || entryIds == null) return 0;
            int added = 0;
            foreach (string id in entryIds)
            {
                if (string.IsNullOrEmpty(id)) continue;
                if (unlocked.Contains(id)) continue;
                if (database == null)
                {
                    Debug.LogWarning("[JournalService] JournalDatabase is not assigned; cannot validate entry ids.", this);
                    break;
                }
                var entry = database.FindById(id);
                if (entry == null)
                {
                    Debug.LogWarning("[JournalService] Unknown journal entry id: " + id, this);
                    continue;
                }
                var expectedKind = source == UnlockSource.Comparison ? JournalEvidenceKind.Comparison : JournalEvidenceKind.Observation;
                if (entry.evidenceKind != expectedKind) continue;
                if (entry.requiresInvestigation)
                {
                    if (source != UnlockSource.Investigation) continue;
                    investigated.Add(id);
                }
                unlocked.Add(id);
                added++;
            }
            if (added > 0 && notify)
            {
                Save();
                RaiseChanged(collected: true);
            }
            return added;
        }

        /// <summary>该条目是否已解锁；不存在或未解锁都返回 false。</summary>
        public bool HasEntry(string entryId)
        {
            if (string.IsNullOrEmpty(entryId)) return false;
            if (!EnsureInitialized()) return false;
            return unlocked.Contains(entryId) || approachNotes.ContainsKey(entryId);
        }

        /// <summary>按章节返回已解锁条目，按 displayOrder 升序；未解锁的不会出现。</summary>
        public List<JournalEntryData> GetUnlockedEntries(string chapterId)
        {
            var result = new List<JournalEntryData>();
            if (!EnsureInitialized() || database == null) return result;
            var chapterEntries = database.GetChapterEntries(chapterId);
            for (int i = 0; i < chapterEntries.Count; i++)
            {
                var entry = chapterEntries[i];
                if (entry != null && unlocked.Contains(entry.entryId)) result.Add(entry);
            }
            foreach (var note in approachNotes.Values)
                if (note.chapter == chapterId) result.Add(note.ToEntry());
            return result;
        }

        internal JournalEntryData[] GetClueEntries() =>
            unlocked.Select(id => database.FindById(id))
                .Where(entry => entry?.evidenceKind == JournalEvidenceKind.Observation)
                .Concat(approachNotes.Values.Select(note => note.ToEntry()))
                .OrderBy(entry => entry.displayOrder)
                .ThenBy(entry => entry.entryId, StringComparer.Ordinal)
                .ToArray();

        internal IEnumerable<JournalEntryData> GetVerifiedEntries() =>
            unlocked.Select(id => database.FindById(id))
                .Where(entry => entry?.evidenceKind == JournalEvidenceKind.Comparison)
                .OrderBy(entry => entry.displayOrder)
                .ThenBy(entry => entry.entryId, StringComparer.Ordinal);

        /// <summary>重新加载进度。编辑器使用本轮 Play 的快照，发布版使用本地存档。</summary>
        public void Reload()
        {
            if (!EnsureInitialized()) return;
            Load();
            RaiseChanged();
        }

        /// <summary>
        /// 调试用：清空本地笔记进度。只用于调试入口（ContextMenu/开发脚本），不要绑定正式按钮。
        /// </summary>
        [ContextMenu("Debug/Clear Journal Progress")]
        public void ClearJournalProgress() => ClearProgress();

        internal void BeginNewShift() => ClearProgress();

        private void ClearProgress()
        {
            ArchiveProgress = new ArchiveRoomProgress();
            unlocked.Clear();
            investigated.Clear();
            consumedFacilityHints.Clear();
            approachNotes.Clear();
            dialogues.Clear();
#if UNITY_EDITOR
            ResetEditorSessionSave();
#else
            ShiftSave.DeleteKey(SaveKey);
            ShiftSave.Save();
#endif
            RaiseChanged();
        }

        private void Load()
        {
            ArchiveProgress = new ArchiveRoomProgress();
            unlocked.Clear();
            investigated.Clear();
            consumedFacilityHints.Clear();
            approachNotes.Clear();
            dialogues.Clear();
#if UNITY_EDITOR
            string raw = editorSessionSave;
#else
            string raw = ShiftSave.GetString(SaveKey, string.Empty);
#endif
            if (string.IsNullOrEmpty(raw)) return;
            try
            {
                var data = JsonUtility.FromJson<JournalSaveData>(raw);
                if (data?.unlockedEntryIds == null) return;
                if (data.archiveRoom != null)
                {
                    ArchiveProgress = data.archiveRoom;
                    ArchiveProgress.poweredArchiveRooms ??= new List<string>();
                    ArchiveProgress.parts ??= new List<string>();
                    ArchiveProgress.indexedRecords ??= new List<string>();
                }
                if (data.approachNotes != null)
                    foreach (var note in data.approachNotes)
                        if (note != null && !string.IsNullOrEmpty(note.id)) approachNotes[note.id] = note;
                if (data.dialogues != null)
                    foreach (var record in data.dialogues)
                        if (record != null && !string.IsNullOrEmpty(record.id)) dialogues[record.id] = record;
                if (data.investigatedEntryIds != null) investigated.UnionWith(data.investigatedEntryIds);
                if (data.consumedFacilityHints != null) consumedFacilityHints.UnionWith(data.consumedFacilityHints);
                for (int i = 0; i < data.unlockedEntryIds.Count; i++)
                {
                    string id = data.unlockedEntryIds[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    // Old saves cannot distinguish the real investigation from the former terminal reward.
                    if (database?.FindById(id)?.requiresInvestigation == true && !investigated.Contains(id))
                        continue;
                    unlocked.Add(id);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[JournalService] Failed to parse saved journal progress; starting empty. " + exception.Message, this);
            }
        }

        private void Save()
        {
            var data = new JournalSaveData { archiveRoom = ArchiveProgress };
            data.unlockedEntryIds.AddRange(unlocked);
            data.investigatedEntryIds.AddRange(investigated);
            data.consumedFacilityHints.AddRange(consumedFacilityHints);
            data.approachNotes.AddRange(approachNotes.Values);
            data.dialogues.AddRange(dialogues.Values);
            string raw = JsonUtility.ToJson(data);
#if UNITY_EDITOR
            editorSessionSave = raw;
#else
            ShiftSave.SetString(SaveKey, raw);
            ShiftSave.Save();
#endif
        }

        private void RaiseChanged(bool collected = false)
        {
            EvidenceChanged?.Invoke(collected);
            EntriesChanged?.Invoke();
        }
    }
}
