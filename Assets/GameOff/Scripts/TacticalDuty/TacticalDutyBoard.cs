using GameOff;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Shift.F06;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shift.TacticalDuty
{
    internal sealed partial class TacticalDutyBoard : MonoBehaviour
    {
        internal const string ResourceRoot = "Story/TacticalDuty/";
        private const string SaveKey = "SHIFT_TACTICAL_DUTY_V2";
        private static readonly Color32 Paper = new(219, 229, 220, 255);
        private static readonly Color32 Quiet = new(149, 175, 171, 255);
        private static readonly Color32 Background = new(13, 23, 28, 255);
        private static readonly Color32 Base = new(24, 41, 46, 255);
        private static readonly Color32 Gold = new(235, 192, 112, 255);
        private static readonly Color32 Red = new(240, 131, 117, 255);
        private static readonly Color32 Green = new(145, 210, 167, 255);
        private static DutySession playSession;

        [Serializable]
        private sealed class SourceCopy
        {
            public DragCopy drag;
            public EndingCopy results;
            public FirstCopy firsts;
        }
        [Serializable] private sealed class DragCopy { public string occupied, outside, eko_sleep, assigned; }
        [Serializable] private sealed class FirstCopy { public string countdown, F01_lock, door_trap, eko_sleep, blackout, F04_break; }
        [Serializable] private sealed class EndingCopy { public Ending F04, F16, F06, WIN; }
        [Serializable] private sealed class Ending { public string main, sub; }

        private DutySession session;
        private DutyRules rules;
        private SourceCopy copy;
        private TutorialCopy tutorialCopy;
        private Action closed;
        private Action<Action> won;
        private Button closeButton;
        private TMP_FontAsset font;
        private RectTransform canvasRect, board, roster, station, console, footer, tutorial, actionAnchor;
        private ScrollRect logScroll;
        private Image consoleTint, effect;
        private TMP_Text round, tip, log, feed, assignments, endSummary, readout;
        private readonly Image[] frame = new Image[5], lights = new Image[5], staffFrame = new Image[4];
        private readonly TMP_Text[] details = new TMP_Text[5], staffStatus = new TMP_Text[4];
        private readonly Button[] cards = new Button[4], posts = new Button[5];
        private readonly Dictionary<string, Sprite> sprites = new();
        private Button confirm, openDoor, restartPump, returnLead, retry, reset;
        private Image ghost;
        private Coroutine playingEffect;
        private int selected = -1;
        private bool dragging, dropped, developerPreview;
        private float tipUntil;
        private DutyState State => session.state;
        private Post[] Plan => session.plan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlaySession() => playSession = null;

        internal static void ResetSavedShift()
        {
            ResetPlaySession();
            if (!Application.isEditor) ShiftSave.DeleteKey(SaveKey);
        }

        internal static bool TryOpen(TMP_FontAsset font, Sprite protagonist, Action closed,
            bool developerPreview = false, Action<Action> won = null)
        {
            var config = Load<DutyPolicy>("PrototypePolicy");
            var text = Load<SourceCopy>("SourceText");
            var guide = Load<TutorialCopy>("Tutorial");
            if (config == null || text?.drag == null || text.results == null || guide?.pages?.Length != 6) return false;
            var root = new GameObject("TacticalDuty", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.AddComponent<TacticalDutyBoard>().Initialize(font, protagonist, config, text, guide, closed,
                developerPreview, won);
            ExplorationAudio.PlayTacticalMusic();
            return true;
        }

        private static T Load<T>(string name) where T : class
        {
            var asset = Resources.Load<TextAsset>(ResourceRoot + name);
            return asset != null ? JsonUtility.FromJson<T>(asset.text) : null;
        }

        private void Initialize(TMP_FontAsset textFont, Sprite protagonist, DutyPolicy config, SourceCopy source,
            TutorialCopy guide, Action exit, bool preview, Action<Action> victory)
        {
            font = textFont;
            copy = source;
            tutorialCopy = guide;
            closed = exit;
            won = preview ? null : victory;
            rules = new DutyRules(config);
            developerPreview = preview;
            session = preview ? new DutySession() : LoadSession();
            if (preview) State.tutorialSeen = true;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31990;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.matchWidthOrHeight = .5f;
            canvasRect = (RectTransform)transform;
            F06ProgrammingStyle.Image(Rect(canvasRect, "Backdrop", 0, 0, 1, 1), Background, true);
            board = Rect(canvasRect, "DutyBoard", .025f, .035f, .975f, .965f);
            var ratio = board.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            ratio.aspectRatio = 1440f / 810;
            F06ProgrammingStyle.Image(board, Background);

            var header = Panel(board, "DutyHeader", .022f, .887f, .978f, .971f, Base);
            Text(header, "DutyTitle", "应急排班", .024f, .15f, .36f, .88f, 35, Paper);
            round = Text(header, "Round", "", .39f, .15f, .61f, .88f, 29, Paper, TextAlignmentOptions.Center);
            if (config.prototype)
                Text(header, "Policy", preview ? "开发试玩" : "试行规则", .68f, .18f, .80f, .82f, 18, Gold,
                    TextAlignmentOptions.Center);
            Control(header, "Help", "说明", .815f, .18f, .907f, .82f, () => OpenTutorial(0));
            closeButton = Control(header, "Close", "×", .92f, .18f, .977f, .82f, Exit);

            roster = Panel(board, "StaffRoster", .022f, .264f, .25f, .864f, Base);
            Text(roster, "RosterTitle", "职员   /   待命 · 已派", .07f, .881f, .94f, .981f, 23, Paper);
            BuildStaff(protagonist);

            station = Panel(board, "StationMap", .265f, .264f, .705f, .864f, Base);
            Text(station, "Stations", "五个岗位", .04f, .895f, .94f, .98f, 24, Paper);
            BuildPosts();

            console = Panel(board, "ConsoleScreen", .72f, .264f, .978f, .864f, Base);
            consoleTint = F06ProgrammingStyle.Image(Rect(console, "ConsoleLockTint", 0, 0, 1, 1), Color.clear);
            Text(console, "ConsoleTitle", "中控状态", .06f, .902f, .95f, .986f, 24, Paper);
            readout = Text(console, "ConsoleReadout", "", .07f, .595f, .945f, .891f, 20, Paper, TextAlignmentOptions.TopLeft);
            feed = Text(console, "DutyBroadcast", "", .07f, .406f, .94f, .58f, 18, Quiet, TextAlignmentOptions.TopLeft);
            assignments = Text(console, "AssignmentHint", "", .07f, .295f, .94f, .397f, 17, Gold);
            openDoor = Control(console, "OpenDoor", "开门", .06f, .186f, .45f, .279f, OpenDoor);
            restartPump = Control(console, "RestartPump", "远程重启 B 泵", .475f, .186f, .94f, .279f, RestartPump);
            confirm = Control(console, "Confirm", "确认排班", .06f, .035f, .94f, .154f, AdvanceTurn, "confirm");
            actionAnchor = (RectTransform)confirm.transform;
            returnLead = Control(console, "ReturnLead", "主角返回中控台", .06f, .035f, .94f, .154f, ReturnLead, "repair");

            footer = Panel(board, "DutyFooter", .022f, .028f, .978f, .244f, Base);
            Text(footer, "LogTitle", "值班日志", .02f, .793f, .22f, .988f, 20, Paper);
            tip = Text(board, "DutyFeedback", "拖动职员卡到空岗，也可先选人再点岗位。", .028f, .239f, .971f, .264f, 16, Gold);
            BuildLog();
            Text(footer, "InstrumentTitle", "仪表室最近清单", .449f, .793f, .70f, .988f, 20, Paper);
            endSummary = Text(footer, "DutyReport", "", .449f, .086f, .972f, .75f, 17, Quiet, TextAlignmentOptions.TopLeft);
            retry = Control(footer, "RetryTurn", "从这一回合重来", .46f, .085f, .69f, .345f, Retry);
            reset = Control(footer, "ResetDuty", "回到开头", .702f, .085f, .958f, .345f, ResetDuty);

            effect = DrawSprite(board, "DutyEffect", null, .45f, .35f, .57f, .55f);
            effect.preserveAspect = true;
            effect.gameObject.SetActive(false);
            Render();
            if (!State.tutorialSeen) OpenTutorial(Mathf.Max(0, State.tutorialPage));
            CheckVictory();
        }

        private void BuildStaff(Sprite protagonist)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int person = i;
                float top = .865f - i * .207f;
                var card = Rect(roster, "Staff_" + DutyRules.StaffIds[i], .048f, top - .168f, .952f, top);
                staffFrame[i] = card.gameObject.AddComponent<Image>();
                staffFrame[i].sprite = Art("Cards/card_frame_ready_288x108");
                cards[i] = card.gameObject.AddComponent<Button>();
                cards[i].targetGraphic = staffFrame[i];
                cards[i].onClick.AddListener(() => Pick(person));
                card.gameObject.AddComponent<DutyStaffDrag>().Bind(this, person);
                var source = i == 0 ? protagonist : Art("Portraits/" + DutyRules.StaffIds[i]);
                var avatar = DrawSprite(card, "Portrait_" + DutyRules.StaffIds[i], source, .03f, .06f, .36f, .94f);
                avatar.preserveAspect = true;
                var portrait = avatar.rectTransform;
                portrait.anchorMin = portrait.anchorMax = new Vector2(.195f, .075f);
                portrait.pivot = new Vector2(.5f, 0);
                if (source != null)
                {
                    var size = source.rect.size;
                    portrait.sizeDelta = size * Mathf.Min(78f / size.x, 70f / size.y);
                }
                Text(card, "StaffName", DutyRules.StaffNames[i], .373f, .47f, .95f, .94f, 22, Paper);
                staffStatus[i] = Text(card, "StaffStatus", "", .373f, .11f, .95f, .49f, 17, Quiet);
            }
        }

        private void BuildPosts()
        {
            for (int i = 0; i < posts.Length; i++)
            {
                var post = (Post)i;
                float left = i == 0 ? .29f : (i % 2 == 1 ? .045f : .522f);
                float top = i == 0 ? .87f : i < 3 ? .602f : .333f;
                var rect = Rect(station, DutyRules.PostIds[i], left, top - .213f, left + .43f, top);
                F06ProgrammingStyle.Image(rect, new Color32(20, 32, 37, 255), true);
                frame[i] = DrawSprite(rect, "PostFrame", Art("Frames/frame_normal_48x48"), 0, 0, 1, 1);
                frame[i].type = Image.Type.Sliced;
                posts[i] = rect.gameObject.AddComponent<Button>();
                posts[i].targetGraphic = rect.GetComponent<Image>();
                posts[i].onClick.AddListener(() => ApplySelected(post));
                rect.gameObject.AddComponent<DutyPostDrop>().Bind(this, post);
                DrawSprite(rect, "PostIcon", Art("Icons/岗位_" + DutyRules.PostIds[i] + "_88x88"), .047f, .15f, .258f, .85f)
                    .preserveAspect = true;
                lights[i] = F06ProgrammingStyle.Image(Rect(rect, "StatusLight", .905f, .744f, .947f, .839f), Green);
                string id = post == Post.Instruments ? "Z-A" : DutyRules.PostIds[i];
                Text(rect, "PostName", id + "  " + DutyRules.PostNames[i], .275f, .571f, .89f, .905f, 21, Paper);
                details[i] = Text(rect, "PostDetails", "", .275f, .10f, .97f, .59f, 17, Quiet, TextAlignmentOptions.TopLeft);
            }
        }

        private void Render()
        {
            bool running = State.result == DutyResult.Working;
            bool managed = rules.CanManage(State);
            bool canReturn = rules.CanReturnLead(State);
            ShiftLanguage.Set(round, $"第 {State.round} 回合");
            consoleTint.color = State.consoleLocked ? new Color32(150, 34, 35, 87) : Color.clear;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].interactable = rules.CanMove(State, i);
                string mood = State.trapped == i ? "门外等待" : i != (int)Staff.Eko ? null :
                    rules.NextEko(State) == EkoState.Unresponsive ? "听不到指令" :
                    rules.NextEko(State) == EkoState.Asleep && Plan[i] == State.posted[i] ? "睡着 · 换岗可避免" : null;
                ShiftLanguage.Set(staffStatus[i], mood ?? (Plan[i] == Post.None ? "待命" : "已派 · " + DutyRules.PostNames[(int)Plan[i]]));
                string key = mood == "听不到指令" ? "unresponsive" : mood != null && i == (int)Staff.Eko ? "sleep" :
                    !cards[i].interactable ? "disabled" : selected == i ? "selected" : Plan[i] != Post.None ? "assigned" : "ready";
                staffFrame[i].sprite = Art("Cards/card_frame_" + key + "_288x108");
            }
            for (int i = 0; i < posts.Length; i++)
            {
                var post = (Post)i;
                int occupant = Array.IndexOf(Plan, post);
                string label = occupant < 0 ? "空岗" : DutyRules.StaffNames[occupant];
                if (State.trapped >= 0 && post == Post.Electric) label += " · 门外受困";
                ShiftLanguage.Set(details[i], label + "\n" + rules.Status(State, post));
                posts[i].interactable = managed;
                Energy severity = State.consoleLocked && post != Post.Console ? Energy.Offline : rules.Severity(State, post);
                var (name, color) = severity switch
                {
                    Energy.Warning => ("warning", Gold),
                    Energy.Danger => ("danger", Red),
                    Energy.Offline => ("disabled", Quiet),
                    _ => ("safe", Green)
                };
                if (managed && selected >= 0 && (occupant < 0 || occupant == selected)) name = "selected";
                frame[i].sprite = Art("Frames/frame_" + name + "_48x48");
                lights[i].color = color;
                details[i].color = color;
            }
            string where = !rules.LightsOn(State) || State.posted[(int)Staff.Victor] == Post.None
                ? "——" : DutyRules.PostNames[(int)State.posted[(int)Staff.Victor]];
            ShiftLanguage.Set(readout, string.Join("\n", Enumerable.Range(0, 4).Select(i =>
                DutyRules.PostNames[i] + "  " + rules.Status(State, (Post)i))) + "\n位置记录  " + where);
            ShiftLanguage.Set(feed, string.Join("\n", State.broadcast));
            int remaining = Plan.Count(post => post == Post.None);
            ShiftLanguage.Set(assignments, !running ? "值班结算" : State.consoleLocked ? "权限锁定，职员保持原岗。" :
                !managed ? "主角离开中控台，职员继续原岗。" : remaining > 0 ? $"还有 {remaining} 名职员待派。" : "四人已到岗，可确认排班。");
            confirm.gameObject.SetActive(running && (!State.consoleLocked || !canReturn));
            confirm.interactable = State.consoleLocked ? rules.CanRepairConsole(State) : rules.CanConfirm(State, Plan);
            confirm.image.sprite = Art("Buttons/button_" + (!confirm.interactable ? "disabled" : State.consoleLocked ? "repair" : "confirm") + "_320x84");
            ShiftLanguage.Set(confirm.GetComponentInChildren<TMP_Text>(), State.consoleLocked ? "修理中控" : managed ? "确认排班" : "继续值班");
            returnLead.gameObject.SetActive(canReturn);
            if (canReturn && !State.consoleLocked)
            {
                var transform = (RectTransform)returnLead.transform;
                transform.anchorMin = new Vector2(.06f, .168f);
                transform.anchorMax = new Vector2(.94f, .279f);
            }
            else
            {
                var transform = (RectTransform)returnLead.transform;
                transform.anchorMin = new Vector2(.06f, .035f);
                transform.anchorMax = new Vector2(.94f, .154f);
            }
            openDoor.gameObject.SetActive(running && managed && State.trapped >= 0);
            restartPump.gameObject.SetActive(running && managed && State.counters[(int)Post.Water] > 0);
            ShiftLanguage.Set(log, string.Join("\n", State.log.TakeLast(12)));
            log.rectTransform.sizeDelta = new Vector2(0, Mathf.Max(logScroll.viewport.rect.height, State.log.Count * 19f));
            logScroll.verticalNormalizedPosition = 0;
            ShiftLanguage.Set(endSummary, running ? (State.report.Length > 0 ? string.Join("\n", State.report) : "本回合暂无仪表清单。") : EndingText());
            retry.gameObject.SetActive(!running && State.result != DutyResult.Won);
            reset.gameObject.SetActive(!running);
            // Keep the outcome above the two action buttons.
            endSummary.rectTransform.anchorMin = new Vector2(.449f, running ? .086f : .38f);
        }

        private string EndingText()
        {
            var end = State.result switch
            {
                DutyResult.LostOil => copy.results.F04, DutyResult.LostElectric => copy.results.F16,
                DutyResult.LostWater => copy.results.F06, _ => copy.results.WIN
            };
            return end.main + "\n" + end.sub;
        }

        private void BuildLog()
        {
            var viewport = Rect(footer, "DutyLogScroll", .02f, .084f, .43f, .752f);
            F06ProgrammingStyle.Image(viewport, Color.clear, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            log = Text(viewport, "DutyLog", "", 0, 1, 1, 1, 14, Quiet, TextAlignmentOptions.TopLeft);
            log.enableAutoSizing = false;
            log.enableWordWrapping = false;
            log.rectTransform.pivot = new Vector2(.5f, 1);
            logScroll = viewport.gameObject.AddComponent<ScrollRect>();
            logScroll.viewport = viewport;
            logScroll.content = log.rectTransform;
            logScroll.horizontal = false;
            logScroll.scrollSensitivity = 24;
            logScroll.movementType = ScrollRect.MovementType.Clamped;
        }

        private void Pick(int person)
        {
            if (!rules.CanMove(State, person))
            {
                Notice(copy.drag.eko_sleep, true);
                return;
            }
            selected = selected == person ? -1 : person;
            Render();
        }

        internal void BeginDrag(int person, PointerEventData pointer)
        {
            if (!rules.CanMove(State, person)) return;
            selected = person;
            dragging = true;
            dropped = false;
            ghost = DrawSprite(canvasRect, "DraggedStaff", staffFrame[person].sprite, .5f, .5f, .5f, .5f);
            ghost.rectTransform.sizeDelta = new Vector2(226, 77);
            Text(ghost.transform, "DraggedName", DutyRules.StaffNames[person], .26f, .07f, .96f, .93f, 20, Paper);
            Drag(pointer);
            Render();
        }

        internal void Drag(PointerEventData pointer)
        {
            if (ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,
                pointer.position, null, out var local))
                ghost.rectTransform.anchoredPosition = local + new Vector2(24f, -23f);
        }

        internal void EndDrag()
        {
            if (!dragging) return;
            if (ghost != null) Destroy(ghost.gameObject);
            dragging = false;
            if (!dropped) Notice(copy.drag.outside, true);
            selected = -1;
            Render();
        }

        internal void Drop(Post post)
        {
            if (!dragging) return;
            dropped = true;
            ApplySelected(post);
        }

        private void ApplySelected(Post post)
        {
            if (selected < 0 || tutorial != null) return;
            var assignment = rules.Assign(State, Plan, selected, post);
            if (assignment != Assignment.Accepted)
            {
                Notice(assignment == Assignment.Occupied ? copy.drag.occupied : copy.drag.outside, true);
                Effect("assignment_reject", (RectTransform)posts[(int)post].transform);
                return;
            }
            Notice(copy.drag.assigned.Replace("{staff}", DutyRules.StaffNames[selected])
                .Replace("{room}", DutyRules.PostNames[(int)post]));
            selected = -1;
            Effect("assignment_accept", (RectTransform)posts[(int)post].transform);
            Save();
            Render();
        }

        private void AdvanceTurn()
        {
            var result = rules.Resolve(State, Plan, State.consoleLocked);
            if (ReferenceEquals(result, State)) return;
            session.beforeTurn = State.Copy();
            session.previousPlan = (Post[])Plan.Clone();
            bool wasLocked = State.consoleLocked;
            session.state = result;
            session.plan = result.result == DutyResult.Working ? rules.Draft(result) : (Post[])result.posted.Clone();
            selected = -1;
            if (result.consoleLocked && !wasLocked) Effect("lock_flash", console);
            else if (result.trapped >= 0) Effect("lock_flash", (RectTransform)posts[(int)Post.Electric].transform);
            else if (result.ekoStay == 3) Effect("sleep_bubble", (RectTransform)cards[(int)Staff.Eko].transform);
            else if (result.broadcast.Any(message => message.Contains("恢复") || message.Contains("复位"))) Effect("repair_spark", console);
            else if (result.report.Length > 0) Effect("info_scan", footer);
            else if (result.counters.Any(count => count == 1)) Effect("danger_pulse", station);
            else if (result.counters.Any(count => count > 1)) Effect("warning_pulse", station);
            Save();
            Render();
            if (CheckVictory()) return;
            if (!wasLocked && result.consoleLocked) StartCoroutine(FirstTip("console", copy.firsts?.F01_lock));
            else if (result.trapped >= 0) StartCoroutine(FirstTip("door", copy.firsts?.door_trap));
            else if (result.ekoStay == 3) StartCoroutine(FirstTip("sleep", copy.firsts?.eko_sleep));
            else if (!rules.LightsOn(result)) StartCoroutine(FirstTip("blackout", copy.firsts?.blackout));
            else if (result.counters[(int)Post.Oil] > 0) StartCoroutine(FirstTip("oil", copy.firsts?.F04_break));
        }

        private bool CheckVictory()
        {
            if (State.result != DutyResult.Won || won == null) return false;
            var callback = won;
            won = null;
            closeButton.interactable = false;
            reset.interactable = false;
            callback(CloseBoard);
            return true;
        }

        private void OpenDoor()
        {
            int person = State.trapped;
            if (!rules.OpenDoor(State)) return;
            Plan[person] = Post.Electric;
            Notice("电房：门已打开。");
            Save();
            Render();
        }

        private void RestartPump()
        {
            bool repaired = rules.RestartPump(State);
            Notice(repaired ? "水房：B 泵恢复。" : "重启被拒", !repaired);
            Effect(repaired ? "repair_spark" : "assignment_reject", (RectTransform)posts[(int)Post.Water].transform);
            Save();
            Render();
        }

        private void ReturnLead()
        {
            rules.MoveLeadBack(State);
            session.plan = rules.Draft(State);
            Save();
            Render();
        }

        private void Retry()
        {
            if (session.beforeTurn == null) return;
            session.state = session.beforeTurn;
            session.plan = session.previousPlan;
            session.beforeTurn = null;
            Save();
            Render();
        }

        private void ResetDuty()
        {
            session = new DutySession();
            State.tutorialSeen = true;
            Save();
            Render();
        }

        private void Notice(string message, bool warning = false)
        {
            ShiftLanguage.Set(tip, message);
            tip.color = warning ? Red : Gold;
            tipUntil = Time.unscaledTime + 3f;
        }

        private IEnumerator FirstTip(string key, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || State.firsts.Contains(key)) yield break;
            var when = State;
            yield return new WaitForSecondsRealtime(1.1f);
            if (when != State || tutorial != null || when.result != DutyResult.Working || when.firsts.Contains(key))
                yield break;
            State.firsts.Add(key);
            Notice(text);
            Save();
        }

        private void Update()
        {
            if (tipUntil <= 0 || Time.unscaledTime < tipUntil) return;
            ShiftLanguage.Set(tip, "拖动职员卡到空岗，也可先选人再点岗位。");
            tip.color = Gold;
            tipUntil = 0;
        }

        private void Effect(string key, RectTransform anchor)
        {
            if (playingEffect != null) StopCoroutine(playingEffect);
            playingEffect = StartCoroutine(PlayEffect(key, anchor));
        }

        private IEnumerator PlayEffect(string key, RectTransform anchor)
        {
            var local = board.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            effect.rectTransform.anchorMin = effect.rectTransform.anchorMax = new Vector2(.5f, .5f);
            effect.rectTransform.sizeDelta = new Vector2(112f, 84f);
            effect.rectTransform.anchoredPosition = local;
            effect.gameObject.SetActive(true);
            for (int i = 0; i < 8; i++)
            {
                effect.sprite = Art($"FX/{key}/frame_{i:00}");
                yield return new WaitForSecondsRealtime(.055f);
            }
            effect.gameObject.SetActive(false);
            playingEffect = null;
        }

        private void Exit()
        {
            Save();
            CloseBoard();
            closed?.Invoke();
        }

        private void CloseBoard()
        {
            ExplorationAudio.StopTacticalMusic();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private DutySession LoadSession()
        {
            if (Application.isEditor) return playSession ?? new DutySession();
            var saved = ShiftSave.GetString(SaveKey, "");
            if (!string.IsNullOrEmpty(saved))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<DutySession>(saved);
                    if (loaded?.state?.posted?.Length == 4 && loaded.state.counters?.Length == 5 &&
                        loaded.plan?.Length == 4 && loaded.state.firsts != null) return loaded;
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("[SHIFT] Tactical duty save could not be loaded.");
                }
            }
            return new DutySession();
        }

        private void Save()
        {
            if (developerPreview) return;
            if (Application.isEditor) { playSession = session; return; }
            ShiftSave.SetString(SaveKey, JsonUtility.ToJson(session));
            ShiftSave.Save();
        }

        private Sprite Art(string name)
        {
            if (sprites.TryGetValue(name, out var sprite)) return sprite;
            sprite = Resources.Load<Sprite>(ResourceRoot + "Art/" + name);
            sprites.Add(name, sprite);
            return sprite;
        }

        private static RectTransform Rect(Transform parent, string name, float x0, float y0, float x1, float y1) =>
            Investigation.P0Panel.Rect(parent, name, x0, y0, x1, y1);

        private RectTransform Panel(Transform parent, string name, float x0, float y0, float x1, float y1, Color fill)
        {
            var rect = Rect(parent, name, x0, y0, x1, y1);
            F06ProgrammingStyle.Image(rect, fill);
            DrawSprite(rect, "Frame", Art("Frames/frame_normal_48x48"), 0, 0, 1, 1).type = Image.Type.Sliced;
            return rect;
        }

        private static Image DrawSprite(Transform parent, string name, Sprite art, float x0, float y0, float x1, float y1)
        {
            var image = Rect(parent, name, x0, y0, x1, y1).gameObject.AddComponent<Image>();
            image.sprite = art;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Text(Transform parent, string name, string value, float x0, float y0, float x1, float y1,
            int size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = F06ProgrammingStyle.Label(Rect(parent, name, x0, y0, x1, y1), font, value, size, color, alignment);
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = size;
            label.raycastTarget = false;
            return label;
        }

        private Button Control(Transform parent, string name, string text, float x0, float y0, float x1, float y1, Action run,
            string kind = "default")
        {
            var rect = Rect(parent, name, x0, y0, x1, y1);
            var button = F06ProgrammingStyle.Button(rect, font, text, Color.white, run.Invoke);
            button.image.sprite = Art("Buttons/button_" + kind + "_320x84");
            button.GetComponentInChildren<TMP_Text>().color = Paper;
            return button;
        }
    }

    internal sealed class DutyStaffDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private TacticalDutyBoard board;
        private int person;
        internal void Bind(TacticalDutyBoard owner, int staff) { board = owner; person = staff; }
        public void OnBeginDrag(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) board.BeginDrag(person, data); }
        public void OnDrag(PointerEventData data) => board.Drag(data);
        public void OnEndDrag(PointerEventData data) => board.EndDrag();
    }

    internal sealed class DutyPostDrop : MonoBehaviour, IDropHandler
    {
        private TacticalDutyBoard board;
        private Post post;
        internal void Bind(TacticalDutyBoard owner, Post value) { board = owner; post = value; }
        public void OnDrop(PointerEventData data) { if (data.pointerDrag != null) board.Drop(post); }
    }
}
