using GameOff;
using System;
using System.Linq;
using SHIFT.Journal;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Shift.F06
{
    internal sealed class F06ArchiveWorkspace
    {
        private readonly F06LogTerminal terminal;
        private readonly JournalService journal;
        private readonly JournalUIController journalUI;
        private readonly string chapter;
        private readonly RectTransform root;
        private readonly Sprite portrait;
        private RectTransform content;
        private bool auditing = true;
        private string selectedDevice;
        private string selectedReference;
        private string status;
        private string focusEntry;

        private F06ArchiveWorkspace(F06LogTerminal terminal, JournalService journal,
            JournalUIController journalUI, string chapter, RectTransform root, Sprite portrait, string focusEntry)
        {
            this.terminal = terminal;
            this.journal = journal;
            this.journalUI = journalUI;
            this.chapter = chapter;
            this.root = root;
            this.portrait = portrait;
            this.focusEntry = focusEntry;
        }

        public static void Open(F06LogTerminal terminal, JournalService journal, JournalUIController journalUI,
            string chapter, Sprite portrait, string focusEntry)
        {
            var root = journalUI.OpenWorkspace(chapter, "F06 / 我的推理", "原历史记录 · 对照");
            if (root != null)
                new F06ArchiveWorkspace(terminal, journal, journalUI, chapter, root, portrait, focusEntry).Refresh();
        }

        private void Refresh()
        {
            if (content != null)
            {
                content.gameObject.SetActive(false);
                Object.Destroy(content.gameObject);
            }
            content = CreateRect(root, "F06ArchiveControls", 0, 0, root.rect.width, root.rect.height);
            var records = F06Archive.GetRecords(journal.Database, chapter)
                .Where(record => journal.HasEntry(record.entryId)).ToArray();

            AddButton("查看原始记录", "ViewArchive", 0, 0, 230, 52, () =>
            {
                auditing = false;
                status = null;
                Refresh();
            }, selected: !auditing);
            AddButton("继续推理", "OpenAudit", 250, 0, 210, 52, () =>
            {
                auditing = true;
                status = null;
                Refresh();
            }, enabled: records.Length > 0, selected: auditing);
            AddButton("查看笔记", "ViewJournal", 480, 0, 210, 52,
                () => journalUI.OpenChapterAtEntry(chapter, focusEntry));

            float x = 0;
            if (portrait != null)
            {
                var frame = CreateRect(content, "QuestionPortrait", 0, 75, 74, 74);
                var plate = frame.gameObject.AddComponent<Image>();
                plate.color = new Color32(39, 58, 60, 255);
                plate.raycastTarget = false;
                ProtagonistSpeech.AddPortrait(frame, Vector2.one * 4, Vector2.one * -4, portrait);
                x = 94;
            }
            var question = Label("主角：我得确认，B 泵停供和地震断电，哪个在前？", x, 74, root.rect.width - x, 46);
            question.fontSize = 30;
            if (!auditing)
            {
                Label("用设备命令和外电记录核对先后。如果停供早于断电，断电就解释不了最初的停供。",
                    x, 126, root.rect.width - x, 68);
                Label(records.Length == 0 ? "返回现场，从终端读档。" : "已取得的历史记录",
                    0, 210, root.rect.width, 44);
                for (int i = 0; i < records.Length; i++)
                    Label(RecordLabel(records[i]), 18, 256 + i * 46, root.rect.width - 18, 44);
                if (!string.IsNullOrEmpty(status)) Label(status, 0, 422, root.rect.width, 50);
                return;
            }

            float column = (root.rect.width - 28) * .5f;
            Label("我得先找到 B 泵的命令，再拿外电中断的记录来对照。", x, 119, root.rect.width - x, 43);
            Label("左：设备命令", 0, 170, column, 34);
            Label("右：外电记录", column + 28, 170, column, 34);
            var commands = records.Where(r => r.archiveEvent != JournalArchiveEvent.EarthquakeGridOutage).ToArray();
            var outages = records.Where(r => r.archiveEvent == JournalArchiveEvent.EarthquakeGridOutage).ToArray();
            for (int i = 0; i < commands.Length; i++)
            {
                var record = commands[i];
                AddButton(RecordLabel(record), "Device_" + record.entryId, 0, 211 + i * 60, column, 53,
                    () => { selectedDevice = record.entryId; status = null; Refresh(); }, selected: selectedDevice == record.entryId);
            }
            for (int i = 0; i < outages.Length; i++)
            {
                var record = outages[i];
                AddButton(RecordLabel(record), "Reference_" + record.entryId, column + 28, 211 + i * 60, column, 53,
                    () => { selectedReference = record.entryId; status = null; Refresh(); }, selected: selectedReference == record.entryId);
            }

            bool ready = selectedDevice != null && selectedReference != null;
            Label("看清前夜和次日。我的判断是……", 0, 342, root.rect.width, 43);
            AddButton("B 泵先停供", "ChooseDeviceFirst", 0, 393, 320, 54,
                () => Compare(true), enabled: ready);
            AddButton("地震断电先发生", "ChooseOutageFirst", 342, 393, 320, 54,
                () => Compare(false), enabled: ready);
            var feedback = Label(status ?? (ready ? "选出先发生的事件，提交对照。" : "选定两条证据后才能判断。"),
                0, 454, root.rect.width, 64);
            feedback.fontSize = 24;
        }

        private void Compare(bool deviceFirst)
        {
            if (!terminal.CanReadArchive)
            {
                status = "维护供电已失效。";
            }
            else
            {
                var device = journal.Database.FindById(selectedDevice);
                var reference = journal.Database.FindById(selectedReference);
                var result = F06Archive.Compare(device, reference);
                if (result == F06Archive.ComparisonResult.Success && !deviceFirst)
                {
                    status = "主角：等等，先看「前夜」和「次日」。光比钟点会看反。";
                }
                else if (deviceFirst && F06Archive.TryRecordComparison(journal, selectedDevice, selectedReference, out result))
                {
                    status = $"主角：{F06Archive.FormatTime(device)}早于{F06Archive.FormatTime(reference)}。" +
                        "断电解释不了最初的停供。我先记下来。";
                    focusEntry = F06Archive.ConclusionId;
                }
                else status = result switch
                {
                    F06Archive.ComparisonResult.DuplicateRecord => "两栏用了同一条记录，请换一条参照。",
                    F06Archive.ComparisonResult.WrongDevice => "主角：这条写的是 A 泵。我得找 B 泵的命令。",
                    F06Archive.ComparisonResult.WrongReference => "右边需要外电中断记录作为参照。",
                    F06Archive.ComparisonResult.NotEarlier => "所选事件的日期和时间不支持这个对照。",
                    _ => "还缺可验证的对照记录。"
                };
            }
            Refresh();
        }

        private static string RecordLabel(JournalEntryData entry) => F06Archive.FormatTime(entry) + "  " + entry.title;

        private static RectTransform CreateRect(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private TMP_Text Label(string text, float x, float y, float width, float height, RectTransform parent = null)
        {
            var rect = CreateRect(parent != null ? parent : content, "Label", x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = journalUI.WorkspaceFont;
            label.fontSize = 27;
            label.color = new Color32(220, 217, 199, 255);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            ShiftLanguage.Set(label, text);
            return label;
        }

        private void AddButton(string text, string name, float x, float y, float width, float height, Action click,
            bool enabled = true, bool selected = false)
        {
            var rect = CreateRect(content, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = selected ? new Color32(69, 111, 102, 255) : new Color32(43, 65, 65, 255);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = enabled;
            button.onClick.AddListener(() => click());
            var caption = Label(text, 16, 0, width - 32, height, rect);
            caption.enableWordWrapping = false;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 19;
            caption.fontSizeMax = 27;
        }
    }
}
