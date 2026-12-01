using System;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class ArchiveRoomDevice : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionHintAvailability
    {
        public enum Kind { Terminal, Vault, Shelf, SampleTray }
        public enum QueryFailure { PowerOff, PartMissing, NoMatch }

        [SerializeField] private ArchiveRoomConfig config;
        [SerializeField] private Kind kind;
        [SerializeField] private string deviceId, displayName;
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Sprite idleSprite, activeSprite;
        [SerializeField] private Collider2D interactionZone;
        [SerializeField] private string archiveChapter = "Z-B";
        [SerializeField] private bool integratedSampleTray;

        private const string OriginalChapter = "Z-B";
        private string Chapter => string.IsNullOrEmpty(archiveChapter) ? OriginalChapter : archiveChapter;
        private bool IsPowered => journal != null && (Chapter == OriginalChapter
            ? journal.ArchiveProgress.powered
            : journal.ArchiveProgress.poweredArchiveRooms.Contains(Chapter));
        private JournalService journal;
        private bool opened;

        public string DeviceId => deviceId;
        public event Action<bool> OnArchivePowerChanged;
        public event Action<string> OnPartSubmitted;
        public event Action<IReadOnlyList<string>> OnArchiveMatched;
        public event Action<QueryFailure> OnArchiveQueryFailed;
        public event Action<string> OnStorageOpened;
        public event Action<string> OnRecordRetrieved;
        internal event Action<JournalUIController, RectTransform> StorageWorkspaceOpened;

        public void Configure(ArchiveRoomConfig data, Kind deviceKind, string id, string title,
            SpriteRenderer renderer, Sprite inactive, Sprite active,
            string chapter = OriginalChapter, bool includeSampleTray = false)
        {
            config = data;
            kind = deviceKind;
            deviceId = id;
            displayName = title;
            visual = renderer;
            idleSprite = inactive;
            activeSprite = active;
            archiveChapter = chapter;
            integratedSampleTray = includeSampleTray;
        }

        private void Start() => ConnectJournal();
        private void OnEnable() => ConnectJournal();
        private void OnDisable()
        {
            if (journal != null) journal.EntriesChanged -= RefreshSprite;
            journal = null;
        }

        private void ConnectJournal()
        {
            if (journal != null || JournalService.Instance == null) return;
            journal = JournalService.Instance;
            journal.EntriesChanged += RefreshSprite;
            RefreshSprite();
        }

        private bool IsStorage => kind == Kind.Vault || kind == Kind.Shelf;

        private void RefreshSprite()
        {
            if (visual == null || idleSprite == null || config == null) return;
            bool active = kind == Kind.Terminal && IsPowered;
            if (IsStorage)
                active = opened || journal != null && config.records.Any(record =>
                    record != null && record.storageId == deviceId && journal.HasEntry(record.NoteId));
            visual.sprite = active && activeSprite != null ? activeSprite : idleSprite;
        }

        public void BindInteractionZone(Collider2D zone) => interactionZone = zone;

        public bool CanShowInteractionHint => isActiveAndEnabled && config != null &&
            (interactionZone == null || interactionZone.enabled);

        public bool CanInteract(InvestigationContext context) => CanShowInteractionHint &&
            (interactionZone == null || (context?.player != null &&
                interactionZone.OverlapPoint(context.ActorPosition)));
        public string GetInteractPrompt() => "F 查看 " + displayName;
        public ApproachStory GetApproachStory(InvestigationContext context) => !CanInteract(context) ? null : kind switch
        {
            Kind.Vault => new ApproachStory(displayName, "工程图纸存放在这里，可用查询机找到对应档案。", Chapter, deviceId),
            Kind.Shelf => new ApproachStory(displayName, "这里存放着设备维护记录。", Chapter, deviceId),
            _ => null
        };

        public void Interact(InvestigationContext context)
        {
            ConnectJournal();
            var notebook = FindObjectOfType<JournalUIController>();
            if (!CanInteract(context) || journal == null || notebook == null) return;
            if (kind == Kind.Terminal) ShowTerminal(notebook);
            else if (kind == Kind.SampleTray) ShowSampleTray(notebook);
            else
            {
                if (!opened)
                {
                    opened = true;
                    RefreshSprite();
                    OnStorageOpened?.Invoke(deviceId);
                }
                ShowStorage(notebook);
            }
        }

        public void SetLocalPower(bool value)
        {
            ConnectJournal();
            if (kind != Kind.Terminal || journal == null || IsPowered == value) return;
            if (Chapter == OriginalChapter) journal.ArchiveProgress.powered = value;
            else if (value) journal.ArchiveProgress.poweredArchiveRooms.Add(Chapter);
            else journal.ArchiveProgress.poweredArchiveRooms.Remove(Chapter);
            journal.SaveArchiveProgress();
            RefreshSprite();
            OnArchivePowerChanged?.Invoke(value);
        }

        public bool AddRecoveredPart(string partId)
        {
            ConnectJournal();
            if (journal == null || config == null || config.FindPart(partId) == null ||
                journal.ArchiveProgress.parts.Contains(partId)) return false;
            journal.ArchiveProgress.parts.Add(partId);
            journal.SaveArchiveProgress();
            return true;
        }

        public bool IsRecordAvailable(string recordId)
        {
            ConnectJournal();
            var record = config != null ? config.FindRecord(recordId) : null;
            return IsStorage && journal != null && record != null && record.storageId == deviceId &&
                (journal.HasEntry(record.NoteId) || journal.ArchiveProgress.indexedRecords.Contains(recordId));
        }

        private string IndexPart(string partId)
        {
            if (!IsPowered) return Failed(QueryFailure.PowerOff, "查询机当前未供电。");
            var part = config.FindPart(partId);
            if (part == null || !journal.ArchiveProgress.parts.Contains(partId))
                return Failed(QueryFailure.PartMissing, "随身零件中没有这一件。");

            OnPartSubmitted?.Invoke(partId);
            var matches = config.Match(part);
            if (matches.Length == 0)
                return Failed(QueryFailure.NoMatch, "索引里没有这个零件。零件已退回。");

            var progress = journal.ArchiveProgress;
            var fresh = matches.Where(record => !progress.indexedRecords.Contains(record.id)).Select(record => record.id).ToArray();
            if (fresh.Length != 0)
            {
                progress.indexedRecords.AddRange(fresh);
                journal.SaveArchiveProgress();
            }
            OnArchiveMatched?.Invoke(matches.Select(record => record.id).ToArray());
            string heading = matches.All(record => journal.HasEntry(record.NoteId)) ? "匹配的档案均已取出。" :
                fresh.Length == 0 ? "已记录过这件零件的索引。到对应柜位取档。" : "匹配完成。请到对应柜位取档。";
            return heading + "\n" + string.Join("\n", matches
                .GroupBy(record => (record.CategoryLabel, record.location))
                .Select(group => $"{group.Key.CategoryLabel}  ·  {group.Key.location}  ·  " +
                    string.Join("、", group.Select(record => record.id))));
        }

        private string Failed(QueryFailure failure, string message)
        {
            OnArchiveQueryFailed?.Invoke(failure);
            return message;
        }

        private void ReadRecord(JournalUIController notebook, ArchiveRoomConfig.Record record)
        {
            if (!IsRecordAvailable(record.id)) return;
            string text = string.IsNullOrEmpty(record.journalEntryId)
                ? record.sampleText : journal.Database?.FindById(record.journalEntryId)?.body;
            notebook.PresentInteractionLines(new[] { string.IsNullOrWhiteSpace(text) ? record.title : text },
                FindObjectOfType<PlayerMoveRight>(), () => FinishReading(notebook, record));
        }

        private void FinishReading(JournalUIController notebook, ArchiveRoomConfig.Record record)
        {
            if (!IsRecordAvailable(record.id)) return;
            bool known = journal.HasEntry(record.NoteId);
            if (!known && string.IsNullOrEmpty(record.journalEntryId))
                journal.RecordApproach(new ApproachNote
                {
                    id = record.NoteId, chapter = Chapter, title = record.title, text = record.sampleText,
                    sourceLabel = "档案室设备校验"
                });
            else if (!known && journal.Database?.FindById(record.journalEntryId) != null)
                journal.UnlockInvestigatedEntries(new[] { record.journalEntryId });

            if (!journal.HasEntry(record.NoteId))
            {
                ShowStorage(notebook, message: "该档案的笔记条目尚未配置。");
                return;
            }
            if (!known) OnRecordRetrieved?.Invoke(record.id);
            notebook.OpenChapterAtEntry(journal.RecordedChapter(record.NoteId) ?? Chapter, record.NoteId);
        }

        private void ShowTerminal(JournalUIController view, int page = 0, string result = null)
        {
            var root = Workspace(view, "部件索引");
            if (root == null) return;
            if (integratedSampleTray)
                P0Panel.Button(root, view.WorkspaceFont, "校验样本", .73f, .31f, .96f, .42f,
                    () => ShowSampleTray(view));
            if (!IsPowered)
            {
                Text(root, view, "查询终端未获得局部供电。");
                if (config.allowLocalService)
                    P0Panel.Button(root, view.WorkspaceFont, "接通本机检修电源", .04f, .335f, .46f, .46f, () =>
                    {
                        SetLocalPower(true);
                        ShowTerminal(view);
                    });
                return;
            }
            var items = config.parts.Where(part => part != null && journal.ArchiveProgress.parts.Contains(part.id)).ToArray();
            Text(root, view, result ?? (items.Length == 0 ? "查询槽为空。需要先取得一件零件。" : "选择一件随身零件，放入查询槽。"));
            List(root, view, items, page, item => "放入 " + item.label,
                item => ShowTerminal(view, page, IndexPart(item.id)), next => ShowTerminal(view, next, result));
        }

        private void ShowSampleTray(JournalUIController view, int page = 0)
        {
            var root = Workspace(view, "设备校验");
            if (root == null) return;
            Text(root, view, "校验样本可用来测试查询机与柜位索引。");
            var samples = config.parts.Where(part => part != null && part.availableAsSample).ToArray();
            List(root, view, samples, page, item => (journal.ArchiveProgress.parts.Contains(item.id) ? "已领取 " : "领取 ") + item.label,
                item => { AddRecoveredPart(item.id); ShowSampleTray(view, page); }, next => ShowSampleTray(view, next));
            if (integratedSampleTray)
                P0Panel.Button(root, view.WorkspaceFont, "回到索引", .73f, .31f, .96f, .42f,
                    () => ShowTerminal(view));
        }

        private void ShowStorage(JournalUIController view, int page = 0, string message = null)
        {
            string category = kind == Kind.Vault ? "工程图纸" : "维修记录";
            var root = Workspace(view, category);
            if (root == null) return;
            var items = config.records.Where(record => record != null && record.storageId == deviceId &&
                IsRecordAvailable(record.id)).ToArray();
            Text(root, view, message ?? (items.Length == 0 ? $"此处存放{category}。当前没有可提取的索引记录。" :
                $"可查阅的{category}"));
            List(root, view, items, page, record => (journal.HasEntry(record.NoteId) ? "重读 " : "取档 ") + record.title,
                record => ReadRecord(view, record), next => ShowStorage(view, next));
            StorageWorkspaceOpened?.Invoke(view, root);
        }

        private RectTransform Workspace(JournalUIController view, string subtitle)
        {
            var root = view.OpenWorkspace(Chapter, displayName, subtitle);
            if (root != null) P0Panel.Button(root, view.WorkspaceFont, "返回", .76f, .035f, .96f, .145f, view.Close);
            return root;
        }

        private static void Text(RectTransform root, JournalUIController view, string text) =>
            P0Panel.Text(root, view.WorkspaceFont, text, .04f, .57f, .96f, .95f, 25);

        private static void List<T>(RectTransform root, JournalUIController view, T[] items, int page,
            Func<T, string> label, Action<T> use, Action<int> changePage)
        {
            const int pageSize = 3;
            int row = 0;
            foreach (var item in items.Skip(page * pageSize).Take(pageSize))
            {
                float top = .55f - row++ * .132f;
                P0Panel.Button(root, view.WorkspaceFont, label(item), .04f, top - .112f, .67f, top, () => use(item));
            }
            if (page > 0) P0Panel.Button(root, view.WorkspaceFont, "上一页", .04f, .035f, .24f, .145f,
                () => changePage(page - 1));
            if ((page + 1) * pageSize < items.Length)
                P0Panel.Button(root, view.WorkspaceFont, "下一页", .265f, .035f, .465f, .145f, () => changePage(page + 1));
        }
    }
}
