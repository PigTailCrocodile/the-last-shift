using System.Collections.Generic;
using System.Linq;

namespace Shift.F15Audit
{
    public static class RosterTraining
    {
        public static IEnumerable<RosterData> Fixtures()
        {
            yield return Make("无冲突", new[] { "match", "match" });
            yield return Make("单一冲突", new[] { "match", "mismatch", "match" });
            yield return Make("不一致位置改变", new[] { "mismatch", "match", "match" });
            yield return Make("乱序和多处异常", new[] { "mismatch", "unknown", "stale", "mismatch", "invalid" }, reverse: true);
            var unavailable = Make("通讯不可用", new[] { "match", "mismatch" });
            unavailable.available = false;
            yield return unavailable;
            var repeat = Make("同工号的两行", new[] { "match", "mismatch" });
            repeat.paper[1].writtenEmployeeId = repeat.paper[0].writtenEmployeeId;
            yield return repeat;
        }

        private static RosterData Make(string title, IReadOnlyList<string> cases, bool reverse = false)
        {
            var paper = new List<RosterData.PaperRow>();
            var official = new List<RosterData.OfficialRow>();
            for (int index = 0; index < cases.Count; index++)
            {
                string employee = $"TEST-{97 + index * 13}";
                string slot = "岗位" + index;
                paper.Add(new RosterData.PaperRow
                {
                    rowId = "行" + (20 - index), writtenEmployeeId = employee, stationSlotId = slot,
                    shiftWindowId = "W", sourceId = "训练纸表", snapshotVersion = "训练版"
                });
                if (cases[index] == "unknown") continue;
                official.Add(new RosterData.OfficialRow
                {
                    employeeId = employee, officialStationSlotId = cases[index] == "mismatch" ? slot + "-原" : slot,
                    shiftWindowId = cases[index] == "stale" ? "早班" : "W",
                    recordVersion = "V", signedSourceId = cases[index] == "invalid" ? "" : "训练档案", queryStatus = "Ok"
                });
            }
            var rows = reverse ? Enumerable.Reverse(paper).ToArray() : paper.ToArray();
            return new RosterData { title = title, available = true, demoOnly = true, paper = rows, official = official.ToArray() };
        }

        public static bool GradePractice(RosterProgram program, bool automatic, out string feedback)
        {
            foreach (var data in Fixtures())
            {
                var inputs = automatic ? new string[] { null } : data.paper.Select(row => row.rowId);
                foreach (string input in inputs)
                {
                    var run = new RosterRun(program, data, input);
                    while (run.Advance()) { }
                    if (run.Validate(out feedback) && (automatic
                        ? run.queriedRows.Count == data.paper.Length
                        : run.queriedRows.SetEquals(new[] { input }))) continue;
                    feedback = data.title + "未通过。 " + feedback;
                    return false;
                }
            }
            feedback = "各组测试通过。";
            return true;
        }
    }
}
