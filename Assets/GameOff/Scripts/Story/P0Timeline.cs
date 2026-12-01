using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using GameOff;
using Shift.F06;
using SHIFT.Journal;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.Investigation
{
    public sealed class P0Timeline : MonoBehaviour
    {
        private const string ResourceRoot = "Story/Timeline/";
        private const float RowHeight = 156f;
        private const float TrackPadding = 16f;
        private static readonly Color Ink = new Color32(23, 49, 76, 255);
        private static readonly Color Muted = new Color32(54, 81, 111, 255);
        private static readonly Color Active = new Color32(12, 91, 143, 255);
        private static readonly Color SelectedCard = new Color32(191, 231, 255, 255);
        private static readonly Regex TermPattern = new(@"\[\[term:([A-Za-z0-9_-]+)\|([^\]]+)\]\]");

        [SerializeField] private TimelineDatabase database;
        [SerializeField] private RectTransform rowPrefab, nodePrefab, cardPrefab, detailPrefab;

        private sealed class Row
        {
            public P0Story.Event Event;
            public TimelineDatabase.Entry Entry;
            public TimelineCinematicReplay.EventReplay Replay;
            public string BriefTitle, BriefBody;
            public readonly List<P0Story.Evidence> Evidence = new();
            public Image Node, Card;
            public TMP_Text Time;
            public RectTransform Rect;
            public bool Locked => Evidence.Count == 0 && BriefTitle == null;
            public bool CanRewind => !Locked && Replay != null;
            public string DetailTime => Evidence.Count > 0 && Evidence.All(item => item.thoughtResult)
                ? Event.MinuteTimestamp : Event.Timestamp;
            public string Title => Locked ? "记录待发现" : Evidence.Count == 0 ? BriefTitle :
                string.IsNullOrEmpty(Entry?.title) ? Evidence[0].title : Entry.title;
            public string Subtitle => Locked ? "调查后可读取" : Evidence.Count == 0 ? (CanRewind ? "可感知回溯" : "开场简报") :
                string.IsNullOrEmpty(Entry?.subtitle) ? string.Join(" / ", Evidence.Select(e => e.room).Distinct()) : Entry.subtitle;
            public string IconPath => Locked ? "Icons/icon_lock" : Evidence.Count == 0 ? "Icons/icon_journal" :
                Entry?.iconPath ?? "Icons/icon_evidence";
        }

        private JournalUIController view;
        private JournalService journal;
        private PlayerMoveRight player;
        private PlayerShiftState shift;
        private TMP_FontAsset font;
        private RectTransform board, listContent, listViewport, detailOverlay, detailFrame, detailContent, detailViewport;
        private ScrollRect listScroll, detailScroll;
        private TMP_Text detailTitle, detailMeta, detailBody, rewindLabel, status, empty;
        private Button rewindButton;
        private Image detailIcon;
        private Sprite rail, node, focusedNode, rewindNode, lockedNode, leftCard, rightCard;
        private readonly List<Row> rows = new();
        private readonly Dictionary<string, TimelineTextActionRequest> links = new();
        private readonly Dictionary<string, Sprite> sprites = new();
        private Row selected;
        private int openedFrame;
        private bool introducing;
        internal bool BlocksNavigation => introducing || Time.frameCount == openedFrame || TimelineCinematicReplay.IsPlaying;
        private float measuredBodyWidth;

        internal static bool AllEventsKnown(TimelineDatabase database, JournalService journal)
        {
            var events = InvestigationEvents(database).ToArray();
            return events.Length > 0 && events.All(group => group.Any(item => journal.HasEntry(item.id)));
        }

        internal static IEnumerable<IGrouping<string, P0Story.Evidence>> InvestigationEvents(TimelineDatabase database) =>
            P0Story.Current.evidence.Where(item => P0Story.ShowsInTimeline(item) &&
                database != null && database.ShowsEvent(item.eventId)).GroupBy(item => item.eventId);

        internal static void Open(JournalUIController view, JournalService journal, PlayerMoveRight player,
            string focusedEventId = null)
        {
            var template = Resources.Load<GameObject>(ResourceRoot + "Prefabs/TimelineUIRoot")?.GetComponent<P0Timeline>();
            if (template == null)
            {
                Debug.LogError("Missing TimelineUIRoot prefab.");
                return;
            }
            view.Close();
            Instantiate(template).Initialize(view, journal, player, focusedEventId);
        }

        private void Initialize(JournalUIController notebook, JournalService store, PlayerMoveRight movement, string focusedEventId)
        {
            view = notebook;
            journal = store;
            player = movement;
            font = view.WorkspaceFont;
            shift = player != null ? player.GetComponent<PlayerShiftState>() : null;
            openedFrame = Time.frameCount;

            rail = Sprite("Axis/axis_double_rail_unit");
            node = Sprite("Nodes/node_normal");
            focusedNode = Sprite("Nodes/node_focus_cyan");
            rewindNode = Sprite("Nodes/node_rewind_gold");
            lockedNode = Sprite("Nodes/node_locked");
            leftCard = Sprite("Cards/event_card_left_blank");
            rightCard = Sprite("Cards/event_card_right_blank");

            Build((RectTransform)transform);
            view.SetTimeline(this);
            RefreshRecords();
            journal.EntriesChanged += RefreshRecords;
            if (player != null) player.SetTimelineLocked(true);
            if (shift != null) shift.TryHandleRewindInWorkspace = RequestRewind;
            if (!string.IsNullOrEmpty(focusedEventId))
            {
                var row = rows.Find(item => item.Event.id == focusedEventId && !item.Locked);
                if (row != null && Select(row, notify: false))
                {
                    Canvas.ForceUpdateCanvases();
                    ScrollIntoView(row);
                }
            }
            TimelineRequests.Opened();
            PresentIntroduction();
        }

        private void PresentIntroduction()
        {
            var cue = P0Story.Current.timelineIntroduction;
            if (cue?.lines == null || journal.TryGetDialogue(cue.id, out _)) return;

            var portrait = player != null ? player.GetComponent<SpriteRenderer>()?.sprite : null;
            var navigation = board.gameObject.AddComponent<CanvasGroup>();
            introducing = view.PlayHistoricalSpeech(
                cue.lines.Select(line => line.text).ToArray(),
                cue.lines.Select(line => line.speaker).ToArray(),
                cue.lines.Select(_ => portrait).ToArray(),
                (RectTransform)transform, null, null, () =>
                {
                    introducing = false;
                    openedFrame = Time.frameCount;
                    navigation.interactable = navigation.blocksRaycasts = true;
                });
            if (!introducing) return;
            navigation.interactable = navigation.blocksRaycasts = false;
            journal.ArchiveDialogues(new[] { new StoryDialogueRecord { id = cue.id } });
        }

        public void Close()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (introducing && view != null) view.EndObservation();
            if (view != null && view.Timeline == this) view.SetTimeline(null);
            if (journal != null) journal.EntriesChanged -= RefreshRecords;
            if (player != null) player.SetTimelineLocked(false);
            if (shift != null && shift.TryHandleRewindInWorkspace == RequestRewind)
                shift.TryHandleRewindInWorkspace = null;
        }

        // The journal owns discovery. External systems can sync after granting an existing evidence ID.
        public bool UnlockNode(string eventId)
        {
            if (journal == null || database?.ShowsEvent(eventId) == false) return false;
            if (rows.Any(row => row.Event.id == eventId && !row.Locked)) return true;
            if (!P0Story.Current.evidence.Any(item => item.eventId == eventId &&
                P0Story.ShowsInTimeline(item) && journal.HasEntry(item.id))) return false;
            RefreshRecords();
            return rows.Any(row => row.Event.id == eventId && !row.Locked);
        }

        private void Update()
        {
            if (BlocksNavigation) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Back();
                return;
            }
            if (Input.GetKeyDown(KeyCode.J))
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.R)) ShiftIntoRewind();
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) OpenSelected();
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) Step(-1);
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) Step(1);
        }

        private void LateUpdate()
        {
            if (detailOverlay != null && detailOverlay.gameObject.activeSelf &&
                !Mathf.Approximately(measuredBodyWidth, detailViewport.rect.width)) SetDetailHeight();
        }

        private void Step(int direction)
        {
            int index = selected == null ? (direction > 0 ? 0 : rows.Count - 1) : rows.IndexOf(selected) + direction;
            for (; index >= 0 && index < rows.Count; index += direction)
            {
                if (rows[index].Locked) continue;
                Select(rows[index]);
                ScrollIntoView(rows[index]);
                return;
            }
        }

        private void ScrollIntoView(Row row)
        {
            float range = listContent.rect.height - listViewport.rect.height;
            if (range <= 0) return;
            float top = listContent.anchoredPosition.y;
            float rowTop = TrackPadding + rows.IndexOf(row) * RowHeight;
            float rowBottom = rowTop + RowHeight;
            if (rowTop < top) top = rowTop;
            else if (rowBottom > top + listViewport.rect.height) top = rowBottom - listViewport.rect.height;
            else return;
            listScroll.StopMovement();
            listScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(top / range);
        }

        private void Build(RectTransform root)
        {
            board = P0Panel.Rect(root, "TimelineSurface", 0, 0, 1, 1);
            var titlePlate = P0Panel.Rect(board, "TitlePlate", .026f, .835f, .357f, .97f);
            Art(titlePlate, Sprite("Chrome/header_main_title_plate"));
            Label(titlePlate, "Title", "脑内时间线", .246f, .25f, .82f, .70f, 36, Ink);
            var tag = P0Panel.Rect(board, "HeaderTag", .708f, .885f, .913f, .963f);
            Art(tag, Sprite("Chrome/header_right_tag"));
            Label(tag, "Tag", "白岬核电站 · 事故档案", .08f, .22f, .92f, .79f, 24, Muted, TextAlignmentOptions.Center);
            var close = P0Panel.Rect(board, "CloseTimeline", .922f, .889f, .964f, .96f);
            Button(Art(close, Sprite("Icons/button_close"), true), Close);

            var listArea = P0Panel.Rect(board, "TimelineScroll", .055f, .166f, .945f, .845f);
            listScroll = MakeScroll(listArea, out listViewport, out listContent);
            empty = Label(listArea, "EmptyTimeline", "调查取得的记录会出现在这里。", .14f, .35f, .86f, .62f,
                30, Muted, TextAlignmentOptions.Center);

            var footer = P0Panel.Rect(board, "Footer", .145f, .026f, .855f, .133f);
            Art(footer, Sprite("Chrome/footer_shortcut_strip"));
            var keys = Fit(footer, "ShortcutLabels", 1150f / 157f);
            Shortcut(keys, .237f, "W/S", "选择");
            Shortcut(keys, .399f, "Enter", "详情");
            Shortcut(keys, .556f, "R", "回溯");
            Shortcut(keys, .716f, "Esc", "返回");
            var feedback = P0Panel.Rect(board, "Feedback", .331f, .12f, .669f, .159f);
            F06ProgrammingStyle.Image(feedback, new Color32(232, 246, 255, 238));
            status = Label(feedback, "TimelineStatus", "选择事件进行感知回溯",
                .022f, .08f, .978f, .92f, 22, Ink, TextAlignmentOptions.Center);

            BuildDetail();
        }

        private void Shortcut(RectTransform strip, float x, string key, string action)
        {
            Label(strip, "Key_" + key, key, x - .027f, .345f, x + .027f, .631f, 17, Ink, TextAlignmentOptions.Center);
            Label(strip, "Action_" + key, action, x + .038f, .345f, x + .116f, .631f, 19, Ink);
        }

        private void BuildDetail()
        {
            detailOverlay = P0Panel.Rect(board, "DetailOverlay", 0, 0, 1, 1);
            F06ProgrammingStyle.Image(detailOverlay, new Color32(29, 52, 76, 32), true);
            detailFrame = Instantiate(detailPrefab, detailOverlay, false);
            detailFrame.name = "TimelineDetailPanel";
            var aspect = detailFrame.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = 1180f / 915f;
            // The fitter needs a slot to keep artwork and its input targets in the same proportions.
            var slot = P0Panel.Rect(detailOverlay, "DetailSlot", .53f, .15f, .954f, .833f);
            detailFrame.SetParent(slot, false);

            detailTitle = Label(detailFrame, "DetailTitle", "", .321f, .799f, .785f, .869f, 29, Ink);
            detailTitle.enableWordWrapping = false;
            detailTitle.overflowMode = TextOverflowModes.Ellipsis;
            detailMeta = Label(detailFrame, "DetailMeta", "", .325f, .717f, .783f, .77f, 19, Muted);
            detailIcon = Art(P0Panel.Rect(detailFrame, "DetailIcon", .202f, .771f, .275f, .866f), null);
            var minimize = P0Panel.Rect(detailFrame, "CloseDetail", .866f, .847f, .935f, .934f);
            Button(F06ProgrammingStyle.Image(minimize, Color.clear, true), HideDetail);

            var detailArea = P0Panel.Rect(detailFrame, "BodyScroll", .077f, .328f, .923f, .687f);
            detailScroll = MakeScroll(detailArea, out detailViewport, out detailContent);
            detailBody = F06ProgrammingStyle.Label(
                P0Panel.Rect(detailContent, "TimelineInteractiveText", .014f, 0, .986f, 1),
                font, "", 27, Ink, TextAlignmentOptions.TopLeft);
            detailBody.raycastTarget = true;
            detailBody.enableWordWrapping = true;
            detailBody.overflowMode = TextOverflowModes.Overflow;
            detailBody.lineSpacing = 9;
            detailBody.gameObject.AddComponent<TimelineTextLinks>().Initialize(detailBody, OpenTextAction);

            var back = P0Panel.Rect(detailFrame, "Back", .109f, .152f, .486f, .249f);
            Label(back, "Text", "Esc  返回时间线", 0, 0, 1, 1, 23, Ink, TextAlignmentOptions.Center);
            Button(F06ProgrammingStyle.Image(back, Color.clear, true), HideDetail);
            var rewind = P0Panel.Rect(detailFrame, "Rewind", .516f, .152f, .889f, .249f);
            rewindLabel = Label(rewind, "Text", "R  感知回溯", 0, 0, 1, 1, 23, Ink, TextAlignmentOptions.Center);
            rewindButton = Button(F06ProgrammingStyle.Image(rewind, Color.clear, true), ShiftIntoRewind);

            // Feedback stays visible and its graphics do not receive pointer input.
            status.transform.parent.SetAsLastSibling();
            ResizeDetailSlot();
            detailOverlay.gameObject.SetActive(false);
        }

        private void RefreshRecords()
        {
            string previous = selected?.Event.id;
            float scrollPosition = listScroll.verticalNormalizedPosition;
            var story = P0Story.Current;
            var byEvent = new Dictionary<string, Row>();
            Row GetRow(string id)
            {
                if (database?.ShowsEvent(id) == false) return null;
                if (byEvent.TryGetValue(id, out var existing)) return existing;
                var item = story.GetEvent(id);
                if (item == null) return null;
                var row = new Row { Event = item };
                byEvent.Add(id, row);
                return row;
            }

            if (database != null && database.entries != null)
                foreach (var entry in database.entries)
                {
                    var row = GetRow(entry.eventId);
                    if (row != null) row.Entry = entry;
                }

            void AddBrief(string id, string title, string body)
            {
                var row = GetRow(id);
                if (row == null) return;
                row.BriefTitle = title;
                row.BriefBody = body;
            }

            if (journal.TryGetDialogue(story.introduction.id, out _))
            {
                AddBrief("eko_approval", "事故简报 · 注水指令获批",
                    "开场简报提到，值班操作员艾寇批准了一条异常注水指令。原始审批记录仍需到现场核对。");
                AddBrief("disaster", "事故简报 · 反应堆事故",
                    "按开场简报，反应堆事故发生在该指令获批后不到五分钟。");
            }
            foreach (var evidence in story.evidence)
                if (P0Story.ShowsInTimeline(evidence) && journal.HasEntry(evidence.id))
                    GetRow(evidence.eventId)?.Evidence.Add(evidence);

            foreach (var replay in TimelineCinematicReplay.Events)
            {
                if (!replay.IsAvailable(journal)) continue;
                var row = GetRow(replay.eventId);
                if (row == null) continue;
                row.Replay = replay;
                if (string.IsNullOrEmpty(row.BriefTitle) && !string.IsNullOrEmpty(replay.briefTitle))
                    AddBrief(replay.eventId, replay.briefTitle, replay.briefBody);
            }

            foreach (Transform child in listContent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            rows.Clear();
            rows.AddRange(byEvent.Values.Where(row => !row.Locked || database != null && database.showLockedNodes)
                .OrderBy(row => row.Event.ElapsedSeconds).ThenBy(row => row.Event.id, StringComparer.Ordinal));
            empty.gameObject.SetActive(rows.Count == 0);
            listContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows.Count * RowHeight + TrackPadding * 2f);
            if (rows.Count > 0)
            {
                for (int i = 0; i <= rows.Count; i++)
                {
                    var piece = TopRect(listContent, "Rail_" + i, .5f, .5f,
                        TrackPadding + (i - .5f) * RowHeight, RowHeight);
                    piece.sizeDelta = new Vector2(72, RowHeight);
                    Art(piece, rail);
                }
                for (int index = 0; index < rows.Count; index++) BuildRow(rows[index], index);
            }
            selected = rows.Find(row => row.Event.id == previous && !row.Locked);
            UpdateSelection();
            if (detailOverlay.gameObject.activeSelf)
            {
                if (selected == null) HideDetail();
                else PresentDetail();
            }
            listScroll.verticalNormalizedPosition = previous == null ? 1f : scrollPosition;
        }

        private void BuildRow(Row row, int index)
        {
            var line = Instantiate(rowPrefab, listContent, false);
            line.name = row.Event.id;
            PlaceAtTop(line, 0, 1, TrackPadding + index * RowHeight, RowHeight);
            row.Rect = line;
            bool left = row.Entry?.side switch
            {
                TimelineDatabase.CardSide.Left => true,
                TimelineDatabase.CardSide.Right => false,
                _ => (index & 1) == 0
            };
            var arm = (RectTransform)line.Find("Branch");
            Place(arm, left ? .446f : .497f, .39f, left ? .503f : .554f, .61f);
            if (!left) arm.localScale = new Vector3(-1f, 1f, 1f);

            var tile = Instantiate(cardPrefab, line, false);
            tile.name = "EventCard";
            Place(tile, left ? .174f : .54f, .152f, left ? .46f : .826f, .848f);
            row.Card = tile.GetComponent<Image>();
            row.Card.sprite = left ? leftCard : rightCard;
            // Keep labels aligned to the art even while the card is aspect-fitted on a narrower screen.
            var inner = Fit(tile, "CardContent", 1160f / 277f);

            TMP_Text title = Label(inner, "EventTitle", row.Title, left ? .254f : .182f, .475f,
                left ? .815f : .754f, .837f, 30, row.Locked ? Muted : Ink);
            title.enableWordWrapping = false;
            title.overflowMode = TextOverflowModes.Ellipsis;
            Label(inner, "EventSubtitle", row.Subtitle, left ? .254f : .182f, .16f, left ? .815f : .754f,
                .468f, 22, Muted);
            Art(P0Panel.Rect(inner, "EventIcon", left ? .096f : .810f, .238f, left ? .19f : .905f, .774f),
                Sprite(row.IconPath));

            var marker = Instantiate(nodePrefab, line, false);
            marker.name = "EventNode";
            Place(marker, .5f, .5f, .5f, .5f);
            marker.sizeDelta = new Vector2(90, 90);
            row.Node = marker.GetComponent<Image>();

            var badge = P0Panel.Rect(line, "TimeBadge", left ? .554f : .336f, .32f, left ? .664f : .446f, .68f);
            Art(badge, Sprite("Cards/time_badge_empty"));
            var clock = Fit(badge, "ClockFace", 328f / 111f);
            string time = row.Locked ? "??:??" : row.Event.MinuteTimestamp;
            row.Time = Label(clock, "EventTimestamp", time, .188f, .10f, .812f, .9f, 22, Ink, TextAlignmentOptions.Center);
            row.Time.enableWordWrapping = false;
            Button(row.Node, () => Select(row));
            Button(row.Card, () =>
            {
                if (Select(row)) OpenSelected();
            });
            if (!row.Locked)
            {
                row.Node.gameObject.AddComponent<TimelineHover>()
                    .Initialize(hover => SetAppearance(row, hover));
                row.Card.gameObject.AddComponent<TimelineHover>()
                    .Initialize(hover => SetAppearance(row, hover));
            }
        }

        private bool Select(Row row, bool notify = true)
        {
            if (row.Locked)
            {
                selected = null;
                UpdateSelection();
                SetStatus("这个节点需要先取得对应的调查记录。");
                return false;
            }
            bool changed = selected != row;
            selected = row;
            UpdateSelection();
            if (detailOverlay.gameObject.activeSelf) PresentDetail();
            SetStatus(row.DetailTime + "　" + row.Title + (row.CanRewind ? "　｜　R 感知回溯" : ""));
            if (changed && notify) TimelineRequests.Select(row.Event.id);
            return true;
        }

        private void UpdateSelection()
        {
            foreach (var row in rows) SetAppearance(row, false);
        }

        private void SetAppearance(Row row, bool hovered)
        {
            bool active = row == selected;
            row.Node.sprite = row.Locked ? lockedNode : active && row.CanRewind ? rewindNode :
                active || hovered ? focusedNode : node;
            row.Card.color = row.Locked ? new Color32(189, 204, 224, 255) :
                active ? SelectedCard : hovered ? new Color32(218, 242, 255, 255) : Color.white;
            row.Time.color = active ? Active : Muted;
        }

        private void OpenSelected()
        {
            if (selected == null)
            {
                SetStatus("请先选中一个已解锁的节点。");
                return;
            }
            detailOverlay.gameObject.SetActive(true);
            PresentDetail();
        }

        private void PresentDetail()
        {
            ShiftLanguage.Set(detailTitle, selected.Title);
            ShiftLanguage.Set(detailMeta, selected.DetailTime + "　" + selected.Event.location);
            detailIcon.sprite = Sprite(selected.IconPath);
            links.Clear();
            var body = new StringBuilder();
            if (selected.Evidence.Count == 0) body.Append(Escape(ShiftLanguage.Read(selected.BriefBody)));
            foreach (var item in selected.Evidence)
            {
                if (body.Length > 0) body.AppendLine().AppendLine();
                body.Append("<b>").Append(Escape(ShiftLanguage.Read(item.title))).AppendLine("</b>")
                    .Append(RenderEvidence(item));
            }
            ShiftLanguage.Set(detailBody, body.ToString());
            SetDetailHeight();
            detailScroll.StopMovement();
            detailScroll.verticalNormalizedPosition = 1f;
            rewindButton.interactable = selected.CanRewind;
            ShiftLanguage.Set(rewindLabel, selected.CanRewind ? "R  感知回溯" : "无可回溯的影像");
            rewindLabel.color = selected.CanRewind ? Active : Muted;
        }

        private string RenderEvidence(P0Story.Evidence item)
        {
            var entry = selected.Entry;
            if (entry?.markupEvidence != item.id || string.IsNullOrEmpty(entry.detailMarkup))
                return Escape(ShiftLanguage.Read(item.body));
            return TermPattern.Replace(Escape(ShiftLanguage.Read(entry.detailMarkup)), match =>
            {
                string termId = match.Groups[1].Value;
                string label = match.Groups[2].Value;
                var term = entry.terms?.FirstOrDefault(candidate => candidate.enabled && candidate.id == termId);
                if (term == null) return label;
                links[termId] = new TimelineTextActionRequest(item.eventId, item.id, termId);
                return $"<link=\"{termId}\"><color=#1664A3><u>{label}</u></color></link>";
            });
        }

        private void Back()
        {
            if (detailOverlay.gameObject.activeSelf) HideDetail();
            else Close();
        }

        private void HideDetail() => detailOverlay.gameObject.SetActive(false);

        private void OnRectTransformDimensionsChange()
        {
            if (detailFrame == null) return;
            ResizeDetailSlot();
            if (detailOverlay.gameObject.activeSelf) SetDetailHeight();
        }

        private void ResizeDetailSlot()
        {
            bool narrow = board.rect.height > 0 && board.rect.width / board.rect.height < 1.55f;
            Place((RectTransform)detailFrame.parent, narrow ? .085f : .53f, .15f, narrow ? .915f : .954f, .833f);
        }

        private void SetDetailHeight()
        {
            measuredBodyWidth = detailViewport.rect.width;
            float width = measuredBodyWidth * .972f;
            if (width <= 1) return;
            float needed = detailBody.GetPreferredValues(detailBody.text, width, 0).y;
            detailContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(detailViewport.rect.height, needed + 14f));
        }

        private void OpenTextAction(string linkId)
        {
            if (!links.TryGetValue(linkId, out var request)) return;
            var term = selected.Entry.terms.FirstOrDefault(candidate => candidate.id == request.TermId);
            SetStatus(term != null && !string.IsNullOrEmpty(term.label) ? $"已选词条「{term.label}」" : "已选中正文词条。");
            Debug.Log($"[Timeline] Term {request.EventId}/{request.TermId}");
            TimelineRequests.Send(request);
        }

        private bool CanStartRewind()
        {
            if (introducing || TimelineCinematicReplay.IsPlaying) return false;
            if (selected == null) SetStatus("请先选择一个已解锁的时间节点。");
            else if (!selected.CanRewind) SetStatus("此事件暂无可回溯的影像。");
            else if (shift == null || shift.SelectionLocked) SetStatus("当前无法进行感知回溯。");
            else return true;
            return false;
        }

        private void ShiftIntoRewind()
        {
            if (!CanStartRewind()) return;
            // The shortcut and detail button share the same gear transition.
            if (shift.TrySelectSilently(ShiftGear.N)) shift.TrySelect(ShiftGear.R);
        }

        private bool RequestRewind()
        {
            if (!isActiveAndEnabled) return false;
            if (CanStartRewind())
            {
                var item = selected.Event;
                var replay = selected.Replay;
                var request = new TimelineRewindRequest(item.id, item.Timestamp, item.ElapsedSeconds, replay.targetId);
                if (TimelineCinematicReplay.TryStart(replay, request, view, journal, player, shift, Close))
                {
                    TimelineRequests.Send(request);
                    return true;
                }
                SetStatus("暂时无法播放此事件。");
            }
            if (shift != null && shift.CurrentGear == ShiftGear.R) shift.TrySelectSilently(ShiftGear.N);
            return true;
        }

        private void SetStatus(string message) => ShiftLanguage.Set(status, message);
        private static string Escape(string value) => value.Replace("<", "＜").Replace(">", "＞");

        private Sprite Sprite(string path)
        {
            if (!sprites.TryGetValue(path, out var sprite))
            {
                sprite = Resources.Load<Sprite>(ResourceRoot + path);
                sprites.Add(path, sprite);
            }
            return sprite;
        }

        private TMP_Text Label(Transform parent, string name, string value, float x0, float y0, float x1, float y1,
            int size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var label = P0Panel.Text(parent, font, value, x0, y0, x1, y1, size);
            label.name = name;
            label.color = color;
            label.alignment = align;
            return label;
        }

        private static Image Art(RectTransform rect, Sprite sprite, bool hit = false)
        {
            var image = F06ProgrammingStyle.Image(rect, Color.white, hit);
            image.sprite = sprite;
            image.preserveAspect = true;
            return image;
        }

        private static RectTransform Fit(Transform parent, string name, float aspect)
        {
            var rect = P0Panel.Rect(parent, name, 0, 0, 1, 1);
            var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = aspect;
            return rect;
        }

        private Button Button(Image image, Action onClick)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick.Invoke);
            return button;
        }

        private static ScrollRect MakeScroll(RectTransform area, out RectTransform viewport, out RectTransform content)
        {
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            viewport = P0Panel.Rect(area, "Viewport", 0, 0, 1, 1);
            F06ProgrammingStyle.Image(viewport, Color.clear, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = P0Panel.Rect(viewport, "Content", 0, 1, 1, 1);
            content.pivot = new Vector2(.5f, 1f);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;
            return scroll;
        }

        private static void Place(RectTransform rect, float x0, float y0, float x1, float y1)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform TopRect(Transform parent, string name, float x0, float x1, float top, float height)
        {
            var rect = P0Panel.Rect(parent, name, x0, 1, x1, 1);
            PlaceAtTop(rect, x0, x1, top, height);
            return rect;
        }

        private static void PlaceAtTop(RectTransform rect, float x0, float x1, float top, float height)
        {
            rect.anchorMin = new Vector2(x0, 1);
            rect.anchorMax = new Vector2(x1, 1);
            rect.offsetMin = new Vector2(0, -top - height);
            rect.offsetMax = new Vector2(0, -top);
        }
    }
}

