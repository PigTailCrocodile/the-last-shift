using System;
using System.Globalization;
using System.Linq;
using GameOff;
using Shift.F06;
using Shift.F15Audit;
using Shift.Investigation;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.V52.P05
{
    internal sealed class F04AnomalyLesson
    {
        internal const string ProgressKey = "SHIFT_P0_F04_ANOMALY_V1";
        internal const string GridLoss = "NOTE_F04_GRID_LOSS";
        internal const string DieselActive = "NOTE_F04_DIESEL_ACTIVE";
        private const string Resource = "ShiftV52/F04Anomaly/";
        private static readonly string[] Evidence =
        {
            DieselActive, "NOTE_F04_EARLY_WARNING", "NOTE_F04_DELAYED_FAILURE"
        };

        [Serializable] private sealed class Definition
        {
            public string version;
            public Sample[] samples;
            public Practice[] hidden;
        }

        [Serializable] private sealed class Sample
        {
            public string id, time;
            public int value, threshold;
        }

        [Serializable] private sealed class Practice
        {
            public string id;
            public Sample[] samples;
        }

        private readonly JournalService journal;
        private readonly RosterCatalog catalog;
        private readonly RosterData samples;
        private readonly RosterData[] hidden;
        private readonly RosterSession session;

        private F04AnomalyLesson(JournalService journal, Definition definition, RosterCatalog catalog)
        {
            this.journal = journal;
            this.catalog = catalog;
            samples = AsScanTable(definition.samples, definition.version);
            hidden = definition.hidden.Select(test => AsScanTable(test.samples, test.id)).ToArray();
            session = new RosterSession(samples, ProgressKey);
        }

        internal static F04AnomalyLesson Load(JournalService journal)
        {
            var source = Resources.Load<TextAsset>(Resource + "Samples");
            var palette = Resources.Load<TextAsset>(Resource + "Catalog");
            if (source == null || palette == null || Evidence.Any(id => journal.Database?.FindById(id) == null)) return null;
            Definition definition;
            RosterCatalog catalog;
            try
            {
                definition = JsonUtility.FromJson<Definition>(source.text);
                catalog = JsonUtility.FromJson<RosterCatalog>(palette.text);
            }
            catch (ArgumentException ex)
            {
                Debug.LogWarning($"[F04] Cannot load anomaly training: {ex.Message}");
                return null;
            }
            if (string.IsNullOrEmpty(definition?.version) || !Valid(definition.samples) || definition.hidden?.Length is null or 0 ||
                !definition.hidden.All(test => !string.IsNullOrEmpty(test?.id) && Valid(test.samples)) ||
                catalog?.blocks == null || !RosterScratchPanel.NumericPalette.All(id => catalog.blocks.Count(block => block?.blockId == id) == 1))
                return null;
            return new F04AnomalyLesson(journal, definition, catalog);
        }

        private static bool Valid(Sample[] records) =>
            records?.Length > 0 && records.All(row => row != null && !string.IsNullOrWhiteSpace(row.id) &&
                !string.IsNullOrWhiteSpace(row.time)) && records.Select(row => row.id).Distinct(StringComparer.Ordinal).Count() == records.Length;

        // The existing keyed rows and two value sockets also carry the training data.
        private static RosterData AsScanTable(Sample[] records, string version) => new()
        {
            available = true, demoOnly = true, catalogVersion = version,
            paper = records.Select(sample => new RosterData.PaperRow
            {
                rowId = sample.id, writtenEmployeeId = sample.id, shiftWindowId = version, visibleNotes = sample.time,
                stationSlotId = sample.threshold.ToString(CultureInfo.InvariantCulture), sourceId = Resource, snapshotVersion = version
            }).ToArray(),
            official = records.Select(sample => new RosterData.OfficialRow
            {
                employeeId = sample.id, shiftWindowId = version, signedSourceId = Resource, recordVersion = version,
                queryStatus = "Ok", officialStationSlotId = sample.value.ToString(CultureInfo.InvariantCulture)
            }).ToArray()
        };

        internal void Enter(JournalUIController view)
        {
            var player = UnityEngine.Object.FindObjectOfType<PlayerMoveRight>();
            if (session.LoadProgress().complete) Publish();
            string[] lines = F06ProgrammingProgress.Load(ProgressKey).collected.Contains("tutorial") ? Array.Empty<string>() :
                new[]
                {
                    "黑匣子的异常标记索引损坏，但原始采样仍在。",
                    "试着编写程序，找出超出警戒范围的数值。先用训练样本验证程序，真实供电记录要等索引恢复后才能读取。",
                    "在右栏选一条采样，接「读取当前采样」。用「大于或等于」比较读数与阈值，条件成立时记录采样时间。"
                };
            view.PresentInteractionLines(lines, player, () =>
            {
                var state = F06ProgrammingProgress.Load(ProgressKey);
                if (!state.collected.Contains("tutorial"))
                {
                    state.collected.Add("tutorial");
                    state.Save(flush: true);
                }
                view.Close();
                RosterScratchPanel.OpenNumeric(player, view.WorkspaceFont, samples, catalog, session,
                    _ => OpenHistory(view, player), Publish, CheckPractice);
            });
        }

        private string CheckPractice(RosterProgram program)
        {
            foreach (var test in hidden)
                foreach (var row in test.paper)
                {
                    var run = new RosterRun(program, test, row.rowId, true);
                    while (run.Advance()) { }
                    bool visits = run.queriedRows.SetEquals(new[] { row.rowId }) ||
                        run.queriedRows.Count == test.paper.Length;
                    if (!visits || !run.Validate(out _))
                        return "隐藏测试未通过。采样和阈值会变化，请核对比较顺序、等于阈值的情况与异常记录。";
                }
            return null;
        }

        private void Publish()
        {
            var unread = Evidence.Where(id => !journal.HasEntry(id)).ToArray();
            if (unread.Length > 0) journal.UnlockInvestigatedEntries(unread);
        }

        private void OpenHistory(JournalUIController view, PlayerMoveRight player)
        {
            var panel = ScratchWorkbench.Create("F04_RecoveredHistory", "恢复记录 / F04 柴油机黑匣子", player, view.WorkspaceFont);
            var story = P0Story.Current;
            var facts = Evidence.Prepend(GridLoss).Select(id => story.evidence.First(entry => entry.id == id));
            P0Panel.Text(panel.Content, panel.Font, string.Join("\n\n", facts.Select(story.Describe)),
                .06f, .31f, .95f, .94f, 28);
            P0Panel.Text(panel.Content, panel.Font, "供电切换与故障记录已加入笔记和时间线。", .06f, .15f, .95f, .27f, 24);
            P0Panel.Button(panel.Content, panel.Font, "查看时间线", .72f, .026f, .96f, .13f, () =>
            {
                panel.Close();
                view.OpenTimeline();
            });
            panel.Open();
            journal.UnlockInvestigatedEntries(new[] { GridLoss });
        }
    }
}
