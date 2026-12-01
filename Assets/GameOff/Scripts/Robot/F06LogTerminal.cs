using System.Collections.Generic;
using System.Linq;
using SHIFT.Interaction;
using SHIFT.Journal;
using Shift.Investigation;
using UnityEngine;
using UnityEngine.Events;

namespace Shift.F06
{
    /// <summary>
    /// Auxiliary displays share local power with the upstairs archive.
    /// 不自行监听按键，统一由 PlayerInvestigator2D 路由。
    /// </summary>
    public sealed class F06LogTerminal : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        [Header("Power")]
        [Tooltip("DB-01 配电箱；修复后终端通电。")]
        [SerializeField] private RepairableDistributionBox powerSource;
        [SerializeField] private SpriteRenderer displayRenderer;
        [SerializeField] private Sprite poweredSprite;
        [SerializeField] private Sprite unpoweredSprite;

        [Header("Journal")]
        [SerializeField] private JournalService journalService;
        [SerializeField] private JournalUIController journalUI;
        [SerializeField] private string chapterId = "F06";
        [Tooltip("首次读取时解锁的历史缓存条目 ID（可留空）。")]
        [SerializeField] private string[] entryIds;
        [SerializeField] private bool supportsTimelineAudit;

        [Header("Display")]
        [SerializeField] private string displayName = "LG-01 日志终端";

        [Header("Events")]
        public UnityEvent OnInvestigated = new UnityEvent();

        public bool CanReadArchive => supportsTimelineAudit && IsPowered;
        public bool IsPowered => powerSource != null && powerSource.IsRepaired;

        private void Awake()
        {
            if (displayRenderer == null) displayRenderer = GetComponent<SpriteRenderer>();
            if (powerSource == null) powerSource = FindObjectOfType<RepairableDistributionBox>();
            if (journalService == null) journalService = FindObjectOfType<JournalService>();
            if (journalUI == null) journalUI = FindObjectOfType<JournalUIController>();
        }

        private void Update()
        {
            if (displayRenderer == null) return;
            var sprite = IsPowered ? poweredSprite : unpoweredSprite;
            if (sprite != null && displayRenderer.sprite != sprite) displayRenderer.sprite = sprite;
        }

        public string GetInteractPrompt()
        {
            if (!CanReadArchive) return displayName + "（维护供电未恢复）";
            return "F 读取日志：" + displayName;
        }

        public ApproachStory GetApproachStory(InvestigationContext context) =>
            !supportsTimelineAudit ? null : new ApproachStory(displayName,
                CanReadArchive ? "终端的屏幕还亮着。" : "这台终端的屏幕没亮。", chapterId);

        public bool CanInteract(InvestigationContext context)
        {
            return CanReadArchive;
        }

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context)
        {
            if (!CanReadArchive) return null;
            var story = P0Story.Current;
            var lines = story.Records("F06-LG-01", "direct").Select(story.Describe).ToArray();
            return lines.Length == 0 ? null : lines;
        }

        public void Interact(InvestigationContext context)
        {
            if (!CanReadArchive) return;
            var firstEntry = ReadArchive();
            if (journalUI != null) journalUI.OpenChapterAtEntry(chapterId, firstEntry);
        }

        private static string[] ArchiveIds() =>
            P0Story.Current.Records("F06-LG-01", "direct").Select(e => e.id).ToArray();

        internal string ReadArchive()
        {
            if (!CanReadArchive || journalService == null) return null;
            var ids = ArchiveIds();
            journalService.UnlockEntries(ids);
            OnInvestigated?.Invoke();
            return ids.FirstOrDefault();
        }
    }
}
