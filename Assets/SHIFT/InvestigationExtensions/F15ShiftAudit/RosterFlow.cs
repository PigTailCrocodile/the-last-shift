using System;
using System.Linq;
using GameOff;
using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using UnityEngine;

namespace Shift.F15Audit
{
    internal sealed class RosterFlow
    {
        internal const string BoardNote = "NOTE_F15_ORIGINAL_SHIFT";
        internal const string CommNote = "NOTE_F01_COMM_INSPECTED";
        internal const string MismatchNote = "NOTE_F15_ROSTER_MISMATCH";
        internal const string ConsistentNote = "NOTE_F15_ROSTER_ALL_MATCH";
        internal const string SignedNote = "NOTE_F01_SIGNED_ROSTER";
        internal const string PaperTraceNote = "NOTE_F15_PAPER_OVERWRITE";

        private readonly JournalService journal;
        private readonly RosterData formal;
        private readonly RosterCatalog catalog;
        private readonly RosterSession session;

        internal RosterFlow(JournalService journal, RosterData formal, RosterCatalog catalog)
        {
            this.journal = journal;
            this.formal = formal;
            this.catalog = catalog;
            session = new RosterSession(formal);
            session.LoadProgress();
            RestoreKnownNoteBodies();
        }

        internal void OpenBoard(JournalUIController view, PlayerMoveRight player, int pageIndex = 0)
        {
            if (!formal.HasPaper)
            {
                var unavailable = view.OpenWorkspace("F15", "考勤排班板", "手写档案未能读取。", lockMovement: true);
                if (unavailable != null)
                    P0Panel.Button(unavailable, view.WorkspaceFont, "返回", .04f, .04f, .25f, .18f, view.Close);
                return;
            }
            Record(BoardNote, PaperBody());
            var page = view.OpenWorkspace("F15", formal.title, $"{formal.defaultWindow} · {formal.displayedAt}",
                lockMovement: true);
            if (page == null) return;
            const int pageSize = 6;
            var shown = formal.paper.Skip(pageIndex * pageSize).Take(pageSize).ToArray();
            for (int i = 0; i < shown.Length; i++)
            {
                var row = shown[i];
                float top = .85f - i * .082f;
                P0Panel.Text(page, view.WorkspaceFont, $"{Slot(row.stationSlotId, row.stationLabel)}　{row.writtenEmployeeId}",
                    .06f, top - .074f, .95f, top, 25);
            }
            P0Panel.Text(page, view.WorkspaceFont, "岗位／手写工号", .06f, .87f, .95f, .97f, 22);
            P0Panel.Text(page, view.WorkspaceFont, string.Join("\n", formal.marginNotes ?? Array.Empty<string>()),
                .06f, .211f, .95f, .36f, 20);
            P0Panel.Text(page, view.WorkspaceFont, "可到 F01 接入排班数据存放系统，核对同班次的原表。", .06f, .12f, .95f, .207f, 19);
            if (formal.paper.Length > pageSize)
            {
                P0Panel.Button(page, view.WorkspaceFont, "上一页", .04f, .015f, .17f, .105f,
                    () => OpenBoard(view, player, pageIndex - 1)).interactable = pageIndex > 0;
                P0Panel.Button(page, view.WorkspaceFont, "下一页", .18f, .015f, .31f, .105f,
                    () => OpenBoard(view, player, pageIndex + 1)).interactable = (pageIndex + 1) * pageSize < formal.paper.Length;
            }
            P0Panel.Button(page, view.WorkspaceFont, "笔记原文", .38f, .015f, .62f, .105f,
                () => view.OpenChapterAtEntry("F15", BoardNote));
            P0Panel.Button(page, view.WorkspaceFont, "检查笔迹", .66f, .015f, .96f, .105f,
                () => ReadPaperTrace(view, player)).interactable = journal.HasEntry(MismatchNote);
        }

        internal void OpenTerminal(JournalUIController view, PlayerMoveRight player)
        {
            journal.UnlockInvestigatedEntries(new[] { CommNote });
            var surface = ScratchWorkbench.Create("F01_RosterTerminal", "排班数据存放系统", player, view.WorkspaceFont);
            var page = surface.Content;
            bool ready = journal.HasEntry(BoardNote) && formal.HasPaper && formal.available;
            P0Panel.Text(page, surface.Font, ready ? "同期签发快照已就绪，可与手写表核对。" :
                "接入前，请先查阅 F15 考勤板的手写排班表。", .18f, .52f, .82f, .68f, 27);
            P0Panel.Button(page, surface.Font, "接入系统", .36f, .28f, .64f, .41f, () =>
            {
                if (!journal.HasEntry(BoardNote) || !formal.HasPaper || !formal.available) return;
                surface.Close();
                view.PresentInteractionLines(new[]
                {
                    "这个系统里存着中控排班的原始记录。我得编个程序逐条核对，看看它和 F15 的手写表有没有出入。"
                }, player, () => OpenProgramming(view, player));
            }, new Color32(153, 98, 67, 255)).interactable = ready;
            surface.Open();
        }

        private void OpenProgramming(JournalUIController view, PlayerMoveRight player)
        {
            RosterScratchPanel.Open(player, view.WorkspaceFont, formal, catalog, session,
                progress => OpenReport(view, player, progress));
        }

        private void OpenReport(JournalUIController view, PlayerMoveRight player, RosterProgress progress, int pageIndex = 0)
        {
            if (!progress.complete) return;
            var surface = ScratchWorkbench.Create("F01_RosterReport", "排班核查报告", player, view.WorkspaceFont);
            var page = surface.Content;
            var font = surface.Font;
            var results = progress.Results;
            var counts = results.Values.ToArray();
            P0Panel.Text(page, font,
                $"已核查 {results.Count} 行　 一致 {counts.Count(v => v == Verdict.Match)}　" +
                $"不一致 {counts.Count(v => v == Verdict.Mismatch)}　 未核实 {counts.Count(v => v == Verdict.Unverified)}",
                .04f, .852f, .96f, .97f, 32);
            const int pageSize = 6;
            var table = P0Panel.Rect(page, "RosterTable", .04f, .20f, .96f, .83f);
            F06ProgrammingStyle.Image(table, F06ProgrammingStyle.Well);
            var header = P0Panel.Rect(table, "RosterColumns", 0f, .845f, 1f, 1f);
            F06ProgrammingStyle.Image(header, new Color32(52, 73, 74, 255));
            AddReportCells(header, font, "岗位", "F15 手写工号", "F01 原定工号", "核查结果", 28, F06ProgrammingStyle.Ink);
            var rows = formal.paper.Skip(pageIndex * pageSize).Take(pageSize).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                var result = results[row.rowId];
                float top = .845f - i * .135f;
                var band = P0Panel.Rect(table, "RosterRow_" + row.rowId, 0f, top - .129f, 1f, top);
                bool changed = result == Verdict.Mismatch;
                F06ProgrammingStyle.Image(band, changed ? new Color32(87, 56, 51, 255) : new Color32(34, 52, 55, 255));
                AddReportCells(band, font, Slot(row.stationSlotId, row.stationLabel), WrittenEmployee(formal, row),
                    SignedEmployee(formal, row), ResultLabel(result), 31,
                    changed ? new Color32(255, 211, 175, 255) : F06ProgrammingStyle.Ink);
            }
            if (formal.paper.Length > pageSize)
            {
                P0Panel.Button(page, font, "上一页", .04f, .018f, .17f, .125f,
                    () => ChangeReport(pageIndex - 1)).interactable = pageIndex > 0;
                P0Panel.Button(page, font, "下一页", .18f, .018f, .31f, .125f,
                    () => ChangeReport(pageIndex + 1)).interactable = (pageIndex + 1) * pageSize < formal.paper.Length;
            }
            P0Panel.Button(page, font, "返回编程", .34f, .018f, .61f, .125f, () =>
            {
                surface.Close();
                OpenProgramming(view, player);
            });
            string record = progress.differences.Count > 0 ? MismatchNote : ConsistentNote;
            bool filed = journal.HasEntry(record);
            P0Panel.Button(page, font, filed ? "已抄录" : "抄录核查与签发原表", .64f, .018f, .96f, .125f, () =>
            {
                surface.Close();
                ReadReport(view, player, progress);
            }).interactable = !filed;
            surface.Open();

            void ChangeReport(int next)
            {
                surface.Close();
                OpenReport(view, player, progress, next);
            }
        }

        private static void AddReportCells(RectTransform row, TMPro.TMP_FontAsset font, string slot, string written,
            string signed, string result, int size, Color color)
        {
            Cell(slot, .025f, .32f);
            Cell(written, .34f, .56f);
            Cell(signed, .58f, .80f);
            Cell(result, .82f, .98f);

            void Cell(string content, float left, float right)
            {
                var label = P0Panel.Text(row, font, content, left, 0f, right, 1f, size);
                label.color = color;
                label.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            }
        }

        private static string ResultLabel(Verdict result) => result switch
        {
            Verdict.Match => "一致",
            Verdict.Mismatch => "岗位不符",
            _ => "未核实"
        };

        private static string WrittenEmployee(RosterData data, RosterData.PaperRow row)
        {
            var lookup = data.QueryByEmployeeId(row.writtenEmployeeId, row.shiftWindowId);
            return lookup.Status == LookupStatus.Ok ? Employee(lookup.Row) : row.writtenEmployeeId;
        }

        private static string SignedEmployee(RosterData data, RosterData.PaperRow row)
        {
            var lookup = data.QueryOriginalBySlot(row.stationSlotId, row.shiftWindowId);
            return lookup.Status == LookupStatus.Ok ? Employee(lookup.Row) : "未能核实";
        }

        private string ReportDialogue(RosterProgress progress)
        {
            if (progress.differences.Count == 1)
            {
                var row = formal.paper.First(item => progress.differences.Contains(item.rowId));
                string slot = string.IsNullOrWhiteSpace(row.stationLabel) ? row.stationSlotId : row.stationLabel;
                return $"{slot}的签发工号是 {SignedEmployee(formal, row)}，现场表却写成了 {WrittenEmployee(formal, row)}。这栏被改过，签发原表还保留着原定安排。";
            }
            if (progress.differences.Count > 1)
                return $"现场班表有 {progress.differences.Count} 个岗位和签发原表对不上。我把改动的岗位和原定工号都记下来。";
            return progress.checkedRows.Any(row => row.result == Verdict.Unverified)
                ? "能核实的岗位都对得上。还有几条记录缺少有效的签发依据，我先记作未核实。"
                : "这班的工号都对得上。我把核查结果和签发原表一起抄下来。";
        }

        private void ReadReport(JournalUIController view, PlayerMoveRight player, RosterProgress progress)
        {
            if (!progress.complete) return;
            var texts = ReportBodies(formal, progress);
            string note = progress.differences.Count > 0 ? MismatchNote : ConsistentNote;
            view.PresentInteractionLines(new[] { ReportDialogue(progress) },
                player, () =>
                {
                    Record(SignedNote, texts.signed);
                    Record(note, texts.report);
                    OpenReport(view, player, progress);
                });
        }

        private static (string signed, string report) ReportBodies(RosterData data, RosterProgress progress)
        {
            var original = data.paper.Where(row => progress.differences.Contains(row.rowId))
                .Select(row => data.QueryOriginalBySlot(row.stationSlotId, row.shiftWindowId))
                .Where(lookup => lookup.Status == LookupStatus.Ok).Select(lookup =>
                    $"{lookup.Row.officialStationSlotId} 原定 {Employee(lookup.Row)}");
            var results = progress.Results;
            var relevant = data.paper.Where(row => results[row.rowId] != Verdict.Match).ToArray();
            string report = relevant.Length == 0 ? $"已核查 {results.Count} 条手写工号，岗位均与同期原表一致。" :
                string.Join("\n", relevant.Select(row => $"{Slot(row.stationSlotId, row.stationLabel)} · {ResultLabel(results[row.rowId])}\n" +
                    $"F15 手写 {WrittenEmployee(data, row)}，F01 原定 {SignedEmployee(data, row)}。"));
            return ($"{data.signedDocumentId} · {data.signedAt} · {data.defaultWindow}\n签发原表为调班前快照。\n" +
                string.Join("；", original), report);
        }

        private void ReadPaperTrace(JournalUIController view, PlayerMoveRight player)
        {
            string text = PaperTraceBody();
            if (!journal.HasEntry(MismatchNote) || string.IsNullOrWhiteSpace(text)) return;
            view.PresentInteractionLines(new[] { "靠近看，工号下面还有一道旧笔痕。把这一栏和通讯终端的记录放在一起核对。" },
                player, () =>
                {
                    Record(PaperTraceNote, text);
                    view.OpenChapterAtEntry("F15", PaperTraceNote);
                });
        }

        private void Record(string id, string body)
        {
            SetKnownBody(id, body);
            journal.UnlockInvestigatedEntries(new[] { id });
        }

        private void RestoreKnownNoteBodies()
        {
            if (!formal.HasPaper) return;
            if (journal.HasEntry(BoardNote)) SetKnownBody(BoardNote, PaperBody());
            if (journal.HasEntry(PaperTraceNote)) SetKnownBody(PaperTraceNote, PaperTraceBody());
            if (!journal.HasEntry(MismatchNote) && !journal.HasEntry(ConsistentNote)) return;
            var progress = session.LoadProgress();
            if (!progress.complete) return;
            var texts = ReportBodies(formal, progress);
            SetKnownBody(SignedNote, texts.signed);
            SetKnownBody(progress.differences.Count > 0 ? MismatchNote : ConsistentNote, texts.report);
        }

        private string PaperBody()
        {
            var lines = formal.paper.Select(row => $"{Slot(row.stationSlotId, row.stationLabel)}　{row.writtenEmployeeId}");
            return $"{formal.defaultWindow} · {formal.displayedAt} 现场张贴\n" +
                string.Join("\n", lines.Concat(formal.marginNotes ?? Array.Empty<string>())) +
                "\n交接备注记载艾寇已连续值班约 24 小时。";
        }

        private string PaperTraceBody() => string.Join("\n", formal.paper
            .Where(row => !string.IsNullOrWhiteSpace(row.visibleNotes))
            .Select(row => $"{row.stationSlotId} · {row.visibleNotes}"));

        private void SetKnownBody(string id, string content)
        {
            var entry = journal.Database.FindById(id);
            if (entry != null) entry.body = content;
        }

        private static string Employee(RosterData.OfficialRow row) =>
            string.IsNullOrWhiteSpace(row.employeeDisplayName) ? row.employeeId : $"{row.employeeId}（{row.employeeDisplayName}）";

        private static string Slot(string id, string label) =>
            string.IsNullOrWhiteSpace(label) ? id : $"{id} {label}";

    }
}
