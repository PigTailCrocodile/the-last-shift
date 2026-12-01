using System;
using System.Linq;
using GameOff;
using GameOff.Maps;
using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using Shift.V52.P02;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shift.V52.P09
{
    public sealed class F01DecoderExtension : MonoBehaviour
    {
        private const string Opened = "NOTE_F01_DECODER_CACHE_OPEN";
        private const string Discovered = "maintenance-interface-discovered";
        private const string Directory = "NOTE_F01_REPORT_DIR_GAP";
        private const string Collapse = "NOTE_F01_INVESTIGATION_BLACKOUT";
        private const string Medical = "NOTE_F15_MEDICAL_RETURN";
        private P0InvestigationCarrier carrier;
        private JournalService journal;
        private NativeRuleState state;
        private DecoderCases data;
        private DecoderLessonText copy;
        private PlayerMoveRight player;
        private PlayerShiftState shift;
        private PlayerRadiationCollapse transport;
        private MapLayoutRoot infirmary;
        private JournalUIController view;
        private bool recovering, recoveringAfterDirectory, firstRecordPending;
        private Func<bool> access;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => SceneManager.sceneLoaded -= OnSceneLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

        private static void Install(Scene scene)
        {
            if (!scene.isLoaded || scene.path != "Assets/GameOff/Scenes/RightWalkDemo.scene") return;
            var roots = scene.GetRootGameObjects();
            var matches = roots.SelectMany(item => item.GetComponentsInChildren<P0InvestigationCarrier>())
                .Where(item => item.CarrierId == "F01-AUDIT-01").ToArray();
            var content = Resources.Load<TextAsset>("ShiftV52/P09/DecoderCases");
            var store = JournalService.Instance;
            var text = DecoderLessonText.Load();
            if (matches.Length != 1 || content == null || store == null || text?.partitions?.Length != 8 ||
                new[] { Opened, Collapse, Medical }.Any(id => store.Database?.FindById(id) == null)) return;
            var terminal = matches[0];
            if (terminal.TryGetComponent<F01DecoderExtension>(out _)) return;
            var extension = terminal.gameObject.AddComponent<F01DecoderExtension>();
            extension.carrier = terminal;
            extension.journal = store;
            extension.state = new NativeRuleState(RulesRegistry.Load(), store);
            extension.data = JsonUtility.FromJson<DecoderCases>(content.text);
            extension.copy = text;
            extension.player = roots.SelectMany(root => root.GetComponentsInChildren<PlayerMoveRight>()).FirstOrDefault();
            extension.shift = extension.player?.GetComponent<PlayerShiftState>();
            extension.transport = extension.player?.GetComponent<PlayerRadiationCollapse>();
            extension.infirmary = roots.SelectMany(root => root.GetComponentsInChildren<MapLayoutRoot>())
                .FirstOrDefault(room => room.layout?.roomId == "F15");
            extension.firstRecordPending = DecoderLessonState.Load().pendingFirstRead;
            extension.access = () => true;
            terminal.UseExtensionWorkspace = extension.access;
            terminal.WorkspaceOpened += extension.Attach;
        }

        internal bool CanTrain() => state.ReadPuzzle("F01_DECODER").Unlocked == RuleState.Satisfied;

        internal bool CanFind()
        {
            if (journal.HasEntry(Opened)) return true;
            if (!CanTrain() || state.ReadThought("Q05") != ThoughtState.Completed) return false;
            if (shift?.CurrentGear == ShiftGear.Two) return true;
            var seen = DecoderLessonState.Load().seen;
            return seen.Contains(Discovered) || seen.Contains("MAIN_C01");
        }

        private bool CanOpenRecords() => CanFind() && F06ProgrammingProgress.Load(DecoderLessonState.ProgressKey).passed;

        private void Attach(JournalUIController controller, RectTransform page)
        {
            view = controller;
            if (!CanTrain() && !journal.HasEntry(Opened))
            {
                P0Panel.Text(page, view.WorkspaceFont, "现有审批记录已收录到调查笔记。", .04f, .57f, .96f, .82f, 26);
                return;
            }
            if (!CanFind())
            {
                bool passed = state.ReadPuzzle("F01_DECODER").Passed == RuleState.Satisfied;
                P0Panel.Button(page, view.WorkspaceFont, passed ? "继续调查" : "译码器训练",
                    .51f, .52f, .97f, .67f, passed ? (Action)ContinueInvestigation : () => OpenLesson(false));
                if (passed)
                    P0Panel.Button(page, view.WorkspaceFont, "复查译码程序", .51f, .31f, .97f, .46f, () => OpenLesson(false));
                return;
            }

            DecoderLessonState.Load().MarkSeen(Discovered);
            P0Panel.Button(page, view.WorkspaceFont, CanOpenRecords() ? "查看译码器" : "修复译码器",
                .65f, .035f, .97f, .15f, () => Discover(() => OpenLesson(true)));
            if (CanOpenRecords())
                P0Panel.Button(page, view.WorkspaceFont, "查看维护审计", .26f, .035f, .58f, .15f, () => Discover(OpenRecords));
        }

        private void OpenLesson(bool official)
        {
            if (official ? !CanFind() : !CanTrain()) return;
            DecoderLessonPanel.Open(view, player, copy, DecoderLessonState.Load(), data, official,
                official ? (Action)OpenRecords : null, ContinueInvestigation);
        }

        private void ContinueInvestigation()
        {
            if (CanOpenRecords())
            {
                Discover(OpenRecords);
                return;
            }

            bool corroborated = state.ReadThought("Q05") == ThoughtState.Completed;
            bool canReviewDirectory = journal.HasEntry(Directory) && !corroborated;
            string step = view.Chapter?.BackendStep?.localHint ?? (corroborated
                ? "弧形审批台的前台只显示部分记录，或许还有扫描才能发现的接口。"
                : "弧形审批台留有最后一次人工批准。F01 维修面板连接正式报告目录。");
            var page = view.OpenWorkspace("F01", "继续调查", "译码程序已验证并保存", lockMovement: true);
            if (page == null) return;
            P0Panel.Text(page, view.WorkspaceFont, step, .05f, .48f, .95f, .88f, 27);
            if (canReviewDirectory)
                P0Panel.Button(page, view.WorkspaceFont, "打开调查笔记", .05f, .12f, .47f, .28f,
                    () => view.OpenChapterAtEntry("F01", Directory));
            P0Panel.Button(page, view.WorkspaceFont, "返回现场", .57f, .12f, .95f, .28f, view.Close);
        }

        private void Discover(Action next)
        {
            if (!CanFind()) return;
            var draft = DecoderLessonState.Load();
            var story = new System.Collections.Generic.List<(string speaker, string text)>();
            if (!draft.completed) Add("MAIN_C01");
            if (draft.completed && !journal.HasEntry(Opened))
            {
                Add("V02");
                Add("R01");
            }
            if (story.Count == 0) { next(); return; }
            Speak(story, next);

            void Add(string id)
            {
                if (draft.MarkSeen(id)) story.AddRange(Lines(id));
            }
        }

        private System.Collections.Generic.IEnumerable<(string speaker, string text)> Lines(string id)
        {
            var cue = copy.Find(id);
            if (cue == null) yield break;
            foreach (string text in cue.system ?? Array.Empty<string>()) yield return ("维护终端", text);
            foreach (string text in cue.speech ?? Array.Empty<string>()) yield return ("主角", text);
        }

        private void Speak(System.Collections.Generic.IReadOnlyList<(string speaker, string text)> lines,
            Action continued, Action dismissed = null)
        {
            if (lines.Count == 0) { continued?.Invoke(); return; }
            var portrait = player?.GetComponent<SpriteRenderer>()?.sprite;
            view.PlayChapterSpeech(lines.Select(line => line.text).ToArray(), lines.Select(line => line.speaker).ToArray(),
                lines.Select(line => line.speaker == "主角" ? portrait : null).ToArray(), player, continued, dismissed);
        }

        private void OpenRecords()
        {
            if (!CanOpenRecords()) return;
            var page = view.OpenWorkspace("F01", "维护审计", "选择分区查阅档案，读完后可继续查阅。", lockMovement: true);
            if (page == null) return;
            journal.UnlockInvestigatedEntries(new[] { Opened });
            var draft = DecoderLessonState.Load();
            if (view.Chapter?.CanReport == true)
                P0Panel.Button(page, view.WorkspaceFont, "提交阶段报告", .54f, .022f, .968f, .148f, view.Chapter.SubmitReport);
            for (int i = 0; i < 8; i++)
            {
                int address = i;
                float left = .035f + (i % 2) * .482f;
                float top = .91f - (i / 2) * .192f;
                string input = Convert.ToString(address, 2).PadLeft(3, '0');
                var entry = Array.Find(copy.partitions, item => item.address == address)?.entry;
                string status = !string.IsNullOrEmpty(entry) && journal.HasEntry(entry) ? "已收录" : "未读";
                P0Panel.Button(page, view.WorkspaceFont, $"CBA {input}  →  Y{address}    {status}", left, top - .14f, left + .451f, top,
                    () => SelectPartition(draft, address));
            }
        }

        private void SelectPartition(DecoderLessonState draft, int address)
        {
            if (!CanOpenRecords()) return;
            int mask = draft.legacyPass ? DecoderLessonProgram.Reference(3, address, true) :
                DecoderLessonProgram.RunAddressing(draft.validated, address, true).Mask;
            if (mask != 1 << address) return;
            var partition = Array.Find(copy.partitions, item => item.address == address);
            var record = string.IsNullOrEmpty(partition?.entry) ? null : journal.Database.FindById(partition.entry);
            if (record == null)
            {
                var note = view.OpenWorkspace("F01", $"分区 Y{address}", "维护审计", lockMovement: true);
                if (note != null)
                {
                    P0Panel.Text(note, view.WorkspaceFont, copy.Info("PARTITION_EMPTY"),
                        .05f, .35f, .95f, .83f, 26);
                    P0Panel.Button(note, view.WorkspaceFont, "返回分区", .05f, .06f, .43f, .24f, OpenRecords);
                }
                return;
            }

            var lines = new System.Collections.Generic.List<(string speaker, string text)> { ("维护终端", record.body) };
            bool first = !journal.HasEntry(record.entryId);
            if (first && !string.IsNullOrEmpty(partition.cue)) lines.AddRange(Lines(partition.cue));
            Speak(lines, () =>
            {
                if (!CanOpenRecords()) return;
                journal.UnlockInvestigatedEntries(new[] { record.entryId });
                if (first)
                {
                    var progress = DecoderLessonState.Load();
                    firstRecordPending = progress.pendingFirstRead = !progress.seen.Contains("R06");
                    progress.Save();
                }
                OpenRecords();
            });
        }

        private void Update()
        {
            if (transport != null && transport.IsRecovering)
            {
                recovering = true;
                recoveringAfterDirectory |= journal.HasEntry(Directory);
                return;
            }
            if (recovering)
            {
                recovering = false;
                bool afterDirectory = recoveringAfterDirectory;
                recoveringAfterDirectory = false;
                if (infirmary != null && player != null)
                {
                    Vector2 position = infirmary.transform.InverseTransformPoint(player.transform.position);
                    Vector2 roomSize = Vector2.Scale(infirmary.layout.size, infirmary.layout.cellSize);
                    if (new Rect(Vector2.zero, roomSize).Contains(position))
                        journal.UnlockInvestigatedEntries(afterDirectory ? new[] { Collapse, Medical } : new[] { Medical });
                }
            }

            if (!firstRecordPending || view == null || view.IsOpen || view.IsReadingDialogue || ScratchWorkbench.AnyOpen ||
                player == null || player.HasWorldInputLock) return;
            firstRecordPending = false;
            var draft = DecoderLessonState.Load();
            draft.pendingFirstRead = false;
            if (!draft.MarkSeen("R06")) return;
            Speak(Lines("R06").ToArray(), null, () => view.Chapter?.ShowDiscovery(copy.Info("R06_STATUS")));
        }

        private void OnDestroy()
        {
            if (carrier == null) return;
            carrier.WorkspaceOpened -= Attach;
            if (carrier.UseExtensionWorkspace == access) carrier.UseExtensionWorkspace = null;
        }
    }
}
