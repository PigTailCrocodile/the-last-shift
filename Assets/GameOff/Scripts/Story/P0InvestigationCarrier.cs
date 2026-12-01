using System;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using Shift.F06;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    [DisallowMultipleComponent]
    public sealed class P0InvestigationCarrier : MonoBehaviour, IPlayerInteractable, IApproachStory, IInteractionNarration
    {
        private const string RegulatorNoteId = "APPROACH/F16-TR-01-INSPECTION";
        [SerializeField] private string carrierId, room, label, puzzleId, deepSource;
        [SerializeField] private bool needsGearTwo, deepNeedsGearTwo;
        [SerializeField] private RectInt lampPixels;
        private bool discovered;
        private bool checkedDiscovery;
        private SpriteRenderer lampMask;
        private Sprite lampSprite;
        private JournalUIController readView;
        public string CarrierId => carrierId;
        internal System.Func<bool> UseExtensionWorkspace { get; set; }
        public event Action<JournalUIController, RectTransform> WorkspaceOpened;

        public void Configure(string id, string chapter, string title, string puzzle, string evidenceSources = "",
            bool hidden = false, bool deepHidden = false)
        {
            carrierId = id;
            room = chapter;
            label = title;
            puzzleId = puzzle;
            deepSource = evidenceSources;
            needsGearTwo = hidden;
            deepNeedsGearTwo = deepHidden;
        }

        public void SetLampPixels(RectInt lens) => lampPixels = lens;

        private void Awake()
        {
            if (lampPixels.width < 1 || lampPixels.height < 1) return;
            var body = GetComponent<SpriteRenderer>();
            if (body == null || body.sprite == null) return;
            var sprite = body.sprite;
            float ppu = sprite.pixelsPerUnit;
            var rect = new Rect(sprite.rect.x + lampPixels.x, sprite.rect.y + lampPixels.y, lampPixels.width, lampPixels.height);
            lampSprite = Sprite.Create(sprite.texture, rect, Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
            lampMask = new GameObject("Idle indicator lens").AddComponent<SpriteRenderer>();
            lampMask.transform.SetParent(transform, false);
            lampMask.transform.localPosition = (new Vector2(lampPixels.x, lampPixels.y) - sprite.pivot) / ppu;
            lampMask.sprite = lampSprite;
            lampMask.color = new Color32(100, 106, 114, 255);
            lampMask.sortingLayerID = body.sortingLayerID;
            lampMask.sortingOrder = body.sortingOrder + 1;
        }

        private void LateUpdate()
        {
            if (lampMask != null)
                lampMask.enabled = readView == null || !readView.IsOpen || readView.CurrentChapterId != room;
        }

        private void OnDestroy()
        {
            if (lampSprite != null) Destroy(lampSprite);
        }

        private static bool HasGearTwo(InvestigationContext context) =>
            context?.player != null && context.player.TryGetComponent<PlayerShiftState>(out var shift) &&
            shift.CurrentGear == ShiftGear.Two;

        private bool HasDiscovered()
        {
            if (checkedDiscovery) return discovered;
            checkedDiscovery = true;
            discovered = F06ProgrammingProgress.Load("SHIFT_P0_CARRIER_" + carrierId).passed;
            return discovered;
        }

        public bool CanInteract(InvestigationContext context) =>
            isActiveAndEnabled && (!needsGearTwo || HasGearTwo(context) || HasDiscovered());

        public string GetInteractPrompt() => "F 调查 " + label;

        public ApproachStory GetApproachStory(InvestigationContext context)
        {
            if (!CanInteract(context)) return null;
            string text = carrierId switch
            {
                "F01-AUDIT-01" => "审批台的屏幕还亮着。",
                "F04-STATUS-01" => "机组背面的状态屏还留着供电记录。",
                "F04-BB-01" => "机组背面还有一只记录盒。",
                "F16-TR-01" => "这台仪器的手柄有点不对劲。",
                "F16-AIRLOCK-LOG-01" => "北口的门禁面板裂了。",
                "F16-L01-MIRROR" => "走廊墙上有一个备用接口。",
                _ => $"{label}值得看一眼。"
            };
            string id = carrierId == "F16-L01-MIRROR" ? "F16-L-01" : carrierId;
            if (id != carrierId && JournalService.Instance != null && JournalService.Instance.HasEntry("APPROACH/" + carrierId))
                return null;
            return new ApproachStory(label, text, room, id);
        }

        public void Interact(InvestigationContext context)
        {
            if (!CanInteract(context)) return;
            if (carrierId == "F16-TR-01") RecordRegulator(JournalService.Instance);
            if (needsGearTwo && !HasDiscovered())
            {
                var discovery = F06ProgrammingProgress.Load("SHIFT_P0_CARRIER_" + carrierId);
                discovery.passed = true;
                discovery.Save();
                discovered = true;
            }
            var view = FindObjectOfType<JournalUIController>();
            if (view != null)
            {
                readView = view;
                Open(view, HasGearTwo(context));
            }
        }

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context)
        {
            var story = P0Story.Current;
            var records = story.Records(carrierId, "direct").ToArray();
            return records.Length == 0 ? null : records.Select(story.Describe).ToArray();
        }

        private void Open(JournalUIController view, bool gearTwo)
        {
            var story = P0Story.Current;
            var journal = JournalService.Instance;
            var puzzle = P0Puzzle.Find(puzzleId);
            var records = story.Records(carrierId, "direct").ToArray();
            var entry = records.FirstOrDefault()?.id ?? (carrierId == "F16-TR-01" ? RegulatorNoteId : null);
            bool firstReading = records.Any(record => journal != null && !journal.HasEntry(record.id));
            journal?.UnlockEntries(records.Select(record => record.id));
            bool useExtension = UseExtensionWorkspace?.Invoke() == true;
            if (firstReading || (puzzle == null && !useExtension))
            {
                view.OpenChapterAtEntry(room, entry);
                return;
            }
            var progress = !useExtension ? F06ProgrammingProgress.Load("SHIFT_P0_PUZZLE_" + puzzle.id) : null;
            string subtitle = carrierId switch
            {
                "F01-AUDIT-01" => "应急审批记录与维护接口",
                "F16-L01-MIRROR" or "F16-L-01" when journal?.HasEntry(puzzle.linkedEvidence) == true =>
                    "已取得北口夹层缓存，可按缓存时刻重新筛选。",
                _ => "便携读取"
            };
            var surface = view.OpenWorkspace(room, label, subtitle);
            if (surface == null) return;
            if (entry != null && carrierId != "F01-AUDIT-01")
                P0Panel.Button(surface, view.WorkspaceFont, "查看笔记", .02f, .035f, .235f, .15f,
                    () => view.OpenChapterAtEntry(room, entry));
            if (carrierId == "F01-AUDIT-01" && view.Chapter?.CanReport == true)
                P0Panel.Button(surface, view.WorkspaceFont, "提交阶段报告", .27f, .24f, .72f, .40f, view.Chapter.SubmitReport);
            if (carrierId == "F16-AIRLOCK-LOG-01")
                P0Panel.Button(surface, view.WorkspaceFont, "查看内门认证记录", .055f, .48f, .62f, .65f, () =>
                    ReadRecords(view, story.Records(carrierId, "deep")
                        .Where(record => record.id == "NOTE_F16_INNER_DENIED").ToArray()));
            if (!useExtension && progress.passed)
                P0Panel.Button(surface, view.WorkspaceFont, "读取深层记录", .26f, .035f, .58f, .15f, () => ReadRecovered(view));
            if (!useExtension && (!deepNeedsGearTwo || gearTwo || progress.passed))
                P0Panel.Button(surface, view.WorkspaceFont, "打开编程面板", .65f, .035f, .97f, .15f, () =>
                    P0PuzzlePanel.Open(view, room, puzzle, progress, () => ReadRecovered(view)));
            else if (!useExtension)
                P0Panel.Text(surface, view.WorkspaceFont, "侧盖下方有一道不寻常的缝。", .61f, .03f, .985f, .15f, 22);
            WorkspaceOpened?.Invoke(view, surface);
        }

        private void ReadRecovered(JournalUIController view)
        {
            var story = P0Story.Current;
            var sources = string.IsNullOrEmpty(deepSource) ? new[] { carrierId } : deepSource.Split('|');
            ReadRecords(view, sources.SelectMany(source => story.Records(source, "deep")).ToArray());
        }

        private void ReadRecords(JournalUIController view, P0Story.Evidence[] records)
        {
            view.PresentInteractionLines(records.Select(P0Story.Current.Describe).ToArray(), FindObjectOfType<PlayerMoveRight>(), () =>
            {
                JournalService.Instance?.UnlockEntries(records.Select(record => record.id));
                view.OpenChapterAtEntry(room, records.FirstOrDefault()?.id);
            });
        }

        private static void RecordRegulator(JournalService journal)
        {
            journal?.RecordApproach(new ApproachNote
            {
                id = RegulatorNoteId, chapter = "F16", title = "调频器现场检查",
                text = "握柄有断口，表针停在刻度外。设备外观无法说明故障发生的时间。",
                sourceLabel = "现场调查"
            });
        }
    }
}
