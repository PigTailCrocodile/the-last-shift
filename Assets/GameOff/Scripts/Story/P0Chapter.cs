using System;
using System.Linq;
using GameOff;
using GameOff.Menus;
using SHIFT.Journal;
using Shift.F06;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Shift.Investigation
{
    internal sealed class P0Chapter : MonoBehaviour
    {
        private JournalUIController view;
        private JournalService journal;
        private PlayerMoveRight player;
        private SpriteRenderer playerSprite;
        private P0Navigation navigation;
        private P0MissionGuide missions;
        private P0CaseReview caseReview;
        private RepairableDistributionBox f06Power;
        private RectTransform hud, map, controls, timelineNotice;
        private TMP_Text progressText, targetText, hintText, notice;
        private Button resumeReview;
        private float noticeUntil, timelineNoticeUntil;
        private bool reportInProgress, timelineNoticePending;

        internal bool CanReport => journal != null && !reportInProgress && !caseReview.EndingSeen &&
            !journal.TryGetDialogue(P0Story.Current.report.id, out _) && HasAll(P0Story.Current.report.requires);
        internal P0Story.Quest Goal => missions.Current;
        internal P0Story.Quest BackendStep => missions.NextBackendStep;
        internal bool IsRobotProgrammingOpen => ScratchWorkbench.AnyOpen;
        internal bool IsPlayerRecovering => player != null && player.IsRecoveringFromRadiation;
        internal bool IsReturning => caseReview != null && caseReview.IsReturning;
        internal void Initialize(JournalUIController notebook, JournalService store, RectTransform host)
        {
            view = notebook;
            journal = store;
            player = FindObjectOfType<PlayerMoveRight>();
            if (player != null) playerSprite = player.GetComponent<SpriteRenderer>();
            navigation = new P0Navigation();
            missions = new P0MissionGuide(P0Story.Current,
                Resources.Load<TimelineDatabase>("Story/Timeline/TimelineDatabase"), journal);
            f06Power = FindObjectsOfType<RepairableDistributionBox>().FirstOrDefault(box => box.name == "MainDistributionBox");
            f06Power?.OnRepaired.AddListener(RefreshProgress);
            BuildHud(host);
            caseReview = gameObject.AddComponent<P0CaseReview>();
            caseReview.Initialize(view, journal, player, host);

            var story = P0Story.Current;
            if (!journal.TryGetDialogue(story.introduction.id, out _) && story.evidence.Any(e => journal.HasEntry(e.id)))
                journal.ArchiveDialogues(story.cues.Where(cue => HasAll(cue.requires)).Select(Record));
            journal.EvidenceChanged += OnEvidenceChanged;
            RefreshProgress();
#if UNITY_EDITOR
            Shift.TacticalDuty.TacticalDutyDeveloperPreview.OpenQueuedPreview(caseReview);
#endif
        }

        private void OnDestroy()
        {
            if (journal != null) journal.EvidenceChanged -= OnEvidenceChanged;
            if (f06Power != null) f06Power.OnRepaired.RemoveListener(RefreshProgress);
            if (hud != null) Destroy(hud.gameObject);
            if (timelineNotice != null) Destroy(timelineNotice.gameObject);
        }

        private void BuildHud(RectTransform host)
        {
            hud = P0Panel.Rect(host, "ChapterMission", 1f, 1f, 1f, 1f);
            hud.offsetMin = new Vector2(-448, -206);
            hud.offsetMax = new Vector2(-22, -24);
            F06ProgrammingStyle.Image(hud, new Color32(22, 38, 40, 235));
            F06ProgrammingStyle.Image(P0Panel.Rect(hud, "Accent", 0f, 0f, .012f, 1f), new Color32(152, 135, 89, 255));
            progressText = P0Panel.Text(hud, view.WorkspaceFont, "", .035f, .80f, .74f, .96f, 20);
            P0Panel.Button(hud, view.WorkspaceFont, "操作 H", .765f, .78f, .98f, .97f, OpenControls);
            targetText = P0Panel.Text(hud, view.WorkspaceFont, "", .035f, .45f, .98f, .79f, 23);
            hintText = P0Panel.Text(hud, view.WorkspaceFont, "", .035f, .24f, .98f, .45f, 18);
            P0Panel.Button(hud, view.WorkspaceFont, "指引", .035f, .035f, .25f, .21f, () => OpenGuide(0));
            P0Panel.Button(hud, view.WorkspaceFont, "地图 M", .275f, .035f, .49f, .21f, OpenMap);
            P0Panel.Button(hud, view.WorkspaceFont, "笔记 J", .515f, .035f, .73f, .21f, view.Open);
            P0Panel.Button(hud, view.WorkspaceFont, "时间线 T", .755f, .035f, .98f, .21f, ToggleTimeline);
            resumeReview = P0Panel.Button(hud, view.WorkspaceFont, "继续结案", .035f, .245f, .46f, .435f,
                () => caseReview.OpenReview());
            resumeReview.gameObject.SetActive(false);
            var tag = P0Panel.Rect(hud, "DiscoveryNotice", 0f, -.40f, 1f, -.07f);
            F06ProgrammingStyle.Image(tag, new Color32(26, 47, 48, 236));
            notice = P0Panel.Text(tag, view.WorkspaceFont, "", .035f, .08f, .97f, .9f, 18);
            tag.gameObject.SetActive(false);

            timelineNotice = P0Panel.Rect(host, "TimelineUpdateNotice", 1f, 1f, 1f, 1f);
            timelineNotice.offsetMin = new Vector2(-382, -88);
            timelineNotice.offsetMax = new Vector2(-22, -32);
            var popup = timelineNotice.gameObject.AddComponent<Canvas>();
            popup.overrideSorting = true;
            popup.sortingLayerID = host.GetComponentInParent<Canvas>()?.sortingLayerID ?? 0;
            popup.sortingOrder = 24000;
            F06ProgrammingStyle.Image(timelineNotice, new Color32(26, 47, 48, 244)).raycastTarget = false;
            F06ProgrammingStyle.Image(P0Panel.Rect(timelineNotice, "Accent", 0f, 0f, .018f, 1f),
                new Color32(180, 149, 75, 255)).raycastTarget = false;
            P0Panel.Text(timelineNotice, view.WorkspaceFont, "新内容已添加到时间线", .06f, .14f, .96f, .86f, 22)
                .raycastTarget = false;
            timelineNotice.gameObject.SetActive(false);
        }

        private bool HasAll(string[] evidence) => evidence == null || evidence.All(journal.HasEntry);

        private void RefreshProgress()
        {
            missions.Refresh(f06Power != null && f06Power.IsRepaired);
            ShiftLanguage.Set(progressText, $"事故调查   ·   时间线 {missions.Known}/{missions.Total}");
        }

        private void OnEvidenceChanged(bool collected)
        {
            int previous = missions.Known;
            RefreshProgress();
            if (collected && missions.Known > previous) timelineNoticePending = true;
            if (!collected)
            {
                timelineNoticePending = false;
                timelineNoticeUntil = 0f;
            }
        }

        private string CurrentTitle => caseReview.EndingSeen ? "调查已完成" :
            caseReview.FieldReturnReady ? "返回过去\n应急排班" :
            missions.Complete ? "梳理已取得的调查记录\n脑内时间线" :
            Goal == null ? "查找尚待确认的事件" : $"{Goal.title}\n{Goal.area}";

        private string CurrentHint => caseReview.EndingSeen ? "仍可翻阅笔记与时间线。" :
            caseReview.FieldHint ?? (missions.Complete ? "回到现场梳理线索。" :
                Goal == null ? "打开时间线，核对尚未收录的记录。" : HintFor(Goal));

        private string HintFor(P0Story.Quest task) => navigation.IsInTarget(task, player) ? task.localHint : task.travelHint;

        private void Update()
        {
            if (view == null) return;
            if (ShiftMenuRuntime.BlocksGameplay || IsPlayerRecovering || IsReturning)
            {
                hud.gameObject.SetActive(false);
                timelineNotice.gameObject.SetActive(false);
                return;
            }
            if (timelineNoticePending)
            {
                timelineNoticePending = false;
                timelineNoticeUntil = Time.unscaledTime + 3f;
                ExplorationAudio.Play(ExplorationSound.TimelineUpdated);
            }
            timelineNotice.gameObject.SetActive(Time.unscaledTime < timelineNoticeUntil);
            bool showHud = !view.IsOpen && !view.IsReadingDialogue && !IsRobotProgrammingOpen &&
                !TimelineCinematicReplay.IsPlaying;
            hud.gameObject.SetActive(showHud);
            notice.transform.parent.gameObject.SetActive(Time.unscaledTime < noticeUntil);
            if (showHud)
            {
                string title = CurrentTitle;
                if (ShiftLanguage.Original(targetText) != title) ShiftLanguage.Set(targetText, title);
                resumeReview.gameObject.SetActive(caseReview.CanResume);
                hintText.gameObject.SetActive(!caseReview.CanResume);
                string hint = CurrentHint;
                if (ShiftLanguage.Original(hintText) != hint) ShiftLanguage.Set(hintText, hint);
            }
            if (view.Timeline != null)
            {
                if (!view.Timeline.BlocksNavigation && Input.GetKeyDown(KeyCode.T)) view.Timeline.Close();
                return;
            }
            if (view.IsReadingDialogue || reportInProgress || IsRobotProgrammingOpen || TimelineCinematicReplay.IsPlaying ||
                caseReview.IsReviewOpen) return;

            if (controls != null && controls.gameObject.activeInHierarchy)
            {
                if (Input.GetKeyDown(KeyCode.H)) view.Close();
                return;
            }

            var story = P0Story.Current;
            var pending = !journal.TryGetDialogue(story.introduction.id, out _)
                ? story.introduction
                : story.cues.FirstOrDefault(cue => !journal.TryGetDialogue(cue.id, out _) && HasAll(cue.requires));
            if (pending != null && !view.HasActiveProgramming && !view.IsElectronicNotebookOpen)
            {
                var record = Record(pending);
                if (Play(pending, record.alternate)) journal.ArchiveDialogues(new[] { record });
                return;
            }
            if (caseReview.TryOffer()) return;
            if (Input.GetKeyDown(KeyCode.H)) OpenControls();
            else if (Input.GetKeyDown(KeyCode.M))
            {
                if (map != null && map.gameObject.activeInHierarchy) view.Close();
                else if (!view.IsOpen) OpenMap();
            }
            else if (Input.GetKeyDown(KeyCode.T)) ToggleTimeline();
        }

        private void ToggleTimeline()
        {
            if (view.Timeline != null) view.Timeline.Close();
            else OpenTimeline();
        }

        private void OpenControls()
        {
            if (view.IsOpen || view.IsReadingDialogue || IsRobotProgrammingOpen || IsReturning ||
                ShiftMenuRuntime.BlocksGameplay || player == null || player.HasWorldInputLock) return;
            controls = P0ControlsGuide.Open(view);
        }

        internal void OpenTimeline()
        {
            if (view.Timeline != null || view.IsReadingDialogue || reportInProgress || IsRobotProgrammingOpen ||
                view.HasActiveProgramming || TimelineCinematicReplay.IsPlaying ||
                IsPlayerRecovering || IsReturning || caseReview.IsReviewOpen) return;
            P0Timeline.Open(view, journal, player);
        }

        private StoryDialogueRecord Record(P0Story.Cue cue) => new StoryDialogueRecord
        {
            id = cue.id,
            alternate = (cue.alternate?.Length ?? 0) > 0 &&
                (!HasAll(cue.fullRequires) || (cue.alternateWhen?.Length > 0 && HasAll(cue.alternateWhen)))
        };

        private bool Play(P0Story.Cue cue, bool alternate, Action completed = null, Action closed = null)
        {
            var lines = alternate ? cue.alternate : cue.lines;
            return view.PlayChapterSpeech(lines.Select(line => P0Story.Current.RenderDialogue(line.text)).ToArray(),
                lines.Select(line => line.speaker).ToArray(),
                lines.Select(line => line.speaker == "主角" ? playerSprite?.sprite : null).ToArray(),
                player, completed, closed);
        }

        internal void ShowDiscovery(string text)
        {
            if (notice == null) return;
            ShiftLanguage.Set(notice, text);
            noticeUntil = Time.unscaledTime + 3.2f;
        }

        internal void SubmitReport()
        {
            if (!CanReport || view.IsReadingDialogue) return;
            var report = P0Story.Current.report;
            reportInProgress = Play(report, false, () =>
            {
                journal.ArchiveDialogues(new[] { Record(report) });
                RefreshProgress();
                view.Close();
                ShowDiscovery("阶段报告已收录，可在「通讯回放」重听");
            }, () => reportInProgress = false);
        }

        internal void Replay(P0Story.Cue cue)
        {
            if (journal.TryGetDialogue(cue.id, out var record)) Play(cue, record.alternate);
        }

        private void OpenGuide(int page)
        {
            var surface = view.OpenWorkspace("指引", "调查指引", progressText.text);
            if (surface == null) return;
            P0Panel.Text(surface, view.WorkspaceFont, CurrentTitle.Replace('\n', '　'),
                .04f, .86f, .96f, .98f, 30);
            P0Panel.Text(surface, view.WorkspaceFont, CurrentHint, .04f, .74f, .96f, .86f, 23);
            if (Goal != null) AddGuideLink(surface, Goal, .63f, .735f);
            P0Panel.Text(surface, view.WorkspaceFont, "补充调查", .04f, .54f, .96f, .632f, 24);
            var tasks = missions.Supplemental;
            const int pageSize = 3;
            foreach (var (task, row) in tasks.Skip(page * pageSize).Take(pageSize).Select((task, row) => (task, row)))
            {
                float top = .53f - row * .14f;
                P0Panel.Text(surface, view.WorkspaceFont, task.title + "　·　" + task.area,
                    .04f, top - .053f, .76f, top, 22);
                P0Panel.Text(surface, view.WorkspaceFont, HintFor(task), .04f, top - .122f, .76f, top - .057f, 19);
                AddGuideLink(surface, task, top - .112f, top - .01f);
            }
            if (tasks.Length == 0)
                P0Panel.Text(surface, view.WorkspaceFont, "当前没有待跟进的补充线索。",
                    .04f, .34f, .90f, .50f, 22);
            if (tasks.Length > pageSize)
            {
                P0Panel.Button(surface, view.WorkspaceFont, "上一页", .04f, .018f, .23f, .105f,
                    () => OpenGuide(page - 1)).interactable = page > 0;
                P0Panel.Button(surface, view.WorkspaceFont, "下一页", .28f, .018f, .47f, .105f,
                    () => OpenGuide(page + 1)).interactable = (page + 1) * pageSize < tasks.Length;
            }
        }

        private void AddGuideLink(RectTransform surface, P0Story.Quest task, float bottom, float top)
        {
            (string label, Action click) link = task.action switch
            {
                "timeline" => ("时间线", (Action)OpenTimeline),
                "index" => ("悬疑页", () => OpenGuideMystery(task)),
                "journal" => ("打开笔记", () => view.OpenChapterAtEntry(null, null)),
                "f01-directory" => ("打开笔记", () => view.OpenChapterAtEntry("F01", "NOTE_F01_REPORT_DIR_GAP")),
                _ => ("地图定位", () => OpenMap(task))
            };
            P0Panel.Button(surface, view.WorkspaceFont, link.label, .78f, bottom, .97f, top, link.click);
        }

        private void OpenGuideMystery(P0Story.Quest task)
        {
            string id = task.mysteryId;
            if (string.IsNullOrEmpty(id))
                id = P0Story.Current.mysteries.FirstOrDefault(mystery => mystery.discoveredBy.Any(journal.HasEntry) &&
                    mystery.comparisons.Any(result => task.requires?.Contains(result) == true))?.id;
            view.OpenNotebookMystery(id);
        }

        private void OpenMap() => OpenMap(Goal);

        private void OpenMap(P0Story.Quest target)
        {
            if (view.IsReadingDialogue || IsRobotProgrammingOpen) return;
            map = view.OpenWorkspace("地图", "白岬核电站 · 区域图", target?.area ?? "调查区域");
            if (map != null) navigation.Draw(map, view, player, target);
        }
    }
}
