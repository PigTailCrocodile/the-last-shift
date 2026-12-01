using System;
using System.Collections.Generic;
using System.Linq;
using GameOff;
using Shift.Investigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Thought = Shift.Investigation.JournalSampleThoughts;

namespace SHIFT.Journal
{
    internal sealed class JournalNotebookV2 : MonoBehaviour
    {
        private enum Section { Clues, Mysteries, Resolved, Supplemental, Replays }

        private const string ArtRoot = "JournalNotebookV2/";
        private const string DirectoryQuestion = "M_F01_DIRECTORY_CHALLENGE";
        private const string DirectoryProof = "RESULT_CHALLENGE_F01_DIRECTORY";
        private static readonly Color Ink = new Color32(225, 233, 216, 255);
        private static readonly Color Muted = new Color32(165, 191, 190, 255);
        private static readonly Color Warning = new Color32(255, 194, 134, 255);

        private readonly List<Thought.Term> selected = new();
        private readonly Dictionary<string, Sprite> sprites = new();
        private IReadOnlyCollection<string> mainClues;
        private JournalUIController owner;
        private JournalService journal;
        private PlayerMoveRight player;
        private CanvasGroup dialogueInput;
        private RectTransform panel, listArea, bodyArea, thoughtArea, modal;
        private TMP_Text roomLabel;
        private ScrollRect listScroll, bodyScroll, thoughtScroll;
        private Section section;
        private string activeId, feedback, targetMysteryId, roomFilter;
        private bool thinking;

        private sealed class Item
        {
            internal string Id, Title, Body, Source;
            internal JournalEntryData Entry;
            internal P0Story.Mystery Mystery;
            internal P0Story.Cue Replay;
        }

        internal static JournalNotebookV2 Open(RectTransform host, JournalUIController view, JournalService store)
        {
            var container = P0Panel.Rect(host, "JournalNotebookV2", 0, 0, 1, 1);
            var notebook = container.gameObject.AddComponent<JournalNotebookV2>();
            notebook.owner = view;
            notebook.journal = store;
            notebook.mainClues = Thought.MainClues(P0Story.Current);
            notebook.Build();
            notebook.player = FindObjectOfType<PlayerMoveRight>();
            if (notebook.player != null) notebook.player.SetJournalLocked(true);
            store.EntriesChanged += notebook.Refresh;
            return notebook;
        }

        internal void ShowEntry(string entryId, string chapterId = null)
        {
            section = journal.GetVerifiedEntries().Any(entry => entry.entryId == entryId) ? Section.Resolved :
                entryId == null || mainClues.Contains(entryId) ? Section.Clues : Section.Supplemental;
            roomFilter = chapterId;
            activeId = entryId;
            Draw(resetList: true, resetBody: true);
        }

        internal void ShowMystery(string mysteryId)
        {
            var mystery = Array.Find(P0Story.Current.mysteries, item => item.id == mysteryId &&
                item.discoveredBy.Any(journal.HasEntry));
            section = mystery != null && mystery.IsSolved(journal.HasEntry) ? Section.Resolved : Section.Mysteries;
            activeId = mystery?.id;
            Draw(resetList: true, resetBody: true);
        }

        internal void SetDialogueBlocked(bool blocked)
        {
            dialogueInput.interactable = !blocked;
            dialogueInput.blocksRaycasts = !blocked;
        }

        internal void ToggleThinking()
        {
            if (modal != null) return;
            thinking = !thinking;
            selected.Clear();
            targetMysteryId = null;
            feedback = null;
            Refresh();
        }

        internal void Back()
        {
            if (modal != null) DismissResult();
            else if (thinking) ToggleThinking();
            else owner.Close();
        }

        internal void ScrollDirectory(int direction)
        {
            if (modal != null || listScroll == null) return;
            float page = listScroll.viewport.rect.height;
            float overflow = listScroll.content.rect.height - page;
            if (overflow > 0f)
                listScroll.verticalNormalizedPosition = Mathf.Clamp01(listScroll.verticalNormalizedPosition - direction * page / overflow);
        }

        private void OnDisable()
        {
            if (journal != null) journal.EntriesChanged -= Refresh;
            if (player != null) player.SetJournalLocked(false);
        }

        private void Build()
        {
            dialogueInput = gameObject.AddComponent<CanvasGroup>();
            var shade = gameObject.AddComponent<Image>();
            shade.color = new Color32(5, 11, 14, 210);
            var root = (RectTransform)transform;
            panel = Box(root, "NotebookFrame", 0, 0, 960, 540);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.pivot = new Vector2(.5f, .5f);
            Resize();
            Art(Box(panel, "Metal", 0, 0, 960, 540), "bg_brushed_metal_960x540");
            Art(Box(panel, "OuterBorder", 0, 0, 960, 540), "frame_master_9s");
            Art(Box(panel, "Header", 18, 17, 924, 45), "header_plate_9s");
            Label(Box(panel, "Title", 32, 18, 335, 44), "现场调查笔记", 23, Ink, TextAlignmentOptions.MidlineLeft);
            roomLabel = Label(Box(panel, "RoomFilterLabel", 508, 25, 175, 29), "", 13, Muted,
                TextAlignmentOptions.MidlineRight);
            Button(panel, 698, 25, 115, 29, "筛选区域", OpenRoomFilter, fontSize: 13);
            Button(panel, 828, 25, 66, 29, "时间线", owner.OpenTimeline);
            Button(panel, 899, 25, 30, 29, "×", owner.Close, playClick: false);
            Art(Box(panel, "DirectoryFrame", 20, 71, 190, 413), "frame_sidebar_9s");
            Art(Box(panel, "ReadingFrame", 219, 71, 481, 413), "frame_content_9s");
            Art(Box(panel, "ThinkingFrame", 709, 71, 231, 413), "frame_think_9s");
            listArea = Box(panel, "Directory", 29, 119, 172, 349);
            bodyArea = Box(panel, "Reading", 236, 86, 446, 381);
            thoughtArea = Box(panel, "Thinking", 725, 86, 200, 381);
            Art(Box(panel, "Footer", 18, 494, 924, 29), "footer_plate_9s");
            Label(Box(panel, "Keyboard", 33, 495, 560, 27), "J 关闭　　Tab 阅读 / 思考　　Esc 返回",
                12, Muted, TextAlignmentOptions.MidlineLeft);
            Button(panel, 779, 498, 149, 21, "通讯回放", () =>
            {
                section = Section.Replays;
                activeId = null;
                Draw(resetList: true, resetBody: true);
            }, fontSize: 12);
        }

        private void OnRectTransformDimensionsChange() => Resize();

        private void Resize()
        {
            if (panel == null) return;
            var bounds = ((RectTransform)transform).rect;
            float scale = Mathf.Min(bounds.width / 960f, bounds.height / 540f);
            panel.localScale = Vector3.one * Mathf.Max(.001f, scale);
        }

        private void OpenRoomFilter()
        {
            if (modal != null) return;
            var rooms = journal.GetClueEntries().Concat(journal.GetVerifiedEntries())
                .Select(item => item.chapterId).Where(id => !string.IsNullOrEmpty(id))
                .Distinct().OrderBy(id => id, StringComparer.Ordinal).Prepend(null).ToArray();
            modal = Box(panel, "RoomFilter", 0, 0, 960, 540);
            modal.gameObject.AddComponent<Image>().color = new Color32(9, 15, 18, 216);
            var frame = Box(modal, "RoomFilterFrame", 270, 94, 420, 352);
            Art(frame, "frame_master_9s");
            Label(Box(frame, "RoomFilterTitle", 20, 15, 270, 34), "按区域筛选线索", 20, Ink);
            Button(frame, 355, 14, 43, 29, "×", DismissResult);
            var slot = Box(frame, "RoomFilterScroll", 20, 56, 380, 276);
            var list = Scroller(slot, 368, Mathf.Max(276, rooms.Length * 38), out _);
            for (int i = 0; i < rooms.Length; i++)
            {
                string room = rooms[i];
                Button(list, 0, i * 38, 363, 34, room ?? "全部区域", () =>
                {
                    roomFilter = room;
                    if (section == Section.Replays || section == Section.Mysteries) section = Section.Clues;
                    activeId = null;
                    DismissResult();
                    Draw(resetList: true, resetBody: true);
                }, room == roomFilter ? "button_selected_9s" : "button_normal_9s");
            }
        }

        private void Refresh() => Draw();

        private void Draw(bool resetList = false, bool resetBody = false)
        {
            float listPosition = resetList || listScroll == null ? 1f : listScroll.verticalNormalizedPosition;
            float bodyPosition = resetBody || bodyScroll == null ? 1f : bodyScroll.verticalNormalizedPosition;
            var rows = Rows().ToArray();
            var active = rows.FirstOrDefault(item => item.Id == activeId) ?? rows.FirstOrDefault();
            activeId = active?.Id;
            ShiftLanguage.Set(roomLabel, roomFilter == null ? "全部区域" : roomFilter);
            DrawDirectory(rows, listPosition);
            DrawBody(active, bodyPosition);
            DrawThoughts();
        }

        private IEnumerable<Item> Rows()
        {
            if (section == Section.Replays)
            {
                var story = P0Story.Current;
                foreach (var cue in new[] { story.introduction }.Concat(story.cues).Append(story.report))
                    if (journal.TryGetDialogue(cue.id, out _))
                        yield return new Item { Id = cue.id, Title = cue.title, Body = "这段通讯已存档。", Source = "通讯回放", Replay = cue };
                yield break;
            }
            if (section != Section.Mysteries)
            {
                var entries = section == Section.Resolved ?
                    journal.GetVerifiedEntries().Where(entry => Thought.IsActiveConclusion(entry.entryId)) :
                    journal.GetClueEntries().Where(entry => mainClues.Contains(entry.entryId) == (section == Section.Clues));
                foreach (var entry in entries.Where(item => roomFilter == null || item.chapterId == roomFilter))
                    yield return new Item { Id = entry.entryId, Title = entry.title, Body = entry.body,
                        Source = entry.chapterId + "  /  " + entry.sourceLabel, Entry = entry };
            }
            if (section == Section.Clues || section == Section.Supplemental) yield break;
            bool resolved = section == Section.Resolved;
            foreach (var mystery in P0Story.Current.mysteries)
            {
                if (!mystery.discoveredBy.Any(journal.HasEntry) || mystery.IsSolved(journal.HasEntry) != resolved) continue;
                string known = string.Join("\n\n", mystery.comparisons.Where(journal.HasEntry)
                    .Select(id => journal.Database.FindById(id)?.body).Where(body => !string.IsNullOrEmpty(body)));
                if (string.IsNullOrEmpty(known)) known = "当前结论仍待查证。";
                if (mystery.id == Thought.ApprovalMystery && !journal.HasEntry("NOTE_F01_REMOTE_SUBMIT"))
                    known += "\n\nF01 保留了批准签名，提交者的信息还需对照审计记录。";
                yield return new Item { Id = mystery.id, Title = mystery.question, Body = known,
                    Source = resolved ? "已解悬疑" : "待查悬疑", Mystery = mystery };
            }
        }

        private void DrawDirectory(Item[] rows, float scroll)
        {
            var tabs = panel.Find("Sections");
            if (tabs != null) Retire(tabs.gameObject);
            var strip = Box(panel, "Sections", 29, 84, 172, 29);
            foreach (Section tab in Enum.GetValues(typeof(Section)))
            {
                if (tab == Section.Replays) continue;
                int i = (int)tab;
                string name = tab switch
                {
                    Section.Clues => "主线",
                    Section.Mysteries => "悬疑",
                    Section.Resolved => "已解",
                    _ => "补充"
                };
                Button(strip, i * 43, 0, 41, 28, name, () =>
                {
                    section = tab;
                    activeId = null;
                    Draw(resetList: true, resetBody: true);
                }, tab == section ? "button_selected_9s" : "button_normal_9s", 13);
            }
            Clear(listArea);
            var viewport = Box(listArea, "Viewport", 0, 0, 172, 349);
            var content = Scroller(viewport, 169, Mathf.Max(349, rows.Length * 40), out listScroll);
            for (int i = 0; i < rows.Length; i++)
            {
                var item = rows[i];
                Button(content, 0, i * 40, 163, 35, item.Title, () =>
                {
                    activeId = item.Id;
                    Draw(resetBody: true);
                }, item.Id == activeId ? "sidebar_row_selected_9s" : "sidebar_row_idle_9s", 13);
            }
            if (rows.Length == 0) Label(Box(content, "Empty", 4, 15, 155, 70),
                section == Section.Clues ? "与事故主线相关的线索会收录在这里。" : "当前没有记录。", 14, Muted);
            SetScroll(listScroll, scroll);
        }

        private void DrawBody(Item active, float scroll)
        {
            Clear(bodyArea);
            bodyScroll = null;
            if (active == null)
            {
                Label(Box(bodyArea, "Empty", 4, 24, 428, 95), "靠近设备，按 F 调查。", 19, Muted);
                return;
            }
            Label(Box(bodyArea, "EntryTitle", 0, 1, 439, 37), active.Title, 22, Ink, TextAlignmentOptions.MidlineLeft);
            Label(Box(bodyArea, "EntrySource", 0, 42, 438, 28), active.Source, 13, Muted);
            var slot = Box(bodyArea, "EntryScroll", 0, 79, 445, 297);
            var content = Scroller(slot, 432, 297, out bodyScroll);
            var label = Label(Box(content, "EntryBody", 0, 0, 429, 1), active.Body, 17, Ink);
            bool hasKeywords = false;
            if (active.Entry != null)
            {
                ShiftLanguage.Set(label, Thought.Highlight(active.Entry, thinking, selected, out var terms));
                hasKeywords = terms.Length > 0;
                if (thinking && hasKeywords)
                {
                    label.raycastTarget = true;
                    label.gameObject.AddComponent<TimelineTextLinks>().Initialize(label, id =>
                    {
                        var selectedTerm = Array.Find(terms, term => term.Id == id);
                        if (selectedTerm != null) Pick(selectedTerm);
                    });
                }
            }
            float height = Mathf.Ceil(label.GetPreferredValues(label.text, 429f, 0f).y) + 12;
            label.rectTransform.sizeDelta = new Vector2(429, height);
            if (active.Entry?.image != null)
            {
                var sprite = active.Entry.image;
                float photoHeight = Mathf.Clamp(391f * sprite.rect.height / sprite.rect.width, 80, 360);
                var photo = Box(content, "Photo", 0, height, 423, photoHeight + 16);
                Art(photo, "frame_evidence_photo_9s");
                var image = Box(photo, "EvidenceImage", 8, 8, 407, photoHeight).gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                height += photoHeight + 16;
            }
            if (active.Replay != null)
            {
                Button(content, 0, height + 8, 205, 32, "播放通讯", () => owner.Chapter?.Replay(active.Replay));
                height += 48;
            }
            if (active.Mystery != null)
            {
                var mystery = active.Mystery;
                bool canTarget = !mystery.IsSolved(journal.HasEntry);
                if (canTarget)
                {
                    Button(content, 0, height + 8, 205, 32, targetMysteryId == mystery.id ? "正在选词" : "用关键词查证", () =>
                    {
                        if (targetMysteryId != mystery.id) selected.Clear();
                        targetMysteryId = mystery.id;
                        thinking = true;
                        feedback = null;
                        Refresh();
                    }, targetMysteryId == mystery.id ? "button_selected_9s" : "button_normal_9s");
                    height += 48;
                }
                var related = journal.GetClueEntries().Where(entry => mystery.related.Contains(entry.entryId)).ToArray();
                Label(Box(content, "Related", 0, height + 9, 429, 22), related.Length == 0 ? "还没有关联线索" : "已取得的关联线索", 13, Muted);
                height += 33;
                foreach (var entry in related)
                {
                    Button(content, 0, height, 420, 29, entry.title, () => ShowEntry(entry.entryId), fontSize: 13);
                    height += 34;
                }
            }
            foreach (var mystery in P0Story.Current.mysteries.Where(item => item.discoveredBy.Any(journal.HasEntry) &&
                         hasKeywords && item.related.Contains(active.Id)))
            {
                string title = mystery.id == DirectoryQuestion && !journal.HasEntry(DirectoryProof)
                    ? "佐证 · 前台目录是否完整？" :
                    mystery.id == "M_F01_SIGNED_COMMANDS" ? "佐证 B 泵与总阀的关闭" : "悬疑 · " + mystery.question;
                Button(content, 0, height + 8, 420, 29, title,
                    () => ShowMystery(mystery.id), fontSize: 13);
                height += 37;
            }
            var sources = Thought.SourcesOf(active.Id).Where(term => journal.HasEntry(term.Note)).ToArray();
            if (sources.Length > 0)
            {
                Label(Box(content, "Sources", 0, height + 9, 429, 22), "依据", 13, Muted);
                height += 33;
                foreach (var term in sources)
                {
                    string title = journal.Database.FindById(term.Note)?.title;
                    Button(content, 0, height, 420, 29, title + "  /  " + term.Text,
                        () => ShowEntry(term.Note), fontSize: 13);
                    height += 34;
                }
            }
            content.sizeDelta = new Vector2(432, Mathf.Max(297, height));
            SetScroll(bodyScroll, scroll);
        }

        private void DrawThoughts()
        {
            float position = thoughtScroll == null ? 1f : thoughtScroll.verticalNormalizedPosition;
            Clear(thoughtArea);
            thoughtScroll = null;
            Button(thoughtArea, 0, 0, 200, 34, thinking ? "思考模式  ·  Tab 返回阅读" : "进入思考模式  ·  Tab",
                ToggleThinking, thinking ? "mode_tab_think_9s" : "mode_tab_read_9s", 14);
            if (!thinking)
            {
                Label(Box(thoughtArea, "Help", 4, 54, 192, 125), "思考时可点选正文里的关键词，跨笔记组合线索。\n\n选好后可回忆、推理或佐证。", 14, Muted);
                return;
            }
            const int slotHeight = 34;
            const int viewportHeight = 136;
            int slots = Mathf.Clamp(selected.Count + 1, 4, Thought.MaxTerms);
            var viewport = Box(thoughtArea, "KeywordSlots", 0, 44, 200, viewportHeight);
            var terms = Scroller(viewport, 200, slots * slotHeight, out thoughtScroll);
            for (int i = 0; i < slots; i++)
            {
                var term = i < selected.Count ? selected[i] : null;
                Button(terms, 0, i * slotHeight, 200, 29, term?.Text ?? "选择一个关键词",
                    term == null ? null : () => Pick(term),
                    term == null ? "evidence_slot_empty_9s" : "evidence_slot_filled_9s", 14);
            }
            SetScroll(thoughtScroll, position);
            var target = Array.Find(P0Story.Current.mysteries, mystery => mystery.id == targetMysteryId);
            if (target == null)
                Label(Box(thoughtArea, "ChallengeTarget", 4, 185, 193, 26), "每条笔记可选一个关键词", 13, Muted);
            else
            {
                Button(thoughtArea, 2, 182, 164, 29, target.question, () => ShowMystery(target.id),
                    "button_selected_9s", 12);
                Button(thoughtArea, 171, 182, 27, 29, "×", () =>
                {
                    targetMysteryId = null;
                    feedback = null;
                    DrawThoughts();
                }, fontSize: 12);
            }
            Button(thoughtArea, 0, 215, 200, 36, "回忆", () => Apply(Thought.Action.Recall), icon: "icon_recall");
            Button(thoughtArea, 0, 255, 200, 36, "推理", () => Apply(Thought.Action.Infer), icon: "icon_infer");
            Button(thoughtArea, 0, 295, 200, 36, "佐证", () => Apply(Thought.Action.Challenge), icon: "icon_challenge");
            Label(Box(thoughtArea, "Feedback", 4, 336, 192, 43), feedback ?? "点击已选的词可以移除。", 13,
                feedback == null ? Muted : Warning);
        }

        private void Pick(Thought.Term term)
        {
            feedback = null;
            bool showLatest = false;
            if (selected.RemoveAll(item => item.Id == term.Id) == 0)
            {
                int fromSameNote = selected.FindIndex(item => item.Note == term.Note);
                if (fromSameNote >= 0) selected[fromSameNote] = term;
                else if (selected.Count >= Thought.MaxTerms) feedback = "选择已满。先移除一个关键词。";
                else
                {
                    selected.Add(term);
                    showLatest = selected.Count > 4;
                }
            }
            Refresh();
            if (showLatest && thoughtScroll != null) SetScroll(thoughtScroll, 0f);
        }

        private void Apply(Thought.Action action)
        {
            var result = Thought.TryApply(journal, action, selected, targetMysteryId, out var entry);
            if (result != Thought.Result.Success)
            {
                feedback = result switch
                {
                    Thought.Result.MissingEvidence => "先在正文里选择相关关键词。",
                    Thought.Result.MissingTarget => "在「悬疑」打开对应问题，再选择用关键词查证。",
                    _ => "这组关键词不能支持这个判断。"
                };
                DrawThoughts();
                return;
            }
            selected.Clear();
            targetMysteryId = null;
            feedback = null;
            Refresh();
            modal = Box(panel, "ThoughtResult", 0, 0, 960, 540);
            var cover = modal.gameObject.AddComponent<Image>();
            cover.color = new Color32(9, 15, 18, 216);
            var frame = Box(modal, "ResultFrame", 235, 151, 490, 238);
            Art(frame, action == Thought.Action.Challenge ? "frame_refuted_9s" : "frame_memory_result_9s");
            Label(Box(frame, "ResultTitle", 23, 21, 446, 37), entry.title, 21, Ink);
            var lines = Array.Find(P0Story.Current.inferences, rule => rule.id == entry.entryId)?.onVerified;
            string message = lines?.Length > 0 ? "主角\n" + string.Join("\n", lines) : entry.body;
            var text = Label(Box(frame, "ResultText", 23, 68, 444, 115), message, 17, Ink);
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = 17;
            Button(frame, 348, 185, 118, 32, "继续调查", DismissResult);
        }

        private void DismissResult()
        {
            if (modal == null) return;
            Retire(modal.gameObject);
            modal = null;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = P0Panel.Rect(parent, name, 0, 1, 0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private Image Art(RectTransform rect, string name, bool clicks = false)
        {
            if (!sprites.TryGetValue(name, out var sprite))
                sprites.Add(name, sprite = Resources.Load<Sprite>(ArtRoot + name));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1;
            image.raycastTarget = clicks;
            return image;
        }

        private TMP_Text Label(RectTransform rect, string value, int size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (owner.WorkspaceFont != null) label.font = owner.WorkspaceFont;
            ShiftLanguage.Set(label, value);
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        private void Button(Transform parent, float x, float y, float w, float h, string label, Action click,
            string sprite = "button_normal_9s", int fontSize = 15, string icon = null, bool playClick = true)
        {
            var rect = Box(parent, label, x, y, w, h);
            var art = Art(rect, sprite, click != null);
            if (icon != null) Art(Box(rect, "Icon", 10, 10, 16, 16), icon);
            var text = Label(Box(rect, "Label", 5, 0, w - 10, h), label, fontSize, Ink, TextAlignmentOptions.Center);
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (ShiftLanguage.English)
            {
                text.enableAutoSizing = true;
                text.fontSizeMin = Mathf.Min(9, fontSize);
                text.fontSizeMax = fontSize;
            }
            if (click == null) return;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (playClick) ExplorationAudio.Play(ExplorationSound.NotebookClick);
                click();
            });
        }

        private static RectTransform Scroller(RectTransform viewport, float width, float height, out ScrollRect scroll)
        {
            viewport.gameObject.AddComponent<RectMask2D>();
            var target = viewport.gameObject.AddComponent<Image>();
            target.color = Color.clear;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = Box(viewport, "Content", 0, 0, width, height);
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 34;
            return scroll.content;
        }

        private static void SetScroll(ScrollRect scroll, float position)
        {
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(position);
        }

        private static void Clear(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                Retire(root.GetChild(i).gameObject);
        }

        private static void Retire(GameObject item)
        {
            item.SetActive(false);
            item.transform.SetParent(null, false);
            Destroy(item);
        }
    }
}
